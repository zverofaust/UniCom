using System;
using System.Collections.Generic;

namespace UniCom.Prototype
{
    // The freight delivery mission: its rules, its offers and their provisional tuning.
    // No screen or Unity code; see Design/Missions.md.
    internal sealed class FreightMission:Mission
    {
        internal readonly int Volume;
        // The estimated trip when the offer was made, without the allowance. Sets the time limit.
        internal readonly double RouteSeconds;
        // The inputs of the pay formula. Distance is straight-line and affects pay only.
        internal int RateTenths;
        internal long Distance;
        internal int DestinationAuthority;
        internal bool Express;

        internal FreightMission(int volume,double routeSeconds)
        {
            Volume=volume;
            RouteSeconds=routeSeconds;
            Requirements.Add(new CargoSpaceRequirement(volume));
        }

        internal FreightPay PayBreakdown=>FreightRules.Pay(Volume,RateTenths,Distance,DestinationAuthority,Express);

        private string Load=>Volume.ToString("N0")+" m³ Cargo Shipment";
        internal override string TypeName=>Express?"Express freight delivery":"Freight delivery";
        internal override string Objective=>"Deliver a "+Load+" to "+Destination.Name;
        internal override string Progress(IMissionPlayer player)=>
            "Aboard: "+(player.HasShipment(Id)?Volume:0).ToString("N0")+" / "+Volume.ToString("N0")+" m³ required"+
            (player.HasShipment(Id)?"":" - shipment lost");

        internal override void OnAccepted(IMissionPlayer player)
        {
            player.LoadShipment(new Shipment(Id,Volume,Destination.Name));
            player.Transmit(Issuer.Name,"Your "+Load+" is aboard. Get it to "+Destination.Name+" before the deadline.");
        }

        internal override bool TurnsInAt(MissionSite station)=>station.Body==Destination.Body;
        internal override bool ReadyToTurnIn(IMissionPlayer player)=>player.HasShipment(Id);
        internal override string TurnInStatus(IMissionPlayer player)=>
            player.HasShipment(Id)?"Shipment in Ship Cargohold":"Shipment not in Ship Cargohold";

        internal override void OnTurnIn(IMissionPlayer player)
        {
            player.UnloadShipment(Id);
            player.Transmit(Destination.Name,"Cargo Shipment received. Payment sent.");
            Complete(player);
        }

        // Arriving does not deliver: the player turns the shipment in at the Job Board.
        internal override void OnDocked(IMissionPlayer player,MissionSite station)
        {
            if(!TurnsInAt(station))return;
            player.Transmit(Destination.Name,player.HasShipment(Id)
                ?"We're expecting your shipment. Turn it in at our Job Board."
                :"We're expecting a "+Load+", but yours isn't aboard.");
        }

        internal override void OnHail(IMissionPlayer player,MissionContact contact)
        {
            if(contact.Station==null||!TurnsInAt(contact.Station))return;
            player.Transmit(Destination.Name,player.HasShipment(Id)
                ?"We're ready for your shipment. Dock and turn it in at our Job Board."
                :"We're expecting a "+Load+", but yours isn't aboard.");
        }
    }

    // Each part of a freight payout, as shown on the Job Board.
    internal struct FreightPay
    {
        internal long Base;
        // The part of the distance that travel pay is worked out on.
        internal long PaidDistance;
        internal long Travel;
        internal bool TravelCapped;
        internal double HazardFraction;
        internal long Hazard;
        internal long Express;
        internal long Total=>Base+Travel+Hazard+Express;
    }

    // A destination an offer could name.
    internal struct FreightDestination
    {
        internal readonly MissionSite Station;
        internal readonly double RouteSeconds;
        internal readonly double Distance;
        internal readonly int Authority;
        internal FreightDestination(MissionSite station,double routeSeconds,double distance,int authority)
        {
            Station=station;
            RouteSeconds=routeSeconds;
            Distance=distance;
            Authority=authority;
        }
    }

    // All values are provisional.
    internal static class FreightRules
    {
        internal const int OffersPerBoard=8;
        internal const double BoardSeconds=900;
        // The allowance for docking, detours and recovering cargo, on top of the estimated trip.
        private const double AllowanceFraction=.5;
        private const double MinimumAllowance=180;
        private const double LongestContract=1800;
        // Pay. The base rate per m³ is held in tenths: 28 with 10% variation either way.
        private const int MeanRateTenths=280;
        private const int RateVariationTenths=28;
        internal const double TravelRate=.002;
        // Only the distance beyond this is paid for.
        internal const long FreeTravelDistance=250000;
        // Most that distance can pay, before hazard and express premiums.
        internal const long TravelCap=2000;
        private const double GreatestHazardFraction=.25;
        // A system with a station never has an Authority below 2, so full hazard pay is there.
        private const int FullHazardAuthority=2;
        private const int SafestAuthority=10;
        private const double ExpressFraction=.1;
        // Express jobs are shown only from this Standing, and are rare even then.
        private const float ExpressStanding=2f;
        private const double ExpressChance=.1;
        // Small, medium, large and very large loads, in m³.
        private static readonly int[] SmallestLoad={5,30,105,305};
        private static readonly int[] LargestLoad={25,100,300,550};
        // Chance of each size, with the least and the most development and Standing.
        private static readonly double[] LowWeights={50,35,12,3};
        private static readonly double[] HighWeights={25,28,30,17};
        // Boards always carry this many small loads, so small ships have work.
        private const int GuaranteedSmall=2;

