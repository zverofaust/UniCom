using UnityEngine;
using System.Collections.Generic;

namespace UniCom.Prototype
{
    // Shared bounded visibility graph. Endpoint wells permit local departure/arrival;
    // intervening wells are treated as obstacles when planning a drive route.
    internal static class FlightRoute
    {
        private static bool Solid(GalaxyChunkPrototype.Body b)=>GalaxyChunkPrototype.IsFlightObstacle(b.Kind);
        private static bool Well(GalaxyChunkPrototype.Body b)=>b.Kind==GalaxyChunkPrototype.BodyKind.Star||b.Kind==GalaxyChunkPrototype.BodyKind.JumpBridge||GalaxyChunkPrototype.IsOffsetPlanet(b.Kind);
        private static float DistanceToSegment(Vector3 p,Vector3 a,Vector3 b){
            Vector3 d=b-a;return Vector3.Distance(p,a+d*Mathf.Clamp01(Vector3.Dot(p-a,d)/Mathf.Max(.001f,d.sqrMagnitude)));
        }
        internal static float WellClearance(GalaxyChunkPrototype galaxy,Vector3 a,Vector3 b){
            Vector3 d=b-a;float length=d.magnitude;if(length<.001f)return 0;
            Vector3 dir=d/length;float result=length;
            foreach(var body in galaxy.Bodies){
                if(!Well(body))continue;
                Vector3 r=body.Position-a;float p=Vector3.Dot(r,dir),radius=galaxy.DrivePlanningWellRadius(body);
                float q=(r-dir*p).sqrMagnitude;if(q>=radius*radius)continue;
                float h=Mathf.Sqrt(radius*radius-q);if(p+h<0||p-h>length)continue;
                result=Mathf.Min(result,Mathf.Max(0,p-h));
            }
            return result;
        }
        internal static List<Vector3> Plan(GalaxyChunkPrototype galaxy,Vector3 start,Vector3 goal,float padding,bool drive,bool hazeDeparture=true,GalaxyChunkPrototype.Body avoidDust=null){
            // Leave through the nearest radial boundary, not through the far side
            // of the disk toward the final destination. Then resume ordinary route.
            var dust=hazeDeparture?galaxy.ContainingProtostar(start):null;
            if(dust!=null&&(goal-dust.Position).sqrMagnitude>Mathf.Pow(galaxy.SystemRadius(dust.SystemIndex),2f))
            {
                Vector3 outward=start-dust.Position;outward.y=0f;
                if(outward.sqrMagnitude<.01f){outward=goal-dust.Position;outward.y=0f;}
                if(outward.sqrMagnitude<.01f)outward=Vector3.forward;
                Vector3 exit=dust.Position+outward.normalized*(galaxy.SystemRadius(dust.SystemIndex)+padding+100f);
                var departure=Plan(galaxy,start,exit,padding,false,false);
                var onward=Plan(galaxy,exit,goal,padding,drive,false,dust);
                if(departure!=null&&onward!=null){departure.AddRange(onward);return departure;}
                // If the exact radial exit is obstructed, the normal graph still
                // provides a navigable sublight fallback rather than stalling.
            }
            var bodies=new List<GalaxyChunkPrototype.Body>();var radii=new List<float>();
            foreach(var body in galaxy.Bodies){
                if(!Solid(body)&&!(drive&&Well(body)))continue;
                float radius=Solid(body)?GalaxyChunkPrototype.ObstacleEnvelopeRadius(body)+padding:0f;
                if((drive&&Well(body))||body==avoidDust){
                    // Even with R-Drive powered down, the departure route must not
                    // cut back through the same disk after reaching its edge.
                    float well=galaxy.DrivePlanningWellRadius(body)+(body==avoidDust?0f:padding+20f);
                    if(Vector3.Distance(start,body.Position)>well&&Vector3.Distance(goal,body.Position)>well)radius=well;
                }
                if(radius>0){bodies.Add(body);radii.Add(radius);}
            }
            bool Clear(Vector3 a,Vector3 b){
                for(int i=0;i<bodies.Count;i++){
                    if(GalaxyChunkPrototype.TryStardockSegmentClear(bodies[i],a,b,padding,out bool rectangleClear)){if(!rectangleClear)return false;continue;}
                    Vector3 c=bodies[i].Position;float r=radii[i];
                    if((a-c).sqrMagnitude<r*r&&Vector3.Dot(b-a,a-c)>=0&&(b-c).sqrMagnitude>(a-c).sqrMagnitude)continue;
                    if(DistanceToSegment(c,a,b)<r)return false;
                }return true;
            }
            if(Clear(start,goal))return new List<Vector3>{goal};
            var indices=new List<int>();
            for(int i=0;i<bodies.Count;i++)if(DistanceToSegment(bodies[i].Position,start,goal)<radii[i]+2000f)indices.Add(i);
            indices.Sort((i,j)=>(DistanceToSegment(bodies[i].Position,start,goal)-radii[i]).CompareTo(DistanceToSegment(bodies[j].Position,start,goal)-radii[j]));
            var nodes=new List<Vector3>{start,goal};
            for(int k=0;k<Mathf.Min(24,indices.Count);k++){
                int i=indices[k];float radius=radii[i]/Mathf.Cos(Mathf.PI/16f)+Mathf.Max(30f,padding);
                for(int j=0;j<16;j++){
                    float t=j*Mathf.PI/8f;Vector3 p=bodies[i].Position+new Vector3(Mathf.Cos(t),0,Mathf.Sin(t))*radius;
                    if(Clear(p,p))nodes.Add(p);
                }
            }
            int n=nodes.Count;var cost=new float[n];var prev=new int[n];var done=new bool[n];
            for(int i=0;i<n;i++){cost[i]=float.PositiveInfinity;prev[i]=-1;}cost[0]=0;
            for(int k=0;k<n;k++){
                int at=-1;float best=float.PositiveInfinity;
                for(int i=0;i<n;i++){float score=cost[i]+Vector3.Distance(nodes[i],goal);if(!done[i]&&score<best){at=i;best=score;}}
                if(at<0)break;if(at==1){var result=new List<Vector3>();for(int i=1;i>0;i=prev[i])result.Add(nodes[i]);result.Reverse();return result;}
                done[at]=true;
                for(int i=1;i<n;i++){if(done[i])continue;float c=cost[at]+Vector3.Distance(nodes[at],nodes[i]);if(c<cost[i]&&Clear(nodes[at],nodes[i])){cost[i]=c;prev[i]=at;}}
            }
            return null;
        }
    }
    public sealed partial class SpaceMovementPrototype
    {
        private GalaxyChunkPrototype.Body selectedNavigationBody;
        private bool autopilotActive;
        private GalaxyChunkPrototype.Body autopilotDestination;
        private Vector3 autopilotPoint;
        private bool autopilotPointValid;
        private Vector3 autopilotBodyArrivalPoint;
        private bool autopilotBodyArrivalValid;
        private bool autoSpeedDeparturePending;
        private bool autopilotFinalApproach;
        private string DestinationLabel => autopilotDestination != null ? autopilotDestination.Name :
            autopilotPointValid ? "WAYPOINT (" + Mathf.RoundToInt(autopilotPoint.x) + ", " +
                Mathf.RoundToInt(autopilotPoint.z) + ")" : "NONE";
        private bool HasNavigationTarget => autopilotDestination != null || autopilotPointValid;
        private Vector3 NavigationGoal => autopilotDestination != null ?
            (autopilotBodyArrivalValid ? autopilotBodyArrivalPoint : ArrivalPoint(autopilotDestination)) : autopilotPoint;
        private readonly List<Vector3> navigationRoute = new List<Vector3>();
        private float routeRefreshTimer;
        private int routeWaypointIndex;

