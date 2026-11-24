using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private const float JumpBridgeBoundaryInset = 1500f;
        private const float MinimumBridgeSeparation = 500f;
        private const float JumpBridgeActivationRange = 50f;
        private const float JumpBridgeArrivalOffset = 100f;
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
            // Load every sprite in Resources/Gates so future gate variations can
            // be added without modifying the generation code.
            Sprite[] sprites = Resources.LoadAll<Sprite>("Gates");
            if (sprites.Length == 0)
            {
                Debug.LogWarning("UniCom: no gate sprites found in Resources/Gates.");
                return;
            }
            System.Array.Sort(sprites, (a, b) => string.CompareOrdinal(a.name, b.name));
            // Stable per gate; independent of the global random state.
            uint hash = 2166136261u;
            unchecked
            {
                foreach (char c in gate.Name) hash = (hash ^ c) * 16777619u;
                hash = (hash ^ (uint)gate.SystemIndex) * 16777619u;
            }
            Sprite artwork = sprites[(int)(hash % (uint)sprites.Length)];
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
            gate.ArtworkVisual = visual.transform;
            gate.ArtworkSprite = artwork;
        }

        private GalaxyChunkPrototype.Body pendingInteractionBody;
        private bool pendingStationDock;
        private GalaxyChunkPrototype.Body dockedStation;
        private const float StationDockRange = 50f;

        private void RequestObjectInteraction(GalaxyChunkPrototype.Body target)
        {
            if (target == null || jumpTransitActive) return;
            bool isGate = jumpBridgePairs.ContainsKey(target);
            bool isStation = target.Kind == GalaxyChunkPrototype.BodyKind.Station;
            if (!isGate && !isStation) return;
            pendingInteractionBody = target;
            pendingStationDock = isStation;
            dockedStation = null;
            selectedNavigationBody = target;
            if (Vector3.Distance(ship.position, target.Position) <=
                (isGate ? JumpBridgeActivationRange : StationDockRange))
            {
                CompletePendingInteraction();
                return;
            }
            // Use the existing cross-system routing for distant map selections.
            if (galaxy.Stars.Count > 0 && galacticAutopilot &&
                galacticDestination != null)
                galacticAutopilot = false;
            SelectNavigationBody(target, true);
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
                dockedStation = target;
                autopilotActive = false;
                velocity = Vector3.zero;
                Debug.Log("UniCom: arrived at " + target.Name +
                    ". Station services and docking UI are not implemented yet.");
            }
            else
            {
                selectedNavigationBody = target;
                ActivateSelectedJumpBridge();
            }
        }

        private void UpdatePendingObjectInteraction()
        {
            if (pendingInteractionBody == null || jumpTransitActive || ship == null) return;
            if (autopilotDestination != pendingInteractionBody ||
                (!autopilotActive && Vector3.Distance(ship.position,
                    pendingInteractionBody.Position) >
                    (pendingStationDock ? StationDockRange : JumpBridgeActivationRange)))
            {
                pendingInteractionBody = null;
                pendingStationDock = false;
                return;
            }
            if (Vector3.Distance(ship.position, pendingInteractionBody.Position) <=
                (pendingStationDock ? StationDockRange : JumpBridgeActivationRange))
                CompletePendingInteraction();
        }

        private bool SelectedJumpBridgeInRange =>
            !jumpTransitActive && selectedNavigationBody != null &&
            jumpBridgePairs.ContainsKey(selectedNavigationBody) &&
            Vector3.Distance(ship.position, selectedNavigationBody.Position) <= JumpBridgeActivationRange;

        private void ActivateSelectedJumpBridge()
        {
            if (!SelectedJumpBridgeInRange) return;
            jumpTransitDestination = jumpBridgePairs[selectedNavigationBody];
            jumpTransitHeading = galaxy.Stars[jumpTransitDestination.SystemIndex].Position -
                galaxy.Stars[selectedNavigationBody.SystemIndex].Position;
            jumpTransitHeading.y = 0f;
            if (jumpTransitHeading.sqrMagnitude < 1f) return;
            jumpTransitHeading.Normalize();
            DisengageRelativisticDrive();
            autopilotActive = false;
            autoSpeedDeparturePending = false;
            autopilotFinalApproach = false;
            velocity = Vector3.zero;
            angularVelocity = 0f;
            jumpTransitTimer = JumpBridgeTransitSeconds;
            jumpTransitActive = true;
            if (jumpTransitEffect == null)
            {
                var effect = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                effect.name = "Jump Transit Energy";
                effect.transform.SetParent(ship, false);
                effect.transform.localPosition = new Vector3(0f, 0.6f, 0f);
                effect.transform.localScale = new Vector3(4f, 1f, 9f);
                effect.GetComponent<Renderer>().sharedMaterial =
                    MakeMaterial(new Color(0.30f, 0.85f, 1f, 0.75f), true);
                Object.Destroy(effect.GetComponent<Collider>());
                jumpTransitEffect = effect.transform;
            }
            jumpTransitEffect.gameObject.SetActive(true);
        }

        private void UpdateJumpTransit(float dt)
        {
            appliedConventionalThrust = false;
            velocity = Vector3.zero;
            angularVelocity = 0f;
            ship.rotation = Quaternion.RotateTowards(ship.rotation,
                Quaternion.LookRotation(jumpTransitHeading, Vector3.up), 720f * dt);
            jumpTransitTimer -= dt;
            if (jumpTransitEffect != null)
            {
                float progress = 1f - Mathf.Clamp01(jumpTransitTimer / JumpBridgeTransitSeconds);
                jumpTransitEffect.localScale = new Vector3(4f, 1f,
                    Mathf.Lerp(9f, 80f, Mathf.Sin(progress * Mathf.PI)));
            }
            if (jumpTransitTimer > 0f) return;
            // Emerge on the system-facing side of the receiving bridge,
            // away from its structure and outside planetary gravity wells.
            Vector3 arrival = jumpTransitDestination.Position +
                jumpTransitHeading * JumpBridgeArrivalOffset;
            ship.position = arrival;
            ship.rotation = Quaternion.LookRotation(jumpTransitHeading, Vector3.up);
            selectedNavigationBody = jumpTransitDestination;
            autopilotDestination = null;
            autopilotPointValid = false;
            navigationRoute.Clear();
            jumpTransitActive = false;
            jumpTransitDestination = null;
            if (jumpTransitEffect != null) jumpTransitEffect.gameObject.SetActive(false);
            ResumeGalacticAutopilotAfterJump();
            foreach (var trail in contrails)
                if (trail != null) trail.Clear();
        }
    }
}
