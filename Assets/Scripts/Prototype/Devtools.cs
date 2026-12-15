using UnityEngine;

namespace UniCom.Prototype
{
    // Developer tools for the project owner; to be removed for production.
    // TeleportTo stays in SensorDisplay.cs because the TransWarp module also uses it.
    public sealed partial class SpaceMovementPrototype
    {
        private bool developmentNightShadows = true;
        private bool devtoolsVisible;
        private bool showAllStellarObjects;
        private Rect GlobalDevtoolsButton => new Rect(Screen.width-104f,2f,100f,PlayerStatusBarHeight-4f);
        private bool freeStuff;
        private Vector2? devtoolsPosition;
        private Rect GlobalDevtoolsPanel => FloatingRect(devtoolsPosition,new Rect(Screen.width-284f,PlayerStatusFullInset+6f,270f,658f));
        private void DrawGlobalDevtools()
        {
            int previousDepth=GUI.depth;
            GUI.depth=-100;
            devtoolsVisible=GUI.Toggle(GlobalDevtoolsButton,devtoolsVisible,"Devtools","Button");
            if(devtoolsVisible)
            {
                Rect panel=DragPanel(GlobalDevtoolsPanel,5,ref devtoolsPosition,0f);
                DrawOpaqueDockingBackground(panel);
                GUI.Box(panel,"DEVELOPER TOOLS");
                // Kept below the 32-pixel drag handle so that Copy stays clickable.
                DrawDevtoolsSeedRow(new Rect(panel.x+10,panel.y+33,250,25));
                float controlsTop=panel.y+33;
                Rect Row(float y)=>new Rect(panel.x+10,controlsTop+y,250,25);
                Rect Left(float y)=>new Rect(panel.x+10,controlsTop+y,123,25);
                Rect Right(float y)=>new Rect(panel.x+137,controlsTop+y,123,25);
                var heading=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,alignment=TextAnchor.LowerLeft};
                void Heading(float y,string text)=>GUI.Label(new Rect(panel.x+10,controlsTop+y,250,20),text,heading);

                Heading(25,"CAMERA & VIEWING");
                teleportEnabled=GUI.Toggle(Left(47),teleportEnabled,"Teleport","Button");
                if(GUI.Button(Right(47),"Freecam"))BeginFreecam();
                showAllStellarObjects=GUI.Toggle(Row(75),showAllStellarObjects,"Show All Stellar Objects","Button");
                bool unrestricted=GUI.Toggle(Row(103),unrestrictedCamera,"Unrestricted Camera");
                if(unrestricted!=unrestrictedCamera)SetUnrestrictedCamera(unrestricted);
                // Everything below sits one row lower than its figures say.
                controlsTop+=28;

                Heading(101,"SHIP & CLEANUP");
                bool enabled=GUI.enabled;
                GUI.enabled=enabled&&ship!=null&&activeShipDefinition!=null&&!playerWrecked&&!IsDocked&&!jumpTransitActive&&!stationManeuverActive;
                if(GUI.Button(Row(123),"Ship: "+(activeShipDefinition!=null?activeShipDefinition.displayName:"None")+"  ▼"))
                    playerShipDropdown=!playerShipDropdown;
                var durability=ship!=null?ship.GetComponent<ShipDurability>():null;
                GUI.enabled=enabled&&durability!=null;
                bool invincible=GUI.Toggle(Left(151),durability!=null&&durability.Invincible,"Invincible","Button");
                if(durability!=null)durability.Invincible=invincible;
                GUI.enabled=enabled;
                if(GUI.Button(Right(151),"Wreck Cleanup"))CleanupDestroyedShipWrecks();

                Heading(177,"ECONOMY & STANDING");
                if(GUI.Button(Left(199),"Inject Funds")){injectFundsOpen=true;injectFundsText="1000";}
                freeStuff=GUI.Toggle(Right(199),freeStuff,"Free Stuff","Button");
                GUI.Label(new Rect(panel.x+10,controlsTop+230,120,20),"Adjust Standing");
                if(GUI.Button(new Rect(panel.x+137,controlsTop+227,60,25),"-"))SetFederationStanding(FederationStanding-1f);
                if(GUI.Button(new Rect(panel.x+200,controlsTop+227,60,25),"+"))SetFederationStanding(FederationStanding+1f);

                Heading(253,"ENCOUNTERS");
                GUI.enabled=enabled&&worldTraffic!=null&&ship!=null&&!playerWrecked&&!jumpTransitActive;
                if(GUI.Button(Row(275),"Trigger Outlaw Raid")&&!worldTraffic.TriggerOutlawRaid(ship.position,out string raidResult))
                    Log(ShipLog.Category.Communications,raidResult);
                if(GUI.Button(Row(303),"Trigger Outlaw Attack")&&!worldTraffic.TriggerOutlawRaid(ship.position,out string attackResult,heavy:true))
                    Log(ShipLog.Category.Communications,attackResult);
                if(GUI.Button(Row(331),"Trigger Battle"))
                {
                    worldTraffic.TriggerBattle(ship.position,out string result);
                    Log(ShipLog.Category.Systems,result);
                }
                if(GUI.Button(Row(359),"Trigger Piracy"))
                {
                    worldTraffic.TriggerPiracy(ship.position,out string result);
                    Log(ShipLog.Category.Systems,result);
                }
                string[] distress={"SOS Real","SOS Sting","SOS Trap"};
                for(int kind=0;kind<distress.Length;kind++)
                {
                    if(!GUI.Button(new Rect(panel.x+10+kind*84,controlsTop+387,82,25),distress[kind]))continue;
                    worldTraffic.TriggerDistressCall(ship.position,kind,out string call);
                    Log(ShipLog.Category.Systems,call);
                }
                // A test ship for the NPC side of the Interdictor Generator (#78).
                if(GUI.Button(Left(415),"Spawn Interdictor"))
                {
                    var spawned=worldTraffic.SpawnTestEnemy(ShipCatalogue.SpriteOf("interdictor_cerberus_unicom"),ship.position,true,
                        WorldTraffic.Npc.Allegiance.UniCom,WorldTraffic.Organization.Navy);
                    Log(ShipLog.Category.Systems,spawned!=null?"Devtools: hostile UniCom Interdictor spawned.":"Devtools: no clear space to spawn an Interdictor.");
                }
                if(GUI.Button(Right(415),"Remove Spawned"))worldTraffic.RemoveTestEnemies();
                GUI.enabled=enabled;
                // The report windows and the traffic map share the centre of the screen, so only one is open.
                if(GUI.Button(Row(443),"Earnings Report"))
                {
                    earningsVisible=!earningsVisible;
                    economyReportVisible=trafficMapVisible=localLootVisible=false;
                }
                if(GUI.Button(Row(471),"Economy Report"))
                {
                    economyReportVisible=!economyReportVisible;
                    earningsVisible=trafficMapVisible=localLootVisible=false;
                }
                if(GUI.Button(Row(499),"Traffic Map"))
                {
                    trafficMapVisible=!trafficMapVisible;
                    earningsVisible=economyReportVisible=localLootVisible=false;
                }
                if(GUI.Button(Row(527),"Local Loot Tracker"))
                {
                    localLootVisible=!localLootVisible;
                    earningsVisible=economyReportVisible=trafficMapVisible=false;
                }
                if(GUI.Button(Row(555),"Incursion Here")&&ship!=null)StartIncursionHere();
                if(playerShipDropdown)DrawDeveloperShipSelection(panel);
                if(Event.current.isMouse&&panel.Contains(Event.current.mousePosition))Event.current.Use();
            }
            else
            {
                playerShipDropdown=false;
                if(draggingPanel==5)draggingPanel=0;
            }
            DrawEarningsReport();
            DrawEconomyReport();
            DrawTrafficMap();
            DrawLocalLootTracker();
            GUI.depth=previousDepth;
        }

