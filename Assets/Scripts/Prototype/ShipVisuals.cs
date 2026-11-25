using UnityEngine;
using UnityEngine.InputSystem;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private Transform ship;
        private readonly Transform[] exhaustFlames = new Transform[4];
        private readonly TrailRenderer[] contrails = new TrailRenderer[2];
        private Transform warpBubble;
        private Mesh warpBubbleMesh;
        private Vector3[] warpVertices;
        private const int WarpSegments = 64;
        [Header("Movement visualization")]
        [SerializeField, Min(0.1f)] private float contrailLifetime = 1.8f;
        [SerializeField, Min(0.1f)] private float mainFlameLength = 3.2f;
        [SerializeField, Min(0.01f)] private float auxiliaryFlameLength = 1.4f;
        private void CreateShip()
        {
            var root = new GameObject("Player Ship");
            root.transform.SetParent(transform);
            ship = root.transform;
            ship.position = Vector3.zero;

            // 2D sprites are drawn on the XZ flight plane. Original PNG +Y points to local +Z.
            var visual = new GameObject("Ship Sprite");
            visual.transform.SetParent(ship, false);
            visual.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            visual.transform.localRotation = Quaternion.Euler(-90f, 0f, 180f);
            var renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = 20;
            var controller = root.AddComponent<ShipSpriteRuntime>();
            controller.Initialize(this, renderer);

        }

        private static Mesh CreateFlameMesh()
        {
            var vertices = new System.Collections.Generic.List<Vector3>();
            var colors = new System.Collections.Generic.List<Color>();
            var triangles = new System.Collections.Generic.List<int>();
            Color[] palette =
            {
                new Color(1f, 0.34f, 0.04f),  // orange outer flame
                new Color(1f, 0.78f, 0.10f),  // yellow middle
                new Color(1f, 0.97f, 0.80f)   // white-hot core
            };
            float[] widths = { 0.52f, 0.34f, 0.17f };
            float[] lengths = { 1f, 0.82f, 0.59f };

            for (int layer = 0; layer < 3; layer++)
            {
                int start = vertices.Count;
                float w = widths[layer];
                float length = lengths[layer];
                float height = layer * 0.008f;
                // Local +Z is the exhaust direction. A pointed oval/teardrop silhouette.
                vertices.Add(new Vector3(-w * 0.55f, height, 0f));
                vertices.Add(new Vector3(w * 0.55f, height, 0f));
                vertices.Add(new Vector3(w, height, length * 0.30f));
                vertices.Add(new Vector3(0f, height, length));
                vertices.Add(new Vector3(-w, height, length * 0.30f));
                for (int j = 0; j < 5; j++) colors.Add(palette[layer]);
                for (int j = 1; j < 4; j++)
                {
                    triangles.Add(start);
                    triangles.Add(start + j + 1);
                    triangles.Add(start + j);
                }
            }

            var mesh = new Mesh { name = "Three-tone exhaust flame" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private void CreateMovementVisuals()
        {
            var flameMesh = CreateFlameMesh();
            Shader flameShader = Shader.Find("Sprites/Default");
            if (flameShader == null) flameShader = Shader.Find("Universal Render Pipeline/Unlit");
            var flameMaterial = new Material(flameShader);
            if (flameMaterial.HasProperty("_BaseColor"))
                flameMaterial.SetColor("_BaseColor", Color.white);

            // Rear main engine, port and starboard maneuvering jets, and nose reverse jet.
            // Each emitter's local +Z points outward, opposite its associated thrust.
            Vector3[] positions =
            {
                new Vector3(0f, 0.45f, -2.65f),
                new Vector3(-2.55f, 0.45f, -1f),
                new Vector3(2.55f, 0.45f, -1f),
                new Vector3(0f, 0.45f, 2.45f)
            };
            float[] headings = { 180f, -90f, 90f, 0f };
            string[] names = { "Main forward engine", "Port maneuvering jet", "Starboard maneuvering jet", "Reverse nose jet" };
            for (int i = 0; i < exhaustFlames.Length; i++)
            {
                var flame = new GameObject(names[i]);
                flame.transform.SetParent(ship, false);
                flame.transform.localPosition = positions[i];
                flame.transform.localRotation = Quaternion.Euler(0f, headings[i], 0f);
                flame.AddComponent<MeshFilter>().sharedMesh = flameMesh;
                flame.AddComponent<MeshRenderer>().sharedMaterial = flameMaterial;
                exhaustFlames[i] = flame.transform;
                flame.SetActive(false);
            }

            Shader trailShader = Shader.Find("Sprites/Default");
            if (trailShader == null) trailShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var trailMaterial = new Material(trailShader);
            for (int wing = 0; wing < 2; wing++)
            {
                float side = wing == 0 ? -1f : 1f;
                var emitter = new GameObject(wing == 0 ? "Port smoke emitter" : "Starboard smoke emitter");
                emitter.transform.SetParent(ship, false);
                emitter.transform.localPosition = new Vector3(side * 2.5f, 0.35f, -1f);
                var trail = emitter.AddComponent<TrailRenderer>();
                trail.sharedMaterial = trailMaterial;
                trail.time = contrailLifetime;
                trail.minVertexDistance = 0.12f;
                trail.startWidth = 0.42f;
                trail.endWidth = 0.02f;
                trail.alignment = LineAlignment.View;
                trail.emitting = false;
                var gradient = new Gradient();
                gradient.SetKeys(
                    new[] {
                        new GradientColorKey(new Color(0.54f, 0.54f, 0.53f), 0f),
                        new GradientColorKey(new Color(0.27f, 0.28f, 0.29f), 1f)
                    },
                    new[] {
                        new GradientAlphaKey(0.45f, 0f),
                        new GradientAlphaKey(0.27f, 0.35f),
                        new GradientAlphaKey(0f, 1f)
                    });
                trail.colorGradient = gradient;
                contrails[wing] = trail;
            }
            CreateWarpBubble();
        }

        private void CreateWarpBubble()
        {
            // Flat translucent envelope in the flight plane, with a rounded forward
            // cap and a long trailing tail. Its shape is updated without allocations.
            warpVertices = new Vector3[(WarpSegments + 1) * 2];
            var triangles = new int[WarpSegments * 6];
            for (int i = 0; i < WarpSegments; i++)
            {
                int t = i * 6;
                int a = i * 2;
                triangles[t] = a;
                triangles[t + 1] = a + 1;
                triangles[t + 2] = a + 2;
                triangles[t + 3] = a + 1;
                triangles[t + 4] = a + 3;
                triangles[t + 5] = a + 2;
            }
            warpBubbleMesh = new Mesh { name = "Relativistic warp envelope" };
            warpBubbleMesh.MarkDynamic();
            warpBubbleMesh.vertices = warpVertices;
            warpBubbleMesh.triangles = triangles;
            var bubble = new GameObject("Relativistic warp bubble");
            bubble.transform.SetParent(ship, false);
            warpBubble = bubble.transform;
            var filter = bubble.AddComponent<MeshFilter>();
            filter.sharedMesh = warpBubbleMesh;
            var renderer = bubble.AddComponent<MeshRenderer>();
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            var material = new Material(shader);
            material.color = new Color(0.20f, 0.62f, 0.85f, 0.15f);
            renderer.sharedMaterial = material;
            bubble.SetActive(false);
        }

        private void UpdateWarpBubble()
        {
            if (!relativisticDriveEngaged)
            {
                warpBubble.gameObject.SetActive(false);
                return;
            }
            warpBubble.gameObject.SetActive(true);
            float fraction = Mathf.Clamp01(relativisticSpeed / (maxSpeed * 25f));
            // Fit the envelope to the selected ship's displayed sprite dimensions.
            // The art can be HD without affecting its physical world-space size.
            float hullLength = activeShipDefinition != null ?
                activeShipDefinition.visualLength : 5f;
            float hullWidth = hullLength * 0.7f;
            var spriteRuntime = ship.GetComponentInChildren<ShipSpriteRuntime>();
            if (spriteRuntime != null)
            {
                var spriteRenderer = spriteRuntime.GetComponentInChildren<SpriteRenderer>();
                if (spriteRenderer != null && spriteRenderer.sprite != null)
                {
                    Vector2 bounds = spriteRenderer.sprite.bounds.size;
                    float scale = spriteRenderer.transform.localScale.x;
                    hullWidth = Mathf.Max(1f, bounds.x * scale);
                }
            }
            float halfWidth = Mathf.Max(hullWidth * 0.65f, 2.15f);
            float width = halfWidth + Mathf.Lerp(0.8f, 2.7f, fraction);
            float front = Mathf.Max(5f, hullLength * 0.7f);
            float rear = -Mathf.Max(hullLength * 1.1f + 4f,
                Mathf.Lerp(8f, 55f, fraction));
            // A closed, softly tapered oblong: ship sits near the forward cap.
            for (int i = 0; i <= WarpSegments; i++)
            {
                float t = i / (float)WarpSegments;
                float z = Mathf.Lerp(front, rear, t);
                float radius = width * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * Mathf.PI)), 0.65f);
                int v = i * 2;
                warpVertices[v] = new Vector3(-radius, 0.95f, z);
                warpVertices[v + 1] = new Vector3(radius, 0.95f, z);
            }
            warpBubbleMesh.vertices = warpVertices;
            warpBubbleMesh.RecalculateBounds();
        }

        private void UpdateMovementVisuals()
        {
            // Engine flames show ACTIVE thrust, not velocity. They remain attached
            // to the hull and point opposite the corresponding acceleration.
            bool[] active =
            {
                appliedForwardThrust > 0f && appliedConventionalThrust && !relativisticDriveEngaged,
                appliedLateralThrust > 0f && appliedConventionalThrust && !relativisticDriveEngaged, // strafe right -> exhaust to port
                appliedLateralThrust < 0f && appliedConventionalThrust && !relativisticDriveEngaged, // strafe left -> exhaust to starboard
                appliedForwardThrust < 0f && appliedConventionalThrust && !relativisticDriveEngaged
            };
            for (int i = 0; i < exhaustFlames.Length; i++)
            {
                Transform flame = exhaustFlames[i];
                flame.gameObject.SetActive(active[i]);
                if (!active[i]) continue;
                float length = i == 0 ? mainFlameLength : auxiliaryFlameLength;
                flame.localScale = new Vector3(1f, 1f, length);
            }

            bool moving = velocity.sqrMagnitude > 0.0625f && !relativisticDriveEngaged;
            foreach (var trail in contrails)
            {
                trail.time = contrailLifetime;
                if (relativisticDriveEngaged) trail.Clear();
                trail.emitting = moving;
            }
            UpdateWarpBubble();
        }

    }
}
