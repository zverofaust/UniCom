using UnityEngine;

namespace UniCom.Prototype
{
    // The Sensor display: window, filters, map drawing, interference, pan and clicks on the map.
    public sealed partial class SpaceMovementPrototype
    {
        private int sensorZoomTier = 1;
        private float expandedSensorRange = 8000f;
        private bool sensorExpanded;
        private Vector3 sensorPanOffset;
        private bool sensorPanned, sensorPointerDown, sensorDragging;
        private Vector2 sensorPress;
        private int sensorClickCount;
        // Display zoom is independent of the ship's intrinsic sensor detection radius.
        private float BaseSensorRange => (activeShipDefinition!=null?activeShipDefinition.sensorRange:10000f);
        // Farthest first, so the zoom buttons read top-to-bottom like the Starmap's.
        private static readonly float[] SensorRanges = { 20000f, 8000f, 3000f };

        // Constant screen-space dot size; the radius remains a true world-space range.
        private void DrawSensorDottedCircle(float x,float y,float radius,Color tint)
        {
            if(Event.current.type!=EventType.Repaint||radius<1f)return;
            int segments=Mathf.Clamp(Mathf.FloorToInt(radius*Mathf.PI*2f/4f),4,360);
            for(int i=0;i<segments;i++)
            {
                float theta=i*Mathf.PI*2f/segments;
                DrawRadarLine(new Rect(x+Mathf.Cos(theta)*radius-.5f,y+Mathf.Sin(theta)*radius-.5f,1f,1f),tint);
            }
        }

        private Rect SensorPanelRect() => sensorExpanded ? ExpandedNavigationRect() :
            (UnifiedFlight ? HudSection(2) : FloatingRect(sensorPosition, new Rect(Screen.width - 234f, Screen.height - 272f, 220f, 258f)));

        private enum RadarFilter { Light, Medium, Large, Stations, Bridges, Outposts, Wrecks, UniCom, Civilian, Hostile, Unidentified, Planets, Moons, Stars, Small, Orbits, Range, Grid, Labels, Route, UnknownSignals, Anomalies, Transport, Freighter, GravityWells, PirateHavens }
        private const uint AllRadarFilters = (1u << ((int)RadarFilter.PirateHavens+1)) - 1u;
        private uint radarFilters = AllRadarFilters;
        private bool RadarOn(RadarFilter filter) => (radarFilters & (1u << (int)filter)) != 0;
        private static readonly string[] RadarSectionNames = { "SHIPS & STATIONS", "AFFILIATION", "CELESTIAL BODIES", "UI", "SIGNALS" };
        private static readonly string[][] RadarSectionLabels = {
            new[] { "Small Craft", "Medium Ships", "Large Ships", "Transports", "Freighters", "Stations", "Pirate Havens", "Jump Bridges", "Outposts", "Derelicts & Wrecks" },
            new[] { "UniCom", "Civilian", "Hostile", "Unidentified" },
            new[] { "Planets", "Moons", "Stars", "Small Objects", "Orbital Lines", "Gravity Wells" },
            new[] { "Sensor Range", "Grid Lines", "Object Labels", "Navigation Route" },
            new[] { "Unknown Signals", "Anomalies" }
        };

