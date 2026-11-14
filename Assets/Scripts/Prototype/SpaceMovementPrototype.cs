using UnityEngine;
using UnityEngine.InputSystem;

namespace UniCom.Prototype
{
    /// <summary>Self-contained first playable movement test. Loads into the template scene without manual setup.</summary>
    public sealed class SpaceMovementPrototype : MonoBehaviour
    {
        [Header("Translation (world units / second²)")]
        [SerializeField, Min(0f)] private float forwardAcceleration = 22f;
        [SerializeField, Min(0f)] private float reverseAcceleration = 11f;
        [SerializeField, Min(0f)] private float lateralAcceleration = 11f;
        [SerializeField, Min(0.1f)] private float maxSpeed = 45f;
        [SerializeField, Min(0f)] private float assistedBraking = 10f;
        [SerializeField, Min(0f)] private float emergencyBraking = 35f;

        [Header("Rotation")]
        [SerializeField, Min(0f)] private float angularAcceleration = 260f;
        [SerializeField, Min(1f)] private float maxAngularSpeed = 135f;
        [SerializeField, Min(0f)] private float angularBraking = 360f;

        [Header("Camera and tactical overlay")]
        [SerializeField, Range(25f, 75f)] private float initialZoom = 45f;
        [SerializeField, Range(15f, 35f)] private float minimumZoom = 25f;
        [SerializeField, Range(55f, 100f)] private float maximumZoom = 75f;
        [SerializeField, Min(1f)] private float zoomStep = 5f;
        [SerializeField, Min(5f)] private float arcRadius = 28f;
        [SerializeField, Min(25f)] private float sensorRange = 200f;
        private readonly MeshRenderer[] arcSectors = new MeshRenderer[4];
        private Material[] arcMaterials;
        private int hoveredArc = -1;
        private Texture2D radarPixel;
        private Transform ship;
        private Camera viewCamera;
        private readonly Transform[] exhaustFlames = new Transform[4];
        private readonly TrailRenderer[] contrails = new TrailRenderer[2];
        [Header("Movement visualization")]
        [SerializeField, Min(0.1f)] private float contrailLifetime = 1.8f;
        [SerializeField, Min(0.1f)] private float mainFlameLength = 3.2f;
        [SerializeField, Min(0.01f)] private float auxiliaryFlameLength = 1.4f;
        private Vector3 velocity;
        private float angularVelocity;
        private float forwardInput;
        private float lateralInput;
        private float rotationInput;
        private bool brakeInput;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            if (FindFirstObjectByType<SpaceMovementPrototype>() != null) return;
            var root = new GameObject("UniCom Prototype");
            root.AddComponent<SpaceMovementPrototype>();
        }

        private void Awake()
        {
            CreateArena();
            CreateStarfield();
            CreateShip();
            CreateCamera();
            CreateMovementVisuals();
            CreateFireArcOverlay();
        }

        private static Material MakeMaterial(Color color, bool unlit = false)
        {
            Shader shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            var material = new Material(shader);
            material.color = color;
            return material;
        }

        private void CreateArena()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Black Groundplate (2000 x 2000)";
            ground.transform.SetParent(transform);
            ground.transform.position = new Vector3(0f, -0.55f, 0f);
            ground.transform.localScale = new Vector3(2000f, 1f, 2000f);
            ground.GetComponent<Renderer>().sharedMaterial = MakeMaterial(Color.black, true);

