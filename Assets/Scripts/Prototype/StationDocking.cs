using UnityEngine;

namespace UniCom.Prototype
{
    // Docking is a persistent ship state. The UI is intentionally separate from
    // the navigation window and from the future station economy implementation.
    public sealed partial class SpaceMovementPrototype
    {
        private enum DockPage { Overview, Market, Hangar, Contacts, SystemTelemetry, CriminalActivity }
        private enum DockMarketTab { Commodities, Upgrades, Ships }
        private DockPage dockPage = DockPage.Overview;
        private DockMarketTab dockMarketTab = DockMarketTab.Commodities;
        private Vector3 dockedShipPosition;
        private Quaternion dockedShipRotation;
        private const float DockedShipOffset = 34f;
        private bool dockingWindowMinimized;

        // Expose these for future combat and standing systems. Docking itself
        // does not implement invulnerability or a reputation simulation.
        public bool IsDocked => dockedStation != null;
        public bool IsProtectedByStation => IsDocked;
        public GalaxyChunkPrototype.Body DockedStation => dockedStation;
        private int federationStanding;
        public int FederationStanding => federationStanding;
        public void SetFederationStanding(int standing)
        {
            federationStanding = Mathf.Clamp(standing, -100, 100);
            if (federationStanding > -25 && dockPage == DockPage.CriminalActivity)
                dockPage = DockPage.Overview;
        }

        private void EnterStationDock(GalaxyChunkPrototype.Body station)
        {
            if (station == null || station.Kind != GalaxyChunkPrototype.BodyKind.Station) return;
            dockedStation = station;
            dockPage = DockPage.Overview;
            dockingWindowMinimized = false;
            dockMarketTab = DockMarketTab.Commodities;
            galacticAutopilot = false;
            autopilotActive = false;
            autoSpeedDeparturePending = false;
            autopilotFinalApproach = false;
            autopilotDestination = null;
            autopilotPointValid = false;
            navigationRoute.Clear();
            DisengageRelativisticDrive();
            relativisticDecelerating = false;
            velocity = Vector3.zero;
            angularVelocity = 0f;
            Vector3 away = ship.position - station.Position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f)
                away = galaxy.Stars[station.SystemIndex].Position - station.Position;
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            away.Normalize();
            dockedShipPosition = station.Position + away * DockedShipOffset;
            dockedShipRotation = ship.rotation;
            ship.position = dockedShipPosition;
            selectedNpc = null;
            selectedNavigationBody = station;
        }

        private void MaintainDockedShip()
        {
            if (!IsDocked || ship == null) return;
            ship.position = dockedShipPosition;
            ship.rotation = dockedShipRotation;
            velocity = Vector3.zero;
            angularVelocity = 0f;
            forwardInput = lateralInput = rotationInput = 0f;
            brakeInput = true;
        }

        private void UndockFromStation()
        {
            if (!IsDocked) return;
            dockedStation = null;
            dockingWindowMinimized = false;
            velocity = Vector3.zero;
            angularVelocity = 0f;
            brakeInput = false;
        }

        private static string StationLogoName(GalaxyChunkPrototype.Body station)
        {
            if (station.Name == "Unity Station" && station.SystemIndex == 0)
                return "Logo_Unicom";
            switch (station.StationType)
            {
                case GalaxyChunkPrototype.StationArchetype.MiningStation:
                    return "Logo_Station_Blackrock";
                case GalaxyChunkPrototype.StationArchetype.VolatileExtractionPlant:
                    return "Logo_Station_Volatiles";
                case GalaxyChunkPrototype.StationArchetype.ManufacturingFacility:
                    return "Logo_Station_Manufacturing";
                case GalaxyChunkPrototype.StationArchetype.HighTechManufacturingFacility:
                    return "Logo_Station_Hightech";
                case GalaxyChunkPrototype.StationArchetype.FuelRefinery:
                    return "Logo_Station_Fuel";
                case GalaxyChunkPrototype.StationArchetype.AgriculturalStation:
                    return "Logo_Station_Agriculture";
                case GalaxyChunkPrototype.StationArchetype.Shipyard:
                    return "Logo_Station_Shipyard";
                case GalaxyChunkPrototype.StationArchetype.ResearchOutpost:
                    return "Logo_Station_Research";
                case GalaxyChunkPrototype.StationArchetype.CommercialHub:
                    return "Logo_Station_Commercial";
                default:
                    return "Logo_Unicom";
            }
        }

