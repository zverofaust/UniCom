using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Archetype = UniCom.Prototype.GalaxyChunkPrototype.StationArchetype;

namespace UniCom.Prototype
{
    // The game's side of the living economy: building it from the galaxy, and the developer
    // report window. Economy rules belong in EconomySimulation.cs. See Design/EconomyPlan.md.
    public sealed partial class SpaceMovementPrototype
    {
        private bool economyReportVisible;
        private EconomySimulation economy;
        private GalaxyChunkPrototype economyGalaxy;
        // Time added by the report's fast-forward buttons. It affects only the economy.
        private double economyFastForward;
        private Vector2 economyScroll;
        private string economyText="";
        private long economyTextCycle=-1;

        // Brought up to date only when read, so it costs nothing while the report is closed.
        private EconomySimulation CurrentEconomy()
        {
            if(galaxy==null)return null;
            if(economy==null||economyGalaxy!=galaxy)
            {
                economyGalaxy=galaxy;
                economyFastForward=0;
                economyTextCycle=-1;
                economyStateStale=true;
                economy=BuildEconomy(out var stations);
                AttachPirates(economy);
                BindMarkets(stations);
            }
            EnsurePirates();
            economy.AdvanceTo(marketTime+economyFastForward);
            pirates.AdvanceTo(marketTime+economyFastForward);
            // Station orders follow the economy each time it steps.
            if(economy.Cycles!=economyMarketCycle)
            {
                economyMarketCycle=economy.Cycles;
                foreach(var market in economyMarkets)market.SyncFromEconomy();
            }
            return economy;
        }

        // The economy follows the game clock, so it stands still while the game is closed. It
        // steps one cycle at a time as the clock reaches it, whether or not the report is open.
        private void TickEconomy()
        {
            if(galaxy!=null)CurrentEconomy();
        }

        // The saved text is made again only after the economy has stepped, or been changed by
        // the report's test button, so most autosaves reuse it.
        private string economyStateText;
        private long economyStateCycle=-1,economyStateRevision=-1;
        private bool economyStateStale=true;

        private string CaptureEconomyState()
        {
            EconomySimulation current=CurrentEconomy();
            if(current==null)return null;
            if(economyStateStale||economyStateCycle!=current.Cycles||economyStateRevision!=current.Revision||economyStateText==null)
            {
                economyStateText=current.Capture();
                economyStateCycle=current.Cycles;
                economyStateRevision=current.Revision;
                economyStateStale=false;
            }
            return economyStateText;
        }

        // Called after the game clock is restored. With nothing usable saved, a new economy is
        // run on to the clock, which is what it would have been.
        private void RestoreEconomy(string state)
        {
            economyGalaxy=galaxy;
            economyTextCycle=-1;
            economyStateStale=true;
            economy=BuildEconomy(out var stations);
            economyFastForward=0;
            if(!string.IsNullOrEmpty(state)&&!economy.Restore(state))
            {
                Debug.LogWarning("UniCom: the saved economy could not be read, so it was started again.");
                economy=BuildEconomy(out stations);
            }
            AttachPirates(economy);
            BindMarkets(stations);
            // A developer fast-forward leaves the economy ahead of the clock. Keep it so.
            economyFastForward=System.Math.Max(0,economy.Cycles*EconomySimulation.CycleSeconds-marketTime);
        }

        // Station markets that read from the economy, and the cycle they were last brought up to date.
        private readonly List<CommodityMarket> economyMarkets=new List<CommodityMarket>();
        private long economyMarketCycle=-1;

        // One station for each colony, to name the Charters.
        private readonly Dictionary<int,GalaxyChunkPrototype.Body> economyStationOf=new Dictionary<int,GalaxyChunkPrototype.Body>();

        // A Charter named by its stations, for Whispers (a good as a Commodity number).
        private struct CharterRoute
        {
            public GalaxyChunkPrototype.Body From,To;
            public int Commodity,Load;
        }

