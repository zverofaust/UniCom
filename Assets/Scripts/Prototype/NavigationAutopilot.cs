using UnityEngine;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private GalaxyChunkPrototype.Body selectedNavigationBody;
        private bool autopilotActive;

        private void SelectNavigationBody(GalaxyChunkPrototype.Body body, bool navigate)
        {
            selectedNavigationBody = body;
            if (navigate && body != null) autopilotActive = true;
        }

        private void UpdateAutopilotInputs(float dt)
        {
            if (!autopilotActive || selectedNavigationBody == null) return;
            Vector3 delta = selectedNavigationBody.Position - ship.position;
            delta.y = 0f;
            float distance = delta.magnitude;
            // Celestial surfaces are not traversable: approach the near-side perimeter.
            float arrivalDistance = selectedNavigationBody.Radius + 18f;
            float remaining = Mathf.Max(0f, distance - arrivalDistance);
            if (remaining < 4f && velocity.magnitude < 2f && !relativisticDriveEngaged)
            {
                autopilotActive = false;
                forwardInput = lateralInput = rotationInput = 0f;
                brakeInput = true;
                return;
            }
            if (distance < 0.001f) return;
            float angle = Vector3.SignedAngle(ship.forward, delta.normalized, Vector3.up);
            float turnScale = relativisticDriveEngaged ? relativisticTurnMultiplier : 1f;
            float effectiveAngularAcceleration = Mathf.Max(0.1f, angularAcceleration * turnScale);
            float stoppingAngle = angularVelocity * angularVelocity / (2f * effectiveAngularAcceleration);
            float desiredTurn = Mathf.Abs(angle) > stoppingAngle + 1.5f ? Mathf.Sign(angle)
                : Mathf.Abs(angularVelocity) > 0.5f ? -Mathf.Sign(angularVelocity) : 0f;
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
            if (remaining <= stoppingDistance + 18f)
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
                brakeInput = false;
            }
        }
    }
}
