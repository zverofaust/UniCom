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
                    Assert.AreEqual(PirateEconomy.HavenMinimumStrength, one.Strength);
                    Assert.AreEqual(8, pirates.ZoneSystems(one).Count);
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
                // Without loot, a little under the 8 to 16 hours.
                Assert.That((gone.Died - gone.Born) / 3600, Is.InRange(7, 16.2));
        }

        [Test]
        public void FreeportsAppearOnlyWhereAllowedAndMostlyInTheRim()
        {
            // Twenty systems in a line: the first ten closed to Freeports, the last five the Rim.
            var x = new double[20];
            var z = new double[20];
            var empty = new bool[20];
            var rim = new bool[20];
            for (int i = 0; i < 20; i++)
            {
                x[i] = 1000 * i;
                empty[i] = i >= 10;
                rim[i] = i >= 15;
            }

            int outer = 0;
            for (int seed = 0; seed < 400; seed++)
            {
                var born = new PirateEconomy(seed, x, z, empty, new[] { 0 }, rim).SpawnFreeport();
                Assert.GreaterOrEqual(born.System, 10);
                if (rim[born.System])
                    outer++;
            }
            Assert.That(outer, Is.InRange(300, 380));
        }

        [Test]
        public void StrongerBasesHoldMoreSystemsAndAWeakenedFreeportIsDestroyed()
        {
            var pirates = Galaxy(5);
            var freeport = pirates.SpawnFreeport();
            pirates.Adjust(10 - freeport.Strength + 1);
            Assert.AreEqual(5, pirates.ZoneSystems(freeport).Count);
            pirates.Adjust(200);
            Assert.AreEqual(12, pirates.ZoneSystems(freeport).Count);
            foreach (int system in pirates.ZoneSystems(freeport))
                Assert.Less(pirates.ZoneField(freeport, 1000 * (system % 15), 1000 * (system / 15)), 0);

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
            original.Bases[1].Seen.Add(original.Bases[1].System);
            var restored = Galaxy(9);
            Assert.IsTrue(restored.Restore(original.Capture()));
            Assert.IsTrue(restored.Bases[0].Known);
            Assert.IsFalse(restored.Bases[1].Known);
            CollectionAssert.AreEquivalent(original.Bases[1].Seen, restored.Bases[1].Seen);

            // Version 1: one Haven, no "known" mark, nothing destroyed.
            Assert.IsTrue(restored.Restore("1 9 6 0 1 1 14 12.5 1 0 0 "));
            Assert.AreEqual(1, restored.Bases.Count);
            Assert.IsFalse(restored.Bases[0].Known);
        }

        [Test]
        public void LootGoesToTheZoneItWasTakenInAndAddsStrength()
        {
            var pirates = Galaxy(10);
            var haven = pirates.Bases[0];
            var other = pirates.Bases[1];
            Assert.Greater(pirates.Exposure(haven.System, haven.System), 1);

            pirates.TakeLoot(haven.System, haven.System, 1000);
            Assert.Greater(haven.Loot, 0);
            Assert.Less(haven.Loot, 1000);
            Assert.AreEqual(0, other.Loot);
            Assert.Greater(pirates.Gain(haven), 0);

            var restored = Galaxy(10);
            Assert.IsTrue(restored.Restore(pirates.Capture()));
            Assert.AreEqual(haven.Loot, restored.Bases[0].Loot);
            Assert.AreEqual(haven.Taken, restored.Bases[0].Taken);
        }

        [Test]
        public void SeizedCargoBecomesThatBasesLoot()
        {
            var pirates = Galaxy(12);
            pirates.Seize(pirates.Bases[0], 250);
            Assert.AreEqual(250, pirates.Bases[0].Loot);
            Assert.AreEqual(250, pirates.Bases[0].Taken);
            Assert.AreEqual(0, pirates.Bases[1].Loot);
        }

        [Test]
        public void DeliveriesAreSkimmedOnlyInsideAZone()
        {
            var pirates = Galaxy(13);
            var haven = pirates.Bases[0];
            Assert.AreEqual(PirateEconomy.ShrinkageShare, pirates.ShrinkageAt(haven.System));
            Assert.AreEqual(0, pirates.ShrinkageAt(7 * 15 + 7));

            pirates.Skim(haven.System, 40);
            pirates.Skim(7 * 15 + 7, 40);
            Assert.AreEqual(40, haven.Loot);
            Assert.AreEqual(40, haven.Taken);
        }

        [Test]
        public void PiratesCoverTheirZoneAndTripleHowOftenOutlawsCome()
        {
            var pirates = Galaxy(11);
            var haven = pirates.Bases[0];
            Assert.AreSame(haven, pirates.CoverOf(haven.System));
            Assert.AreSame(haven, pirates.CoverAt(1000 * (haven.System % 15), 1000 * (haven.System / 15)));
            Assert.IsNull(pirates.CoverOf(7 * 15 + 7));

            Assert.AreEqual(1d / 30, PirateEconomy.OutlawChance(1, false), 1e-9);
            Assert.AreEqual(1d / 60, PirateEconomy.OutlawChance(5, false), 1e-9);
            Assert.AreEqual(1d / 1440, PirateEconomy.OutlawChance(7, false), 1e-9);
            Assert.AreEqual(0, PirateEconomy.OutlawChance(9, true));
            for (int authority = 1; authority <= 8; authority++)
                Assert.AreEqual(3 * PirateEconomy.OutlawChance(authority, false), PirateEconomy.OutlawChance(authority, true), 1e-9);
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
