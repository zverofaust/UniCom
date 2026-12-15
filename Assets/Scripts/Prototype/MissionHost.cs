using System;
using System.Collections.Generic;
using UnityEngine;
using Commodity=UniCom.Prototype.WorldTraffic.Commodity;
using Body=UniCom.Prototype.GalaxyChunkPrototype.Body;

namespace UniCom.Prototype
{
    // The game's side of missions: job boards, triggers, and the player's cargo and credits.
    // Mission rules are in Missions.cs and FreightContracts.cs; the screens in MissionPanels.cs.
    public sealed partial class SpaceMovementPrototype : IMissionPlayer
    {
        private sealed class JobBoard
        {
            // The simulation clock time this board was rolled, and when its offers expire (#71).
            internal long Rolled;
            internal double ExpiresAt;
            internal List<Mission> Offers=new List<Mission>();
        }

        private readonly MissionLog missionLog=new MissionLog();
        private readonly ShipmentHold playerShipments=new ShipmentHold();
        private readonly Dictionary<Body,JobBoard> jobBoards=new Dictionary<Body,JobBoard>();

        // The Commonwealth Sanction (#91): a one-off Commission bought at Unity Stardock from Standing 8.
        // Once held it stays, and unlocks the warships whose files ask for it.
        private bool commonwealthSanction;
        private const float SanctionStanding=8f;
        private const long SanctionPrice=100000;

        private bool SanctionOffered=>!commonwealthSanction&&dockedStation!=null&&IsUnityMarket(dockedStation)&&FederationStanding>=SanctionStanding-.0001f;

        private void ResetMissions()
        {
            commonwealthSanction=false;
            missionLog.Clear();
            jobBoards.Clear();
            pirateBoards.Clear();
            playerShipments.Clear();
            worldTraffic?.ClearHaulers();
        }

        // Lawful work is neither posted at nor sent to Outlaw stations.
        private static bool PostsLawfulJobs(Body station)=>
            station!=null&&station.Kind==GalaxyChunkPrototype.BodyKind.Station&&!GalaxyChunkPrototype.IsOutlawStation(station.StationType);

        private MissionSite SiteFor(Body station)=>new MissionSite(galaxy.Bodies.IndexOf(station),station.Name);

        private Body SiteBody(MissionSite site)=>site==null?null:SavedStation(site.Body,site.Name);

        // A station's board is rolled the first time the player docks and again 15 minutes later,
        // live if the player is still docked. Accepted offers leave it and do not come back.
        private JobBoard CurrentJobBoard()
        {
            if(!PostsLawfulJobs(dockedStation))return null;
            if(jobBoards.TryGetValue(dockedStation,out JobBoard board)&&marketTime<board.ExpiresAt)return board;
            board=new JobBoard{Rolled=(long)marketTime,ExpiresAt=marketTime+FreightRules.BoardSeconds};
            jobBoards[dockedStation]=board;
            var stations=new List<Body>();
            foreach(Body body in galaxy.Bodies)
                if(body!=dockedStation&&PostsLawfulJobs(body))stations.Add(body);
            commodityMarkets.TryGetValue(dockedStation,out CommodityMarket market);
            market?.Advance(marketTime);
            // Freight is real goods: what this station has to spare, taken to a nearby station that needs it.
            var spare=new Dictionary<Commodity,int>();
            var lanes=new List<FreightLane>();
            if(market!=null&&market.IsLive)
            {
                foreach(Commodity commodity in Enum.GetValues(typeof(Commodity)))
                {
                    int have=market.SpareStock(commodity);
                    if(have>=ProcurementRules.LeastVolume)spare[commodity]=have;
                }
                foreach(var route in EstimateJobRoutes(dockedStation,stations))
                {
                    if(spare.Count==0||!FreightRules.TryTimeLimit(route.Value,out _))continue;
                    Body destination=route.Key;
                    if(!commodityMarkets.TryGetValue(destination,out CommodityMarket buyer))continue;
                    buyer.Advance(marketTime);
                    var site=new FreightDestination(SiteFor(destination),route.Value,
                        Vector3.Distance(dockedStation.Position,destination.Position),galaxy.Stars[destination.SystemIndex].UniComAuthority);
                    foreach(CommodityMarket.Need need in buyer.Needs(ProcurementRules.LeastVolume))
                        if(spare.ContainsKey(need.Commodity))
                            lanes.Add(new FreightLane{Destination=site,Commodity=need.Commodity,Purpose=need.Purpose,Claimable=need.Quantity});
                }
            }
            MissionSite issuer=SiteFor(dockedStation);
            int seed=unchecked((galaxy.GalaxySeed*397^issuer.Body)*397^(int)board.Rolled);
            int development=Mathf.Clamp(Colony(dockedStation),0,5);
            // How many jobs appear, and how many of them are procurement (about one in four).
            var rollRandom=new System.Random(unchecked(seed^0x524F4C4C));
            int count=MissionRoll.Count(FederationStanding,rollRandom);
            int procurementWanted=MissionRoll.ProcurementCount(count,rollRandom);
            // Procurement is listed first, with its own random sequence.
            if(market!=null&&market.IsLive&&procurementWanted>0)
            {
                // Only goods the station really needs, and none the player already carries.
                var needs=ProcurementNeeds(market);
                foreach(ProcurementMission offer in ProcurementRules.CreateOffers(issuer,needs,(c,v)=>market.NeedPrice(c,v),
                    FederationStanding,development,procurementWanted,issuer.Body+":"+board.Rolled,new System.Random(unchecked(seed^0x50524F43))))board.Offers.Add(offer);
            }
            // Freight takes up the rest, including any procurement that could not be offered.
            int freightWanted=count-board.Offers.Count;
            if(freightWanted>0)
            {
                foreach(FreightMission offer in FreightRules.CreateOffers(issuer,lanes,spare,FederationStanding,development,freightWanted,
                    issuer.Body+":"+board.Rolled,new System.Random(seed)))board.Offers.Add(offer);
            }
            return board;
        }