        private float seedCopiedUntil;
        private void DrawDevtoolsSeedRow(Rect row)
        {
            var label=new Rect(row.x,row.y,row.width-76f,row.height);
            var button=new Rect(row.xMax-72f,row.y,72f,row.height);
            GUI.Label(label,galaxy==null?"Seed: no galaxy yet":"Seed: "+galaxy.GalaxySeed);
            bool enabled=GUI.enabled;
            GUI.enabled=enabled&&galaxy!=null;
            if(GUI.Button(button,Time.unscaledTime<seedCopiedUntil?"Copied":"Copy"))
            {
                GUIUtility.systemCopyBuffer=galaxy.GalaxySeed.ToString(System.Globalization.CultureInfo.InvariantCulture);
                seedCopiedUntil=Time.unscaledTime+2f;
            }
            GUI.enabled=enabled;
        }

        private bool playerShipDropdown;
        private Sprite[] developerShipSprites;
        private string[] developerShipLabels;
        private Vector2 developerShipScroll;
        private Rect DeveloperShipDropdownRect(Rect panel)
        {
            float bottom=Screen.height-HudHeight-8f;
            float width=Mathf.Min(310f,Mathf.Max(1f,panel.x-12f));
            float height=Mathf.Min(480f,Mathf.Max(1f,bottom-12f));
            return new Rect(Mathf.Max(4f,panel.x-width-6f),Mathf.Clamp(panel.y+40f,8f,Mathf.Max(8f,bottom-height)),width,height);
        }

