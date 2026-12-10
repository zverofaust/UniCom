using System;
using System.Collections.Generic;
using UnityEngine;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private readonly List<int> windowOrder=CreateWindowOrder();
        private int activeWindowInput,windowCapture=-1;
        private EventType windowEventType;
        private bool routingPointer;
        private static List<int> CreateWindowOrder()
        {
            var order=new List<int>{1,2,3,4,6,7,9,10,13};
            for(int panel=0;panel<HudPanelCount;panel++)order.Add(HudWindowBase+panel);
            order.Add(ReceiverMapWindow);order.Add(CargoTransferWindow);
            return order;
        }
        private static bool IsHudWindow(int id)=>id>=HudWindowBase&&id<HudWindowBase+HudPanelCount;
        private bool WindowEligible(int id)
        {
            if(IsHudWindow(id))return HudWindowEligible(id-HudWindowBase);
            if(id==13)return PlayerStatusCardVisible;
            if(id==ReceiverMapWindow)return receiverMapOpen&&!sensorExpanded&&!starmapExpanded;
            if(id==CargoTransferWindow)return UnifiedFlight&&CargoTransferOpen;
            if(UnifiedFlight)return false;
            if(sensorExpanded||starmapExpanded)return id==1&&starmapExpanded||id==2&&sensorExpanded;
            if(IsDocked)return id==7;
            switch(id){case 3:return HasSelectedObject;case 4:return CargoInventoryVisible;case 7:return IsDocked;case 10:return !IsDocked;default:return true;}
        }
        private bool WindowVisible(int id)=>WindowEligible(id);
        private Rect WindowRect(int id)
        {
            if(IsHudWindow(id))return HudPanelRect(id-HudWindowBase);
            switch(id){case ReceiverMapWindow:return ReceiverMapRect();case CargoTransferWindow:return CargoTransferRect();case 13:return PlayerStatusPortraitRect();case 1:return StarmapPanelRect();case 2:return SensorPanelRect();case 3:return SelectedObjectPanelRect();case 4:return CargoInventoryRect();case 6:return ShipLogRect();case 7:return DockingWindowRect();case 9:return NavigationWindowRect();case 10:return WeaponPanelRect();default:return new Rect(-100,-100,0,0);}
        }
        private void RaiseWindow(int id){if(windowOrder.Remove(id))windowOrder.Add(id);}
        private void DrawManagedWindow(int id)
        {
            if(IsHudWindow(id))
            {
                DrawHudPanel(id-HudWindowBase);
                return;
            }
            switch(id){case ReceiverMapWindow:DrawReceiverMapWindow();break;case CargoTransferWindow:DrawCargoTransferWindow();break;case 13:DrawPlayerStatusCard();break;case 1:DrawStarmapWindow();break;case 2:DrawSensorWindow();break;case 3:DrawFloatingSelectedObject();break;case 4:DrawCargoInventory();break;case 6:DrawShipLog();break;case 7:DrawDockingWindow();break;case 9:DrawNavigationWindow();break;case 10:DrawDirectionalCombat();break;}
        }
        private void BeginWindowInput()
        {
            Event e=Event.current;windowEventType=e.type;
            routingPointer=e.isMouse||e.type==EventType.ScrollWheel;
            activeWindowInput=0;
            if(!routingPointer)return;
            // Holding CTRL in flight gives weapon aiming priority: no window sees the pointer.
            if(UnifiedFlight&&!IsDocked&&DirectionalManual&&windowCapture<0){activeWindowInput=0;return;}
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
