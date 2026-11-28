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
        [SerializeField, Min(1f)] private float zoomStep = 5f;
        [SerializeField, Min(5f)] private float arcRadius = 28f;
        [SerializeField, Min(25f)] private float sensorRange = 1500f;
        private readonly MeshRenderer[] arcSectors = new MeshRenderer[4];
        private Material[] arcMaterials;
        private int hoveredArc = -1;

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
            if(UnifiedFlight&&viewCamera.orthographic)target-=viewCamera.transform.up*(viewCamera.orthographicSize*HudHeight/Mathf.Max(1,Screen.height));
            viewCamera.transform.position = target;
        }


    }
}
