using System;
using System.Collections.Generic;
using UnityEngine;
using Commodity = UniCom.Prototype.WorldTraffic.Commodity;
using Body = UniCom.Prototype.GalaxyChunkPrototype.Body;
using Archetype = UniCom.Prototype.GalaxyChunkPrototype.StationArchetype;

namespace UniCom.Prototype
{
    // One station's spot orders, independent of contracted NPC cargo and production. The market
    // runs on its own schedule (#55): orders are replaced only at fixed five-minute boundaries of
    // the simulation clock, so what it holds depends on the seed, the time and the player's
    // transactions, never on when or how often anything asked. See Design/Economy.md.
    public sealed partial class CommodityMarket
    {
        public static readonly string[] Names={"Raw Materials","Volatiles","Manufactured Goods","Provisions","Fuel","Advanced Components","Black Market Goods","Pharmaceuticals"};
        // Reference prices per m³, in Names order. See Design/EconomyNumbers.md.
        private static readonly int[] Values={5,20,60,20,15,300,200,200};
        public static int ReferencePrice(Commodity commodity)=>Values[(int)commodity];
        // A new order's price is its reference price, times the side's factor, times a roll
        // between the least and the least plus the spread.
        private const float SellOrderFactor=.90f, BuyOrderFactor=1.10f, LeastRoll=.5f, RollSpread=1f;
        // The most any station can ever offer for a unit.
        public static int BestBuyPrice(Commodity commodity)=>
            Mathf.RoundToInt(Values[(int)commodity]*(BuyOrderFactor*(LeastRoll+RollSpread)));
        public bool Sells(Commodity commodity)=>Orders.Exists(o=>o.Commodity==commodity&&o.StationSells);
        private static readonly int[] Minimum={10,51,151,401,1001}, Maximum={50,150,400,1000,2500};
        private static readonly int[,] Weights={
            {65,25,8,2,0},{50,30,15,4,1},{35,32,23,8,2},
            {22,30,30,14,4},{12,23,32,24,9},{5,15,30,32,18}};
        public const double RefreshSeconds=300;
        // Equal absolute recovery rate for every colony level.
        private const double SecondsPerUnit=12;

        public sealed class Order
        {
            public Commodity Commodity;
            public bool StationSells;
            public int Quantity, Capacity, BasePrice;
            internal double Expiry;
            // Set while the order is read from the living economy (stage 4).
            internal EconomyLink Live;
            internal int Good;
            internal EconomySimulation.MarketRole Role;
            // Recovery is counted from a fixed moment rather than added up between queries, so
            // that asking often and asking seldom give the same stock.
            internal double RecoveryStart;
            internal int Recovered;
            public int Price
            {
                get
                {
                    if(Live!=null)return LivePrice(0);
                    float remaining=(float)Quantity/Mathf.Max(1,Capacity);
                    return Mathf.Max(1,Mathf.RoundToInt(BasePrice*(StationSells?1f+.5f*(1f-remaining):1f-.5f*(1f-remaining))));
                }
            }
            private int LivePrice(double units)=>
                Mathf.Max(1,Mathf.RoundToInt(Values[(int)Commodity]*(float)Live.Sim.Factor(Live.Colony,Good,Role,units)));
            // The price per unit for a trade of this many units. For an order read from the
            // economy it is the price half way through the trade, so a big trade is not priced
            // as if the stock did not move.
            public int PriceFor(int units)=>Live!=null?LivePrice(units*.5):Price;
            // Stock bought, sold or stolen. The market must already be advanced to this time.
            public void Take(int units,double now)
            {
                if(Live!=null)
                {
                    Live.Sim.ApplyTrade(Live.Colony,Good,Role,units);
                    Live.Changed();
                    return;
                }
                if(Quantity>=Capacity){RecoveryStart=now;Recovered=0;}
                Quantity=Mathf.Max(0,Quantity-units);
            }
            internal void RecoverTo(double time)
            {
                if(Live!=null||Quantity>=Capacity)return;
                int due=(int)Math.Min(Math.Floor((time-RecoveryStart)/SecondsPerUnit),int.MaxValue)-Recovered;
                if(due<=0)return;
                Quantity=(int)Math.Min(Capacity,(long)Quantity+due);
                Recovered+=due;
            }
        }

        // A copy of one order, for readers that must not change the market (#56).
        public readonly struct Quote
        {
            public readonly Commodity Commodity;
            public readonly bool StationSells;
            public readonly int Quantity, Price;
            public Quote(Order order)
            {
                Commodity=order.Commodity;StationSells=order.StationSells;
                Quantity=order.Quantity;Price=order.Price;
            }
        }

