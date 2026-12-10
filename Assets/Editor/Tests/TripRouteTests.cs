using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace UniCom.Prototype.Tests
{
    // The route behind the economy's trip estimate.
    public sealed class TripRouteTests
    {
        // Four stars in a line, bridged end to end, with one station at each.
        private static void Line(out List<Vector3> stars, out List<Vector2Int> bridges, out List<StationAllocation.Site> sites)
        {
            stars = new List<Vector3>();
            bridges = new List<Vector2Int>();
            sites = new List<StationAllocation.Site>();
            for (int i = 0; i < 4; i++)
            {
                var star = new Vector3(i * 200000f, 0f, 0f);
                stars.Add(star);
                sites.Add(new StationAllocation.Site { System = i, Position = star + new Vector3(0f, 0f, 3000f) });
                if (i > 0) bridges.Add(new Vector2Int(i - 1, i));
            }
        }

        [Test]
        public void ARouteCrossesEachBridgeAndTakesAsLongAsTheEstimate()
        {
            Line(out var stars, out var bridges, out var sites);
            var estimate = StationAllocation.TripEstimator(stars, bridges, sites);
            var legs = StationAllocation.TripRouter(stars, bridges, sites)(0, 3);
            int jumps = 0, at = 0;
            float total = 0f;
            foreach (var leg in legs)
            {
                Assert.AreEqual(at, leg.FromSystem);
                at = leg.ToSystem;
                total += leg.Seconds;
                if (leg.Jump) jumps++;
            }
            Assert.AreEqual(3, jumps);
            Assert.AreEqual(3, at);
            Assert.AreEqual(estimate(0, 3), total, .01f);
        }

        [Test]
        public void ARouteMayFlyDirectToABridgeFirst()
        {
            Line(out var stars, out _, out var sites);
            stars[1] = new Vector3(20000f, 0f, 0f);
            sites[1] = new StationAllocation.Site { System = 1, Position = stars[1] };
            var bridges = new List<Vector2Int> { new Vector2Int(1, 3) };
            var legs = StationAllocation.TripRouter(stars, bridges, sites)(0, 3);
            Assert.AreEqual(1, legs[0].ToSystem);
            Assert.IsFalse(legs[0].Jump);
            Assert.IsTrue(legs.Exists(l => l.Jump && l.FromSystem == 1 && l.ToSystem == 3));
            float total = 0f;
            foreach (var leg in legs) total += leg.Seconds;
            Assert.AreEqual(StationAllocation.TripEstimator(stars, bridges, sites)(0, 3), total, .01f);
        }

        [Test]
        public void ATripWithoutBridgesIsOneDirectFlight()
        {
            Line(out var stars, out _, out var sites);
            var legs = StationAllocation.TripRouter(stars, new List<Vector2Int>(), sites)(0, 2);
            Assert.AreEqual(1, legs.Count);
            Assert.IsFalse(legs[0].Jump);
            Assert.AreEqual(2, legs[0].ToSystem);
        }
    }
}
