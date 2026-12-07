using UnityEngine;
using UnityEngine.InputSystem;

namespace UniCom.Prototype
{
    // R-Drive departure: thrust is cut and the ship slows normally while it aligns and spools.
    // Ignition waits until it has stopped. The R key starts a manual departure along the
    // current direction of travel, or the hull heading if stationary. Shields are left alone.
    public sealed partial class SpaceMovementPrototype
    {
        // True while the autopilot or Follow is turning to the departure heading.
        private bool departureAligning;
        private bool manualDeparturePending;
        private Vector3 manualDepartureHeading;
        // W was already held when a departure was requested; ignored until released.
        private bool heldThrustExempt;
        private bool departureStallReported;
        // The log line counting down the current spool.
        private ShipLog.Entry spoolEntry;

        private string SpoolCountdownText()=>
            "R-Drive spool initiated. Engagement in "+Mathf.Max(0f,relativisticCountdown).ToString("0.0")+"s.";

        private void BeginSpoolMessage()
        {
            EndSpoolMessage();
            spoolEntry=shipLog.Add(marketTime,ShipLog.Category.Systems,SpoolCountdownText());
        }

        // Rewrites the same line from the spool timer. The line is removed when the spool ends,
        // so the engaged or cancelled message takes its place.
        private void UpdateSpoolMessage()
        {
            if(spoolEntry==null)return;
            if(relativisticDriveCharging)spoolEntry.Message=SpoolCountdownText();
            else EndSpoolMessage();
        }

        private void EndSpoolMessage()
        {
            if(spoolEntry!=null)shipLog.Remove(spoolEntry);
            spoolEntry=null;
        }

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

        // Natural wells are routine on departure and arrival; only an interdictor field earns the extra warning.
        private bool InterdictorInterfering()=>galaxy!=null&&ship!=null&&galaxy.IsInterdicted(ship.position);

        private void WarnGravityWell()=>Log(ShipLog.Category.Warning,"A gravity well is interfering with R-Drive functions.");

        private void AbortDeparture(string reason)
        {
            bool well=InterdictorInterfering();
            // A spool broken by a well reports that itself: "spool cancelled", then the warning.
            if(!(well&&relativisticDriveCharging))Log(ShipLog.Category.Navigation,"R-Drive departure aborted: "+reason+".");
            departureAligning=false;
            manualDeparturePending=false;
            heldThrustExempt=false;
            EndAutomaticFlight();
            if(relativisticDriveCharging)DisengageRelativisticDrive();
            else if(well)WarnGravityWell();
        }

        private void ToggleManualDrive()
        {
            if(departureAligning||relativisticDriveCharging||manualDeparturePending)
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
                if(refusal=="inside a gravity well")WarnGravityWell();
                else Log(ShipLog.Category.Warning,"R-Drive unavailable: "+refusal+".");
                return;
            }
            EndAutomaticFlight();
            BeginManualDeparture();
        }

        private void BeginManualDeparture()
        {
            Vector3 travel=velocity;
            travel.y=0f;
            manualDepartureHeading=travel.magnitude>ReactorRules.DepartureStopSpeed?travel.normalized:ship.forward;
            manualDeparturePending=true;
            departureAligning=true;
            ExemptHeldThrust();
        }

        // Runs each physics step: turn to the captured heading, then spool and hold it.
        private void UpdateManualDeparture()
        {
            if(!manualDeparturePending)return;
            if(autopilotActive||trackingNpc!=null||jumpTransitActive||stationManeuverActive||relativisticDriveEngaged)
            {
                manualDeparturePending=false;
                return;
            }
            if(!DriveEligible())
            {
                AbortDeparture("drive unavailable here");
                return;
            }
            float turn=Vector3.SignedAngle(ship.forward,manualDepartureHeading,Vector3.up);
            rotationInput=Mathf.Clamp(turn/30f,-1f,1f);
            if(!relativisticDriveCharging&&Mathf.Abs(turn)<=FtlEngageAngle&&Mathf.Abs(angularVelocity)<2f)
                ToggleRelativisticDrive();
            departureAligning=!relativisticDriveCharging;
        }

        private void ExemptHeldThrust()
        {
            if(Keyboard.current==null||!Keyboard.current.wKey.isPressed)return;
            heldThrustExempt=true;
            forwardInput=0f;
        }

        // Releasing W ends the exemption; a fresh press is ordinary manual control again.
        private void ApplyHeldThrustExemption(Keyboard keyboard)
        {
            if(!heldThrustExempt)return;
            bool departing=autopilotActive||manualDeparturePending||departureAligning||
                relativisticDriveCharging||relativisticDriveEngaged;
            if(!departing||!keyboard.wKey.isPressed||keyboard.wKey.wasPressedThisFrame)
            {
                heldThrustExempt=false;
                return;
            }
            forwardInput=keyboard.sKey.isPressed?-1f:0f;
        }

        private bool AwaitingDepartureStop()
        {
            if(velocity.magnitude<=ReactorRules.DepartureStopSpeed)return false;
            if(systemPower[0]==0&&!departureStallReported)
            {
                departureStallReported=true;
                Log(ShipLog.Category.Warning,"R-Drive waiting: no propulsion power to stop the ship.");
            }
            return true;
        }
    }
}
