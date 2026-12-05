using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private Texture2D radarPixel;
        private bool selectionFromSensors;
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
        private WorldTraffic.Npc trackingNpc;
        private bool continuousFollow;
        private float followAngle,followDistance;
        private bool followDrive;
        private static bool ShipContactAvailable(WorldTraffic.Npc n)=>n!=null&&!n.Retired&&n.State!=WorldTraffic.State.Docked&&n.State!=WorldTraffic.State.Jumping;
        private void StartNpcTracking(WorldTraffic.Npc n,bool follow)
        {
            if(!CombatTargetValid(n))return;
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
                if((leadCharging||trackingNpc.Relativistic)&&!followDrive&&!relativisticDriveEngaged&&!relativisticDriveCharging&&Time.time>=autoDriveRetryAfter&&DriveEligible()){
                    // Coast while turning to the leader's heading, then spool.
                    float turn=Vector3.SignedAngle(ship.forward,heading,Vector3.up);
                    if(Mathf.Abs(turn)>FtlEngageAngle||Mathf.Abs(angularVelocity)>=2f){
                        departureAligning=true;
                        rotationInput=Mathf.Clamp(turn/30f,-1,1);
                        return;
                    }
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
            if(identificationTarget!=null&&(all||!ShipContactAvailable(identificationTarget)))FinishIdentificationScan(false);
            if(cargoScanTarget!=null&&(all||!ShipContactAvailable(cargoScanTarget)))FinishCargoScan("target unavailable");
            if(towedNpc!=null&&(all||!ShipContactAvailable(towedNpc)))ReleaseTow("target unavailable");
            engagedNpcs.RemoveWhere(n=>all||!ShipContactAvailable(n));
        }
        private Rect ExpandedRadarViewport(Rect panel)
        {
            float right = panel.x + panel.width * 0.75f - 22f;
            float legendWidth = Mathf.Clamp(panel.width * 0.18f, 145f, 220f);
            float left = panel.x + 18f + legendWidth + 12f;
            float side = Mathf.Max(40f, Mathf.Min(right - left, panel.height - 101f));
            return new Rect(right - side, panel.y + 39f + (panel.height - 101f - side) * 0.5f, side, side);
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

        private string WantedCountdown(){
            int seconds=worldTraffic==null?0:worldTraffic.PlayerAlertSeconds;
            return (seconds/60).ToString("00")+":"+(seconds%60).ToString("00");
        }
        private void DrawDashedRoute(Vector2 a, Vector2 b, Color? color = null)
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
                    color ?? new Color(0.30f, 0.90f, 0.40f, 0.38f));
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

        private int CurrentMapSystem()
        {
            int i=ClosestStarIndex(ship.position);
            return (ship.position-galaxy.Stars[i].Position).sqrMagnitude<=Mathf.Pow(galaxy.SystemRadius(i),2)?i:-1;
        }
        private Vector2? cargoInventoryPosition;
        private bool cargoInventoryMinimized;
        private bool CargoInventoryVisible => galaxyStarted && transactionOrder==null && shipPurchase==null;
        private Rect CargoInventoryRect()
        {
            if(UnifiedFlight)return HudSection(5);
            float height=128f+Mathf.Max(1,CargoRowCount())*20f;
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
                int count=CargoRowCount();
                bool scroll=UnifiedFlight&&count*20+96>panel.height;
                DrawReadoutInset(new Rect(x,y+43,w,Mathf.Max(1,panel.height-90)));
                if(scroll){hudCargoScroll=GUI.BeginScrollView(new Rect(x,y+20,w,Mathf.Max(1,panel.height-87)),hudCargoScroll,new Rect(0,0,Mathf.Max(1,w-18),28+count*20));x=0;y=-24;w-=18;}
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
                    int system=worldTraffic==null?-1:worldTraffic.SystemAt(ship.position);
                    int flagged=system<0?0:playerCargo.StolenIn((WorldTraffic.Commodity)i,system,marketTime);
                    var cargoStyle=new GUIStyle(itemStyle);
                    if(flagged>0)cargoStyle.normal.textColor=new Color(1f,.65f,.25f);
                    var nameRect=new Rect(x+20,row,w-75f,20f);
                    CargoRowSelector(new Rect(x,row,w,20f),CommodityKey(i));
                    DrawCommodityIcon(new Rect(x,row+2,16,16),i);
                    GUI.Label(nameRect,CommodityMarket.Names[i],cargoStyle);
                    GUI.Label(new Rect(x+w-55f,row,55f,20f),units.ToString(),right);
                    if(flagged>0)QueueHudTooltip(nameRect,flagged+" units locally stolen. Restricted for five minutes from acquisition.");
                    row+=20f;
                }
                row=DrawShipmentRows(x,row,w,itemStyle,right);
                if(!any&&playerShipments.Shipments.Count==0)GUI.Label(new Rect(x,row,w,20f),"Empty");
                if(scroll){GUI.EndScrollView();x=panel.x+10;w=panel.width-20;}
            }
            GUI.Label(new Rect(x,panel.yMax-46,w,20),"Volume: "+PlayerCargoUsed+" / "+PlayerCargoCapacity,right);
            DrawJettisonButton(new Rect(panel.x+5,panel.yMax-25,panel.width-10,22));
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
                if(!DrawSavedPilotPrompt())DrawGalaxySetup();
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
            HandleRoutePreviewInput();
            BeginWindowInput();
            DrawRouted(0, DrawFlightHud);
            if(UnifiedFlight)DrawRouted(11,DrawUnifiedHud);
            foreach(int id in windowOrder.ToArray())
                if(WindowVisible(id))DrawRouted(id,()=>DrawManagedWindow(id));
            DrawStarmapStationHover();
            // IMGUI paints later controls over earlier controls within this OnGUI.
            // Input routing already gives Devtools priority over other windows.
            DrawRouted(5,DrawGlobalDevtools);
            DrawRoutePreview();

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
            DrawHostileBrackets();
            DrawWorldSelectionIndicator();
            if(Event.current.type==EventType.Repaint)DrawWorldDirectionIndicators();

        }
        private void DrawWorldSelectionIndicator()
        {
            if (viewCamera == null) return;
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
                Color? tint = SensorHostile(selectedNpc) ? SelectedHostileBracketColor : (Color?)null;
                DrawSelectionCorners(p.x, Screen.height - p.y, ShipBracketHalf(selectedNpc, p), tint);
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

        // Which of the two maps a SelectionMapPointer position is on.
        private bool PointerOnStarmap(Vector2 gui)
        {
            for(int i=windowOrder.Count-1;i>=0;i--){
                int id=windowOrder[i];
                if(WindowVisible(id)&&WindowRect(id).Contains(gui))return id==1;
            }
            return UnifiedFlight&&informationTab==1&&StarmapPanelRect().Contains(gui);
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
            if(mouse.rightButton.wasPressedThisFrame&&!OverRoutePreview(gui)){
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
                    if(!rightSelectionWorld&&PointerOnStarmap(gui))ClearStarmapSelection();
                    else{
                        selectedNpc=null;selectedNavigationBody=null;selectedRecoverable=null;selectedProbe=false;
                        selectionFromSensors=false;
                    }
                    lastWorldClickTime=-10f;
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
            BeginDirectionArrows();
            float rangeSquared=BaseSensorRange*BaseSensorRange;
            if(worldTraffic!=null)
                foreach(var npc in worldTraffic.Ships){
                    if(!ShipContactAvailable(npc)||!SensorHostile(npc))continue;
                    Vector3 point=NpcPosition(npc);
                    if((point-ship.position).sqrMagnitude>rangeSquared)continue;
                    if(npc==selectedNpc)continue;
                    DrawOffscreenChevron(viewport,point,npc.Definition.visualLength*.5f,HostileBracketColor,npc);
                }
            if(ProbeSelected)DrawOffscreenChevron(viewport,probePosition,0f,Color.white);
            else if(selectedRecoverable!=null)DrawOffscreenChevron(viewport,selectedRecoverable.position,0f,Color.white);
            else if(ShipContactAvailable(selectedNpc)&&worldTraffic!=null)
                // One arrow, coloured like the corner brackets: bright red when hostile.
                DrawOffscreenChevron(viewport,NpcPosition(selectedNpc),selectedNpc.Definition.visualLength*.5f,SensorHostile(selectedNpc)?SelectedHostileBracketColor:Color.white,selectedNpc);
            else if(selectedNavigationBody!=null)
                DrawOffscreenChevron(viewport,selectedNavigationBody.Position,selectedNavigationBody.Radius,Color.white);
        }

        private void DrawOffscreenChevron(Rect viewport,Vector3 world,float radius,Color tint,WorldTraffic.Npc npc=null)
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
            DrawDirectionChevron(center,direction,tint);
            RecordDirectionArrow(center,npc);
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
        private bool SensorHostile(WorldTraffic.Npc npc)=>npc.EventOutlaw||engagedNpcs.Contains(npc)||npc.TestAggressive||npc.ModuleHostile||
            (!npc.TestEnemy&&(npc.Affiliation==WorldTraffic.Npc.Allegiance.Bandit||
                npc.Affiliation==WorldTraffic.Npc.Allegiance.Pirate&&FederationStanding>-5f));
        private bool WeaponPointerOverHud(Vector2 gui)
        {
            if(WindowBarRect().Contains(gui)||OverGlobalDevtools(gui)||PlayerStatusContains(gui))return true;
            if(UnifiedFlight){
                if(HudEditTab().Contains(gui)||hudEditing&&HudInputRect().Contains(gui))return true;
                for(int i=0;i<9;i++)if(HudSection(i).Contains(gui))return true;
            }
            if(SensorPanelRect().Contains(gui)||WeaponPanelRect().Contains(gui))return true;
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
            if (TrySelectDirectionArrow(gui))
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
            if(SelectWorldRecoverable(position))
            {
                selectedProbe=false;
                // Devtool Teleport needs the first click remembered to see the second.
                if(!teleportEnabled||doubleClick)lastWorldClickTime=-10f;
                if(doubleClick)TeleportBeside(2,selectedRecoverable.position,selectedRecoverable.visualSize);
                return;
            }
            selectedRecoverable=previousRecoverable;
            if (worldTraffic != null)
            {
                WorldTraffic.Npc closest = null;
                float bestNpc = float.MaxValue;
                foreach (var npc in worldTraffic.Ships)
                {
                    if (npc.Visual == null || (npc.State == WorldTraffic.State.Docked || npc.State == WorldTraffic.State.Jumping)) continue;
                    // CTRL-click is firing: it must not select a neutral ship and so make it a target.
                    if (DirectionalManual && npc != selectedNpc && !SensorHostile(npc)) continue;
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
                    if(!teleportEnabled||doubleClick)lastWorldClickTime=-10f;
                    if(doubleClick)TeleportBeside(2,NpcPosition(closest),closest.Definition.visualLength);
                    return;
                }
            }
            GalaxyChunkPrototype.Body clickedBody = WorldBodyAt(position);
            if (clickedBody != null)
            {
                selectedRecoverable=null;selectedProbe=false;selectionFromSensors=false;
                if(teleportEnabled&&doubleClick&&!IsDocked)
                {
                    selectedNpc=null;
                    selectedNavigationBody=clickedBody;
                    TeleportTo(ArrivalPoint(clickedBody));
                    lastWorldClickTime=-10f;
                    return;
                }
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