        // Small corrections can be steered at FTL; larger turns require a
        // sublight realignment before the drive may be engaged again.
        private const float FtlCourseCorrectionAngle = 12f;
        private const float FtlEngageAngle = 3f;
        private float autoDriveRetryAfter;
        private bool autoDriveSpool;

        private void RetargetAutopilot()
        {
            Log(ShipLog.Category.Navigation,"Autopilot engaged. Destination: "+(galacticAutopilot&&galacticDestination!=null?ChartedObjectName(galacticDestination)+" (next leg: "+DestinationLabel+")":DestinationLabel)+".");
            autopilotActive = true;
            autopilotFinalApproach = false;
            autoSpeedDeparturePending = DestinationOutsideInnerRing();
            autoDriveRetryAfter=0f;
            if(autoSpeedDeparturePending)ExemptHeldThrust();
            if(autoSpeedDeparturePending&&galaxy.IsInGravityWell(ship.position))
            {
                if(InterdictorInterfering())WarnGravityWell();
                Log(ShipLog.Category.Systems,"Approaching escape vector.");
            }
            navigationRoute.Clear();
            routeWaypointIndex = 0;
            routeRefreshTimer = 0f;
            RebuildNavigationRoute();
            if (!relativisticDriveEngaged && !relativisticDriveCharging) return;
            Vector3 heading = navigationRoute.Count > 0
                ? navigationRoute[0] - ship.position : NavigationGoal - ship.position;
            heading.y = 0f;
            float deviation = heading.sqrMagnitude > 0.01f
                ? Mathf.Abs(Vector3.SignedAngle(ship.forward, heading, Vector3.up)) : 0f;
            if (deviation > FtlCourseCorrectionAngle || !DestinationOutsideInnerRing())
            {
                DisengageRelativisticDrive();
            }
        }

