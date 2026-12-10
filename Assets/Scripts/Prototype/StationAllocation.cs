using System.Collections.Generic;
using UnityEngine;
using Archetype = UniCom.Prototype.GalaxyChunkPrototype.StationArchetype;

namespace UniCom.Prototype
{
    // Chooses what each ordinary station is (#57): a seeded twentieth are Shipyards, a tenth are
    // Commercial Hubs spread to shorten the worst trips to one, and the rest are shared out in
    // fixed proportions, placed with their hosts in mind. Unity Stardock and outlaw stations are
    // not included. See Design/Galaxy.md.
    public static class StationAllocation
    {
        private const float ShipyardShare=.05f, HubShare=.10f;

        // Relative numbers of the other types, in StationArchetype order. Shipyards are reserved
        // separately, as are Commercial Hubs, which come after the last entry.
        private static readonly int[] Weights=
        {
            24, // Mining
            18, // Volatile Extraction
            12, // Manufacturing
            5,  // High-Tech Manufacturing
            16, // Fuel Refinery
            18, // Agriculture
            0,  // Shipyard
            7   // Research Outpost
        };

        // Travel estimate, following the figures the autopilot's ETA uses. Systems are taken
        // at the standard radius because their boundaries are finalised later.
        private const float DriveSpeed=350f, DriveSeconds=8f;
        private const float TypicalSystemRadius=23000f, BridgeSeconds=2.5f;
        // The flight to a system's next bridge before each jump.
        private const float BridgeLegSeconds=1.2f*TypicalSystemRadius/DriveSpeed+DriveSeconds;

        public struct Site
        {
            public int System;
            public Vector3 Position;
            public char PlanetClass;
            public bool GasGiantMoon;
            // Independent seeded numbers for the Shipyard draw and the type roll.
            public uint ShipyardKey, TypeKey;
        }

        // The same trip estimate for the living economy's carriers, between two sites by position
        // in the list given. See EconomyPanel.cs.
        public static System.Func<int,int,float> TripEstimator(IReadOnlyList<Vector3> stars,IReadOnlyList<Vector2Int> bridges,IReadOnlyList<Site> sites)
        {
            return new Travel(stars,bridges,sites).Seconds;
        }

        // One part of a trip: a flight, within a system or direct between two, or a bridge jump.
        public struct TripLeg
        {
            public bool Jump;
            public int FromSystem, ToSystem;
            public float Seconds;
        }

        // How the estimated trip is made: the legs the estimate above chose, adding up to the same
        // time. For cargo ships shown in space (economy stage 6).
        public static System.Func<int,int,List<TripLeg>> TripRouter(IReadOnlyList<Vector3> stars,IReadOnlyList<Vector2Int> bridges,IReadOnlyList<Site> sites)
        {
            return new Travel(stars,bridges,sites).Route;
        }

        public sealed class Result
        {
            public Archetype[] Types;
            // Estimated trip from each site to its nearest Commercial Hub.
            public float[] HubSeconds;
            public float TypicalHubSeconds, WorstHubSeconds;
        }

        public static Result Allocate(IReadOnlyList<Vector3> stars,IReadOnlyList<Vector2Int> bridges,IReadOnlyList<Site> sites)
        {
            int count=sites.Count;
            var result=new Result{Types=new Archetype[count],HubSeconds=new float[count]};
            if(count==0)return result;
            var assigned=new bool[count];

            var draw=new int[count];
            for(int i=0;i<count;i++)draw[i]=i;
            System.Array.Sort(draw,(a,b)=>sites[a].ShipyardKey!=sites[b].ShipyardKey
                ?sites[a].ShipyardKey.CompareTo(sites[b].ShipyardKey):a.CompareTo(b));
            int shipyards=Share(count,ShipyardShare);
            for(int i=0;i<shipyards;i++){result.Types[draw[i]]=Archetype.Shipyard;assigned[draw[i]]=true;}

            var travel=new Travel(stars,bridges,sites);
            foreach(int hub in PlaceHubs(travel,stars,sites,assigned,Mathf.Min(Share(count,HubShare),count-shipyards),result.HubSeconds))
            {
                result.Types[hub]=Archetype.CommercialHub;assigned[hub]=true;
            }

            AssignOtherTypes(sites,assigned,result.Types);

            var sorted=(float[])result.HubSeconds.Clone();
            System.Array.Sort(sorted);
            result.TypicalHubSeconds=sorted[count/2];
            result.WorstHubSeconds=sorted[count-1];
            return result;
        }