        private void DrawRadarLegend(Rect panel, Rect radar)
        {
            var rect = new Rect(panel.x + 12f, panel.y + 39f,
                radar.x - panel.x - 24f, panel.height - 101f);
            GUI.Box(rect, GUIContent.none);
            float row = Mathf.Clamp((rect.height - 38f) / 31f, 10f, 22f);
            int font = row < 18f ? 10 : 12;
            var toggle = new GUIStyle(GUI.skin.toggle) { fontSize = font };
            var heading = new GUIStyle(GUI.skin.label) { fontSize = font, fontStyle = FontStyle.Bold };
            float y = rect.y + 5f;
            int index = 0;
            for (int section = 0; section < RadarSectionLabels.Length; section++)
            {
                GUI.Label(new Rect(rect.x + 7f, y, rect.width - 14f, row), RadarSectionNames[section], heading);
                y += row;
                foreach (string label in RadarSectionLabels[section])
                {
                    int glyphIndex = label == "Transports" ? (int)RadarFilter.Transport : label == "Freighters" ? (int)RadarFilter.Freighter : label == "Gravity Wells" ? (int)RadarFilter.GravityWells : label == "Pirate Havens" ? (int)RadarFilter.PirateHavens : index++;
                    uint bit = 1u << glyphIndex;
                    bool available = label != "Outposts" &&
                        label != "Unidentified" &&
                        label != "Unknown Signals";
                    bool enabled = GUI.enabled;
                    GUI.enabled = enabled && available;
                    bool value = GUI.Toggle(new Rect(rect.x + 9f, y, rect.width - 18f, row),
                        (radarFilters & bit) != 0, label, toggle);
                    GUI.enabled = enabled;
                    DrawLegendGlyph(glyphIndex, rect.xMax - 16f, y + row*.5f, Mathf.Min(15f,row));
                    if (value) radarFilters |= bit; else radarFilters &= ~bit;
                    y += row;
                }
            }
            if (GUI.Button(new Rect(rect.x + 7f, y + 3f, rect.width - 14f, 24f), "Reset Filters"))
                radarFilters = AllRadarFilters;
        }
        private bool RadarBodyVisible(GalaxyChunkPrototype.Body body)
        {
            if (body.Kind == GalaxyChunkPrototype.BodyKind.Wormhole)
                return WormholeInSensorRange(body) && (body == selectedNavigationBody || RadarOn(RadarFilter.Anomalies));
            if ((body.Kind==GalaxyChunkPrototype.BodyKind.Station||body.Kind==GalaxyChunkPrototype.BodyKind.JumpBridge)&&!exploredSystems.Contains(body.SystemIndex))return false;
            if (body == selectedNavigationBody) return true;
            switch (body.Kind)
            {
                case GalaxyChunkPrototype.BodyKind.Star: return RadarOn(RadarFilter.Stars);
                case GalaxyChunkPrototype.BodyKind.RockyPlanet:
                case GalaxyChunkPrototype.BodyKind.GasGiant: return RadarOn(RadarFilter.Planets);
                case GalaxyChunkPrototype.BodyKind.Moon: return RadarOn(RadarFilter.Moons);
                case GalaxyChunkPrototype.BodyKind.Station:
                    return RadarOn(body.StationType==GalaxyChunkPrototype.StationArchetype.PirateHaven?RadarFilter.PirateHavens:
                        body.StationType==GalaxyChunkPrototype.StationArchetype.BanditOutpost?RadarFilter.Outposts:RadarFilter.Stations);
                case GalaxyChunkPrototype.BodyKind.JumpBridge: return RadarOn(RadarFilter.Bridges);
                default: return RadarOn(RadarFilter.Small);
            }
        }
        private bool RadarNpcVisible(WorldTraffic.Npc npc)
        {
            if (npc == selectedNpc) return true;
            string type = npc.Definition.shipType;
            RadarFilter size = type == "transport" ? RadarFilter.Transport : type == "freighter" ? RadarFilter.Freighter : type == "shuttle" || type == "cutter" ? RadarFilter.Light :
                type == "cruiser" || type == "battlecruiser" || type == "battleship" ||
                type == "dreadnought" || type == "freighter" ? RadarFilter.Large : RadarFilter.Medium;
            RadarFilter affiliation = SensorHostile(npc)?RadarFilter.Hostile:npc.Affiliation == WorldTraffic.Npc.Allegiance.UniCom ?
                RadarFilter.UniCom : RadarFilter.Civilian;
            return RadarOn(size) && RadarOn(affiliation);
        }

        // Both Sensor views are permanently north-up. Retain the shared
        // projection helpers for traffic, module and route drawing callers.
        private const float SensorHeading=0f;
        private Vector3 SensorDelta(Vector3 v)=>v;