        private void SelectNavigationBody(GalaxyChunkPrototype.Body body, bool navigate)
        {
            if (navigate) galacticAutopilot = false;
            selectedNpc = null;
            selectedNavigationBody = body;
            if (navigate && body != null)
            {
                autopilotDestination = body;
                autopilotBodyArrivalPoint = ArrivalPoint(body);
                autopilotBodyArrivalValid = true;
                autopilotPointValid = false;
                RetargetAutopilot();
            }
        }

        private void NavigateToPoint(Vector3 point)
        {
            galacticAutopilot = false;
            autopilotDestination = null;
            autopilotBodyArrivalValid = false;
            autopilotPoint = point;
            autopilotPointValid = true;
            RetargetAutopilot();
        }

        private void ToggleAutopilot()
        {
            if (autopilotActive) { Log(ShipLog.Category.Navigation,"Autopilot disengaged."); autopilotActive = false; autopilotFinalApproach = false; return; }
            if (!HasNavigationTarget && selectedNavigationBody != null)
            {
                autopilotDestination = selectedNavigationBody;
                autopilotBodyArrivalPoint = ArrivalPoint(selectedNavigationBody);
                autopilotBodyArrivalValid = true;
            }
            if (!HasNavigationTarget) return;
            RetargetAutopilot();
        }

        private bool AutopilotAlignedForFtl()
        {
            if (navigationRoute.Count == 0 || ship == null) return false;
            Vector3 delta = navigationRoute[Mathf.Min(routeWaypointIndex,
                navigationRoute.Count - 1)] - ship.position;
            delta.y = 0f;
            if (delta.sqrMagnitude < 1f) return false;
            return Mathf.Abs(Vector3.SignedAngle(ship.forward, delta, Vector3.up)) <=
                FtlEngageAngle && Mathf.Abs(angularVelocity) < 2f;
        }

        // The autopilot comes out of the drive this far short of its goal. Gravity wells are not
        // counted in it: bound for something inside its own well, the ship stays in drive until
        // braking will bring it to sublight at the well's edge.
        private const float DriveSafetyMargin = 300f;
        private float DriveBraking(float speed) => Mathf.Max(0f, speed * speed - maxSpeed * maxSpeed) /
            (2f * RelativisticExitDeceleration) + speed * Time.fixedDeltaTime;
        private float ApproachRange
        {
            get
            {
                float depth = autopilotDestination == null ? 0f :
                    GalaxyChunkPrototype.GravityWellRadius(autopilotDestination) -
                    Vector3.Distance(NavigationGoal, autopilotDestination.Position);
                return Mathf.Max(12f, depth > 0f ? depth : DriveSafetyMargin) + DriveBraking(velocity.magnitude);
            }
        }
        private bool DestinationOutsideInnerRing()
        {
            if (!HasNavigationTarget) return false;
            // Inner ring is one third of the selected sensor tier.
            return !autopilotFinalApproach &&
                Vector3.Distance(ship.position, NavigationGoal) > ApproachRange;
        }