        private static int Share(int count,float share)=>Mathf.Clamp(Mathf.RoundToInt(count*share),1,count);

        // The weights fix how many of each type there are; the host only affects which sites
        // get them. Otherwise common host classes would pull the whole mix away from the weights.
        private static void AssignOtherTypes(IReadOnlyList<Site> sites,bool[] assigned,Archetype[] types)
        {
            var free=new List<int>();
            for(int i=0;i<sites.Count;i++)if(!assigned[i])free.Add(i);
            int[] wanted=Quotas(free.Count,Weights);

            // Mining is the only type barred from some hosts, so it is placed first.
            const int mining=(int)Archetype.MiningStation;
            var open=new List<int>();
            foreach(int i in free)if(Preference(sites[i],Archetype.MiningStation)>0)open.Add(i);
            if(wanted[mining]>open.Count)
            {
                var others=(int[])Weights.Clone();
                others[mining]=0;
                wanted=Quotas(free.Count-open.Count,others);
                wanted[mining]=open.Count;
            }
            open.Sort((a,b)=>Compare(Draw(sites[a],mining),a,Draw(sites[b],mining),b));
            for(int i=0;i<wanted[mining];i++){types[open[i]]=Archetype.MiningStation;assigned[open[i]]=true;}

            // Every other pairing of site and type is drawn at once, so no type gets first pick.
            var pairs=new List<(double draw,int order,int site,int type)>();
            foreach(int site in free)
            {
                if(assigned[site])continue;
                for(int type=0;type<Weights.Length;type++)
                    if(type!=mining&&wanted[type]>0)pairs.Add((Draw(sites[site],type),pairs.Count,site,type));
            }
            pairs.Sort((a,b)=>Compare(a.draw,a.order,b.draw,b.order));
            foreach(var pair in pairs)
            {
                if(assigned[pair.site]||wanted[pair.type]==0)continue;
                types[pair.site]=(Archetype)pair.type;
                assigned[pair.site]=true;
                wanted[pair.type]--;
            }
        }

        // Splits a count in proportion to the weights, giving leftovers to the largest remainders.
        private static int[] Quotas(int count,int[] weights)
        {
            int total=0;
            foreach(int weight in weights)total+=weight;
            var quotas=new int[weights.Length];
            var remainders=new int[weights.Length];
            int left=count;
            for(int i=0;i<weights.Length;i++)
            {
                quotas[i]=count*weights[i]/total;
                remainders[i]=count*weights[i]%total;
                left-=quotas[i];
            }
            for(;left>0;left--)
            {
                int largest=0;
                for(int i=1;i<weights.Length;i++)if(remainders[i]>remainders[largest])largest=i;
                quotas[largest]++;
                remainders[largest]=-1;
            }
            return quotas;
        }

        // How strongly a host suits a type. Zero means never.
        private static float Preference(Site site,Archetype type)
        {
            char host=site.PlanetClass;
            switch(type)
            {
                // Mining is never placed on ice or ocean worlds; the rest are preferences only.
                case Archetype.MiningStation:return host=='L'||host=='O'?0f:host=='M'?.5f:1f;
                case Archetype.VolatileExtractionPlant:return site.GasGiantMoon||host=='O'?1.5f:1f;
                case Archetype.FuelRefinery:return site.GasGiantMoon?1.5f:host=='O'||host=='L'?1.25f:1f;
                case Archetype.AgriculturalStation:return host=='M'||host=='O'?2f:1f;
                default:return 1f;
            }
        }