            // Sparse reference markers make motion and scale readable against the black field.
            var markerMaterial = MakeMaterial(new Color(0.12f, 0.20f, 0.26f), true);
            for (int x = -4; x <= 4; x++)
            {
                for (int z = -4; z <= 4; z++)
                {
                    if (x == 0 && z == 0) continue;
                    var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    marker.name = "Navigation marker";
                    marker.transform.SetParent(transform);
                    marker.transform.position = new Vector3(x * 80f, -0.025f, z * 80f);
                    marker.transform.localScale = new Vector3(1.2f, 0.05f, 1.2f);
                    marker.GetComponent<Renderer>().sharedMaterial = markerMaterial;
                    Destroy(marker.GetComponent<Collider>());
                }
            }
        }

        private void CreateStarfield()
        {
            // A fixed, deterministic scattering of small ground-plane dots provides
            // visual parallax as the camera follows the ship. One mesh, one material.
            const int dotCount = 420;
            const float fieldHalfExtent = 975f;
            var random = new System.Random(20261114);
            var vertices = new Vector3[dotCount * 4];
            var triangles = new int[dotCount * 6];
            var colors = new Color[dotCount * 4];

            for (int i = 0; i < dotCount; i++)
            {
                float x = (float)(random.NextDouble() * 2.0 - 1.0) * fieldHalfExtent;
                float z = (float)(random.NextDouble() * 2.0 - 1.0) * fieldHalfExtent;
                float halfSize = Mathf.Lerp(0.12f, 0.38f, (float)random.NextDouble());
                float brightness = Mathf.Lerp(0.20f, 0.48f, (float)random.NextDouble());
                var color = new Color(brightness * 0.78f, brightness * 0.90f, brightness, 1f);
                int v = i * 4;
                int t = i * 6;
                vertices[v] = new Vector3(x - halfSize, 0.005f, z - halfSize);
                vertices[v + 1] = new Vector3(x - halfSize, 0.005f, z + halfSize);
                vertices[v + 2] = new Vector3(x + halfSize, 0.005f, z + halfSize);
                vertices[v + 3] = new Vector3(x + halfSize, 0.005f, z - halfSize);
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
                for (int j = 0; j < 4; j++) colors[v + j] = color;
            }

            var mesh = new Mesh { name = "Sparse starfield dots" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.colors = colors;
            mesh.RecalculateBounds();

            var starfield = new GameObject("Sparse starfield");
            starfield.transform.SetParent(transform);
            starfield.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = starfield.AddComponent<MeshRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var material = new Material(shader);
            material.SetColor("_BaseColor", Color.white);
            material.EnableKeyword("_VERTEX_COLOR");
            renderer.sharedMaterial = material;
        }

        private void CreateShip()
        {
            var root = new GameObject("Player Ship");
            root.transform.SetParent(transform);
            ship = root.transform;
            ship.position = Vector3.zero;

            var hull = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hull.name = "Hull";
            hull.transform.SetParent(ship);
            hull.transform.localPosition = new Vector3(0f, 0.5f, -0.5f);
            hull.transform.localScale = new Vector3(2.4f, 0.65f, 4f);
            hull.GetComponent<Renderer>().sharedMaterial = MakeMaterial(new Color(0.55f, 0.68f, 0.78f));

            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "Forward indicator (+Z)";
            nose.transform.SetParent(ship);
            nose.transform.localPosition = new Vector3(0f, 0.5f, 1.75f);
            nose.transform.localScale = new Vector3(0.9f, 0.7f, 1.2f);
            nose.GetComponent<Renderer>().sharedMaterial = MakeMaterial(new Color(0.15f, 0.85f, 1f));

            foreach (var side in new[] { -1f, 1f })
            {
                var wing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wing.name = "Wing";
                wing.transform.SetParent(ship);
                wing.transform.localPosition = new Vector3(side * 1.75f, 0.35f, -1f);
                wing.transform.localScale = new Vector3(1.6f, 0.25f, 1.6f);
                wing.GetComponent<Renderer>().sharedMaterial = MakeMaterial(new Color(0.25f, 0.40f, 0.52f));
            }
        }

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
            viewCamera.farClipPlane = 1500f;
            PositionCamera(true);
        }

        // A flame is a single layered, three-tone tapered mesh in the horizontal plane.
        // Its broad base is at the nozzle; the tip points away from the thrust direction.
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
        }

        private void Update()
        {
            ReadControls();
            ReadZoomAndArcHover();
            PositionCamera(false);
            UpdateMovementVisuals();
        }

        private void ReadZoomAndArcHover()
        {
            var mouse = Mouse.current;
            if (mouse == null) { hoveredArc = -1; return; }

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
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
                arcMaterials[i].color = new Color(0.19f, 0.55f, 0.72f, hoveredArc == i ? 0.16f : 0.025f);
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
                arcMaterials[i].color = new Color(0.19f, 0.55f, 0.72f, 0.025f);
                renderer.sharedMaterial = arcMaterials[i];
                arcSectors[i] = renderer;
            }

            var lineMaterial = MakeMaterial(new Color(0.13f, 0.36f, 0.46f, 0.48f), true);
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

        private void DrawRadarLine(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, radarPixel);
            GUI.color = previous;
        }

        private void DrawSensorWindow()
        {
            const float width = 220f;
            const float height = 258f;
            var panel = new Rect(Screen.width - width - 14f, Screen.height - height - 14f, width, height);
            GUI.Box(panel, "SENSORS  |  LOCAL");
            var radar = new Rect(panel.x + 16f, panel.y + 28f, 188f, 188f);
            GUI.Box(radar, GUIContent.none);
            float cx = radar.center.x;
            float cy = radar.center.y;
            Color grid = new Color(0.20f, 0.58f, 0.63f, 0.24f);
            DrawRadarLine(new Rect(cx - 0.5f, radar.y + 3f, 1f, radar.height - 6f), grid);
            DrawRadarLine(new Rect(radar.x + 3f, cy - 0.5f, radar.width - 6f, 1f), grid);
            for (int i = 1; i <= 3; i++)
            {
                float r = 88f * i / 3f;
                // Thin segmented concentric rings, drawn with inexpensive GUI rectangles.
                for (int segment = 0; segment < 48; segment++)
                {
                    float angle = segment * Mathf.PI * 2f / 48f;
                    float px = cx + Mathf.Cos(angle) * r;
                    float py = cy + Mathf.Sin(angle) * r;
                    DrawRadarLine(new Rect(px, py, 2f, 2f), grid);
                }
            }
            // North-up tactical display; player position is fixed at the center.
            DrawRadarLine(new Rect(cx - 3f, cy - 3f, 6f, 6f), new Color(0.35f, 0.92f, 1f, 1f));
            GUI.Label(new Rect(panel.x + 14f, panel.y + 219f, width - 24f, 18f),
                "Range: " + sensorRange.ToString("0") + " u   Contacts: 0");
            GUI.Label(new Rect(panel.x + 14f, panel.y + 237f, width - 24f, 18f), "No sensor contacts");
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;

            // Translation is in the ship's local frame, but velocity persists in world space.
            Vector3 thrust = ship.forward * (forwardInput >= 0f
                ? forwardInput * forwardAcceleration
                : forwardInput * reverseAcceleration);
            thrust += ship.right * lateralInput * lateralAcceleration;

            if (brakeInput)
            {
                velocity = Vector3.MoveTowards(velocity, Vector3.zero, emergencyBraking * dt);
            }
            else
            {
                // Assisted braking remains active when a thruster opposes existing motion.
                // Brake first so counter-thrust and assistance add together; once the
                // axis stops, the same thruster accelerates freely in its new direction.
                Vector3 localVelocity = ship.InverseTransformDirection(velocity);
                if (Mathf.Abs(localVelocity.x) > 0f &&
                    (Mathf.Abs(lateralInput) < 0.01f || localVelocity.x * lateralInput < 0f))
                    localVelocity.x = Mathf.MoveTowards(localVelocity.x, 0f, assistedBraking * dt);
                if (Mathf.Abs(localVelocity.z) > 0f &&
                    (Mathf.Abs(forwardInput) < 0.01f || localVelocity.z * forwardInput < 0f))
                    localVelocity.z = Mathf.MoveTowards(localVelocity.z, 0f, assistedBraking * dt);
                velocity = ship.TransformDirection(localVelocity);
                velocity += thrust * dt;
            }

            velocity.y = 0f;
            velocity = Vector3.ClampMagnitude(velocity, maxSpeed);
            ship.position += velocity * dt;

            if (Mathf.Abs(rotationInput) > 0.01f)
                angularVelocity = Mathf.MoveTowards(angularVelocity,
                    rotationInput * maxAngularSpeed, angularAcceleration * dt);
            else
                angularVelocity = Mathf.MoveTowards(angularVelocity, 0f, angularBraking * dt);

            ship.Rotate(Vector3.up, angularVelocity * dt, Space.World);
        }

        private void ReadControls()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                forwardInput = lateralInput = rotationInput = 0f;
                brakeInput = false;
                return;
            }

            forwardInput = (keyboard.wKey.isPressed ? 1f : 0f) -
                           (keyboard.sKey.isPressed ? 1f : 0f);
            lateralInput = (keyboard.eKey.isPressed ? 1f : 0f) -
                           (keyboard.qKey.isPressed ? 1f : 0f);
            rotationInput = (keyboard.dKey.isPressed ? 1f : 0f) -
                            (keyboard.aKey.isPressed ? 1f : 0f);
            brakeInput = keyboard.spaceKey.isPressed;
        }

        private void PositionCamera(bool instant)
        {
            Vector3 target = ship.position + new Vector3(0f, 75f, -35f);
            viewCamera.transform.position = instant
                ? target
                : Vector3.Lerp(viewCamera.transform.position, target, 1f - Mathf.Exp(-4f * Time.deltaTime));
        }

        private void UpdateMovementVisuals()
        {
            // Engine flames show ACTIVE thrust, not velocity. They remain attached
            // to the hull and point opposite the corresponding acceleration.
            bool[] active =
            {
                forwardInput > 0f && !brakeInput,
                lateralInput > 0f && !brakeInput, // strafe right -> exhaust to port
                lateralInput < 0f && !brakeInput, // strafe left -> exhaust to starboard
                forwardInput < 0f && !brakeInput
            };
            for (int i = 0; i < exhaustFlames.Length; i++)
            {
                Transform flame = exhaustFlames[i];
                flame.gameObject.SetActive(active[i]);
                if (!active[i]) continue;
                float length = i == 0 ? mainFlameLength : auxiliaryFlameLength;
                flame.localScale = new Vector3(1f, 1f, length);
            }

            bool moving = velocity.sqrMagnitude > 0.0625f;
            foreach (var trail in contrails)
            {
                trail.time = contrailLifetime;
                trail.emitting = moving;
            }
        }

        private void OnGUI()
        {
            GUI.color = Color.white;
            GUI.Box(new Rect(12, 12, 405, 163), "UniCom | Assisted Flight Prototype 02A");
            GUI.Label(new Rect(25, 38, 380, 22), "W/S: forward/reverse thrust    Q/E: strafe");
            GUI.Label(new Rect(25, 59, 380, 22), "A/D: rotate    Space: emergency brake");
            GUI.Label(new Rect(25, 80, 380, 22), "Release thrust: assisted deceleration");
            GUI.Label(new Rect(25, 101, 380, 22), "Three-tone thrust flames + smoky contrails");
            GUI.Label(new Rect(25, 122, 380, 22),
                string.Format("Speed: {0:0.0} / {1:0.0}   Turn: {2:0} deg/s",
                    velocity.magnitude, maxSpeed, angularVelocity));
            GUI.Label(new Rect(25, 143, 380, 22), "Wheel: zoom   Hover: " + (hoveredArc < 0 ? "none" : new[] { "FRONT", "RIGHT", "REAR", "LEFT" }[hoveredArc]));
            DrawSensorWindow();
        }
    }
}