        private static readonly Color GravityWellTint=new Color(1f,.66f,.20f,.78f);
        private void DrawGravityWellCircle(float x,float y,float radius)
        {
            if(radius<.5f)return;
            Color previous=GUI.color;
            GUI.color=new Color(GravityWellTint.r,GravityWellTint.g,GravityWellTint.b,.085f);
            GUI.DrawTexture(new Rect(x-radius,y-radius,radius*2f,radius*2f),RadarDiscTexture());
            GUI.color=previous;
            DrawRadarCircle(x,y,radius,GravityWellTint);
        }
        private void DrawSensorGravityWells(Vector3 center,float scale,float cx,float cy,float width,float height)
        {
            void DrawWell(Vector3 position,float worldRadius)
            {
                float radius=worldRadius*scale;
                if(radius<.5f)return;
                float x=cx+(position.x-center.x)*scale,y=cy-(position.z-center.z)*scale;
                // Include partially visible wells even when their source lies off-map.
                float nearestX=Mathf.Clamp(x,0,width),nearestY=Mathf.Clamp(y,0,height);
                float dx=x-nearestX,dy=y-nearestY;
                if(dx*dx+dy*dy>radius*radius)return;
                DrawGravityWellCircle(x,y,radius);
            }
            foreach(var body in galaxy.Bodies){
                float radius=GalaxyChunkPrototype.GravityWellRadius(body);
                if(radius>0f)DrawWell(body.Position,radius);
            }
            if(Time.time<galaxy.ModuleWellUntil)
                DrawWell(galaxy.ModuleWellCenter,GalaxyChunkPrototype.ModuleGravityWellRadius);
        }
        private bool ProtostarSensorBlocked=>galaxy!=null&&ship!=null&&galaxy.ContainingProtostar(ship.position)!=null;
        private Texture2D protostarSensorNoise;
        private Color32[] protostarSensorPixels;
        private int protostarSensorFrame=-1;
        private void DrawProtostarSensorInterference(Rect area)
        {
            if(Event.current.type!=EventType.Repaint)return;
            const int w=96,h=64;
            if(protostarSensorNoise==null)
            {
                protostarSensorNoise=new Texture2D(w,h,TextureFormat.RGBA32,false);
                protostarSensorNoise.name="Protostar sensor interference";
                protostarSensorNoise.filterMode=FilterMode.Point;
                protostarSensorNoise.wrapMode=TextureWrapMode.Clamp;
                protostarSensorPixels=new Color32[w*h];
            }
            int frame=Mathf.FloorToInt(Time.unscaledTime*8f);
            if(frame!=protostarSensorFrame)
            {
                protostarSensorFrame=frame;
                uint state=unchecked((uint)frame*747796405u+2891336453u);
                for(int y=0;y<h;y++)
                {
                    float band=.65f+.35f*Mathf.Sin(y*.43f+frame*.17f);
                    for(int x=0;x<w;x++)
                    {
                        state=unchecked(state*1664525u+1013904223u);
                        float n=((state>>24)&255)/255f;
                        int intensity=Mathf.RoundToInt(10f+band*(n*n*48f+12f));
                        protostarSensorPixels[y*w+x]=new Color32((byte)intensity,(byte)(intensity*.64f),(byte)(intensity*.48f),255);
                    }
                }
                protostarSensorNoise.SetPixels32(protostarSensorPixels);
                protostarSensorNoise.Apply(false,false);
            }
            Color old=GUI.color;GUI.color=Color.white;
            GUI.DrawTexture(area,protostarSensorNoise,ScaleMode.StretchToFill,false);
            GUI.color=old;
            var warning=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=area.width>300f?15:11,
                fontStyle=FontStyle.Bold,wordWrap=true,normal={textColor=new Color(.95f,.68f,.39f)}};
            GUI.Label(new Rect(area.x+5,area.center.y-25,area.width-10,50),"SENSOR INTERFERENCE\nPROTOPLANETARY DUST",warning);
        }
        private void DrawSensorWindow()
        {
            var panel = SensorPanelRect();
            if (!sensorExpanded) panel = DragPanel(panel, 2, ref sensorPosition, 70f);
            DrawNavigationBackground(panel);
            GUI.Box(panel, GUIContent.none);
            
            bool dustInterference=ProtostarSensorBlocked;
            if(dustInterference)
            {
                sensorPointerDown=sensorDragging=sensorPanned=false;
                sensorPanOffset=Vector3.zero;
                if (!sensorExpanded)
                    DrawProtostarSensorInterference(new Rect(panel.x+3,panel.y+3,panel.width-6,panel.height-6));
            }
            if (GUI.Button(new Rect(panel.xMax - 30f, panel.y + 2f, 26f, 19f),
                sensorExpanded ? "↙" : "↗"))
            {
                sensorExpanded = !sensorExpanded;
                if(sensorExpanded) expandedSensorRange=SensorRanges[sensorZoomTier];
                sensorPanned=false; sensorPointerDown=false; sensorPanOffset=Vector3.zero;
                if (sensorExpanded) { starmapExpanded = false; starmapPanned=false; starmapPointerDown=false; starmapDragging=false; }
                return;
            }
            if(dustInterference&&!sensorExpanded)return;
            var radar = sensorExpanded ? ExpandedRadarViewport(panel) :
                new Rect(panel.x+3,panel.y+3,panel.width-6,panel.height-6);
            if (sensorExpanded) DrawRadarLegend(panel, radar);
            GUI.Box(radar, GUIContent.none);
            if (dustInterference) DrawProtostarSensorInterference(radar);
            else DrawSensorMap(radar);
            if(sensorExpanded&&GUI.Button(new Rect(radar.x,radar.yMax+5,120,24),"Center on Ship")){sensorPanned=false;sensorPanOffset=Vector3.zero;}
            if (sensorExpanded) DrawExpandedSelection(panel, true);
        }

