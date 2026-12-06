using UnityEngine;
namespace UniCom.Prototype
{
 public sealed partial class SpaceMovementPrototype
 {
    private readonly int[] systemPower={3,3,3,3,3};
    private static readonly string[] powerNames={"PROPULSION","SHIELDS","SENSORS","R-DRIVE","FIRE CONTROL"};
    private static readonly int[] allocatableSystems={0,1,3,4};
    private const int ReactorCapacity=ReactorRules.Capacity;
    private bool UnifiedFlight=>galaxyStarted&&!IsDocked&&!sensorExpanded&&!starmapExpanded;
    private float PowerFactor(int i)=>ReactorRules.Factor(systemPower[i]);
    private float ShieldDamageFactor=>ReactorRules.ShieldDamage(systemPower[1]);
    private float SpoolFactor()=>ReactorRules.Spool(systemPower[3]);
    private int PowerUsed=>systemPower[0]+systemPower[1]+systemPower[3]+systemPower[4]+ModulePowerUsed;
    private void SetPower(int i,int value)
    {
        if(lifepodActive&&(value>2||i==1||i==4))return;
        if(i==2||value<0||value>6||PowerUsed-systemPower[i]+value>ReactorCapacity)return;
        systemPower[i]=value;
        if(i==0)ApplyShipDefinition(activeShipDefinition);
        if(i==1&&ship!=null){var d=ship.GetComponent<ShipDurability>();if(d!=null){d.RegenerationMultiplier=PowerFactor(1);d.ShieldDamageMultiplier=ShieldDamageFactor;}}
        if(i==3&&value<2&&(relativisticDriveEngaged||relativisticDriveCharging))DisengageRelativisticDrive();
    }
    private Vector2 shipInfoScroll;
    private string shipInfoSpriteId;
    private Sprite shipInfoSprite;
    private static string InfoNumber(float value)=>value.ToString("0.##");
    private void InfoStat(float x,ref float y,float w,string label,string value,Color? comparison=null)
    {
        DrawReadoutInset(new Rect(x,y,w,22));
        GUI.Label(new Rect(x+5,y,w*.55f-5,22),label,new GUIStyle(GUI.skin.label){fontSize=11,clipping=TextClipping.Clip});
        GUI.Label(new Rect(x+w*.55f,y,w*.45f-5,22),value,new GUIStyle(GUI.skin.label){fontSize=11,alignment=TextAnchor.MiddleRight,clipping=TextClipping.Clip,normal={textColor=comparison??GUI.skin.label.normal.textColor}});
        y+=24;
    }
    private void InfoHeading(float x,ref float y,float w,string label)
    {
        GUI.Label(new Rect(x,y,w,24),label,new GUIStyle(GUI.skin.label){fontSize=13,fontStyle=FontStyle.Bold,normal={textColor=new Color(.45f,.8f,1f)}});
        y+=25;
    }
    // The chart uses resolved design values, never live damage, ammunition or reactor state.
    private readonly System.Collections.Generic.Dictionary<string,float[]> shipRadarMaxima =
        new System.Collections.Generic.Dictionary<string,float[]>();
    private string shipRadarId;
    private ShipDefinition infoBase;
    private string infoBaseId;
    private Vector2 purchaseProfileScroll;
    private static Color? InfoComparison(float value,float reference,bool lower=false)
    {
        if(Mathf.Approximately(value,reference))return null;
        return (value>reference)!=lower?new Color(.35f,.95f,.48f):new Color(1f,.35f,.35f);
    }
    private void ComparedStat(float x,ref float y,float w,string label,float value,float reference,string unit="",bool lower=false)
    {
        InfoStat(x,ref y,w,label,InfoNumber(value)+unit,InfoComparison(value,reference,lower));
    }
    private Texture2D shipRadarTexture;
    private static float[] ShipRadarValues(ShipDefinition d)
    {
        return d.id=="lifepod"?new float[4]:new float[]{d.maxSpeed,d.hull+d.shields,d.FireControlCapacity,d.cargoCapacity};
    }
    private float[] ShipRadarMaximum(ShipDefinition d)
    {
        if(shipRadarMaxima.TryGetValue("all",out var maximum))return maximum;
        maximum=new float[]{1,1,1,1};
        foreach(var sprite in Resources.LoadAll<Sprite>("Ships"))
        {
            if(!sprite.name.StartsWith("ship_",System.StringComparison.Ordinal))continue;
            string id=sprite.name.Substring(5);
            string type=id.Split('_')[0];
            if(type=="dreadnought")type="battleship";
            if(id=="lifepod")continue;
            var values=ShipRadarValues(ShipDefinition.Resolve(id));
            for(int i=0;i<4;i++)maximum[i]=Mathf.Max(maximum[i],values[i]);
        }
        shipRadarMaxima["all"]=maximum;
        return maximum;
    }
    private static Vector2 RadarVertex(int i,float radius)
    {
        float a=i*Mathf.PI*2/4;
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
    private void RefreshShipRadar(ShipDefinition d,ShipDefinition other)
    {
        var values=ShipRadarValues(d);var maximum=(float[])ShipRadarMaximum(d).Clone();
        var comparison=other==null?null:ShipRadarValues(other);
        var otherMax=other==null?null:ShipRadarMaximum(other);
        // Fixed global factory reference; upgraded values saturate at the outer ring.
        string key=d.id+"|"+(other==null?"":other.id);
        for(int i=0;i<4;i++)key+="|"+values[i].ToString("R")+"|"+maximum[i].ToString("R")+"|"+(comparison==null?"":comparison[i].ToString("R"));
        if(shipRadarId==key&&shipRadarTexture!=null)return;
        shipRadarId=key;
        const int size=256;const float radius=116;
        var profile=new Vector2[4];
        for(int i=0;i<4;i++)profile[i]=RadarVertex(i,radius*Mathf.Sqrt(Mathf.Clamp01(values[i]/maximum[i])));
        var current=new Vector2[4];
        if(comparison!=null)for(int i=0;i<4;i++)current[i]=RadarVertex(i,radius*Mathf.Sqrt(Mathf.Clamp01(comparison[i]/maximum[i])));
        var grid=new Vector2[4,4];
        for(int ring=0;ring<4;ring++)for(int i=0;i<4;i++)grid[ring,i]=RadarVertex(i,radius*(ring+1)/4);
        var pixels=new Color32[size*size];
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)
        {
            Vector2 p=new Vector2(x-(size-1)*.5f,y-(size-1)*.5f);
            Color c=Color.clear;
            for(int i=0;i<4;i++)
            {
                if(RadarSegmentDistance(p,Vector2.zero,grid[3,i])<.7f)c=new Color(.38f,.55f,.65f,.4f);
                for(int ring=0;ring<4;ring++)if(RadarSegmentDistance(p,grid[ring,i],grid[ring,(i+1)%4])<.8f)c=new Color(.38f,.55f,.65f,.5f);
            }
            if(comparison!=null&&RadarInside(p,current))c=Color.Lerp(c,new Color(.12f,.65f,.85f,.48f),.8f);
            if(RadarInside(p,profile))c=Color.Lerp(c,comparison==null?new Color(.12f,.65f,.85f,.48f):new Color(.15f,.85f,.35f,.42f),.8f);
            if(comparison!=null)for(int i=0;i<4;i++)if(RadarSegmentDistance(p,current[i],current[(i+1)%4])<1.8f)c=new Color(.3f,.85f,1f,1f);
            for(int i=0;i<4;i++)if(RadarSegmentDistance(p,profile[i],profile[(i+1)%4])<1.1f||Vector2.Distance(p,profile[i])<2.8f)c=comparison==null?new Color(.3f,.85f,1f,1f):new Color(.35f,1f,.48f,1f);
            pixels[y*size+x]=c;
        }
        if(shipRadarTexture==null){shipRadarTexture=new Texture2D(size,size,TextureFormat.RGBA32,false);shipRadarTexture.hideFlags=HideFlags.HideAndDontSave;shipRadarTexture.filterMode=FilterMode.Bilinear;}
        shipRadarTexture.SetPixels32(pixels);shipRadarTexture.Apply(false);
    }
    private void DrawShipRadar(Rect p,ShipDefinition d,ShipDefinition other=null)
    {
        DrawReadoutInset(p);
        RefreshShipRadar(d,other);
        var style=new GUIStyle(GUI.skin.label){fontSize=10,alignment=TextAnchor.MiddleCenter};
        GUI.Label(new Rect(p.x,p.y,p.width,17),"DESIGN PROFILE",new GUIStyle(style){fontStyle=FontStyle.Bold});
        float side=Mathf.Max(1,Mathf.Min(p.width-104,p.height-66));
        Vector2 center=new Vector2(p.center.x,p.y+28+side*.5f);
        GUI.DrawTexture(new Rect(center.x-side*.5f,center.y-side*.5f,side,side),shipRadarTexture,ScaleMode.ScaleToFit,true);
        string[] labels={"Speed","Durability","Fire Control","Cargo"};
        for(int i=0;i<4;i++)
        {
            Vector2 v=RadarVertex(i,side*.5f+9);v.y=-v.y;
            float x=Mathf.Clamp(center.x+v.x-43,p.x,p.xMax-86);
            GUI.Label(new Rect(x,center.y+v.y-8,86,16),labels[i],style);
        }
        if(other==null)GUI.Label(new Rect(p.x,p.yMax-19,p.width,17),"All ship classes | compressed scale",style);
        else
        {
            GUI.Label(new Rect(p.x,p.yMax-19,p.width*.5f,17),"Current ship",new GUIStyle(style){normal={textColor=new Color(.3f,.85f,1f)}});
            GUI.Label(new Rect(p.center.x,p.yMax-19,p.width*.5f,17),"New ship",new GUIStyle(style){normal={textColor=new Color(.35f,1f,.48f)}});
        }
    }
    private void DrawShipInfo(Rect area)
    {
        var d=activeShipDefinition;
        if(d==null)return;
        if(infoBaseId!=d.id||infoBase==null)
        {
            infoBaseId=d.id;
            infoBase=ShipDefinition.Resolve(d.id);
        }
        DrawShipProfile(new Rect(area.x+6,area.y+4,area.width-12,area.height-4),ref shipInfoScroll,d,infoBase,false);
    }
    private void InfoProfileMeter(float x,ref float y,float w,string label,float current,float maximum,float reference,Color color,bool purchase)
    {
        GUI.Label(new Rect(x,y,w*.5f,20),label);
        GUI.Label(new Rect(x+w*.5f,y,w*.5f,20),purchase?InfoNumber(maximum):InfoNumber(current)+" / "+InfoNumber(maximum),new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleRight,normal={textColor=InfoComparison(maximum,reference)??GUI.skin.label.normal.textColor}});
        DrawReadoutInset(new Rect(x,y+20,w,8));
        DrawRadarLine(new Rect(x+1,y+21,(w-2)*Mathf.Clamp01(current/Mathf.Max(1,maximum)),6),color);
        y+=34;
    }
    private void DrawShipProfile(Rect viewport,ref Vector2 scroll,ShipDefinition d,ShipDefinition reference,bool purchase)
    {
        reference=reference??d;
        if(shipInfoSpriteId!=d.sprite){shipInfoSpriteId=d.sprite;shipInfoSprite=Resources.Load<Sprite>("Ships/"+d.sprite);}
        float width=viewport.width-20,half=(width-10)*.5f;
        scroll=GUI.BeginScrollView(viewport,scroll,new Rect(0,0,width,Mathf.Max(viewport.height,610)));
        DrawShipRadar(new Rect(0,0,half,230),d,purchase?reference:null);
        float y=0,x=half+10;
        InfoHeading(x,ref y,half,ShipTypeLabel(d).ToUpperInvariant()+(d.unicomVariant?" | UNICOM":""));
        DrawObjectPortrait(new Rect(x+half*.375f,y,half*.25f,58),shipInfoSprite);
        y+=64;
        InfoProfileMeter(x,ref y,half,"Hull",!purchase&&playerDurability!=null?playerDurability.Hull:d.hull,d.hull,reference.hull,new Color(.25f,.85f,.4f),purchase);
        InfoProfileMeter(x,ref y,half,"Shields",!purchase&&playerDurability!=null?playerDurability.Shields:d.shields,d.shields,reference.shields,new Color(.2f,.6f,1f),purchase);
        DrawProfileModuleSlots(new Rect(x,y,half,94),d);
        y=Mathf.Max(240,y+100);float statsY=y;x=0;
        InfoHeading(x,ref y,half,"FLIGHT");
        ComparedStat(x,ref y,half,"Speed",d.maxSpeed,reference.maxSpeed," SU/s");
        ComparedStat(x,ref y,half,"Acceleration",d.forwardThrust/Mathf.Max(.1f,d.mass),reference.forwardThrust/Mathf.Max(.1f,reference.mass)," SU/s");
        ComparedStat(x,ref y,half,"Turn Rate",d.maxTurnRate,reference.maxTurnRate,"°/s");
        InfoHeading(x,ref y,half,"R-DRIVE");
        ComparedStat(x,ref y,half,"In-System Speed",d.rdInSystemSpeed,reference.rdInSystemSpeed," SU/s");
        ComparedStat(x,ref y,half,"Interstellar Speed",d.maxSpeed*d.rdInterstellarMultiplier,reference.maxSpeed*reference.rdInterstellarMultiplier," SU/s");
        ComparedStat(x,ref y,half,"Spool-Up Time",d.rdSpoolTime,reference.rdSpoolTime," s",true);
        ComparedStat(x,ref y,half,"Cooldown",d.rdCooldown,reference.rdCooldown," s",true);
        x=half+10;y=statsY;
        InfoHeading(x,ref y,half,"COMBAT");
        ComparedStat(x,ref y,half,"Fire Control",d.FireControlCapacity,reference.FireControlCapacity);
        ComparedStat(x,ref y,half,"Range",d.FireControlRange,reference.FireControlRange," SU");
        InfoStat(x,ref y,half,"Shield Resistance","0%");
        InfoHeading(x,ref y,half,"HULL & SYSTEMS");
        InfoStat(x,ref y,half,"Mass",InfoNumber(d.mass),purchase?null:InfoComparison(d.mass,reference.mass,true));
        ComparedStat(x,ref y,half,"Cargo Capacity",d.cargoCapacity,reference.cargoCapacity);
        ComparedStat(x,ref y,half,"Module Slots",d.auxiliarySlots,reference.auxiliarySlots);
        InfoStat(x,ref y,half,"Reactor Capacity",ReactorCapacity.ToString());
        GUI.EndScrollView();
    }
    private Texture2D moduleHexTexture;
    private Vector2 maintenanceProfileScroll;
    private void DrawProfileModuleSlots(Rect rect,ShipDefinition d)
    {
        DrawReadoutInset(rect);
        int count=Mathf.Clamp(d.auxiliarySlots,0,3);
        if(count==0){GUI.Label(rect,"No module slots",new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter});return;}
        DrawModuleSockets(rect,d,false);
    }
    private void DrawModuleSockets(Rect rect,ShipDefinition d,bool shop)
    {
        if(moduleHexTexture==null){
            moduleHexTexture=new Texture2D(64,64,TextureFormat.RGBA32,false);moduleHexTexture.filterMode=FilterMode.Bilinear;
            for(int yy=0;yy<64;yy++)for(int xx=0;xx<64;xx++){
                float a=Mathf.Abs((xx+.5f)/32f-1f),b=Mathf.Abs((yy+.5f)/32f-1f);
                moduleHexTexture.SetPixel(xx,yy,b<=.87f&&a+b*.57735f<=1f?Color.white:Color.clear);
            }moduleHexTexture.Apply();
        }
        var slots=ModuleSlotContents(d);
        int usable=Mathf.Clamp(d.auxiliarySlots,0,3),count=shop?3:usable;
        if(count==0)return;
        float cell=(rect.width-8)/count,side=Mathf.Max(8,Mathf.Min(cell*.75f,shop?70:70));
        float cy=rect.y+20+35;
        var label=new GUIStyle(GUI.skin.label){fontSize=10,alignment=TextAnchor.MiddleCenter,wordWrap=true};
        Color old=GUI.color;
        for(int i=0;i<count;){
            var module=slots[i];int end=i;
            if(module!=null)while(end+1<usable&&slots[end+1]==module)end++;
            float first=rect.x+4+cell*(i+.5f),last=rect.x+4+cell*(end+.5f),mid=(first+last)*.5f;
            bool selected=shop&&selectedModuleSlot>=i&&selectedModuleSlot<=end;
            Color edge=selected?new Color(.35f,.8f,.95f):new Color(.32f,.44f,.52f);
            Color fill=module==null?new Color(.045f,.075f,.10f):new Color(.20f,.43f,.53f);
            if(end>i){
                Rect bridge=new Rect(first,cy-side/3,last-first,side*2/3);
                DrawRadarLine(bridge,edge);
                DrawRadarLine(new Rect(bridge.x,bridge.y+3,bridge.width,bridge.height-6),fill);
            }
            for(int j=i;j<=end;j++){
                float cx=rect.x+4+cell*(j+.5f);
                if(j<usable)GUI.Label(new Rect(cx-cell/2,rect.y+2,cell,18),"Module Slot "+(j+1),label);
                Rect hex=new Rect(cx-side/2,cy-side/2,side,side);
                GUI.color=j<usable?edge:new Color(.14f,.19f,.23f);GUI.DrawTexture(hex,moduleHexTexture);
                GUI.color=j<usable?fill:new Color(.035f,.05f,.065f);
                GUI.DrawTexture(new Rect(hex.x+3,hex.y+3,hex.width-6,hex.height-6),moduleHexTexture);
                GUI.color=old;
            }
            Rect group=new Rect(first-side/2,cy-side/2,last-first+side,side);
            if(module!=null)GUI.Label(new Rect(group.x+3,group.y,group.width-6,group.height),module.name,label);
            if(shop&&i<usable){
                if(Event.current.type==EventType.MouseDown&&Event.current.button==0&&group.Contains(Event.current.mousePosition)){
                    selectedModuleSlot=i;selectedShopModule=null;moduleScroll=Vector2.zero;Event.current.Use();
                }
                if(module!=null&&d.IsBuiltInModule(module.id)){
                    GUI.Label(new Rect(group.x,cy+side/2+2,group.width,20),"Built-in",label);
                }else if(module!=null){
                    float bw=Mathf.Min(100,group.width);
                    if(GUI.Button(new Rect(mid-bw/2,cy+side/2+2,bw,20),"Uninstall")){pendingModule=module;pendingModuleRemoval=true;}
                }
            }
            i=end+1;
        }
        GUI.color=old;
    }
    private void DrawHangarMaintenance(Rect area)
    {
        EnsureCombatShip();var d=activeShipDefinition;if(d==null||playerDurability==null)return;
        SyncModuleStates();
        float damage=Mathf.Max(0,playerDurability.MaxHull-playerDurability.Hull);
        long repair=freeStuff?0:System.Math.Max(0L,(long)System.Math.Ceiling(damage*5f));
        moduleStates.TryGetValue("probe",out var probe);
        int probes=probe==null?0:Mathf.Max(0,5-probe.charges);
        long replenish=freeStuff?0:probes*1000L;
        float bw=(area.width-6)/2;
        bool old=GUI.enabled;GUI.enabled=old&&damage>0&&AvailablePurchaseCredits>=repair;
        if(GUI.Button(new Rect(area.x,area.y,bw,32),"Repair Hull for "+repair.ToString("N0")+" ₵")&&TrySpendCredits(repair,EarningsKind.Repairs)){playerDurability.RepairHull(damage);Log(ShipLog.Category.Commerce,"Hull repaired for "+repair.ToString("N0")+" ₵.");}
        GUI.enabled=old&&probes>0&&AvailablePurchaseCredits>=replenish;
        if(GUI.Button(new Rect(area.x+bw+6,area.y,bw,32),"Replenish Consumables for "+replenish.ToString("N0")+" ₵")&&TrySpendCredits(replenish,EarningsKind.Consumables)){if(probe!=null)probe.charges+=probes;Log(ShipLog.Category.Commerce,"Consumables replenished for "+replenish.ToString("N0")+" ₵.");}
        GUI.enabled=old;
        GUI.Label(new Rect(area.x,area.y+34,area.width,24),d.displayName+"-class   |   Available Credits: "+AvailablePurchaseCredits.ToString("N0")+" ₵");
        DrawPaymentSourceSelector(new Rect(area.x,area.y+34,area.width,24));
        var source=new GUIStyle(GUI.skin.label){fontSize=10,wordWrap=true};
        if(damage>0)GUI.Label(new Rect(area.x,area.y+56,bw,30),PaymentSource(repair),source);
        if(probes>0)GUI.Label(new Rect(area.x+bw+6,area.y+56,bw,30),PaymentSource(replenish),source);
        if(infoBaseId!=d.id||infoBase==null){infoBaseId=d.id;infoBase=ShipDefinition.Resolve(d.id);}
        DrawShipProfile(new Rect(area.x,area.y+88,area.width,Mathf.Max(1,area.height-88)),ref maintenanceProfileScroll,d,infoBase,false);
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
            case 4:
                if(systemPower[i]==0)return "Weapons offline: no new fire, reloads paused";
                int weapon=Mathf.RoundToInt((ReactorRules.Weapon(systemPower[i])-1)*100);
                return weapon.ToString("+0;-0;0")+"% reload, tracking, lock, aim rate, range and auto accuracy | Range "+PlayerFireRange.ToString("0.#")+" SU";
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
        Rect b=HudSection(HudIntegrity);float column=Mathf.Max(1,(b.width-9)*.5f);
        DrawReadoutInset(b);
        if(playerDurability==null)return;
        float sh=playerDurability.Shields/Mathf.Max(1,playerDurability.MaxShields),hu=playerDurability.Hull/Mathf.Max(1,playerDurability.MaxHull);
        Color hull=hu>.65f?new Color(.25f,.85f,.4f):hu>.3f?new Color(.95f,.8f,.2f):new Color(.95f,.25f,.2f);
        for(int i=0;i<20;i++){float h=(b.height-16)/20;float y=b.yMax-13-(i+1)*h;DrawRadarLine(new Rect(b.x+3,y,column,Mathf.Max(1,h-1)),sh*20>i?new Color(.2f,.6f,1):new Color(.12f,.18f,.23f));DrawRadarLine(new Rect(b.x+6+column,y,column,Mathf.Max(1,h-1)),hu*20>i?hull:new Color(.12f,.18f,.23f));}
        var label=new GUIStyle(GUI.skin.label){fontSize=10,alignment=TextAnchor.MiddleCenter};
        GUI.Label(new Rect(b.x,b.yMax-15,b.width*.5f,15),"S",label);
        GUI.Label(new Rect(b.center.x,b.yMax-15,b.width*.5f,15),"H",label);
        string shieldStatus=playerDurability.Shields>=playerDurability.MaxShields?"Full":playerDurability.ShieldRechargeRate<=0?"Offline":playerDurability.ShieldRechargeDelayRemaining>0?"Recharge in "+playerDurability.ShieldRechargeDelayRemaining.ToString("0.0")+"s":"+"+playerDurability.ShieldRechargeRate.ToString("0.0")+" HP/s";
        QueueHudTooltip(new Rect(b.x,b.y,b.width*.5f,b.height),"Shields: "+playerDurability.Shields.ToString("0.0")+" / "+playerDurability.MaxShields.ToString("0")+" ("+(sh*100).ToString("0.0")+"%) | "+shieldStatus+" | "+((1-ShieldDamageFactor)*100).ToString("+0.#;-0.#;0")+"% resistance");
        QueueHudTooltip(new Rect(b.center.x,b.y,b.width*.5f,b.height),"Hull: "+playerDurability.Hull.ToString("0.0")+" / "+playerDurability.MaxHull.ToString("0")+" ("+(hu*100).ToString("0.0")+"%)");
    }
    private GUIStyle FitPowerLabel(GUIStyle source,string value,float width,float height)
    {
        var style=new GUIStyle(source){padding=new RectOffset(0,0,0,0),wordWrap=false};
        var content=new GUIContent(value);
        while(style.fontSize>1&&(style.CalcSize(content).x>width||style.CalcSize(content).y>height))style.fontSize--;
        return style;
    }
    private void PowerRowGeometry(float x,float y,float w,float row,out Rect label,out Rect minus,out Rect plus,out Rect cells)
    {
        float title=Mathf.Min(13,row*.45f),h=Mathf.Max(1,row-title-1);
        float button=Mathf.Min(18,w*.19f),gap=Mathf.Min(2,w*.025f);
        label=new Rect(x,y,w,title);
        minus=new Rect(x,y+title,button,h);
        plus=new Rect(x+w-button,y+title,button,h);
        cells=new Rect(minus.xMax+gap,minus.y,Mathf.Max(1,w-2*(button+gap)),h);
    }
    private void DrawPowerPanel(Rect p)
    {
        DrawNavigationBackground(p);GUI.Box(p,GUIContent.none);
        float pad=Mathf.Min(5,p.width*.04f),x=p.x+pad,w=Mathf.Max(1,p.width-2*pad),y=p.y+3;
        SyncModuleStates();
        int extra=0;foreach(var id in InstalledModuleIds)if(ModulePowerRequirement(id)>0)extra++;
        float header=Mathf.Min(20,p.height*.12f);
        float row=Mathf.Min(42,Mathf.Max(1,p.height-header-6)/(allocatableSystems.Length+extra));
        var small=new GUIStyle(GUI.skin.label){fontSize=10,alignment=TextAnchor.MiddleCenter};
        string heading="REACTOR "+PowerUsed+" / "+ReactorCapacity;
        GUI.Label(new Rect(x,y,w,header),heading,FitPowerLabel(new GUIStyle(small){fontSize=14,fontStyle=FontStyle.Bold},heading,w,header));y+=header;
        foreach(int i in allocatableSystems)
        {
            PowerRowGeometry(x,y,w,row,out Rect label,out Rect minus,out Rect plus,out Rect cells);
            GUI.Label(label,powerNames[i],FitPowerLabel(small,powerNames[i],label.width,label.height));
            var buttonStyle=FitPowerLabel(new GUIStyle(GUI.skin.button){fontSize=12},"+",minus.width,minus.height);
            if(GUI.Button(minus,"-",buttonStyle))SetPower(i,systemPower[i]-1);
            if(GUI.Button(plus,"+",buttonStyle))SetPower(i,systemPower[i]+1);
            string effect=i==0?"sublight speed":i==1?"shield recharge rate":i==2?"sensor range":i==3?"R-Drive speed":"fire control capacity";
            QueueHudTooltip(minus,"- "+effect);
            QueueHudTooltip(plus,"+ "+effect);
            QueueHudTooltip(cells,PowerEffect(i));
            float step=cells.width/6;
            for(int j=0;j<6;j++)
            {
                Rect slot=new Rect(cells.x+j*step,cells.y,step,cells.height);
                int desired=j+1;
                bool old=GUI.enabled;
                GUI.enabled=old&&PowerUsed-systemPower[i]+desired<=ReactorCapacity;
                if(GUI.Button(slot,GUIContent.none,GUIStyle.none))SetPower(i,desired);
                GUI.enabled=old;
                DrawRadarLine(new Rect(slot.x,slot.y+1,Mathf.Max(.5f,slot.width-Mathf.Min(2,slot.width*.2f)),Mathf.Max(1,slot.height-2)),j<systemPower[i]?new Color(.3f,.72f,.85f):new Color(.15f,.22f,.28f));
                QueueHudTooltip(slot,"Set "+powerNames[i]+" to "+desired+" | "+PowerEffect(i)+(PowerUsed-systemPower[i]+desired>ReactorCapacity?" | Insufficient power":""));
            }
            y+=row;
        }
        DrawModulePowerRows(x,y,w,row,small);
    }
 }
}
