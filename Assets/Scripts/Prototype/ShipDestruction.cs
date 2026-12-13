using System.Collections.Generic;
using UnityEngine;
namespace UniCom.Prototype
{
    // Player destruction, recovery choices and ship explosion effects.
    public sealed partial class SpaceMovementPrototype
    {
        private bool playerWrecked, lifepodActive, recoveryOffer;
        private void RecoverShip(bool pod){
            var runtime=ship.GetComponent<ShipSpriteRuntime>();
            if(runtime==null)return;
            if(pod){runtime.SelectLifepod();lifepodActive=true;}
            else{if(!runtime.SelectShip("shuttle_cherub"))return;lifepodActive=false;}
            systemPower[0]=systemPower[3]=pod?2:3;systemPower[1]=systemPower[4]=pod?0:3;systemPower[2]=pod?2:3;
            ApplyShipDefinition(activeShipDefinition);
            combatShipId=null;EnsureCombatShip();
            playerDurability.Initialize(activeShipDefinition);
            playerWrecked=false;recoveryOffer=false;
            // Docking hides the hull by deactivating its object, and undocking shows it again.
            // The renderer must be on now, or a ship accepted while docked stays invisible after undocking (#70).
            runtime.SetShipVisible(true);
        }
        private void RandomRecovery(){
            var safe=new List<GalaxyChunkPrototype.Body>();var fallback=new List<GalaxyChunkPrototype.Body>();
            int previous=ClosestStarIndex(ship.position);
            foreach(var body in galaxy.Bodies){
                if(body.Kind!=GalaxyChunkPrototype.BodyKind.Station||body.SystemIndex==previous||body.Freeport)continue;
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
        private sealed class DestructionBurst { public LineRenderer line; public Vector3 origin,direction; public float age,speed,lifetime,trail,width; }
        private void ShipExplosion(Vector3 origin,float length)
        {
            float size=Mathf.Max(2f,length);
            int count=Mathf.Clamp(Mathf.RoundToInt(38+size*4),48,240);
            for(int i=0;i<count;i++)
            {
                float angle=Random.Range(0f,Mathf.PI*2);
                var line=CombatLine("Ship explosion spark");line.positionCount=2;
                float width=Mathf.Max(.22f,size*.025f)*Random.Range(.65f,2.1f);
                line.startWidth=width;line.endWidth=0;
                Vector3 start=origin+Vector3.up+ResourceDirection()*size*Random.Range(0f,.28f);
                line.SetPosition(0,start);line.SetPosition(1,start);
                destructionBursts.Add(new DestructionBurst{line=line,origin=start,
                    direction=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle)),speed=Mathf.Max(12,size)*Random.Range(.65f,2.8f),
                    lifetime=Random.Range(.45f,1.65f),trail=Random.Range(.06f,.22f),width=width});
            }
            var flash=new GameObject("Ship explosion flash");flash.transform.position=origin+Vector3.up*1.2f;
            var ps=flash.AddComponent<ParticleSystem>();ConfigureRecoverableParticles(ps);
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.loop=false;main.duration=.3f;main.startLifetime=new ParticleSystem.MinMaxCurve(.25f,.75f);
            main.startSpeed=new ParticleSystem.MinMaxCurve(size*.15f,size*.8f);
            main.startSize=new ParticleSystem.MinMaxCurve(size*.25f,size*.85f);
            main.startColor=new ParticleSystem.MinMaxGradient(new Color(1,.95f,.7f,1),new Color(1,.45f,.08f,.95f));
            main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=100;
            var shape=ps.shape;shape.enabled=true;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=size*.18f;
            var emission=ps.emission;emission.rateOverTime=0;emission.SetBursts(new[]{new ParticleSystem.Burst(0f,(short)Mathf.Clamp(12+count/5,16,60))});
            var colors=ps.colorOverLifetime;colors.enabled=true;var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(new Color(1,.65f,.15f),.3f),new GradientColorKey(new Color(.8f,.12f,.02f),1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.8f,.25f),new GradientAlphaKey(0,1)});colors.color=gradient;
            var growth=ps.sizeOverLifetime;growth.enabled=true;growth.size=new ParticleSystem.MinMaxCurve(1f,AnimationCurve.Linear(0,.45f,1,1.5f));
            ps.GetComponent<ParticleSystemRenderer>().sortingOrder=30;ps.Play();Destroy(flash,1.2f);
        }
        private void UpdateDestructionBursts(float dt)
        {
            for(int i=destructionBursts.Count-1;i>=0;i--)
            {
                var b=destructionBursts[i];b.age+=dt;
                if(b.age>=b.lifetime){Destroy(b.line.gameObject);destructionBursts.RemoveAt(i);continue;}
                float t=b.age/b.lifetime;
                b.line.SetPosition(0,b.origin+b.direction*b.speed*b.age);
                b.line.SetPosition(1,b.origin+b.direction*b.speed*Mathf.Max(0,b.age-b.trail));
                b.line.startWidth=b.width*Mathf.Lerp(1f,.25f,t);
                b.line.startColor=new Color(1,Mathf.Lerp(1f,.25f,t),Mathf.Lerp(.8f,.05f,t),1-t*t);
                b.line.endColor=new Color(1,.25f,.05f,0);
            }
        }
        private void StopFlight()
        {
            autopilotActive=false;galacticAutopilot=false;autoSpeedDeparturePending=false;trackingNpc=null;
            if(relativisticDriveEngaged||relativisticDriveCharging)DisengageRelativisticDrive();
            relativisticDecelerating=false;relativisticCountdown=0;relativisticSpeed=0;velocity=Vector3.zero;angularVelocity=0;
            forwardInput=lateralInput=rotationInput=0;brakeInput=false;appliedConventionalThrust=false;
        }
        private void ClearCombatState()
        {
            foreach(var d in destructionBursts)Destroy(d.line.gameObject);destructionBursts.Clear();
            engagedNpcs.Clear();
        }
        private void CheckPlayerDestruction()
        {
            if(playerWrecked||lifepodActive||playerDurability==null||!playerDurability.IsDestroyed)return;
            playerWrecked=true;EndShipInteractions(true);
            if(activeShipDefinition.id!="shuttle_cherub"){
                var sprite=Resources.Load<Sprite>("Ships/"+activeShipDefinition.sprite);
                var wreck=CreateRecoverable(activeShipDefinition.displayName+"-class wreck","wreck",sprite,ship.position,velocity,activeShipDefinition.visualLength,activeShipDefinition.CurrentMass,0);
                if(wreck!=null){wreck.definition=activeShipDefinition;wreck.coastUntil=Time.time+15;wreck.visual.rotation=ship.rotation;wreck.spin=InitialWreckSpin(activeShipDefinition.visualLength);LeavePlayerCargo(wreck);}
            }
            playerCargo.Clear();System.Array.Clear(playerAverageCosts,0,playerAverageCosts.Length);
            LoseShipments("lost with the ship");
            if(playerCredits>0){Log(ShipLog.Category.Warning,"Shipboard credits lost: "+playerCredits.ToString("N0")+" ₵.");earnings.Record(EarningsKind.Destroyed,-playerCredits);playerCredits=0;}
            StopFlight();ClearCombatState();
            ShipExplosion(ship.position,activeShipDefinition.visualLength);
            ship.GetComponent<ShipSpriteRuntime>()?.SetShipVisible(false);
            sensorExpanded=false;starmapExpanded=false;receiverMapOpen=false;
            Log(ShipLog.Category.Warning,"Ship destroyed. Choose recovery option.");
        }
    }
}
