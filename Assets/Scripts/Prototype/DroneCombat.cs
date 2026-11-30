using System.Collections.Generic;
using UnityEngine;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private const int DronePrice=25;
        private bool playerWrecked, lifepodActive, recoveryOffer;
        private void RecoverShip(bool pod){
            var runtime=ship.GetComponent<ShipSpriteRuntime>();
            if(runtime==null)return;
            if(pod){runtime.SelectLifepod();lifepodActive=true;}
            else{if(!runtime.SelectShip("shuttle_frankfurt"))return;lifepodActive=false;}
            systemPower[0]=systemPower[3]=pod?2:3;systemPower[1]=systemPower[4]=pod?0:3;systemPower[2]=pod?2:3;
            ApplyShipDefinition(activeShipDefinition);
            droneShipId=null;EnsureDroneShip();droneStock=0;
            droneDurability.Initialize(activeShipDefinition);
            playerWrecked=false;recoveryOffer=false;
            runtime.SetShipVisible(!IsDocked);
        }
        private void RandomRecovery(){
            var safe=new List<GalaxyChunkPrototype.Body>();var fallback=new List<GalaxyChunkPrototype.Body>();
            int previous=ClosestStarIndex(ship.position);
            foreach(var body in galaxy.Bodies){
                if(body.Kind!=GalaxyChunkPrototype.BodyKind.Station||body.SystemIndex==previous)continue;
                fallback.Add(body);
                if(worldTraffic==null||!worldTraffic.PlayerAlertApplies(galaxy.Stars[body.SystemIndex].Position))safe.Add(body);
            }
            var pool=safe.Count>0?safe:fallback;
            if(pool.Count>0){var station=pool[Random.Range(0,pool.Count)];ship.position=station.Position+Vector3.forward*80f;}
            else{
                var stars=new List<GalaxyChunkPrototype.Body>();
                foreach(var star in galaxy.Stars)if(star.SystemIndex!=previous)stars.Add(star);
                if(stars.Count>0){var star=stars[Random.Range(0,stars.Count)];ship.position=star.Position+Vector3.forward*(star.Radius*4f+100f);}
            }
            RecoverShip(false);
        }
        private void DrawDestructionChoice(){
            var p=new Rect(Screen.width*.5f-210,Screen.height*.5f-75,420,150);
            GUI.Box(p,"SHIP DESTROYED");
            GUI.Label(new Rect(p.x+15,p.y+35,390,30),"Choose how to recover your pilot.");
            if(GUI.Button(new Rect(p.x+15,p.y+85,190,42),"Escape in Lifepod"))RecoverShip(true);
            else if(GUI.Button(new Rect(p.x+215,p.y+85,190,42),"Random Respawn"))RandomRecovery();
        }
        private readonly List<DestructionBurst> destructionBursts=new List<DestructionBurst>();
        private sealed class DestructionBurst { public LineRenderer line; public Vector3 origin,direction; public float age,speed; }
        private void ShipExplosion(Vector3 origin,float length)
        {
            for(int i=0;i<24;i++)
            {
                float angle=i*Mathf.PI*2/24+Random.Range(-.12f,.12f);
                var line=DroneLine("Ship explosion");line.positionCount=2;
                line.startWidth=Mathf.Max(.25f,length*.035f);line.endWidth=.05f;
                line.SetPosition(0,origin);line.SetPosition(1,origin);
                destructionBursts.Add(new DestructionBurst{line=line,origin=origin+Vector3.up,
                    direction=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle)),speed=Mathf.Max(8,length)*Random.Range(.8f,2f)});
            }
        }
        private void UpdateDestructionBursts(float dt)
        {
            for(int i=destructionBursts.Count-1;i>=0;i--)
            {
                var b=destructionBursts[i];b.age+=dt;
                if(b.age>=.85f){Destroy(b.line.gameObject);destructionBursts.RemoveAt(i);continue;}
                float t=b.age/.85f;
                b.line.SetPosition(0,b.origin+b.direction*b.speed*b.age);
                b.line.SetPosition(1,b.origin+b.direction*b.speed*Mathf.Max(0,b.age-.12f));
                b.line.startColor=new Color(1,Mathf.Lerp(.95f,.25f,t),.15f,1-t);
                b.line.endColor=new Color(1,.25f,.05f,0);
            }
        }
        private void StopTestFlight()
        {
            autopilotActive=false;galacticAutopilot=false;autoSpeedDeparturePending=false;trackingNpc=null;
            if(relativisticDriveEngaged||relativisticDriveCharging)DisengageRelativisticDrive();
            relativisticDecelerating=false;relativisticCountdown=0;relativisticSpeed=0;velocity=Vector3.zero;angularVelocity=0;
            forwardInput=lateralInput=rotationInput=0;brakeInput=false;appliedConventionalThrust=false;
        }
        private void ClearCombatTestState()
        {
            foreach(var d in flyingDrones)Destroy(d.visual.gameObject);flyingDrones.Clear();
            foreach(var d in dronePoofs)Destroy(d.visual.gameObject);dronePoofs.Clear();
            foreach(var d in destructionBursts)Destroy(d.line.gameObject);destructionBursts.Clear();
            foreach(var l in defenceVisuals)Destroy(l.gameObject);defenceVisuals.Clear();
            foreach(var pair in npcDefenceVisuals)foreach(var l in pair.Value)Destroy(l.gameObject);
            npcDefenceVisuals.Clear();npcOrbitCommitments.Clear();npcInitialDefence.Clear();
            foreach(var n in engagedNpcs)n.CombatDefencePool=0;
            engagedNpcs.Clear();npcOrders.Clear();announcedAttackers.Clear();autoAttack=false;autoAttackTarget=null;
            droneLock=null;pendingDroneLock=null;droneLockProgress=0;nextWave=0;defencePool=0;playerOrbitCommitment=0;playerInitialDefence=0;
        }
        private void ResetCombatTesting()
        {
            if(ship==null||activeShipDefinition==null)return;
            worldTraffic?.RemoveTestEnemies();
            ClearCombatTestState();StopTestFlight();selectedNpc=null;selectedNavigationBody=null;
            EnsureDroneShip();
            droneDurability.Initialize(activeShipDefinition);droneDurability.RegenerationMultiplier=PowerFactor(1);droneDurability.ShieldDamageMultiplier=ShieldDamageFactor;
            droneStock=activeShipDefinition.OrdnanceCapacity;playerWrecked=false;
            waveSize=Mathf.Max(1,FireControlLimit);
            GUIUtility.hotControl=0;GUIUtility.keyboardControl=0;windowCapture=-1;draggingPanel=0;
            combatTestDropdown=playerShipDropdown=false;
            ship.GetComponent<ShipSpriteRuntime>()?.SetShipVisible(true);
            Log(ShipLog.Category.Systems,"Combat test reset.");
        }
        private void CheckPlayerDestruction()
        {
            if(playerWrecked||lifepodActive||droneDurability==null||!droneDurability.IsDestroyed)return;
            var pending=new HashSet<CombatSalvo>();foreach(var d in flyingDrones)if(pending.Add(d.salvo)&&d.salvo.damage>0)ReportSalvo(d.salvo);
            playerWrecked=true;EndShipInteractions(true);
            if(activeShipDefinition.id!="shuttle_frankfurt"){
                var sprite=Resources.Load<Sprite>("Ships/"+activeShipDefinition.sprite);
                var wreck=CreateRecoverable(activeShipDefinition.displayName+"-class wreck","wreck",sprite,ship.position,velocity,activeShipDefinition.visualLength,activeShipDefinition.CurrentMass,0);
                if(wreck!=null){wreck.definition=activeShipDefinition;wreck.coastUntil=Time.time+15;}
            }
            playerCargo.Clear();System.Array.Clear(playerAverageCosts,0,playerAverageCosts.Length);droneStock=0;
            StopTestFlight();ClearCombatTestState();
            ShipExplosion(ship.position,activeShipDefinition.visualLength);
            ship.GetComponent<ShipSpriteRuntime>()?.SetShipVisible(false);
            sensorExpanded=false;starmapExpanded=false;
            Log(ShipLog.Category.Warning,"Ship destroyed. Choose recovery option.");
        }
        private const float PenetratingDamageMultiplier=2.5f;
        private const float DroneSpeed=160f, WaveCooldown=6f;
        private string droneShipId;
        private int droneStock, waveSize=10;
        private bool autoAttack;
        private enum CombatOrder { Attack, Balanced, Defend }
        private CombatOrder nextOrder=CombatOrder.Balanced, activeOrder=CombatOrder.Balanced;
        private float defencePool;
        private readonly Dictionary<WorldTraffic.Npc,CombatOrder> npcOrders=new Dictionary<WorldTraffic.Npc,CombatOrder>();
        private readonly HashSet<WorldTraffic.Npc> engagedNpcs=new HashSet<WorldTraffic.Npc>();
        private static float OffensiveFraction(CombatOrder order)=>order==CombatOrder.Attack?1f:order==CombatOrder.Balanced?.5f:.25f;
        private static float Interception(CombatOrder defence,CombatOrder attack)=>defence==CombatOrder.Attack?0f:defence==CombatOrder.Balanced?(attack==CombatOrder.Attack?.5f:attack==CombatOrder.Balanced?.75f:1f):(attack==CombatOrder.Attack?1.3f:attack==CombatOrder.Balanced?.2f:1f);
        private static float ResolveFire(float incoming,ref float pool,CombatOrder defence,CombatOrder attack){float efficiency=Interception(defence,attack);if(efficiency<=0)return incoming;float blocked=Mathf.Min(incoming,pool*efficiency);pool=Mathf.Max(0,pool-blocked/efficiency);return incoming-blocked;}
        private WorldTraffic.Npc autoAttackTarget;
        private float nextWave;
        private WorldTraffic.Npc droneLock, pendingDroneLock;
        private float droneLockProgress;
        private const float TargetLockDuration=2f;
        private Vector2? dronePanelPosition;
        private ShipDurability droneDurability;
        private Material droneMaterial;
        private readonly List<CombatDrone> flyingDrones=new List<CombatDrone>();
        private readonly List<LineRenderer> defenceVisuals=new List<LineRenderer>();
        private readonly Dictionary<WorldTraffic.Npc,List<LineRenderer>> npcDefenceVisuals=new Dictionary<WorldTraffic.Npc,List<LineRenderer>>();
        private int playerOrbitCommitment;
        private float playerInitialDefence;
        private readonly Dictionary<WorldTraffic.Npc,int> npcOrbitCommitments=new Dictionary<WorldTraffic.Npc,int>();
        private readonly Dictionary<WorldTraffic.Npc,float> npcInitialDefence=new Dictionary<WorldTraffic.Npc,float>();
        private void PaintDefenceOrbit(List<LineRenderer> lines,Transform owner,float length,int count)
        {
            count=Mathf.Clamp(count,0,100);
            while(lines.Count<count)lines.Add(DroneLine("Defensive ordnance"));
            while(lines.Count>count){int i=lines.Count-1;Destroy(lines[i].gameObject);lines.RemoveAt(i);}
            if(owner==null)return;
            for(int i=0;i<lines.Count;i++)
            {
                float a=Time.time*.85f+i*2.39996f;
                float radius=length*(.85f+.13f*(i%3))+2f;
                Vector3 pos=owner.position+new Vector3(Mathf.Cos(a)*radius,.9f,Mathf.Sin(a)*radius);
                PaintDrone(lines[i],pos,new Vector3(-Mathf.Sin(a),0,Mathf.Cos(a)),radius*.85f);
            }
        }
        private static int OrbitCount(int commitment,float pool,float initial)=>initial>0?Mathf.CeilToInt(Mathf.Min(100,commitment)*Mathf.Clamp01(pool/initial)):0;
        private void UpdateDefenceOrbits()
        {
            bool visible=!IsDocked&&!jumpTransitActive&&!relativisticDriveEngaged&&droneDurability!=null&&!droneDurability.IsDestroyed;
            PaintDefenceOrbit(defenceVisuals,ship,activeShipDefinition.visualLength,visible?OrbitCount(playerOrbitCommitment,defencePool,playerInitialDefence):0);
            var remove=new List<WorldTraffic.Npc>();
            foreach(var pair in npcDefenceVisuals)
            {
                var n=pair.Key;
                bool valid=visible&&DroneTargetValid(n)&&Time.time<n.CombatNextAttack;
                PaintDefenceOrbit(pair.Value,valid?n.Visual:null,n.Definition.visualLength,valid?OrbitCount(npcOrbitCommitments[n],n.CombatDefencePool,npcInitialDefence[n]):0);
                if(!valid){remove.Add(n);n.CombatDefencePool=0;}
            }
            foreach(var n in remove){npcDefenceVisuals.Remove(n);npcOrbitCommitments.Remove(n);npcInitialDefence.Remove(n);}
        }
        private readonly List<DronePoof> dronePoofs=new List<DronePoof>();
        private sealed class CombatSalvo { public WorldTraffic.Npc enemy; public bool hostile; public int pending; public float damage; }
        private readonly HashSet<WorldTraffic.Npc> announcedAttackers=new HashSet<WorldTraffic.Npc>();
        private static string EnemyName(WorldTraffic.Npc n)=>"Enemy "+n.Definition.displayName+"-class";
        private void FinishProjectile(CombatDrone d,float damage=0f)
        {
            var salvo=d.salvo;salvo.damage+=damage;
            if(--salvo.pending==0)ReportSalvo(salvo);
        }
        private void ReportSalvo(CombatSalvo salvo)
        {
            Log(ShipLog.Category.Warning,salvo.hostile?EnemyName(salvo.enemy)+" attack deals "+salvo.damage.ToString("0.#")+" damage to you.":"Your attack deals "+salvo.damage.ToString("0.#")+" damage to "+"enemy "+salvo.enemy.Definition.displayName+"-class"+".");
        }
        private sealed class CombatDrone { public CombatSalvo salvo; public LineRenderer visual; public Vector3 position, velocity; public float life, delay; public int count; public bool hostile; public CombatOrder order; public WorldTraffic.Npc target; }
        private sealed class DronePoof { public LineRenderer visual; public Vector3 position; public float life; }
        private Rect DroneCombatRect()=>UnifiedFlight?HudSection(3):FloatingRect(dronePanelPosition,new Rect(Screen.width-326,Screen.height*.5f-155,312,334));
        private bool DroneTargetValid(WorldTraffic.Npc n)=>n!=null&&!n.Retired&&n.State!=WorldTraffic.State.Docked&&n.State!=WorldTraffic.State.Jumping&&!n.Relativistic&&n.Visual!=null&&n.Visual.gameObject.activeInHierarchy;
        private void InitDroneNpc(WorldTraffic.Npc n)
        {
            if(n.CombatShields>=0)return;
            n.CombatShields=n.ShieldPower==0?0:n.Definition.shields;n.CombatHull=n.Definition.hull;
            n.CombatDrones=n.Definition.OrdnanceCapacity;
        }
        private void EnsureDroneShip()
        {
            if(activeShipDefinition==null||ship==null||droneShipId==activeShipDefinition.id)return;
            droneShipId=activeShipDefinition.id;droneStock=activeShipDefinition.id=="shuttle_frankfurt"||lifepodActive?0:activeShipDefinition.OrdnanceCapacity;defencePool=0;playerOrbitCommitment=0;playerInitialDefence=0;engagedNpcs.Clear();npcOrders.Clear();nextWave=0;droneLock=null;autoAttack=false;autoAttackTarget=null;
            droneDurability=ship.GetComponent<ShipDurability>();
            if(droneDurability!=null){droneDurability.RegenerationMultiplier=PowerFactor(1);droneDurability.ShieldDamageMultiplier=ShieldDamageFactor;}
            if(droneMaterial==null)droneMaterial=new Material(Shader.Find("Sprites/Default"));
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
        private void LaunchDrones(WorldTraffic.Npc target,int count,bool hostile,CombatOrder order)
        {
            if(count<=0)return;
            Vector3 origin=hostile?target.Visual.position:ship.position;
            Vector3 dest=hostile?ship.position:target.Visual.position;
            Vector3 heading=dest-origin;heading.y=0;heading.Normalize();
            int visuals=Mathf.Min(count,100);
            var salvo=new CombatSalvo{enemy=target,hostile=hostile,pending=visuals};
            for(int i=0;i<visuals;i++)
            {
                Vector3 dir=Quaternion.Euler(0,Random.Range(-55f,55f),0)*heading;
                var p=origin+dir*1.5f+Vector3.up*.8f;
                var l=DroneLine("Attack drone");PaintDrone(l,p,dir,DroneSpeed);l.enabled=false;
                flyingDrones.Add(new CombatDrone{salvo=salvo,visual=l,position=p,velocity=dir*DroneSpeed,life=9f,delay=i*.012f,count=count/visuals+(i<count%visuals?1:0),hostile=hostile,order=order,target=target});
            }
        }
        private void HitDroneNpc(WorldTraffic.Npc n,float count,Vector3 incomingDirection)
        {
            InitDroneNpc(n);float remaining=count;
            float factor=ReactorRules.ShieldDamage(n.ShieldPower);float shield=Mathf.Min(n.CombatShields,remaining*factor);n.CombatShields-=shield;remaining-=shield/factor;n.CombatLastHit=Time.time;
            if(shield>0)ShieldFieldVisual.Ensure(n.Visual,n.Definition).Flash(incomingDirection);
            n.CombatHull=Mathf.Max(0,n.CombatHull-remaining);
            if(n.CombatHull<=0){Log(ShipLog.Category.Warning,EnemyName(n)+" destroyed.");CreateShipWreck(n);ShipExplosion(n.Visual.position,n.Definition.visualLength);n.Retired=true;n.Visual.gameObject.SetActive(false);}
        }
        private float PlayerFireRange=>activeShipDefinition==null||systemPower[4]==0?0f:activeShipDefinition.FireControlRange*Mathf.Lerp(.75f,1.25f,systemPower[4]/6f);
        private readonly Dictionary<WorldTraffic.Npc,LineRenderer> hostileRangeRings=new Dictionary<WorldTraffic.Npc,LineRenderer>();
        private LineRenderer playerRangeRing;
        private void DrawFireRange(ref LineRenderer ring,Vector3 center,float radius,Color color)
        {
            if(ring==null){ring=DroneLine("Fire control range");ring.positionCount=128;ring.loop=true;ring.startWidth=ring.endWidth=.18f;}
            ring.enabled=radius>0;ring.startColor=ring.endColor=color;
            if(radius<=0)return;
            for(int i=0;i<128;i++){float a=i*Mathf.PI*2/128;ring.SetPosition(i,center+new Vector3(Mathf.Cos(a)*radius,.45f,Mathf.Sin(a)*radius));}
        }
        private void UpdateFireRanges()
        {
            bool visible=!IsDocked&&!jumpTransitActive&&!relativisticDriveEngaged&&!playerWrecked&&!lifepodActive;
            DrawFireRange(ref playerRangeRing,ship.position,visible?PlayerFireRange:0,new Color(.2f,1f,.5f,.48f));
            var stale=new List<WorldTraffic.Npc>();
            foreach(var pair in hostileRangeRings)if(!visible||!DroneTargetValid(pair.Key)||!(engagedNpcs.Contains(pair.Key)||pair.Key.TestAggressive)){Destroy(pair.Value.gameObject);stale.Add(pair.Key);}
            foreach(var n in stale)hostileRangeRings.Remove(n);
            if(!visible||worldTraffic==null)return;
            foreach(var n in worldTraffic.Ships)
            {
                if(!DroneTargetValid(n)||!(engagedNpcs.Contains(n)||n.TestAggressive))continue;
                hostileRangeRings.TryGetValue(n,out var ring);
                DrawFireRange(ref ring,n.Visual.position,n.FireRange,new Color(1f,.2f,.25f,.48f));
                hostileRangeRings[n]=ring;
            }
        }
        private void StartNpcCycle(WorldTraffic.Npc n)
        {
            if(Time.time<n.ModuleStunnedUntil||ModuleActive("cloak")&&Vector3.Distance(ship.position,n.Position)>25f)return;
            n.CombatAlert=true;
            if(n.Intent==WorldTraffic.CombatIntent.Escape||n.Relativistic)return;
            InitDroneNpc(n);
            if(Time.time<n.CombatNextAttack||n.CombatDrones<=0||Vector3.Distance(ship.position,n.Visual.position)>n.FireRange)return;
            CombatOrder order=n.Intent==WorldTraffic.CombatIntent.Withdraw||n.Intent==WorldTraffic.CombatIntent.Defend?CombatOrder.Defend:n.Intent==WorldTraffic.CombatIntent.Engage?CombatOrder.Attack:CombatOrder.Balanced;
            if(activeOrder==CombatOrder.Attack&&n.Intent!=WorldTraffic.CombatIntent.Engage)order=CombatOrder.Defend;
            if(announcedAttackers.Add(n))Log(ShipLog.Category.Warning,EnemyName(n)+" is attacking you!");
            Log(ShipLog.Category.Warning,EnemyName(n)+" engages "+(order==CombatOrder.Attack?"Offensive":order==CombatOrder.Defend?"Defensive":"Balanced")+" Ordnance.");
            int wave=Mathf.Min(Mathf.FloorToInt(n.Definition.FireControlCapacity*ReactorRules.Factor(n.FirePower)),n.CombatDrones);if(wave<=0)return;
            int attack=Mathf.RoundToInt(wave*OffensiveFraction(order));
            n.CombatDrones-=wave;n.CombatDefencePool=(wave-attack)*n.Definition.defensiveEfficiency;
            npcOrders[n]=order;n.CombatNextAttack=Time.time+WaveCooldown;
            npcOrbitCommitments[n]=order==CombatOrder.Defend?wave:wave-attack;
            npcInitialDefence[n]=n.CombatDefencePool;
            if(!npcDefenceVisuals.ContainsKey(n))npcDefenceVisuals[n]=new List<LineRenderer>();
            LaunchDrones(n,Mathf.RoundToInt(attack*n.Definition.offensiveEfficiency),true,order);
        }
        private void UpdateAutonomousCombat(){
            if(worldTraffic==null)return;
            foreach(var n in worldTraffic.Ships){
                var target=n.CombatOpponent;
                if(n.Incident!=null&&!n.Incident.Contact||!WorldTraffic.ContactAvailable(n)||!WorldTraffic.ContactAvailable(target)||n.Relativistic||target.Relativistic||n.Intent==WorldTraffic.CombatIntent.Escape||Time.time<n.ModuleStunnedUntil||Vector3.Distance(n.Position,target.Position)>n.FireRange)continue;
                InitDroneNpc(n);InitDroneNpc(target);
                if(Time.time<n.CombatNextAttack||n.CombatDrones<=0)continue;
                var order=n.Intent==WorldTraffic.CombatIntent.Engage?CombatOrder.Attack:n.Intent==WorldTraffic.CombatIntent.Defend||n.Intent==WorldTraffic.CombatIntent.Withdraw?CombatOrder.Defend:CombatOrder.Balanced;
                int wave=Mathf.Min(n.CombatDrones,Mathf.FloorToInt(n.Definition.FireControlCapacity*ReactorRules.Factor(n.FirePower)));
                if(wave<=0)continue;
                int attack=Mathf.RoundToInt(wave*OffensiveFraction(order));
                n.CombatDrones-=wave;n.CombatNextAttack=Time.time+WaveCooldown;
                n.CombatDefencePool=(wave-attack)*n.Definition.defensiveEfficiency;npcOrders[n]=order;
                if(Time.time>=target.CombatNextAttack)target.CombatDefencePool=0;
                var defence=npcOrders.TryGetValue(target,out var existing)?existing:CombatOrder.Attack;
                float damage=ResolveFire(attack*n.Definition.offensiveEfficiency,ref target.CombatDefencePool,defence,order)*PenetratingDamageMultiplier;
                if(damage<=0)continue;
                if(target.Authority!=WorldTraffic.Organization.None&&n.Authority==WorldTraffic.Organization.None)worldTraffic.ReportNpcCrime(n,target);
                if(target.Visual!=null)HitDroneNpc(target,damage,n.Position-target.Position);
                else{
                    float factor=ReactorRules.ShieldDamage(target.ShieldPower);
                    float shield=Mathf.Min(target.CombatShields,damage*factor);
                    target.CombatShields-=shield;target.CombatLastHit=Time.time;
                    target.CombatHull=Mathf.Max(0,target.CombatHull-damage+shield/factor);
                    if(target.CombatHull<=0)target.Retired=true;
                }
            }
        }
        private void UpdateDroneCombat()
        {
            EnsureDroneShip();if(droneMaterial==null)return;
            float dt=Time.deltaTime;
            if(autoAttack)
            {
                if(droneLock!=autoAttackTarget||!DroneTargetValid(autoAttackTarget)||IsDocked||jumpTransitActive||relativisticDriveEngaged||relativisticDriveCharging||droneDurability==null||droneDurability.IsDestroyed)
                {autoAttack=false;autoAttackTarget=null;}
                else TryLaunchAttackWave();
            }
            if(Time.time>=nextWave)defencePool=0;
            if(IsDocked||jumpTransitActive||relativisticDriveEngaged||droneDurability==null||droneDurability.IsDestroyed){engagedNpcs.Clear();defencePool=0;}
            engagedNpcs.RemoveWhere(n=>!DroneTargetValid(n)||ModuleActive("cloak")&&Vector3.Distance(ship.position,n.Position)>25f||Vector3.Distance(ship.position,n.Visual.position)>Mathf.Max(PlayerFireRange,n.Definition.FireControlRange*1.25f));
            if(worldTraffic!=null&&!IsDocked&&!jumpTransitActive&&!relativisticDriveEngaged&&droneDurability!=null&&!droneDurability.IsDestroyed)
                foreach(var n in worldTraffic.Ships)if((n.TestEnemy&&n.TestAggressive||n.ModuleHostile||n.CombatOpponent==null&&n.Intent!=WorldTraffic.CombatIntent.Routine&&n.Intent!=WorldTraffic.CombatIntent.Escape)&&DroneTargetValid(n)&&(!ModuleActive("cloak")||Vector3.Distance(ship.position,n.Position)<=25f)&&Vector3.Distance(ship.position,n.Visual.position)<=Mathf.Max(PlayerFireRange,n.FireRange))engagedNpcs.Add(n);
            if(worldTraffic!=null){
                worldTraffic.CombatTargetAvailable=!IsDocked&&!jumpTransitActive&&!relativisticDriveEngaged&&droneDurability!=null&&!droneDurability.IsDestroyed;
                worldTraffic.CombatTargetVelocity=velocity;
                worldTraffic.ObservedEnemyFireRange=PlayerFireRange;
                worldTraffic.ObservedEnemyStrength=(activeShipDefinition.hull+activeShipDefinition.shields)*Mathf.Max(1,activeShipDefinition.FireControlCapacity);
                foreach(var n in worldTraffic.Ships)n.CombatAlert=engagedNpcs.Contains(n);
            }
            foreach(var n in engagedNpcs)StartNpcCycle(n);
            UpdateAutonomousCombat();
            if(worldTraffic!=null)foreach(var n in worldTraffic.Ships)
                if(n.ShieldPower==0){InitDroneNpc(n);n.CombatShields=0;}
                else if(n.CombatShields>=0&&!n.ModuleTowed&&!n.Retired&&n.CombatHull>0&&Time.time-n.CombatLastHit>=n.Definition.shieldRegenDelay)
                    n.CombatShields=Mathf.Min(n.Definition.shields,n.CombatShields+Mathf.Max(0f,n.Definition.shieldRegenRate)*ReactorRules.Factor(n.ShieldPower)*dt);
            if(droneDurability!=null)
                ShieldFieldVisual.Ensure(ship,activeShipDefinition).Draw(droneDurability.Shields,droneDurability.MaxShields,!IsDocked&&!relativisticDriveEngaged&&!jumpTransitActive,systemPower[1]);
            if(worldTraffic!=null)foreach(var n in worldTraffic.Ships)
                if(n.Visual!=null&&!n.Retired)
                    ShieldFieldVisual.Ensure(n.Visual,n.Definition).Draw(n.CombatShields<0?n.Definition.shields:n.CombatShields,n.Definition.shields,DroneTargetValid(n),n.ShieldPower);
            for(int i=flyingDrones.Count-1;i>=0;i--)
            {
                var d=flyingDrones[i];d.delay-=dt;if(d.delay>0)continue;d.visual.enabled=d.order!=CombatOrder.Defend;d.life-=dt;
                bool valid=d.hostile?!IsDocked&&!jumpTransitActive&&!relativisticDriveEngaged&&droneDurability!=null&&!droneDurability.IsDestroyed:DroneTargetValid(d.target);
                if(!valid||d.life<=0){FinishProjectile(d);Destroy(d.visual.gameObject);flyingDrones.RemoveAt(i);continue;}
                Vector3 dest=d.hostile?ship.position:d.target.Visual.position;dest.y=d.position.y;
                Vector3 delta=dest-d.position;float radius=Mathf.Max(.6f,(d.hostile?activeShipDefinition.visualLength:d.target.Definition.visualLength)*.35f);
                d.velocity=Vector3.RotateTowards(d.velocity,delta.normalized*DroneSpeed,5f*dt,0);
                Vector3 step=d.velocity*dt;
                float t=Mathf.Clamp01(Vector3.Dot(delta,step)/Mathf.Max(.0001f,step.sqrMagnitude));
                if((delta-step*t).sqrMagnitude<=radius*radius)
                {
                    Poof(d.position+step*t);Destroy(d.visual.gameObject);flyingDrones.RemoveAt(i);
                    if(d.hostile){float damage=ResolveFire(d.count,ref defencePool,activeOrder,d.order);float before=droneDurability.Hull+droneDurability.Shields;if(damage>0)droneDurability.ApplyDamage(damage*PenetratingDamageMultiplier,-d.velocity);FinishProjectile(d,Mathf.Max(0,before-droneDurability.Hull-droneDurability.Shields));}
                    else {var n=d.target;CombatOrder order=npcOrders.TryGetValue(n,out var o)?o:CombatOrder.Attack;if(Time.time>=n.CombatNextAttack)n.CombatDefencePool=0;float damage=ResolveFire(d.count,ref n.CombatDefencePool,order,d.order);float before=n.CombatHull+n.CombatShields;if(damage>0)HitDroneNpc(n,damage*PenetratingDamageMultiplier,-d.velocity);FinishProjectile(d,Mathf.Max(0,before-n.CombatHull-n.CombatShields));}
                    continue;
                }
                d.position+=step;PaintDrone(d.visual,d.position,d.velocity.normalized,DroneSpeed);
            }
            CheckPlayerDestruction();
            UpdateDestructionBursts(dt);
            UpdateDefenceOrbits();
            UpdateFireRanges();
            for(int i=dronePoofs.Count-1;i>=0;i--)
            {
                var p=dronePoofs[i];p.life-=dt;if(p.life<=0){Destroy(p.visual.gameObject);dronePoofs.RemoveAt(i);continue;}
                float r=.2f+(1-p.life/.3f)*1.3f;
                for(int j=0;j<12;j++){float a=j*Mathf.PI/6;p.visual.SetPosition(j,p.position+new Vector3(Mathf.Cos(a)*r,.8f,Mathf.Sin(a)*r));}
                p.visual.startColor=p.visual.endColor=new Color(.7f,.7f,.7f,p.life/.3f);
            }
            if(!DroneTargetValid(droneLock)||Vector3.Distance(ship.position,droneLock.Visual.position)>BaseSensorRange)droneLock=null;
            if(!DroneTargetValid(pendingDroneLock)||Vector3.Distance(ship.position,pendingDroneLock.Visual.position)>BaseSensorRange){pendingDroneLock=null;droneLockProgress=0;}
            else {droneLockProgress+=dt;if(droneLockProgress>=TargetLockDuration){droneLock=pendingDroneLock;pendingDroneLock=null;droneLockProgress=0;if(!identifiedShips.Contains(droneLock))StartIdentificationScan(droneLock);}}
        }
        private void DrawDroneSupply(float x,float y,float w)
        {
            EnsureDroneShip();if(activeShipDefinition==null)return;
            int missing=Mathf.Max(0,activeShipDefinition.OrdnanceCapacity-droneStock);
            int unitPrice=freeStuff?0:DronePrice;
            int affordable=freeStuff?missing:(int)System.Math.Min(missing,System.Math.Max(0L,playerCredits/DronePrice));
            GUI.Label(new Rect(x,y,w,24),"Ordnance: "+droneStock+" / "+activeShipDefinition.OrdnanceCapacity+"   Unit price: "+unitPrice+" ₵");
            bool old=GUI.enabled;GUI.enabled=old&&affordable>0;
            if(GUI.Button(new Rect(x,y+28,w,28),"Purchase "+affordable+" ordnance — "+(affordable*unitPrice)+" ₵")){playerCredits-=affordable*unitPrice;droneStock+=affordable;}
            GUI.enabled=old;
        }
        private int FireControlLimit=>activeShipDefinition==null?0:Mathf.Max(0,Mathf.FloorToInt(activeShipDefinition.FireControlCapacity*PowerFactor(4)));
        private int AvailableAttackWave=>Mathf.Min(FireControlLimit,Mathf.Max(0,droneStock));
        private bool CanLaunchAttackWave()
        {
            return AvailableAttackWave>0&&DroneTargetValid(droneLock)&&Vector3.Distance(ship.position,droneLock.Visual.position)<=PlayerFireRange&&Time.time>=nextWave&&!IsDocked&&!relativisticDriveEngaged&&!relativisticDriveCharging&&!jumpTransitActive&&droneDurability!=null&&!droneDurability.IsDestroyed;
        }
        private void TryLaunchAttackWave()
        {
            if(!CanLaunchAttackWave())return;
            int n=Mathf.Clamp(waveSize,1,AvailableAttackWave);
            droneStock-=n;nextWave=Time.time+WaveCooldown;
            worldTraffic.Retain(droneLock,WorldTraffic.PersistenceReason.Attack,60);
            activeOrder=nextOrder;int attack=Mathf.RoundToInt(n*OffensiveFraction(activeOrder));
            defencePool=(n-attack)*activeShipDefinition.defensiveEfficiency;
            playerOrbitCommitment=activeOrder==CombatOrder.Defend?n:n-attack;playerInitialDefence=defencePool;
            if(droneLock.TestEnemy)droneLock.TestAggressive=true;
            if(droneLock.Authority!=WorldTraffic.Organization.None)worldTraffic.ReportPlayerCrime(droneLock,ship.position,2);
            engagedNpcs.Add(droneLock);StartNpcCycle(droneLock);
            LaunchDrones(droneLock,Mathf.RoundToInt(attack*activeShipDefinition.offensiveEfficiency),false,activeOrder);
        }
        private int DroneSlider(Rect area,int value,int min,int max)
        {
            var track=new GUIStyle(GUI.skin.horizontalSlider){fixedHeight=0,stretchHeight=true};
            var thumb=new GUIStyle(GUI.skin.horizontalSliderThumb){fixedHeight=0,stretchHeight=true};
            float height=Mathf.Min(area.height,Mathf.Max(12,GUI.skin.horizontalSlider.fixedHeight*2));
            Rect r=new Rect(area.x+area.width*.25f,area.center.y-height*.5f,area.width*.5f,height);
            return Mathf.RoundToInt(GUI.HorizontalSlider(r,value,min,Mathf.Max(min+1,max),track,thumb));
        }
        private bool DroneLaunchRow(Rect area,string label,bool canLaunch,ref bool automatic,string tooltip,bool canToggle=true)
        {
            float side=area.height;
            float bw=Mathf.Max(1,Mathf.Min(area.width-side-4,GUI.skin.button.CalcSize(new GUIContent(label)).x+8));
            float x=area.center.x-(bw+side+4)*.5f;
            bool old=GUI.enabled;GUI.enabled=old&&canLaunch;
            bool pressed=GUI.Button(new Rect(x,area.y,bw,side),label,new GUIStyle(GUI.skin.button){fontSize=10,padding=new RectOffset(0,0,0,0)});
            GUI.enabled=old&&canToggle;
            Rect toggle=new Rect(x+bw+4,area.y,side,side);
            Color color=GUI.backgroundColor;
            if(automatic)GUI.backgroundColor=new Color(.35f,.85f,.65f);
            automatic=GUI.Toggle(toggle,automatic,new GUIContent("↻",tooltip),"Button");
            GUI.backgroundColor=color;GUI.enabled=old;
            QueueHudTooltip(toggle,tooltip+(automatic?" (ON)":" (OFF)"));
            return pressed;
        }
        private void DrawDroneCombat()
        {
            EnsureDroneShip();if(activeShipDefinition==null)return;
            Rect p=DroneCombatRect();DrawOpaqueDockingBackground(p);GUI.Box(p,GUIContent.none);
            float x=p.x+4,y=p.y+2,w=p.width-8,row=Mathf.Min(28,(p.height-4)/8f);
            var compact=new GUIStyle(GUI.skin.label){fontSize=10,alignment=TextAnchor.MiddleCenter};
            var large=new GUIStyle(compact){fontSize=11,fontStyle=FontStyle.Bold};
            var target=selectedNpc;
            bool locked=DroneTargetValid(droneLock),pending=pendingDroneLock!=null;
            bool previous=GUI.enabled;
            GUI.enabled=previous&&(locked||pending||DroneTargetValid(target));
            Color lockColor=GUI.backgroundColor;
            if(locked)GUI.backgroundColor=new Color(1f,.25f,.25f);
            if(GUI.Button(new Rect(x,y,w,row),locked?"UNLOCK":pending?"CANCEL LOCK":"LOCK"))
            {
                if(locked||pending){droneLock=null;pendingDroneLock=null;droneLockProgress=0;}
                else {pendingDroneLock=target;droneLockProgress=0;}
            }
            GUI.backgroundColor=lockColor;GUI.enabled=previous;
            QueueHudTooltip(new Rect(x,y,w,row),locked?"Locked: "+EnemyName(droneLock):pending?"Acquiring target":"Lock selected ship");
            y+=row;
            int max=AvailableAttackWave;
            GUI.Label(new Rect(x,y,w,row),"Ordnance: "+droneStock+" / "+activeShipDefinition.OrdnanceCapacity,large);y+=row;
            for(int i=0;i<3;i++)if(GUI.Toggle(new Rect(x+i*w/3,y,w/3-2,row),(int)nextOrder==i,((CombatOrder)i).ToString(),new GUIStyle(GUI.skin.button){fontSize=9,padding=new RectOffset(0,0,0,0)}))nextOrder=(CombatOrder)i;
            y+=row;
            int limit=FireControlLimit;
            int shown=Mathf.Clamp(waveSize,1,Mathf.Max(1,limit));
            GUI.Label(new Rect(x,y,w,row),"Commitment: "+Mathf.Min(shown,max)+" / "+max+(limit==0?" (Offline)":droneStock==0?" (Empty)":""),compact);y+=row;
            bool oldEnabled=GUI.enabled;GUI.enabled=oldEnabled&&limit>1;
            int chosen=DroneSlider(new Rect(x,y,w,row),shown,1,Mathf.Max(1,limit));
            GUI.enabled=oldEnabled;
            if(limit>1&&chosen!=shown)waveSize=Mathf.Clamp(chosen,1,limit);
            y+=row;
            int attack=Mathf.RoundToInt(Mathf.Min(waveSize,max)*OffensiveFraction(nextOrder));
            GUI.Label(new Rect(x,y,w,row),"Offence "+attack+" | Defence "+(Mathf.Min(waveSize,max)-attack),compact);y+=row;
            bool wasAuto=autoAttack;
            if(DroneLaunchRow(new Rect(x,y,w,row),Time.time<nextWave?"Cycle "+(nextWave-Time.time).ToString("0.0")+"s":"Execute Order",CanLaunchAttackWave(),ref autoAttack,"Repeat combat orders",DroneTargetValid(droneLock)||autoAttack))TryLaunchAttackWave();
            if(autoAttack&&!wasAuto){autoAttackTarget=droneLock;TryLaunchAttackWave();}
            if(!autoAttack)autoAttackTarget=null;
            y+=row;
            GUI.Label(new Rect(x,y,w,row),Time.time<nextWave?activeOrder+" active | Defence "+defencePool.ToString("0.0"):"Ready",compact);
        }
    }
}
