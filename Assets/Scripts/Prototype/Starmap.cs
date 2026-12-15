using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace UniCom.Prototype
{
    // The Starmap: window, zoom and pan, drawing, borders, Wanted shading and clicks on the map.
    public sealed partial class SpaceMovementPrototype
    {
        private bool showSectorGrid = true;
        private int starmapZoomTier = 1;
        private bool starmapExpanded;
        private float expandedStarmapZoom = 0.4f;
        private Vector2 starmapPanCenter, starmapPress;
        private bool starmapPanned, starmapPointerDown, starmapDragging;
        private int starmapClickCount;
        // The Starmap's own selection: a star system or a wormhole. Kept apart from the
        // Sensor selection (selectedNavigationBody and friends), which the Starmap never changes.
        private GalaxyChunkPrototype.Body starmapSelection;
        private bool starmapWasExpanded;

        private void ClearStarmapSelection()
        {
            starmapSelection=null;
        }

        // The expanded Starmap can be closed in several ways, so closing is noticed here.
        private void UpdateStarmapSelection()
        {
            if(starmapWasExpanded&&!starmapExpanded)ClearStarmapSelection();
            starmapWasExpanded=starmapExpanded;
        }

        private void OpenStarmapOnSystem(GalaxyChunkPrototype.Body star)
        {
            starmapExpanded=true;sensorExpanded=false;sensorPanned=false;sensorPointerDown=false;
            starmapPointerDown=false;starmapDragging=false;
            starmapPanned=true;starmapPanCenter=new Vector2(star.Position.x,star.Position.z);
        }

        // Selects the system the ship is in, if any, and returns the view to the ship at the same zoom.
        private void ShowCurrentLocationOnStarmap()
        {
            int system=CurrentMapSystem();
            ClearStarmapSelection();
            if(system>=0)starmapSelection=galaxy.Stars[system];
            starmapPanned=false;
        }

        // Starmap commands move the ship but leave the Sensor selection as it was.
        private void KeepingSensorSelection(System.Action command)
        {
            var body=selectedNavigationBody;var npc=selectedNpc;
            command();
            // A command that went straight into a jump has already cleared everything.
            if(jumpTransitActive)return;
            selectedNavigationBody=body;selectedNpc=npc;
        }

        private void EngageStarmapAutopilot()
        {
            var target=starmapSelection;
            if(target==null)return;
            pendingInteractionBody=null;pendingStationDock=false;
            if(wormholePairs.ContainsKey(target))KeepingSensorSelection(()=>SelectNavigationBody(target,true));
            else PlanGalacticRoute(target);
        }
        private Vector2 starmapClipSize = new Vector2(188f, 166f);
        // Full-galaxy view plus three progressively closer, ship-centered views.
        private static readonly float[] StarmapZoomFractions = { 1f, 0.4f, 0.15f };
        private Rect StarmapViewBounds(Rect viewport)
        {
            Rect full = galaxy.Bounds;
            float fraction = starmapExpanded ? expandedStarmapZoom :
                StarmapZoomFractions[starmapZoomTier];
            // Preserve identical world units per pixel on both axes.
            // The galaxy is circular, not an ellipse, regardless of viewport shape.
            float span = Mathf.Max(Mathf.Max(full.width, full.height),galaxy.RingBoundary(3)*2.4f) * fraction;
            float shortSide = Mathf.Min(viewport.width, viewport.height);
            float worldWidth = span * viewport.width / shortSide;
            float worldHeight = span * viewport.height / shortSide;
            Vector2 center = fraction >= 0.999f ? full.center :
                new Vector2(ship.position.x, ship.position.z);
            if(starmapExpanded && starmapPanned) center=starmapPanCenter;
            if(starmapExpanded)
            {
                float limitX=Mathf.Max(0f,(full.width-worldWidth)*.5f);
                float limitY=Mathf.Max(0f,(full.height-worldHeight)*.5f);
                center.x=Mathf.Clamp(center.x,full.center.x-limitX,full.center.x+limitX);
                center.y=Mathf.Clamp(center.y,full.center.y-limitY,full.center.y+limitY);
            }
            return new Rect(center.x - worldWidth * 0.5f,
                center.y - worldHeight * 0.5f, worldWidth, worldHeight);
        }

        private Rect StarmapPanelRect() => starmapExpanded ? ExpandedNavigationRect() :
            (UnifiedFlight ? HudSection(HudStarmap) : FloatingRect(starmapPosition, new Rect(14f, Screen.height - 272f, 220f, 258f)));

        private void SetStarmapExpanded(bool expanded)
        {
            starmapExpanded = expanded;
            starmapPanned=false;starmapPointerDown=false;starmapDragging=false;
            if (expanded) { sensorExpanded = false; sensorPanned=false; sensorPointerDown=false; }
        }

        private void DrawStarmapWindow()
        {
            Rect panel = StarmapPanelRect();
            if (!starmapExpanded) panel = DragPanel(panel, 1, ref starmapPosition, 70f);
            DrawNavigationBackground(panel);
            GUI.Box(panel, GUIContent.none);
            
            DrawStarmap(panel);
            // Expanded: arrow left of the X. Minimized: the arrow sits in the title row beside the window's X.
            Rect arrow = starmapExpanded ? new Rect(panel.xMax - 58f, panel.y + 2f, 26f, 19f)
                : new Rect(HudPanelRect(HudStarmap).xMax - 56f, HudPanelRect(HudStarmap).y + 2f, 26f, 19f);
            if (GUI.Button(arrow, starmapExpanded ? "↙" : "↗"))
            {
                // The arrow shrinks the expanded Starmap to its window, or expands the window.
                SetStarmapExpanded(!starmapExpanded);
                if (!starmapExpanded) SetHudPanelOpen(HudStarmap, true);
            }
            if (starmapExpanded && GUI.Button(new Rect(panel.xMax - 30f, panel.y + 2f, 26f, 19f), "X"))
            {
                SetStarmapExpanded(false);
                SetHudPanelOpen(HudStarmap, false);
            }
            if (starmapExpanded) DrawExpandedSelection(panel, false);
        }


        private void HandleExpandedStarmapZoom(Rect map)
        {
            Event e = Event.current;
            if (!starmapExpanded || e.type != EventType.ScrollWheel ||
                !map.Contains(e.mousePosition) ||
                
                false) return;
            float previous = expandedStarmapZoom;
            expandedStarmapZoom = Mathf.Clamp(
                previous * Mathf.Pow(1.12f, e.delta.y), 0.08f, 1f);
            e.Use();
        }

        private void HandleExpandedStarmapPan(Rect map)
        {
            if(!starmapExpanded)return;
            Event e=Event.current;
            bool allowed=map.Contains(e.mousePosition) && !OverGlobalDevtools(e.mousePosition) &&
                true;
            if(e.type==EventType.MouseDown && e.button==0 && allowed)
            {
                starmapPointerDown=true;starmapDragging=false;
                starmapPress=e.mousePosition;starmapClickCount=e.clickCount;e.Use();
            }
            else if(e.type==EventType.MouseDrag && e.button==0 && starmapPointerDown)
            {
                Vector2 movement=Vector2.zero;
                if(!starmapDragging && (e.mousePosition-starmapPress).sqrMagnitude>=16f)
                {
                    starmapDragging=true;movement=e.mousePosition-starmapPress;
                }
                else if(starmapDragging)movement=e.delta;
                if(starmapDragging)
                {
                    Rect bounds=StarmapViewBounds(map);
                    starmapPanned=true;
                    starmapPanCenter=bounds.center+new Vector2(-movement.x*bounds.width/map.width,
                        movement.y*bounds.height/map.height);
                    starmapPanCenter=StarmapViewBounds(map).center;
                }
                e.Use();
            }
            else if(e.type==EventType.MouseUp && e.button==0)
            {
                bool click=starmapPointerDown && !starmapDragging && allowed;
                starmapPointerDown=false;
                if(!click && (allowed || starmapDragging))e.Use();
                starmapDragging=false;
            }
        }

        private Texture2D wantedMask;
        private GalaxyChunkPrototype wantedMaskGalaxy;
        private int wantedMaskLevel,wantedMaskSector;
        private string wantedMaskQuadrant;
        private int[,] jurisdictionSamples;
        private void DrawWantedMapFill(Rect map,Rect bounds){
            if(!showWantedMap||worldTraffic==null||worldTraffic.PlayerAlertLevel<4)return;
            if(jurisdictionMapGalaxy!=galaxy)BuildJurisdictionEdges();
            int level=worldTraffic.PlayerAlertLevel,sector=worldTraffic.PlayerAlertSector;
            string quadrant=worldTraffic.PlayerAlertQuadrant;
            float radius=galaxy.RingBoundary(3);
            if(wantedMask==null||wantedMaskGalaxy!=galaxy||wantedMaskLevel!=level||wantedMaskSector!=sector||wantedMaskQuadrant!=quadrant){
                if(wantedMask!=null)Destroy(wantedMask);
                int cells=jurisdictionSamples.GetLength(0);
                wantedMask=new Texture2D(cells,cells,TextureFormat.RGBA32,false);
                wantedMask.filterMode=FilterMode.Point;wantedMask.wrapMode=TextureWrapMode.Clamp;
                var pixels=new Color32[cells*cells];
                int q=quadrant=="Alpha"?0:quadrant=="Beta"?1:quadrant=="Gamma"?2:quadrant=="Delta"?3:-1;
                for(int z=0;z<cells;z++)for(int x=0;x<cells;x++){
                    int id=jurisdictionSamples[x,z];
                    if(level==4?id==sector:SectorQuadrant(id)==q)pixels[z*cells+x]=new Color32(210,25,25,75);
                }
                wantedMask.SetPixels32(pixels);wantedMask.Apply();
                wantedMaskGalaxy=galaxy;wantedMaskLevel=level;wantedMaskSector=sector;wantedMaskQuadrant=quadrant;
            }
            GUI.DrawTexture(new Rect((-radius-bounds.xMin)/bounds.width*map.width,(bounds.yMax-radius)/bounds.height*map.height,2*radius/bounds.width*map.width,2*radius/bounds.height*map.height),wantedMask);
        }
        private void DrawStarmap(Rect panel)
        {
            var map = starmapExpanded ? ExpandedRadarViewport(panel) :
                new Rect(panel.x+3,panel.y+3,panel.width-6,panel.height-6);
            if(starmapExpanded) DrawStarmapLegend(panel,map);
            GUI.Box(map, GUIContent.none);
            HandleExpandedStarmapZoom(map);
            HandleExpandedStarmapPan(map);
            Rect bounds = StarmapViewBounds(map);
            starmapClipSize = map.size;
            HandleStarmapSelection(map, bounds);
            GUI.BeginGroup(map);
            // Nothing in here takes input, so it is only worked out when the screen is drawn.
            if(Event.current.type==EventType.Repaint)DrawStarmapContents(map,bounds);
            GUI.EndGroup();
            if (!starmapExpanded)
            {
                for (int i = 0; i < StarmapZoomFractions.Length; i++)
                {
                    var button = new Rect(map.xMax - 17f, map.y + 24f + i * 20f, 13f, 13f);
                    if (GUI.Button(button, GUIContent.none)) starmapZoomTier = i;
                    DrawRadarLine(new Rect(button.x + 3f, button.y + 3f, 7f, 7f),
                        i == starmapZoomTier ? new Color(0.28f, 0.96f, 1f)
                            : new Color(0.25f, 0.39f, 0.43f));
                }
            }
        }

        private void DrawStarmapContents(Rect map,Rect bounds)
        {
            if(starmapExpanded)DrawMapBackdrop(map.width,map.height);
            DrawWantedMapFill(map,bounds);
            DrawStarmapPirateZones(map,bounds);
            if (showJumpConnections) DrawStarmapJumpLinks(map, bounds);
            foreach (var star in galaxy.Stars)
            {
                if(!KnownStar(star.SystemIndex)||!StarmapSystemVisible(star))continue;
                float x = (star.Position.x - bounds.xMin) / bounds.width * map.width;
                float y = (bounds.yMax - star.Position.z) / bounds.height * map.height;
                if (x < 0f || x > map.width || y < 0f || y > map.height) continue;
                DrawChartedStar(star.SystemIndex,x,y);
                if(showWantedMap&&worldTraffic!=null&&worldTraffic.PlayerAlertLevel>0&&worldTraffic.PlayerAlertLevel<=3&&worldTraffic.PlayerAlertSystem==star.SystemIndex)DrawRadarCircle(x-.75f,y-.75f,5.5f,new Color(1f,.18f,.15f,.95f));
            }
            DrawStarmapPirateBases(map,bounds);
            DrawModuleMapOverlay(map,bounds);
            DrawChartedWormholes(map, bounds);
            DrawFleetDebugOverlay(map, bounds);
            if (showSectorGrid) DrawSectorGrid(map, bounds);
            if (showQuadrants || !starmapExpanded) DrawQuadrants(map,bounds);
            // Before the autopilot route, which has priority where the two meet.
            DrawStarmapSelectionGuide(map,bounds);
            var autopilotPath = StarmapAutopilotPath();
            for (int i = 1; i < autopilotPath.Count; i++)
            {
                Vector3 previous = autopilotPath[i - 1], waypoint = autopilotPath[i];
                float ax = (previous.x - bounds.xMin) / bounds.width * map.width;
                float ay = (bounds.yMax - previous.z) / bounds.height * map.height;
                float bx = (waypoint.x - bounds.xMin) / bounds.width * map.width;
                float by = (bounds.yMax - waypoint.z) / bounds.height * map.height;
                DrawDashedRoute(new Vector2(ax, ay), new Vector2(bx, by));
            }
            DrawStarmapSelectionOnTop(map,bounds);
            // The player marker draws last, over the selection too.
            float playerX = (ship.position.x - bounds.xMin) / bounds.width * map.width;
            float playerY = (bounds.yMax - ship.position.z) / bounds.height * map.height;
            DrawRadarLine(new Rect(playerX - 2f, playerY - 2f, 4f, 4f), new Color(0.25f, 1f, 0.92f));
        }

        // The selected star system or wormhole draws above everything except the player marker.
        private void DrawStarmapSelectionOnTop(Rect map,Rect bounds)
        {
            if(starmapSelection==null)return;
            Vector2 point=WormholeMapPoint(starmapSelection,map,bounds);
            if(point.x<0f||point.x>map.width||point.y<0f||point.y>map.height)return;
            if(wormholePairs.ContainsKey(starmapSelection))
            {
                if(!VisibleStarmapWormholes().Contains(starmapSelection))return;
                MapIconLibrary.Draw("starmap_wormhole",point.x,point.y);
                DrawSelectionCorners(point.x,point.y,9f);
                return;
            }
            int system=starmapSelection.SystemIndex;
            if(galaxy.Stars[system]!=starmapSelection||!KnownStar(system)||!StarmapSystemVisible(starmapSelection))return;
            DrawChartedStar(system,point.x,point.y);
            DrawSelectionCorners(point.x,point.y,7f);
        }

        // A faint grey dotted line from the ship to whatever is selected on the Starmap.
        private void DrawStarmapSelectionGuide(Rect map,Rect bounds)
        {
            if(starmapSelection==null)return;
            Vector3 target=starmapSelection.Position;
            Vector2 Point(Vector3 p)=>new Vector2((p.x-bounds.xMin)/bounds.width*map.width,(bounds.yMax-p.z)/bounds.height*map.height);
            Vector2 from=Point(ship.position),delta=Point(target)-from;
            float length=delta.magnitude;
            if(length<.01f)return;
            Vector2 direction=delta/length;
            Color grey=new Color(.72f,.74f,.77f,.4f);
            int steps=Mathf.Min(600,Mathf.CeilToInt(length/7f));
            for(int i=0;i<steps;i++)
            {
                Vector2 dot=from+direction*(i*7f);
                if(dot.x<0f||dot.y<0f||dot.x>map.width||dot.y>map.height||OnAutopilotRoute(dot,Point))continue;
                DrawRadarLine(new Rect(dot.x-1f,dot.y-1f,2f,2f),grey);
            }
        }

        // The points of the green autopilot line, starting at the ship. Normally the flight route. When the
        // trip uses Jump Bridges (#90) it follows the bridge network instead: each system is a single point
        // at its star, so a step inside a system runs to the star, and each bridge links two stars.
        private List<Vector3> StarmapAutopilotPath()
        {
            var path=new List<Vector3>();
            if(!autopilotActive||!HasNavigationTarget||ship==null)return path;
            bool bridges=galacticAutopilot&&galacticDestination!=null&&galacticStopIndex<galacticGateStops.Count;
            if(!bridges)
            {
                path.Add(ship.position);
                path.AddRange(navigationRoute);
                return path;
            }
            // Mid-transit, the line starts from the star of the system being entered.
            path.Add(jumpTransitActive&&jumpTransitDestination!=null?galaxy.Stars[jumpTransitDestination.SystemIndex].Position:ship.position);
            for(int i=galacticStopIndex;i<galacticGateStops.Count;i++)
            {
                var gate=galacticGateStops[i];
                path.Add(galaxy.Stars[gate.SystemIndex].Position);
                path.Add(galaxy.Stars[jumpBridgePairs[gate].SystemIndex].Position);
            }
            path.Add(galaxy.Stars[galacticDestination.SystemIndex].Position);
            return path;
        }

        private bool OnAutopilotRoute(Vector2 dot,System.Func<Vector3,Vector2> point)
        {
            var path=StarmapAutopilotPath();
            if(path.Count<2)return false;
            Vector2 previous=point(path[0]);
            for(int i=1;i<path.Count;i++)
            {
                var waypoint=path[i];
                Vector2 next=point(waypoint),leg=next-previous;
                float along=leg.sqrMagnitude>0f?Mathf.Clamp01(Vector2.Dot(dot-previous,leg)/leg.sqrMagnitude):0f;
                if((dot-previous-leg*along).sqrMagnitude<9f)return true;
                previous=next;
            }
            return false;
        }

        private void DrawStarmapJumpLinks(Rect map,Rect bounds)
        {
            if (jumpNetwork == null) return;
            Color linkColor = new Color(0.48f, 0.52f, 0.55f, 0.52f);
            BeginStarmapLines();
            foreach (var link in jumpNetwork.Connections)
            {
                if(!KnownJumpConnection(link.From,link.To))continue;
                Vector3 from = galaxy.Stars[link.From].Position;
                Vector3 to = galaxy.Stars[link.To].Position;
                Vector2 a = new Vector2(
                    (from.x - bounds.xMin) / bounds.width * map.width,
                    (bounds.yMax - from.z) / bounds.height * map.height);
                Vector2 b = new Vector2(
                    (to.x - bounds.xMin) / bounds.width * map.width,
                    (bounds.yMax - to.z) / bounds.height * map.height);
                // Avoid rendering edges entirely outside one side of the viewport.
                if ((a.x < 0 && b.x < 0) || (a.x > map.width && b.x > map.width) ||
                    (a.y < 0 && b.y < 0) || (a.y > map.height && b.y > map.height))
                    continue;
                DrawStarmapConnection(a, b, linkColor);
            }
            EndStarmapLines();
        }

        private void DrawQuadrants(Rect map,Rect bounds)
        {
            float radius=galaxy.RingBoundary(3),inner=galaxy.RingBoundary(0);
            Vector2 Point(float x,float z)=>new Vector2((x-bounds.xMin)/bounds.width*map.width,(bounds.yMax-z)/bounds.height*map.height);
            Color color=new Color(.75f,.55f,.35f,.32f);
            if(starmapExpanded&&showQuadrants)DrawJurisdictionEdges(map,bounds,true);
            string[] names={"Alpha","Beta","Gamma","Delta"};
            var style=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Italic,fontSize=starmapExpanded?14:10,normal={textColor=new Color(.75f,.55f,.35f,.48f)}};
            for(int i=0;i<4;i++)
            {
                float a=(-45+90*i)*Mathf.Deg2Rad;
                Vector2 pos=Point(Mathf.Sin(a)*radius*1.09f,Mathf.Cos(a)*radius*1.09f);
                if(pos.x>=0&&pos.x<=map.width&&pos.y>=0&&pos.y<=map.height)GUI.Label(new Rect(pos.x-35,pos.y-10,70,20),names[i],style);
            }
        }
        private struct JurisdictionEdge { public Vector2 A,B; public int Left,Right; }
        private readonly List<JurisdictionEdge> jurisdictionEdges=new List<JurisdictionEdge>();
        private JurisdictionEdge[] rawJurisdictionEdges=new JurisdictionEdge[0];
        private GalaxyChunkPrototype jurisdictionMapGalaxy;
        private void BuildJurisdictionEdges(){
            jurisdictionEdges.Clear();jurisdictionMapGalaxy=galaxy;
            float radius=galaxy.RingBoundary(3);
            const int cells=256;
            float step=radius*2f/cells;
            var sectors=new int[cells,cells];
            for(int x=0;x<cells;x++)for(int z=0;z<cells;z++)
                sectors[x,z]=galaxy.GetSector(new Vector3(-radius+(x+.5f)*step,0,-radius+(z+.5f)*step));
            for(int x=0;x<cells;x++)for(int z=0;z<cells;z++){
                float a=-radius+x*step,b=-radius+z*step;
                int here=sectors[x,z];
                if(x+1<cells&&here!=sectors[x+1,z])jurisdictionEdges.Add(new JurisdictionEdge{A=new Vector2(a+step,b),B=new Vector2(a+step,b+step),Left=here,Right=sectors[x+1,z]});
                if(z+1<cells&&here!=sectors[x,z+1])jurisdictionEdges.Add(new JurisdictionEdge{A=new Vector2(a,b+step),B=new Vector2(a+step,b+step),Left=here,Right=sectors[x,z+1]});
            }
            jurisdictionSamples=sectors;
            // Snap central junctions to the exact circle, after tracing the grid.
            rawJurisdictionEdges=jurisdictionEdges.ToArray();
            SmoothJurisdictionEdges(step);
            float central=galaxy.RingBoundary(0);
            var centralNodes=new HashSet<Vector2>();
            foreach(var e in jurisdictionEdges)if(e.Left==1||e.Right==1){centralNodes.Add(e.A);centralNodes.Add(e.B);}
            for(int i=0;i<jurisdictionEdges.Count;i++){
                var e=jurisdictionEdges[i];
                if(e.Left==1||e.Right==1)continue;
                if(centralNodes.Contains(e.A))e.A=e.A.normalized*central;
                if(centralNodes.Contains(e.B))e.B=e.B.normalized*central;
                jurisdictionEdges[i]=e;
            }
            jurisdictionEdges.RemoveAll(e=>e.Left==1||e.Right==1);
        }
        // Trace shared boundary chains, then remove sampling staircases with
        // Ramer-Douglas-Peucker simplification before rounding genuine bends.
        private void SmoothJurisdictionEdges(float step){
            var original=jurisdictionEdges.ToArray();
            var nodes=new Dictionary<Vector2Int,List<int>>();
            Vector2Int Key(Vector2 p)=>new Vector2Int(Mathf.RoundToInt(p.x/step),Mathf.RoundToInt(p.y/step));
            void Add(Vector2 p,int i){
                var key=Key(p);
                if(!nodes.TryGetValue(key,out var list)){list=new List<int>();nodes.Add(key,list);}
                list.Add(i);
            }
            for(int i=0;i<original.Length;i++){Add(original[i].A,i);Add(original[i].B,i);}
            bool Same(JurisdictionEdge a,JurisdictionEdge b)=>
                (a.Left==b.Left&&a.Right==b.Right)||(a.Left==b.Right&&a.Right==b.Left);
            bool Junction(Vector2 p,int i){
                var list=nodes[Key(p)];
                return list.Count!=2||!Same(original[list[0]],original[list[1]]);
            }
            var used=new bool[original.Length];
            jurisdictionEdges.Clear();
            void Trace(int seed,Vector2 start){
                var e=original[seed];var points=new List<Vector2>{start};
                int current=seed;Vector2 p=start;
                while(!used[current]){
                    used[current]=true;
                    var edge=original[current];
                    p=Key(p)==Key(edge.A)?edge.B:edge.A;points.Add(p);
                    if(Junction(p,current))break;
                    var adjacent=nodes[Key(p)];
                    current=adjacent[0]==current?adjacent[1]:adjacent[0];
                }
                if(points.Count<2)return;
                bool closed=Key(points[0])==Key(points[points.Count-1]);
                var keep=new bool[points.Count];keep[0]=keep[points.Count-1]=true;
                void Simplify(int lo,int hi){
                    Vector2 from=points[lo],delta=points[hi]-from;
                    float length=delta.sqrMagnitude,best=step*step*1.44f;int split=-1;
                    for(int i=lo+1;i<hi;i++){
                        float t=length>0?Mathf.Clamp01(Vector2.Dot(points[i]-from,delta)/length):0;
                        float d=(points[i]-from-delta*t).sqrMagnitude;
                        if(d>best){best=d;split=i;}
                    }
                    if(split>=0){keep[split]=true;Simplify(lo,split);Simplify(split,hi);}
                }
                Simplify(0,points.Count-1);
                var contour=new List<Vector2>();
                for(int i=0;i<points.Count;i++)if(keep[i])contour.Add(points[i]);
                // Preserve small closed enclaves even if below simplification tolerance.
                if(closed&&contour.Count<4)contour=points;
                void Emit(Vector2 from,Vector2 to){
                    if((from-to).sqrMagnitude>.001f)jurisdictionEdges.Add(new JurisdictionEdge{A=from,B=to,Left=e.Left,Right=e.Right});
                }
                Vector2 prev=contour[0];
                for(int i=1;i<contour.Count-1;i++){
                    Vector2 corner=contour[i];
                    float trim=Mathf.Min(step*2f,Mathf.Min(Vector2.Distance(corner,contour[i-1]),Vector2.Distance(corner,contour[i+1]))*.35f);
                    Vector2 from=corner+(contour[i-1]-corner).normalized*trim;
                    Vector2 to=corner+(contour[i+1]-corner).normalized*trim;
                    Emit(prev,from);prev=from;
                    for(int k=1;k<=6;k++){
                        float t=k/6f,u=1-t;Vector2 next=u*u*from+2*u*t*corner+t*t*to;
                        Emit(prev,next);prev=next;
                    }
                }
                Emit(prev,contour[contour.Count-1]);
            }
            for(int i=0;i<original.Length;i++){
                if(used[i])continue;
                if(Junction(original[i].A,i))Trace(i,original[i].A);
                else if(Junction(original[i].B,i))Trace(i,original[i].B);
            }
            for(int i=0;i<original.Length;i++)if(!used[i])Trace(i,original[i].A);
        }
        private static int SectorQuadrant(int sector){
            if(sector==1)return -1;
            int offset=sector<14?2:sector<38?14:38;
            int count=sector<14?12:sector<38?24:36;
            return (sector-offset)/(count/4);
        }
        private void DrawJurisdictionEdges(Rect map,Rect bounds,bool quadrants){
            if(jurisdictionMapGalaxy!=galaxy)BuildJurisdictionEdges();
            Vector2 Point(Vector2 p)=>new Vector2((p.x-bounds.xMin)/bounds.width*map.width,(bounds.yMax-p.y)/bounds.height*map.height);
            Color color=quadrants?new Color(.75f,.55f,.35f,.8f):new Color(.43f,.75f,.85f,.78f);
            BeginStarmapLines();
            if(smoothBorders&&!quadrants&&KnownSector(1)){
                float radius=galaxy.RingBoundary(0);
                for(int i=0;i<180;i++){
                    float a=i*Mathf.PI*2/180,b=(i+1)*Mathf.PI*2/180;
                    DrawStarmapConnection(Point(new Vector2(Mathf.Sin(a),Mathf.Cos(a))*radius),Point(new Vector2(Mathf.Sin(b),Mathf.Cos(b))*radius),color);
                }
            }
            IEnumerable<JurisdictionEdge> edges=smoothBorders?(IEnumerable<JurisdictionEdge>)jurisdictionEdges:rawJurisdictionEdges;
            foreach(var e in edges){
                if(quadrants){if(SectorQuadrant(e.Left)==SectorQuadrant(e.Right))continue;}
                else if(!KnownSector(e.Left)&&!KnownSector(e.Right))continue;
                DrawStarmapConnection(Point(e.A),Point(e.B),color);
            }
            EndStarmapLines();
        }
        private void DrawSectorGrid(Rect map,Rect bounds)=>DrawJurisdictionEdges(map,bounds,false);

        // Map lines are sent to the graphics card as one strip per segment, many segments to a
        // draw call. Drawing them a pixel at a time cost tens of thousands of draw calls once the
        // whole network was charted. Between Begin and End, draw nothing but lines.
        private Material starmapLineMaterial;
        private bool starmapLinesOpen;
        private void BeginStarmapLines()
        {
            if(starmapLinesOpen||Event.current.type!=EventType.Repaint)return;
            if(starmapLineMaterial==null)
            {
                starmapLineMaterial=new Material(Shader.Find("Hidden/Internal-Colored")){hideFlags=HideFlags.HideAndDontSave};
                starmapLineMaterial.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                starmapLineMaterial.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                starmapLineMaterial.SetInt("_Cull",(int)UnityEngine.Rendering.CullMode.Off);
                starmapLineMaterial.SetInt("_ZWrite",0);
                starmapLineMaterial.SetInt("_ZTest",(int)UnityEngine.Rendering.CompareFunction.Always);
            }
            starmapLineMaterial.SetPass(0);
            GL.Begin(GL.QUADS);
            starmapLinesOpen=true;
        }

        private void EndStarmapLines()
        {
            if(!starmapLinesOpen)return;
            GL.End();
            starmapLinesOpen=false;
        }

        private void DrawStarmapConnection(Vector2 a, Vector2 b, Color color)
        {
            if(Event.current.type!=EventType.Repaint)return;
            // Clip the line segment to the map rectangle before drawing.
            Vector2 d = b - a;
            float start = 0f, end = 1f;
            float[] p = { -d.x, d.x, -d.y, d.y };
            float[] q = { a.x, starmapClipSize.x - a.x, a.y, starmapClipSize.y - a.y };
            for (int i = 0; i < 4; i++)
            {
                if (Mathf.Abs(p[i]) < 0.00001f)
                {
                    if (q[i] < 0f) return;
                    continue;
                }
                float t = q[i] / p[i];
                if (p[i] < 0f) start = Mathf.Max(start, t);
                else end = Mathf.Min(end, t);
                if (start > end) return;
            }
            const float half = .75f;
            Vector2 offset = new Vector2(half, half);
            Vector2 from = a + d * start + offset;
            Vector2 to = a + d * end + offset;
            Vector2 along = (to - from).sqrMagnitude > .0001f ? (to - from).normalized : Vector2.right;
            from -= along * half;
            to += along * half;
            Vector2 side = new Vector2(-along.y, along.x) * half;
            bool alone = !starmapLinesOpen;
            if (alone) BeginStarmapLines();
            GL.Color(color);
            GL.Vertex3(from.x + side.x, from.y + side.y, 0f);
            GL.Vertex3(to.x + side.x, to.y + side.y, 0f);
            GL.Vertex3(to.x - side.x, to.y - side.y, 0f);
            GL.Vertex3(from.x - side.x, from.y - side.y, 0f);
            if (alone) EndStarmapLines();
        }

        private void HandleStarmapSelection(Rect map, Rect bounds)
        {
            Event e = Event.current;
            if (e.type != (starmapExpanded ? EventType.MouseUp : EventType.MouseDown) || e.button != 0 ||
                !map.Contains(e.mousePosition) || (!starmapExpanded&&e.mousePosition.x>map.xMax-22) || OverGlobalDevtools(e.mousePosition)) return;
            if(HandleModuleMapClick(map,bounds))return;
            GalaxyChunkPrototype.Body nearest = null;
            float best = 7f;
            foreach (var star in galaxy.Stars)
            {
                if(!KnownStar(star.SystemIndex)||!StarmapSystemVisible(star))continue;
                float x = map.x + (star.Position.x - bounds.xMin) / bounds.width * map.width;
                float y = map.y + (bounds.yMax - star.Position.z) / bounds.height * map.height;
                float dist = Vector2.Distance(e.mousePosition, new Vector2(x, y));
                if (dist >= best) continue;
                best = dist;
                nearest = star;
            }
            foreach (var end in VisibleStarmapWormholes())
            {
                Vector2 p = WormholeMapPoint(end, map, bounds) + map.position;
                float dist = Vector2.Distance(e.mousePosition, p);
                if (dist < best) { best = dist; nearest = end; }
            }
            if (nearest!=null)starmapSelection=nearest;
            if (teleportEnabled && (starmapExpanded ? starmapClickCount : e.clickCount) >= 2 && !IsDocked)
            {
                Vector3 point=new Vector3(bounds.xMin+(e.mousePosition.x-map.x)/map.width*bounds.width,
                    0f,bounds.yMax-(e.mousePosition.y-map.y)/map.height*bounds.height);
                TeleportTo(nearest!=null?ArrivalPoint(nearest):point);
                e.Use();
                return;
            }
            // Empty map clicks leave the previous selection intact.
            e.Use();
        }
    }
}
