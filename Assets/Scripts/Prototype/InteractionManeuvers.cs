using System.Collections.Generic;
using UnityEngine;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private enum PortalPhase { Align, Enter, Transit, Exit }
        private PortalPhase portalPhase;
        private GalaxyChunkPrototype.Body portalSource;
        private Vector3 portalEntryHeading, maneuverStart, maneuverEnd;
        private float maneuverElapsed, maneuverDuration;
        private bool portalIsWormhole, stationManeuverActive, stationDeparting;
        private GalaxyChunkPrototype.Body maneuverStation;
        private readonly Dictionary<GalaxyChunkPrototype.Body,float> wormholeActivationTimes =
            new Dictionary<GalaxyChunkPrototype.Body,float>();
        private Vector3 FlatDirection(Vector3 direction)
        {
            direction.y=0f;
            return direction.sqrMagnitude>.0001f ? direction.normalized : Vector3.forward;
        }
        private void StopForManeuver()
        {
            DisengageRelativisticDrive();
            relativisticDriveCharging=false;
            relativisticDecelerating=false;
            autopilotActive=false;
            autoSpeedDeparturePending=false;
            autopilotFinalApproach=false;
            velocity=Vector3.zero;
            angularVelocity=0f;
            forwardInput=lateralInput=rotationInput=0f;
            appliedConventionalThrust=false;
        }
        private void SetManeuverLeg(Vector3 end)
        {
            maneuverStart=ship.position;
            maneuverEnd=end;
            maneuverElapsed=0f;
            maneuverDuration=Mathf.Max(.35f,Vector3.Distance(maneuverStart,end)/Mathf.Max(8f,Mathf.Min(30f,maxSpeed)));
        }
        private bool FlyManeuverLeg(float dt)
        {
            Vector3 direction=FlatDirection(maneuverEnd-maneuverStart);
            Quaternion heading=Quaternion.LookRotation(direction,Vector3.up);
            ship.rotation=Quaternion.RotateTowards(ship.rotation,heading,180f*dt);
            if(Quaternion.Angle(ship.rotation,heading)>2f)
            {
                velocity=Vector3.zero; appliedConventionalThrust=false; return false;
            }
            maneuverElapsed+=dt;
            float t=Mathf.Clamp01(maneuverElapsed/maneuverDuration);
            float eased=t*t*(3f-2f*t);
            Vector3 next=Vector3.Lerp(maneuverStart,maneuverEnd,eased);
            velocity=(next-ship.position)/Mathf.Max(.0001f,dt);
            ship.position=next;
            appliedForwardThrust=t<.5f ? 1f : -1f;
            appliedLateralThrust=0f;
            appliedConventionalThrust=t<1f;
            if(t<1f)return false;
            velocity=Vector3.zero;
            return true;
        }
        private void BeginPortalTransit(GalaxyChunkPrototype.Body source,GalaxyChunkPrototype.Body destination,
            Vector3 entry,Vector3 exit,bool wormhole)
        {
            StopForManeuver();
            portalSource=source;portalIsWormhole=wormhole;
            jumpTransitDestination=destination;
            portalEntryHeading=FlatDirection(entry);
            jumpTransitHeading=FlatDirection(exit);
            jumpTransitActive=true;
            portalPhase=PortalPhase.Align;
            // Approach from the inward side of the gate, along its aperture axis.
            SetManeuverLeg(source.Position-portalEntryHeading*35f);
        }
        private void ActivatePortalArtwork(GalaxyChunkPrototype.Body body)
        {
            if(portalIsWormhole) wormholeActivationTimes[body]=Time.time;
            else TriggerGateActivation(body);
        }
        private void UpdatePortalTransit(float dt)
        {
            if(portalPhase==PortalPhase.Align)
            {
                if(!FlyManeuverLeg(dt))return;
                SetManeuverLeg(portalSource.Position);
                portalPhase=PortalPhase.Enter;
                return;
            }
            if(portalPhase==PortalPhase.Enter)
            {
                if(!FlyManeuverLeg(dt))return;
                ActivatePortalArtwork(portalSource);
                portalPhase=PortalPhase.Transit;
                jumpTransitTimer=portalIsWormhole ? wormholeActivation.Length*WormholeFrameSeconds : JumpBridgeTransitSeconds;
                return;
            }
            if(portalPhase==PortalPhase.Transit)
            {
                velocity=Vector3.zero;
                appliedConventionalThrust=false;
                jumpTransitTimer-=dt;
                if(jumpTransitTimer>0f)return;
                ship.position=jumpTransitDestination.Position;
                ship.rotation=Quaternion.LookRotation(jumpTransitHeading,Vector3.up);
                foreach(var trail in contrails)if(trail!=null)trail.Clear();
                ActivatePortalArtwork(jumpTransitDestination);
                SetManeuverLeg(ship.position+jumpTransitHeading*JumpBridgeArrivalOffset);
                portalPhase=PortalPhase.Exit;
                return;
            }
            if(!FlyManeuverLeg(dt))return;
            if(portalIsWormhole)
            {
                chartedWormholes.Add(portalSource);
                chartedWormholes.Add(jumpTransitDestination);
            }
            selectedNavigationBody=jumpTransitDestination;
            autopilotDestination=null;autopilotPointValid=false;autopilotBodyArrivalValid=false;
            navigationRoute.Clear();
            jumpTransitActive=false;wormholeTransitSource=null;jumpTransitDestination=null;portalSource=null;
            if(!portalIsWormhole)ResumeGalacticAutopilotAfterJump();
        }
        private float StationTouchDistance(GalaxyChunkPrototype.Body station)
        {
            float halfLength=activeShipDefinition!=null ? activeShipDefinition.visualLength*.5f : 2.5f;
            return (station!=null ? station.Radius : 28f)+halfLength+.5f;
        }
        private void BeginStationApproach(GalaxyChunkPrototype.Body station)
        {
            StopForManeuver();
            galacticAutopilot=false;
            maneuverStation=station;stationDeparting=false;stationManeuverActive=true;
            Vector3 away=FlatDirection(ship.position-station.Position);
            SetManeuverLeg(station.Position+away*StationTouchDistance(station));
        }
        private void BeginStationDeparture(GalaxyChunkPrototype.Body station)
        {
            StopForManeuver();
            maneuverStation=station;stationDeparting=true;stationManeuverActive=true;
            Vector3 away=FlatDirection(ship.position-station.Position);
            SetManeuverLeg(station.Position+away*(StationTouchDistance(station)+40f));
        }
        private void UpdateStationManeuver(float dt)
        {
            if(!FlyManeuverLeg(dt))return;
            stationManeuverActive=false;
            if(!stationDeparting)EnterStationDock(maneuverStation);
            maneuverStation=null;
        }
    }
}