        private void DrawSensorMap(Rect radar)
        {
            Event zoomEvent=Event.current;
            if(sensorExpanded && zoomEvent.type==EventType.ScrollWheel &&
                radar.Contains(zoomEvent.mousePosition) && !OverGlobalDevtools(zoomEvent.mousePosition) &&
                activeWindowInput==2)
            {
                expandedSensorRange=Mathf.Clamp(expandedSensorRange*Mathf.Pow(1.12f,zoomEvent.delta.y),1000f,Mathf.Max(20000f,galaxy.SystemRadius(ClosestStarIndex(ship.position))*1.1f));
                zoomEvent.Use();
            }
            float range = sensorExpanded ? expandedSensorRange : SensorRanges[sensorZoomTier];
            float scale = Mathf.Min(radar.width, radar.height) * 0.455f / range;
            galaxy.GetContacts(ship.position, BaseSensorRange, nearbyContacts);
            // Clip all celestial geometry to the sensor viewport, including large discs.
            Vector3 center = SensorMapCenter(radar,scale);
            HandleSensorSelection(radar, scale,center);
            float playerX = (ship.position.x-center.x)*scale;
            float playerY = -(ship.position.z-center.z)*scale;
            GUI.BeginGroup(radar);
            float localCx = radar.width * 0.5f;
            float localCy = radar.height * 0.5f;
            if(sensorExpanded)DrawMapBackdrop(radar.width,radar.height);
            // Wells are a background overlay, independent of body icon filters.
            if(Event.current.type==EventType.Repaint&&RadarOn(RadarFilter.GravityWells))
                DrawSensorGravityWells(center,scale,localCx,localCy,radar.width,radar.height);
            if(RadarOn(RadarFilter.Grid))
            {
                Color grid=new Color(.20f,.58f,.63f,.24f);
                DrawRadarLine(new Rect(localCx+playerX-.5f,0,1,radar.height),grid);
                DrawRadarLine(new Rect(0,localCy+playerY-.5f,radar.width,1),grid);
            }
            if (RadarOn(RadarFilter.Orbits)) foreach (var body in galaxy.Bodies)
            {
                if (body.Parent == null || body.OrbitRadius <= 0f ||
                    (body.Kind != GalaxyChunkPrototype.BodyKind.RockyPlanet &&
                     body.Kind != GalaxyChunkPrototype.BodyKind.GasGiant &&
                     body.Kind != GalaxyChunkPrototype.BodyKind.Moon)) continue;
                Vector3 parentDelta = SensorDelta(body.Parent.Position - center);
                float orbitX = localCx + parentDelta.x * scale;
                float orbitY = localCy - parentDelta.z * scale;
                float orbitRadius = body.OrbitRadius * scale;
                if (orbitX + orbitRadius < 0f || orbitX - orbitRadius > radar.width ||
                    orbitY + orbitRadius < 0f || orbitY - orbitRadius > radar.height) continue;
                DrawRadarCircle(orbitX, orbitY, orbitRadius, new Color(0.43f, 0.53f, 0.58f, 0.22f));
            }
            foreach (var body in galaxy.Bodies)
            {
                if (body.Kind==GalaxyChunkPrototype.BodyKind.Station||!RadarBodyVisible(body)) continue;
                // Major celestial objects remain charted even outside active sensor range.
                bool major = body.Kind == GalaxyChunkPrototype.BodyKind.Station ||
                    body.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge ||
                    body.Kind == GalaxyChunkPrototype.BodyKind.Star ||
                    body.Kind == GalaxyChunkPrototype.BodyKind.RockyPlanet ||
                    body.Kind == GalaxyChunkPrototype.BodyKind.GasGiant ||
                    body.Kind == GalaxyChunkPrototype.BodyKind.Moon;
                if (!major && !nearbyContacts.Contains(body)) continue;
                Vector3 delta = SensorDelta(body.Position - center);
                float px = localCx + delta.x * scale;
                float py = localCy - delta.z * scale;
                float radius = MapBodySize(body,scale)*.5f;
                if (px + radius < 0f || px - radius > radar.width ||
                    py + radius < 0f || py - radius > radar.height) continue;
                DrawMapBody(body,px,py,radius*2f);
                if (RadarOn(RadarFilter.Labels) && sensorExpanded && (body == selectedNavigationBody || new Rect(px-radius-5f, py-radius-5f, radius*2f+10f, radius*2f+10f).Contains(Event.current.mousePosition)))
                    GUI.Label(new Rect(px + radius + 4f, py - 10f, 180f, 20f), ChartedObjectName(body));
                if (body == selectedNavigationBody)
                    DrawSelectionCorners(px, py, Mathf.Max(7f, radius + 4f));
            }
            // Draw the true physical range at this zoom. The GUI group clips
            // the circle naturally; close zooms may show no boundary at all.
            float sensorRadiusPixels = BaseSensorRange * scale;
            if (RadarOn(RadarFilter.Range)) DrawRadarCircle(localCx+playerX, localCy+playerY, sensorRadiusPixels,
                new Color(0.32f, 0.95f, 0.72f, 0.72f));
            if(worldTraffic!=null&&worldTraffic.PlayerWantedLevel==0&&worldTraffic.PlayerCrimeSuppressionSeconds(ship.position)>0)
                DrawSensorDottedCircle(localCx+playerX,localCy+playerY,WorldTraffic.CivilianCommsJamRange*scale,new Color(.65f,.65f,.65f,.38f));
            DrawRecoverableContacts(center,scale,localCx,localCy);
            if(ModuleActive("probe")){Vector3 pd=SensorDelta(probePosition-center);Vector2 pp=new Vector2(localCx+pd.x*scale,localCy-pd.z*scale);if(ProbeSelected)DrawRadarCircle(pp.x,pp.y,ProbeSensorRange*scale,new Color(.25f,.85f,1f,.65f));DrawProbeMarker(pp,ProbeSelected);}
            int npcContacts = DrawWorldTrafficContacts(scale, localCx+playerX, localCy+playerY, radar.width, radar.height);
            if (RadarOn(RadarFilter.Route)) DrawNavigationRoute(center, scale, localCx, localCy);
            foreach (var body in galaxy.Bodies)
            {
                if (body.Kind!=GalaxyChunkPrototype.BodyKind.Station||!RadarBodyVisible(body)) continue;
                // Major celestial objects remain charted even outside active sensor range.
                bool major = body.Kind == GalaxyChunkPrototype.BodyKind.Station ||
                    body.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge ||
                    body.Kind == GalaxyChunkPrototype.BodyKind.Star ||
                    body.Kind == GalaxyChunkPrototype.BodyKind.RockyPlanet ||
                    body.Kind == GalaxyChunkPrototype.BodyKind.GasGiant ||
                    body.Kind == GalaxyChunkPrototype.BodyKind.Moon;
                if (!major && !nearbyContacts.Contains(body)) continue;
                Vector3 delta = SensorDelta(body.Position - center);
                float px = localCx + delta.x * scale;
                float py = localCy - delta.z * scale;
                float radius = MapBodySize(body,scale)*.5f;
                if (px + radius < 0f || px - radius > radar.width ||
                    py + radius < 0f || py - radius > radar.height) continue;
                DrawMapBody(body,px,py,radius*2f);
                if (RadarOn(RadarFilter.Labels) && sensorExpanded && (body == selectedNavigationBody || new Rect(px-radius-5f, py-radius-5f, radius*2f+10f, radius*2f+10f).Contains(Event.current.mousePosition)))
                    GUI.Label(new Rect(px + radius + 4f, py - 10f, 180f, 20f), ChartedObjectName(body));
                if (body == selectedNavigationBody)
                    DrawSelectionCorners(px, py, Mathf.Max(7f, radius + 4f));
            }
            // The player marker must be the last object drawn in either Sensor view.
            DrawMapGlyph(MapGlyph.Player,localCx+playerX,localCy+playerY,12f,new Color(.35f,.92f,1f),Mathf.Atan2(ship.forward.x,ship.forward.z)*Mathf.Rad2Deg-SensorHeading);
            GUI.EndGroup();
            if (!sensorExpanded)
            {
                for (int i = 0; i < 3; i++)
                {
                    var buttonRect = new Rect(radar.xMax - 17f, radar.y + 24f + i * 20f, 13f, 13f);
                    if (GUI.Button(buttonRect, GUIContent.none)) sensorZoomTier=i;
                    DrawRadarLine(new Rect(buttonRect.x + 3f, buttonRect.y + 3f, 7f, 7f),
                        i == sensorZoomTier ? new Color(0.28f, 0.96f, 1f) : new Color(0.25f, 0.39f, 0.43f));
                }
            }
        }

