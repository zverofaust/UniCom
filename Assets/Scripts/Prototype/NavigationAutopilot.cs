using UnityEngine;
using System.Collections.Generic;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private GalaxyChunkPrototype.Body selectedNavigationBody;
        private bool autopilotActive;
        private GalaxyChunkPrototype.Body autopilotDestination;
        private Vector3 autopilotPoint;
        private bool autopilotPointValid;
        private Vector3 autopilotBodyArrivalPoint;
        private bool autopilotBodyArrivalValid;
        private bool autoSpeedDeparturePending;
        private bool autopilotFinalApproach;
        private string DestinationLabel => autopilotDestination != null ? autopilotDestination.Name :
            autopilotPointValid ? "WAYPOINT (" + Mathf.RoundToInt(autopilotPoint.x) + ", " +
                Mathf.RoundToInt(autopilotPoint.z) + ")" : "NONE";
        private bool HasNavigationTarget => autopilotDestination != null || autopilotPointValid;
        private Vector3 NavigationGoal => autopilotDestination != null ?
            (autopilotBodyArrivalValid ? autopilotBodyArrivalPoint : ArrivalPoint(autopilotDestination)) : autopilotPoint;
        private readonly List<Vector3> navigationRoute = new List<Vector3>();
        private float routeRefreshTimer;
        private int routeWaypointIndex;

        // Small corrections can be steered at FTL; larger turns require a
        // sublight realignment before the drive may be engaged again.
        private const float FtlCourseCorrectionAngle = 12f;
        private const float FtlEngageAngle = 3f;
        private bool autopilotFtlRealignment;

        private void RetargetAutopilot()
        {
            Log(ShipLog.Category.Navigation,"Autopilot engaged. Destination: "+(galacticAutopilot&&galacticDestination!=null?ChartedObjectName(galacticDestination)+" (next leg: "+DestinationLabel+")":DestinationLabel)+".");
            autopilotActive = true;
            autopilotFinalApproach = false;
            autoSpeedDeparturePending = DestinationOutsideInnerRing();
            navigationRoute.Clear();
            routeWaypointIndex = 0;
            routeRefreshTimer = 0f;
            RebuildNavigationRoute();
            if (!relativisticDriveEngaged && !relativisticDriveCharging) return;
            Vector3 heading = navigationRoute.Count > 0
                ? navigationRoute[0] - ship.position : NavigationGoal - ship.position;
            heading.y = 0f;
            float deviation = heading.sqrMagnitude > 0.01f
                ? Mathf.Abs(Vector3.SignedAngle(ship.forward, heading, Vector3.up)) : 0f;
            if (deviation > FtlCourseCorrectionAngle || !DestinationOutsideInnerRing())
            {
                autopilotFtlRealignment = true;
                DisengageRelativisticDrive();
            }
        }

        private void SelectNavigationBody(GalaxyChunkPrototype.Body body, bool navigate)
        {
            if (navigate) galacticAutopilot = false;
            selectedNpc = null;
            selectedNavigationBody = body;
            if (navigate && body != null)
            {
                autopilotDestination = body;
                autopilotBodyArrivalPoint = ArrivalPoint(body);
                autopilotBodyArrivalValid = true;
                autopilotPointValid = false;
                RetargetAutopilot();
            }
        }

        private void NavigateToPoint(Vector3 point)
        {
            galacticAutopilot = false;
            autopilotDestination = null;
            autopilotBodyArrivalValid = false;
            autopilotPoint = point;
            autopilotPointValid = true;
            RetargetAutopilot();
        }

        private void ToggleAutopilot()
        {
            if (autopilotActive) { Log(ShipLog.Category.Navigation,"Autopilot disengaged."); autopilotActive = false; autopilotFinalApproach = false; return; }
            if (!HasNavigationTarget && selectedNavigationBody != null)
            {
                autopilotDestination = selectedNavigationBody;
                autopilotBodyArrivalPoint = ArrivalPoint(selectedNavigationBody);
                autopilotBodyArrivalValid = true;
            }
            if (!HasNavigationTarget) return;
            RetargetAutopilot();
        }

        private bool AutopilotAligned()
        {
            if (!autopilotActive || navigationRoute.Count == 0) return true;
            Vector3 delta = navigationRoute[Mathf.Min(routeWaypointIndex, navigationRoute.Count - 1)] - ship.position;
            return delta.sqrMagnitude < 1f ||
                (Mathf.Abs(Vector3.SignedAngle(ship.forward, delta, Vector3.up)) < 2f &&
                 Mathf.Abs(angularVelocity) < 1f);
        }

        private bool AutopilotAlignedForFtl()
        {
            if (navigationRoute.Count == 0 || ship == null) return false;
            Vector3 delta = navigationRoute[Mathf.Min(routeWaypointIndex,
                navigationRoute.Count - 1)] - ship.position;
            delta.y = 0f;
            if (delta.sqrMagnitude < 1f) return false;
            return Mathf.Abs(Vector3.SignedAngle(ship.forward, delta, Vector3.up)) <=
                FtlEngageAngle && Mathf.Abs(angularVelocity) < 2f;
        }

        private bool DestinationOutsideInnerRing()
        {
            if (!HasNavigationTarget) return false;
            // Inner ring is one third of the selected sensor tier.
            return !autopilotFinalApproach &&
                Vector3.Distance(ship.position, NavigationGoal) > 500f;
        }

        private void UpdateAutopilotInputs(float dt)
        {
            if (!autopilotActive || !HasNavigationTarget) return;
            // Transition to sublight for final approach; do not re-spool.
            if (!autopilotFinalApproach &&
                Vector3.Distance(ship.position, NavigationGoal) <= 500f)
            {
                autopilotFinalApproach = true;
                autoSpeedDeparturePending = false;
                if (relativisticDriveEngaged || relativisticDriveCharging)
                    DisengageRelativisticDrive();
            }
            routeRefreshTimer -= dt;
            if (routeRefreshTimer <= 0f)
            {
                routeRefreshTimer = 2f;
                RebuildNavigationRoute();
            }
            if (navigationRoute.Count == 0)
            {
                forwardInput = lateralInput = rotationInput = 0f;
                brakeInput = true;
                return;
            }
            while (routeWaypointIndex < navigationRoute.Count - 1 &&
                Vector3.Distance(ship.position, navigationRoute[routeWaypointIndex]) < 100f)
                routeWaypointIndex++;
            Vector3 waypoint = navigationRoute.Count > 0
                ? navigationRoute[Mathf.Min(routeWaypointIndex, navigationRoute.Count - 1)]
                : NavigationGoal;
            Vector3 delta = waypoint - ship.position;
            delta.y = 0f;
            float distance = delta.magnitude;
            if ((relativisticDriveEngaged || relativisticDriveCharging) &&
                distance > 0.01f &&
                Mathf.Abs(Vector3.SignedAngle(ship.forward, delta, Vector3.up)) >
                    FtlCourseCorrectionAngle)
            {
                autopilotFtlRealignment = true;
                DisengageRelativisticDrive();
                autoSpeedDeparturePending = DestinationOutsideInnerRing();
            }
            // Celestial surfaces are not traversable: approach the near-side perimeter.
            float arrivalDistance = 0f;
            float remaining = Mathf.Max(0f, distance - arrivalDistance);
            if (Vector3.Distance(ship.position, NavigationGoal) < 4f && velocity.magnitude < 2f && !relativisticDriveEngaged)
            {
                Log(ShipLog.Category.Navigation,"Autopilot arrival: "+DestinationLabel+".");
                autopilotActive = false;
                forwardInput = lateralInput = rotationInput = 0f;
                brakeInput = true;
                return;
            }
            if (distance < 0.001f) return;
            float angle = Vector3.SignedAngle(ship.forward, delta.normalized, Vector3.up);
            float turnScale = relativisticDriveEngaged ? relativisticTurnMultiplier : 1f;
            float effectiveAngularAcceleration = Mathf.Max(0.1f, angularAcceleration * turnScale);
            float stoppingAngle = angularVelocity * angularVelocity / (2f * Mathf.Max(0.1f, angularBraking));
            float desiredTurn = Mathf.Abs(angle) > stoppingAngle + 1.5f ? Mathf.Sign(angle)
                : 0f;
            rotationInput = Mathf.Abs(angle) < 1f && Mathf.Abs(angularVelocity) < 2f ? 0f : desiredTurn;

            // In relativistic flight the drive sets translation; navigation only steers.
            if (relativisticDriveEngaged)
            {
                forwardInput = lateralInput = 0f;
                brakeInput = false;
                return;
            }

            // Predict braking distance using the existing assisted braking + reverse thrust.
            float closingSpeed = Vector3.Dot(velocity, delta.normalized);
            float deceleration = assistedBraking + reverseAcceleration;
            float stoppingDistance = Mathf.Max(0f, closingSpeed * closingSpeed / (2f * deceleration));
            bool facingTarget = Mathf.Abs(angle) < 12f;
            if (closingSpeed > 1f && remaining <= stoppingDistance + 4f)
            {
                // Counterthrust in the ship's local frame; existing flight physics
                // remains responsible for acceleration and deceleration.
                float localForwardSpeed = Vector3.Dot(velocity, ship.forward);
                forwardInput = localForwardSpeed > 1f ? -1f : 0f;
                lateralInput = 0f;
                brakeInput = remaining < 6f;
            }
            else
            {
                forwardInput = facingTarget ? 1f : 0f;
                lateralInput = 0f;
                brakeInput = remaining < 4f;
                if (brakeInput) forwardInput = 0f;
            }
        }

        private static Vector2 XZ(Vector3 p) => new Vector2(p.x, p.z);
        private static Vector3 World(Vector2 p) => new Vector3(p.x, 0f, p.y);

        private Vector3 ArrivalPoint(GalaxyChunkPrototype.Body body)
        {
            Vector3 outward = ship.position - body.Position;
            outward.y = 0f;
            if (outward.sqrMagnitude < 1f) outward = Vector3.right;
            // Explicit docking orders must finish inside the interaction radius,
            // including the autopilot's four-unit arrival tolerance.
            if (body.Kind == GalaxyChunkPrototype.BodyKind.Station &&
                pendingStationDock && pendingInteractionBody == body)
                return body.Position + outward.normalized * (StationDockRange - 10f);

            // Approach close to the actual object, not 200 units short of it.
            // Stars retain a larger exclusion margin for their repulsion field.
            float offset = (body.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge || body.Kind == GalaxyChunkPrototype.BodyKind.Wormhole) ? 35f :
                body.Radius + (body.Kind == GalaxyChunkPrototype.BodyKind.Star ? 350f :
                body.Kind == GalaxyChunkPrototype.BodyKind.GasGiant ? 45f : 20f);
            return body.Position + outward.normalized * offset;
        }

        // Gravity wells affect drive eligibility, never sublight route clearance.
        private static float NavigationClearance(GalaxyChunkPrototype.Body body)
        {
            return body.Radius + 5f;
        }

        private bool RouteSegmentClear(Vector3 a, Vector3 b, GalaxyChunkPrototype.Body destination)
        {
            Vector2 p = XZ(a), q = XZ(b);
            Vector2 pq = q - p;
            float len2 = pq.sqrMagnitude;
            if (len2 < 0.001f) return true;
            foreach (var obstacle in galaxy.Bodies)
            {
                if ((obstacle.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge || obstacle.Kind == GalaxyChunkPrototype.BodyKind.Wormhole)) continue;
                float safe = NavigationClearance(obstacle);
                Vector2 center = XZ(obstacle.Position);
                float t = Mathf.Clamp01(Vector2.Dot(center - p, pq) / len2);
                // Permit starting inside a clearance envelope, provided the segment moves outward.
                if ((p - center).sqrMagnitude < safe * safe &&
                    Vector2.Dot(pq, p - center) >= 0f) continue;
                if ((center - (p + pq * t)).sqrMagnitude < safe * safe) return false;
            }
            return true;
        }

        private void RebuildNavigationRoute()
        {
            // Keep the previous valid route until a replacement has been found.
            // Clearing it up front could strand the ship at a gravity-well boundary.
            var previousRoute = new List<Vector3>(navigationRoute);
            int previousWaypoint = routeWaypointIndex;
            navigationRoute.Clear();
            routeWaypointIndex = 0;
            if (!autopilotActive || !HasNavigationTarget) return;
            Vector3 start = ship.position;
            Vector3 goal = NavigationGoal;
            if (RouteSegmentClear(start, goal, autopilotDestination))
            {
                navigationRoute.Add(goal);
                return;
            }
            var nodes = new List<Vector3> { start, goal };
            // Visibility graph with candidate tangential points around obstacle discs.
            // Eight directions per object offer coarse but reliable detours.
            foreach (var obstacle in galaxy.Bodies)
            {
                if ((obstacle.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge || obstacle.Kind == GalaxyChunkPrototype.BodyKind.Wormhole)) continue;
                Vector2 center = XZ(obstacle.Position);
                Vector2 line = XZ(goal - start);
                float length2 = line.sqrMagnitude;
                if (length2 < 1f) continue;
                float projection = Mathf.Clamp01(Vector2.Dot(center - XZ(start), line) / length2);
                float distance = Vector2.Distance(center, XZ(start) + line * projection);
                float clearance = NavigationClearance(obstacle);
                if (distance > clearance + 1500f) continue;
                for (int j = 0; j < 12; j++)
                {
                    float theta = j * Mathf.PI * 2f / 12f;
                    Vector3 point = obstacle.Position +
                        new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta)) * (clearance + 90f);
                    nodes.Add(point);
                }
            }
            int n = nodes.Count;
            var costs = new float[n];
            var previous = new int[n];
            var visited = new bool[n];
            for (int i = 0; i < n; i++) { costs[i] = float.PositiveInfinity; previous[i] = -1; }
            costs[0] = 0f;
            for (int step = 0; step < n; step++)
            {
                int current = -1;
                for (int i = 0; i < n; i++)
                    if (!visited[i] && (current < 0 || costs[i] < costs[current])) current = i;
                if (current < 0 || float.IsPositiveInfinity(costs[current]) || current == 1) break;
                visited[current] = true;
                for (int next = 1; next < n; next++)
                {
                    if (visited[next] || !RouteSegmentClear(nodes[current], nodes[next], autopilotDestination)) continue;
                    float candidate = costs[current] + Vector3.Distance(nodes[current], nodes[next]);
                    if (candidate >= costs[next]) continue;
                    costs[next] = candidate;
                    previous[next] = current;
                }
            }
            if (previous[1] >= 0)
            {
                var reversed = new List<Vector3>();
                for (int node = 1; node > 0; node = previous[node])
                {
                    reversed.Add(nodes[node]);
                    if (previous[node] < 0) break;
                }
                for (int i = reversed.Count - 1; i >= 0; i--) navigationRoute.Add(reversed[i]);
            }
            else
            {
                // A periodic replan must not erase a route that was already valid.
                // This is particularly important when the drive drops out at a
                // gravity-well boundary and sublight navigation takes over.
                if (previousRoute.Count > 0 && previousWaypoint < previousRoute.Count &&
                    RouteSegmentClear(start, previousRoute[previousWaypoint], autopilotDestination))
                {
                    navigationRoute.AddRange(previousRoute);
                    routeWaypointIndex = Mathf.Clamp(previousWaypoint, 0, navigationRoute.Count - 1);
                }
                else
                {
                    // Initial route failed: attempt a short, collision-free
                    // local leg toward the goal, without crossing a celestial disc.
                    // Never treat a short emergency leg as the final destination.
                    // Find a reachable tangent around the nearest physical obstacle.
                    Vector3 direction = goal - start;
                    direction.y = 0f;
                    if (direction.sqrMagnitude < 1f) return;
                    direction.Normalize();
                    float bestScore = float.PositiveInfinity;
                    Vector3 best = Vector3.zero;
                    bool found = false;
                    foreach (var obstacle in galaxy.Bodies)
                    {
                        if ((obstacle.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge || obstacle.Kind == GalaxyChunkPrototype.BodyKind.Wormhole)) continue;
                        float safe = NavigationClearance(obstacle) + 45f;
                        Vector3 radial = start - obstacle.Position;
                        radial.y = 0f;
                        if (radial.sqrMagnitude < 0.01f) radial = Vector3.right;
                        for (int j = 0; j < 16; j++)
                        {
                            float angle = j * Mathf.PI * 2f / 16f;
                            Vector3 candidate = obstacle.Position +
                                new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * safe;
                            if (!RouteSegmentClear(start, candidate, autopilotDestination)) continue;
                            if (!RouteSegmentClear(candidate, goal, autopilotDestination)) continue;
                            float score = Vector3.Distance(start, candidate) +
                                Vector3.Distance(candidate, goal);
                            if (score >= bestScore) continue;
                            bestScore = score;
                            best = candidate;
                            found = true;
                        }
                    }
                    if (found)
                    {
                        navigationRoute.Add(best);
                        navigationRoute.Add(goal);
                    }
                    else
                    {
                        // A temporary obstruction must not silently complete AP.
                        // Maintain the target and replan on the next interval.
                        routeRefreshTimer = 0.25f;
                    }
                }
            }
        }
    }
}
