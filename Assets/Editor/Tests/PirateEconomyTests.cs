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
        public void HavensAreNeverDestroyedAndKeepLaunchingIncursions()
        {
            var pirates = Galaxy(3);
            foreach (var one in pirates.Bases)
                Assert.That(one.Strength, Is.InRange(PirateEconomy.StartLow, PirateEconomy.StartHigh));
            int launched = 0;
            pirates.Launched = incursion => { if (incursion.Base.Haven) launched++; };
            pirates.AdvanceTo(480 * 3600);

            int havens = 0;
            foreach (var one in pirates.Bases)
                if (one.Haven)
                {
                    havens++;
                    Assert.That(one.Strength, Is.InRange(PirateEconomy.MinimumStrength, PirateEconomy.LaunchStrength + 1));
                }
            Assert.AreEqual(3, havens);
            // Without loot each takes 50 to 125 hours to climb back from nothing.
            Assert.That(launched, Is.InRange(9, 33));
        }

        [Test]
        public void AnIncursionEndsWithTheBasePayingAndAFreeportDestroyed()
        {
            var pirates = Galaxy(14);
            var haven = pirates.Bases[0];
            haven.Strength = 40;
            var first = pirates.Launch(haven);
            Assert.IsNotNull(first);
            Assert.IsTrue(pirates.InZone(haven, first.System));
            Assert.IsNull(pirates.Launch(haven, first.System));

            // UniCom's losses put off the end, but never past where it began.
            pirates.Reinforce(first, -5);
            pirates.Reinforce(first, 100);
            Assert.AreEqual(PirateEconomy.IncursionForce, first.Force);
            pirates.Reinforce(first, -PirateEconomy.IncursionForce);
            Assert.IsEmpty(pirates.Incursions);
            Assert.AreEqual(15, haven.Strength, 1e-9);

            var freeport = pirates.SpawnFreeport();
            freeport.Strength = 26;
            var last = pirates.Launch(freeport);
            var restored = Galaxy(14);
            Assert.IsTrue(restored.Restore(pirates.Capture()));
            Assert.AreEqual(pirates.Capture(), restored.Capture());
            Assert.AreEqual(last.System, restored.Incursions[0].System);

            pirates.Reinforce(last, -PirateEconomy.IncursionForce);
            Assert.AreEqual(0, pirates.FreeportCount);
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
                // Without loot: 6 to 12 hours to launch, then 2 to 4 of Incursion.
                Assert.That((gone.Died - gone.Born) / 3600, Is.InRange(7.8, 16.5));
        }

        [Test]
        public void HuntingWearsABaseDownAndDestroysOnlyAFreeport()
        {
            var pirates = Galaxy(9);
            var haven = pirates.Bases[0];
            haven.Strength = PirateEconomy.MinimumStrength + 1;
            Assert.IsFalse(pirates.Hunt(haven));
            Assert.AreEqual(PirateEconomy.MinimumStrength + .5, haven.Strength, 1e-9);
            Assert.IsFalse(pirates.Hunt(haven));
            Assert.IsFalse(pirates.Hunt(haven));
            Assert.AreEqual(PirateEconomy.MinimumStrength, haven.Strength, 1e-9);

            var freeport = pirates.SpawnFreeport();
            freeport.Strength = PirateEconomy.MinimumStrength + 1;
            Assert.IsFalse(pirates.Hunt(freeport));
            Assert.IsTrue(pirates.Hunt(freeport));
            Assert.IsFalse(pirates.Bases.Contains(freeport));
            Assert.IsFalse(pirates.Hunt(freeport));
        }

        [Test]
        public void ASavedFreeportSomewhereNoLongerAllowedIsDropped()
        {
            var x = new double[20];
            var z = new double[20];
            var empty = new bool[20];
            for (int i = 0; i < 20; i++)
            {
                x[i] = 1000 * i;
                empty[i] = i > 0;
            }
            var before = new PirateEconomy(7, x, z, empty, new[] { 0 });
            var born = before.SpawnFreeport();
            before.Launch(born);
            string saved = before.Capture();
            var narrowed = (bool[])empty.Clone();
            narrowed[born.System] = false;
            var after = new PirateEconomy(7, x, z, narrowed, new[] { 0 });
            Assert.IsTrue(after.Restore(saved));
            Assert.IsFalse(after.Bases.Exists(one => one.System == born.System));
            Assert.IsFalse(after.Incursions.Exists(one => one.Base.System == born.System));
        }

        [Test]
        public void FreeportsAppearOnlyWhereAllowedAndMostlyInTheRim()        {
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
            Assert.AreEqual(8, pirates.ZoneSystems(freeport).Count);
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
