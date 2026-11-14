using UnityEngine;
using UnityEngine.InputSystem;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private Texture2D radarPixel;
        private bool showStarmap;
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
            GUI.Box(panel, "NAVIGATION");
            if (GUI.Button(new Rect(panel.x + 12f, panel.y + 22f, 94f, 23f), "Sensors")) showStarmap = false;
            if (GUI.Button(new Rect(panel.x + 114f, panel.y + 22f, 94f, 23f), "Starmap")) showStarmap = true;
            if (showStarmap) { DrawStarmap(panel); return; }
            var radar = new Rect(panel.x + 16f, panel.y + 48f, 188f, 166f);
            GUI.Box(radar, GUIContent.none);
            float cx = radar.center.x;
            float cy = radar.center.y;
            Color grid = new Color(0.20f, 0.58f, 0.63f, 0.24f);
            DrawRadarLine(new Rect(cx - 0.5f, radar.y + 3f, 1f, radar.height - 6f), grid);
            DrawRadarLine(new Rect(radar.x + 3f, cy - 0.5f, radar.width - 6f, 1f), grid);
            for (int i = 1; i <= 3; i++)
            {
                float r = 78f * i / 3f;
                // Thin segmented concentric rings, drawn with inexpensive GUI rectangles.
                for (int segment = 0; segment < 48; segment++)
                {
                    float angle = segment * Mathf.PI * 2f / 48f;
                    float px = cx + Mathf.Cos(angle) * r;
                    float py = cy + Mathf.Sin(angle) * r;
                    DrawRadarLine(new Rect(px, py, 2f, 2f), grid);
                }
            }
            galaxy.GetContacts(ship.position, sensorRange, nearbyContacts);
            foreach (var contact in nearbyContacts)
            {
                Vector3 delta = contact.Position - ship.position;
                float px = cx + delta.x * 76f / sensorRange;
                float py = cy - delta.z * 76f / sensorRange;
                if (!radar.Contains(new Vector2(px, py))) continue;
                Color tint = contact.Kind == GalaxyChunkPrototype.BodyKind.Station
                    ? new Color(0.2f, 1f, 0.75f) : new Color(1f, 0.75f, 0.3f);
                DrawRadarLine(new Rect(px - 2f, py - 2f, 4f, 4f), tint);
            }
            // North-up tactical display; player position is fixed at the center.
            DrawRadarLine(new Rect(cx - 3f, cy - 3f, 6f, 6f), new Color(0.35f, 0.92f, 1f, 1f));
            GUI.Label(new Rect(panel.x + 14f, panel.y + 219f, width - 24f, 18f),
                "Range: " + sensorRange.ToString("0") + " u   Contacts: " + nearbyContacts.Count);
            GUI.Label(new Rect(panel.x + 14f, panel.y + 237f, width - 24f, 18f), nearbyContacts.Count == 0 ? "No sensor contacts" : "Objects within sensor range");
        }

        private void DrawStarmap(Rect panel)
        {
            var map = new Rect(panel.x + 16f, panel.y + 48f, 188f, 166f);
            GUI.Box(map, GUIContent.none);
            Rect bounds = galaxy.Bounds;
            foreach (var star in galaxy.Stars)
            {
                float x = map.x + (star.Position.x - bounds.xMin) / bounds.width * map.width;
                float y = map.y + (bounds.yMax - star.Position.z) / bounds.height * map.height;
                DrawRadarLine(new Rect(x - 3f, y - 3f, 6f, 6f), new Color(1f, 0.76f, 0.26f));
            }
            float playerX = map.x + (ship.position.x - bounds.xMin) / bounds.width * map.width;
            float playerY = map.y + (bounds.yMax - ship.position.z) / bounds.height * map.height;
            DrawRadarLine(new Rect(playerX - 2f, playerY - 2f, 4f, 4f), new Color(0.25f, 1f, 0.92f));
            GUI.Label(new Rect(panel.x + 14f, panel.y + 219f, 195f, 18f), "10 stars  |  Galactic chunk");
            GUI.Label(new Rect(panel.x + 14f, panel.y + 237f, 195f, 18f), "Gold: star   Cyan: player");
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
