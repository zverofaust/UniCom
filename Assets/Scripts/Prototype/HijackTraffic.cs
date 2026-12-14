using System.Collections.Generic;
using UnityEngine;
using Body=UniCom.Prototype.GalaxyChunkPrototype.Body;

namespace UniCom.Prototype
{
    // The Mule a Shipment Hijack is after. It flies a timetabled route like the economy's cargo
    // ships (CargoTraffic.cs): made when it is close enough to be simulated, and placed where
    // the clock says it should be. See Design/Piracy.md.
    public sealed partial class WorldTraffic
    {
        internal enum HaulerState { Enroute, Held, Arrived, Destroyed }

        private const string HaulerHull="transport_mule";
        private readonly Dictionary<string,Npc> haulers=new Dictionary<string,Npc>();
        private readonly Dictionary<string,List<CargoHop>> haulerRoutes=new Dictionary<string,List<CargoHop>>();

        // Whether a Mule can fly from one station to the other by jump bridge. A journey inside
        // one system does not count, as it would use no bridge.
        internal bool BridgeLinked(Body from,Body to)
        {
            if(from.SystemIndex==to.SystemIndex)return false;
            var reached=new HashSet<int>{from.SystemIndex};
            var waiting=new Queue<int>();
            waiting.Enqueue(from.SystemIndex);
            while(waiting.Count>0)
            {
                int system=waiting.Dequeue();
                foreach(var pair in bridgePairs)
                {
                    if(pair.Key.SystemIndex!=system||!reached.Add(pair.Value.SystemIndex))continue;
                    if(pair.Value.SystemIndex==to.SystemIndex)return true;
                    waiting.Enqueue(pair.Value.SystemIndex);
                }
            }
            return false;
        }

        // The flights from one station to another, all inside a system, with a jump between each.
        // Call only for stations that are BridgeLinked.
        private List<CargoHop> HaulerRoute(Body from,Body to)
        {
            var gates=new List<Body>(bridgePairs.Keys);
            var cost=new float[gates.Count];
            var via=new int[gates.Count];
            var done=new bool[gates.Count];
            for(int i=0;i<gates.Count;i++)
            {
                via[i]=-1;
                cost[i]=gates[i].SystemIndex==from.SystemIndex?Vector3.Distance(from.Position,gates[i].Position):float.PositiveInfinity;
            }
            while(true)
            {
                int current=-1;
                for(int i=0;i<gates.Count;i++)
                    if(!done[i]&&!float.IsInfinity(cost[i])&&(current<0||cost[i]<cost[current]))current=i;
                if(current<0)break;
                done[current]=true;
                Body exit=bridgePairs[gates[current]];
                for(int next=0;next<gates.Count;next++)
                {
                    if(done[next]||gates[next].SystemIndex!=exit.SystemIndex)continue;
                    float through=cost[current]+Vector3.Distance(exit.Position,gates[next].Position);
                    if(through<cost[next]){cost[next]=through;via[next]=current;}
                }
            }
            float best=float.PositiveInfinity;
            int last=-1;
            for(int i=0;i<gates.Count;i++)
            {
                Body exit=bridgePairs[gates[i]];
                if(exit.SystemIndex!=to.SystemIndex||float.IsInfinity(cost[i]))continue;
                float total=cost[i]+Vector3.Distance(exit.Position,to.Position);
                if(total<best){best=total;last=i;}
            }
            var path=new List<int>();
            for(int i=last;i>=0;i=via[i])path.Add(i);
            path.Reverse();
            var hops=new List<CargoHop>();
            Body at=from;
            foreach(int gate in path)
            {
                hops.Add(new CargoHop{From=at,To=gates[gate]});
                at=bridgePairs[gates[gate]];
            }
            hops.Add(new CargoHop{From=at,To=to});
            return hops;
        }

        // How long the Mule is given for the whole journey.
        internal double HaulerSeconds(Body from,Body to)
        {
            var hops=HaulerRoute(from,to);
            double distance=0;
            foreach(var hop in hops)distance+=Vector3.Distance(hop.From.Position,hop.To.Position);
            return PirateJobRules.HaulSeconds(distance,hops.Count);
        }

        private List<CargoHop> CachedHaulerRoute(string id,Body from,Body to)
        {
            if(!haulerRoutes.TryGetValue(id,out var hops))haulerRoutes[id]=hops=HaulerRoute(from,to);
            return hops;
        }

