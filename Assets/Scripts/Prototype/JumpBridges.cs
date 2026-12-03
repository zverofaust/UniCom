using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private const float JumpBridgeBoundaryInset = 1500f;
        private const float MinimumBridgeSeparation = 500f;
        private const float JumpBridgeActivationRange = 50f;
        private const float JumpBridgeArrivalOffset = 40f;
        private const float JumpBridgeTransitSeconds = 2.5f;
        private readonly Dictionary<GalaxyChunkPrototype.Body, GalaxyChunkPrototype.Body>
            jumpBridgePairs = new Dictionary<GalaxyChunkPrototype.Body, GalaxyChunkPrototype.Body>();
        private bool jumpTransitActive;
        private float jumpTransitTimer;
        private GalaxyChunkPrototype.Body jumpTransitDestination;
        private Vector3 jumpTransitHeading;
        private Transform jumpTransitEffect;

        private void CreateJumpBridges()
        {
            if (jumpNetwork == null) return;
            foreach (var connection in jumpNetwork.Connections)
            {
                var fromStar = galaxy.Stars[connection.From];
                var toStar = galaxy.Stars[connection.To];
                Vector3 direction = toStar.Position - fromStar.Position;
                direction.y = 0f;
                if (direction.sqrMagnitude < 1f) continue;
                direction.Normalize();
                Vector3 fromPosition = FindBridgePosition(connection.From, direction);
                Vector3 toPosition = FindBridgePosition(connection.To, -direction);
                var from = galaxy.AddJumpBridge(fromPosition,
                    connection.From, "Jump Bridge to " + toStar.Name);
                var to = galaxy.AddJumpBridge(toPosition,
                    connection.To, "Jump Bridge to " + fromStar.Name);
                jumpBridgePairs.Add(from, to);
                jumpBridgePairs.Add(to, from);
                CreateJumpBridgeVisual(from, direction);
                CreateJumpBridgeVisual(to, -direction);
            }
            Debug.Log("UniCom: created " + jumpBridgePairs.Count + " physical Jump Bridges.");
        }

        private Vector3 FindBridgePosition(int systemIndex, Vector3 preferredDirection)
        {
            Vector3 center = galaxy.Stars[systemIndex].Position;
            float radius = Mathf.Max(1000f, galaxy.SystemRadius(systemIndex) -
                JumpBridgeBoundaryInset);
            // Prefer the destination bearing; rotate alternate candidates to
            // prevent nearby outgoing connections from producing overlapping gates.
            for (int step = 0; step <= 72; step++)
            {
                int signedStep = step == 0 ? 0 : (step % 2 == 1 ?
                    (step + 1) / 2 : -step / 2);
                Vector3 direction = Quaternion.Euler(0f, signedStep * 5f, 0f) *
                    preferredDirection;
                Vector3 candidate = center + direction * radius;
                bool clear = true;
                foreach (var gate in jumpBridgePairs.Keys)
                {
                    if (gate.SystemIndex != systemIndex) continue;
                    if (Vector3.Distance(candidate, gate.Position) < MinimumBridgeSeparation)
                    {
                        clear = false;
                        break;
                    }
                }
                if (clear) return candidate;
            }
            Debug.LogWarning("UniCom: crowded jump bridge placement in " +
                galaxy.Stars[systemIndex].Name);
            return center + preferredDirection * radius;
        }

        private void CreateJumpBridgeVisual(GalaxyChunkPrototype.Body gate, Vector3 direction)
        {
            if (gateDesigns == null) LoadGateDesigns();
            if (gateDesigns.Count == 0) return;
            uint hash = 2166136261u;
            unchecked
            {
                hash = (hash ^ (uint)galaxy.GalaxySeed) * 16777619u;
                foreach (char c in gate.Name) hash = (hash ^ c) * 16777619u;
                hash = (hash ^ (uint)gate.SystemIndex) * 16777619u;
            }
            int design = (int)(hash % (uint)gateDesigns.Count);
            Sprite[] frames = gateDesigns[design];
            Sprite artwork = frames[0];
            var visual = new GameObject(gate.Name + " Artwork");
            visual.transform.SetParent(transform);
            visual.transform.position = gate.Position + Vector3.up * 0.03f;

            // Sprite local +Y (top) points toward the system star in the XZ
            // plane; the bottom consequently points outward toward the link.
            Vector3 inward = galaxy.Stars[gate.SystemIndex].Position - gate.Position;
            inward.y = 0f;
            if (inward.sqrMagnitude < 0.001f) inward = -direction;
            inward.Normalize();
            Quaternion cameraFacing = Quaternion.Euler(65f, 0f, 0f) *
                Quaternion.Euler(0f, 180f, 0f);
            Vector3 spriteUpAtZero = cameraFacing * Vector3.up;
            float baseAngle = Mathf.Atan2(spriteUpAtZero.x, spriteUpAtZero.z) * Mathf.Rad2Deg;
            float targetAngle = Mathf.Atan2(inward.x, inward.z) * Mathf.Rad2Deg;
            visual.transform.rotation = Quaternion.Euler(0f, targetAngle - baseAngle, 0f) *
                cameraFacing;

            // Scale is visual only; gate activation radius remains unchanged.
            const float visualDiameter = 56f;
            float spriteSize = Mathf.Max(0.01f,
                Mathf.Max(artwork.bounds.size.x, artwork.bounds.size.y));
            visual.transform.localScale = Vector3.one * (visualDiameter / spriteSize);
            var renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = artwork;
            renderer.color = Color.white;
            DiffuseSpriteShadow.RefreshReceiver(renderer);
            gate.ArtworkVisual = visual.transform;
            gate.ArtworkSprite = artwork;
            gateAnimations.Add(new GateAnimation { Body = gate, Renderer = renderer, Frames = frames, Phase = (int)(hash % (uint)frames.Length) });
        }

        private GalaxyChunkPrototype.Body pendingInteractionBody;
        private bool pendingStationDock;
        private GalaxyChunkPrototype.Body dockedStation;
        private const float StationDockRange = 50f;
        private static float StationDockRangeFor(GalaxyChunkPrototype.Body station,Vector3 direction)
        {
            // A corner of the enlarged Stardock can reach beyond the normal
            // center-based interaction range. Keep a reachable approach margin.
            return GalaxyChunkPrototype.IsUnityStation(station)?
                Mathf.Max(StationDockRange,GalaxyChunkPrototype.ObstacleSurfaceDistance(station,direction,5f)+12f):
                StationDockRange;
        }

        private void RequestObjectInteraction(GalaxyChunkPrototype.Body target)
        {
            if (target == null || jumpTransitActive || stationManeuverActive || IsDocked) return;
            bool isGate = jumpBridgePairs.ContainsKey(target) || wormholePairs.ContainsKey(target);
            bool isStation = target.Kind == GalaxyChunkPrototype.BodyKind.Station;
            if (!isGate && !isStation) return;
            if (isStation && !CheckStationDockPermission(target)) return;
            Log(ShipLog.Category.Navigation,(isStation?"Docking initiated: ":wormholePairs.ContainsKey(target)?"Traversal initiated: ":"Jump initiated: ")+ChartedObjectName(target)+".");
            pendingInteractionBody = target;
            pendingStationDock = isStation;
            if (dockedStation != null) return;
            selectedNpc = null;
            selectedNavigationBody = target;
            if (Vector3.Distance(ship.position, target.Position) <=
                (isGate ? JumpBridgeActivationRange : StationDockRangeFor(target,ship.position-target.Position)))
            {
                CompletePendingInteraction();
                return;
            }
            // Use the existing cross-system routing for distant map selections.
            if (wormholePairs.ContainsKey(target)) SelectNavigationBody(target, true);
            else PlanGalacticRoute(target);
        }

        private void CompletePendingInteraction()
        {
            var target = pendingInteractionBody;
            if (target == null) return;
            bool dock = pendingStationDock;
            pendingInteractionBody = null;
            pendingStationDock = false;
            if (dock)
            {
                EnterStationDock(target);
            }
            else
            {
                selectedNpc = null;
                selectedNavigationBody = target;
                if (wormholePairs.ContainsKey(target)) ActivateWormhole(target);
                else ActivateSelectedJumpBridge();
            }
        }

        private void UpdatePendingObjectInteraction()
        {
            if (pendingInteractionBody == null || jumpTransitActive || ship == null) return;
            if ((!galacticAutopilot || galacticDestination != pendingInteractionBody) &&
                (autopilotDestination != pendingInteractionBody || !autopilotActive))
            {
                Log(ShipLog.Category.Warning,"Interaction cancelled: "+ChartedObjectName(pendingInteractionBody)+".");
                pendingInteractionBody = null;
                pendingStationDock = false;
                return;
            }
            if (Vector3.Distance(ship.position, pendingInteractionBody.Position) <=
                (pendingStationDock ? StationDockRangeFor(pendingInteractionBody,ship.position-pendingInteractionBody.Position) : JumpBridgeActivationRange))
                CompletePendingInteraction();
        }

        private bool SelectedJumpBridgeInRange =>
            !jumpTransitActive && selectedNavigationBody != null &&
            jumpBridgePairs.ContainsKey(selectedNavigationBody) &&
            Vector3.Distance(ship.position, selectedNavigationBody.Position) <= JumpBridgeActivationRange;

        private void ActivateSelectedJumpBridge()
        {
            if (!SelectedJumpBridgeInRange) return;
            var source = selectedNavigationBody;
            var destination = jumpBridgePairs[source];
            if (galacticAutopilot && galacticStopIndex < galacticGateStops.Count &&
                galacticGateStops[galacticStopIndex] == source) galacticStopIndex++;
            if (pendingInteractionBody == source)
            {
                pendingInteractionBody = null;
                pendingStationDock = false;
            }
            Vector3 entry = source.Position - galaxy.Stars[source.SystemIndex].Position;
            Vector3 exit = galaxy.Stars[destination.SystemIndex].Position - destination.Position;
            BeginPortalTransit(source, destination, entry, exit, false);
        }

        private void UpdateJumpTransit(float dt) => UpdatePortalTransit(dt);
    }
}
