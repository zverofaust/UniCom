using System;
using System.Collections.Generic;

namespace UniCom.Prototype
{
    // Decides how much ordinary traffic each system should have and when the next journey starts.
    // It holds no ships and draws nothing: WorldTraffic builds and flies the ships it asks for.
    // There is no screen code or Unity type here, so it can be checked by automated tests.
    // See Design/TrafficDirector.md. Step 6a keeps today's behaviour exactly.
    public sealed class TrafficDirector
    {
        // One ordinary journey, as decided: a commercial or other hull, the pick within that list,
        // and which port of the system it starts from.
        public struct Journey
        {
            public bool Commercial;
            public int Pick;
            public int HomeOffset;
        }

        private readonly Random random;
        private readonly Dictionary<int, int> targets = new Dictionary<int, int>();
        private readonly Dictionary<int, float> timers = new Dictionary<int, float>();
        private readonly Dictionary<int, int> populations = new Dictionary<int, int>();

        // Commercial hulls remain the majority of civilian traffic.
        private const double CommercialShare = .75;

        public TrafficDirector(Random random)
        {
            this.random = random;
        }

        public int SystemCount => targets.Count;

        // How many journeys a system should have: a baseline per station, scaled by region, plus
        // extra where UniCom authority is strong. All of this is today's rule.
        public static int TargetFor(int stations, int gates, float regionMultiplier, int perStation,
            int authority, int securitySites)
        {
            int baseline = perStation <= 0 ? 0 : Math.Max(1, (int)Math.Round(perStation * regionMultiplier));
            int target = stations * baseline;
            if (stations == 0 && gates >= 2 && baseline > 0)
                target = Math.Max(1, (int)Math.Round(baseline * 0.5f));
            if (baseline > 0 && (stations > 0 || gates >= 2))
                target += (int)Math.Round(securitySites * authority * .35f);
            return target;
        }

        // Starts tracking a system. The first journey is due after 3 to 15 seconds.
        public void Track(int system, int target)
        {
            targets[system] = target;
            populations[system] = 0;
            timers[system] = 3f + (float)random.NextDouble() * 12f;
        }

        public bool IsTracked(int system) => targets.ContainsKey(system);
        public int Target(int system) => targets[system];
        public int Population(int system) => populations[system];

        // How many journeys a system lacks when it becomes active.
        public int Missing(int system)
        {
            return targets.TryGetValue(system, out int target) ? Math.Max(0, target - populations[system]) : 0;
        }

        public void Added(int system) => populations[system]++;
        public void Removed(int system) => populations[system]--;
        public void Moved(int from, int to)
        {
            populations[from]--;
            populations[to]++;
        }

        // Decides the next journey in a system. choiceCount gives the number of hulls that can be
        // picked for a commercial or other journey; it is asked once, after the commercial roll,
        // so the random numbers are drawn in the same order as before.
        public Journey Plan(int portCount, Func<bool, int> choiceCount)
        {
            var journey = new Journey { Commercial = random.NextDouble() < CommercialShare };
            journey.Pick = random.Next(choiceCount(journey.Commercial));
            journey.HomeOffset = random.Next(portCount);
            return journey;
        }

        // Active systems below their target start a journey when their timer runs out. start
        // returns whether a ship was really made.
        public void Replenish(float dt, Func<int, bool> isActive, Func<int, bool> start)
        {
            foreach (var entry in targets)
            {
                int system = entry.Key;
                if (!isActive(system) || populations[system] >= entry.Value) continue;
                timers[system] -= dt;
                if (timers[system] > 0f) continue;
                timers[system] = 5f + (float)random.NextDouble() * 15f;
                if (start(system)) populations[system]++;
            }
        }
    }
}
