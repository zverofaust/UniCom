using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private const float JumpBridgeBoundaryInset = 1500f;
        private const float MinimumBridgeSeparation = 500f;
        private const float JumpBridgeActivationRange = 1000f;
        private const float JumpBridgeArrivalOffset = 450f;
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
            // Distinctive paired cyan pylons surrounding a luminous central disc.
            var root = new GameObject(gate.Name + " Structure");
            root.transform.SetParent(transform);
            root.transform.position = gate.Position;
            root.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            Material shell = MakeMaterial(new Color(0.16f, 0.42f, 0.53f), true);
            Material glow = MakeMaterial(new Color(0.24f, 0.88f, 1f), true);
            for (int side = -1; side <= 1; side += 2)
            {
                var pylon = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pylon.name = "Jump Bridge Pylon";
                pylon.transform.SetParent(root.transform, false);
                pylon.transform.localPosition = new Vector3(side * 48f, 8f, 0f);
                pylon.transform.localScale = new Vector3(12f, 16f, 16f);
                pylon.GetComponent<Renderer>().sharedMaterial = shell;
                Object.Destroy(pylon.GetComponent<Collider>());
                var beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                beacon.name = "Bridge Beacon";
                beacon.transform.SetParent(root.transform, false);
                beacon.transform.localPosition = new Vector3(side * 48f, 19f, 0f);
                beacon.transform.localScale = Vector3.one * 12f;
                beacon.GetComponent<Renderer>().sharedMaterial = glow;
                Object.Destroy(beacon.GetComponent<Collider>());
            }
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
