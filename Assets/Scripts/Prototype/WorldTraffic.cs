using System;
using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    internal static class ReactorRules
    {
        internal const int Capacity=12;
        private static readonly float[] Factors={0,.4f,.7f,1,1.2f,1.4f,1.6f};
        internal static float Factor(int power)=>Factors[Mathf.Clamp(power,0,6)];
        internal static float ShieldDamage(int power)=>Mathf.Lerp(1.25f,.75f,power/6f);
        internal static float Spool(int power)=>power==2?1.5f:power==4?.8f:power==5?.7f:power==6?.6f:1f;
        internal static float FireRange(int power)=>power==0?0f:Mathf.Lerp(.75f,1.25f,power/6f);
    }
    // Logical ships are independent of their optional scene representation.
    public sealed class WorldTraffic
    {
        public enum Role { Civilian, Merchant, Hauler }
        public enum Organization { None, PACE, ComSec, Navy }
        public enum Assignment { Commercial, Patrol, Guard, Orbit, Fleet }
        public enum State { Transit, Docked, Holding, Jumping }
        public enum PersistenceReason { CargoScan, Attack, Tracking, Contract }
        public enum Commodity { RawMaterials, Volatiles, ManufacturedGoods, Provisions, Fuel, AdvancedComponents, BlackMarketGoods }

        // Contract cargo is independent of the player-facing spot market.
        // Quantities are cargo-capacity units, not mass or market inventory.
        public sealed class CargoManifest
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
            internal float FireRange {get{float range=0;var a=Armament;if(a!=null)foreach(var m in a.mounts)range=Mathf.Max(range,WeaponDefinition.Get(m.weapon).Range);return range;}}
            internal Vector3 CombatHeading;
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
            internal int CombatDrones;
            internal float CombatNextAttack, CombatDefencePool;
            internal float ModuleStunnedUntil;
            internal bool ModuleTowed,ModuleHostile,InspectionRepeated;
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

        [Flags]
        internal enum CrimeOffence
        {
            None=0, Theft=1, Smuggling=2, HoldUp=4, FailureToComply=8, StationRobbery=16,
            CivilianAssault=32, CivilianHijacking=64, AuthorityAssault=128,
            CivilianDestruction=256, AuthorityDestruction=512, StandingRestriction=1024
        }
        internal static int CrimeSeverity(CrimeOffence offences)
        {
            int points=0;
            if((offences&CrimeOffence.Theft)!=0)points+=10;
            if((offences&CrimeOffence.Smuggling)!=0)points+=10;
            if((offences&CrimeOffence.HoldUp)!=0)points+=10;
            if((offences&CrimeOffence.FailureToComply)!=0)points+=20;
            if((offences&CrimeOffence.StationRobbery)!=0)points+=20;
            if((offences&CrimeOffence.CivilianAssault)!=0)points+=30;
            if((offences&CrimeOffence.CivilianHijacking)!=0)points+=50;
            if((offences&CrimeOffence.AuthorityAssault)!=0)points+=100;
            if((offences&CrimeOffence.CivilianDestruction)!=0)points+=150;
            if((offences&CrimeOffence.AuthorityDestruction)!=0)points+=300;
            if((offences&CrimeOffence.StandingRestriction)!=0)points+=10;
            return points;
        }
        internal static int WantedLevelForCsp(int points)=>points>=1000?5:points>=300?4:points>=100?3:points>=30?2:points>=10?1:0;
        internal sealed class SecurityIncident {
            internal Npc Suspect;
            internal readonly Dictionary<Npc,CrimeOffence> ReportedVictimOffences=new Dictionary<Npc,CrimeOffence>();
            internal int CriminalSeverityPoints,System,Sector,Authority;
            internal int Level=>WantedLevelForCsp(CriminalSeverityPoints);
            internal string Quadrant;
            internal float Started,LastContact,NextResponse,LastSensorContact,FailureToComplySeconds;
            internal Vector3 LastPosition,LastVelocity;
            internal bool Contact,SensorContact;
            internal int ResponseWaves;
        }
        private readonly List<SecurityIncident> incidents=new List<SecurityIncident>();
        private SecurityIncident playerIncident;
        public int PlayerWantedLevel=>playerIncident!=null&&InJurisdiction(playerIncident,trafficObserver)?playerIncident.Level:0;
        public int PlayerAlertLevel=>playerIncident==null?0:playerIncident.Level;
        public int PlayerCriminalSeverityPoints=>playerIncident==null?0:playerIncident.CriminalSeverityPoints;
        public int PlayerAlertSystem=>playerIncident==null?-1:playerIncident.System;
        public int PlayerAlertSector=>playerIncident==null?-1:playerIncident.Sector;
        public string PlayerAlertQuadrant=>playerIncident==null?"":playerIncident.Quadrant;
        public int PlayerAlertSeconds {
            get {
                if(playerIncident==null)return 0;
                int duration=playerIncident.Level<=3?300:playerIncident.Level==4?1200:3600;
                return playerIncident.Contact?duration:Mathf.Max(0,Mathf.CeilToInt(duration-(simulationTime-playerIncident.LastContact)));
            }
        }
        public bool PlayerAlertApplies(Vector3 position)=>playerIncident!=null&&InJurisdiction(playerIncident,position);
        public string PlayerPursuitStatus {
            get {
                if(playerIncident==null)return "";
                if(PlayerWantedLevel==0)return "Outside jurisdiction";
                bool assigned=false,pace=false,security=false,navy=false;
                foreach(var n in ships){
                    if(n.Incident!=playerIncident||!ContactAvailable(n))continue;
                    assigned=true;
                    if(!n.CanRespondToCombat||!playerIncident.Contact||!PlayerSecurityAvailable||n.SecurityTravel||n.Relativistic||Vector3.Distance(n.Position,trafficObserver)>n.FireRange)continue;
                    if(n.Authority==Organization.PACE)pace=true;
                    if(n.Authority==Organization.ComSec)security=true;
                    if(n.Authority==Organization.Navy)navy=true;
                }
                if(navy)return "UCN engaged";
                if(security)return "ComSec engaged";
                if(pace)return "PACE engaged";
                if(playerIncident.Contact&&PlayerSecurityAvailable)return "Pursuing";
                if(playerIncident.SensorContact&&PlayerSecurityAvailable)return "Sensor tracking";
                return assigned&&PlayerSecurityAvailable?"Searching":"Contact lost";
            }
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
        private bool InJurisdiction(SecurityIncident incident,Vector3 p){
            if(incident.Level<=3||incident.Suspect?.EventOutlaw==true)return SystemAt(p)==incident.System;
            if(incident.Level==4)return galaxy.GetSector(p)==incident.Sector;
            return galaxy.QuadrantName(p)==incident.Quadrant;
        }
        private SecurityIncident ReportIncident(Npc suspect,Npc witness,Vector3 position,CrimeOffence offences,bool raiseAlert=true){
            int system=SystemAt(position);
            if(system<0||galaxy.Stars[system].UniComAuthority==0||offences==CrimeOffence.None)return null;
            var incident=suspect==null?playerIncident:incidents.Find(x=>x.Suspect==suspect);
            // A new offence outside the previous pursuit's jurisdiction starts a local incident.
            if(incident!=null&&!InJurisdiction(incident,position)){
                foreach(var n in ships)if(n.Incident==incident)ReleaseIncident(n);
                incidents.Remove(incident);
                if(incident==playerIncident)playerIncident=null;
                incident=null;
            }
            if(incident==null){
                incident=new SecurityIncident{Suspect=suspect,System=system,Sector=galaxy.GetSector(position),Quadrant=galaxy.QuadrantName(position),Authority=galaxy.Stars[system].UniComAuthority,Started=simulationTime,LastContact=simulationTime,LastSensorContact=simulationTime,NextResponse=simulationTime+20};
                incidents.Add(incident);if(suspect==null)playerIncident=incident;
            }
            AddCriminalSeverity(incident,offences);
            if(raiseAlert)RaiseSecurityAlert(system,offences);
            // Reports supply a lead. Only local visual recognition can refresh an existing expiry.
            incident.LastPosition=position;incident.LastVelocity=Vector3.zero;incident.LastSensorContact=simulationTime;
            if(witness!=null)AssignIncident(witness,incident);
            return incident;
        }
        private void AddCriminalSeverity(SecurityIncident incident,CrimeOffence offences)
        {
            int points=CrimeSeverity(offences);
            int oldLevel=incident.Level;
            incident.CriminalSeverityPoints=(int)Math.Min(int.MaxValue,(long)incident.CriminalSeverityPoints+points);
            if(incident.Level>oldLevel)
            {
                incident.FailureToComplySeconds=0;
                if(oldLevel>0||incident.Level>1)incident.NextResponse=Mathf.Min(incident.NextResponse,simulationTime+5f);
            }
            if(incident==playerIncident&&points>0)
                CivilianCrimeMessage?.Invoke("UniCom: +"+points+" CSP ("+offences+"). Total "+incident.CriminalSeverityPoints+"; Wanted Level "+incident.Level+".");
        }
        internal void ReportPlayerCrime(Npc witness,Vector3 position,CrimeOffence offence)=>ReportIncident(null,witness,position,offence);
        private CrimeOffence UnreportedVictimOffences(SecurityIncident incident,Npc victim,Vector3 position,CrimeOffence offences)
        {
            if(incident!=null&&InJurisdiction(incident,position)&&incident.ReportedVictimOffences.TryGetValue(victim,out var previous))
                return offences&~previous;
            return offences;
        }
        private bool ReportVictimOffences(Npc suspect,Npc victim,Npc witness,Vector3 position,CrimeOffence offences)
        {
            var existing=suspect==null?playerIncident:incidents.Find(x=>x.Suspect==suspect);
            offences=UnreportedVictimOffences(existing,victim,position,offences);
            if(offences==CrimeOffence.None)return false;
            var incident=ReportIncident(suspect,witness,position,offences);
            if(incident==null)return false;
            incident.ReportedVictimOffences.TryGetValue(victim,out var previous);
            incident.ReportedVictimOffences[victim]=previous|offences;
            return true;
        }
        // Local visual recognition is distinct from strategic sensor contact.
        public const float VisualSightRange=250f;
        public const float CivilianCommsJamRange=500f;
        public const float CivilianCommsJamDuration=120f;
        private sealed class CivilianAssaultReport
        {
            internal Vector3 CrimePosition,LastKnownAttacker;
            internal float Started,LastAttack;
            internal bool SuppressionAnnounced;
            internal CrimeOffence Offences,ReportedOffences;
            internal CrimeOffence Pending=>Offences&~ReportedOffences;
            internal bool Reported=>Pending==CrimeOffence.None;
        }
        private readonly Dictionary<Npc,CivilianAssaultReport> civilianAssaults=new Dictionary<Npc,CivilianAssaultReport>();
        private readonly List<Npc> expiredCivilianAssaults=new List<Npc>();
        public event Action<string> CivilianCrimeMessage;
        public int PlayerCrimeSuppressionSeconds(Vector3 playerPosition)
        {
            if(!PlayerSecurityAvailable)return 0;
            float remaining=float.PositiveInfinity;
            foreach(var pair in civilianAssaults)
            {
                var victim=pair.Key;var report=pair.Value;
                if(victim.Retired||report.Reported)continue;
                if((victim.Position-playerPosition).sqrMagnitude>CivilianCommsJamRange*CivilianCommsJamRange)continue;
                float seconds=CivilianCommsJamDuration-(simulationTime-report.Started);
                if(seconds>0f)remaining=Mathf.Min(remaining,seconds);
            }
            return float.IsPositiveInfinity(remaining)?0:Mathf.CeilToInt(remaining);
        }
        private CivilianAssaultReport TrackCivilianAssault(Npc victim,Vector3 attackerPosition,CrimeOffence offence)
        {
            if(!civilianAssaults.TryGetValue(victim,out var report))
            {
                report=new CivilianAssaultReport{Started=simulationTime,CrimePosition=attackerPosition,LastKnownAttacker=attackerPosition};
                civilianAssaults.Add(victim,report);
                // Reporting/suppression is immediate; combat recognition controls escape independently.
            }
            report.LastAttack=simulationTime;
            report.Offences|=offence;
            Retain(victim,PersistenceReason.Attack,CivilianCommsJamDuration+5f);
            return report;
        }
        private void UpdateCivilianAssaultReports(Vector3 observer)
        {
            expiredCivilianAssaults.Clear();
            foreach(var pair in civilianAssaults)
            {
                var victim=pair.Key;var report=pair.Value;
                if(victim.Retired){expiredCivilianAssaults.Add(victim);continue;}
                if(report.Reported)
                {
                    if(simulationTime-report.LastAttack>=CivilianCommsJamDuration)expiredCivilianAssaults.Add(victim);
                    continue;
                }
                bool separated=(victim.Position-observer).sqrMagnitude>CivilianCommsJamRange*CivilianCommsJamRange;
                bool expired=simulationTime-report.Started>=CivilianCommsJamDuration;
                bool playerUnavailable=!PlayerSecurityAvailable;
                if(!separated&&!expired&&!playerUnavailable)
                {
                    // Do not use the player's remote position after separation.
                    if(SystemAt(observer)==SystemAt(report.CrimePosition))report.LastKnownAttacker=observer;
                    continue;
                }
                var pending=report.Pending;
                report.ReportedOffences|=pending;
                int system=SystemAt(report.CrimePosition);
                if(system<0||galaxy.Stars[system].UniComAuthority<=0)continue;
                if(playerIncident!=null&&!InJurisdiction(playerIncident,report.CrimePosition)&&playerIncident.Started>report.Started)
                {
                    RaiseSecurityAlert(system,pending);
                    CivilianCrimeMessage?.Invoke(victim.Definition.displayName+" reported the earlier offence; the newer Wanted incident remains active.");
                    continue;
                }
                if(!ReportVictimOffences(null,victim,null,report.CrimePosition,pending))continue;
                if(playerIncident!=null)playerIncident.LastPosition=report.LastKnownAttacker;
                string reason=separated?"outside communications suppression range":expired?"communications suppression expired":"attacker no longer available";
                CivilianCrimeMessage?.Invoke(victim.Definition.displayName+" reported "+pending+" to UniCom ("+reason+").");
            }
            foreach(var victim in expiredCivilianAssaults)civilianAssaults.Remove(victim);
        }
        private void RecordPlayerReputation(Npc victim,CrimeOffence offence)
        {
            if(victim==null||victim.TestEnemy||victim.TestBattleSide!=0||(victim.ReputationOffences&offence)!=0)return;
            victim.ReputationOffences|=offence;
            int delta=0;
            switch(offence)
            {
                case CrimeOffence.HoldUp:delta=-2;break;
                case CrimeOffence.CivilianAssault:delta=-2;break;
                case CrimeOffence.AuthorityAssault:delta=-3;break;
                case CrimeOffence.CivilianHijacking:delta=-4;break;
                case CrimeOffence.CivilianDestruction:delta=(victim.ReputationOffences&CrimeOffence.CivilianAssault)!=0?-1:-3;break;
                case CrimeOffence.AuthorityDestruction:delta=(victim.ReputationOffences&CrimeOffence.AuthorityAssault)!=0?-2:-5;break;
            }
            if(delta!=0)PlayerStandingChanged?.Invoke(delta,offence.ToString());
        }
        internal bool ReportPlayerAssault(Npc victim,Vector3 attackerPosition,out Npc witness,bool violent=true)
        {
            if(violent)NoticeNpcThreat(victim,null,true);
            var offence=violent?(victim!=null&&victim.Authority!=Organization.None?CrimeOffence.AuthorityAssault:CrimeOffence.CivilianAssault):CrimeOffence.HoldUp;
            return ReportPlayerShipOffence(victim,attackerPosition,offence,out witness);
        }
        internal bool ReportPlayerHijacking(Npc victim,Vector3 attackerPosition,out Npc witness)
            =>ReportPlayerShipOffence(victim,attackerPosition,CrimeOffence.CivilianHijacking,out witness);
        private bool ReportPlayerShipOffence(Npc victim,Vector3 attackerPosition,CrimeOffence offence,out Npc witness)
        {
            witness=null;
            if(victim==null||victim.Retired||victim.TestEnemy||victim.TestBattleSide!=0||victim.EventOutlaw||victim.Affiliation==Npc.Allegiance.Pirate)return false;
            RecordPlayerReputation(victim,offence);
            int system=SystemAt(attackerPosition);
            if(system<0||galaxy.Stars[system].UniComAuthority<=0)return false;
            if(UnreportedVictimOffences(playerIncident,victim,attackerPosition,offence)==CrimeOffence.None)return false;
            CivilianAssaultReport civilianReport=null;
            if(victim.Authority==Organization.None)
            {
                civilianReport=TrackCivilianAssault(victim,attackerPosition,offence);
                if((civilianReport.Pending&offence)==CrimeOffence.None)return false;
            }
            witness=victim.Authority!=Organization.None?victim:FindCrimeWitness(victim,attackerPosition,system);
            if(witness==null)
            {
                if(civilianReport!=null&&!civilianReport.SuppressionAnnounced&&(victim.Position-attackerPosition).sqrMagnitude<=CivilianCommsJamRange*CivilianCommsJamRange)
                {
                    civilianReport.SuppressionAnnounced=true;
                    CivilianCrimeMessage?.Invoke(victim.Definition.displayName+" communications suppressed for up to 120 seconds within 500 SU.");
                }
                return false;
            }
            // Do not pull a witness off an unrelated active incident.
            var availableWitness=witness.Incident==null||witness.Incident==playerIncident?witness:null;
            if(!ReportVictimOffences(null,victim,availableWitness,attackerPosition,offence))return false;
            if(civilianReport!=null)civilianReport.ReportedOffences|=offence;
            return true;
        }
        private Npc FindCrimeWitness(Npc victim,Vector3 attackerPosition,int system)
        {
            Npc witness=null;float closest=float.PositiveInfinity;
            foreach(var n in ships)
            {
                if(n==victim||n.Authority==Organization.None||n.HailRestrained||n.TestEnemy||n.TestBattleSide!=0||!ContactAvailable(n)||n.Relativistic||SystemAt(n.Position)!=system)continue;
                float range=Mathf.Min(VisualSightRange,n.Definition.sensorRange);
                float attackerDistance=(n.Position-attackerPosition).sqrMagnitude;
                if(attackerDistance>range*range||(n.Position-victim.Position).sqrMagnitude>range*range)continue;
                if(attackerDistance<closest){closest=attackerDistance;witness=n;}
            }
            return witness;
        }
        internal bool ReportPlayerDestruction(Npc victim,Vector3 attackerPosition,out Npc witness)
        {
            witness=null;
            if(victim==null||victim.Retired||victim.TestEnemy||victim.TestBattleSide!=0)return false;
            if(victim.Affiliation==Npc.Allegiance.Pirate)
            {
                PlayerStandingChanged?.Invoke(3,"Pirate destroyed");return false;
            }
            if(victim.EventOutlaw)return false;
            var offence=victim.Authority==Organization.None?CrimeOffence.CivilianDestruction:CrimeOffence.AuthorityDestruction;
            RecordPlayerReputation(victim,offence);
            int system=SystemAt(attackerPosition);
            if(system<0||galaxy.Stars[system].UniComAuthority<=0)return false;
            if(UnreportedVictimOffences(playerIncident,victim,attackerPosition,offence)==CrimeOffence.None)return false;
            // Government vessels self-report; civilian losses require an independent direct witness.
            witness=victim.Authority!=Organization.None?victim:FindCrimeWitness(victim,attackerPosition,system);
            if(witness==null)
            {
                ScheduleDiscovery(system,offence);return false;
            }
            var availableWitness=witness!=victim&&(witness.Incident==null||witness.Incident==playerIncident)?witness:null;
            return ReportVictimOffences(null,victim,availableWitness,attackerPosition,offence);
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
        internal void ReportNpcCrime(Npc suspect,Npc witness)
        {
            if(suspect==null||witness==null||suspect.EventOutlaw)return;
            ReportVictimOffences(suspect,witness,witness,suspect.Position,witness.Authority==Organization.None?CrimeOffence.CivilianAssault:CrimeOffence.AuthorityAssault);
        }
        private void AssignIncident(Npc n,SecurityIncident incident){
            if(n.HailRestrained||n.TestBattleSide!=0||n.Authority==Organization.None||!ContactAvailable(n)||n.Incident==incident)return;
            n.Incident=incident;n.CombatOpponent=incident.Suspect;
            if(n.CanRespondToCombat)n.DecisionAt=0;
            RequestCombatReaction(n);
            n.SecurityTracker=n.Definition.shipType=="corvette"||n.Definition.shipType=="frigate";
            n.SecurityRoute=null;n.SecurityNextPlan=0;n.SecuritySearchIndex=0;
            if(incident.Suspect==null)n.ModuleHostile=true;
        }
        private void ReleaseIncident(Npc n){
            // Ending a security assignment must not cancel flight from a broken surrender.
            if(n.HailEscapePending||n.HailForcedEscape)
            {
                n.Incident=null;n.SecurityTravel=false;n.SecurityRoute=null;n.ModuleHostile=false;
                n.DedicatedResponder=false;
                return;
            }
            bool reacted=n.CanRespondToCombat||n.Intent!=CombatIntent.Routine;
            n.Incident=null;n.CombatOpponent=null;n.ModuleHostile=false;n.CombatAlert=false;n.ThreatUntil=0;n.Intent=CombatIntent.Routine;
            n.SecurityTravel=false;n.SecurityRoute=null;ClearCombatReaction(n);
            if(reacted){n.Path=null;StopNpcDrive(n);}
            if(n.DedicatedResponder&&!n.HailRestrained)n.Retired=true;
        }
        private sealed class LocalSecurityAlert
        {
            internal int Level;
            internal float NextDecay,NextDeployment;
            internal bool Quiet;
        }
        private sealed class PendingDiscovery {internal int System;internal CrimeOffence Offence;internal float Due;}
        private readonly Dictionary<int,LocalSecurityAlert> localSecurityAlerts=new Dictionary<int,LocalSecurityAlert>();
        private readonly List<PendingDiscovery> pendingDiscoveries=new List<PendingDiscovery>();
        public int SystemSecurityAlert(int system)=>localSecurityAlerts.TryGetValue(system,out var alert)?alert.Level:0;
        private void ScheduleDiscovery(int system,CrimeOffence offence)
        {
            if(system>=0&&galaxy.Stars[system].UniComAuthority>0)
                pendingDiscoveries.Add(new PendingDiscovery{System=system,Offence=offence,Due=simulationTime+120f});
        }
        private void RaiseSecurityAlert(int system,CrimeOffence offences,bool quiet=false)
        {
            if(system<0||galaxy.Stars[system].UniComAuthority<=0)return;
            var relevant=offences&~(CrimeOffence.StandingRestriction|CrimeOffence.FailureToComply);
            if(relevant==CrimeOffence.None)return;
            int severity=CrimeSeverity(relevant);
            int increase=severity>=150?3:severity>=30?2:1;
            if(!localSecurityAlerts.TryGetValue(system,out var alert))
                localSecurityAlerts[system]=alert=new LocalSecurityAlert();
            int old=alert.Level;
            alert.Quiet=quiet;
            alert.Level=Mathf.Min(5,alert.Level+increase);
            alert.NextDecay=simulationTime+300f;
            if(alert.Level>old)
            {
                alert.NextDeployment=simulationTime+10f;
                if(!quiet&&SystemAt(trafficObserver)==system)CivilianCrimeMessage?.Invoke("ComSec: "+galaxy.Stars[system].Name+" Security Alert increased to "+alert.Level+".");
            }
        }
        private void UpdateLocalSecurityAlerts()
        {
            for(int i=pendingDiscoveries.Count-1;i>=0;i--)
            {
                var discovery=pendingDiscoveries[i];if(simulationTime<discovery.Due)continue;
                pendingDiscoveries.RemoveAt(i);RaiseSecurityAlert(discovery.System,discovery.Offence);
                if(SystemAt(trafficObserver)==discovery.System)CivilianCrimeMessage?.Invoke("ComSec: missing vessel reported. Suspect unidentified.");
            }
            foreach(var entry in localSecurityAlerts)
            {
                int system=entry.Key;var alert=entry.Value;
                if(alert.Level>0&&simulationTime>=alert.NextDecay)
                {
                    alert.Level--;alert.NextDecay=simulationTime+300f;
                    if(!alert.Quiet&&SystemAt(trafficObserver)==system)CivilianCrimeMessage?.Invoke("ComSec: Security Alert reduced to "+alert.Level+".");
                }
                if(!IsSystemActive(system)||simulationTime<alert.NextDeployment)continue;
                alert.NextDeployment=simulationTime+20f;
                int authority=galaxy.Stars[system].UniComAuthority;
                int desired=alert.Level==0?0:Mathf.Min(8,Mathf.CeilToInt(alert.Level*(.5f+authority*.1f)));
                var extras=ships.FindAll(n=>!n.Retired&&n.AlertPatrol&&n.Home.SystemIndex==system);
                for(int i=extras.Count-1;i>=desired;i--)if(extras[i].Incident==null&&!extras[i].HailRestrained&&Vector3.Distance(extras[i].Position,trafficObserver)>VisualSightRange)extras[i].Retired=true;
                if(extras.Count>=desired||!ports.TryGetValue(system,out var sites)||sites.Count==0)continue;
                // Checkpoints are tied to infrastructure, not to the suspect's position.
                var site=sites[random.Next(sites.Count)];
                if(Vector3.Distance(site.Position,trafficObserver)<600f)continue;
                int before=ships.Count;
                SpawnAuthorityShip(system,alert.Level>=4&&extras.Count%2==1?Organization.ComSec:Organization.PACE,site,sites,authority>=8?2:authority>=4?1:0,extras.Count,alert.Level<3);
                if(ships.Count>before)ships[ships.Count-1].AlertPatrol=true;
            }
        }
        private float InspectionRadius(Npc n)=>80f+SystemSecurityAlert(n.Home.SystemIndex)*20f;
        internal float InspectionCooldown(Npc n)=>Mathf.Max(60f,300f-SystemSecurityAlert(n.Home.SystemIndex)*45f);
        private bool CanInspect(Npc n)=>n.Authority==Organization.PACE||n.Authority==Organization.ComSec;
        private int ResponseCapacity(SecurityIncident incident)=>Mathf.Min(12,1+(incident.Authority-1)/3+(incident.Level-1)*2);
        private float ResponseInterval(SecurityIncident incident)
        {
            float interval=incident.Authority<=2?75f:incident.Authority<=4?60f:incident.Authority<=6?45f:incident.Authority<=8?30f:20f;
            return Mathf.Max(12f,interval/(1f+.15f*(incident.Level-1)));
        }
        private void SpawnResponder(SecurityIncident incident,int slots)
        {
            int authority=incident.Authority;
            int count=Mathf.Min(slots,1+(authority>=5?1:0)+(incident.Level>=3?1:0));
            int trackers=0,combat=0;
            foreach(var other in ships)if(!other.Retired&&other.DedicatedResponder&&other.Incident==incident){if(other.SecurityTracker)trackers++;else combat++;}
            float range=Mathf.Max(1000f,incident.Suspect==null?PlayerSensorRange:incident.Suspect.Definition.sensorRange);
            for(int i=0;i<count;i++)
            {
                // Keep dedicated fast eyes-on ships in the mix at every response tier.
                bool tracker=trackers==0||trackers<=combat||authority<=2;
                string type=authority<=4?"frigate":authority<=6?"cruiser":authority<=8?"battlecruiser":"battleship";
                var choices=authorityCatalog.FindAll(x=>tracker?(x.name.StartsWith("ship_corvette_",StringComparison.Ordinal)||x.name.StartsWith("ship_frigate_",StringComparison.Ordinal)):
                    x.name.StartsWith("ship_"+type+"_",StringComparison.Ordinal)||(type=="battleship"&&x.name.StartsWith("ship_dreadnought_",StringComparison.Ordinal)));
                if(choices.Count==0)choices=authorityCatalog.FindAll(x=>x.name.StartsWith("ship_frigate_",StringComparison.Ordinal)||x.name.StartsWith("ship_corvette_",StringComparison.Ordinal));
                if(choices.Count==0)continue;
                if(tracker)choices.Sort((a,b)=>ShipDefinition.Resolve(b.name.Substring(5)).maxSpeed.CompareTo(ShipDefinition.Resolve(a.name.Substring(5)).maxSpeed));
                var sprite=choices[random.Next(tracker?Mathf.Min(3,choices.Count):choices.Count)];
                var n=new Npc{Id=++nextId,Home=galaxy.Stars[incident.System],Definition=ShipDefinition.Resolve(sprite.name.Substring(5)),Sprite=sprite,Authority=incident.Level>=4?Organization.Navy:Organization.ComSec,Affiliation=Npc.Allegiance.UniCom,State=State.Transit,Duty=Assignment.Guard,DedicatedResponder=true};
                bool placed=false;
                float initialAngle=(float)random.NextDouble()*360f;
                // Use the last tracked position, not the hidden player's actual position.
                // Try the sensor boundary first; small systems may require a nearer valid point.
                for(int ring=0;ring<9&&!placed;ring++)
                {
                    float radius=Mathf.Max(600f,range*(1f-ring*.125f));
                    for(int k=0;k<24;k++)
                    {
                        Vector3 p=incident.LastPosition+Quaternion.AngleAxis(initialAngle+k*15f,Vector3.up)*Vector3.forward*radius;
                        if(!InJurisdiction(incident,p)||SystemAt(p)<0&&n.Authority!=Organization.Navy||!Clear(p,p,n)||galaxy.IsInPhysicalGravityWell(p)||ships.Exists(other=>!other.Retired&&(other.Position-p).sqrMagnitude<2500f))continue;
                        // Avoid sudden appearances in direct sight even if the suspect moved after the last fix.
                        Vector3 actual=incident.Suspect==null?trafficObserver:incident.Suspect.Position;
                        if((p-actual).sqrMagnitude<600f*600f)continue;
                        n.Position=n.PreviousPosition=n.A=n.B=p;
                        n.FlightHeading=(incident.LastPosition-p).normalized;placed=true;break;
                    }
                }
                if(!placed)continue;
                ships.Add(n);AssignIncident(n,incident);
                n.SecurityTracker=tracker;
                if(tracker)trackers++;else combat++;
            }
            incident.ResponseWaves++;
        }
        public bool PlayerIffActive;
        private int identifiedIffSystem=-1;
        internal bool PlayerStandingMasked(int system)=>PlayerIffActive&&!PlayerIffCompromised(system);
        internal int PlayerApparentStanding(int system)=>PlayerStandingMasked(system)?0:PlayerStandingTenths;
        internal bool PlayerIffCompromised(int system)=>system>=0&&identifiedIffSystem==system;
        internal bool CompletePlayerIdentityScan(Vector3 position,Npc scanner)
        {
            int system=SystemAt(position);
            if(system<0||scanner==null)return false;
            bool exposed=PlayerStandingMasked(system);
            if(exposed)
            {
                identifiedIffSystem=system;
                CivilianCrimeMessage?.Invoke(scanner.Authority+": IFF Scrambler detected. Standing mask compromised for this system visit.");
            }
            int authority=galaxy.Stars[system].UniComAuthority;
            // Mask discovery is not a crime. Only actual Standing restrictions can establish an incident.
            // Never add administrative CSP to an already active local Wanted incident.
            if(authority>0&&authority*100-PlayerApparentStanding(system)>=1100&&
                (playerIncident==null||!InJurisdiction(playerIncident,position)))
            {
                CivilianCrimeMessage?.Invoke(scanner.Authority+": Standing restriction identified by completed security scan.");
                ReportIncident(null,scanner,position,CrimeOffence.StandingRestriction);
            }
            return exposed;
        }
        public int PlayerStandingTenths; // Legacy field name: displayed Standing is hundredths.
        public event Action<int,string> PlayerStandingChanged;
        private void UpdateStandingRestriction(Vector3 observer)
        {
            if(!PlayerSecurityAvailable||PlayerCloaked)return;
            int system=SystemAt(observer);
            if(system<0)return;
            int authority=galaxy.Stars[system].UniComAuthority;
            if(authority<=0||authority*100-PlayerApparentStanding(system)<1100)return;
            if(playerIncident!=null&&InJurisdiction(playerIncident,observer))return;
            foreach(var n in ships)
            {
                if(n.Authority==Organization.None||n.TestEnemy||n.TestBattleSide!=0||n.HailRestrained||!ContactAvailable(n)||SystemAt(n.Position)!=system)continue;
                float range=Mathf.Min(VisualSightRange,n.Definition.sensorRange);
                if((n.Position-observer).sqrMagnitude>range*range)continue;
                CivilianCrimeMessage?.Invoke(n.Authority+": Standing restriction identified by visual contact ("+
                    (PlayerIffActive?"IFF previously exposed":"IFF inactive")+").");
                ReportIncident(null,n.Incident==null?n:null,observer,CrimeOffence.StandingRestriction);break;
            }
        }
        private void UpdateSecurity(Vector3 observer)
        {
            for(int i=incidents.Count-1;i>=0;i--)
            {
                var incident=incidents[i];var suspect=incident.Suspect;
                bool available=suspect==null?PlayerSecurityAvailable:ContactAvailable(suspect);
                Vector3 position=suspect==null?observer:suspect.Position;
                bool jurisdiction=InJurisdiction(incident,position);
                incident.Contact=false;incident.SensorContact=false;
                if(available&&jurisdiction)
                {
                    foreach(var n in ships)
                    {
                        if(n.Authority==Organization.None||n.TestEnemy||n.TestBattleSide!=0||n.HailRestrained||!ContactAvailable(n)||!InJurisdiction(incident,n.Position))continue;
                        if(SystemAt(n.Position)<0&&(incident.Level<4||n.Authority!=Organization.Navy))continue;
                        float distance=Vector3.Distance(n.Position,position);
                        if(suspect==null&&PlayerCloaked&&distance>25f)continue;
                        if(distance>n.Definition.sensorRange)continue;
                        incident.SensorContact=true;
                        if(distance<=VisualSightRange)incident.Contact=true;
                        float recruit=incident.Level==1?1500f:incident.Level==2?4000f:n.Definition.sensorRange;
                        if(distance<=Mathf.Min(recruit,n.Definition.sensorRange)&&(n.Incident==null||n.Incident==incident))AssignIncident(n,incident);
                    }
                }
                if(incident.SensorContact)
                {
                    incident.LastPosition=position;incident.LastVelocity=suspect==null?CombatTargetVelocity:suspect.Velocity;
                    incident.LastSensorContact=simulationTime;
                }
                if(incident.Contact)incident.LastContact=simulationTime;
                // Failure to comply is a single Level 1 -> 2 escalation, independent of detection.
                // Staying in the original system for two minutes qualifies; leaving resets progress.
                if(incident.Level==1)
                {
                    if(jurisdiction)incident.FailureToComplySeconds+=Step;
                    else incident.FailureToComplySeconds=0;
                    if(incident.FailureToComplySeconds>=120f)
                    {
                        AddCriminalSeverity(incident,CrimeOffence.FailureToComply);
                        if(incident==playerIncident)CivilianCrimeMessage?.Invoke("UniCom: Wanted Level 2 — failure to comply.");
                    }
                }
                float expiry=incident.Level<=3?300:incident.Level==4?1200:3600;
                bool ended=simulationTime-incident.LastContact>=expiry||suspect!=null&&suspect.Retired;
                foreach(var n in ships)if(n.Incident==incident&&(ended||!jurisdiction||!available||!InJurisdiction(incident,n.Position)||SystemAt(n.Position)<0&&(incident.Level<4||n.Authority!=Organization.Navy)))ReleaseIncident(n);
                if(ended){if(incident==playerIncident)playerIncident=null;incidents.RemoveAt(i);continue;}
                if(available&&jurisdiction&&simulationTime>=incident.NextResponse&&(incident.SensorContact||incident.ResponseWaves==0||simulationTime-incident.LastSensorContact<60f))
                {
                    int active=0;foreach(var n in ships)if(!n.Retired&&n.DedicatedResponder&&n.Incident==incident)active++;
                    int slots=ResponseCapacity(incident)-active;
                    if(slots>0)SpawnResponder(incident,slots);
                    incident.NextResponse=simulationTime+ResponseInterval(incident);
                }
            }
        }
        private readonly List<Npc> ships = new List<Npc>();
        private enum WorldEventKind { StationRaid, HeavyRaid, BridgeRaid, TransportPiracy, FleetBattle }
        private enum PiracyVariant { Scan, Chase, Duel }
        private sealed class WorldEvent
        {
            internal WorldEventKind Kind;
            internal GalaxyChunkPrototype.Body Site;
            internal Npc Transport,Pirate;
            internal PiracyVariant Piracy;
            internal float ContactAt=-1f,PirateClearAt=-1f,BattleOpenedAt=-1f;
            internal int System, ResponseTier;
            internal float Started;
            internal Vector3 Anchor;
            internal bool ReinforcementTried;
            internal GalaxyChunkPrototype.PirateOutfit Outfit;
            internal readonly List<Npc> Ships = new List<Npc>();
        }

        private readonly System.Random eventRandom;
        private readonly List<Npc> departingEventShips = new List<Npc>();
        private WorldEvent activeWorldEvent;
        private float nextWorldEvent;

        internal static GalaxyChunkPrototype.Body RaidStationTarget(Npc npc) =>
            npc.EventOutlaw && !npc.EventDeparting && npc.CombatOpponent==null && !npc.RaidRetaliates ? npc.RaidStation : null;

        private bool CanRaidStation(GalaxyChunkPrototype.Body station) =>
            station.Kind==GalaxyChunkPrototype.BodyKind.Station && !GalaxyChunkPrototype.IsOutlawStation(station.StationType) &&
            galaxy.Stars[station.SystemIndex].UniComAuthority>0;

        private bool CanRaidBridge(GalaxyChunkPrototype.Body bridge) =>
            bridge.Kind==GalaxyChunkPrototype.BodyKind.JumpBridge&&galaxy.Stars[bridge.SystemIndex].UniComAuthority>0;

        private void UpdateWorldEvents(Vector3 observer)
        {
            for(int i=departingEventShips.Count-1;i>=0;i--)
            {
                var departing=departingEventShips[i];
                float trackingRange=Mathf.Max(PlayerSensorRange,activationRange);
                if(departing.EventUsedDrive && (departing.Position-observer).sqrMagnitude>trackingRange*trackingRange &&
                    (departing.EventSystem<0 || SystemAt(departing.Position)!=departing.EventSystem))departing.Retired=true;
                if(departing.Retired)departingEventShips.RemoveAt(i);
            }
            if(activeWorldEvent==null)
            {
                if(simulationTime<nextWorldEvent)return;
                nextWorldEvent=simulationTime+eventRandom.Next(75,151);
                TryStartWorldEvent(observer);
                return;
            }

            var current=activeWorldEvent;
            if(current.Kind==WorldEventKind.TransportPiracy)UpdateTransportPiracy(current);
            else UpdateWorldCombat(current,observer);

            if(current.Ships.Exists(n=>!n.Retired&&!n.EventDeparting))return;
            activeWorldEvent=null;
            nextWorldEvent=simulationTime+eventRandom.Next(75,151);
        }

        private void UpdateWorldCombat(WorldEvent current,Vector3 observer)
        {
            float elapsed=simulationTime-current.Started;
            bool fleetBattle=current.Kind==WorldEventKind.FleetBattle;
            bool activeOutlaws=current.Ships.Exists(n=>n.EventOutlaw&&FightingWorldEvent(n));
            bool activeUniCom=current.Ships.Exists(n=>n.Authority!=Organization.None&&FightingWorldEvent(n));
            if(fleetBattle)
            {
                if(current.BattleOpenedAt<0f&&current.Ships.Exists(n=>n.EventOutlaw&&n.BattleShotFired)&&
                    current.Ships.Exists(n=>n.Authority!=Organization.None&&n.BattleShotFired))current.BattleOpenedAt=simulationTime;
                elapsed=current.BattleOpenedAt<0f?0f:simulationTime-current.BattleOpenedAt;
            }
            if(fleetBattle && elapsed>=50f && activeOutlaws && activeUniCom && !current.ReinforcementTried)
            {
                current.ReinforcementTried=true;
                if(eventRandom.Next(3)==0)TryAddFleetReinforcements(current,observer);
            }

            if(current.Site!=null && activeOutlaws)EscalateWorldEventResponse(current,elapsed);
            foreach(var n in current.Ships)
            {
                if(n.Retired||n.EventDeparting)continue;

                bool lowHull=n.CombatShields>=0f && n.CombatHull<n.Definition.hull*.55f;
                bool finished=fleetBattle ? elapsed>=180f || !activeUniCom || !activeOutlaws : elapsed>=150f;
                bool woundedWithdrawal=lowHull&&(fleetBattle?elapsed>=20f:n.EventOutlaw);
                if(n.Intent==CombatIntent.Escape || finished || woundedWithdrawal)
                {
                    BeginEventDeparture(n);
                    continue;
                }
                if(n.EventOutlaw || fleetBattle)SelectEventOpponent(current,n,observer);
            }
        }

        private static bool FightingWorldEvent(Npc n) => !n.Retired&&!n.EventDeparting&&n.Intent!=CombatIntent.Escape;

        private void BeginEventDeparture(Npc n)
        {
            if(n.Retired||n.EventDeparting)return;
            n.EventDeparting=true;
            n.CombatOpponent=null;
            n.PiracyShadowTarget=null;
            n.PiracyScanning=n.PiracyHolding=n.RaidRetaliates=false;
            BeginEscape(n);
            n.ReactionReadyAt=-1f;n.CombatRecognized=true;
            if(n.EventExitBridge==null)departingEventShips.Add(n);
        }

        private void TryStartWorldEvent(Vector3 observer)
        {
            int system=SystemAt(observer);
            if(system<0)
            {
                TryStartFleetBattle(observer);
                return;
            }
            var options=new List<WorldEventKind>();
            var stations=new List<GalaxyChunkPrototype.Body>();
            var bridges=new List<GalaxyChunkPrototype.Body>();
            if(galaxy.Stars[system].UniComAuthority>0 && ports.TryGetValue(system,out var local))
            {
                foreach(var port in local)
                {
                    if((port.Position-observer).sqrMagnitude>5000f*5000f)continue;
                    if(CanRaidStation(port))stations.Add(port);
                    if(port.Kind==GalaxyChunkPrototype.BodyKind.JumpBridge)bridges.Add(port);
                }
            }
            if(stations.Count>0){options.Add(WorldEventKind.StationRaid);options.Add(WorldEventKind.HeavyRaid);}
            if(bridges.Count>0)options.Add(WorldEventKind.BridgeRaid);
            if(galaxy.Stars[system].UniComAuthority>0)options.Add(WorldEventKind.TransportPiracy);
            while(options.Count>0)
            {
                int index=eventRandom.Next(options.Count);
                var kind=options[index];
                options.RemoveAt(index);
                if(kind==WorldEventKind.TransportPiracy)
                {
                    if(TryStartTransportPiracy(system,observer))return;
                    continue;
                }
                var sites=kind==WorldEventKind.BridgeRaid?bridges:stations;
                if(TryStartSiteRaid(kind,sites[eventRandom.Next(sites.Count)],observer))return;
            }
        }

        private void EscalateWorldEventResponse(WorldEvent current,float elapsed)
        {
            int tier=elapsed>=90f?2:elapsed>=40f?1:0;
            if(tier<=current.ResponseTier)return;
            current.ResponseTier=tier;
            foreach(var incident in incidents)
            {
                if(incident.Suspect==null||!current.Ships.Contains(incident.Suspect)||!FightingWorldEvent(incident.Suspect))continue;
                incident.CriminalSeverityPoints=Mathf.Max(incident.CriminalSeverityPoints,tier==1?100:300);
                incident.NextResponse=Mathf.Min(incident.NextResponse,simulationTime);
            }
        }

        public bool TriggerOutlawRaid(Vector3 observer,out string message,bool heavy=false)
        {
            GalaxyChunkPrototype.Body site=null;
            float nearest=500f*500f;
            foreach(var body in galaxy.Bodies)
            {
                if(!CanRaidStation(body)&&!CanRaidBridge(body))continue;
                float distance=(body.Position-observer).sqrMagnitude;
                if(distance>nearest)continue;
                site=body;nearest=distance;
            }
            if(site==null)
            {
                message="Move within 500 SU of a UniCom station or jump bridge to trigger an Outlaw raid.";
                return false;
            }
            if(activeWorldEvent!=null){message="A world event is already underway.";return false;}
            var kind=heavy?WorldEventKind.HeavyRaid:site.Kind==GalaxyChunkPrototype.BodyKind.JumpBridge?WorldEventKind.BridgeRaid:WorldEventKind.StationRaid;
            if(!TryStartSiteRaid(kind,site,observer))
            {message="Outlaw raid could not start. No clear approach or suitable raider hulls were available.";return false;}
            message="Outlaw raid triggered at "+site.Name+".";
            return true;
        }

        public bool TriggerPiracy(Vector3 observer,out string message)
        {
            if(activeWorldEvent!=null){message="A world event is already underway.";return false;}
            int system=SystemAt(observer);
            if(system>=0&&galaxy.Stars[system].UniComAuthority>0&&TryStartTransportPiracy(system,observer,forced:true))
            {message=EventLocationMessage("Piracy event triggered",observer);return true;}
            var nearby=galaxy.Stars.FindAll(star=>star.SystemIndex!=system&&star.UniComAuthority>0&&ports.ContainsKey(star.SystemIndex));
            nearby.Sort((a,b)=>(a.Position-observer).sqrMagnitude.CompareTo((b.Position-observer).sqrMagnitude));
            foreach(var star in nearby)
            {
                if(!TryStartTransportPiracy(star.SystemIndex,observer,forced:true))continue;
                message=EventLocationMessage("Piracy event triggered in "+star.Name,observer);
                return true;
            }
            message="Could not place a piracy event in open space in a UniCom system with a jump bridge.";
            return false;
        }

        private string EventLocationMessage(string label,Vector3 observer)
        {
            Vector3 offset=activeWorldEvent.Anchor-observer;
            float bearing=Mathf.Repeat(Mathf.Atan2(offset.x,offset.z)*Mathf.Rad2Deg,360f);
            return label+". "+offset.magnitude.ToString("N0")+" SU, bearing "+bearing.ToString("000")+"°.";
        }

        private WorldEvent CreateWorldEvent(WorldEventKind kind,int system,Vector3 anchor) =>
            new WorldEvent{Kind=kind,System=system,Anchor=anchor,Started=simulationTime,
                Outfit=(GalaxyChunkPrototype.PirateOutfit)eventRandom.Next(1,4)};

        private void ActivateWorldEvent(WorldEvent current)
        {
            activeWorldEvent=current;
            foreach(var n in current.Ships){n.Id=++nextId;ships.Add(n);}
        }

        private bool TryStartSiteRaid(WorldEventKind kind,GalaxyChunkPrototype.Body site,Vector3 observer)
        {
            var current=CreateWorldEvent(kind,site.SystemIndex,site.Position);
            current.Site=site;
            bool heavy=kind==WorldEventKind.HeavyRaid;
            bool pirates=eventRandom.Next(2)==0;
            int lightCount=heavy?eventRandom.Next(4,7):eventRandom.Next(2,4);
            if(!TryPlaceEventGroup(current,site.Position,observer,pirates?Npc.Allegiance.Pirate:Npc.Allegiance.Bandit,
                lightCount,heavy?"cruiser":null,0))return false;
            ActivateWorldEvent(current);

            if(SystemAt(observer)==current.System)
            {
                CivilianCrimeMessage?.Invoke("Outlaw lead: This is a raid! Power down and you won't get hurt!");
                CivilianCrimeMessage?.Invoke(site.Name+": Mayday! Outlaw ships inbound. Requesting immediate assistance.");
            }
            foreach(var raider in current.Ships)
            {
                var incident=ReportIncident(raider,null,raider.Position,CrimeOffence.CivilianAssault,raiseAlert:false);
                if(incident!=null)incident.NextResponse=simulationTime;
            }
            RaiseSecurityAlert(site.SystemIndex,CrimeOffence.CivilianAssault,quiet:true);
            return true;
        }

        private bool TryStartTransportPiracy(int system,Vector3 observer,bool forced=false)
        {
            if(!TryFindEventAnchor(system,observer,out var anchor)&&(!forced||!TryFindPiracyTestAnchor(system,observer,out anchor)))return false;
            var bridge=FindPiracyExit(system,anchor);
            if(bridge==null)return false;
            var current=CreateWorldEvent(WorldEventKind.TransportPiracy,system,anchor);
            current.Piracy=(PiracyVariant)eventRandom.Next(3);
            var transport=PickEventHull(catalog,"transport");
            if(transport==null)return false;
            var victim=CreateEventShip(current,transport,Npc.Allegiance.Civilian,Organization.None);
            victim.Role=Role.Hauler;
            victim.EventExitBridge=bridge;
            Vector3 course=Vector3.Cross(Vector3.up,anchor-galaxy.Stars[system].Position).normalized;
            if(!PlaceEventShip(current,victim,anchor,anchor+course*1800f,observer))return false;
            current.Transport=victim;
            if(!TryPlaceEventGroup(current,anchor,observer,Npc.Allegiance.Pirate,1,null,0))return false;
            ActivateWorldEvent(current);
            victim.Cargo.Add(Commodity.ManufacturedGoods,Mathf.FloorToInt(victim.Definition.cargoCapacity*.5f));
            current.Pirate=current.Ships.Find(n=>n.EventOutlaw);
            current.Pirate.PiracyShadowTarget=victim;
            return true;
        }

        private GalaxyChunkPrototype.Body FindPiracyExit(int system,Vector3 position)
        {
            GalaxyChunkPrototype.Body nearest=null;
            float best=float.PositiveInfinity;
            if(!ports.TryGetValue(system,out var local))return null;
            foreach(var port in local)
            {
                if(port.Kind!=GalaxyChunkPrototype.BodyKind.JumpBridge||!bridgePairs.ContainsKey(port))continue;
                float distance=(port.Position-position).sqrMagnitude;
                if(distance<best){nearest=port;best=distance;}
            }
            return nearest;
        }

        private void SendPiracyTransportToBridge(Npc transport)
        {
            if(transport.Retired||transport.EventDeparting)return;
            transport.EventExitBridge=FindPiracyExit(transport.EventSystem,transport.Position)??transport.EventExitBridge;
            BeginEventDeparture(transport);
            transport.Duty=Assignment.Commercial;
            transport.State=State.Transit;
            transport.Destination=transport.EventExitBridge;
            transport.A=transport.Position;
            transport.B=transport.EventExitBridge.Position;
            transport.GravityIntervals.Clear();BuildGravityIntervals(transport);
        }

        private void UpdateTransportPiracy(WorldEvent current)
        {
            var pirate=current.Pirate;
            var transport=current.Transport;
            if(transport.Retired){BeginEventDeparture(pirate);return;}
            if(pirate.Retired){SendPiracyTransportToBridge(transport);return;}
            float distance=(pirate.Position-transport.Position).sqrMagnitude;
            if(current.ContactAt<0f)
            {
                if(distance>90f*90f)return;
                current.ContactAt=simulationTime;
                if(SystemAt(trafficObserver)==current.System)
                {
                    CivilianCrimeMessage?.Invoke("Pirate: Cut your drive and hand over your cargo.");
                    CivilianCrimeMessage?.Invoke(transport.Definition.displayName+" transport: Mayday! We're being intercepted.");
                }
                if(current.Piracy==PiracyVariant.Scan)
                {
                    pirate.PiracyScanning=eventRandom.Next(4)!=0;
                    transport.PiracyHolding=true;
                }
                else
                {
                    pirate.PiracyShadowTarget=null;
                    SetEventOpponent(pirate,transport);
                    if(current.Piracy==PiracyVariant.Chase)SendPiracyTransportToBridge(transport);
                    else SetEventOpponent(transport,pirate);
                    var incident=ReportIncident(pirate,null,pirate.Position,CrimeOffence.CivilianAssault,raiseAlert:false);
                    if(incident!=null)incident.NextResponse=simulationTime+15f;
                    RaiseSecurityAlert(current.System,CrimeOffence.CivilianAssault,quiet:true);
                }
            }

            float elapsed=simulationTime-current.ContactAt;
            if(current.Piracy==PiracyVariant.Scan)
            {
                if(elapsed>=30f)BeginEventDeparture(pirate);
                if(!pirate.EventDeparting||distance<120f*120f)return;
                if(current.PirateClearAt<0f)current.PirateClearAt=simulationTime;
                if(simulationTime-current.PirateClearAt>=4f)SendPiracyTransportToBridge(transport);
            }
            else if(current.Piracy==PiracyVariant.Chase)
            {
                if(transport.Relativistic||elapsed>=30f)BeginEventDeparture(pirate);
            }
            else if(elapsed>=60f)
            {
                BeginEventDeparture(pirate);
                SendPiracyTransportToBridge(transport);
            }
        }

        public bool TriggerBattle(Vector3 observer,out string message)
        {
            if(activeWorldEvent!=null){message="A world event is already underway.";return false;}
            Vector3 anchor=FindNearestBattleAnchor(observer);
            if(PlaceFleetBattle(anchor,observer)) { message=EventLocationMessage("Interstellar battle triggered",observer);return true; }
            message="Could not place an interstellar battle. No clear space or suitable hulls were available.";
            return false;
        }

        private Vector3 FindNearestBattleAnchor(Vector3 observer)
        {
            int system=SystemAt(observer);
            Vector3 outward=system<0?Vector3.forward:observer-galaxy.Stars[system].Position;
            outward.y=0f;
            if(outward.sqrMagnitude<.001f)outward=Vector3.forward;
            Vector3 best=observer;
            float bestDistance=float.PositiveInfinity;
            for(int sample=0;sample<72;sample++)
            {
                Vector3 ray=Quaternion.AngleAxis(sample*5f,Vector3.up)*outward.normalized;
                float distance=900f;
                float previous;
                do
                {
                    previous=distance;
                    foreach(var star in galaxy.Stars)
                    {
                        Vector3 relative=star.Position-observer;
                        float projection=Vector3.Dot(relative,ray);
                        float radius=galaxy.SystemRadius(star.SystemIndex)+800f;
                        float halfChordSquared=radius*radius-(relative-ray*projection).sqrMagnitude;
                        if(halfChordSquared<=0f)continue;
                        float halfChord=Mathf.Sqrt(halfChordSquared);
                        if(distance>=projection-halfChord&&distance<=projection+halfChord)distance=projection+halfChord+2f;
                    }
                    // Continue through any overlapping system envelopes.
                }while(distance>previous&&distance<bestDistance);
                if(distance>=bestDistance)continue;
                best=observer+ray*distance;bestDistance=distance;
            }
            return best;
        }

        private void TryStartFleetBattle(Vector3 observer)
        {
            if(TryFindEventAnchor(-1,observer,out var anchor))PlaceFleetBattle(anchor,observer);
        }

        private bool PlaceFleetBattle(Vector3 anchor,Vector3 observer)
        {
            var current=CreateWorldEvent(WorldEventKind.FleetBattle,-1,anchor);
            var side=Quaternion.AngleAxis((float)eventRandom.NextDouble()*360f,Vector3.up)*Vector3.right;
            string heavy=eventRandom.Next(16)==0?"battlecruiser":eventRandom.Next(2)==0?"cruiser":null;
            if(!TryPlaceEventGroup(current,anchor+side*330f,observer,Npc.Allegiance.Pirate,eventRandom.Next(2,6),heavy,0)||
                !TryPlaceEventGroup(current,anchor-side*330f,observer,Npc.Allegiance.UniCom,eventRandom.Next(2,5),
                    eventRandom.Next(3)==0?"cruiser":null,0))return false;
            ActivateWorldEvent(current);
            return true;
        }

        private void TryAddFleetReinforcements(WorldEvent current,Vector3 observer)
        {
            int first=current.Ships.Count;
            var side=Quaternion.AngleAxis((float)eventRandom.NextDouble()*360f,Vector3.up)*Vector3.right;
            if(!TryPlaceEventGroup(current,current.Anchor+side*900f,observer,Npc.Allegiance.UniCom,0,"battleship",3))return;
            for(int i=first;i<current.Ships.Count;i++){var n=current.Ships[i];n.Id=++nextId;ships.Add(n);}
        }

        private bool TryFindEventAnchor(int system,Vector3 observer,out Vector3 anchor)
        {
            for(int i=0;i<24;i++)
            {
                var direction=Quaternion.AngleAxis((float)eventRandom.NextDouble()*360f,Vector3.up)*Vector3.forward;
                anchor=observer+direction*eventRandom.Next(900,2200);
                if(SystemAt(anchor)!=system||galaxy.IsInGravityWell(anchor))continue;
                if(system<0||IsMidSystemPiracyAnchor(system,anchor))return true;
            }
            anchor=default;
            return false;
        }

        private bool IsMidSystemPiracyAnchor(int system,Vector3 anchor)
        {
            float radius=galaxy.SystemRadius(system);
            float fraction=(anchor-galaxy.Stars[system].Position).sqrMagnitude/(radius*radius);
            return fraction>=.25f*.25f&&fraction<=.85f*.85f&&ports.TryGetValue(system,out var local)&&
                !local.Exists(p=>(p.Position-anchor).sqrMagnitude<2500f*2500f);
        }

        private bool TryFindPiracyTestAnchor(int system,Vector3 observer,out Vector3 anchor)
        {
            anchor=default;
            var star=galaxy.Stars[system];
            float radius=galaxy.SystemRadius(system);
            Vector3 outward=(observer-star.Position).normalized;
            if(outward.sqrMagnitude<.001f)outward=Vector3.forward;
            float nearest=float.PositiveInfinity;
            for(int ring=0;ring<6;ring++)
            for(int step=0;step<24;step++)
            {
                Vector3 p=star.Position+Quaternion.AngleAxis(step*15f,Vector3.up)*outward*(radius*(.3f+ring*.1f));
                float distance=(p-observer).sqrMagnitude;
                if(distance<900f*900f||distance>=nearest||!IsMidSystemPiracyAnchor(system,p)||
                    SystemAt(p)!=system||galaxy.IsInGravityWell(p))continue;
                anchor=p;nearest=distance;
            }
            return nearest<float.PositiveInfinity;
        }

        private Sprite PickEventHull(List<Sprite> pool,string type)
        {
            var choices=pool.FindAll(s=>type==null?
                s.name.StartsWith("ship_corvette_",StringComparison.Ordinal)||s.name.StartsWith("ship_frigate_",StringComparison.Ordinal):
                s.name.StartsWith("ship_"+type+"_",StringComparison.Ordinal));
            return choices.Count>0?choices[eventRandom.Next(choices.Count)]:null;
        }

        private bool TryPlaceEventGroup(WorldEvent current,Vector3 center,Vector3 observer,Npc.Allegiance faction,
            int lightCount,string heavyClass,int heavyCount)
        {
            bool authority=faction==Npc.Allegiance.UniCom;
            if(heavyClass!=null&&heavyCount==0)heavyCount=1;
            float bearing=(float)eventRandom.NextDouble()*360f;
            int first=current.Ships.Count;
            for(int i=0;i<lightCount+heavyCount;i++)
            {
                var sprite=PickEventHull(authority?authorityCatalog:catalog,i<heavyCount?heavyClass:null);
                // Rare outlaw heavy hulls are not in the ordinary civilian catalogue.
                if(sprite==null&&i<heavyCount&&!authority)
                    sprite=PickEventHull(new List<Sprite>(Resources.LoadAll<Sprite>("Ships")).FindAll(s=>!s.name.EndsWith("_unicom",StringComparison.Ordinal)),heavyClass);
                if(sprite==null){current.Ships.RemoveRange(first,current.Ships.Count-first);return false;}
                var organization=!authority?Organization.None:heavyClass=="battleship"?Organization.Navy:Organization.ComSec;
                var n=CreateEventShip(current,sprite,faction,organization);
                bool placed=false;
                for(int attempt=0;attempt<48;attempt++)
                {
                    Vector3 outward=Quaternion.AngleAxis(bearing+i*21f+attempt*15f,Vector3.up)*Vector3.forward;
                    float radius=current.Site!=null?400f+attempt/24*150f:current.Transport!=null?260f:160f+attempt/24*120f;
                    if(PlaceEventShip(current,n,center+outward*radius,current.Anchor,observer)){placed=true;break;}
                }
                if(!placed){current.Ships.RemoveRange(first,current.Ships.Count-first);return false;}
            }
            return true;
        }

        private Npc CreateEventShip(WorldEvent current,Sprite sprite,Npc.Allegiance faction,Organization organization)
        {
            var home=current.System>=0?galaxy.Stars[current.System]:galaxy.Stars[0];
            var n=new Npc{Home=home,Sprite=sprite,Definition=ShipDefinition.Resolve(sprite.name.Substring(5)),
                Affiliation=faction,Authority=organization,RaidStation=current.Site,EventParticipant=true,
                EventScriptedCombat=current.Kind==WorldEventKind.FleetBattle||current.Kind==WorldEventKind.TransportPiracy,
                Outfit=faction==Npc.Allegiance.Pirate?current.Outfit:GalaxyChunkPrototype.PirateOutfit.None,
                EventOutlaw=faction==Npc.Allegiance.Pirate||faction==Npc.Allegiance.Bandit,EventSystem=current.System,
                EventAnchor=current.Anchor,Duty=Assignment.Guard,State=State.Holding};
            n.InitializeProfile(faction==Npc.Allegiance.Civilian?ReactorProfile.CivilianIdle:ReactorProfile.MilitaryIdle);
            return n;
        }

        private bool PlaceEventShip(WorldEvent current,Npc n,Vector3 p,Vector3 target,Vector3 observer)
        {
            if(SystemAt(p)!=current.System||!Clear(p,p,n)||(p-observer).sqrMagnitude<300f*300f||
                ships.Exists(other=>!other.Retired&&(other.Position-p).sqrMagnitude<80f*80f)||
                current.Ships.Exists(other=>(other.Position-p).sqrMagnitude<80f*80f))return false;
            n.Position=n.PreviousPosition=n.A=p;n.B=target;n.FlightHeading=(target-p).normalized;
            current.Ships.Add(n);
            return true;
        }

        private void SelectEventOpponent(WorldEvent current,Npc n,Vector3 observer)
        {
            float rangeSquared=n.Definition.sensorRange*n.Definition.sensorRange;
            float playerDistance=(n.Position-observer).sqrMagnitude;
            if(!CombatTargetAvailable||playerDistance>rangeSquared||SystemAt(observer)!=current.System||
                PlayerCloaked&&playerDistance>25f*25f)n.RaidRetaliates=false;
            Npc target=null;
            int bestPriority=int.MaxValue;
            float bestDistance=rangeSquared;
            var candidates=current.Kind==WorldEventKind.FleetBattle?current.Ships:ships;
            foreach(var other in candidates)
            {
                if(other==n||other.TestEnemy||other.Relativistic||other.HailRestrained||!ContactAvailable(other))continue;
                int priority;
                if(current.Kind==WorldEventKind.FleetBattle)
                {
                    if(other.EventOutlaw==n.EventOutlaw||!FightingWorldEvent(other))continue;
                    priority=0;
                }
                else
                {
                    if(other.EventOutlaw)continue;
                    priority=other.Authority!=Organization.None?0:other.Affiliation==Npc.Allegiance.Civilian?1:2;
                }
                float distance=(other.Position-n.Position).sqrMagnitude;
                bool fleetBattle=current.Kind==WorldEventKind.FleetBattle;
                if(priority==2||priority>bestPriority||priority==bestPriority&&distance>=bestDistance||
                    !fleetBattle&&(distance>rangeSquared||SystemAt(other.Position)!=current.System))continue;
                target=other;bestPriority=priority;bestDistance=distance;
            }
            SetEventOpponent(n,target);
        }

        private static void SetEventOpponent(Npc n,Npc target)
        {
            if(n.CombatOpponent!=target)n.DecisionAt=0;
            n.CombatOpponent=target;
        }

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
            if(!CanInspect(n)||!PlayerInspectable||n.Relativistic||n.State==State.Docked||n.State==State.Jumping||distance>InspectionRadius(n)||Time.time<n.InspectionReady){n.InspectionUntil=0;n.InspectionRepeated=false;return false;}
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
        private void AdvanceTestEnemyPursuit(Npc n,float dt,Vector3 observer){bool old=n.TestAggressive;n.TestAggressive=true;AdvanceTestEnemy(n,dt,observer);n.TestAggressive=old;}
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

        private const float MinimumDriveLeg = 1000f;
        private const float FinalApproach = 500f;
        private const float DriveExitBraking = 700f;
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
        private void PlaceFleet(NavalFleet fleet,bool snap,float dt)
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
                    Vector3 desired=Vector3.ClampMagnitude(fleet.Heading*Mathf.Min(fleet.Speed,cap)+error*.8f,cap);
                    npc.Velocity=npc.Velocity.magnitude>cap+1f?Vector3.MoveTowards(npc.Velocity,desired,DriveExitBraking*dt):SteerVelocity(npc,desired,dt);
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
                bool ready=eligible&&fleet.Speed<=cruise+1f&&FlightRoute.WellClearance(galaxy,fleet.Position,goal)>500f+drive*dt+drive*drive/1400f+spoolTravel;
                for(int i=0;i<fleet.Members.Count;i++){
                    var member=fleet.Members[i];if(member.Retired)continue;
                    ready&=!galaxy.IsInGravityWell(member.Position)&&member.Velocity.magnitude<=member.Definition.maxSpeed*member.PropulsionFactor+1f&&Vector3.Angle(member.FlightHeading,fleet.Heading)<3f&&member.Cooldown<=0&&FlightRoute.WellClearance(galaxy,member.Position,goal+FormationOffset(fleet,i))>500f+drive*dt+drive*drive/1400f+spoolTravel;
                }
                if(!fleet.Driving)fleet.Spool=ready?fleet.Spool+dt:0f;
                bool rd=eligible&&(fleet.Driving||fleet.Spool>=Mathf.Max(.2f,spool));
                if(fleet.Driving&&!rd){fleet.Spool=0;foreach(var member in fleet.Members)member.Cooldown=Mathf.Max(member.Cooldown,member.Definition.rdCooldown);}
                foreach(var member in fleet.Members)member.ChargeProgress=!rd&&fleet.Spool>0?Mathf.Clamp01(fleet.Spool/Mathf.Max(.2f,spool)):0f;
                float desiredSpeed=rd?drive:Mathf.Min(cruise*.75f,Mathf.Sqrt(2f*20f*distance))*Mathf.Clamp01(1f-headingError/90f);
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
                PlaceFleet(fleet,false,dt);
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

        // Phase one uses prevalidated straight local corridors. No global path search
        // per ship or frame. A local holding leg is used if no port is reachable.
        private bool AssignRoute(Npc npc, List<GalaxyChunkPrototype.Body> ports)
        {
            var home = npc.Home;
            int offset = random.Next(ports.Count);
            for (int i = 0; i < ports.Count; i++)
            {
                var dest = ports[(i + offset) % ports.Count];
                if (dest == home) continue;
                Vector3 dir = (dest.Position - home.Position).normalized;
                float approachPadding=Mathf.Max(12f,Mathf.Max(5f,npc.Definition.visualLength*.5f)+2f);
                Vector3 a = home.Position + dir * (home.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge ? 40f : GalaxyChunkPrototype.ObstacleSurfaceDistance(home,dir,GalaxyChunkPrototype.IsUnityStation(home)?approachPadding:12f));
                Vector3 b = dest.Position - dir * (dest.Kind == GalaxyChunkPrototype.BodyKind.Station ?
                    GalaxyChunkPrototype.ObstacleSurfaceDistance(dest,-dir,GalaxyChunkPrototype.IsUnityStation(dest)?approachPadding:12f) : 40f);
                if (Vector3.Dot(b-a, dir) < 100f || FindNpcPath(a,b,npc)==null) continue;
                npc.A = a; npc.B = b; npc.Destination = dest; return true;
            }
            if (home.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge) return false;
            float angle = (float)random.NextDouble() * 360f;
            for (int i = 0; i < 24; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, angle + i * 15f, 0f) * Vector3.forward;
                Vector3 a = home.Position + dir * GalaxyChunkPrototype.ObstacleSurfaceDistance(home,dir,GalaxyChunkPrototype.IsUnityStation(home)?Mathf.Max(12f,Mathf.Max(5f,npc.Definition.visualLength*.5f)+2f):12f);
                Vector3 b = a + dir * (350f + (float)random.NextDouble() * 650f);
                if (!Clear(a,b,npc)) continue;
                npc.A = a; npc.B = b; npc.Destination = null; return true;
            }
            return false;
        }

        // Visibility graph over clearance rings around local obstacles.
        // Direct legs are cheap; graph search is only needed for blocked routes.
        private List<Vector3> FindNpcPath(Vector3 start, Vector3 goal, Npc npc)
        {
            float padding=Mathf.Max(5f,npc.Definition.visualLength*.5f);
            bool drive=npc.DrivePower>=2&&Vector3.Distance(start,goal)>MinimumDriveLeg;
            return FlightRoute.Plan(galaxy,start,goal,padding,drive)??(drive?FlightRoute.Plan(galaxy,start,goal,padding,false):null);
        }
        private void SetNpcPath(Npc npc,List<Vector3> path,Vector3 start,Vector3 goal)
        {
            npc.Path=path;npc.PathIndex=0;npc.PathGoal=goal;
            npc.PathReturning=npc.Returning;npc.SegmentStart=start;
        }
        private float SegmentDriveClearance(Npc npc,Vector3 goal)
        {
            Vector3 delta=goal-npc.Position;
            float length=delta.magnitude;
            if(length<.01f)return 0f;
            Vector3 dir=delta/length;
            float clear=length;
            foreach(var body in galaxy.Bodies)
            {
                if(body.Kind==GalaxyChunkPrototype.BodyKind.Station || body.Kind==GalaxyChunkPrototype.BodyKind.JumpBridge || body.Kind==GalaxyChunkPrototype.BodyKind.Wormhole)continue;
                Vector3 relative=body.Position-npc.Position;
                float projection=Vector3.Dot(relative,dir), radius=galaxy.DrivePlanningWellRadius(body);
                float perpendicular=(relative-dir*projection).sqrMagnitude;
                if(perpendicular>=radius*radius)continue;
                float half=Mathf.Sqrt(radius*radius-perpendicular);
                if(projection+half<0f)continue;
                clear=Mathf.Min(clear,Mathf.Max(0f,projection-half));
            }
            return clear;
        }

        private bool Clear(Vector3 a, Vector3 b, Npc npc)
        {
            Vector3 ab = b-a;
            foreach (var body in galaxy.Bodies)
            {
                if(!GalaxyChunkPrototype.IsFlightObstacle(body.Kind))continue;
                float t = Mathf.Clamp01(Vector3.Dot(body.Position-a, ab) / Mathf.Max(.001f, ab.sqrMagnitude));
                float padding=Mathf.Max(5f,npc.Definition.visualLength*.5f);
                if(GalaxyChunkPrototype.TryStardockSegmentClear(body,a,b,padding,out bool rectangleClear)){if(!rectangleClear)return false;continue;}
                float radius = body.Radius + padding;
                if((a-body.Position).sqrMagnitude<radius*radius&&Vector3.Dot(ab,a-body.Position)>=0&&ab.sqrMagnitude>.001f)continue;
                if ((body.Position - (a + ab*t)).sqrMagnitude < radius*radius) return false;
            }
            return true;
        }

        // Cache intersections with gravity wells along the fixed route, measured
        // in world units from A. The same intervals work in either direction.
        private void BuildGravityIntervals(Npc npc)
        {
            Vector3 ab = npc.B - npc.A;
            float length = ab.magnitude;
            if (length < 0.01f) return;
            Vector3 dir = ab / length;
            foreach (var body in galaxy.Bodies)
            {
                if (body.Kind == GalaxyChunkPrototype.BodyKind.Station ||
                    (body.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge || body.Kind == GalaxyChunkPrototype.BodyKind.Wormhole)) continue;
                Vector3 relative = body.Position - npc.A;
                float projection = Vector3.Dot(relative, dir);
                float radius = galaxy.DrivePlanningWellRadius(body);
                float perpendicular2 = (relative - dir * projection).sqrMagnitude;
                if (perpendicular2 > radius * radius) continue;
                float half = Mathf.Sqrt(Mathf.Max(0f, radius * radius - perpendicular2));
                float entry = projection - half, exit = projection + half;
                if (exit < 0f || entry > length) continue;
                npc.GravityIntervals.Add(new Vector2(Mathf.Max(0f, entry), Mathf.Min(length, exit)));
            }
        }

        private float ClearDriveDistance(Npc npc, float remaining)
        {
            float length = Vector3.Distance(npc.A, npc.B);
            float progress = npc.Returning ? remaining : length - remaining;
            float clear = remaining;
            foreach (var interval in npc.GravityIntervals)
            {
                if (progress >= interval.x && progress <= interval.y) return 0f;
                if (!npc.Returning && interval.x > progress)
                    clear = Mathf.Min(clear, interval.x - progress);
                else if (npc.Returning && interval.y < progress)
                    clear = Mathf.Min(clear, progress - interval.y);
            }
            return clear;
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
        private ShipDefinition flightReference;
        private Vector3 trafficObserver;
        private Vector3 AvoidTraffic(Npc n,Vector3 desired)
        {
            float speed=desired.magnitude;if(speed<.1f)return desired;
            Vector3 direction=desired/speed,side=Vector3.Cross(Vector3.up,direction);
            Vector3 correction=Vector3.zero;float slow=1f;
            void Consider(Vector3 position,Vector3 velocity,float safe){
                Vector3 separation=position-n.Position;
                Vector3 relative=desired-velocity;
                if(separation.sqrMagnitude>Mathf.Pow(safe+relative.magnitude*3f,2f))return;
                float t=Mathf.Clamp(Vector3.Dot(separation,relative)/Mathf.Max(.01f,relative.sqrMagnitude),0f,3f);
                Vector3 closest=separation-relative*t;
                if(closest.sqrMagnitude>=safe*safe)return;
                float urgency=(1f-closest.magnitude/safe)*(1f-t/4f);
                // Keep right on head-on encounters; otherwise move away from predicted crossing.
                float sign=Vector3.Dot(closest,side)>.2f?-1f:1f;
                if(Vector3.Dot(direction,velocity.normalized)<-.7f)sign=1f;
                correction+=side*sign*speed*urgency;
                slow=Mathf.Min(slow,Mathf.Clamp(1f-urgency*.8f,.15f,1f));
            }
            foreach(var other in ships){
                if(other==n||other.Retired||other.Relativistic||other.State==State.Docked||other.State==State.Jumping)continue;
                Consider(other.Position,other.Velocity,Mathf.Max(12f,(n.Definition.visualLength+other.Definition.visualLength)*.65f));
            }
            Consider(trafficObserver,Vector3.zero,Mathf.Max(12f,n.Definition.visualLength*.65f+5f));
            Vector3 result=Vector3.ClampMagnitude(desired*slow+correction,speed);
            if(!Clear(n.Position,n.Position+result*1.5f,n)){
                Vector3 alternate=Vector3.ClampMagnitude(desired*slow-correction,speed);
                result=Clear(n.Position,n.Position+alternate*1.5f,n)?alternate:Vector3.zero;
            }
            return result;
        }
        private Vector3 SteerVelocity(Npc n,Vector3 desired,float dt)
        {
            if(flightReference==null)flightReference=ShipDefinition.Resolve("shuttle_cherub");
            var d=n.Definition;
            float mass=Mathf.Max(.1f,d.CurrentMass),length=Mathf.Max(.1f,d.visualLength);
            if(n.FlightHeading.sqrMagnitude<.01f)n.FlightHeading=n.Velocity.sqrMagnitude>.01f?n.Velocity.normalized:desired.sqrMagnitude>.01f?desired.normalized:Vector3.forward;
            float turnFactor=Mathf.Sqrt(50f/mass)*5f/length;
            float turnAccel=Mathf.Max(.1f,d.angularAcceleration*turnFactor);
            float turnBrake=Mathf.Max(.1f,d.angularBraking*Mathf.Max(.85f,turnFactor)*1.8f);
            float maxTurn=d.maxTurnRate*Mathf.Sqrt(5f/length);
            Vector3 facing=n.Intent!=CombatIntent.Routine&&n.Intent!=CombatIntent.Escape&&n.CombatHeading.sqrMagnitude>.01f?n.CombatHeading:desired;
            float angle=facing.sqrMagnitude>.01f?Vector3.SignedAngle(n.FlightHeading,facing,Vector3.up):0f;
            float targetTurn=Mathf.Sign(angle)*Mathf.Min(maxTurn,Mathf.Sqrt(2f*turnBrake*Mathf.Abs(angle)));
            n.AngularVelocity=Mathf.MoveTowards(n.AngularVelocity,targetTurn,(Mathf.Abs(targetTurn)<Mathf.Abs(n.AngularVelocity)?turnBrake:turnAccel)*dt);
            float turn=n.AngularVelocity*dt;
            if(Mathf.Abs(angle)<Mathf.Abs(turn)&&Mathf.Sign(angle)==Mathf.Sign(turn)){turn=angle;n.AngularVelocity=0;}
            n.FlightHeading=Quaternion.AngleAxis(turn,Vector3.up)*n.FlightHeading;
            Vector3 right=Vector3.Cross(Vector3.up,n.FlightHeading);
            desired=AvoidTraffic(n,desired);
            Vector3 error=desired-n.Velocity;
            float power=n.PropulsionFactor*d.sublightUpgradeFactor;
            float referenceMass=Mathf.Max(.1f,flightReference.CurrentMass);
            float forward=flightReference.forwardThrust/referenceMass*power;
            float reverse=flightReference.reverseThrust/referenceMass*power;
            float lateral=flightReference.lateralThrust/referenceMass*power;
            float z=Vector3.Dot(error,n.FlightHeading),x=Vector3.Dot(error,right);
            Vector3 v=n.Velocity+n.FlightHeading*Mathf.Clamp(z,-reverse*dt,forward*dt)+right*Mathf.Clamp(x,-lateral*dt,lateral*dt);
            v.y=0;
            return v;
        }
        public float ObservedEnemyStrength=1f;
        public float ObservedEnemyFireRange;
        public bool CombatTargetAvailable;
        public Vector3 CombatTargetVelocity;
        internal static bool ContactAvailable(Npc n)=>n!=null&&!n.Retired&&n.State!=State.Docked&&n.State!=State.Jumping;
        internal static bool CombatAllies(Npc a,Npc b)
        {
            if(a==null||b==null)return false;
            if(a.EventOutlaw&&b.EventOutlaw)return true;
            if(a.TestBattleSide!=0&&b.TestBattleSide!=0)return a.TestBattleSide==b.TestBattleSide;
            return (a.Authority!=Organization.None||a.Affiliation==Npc.Allegiance.UniCom)
                &&(b.Authority!=Organization.None||b.Affiliation==Npc.Allegiance.UniCom);
        }
        private void ClearCombatReaction(Npc n)
        {
            n.ReactionReadyAt=-1f;n.CombatRecognized=false;n.ForceEscapeAfterReaction=false;
        }
        private void BeginEscape(Npc n)
        {
            if(n.Intent==CombatIntent.Escape&&!n.EscapeCompleted)return;
            StopNpcDrive(n);n.Intent=CombatIntent.Escape;n.EscapeUntil=simulationTime+18f;
            n.SecurityTravel=false;n.SecurityRoute=null;
            n.EscapeRoute=null;n.EscapeDriving=false;n.EscapeCompleted=false;n.Path=null;
        }
        private void RequestCombatReaction(Npc n,bool forceEscape=false)
        {
            if(n==null||n.Retired||n.HailRestrained)return;
            if(n.CombatRecognized||n.Intent!=CombatIntent.Routine)
            {
                n.CombatRecognized=true;n.ReactionReadyAt=-1f;
                if(forceEscape){n.ForceEscapeAfterReaction=false;BeginEscape(n);}
                return;
            }
            n.ForceEscapeAfterReaction|=forceEscape;
            if(!n.ReactionPending)n.ReactionReadyAt=simulationTime+UnityEngine.Random.Range(2f,4f);
        }
        internal void NoticeNpcThreat(Npc victim,Npc attacker,bool attacked)
        {
            if(victim==null||victim.Retired||victim.HailAbandoned||attacker!=null&&(attacker.Retired||CombatAllies(victim,attacker)))return;
            if(victim.EventParticipant&&attacker==null&&attacked)victim.RaidRetaliates=true;
            if(victim.HailEscapePending)return; // Repeated hits cannot restart recognition.
            if(victim.HailCompliant||victim.HailPoweredDown)
            {
                if(!attacked)return;
                // Break the agreement on actual attack, but retain the physical hold until recognition.
                victim.HailCompliant=false;victim.HailEscapePending=true;
                ClearCombatReaction(victim);
                victim.ReactionReadyAt=simulationTime+UnityEngine.Random.Range(2f,4f);
                victim.CombatOpponent=attacker;victim.CombatAlert=attacker==null;
                Retain(victim,PersistenceReason.Attack,125f);
                CivilianCrimeMessage?.Invoke(victim.Definition.displayName+": You violated our surrender! We are breaking off.");
                return;
            }
            if(attacker!=null)
            {
                if(victim.CombatOpponent!=attacker&&victim.CanRespondToCombat)victim.DecisionAt=0;
                victim.CombatOpponent=attacker;
            }
            else victim.CombatAlert=true;
            victim.ThreatUntil=Mathf.Max(victim.ThreatUntil,simulationTime+6f);
            bool commercialEscape=attacked&&victim.Authority==Organization.None&&!victim.TestEnemy&&!victim.EventScriptedCombat&&victim.Affiliation!=Npc.Allegiance.Pirate&&
                (victim.Role==Role.Merchant||victim.Role==Role.Hauler);
            RequestCombatReaction(victim,commercialEscape);
        }
        private void AssessCombat(Npc n,Vector3 observer)
        {
            if(n.HailEscapePending)
            {
                if(n.Retired||!ContactAvailable(n))return;
                if(simulationTime<n.ReactionReadyAt)return;
                n.HailEscapePending=false;n.HailPoweredDown=false;n.HailForcedEscape=true;
                n.ReactionReadyAt=-1f;n.CombatRecognized=true;n.ForceEscapeAfterReaction=false;n.DecisionAt=0;
                BeginEscape(n);return;
            }
            if(n.HailRestrained||n.EventDeparting)return;
            if(!ContactAvailable(n)){n.CombatOpponent=null;n.InspectionOpponent=null;ClearCombatReaction(n);return;}
            if(!ContactAvailable(n.CombatOpponent)||CombatAllies(n,n.CombatOpponent))n.CombatOpponent=null;
            AssignBattleOpponent(n);
            var opponent=n.CombatOpponent;
            var stationTarget=RaidStationTarget(n);
            if(n.Incident!=null)observer=n.Incident.LastPosition;else if(opponent!=null)observer=opponent.Position;
            else if(stationTarget!=null)observer=stationTarget.Position;
            float distance=Vector3.Distance(n.Position,observer);
            bool visible=CombatTargetAvailable&&(!PlayerCloaked||distance<=25f);
            bool directThreat=n.Incident!=null||opponent!=null||stationTarget!=null||visible&&(n.RaidRetaliates||n.CombatAlert||n.ModuleHostile||n.TestAggressive||simulationTime<n.ThreatUntil);
            bool threatened=directThreat||n.FleetSupport;
            if(n.Intent==CombatIntent.Escape&&!n.EscapeCompleted&&(n.EventDeparting||n.HailForcedEscape||n.Authority==Organization.None||n.HailNextDemand>0))return;
            if(!threatened&&!n.ForceEscapeAfterReaction)
            {
                // A brief loss of contact cannot restart recognition after repeated attacks.
                if(n.ReactionPending&&simulationTime<n.ReactionReadyAt)return;
                if(n.Intent!=CombatIntent.Routine){StopNpcDrive(n);n.Path=null;}
                n.Intent=CombatIntent.Routine;n.SecurityTravel=false;n.EscapeDriving=false;n.EscapeRoute=null;ClearCombatReaction(n);return;
            }
            if(!n.CombatRecognized)
            {
                RequestCombatReaction(n);
                if(simulationTime<n.ReactionReadyAt)return;
                n.ReactionReadyAt=-1f;n.CombatRecognized=true;n.DecisionAt=0;
                n.InspectionOpponent=null;n.InspectionUntil=0;n.InspectionRepeated=false;
                if(n.ForceEscapeAfterReaction){n.ForceEscapeAfterReaction=false;BeginEscape(n);return;}
            }
            if(n.FleetSupport&&!directThreat){n.Intent=CombatIntent.Regroup;return;}
            n.SecurityTravel=n.Incident!=null&&(!n.Incident.Contact||distance>VisualSightRange||(n.Incident.Suspect==null?PlayerRelativistic:n.Incident.Suspect.Relativistic));
            if(n.SecurityTravel){n.Intent=CombatIntent.Pursue;n.CombatHeading=Vector3.zero;return;}
            if(n.Incident!=null)n.SecurityRoute=null;
            if(simulationTime<n.DecisionAt)return;
            n.DecisionAt=simulationTime+2f;
            if(n.EventScriptedCombat&&opponent!=null)
            {
                n.Intent=distance>n.FireRange*.8f?CombatIntent.Pursue:CombatIntent.Engage;
                return;
            }
            float hull=n.CombatShields<0?1f:n.CombatHull/Mathf.Max(1,n.Definition.hull);
            float shield=n.CombatShields<0?1f:n.CombatShields/Mathf.Max(1,n.Definition.shields);
            float ammo=1f;
            float strength=(n.Definition.hull+n.Definition.shields)*Mathf.Max(1,n.Definition.FireControlCapacity);
            float support=0;
            foreach(var ally in ships)if(ally!=n&&!ally.Retired&&ally.Authority==n.Authority&&n.Authority!=Organization.None&&Vector3.Distance(ally.Position,n.Position)<250f)support+=.2f;
            float ratio=strength/Mathf.Max(1,opponent!=null?(opponent.Definition.hull+opponent.Definition.shields)*Mathf.Max(1,opponent.Definition.FireControlCapacity):ObservedEnemyStrength)*(hull*.65f+shield*.35f)*(1f+Mathf.Min(1,support));
            if(n.NeverRetreat){n.Intent=distance>Mathf.Max(20f,n.FireRange*.8f)?CombatIntent.Pursue:CombatIntent.Engage;return;}
            bool civilian=n.Authority==Organization.None&&n.Affiliation!=Npc.Allegiance.Pirate&&!n.TestEnemy&&!n.EventOutlaw;
            if(stationTarget!=null){n.Intent=distance>n.FireRange*.8f?CombatIntent.Pursue:CombatIntent.Engage;return;}
            float courage=n.Authority==Organization.Navy?.22f:n.Authority==Organization.ComSec?.35f:.5f;
            if(n.Authority==Organization.None&&((civilian&&n.Id%2==0)||hull<courage||ammo<.08f||ratio<.18f)){
                BeginEscape(n);return;
            }
            if(n.Authority!=Organization.None){
                if(n.Incident!=null&&n.SecurityTracker&&hull>.35f){n.Intent=CombatIntent.Pursue;return;}
                float withdrawalHull=n.Authority==Organization.Navy?.30f:n.Authority==Organization.ComSec?.45f:.60f;
                float withdrawalRatio=n.Authority==Organization.Navy?.30f:n.Authority==Organization.ComSec?.45f:.65f;
                bool withdrawing=n.Intent==CombatIntent.Withdraw;
                bool withdraw=hull<withdrawalHull||ammo<.08f||ratio<withdrawalRatio||shield<(withdrawing?.45f:.12f);
                n.Intent=withdraw?CombatIntent.Withdraw:ratio<.8f?CombatIntent.Defend:distance>n.FireRange*.8f?CombatIntent.Pursue:CombatIntent.Engage;
            }else n.Intent=hull<.65f||shield<.2f?CombatIntent.Withdraw:ratio<.65f?CombatIntent.Defend:distance>n.Definition.FireControlRange*.8f?CombatIntent.Pursue:CombatIntent.Engage;
        }
        private void StopNpcDrive(Npc n)
        {
            if(n.Relativistic||n.Spool>0)n.Cooldown=Mathf.Max(n.Cooldown,n.Definition.rdCooldown);
            n.Relativistic=false;n.Spool=0;n.EscapeDriving=false;
        }
        private void CombatMove(Npc n,Vector3 desired,float dt)
        {
            float cap=Mathf.Max(1,n.Definition.maxSpeed*n.PropulsionFactor);
            n.Velocity=n.Velocity.magnitude>cap+1f?Vector3.MoveTowards(n.Velocity,Vector3.ClampMagnitude(desired,cap),DriveExitBraking*dt):SteerVelocity(n,desired,dt);
            Vector3 v=n.Velocity;
            n.Position=galaxy.ResolveMovement(n.Position,n.Position+v*dt,Mathf.Max(1.8f,n.Definition.visualLength*.5f),ref v);
            n.Velocity=v;
        }
        private void AdvanceEscape(Npc n,float dt,Vector3 observer)
        {
            if(n.EventDeparting)observer=n.EventSystem>=0?n.Home.Position:n.EventAnchor;
            Vector3 away=n.Position-observer;away.y=0;if(away.sqrMagnitude<.01f)away=Vector3.forward;away.Normalize();
            if(n.EventDeparting&&n.EscapeRoute!=null&&n.EscapeIndex>=n.EscapeRoute.Count)n.EscapeRoute=null;
            if(n.EscapeRoute!=null&&n.EscapeIndex>=n.EscapeRoute.Count){StopNpcDrive(n);CombatMove(n,Vector3.zero,dt);if(n.Velocity.magnitude<2f){n.EscapeCompleted=true;n.HailForcedEscape=false;n.Intent=CombatIntent.Routine;n.CombatAlert=false;n.ThreatUntil=0;n.Path=null;n.DecisionAt=simulationTime+3f;}return;}
            if(n.EscapeRoute==null){
                n.EscapeIndex=0;
                for(int i=0;i<7;i++){
                    Vector3 dir=Quaternion.AngleAxis(i==0?0:((i+1)/2)*30f*(i%2==0?-1:1),Vector3.up)*away;
                    Vector3 goal=n.EventDeparting
                        ? n.Position+dir*Mathf.Max(PlayerSensorRange+4000f,n.EventSystem>=0?galaxy.SystemRadius(n.EventSystem)+3000f:0f)
                        : n.Position+dir*5000f;
                    var route=n.EventDeparting
                        ? FindNpcPath(n.Position,goal,n)
                        : FlightRoute.Plan(galaxy,n.Position,goal,Mathf.Max(10,n.Definition.visualLength),true);
                    if(route!=null){n.EscapeRoute=route;n.EscapeGoal=goal;break;}
                }
            }
            Vector3 delta=n.EscapeRoute!=null&&n.EscapeIndex<n.EscapeRoute.Count?n.EscapeRoute[n.EscapeIndex]-n.Position:away*1000f;
            if(delta.magnitude<20f&&n.EscapeRoute!=null){n.EscapeIndex++;StopNpcDrive(n);CombatMove(n,Vector3.zero,dt);return;}
            Vector3 dir2=delta.normalized;
            // Plan for the intended drive profile, but spool and move using only effective power.
            float plannedDrive=n.Definition.rdInSystemSpeed*ReactorRules.Factor(6);
            float plannedSpool=Mathf.Max(.2f,n.Definition.rdSpoolTime*ReactorRules.Spool(6));
            float spoolTravel=n.Relativistic?0f:n.Definition.maxSpeed*Mathf.Max(0f,plannedSpool-n.Spool);
            float clearance=FlightRoute.WellClearance(galaxy,n.Position,n.Position+delta);
            bool safe=!galaxy.IsInGravityWell(n.Position)&&clearance>500f+plannedDrive*dt+plannedDrive*plannedDrive/1400f+spoolTravel;
            if(!safe||n.Cooldown>0){
                StopNpcDrive(n);
                CombatMove(n,dir2*n.Definition.maxSpeed*n.PropulsionFactor,dt);return;
            }
            n.EscapeDriving=true;
            float cruise=n.Definition.maxSpeed*n.PropulsionFactor;
            if(n.DrivePower<2)
            {
                if(n.Relativistic)StopNpcDrive(n);
                n.EscapeDriving=true;n.Spool=0;
                CombatMove(n,dir2*cruise,dt);return;
            }
            float drive=n.EventDeparting&&!galaxy.IsInsideSolarSystem(n.Position)
                ? n.Definition.maxSpeed*n.Definition.rdInterstellarMultiplier*n.DriveFactor
                : n.Definition.rdInSystemSpeed*n.DriveFactor;
            float spoolDuration=Mathf.Max(.2f,n.Definition.rdSpoolTime*ReactorRules.Spool(n.DrivePower));
            float actualSpoolTravel=n.Relativistic?0f:cruise*Mathf.Max(0f,spoolDuration-n.Spool);
            bool actualClear=clearance>500f+drive*dt+drive*drive/1400f+actualSpoolTravel;
            if(n.Relativistic&&!actualClear){StopNpcDrive(n);CombatMove(n,dir2*cruise,dt);return;}
            if(!n.Relativistic){
                CombatMove(n,dir2*cruise,dt);
                if(actualClear&&Vector3.Angle(n.FlightHeading,dir2)<3f&&n.Velocity.magnitude<=cruise+1f&&!galaxy.IsInGravityWell(n.Position))n.Spool+=dt;else n.Spool=0;
                n.ChargeProgress=n.Spool>0?Mathf.Clamp01(n.Spool/spoolDuration):0f;
                if(n.Spool>=spoolDuration){n.Relativistic=true;n.Spool=0;n.ChargeProgress=0;if(n.EventDeparting){n.EventUsedDrive=true;DriveEngagements++;}}
                return;
            }
            n.FlightHeading=dir2;n.Velocity=dir2*Mathf.MoveTowards(n.Velocity.magnitude,drive,220f*dt);
            Vector3 next=n.Position+dir2*Mathf.Min(delta.magnitude,n.Velocity.magnitude*dt);
            if(Clear(n.Position,next,n)){n.Position=next;}else{n.Relativistic=false;n.EscapeDriving=false;n.Spool=0;n.EscapeRoute=null;n.Velocity=Vector3.zero;}
        }
        private static float CombatMountWeight(AuthoredWeaponMount m)
        {
            var d=WeaponDefinition.Get(m.weapon);
            return d.Damage*(m.weapon==WeaponKind.Missile?Mathf.Max(1,m.salvo):1)/Mathf.Max(.1f,d.Reload+d.BeamDuration)*(m.group==WeaponGroup.Primary?1.3f:m.group==WeaponGroup.Tertiary?.35f:1f);
        }
        private static float PreferredCombatDistance(Npc n)
        {
            var a=n.Armament;float sum=0,weight=0;
            if(a!=null)foreach(var m in a.mounts){float w=CombatMountWeight(m);sum+=WeaponDefinition.Get(m.weapon).Range*w;weight+=w;}
            return Mathf.Max(n.Definition.visualLength*2+8,weight>0?sum/weight*.65f:50f);
        }
        private static Vector3 ChooseCombatHeading(Npc n,Vector3 toward,float distance)
        {
            var a=n.Armament;if(a==null||a.mounts.Length==0)return toward;
            float best=float.NegativeInfinity;Vector3 heading=toward;
            for(int i=0;i<36;i++){
                float offset=i*10f;Vector3 candidate=Quaternion.AngleAxis(-offset,Vector3.up)*toward;
                float score=0;
                foreach(var m in a.mounts){
                    var d=WeaponDefinition.Get(m.weapon);
                    float error=Mathf.Abs(Mathf.DeltaAngle(m.bearing,offset));
                    if(error>m.arc*.5f)continue;
                    float reach=distance<=d.Range?1f:Mathf.Clamp01(d.Range/Mathf.Max(1,distance))*.45f;
                    score+=CombatMountWeight(m)*reach*(.8f+.2f*(1-error/Mathf.Max(1,m.arc*.5f)));
                }
                score-=Vector3.Angle(n.FlightHeading,candidate)*.025f;
                if(score>best){best=score;heading=candidate;}
            }
            return heading;
        }
        private void AdvanceSecurityPursuit(Npc n,float dt)
        {
            var incident=n.Incident;
            if(incident==null)return;
            Vector3 target=incident.LastPosition;
            if(incident.SensorContact)n.SecuritySearchIndex=0;
            else
            {
                if(n.SecuritySearchIndex==0&&(n.Position-target).sqrMagnitude<120f*120f)n.SecuritySearchIndex=1;
                if(n.SecuritySearchIndex>0)
                {
                    float radius=Mathf.Min(1000f,250f+100f*n.SecuritySearchIndex);
                    target+=Quaternion.AngleAxis(n.Id*137.5f+n.SecuritySearchIndex*137.5f,Vector3.up)*Vector3.forward*radius;
                    if((n.Position-target).sqrMagnitude<100f*100f)n.SecuritySearchIndex++;
                    if(!InJurisdiction(incident,target)){n.SecuritySearchIndex++;target=incident.LastPosition;}
                }
            }
            if(!InJurisdiction(incident,target)){StopNpcDrive(n);CombatMove(n,Vector3.zero,dt);return;}
            if(n.SecurityRoute!=null&&n.SecurityRouteIndex>=n.SecurityRoute.Count)n.SecurityRoute=null;
            bool moved=(target-n.SecurityRouteGoal).sqrMagnitude>250f*250f;
            if(simulationTime>=n.SecurityNextPlan&&(n.SecurityRoute==null||moved))
            {
                n.SecurityNextPlan=simulationTime+1.5f;
                n.SecurityRoute=FindNpcPath(n.Position,target,n);n.SecurityRouteIndex=0;n.SecurityRouteGoal=target;
            }
            Vector3 goal=n.SecurityRoute!=null&&n.SecurityRouteIndex<n.SecurityRoute.Count?n.SecurityRoute[n.SecurityRouteIndex]:target;
            if(n.SecurityRoute==null&&!Clear(n.Position,goal,n)){StopNpcDrive(n);CombatMove(n,Vector3.zero,dt);return;}
            Vector3 delta=goal-n.Position;delta.y=0;
            float distance=delta.magnitude;
            if(distance<25f&&n.SecurityRoute!=null&&n.SecurityRouteIndex+1<n.SecurityRoute.Count)
            {n.SecurityRouteIndex++;goal=n.SecurityRoute[n.SecurityRouteIndex];delta=goal-n.Position;delta.y=0;distance=delta.magnitude;}
            if(distance<2f){StopNpcDrive(n);CombatMove(n,Vector3.zero,dt);return;}
            Vector3 dir=delta/distance;
            n.CombatHeading=dir;
            float cruise=Mathf.Max(1f,n.Definition.maxSpeed*n.PropulsionFactor);
            float driveSpeed=Mathf.Max(cruise,n.Definition.rdInSystemSpeed*n.DriveFactor);
            float exitDistance=VisualSightRange+Mathf.Max(0f,(driveSpeed*driveSpeed-cruise*cruise)/(2f*DriveExitBraking))+driveSpeed*dt;
            float clear=SegmentDriveClearance(n,goal);
            float spoolDuration=Mathf.Max(.2f,n.Definition.rdSpoolTime*ReactorRules.Spool(n.DrivePower));
            float spoolDistance=cruise*Mathf.Max(0f,spoolDuration-n.Spool);
            bool safe=n.DrivePower>=2&&!galaxy.IsInGravityWell(n.Position)&&distance>exitDistance&&clear>exitDistance;
            bool eligible=safe&&n.Cooldown<=0f&&distance>exitDistance+spoolDistance&&clear>exitDistance+spoolDistance+driveSpeed*2f;
            if(n.Relativistic&&(!safe||Vector3.Angle(n.FlightHeading,dir)>25f))StopNpcDrive(n);
            if(!n.Relativistic)
            {
                float brake=Mathf.Max(1f,n.Definition.brakingThrust/n.Definition.CurrentMass*n.PropulsionFactor);
                float desired=Mathf.Min(cruise,Mathf.Sqrt(2f*brake*distance));
                CombatMove(n,dir*desired,dt);
                if(eligible&&Vector3.Angle(n.FlightHeading,dir)<3f&&n.Velocity.magnitude<=cruise+1f)n.Spool+=dt;else n.Spool=0;
                n.ChargeProgress=n.Spool>0?Mathf.Clamp01(n.Spool/spoolDuration):0f;
                if(n.Spool>=spoolDuration){n.Relativistic=true;n.Spool=0;n.ChargeProgress=0;DriveEngagements++;}
                return;
            }
            n.FlightHeading=dir;n.Velocity=dir*Mathf.MoveTowards(n.Velocity.magnitude,driveSpeed,220f*dt);
            Vector3 next=n.Position+dir*Mathf.Min(distance,n.Velocity.magnitude*dt);
            if(Clear(n.Position,next,n)&&InJurisdiction(incident,next))n.Position=next;
            else{StopNpcDrive(n);n.SecurityRoute=null;}
        }
        private void AdvanceTestEnemy(Npc npc,float dt,Vector3 observer)
        {
            if(npc.EventDeparting&&npc.EventExitBridge!=null){Advance(npc,dt);return;}
            if(ContactAvailable(npc.PiracyShadowTarget))
            {
                var transport=npc.PiracyShadowTarget;
                Vector3 deltaToTransport=transport.Position-npc.Position;
                float correction=(deltaToTransport.magnitude-60f)*.85f;
                CombatMove(npc,transport.Velocity+deltaToTransport.normalized*correction,dt);
                return;
            }
            if(npc.PiracyHolding){CombatMove(npc,Vector3.zero,dt);return;}
            if(npc.Incident!=null)observer=npc.Incident.LastPosition;else if(ContactAvailable(npc.CombatOpponent))observer=npc.CombatOpponent.Position;
            var stationTarget=RaidStationTarget(npc);
            if(stationTarget!=null)observer=stationTarget.Position;
            if(npc.Incident!=null&&npc.SecurityTravel){AdvanceSecurityPursuit(npc,dt);return;}
            if(npc.NeverRetreat&&!npc.HailForcedEscape&&(npc.Intent==CombatIntent.Escape||npc.Intent==CombatIntent.Withdraw)){StopNpcDrive(npc);npc.EscapeRoute=null;npc.Intent=CombatIntent.Engage;}
            if(npc.Intent==CombatIntent.Escape){AdvanceEscape(npc,dt,observer);return;}
            if(npc.Relativistic)StopNpcDrive(npc);
            if(npc.Intent==CombatIntent.Routine)
            {
                Vector3 course=npc.B-npc.Position;
                bool cruising=npc.EventParticipant&&npc.Role==Role.Hauler&&course.sqrMagnitude>100f;
                CombatMove(npc,cruising?course.normalized*(npc.Definition.maxSpeed*npc.PropulsionFactor*.35f):Vector3.zero,dt);
                return;
            }
            Vector3 delta=observer-npc.Position;delta.y=0;
            float distance=delta.magnitude;Vector3 toward=distance>.01f?delta/distance:Vector3.forward;
            bool withdrawing=npc.Intent==CombatIntent.Withdraw&&!npc.NeverRetreat;
            float enemyRange=ContactAvailable(npc.CombatOpponent)?npc.CombatOpponent.FireRange:ObservedEnemyFireRange;
            float preferred=PreferredCombatDistance(npc);
            if(npc.EventParticipant&&npc.EventSystem<0&&npc.FireRange>0f)preferred=Mathf.Min(preferred,npc.FireRange*.65f);
            if(npc.Incident!=null&&npc.SecurityTracker&&!withdrawing)preferred=Mathf.Min(preferred,170f);
            if(withdrawing)preferred=Mathf.Max(preferred,enemyRange*1.15f+15f);
            float speed=npc.Definition.maxSpeed*npc.PropulsionFactor;
            float radial=Mathf.Clamp((distance-preferred)*.8f,-speed,speed);
            if(withdrawing)radial=Mathf.Min(radial,-speed*.35f);
            Vector3 tangent=Vector3.Cross(Vector3.up,toward)*(npc.Id%2==0?1:-1);
            bool light=npc.Definition.shipType=="shuttle"||npc.Definition.shipType=="corvette";
            float orbit=light?.55f:.22f;
            if(npc.Intent==CombatIntent.Defend)orbit=Mathf.Max(orbit,.45f);
            if(distance>preferred*1.6f)orbit*=.25f;
            Vector3 targetVelocity=ContactAvailable(npc.CombatOpponent)?npc.CombatOpponent.Velocity:stationTarget!=null?Vector3.zero:CombatTargetVelocity;
            npc.CombatHeading=ChooseCombatHeading(npc,toward,distance);
            Vector3 desired=toward*radial+tangent*speed*orbit+targetVelocity*.8f;
            CombatMove(npc,Vector3.ClampMagnitude(desired,speed),dt);
        }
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

        private bool BeginNpcUndock(Npc npc, GalaxyChunkPrototype.Body station)
        {
            float angle=(float)random.NextDouble()*360f;
            float padding=Mathf.Max(5f,npc.Definition.visualLength*.5f);
            Vector3 goal=npc.Returning ? npc.A : npc.B;
            Vector3 start=npc.Position,end=npc.Position;
            bool found=false;
            List<Vector3> path=null;
            for(int i=0;i<36;i++)
            {
                Vector3 dir=Quaternion.Euler(0f,angle+i*10f,0f)*Vector3.forward;
                start=station.Position+dir*(GalaxyChunkPrototype.ObstacleSurfaceDistance(station,dir,padding)+.5f);
                end=start+dir*40f;
                if(!Clear(start,end,npc) || (path=FindNpcPath(end,goal,npc))==null)continue;
                found=true;break;
            }
            if(!found)
            {
                Vector3 dir=(npc.Position-station.Position).normalized;
                if(dir.sqrMagnitude<.01f)dir=Vector3.forward;
                start=station.Position+dir*(GalaxyChunkPrototype.ObstacleSurfaceDistance(station,dir,padding)+.5f);end=start+dir*40f;
                if(!Clear(start,end,npc) || (path=FindNpcPath(end,goal,npc))==null)
                {
                    return false;
                }
            }
            npc.Position=npc.PreviousPosition=start;
            npc.UndockEnd=end;npc.Undocking=true;
            SetNpcPath(npc,path,end,goal);
            npc.Velocity=Vector3.zero;npc.Relativistic=false;npc.Spool=0f;
            if(npc.Returning)npc.B=end;else npc.A=end;
            npc.GravityIntervals.Clear();BuildGravityIntervals(npc);
            return true;
        }
        private void AdvanceNpcUndock(Npc npc,float dt)
        {
            Vector3 delta=npc.UndockEnd-npc.Position;
            float speed=Mathf.Max(8f,Mathf.Min(30f,npc.Definition.maxSpeed*npc.PropulsionFactor));
            if(delta.magnitude<=speed*dt)
            {
                npc.Position=npc.UndockEnd;npc.Velocity=Vector3.zero;npc.Undocking=false;
                return;
            }
            npc.Velocity=SteerVelocity(npc,delta.normalized*Mathf.Min(speed,Mathf.Sqrt(10f*delta.magnitude)),dt);
            Vector3 next=npc.Position+npc.Velocity*dt;
            if(Clear(npc.Position,next,npc))npc.Position=next;else npc.Velocity=Vector3.zero;
        }
        private void Advance(Npc npc, float dt)
        {
            if (npc.Duty == Assignment.Guard) return;
            if (npc.Duty == Assignment.Orbit)
            {
                float orbitalSpeed = npc.Definition.maxSpeed * npc.PropulsionFactor;
                npc.OrbitAngle += orbitalSpeed * dt / Mathf.Max(1f, npc.OrbitRadius);
                npc.Position = npc.Home.Position + new Vector3(Mathf.Cos(npc.OrbitAngle), 0f, Mathf.Sin(npc.OrbitAngle)) * npc.OrbitRadius;
                npc.Velocity = (npc.Position - npc.PreviousPosition) / dt;
                return;
            }
            if (npc.Undocking) { AdvanceNpcUndock(npc,dt); return; }
            // Cooldown advances once per simulation tick, including combat and fleets.
            if (npc.State == State.Jumping)
            {
                npc.Wait -= dt;
                if (npc.Wait > 0f) return;
                CompleteNpcJump(npc);
                return;
            }
            if (npc.State != State.Transit)
            {
                npc.Wait -= dt;
                if (npc.Wait > 0f) return;
                // Station turnaround represents unloading/loading contracted goods.
                // A holding point or gate is not a station and cannot refill cargo.
                if (npc.State == State.Docked)
                {
                    var station = npc.Returning ? npc.Home : npc.Destination;
                    if(npc.Returning && !IsPersistent(npc))
                    {
                        npc.Retired=true;
                        return;
                    }
                    npc.Returning = !npc.Returning;
                    if(!BeginNpcUndock(npc,station))
                    {
                        npc.Returning = !npc.Returning;
                        npc.Wait = 5f + (float)random.NextDouble()*10f;
                        return;
                    }
                    LoadContractCargo(npc,station,npc.Returning ? npc.Home : npc.Destination);
                    npc.State = State.Transit;
                    return;
                }
                if (npc.Returning && !IsPersistent(npc)) { npc.Retired = true; return; }
                npc.Returning = !npc.Returning;
                npc.State = State.Transit;
            }
            Vector3 destination = npc.Returning ? npc.A : npc.B;
            if(npc.Path==null || npc.PathReturning!=npc.Returning || npc.PathGoal!=destination || npc.PathIndex>=npc.Path.Count)
                SetNpcPath(npc,FindNpcPath(npc.Position,destination,npc),npc.Position,destination);
            if(npc.Path==null){npc.Velocity=Vector3.zero;npc.Relativistic=false;npc.Spool=0f;return;}
            Vector3 goal=npc.Path[npc.PathIndex];
            Vector3 delta = goal - npc.Position;
            float distance = delta.magnitude;
            float brake = Mathf.Max(1f, npc.Definition.brakingThrust / npc.Definition.CurrentMass*npc.PropulsionFactor);
            float accel = Mathf.Max(1f, npc.Definition.forwardThrust / npc.Definition.CurrentMass*npc.PropulsionFactor);
            float cruise = Mathf.Max(1f, npc.Definition.maxSpeed * npc.PropulsionFactor);
            float driveSpeed = Mathf.Max(cruise, npc.Definition.rdInSystemSpeed*npc.DriveFactor);
            float exitDistance = FinalApproach + Mathf.Max(0f,
                (driveSpeed * driveSpeed - cruise * cruise) / (2f * DriveExitBraking)) + driveSpeed * dt;
            float clearDistance = SegmentDriveClearance(npc,goal);
            float wellExitDistance = Mathf.Max(0f,
                (driveSpeed * driveSpeed - cruise * cruise) / (2f * DriveExitBraking)) +
                driveSpeed * dt + 20f;
            float spoolDistance = cruise * Mathf.Max(0f, (npc.Definition.rdSpoolTime*ReactorRules.Spool(npc.DrivePower)) - npc.Spool);
            bool eligible = npc.DrivePower>=2 && npc.Destination != null && !galaxy.IsInGravityWell(npc.Position) &&
                Vector3.Distance(npc.SegmentStart,goal) >= MinimumDriveLeg &&
                distance > exitDistance + spoolDistance &&
                clearDistance > wellExitDistance + spoolDistance + driveSpeed * 2f &&
                driveSpeed > cruise && npc.Cooldown <= 0f;
            if (npc.Relativistic && (galaxy.IsInGravityWell(npc.Position)||distance <= exitDistance || clearDistance <= wellExitDistance))
            {
                npc.Relativistic = false;
                npc.Cooldown = Mathf.Max(0f,npc.Definition.rdCooldown);
            }
            if (!npc.Relativistic)
            {
                float duration=Mathf.Max(.2f,npc.Definition.rdSpoolTime*ReactorRules.Spool(npc.DrivePower));
                bool aligned=Vector3.Angle(npc.FlightHeading,delta)<3f;
                if(eligible&&aligned&&npc.Velocity.magnitude<=cruise+1f)npc.Spool+=dt;else npc.Spool=0;
                npc.ChargeProgress=npc.Spool>0?Mathf.Clamp01(npc.Spool/duration):0f;
                if (eligible && npc.Spool >= duration)
                {
                    npc.Relativistic = true;
                    npc.Spool = 0f;npc.ChargeProgress=0;
                    DriveEngagements++;
                }
            }
            float desired = Mathf.Min(cruise, Mathf.Sqrt(2f * brake * distance));
            if(!npc.Relativistic&&npc.PathIndex+1<npc.Path.Count){
                Vector3 onward=npc.Path[npc.PathIndex+1]-goal;
                float corner=Vector3.Angle(delta,onward);
                float cornerSpeed=cruise*Mathf.Clamp01(1f-corner/120f);
                desired=Mathf.Min(cruise,Mathf.Sqrt(cornerSpeed*cornerSpeed+2f*brake*distance));
                if(corner<60f&&Clear(npc.Position,npc.Path[npc.PathIndex+1],npc)&&distance<Mathf.Max(12f,npc.Velocity.magnitude*.5f)){
                    npc.PathIndex++;npc.SegmentStart=npc.Position;return;
                }
            }
            float current = npc.Velocity.magnitude;
            float speed = npc.Relativistic ? Mathf.MoveTowards(current,driveSpeed,220f*dt) : Mathf.MoveTowards(current, desired,
                (current > cruise ? DriveExitBraking : desired < current ? brake : accel) * dt);
            if (distance <= Mathf.Max(2f, speed * dt) && (npc.Relativistic || npc.Velocity.magnitude<Mathf.Max(5f,brake*dt*2f)))
            {
                npc.Position = goal;
                npc.Velocity = Vector3.zero;
                npc.Relativistic = false;
                npc.Spool = 0f;
                npc.PathIndex++;
                if(npc.PathIndex<npc.Path.Count){npc.SegmentStart=goal;return;}
                npc.Path=null;
                if (npc.Duty == Assignment.Patrol)
                {
                    npc.Returning = !npc.Returning;
                    return;
                }
                var arrival = npc.Returning ? npc.Home : npc.Destination;
                if (arrival != null && arrival.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge)
                {
                    gateActivated?.Invoke(arrival,false);
                    Departures++;
                    if(npc.EventExitBridge!=null&&npc.Visual!=null)npc.Visual.gameObject.SetActive(false);
                    if (npc.EventExitBridge==null && IsPersistent(npc) && bridgePairs.TryGetValue(arrival, out var receiving))
                    {
                        npc.ReceivingBridge = receiving;
                        npc.State = State.Jumping;
                        npc.Wait = 2.5f;
                        if (npc.Visual != null) UnityEngine.Object.Destroy(npc.Visual.gameObject);
                        npc.Visual = null;
                    }
                    else npc.Retired = true;
                    return;
                }
                npc.State = arrival != null && arrival.Kind == GalaxyChunkPrototype.BodyKind.Station ?
                    State.Docked : State.Holding;
                npc.Wait = 5f + (float)random.NextDouble() * 15f;
                return;
            }
            if(npc.Relativistic){
                npc.FlightHeading=delta.normalized;
                npc.Velocity=delta.normalized*speed;
            }else if(current>cruise){
                npc.Velocity=Vector3.MoveTowards(npc.Velocity,delta.normalized*desired,DriveExitBraking*dt);
            }else{
                npc.Velocity=SteerVelocity(npc,delta.normalized*desired,dt);
            }
            Vector3 next=npc.Position+npc.Velocity*dt;
            if(Clear(npc.Position,next,npc))npc.Position=next;
            else{npc.Velocity=Vector3.zero;npc.Relativistic=false;npc.Spool=0;npc.Path=null;}
        }

        private void CompleteNpcJump(Npc npc)
        {
            var receiving = npc.ReceivingBridge;
            gateActivated?.Invoke(receiving,true);
            int previousSystem = npc.Home.SystemIndex;
            npc.Home = receiving;
            if (!AssignRoute(npc, ports[receiving.SystemIndex]))
            {
                // Preserve identity even if the receiving system has no clear onward route.
                Vector3 inward = (galaxy.Stars[receiving.SystemIndex].Position - receiving.Position).normalized;
                npc.A = receiving.Position + inward * 40f;
                npc.B = npc.A + inward * 350f;
                npc.Destination = null;
                if (!Clear(npc.A, npc.B, npc)) npc.B = npc.A;
            }
            populations[previousSystem]--;
            populations[receiving.SystemIndex]++;
            npc.GravityIntervals.Clear();
            BuildGravityIntervals(npc);
            npc.Position = npc.PreviousPosition = npc.A;
            npc.Velocity = Vector3.zero;
            npc.Returning = false;
            npc.ReceivingBridge = null;
            npc.Path=null;
            npc.State = State.Transit;
            Arrivals++;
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