        private static string StationOwnerName(GalaxyChunkPrototype.Body station)
        {
            if (station.Name == "Unity Station" && station.SystemIndex == 0) return "UniCom";
            switch (station.StationType)
            {
                case GalaxyChunkPrototype.StationArchetype.MiningStation: return "Black Rock Mining Co.";
                case GalaxyChunkPrototype.StationArchetype.VolatileExtractionPlant: return "Vaporax";
                case GalaxyChunkPrototype.StationArchetype.ManufacturingFacility: return "Stellarcom";
                case GalaxyChunkPrototype.StationArchetype.HighTechManufacturingFacility: return "MaestroTech";
                case GalaxyChunkPrototype.StationArchetype.FuelRefinery: return "XFuels";
                case GalaxyChunkPrototype.StationArchetype.AgriculturalStation: return "AgroPur";
                case GalaxyChunkPrototype.StationArchetype.Shipyard: return "Ironclad Inc.";
                case GalaxyChunkPrototype.StationArchetype.ResearchOutpost: return "GAIA Biomedical";
                case GalaxyChunkPrototype.StationArchetype.CommercialHub: return "Trade Dominion";
                default: return "UniCom";
            }
        }

        private Rect DockingWindowRect()
        {
            float width = Mathf.Min(dockingWindowMinimized ? 420f : 850f, Screen.width - 28f);
            float height = Mathf.Min(dockingWindowMinimized ? 170f : 570f, Screen.height - 28f);
            float y = dockingWindowMinimized ?
                Mathf.Max(14f, Screen.height * 0.68f - height * 0.5f) :
                (Screen.height - height) * 0.5f;
            return new Rect((Screen.width - width) * 0.5f, y, width, height);
        }