        private void DrawDeveloperShipSelection(Rect panel)
        {
            if(developerShipSprites==null)
            {
                developerShipSprites=ShipCatalogue.Sprites();
                developerShipLabels=new string[developerShipSprites.Length];
                for(int i=0;i<developerShipSprites.Length;i++)
                {
                    var definition=ShipDefinition.Resolve(ShipCatalogue.IdOf(developerShipSprites[i]));
                    developerShipLabels[i]=definition.displayName+"-class ("+definition.shipType+")"+
                        (definition.unicomVariant?" [UniCom]":"");
                }
            }

            Rect list=DeveloperShipDropdownRect(panel);
            DrawOpaqueDockingBackground(list);GUI.Box(list,GUIContent.none);
            float contentWidth=Mathf.Max(1,list.width-20);
            developerShipScroll=GUI.BeginScrollView(list,developerShipScroll,new Rect(0,0,contentWidth,developerShipLabels.Length*24));
            bool enabled=GUI.enabled;
            GUI.enabled=enabled&&ship!=null&&!playerWrecked&&!IsDocked&&!jumpTransitActive&&!stationManeuverActive;
            for(int i=0;i<developerShipLabels.Length;i++)
            {
                if(!GUI.Button(new Rect(0,i*24,contentWidth,23),developerShipLabels[i]))continue;
                var runtime=ship.GetComponent<ShipSpriteRuntime>();
                if(runtime.SelectShip(ShipCatalogue.IdOf(developerShipSprites[i])))
                {
                    earnings.MarkDevtools();
                    lifepodActive=false;recoveryOffer=false;playerWrecked=false;
                    for(int power=0;power<systemPower.Length;power++)systemPower[power]=3;
                    ApplyShipDefinition(activeShipDefinition);
                    ClearCombatState();StopFlight();
                    combatShipId=null;EnsureCombatShip();
                    directionalShipId=null;playerMagazineCache.Clear();EnsureDirectionalPlayer();
                    runtime.SetShipVisible(true);
                }
                playerShipDropdown=false;
            }
            GUI.enabled=enabled;
            GUI.EndScrollView();
            if(Event.current.isMouse&&list.Contains(Event.current.mousePosition))Event.current.Use();
        }

