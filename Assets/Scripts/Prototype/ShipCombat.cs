using UnityEngine;
using System.Collections.Generic;
namespace UniCom.Prototype
{
    // Shared combat state and the per-frame combat update. Weapon mounts, aiming and
    // projectiles are in DirectionalCombat.cs; destruction and recovery in ShipDestruction.cs.
    public sealed partial class SpaceMovementPrototype
    {
        private readonly HashSet<WorldTraffic.Npc> engagedNpcs=new HashSet<WorldTraffic.Npc>();
        private string combatShipId;
        private ShipDurability playerDurability;
        private Material combatLineMaterial;
        private Vector2? weaponPanelPosition;
        private float PlayerFireRange=>systemPower[4]==0?0f:DirectionalRange;
        private Rect WeaponPanelRect()=>UnifiedFlight?HudSection(HudWeapons):FloatingRect(weaponPanelPosition,new Rect(Screen.width-326,Screen.height*.5f-155,312,334));
        private bool CombatTargetValid(WorldTraffic.Npc n)=>n!=null&&!n.Retired&&n.State!=WorldTraffic.State.Docked&&n.State!=WorldTraffic.State.Jumping&&!n.Relativistic&&n.Visual!=null&&n.Visual.gameObject.activeInHierarchy;
        private void InitCombatNpc(WorldTraffic.Npc n)
        {
            if(n.CombatShields>=0)return;
            n.CombatShields=n.ShieldPower==0?0:n.Definition.shields;n.CombatHull=n.Definition.hull;
        }
        private void EnsureCombatShip()
        {
            if(activeShipDefinition==null||ship==null||combatShipId==activeShipDefinition.id)return;
            combatShipId=activeShipDefinition.id;engagedNpcs.Clear();
            playerDurability=ship.GetComponent<ShipDurability>();
            if(playerDurability!=null){playerDurability.RegenerationMultiplier=PowerFactor(1);playerDurability.ShieldDamageMultiplier=ShieldDamageFactor;}
            if(combatLineMaterial==null)combatLineMaterial=new Material(Shader.Find("Sprites/Default"));
        }
        private LineRenderer CombatLine(string name)
        {
            var obj=new GameObject(name);obj.transform.SetParent(transform,false);
            var line=obj.AddComponent<LineRenderer>();line.sharedMaterial=combatLineMaterial;line.useWorldSpace=true;
            line.positionCount=3;line.startWidth=.19f;line.endWidth=.035f;
            line.startColor=new Color(1,.83f,.55f,1);line.endColor=new Color(.55f,.55f,.55f,0);
            return line;
        }
        private void PaintGuidedTrail(LineRenderer line,Vector3 p,Vector3 direction,float speed)
        {
            float length=Mathf.Clamp(speed*.055f,.35f,10f);
            line.SetPosition(0,p);line.SetPosition(1,p-direction*.45f);line.SetPosition(2,p-direction*length);
        }
        private void DamageNpc(WorldTraffic.Npc n,float count,Vector3 incomingDirection,bool playerAttributed=false,WorldTraffic.Npc attacker=null)
        {
            InitCombatNpc(n);float remaining=count;
            float factor=ReactorRules.ShieldDamage(n.ShieldPower);float shield=Mathf.Min(n.CombatShields,remaining*factor);n.CombatShields-=shield;remaining-=shield/factor;n.CombatLastHit=Time.time;
            if(shield>0)ShieldFieldVisual.Ensure(n.Visual,n.Definition).Flash(incomingDirection);
            n.CombatHull=Mathf.Max(0,n.CombatHull-remaining);
            if(n.CombatHull<=0){
                if(playerAttributed&&worldTraffic!=null&&worldTraffic.ReportPlayerDestruction(n,ship.position,out var witness))
                    Log(ShipLog.Category.Warning,WorldTraffic.ReporterName(witness)+" reported ship destruction. Wanted status updated.");
                worldTraffic?.CargoShipDestroyed(n);
                if(playerAttributed)CountIncursionKill(n);
                // Before the wreck is made: what outlaws take is not left in it.
                SeizeOutlawLoot(n,attacker);
                CreateShipWreck(n);ShipExplosion(n.Visual.position,n.Definition.visualLength);n.Retired=true;n.Visual.gameObject.SetActive(false);
            }
        }
        private void UpdateCombat()
        {
            EnsureCombatShip();if(combatLineMaterial==null)return;
            float dt=Time.deltaTime;
            if(IsDocked||jumpTransitActive||relativisticDriveEngaged||playerDurability==null||playerDurability.IsDestroyed)engagedNpcs.Clear();
            engagedNpcs.RemoveWhere(n=>n.HailRestrained||!CombatTargetValid(n)||ModuleActive("cloak")&&Vector3.Distance(ship.position,n.Position)>WorldTraffic.CloakDecloakRadius||Vector3.Distance(ship.position,n.Visual.position)>Mathf.Max(PlayerFireRange,n.Definition.FireControlRange*1.25f));
            if(worldTraffic!=null&&!IsDocked&&!jumpTransitActive&&!relativisticDriveEngaged&&playerDurability!=null&&!playerDurability.IsDestroyed)
                foreach(var n in worldTraffic.Ships)if(!n.HailRestrained&&(n.EventParticipant?n.RaidRetaliates:n.TestEnemy&&n.TestAggressive||n.ModuleHostile||n.CombatOpponent==null&&n.Intent!=WorldTraffic.CombatIntent.Routine&&n.Intent!=WorldTraffic.CombatIntent.Escape&&!worldTraffic.RespondingToNpcOnly(n))&&CombatTargetValid(n)&&(!ModuleActive("cloak")||Vector3.Distance(ship.position,n.Position)<=WorldTraffic.CloakDecloakRadius)&&Vector3.Distance(ship.position,n.Visual.position)<=Mathf.Max(PlayerFireRange,n.FireRange))engagedNpcs.Add(n);
            if(worldTraffic!=null){
                worldTraffic.CombatTargetAvailable=!IsDocked&&!jumpTransitActive&&!relativisticDriveEngaged&&playerDurability!=null&&!playerDurability.IsDestroyed;
                worldTraffic.CombatTargetVelocity=velocity;
                worldTraffic.ObservedEnemyFireRange=PlayerFireRange;
                worldTraffic.ObservedEnemyStrength=(activeShipDefinition.hull+activeShipDefinition.shields)*Mathf.Max(1,activeShipDefinition.FireControlCapacity);
                foreach(var n in worldTraffic.Ships)n.CombatAlert=engagedNpcs.Contains(n);
            }
            UpdateDirectionalCombat(dt);
            if(worldTraffic!=null)foreach(var n in worldTraffic.Ships)
                if(n.ShieldPower==0){InitCombatNpc(n);n.CombatShields=0;}
                else if(n.CombatShields>=0&&!n.ModuleTowed&&!n.Retired&&n.CombatHull>0&&Time.time-n.CombatLastHit>=n.Definition.shieldRegenDelay)
                    n.CombatShields=Mathf.Min(n.Definition.shields,n.CombatShields+Mathf.Max(0f,n.Definition.shieldRegenRate)*ReactorRules.Factor(n.ShieldPower)*dt);
            if(playerDurability!=null)
                ShieldFieldVisual.Ensure(ship,activeShipDefinition).Draw(playerDurability.Shields,playerDurability.MaxShields,!IsDocked&&!relativisticDriveEngaged&&!jumpTransitActive,systemPower[1]);
            if(worldTraffic!=null)foreach(var n in worldTraffic.Ships)
                if(n.Visual!=null&&!n.Retired)
                    ShieldFieldVisual.Ensure(n.Visual,n.Definition).Draw(n.CombatShields<0?n.Definition.shields:n.CombatShields,n.Definition.shields,CombatTargetValid(n),n.ShieldPower);
            CheckPlayerDestruction();
            UpdateDestructionBursts(dt);
        }
    }
}
