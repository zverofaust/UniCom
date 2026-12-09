using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace UniCom.Prototype.Tests
{
    // The traffic director's population targets, journey rolls and timers.
    public sealed class TrafficDirectorTests
    {
        [Test]
        public void ASystemsTargetIsABaselinePerStationPlusAuthorityTraffic()
        {
            // 4 per station in the Mids, 3 stations: 12. Authority 5 over 4 sites adds round(7.0) = 7.
            Assert.AreEqual(19, TrafficDirector.TargetFor(3, 1, 1f, 4, 5, 4));
            // Rim traffic is three quarters as busy: round(3.0) = 3 per station.
            Assert.AreEqual(9, TrafficDirector.TargetFor(3, 1, .75f, 4, 0, 4));
        }

        [Test]
        public void ASystemWithOnlyBridgesGetsHalfTheBaseline()
        {
            Assert.AreEqual(2, TrafficDirector.TargetFor(0, 2, 1f, 4, 0, 2));
            Assert.AreEqual(0, TrafficDirector.TargetFor(0, 1, 1f, 4, 0, 1));
        }

        [Test]
        public void NoTrafficIsPlannedWhenTheSettingIsZero()
        {
            Assert.AreEqual(0, TrafficDirector.TargetFor(5, 2, 1.25f, 0, 8, 6));
        }

        [Test]
        public void ATrackedSystemStartsEmptyAndAsksForItsTarget()
        {
            var director = new TrafficDirector(new Random(1));
            director.Track(7, 3);
            Assert.IsTrue(director.IsTracked(7));
            Assert.IsFalse(director.IsTracked(8));
            Assert.AreEqual(3, director.Missing(7));
            Assert.AreEqual(0, director.Missing(8));
            director.Added(7);
            director.Added(7);
            Assert.AreEqual(1, director.Missing(7));
            director.Removed(7);
            Assert.AreEqual(2, director.Missing(7));
        }

        [Test]
        public void AJourneyMovingToAnotherSystemChangesBothCounts()
        {
            var director = new TrafficDirector(new Random(1));
            director.Track(1, 4);
            director.Track(2, 4);
            director.Added(1);
            director.Moved(1, 2);
            Assert.AreEqual(0, director.Population(1));
            Assert.AreEqual(1, director.Population(2));
        }

        [Test]
        public void AJourneyIsRolledInTheSameOrderAsBefore()
        {
            // The old code drew: a commercial roll, a pick among the hulls, then a home port.
            var expected = new Random(99);
            bool commercial = expected.NextDouble() < .75;
            int pick = expected.Next(commercial ? 11 : 6);
            int home = expected.Next(5);

            var asked = new List<bool>();
            var director = new TrafficDirector(new Random(99));
            var journey = director.Plan(5, c => { asked.Add(c); return c ? 11 : 6; });
            Assert.AreEqual(commercial, journey.Commercial);
            Assert.AreEqual(pick, journey.Pick);
            Assert.AreEqual(home, journey.HomeOffset);
            Assert.AreEqual(1, asked.Count);
            Assert.AreEqual(commercial, asked[0]);
        }

        [Test]
        public void OnlyActiveSystemsBelowTheirTargetStartJourneysWhenTheTimerRunsOut()
        {
            var director = new TrafficDirector(new Random(5));
            director.Track(1, 1); // active, below target
            director.Track(2, 1); // not active
            director.Track(3, 0); // active, already at target
            var started = new List<int>();
            // The first journey is due within 15 seconds.
            for (int i = 0; i < 80; i++)
                director.Replenish(.2f, s => s != 2, s => { started.Add(s); return true; });
            Assert.AreEqual(new List<int> { 1 }, started);
            Assert.AreEqual(1, director.Population(1));
            Assert.AreEqual(0, director.Population(2));
        }

        [Test]
        public void AJourneyThatCouldNotBeMadeIsNotCountedAndTriesAgainLater()
        {
            var director = new TrafficDirector(new Random(5));
            director.Track(1, 2);
            int tries = 0;
            for (int i = 0; i < 600; i++)
                director.Replenish(.2f, s => true, s => { tries++; return false; });
            Assert.Greater(tries, 1);
            Assert.AreEqual(0, director.Population(1));
        }
    }
}
