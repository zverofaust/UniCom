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

            Ray ray = viewCamera.ScreenPointToRay(mouse.position.ReadValue());
            var plane = new Plane(Vector3.up, ship.position);
            if (!plane.Raycast(ray, out float distance))
            {
                hoveredArc = -1;
                return;
            }
            Vector3 offset = ray.GetPoint(distance) - ship.position;
            offset.y = 0f;
            if (offset.sqrMagnitude < 1f) { hoveredArc = -1; return; }
            Vector3 local = ship.InverseTransformDirection(offset);
            float angle = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            hoveredArc = angle >= -45f && angle < 45f ? 0
                : angle >= 45f && angle < 135f ? 1
                : angle >= 135f || angle < -135f ? 2 : 3;
            for (int i = 0; i < arcSectors.Length; i++)
                arcMaterials[i].color = new Color(0.19f, 0.55f, 0.72f, hoveredArc == i ? 0.025f : 0f);
        }

        private static Mesh CreateSectorMesh(float radius, float centerDegrees)
        {
            const int segments = 24;
            var vertices = new Vector3[segments + 2];
            var triangles = new int[segments * 3];
            vertices[0] = new Vector3(0f, 0.06f, 0f);
            for (int i = 0; i <= segments; i++)
            {
                float angle = (centerDegrees - 45f + i * 90f / segments) * Mathf.Deg2Rad;
                vertices[i + 1] = new Vector3(Mathf.Sin(angle) * radius, 0.06f, Mathf.Cos(angle) * radius);
                if (i == segments) continue;
                int t = i * 3;
                triangles[t] = 0;
                triangles[t + 1] = i + 1;
                triangles[t + 2] = i + 2;
            }
            var mesh = new Mesh { name = "90 degree fire arc" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        private void CreateFireArcOverlay()
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            arcMaterials = new Material[4];
            string[] names = { "Front", "Right", "Rear", "Left" };
            for (int i = 0; i < 4; i++)
            {
                var sector = new GameObject(names[i] + " firing quadrant");
                sector.transform.SetParent(ship, false);
                sector.AddComponent<MeshFilter>().sharedMesh = CreateSectorMesh(arcRadius, i * 90f);
                var renderer = sector.AddComponent<MeshRenderer>();
                arcMaterials[i] = new Material(shader);
                arcMaterials[i].color = new Color(0.19f, 0.55f, 0.72f, 0f);
                renderer.sharedMaterial = arcMaterials[i];
                arcSectors[i] = renderer;
            }

            var lineMaterial = MakeMaterial(new Color(0.70f, 0.72f, 0.75f, 0.48f), true);
            for (int i = 0; i < 4; i++)
            {
                float angle = (45f + 90f * i) * Mathf.Deg2Rad;
                var lineObject = new GameObject("Fire arc diagonal " + i);
                lineObject.transform.SetParent(ship, false);
                var line = lineObject.AddComponent<LineRenderer>();
                line.sharedMaterial = lineMaterial;
                line.useWorldSpace = false;
                line.startWidth = line.endWidth = 0.055f;
                line.positionCount = 2;
                line.SetPosition(0, new Vector3(Mathf.Sin(angle) * 3.5f, 0.09f, Mathf.Cos(angle) * 3.5f));
                line.SetPosition(1, new Vector3(Mathf.Sin(angle) * arcRadius, 0.09f, Mathf.Cos(angle) * arcRadius));
            }
            for (int ring = 1; ring <= 3; ring++)
            {
                var ringObject = new GameObject("Fire arc range ring " + ring);
                ringObject.transform.SetParent(ship, false);
                var line = ringObject.AddComponent<LineRenderer>();
                line.sharedMaterial = lineMaterial;
                line.useWorldSpace = false;
                line.loop = true;
                line.startWidth = line.endWidth = 0.035f;
                line.positionCount = 96;
                float radius = arcRadius * ring / 3f;
                for (int i = 0; i < 96; i++)
                {
                    float angle = i * Mathf.PI * 2f / 96f;
                    line.SetPosition(i, new Vector3(Mathf.Sin(angle) * radius, 0.085f, Mathf.Cos(angle) * radius));
                }
            }

            radarPixel = new Texture2D(1, 1);
            radarPixel.SetPixel(0, 0, Color.white);
            radarPixel.Apply();
        }

        private void PositionCamera(bool instant)
        {
            // The old 75-unit overhead offset placed objects below the ship
            // behind the camera at medium zoom. Move the camera back along its
            // view axis while preserving the ship at the viewport centre.
            Vector3 target = ship.position - viewCamera.transform.forward * 1200f;
            // Hard lock to the ship. A smoothed camera falls hundreds of units behind
            // at relativistic speeds and introduces Update/FixedUpdate jitter.
            viewCamera.transform.position = target;
        }


    }
}
