using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UniCom.Prototype
{
    // Selected-object (target) panels: ship, station, body and wreck readouts and their action buttons.
    public sealed partial class SpaceMovementPrototype
    {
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

        private void DrawFloatingSelectedObject()
        {
            if(hailNpc!=selectedNpc||hailStation!=selectedNavigationBody||(hailNpc!=null&&!CanHailNpc(hailNpc))||(hailStation!=null&&(!CanHailStation(hailStation)||(hailStation.StationType==GalaxyChunkPrototype.StationArchetype.PirateHaven&&!StationDockPermitted(hailStation))))||ProbeSelected||selectedRecoverable!=null)CloseHail();
            if (!HasSelectedObject && !UnifiedFlight) return;
            Rect panel = DragPanel(SelectedObjectPanelRect(), 3, ref selectedObjectPosition, 40f);
            DrawNavigationBackground(panel);
            GUI.Box(panel, GUIContent.none);
            if(!HasSelectedObject){DrawEmptySelection(panel);return;}
            if(ProbeSelected){DrawProbeInfo(panel,false);return;}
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
                DrawSelectedObjectInfo(info, selectedNavigationBody, selectionFromSensors);
                DrawSelectionActions(new Rect(info.x, info.yMax + 7f, info.width, 30f));
            }
            if(scroll)GUI.EndScrollView();
            if (Event.current.isMouse && panel.Contains(Event.current.mousePosition)) Event.current.Use();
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
        private void DrawTargetHeading(Rect p,string name,string type,string affiliation)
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
            DrawTargetHeading(p,o.name,o.kind,"");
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
            var n=selectedNpc;InitCombatNpc(n);bool identified=identifiedShips.Contains(n);
            string affiliation=n.Authority==WorldTraffic.Organization.None?
                (n.Affiliation==WorldTraffic.Npc.Allegiance.Pirate?GalaxyChunkPrototype.PirateOutfitName(n.Outfit):n.Affiliation.ToString()):
                n.Authority==WorldTraffic.Organization.Navy?"UniCom Navy":
                n.Authority.ToString().ToUpperInvariant()=="PACE"?"PACE":"ComSec";
            DrawTargetHeading(p,n.Definition.displayName+"-Class",ShipTypeLabel(n.Definition),affiliation);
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
            GUI.Label(new Rect(x,y,w,r),identificationTarget==n?"Scanning...":"",small);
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
            DrawTargetHeading(p,wormhole?"Wormhole":ChartedObjectName(body),type,CompactBodyAffiliation(body));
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

        // Stations, when given, are itemized under the STATIONS line.
        private void DrawStarSystemSummary(Rect info,GalaxyChunkPrototype.Body star,float y,bool known,
            List<GalaxyChunkPrototype.Body> listed=null)
        {
            var style=new GUIStyle(GUI.skin.label){fontSize=10,wordWrap=false};
            string[] labels={"PLANETS","COLONIES","STATIONS","UNICOM AUTHORITY"};
            int[] values={star.PlanetCount,star.ColonyCount,star.StationCount,star.UniComAuthority};
            // The count matches the list, which leaves out what the Starmap never shows.
            if(known&&listed!=null)values[2]=listed.Count;
            for(int i=0;i<labels.Length;i++)
            {
                GUI.Label(new Rect(info.x+10f,y+i*22f,info.width-20f,20f),
                    labels[i]+": "+((known||i==0&&scannedSystems.Contains(star.SystemIndex))?values[i].ToString()+(i==3?" / 10":""):"Unknown"),style);
                if(i!=2||listed==null)continue;
                // Stations of the system the ship is in can be selected for the Sensor. Remote ones
                // are only listed.
                bool here=star.SystemIndex==CurrentMapSystem();
                foreach(var station in listed)
                {
                    y+=StationRowHeight;
                    var row=new Rect(info.x+24f,y+i*22f,info.width-30f,20f);
                    var link=new GUIStyle(style){alignment=TextAnchor.MiddleLeft};
                    if(here)
                    {
                        link.fontStyle=FontStyle.Bold;
                        link.normal.textColor=selectedNavigationBody==station?Color.white:new Color(.35f,.8f,1f);
                        if(GUI.Button(row,new GUIContent(station.Name,"Select station"),link))SelectInfoStation(station);
                    }
                    else GUI.Label(row,station.Name,link);
                }
            }
        }
        private const float StationRowHeight=20f;

        private void DrawSelectedObjectInfo(Rect info, GalaxyChunkPrototype.Body body, bool showDistance,
            List<GalaxyChunkPrototype.Body> listed=null)
        {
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
                DrawStarSystemSummary(info,body,y,true,listed);
                y+=88f+(listed!=null?listed.Count*StationRowHeight:0f);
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

        // A station named in a log, mission or list. In the current system it is selected as a Sensor
        // object; elsewhere the Starmap selects its system, never the station itself.
        private void SelectInfoStation(GalaxyChunkPrototype.Body station,bool openStarmap=true)
        {
            knownSystems.Add(station.SystemIndex);
            if(station.SystemIndex==CurrentMapSystem())
            {
                selectedNpc=null;selectedRecoverable=null;selectedProbe=false;
                selectedNavigationBody=station;selectionFromSensors=true;
                return;
            }
            var star=galaxy.Stars[station.SystemIndex];
            if(openStarmap)OpenStarmapOnSystem(star);
            starmapSelection=star;starmapProbeSelected=false;
        }

        private bool DestinationSelected(GalaxyChunkPrototype.Body station)=>
            station.SystemIndex==CurrentMapSystem()?selectedNavigationBody==station:
                starmapSelection==galaxy.Stars[station.SystemIndex];

        // The stations the player has learned of in a system: all of them once it has been visited.
        private List<GalaxyChunkPrototype.Body> KnownSystemStations(GalaxyChunkPrototype.Body star)
        {
            var stations=new List<GalaxyChunkPrototype.Body>();
            if(star.Kind!=GalaxyChunkPrototype.BodyKind.Star||IsUnexploredStar(star))return stations;
            foreach(var body in galaxy.Bodies)
                if(body.Kind==GalaxyChunkPrototype.BodyKind.Station&&body.SystemIndex==star.SystemIndex&&
                    body.StationType!=GalaxyChunkPrototype.StationArchetype.BanditOutpost)stations.Add(body);
            return stations;
        }

        // The Starmap's Selected Object panel: systems and wormholes, with interstellar commands only.
        private float StarmapSelectionHeight(List<GalaxyChunkPrototype.Body> stations)
        {
            if(StarmapProbeSelected)return 220f;
            if(starmapSelection==null)return 24f;
            return SelectedInfoHeight(starmapSelection,false)+44f+stations.Count*StationRowHeight;
        }

        private void DrawStarmapSelectionPanel(float y,float width,List<GalaxyChunkPrototype.Body> stations)
        {
            if(StarmapProbeSelected){DrawProbeInfo(new Rect(6,y,width,220),true);return;}
            var body=starmapSelection;
            if(body==null){GUI.Label(new Rect(6,y,width,24),"No object selected");return;}
            float height=SelectedInfoHeight(body,false)+stations.Count*StationRowHeight;
            // Only a visited system lists its stations; others keep the plain STATIONS line.
            DrawSelectedObjectInfo(new Rect(6,y,width,height),body,false,
                body.Kind==GalaxyChunkPrototype.BodyKind.Star&&!IsUnexploredStar(body)?stations:null);
            y+=height+8;
            bool wormhole=wormholePairs.ContainsKey(body);
            float button=wormhole?(width-7f)*.5f:width;
            if(HudButton(new Rect(6,y,button,30),"Autopilot"))EngageStarmapAutopilot();
            if(wormhole&&HudButton(new Rect(13+button,y,button,30),"Traverse"))
                KeepingSensorSelection(()=>RequestObjectInteraction(body));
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
            var knownStations=!sensors&&starmapSelection!=null?KnownSystemStations(starmapSelection):new List<GalaxyChunkPrototype.Body>();
            float contentHeight=sensors?(star!=null?242+stations*24:122)+Mathf.Max(340f,npcPanelHeight+72f):
                88+StarmapSelectionHeight(knownStations);
            Vector2 scroll=GUI.BeginScrollView(column,sensors?sensorInfoScroll:starInfoScroll,new Rect(0,0,contentWidth,Mathf.Max(column.height,contentHeight)));
            if(sensors)sensorInfoScroll=scroll;else starInfoScroll=scroll;
            var heading=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold};
            float y=4,w=contentWidth-12;
            if(sensors)
            {
                GUI.Label(new Rect(6,y,w,22),"SYSTEM INFO",heading);y+=24;
                GUI.Label(new Rect(6,y,w,20),"System: "+(star==null?"N/A":star.Name));y+=22;
                GUI.Label(new Rect(6,y,w,20),"Ring: "+GalaxyChunkPrototype.RegionName(galaxy.GetRegion(ship.position)));y+=22;
                GUI.Label(new Rect(6,y,w,20),"Sector: "+galaxy.GetSector(ship.position).ToString("000"));y+=22;
                GUI.Label(new Rect(6,y,w,20),"Quadrant: "+galaxy.QuadrantName(ship.position));y+=22;
            }
            else
            {
                if(GUI.Button(new Rect(6,y,Mathf.Min(w,130),22),"Current Location"))ShowCurrentLocationOnStarmap();
                y+=22;
            }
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
            if(!sensors&&showWantedMap&&worldTraffic!=null&&worldTraffic.PlayerAlertLevel>0&&starmapSelection!=null&&worldTraffic.PlayerAlertApplies(starmapSelection.Position)){
                var warning=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,normal={textColor=new Color(1f,.35f,.25f)}};
                GUI.Label(new Rect(6,y,w,22),"Wanted Level "+worldTraffic.PlayerAlertLevel+"  "+WantedCountdown(),warning);y+=24;
            }
            if(!sensors)DrawStarmapSelectionPanel(y,w,knownStations);
            else if(ProbeSelected)DrawProbeInfo(new Rect(6,y,w,220),false);
            else if(selectedNpc!=null){Rect targetPanel=new Rect(6,y,w,npcPanelHeight);GUI.Box(targetPanel,GUIContent.none);DrawCompactNpc(targetPanel);}
            else if(selectedNavigationBody!=null)
            {
                float height=SelectedInfoHeight(selectedNavigationBody,sensors);
                DrawSelectedObjectInfo(new Rect(6,y,w,height),selectedNavigationBody,sensors);
                DrawSelectionActions(new Rect(6,y+height+8,w,30));
            }
            else GUI.Label(new Rect(6,y,w,24),"No object selected");
            GUI.EndScrollView();
        }
    }
}
