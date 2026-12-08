using System.Collections.Generic;
using UnityEngine;
using Body=UniCom.Prototype.GalaxyChunkPrototype.Body;

namespace UniCom.Prototype
{
    // Station-to-station trip estimates for job deadlines. Built on FlightEta, the figure the
    // galactic autopilot shows; see Design/Missions.md.
    public sealed partial class SpaceMovementPrototype
    {
        // Standard sublight speed, so a deadline does not depend on the ship looking at it.
        private const float JobSublightSpeed=45f;
        // Shorter hops are flown without the R-Drive, as the autopilot does.
        private const float JobSublightRange=500f;
        // Undocking, turning and the final approach.
        private const float JobDockingSeconds=20f;

        // Seconds from one station to each of the others, using the Jump Bridges the player's
        // autopilot would use.
        private Dictionary<Body,float> EstimateJobRoutes(Body origin,List<Body> destinations)
        {
            var wellExits=new Dictionary<Vector3,float>();
            var gates=new List<Body>();
            foreach(var pair in jumpBridgePairs)
                if(KnownJumpConnection(pair.Key.SystemIndex,pair.Value.SystemIndex))gates.Add(pair.Key);
            float[] cost=JobGateCosts(origin,gates,wellExits);

            var routes=new Dictionary<Body,float>();
            foreach(Body destination in destinations)
            {
                float best=JobLeg(origin.Position,destination.Position,wellExits);
                for(int i=0;i<gates.Count;i++)
                {
                    // Skip bridges that could not beat the best route even in a straight line.
                    if(cost[i]+Vector3.Distance(gates[i].Position,destination.Position)/EstimateDriveSpeed>=best)continue;
                    best=Mathf.Min(best,cost[i]+JobLeg(gates[i].Position,destination.Position,wellExits));
                }
                routes[destination]=best+JobDockingSeconds;
            }
            return routes;
        }

        // Shortest time from the origin to each bridge. A bridge in another system is reached
        // only through its partner, which is also how the autopilot plans.
        private float[] JobGateCosts(Body origin,List<Body> gates,Dictionary<Vector3,float> wellExits)
        {
            var cost=new float[gates.Count];
            var visited=new bool[gates.Count];
            var index=new Dictionary<Body,int>();
            for(int i=0;i<gates.Count;i++)
            {
                index[gates[i]]=i;
                cost[i]=gates[i].SystemIndex==origin.SystemIndex
                    ?JobLeg(origin.Position,gates[i].Position,wellExits)
                    :float.PositiveInfinity;
            }
            while(true)
            {
                int current=-1;
                for(int i=0;i<gates.Count;i++)
                    if(!visited[i]&&!float.IsInfinity(cost[i])&&(current<0||cost[i]<cost[current]))current=i;
                if(current<0)return cost;
                visited[current]=true;
                if(index.TryGetValue(jumpBridgePairs[gates[current]],out int partner))
                    cost[partner]=Mathf.Min(cost[partner],cost[current]+JumpBridgeTransitSeconds);
                for(int next=0;next<gates.Count;next++)
                {
                    if(visited[next]||gates[next].SystemIndex!=gates[current].SystemIndex)continue;
                    cost[next]=Mathf.Min(cost[next],cost[current]+JobLeg(gates[current].Position,gates[next].Position,wellExits));
                }
            }
        }

        // FlightEta covers R-Drive travel and spool. Gravity wells at either end are left and
        // entered at sublight, which is added on top.
        private float JobLeg(Vector3 from,Vector3 to,Dictionary<Vector3,float> wellExits)
        {
            float distance=Vector3.Distance(from,to);
            float sublight=JobWellExit(from,wellExits)+JobWellExit(to,wellExits);
            if(distance<=JobSublightRange||distance<=sublight)return distance/JobSublightSpeed;
            return FlightEta(from,to)+sublight/JobSublightSpeed;
        }

        // Distance to the edge of the deepest gravity well around a point.
        private float JobWellExit(Vector3 point,Dictionary<Vector3,float> wellExits)
        {
            if(wellExits.TryGetValue(point,out float exit))return exit;
            foreach(Body body in galaxy.Bodies)
            {
                float radius=GalaxyChunkPrototype.GravityWellRadius(body);
                if(radius<=0f)continue;
                float squared=(body.Position-point).sqrMagnitude;
                if(squared<radius*radius)exit=Mathf.Max(exit,radius-Mathf.Sqrt(squared));
            }
            wellExits[point]=exit;
            return exit;
        }
    }
}
