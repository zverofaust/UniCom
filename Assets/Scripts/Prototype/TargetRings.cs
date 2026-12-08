using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    // Marks around ships in the flight viewport: red or yellow corner brackets for hostiles (#33),
    // and the player's missile and torpedo lock with its dotted yellow ring (#32).
    public sealed partial class SpaceMovementPrototype
    {
        private static readonly Color HostileBracketColor=new Color(.58f,.07f,.07f,.95f);
        private static readonly Color SelectedHostileBracketColor=new Color(1f,.2f,.2f,1f);
        // Hostile but not attacking the player (#73, #83): yellow until it fires on you or you fire on it,
        // and again while an attacker is fleeing.
        private static readonly Color WaryBracketColor=new Color(.8f,.68f,.06f,.95f);
        private static readonly Color SelectedWaryBracketColor=new Color(1f,.9f,.2f,1f);
        private static readonly Color LockRingColor=new Color(1f,.86f,.15f,.9f);
        private readonly List<MeshFilter> targetRings=new List<MeshFilter>();
        private readonly Dictionary<WorldTraffic.Npc,float> lockRingProgress=new Dictionary<WorldTraffic.Npc,float>();
        private Material targetRingMaterial;
        private int targetRingsUsed;

        private void UpdateTargetRings()
        {
            targetRingsUsed=0;
            bool visible=ship!=null&&viewCamera!=null&&worldTraffic!=null&&
                !IsDocked&&!jumpTransitActive&&!playerWrecked;
            if(visible)DrawLockRings();
            for(int i=targetRingsUsed;i<targetRings.Count;i++)targetRings[i].gameObject.SetActive(false);
        }

        // Half-width of the corner brackets around a ship, in screen pixels.
        private float ShipBracketHalf(WorldTraffic.Npc n,Vector3 screen)
        {
            Vector3 edge=viewCamera.WorldToScreenPoint(n.Visual.position+
                viewCamera.transform.right*n.Definition.visualLength*.5f);
            return Mathf.Clamp(Mathf.Abs(edge.x-screen.x)+8f,12f,1000f);
        }

        // The colour shows the threat the ship poses now, not its stance (see NpcStance.cs):
        // red while Aggressive and still coming at the player, yellow otherwise, including an
        // Aggressive ship that is fleeing. It goes back to red if it turns on the player again.
        private bool SensorAggressive(WorldTraffic.Npc n)=>
            StanceOf(n)==NpcStance.Aggressive&&n.Intent!=WorldTraffic.CombatIntent.Escape;

        private Color HostileTint(WorldTraffic.Npc npc,bool selected)=>SensorAggressive(npc)
            ?(selected?SelectedHostileBracketColor:HostileBracketColor)
            :(selected?SelectedWaryBracketColor:WaryBracketColor);

        // Unselected hostiles only; the selected ship's brackets come from the selection indicator.
        private void DrawHostileBrackets()
        {
            if(viewCamera==null||ship==null||worldTraffic==null||
                IsDocked||jumpTransitActive||playerWrecked)return;
            float rangeSquared=BaseSensorRange*BaseSensorRange;
            foreach(var n in worldTraffic.Ships)
            {
                if(n==selectedNpc||!ShipContactAvailable(n)||n.Visual==null||!SensorHostile(n))continue;
                if((n.Visual.position-ship.position).sqrMagnitude>rangeSquared)continue;
                Vector3 p=viewCamera.WorldToScreenPoint(n.Visual.position);
                if(p.z<=0f)continue;
                DrawSelectionCorners(p.x,Screen.height-p.y,ShipBracketHalf(n,p),HostileTint(n,false));
            }
        }

        // A launcher locks the selected ship while it stays inside the launcher's arc and range.
        // The cursor plays no part: CTRL with LMB fires, and automatic fire still needs a hostile.
        private void TickPlayerGuidedMount(DirectionalMount m,WeaponMode mode,bool available,
            bool aiming,bool trigger,float dt)
        {
            m.outsideManualTime=aiming?0f:Mathf.Min(3f,m.outsideManualTime+dt);
            bool manualFire=mode==WeaponMode.ManualFire&&aiming&&trigger;
            bool automatic=mode==WeaponMode.AutonomousFire||
                mode==WeaponMode.ManualFire&&m.outsideManualTime>=3f;

            WorldTraffic.Npc target=null;
            if(available&&mode!=WeaponMode.HoldFire&&worldTraffic!=null)
            {
                if(CombatTargetValid(selectedNpc)&&EnvelopeContains(ship,m,selectedNpc.Visual.position,false))
                    target=selectedNpc;
                // Autonomous launchers still defend against hostiles when the selection is not one.
                if(target==null&&automatic||mode==WeaponMode.AutonomousFire&&!AutomaticFireAllowed(target))
                    target=DirectionalTarget(ship,m,ship.position,false)??target;
            }

            bool fire=target!=null&&(manualFire||automatic&&AutomaticFireAllowed(target));
            Vector3 aim=target!=null?target.Visual.position:ship.position;
            TickDirectionalMount(directionalPlayer,m,ship,null,ReactorRules.Weapon(systemPower[4]),dt,
                false,target!=null,fire,aim,target);
        }

        private bool AutomaticFireAllowed(WorldTraffic.Npc n) =>
            n!=null&&!n.HailRestrained&&engagedNpcs.Contains(n);

        private void DrawLockRings()
        {
            lockRingProgress.Clear();
            if(directionalPlayer==null)return;
            // Several launchers on one target share a ring showing the most advanced lock.
            foreach(var m in directionalPlayer.mounts)
            {
                if(!GuidedKind(m.state.Definition.Kind)||m.lockTime<=0f||!CombatTargetValid(m.locked))continue;
                float progress=Mathf.Clamp01(m.lockTime/Mathf.Max(.01f,m.state.Definition.AimTime));
                if(!lockRingProgress.TryGetValue(m.locked,out float best)||progress>best)
                    lockRingProgress[m.locked]=progress;
            }
            foreach(var entry in lockRingProgress)
            {
                if(!TryRingScale(entry.Key,out float radius,out float pixel))continue;
                float size=radius*Mathf.Lerp(2.6f,1.3f,entry.Value);
                DrawTargetRing(entry.Key.Visual.position,size,pixel*2f,LockRingColor,24,.45f);
            }
        }

        // Radius that clears the hull, and the world size of one screen pixel there.
        private bool TryRingScale(WorldTraffic.Npc n,out float radius,out float pixel)
        {
            radius=pixel=0f;
            Vector3 center=viewCamera.WorldToScreenPoint(n.Visual.position);
            if(center.z<=0f)return false;
            Vector3 edge=viewCamera.WorldToScreenPoint(n.Visual.position+viewCamera.transform.right);
            float pixelsPerUnit=Vector2.Distance(center,edge);
            if(pixelsPerUnit<=.0001f)return false;
            pixel=1f/pixelsPerUnit;
            radius=Mathf.Max(n.Definition.visualLength*.62f,pixel*12f);
            return true;
        }

        // A ring of equal arcs; fill is the drawn share of each arc, so below 1 reads as dotted.
        private void DrawTargetRing(Vector3 center,float radius,float width,Color color,int arcs,float fill)
        {
            if(targetRingMaterial==null)targetRingMaterial=new Material(Shader.Find("Sprites/Default"));
            if(targetRingsUsed==targetRings.Count)
            {
                var go=new GameObject("Target ring");
                go.transform.SetParent(transform,false);
                var created=go.AddComponent<MeshFilter>();
                created.mesh=new Mesh();
                created.mesh.MarkDynamic();
                var renderer=go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=targetRingMaterial;
                renderer.sortingOrder=23;
                targetRings.Add(created);
            }
            var filter=targetRings[targetRingsUsed++];
            filter.gameObject.SetActive(true);

            var vertices=new Vector3[arcs*4];
            var colors=new Color[arcs*4];
            var triangles=new int[arcs*6];
            float inner=Mathf.Max(0f,radius-width*.5f),outer=radius+width*.5f;
            center.y+=.75f;
            for(int i=0;i<arcs;i++)
            {
                float start=i*Mathf.PI*2f/arcs,end=(i+fill)*Mathf.PI*2f/arcs;
                var a=new Vector3(Mathf.Cos(start),0f,Mathf.Sin(start));
                var b=new Vector3(Mathf.Cos(end),0f,Mathf.Sin(end));
                int v=i*4,t=i*6;
                vertices[v]=filter.transform.InverseTransformPoint(center+a*inner);
                vertices[v+1]=filter.transform.InverseTransformPoint(center+a*outer);
                vertices[v+2]=filter.transform.InverseTransformPoint(center+b*inner);
                vertices[v+3]=filter.transform.InverseTransformPoint(center+b*outer);
                for(int k=0;k<4;k++)colors[v+k]=color;
                triangles[t]=v;
                triangles[t+1]=v+2;
                triangles[t+2]=v+1;
                triangles[t+3]=v+1;
                triangles[t+4]=v+2;
                triangles[t+5]=v+3;
            }
            var mesh=filter.mesh;
            mesh.Clear();
            mesh.vertices=vertices;
            mesh.colors=colors;
            mesh.triangles=triangles;
            mesh.RecalculateBounds();
        }
    }
}
