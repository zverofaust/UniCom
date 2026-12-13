using System;
using System.Collections.Generic;
using UnityEngine;
using Commodity=UniCom.Prototype.WorldTraffic.Commodity;
using Body=UniCom.Prototype.GalaxyChunkPrototype.Body;
using BodyKind=UniCom.Prototype.GalaxyChunkPrototype.BodyKind;

namespace UniCom.Prototype
{
    // The game's side of pirate jobs and Freeport rumours. Mission rules are in PirateContracts.cs.
    public sealed partial class SpaceMovementPrototype
    {
        // One in this many stations has heard of any one Freeport.
        private const int RumourShare=4;
        private const float FreeportRumourRange=500000f;
        private readonly Dictionary<Body,JobBoard> pirateBoards=new Dictionary<Body,JobBoard>();

        // The base behind the Haven or Freeport the player is docked at. Null anywhere else, and
        // at the station of a destroyed Freeport.
        private PirateBase DockedPirateBase()
        {
            PirateEconomy current=CurrentPirates();
            if(current==null||!IsDocked||!GalaxyChunkPrototype.IsOutlawStation(dockedStation.StationType))return null;
            return current.Bases.Find(b=>b.Haven!=dockedStation.Freeport&&b.System==dockedStation.SystemIndex);
        }

        // Rolled like a station's Job Board: on the first visit and again 15 minutes later.
        private JobBoard CurrentPirateBoard()
        {
            if(DockedPirateBase()==null)return null;
            if(pirateBoards.TryGetValue(dockedStation,out JobBoard board)&&marketTime<board.ExpiresAt)return board;
            board=new JobBoard{Rolled=(long)marketTime,ExpiresAt=marketTime+FreightRules.BoardSeconds};
            pirateBoards[dockedStation]=board;
            MissionSite issuer=SiteFor(dockedStation);
            var rng=new System.Random(unchecked((galaxy.GalaxySeed*397^issuer.Body)*397^(int)board.Rolled^0x50495241));
            var destinations=new List<Body>();
            foreach(Body body in galaxy.Bodies)
                if(body!=dockedStation&&body.Kind==BodyKind.Station&&!UnfoundFreeport(body)&&
                    body.StationType!=GalaxyChunkPrototype.StationArchetype.BanditOutpost&&
                    Vector3.Distance(dockedStation.Position,body.Position)<=PirateJobRules.SmugglingRange)destinations.Add(body);
            int count=rng.Next(1,PirateJobRules.MostOffers+1);
            for(int i=0;i<count;i++)
            {
                string id=issuer.Body+":"+board.Rolled+":X"+i;
                if(destinations.Count>0&&rng.Next(2)==0)board.Offers.Add(SmugglingOffer(issuer,destinations,id,rng));
                else board.Offers.Add(RequisitionOffer(issuer,id,rng));
            }
            return board;
        }

        private Mission SmugglingOffer(MissionSite issuer,List<Body> destinations,string id,System.Random rng)
        {
            Body destination=destinations[rng.Next(destinations.Count)];
            destinations.Remove(destination);
            int volume=rng.Next(PirateJobRules.LeastPackage/5,PirateJobRules.MostPackage/5+1)*5;
            float route=EstimateJobRoutes(dockedStation,new List<Body>{destination})[destination];
            // The same allowance as freight, without its limit on the whole trip.
            FreightRules.TryTimeLimit(route,out double timeLimit);
            long distance=(long)Math.Round(Vector3.Distance(dockedStation.Position,destination.Position));
            return new SmugglingMission(volume)
            {
                Id=id,Issuer=issuer,Destination=SiteFor(destination),TimeLimit=timeLimit,Distance=distance,
                Payout=PirateJobRules.SmugglingPay(volume,distance,galaxy.Stars[destination.SystemIndex].UniComAuthority)
            };
        }

        private Mission RequisitionOffer(MissionSite issuer,string id,System.Random rng)
        {
            // Any trade good; contraband is not asked for.
            var goods=new List<Commodity>();
            foreach(Commodity commodity in Enum.GetValues(typeof(Commodity)))
                if(commodity!=Commodity.BlackMarketGoods)goods.Add(commodity);
            Commodity wanted=goods[rng.Next(goods.Count)];
            int volume=FreightRules.RollVolume(FederationStanding,Colony(dockedStation),rng);
            return new RequisitionMission(issuer,wanted,volume)
            {
                Id=id,TimeLimit=ProcurementRules.TimeLimit,
                Payout=PirateJobRules.RequisitionPay(CommodityMarket.ReferencePrice(wanted),volume)
            };
        }

        // Jobs from or to a Freeport that has gone end without penalty.
        private void EndJobsOfStation(Body station)
        {
            pirateBoards.Remove(station);
            foreach(Mission mission in new List<Mission>(missionLog.Missions))
                if(mission.Illicit&&mission.Status==MissionStatus.Active&&
                    (mission.Issuer.Name==station.Name||mission.Destination.Name==station.Name))
                    mission.Fail(this,"The Freeport is gone.");
        }

        // Some stations' contacts have heard of a Freeport the player has not found.
        private void AddFreeportRumours(List<ContactLead> result,Vector3 origin)
        {
            PirateEconomy current=CurrentPirates();
            if(current==null)return;
            foreach(PirateBase one in current.Bases)
            {
                if(one.Haven||one.Known)continue;
                uint roll=2166136261u;
                foreach(char c in dockedStation.Name)roll=unchecked((roll^c)*16777619u);
                roll=unchecked((roll^(uint)one.Number)*16777619u);
                if((roll>>8)%RumourShare!=0)continue;
                if((galaxy.Stars[one.System].Position-origin).sqrMagnitude>FreeportRumourRange*FreeportRumourRange)continue;
                // Listed before anything else the contact knows.
                result.Add(new ContactLead{System=one.System,Key="FP:"+one.Number,Distance=-1f,Reveals=one,
                    Message="Word is there's a pirate hideout, "+PirateBaseName(one)+", out in "+galaxy.Stars[one.System].Name+"."});
            }
        }
    }
}