        // False when the trip and its full allowance do not fit; the allowance is never trimmed.
        internal static bool TryTimeLimit(double routeSeconds,out double timeLimit)
        {
            double allowance=Math.Max(MinimumAllowance,routeSeconds*AllowanceFraction);
            timeLimit=Math.Ceiling(routeSeconds+allowance-.001);
            return routeSeconds>=0&&timeLimit<=LongestContract;
        }

        private static long Cedi(double amount)=>(long)Math.Round(amount,MidpointRounding.AwayFromZero);

        // Full hazard pay at Authority 2 or lower, none at Authority 10, in whole percentages.
        internal static double HazardFraction(int authority)
        {
            double danger=Clamp01((SafestAuthority-authority)/(double)(SafestAuthority-FullHazardAuthority));
            return Math.Round(GreatestHazardFraction*danger*100,MidpointRounding.AwayFromZero)/100;
        }

        // Hazard pay is a share of base plus travel; the express premium is a share of all three.
        internal static FreightPay Pay(int volume,int rateTenths,long distance,int authority,bool express)
        {
            long paidDistance=Math.Max(0,distance-FreeTravelDistance);
            var pay=new FreightPay
            {
                Base=Cedi(volume*rateTenths/10.0),
                PaidDistance=paidDistance,
                Travel=Math.Min(Cedi(paidDistance*TravelRate),TravelCap),
                TravelCapped=Cedi(paidDistance*TravelRate)>TravelCap,
                HazardFraction=HazardFraction(authority)
            };
            pay.Hazard=Cedi((pay.Base+pay.Travel)*pay.HazardFraction);
            if(express)pay.Express=Cedi((pay.Base+pay.Travel+pay.Hazard)*ExpressFraction);
            return pay;
        }

        // The issuing colony's development (0 to 5) and Standing (-10 to +10) count equally.
        private static int RollSize(float standing,int development,Random rng)
        {
            double scale=Clamp01((standing+10)/20.0)*.5+Clamp01(development/5.0)*.5;
            var weights=new double[LowWeights.Length];
            double total=0;
            for(int i=0;i<weights.Length;i++)
            {
                weights[i]=LowWeights[i]+(HighWeights[i]-LowWeights[i])*scale;
                total+=weights[i];
            }
            double roll=rng.NextDouble()*total;
            for(int i=0;i<weights.Length;i++)
            {
                if(roll<weights[i])return i;
                roll-=weights[i];
            }
            return 0;
        }

        private static double Clamp01(double value)=>value<0?0:value>1?1:value;

        // A load size in m³, in steps of 5.
        internal static int RollVolume(float standing,int development,Random rng)=>
            VolumeOfSize(RollSize(standing,development,rng),rng);

        private static int VolumeOfSize(int size,Random rng)=>rng.Next(SmallestLoad[size]/5,LargestLoad[size]/5+1)*5;

        internal static List<FreightMission> CreateOffers(MissionSite issuer,IReadOnlyList<FreightDestination> destinations,float standing,int development,string idPrefix,Random rng)
        {
            var offers=new List<FreightMission>();
            var reachable=new List<FreightDestination>();
            foreach(FreightDestination destination in destinations)
                if(destination.Station.Body!=issuer.Body&&TryTimeLimit(destination.RouteSeconds,out _))reachable.Add(destination);
            if(reachable.Count==0)return offers;
            for(int i=0;i<OffersPerBoard;i++)
            {
                FreightDestination destination=reachable[rng.Next(reachable.Count)];
                int size=i<GuaranteedSmall?0:RollSize(standing,development,rng);
                int volume=VolumeOfSize(size,rng);
                TryTimeLimit(destination.RouteSeconds,out double timeLimit);
                var offer=new FreightMission(volume,destination.RouteSeconds)
                {
                    Id=idPrefix+":"+i,
                    Issuer=issuer,
                    Destination=destination.Station,
                    TimeLimit=timeLimit,
                    RateTenths=rng.Next(MeanRateTenths-RateVariationTenths,MeanRateTenths+RateVariationTenths+1),
                    Distance=Cedi(destination.Distance),
                    DestinationAuthority=destination.Authority,
                    Express=standing>=ExpressStanding&&rng.NextDouble()<ExpressChance
                };
                offer.Payout=offer.PayBreakdown.Total;
                offers.Add(offer);
            }
            offers.Sort((a,b)=>a.Volume.CompareTo(b.Volume));
            return offers;
        }
    }
}