        // A small generator that can be made afresh for any refresh at almost no cost. Catching
        // up a market that has not been asked for hours makes very many of them.
        private struct Roll
        {
            private ulong state;
            public Roll(int seed,long refresh)
            {
                state=unchecked((ulong)(uint)seed*0xD1B54A32D192ED03UL^(ulong)refresh*0xABC98388FB8FAC03UL);
            }
            private ulong Next64()
            {
                unchecked
                {
                    ulong z=state+=0x9E3779B97F4A7C15UL;
                    z=(z^(z>>30))*0xBF58476D1CE4E5B9UL;
                    z=(z^(z>>27))*0x94D049BB133111EBUL;
                    return z^(z>>31);
                }
            }
            public double NextDouble()=>(Next64()>>11)*(1.0/9007199254740992.0);
            public int Next(int below)=>(int)(NextDouble()*below);
            public int Next(int least,int below)=>least+Next(below-least);
        }

        // A station market read from the living economy. Black Market Goods stay scripted.
        internal sealed class EconomyLink
        {
            public EconomySimulation Sim;
            public EconomyColony Colony;
            public Action Changed;
        }

        public readonly List<Order> Orders=new List<Order>();
        private EconomyLink link;
        public bool IsLive=>link!=null;
        private readonly int seed;
        private readonly Body station;
        private double nextRefresh=RefreshSeconds;
        // Set for a market carried over from a save made before the fixed schedule. Its orders
        // cannot be rebuilt from the seed, so it is always saved.
        private bool fromEarlierSave;

        public CommodityMarket(Body station,int seed)
        {
            this.station=station;this.seed=seed;
            Generate(0);
        }

        // Brings the market up to the given time, refresh by refresh in order.
        public void Advance(double now)
        {
            while(nextRefresh<=now)
            {
                Settle(nextRefresh);
                Generate(nextRefresh);
                nextRefresh+=RefreshSeconds;
            }
            Settle(now);
        }

        public Quote[] Snapshot(double now)
        {
            Advance(now);
            var quotes=new Quote[Orders.Count];
            for(int i=0;i<quotes.Length;i++)quotes[i]=new Quote(Orders[i]);
            return quotes;
        }

        private void Settle(double time)
        {
            for(int i=Orders.Count-1;i>=0;i--)
            {
                Order order=Orders[i];
                if(time>=order.Expiry)Orders.RemoveAt(i);
                else order.RecoverTo(time);
            }
        }

