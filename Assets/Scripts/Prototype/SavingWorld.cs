using System;
using System.Collections.Generic;
using UnityEngine;
using Body=UniCom.Prototype.GalaxyChunkPrototype.Body;
using Commodity=UniCom.Prototype.WorldTraffic.Commodity;

namespace UniCom.Prototype
{
    // Saving and restoring discovery, station markets and illicit cooldowns. See Design/Persistence.md.
    public sealed partial class SpaceMovementPrototype
    {
        // Covers what saved data points at: each body's place in the list, name, system and position.
        private string FingerprintGalaxy()
        {
            var fingerprint=new GalaxyFingerprint();
            fingerprint.Add(galaxy.Bodies.Count);
            foreach(GalaxyChunkPrototype.Body body in galaxy.Bodies)
            {
                fingerprint.Add((int)body.Kind);
                fingerprint.Add(body.Name);
                fingerprint.Add(body.SystemIndex);
                fingerprint.Add(Mathf.RoundToInt(body.Position.x));
                fingerprint.Add(Mathf.RoundToInt(body.Position.z));
            }
            return fingerprint.ToString();
        }

        private SavedWorld CaptureWorld()
        {
            return new SavedWorld
            {
                visitedSectors=ToArray(visitedSectors),
                exploredSystems=ToArray(exploredSystems),
                knownSystems=ToArray(knownSystems),
                scannedSystems=ToArray(scannedSystems),
                chartedWormholes=CaptureWormholes(),
                markets=CaptureMarkets(),
                shipStocks=CaptureShipStocks(),
                illicit=CaptureIllicit(),
                leadVisits=CaptureLeadVisits(),
                hackFailures=hackSessionFailures,
                hackAccess=hackSessionAccess
            };
        }

        private static int[] ToArray(HashSet<int> set)
        {
            var values=new int[set.Count];
            set.CopyTo(values);
            return values;
        }

        private int[] CaptureWormholes()
        {
            var saved=new List<int>();
            foreach(Body wormhole in chartedWormholes)
            {
                int index=galaxy.Bodies.IndexOf(wormhole);
                if(index>=0)saved.Add(index);
            }
            return saved.ToArray();
        }

        private SavedMarket[] CaptureMarkets()
        {
            var saved=new List<SavedMarket>();
            foreach(var pair in commodityMarkets)
            {
                SavedMarket market=pair.Value.Capture();
                if(market==null)continue;
                market.body=galaxy.Bodies.IndexOf(pair.Key);
                market.name=pair.Key.Name;
                saved.Add(market);
            }
            return saved.ToArray();
        }

        private SavedShipStock[] CaptureShipStocks()
        {
            var saved=new List<SavedShipStock>();
            foreach(var pair in shipMarkets)
            {
                ShipStock stock=pair.Value;
                // Stock from an earlier period is replaced on the next visit, so it is not kept.
                if(stock.Epoch!=ShipStockEpoch)continue;
                var offers=new List<SavedShipOffer>();
                foreach(ShipOffer offer in stock.Offers)offers.Add(new SavedShipOffer{shipId=offer.Definition.id,stock=offer.Stock});
                saved.Add(new SavedShipStock{body=galaxy.Bodies.IndexOf(pair.Key),name=pair.Key.Name,epoch=stock.Epoch,offers=offers.ToArray()});
            }
            return saved.ToArray();
        }

        private SavedIllicit[] CaptureIllicit()
        {
            var saved=new List<SavedIllicit>();
            foreach(var pair in illicitStationRecords)
            {
                IllicitStationRecord record=pair.Value;
                saved.Add(new SavedIllicit
                {
                    body=galaxy.Bodies.IndexOf(pair.Key),
                    name=pair.Key.Name,
                    robReady=record.RobReady,
                    theftReady=record.TheftReady,
                    hackReady=record.HackReady,
                    robResult=record.RobResult,
                    theftResult=record.TheftResult
                });
            }
            return saved.ToArray();
        }

        // Call after the simulation clock is restored and before the ship is.
        private void RestoreWorld(SavedWorld save)
        {
            RestoreSet(visitedSectors,save.visitedSectors);
            RestoreSet(exploredSystems,save.exploredSystems);
            RestoreSet(knownSystems,save.knownSystems);
            RestoreSet(scannedSystems,save.scannedSystems);
            RestoreWormholes(save.chartedWormholes);
            RestoreMarkets(save.markets);
            RestoreShipStocks(save.shipStocks);
            RestoreIllicit(save.illicit);
            RestoreLeadVisits(save.leadVisits);
        }

        private SavedLeadVisit[] CaptureLeadVisits()
        {
            var saved=new List<SavedLeadVisit>();
            foreach(var pair in leadVisits)
            {
                LeadVisit visit=pair.Value;
                saved.Add(new SavedLeadVisit
                {
                    body=galaxy.Bodies.IndexOf(pair.Key),
                    name=pair.Key.Name,
                    offered=visit.Offered,
                    cost=visit.Cost,
                    commodity=((WorldTraffic.Commodity)visit.Commodity).ToString(),
                    buy=visit.Buy
                });
            }
            return saved.ToArray();
        }

