using System;
using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    public sealed class ShipLog
    {
        public enum Category { Navigation, Systems, Commerce, Intelligence, Warning, Communications }
        public sealed class Entry
        {
            public readonly double Time;
            public readonly Category Kind;
            // Only a live countdown rewrites its own message; everything else is fixed.
            public string Message {get;internal set;}
            // A station named in the message, shown as a link that selects it.
            internal GalaxyChunkPrototype.Body Station {get;set;}
            public Entry(double time,Category kind,string message){Time=time;Kind=kind;Message=message;}
        }
        private readonly List<Entry> entries=new List<Entry>();
        public IReadOnlyList<Entry> Entries=>entries;
        public int Revision {get;private set;}
        public Entry Add(double time,Category kind,string message)
        {
            if(entries.Count>=500)entries.RemoveAt(0);
            var entry=new Entry(time,kind,message);
            entries.Add(entry);Revision++;
            return entry;
        }
        public void Remove(Entry entry){if(entries.Remove(entry))Revision++;}
        public void Clear(){entries.Clear();Revision++;}
    }

    public sealed partial class SpaceMovementPrototype
    {
        private readonly ShipLog shipLog=new ShipLog();
        private Vector2? shipLogPosition;
        private Vector2 shipLogSize=new Vector2(480,220),shipLogScroll;
        private bool shipLogMinimized,shipLogResizing,shipLogFollow=true;
        private int shipLogRevision=-1;
        private readonly bool[] shipLogFilters={true,true,true,true,true,true};
        private static readonly string[] shipLogFilterNames={"Navigation","Systems","Commerce","Intelligence","Warnings","Communications"};
        private Vector2 shipLogResizeStart,shipLogResizeSize;
        private void Log(ShipLog.Category category,string message)=>shipLog.Add(marketTime,category,message);
        private void ResetShipLog()
        {
            shipLog.Clear();shipLogScroll=Vector2.zero;shipLogFollow=true;shipLogRevision=-1;
            Log(ShipLog.Category.Systems,"Ship systems online.");
        }
        private Rect ShipLogRect()
        {
            if(UnifiedFlight)return HudSection(HudLog);
            float w=Mathf.Min(shipLogSize.x,Screen.width),h=Mathf.Min(shipLogSize.y,Screen.height);
            return FloatingRect(shipLogPosition,new Rect(14,Mathf.Max(0,Screen.height-286-h),w,h));
        }
        private bool OverShipLog(Vector2 point)=>galaxyStarted&&(WindowVisible(6)||UnifiedFlight)&&(shipLogResizing||draggingPanel==6||ShipLogRect().Contains(point));
        private static Color LogColor(ShipLog.Category kind)
        {
            switch(kind)
            {
                case ShipLog.Category.Navigation:return new Color(.52f,.73f,.92f);
                case ShipLog.Category.Commerce:return new Color(.49f,.84f,.63f);
                case ShipLog.Category.Intelligence:return new Color(.85f,.74f,.46f);
                case ShipLog.Category.Warning:return new Color(1f,.45f,.45f);
                case ShipLog.Category.Communications:return Color.white;
                default:return new Color(.72f,.76f,.81f);
            }
        }
        private float DrawLinkedLog(ShipLog.Entry entry,GUIStyle style,float width,float y,bool draw)
        {
            var links=new List<GalaxyChunkPrototype.Body>();
            // An entry that already knows its station is spared the search of the galaxy.
            if(entry.Station!=null)links.Add(entry.Station);
            else if(galaxy!=null)foreach(var body in galaxy.Bodies)
                if(body.Kind==GalaxyChunkPrototype.BodyKind.Station&&entry.Message.IndexOf(body.Name,StringComparison.Ordinal)>=0)links.Add(body);
            links.Sort((a,b)=>b.Name.Length.CompareTo(a.Name.Length));
            var plain=new GUIStyle(style){wordWrap=false,padding=new RectOffset(0,0,0,0)};
            var linked=new GUIStyle(plain){fontStyle=FontStyle.Bold,normal={textColor=new Color(.35f,.8f,1f)}};
            float x=0,dy=0,row=18;
            for(int i=0;i<entry.Message.Length;)
            {
                GalaxyChunkPrototype.Body station=null;
                foreach(var b in links)if(i+b.Name.Length<=entry.Message.Length&&string.CompareOrdinal(entry.Message,i,b.Name,0,b.Name.Length)==0){station=b;break;}
                int end=i+1;
                if(station!=null)end=i+station.Name.Length;
                else if(!char.IsWhiteSpace(entry.Message[i]))
                    while(end<entry.Message.Length&&!char.IsWhiteSpace(entry.Message[end]))end++;
                string token=entry.Message.Substring(i,end-i);i=end;
                if(token=="\n"){x=0;dy+=row;continue;}
                var st=station==null?plain:linked;
                float tw=st.CalcSize(new GUIContent(token)).x;
                if(x>0&&x+tw>width){x=0;dy+=row;}
                if(x==0&&string.IsNullOrWhiteSpace(token))continue;
                if(draw)
                {
                    Rect rect=new Rect(70+x,y+dy,Mathf.Min(tw,width),row);
                    if(station==null)GUI.Label(rect,token,st);
                    else if(GUI.Button(rect,new GUIContent(token,"Select "+station.Name),st))SelectInfoStation(station);
                }
                x+=tw;
            }
            return dy+row;
        }
        private bool HasStationLinks(ShipLog.Entry e)=>e.Station!=null||
            e.Kind==ShipLog.Category.Intelligence&&(e.Message.StartsWith("Trade lead (")||e.Message.StartsWith("Rumour ("));
        private void DrawShipLog()
        {
            UpdateSpoolMessage();
            Rect panel=DragPanel(ShipLogRect(),6,ref shipLogPosition,70);
            DrawOpaqueDockingBackground(panel);GUI.Box(panel,GUIContent.none);
            Event e=Event.current;
            int hoveredFilter=-1;
            {
                bool filtersChanged=false;
                for(int i=0;i<shipLogFilters.Length;i++)
                {
                    var kind=(ShipLog.Category)i;
                    Color old=GUI.contentColor;
                    GUI.contentColor=shipLogFilters[i]?LogColor(kind):new Color(.38f,.40f,.43f);
                    Rect filterRect=new Rect(panel.x+7+i*19,panel.y+3,17,15);
                    if(filterRect.Contains(e.mousePosition))hoveredFilter=i;
                    bool enabled=GUI.Toggle(filterRect,shipLogFilters[i],new GUIContent(shipLogFilterNames[i].Substring(0,1),shipLogFilterNames[i]),"Button");
                    GUI.contentColor=old;
                    if(enabled!=shipLogFilters[i]){shipLogFilters[i]=enabled;filtersChanged=true;}
                }
                if(filtersChanged)shipLogRevision=-1;
                Rect view=new Rect(panel.x+7,panel.y+21,panel.width-14,Mathf.Max(1,panel.height-41));
                DrawReadoutInset(view);
                float width=Mathf.Max(1,view.width-20);
                var style=new GUIStyle(GUI.skin.label){fontSize=11,wordWrap=true,richText=false};
                var timeStyle=new GUIStyle(style);timeStyle.normal.textColor=new Color(.55f,.60f,.66f);StillText(timeStyle);
                var communicationStyle=new GUIStyle(style){fontStyle=FontStyle.BoldAndItalic};
                float total=0;
                foreach(var entry in shipLog.Entries)
                {
                    if(!shipLogFilters[(int)entry.Kind])continue;
                    var entryStyle=entry.Kind==ShipLog.Category.Communications?communicationStyle:style;
                    total+=HasStationLinks(entry)?DrawLinkedLog(entry,entryStyle,Mathf.Max(1,width-70),0,false):Mathf.Max(18,entryStyle.CalcHeight(new GUIContent(entry.Message),Mathf.Max(1,width-70)));
                }
                float bottom=Mathf.Max(0,total-view.height);
                if(shipLogRevision!=shipLog.Revision&&shipLogFollow)shipLogScroll.y=bottom;
                shipLogRevision=shipLog.Revision;
                shipLogScroll.y=Mathf.Clamp(shipLogScroll.y,0,bottom);
                float before=shipLogScroll.y;
                shipLogScroll=GUI.BeginScrollView(view,shipLogScroll,new Rect(0,0,width,Mathf.Max(view.height,total)));
                float y=0;
                foreach(var entry in shipLog.Entries)
                {
                    if(!shipLogFilters[(int)entry.Kind])continue;
                    var entryStyle=entry.Kind==ShipLog.Category.Communications?communicationStyle:style;
                    long t=(long)entry.Time;
                    float h=HasStationLinks(entry)?DrawLinkedLog(entry,entryStyle,Mathf.Max(1,width-70),0,false):Mathf.Max(18,entryStyle.CalcHeight(new GUIContent(entry.Message),Mathf.Max(1,width-70)));
                    GUI.Label(new Rect(0,y,68,h),string.Format("{0:00}:{1:00}:{2:00}",t/3600,t/60%60,t%60),timeStyle);
                    entryStyle.normal.textColor=LogColor(entry.Kind);
                    StillText(entryStyle);
                    if(HasStationLinks(entry))DrawLinkedLog(entry,entryStyle,Mathf.Max(1,width-70),y,true);else GUI.Label(new Rect(70,y,width-70,h),entry.Message,entryStyle);y+=h;
                }
                GUI.EndScrollView();
                if(Mathf.Abs(before-shipLogScroll.y)>.1f)shipLogFollow=shipLogScroll.y>=bottom-3;
                if(GUI.Button(new Rect(panel.x+7,panel.yMax-20,75,19),"Latest")){shipLogFollow=true;shipLogScroll.y=bottom;}
            }
            if(hoveredFilter>=0)
            {
                Rect anchor=new Rect(panel.x+7+hoveredFilter*19,panel.y+3,17,15);
                if(UnifiedFlight)QueueHudTooltip(anchor,shipLogFilterNames[hoveredFilter]);
                else DrawHudTooltip(anchor,shipLogFilterNames[hoveredFilter]);
            }
            if(e.type==EventType.ScrollWheel&&panel.Contains(e.mousePosition))e.Use();
        }
        private void ScanSelectedCargo()
        {
            if(!moduleStates.TryGetValue("cargo_scanner",out var scanner)||!ModuleConditions("cargo_scanner",scanner)||!ModuleTargetInRange("cargo_scanner"))return;
            ReportCargoScan(selectedNpc);
        }
        private void ReportCargoScan(WorldTraffic.Npc npc)
        {
            if(npc==null)return;
            worldTraffic?.Retain(npc,WorldTraffic.PersistenceReason.CargoScan,900f);
            var message=new System.Text.StringBuilder("Cargo scan: "+npc.Definition.displayName+"-class.");
            bool any=false;
            for(int i=0;i<CommodityMarket.Names.Length;i++)
            {
                int quantity=npc.Cargo.Quantity((WorldTraffic.Commodity)i);
                if(quantity<=0)continue;
                any=true;message.Append("\n"+CommodityMarket.Names[i]+": "+quantity.ToString("N0")+" units");
            }
            if(!any)message.Append("\nCargo hold empty.");
            Log(ShipLog.Category.Intelligence,message.ToString());
        }
    }
}
