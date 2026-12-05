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
            // Eligible stellar remnants and red giants are less likely to have gates.
            double baseChance = 0.32 + density * 0.0064;
            switch (type)
            {
                case GalaxyChunkPrototype.StellarType.WhiteDwarf: return baseChance * 0.34;
                case GalaxyChunkPrototype.StellarType.RedGiant: return baseChance * 0.45;
                default: return baseChance;
            }
        }

        // A dead zone is a wall between neighbouring systems that are many jumps apart.
        // These values are provisional; see Design/Galaxy.md.
        private const int DeadZoneJumps = 5;
        private const float LongestCrossLink = 150000f;
        // Chance of linking across such a wall, from the centre outwards.
        private const float CoreCrossChance = .95f;
        private const float InnerMidsCrossChance = .6f;
        private const float OuterMidsCrossChance = .2f;
        private const float RimCrossChance = 0f;
        // How far into the Rim, as a share of its width, the chance is still falling.
        private const float RimFadeShare = .2f;

        private float CrossChance(float radius)
        {
            float core = galaxy.CoreOuterRadius, mids = galaxy.MidsOuterRadius;
            if (radius <= core) return CoreCrossChance;
            if (radius <= mids)
                return Mathf.Lerp(InnerMidsCrossChance, OuterMidsCrossChance,
                    Mathf.InverseLerp(core, mids, radius));
            float fadeEnd = Mathf.Lerp(mids, galaxy.SectorOuterRadius, RimFadeShare);
            return Mathf.Lerp(OuterMidsCrossChance, RimCrossChance,
                Mathf.InverseLerp(mids, fadeEnd, radius));
        }

        // Adds short links over walls, mostly near the centre. Runs after the other links,
        // so it only ever adds to them. Lower connection settings bridge fewer walls.
        private void BridgeDeadZones(List<int> active)
        {
            float strength = Mathf.Clamp01(density / 90f);
            var neighbours = new List<int>[stars.Count];
            for (int i = 0; i < stars.Count; i++) neighbours[i] = new List<int>();
            foreach (var link in Connections)
            {
                neighbours[link.From].Add(link.To);
                neighbours[link.To].Add(link.From);
            }

            var candidates = new List<Connection>();
            for (int i = 0; i < active.Count; i++)
                for (int j = i + 1; j < active.Count; j++)
                {
                    int a = active[i], b = active[j];
                    if (!edgeKeys.Contains(Key(a, b)) && AreLocalNeighbours(active, a, b))
                        candidates.Add(new Connection(a, b));
                }
            // Seeded shuffle, so no direction is favoured.
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                var swap = candidates[i];
                candidates[i] = candidates[j];
                candidates[j] = swap;
            }

            foreach (var link in candidates)
            {
                if (WithinJumps(neighbours, link.From, link.To, DeadZoneJumps)) continue;
                Vector3 middle = (stars[link.From].Position + stars[link.To].Position) * .5f;
                if (rng.NextDouble() >= CrossChance(middle.magnitude) * strength) continue;
                if (!AddEdge(link.From, link.To)) continue;
                neighbours[link.From].Add(link.To);
                neighbours[link.To].Add(link.From);
            }
        }

        // True when no other gated system lies in the circle spanning the pair. Links chosen
        // this way never cross the network's other short links.
        private bool AreLocalNeighbours(List<int> active, int a, int b)
        {
            Vector3 span = stars[a].Position - stars[b].Position;
            if (span.sqrMagnitude > LongestCrossLink * LongestCrossLink) return false;
            Vector3 middle = (stars[a].Position + stars[b].Position) * .5f;
            float reach = span.sqrMagnitude * .25f;
            foreach (int other in active)
                if (other != a && other != b && (stars[other].Position - middle).sqrMagnitude < reach)
                    return false;
            return true;
        }

        private static bool WithinJumps(List<int>[] neighbours, int from, int to, int jumps)
        {
            var seen = new HashSet<int> { from };
            var frontier = new List<int> { from };
            for (int jump = 0; jump < jumps; jump++)
            {
                var next = new List<int>();
                foreach (int system in frontier)
                    foreach (int other in neighbours[system])
                    {
                        if (other == to) return true;
                        if (seen.Add(other)) next.Add(other);
                    }
                frontier = next;
            }
            return false;
        }

        private void Generate()
        {
            if (stars.Count < 2) return;
            // Retain half the expected isolation at the selected density.
            double expected=0;
            var buckets=new List<int>[] {new List<int>(),new List<int>(),new List<int>()};
            var priority=new double[stars.Count];
            var isolated=new HashSet<int>();
            for(int i=1;i<stars.Count;i++)
            {
                if(GalaxyChunkPrototype.IsNaturallyIsolated(stars[i].StarType))
                {
                    isolated.Add(i);
                    continue;
                }
                expected+=1-Eligibility(stars[i].StarType);
                var region=galaxy.GetRegion(stars[i].Position);
                int ring=region==GalaxyChunkPrototype.GalacticRegion.Rim?0:
                    region==GalaxyChunkPrototype.GalacticRegion.Mids?1:2;
                buckets[ring].Add(i);
                priority[i]=rng.NextDouble();
            }
            int total=Mathf.Clamp(Mathf.RoundToInt((float)(expected*.5)),0,Mathf.Max(0,stars.Count-isolated.Count-2));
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
            BridgeDeadZones(active);
            for (int i = 0; i < Degree.Length; i++)
                if (Degree[i] > 0) ConnectedSystems++;
        }
    }
}
