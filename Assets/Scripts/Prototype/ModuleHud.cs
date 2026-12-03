using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private const int ModulePanelCount=3;
        private const float ModulePanelGap=6f;
        private sealed class ModuleState { public int power; public bool active; public float readyAt; public int charges; }
        private readonly Dictionary<string,ModuleState> moduleStates=new Dictionary<string,ModuleState>();
        private ShipDefinition moduleOwner;
        private LineRenderer salvageRay, cargoScanRay;
        private WorldTraffic.Npc cargoScanTarget;
        private float cargoScanEnds, surveyUntil;
        private Vector3 surveyOrigin, surveyDirection;
        private const float SurveyRange=600000f, SurveyDuration=3f, MarketSweepDuration=3f;
        private readonly Dictionary<int,float> surveyPings=new Dictionary<int,float>();
        private readonly Dictionary<int,float> marketPings=new Dictionary<int,float>();


        private float SurveyProgress=>Mathf.Clamp01(1f-(surveyUntil-Time.time)/SurveyDuration);
        private float MarketRadius=>250000f*Mathf.Clamp01((Time.time-(marketPingUntil-60f))/MarketSweepDuration);
        private bool SurveyReached(Vector3 point){Vector3 delta=point-surveyOrigin;if(delta.magnitude>SurveyRange)return false;float angle=Vector3.SignedAngle(surveyDirection,delta,Vector3.up);return delta.sqrMagnitude<1f||angle>=-12.5f&&angle<=Mathf.Lerp(-12.5f,12.5f,SurveyProgress);}
        private void UpdateMapSweeps(){
            if(Time.time<marketPingUntil){foreach(var signal in marketSignals){int i=signal.system;if(!marketPings.ContainsKey(i)&&Vector3.Distance(galaxy.Stars[i].Position,marketPingOrigin)<=MarketRadius){marketPings[i]=Time.time;knownSystems.Add(i);}}}
            if(surveyUntil<=0)return;
            foreach(var star in galaxy.Stars)if(!surveyPings.ContainsKey(star.SystemIndex)&&SurveyReached(star.Position)){RecordStellarScan(star.SystemIndex);surveyPings[star.SystemIndex]=Time.time;}

            if(Time.time>=surveyUntil){surveyUntil=0;Log(ShipLog.Category.Intelligence,"Stellar Cartography survey completed.");}
        }
        private void DrawMapPing(Vector2 point,float age,Color color){if(age<0||age>.65f)return;float t=age/.65f;color.a=1f-t;float radius=3f+12f*t;Vector2 previous=point+Vector2.right*radius;for(int i=1;i<=20;i++){float a=i*Mathf.PI*2/20;Vector2 next=point+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius;DrawStarmapConnection(previous,next,color);previous=next;}}
        private void FinishCargoScan(string failure=null){
            if(moduleStates.TryGetValue("cargo_scanner",out var s)){s.active=false;s.readyAt=Time.time+5f;}
            if(cargoScanRay!=null)cargoScanRay.enabled=false;
            cargoScanTarget=null;
            if(failure!=null)Log(ShipLog.Category.Intelligence,"Cargo scan failed: "+failure+".");
        }
        private const float IdentificationScanDuration=2f, IdentificationScanRange=100f;
        private WorldTraffic.Npc identificationTarget;
        private float identificationScanEnds;
        private LineRenderer identificationRay;
        private void StartIdentificationScan(WorldTraffic.Npc target){
            if(identificationTarget!=null||target==null||target.Retired||IsDocked||playerWrecked||relativisticDriveEngaged||Vector3.Distance(ship.position,target.Position)>IdentificationScanRange)return;
            identificationTarget=target;identificationScanEnds=Time.time+IdentificationScanDuration;
            Log(ShipLog.Category.Intelligence,"Identification scan initiated.");
        }
        private void FinishIdentificationScan(bool success){
            if(identificationRay!=null)identificationRay.enabled=false;
            if(success){identifiedShips.Add(identificationTarget);Log(ShipLog.Category.Intelligence,"Identification scan complete: "+identificationTarget.Definition.displayName+"-class.");}
            else Log(ShipLog.Category.Intelligence,"Identification scan interrupted.");
            identificationTarget=null;
        }
        private void UpdateIdentificationScan(){
            if(identificationTarget==null)return;
            var n=identificationTarget;
            if(IsDocked||playerWrecked||relativisticDriveEngaged||jumpTransitActive||n.Retired||n.State==WorldTraffic.State.Docked||Vector3.Distance(ship.position,n.Position)>IdentificationScanRange){FinishIdentificationScan(false);return;}
            if(Time.time>=identificationScanEnds){FinishIdentificationScan(true);return;}
            if(identificationRay==null)identificationRay=DroneLine("Identification scanner beam");
            identificationRay.enabled=true;identificationRay.positionCount=2;
            identificationRay.startWidth=.065f;identificationRay.endWidth=.12f;
            identificationRay.startColor=identificationRay.endColor=new Color(1,1,1,.32f);
            float sweep=Mathf.Clamp01(1f-(identificationScanEnds-Time.time)/IdentificationScanDuration);
            Vector3 side=Vector3.Cross(Vector3.up,(n.Position-ship.position).normalized);
            identificationRay.SetPosition(0,ship.position+Vector3.up);
            identificationRay.SetPosition(1,n.Position+side*Mathf.Lerp(-n.Definition.visualLength*.5f,n.Definition.visualLength*.5f,sweep)+Vector3.up);
        }
        private void UpdateCargoScan(){
            if(cargoScanTarget==null)return;
            var n=cargoScanTarget;
            if(!moduleStates.TryGetValue("cargo_scanner",out var s)||!s.active||!ModuleConditions("cargo_scanner",s)||IsDocked||playerWrecked||relativisticDriveEngaged){FinishCargoScan("scan interrupted");return;}
            if(n.Retired||n.State==WorldTraffic.State.Docked||Vector3.Distance(ship.position,n.Position)>120f){FinishCargoScan("target lost or out of range");return;}
            if(Time.time>=cargoScanEnds){if(UnityEngine.Random.value<CargoScanChance(s,n))ReportCargoScan(n);else Log(ShipLog.Category.Intelligence,"Cargo scan failed: unable to resolve target cargo manifest.");FinishCargoScan();return;}
            if(cargoScanRay==null)cargoScanRay=DroneLine("Cargo scanner beam");
            cargoScanRay.enabled=true;cargoScanRay.positionCount=2;cargoScanRay.startWidth=.2f;cargoScanRay.endWidth=.5f;cargoScanRay.startColor=cargoScanRay.endColor=new Color(.15f,.65f,1,.85f);
            Vector3 side=Vector3.Cross(Vector3.up,(n.Position-ship.position).normalized);
            float sweep=Mathf.PingPong((3f-(cargoScanEnds-Time.time))*2f/3f,1f);
            cargoScanRay.SetPosition(0,ship.position+Vector3.up);cargoScanRay.SetPosition(1,n.Position+side*Mathf.Lerp(-n.Definition.visualLength*.35f,n.Definition.visualLength*.35f,sweep)+Vector3.up);
        }
        private string ModuleName(string id)=>ModuleDefinition.Catalogue.FirstOrDefault(m=>m.id==id)?.name??id;
        private ParticleSystem extractionSparks;
        private void DrawSalvageRay(){
            if(extractionTarget==null||!ModuleActive(extractionKind)||IsDocked||playerWrecked||relativisticDriveEngaged){
                if(salvageRay!=null)salvageRay.enabled=false;
                if(extractionSparks!=null&&extractionSparks.isEmitting)extractionSparks.Stop(true,ParticleSystemStopBehavior.StopEmitting);
                return;
            }
            if(salvageRay==null)salvageRay=DroneLine("Salvage beam");
            salvageRay.enabled=true;salvageRay.positionCount=2;salvageRay.startWidth=.12f;salvageRay.endWidth=.18f;
            salvageRay.startColor=salvageRay.endColor=extractionKind=="mining"?new Color(1,.12f,.08f,.95f):new Color(1,.86f,.15f,.9f);
            Vector3 side=Vector3.Cross(Vector3.up,(extractionTarget.position-ship.position).normalized);
            float width=extractionTarget.visualSize;
            Vector3 impact=extractionTarget.position+side*Mathf.Sin(Time.time*3)*width*.35f+Vector3.up;
            salvageRay.SetPosition(0,ship.position+Vector3.up);
            salvageRay.SetPosition(1,impact);
            if(extractionSparks==null){
                var go=new GameObject("Extraction impact sparks");
                go.transform.SetParent(ship,false);
                extractionSparks=go.AddComponent<ParticleSystem>();
                extractionSparks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=extractionSparks.main;
                main.loop=true;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;
                main.startLifetime=new ParticleSystem.MinMaxCurve(.12f,.35f);
                main.startSpeed=new ParticleSystem.MinMaxCurve(2f,7f);
                main.startSize=new ParticleSystem.MinMaxCurve(.07f,.22f);
                main.maxParticles=48;
                var emission=extractionSparks.emission;emission.rateOverTime=24f;
                var shape=extractionSparks.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=55f;shape.radius=.06f;
                var fade=extractionSparks.colorOverLifetime;fade.enabled=true;
                var gradient=new Gradient();
                gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(new Color(1,.48f,.12f),1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.8f,.25f),new GradientAlphaKey(0,1)});
                fade.color=new ParticleSystem.MinMaxGradient(gradient);
                ConfigureRecoverableParticles(extractionSparks);
                var renderer=extractionSparks.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode=ParticleSystemRenderMode.Stretch;renderer.lengthScale=2f;renderer.velocityScale=.15f;renderer.sortingOrder=26;
            }
            extractionSparks.transform.position=impact;
            Vector3 outward=ship.position-extractionTarget.position;
            if(outward.sqrMagnitude>.001f)extractionSparks.transform.rotation=Quaternion.LookRotation(outward.normalized,Vector3.up);
            var sparkMain=extractionSparks.main;
            sparkMain.startColor=extractionKind=="mining"?new ParticleSystem.MinMaxGradient(new Color(1,.65f,.3f),new Color(1,.95f,.8f)):new ParticleSystem.MinMaxGradient(new Color(1,.85f,.35f),Color.white);
            if(!extractionSparks.isEmitting)extractionSparks.Play();
        }
        private void ApproachRecoverable(){
            if(selectedRecoverable==null)return;
            Vector3 delta=selectedRecoverable.position-ship.position;
            NavigateToPoint(selectedRecoverable.position-delta.normalized*30f);
        }
        private Recoverable towedWreck;
        private WorldTraffic.Npc towedNpc;
        private float towFailureAt, interdictUntil, towIntegrity=100f;
        private float TractorStrength=>moduleStates.TryGetValue("tractor",out var t)?1f+.25f*Mathf.Clamp(t.power-3,0,3):1f;
        private bool TractorShielded=>selectedNpc!=null&&(selectedNpc.CombatShields<0?selectedNpc.Definition.shields:selectedNpc.CombatShields)>0f;
        private float TractorResistance=>towedNpc==null||towedNpc.HailPoweredDown||towedNpc.HailAbandoned||Time.time<towedNpc.ModuleStunnedUntil?0f:Mathf.Max(0,towedNpc.Definition.forwardThrust)/Mathf.Max(1f,activeShipDefinition.forwardThrust*TractorStrength);
        private Vector3 interdictCenter;
        private GameObject interdictVisual;
        private Material interdictMaterial;
        private readonly List<LineRenderer> tractorRays=new List<LineRenderer>();
        private readonly Dictionary<WorldTraffic.Npc,LineRenderer> inspectionRays=new Dictionary<WorldTraffic.Npc,LineRenderer>();
        private bool TowActive=>ModuleActive("tractor")&&(towedWreck!=null||towedNpc!=null);
        private float TowMass=>towedWreck!=null?towedWreck.mass:towedNpc!=null?towedNpc.Definition.CurrentMass:0;
        private float TowSpeedFactor {
            get {if(!TowActive)return 1;float ratio=TowMass/Mathf.Max(.1f,activeShipDefinition.CurrentMass*TractorStrength);return ratio<=1?1-.25f*ratio:Mathf.Max(0,.75f*(2-ratio));}
        }
        private void ReleaseTow(string reason="released"){
            Log(ShipLog.Category.Systems,"Tractor Beam deactivated: "+reason+".");
            if(towedNpc!=null){towedNpc.ModuleTowed=false;towedNpc.Relativistic=false;towedNpc.Spool=0;}
            towedNpc=null;towedWreck=null;
            if(moduleStates.TryGetValue("tractor",out var s)){s.active=false;s.readyAt=Time.time+10;}
            foreach(var ray in tractorRays)ray.enabled=false;
        }
        private void StartTow(ModuleState s){
            if(s.active){ReleaseTow();return;}
            if(selectedRecoverable!=null&&Vector3.Distance(ship.position,selectedRecoverable.position)<=80)towedWreck=selectedRecoverable;
            else if(selectedNpc!=null&&!TractorShielded&&!selectedNpc.Retired&&selectedNpc.State!=WorldTraffic.State.Docked&&!selectedNpc.Relativistic&&Vector3.Distance(ship.position,selectedNpc.Position)<=80){towedNpc=selectedNpc;towedNpc.ModuleTowed=true;}
            else return;
            s.active=true;towIntegrity=100;towFailureAt=Time.time+5;Log(ShipLog.Category.Systems,towedNpc!=null?"Tractor lock acquired; target shield regeneration suppressed.":"Tractor Beam activated on "+towedWreck.name+".");
        }
        private void UpdateTow(float dt){
            if(!TowActive||towedNpc!=null&&towedNpc.Retired||towedWreck!=null&&!recoverables.Contains(towedWreck)){if(towedNpc!=null||towedWreck!=null)ReleaseTow();return;}
            if(Vector3.Distance(ship.position,towedWreck!=null?towedWreck.position:towedNpc.Position)>80f){ReleaseTow("target out of range");return;}
            if(TowSpeedFactor<=0){if(Time.time>=towFailureAt)ReleaseTow("target mass exceeds towing capacity");return;}
            float resistance=TractorResistance;
            towIntegrity=Mathf.Clamp(towIntegrity+(resistance>1f?-20f*(resistance-1f):10f*(1f-resistance))*dt,0,100);
            if(towIntegrity<=0){ReleaseTow("target broke tractor lock through propulsion resistance");return;}
            Vector3 pos=towedWreck!=null?towedWreck.position:towedNpc.Position;
            Vector3 desired=ship.position-ship.forward*(activeShipDefinition.visualLength*.5f+12);
            pos=Vector3.MoveTowards(pos,desired,Mathf.Max(25,velocity.magnitude*1.5f)*dt*TowSpeedFactor*TractorStrength/Mathf.Max(1f,resistance));
            if(relativisticDriveEngaged)pos=desired;
            if(towedNpc!=null&&resistance>1f&&!relativisticDriveEngaged)pos+=(pos-ship.position).normalized*Mathf.Min(towedNpc.Definition.maxSpeed,10f*(resistance-1f))*dt;
            if(towedWreck!=null){towedWreck.position=pos;towedWreck.velocity=Vector3.zero;towedWreck.expires=Time.time+180;towedWreck.visual.position=pos;}
            else {towedNpc.Position=pos;towedNpc.PreviousPosition=pos;towedNpc.Velocity=velocity;towedNpc.Relativistic=relativisticDriveEngaged;}
        }
        private void DrawTractorRays(){
            if(!TowActive){foreach(var ray in tractorRays)ray.enabled=false;return;}
            Vector3 target=towedWreck!=null?towedWreck.position:towedNpc.Position;
            float width=towedWreck!=null?towedWreck.visualSize:towedNpc.Definition.visualLength;
            Vector3 side=Vector3.Cross(Vector3.up,(target-ship.position).normalized);
            while(tractorRays.Count<9)tractorRays.Add(DroneLine("Tractor ray"));
            for(int i=0;i<tractorRays.Count;i++){
                var ray=tractorRays[i];float phase=Time.time*7+i*1.7f;ray.enabled=true;ray.positionCount=2;ray.startWidth=.12f;ray.endWidth=.22f;
                ray.startColor=ray.endColor=new Color(.25f,.85f,1,.2f+.55f*Mathf.Abs(Mathf.Sin(phase)));
                ray.SetPosition(0,ship.position+Vector3.up);ray.SetPosition(1,target+side*((i/8f-.5f)*width*.7f+Mathf.Sin(phase)*width*.08f)+Vector3.up);
            }
        }
        private void StartInterdict(ModuleState s){
            if(Time.time<interdictUntil)return;
            interdictCenter=ship.position;interdictUntil=Time.time+120;s.readyAt=interdictUntil+600;Log(ShipLog.Category.Systems,"Interdictor Generator activated.");
            galaxy.ModuleWellCenter=interdictCenter;galaxy.ModuleWellUntil=interdictUntil;
            interdictVisual=GameObject.CreatePrimitive(PrimitiveType.Sphere);interdictVisual.name="Interdiction field";interdictVisual.transform.position=interdictCenter;interdictVisual.transform.localScale=Vector3.one*300;
            Destroy(interdictVisual.GetComponent<Collider>());
            interdictMaterial=new Material(Shader.Find("Sprites/Default"));interdictMaterial.color=new Color(1,.08f,.12f,.12f);
            interdictVisual.GetComponent<Renderer>().sharedMaterial=interdictMaterial;
        }
        private void UpdateInterdict(){
            if(interdictVisual==null)return;
            if(Time.time>=interdictUntil){Destroy(interdictVisual);Destroy(interdictMaterial);Log(ShipLog.Category.Systems,"Interdictor field expired.");return;}
            interdictMaterial.color=new Color(1,.08f,.12f,.10f+.035f*Mathf.Sin(Time.time*4));
            if(worldTraffic!=null)foreach(var n in worldTraffic.Ships){
                if(n.Retired||!n.Relativistic||Vector3.Distance(n.Position,interdictCenter)>150)continue;
                n.Relativistic=false;n.Spool=0;n.ModuleStunnedUntil=Time.time+2;n.ModuleHostile=true;
                worldTraffic.NoticeNpcThreat(n,null,false);
            }
        }
        private void ResolveInspection(WorldTraffic.Npc n){
            if(!worldTraffic.PlayerInspectable||!WorldTraffic.ContactAvailable(n)||n.HailRestrained||n.ModuleTowed||
                n.Relativistic||Time.time<n.ModuleStunnedUntil||
                (n.Authority!=WorldTraffic.Organization.PACE&&n.Authority!=WorldTraffic.Organization.ComSec)||
                Vector3.Distance(n.Position,ship.position)>50f)
            {n.InspectionUntil=0;n.InspectionRepeated=false;return;}
            int system=worldTraffic.SystemAt(ship.position);
            worldTraffic.PlayerIffActive=ModuleActive("iff");
            bool masked=worldTraffic.PlayerStandingMasked(system);
            bool blackMarket=playerCargo.Quantity(WorldTraffic.Commodity.BlackMarketGoods)>0;
            bool stolen=system>=0&&playerCargo.StolenIn(system,marketTime)>0;
            bool contraband=blackMarket||stolen;
            // One scan outcome covers both masked Standing and illegal cargo.
            // Preserve the existing jammer odds and at most one repeat scan.
            if((masked||contraband)&&ModuleActive("jammer"))
            {
                float roll=UnityEngine.Random.value;
                if(roll<.7f||n.InspectionRepeated&&roll<.9f)
                {
                    n.InspectionUntil=0;n.InspectionRepeated=false;
                    n.InspectionReady=Time.time+worldTraffic.InspectionCooldown(n);
                    Log(ShipLog.Category.Systems,"Scan Blocker: security scan passed; protected signatures concealed.");
                    return;
                }
                if(roll<.9f)
                {
                    n.InspectionRepeated=true;n.InspectionUntil=Time.time+3f;
                    Log(ShipLog.Category.Systems,"Scan Blocker: security scan inconclusive. Repeat scan initiated.");
                    return;
                }
            }
            n.InspectionUntil=0;n.InspectionRepeated=false;
            n.InspectionReady=Time.time+worldTraffic.InspectionCooldown(n);
            worldTraffic.CompletePlayerIdentityScan(ship.position,n);
            if(!contraband)return;
            n.ModuleHostile=true;engagedNpcs.Add(n);
            worldTraffic.ReportPlayerCrime(n,ship.position,WorldTraffic.CrimeOffence.Smuggling);
            AdjustStandingFromGameplay(-1,"Detected contraband");
            Log(ShipLog.Category.Warning,n.Authority+" detected "+(stolen?"locally stolen cargo":"contraband")+". Offence reported.");
        }
        private void UpdateInspectionVisuals(){
            if(worldTraffic==null)return;
            worldTraffic.PlayerInspectable=!IsDocked&&!jumpTransitActive&&!stationManeuverActive&&!relativisticDriveEngaged&&!playerWrecked&&!lifepodActive&&!ModuleActive("cloak");
            worldTraffic.PlayerCloaked=ModuleActive("cloak");
            worldTraffic.PlayerIffActive=ModuleActive("iff");
            foreach(var n in worldTraffic.Ships){
                var transport=n.PiracyScanning?n.PiracyShadowTarget:null;
                if(n.Visual!=null&&WorldTraffic.ContactAvailable(transport)&&transport.Visual!=null)
                {
                    if(!inspectionRays.TryGetValue(n,out var scan)){scan=DroneLine("Pirate cargo scan");inspectionRays[n]=scan;}
                    scan.enabled=true;scan.positionCount=2;scan.startWidth=.2f;scan.endWidth=.5f;
                    scan.startColor=scan.endColor=new Color(.15f,.65f,1f,.85f);
                    Vector3 start=n.Visual.position+Vector3.up,end=transport.Visual.position+Vector3.up;
                    Vector3 across=Vector3.Cross(Vector3.up,(end-start).normalized);
                    scan.SetPosition(0,start);
                    scan.SetPosition(1,end+across*(Mathf.Sin(Time.time*3f)*transport.Definition.visualLength*.35f));
                    continue;
                }
                if(n.InspectionOpponent==null&&n.InspectionUntil>0&&Time.time>=n.InspectionUntil)ResolveInspection(n);
                if(n.InspectionOpponent!=null||n.InspectionUntil<=0||!worldTraffic.PlayerInspectable){if(inspectionRays.TryGetValue(n,out var old))old.enabled=false;continue;}
                if(!inspectionRays.TryGetValue(n,out var ray)){ray=DroneLine("PACE inspection beam");inspectionRays[n]=ray;}
                ray.enabled=true;ray.positionCount=2;ray.startWidth=.2f;ray.endWidth=.5f;ray.startColor=ray.endColor=new Color(.15f,.65f,1,.85f);
                Vector3 side=Vector3.Cross(Vector3.up,(ship.position-n.Position).normalized);
                ray.SetPosition(0,n.Position+Vector3.up);ray.SetPosition(1,ship.position+side*Mathf.Lerp(-activeShipDefinition.visualLength*.35f,activeShipDefinition.visualLength*.35f,Mathf.Clamp01(1-(n.InspectionUntil-Time.time)/3))+Vector3.up);
            }
            foreach(var n in inspectionRays.Keys.ToArray())if(n.Retired){Destroy(inspectionRays[n].gameObject);inspectionRays.Remove(n);}
        }
        private sealed class Recoverable
        {
            public float visualSize;
            public bool procedural, encountered, protostarAsteroid;
            public float outsideSince=-1f;
            public Transform cometTail;
            public string name,kind;
            public float mass,spin,expires,coastUntil;
            public Vector3 position,velocity;
            public Transform visual;
            public ShipDefinition definition;
        }
        private readonly List<Recoverable> recoverables=new List<Recoverable>();
        private Recoverable selectedRecoverable, extractionTarget;
        private float nextResourceSpawn, nextProtostarAsteroidSpawn, extractionCycle;
        private int extractionAttempts;
        private string extractionKind;
        private static Vector3 ResourceDirection(){float a=UnityEngine.Random.Range(0f,Mathf.PI*2);return new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));}
        private Material recoverableParticleMaterial;
        private void ConfigureRecoverableParticles(ParticleSystem ps){
            if(recoverableParticleMaterial==null){
                var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if(shader==null||!shader.isSupported)shader=Shader.Find("Sprites/Default");
                recoverableParticleMaterial=new Material(shader);
                var texture=new Texture2D(32,32,TextureFormat.RGBA32,false);
                for(int y=0;y<32;y++)for(int x=0;x<32;x++){
                    float r=Vector2.Distance(new Vector2(x,y),new Vector2(15.5f,15.5f))/15.5f;
                    texture.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-r),1.5f)));
                }
                texture.Apply();texture.wrapMode=TextureWrapMode.Clamp;
                recoverableParticleMaterial.mainTexture=texture;
                if(recoverableParticleMaterial.HasProperty("_Surface"))recoverableParticleMaterial.SetFloat("_Surface",1);
                if(recoverableParticleMaterial.HasProperty("_SrcBlend"))recoverableParticleMaterial.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if(recoverableParticleMaterial.HasProperty("_DstBlend"))recoverableParticleMaterial.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if(recoverableParticleMaterial.HasProperty("_ZWrite"))recoverableParticleMaterial.SetFloat("_ZWrite",0);
                recoverableParticleMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                recoverableParticleMaterial.renderQueue=3000;
            }
            var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=recoverableParticleMaterial;renderer.sortingOrder=5;
        }
        private Recoverable CreateRecoverable(string name,string kind,Sprite sprite,Vector3 position,Vector3 motion,float size,float mass,float spin)
        {
            if(sprite==null)return null;
            var go=new GameObject(name);go.transform.position=position;
            var art=new GameObject("Artwork");art.transform.SetParent(go.transform,false);
            art.transform.localRotation=Quaternion.Euler(90,0,0);
            float scale=size/Mathf.Max(.01f,sprite.bounds.size.y);
            art.transform.localScale=new Vector3(scale,scale,1);
            var renderer=art.AddComponent<SpriteRenderer>();renderer.sprite=sprite;renderer.sortingOrder=4;
            if(kind=="wreck")renderer.color=new Color(.23f,.23f,.23f);
            var item=new Recoverable{name=name,kind=kind,mass=mass,visualSize=size,position=position,velocity=motion,spin=spin,expires=Time.time+180,visual=go.transform};
            if(kind=="comet"){
                var tail=new GameObject("Comet tail");tail.transform.SetParent(go.transform,false);
                tail.transform.rotation=Quaternion.LookRotation(motion.sqrMagnitude>.01f?-motion.normalized:Vector3.back,Vector3.up);
                var ps=tail.AddComponent<ParticleSystem>();ConfigureRecoverableParticles(ps);ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=ps.main;main.loop=true;main.startLifetime=new ParticleSystem.MinMaxCurve(1.2f,2.8f);main.startSpeed=new ParticleSystem.MinMaxCurve(size*.6f,size*1.6f);main.startSize=new ParticleSystem.MinMaxCurve(size*.035f,size*.12f);main.startColor=new ParticleSystem.MinMaxGradient(new Color(.82f,.90f,.98f,.75f),new Color(.96f,.97f,1f,.55f));main.simulationSpace=ParticleSystemSimulationSpace.World;
                var emission=ps.emission;emission.rateOverTime=135;
                var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=16;shape.radius=Mathf.Max(renderer.bounds.extents.x,renderer.bounds.extents.z)*.85f;shape.radiusThickness=1f;
                var color=ps.colorOverLifetime;color.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(new Color(.78f,.88f,1f),1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)});color.color=gradient;
                item.cometTail=tail.transform;ps.Play();
            }
            recoverables.Add(item);return item;
        }
        private static float InitialWreckSpin(float length) => UnityEngine.Random.Range(8f,18f)*Mathf.Clamp(8f/Mathf.Max(2f,length),.3f,1.4f)*(UnityEngine.Random.value<.5f?-1f:1f);
        private void CreateShipWreck(WorldTraffic.Npc n)
        {
            if(n.Definition.id=="shuttle_cherub")return;
            var w=CreateRecoverable(n.Definition.displayName+"-class wreck","wreck",n.Sprite,n.Position,n.Velocity,n.Definition.visualLength,n.Definition.CurrentMass,0);
            if(w==null)return;
            w.definition=n.Definition;w.coastUntil=Time.time+15;w.spin=InitialWreckSpin(n.Definition.visualLength);
            if(n.Visual!=null)w.visual.rotation=n.Visual.rotation;
            int fires=UnityEngine.Random.Range(1,4);
            for(int i=0;i<fires;i++){
                var fire=new GameObject("Wreck fire");fire.transform.SetParent(w.visual,false);
                fire.transform.localPosition=ResourceDirection()*n.Definition.visualLength*.2f;
                var ps=fire.AddComponent<ParticleSystem>();ConfigureRecoverableParticles(ps);var main=ps.main;
                main.startLifetime=1.4f;main.startSpeed=.7f;main.startSize=Mathf.Max(.3f,n.Definition.visualLength*.08f);main.startColor=new ParticleSystem.MinMaxGradient(new Color(1,.95f,.65f,1),new Color(1,.7f,.2f,.9f));main.simulationSpace=ParticleSystemSimulationSpace.World;
                var emission=ps.emission;emission.rateOverTime=7;
                var color=ps.colorOverLifetime;color.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(new Color(1,.95f,.65f),0),new GradientColorKey(new Color(1,.45f,.06f),.35f),new GradientColorKey(new Color(.65f,.12f,.02f),.8f),new GradientColorKey(new Color(.2f,.12f,.08f),1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.8f,.45f),new GradientAlphaKey(0,1)});color.color=gradient;
            }
        }
        private Sprite[] asteroidArt,cometArt;
        private Sprite[] ResourceArt(bool comet){
            var cached=comet?cometArt:asteroidArt;if(cached!=null)return cached;
            var catalog=Resources.Load<CelestialArtCatalog>("UniComCelestialArt");
            var pool=catalog==null?null:comet?catalog.comets:catalog.asteroids;
            var sprites=pool==null?new Sprite[0]:pool.Where(x=>x!=null).ToArray();
            if(comet)cometArt=sprites;else asteroidArt=sprites;
            return sprites;
        }
        private const float ResourceSpawnRadius=25000f, ResourceSpawnInterval=80f;
        private void SpawnResource(Vector3 origin,bool interstellar,bool chart=false,GalaxyChunkPrototype.Body dustStar=null)
        {
            bool comet=dustStar==null&&UnityEngine.Random.value<.25f;
            int size=interstellar?UnityEngine.Random.Range(1,3):UnityEngine.Random.Range(0,3);
            string tier=size==0?"small":size==1?"medium":"large";
            string kind=comet?"comet":"asteroid";
            var pool=ResourceArt(comet);
            if(pool.Length==0){Debug.LogWarning("No resource sprites found for "+kind);return;}
            var sprite=pool[UnityEngine.Random.Range(0,pool.Length)];
            float spawnRadius=dustStar==null?ResourceSpawnRadius:3500f;
            float minFraction=dustStar==null?.0004f:Mathf.Pow(180f/spawnRadius,2f);
            Vector3 pos=origin+ResourceDirection()*Mathf.Sqrt(UnityEngine.Random.Range(minFraction,1f))*spawnRadius;
            if(dustStar!=null&&galaxy.ContainingProtostar(pos)!=dustStar)return;
            if(galaxy.IsInPhysicalGravityWell(pos))return;
            foreach(var body in galaxy.Bodies)if(body.Kind!=GalaxyChunkPrototype.BodyKind.Star&&Vector3.Distance(pos,body.Position)<Mathf.Max(1000f,body.Radius*3f))return;
            interstellar=!galaxy.IsInsideSolarSystem(pos);
            if(dustStar==null&&UnityEngine.Random.value<.05f){SpawnDerelict(pos,interstellar,chart);return;}
            if(interstellar&&size==0){size=1;tier="medium";}
            if(dustStar==null&&!interstellar&&size>0){var star=galaxy.Stars[ClosestStarIndex(pos)];if(Vector3.Distance(pos,star.Position)<galaxy.SystemRadius(star.SystemIndex)*.35f)return;}
            Vector3 drift=ResourceDirection();
            if(dustStar!=null)
            {
                Vector3 radial=pos-dustStar.Position;radial.y=0;
                if(radial.sqrMagnitude>.01f)drift=Quaternion.AngleAxis(UnityEngine.Random.Range(-12f,12f),Vector3.up)*Vector3.Cross(Vector3.up,radial.normalized);
            }
            var resource=CreateRecoverable(tier+" "+kind,kind,sprite,pos,drift*UnityEngine.Random.Range(10f,40f),ShipDefinition.Resolve(size==0?"shuttle_cherub":size==1?"frigate_pilum":"frigate_havoc").visualLength*UnityEngine.Random.Range(.85f,1.15f),(size==0?20:size==1?100:500)*UnityEngine.Random.Range(.75f,1.25f),UnityEngine.Random.Range(-12f,12f));
            if(resource!=null){resource.procedural=true;resource.protostarAsteroid=dustStar!=null;}
        }
        private void SpawnDerelict(Vector3 pos,bool interstellar,bool chart){
            var star=galaxy.Stars[ClosestStarIndex(pos)];
            float fraction=Vector3.Distance(pos,star.Position)/Mathf.Max(1f,galaxy.SystemRadius(star.SystemIndex));
            string[] types=interstellar?new[]{"freighter","battlecruiser","battleship"}:fraction<.35f?new[]{"shuttle","cutter","corvette","frigate"}:fraction<.75f?new[]{"merchant","transport","frigate","cruiser"}:new[]{"cruiser","freighter","battlecruiser","battleship"};
            var defs=Resources.LoadAll<TextAsset>("ShipDefs/classes").Where(a=>!a.name.EndsWith("_unicom")).Select(a=>ShipDefinition.Resolve(a.name)).Where(a=>types.Contains(a.shipType)&&Resources.Load<Sprite>("Ships/"+a.sprite)!=null).ToArray();
            if(defs.Length==0)return;
            var def=defs[UnityEngine.Random.Range(0,defs.Length)];
            var wreck=CreateRecoverable(def.displayName+"-class derelict","wreck",Resources.Load<Sprite>("Ships/"+def.sprite),pos,Vector3.zero,def.visualLength,def.CurrentMass,UnityEngine.Random.Range(-2f,2f));
            if(wreck==null)return;wreck.definition=def;wreck.procedural=true;wreck.visual.rotation=Quaternion.Euler(0,UnityEngine.Random.Range(0f,360f),0);
        }
        private void CleanupDestroyedShipWrecks()
        {
            for(int i=recoverables.Count-1;i>=0;i--)
            {
                var wreck=recoverables[i];
                if(wreck.kind!="wreck"||wreck.procedural)continue;
                if(wreck==towedWreck)ReleaseTow("wreck removed");
                if(wreck==selectedRecoverable)selectedRecoverable=null;
                if(wreck==extractionTarget)
                {
                    if(moduleStates.TryGetValue(extractionKind,out var state))state.active=false;
                    extractionTarget=null;
                }
                if(wreck.visual!=null)Destroy(wreck.visual.gameObject);
                recoverables.RemoveAt(i);
            }
        }

        private void TickRecoverables(float dt)
        {
            var dust=galaxy.ContainingProtostar(ship.position);
            if(dust!=null&&!IsDocked&&!jumpTransitActive&&Time.time>=nextProtostarAsteroidSpawn)
            {
                nextProtostarAsteroidSpawn=Time.time+2f;
                int localAsteroids=0,totalExtra=0;
                foreach(var o in recoverables)
                    if(o.protostarAsteroid){totalExtra++;if((o.position-ship.position).sqrMagnitude<3500f*3500f)localAsteroids++;}
                int attempts=Mathf.Min(4,Mathf.Min(24-localAsteroids,64-totalExtra));
                for(int i=0;i<attempts;i++)SpawnResource(ship.position,false,false,dust);
            }
            if(Time.time>=nextResourceSpawn){
                nextResourceSpawn=Time.time+ResourceSpawnInterval;
                int local=0;foreach(var o in recoverables)if(o.procedural&&!o.protostarAsteroid&&Vector3.Distance(o.position,ship.position)<ResourceSpawnRadius)local++;
                if(local<8)SpawnResource(ship.position,!galaxy.IsInsideSolarSystem(ship.position));
            }
            for(int i=recoverables.Count-1;i>=0;i--){
                var o=recoverables[i];
                if(o==selectedRecoverable||o==extractionTarget||o==towedWreck)o.encountered=true;
                if(viewCamera!=null&&Vector3.Distance(o.position,ship.position)<BaseSensorRange){var v=viewCamera.WorldToViewportPoint(o.position);if(v.z>0&&v.x>=0&&v.x<=1&&v.y>=0&&v.y<=1&&!IsDocked&&!sensorExpanded&&!starmapExpanded)o.encountered=true;}
                bool remove=false;
                if(o.procedural){bool nearby=Vector3.Distance(o.position,ship.position)<=(o.protostarAsteroid?5000f:ResourceSpawnRadius)&&(!o.protostarAsteroid||dust!=null);
                    if(nearby||o==towedWreck||o==selectedRecoverable||o==extractionTarget)o.outsideSince=-1f;else{if(o.outsideSince<0)o.outsideSince=Time.time;remove=!o.encountered||Time.time-o.outsideSince>=300f;}
                }else{if(o==selectedRecoverable||o==extractionTarget||o==towedWreck)o.expires=Time.time+180;remove=Time.time>o.expires&&Vector3.Distance(o.position,ship.position)>BaseSensorRange;}
                if(remove){if(selectedRecoverable==o)selectedRecoverable=null;if(extractionTarget==o){moduleStates[extractionKind].active=false;extractionTarget=null;}Destroy(o.visual.gameObject);recoverables.RemoveAt(i);continue;}
                if(o.kind=="wreck"){float remaining=o.coastUntil-Time.time;o.spin*=Mathf.Exp(-dt*.12f);if(remaining<=0)o.spin=0;o.velocity=remaining>0?o.velocity*Mathf.Clamp01(1-dt/Mathf.Max(dt,remaining)):Vector3.zero;}
                o.position+=o.velocity*dt;o.visual.position=o.position;o.visual.Rotate(Vector3.up,o.spin*dt,Space.World);
                if(o.cometTail!=null)o.cometTail.rotation=Quaternion.LookRotation(o.velocity.sqrMagnitude>.01f?-o.velocity.normalized:-ship.forward,Vector3.up);
            }
            if(extractionTarget==null)return;
            if(!ModuleActive(extractionKind)||Vector3.Distance(ship.position,extractionTarget.position)>50){Log(ShipLog.Category.Warning,ModuleName(extractionKind)+" deactivated: insufficient power or target out of range.");if(moduleStates.TryGetValue(extractionKind,out var s))s.active=false;extractionTarget=null;return;}
            if(Time.time<extractionCycle)return;
            extractionCycle=Time.time+5;
            if(UnityEngine.Random.value>Mathf.Min(1,.5f+.05f*extractionAttempts++)){Log(ShipLog.Category.Systems,ModuleName(extractionKind)+" cycle unsuccessful; retrying.");return;}
            var target=extractionTarget;
            int amount=Mathf.Max(1,Mathf.RoundToInt(target.mass*UnityEngine.Random.Range(.08f,.18f)*(target.kind=="wreck"?1f:10f)));
            int commodity=target.kind=="comet"?1:target.kind=="wreck"?2:0;
            int accepted=Mathf.Min(amount,Mathf.Max(0,PlayerCargoCapacity-PlayerCargoUsed));
            playerCargo.Add((WorldTraffic.Commodity)commodity,accepted);
            Log(ShipLog.Category.Commerce,ModuleName(extractionKind)+": recovered "+accepted+" units of "+CommodityMarket.Names[commodity]+(amount>accepted?"; "+(amount-accepted)+" units lost to overflow":"")+".");
            Log(ShipLog.Category.Systems,ModuleName(extractionKind)+" deactivated: extraction complete.");
            moduleStates[extractionKind].active=false;extractionTarget=null;
            if(selectedRecoverable==target)selectedRecoverable=null;
            if(towedWreck==target)ReleaseTow("target extracted");
            recoverables.Remove(target);Destroy(target.visual.gameObject);
        }
        private void DrawRecoverableContacts(Vector3 center,float scale,float cx,float cy)
        {
            foreach(var o in recoverables){
                if(!ResourceDetected(o)||!RadarOn(o.kind=="wreck"?RadarFilter.Wrecks:RadarFilter.Small))continue;
                Vector3 d=SensorDelta(o.position-center);float x=cx+d.x*scale,y=cy-d.z*scale;
                DrawRadarDisc(x,y,3,o.kind=="wreck"?Color.gray:new Color(.75f,.65f,.45f));
                if(o==selectedRecoverable){DrawSelectionCorners(x,y,7);GUI.Label(new Rect(x+8,y-10,150,20),o.name);}
            }
        }
        private bool SelectRecoverableAt(Vector2 local,Vector3 center,float scale,Rect radar)
        {
            selectedRecoverable=null;float best=8;
            foreach(var o in recoverables){
                if(!ResourceDetected(o)||!RadarOn(o.kind=="wreck"?RadarFilter.Wrecks:RadarFilter.Small))continue;
                Vector3 d=SensorDelta(o.position-center);
                float dist=Vector2.Distance(local,new Vector2(radar.width*.5f+d.x*scale,radar.height*.5f-d.z*scale));
                if(dist<best){best=dist;selectedRecoverable=o;}
            }
            if(selectedRecoverable==null)return false;
            selectedNpc=null;selectedNavigationBody=null;return true;
        }
        private string moduleMapMode;
        private float marketPingUntil;
        private Vector3 marketPingOrigin, probePosition, probeDestination;
        private float probeExpires;
        private const float ProbeSensorRange=6000f;
        
        private bool ResourceDetected(Recoverable o)=>(showAllStellarObjects&&o.procedural)||Vector3.Distance(ship.position,o.position)<=BaseSensorRange;
        private bool selectedProbe;
        private bool ProbeSelected=>selectedProbe&&ModuleActive("probe")&&selectedNpc==null&&selectedNavigationBody==null&&selectedRecoverable==null;
        private void SelectProbe(bool sensors){selectedProbe=true;selectedNpc=null;selectedNavigationBody=null;selectedRecoverable=null;selectionFromSensors=sensors;}
        private void DrawProbeMarker(Vector2 p){DrawRadarDisc(p.x,p.y,4f,Color.cyan);if(ProbeSelected)DrawSelectionCorners(p.x,p.y,7f);}
        private void DrawProbeInfo(Rect p,bool redirect){
            DrawTargetHeading(p,"Reconnaissance Probe","Probe","",false);
            Rect art=TargetPortraitRect(p);DrawReadoutInset(art);DrawRadarDisc(art.center.x,art.center.y,Mathf.Min(art.width,art.height)*.2f,Color.cyan);
            float x=art.xMax+5,w=p.xMax-x-4,y=art.y,r=TargetInfoRow(p);var style=new GUIStyle(GUI.skin.label){fontSize=10};
            GUI.Label(new Rect(x,y,w,r),Vector3.Distance(probePosition,probeDestination)>1f?"Travelling":"Surveying",style);y+=r;
            GUI.Label(new Rect(x,y,w,r),"Distance: "+Vector3.Distance(ship.position,probePosition).ToString("0")+" SU",style);y+=r;
            GUI.Label(new Rect(x,y,w,r),"Lifetime: "+Mathf.CeilToInt(Mathf.Max(0,probeExpires-Time.time))+"s",style);
            if(redirect){if(GUI.Button(new Rect(p.x+5,p.yMax-30,p.width-10,25),"Redirect")&&moduleStates.TryGetValue("probe",out var state))ActivateModule("probe",state);}else FillTargetActions(p,0);
        }
        private readonly List<(int system,int stationType)> marketSignals=new List<(int,int)>();
        private static bool ModulePowerActivated(string id)=>id=="iff"||id=="jammer";
        private bool ModuleActive(string id)=>moduleStates.TryGetValue(id,out var s)&&(ModulePowerActivated(id)||s.active)&&ModuleConditions(id,s);
        private static bool ModuleImplemented(string id)=>id=="cargo_scanner"||id=="repair"||id=="radiation"||id=="emp"||id=="cloak"||id=="cartography"||id=="transwarp"||id=="market_receiver"||id=="probe"||id=="salvage"||id=="mining"||id=="tractor"||id=="interdictor"||id=="jammer"||id=="iff";
        private void ActivateModule(string id,ModuleState s)
        {
            if(ModulePowerActivated(id))return;
            if(id=="cargo_scanner"){if(s.active){FinishCargoScan("cancelled");return;}if(ModuleConditions(id,s)&&ModuleTargetInRange(id)){cargoScanTarget=selectedNpc;cargoScanEnds=Time.time+3f;s.active=true;Log(ShipLog.Category.Intelligence,"Cargo scan initiated.");}return;}
            if(id=="tractor"){StartTow(s);return;}
            if(id=="interdictor"){StartInterdict(s);return;}
            if(id=="salvage"||id=="mining"){
                if(s.active){s.active=false;extractionTarget=null;Log(ShipLog.Category.Systems,ModuleName(id)+" deactivated.");return;}
                if(selectedRecoverable==null||(id=="salvage")!=(selectedRecoverable.kind=="wreck")||Vector3.Distance(ship.position,selectedRecoverable.position)>50)return;
                extractionTarget=selectedRecoverable;extractionKind=id;extractionAttempts=0;extractionCycle=Time.time+5;s.active=true;Log(ShipLog.Category.Systems,ModuleName(id)+" activated on "+extractionTarget.name+".");return;
            }
            if(id=="cartography"||id=="transwarp"||id=="probe"){
                moduleMapMode=id;showStarmap=true;starmapExpanded=true;sensorExpanded=false;starmapPanned=false;return;
            }
            if(id=="emp"){
                if(worldTraffic!=null)foreach(var n in worldTraffic.Ships)
                    if(!n.Retired&&(n.TestAggressive||engagedNpcs.Contains(n)||n.Affiliation==WorldTraffic.Npc.Allegiance.Pirate)&&Vector3.Distance(n.Position,ship.position)<=100f){
                        n.ModuleStunnedUntil=Time.time+5f;n.CombatNextAttack=Mathf.Max(n.CombatNextAttack,Time.time+5f);
                    }
                s.readyAt=Time.time+300f;Log(ShipLog.Category.Systems,"EMP pulse emitted.");return;
            }
            if(id=="market_receiver"){
                showStarmap=true;starmapExpanded=true;sensorExpanded=false;starmapPanned=false;moduleMapMode=null;
                marketSignals.Clear();marketPings.Clear();marketPingOrigin=ship.position;marketPingUntil=Time.time+60f;
                foreach(var station in galaxy.Bodies){
                    if(station.Kind!=GalaxyChunkPrototype.BodyKind.Station)continue;
                    if(Vector3.Distance(galaxy.Stars[station.SystemIndex].Position,marketPingOrigin)>250000f)continue;
                    var signal=(station.SystemIndex,(int)station.StationType);
                    if(!marketSignals.Contains(signal))marketSignals.Add(signal);
                }
                s.readyAt=Time.time+600f;Log(ShipLog.Category.Intelligence,"Galactic Market Receiver: "+marketSignals.Count+" station-type signals found.");return;
            }
            if(!s.active&&!ModuleConditions(id,s))return;
            s.active=!s.active;Log(ShipLog.Category.Systems,ModuleName(id)+(s.active?" activated.":" deactivated."));
        }
        private bool HandleModuleMapClick(Rect map,Rect bounds)
        {
            if(string.IsNullOrEmpty(moduleMapMode))return false;
            var e=Event.current;
            if(!moduleStates.TryGetValue(moduleMapMode,out var s)||!ModuleConditions(moduleMapMode,s)){moduleMapMode=null;e.Use();return true;}
            Vector3 point=new Vector3(bounds.xMin+(e.mousePosition.x-map.x)/map.width*bounds.width,0,bounds.yMax-(e.mousePosition.y-map.y)/map.height*bounds.height);
            string id=moduleMapMode;e.Use();
            if(id=="transwarp"){
                if(Vector3.Distance(point,ship.position)>150000f)return true;
                TeleportTo(point);s.readyAt=Time.time+900f;Log(ShipLog.Category.Navigation,"TransWarp jump completed.");
            }else if(id=="cartography"){
                Vector3 direction=point-ship.position;if(direction.sqrMagnitude<1f)return true;
                surveyOrigin=ship.position;surveyDirection=direction.normalized;surveyUntil=Time.time+SurveyDuration;surveyPings.Clear();
                s.readyAt=Time.time+1200f;Log(ShipLog.Category.Intelligence,"Stellar Cartography survey initiated.");
            }else if(id=="probe"){
                if(!s.active){if(s.charges<=0)return true;s.charges--;s.active=true;probePosition=ship.position;probeExpires=Time.time+600f;}
                probeDestination=point;Log(ShipLog.Category.Intelligence,"Reconnaissance probe destination assigned.");
            }
            moduleMapMode=null;if(id!="cartography")starmapExpanded=false;return true;
        }
        private readonly Dictionary<int,Texture2D> specialStationIcons=new Dictionary<int,Texture2D>();
        private void DrawSpecialStationIcon(Rect rect,int type){
            if(GalaxyChunkPrototype.IsOutlawStation((GalaxyChunkPrototype.StationArchetype)type)){
                DrawMapGlyph(MapGlyph.OutlawStation,rect.center.x,rect.center.y,rect.width,OutlawMapColor);
                return;
            }
            if(!specialStationIcons.TryGetValue(type,out var texture)){
                const int size=64;
                texture=new Texture2D(size,size,TextureFormat.RGBA32,false);texture.filterMode=FilterMode.Bilinear;texture.wrapMode=TextureWrapMode.Clamp;
                Vector2[] hull={new Vector2(32,5),new Vector2(42,21),new Vector2(42,30),new Vector2(55,44),new Vector2(55,51),new Vector2(39,47),new Vector2(37,56),new Vector2(27,56),new Vector2(25,47),new Vector2(9,51),new Vector2(9,44),new Vector2(22,30),new Vector2(22,21)};
                Vector2[] flask={new Vector2(27,8),new Vector2(37,8),new Vector2(37,27),new Vector2(53,49),new Vector2(55,54),new Vector2(47,57),new Vector2(17,57),new Vector2(9,54),new Vector2(11,49),new Vector2(27,27)};
                bool Inside(Vector2 q,Vector2[] poly){bool hit=false;for(int i=0,j=poly.Length-1;i<poly.Length;j=i++){var a=poly[i];var b=poly[j];if((a.y>q.y)!=(b.y>q.y)&&q.x<(b.x-a.x)*(q.y-a.y)/(b.y-a.y)+a.x)hit=!hit;}return hit;}
                float Segment(Vector2 q,Vector2 a,Vector2 b){Vector2 d=b-a;return Vector2.Distance(q,a+d*Mathf.Clamp01(Vector2.Dot(q-a,d)/Mathf.Max(.001f,d.sqrMagnitude)));}
                for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                    Vector2 q=new Vector2(x+.5f,63.5f-y);bool ink=false;
                    if(type==6){ink=Inside(q,hull)&&!Inside(q,new[]{new Vector2(32,15),new Vector2(36,28),new Vector2(28,28)});ink|=Segment(q,new Vector2(27,59),new Vector2(37,59))<1.5f;}
                    else if(type==7){for(int i=0;i<flask.Length;i++)ink|=Segment(q,flask[i],flask[(i+1)%flask.Length])<2f;ink|=Segment(q,new Vector2(23,7),new Vector2(41,7))<2f;ink|=Inside(q,new[]{new Vector2(23,37),new Vector2(41,37),new Vector2(50,54),new Vector2(14,54)})&&Vector2.Distance(q,new Vector2(35,45))>3f;ink|=Vector2.Distance(q,new Vector2(30,29))<2.5f;}
                    else{float radius=Vector2.Distance(q,new Vector2(32,32));float c=Vector2.Distance(q,new Vector2(32,32));ink=Mathf.Abs(radius-26)<1.8f||(Mathf.Abs(c-15)<2.8f&&q.x<42)||Segment(q,new Vector2(32,9),new Vector2(32,55))<2.5f;}
                    texture.SetPixel(x,y,ink?Color.white:Color.clear);
                }
                texture.Apply();specialStationIcons[type]=texture;
            }
            GUI.DrawTexture(rect,texture,ScaleMode.ScaleToFit,true);
        }
        // Station symbols represent a system/archetype group, not necessarily
        // a single station. Collect the actual rendered hover target on Repaint.
        private int stationHoverSystem=-1,stationHoverType=-1;
        private int stationHoverCandidateSystem=-1,stationHoverCandidateType=-1;
        private bool stationHoverExpanded;
        private float stationHoverSince;
        private Rect stationHoverCandidateRect;
        private string[] stationHoverCandidateNames;
        private void ResetStarmapStationHover()
        {
            stationHoverSystem=stationHoverType=-1;
            stationHoverCandidateSystem=stationHoverCandidateType=-1;
            stationHoverCandidateNames=null;
        }
        private void TrackStarmapStationIcon(Rect map,Rect icon,int system,int type,string[] names)
        {
            if(Event.current.type!=EventType.Repaint)return;
            Vector2 mouse=Event.current.mousePosition; // local to map's GUI group
            if(!new Rect(0,0,map.width,map.height).Contains(mouse)||!icon.Contains(mouse))return;
            if(!starmapExpanded&&mouse.x>map.width-22f)return;
            stationHoverCandidateSystem=system;
            stationHoverCandidateType=type;
            stationHoverCandidateRect=new Rect(map.position+icon.position,icon.size);
            stationHoverCandidateNames=names;
        }
        private void DrawStarmapStationHover()
        {
            if(Event.current.type!=EventType.Repaint)return;
            Vector2 mouse=Event.current.mousePosition;
            bool allowed=stationHoverCandidateNames!=null&&stationHoverCandidateNames.Length>0&&
                !hudEditing&&!starmapDragging&&!starmapPointerDown&&!OverGlobalDevtools(mouse)&&!PlayerStatusContains(mouse);
            if(allowed)
            {
                for(int i=windowOrder.Count-1;i>=0;i--)
                {
                    int id=windowOrder[i];
                    if(!WindowVisible(id)||!WindowRect(id).Contains(mouse))continue;
                    allowed=id==1;
                    break;
                }
            }
            if(!allowed){ResetStarmapStationHover();return;}
            if(stationHoverSystem!=stationHoverCandidateSystem||stationHoverType!=stationHoverCandidateType||
                stationHoverExpanded!=starmapExpanded)
            {
                stationHoverSystem=stationHoverCandidateSystem;
                stationHoverType=stationHoverCandidateType;
                stationHoverExpanded=starmapExpanded;
                stationHoverSince=Time.unscaledTime;
            }
            if(Time.unscaledTime-stationHoverSince<1f)return;
            var style=new GUIStyle(GUI.skin.label){fontSize=11,alignment=TextAnchor.MiddleCenter};
            float width=0f;
            foreach(string name in stationHoverCandidateNames)
                width=Mathf.Max(width,style.CalcSize(new GUIContent(name)).x);
            width+=12f;
            float rowHeight=Mathf.Max(16f,style.lineHeight+2f);
            float height=rowHeight*stationHoverCandidateNames.Length+6f;
            Rect anchor=stationHoverCandidateRect;
            Rect tip=new Rect(Mathf.Clamp(anchor.center.x-width*.5f,0f,Mathf.Max(0f,Screen.width-width)),
                anchor.yMax+3f+height<=Screen.height?anchor.yMax+3f:Mathf.Max(0f,anchor.y-height-3f),width,height);
            DrawOpaqueDockingBackground(tip);
            GUI.Box(tip,GUIContent.none);
            for(int i=0;i<stationHoverCandidateNames.Length;i++)
                GUI.Label(new Rect(tip.x+6f,tip.y+3f+i*rowHeight,tip.width-12f,rowHeight),stationHoverCandidateNames[i],style);
        }
        private void DrawModuleMapOverlay(Rect map,Rect bounds)
        {
            Vector2 Point(Vector3 p)=>new Vector2((p.x-bounds.xMin)/bounds.width*map.width,(bounds.yMax-p.z)/bounds.height*map.height);
            if(starmapExpanded&&(moduleMapMode=="cartography"||surveyUntil>0)){
                Vector2 mouse=Event.current.mousePosition;
                Vector3 point=new Vector3(bounds.xMin+mouse.x/map.width*bounds.width,0,bounds.yMax-mouse.y/map.height*bounds.height);
                Vector3 coneOrigin=surveyUntil>0?surveyOrigin:ship.position;
                Vector3 direction=surveyUntil>0?surveyDirection:(point-ship.position).normalized;
                if(direction.sqrMagnitude>.01f){
                    Vector2 origin=Point(coneOrigin);Color color=new Color(.3f,.9f,.45f,.45f);
                    Vector2 previous=Point(coneOrigin+Quaternion.AngleAxis(-12.5f,Vector3.up)*direction*SurveyRange);
                    DrawStarmapConnection(origin,previous,color);
                    for(int i=1;i<=32;i++){Vector2 next=Point(coneOrigin+Quaternion.AngleAxis(-12.5f+25f*i/32f,Vector3.up)*direction*SurveyRange);DrawStarmapConnection(previous,next,color);previous=next;}
                    DrawStarmapConnection(origin,previous,color);
                }
            }
            if(starmapExpanded&&surveyUntil>0){
                Vector3 direction=Quaternion.AngleAxis(Mathf.Lerp(-12.5f,12.5f,SurveyProgress),Vector3.up)*surveyDirection;
                for(int trail=8;trail>=1;trail--){float progress=SurveyProgress-trail*.012f;if(progress<0)continue;Vector3 ghost=Quaternion.AngleAxis(Mathf.Lerp(-12.5f,12.5f,progress),Vector3.up)*surveyDirection;DrawStarmapConnection(Point(surveyOrigin),Point(surveyOrigin+ghost*SurveyRange),new Color(.25f,1f,.4f,.32f*(1f-trail/9f)));}
                DrawStarmapConnection(Point(surveyOrigin),Point(surveyOrigin+direction*SurveyRange),new Color(.25f,1f,.4f,.95f));
            }
            if(starmapExpanded){
                foreach(var ping in surveyPings)DrawMapPing(Point(galaxy.Stars[ping.Key].Position),Time.time-ping.Value,Color.green);
            }
            if(moduleMapMode=="transwarp"||starmapExpanded&&Time.time<marketPingUntil&&MarketRadius<250000f){
                bool jump=moduleMapMode=="transwarp";Vector3 origin=jump?ship.position:marketPingOrigin;
                float radius=jump?150000f:MarketRadius;
                Vector2 previous=Point(origin+Vector3.right*radius);
                for(int i=1;i<=96;i++){float a=i*Mathf.PI*2/96;Vector2 next=Point(origin+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*radius);DrawStarmapConnection(previous,next,new Color(.3f,.9f,.7f,.7f));previous=next;}
            }
            if(showStarmapStations||showStarmapHavens){
                foreach(var group in galaxy.Bodies.Where(body=>body.Kind==GalaxyChunkPrototype.BodyKind.Station&&StarmapStationTypeVisible((int)body.StationType)).GroupBy(body=>body.SystemIndex)){
                    var star=galaxy.Stars[group.Key];if(IsUnexploredStar(star)||!KnownStar(star.SystemIndex)||!StarmapSystemVisible(star))continue;
                    Vector2 p=Point(star.Position);if(p.x<0||p.x>map.width||p.y<0||p.y>map.height)continue;
                    int index=0;var old=GUI.color;GUI.color=new Color(.65f,.65f,.65f);
                    foreach(int type in group.Select(body=>(int)body.StationType).Distinct().OrderBy(type=>type)){
                        float x=p.x+5+(index%3)*12,y=p.y-15-(index/3)*12;
                        int[] commodityByStation={0,1,2,5,4,3};
                        Rect icon=new Rect(x,y,11,11);
                        if(type>=0&&type<commodityByStation.Length)DrawCommodityIcon(icon,commodityByStation[type]);
                        else DrawSpecialStationIcon(icon,type);
                        if(Event.current.type==EventType.Repaint&&icon.Contains(Event.current.mousePosition))
                            TrackStarmapStationIcon(map,icon,group.Key,type,group.Where(body=>(int)body.StationType==type)
                                .Select(body=>body.Name).OrderBy(name=>name,System.StringComparer.Ordinal).ToArray());
                        index++;
                    }
                    GUI.color=old;
                }
            }
            if((showStarmapStations||showStarmapHavens)&&starmapExpanded&&Time.time<marketPingUntil)foreach(var group in marketSignals.Where(s=>StarmapStationTypeVisible(s.stationType)).GroupBy(s=>s.system)){
                var star=galaxy.Stars[group.Key];
                if(!marketPings.TryGetValue(group.Key,out var reached)||!KnownStar(star.SystemIndex)||!StarmapSystemVisible(star))continue;
                Vector2 p=Point(star.Position);
                if(p.x<0||p.x>map.width||p.y<0||p.y>map.height)continue;
                int index=0;var old=GUI.color;GUI.color=new Color(.45f,1f,.55f);
                DrawRadarCircle(p.x,p.y,7f,new Color(.3f,1f,.45f,.85f));
                foreach(var signal in group.OrderBy(s=>s.stationType)){
                    float x=p.x+5+(index%3)*12,y=p.y-15-(index/3)*12;
                    float age=Time.time-reached;GUI.color=new Color(.45f,1f,.55f,age<.35f?.45f+.55f*Mathf.Abs(Mathf.Sin(age*30f)):1f);
                    int[] commodityByStation={0,1,2,5,4,3};
                    Rect icon=new Rect(x,y,11,11);
                    if(signal.stationType<commodityByStation.Length)DrawCommodityIcon(icon,commodityByStation[signal.stationType]);
                    else DrawSpecialStationIcon(icon,signal.stationType);
                    // Market sweeps reveal station types, not undiscovered names.
                    if(Event.current.type==EventType.Repaint&&icon.Contains(Event.current.mousePosition))
                        TrackStarmapStationIcon(map,icon,group.Key,signal.stationType,IsUnexploredStar(star)?null:
                            galaxy.Bodies.Where(body=>body.Kind==GalaxyChunkPrototype.BodyKind.Station&&body.SystemIndex==group.Key&&
                                (int)body.StationType==signal.stationType).Select(body=>body.Name).OrderBy(name=>name,System.StringComparer.Ordinal).ToArray());
                    DrawMapPing(new Vector2(x+5.5f,y+5.5f),age,new Color(.45f,1f,.55f));index++;
                }
                GUI.color=old;
            }
            if(ModuleActive("probe")){Vector2 p=Point(probePosition);
                if(ProbeSelected){Vector2 prev=Point(probePosition+Vector3.right*ProbeSensorRange);for(int i=1;i<=64;i++){float angle=i*Mathf.PI*2/64;Vector2 next=Point(probePosition+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*ProbeSensorRange);DrawStarmapConnection(prev,next,new Color(.25f,.85f,1f,.65f));prev=next;}}
                DrawProbeMarker(p); }
            if(!string.IsNullOrEmpty(moduleMapMode))GUI.Label(new Rect(8,8,map.width-16,24),moduleMapMode=="transwarp"?"CLICK TO ENGAGE TRANSWARP JUMP":"CLICK ANYWHERE ON STARMAP");
        }
        private void UpdateModuleWorld()
        {
            UpdateMapSweeps();
            if(!starmapExpanded)moduleMapMode=null;
            if(moduleStates.TryGetValue("probe",out var p)&&p.active){
                if(Time.time>=probeExpires){p.active=false;p.readyAt=Time.time+600f;}
                else{
                    probePosition=Vector3.MoveTowards(probePosition,probeDestination,1500f*Time.deltaTime);
                    foreach(var star in galaxy.Stars){
                        float distance=Vector3.Distance(star.Position,probePosition);
                        if(distance<=ProbeSensorRange)RecordStellarScan(star.SystemIndex);
                        if(distance<=galaxy.SystemRadius(star.SystemIndex))RecordModuleVisit(star.SystemIndex);
                    }
                }
            }
        }
        private void RecordModuleVisit(int system){
            knownSystems.Add(system);exploredSystems.Add(system);
            visitedSectors.Add(galaxy.GetSector(galaxy.Stars[system].Position));
            if(jumpNetwork!=null)foreach(var link in jumpNetwork.Connections){if(link.From==system)knownSystems.Add(link.To);if(link.To==system)knownSystems.Add(link.From);}
        }
        private string[] InstalledModuleIds=>activeShipDefinition?.installedModules??Array.Empty<string>();
        private void SyncModuleStates()
        {
            if(!ReferenceEquals(moduleOwner,activeShipDefinition)){moduleStates.Clear();moduleOwner=activeShipDefinition;}
            var ids=InstalledModuleIds;
            foreach(var id in moduleStates.Keys.ToArray())if(!ids.Contains(id))moduleStates.Remove(id);
            foreach(var id in ids)if(!moduleStates.ContainsKey(id))moduleStates[id]=new ModuleState{charges=id=="probe"?1:0};
        }
        private static int ModulePowerRequirement(string id)
        {
            switch(id){
                case "cargo_scanner":return 1;
                case "tractor":case "repair":case "jammer":return 3;
                case "probe":case "salvage":case "mining":case "market_receiver":case "cartography":case "iff":return 2;
                case "cloak":case "emp":return 4;
                case "radiation":case "interdictor":case "transwarp":return 6;
                default:return 0;
            }
        }
        private int ModulePowerUsed { get { SyncModuleStates();return moduleStates.Values.Sum(s=>s.power); } }
        private bool ModuleConditions(string id,ModuleState s)
        {
            if(s.power<ModulePowerRequirement(id))return false;

            if((id=="radiation"||id=="emp")&&systemPower[1]!=0||id=="transwarp"&&systemPower[3]!=0)return false;
            if(id=="repair"&&PowerUsed!=s.power)return false;
            return true;
        }
        private void UpdateModuleEffects()
        {
            SyncModuleStates();
            UpdateModuleWorld();
            UpdateCargoScan();
            UpdateIdentificationScan();
            DrawTractorRays();
            DrawSalvageRay();
            UpdateInterdict();
            UpdateInspectionVisuals();
            foreach(var pair in moduleStates)
            {
                var s=pair.Value;
                if(!s.active)continue;
                if(!ModuleConditions(pair.Key,s)){Log(ShipLog.Category.Warning,ModuleName(pair.Key)+" deactivated: power requirements not met.");s.active=false;if(pair.Key=="probe")s.readyAt=Time.time+600f;continue;}
                if(pair.Key=="repair")
                {
                    var d=ship==null?null:ship.GetComponent<ShipDurability>();
                    if(d==null||d.IsDestroyed||d.Hull>=d.MaxHull){s.active=false;continue;}
                    d.RepairHull(10f*Time.deltaTime);
                }
            }
        }
        private void DrawModulePowerRows(float x,float y,float w,float row,GUIStyle small)
        {
            foreach(string id in InstalledModuleIds)
            {
                if(ModulePowerRequirement(id)==0)continue;
                var s=moduleStates[id];
                var m=ModuleDefinition.Catalogue.FirstOrDefault(a=>a.id==id);
                PowerRowGeometry(x,y,w,row,out Rect label,out Rect minus,out Rect plus,out Rect cells);
                string name=id=="market_receiver"?"SIGNAL RECEIVER":(m?.name??id).ToUpperInvariant();
                GUI.Label(label,name,FitPowerLabel(small,name,label.width,label.height));
                var buttonStyle=FitPowerLabel(new GUIStyle(GUI.skin.button){fontSize=12},"+",minus.width,minus.height);
                if(GUI.Button(minus,"-",buttonStyle))s.power=Mathf.Max(0,s.power-1);
                if(GUI.Button(plus,"+",buttonStyle)&&PowerUsed<ReactorCapacity)s.power=Mathf.Min(6,s.power+1);
                float step=cells.width/6;
                for(int j=0;j<6;j++){
                    var r=new Rect(cells.x+j*step,cells.y,step,cells.height);
                    if(GUI.Button(r,GUIContent.none,GUIStyle.none)&&PowerUsed-s.power+j+1<=ReactorCapacity)s.power=j+1;
                    DrawRadarLine(new Rect(r.x,r.y+1,Mathf.Max(.5f,r.width-Mathf.Min(2,r.width*.2f)),Mathf.Max(1,r.height-2)),j<s.power?new Color(.3f,.72f,.85f):new Color(.15f,.22f,.28f));
                }
                y+=row;
            }
        }
        private Rect ModulePanelRect(int index)=>HudSection(6+index);
        private float CargoScanChance(ModuleState s,WorldTraffic.Npc target)=>target==null?0f:Mathf.Clamp01(1f-.5f*Mathf.Clamp01(Vector3.Distance(ship.position,target.Position)/120f)+.05f*Mathf.Max(0,s.power-1));
        private bool ModuleTargetInRange(string id){
            if(id=="cargo_scanner")return selectedNpc!=null&&!selectedNpc.Retired&&selectedNpc.State!=WorldTraffic.State.Docked&&Vector3.Distance(ship.position,selectedNpc.Position)<=120f;
            if(id=="tractor"){
                if(towedWreck!=null)return Vector3.Distance(ship.position,towedWreck.position)<=80;
                if(towedNpc!=null)return Vector3.Distance(ship.position,towedNpc.Position)<=80;
                if(selectedRecoverable!=null)return Vector3.Distance(ship.position,selectedRecoverable.position)<=80;
                if(selectedNpc!=null)return Vector3.Distance(ship.position,selectedNpc.Position)<=80;
                return false;
            }
            if(id=="salvage"||id=="mining"){
                var target=extractionKind==id&&extractionTarget!=null?extractionTarget:selectedRecoverable;
                return target!=null&&(id=="salvage")== (target.kind=="wreck")&&Vector3.Distance(ship.position,target.position)<=50;
            }
            return true;
        }
        private bool SelectWorldRecoverable(Vector2 screen){
            Recoverable nearest=null;float best=float.MaxValue;
            foreach(var o in recoverables){
                if(o.visual==null||Vector3.Distance(ship.position,o.position)>BaseSensorRange)continue;
                Vector3 p=viewCamera.WorldToScreenPoint(o.position);if(p.z<=0)continue;
                var art=o.visual.GetComponentInChildren<SpriteRenderer>();float radius=8;
                if(art!=null){var edge=viewCamera.WorldToScreenPoint(o.position+viewCamera.transform.right*art.bounds.extents.magnitude);radius=Mathf.Max(8,Mathf.Abs(edge.x-p.x));}
                float dist=Vector2.Distance(screen,new Vector2(p.x,p.y));if(dist<=radius&&dist<best){nearest=o;best=dist;}
            }
            selectedRecoverable=nearest;if(nearest==null)return false;
            selectedNpc=null;selectedNavigationBody=null;selectionFromSensors=false;return true;
        }
        private void DrawModuleHud()
        {
            SyncModuleStates();
            var ids=InstalledModuleIds;
            for(int i=0;i<ModulePanelCount;i++)
            {
                Rect p=ModulePanelRect(i);
                if(p.width<=0)continue;
                float sy=p.height/246f;
                GUI.Box(p,GUIContent.none);
                if(i>=ids.Length)continue;
                string id=ids[i];var s=moduleStates[id];
                var m=ModuleDefinition.Catalogue.FirstOrDefault(a=>a.id==id);
                if(m==null)continue;
                var label=new GUIStyle(GUI.skin.label){wordWrap=true,alignment=TextAnchor.MiddleCenter,fontSize=11};
                GUI.Label(new Rect(p.x+3,p.y+4*sy,p.width-6,34),m.name.ToUpperInvariant(),label);

                int required=ModulePowerRequirement(id);
                int allocated=s.power;
                if(required>0){
                    GUI.Label(new Rect(p.x+3,p.y+42*sy,p.width-6,16),"POWER",label);
                    float cell=Mathf.Min(13,(p.width-12)/required-3);
                    float start=p.center.x-(required*cell+(required-1)*3)*.5f;
                    for(int j=0;j<required;j++){
                        Rect r=new Rect(start+j*(cell+3),p.y+60*sy,cell,10);
                        bool boosted=(id=="tractor"||id=="cargo_scanner")&&allocated-required>j;
                        if(boosted)DrawRadarLine(new Rect(r.x-1,r.y-1,r.width+2,r.height+2),new Color(1f,.72f,.12f,.38f+.12f*Mathf.Sin(Time.unscaledTime*4)));
                        DrawRadarLine(r,boosted?new Color(1f,.88f,.28f):j<allocated?new Color(.3f,.72f,.85f):new Color(.15f,.22f,.28f));
                    }
                }
                if(id=="tractor"){
                    GUI.Label(new Rect(p.x+3,p.y+106*sy,p.width-6,18),"Strength "+Mathf.RoundToInt(TractorStrength*100)+"%",label);
                    if(TowActive){GUI.Label(new Rect(p.x+3,p.y+124*sy,p.width-6,18),"LOCK INTEGRITY",label);DrawReadoutInset(new Rect(p.x+7,p.y+143*sy,p.width-14,9));DrawRadarLine(new Rect(p.x+8,p.y+144*sy,(p.width-16)*towIntegrity/100,7),towIntegrity<30?new Color(.9f,.25f,.2f):new Color(.3f,.72f,.85f));GUI.Label(new Rect(p.x+3,p.y+153*sy,p.width-6,16),Mathf.RoundToInt(towIntegrity)+"%",label);}
                }
                if(id=="salvage"||id=="mining")GUI.Label(new Rect(p.x+3,p.y+106*sy,p.width-6,48),selectedRecoverable==null?"Select resource contact":selectedRecoverable.name+"\n"+Vector3.Distance(ship.position,selectedRecoverable.position).ToString("0")+" SU",label);
                if(id=="probe")GUI.Label(new Rect(p.x+3,p.y+106*sy,p.width-6,24),"Probes "+s.charges+" / 5",label);
                if(id=="repair"&&ship!=null){
                    var d=ship.GetComponent<ShipDurability>();
                    if(d!=null)GUI.Label(new Rect(p.x+3,p.y+106*sy,p.width-6,42),d.Hull.ToString("0")+" / "+d.MaxHull.ToString("0")+" HP\n+10 HP/sec",label);
                }
                if(id=="jammer")
                    GUI.Label(new Rect(p.x+3,p.y+106*sy,p.width-6,42),ModuleActive(id)?"Scan protection active":"Scan protection offline",label);
                if(id=="iff"&&worldTraffic!=null)
                {
                    bool compromised=worldTraffic.PlayerIffCompromised(worldTraffic.SystemAt(ship.position));
                    bool powered=ModuleActive("iff");
                    string identity=powered?(compromised?"Mask compromised\nLeave system to reset":"Standing masked\nApparent: 0.00"):
                        compromised?"Mask compromised\nLeave system to reset":"Standing unmasked";
                    var identityStyle=new GUIStyle(label);
                    identityStyle.normal.textColor=powered&&!compromised?new Color(.35f,.85f,.7f):compromised?new Color(1f,.65f,.25f):label.normal.textColor;
                    GUI.Label(new Rect(p.x+3,p.y+106*sy,p.width-6,42),identity,identityStyle);
                }
                bool implemented=ModuleImplemented(id);
                bool powerActivated=ModulePowerActivated(id);
                string status=powerActivated?(ModuleActive(id)?"ACTIVE":"Insufficient power"):!implemented?"Effect pending":s.active?(id=="cargo_scanner"?"SCANNING "+Mathf.CeilToInt(Mathf.Max(0,cargoScanEnds-Time.time))+"s":"ACTIVE"):Time.time<s.readyAt?"Cooldown "+Mathf.CeilToInt(s.readyAt-Time.time)+"s":(id=="tractor"||id=="salvage"||id=="mining"||id=="cargo_scanner")&&selectedRecoverable==null&&selectedNpc==null&&selectedNavigationBody==null?"No Target":id=="cargo_scanner"&&selectedNpc==null?"Invalid Target":!ModuleTargetInRange(id)?"Out of range":id=="tractor"&&TractorShielded?"Target shielded":ModuleConditions(id,s)?"READY":"Insufficient power";
                GUI.Label(new Rect(p.x+3,p.yMax-60,p.width-6,24),status,label);
                if(powerActivated)
                {
                    GUI.Label(new Rect(p.x+4,p.yMax-32,p.width-8,26),"AUTO / POWER",label);
                    continue;
                }
                bool old=GUI.enabled;GUI.enabled=old&&implemented&&(s.active||ModuleTargetInRange(id)&&(id!="tractor"||!TractorShielded)&&ModuleConditions(id,s)&&Time.time>=s.readyAt&&(id!="probe"||s.charges>0));
                if(GUI.Button(new Rect(p.x+4,p.yMax-32,p.width-8,26),id=="probe"?(s.active?"REDIRECT":"LAUNCH"):s.active?"STOP":id=="cargo_scanner"?"SCAN":"USE"))ActivateModule(id,s);
                GUI.enabled=old;
            }
        }
        private void DrawModuleConsumables(Rect area)
        {
            SyncModuleStates();
            DrawDroneSupply(area.x,area.y,area.width);
            if(!moduleStates.TryGetValue("probe",out var s))return;
            int unitPrice=freeStuff?0:1000;
            GUI.Label(new Rect(area.x,area.y+100,area.width,24),"Reconnaissance probes: "+s.charges+" / 5   Unit price: "+unitPrice.ToString("N0")+" ₵");
            int count=freeStuff?Math.Max(0,5-s.charges):(int)Math.Min(5-s.charges,Math.Max(0,AvailablePurchaseCredits/1000));
            bool old=GUI.enabled;GUI.enabled=old&&count>0;
            if(GUI.Button(new Rect(area.x,area.y+128,area.width,28),"Purchase "+count+" probes — "+(count*unitPrice)+" ₵")&&TrySpendCredits(count*unitPrice)){s.charges+=count;}
            GUI.enabled=old;
        }
    }
}
