using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace UniCom.Prototype
{
    // The Interdictor Generator (#78): an artificial gravity well that travels with the ship carrying it.
    // Fields are handed to the galaxy every frame, so every existing "inside a gravity well" rule applies:
    // no ship can spool its R-Drive inside one (the generator's own ship included) or stay in R-Drive.
    public sealed partial class SpaceMovementPrototype
    {
        private const float InterdictorCooldown=300f;
        private const float InterdictorNpcTriggerRange=500f;
        // How long an NPC holds its field after the last enemy has left the trigger range.
        private const float InterdictorNpcLinger=10f;
        private sealed class NpcInterdictor { public bool active; public float readyAt,lastEnemy; }
        private readonly Dictionary<WorldTraffic.Npc,NpcInterdictor> npcInterdictors=new Dictionary<WorldTraffic.Npc,NpcInterdictor>();
        private readonly List<GameObject> interdictionVisuals=new List<GameObject>();
        private Material interdictionMaterial;

        private void EndPlayerInterdiction(ModuleState s,string message)
        {
            s.active=false;
            s.readyAt=Time.time+InterdictorCooldown;
            Log(ShipLog.Category.Systems,message);
        }

        private void UpdateInterdictionFields()
        {
            if(galaxy==null)return;
            var fields=galaxy.InterdictionFields;
            fields.Clear();
            bool playerField=false;
            if(ship!=null&&moduleStates.TryGetValue("interdictor",out var s)&&s.active)
            {
                if(IsDocked||jumpTransitActive||playerWrecked||lifepodActive)EndPlayerInterdiction(s,"Interdictor field collapsed.");
                else if(ModuleActive("interdictor")){fields.Add(ship.position);playerField=true;}
            }
            if(worldTraffic!=null)
            {
                UpdateNpcInterdictors(fields);
                foreach(var n in worldTraffic.Ships)
                {
                    if(n.Retired||!n.Relativistic&&n.Spool<=0||!galaxy.IsInterdicted(n.Position))continue;
                    bool caughtByPlayer=playerField&&n.Relativistic&&(n.Position-ship.position).sqrMagnitude<=GalaxyChunkPrototype.ModuleGravityWellRadius*GalaxyChunkPrototype.ModuleGravityWellRadius;
                    n.Cooldown=Mathf.Max(n.Cooldown,n.Definition.rdCooldown);
                    n.Relativistic=false;n.Spool=0;
                    // Dragging a ship out of R-Drive is a hostile act on the player's part.
                    if(caughtByPlayer){n.ModuleStunnedUntil=Time.time+2;n.ModuleHostile=true;worldTraffic.NoticeNpcThreat(n,null,false);}
                }
            }
            DrawInterdictionFields(fields);
        }

        // UniCom ships built with a generator use it as a weapon against anything that might run.
        private void UpdateNpcInterdictors(List<Vector3> fields)
        {
            foreach(var gone in npcInterdictors.Keys.Where(n=>n.Retired||!worldTraffic.Ships.Contains(n)).ToArray())npcInterdictors.Remove(gone);
            foreach(var n in worldTraffic.Ships)
            {
                if(n.Retired||n.Definition==null||n.Affiliation!=WorldTraffic.Npc.Allegiance.UniCom||!n.Definition.IsBuiltInModule("interdictor"))continue;
                if(!npcInterdictors.TryGetValue(n,out var state)){state=new NpcInterdictor();npcInterdictors.Add(n,state);}
                bool able=WorldTraffic.ContactAvailable(n)&&!n.HailRestrained&&!n.ModuleTowed&&Time.time>=n.ModuleStunnedUntil&&n.Intent!=WorldTraffic.CombatIntent.Escape;
                bool enemy=able&&InterdictorEnemyNear(n);
                if(enemy)state.lastEnemy=Time.time;
                if(!state.active&&enemy&&Time.time>=state.readyAt)
                {
                    state.active=true;
                    if(ship!=null&&Vector3.Distance(ship.position,n.Position)<=BaseSensorRange)Log(ShipLog.Category.Warning,"Interdiction field detected: "+n.Definition.displayName+"-class.");
                }
                else if(state.active&&(!able||Time.time-state.lastEnemy>InterdictorNpcLinger))
                {
                    state.active=false;state.readyAt=Time.time+InterdictorCooldown;
                }
                if(state.active)fields.Add(n.Position);
            }
        }

        private bool InterdictorEnemyNear(WorldTraffic.Npc n)
        {
            float range=InterdictorNpcTriggerRange*InterdictorNpcTriggerRange;
            // The player counts while this ship is after them: provoked, or pursuing a reported crime.
            if(ship!=null&&!IsDocked&&!jumpTransitActive&&!playerWrecked&&!lifepodActive&&(ship.position-n.Position).sqrMagnitude<=range&&
                (!ModuleActive("cloak")||Vector3.Distance(ship.position,n.Position)<=WorldTraffic.CloakDecloakRadius)&&
                (StanceOf(n)==NpcStance.Aggressive||n.Incident!=null&&n.Incident.Suspect==null&&n.Incident.Contact))return true;
            var opponent=n.CombatOpponent;
            if(WorldTraffic.ContactAvailable(opponent)&&(opponent.Position-n.Position).sqrMagnitude<=range)return true;
            foreach(var other in worldTraffic.Ships)
                if(other!=n&&(other.EventOutlaw||other.Affiliation==WorldTraffic.Npc.Allegiance.Bandit)&&!other.HailRestrained&&
                    WorldTraffic.ContactAvailable(other)&&!WorldTraffic.CombatAllies(n,other)&&(other.Position-n.Position).sqrMagnitude<=range)return true;
            return false;
        }

        // A full-size hexagonal shell on the flight plane that is only seen where it glints.
        private void DrawInterdictionFields(List<Vector3> fields)
        {
            while(interdictionVisuals.Count<fields.Count)
            {
                if(interdictionMaterial==null)
                {
                    Shader shader=Resources.Load<Shader>("FX/InterdictionField");
                    if(shader==null)shader=Shader.Find("UniCom/InterdictionField");
                    if(shader==null){Debug.LogWarning("UniCom: interdiction field shader not found.");return;}
                    interdictionMaterial=new Material(shader);
                    interdictionMaterial.SetFloat("_Radius",GalaxyChunkPrototype.ModuleGravityWellRadius);
                }
                var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name="Interdiction field";
                Destroy(quad.GetComponent<Collider>());
                quad.transform.SetParent(transform,false);
                quad.transform.rotation=Quaternion.Euler(90f,0f,0f);
                quad.transform.localScale=Vector3.one*GalaxyChunkPrototype.ModuleGravityWellRadius*2f;
                var renderer=quad.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=interdictionMaterial;
                renderer.sortingOrder=25;
                interdictionVisuals.Add(quad);
            }
            for(int i=0;i<interdictionVisuals.Count;i++)
            {
                bool used=i<fields.Count;
                interdictionVisuals[i].SetActive(used);
                if(used)interdictionVisuals[i].transform.position=fields[i]+Vector3.up*1.5f;
            }
        }
    }
}
