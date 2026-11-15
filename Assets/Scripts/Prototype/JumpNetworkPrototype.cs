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
        private readonly HashSet<long> edgeKeys = new HashSet<long>();

        public JumpNetworkPrototype(List<GalaxyChunkPrototype.Body> stars, int seed, int density)
        {
            this.stars = stars;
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
            var active = new List<int> { 0 }; // Capital is the anchor of the commercial network.
            for (int i = 1; i < stars.Count; i++)
                if (rng.NextDouble() < Eligibility(stars[i].StarType)) active.Add(i);

            // Minimum spanning tree: all gate-enabled systems belong to one usable
            // network, without requiring every star to have a gate.
            var included = new bool[stars.Count];
            included[0] = true;
            for (int n = 1; n < active.Count; n++)
            {
                int bestA = -1, bestB = -1;
                float bestDist = float.PositiveInfinity;
                foreach (int a in active)
                {
                    if (!included[a]) continue;
                    foreach (int b in active)
                    {
                        if (included[b]) continue;
                        float d = (stars[a].Position - stars[b].Position).sqrMagnitude;
                        if (d < bestDist) { bestDist = d; bestA = a; bestB = b; }
                    }
                }
                if (bestB < 0) break;
                AddEdge(bestA, bestB);
                included[bestB] = true;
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