        private void UpdateAutopilotInputs(float dt)
        {
            if (!autopilotActive || !HasNavigationTarget) return;
            // Transition to sublight for final approach; do not re-spool.
            if (!autopilotFinalApproach &&
                Vector3.Distance(ship.position, NavigationGoal) <= ApproachRange)
            {
                autopilotFinalApproach = true;
                autoSpeedDeparturePending = false;
                if (relativisticDriveEngaged || relativisticDriveCharging)
                    DisengageRelativisticDrive();
            }
            routeRefreshTimer -= dt;
            if (routeRefreshTimer <= 0f)
            {
                routeRefreshTimer = 2f;
                RebuildNavigationRoute();
            }
            if (navigationRoute.Count == 0)
            {
                forwardInput = lateralInput = rotationInput = 0f;
                brakeInput = true;
                return;
            }
            while (routeWaypointIndex < navigationRoute.Count - 1 &&
                Vector3.Distance(ship.position, navigationRoute[routeWaypointIndex]) < 12f)
                routeWaypointIndex++;
            Vector3 waypoint = navigationRoute.Count > 0
                ? navigationRoute[Mathf.Min(routeWaypointIndex, navigationRoute.Count - 1)]
                : NavigationGoal;
            Vector3 delta = waypoint - ship.position;
            delta.y = 0f;
            float distance = delta.magnitude;
            if ((relativisticDriveEngaged || relativisticDriveCharging) &&
                distance > 0.01f &&
                Mathf.Abs(Vector3.SignedAngle(ship.forward, delta, Vector3.up)) >
                    FtlCourseCorrectionAngle)
            {
                DisengageRelativisticDrive();
                autoSpeedDeparturePending = DestinationOutsideInnerRing();
            }
            // Celestial surfaces are not traversable: approach the near-side perimeter.
            float arrivalDistance = 0f;
            float remaining = Mathf.Max(0f, distance - arrivalDistance);
            if (Vector3.Distance(ship.position, NavigationGoal) < 4f && velocity.magnitude < 2f && !relativisticDriveEngaged)
            {
                Log(ShipLog.Category.Navigation,"Autopilot arrival: "+DestinationLabel+".");
                autopilotActive = false;
                forwardInput = lateralInput = rotationInput = 0f;
                brakeInput = true;
                return;
            }
            if (distance < 0.001f) return;
            float angle = Vector3.SignedAngle(ship.forward, delta.normalized, Vector3.up);
            float turnScale = relativisticDriveEngaged ? relativisticTurnMultiplier : 1f;
            float effectiveAngularAcceleration = Mathf.Max(0.1f, angularAcceleration * turnScale);
            float stoppingAngle = angularVelocity * angularVelocity / (2f * Mathf.Max(0.1f, angularBraking));
            float desiredTurn = Mathf.Abs(angle) > stoppingAngle + 1.5f ? Mathf.Sign(angle)
                : 0f;
            rotationInput = Mathf.Abs(angle) < 1f && Mathf.Abs(angularVelocity) < 2f ? 0f : desiredTurn;

            if((relativisticDriveEngaged||relativisticDriveCharging)&&!AutopilotDriveLegSafe()){
                DisengageRelativisticDrive();
                autoSpeedDeparturePending=DestinationOutsideInnerRing();
            }
            // In relativistic flight the drive sets translation; navigation only steers.
            if (relativisticDriveEngaged)
            {
                forwardInput = lateralInput = 0f;
                brakeInput = false;
                return;
            }

            // Predict braking distance using the existing assisted braking + reverse thrust.
            float closingSpeed = Vector3.Dot(velocity, delta.normalized);
            float deceleration = assistedBraking + reverseAcceleration;
            float stoppingDistance = Mathf.Max(0f, closingSpeed * closingSpeed / (2f * deceleration));
            bool facingTarget = Mathf.Abs(angle) < 12f;
            if (closingSpeed > 1f && remaining <= stoppingDistance + 4f)
            {
                // Counterthrust in the ship's local frame; existing flight physics
                // remains responsible for acceleration and deceleration.
                float localForwardSpeed = Vector3.Dot(velocity, ship.forward);
                forwardInput = localForwardSpeed > 1f ? -1f : 0f;
                lateralInput = Mathf.Clamp(-Vector3.Dot(velocity,ship.right)/Mathf.Max(1f,lateralAcceleration),-1f,1f);
                brakeInput = remaining < 6f;
            }
            else
            {
                forwardInput = facingTarget ? 1f : 0f;
                lateralInput = Mathf.Clamp(-Vector3.Dot(velocity,ship.right)/Mathf.Max(1f,lateralAcceleration),-1f,1f);
                brakeInput = remaining < 4f;
                if (brakeInput) forwardInput = 0f;
            }
        }

        private static Vector2 XZ(Vector3 p) => new Vector2(p.x, p.z);
        private static Vector3 World(Vector2 p) => new Vector3(p.x, 0f, p.y);

