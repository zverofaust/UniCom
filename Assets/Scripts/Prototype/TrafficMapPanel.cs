using UnityEngine;

namespace UniCom.Prototype
{
    // Developer map of ordinary traffic around the player, out to the tracked range.
    // See Design/TrafficDirector.md. To be removed for production with the other developer tools.
    public sealed partial class SpaceMovementPrototype
    {
        private bool trafficMapVisible;
        private float trafficMapZoom = 1f;

        private Rect TrafficMapRect()
        {
            float side = Mathf.Min(620f, Screen.height - 8f);
            float width = Mathf.Min(side - 60f, Screen.width - 8f);
            return new Rect(Mathf.Max(4f, (Screen.width - width) * .5f), Mathf.Max(4f, (Screen.height - side) * .5f), width, side);
        }

        private void DrawTrafficMap()
        {
            if (!trafficMapVisible) return;
            Rect panel = TrafficMapRect();
            DrawOpaqueDockingBackground(panel);
            GUI.Box(panel, "TRAFFIC MAP");
            var small = new GUIStyle(GUI.skin.label) { fontSize = 11 };
            var map = new Rect(panel.x + 8f, panel.y + 26f, panel.width - 16f, panel.height - 106f);
            GUI.Box(map, GUIContent.none);
            Event e = Event.current;
            if (e.type == EventType.ScrollWheel && map.Contains(e.mousePosition))
                trafficMapZoom = Mathf.Clamp(trafficMapZoom * Mathf.Pow(1.12f, -e.delta.y), 1f, 20f);

            int fullCivil = 0, simpleCivil = 0, fullCargo = 0, simpleCargo = 0;
            if (worldTraffic != null && galaxy != null && ship != null)
            {
                // At zoom 1 the map reaches the tracked range from the player, in the middle.
                float scale = Mathf.Min(map.width, map.height) * .5f / TrafficDirector.TrackedRange * trafficMapZoom;
                float cx = map.width * .5f, cy = map.height * .5f;
                Vector3 centre = ship.position;
                GUI.BeginGroup(map);
                if (e.type == EventType.Repaint)
                {
                    foreach (var star in galaxy.Stars)
                    {
                        Vector3 p = (star.Position - centre) * scale;
                        float radius = galaxy.SystemRadius(star.SystemIndex) * scale;
                        if (Mathf.Abs(p.x) - radius > cx || Mathf.Abs(p.z) - radius > cy) continue;
                        DrawRadarCircle(cx + p.x, cy - p.z, radius, new Color(.25f, .55f, .65f, .35f));
                        GUI.Label(new Rect(cx + p.x - 60f, cy - p.z - 9f, 120f, 18f), star.Name,
                            new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(.45f, .7f, .8f) } });
                    }
                    foreach (var body in galaxy.Bodies)
                    {
                        if (body.Kind != GalaxyChunkPrototype.BodyKind.JumpBridge) continue;
                        Vector3 p = (body.Position - centre) * scale;
                        if (Mathf.Abs(p.x) > cx || Mathf.Abs(p.z) > cy) continue;
                        DrawRadarLine(new Rect(cx + p.x - 2f, cy - p.z - 2f, 4f, 4f), new Color(.25f, .9f, 1f));
                    }
                    // Sensor range (drawn) and the full flight model's range.
                    DrawRadarCircle(cx, cy, BaseSensorRange * scale, new Color(.8f, .8f, .8f, .5f));
                    DrawRadarCircle(cx, cy, BaseSensorRange * TrafficDirector.PhysicalRangeFactor * scale, new Color(.8f, .8f, .8f, .25f));
                }
                foreach (var npc in worldTraffic.AllTraffic)
                {
                    // Civilians and cargo ships only: not patrols, fleets or event ships.
                    if (!WorldTraffic.IsOrdinary(npc) || npc.State == WorldTraffic.State.Jumping) continue;
                    bool cargo = npc.Role == WorldTraffic.Role.Hauler;
                    if (cargo) { if (npc.Data) simpleCargo++; else fullCargo++; }
                    else { if (npc.Data) simpleCivil++; else fullCivil++; }
                    if (e.type != EventType.Repaint) continue;
                    Vector3 p = (npc.Position - centre) * scale;
                    if (Mathf.Abs(p.x) > cx || Mathf.Abs(p.z) > cy) continue;
                    DrawRadarLine(new Rect(cx + p.x - 2f, cy - p.z - 2f, 4f, 4f), TrafficMapColour(cargo, npc.Data));
                }
                if (e.type == EventType.Repaint)
                    DrawRadarLine(new Rect(cx - 3f, cy - 3f, 6f, 6f), new Color(.3f, 1f, .4f));
                GUI.EndGroup();
            }

            float y = map.yMax + 6f, half = (panel.width - 20f) * .5f;
            void Key(float x, float row, bool cargo, bool data, string text)
            {
                DrawRadarLine(new Rect(x, row + 6f, 8f, 8f), TrafficMapColour(cargo, data));
                GUI.Label(new Rect(x + 14f, row, half - 14f, 18f), text, small);
            }
            Key(panel.x + 10f, y, false, false, "Civilian, full flight: " + fullCivil);
            Key(panel.x + 10f + half, y, false, true, "Civilian, simple: " + simpleCivil);
            Key(panel.x + 10f, y + 18f, true, false, "Cargo, full flight: " + fullCargo);
            Key(panel.x + 10f + half, y + 18f, true, true, "Cargo, simple: " + simpleCargo);
            GUI.Label(new Rect(panel.x + 10f, y + 36f, panel.width - 20f, 18f),
                "Green: you. Cyan: bridges. Rings: sensor and full flight range. Scroll to zoom.", small);
            if (GUI.Button(new Rect(panel.x + 10f, panel.yMax - 24f, panel.width - 20f, 20f), "Close")) trafficMapVisible = false;
            if ((e.isMouse || e.type == EventType.ScrollWheel) && panel.Contains(e.mousePosition)) e.Use();
        }

        private static Color TrafficMapColour(bool cargo, bool data)
        {
            if (cargo) return data ? new Color(.58f, .47f, .05f) : new Color(1f, .92f, .35f);
            return data ? new Color(.4f, .4f, .4f) : new Color(.85f, .85f, .85f);
        }
    }
}
