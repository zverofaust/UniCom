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
            var map = new Rect(panel.x + 8f, panel.y + 26f, panel.width - 16f, panel.height - 124f);
            GUI.Box(map, GUIContent.none);
            Event e = Event.current;
            if (e.type == EventType.ScrollWheel && map.Contains(e.mousePosition))
                trafficMapZoom = Mathf.Clamp(trafficMapZoom * Mathf.Pow(1.12f, -e.delta.y), 1f, 20f);

            int fullCivil = 0, simpleCivil = 0, fullCargo = 0, simpleCargo = 0, fullUniCom = 0, simpleUniCom = 0;
            // The Sensor Map blue, darkened to stand apart from the cyan of bridges and stations.
            Color uniCom = MapIconLibrary.Colour("unicom") * new Color(.65f, .65f, .75f, 1f);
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
                    var cyan = new Color(.25f, .9f, 1f);
                    // Each pair of linked bridges is listed both ways round; draw it once.
                    foreach (var pair in jumpBridgePairs)
                    {
                        if (pair.Key.SystemIndex > pair.Value.SystemIndex) continue;
                        Vector3 a = (pair.Key.Position - centre) * scale, b = (pair.Value.Position - centre) * scale;
                        DrawDashedLine(new Vector2(cx + a.x, cy - a.z), new Vector2(cx + b.x, cy - b.z),
                            map.size, new Color(cyan.r, cyan.g, cyan.b, .55f));
                    }
                    foreach (var body in galaxy.Bodies)
                    {
                        bool station = body.Kind == GalaxyChunkPrototype.BodyKind.Station;
                        if (!station && body.Kind != GalaxyChunkPrototype.BodyKind.JumpBridge) continue;
                        Vector3 p = (body.Position - centre) * scale;
                        if (Mathf.Abs(p.x) > cx || Mathf.Abs(p.z) > cy) continue;
                        float size = station ? 6f : 4f;
                        DrawRadarLine(new Rect(cx + p.x - size * .5f, cy - p.z - size * .5f, size, size), cyan);
                    }
                    // Sensor range (drawn) and the full flight model's range.
                    DrawRadarCircle(cx, cy, BaseSensorRange * scale, new Color(.8f, .8f, .8f, .5f));
                    DrawRadarCircle(cx, cy, BaseSensorRange * TrafficDirector.PhysicalRangeFactor * scale, new Color(.8f, .8f, .8f, .25f));
                }
                foreach (var npc in worldTraffic.AllTraffic)
                {
                    // Civilians, cargo ships and every UniCom ship (patrols, fleets and government
                    // haulers included). Other event and test ships are left off.
                    bool government = npc.Affiliation == WorldTraffic.Npc.Allegiance.UniCom;
                    if (!government && !WorldTraffic.IsOrdinary(npc) || npc.Retired ||
                        npc.State == WorldTraffic.State.Jumping) continue;
                    bool cargo = npc.Role == WorldTraffic.Role.Hauler;
                    if (government) { if (npc.Data) simpleUniCom++; else fullUniCom++; }
                    else if (cargo) { if (npc.Data) simpleCargo++; else fullCargo++; }
                    else { if (npc.Data) simpleCivil++; else fullCivil++; }
                    if (e.type != EventType.Repaint) continue;
                    Vector3 p = (npc.Position - centre) * scale;
                    if (Mathf.Abs(p.x) > cx || Mathf.Abs(p.z) > cy) continue;
                    DrawRadarLine(new Rect(cx + p.x - 2f, cy - p.z - 2f, 4f, 4f), government ? uniCom : TrafficMapColour(cargo, npc.Data));
                }
                // The player is drawn last, on a dark edge, so nothing hides it.
                if (e.type == EventType.Repaint)
                {
                    DrawRadarLine(new Rect(cx - 4f, cy - 4f, 8f, 8f), Color.black);
                    DrawRadarLine(new Rect(cx - 3f, cy - 3f, 6f, 6f), new Color(.3f, 1f, .4f));
                }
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
            DrawRadarLine(new Rect(panel.x + 10f, y + 42f, 8f, 8f), uniCom);
            GUI.Label(new Rect(panel.x + 24f, y + 36f, panel.width - 34f, 18f),
                "UniCom: " + fullUniCom + " full flight, " + simpleUniCom + " simple", small);
            GUI.Label(new Rect(panel.x + 10f, y + 54f, panel.width - 20f, 18f),
                "Green: you. Cyan: stations (large), bridges and links. Rings: ranges. Scroll: zoom.", small);
            if (GUI.Button(new Rect(panel.x + 10f, panel.yMax - 24f, panel.width - 20f, 20f), "Close")) trafficMapVisible = false;
            if ((e.isMouse || e.type == EventType.ScrollWheel) && panel.Contains(e.mousePosition)) e.Use();
        }

        // A dashed line in map coordinates, only the part inside the map.
        private void DrawDashedLine(Vector2 a, Vector2 b, Vector2 size, Color color)
        {
            const float dash = 5f, gap = 4f, dot = 1.5f;
            float length = Vector2.Distance(a, b);
            if (length < 1f) return;
            Vector2 step = (b - a) / length;
            float from = 0f, to = length;
            for (int axis = 0; axis < 2; axis++)
            {
                if (Mathf.Abs(step[axis]) < 1e-5f)
                {
                    if (a[axis] < 0f || a[axis] > size[axis]) return;
                    continue;
                }
                float first = -a[axis] / step[axis], last = (size[axis] - a[axis]) / step[axis];
                from = Mathf.Max(from, Mathf.Min(first, last));
                to = Mathf.Min(to, Mathf.Max(first, last));
            }
            // Dashes are measured from the first end, so they do not crawl as the map moves.
            for (float at = from; at < to; at += dot)
                if (at % (dash + gap) < dash)
                {
                    Vector2 p = a + step * at;
                    DrawRadarLine(new Rect(p.x - dot * .5f, p.y - dot * .5f, dot, dot), color);
                }
        }

        private static Color TrafficMapColour(bool cargo, bool data)
        {
            if (cargo) return data ? new Color(.58f, .47f, .05f) : new Color(1f, .92f, .35f);
            return data ? new Color(.4f, .4f, .4f) : new Color(.85f, .85f, .85f);
        }
    }
}
