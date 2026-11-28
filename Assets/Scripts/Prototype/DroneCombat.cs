using System.Collections.Generic;
using UnityEngine;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private const int DronePrice=25;
        private const float DroneSpeed=160f, DroneRange=650f, WaveCooldown=6f;
        private string droneShipId;
        private int droneStock, defenders, defenceGoal, waveSize=10;
        private bool autoDefence;
        private float nextWave, nextReplenish;
        private WorldTraffic.Npc droneLock, pendingDroneLock;
        private float droneLockProgress;
        private Vector2? dronePanelPosition;
        private ShipDurability droneDurability;
        private Material droneMaterial;
        private readonly List<CombatDrone> flyingDrones=new List<CombatDrone>();
        private readonly List<LineRenderer> defenceVisuals=new List<LineRenderer>();
        private readonly List<DronePoof> dronePoofs=new List<DronePoof>();
        private sealed class CombatDrone { public LineRenderer visual; public Vector3 position, velocity; public float life, delay; public int count; public bool hostile; public WorldTraffic.Npc target; }
        private sealed class DronePoof { public LineRenderer visual; public Vector3 position; public float life; }
        private Rect DroneCombatRect()=>UnifiedFlight?HudSection(3):FloatingRect(dronePanelPosition,new Rect(Screen.width-326,Screen.height*.5f-155,312,334));
        private bool DroneTargetValid(WorldTraffic.Npc n)=>n!=null&&!n.Retired&&n.State!=WorldTraffic.State.Docked&&n.State!=WorldTraffic.State.Jumping&&!n.Relativistic&&n.Visual!=null&&n.Visual.gameObject.activeInHierarchy;
        private void InitDroneNpc(WorldTraffic.Npc n)
        {
            if(n.CombatShields>=0)return;
            n.CombatShields=n.Definition.shields;n.CombatArmour=n.Definition.armour;n.CombatHull=n.Definition.hull;
            n.CombatDrones=n.Definition.maximumDrones;n.CombatDefenders=Mathf.Min(n.CombatDrones,n.Definition.defensiveDroneCapacity);
        }
        private void EnsureDroneShip()
        {
            if(activeShipDefinition==null||ship==null||droneShipId==activeShipDefinition.id)return;
            droneShipId=activeShipDefinition.id;droneStock=activeShipDefinition.maximumDrones;defenders=defenceGoal=0;nextWave=0;droneLock=null;
            droneDurability=ship.GetComponent<ShipDurability>();
            if(droneDurability!=null)droneDurability.DefensiveAbsorption=AbsorbWithDrones;
            if(droneMaterial==null)droneMaterial=new Material(Shader.Find("Sprites/Default"));
        }
        private float AbsorbWithDrones(float damage)
        {
            int used=Mathf.Min(defenders,Mathf.CeilToInt(damage));
            defenders-=used;droneStock-=used;
            for(int i=0;i<Mathf.Min(used,12);i++)Poof(ship.position+Random.insideUnitSphere*activeShipDefinition.visualLength);
            return Mathf.Max(0,damage-used);
        }
        private LineRenderer DroneLine(string name)
        {
            var obj=new GameObject(name);obj.transform.SetParent(transform,false);
            var line=obj.AddComponent<LineRenderer>();line.sharedMaterial=droneMaterial;line.useWorldSpace=true;
            line.positionCount=3;line.startWidth=.19f;line.endWidth=.035f;
            line.startColor=new Color(1,.83f,.55f,1);line.endColor=new Color(.55f,.55f,.55f,0);
            return line;
        }
        private void PaintDrone(LineRenderer line,Vector3 p,Vector3 direction,float speed)
        {
            float length=Mathf.Clamp(speed*.055f,.35f,10f);
            line.SetPosition(0,p);line.SetPosition(1,p-direction*.45f);line.SetPosition(2,p-direction*length);
        }
        private void Poof(Vector3 p)
        {
            var l=DroneLine("Drone expenditure");l.loop=true;l.positionCount=12;l.startWidth=l.endWidth=.12f;l.startColor=l.endColor=new Color(.75f,.75f,.75f,.65f);
            dronePoofs.Add(new DronePoof{visual=l,position=p,life=.3f});
        }
        private void LaunchDrones(WorldTraffic.Npc target,int count,bool hostile)
        {
            if(count<=0)return;
            Vector3 origin=hostile?target.Visual.position:ship.position;
            Vector3 dest=hostile?ship.position:target.Visual.position;
            Vector3 heading=dest-origin;heading.y=0;heading.Normalize();
            int visuals=Mathf.Min(count,100);
            for(int i=0;i<visuals;i++)
            {
                Vector3 dir=Quaternion.Euler(0,Random.Range(-55f,55f),0)*heading;
                var p=origin+dir*1.5f+Vector3.up*.8f;
                var l=DroneLine("Attack drone");PaintDrone(l,p,dir,DroneSpeed);l.enabled=false;
                flyingDrones.Add(new CombatDrone{visual=l,position=p,velocity=dir*DroneSpeed,life=9f,delay=i*.012f,count=count/visuals+(i<count%visuals?1:0),hostile=hostile,target=target});
            }
        }
        private void HitDroneNpc(WorldTraffic.Npc n,int count,Vector3 incomingDirection)
        {
            InitDroneNpc(n);float remaining=count;
            float shield=Mathf.Min(n.CombatShields,remaining);n.CombatShields-=shield;remaining-=shield;n.CombatLastHit=Time.time;
            if(shield>0)ShieldFieldVisual.Ensure(n.Visual,n.Definition).Flash(incomingDirection);
            int used=Mathf.Min(n.CombatDefenders,Mathf.CeilToInt(remaining));n.CombatDefenders-=used;n.CombatDrones-=used;remaining=Mathf.Max(0,remaining-used);
            if(used>0)Poof(n.Visual.position);
            float armour=Mathf.Min(n.CombatArmour,remaining);n.CombatArmour-=armour;remaining-=armour;
            n.CombatHull=Mathf.Max(0,n.CombatHull-remaining);
            if(n.CombatHull<=0){Log(ShipLog.Category.Systems,"Contact "+n.Id+" destroyed.");Poof(n.Visual.position);n.Retired=true;}
            else if(Time.time>=n.CombatNextAttack && n.CombatDrones>n.CombatDefenders && !IsDocked && !relativisticDriveEngaged && droneDurability!=null&&!droneDurability.IsDestroyed)
            {
                int wave=Mathf.Min(n.Definition.droneControlCapacity,n.CombatDrones-n.CombatDefenders);
                n.CombatDrones-=wave;n.CombatNextAttack=Time.time+WaveCooldown;LaunchDrones(n,wave,true);
            }
        }
        private void UpdateDroneCombat()
        {
            EnsureDroneShip();if(droneMaterial==null)return;
            float dt=Time.deltaTime;
            if(autoDefence&&defenders<defenceGoal&&droneStock>defenders&&Time.time>=nextReplenish)
            {defenders=Mathf.Min(defenceGoal,droneStock);nextReplenish=Time.time+.5f;}
            if(worldTraffic!=null)foreach(var n in worldTraffic.Ships)
                if(n.CombatShields>=0&&!n.Retired&&n.CombatHull>0)
                    n.CombatShields=Mathf.Min(n.Definition.shields,n.CombatShields+dt/3f);
            if(droneDurability!=null)
                ShieldFieldVisual.Ensure(ship,activeShipDefinition).Draw(droneDurability.Shields,droneDurability.MaxShields,!IsDocked&&!relativisticDriveEngaged&&!jumpTransitActive);
            if(worldTraffic!=null)foreach(var n in worldTraffic.Ships)
                if(n.Visual!=null&&!n.Retired)
                    ShieldFieldVisual.Ensure(n.Visual,n.Definition).Draw(n.CombatShields<0?n.Definition.shields:n.CombatShields,n.Definition.shields,DroneTargetValid(n));
            int visible=IsDocked||relativisticDriveEngaged||jumpTransitActive?0:Mathf.Min(defenders,60);
            while(defenceVisuals.Count<visible)defenceVisuals.Add(DroneLine("Defensive drone"));
            while(defenceVisuals.Count>visible){int i=defenceVisuals.Count-1;Destroy(defenceVisuals[i].gameObject);defenceVisuals.RemoveAt(i);}
            for(int i=0;i<visible;i++)
            {
                float a=Time.time*.65f+i*2.39996f;float r=activeShipDefinition.visualLength*(.85f+.13f*(i%3))+2;
                Vector3 p=ship.position+new Vector3(Mathf.Cos(a)*r,.9f,Mathf.Sin(a)*r);
                PaintDrone(defenceVisuals[i],p,new Vector3(-Mathf.Sin(a),0,Mathf.Cos(a)),r*.65f);
            }
            for(int i=flyingDrones.Count-1;i>=0;i--)
            {
                var d=flyingDrones[i];d.delay-=dt;if(d.delay>0)continue;d.visual.enabled=true;d.life-=dt;
                bool valid=d.hostile?!IsDocked&&!jumpTransitActive&&!relativisticDriveEngaged&&droneDurability!=null&&!droneDurability.IsDestroyed:DroneTargetValid(d.target);
                if(!valid||d.life<=0){Destroy(d.visual.gameObject);flyingDrones.RemoveAt(i);continue;}
                Vector3 dest=d.hostile?ship.position:d.target.Visual.position;dest.y=d.position.y;
                Vector3 delta=dest-d.position;float radius=Mathf.Max(.6f,(d.hostile?activeShipDefinition.visualLength:d.target.Definition.visualLength)*.35f);
                d.velocity=Vector3.RotateTowards(d.velocity,delta.normalized*DroneSpeed,5f*dt,0);
                Vector3 step=d.velocity*dt;
                float t=Mathf.Clamp01(Vector3.Dot(delta,step)/Mathf.Max(.0001f,step.sqrMagnitude));
                if((delta-step*t).sqrMagnitude<=radius*radius)
                {
                    Poof(d.position+step*t);Destroy(d.visual.gameObject);flyingDrones.RemoveAt(i);
                    if(d.hostile)droneDurability.ApplyDamage(d.count,-d.velocity);else HitDroneNpc(d.target,d.count,-d.velocity);
                    continue;
                }
                d.position+=step;PaintDrone(d.visual,d.position,d.velocity.normalized,DroneSpeed);
            }
            for(int i=dronePoofs.Count-1;i>=0;i--)
            {
                var p=dronePoofs[i];p.life-=dt;if(p.life<=0){Destroy(p.visual.gameObject);dronePoofs.RemoveAt(i);continue;}
                float r=.2f+(1-p.life/.3f)*1.3f;
                for(int j=0;j<12;j++){float a=j*Mathf.PI/6;p.visual.SetPosition(j,p.position+new Vector3(Mathf.Cos(a)*r,.8f,Mathf.Sin(a)*r));}
                p.visual.startColor=p.visual.endColor=new Color(.7f,.7f,.7f,p.life/.3f);
            }
            if(!DroneTargetValid(droneLock)||PowerFactor(2)<=0||Vector3.Distance(ship.position,droneLock.Visual.position)>BaseSensorRange)droneLock=null;
            if(!DroneTargetValid(pendingDroneLock)||PowerFactor(2)<=0||Vector3.Distance(ship.position,pendingDroneLock.Visual.position)>BaseSensorRange){pendingDroneLock=null;droneLockProgress=0;}
            else {droneLockProgress+=dt*PowerFactor(2);if(droneLockProgress>=1){droneLock=pendingDroneLock;pendingDroneLock=null;droneLockProgress=0;}}
        }
        private void DrawDroneSupply(float x,float y,float w)
        {
            EnsureDroneShip();if(activeShipDefinition==null)return;
            int missing=Mathf.Max(0,activeShipDefinition.maximumDrones-droneStock);
            int affordable=(int)System.Math.Min(missing,System.Math.Max(0L,playerCredits/DronePrice));
            GUI.Label(new Rect(x,y,w,24),"Drone stockpile: "+droneStock+" / "+activeShipDefinition.maximumDrones+"   Unit price: "+DronePrice+" ₵");
            bool old=GUI.enabled;GUI.enabled=old&&affordable>0;
            if(GUI.Button(new Rect(x,y+28,w,28),"Purchase "+affordable+" drones — "+(affordable*DronePrice)+" ₵")){playerCredits-=affordable*DronePrice;droneStock+=affordable;}
            GUI.enabled=old;
        }
        private void DrawDroneCombat()
        {
            EnsureDroneShip();if(activeShipDefinition==null)return;
            Rect p=DragPanel(DroneCombatRect(),10,ref dronePanelPosition,0f);
            DrawOpaqueDockingBackground(p);GUI.Box(p,"COMBAT");DrawCollapseButton(p,10);
            float x=p.x+5,y=p.y+18,w=p.width-10;
            float row=Mathf.Min(20,(p.height-20)/10f);
            var compact=new GUIStyle(GUI.skin.label){fontSize=10};
            GUI.Label(new Rect(x,y,w,row),"Drones: "+droneStock+" / "+activeShipDefinition.maximumDrones+"  Free: "+(droneStock-defenders),compact);y+=row;
            GUI.Label(new Rect(x,y,w,row),"Defending: "+defenders+" / "+activeShipDefinition.defensiveDroneCapacity+" ("+defenceGoal+")",compact);y+=row;
            int cap=Mathf.Min(activeShipDefinition.defensiveDroneCapacity,droneStock);
            int goal=Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(x,y,w,row),Mathf.Min(defenceGoal,cap),0,Mathf.Max(1,cap)));
            if(goal!=Mathf.Min(defenceGoal,cap)){defenceGoal=Mathf.Min(goal,cap);defenders=defenceGoal;}y+=row;
            if(GUI.Button(new Rect(x,y,w,row),"Replenish defence")){defenders=Mathf.Min(defenceGoal,droneStock);}y+=row;
            autoDefence=GUI.Toggle(new Rect(x,y,w,row),autoDefence,"Auto-replenish");y+=row;
            if(GUI.Button(new Rect(x,y,w,row),droneLock!=null?"Release lock: "+droneLock.Definition.displayName:pendingDroneLock!=null?"Acquiring lock...":"Lock target"))
            {if(droneLock!=null)droneLock=null;else if(DroneTargetValid(selectedNpc)&&PowerFactor(2)>0){pendingDroneLock=selectedNpc;droneLockProgress=0;}}y+=row;
            if(!DroneTargetValid(droneLock))droneLock=null;
            float range=droneLock==null?0:Vector3.Distance(ship.position,droneLock.Visual.position);
            if(droneLock!=null){InitDroneNpc(droneLock);GUI.Label(new Rect(x,y,w,row),"S "+droneLock.CombatShields.ToString("0")+"  D "+droneLock.CombatDefenders+"  A "+droneLock.CombatArmour.ToString("0")+"  H "+droneLock.CombatHull.ToString("0"),compact);}y+=row;
            int max=Mathf.Min(activeShipDefinition.droneControlCapacity,droneStock-defenders);
            waveSize=Mathf.Clamp(waveSize,1,Mathf.Max(1,max));
            GUI.Label(new Rect(x,y,w,row),"Attack wave: "+Mathf.Min(waveSize,max)+" / "+activeShipDefinition.droneControlCapacity+"  R: "+range.ToString("0"),compact);y+=row;
            waveSize=Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(x,y,w,row),waveSize,1,Mathf.Max(1,max)));y+=row;
            bool old=GUI.enabled;GUI.enabled=old&&max>0&&DroneTargetValid(droneLock)&&range<=DroneRange&&Time.time>=nextWave&&!relativisticDriveEngaged&&!relativisticDriveCharging&&!jumpTransitActive&&droneDurability!=null&&!droneDurability.IsDestroyed;
            if(GUI.Button(new Rect(x,y,w,row),Time.time<nextWave?"Reload "+(nextWave-Time.time).ToString("0.0")+"s":"LAUNCH "+Mathf.Min(waveSize,max)+" DRONES"))
            {int n=Mathf.Min(waveSize,max);droneStock-=n;nextWave=Time.time+WaveCooldown;worldTraffic.Retain(droneLock,WorldTraffic.PersistenceReason.Attack,60);LaunchDrones(droneLock,n,false);}
            GUI.enabled=old;
        }
    }
}