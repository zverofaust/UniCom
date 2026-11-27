using System;
using System.Collections.Generic;
using UnityEngine;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private readonly List<int> windowOrder=new List<int>{1,2,3,4,6,7};
        private readonly HashSet<int> hiddenWindows=new HashSet<int>();
        private Vector2? windowBarPosition;
        private int activeWindowInput,windowCapture=-1;
        private EventType windowEventType;
        private bool routingPointer;
        private bool WindowEligible(int id)
        {
            switch(id){case 3:return HasSelectedObject;case 4:return CargoInventoryVisible;case 7:return IsDocked;default:return true;}
        }
        private static bool CanCollapseWindow(int id)=>id==1||id==2||id==4||id==6;
        private bool WindowVisible(int id)=>WindowEligible(id)&&(!CanCollapseWindow(id)||!hiddenWindows.Contains(id));
        private Rect WindowRect(int id)
        {
            switch(id){case 1:return StarmapPanelRect();case 2:return SensorPanelRect();case 3:return SelectedObjectPanelRect();case 4:return CargoInventoryRect();case 6:return ShipLogRect();case 7:return DockingWindowRect();default:return WindowBarRect();}
        }
        private void RaiseWindow(int id){if(windowOrder.Remove(id))windowOrder.Add(id);}
        private void CompactWindow(int id)
        {
            switch(id)
            {
                case 1:starmapExpanded=false;starmapPointerDown=false;starmapDragging=false;break;
                case 2:sensorExpanded=false;sensorPointerDown=false;sensorDragging=false;break;
                case 3:selectedObjectMinimized=true;break;
                case 4:cargoInventoryMinimized=true;break;
                case 6:shipLogMinimized=true;break;
                case 7:if(transactionOrder==null&&shipPurchase==null)dockingWindowMinimized=true;break;
            }
        }
        private void CollapseWindow(int id)
        {
            if(!CanCollapseWindow(id))return;
            hiddenWindows.Add(id);
            if(id==1||id==2)CompactWindow(id);
        }
        private void DrawCollapseButton(Rect rect,int id)
        {
            if(GUI.Button(new Rect(rect.xMax-34,rect.y+5,27,24),"."))CollapseWindow(id);
        }
        private void DrawManagedWindow(int id)
        {
            switch(id){case 1:DrawStarmapWindow();break;case 2:DrawSensorWindow();break;case 3:DrawFloatingSelectedObject();break;case 4:DrawCargoInventory();break;case 6:DrawShipLog();break;case 7:DrawDockingWindow();break;}
        }
        private Rect WindowBarRect()
        {
            return FloatingRect(windowBarPosition,new Rect(14,Screen.height-35,190,31));
        }
        private void DrawWindowBar()
        {
            Rect p=WindowBarRect();
            Event e=Event.current;
            Rect grip=new Rect(p.x+2,p.y+3,15,25);
            if(e.type==EventType.MouseDown&&e.button==0&&grip.Contains(e.mousePosition))
            {draggingPanel=8;panelDragOffset=e.mousePosition-p.position;e.Use();}
            if(draggingPanel==8&&e.type==EventType.MouseDrag){windowBarPosition=e.mousePosition-panelDragOffset;p=WindowBarRect();windowBarPosition=p.position;e.Use();}
            if(draggingPanel==8&&e.type==EventType.MouseUp){draggingPanel=0;e.Use();}
            DrawOpaqueDockingBackground(p);GUI.Box(p,GUIContent.none);
            GUI.Label(new Rect(p.x+3,p.y+3,15,25),"::");
            string[] names={"Starmap","Sensors","Cargo Inventory","Ship Log","Collapse All","Show All"};
            string[] labels={"S","S","C","L","v","^"};
            int[] ids={1,2,4,6};
            string tooltip=null;
            for(int i=0;i<labels.Length;i++)
            {
                Rect button=new Rect(p.x+19+i*28,p.y+4,23,23);
                bool old=GUI.enabled;
                GUI.enabled=old&&(i>=4||WindowEligible(ids[i]));
                if(GUI.Button(button,new GUIContent(labels[i],names[i])))
                {
                    if(i<4){hiddenWindows.Remove(ids[i]);RaiseWindow(ids[i]);}
                    else if(i==4){foreach(int id in ids)if(WindowEligible(id))CollapseWindow(id);}
                    else {foreach(int id in ids)if(WindowEligible(id)){hiddenWindows.Remove(id);CompactWindow(id);}}
                }
                GUI.enabled=old;
                if(button.Contains(e.mousePosition))tooltip=names[i];
            }
            if(tooltip!=null&&e.type==EventType.Repaint)
            {
                var style=new GUIStyle(GUI.skin.box){alignment=TextAnchor.MiddleCenter};
                float w=style.CalcSize(new GUIContent(tooltip)).x+12;
                Rect tip=new Rect(Mathf.Clamp(e.mousePosition.x-w*.5f,0,Mathf.Max(0,Screen.width-w)),p.y>=26?p.y-26:p.yMax+3,w,23);
                DrawOpaqueDockingBackground(tip);GUI.Box(tip,tooltip,style);
            }
        }
        private void BeginWindowInput()
        {
            Event e=Event.current;windowEventType=e.type;
            routingPointer=e.isMouse||e.type==EventType.ScrollWheel;
            activeWindowInput=0;
            if(!routingPointer)return;
            if(windowCapture>=0&&(e.type==EventType.MouseDrag||e.type==EventType.MouseUp))
            {activeWindowInput=windowCapture;return;}
            if(OverGlobalDevtools(e.mousePosition))activeWindowInput=5;
            else if(WindowBarRect().Contains(e.mousePosition))activeWindowInput=8;
            else for(int i=windowOrder.Count-1;i>=0;i--)
            {
                int id=windowOrder[i];
                if(WindowVisible(id)&&WindowRect(id).Contains(e.mousePosition)){activeWindowInput=id;break;}
            }
            if(e.type==EventType.MouseDown)
            {windowCapture=activeWindowInput;RaiseWindow(activeWindowInput);}
        }
        private void DrawRouted(int id,Action draw)
        {
            Event e=Event.current;
            if(!routingPointer){draw();return;}
            // Preserve control allocation and rendering while withholding pointer events.
            e.type=id==activeWindowInput?windowEventType:EventType.Ignore;
            draw();
            e.type=windowEventType;
        }
        private void EndWindowInput()
        {
            if(!routingPointer)return;
            if(windowEventType==EventType.MouseUp)windowCapture=-1;
            if(activeWindowInput!=0)Event.current.Use();
        }
    }
}
