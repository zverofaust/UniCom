using System;
using System.Collections.Generic;
using Commodity=UniCom.Prototype.WorldTraffic.Commodity;

namespace UniCom.Prototype
{
    // The procurement mission: a station asks for goods the player sources with their own
    // credits and brings back. No screen code; see Design/Missions.md.
    internal sealed class ProcurementMission:Mission
    {
        internal readonly Commodity Commodity;
        internal readonly int Volume;

        // The goods go back to the station that asks for them.
        internal ProcurementMission(MissionSite station,Commodity commodity,int volume)
        {
            Issuer=Destination=station;
            Commodity=commodity;
            Volume=volume;
            Requirements.Add(new CargoCapacityRequirement(volume));
            Requirements.Add(new NotAboardRequirement(commodity));
            Requirements.Add(new NotSoldRequirement(station,commodity));
        }

        private string Name=>CommodityMarket.Names[(int)Commodity];
        private string Load=>Volume.ToString("N0")+" m³ of "+Name;
        internal override string TypeName=>"Procurement";
        internal override EarningsKind PayKind=>EarningsKind.Procurement;
        internal override string Objective=>"Deliver "+Load+" to "+Destination.Name;
        internal override string Progress(IMissionPlayer player)=>
            "Aboard: "+Math.Min(player.CargoHeld(Commodity),Volume).ToString("N0")+" / "+Volume.ToString("N0")+" m³ required";

        internal override void OnAccepted(IMissionPlayer player)=>
            player.Transmit(Issuer.Name,"We need "+Load+". Buy it where you like and bring it back before the deadline.");

        internal override bool TurnsInAt(MissionSite station)=>station.Body==Destination.Body;
        // Locally stolen goods cannot be handed over, just as they cannot be sold.
        internal override bool ReadyToTurnIn(IMissionPlayer player)=>player.DeliverableCargo(Commodity)>=Volume;
        internal override string TurnInStatus(IMissionPlayer player)=>
            "Deliverable "+Name+": "+Math.Min(player.DeliverableCargo(Commodity),Volume).ToString("N0")+" / "+Volume.ToString("N0")+" m³";

        internal override void OnTurnIn(IMissionPlayer player)
        {
            if(!player.TakeCargo(Commodity,Volume))return;
            player.Transmit(Destination.Name,"Goods received. Payment sent.");
            Complete(player);
        }

        internal override void OnDocked(IMissionPlayer player,MissionSite station)
        {
            if(!TurnsInAt(station))return;
            player.Transmit(Destination.Name,ReadyToTurnIn(player)
                ?"We're expecting your goods. Turn them in at our Job Board."
                :"We're still waiting on "+Load+".");
        }

        internal override void OnHail(IMissionPlayer player,MissionContact contact)
        {
            if(contact.Station==null||!TurnsInAt(contact.Station))return;
            player.Transmit(Destination.Name,player.CargoHeld(Commodity)>=Volume
                ?"We're ready for your goods. Dock and turn them in at our Job Board."
                :"We're still waiting on "+Load+".");
        }
    }

    // The ship's whole hold must be able to take the goods; making room is up to the player.
    internal sealed class CargoCapacityRequirement:MissionRequirement
    {
        private readonly int volume;
        internal CargoCapacityRequirement(int volume)
        {
            this.volume=volume;
        }
        internal override RequirementCheck Check(IMissionPlayer player)
        {
            int capacity=player.CargoCapacity;
            return new RequirementCheck(capacity>=volume,volume.ToString("N0")+" m³ total cargo capacity",
                "your hold takes "+capacity.ToString("N0")+" m³");
        }
    }

    // Stops the player picking jobs for goods already in the hold.
    internal sealed class NotAboardRequirement:MissionRequirement
    {
        private readonly Commodity commodity;
        internal NotAboardRequirement(Commodity commodity)
        {
            this.commodity=commodity;
        }
        internal override RequirementCheck Check(IMissionPlayer player)
        {
            string name=CommodityMarket.Names[(int)commodity];
            int held=player.CargoHeld(commodity);
            return new RequirementCheck(held==0,"no "+name+" already aboard",
                "unavailable while you carry "+held.ToString("N0")+" m³ of it");
        }
    }

    // Stops a job that could be filled from the issuing station's own market.
    internal sealed class NotSoldRequirement:MissionRequirement
    {
        private readonly MissionSite station;
        private readonly Commodity commodity;
        internal NotSoldRequirement(MissionSite station,Commodity commodity)
        {
            this.station=station;
            this.commodity=commodity;
        }
        internal override RequirementCheck Check(IMissionPlayer player)
        {
            string name=CommodityMarket.Names[(int)commodity];
            return new RequirementCheck(!player.StationSells(station,commodity),station.Name+" not selling "+name,
                "unavailable now that this station sells it");
        }
    }

    // All values are provisional.
    internal static class ProcurementRules
    {
        internal const int OffersPerBoard=2;
        internal const double TimeLimit=1800;
        // Paid on top of the most any station could offer for the same goods.
        internal const double Premium=.10;

        internal static long UnitPay(Commodity commodity)=>
            (long)Math.Round(CommodityMarket.BestBuyPrice(commodity)*(1+Premium),MidpointRounding.AwayFromZero);

        internal static long Payout(Commodity commodity,int volume)=>UnitPay(commodity)*volume;

        // Black Market Goods are not lawful work.
        internal static List<Commodity> Candidates(Func<Commodity,bool> excluded)
        {
            var result=new List<Commodity>();
            foreach(Commodity commodity in Enum.GetValues(typeof(Commodity)))
                if(commodity!=Commodity.BlackMarketGoods&&!excluded(commodity))result.Add(commodity);
            return result;
        }

        internal static List<ProcurementMission> CreateOffers(MissionSite issuer,List<Commodity> candidates,
            float standing,int development,string idPrefix,Random rng)
        {
            var offers=new List<ProcurementMission>();
            var remaining=new List<Commodity>(candidates);
            for(int i=0;i<OffersPerBoard&&remaining.Count>0;i++)
            {
                int pick=rng.Next(remaining.Count);
                Commodity commodity=remaining[pick];
                remaining.RemoveAt(pick);
                // The same range of load sizes as freight.
                int volume=FreightRules.RollVolume(standing,development,rng);
                offers.Add(new ProcurementMission(issuer,commodity,volume)
                {
                    Id=idPrefix+":P"+i,
                    TimeLimit=TimeLimit,
                    Payout=Payout(commodity,volume)
                });
            }
            return offers;
        }
    }
}
