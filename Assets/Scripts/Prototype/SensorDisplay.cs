using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private Texture2D radarPixel;
        private bool showStarmap;
        private bool showSectorGrid = true;
        private int sensorZoomTier = 1;
        private float expandedSensorRange = 8000f;
        private int starmapZoomTier = 1;
        private bool sensorExpanded;
        private Vector3 sensorPanOffset;
        private bool sensorPanned, sensorPointerDown, sensorDragging;
        private Vector2 sensorPress;
        private int sensorClickCount;
        private bool selectionFromSensors;
        private bool starmapExpanded;
        private float expandedStarmapZoom = 0.4f;
        private Vector2 starmapPanCenter, starmapPress;
        private bool starmapPanned, starmapPointerDown, starmapDragging;
        private int starmapClickCount;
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

        // Display zoom is independent of the ship's intrinsic sensor detection radius.
        private float BaseSensorRange => (activeShipDefinition!=null?activeShipDefinition.sensorRange:10000f);
        private static readonly float[] SensorRanges = { 3000f, 8000f, 20000f };
        private void DrawRadarLine(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, radarPixel);
            GUI.color = previous;
        }

        private void DrawRadarCircle(float x, float y, float radius, Color tint)
        {
            if (radius < 0.5f) return;
            int segments = Mathf.Clamp(Mathf.CeilToInt(radius * 0.65f), 48, 320);
            for (int i = 0; i < segments; i++)
            {
                float theta = i * Mathf.PI * 2f / segments;
                float px = x + Mathf.Cos(theta) * radius;
                float py = y + Mathf.Sin(theta) * radius;
                DrawRadarLine(new Rect(px, py, 1.5f, 1.5f), tint);
            }
        }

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

        private Texture2D radarDiscTexture;
        private Texture2D RadarDiscTexture()
        {
            if (radarDiscTexture != null) return radarDiscTexture;
            const int size = 64;
            radarDiscTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            radarDiscTexture.filterMode = FilterMode.Bilinear;
            radarDiscTexture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - size * 0.5f) / (size * 0.5f);
                    float dy = (y + 0.5f - size * 0.5f) / (size * 0.5f);
                    float alpha = Mathf.Clamp01((1f - Mathf.Sqrt(dx * dx + dy * dy)) * 12f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            radarDiscTexture.SetPixels(pixels);
            radarDiscTexture.Apply();
            return radarDiscTexture;
        }

        private void DrawRadarDisc(float x, float y, float radius, Color tint)
        {
            float diameter = Mathf.Max(3f, radius * 2f);
            Color previous = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(x-diameter*.5f-1,y-diameter*.5f-1,diameter+2,diameter+2),RadarDiscTexture());
            GUI.color = tint;
            GUI.DrawTexture(new Rect(x - diameter * 0.5f, y - diameter * 0.5f,
                diameter, diameter), RadarDiscTexture());
            GUI.color = previous;
        }

        private string JumpDistanceToSystem(int destinationSystem)
        {
            if (galaxy == null || jumpNetwork == null ||
                destinationSystem < 0 || destinationSystem >= galaxy.Stars.Count)
                return "UNKNOWN";
            int origin = ClosestStarIndex(ship.position);
            if (origin == destinationSystem) return "0";
            var distances = new int[galaxy.Stars.Count];
            for (int i = 0; i < distances.Length; i++) distances[i] = -1;
            var queue = new System.Collections.Generic.Queue<int>();
            distances[origin] = 0;
            queue.Enqueue(origin);
            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                foreach (var link in jumpNetwork.Connections)
                {
                    int adjacent = link.From == current ? link.To :
                        link.To == current ? link.From : -1;
                    if (adjacent < 0 || distances[adjacent] >= 0) continue;
                    distances[adjacent] = distances[current] + 1;
                    if (adjacent == destinationSystem)
                        return distances[adjacent].ToString();
                    queue.Enqueue(adjacent);
                }
            }
            return "NO GATE ROUTE";
        }

        private Rect ExpandedNavigationRect()
        {
            float top=PlayerStatusFullInset+8f;
            return new Rect(18f, top, Screen.width - 36f, Mathf.Max(40f,Screen.height-top-18f));
        }

        private static void DrawNavigationBackground(Rect panel)
        {
            Color old = GUI.color;
            GUI.color = new Color(0.055f, 0.075f, 0.095f, 0.97f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private Vector2? sensorPosition, starmapPosition, selectedObjectPosition;
        private int draggingPanel;
        private Vector2 panelDragOffset;

        private Rect FloatingRect(Vector2? position, Rect fallback)
        {
            Vector2 p = position ?? fallback.position;
            fallback.x = Mathf.Clamp(p.x, 0f, Mathf.Max(0f, Screen.width - fallback.width));
            float top=PlayerStatusFullInset;
            if(PlayerStatusCardVisible&&fallback.x<PlayerStatusPortraitRect().xMax)top=Mathf.Max(top,PlayerStatusPortraitRect().yMax);
            float minY=Mathf.Min(top,Mathf.Max(0f,Screen.height-fallback.height));
            fallback.y = Mathf.Clamp(p.y, minY, Mathf.Max(minY, Screen.height - fallback.height));
            return fallback;
        }

        private Rect SensorPanelRect() => sensorExpanded ? ExpandedNavigationRect() :
            (UnifiedFlight ? HudSection(2) : FloatingRect(sensorPosition, new Rect(Screen.width - 234f, Screen.height - 272f, 220f, 258f)));
        private Rect StarmapPanelRect() => starmapExpanded ? ExpandedNavigationRect() :
            (UnifiedFlight ? HudSection(0) : FloatingRect(starmapPosition, new Rect(14f, Screen.height - 272f, 220f, 258f)));
        private bool HasSelectedObject => ProbeSelected || selectedRecoverable != null || selectedNpc != null || selectedNavigationBody != null;
        private bool selectedObjectMinimized;
        private string SelectedObjectName => ProbeSelected?"Reconnaissance Probe":selectedNpc != null ? selectedNpc.Definition.displayName + "-class" :
            selectedNavigationBody != null ? ChartedObjectName(selectedNavigationBody) : "No object selected";
        private Rect SelectedObjectPanelRect()
        {
            if(UnifiedFlight)return CompactSelectedRect();
            float h = selectedNpc != null ? NpcInfoHeight + 82f :
                selectedNavigationBody != null ? SelectedInfoHeight(selectedNavigationBody, selectionFromSensors) + 82f : 42f;

            return FloatingRect(selectedObjectPosition, new Rect(Screen.width - 554f,
                Screen.height - h - 14f, 308f, h));
        }

        private Rect DragPanel(Rect panel, int id, ref Vector2? position, float reservedRight)
        {
            if(UnifiedFlight&&id!=5&&id!=12)return panel;
            Event e = Event.current;
            Rect header = new Rect(panel.x, panel.y, panel.width - reservedRight, 32f);
            if (e.type == EventType.MouseDown && e.button == 0 && header.Contains(e.mousePosition) &&
                (id==5 || id==8 || activeWindowInput==id))
            {
                draggingPanel = id;
                panelDragOffset = e.mousePosition - panel.position;
                e.Use();
            }
            if (draggingPanel == id && e.type == EventType.MouseDrag)
            {
                position = e.mousePosition - panelDragOffset;
                panel = FloatingRect(position, panel);
                position = panel.position;
                e.Use();
            }
            if (draggingPanel == id && e.type == EventType.MouseUp)
            {
                draggingPanel = 0;
                e.Use();
            }
            return panel;
        }

        private Vector2 hudSelectedScroll,hudCargoScroll;
        private void DrawFloatingSelectedObject()
        {
            if(hailNpc!=selectedNpc||hailStation!=selectedNavigationBody||(hailNpc!=null&&!CanHailNpc(hailNpc))||(hailStation!=null&&(!CanHailStation(hailStation)||(hailStation.StationType==GalaxyChunkPrototype.StationArchetype.PirateHaven&&!StationDockPermitted(hailStation))))||ProbeSelected||selectedRecoverable!=null)CloseHail();
            if (!HasSelectedObject && !UnifiedFlight) return;
            Rect panel = DragPanel(SelectedObjectPanelRect(), 3, ref selectedObjectPosition, 40f);
            DrawNavigationBackground(panel);
            GUI.Box(panel, GUIContent.none);
            if(!HasSelectedObject){DrawEmptySelection(panel);return;}
            if(ProbeSelected){DrawProbeInfo(panel,!selectionFromSensors);return;}
            if(selectedRecoverable!=null){DrawCompactRecoverable(panel);return;}
            if(UnifiedFlight&&selectedNpc!=null){DrawCompactNpc(panel);return;}
            if(UnifiedFlight&&selectedNavigationBody!=null){DrawCompactBody(panel);return;}
            bool scroll=UnifiedFlight;
            if(scroll){float contentHeight=(selectedNpc!=null?NpcInfoHeight:SelectedInfoHeight(selectedNavigationBody,selectionFromSensors))+48;hudSelectedScroll=GUI.BeginScrollView(new Rect(panel.x+3,panel.y+3,panel.width-6,panel.height-6),hudSelectedScroll,new Rect(0,0,panel.width-24,contentHeight));}
            var info = new Rect(scroll?2:panel.x + 9f, scroll?0:panel.y + 34f, scroll?panel.width-28:panel.width - 18f,
                selectedNpc != null ? NpcInfoHeight : SelectedInfoHeight(selectedNavigationBody, selectionFromSensors));
            if (selectedNpc != null)
            {
                DrawNpcInfo(info);

            }
            else
            {
                DrawSelectedObjectInfo(info, selectionFromSensors);
                DrawSelectionActions(new Rect(info.x, info.yMax + 7f, info.width, 30f));
            }
            if(scroll)GUI.EndScrollView();
            if (Event.current.isMouse && panel.Contains(Event.current.mousePosition)) Event.current.Use();
        }

        private WorldTraffic.Npc trackingNpc;
        private bool continuousFollow;
        private float followAngle,followDistance;
        private bool followDrive;
        private static bool ShipContactAvailable(WorldTraffic.Npc n)=>n!=null&&!n.Retired&&n.State!=WorldTraffic.State.Docked&&n.State!=WorldTraffic.State.Jumping;
        private void StartNpcTracking(WorldTraffic.Npc n,bool follow)
        {
            if(!DroneTargetValid(n))return;
            trackingNpc=n;continuousFollow=follow;followDrive=false;
            followAngle=Random.Range(-35f,35f);followDistance=Mathf.Max(50f,n.Definition.visualLength+activeShipDefinition.visualLength)+Random.Range(0f,30f);
            if(relativisticDriveEngaged||relativisticDriveCharging)DisengageRelativisticDrive();
            autopilotActive=false;galacticAutopilot=false;autoSpeedDeparturePending=false;
        }
        private void UpdateNpcTracking()
        {
            if(trackingNpc==null)return;
            if(!ShipContactAvailable(trackingNpc)||autopilotActive||IsDocked||jumpTransitActive){StopShipTracking();return;}
            Vector3 heading=trackingNpc.FlightHeading.sqrMagnitude>.01f?trackingNpc.FlightHeading.normalized:trackingNpc.Velocity.sqrMagnitude>.01f?trackingNpc.Velocity.normalized:ship.forward;
            Vector3 goal=trackingNpc.Position;
            if(continuousFollow)goal-=Quaternion.AngleAxis(followAngle,Vector3.up)*heading*followDistance;
            Vector3 delta=goal-ship.position;delta.y=0;
            if(continuousFollow){
                bool leadCharging=trackingNpc.ChargeProgress>0;
                if((leadCharging||trackingNpc.Relativistic)&&!followDrive&&!relativisticDriveEngaged&&!relativisticDriveCharging&&Time.time>=autoDriveRetryAfter){
                    ToggleRelativisticDrive();followDrive=relativisticDriveCharging;
                }
                if(followDrive&&relativisticDriveCharging){
                    // Wait for the leader's actual engagement, rather than finishing early.
                    relativisticCountdown=trackingNpc.Relativistic?.05f:Mathf.Max(.15f,trackingNpc.Definition.rdSpoolTime*ReactorRules.Spool(trackingNpc.DrivePower)*(1f-trackingNpc.ChargeProgress));
                }
                if(followDrive&&!leadCharging&&!trackingNpc.Relativistic){DisengageRelativisticDrive();followDrive=false;}
                if(relativisticDriveEngaged){
                    rotationInput=Mathf.Clamp(Vector3.SignedAngle(ship.forward,heading,Vector3.up)/15f,-1,1);
                    return;
                }
            }
            float distance=delta.magnitude;
            if(!continuousFollow&&distance<=50){trackingNpc=null;brakeInput=true;return;}
            Vector3 desired=(continuousFollow?trackingNpc.Velocity:Vector3.zero)+delta.normalized*Mathf.Clamp((distance-(continuousFollow?0f:50f))*.6f,-maxSpeed,maxSpeed);
            desired=Vector3.ClampMagnitude(desired,maxSpeed);
            Vector3 error=ship.InverseTransformDirection(desired-velocity);
            forwardInput=Mathf.Clamp(error.z/Mathf.Max(1,forwardAcceleration),-1,1);
            lateralInput=Mathf.Clamp(error.x/Mathf.Max(1,lateralAcceleration),-1,1);
            rotationInput=continuousFollow?Mathf.Clamp(Vector3.SignedAngle(ship.forward,heading,Vector3.up)/30,-1,1):distance>1?Mathf.Clamp(Vector3.SignedAngle(ship.forward,delta,Vector3.up)/30,-1,1):0;
            brakeInput=false;
        }
        private void StopShipTracking(){
            trackingNpc=null;
            if(followDrive&&(relativisticDriveEngaged||relativisticDriveCharging))DisengageRelativisticDrive();
            followDrive=false;
        }
        private void EndShipInteractions(bool all=false){
            if(all||!ShipContactAvailable(trackingNpc))StopShipTracking();
            if(all||!ShipContactAvailable(selectedNpc))selectedNpc=null;
            if(all||!ShipContactAvailable(droneLock))droneLock=null;
            if(all||!ShipContactAvailable(pendingDroneLock)){pendingDroneLock=null;droneLockProgress=0;}
            if(all||!ShipContactAvailable(autoAttackTarget)){autoAttack=false;autoAttackTarget=null;}
            if(identificationTarget!=null&&(all||!ShipContactAvailable(identificationTarget)))FinishIdentificationScan(false);
            if(cargoScanTarget!=null&&(all||!ShipContactAvailable(cargoScanTarget)))FinishCargoScan("target unavailable");
            if(towedNpc!=null&&(all||!ShipContactAvailable(towedNpc)))ReleaseTow("target unavailable");
            engagedNpcs.RemoveWhere(n=>all||!ShipContactAvailable(n));
        }
        private void DrawObjectPortrait(Rect p,Sprite sprite)
        {
            DrawReadoutInset(p);
            if(sprite==null)return;
            Rect t=sprite.rect;float aspect=t.width/Mathf.Max(1,t.height);
            float w=Mathf.Min(p.width-6,(p.height-6)*aspect),h=w/aspect;
            GUI.DrawTextureWithTexCoords(new Rect(p.center.x-w/2,p.center.y-h/2,w,h),sprite.texture,new Rect(t.x/sprite.texture.width,t.y/sprite.texture.height,t.width/sprite.texture.width,t.height/sprite.texture.height));
        }
        // Shared geometry for every selected object; only the contents and enabled actions vary.
        private Rect TargetPortraitRect(Rect p)
        {
            float side=Mathf.Max(1,Mathf.Min((p.width-12)*.25f,p.height-25-2*TargetActionHeight(p)-12));
            return new Rect(p.x+4,p.y+25,side,side);
        }
        private void DrawTargetHeading(Rect p,string name,string type,string affiliation,bool locked)
        {
            float x=p.x+4,w=p.width-8;
            var title=new GUIStyle(GUI.skin.label){fontSize=14,fontStyle=FontStyle.Bold,richText=true,clipping=TextClipping.Clip};
            GUI.Label(new Rect(x,p.y+2,w,21),new GUIContent(name,name),title);
        }
        private float TargetActionHeight(Rect p)=>Mathf.Max(1,Mathf.Min((p.width-16)/3f,(p.height-132)/2f));
        private float TargetInfoRow(Rect p)=>Mathf.Min(17,Mathf.Max(7,(p.height-25-2*TargetActionHeight(p)-14)/6));
        private Rect TargetActionRect(Rect p,int slot)
        {
            float side=TargetActionHeight(p),gap=3;
            float pitch=Mathf.Max(0,(p.width-10-side)/2f);
            return new Rect(p.x+5+(slot%3)*pitch,p.yMax-2*side-gap-5+(slot/3)*(side+gap),side,side);
        }
        private readonly System.Collections.Generic.Dictionary<string,Texture2D> contextIcons=new System.Collections.Generic.Dictionary<string,Texture2D>();
        private static string ContextIconName(string key){
            switch(key){
                case "approach": return "approach";
                case "follow": return "follow";
                case "stop": return "stop";
                case "hail": return "hail";
                case "dock": return "dock";
                case "jump": return "jump";
                case "traverse": return "traverse";
                case "scan": return "scan";
                default:return "approach";
            }
        }
        private bool TargetAction(Rect p,int slot,int icon,string label,bool enabled)
        {
            Rect r=TargetActionRect(p,slot);
            if(!enabled){DrawReadoutInset(r);return false;}
            string key=label.ToLowerInvariant();
            if(key=="autopilot")key="approach";
            if(!contextIcons.TryGetValue(key,out var texture)){
                texture=Resources.Load<Texture2D>("UI/ContextIcons/"+ContextIconName(key));
                contextIcons[key]=texture;
            }
            DrawReadoutInset(r);
            bool pressed=GUI.Button(r,GUIContent.none,GUIStyle.none);
            if(texture!=null){
                var old=GUI.color;
                bool hover=r.Contains(Event.current.mousePosition);
                float brightness=hover?((Mouse.current!=null&&Mouse.current.leftButton.isPressed)?.75f:1.12f):1f;
                GUI.color=new Color(old.r*brightness,old.g*brightness,old.b*brightness,old.a);
                GUI.DrawTexture(r,texture,ScaleMode.ScaleToFit,true);
                GUI.color=old;
            }else{DrawReadoutInset(r);GUI.Label(r,label);}
            QueueHudTooltip(r,label);
            return pressed;
        }
        // Hail changes only the selected object's six action cells.
        private const float HailRange=500f;
        private WorldTraffic.Npc hailNpc;
        private GalaxyChunkPrototype.Body hailStation;
        private readonly HashSet<WorldTraffic.Npc> hailedRumourShips=new HashSet<WorldTraffic.Npc>();
        private readonly HashSet<GalaxyChunkPrototype.Body> hailedRumourStations=new HashSet<GalaxyChunkPrototype.Body>();
        private readonly HashSet<string> hailedRumourKeys=new HashSet<string>();
        private bool CanHailNpc(WorldTraffic.Npc n)=>ship!=null&&!IsDocked&&!playerWrecked&&!jumpTransitActive&&!relativisticDriveEngaged&&WorldTraffic.ContactAvailable(n)&&!n.HailAbandoned&&!n.Relativistic&&Vector3.Distance(ship.position,NpcPosition(n))<=HailRange;
        private bool CanHailStation(GalaxyChunkPrototype.Body b)=>b!=null&&b.Kind==GalaxyChunkPrototype.BodyKind.Station&&ship!=null&&!IsDocked&&!playerWrecked&&!jumpTransitActive&&!relativisticDriveEngaged&&Vector3.Distance(ship.position,b.Position)<=HailRange;
        private void OpenHail(WorldTraffic.Npc n,GalaxyChunkPrototype.Body b)
        {
            if(b!=null && b.StationType==GalaxyChunkPrototype.StationArchetype.PirateHaven && !StationDockPermitted(b))
            {
                CloseHail();
                Log(ShipLog.Category.Communications,b.Name+": Go away.");
                return;
            }
            hailNpc=n;hailStation=b;
            string name=n!=null?n.Definition.displayName:b.Name;
            Log(ShipLog.Category.Communications,name+": We read you. Go ahead.");
        }
        private void CloseHail(){hailNpc=null;hailStation=null;}
        private bool HailAction(Rect p,int slot,string label)
        {
            Rect r=TargetActionRect(p,slot);
            DrawReadoutInset(r);
            var style=new GUIStyle(GUI.skin.button){fontSize=10,wordWrap=true,alignment=TextAnchor.MiddleCenter,padding=new RectOffset(2,2,2,2)};
            bool clicked=GUI.Button(r,label,style);
            QueueHudTooltip(r,label.Replace("\n"," "));
            return clicked;
        }
        private bool DrawHailActions(Rect p)
        {
            if(hailNpc==null&&hailStation==null)return false;
            if(hailNpc!=null&&hailNpc.HailCompliant)
            {
                var n=hailNpc;
                if(HailAction(p,0,"Transfer\ncredits"))TakeHailCredits(n);
                if(HailAction(p,1,"Transfer\ncargo"))TakeHailCargo(n);
                if(n.HailPoweredDown)DrawReadoutInset(TargetActionRect(p,2));
                else if(HailAction(p,2,"Power\ndown")){if(worldTraffic.PowerDownSurrendered(n))Log(ShipLog.Category.Communications,n.Definition.displayName+": Systems powered down.");}
                if(n.CombatHull<n.Definition.hull*.15f&&!n.HailAbandonAttempted)
                {
                    if(HailAction(p,3,"Abandon\nship"))
                    {
                        bool accepted=worldTraffic.TryAbandonSurrendered(n);
                        Log(ShipLog.Category.Communications,n.Definition.displayName+(accepted?": We are abandoning ship.":": We will not abandon our vessel."));
                        if(accepted)
                        {
                            if(n.Authority==WorldTraffic.Organization.None&&worldTraffic.ReportPlayerHijacking(n,ship.position,out var witness))
                                Log(ShipLog.Category.Warning,witness.Authority+" "+witness.Definition.displayName+" reported a hijacking. Wanted status updated.");
                            CloseHail();
                        }
                    }
                }
                else DrawReadoutInset(TargetActionRect(p,3));
                if(HailAction(p,4,"Release")){worldTraffic.ReleaseSurrendered(n);Log(ShipLog.Category.Communications,n.Definition.displayName+": Resuming operations.");CloseHail();}
                if(HailAction(p,5,"Back"))CloseHail();
                return true;
            }
            if(HailAction(p,0,"Ask about\nrumours"))RequestHailRumour();
            int firstEmpty=1;
            if(hailNpc!=null&&!hailNpc.HailAbandoned){if(HailAction(p,1,"Demand\nsurrender"))RequestSurrender(hailNpc);firstEmpty=2;}
            if(hailStation!=null){
                var station=hailStation;
                if(HailAction(p,1,"Request\ndocking")){CloseHail();RequestObjectInteraction(station);return true;}
                firstEmpty=2;
            }
            for(int i=firstEmpty;i<5;i++)DrawReadoutInset(TargetActionRect(p,i));
            if(HailAction(p,5,"Back"))CloseHail();
            return true;
        }
        private void RequestSurrender(WorldTraffic.Npc n)
        {
            if(!CanHailNpc(n)||worldTraffic==null||droneDurability==null)return;
            InitDroneNpc(n);
            var response=worldTraffic.DemandSurrender(n,ship.position,activeShipDefinition,droneDurability.Hull,droneDurability.Shields,systemPower[4],systemPower[0]);
            string name=n.Definition.displayName;
            if(response==WorldTraffic.SurrenderResponse.Wait){Log(ShipLog.Category.Communications,name+": Our answer has not changed.");return;}
            if(response==WorldTraffic.SurrenderResponse.Unavailable)return;
            if(worldTraffic.ReportPlayerAssault(n,ship.position,out var witness,false))
                Log(ShipLog.Category.Warning,witness.Authority+" "+witness.Definition.displayName+" reported a hold-up. Wanted status applied.");
            switch(response)
            {
                case WorldTraffic.SurrenderResponse.Surrender:engagedNpcs.Remove(n);Log(ShipLog.Category.Communications,name+": We surrender. Awaiting instructions.");break;
                case WorldTraffic.SurrenderResponse.Flee:Log(ShipLog.Category.Communications,name+": Negative. Attempting to escape.");break;
                case WorldTraffic.SurrenderResponse.Resist:engagedNpcs.Add(n);Log(ShipLog.Category.Communications,name+": Stand down or we will open fire.");break;
                default:Log(ShipLog.Category.Communications,name+": We are not concerned by your threats.");break;
            }
        }
        private void TakeHailCredits(WorldTraffic.Npc n)
        {
            if(!CanHailNpc(n)||!n.HailCompliant)return;
            long amount=System.Math.Min(worldTraffic.SurrenderedCredits(n),long.MaxValue-playerCredits);
            if(amount<=0){Log(ShipLog.Category.Communications,n.Definition.displayName+": No further credits available.");return;}
            n.HailCredits-=amount;playerCredits+=amount;
            Log(ShipLog.Category.Commerce,"Received "+amount.ToString("N0")+" ₵ from "+n.Definition.displayName+".");
        }
        private void TakeHailCargo(WorldTraffic.Npc n)
        {
            if(!CanHailNpc(n)||!n.HailCompliant)return;
            int free=Mathf.Max(0,PlayerCargoCapacity-PlayerCargoUsed),total=0;
            for(int i=0;i<CommodityMarket.Names.Length&&free>0;i++)
            {
                var commodity=(WorldTraffic.Commodity)i;
                int held=playerCargo.Quantity(commodity);
                int taken=n.Cargo.Remove(commodity,free);
                if(taken<=0)continue;
                playerAverageCosts[i]=playerAverageCosts[i]*held/(held+taken);
                if(n.Affiliation==WorldTraffic.Npc.Allegiance.Pirate)playerCargo.Add(commodity,taken);
                else playerCargo.AddStolen(commodity,taken,worldTraffic.SystemAt(n.Position),marketTime);
                free-=taken;total+=taken;
                Log(ShipLog.Category.Commerce,"Received "+taken+" "+CommodityMarket.Names[i]+" from "+n.Definition.displayName+".");
            }
            if(total==0)Log(ShipLog.Category.Communications,n.Definition.displayName+(free==0?": Your cargo hold is full.":": No cargo remains."));
        }
        private void RequestHailRumour()
        {
            if(hailNpc==null&&hailStation==null)return;
            hailedRumourShips.RemoveWhere(n=>n.Retired);
            string source=hailNpc!=null?hailNpc.Definition.displayName:hailStation.Name;
            bool first=hailNpc!=null?hailedRumourShips.Add(hailNpc):hailedRumourStations.Add(hailStation);
            if(!first){Log(ShipLog.Category.Communications,source+": I've told you all I know.");return;}
            if(UnityEngine.Random.value>=.4f){Log(ShipLog.Category.Communications,source+": I haven't heard anything interesting.");return;}
            var leads=RumourLeads(hailNpc!=null?NpcPosition(hailNpc):hailStation.Position);
            var lead=leads.Find(l=>!hailedRumourKeys.Contains(l.Key));
            if(lead==null){Log(ShipLog.Category.Communications,source+": I haven't heard anything interesting.");return;}
            hailedRumourKeys.Add(lead.Key);knownSystems.Add(lead.System);
            Log(ShipLog.Category.Communications,source+": "+lead.Message);
            Log(ShipLog.Category.Intelligence,"Rumour ("+source+"): "+lead.Message);
        }

        private void DrawEmptySelection(Rect p)
        {
            float bottom=TargetActionRect(p,0).y;
            float available=Mathf.Max(1,bottom-p.y-12);
            float side=Mathf.Max(1,Mathf.Min(p.width-12,available*.55f));
            Rect art=new Rect(p.center.x-side*.5f,p.y+6,side,side);
            DrawObjectPortrait(art,null);
            var style=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Italic,wordWrap=true,fontSize=12};
            GUI.Label(new Rect(p.x+5,art.yMax+3,p.width-10,Mathf.Max(1,bottom-art.yMax-6)),"No Object Selected",style);
            FillTargetActions(p,0);
        }
        private void FillTargetActions(Rect p,int count)
        {
            for(int i=count;i<6;i++)DrawReadoutInset(TargetActionRect(p,i));
        }
        private void DrawCompactRecoverable(Rect p){
            var o=selectedRecoverable;
            DrawTargetHeading(p,o.name,o.kind,"",false);
            Rect art=TargetPortraitRect(p);var renderer=o.visual.GetComponentInChildren<SpriteRenderer>();
            var old=GUI.color;if(o.kind=="wreck")GUI.color=new Color(.55f,.55f,.55f);
            DrawObjectPortrait(art,renderer!=null?renderer.sprite:null);GUI.color=old;
            float x=art.xMax+5,w=p.xMax-x-4,y=art.y,r=TargetInfoRow(p);
            var small=new GUIStyle(GUI.skin.label){fontSize=10};
            GUI.Label(new Rect(x,y,w,r),o.kind=="wreck"?"Shipwreck":o.kind,small);y+=r;
            GUI.Label(new Rect(x,y,w,r),"Distance: "+Vector3.Distance(ship.position,o.position).ToString("0")+" SU",small);y+=r;
            GUI.Label(new Rect(x,y,w,r),"Mass: "+o.mass.ToString("0"),small);y+=r;
            GUI.Label(new Rect(x,y,w,r),o.velocity.magnitude.ToString("0")+" SU/s",small);
            if(TargetAction(p,0,1,"Approach",true))ApproachRecoverable();
            FillTargetActions(p,1);
        }
        private readonly System.Collections.Generic.HashSet<WorldTraffic.Npc> identifiedShips=new System.Collections.Generic.HashSet<WorldTraffic.Npc>();
        private void DrawCompactNpc(Rect p)
        {
            var n=selectedNpc;InitDroneNpc(n);bool identified=identifiedShips.Contains(n);
            string affiliation=n.Authority==WorldTraffic.Organization.None?
                (n.Affiliation==WorldTraffic.Npc.Allegiance.Pirate?GalaxyChunkPrototype.PirateOutfitName(n.Outfit):n.Affiliation.ToString()):
                n.Authority==WorldTraffic.Organization.Navy?"UniCom Navy":
                n.Authority.ToString().ToUpperInvariant()=="PACE"?"PACE":"ComSec";
            DrawTargetHeading(p,n.Definition.displayName+"-Class",ShipTypeLabel(n.Definition),affiliation,droneLock==n);
            float available=Mathf.Max(1,p.height-30-2*TargetActionHeight(p)-8);
            float portraitWidth=Mathf.Min((p.width-12)*.32f,available*.55f);
            Rect art=new Rect(p.x+4,p.y+25,portraitWidth,portraitWidth);
            DrawObjectPortrait(art,n.Sprite);
            if(identified)DrawScannedModules(n.Definition,art,available-portraitWidth);
            float x=art.xMax+5,w=p.xMax-x-4,y=art.y,r=Mathf.Min(22f,available/6f);
            var small=new GUIStyle(GUI.skin.label){fontSize=10};
            GUI.Label(new Rect(x,y,w*.55f,r),NpcStatus(n),small);
            GUI.Label(new Rect(x+w*.55f,y,w*.45f,r),ShipTypeLabel(n.Definition),new GUIStyle(small){alignment=TextAnchor.MiddleRight});y+=r;
            GUI.Label(new Rect(x,y,w,r),affiliation,new GUIStyle(small){fontStyle=FontStyle.Italic});y+=r;
            GUI.Label(new Rect(x,y,w/2,r),n.Velocity.magnitude.ToString("0")+" SU/s",small);
            GUI.Label(new Rect(x+w/2,y,w/2,r),Vector3.Distance(ship.position,NpcPosition(n)).ToString("0")+" SU",small);y+=r;
            DrawTargetBar(new Rect(x,y,w,r),"S",n.CombatShields,n.Definition.shields,new Color(.2f,.6f,1));y+=r;
            DrawTargetBar(new Rect(x,y,w,r),"H",n.CombatHull,n.Definition.hull,new Color(.25f,.8f,.4f));y+=r;
            GUI.Label(new Rect(x,y,w,r),identified?"Ordnance: "+n.CombatDrones:identificationTarget==n?"Scanning...":"Ordnance: ?",small);
            identifiedShips.RemoveWhere(v=>v.Retired);
            if(hailNpc==n&&DrawHailActions(p))return;
            int slot=0;
            if(Vector3.Distance(ship.position,NpcPosition(n))<=500)
                if(TargetAction(p,slot++,1,"Approach",true))StartNpcTracking(n,false);
            if(TargetAction(p,slot++,2,trackingNpc==n&&continuousFollow?"Stop":"Follow",true))
            {if(trackingNpc==n&&continuousFollow)StopShipTracking();else StartNpcTracking(n,true);}
            if(TargetAction(p,slot++,3,"Hail",CanHailNpc(n)))OpenHail(n,null);
            if(!identified&&TargetAction(p,slot++,4,"Scan",identificationTarget==null&&!relativisticDriveEngaged&&Vector3.Distance(ship.position,NpcPosition(n))<=IdentificationScanRange))StartIdentificationScan(n);
            FillTargetActions(p,slot);
        }
        private void DrawScannedModules(ShipDefinition definition,Rect art,float remaining)
        {
            if(definition.installedModules==null)return;
            float side=Mathf.Min(26f,Mathf.Min((art.width-3f)/2f,(remaining-6f)/2f));
            if(side<6f)return;
            int count=0;
            foreach(string id in definition.installedModules){
                ModuleDefinition module=null;
                foreach(var candidate in ModuleDefinition.Catalogue)if(candidate.id==id){module=candidate;break;}
                if(module==null)continue;
                float x=count==0?art.center.x-side*.5f:art.center.x+(count==1?-side-1.5f:1.5f);
                float y=art.yMax+3f+(count==0?0:side+2f);
                Rect icon=new Rect(x,y,side,side);
                DrawReadoutInset(icon);
                GUI.Label(icon,"◆",new GUIStyle(GUI.skin.label){fontSize=Mathf.RoundToInt(side*.65f),alignment=TextAnchor.MiddleCenter});
                if(icon.Contains(Event.current.mousePosition))QueueHudTooltip(icon,module.name);
                if(++count>=3)break;
            }
        }
        private string CompactBodyClassification(GalaxyChunkPrototype.Body body)
        {
            var kind=body.Kind;
            var culture=System.Globalization.CultureInfo.InvariantCulture;
            if(kind==GalaxyChunkPrototype.BodyKind.Star)
                return IsUnexploredStar(body)&&!scannedSystems.Contains(body.SystemIndex)?"Unknown star type":body.StarType==GalaxyChunkPrototype.StellarType.YellowG?"Yellow Dwarf Star":
                    culture.TextInfo.ToTitleCase(GalaxyChunkPrototype.StellarTypeName(body.StarType).ToLowerInvariant());
            if(kind==GalaxyChunkPrototype.BodyKind.RockyPlanet||kind==GalaxyChunkPrototype.BodyKind.GasGiant||kind==GalaxyChunkPrototype.BodyKind.Moon)
            {
                string label=culture.TextInfo.ToTitleCase(GalaxyChunkPrototype.PlanetClassName(body.PlanetClass).ToLowerInvariant()).Replace("Class-","Class ");
                if(kind==GalaxyChunkPrototype.BodyKind.Moon)label=label.Replace("Planet","Moon");
                return label;
            }
            if(kind==GalaxyChunkPrototype.BodyKind.Station)return GalaxyChunkPrototype.StationArchetypeNames[(int)body.StationType];
            if(kind==GalaxyChunkPrototype.BodyKind.Wormhole)return "Type: Stable";
            return "Jump Bridge";
        }
        private string CompactBodyAffiliation(GalaxyChunkPrototype.Body body)
        {
            if(body.Kind==GalaxyChunkPrototype.BodyKind.Star)
            {
                if(jumpNetwork!=null)foreach(var link in jumpNetwork.Connections)
                    if(link.From==body.SystemIndex||link.To==body.SystemIndex)return "Charted";
                return "Uncharted";
            }
            if(body.Kind==GalaxyChunkPrototype.BodyKind.Station)return StationOwnerName(body);
            if(body.Kind==GalaxyChunkPrototype.BodyKind.JumpBridge)return "UniCom";
            if(body.Kind==GalaxyChunkPrototype.BodyKind.Wormhole)return "";
            return body.ColonyLevel>0?"UniCom":"None";
        }
        private string CompactWormholeDestination(GalaxyChunkPrototype.Body body)
        {
            if(!chartedWormholes.Contains(body)||!wormholePairs.TryGetValue(body,out var exit))return "Unknown";
            int index=ClosestStarIndex(exit.Position);
            return index>=0&&index<galaxy.Stars.Count?"Near "+ChartedObjectName(galaxy.Stars[index]):"Interstellar Space";
        }
        private void DrawCompactBody(Rect p)
        {
            var body=selectedNavigationBody;
            bool station=body.Kind==GalaxyChunkPrototype.BodyKind.Station;
            bool bridge=jumpBridgePairs.ContainsKey(body),wormhole=wormholePairs.ContainsKey(body);
            bool star=body.Kind==GalaxyChunkPrototype.BodyKind.Star;
            bool planet=body.Kind==GalaxyChunkPrototype.BodyKind.RockyPlanet||body.Kind==GalaxyChunkPrototype.BodyKind.GasGiant;
            bool moon=body.Kind==GalaxyChunkPrototype.BodyKind.Moon;
            string type=wormhole?"Anomaly":bridge?"Jump Bridge":station?"Station":planet?"Planet":body.Kind.ToString();
            DrawTargetHeading(p,wormhole?"Wormhole":ChartedObjectName(body),type,CompactBodyAffiliation(body),false);
            Rect art=TargetPortraitRect(p);DrawObjectPortrait(art,star&&IsUnexploredStar(body)&&!scannedSystems.Contains(body.SystemIndex)?null:body.ArtworkSprite);
            float x=art.xMax+5,w=p.xMax-x-4,y=art.y,r=TargetInfoRow(p);
            var small=new GUIStyle(GUI.skin.label){fontSize=10};
            GUI.Label(new Rect(x,y,w,r),CompactBodyClassification(body),small);y+=r;
            if(star){
                GUI.Label(new Rect(x,y,w,r),"Sector: "+galaxy.GetSector(body.Position).ToString("000"),small);y+=r;
                GUI.Label(new Rect(x,y,w,r),"Ring: "+GalaxyChunkPrototype.RegionName(galaxy.GetRegion(body.Position)),small);y+=r;
                GUI.Label(new Rect(x,y,w,r),"Quadrant: "+galaxy.QuadrantName(body.Position),small);y+=r;
                GUI.Label(new Rect(x,y,w,r),"Planets: "+(!IsUnexploredStar(body)||scannedSystems.Contains(body.SystemIndex)?body.PlanetCount.ToString():"Unknown"),small);y+=r;
            }else{GUI.Label(new Rect(x,y,w,r),CompactBodyAffiliation(body),new GUIStyle(small){fontStyle=FontStyle.Italic});y+=r;}
            GUI.Label(new Rect(x,y,w,r),"Distance: "+Vector3.Distance(ship.position,body.Position).ToString("0")+" SU",small);y+=r;
            string detail=wormhole?"Destination: "+CompactWormholeDestination(body):
                star?(IsUnexploredStar(body)?"Colony status: Unknown":body.ColonyCount>0?"Colonized":"Uncolonized"):
                planet||moon?(body.ColonyLevel>0?"Level "+body.ColonyLevel+" Colony":"Uncolonized"):
                bridge?"Destination: "+ChartedObjectName(galaxy.Stars[jumpBridgePairs[body].SystemIndex]):"";
            if(!star)GUI.Label(new Rect(x,y,w,r),detail,small);
            if(hailStation==body&&DrawHailActions(p))return;
            int slot=0;
            if(TargetAction(p,slot++,1,SelectedAutopilotLabel(),true))EngageSelectedAutopilot();
            if(station)
                if(TargetAction(p,slot++,3,"Hail",CanHailStation(body)))OpenHail(null,body);
            if(station||bridge||wormhole)
                if(TargetAction(p,slot++,5,wormhole?"Traverse":bridge?"Jump":"Dock",true))RequestObjectInteraction(body);
            FillTargetActions(p,slot);
        }
        private void DrawTargetBar(Rect p,string label,float current,float max,Color color)
        {
            DrawReadoutInset(p);DrawRadarLine(new Rect(p.x+2,p.y+2,(p.width-4)*Mathf.Clamp01(current/Mathf.Max(1,max)),p.height-4),color);
            GUI.Label(p,label+" "+current.ToString("0")+" / "+max.ToString("0"),new GUIStyle(GUI.skin.label){fontSize=10,alignment=TextAnchor.MiddleCenter});
        }
        private void DrawStarmapWindow()
        {
            Rect panel = StarmapPanelRect();
            if (!starmapExpanded) panel = DragPanel(panel, 1, ref starmapPosition, 70f);
            DrawNavigationBackground(panel);
            GUI.Box(panel, GUIContent.none);
            
            DrawStarmap(panel);
            if (GUI.Button(new Rect(panel.xMax - 30f, panel.y + 2f, 26f, 19f),
                starmapExpanded ? "↙" : "↗"))
            {
                starmapExpanded = !starmapExpanded;
                starmapPanned=false;starmapPointerDown=false;starmapDragging=false;
                if (starmapExpanded) { sensorExpanded = false; sensorPanned=false; sensorPointerDown=false; }
            }
            if (starmapExpanded) DrawExpandedSelection(panel, false);
        }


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
        private Rect ExpandedRadarViewport(Rect panel)
        {
            float right = panel.x + panel.width * 0.75f - 22f;
            float legendWidth = Mathf.Clamp(panel.width * 0.18f, 145f, 220f);
            float left = panel.x + 18f + legendWidth + 12f;
            float side = Mathf.Max(40f, Mathf.Min(right - left, panel.height - 101f));
            return new Rect(right - side, panel.y + 39f + (panel.height - 101f - side) * 0.5f, side, side);
        }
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
            if(ModuleActive("probe")&&Vector3.Distance(ship.position,probePosition)<=BaseSensorRange){Vector3 pd=SensorDelta(probePosition-center);Vector2 pp=new Vector2(localCx+pd.x*scale,localCy-pd.z*scale);if(ProbeSelected)DrawRadarCircle(pp.x,pp.y,ProbeSensorRange*scale,new Color(.25f,.85f,1f,.65f));DrawProbeMarker(pp);}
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

        private Rect ExpandedMapViewport(Rect panel, float footerHeight)
        {
            // Reserve the rightmost quarter of the panel for future object details.
            float leftWidth = panel.width * 0.75f;
            float availableWidth = Mathf.Max(60f, leftWidth - 54f);
            float availableHeight = Mathf.Max(60f, panel.height - footerHeight - 46f);
            float side = Mathf.Min(availableWidth, availableHeight);
            return new Rect(panel.x + 20f + (availableWidth - side) * 0.5f,
                panel.y + 39f + (availableHeight - side) * 0.5f, side, side);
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

        private string WantedCountdown(){
            int seconds=worldTraffic==null?0:worldTraffic.PlayerAlertSeconds;
            return (seconds/60).ToString("00")+":"+(seconds%60).ToString("00");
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
            DrawWantedMapFill(map,bounds);
            if (showJumpConnections && jumpNetwork != null)
            {
                Color linkColor = new Color(0.48f, 0.52f, 0.55f, 0.52f);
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
            }
            foreach (var star in galaxy.Stars)
            {
                if(!KnownStar(star.SystemIndex)||!StarmapSystemVisible(star))continue;
                float x = (star.Position.x - bounds.xMin) / bounds.width * map.width;
                float y = (bounds.yMax - star.Position.z) / bounds.height * map.height;
                if (x < 0f || x > map.width || y < 0f || y > map.height) continue;
                DrawChartedStar(star.SystemIndex,x,y);
                if(showWantedMap&&worldTraffic!=null&&worldTraffic.PlayerAlertLevel>0&&worldTraffic.PlayerAlertLevel<=3&&worldTraffic.PlayerAlertSystem==star.SystemIndex)DrawRadarCircle(x,y,10f,new Color(1f,.18f,.15f,.95f));
                if (star == selectedNavigationBody)
                {
                    DrawSelectionCorners(x, y, 7f);
                }
            }
            DrawModuleMapOverlay(map,bounds);
            DrawChartedWormholes(map, bounds);
            DrawFleetDebugOverlay(map, bounds);
            if (showSectorGrid) DrawSectorGrid(map, bounds);
            if (showQuadrants || !starmapExpanded) DrawQuadrants(map,bounds);
            if (autopilotActive && HasNavigationTarget)
            {
                Vector3 previous = ship.position;
                foreach (var waypoint in navigationRoute)
                {
                    float ax = (previous.x - bounds.xMin) / bounds.width * map.width;
                    float ay = (bounds.yMax - previous.z) / bounds.height * map.height;
                    float bx = (waypoint.x - bounds.xMin) / bounds.width * map.width;
                    float by = (bounds.yMax - waypoint.z) / bounds.height * map.height;
                    DrawDashedRoute(new Vector2(ax, ay), new Vector2(bx, by));
                    previous = waypoint;
                }
            }
            float playerX = (ship.position.x - bounds.xMin) / bounds.width * map.width;
            float playerY = (bounds.yMax - ship.position.z) / bounds.height * map.height;
            DrawRadarLine(new Rect(playerX - 2f, playerY - 2f, 4f, 4f), new Color(0.25f, 1f, 0.92f));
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
            float controlWidth = starmapExpanded ?
                panel.width * 0.75f - 30f : panel.width - 24f;
            if (starmapExpanded && selectedNavigationBody != null &&
                selectedNavigationBody.Kind == GalaxyChunkPrototype.BodyKind.Star)
            {
                if (GUI.Button(new Rect(panel.x + 12f, panel.yMax - 56f,
                    controlWidth, 25f), "ENGAGE AUTOPILOT"))
                    PlanGalacticRoute(selectedNavigationBody);
            }
            else if (starmapExpanded)
                GUI.Label(new Rect(panel.x + 12f, panel.yMax - 56f,
                    controlWidth, 25f), "Select a star system");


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
        }
        private void DrawSectorGrid(Rect map,Rect bounds)=>DrawJurisdictionEdges(map,bounds,false);

        private void DrawStarmapConnection(Vector2 a, Vector2 b, Color color)
        {
            // Clip the line segment to the map rectangle before drawing.
            // Rotating a GUI texture inside a clipped GUI group can truncate
            // diagonals unexpectedly, so draw unrotated pixel segments instead.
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
            Vector2 from = a + d * start;
            Vector2 to = a + d * end;
            float length = Vector2.Distance(from, to);
            int steps = Mathf.Max(1, Mathf.CeilToInt(length));
            for (int i = 0; i <= steps; i++)
            {
                Vector2 point = Vector2.Lerp(from, to, i / (float)steps);
                DrawRadarLine(new Rect(point.x, point.y, 1.5f, 1.5f), color);
            }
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

        private void DrawDashedRoute(Vector2 a, Vector2 b)
        {
            Vector2 delta = b - a;
            float length = delta.magnitude;
            if (length < 0.01f) return;
            Vector2 direction = delta / length;
            // Clip in the current GUI group; avoid iterating millions of offscreen pixels.
            int steps = Mathf.Min(250, Mathf.CeilToInt(length / 7f));
            for (int i = 0; i < steps; i++)
            {
                float distance = i * 7f;
                Vector2 point = a + direction * distance;
                DrawRadarLine(new Rect(point.x - 1f, point.y - 1f, 3f, 3f),
                    new Color(0.30f, 0.90f, 0.40f, 0.38f));
            }
        }

        private void TeleportTo(Vector3 destination)
        {
            if (ship == null || galaxy == null || jumpTransitActive) return;
            // Teleport is an instantaneous development action, not a drive event.
            autopilotActive = false;
            galacticAutopilot = false;
            autoSpeedDeparturePending = false;
            autopilotFinalApproach = false;
            autopilotFtlRealignment = false;
            navigationRoute.Clear();
            routeWaypointIndex = 0;
            autopilotDestination = null;
            autopilotPointValid = false;
            autopilotBodyArrivalValid = false;
            relativisticDriveEngaged = false;
            relativisticDriveCharging = false;
            relativisticDecelerating = false;
            relativisticSpeed = 0f;
            relativisticCountdown = 0f;
            velocity = Vector3.zero;
            angularVelocity = 0f;
            forwardInput = lateralInput = rotationInput = 0f;
            brakeInput = false;
            destination.y = ship.position.y;
            ship.position = destination;
            PositionCamera(true);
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
            if(ModuleActive("probe")&&Vector3.Distance(ship.position,probePosition)<=BaseSensorRange){Vector3 pd=SensorDelta(probePosition-center);if(Vector2.Distance(local,new Vector2(radar.width*.5f+pd.x*scale,radar.height*.5f-pd.z*scale))<=7f){SelectProbe(true);e.Use();return;}}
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
                selectedProbe=false;selectionFromSensors=true;e.Use();return;
            }
            selectedRecoverable=previousRecoverable;
            var npc = NpcAtMap(local, ship.position, scale, radar.width * 0.5f+(ship.position.x-center.x)*scale, radar.height * 0.5f-(ship.position.z-center.z)*scale, BaseSensorRange, radarFiltersOnly: true);
            if (npc != null && (nearest==null||nearest.Kind!=GalaxyChunkPrototype.BodyKind.Station))
            {
                selectedRecoverable=null;selectedProbe=false;
                SelectNpc(npc);
                selectionFromSensors = true;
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

        private void HandleStarmapSelection(Rect map, Rect bounds)
        {
            Event e = Event.current;
            if (e.type != (starmapExpanded ? EventType.MouseUp : EventType.MouseDown) || e.button != 0 ||
                !map.Contains(e.mousePosition) || (!starmapExpanded&&e.mousePosition.x>map.xMax-22) || OverGlobalDevtools(e.mousePosition)) return;
            if(HandleModuleMapClick(map,bounds))return;
            if(ModuleActive("probe")){Vector2 pp=new Vector2(map.x+(probePosition.x-bounds.xMin)/bounds.width*map.width,map.y+(bounds.yMax-probePosition.z)/bounds.height*map.height);if(Vector2.Distance(e.mousePosition,pp)<=7f){SelectProbe(false);e.Use();return;}}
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
            if (nearest!=null){selectedNpc=null;selectedRecoverable=null;selectedProbe=false;selectionFromSensors=false;selectedNavigationBody=nearest;}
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

        private float SelectedInfoHeight(GalaxyChunkPrototype.Body body, bool showDistance)
        {
            if (body == null) return 70f;
            if(IsUnexploredStar(body))return 236f+(showDistance?23f:0f);
            bool star = body.Kind == GalaxyChunkPrototype.BodyKind.Star;
            bool bridge = body.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge;
            bool planet = body.Kind == GalaxyChunkPrototype.BodyKind.RockyPlanet ||
                body.Kind == GalaxyChunkPrototype.BodyKind.GasGiant ||
                body.Kind == GalaxyChunkPrototype.BodyKind.Moon;
            return (star ? (body.SystemIndex == 0 ? 236f : 258f) : bridge ? 112f : planet ? 90f : body.Kind==GalaxyChunkPrototype.BodyKind.Station ? 92f : 70f) +
                (showDistance && !bridge ? 23f : 0f);
        }

        private void EngageSelectedAutopilot()
        {
            if (selectedNavigationBody == null) return;
            pendingInteractionBody = null;
            pendingStationDock = false;
            if (wormholePairs.ContainsKey(selectedNavigationBody))
                SelectNavigationBody(selectedNavigationBody, true);
            else if (selectedNavigationBody.Kind == GalaxyChunkPrototype.BodyKind.Star)
                PlanGalacticRoute(selectedNavigationBody);
            else
                PlanGalacticRoute(selectedNavigationBody);
        }

        private void DrawStarSystemSummary(Rect info,GalaxyChunkPrototype.Body star,float y,bool known)
        {
            var style=new GUIStyle(GUI.skin.label){fontSize=10,wordWrap=false};
            string[] labels={"PLANETS","COLONIES","STATIONS","UNICOM AUTHORITY"};
            int[] values={star.PlanetCount,star.ColonyCount,star.StationCount,star.UniComAuthority};
            for(int i=0;i<labels.Length;i++)
                GUI.Label(new Rect(info.x+10f,y+i*22f,info.width-20f,20f),
                    labels[i]+": "+((known||i==0&&scannedSystems.Contains(star.SystemIndex))?values[i].ToString()+(i==3?" / 10":""):"Unknown"),style);
        }

        private void DrawSelectedObjectInfo(Rect info, bool showDistance)
        {
            var body = selectedNavigationBody;
            if (body == null) return;
            GUI.Box(info, ChartedObjectName(body));
            if(IsUnexploredStar(body))
            {
                var unknownStyle=new GUIStyle(GUI.skin.label){fontSize=10};
                float uy=info.y+30f;
                string[] rows={"CLASSIFICATION: "+(scannedSystems.Contains(body.SystemIndex)?GalaxyChunkPrototype.StellarTypeName(body.StarType):"Unknown"),"SECTOR: "+galaxy.GetSector(body.Position).ToString("000"),"RING: "+GalaxyChunkPrototype.RegionName(galaxy.GetRegion(body.Position)),"QUADRANT: "+galaxy.QuadrantName(body.Position)};
                foreach(string row in rows){GUI.Label(new Rect(info.x+10,uy,info.width-20,20),row,unknownStyle);uy+=22;}
                DrawStarSystemSummary(info,body,uy,false);
                if(showDistance)GUI.Label(new Rect(info.x+10,uy+88,info.width-20,20),"DISTANCE: "+Vector3.Distance(ship.position,body.Position).ToString("0")+" SU",unknownStyle);
                return;
            }
            bool star = body.Kind == GalaxyChunkPrototype.BodyKind.Star;
            bool bridge = body.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge;
            bool planet = body.Kind == GalaxyChunkPrototype.BodyKind.RockyPlanet ||
                body.Kind == GalaxyChunkPrototype.BodyKind.GasGiant ||
                body.Kind == GalaxyChunkPrototype.BodyKind.Moon;
            bool unity = body.Kind == GalaxyChunkPrototype.BodyKind.Station &&
                body.Name == "Unity Stardock" && body.SystemIndex == 0;
            string classification = wormholePairs.ContainsKey(body) ? "WORMHOLE" : bridge ? "JUMP BRIDGE" : star ?
                GalaxyChunkPrototype.StellarTypeName(body.StarType) : planet ?
                GalaxyChunkPrototype.PlanetClassName(body.PlanetClass) : "SPACE STATION";
            if (body.Kind == GalaxyChunkPrototype.BodyKind.Station)
                classification = GalaxyChunkPrototype.StationArchetypeNames[
                    (int)body.StationType].ToUpperInvariant();
            var style = new GUIStyle(GUI.skin.label);
            style.fontSize = 10;
            style.wordWrap = false;
            float y = info.y + 30f;
            if (true)
            {
                GUI.Label(new Rect(info.x + 10f, y, info.width - 20f, 20f),
                    "CLASSIFICATION: " + classification, style);
                y += 22f;
            }
            if(body.Kind==GalaxyChunkPrototype.BodyKind.Station)
            {
                GUI.Label(new Rect(info.x+10f,y,info.width-20f,20f),"OWNERSHIP: "+StationOwnerName(body),style);
                y+=22f;
            }
            if (planet)
            {
                GUI.Label(new Rect(info.x + 10f, y, info.width - 20f, 20f),
                    "COLONY STATUS: " + (body.ColonyLevel == 0 ? "Uncolonized" :
                    "Level " + body.ColonyLevel + " Colony"), style);
                y += 22f;
            }
            if (bridge && jumpBridgePairs.ContainsKey(body))
            {
                var destination = jumpBridgePairs[body];
                GUI.Label(new Rect(info.x + 10f, y, info.width - 20f, 20f),
                    "DESTINATION: " + ChartedObjectName(galaxy.Stars[destination.SystemIndex]), style);
                y += 22f;
            }
            if (star)
            {
                GUI.Label(new Rect(info.x + 10f, y, info.width - 20f, 20f),
                    "SECTOR: " + galaxy.GetSector(body.Position).ToString("000"), style);
                y += 22f;
                if(body.SystemIndex != 0)
                {
                    GUI.Label(new Rect(info.x + 10f, y, info.width - 20f, 20f),
                        "RING: " + GalaxyChunkPrototype.RegionName(
                            galaxy.GetRegion(body.Position)), style);
                    y += 22f;
                }
                GUI.Label(new Rect(info.x+10f,y,info.width-20f,20f),"QUADRANT: "+galaxy.QuadrantName(body.Position),style);
                y+=22f;
                GUI.Label(new Rect(info.x + 10f, y, info.width - 20f, 20f),
                    "JUMPS: " + JumpDistanceToSystem(body.SystemIndex), style);
                y += 22f;
                DrawStarSystemSummary(info,body,y,true);
                y+=88f;
            }
            if (showDistance || bridge)
                GUI.Label(new Rect(info.x + 10f, y, info.width - 20f, 20f),
                    "DISTANCE: " + Mathf.RoundToInt(
                        Vector3.Distance(ship.position, body.Position)) + " SU", style);
        }

        private string SelectedAutopilotLabel()
        {
            var body = selectedNavigationBody;
            if (body == null || ship == null) return "Autopilot";
            // Match the navigation controller's final-approach threshold,
            // using the actual arrival point rather than the object's center.
            return body.SystemIndex == ClosestStarIndex(ship.position) &&
                Vector3.Distance(ship.position, ArrivalPoint(body)) <= 500f ?
                "Approach" : "Autopilot";
        }

        private void DrawSelectionActions(Rect rect)
        {
            if (selectedNavigationBody == null) return;
            bool interact = selectedNavigationBody.Kind == GalaxyChunkPrototype.BodyKind.Station ||
                (jumpBridgePairs.ContainsKey(selectedNavigationBody) || wormholePairs.ContainsKey(selectedNavigationBody));
            float width = interact ? (rect.width - 7f) * 0.5f : rect.width;
            if (HudButton(new Rect(rect.x, rect.y, width, rect.height),
                SelectedAutopilotLabel()))
                EngageSelectedAutopilot();
            if (interact)
            {
                string label = wormholePairs.ContainsKey(selectedNavigationBody) ? "Traverse" :
                    selectedNavigationBody.Kind == GalaxyChunkPrototype.BodyKind.Station ? "Dock" : "Jump";
                if (HudButton(new Rect(rect.x + width + 7f, rect.y,
                    width, rect.height), label))
                    RequestObjectInteraction(selectedNavigationBody);
            }
        }

        private Vector2 sensorInfoScroll,starInfoScroll;
        private int CurrentMapSystem()
        {
            int i=ClosestStarIndex(ship.position);
            return (ship.position-galaxy.Stars[i].Position).sqrMagnitude<=Mathf.Pow(galaxy.SystemRadius(i),2)?i:-1;
        }
        private void SelectInfoStation(GalaxyChunkPrototype.Body station)
        {
            selectedNpc=null;selectedNavigationBody=station;selectionFromSensors=true;
            knownSystems.Add(station.SystemIndex);
        }
        private void DrawExpandedSelection(Rect panel, bool sensors)
        {
            float x=panel.x+panel.width*.75f+8,width=panel.xMax-x-14;
            Rect column=new Rect(x,panel.y+44,width,panel.height-62);
            GUI.Box(column,GUIContent.none);
            int system=CurrentMapSystem();
            var star=system>=0?galaxy.Stars[system]:null;
            int stations=0,moons=0;
            if(star!=null&&sensors)foreach(var body in galaxy.Bodies)
            {
                if(body.SystemIndex!=system)continue;
                if(body.Kind==GalaxyChunkPrototype.BodyKind.Station)stations++;
                if(body.Kind==GalaxyChunkPrototype.BodyKind.Moon)moons++;
            }
            float contentWidth=Mathf.Max(1,width-22);
            float npcPanelHeight=Mathf.Max(300f,Mathf.Min(420f,contentWidth*.95f+120f));
            float contentHeight=(sensors&&star!=null?242+stations*24:122)+Mathf.Max(340f,npcPanelHeight+72f);
            Vector2 scroll=GUI.BeginScrollView(column,sensors?sensorInfoScroll:starInfoScroll,new Rect(0,0,contentWidth,Mathf.Max(column.height,contentHeight)));
            if(sensors)sensorInfoScroll=scroll;else starInfoScroll=scroll;
            var heading=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold};
            float y=4,w=contentWidth-12;
            GUI.Label(new Rect(6,y,w,22),sensors?"SYSTEM INFO":"CURRENT LOCATION",heading);y+=24;
            GUI.Label(new Rect(6,y,w,20),"System: "+(star==null?"N/A":star.Name));y+=22;
            GUI.Label(new Rect(6,y,w,20),"Ring: "+GalaxyChunkPrototype.RegionName(galaxy.GetRegion(ship.position)));y+=22;
            GUI.Label(new Rect(6,y,w,20),"Sector: "+galaxy.GetSector(ship.position).ToString("000"));y+=22;
            GUI.Label(new Rect(6,y,w,20),"Quadrant: "+galaxy.QuadrantName(ship.position));y+=22;
            if(sensors&&star!=null)
            {
                string[] lines={"Star type: "+GalaxyChunkPrototype.StellarTypeName(star.StarType),"Planets: "+star.PlanetCount,"Moons: "+moons,"Colonies: "+star.ColonyCount,"UniCom authority: "+star.UniComAuthority+" / 10","Stations: "+stations};
                foreach(string line in lines){GUI.Label(new Rect(6,y,w,20),line);y+=22;}
                foreach(var body in galaxy.Bodies)
                    if(body.SystemIndex==system&&body.Kind==GalaxyChunkPrototype.BodyKind.Station)
                    {
                        var link=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleLeft,fontStyle=FontStyle.Bold,normal={textColor=selectedNavigationBody==body?Color.white:new Color(.35f,.8f,1f)}};
                        if(GUI.Button(new Rect(20,y,w-14,22),new GUIContent(body.Name,"Select station"),link))SelectInfoStation(body);
                        y+=24;
                    }
            }
            y+=8;GUI.Label(new Rect(6,y,w,22),"SELECTED OBJECT",heading);y+=24;
            if(!sensors&&showWantedMap&&worldTraffic!=null&&worldTraffic.PlayerAlertLevel>0&&selectedNavigationBody!=null&&worldTraffic.PlayerAlertApplies(galaxy.Stars[selectedNavigationBody.SystemIndex].Position)){
                var warning=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,normal={textColor=new Color(1f,.35f,.25f)}};
                GUI.Label(new Rect(6,y,w,22),"Wanted Level "+worldTraffic.PlayerAlertLevel+"  "+WantedCountdown(),warning);y+=24;
            }
            if(ProbeSelected)DrawProbeInfo(new Rect(6,y,w,220),!sensors);
            else if(selectedNpc!=null){Rect targetPanel=new Rect(6,y,w,npcPanelHeight);GUI.Box(targetPanel,GUIContent.none);DrawCompactNpc(targetPanel);}
            else if(selectedNavigationBody!=null)
            {
                float height=SelectedInfoHeight(selectedNavigationBody,sensors);
                DrawSelectedObjectInfo(new Rect(6,y,w,height),sensors);
                DrawSelectionActions(new Rect(6,y+height+8,w,30));
            }
            else GUI.Label(new Rect(6,y,w,24),"No object selected");
            GUI.EndScrollView();
        }

        private Vector2? cargoInventoryPosition;
        private bool cargoInventoryMinimized;
        private bool CargoInventoryVisible => galaxyStarted && transactionOrder==null && shipPurchase==null;
        private Rect CargoInventoryRect()
        {
            if(UnifiedFlight)return HudSection(5);
            int rows=0;
            for(int i=0;i<CommodityMarket.Names.Length;i++)
                if(PlayerCargoQuantity((WorldTraffic.Commodity)i)>0)rows++;
            float height=106f+Mathf.Max(1,rows)*20f;
            return FloatingRect(cargoInventoryPosition,new Rect(14f,14f,240f,height));
        }
        private void DrawCargoInventory()
        {
            if(!CargoInventoryVisible)return;
            Rect panel=DragPanel(CargoInventoryRect(), 4, ref cargoInventoryPosition, 70f);
            DrawNavigationBackground(panel);
            GUI.Box(panel,GUIContent.none);
            
            float x=panel.x+5f,y=panel.y+2f,w=panel.width-10f;
            GUI.Label(new Rect(x,y,w,20f),"Credits (Ship): "+PlayerCredits.ToString("N0")+" ₵");
            var right=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleRight};
            if(true)
            {
                int count=0;for(int j=0;j<CommodityMarket.Names.Length;j++)if(PlayerCargoQuantity((WorldTraffic.Commodity)j)>0)count++;
                bool scroll=UnifiedFlight&&count*20+64>panel.height;
                DrawReadoutInset(new Rect(x,y+43,w,Mathf.Max(1,panel.height-68)));
                if(scroll){hudCargoScroll=GUI.BeginScrollView(new Rect(x,y+20,w,Mathf.Max(1,panel.height-65)),hudCargoScroll,new Rect(0,0,Mathf.Max(1,w-18),180));x=0;y=-24;w-=18;}
                float top=y+24f;
                
                GUI.Label(new Rect(x,top+2,w-55f,20f),"Item");
                GUI.Label(new Rect(x+w-55f,top+2,55f,20f),"Volume",right);
                float row=top+24f;
                bool any=false;
                var itemStyle=new GUIStyle(GUI.skin.label){fontSize=11};
                for(int i=0;i<CommodityMarket.Names.Length;i++)
                {
                    int units=PlayerCargoQuantity((WorldTraffic.Commodity)i);
                    if(units<=0)continue;
                    any=true;
                    DrawCommodityIcon(new Rect(x,row+2,16,16),i);
                    int system=worldTraffic==null?-1:worldTraffic.SystemAt(ship.position);
                    int flagged=system<0?0:playerCargo.StolenIn((WorldTraffic.Commodity)i,system,marketTime);
                    var cargoStyle=new GUIStyle(itemStyle);
                    if(flagged>0)cargoStyle.normal.textColor=new Color(1f,.65f,.25f);
                    var nameRect=new Rect(x+20,row,w-75f,20f);
                    GUI.Label(nameRect,CommodityMarket.Names[i],cargoStyle);
                    GUI.Label(new Rect(x+w-55f,row,55f,20f),units.ToString(),right);
                    if(flagged>0)QueueHudTooltip(nameRect,flagged+" units locally stolen. Restricted for five minutes from acquisition.");
                    row+=20f;
                }
                if(!any)GUI.Label(new Rect(x,row,w,20f),"Empty");
                if(scroll){GUI.EndScrollView();x=panel.x+10;w=panel.width-20;}
            }
            GUI.Label(new Rect(x,panel.yMax-24,w,20),"Volume: "+PlayerCargoUsed+" / "+PlayerCargoCapacity,right);
            if(Event.current.isMouse && panel.Contains(Event.current.mousePosition))Event.current.Use();
        }

        private void OnGUI()
        {
            if(Event.current.type==EventType.Repaint)
            {
                stationHoverCandidateSystem=stationHoverCandidateType=-1;
                stationHoverCandidateNames=null;
            }
            if(Event.current.type==EventType.MouseDown||Event.current.type==EventType.ScrollWheel||
                freecamActive||!galaxyStarted||playerWrecked||injectFundsOpen||(recoveryOffer&&IsDocked))
                ResetStarmapStationHover();
            if(freecamActive)return;
            if (!galaxyStarted)
            {
                DrawGalaxySetup();
                return;
            }
            GUI.color = Color.white;
            if(playerWrecked){DrawDestructionChoice();return;}
            if(recoveryOffer&&IsDocked){var p=new Rect(Screen.width*.5f-210,Screen.height*.5f-70,420,140);GUI.Box(p,"RECOVERY SHIP");GUI.Label(new Rect(p.x+12,p.y+32,396,30),"Accept a free Cherub-class Shuttle?");if(GUI.Button(new Rect(p.x+12,p.y+78,190,40),"Yes"))RecoverShip(false);else if(GUI.Button(new Rect(p.x+218,p.y+78,190,40),"No"))recoveryOffer=false;return;}
            if(injectFundsOpen)
            {
                DrawInjectFunds();
                return;
            }
            if(worldTraffic!=null&&worldTraffic.PlayerWantedLevel>0){
                var wantedStyle=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,fontSize=15};wantedStyle.normal.textColor=new Color(1f,.35f,.25f);
                float top=UnifiedHudRect().y;
                var pursuitStyle=new GUIStyle(wantedStyle){fontStyle=FontStyle.Italic,fontSize=11};
                GUI.Label(new Rect(Screen.width*.5f-150,top-43,300,18),worldTraffic.PlayerPursuitStatus,pursuitStyle);
                string wanted="WANTED LEVEL "+worldTraffic.PlayerWantedLevel;
                float labelWidth=wantedStyle.CalcSize(new GUIContent(wanted)).x;
                GUI.Label(new Rect(Screen.width*.5f-labelWidth*.5f,top-26,labelWidth,24),wanted,wantedStyle);
                var timerStyle=new GUIStyle(pursuitStyle){fontStyle=FontStyle.Normal,alignment=TextAnchor.MiddleLeft};
                GUI.Label(new Rect(Screen.width*.5f+labelWidth*.5f+8,top-26,80,24),WantedCountdown(),timerStyle);
            }
            else if(worldTraffic!=null&&ship!=null)
            {
                int seconds=worldTraffic.PlayerCrimeSuppressionSeconds(ship.position);
                if(seconds>0)
                {
                    float top=UnifiedHudRect().y;
                    var crimeStyle=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,fontSize=15};
                    crimeStyle.normal.textColor=new Color(1f,.72f,.25f);
                    const string crime="CRIME IN PROGRESS";
                    float labelWidth=crimeStyle.CalcSize(new GUIContent(crime)).x;
                    GUI.Label(new Rect(Screen.width*.5f-labelWidth*.5f,top-26,labelWidth,24),crime,crimeStyle);
                    var timerStyle=new GUIStyle(crimeStyle){fontStyle=FontStyle.Normal,fontSize=11,alignment=TextAnchor.MiddleLeft};
                    string countdown=(seconds/60).ToString("00")+":"+(seconds%60).ToString("00");
                    GUI.Label(new Rect(Screen.width*.5f+labelWidth*.5f+8,top-26,80,24),countdown,timerStyle);
                }
            }
            BeginWindowInput();
            DrawRouted(0, DrawFlightHud);
            if(UnifiedFlight)DrawRouted(11,DrawUnifiedHud);
            foreach(int id in windowOrder.ToArray())
                if(WindowVisible(id))DrawRouted(id,()=>DrawManagedWindow(id));
            DrawStarmapStationHover();
            // IMGUI paints later controls over earlier controls within this OnGUI.
            // Input routing already gives Devtools priority over other windows.
            DrawRouted(5,DrawGlobalDevtools);

            EndWindowInput();
        }

        private Texture2D[] playerPortraits;
        private int playerPortraitIndex;
        private void EnsurePlayerPortraits()
        {
            if(playerPortraits!=null)return;
            playerPortraits=Resources.LoadAll<Texture2D>("PlayerPortraits");
            // The supplied assets are named 1.png through 20.png. Sort numerically, not lexically.
            System.Array.Sort(playerPortraits,(a,b)=>{
                bool aNumber=int.TryParse(a.name,out int aId);
                bool bNumber=int.TryParse(b.name,out int bId);
                if(aNumber&&bNumber){
                    int compare=aId.CompareTo(bId);
                    if(compare!=0)return compare;
                }
                else if(aNumber!=bNumber)return aNumber?-1:1;
                return string.CompareOrdinal(a.name,b.name);
            });
            playerPortraitIndex=Mathf.Clamp(playerPortraitIndex,0,Mathf.Max(0,playerPortraits.Length-1));
        }
        private Texture2D SelectedPlayerPortrait
        {
            get {
                EnsurePlayerPortraits();
                return playerPortraits.Length>0?playerPortraits[playerPortraitIndex]:null;
            }
        }
        private void CyclePlayerPortrait(int direction)
        {
            EnsurePlayerPortraits();
            int count=playerPortraits.Length;
            if(count>0)playerPortraitIndex=(playerPortraitIndex+direction+count)%count;
        }
        private void DrawPlayerPortrait(Rect rect)
        {
            DrawReadoutInset(rect);
            var texture=SelectedPlayerPortrait;
            if(texture!=null)GUI.DrawTexture(rect,texture,ScaleMode.ScaleToFit,true);
            else GUI.Label(rect,"PILOT",new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=11});
        }
        // Fixed top HUD; the central location block uses two row heights.
        private float PlayerStatusBarHeight=>Mathf.Clamp(Screen.height*.026f,19f,24f);
        private Rect PlayerStatusCardRect()=>new Rect(0,0,Screen.width,PlayerStatusBarHeight);
        private Rect PlayerStatusPortraitRect()
        {
            float side=PlayerStatusBarHeight*4f;
            return new Rect(0,0,side,side);
        }
        private Rect PlayerLocationRect()
        {
            float width=Mathf.Min(480f,Screen.width*.31f);
            return new Rect((Screen.width-width)*.5f,0,width,PlayerStatusBarHeight*2f);
        }
        private bool PlayerStatusCardVisible=>galaxyStarted&&ship!=null&&!playerWrecked&&!freecamActive&&!injectFundsOpen;
        private float PlayerStatusTopInset=>PlayerStatusCardVisible?PlayerStatusBarHeight:0f;
        private float PlayerStatusFullInset=>PlayerStatusCardVisible?PlayerStatusBarHeight*2f:0f;
        private bool PlayerStatusContains(Vector2 point)=>PlayerStatusCardVisible&&
            (PlayerStatusCardRect().Contains(point)||PlayerLocationRect().Contains(point)||PlayerStatusPortraitRect().Contains(point));
        private string PlayerAgeLabel()
        {
            long minutes=(long)System.Math.Max(0,marketTime/60d);
            return string.Format("{0:00}:{1:00}:{2:00}",minutes/1440,(minutes/60)%24,minutes%60);
        }
        private void DrawStatusCell(Rect rect,string label,string value,GUIStyle caption,GUIStyle valueStyle)
        {
            if(rect.width<=2f)return;
            DrawReadoutInset(rect);
            // Keep the caption and value on one baseline, centered as a pair.
            var labelStyle=new GUIStyle(caption){alignment=TextAnchor.MiddleLeft,padding=new RectOffset(0,0,0,0)};
            var dataStyle=new GUIStyle(valueStyle){alignment=TextAnchor.MiddleLeft,padding=new RectOffset(0,0,0,0)};
            float available=Mathf.Max(0,rect.width-6),gap=4f;
            var labelContent=new GUIContent(label);var dataContent=new GUIContent(value);
            float labelWidth=labelStyle.CalcSize(labelContent).x,dataWidth=dataStyle.CalcSize(dataContent).x;
            while(labelWidth+gap+dataWidth>available&&(labelStyle.fontSize>9||dataStyle.fontSize>9)){
                labelStyle.fontSize=Mathf.Max(9,labelStyle.fontSize-1);
                dataStyle.fontSize=Mathf.Max(9,dataStyle.fontSize-1);
                labelWidth=labelStyle.CalcSize(labelContent).x;dataWidth=dataStyle.CalcSize(dataContent).x;
            }
            float start=rect.x+Mathf.Max(3f,(rect.width-labelWidth-gap-dataWidth)*.5f);
            labelWidth=Mathf.Min(labelWidth,Mathf.Max(0,available-gap));
            GUI.Label(new Rect(start,rect.y,labelWidth,rect.height),labelContent,labelStyle);
            float dataX=start+labelWidth+gap;
            GUI.Label(new Rect(dataX,rect.y,Mathf.Max(0,rect.xMax-3f-dataX),rect.height),dataContent,dataStyle);
        }
        private void DrawPlayerStatusCard()
        {
            if(!PlayerStatusCardVisible)return;
            int previousDepth=GUI.depth;GUI.depth=-50;
            Rect p=PlayerStatusCardRect(),location=PlayerLocationRect();
            DrawOpaqueDockingBackground(p);GUI.Box(p,GUIContent.none);
            Rect portrait=PlayerStatusPortraitRect();
            DrawOpaqueDockingBackground(portrait);DrawPlayerPortrait(portrait);
            int smallFont=Screen.width<1100?10:11,largeFont=Screen.width<1100?10:12;
            var caption=new GUIStyle(GUI.skin.label){fontSize=smallFont,alignment=TextAnchor.MiddleCenter,clipping=TextClipping.Clip};
            caption.normal.textColor=new Color(.62f,.76f,.84f);
            var valueStyle=new GUIStyle(GUI.skin.label){fontSize=largeFont,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,clipping=TextClipping.Clip};
            float leftX=portrait.xMax+2f,leftWidth=Mathf.Max(0,location.xMin-leftX-2f);
            float nameWidth=leftWidth*.40f,ageWidth=leftWidth*.30f;
            DrawStatusCell(new Rect(leftX,2,nameWidth-2,p.height-4),"Pilot",pilotName,caption,new GUIStyle(valueStyle){fontStyle=FontStyle.Normal,richText=false});
            DrawStatusCell(new Rect(leftX+nameWidth,2,ageWidth-2,p.height-4),"Age",PlayerAgeLabel(),caption,valueStyle);
            DrawStatusCell(new Rect(leftX+nameWidth+ageWidth,2,leftWidth-nameWidth-ageWidth,p.height-4),"Standing",FederationStanding.ToString("+0.00;-0.00;0.00"),caption,valueStyle);

            // Reserve the rightmost portion for the existing Devtools toggle.
            float rightX=location.xMax+2f,rightWidth=Mathf.Max(0,GlobalDevtoolsButton.xMin-rightX-4f);
            float bankWidth=rightWidth*.43f;
            DrawStatusCell(new Rect(rightX,2,bankWidth-2,p.height-4),"CGB Balance",playerBankCredits.ToString("N0")+" ₵",caption,valueStyle);
            int wanted=worldTraffic==null?0:worldTraffic.PlayerWantedLevel;
            int alert=worldTraffic==null?0:worldTraffic.PlayerAlertLevel;
            var status=new GUIStyle(valueStyle);
            if(wanted>0)status.normal.textColor=new Color(1f,.35f,.25f);
            DrawStatusCell(new Rect(rightX+bankWidth,2,rightWidth-bankWidth,p.height-4),"Wanted",
                wanted>0?"Level "+wanted+" • "+WantedCountdown():alert>0?"Level "+alert+" • Outside jurisdiction":"None",caption,status);

            DrawOpaqueDockingBackground(location);GUI.Box(location,GUIContent.none);
            int system=CurrentMapSystem();
            string systemName=system>=0?galaxy.Stars[system].Name:"Interstellar space";
            float rowHeight=p.height,authorityWidth=location.width*.23f,alertWidth=location.width*.27f;
            DrawStatusCell(new Rect(location.x+3,3,location.width-authorityWidth-alertWidth-5,rowHeight-5),"Location",systemName,caption,valueStyle);
            DrawStatusCell(new Rect(location.xMax-authorityWidth-alertWidth,3,authorityWidth-2,rowHeight-5),"Authority",system>=0?galaxy.Stars[system].UniComAuthority+"/10":"—",caption,valueStyle);
            int localAlert=worldTraffic==null?0:worldTraffic.SystemSecurityAlert(system);
            var alertStyle=new GUIStyle(valueStyle);
            if(localAlert>0)alertStyle.normal.textColor=new Color(1f,.65f,.25f);
            DrawStatusCell(new Rect(location.xMax-alertWidth,3,alertWidth-3,rowHeight-5),"Security Alert",system>=0?localAlert+"/5":"—",caption,alertStyle);
            var region=galaxy.GetRegion(ship.position);
            string rim=region==GalaxyChunkPrototype.GalacticRegion.FirstSector?"First Sector":region==GalaxyChunkPrototype.GalacticRegion.Core?"The Core":region==GalaxyChunkPrototype.GalacticRegion.Mids?"The Mids":"The Rim";
            float column=(location.width-6)/3f,lowerY=rowHeight+1f;
            DrawStatusCell(new Rect(location.x+3,lowerY,column-2,rowHeight-4),"Sector",galaxy.GetSector(ship.position).ToString("000"),caption,valueStyle);
            DrawStatusCell(new Rect(location.x+3+column,lowerY,column-2,rowHeight-4),"Rim",rim,caption,valueStyle);
            DrawStatusCell(new Rect(location.x+3+column*2,lowerY,column,rowHeight-4),"Quadrant",galaxy.QuadrantName(ship.position),caption,valueStyle);
            GUI.depth=previousDepth;
        }
        private void DrawFlightHud()
        {
            if(sensorExpanded || starmapExpanded || (IsDocked&&!dockingWindowMinimized))return;
            if (devtoolsVisible) DrawPlanetDevelopmentTools();
            DrawWorldSelectionIndicator();
            if(Event.current.type==EventType.Repaint)DrawWorldDirectionIndicators();

        }
        private bool developmentNightShadows = true;
        private bool devtoolsVisible;
        private bool showAllStellarObjects;
        private Rect GlobalDevtoolsButton => new Rect(Screen.width-104f,2f,100f,PlayerStatusBarHeight-4f);
        private bool freeStuff;
        private Vector2? devtoolsPosition;
        private Rect GlobalDevtoolsPanel => FloatingRect(devtoolsPosition,new Rect(Screen.width-284f,PlayerStatusFullInset+6f,270f,555f));
        private void DrawGlobalDevtools()
        {
            int previousDepth=GUI.depth;
            GUI.depth = -100;
            devtoolsVisible = GUI.Toggle(GlobalDevtoolsButton, devtoolsVisible, "Devtools", "Button");
            if (devtoolsVisible)
            {
                Rect panel = DragPanel(GlobalDevtoolsPanel,5,ref devtoolsPosition,0f);
                DrawOpaqueDockingBackground(panel);
                GUI.Box(panel, "DEVELOPER TOOLS");
                teleportEnabled = GUI.Toggle(new Rect(panel.x+10f,panel.y+25f,250f,25f),teleportEnabled,"Teleport","Button");
                showAllStellarObjects=GUI.Toggle(new Rect(panel.x+10f,panel.y+53f,250f,25f),showAllStellarObjects,"Show All Stellar Objects","Button");
                if(GUI.Button(new Rect(panel.x+10f,panel.y+81f,250f,25f),"Inject Funds")){injectFundsOpen=true;injectFundsText="1000";}
                freeStuff=GUI.Toggle(new Rect(panel.x+10f,panel.y+109f,250f,25f),freeStuff,"Free Stuff","Button");
                GUI.Label(new Rect(panel.x+10f,panel.y+137f,250f,24f),"Resource objects: "+recoverables.Count);
                long seconds=(long)System.Math.Max(0,marketTime);
                GUI.Label(new Rect(panel.x+10f,panel.y+165f,250f,24f),
                    string.Format("GAME TIME: {0:00}:{1:00}:{2:00}",seconds/3600,(seconds/60)%60,seconds%60));
                DrawCombatTesting(panel);
                if(GUI.Button(new Rect(panel.x+10,panel.y+412,250,25),"Freecam"))BeginFreecam();
                GUI.Label(new Rect(panel.x+10,panel.y+443,250,20),"Weapon muffling: "+Mathf.RoundToInt(weaponMuffling*100)+"%");
                weaponMuffling=GUI.HorizontalSlider(new Rect(panel.x+12,panel.y+468,246,18),weaponMuffling,0f,1f);
                GUI.Label(new Rect(panel.x+10,panel.y+489,250,20),"Adjust Standing");
                if(GUI.Button(new Rect(panel.x+10,panel.y+515,123,25),"-"))SetFederationStanding(FederationStanding-1f);
                if(GUI.Button(new Rect(panel.x+137,panel.y+515,123,25),"+"))SetFederationStanding(FederationStanding+1f);
                if(Event.current.isMouse&&panel.Contains(Event.current.mousePosition))Event.current.Use();
            }
            else {teleportEnabled=false;combatTestDropdown=playerShipDropdown=false;if(draggingPanel==5)draggingPanel=0;}
            GUI.depth = previousDepth;
        }
        private bool combatTestDropdown,playerShipDropdown;
        private Rect CombatShipDropdownRect(Rect panel)
        {
            float bottom=Screen.height-HudHeight-8f;
            float width=Mathf.Min(310f,Mathf.Max(1f,panel.x-12f));
            float height=Mathf.Min(480f,Mathf.Max(1f,bottom-12f));
            return new Rect(Mathf.Max(4f,panel.x-width-6f),Mathf.Clamp(panel.y+40f,8f,Mathf.Max(8f,bottom-height)),width,height);
        }
        private Sprite[] combatTestSprites;
        private string[] combatTestLabels;
        private int combatTestIndex;
        private Vector2 combatTestScroll;
        private void DrawCombatTesting(Rect panel)
        {
            if(combatTestSprites==null)
            {
                var sprites=new System.Collections.Generic.List<Sprite>();
                foreach(var sprite in Resources.LoadAll<Sprite>("Ships"))if(sprite.name.StartsWith("ship_",System.StringComparison.Ordinal))sprites.Add(sprite);
                sprites.Sort((a,b)=>string.CompareOrdinal(a.name,b.name));
                combatTestSprites=sprites.ToArray();combatTestLabels=new string[sprites.Count+1];combatTestLabels[0]="Duplicate";
                for(int i=0;i<sprites.Count;i++){var d=ShipDefinition.Resolve(sprites[i].name.Substring(5));combatTestLabels[i+1]=d.displayName+"-class ("+d.shipType+")"+(sprites[i].name.EndsWith("_unicom")?" [UniCom]":"");}
            }
            bool alive=GUI.enabled&&!playerWrecked;
            GUI.enabled=alive&&activeShipDefinition!=null&&!IsDocked&&!jumpTransitActive&&!stationManeuverActive;
            if(GUI.Button(new Rect(panel.x+10,panel.y+193,250,25),"Ship: "+(activeShipDefinition!=null?activeShipDefinition.displayName:"None")+"  ▼")){playerShipDropdown=!playerShipDropdown;combatTestDropdown=false;}
            GUI.enabled=true;
            GUI.Box(new Rect(panel.x+5,panel.y+223,260,186),"COMBAT TESTING");
            if(GUI.Button(new Rect(panel.x+10,panel.y+247,250,25),combatTestLabels[combatTestIndex]+"  ▼")){combatTestDropdown=!combatTestDropdown;playerShipDropdown=false;}
            bool old=GUI.enabled;GUI.enabled=old&&!playerWrecked&&ship!=null&&worldTraffic!=null&&activeShipDefinition!=null&&!IsDocked&&!relativisticDriveEngaged&&!jumpTransitActive;
            if(GUI.Button(new Rect(panel.x+10,panel.y+275,250,25),"Spawn Passive Enemy"))SpawnCombatTestEnemy(false);
            if(GUI.Button(new Rect(panel.x+10,panel.y+303,250,25),"Spawn Hostile Enemy"))SpawnCombatTestEnemy(true);
            if(GUI.Button(new Rect(panel.x+10,panel.y+331,250,25),"Spawn a Battle")){worldTraffic.SpawnTestBattle(ship.position,out string result);Log(ShipLog.Category.Warning,result);}
            GUI.enabled=old;
            if(GUI.Button(new Rect(panel.x+10,panel.y+359,250,28),"Reset"))ResetCombatTesting();
            if(combatTestDropdown||playerShipDropdown)
            {
                Rect list=CombatShipDropdownRect(panel);
                DrawOpaqueDockingBackground(list);GUI.Box(list,GUIContent.none);
                float contentWidth=Mathf.Max(1,list.width-20);
                combatTestScroll=GUI.BeginScrollView(list,combatTestScroll,new Rect(0,0,contentWidth,combatTestLabels.Length*24));
                for(int i=playerShipDropdown?1:0;i<combatTestLabels.Length;i++)if(GUI.Button(new Rect(0,i*24,contentWidth,23),combatTestLabels[i])){if(playerShipDropdown){if(!playerWrecked&&ship.GetComponent<ShipSpriteRuntime>().SelectShip(combatTestSprites[i-1].name.Substring(5))){lifepodActive=false;recoveryOffer=false;playerWrecked=false;for(int p=0;p<systemPower.Length;p++)systemPower[p]=3;ApplyShipDefinition(activeShipDefinition);ClearCombatTestState();StopTestFlight();droneShipId=null;EnsureDroneShip();directionalShipId=null;playerMagazineCache.Clear();EnsureDirectionalPlayer();ship.GetComponent<ShipSpriteRuntime>().SetShipVisible(true);}playerShipDropdown=false;}else{combatTestIndex=i;combatTestDropdown=false;}}
                GUI.EndScrollView();
                if(Event.current.isMouse&&list.Contains(Event.current.mousePosition))Event.current.Use();
            }
        }
        private void SpawnCombatTestEnemy(bool hostile)
        {
            Sprite sprite=combatTestIndex==0?null:combatTestSprites[combatTestIndex-1];
            if(combatTestIndex==0)foreach(var candidate in combatTestSprites)if(candidate.name=="ship_"+activeShipDefinition.id){sprite=candidate;break;}
            var npc=worldTraffic.SpawnTestEnemy(sprite,ship.position,hostile);
            if(npc==null){Log(ShipLog.Category.Warning,"Combat test spawn failed: no clear location or sprite.");return;}
            InitDroneNpc(npc);
            Log(ShipLog.Category.Systems,(hostile?"Hostile":"Passive")+" test enemy spawned: "+npc.Definition.displayName+"-class.");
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
            {playerCredits+=amount;injectFundsOpen=false;}
            GUI.enabled=enabled;
            if(GUI.Button(new Rect(rect.center.x+3f,rect.y+92f,(w-30f)*.5f,32f),"Cancel"))injectFundsOpen=false;
            if(Event.current.isMouse)Event.current.Use();
        }
        private bool OverGlobalDevtools(Vector2 point) =>
            injectFundsOpen || draggingPanel==5 || GlobalDevtoolsButton.Contains(point) || (devtoolsVisible && (GlobalDevtoolsPanel.Contains(point)||((combatTestDropdown||playerShipDropdown)&&CombatShipDropdownRect(GlobalDevtoolsPanel).Contains(point))));
        private void DrawFleetDebugOverlay(Rect map, Rect bounds)
        {
            if (!showStandingFleets || !showAllStellarObjects || worldTraffic == null) return;

            foreach (var fleet in worldTraffic.RoamingFleetPositions())
            {
                float x = (fleet.x-bounds.xMin)/bounds.width*map.width;
                float y = (bounds.yMax-fleet.z)/bounds.height*map.height;
                if (x<0 || y<0 || x>map.width || y>map.height) continue;
                DrawMapGlyph(MapGlyph.Large,x,y,11f,UniComMapColor);
            }
        }
        private bool teleportEnabled;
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

        private void DrawWorldSelectionIndicator()
        {
            if (viewCamera == null) return;
            if(droneLock!=null&&droneLock!=selectedNpc&&DroneTargetValid(droneLock)&&droneLock.Visual!=null)
            {
                Vector3 lockedPosition=viewCamera.WorldToScreenPoint(droneLock.Visual.position);
                if(lockedPosition.z>0f)
                {
                    Vector3 lockedEdge=viewCamera.WorldToScreenPoint(droneLock.Visual.position+
                        viewCamera.transform.right*droneLock.Definition.visualLength*.5f);
                    float lockedHalf=Mathf.Clamp(Mathf.Abs(lockedEdge.x-lockedPosition.x)+8f,12f,1000f);
                    float lockedY=Screen.height-lockedPosition.y;
                    if(lockedPosition.x+lockedHalf>=0&&lockedPosition.x-lockedHalf<=Screen.width&&lockedY+lockedHalf>=0&&lockedY-lockedHalf<=Screen.height)
                        DrawSelectionCorners(lockedPosition.x,lockedY,lockedHalf,new Color(.75f,.12f,.12f,.45f));
                }
            }
            if(selectedRecoverable!=null&&selectedRecoverable.visual!=null){
                Vector3 p=viewCamera.WorldToScreenPoint(selectedRecoverable.position);
                if(p.z<=0)return;
                var renderer=selectedRecoverable.visual.GetComponentInChildren<SpriteRenderer>();
                float recoverableHalf=12f;
                if(renderer!=null){var bounds=renderer.bounds;for(int sx=-1;sx<=1;sx+=2)for(int z=-1;z<=1;z+=2){Vector3 corner=viewCamera.WorldToScreenPoint(bounds.center+new Vector3(bounds.extents.x*sx,0,bounds.extents.z*z));recoverableHalf=Mathf.Max(recoverableHalf,Mathf.Abs(corner.x-p.x)+8f,Mathf.Abs(corner.y-p.y)+8f);}}
                DrawSelectionCorners(p.x,Screen.height-p.y,recoverableHalf);return;
            }
            if (selectedNpc != null)
            {
                if (selectedNpc.Visual == null) return;
                Vector3 p = viewCamera.WorldToScreenPoint(selectedNpc.Visual.position);
                if (p.z <= 0f) return;
                Vector3 edgeNpc = viewCamera.WorldToScreenPoint(selectedNpc.Visual.position +
                    viewCamera.transform.right * selectedNpc.Definition.visualLength * 0.5f);
                DrawNpcSelectionCorners(selectedNpc,p.x, Screen.height - p.y, Mathf.Clamp(Mathf.Abs(edgeNpc.x-p.x)+8f, 12f, 1000f));
                return;
            }
            if (selectedNavigationBody == null) return;
            Vector3 projected = viewCamera.WorldToScreenPoint(selectedNavigationBody.Position);
            if (projected.z <= 0f) return;
            float x = projected.x;
            float y = Screen.height - projected.y;
            float worldRadius = selectedNavigationBody.Radius;
            Vector3 edge = viewCamera.WorldToScreenPoint(
                selectedNavigationBody.Position + viewCamera.transform.right * worldRadius);
            float half = Mathf.Abs(edge.x - x) + 8f;
            if (selectedNavigationBody.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge &&
                selectedNavigationBody.ArtworkSprite != null &&
                selectedNavigationBody.ArtworkVisual != null)
            {
                var sprite = selectedNavigationBody.ArtworkSprite;
                var visual = selectedNavigationBody.ArtworkVisual;
                float maxOffset = 0f;
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                    {
                        Vector3 corner = visual.TransformPoint(new Vector3(
                            sprite.bounds.extents.x * sx, sprite.bounds.extents.y * sy, 0f));
                        Vector3 screenCorner = viewCamera.WorldToScreenPoint(corner);
                        maxOffset = Mathf.Max(maxOffset,
                            Mathf.Abs(screenCorner.x - x),
                            Mathf.Abs(Screen.height - screenCorner.y - y));
                    }
                half = Mathf.Max(half, maxOffset + 8f);
            }
            half = Mathf.Clamp(half, 12f, 1000f);
            if (x + half < 0f || x - half > Screen.width ||
                y + half < 0f || y - half > Screen.height) return;
            DrawSelectionCorners(x, y, half);
        }

        private void DrawNpcSelectionCorners(WorldTraffic.Npc target,float x,float y,float half)
        {
            Color red=new Color(1f,.18f,.18f,.95f);
            if(target==droneLock){DrawSelectionCorners(x,y,half,red);return;}
            DrawSelectionCorners(x,y,half);
            if(target==pendingDroneLock){float t=Mathf.Clamp01(droneLockProgress/TargetLockDuration);DrawSelectionCorners(x,y,Mathf.Lerp(half*2.5f+12f,half,t),red);}
        }
        private void DrawSelectionCorners(float x, float y, float half, Color? tint=null)
        {
            float left = x - half, right = x + half, top = y - half, bottom = y + half;
            float arm = Mathf.Clamp(half * 0.28f, 6f, 18f);
            Color white = tint ?? new Color(1f, 1f, 1f, 0.92f);
            DrawRadarLine(new Rect(left, top, arm, 2f), white);
            DrawRadarLine(new Rect(left, top, 2f, arm), white);
            DrawRadarLine(new Rect(right - arm, top, arm, 2f), white);
            DrawRadarLine(new Rect(right - 2f, top, 2f, arm), white);
            DrawRadarLine(new Rect(left, bottom - 2f, arm, 2f), white);
            DrawRadarLine(new Rect(left, bottom - arm, 2f, arm), white);
            DrawRadarLine(new Rect(right - arm, bottom - 2f, arm, 2f), white);
            DrawRadarLine(new Rect(right - 2f, bottom - arm, 2f, arm), white);
        }

        private GalaxyChunkPrototype.Body WorldBodyAt(Vector2 screenPosition)
        {
            GalaxyChunkPrototype.Body bestBody = null;
            float bestDepth = float.PositiveInfinity;
            foreach (var body in galaxy.Bodies)
            {
                Vector3 center = viewCamera.WorldToScreenPoint(body.Position);
                if (center.z <= 0f) continue;
                Vector3 edge = viewCamera.WorldToScreenPoint(
                    body.Position + viewCamera.transform.right * body.Radius);
                float radius = Mathf.Max(7f, Mathf.Abs(edge.x - center.x));
                if (Vector2.Distance(screenPosition, new Vector2(center.x, center.y)) > radius)
                    continue;
                if (center.z >= bestDepth) continue;
                bestBody = body;
                bestDepth = center.z;
            }
            return bestBody;
        }

        // RMB is a tap-to-clear or a sustained/dragged steering gesture.
        private const float RightMouseHoldTime=.18f;
        private const float RightMouseDragPixels=8f;
        private bool rightSelectionDown,rightSelectionWorld,rightSelectionHeld;
        private float rightSelectionTime;
        private Vector2 rightSelectionStart;
        private bool RightMouseSteering=>rightSelectionDown&&rightSelectionWorld&&rightSelectionHeld&&
            Mouse.current!=null&&Mouse.current.rightButton.isPressed;

        private bool SelectionMapPointer(Vector2 gui)
        {
            if(OverGlobalDevtools(gui)||hudEditing||PlayerStatusContains(gui))return false;
            // Respect the topmost floating window before considering a HUD map.
            for(int i=windowOrder.Count-1;i>=0;i--){
                int id=windowOrder[i];
                if(!WindowVisible(id)||!WindowRect(id).Contains(gui))continue;
                return (id==1||id==2&&!ProtostarSensorBlocked)&&ExpandedRadarViewport(WindowRect(id)).Contains(gui);
            }
            if(!UnifiedFlight)return false;
            Rect sensor=SensorPanelRect(),star=StarmapPanelRect();
            return !ProtostarSensorBlocked&&new Rect(sensor.x+3,sensor.y+3,Mathf.Max(0,sensor.width-6),Mathf.Max(0,sensor.height-6)).Contains(gui)||
                informationTab==1&&new Rect(star.x+3,star.y+3,Mathf.Max(0,star.width-6),Mathf.Max(0,star.height-6)).Contains(gui);
        }

        private bool SelectionWorldPointer(Vector2 gui)
        {
            return !IsDocked&&!sensorExpanded&&!starmapExpanded&&!hudEditing&&
                new Rect(0,PlayerStatusTopInset,Screen.width,Mathf.Max(0,Screen.height-HudHeight-PlayerStatusTopInset)).Contains(gui)&&
                !WeaponPointerOverHud(gui);
        }

        private void UpdateSelectionRightClick()
        {
            var mouse=Mouse.current;
            if(mouse==null||!Application.isFocused||!galaxyStarted||ship==null||freecamActive||
                playerWrecked||jumpTransitActive||stationManeuverActive||injectFundsOpen){
                rightSelectionDown=rightSelectionWorld=rightSelectionHeld=false;return;
            }
            Vector2 pointer=mouse.position.ReadValue();
            Vector2 gui=new Vector2(pointer.x,Screen.height-pointer.y);
            if(mouse.rightButton.wasPressedThisFrame){
                rightSelectionWorld=SelectionWorldPointer(gui);
                rightSelectionDown=rightSelectionWorld||SelectionMapPointer(gui);
                rightSelectionHeld=false;rightSelectionTime=Time.unscaledTime;rightSelectionStart=pointer;
            }
            if(!rightSelectionDown)return;
            if(Time.unscaledTime-rightSelectionTime>=RightMouseHoldTime||
                (pointer-rightSelectionStart).sqrMagnitude>=RightMouseDragPixels*RightMouseDragPixels)
                rightSelectionHeld=true;
            if(mouse.rightButton.wasReleasedThisFrame){
                if(!rightSelectionHeld&&(rightSelectionWorld?SelectionWorldPointer(gui):SelectionMapPointer(gui))){
                    selectedNpc=null;selectedNavigationBody=null;selectedRecoverable=null;selectedProbe=false;
                    selectionFromSensors=false;lastWorldClickTime=-10f;
                }
                rightSelectionDown=rightSelectionWorld=rightSelectionHeld=false;
            }else if(!mouse.rightButton.isPressed)
                rightSelectionDown=rightSelectionWorld=rightSelectionHeld=false;
        }

        private void DrawWorldDirectionIndicators()
        {
            if(!UnifiedFlight||hudEditing||jumpTransitActive||viewCamera==null||ship==null||radarPixel==null)return;
            Rect viewport=new Rect(0,PlayerStatusTopInset,Screen.width,Mathf.Max(0,Screen.height-HudHeight-PlayerStatusTopInset));
            if(viewport.width<80||viewport.height<80)return;
            float rangeSquared=BaseSensorRange*BaseSensorRange;
            Color hostile=new Color(1f,.22f,.22f,.95f);
            bool selectedHostile=false;
            if(worldTraffic!=null)
                foreach(var npc in worldTraffic.Ships){
                    if(!ShipContactAvailable(npc)||!SensorHostile(npc))continue;
                    Vector3 point=NpcPosition(npc);
                    if((point-ship.position).sqrMagnitude>rangeSquared)continue;
                    if(npc==selectedNpc){selectedHostile=true;continue;}
                    DrawOffscreenChevron(viewport,point,npc.Definition.visualLength*.5f,hostile,false);
                }
            if(ProbeSelected)DrawOffscreenChevron(viewport,probePosition,0f,Color.white,false);
            else if(selectedRecoverable!=null)DrawOffscreenChevron(viewport,selectedRecoverable.position,0f,Color.white,false);
            else if(ShipContactAvailable(selectedNpc)&&worldTraffic!=null)
                DrawOffscreenChevron(viewport,NpcPosition(selectedNpc),selectedNpc.Definition.visualLength*.5f,Color.white,selectedHostile);
            else if(selectedNavigationBody!=null)
                DrawOffscreenChevron(viewport,selectedNavigationBody.Position,selectedNavigationBody.Radius,Color.white,false);
        }

        private void DrawOffscreenChevron(Rect viewport,Vector3 world,float radius,Color tint,bool selectedHostile)
        {
            Vector3 projected=viewCamera.WorldToScreenPoint(world);
            Vector2 point=new Vector2(projected.x,Screen.height-projected.y);
            if(float.IsNaN(point.x)||float.IsNaN(point.y)||float.IsInfinity(point.x)||float.IsInfinity(point.y))return;
            float pixels=radius>0f?Mathf.Abs(viewCamera.WorldToScreenPoint(world+viewCamera.transform.right*radius).x-projected.x):0f;
            // Do not mark contacts which are still partly visible in the flight viewport.
            if(projected.z>0f&&projected.z<viewCamera.farClipPlane&&
                point.x+pixels>=viewport.xMin&&point.x-pixels<=viewport.xMax&&
                point.y+pixels>=viewport.yMin&&point.y-pixels<=viewport.yMax)return;
            Vector2 delta=point-viewport.center;
            if(delta.sqrMagnitude<.01f)return;
            Vector2 direction=delta.normalized;
            float x=(viewport.width*.5f-22f)/Mathf.Max(.0001f,Mathf.Abs(direction.x));
            float y=(viewport.height*.5f-22f)/Mathf.Max(.0001f,Mathf.Abs(direction.y));
            Vector2 center=viewport.center+direction*Mathf.Min(x,y);
            // Move inward along the same bearing when floating panels obscure an edge.
            for(int i=0;i<24&&DirectionMarkerObscured(center);i++)center-=direction*14f;
            if(!viewport.Contains(center)||Vector2.Dot(center-viewport.center,direction)<0f||DirectionMarkerObscured(center))return;
            if(selectedHostile)DrawDirectionChevron(center-direction*13f,direction,new Color(1f,.22f,.22f,.95f));
            DrawDirectionChevron(center,direction,tint);
        }

        private bool DirectionMarkerObscured(Vector2 point)
        {
            // Keep the central flight-status / security notification strip clear.
            if(Mathf.Abs(point.x-Screen.width*.5f)<190f&&point.y>=Screen.height-HudHeight-56f)return true;
            return WeaponPointerOverHud(point)||WeaponPointerOverHud(point+new Vector2(10,10))||
                WeaponPointerOverHud(point-new Vector2(10,10))||
                WeaponPointerOverHud(point+new Vector2(10,-10))||WeaponPointerOverHud(point+new Vector2(-10,10));
        }

        private void DrawDirectionChevron(Vector2 center,Vector2 direction,Color tint)
        {
            Vector2 side=new Vector2(-direction.y,direction.x);
            Vector2 tip=center+direction*7f,left=center-direction*7f+side*7f,right=center-direction*7f-side*7f;
            DrawDirectionSegment(left,tip,4f,Color.black);DrawDirectionSegment(right,tip,4f,Color.black);
            DrawDirectionSegment(left,tip,2f,tint);DrawDirectionSegment(right,tip,2f,tint);
        }

        private void DrawDirectionSegment(Vector2 a,Vector2 b,float width,Color tint)
        {
            int steps=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(a,b)));
            for(int i=0;i<=steps;i++){
                Vector2 point=Vector2.Lerp(a,b,i/(float)steps);
                DrawRadarLine(new Rect(point.x-width*.5f,point.y-width*.5f,width,width),tint);
            }
        }

        private float lastWorldClickTime = -10f;
        private Vector2 lastWorldClickPosition;
        private const float WorldDoubleClickWindow = 0.5f;
        private const float WorldDoubleClickTolerance = 24f;

        // Process clicks in Update, not IMGUI: IMGUI clickCount and event consumption
        // can differ between layouts and can silently discard clicks.
        private bool SensorHostile(WorldTraffic.Npc npc)=>engagedNpcs.Contains(npc)||npc.TestAggressive||npc.ModuleHostile||
            (!npc.TestEnemy&&(npc.Affiliation==WorldTraffic.Npc.Allegiance.Bandit||
                npc.Affiliation==WorldTraffic.Npc.Allegiance.Pirate&&FederationStanding>-5f));
        private bool WeaponPointerOverHud(Vector2 gui)
        {
            if(WindowBarRect().Contains(gui)||OverGlobalDevtools(gui)||PlayerStatusContains(gui))return true;
            if(UnifiedFlight){
                if(HudEditTab().Contains(gui)||hudEditing&&HudInputRect().Contains(gui))return true;
                for(int i=0;i<9;i++)if(HudSection(i).Contains(gui))return true;
            }
            if(SensorPanelRect().Contains(gui)||DroneCombatRect().Contains(gui))return true;
            foreach(int id in windowOrder)if(WindowVisible(id)&&WindowRect(id).Contains(gui))return true;
            return devtoolsVisible&&selectedNavigationBody!=null&&new Rect(14,174,230,311).Contains(gui);
        }
        private void HandleWorldNavigationInput()
        {
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame ||
                viewCamera == null || ship == null) return;
            Vector2 position = mouse.position.ReadValue();
            Vector2 gui = new Vector2(position.x, Screen.height - position.y);
            bool blocked = WindowBarRect().Contains(gui) || OverGlobalDevtools(gui) || PlayerStatusContains(gui) || (UnifiedFlight && (HudEditTab().Contains(gui) || (hudEditing && HudInputRect().Contains(gui))));
            foreach(int id in windowOrder)if(WindowVisible(id)&&WindowRect(id).Contains(gui))blocked=true;

            if (devtoolsVisible)
            {
                if (selectedNavigationBody != null)
                    blocked |= gui.x >= 14f && gui.x <= 244f &&
                        gui.y >= 174f && gui.y <= 485f;
            }
            if(ProtostarSensorBlocked&&SensorPanelRect().Contains(gui))blocked=true;
            // Double-clicking the world is unavailable at FTL speed.
            if (blocked)
            {
                lastWorldClickTime = -10f;
                return;
            }
            float now = Time.unscaledTime;
            bool doubleClick = !DirectionalManual && now - lastWorldClickTime <= WorldDoubleClickWindow &&
                Vector2.Distance(position, lastWorldClickPosition) <= WorldDoubleClickTolerance;
            lastWorldClickTime = DirectionalManual?-10f:now;
            lastWorldClickPosition = position;
            var previousRecoverable=selectedRecoverable;
            if(SelectWorldRecoverable(position)){selectedProbe=false;lastWorldClickTime=-10f;return;}
            selectedRecoverable=previousRecoverable;
            if (worldTraffic != null)
            {
                WorldTraffic.Npc closest = null;
                float bestNpc = float.MaxValue;
                foreach (var npc in worldTraffic.Ships)
                {
                    if (npc.Visual == null || (npc.State == WorldTraffic.State.Docked || npc.State == WorldTraffic.State.Jumping)) continue;
                    Vector3 p = viewCamera.WorldToScreenPoint(npc.Visual.position);
                    if (p.z <= 0f) continue;
                    Vector3 edge = viewCamera.WorldToScreenPoint(npc.Visual.position +
                        viewCamera.transform.right * npc.Definition.visualLength * 0.5f);
                    float hit = Mathf.Max(8f, Mathf.Abs(edge.x - p.x));
                    float d = Vector2.Distance(position, new Vector2(p.x, p.y));
                    if (d > hit || d >= bestNpc) continue;
                    closest = npc; bestNpc = d;
                }
                if (closest != null)
                {
                    selectedRecoverable=null;selectedProbe=false;selectionFromSensors=false;
                    SelectNpc(closest);
                    lastWorldClickTime = -10f;
                    return;
                }
            }
            GalaxyChunkPrototype.Body clickedBody = WorldBodyAt(position);
            if (clickedBody != null)
            {
                selectedRecoverable=null;selectedProbe=false;selectionFromSensors=false;
                SelectNavigationBody(clickedBody, doubleClick && !relativisticDriveEngaged &&
                    !relativisticDecelerating);
                if (doubleClick) lastWorldClickTime = -10f;
                return;
            }
            if (!doubleClick) return;
            lastWorldClickTime = -10f;
            // Object inspection remains available at FTL, but world-space
            // waypoint assignment remains restricted to sublight flight.
            if (relativisticDriveEngaged || relativisticDecelerating) return;

            Ray ray = viewCamera.ScreenPointToRay(position);
            var plane = new Plane(Vector3.up, ship.position);
            if (!plane.Raycast(ray, out float distance)) return;
            Vector3 point = ray.GetPoint(distance);
            point.y = ship.position.y;
            foreach (var body in galaxy.Bodies)
            {
                if (body.Kind == GalaxyChunkPrototype.BodyKind.Station ||
                    (body.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge || body.Kind == GalaxyChunkPrototype.BodyKind.Wormhole)) continue;
                if (Vector3.Distance(point, body.Position) < body.Radius + 5f)
                    return;
            }
            NavigateToPoint(point);
        }

    }
}
