using System;
using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    internal static class ReactorRules
    {
        internal const int Capacity=12;
        // A ship, player or NPC, must be slower than this (SU/s) before its R-Drive ignites.
        internal const float DepartureStopSpeed=1f;
        private static readonly float[] Factors={0,.4f,.7f,1,1.2f,1.4f,1.6f};
        internal static float Factor(int power)=>Factors[Mathf.Clamp(power,0,6)];
        internal static float ShieldDamage(int power)=>Mathf.Lerp(1.25f,.75f,power/6f);
        internal static float Spool(int power)=>power==2?1.5f:power==4?.8f:power==5?.7f:power==6?.6f:1f;
        // Fire Control has its own curve: reload, tracking, lock and aim rate, range and automated spread.
        private static readonly float[] WeaponFactors={0,.7f,.85f,1,1.1f,1.2f,1.3f};
        internal static float Weapon(int power)=>WeaponFactors[Mathf.Clamp(power,0,6)];
        // With no power nothing can fire, so range indicators and NPC planning keep the authored range.
        internal static float WeaponReach(int power)=>power>0?Weapon(power):1f;
    }
    // Logical ships are independent of their optional scene representation.
    public sealed partial class WorldTraffic
    {
        public enum Role { Civilian, Merchant, Hauler }
        public enum Organization { None, PACE, ComSec, Navy }
        public enum Assignment { Commercial, Patrol, Guard, Orbit, Fleet }
        public enum State { Transit, Docked, Holding, Jumping }
        public enum PersistenceReason { CargoScan, Attack, Tracking, Contract }
        public enum Commodity { RawMaterials, Volatiles, ManufacturedGoods, Provisions, Fuel, AdvancedComponents, BlackMarketGoods }

        // Contract cargo is independent of the player-facing spot market.
        // Quantities are cargo-capacity units, not mass or market inventory.
        public sealed partial class CargoManifest
        {
            private readonly int[] quantities = new int[Enum.GetValues(typeof(Commodity)).Length];
            private sealed class StolenLot {internal Commodity Commodity;internal int System,Quantity;internal double Expires;}
            private readonly List<StolenLot> stolen=new List<StolenLot>();
            public int Quantity(Commodity commodity) => quantities[(int)commodity];
            public int Total { get { int total=0;foreach(int quantity in quantities)total+=quantity;return total; } }
            internal void Clear(){Array.Clear(quantities,0,quantities.Length);stolen.Clear();}
            internal void Add(Commodity commodity,int quantity)=>quantities[(int)commodity]+=Mathf.Max(0,quantity);
            internal void AddStolen(Commodity commodity,int quantity,int system,double now)
            {
                if(quantity<=0)return;
                Add(commodity,quantity);
                if(system>=0)stolen.Add(new StolenLot{Commodity=commodity,System=system,Quantity=quantity,Expires=now+300});
            }
            internal void ExpireStolen(double now)=>stolen.RemoveAll(l=>l.Expires<=now||l.Quantity<=0);
            internal int StolenIn(Commodity commodity,int system,double now)
            {
                ExpireStolen(now);int count=0;
                foreach(var lot in stolen)if(lot.System==system&&lot.Commodity==commodity)count+=lot.Quantity;
                return count;
            }
            internal int StolenIn(int system,double now)
            {
                ExpireStolen(now);int count=0;foreach(var lot in stolen)if(lot.System==system)count+=lot.Quantity;return count;
            }
            internal int Saleable(Commodity commodity,int system,double now)=>Mathf.Max(0,Quantity(commodity)-StolenIn(commodity,system,now));
            private int RemoveInternal(Commodity commodity,int requested,int protectedSystem,bool protect)
            {
                int index=(int)commodity,taken=Mathf.Clamp(requested,0,quantities[index]),tagged=0,restricted=0;
                foreach(var lot in stolen)if(lot.Commodity==commodity){tagged+=lot.Quantity;if(protect&&lot.System==protectedSystem)restricted+=lot.Quantity;}
                taken=Mathf.Min(taken,quantities[index]-restricted);
                int left=Mathf.Max(0,taken-(quantities[index]-tagged));
                foreach(var lot in stolen)
                {
                    if(left<=0)break;
                    if(lot.Commodity!=commodity||protect&&lot.System==protectedSystem)continue;
                    int n=Mathf.Min(left,lot.Quantity);lot.Quantity-=n;left-=n;
                }
                stolen.RemoveAll(l=>l.Quantity<=0);quantities[index]-=taken;return taken;
            }
            public int Remove(Commodity commodity,int requested)=>RemoveInternal(commodity,requested,-1,false);
            internal int RemoveForSale(Commodity commodity,int requested,int system,double now)
            {ExpireStolen(now);return RemoveInternal(commodity,requested,system,true);}
        }
        public enum ReactorProfile { CivilianIdle,CivilianTransit,CivilianAlert,MilitaryIdle,MilitaryTransit,MilitaryPatrol,Interception,StandardCombat,OffensiveCombat,DefensiveCombat,SublightEscape,DriveEscape,Docking,PoweredDown,SecurityTransit,SecurityInterceptor,SecurityEyesOn }
        private static readonly int[,] Profiles={
            {1,0,0,0},{2,1,3,0},{3,3,3,0},{1,3,0,3},{2,3,3,3},{2,3,1,4},{5,3,0,4},{4,4,0,4},{3,3,0,6},{3,6,0,3},{6,6,0,0},{3,3,6,0},{1,1,0,0},{0,0,0,0},{3,3,6,0},{5,1,6,0},{6,3,0,3}
        };
        public enum CombatIntent { Routine, Engage, Pursue, Defend, Withdraw, Escape, Regroup }
        public sealed class Npc
        {
            public int Id;
            public ReactorProfile Profile {get;private set;}=ReactorProfile.CivilianTransit;
            public ReactorProfile RequestedProfile {get;private set;}=ReactorProfile.CivilianTransit;
            internal bool ProfileInitialized {get;private set;}
            internal float ProfileReadyAt {get;private set;}=-1f;
            internal bool InspectionManeuvering,WasInspectionManeuvering;
            internal float ReactionReadyAt=-1f;
            internal bool CombatRecognized,ForceEscapeAfterReaction,FleetSupport;
            internal bool ReactionPending=>ReactionReadyAt>=0f;
            internal bool CanRespondToCombat=>CombatRecognized&&!ReactionPending&&!HailRestrained;
            public int PropulsionPower=>Profiles[(int)Profile,0];
            public int ShieldPower=>Profiles[(int)Profile,1];
            public int DrivePower=>Profiles[(int)Profile,2];
            public int FirePower=>Profiles[(int)Profile,3];
            internal bool CombatAlert;
            internal bool HailCompliant,HailPoweredDown,HailAbandoned,HailAbandonAttempted,HailEscapePending,HailForcedEscape;
            internal float HailNextDemand;
            internal long HailCredits=-1;
            internal bool HailRestrained=>HailCompliant||HailPoweredDown||HailAbandoned||HailEscapePending;
            internal Npc CombatOpponent,InspectionOpponent;
            internal GalaxyChunkPrototype.Body RaidStation;
            internal bool RaidRetaliates,EventParticipant,EventOutlaw,EventDeparting,EventUsedDrive;
            internal bool EventScriptedCombat,PiracyScanning,PiracyHolding;
            internal bool BattleShotFired;
            internal Npc PiracyShadowTarget;
            internal GalaxyChunkPrototype.Body EventExitBridge;
            internal int EventSystem;
            internal Vector3 EventAnchor;
            internal SecurityIncident Incident;
            internal bool DedicatedResponder,SecurityTravel,SecurityTracker;
            internal CrimeOffence ReputationOffences;
            internal bool AlertPatrol;
            internal List<Vector3> SecurityRoute;
            internal int SecurityRouteIndex,SecuritySearchIndex;
            internal Vector3 SecurityRouteGoal;
            internal float SecurityNextPlan;
            internal float NextCivilianInspection;
            public CombatIntent Intent {get;internal set;}
            internal float ThreatUntil, DecisionAt, EscapeUntil;
            internal Vector3 EscapeGoal;
            internal bool EscapeDriving;
            internal bool EscapeCompleted;
            internal List<Vector3> EscapeRoute;
            internal int EscapeIndex;
            internal float PropulsionFactor=>ReactorRules.Factor(PropulsionPower);
            internal float DriveFactor=>ReactorRules.Factor(DrivePower);
            internal ShipArmament CombatArmament;
            internal bool CombatArmamentLoaded;
            internal ShipArmament Armament {get{if(!CombatArmamentLoaded){CombatArmament=ShipArmament.Load(Definition.id);CombatArmamentLoaded=true;}return CombatArmament;}}
            internal float FireRange {get{float range=0;var a=Armament;if(a!=null)foreach(var m in a.mounts)range=Mathf.Max(range,WeaponDefinition.Get(m.weapon).Range);return range*ReactorRules.WeaponReach(FirePower);}}
            internal Vector3 CombatHeading;
            internal bool CombatRepositioning;
            internal Vector3 CombatWaypoint;
            internal float CombatPlanAt;
            internal void InitializeProfile(ReactorProfile profile)
            {
                ProfileInitialized=true;RequestedProfile=profile;ProfileReadyAt=-1f;ApplyProfile(profile);
            }
            internal void SetProfile(ReactorProfile profile,float now)
            {
                if(!ProfileInitialized){InitializeProfile(profile);return;}
                if(profile==RequestedProfile)return;
                RequestedProfile=profile;
                // A different request supersedes the pending one. Identical requests never restart it.
                ProfileReadyAt=profile==Profile?-1f:now+UnityEngine.Random.Range(2f,4f);
            }
            internal void ApplyDueProfile(float now)
            {
                if(ProfileReadyAt<0f||now<ProfileReadyAt)return;
                ProfileReadyAt=-1f;ApplyProfile(RequestedProfile);
            }
            private void ApplyProfile(ReactorProfile profile)
            {
                Profile=profile;
                if(ShieldPower==0&&CombatShields>=0)CombatShields=0;
                if(DrivePower<2){if(Relativistic)Cooldown=Mathf.Max(Cooldown,Definition.rdCooldown);Relativistic=false;Spool=0;}
            }
            public readonly CargoManifest Cargo = new CargoManifest();
            public Role Role;
            public Organization Authority;
            public Assignment Duty;
            internal float OrbitAngle, OrbitRadius;
            public int FleetId;
            public State State;
            public ShipDefinition Definition;
            internal float CombatShields=-1, CombatHull, CombatLastHit;
            internal float ModuleStunnedUntil;
            internal bool ModuleTowed,ModuleHostile,InspectionRepeated;
            // True once this scan attempt on the player has been announced.
            internal bool InspectionHailed;
            internal float InspectionUntil,InspectionReady;
            internal bool TestEnemy, TestAggressive;
            internal bool NeverRetreat;
            internal int TestBattleSide;
            internal float TestManeuverUntil;
            internal int TestManeuver, TestOrbitSign=1;
            public GalaxyChunkPrototype.Body Home, Destination;
            public enum Allegiance { Civilian, UniCom, Pirate, Bandit }
            public Allegiance Affiliation = Allegiance.Civilian;
            // Optional identity for future outfit-specific pirate traffic.
            public GalaxyChunkPrototype.PirateOutfit Outfit=GalaxyChunkPrototype.PirateOutfit.None;
            public Vector3 Position, PreviousPosition, Velocity, A, B;
            internal Vector3 MapHeading, FlightHeading;
            internal float AngularVelocity;
            public bool Relativistic;
            internal float Spool, Cooldown;
            internal bool Undocking;
            internal List<Vector3> Path;
            internal int PathIndex;
            internal Vector3 PathGoal, SegmentStart;
            internal bool PathReturning;
            internal Vector3 UndockEnd;
            internal readonly List<Vector2> GravityIntervals = new List<Vector2>();
            public bool Returning;
            internal bool Retired;
            internal readonly float[] PersistenceUntil = new float[4];
            internal GalaxyChunkPrototype.Body ReceivingBridge;
            public float Wait;
            internal Sprite Sprite;
            internal Transform Visual;
            internal ShipWarpEffects WarpEffects;
            internal float ChargeProgress;
        }

        public bool PlayerSecurityAvailable=true;
        public bool PlayerRelativistic;
        public float PlayerSensorRange=10000f;
        internal int SystemAt(Vector3 p){
            int best=-1;float distance=float.PositiveInfinity;
            foreach(var star in galaxy.Stars){
                float d=(p-star.Position).sqrMagnitude,r=galaxy.SystemRadius(star.SystemIndex);
                if(d<=r*r&&d<distance){best=star.SystemIndex;distance=d;}
            }
            return best;
        }
        internal enum SurrenderResponse { Unavailable, Wait, Surrender, Flee, Ignore, Resist }
        private static float ThreatStrength(ShipDefinition def,ShipArmament armament,float hull,float shields)
        {
            float weapons=0f;
            if(armament!=null)foreach(var mount in armament.mounts)weapons+=CombatMountWeight(mount);
            // An unarmed hauler's hull alone should not make it intimidating.
            return Mathf.Max(1f,Mathf.Sqrt(Mathf.Max(1f,hull+shields))*(1f+Mathf.Sqrt(Mathf.Max(0,weapons))));
        }
        internal SurrenderResponse DemandSurrender(Npc n,Vector3 playerPosition,ShipDefinition player, float hull,float shields,int firePower,int propulsionPower)
        {
            if(!ContactAvailable(n)||n.HailAbandoned||n.Relativistic||player==null)return SurrenderResponse.Unavailable;
            if(n.HailEscapePending)return SurrenderResponse.Wait;
            if(n.HailCompliant)return SurrenderResponse.Surrender;
            if(simulationTime<n.HailNextDemand)return SurrenderResponse.Wait;
            n.HailNextDemand=simulationTime+12f;
            float playerStrength=ThreatStrength(player,ShipArmament.Load(player.id),hull,shields)*Mathf.Lerp(.25f,1.2f,firePower/6f);
            float targetHull=n.CombatShields<0?n.Definition.hull:n.CombatHull;
            float targetShield=n.CombatShields<0?n.Definition.shields:n.CombatShields;
            float targetStrength=ThreatStrength(n.Definition,n.Armament,targetHull,targetShield);
            float ratio=playerStrength/targetStrength;
            float hullFraction=targetHull/Mathf.Max(1,n.Definition.hull);
            bool civilian=n.Authority==Organization.None&&n.Affiliation==Npc.Allegiance.Civilian;
            bool trapped=n.ModuleTowed||galaxy.IsInGravityWell(n.Position);
            float escapeSpeed=n.Definition.maxSpeed*ReactorRules.Factor(6);
            float chaseSpeed=player.maxSpeed*ReactorRules.Factor(propulsionPower);
            float mobility=Mathf.Clamp(chaseSpeed/Mathf.Max(1,escapeSpeed),.5f,1.6f);
            float support=0f;
            foreach(var ally in ships)
                if(ally!=n&&ContactAvailable(ally)&&!ally.HailRestrained&&Vector3.Distance(ally.Position,n.Position)<=VisualSightRange&&
                   (civilian?ally.Authority!=Organization.None:CombatAllies(n,ally)))support+=.25f;
            float temperament=.85f+((n.Id*37%31)/100f);
            float reputation=1f+Mathf.Clamp(-PlayerStandingTenths/1000f,-.25f,1f)*.35f;
            float proximity=Mathf.Lerp(1.2f,.8f,Mathf.Clamp01(Vector3.Distance(n.Position,playerPosition)/500f));
            float pressure=ratio*temperament*reputation*proximity*(trapped?1.5f:mobility)/(1+support);
            if(n.ModuleTowed||pressure>=(civilian?1.35f:3.2f)&&(!n.NeverRetreat||hullFraction<.15f))
            {
                n.HailCompliant=true;n.HailAbandonAttempted=false;n.HailForcedEscape=false;ClearCombatReaction(n);StopNpcDrive(n);
                n.Intent=CombatIntent.Routine;n.EscapeRoute=null;n.CombatAlert=false;n.ModuleHostile=false;n.TestAggressive=false;
                n.CombatOpponent=null;n.InspectionOpponent=null;n.InspectionUntil=0;n.Path=null;
                if(n.FleetId>0)
                {
                    foreach(var fleet in fleets)fleet.Members.Remove(n);
                    n.FleetId=0;n.Duty=Assignment.Guard;
                }
                Retain(n,PersistenceReason.Attack,125f);
                return SurrenderResponse.Surrender;
            }
            if(pressure<.35f&&civilian)return SurrenderResponse.Ignore;
            if(civilian||hullFraction<.25f||pressure>1.6f)
            {
                RequestCombatReaction(n,true);
                Retain(n,PersistenceReason.Attack,125f);
                return SurrenderResponse.Flee;
            }
            if(!civilian){n.ModuleHostile=true;n.CombatAlert=true;RequestCombatReaction(n);return SurrenderResponse.Resist;}
            return SurrenderResponse.Ignore;
        }
        internal bool PowerDownSurrendered(Npc n)
        {
            if(!ContactAvailable(n)||!n.HailCompliant||n.HailAbandoned)return false;
            n.HailPoweredDown=true;StopNpcDrive(n);n.Velocity=Vector3.zero;
            if(!n.ProfileInitialized)n.InitializeProfile(RoutineReactorProfile(n));
            n.SetProfile(ReactorProfile.PoweredDown,simulationTime);
            return true;
        }
        internal bool TryAbandonSurrendered(Npc n)
        {
            if(!ContactAvailable(n)||!n.HailCompliant||n.HailAbandoned||n.HailAbandonAttempted||n.CombatShields<0||n.CombatHull>=n.Definition.hull*.15f)return false;
            n.HailAbandonAttempted=true;
            if(random.NextDouble()>=.12)return false;
            PowerDownSurrendered(n);n.HailAbandoned=true;n.HailCompliant=false;
            Retain(n,PersistenceReason.Attack,300f);return true;
        }
        internal long SurrenderedCredits(Npc n)
        {
            if(n.HailCredits<0)n.HailCredits=Mathf.Clamp(Mathf.RoundToInt(n.Definition.cargoCapacity*(.5f+(n.Id%7)*.25f)),10,1000);
            return n.HailCredits;
        }
        internal void ReleaseSurrendered(Npc n)
        {
            if(n==null||n.HailAbandoned||n.HailEscapePending)return;
            n.HailCompliant=false;n.HailPoweredDown=false;n.Intent=CombatIntent.Routine;n.DecisionAt=0;n.Path=null;ClearCombatReaction(n);
        }
        private void UpdateSurrendered(Npc n,Vector3 observer,float dt)
        {
            if(n.HailAbandoned||n.ModuleTowed)return;
            if(!n.HailEscapePending&&(!PlayerSecurityAvailable||(n.Position-observer).sqrMagnitude>500f*500f)){ReleaseSurrendered(n);return;}
            if(n.HailPoweredDown){n.Velocity=Vector3.zero;return;}
            Vector3 v=Vector3.MoveTowards(n.Velocity,Vector3.zero,Mathf.Max(2f,n.Definition.brakingThrust/Mathf.Max(1,n.Definition.CurrentMass))*dt);
            n.Position=galaxy.ResolveMovement(n.Position,n.Position+v*dt,Mathf.Max(1.8f,n.Definition.visualLength*.5f),ref v);n.Velocity=v;
        }
        private readonly List<Npc> ships = new List<Npc>();
        public IReadOnlyList<Npc> Ships => ships;
        public int DriveEngagements { get; private set; }
        private readonly GalaxyChunkPrototype galaxy;
        private readonly Transform root;
        private readonly MonoBehaviour effectHost;
        private readonly System.Random random;
        private readonly System.Random cargoRandom;
        private readonly int visualLimit;
        private readonly float activationRange;
        private float tickAccumulator, visualTimer;
        private int nextId;
        private float simulationTime;
        public bool PlayerInspectable,PlayerCloaked;
        private static ReactorProfile RoutineReactorProfile(Npc n)
        {
            bool military=n.Authority!=Organization.None||n.TestEnemy;
            if(n.State==State.Docked||n.Undocking)return ReactorProfile.Docking;
            if(n.InspectionManeuvering)return ReactorProfile.Interception;
            if(n.InspectionUntil>0)return ReactorProfile.MilitaryPatrol;
            if(n.State==State.Holding||n.TestEnemy)return military?ReactorProfile.MilitaryIdle:ReactorProfile.CivilianIdle;
            return military?(n.Duty==Assignment.Patrol||n.Duty==Assignment.Guard||n.Duty==Assignment.Orbit?ReactorProfile.MilitaryPatrol:ReactorProfile.MilitaryTransit):ReactorProfile.CivilianTransit;
        }
        private void UpdateReactorProfile(Npc n)
        {
            if(n.Retired)return;
            ReactorProfile desired=RoutineReactorProfile(n);
            if(n.HailPoweredDown||n.HailAbandoned)desired=ReactorProfile.PoweredDown;
            else if(n.HailCompliant||n.HailEscapePending)desired=ReactorProfile.CivilianAlert;
            else if(n.EventDeparting&&n.EventExitBridge!=null)desired=ReactorProfile.DriveEscape;
            else if(n.PiracyShadowTarget!=null)desired=ReactorProfile.Interception;
            else if(n.CanRespondToCombat&&n.Incident!=null&&n.SecurityTravel)desired=n.SecurityTracker?ReactorProfile.SecurityInterceptor:ReactorProfile.SecurityTransit;
            else if(n.CanRespondToCombat&&n.Incident!=null&&n.SecurityTracker&&n.Intent!=CombatIntent.Withdraw&&n.Intent!=CombatIntent.Escape)desired=ReactorProfile.SecurityEyesOn;
            else if(n.CanRespondToCombat&&n.Intent!=CombatIntent.Routine)desired=n.Intent==CombatIntent.Escape?(n.EscapeDriving?ReactorProfile.DriveEscape:ReactorProfile.SublightEscape):
                n.Intent==CombatIntent.Withdraw||n.Intent==CombatIntent.Defend?ReactorProfile.DefensiveCombat:
                n.Intent==CombatIntent.Pursue?ReactorProfile.Interception:
                n.Intent==CombatIntent.Engage?ReactorProfile.OffensiveCombat:ReactorProfile.StandardCombat;
            else if(n.CanRespondToCombat&&(n.CombatAlert||n.ModuleHostile||n.TestAggressive))desired=ReactorProfile.StandardCombat;
            n.SetProfile(desired,simulationTime);
        }
        private bool AdvanceInspection(Npc n,float dt,Vector3 observer){
            if(n.ModuleTowed)return true;
            float distance=Vector3.Distance(n.Position,observer);
            if(PlayerCloaked&&distance>25){n.ModuleHostile=false;n.TestAggressive=false;}
            if(n.ModuleHostile&&n.CanRespondToCombat){AdvanceTestEnemyPursuit(n,dt,observer);return true;}
            if(n.ReactionPending&&n.InspectionUntil<=0&&!n.WasInspectionManeuvering)return false;
            if(!CanInspect(n)||!PlayerInspectable||n.Relativistic||n.State==State.Docked||n.State==State.Jumping||distance>InspectionRadius(n)||Time.time<n.InspectionReady){n.InspectionUntil=0;n.InspectionRepeated=false;n.InspectionHailed=false;return false;}
            if(!n.InspectionHailed){n.InspectionHailed=true;CivilianCrimeMessage?.Invoke(n.Authority+" "+n.Definition.displayName+": Pilot, please submit to contra-scan.");}
            if(distance>50){n.InspectionManeuvering=true;n.InspectionUntil=0;n.Velocity=SteerVelocity(n,(observer-n.Position).normalized*Mathf.Min(n.Definition.maxSpeed*n.PropulsionFactor,Mathf.Sqrt(20f*(distance-50f))),dt);if(Clear(n.Position,n.Position+n.Velocity*dt,n))n.Position+=n.Velocity*dt;else n.Velocity=Vector3.zero;}
            else {n.Velocity=Vector3.zero;if(n.InspectionUntil<=0){n.InspectionUntil=Time.time+3;n.InspectionRepeated=false;}}
            return true;
        }
        private bool AdvanceCivilianInspection(Npc n,float dt){
            if(!CanInspect(n)||!ContactAvailable(n)||n.Relativistic||n.ModuleTowed||Time.time<n.ModuleStunnedUntil||n.CanRespondToCombat&&(n.ModuleHostile||n.CombatOpponent!=null))return false;
            // Do not clear or replace an existing player scan with a civilian inspection.
            if(n.InspectionOpponent==null&&(n.ReactionPending||n.InspectionUntil>0||n.WasInspectionManeuvering))return false;
            var target=n.InspectionOpponent;
            if(!ContactAvailable(target)||target.Relativistic||target.CombatOpponent!=null||Vector3.Distance(n.Position,target.Position)>InspectionRadius(n)){
                n.InspectionOpponent=null;n.InspectionUntil=0;
                if(simulationTime<n.NextCivilianInspection||Time.time<n.InspectionReady)return false;
                n.NextCivilianInspection=simulationTime+10f;
                float best=InspectionRadius(n);
                foreach(var candidate in ships){
                    if(candidate==n||!ContactAvailable(candidate)||candidate.Relativistic||candidate.Authority!=Organization.None||candidate.TestEnemy||candidate.CombatOpponent!=null)continue;
                    float d=Vector3.Distance(n.Position,candidate.Position);
                    if(d<best){best=d;target=candidate;}
                }
                if(best>=InspectionRadius(n))return false;
                n.InspectionOpponent=target;
            }
            float distance=Vector3.Distance(n.Position,target.Position);
            n.InspectionManeuvering=true;
            Vector3 delta=target.Position-n.Position;
            CombatMove(n,target.Velocity+delta.normalized*Mathf.Clamp((distance-40f)*.8f,-20f,40f),dt);
            if(distance>50f){n.InspectionUntil=0;return true;}
            if(n.InspectionUntil<=0)n.InspectionUntil=Time.time+3f;
            if(Time.time>=n.InspectionUntil){
                n.InspectionUntil=0;n.InspectionOpponent=null;n.InspectionReady=Time.time+InspectionCooldown(n);
                if(target.Cargo.Quantity(Commodity.BlackMarketGoods)>0){n.CombatOpponent=target;NoticeNpcThreat(target,n,false);RequestCombatReaction(n);ReportIncident(target,n,target.Position,CrimeOffence.Smuggling);}
            }
            return true;
        }
        private const float SystemGraceSeconds = 120f;
        private readonly Dictionary<int, float> activeUntil = new Dictionary<int, float>();
        private readonly List<int> expiredSystems = new List<int>();
        public int ActiveSystemCount => activeUntil.Count;
        public bool IsSystemActive(int system) => activeUntil.ContainsKey(system);
        private readonly IReadOnlyDictionary<GalaxyChunkPrototype.Body, GalaxyChunkPrototype.Body> bridgePairs;
        public bool IsPersistent(Npc npc)
        {
            if (npc == null || npc.Retired) return false;
            if(npc.Incident!=null||npc.HailCompliant||npc.ModuleTowed)return true;
            if (npc.Authority == Organization.Navy && npc.FleetId > 0) return true;
            foreach (float expiry in npc.PersistenceUntil) if (expiry > simulationTime) return true;
            return false;
        }
        public void Retain(Npc npc, PersistenceReason reason, float seconds)
        {
            if (npc == null || npc.Retired || seconds <= 0f || npc.Authority == Organization.PACE || npc.Authority == Organization.ComSec) return;
            int index = (int)reason;
            npc.PersistenceUntil[index] = Mathf.Max(npc.PersistenceUntil[index], simulationTime + seconds);
        }
        public void Release(Npc npc, PersistenceReason reason)
        {
            if (npc != null) npc.PersistenceUntil[(int)reason] = 0f;
        }
        private readonly List<Sprite> catalog = new List<Sprite>();
        private readonly List<Sprite> authorityCatalog = new List<Sprite>();
        private readonly Dictionary<int, List<GalaxyChunkPrototype.Body>> authoritySites = new Dictionary<int, List<GalaxyChunkPrototype.Body>>();
        private readonly Dictionary<int, List<GalaxyChunkPrototype.Body>> ports = new Dictionary<int, List<GalaxyChunkPrototype.Body>>();
        private readonly Dictionary<int, int> targets = new Dictionary<int, int>();
        private readonly Dictionary<int, float> spawnTimers = new Dictionary<int, float>();
        private readonly Dictionary<int, int> populations = new Dictionary<int, int>();
        public int Arrivals { get; private set; }
        public int Departures { get; private set; }
        private const float Step = 0.2f;

        private readonly List<Npc> nearby = new List<Npc>();

        private readonly System.Action<GalaxyChunkPrototype.Body,bool> gateActivated;
        public WorldTraffic(GalaxyChunkPrototype galaxy, Transform parent, int perStation,
            int visualLimit, float activationRange,
            IReadOnlyDictionary<GalaxyChunkPrototype.Body, GalaxyChunkPrototype.Body> bridgePairs, MonoBehaviour effectHost, System.Action<GalaxyChunkPrototype.Body,bool> gateActivated = null)
        {
            this.effectHost = effectHost;
            this.gateActivated = gateActivated;
            this.bridgePairs = bridgePairs;
            this.galaxy = galaxy;
            this.visualLimit = Mathf.Max(0, visualLimit);
            this.activationRange = Mathf.Max(100f, activationRange);
            random = new System.Random(unchecked(galaxy.GalaxySeed ^ 0x52414646));
            cargoRandom = new System.Random(unchecked(galaxy.GalaxySeed ^ 0x43415247));
            eventRandom = new System.Random(unchecked(galaxy.GalaxySeed ^ 0x52414944));
            nextWorldEvent=eventRandom.Next(35,76);
            root = new GameObject("World Traffic").transform;
            root.SetParent(parent, false);
            var allSprites=Resources.LoadAll<Sprite>("Ships");
            var reserved=new HashSet<string>(StringComparer.Ordinal);
            foreach(var sprite in allSprites)
                if(sprite.name.EndsWith("_unicom",StringComparison.Ordinal))
                {
                    authorityCatalog.Add(sprite);
                    reserved.Add(sprite.name.Substring(0,sprite.name.Length-7));
                }
            foreach(var sprite in allSprites)
                if(sprite.name!="ship_shuttle_cherub" && !reserved.Contains(sprite.name) && !sprite.name.EndsWith("_unicom",StringComparison.Ordinal) &&
                    (sprite.name.StartsWith("ship_shuttle_") || sprite.name.StartsWith("ship_merchant_") ||
                    sprite.name.StartsWith("ship_transport_") || sprite.name.StartsWith("ship_freighter_") ||
                    sprite.name.StartsWith("ship_cutter_") || sprite.name.StartsWith("ship_corvette_") ||
                    sprite.name.StartsWith("ship_frigate_") || sprite.name.StartsWith("ship_cruiser_")))
                    catalog.Add(sprite);
            authorityCatalog.Sort((a,b) => string.CompareOrdinal(a.name,b.name));
            catalog.Sort((a,b) => string.CompareOrdinal(a.name,b.name));
            if (catalog.Count == 0) { Debug.LogWarning("UniCom traffic: no civilian sprites."); return; }
            foreach (var body in galaxy.Bodies)
            {
                if (body.Kind != GalaxyChunkPrototype.BodyKind.Station &&
                    body.Kind != GalaxyChunkPrototype.BodyKind.JumpBridge) continue;
                if (body.Kind==GalaxyChunkPrototype.BodyKind.Station && GalaxyChunkPrototype.IsOutlawStation(body.StationType)) continue;
                if (!ports.TryGetValue(body.SystemIndex, out var list))
                    ports.Add(body.SystemIndex, list = new List<GalaxyChunkPrototype.Body>());
                list.Add(body);
            }
            foreach (var body in galaxy.Bodies)
            {
                if (body.Kind != GalaxyChunkPrototype.BodyKind.Station && body.ColonyLevel <= 0) continue;
                if (body.Kind==GalaxyChunkPrototype.BodyKind.Station && GalaxyChunkPrototype.IsOutlawStation(body.StationType)) continue;
                if (!authoritySites.TryGetValue(body.SystemIndex, out var sites))
                    authoritySites.Add(body.SystemIndex, sites = new List<GalaxyChunkPrototype.Body>());
                sites.Add(body);
                if (!ports.ContainsKey(body.SystemIndex)) ports.Add(body.SystemIndex, new List<GalaxyChunkPrototype.Body>());
            }
            foreach (var entry in ports)
            {
                int system = entry.Key;
                var region = galaxy.GetRegion(galaxy.Stars[system].Position);
                float multiplier = region == GalaxyChunkPrototype.GalacticRegion.Rim ? 0.75f :
                    region == GalaxyChunkPrototype.GalacticRegion.Mids ? 1f : 1.25f;
                int stations = 0, gates = 0;
                foreach (var port in entry.Value)
                    if (port.Kind == GalaxyChunkPrototype.BodyKind.Station) stations++;
                    else gates++;
                int baseline = perStation <= 0 ? 0 : Mathf.Max(1, Mathf.RoundToInt(perStation * multiplier));
                int target = stations * baseline;
                if (stations == 0 && gates >= 2 && baseline > 0)
                    target = Mathf.Max(1, Mathf.RoundToInt(baseline * 0.5f));
                // Replace former mobile authority traffic with civilian journeys.
                int authority=galaxy.Stars[system].UniComAuthority;
                int siteCount=authoritySites.TryGetValue(system,out var securitySites)?securitySites.Count:gates;
                if(baseline>0 && (stations>0 || gates>=2))
                    target+=Mathf.RoundToInt(siteCount*authority*.35f);
                targets[system] = target;
                populations[system] = 0;
                spawnTimers[system] = 3f + (float)random.NextDouble() * 12f;

            }
            InitializeNavy();
            Debug.Log("UniCom traffic: population targets initialized for " + targets.Count + " port systems; ships generated on activation.");
        }

        private static bool IsCommercialHull(string name)=>
            name.StartsWith("ship_shuttle_") || name.StartsWith("ship_merchant_") ||
            name.StartsWith("ship_transport_") || name.StartsWith("ship_freighter_");

        private bool SpawnJourney(int system, bool initial)
        {
            var local = ports[system];
            if (local.Count == 0 || catalog.Count == 0) return false;
            // Commercial hulls remain the majority of civilian traffic.
            bool commercial=random.NextDouble()<.75;
            var choices=catalog.FindAll(x=>IsCommercialHull(x.name)==commercial);
            if(choices.Count==0)choices=catalog;
            Sprite sprite=choices[random.Next(choices.Count)];
            var def = ShipDefinition.Resolve(sprite.name.Substring(5));
            var npc = new Npc { Definition = def, Sprite = sprite,
                Role = (def.id=="corvette_swift"||def.id=="frigate_pilum"||def.id=="cruiser_odyssey"||def.id=="frigate_myrmidon") ? Role.Merchant :
                    def.shipType == "transport" || def.shipType == "freighter" ? Role.Hauler : Role.Civilian };
            int offset = random.Next(local.Count);
            bool assigned = false;
            for (int i = 0; i < local.Count; i++)
            {
                npc.Home = local[(offset + i) % local.Count];
                if (AssignRoute(npc, local)) { assigned = true; break; }
            }
            if (!assigned) return false;
            if(def.id=="transport_herakles"){npc.Affiliation=Npc.Allegiance.UniCom;npc.Authority=Organization.ComSec;}
            npc.Id = ++nextId;
            npc.Position = initial && Clear(npc.A,npc.B,npc) ? Vector3.Lerp(npc.A, npc.B, (float)random.NextDouble() * 0.85f) : npc.A;
            npc.PreviousPosition = npc.Position;
            BuildGravityIntervals(npc);
            npc.State = State.Transit;
            LoadContractCargo(npc, npc.Home, npc.Destination);
            if (!initial && npc.Home.Kind == GalaxyChunkPrototype.BodyKind.Station && !BeginNpcUndock(npc,npc.Home)) return false;
            ships.Add(npc);
            if (!initial && npc.Home.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge) Arrivals++;
            return true;
        }

        // Multiple observers can share a system; each refreshes the same grace deadline.
        public void ObserveSystem(int system)
        {
            if (!targets.TryGetValue(system, out int target)) return;
            bool newlyActive = !activeUntil.ContainsKey(system);
            activeUntil[system] = simulationTime + SystemGraceSeconds;
            if (!newlyActive) return;
            SpawnAuthority(system);
            int missing = Mathf.Max(0, target - populations[system]);
            for (int i = 0; i < missing; i++)
                if (SpawnJourney(system, true)) populations[system]++;
        }

        private sealed class NavalFleet
        {
            public int Id, Region;
            public string Name;
            public readonly List<Npc> Members = new List<Npc>();
            public GalaxyChunkPrototype.Body Destination;
            public Vector3 Position, Heading = Vector3.forward;
            public float Wait, Spool, Speed;
            public List<Vector3> Route;
            public int RouteIndex;
            public Vector3 RouteGoal;
            public bool Driving;
            public readonly Queue<GalaxyChunkPrototype.Body> Gates = new Queue<GalaxyChunkPrototype.Body>();
            public bool Jumping;
        }
        private readonly List<NavalFleet> fleets = new List<NavalFleet>();
        public IEnumerable<Vector3> RoamingFleetPositions()
        {
            foreach (var fleet in fleets) yield return fleet.Position;
        }
        private readonly List<GalaxyChunkPrototype.Body>[] navalSites = {
            new List<GalaxyChunkPrototype.Body>(), new List<GalaxyChunkPrototype.Body>(), new List<GalaxyChunkPrototype.Body>(), new List<GalaxyChunkPrototype.Body>() };
        private Npc CreateNavalShip(string type, GalaxyChunkPrototype.Body site, int fleetId)
        {
            string prefix = type;
            var choices = authorityCatalog.FindAll(x => x.name.StartsWith("ship_" + prefix + "_", StringComparison.Ordinal));
            if (choices.Count == 0) { Debug.LogWarning("UCN missing hull: " + type); return null; }
            var sprite = choices[random.Next(choices.Count)];
            var npc = new Npc { Id = ++nextId, FleetId = fleetId, Home = site, Sprite = sprite,
                Definition = ShipDefinition.Resolve(sprite.name.Substring(5)), Authority = Organization.Navy,
                Affiliation = Npc.Allegiance.UniCom, State = State.Transit, Duty = Assignment.Orbit };
            ships.Add(npc);
            return npc;
        }
        private void InitializeNavy()
        {
            var home = new List<GalaxyChunkPrototype.Body>();
            foreach (var entry in authoritySites)
            {
                if (!IsUniComSystem(entry.Key)) continue;
                if (entry.Key == 0) { home.AddRange(entry.Value); continue; }
                int quadrant=Array.IndexOf(new[]{"Alpha","Beta","Gamma","Delta"},galaxy.QuadrantName(galaxy.Stars[entry.Key].Position));
                if(quadrant>=0)navalSites[quadrant].AddRange(entry.Value);
            }
            home.Sort((a,b) => b.ColonyLevel.CompareTo(a.ColonyLevel));
            if (home.Count == 0 && galaxy.Stars.Count > 0) home.Add(galaxy.Stars[0]);
            string[] homeTypes = { "battleship", "battlecruiser", "cruiser", "cruiser", "frigate", "frigate" };
            for (int i = 0; i < homeTypes.Length && home.Count > 0; i++)
            {
                var site = home[i % Mathf.Min(3, home.Count)];
                var npc = CreateNavalShip(homeTypes[i], site, 1);
                if (npc == null) continue;
                npc.Duty=Assignment.Guard;
                npc.OrbitRadius = site.Radius + 180f + i * 65f;
                npc.OrbitAngle = i * 1.0472f;
                npc.Position = npc.PreviousPosition = site.Position + new Vector3(Mathf.Cos(npc.OrbitAngle),0f,Mathf.Sin(npc.OrbitAngle)) * npc.OrbitRadius;
                npc.A = npc.Position; npc.B = npc.A + Vector3.forward;
            }
            var rings = new List<int>();
            for (int i = 0; i < 4; i++) if (navalSites[i].Count > 0) rings.Add(i);
            int count = galaxy.Stars.Count / 100;
            for (int i = 0; i < count && rings.Count > 0; i++)
            {
                int ring = rings[i % rings.Count];
                var site = ChooseNavalSite(navalSites[ring]);
                int authority=galaxy.Stars[site.SystemIndex].UniComAuthority;
                double roll = random.NextDouble();
                string flagship = roll < (authority>=8 ? .25 : authority>=4 ? .04 : .01) ? "battleship" : roll < authority*.065 ? "battlecruiser" : "cruiser";
                var fleet = new NavalFleet { Id = i+2, Region = ring, Destination = site,
                    Name = flagship == "battleship" ? "Battle Fleet" : flagship == "battlecruiser" ? "Battle Group" : "Cruiser Squadron",
                    Position = NavalArrival(site), Wait = 30f + (float)random.NextDouble()*60f };
                int size = authority>=8?6:authority>=4?5:4;
                for (int j = 0; j < size; j++)
                {
                    string type = j == 0 ? flagship : flagship != "cruiser" && random.NextDouble() < 0.35 ? "cruiser" : "frigate";
                    var npc = CreateNavalShip(type, site, fleet.Id);
                    if (npc == null) continue;
                    npc.Duty = Assignment.Fleet;
                    fleet.Members.Add(npc);
                }
                if (fleet.Members.Count == 0) continue;
                fleets.Add(fleet);
                PlaceFleet(fleet, true, Step);
            }
            var report = new System.Text.StringBuilder("UCN deployment | Home Fleet + " + fleets.Count + " roaming fleets");
            foreach (var npc in ships)
                if (npc.Authority == Organization.Navy)
                    report.Append("\n  Fleet ").Append(npc.FleetId).Append(" | ").Append(npc.Definition.displayName)
                        .Append("-class ").Append(npc.Definition.shipType).Append(" | ").Append(npc.Home.Name);
            foreach (var fleet in fleets) report.Append("\n  Fleet ").Append(fleet.Id).Append(" | ").Append(fleet.Name)
                .Append(" | ").Append(new[]{"Alpha","Beta","Gamma","Delta"}[fleet.Region]).Append(" | ").Append(fleet.Members.Count).Append(" ships");
            Debug.Log(report.ToString());
        }
        private GalaxyChunkPrototype.Body ChooseNavalSite(List<GalaxyChunkPrototype.Body> sites)
        {
            int total=0;
            foreach(var site in sites)total+=galaxy.Stars[site.SystemIndex].UniComAuthority;
            if(total<=0)return sites[0];
            int roll=random.Next(total);
            foreach(var site in sites)
            {
                roll-=galaxy.Stars[site.SystemIndex].UniComAuthority;
                if(roll<0)return site;
            }
            return sites[sites.Count-1];
        }
        private Vector3 NavalArrival(GalaxyChunkPrototype.Body site)
        {
            Vector3 outward = (site.Position - galaxy.Stars[site.SystemIndex].Position).normalized;
            if (outward.sqrMagnitude < 0.01f) outward = Vector3.forward;
            return site.Position + outward * (site.Radius * 3f + 350f);
        }
        private Vector3 FormationOffset(NavalFleet fleet,int i)
        {
            if(i==0)return Vector3.zero;
            Vector3 side=Vector3.Cross(Vector3.up,fleet.Heading);
            float spacing=50f;
            foreach(var member in fleet.Members)if(!member.Retired)spacing=Mathf.Max(spacing,member.Definition.visualLength*1.25f);
            return side*((i%2==0?-1f:1f)*spacing*.5f)-fleet.Heading*(spacing*.866f+spacing*((i-1)/2));
        }
        private void PlaceFleet(NavalFleet fleet,bool snap,float dt,bool braking=false)
        {
            for(int i=0;i<fleet.Members.Count;i++){
                var npc=fleet.Members[i];if(npc.Retired)continue;
                Vector3 slot=fleet.Position+FormationOffset(fleet,i);
                npc.PreviousPosition=npc.Position;
                if(snap){npc.Position=slot;npc.PreviousPosition=slot;npc.Velocity=Vector3.zero;npc.FlightHeading=fleet.Heading;npc.AngularVelocity=0;}
                else if(fleet.Driving){
                    // Coordinated drive translation preserves the existing separation.
                    npc.Velocity=fleet.Heading*fleet.Speed;
                    npc.Position+=npc.Velocity*dt;
                    npc.FlightHeading=fleet.Heading;
                }else{
                    Vector3 error=slot-npc.Position;
                    float cap=npc.Definition.maxSpeed*npc.PropulsionFactor;
                    // Before a drive departure each ship stops where it is, facing the fleet heading.
                    Vector3 desired=braking?Vector3.zero:Vector3.ClampMagnitude(fleet.Heading*Mathf.Min(fleet.Speed,cap)+error*.8f,cap);
                    npc.Velocity=npc.Velocity.magnitude>cap+1f?Vector3.MoveTowards(npc.Velocity,desired,DriveExitBraking*dt):SteerVelocity(npc,desired,dt,braking?fleet.Heading:Vector3.zero);
                    Vector3 v=npc.Velocity;
                    npc.Position=galaxy.ResolveMovement(npc.Position,npc.Position+v*dt,Mathf.Max(1.8f,npc.Definition.visualLength*.5f),ref v);
                    npc.Velocity=v;
                }
                if(!fleet.Driving&&npc.Relativistic)npc.Cooldown=Mathf.Max(npc.Cooldown,npc.Definition.rdCooldown);
                npc.Relativistic=fleet.Driving;
                npc.A=npc.Position;npc.B=npc.Position+fleet.Heading;
                npc.State=fleet.Jumping?State.Jumping:State.Transit;
            }
        }
        // Compare direct travel with a gate-network itinerary using travel-time weights.
        private void PlanFleet(NavalFleet fleet)
        {
            var candidates = navalSites[fleet.Region];
            if (candidates.Count < 2) return;
            var next = ChooseNavalSite(candidates);
            if (next == fleet.Destination) return;
            int start = fleet.Destination.SystemIndex, end = next.SystemIndex;
            fleet.Gates.Clear();
            if (start == end) {fleet.Destination=next;return;}
            // Only paired gate traversals may cross system boundaries.
            var gates=new List<GalaxyChunkPrototype.Body>(bridgePairs.Keys);
            string quadrant=new[]{"Alpha","Beta","Gamma","Delta"}[fleet.Region];
            gates.RemoveAll(g=>galaxy.QuadrantName(galaxy.Stars[g.SystemIndex].Position)!=quadrant);
            int finish=gates.Count+1, count=finish+1;
            float drive=FleetDriveSpeed(fleet);
            float spool=0f;
            foreach(var npc in fleet.Members)spool=Mathf.Max(spool,(npc.Definition.rdSpoolTime*ReactorRules.Spool(npc.DrivePower)));
            var costs=new float[count]; var done=new bool[count]; var prev=new int[count];
            for(int i=0;i<count;i++){costs[i]=float.PositiveInfinity;prev[i]=-1;}
            costs[0]=0f;
            Vector3 Position(int i)=>i==0?fleet.Position:i==finish?NavalArrival(next):gates[i-1].Position;
            int SystemAt(int i)=>i==0?start:i==finish?end:gates[i-1].SystemIndex;
            for(int k=0;k<count;k++)
            {
                int current=-1;
                for(int i=0;i<count;i++)
                    if(!done[i] && (current<0 || costs[i]<costs[current]))current=i;
                if(current<0 || float.IsInfinity(costs[current]) || current==finish)break;
                done[current]=true;
                for(int j=1;j<count;j++)
                {
                    if(done[j] || j==current)continue;
                    bool jump=current>0 && j<finish && bridgePairs[gates[current-1]]==gates[j-1];
                    bool local=SystemAt(current)==SystemAt(j);
                    if(!jump && !local)continue;
                    Vector3 origin=Position(current);
                    if(current>0 && prev[current]>0 && bridgePairs[gates[prev[current]-1]]==gates[current-1])
                        origin=NavalArrival(gates[current-1]);
                    float distance=Vector3.Distance(origin,Position(j));
                    float leg=jump?2.5f:distance/drive+spool+8f;
                    float candidate=costs[current]+leg;
                    if(candidate>=costs[j])continue;
                    costs[j]=candidate;prev[j]=current;
                }
            }
            if(float.IsInfinity(costs[finish]))return;
            var route=new List<int>();
            for(int at=finish;prev[at]>=0;at=prev[at])route.Add(at);
            route.Reverse();
            for(int i=0;i+1<route.Count;i++)
                if(route[i]<finish && route[i+1]<finish &&
                   bridgePairs[gates[route[i]-1]]==gates[route[i+1]-1])
                    fleet.Gates.Enqueue(gates[route[i]-1]);
            if(fleet.Gates.Count>0)fleet.Destination=next;
        }
        private float FleetDriveSpeed(NavalFleet fleet)
        {
            float speed = float.PositiveInfinity;
            foreach (var npc in fleet.Members) speed = Mathf.Min(speed,npc.Definition.rdInSystemSpeed*npc.DriveFactor);
            return Mathf.Max(1f,speed);
        }
        private float FleetMultiplier(NavalFleet fleet)
        {
            float multiplier = float.PositiveInfinity;
            foreach (var npc in fleet.Members) multiplier = Mathf.Min(multiplier,npc.Definition.rdInterstellarMultiplier);
            return Mathf.Max(1f,multiplier);
        }
        private void ContinueFleetCourse(Npc n,float dt)
        {
            Vector3 next=n.Position+n.Velocity*dt;
            if(n.Relativistic)
            {
                float stopping=n.Velocity.sqrMagnitude/(2f*DriveExitBraking)+n.Velocity.magnitude*dt;
                Vector3 lookAhead=n.Position+n.Velocity.normalized*(stopping+100f);
                if(!Clear(n.Position,next,n)||galaxy.IsInGravityWell(n.Position)||galaxy.IsInGravityWell(next)||FlightRoute.WellClearance(galaxy,n.Position,lookAhead)<stopping)
                    StopNpcDrive(n);
            }
            if(n.Relativistic){n.Position=next;return;}
            CombatMove(n,Vector3.ClampMagnitude(n.Velocity,n.Definition.maxSpeed*n.PropulsionFactor),dt);
        }
        private void AdvanceFleets(float dt)
        {
            foreach (var fleet in fleets)
            {
                fleet.Members.RemoveAll(n=>n.Retired);
                if(fleet.Members.Count==0)continue;
                bool fighting=fleet.Members.Exists(n=>n.Intent!=CombatIntent.Routine);
                if(fighting&&!fleet.Jumping){
                    fleet.Driving=false;fleet.Speed=0;fleet.Spool=0;fleet.Route=null;
                    foreach(var n in fleet.Members){
                        n.PreviousPosition=n.Position;
                        if(n.ModuleTowed||Time.time<n.ModuleStunnedUntil)continue;
                        if(n.Intent==CombatIntent.Routine)
                        {
                            if(!n.ReactionPending)RequestCombatReaction(n);
                            ContinueFleetCourse(n,dt);continue;
                        }
                        AdvanceTestEnemy(n,dt,trafficObserver);
                    }
                    fleet.Position=fleet.Members[0].Position;continue;
                }
                if (fleet.Wait > 0f)
                {
                    fleet.Wait -= dt;
                    if (fleet.Wait > 0f) { fleet.Driving=false;fleet.Speed=0;PlaceFleet(fleet,false,dt); continue; }
                    if (fleet.Jumping)
                    {
                        var gate = fleet.Gates.Dequeue();
                        var receiving = bridgePairs[gate];
                        gateActivated?.Invoke(receiving,true);
                        fleet.Position = NavalArrival(receiving);
                        fleet.Route=null;fleet.Driving=false;
                        foreach (var npc in fleet.Members) npc.Home = receiving;
                        fleet.Jumping = false;
                        PlaceFleet(fleet,true,dt);
                        continue;
                    }
                    PlanFleet(fleet);
                }
                var target = fleet.Gates.Count > 0 ? fleet.Gates.Peek() : fleet.Destination;
                Vector3 destination=fleet.Gates.Count>0?target.Position:NavalArrival(target);
                if(fleet.Route==null||Vector3.Distance(fleet.RouteGoal,destination)>5f){
                    fleet.RouteGoal=destination;fleet.RouteIndex=0;
                    fleet.Route=FlightRoute.Plan(galaxy,fleet.Position,destination,230f,true)??FlightRoute.Plan(galaxy,fleet.Position,destination,20f,false);
                }
                if(fleet.Route==null){fleet.Speed=0;fleet.Driving=false;PlaceFleet(fleet,false,dt);continue;}
                Vector3 goal=fleet.Route[fleet.RouteIndex];
                Vector3 delta=goal-fleet.Position;
                float distance = delta.magnitude;
                if(distance<10f){
                    if(fleet.RouteIndex+1<fleet.Route.Count){fleet.RouteIndex++;fleet.Driving=false;fleet.Spool=0;PlaceFleet(fleet,false,dt);continue;}
                    fleet.Route=null;fleet.Driving=false;
                    fleet.Speed = fleet.Spool = 0f;
                    foreach (var npc in fleet.Members) npc.Relativistic = false;
                    if (fleet.Gates.Count > 0) { gateActivated?.Invoke(target,false); fleet.Jumping = true; fleet.Wait = 2.5f; }
                    else { fleet.Wait = 60f + (float)random.NextDouble()*120f; foreach (var npc in fleet.Members) npc.Home = target; }
                    PlaceFleet(fleet,false,dt); continue;
                }
                float headingError=Vector3.Angle(fleet.Heading,delta);
                fleet.Heading=Vector3.RotateTowards(fleet.Heading,delta.normalized,Mathf.Deg2Rad*15f*dt,0f).normalized;
                float cruise = float.PositiveInfinity;
                float spool = 0f;
                foreach (var npc in fleet.Members) { cruise = Mathf.Min(cruise,npc.Definition.maxSpeed*npc.PropulsionFactor); spool = Mathf.Max(spool,(npc.Definition.rdSpoolTime*ReactorRules.Spool(npc.DrivePower))); }
                bool clear = !galaxy.IsInGravityWell(fleet.Position);
                float drive = FleetDriveSpeed(fleet);
                // Naval fleets never use interstellar RD speed; gates connect systems.
                bool eligible=clear&&headingError<3f&&FlightRoute.WellClearance(galaxy,fleet.Position,goal)>500f+drive*dt+drive*drive/1400f;
                for(int i=0;i<fleet.Members.Count&&eligible;i++){
                    var member=fleet.Members[i];if(member.Retired)continue;
                    eligible=member.DrivePower>=2&&Vector3.Distance(member.Position,fleet.Position+FormationOffset(fleet,i))<35f&&FlightRoute.WellClearance(galaxy,member.Position,goal+FormationOffset(fleet,i))>500f+drive*dt+drive*drive/1400f;
                }
                float spoolTravel=cruise*Mathf.Max(0f,spool-fleet.Spool);
                // Preparing: the fleet brakes. Ready: also aligned, so the spool runs.
                bool preparing=!fleet.Driving&&eligible&&FlightRoute.WellClearance(galaxy,fleet.Position,goal)>500f+drive*dt+drive*drive/1400f+spoolTravel;
                bool aligned=true,stopped=fleet.Speed<=ReactorRules.DepartureStopSpeed;
                for(int i=0;i<fleet.Members.Count;i++){
                    var member=fleet.Members[i];if(member.Retired)continue;
                    preparing&=!galaxy.IsInGravityWell(member.Position)&&member.Cooldown<=0&&FlightRoute.WellClearance(galaxy,member.Position,goal+FormationOffset(fleet,i))>500f+drive*dt+drive*drive/1400f+spoolTravel;
                    aligned&=Vector3.Angle(member.FlightHeading,fleet.Heading)<3f;
                    stopped&=member.Velocity.magnitude<=ReactorRules.DepartureStopSpeed;
                }
                bool ready=preparing&&aligned;
                if(!fleet.Driving)fleet.Spool=ready?fleet.Spool+dt:0f;
                bool rd=eligible&&(fleet.Driving||ready&&stopped&&fleet.Spool>=Mathf.Max(.2f,spool));
                if(fleet.Driving&&!rd){fleet.Spool=0;foreach(var member in fleet.Members)member.Cooldown=Mathf.Max(member.Cooldown,member.Definition.rdCooldown);}
                foreach(var member in fleet.Members)member.ChargeProgress=!rd&&fleet.Spool>0?Mathf.Clamp01(fleet.Spool/Mathf.Max(.2f,spool)):0f;
                float desiredSpeed=rd?drive:preparing?0f:Mathf.Min(cruise*.75f,Mathf.Sqrt(2f*20f*distance))*Mathf.Clamp01(1f-headingError/90f);
                fleet.Speed=Mathf.MoveTowards(fleet.Speed,desiredSpeed,(rd?220f:Mathf.Max(20f,fleet.Speed>cruise?DriveExitBraking:20f))*dt);
                float speed=fleet.Speed;
                // Swept collision check for the flagship; detour around blocking bodies.
                Vector3 step = fleet.Heading * Mathf.Min(distance,speed*dt);
                var lead = fleet.Members[0];
                if (!Clear(fleet.Position,fleet.Position+step,lead))
                {
                    rd = false; fleet.Spool = 0f;
                    Vector3 side = Vector3.Cross(Vector3.up,fleet.Heading);
                    step = side * cruise * dt;
                    if (!Clear(fleet.Position,fleet.Position+step,lead)) step = -step;
                    if (!Clear(fleet.Position,fleet.Position+step,lead)) step = Vector3.zero;
                }
                fleet.Position += step;
                fleet.Driving=rd;
                PlaceFleet(fleet,false,dt,preparing&&!rd);
            }
        }

        private bool IsUniComSystem(int system)
        {
            if (system == 0) return true;
            var visited = new HashSet<int> { 0 };
            var pending = new Queue<int>();
            pending.Enqueue(0);
            while (pending.Count > 0)
            {
                int current = pending.Dequeue();
                if (!ports.TryGetValue(current, out var local)) continue;
                foreach (var port in local)
                {
                    if (!bridgePairs.TryGetValue(port, out var other)) continue;
                    if (other.SystemIndex == system) return true;
                    if (visited.Add(other.SystemIndex)) pending.Enqueue(other.SystemIndex);
                }
            }
            return false;
        }

        private void SpawnAuthority(int system)
        {
            // UniCom jurisdiction follows the bridge network reachable from Sector 001.
            int authority=galaxy.Stars[system].UniComAuthority;
            if(authority==0)return;
            var region=galaxy.GetRegion(galaxy.Stars[system].Position);
            int tier=authority==10?3:authority>=8?2:authority>=4?1:0;
            var local=new List<GalaxyChunkPrototype.Body>();
            if(ports.TryGetValue(system,out var localPorts))local.AddRange(localPorts);
            var sites=new List<GalaxyChunkPrototype.Body>();
            if(authoritySites.TryGetValue(system,out var inhabited))sites.AddRange(inhabited);
            if(sites.Count==0)sites.AddRange(local);
            if(sites.Count==0)sites.Add(galaxy.Stars[system]);
            foreach(var site in sites)if(!local.Contains(site))local.Add(site);
            // A small mobile contingent; most government hulls hold fixed posts.
            int pace=Mathf.Max(1,Mathf.CeilToInt(authority/4f));
            for(int i=0;i<pace;i++)
                SpawnAuthorityShip(system,Organization.PACE,local[i%local.Count],local,tier,i,true);
            int security=authority<4?(random.NextDouble()<authority*.15?1:0):
                Mathf.Max(1,Mathf.CeilToInt(local.Count*authority*.12f));
            for(int i=0;i<security;i++)
                SpawnAuthorityShip(system,Organization.ComSec,local[i%local.Count],local,tier,i,i==0 && authority>=4);
            int navalGuards=authority>=4?Mathf.CeilToInt(local.Count*(authority-3)*.12f):0;
            for(int i=0;i<navalGuards;i++)
                SpawnAuthorityShip(system,Organization.Navy,local[i%local.Count],local,tier,i,false);
            int pacePlaced = 0, securityPlaced = 0;
            var report = new System.Text.StringBuilder();
            foreach (var npc in ships)
            {
                if (npc.Home.SystemIndex != system || npc.Authority == Organization.None) continue;
                if (npc.Authority == Organization.PACE) pacePlaced++;
                if (npc.Authority == Organization.ComSec) securityPlaced++;
                report.Append("\n  #").Append(npc.Id).Append(" | ").Append(npc.Authority)
                    .Append(" | ").Append(npc.Definition.displayName).Append("-class ")
                    .Append(npc.Definition.shipType).Append(" | ").Append(npc.Duty)
                    .Append(" | ").Append(npc.Home.Name);
                if (npc.Destination != null) report.Append(" -> ").Append(npc.Destination.Name);
                report.Append(" | Position ").Append(npc.Position.ToString("F0"));
            }
            Debug.Log("UniCom authority deployment: " + galaxy.Stars[system].Name +
                " (" + region + ", Authority " + authority + ") | PACE " + pacePlaced + "/" + pace +
                " | ComSec " + securityPlaced + "/" + security + report.ToString());
        }

        private void SpawnAuthorityShip(int system, Organization org, GalaxyChunkPrototype.Body site,
            List<GalaxyChunkPrototype.Body> local, int tier, int index, bool patrol)
        {
            string type = org == Organization.Navy ? (tier>=2 && random.NextDouble()<.35 ? "cruiser" : "frigate") : org == Organization.PACE ? (tier >= 2 && random.NextDouble() < 0.25 ? "corvette" : "corvette") :
                (tier >= 2 && random.NextDouble() < 0.08 ? "cruiser" : tier >= 1 && random.NextDouble() < 0.35 ? "frigate" : random.Next(2) == 0 ? "corvette" : "corvette");
            var choices = authorityCatalog.FindAll(x => x.name.StartsWith("ship_" + type + "_", StringComparison.Ordinal));
            if (choices.Count == 0)
            {
                Debug.LogWarning("UniCom authority: missing sprite for " + org + " " + type + " in " + galaxy.Stars[system].Name);
                return;
            }
            Sprite sprite = choices[random.Next(choices.Count)];
            var npc = new Npc { Id = ++nextId, Home = site, Definition = ShipDefinition.Resolve(sprite.name.Substring(5)),
                Sprite = sprite, Authority = org, Affiliation = Npc.Allegiance.UniCom, State = State.Transit };
            if (patrol && AssignRoute(npc, local))
            {
                npc.Duty = Assignment.Patrol;
                npc.Position = Clear(npc.A,npc.B,npc)?Vector3.Lerp(npc.A,npc.B,(float)random.NextDouble()):npc.A;
                BuildGravityIntervals(npc);
            }
            else
            {
                npc.Duty = Assignment.Guard;
                npc.OrbitAngle = (float)random.NextDouble() * Mathf.PI * 2f;
                npc.OrbitRadius = site.Radius + 100f + index % 4 * 45f;
                npc.Position = site.Position + new Vector3(Mathf.Cos(npc.OrbitAngle), 0f, Mathf.Sin(npc.OrbitAngle)) * npc.OrbitRadius;
                if (npc.Duty == Assignment.Guard)
                {
                    bool placed = false;
                    for (int ring = 0; ring < 8 && !placed; ring++)
                    {
                        float radius = npc.OrbitRadius + ring * 80f;
                        for (int k = 0; k < 36; k++)
                        {
                            float angle = npc.OrbitAngle + k * Mathf.PI / 18f;
                            Vector3 candidate = site.Position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                            if (!Clear(candidate, candidate, npc)) continue;
                            if(ships.Exists(other=>!other.Retired && (other.Position-candidate).sqrMagnitude<Mathf.Pow(Mathf.Max(25f,(other.Definition.visualLength+npc.Definition.visualLength)*.75f),2f)))continue;
                            npc.Position = candidate;
                            placed = true;
                            break;
                        }
                    }
                    if (!placed)
                    {
                        Debug.LogWarning("UniCom authority: no safe guard position near " + site.Name);
                        return;
                    }
                }
                npc.A = npc.Position;
                npc.B = npc.Position + Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f) * Vector3.forward;
            }
            npc.PreviousPosition = npc.Position;
            ships.Add(npc);
        }

        private void ObservePosition(Vector3 observer)
        {
            // Include the sensor approach buffer so contacts do not appear at the boundary.
            for (int i = 0; i < galaxy.Stars.Count; i++)
            {
                float range = galaxy.SystemRadius(i) + activationRange;
                if ((galaxy.Stars[i].Position - observer).sqrMagnitude <= range * range)
                    ObserveSystem(i);
            }
        }

        private void ExpireSystems()
        {
            expiredSystems.Clear();
            foreach (var entry in activeUntil)
                if (entry.Value <= simulationTime) expiredSystems.Add(entry.Key);
            foreach (int system in expiredSystems) activeUntil.Remove(system);
        }

        private void Replenish(float dt)
        {
            foreach (var entry in targets)
            {
                int system = entry.Key;
                if (!IsSystemActive(system) || populations[system] >= entry.Value) continue;
                spawnTimers[system] -= dt;
                if (spawnTimers[system] > 0f) continue;
                spawnTimers[system] = 5f + (float)random.NextDouble() * 15f;
                if (SpawnJourney(system, false)) populations[system]++;
            }
        }

        public Vector3 RenderPosition(Npc npc, float frameOffset = 0f) =>
            Vector3.Lerp(npc.PreviousPosition, npc.Position, Mathf.Clamp01((tickAccumulator + frameOffset) / Step));

        public void RemoveTestEnemies()
        {
            for(int i=ships.Count-1;i>=0;i--)
            {
                var n=ships[i];if(!n.TestEnemy)continue;
                n.Retired=true;
                if(n.Visual!=null){n.Visual.gameObject.SetActive(false);UnityEngine.Object.Destroy(n.Visual.gameObject);}
                n.Visual=null;nearby.Remove(n);ships.RemoveAt(i);
            }
        }
        public bool SpawnTestBattle(Vector3 observer,out string result)
        {
            var sprites=new List<Sprite>(Resources.LoadAll<Sprite>("Ships"));
            Sprite Find(string name,bool unicom)=>sprites.Find(x=>x.name.StartsWith("ship_",StringComparison.Ordinal)&&x.name.EndsWith("_"+name+(unicom?"_unicom":""),StringComparison.OrdinalIgnoreCase));
            var blue=new List<Sprite>();var red=new List<Sprite>();
            foreach(string name in new[]{"dreadnought","spartan","imperium","imperium","viceroy","havoc","havoc","antilles","antilles"})blue.Add(Find(name,true));
            foreach(string name in new[]{"valiant","hammerhead","carrack","nebula","meerkat","osiris"})red.Add(Find(name,false));
            var frigates=sprites.FindAll(x=>x.name.StartsWith("ship_frigate_",StringComparison.Ordinal)&&!x.name.EndsWith("_unicom",StringComparison.Ordinal));
            if(frigates.Count<3||blue.Contains(null)||red.Contains(null)||galaxy.Stars.Count==0){result="Battle spawn failed: required ship sprites unavailable.";return false;}
            for(int i=0;i<3;i++){int index=random.Next(frigates.Count);red.Add(frigates[index]);frigates.RemoveAt(index);}
            var pending=new List<Npc>();
            float angle=(float)random.NextDouble()*360f;
            Vector3 axis=Quaternion.Euler(0,angle,0)*Vector3.forward;
            Vector3 side=Vector3.Cross(Vector3.up,axis);
            for(int team=1;team<=2;team++){
                var roster=team==1?blue:red;
                for(int i=0;i<roster.Count;i++){
                    var sprite=roster[i];var def=ShipDefinition.Resolve(sprite.name.Substring(5));
                    var n=new Npc{Definition=def,Sprite=sprite,TestEnemy=true,NeverRetreat=true,TestBattleSide=team,
                        Affiliation=team==1?Npc.Allegiance.UniCom:Npc.Allegiance.Pirate,Authority=team==1?Organization.Navy:Organization.None,
                        Duty=Assignment.Guard,State=State.Holding};
                    Vector3 outward=axis*(team==1?1:-1);
                    Vector3 anchor=observer+outward*(230f+(i/3)*75f)+side*((i%3)-1)*100f;
                    bool found=false;
                    for(int k=0;k<60;k++){
                        Vector3 pos=anchor+(k==0?Vector3.zero:Quaternion.Euler(0,k*137.5f,0)*Vector3.forward*(25f+12f*k));
                        if(Vector3.Distance(pos,observer)<75f||Vector3.Dot(pos-observer,outward)<65f||!Clear(pos,pos,n))continue;
                        if(ships.Exists(o=>!o.Retired&&Vector3.Distance(o.Position,pos)<Mathf.Max(30f,(o.Definition.visualLength+def.visualLength)*.8f))||pending.Exists(o=>Vector3.Distance(o.Position,pos)<Mathf.Max(30f,(o.Definition.visualLength+def.visualLength)*.8f)))continue;
                        n.Position=n.PreviousPosition=n.A=pos;n.B=observer;n.FlightHeading=-outward;found=true;break;
                    }
                    if(!found){result="Battle spawn failed: insufficient clear space.";return false;}
                    n.Home=galaxy.Stars[0];foreach(var star in galaxy.Stars)if((star.Position-n.Position).sqrMagnitude<(n.Home.Position-n.Position).sqrMagnitude)n.Home=star;
                    n.InitializeProfile(ReactorProfile.MilitaryIdle);pending.Add(n);
                }
            }
            foreach(var n in pending){n.Id=++nextId;ships.Add(n);}
            foreach(var n in pending){AssignBattleOpponent(n);RequestCombatReaction(n);}
            RefreshVisuals(observer);result="Battle spawned: 9 UniCom vs 9 Pirate ships.";return true;
        }
        private void AssignBattleOpponent(Npc n)
        {
            if(n.TestBattleSide==0)return;
            if(ContactAvailable(n.CombatOpponent)&&n.CombatOpponent.TestBattleSide!=0&&n.CombatOpponent.TestBattleSide!=n.TestBattleSide)return;
            if(ContactAvailable(n.CombatOpponent)&&n.CombatOpponent.TestBattleSide==0)return;
            n.CombatOpponent=null;float best=float.PositiveInfinity;
            foreach(var other in ships){
                if(other.TestBattleSide==0||other.TestBattleSide==n.TestBattleSide||!ContactAvailable(other))continue;
                float d=(other.Position-n.Position).sqrMagnitude;if(d<best){best=d;n.CombatOpponent=other;}
            }
            if(n.CombatOpponent!=null)RequestCombatReaction(n);
        }
        public Npc SpawnTestEnemy(Sprite sprite, Vector3 observer, bool hostile)
        {
            if(sprite==null||galaxy.Stars.Count==0)return null;
            var def=ShipDefinition.Resolve(sprite.name.Substring(5));
            var npc=new Npc{Definition=def,Sprite=sprite,TestEnemy=true,TestAggressive=hostile,NeverRetreat=true,
                Affiliation=Npc.Allegiance.Pirate,Duty=Assignment.Guard,State=State.Holding};
            float angle=(float)random.NextDouble()*360f;
            bool found=false;
            for(int i=0;i<48;i++)
            {
                float radius=100f+30f*(i/12);
                Vector3 pos=observer+Quaternion.Euler(0,angle+i*30f,0)*Vector3.forward*radius;
                if(!Clear(pos,pos,npc)||ships.Exists(other=>!other.Retired&&Vector3.Distance(other.Position,pos)<Mathf.Max(30f,(other.Definition.visualLength+def.visualLength)*.75f)))continue;
                npc.Position=npc.PreviousPosition=pos;found=true;break;
            }
            if(!found)return null;
            npc.Home=galaxy.Stars[0];
            foreach(var star in galaxy.Stars)if((star.Position-npc.Position).sqrMagnitude<(npc.Home.Position-npc.Position).sqrMagnitude)npc.Home=star;
            npc.Id=++nextId;npc.A=npc.Position;npc.B=observer;
            npc.InitializeProfile(RoutineReactorProfile(npc));
            ships.Add(npc);if(hostile)RequestCombatReaction(npc);RefreshVisuals(observer);return npc;
        }
        private Vector3 trafficObserver;
        public void Tick(float dt, Vector3 observer)
        {
            trafficObserver=observer;
            if(identifiedIffSystem>=0&&SystemAt(observer)!=identifiedIffSystem)
            {
                identifiedIffSystem=-1;
                if(PlayerIffActive)CivilianCrimeMessage?.Invoke("IFF Scrambler: Standing mask restored outside the previous system.");
            }
            ObservePosition(observer);
            tickAccumulator += dt;
            while (tickAccumulator >= Step)
            {
                tickAccumulator -= Step;
                simulationTime += Step;
                ExpireSystems();
                UpdateLocalSecurityAlerts();
                UpdateStandingRestriction(observer);
                UpdateCivilianAssaultReports(observer);
                UpdateWorldEvents(observer);
                UpdateSecurity(observer);
                foreach(var n in ships)
                {
                    n.ChargeProgress=0;n.Cooldown=Mathf.Max(0,n.Cooldown-Step);n.FleetSupport=false;
                    if(!n.ProfileInitialized)n.InitializeProfile(RoutineReactorProfile(n));
                    n.ApplyDueProfile(simulationTime);
                }
                foreach(var fleet in fleets)
                {
                    bool engaged=fleet.Members.Exists(n=>!n.Retired&&n.Intent!=CombatIntent.Routine&&n.Intent!=CombatIntent.Regroup);
                    if(engaged)foreach(var n in fleet.Members)if(!n.Retired&&!n.HailRestrained)n.FleetSupport=true;
                }
                foreach(var n in ships)
                {
                    AssessCombat(n,observer);
                    n.WasInspectionManeuvering=n.InspectionManeuvering;n.InspectionManeuvering=false;
                }
                foreach(var fleet in fleets)
                {
                    bool engaged=fleet.Members.Exists(n=>!n.Retired&&n.Intent!=CombatIntent.Routine&&n.Intent!=CombatIntent.Regroup);
                    if(engaged)foreach(var n in fleet.Members)if(!n.Retired&&!n.HailRestrained&&n.Intent==CombatIntent.Routine)
                    {n.FleetSupport=true;RequestCombatReaction(n);}
                }
                AdvanceFleets(Step);
                for (int i = ships.Count - 1; i >= 0; i--)
                {
                    var npc = ships[i];
                    if (npc.Duty == Assignment.Fleet) continue;
                    npc.PreviousPosition = npc.Position;
                    if(!npc.Retired&&npc.HailRestrained){UpdateSurrendered(npc,observer,Step);if(!npc.HailAbandoned||IsSystemActive(npc.Home.SystemIndex)||IsPersistent(npc))continue;npc.Retired=true;}
                    if(!npc.Retired&&!npc.ModuleTowed&&Time.time>=npc.ModuleStunnedUntil&&npc.Intent!=CombatIntent.Routine){AdvanceTestEnemy(npc,Step,observer);continue;}
                    if(!npc.EventParticipant&&AdvanceCivilianInspection(npc,Step))continue;
                    if(!npc.EventParticipant&&AdvanceInspection(npc,Step,observer))continue;
                    if(Time.time<npc.ModuleStunnedUntil&&!npc.Retired){npc.Relativistic=false;npc.Spool=0;npc.Position+=npc.Velocity*Step;}
                    else if(npc.TestEnemy||npc.EventParticipant){if(!npc.Retired)AdvanceTestEnemy(npc,Step,observer);}
                    else if (!IsSystemActive(npc.Home.SystemIndex) && !IsPersistent(npc) && npc.State != State.Jumping)
                        npc.Retired = true;
                    else Advance(npc, Step);
                    if (!npc.Retired) continue;
                    if (npc.Visual != null) UnityEngine.Object.Destroy(npc.Visual.gameObject);
                    npc.Visual = null;
                    nearby.Remove(npc);
                    if (!npc.TestEnemy && !npc.EventParticipant && npc.Authority == Organization.None) populations[npc.Home.SystemIndex]--;
                    ships.RemoveAt(i);
                }
                // One authoritative request per tick, after movement has selected the protocol.
                foreach(var n in ships)UpdateReactorProfile(n);
                Replenish(Step);
            }
            visualTimer -= dt;
            if (visualTimer <= 0f)
            {
                visualTimer = 0.5f;
                RefreshVisuals(observer);
            }
        }

        public void Render(float dt, float frameOffset)
        {
            foreach (var npc in nearby)
            {
                if (npc.Visual == null) continue;
                npc.Visual.position = RenderPosition(npc, frameOffset);
                Vector3 heading=npc.Duty!=Assignment.Fleet&&!npc.Undocking&&npc.Duty!=Assignment.Orbit&&npc.FlightHeading.sqrMagnitude>.01f?npc.FlightHeading:npc.Velocity;
                if (heading.sqrMagnitude > 0.01f)
                    npc.Visual.rotation = Quaternion.RotateTowards(npc.Visual.rotation,
                        Quaternion.LookRotation(heading, Vector3.up),
                        Mathf.Max(1f,npc.Definition.maxTurnRate) * dt);
                npc.WarpEffects?.Render(npc.Relativistic && npc.State == State.Transit, dt, false, npc.ChargeProgress);
            }
        }

        // A station's contracted output is a cargo-generation hint only.
        // No station inventory, market order, credit or price is read or changed.
        private static Commodity? ContractOutput(GalaxyChunkPrototype.Body port)
        {
            if (port == null || port.Kind != GalaxyChunkPrototype.BodyKind.Station) return null;
            if (port.Name == "Unity Stardock" && port.SystemIndex == 0) return null;
            switch (port.StationType)
            {
                case GalaxyChunkPrototype.StationArchetype.MiningStation:
                    return Commodity.RawMaterials;
                case GalaxyChunkPrototype.StationArchetype.VolatileExtractionPlant:
                    return Commodity.Volatiles;
                case GalaxyChunkPrototype.StationArchetype.FuelRefinery:
                    return Commodity.Fuel;
                case GalaxyChunkPrototype.StationArchetype.AgriculturalStation:
                    return Commodity.Provisions;
                case GalaxyChunkPrototype.StationArchetype.ManufacturingFacility:
                    return Commodity.ManufacturedGoods;
                case GalaxyChunkPrototype.StationArchetype.HighTechManufacturingFacility:
                    return Commodity.AdvancedComponents;
                default: return null;
            }
        }

        private Commodity ContractInput(GalaxyChunkPrototype.Body port)
        {
            if (port != null && port.Kind == GalaxyChunkPrototype.BodyKind.Station)
            {
                switch (port.StationType)
                {
                    case GalaxyChunkPrototype.StationArchetype.ManufacturingFacility:
                        return Commodity.RawMaterials;
                    case GalaxyChunkPrototype.StationArchetype.HighTechManufacturingFacility:
                        return Commodity.ManufacturedGoods;
                    case GalaxyChunkPrototype.StationArchetype.FuelRefinery:
                        return Commodity.Volatiles;
                    case GalaxyChunkPrototype.StationArchetype.MiningStation:
                    case GalaxyChunkPrototype.StationArchetype.VolatileExtractionPlant:
                        return cargoRandom.Next(2) == 0 ? Commodity.Fuel : Commodity.Provisions;
                    case GalaxyChunkPrototype.StationArchetype.Shipyard:
                        return Commodity.ManufacturedGoods;
                }
            }
            // Ordinary contracted traffic never generates Black Market Goods.
            return (Commodity)cargoRandom.Next((int)Commodity.BlackMarketGoods);
        }

        private void LoadContractCargo(Npc npc, GalaxyChunkPrototype.Body origin,
            GalaxyChunkPrototype.Body destination)
        {
            npc.Cargo.Clear();
            int capacity = Mathf.Max(0, Mathf.FloorToInt(npc.Definition.cargoCapacity));
            if(capacity==0||destination==null)return;
            double contraband=cargoRandom.NextDouble();
            int illicit=contraband<.001?cargoRandom.Next(50,501):contraband<.05?cargoRandom.Next(1,21):0;
            npc.Cargo.Add(Commodity.BlackMarketGoods,Mathf.Min(capacity,illicit));
            capacity-=npc.Cargo.Total;
            if(npc.Role==Role.Civilian||capacity==0)return;
            // Empty repositioning legs are normal; otherwise carry a partial load.
            if (cargoRandom.NextDouble() < 0.15) return;
            int quantity = Mathf.Clamp(Mathf.RoundToInt(capacity *
                (0.25f + (float)cargoRandom.NextDouble() * 0.75f)), 1, capacity);
            Commodity primary = ContractOutput(origin) ?? ContractInput(destination);
            npc.Cargo.Add(primary, quantity);
        }

        private void RefreshVisuals(Vector3 observer)
        {
            nearby.Clear();
            float range2 = activationRange * activationRange;
            foreach (var npc in ships)
                if (!npc.Retired && npc.State != State.Docked && npc.State != State.Jumping && (npc.Position-observer).sqrMagnitude <= range2)
                    nearby.Add(npc);
            nearby.Sort((a,b) => {int priority=b.TestBattleSide.CompareTo(0).CompareTo(a.TestBattleSide.CompareTo(0));return priority!=0?priority:(a.Position-observer).sqrMagnitude.CompareTo((b.Position-observer).sqrMagnitude);});
            if (nearby.Count > visualLimit) nearby.RemoveRange(visualLimit, nearby.Count-visualLimit);
            var active = new HashSet<Npc>(nearby);
            foreach (var npc in ships)
            {
                if (!active.Contains(npc))
                {
                    if (npc.Visual != null) { UnityEngine.Object.Destroy(npc.Visual.gameObject); npc.Visual = null; npc.WarpEffects = null; }
                    continue;
                }
                if (npc.Visual != null) continue;
                var obj = new GameObject("NPC " + npc.Id + " | " + npc.Definition.displayName);
                npc.Visual = obj.transform;
                npc.Visual.SetParent(root, false);
                npc.Visual.position = RenderPosition(npc);
                Vector3 heading = npc.Undocking ? npc.UndockEnd-npc.Position : npc.Returning ? npc.A-npc.B : npc.B-npc.A;
                if(heading.sqrMagnitude<.001f)heading=Vector3.forward;
                if(npc.FlightHeading.sqrMagnitude>.01f)heading=npc.FlightHeading;
                npc.Visual.rotation = Quaternion.LookRotation(heading, Vector3.up);
                var visual = new GameObject("Ship Sprite");
                visual.transform.SetParent(npc.Visual, false);
                visual.transform.localPosition = new Vector3(0f,0.7f,0f);
                visual.transform.localRotation = Quaternion.Euler(-90f,0f,180f);
                float scale = npc.Definition.visualLength / Mathf.Max(0.01f,npc.Sprite.bounds.size.y);
                visual.transform.localScale = new Vector3(scale,scale,1f);
                var renderer = visual.AddComponent<SpriteRenderer>();
                renderer.sprite = npc.Sprite;
                renderer.sortingOrder = 20;
                DiffuseSpriteShadow.AttachShip(renderer);
                npc.WarpEffects = new ShipWarpEffects(npc.Visual, root, effectHost);
                npc.WarpEffects.Render(npc.Relativistic && npc.State == State.Transit, 0f, true, npc.ChargeProgress);
            }
        }
    }

    public sealed partial class SpaceMovementPrototype
    {
        [Header("Worldspace AI")]
        [SerializeField, Range(0, 12)] private int trafficShipsPerStation = 4;
        [SerializeField, Min(0)] private int trafficVisualLimit = 64;
        [SerializeField, Min(100f)] private float trafficActivationRange = 12000f;
        private WorldTraffic worldTraffic;
        private WorldTraffic.Npc selectedNpc;
        private const float NpcInfoHeight = 166f;

        private Vector3 NpcPosition(WorldTraffic.Npc npc) => worldTraffic.RenderPosition(npc,
            Mathf.Max(0f, Time.time - Time.fixedTime));

        private void SelectNpc(WorldTraffic.Npc npc)
        {
            selectedNavigationBody = null;
            selectedNpc = npc;
        }

        private WorldTraffic.Npc NpcAtMap(Vector2 local, Vector3 center, float scale,
            float cx, float cy, float range, int system = -1, bool radarFiltersOnly = false)
        {
            if (worldTraffic == null) return null;
            WorldTraffic.Npc best = null;
            float nearest = 7f;
            foreach (var npc in worldTraffic.Ships)
            {
                if ((npc.State == WorldTraffic.State.Docked || npc.State == WorldTraffic.State.Jumping)) continue;
                if (radarFiltersOnly && !RadarNpcVisible(npc)) continue;
                Vector3 p = NpcPosition(npc) - center;
                if (p.sqrMagnitude > range * range && (system < 0 || npc.Home.SystemIndex != system)) continue;
                if(radarFiltersOnly)p=SensorDelta(p);
                float d = Vector2.Distance(local, new Vector2(cx + p.x * scale, cy - p.z * scale));
                if (d >= nearest) continue;
                nearest = d; best = npc;
            }
            return best;
        }

        private string NpcStatus(WorldTraffic.Npc npc)
        {
            if(npc.HailAbandoned)return "Abandoned";
            if(npc.HailEscapePending)return "Breaking surrender";
            if(npc.HailPoweredDown)return "Powered down";
            if(npc.HailCompliant)return "Surrendered";
            if(npc.Intent==WorldTraffic.CombatIntent.Escape)return "Fleeing";
            if (npc.Duty == WorldTraffic.Assignment.Fleet) return npc.Relativistic ? "Travelling" : npc.Velocity.sqrMagnitude > 1f ? "Patrolling" : "Holding";
            if (npc.Duty == WorldTraffic.Assignment.Guard) return "Guarding";
            if (npc.Duty == WorldTraffic.Assignment.Orbit) return "Orbiting";
            if (npc.Duty == WorldTraffic.Assignment.Patrol) return "Patrolling";
            if (npc.State == WorldTraffic.State.Jumping) return "Jumping";
            if (npc.State == WorldTraffic.State.Docked) return "Docked";
            if (npc.State == WorldTraffic.State.Holding) return "Idle";
            Vector3 goal = npc.Returning ? npc.A : npc.B;
            float remaining = Vector3.Distance(npc.Position, goal);
            bool station = npc.Returning || (npc.Destination != null &&
                npc.Destination.Kind == GalaxyChunkPrototype.BodyKind.Station);
            if (station && remaining <= 100f) return "Docking";
            if (!npc.Relativistic && npc.Velocity.magnitude < npc.Definition.maxSpeed * npc.PropulsionFactor * 0.9f)
                return "Maneuvering";
            return "Travelling";
        }

        private void DrawNpcInfo(Rect info)
        {
            if (selectedNpc == null) return;
            var npc = selectedNpc;
            GUI.Box(info, npc.Definition.displayName + "-class");
            var style = new GUIStyle(GUI.skin.label) { fontSize = 11 };
            string type = npc.Definition.shipType;
            if (!string.IsNullOrEmpty(type)) type = char.ToUpperInvariant(type[0]) + type.Substring(1);
            string[] lines = { "TYPE: " + type, "SPEED: " + npc.Velocity.magnitude.ToString("0.0") + " SU/s",
                "AFFILIATION: " + (npc.Authority == WorldTraffic.Organization.None ? npc.Affiliation.ToString() : "UniCom / " + (npc.Authority == WorldTraffic.Organization.Navy ? "UCN" : npc.Authority.ToString())), "DISTANCE: " + Vector3.Distance(ship.position, NpcPosition(npc)).ToString("0") + " SU",
                "STATUS: " + NpcStatus(npc) };
            for (int i = 0; i < lines.Length; i++)
                GUI.Label(new Rect(info.x + 8f, info.y + 28f + i * 23f, info.width - 16f, 22f), lines[i], style);
        }

        private void InitializeWorldTraffic()
        {
            worldTraffic = new WorldTraffic(galaxy, transform, trafficShipsPerStation,
                trafficVisualLimit, trafficActivationRange, jumpBridgePairs, this, PlayPortalEffect);
            worldTraffic.CivilianCrimeMessage+=message=>Log(ShipLog.Category.Communications,message);
            worldTraffic.PlayerStandingChanged+=AdjustStandingFromGameplay;
        }

        private float NpcMapAngle(WorldTraffic.Npc npc)
        {
            Vector3 heading=npc.Visual!=null ? npc.Visual.forward : npc.FlightHeading.sqrMagnitude>.01f?npc.FlightHeading:npc.Velocity;
            if(heading.sqrMagnitude>.01f)npc.MapHeading=heading;
            if(npc.MapHeading.sqrMagnitude<.01f)
                npc.MapHeading=npc.Returning ? npc.A-npc.B : npc.B-npc.A;
            return Mathf.Atan2(npc.MapHeading.x,npc.MapHeading.z)*Mathf.Rad2Deg;
        }

        private int DrawWorldTrafficContacts(float scale, float cx, float cy, float width, float height)
        {
            if (worldTraffic == null) return 0;
            int count = 0;
            bool showSightRanges=worldTraffic.PlayerWantedLevel>0||worldTraffic.PlayerCrimeSuppressionSeconds(ship.position)>0;
            foreach (var npc in worldTraffic.Ships)
            {
                if (!WorldTraffic.ContactAvailable(npc)) continue;
                Vector3 delta = worldTraffic.RenderPosition(npc, Mathf.Max(0f, Time.time - Time.fixedTime)) - ship.position;
                if (delta.sqrMagnitude > BaseSensorRange * BaseSensorRange) continue;
                count++;
                if (!RadarNpcVisible(npc)) continue;
                delta=SensorDelta(delta);
                float x = cx + delta.x * scale, y = cy - delta.z * scale;
                if (showSightRanges&&npc.Authority!=WorldTraffic.Organization.None&&!npc.TestEnemy&&npc.TestBattleSide==0&&!npc.HailRestrained&&!npc.Relativistic)
                {
                    float radius=Mathf.Min(WorldTraffic.VisualSightRange,npc.Definition.sensorRange)*scale;
                    if(x+radius>=0&&x-radius<=width&&y+radius>=0&&y-radius<=height)
                        DrawSensorDottedCircle(x,y,radius,new Color(.65f,.14f,.14f,.56f));
                }
                if (x < 0f || y < 0f || x > width || y > height) continue;
                Color tint = SensorHostile(npc)?new Color(1f,.22f,.22f):npc.Affiliation == WorldTraffic.Npc.Allegiance.UniCom ? UniComMapColor :
                    !npc.TestEnemy&&npc.Affiliation==WorldTraffic.Npc.Allegiance.Pirate?OutlawMapColor:NeutralMapColor;
                MapGlyph glyph = ShipMapGlyph(npc.Definition.shipType);
                float angle = NpcMapAngle(npc)-SensorHeading;
                DrawMapGlyph(glyph,x,y,glyph==MapGlyph.Light ? 9f : glyph==MapGlyph.Large || glyph==MapGlyph.Freighter ? 14f : 12f,tint,angle);
                if (npc == selectedNpc) DrawSelectionCorners(x, y, 7f);
                if (RadarOn(RadarFilter.Labels) && sensorExpanded && (npc == selectedNpc || Vector2.Distance(Event.current.mousePosition, new Vector2(x,y)) <= 7f))
                    GUI.Label(new Rect(x + 8f, y - 10f, 180f, 20f), npc.Definition.displayName + "-class");

            }
            return count;
        }
    }
}
