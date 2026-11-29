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
        Rect reactor=HudSection(1);
        if(GUI.Toggle(new Rect(reactor.x,p.y+1,reactor.width,22),shipInfoOpen,"Ship Info","Button")!=shipInfoOpen){shipInfoOpen=!shipInfoOpen;if(shipInfoOpen)RaiseWindow(12);}
        DrawPowerPanel(reactor);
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

    private bool shipInfoOpen;
    private Vector2? shipInfoPosition;
    private Vector2 shipInfoScroll;
    private string shipInfoSpriteId;
    private Sprite shipInfoSprite;
    private Rect ShipInfoRect()
    {
        float w=Mathf.Min(650,Screen.width-16),h=Mathf.Max(100,Mathf.Min(650,Screen.height-HudHeight-16));
        Vector2 pos=shipInfoPosition??new Vector2((Screen.width-w)*.5f,8);
        return new Rect(Mathf.Clamp(pos.x,0,Mathf.Max(0,Screen.width-w)),Mathf.Clamp(pos.y,0,Mathf.Max(0,Screen.height-HudHeight-h)),w,h);
    }
    private static string InfoNumber(float value)=>value.ToString("0.##");
    private void InfoStat(float x,ref float y,float w,string label,string value)
    {
        DrawReadoutInset(new Rect(x,y,w,22));
        GUI.Label(new Rect(x+5,y,w*.55f-5,22),label,new GUIStyle(GUI.skin.label){fontSize=11,clipping=TextClipping.Clip});
        GUI.Label(new Rect(x+w*.55f,y,w*.45f-5,22),value,new GUIStyle(GUI.skin.label){fontSize=11,alignment=TextAnchor.MiddleRight,clipping=TextClipping.Clip});
        y+=24;
    }
    private void InfoHeading(float x,ref float y,float w,string label)
    {
        GUI.Label(new Rect(x,y,w,24),label,new GUIStyle(GUI.skin.label){fontSize=13,fontStyle=FontStyle.Bold,normal={textColor=new Color(.45f,.8f,1f)}});
        y+=25;
    }
    private void InfoMeter(float x,ref float y,float w,string label,float current,float maximum,Color color)
    {
        GUI.Label(new Rect(x,y,w,20),label+"  "+InfoNumber(current)+" / "+InfoNumber(maximum));
        DrawReadoutInset(new Rect(x,y+20,w,8));
        DrawRadarLine(new Rect(x+1,y+21,(w-2)*Mathf.Clamp01(current/Mathf.Max(1,maximum)),6),color);
        y+=34;
    }

    // The chart uses resolved design values, never live damage, ammunition or reactor state.
    private readonly System.Collections.Generic.Dictionary<string,float[]> shipRadarMaxima =
        new System.Collections.Generic.Dictionary<string,float[]>();
    private string shipRadarId;
    private Texture2D shipRadarTexture;
    private static float[] ShipRadarValues(ShipDefinition d)
    {
        return new float[]{d.maxSpeed,d.hull+d.shields,d.FireControlCapacity,d.OrdnanceCapacity,d.cargoCapacity};
    }
    private float[] ShipRadarMaximum(ShipDefinition d)
    {
        if(shipRadarMaxima.TryGetValue(d.shipType,out var maximum))return maximum;
        maximum=new float[]{1,1,1,1,1};
        foreach(var sprite in Resources.LoadAll<Sprite>("Ships"))
        {
            if(!sprite.name.StartsWith("ship_",System.StringComparison.Ordinal))continue;
            string id=sprite.name.Substring(5);
            string type=id.Split('_')[0];
            if(type=="dreadnought")type="battleship";
            if(type!=d.shipType)continue;
            var values=ShipRadarValues(ShipDefinition.Resolve(id));
            for(int i=0;i<5;i++)maximum[i]=Mathf.Max(maximum[i],values[i]);
        }
        shipRadarMaxima[d.shipType]=maximum;
        return maximum;
    }
    private static Vector2 RadarVertex(int i,float radius)
    {
        float a=i*Mathf.PI*2/5;
        return new Vector2(Mathf.Sin(a),Mathf.Cos(a))*radius;
    }
    private static float RadarSegmentDistance(Vector2 p,Vector2 a,Vector2 b)
    {
        Vector2 delta=b-a;
        return Vector2.Distance(p,a+delta*Mathf.Clamp01(Vector2.Dot(p-a,delta)/Mathf.Max(.0001f,delta.sqrMagnitude)));
    }
    private static bool RadarInside(Vector2 p,Vector2[] vertices)
    {
        bool inside=false;
        for(int i=0,j=vertices.Length-1;i<vertices.Length;j=i++)
        {
            Vector2 a=vertices[i],b=vertices[j];
            if((a.y>p.y)!=(b.y>p.y)&&p.x<(b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x)inside=!inside;
        }
        return inside;
    }
    private void RefreshShipRadar(ShipDefinition d)
    {
        if(shipRadarId==d.id&&shipRadarTexture!=null)return;
        shipRadarId=d.id;
        var values=ShipRadarValues(d);var maximum=ShipRadarMaximum(d);
        const int size=256;const float radius=116;
        var profile=new Vector2[5];
        for(int i=0;i<5;i++)profile[i]=RadarVertex(i,radius*Mathf.Clamp01(values[i]/Mathf.Max(values[i],maximum[i])));
        var grid=new Vector2[4,5];
        for(int ring=0;ring<4;ring++)for(int i=0;i<5;i++)grid[ring,i]=RadarVertex(i,radius*(ring+1)/4);
        var pixels=new Color32[size*size];
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)
        {
            Vector2 p=new Vector2(x-(size-1)*.5f,y-(size-1)*.5f);
            Color c=Color.clear;
            for(int i=0;i<5;i++)
            {
                if(RadarSegmentDistance(p,Vector2.zero,grid[3,i])<.7f)c=new Color(.38f,.55f,.65f,.4f);
                for(int ring=0;ring<4;ring++)if(RadarSegmentDistance(p,grid[ring,i],grid[ring,(i+1)%5])<.8f)c=new Color(.38f,.55f,.65f,.5f);
            }
            if(RadarInside(p,profile))c=Color.Lerp(c,new Color(.12f,.65f,.85f,.48f),.8f);
            for(int i=0;i<5;i++)if(RadarSegmentDistance(p,profile[i],profile[(i+1)%5])<1.4f||Vector2.Distance(p,profile[i])<2.8f)c=new Color(.3f,.85f,1f,1f);
            pixels[y*size+x]=c;
        }
        if(shipRadarTexture==null){shipRadarTexture=new Texture2D(size,size,TextureFormat.RGBA32,false);shipRadarTexture.hideFlags=HideFlags.HideAndDontSave;shipRadarTexture.filterMode=FilterMode.Bilinear;}
        shipRadarTexture.SetPixels32(pixels);shipRadarTexture.Apply(false);
    }
    private void DrawShipRadar(Rect p,ShipDefinition d)
    {
        DrawReadoutInset(p);
        RefreshShipRadar(d);
        var style=new GUIStyle(GUI.skin.label){fontSize=10,alignment=TextAnchor.MiddleCenter};
        GUI.Label(new Rect(p.x,p.y,p.width,17),"DESIGN PROFILE",new GUIStyle(style){fontStyle=FontStyle.Bold});
        float side=Mathf.Max(1,Mathf.Min(p.width-104,p.height-66));
        Vector2 center=new Vector2(p.center.x,p.y+28+side*.5f);
        GUI.DrawTexture(new Rect(center.x-side*.5f,center.y-side*.5f,side,side),shipRadarTexture,ScaleMode.ScaleToFit,true);
        string[] labels={"Speed","Durability","Fire Control","Ordnance","Cargo"};
        for(int i=0;i<5;i++)
        {
            Vector2 v=RadarVertex(i,side*.5f+9);v.y=-v.y;
            float x=Mathf.Clamp(center.x+v.x-43,p.x,p.xMax-86);
            GUI.Label(new Rect(x,center.y+v.y-8,86,16),labels[i],style);
        }
        GUI.Label(new Rect(p.x,p.yMax-19,p.width,17),"Relative to ship type | nominal stats",style);
    }
    private void DrawShipInfo()
    {
        var d=activeShipDefinition;if(d==null)return;
        Rect p=DragPanel(ShipInfoRect(),12,ref shipInfoPosition,36);
        shipInfoPosition=p.position;p=ShipInfoRect();
        DrawOpaqueDockingBackground(p);GUI.Box(p,GUIContent.none);
        GUI.Label(new Rect(p.x+10,p.y+3,p.width-48,26),"SHIP INFO  |  "+d.displayName+"-class",new GUIStyle(GUI.skin.label){fontSize=16,fontStyle=FontStyle.Bold});
        if(GUI.Button(new Rect(p.xMax-30,p.y+4,25,24),"X")){shipInfoOpen=false;return;}
        if(shipInfoSpriteId!=d.sprite){shipInfoSpriteId=d.sprite;shipInfoSprite=Resources.Load<Sprite>("Ships/"+d.sprite);}
        Rect viewport=new Rect(p.x+8,p.y+34,p.width-16,p.height-42);
        float width=viewport.width-20,half=(width-10)*.5f;
        shipInfoScroll=GUI.BeginScrollView(viewport,shipInfoScroll,new Rect(0,0,width,850));
        DrawShipRadar(new Rect(0,0,half,230),d);
        float y=0,x=half+10;
        InfoHeading(x,ref y,half,ShipTypeLabel(d).ToUpperInvariant()+(d.unicomVariant?" | UNICOM":""));
        DrawObjectPortrait(new Rect(x+half*.375f,y,half*.25f,58),shipInfoSprite);
        y+=64;
        InfoMeter(x,ref y,half,"Hull",droneDurability!=null?droneDurability.Hull:d.hull,d.hull,new Color(.25f,.85f,.4f));
        InfoMeter(x,ref y,half,"Shields",droneDurability!=null?droneDurability.Shields:d.shields,d.shields,new Color(.2f,.6f,1f));
        InfoMeter(x,ref y,half,"Ordnance",droneStock,d.OrdnanceCapacity,new Color(.9f,.65f,.25f));
        y=240;x=0;
        InfoHeading(x,ref y,half,"FLIGHT | BASE / POWERED");
        InfoStat(x,ref y,half,"Sublight SU/s",InfoNumber(d.maxSpeed)+" / "+InfoNumber(d.maxSpeed*PowerFactor(0)));
        InfoStat(x,ref y,half,"Turn rate deg/s",InfoNumber(d.maxTurnRate));
        InfoStat(x,ref y,half,"Angular acceleration",InfoNumber(d.angularAcceleration));
        InfoStat(x,ref y,half,"Angular braking",InfoNumber(d.angularBraking));
        InfoStat(x,ref y,half,"Forward acceleration",InfoNumber(d.forwardThrust/d.CurrentMass)+" / "+InfoNumber(d.forwardThrust/d.CurrentMass*PowerFactor(0)));
        InfoStat(x,ref y,half,"Reverse thrust",InfoNumber(d.reverseThrust));
        InfoStat(x,ref y,half,"Lateral thrust",InfoNumber(d.lateralThrust));
        InfoStat(x,ref y,half,"Forward thrust",InfoNumber(d.forwardThrust));
        InfoStat(x,ref y,half,"Assisted braking",InfoNumber(d.assistedBrakingThrust));
        InfoStat(x,ref y,half,"Braking thrust",InfoNumber(d.brakingThrust));
        InfoHeading(x,ref y,half,"RELATIVISTIC DRIVE");
        InfoStat(x,ref y,half,"In-system SU/s",InfoNumber(d.rdInSystemSpeed)+" / "+InfoNumber(d.rdInSystemSpeed*PowerFactor(3)));
        InfoStat(x,ref y,half,"Interstellar SU/s",InfoNumber(d.maxSpeed*d.rdInterstellarMultiplier)+" / "+InfoNumber(d.maxSpeed*d.rdInterstellarMultiplier*PowerFactor(3)));
        InfoStat(x,ref y,half,"Spool seconds",InfoNumber(d.rdSpoolTime)+" / "+InfoNumber(d.rdSpoolTime*SpoolFactor()));
        InfoStat(x,ref y,half,"Cooldown seconds",InfoNumber(d.rdCooldown));
        InfoStat(x,ref y,half,"Drive status",systemPower[3]<2?"Offline":"Available");
        InfoHeading(x,ref y,half,"HULL & LOGISTICS");
        InfoStat(x,ref y,half,"Dry mass",InfoNumber(d.mass));
        InfoStat(x,ref y,half,"Current mass",InfoNumber(d.CurrentMass));
        InfoStat(x,ref y,half,"Visual length SU",InfoNumber(d.visualLength));
        InfoStat(x,ref y,half,"Cargo capacity",InfoNumber(d.cargoCapacity));
        InfoStat(x,ref y,half,"Specialized cargo",string.IsNullOrEmpty(d.specializedCargo)?"None":d.specializedCargo);
        x=half+10;y=240;
        InfoHeading(x,ref y,half,"COMBAT | BASE / POWERED");
        InfoStat(x,ref y,half,"Fire Control",d.FireControlCapacity+" / "+FireControlLimit);
        InfoStat(x,ref y,half,"Range SU",InfoNumber(d.FireControlRange)+" / "+InfoNumber(PlayerFireRange));
        InfoStat(x,ref y,half,"Offensive efficiency",InfoNumber(d.offensiveEfficiency*100)+"%");
        InfoStat(x,ref y,half,"Defensive efficiency",InfoNumber(d.defensiveEfficiency*100)+"%");
        InfoStat(x,ref y,half,"Cycle seconds",InfoNumber(WaveCooldown));
        InfoStat(x,ref y,half,"Shield recharge HP/s",InfoNumber(d.shieldRegenRate)+" / "+InfoNumber(d.shieldRegenRate*PowerFactor(1)));
        InfoStat(x,ref y,half,"Recharge delay seconds",InfoNumber(d.shieldRegenDelay));
        InfoStat(x,ref y,half,"Shield resistance",InfoNumber((1-ShieldDamageFactor)*100)+"%");
        InfoHeading(x,ref y,half,"SYSTEMS & ATTRIBUTES");
        InfoStat(x,ref y,half,"Sensor range SU",InfoNumber(d.sensorRange));
        InfoStat(x,ref y,half,"Target lock seconds","1");
        InfoStat(x,ref y,half,"Upgrade slots",d.auxiliarySlots.ToString());
        InfoStat(x,ref y,half,"Reactor capacity",ReactorCapacity.ToString());
        foreach(int i in allocatableSystems)InfoStat(x,ref y,half,powerNames[i],systemPower[i]+" / 6");
        InfoStat(x,ref y,half,"UniCom variant",d.unicomVariant?"Yes":"No");
        if(d.unicomVariant){GUI.Label(new Rect(x,y,half,65),"Enhanced durability, propulsion, sensors and drive response. Authored combat reserves and Fire Control also enhanced.",new GUIStyle(GUI.skin.label){wordWrap=true,fontSize=11});}
        GUI.EndScrollView();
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