        // A seeded number for one site and type. The lowest draws are placed first, and a
        // preferred pairing tends to draw lower.
        private static double Draw(Site site,int type)
        {
            unchecked
            {
                uint x=site.TypeKey^(uint)(type+1)*0x9E3779B9u;
                x=(x^(x>>16))*0x85EBCA6Bu;
                x=(x^(x>>13))*0xC2B2AE35u;
                x^=x>>16;
                return -System.Math.Log((x+1.0)/4294967296.0)/Preference(site,(Archetype)type);
            }
        }

        private static int Compare(double a,int aOrder,double b,int bOrder)=>a!=b?a.CompareTo(b):aOrder.CompareTo(bOrder);

        // Starts at the site nearest the centre, adds each further Hub where the trip is longest,
        // then moves each within the stations it serves while that shortens their longest trip.
        private static List<int> PlaceHubs(Travel travel,IReadOnlyList<Vector3> stars,IReadOnlyList<Site> sites,
            bool[] taken,int wanted,float[] nearest)
        {
            var hubs=new List<int>();
            int count=sites.Count;
            for(int i=0;i<count;i++)nearest[i]=float.PositiveInfinity;
            var isHub=new bool[count];
            int first=-1;
            for(int i=0;i<count;i++)
                if(!taken[i]&&(first<0||(sites[i].Position-stars[0]).sqrMagnitude<(sites[first].Position-stars[0]).sqrMagnitude))first=i;
            for(int next=first;next>=0&&hubs.Count<wanted;)
            {
                hubs.Add(next);isHub[next]=true;
                for(int i=0;i<count;i++)nearest[i]=Mathf.Min(nearest[i],travel.Seconds(next,i));
                int worst=-1;
                for(int i=0;i<count;i++)if(!isHub[i]&&(worst<0||nearest[i]>nearest[worst]))worst=i;
                if(worst<0)break;
                // A Shipyard cannot also be a Hub, so the closest free site stands in for it.
                next=-1;
                for(int i=0;i<count;i++)
                    if(!taken[i]&&!isHub[i]&&(next<0||travel.Seconds(i,worst)<travel.Seconds(next,worst)))next=i;
            }

            var owner=new int[count];
            for(int pass=0;pass<8;pass++)
            {
                for(int i=0;i<count;i++)
                {
                    owner[i]=0;
                    for(int h=1;h<hubs.Count;h++)
                        if(travel.Seconds(hubs[h],i)<travel.Seconds(hubs[owner[i]],i))owner[i]=h;
                }
                var served=new List<int>[hubs.Count];
                for(int h=0;h<hubs.Count;h++)served[h]=new List<int>();
                for(int i=0;i<count;i++)served[owner[i]].Add(i);
                bool moved=false;
                for(int h=0;h<hubs.Count;h++)
                {
                    int best=hubs[h];
                    Reach(travel,best,served[h],out float bestLongest,out float bestTotal);
                    foreach(int candidate in served[h])
                    {
                        if(taken[candidate]||isHub[candidate])continue;
                        Reach(travel,candidate,served[h],out float longest,out float total);
                        if(longest<bestLongest-.01f||longest<=bestLongest+.01f&&total<bestTotal-.01f)
                        {
                            best=candidate;bestLongest=longest;bestTotal=total;
                        }
                    }
                    if(best==hubs[h])continue;
                    isHub[hubs[h]]=false;isHub[best]=true;hubs[h]=best;moved=true;
                }
                if(!moved)break;
            }
            for(int i=0;i<count;i++)
            {
                nearest[i]=float.PositiveInfinity;
                foreach(int hub in hubs)nearest[i]=Mathf.Min(nearest[i],travel.Seconds(hub,i));
            }
            return hubs;
        }

        private static void Reach(Travel travel,int hub,List<int> served,out float longest,out float total)
        {
            longest=0;total=0;
            foreach(int site in served)
            {
                float seconds=travel.Seconds(hub,site);
                longest=Mathf.Max(longest,seconds);total+=seconds;
            }
        }