        private List<ProcurementNeed> ProcurementNeeds(CommodityMarket market)
        {
            var result=new List<ProcurementNeed>();
            foreach(CommodityMarket.Need need in market.Needs(ProcurementRules.LeastVolume))
                if(playerCargo.Quantity(need.Commodity)==0)
                    result.Add(new ProcurementNeed{Commodity=need.Commodity,Quantity=need.Quantity,Purpose=need.Purpose,Text=need.Text});
            return result;
        }

        private void AcceptJob(JobBoard board,Mission offer)
        {
            if(!IsDocked||playerWrecked||!board.Offers.Contains(offer))return;
            if(!missionLog.Accept(offer,this))return;
            board.Offers.Remove(offer);
            // The issuer says where it is, so the autopilot can plan a route there.
            Body destination=SiteBody(offer.Destination);
            if(destination!=null)knownSystems.Add(destination.SystemIndex);
            if(offer is HijackMission hijack)
                foreach(Body station in new[]{SiteBody(hijack.From),SiteBody(hijack.To)})
                    if(station!=null)knownSystems.Add(station.SystemIndex);
        }

        private void TurnInMission(Mission mission)
        {
            if(!IsDocked||playerWrecked)return;
            if(!missionLog.TurnIn(mission,this,SiteFor(dockedStation))||mission.Status!=MissionStatus.Completed)return;
            // What the base was brought becomes its loot.
            if(mission is RequisitionMission requisition)SupplyPirates(requisition.Volume);
            else if(mission is HijackMission)SupplyPirates(PirateJobRules.ShipmentVolume);
        }

        // The shipment stays in the hold until it is jettisoned.
        private void AbandonMission(Mission mission)=>missionLog.Abandon(mission,this);

        private bool ShipmentWanted(string id)
        {
            foreach(Mission mission in missionLog.Missions)
                if(mission.Id==id&&mission.Status==MissionStatus.Active)return true;
            return false;
        }

        // Destruction and robbery take the shipments with the rest of the cargo.
        private void LoseShipments(string cause)
        {
            foreach(Shipment shipment in playerShipments.Shipments)
                Log(ShipLog.Category.Warning,shipment.Label+" for "+shipment.Destination+" "+cause+".");
            playerShipments.Clear();
        }

        private void UpdateMissions()
        {
            // First, so that a held Mule is not timed out.
            UpdateHijacks();
            missionLog.Update(this);
        }

        private void NotifyMissionsDocked(Body station)=>missionLog.Docked(this,SiteFor(station));

        private void NotifyMissionsHailed(WorldTraffic.Npc ship,Body station)
        {
            MissionContact contact=ship!=null
                ?new MissionContact(ship.Definition.displayName,null)
                :new MissionContact(station.Name,SiteFor(station));
            missionLog.Hailed(this,contact);
        }

