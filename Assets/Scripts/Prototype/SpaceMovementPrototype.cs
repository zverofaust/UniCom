using UnityEngine;
using UnityEngine.InputSystem;

namespace UniCom.Prototype
{
    /// <summary>Self-contained first playable movement test. Loads into the template scene without manual setup.</summary>
    public sealed class SpaceMovementPrototype : MonoBehaviour
    {
        [Header("Translation (world units / second²)")]
        [SerializeField, Min(0f)] private float forwardAcceleration = 22f;
        [SerializeField, Min(0f)] private float reverseAcceleration = 14f;
        [SerializeField, Min(0f)] private float lateralAcceleration = 13f;
        [SerializeField, Min(0.1f)] private float maxSpeed = 45f;
        [SerializeField, Min(0f)] private float assistedBraking = 10f;
        [SerializeField, Min(0f)] private float emergencyBraking = 35f;

        [Header("Rotation")]
        [SerializeField, Min(0f)] private float angularAcceleration = 260f;
        [SerializeField, Min(1f)] private float maxAngularSpeed = 135f;
        [SerializeField, Min(0f)] private float angularBraking = 360f;

        private Transform ship;
        private Camera viewCamera;
        private readonly Transform[,] velocityDots = new Transform[2, 3];
        private readonly TrailRenderer[] contrails = new TrailRenderer[2];
        [Header("Movement visualization")]
        [SerializeField, Min(0.1f)] private float contrailLifetime = 1.8f;
        [SerializeField, Min(0.1f)] private float dotSpacingAtFullSpeed = 3.0f;
        [SerializeField, Min(0.01f)] private float dotDiameterAtFullSpeed = 0.8f;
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
            viewCamera.orthographicSize = 45f;
            viewCamera.transform.rotation = Quaternion.Euler(65f, 0f, 0f);
            viewCamera.clearFlags = CameraClearFlags.SolidColor;
            viewCamera.backgroundColor = Color.black;
            viewCamera.farClipPlane = 1500f;
            PositionCamera(true);
        }

        private void CreateMovementVisuals()
        {
            // Dot order is nearest wingtip to farthest: white-hot, yellow, orange.
            var dotMaterials = new[]
            {
                MakeMaterial(new Color(1f, 0.97f, 0.79f), true),
                MakeMaterial(new Color(1f, 0.78f, 0.12f), true),
                MakeMaterial(new Color(1f, 0.32f, 0.045f), true)
            };
            // Sprites/Default supports vertex tint and transparency for fading contrails.
            Shader trailShader = Shader.Find("Sprites/Default");
            if (trailShader == null) trailShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var trailMaterial = new Material(trailShader);

            for (int wing = 0; wing < 2; wing++)
            {
                float side = wing == 0 ? -1f : 1f;
                var emitter = new GameObject(wing == 0 ? "Port trail emitter" : "Starboard trail emitter");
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
                        new GradientAlphaKey(0.0f, 1f)
                    });
                trail.colorGradient = gradient;
                contrails[wing] = trail;

                for (int dot = 0; dot < 3; dot++)
                {
                    var visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    visual.name = "Velocity dot " + (dot + 1);
                    visual.transform.SetParent(transform);
                    visual.GetComponent<Renderer>().sharedMaterial = dotMaterials[dot];
                    Destroy(visual.GetComponent<Collider>());
                    velocityDots[wing, dot] = visual.transform;
                    visual.SetActive(false);
                }
            }
        }

        private void Update()
        {
            ReadControls();
            PositionCamera(false);
            UpdateMovementVisuals();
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
                velocity += thrust * dt;
                // Assisted mode: damp only axes for which the player is not requesting thrust.
                // This preserves deliberate strafing while automatically arresting unwanted drift.
                Vector3 localVelocity = ship.InverseTransformDirection(velocity);
                if (Mathf.Abs(lateralInput) < 0.01f)
                    localVelocity.x = Mathf.MoveTowards(localVelocity.x, 0f, assistedBraking * dt);
                if (Mathf.Abs(forwardInput) < 0.01f)
                    localVelocity.z = Mathf.MoveTowards(localVelocity.z, 0f, assistedBraking * dt);
                velocity = ship.TransformDirection(localVelocity);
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
            float speed = velocity.magnitude;
            float speedRatio = Mathf.Clamp01(speed / maxSpeed);
            bool moving = speed > 0.25f;
            Vector3 oppositeTravel = moving ? -velocity / speed : Vector3.back;

            for (int wing = 0; wing < 2; wing++)
            {
                var trail = contrails[wing];
                trail.time = contrailLifetime;
                // Historical trails record the actual path of each wingtip.
                // Stop emitting when almost stationary; existing segments still fade.
                trail.emitting = moving;

                Vector3 origin = trail.transform.position;
                for (int dot = 0; dot < 3; dot++)
                {
                    var visual = velocityDots[wing, dot];
                    visual.gameObject.SetActive(moving);
                    if (!moving) continue;

                    float ordinal = dot + 1f;
                    float spacing = Mathf.Lerp(0.35f, dotSpacingAtFullSpeed, speedRatio);
                    float diameter = Mathf.Lerp(0.16f, dotDiameterAtFullSpeed, speedRatio)
                        * (0.70f + dot * 0.15f);
                    visual.position = origin + oppositeTravel * (ordinal * spacing);
                    visual.localScale = Vector3.one * diameter;
                }
            }
        }

        private void OnGUI()
        {
            GUI.color = Color.white;
            GUI.Box(new Rect(12, 12, 405, 163), "UniCom | Assisted Flight Prototype 02A");
            GUI.Label(new Rect(25, 38, 380, 22), "W/S: forward/reverse thrust    Q/E: strafe");
            GUI.Label(new Rect(25, 59, 380, 22), "A/D: rotate    Space: emergency brake");
            GUI.Label(new Rect(25, 80, 380, 22), "Release thrust: assisted deceleration");
            GUI.Label(new Rect(25, 101, 380, 22), "Warm thrust dots + smoky grey contrails");
            GUI.Label(new Rect(25, 122, 380, 22),
                string.Format("Speed: {0:0.0} / {1:0.0}   Turn: {2:0} deg/s",
                    velocity.magnitude, maxSpeed, angularVelocity));
            GUI.Label(new Rect(25, 143, 380, 22), "Mouse reserved for future contextual interactions");
        }
    }
}
