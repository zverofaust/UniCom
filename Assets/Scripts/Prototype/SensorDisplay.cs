using UnityEngine;
using UnityEngine.InputSystem;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private Texture2D radarPixel;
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