        private static void DrawOpaqueDockingBackground(Rect rect)
        {
            Color previous = GUI.color;
            GUI.color = new Color(0.055f, 0.075f, 0.095f, 0.97f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private void DrawDockingWindow()
        {
            if (!IsDocked) return;
            var outer = DockingWindowRect();
            float width = outer.width, height = outer.height;
            DrawOpaqueDockingBackground(outer);
            GUI.Box(outer, GUIContent.none);
            float headerHeight = 94f;
            GUI.Box(new Rect(outer.x + 8f, outer.y + 8f, width - 16f, headerHeight), GUIContent.none);
            var portrait = new Rect(outer.x + 38f, outer.y + 17f, 76f, 76f);
            GUI.Box(portrait, GUIContent.none);
            string logoName = StationLogoName(dockedStation);
            Texture2D logo = Resources.Load<Texture2D>("StationLogos/" + logoName);
            if (logo != null)
                GUI.DrawTexture(new Rect(portrait.x + 4f, portrait.y + 4f, 68f, 68f),
                    logo, ScaleMode.ScaleToFit, true);
            else
                GUI.Label(new Rect(portrait.x + 4f, portrait.y + 26f, 68f, 24f),
                    "NO LOGO");
            var headerStyle = new GUIStyle(GUI.skin.label);
            headerStyle.fontSize = 20;
            headerStyle.fontStyle = FontStyle.Bold;
            headerStyle.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(outer.x + 106f, outer.y + 20f, width - 212f, 35f),
                dockedStation.Name, headerStyle);
            var ownerStyle = new GUIStyle(GUI.skin.label);
            ownerStyle.fontSize = 12;
            ownerStyle.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(outer.x + 106f, outer.y + 56f, width - 212f, 23f),
                StationOwnerName(dockedStation), ownerStyle);

            if (!dockingWindowMinimized &&
                GUI.Button(new Rect(outer.xMax - 34f, outer.y + 8f, 25f, 25f), "-"))
                dockingWindowMinimized = true;
            else if (dockingWindowMinimized &&
                GUI.Button(new Rect(outer.xMax - 34f, outer.y + 8f, 25f, 25f), "+"))
                dockingWindowMinimized = false;
            if (dockingWindowMinimized)
            {
                if (GUI.Button(new Rect(outer.x + 16f, outer.yMax - 56f,
                    width - 32f, 42f), "UNDOCK"))
                    UndockFromStation();
                return;
            }
            float contentY = outer.y + 110f;
            float contentHeight = height - 180f;
            float menuWidth = 170f;
            var menu = new Rect(outer.x + 8f, contentY, menuWidth, contentHeight);
            var body = new Rect(menu.xMax + 8f, contentY,
                width - menuWidth - 32f, contentHeight);
            GUI.Box(menu, GUIContent.none);
            GUI.Box(body, GUIContent.none);
            string[] menuNames = { "Overview", "Market", "Hangar", "Contacts", "System Telemetry", "Criminal Activity" };
            int shown = federationStanding <= -25 ? 6 : 5;
            for (int i = 0; i < shown; i++)
            {
                var item = (DockPage)i;
                if (GUI.Toggle(new Rect(menu.x + 8f, menu.y + 12f + i * Mathf.Min(40f, (menu.height - 24f) / shown),
                    menu.width - 16f, Mathf.Min(34f, (menu.height - 24f) / shown - 4f)), dockPage == item, menuNames[i], "Button"))
                    dockPage = item;
            }

            float x = body.x + 16f, y = body.y + 14f, w = body.width - 32f;
            var heading = new GUIStyle(GUI.skin.label);
            heading.fontSize = 16;
            heading.fontStyle = FontStyle.Bold;
            var paragraph = new GUIStyle(GUI.skin.label);
            paragraph.wordWrap = true;
            if (dockPage == DockPage.Overview)
            {
                GUI.Label(new Rect(x, y, w, 26f), "Station Overview", heading);
                var host = dockedStation.Parent;
                string stationType = dockedStation.Name == "Unity Station" ? "Government Station" :
                    GalaxyChunkPrototype.StationArchetypeNames[(int)dockedStation.StationType];
                string economy = host == null ? "Unknown" : host.ColonyLevel == 0 ?
                    "Uncolonized" : "Level " + host.ColonyLevel;
                GUI.Label(new Rect(x, y + 38f, w, 22f), "NAME: " + dockedStation.Name);
                GUI.Label(new Rect(x, y + 65f, w, 22f), "TYPE: " + stationType);
                GUI.Label(new Rect(x, y + 92f, w, 22f), "OWNERSHIP: " +
                    StationOwnerName(dockedStation));
                GUI.Label(new Rect(x, y + 119f, w, 22f), "ECONOMY: " + economy);
                GUI.Label(new Rect(x, y + 165f, w, 26f), "Services", heading);
                GUI.Label(new Rect(x, y + 199f, w, 65f),
                    "Market, Hangar and Contacts. Service inventories and availability " +
                    "will depend on station type and development.", paragraph);
            }
            else if (dockPage == DockPage.Market)
            {
                float tabWidth = (w - 12f) / 3f;
                string[] tabs = { "Commodities", "Upgrades", "Ships" };
                for (int i = 0; i < 3; i++)
                    if (GUI.Toggle(new Rect(x + i * (tabWidth + 6f), y, tabWidth, 32f),
                        (int)dockMarketTab == i, tabs[i], "Button"))
                        dockMarketTab = (DockMarketTab)i;
                GUI.Label(new Rect(x, y + 52f, w, 28f), tabs[(int)dockMarketTab], heading);
                GUI.Label(new Rect(x, y + 93f, w, 90f),
                    "Station market inventory, prices and transactions will appear here " +
                    "when the economy and purchasing systems are connected.", paragraph);
            }
            else if (dockPage == DockPage.Hangar)
            {
                GUI.Label(new Rect(x, y, w, 26f), "Hangar", heading);
                GUI.Label(new Rect(x, y + 38f, w, 100f),
                    "Your ship remains docked outside the station. Ship inventory, " +
                    "repairs, upgrades and installation controls will be available " +
                    "here once those systems are implemented.", paragraph);
            }
            else if (dockPage == DockPage.Contacts)
            {
                GUI.Label(new Rect(x, y, w, 26f), "Contacts", heading);
                GUI.Label(new Rect(x, y + 38f, w, 110f),
                    "Station contacts, rumours, side missions, UniCom commissions " +
                    "and charters will appear here as their systems are implemented.", paragraph);
            }
            else if (dockPage == DockPage.SystemTelemetry)
            {
                DrawSystemTelemetry(body, heading);
            }
            else
            {
                GUI.Label(new Rect(x, y, w, 26f), "Criminal Activity", heading);
                GUI.Label(new Rect(x, y + 38f, w, 110f),
                    "Credit robbery, commodity theft, black market access and illegal " +
                    "missions will be available here once the criminal systems exist.", paragraph);
            }
            if (GUI.Button(new Rect(outer.x + 16f, outer.yMax - 61f,
                width - 32f, 45f), "UNDOCK"))
                UndockFromStation();
        }
        private void DrawSystemTelemetry(Rect body, GUIStyle heading)
        {
            int system = dockedStation.SystemIndex;
            var star = galaxy.Stars[system];
            Vector3 center = star.Position;
            float radius = Mathf.Max(1f, galaxy.SystemRadius(system));
            // Include every charted local object, even if a gate lies outside
            // the nominal system boundary.
            float extent = radius;
            foreach (var obj in galaxy.Bodies)
                if (obj.SystemIndex == system)
                    extent = Mathf.Max(extent, Vector3.Distance(center, obj.Position) + obj.Radius);

            GUI.Label(new Rect(body.x + 12f, body.y + 6f, body.width - 24f, 24f),
                star.Name + " | SYSTEM TELEMETRY", heading);
            float infoWidth = Mathf.Min(190f, body.width * 0.36f);
            float side = Mathf.Max(1f, Mathf.Min(body.width - infoWidth - 36f, body.height - 92f));
            var map = new Rect(body.x + 12f, body.y + 34f, side, side);
            GUI.Box(map, GUIContent.none);
            float half = side * 0.5f;
            float scale = half * 0.92f / extent;
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && map.Contains(Event.current.mousePosition))
            {
                SelectNpc(NpcAtMap(Event.current.mousePosition - map.position, center, scale, half, half, radius, system));
                Event.current.Use();
            }
            int active = 0, relativistic = 0, docked = 0;
            GUI.BeginGroup(map);
            var grid = new Color(0.25f, 0.55f, 0.65f, 0.22f);
            DrawRadarLine(new Rect(half - 0.5f, 0f, 1f, side), grid);
            DrawRadarLine(new Rect(0f, half - 0.5f, side, 1f), grid);
            DrawRadarCircle(half, half, radius * scale, grid);
            foreach (var obj in galaxy.Bodies)
            {
                if (obj.SystemIndex != system || obj.Parent == null || obj.OrbitRadius <= 0f ||
                    (obj.Kind != GalaxyChunkPrototype.BodyKind.RockyPlanet &&
                     obj.Kind != GalaxyChunkPrototype.BodyKind.GasGiant &&
                     obj.Kind != GalaxyChunkPrototype.BodyKind.Moon)) continue;
                Vector3 p = obj.Parent.Position - center;
                DrawRadarCircle(half + p.x * scale, half - p.z * scale,
                    obj.OrbitRadius * scale, grid);
            }
            foreach (var obj in galaxy.Bodies)
            {
                if (obj.SystemIndex != system) continue;
                Vector3 p = obj.Position - center;
                float x = half + p.x * scale, y = half - p.z * scale;
                float size = Mathf.Max(2f, obj.Radius * scale);
                DrawRadarDisc(x, y, size, obj.Tint);
                if (obj.Kind == GalaxyChunkPrototype.BodyKind.Station ||
                    obj.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge)
                {
                    DrawRadarCircle(x, y, Mathf.Max(4f, size + 2f), obj.Tint);
                    if (obj == dockedStation)
                        DrawRadarCircle(x, y, 8f, new Color(0.25f, 1f, 0.9f));
                    GUI.Label(new Rect(x + 5f, y - 16f, Mathf.Max(0f, side - x - 5f), 18f), obj.Name);
                }
            }
            if (worldTraffic != null)
            {
                float frameOffset = Mathf.Max(0f, Time.time - Time.fixedTime);
                foreach (var npc in worldTraffic.Ships)
                {
                    Vector3 p = worldTraffic.RenderPosition(npc, frameOffset) - center;
                    // Local traffic currently stays in its home system; also
                    // include visitors physically within the system boundary.
                    if (npc.Home.SystemIndex != system && p.sqrMagnitude > radius * radius) continue;
                    if (npc.State == WorldTraffic.State.Docked) { docked++; continue; }
                    float x = half + p.x * scale, y = half - p.z * scale;
                    if (x < 0f || y < 0f || x > side || y > side) continue;
                    active++;
                    if (npc.Relativistic) relativistic++;
                    Color tint = npc.Relativistic ? new Color(0.55f, 0.8f, 1f) :
                        new Color(0.95f, 0.85f, 0.42f);
                    DrawRadarLine(new Rect(x - 2f, y - 2f, 4f, 4f), tint);
                    if (npc == selectedNpc) DrawRadarCircle(x, y, 7f, Color.white);
                    if (npc.Velocity.sqrMagnitude > 0.01f)
                    {
                        Vector3 d = npc.Velocity.normalized;
                        DrawRadarLine(new Rect(x + d.x * 6f - 1f, y - d.z * 6f - 1f, 2f, 2f), tint);
                    }
                    if (new Rect(x - 5f, y - 5f, 10f, 10f).Contains(Event.current.mousePosition))
                        GUI.Label(new Rect(Mathf.Clamp(x + 6f, 0f, Mathf.Max(0f, side - 145f)),
                            Mathf.Clamp(y + 6f, 0f, Mathf.Max(0f, side - 20f)), 145f, 20f),
                            npc.Definition.displayName + " #" + npc.Id);
                }
            }
            Vector3 player = ship.position - center;
            DrawRadarLine(new Rect(half + player.x * scale - 2f,
                half - player.z * scale - 2f, 4f, 4f), new Color(0.25f, 1f, 0.9f));
            GUI.EndGroup();
            if (selectedNpc != null)
                DrawNpcInfo(new Rect(map.xMax + 8f, map.y, body.xMax - map.xMax - 20f, NpcInfoHeight));
            GUI.Label(new Rect(body.x + 12f, map.yMax + 3f, body.width - 24f, 20f),
                "Live ships: " + active + "   RD: " + relativistic + "   Docked: " + docked);
            GUI.Label(new Rect(body.x + 12f, map.yMax + 23f, body.width - 24f, 20f),
                "Gold: sublight   Blue: RD   Cyan: your ship");
        }

    }
}
