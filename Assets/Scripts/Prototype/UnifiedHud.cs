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
    private Rect UnifiedHudRect()=>new Rect(0,Mathf.Max(0,Screen.height-370),Screen.width,Mathf.Min(370,Screen.height));
    private Rect HudSection(int i)
    {
        Rect p=UnifiedHudRect();float[] edges={0,.23f,.39f,.58f,.79f,1};
        return new Rect(p.width*edges[i]+3,p.y+30,p.width*(edges[i+1]-edges[i])-6,p.height-34);
    }
    private void DrawUnifiedHud()
    {
        Rect p=UnifiedHudRect();DrawOpaqueDockingBackground(p);
        Rect left=HudSection(0);string[] tabs={"LOG","MAP","CARGO"};
        for(int i=0;i<3;i++)if(GUI.Toggle(new Rect(left.x+i*left.width/3,p.y+3,left.width/3-2,24),informationTab==i,tabs[i],"Button"))informationTab=i;
        if(informationTab==0)DrawShipLog();else if(informationTab==1)DrawStarmapWindow();else DrawCargoInventory();
        DrawPowerPanel(HudSection(1));
        DrawSensorWindow();
        DrawDroneCombat();
        if(HasSelectedObject)DrawFloatingSelectedObject();else GUI.Box(HudSection(4),"NO OBJECT SELECTED");
        Rect nav=HudSection(2);
        GUI.Label(new Rect(nav.x,p.y+3,nav.width,24),"SPD "+velocity.magnitude.ToString("0.0")+" U/s");
        Rect combat=HudSection(3);
        if(GUI.Button(new Rect(combat.x,p.y+3,combat.width*.5f-2,24),relativisticDriveEngaged?"EXIT RD":relativisticDriveCharging?"RD "+relativisticCountdown.ToString("0.0"):"ENGAGE RD"))ToggleRelativisticDrive();
        if(GUI.Button(new Rect(combat.x+combat.width*.5f,p.y+3,combat.width*.5f,24),autopilotActive?"STOP AP":"AUTOPILOT")){if(autopilotActive){galacticAutopilot=false;ToggleAutopilot();}else EngageSelectedAutopilot();}
        Rect target=HudSection(4);
        GUI.Label(new Rect(target.x,p.y+3,target.width,24),autopilotActive?"AP: "+DestinationLabel:"AUTOPILOT OFF");
    }
    private void DrawPowerPanel(Rect p)
    {
        DrawNavigationBackground(p);GUI.Box(p,"SHIP SYSTEMS");
        float x=p.x+8,w=p.width-16,y=p.y+32;
        GUI.Label(new Rect(x,y,w,22),"REACTOR "+PowerUsed+" / 12");y+=26;
        for(int i=0;i<4;i++)
        {
            GUI.Label(new Rect(x,y,w,20),powerNames[i]+"  "+systemPower[i]+"/6");y+=22;
            if(GUI.Button(new Rect(x,y,22,22),"-"))SetPower(i,systemPower[i]-1);
            if(GUI.Button(new Rect(x+w-22,y,22,22),"+"))SetPower(i,systemPower[i]+1);
            float step=(w-48)/6;
            for(int j=0;j<6;j++)DrawRadarLine(new Rect(x+24+j*step,y+4,Mathf.Max(1,step-2),14),j<systemPower[i]?new Color(.3f,.72f,.85f):new Color(.15f,.22f,.28f));
            y+=25;
        }
        if(droneDurability!=null){GUI.Label(new Rect(x,y,w,20),"SHIELDS "+droneDurability.Shields.ToString("0")+"/"+droneDurability.MaxShields.ToString("0"));y+=20;GUI.Label(new Rect(x,y,w,20),"ARMOUR "+droneDurability.Armour.ToString("0")+"  HULL "+droneDurability.Hull.ToString("0"));}
    }
 }
}