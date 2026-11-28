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
            public readonly string Message;
            public Entry(double time,Category kind,string message){Time=time;Kind=kind;Message=message;}
        }
        private readonly List<Entry> entries=new List<Entry>();
        public IReadOnlyList<Entry> Entries=>entries;
        public int Revision {get;private set;}
        public void Add(double time,Category kind,string message)
        {
            if(entries.Count>=500)entries.RemoveAt(0);
            entries.Add(new Entry(time,kind,message));Revision++;
        }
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
            if(UnifiedFlight)return HudSection(0);
            float w=Mathf.Min(shipLogSize.x,Screen.width),h=shipLogMinimized?34:Mathf.Min(shipLogSize.y,Screen.height);
            return FloatingRect(shipLogPosition,new Rect(14,Mathf.Max(0,Screen.height-286-h),w,h));
        }
        private bool OverShipLog(Vector2 point)=>galaxyStarted&&WindowVisible(6)&&(shipLogResizing||draggingPanel==6||ShipLogRect().Contains(point));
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
        private void DrawShipLog()
        {
            Rect panel=DragPanel(ShipLogRect(),6,ref shipLogPosition,70);
            DrawOpaqueDockingBackground(panel);GUI.Box(panel,"SHIP LOG");DrawCollapseButton(panel,6);
            if(GUI.Button(new Rect(panel.xMax-64,panel.y+5,27,24),shipLogMinimized?"+":"-"))
            {shipLogPosition=panel.position;shipLogMinimized=!shipLogMinimized;}
            Event e=Event.current;
            if(!shipLogMinimized)
            {
                Rect grip=new Rect(panel.xMax-20,panel.yMax-20,20,20);
                GUI.Label(grip,"//");
                if(e.type==EventType.MouseDown&&e.button==0&&grip.Contains(e.mousePosition))
                {shipLogResizing=true;shipLogResizeStart=e.mousePosition;shipLogResizeSize=panel.size;shipLogPosition=panel.position;e.Use();}
                if(shipLogResizing&&e.type==EventType.MouseDrag)
                {
                    Vector2 size=shipLogResizeSize+e.mousePosition-shipLogResizeStart;
                    shipLogSize=new Vector2(Mathf.Clamp(size.x,Mathf.Min(280,Screen.width),Screen.width),Mathf.Clamp(size.y,Mathf.Min(134,Screen.height),Screen.height));e.Use();
                }
                if(shipLogResizing&&e.type==EventType.MouseUp){shipLogResizing=false;e.Use();}
                bool filtersChanged=false;
                for(int i=0;i<shipLogFilters.Length;i++)
                {
                    var kind=(ShipLog.Category)i;
                    Color old=GUI.contentColor;
                    GUI.contentColor=shipLogFilters[i]?LogColor(kind):new Color(.38f,.40f,.43f);
                    bool enabled=GUI.Toggle(new Rect(panel.x+7+i*24,panel.y+30,22,22),shipLogFilters[i],new GUIContent(shipLogFilterNames[i].Substring(0,1),shipLogFilterNames[i]),"Button");
                    GUI.contentColor=old;
                    if(enabled!=shipLogFilters[i]){shipLogFilters[i]=enabled;filtersChanged=true;}
                }
                if(filtersChanged)shipLogRevision=-1;
                Rect view=new Rect(panel.x+7,panel.y+56,panel.width-14,Mathf.Max(1,panel.height-77));
                DrawReadoutInset(view);
                float width=Mathf.Max(1,view.width-20);
                var style=new GUIStyle(GUI.skin.label){fontSize=11,wordWrap=true,richText=false};
                var timeStyle=new GUIStyle(style);timeStyle.normal.textColor=new Color(.55f,.60f,.66f);
                var communicationStyle=new GUIStyle(style){fontStyle=FontStyle.Italic};
                float total=0;
                foreach(var entry in shipLog.Entries)
                {
                    if(!shipLogFilters[(int)entry.Kind])continue;
                    var entryStyle=entry.Kind==ShipLog.Category.Communications?communicationStyle:style;
                    total+=Mathf.Max(18,entryStyle.CalcHeight(new GUIContent(entry.Message),Mathf.Max(1,width-70)));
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
                    float h=Mathf.Max(18,entryStyle.CalcHeight(new GUIContent(entry.Message),Mathf.Max(1,width-70)));
                    GUI.Label(new Rect(0,y,68,h),string.Format("{0:00}:{1:00}:{2:00}",t/3600,t/60%60,t%60),timeStyle);
                    entryStyle.normal.textColor=LogColor(entry.Kind);
                    GUI.Label(new Rect(70,y,width-70,h),entry.Message,entryStyle);y+=h;
                }
                GUI.EndScrollView();
                if(Mathf.Abs(before-shipLogScroll.y)>.1f)shipLogFollow=shipLogScroll.y>=bottom-3;
                if(GUI.Button(new Rect(panel.x+7,panel.yMax-20,75,19),"Latest")){shipLogFollow=true;shipLogScroll.y=bottom;}
            }
            if((e.isMouse||e.type==EventType.ScrollWheel)&&panel.Contains(e.mousePosition))e.Use();
        }
        private void ScanSelectedCargo()
        {
            if(selectedNpc==null)return;
            var npc=selectedNpc;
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