        double IMissionPlayer.Clock=>marketTime;

        int IMissionPlayer.FreeCargoSpace=>Mathf.Max(0,PlayerCargoCapacity-PlayerCargoUsed);

        bool IMissionPlayer.HasShipment(string id)=>playerShipments.Has(id);

        void IMissionPlayer.LoadShipment(Shipment shipment)
        {
            playerShipments.Load(shipment);
            Log(ShipLog.Category.Commerce,"Loaded "+shipment.Label+" ("+shipment.Volume+" m³).");
        }

        void IMissionPlayer.UnloadShipment(string id)
        {
            string label="Cargo Shipment";
            foreach(Shipment shipment in playerShipments.Shipments)
                if(shipment.Id==id)label=shipment.Label;
            if(playerShipments.Remove(id))Log(ShipLog.Category.Commerce,"Delivered "+label+".");
        }
        bool IMissionPlayer.HasModule(string id)=>
            activeShipDefinition!=null&&Array.IndexOf(activeShipDefinition.installedModules,id)>=0;

        int IMissionPlayer.CargoCapacity=>PlayerCargoCapacity;

        int IMissionPlayer.CargoHeld(WorldTraffic.Commodity commodity)=>playerCargo.Quantity(commodity);

        int IMissionPlayer.DeliverableCargo(WorldTraffic.Commodity commodity)=>
            IsDocked?playerCargo.Saleable(commodity,dockedStation.SystemIndex,marketTime):playerCargo.Quantity(commodity);

        bool IMissionPlayer.TakeCargo(WorldTraffic.Commodity commodity,int quantity)
        {
            if(!IsDocked||quantity<=0||playerCargo.Saleable(commodity,dockedStation.SystemIndex,marketTime)<quantity)return false;
            playerCargo.RemoveForSale(commodity,quantity,dockedStation.SystemIndex,marketTime);
            if(playerCargo.Quantity(commodity)==0)playerAverageCosts[(int)commodity]=0;
            Log(ShipLog.Category.Commerce,"Delivered "+quantity.ToString("N0")+" "+CommodityMarket.Names[(int)commodity]+".");
            return true;
        }

        private CommodityMarket MarketOf(MissionSite site)
        {
            Body body=SiteBody(site);
            if(body==null||!commodityMarkets.TryGetValue(body,out CommodityMarket market))return null;
            market.Advance(marketTime);
            return market;
        }

        int IMissionPlayer.SpareStock(MissionSite station,WorldTraffic.Commodity commodity)=>MarketOf(station)?.SpareStock(commodity)??0;

        bool IMissionPlayer.TakeGoods(MissionSite station,WorldTraffic.Commodity commodity,int units)=>
            MarketOf(station)?.TakeSpare(commodity,units)??false;

        int IMissionPlayer.ClaimableNeed(MissionSite station,WorldTraffic.Commodity commodity,int purpose)=>
            MarketOf(station)?.ClaimableNeed(commodity,purpose)??0;

        void IMissionPlayer.ClaimNeed(MissionSite station,WorldTraffic.Commodity commodity,int units,int purpose)=>
            MarketOf(station)?.ClaimNeed(commodity,units,purpose);

        void IMissionPlayer.ReleaseNeed(MissionSite station,WorldTraffic.Commodity commodity,int units,int purpose)=>
            MarketOf(station)?.ReleaseNeed(commodity,units,purpose);

        void IMissionPlayer.DeliverGoods(MissionSite station,WorldTraffic.Commodity commodity,int units,int purpose)
        {
            MarketOf(station)?.DeliverNeed(commodity,units,purpose);
            Log(ShipLog.Category.Commerce,"Delivered "+units.ToString("N0")+" "+CommodityMarket.Names[(int)commodity]+" to "+station.Name+"'s stock.");
        }

        void IMissionPlayer.Pay(long amount,string payer,EarningsKind kind)
        {
            long received=Math.Max(0,Math.Min(amount,long.MaxValue-playerCredits));
            playerCredits+=received;
            earnings.Record(kind,received);
            Log(ShipLog.Category.Commerce,"Received "+received.ToString("N0")+" ₵ from "+payer+".");
        }

        void IMissionPlayer.Transmit(string speaker,string message)=>
            Log(ShipLog.Category.Communications,speaker+": "+message);

        void IMissionPlayer.Report(string message,bool warning)=>
            Log(warning?ShipLog.Category.Warning:ShipLog.Category.Systems,message);
    }
}
