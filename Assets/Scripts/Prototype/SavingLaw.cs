using System.Collections.Generic;
using UnityEngine;

namespace UniCom.Prototype
{
    // Saving and restoring the player's Wanted status, Security Alerts and IFF exposure.
    // See Design/Persistence.md.
    public sealed partial class WorldTraffic
    {
        // Responders are not saved. After resuming, a pursuit sends new ones within these limits.
        private const float ResumeResponseSoonest=5f;
        private const float ResumeResponseLatest=20f;

        internal SavedLaw CaptureLaw()
        {
            var save=new SavedLaw{iffSystem=identifiedIffSystem};
            if(playerIncident!=null)
            {
                save.wanted=true;
                save.incident=CaptureIncident(playerIncident);
            }
            var alerts=new List<SavedAlert>();
            foreach(var entry in localSecurityAlerts)
            {
                LocalSecurityAlert alert=entry.Value;
                if(alert.Level<=0)continue;
                alerts.Add(new SavedAlert{system=entry.Key,level=alert.Level,decayIn=Mathf.Max(0f,alert.NextDecay-simulationTime),quiet=alert.Quiet});
            }
            save.alerts=alerts.ToArray();
            var discoveries=new List<SavedDiscovery>();
            foreach(PendingDiscovery discovery in pendingDiscoveries)
            {
                discoveries.Add(new SavedDiscovery{system=discovery.System,offence=(int)discovery.Offence,dueIn=Mathf.Max(0f,discovery.Due-simulationTime)});
            }
            save.discoveries=discoveries.ToArray();
            var reports=new List<SavedCrimeReport>();
            foreach(var pair in civilianAssaults)
            {
                CivilianAssaultReport report=pair.Value;
                if(pair.Key.Retired||report.Reported)continue;
                reports.Add(new SavedCrimeReport
                {
                    offences=(int)report.Pending,
                    age=simulationTime-report.Started,
                    x=report.CrimePosition.x,
                    y=report.CrimePosition.y,
                    z=report.CrimePosition.z,
                    attackerX=report.LastKnownAttacker.x,
                    attackerY=report.LastKnownAttacker.y,
                    attackerZ=report.LastKnownAttacker.z
                });
            }
            save.pendingReports=reports.ToArray();
            return save;
        }

        private SavedIncident CaptureIncident(SecurityIncident incident)
        {
            return new SavedIncident
            {
                points=incident.CriminalSeverityPoints,
                system=incident.System,
                sector=incident.Sector,
                quadrant=incident.Quadrant,
                authority=incident.Authority,
                startedAge=simulationTime-incident.Started,
                contactAge=simulationTime-incident.LastContact,
                sensorAge=simulationTime-incident.LastSensorContact,
                responseIn=Mathf.Max(0f,incident.NextResponse-simulationTime),
                failureToComplySeconds=incident.FailureToComplySeconds,
                responseWaves=incident.ResponseWaves,
                x=incident.LastPosition.x,
                y=incident.LastPosition.y,
                z=incident.LastPosition.z
            };
        }

        // Call once, straight after the traffic has been created.
        internal void RestoreLaw(SavedLaw save)
        {
            identifiedIffSystem=save.iffSystem;
            RestoreAlerts(save);
            if(save.wanted&&save.incident!=null)RestoreIncident(save.incident);
            RestorePendingReports(save.pendingReports);
        }

        private void RestoreAlerts(SavedLaw save)
        {
            if(save.alerts!=null)
            {
                foreach(SavedAlert alert in save.alerts)
                {
                    if(alert==null||alert.system<0||alert.system>=galaxy.Stars.Count)continue;
                    localSecurityAlerts[alert.system]=new LocalSecurityAlert
                    {
                        Level=Mathf.Clamp(alert.level,0,5),
                        NextDecay=simulationTime+alert.decayIn,
                        NextDeployment=simulationTime+10f,
                        Quiet=alert.quiet
                    };
                }
            }
            if(save.discoveries!=null)
            {
                foreach(SavedDiscovery discovery in save.discoveries)
                {
                    if(discovery==null||discovery.system<0||discovery.system>=galaxy.Stars.Count)continue;
                    pendingDiscoveries.Add(new PendingDiscovery{System=discovery.system,Offence=(CrimeOffence)discovery.offence,Due=simulationTime+discovery.dueIn});
                }
            }
        }

        private void RestoreIncident(SavedIncident save)
        {
            if(save.points<=0||save.system<0||save.system>=galaxy.Stars.Count)return;
            var incident=new SecurityIncident
            {
                CriminalSeverityPoints=save.points,
                System=save.system,
                Sector=save.sector,
                Quadrant=save.quadrant,
                Authority=save.authority,
                Started=simulationTime-save.startedAge,
                LastContact=simulationTime-save.contactAge,
                LastSensorContact=simulationTime-save.sensorAge,
                NextResponse=simulationTime+save.responseIn,
                FailureToComplySeconds=save.failureToComplySeconds,
                ResponseWaves=save.responseWaves,
                LastPosition=new Vector3(save.x,save.y,save.z)
            };
            // Quitting must not shake off an active pursuit.
            if(save.sensorAge<60f)
            {
                incident.ResponseWaves=0;
                incident.NextResponse=simulationTime+Mathf.Clamp(save.responseIn,ResumeResponseSoonest,ResumeResponseLatest);
            }
            incidents.Add(incident);
            playerIncident=incident;
        }

        // The victims are not saved, so they report at once, as they do when the attacker is no longer available.
        private void RestorePendingReports(SavedCrimeReport[] reports)
        {
            if(reports==null)return;
            foreach(SavedCrimeReport report in reports)
            {
                if(report==null||report.offences==0)continue;
                var offences=(CrimeOffence)report.offences;
                var position=new Vector3(report.x,report.y,report.z);
                int system=SystemAt(position);
                if(system<0||galaxy.Stars[system].UniComAuthority<=0)continue;
                float started=simulationTime-report.age;
                if(playerIncident!=null&&!InJurisdiction(playerIncident,position)&&playerIncident.Started>started)
                {
                    RaiseSecurityAlert(system,offences);
                    continue;
                }
                if(ReportIncident(null,null,position,offences)==null)continue;
                playerIncident.LastPosition=new Vector3(report.attackerX,report.attackerY,report.attackerZ);
                CivilianCrimeMessage?.Invoke("A civilian vessel reported "+offences+" to UniCom.");
            }
        }
    }
}
