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
            public float beamRemaining, outsideManualTime=3f;
            public WorldTraffic.Npc locked;
            public List<DirectionalMount> envelope;
            // Set from the ship's Fire Control power before the mount is used.
            public float rangeScale=1f;
            public float Range=>state.Definition.Range*rangeScale;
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
                BuildEnvelopes(mounts);
            }
        }
        private sealed class DirectionalShot
        {
            public Vector3 position,direction,localOrigin;
            public WeaponKind kind;
            public float visualLength,beamDuration;
            public Transform root;
            public DirectionalMount mount;
            public bool manualBeam,audioStarted,playAudio,protectObserver;
            public AudioSource beamAudio;
            public float localBearing;
            public Vector3 muzzleLocal;
            public float remaining,delay,damage,speed,turn,beamTime;
            public WorldTraffic.Npc target,owner;
            // The ship the player had selected when firing; the shot may hit it even if neutral.
            public WorldTraffic.Npc deliberate;
            public GalaxyChunkPrototype.Body stationTarget;
            public LineRenderer line,core;
            public SpriteRenderer glow,hitGlow;
            public TrailRenderer smoke;
            public float launchTime,launchSpread,spreadDuration,impactFxAt;
        }
        private readonly List<DirectionalShot> directionalShots=new List<DirectionalShot>();
        private readonly Dictionary<WorldTraffic.Npc,DirectionalBattery> directionalNpcBatteries=new Dictionary<WorldTraffic.Npc,DirectionalBattery>();
        private DirectionalBattery directionalPlayer;
        private readonly Dictionary<string,DirectionalBattery> playerMagazineCache=new Dictionary<string,DirectionalBattery>();
        private string directionalShipId;
        private readonly WeaponGroupControls directionalGroups=new WeaponGroupControls();
        // Weapons are completely disabled while the cloak is active (#76): no manual, autonomous or guided fire.
        private bool DirectionalManual => !freecamActive&&!ModuleActive("cloak")&&Keyboard.current!=null&&(Keyboard.current.leftCtrlKey.isPressed||Keyboard.current.rightCtrlKey.isPressed);
        private bool DirectionalMousePoint(out Vector3 point)
        {
            point=Vector3.zero;
            if(freecamActive||Mouse.current==null||Camera.main==null||ship==null)return false;
            var ray=Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
            if(!new Plane(Vector3.up,ship.position).Raycast(ray,out float distance))return false;
            point=ray.GetPoint(distance);return true;
        }
        private void EnsureDirectionalPlayer()
        {
            if(activeShipDefinition==null||directionalShipId==activeShipDefinition.id)return;
            directionalShipId=activeShipDefinition.id;
            if(!playerMagazineCache.TryGetValue(directionalShipId,out directionalPlayer)){directionalPlayer=new DirectionalBattery(directionalShipId);playerMagazineCache[directionalShipId]=directionalPlayer;}
            directionalGroups.Set(WeaponGroup.Primary,WeaponMode.ManualFire);
            directionalGroups.Set(WeaponGroup.Secondary,WeaponMode.ManualFire);
            directionalGroups.Set(WeaponGroup.Tertiary,WeaponMode.AutonomousFire);
        }
        private float DirectionalRange
        {
            get {float range=0;if(directionalPlayer!=null)foreach(var m in directionalPlayer.mounts)range=Mathf.Max(range,m.state.Definition.Range);return range*ReactorRules.Weapon(systemPower[4]);}
        }
        private static float DirectionalBearing(Transform root,Vector3 direction)
        {
            var local=root.InverseTransformDirection(direction);
            return Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
        }
        private static Vector3 MountOrigin(DirectionalMount m)=>m.authored.usePivot||m.authored.flares==null||m.authored.flares.Length==0?m.authored.pivot:m.authored.flares[0];
        private static List<Vector2> ArcPolygon(DirectionalMount m,bool manual)
        {
            float arc=manual?m.state.Mount.manualArc:m.authored.arc,range=m.state.Definition.Range;
            var p=MountOrigin(m);var list=new List<Vector2>();
            if(arc<359.99f)list.Add(new Vector2(p.x,p.z));
            for(int i=0;i<=48;i++){float angle=(m.authored.bearing-arc*.5f+arc*i/48f)*Mathf.Deg2Rad;list.Add(new Vector2(p.x+Mathf.Sin(angle)*range,p.z+Mathf.Cos(angle)*range));}
            return list;
        }
        private static bool PointInArcPolygon(List<Vector2> poly,Vector2 p)
        {
            bool inside=false;
            for(int i=0,j=poly.Count-1;i<poly.Count;j=i++){
                Vector2 a=poly[i],b=poly[j];
                if((a.y>p.y)!=(b.y>p.y)&&p.x<(b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x)inside=!inside;
            }
            return inside;
        }
        private static float ArcCross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
        private static bool ArcsOverlap(DirectionalMount a,DirectionalMount b)
        {
            var x=ArcPolygon(a,false);var y=ArcPolygon(b,false);
            foreach(var p in x)if(PointInArcPolygon(y,p))return true;
            foreach(var p in y)if(PointInArcPolygon(x,p))return true;
            for(int i=0;i<x.Count;i++)for(int j=0;j<y.Count;j++){
                Vector2 p=x[i],r=x[(i+1)%x.Count]-p,q=y[j],v=y[(j+1)%y.Count]-q;
                float d=ArcCross(r,v);if(Mathf.Abs(d)<.00001f)continue;
                float t=ArcCross(q-p,v)/d,u=ArcCross(q-p,r)/d;if(t>=0&&t<=1&&u>=0&&u<=1)return true;
            }
            return (MountOrigin(a)-MountOrigin(b)).sqrMagnitude<.00001f;
        }
        private static void BuildEnvelopes(List<DirectionalMount> mounts)
        {
            foreach(var m in mounts)m.envelope=new List<DirectionalMount>{m};
            for(int i=0;i<mounts.Count;i++)for(int j=i+1;j<mounts.Count;j++){
                var a=mounts[i];var b=mounts[j];
                if(a.envelope==b.envelope||a.authored.weapon!=b.authored.weapon||a.authored.group!=b.authored.group||a.authored.bearing!=b.authored.bearing||a.authored.arc!=b.authored.arc||!ArcsOverlap(a,b))continue;
                var old=b.envelope;foreach(var member in old){a.envelope.Add(member);member.envelope=a.envelope;}
            }
        }
        private static void EnvelopeEnds(DirectionalMount m,out Vector3 left,out Vector3 right)
        {
            left=right=MountOrigin(m);
            Vector3 axis=Quaternion.Euler(0,m.authored.bearing,0)*Vector3.right;
            foreach(var member in m.envelope){
                var p=MountOrigin(member);if(Vector3.Dot(p-left,axis)<0)left=p;if(Vector3.Dot(p-right,axis)>0)right=p;
                if(member.authored.flares!=null)foreach(var f in member.authored.flares){if(Vector3.Dot(f-left,axis)<0)left=f;if(Vector3.Dot(f-right,axis)>0)right=f;}
            }
        }
        private static bool EnvelopeContains(Transform root,DirectionalMount m,Vector3 point,bool manual,bool limitRange=true)
        {
            EnvelopeEnds(m,out var left,out var right);
            Vector3 p=root.InverseTransformPoint(point);p.y=0;left.y=right.y=0;
            Vector3 span=right-left;
            float t=Mathf.Clamp01(Vector3.Dot(p-left,span)/Mathf.Max(.00001f,span.sqrMagnitude));
            Vector3 delta=p-Vector3.Lerp(left,right,t);
            float bearing=Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg;
            return (!limitRange||delta.magnitude<=m.Range)&& (delta.sqrMagnitude<.00001f||m.state.Mount.ContainsBearing(bearing,manual));
        }
        private WorldTraffic.Npc DirectionalTarget(Transform root,DirectionalMount m,Vector3 point,bool manual)
        {
            if(worldTraffic==null)return null;
            WorldTraffic.Npc best=null;float score=float.MaxValue;
            foreach(var n in worldTraffic.Ships){
                if(!CombatTargetValid(n)||(!manual&&(n.HailRestrained||!engagedNpcs.Contains(n))))continue;
                Vector3 delta=n.Visual.position-root.TransformPoint(m.authored.pivot);
                if(!EnvelopeContains(root,m,n.Visual.position,manual))continue;
                float d=manual?Vector3.Distance(point,n.Visual.position):delta.magnitude;
                if(manual&&d>Mathf.Max(4,n.Definition.visualLength*.65f))continue;
                if(d<score){score=d;best=n;}
            }
            return best;
        }
        private static Vector3 LeadDirectionalTarget(Vector3 origin,Vector3 target,Vector3 targetVelocity,float speed)
        {
            if(speed<=0)return target;
            Vector3 r=target-origin;r.y=0;targetVelocity.y=0;
            float a=targetVelocity.sqrMagnitude-speed*speed,b=2*Vector3.Dot(r,targetVelocity),c=r.sqrMagnitude;
            float t=0,disc=b*b-4*a*c;
            if(Mathf.Abs(a)<.001f){if(Mathf.Abs(b)>.001f)t=-c/b;}
            else if(disc>=0){float x=(-b-Mathf.Sqrt(disc))/(2*a),y=(-b+Mathf.Sqrt(disc))/(2*a);t=x>0&&y>0?Mathf.Min(x,y):Mathf.Max(x,y);}
            return target+targetVelocity*Mathf.Clamp(t,0,10);
        }
        private void TickDirectionalMount(DirectionalBattery battery,DirectionalMount m,Transform root,WorldTraffic.Npc owner,float power,float dt,bool manual,bool enabled,bool trigger,Vector3 aim,WorldTraffic.Npc target,GalaxyChunkPrototype.Body stationTarget=null)
        {
            var d=m.state.Definition;
            Vector3 origin=root.TransformPoint(m.authored.usePivot||m.authored.flares.Length==0?m.authored.pivot:m.authored.flares[0]);
            if(!manual&&d.Kind!=WeaponKind.Missile&&d.Kind!=WeaponKind.Torpedo){if(target!=null)aim=LeadDirectionalTarget(origin,aim,target.Velocity,d.Speed);else if(owner!=null&&(aim-ship.position).sqrMagnitude<.01f)aim=LeadDirectionalTarget(origin,aim,velocity,d.Speed);}
            Vector3 delta=aim-origin;delta.y=0;
            float bearing=DirectionalBearing(root,delta);
            bool eligible=enabled&&power>0&&delta.sqrMagnitude>.001f&&EnvelopeContains(root,m,aim,manual,!manual);
            if(m.beamRemaining>0){m.beamRemaining=Mathf.Max(0,m.beamRemaining-dt);return;}
            m.state.Tick(dt,power,manual&&eligible);
            if(!eligible){m.lockTime=0;m.locked=null;return;}
            m.bearing=Mathf.MoveTowardsAngle(m.bearing,bearing,Mathf.Min(d.Tracking,m.authored.traverse)*power*dt);
            bool guided=d.Kind==WeaponKind.Missile||d.Kind==WeaponKind.Torpedo;
            if(guided){
                if(m.locked!=target){m.locked=target;m.lockTime=0;}
                if(target!=null||owner!=null)m.lockTime+=dt*power;else m.lockTime=0;
                if(m.lockTime<d.AimTime)return;
            }
            if(!trigger||m.state.ReloadRemaining>0||(!guided&&Mathf.Abs(Mathf.DeltaAngle(m.bearing,bearing))>2f))return;
            if(owner!=null&&target!=null&&owner.EventParticipant&&target.EventParticipant&&
                owner.EventSystem<0&&target.EventSystem<0&&owner.EventOutlaw!=target.EventOutlaw)owner.BattleShotFired=true;
            bool protectObserver=owner!=null&&(owner.EventParticipant||owner.Incident?.Suspect?.EventOutlaw==true)&&
                !owner.RaidRetaliates;
            int count=d.Kind==WeaponKind.Missile?Mathf.Max(1,m.authored.salvo):1;
            // Range dominates salvo spread; tube count contributes a smaller correction.
            float rangeFraction=Mathf.Clamp01(delta.magnitude/m.Range);
            float tubeFraction=Mathf.Clamp01((count-1)/19f);
            float missileSpread=Mathf.Lerp(5f,42f,Mathf.Pow(rangeFraction,.85f)*Mathf.Lerp(.75f,1f,tubeFraction));
            float missileLaunchTime=Mathf.Lerp(.015f,.08f,rangeFraction);
            float missileSpreadTime=Mathf.Lerp(.015f,.10f,rangeFraction);
            float torpedoSpread=Mathf.Lerp(1.5f,8f,rangeFraction);
            float torpedoLaunchTime=Mathf.Lerp(.01f,.045f,rangeFraction);
            float torpedoSpreadTime=Mathf.Lerp(.01f,.035f,rangeFraction);
            // Unlimited ammunition during combat development.
            m.state.ReloadRemaining=d.Reload;
            m.beamRemaining=d.BeamDuration;
            var flares=m.authored.flares;
            int barrels=m.authored.alternating?1:Mathf.Max(1,flares.Length);
            // Muzzles that fire together each deal 75% of the weapon's damage.
            float damagePerMuzzle=barrels>1?d.Damage*.75f:d.Damage;
            bool turretLaunch=guided&&FullCircleMount(m);
            for(int i=0;i<count;i++)for(int j=0;j<barrels;j++){
                int index=m.authored.alternating?m.muzzle++%Mathf.Max(1,flares.Length):j;
                Vector3 local=flares.Length==0?m.authored.pivot:flares[index];
                if(m.authored.usePivot&&(!guided||turretLaunch))local=m.authored.pivot+Quaternion.Euler(0,Mathf.DeltaAngle(m.authored.bearing,guided?bearing:m.bearing),0)*(local-m.authored.pivot);
                Vector3 p=root.TransformPoint(local);p.y=.8f;
                float spread=manual?m.state.CurrentDispersion:d.Dispersion/power;
                Vector3 dir=root.rotation*Quaternion.Euler(0,guided?m.authored.bearing:m.bearing+Random.Range(-spread,spread),0)*Vector3.forward;
                if(turretLaunch)dir=FlatDirection(p,aim,dir);
                var line=CombatLine(d.Kind.ToString());line.positionCount=2;line.enabled=false;
                ConfigureDirectionalVisual(line,d.Kind,out float tracerLength);

                directionalShots.Add(new DirectionalShot{position=p,direction=dir,launchTime=d.Kind==WeaponKind.Missile?missileLaunchTime:guided?torpedoLaunchTime:0f,spreadDuration=d.Kind==WeaponKind.Missile?missileSpreadTime:torpedoSpreadTime,launchSpread=d.Kind==WeaponKind.Missile?((i+j)%2==0?1f:-1f)*Random.Range(missileSpread*.25f,missileSpread):guided?(Random.value<.5f?-1f:1f)*Random.Range(torpedoSpread*.25f,torpedoSpread):0f,playAudio=j==0,kind=d.Kind,root=root,mount=m,manualBeam=manual,localBearing=DirectionalBearing(root,dir),muzzleLocal=flares.Length==0?m.authored.pivot:flares[index],localOrigin=root.InverseTransformPoint(p),visualLength=tracerLength,beamDuration=d.BeamDuration,remaining=m.Range,deliberate=owner==null?selectedNpc:null,delay=i*m.authored.salvoInterval*.5f,damage=damagePerMuzzle,speed=d.Speed,turn=guided?d.Tracking:0,target=target,owner=owner,stationTarget=stationTarget,protectObserver=protectObserver,line=line,beamTime=d.BeamDuration});
            }
        }
        private void ConfigureDirectionalVisual(LineRenderer line,WeaponKind kind,out float length)
        {
            Color color;float width;
            switch(kind){
                case WeaponKind.Flak:color=new Color(1,.85f,.35f);width=.12f;length=.7f;break;
                case WeaponKind.Gauss:color=new Color(1,.95f,.7f);width=.18f;length=2.4f;break;
                case WeaponKind.PlasmaBlaster:color=new Color(.25f,1,.5f);width=.45f;length=1.1f;break;
                case WeaponKind.Laser:color=new Color(1,.2f,.15f);width=.22f;length=0;break;
                case WeaponKind.PlasmaCannon:color=new Color(.3f,.8f,1);width=.85f;length=2;break;
                case WeaponKind.Railgun:color=new Color(.65f,.85f,1);width=.24f;length=9;break;
                case WeaponKind.Missile:color=new Color(1,.65f,.25f);width=.25f;length=3;break;
                case WeaponKind.Torpedo:color=new Color(1,.3f,.15f);width=.55f;length=5;break;
                case WeaponKind.MassDriver:color=new Color(1,.95f,.75f);width=.6f;length=15;break;
                default:color=new Color(.55f,.35f,1);width=1.1f;length=0;break;
            }
            width*=2.2f;length*=1.8f;
            // Above ship sprites (20) wherever the two overlap.
            line.sortingOrder=24;
            line.startWidth=width;line.endWidth=kind==WeaponKind.Laser||kind==WeaponKind.ParticleLance?width:width*.15f;line.startColor=color;line.endColor=new Color(color.r,color.g,color.b,kind==WeaponKind.Laser||kind==WeaponKind.ParticleLance?1:.15f);
        }
        private void DirectionalFlash(Vector3 p,Vector3 direction,Color color,float width)
        {
            var l=CombatLine("Weapon flash");
            l.sortingOrder=24;
            l.positionCount=2;l.startWidth=width*2;l.endWidth=0;l.startColor=color;l.endColor=new Color(color.r,color.g,color.b,0);l.SetPosition(0,p);l.SetPosition(1,p+direction*Mathf.Max(.6f,width*4));Destroy(l.gameObject,.12f);
        }
        private readonly List<MeshFilter> directionalArcMeshes=new List<MeshFilter>();
        private Material directionalArcMaterial;
        private LineRenderer directionalReticle;
        private void DrawDirectionalAim(bool visible,Vector3 point)
        {
            int used=0;
            if(visible)foreach(var m in directionalPlayer.mounts){
                if(!directionalGroups.AllowsManual(m.authored.group)||m.envelope[0]!=m)continue;
                if(directionalArcMaterial==null)directionalArcMaterial=new Material(Shader.Find("Sprites/Default"));
                if(used==directionalArcMeshes.Count){
                    var go=new GameObject("Manual weapon envelope");go.transform.SetParent(transform,false);
                    var mf=go.AddComponent<MeshFilter>();mf.mesh=new Mesh();mf.mesh.MarkDynamic();
                    var mr=go.AddComponent<MeshRenderer>();mr.sharedMaterial=directionalArcMaterial;mr.sortingOrder=2;
                    directionalArcMeshes.Add(mf);
                }
                var filter=directionalArcMeshes[used++];filter.gameObject.SetActive(true);
                EnvelopeEnds(m,out var left,out var right);
                float arc=m.state.Mount.manualArc,range=m.Range;
                bool eligible=EnvelopeContains(ship,m,point,true,false);
                Color color=eligible?new Color(.3f,1f,.6f,.032f):new Color(.35f,.35f,.35f,.018f);
                const int rings=9;
                var vertices=new Vector3[49*rings];var colors=new Color[vertices.Length];var triangles=new int[48*(rings-1)*6];
                for(int j=0;j<=48;j++){
                    float t=j/48f;Vector3 origin=Vector3.Lerp(left,right,t);
                    Vector3 dir=Quaternion.Euler(0,m.authored.bearing-arc*.5f+arc*t,0)*Vector3.forward;
                    for(int k=0;k<rings;k++){
                        float fraction=k/(float)(rings-1);
                        int index=j*rings+k;
                        Vector3 p=ship.TransformPoint(origin+dir*range*fraction);p.y=1.1f;
                        vertices[index]=filter.transform.InverseTransformPoint(p);
                        float fade=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.35f,1f,fraction));
                        colors[index]=new Color(color.r,color.g,color.b,color.a*fade);
                    }
                    if(j<48)for(int k=0;k<rings-1;k++){
                        int i=(j*(rings-1)+k)*6,v=j*rings+k;
                        triangles[i]=v;triangles[i+1]=v+1;triangles[i+2]=v+rings;
                        triangles[i+3]=v+1;triangles[i+4]=v+rings+1;triangles[i+5]=v+rings;
                    }
                }
                var mesh=filter.mesh;mesh.Clear();mesh.vertices=vertices;mesh.colors=colors;mesh.triangles=triangles;mesh.RecalculateBounds();
            }
            for(int i=used;i<directionalArcMeshes.Count;i++)directionalArcMeshes[i].gameObject.SetActive(false);
            if(visible){
                if(directionalReticle==null)directionalReticle=CombatLine("Manual aim reticle");
                var line=directionalReticle;line.enabled=true;line.loop=true;line.positionCount=48;line.startWidth=line.endWidth=.13f;line.startColor=line.endColor=Color.white;
                float radius=1f;foreach(var m in directionalPlayer.mounts)if(directionalGroups.AllowsManual(m.authored.group)&&EnvelopeContains(ship,m,point,true,false))radius=Mathf.Max(radius,Vector3.Distance(point,ship.position)*Mathf.Tan(m.state.CurrentDispersion*Mathf.Deg2Rad));
                point.y=1.1f;for(int j=0;j<48;j++){float angle=j*Mathf.PI*2/48;line.SetPosition(j,point+new Vector3(Mathf.Cos(angle)*radius,0,Mathf.Sin(angle)*radius));}
            }else if(directionalReticle!=null)directionalReticle.enabled=false;
        }
        private bool directionalHudPress;
        private bool DirectionalFireInput()
        {
            var mouse=Mouse.current;if(freecamActive||mouse==null)return false;
            if(!mouse.leftButton.isPressed){directionalHudPress=false;return false;}
            Vector2 p=mouse.position.ReadValue();p.y=Screen.height-p.y;
            // Holding CTRL gives aiming priority: the interface is ignored by the cursor.
            bool blocked=!DirectionalManual&&WeaponPointerOverHud(p);
            if(mouse.leftButton.wasPressedThisFrame&&blocked)directionalHudPress=true;
            return !blocked&&!directionalHudPress;
        }
        private void UpdateDirectionalCombat(float dt)
        {
            UpdateWeaponAudio();
            EnsureDirectionalPlayer();
            if(directionalPlayer==null||worldTraffic==null)return;
            bool available=!ModuleActive("cloak")&&!IsDocked&&!jumpTransitActive&&!relativisticDriveEngaged&&!relativisticDriveCharging&&!playerWrecked&&!lifepodActive&&playerDurability!=null&&!playerDurability.IsDestroyed;
            // Digits typed into a Cargo Transfer amount are not weapon commands.
            if(!freecamActive&&Keyboard.current!=null&&!IsDocked&&!(CargoTransferOpen&&GUIUtility.keyboardControl!=0)){
                if(Keyboard.current.digit1Key.wasPressedThisFrame)CycleDirectionalGroup(WeaponGroup.Primary);
                if(Keyboard.current.digit2Key.wasPressedThisFrame)CycleDirectionalGroup(WeaponGroup.Secondary);
                if(Keyboard.current.digit3Key.wasPressedThisFrame)CycleDirectionalGroup(WeaponGroup.Tertiary);
            }
            bool manual=DirectionalManual;
            bool hasPoint=DirectionalMousePoint(out var point);
            bool trigger=DirectionalFireInput();
            foreach(var m in directionalPlayer.mounts)m.rangeScale=ReactorRules.WeaponReach(systemPower[4]);
            foreach(var m in directionalPlayer.mounts){
                var mode=directionalGroups.Get(m.authored.group);
                if(GuidedKind(m.state.Definition.Kind))
                {
                    TickPlayerGuidedMount(m,mode,available,manual,trigger,dt);
                    continue;
                }
                Vector3 originForAim=ship.TransformPoint(m.authored.usePivot||m.authored.flares.Length==0?m.authored.pivot:m.authored.flares[0]);
                bool cursorInArc=manual&&hasPoint&&EnvelopeContains(ship,m,point,true,false);
                m.outsideManualTime=cursorInArc?0:Mathf.Min(3f,m.outsideManualTime+dt);
                bool isManual=mode==WeaponMode.ManualFire&&cursorInArc;
                bool auto=mode==WeaponMode.AutonomousFire||mode==WeaponMode.ManualFire&&m.outsideManualTime>=3f;
                var target=DirectionalTarget(ship,m,point,isManual);
                Vector3 aim=isManual?point:target!=null?target.Visual.position:ship.position;
                bool intercept=false;
                if(auto&&m.state.Definition.Kind==WeaponKind.Flak){float best=m.Range;foreach(var incoming in directionalShots){if(incoming.owner==null||incoming.turn<=0||incoming.delay>0||incoming.remaining<=0)continue;Vector3 origin=ship.TransformPoint(m.authored.pivot);float dist=Vector3.Distance(origin,incoming.position);if(dist>=best||!EnvelopeContains(ship,m,incoming.position,false))continue;best=dist;aim=LeadDirectionalTarget(origin,incoming.position,incoming.direction*incoming.speed,m.state.Definition.Speed);intercept=true;}}
                bool enabled=available&&(isManual?manual&&hasPoint:auto&&(target!=null||intercept));
                TickDirectionalMount(directionalPlayer,m,ship,null,ReactorRules.Weapon(systemPower[4]),dt,isManual,enabled,isManual?trigger:true,aim,intercept?null:target);
            }
            DrawDirectionalAim(available&&manual&&hasPoint,point);
            var stale=new List<WorldTraffic.Npc>();
            foreach(var pair in directionalNpcBatteries)if(pair.Key.Retired)stale.Add(pair.Key);
            foreach(var n in stale)directionalNpcBatteries.Remove(n);
            foreach(var n in worldTraffic.Ships){
                if(!CombatTargetValid(n)||n.HailRestrained||n.SecurityTravel||n.Relativistic||Time.time<n.ModuleStunnedUntil||n.ModuleTowed)continue;
                if(!n.CanRespondToCombat)
                {
                    // An incoming targeted guided weapon can be recognized before impact, without reporting a crime.
                    if(!n.ReactionPending)foreach(var incoming in directionalShots)
                    {
                        if(incoming.target!=n||incoming.turn<=0||incoming.delay>0||incoming.remaining<=0||incoming.owner==n)continue;
                        if(incoming.owner!=null&&(incoming.owner.Retired||WorldTraffic.CombatAllies(n,incoming.owner)))continue;
                        if(Vector3.Distance(n.Position,incoming.position)>Mathf.Min(n.Definition.sensorRange,n.FireRange))continue;
                        worldTraffic.NoticeNpcThreat(n,incoming.owner,false);break;
                    }
                    // Existing mounts still tick reloads/beam timers with firing disabled.
                }
                var opponent=n.CombatOpponent;
                bool npcTarget=WorldTraffic.ContactAvailable(opponent);
                var stationTarget=WorldTraffic.RaidStationTarget(n);
                bool playerTarget=!npcTarget&&available&&NpcTargetsPlayer(n)&&(!ModuleActive("cloak")||Vector3.Distance(n.Position,ship.position)<=WorldTraffic.CloakDecloakRadius);
                bool attack=n.CanRespondToCombat&&(npcTarget&&CombatTargetValid(opponent)||playerTarget||stationTarget!=null)&&n.Intent!=WorldTraffic.CombatIntent.Escape&&(n.Incident==null||n.Incident.Contact);
                if(!attack&&!directionalNpcBatteries.ContainsKey(n))continue;
                if(!directionalNpcBatteries.TryGetValue(n,out var battery)){battery=new DirectionalBattery(n.Definition.id);directionalNpcBatteries[n]=battery;}
                Vector3 targetPoint=npcTarget&&opponent.Visual!=null?opponent.Visual.position:stationTarget!=null?stationTarget.Position:ship.position;
                foreach(var m in battery.mounts)m.rangeScale=ReactorRules.WeaponReach(n.FirePower);
                foreach(var m in battery.mounts){
                    Vector3 aim=targetPoint;var target=npcTarget?opponent:null;bool enabled=attack;
                    var mountStation=stationTarget;
                    if(n.CanRespondToCombat&&m.authored.weapon==WeaponKind.Flak&&n.Intent!=WorldTraffic.CombatIntent.Escape){
                        float best=m.Range;
                        foreach(var incoming in directionalShots){
                            if(incoming.owner==n||incoming.turn<=0||incoming.delay>0||incoming.remaining<=0)continue;
                            if(incoming.target!=n)continue;
                            float dist=Vector3.Distance(n.Position,incoming.position);
                            if(dist>=best||!EnvelopeContains(n.Visual,m,incoming.position,false))continue;
                            best=dist;aim=LeadDirectionalTarget(n.Position,incoming.position,incoming.direction*incoming.speed,m.state.Definition.Speed);target=null;mountStation=null;enabled=true;
                        }
                    }
                    TickDirectionalMount(battery,m,n.Visual,n,ReactorRules.Weapon(n.FirePower),dt,false,enabled,true,aim,target,mountStation);
                }
            }
            for(int i=directionalShots.Count-1;i>=0;i--){
                var shot=directionalShots[i];if(shot.remaining<=0){FinishShotFx(shot);directionalShots.RemoveAt(i);continue;}shot.delay-=dt;if(shot.delay>0)continue;
                if(!shot.audioStarted){shot.audioStarted=true;if(shot.root!=null){shot.position=shot.root.TransformPoint(shot.localOrigin);if(GuidedKind(shot.kind))shot.direction=GuidedLaunchDirection(shot);}InitializeShotFx(shot);if(shot.beamDuration<=0)DirectionalFlash(shot.position,shot.direction,shot.line.startColor,Mathf.Max(.15f,shot.line.startWidth)*(PlasmaKind(shot.kind)?.55f:1f));if(shot.playAudio){var voice=PlayWeaponAudio(shot.kind,shot.position,shot.root,shot.beamDuration,shot.owner==null);if(shot.beamDuration>0)shot.beamAudio=voice;}}
                if(shot.turn>0&&shot.launchTime>0){shot.launchTime-=dt;if(shot.launchTime<=0){shot.direction=Quaternion.Euler(0,shot.launchSpread,0)*shot.direction;shot.launchTime=-shot.spreadDuration;}}
                else if(shot.turn>0&&shot.launchTime<0){shot.launchTime=Mathf.Min(0,shot.launchTime+dt);}
                else if(shot.turn>0){
                    Vector3 dest=shot.stationTarget!=null?shot.stationTarget.Position:CombatTargetValid(shot.target)?shot.target.Visual.position:shot.owner!=null&&shot.target==null&&available&&!shot.protectObserver?ship.position:shot.position+shot.direction;
                    Vector3 delta=dest-shot.position;delta.y=0;
                    shot.direction=Vector3.RotateTowards(shot.direction,delta.normalized,shot.turn*Mathf.Deg2Rad*dt,0);
                }
                bool beam=shot.beamDuration>0;
                if(beam){
                    if(shot.root==null||shot.owner==null&&!available||shot.owner!=null&&!CombatTargetValid(shot.owner)){if(shot.beamAudio!=null)shot.beamAudio.Stop();Destroy(shot.line.gameObject);directionalShots.RemoveAt(i);continue;}
                    var m=shot.mount;var pivot=shot.root.TransformPoint(m.authored.pivot);
                    float desired=shot.localBearing;
                    if(shot.owner==null&&shot.manualBeam&&manual&&hasPoint&&EnvelopeContains(shot.root,m,point,true,false))desired=DirectionalBearing(shot.root,point-pivot);
                    else if(!shot.manualBeam&&CombatTargetValid(shot.target)&&EnvelopeContains(shot.root,m,shot.target.Visual.position,false))desired=DirectionalBearing(shot.root,shot.target.Visual.position-pivot);
                    else if(shot.stationTarget!=null&&EnvelopeContains(shot.root,m,shot.stationTarget.Position,false))desired=DirectionalBearing(shot.root,shot.stationTarget.Position-pivot);
                    else if(shot.stationTarget==null&&shot.owner!=null&&shot.target==null&&available&&!shot.protectObserver&&EnvelopeContains(shot.root,m,ship.position,false))desired=DirectionalBearing(shot.root,ship.position-pivot);
                    shot.localBearing=Mathf.MoveTowardsAngle(shot.localBearing,desired,Mathf.Min(m.authored.traverse,m.state.Definition.Tracking)*dt*ReactorRules.Weapon(shot.owner==null?systemPower[4]:shot.owner.FirePower));
                    Vector3 local=shot.muzzleLocal;if(m.authored.usePivot)local=m.authored.pivot+Quaternion.Euler(0,Mathf.DeltaAngle(m.authored.bearing,shot.localBearing),0)*(local-m.authored.pivot);
                    shot.position=shot.root.TransformPoint(local);shot.position.y=.8f;shot.direction=shot.root.rotation*Quaternion.Euler(0,shot.localBearing,0)*Vector3.forward;
                }
                float distance=beam?shot.remaining:Mathf.Min(shot.remaining,shot.speed*dt);
                Vector3 step=shot.direction*distance;
                WorldTraffic.Npc hit=null;float nearest=2f;
                foreach(var n in worldTraffic.Ships){
                    if(n==shot.owner||!CombatTargetValid(n))continue;
                    if(shot.owner==null&&!PlayerShotCanHit(shot,n))continue;
                    if(DirectionalIntersection(shot.position,step,n.Visual.position,n.Definition.visualLength,out float t)&&t<nearest){nearest=t;hit=n;}
                }
                float playerT=0f;
                bool playerCanBeHit=shot.owner!=null&&!shot.protectObserver;
                bool hitPlayer=playerCanBeHit&&available&&DirectionalIntersection(shot.position,step,ship.position,activeShipDefinition.visualLength,out playerT)&&playerT<nearest;
                if(hitPlayer){nearest=playerT;hit=null;}
                if(shot.stationTarget!=null&&DirectionalIntersection(shot.position,step,shot.stationTarget.Position,shot.stationTarget.Radius/.35f,out float stationT)&&stationT<nearest)
                {nearest=stationT;hit=null;hitPlayer=false;}
                bool interceptedShot=false;
                if(shot.kind==WeaponKind.Flak){
                    DirectionalShot intercepted=null;
                    foreach(var incoming in directionalShots){if(incoming==shot||incoming.delay>0||incoming.remaining<=0||incoming.owner==shot.owner||incoming.turn<=0)continue;if(DirectionalIntersection(shot.position,step,incoming.position,2f,out float t)&&t<nearest){nearest=t;intercepted=incoming;}}
                    if(intercepted!=null){intercepted.remaining=0;hit=null;interceptedShot=true;DirectionalFlash(intercepted.position,-shot.direction,Color.yellow,.6f);}
                }
                bool impact=nearest<=1f;
                Vector3 end=shot.position+step*(impact?nearest:1f);
                PaintShotFx(shot,end,distance,impact,dt);
                float damage=beam?shot.damage*Mathf.Min(dt,shot.beamTime)/shot.beamDuration:shot.damage;
                if(impact){
                    if(!beam||Time.time>=shot.impactFxAt){WeaponImpactFx(shot.kind,end,-shot.direction,shot.line.startColor);shot.impactFxAt=Time.time+.10f;}
                    if(hit!=null){
                        if(shot.owner==null){
                            bool newlyEngaged=ProvokeNpc(hit);
                            if(newlyEngaged){worldTraffic.Retain(hit,WorldTraffic.PersistenceReason.Attack,60);if(hit.TestEnemy)hit.TestAggressive=true;}
                            if(damage>0&&worldTraffic.ReportPlayerAssault(hit,ship.position,out var witness))Log(ShipLog.Category.Warning,witness.Authority+" "+witness.Definition.displayName+" witnessed an unlawful attack ("+Vector3.Distance(ship.position,witness.Position).ToString("0")+" SU). Wanted status applied.");
                        }
                        else if(!shot.owner.Retired&&!WorldTraffic.CombatAllies(hit,shot.owner)){
                            if(damage>0)
                            {
                                worldTraffic.NoticeNpcThreat(hit,shot.owner,true);
                                worldTraffic.Retain(hit,WorldTraffic.PersistenceReason.Attack,60);
                                // Recognition may already have assigned the attacker before impact.
                                // The actual hit still reports the offence; ReportVictimOffences deduplicates it.
                                if(hit.Authority!=WorldTraffic.Organization.None&&shot.owner.Authority==WorldTraffic.Organization.None)
                                    worldTraffic.ReportNpcCrime(shot.owner,hit);
                            }
                        }
                        DamageNpc(hit,damage,-shot.direction,shot.owner==null);
                    }else if(!interceptedShot&&hitPlayer)playerDurability.ApplyDamage(damage,-shot.direction);
                }
                if(beam){shot.beamTime-=dt;}else{shot.position=end;shot.remaining-=distance;}
                if(beam?shot.beamTime<=0:impact||shot.remaining<=0){FinishShotFx(shot);directionalShots.RemoveAt(i);}
            }
        }
        // Player fire passes through neutral ships unless the player selected them.
        private bool PlayerShotCanHit(DirectionalShot shot,WorldTraffic.Npc n)=>
            n==selectedNpc||n==shot.deliberate||SensorHostile(n);
        // Missile and torpedo launchers with a full firing circle launch toward their target, like turrets.
        private static bool FullCircleMount(DirectionalMount m)=>m.authored.arc>=359.99f;
        private static Vector3 FlatDirection(Vector3 from,Vector3 to,Vector3 fallback)
        {
            Vector3 delta=to-from;delta.y=0;
            return delta.sqrMagnitude>.001f?delta.normalized:fallback;
        }
        // Direction of a delayed salvo shot at the moment it leaves the launcher.
        private Vector3 GuidedLaunchDirection(DirectionalShot shot)
        {
            if(!FullCircleMount(shot.mount))
                return shot.root.rotation*Quaternion.Euler(0,shot.mount.authored.bearing,0)*Vector3.forward;
            Vector3 atFiring=shot.root.rotation*Quaternion.Euler(0,shot.localBearing,0)*Vector3.forward;
            if(shot.stationTarget!=null)return FlatDirection(shot.position,shot.stationTarget.Position,atFiring);
            if(CombatTargetValid(shot.target))return FlatDirection(shot.position,shot.target.Visual.position,atFiring);
            if(shot.owner!=null&&shot.target==null&&!shot.protectObserver)return FlatDirection(shot.position,ship.position,atFiring);
            return atFiring;
        }
        private static bool DirectionalIntersection(Vector3 start,Vector3 step,Vector3 center,float length,out float t)
        {
            Vector3 delta=center-start;delta.y=0;
            t=Mathf.Clamp01(Vector3.Dot(delta,step)/Mathf.Max(.0001f,step.sqrMagnitude));
            return (delta-step*t).sqrMagnitude<=Mathf.Pow(Mathf.Max(.6f,length*.35f),2);
        }
        private void CycleDirectionalGroup(WeaponGroup group)
        {
            if(directionalPlayer.mounts.Exists(m=>m.authored.group==group))
                directionalGroups.Set(group,(WeaponMode)(((int)directionalGroups.Get(group)+1)%3));
        }
        private static string DirectionalWeaponName(WeaponKind kind)
        {
            switch(kind){
                case WeaponKind.Flak:return "Flak Gun";
                case WeaponKind.Gauss:return "Gauss Gun";
                case WeaponKind.PlasmaBlaster:return "Plasma Blaster";
                case WeaponKind.PlasmaCannon:return "Plasma Cannon";
                case WeaponKind.Missile:return "Missile Launcher";
                case WeaponKind.Torpedo:return "Torpedo Launcher";
                case WeaponKind.MassDriver:return "Mass Driver";
                case WeaponKind.ParticleLance:return "Particle Lance";
                default:return kind.ToString();
            }
        }
        // Barrels that fire together are named; alternating mounts fire one at a time.
        private static string DirectionalMountLabel(AuthoredWeaponMount mount)
        {
            int barrels=mount.alternating||mount.flares==null?1:mount.flares.Length;
            string prefix=barrels==2?"Twin ":barrels==3?"Triple ":barrels==4?"Quad ":"";
            string salvo=mount.weapon==WeaponKind.Missile?" x"+mount.salvo:"";
            return prefix+DirectionalWeaponName(mount.weapon)+salvo;
        }
        private void DrawDirectionalCombat()
        {
            EnsureDirectionalPlayer();if(directionalPlayer==null)return;
            Rect p=WeaponPanelRect();DrawOpaqueDockingBackground(p);GUI.Box(p,GUIContent.none);
            float x=p.x+4,y=p.y+3,w=p.width-8;
            int groupCount=0;
            for(int i=0;i<3;i++)if(directionalPlayer.mounts.Exists(m=>m.authored.group==(WeaponGroup)i))groupCount++;
            if(groupCount==0)return;
            float header=Mathf.Min(19,(p.height-6-2*groupCount)/(2f*groupCount));
            float row=Mathf.Min(16,Mathf.Max(8,(p.height-6-2*groupCount-header*groupCount)/Mathf.Max(1,directionalPlayer.mounts.Count)));
            var style=new GUIStyle(GUI.skin.button){fontSize=10,padding=new RectOffset(0,0,0,0)};
            var label=new GUIStyle(GUI.skin.label){fontSize=10,alignment=TextAnchor.MiddleLeft,padding=new RectOffset(3,0,0,0),clipping=TextClipping.Clip};
            var cell=new GUIStyle(label){fontSize=Mathf.Clamp(Mathf.FloorToInt(row-2),7,10)};
            GUI.BeginGroup(p);
            x=4;y=3;
            for(int i=0;i<3;i++){
                var group=(WeaponGroup)i;bool populated=directionalPlayer.mounts.Exists(m=>m.authored.group==group);
                if(!populated)continue;
                GUI.Label(new Rect(x,y,w-60,header),(i+1)+" "+group,label);
                bool old=GUI.enabled;GUI.enabled=old&&populated;
                float bw=Mathf.Min(18,w*.15f);
                for(int j=0;j<3;j++){var mode=(WeaponMode)j;var rect=new Rect(x+w-(3-j)*(bw+2),y,bw,header-1);if(GUI.Toggle(rect,directionalGroups.Get(group)==mode,new GUIContent(j==0?"H":j==1?"M":"A",mode.ToString()),style))directionalGroups.Set(group,mode);}
                GUI.enabled=old;y+=header;
                foreach(var m in directionalPlayer.mounts){
                    if(m.authored.group!=group)continue;
                    var rect=new Rect(x,y,w,row-1);
                    Color previous=GUI.color;GUI.color=new Color(.06f,.08f,.09f,1);GUI.DrawTexture(rect,Texture2D.whiteTexture);
                    float progress=m.beamRemaining>0?0:1-Mathf.Clamp01(m.state.ReloadRemaining/Mathf.Max(.001f,m.state.Definition.Reload));
                    GUI.color=new Color(.12f,.48f,.24f,.9f);GUI.DrawTexture(new Rect(rect.x,rect.y,rect.width*progress,rect.height),Texture2D.whiteTexture);
                    GUI.color=previous;GUI.Label(rect,DirectionalMountLabel(m.authored),cell);y+=row;
                }
                y+=2;
            }
            // A red X over the whole panel shows the weapons are offline while cloaked.
            if(ModuleActive("cloak")){
                var old=GUI.matrix;var color=GUI.color;GUI.color=new Color(.9f,.1f,.08f,.9f);
                float diagonal=Mathf.Sqrt(p.width*p.width+p.height*p.height),angle=Mathf.Atan2(p.height,p.width)*Mathf.Rad2Deg;
                Vector2 centre=new Vector2(p.width*.5f,p.height*.5f);
                GUIUtility.RotateAroundPivot(angle,centre);GUI.DrawTexture(new Rect(centre.x-diagonal*.5f,centre.y-2f,diagonal,4f),Texture2D.whiteTexture);GUI.matrix=old;
                GUIUtility.RotateAroundPivot(-angle,centre);GUI.DrawTexture(new Rect(centre.x-diagonal*.5f,centre.y-2f,diagonal,4f),Texture2D.whiteTexture);GUI.matrix=old;
                GUI.color=color;
            }
            GUI.EndGroup();
        }
    }
}
