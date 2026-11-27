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
        private bool WindowVisible(int id)=>WindowEligible(id)&&!hiddenWindows.Contains(id);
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
            float w=Mathf.Min(650,Screen.width),h=Screen.width<650?86:58;
            return FloatingRect(windowBarPosition,new Rect(14,Screen.height-h-4,w,h));
        }
        private void DrawWindowBar()
        {
            Rect p=WindowBarRect();
            Event e=Event.current;
            if(e.type==EventType.MouseDown&&e.button==0&&new Rect(p.x+100,p.y,Mathf.Max(0,p.width-200),21).Contains(e.mousePosition))
            {draggingPanel=8;panelDragOffset=e.mousePosition-p.position;e.Use();}
            if(draggingPanel==8&&e.type==EventType.MouseDrag){windowBarPosition=e.mousePosition-panelDragOffset;p=WindowBarRect();windowBarPosition=p.position;e.Use();}
            if(draggingPanel==8&&e.type==EventType.MouseUp){draggingPanel=0;e.Use();}
            DrawOpaqueDockingBackground(p);GUI.Box(p,"WINDOW BAR");
            string[] names={"Starmap","Sensors","Selected","Cargo","Ship Log","Station"};
            float w=(p.width-16)/6;
            int[] ids={1,2,3,4,6,7};
            for(int i=0;i<ids.Length;i++)
            {
                int id=ids[i];bool old=GUI.enabled;GUI.enabled=old&&WindowEligible(id);
                if(GUI.Button(new Rect(p.x+8+i*w,p.y+23,w-3,23),names[i]))
                {hiddenWindows.Remove(id);RaiseWindow(id);}
                GUI.enabled=old;
            }
            // Small global controls occupy the title row, outside the drag region.
            if(GUI.Button(new Rect(p.x+5,p.y+2,90,19),"Collapse All"))
                foreach(int id in windowOrder)if(WindowEligible(id))CollapseWindow(id);
            if(GUI.Button(new Rect(p.xMax-95,p.y+2,90,19),"Show All"))
                foreach(int id in windowOrder)if(WindowEligible(id)){hiddenWindows.Remove(id);CompactWindow(id);}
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
