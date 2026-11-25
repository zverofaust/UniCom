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
        private Sprite[] warpFrames;
        private float warpFrameTime;
        private float warpBubbleFade;
        private const float WarpBubbleFadeSeconds = 0.5f;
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
            var textures = Resources.LoadAll<Texture2D>("FX/WarpFrames");
            System.Array.Sort(textures, (a,b) => string.CompareOrdinal(a.name,b.name));
            var texture = textures.Length > 0 ? textures[0] : Resources.Load<Texture2D>("FX/Warp_Bubble");
            if (texture == null)
            {
                Debug.LogWarning("UniCom: missing Resources/FX/Warp_Bubble.png");
                return;
            }
            var bubble = new GameObject("Relativistic warp bubble");
            bubble.transform.SetParent(ship, false);
            warpBubble = bubble.transform;
            // Source image points right (+X); rotate that axis to ship forward (+Z).
            warpBubble.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.right);
            var renderer = bubble.AddComponent<SpriteRenderer>();
            renderer.sprite = Sprite.Create(texture, new Rect(0,0,texture.width,texture.height),
                new Vector2(0.68f,0.5f), 100f, 0, SpriteMeshType.FullRect);
            warpFrames = new Sprite[textures.Length];
            for (int i = 0; i < textures.Length; i++)
                warpFrames[i] = Sprite.Create(textures[i], new Rect(0,0,textures[i].width,textures[i].height),
                    new Vector2(0.68f,0.5f),100f,0,SpriteMeshType.FullRect);
            if (warpFrames.Length > 0) renderer.sprite = warpFrames[0];
            renderer.sortingOrder = 21;
            bubble.SetActive(false);
        }

        private void UpdateWarpBubble()
        {
            if (warpBubble == null) return;
            warpBubble.gameObject.SetActive(relativisticDriveEngaged);
            if (!relativisticDriveEngaged)
            {
                warpFrameTime = 0f;
                warpBubbleFade = 0f;
                return;
            }
            warpBubbleFade = Mathf.MoveTowards(warpBubbleFade, 1f, Time.deltaTime / WarpBubbleFadeSeconds);
            var bubbleRenderer = warpBubble.GetComponent<SpriteRenderer>();
            Color tint = bubbleRenderer.color;
            tint.a = Mathf.SmoothStep(0f, 1f, warpBubbleFade);
            bubbleRenderer.color = tint;
            if (warpFrames != null && warpFrames.Length > 0)
            {
                warpFrameTime = (warpFrameTime + Time.deltaTime) % (warpFrames.Length * 0.14f);
                warpBubble.GetComponent<SpriteRenderer>().sprite = warpFrames[Mathf.Min(warpFrames.Length-1, Mathf.FloorToInt(warpFrameTime / 0.14f))];
            }
            var hull = ship.Find("Ship Sprite");
            var renderer = hull != null ? hull.GetComponent<SpriteRenderer>() : null;
            float length = activeShipDefinition != null ? activeShipDefinition.visualLength : 5f;
            float width = length * 0.7f;
            if (renderer != null && renderer.sprite != null)
            {
                length = renderer.sprite.bounds.size.y * Mathf.Abs(hull.localScale.y);
                width = renderer.sprite.bounds.size.x * Mathf.Abs(hull.localScale.x);
            }
            // Fit the hull into the broad forward portion, not the tapered tail.
            // Reserve clearance for the hull corners and transparent margins of the animated art.
            // Width is an independent constraint, not merely a fraction of hull length.
            float longitudinal = length * 2.8f;
            float requiredWidth = width * 2.5f;
            float transverse = Mathf.Max(requiredWidth, longitudinal / 2f);
            // Grow the entire envelope if widening alone would distort the artwork.
            longitudinal = Mathf.Max(longitudinal, transverse * 1.8f);
            var effect = warpBubble.GetComponent<SpriteRenderer>().sprite;
            warpBubble.localPosition = new Vector3(0f,0.95f,0f);
            warpBubble.localScale = new Vector3(longitudinal / effect.bounds.size.x,
                transverse / effect.bounds.size.y,1f);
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
