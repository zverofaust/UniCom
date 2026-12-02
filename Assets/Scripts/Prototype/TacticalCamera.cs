using UnityEngine;
using UnityEngine.InputSystem;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private Camera viewCamera;
        [Header("Camera and tactical overlay")]
        [SerializeField, Range(25f, 75f)] private float initialZoom = 45f;
        [SerializeField, Range(15f, 35f)] private float minimumZoom = 25f;
        [SerializeField, Range(75f, 1000f)] private float maximumZoom = 375f;
        [SerializeField, Min(1f)] private float zoomStep = 6.25f;
        [SerializeField, Min(5f)] private float arcRadius = 28f;
        [SerializeField, Min(25f)] private float sensorRange = 1500f;
        private readonly MeshRenderer[] arcSectors = new MeshRenderer[4];
        private Material[] arcMaterials;
        private int hoveredArc = -1;
        private Vector2 combatCameraPan;
        private int combatCameraFrame = -1;
        // Fractions of the unobstructed viewport half-extents. The ship remains
        // visible even at maximum pan, and the limit scales with camera zoom.
        private const float CombatCameraPanLimit = .65f;
        // Outer 12.5% on each side; corners do not activate pan prematurely.
        private const float CombatCameraEdgeThreshold = .75f;
        private const float CombatCameraPanResponse = 10f;
        private const float CombatCameraReturnResponse = 14f;

        private void CreateCamera()
        {
            viewCamera = Camera.main;
            if (viewCamera == null)
            {
                var cameraObject = new GameObject("Prototype Camera");
                cameraObject.tag = "MainCamera";
                viewCamera = cameraObject.AddComponent<Camera>();
            }
            viewCamera.orthographic = true;
            viewCamera.orthographicSize = Mathf.Clamp(initialZoom, minimumZoom, maximumZoom);
            viewCamera.transform.rotation = Quaternion.Euler(65f, 0f, 0f);
            viewCamera.clearFlags = CameraClearFlags.SolidColor;
            viewCamera.backgroundColor = Color.black;
            viewCamera.nearClipPlane = 0.3f;
            viewCamera.farClipPlane = 5000f;
            PositionCamera(true);
        }

        // A flame is a single layered, three-tone tapered mesh in the horizontal plane.
        // Its broad base is at the nozzle; the tip points away from the thrust direction.


        private void ReadZoomAndArcHover()
        {
            var mouse = Mouse.current;
            if (mouse == null) { hoveredArc = -1; return; }

            float scroll = mouse.scroll.ReadValue().y;
            Vector2 pointer=mouse.position.ReadValue();
            Vector2 guiPointer=new Vector2(pointer.x,Screen.height-pointer.y);
            bool overWindow=injectFundsOpen||OverGlobalDevtools(guiPointer)||WindowBarRect().Contains(guiPointer);
            foreach(int id in windowOrder)
                if(WindowVisible(id)&&WindowRect(id).Contains(guiPointer)){overWindow=true;break;}
            if (!overWindow && !sensorExpanded && !starmapExpanded && Mathf.Abs(scroll) > 0.01f)
                viewCamera.orthographicSize = Mathf.Clamp(
                    viewCamera.orthographicSize - Mathf.Sign(scroll) * zoomStep,
                    minimumZoom, maximumZoom);

        }
        private void CreateFireArcOverlay()
        {
            radarPixel = new Texture2D(1,1);radarPixel.SetPixel(0,0,Color.white);radarPixel.Apply();
        }
        private void PositionCamera(bool instant)
        {
            // The old 75-unit overhead offset placed objects below the ship
            // behind the camera at medium zoom. Move the camera back along its
            // view axis while preserving the ship at the viewport centre.
            Vector3 target = ship.position - viewCamera.transform.forward * 1200f;
            // Hard lock to the ship. A smoothed camera falls hundreds of units behind
            // at relativistic speeds and introduces Update/FixedUpdate jitter.
            if(UnifiedFlight&&viewCamera.orthographic)target-=viewCamera.transform.up*(viewCamera.orthographicSize*(HudHeight-PlayerStatusTopInset)/Mathf.Max(1,Screen.height));
            // Smooth only the local look-ahead offset, never the ship-follow
            // position itself. This preserves the existing hard follow at speed.
            viewCamera.transform.position = target + UpdateCombatCameraPan();
        }

        private Vector3 UpdateCombatCameraPan()
        {
            // Mirror the existing directional weapon availability checks without
            // changing any combat, input, damage or criminal reporting logic.
            bool available = UnifiedFlight && viewCamera.orthographic &&
                Application.isFocused && !freecamActive && !stationManeuverActive &&
                !jumpTransitActive && !relativisticDriveEngaged &&
                !relativisticDriveCharging && !playerWrecked && !lifepodActive &&
                !hudEditing && !injectFundsOpen && directionalPlayer != null &&
                worldTraffic != null && droneDurability != null && !droneDurability.IsDestroyed;

            // Freecam bypasses PositionCamera in LateUpdate; discard an old offset
            // when normal camera updates resume.
            if (!available || combatCameraFrame < Time.frameCount - 1)
                combatCameraPan = Vector2.zero;
            bool newFrame = combatCameraFrame != Time.frameCount;
            combatCameraFrame = Time.frameCount;
            if (!available) return Vector3.zero;

            float height = Mathf.Max(1f, Screen.height);
            float width = Mathf.Max(1f, Screen.width);
            float playableTop=height-PlayerStatusTopInset;
            float playableHeight = Mathf.Max(1f, playableTop - HudHeight);
            var mouse = Mouse.current;
            bool aiming = DirectionalManual && mouse != null;
            Vector2 desired = Vector2.zero;
            if (aiming)
            {
                Vector2 pointer = mouse.position.ReadValue();
                Vector2 gui = new Vector2(pointer.x, height - pointer.y);
                // Do not introduce a new pan when the cursor is over HUD controls.
                // Hold the existing offset until the cursor returns to the world.
                if (pointer.x < 0f || pointer.x > width ||
                    pointer.y < HudHeight || pointer.y > playableTop ||
                    WeaponPointerOverHud(gui))
                    desired = combatCameraPan;
                else
                {
                    Vector2 normalized = new Vector2(
                        (pointer.x - width * .5f) / (width * .5f),
                        (pointer.y - (HudHeight + playableHeight * .5f)) / (playableHeight * .5f));
                    // Each axis starts independently at its corresponding viewport edge.
                    Vector2 edge=new Vector2(
                        Mathf.Sign(normalized.x)*Mathf.InverseLerp(CombatCameraEdgeThreshold,1f,Mathf.Abs(normalized.x)),
                        Mathf.Sign(normalized.y)*Mathf.InverseLerp(CombatCameraEdgeThreshold,1f,Mathf.Abs(normalized.y)));
                    desired=Vector2.ClampMagnitude(edge,1f)*CombatCameraPanLimit;
                }
            }

            if (newFrame)
            {
                float response = aiming ? CombatCameraPanResponse : CombatCameraReturnResponse;
                combatCameraPan = Vector2.Lerp(combatCameraPan, desired,
                    1f - Mathf.Exp(-response * Time.unscaledDeltaTime));
                if (desired==Vector2.zero && combatCameraPan.sqrMagnitude < .000001f)
                    combatCameraPan = Vector2.zero;
            }

            float halfHeight = viewCamera.orthographicSize;
            return viewCamera.transform.right * (combatCameraPan.x * halfHeight * viewCamera.aspect) +
                viewCamera.transform.up * (combatCameraPan.y * halfHeight * playableHeight / height);
        }


    }
}
