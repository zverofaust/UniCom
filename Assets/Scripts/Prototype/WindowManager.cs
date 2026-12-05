using System;
using System.Collections.Generic;
using UnityEngine;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private readonly List<int> windowOrder=new List<int>{1,2,3,4,6,7,9,10,13,12,ReceiverMapWindow};
        private int activeWindowInput,windowCapture=-1;
        private EventType windowEventType;
        private bool routingPointer;
        private bool WindowEligible(int id)
        {
            if(id==13)return PlayerStatusCardVisible;
            if(id==12)return shipInfoOpen&&UnifiedFlight;
            if(id==ReceiverMapWindow)return receiverMapOpen&&!sensorExpanded&&!starmapExpanded;
            if(UnifiedFlight)return false;
            if(sensorExpanded||starmapExpanded)return id==1&&starmapExpanded||id==2&&sensorExpanded;
            if(IsDocked)return id==7;
            switch(id){case 3:return HasSelectedObject;case 4:return CargoInventoryVisible;case 7:return IsDocked;case 10:return !IsDocked;default:return true;}
        }
        private bool WindowVisible(int id)=>WindowEligible(id);
        private Rect WindowRect(int id)
        {
            switch(id){case ReceiverMapWindow:return ReceiverMapRect();case 13:return PlayerStatusCardRect();case 12:return ShipInfoRect();case 11:return UnifiedHudRect();case 1:return StarmapPanelRect();case 2:return SensorPanelRect();case 3:return SelectedObjectPanelRect();case 4:return CargoInventoryRect();case 6:return ShipLogRect();case 7:return DockingWindowRect();case 9:return NavigationWindowRect();case 10:return WeaponPanelRect();default:return WindowBarRect();}
        }
        private void RaiseWindow(int id){if(windowOrder.Remove(id))windowOrder.Add(id);}
        private void DrawManagedWindow(int id)
        {
            switch(id){case ReceiverMapWindow:DrawReceiverMapWindow();break;case 13:DrawPlayerStatusCard();break;case 12:DrawShipInfo();break;case 1:DrawStarmapWindow();break;case 2:DrawSensorWindow();break;case 3:DrawFloatingSelectedObject();break;case 4:DrawCargoInventory();break;case 6:DrawShipLog();break;case 7:DrawDockingWindow();break;case 9:DrawNavigationWindow();break;case 10:DrawDirectionalCombat();break;}
        }
        private Rect WindowBarRect()
        {
            if(UnifiedFlight)return UnifiedHudRect();
            return new Rect(-100,-100,0,0);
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
            else if(PlayerStatusContains(e.mousePosition))activeWindowInput=13;
            else
            {
                for(int i=windowOrder.Count-1;i>=0;i--)
                {
                    int id=windowOrder[i];
                    if(WindowVisible(id)&&WindowRect(id).Contains(e.mousePosition)){activeWindowInput=id;break;}
                }
                if(activeWindowInput==0&&UnifiedFlight&&(UnifiedHudRect().Contains(e.mousePosition)||HudEditTab().Contains(e.mousePosition)||(hudEditing&&HudInputRect().Contains(e.mousePosition))))activeWindowInput=11;
            }
            if(e.type==EventType.MouseDown)
            {windowCapture=activeWindowInput;if(activeWindowInput!=13)RaiseWindow(activeWindowInput);}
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