        // The Charters running in the economy now. Does not advance the economy.
        private List<CharterRoute> CharterRoutes()
        {
            var routes=new List<CharterRoute>();
            if(economy==null)return routes;
            foreach(EconomyCharter charter in economy.Charters())
                if(economyStationOf.TryGetValue(charter.From,out var from)&&economyStationOf.TryGetValue(charter.To,out var to))
                    routes.Add(new CharterRoute{From=from,To=to,Commodity=charter.Good==6?7:charter.Good,Load=(int)charter.LastLoad});
            return routes;
        }

        private void BindMarkets(List<KeyValuePair<EconomyColony,GalaxyChunkPrototype.Body>> stations)
        {
            economyMarkets.Clear();
            economyMarketCycle=-1;
            economyStationOf.Clear();
            foreach(var pair in stations)
                if(!economyStationOf.ContainsKey(pair.Key.Index))economyStationOf[pair.Key.Index]=pair.Value;
            foreach(var pair in stations)
                if(commodityMarkets.TryGetValue(pair.Value,out CommodityMarket market))
                {
                    market.Bind(economy,pair.Key);
                    economyMarkets.Add(market);
                }
        }

        // The route behind each trip, for cargo ships shown in space.
        private System.Func<int,int,List<StationAllocation.TripLeg>> economyRouter;
        // Each colony's world, for a colony with no station to fly to.
        private readonly List<GalaxyChunkPrototype.Body> economyWorlds=new List<GalaxyChunkPrototype.Body>();

        private WorldTraffic.CargoFeed CargoTrafficFeed()
        {
            EconomySimulation current=CurrentEconomy();
            if(current==null)return null;
            return new WorldTraffic.CargoFeed{
                Economy=current,Now=marketTime+economyFastForward,Route=economyRouter,
                Port=colony=>economyStationOf.TryGetValue(colony,out var station)?station:
                    colony>=0&&colony<economyWorlds.Count?economyWorlds[colony]:null};
        }

        private EconomySimulation BuildEconomy()=>BuildEconomy(out _);

        private EconomySimulation BuildEconomy(out List<KeyValuePair<EconomyColony,GalaxyChunkPrototype.Body>> stations)
        {
            var colonies=EconomyColonies(out var sites,out stations);
            var positions=new List<Vector3>();
            foreach(var star in galaxy.Stars)positions.Add(star.Position);
            var bridges=new List<Vector2Int>();
            if(jumpNetwork!=null)foreach(var link in jumpNetwork.Connections)bridges.Add(new Vector2Int(link.From,link.To));
            var estimate=StationAllocation.TripEstimator(positions,bridges,sites);
            economyRouter=StationAllocation.TripRouter(positions,bridges,sites);
            return new EconomySimulation(galaxy.GalaxySeed,colonies,(from,to)=>estimate(from,to));
        }

        private static readonly string[] CarrierNames={"Freighters","Transports","Merchants"};

        private void AppendCarrierReport(StringBuilder text,EconomySimulation current)
        {
            text.Append("\nCARGO SHIPS (now | target | busy | built | built free by Unity | lost | robbed)\n");
            for(int t=0;t<3;t++)
            {
                var type=(EconomyCarrier)t;
                text.Append(CarrierNames[t]).Append(": ").Append(current.FleetCount(type)).Append(" | ").Append(current.FleetTarget[t])
                    .Append(" | ").Append(current.FleetBusy(type)).Append(" | ").Append(current.ShipsBuilt[t])
                    .Append(" | ").Append(current.EmergencyBuilt[t]).Append(" | ").Append(current.ShipsLost[t]).Append(" | ").Append(current.Hijacked[t]).Append('\n');
            }
            text.Append("Trips made: ").Append(current.Trips).Append(" | on the way now: ").Append(current.ShipsInFlight)
                .Append(" | sent last cycle: ").Append(current.DispatchedLastCycle.ToString("N0")).Append(" m³")
                .Append(" | goods lost with ships: ").Append(current.GoodsLost.ToString("N0")).Append(" m³")
                .Append(" | fuel burned: ").Append(current.FuelBurned.ToString("N0")).Append(" m³\n");
            // Charters: regular full-load flows (3 full loads in 12 cycles), only a name for what the ships do.
            var charters=current.Charters();
            text.Append("\nCHARTERS (").Append(charters.Count).Append("): from > to, good, latest load\n");
            int shown=0;
            foreach(var charter in charters)
            {
                if(shown++>=40){text.Append("  ...and ").Append(charters.Count-40).Append(" more\n");break;}
                text.Append("  ").Append(current.Colonies[charter.From].Name).Append(" > ").Append(current.Colonies[charter.To].Name)
                    .Append(", ").Append(((EconomyGood)charter.Good).ToString()).Append(", ").Append(charter.LastLoad.ToString("N0")).Append(" m³\n");
            }
        }

