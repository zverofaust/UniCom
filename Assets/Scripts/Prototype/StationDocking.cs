using UnityEngine;

namespace UniCom.Prototype
{
    // Docking is a persistent ship state. The UI is intentionally separate from
    // the navigation window and from the future station economy implementation.
    public sealed partial class SpaceMovementPrototype
    {
        private enum DockPage { Overview, Market, Hangar, Contacts, SystemTelemetry, CriminalActivity, Bank }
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
        // Standing is stored as integer tenths; reputation changes remain gradual.
        private int federationStandingTenths;
        public float FederationStanding => federationStandingTenths / 10f;
        public int FederationStandingTenths => federationStandingTenths;
        public void SetFederationStanding(float standing)
        {
            federationStandingTenths = Mathf.RoundToInt(Mathf.Clamp(standing, -100f, 100f) * 10f);
            if (federationStandingTenths > -250 && dockPage == DockPage.CriminalActivity)
                dockPage = DockPage.Overview;
        }

        private void EnterStationDock(GalaxyChunkPrototype.Body station)
        {
            if (station == null || station.Kind != GalaxyChunkPrototype.BodyKind.Station) return;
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
            ResetMarketSelection();
            Log(ShipLog.Category.Navigation,"Undocking initiated: "+dockedStation.Name+".");
            BeginStationDeparture(dockedStation);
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
            string[] menuNames = { "Overview", "Market", "Hangar", "Contacts", "System Telemetry", "Criminal Activity", "Bank" };
            bool hasBank=HasBank(dockedStation);
            int shown=4+(HasHangar(dockedStation)?1:0)+(federationStandingTenths<=-250?1:0)+(hasBank?1:0);
            int menuRow=0;
            float menuPitch=Mathf.Min(40f,Mathf.Max(1f,(menu.height-65f)/shown));
            for (int i = 0; i < menuNames.Length; i++)
            {
                var item = (DockPage)i;
                if(item==DockPage.Hangar&&!HasHangar(dockedStation)||item==DockPage.CriminalActivity&&federationStandingTenths>-250||item==DockPage.Bank&&!hasBank)continue;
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
                string economy = host == null ? "Unknown" : host.ColonyLevel == 0 ?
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
            else if (dockPage == DockPage.SystemTelemetry)
            {
                DrawSystemTelemetry(body, heading);
            }
            else if(dockPage==DockPage.Bank&&hasBank)
            {
                DrawBankPage(new Rect(x,y,w,body.yMax-y-8f),heading,paragraph);
            }
            else
            {
                GUI.Label(new Rect(x, y, w, 26f), "Criminal Activity", heading);
                GUI.Label(new Rect(x, y + 38f, w, 110f),
                    "Credit robbery, commodity theft, black market access and illegal " +
                    "missions will be available here once the criminal systems exist.", paragraph);
            }
            if (GUI.Button(new Rect(menu.x + 8f, menu.yMax - 49f,
                menu.width - 16f, 41f), "UNDOCK"))
                UndockFromStation();
        }
        private string bankAmountText="";
        private static bool HasBank(GalaxyChunkPrototype.Body station)=>station!=null&&station.Kind==GalaxyChunkPrototype.BodyKind.Station&&
            (IsUniversalServiceStation(station)||station.StationType==GalaxyChunkPrototype.StationArchetype.CommercialHub);
        private string bankWithdrawalAmountText="";
        private Vector2 bankPageScroll;

        private static string BankCreditLabel(long amount)=>amount.ToString("N0")+" ₵";
        private long BankTransferMaximum(bool deposit)
        {
            long source=deposit?playerCredits:playerBankCredits;
            long destination=deposit?playerBankCredits:playerCredits;
            return System.Math.Max(0L,System.Math.Min(source,long.MaxValue-destination));
        }
        private static bool ValidBankAmount(string text,long maximum,out long amount)
        {
            return long.TryParse(text,out amount)&&amount>0&&amount<=maximum;
        }
        private bool CompleteBankTransfer(bool deposit,long amount)
        {
            if(!IsDocked||!HasBank(dockedStation)||amount<=0||amount>BankTransferMaximum(deposit))return false;
            if(deposit){playerCredits-=amount;playerBankCredits+=amount;}
            else{playerBankCredits-=amount;playerCredits+=amount;}
            Log(ShipLog.Category.Commerce,"CGB "+(deposit?"deposit: ":"withdrawal: ")+BankCreditLabel(amount)+".");
            return true;
        }
        private void DrawBankBalanceRow(Rect row,string account,string balance,GUIStyle label,GUIStyle value)
        {
            float divider=row.width*.56f;
            DrawReadoutInset(new Rect(row.x,row.y,divider-1f,row.height));
            DrawReadoutInset(new Rect(row.x+divider,row.y,row.width-divider,row.height));
            GUI.Label(new Rect(row.x+8f,row.y,divider-16f,row.height),account,label);
            GUI.Label(new Rect(row.x+divider+8f,row.y,row.width-divider-16f,row.height),balance,value);
        }
        private void DrawBankTransferPanel(Rect panel,bool deposit,ref string amountText)
        {
            DrawReadoutInset(panel);
            float x=panel.x+10f,y=panel.y+5f,w=panel.width-20f;
            var title=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,fontSize=13};
            var right=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleRight,fontSize=11,clipping=TextClipping.Clip};
            long maximum=BankTransferMaximum(deposit);
            float labelWidth=Mathf.Min(120f,w*.36f);
            float maxWidth=Mathf.Min(56f,w*.22f);
            GUI.Label(new Rect(x,y,w*.5f,22f),deposit?"Deposit":"Withdrawal",title);
            GUI.Label(new Rect(x+w*.5f,y,w*.5f,22f),"Available: "+BankCreditLabel(maximum),right);
            GUI.Label(new Rect(x,y+27f,labelWidth,24f),"Transfer Amount");
            bool old=GUI.enabled;
            GUI.enabled=old&&maximum>0;
            amountText=GUI.TextField(new Rect(x+labelWidth,y+26f,Mathf.Max(1f,w-labelWidth-maxWidth-8f),26f),amountText??"",19);
            if(GUI.Button(new Rect(x+w-maxWidth,y+26f,maxWidth,26f),"Max")){
                amountText=maximum.ToString();GUI.FocusControl(null);
            }
            long entered;
            long.TryParse(amountText,out entered);
            // A normalized slider avoids float overflow and preserves exact
            // integer text unless the player actually moves the slider.
            float fraction=maximum>0?(float)((decimal)System.Math.Max(0L,System.Math.Min(entered,maximum))/maximum):0f;
            float slider=GUI.HorizontalSlider(new Rect(x,y+61f,w,18f),fraction,0f,1f);
            if(slider!=fraction){
                decimal selected=(decimal)Mathf.Clamp01(slider)*maximum;
                amountText=((long)System.Math.Round(selected,0,System.MidpointRounding.AwayFromZero)).ToString();
                GUI.FocusControl(null);
            }
            bool valid=ValidBankAmount(amountText,maximum,out long amount);
            GUI.enabled=old&&valid;
            float buttonWidth=Mathf.Min(170f,w);
            if(GUI.Button(new Rect(x+w-buttonWidth,panel.yMax-32f,buttonWidth,27f),"Complete Transaction")&&CompleteBankTransfer(deposit,amount))
                amountText="";
            GUI.enabled=old;
        }
        private void DrawBankPage(Rect area,GUIStyle heading,GUIStyle paragraph)
        {
            // Both transaction panels remain usable in shorter station windows.
            const float contentHeight=418f;
            float width=Mathf.Max(1f,area.width-(area.height<contentHeight?18f:0f));
            bankPageScroll=GUI.BeginScrollView(area,bankPageScroll,new Rect(0,0,width,contentHeight),false,area.height<contentHeight);
            GUI.Label(new Rect(0,0,width,26f),"Commonwealth Galactic Bank (CGB)",heading);
            var tableHeader=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,fontSize=11};
            var headerRight=new GUIStyle(tableHeader){alignment=TextAnchor.MiddleRight};
            var accountStyle=new GUIStyle(GUI.skin.label){fontSize=12};
            var balanceStyle=new GUIStyle(accountStyle){alignment=TextAnchor.MiddleRight,fontStyle=FontStyle.Bold};
            DrawBankBalanceRow(new Rect(0,32f,width,22f),"ACCOUNT","BALANCE",tableHeader,headerRight);
            DrawBankBalanceRow(new Rect(0,55f,width,26f),"CGB Balance",BankCreditLabel(playerBankCredits),accountStyle,balanceStyle);
            DrawBankBalanceRow(new Rect(0,82f,width,26f),"Shipboard Credits",BankCreditLabel(playerCredits),accountStyle,balanceStyle);
            DrawBankTransferPanel(new Rect(0,118f,width,124f),true,ref bankAmountText);
            DrawBankTransferPanel(new Rect(0,250f,width,124f),false,ref bankWithdrawalAmountText);
            GUI.Label(new Rect(0,382f,width,36f),"Credits deposited with CGB remain safe if your ship is destroyed. Shipboard credits are lost on destruction.",paragraph);
            GUI.EndScrollView();
        }
        private Vector2 telemetryPan;
        private float telemetryZoom=1f;
        private int telemetrySystem=-1;
        private bool telemetryDragging;

        private void DrawTelemetryLegend(Rect rect)
        {
            DrawOpaqueDockingBackground(rect);
            GUI.Box(rect,"LEGEND");
            string[] labels={"Small Craft","Medium Ships","Large Ships","Transports","Freighters",
                "Stations","Jump Bridges","UniCom","Civilian","Planets","Moons","Stars"};
            int[] glyphs={0,1,2,22,23,3,4,7,8,11,12,13};
            float row=Mathf.Min(22f,Mathf.Max(1f,(rect.height-30f)/labels.Length));
            var style=new GUIStyle(GUI.skin.label){fontSize=row>=18f?12:10};
            GUI.BeginGroup(rect);
            for(int i=0;i<labels.Length;i++)
            {
                float y=26f+i*row;
                DrawLegendGlyph(glyphs[i],17f,y+row*.5f,Mathf.Min(15f,row));
                GUI.Label(new Rect(30f,y,rect.width-36f,row),labels[i],style);
            }
            GUI.EndGroup();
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

            if(telemetrySystem!=system)
            {
                telemetrySystem=system;telemetryPan=Vector2.zero;telemetryZoom=1f;telemetryDragging=false;
            }
            var map = new Rect(body.x + 4f, body.y + 4f, body.width - 8f, body.height - 8f);
            float side = Mathf.Max(1f, Mathf.Min(map.width, map.height));
            float cx = map.width * 0.5f, cy = map.height * 0.5f;
            float legendWidth=Mathf.Min(Mathf.Clamp(map.width*.24f,145f,220f),map.width-16f);
            float legendHeight=Mathf.Min(330f,Mathf.Max(1f,map.height-40f));
            var legend=new Rect(map.x+8f,map.y+8f,legendWidth,legendHeight);
            bool overLegend = legend.Contains(Event.current.mousePosition);
            GUI.Box(map, GUIContent.none);
            float half = side * 0.5f;
            Event e=Event.current;
            bool overMap=map.Contains(e.mousePosition) && !overLegend;
            if(e.type==EventType.ScrollWheel && overMap)
            {
                telemetryZoom=Mathf.Clamp(telemetryZoom*Mathf.Pow(1.12f,-e.delta.y),1f,12f);
                e.Use();
            }
            float scale = half * 0.92f / extent * telemetryZoom;
            if(e.type==EventType.MouseDown && e.button==0 && overMap)
            { telemetryDragging=true;e.Use(); }
            else if(e.type==EventType.MouseDrag && e.button==0 && telemetryDragging)
            { telemetryPan+=new Vector2(-e.delta.x/scale,e.delta.y/scale);e.Use(); }
            else if(e.type==EventType.MouseUp && e.button==0 && telemetryDragging)
            { telemetryDragging=false;e.Use(); }
            telemetryPan=Vector2.ClampMagnitude(telemetryPan,extent*(1f-1f/telemetryZoom));
            cx-=telemetryPan.x*scale;cy+=telemetryPan.y*scale;
            int active = 0, relativistic = 0, docked = 0;
            GUI.BeginGroup(map);
            string hoverName = null;
            float hoverDistance = float.PositiveInfinity;
            Vector2 mouse = Event.current.mousePosition;
            var grid = new Color(0.25f, 0.55f, 0.65f, 0.22f);
            {
                DrawRadarLine(new Rect(cx - 0.5f, 0f, 1f, map.height), grid);
                DrawRadarLine(new Rect(0f, cy - 0.5f, map.width, 1f), grid);
                DrawRadarCircle(cx, cy, radius * scale, grid);
            }
            foreach (var obj in galaxy.Bodies)
            {
                if (obj.SystemIndex != system || obj.Parent == null || obj.OrbitRadius <= 0f ||
                    (obj.Kind != GalaxyChunkPrototype.BodyKind.RockyPlanet &&
                     obj.Kind != GalaxyChunkPrototype.BodyKind.GasGiant &&
                     obj.Kind != GalaxyChunkPrototype.BodyKind.Moon)) continue;
                Vector3 p = obj.Parent.Position - center;
                DrawRadarCircle(cx + p.x * scale, cy - p.z * scale,
                    obj.OrbitRadius * scale, grid);
            }
            foreach (var obj in galaxy.Bodies)
            {
                if (obj.SystemIndex != system) continue;
                Vector3 p = obj.Position - center;
                float x = cx + p.x * scale, y = cy - p.z * scale;
                float size = MapBodySize(obj,scale)*.5f;
                if(x+size<0f || y+size<0f || x-size>map.width || y-size>map.height)continue;
                DrawMapBody(obj,x,y,size*2f);
                float hit = Vector2.Distance(mouse, new Vector2(x, y));
                if (!overLegend && hit <= Mathf.Max(6f, size + 2f) && hit < hoverDistance)
                { hoverDistance = hit; hoverName = obj.Name; }
                if (obj.Kind == GalaxyChunkPrototype.BodyKind.Station ||
                    obj.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge)
                {

                    if (obj == dockedStation)
                        DrawRadarCircle(x, y, 8f, new Color(0.25f, 1f, 0.9f));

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
                    if (p.sqrMagnitude > extent * extent) continue;
                    if (npc.State == WorldTraffic.State.Jumping) continue;
                    if (npc.State == WorldTraffic.State.Docked) { docked++; continue; }
                    float x = cx + p.x * scale, y = cy - p.z * scale;
                    active++;
                    if (npc.Relativistic) relativistic++;
                    if(x<0f || y<0f || x>map.width || y>map.height)continue;
                    Color tint=npc.Affiliation==WorldTraffic.Npc.Allegiance.UniCom ? UniComMapColor : NeutralMapColor;
                    MapGlyph glyph=ShipMapGlyph(npc.Definition.shipType);
                    DrawMapGlyph(glyph,x,y,glyph==MapGlyph.Light ? 9f : glyph==MapGlyph.Large || glyph==MapGlyph.Freighter ? 14f : 12f,tint,NpcMapAngle(npc));
                    float hit = Vector2.Distance(mouse, new Vector2(x, y));
                    if (!overLegend && hit <= 6f && hit < hoverDistance)
                    { hoverDistance = hit; hoverName = npc.Definition.displayName + "-class"; }
                }
            }
            Vector3 player = ship.position - center;
            Vector2 playerPoint = new Vector2(cx + player.x * scale, cy - player.z * scale);
            DrawMapGlyph(MapGlyph.Player,playerPoint.x,playerPoint.y,12f,new Color(.35f,.92f,1f),Mathf.Atan2(ship.forward.x,ship.forward.z)*Mathf.Rad2Deg);
            float playerHit = Vector2.Distance(mouse, playerPoint);
            if (!overLegend && playerHit <= 6f && playerHit < hoverDistance)
                hoverName = "Your ship";
            if (hoverName != null)
            {
                float labelWidth = Mathf.Min(map.width, Mathf.Max(90f, GUI.skin.label.CalcSize(new GUIContent(hoverName)).x + 12f));
                var tooltip = new Rect(Mathf.Clamp(mouse.x + 9f, 0f, Mathf.Max(0f, map.width - labelWidth)),
                    Mathf.Clamp(mouse.y + 9f, 0f, Mathf.Max(0f, map.height - 24f)), labelWidth, 24f);
                DrawOpaqueDockingBackground(tooltip);
                GUI.Box(tooltip, hoverName);
            }
            GUI.EndGroup();
            DrawTelemetryLegend(legend);
            GUI.Label(new Rect(map.x+8f,map.yMax-24f,map.width-16f,20f),
                "Live: "+active+"   RD: "+relativistic+"   Docked: "+docked);

        }

    }
}
