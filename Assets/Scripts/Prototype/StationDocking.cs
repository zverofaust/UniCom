using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    // Docking is a persistent ship state. The UI is intentionally separate from
    // the navigation window and from the future station economy implementation.
    public sealed partial class SpaceMovementPrototype
    {
        private enum DockPage { Overview, Market, Hangar, Contacts, IllicitActivities, Bank }
        private enum DockMarketTab { Commodities, Consumables, Ships, MarketLeads }
        private int hangarTab;
        private DockPage dockPage = DockPage.Overview;
        private DockMarketTab dockMarketTab = DockMarketTab.Commodities;
        private Vector3 dockedShipPosition;
        private Quaternion dockedShipRotation;
        private const float DockedShipOffset = 34f;
        private bool dockingWindowMinimized;
        private Vector2? dockingPosition;

        // Expose these for future combat and standing systems. Docking itself
        // does not implement invulnerability or a reputation simulation.
        public bool IsDocked => dockedStation != null;
        public bool IsProtectedByStation => IsDocked;
        public GalaxyChunkPrototype.Body DockedStation => dockedStation;
        // Standing is stored in integer hundredths (-1000 to +1000). Legacy field names retained.
        private int federationStandingTenths;
        public float FederationStanding => federationStandingTenths / 100f;
        public int FederationStandingTenths => federationStandingTenths;
        public void SetFederationStanding(float standing)
        {
            federationStandingTenths = Mathf.RoundToInt(Mathf.Clamp(standing, -10f, 10f) * 100f);
            if (federationStandingTenths > IllicitStandingThresholdTenths && dockPage == DockPage.IllicitActivities)
                dockPage = DockPage.Overview;
        }

        private void AdjustStandingFromGameplay(int hundredths,string reason)
        {
            int before=federationStandingTenths;
            SetFederationStanding((before+hundredths)/100f);
            int actual=federationStandingTenths-before;
            if(actual!=0)Log(ShipLog.Category.Intelligence,"Standing "+(actual/100f).ToString("+0.00;-0.00")+" ("+reason+").");
        }
        private bool StationDockPermitted(GalaxyChunkPrototype.Body station)
        {
            if(station==null || station.Kind!=GalaxyChunkPrototype.BodyKind.Station)return false;
            if(station.StationType==GalaxyChunkPrototype.StationArchetype.BanditOutpost)return false;
            return station.StationType!=GalaxyChunkPrototype.StationArchetype.PirateHaven || FederationStanding<=-5f;
        }
        private bool CheckStationDockPermission(GalaxyChunkPrototype.Body station)
        {
            if(StationDockPermitted(station))return true;
            Log(ShipLog.Category.Warning,"Docking refused: "+station.Name+".");
            return false;
        }
        private void EnterStationDock(GalaxyChunkPrototype.Body station)
        {
            if (station == null || station.Kind != GalaxyChunkPrototype.BodyKind.Station || !CheckStationDockPermission(station)) return;
            bankWithdrawalAmountText="";
            bankPageScroll=Vector2.zero;
            EndShipInteractions(true);
            dockedStation = station;
            recoveryOffer=lifepodActive;
            RaiseWindow(7);
            Log(ShipLog.Category.Navigation,"Docking complete: "+station.Name+".");
            ResetMarketSelection();
            dockPage = DockPage.Overview;
            bankAmountText="";
            illicitTab=IllicitTab.RobStation;
            ResetHackSession();
            hangarTab=0;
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
            appliedConventionalThrust = false;
            foreach(var trail in contrails) if(trail!=null)trail.Clear();
            SetPlayerHullVisible(false);
            selectedNpc = null;
            selectedNavigationBody = station;
            NotifyMissionsDocked(station);
        }

        private void MaintainDockedShip()
        {
            if (!IsDocked || ship == null) return;
            ship.position = dockedShipPosition;
            ship.rotation = dockedShipRotation;
            // Rolls the station's board on docking, and again when it expires while docked (#71).
            CurrentJobBoard();
            velocity = Vector3.zero;
            angularVelocity = 0f;
            forwardInput = lateralInput = rotationInput = 0f;
            brakeInput = true;
        }

        private void UndockFromStation()
        {
            if (!IsDocked) return;
            ResetMarketSelection();
            Log(ShipLog.Category.Navigation,"Undocking initiated: "+dockedStation.Name+".");
            BeginStationDeparture(dockedStation);
            ResetHackSession();
            dockedStation = null;
            dockingWindowMinimized = false;
            brakeInput = false;
        }

        private static string StationLogoName(GalaxyChunkPrototype.Body station)
        {
            if (station.Name == "Unity Stardock" && station.SystemIndex == 0)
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
                case GalaxyChunkPrototype.StationArchetype.PirateHaven:
                    return GalaxyChunkPrototype.PirateOutfitLogoName(station.Outfit);
                case GalaxyChunkPrototype.StationArchetype.BanditOutpost:
                    return "Logo_Outlaw"; // optional artwork; existing fallback if unavailable
                default:
                    return "Logo_Unicom";
            }
        }

        private static string StationOwnerName(GalaxyChunkPrototype.Body station)
        {
            if (station.Name == "Unity Stardock" && station.SystemIndex == 0) return "UniCom";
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
                case GalaxyChunkPrototype.StationArchetype.PirateHaven: return GalaxyChunkPrototype.PirateOutfitName(station.Outfit);
                case GalaxyChunkPrototype.StationArchetype.BanditOutpost: return "Bandits";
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
            return FloatingRect(dockingPosition,new Rect((Screen.width - width) * 0.5f, y, width, height));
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
            var outer = DragPanel(DockingWindowRect(),7,ref dockingPosition,40);
            float width = outer.width, height = outer.height;
            DrawOpaqueDockingBackground(outer);
            GUI.Box(outer, GUIContent.none);
            if(transactionOrder!=null){DrawCommodityTransaction(outer);return;}
            if(shipPurchase!=null){DrawShipPurchase(outer);return;}
            if(pendingModule!=null){DrawModuleConfirmation(outer);return;}
            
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

            dockingWindowMinimized=false;
            float contentY = outer.y + 110f;
            float contentHeight = height - 122f;
            float menuWidth = 170f;
            var menu = new Rect(outer.x + 8f, contentY, menuWidth, contentHeight);
            var body = new Rect(menu.xMax + 8f, contentY,
                width - menuWidth - 32f, contentHeight);
            GUI.Box(menu, GUIContent.none);
            GUI.Box(body, GUIContent.none);
            string[] menuNames = { "Overview", "Market", "Hangar", "Contacts", "Illicit Activities", "Bank" };
            bool hasBank=HasBank(dockedStation);
            bool hasIllicit=IllicitAccess;
            int shown=3+(HasHangar(dockedStation)?1:0)+(hasIllicit?1:0)+(hasBank?1:0);
            int menuRow=0;
            float menuPitch=Mathf.Min(40f,Mathf.Max(1f,(menu.height-65f)/shown));
            for (int i = 0; i < menuNames.Length; i++)
            {
                var item = (DockPage)i;
                if(item==DockPage.Hangar&&!HasHangar(dockedStation)||item==DockPage.IllicitActivities&&!hasIllicit||item==DockPage.Bank&&!hasBank)continue;
                if (GUI.Toggle(new Rect(menu.x+8f,menu.y+12f+menuRow*menuPitch,menu.width-16f,Mathf.Min(34f,Mathf.Max(1f,menuPitch-4f))),dockPage==item,menuNames[i],"Button"))
                    dockPage=item;
                menuRow++;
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
                string stationType = dockedStation.Name == "Unity Stardock" ? "Terminus Station" :
                    GalaxyChunkPrototype.StationArchetypeNames[(int)dockedStation.StationType];
                string economy = dockedStation.StationType==GalaxyChunkPrototype.StationArchetype.PirateHaven ? "Level 3" : host == null ? "Unknown" : host.ColonyLevel == 0 ?
                    "Uncolonized" : "Level " + host.ColonyLevel;
                GUI.Label(new Rect(x, y + 38f, w, 22f), "NAME: " + dockedStation.Name);
                GUI.Label(new Rect(x, y + 65f, w, 22f), "TYPE: " + stationType);
                GUI.Label(new Rect(x, y + 92f, w, 22f), "OWNERSHIP: " +
                    StationOwnerName(dockedStation));
                GUI.Label(new Rect(x, y + 119f, w, 22f), "ECONOMY: " + economy);
                GUI.Label(new Rect(x, y + 165f, w, 26f), "Services", heading);
                GUI.Label(new Rect(x, y + 199f, w, 65f),
                    (HasHangar(dockedStation) ? "Market, Hangar and Contacts." : "Market and Contacts. No Hangar.")+(hasBank?" Commonwealth Galactic Bank.":""), paragraph);
            }
            else if (dockPage == DockPage.Market)
            {
                string[] tabs={"Commodities","Consumables","Ships","Market Leads"};
                float tw=w/4f;
                if(dockMarketTab==DockMarketTab.Ships&&!HasHangar(dockedStation))dockMarketTab=DockMarketTab.Commodities;
                for(int i=0;i<4;i++){
                    Rect tab=new Rect(x+i*tw,y,tw-2,32);
                    bool available=(DockMarketTab)i!=DockMarketTab.Ships||HasHangar(dockedStation);
                    bool old=GUI.enabled;GUI.enabled=old&&available;
                    if(GUI.Toggle(tab,dockMarketTab==(DockMarketTab)i,tabs[i],"Button")&&available)dockMarketTab=(DockMarketTab)i;
                    GUI.enabled=old;if(!available)QueueHudTooltip(tab,"Service Unavailable");
                }
                var area=new Rect(x,y+40,w,body.yMax-y-46);
                if(dockMarketTab==DockMarketTab.Commodities)DrawCommodityMarket(area);
                else if(dockMarketTab==DockMarketTab.Ships)
                {
                    if(HasHangar(dockedStation))DrawShipMarket(area);
                    else GUI.Label(area,"No ships available at this station.");
                }
                else if(dockMarketTab==DockMarketTab.Consumables)DrawModuleConsumables(area);
                else DrawMarketLeads(area);
            }
            else if (dockPage == DockPage.Hangar && HasHangar(dockedStation))
            {
                string[] tabs={"Maintenance","Upgrades","Modules"};
                float tw=w/3f;
                for(int i=0;i<3;i++)
                    if(GUI.Toggle(new Rect(x+i*tw,y,tw-2,32),hangarTab==i,tabs[i],"Button"))hangarTab=i;
                var area=new Rect(x,y+40,w,body.yMax-y-46);
                if(hangarTab==0)DrawHangarMaintenance(area);
                else if(hangarTab==1)DrawShipUpgrades(area);
                else DrawModules(area);
            }
            else if (dockPage == DockPage.Contacts)
            {
                DrawStationContacts(body);
            }
            else if (dockPage == DockPage.IllicitActivities&&hasIllicit)
            {
                DrawIllicitActivities(body,heading,paragraph);
            }
            else if(dockPage==DockPage.Bank&&hasBank)
            {
                DrawBankPage(new Rect(x,y,w,body.yMax-y-8f),heading,paragraph);
            }
            else dockPage=DockPage.Overview;
            if (GUI.Button(new Rect(menu.x + 8f, menu.yMax - 49f,
                menu.width - 16f, 41f), "UNDOCK"))
                UndockFromStation();
        }
    }
}
