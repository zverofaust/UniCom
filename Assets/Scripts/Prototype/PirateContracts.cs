using System;
using Commodity=UniCom.Prototype.WorldTraffic.Commodity;

namespace UniCom.Prototype
{
    // The jobs pirates offer at Havens and Freeports. No screen code; see Design/Piracy.md.

    // Buy goods anywhere and bring them back to the base. The goods become its loot.
    internal sealed class RequisitionMission:Mission
    {
        internal readonly Commodity Commodity;
        internal readonly int Volume;

        internal RequisitionMission(MissionSite station,Commodity commodity,int volume)
        {
            Issuer=Destination=station;
            Commodity=commodity;
            Volume=volume;
            Requirements.Add(new CargoCapacityRequirement(volume));
            Requirements.Add(new NotAboardRequirement(commodity));
        }

        private string Name=>CommodityMarket.Names[(int)Commodity];
        private string Load=>Volume.ToString("N0")+" m³ of "+Name;
        internal override bool Illicit=>true;
        internal override string TypeName=>"Requisition";
        internal override EarningsKind PayKind=>EarningsKind.Procurement;
        internal override string Objective=>"Deliver "+Load+" to "+Destination.Name;
        internal override string Progress(IMissionPlayer player)=>
            "Aboard: "+Math.Min(player.CargoHeld(Commodity),Volume).ToString("N0")+" / "+Volume.ToString("N0")+" m³ required";

        internal override void OnAccepted(IMissionPlayer player)=>
            player.Transmit(Issuer.Name,"We want "+Load+". Get it however you like and bring it here.");

        // By name: a Freeport's place in the body list can change.
        internal override bool TurnsInAt(MissionSite station)=>station.Name==Destination.Name;
        internal override bool ReadyToTurnIn(IMissionPlayer player)=>player.DeliverableCargo(Commodity)>=Volume;
        internal override string TurnInStatus(IMissionPlayer player)=>
            "Deliverable "+Name+": "+Math.Min(player.DeliverableCargo(Commodity),Volume).ToString("N0")+" / "+Volume.ToString("N0")+" m³";

        internal override void OnTurnIn(IMissionPlayer player)
        {
            if(!player.TakeCargo(Commodity,Volume))return;
            player.Transmit(Destination.Name,"That's the lot. Your money.");
            Complete(player);
        }

        internal override void OnDocked(IMissionPlayer player,MissionSite station)
        {
            if(!TurnsInAt(station))return;
            player.Transmit(Destination.Name,ReadyToTurnIn(player)
                ?"Got our goods? Hand them in at the Illicit Job Board."
                :"We're still waiting on "+Load+".");
        }
    }

    // Carry a sealed Contraband Package, which a customs scan can find, to another station.
    internal sealed class SmugglingMission:Mission
    {
        internal readonly int Volume;
        internal long Distance;

        internal SmugglingMission(int volume)
        {
            Volume=volume;
            Requirements.Add(new CargoSpaceRequirement(volume));
        }

        private string Load=>Volume.ToString("N0")+" m³ Contraband Package";
        internal override bool Illicit=>true;
        internal override string TypeName=>"Smuggling run";
        internal override string Objective=>"Deliver a "+Load+" to "+Destination.Name;
        internal override string Progress(IMissionPlayer player)=>
            "Aboard: "+(player.HasShipment(Id)?Volume:0).ToString("N0")+" / "+Volume.ToString("N0")+" m³ required"+
            (player.HasShipment(Id)?"":" - package lost");

        internal override void OnAccepted(IMissionPlayer player)
        {
            player.LoadShipment(new Shipment(Id,Volume,Destination.Name,true));
            player.Transmit(Issuer.Name,"The package is aboard. Get it to "+Destination.Name+", and don't let ComSec scan you.");
        }

        internal override bool TurnsInAt(MissionSite station)=>station.Name==Destination.Name;
        internal override bool ReadyToTurnIn(IMissionPlayer player)=>player.HasShipment(Id);
        internal override string TurnInStatus(IMissionPlayer player)=>
            player.HasShipment(Id)?"Package in Ship Cargohold":"Package not in Ship Cargohold";

        internal override void OnTurnIn(IMissionPlayer player)
        {
            player.UnloadShipment(Id);
            player.Transmit(Destination.Name,"Package received. Payment sent.");
            Complete(player);
        }

        internal override void OnDocked(IMissionPlayer player,MissionSite station)
        {
            if(!TurnsInAt(station)||!player.HasShipment(Id))return;
            player.Transmit("Unknown contact","Drop the package at the Illicit Job Board.");
        }
    }

    internal static class PirateJobRules
    {
        internal const int MostOffers=3;
        internal const double SmugglingRange=1000000;
        internal const int SmugglingPayMultiple=3;
        internal const int LeastPackage=25,MostPackage=125;
        internal const double RequisitionPremium=.25;

        // Three times what an ordinary freight job of the same size and distance averages.
        internal static long SmugglingPay(int volume,long distance,int destinationAuthority)=>
            SmugglingPayMultiple*FreightRules.Pay(volume,FreightRules.MeanRateTenths,distance,destinationAuthority,false).Total;

        // The commodity's standard price and a quarter again.
        internal static long RequisitionPay(long standardPrice,int volume)=>
            ProcurementRules.UnitPay(standardPrice,RequisitionPremium)*volume;
    }

    // Between the pirate jobs and their saved records.
    internal static class PirateJobSave
    {
        private const string Requisition="requisition",Smuggling="smuggling";

        internal static bool IsPirate(string type)=>type==Requisition||type==Smuggling;

        internal static SavedMission Capture(Mission m)
        {
            var saved=new SavedMission
            {
                id=m.Id,status=m.Status.ToString(),
                issuerBody=m.Issuer.Body,issuerName=m.Issuer.Name,
                destinationBody=m.Destination.Body,destinationName=m.Destination.Name,
                timeLimit=m.TimeLimit,deadline=m.Deadline,finishedAt=m.FinishedAt,
                payout=m.Payout,stage=m.Stage,stageStarted=m.StageStarted,outcome=m.Outcome
            };
            if(m is RequisitionMission requisition)
            {
                saved.type=Requisition;
                saved.volume=requisition.Volume;
                saved.commodity=requisition.Commodity.ToString();
            }
            else if(m is SmugglingMission smuggling)
            {
                saved.type=Smuggling;
                saved.volume=smuggling.Volume;
                saved.distance=smuggling.Distance;
            }
            else return null;
            return saved;
        }

        // Null for a record this version cannot understand.
        internal static Mission Restore(SavedMission s)
        {
            if(s==null||s.volume<=0||s.payout<0||!Enum.TryParse(s.status,out MissionStatus status))return null;
            var issuer=new MissionSite(s.issuerBody,s.issuerName);
            var destination=new MissionSite(s.destinationBody,s.destinationName);
            Mission mission;
            if(s.type==Requisition)
            {
                if(!Enum.TryParse(s.commodity,out Commodity commodity))return null;
                mission=new RequisitionMission(issuer,commodity,s.volume);
            }
            else if(s.type==Smuggling)mission=new SmugglingMission(s.volume){Issuer=issuer,Destination=destination,Distance=s.distance};
            else return null;
            mission.Id=s.id;mission.Status=status;mission.TimeLimit=s.timeLimit;mission.Deadline=s.deadline;
            mission.FinishedAt=s.finishedAt;mission.Payout=s.payout;mission.Stage=s.stage;
            mission.StageStarted=s.stageStarted;mission.Outcome=s.outcome??"";
            return mission;
        }
    }
}