        // Also gives each colony with its stations, whose markets read from it.
        private List<EconomyColony> EconomyColonies(out List<StationAllocation.Site> sites,out List<KeyValuePair<EconomyColony,GalaxyChunkPrototype.Body>> stations)
        {
            stations=new List<KeyValuePair<EconomyColony,GalaxyChunkPrototype.Body>>();
            var colonyOf=new Dictionary<GalaxyChunkPrototype.Body,EconomyColony>();
            var industries=new Dictionary<GalaxyChunkPrototype.Body,EconomyIndustry>();
            var hubs=new HashSet<GalaxyChunkPrototype.Body>();
            foreach(var body in galaxy.Bodies)
            {
                if(body.Kind!=GalaxyChunkPrototype.BodyKind.Station||body.Parent==null)continue;
                if(IndustryOf(body.StationType)!=EconomyIndustry.None)industries[body.Parent]=IndustryOf(body.StationType);
                // Unity Stardock is a Hub as well as UniCom's shipyard.
                if(body.StationType==Archetype.CommercialHub||body.StationType==Archetype.TerminusStation)hubs.Add(body.Parent);
            }
            var colonies=new List<EconomyColony>();
            sites=new List<StationAllocation.Site>();
            economyWorlds.Clear();
            foreach(var body in galaxy.Bodies)
            {
                bool world=body.Kind==GalaxyChunkPrototype.BodyKind.RockyPlanet||body.Kind==GalaxyChunkPrototype.BodyKind.Moon;
                if(!world||body.ColonyLevel<=0)continue;
                industries.TryGetValue(body,out EconomyIndustry industry);
                var colony=new EconomyColony{Name=body.Name,Level=body.ColonyLevel,PlanetClass=body.PlanetClass,Industry=industry,IsHub=hubs.Contains(body)};
                colonies.Add(colony);
                colonyOf[body]=colony;
                sites.Add(new StationAllocation.Site{System=body.SystemIndex,Position=body.Position});
                economyWorlds.Add(body);
            }
            foreach(var body in galaxy.Bodies)
                if(body.Kind==GalaxyChunkPrototype.BodyKind.Station&&body.Parent!=null&&colonyOf.TryGetValue(body.Parent,out EconomyColony host))
                    stations.Add(new KeyValuePair<EconomyColony,GalaxyChunkPrototype.Body>(host,body));
            return colonies;
        }

        // Hubs and generic stations have only their colony's own needs. Unity Stardock, the one
        // Terminus Station, also supplies UniCom.
        private static EconomyIndustry IndustryOf(Archetype type)
        {
            switch(type)
            {
                case Archetype.MiningStation:return EconomyIndustry.Mining;
                case Archetype.VolatileExtractionPlant:return EconomyIndustry.VolatileExtraction;
                case Archetype.ManufacturingFacility:return EconomyIndustry.Manufacturing;
                case Archetype.HighTechManufacturingFacility:return EconomyIndustry.HighTech;
                case Archetype.FuelRefinery:return EconomyIndustry.FuelRefinery;
                case Archetype.AgriculturalStation:return EconomyIndustry.Agriculture;
                case Archetype.ResearchOutpost:return EconomyIndustry.Research;
                case Archetype.Shipyard:return EconomyIndustry.Shipyard;
                case Archetype.TerminusStation:return EconomyIndustry.UniCom;
                default:return EconomyIndustry.None;
            }
        }

