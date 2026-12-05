using System.Collections.Generic;
using UnityEngine;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private enum PortalPhase { Enter, Transit, Exit }
        private PortalPhase portalPhase;
        private GalaxyChunkPrototype.Body portalSource;
        private Vector3 maneuverStart, maneuverEnd;
        private float maneuverElapsed, maneuverDuration;
        private bool portalIsWormhole, stationManeuverActive;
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
            ship.rotation=heading;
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
            EndShipInteractions(true);
            ClearAllSelections();
            StopForManeuver();
            Log(ShipLog.Category.Navigation,(wormhole?"Wormhole traversal initiated.":"Jump initiated: "+ChartedObjectName(source)+"."));
            portalSource=source;portalIsWormhole=wormhole;
            jumpTransitDestination=destination;
            jumpTransitHeading=FlatDirection(exit);
            jumpTransitActive=true;
            portalPhase=PortalPhase.Enter;
            SetManeuverLeg(source.Position);
        }
        // Going through a gate or wormhole leaves nothing selected, on either map.
        private void ClearAllSelections()
        {
            selectedNpc=null;selectedNavigationBody=null;selectedRecoverable=null;selectedProbe=false;
            selectionFromSensors=false;
            ClearStarmapSelection();
        }
        private void ActivatePortalArtwork(GalaxyChunkPrototype.Body body, bool arrival)
        {
            PlayPortalEffect(body, arrival);
        }
        private void UpdatePortalTransit(float dt)
        {
            if(portalPhase==PortalPhase.Enter)
            {
                if(!FlyManeuverLeg(dt))return;
                SetPlayerHullVisible(false);
                ActivatePortalArtwork(portalSource, false);
                portalPhase=PortalPhase.Transit;
                jumpTransitTimer=portalIsWormhole ? 1.44f : JumpBridgeTransitSeconds;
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
                ActivatePortalArtwork(jumpTransitDestination, true);
                SetPlayerHullVisible(true);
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
            Log(ShipLog.Category.Navigation,portalIsWormhole?"Wormhole traversal complete.":"Jump complete. Entering "+ChartedObjectName(galaxy.Stars[jumpTransitDestination.SystemIndex])+" system.");
            var completedSource=portalSource;
            ClearAllSelections();
            autopilotDestination=null;autopilotPointValid=false;autopilotBodyArrivalValid=false;
            navigationRoute.Clear();
            jumpTransitActive=false;wormholeTransitSource=null;jumpTransitDestination=null;portalSource=null;
            UpdateStellarDiscovery();
            if(!portalIsWormhole)ResumeGalacticAutopilotAfterJump(completedSource);
        }
        private float StationTouchDistance(GalaxyChunkPrototype.Body station,Vector3 direction)
        {
            float halfLength=activeShipDefinition!=null ? activeShipDefinition.visualLength*.5f : 2.5f;
            return station!=null?GalaxyChunkPrototype.ObstacleSurfaceDistance(station,direction,halfLength)+.5f:28f+halfLength+.5f;
        }
        private void SetPlayerHullVisible(bool visible)
        {
            var hull=ship.Find("Ship Sprite");
            if(hull!=null) hull.gameObject.SetActive(visible);
        }
        private void BeginStationDeparture(GalaxyChunkPrototype.Body station)
        {
            StopForManeuver();
            stationManeuverActive=true;
            Vector3 away=Quaternion.Euler(0f,UnityEngine.Random.Range(0f,360f),0f)*Vector3.forward;
            ship.position=station.Position+away*StationTouchDistance(station,away);
            ship.rotation=Quaternion.LookRotation(away,Vector3.up);
            foreach(var trail in contrails)if(trail!=null)trail.Clear();
            SetPlayerHullVisible(true);
            SetManeuverLeg(ship.position+away*40f);
        }
        private void UpdateStationManeuver(float dt)
        {
            if(FlyManeuverLeg(dt)){stationManeuverActive=false;Log(ShipLog.Category.Navigation,"Undocking complete.");}
        }
    }
}
