using System;
using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    // NPC movement: routes, steering, drive use, undocking, travel and bridge jumps.
    public sealed partial class WorldTraffic
    {
        private const float MinimumDriveLeg = 1000f;
        private const float FinalApproach = 300f;
        private const float DriveExitBraking = 700f;

        // Phase one uses prevalidated straight local corridors. No global path search
        // per ship or frame. A local holding leg is used if no port is reachable.
        private bool AssignRoute(Npc npc, List<GalaxyChunkPrototype.Body> ports, bool planned = true)
        {
            var home = npc.Home;
            int offset = random.Next(ports.Count);
            for (int i = 0; i < ports.Count; i++)
            {
                var dest = ports[(i + offset) % ports.Count];
                if (dest == home) continue;
                Vector3 dir = (dest.Position - home.Position).normalized;
                RouteEnds(npc, home, dest, out Vector3 a, out Vector3 b);
                if (Vector3.Dot(b-a, dir) < 100f || planned && FindNpcPath(a,b,npc)==null) continue;
                npc.A = a; npc.B = b; npc.Destination = dest; return true;
            }
            if (home.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge) return false;
            float angle = (float)random.NextDouble() * 360f;
            for (int i = 0; i < 24; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, angle + i * 15f, 0f) * Vector3.forward;
                Vector3 a = home.Position + dir * GalaxyChunkPrototype.ObstacleSurfaceDistance(home,dir,home.Kind==GalaxyChunkPrototype.BodyKind.Station?Mathf.Max(6f,Mathf.Max(5f,npc.Definition.visualLength*.5f)+2f):12f);
                Vector3 b = a + dir * (350f + (float)random.NextDouble() * 650f);
                if (!Clear(a,b,npc)) continue;
                npc.A = a; npc.B = b; npc.Destination = null; return true;
            }
            return false;
        }

        // Where a journey between two ports starts and ends: just clear of each.
        private static void RouteEnds(Npc npc, GalaxyChunkPrototype.Body home, GalaxyChunkPrototype.Body dest,
            out Vector3 a, out Vector3 b)
        {
            Vector3 dir = (dest.Position - home.Position).normalized;
            // The ship's middle ends up this far outside the station's collision edge.
            float approachPadding=Mathf.Max(6f,Mathf.Max(5f,npc.Definition.visualLength*.5f)+2f);
            a = home.Position + dir * (home.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge ? 40f : GalaxyChunkPrototype.ObstacleSurfaceDistance(home,dir,home.Kind==GalaxyChunkPrototype.BodyKind.Station?approachPadding:12f));
            b = dest.Position - dir * (dest.Kind == GalaxyChunkPrototype.BodyKind.Station ?
                GalaxyChunkPrototype.ObstacleSurfaceDistance(dest,-dir,approachPadding) : dest.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge ?
                40f : GalaxyChunkPrototype.ObstacleSurfaceDistance(dest,-dir,12f));
        }

        // Visibility graph over clearance rings around local obstacles.
        // Direct legs are cheap; graph search is only needed for blocked routes.
        private List<Vector3> FindNpcPath(Vector3 start, Vector3 goal, Npc npc)
        {
            float padding=Mathf.Max(5f,npc.Definition.visualLength*.5f);
            bool drive=npc.DrivePower>=2&&Vector3.Distance(start,goal)>MinimumDriveLeg;
            return FlightRoute.Plan(galaxy,start,goal,padding,drive)??(drive?FlightRoute.Plan(galaxy,start,goal,padding,false):null);
        }
        private void SetNpcPath(Npc npc,List<Vector3> path,Vector3 start,Vector3 goal)
        {
            npc.Path=path;npc.PathIndex=0;npc.PathGoal=goal;
            npc.PathReturning=npc.Returning;npc.SegmentStart=start;
        }
        private float SegmentDriveClearance(Npc npc,Vector3 goal)
        {
            Vector3 delta=goal-npc.Position;
            float length=delta.magnitude;
            if(length<.01f)return 0f;
            Vector3 dir=delta/length;
            float clear=length;
            foreach(var body in galaxy.Bodies)
            {
                if(body.Kind==GalaxyChunkPrototype.BodyKind.Station || body.Kind==GalaxyChunkPrototype.BodyKind.Wormhole)continue;
                Vector3 relative=body.Position-npc.Position;
                float projection=Vector3.Dot(relative,dir), radius=galaxy.DrivePlanningWellRadius(body);
                float perpendicular=(relative-dir*projection).sqrMagnitude;
                if(perpendicular>=radius*radius)continue;
                float half=Mathf.Sqrt(radius*radius-perpendicular);
                if(projection+half<0f)continue;
                clear=Mathf.Min(clear,Mathf.Max(0f,projection-half));
            }
            return clear;
        }

        private bool Clear(Vector3 a, Vector3 b, Npc npc)
        {
            Vector3 ab = b-a;
            foreach (var body in galaxy.Bodies)
            {
                if(!GalaxyChunkPrototype.IsFlightObstacle(body.Kind))continue;
                float t = Mathf.Clamp01(Vector3.Dot(body.Position-a, ab) / Mathf.Max(.001f, ab.sqrMagnitude));
                float padding=Mathf.Max(5f,npc.Definition.visualLength*.5f);
                if(GalaxyChunkPrototype.TryStardockSegmentClear(body,a,b,padding,out bool rectangleClear)){if(!rectangleClear)return false;continue;}
                float radius = GalaxyChunkPrototype.CollisionRadius(body) + padding;
                if((a-body.Position).sqrMagnitude<radius*radius&&Vector3.Dot(ab,a-body.Position)>=0&&ab.sqrMagnitude>.001f)continue;
                if ((body.Position - (a + ab*t)).sqrMagnitude < radius*radius) return false;
            }
            return true;
        }

        // Cache intersections with gravity wells along the fixed route, measured
        // in world units from A. The same intervals work in either direction.
        private void BuildGravityIntervals(Npc npc)
        {
            Vector3 ab = npc.B - npc.A;
            float length = ab.magnitude;
            if (length < 0.01f) return;
            Vector3 dir = ab / length;
            foreach (var body in galaxy.Bodies)
            {
                if (body.Kind == GalaxyChunkPrototype.BodyKind.Station || body.Kind == GalaxyChunkPrototype.BodyKind.Wormhole) continue;
                Vector3 relative = body.Position - npc.A;
                float projection = Vector3.Dot(relative, dir);
                float radius = galaxy.DrivePlanningWellRadius(body);
                float perpendicular2 = (relative - dir * projection).sqrMagnitude;
                if (perpendicular2 > radius * radius) continue;
                float half = Mathf.Sqrt(Mathf.Max(0f, radius * radius - perpendicular2));
                float entry = projection - half, exit = projection + half;
                if (exit < 0f || entry > length) continue;
                npc.GravityIntervals.Add(new Vector2(Mathf.Max(0f, entry), Mathf.Min(length, exit)));
            }
        }

        private ShipDefinition flightReference;

        private Vector3 AvoidTraffic(Npc n,Vector3 desired)
        {
            float speed=desired.magnitude;if(speed<.1f)return desired;
            Vector3 direction=desired/speed,side=Vector3.Cross(Vector3.up,direction);
            Vector3 correction=Vector3.zero;float slow=1f;
            void Consider(Vector3 position,Vector3 velocity,float safe){
                Vector3 separation=position-n.Position;
                Vector3 relative=desired-velocity;
                if(separation.sqrMagnitude>Mathf.Pow(safe+relative.magnitude*3f,2f))return;
                float t=Mathf.Clamp(Vector3.Dot(separation,relative)/Mathf.Max(.01f,relative.sqrMagnitude),0f,3f);
                Vector3 closest=separation-relative*t;
                if(closest.sqrMagnitude>=safe*safe)return;
                float urgency=(1f-closest.magnitude/safe)*(1f-t/4f);
                // Keep right on head-on encounters; otherwise move away from predicted crossing.
                float sign=Vector3.Dot(closest,side)>.2f?-1f:1f;
                if(Vector3.Dot(direction,velocity.normalized)<-.7f)sign=1f;
                correction+=side*sign*speed*urgency;
                slow=Mathf.Min(slow,Mathf.Clamp(1f-urgency*.8f,.15f,1f));
            }
            foreach(var other in ships){
                if(other==n||other.Retired||other.Relativistic||other.State==State.Docked||other.State==State.Jumping)continue;
                Consider(other.Position,other.Velocity,Mathf.Max(12f,(n.Definition.visualLength+other.Definition.visualLength)*.65f));
            }
            Consider(trafficObserver,Vector3.zero,Mathf.Max(12f,n.Definition.visualLength*.65f+5f));
            Vector3 result=Vector3.ClampMagnitude(desired*slow+correction,speed);
            if(!Clear(n.Position,n.Position+result*1.5f,n)){
                Vector3 alternate=Vector3.ClampMagnitude(desired*slow-correction,speed);
                result=Clear(n.Position,n.Position+alternate*1.5f,n)?alternate:Vector3.zero;
            }
            return result;
        }
        private Vector3 SteerVelocity(Npc n,Vector3 desired,float dt,Vector3 face=default)
        {
            if(flightReference==null)flightReference=ShipDefinition.Resolve("shuttle_cherub");
            var d=n.Definition;
            float mass=Mathf.Max(.1f,d.CurrentMass),length=Mathf.Max(.1f,d.visualLength);
            if(n.FlightHeading.sqrMagnitude<.01f)n.FlightHeading=n.Velocity.sqrMagnitude>.01f?n.Velocity.normalized:desired.sqrMagnitude>.01f?desired.normalized:Vector3.forward;
            float turnFactor=Mathf.Sqrt(50f/mass)*5f/length;
            float turnAccel=Mathf.Max(.1f,d.angularAcceleration*turnFactor);
            float turnBrake=Mathf.Max(.1f,d.angularBraking*Mathf.Max(.85f,turnFactor)*1.8f);
            float maxTurn=d.maxTurnRate*Mathf.Sqrt(5f/length);
            Vector3 facing=face.sqrMagnitude>.01f?face:n.Intent!=CombatIntent.Routine&&n.Intent!=CombatIntent.Escape&&n.CombatHeading.sqrMagnitude>.01f?n.CombatHeading:desired;
            float angle=facing.sqrMagnitude>.01f?Vector3.SignedAngle(n.FlightHeading,facing,Vector3.up):0f;
            float targetTurn=Mathf.Sign(angle)*Mathf.Min(maxTurn,Mathf.Sqrt(2f*turnBrake*Mathf.Abs(angle)));
            n.AngularVelocity=Mathf.MoveTowards(n.AngularVelocity,targetTurn,(Mathf.Abs(targetTurn)<Mathf.Abs(n.AngularVelocity)?turnBrake:turnAccel)*dt);
            float turn=n.AngularVelocity*dt;
            if(Mathf.Abs(angle)<Mathf.Abs(turn)&&Mathf.Sign(angle)==Mathf.Sign(turn)){turn=angle;n.AngularVelocity=0;}
            n.FlightHeading=Quaternion.AngleAxis(turn,Vector3.up)*n.FlightHeading;
            Vector3 right=Vector3.Cross(Vector3.up,n.FlightHeading);
            desired=AvoidTraffic(n,desired);
            Vector3 error=desired-n.Velocity;
            float power=n.PropulsionFactor*d.sublightUpgradeFactor;
            float referenceMass=Mathf.Max(.1f,flightReference.CurrentMass);
            float forward=flightReference.forwardThrust/referenceMass*power;
            float reverse=flightReference.reverseThrust/referenceMass*power;
            float lateral=flightReference.lateralThrust/referenceMass*power;
            float z=Vector3.Dot(error,n.FlightHeading),x=Vector3.Dot(error,right);
            Vector3 v=n.Velocity+n.FlightHeading*Mathf.Clamp(z,-reverse*dt,forward*dt)+right*Mathf.Clamp(x,-lateral*dt,lateral*dt);
            v.y=0;
            return v;
        }

        private static bool StoppedForDeparture(Npc npc)=>npc.Velocity.magnitude<=ReactorRules.DepartureStopSpeed;

        private bool BeginNpcUndock(Npc npc, GalaxyChunkPrototype.Body station)
        {
            float angle=(float)random.NextDouble()*360f;
            float padding=Mathf.Max(5f,npc.Definition.visualLength*.5f);
            Vector3 goal=npc.Returning ? npc.A : npc.B;
            Vector3 start=npc.Position,end=npc.Position;
            bool found=false;
            List<Vector3> path=null;
            for(int i=0;i<36;i++)
            {
                Vector3 dir=Quaternion.Euler(0f,angle+i*10f,0f)*Vector3.forward;
                start=station.Position+dir*(GalaxyChunkPrototype.ObstacleSurfaceDistance(station,dir,padding)+.5f);
                end=start+dir*40f;
                if(!Clear(start,end,npc) || (path=FindNpcPath(end,goal,npc))==null)continue;
                found=true;break;
            }
            if(!found)
            {
                Vector3 dir=(npc.Position-station.Position).normalized;
                if(dir.sqrMagnitude<.01f)dir=Vector3.forward;
                start=station.Position+dir*(GalaxyChunkPrototype.ObstacleSurfaceDistance(station,dir,padding)+.5f);end=start+dir*40f;
                if(!Clear(start,end,npc) || (path=FindNpcPath(end,goal,npc))==null)
                {
                    return false;
                }
            }
            npc.Position=npc.PreviousPosition=start;
            npc.UndockEnd=end;npc.Undocking=true;
            SetNpcPath(npc,path,end,goal);
            npc.Velocity=Vector3.zero;npc.Relativistic=false;npc.Spool=0f;
            if(npc.Returning)npc.B=end;else npc.A=end;
            npc.GravityIntervals.Clear();BuildGravityIntervals(npc);
            return true;
        }
        private void AdvanceNpcUndock(Npc npc,float dt)
        {
            Vector3 delta=npc.UndockEnd-npc.Position;
            float speed=Mathf.Max(8f,Mathf.Min(30f,npc.Definition.maxSpeed*npc.PropulsionFactor));
            if(delta.magnitude<=speed*dt)
            {
                npc.Position=npc.UndockEnd;npc.Velocity=Vector3.zero;npc.Undocking=false;
                return;
            }
            npc.Velocity=SteerVelocity(npc,delta.normalized*Mathf.Min(speed,Mathf.Sqrt(10f*delta.magnitude)),dt);
            Vector3 next=npc.Position+npc.Velocity*dt;
            if(Clear(npc.Position,next,npc))npc.Position=next;else npc.Velocity=Vector3.zero;
        }
        private void Advance(Npc npc, float dt)
        {
            if (npc.Duty == Assignment.Guard) return;
            if (npc.Duty == Assignment.Orbit)
            {
                float orbitalSpeed = npc.Definition.maxSpeed * npc.PropulsionFactor;
                npc.OrbitAngle += orbitalSpeed * dt / Mathf.Max(1f, npc.OrbitRadius);
                npc.Position = npc.Home.Position + new Vector3(Mathf.Cos(npc.OrbitAngle), 0f, Mathf.Sin(npc.OrbitAngle)) * npc.OrbitRadius;
                npc.Velocity = (npc.Position - npc.PreviousPosition) / dt;
                return;
            }
            if (npc.Undocking) { AdvanceNpcUndock(npc,dt); return; }
            // Cooldown advances once per simulation tick, including combat and fleets.
            if (npc.State == State.Jumping)
            {
                npc.Wait -= dt;
                if (npc.Wait > 0f) return;
                CompleteNpcJump(npc);
                return;
            }
            if (npc.State != State.Transit)
            {
                npc.Wait -= dt;
                if (npc.Wait > 0f) return;
                if (FinishedSailing(npc)) return;
                // Station turnaround represents unloading/loading contracted goods.
                // A holding point or gate is not a station and cannot refill cargo.
                if (npc.State == State.Docked)
                {
                    var station = npc.Returning ? npc.Home : npc.Destination;
                    if(npc.Returning && !IsPersistent(npc))
                    {
                        npc.Retired=true;
                        return;
                    }
                    npc.Returning = !npc.Returning;
                    if(!BeginNpcUndock(npc,station))
                    {
                        npc.Returning = !npc.Returning;
                        npc.Wait = 5f + (float)random.NextDouble()*10f;
                        return;
                    }
                    LoadContractCargo(npc,station,npc.Returning ? npc.Home : npc.Destination);
                    npc.State = State.Transit;
                    return;
                }
                if (npc.Returning && !IsPersistent(npc)) { npc.Retired = true; return; }
                npc.Returning = !npc.Returning;
                npc.State = State.Transit;
            }
            Vector3 destination = npc.Returning ? npc.A : npc.B;
            if(npc.Path==null || npc.PathReturning!=npc.Returning || npc.PathGoal!=destination || npc.PathIndex>=npc.Path.Count)
                SetNpcPath(npc,FindNpcPath(npc.Position,destination,npc),npc.Position,destination);
            if(npc.Path==null){npc.Velocity=Vector3.zero;npc.Relativistic=false;npc.Spool=0f;return;}
            Vector3 goal=npc.Path[npc.PathIndex];
            Vector3 delta = goal - npc.Position;
            float distance = delta.magnitude;
            float brake = Mathf.Max(1f, npc.Definition.brakingThrust / npc.Definition.CurrentMass*npc.PropulsionFactor);
            float accel = Mathf.Max(1f, npc.Definition.forwardThrust / npc.Definition.CurrentMass*npc.PropulsionFactor);
            float cruise = Mathf.Max(1f, npc.Definition.maxSpeed * npc.PropulsionFactor);
            float driveSpeed = Mathf.Max(cruise, npc.Definition.rdInSystemSpeed*npc.DriveFactor);
            float exitDistance = ApproachRange(npc) + Mathf.Max(0f,
                (driveSpeed * driveSpeed - cruise * cruise) / (2f * DriveExitBraking)) + driveSpeed * dt;
            float clearDistance = SegmentDriveClearance(npc,goal);
            float wellExitDistance = Mathf.Max(0f,
                (driveSpeed * driveSpeed - cruise * cruise) / (2f * DriveExitBraking)) +
                driveSpeed * dt + 20f;
            float spoolDistance = cruise * Mathf.Max(0f, (npc.Definition.rdSpoolTime*ReactorRules.Spool(npc.DrivePower)) - npc.Spool);
            bool eligible = npc.DrivePower>=2 && npc.Destination != null && !galaxy.IsInGravityWell(npc.Position) &&
                Vector3.Distance(npc.SegmentStart,goal) >= MinimumDriveLeg &&
                distance > exitDistance + spoolDistance &&
                clearDistance > wellExitDistance + spoolDistance + driveSpeed * 2f &&
                driveSpeed > cruise && npc.Cooldown <= 0f;
            if (npc.Relativistic && (galaxy.IsInGravityWell(npc.Position)||distance <= exitDistance || clearDistance <= wellExitDistance))
            {
                npc.Relativistic = false;
                npc.Cooldown = Mathf.Max(0f,npc.Definition.rdCooldown);
            }
            // A ship due to depart brakes while it aligns and spools, and ignites only once stopped.
            bool departing=false;
            if (!npc.Relativistic)
            {
                departing=eligible;
                float duration=Mathf.Max(.2f,npc.Definition.rdSpoolTime*ReactorRules.Spool(npc.DrivePower));
                bool aligned=Vector3.Angle(npc.FlightHeading,delta)<3f;
                if(eligible&&aligned)npc.Spool+=dt;else npc.Spool=0;
                npc.ChargeProgress=npc.Spool>0?Mathf.Clamp01(npc.Spool/duration):0f;
                if (eligible && npc.Spool >= duration && StoppedForDeparture(npc))
                {
                    npc.Relativistic = true;
                    departing=false;
                    npc.Spool = 0f;npc.ChargeProgress=0;
                    DriveEngagements++;
                }
            }
            float desired = Mathf.Min(cruise, Mathf.Sqrt(2f * brake * distance));
            if(!npc.Relativistic&&npc.PathIndex+1<npc.Path.Count){
                Vector3 onward=npc.Path[npc.PathIndex+1]-goal;
                float corner=Vector3.Angle(delta,onward);
                float cornerSpeed=cruise*Mathf.Clamp01(1f-corner/120f);
                desired=Mathf.Min(cruise,Mathf.Sqrt(cornerSpeed*cornerSpeed+2f*brake*distance));
                if(corner<60f&&Clear(npc.Position,npc.Path[npc.PathIndex+1],npc)&&distance<Mathf.Max(12f,npc.Velocity.magnitude*.5f)){
                    npc.PathIndex++;npc.SegmentStart=npc.Position;return;
                }
            }
            float current = npc.Velocity.magnitude;
            float speed = npc.Relativistic ? Mathf.MoveTowards(current,driveSpeed,220f*dt) : Mathf.MoveTowards(current, desired,
                (current > cruise ? DriveExitBraking : desired < current ? brake : accel) * dt);
            if (distance <= Mathf.Max(2f, speed * dt) && (npc.Relativistic || npc.Velocity.magnitude<Mathf.Max(5f,brake*dt*2f)))
            {
                npc.Position = goal;
                npc.Velocity = Vector3.zero;
                npc.Relativistic = false;
                npc.Spool = 0f;
                npc.PathIndex++;
                if(npc.PathIndex<npc.Path.Count){npc.SegmentStart=goal;return;}
                FinishPath(npc);
                return;
            }
            if(npc.Relativistic){
                npc.FlightHeading=delta.normalized;
                npc.Velocity=delta.normalized*speed;
            }else if(current>cruise){
                npc.Velocity=Vector3.MoveTowards(npc.Velocity,delta.normalized*desired,DriveExitBraking*dt);
            }else if(departing){
                npc.Velocity=SteerVelocity(npc,Vector3.zero,dt,delta);
            }else{
                npc.Velocity=SteerVelocity(npc,delta.normalized*desired,dt);
            }
            Vector3 next=npc.Position+npc.Velocity*dt;
            if(Clear(npc.Position,next,npc))npc.Position=next;
            else{npc.Velocity=Vector3.zero;npc.Relativistic=false;npc.Spool=0;npc.Path=null;}
        }

        // A cargo ship that has docked at its sailing's end leaves the world: the trip home is a
        // sailing of its own.
        private bool FinishedSailing(Npc npc)
        {
            if (npc.Run == null) return false;
            npc.Run.Arrived = true;
            if (IsPersistent(npc)) npc.Wait = 5f;
            else npc.Retired = true;
            return true;
        }

        // How far short of its goal a ship leaves the drive for the approach. Gravity wells are not
        // counted in it: bound for a Jump Bridge, a ship stays in drive up to the edge of the
        // bridge's well. Journeys end 40 SU out.
        private static float ApproachRange(Npc npc)
        {
            var arrival = npc.Returning ? npc.Home : npc.Destination;
            return arrival != null && arrival.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge ?
                GalaxyChunkPrototype.JumpBridgeWellRadius - 40f : FinalApproach;
        }

        // A ship has reached the end of its path: it docks, holds, jumps or leaves. Used by ships
        // flown physically and by ships kept as data (NpcDataForm.cs).
        private void FinishPath(Npc npc)
        {
            npc.Path=null;
            if (npc.Duty == Assignment.Patrol)
            {
                npc.Returning = !npc.Returning;
                return;
            }
            var arrival = npc.Returning ? npc.Home : npc.Destination;
            if (arrival != null && arrival.Kind == GalaxyChunkPrototype.BodyKind.JumpBridge)
            {
                // A ship held as data is out of sensor range: no gate effect is played for it.
                if(!npc.Data)gateActivated?.Invoke(arrival,false);
                Departures++;
                if(npc.EventExitBridge!=null&&npc.Visual!=null)npc.Visual.gameObject.SetActive(false);
                // Cargo ships follow their route through. Other civilians go on through to a
                // tracked system.
                if (npc.EventExitBridge==null && bridgePairs.TryGetValue(arrival, out var receiving) &&
                    (IsPersistent(npc) || npc.Run != null || IsOrdinary(npc) && npc.Role!=Role.Hauler && IsSystemTracked(receiving.SystemIndex)))
                    EnterBridge(npc, receiving);
                else npc.Retired = true;
                return;
            }
            npc.State = arrival != null && arrival.Kind == GalaxyChunkPrototype.BodyKind.Station ?
                State.Docked : State.Holding;
            npc.Wait = 5f + (float)random.NextDouble() * 15f;
        }

        private void EnterBridge(Npc npc, GalaxyChunkPrototype.Body receiving)
        {
            npc.ReceivingBridge = receiving;
            npc.State = State.Jumping;
            npc.Wait = (float)TrafficDirector.BridgeCrossing;
            if (npc.Visual != null) UnityEngine.Object.Destroy(npc.Visual.gameObject);
            npc.Visual = null;
        }

        private void CompleteNpcJump(Npc npc)
        {
            var receiving = npc.ReceivingBridge;
            if(!npc.Data)gateActivated?.Invoke(receiving,true);
            int previousSystem = npc.Home.SystemIndex;
            npc.Home = receiving;
            if (npc.Run != null && npc.Run.Hop + 1 < npc.Run.Hops.Count)
            {
                SetCargoHop(npc, npc.Run.Hop + 1);
                npc.Position = npc.PreviousPosition = npc.A;
                npc.Velocity = Vector3.zero;
                npc.ReceivingBridge = null;
                npc.Path = null;
                npc.State = State.Transit;
                Arrivals++;
                return;
            }
            if (!AssignRoute(npc, ports[receiving.SystemIndex], !npc.Data))
            {
                // Preserve identity even if the receiving system has no clear onward route.
                Vector3 inward = (galaxy.Stars[receiving.SystemIndex].Position - receiving.Position).normalized;
                npc.A = receiving.Position + inward * 40f;
                npc.B = npc.A + inward * 350f;
                npc.Destination = null;
                if (!Clear(npc.A, npc.B, npc)) npc.B = npc.A;
            }
            if (npc.Run == null) director.Moved(previousSystem, receiving.SystemIndex);
            npc.GravityIntervals.Clear();
            BuildGravityIntervals(npc);
            npc.Position = npc.PreviousPosition = npc.A;
            npc.Velocity = Vector3.zero;
            npc.Returning = false;
            npc.ReceivingBridge = null;
            npc.Path=null;
            npc.State = State.Transit;
            Arrivals++;
        }
    }
}
