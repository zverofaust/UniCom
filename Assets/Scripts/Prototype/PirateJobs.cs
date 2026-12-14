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
            bool hijackPosted=false;
            for(int i=0;i<count;i++)
            {
                string id=issuer.Body+":"+board.Rolled+":X"+i;
                int kind=rng.Next(3);
                // One hijack at most on a board.
                Mission offer=kind==0&&!hijackPosted?HijackOffer(issuer,id,rng):null;
                if(offer!=null)hijackPosted=true;
                else if(destinations.Count>0&&kind==1)offer=SmugglingOffer(issuer,destinations,id,rng);
                else offer=RequisitionOffer(issuer,id,rng);
                board.Offers.Add(offer);
            }            return board;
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

        // A Mule from a station near the base to one farther off. Null if there is no such pair.
        private Mission HijackOffer(MissionSite issuer,string id,System.Random rng)
        {
            if(worldTraffic==null)return null;
            var near=new List<Body>();
            var farther=new List<Body>();
            var bound=new List<Body>();
            foreach(Body body in galaxy.Bodies)
            {
                if(!PostsLawfulJobs(body))continue;
                float distance=Vector3.Distance(dockedStation.Position,body.Position);
                (distance<=PirateJobRules.OriginRange?near:farther).Add(body);
                if(distance<=PirateJobRules.HaulRange)bound.Add(body);
            }
            // Any near station will do, in random order; failing those, the closest first.
            for(int i=near.Count-1;i>0;i--)
            {
                int j=rng.Next(i+1);
                (near[i],near[j])=(near[j],near[i]);
            }
            farther.Sort((a,b)=>Vector3.Distance(dockedStation.Position,a.Position).CompareTo(Vector3.Distance(dockedStation.Position,b.Position)));
            near.AddRange(farther);
            Body from=null,to=null;
            foreach(Body start in near)
            {
                // The Mule must go by jump bridge, which is where it can be caught.
                var linked=bound.FindAll(end=>worldTraffic.BridgeLinked(start,end));
                if(linked.Count==0)continue;
                from=start;
                to=linked[rng.Next(linked.Count)];
                break;
            }
            if(from==null)return null;
            return new HijackMission(issuer,SiteFor(from),SiteFor(to))
            {
                Id=id,TimeLimit=worldTraffic.HaulerSeconds(from,to),Payout=PirateJobRules.HijackPay
            };
        }

        // Developer test: a Hijack at the top of this base's board.
        private void PostHijack()
        {
            JobBoard board=CurrentPirateBoard();
            Mission offer=board==null?null:HijackOffer(SiteFor(dockedStation),"dev:"+marketTime.ToString("F1"),new System.Random());
            if(offer==null){Log(ShipLog.Category.Systems,board==null?"Devtools: dock at a Haven or Freeport to post a Hijack.":"Devtools: no bridge-linked stations for a Hijack here.");return;}
            board.Offers.Insert(0,offer);
            Log(ShipLog.Category.Systems,"Devtools: Hijack posted on this base's Illicit Job Board.");
        }

        // Keeps each hunted Mule in the world and watches what happens to it.
        private void UpdateHijacks()
        {
            if(worldTraffic==null)return;
            foreach(Mission mission in new List<Mission>(missionLog.Missions))
            {
                if(!(mission is HijackMission hijack))continue;
                if(hijack.Status!=MissionStatus.Active||!hijack.Hunting){worldTraffic.ReleaseHauler(hijack.Id);continue;}
                Body from=SiteBody(hijack.From),to=SiteBody(hijack.To);
                if(from==null||to==null||!worldTraffic.BridgeLinked(from,to)){hijack.Fail(this,"The Mule's route no longer exists.");continue;}
                double elapsed=marketTime-(hijack.Deadline-hijack.TimeLimit);
                var state=worldTraffic.SyncHauler(hijack.Id,from,to,hijack.TimeLimit,elapsed);
                if(state==WorldTraffic.HaulerState.Destroyed)hijack.Fail(this,"The Mule was destroyed, and the Shipment with it.");
                else if(state==WorldTraffic.HaulerState.Arrived)hijack.Fail(this,hijack.ExpiryReason);
                else
                {
                    if(state==WorldTraffic.HaulerState.Held)
                        hijack.Delay(hijack.LastLook>0?System.Math.Max(0,marketTime-hijack.LastLook):0,marketTime);
                    hijack.LastLook=marketTime;
                    Vector3 position=worldTraffic.HaulerPosition(hijack.Id,from,to,hijack.TimeLimit,elapsed);
                    int system=worldTraffic.SystemAt(position);
                    if(system>=0)knownSystems.Add(system);
                    float away=ship==null?0f:Vector3.Distance(ship.position,position);
                    hijack.Sighting=(system>=0?"in the "+galaxy.Stars[system].Name+" system":"between systems")+
                        ", about "+(System.Math.Round(away/1000f)*1000).ToString("N0")+" SU from you";
                }
            }
        }

        private HijackMission HijackOf(WorldTraffic.Npc n)
        {
            if(n==null||n.Run==null||!n.Run.Hunted)return null;
            foreach(Mission mission in missionLog.Missions)
                if(mission.Id==n.Run.Job&&mission is HijackMission hijack&&hijack.Status==MissionStatus.Active&&hijack.Hunting)return hijack;
            return null;
        }

        // Transfer cargo on the Mule: the Shipment comes aboard. False for any other ship.
        private bool TakeHijackedShipment(WorldTraffic.Npc n)
        {
            HijackMission hijack=HijackOf(n);
            if(hijack==null)return false;
            if(PlayerCargoCapacity-PlayerCargoUsed<PirateJobRules.ShipmentVolume)
            {
                Log(ShipLog.Category.Communications,"The Shipment needs "+PirateJobRules.ShipmentVolume+" m³ of free cargo space.");
                return true;
            }
            hijack.TakeShipment(this);
            worldTraffic.ReleaseHauler(hijack.Id);
            return true;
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