        private Rect EconomyReportRect()
        {
            float width=Mathf.Min(640f,Screen.width-8f);
            float height=Mathf.Min(560f,Screen.height-8f);
            return new Rect(Mathf.Max(4f,(Screen.width-width)*.5f),Mathf.Max(4f,(Screen.height-height)*.5f),width,height);
        }

        private void DrawEconomyReport()
        {
            if(!economyReportVisible)return;
            Rect panel=EconomyReportRect();
            DrawOpaqueDockingBackground(panel);
            GUI.Box(panel,"ECONOMY REPORT");
            float x=panel.x+10f;
            float width=panel.width-20f;
            EconomySimulation current=CurrentEconomy();
            if(current==null)
                GUI.Label(new Rect(x,panel.y+32f,width,20f),"Galaxy: none yet");
            else
            {
                if(economyTextCycle!=current.Cycles)
                {
                    economyTextCycle=current.Cycles;
                    economyText=EconomyReportText(current);
                }
                var style=new GUIStyle(GUI.skin.label){fontSize=12,wordWrap=true};
                // Live count of ships by tier.
                if(worldTraffic!=null)
                    GUI.Label(new Rect(x,panel.y+28f,width,18f),"Ships: "+worldTraffic.DrawnShipCount+" drawn, "+worldTraffic.PhysicalShipCount+" flown, "+worldTraffic.DataShipCount+" tracked as data, "+worldTraffic.TrackedSystemCount+" systems",style);
                var view=new Rect(x,panel.y+48f,width,panel.height-202f);
                if(GUI.Button(new Rect(x,panel.yMax-148f,width,26f),"Save report to file"))SaveEconomyReport();
                GUI.Label(new Rect(x,panel.yMax-122f,width,22f),economySavedNote,new GUIStyle(GUI.skin.label){fontSize=10});
                float textWidth=width-20f;
                float textHeight=style.CalcHeight(new GUIContent(economyText),textWidth);
                economyScroll=GUI.BeginScrollView(view,economyScroll,new Rect(0,0,textWidth,textHeight));
                GUI.Label(new Rect(0,0,textWidth,textHeight),economyText,style);
                GUI.EndScrollView();
                float third=(width-12f)/3f;
                if(GUI.Button(new Rect(x,panel.yMax-98f,third,26f),"Fast-forward 1 hour"))economyFastForward+=3600;
                if(GUI.Button(new Rect(x+third+6f,panel.yMax-98f,third,26f),"Fast-forward 10 hours"))economyFastForward+=36000;
                // Developer test: shortages should rise, then recover.
                if(GUI.Button(new Rect(x+2*(third+6f),panel.yMax-98f,third,26f),"Destroy 1/4 of cargo ships")){current.DestroyFleet(.25);economyTextCycle=-1;economyStateStale=true;}
                DrawPirateReportButtons(x,panel.yMax-66f,width);
            }
            if(GUI.Button(new Rect(x,panel.yMax-34f,width,26f),"Close"))economyReportVisible=false;
            if((Event.current.isMouse||Event.current.type==EventType.ScrollWheel)&&panel.Contains(Event.current.mousePosition))Event.current.Use();
        }