        // A faint star field behind an expanded map. It is tiled at a fixed size, so zooming the
        // map does not zoom it.
        private Texture2D mapBackdrop;
        private void DrawMapBackdrop(float width,float height)
        {
            if(Event.current.type!=EventType.Repaint)return;
            if(mapBackdrop==null)
            {
                var catalog=Resources.Load<CelestialArtCatalog>("UniComCelestialArt");
                mapBackdrop=catalog!=null?catalog.background:null;
                if(mapBackdrop==null)return;
            }
            const float tile=512f,faintness=.3f;
            float across=width/tile,down=height/tile;
            var old=GUI.color;GUI.color=new Color(1f,1f,1f,faintness);
            GUI.DrawTextureWithTexCoords(new Rect(0,0,width,height),mapBackdrop,
                new Rect(.5f-across*.5f,.5f-down*.5f,across,down));
            GUI.color=old;
        }

        private void DrawNavigationRoute(Vector3 origin, float scale, float cx, float cy)
        {
            if (!autopilotActive || !HasNavigationTarget) return;
            Vector3 previous = ship.position;
            for (int i = routeWaypointIndex; i < navigationRoute.Count; i++)
            {
                Vector3 waypoint = navigationRoute[i];
                Vector3 pa=SensorDelta(previous-origin),pb=SensorDelta(waypoint-origin);
                Vector2 a=new Vector2(cx+pa.x*scale,cy-pa.z*scale),b=new Vector2(cx+pb.x*scale,cy-pb.z*scale);
                DrawDashedRoute(a, b);
                previous = waypoint;
            }
        }

