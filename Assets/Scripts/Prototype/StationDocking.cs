using UnityEngine;

namespace UniCom.Prototype
{
    // Docking is a persistent ship state. The UI is intentionally separate from
    // the navigation window and from the future station economy implementation.
    public sealed partial class SpaceMovementPrototype
    {
        private enum DockPage { Overview, Market, Hangar, Contacts, CriminalActivity }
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
            if (GUI.Button(new Rect(outer.x + 8f, outer.y + 8f, 25f, 25f),
                dockingWindowMinimized ? "+" : "-"))
                dockingWindowMinimized = !dockingWindowMinimized;
            if (dockingWindowMinimized &&
                GUI.Button(new Rect(outer.xMax - 34f, outer.y + 8f, 25f, 25f), "+"))
                dockingWindowMinimized = false;
            float headerHeight = 94f;
            GUI.Box(new Rect(outer.x + 8f, outer.y + 8f, width - 16f, headerHeight), GUIContent.none);
            var portrait = new Rect(outer.x + 18f, outer.y + 17f, 76f, 76f);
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
            string[] menuNames = { "Overview", "Market", "Hangar", "Contacts", "Criminal Activity" };
            int shown = federationStanding <= -25 ? 5 : 4;
            for (int i = 0; i < shown; i++)
            {
                var item = (DockPage)i;
                if (GUI.Toggle(new Rect(menu.x + 8f, menu.y + 12f + i * 40f,
                    menu.width - 16f, 34f), dockPage == item, menuNames[i], "Button"))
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
    }
}
