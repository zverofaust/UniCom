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

        // Step 6b. Ordinary traffic is kept in tiers by distance from the player.
        //  - Drawn: inside sensor range.
        //  - Flown but not drawn: out to PhysicalRangeFactor times sensor range.
        //  - Tracked: a record moved in a straight line, in systems within TrackedRange of the
        //    player and in the systems one bridge away from the player's own.
        //  - Beyond that, not simulated.
        public const float PhysicalRangeFactor = 2f;
        // Once flown, a ship stays so until this much farther out, so ships at the edge do not
        // flicker between the two.
        public const float LeaveRangeFactor = 1.2f;
        public const float TrackedRange = 100000f;

        public static bool IsPhysical(bool wasPhysical, float distance, float sensorRange)
        {
            float range = sensorRange * PhysicalRangeFactor;
            return distance <= (wasPhysical ? range * LeaveRangeFactor : range);
        }

        // Whether a system is tracked: within range of the player (measured to its edge), or one
        // bridge from the system the player is in.
        public static bool IsWithinTracking(float distanceToStar, float systemRadius, bool bridgedToPlayer)
        {
            return bridgedToPlayer || distanceToStar <= TrackedRange + systemRadius;
        }

        // A ship held as data waits this long, whatever its class, and then drives. It does not
        // turn: it points where it is going at once.
        public const float WarpDelay = 5f;

        // The figures of one ship's straight-line flight.
        public struct FlightLimits
        {
            public float Cruise, Drive, Acceleration, Braking;
            // False when the ship has no drive power, nowhere to go, or too short a leg.
            public bool CanDrive;
            public float FinalApproach, DriveExitBraking, DriveAcceleration;
        }

        // What changes as it flies.
        public struct FlightStage
        {
            public float Speed, Waited;
            public bool Driving;
        }

        // One step of a ship held as data: wait, drive outside gravity wells, drop out for the
        // approach, cruise in. distance is what is left to the goal, wellClear how far ahead the
        // next gravity well starts. Returns how far it moves; arrived is set when it reaches the goal.
        public static float Fly(ref FlightStage stage, in FlightLimits limits, float distance, float wellClear,
            bool inWell, float dt, out bool arrived)
        {
            float cruise = Math.Max(1f, limits.Cruise), drive = Math.Max(cruise, limits.Drive);
            float stopping = Math.Max(0f, (drive * drive - cruise * cruise) / (2f * limits.DriveExitBraking)) + drive * dt;
            float exit = limits.FinalApproach + stopping, wellExit = stopping + 20f;
            bool eligible = limits.CanDrive && !inWell && distance > exit &&
                wellClear > wellExit + drive * 2f && drive > cruise;
            if (stage.Driving && (inWell || distance <= exit || wellClear <= wellExit))
                stage.Driving = false;
            if (!stage.Driving)
            {
                stage.Waited = eligible ? stage.Waited + dt : 0f;
                if (eligible)
                {
                    // It holds still while it waits.
                    stage.Speed = 0f;
                    if (stage.Waited >= WarpDelay - .001f)
                    {
                        stage.Driving = true;
                        stage.Waited = 0f;
                    }
                    else
                    {
                        arrived = false;
                        return 0f;
                    }
                }
            }
            float desired = Math.Min(cruise, (float)Math.Sqrt(2f * limits.Braking * distance));
            if (stage.Driving) stage.Speed = Toward(stage.Speed, drive, limits.DriveAcceleration * dt);
            else
                stage.Speed = Toward(stage.Speed, desired, (stage.Speed > cruise ? limits.DriveExitBraking :
                    desired < stage.Speed ? limits.Braking : limits.Acceleration) * dt);
            arrived = distance <= Math.Max(2f, stage.Speed * dt) &&
                (stage.Driving || stage.Speed < Math.Max(5f, limits.Braking * dt * 2f));
            return arrived ? distance : Math.Min(distance, stage.Speed * dt);
        }

        // Cargo sailings (step 6c). A sailing is a chain of flights with a bridge crossing between
        // each pair. Its scheduled time, less the crossings, is shared out by the flights' lengths.
        public const float BridgeCrossing = 2.5f;

        // When one flight starts, in seconds from departure, and how long it takes.
        public static void FlightTimes(IReadOnlyList<float> flights, double duration, int index,
            out double starts, out double seconds)
        {
            double total = 0, before = 0;
            for (int i = 0; i < flights.Count; i++)
            {
                total += flights[i];
                if (i < index) before += flights[i];
            }
            double flying = Math.Max(duration * .5, duration - (flights.Count - 1) * (double)BridgeCrossing);
            double crossing = flights.Count > 1 ? (duration - flying) / (flights.Count - 1) : 0;
            starts = total > 0 ? flying * before / total + index * crossing : 0;
            seconds = total > 0 ? flying * flights[index] / total : duration;
        }

        // Which flight a sailing is on, and how far along it. -1 while it is crossing a bridge.
        public static int FlightAt(IReadOnlyList<float> flights, double duration, double elapsed,
            out float fraction, out double seconds)
        {
            for (int i = 0; i < flights.Count; i++)
            {
                FlightTimes(flights, duration, i, out double starts, out seconds);
                if (elapsed < starts) break;
                if (elapsed > starts + seconds && i < flights.Count - 1) continue;
                fraction = seconds > 0 ? (float)Math.Max(0, Math.Min(1, (elapsed - starts) / seconds)) : 1f;
                return i;
            }
            fraction = 0f;
            seconds = 0;
            return -1;
        }

        private static float Toward(float value, float target, float step)
        {
            return Math.Abs(target - value) <= step ? target : value + Math.Sign(target - value) * step;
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
