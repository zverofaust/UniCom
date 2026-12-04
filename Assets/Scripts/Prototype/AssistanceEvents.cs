using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    // Distress calls in interstellar space: a stranded transport (#27), a UniCom sting (#28)
    // or a bandit trap (#29). One runs at a time, independently of other world events.
    // Ships with fuel leave by warping out of sensor range; the rest vanish once left behind.
    public sealed partial class WorldTraffic
    {
        internal const int RequestedFuel=25;
        internal const long StingReward=500;
        private const float AssistanceCheckSeconds=120f;
        private const float AssistanceChance=.33f;
        // Both countdowns run only while the player is out of sensor range of the hauler.
        private const float UnansweredSeconds=300f;
        private const float AnsweredSeconds=1200f;
        private const float AssistanceRefreshDistance=50f;
        // The call is placed this far inside the player's sensor range.
        private const float SosInsetFromSensorRange=1000f;
        private const float StingGraceSeconds=10f;
        // Pause between receiving Fuel and starting to warp.
        private const float DepartureDelaySeconds=5f;
        private const float ResponderSeconds=300f;
        private const float ResponderArrivalDistance=2500f;
        private const float ResponderArrivalSpeed=1500f;
        private const float ResponderStandoff=180f;
        private const float WarpOutSpoolSeconds=3f;
        private const float WarpOutSpeed=4000f;
        private const float WarpOutMaxSeconds=15f;

        private enum AssistanceKind { Genuine, Sting, Trap }
        internal enum FuelOutcome { Unavailable, NotEnough, Accepted, Sting }
        private sealed class Assistance
        {
            internal AssistanceKind Kind;
            internal Npc Hauler;
            internal float TimeLeft=UnansweredSeconds,LastCheckAt,RespondersLeaveAt,GraceEndsAt,DepartAt;
            internal bool FuelRequested,SosSent,Resolved,Fleeing,Provoked,Sprung,Grace,CalloutPending;
            internal readonly List<Npc> Responders=new List<Npc>();
            // Responders still inbound on their drives, with the point each is heading for.
            internal readonly Dictionary<Npc,Vector3> Arrivals=new Dictionary<Npc,Vector3>();
        }
        private sealed class ScriptedExit
        {
            internal Vector3 Heading;
            internal float Elapsed;
        }

        private Assistance assistance;
        private float nextAssistance=AssistanceCheckSeconds;
        private readonly Dictionary<Npc,ScriptedExit> warpingOut=new Dictionary<Npc,ScriptedExit>();

        private void UpdateAssistance(Vector3 observer)
        {
            if(assistance==null)
            {
                if(simulationTime<nextAssistance)return;
                nextAssistance=simulationTime+AssistanceCheckSeconds;
                if(SystemAt(observer)>=0||eventRandom.NextDouble()>=AssistanceChance)return;
                TryStartAssistance((AssistanceKind)eventRandom.Next(3),observer);
                return;
            }

            var current=assistance;
            var hauler=current.Hauler;
            float elapsed=simulationTime-current.LastCheckAt;
            current.LastCheckAt=simulationTime;
            // After shooting starts or a trap springs, ships left behind simply vanish.
            if(current.Fleeing||current.Provoked||current.Sprung)
            {
                VanishIfOutOfRange(hauler,observer);
                foreach(var n in current.Responders)VanishIfOutOfRange(n,observer);
            }
            if(current.Grace&&(current.GraceEndsAt>0f&&simulationTime>=current.GraceEndsAt||
                hauler.RaidRetaliates||current.Responders.Exists(n=>n.RaidRetaliates)))EndGrace(current);
            UpdateAssistanceResponders(current,observer);
            if(!hauler.Retired&&!hauler.EventDeparting)UpdateStrandedHauler(current,observer,elapsed);

            if(!hauler.Retired||current.Responders.Exists(n=>!n.Retired))return;
            assistance=null;
            warpingOut.Clear();
            nextAssistance=simulationTime+AssistanceCheckSeconds;
        }

        private void VanishIfOutOfRange(Npc n,Vector3 observer)
        {
            if((n.Position-observer).sqrMagnitude>PlayerSensorRange*PlayerSensorRange)n.Retired=true;
        }

        private void UpdateStrandedHauler(Assistance current,Vector3 observer,float elapsed)
        {
            var hauler=current.Hauler;
            float distance=Vector3.Distance(hauler.Position,observer);
            if(!current.SosSent&&distance<=PlayerSensorRange)
            {
                current.SosSent=true;
                Say(hauler,"This is an SOS! We are stranded and need assistance!");
            }
            if(current.Fleeing)return;
            if(current.FuelRequested&&distance<=AssistanceRefreshDistance)
                current.TimeLeft=AnsweredSeconds;

            // Only weapons fire ends the genuine call. Interdiction and tractor beams also spring the others.
            bool attacked=hauler.RaidRetaliates||
                current.Kind!=AssistanceKind.Genuine&&(hauler.ModuleHostile||hauler.ModuleTowed);
            // A helped hauler leaves after a short pause. The sting can still be provoked during it.
            bool stingProvoked=current.Kind==AssistanceKind.Sting&&(attacked||current.Provoked);
            if(current.DepartAt>0f&&!stingProvoked)
            {
                if(simulationTime>=current.DepartAt)BeginWarpOut(hauler,observer);
                return;
            }
            if(attacked)
            {
                if(current.Kind==AssistanceKind.Genuine)
                {
                    BeginFlight(current);
                    return;
                }
                if(current.Kind==AssistanceKind.Sting&&!current.Provoked)ProvokeSting(current,observer,grace:false);
                else if(current.Kind==AssistanceKind.Trap)SpringTrap(current,observer);
            }

            bool triggered=current.Provoked||current.Sprung;
            if(!triggered)
            {
                // Returning within sensor range pauses the countdown.
                if(!current.SosSent||distance<=PlayerSensorRange)return;
                current.TimeLeft-=elapsed;
                if(current.TimeLeft<=0f)hauler.Retired=true;
                return;
            }
            bool damaged=hauler.CombatShields>=0f&&hauler.CombatHull<hauler.Definition.hull*.55f;
            bool alone=!current.Responders.Exists(n=>!n.Retired&&!n.EventDeparting);
            bool leaving=current.Kind==AssistanceKind.Sting&&damaged||alone;
            if(leaving&&!hauler.HailRestrained)BeginWarpOut(hauler,observer);
        }

        // The genuine transport shoots back while running at its stranded power. It has no fuel to warp.
        private void BeginFlight(Assistance current)
        {
            var hauler=current.Hauler;
            current.Resolved=true;
            current.Fleeing=true;
            Say(hauler,"How could you… we were only asking for help!");
            hauler.CombatAlert=true;
            RequestCombatReaction(hauler);
        }

        private void ProvokeSting(Assistance current,Vector3 observer,bool grace)
        {
            current.Provoked=true;
            current.Grace=grace;
            current.CalloutPending=true;
            var hauler=current.Hauler;
            hauler.Authority=Organization.ComSec;
            hauler.Affiliation=Npc.Allegiance.UniCom;
            hauler.NeverRetreat=false;
            if(!grace)
            {
                hauler.RaidRetaliates=hauler.CombatAlert=true;
                RequestCombatReaction(hauler);
            }
            SummonResponders(current,bandits:false,observer);
        }

        // The player's ten seconds are up, or they opened fire.
        private void EndGrace(Assistance current)
        {
            current.Grace=false;
            var hauler=current.Hauler;
            if(!hauler.Retired&&!hauler.EventDeparting)
            {
                hauler.RaidRetaliates=hauler.CombatAlert=true;
                RequestCombatReaction(hauler);
            }
            foreach(var n in current.Responders)
                if(!n.Retired&&!n.EventDeparting&&!current.Arrivals.ContainsKey(n))AttackPlayerNow(n);
        }

        // Skips the usual recognition and reactor delays.
        private void AttackPlayerNow(Npc n)
        {
            n.RaidRetaliates=n.CombatAlert=true;
            n.CombatRecognized=true;
            n.ForceEscapeAfterReaction=false;
            n.ReactionReadyAt=-1f;
            n.DecisionAt=0;
            n.InitializeProfile(ReactorProfile.StandardCombat);
        }

        private void SpringTrap(Assistance current,Vector3 observer)
        {
            if(current.Sprung)return;
            current.Sprung=true;
            current.Hauler.Affiliation=Npc.Allegiance.Bandit;
            current.Hauler.EventOutlaw=true;
            SummonResponders(current,bandits:true,observer);
        }

        private void SummonResponders(Assistance current,bool bandits,Vector3 observer)
        {
            var sprites=new List<Sprite>();
            if(bandits)
            {
                for(int i=0;i<3;i++)sprites.Add(PickEventHull(catalog,"frigate"));
            }
            else
            {
                sprites.Add(PickEventHull(authorityCatalog,"cruiser"));
                int escorts=eventRandom.Next(1,4);
                for(int i=0;i<escorts;i++)sprites.Add(PickEventHull(authorityCatalog,null));
            }

            current.RespondersLeaveAt=simulationTime+ResponderSeconds;
            float bearing=(float)eventRandom.NextDouble()*360f;
            for(int i=0;i<sprites.Count;i++)
            {
                if(sprites[i]==null)continue;
                Vector3 outward=Quaternion.AngleAxis(bearing+i*30f,Vector3.up)*Vector3.forward;
                Vector3 target=observer+outward*ResponderStandoff;
                var n=CreateAssistanceShip(sprites[i],target+outward*ResponderArrivalDistance);
                // Bandits rather than pirates: the player may be on good terms with pirates.
                n.Affiliation=bandits?Npc.Allegiance.Bandit:Npc.Allegiance.UniCom;
                n.Authority=bandits?Organization.None:Organization.ComSec;
                n.EventOutlaw=bandits;
                n.Duty=Assignment.Guard;
                n.State=State.Transit;
                n.Relativistic=true;
                n.FlightHeading=-outward;
                n.Velocity=-outward*ResponderArrivalSpeed;
                n.InitializeProfile(ReactorProfile.MilitaryIdle);
                ships.Add(n);
                current.Responders.Add(n);
                current.Arrivals[n]=target;
            }
        }

        // Scripted movement for distress call ships. Returns true while it is steering this ship.
        private bool AdvanceAssistanceShip(Npc n,float dt,Vector3 observer)
        {
            if(warpingOut.TryGetValue(n,out var exit))
            {
                AdvanceWarpOut(n,exit,dt,observer);
                return true;
            }
            if(assistance!=null&&assistance.Fleeing&&n==assistance.Hauler)
            {
                AdvanceFlight(n,dt,observer);
                return true;
            }
            return AdvanceAssistanceArrival(n,dt);
        }

        private bool AdvanceAssistanceArrival(Npc n,float dt)
        {
            if(assistance==null||!assistance.Arrivals.TryGetValue(n,out var target))return false;
            Vector3 offset=target-n.Position;
            if(offset.magnitude>ResponderArrivalSpeed*dt)
            {
                n.Relativistic=true;
                n.State=State.Transit;
                n.FlightHeading=offset.normalized;
                n.Velocity=n.FlightHeading*ResponderArrivalSpeed;
                n.Position+=n.Velocity*dt;
                return true;
            }
            n.Position=target;
            n.Velocity=Vector3.zero;
            n.Relativistic=false;
            n.State=State.Holding;
            assistance.Arrivals.Remove(n);
            if(assistance.Kind==AssistanceKind.Trap)n.RaidRetaliates=n.CombatAlert=true;
            else if(!assistance.Grace)AttackPlayerNow(n);
            else if(assistance.GraceEndsAt<=0f)assistance.GraceEndsAt=simulationTime+StingGraceSeconds;
            if(assistance.CalloutPending)
            {
                assistance.CalloutPending=false;
                CivilianCrimeMessage?.Invoke("ComSec: Pirate, you are under arrest, power down and prepare for boarding.");
            }
            return true;
        }

        private void AdvanceFlight(Npc n,float dt,Vector3 observer)
        {
            Vector3 away=n.Position-observer;
            away.y=0f;
            Vector3 course=away.sqrMagnitude>.01f?away.normalized:n.FlightHeading;
            CombatMove(n,course*n.Definition.maxSpeed*n.PropulsionFactor,dt,course);
        }

        private void MarkLeaving(Npc n)
        {
            StopNpcDrive(n);
            ClearCombatReaction(n);
            n.EventDeparting=true;
            n.CombatOpponent=null;
            n.RaidRetaliates=n.CombatAlert=n.ModuleHostile=n.NeverRetreat=false;
            n.CombatRecognized=true;
            // Escape intent keeps its weapons silent.
            n.Intent=CombatIntent.Escape;
            n.EscapeCompleted=false;
        }

        private void BeginWarpOut(Npc n,Vector3 observer)
        {
            if(n.Retired||warpingOut.ContainsKey(n))return;
            assistance?.Arrivals.Remove(n);
            MarkLeaving(n);
            Vector3 away=n.Position-observer;
            away.y=0f;
            warpingOut[n]=new ScriptedExit{Heading=away.sqrMagnitude>.01f?away.normalized:Vector3.forward};
        }

        private void AdvanceWarpOut(Npc n,ScriptedExit exit,float dt,Vector3 observer)
        {
            exit.Elapsed+=dt;
            if(exit.Elapsed<WarpOutSpoolSeconds)
            {
                n.ChargeProgress=exit.Elapsed/WarpOutSpoolSeconds;
                CombatMove(n,Vector3.zero,dt,exit.Heading);
                return;
            }
            n.Relativistic=true;
            n.State=State.Transit;
            n.FlightHeading=exit.Heading;
            n.Velocity=exit.Heading*WarpOutSpeed;
            n.Position+=n.Velocity*dt;
            VanishIfOutOfRange(n,observer);
            // A pursuer keeping pace does not hold it in the world for ever.
            if(exit.Elapsed>=WarpOutSpoolSeconds+WarpOutMaxSeconds)n.Retired=true;
        }

        private void UpdateAssistanceResponders(Assistance current,Vector3 observer)
        {
            foreach(var n in current.Responders)
            {
                if(n.Retired||n.EventDeparting||current.Arrivals.ContainsKey(n)||n.HailRestrained)continue;
                bool damaged=n.CombatShields>=0f&&n.CombatHull<n.Definition.hull*.55f;
                // Trap bandits stay until they flee or are left behind.
                bool recalled=current.Kind==AssistanceKind.Sting&&simulationTime>=current.RespondersLeaveAt;
                if(n.Intent==CombatIntent.Escape||damaged||recalled)
                    BeginWarpOut(n,observer);
            }
        }

        private GalaxyChunkPrototype.Body NearestStar(Vector3 position)
        {
            var nearest=galaxy.Stars[0];
            foreach(var star in galaxy.Stars)
                if((star.Position-position).sqrMagnitude<(nearest.Position-position).sqrMagnitude)nearest=star;
            return nearest;
        }

        private Npc CreateAssistanceShip(Sprite sprite,Vector3 position)
        {
            var n=new Npc{Id=++nextId,Home=NearestStar(position),Sprite=sprite,
                Definition=ShipDefinition.Resolve(sprite.name.Substring(5)),
                EventParticipant=true,EventScriptedCombat=true,EventSystem=-1,EventAnchor=position};
            n.Position=n.PreviousPosition=n.A=n.B=position;
            return n;
        }

        private static bool AssistanceHull(AssistanceKind kind,string name)
        {
            bool herakles=name.StartsWith("ship_transport_herakles",System.StringComparison.OrdinalIgnoreCase);
            if(kind==AssistanceKind.Sting)return herakles;
            // Civilian transports only; the Herakles is UniCom's.
            return !herakles&&name.StartsWith("ship_transport_",System.StringComparison.Ordinal);
        }

        private bool TryStartAssistance(AssistanceKind kind,Vector3 observer,bool allowFarther=false)
        {
            var hulls=catalog.FindAll(s=>AssistanceHull(kind,s.name));
            if(hulls.Count==0)return false;
            var sprite=hulls[eventRandom.Next(hulls.Count)];
            if(!TryFindSosAnchor(observer,out var anchor))
            {
                if(!allowFarther)return false;
                anchor=FindNearestBattleAnchor(observer);
            }

            var hauler=CreateAssistanceShip(sprite,anchor);
            hauler.Affiliation=Npc.Allegiance.Civilian;
            hauler.Role=Role.Hauler;
            hauler.Duty=Assignment.Commercial;
            hauler.State=State.Holding;
            hauler.NeverRetreat=true;
            hauler.FlightHeading=Quaternion.AngleAxis((float)eventRandom.NextDouble()*360f,Vector3.up)*Vector3.forward;
            if(!Clear(anchor,anchor,hauler))return false;
            hauler.InitializeProfile(kind==AssistanceKind.Genuine?ReactorProfile.Stranded:ReactorProfile.CivilianIdle);
            ships.Add(hauler);
            warpingOut.Clear();
            assistance=new Assistance{Kind=kind,Hauler=hauler,LastCheckAt=simulationTime};
            return true;
        }

        private bool IsStrandedTransport(Npc n) =>
            assistance!=null&&assistance.Kind==AssistanceKind.Genuine&&n==assistance.Hauler;

        private bool TryFindSosAnchor(Vector3 observer,out Vector3 anchor)
        {
            float range=Mathf.Max(600f,PlayerSensorRange-SosInsetFromSensorRange);
            for(int i=0;i<72;i++)
            {
                var direction=Quaternion.AngleAxis((float)eventRandom.NextDouble()*360f,Vector3.up)*Vector3.forward;
                anchor=observer+direction*range;
                if(SystemAt(anchor)<0&&!galaxy.IsInGravityWell(anchor))return true;
            }
            anchor=default;
            return false;
        }

        // Devtool: replaces any distress call already running.
        public bool TriggerDistressCall(Vector3 observer,int kind,out string message)
        {
            if(assistance!=null)
            {
                assistance.Hauler.Retired=true;
                foreach(var n in assistance.Responders)n.Retired=true;
                assistance=null;
            }
            if(!TryStartAssistance((AssistanceKind)kind,observer,allowFarther:true))
            {
                message="Could not place a distress call. No clear space or suitable hull was available.";
                return false;
            }
            Vector3 offset=assistance.Hauler.Position-observer;
            float bearing=Mathf.Repeat(Mathf.Atan2(offset.x,offset.z)*Mathf.Rad2Deg,360f);
            message="Distress call placed. "+offset.magnitude.ToString("N0")+" SU, bearing "+bearing.ToString("000")+"°.";
            return true;
        }

        internal bool OffersFuelTransfer(Npc n) =>
            assistance!=null&&n==assistance.Hauler&&!n.Retired&&!n.EventDeparting&&assistance.FuelRequested&&
            !assistance.Resolved&&!assistance.Provoked&&!assistance.Sprung;

        internal FuelOutcome AttemptFuelTransfer(Npc n,int fuelHeld)
        {
            if(!OffersFuelTransfer(n))return FuelOutcome.Unavailable;
            var current=assistance;
            if(fuelHeld<RequestedFuel)
            {
                Say(n,"You don’t have any? You’ll have to find some… we would be so grateful!");
                return FuelOutcome.NotEnough;
            }
            current.Resolved=true;
            bool sting=current.Kind==AssistanceKind.Sting;
            Say(n,sting?"It is good to see citizens of the Commonwealth hold to its edicts.":
                "Thank you! That will get us to the nearest system.");
            current.DepartAt=simulationTime+DepartureDelaySeconds;
            return sting?FuelOutcome.Sting:FuelOutcome.Accepted;
        }

        // Hailing asks for fuel, or springs the trap. Returns true if the hauler has answered.
        internal bool NoticeAssistanceHail(Npc n)
        {
            var current=assistance;
            if(current==null||n!=current.Hauler||n.Retired||n.EventDeparting||current.Resolved||
                current.Provoked||current.Sprung)return false;
            if(current.Kind==AssistanceKind.Trap)
            {
                SpringTrap(current,trafficObserver);
                return false;
            }
            current.FuelRequested=true;
            current.TimeLeft=AnsweredSeconds;
            Say(n,"We're out of fuel. Could you spare "+RequestedFuel+" m³ of Fuel so we can reach the nearest system?");
            return true;
        }

        // Returns true if the distress call answers a surrender demand itself.
        internal bool ResistStrandedHoldUp(Npc n)
        {
            var current=assistance;
            if(current==null||n!=current.Hauler||n.Retired)return false;
            if(current.Kind==AssistanceKind.Genuine)
            {
                Say(n,"Please don't fire on us, we are defenseless and have nothing for you to take!");
                return true;
            }
            if(current.Kind!=AssistanceKind.Sting||n.EventDeparting)return false;
            if(!current.Provoked)
            {
                ProvokeSting(current,trafficObserver,grace:true);
                return true;
            }
            return current.Grace;
        }

        private void Say(Npc n,string text)=>CivilianCrimeMessage?.Invoke(n.Definition.displayName+": "+text);
    }

    public sealed partial class SpaceMovementPrototype
    {
        private void TransferRequestedFuel(WorldTraffic.Npc n)
        {
            if(!CanHailNpc(n))return;
            var fuel=WorldTraffic.Commodity.Fuel;
            var outcome=worldTraffic.AttemptFuelTransfer(n,playerCargo.Quantity(fuel));
            if(outcome==WorldTraffic.FuelOutcome.Unavailable||outcome==WorldTraffic.FuelOutcome.NotEnough)return;
            if(outcome==WorldTraffic.FuelOutcome.Accepted)
            {
                playerCargo.Remove(fuel,WorldTraffic.RequestedFuel);
                if(playerCargo.Quantity(fuel)==0)playerAverageCosts[(int)fuel]=0;
                Log(ShipLog.Category.Commerce,"Transferred "+WorldTraffic.RequestedFuel+" Fuel to "+n.Definition.displayName+".");
                AdjustStandingFromGameplay(50,"Assisted a stranded ship");
            }
            else
            {
                long reward=System.Math.Min(WorldTraffic.StingReward,long.MaxValue-playerCredits);
                playerCredits+=reward;
                Log(ShipLog.Category.Commerce,"Received "+reward.ToString("N0")+" ₵ from "+n.Definition.displayName+".");
            }
            CloseHail();
        }
    }
}
