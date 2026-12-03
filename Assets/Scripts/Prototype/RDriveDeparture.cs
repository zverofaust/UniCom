using UnityEngine;

namespace UniCom.Prototype
{
    // R-Drive departure: thrust is cut and the ship slows normally while it aligns and spools.
    // The J key starts a manual R-Drive on the current heading. Shields are left alone.
    public sealed partial class SpaceMovementPrototype
    {
        // True while the autopilot or Follow is turning to the departure heading.
        private bool departureAligning;

        private bool DriveEligible() => systemPower[3]>=2 && !relativisticDecelerating &&
            !galaxy.IsInGravityWell(ship.position) && galaxy.ContainingProtostar(ship.position)==null;

        private void EndAutomaticFlight()
        {
            if(trackingNpc!=null)StopShipTracking();
            if(!autopilotActive)return;
            autopilotActive=false;
            galacticAutopilot=false;
            autoSpeedDeparturePending=false;
            Log(ShipLog.Category.Navigation,"Autopilot disengaged: manual control.");
        }

        private void AbortDeparture(string reason)
        {
            Log(ShipLog.Category.Navigation,"R-Drive departure aborted: "+reason+".");
            departureAligning=false;
            EndAutomaticFlight();
            if(relativisticDriveCharging)DisengageRelativisticDrive();
        }

        private void ToggleManualDrive()
        {
            if(departureAligning||relativisticDriveCharging)
            {
                AbortDeparture("manual control");
                return;
            }
            if(relativisticDriveEngaged)
            {
                EndAutomaticFlight();
                if(relativisticDriveEngaged)DisengageRelativisticDrive();
                return;
            }
            string refusal=systemPower[3]<2?"requires at least 2 R-Drive power":
                galaxy.ContainingProtostar(ship.position)!=null?"protoplanetary dust interference":
                galaxy.IsInGravityWell(ship.position)?"inside a gravity well":
                relativisticDecelerating?"still decelerating":null;
            if(refusal!=null)
            {
                Log(ShipLog.Category.Warning,"R-Drive unavailable: "+refusal+".");
                return;
            }
            EndAutomaticFlight();
            ToggleRelativisticDrive();
        }
    }
}