        private bool Wildcard=>station.StationType==Archetype.PirateHaven || station.StationType==Archetype.CommercialHub || (station.SystemIndex==0 && station.Name=="Unity Stardock");
        private bool PrimaryExport(Commodity c)
        {
            switch(station.StationType)
            {
                case Archetype.MiningStation:return c==Commodity.RawMaterials;
                case Archetype.VolatileExtractionPlant:return c==Commodity.Volatiles;
                case Archetype.ManufacturingFacility:return c==Commodity.ManufacturedGoods;
                case Archetype.HighTechManufacturingFacility:return c==Commodity.AdvancedComponents;
                case Archetype.FuelRefinery:return c==Commodity.Fuel;
                case Archetype.AgriculturalStation:return c==Commodity.Provisions;
                case Archetype.ResearchOutpost:return c==Commodity.Pharmaceuticals;
                default:return false;
            }
        }
        private bool PrimaryImport(Commodity c)
        {
            switch(station.StationType)
            {
                case Archetype.MiningStation:case Archetype.VolatileExtractionPlant:return c==Commodity.Fuel||c==Commodity.Provisions;
                case Archetype.ManufacturingFacility:return c==Commodity.RawMaterials||c==Commodity.Fuel;
                case Archetype.HighTechManufacturingFacility:return c==Commodity.ManufacturedGoods||c==Commodity.RawMaterials;
                case Archetype.FuelRefinery:return c==Commodity.Volatiles;
                case Archetype.AgriculturalStation:return c==Commodity.ManufacturedGoods||c==Commodity.Fuel;
                case Archetype.Shipyard:return c==Commodity.ManufacturedGoods||c==Commodity.AdvancedComponents;
                case Archetype.ResearchOutpost:return c==Commodity.AdvancedComponents||c==Commodity.Provisions;
                default:return false;
            }
        }
        private Order Create(Commodity c,bool sells,double now,ref Roll roll)
        {
            int level=station.StationType==Archetype.PirateHaven?3:Mathf.Clamp(station.Parent==null?0:station.Parent.ColonyLevel,0,5);
            int size=roll.Next(100),tier=0;
            // Frontier Stations only ever sell small amounts.
            bool smallStock=sells && station.StationType==Archetype.FrontierStation;
            while(!smallStock && tier<4 && size>=Weights[level,tier]){size-=Weights[level,tier];tier++;}
            int capacity=roll.Next(Minimum[tier],Maximum[tier]+1);
            float factor=(sells?SellOrderFactor:BuyOrderFactor)*(LeastRoll+(float)roll.NextDouble()*RollSpread);
            return new Order{Commodity=c,StationSells=sells,Capacity=capacity,Quantity=capacity,
                BasePrice=Mathf.Max(1,Mathf.RoundToInt(Values[(int)c]*factor)),
                Expiry=now+900+roll.Next(1801)};
        }
        private bool Eligible(Commodity c,bool sells,ref Roll roll)
        {
            // Havens fence contraband: Black Market Goods are purchase-only.
            // Other commodities retain normal Haven wildcard availability.
            if(station.StationType==Archetype.PirateHaven && c==Commodity.BlackMarketGoods)return !sells;
            if(Wildcard)return roll.NextDouble()<.65;
            if(station.StationType==Archetype.FrontierStation)
            {
                // No specialised exports: a little of the basics, and everyday needs bought in.
                if(sells)return c==Commodity.RawMaterials || c==Commodity.Provisions;
                bool needed=c==Commodity.Provisions || c==Commodity.Fuel ||
                    c==Commodity.ManufacturedGoods || c==Commodity.Pharmaceuticals;
                return needed && roll.NextDouble()<.90;
            }
            if(sells)return PrimaryExport(c) || (c==Commodity.BlackMarketGoods && roll.NextDouble()<.12);
            return roll.NextDouble()<(PrimaryImport(c)?.90:PrimaryExport(c)?.08:.25);
        }
        private void Generate(double now)
        {
            var roll=new Roll(seed,(long)Math.Round(now/RefreshSeconds));
            for(int i=0;i<Names.Length;i++)
            {
                var c=(Commodity)i;
                // Orders for the seven economy goods come from the economy, not from rolls.
                if(link!=null&&c!=Commodity.BlackMarketGoods)continue;
                // Even exhausted orders retain their side until expiry.
                if(Has(c))continue;
                bool sells=Eligible(c,true,ref roll),buys=Eligible(c,false,ref roll);
                if(!sells&&!buys)continue;
                // Preserve specialist exports; otherwise choose fairly when both sides qualify.
                bool side=sells&&(!buys||(!Wildcard&&PrimaryExport(c))||roll.Next(2)==0);
                Orders.Add(Create(c,side,now,ref roll));
            }
        }
        private bool Has(Commodity commodity)
        {
            foreach(Order order in Orders)if(order.Commodity==commodity)return true;
            return false;
        }

        // Null while the market can be rebuilt from the seed and the clock alone. Trading only
        // lowers stock, never when orders come and go, so a market whose orders are all full
        // again is exactly what the seed would produce.
        internal SavedMarket Capture()
        {
            // Orders read from the economy are saved with the economy, not here.
            var scripted=link==null?Orders:Orders.FindAll(o=>o.Live==null);
            if(!fromEarlierSave&&!scripted.Exists(o=>o.Quantity<o.Capacity))return null;
            var orders=new List<SavedOrder>();
            foreach(Order order in scripted)
            {
                orders.Add(new SavedOrder
                {
                    commodity=order.Commodity.ToString(),
                    stationSells=order.StationSells,
                    quantity=order.Quantity,
                    capacity=order.Capacity,
                    basePrice=order.BasePrice,
                    expiry=order.Expiry,
                    recovery=order.Recovered,
                    lastUpdate=order.RecoveryStart
                });
            }
            return new SavedMarket{schedule=1,fromEarlierSave=fromEarlierSave,nextRefresh=nextRefresh,orders=orders.ToArray()};
        }