        private void RestoreLeadVisits(SavedLeadVisit[] saved)
        {
            leadVisits.Clear();
            if(saved==null)return;
            foreach(SavedLeadVisit entry in saved)
            {
                if(entry==null)continue;
                Body station=SavedStation(entry.body,entry.name);
                if(station==null)continue;
                bool known=Enum.TryParse(entry.commodity,out WorldTraffic.Commodity commodity);
                leadVisits[station]=new LeadVisit
                {
                    Offered=entry.offered&&known&&entry.cost>0,
                    Cost=entry.cost,
                    Commodity=(int)commodity,
                    Buy=entry.buy
                };
            }
        }

        // Replaces the set, which also forgets the starting location that a new galaxy marks as visited.
        private static void RestoreSet(HashSet<int> set,int[] saved)
        {
            set.Clear();
            if(saved!=null)set.UnionWith(saved);
        }

        private void RestoreWormholes(int[] saved)
        {
            chartedWormholes.Clear();
            if(saved==null)return;
            foreach(int index in saved)
            {
                if(index<0||index>=galaxy.Bodies.Count)continue;
                Body body=galaxy.Bodies[index];
                if(wormholePairs.ContainsKey(body))chartedWormholes.Add(body);
            }
        }

        private Body SavedStation(int index,string name)
        {
            if(index<0||index>=galaxy.Bodies.Count)return null;
            Body body=galaxy.Bodies[index];
            return body.Name==name?body:null;
        }

        private void RestoreMarkets(SavedMarket[] saved)
        {
            if(saved==null)return;
            foreach(SavedMarket market in saved)
            {
                if(market==null)continue;
                Body station=SavedStation(market.body,market.name);
                if(station!=null&&commodityMarkets.TryGetValue(station,out var live))live.Restore(market);
            }
        }

        // Rebuilds the same offers from the seed, then applies what had been bought.
        private void RestoreShipStocks(SavedShipStock[] saved)
        {
            if(saved==null)return;
            foreach(SavedShipStock entry in saved)
            {
                if(entry==null||entry.offers==null||entry.epoch!=ShipStockEpoch)continue;
                Body station=SavedStation(entry.body,entry.name);
                if(station==null||!shipMarkets.TryGetValue(station,out var stock))continue;
                GenerateShipStock(station,stock,entry.epoch);
                foreach(SavedShipOffer offer in entry.offers)
                {
                    ShipOffer live=stock.Offers.Find(o=>o.Definition.id==offer.shipId);
                    if(live!=null)live.Stock=Mathf.Max(0,offer.stock);
                }
            }
        }

        private void RestoreIllicit(SavedIllicit[] saved)
        {
            if(saved==null)return;
            foreach(SavedIllicit entry in saved)
            {
                if(entry==null)continue;
                Body station=SavedStation(entry.body,entry.name);
                if(station==null)continue;
                illicitStationRecords[station]=new IllicitStationRecord
                {
                    RobReady=entry.robReady,
                    TheftReady=entry.theftReady,
                    HackReady=entry.hackReady,
                    RobResult=entry.robResult??"",
                    TheftResult=entry.theftResult??""
                };
            }
        }

        // Call after docking is restored, because docking starts a fresh hacking session.
        private void RestoreHackSession(SavedWorld save)
        {
            if(!IsDocked)return;
            hackSessionFailures=Mathf.Clamp(save.hackFailures,0,HackFailureLimit-1);
            hackSessionAccess=save.hackAccess;
        }
    }

    public sealed partial class CommodityMarket
    {
        // Null while the market still matches what the galaxy seed generates.
        internal SavedMarket Capture()
        {
            if(!advanced)return null;
            var orders=new List<SavedOrder>();
            foreach(Order order in Orders)
            {
                orders.Add(new SavedOrder
                {
                    commodity=order.Commodity.ToString(),
                    stationSells=order.StationSells,
                    quantity=order.Quantity,
                    capacity=order.Capacity,
                    basePrice=order.BasePrice,
                    expiry=order.Expiry,
                    recovery=order.Recovery,
                    lastUpdate=order.LastUpdate
                });
            }
            return new SavedMarket{nextRefresh=nextRefresh,orders=orders.ToArray()};
        }

        internal void Restore(SavedMarket save)
        {
            if(save.orders==null)return;
            Orders.Clear();
            foreach(SavedOrder order in save.orders)
            {
                if(order==null||!Enum.TryParse(order.commodity,out Commodity commodity))continue;
                Orders.Add(new Order
                {
                    Commodity=commodity,
                    StationSells=order.stationSells,
                    Quantity=Mathf.Max(0,order.quantity),
                    Capacity=order.capacity,
                    BasePrice=order.basePrice,
                    Expiry=order.expiry,
                    Recovery=order.recovery,
                    LastUpdate=order.lastUpdate
                });
            }
            nextRefresh=save.nextRefresh;
            advanced=true;
        }
    }
}
