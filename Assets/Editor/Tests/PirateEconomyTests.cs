using NUnit.Framework;

namespace UniCom.Prototype.Tests
{
    // Pirate base strength, Freeports and saving.
    public sealed class PirateEconomyTests
    {
        // A 15 by 15 grid of systems, all empty but the first, with a Haven in three corners.
        private static PirateEconomy Galaxy(int seed)
        {
            const int side = 15;
            var x = new double[side * side];
            var z = new double[side * side];
            var empty = new bool[side * side];
            for (int i = 0; i < side * side; i++)
            {
                x[i] = 1000 * (i % side);
                z[i] = 1000 * (i / side);
                empty[i] = i > 0;
            }
            return new PirateEconomy(seed, x, z, empty, new[] { side - 1, side * (side - 1), side * side - 1 });
        }

        [Test]
        public void HavensLastForeverAtNoLessThanTheMinimum()
        {
            var pirates = Galaxy(3);
            pirates.AdvanceTo(400 * 3600);

            int havens = 0;
            foreach (var one in pirates.Bases)
                if (one.Haven)
                {
                    havens++;
                    Assert.AreEqual(PirateEconomy.MinimumStrength, one.Strength);
                }
            Assert.AreEqual(3, havens);
        }

        [Test]
        public void FreeportsComeAndGoWithNeverMoreThanTwo()
        {
            var pirates = Galaxy(4);
            int most = 0;
            for (int cycle = 1; cycle <= 6 * 400; cycle++)
            {
                pirates.AdvanceTo(cycle * PirateEconomy.CycleSeconds);
                most = System.Math.Max(most, pirates.FreeportCount);
            }

            Assert.AreEqual(PirateEconomy.MaximumFreeports, most);
            Assert.IsNotEmpty(pirates.Lost);
            foreach (var gone in pirates.Lost)
                Assert.That((gone.Died - gone.Born) / 3600, Is.InRange(7.9, 16.2));
        }

        [Test]
        public void StrongerBasesHaveWiderZonesAndAWeakenedFreeportIsDestroyed()
        {
            var pirates = Galaxy(5);
            var freeport = pirates.SpawnFreeport();
            double before = pirates.ZoneRadius(freeport);
            pirates.Adjust(20);
            Assert.Greater(pirates.ZoneRadius(freeport), before);

            pirates.Adjust(-200);
            Assert.AreEqual(0, pirates.FreeportCount);
            Assert.AreEqual(3, pirates.Bases.Count);
        }

        [Test]
        public void ARestoredGalaxyCarriesOnTheSame()
        {
            var original = Galaxy(6);
            original.SpawnFreeport();
            original.AdvanceTo(30 * 3600);
            var restored = Galaxy(6);
            Assert.IsTrue(restored.Restore(original.Capture()));

            original.AdvanceTo(200 * 3600);
            restored.AdvanceTo(200 * 3600);
            Assert.AreEqual(original.Capture(), restored.Capture());
        }

        [Test]
        public void AZoneAlwaysHoldsItsOwnBase()
        {
            for (int seed = 0; seed < 50; seed++)
            {
                var pirates = Galaxy(seed);
                pirates.SpawnFreeport();
                foreach (var one in pirates.Bases)
                    Assert.IsTrue(pirates.InZone(one, one.System));
            }
        }

        [Test]
        public void WhatThePlayerKnowsIsSavedAndOlderSavesStillLoad()
        {
            var original = Galaxy(9);
            original.Bases[0].Known = true;
            var restored = Galaxy(9);
            Assert.IsTrue(restored.Restore(original.Capture()));
            Assert.IsTrue(restored.Bases[0].Known);
            Assert.IsFalse(restored.Bases[1].Known);

            // Version 1: one Haven, no "known" mark, nothing destroyed.
            Assert.IsTrue(restored.Restore("1 9 6 0 1 1 14 12.5 1 0 0 "));
            Assert.AreEqual(1, restored.Bases.Count);
            Assert.IsFalse(restored.Bases[0].Known);
        }

        [Test]
        public void DamagedOrForeignSavesAreRefused()
        {
            var pirates = Galaxy(7);
            string unchanged = pirates.Capture();

            Assert.IsFalse(pirates.Restore(""));
            Assert.IsFalse(pirates.Restore("1 7 nonsense"));
            Assert.IsFalse(pirates.Restore(Galaxy(8).Capture()));
            Assert.AreEqual(unchanged, pirates.Capture());
        }
    }
}