        // Keeps the Mule of one job in the world, and says what has become of it.
        internal HaulerState SyncHauler(string id,Body from,Body to,double duration,double elapsed)
        {
            if(haulers.TryGetValue(id,out var npc))
            {
                if(!npc.Retired)
                {
                    // Seen in space and behind its timetable: it has not arrived until it docks.
                    bool late=!npc.Data&&duration-elapsed<30;
                    return late||npc.HailRestrained||npc.ModuleTowed||Time.time<npc.ModuleStunnedUntil?HaulerState.Held:HaulerState.Enroute;
                }
                if(npc.Run.Arrived)return HaulerState.Arrived;
                if(!npc.Run.Dropped)return HaulerState.Destroyed;
                // Removed for being too far off: it is made again when it comes back in reach.
                haulers.Remove(id);
            }
            var made=CreateHauler(id,CachedHaulerRoute(id,from,to),duration,elapsed);
            if(made!=null)haulers[id]=made;
            return HaulerState.Enroute;
        }

        // Where the Mule is, or by the timetable should be.
        internal Vector3 HaulerPosition(string id,Body from,Body to,double duration,double elapsed)
        {
            if(haulers.TryGetValue(id,out var npc)&&!npc.Retired)return npc.Position;
            var hops=CachedHaulerRoute(id,from,to);
            Measure(hops);
            int current=TrafficDirector.FlightAt(cargoFlights,duration,elapsed,out float fraction,out _);
            if(current<0)
            {
                // Crossing a bridge: it is as good as in the system beyond.
                for(int i=1;i<hops.Count;i++)
                {
                    TrafficDirector.FlightTimes(cargoFlights,duration,i,out double starts,out _);
                    if(elapsed<starts)return hops[i].From.Position;
                }
                return to.Position;
            }
            return Vector3.Lerp(hops[current].From.Position,hops[current].To.Position,fraction);
        }

        private Npc CreateHauler(string id,List<CargoHop> route,double duration,double elapsed)
        {
            var sprite=transportHulls.Find(s=>ShipCatalogue.IdOf(s)==HaulerHull);
            if(sprite==null)return null;
            Measure(route);
            var hops=new List<CargoHop>(route);
            for(int i=0;i<hops.Count;i++)
            {
                var hop=hops[i];
                TrafficDirector.FlightTimes(cargoFlights,duration,i,out double starts,out double seconds);
                hop.Seconds=seconds;
                hop.Ends=cargoNow-elapsed+starts+seconds;
                hops[i]=hop;
            }
            int current=TrafficDirector.FlightAt(cargoFlights,duration,elapsed,out float fraction,out _);
            if(current<0)return null;

            var leg=hops[current];
            Vector3 roughly=Vector3.Lerp(leg.From.Position,leg.To.Position,fraction);
            if(!(leg.From.SystemIndex==leg.To.SystemIndex&&IsSystemTracked(leg.From.SystemIndex))&&
                DistanceToObserver(roughly)>TrafficDirector.TrackedRange)return null;

            var definition=ShipDefinition.Resolve(HaulerHull);
            var npc=new Npc
            {
                Definition=definition,Sprite=sprite,Role=Role.Hauler,Home=leg.From,
                Run=new CargoShip{RunId=-1,Job=id,Hunted=true,Hops=hops,Hop=current,Ends=cargoNow+duration-elapsed}
            };
            npc.Id=++nextId;
            SetCargoHop(npc,current);
            npc.Position=npc.PreviousPosition=Vector3.Lerp(npc.A,npc.B,fraction);
            npc.State=State.Transit;
            npc.InitializeProfile(ReactorProfile.HuntedHauler);

            Vector3 delta=npc.B-npc.A;
            if(delta.sqrMagnitude>.01f)npc.FlightHeading=delta.normalized;
            if(current==0&&elapsed<=JustLeft&&leg.From.Kind==GalaxyChunkPrototype.BodyKind.Station)
            {
                npc.Position=npc.PreviousPosition=npc.A;
                if(FlownFrom(npc.Position))BeginNpcUndock(npc,leg.From);
            }
            else if(fraction>.05f&&fraction<.95f)
            {
                npc.Velocity=npc.FlightHeading*Mathf.Max(definition.maxSpeed,definition.rdInSystemSpeed);
                npc.Relativistic=true;
            }
            AddJourneyShip(npc);
            return npc;
        }

        // The job no longer cares: the Mule carries on as any other ship.
        internal void ReleaseHauler(string id)
        {
            if(haulers.TryGetValue(id,out var npc))npc.Run.Hunted=false;
            haulers.Remove(id);
            haulerRoutes.Remove(id);
        }

        internal void ClearHaulers()
        {
            foreach(var npc in haulers.Values)npc.Retired=true;
            haulers.Clear();
            haulerRoutes.Clear();
        }
    }
}
