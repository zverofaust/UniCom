using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    // Where ordinary traffic exists, by distance from the player (economy stage 6, step 6b).
    // A ship held as data is not in the ships list, so nothing in the world finds it: it is not
    // drawn, not on the sensor display, not steered, scanned or attacked. It flies in straight
    // lines without turning, waits a flat few seconds before driving, and still goes through
    // jump bridges. The rules are in TrafficDirector.cs; see
    // Design/TrafficDirector.md.
    public sealed partial class WorldTraffic
    {
        private readonly List<Npc> dataShips = new List<Npc>();
        // Systems whose ordinary traffic exists at all, with the same grace period as active ones.
        private readonly Dictionary<int, float> trackedUntil = new Dictionary<int, float>();
        private readonly List<int> expiredTracking = new List<int>();
        private Dictionary<int, List<int>> bridgedSystems;

        // Developer readout.
        public int DrawnShipCount => nearby.Count;
        public int PhysicalShipCount => ships.Count;
        public int DataShipCount => dataShips.Count;
        public int TrackedSystemCount => trackedUntil.Count;

        // Every ship there is, flown or held as data, for system-wide readouts.
        public IEnumerable<Npc> AllTraffic
        {
            get
            {
                foreach (var npc in ships) yield return npc;
                foreach (var npc in dataShips) yield return npc;
            }
        }

        // A civilian journey, as opposed to a patrol, fleet, test or event ship.
        internal static bool IsOrdinary(Npc npc)
        {
            return npc.Duty == Assignment.Commercial && !npc.TestEnemy && !npc.EventParticipant &&
                (npc.Authority == Organization.None || npc.GovernmentHauler);
        }

        // Ordinary ships exist in tracked systems; everything else only in active ones.
        private bool IsSimulated(Npc npc)
        {
            int system = npc.Home.SystemIndex;
            // A cargo ship may be between stars, so it also counts by how close it is.
            if (npc.Run != null && DistanceToObserver(npc.Position) <= TrafficDirector.TrackedRange) return true;
            return IsSystemActive(system) || IsOrdinary(npc) && trackedUntil.ContainsKey(system);
        }

        // Removed for being too far off to matter.
        private void DropUnseen(Npc npc)
        {
            npc.Retired = true;
            if (npc.Run != null) npc.Run.Dropped = true;
        }

        private bool IsSystemTracked(int system) => trackedUntil.ContainsKey(system);

        private void TrackSystem(int system)
        {
            if (!director.IsTracked(system)) return;
            bool newlyTracked = !trackedUntil.ContainsKey(system);
            trackedUntil[system] = simulationTime + SystemGraceSeconds;
            if (!newlyTracked) return;
            int missing = director.Missing(system);
            for (int i = 0; i < missing; i++)
                if (SpawnJourney(system, true)) director.Added(system);
        }

        private void UpdateTracking(Vector3 observer)
        {
            for (int i = 0; i < galaxy.Stars.Count; i++)
                if (TrafficDirector.IsWithinTracking(Vector3.Distance(galaxy.Stars[i].Position, observer), galaxy.SystemRadius(i), false))
                    TrackSystem(i);
            int here = SystemAt(observer);
            if (here < 0) return;
            if (bridgedSystems == null)
            {
                bridgedSystems = new Dictionary<int, List<int>>();
                foreach (var pair in bridgePairs)
                {
                    if (!bridgedSystems.TryGetValue(pair.Key.SystemIndex, out var list))
                        bridgedSystems.Add(pair.Key.SystemIndex, list = new List<int>());
                    list.Add(pair.Value.SystemIndex);
                }
            }
            TrackSystem(here);
            if (bridgedSystems.TryGetValue(here, out var neighbours))
                foreach (int neighbour in neighbours)
                    TrackSystem(neighbour);
        }

        private void ExpireTracking()
        {
            expiredTracking.Clear();
            foreach (var entry in trackedUntil)
                if (entry.Value <= simulationTime) expiredTracking.Add(entry.Key);
            foreach (int system in expiredTracking) trackedUntil.Remove(system);
        }

        // Ships can be data unless something has their attention: combat, a hail, an incident, a
        // tow or a stun. A timer that only keeps a ship from being removed does not matter here.
        private bool CanBeData(Npc npc)
        {
            return IsOrdinary(npc) && !npc.Retired && npc.Intent == CombatIntent.Routine && !npc.HailRestrained &&
                npc.Incident == null && npc.CombatOpponent == null && npc.InspectionOpponent == null &&
                !npc.ModuleTowed && Time.time >= npc.ModuleStunnedUntil;
        }

        private float DistanceToObserver(Vector3 position) => (position - trafficObserver).magnitude;

        // Whether a journey starting here is close enough to be flown, with a path round obstacles.
        private bool FlownFrom(Vector3 position) =>
            TrafficDirector.IsPhysical(false, DistanceToObserver(position), PlayerSensorRange);

        // A new journey is data unless it starts close enough to be flown.
        private void AddJourneyShip(Npc npc)
        {
            if (CanBeData(npc) && !FlownFrom(npc.Position))
            {
                npc.Data = true;
                npc.Path = null;
                npc.Undocking = false;
                Vector3 goal = npc.Returning ? npc.A : npc.B;
                if ((goal - npc.Position).sqrMagnitude > .01f) npc.FlightHeading = (goal - npc.Position).normalized;
                dataShips.Add(npc);
                return;
            }
            ships.Add(npc);
        }

        private void UpdateDataShips(float dt, Vector3 observer)
        {
            // Data ships: move, retire, or become flown ships.
            for (int i = dataShips.Count - 1; i >= 0; i--)
            {
                var npc = dataShips[i];
                AdvanceData(npc, dt);
                if (!npc.Retired && npc.State != State.Jumping && FlownFrom(npc.Position))
                {
                    if (MakePhysical(npc))
                    {
                        dataShips.RemoveAt(i);
                        continue;
                    }
                    // No way onward from here: drop it while it is still well out of sight.
                    DropUnseen(npc);
                }
                if (!npc.Retired) continue;
                if (npc.Authority == Organization.None && npc.Run == null) director.Removed(npc.Home.SystemIndex);
                dataShips.RemoveAt(i);
            }
            // Flown ordinary ships that are well out of range become data.
            for (int i = ships.Count - 1; i >= 0; i--)
            {
                var npc = ships[i];
                if (!CanBeData(npc) || TrafficDirector.IsPhysical(true, DistanceToObserver(npc.Position), PlayerSensorRange)) continue;
                ships.RemoveAt(i);
                MakeData(npc);
            }
        }

        // Speed and drive carry across, so a ship in drive stays in drive.
        private void MakeData(Npc npc)
        {
            if (npc.Visual != null) UnityEngine.Object.Destroy(npc.Visual.gameObject);
            npc.Visual = null;
            npc.WarpEffects = null;
            nearby.Remove(npc);
            npc.Data = true;
            npc.Path = null;
            // A ship turning or leaving a station carries straight on from where it is.
            npc.Undocking = false;
            dataShips.Add(npc);
        }

        // The ship becomes a flown one where it is, with the speed and drive stage it had. It
        // plans a path round obstacles from here. Returns false if there is none.
        private bool MakePhysical(Npc npc)
        {
            if (npc.State == State.Transit)
            {
                // A straight line may have taken it through a planet while it was data.
                float padding = Mathf.Max(5f, npc.Definition.visualLength * .5f);
                foreach (var body in galaxy.Bodies)
                {
                    if (body.SystemIndex != npc.Home.SystemIndex || !GalaxyChunkPrototype.IsFlightObstacle(body.Kind)) continue;
                    float radius = GalaxyChunkPrototype.CollisionRadius(body) + padding + 1f;
                    Vector3 away = npc.Position - body.Position;
                    if (away.sqrMagnitude >= radius * radius) continue;
                    npc.Position = body.Position + (away.sqrMagnitude > .01f ? away.normalized : Vector3.forward) * radius;
                }
                Vector3 goal = npc.Returning ? npc.A : npc.B;
                var path = FindNpcPath(npc.Position, goal, npc);
                if (path == null) return false;
                SetNpcPath(npc, path, npc.Position, goal);
            }
            npc.Data = false;
            npc.PreviousPosition = npc.Position;
            npc.MapHeading = npc.FlightHeading;
            npc.AngularVelocity = 0f;
            ships.Add(npc);
            return true;
        }

        // The data form of Advance: the same stops, waits, arrivals and jumps, flown in straight lines.
        private void AdvanceData(Npc npc, float dt)
        {
            npc.PreviousPosition = npc.Position;
            // Data ships have no drive cooldown of their own.
            npc.Cooldown = 0f;
            if (!IsSimulated(npc) && !IsPersistent(npc) && npc.State != State.Jumping)
            {
                DropUnseen(npc);
                return;
            }
            if (npc.State == State.Jumping)
            {
                npc.Wait -= dt;
                if (npc.Wait <= 0f) CompleteNpcJump(npc);
                return;
            }
            if (npc.State != State.Transit)
            {
                npc.Wait -= dt;
                if (npc.Wait > 0f) return;
                if (FinishedSailing(npc)) return;
                // As in Advance: a ship that has been out and back is finished with.
                if (npc.Returning && !IsPersistent(npc)) { npc.Retired = true; return; }
                var station = npc.State == State.Docked ? (npc.Returning ? npc.Home : npc.Destination) : null;
                npc.Returning = !npc.Returning;
                if (station != null) LoadContractCargo(npc, station, npc.Returning ? npc.Home : npc.Destination);
                npc.State = State.Transit;
                return;
            }
            Vector3 goal = npc.Returning ? npc.A : npc.B;
            Vector3 delta = goal - npc.Position;
            float distance = delta.magnitude;
            Vector3 direction = distance > .01f ? delta / distance : npc.FlightHeading;
            var d = npc.Definition;
            npc.FlightHeading = direction;

            // Gravity wells are cached as distances along the line from A.
            float along = Vector3.Distance(npc.A, npc.Position), clear = distance;
            bool inWell = false;
            foreach (var well in npc.GravityIntervals)
            {
                if (along >= well.x && along <= well.y) inWell = true;
                else if (!npc.Returning && well.x > along) clear = Mathf.Min(clear, well.x - along);
                else if (npc.Returning && well.y < along) clear = Mathf.Min(clear, along - well.y);
            }
            float mass = Mathf.Max(.1f, d.CurrentMass);
            float cruise = Mathf.Max(1f, d.maxSpeed * npc.PropulsionFactor);
            var limits = new TrafficDirector.FlightLimits
            {
                Cruise = cruise,
                Drive = Mathf.Max(cruise, d.rdInSystemSpeed * npc.DriveFactor),
                Acceleration = Mathf.Max(1f, d.forwardThrust / mass * npc.PropulsionFactor),
                Braking = Mathf.Max(1f, d.brakingThrust / mass * npc.PropulsionFactor),
                CanDrive = npc.DrivePower >= 2 && npc.Destination != null && Vector3.Distance(npc.A, npc.B) >= MinimumDriveLeg,
                FinalApproach = ApproachRange(npc), DriveExitBraking = DriveExitBraking, DriveAcceleration = 220f
            };
            // A cargo ship held as data drives at whatever speed keeps its schedule.
            if (npc.Run != null)
            {
                double left = npc.Run.Hops[npc.Run.Hop].Ends - cargoNow;
                if (left > 1)
                    limits.Drive = Mathf.Clamp((float)(distance / left), cruise * 1.05f, Mathf.Max(cruise * 1.1f, limits.Drive * 3f));
            }
            var stage = new TrafficDirector.FlightStage
            {
                Speed = npc.Velocity.magnitude, Waited = npc.Spool, Driving = npc.Relativistic
            };
            float move = TrafficDirector.Fly(ref stage, limits, distance, clear, inWell, dt, out bool arrived);
            npc.Spool = stage.Waited;
            npc.Relativistic = stage.Driving;
            npc.Velocity = direction * stage.Speed;
            npc.Position += direction * move;
            if (!arrived) return;
            npc.Position = goal;
            npc.Velocity = Vector3.zero;
            npc.Relativistic = false;
            npc.Spool = 0f;
            FinishPath(npc);
        }
    }
}
