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
