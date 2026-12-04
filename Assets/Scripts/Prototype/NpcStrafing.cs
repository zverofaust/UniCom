using UnityEngine;

namespace UniCom.Prototype
{
    // Combat positioning (#13). Near the preferred range an NPC holds its guns on the
    // target and only strafes slowly. Larger moves are flown nose first.
    public sealed partial class WorldTraffic
    {
        private const float StrafeSpeedShare=.25f;

        private void SteerCombatPosition(Npc n,float dt,Vector3 observer,Vector3 toward,float distance,
            float preferred,bool withdrawing,Vector3 targetVelocity)
        {
            float speed=n.Definition.maxSpeed*n.PropulsionFactor;
            float radial=Mathf.Clamp((distance-preferred)*.8f,-speed,speed);
            if(withdrawing)radial=Mathf.Min(radial,-speed*.35f);

            // The route is checked only as far as the firing position, not to the target itself.
            Vector3 station=observer-toward*preferred;
            bool blocked=distance>preferred&&!Clear(n.Position,station,n);

            // A wider band to leave than to return stops flip-flopping at the boundary.
            float gap=Mathf.Abs(distance-preferred);
            if(gap>Mathf.Max(20f,preferred*.35f))n.CombatRepositioning=true;
            else if(gap<Mathf.Max(8f,preferred*.12f))n.CombatRepositioning=false;

            if(blocked||n.CombatRepositioning)
            {
                Vector3 move=toward*radial+targetVelocity*.8f;
                if(blocked)move=(CombatDetour(n,station)-n.Position).normalized*speed;
                move.y=0;
                move=Vector3.ClampMagnitude(move,speed);
                if(move.sqrMagnitude>.01f)
                {
                    Vector3 course=move.normalized;
                    n.CombatHeading=course;
                    // Turn first; thrust builds as the nose comes round.
                    float aligned=Mathf.Clamp01(Vector3.Dot(n.FlightHeading,course));
                    CombatMove(n,move*aligned,dt);
                    return;
                }
            }

            n.CombatHeading=ChooseCombatHeading(n,toward,distance);
            Vector3 tangent=Vector3.Cross(Vector3.up,toward)*(n.Id%2==0?1:-1);
            bool light=n.Definition.shipType=="shuttle"||n.Definition.shipType=="corvette";
            float orbit=light?.3f:.15f;
            if(n.Intent==CombatIntent.Defend)orbit=Mathf.Max(orbit,.3f);
            Vector3 desired=Vector3.ClampMagnitude(toward*radial+tangent*speed*orbit+targetVelocity*.8f,speed);
            Vector3 right=Vector3.Cross(Vector3.up,n.FlightHeading);
            float sideways=Vector3.Dot(desired,right);
            float limit=speed*StrafeSpeedShare;
            desired+=right*(Mathf.Clamp(sideways,-limit,limit)-sideways);
            CombatMove(n,desired,dt);
        }

        // Next waypoint around whatever is in the way, replanned at a modest rate.
        private Vector3 CombatDetour(Npc n,Vector3 goal)
        {
            if(simulationTime>=n.CombatPlanAt||(n.CombatWaypoint-n.Position).sqrMagnitude<100f)
            {
                n.CombatPlanAt=simulationTime+1.5f;
                var route=FindNpcPath(n.Position,goal,n);
                n.CombatWaypoint=goal;
                if(route!=null)foreach(var point in route)
                {
                    if((point-n.Position).sqrMagnitude<100f)continue;
                    n.CombatWaypoint=point;
                    break;
                }
            }
            return n.CombatWaypoint;
        }
    }
}
