using System;
using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    /// <summary>Deterministic, single-chunk galaxy data and simple circular collision.</summary>
    public sealed class GalaxyChunkPrototype
    {
        public enum BodyKind { Star, RockyPlanet, GasGiant, Moon, Station }
        public sealed class Body
        {
            public BodyKind Kind;
            public Vector3 Position;
            public float Radius;
            public int SystemIndex;
            public string Name;
        }

        public readonly List<Body> Bodies = new List<Body>();
        public readonly List<Body> Stars = new List<Body>();
        public Vector3 PlayerStart { get; private set; }
        public readonly Rect Bounds = new Rect(-15000f, -15000f, 30000f, 30000f);
        private readonly Transform parent;
        private readonly System.Random rng = new System.Random(631204);
        private readonly Dictionary<BodyKind, Material> materials = new Dictionary<BodyKind, Material>();

        public GalaxyChunkPrototype(Transform parent) { this.parent = parent; }
        private float RandomRange(float min, float max) => min + (float)rng.NextDouble() * (max - min);

        public void Generate()
        {
            // At maximum zoom (orthographic size 75), a 16:9 viewport is ~267 units wide.
            // Rocky bodies/moons: diameter 266; giants: 532; stars: 1064; stations: 56.
            MakeMaterial(BodyKind.Star, new Color(1f, 0.75f, 0.18f));
            MakeMaterial(BodyKind.RockyPlanet, new Color(0.52f, 0.43f, 0.35f));
            MakeMaterial(BodyKind.GasGiant, new Color(0.74f, 0.48f, 0.29f));
            MakeMaterial(BodyKind.Moon, new Color(0.60f, 0.62f, 0.66f));
            MakeMaterial(BodyKind.Station, new Color(0.22f, 0.82f, 0.80f));

            // Ten systems, widely spaced so their outer orbital bands do not overlap.
            // Coordinates are persistent and independent of player movement.
            for (int i = 0; i < 10; i++)
            {
                int col = i % 4;
                int row = i / 4;
                float x = (col - 1.5f) * 7000f + RandomRange(-350f, 350f);
                float z = (row - 1f) * 8500f + RandomRange(-350f, 350f);
                Vector3 center = new Vector3(x, 0f, z);
                Add(BodyKind.Star, center, 532f, i, "Star " + (i + 1));

                int planetCount = rng.Next(2, 6);
                var planets = new List<Body>();
                for (int p = 0; p < planetCount; p++)
                {
                    // Interior orbit bands are rocky; the outermost 1-2 are gas giants.
                    bool giant = p >= Mathf.Max(1, planetCount - 2);
                    float orbit = 1000f + p * 550f + RandomRange(-90f, 90f);
                    float angle = RandomRange(0f, Mathf.PI * 2f);
                    var position = center + new Vector3(Mathf.Cos(angle) * orbit, 0f, Mathf.Sin(angle) * orbit);
                    var planet = Add(giant ? BodyKind.GasGiant : BodyKind.RockyPlanet,
                        position, giant ? 266f : 133f, i,
                        "System " + (i + 1) + " planet " + (p + 1));
                    planets.Add(planet);
                    if (!giant) continue;
                    int moons = rng.Next(0, 3);
                    for (int m = 0; m < moons; m++)
                    {
                        float moonOrbit = 480f + m * 350f;
                        float moonAngle = RandomRange(0f, Mathf.PI * 2f);
                        var moonPosition = position + new Vector3(
                            Mathf.Cos(moonAngle) * moonOrbit, 0f,
                            Mathf.Sin(moonAngle) * moonOrbit);
                        // Avoid overlaps with the star and other existing bodies.
                        if (Clearance(moonPosition, 133f, 30f))
                            Add(BodyKind.Moon, moonPosition, 133f, i,
                                planet.Name + " moon " + (m + 1));
                    }
                }

                // Exactly three of ten systems host stations; one station each.
                if (i != 1 && i != 4 && i != 8) continue;
                var candidates = new List<Body>();
                foreach (var body in Bodies)
                    if (body.SystemIndex == i && body.Kind != BodyKind.Star && body.Kind != BodyKind.Station)
                        candidates.Add(body);
                for (int attempt = 0; attempt < 30 && candidates.Count > 0; attempt++)
                {
                    var host = candidates[rng.Next(candidates.Count)];
                    float angle = RandomRange(0f, Mathf.PI * 2f);
                    float orbit = host.Radius + 115f;
                    var position = host.Position + new Vector3(Mathf.Cos(angle) * orbit, 0f, Mathf.Sin(angle) * orbit);
                    if (!Clearance(position, 28f, 30f)) continue;
                    Add(BodyKind.Station, position, 28f, i, "Station " + (i + 1));
                    break;
                }
            }

            // Begin near the first star, beyond its collision radius and within its system.
            var first = Stars[0];
            PlayerStart = first.Position + new Vector3(850f, 0f, 0f);
            if (!Clearance(PlayerStart, 5f, 10f))
                PlayerStart = first.Position + new Vector3(0f, 0f, 850f);
        }

        private void MakeMaterial(BodyKind kind, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            var material = new Material(shader);
            material.color = color;
            materials[kind] = material;
        }

        private Body Add(BodyKind kind, Vector3 position, float radius, int system, string name)
        {
            var body = new Body { Kind = kind, Position = position, Radius = radius, SystemIndex = system, Name = name };
            Bodies.Add(body);
            if (kind == BodyKind.Star) Stars.Add(body);
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = name;
            sphere.transform.SetParent(parent);
            sphere.transform.position = position + Vector3.down * 0.12f;
            sphere.transform.localScale = new Vector3(radius * 2f, 0.24f, radius * 2f);
            sphere.GetComponent<Renderer>().sharedMaterial = materials[kind];
            // Collision is resolved in the movement controller using 2D circles,
            // because flattened sphere colliders do not represent these footprints.
            UnityEngine.Object.Destroy(sphere.GetComponent<Collider>());
            return body;
        }

        private bool Clearance(Vector3 position, float radius, float padding)
        {
            foreach (var body in Bodies)
                if ((body.Position - position).sqrMagnitude < Mathf.Pow(body.Radius + radius + padding, 2f))
                    return false;
            return true;
        }

        public void GetContacts(Vector3 position, float range, List<Body> output)
        {
            output.Clear();
            foreach (var body in Bodies)
                if ((body.Position - position).sqrMagnitude <= range * range)
                    output.Add(body);
        }

        public Vector3 ResolveMovement(Vector3 from, Vector3 to, float shipRadius, ref Vector3 velocity)
        {
            // Swept circle against each stationary celestial body; prevents tunneling.
            Vector3 displacement = to - from;
            foreach (var body in Bodies)
            {
                float radius = body.Radius + shipRadius;
                Vector2 origin = new Vector2(from.x - body.Position.x, from.z - body.Position.z);
                Vector2 motion = new Vector2(displacement.x, displacement.z);
                float distanceSquared = origin.sqrMagnitude;
                if (distanceSquared < radius * radius)
                {
                    Vector2 outward = origin.sqrMagnitude > 0.0001f ? origin.normalized : Vector2.right;
                    from = body.Position + new Vector3(outward.x * radius, 0f, outward.y * radius);
                    displacement = to - from;
                    origin = new Vector2(from.x - body.Position.x, from.z - body.Position.z);
                    motion = new Vector2(displacement.x, displacement.z);
                }
                float a = motion.sqrMagnitude;
                if (a < 0.0000001f) continue;
                float b = 2f * Vector2.Dot(origin, motion);
                float c = origin.sqrMagnitude - radius * radius;
                float discriminant = b * b - 4f * a * c;
                if (discriminant < 0f) continue;
                float t = (-b - Mathf.Sqrt(discriminant)) / (2f * a);
                if (t < 0f || t > 1f) continue;
                Vector3 hit = from + displacement * Mathf.Max(0f, t - 0.0001f);
                Vector3 normal = hit - body.Position;
                normal.y = 0f;
                normal.Normalize();
                float inward = Vector3.Dot(velocity, normal);
                if (inward < 0f) velocity -= normal * inward;
                to = hit;
                displacement = to - from;
            }
            return to;
        }
    }
}
