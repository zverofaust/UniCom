using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    // Distress call encounters in interstellar space: a stranded transport (#27), a UniCom sting
    // (#28) or a bandit trap (#29). Built on the template in Encounters.cs.
    // Ships with fuel leave by warping out of sensor range; the rest vanish once left behind.
    public sealed partial class WorldTraffic
    {
        // In the order of the devtool buttons.
        private EncounterType[] DistressCallTypes()=>new[]
        {
            new EncounterType(InInterstellarSpace,()=>new GenuineDistressCall(this)),
            new EncounterType(InInterstellarSpace,()=>new StingDistressCall(this)),
            new EncounterType(InInterstellarSpace,()=>new TrapDistressCall(this))
        };

        private bool InInterstellarSpace(Vector3 position)=>SystemAt(position)<0;

        // Devtool: replaces any encounter already running.
        public bool TriggerDistressCall(Vector3 observer,int kind,out string message)
        {
            if(!ForceEncounter(DistressCallTypes()[kind],observer))
            {
                message="Could not place a distress call. No clear space or suitable hull was available.";
                return false;
            }
            Vector3 offset=((DistressCall)encounter).Hauler.Position-observer;
            float bearing=Mathf.Repeat(Mathf.Atan2(offset.x,offset.z)*Mathf.Rad2Deg,360f);
            message="Distress call placed. "+offset.magnitude.ToString("N0")+" SU, bearing "+bearing.ToString("000")+"°.";
            return true;
        }

        // What every variant shares: the stranded hauler, its SOS, the countdown and any responders.
        private abstract class DistressCall : Encounter
        {
            // Both countdowns run only while the player is out of sensor range of the hauler.
            private const float UnansweredSeconds=300f;
            // The call is placed this far inside the player's sensor range.
            private const float SosInsetFromSensorRange=1000f;
            private const float ResponderArrivalDistance=2500f;
            private const float ResponderArrivalSpeed=1500f;
            private const float ResponderStandoff=180f;

            internal Npc Hauler;
            protected float TimeLeft=UnansweredSeconds;
            protected readonly List<Npc> Responders=new List<Npc>();
            private bool sosSent;

            protected DistressCall(WorldTraffic world):base(world){}

            // The call has turned into a fight.
            protected virtual bool Triggered=>false;
            // Ships the player leaves behind simply vanish.
            protected virtual bool LeftShipsVanish=>Triggered;
            protected virtual bool RespondersRecalled=>false;
            protected virtual ReactorProfile StartingProfile=>ReactorProfile.CivilianIdle;

            // Civilian transports only. The civilian catalogue has no Herakles.
            protected virtual List<Sprite> HaulerHulls()=>
                World.catalog.FindAll(s=>s.name.StartsWith("ship_transport_",System.StringComparison.Ordinal));

            internal override bool TryStart(Vector3 observer,bool allowFarther)
            {
                var hulls=HaulerHulls();
                if(hulls.Count==0)return false;
                var sprite=hulls[World.eventRandom.Next(hulls.Count)];
                if(!TryFindInterstellarAnchor(observer,SosInsetFromSensorRange,out var anchor))
                {
                    if(!allowFarther)return false;
                    anchor=World.FindNearestBattleAnchor(observer);
                }

                var hauler=NewShip(sprite,anchor);
                hauler.Affiliation=Npc.Allegiance.Civilian;
                hauler.Role=Role.Hauler;
                hauler.Duty=Assignment.Commercial;
                hauler.State=State.Holding;
                hauler.NeverRetreat=true;
                hauler.FlightHeading=Quaternion.AngleAxis((float)World.eventRandom.NextDouble()*360f,Vector3.up)*Vector3.forward;
                if(!World.Clear(anchor,anchor,hauler))return false;
                hauler.InitializeProfile(StartingProfile);
                Add(hauler);
                Hauler=hauler;
                return true;
            }

            internal override void Update(Vector3 observer,float elapsed)
            {
                if(LeftShipsVanish)
                    foreach(var n in Members)VanishIfOutOfRange(n,observer);
                BeforeShips(observer);
                UpdateResponders(observer);
                if(Hauler.Retired||Hauler.EventDeparting)return;

                float distance=Vector3.Distance(Hauler.Position,observer);
                if(!sosSent&&distance<=World.PlayerSensorRange)
                {
                    sosSent=true;
                    Say(Hauler,"This is an SOS! We are stranded and need assistance!");
                }
                UpdateHauler(observer,distance,elapsed);
            }

            protected virtual void BeforeShips(Vector3 observer){}
            // The variant's own triggers, while the hauler is still present.
            protected abstract void UpdateHauler(Vector3 observer,float distance,float elapsed);

            // Returning within sensor range pauses the countdown.
            protected void CountDownWhileAbsent(float distance,float elapsed)
            {
                if(!sosSent||distance<=World.PlayerSensorRange)return;
                TimeLeft-=elapsed;
                if(TimeLeft<=0f)Hauler.Retired=true;
            }

            protected bool RespondersGone=>!Responders.Exists(n=>!n.Retired&&!n.EventDeparting);

            protected void LeaveWhen(bool leaving,Vector3 observer)
            {
                if(leaving&&!Hauler.HailRestrained)WarpOut(Hauler,observer);
            }

            // Responders arrive by drive around the player; dress sets their allegiance.
            protected void SummonResponders(List<Sprite> sprites,System.Action<Npc> dress,Vector3 observer)
            {
                float bearing=(float)World.eventRandom.NextDouble()*360f;
                for(int i=0;i<sprites.Count;i++)
                {
                    if(sprites[i]==null)continue;
                    Vector3 outward=Quaternion.AngleAxis(bearing+i*30f,Vector3.up)*Vector3.forward;
                    Vector3 target=observer+outward*ResponderStandoff;
                    var n=NewShip(sprites[i],target+outward*ResponderArrivalDistance);
                    dress(n);
                    n.Duty=Assignment.Guard;
                    n.InitializeProfile(ReactorProfile.MilitaryIdle);
                    Add(n);
                    Responders.Add(n);
                    SendIn(n,target,ResponderArrivalSpeed);
                }
            }

            private void UpdateResponders(Vector3 observer)
            {
                foreach(var n in Responders)
                {
                    if(n.Retired||n.EventDeparting||IsArriving(n)||n.HailRestrained)continue;
                    bool damaged=n.CombatShields>=0f&&n.CombatHull<n.Definition.hull*.55f;
                    if(n.Intent==CombatIntent.Escape||damaged||RespondersRecalled)
                        WarpOut(n,observer);
                }
            }
        }

        // A hauler that asks for Fuel when hailed: the genuine call and the sting.
        private abstract class FuelRequestCall : DistressCall
        {
            private const int RequestedFuel=25;
            private const float AnsweredSeconds=1200f;
            private const float RefreshDistance=50f;
            // Pause between receiving Fuel and starting to warp.
            private const float DepartureDelaySeconds=5f;

            private bool fuelRequested;
            protected bool Resolved;
            protected float DepartAt;

            protected FuelRequestCall(WorldTraffic world):base(world){}

            protected abstract string ThankYou{get;}
            protected abstract void Reward(IEncounterPlayer player,int fuel);

            private bool OpenToHail(Npc n)=>
                n==Hauler&&!n.Retired&&!n.EventDeparting&&!Resolved&&!Triggered;

            internal override HailReply OnHail(Npc n)
            {
                if(!OpenToHail(n))return HailReply.Usual;
                fuelRequested=true;
                TimeLeft=AnsweredSeconds;
                Say(n,"We're out of fuel. Could you spare "+RequestedFuel+" m³ of Fuel so we can reach the nearest system?");
                return HailReply.Answered;
            }

            internal override void AddHailOptions(Npc n,List<HailOption> options)
            {
                if(OpenToHail(n)&&fuelRequested)options.Add(new HailOption("Transfer\nCargo",GiveFuel));
            }

            private bool GiveFuel(IEncounterPlayer player)
            {
                if(!OpenToHail(Hauler)||!fuelRequested)return false;
                if(player.CargoHeld(Commodity.Fuel)<RequestedFuel)
                {
                    Say(Hauler,"You don’t have any? You’ll have to find some… we would be so grateful!");
                    return false;
                }
                Resolved=true;
                Say(Hauler,ThankYou);
                DepartAt=World.simulationTime+DepartureDelaySeconds;
                Reward(player,RequestedFuel);
                return true;
            }

            protected void RefreshCountdown(float distance)
            {
                if(fuelRequested&&distance<=RefreshDistance)TimeLeft=AnsweredSeconds;
            }

            protected void WarpOutWhenDue(Vector3 observer)
            {
                if(World.simulationTime>=DepartAt)WarpOut(Hauler,observer);
            }
        }

        private sealed class GenuineDistressCall : FuelRequestCall
        {
            private bool fleeing;

            internal GenuineDistressCall(WorldTraffic world):base(world){}

            protected override bool LeftShipsVanish=>fleeing;
            protected override ReactorProfile StartingProfile=>ReactorProfile.Stranded;
            protected override string ThankYou=>"Thank you! That will get us to the nearest system.";

            protected override void Reward(IEncounterPlayer player,int fuel)
            {
                player.HandOverCargo(Commodity.Fuel,fuel,Hauler.Definition.displayName);
                player.ChangeStanding(50,"Assisted a stranded ship");
            }

            internal override ReactorProfile ReactorProfileFor(Npc n,ReactorProfile usual)=>
                n==Hauler?ReactorProfile.Stranded:usual;

            protected override void UpdateHauler(Vector3 observer,float distance,float elapsed)
            {
                if(fleeing)return;
                RefreshCountdown(distance);
                // A helped hauler leaves after a short pause, whether or not it is fired on.
                if(DepartAt>0f)
                {
                    WarpOutWhenDue(observer);
                    return;
                }
                // Only weapons fire ends this call.
                if(Hauler.RaidRetaliates)
                {
                    BeginFlight();
                    return;
                }
                CountDownWhileAbsent(distance,elapsed);
            }

            // It shoots back while running at its stranded power. It has no fuel to warp.
            private void BeginFlight()
            {
                Resolved=true;
                fleeing=true;
                Say(Hauler,"How could you… we were only asking for help!");
                Hauler.CombatAlert=true;
                World.RequestCombatReaction(Hauler);
            }

            protected override bool Steer(Npc n,float dt,Vector3 observer)
            {
                if(!fleeing||n!=Hauler)return false;
                FleeFrom(n,dt,observer);
                return true;
            }

            internal override bool OnSurrenderDemand(Npc n)
            {
                if(n!=Hauler||n.Retired)return false;
                Say(n,"Please don't fire on us, we are defenseless and have nothing for you to take!");
                return true;
            }
        }

        private sealed class StingDistressCall : FuelRequestCall
        {
            private const long Payment=500;
            private const float GraceSeconds=10f;
            private const float ResponderSeconds=300f;

            private bool provoked,grace,calloutPending;
            private float graceEndsAt,respondersLeaveAt;

            internal StingDistressCall(WorldTraffic world):base(world){}

            protected override bool Triggered=>provoked;
            protected override bool RespondersRecalled=>World.simulationTime>=respondersLeaveAt;
            // The bait is the civilian-painted Herakles, which ordinary traffic never flies.
            protected override List<Sprite> HaulerHulls()=>
                new List<Sprite>(Resources.LoadAll<Sprite>("Ships")).FindAll(s=>s.name=="ship_transport_Herakles");
            protected override string ThankYou=>"It is good to see citizens of the Commonwealth hold to its edicts.";

            // The sting keeps the player's Fuel and pays instead.
            protected override void Reward(IEncounterPlayer player,int fuel)=>
                player.ReceiveCredits(Payment,Hauler.Definition.displayName);

            protected override void UpdateHauler(Vector3 observer,float distance,float elapsed)
            {
                RefreshCountdown(distance);
                // Interdiction and tractor beams provoke the sting as well as weapons.
                bool attacked=Hauler.RaidRetaliates||Hauler.ModuleHostile||Hauler.ModuleTowed;
                // It can still be provoked while pausing after payment.
                if(DepartAt>0f&&!attacked&&!provoked)
                {
                    WarpOutWhenDue(observer);
                    return;
                }
                if(attacked&&!provoked)Provoke(observer,withGrace:false);
                if(!provoked)
                {
                    CountDownWhileAbsent(distance,elapsed);
                    return;
                }
                bool damaged=Hauler.CombatShields>=0f&&Hauler.CombatHull<Hauler.Definition.hull*.55f;
                LeaveWhen(damaged||RespondersGone,observer);
            }

            private void Provoke(Vector3 observer,bool withGrace)
            {
                provoked=true;
                grace=withGrace;
                calloutPending=true;
                Hauler.Authority=Organization.ComSec;
                Hauler.Affiliation=Npc.Allegiance.UniCom;
                Hauler.NeverRetreat=false;
                if(!withGrace)Retaliate(Hauler);

                // A cruiser with one to three corvettes or frigates.
                var sprites=new List<Sprite>{World.PickEventHull(World.authorityCatalog,"cruiser")};
                int escorts=World.eventRandom.Next(1,4);
                for(int i=0;i<escorts;i++)sprites.Add(World.PickEventHull(World.authorityCatalog,null));
                respondersLeaveAt=World.simulationTime+ResponderSeconds;
                SummonResponders(sprites,n=>
                {
                    n.Affiliation=Npc.Allegiance.UniCom;
                    n.Authority=Organization.ComSec;
                },observer);
            }

            protected override void BeforeShips(Vector3 observer)
            {
                if(!grace)return;
                bool expired=graceEndsAt>0f&&World.simulationTime>=graceEndsAt;
                if(expired||Hauler.RaidRetaliates||Responders.Exists(n=>n.RaidRetaliates))EndGrace();
            }

            // The player's ten seconds are up, or they opened fire.
            private void EndGrace()
            {
                grace=false;
                if(!Hauler.Retired&&!Hauler.EventDeparting)Retaliate(Hauler);
                foreach(var n in Responders)
                    if(!n.Retired&&!n.EventDeparting&&!IsArriving(n))AttackPlayerNow(n);
            }

            protected override void OnArrived(Npc n)
            {
                if(!grace)AttackPlayerNow(n);
                else if(graceEndsAt<=0f)graceEndsAt=World.simulationTime+GraceSeconds;
                if(!calloutPending)return;
                calloutPending=false;
                Announce("ComSec: Pirate, you are under arrest, power down and prepare for boarding.");
            }

            internal override bool OnSurrenderDemand(Npc n)
            {
                if(n!=Hauler||n.Retired||n.EventDeparting)return false;
                if(provoked)return grace;
                Provoke(World.trafficObserver,withGrace:true);
                return true;
            }
        }

        private sealed class TrapDistressCall : DistressCall
        {
            // Time the player has to power down before the bandits open fire.
            private const float SurrenderSeconds=8f;
            // Pause between the robbery and the bandits leaving.
            private const float GetawaySeconds=2.5f;
            private const float AlongsideMargin=4f;

            private enum Stage { Waiting, Inbound, Demanding, Boarding, Looted, Departed, Fighting }

            private Stage stage=Stage.Waiting;
            private float surrenderBy,leaveAt;
            private Npc boarder;

            internal TrapDistressCall(WorldTraffic world):base(world){}

            protected override bool Triggered=>stage!=Stage.Waiting;
            // The robbery has not yet ended in departure or a fight.
            private bool HoldingFire=>stage>=Stage.Inbound&&stage<=Stage.Looted;

            protected override void UpdateHauler(Vector3 observer,float distance,float elapsed)
            {
                if(Hauler.RaidRetaliates||Hauler.ModuleHostile||Hauler.ModuleTowed)Spring(observer);
                if(!Triggered)
                {
                    CountDownWhileAbsent(distance,elapsed);
                    return;
                }
                LeaveWhen(RespondersGone,observer);
            }

            // Hailing springs the trap. The bait never answers.
            internal override HailReply OnHail(Npc n)
            {
                if(n!=Hauler||n.Retired||n.EventDeparting)return HailReply.Usual;
                Spring(World.trafficObserver);
                Announce("No response.");
                return HailReply.Refused;
            }

            private void Spring(Vector3 observer)
            {
                if(Triggered)return;
                stage=Stage.Inbound;
                Hauler.Affiliation=Npc.Allegiance.Bandit;
                Hauler.EventOutlaw=true;

                var sprites=new List<Sprite>();
                for(int i=0;i<3;i++)sprites.Add(World.PickEventHull(World.catalog,"frigate"));
                // Bandits rather than pirates: the player may be on good terms with pirates.
                SummonResponders(sprites,n=>
                {
                    n.Affiliation=Npc.Allegiance.Bandit;
                    n.Authority=Organization.None;
                    n.EventOutlaw=true;
                },observer);
            }

            protected override void OnArrived(Npc n)
            {
                if(stage==Stage.Fighting)
                {
                    OpenFire(n);
                    return;
                }
                if(stage!=Stage.Inbound)return;
                stage=Stage.Demanding;
                surrenderBy=World.simulationTime+SurrenderSeconds;
                Say(n,"This is a voidway robbery! Power down and prepare to be boarded!");
            }

            protected override void BeforeShips(Vector3 observer)
            {
                if(!HoldingFire)return;
                // Shooting, interdicting or towing any of them ends the offer.
                if(Members.Exists(n=>n.RaidRetaliates||n.ModuleHostile||n.ModuleTowed))
                {
                    Fight();
                    return;
                }
                if(stage==Stage.Demanding)AwaitSurrender(observer);
                else if(stage==Stage.Boarding)Board(observer);
                else if(stage==Stage.Looted&&World.simulationTime>=leaveAt)Depart(observer);
            }

            private void AwaitSurrender(Vector3 observer)
            {
                if(Player.SystemsPoweredDown)
                {
                    stage=Stage.Boarding;
                    ChooseBoarder(observer);
                }
                else if(World.simulationTime>=surrenderBy)Fight();
            }

            private bool CanBoard(Npc n)=>
                n!=null&&!n.Retired&&!n.EventDeparting&&!IsArriving(n)&&!n.HailRestrained;

            // The nearest bandit closes in.
            private void ChooseBoarder(Vector3 observer)
            {
                boarder=null;
                foreach(var n in Responders)
                    if(CanBoard(n)&&(boarder==null||
                        (n.Position-observer).sqrMagnitude<(boarder.Position-observer).sqrMagnitude))boarder=n;
                boarder?.InitializeProfile(ReactorProfile.Interception);
            }

            private float AlongsideDistance(Npc n)=>
                (n.Definition.visualLength+Player.HullLength)*.5f+AlongsideMargin;

            private void Board(Vector3 observer)
            {
                // Restoring power before the boarding is complete counts as resisting.
                if(!Player.SystemsPoweredDown)
                {
                    Fight();
                    return;
                }
                if(!CanBoard(boarder))ChooseBoarder(observer);
                if(boarder==null)return;
                Vector3 offset=observer-boarder.Position;
                offset.y=0f;
                if(offset.magnitude>AlongsideDistance(boarder)+3f)return;
                int room=Mathf.FloorToInt(boarder.Definition.cargoCapacity)-boarder.Cargo.Total;
                Player.SurrenderValuables(boarder.Cargo,room,boarder.Definition.displayName);
                stage=Stage.Looted;
                leaveAt=World.simulationTime+GetawaySeconds;
            }

            private void Depart(Vector3 observer)
            {
                stage=Stage.Departed;
                var speaker=CanBoard(boarder)?boarder:Responders.Find(CanBoard);
                if(speaker!=null)Say(speaker,"So long, sucker!");
                foreach(var n in Members)
                    if(!n.HailRestrained)WarpOut(n,observer);
            }

            protected override bool Steer(Npc n,float dt,Vector3 observer)
            {
                if(n!=boarder||stage!=Stage.Boarding&&stage!=Stage.Looted)return false;
                Vector3 offset=observer-n.Position;
                offset.y=0f;
                float distance=offset.magnitude;
                float gap=AlongsideDistance(n);
                Vector3 toward=distance>.01f?offset/distance:n.FlightHeading;
                float speed=Mathf.Min(n.Definition.maxSpeed*n.PropulsionFactor,Mathf.Max(0f,distance-gap)*.8f);
                // Turns side-on for the last stretch.
                Vector3 facing=distance>gap+10f?toward:Vector3.Cross(Vector3.up,toward);
                World.CombatMove(n,toward*speed,dt,facing);
                return true;
            }

            internal override ReactorProfile ReactorProfileFor(Npc n,ReactorProfile usual)=>
                n==boarder&&(stage==Stage.Boarding||stage==Stage.Looted)?ReactorProfile.Interception:usual;

            // A surrender demand is a hostile act; the bandit then answers as any ship would.
            internal override bool OnSurrenderDemand(Npc n)
            {
                if(HoldingFire&&Members.Contains(n))Fight();
                return false;
            }

            private void Fight()
            {
                stage=Stage.Fighting;
                boarder=null;
                foreach(var n in Responders)
                    if(!n.Retired&&!n.EventDeparting&&!IsArriving(n))OpenFire(n);
            }

            private void OpenFire(Npc n)=>n.RaidRetaliates=n.CombatAlert=true;
        }
    }
}
