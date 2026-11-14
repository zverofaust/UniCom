using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UniCom.Prototype
{
    /// <summary>Self-contained first playable movement test. Loads into the template scene without manual setup.</summary>
    public sealed class SpaceMovementPrototype : MonoBehaviour
    {
        private struct MoveOrder
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public bool HasFinalRotation;
        }

        private readonly Queue<MoveOrder> orders = new Queue<MoveOrder>();
        private Transform ship;
        private Camera viewCamera;
        private LineRenderer routeLine;
        private bool dragging;
        private bool dragWasHeld;
        private Vector3 dragDestination;
        private Vector3 dragFacing;
        private Vector2 pressScreenPosition;
        private const float Speed = 18f;
        private const float TurnSpeed = 220f;
        private const float StopDistance = 0.15f;
        private const float DragThresholdPixels = 12f;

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
            CreateShip();
            CreateCamera();
            CreateRouteLine();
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

        private void CreateRouteLine()
        {
            var route = new GameObject("Queued movement route");
            route.transform.SetParent(transform);
            routeLine = route.AddComponent<LineRenderer>();
            routeLine.sharedMaterial = MakeMaterial(new Color(0.2f, 0.85f, 1f), true);
            routeLine.startWidth = 0.16f;
            routeLine.endWidth = 0.16f;
            routeLine.useWorldSpace = true;
            routeLine.positionCount = 0;
        }

        private void Update()
        {
            HandleInput();
            AdvanceMovement(Time.deltaTime);
            PositionCamera(false);
            DrawRoute();
        }

        private void HandleInput()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;
            if (mouse.leftButton.wasPressedThisFrame && TryGroundPoint(mouse.position.ReadValue(), out var target))
            {
                dragging = true;
                dragWasHeld = false;
                dragDestination = target;
                dragFacing = Vector3.forward;
                pressScreenPosition = mouse.position.ReadValue();
            }

            if (dragging && mouse.leftButton.isPressed)
            {
                Vector2 pointer = mouse.position.ReadValue();
                if (Vector2.Distance(pointer, pressScreenPosition) >= DragThresholdPixels &&
                    TryGroundPoint(pointer, out var facingPoint))
                {
                    Vector3 direction = facingPoint - dragDestination;
                    direction.y = 0f;
                    if (direction.sqrMagnitude > 0.25f)
                    {
                        dragWasHeld = true;
                        dragFacing = direction.normalized;
                    }
                }
            }

            if (dragging && mouse.leftButton.wasReleasedThisFrame)
            {
                bool queue = Keyboard.current != null &&
                             (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
                if (!queue) orders.Clear();
                orders.Enqueue(new MoveOrder
                {
                    Position = dragDestination,
                    Rotation = Quaternion.LookRotation(dragFacing, Vector3.up),
                    HasFinalRotation = dragWasHeld
                });
                dragging = false;
            }

            if (mouse.rightButton.wasPressedThisFrame)
            {
                orders.Clear();
                dragging = false;
            }
        }

        private bool TryGroundPoint(Vector2 pointer, out Vector3 point)
        {
            Ray ray = viewCamera.ScreenPointToRay(pointer);
            var plane = new Plane(Vector3.up, Vector3.zero);
            if (plane.Raycast(ray, out float distance))
            {
                point = ray.GetPoint(distance);
                return Mathf.Abs(point.x) <= 995f && Mathf.Abs(point.z) <= 995f;
            }
            point = default;
            return false;
        }

        private void AdvanceMovement(float deltaTime)
        {
            if (orders.Count == 0) return;
            MoveOrder order = orders.Peek();
            Vector3 toTarget = order.Position - ship.position;
            toTarget.y = 0f;
            if (toTarget.magnitude > StopDistance)
            {
                Quaternion travelRotation = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
                ship.rotation = Quaternion.RotateTowards(ship.rotation, travelRotation, TurnSpeed * deltaTime);
                if (Quaternion.Angle(ship.rotation, travelRotation) < 4f)
                    ship.position = Vector3.MoveTowards(ship.position, order.Position, Speed * deltaTime);
                return;
            }

            ship.position = order.Position;
            if (order.HasFinalRotation)
            {
                ship.rotation = Quaternion.RotateTowards(ship.rotation, order.Rotation, TurnSpeed * deltaTime);
                if (Quaternion.Angle(ship.rotation, order.Rotation) > 0.5f) return;
            }
            orders.Dequeue();
        }

        private void PositionCamera(bool instant)
        {
            Vector3 target = ship.position + new Vector3(0f, 75f, -35f);
            viewCamera.transform.position = instant
                ? target
                : Vector3.Lerp(viewCamera.transform.position, target, 1f - Mathf.Exp(-4f * Time.deltaTime));
        }

        private void DrawRoute()
        {
            var points = new List<Vector3> { ship.position + Vector3.up * 0.15f };
            foreach (MoveOrder order in orders)
                points.Add(order.Position + Vector3.up * 0.15f);
            if (dragging)
            {
                points.Add(dragDestination + Vector3.up * 0.15f);
                if (dragWasHeld)
                    points.Add(dragDestination + dragFacing * 7f + Vector3.up * 0.15f);
            }
            routeLine.positionCount = points.Count > 1 ? points.Count : 0;
            if (points.Count > 1) routeLine.SetPositions(points.ToArray());
        }

        private void OnGUI()
        {
            GUI.color = Color.white;
            GUI.Box(new Rect(12, 12, 405, 116), "UniCom | Movement Prototype");
            GUI.Label(new Rect(25, 38, 380, 22), "Left click: move and stop");
            GUI.Label(new Rect(25, 59, 380, 22), "Click + drag: move, then face drag direction");
            GUI.Label(new Rect(25, 80, 380, 22), "Shift + click/drag: queue waypoints");
            GUI.Label(new Rect(25, 101, 380, 22), "Right click: cancel orders");
        }
    }
}
