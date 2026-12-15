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
            {
                SavedMission saved=CaptureMission(mission);
                if(saved!=null)accepted.Add(saved);
            }
            var boards=new List<SavedJobBoard>();
            foreach(var posted in new[]{jobBoards,pirateBoards})
            foreach(var pair in posted)
            {
                // Expired boards are rolled afresh on the next visit, so they are not kept.
                if(marketTime>=pair.Value.ExpiresAt)continue;
                var offers=new List<SavedMission>();
                foreach(Mission offer in pair.Value.Offers)offers.Add(CaptureMission(offer));
                boards.Add(new SavedJobBoard{body=galaxy.Bodies.IndexOf(pair.Key),name=pair.Key.Name,period=pair.Value.Rolled,expiresAt=pair.Value.ExpiresAt,offers=offers.ToArray(),illicit=posted==pirateBoards});
            }
            var shipments=new List<SavedShipment>();
            foreach(Shipment s in playerShipments.Shipments)
                shipments.Add(new SavedShipment{id=s.Id,volume=s.Volume,destination=s.Destination,contraband=s.Contraband,name=s.Name});
            return new SavedMissions{accepted=accepted.ToArray(),boards=boards.ToArray(),shipments=shipments.ToArray(),sanction=commonwealthSanction};
        }

        // Call after the simulation clock and the ship are restored, so that resuming docked
        // does not count as arriving.
        private void RestoreMissions(SavedMissions save)
        {
            ResetMissions();
            commonwealthSanction=save.sanction;
            if(save.shipments!=null)
                foreach(SavedShipment s in save.shipments)
                    if(s!=null)playerShipments.Load(new Shipment(s.id,s.volume,s.destination,s.contraband,s.name));
            if(save.accepted!=null)
                foreach(SavedMission entry in save.accepted)
                    missionLog.Restore(RestoreMission(entry));
            if(save.boards==null)return;
            foreach(SavedJobBoard entry in save.boards)
            {
                if(entry==null||entry.offers==null)continue;
                Body station=SavedStation(entry.body,entry.name);
                // Offers priced by an earlier formula are discarded and the board is made afresh.
                if(station==null||entry.expiresAt<=marketTime||Array.Exists(entry.offers,OutdatedOffer))continue;
                var board=new JobBoard{Rolled=entry.period,ExpiresAt=entry.expiresAt};
                foreach(SavedMission offer in entry.offers)
                {
                    Mission restored=RestoreMission(offer);
                    if(restored!=null)board.Offers.Add(restored);
                }
                (entry.illicit?pirateBoards:jobBoards)[station]=board;
            }
        }

        private static SavedMission CaptureMission(Mission mission)
        {
            if(mission is FreightMission freight)return FreightSave.Capture(freight);
            if(mission is ProcurementMission procurement)return ProcurementSave.Capture(procurement);
            return PirateJobSave.Capture(mission);
        }

        private static bool OutdatedOffer(SavedMission o)
        {
            if(o==null)return true;
            if(PirateJobSave.IsPirate(o.type))return o.payout<=0;
            // Procurement offers keep the price fixed when they were made; older ones, which have no
            // need recorded, were priced by the earlier formula and are made afresh.
            if(o.type==ProcurementSave.Type)
                return !Enum.TryParse(o.commodity,out WorldTraffic.Commodity _)||string.IsNullOrEmpty(o.need)||o.payout<=0;
            // Freight offers made before it carried real goods are made afresh.
            return o.rateTenths<=0||string.IsNullOrEmpty(o.commodity)||
                o.payout!=FreightRules.Pay(o.volume,o.rateTenths,o.distance,o.destinationAuthority,o.express).Total;
        }

        private Mission RestoreMission(SavedMission save)
        {
            Mission mission=save!=null&&PirateJobSave.IsPirate(save.type)?PirateJobSave.Restore(save)
                :save!=null&&save.type==ProcurementSave.Type
                ?(Mission)ProcurementSave.Restore(save)
                :FreightSave.Restore(save);
            if(mission!=null&&SiteBody(mission.Destination)!=null)return mission;
            if(save!=null)Debug.LogWarning("UniCom: a saved job to '"+save.destinationName+"' could not be restored.");
            return null;
        }
    }

    // Between a procurement mission and its saved record.
    internal static class ProcurementSave
    {
        internal const string Type="procurement";

        internal static SavedMission Capture(ProcurementMission m)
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
                commodity=m.Commodity.ToString(),
                need=m.Need,
                purpose=m.Purpose
            };
        }

        // Null for a record this version cannot understand.
        internal static ProcurementMission Restore(SavedMission s)
        {
            if(s==null||s.type!=Type||s.volume<=0||s.payout<0)return null;
            if(!Enum.TryParse(s.status,out MissionStatus status))return null;
            if(!Enum.TryParse(s.commodity,out WorldTraffic.Commodity commodity))return null;
            var mission=new ProcurementMission(new MissionSite(s.destinationBody,s.destinationName),commodity,s.volume)
            {
                Id=s.id,
                Status=status,
                TimeLimit=s.timeLimit,
                Deadline=s.deadline,
                FinishedAt=s.finishedAt,
                Payout=s.payout,
                Stage=s.stage,
                StageStarted=s.stageStarted,
                Outcome=s.outcome??"",
                Need=s.need??"",
                Purpose=s.purpose
            };
            mission.RequireOpenNeed();
            return mission;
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
                express=m.Express,
                commodity=m.Goods.HasValue?m.Goods.Value.ToString():null,
                purpose=m.Purpose
            };
        }

        // Null for a record this version cannot understand.
        internal static FreightMission Restore(SavedMission s)
        {
            if(s==null||s.type!=Type||s.volume<=0||s.payout<0)return null;
            if(!Enum.TryParse(s.status,out MissionStatus status))return null;
            WorldTraffic.Commodity? goods=Enum.TryParse(s.commodity,out WorldTraffic.Commodity named)?named:(WorldTraffic.Commodity?)null;
            var mission=new FreightMission(s.volume,s.routeSeconds)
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
                Express=s.express,
                Goods=goods,
                Purpose=s.purpose
            };
            mission.RequireGoods();
            return mission;
        }
    }
}
