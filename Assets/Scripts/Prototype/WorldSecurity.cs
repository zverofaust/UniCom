using System;
using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    // Security and crime: offences, Wanted incidents, witnesses and reports, security alerts, responders and Standing checks.
    public sealed partial class WorldTraffic
    {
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
            if(victim==null||victim.TestEnemy||(victim.ReputationOffences&offence)!=0)return;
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
            if(victim==null||victim.Retired||victim.TestEnemy||victim.EventOutlaw||victim.Affiliation==Npc.Allegiance.Pirate)return false;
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
                if(n==victim||n.Authority==Organization.None||n.HailRestrained||n.TestEnemy||!ContactAvailable(n)||n.Relativistic||SystemAt(n.Position)!=system)continue;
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
            if(victim==null||victim.Retired||victim.TestEnemy)return false;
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

        internal void ReportNpcCrime(Npc suspect,Npc witness)
        {
            if(suspect==null||witness==null||suspect.EventOutlaw)return;
            ReportVictimOffences(suspect,witness,witness,suspect.Position,witness.Authority==Organization.None?CrimeOffence.CivilianAssault:CrimeOffence.AuthorityAssault);
        }
        private void AssignIncident(Npc n,SecurityIncident incident){
            if(n.HailRestrained||n.EventDeparting||n.Authority==Organization.None||n.GovernmentHauler||!ContactAvailable(n)||n.Incident==incident)return;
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
            // A ship already on its way out keeps going: stopping it here would strand it.
            if(n.EventDeparting){n.Incident=null;n.SecurityTravel=false;n.SecurityRoute=null;n.ModuleHostile=false;return;}
            bool reacted=n.CanRespondToCombat||n.Intent!=CombatIntent.Routine;
            n.Incident=null;n.CombatOpponent=null;n.ModuleHostile=false;n.CombatAlert=false;n.ThreatUntil=0;n.Intent=CombatIntent.Routine;
            n.SecurityTravel=false;n.SecurityRoute=null;ClearCombatReaction(n);
            if(reacted){n.Path=null;StopNpcDrive(n);}
            if(n.DedicatedResponder&&!n.HailRestrained)BeginResponderDeparture(n);
        }
        // A UniCom ship deals with what is in front of it before chasing what has fled.
        private const float LocalEngageRange=1000f;
        private static bool Fleeing(Npc n)=>n.Relativistic||n.EventDeparting||n.Intent==CombatIntent.Escape;
        private bool StillWorthFighting(Npc n)
        {
            var suspect=n.Incident.Suspect;
            if(suspect==null)return PlayerSecurityAvailable&&!PlayerRelativistic&&(n.Position-trafficObserver).sqrMagnitude<=LocalEngageRange*LocalEngageRange;
            return ContactAvailable(suspect)&&!suspect.HailRestrained&&!Fleeing(suspect)&&(n.Position-suspect.Position).sqrMagnitude<=LocalEngageRange*LocalEngageRange;
        }
        // The nearest other suspect close by and still fighting, or none.
        private SecurityIncident LocalThreatFor(Npc n,SecurityIncident current)
        {
            SecurityIncident best=null;
            float range=Mathf.Min(LocalEngageRange,n.Definition.sensorRange),nearest=range*range;
            foreach(var other in incidents)
            {
                var suspect=other.Suspect;
                if(other==current||suspect==null||!ContactAvailable(suspect)||suspect.HailRestrained||Fleeing(suspect))continue;
                if(!InJurisdiction(other,n.Position)||!InJurisdiction(other,suspect.Position))continue;
                float distance=(n.Position-suspect.Position).sqrMagnitude;
                if(distance<=nearest){nearest=distance;best=other;}
            }
            return best;
        }
        private void Retarget(Npc n,SecurityIncident threat)
        {
            bool tracker=n.SecurityTracker;
            if(n.Incident!=null&&n.Incident.Suspect==null)n.ModuleHostile=false;
            AssignIncident(n,threat);
            n.SecurityTracker=tracker;
        }
        private void PreferLocalThreats()
        {
            foreach(var n in ships)
            {
                if(n.Retired||n.Incident==null||n.HailRestrained||n.EventDeparting||StillWorthFighting(n))continue;
                var threat=LocalThreatFor(n,n.Incident);
                if(threat!=null)Retarget(n,threat);
            }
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
        private bool CanInspect(Npc n)=>!n.GovernmentHauler&&(n.Authority==Organization.PACE||n.Authority==Organization.ComSec);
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
                var choices=authorityCatalog.FindAll(x=>tracker?(ShipCatalogue.IsType(x,"corvette")||ShipCatalogue.IsType(x,"frigate")):
                    ShipCatalogue.IsType(x,type)||(type=="battleship"&&ShipCatalogue.IsType(x,"dreadnought")));
                if(choices.Count==0)choices=authorityCatalog.FindAll(x=>ShipCatalogue.IsType(x,"frigate")||ShipCatalogue.IsType(x,"corvette"));
                if(choices.Count==0)continue;
                if(tracker)choices.Sort((a,b)=>ShipDefinition.Resolve(ShipCatalogue.IdOf(b)).maxSpeed.CompareTo(ShipDefinition.Resolve(ShipCatalogue.IdOf(a)).maxSpeed));
                var sprite=choices[random.Next(tracker?Mathf.Min(3,choices.Count):choices.Count)];
                var n=new Npc{Id=++nextId,Home=galaxy.Stars[incident.System],Definition=ShipDefinition.Resolve(ShipCatalogue.IdOf(sprite)),Sprite=sprite,Authority=incident.Level>=4?Organization.Navy:Organization.ComSec,Affiliation=Npc.Allegiance.UniCom,State=State.Transit,Duty=Assignment.Guard,DedicatedResponder=true};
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
                if(n.Authority==Organization.None||n.TestEnemy||n.HailRestrained||!ContactAvailable(n)||SystemAt(n.Position)!=system)continue;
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
                        if(n.Authority==Organization.None||n.TestEnemy||n.HailRestrained||!ContactAvailable(n)||!InJurisdiction(incident,n.Position))continue;
                        if(SystemAt(n.Position)<0&&(incident.Level<4||n.Authority!=Organization.Navy))continue;
                        float distance=Vector3.Distance(n.Position,position);
                        if(suspect==null&&PlayerCloaked&&distance>CloakDecloakRadius)continue;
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
                foreach(var n in ships)if(n.Incident==incident&&(ended||!jurisdiction||!available||!InJurisdiction(incident,n.Position)||SystemAt(n.Position)<0&&(incident.Level<4||n.Authority!=Organization.Navy)))
                {
                    // Turn to another local threat before standing down.
                    var threat=n.Retired||n.HailRestrained||n.EventDeparting?null:LocalThreatFor(n,incident);
                    if(threat!=null)Retarget(n,threat);else ReleaseIncident(n);
                }
                if(ended){if(incident==playerIncident)playerIncident=null;incidents.RemoveAt(i);continue;}
                if(available&&jurisdiction&&simulationTime>=incident.NextResponse&&(incident.SensorContact||incident.ResponseWaves==0||simulationTime-incident.LastSensorContact<60f))
                {
                    int active=0;foreach(var n in ships)if(!n.Retired&&n.DedicatedResponder&&n.Incident==incident)active++;
                    int slots=ResponseCapacity(incident)-active;
                    if(slots>0)SpawnResponder(incident,slots);
                    incident.NextResponse=simulationTime+ResponseInterval(incident);
                }
            }
            PreferLocalThreats();
        }
    }
}