        private bool injectFundsOpen;
        private string injectFundsText="1000";
        private void DrawInjectFunds()
        {
            float w=Mathf.Min(320f,Screen.width-20f);
            var rect=new Rect((Screen.width-w)*.5f,(Screen.height-154f)*.5f,w,154f);
            DrawOpaqueDockingBackground(rect);
            GUI.Box(rect,"INJECT FUNDS");
            GUI.Label(new Rect(rect.x+12f,rect.y+28f,w-24f,22f),"Credits to add:");
            injectFundsText=GUI.TextField(new Rect(rect.x+12f,rect.y+52f,w-24f,28f),injectFundsText,19);
            bool valid=long.TryParse(injectFundsText,out long amount)&&amount>0&&amount<=long.MaxValue-playerCredits;
            bool enabled=GUI.enabled;GUI.enabled=enabled&&valid;
            if(GUI.Button(new Rect(rect.x+12f,rect.y+92f,(w-30f)*.5f,32f),"Inject"))
            {playerCredits+=amount;earnings.MarkDevtools();injectFundsOpen=false;}
            GUI.enabled=enabled;
            if(GUI.Button(new Rect(rect.center.x+3f,rect.y+92f,(w-30f)*.5f,32f),"Cancel"))injectFundsOpen=false;
            if(Event.current.isMouse)Event.current.Use();
        }
        private bool OverGlobalDevtools(Vector2 point) =>
            injectFundsOpen || draggingPanel==5 || (earningsVisible && EarningsRect().Contains(point)) || (economyReportVisible && EconomyReportRect().Contains(point)) || (trafficMapVisible && TrafficMapRect().Contains(point)) || (localLootVisible && LocalLootRect().Contains(point)) ||GlobalDevtoolsButton.Contains(point) || (devtoolsVisible && (GlobalDevtoolsPanel.Contains(point)||(playerShipDropdown&&DeveloperShipDropdownRect(GlobalDevtoolsPanel).Contains(point))));
        private void DrawFleetDebugOverlay(Rect map, Rect bounds)
        {
            if (!showStandingFleets || !showAllStellarObjects || worldTraffic == null) return;

            foreach (var fleet in worldTraffic.RoamingFleetPositions())
            {
                float x = (fleet.x-bounds.xMin)/bounds.width*map.width;
                float y = (bounds.yMax-fleet.z)/bounds.height*map.height;
                if (x<0 || y<0 || x>map.width || y>map.height) continue;
                MapIconLibrary.Draw("starmap_fleet",x,y);
            }
        }
        private bool teleportEnabled;
        // Teleport onto a double-clicked ship or wreck, stopping just beside it.
        private bool TeleportBeside(int clicks,Vector3 target,float size)
        {
            if(!teleportEnabled||IsDocked||clicks<2)return false;
            Vector3 outward=ship.position-target;
            outward.y=0f;
            if(outward.sqrMagnitude<1f)outward=Vector3.right;
            TeleportTo(target+outward.normalized*(size*.5f+20f));
            return true;
        }
        public bool DevtoolsVisible => devtoolsVisible;
        private static readonly char[] DevelopmentBiomes = { 'D', 'H', 'K', 'L', 'M', 'O', 'Y' };
        private static readonly string[] DevelopmentBiomeLabels =
            { "D Airless", "H Desert", "K Barren", "L Ice", "M Temp.", "O Ocean", "Y Extreme" };

