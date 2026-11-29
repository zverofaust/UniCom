using UnityEngine;
namespace UniCom.Prototype
{
 public sealed partial class SpaceMovementPrototype
 {
    private readonly int[] systemPower={3,3,3,3,3};
    private static readonly float[] powerFactors={0,.4f,.7f,1,1.2f,1.4f,1.6f};
    private static readonly string[] powerNames={"PROPULSION","SHIELDS","SENSORS","R-DRIVE","FIRE CONTROL"};
    private static readonly int[] allocatableSystems={0,1,3,4};
    private const int ReactorCapacity=12;
    private int informationTab;
    private bool UnifiedFlight=>galaxyStarted&&!IsDocked&&!sensorExpanded&&!starmapExpanded;
    private float PowerFactor(int i)=>powerFactors[systemPower[i]];
    private float ShieldDamageFactor=>Mathf.Lerp(1.25f,.75f,systemPower[1]/6f);
    private float SpoolFactor()=>systemPower[3]==2?1.5f:systemPower[3]==4?.8f:systemPower[3]==5?.7f:systemPower[3]==6?.6f:1f;
    private int PowerUsed=>systemPower[0]+systemPower[1]+systemPower[3]+systemPower[4];
    private void SetPower(int i,int value)
    {
        if(i==2||value<0||value>6||PowerUsed-systemPower[i]+value>ReactorCapacity)return;
        systemPower[i]=value;
        if(i==0)ApplyShipDefinition(activeShipDefinition);
        if(i==1&&ship!=null){var d=ship.GetComponent<ShipDurability>();if(d!=null){d.RegenerationMultiplier=PowerFactor(1);d.ShieldDamageMultiplier=ShieldDamageFactor;}}
        if(i==3&&value<2&&(relativisticDriveEngaged||relativisticDriveCharging))DisengageRelativisticDrive();
    }
    private float HudHeight=>Mathf.Min(250f,Screen.height*.32f);
    private Rect UnifiedHudRect()=>new Rect(0,Screen.height-HudHeight,Screen.width,HudHeight);
    private Rect HudSection(int i)
    {
        Rect p=UnifiedHudRect();float[] edges={0,.23f,.39f,.58f,.79f,1};
        return new Rect(p.width*edges[i]+3+(i==2?34:0),p.y+24,p.width*(edges[i+1]-edges[i])-6-(i==2?34:0),p.height-27);
    }
    private Rect CompactSelectedRect(){Rect p=HudSection(4);p.height*=.75f;return p;}
    private void DrawUnifiedHud()
    {
        Rect p=UnifiedHudRect();hudTipText=null;DrawOpaqueDockingBackground(p);
        Rect left=HudSection(0);string[] tabs={"LOG","STARMAP","CARGO"};
        for(int i=0;i<3;i++)if(GUI.Toggle(new Rect(left.x+i*left.width/3,p.y+1,left.width/3-2,22),informationTab==i,tabs[i],"Button"))informationTab=i;
        if(informationTab==0)DrawShipLog();else if(informationTab==1)DrawStarmapWindow();else DrawCargoInventory();
        DrawPowerPanel(HudSection(1));
        DrawIntegrityBars();
        DrawSensorWindow();
        DrawDroneCombat();
        if(HasSelectedObject)DrawFloatingSelectedObject();else GUI.Box(CompactSelectedRect(),GUIContent.none);
        Rect nav=HudSection(2);
        GUI.Label(new Rect(nav.x,p.y+1,nav.width,22),"SPD "+velocity.magnitude.ToString("0.0")+" U/s");
        GUI.Label(new Rect(nav.x,p.y+1,nav.width,22),autopilotActive||trackingNpc!=null?"AUTO: ON":"AUTO: OFF",new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleRight});
        if(droneLock!=null)
        {
            float boundary=(HudSection(3).xMax+HudSection(4).x)*.5f;
            var lockedStyle=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=14,fontStyle=FontStyle.Bold};
            lockedStyle.normal.textColor=new Color(1f,.25f,.25f);
            GUI.Label(new Rect(boundary-60,p.y+1,120,22),"LOCKED",lockedStyle);
        }
        if(!string.IsNullOrEmpty(hudTipText))DrawHudTooltip(hudTipAnchor,hudTipText);
    }
    private string hudTipText;
    private Rect hudTipAnchor;
    private void QueueHudTooltip(Rect anchor,string text)
    {
        if(Event.current.type!=EventType.Repaint||!anchor.Contains(Event.current.mousePosition))return;
        hudTipAnchor=anchor;hudTipText=text;
    }
    private void DrawHudTooltip(Rect anchor,string text)
    {
        if(Event.current.type!=EventType.Repaint)return;
        var style=new GUIStyle(GUI.skin.label){fontSize=11,alignment=TextAnchor.MiddleCenter};
        Vector2 size=style.CalcSize(new GUIContent(text))+new Vector2(12,6);
        Rect tip=new Rect(Mathf.Clamp(anchor.center.x-size.x*.5f,0,Mathf.Max(0,Screen.width-size.x)),anchor.yMax+3+size.y<=Screen.height?anchor.yMax+3:Mathf.Max(0,anchor.y-size.y-3),size.x,size.y);
        DrawOpaqueDockingBackground(tip);GUI.Box(tip,GUIContent.none);GUI.Label(tip,text,style);
    }
    private string PowerEffect(int i)
    {
        int percent=Mathf.RoundToInt((PowerFactor(i)-1)*100);
        string change=percent.ToString("+0;-0;0")+"%";
        switch(i)
        {
            case 0:return systemPower[i]==0?"Propulsion offline":change+" sublight speed and acceleration";
            case 1:return change+" shield recharge | "+((ShieldDamageFactor-1)*100).ToString("+0.#;-0.#;0")+"% shield damage";
            case 2:return change+" sensor range and lock acquisition rate";
            case 4:return change+" ordnance commitment capacity | Range "+PlayerFireRange.ToString("0.#")+" SU";
            default:
                if(systemPower[i]<2)return "R-Drive offline (minimum 2 power)";
                int spool=Mathf.RoundToInt((SpoolFactor()-1)*100);
                return change+" R-Drive speed | "+spool.ToString("+0;-0;0")+"% spool time";
        }
    }
    private bool HudButton(Rect area,string label)
    {
        float width=Mathf.Min(area.width,GUI.skin.button.CalcSize(new GUIContent(label)).x+8);
        return GUI.Button(new Rect(area.x+(area.width-width)*.5f,area.y,width,area.height),label);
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
        string shieldStatus=droneDurability.Shields>=droneDurability.MaxShields?"Full":droneDurability.ShieldRechargeRate<=0?"Offline":droneDurability.ShieldRechargeDelayRemaining>0?"Recharge in "+droneDurability.ShieldRechargeDelayRemaining.ToString("0.0")+"s":"+"+droneDurability.ShieldRechargeRate.ToString("0.0")+" HP/s";
        QueueHudTooltip(new Rect(b.x,b.y,16,b.height),"Shields: "+droneDurability.Shields.ToString("0.0")+" / "+droneDurability.MaxShields.ToString("0")+" ("+(sh*100).ToString("0.0")+"%) | "+shieldStatus+" | "+((1-ShieldDamageFactor)*100).ToString("+0.#;-0.#;0")+"% resistance");
        QueueHudTooltip(new Rect(b.x+16,b.y,16,b.height),"Hull: "+droneDurability.Hull.ToString("0.0")+" / "+droneDurability.MaxHull.ToString("0")+" ("+(hu*100).ToString("0.0")+"%)");
    }
    private void DrawPowerPanel(Rect p)
    {
        DrawNavigationBackground(p);GUI.Box(p,GUIContent.none);
        float x=p.x+5,w=p.width-10,y=p.y+3;
        float row=Mathf.Min(42,(p.height-25)/4);
        var small=new GUIStyle(GUI.skin.label){fontSize=10,alignment=TextAnchor.MiddleCenter};
        GUI.Label(new Rect(x,y,w,20),"REACTOR "+PowerUsed+" / "+ReactorCapacity,new GUIStyle(small){fontSize=14,fontStyle=FontStyle.Bold});y+=20;
        foreach(int i in allocatableSystems)
        {
            GUI.Label(new Rect(x,y,w,13),powerNames[i],small);
            float h=Mathf.Max(8,row-14);
            Rect minus=new Rect(x,y+13,18,h),plus=new Rect(x+w-18,y+13,18,h);
            if(GUI.Button(minus,"-"))SetPower(i,systemPower[i]-1);
            if(GUI.Button(plus,"+"))SetPower(i,systemPower[i]+1);
            string effect=i==0?"sublight speed":i==1?"shield recharge rate":i==2?"sensor range":i==3?"R-Drive speed":"fire control capacity";
            QueueHudTooltip(minus,"- "+effect);
            QueueHudTooltip(plus,"+ "+effect);
            QueueHudTooltip(new Rect(x+20,y+13,Mathf.Max(1,w-40),h),PowerEffect(i));
            float step=(w-40)/6;
            for(int j=0;j<6;j++)
            {
                Rect slot=new Rect(x+20+j*step,y+13,Mathf.Max(1,step),h);
                int desired=j+1;
                bool old=GUI.enabled;
                GUI.enabled=old&&PowerUsed-systemPower[i]+desired<=ReactorCapacity;
                if(GUI.Button(slot,GUIContent.none,GUIStyle.none))SetPower(i,desired);
                GUI.enabled=old;
                DrawRadarLine(new Rect(slot.x,slot.y+2,Mathf.Max(1,slot.width-2),Mathf.Max(3,h-4)),j<systemPower[i]?new Color(.3f,.72f,.85f):new Color(.15f,.22f,.28f));
                QueueHudTooltip(slot,"Set "+powerNames[i]+" to "+desired+" | "+PowerEffect(i)+(PowerUsed-systemPower[i]+desired>ReactorCapacity?" | Insufficient power":""));
            }
            y+=row;
        }

    }
 }
}