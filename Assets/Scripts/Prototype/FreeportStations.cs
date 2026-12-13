using System.Collections.Generic;
using UnityEngine;
using Body = UniCom.Prototype.GalaxyChunkPrototype.Body;
using BodyKind = UniCom.Prototype.GalaxyChunkPrototype.BodyKind;

namespace UniCom.Prototype
{
    // Freeports as stations in space. They come and go during play, so they are added after
    // every generated body and left out of the galaxy's own counts. See Design/Piracy.md.
    public sealed partial class GalaxyChunkPrototype
    {
        // No jump bridge reaches the system.
        public bool CutOff(int system)=>colonyNetwork!=null&&system<colonyNetwork.Degree.Length&&
            colonyNetwork.Degree[system]==0;

        // A Haven in name and outfit aside: the same docking rule and services, but it only buys.
        public Body AddFreeport(int system,string name)
        {
            Body host=Stars[system];
            foreach(var body in Bodies)
                if(body.SystemIndex==system&&(body.Kind==BodyKind.RockyPlanet||body.Kind==BodyKind.GasGiant))
                {host=body;break;}
            int start=(int)((uint)StableArtHash(system,name,91)%360u);
            Vector3 position=host.Position;
            // Further out on each turn until the orbit is clear; the last try is taken regardless.
            for(int attempt=0;attempt<64;attempt++)
            {
                float angle=(start+attempt*47)*Mathf.Deg2Rad;
                float orbit=host.Radius+115f+attempt/8*110f;
                position=host.Position+new Vector3(Mathf.Cos(angle)*orbit,0f,Mathf.Sin(angle)*orbit);
                if(Clearance(position,28f,20f))break;
            }
            Body station=Add(BodyKind.Station,position,28f,system,name,host,stationType:StationArchetype.PirateHaven);
            station.Freeport=true;
            return station;
        }

        // From the same list as the Havens' names, leaving out those in use: the same galaxy gives
        // the same Freeport the same name.
        public string FreeportName(int number)
        {
            if(freeportNames==null)
            {
                var used=new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
                foreach(var body in Bodies)
                    if(!body.Freeport)used.Add(body.Name);
                var names=new List<string>(PirateHavenNames);
                names.RemoveAll(used.Contains);
                var random=new System.Random(unchecked(GalaxySeed^0x46524545));
                for(int i=names.Count-1;i>0;i--)
                {
                    int j=random.Next(i+1);
                    string swap=names[i];names[i]=names[j];names[j]=swap;
                }
                freeportNames=names;
            }
            string picked=freeportNames[((number-1)%freeportNames.Count+freeportNames.Count)%freeportNames.Count];
            // "Blackwake Freeport", not "Blackwake Station Freeport".
            if(picked.EndsWith(" Station",System.StringComparison.Ordinal))picked=picked.Substring(0,picked.Length-" Station".Length);
            return picked+" Freeport";
        }
        private List<string> freeportNames;

        public void RemoveFreeport(Body station)
        {
            if(station==null||!station.Freeport||!Bodies.Remove(station))return;
            if(station.ArtworkVisual!=null)Object.Destroy(station.ArtworkVisual.gameObject);
        }
    }

    public sealed partial class SpaceMovementPrototype
    {
        private readonly List<Body> freeportStations=new List<Body>();
        private GalaxyChunkPrototype freeportGalaxy;

        // Gives every Freeport its station, and takes away those of Freeports that have gone once
        // the player is no longer in the system.
        private void SyncFreeportStations()
        {
            if(pirates==null||piratesGalaxy!=galaxy)return;
            ForgetOtherGalaxyFreeports();
            for(int i=freeportStations.Count-1;i>=0;i--)
            {
                Body station=freeportStations[i];
                if(pirates.Bases.Exists(one=>!one.Haven&&one.System==station.SystemIndex)||
                    IsDocked&&dockedStation==station||InSystem(station.SystemIndex))continue;
                RemoveFreeportStation(station);
            }
            foreach(var one in pirates.Bases)
                if(!one.Haven)AddFreeportStation(one.System,one.Born,one.Number);
        }

        // Before anything saved is restored: the saved data may point at a Freeport's station,
        // including one destroyed while the player was in its system.
        private void RestoreFreeportStations(string state)
        {
            ForgetOtherGalaxyFreeports();
            if(string.IsNullOrEmpty(state))return;
            var saved=BuildPirates();
            if(!saved.Restore(state))return;
            pirates=saved;piratesGalaxy=galaxy;
            // Those no longer wanted go again once the player's place is known.
            // The standing ones first: a new Freeport may hold a lost one's system.
            foreach(var one in saved.Bases)
                if(!one.Haven)AddFreeportStation(one.System,one.Born,one.Number);
            foreach(var gone in saved.Lost)AddFreeportStation(gone.System,gone.Born,gone.Number);
        }

        private void ForgetOtherGalaxyFreeports()
        {
            if(freeportGalaxy==galaxy)return;
            freeportGalaxy=galaxy;
            freeportStations.Clear();
        }

        private bool InSystem(int system)
        {
            if(ship==null)return false;
            float radius=galaxy.SystemRadius(system);
            return (ship.position-galaxy.Stars[system].Position).sqrMagnitude<=radius*radius;
        }

        private void AddFreeportStation(int system,double born,int number)
        {
            if(freeportStations.Exists(body=>body.SystemIndex==system))return;
            Body station=galaxy.AddFreeport(system,galaxy.FreeportName(number));
            freeportStations.Add(station);
            int seed=unchecked(galaxy.GalaxySeed*31+system*7919+(int)born);
            commodityMarkets[station]=new CommodityMarket(station,seed);
            shipMarkets[station]=new ShipStock{Seed=seed};
        }

        private void RemoveFreeportStation(Body station)
        {
            commodityMarkets.Remove(station);shipMarkets.Remove(station);illicitStationRecords.Remove(station);
            stationContactRecords.Remove(station);leadVisits.Remove(station);jobBoards.Remove(station);
            EndJobsOfStation(station);
            if(selectedNavigationBody==station)selectedNavigationBody=null;
            if(starmapSelection==station)starmapSelection=null;
            if(hailStation==station)CloseHail();
            if(autopilotDestination==station){autopilotDestination=null;autopilotActive=false;}
            freeportStations.Remove(station);
            galaxy.RemoveFreeport(station);
        }

        // A Freeport is not listed from afar until the player has found it.
        private bool UnfoundFreeport(Body station)
        {
            if(!station.Freeport||pirates==null)return false;
            foreach(var one in pirates.Bases)
                if(!one.Haven&&one.System==station.SystemIndex)return !KnownPirateBase(one);
            return false;
        }

        // The body saved data points at. A Freeport's place in the list can differ after loading,
        // so it is found by name.
        private Body SavedBody(int index,string name)
        {
            if(index>=0&&index<galaxy.Bodies.Count&&galaxy.Bodies[index].Name==name)return galaxy.Bodies[index];
            return freeportStations.Find(body=>body.Name==name);
        }
    }
}