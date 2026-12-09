using System;
using System.Collections.Generic;
using Commodity=UniCom.Prototype.WorldTraffic.Commodity;

namespace UniCom.Prototype
{
    // The procurement mission: a station asks for goods it really needs, which the player sources
    // with their own credits and brings back. No screen code; see Design/Missions.md and
    // Design/EconomyJobs.md.
    internal sealed class ProcurementMission:Mission
    {
        internal readonly Commodity Commodity;
        internal readonly int Volume;
        // What the station lacks, as shown on the offer ("short 2.1 cycles").
        internal string Need="";
        // Which of the buyer's needs this fills (0 industry input, 1 colony, 2 Hub stock).
        internal int Purpose;

        // The goods go back to the station that asks for them.
        internal ProcurementMission(MissionSite station,Commodity commodity,int volume)
        {
            Issuer=Destination=station;
            Commodity=commodity;
            Volume=volume;
            Requirements.Add(new CargoCapacityRequirement(volume));
            Requirements.Add(new NotAboardRequirement(commodity));
        }

        // Accepting claims part of the station's need, so it is not also fetched by cargo ships.
        internal void RequireOpenNeed()=>Requirements.Add(new NeedOpenRequirement(Destination,Commodity,Purpose,Volume));

        private string Name=>CommodityMarket.Names[(int)Commodity];
        private string Load=>Volume.ToString("N0")+" m³ of "+Name;
        internal override string TypeName=>"Procurement";
        internal override EarningsKind PayKind=>EarningsKind.Procurement;
        internal override string Objective=>"Deliver "+Load+" to "+Destination.Name;
        internal override string Progress(IMissionPlayer player)=>
            "Aboard: "+Math.Min(player.CargoHeld(Commodity),Volume).ToString("N0")+" / "+Volume.ToString("N0")+" m³ required";

        internal override void OnAccepted(IMissionPlayer player)
        {
            player.ClaimNeed(Destination,Commodity,Volume,Purpose);
            player.Transmit(Issuer.Name,"We need "+Load+". Buy it where you like and bring it back before the deadline.");
        }

        // A job that fails gives its share of the need back to the cargo ships.
        internal override void OnFailed(IMissionPlayer player)=>player.ReleaseNeed(Destination,Commodity,Volume,Purpose);

        internal override bool TurnsInAt(MissionSite station)=>station.Body==Destination.Body;
        // Locally stolen goods cannot be handed over, just as they cannot be sold.
        internal override bool ReadyToTurnIn(IMissionPlayer player)=>player.DeliverableCargo(Commodity)>=Volume;
        internal override string TurnInStatus(IMissionPlayer player)=>
            "Deliverable "+Name+": "+Math.Min(player.DeliverableCargo(Commodity),Volume).ToString("N0")+" / "+Volume.ToString("N0")+" m³";

        internal override void OnTurnIn(IMissionPlayer player)
        {
            if(!player.TakeCargo(Commodity,Volume))return;
            player.DeliverGoods(Destination,Commodity,Volume,Purpose);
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

    // The buyer must still have enough open need for this job to claim.
    internal sealed class NeedOpenRequirement:MissionRequirement
    {
        private readonly MissionSite station;
        private readonly Commodity commodity;
        private readonly int purpose,volume;
        internal NeedOpenRequirement(MissionSite station,Commodity commodity,int purpose,int volume)
        {
            this.station=station;
            this.commodity=commodity;
            this.purpose=purpose;
            this.volume=volume;
        }
        internal override RequirementCheck Check(IMissionPlayer player)
        {
            string name=CommodityMarket.Names[(int)commodity];
            int open=player.ClaimableNeed(station,commodity,purpose);
            return new RequirementCheck(open>=volume,station.Name+" still needing "+name,
                open<=0?"no longer needed":"only "+open.ToString("N0")+" m³ still open to claim");
        }
    }

    // One thing a station really needs, from its buy orders.
    internal struct ProcurementNeed
    {
        internal Commodity Commodity;
        // How much a job may still claim.
        internal int Quantity;
        internal int Purpose;
        internal string Text;
    }

    // All values are provisional. See Design/EconomyJobs.md.
    internal static class ProcurementRules
    {
        internal const double TimeLimit=1800;
        // A company does not pay its full buy price for a contract: the goods are valued at this
        // share of the station's price (owner, 2026-12-09, after a test paid about double the cost),
        // and the premium below is added to that.
        internal const double ValueShare=.65;
        internal const double Premium=.10;
        // Jobs under this many m³ are not offered.
        internal const int LeastVolume=20;

        internal static long UnitPay(long stationPrice,double premium)=>
            (long)Math.Round(stationPrice*ValueShare*(1+premium),MidpointRounding.AwayFromZero);

        internal static long Payout(long unitPay,int volume)=>unitPay*volume;

        // The price is for one unit when this many are delivered.
        internal static List<ProcurementMission> CreateOffers(MissionSite issuer,List<ProcurementNeed> needs,
            Func<Commodity,int,long> price,float standing,int development,int count,string idPrefix,Random rng)
        {
            var offers=new List<ProcurementMission>();
            var remaining=new List<ProcurementNeed>(needs);
            for(int i=0;i<count&&remaining.Count>0;i++)
            {
                ProcurementNeed need=remaining[rng.Next(remaining.Count)];
                remaining.Remove(need);
                // The same range of load sizes as freight, but never more than a job may claim.
                int volume=Math.Min(FreightRules.RollVolume(standing,development,rng),need.Quantity);
                if(volume<LeastVolume)continue;
                long payout=Payout(UnitPay(price(need.Commodity,volume),Premium),volume);
                var offer=new ProcurementMission(issuer,need.Commodity,volume)
                {
                    Id=idPrefix+":P"+i,
                    TimeLimit=TimeLimit,
                    Payout=payout,
                    Need=need.Text,
                    Purpose=need.Purpose
                };
                offer.RequireOpenNeed();
                offers.Add(offer);
            }
            return offers;
        }
    }
}
