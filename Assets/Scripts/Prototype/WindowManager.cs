using System;
using System.Collections.Generic;
using UnityEngine;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private readonly List<int> windowOrder=new List<int>{1,2,3,4,6,7,9,10,12};
        private readonly HashSet<int> hiddenWindows=new HashSet<int>();
        private Vector2? windowBarPosition;
        private int activeWindowInput,windowCapture=-1;
        private EventType windowEventType;
        private bool routingPointer;
        private bool WindowEligible(int id)
        {
            if(id==12)return shipInfoOpen&&UnifiedFlight;
            if(UnifiedFlight)return false;
            if(sensorExpanded||starmapExpanded)return id==1&&starmapExpanded||id==2&&sensorExpanded;
            if(IsDocked)return id==7;
            switch(id){case 3:return HasSelectedObject;case 4:return CargoInventoryVisible;case 7:return IsDocked;case 10:return !IsDocked;default:return true;}
        }
        private static bool CanCollapseWindow(int id)=>id==1||id==2||id==4||id==6||id==9||id==10;
        private bool WindowVisible(int id)=>WindowEligible(id)&&(!CanCollapseWindow(id)||!hiddenWindows.Contains(id));
        private Rect WindowRect(int id)
        {
            switch(id){case 12:return ShipInfoRect();case 11:return UnifiedHudRect();case 1:return StarmapPanelRect();case 2:return SensorPanelRect();case 3:return SelectedObjectPanelRect();case 4:return CargoInventoryRect();case 6:return ShipLogRect();case 7:return DockingWindowRect();case 9:return NavigationWindowRect();case 10:return DroneCombatRect();default:return WindowBarRect();}
        }
        private void RaiseWindow(int id){if(windowOrder.Remove(id))windowOrder.Add(id);}
        private bool restoreExpandedStarmap,restoreExpandedSensors;
        private void CollapseWindow(int id)
        {
            if(!CanCollapseWindow(id)||!hiddenWindows.Add(id))return;
            if(id==1){restoreExpandedStarmap=starmapExpanded;starmapExpanded=false;starmapPointerDown=false;starmapDragging=false;}
            if(id==2){restoreExpandedSensors=sensorExpanded;sensorExpanded=false;sensorPointerDown=false;sensorDragging=false;}
        }
        private void RestoreWindow(int id)
        {
            if(!hiddenWindows.Remove(id))return;
            if(id==1&&restoreExpandedStarmap){starmapExpanded=true;sensorExpanded=false;restoreExpandedStarmap=false;}
            if(id==2&&restoreExpandedSensors){sensorExpanded=true;starmapExpanded=false;restoreExpandedSensors=false;}
        }
        private Texture2D[] windowBarIcons;
        private void EnsureWindowBarIcons()
        {
            if(windowBarIcons!=null)return;
            windowBarIcons=new Texture2D[7];
            for(int i=0;i<7;i++)
            {
                const int size=64;
                var tex=new Texture2D(size,size,TextureFormat.RGBA32,false);
                tex.name="WindowBarIcon"+i;tex.hideFlags=HideFlags.HideAndDontSave;
                tex.filterMode=FilterMode.Bilinear;tex.wrapMode=TextureWrapMode.Clamp;
                var pixels=new Color32[size*size];
                for(int y=0;y<size;y++)for(int x=0;x<size;x++)
                {
                    Vector2 p=new Vector2((x+.5f)*24/size,24-(y+.5f)*24/size);
                    float d=100;
                    void Line(float ax,float ay,float bx,float by)
                    {
                        Vector2 a=new Vector2(ax,ay),v=new Vector2(bx-ax,by-ay);
                        d=Mathf.Min(d,(p-a-v*Mathf.Clamp01(Vector2.Dot(p-a,v)/Mathf.Max(.001f,v.sqrMagnitude))).magnitude);
                    }
                    void Circle(float cx,float cy,float r){d=Mathf.Min(d,Mathf.Abs(Vector2.Distance(p,new Vector2(cx,cy))-r));}
                    void Box(float x0,float y0,float x1,float y1){Line(x0,y0,x1,y0);Line(x1,y0,x1,y1);Line(x1,y1,x0,y1);Line(x0,y1,x0,y0);}
                    switch(i)
                    {
                        case 0:
                            Box(9,3,15,8);Box(3,16,9,21);Box(15,16,21,21);
                            Line(12,8,12,12);Line(6,12,18,12);Line(6,12,6,16);Line(18,12,18,16);break;
                        case 1:
                            Circle(12,12,9);Circle(12,12,5);Line(12,12,19,5);
                            d=Mathf.Min(d,Mathf.Max(0,Vector2.Distance(p,new Vector2(12,12))-.65f));
                            d=Mathf.Min(d,Mathf.Max(0,Vector2.Distance(p,new Vector2(7,9))-.65f));break;
                        case 2:
                            Line(3,7,12,2);Line(12,2,21,7);Line(21,7,21,17);Line(21,17,12,22);Line(12,22,3,17);Line(3,17,3,7);
                            Line(3,7,12,12);Line(12,12,21,7);Line(12,12,12,22);Line(7.5f,4.5f,16.5f,9.5f);break;
                        case 3:
                            for(int j=0;j<3;j++){float yy=5+j*7;Line(4,yy,5,yy);Line(9,yy,20,yy);}break;
                        case 4:Line(5,5,12,12);Line(12,12,19,5);Line(5,12,12,19);Line(12,19,19,12);break;
                        case 6:Line(12,2,21,21);Line(21,21,12,16);Line(12,16,3,21);Line(3,21,12,2);Line(12,2,12,16);break;
                        case 5:Line(5,12,12,5);Line(12,5,19,12);Line(5,19,12,12);Line(12,12,19,19);break;
                    }
                    pixels[y*size+x]=new Color32(166,194,214,(byte)Mathf.RoundToInt(255*Mathf.Clamp01((1.05f-d)*3)));
                }
                tex.SetPixels32(pixels);tex.Apply(false,true);windowBarIcons[i]=tex;
            }
        }
        private void DrawCollapseButton(Rect rect,int id){}
        private void DrawManagedWindow(int id)
        {
            switch(id){case 12:DrawShipInfo();break;case 1:DrawStarmapWindow();break;case 2:DrawSensorWindow();break;case 3:DrawFloatingSelectedObject();break;case 4:DrawCargoInventory();break;case 6:DrawShipLog();break;case 7:DrawDockingWindow();break;case 9:DrawNavigationWindow();break;case 10:DrawDroneCombat();break;}
        }
        private Rect WindowBarRect()
        {
            if(UnifiedFlight)return UnifiedHudRect();
            return new Rect(-100,-100,0,0);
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
            string[] names={"Starmap","Sensors","Ship Cargo","Ship Log","Navigation","Combat","Collapse All","Show All"};
            EnsureWindowBarIcons();
            int[] ids={1,2,4,6,9,10};
            string tooltip=null;
            for(int i=0;i<names.Length;i++)
            {
                Rect button=new Rect(p.x+19+i*28,p.y+4,23,23);
                bool old=GUI.enabled;
                GUI.enabled=old&&(i>=6||WindowEligible(ids[i]));
                if(GUI.Button(button,new GUIContent("",names[i])))
                {
                    if(i<6){RestoreWindow(ids[i]);RaiseWindow(ids[i]);}
                    else if(i==6){foreach(int id in ids)if(WindowEligible(id))CollapseWindow(id);}
                    else {foreach(int id in ids)if(WindowEligible(id))RestoreWindow(id);}
                }
                if(e.type==EventType.Repaint)GUI.DrawTexture(new Rect(button.x+3,button.y+3,17,17),windowBarIcons[i==4?6:i==5?4:i>=6?i-2:i]);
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
            else if(WindowVisible(12)&&ShipInfoRect().Contains(e.mousePosition))activeWindowInput=12;
            else if(UnifiedFlight&&UnifiedHudRect().Contains(e.mousePosition))activeWindowInput=11;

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