        private Vector3 ArrivalPoint(GalaxyChunkPrototype.Body body)
        {
            Vector3 outward = ship.position - body.Position;
            outward.y = 0f;
            if (outward.sqrMagnitude < 1f) outward = Vector3.right;
            // Explicit docking orders must finish inside the interaction radius,
            // including the autopilot's four-unit arrival tolerance.
            if (body.Kind == GalaxyChunkPrototype.BodyKind.Station &&
                pendingStationDock && pendingInteractionBody == body)
                return body.Position + outward.normalized * (StationDockRangeFor(body,outward)-10f);

            // Approach close to the actual object, not 200 units short of it.
            // Stars retain a larger exclusion margin for their repulsion field.
            float offset = (body.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge || body.Kind == GalaxyChunkPrototype.BodyKind.Wormhole) ? 35f :
                GalaxyChunkPrototype.ObstacleSurfaceDistance(body,outward) + (body.Kind == GalaxyChunkPrototype.BodyKind.Star ? 350f :
                body.Kind == GalaxyChunkPrototype.BodyKind.GasGiant ? 45f : 20f);
            return GalaxyChunkPrototype.IsOffsetPlanet(body.Kind)?body.Position:body.Position + outward.normalized * offset;
        }

        // Gravity wells affect drive eligibility, never sublight route clearance.
        private static float NavigationClearance(GalaxyChunkPrototype.Body body)
        {
            return GalaxyChunkPrototype.CollisionRadius(body) + 5f;
        }

        private bool RouteSegmentClear(Vector3 a, Vector3 b, GalaxyChunkPrototype.Body destination)
        {
            Vector2 p = XZ(a), q = XZ(b);
            Vector2 pq = q - p;
            float len2 = pq.sqrMagnitude;
            if (len2 < 0.001f) return true;
            foreach (var obstacle in galaxy.Bodies)
            {
                if(!GalaxyChunkPrototype.IsFlightObstacle(obstacle.Kind))continue;
                if(GalaxyChunkPrototype.TryStardockSegmentClear(obstacle,a,b,5f,out bool rectangleClear)){if(!rectangleClear)return false;continue;}
                float safe = NavigationClearance(obstacle);
                Vector2 center = XZ(obstacle.Position);
                float t = Mathf.Clamp01(Vector2.Dot(center - p, pq) / len2);
                // Permit starting inside a clearance envelope, provided the segment moves outward.
                if ((p - center).sqrMagnitude < safe * safe &&
                    Vector2.Dot(pq, p - center) >= 0f) continue;
                if ((center - (p + pq * t)).sqrMagnitude < safe * safe) return false;
            }
            return true;
        }

        private bool AutopilotDriveLegSafe(bool starting=false){
            if(!DestinationOutsideInnerRing()||navigationRoute.Count==0||galaxy.IsInGravityWell(ship.position)||systemPower[3]<2)return false;
            Vector3 goal=navigationRoute[Mathf.Min(routeWaypointIndex,navigationRoute.Count-1)];
            float speed=Mathf.Max(maxSpeed,velocity.magnitude);
            float clearance=FlightRoute.WellClearance(galaxy,ship.position,goal);
            // A well ahead needs only braking room; the margin short of the goal is separate.
            float length=Vector3.Distance(ship.position,goal);
            bool wellAhead=clearance<length-.01f;
            if(starting){
                float spool=Mathf.Max(0f,(activeShipDefinition!=null?activeShipDefinition.rdSpoolTime:3.75f)*SpoolFactor());
                float targetSpeed=(activeShipDefinition!=null?activeShipDefinition.rdInSystemSpeed:350f)*PowerFactor(3)*TowSpeedFactor;
                float needed=maxSpeed*spool+targetSpeed*targetSpeed/(2f*RelativisticExitDeceleration)+100f;
                return wellAhead?clearance>needed:length>needed+DriveSafetyMargin;
            }
            return !wellAhead||clearance>DriveBraking(speed)+5f;
        }
        private void RebuildNavigationRoute(){
            if(!autopilotActive||!HasNavigationTarget)return;
            Vector3 start=ship.position,goal=NavigationGoal;
            // Preserve the current detour until reached; avoid oscillating between sides.
            if(navigationRoute.Count>0&&routeWaypointIndex<navigationRoute.Count&&
                Vector3.Distance(navigationRoute[navigationRoute.Count-1],goal)<5f&&
                RouteSegmentClear(start,navigationRoute[routeWaypointIndex],autopilotDestination))return;
            bool drive=systemPower[3]>=2&&Vector3.Distance(start,goal)>DriveSafetyMargin;
            if(galaxy.ContainingProtostar(start)!=null&&galaxy.ContainingProtostar(goal)==null)
                autoSpeedDeparturePending=drive;
            var route=FlightRoute.Plan(galaxy,start,goal,5f,drive);
            if(route==null&&drive)route=FlightRoute.Plan(galaxy,start,goal,5f,false);
            navigationRoute.Clear();routeWaypointIndex=0;
            if(route!=null)navigationRoute.AddRange(route);
        }
    }
}