        // Estimated seconds between sites: straight R-Drive flight, or Jump Bridges where quicker.
        private sealed class Travel
        {
            private readonly IReadOnlyList<Vector3> stars;
            private readonly IReadOnlyList<Site> sites;
            private readonly List<int>[] links;
            private readonly Dictionary<int,float[]> fromSystem=new Dictionary<int,float[]>();

            public Travel(IReadOnlyList<Vector3> stars,IReadOnlyList<Vector2Int> bridges,IReadOnlyList<Site> sites)
            {
                this.stars=stars;this.sites=sites;
                links=new List<int>[stars.Count];
                for(int i=0;i<links.Length;i++)links[i]=new List<int>();
                foreach(Vector2Int bridge in bridges){links[bridge.x].Add(bridge.y);links[bridge.y].Add(bridge.x);}
            }

            public float Seconds(int from,int to)
            {
                if(from==to)return 0;
                int a=sites[from].System,b=sites[to].System;
                if(a==b)return Vector3.Distance(sites[from].Position,sites[to].Position)/DriveSpeed+DriveSeconds;
                if(!fromSystem.TryGetValue(a,out float[] times))fromSystem[a]=times=Times(a);
                return times[b];
            }

            private readonly Dictionary<int,int[]> cameFrom=new Dictionary<int,int[]>();

            public List<TripLeg> Route(int from,int to)
            {
                var legs=new List<TripLeg>();
                if(from==to)return legs;
                int a=sites[from].System,b=sites[to].System;
                float total=Seconds(from,to);
                // The systems passed through by bridge, from the destination back to the origin.
                var path=new List<int>();
                // Where the bridges are joined: the origin, or a star flown to directly first.
                int start=b;
                if(a!=b)
                    for(;cameFrom[a][start]>=0;start=cameFrom[a][start])path.Add(start);
                if(path.Count==0)
                {
                    legs.Add(new TripLeg{FromSystem=a,ToSystem=b,Seconds=total});
                    return legs;
                }
                path.Reverse();
                // The estimate counts a flight to each bridge; the flight from the last bridge to
                // the station shares that time, so the total stays the same.
                float direct=start==a?0f:Vector3.Distance(stars[a],stars[start])/DriveSpeed+DriveSeconds;
                float flight=(total-direct-path.Count*BridgeSeconds)/(path.Count+1);
                if(start!=a)legs.Add(new TripLeg{FromSystem=a,ToSystem=start,Seconds=direct});
                int at=start;
                foreach(int next in path)
                {
                    legs.Add(new TripLeg{FromSystem=at,ToSystem=at,Seconds=flight});
                    legs.Add(new TripLeg{Jump=true,FromSystem=at,ToSystem=next,Seconds=BridgeSeconds});
                    at=next;
                }
                legs.Add(new TripLeg{FromSystem=at,ToSystem=at,Seconds=flight});
                return legs;
            }

            private float[] Times(int origin)
            {
                var previous=new int[stars.Count];
                for(int i=0;i<previous.Length;i++)previous[i]=-1;
                cameFrom[origin]=previous;
                var times=new float[stars.Count];
                for(int i=0;i<times.Length;i++)
                {
                    times[i]=Vector3.Distance(stars[origin],stars[i])/DriveSpeed+DriveSeconds;
                }
                times[origin]=0;
                var waiting=new Queue<int>();
                var queued=new bool[stars.Count];
                waiting.Enqueue(origin);queued[origin]=true;
                for(int i=0;i<times.Length;i++)if(i!=origin){waiting.Enqueue(i);queued[i]=true;}
                while(waiting.Count>0)
                {
                    int here=waiting.Dequeue();queued[here]=false;
                    float onward=times[here]+BridgeLegSeconds+BridgeSeconds;
                    foreach(int next in links[here])
                    {
                        if(onward>=times[next])continue;
                        times[next]=onward;
                        previous[next]=here;
                        if(!queued[next]){waiting.Enqueue(next);queued[next]=true;}
                    }
                }
                return times;
            }
        }
    }
}