        private Vector3 SensorMapCenter(Rect radar,float scale)
        {
            if(!sensorExpanded)return ship.position;
            Event e=Event.current;
            bool allowed=radar.Contains(e.mousePosition) && !OverGlobalDevtools(e.mousePosition) &&
                true;
            if(e.type==EventType.MouseDown && e.button==0 && allowed)
            {
                sensorPointerDown=true;sensorDragging=false;sensorPress=e.mousePosition;
                sensorClickCount=e.clickCount;e.Use();
            }
            else if(e.type==EventType.MouseDrag && e.button==0 && sensorPointerDown)
            {
                if(!sensorDragging && (e.mousePosition-sensorPress).sqrMagnitude>=16f)
                {
                    sensorDragging=true;
                    if(!sensorPanned)sensorPanOffset=Vector3.zero;
                    sensorPanned=true;
                    Vector2 movement=e.mousePosition-sensorPress;
                    sensorPanOffset+=new Vector3(-movement.x/scale,0f,movement.y/scale);
                }
                else if(sensorDragging)
                    sensorPanOffset+=new Vector3(-e.delta.x/scale,0f,e.delta.y/scale);
                e.Use();
            }
            else if(e.type==EventType.MouseUp && e.button==0)
            {
                bool click=sensorPointerDown && !sensorDragging && allowed;
                sensorPointerDown=false;
                if(!click && (allowed || sensorDragging))e.Use();
                sensorDragging=false;
            }
            if(!sensorPanned)return ship.position;
            sensorPanOffset=Vector3.ClampMagnitude(sensorPanOffset,Mathf.Max(expandedSensorRange*2f,galaxy.SystemRadius(ClosestStarIndex(ship.position))));
            return ship.position+sensorPanOffset;
        }

