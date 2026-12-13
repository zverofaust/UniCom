using System;
using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    // NPC combat: threat reactions, assessment, escape, security pursuit and attack flying.
    public sealed partial class WorldTraffic
    {
        private void AdvanceTestEnemyPursuit(Npc n,float dt,Vector3 observer){bool old=n.TestAggressive;n.TestAggressive=true;AdvanceTestEnemy(n,dt,observer);n.TestAggressive=old;}

        public float ObservedEnemyStrength=1f;
        public float ObservedEnemyFireRange;
        public bool CombatTargetAvailable;
        public Vector3 CombatTargetVelocity;
        // A ship backing its fleet, or answering another ship's offence, is not fighting the player.
        internal bool RespondingToNpcOnly(Npc n)=>n.Incident!=null&&n.Incident.Suspect!=null||
            n.FleetSupport&&n.Intent==CombatIntent.Regroup&&
            fleets.Exists(f=>f.Members.Contains(n)&&f.Members.Exists(m=>m.CombatOpponent!=null));
        internal static bool ContactAvailable(Npc n)=>n!=null&&!n.Retired&&!n.Data&&n.State!=State.Docked&&n.State!=State.Jumping;
        internal static bool CombatAllies(Npc a,Npc b)
        {
            if(a==null||b==null)return false;
            if(a.EventOutlaw&&b.EventOutlaw)return true;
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
        // Attacking one outlaw turns every outlaw near it, and those in the same event, on the player.
        private const float OutlawAlertRange=1000f;
        internal static bool IsOutlaw(Npc n)=>!n.TestEnemy&&(n.EventOutlaw||n.Affiliation==Npc.Allegiance.Bandit||n.Affiliation==Npc.Allegiance.Pirate);
        private readonly List<Npc> provokedOutlaws=new List<Npc>();
        internal IReadOnlyList<Npc> ProvokeOutlaws(Npc victim)
        {
            provokedOutlaws.Clear();
            if(victim==null||!IsOutlaw(victim))return provokedOutlaws;
            bool inEvent=activeWorldEvent!=null&&activeWorldEvent.Ships.Contains(victim);
            foreach(var n in ships)
            {
                if(n.Retired||n.HailRestrained||n.EventDeparting||!IsOutlaw(n))continue;
                if(n!=victim&&!(inEvent&&activeWorldEvent.Ships.Contains(n))&&
                    (!ContactAvailable(n)||(n.Position-victim.Position).sqrMagnitude>OutlawAlertRange*OutlawAlertRange))continue;
                n.ProvokedByPlayer=n.CombatAlert=true;
                if(n.EventParticipant)n.RaidRetaliates=true;
                RequestCombatReaction(n);
                provokedOutlaws.Add(n);
            }
            return provokedOutlaws;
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
            bool commercialEscape=attacked&&(victim.Authority==Organization.None||victim.GovernmentHauler)&&!victim.TestEnemy&&!victim.EventScriptedCombat&&victim.Affiliation!=Npc.Allegiance.Pirate&&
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
            var opponent=n.CombatOpponent;
            var stationTarget=RaidStationTarget(n);
            if(n.Incident!=null)observer=n.Incident.LastPosition;else if(opponent!=null)observer=opponent.Position;
            else if(stationTarget!=null)observer=stationTarget.Position;
            float distance=Vector3.Distance(n.Position,observer);
            bool visible=CombatTargetAvailable&&(!PlayerCloaked||distance<=CloakDecloakRadius);
            bool directThreat=n.Incident!=null||opponent!=null||stationTarget!=null||visible&&(n.RaidRetaliates||n.CombatAlert||n.ModuleHostile||n.TestAggressive||simulationTime<n.ThreatUntil);
            bool threatened=directThreat||n.FleetSupport;
            if(n.Intent==CombatIntent.Escape&&!n.EscapeCompleted&&(n.EventDeparting||n.HailForcedEscape||n.Authority==Organization.None||n.GovernmentHauler||n.HailNextDemand>0))return;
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
                n.InspectionOpponent=null;n.InspectionUntil=0;n.InspectionRepeated=false;n.InspectionHailed=false;
                if(n.ForceEscapeAfterReaction){n.ForceEscapeAfterReaction=false;BeginEscape(n);return;}
            }
            // Any threat it reacts to means flight, never an attack.
            if(n.GovernmentHauler){BeginEscape(n);return;}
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
        private void CombatMove(Npc n,Vector3 desired,float dt,Vector3 face=default)
        {
            float cap=Mathf.Max(1,n.Definition.maxSpeed*n.PropulsionFactor);
            n.Velocity=n.Velocity.magnitude>cap+1f?Vector3.MoveTowards(n.Velocity,Vector3.ClampMagnitude(desired,cap),DriveExitBraking*dt):SteerVelocity(n,desired,dt,face);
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
            // A departing ship in deep space never plans to stop, so it needs no braking distance (#67).
            bool deepSpaceDeparture=n.EventDeparting&&!galaxy.IsInsideSolarSystem(n.Position);
            bool safe=!galaxy.IsInGravityWell(n.Position)&&(deepSpaceDeparture?clearance>500f:clearance>500f+plannedDrive*dt+plannedDrive*plannedDrive/1400f+spoolTravel);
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
            float drive=n.Definition.rdInSystemSpeed*n.DriveFactor;
            float spoolDuration=Mathf.Max(.2f,n.Definition.rdSpoolTime*ReactorRules.Spool(n.DrivePower));
            float actualSpoolTravel=n.Relativistic?0f:cruise*Mathf.Max(0f,spoolDuration-n.Spool);
            bool actualClear=deepSpaceDeparture?clearance>500f+drive*dt:clearance>500f+drive*dt+drive*drive/1400f+actualSpoolTravel;
            if(n.Relativistic&&!actualClear){StopNpcDrive(n);CombatMove(n,dir2*cruise,dt);return;}
            if(!n.Relativistic){
                bool preparing=actualClear&&!galaxy.IsInGravityWell(n.Position);
                if(preparing)CombatMove(n,Vector3.zero,dt,dir2);else CombatMove(n,dir2*cruise,dt);
                if(preparing&&Vector3.Angle(n.FlightHeading,dir2)<3f)n.Spool+=dt;else n.Spool=0;
                n.ChargeProgress=n.Spool>0?Mathf.Clamp01(n.Spool/spoolDuration):0f;
                if(n.Spool>=spoolDuration&&StoppedForDeparture(n)){n.Relativistic=true;n.Spool=0;n.ChargeProgress=0;if(n.EventDeparting){n.EventUsedDrive=true;DriveEngagements++;}}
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
                CombatMove(n,eligible?Vector3.zero:dir*desired,dt,dir);
                if(eligible&&Vector3.Angle(n.FlightHeading,dir)<3f)n.Spool+=dt;else n.Spool=0;
                n.ChargeProgress=n.Spool>0?Mathf.Clamp01(n.Spool/spoolDuration):0f;
                if(n.Spool>=spoolDuration&&StoppedForDeparture(n)){n.Relativistic=true;n.Spool=0;n.ChargeProgress=0;DriveEngagements++;}
                return;
            }
            n.FlightHeading=dir;n.Velocity=dir*Mathf.MoveTowards(n.Velocity.magnitude,driveSpeed,220f*dt);
            Vector3 next=n.Position+dir*Mathf.Min(distance,n.Velocity.magnitude*dt);
            if(Clear(n.Position,next,n)&&InJurisdiction(incident,next))n.Position=next;
            else{StopNpcDrive(n);n.SecurityRoute=null;}
        }
        private void AdvanceTestEnemy(Npc npc,float dt,Vector3 observer)
        {
            if(AdvanceEncounterShip(npc,dt,observer))return;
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
            if(stationTarget!=null){HoldRaidPosition(npc,dt,stationTarget);return;}
            Vector3 delta=observer-npc.Position;delta.y=0;
            float distance=delta.magnitude;Vector3 toward=distance>.01f?delta/distance:Vector3.forward;
            bool withdrawing=npc.Intent==CombatIntent.Withdraw&&!npc.NeverRetreat;
            float enemyRange=ContactAvailable(npc.CombatOpponent)?npc.CombatOpponent.FireRange:ObservedEnemyFireRange;
            float preferred=PreferredCombatDistance(npc);
            if(npc.EventParticipant&&npc.EventSystem<0&&npc.FireRange>0f)preferred=Mathf.Min(preferred,npc.FireRange*.65f);
            if(npc.Incident!=null&&npc.SecurityTracker&&!withdrawing)preferred=Mathf.Min(preferred,170f);
            if(withdrawing)preferred=Mathf.Max(preferred,enemyRange*1.15f+15f);
            Vector3 targetVelocity=ContactAvailable(npc.CombatOpponent)?npc.CombatOpponent.Velocity:stationTarget!=null?Vector3.zero:CombatTargetVelocity;
            SteerCombatPosition(npc,dt,observer,toward,distance,preferred,withdrawing,targetVelocity);
        }
    }
}
