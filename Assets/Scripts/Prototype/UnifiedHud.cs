using UnityEngine;
namespace UniCom.Prototype
{
 public sealed partial class SpaceMovementPrototype
 {
    private readonly int[] systemPower={3,3,3,3};
    private static readonly float[] powerFactors={0,.4f,.7f,1,1.2f,1.4f,1.6f};
    private static readonly string[] powerNames={"PROPULSION","SHIELDS","SENSORS","R-DRIVE"};
    private int informationTab;
    private bool UnifiedFlight=>galaxyStarted&&!IsDocked&&!sensorExpanded&&!starmapExpanded;
    private float PowerFactor(int i)=>powerFactors[systemPower[i]];
    private float SpoolFactor()=>systemPower[3]==2?1.5f:systemPower[3]==4?.8f:systemPower[3]==5?.7f:systemPower[3]==6?.6f:1f;
    private int PowerUsed=>systemPower[0]+systemPower[1]+systemPower[2]+systemPower[3];
    private void SetPower(int i,int value)
    {
        if(value<0||value>6||PowerUsed-systemPower[i]+value>12)return;
        systemPower[i]=value;
        if(i==0)ApplyShipDefinition(activeShipDefinition);
        if(i==1&&ship!=null){var d=ship.GetComponent<ShipDurability>();if(d!=null)d.RegenerationMultiplier=PowerFactor(1);}
        if(i==3&&value<2&&(relativisticDriveEngaged||relativisticDriveCharging))DisengageRelativisticDrive();
    }
    private float HudHeight=>Mathf.Min(250f,Screen.height*.32f);
    private Rect UnifiedHudRect()=>new Rect(0,Screen.height-HudHeight,Screen.width,HudHeight);
    private Rect HudSection(int i)
    {
        Rect p=UnifiedHudRect();float[] edges={0,.23f,.39f,.58f,.79f,1};
        return new Rect(p.width*edges[i]+3+(i==2?34:0),p.y+24,p.width*(edges[i+1]-edges[i])-6-(i==2?34:0),p.height-27);
    }
    private void DrawUnifiedHud()
    {
        Rect p=UnifiedHudRect();DrawOpaqueDockingBackground(p);
        Rect left=HudSection(0);string[] tabs={"LOG","STARMAP","CARGO"};
        for(int i=0;i<3;i++)if(GUI.Toggle(new Rect(left.x+i*left.width/3,p.y+1,left.width/3-2,22),informationTab==i,tabs[i],"Button"))informationTab=i;
        if(informationTab==0)DrawShipLog();else if(informationTab==1)DrawStarmapWindow();else DrawCargoInventory();
        DrawPowerPanel(HudSection(1));
        DrawIntegrityBars();
        DrawSensorWindow();
        DrawDroneCombat();
        if(HasSelectedObject)DrawFloatingSelectedObject();else GUI.Box(HudSection(4),GUIContent.none);
        Rect nav=HudSection(2);
        GUI.Label(new Rect(nav.x,p.y+1,nav.width,22),"SPD "+velocity.magnitude.ToString("0.0")+" U/s");
        Rect combat=HudSection(3);
        if(GUI.Button(new Rect(combat.x,p.y+1,combat.width*.5f-2,22),relativisticDriveEngaged?"EXIT RD":relativisticDriveCharging?"RD "+relativisticCountdown.ToString("0.0"):"ENGAGE RD"))ToggleRelativisticDrive();
        if(GUI.Button(new Rect(combat.x+combat.width*.5f,p.y+1,combat.width*.5f,22),autopilotActive?"STOP AP":"AUTOPILOT")){if(autopilotActive){galacticAutopilot=false;ToggleAutopilot();}else EngageSelectedAutopilot();}
        Rect target=HudSection(4);
        GUI.Label(new Rect(target.x,p.y+1,target.width,22),autopilotActive?"AP: "+DestinationLabel:"AUTOPILOT OFF");
    }
    private void DrawIntegrityBars()
    {
        Rect p=HudSection(2);Rect b=new Rect(p.x-34,p.y,32,p.height);
        DrawReadoutInset(b);
        if(droneDurability==null)return;
        float sh=droneDurability.Shields/Mathf.Max(1,droneDurability.MaxShields),hu=droneDurability.Hull/Mathf.Max(1,droneDurability.MaxHull);
        Color hull=hu>.65f?new Color(.25f,.85f,.4f):hu>.3f?new Color(.95f,.8f,.2f):new Color(.95f,.25f,.2f);
        for(int i=0;i<20;i++){float h=(b.height-16)/20;float y=b.yMax-13-(i+1)*h;DrawRadarLine(new Rect(b.x+3,y,11,Mathf.Max(1,h-1)),sh*20>i?new Color(.2f,.6f,1):new Color(.12f,.18f,.23f));DrawRadarLine(new Rect(b.x+17,y,11,Mathf.Max(1,h-1)),hu*20>i?hull:new Color(.12f,.18f,.23f));}
        GUI.Label(new Rect(b.x+2,b.yMax-15,30,15),"S  H",new GUIStyle(GUI.skin.label){fontSize=10});
        GUI.Label(b,new GUIContent("", "Shields "+droneDurability.Shields.ToString("0")+"/"+droneDurability.MaxShields+" | Hull "+droneDurability.Hull.ToString("0")+"/"+droneDurability.MaxHull));
    }
    private void DrawPowerPanel(Rect p)
    {
        DrawNavigationBackground(p);GUI.Box(p,GUIContent.none);
        float x=p.x+5,w=p.width-10,y=p.y+3;
        float row=Mathf.Min(34,(p.height-20)/4);
        var small=new GUIStyle(GUI.skin.label){fontSize=10,alignment=TextAnchor.MiddleCenter};
        GUI.Label(new Rect(x,y,w,15),"Reactor "+PowerUsed+" / 12",small);y+=15;
        for(int i=0;i<4;i++)
        {
            GUI.Label(new Rect(x,y,w,13),powerNames[i],small);
            float h=Mathf.Max(8,row-14);
            if(GUI.Button(new Rect(x,y+13,18,h),"-"))SetPower(i,systemPower[i]-1);
            if(GUI.Button(new Rect(x+w-18,y+13,18,h),"+"))SetPower(i,systemPower[i]+1);
            float step=(w-40)/6;
            for(int j=0;j<6;j++)DrawRadarLine(new Rect(x+20+j*step,y+15,Mathf.Max(1,step-2),Mathf.Max(3,h-4)),j<systemPower[i]?new Color(.3f,.72f,.85f):new Color(.15f,.22f,.28f));
            y+=row;
        }

    }
 }
}