using System;
using System.Collections.Generic;
using UnityEngine;
using Body=UniCom.Prototype.GalaxyChunkPrototype.Body;
using Archetype=UniCom.Prototype.GalaxyChunkPrototype.StationArchetype;
using Commodity=UniCom.Prototype.WorldTraffic.Commodity;

namespace UniCom.Prototype
{
    // The Regional and Galactic Market Receivers (#56): timed snapshots of lawful station orders
    // from the Galactic Market Exchange (GMX) and their saved copy. A snapshot only reads markets.
    // Their map window is in MarketFeedMap.cs. See Design/Economy.md.
    public sealed partial class SpaceMovementPrototype
    {
        private const string GalacticReceiverId="market_receiver", RegionalReceiverId="market_receiver_regional";
        private const float RegionalCoverage=500000f;

        private struct FeedOrder
        {
            public Commodity Commodity;
            public bool StationSells;
            public int Quantity, Price;
        }

        private sealed class FeedStation
        {
            public Body Station;
            public FeedOrder[] Orders;
        }

        // The last snapshot. It belongs to the pilot, so switching power or ships keeps its timing.
        private readonly List<FeedStation> marketFeed=new List<FeedStation>();
        private string feedReceiver="";
        private bool feedReceived;
        private double feedReceivedAt;
        // Where the ship was at the last receipt.
        private Vector3 feedCentre;
        // Share of the wait for the next snapshot already served. Only powered time adds to it,
        // so neither cycling power nor a brief burst of extra power brings a snapshot forward.
        private float feedProgress;
        // Changes whenever the snapshot does, so the map knows to rebuild what it draws.
        private int feedVersion;

        private static bool IsMarketReceiver(string id)=>id==GalacticReceiverId||id==RegionalReceiverId;

        private string InstalledReceiver
        {
            get
            {
                foreach(string id in InstalledModuleIds)if(IsMarketReceiver(id))return id;
                return null;
            }
        }

        private bool FeedAvailable=>feedReceived&&InstalledReceiver==feedReceiver;

        // Ten minutes at 1 power, five at 3, two at 6, evenly between those points.
        private static float ReceiverInterval(int power)=>
            power<=3?Mathf.Lerp(600f,300f,(power-1)/2f):Mathf.Lerp(300f,120f,(power-3)/3f);

        private void ResetMarketFeed()
        {
            marketFeed.Clear();
            feedReceiver="";
            feedReceived=false;
            feedReceivedAt=0;
            feedCentre=Vector3.zero;
            feedProgress=0;
            feedVersion++;
            ResetMarketFeedMap();
        }

        private void TickMarketFeed(float dt)
        {
            string id=InstalledReceiver;
            if(id==null||playerWrecked)return;
            SyncModuleStates();
            if(!ModuleActive(id))return;
            if(id!=feedReceiver)
            {
                // A different receiver starts afresh: its first snapshot arrives at once.
                marketFeed.Clear();
                feedReceiver=id;
                feedReceived=false;
                feedProgress=1f;
                feedVersion++;
            }
            feedProgress+=dt/ReceiverInterval(moduleStates[id].power);
            if(feedProgress<1f)return;
            ReceiveMarketSnapshot();
            feedProgress=0f;
        }

        private void ReceiveMarketSnapshot()
        {
            marketFeed.Clear();
            var orders=new List<FeedOrder>();
            foreach(var pair in commodityMarkets)
            {
                Body station=pair.Key;
                if(station.StationType==Archetype.PirateHaven||station.StationType==Archetype.BanditOutpost)continue;
                if(!exploredSystems.Contains(station.SystemIndex))continue;
                if(feedReceiver==RegionalReceiverId&&Vector3.Distance(station.Position,ship.position)>RegionalCoverage)continue;
                orders.Clear();
                foreach(CommodityMarket.Quote quote in pair.Value.Snapshot(marketTime))
                {
                    if(quote.Commodity==Commodity.BlackMarketGoods||quote.Quantity<=0)continue;
                    orders.Add(new FeedOrder{Commodity=quote.Commodity,StationSells=quote.StationSells,Quantity=quote.Quantity,Price=quote.Price});
                }
                if(orders.Count>0)marketFeed.Add(new FeedStation{Station=station,Orders=orders.ToArray()});
            }
            feedReceived=true;
            feedReceivedAt=marketTime;
            feedCentre=ship.position;
            feedVersion++;
        }

        private static string Minutes(double seconds)
        {
            int whole=Mathf.Max(0,(int)seconds);
            return whole/60+":"+(whole%60).ToString("00");
        }

        private string FeedAgeText()=>FeedAvailable?"Received "+Minutes(marketTime-feedReceivedAt)+" ago":"No data yet";

        private string FeedNextText()
        {
            string id=InstalledReceiver;
            if(id==null||!ModuleActive(id))return "Receiver unpowered";
            float interval=ReceiverInterval(moduleStates[id].power);
            float served=id==feedReceiver?Mathf.Clamp01(feedProgress):1f;
            return "Next in "+Minutes(Mathf.Ceil((1f-served)*interval));
        }

        private SavedMarketFeed CaptureMarketFeed()
        {
            var stations=new List<SavedFeedStation>();
            foreach(FeedStation entry in marketFeed)
            {
                var values=new List<int>();
                foreach(FeedOrder order in entry.Orders)
                {
                    values.Add((int)order.Commodity);
                    values.Add(order.StationSells?1:0);
                    values.Add(order.Quantity);
                    values.Add(order.Price);
                }
                stations.Add(new SavedFeedStation{body=galaxy.Bodies.IndexOf(entry.Station),name=entry.Station.Name,orders=values.ToArray()});
            }
            return new SavedMarketFeed
            {
                receiver=feedReceiver,
                received=feedReceived,
                receivedAt=feedReceivedAt,
                x=feedCentre.x,
                z=feedCentre.z,
                progress=feedProgress,
                stations=stations.ToArray()
            };
        }

        // Saves from before the receivers have an empty record, which leaves the feed reset.
        private void RestoreMarketFeed(SavedMarketFeed saved)
        {
            if(saved==null||!IsMarketReceiver(saved.receiver))return;
            feedReceiver=saved.receiver;
            feedReceived=saved.received;
            feedReceivedAt=saved.receivedAt;
            feedCentre=new Vector3(saved.x,0f,saved.z);
            feedProgress=Mathf.Clamp01(saved.progress);
            feedVersion++;
            if(saved.stations==null)return;
            foreach(SavedFeedStation entry in saved.stations)
            {
                if(entry==null||entry.orders==null)continue;
                Body station=SavedStation(entry.body,entry.name);
                if(station==null)continue;
                var orders=new List<FeedOrder>();
                for(int i=0;i+3<entry.orders.Length;i+=4)
                {
                    int commodity=entry.orders[i];
                    if(commodity<0||commodity>=CommodityMarket.Names.Length)continue;
                    orders.Add(new FeedOrder{Commodity=(Commodity)commodity,StationSells=entry.orders[i+1]!=0,Quantity=entry.orders[i+2],Price=entry.orders[i+3]});
                }
                marketFeed.Add(new FeedStation{Station=station,Orders=orders.ToArray()});
            }
        }
    }
}