        private void HandleSensorSelection(Rect radar, float scale, Vector3 center)
        {
            if(ProtostarSensorBlocked)return;
            Event e = Event.current;
            if (e.type != (sensorExpanded ? EventType.MouseUp : EventType.MouseDown) || e.button != 0 ||
                !radar.Contains(e.mousePosition) || (!sensorExpanded&&e.mousePosition.x>radar.xMax-22) || OverGlobalDevtools(e.mousePosition) ||
                
                false) return;
            Vector2 local = e.mousePosition - radar.position;
            if(ModuleActive("probe")){Vector3 pd=SensorDelta(probePosition-center);if(Vector2.Distance(local,new Vector2(radar.width*.5f+pd.x*scale,radar.height*.5f-pd.z*scale))<=7f){SelectProbe();TeleportBeside(sensorExpanded?sensorClickCount:e.clickCount,probePosition,0f);e.Use();return;}}
            GalaxyChunkPrototype.Body nearest = null;
            float best = float.MaxValue;
            foreach (var body in galaxy.Bodies)
            {
                if (!RadarBodyVisible(body)) continue;
                bool major = body.Kind != GalaxyChunkPrototype.BodyKind.Wormhole;
                if (!major && !nearbyContacts.Contains(body)) continue;
                Vector3 delta = SensorDelta(body.Position - center);
                Vector2 p = new Vector2(radar.width * 0.5f + delta.x * scale,
                    radar.height * 0.5f - delta.z * scale);
                float dist = Vector2.Distance(p, local);
                float hitRadius = Mathf.Max(5f, MapBodySize(body,scale)*.5f);
                if (dist > hitRadius || (nearest!=null&&nearest.Kind==GalaxyChunkPrototype.BodyKind.Station&&body.Kind!=GalaxyChunkPrototype.BodyKind.Station) || (dist>=best&&!(body.Kind==GalaxyChunkPrototype.BodyKind.Station&&nearest!=null&&nearest.Kind!=GalaxyChunkPrototype.BodyKind.Station))) continue;
                nearest = body;
                best = dist;
            }
            var previousRecoverable=selectedRecoverable;
            if((nearest==null||nearest.Kind!=GalaxyChunkPrototype.BodyKind.Station)&&SelectRecoverableAt(local,center,scale,radar)){
                selectedProbe=false;selectionFromSensors=true;
                TeleportBeside(sensorExpanded?sensorClickCount:e.clickCount,selectedRecoverable.position,selectedRecoverable.visualSize);
                e.Use();return;
            }
            selectedRecoverable=previousRecoverable;
            var npc = NpcAtMap(local, ship.position, scale, radar.width * 0.5f+(ship.position.x-center.x)*scale, radar.height * 0.5f-(ship.position.z-center.z)*scale, BaseSensorRange, radarFiltersOnly: true);
            if (npc != null && (nearest==null||nearest.Kind!=GalaxyChunkPrototype.BodyKind.Station))
            {
                selectedRecoverable=null;selectedProbe=false;
                SelectNpc(npc);
                selectionFromSensors = true;
                TeleportBeside(sensorExpanded?sensorClickCount:e.clickCount,NpcPosition(npc),npc.Definition.visualLength);
                e.Use(); return;
            }
            if (nearest == null)
            {
                if (!DirectionalManual && (sensorExpanded ? sensorClickCount : e.clickCount) >= 2)
                {
                    Vector3 point = center + new Vector3(
                        (local.x - radar.width * 0.5f) / scale, 0f,
                        -(local.y - radar.height * 0.5f) / scale);
                    if (teleportEnabled && !IsDocked) TeleportTo(point);
                    else NavigateToPoint(point);
                    e.Use();
                }
                e.Use();
                return;
            }
            selectedNpc=null;selectedRecoverable=null;selectedProbe=false;selectionFromSensors=true;
            if (teleportEnabled && (sensorExpanded ? sensorClickCount : e.clickCount) >= 2 && !IsDocked)
            {
                selectedNavigationBody = nearest;
                TeleportTo(ArrivalPoint(nearest));
            }
            else SelectNavigationBody(nearest, !DirectionalManual && (sensorExpanded ? sensorClickCount : e.clickCount) >= 2);
            e.Use();
        }
    }
}
