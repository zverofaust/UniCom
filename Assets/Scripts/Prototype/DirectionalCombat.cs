using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private sealed class DirectionalMount
        {
            public AuthoredWeaponMount authored;
            public WeaponMountState state;
            public float bearing, lockTime;
            public int muzzle;
            public WorldTraffic.Npc locked;
        }
        private sealed class DirectionalBattery
        {
            public readonly List<DirectionalMount> mounts=new List<DirectionalMount>();
            public WeaponMagazine magazine;
            public DirectionalBattery(string id)
            {
                var profile=ShipArmament.Load(id);
                magazine=new WeaponMagazine(profile==null?0:profile.magazineCapacity>0?profile.magazineCapacity:Mathf.Max(5f,ShipDefinition.Resolve(id).cargoCapacity*.2f));
                if(profile==null)return;
                var ammo=new HashSet<WeaponAmmo>();
                foreach(var m in profile.mounts){
                    var state=new WeaponMountState(m.ToMount());
                    mounts.Add(new DirectionalMount{authored=m,state=state,bearing=m.bearing});
                    if(state.Definition.Ammo!=WeaponAmmo.None)ammo.Add(state.Definition.Ammo);
                }
                foreach(var a in ammo)magazine.Add(a,magazine.Capacity/ammo.Count);
            }
        }
        private sealed class DirectionalShot
        {
            public Vector3 position,direction;
            public float remaining,delay,damage,speed,turn,beamTime;
            public WorldTraffic.Npc target,owner;
            public LineRenderer line;
        }
        private readonly List<DirectionalShot> directionalShots=new List<DirectionalShot>();
        private readonly Dictionary<WorldTraffic.Npc,DirectionalBattery> directionalNpcBatteries=new Dictionary<WorldTraffic.Npc,DirectionalBattery>();
        private DirectionalBattery directionalPlayer;
        private string directionalShipId;
        private readonly WeaponGroupControls directionalGroups=new WeaponGroupControls();
        private bool DirectionalManual => Keyboard.current!=null&&(Keyboard.current.leftCtrlKey.isPressed||Keyboard.current.rightCtrlKey.isPressed);
        private bool DirectionalMousePoint(out Vector3 point)
        {
            point=Vector3.zero;
            if(Mouse.current==null||Camera.main==null||ship==null)return false;
            var ray=Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
            if(!new Plane(Vector3.up,ship.position).Raycast(ray,out float distance))return false;
            point=ray.GetPoint(distance);return true;
        }
        private void EnsureDirectionalPlayer()
        {
            if(activeShipDefinition==null||directionalShipId==activeShipDefinition.id)return;
            directionalShipId=activeShipDefinition.id;
            directionalPlayer=new DirectionalBattery(directionalShipId);
            directionalGroups.Set(WeaponGroup.Primary,WeaponMode.ManualFire);
            directionalGroups.Set(WeaponGroup.Secondary,WeaponMode.AutonomousFire);
            directionalGroups.Set(WeaponGroup.Tertiary,WeaponMode.AutonomousFire);
        }
        private float DirectionalRange
        {
            get {float range=0;if(directionalPlayer!=null)foreach(var m in directionalPlayer.mounts)range=Mathf.Max(range,m.state.Definition.Range);return range;}
        }
        private static float DirectionalBearing(Transform root,Vector3 direction)
        {
            var local=root.InverseTransformDirection(direction);
            return Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
        }
        private WorldTraffic.Npc DirectionalTarget(Transform root,DirectionalMount m,Vector3 point,bool manual)
        {
            if(worldTraffic==null)return null;
            WorldTraffic.Npc best=null;float score=float.MaxValue;
            foreach(var n in worldTraffic.Ships){
                if(!DroneTargetValid(n)||(!manual&&!engagedNpcs.Contains(n)))continue;
                Vector3 delta=n.Visual.position-root.TransformPoint(m.authored.pivot);
                if(delta.magnitude>m.state.Definition.Range||!m.state.Mount.ContainsBearing(DirectionalBearing(root,delta),manual))continue;
                float d=manual?Vector3.Distance(point,n.Visual.position):delta.magnitude;
                if(manual&&d>Mathf.Max(4,n.Definition.visualLength*.65f))continue;
                if(d<score){score=d;best=n;}
            }
            return best;
        }
        private void TickDirectionalMount(DirectionalBattery battery,DirectionalMount m,Transform root,WorldTraffic.Npc owner,float power,float dt,bool manual,bool enabled,bool trigger,Vector3 aim,WorldTraffic.Npc target)
        {
            var d=m.state.Definition;
            Vector3 origin=root.TransformPoint(m.authored.usePivot||m.authored.flares.Length==0?m.authored.pivot:m.authored.flares[0]);
            Vector3 delta=aim-origin;delta.y=0;
            float bearing=DirectionalBearing(root,delta);
            bool eligible=enabled&&power>0&&delta.sqrMagnitude>.001f&&m.state.Mount.ContainsBearing(bearing,manual);
            m.state.Tick(dt,power,manual&&eligible);
            if(!eligible){m.lockTime=0;m.locked=null;return;}
            m.bearing=Mathf.MoveTowardsAngle(m.bearing,bearing,Mathf.Min(d.Tracking,m.authored.traverse)*power*dt);
            bool guided=d.Kind==WeaponKind.Missile||d.Kind==WeaponKind.Torpedo;
            if(guided){
                if(m.locked!=target){m.locked=target;m.lockTime=0;}
                if(target!=null||owner!=null)m.lockTime+=dt*power;else m.lockTime=0;
                if(m.lockTime<d.AimTime)return;
            }
            if(!trigger||m.state.ReloadRemaining>0||Mathf.Abs(Mathf.DeltaAngle(m.bearing,bearing))>2f||(!manual&&delta.magnitude>d.Range))return;
            int count=d.Kind==WeaponKind.Missile?Mathf.Max(1,m.authored.salvo):1;
            if(!battery.magazine.TryConsume(d.Ammo,d.AmmoVolume*count))return;
            m.state.ReloadRemaining=d.Reload+d.BeamDuration;
            var flares=m.authored.flares;
            int barrels=m.authored.alternating?1:Mathf.Max(1,flares.Length);
            for(int i=0;i<count;i++)for(int j=0;j<barrels;j++){
                int index=m.authored.alternating?m.muzzle++%Mathf.Max(1,flares.Length):j;
                Vector3 local=flares.Length==0?m.authored.pivot:flares[index];
                if(m.authored.usePivot)local=m.authored.pivot+Quaternion.Euler(0,Mathf.DeltaAngle(m.authored.bearing,m.bearing),0)*(local-m.authored.pivot);
                Vector3 p=root.TransformPoint(local);p.y=.8f;
                float spread=manual?m.state.CurrentDispersion:d.Dispersion;
                Vector3 dir=root.rotation*Quaternion.Euler(0,m.bearing+Random.Range(-spread,spread),0)*Vector3.forward;
                var line=DroneLine(d.Kind.ToString());line.positionCount=2;line.enabled=false;
                Color color=d.Ammo==WeaponAmmo.Plasma?new Color(.35f,1f,.5f):d.Ammo==WeaponAmmo.None?Color.cyan:d.Ammo==WeaponAmmo.Kinetic?new Color(1f,.85f,.5f):Color.white;
                line.startColor=line.endColor=color;
                directionalShots.Add(new DirectionalShot{position=p,direction=dir,remaining=d.Range,delay=i*m.authored.salvoInterval,damage=d.Damage/barrels,speed=d.Speed,turn=guided?d.Tracking:0,target=target,owner=owner,line=line,beamTime=d.BeamDuration});
            }
        }
        private readonly List<LineRenderer> directionalAimLines=new List<LineRenderer>();
        private void DrawDirectionalAim(bool visible,Vector3 point)
        {
            int used=0;
            if(visible)foreach(var m in directionalPlayer.mounts){
                if(!directionalGroups.AllowsManual(m.authored.group))continue;
                if(used==directionalAimLines.Count)directionalAimLines.Add(DroneLine("Manual weapon arc"));
                var line=directionalAimLines[used++];line.enabled=true;line.loop=true;line.positionCount=35;line.startWidth=line.endWidth=.16f;
                var origin=ship.TransformPoint(m.authored.pivot);origin.y=1.1f;
                float arc=m.state.Mount.manualArc,range=m.state.Definition.Range;
                var left=origin;var right=origin;
                if(m.authored.flares.Length>0){left=right=ship.TransformPoint(m.authored.flares[0]);foreach(var f in m.authored.flares){var p=ship.TransformPoint(f);if(Vector3.Dot(p-left,ship.right)<0)left=p;if(Vector3.Dot(p-right,ship.right)>0)right=p;}}
                left.y=right.y=origin.y;
                line.SetPosition(0,left);line.SetPosition(34,right);
                for(int j=0;j<=32;j++){float t=j/32f;var dir=ship.rotation*Quaternion.Euler(0,m.authored.bearing-arc*.5f+arc*t,0)*Vector3.forward;line.SetPosition(j+1,Vector3.Lerp(left,right,t)+dir*range);}
                bool eligible=m.state.Mount.ContainsBearing(DirectionalBearing(ship,point-origin),true);
                line.startColor=line.endColor=eligible?new Color(.3f,1f,.6f,.8f):new Color(.5f,.7f,.8f,.5f);
            }
            if(visible){
                if(used==directionalAimLines.Count)directionalAimLines.Add(DroneLine("Manual aim reticle"));
                var line=directionalAimLines[used++];line.enabled=true;line.loop=true;line.positionCount=48;line.startWidth=line.endWidth=.13f;line.startColor=line.endColor=Color.white;
                float radius=1f;foreach(var m in directionalPlayer.mounts)if(directionalGroups.AllowsManual(m.authored.group)&&m.state.Mount.ContainsBearing(DirectionalBearing(ship,point-ship.position),true))radius=Mathf.Max(radius,Vector3.Distance(point,ship.position)*Mathf.Tan(m.state.CurrentDispersion*Mathf.Deg2Rad));
                point.y=1.1f;for(int j=0;j<48;j++){float a=j*Mathf.PI*2/48;line.SetPosition(j,point+new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius));}
            }
            for(int i=used;i<directionalAimLines.Count;i++)directionalAimLines[i].enabled=false;
        }
        private void UpdateDirectionalCombat(float dt)
        {
            EnsureDirectionalPlayer();
            if(directionalPlayer==null||worldTraffic==null)return;
            bool available=!IsDocked&&!jumpTransitActive&&!relativisticDriveEngaged&&!relativisticDriveCharging&&!playerWrecked&&!lifepodActive&&droneDurability!=null&&!droneDurability.IsDestroyed;
            bool manual=DirectionalManual;
            bool hasPoint=DirectionalMousePoint(out var point);
            bool trigger=Mouse.current!=null&&Mouse.current.leftButton.isPressed;
            foreach(var m in directionalPlayer.mounts){
                var mode=directionalGroups.Get(m.authored.group);
                bool isManual=mode==WeaponMode.ManualFire;
                var target=DirectionalTarget(ship,m,point,isManual);
                bool enabled=available&&(isManual?manual&&hasPoint:mode==WeaponMode.AutonomousFire&&target!=null);
                TickDirectionalMount(directionalPlayer,m,ship,null,PowerFactor(4),dt,isManual,enabled,isManual?trigger:true,isManual?point:target!=null?target.Visual.position:ship.position,target);
            }
            DrawDirectionalAim(available&&manual&&hasPoint,point);
            foreach(var n in engagedNpcs){
                if(!available||!DroneTargetValid(n)||Time.time<n.ModuleStunnedUntil||n.Intent==WorldTraffic.CombatIntent.Escape)continue;
                if(!directionalNpcBatteries.TryGetValue(n,out var battery)){battery=new DirectionalBattery(n.Definition.id);directionalNpcBatteries[n]=battery;}
                foreach(var m in battery.mounts)TickDirectionalMount(battery,m,n.Visual,n,1f,dt,false,true,true,ship.position,null);
            }
            for(int i=directionalShots.Count-1;i>=0;i--){
                var shot=directionalShots[i];shot.delay-=dt;if(shot.delay>0)continue;
                if(shot.turn>0){
                    Vector3 dest=shot.owner!=null?ship.position:DroneTargetValid(shot.target)?shot.target.Visual.position:shot.position+shot.direction;
                    Vector3 delta=dest-shot.position;delta.y=0;
                    shot.direction=Vector3.RotateTowards(shot.direction,delta.normalized,shot.turn*Mathf.Deg2Rad*dt,0);
                }
                float distance=shot.speed<=0?shot.remaining:Mathf.Min(shot.remaining,shot.speed*dt);
                Vector3 step=shot.direction*distance;
                WorldTraffic.Npc hit=null;float nearest=2f;
                if(shot.owner==null){
                    foreach(var n in worldTraffic.Ships){
                        if(!DroneTargetValid(n))continue;
                        if(DirectionalIntersection(shot.position,step,n.Visual.position,n.Definition.visualLength,out float t)&&t<nearest){nearest=t;hit=n;}
                    }
                }else if(available&&DirectionalIntersection(shot.position,step,ship.position,activeShipDefinition.visualLength,out float t))nearest=t;
                bool impact=nearest<=1f;
                Vector3 end=shot.position+step*(impact?nearest:1f);
                shot.line.enabled=true;shot.line.SetPosition(0,shot.speed<=0?shot.position:end-shot.direction*Mathf.Min(2f,distance));shot.line.SetPosition(1,end);
                if(impact){
                    if(hit!=null){
                        if(engagedNpcs.Add(hit)){worldTraffic.Retain(hit,WorldTraffic.PersistenceReason.Attack,60);if(hit.TestEnemy)hit.TestAggressive=true;if(hit.Authority!=WorldTraffic.Organization.None)worldTraffic.ReportPlayerCrime(hit,ship.position,2);}
                        HitDroneNpc(hit,shot.damage,-shot.direction);
                    }else if(shot.owner!=null)droneDurability.ApplyDamage(shot.damage,-shot.direction);
                }
                shot.position=end;shot.remaining-=distance;
                if(impact||shot.remaining<=0){Destroy(shot.line.gameObject,.08f);directionalShots.RemoveAt(i);}
            }
        }
        private static bool DirectionalIntersection(Vector3 start,Vector3 step,Vector3 center,float length,out float t)
        {
            Vector3 delta=center-start;delta.y=0;
            t=Mathf.Clamp01(Vector3.Dot(delta,step)/Mathf.Max(.0001f,step.sqrMagnitude));
            return (delta-step*t).sqrMagnitude<=Mathf.Pow(Mathf.Max(.6f,length*.35f),2);
        }
        private void DrawDirectionalCombat()
        {
            EnsureDirectionalPlayer();if(directionalPlayer==null)return;
            Rect p=DroneCombatRect();DrawOpaqueDockingBackground(p);GUI.Box(p,GUIContent.none);
            float x=p.x+4,y=p.y+2,w=p.width-8,row=Mathf.Min(24,(p.height-4)/6f);
            var style=new GUIStyle(GUI.skin.button){fontSize=10,padding=new RectOffset(0,0,0,0)};
            GUI.Label(new Rect(x,y,w,row),"WEAPON CONTROL");y+=row;
            for(int i=0;i<3;i++){
                var group=(WeaponGroup)i;bool populated=directionalPlayer.mounts.Exists(m=>m.authored.group==group);
                GUI.Label(new Rect(x,y,w*.32f,row),group.ToString(),new GUIStyle(GUI.skin.label){fontSize=10});
                bool old=GUI.enabled;GUI.enabled=old&&populated;
                for(int j=0;j<3;j++){var mode=(WeaponMode)j;var rect=new Rect(x+w*.32f+j*w*.226f,y,w*.226f-1,row);if(GUI.Toggle(rect,directionalGroups.Get(group)==mode,new GUIContent(j==0?"Hold":j==1?"Manual":"Auto",mode.ToString()),style))directionalGroups.Set(group,mode);}
                GUI.enabled=old;y+=row;
            }
            GUI.Label(new Rect(x,y,w,row),"Magazine "+directionalPlayer.magazine.Used.ToString("0.0")+" / "+directionalPlayer.magazine.Capacity.ToString("0.0"));y+=row;
            GUI.Label(new Rect(x,y,w,row),systemPower[4]==0?"Fire control offline":"CTRL + LMB: manual fire",new GUIStyle(GUI.skin.label){fontSize=10});
        }
    }
}
