using System;
using System.Collections.Generic;
using UnityEngine;
using Body=UniCom.Prototype.GalaxyChunkPrototype.Body;

namespace UniCom.Prototype
{
    // Saving and restoring accepted missions and job board offers. See Design/Persistence.md.
    public sealed partial class SpaceMovementPrototype
    {
        private SavedMissions CaptureMissions()
        {
            var accepted=new List<SavedMission>();
            foreach(Mission mission in missionLog.Missions)
                if(mission is FreightMission freight)accepted.Add(FreightSave.Capture(freight));
            var boards=new List<SavedJobBoard>();
            foreach(var pair in jobBoards)
            {
                // Boards from an earlier period are replaced on the next visit, so they are not kept.
                if(pair.Value.Period!=JobBoardPeriod)continue;
                var offers=new List<SavedMission>();
                foreach(FreightMission offer in pair.Value.Offers)offers.Add(FreightSave.Capture(offer));
                boards.Add(new SavedJobBoard{body=galaxy.Bodies.IndexOf(pair.Key),name=pair.Key.Name,period=pair.Value.Period,offers=offers.ToArray()});
            }
            var shipments=new List<SavedShipment>();
            foreach(Shipment s in playerShipments.Shipments)
                shipments.Add(new SavedShipment{id=s.Id,volume=s.Volume,destination=s.Destination});
            return new SavedMissions{accepted=accepted.ToArray(),boards=boards.ToArray(),shipments=shipments.ToArray()};
        }

        // Call after the simulation clock and the ship are restored, so that resuming docked
        // does not count as arriving.
        private void RestoreMissions(SavedMissions save)
        {
            ResetMissions();
            if(save.shipments!=null)
                foreach(SavedShipment s in save.shipments)
                    if(s!=null)playerShipments.Load(new Shipment(s.id,s.volume,s.destination));
            if(save.accepted!=null)
                foreach(SavedMission entry in save.accepted)
                    missionLog.Restore(RestoreFreight(entry));
            if(save.boards==null)return;
            foreach(SavedJobBoard entry in save.boards)
            {
                if(entry==null||entry.offers==null)continue;
                Body station=SavedStation(entry.body,entry.name);
                // Offers priced by an earlier formula are discarded and the board is made afresh.
                if(station==null||Array.Exists(entry.offers,o=>o==null||o.rateTenths<=0||
                    o.payout!=FreightRules.Pay(o.volume,o.rateTenths,o.distance,o.destinationAuthority,o.express).Total))continue;
                var board=new JobBoard{Period=entry.period};
                foreach(SavedMission offer in entry.offers)
                {
                    FreightMission restored=RestoreFreight(offer);
                    if(restored!=null)board.Offers.Add(restored);
                }
                jobBoards[station]=board;
            }
        }

        private FreightMission RestoreFreight(SavedMission save)
        {
            FreightMission mission=FreightSave.Restore(save);
            if(mission!=null&&SiteBody(mission.Destination)!=null)return mission;
            if(save!=null)Debug.LogWarning("UniCom: a saved job to '"+save.destinationName+"' could not be restored.");
            return null;
        }
    }

    // Between a freight mission and its saved record. No game objects here.
    internal static class FreightSave
    {
        private const string Type="freight";

        internal static SavedMission Capture(FreightMission m)
        {
            return new SavedMission
            {
                type=Type,
                id=m.Id,
                status=m.Status.ToString(),
                issuerBody=m.Issuer.Body,
                issuerName=m.Issuer.Name,
                destinationBody=m.Destination.Body,
                destinationName=m.Destination.Name,
                timeLimit=m.TimeLimit,
                deadline=m.Deadline,
                finishedAt=m.FinishedAt,
                payout=m.Payout,
                stage=m.Stage,
                stageStarted=m.StageStarted,
                outcome=m.Outcome,
                volume=m.Volume,
                routeSeconds=m.RouteSeconds,
                rateTenths=m.RateTenths,
                distance=m.Distance,
                destinationAuthority=m.DestinationAuthority,
                express=m.Express
            };
        }

        // Null for a record this version cannot understand.
        internal static FreightMission Restore(SavedMission s)
        {
            if(s==null||s.type!=Type||s.volume<=0||s.payout<0)return null;
            if(!Enum.TryParse(s.status,out MissionStatus status))return null;
            return new FreightMission(s.volume,s.routeSeconds)
            {
                Id=s.id,
                Status=status,
                Issuer=new MissionSite(s.issuerBody,s.issuerName),
                Destination=new MissionSite(s.destinationBody,s.destinationName),
                TimeLimit=s.timeLimit,
                Deadline=s.deadline,
                FinishedAt=s.finishedAt,
                Payout=s.payout,
                Stage=s.stage,
                StageStarted=s.stageStarted,
                Outcome=s.outcome??"",
                RateTenths=s.rateTenths,
                Distance=s.distance,
                DestinationAuthority=s.destinationAuthority,
                Express=s.express
            };
        }
    }
}
