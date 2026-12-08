using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    // Ship behaviour any encounter can use: placing, arriving by drive, fleeing, warping out,
    // vanishing when left behind and speaking.
    public sealed partial class WorldTraffic
    {
        private abstract partial class Encounter
        {
            private const float WarpOutSpoolSeconds=3f;
            private const float WarpOutSpeed=4000f;
            private const float WarpOutMaxSeconds=15f;

            private sealed class ScriptedExit
            {
                internal Vector3 Heading;
                internal float Elapsed;
            }
            private sealed class Arrival
            {
                internal Vector3 Target;
                internal float Speed;
            }

            private readonly Dictionary<Npc,ScriptedExit> warpingOut=new Dictionary<Npc,ScriptedExit>();
            private readonly Dictionary<Npc,Arrival> arrivals=new Dictionary<Npc,Arrival>();

            // A ship ready to be dressed for its part; Add puts it into the world.
            protected Npc NewShip(Sprite sprite,Vector3 position)
            {
                var n=new Npc{Id=++World.nextId,Home=NearestStar(position),Sprite=sprite,
                    Definition=ShipDefinition.Resolve(ShipCatalogue.IdOf(sprite)),
                    EventParticipant=true,EventScriptedCombat=true,EventSystem=-1,EventAnchor=position};
                n.Position=n.PreviousPosition=n.A=n.B=position;
                return n;
            }

            protected void Add(Npc n)
            {
                World.ships.Add(n);
                Members.Add(n);
            }

            private GalaxyChunkPrototype.Body NearestStar(Vector3 position)
            {
                var nearest=World.galaxy.Stars[0];
                foreach(var star in World.galaxy.Stars)
                    if((star.Position-position).sqrMagnitude<(nearest.Position-position).sqrMagnitude)nearest=star;
                return nearest;
            }

            // A point in clear interstellar space, this far inside the player's sensor range.
            protected bool TryFindInterstellarAnchor(Vector3 observer,float inset,out Vector3 anchor)
            {
                float range=Mathf.Max(600f,World.PlayerSensorRange-inset);
                for(int i=0;i<72;i++)
                {
                    var direction=Quaternion.AngleAxis((float)World.eventRandom.NextDouble()*360f,Vector3.up)*Vector3.forward;
                    anchor=observer+direction*range;
                    if(World.SystemAt(anchor)<0&&!World.galaxy.IsInGravityWell(anchor))return true;
                }
                anchor=default;
                return false;
            }

            protected bool BeyondSensorRange(Npc n,Vector3 observer)=>
                (n.Position-observer).sqrMagnitude>World.PlayerSensorRange*World.PlayerSensorRange;

            protected void VanishIfOutOfRange(Npc n,Vector3 observer)
            {
                if(BeyondSensorRange(n,observer))n.Retired=true;
            }

            // Brings an added ship in on its drive, to stop at the target.
            protected void SendIn(Npc n,Vector3 target,float speed)
            {
                Vector3 heading=(target-n.Position).normalized;
                n.State=State.Transit;
                n.Relativistic=true;
                n.FlightHeading=heading;
                n.Velocity=heading*speed;
                arrivals[n]=new Arrival{Target=target,Speed=speed};
            }

            protected bool IsArriving(Npc n)=>arrivals.ContainsKey(n);

            // Scripted movement. Returns true while the encounter is flying this ship.
            internal bool AdvanceShip(Npc n,float dt,Vector3 observer)
            {
                if(warpingOut.TryGetValue(n,out var exit))
                {
                    AdvanceWarpOut(n,exit,dt,observer);
                    return true;
                }
                if(Steer(n,dt,observer))return true;
                return AdvanceArrival(n,dt);
            }

            private bool AdvanceArrival(Npc n,float dt)
            {
                if(!arrivals.TryGetValue(n,out var arrival))return false;
                Vector3 offset=arrival.Target-n.Position;
                if(offset.magnitude>arrival.Speed*dt)
                {
                    n.Relativistic=true;
                    n.State=State.Transit;
                    n.FlightHeading=offset.normalized;
                    n.Velocity=n.FlightHeading*arrival.Speed;
                    n.Position+=n.Velocity*dt;
                    return true;
                }
                n.Position=arrival.Target;
                n.Velocity=Vector3.zero;
                n.Relativistic=false;
                n.State=State.Holding;
                arrivals.Remove(n);
                OnArrived(n);
                return true;
            }

            // Sublight flight directly away from the player.
            protected void FleeFrom(Npc n,float dt,Vector3 observer)
            {
                Vector3 away=n.Position-observer;
                away.y=0f;
                Vector3 course=away.sqrMagnitude>.01f?away.normalized:n.FlightHeading;
                World.CombatMove(n,course*n.Definition.maxSpeed*n.PropulsionFactor,dt,course);
            }

            // Skips the usual recognition and reactor delays.
            protected void AttackPlayerNow(Npc n)
            {
                n.RaidRetaliates=n.CombatAlert=true;
                n.CombatRecognized=true;
                n.ForceEscapeAfterReaction=false;
                n.ReactionReadyAt=-1f;
                n.DecisionAt=0;
                n.InitializeProfile(ReactorProfile.StandardCombat);
            }

            // Attacks after the usual recognition and reactor delays.
            protected void Retaliate(Npc n)
            {
                n.RaidRetaliates=n.CombatAlert=true;
                World.RequestCombatReaction(n);
            }

            // Ends the ship's part in the fight and sends it out of sensor range, where it vanishes.
            protected void WarpOut(Npc n,Vector3 observer)
            {
                if(n.Retired||warpingOut.ContainsKey(n))return;
                arrivals.Remove(n);
                World.StopNpcDrive(n);
                World.ClearCombatReaction(n);
                n.EventDeparting=true;
                n.CombatOpponent=null;
                n.RaidRetaliates=n.CombatAlert=n.ModuleHostile=n.NeverRetreat=false;
                n.CombatRecognized=true;
                // Escape intent keeps its weapons silent.
                n.Intent=CombatIntent.Escape;
                n.EscapeCompleted=false;
                Vector3 away=n.Position-observer;
                away.y=0f;
                warpingOut[n]=new ScriptedExit{Heading=away.sqrMagnitude>.01f?away.normalized:Vector3.forward};
            }

            private void AdvanceWarpOut(Npc n,ScriptedExit exit,float dt,Vector3 observer)
            {
                exit.Elapsed+=dt;
                if(exit.Elapsed<WarpOutSpoolSeconds)
                {
                    n.ChargeProgress=exit.Elapsed/WarpOutSpoolSeconds;
                    World.CombatMove(n,Vector3.zero,dt,exit.Heading);
                    return;
                }
                n.Relativistic=true;
                n.State=State.Transit;
                n.FlightHeading=exit.Heading;
                n.Velocity=exit.Heading*WarpOutSpeed;
                n.Position+=n.Velocity*dt;
                VanishIfOutOfRange(n,observer);
                // A pursuer keeping pace does not hold it in the world for ever.
                if(exit.Elapsed>=WarpOutSpoolSeconds+WarpOutMaxSeconds)n.Retired=true;
            }

            protected void Announce(string text)=>World.CivilianCrimeMessage?.Invoke(text);
            protected void Say(Npc n,string text)=>Announce(n.Definition.displayName+": "+text);
        }
    }
}
