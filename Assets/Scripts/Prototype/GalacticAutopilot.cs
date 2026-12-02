using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private bool galacticAutopilot;
        private GalaxyChunkPrototype.Body galacticDestination;
        private readonly List<GalaxyChunkPrototype.Body> galacticGateStops =
            new List<GalaxyChunkPrototype.Body>();
        private int galacticStopIndex;
        private float galacticEtaSeconds;
        private float galacticEtaRefresh;

        private float FlightEta(Vector3 a, Vector3 b)
        {
            float distance = Vector3.Distance(a, b);
            // Approximate the in-system departure/arrival portions separately.
            float local = 0f, dustDistance=0f;
            for (int i = 0; i < galaxy.Stars.Count; i++)
            {
                Vector3 center = galaxy.Stars[i].Position;
                float radius = galaxy.SystemRadius(i);
                Vector3 direction = b - a;
                float length = direction.magnitude;
                if (length < 1f) continue;
                direction /= length;
                float projection = Vector3.Dot(center - a, direction);
                float closest2 = (center - (a + direction * projection)).sqrMagnitude;
                if (closest2 >= radius * radius) continue;
                float half = Mathf.Sqrt(radius * radius - closest2);
                float entry = Mathf.Clamp(projection - half, 0f, length);
                float exit = Mathf.Clamp(projection + half, 0f, length);
                float inside=Mathf.Max(0f,exit-entry);
                local+=inside;
                if(galaxy.Stars[i].StarType==GalaxyChunkPrototype.StellarType.Protostar)dustDistance+=inside;
            }
            local = Mathf.Min(local, distance);
            dustDistance=Mathf.Min(dustDistance,local);
            return dustDistance/Mathf.Max(1f,maxSpeed)+(local-dustDistance)/350f+(distance-local)/1125f+8f;
        }

        private bool ReachedGalacticDestinationSystem()
        {
            if (galacticDestination == null ||
                galacticDestination.Kind != GalaxyChunkPrototype.BodyKind.Star ||
                jumpTransitActive || ship == null) return false;
            int system = galacticDestination.SystemIndex;
            if (system < 0 || system >= galaxy.Stars.Count) return false;
            float radius = galaxy.SystemRadius(system);
            return Vector3.Distance(ship.position, galaxy.Stars[system].Position) <= radius;
        }

        private bool FinishGalacticSystemArrival()
        {
            if (!galacticAutopilot || !ReachedGalacticDestinationSystem()) return false;
            Log(ShipLog.Category.Navigation,"Arrived in "+ChartedObjectName(galacticDestination)+" system.");
            galacticAutopilot = false;
            galacticGateStops.Clear();
            galacticStopIndex = 0;
            galacticDestination = null;
            autopilotActive = false;
            autopilotFinalApproach = false;
            autoSpeedDeparturePending = false;
            autopilotDestination = null;
            autopilotBodyArrivalValid = false;
            autopilotPointValid = false;
            navigationRoute.Clear();
            routeWaypointIndex = 0;
            // Drop out of FTL upon entering the destination system.
            if (relativisticDriveEngaged || relativisticDriveCharging)
                DisengageRelativisticDrive();
            return true;
        }

        private void PlanGalacticRoute(GalaxyChunkPrototype.Body destination)
        {
            galacticDestination = destination;
            galacticAutopilot = destination != null;
            if (FinishGalacticSystemArrival()) return;
            galacticGateStops.Clear();
            galacticStopIndex = 0;
            if (destination == null) return;
            var dust=galaxy.ContainingProtostar(ship.position);
            if(dust!=null&&destination.SystemIndex!=dust.SystemIndex&&KnownStar(destination.SystemIndex))
            {
                // An external command from within the dust takes the nearest
                // sublight exit, rather than choosing a remote internal gate.
                SetGalacticLeg();RefreshGalacticEta();return;
            }

            // Nodes: ship, every gate, destination. Edges: physical gate
            // transit, local flight between gates, and permitted free flight.
            var gates = new List<GalaxyChunkPrototype.Body>();
            foreach(var gate in jumpBridgePairs.Keys)
                if(KnownJumpConnection(gate.SystemIndex,jumpBridgePairs[gate].SystemIndex))gates.Add(gate);
            int count = gates.Count + 2;
            int finish = count - 1;
            var cost = new float[count];
            var prev = new int[count];
            var visited = new bool[count];
            for (int i = 0; i < count; i++)
            {
                cost[i] = float.PositiveInfinity;
                prev[i] = -1;
            }
            cost[0] = 0f;
            Vector3 Position(int index) =>
                index == 0 ? ship.position :
                index == finish ? destination.Position : gates[index - 1].Position;
            int System(int index) =>
                index == 0 ? ClosestStarIndex(ship.position) :
                index == finish ? destination.SystemIndex : gates[index - 1].SystemIndex;
            for (int step = 0; step < count; step++)
            {
                int current = -1;
                for (int i = 0; i < count; i++)
                    if (!visited[i] && (current < 0 || cost[i] < cost[current]))
                        current = i;
                if (current < 0 || float.IsInfinity(cost[current]) || current == finish) break;
                visited[current] = true;
                for (int next = 1; next < count; next++)
                {
                    if (visited[next] || next == current) continue;
                    bool gateLink = current > 0 && current < finish &&
                        next < finish && jumpBridgePairs[gates[current - 1]] == gates[next - 1];
                    bool sameSystem = System(current) == System(next);
                    if (!gateLink && !sameSystem && next != finish) continue;
                    if (!gateLink && !sameSystem && next == finish && !KnownStar(destination.SystemIndex))continue;
                    float leg = gateLink ? 2.5f :
                        sameSystem ? FlightEta(Position(current),Position(next)) :
                        FlightEta(Position(current), Position(next));
                    float candidate = cost[current] + leg;
                    if (candidate >= cost[next]) continue;
                    cost[next] = candidate;
                    prev[next] = current;
                }
            }
            if (float.IsInfinity(cost[finish]))
            {
                galacticEtaSeconds = float.PositiveInfinity;
                galacticAutopilot = false;
                autopilotActive = false;
                autoSpeedDeparturePending = false;
                Debug.LogWarning("UniCom: no galactic route to " + destination.Name);
                Log(ShipLog.Category.Warning,"No route to "+ChartedObjectName(destination)+".");
                return;
            }
            galacticEtaSeconds = cost[finish];
            var reverse = new List<GalaxyChunkPrototype.Body>();
            for (int at = prev[finish]; at > 0; at = prev[at])
                reverse.Add(gates[at - 1]);
            reverse.Reverse();
            // A paired receiving gate is a transit endpoint, not an approach stop.
            for (int i = 0; i < reverse.Count; i++)
                if (i + 1 < reverse.Count && jumpBridgePairs[reverse[i]] == reverse[i + 1])
                {
                    galacticGateStops.Add(reverse[i]);
                    i++;
                }
            SetGalacticLeg();
            RefreshGalacticEta();
        }

        private int ClosestStarIndex(Vector3 point)
        {
            int best = 0;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < galaxy.Stars.Count; i++)
            {
                float d = (point - galaxy.Stars[i].Position).sqrMagnitude;
                if (d < distance) { distance = d; best = i; }
            }
            return best;
        }

        private void SetGalacticLeg()
        {
            if (!galacticAutopilot || FinishGalacticSystemArrival()) return;
            GalaxyChunkPrototype.Body next = galacticStopIndex < galacticGateStops.Count ?
                galacticGateStops[galacticStopIndex] : galacticDestination;
            if (next == null) return;
            autopilotDestination = next;
            autopilotBodyArrivalPoint = ArrivalPoint(next);
            autopilotBodyArrivalValid = true;
            autopilotPointValid = false;
            RetargetAutopilot();
        }

        private void UpdateGalacticAutopilot()
        {
            if (!galacticAutopilot || FinishGalacticSystemArrival()) return;
            galacticEtaRefresh -= Time.deltaTime;
            if (galacticEtaRefresh <= 0f)
            {
                galacticEtaRefresh = 0.25f;
                RefreshGalacticEta();
            }
            if (jumpTransitActive || stationManeuverActive) return;
            if (galacticStopIndex < galacticGateStops.Count)
            {
                var gate = galacticGateStops[galacticStopIndex];
                if (Vector3.Distance(ship.position, gate.Position) <=
                    JumpBridgeActivationRange)
                {
                    selectedNavigationBody = gate;
                    ActivateSelectedJumpBridge();
                }
            }
            else if (!autopilotActive)
            {
                galacticAutopilot = false;
            }
        }

        private void RefreshGalacticEta()
        {
            if (galacticDestination == null || !galacticAutopilot) return;
            if (jumpTransitActive)
            {
                float remaining = Mathf.Max(0f, jumpTransitTimer);
                Vector3 origin = jumpTransitDestination.Position +
                    jumpTransitHeading * JumpBridgeArrivalOffset;
                for (int i = galacticStopIndex; i < galacticGateStops.Count; i++)
                {
                    var gate = galacticGateStops[i];
                    remaining += FlightEta(origin, gate.Position) + JumpBridgeTransitSeconds;
                    origin = jumpBridgePairs[gate].Position;
                }
                galacticEtaSeconds = remaining + FlightEta(origin, galacticDestination.Position);
                return;
            }
            Vector3 position = ship.position;
            float estimate = 0f;
            for (int i = galacticStopIndex; i < galacticGateStops.Count; i++)
            {
                var gate = galacticGateStops[i];
                estimate += FlightEta(position, gate.Position) + JumpBridgeTransitSeconds;
                position = jumpBridgePairs[gate].Position;
            }
            galacticEtaSeconds = estimate + FlightEta(position, galacticDestination.Position);
            // Use current drive state to reflect remaining spool-up time.
            if (relativisticDriveCharging)
                galacticEtaSeconds += Mathf.Max(0f, relativisticCountdown);
        }

        private void ResumeGalacticAutopilotAfterJump(GalaxyChunkPrototype.Body source)
        {
            if (!galacticAutopilot) return;
            if (galacticDestination == source)
            {
                galacticAutopilot=false;
                galacticDestination=null;
                galacticGateStops.Clear();
                galacticStopIndex=0;
                autopilotActive=false;
                return;
            }
            if (FinishGalacticSystemArrival()) return;
            // Replan from the actual receiving system, including newly discovered links.
            PlanGalacticRoute(galacticDestination);
        }

        private static string FormatGalacticEta(float seconds)
        {
            if (float.IsInfinity(seconds)) return "NO ROUTE";
            int total = Mathf.CeilToInt(seconds);
            return (total / 3600).ToString("00") + ":" +
                ((total / 60) % 60).ToString("00") + ":" +
                (total % 60).ToString("00");
        }
    }
}
