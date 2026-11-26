using System;
using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    /// <summary>Seeded, undirected transit topology; no physical gates or travel behavior yet.</summary>
    public sealed class JumpNetworkPrototype
    {
        public struct Connection
        {
            public int From;
            public int To;
            public Connection(int from, int to) { From = from; To = to; }
        }

        public readonly List<Connection> Connections = new List<Connection>();
        public readonly int[] Degree;
        public int ConnectedSystems { get; private set; }
        public int IsolatedSystems => Degree.Length - ConnectedSystems;

        private readonly List<GalaxyChunkPrototype.Body> stars;
        private readonly System.Random rng;
        private readonly int density;
        private readonly GalaxyChunkPrototype galaxy;
        private readonly HashSet<long> edgeKeys = new HashSet<long>();

        public JumpNetworkPrototype(GalaxyChunkPrototype galaxy, int seed, int density)
        {
            this.galaxy=galaxy;
            this.stars = galaxy.Stars;
            this.density = Mathf.Clamp(density, 0, 100);
            rng = new System.Random(unchecked(seed ^ 0x4A554D50));
            Degree = new int[stars.Count];
            Generate();
        }

        private static long Key(int a, int b)
        {
            return ((long)Math.Min(a, b) << 32) | (uint)Math.Max(a, b);
        }

        private bool AddEdge(int a, int b)
        {
            if (a == b || !edgeKeys.Add(Key(a, b))) return false;
            Connections.Add(new Connection(a, b));
            Degree[a]++;
            Degree[b]++;
            return true;
        }

        private double Eligibility(GalaxyChunkPrototype.StellarType type)
        {
            // Density controls how many systems participate, not merely edge count.
            // Rare stellar remnants and protostars are less likely to have gates.
            double baseChance = 0.32 + density * 0.0064;
            switch (type)
            {
                case GalaxyChunkPrototype.StellarType.Neutron: return baseChance * 0.18;
                case GalaxyChunkPrototype.StellarType.Protostar: return baseChance * 0.20;
                case GalaxyChunkPrototype.StellarType.WhiteDwarf: return baseChance * 0.34;
                case GalaxyChunkPrototype.StellarType.RedGiant: return baseChance * 0.45;
                default: return baseChance;
            }
        }

        private void Generate()
        {
            if (stars.Count < 2) return;
            // Retain half the expected isolation at the selected density.
            double expected=0;
            var buckets=new List<int>[] {new List<int>(),new List<int>(),new List<int>()};
            var priority=new double[stars.Count];
            for(int i=1;i<stars.Count;i++)
            {
                expected+=1-Eligibility(stars[i].StarType);
                var region=galaxy.GetRegion(stars[i].Position);
                int ring=region==GalaxyChunkPrototype.GalacticRegion.Rim?0:
                    region==GalaxyChunkPrototype.GalacticRegion.Mids?1:2;
                buckets[ring].Add(i);
                bool dangerous=stars[i].StarType==GalaxyChunkPrototype.StellarType.Neutron ||
                    stars[i].StarType==GalaxyChunkPrototype.StellarType.Protostar;
                priority[i]=(dangerous?2.0:0.0)+rng.NextDouble();
            }
            int total=Mathf.Clamp(Mathf.RoundToInt((float)(expected*.5)),0,Mathf.Max(0,stars.Count-2));
            double[] weights={.70,.25,.05};
            int[] quotas=new int[3];
            // Largest deficit allocation rounds the target shares and redistributes
            // unavailable slots when a ring has too few systems.
            for(int n=0;n<total;n++)
            {
                int best=-1;
                for(int j=0;j<3;j++)
                    if(quotas[j]<buckets[j].Count &&
                        (best<0 || total*weights[j]-quotas[j]>total*weights[best]-quotas[best]))best=j;
                if(best<0)break;
                quotas[best]++;
            }
            var isolated=new HashSet<int>();
            for(int j=0;j<3;j++)
            {
                buckets[j].Sort((a,b)=>priority[b].CompareTo(priority[a]));
                for(int k=0;k<quotas[j];k++)isolated.Add(buckets[j][k]);
            }
            var active=new List<int>{0};
            for(int i=1;i<stars.Count;i++)if(!isolated.Contains(i))active.Add(i);
            Debug.Log("UniCom isolation targets | Rim "+quotas[0]+" | Mids "+quotas[1]+" | Core "+quotas[2]);

            // Minimum spanning tree: all gate-enabled systems belong to one usable
            // network, without requiring every star to have a gate.
            var included = new bool[stars.Count];
            var bestDistance = new float[stars.Count];
            var bestParent = new int[stars.Count];
            for (int i = 0; i < stars.Count; i++)
            {
                bestDistance[i] = float.PositiveInfinity;
                bestParent[i] = -1;
            }
            included[0] = true;
            foreach (int b in active)
            {
                if (b == 0) continue;
                bestDistance[b] = (stars[0].Position - stars[b].Position).sqrMagnitude;
                bestParent[b] = 0;
            }
            for (int n = 1; n < active.Count; n++)
            {
                int next = -1;
                float distance = float.PositiveInfinity;
                foreach (int b in active)
                    if (!included[b] && bestDistance[b] < distance)
                    {
                        next = b;
                        distance = bestDistance[b];
                    }
                if (next < 0) break;
                AddEdge(bestParent[next], next);
                included[next] = true;
                foreach (int b in active)
                {
                    if (included[b]) continue;
                    float d = (stars[next].Position - stars[b].Position).sqrMagnitude;
                    if (d < bestDistance[b])
                    {
                        bestDistance[b] = d;
                        bestParent[b] = next;
                    }
                }
            }

            // Local alternate routes create loops, shortcuts, and chokepoints.
            // Keep these sparse even at maximum density; never make a complete graph.
            double extraChance = 0.04 + density * 0.0036;
            for (int i = 0; i < active.Count; i++)
            {
                int a = active[i];
                int nearest = -1;
                float nearestDist = float.PositiveInfinity;
                for (int j = 0; j < active.Count; j++)
                {
                    int b = active[j];
                    if (a == b || edgeKeys.Contains(Key(a, b))) continue;
                    float d = (stars[a].Position - stars[b].Position).sqrMagnitude;
                    if (d < nearestDist) { nearestDist = d; nearest = b; }
                }
                if (nearest >= 0 && rng.NextDouble() < extraChance)
                    AddEdge(a, nearest);
            }
            for (int i = 0; i < Degree.Length; i++)
                if (Degree[i] > 0) ConnectedSystems++;
        }
    }
}