        private string EconomyReportText(EconomySimulation current)
        {
            var text=new StringBuilder();
            var levels=new int[6];
            foreach(var colony in current.Colonies)levels[Mathf.Clamp(colony.Level,0,5)]++;
            text.Append("Galaxy: ").Append(galaxy.Stars.Count).Append(" systems. Economy time: ")
                .Append((current.Cycles*EconomySimulation.CycleSeconds/3600d).ToString("0.0")).Append(" hours (")
                .Append(current.Cycles).Append(" cycles).\n");
            text.Append("Colonies: ").Append(current.Colonies.Count);
            for(int level=1;level<=5;level++)text.Append(" | L").Append(level).Append(": ").Append(levels[level]);
            text.Append("\nStation markets read their orders from this economy. Cargo ships are records, not flying ships.\n");
            AppendPirateReport(text);
            AppendCarrierReport(text,current);

            text.Append("\nINDUSTRIES (count | running now | stopped | output stored)\n");
            for(int type=1;type<=(int)EconomyIndustry.UniCom;type++)
            {
                var industry=(EconomyIndustry)type;
                int count=0,stopped=0;
                double running=0,stored=0,work=0;
                foreach(var colony in current.Colonies)
                {
                    if(colony.Industry!=industry)continue;
                    count++;
                    running+=colony.Operating;
                    if(colony.Operating<.01)stopped++;
                    stored+=colony.OutputStock;
                    work+=colony.ShipWork;
                }
                text.Append(industry).Append(": ").Append(count);
                if(count>0)
                {
                    text.Append(" | ").Append((100*running/count).ToString("0")).Append("% | ").Append(stopped);
                    if(EconomySimulation.Produces(industry))text.Append(" | ").Append(stored.ToString("N0")).Append(" m³");
                    else text.Append(" | ship work ").Append(work.ToString("N0"));
                }
                text.Append('\n');
            }

            text.Append("\nCOLONY GOODS (use per cycle | short | surplus | critical)\n");
            for(int g=0;g<EconomySimulation.Goods;g++)
            {
                var good=(EconomyGood)g;
                int shortCount=0,surplus=0,critical=0;
                double use=0;
                foreach(var colony in current.Colonies)
                {
                    use+=colony.BaseUse(good);
                    if(colony.Short(good))shortCount++;
                    if(colony.Surplus(good))surplus++;
                    if(colony.Critical(good))critical++;
                }
                float total=Mathf.Max(1,current.Colonies.Count);
                text.Append(EconomyGoodName(good)).Append(": ").Append(use.ToString("N0")).Append(" m³ | ")
                    .Append((100*shortCount/total).ToString("0")).Append("% | ")
                    .Append((100*surplus/total).ToString("0")).Append("% | ")
                    .Append(critical).Append(" colonies\n");
            }

            text.Append("\nFOOD BY WORLD (colonies | grows | to import (+) or sell (-) per cycle)\n");
            foreach(char planetClass in "OMLKHD")
            {
                int count=0;
                double gap=0;
                foreach(var colony in current.Colonies)
                {
                    if(colony.PlanetClass!=planetClass)continue;
                    count++;
                    gap+=(1-EconomySimulation.FoodCover(planetClass))*colony.BaseUse(EconomyGood.Provisions);
                }
                text.Append("Class ").Append(planetClass).Append(": ").Append(count).Append(" | ")
                    .Append((100*EconomySimulation.FoodCover(planetClass)).ToString("0")).Append("% | ")
                    .Append(gap.ToString("N0")).Append(" m³\n");
            }

            text.Append("\nSOME CRITICAL SHORTAGES\n");
            int listed=0;
            foreach(var colony in current.Colonies)
            {
                for(int g=0;g<EconomySimulation.Goods&&listed<12;g++)
                {
                    var good=(EconomyGood)g;
                    if(!colony.Critical(good))continue;
                    listed++;
                    text.Append(colony.Name).Append(" (L").Append(colony.Level).Append(", class ").Append(colony.PlanetClass)
                        .Append("): ").Append(EconomyGoodName(good)).Append('\n');
                }
            }
            if(listed==0)text.Append("None.\n");
            return text.ToString();
        }

        private static string EconomyGoodName(EconomyGood good)
        {
            // The economy leaves out Black Market Goods, so its order differs from the market's.
            switch(good)
            {
                case EconomyGood.Pharmaceuticals:return CommodityMarket.Names[(int)WorldTraffic.Commodity.Pharmaceuticals];
                default:return CommodityMarket.Names[(int)good];
            }
        }
    }
}