        private void DrawPlanetDevelopmentTools()
        {
            if (galaxy == null || selectedNavigationBody == null) return;
            var body = selectedNavigationBody;
            if (body.Kind == GalaxyChunkPrototype.BodyKind.Station)
            {
                DrawStationDevelopmentTools(body);
                return;
            }
            if (body.Kind != GalaxyChunkPrototype.BodyKind.RockyPlanet &&
                body.Kind != GalaxyChunkPrototype.BodyKind.Moon) return;

            const float x = 14f, width = 230f;
            float y = 174f;
            GUI.Box(new Rect(x, y, width, 290f), "PLANET DEVELOPMENT");
            GUI.Label(new Rect(x + 10f, y + 23f, width - 20f, 20f),
                body.Name);
            GUI.Label(new Rect(x + 10f, y + 46f, width - 20f, 18f), "Biome");
            int selectedBiome = System.Array.IndexOf(DevelopmentBiomes, body.PlanetClass);
            int chosenBiome = GUI.SelectionGrid(new Rect(x + 10f, y + 65f, width - 20f, 49f),
                selectedBiome, DevelopmentBiomeLabels, 4);
            if (chosenBiome >= 0 && chosenBiome < DevelopmentBiomes.Length &&
                chosenBiome != selectedBiome)
                galaxy.SetPlanetBiome(body, DevelopmentBiomes[chosenBiome]);

            GUI.Label(new Rect(x + 10f, y + 121f, width - 20f, 18f),
                "Colony Level: " + body.ColonyLevel);
            int chosenLevel = GUI.SelectionGrid(new Rect(x + 10f, y + 141f, width - 20f, 25f),
                body.ColonyLevel, new[] { "0", "1", "2", "3", "4", "5" }, 6);
            if (chosenLevel >= 0 && chosenLevel <= 5 &&
                chosenLevel != body.ColonyLevel)
                galaxy.SetColonyLevel(body, chosenLevel);

            GUI.Label(new Rect(x + 10f, y + 173f, width - 20f, 20f),
                "Overlay Strength: " + Mathf.RoundToInt(galaxy.ColonyOverlayStrength * 100f) + "%");
            float overlay = GUI.HorizontalSlider(new Rect(x + 10f, y + 196f, width - 20f, 18f),
                galaxy.ColonyOverlayStrength, 0f, 1f);
            GUI.Label(new Rect(x + 10f, y + 215f, width - 20f, 20f),
                "City Light Emission: " + Mathf.RoundToInt(galaxy.ColonyEmissionStrength * 100f) + "%");
            float emission = GUI.HorizontalSlider(new Rect(x + 10f, y + 238f, width - 20f, 18f),
                galaxy.ColonyEmissionStrength, 0f, 1f);
            if (!Mathf.Approximately(overlay, galaxy.ColonyOverlayStrength) ||
                !Mathf.Approximately(emission, galaxy.ColonyEmissionStrength))
                galaxy.SetColonyBlendSettings(overlay, emission);

            bool shadows = GUI.Toggle(new Rect(x + 10f, y + 260f, width - 20f, 22f),
                developmentNightShadows, "Night Shadows");
            if (shadows != developmentNightShadows)
            {
                developmentNightShadows = shadows;
                galaxy.SetNightShadows(shadows);
            }
        }
        private void DrawStationDevelopmentTools(GalaxyChunkPrototype.Body station)
        {
            const float x = 14f, width = 230f;
            float y = 174f;
            if (station.Name == "Unity Stardock" && station.SystemIndex == 0)
            {
                GUI.Box(new Rect(x, y, width, 76f), "STATION DEVELOPMENT");
                GUI.Label(new Rect(x + 10f, y + 24f, width - 20f, 22f), "Unity Stardock");
                GUI.Label(new Rect(x + 10f, y + 46f, width - 20f, 20f), "Fixed government station");
                return;
            }
            string[] options = galaxy.StationVisualNames(station);
            float height = 76f + Mathf.Ceil(options.Length / 2f) * 28f;
            GUI.Box(new Rect(x, y, width, height), "STATION DEVELOPMENT");
            GUI.Label(new Rect(x + 10f, y + 24f, width - 20f, 22f), station.Name);
            GUI.Label(new Rect(x + 10f, y + 46f, width - 20f, 20f),
                options.Length>1?"Artwork variant":"Type-specific artwork");
            if (options.Length == 0) return;
            if (options.Length == 1)
            {
                GUI.Label(new Rect(x+10f,y+69f,width-20f,28f),options[0]);
                return;
            }
            int chosen = GUI.SelectionGrid(new Rect(x + 10f, y + 69f,
                width - 20f, Mathf.Ceil(options.Length / 2f) * 28f),
                station.StationVisualType, options, 2);
            if (chosen != station.StationVisualType && chosen >= 0)
                galaxy.SetStationVisualType(station, chosen);
        }
    }
}
