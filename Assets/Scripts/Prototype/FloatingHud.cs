using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace UniCom.Prototype
{
    // The flight HUD: independent floating panels, the window launcher, the location strip,
    // Player Info. Every panel can be dragged and resized at any time. Panel contents are drawn by their own files.
    public sealed partial class SpaceMovementPrototype
    {
        // Panel numbers. Each panel is window HudWindowBase + number in the window manager.
        private const int HudLog=0;
        private const int HudReactor=1;
        private const int HudSensor=2;
        private const int HudWeapons=3;
        private const int HudSelection=4;
        private const int HudCargo=5;
        private const int HudModules=6;
        private const int HudIntegrity=7;
        private const int HudStarmap=8;
        private const int HudJournal=9;
        private const int HudShipInfo=10;
        private const int HudPlayerInfo=11;
        private const int HudLocation=12;
        private const int HudLauncher=13;
        private const int HudPanelCount=14;
        private const int HudWindowBase=20;

        private static readonly string[] HudPanelNames={"Log","Reactor","Sensor","Weapons","Selected Object","Cargo","Modules","Shields / Hull","Starmap","Missions","Ship Info","Player Info","Location","Windows"};
        // The default bottom row, left to right, with each panel's share of the width.
        private static readonly int[] HudRowPanels={HudLog,HudReactor,HudIntegrity,HudSensor,HudSelection,HudWeapons,HudModules};
        private static readonly float[] HudRowWeights={.1955f,.106f,.025f,.165f,.105f,.105f,.21f};

        private const float HudTitleHeight=23f;
        private const float HudResizeStrip=12f;
        private const float HudGripSize=14f;
        private const float LauncherSlot=30f;
        private const float LauncherGap=3f;
        private const float LauncherPadding=5f;
        private const int LauncherColumns=2;
        private const int LauncherRows=8;
        private const string HudPrefsKey="UniCom.HudPanels.v3";

        private static readonly string[] LauncherLetters={"S","J","C","I"};
        private static readonly string[] LauncherTips={"Starmap","Missions","Cargo","Ship Info"};
        private static readonly int[] LauncherPanels={HudStarmap,HudJournal,HudCargo,HudShipInfo};

        // Positions the player has changed, as fractions of the screen. Others use the default.
        private Dictionary<int,Rect> hudPlaced;
        private readonly bool[] hudPanelOpen=new bool[HudPanelCount];
        private int hudDragPanel=-1;
        private bool hudDragResizes;
        private Vector2 hudDragStart;
        private Rect hudDragOrigin;

        private float HudHeight=>Mathf.Min(228f,Screen.height*.32f*228f/250f);

        private static bool HudPanelLaunched(int panel)=>panel==HudStarmap||panel==HudJournal||panel==HudCargo||panel==HudShipInfo||panel==HudPlayerInfo;
        private static bool HudPanelResizable(int panel)=>panel!=HudLocation&&panel!=HudLauncher;

        private bool HudWindowEligible(int panel)
        {
            if(panel==HudPlayerInfo)return PlayerStatusCardVisible&&hudPanelOpen[panel];
            if(!UnifiedFlight)return false;
            if(!HudPanelLaunched(panel))return true;
            return hudPanelOpen[panel]&&(panel!=HudCargo||CargoInventoryVisible);
        }

        private void SetHudPanelOpen(int panel,bool open)
        {
            hudPanelOpen[panel]=open;
            if(open)RaiseWindow(HudWindowBase+panel);
            if(!open&&hudDragPanel==panel)hudDragPanel=-1;
        }

        private float PlayerInfoPortraitSide=>PlayerStatusPortraitRect().width*1.5f;

        // Resizable HUD panels keep a border strip below their contents for the resize corner.
        private Vector2 HudPanelMinimum(int panel)
        {
            Vector2 minimum=BaseHudMinimum(panel);
            if(!HudPanelLaunched(panel)&&HudPanelResizable(panel))minimum.y+=HudResizeStrip;
            return minimum;
        }

        private Vector2 BaseHudMinimum(int panel)
        {
            switch(panel)
            {
                case HudLog:return new Vector2(200,100);
                case HudReactor:return new Vector2(100,150);
                case HudSensor:return new Vector2(140,160);
                case HudWeapons:return new Vector2(110,140);
                case HudSelection:return new Vector2(150,170);
                case HudModules:return new Vector2(240,170);
                case HudIntegrity:return new Vector2(30,90);
                case HudStarmap:return new Vector2(220,230);
                case HudJournal:return new Vector2(240,180);
                case HudCargo:return new Vector2(210,220);
                case HudShipInfo:return new Vector2(440,240);
                case HudPlayerInfo:return new Vector2(PlayerInfoPortraitSide+200,PlayerInfoPortraitSide+HudTitleHeight+HudResizeStrip+4);
                default:return new Vector2(1,1);
            }
        }

        private Rect DefaultHudRect(int panel)
        {
            float width=Screen.width,height=Screen.height,top=PlayerStatusPortraitRect().yMax+8f;
            int slot=System.Array.IndexOf(HudRowPanels,panel);
            if(slot>=0)
            {
                float total=0,before=0;
                for(int i=0;i<HudRowWeights.Length;i++)
                {
                    total+=HudRowWeights[i];
                    if(i<slot)before+=HudRowWeights[i];
                }
                return new Rect(width*before/total+2,height-HudHeight,width*HudRowWeights[slot]/total-4,HudHeight-2);
            }
            switch(panel)
            {
                case HudStarmap:return new Rect(48,top,300,320);
                case HudJournal:return new Rect(356,top,340,340);
                case HudCargo:return new Rect(width-340,top,240,300);
                case HudShipInfo:return new Rect((width-650)*.5f,PlayerStatusFullInset+8,650,Mathf.Min(650,height-HudHeight-PlayerStatusFullInset-16));
                case HudPlayerInfo:
                    Vector2 size=HudPanelMinimum(HudPlayerInfo);
                    return new Rect(8,top,size.x+30,size.y);
                case HudLocation:return PlayerLocationRect();
                default:return new Rect(width-LauncherSize.x-8,height*.28f,LauncherSize.x,LauncherSize.y);
            }
        }

        private static Vector2 LauncherSize=>new Vector2(
            LauncherColumns*LauncherSlot+(LauncherColumns-1)*LauncherGap+2*LauncherPadding,
            LauncherRows*LauncherSlot+(LauncherRows-1)*LauncherGap+2*LauncherPadding);

        // Keeps a panel on screen and clear of the portrait.
        private Rect FitHudRect(int panel,Rect area)
        {
            Vector2 minimum=HudPanelMinimum(panel);
            if(HudPanelResizable(panel))
            {
                area.width=Mathf.Min(Screen.width,Mathf.Max(minimum.x,area.width));
                area.height=Mathf.Min(Screen.height,Mathf.Max(minimum.y,area.height));
            }
            area.x=Mathf.Clamp(area.x,0,Mathf.Max(0,Screen.width-area.width));
            area.y=Mathf.Clamp(area.y,0,Mathf.Max(0,Screen.height-area.height));
            Rect portrait=PlayerStatusPortraitRect();
            if(area.x<portrait.xMax&&area.y<portrait.yMax)area.y=Mathf.Min(portrait.yMax,Mathf.Max(0,Screen.height-area.height));
            return area;
        }

        private Rect HudPanelRect(int panel)
        {
            EnsureHudLayout();
            Rect area=DefaultHudRect(panel);
            if(hudPlaced.TryGetValue(panel,out Rect placed))
            {
                area.x=placed.x*Screen.width;
                area.y=placed.y*Screen.height;
                if(HudPanelResizable(panel))
                {
                    area.width=placed.width*Screen.width;
                    area.height=placed.height*Screen.height;
                }
            }
            return FitHudRect(panel,area);
        }

        private void PlaceHudPanel(int panel,Rect area)
        {
            area=FitHudRect(panel,area);
            float width=Mathf.Max(1,Screen.width),height=Mathf.Max(1,Screen.height);
            hudPlaced[panel]=new Rect(area.x/width,area.y/height,area.width/width,area.height/height);
        }

        // The part of a panel its contents are drawn in, inside a border with room for the resize corner.
        private Rect HudSection(int panel)
        {
            Rect p=HudPanelRect(panel);
            float top=HudPanelLaunched(panel)||panel==HudSensor?HudTitleHeight:2f;
            float bottom=HudPanelResizable(panel)?HudResizeStrip:2f;
            return new Rect(p.x+2,p.y+top,p.width-4,Mathf.Max(1,p.height-top-bottom));
        }        private Rect CompactSelectedRect()=>HudSection(HudSelection);

        private void EnsureHudLayout()
        {
            if(hudPlaced!=null)return;
            hudPlaced=new Dictionary<int,Rect>();
            foreach(string entry in PlayerPrefs.GetString(HudPrefsKey,"").Split(';'))
            {
                string[] parts=entry.Split(',');
                if(parts.Length!=5||!int.TryParse(parts[0],out int panel)||panel<0||panel>=HudPanelCount)continue;
                var values=new float[4];
                bool valid=true;
                for(int i=0;i<4;i++)
                    valid&=float.TryParse(parts[i+1],NumberStyles.Float,CultureInfo.InvariantCulture,out values[i])&&!float.IsNaN(values[i])&&!float.IsInfinity(values[i]);
                if(valid)hudPlaced[panel]=new Rect(values[0],values[1],values[2],values[3]);
            }
        }

        private void SaveHudLayout()
        {
            var entries=new List<string>();
            foreach(var pair in hudPlaced)
            {
                Rect r=pair.Value;
                entries.Add(string.Format(CultureInfo.InvariantCulture,"{0},{1:R},{2:R},{3:R},{4:R}",pair.Key,r.x,r.y,r.width,r.height));
            }
            PlayerPrefs.SetString(HudPrefsKey,string.Join(";",entries));
            PlayerPrefs.Save();
        }

        private static Rect HudResizeGrip(Rect panel)=>new Rect(panel.xMax-HudGripSize,panel.yMax-HudGripSize,HudGripSize,HudGripSize);

        // Carries on a move or resize that started in this panel.
        private void ContinueHudDrag(int panel)
        {
            Event e=Event.current;
            if(hudDragPanel!=panel)return;
            if(e.type==EventType.MouseDrag)
            {
                Vector2 delta=e.mousePosition-hudDragStart;
                Rect moved=hudDragOrigin;
                if(hudDragResizes)
                {
                    moved.width=Mathf.Min(moved.width+delta.x,Screen.width-moved.x);
                    moved.height=Mathf.Min(moved.height+delta.y,Screen.height-moved.y);
                }
                else moved.position+=delta;
                PlaceHudPanel(panel,moved);
                e.Use();
            }
            else if(e.type==EventType.MouseUp)
            {
                hudDragPanel=-1;
                SaveHudLayout();
                e.Use();
            }
        }

        // A press that nothing in the panel used starts a move, or a resize from the corner.
        private void BeginHudDrag(int panel,Rect area)
        {
            Event e=Event.current;
            if(e.type!=EventType.MouseDown||e.button!=0||!area.Contains(e.mousePosition))return;
            hudDragPanel=panel;
            hudDragResizes=HudPanelResizable(panel)&&HudResizeGrip(area).Contains(e.mousePosition);
            hudDragStart=e.mousePosition;
            hudDragOrigin=area;
            e.Use();
        }

        private void DrawHudResizeGrip(Rect area,Color color)
        {
            Rect grip=HudResizeGrip(area);
            for(int i=1;i<=3;i++)
                for(int step=0;step<i*3;step++)
                    DrawRadarLine(new Rect(grip.xMax-3-step,grip.yMax-3-(i*3-step),2,2),color);
        }

        private void DrawHudPanel(int panel)
        {
            ContinueHudDrag(panel);
            Rect area=HudPanelRect(panel);
            bool launched=HudPanelLaunched(panel);
            if(panel!=HudLocation&&panel!=HudLauncher)DrawOpaqueDockingBackground(area);
            if(launched)
            {
                GUI.Box(area,GUIContent.none);
                string title=HudPanelNames[panel].ToUpperInvariant();
                if(panel==HudShipInfo&&activeShipDefinition!=null)title+="  |  "+activeShipDefinition.displayName+"-class";
                GUI.Label(new Rect(area.x+8,area.y+2,area.width-40,20),title,new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,clipping=TextClipping.Clip});
                if(GUI.Button(new Rect(area.xMax-28,area.y+2,26,19),"X"))
                {
                    SetHudPanelOpen(panel,false);
                    if(panel==HudStarmap)starmapExpanded=false;
                    return;
                }
            }
            DrawHudPanelContents(panel,area);
            if(HudPanelResizable(panel))DrawHudResizeGrip(area,new Color(.55f,.68f,.76f));
            BeginHudDrag(panel,area);
        }
        private void DrawHudPanelContents(int panel,Rect area)
        {
            switch(panel)
            {
                case HudLog:DrawShipLog();break;
                case HudReactor:DrawPowerPanel(HudSection(panel));break;
                case HudSensor:
                    var speed=new Rect(area.x+5,area.y+1,area.width-10,22);
                    GUI.Label(speed,"SPD "+velocity.magnitude.ToString("0.0")+" U/s");
                    GUI.Label(speed,autopilotActive||trackingNpc!=null?"AUTO: ON":"AUTO: OFF",new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleRight});
                    DrawSensorWindow();
                    break;
                case HudWeapons:DrawDirectionalCombat();break;
                case HudSelection:DrawFloatingSelectedObject();break;
                case HudCargo:DrawCargoInventory();break;
                case HudModules:DrawModuleHud();break;
                case HudIntegrity:DrawIntegrityBars();break;
                case HudStarmap:DrawStarmapWindow();break;
                case HudJournal:DrawMissionsPanel(HudSection(panel));break;
                case HudShipInfo:DrawShipInfo(HudSection(panel));break;
                case HudPlayerInfo:DrawPlayerInfo(HudSection(panel));break;
                case HudLocation:DrawLocationStrip(area);break;
                case HudLauncher:DrawWindowLauncher(area);break;
            }
        }

        private void DrawWindowLauncher(Rect area)
        {
            DrawOpaqueDockingBackground(area);
            GUI.Box(area,GUIContent.none);
            var style=new GUIStyle(GUI.skin.button){fontStyle=FontStyle.Bold,fontSize=14};
            for(int i=0;i<LauncherColumns*LauncherRows;i++)
            {
                var slot=new Rect(area.x+LauncherPadding+i%LauncherColumns*(LauncherSlot+LauncherGap),
                    area.y+LauncherPadding+i/LauncherColumns*(LauncherSlot+LauncherGap),LauncherSlot,LauncherSlot);
                DrawReadoutInset(slot);
                if(i>=LauncherPanels.Length)continue;
                int panel=LauncherPanels[i];
                var button=new Rect(slot.x+2,slot.y+2,slot.width-4,slot.height-4);
                bool open=hudPanelOpen[panel];
                if(GUI.Toggle(button,open,LauncherLetters[i],style)!=open)
                {
                    SetHudPanelOpen(panel,!open);
                    // The Starmap button opens the full Starmap; its arrow shrinks it to a window.
                    if(panel==HudStarmap)SetStarmapExpanded(!open);
                }
                QueueHudTooltip(button,LauncherTips[i]);
            }
        }

        private void DrawHudTooltips()
        {
            if(!string.IsNullOrEmpty(hudTipText))DrawHudTooltip(hudTipAnchor,hudTipText);
        }
        private void DrawPlayerInfo(Rect area)
        {
            float side=PlayerInfoPortraitSide;
            var portrait=new Rect(area.x+4,area.y+2,side,side);
            DrawPlayerPortrait(portrait);
            var caption=new GUIStyle(GUI.skin.label){fontSize=11,clipping=TextClipping.Clip};
            caption.normal.textColor=new Color(.62f,.76f,.84f);
            var value=new GUIStyle(GUI.skin.label){fontSize=12,fontStyle=FontStyle.Bold,clipping=TextClipping.Clip};
            int wanted=worldTraffic==null?0:worldTraffic.PlayerWantedLevel;
            int alert=worldTraffic==null?0:worldTraffic.PlayerAlertLevel;
            var status=new GUIStyle(value);
            if(wanted>0)status.normal.textColor=new Color(1f,.35f,.25f);
            float x=portrait.xMax+6,width=area.xMax-x-4,row=side/5f;
            DrawStatusCell(new Rect(x,portrait.y,width,row-2),"Pilot",pilotName,caption,new GUIStyle(value){fontStyle=FontStyle.Normal,richText=false});
            DrawStatusCell(new Rect(x,portrait.y+row,width,row-2),"Age",PlayerAgeLabel(),caption,value);
            DrawStatusCell(new Rect(x,portrait.y+row*2,width,row-2),"Standing",FederationStanding.ToString("+0.00;-0.00;0.00"),caption,value);
            DrawStatusCell(new Rect(x,portrait.y+row*3,width,row-2),"CGB Balance",playerBankCredits.ToString("N0")+" ₵",caption,value);
            DrawStatusCell(new Rect(x,portrait.y+row*4,width,row-2),"Wanted",
                wanted>0?"Level "+wanted+" • "+WantedCountdown():alert>0?"Level "+alert+" • Outside jurisdiction":"None",caption,status);
        }
    }
}