        internal void Restore(SavedMarket save)
        {
            if(save.orders==null)return;
            // Saves from before the fixed schedule stored a part-recovered unit and the time of
            // the last query, and refreshed 300 seconds after whenever that happened to be.
            bool earlier=save.schedule==0;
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
                    Recovered=earlier?0:(int)order.recovery,
                    RecoveryStart=earlier?order.lastUpdate-order.recovery*SecondsPerUnit:order.lastUpdate
                });
            }
            nextRefresh=Math.Max(1,Math.Ceiling(save.nextRefresh/RefreshSeconds))*RefreshSeconds;
            fromEarlierSave=earlier||save.fromEarlierSave;
            SyncFromEconomy();
        }

        // Called once the economy exists. Scripted orders for the seven goods are dropped.
        internal void Bind(EconomySimulation sim,EconomyColony colony)
        {
            link=new EconomyLink{Sim=sim,Colony=colony};
            link.Changed=SyncFromEconomy;
            Orders.RemoveAll(o=>o.Commodity!=Commodity.BlackMarketGoods);
            SyncFromEconomy();
        }

        private static int EconomyGoodOf(Commodity commodity)=>commodity==Commodity.Pharmaceuticals?6:(int)commodity;
        private static Commodity CommodityOf(int good)=>good==6?Commodity.Pharmaceuticals:(Commodity)good;

        // Brings the economy goods' orders up to date with the economy's stock. Orders that
        // stay keep their identity, so a selection or an open trade is not lost.
        internal void SyncFromEconomy()
        {
            if(link==null)return;
            for(int good=0;good<EconomySimulation.Goods;good++)
            {
                Commodity commodity=CommodityOf(good);
                EconomySimulation.MarketQuote quote=link.Sim.Quote(link.Colony,good);
                Order order=Orders.Find(o=>o.Commodity==commodity);
                if(order!=null&&(quote.Quantity<=0||order.StationSells!=quote.StationSells||order.Live==null))
                {
                    Orders.Remove(order);
                    order=null;
                }
                if(quote.Quantity<=0)continue;
                if(order==null)
                {
                    order=new Order{Commodity=commodity,StationSells=quote.StationSells,Expiry=double.MaxValue};
                    Orders.Add(order);
                }
                order.Live=link;order.Good=good;order.Role=quote.Role;
                order.Quantity=quote.Quantity;order.Capacity=quote.Quantity;
            }
        }

        internal struct Need
        {
            public Commodity Commodity;
            public int Quantity;
            public int Purpose;
            public string Text;
        }

        // The goods this station really needs (an urgent buy order), with how much a job may still
        // claim of each, at least this many units.
        internal List<Need> Needs(int least)
        {
            var needs=new List<Need>();
            if(link==null)return needs;
            for(int good=0;good<EconomySimulation.Goods;good++)
            {
                EconomySimulation.MarketQuote quote=link.Sim.Quote(link.Colony,good);
                if(!link.Sim.Urgent(link.Colony,good,quote,out string text))continue;
                int purpose=EconomySimulation.PurposeOf(quote.Role);
                int open=link.Sim.Claimable(link.Colony,good,purpose);
                if(open<least)continue;
                needs.Add(new Need{Commodity=CommodityOf(good),Quantity=open,Purpose=purpose,Text=text});
            }
            return needs;
        }

        // What this station has to spare of a good, as its sell order shows.
        internal int SpareStock(Commodity commodity)
        {
            Order order=Orders.Find(o=>o.Live!=null&&o.StationSells&&o.Commodity==commodity);
            return order==null?0:order.Quantity;
        }

        // Takes goods out of the station's stock for a job. False if it no longer has them.
        internal bool TakeSpare(Commodity commodity,int units)
        {
            Order order=Orders.Find(o=>o.Live!=null&&o.StationSells&&o.Commodity==commodity);
            if(order==null||units<=0||order.Quantity<units)return false;
            order.Take(units,0);
            return true;
        }

        internal int ClaimableNeed(Commodity commodity,int purpose)=>
            link==null||commodity==Commodity.BlackMarketGoods?0:link.Sim.Claimable(link.Colony,EconomyGoodOf(commodity),purpose);

        internal void ClaimNeed(Commodity commodity,int units,int purpose)
        {
            if(link==null||commodity==Commodity.BlackMarketGoods)return;
            link.Sim.Claim(link.Colony,EconomyGoodOf(commodity),purpose,units);
            SyncFromEconomy();
        }

        internal void ReleaseNeed(Commodity commodity,int units,int purpose)
        {
            if(link==null||commodity==Commodity.BlackMarketGoods)return;
            link.Sim.Release(link.Colony,EconomyGoodOf(commodity),purpose,units);
            SyncFromEconomy();
        }

        // Goods brought by a job join the station's stock, and the job's claim on its need ends.
        internal void DeliverNeed(Commodity commodity,int units,int purpose)
        {
            if(link==null||commodity==Commodity.BlackMarketGoods)return;
            link.Sim.Deliver(link.Colony,EconomyGoodOf(commodity),purpose,units);
            SyncFromEconomy();
        }

        // The price of one unit if this many are delivered, priced at the middle of the delivery.
        internal int NeedPrice(Commodity commodity,int units)
        {
            if(link==null)return Values[(int)commodity];
            int good=EconomyGoodOf(commodity);
            EconomySimulation.MarketQuote quote=link.Sim.Quote(link.Colony,good);
            if(quote.StationSells||quote.Quantity<=0)return Values[(int)commodity];
            return Mathf.Max(1,Mathf.RoundToInt(Values[(int)commodity]*(float)link.Sim.Factor(link.Colony,good,quote.Role,units*.5)));
        }
    }
}
