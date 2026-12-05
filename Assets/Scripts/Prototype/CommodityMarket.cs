using System;
using System.Collections.Generic;
using UnityEngine;
using Commodity = UniCom.Prototype.WorldTraffic.Commodity;
using Body = UniCom.Prototype.GalaxyChunkPrototype.Body;
using Archetype = UniCom.Prototype.GalaxyChunkPrototype.StationArchetype;

namespace UniCom.Prototype
{
    // Spot orders are independent of contracted NPC cargo and production.
    public sealed partial class CommodityMarket
    {
        // Set once the market has moved on from its generated state, so it needs saving.
        private bool advanced;
        public static readonly string[] Names={"Raw Materials","Volatiles","Manufactured Goods","Provisions","Fuel","Advanced Components","Black Market Goods","Pharmaceuticals"};
        private static readonly int[] Values={10,15,50,20,30,100,200,75};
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
        public sealed class Order
        {
            public Commodity Commodity;
            public bool StationSells;
            public int Quantity, Capacity, BasePrice;
            internal double Expiry, Recovery, LastUpdate;
            public int Price
            {
                get
                {
                    float remaining=(float)Quantity/Mathf.Max(1,Capacity);
                    return Mathf.Max(1,Mathf.RoundToInt(BasePrice*(StationSells?1f+.5f*(1f-remaining):1f-.5f*(1f-remaining))));
                }
            }
        }
        public readonly List<Order> Orders=new List<Order>();
        private readonly System.Random rng;
        private readonly Body station;
        public CommodityMarket(Body station,int seed)
        {
            this.station=station;rng=new System.Random(seed);
            Generate(0);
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
        private Order Create(Commodity c,bool sells,double now)
        {
            int level=station.StationType==Archetype.PirateHaven?3:Mathf.Clamp(station.Parent==null?0:station.Parent.ColonyLevel,0,5);
            int roll=rng.Next(100),tier=0;
            while(tier<4 && roll>=Weights[level,tier]){roll-=Weights[level,tier];tier++;}
            int capacity=rng.Next(Minimum[tier],Maximum[tier]+1);
            float factor=(sells?SellOrderFactor:BuyOrderFactor)*(LeastRoll+(float)rng.NextDouble()*RollSpread);
            return new Order{Commodity=c,StationSells=sells,Capacity=capacity,Quantity=capacity,
                BasePrice=Mathf.Max(1,Mathf.RoundToInt(Values[(int)c]*factor)),
                Expiry=now+900+rng.Next(1801),LastUpdate=now};
        }
        private bool Eligible(Commodity c,bool sells)
        {
            // Havens fence contraband: Black Market Goods are purchase-only.
            // Other commodities retain normal Haven wildcard availability.
            if(station.StationType==Archetype.PirateHaven && c==Commodity.BlackMarketGoods)return !sells;
            if(Wildcard)return rng.NextDouble()<.65;
            if(sells)return PrimaryExport(c) || (c==Commodity.BlackMarketGoods && rng.NextDouble()<.12);
            return rng.NextDouble()<(PrimaryImport(c)?.90:PrimaryExport(c)?.08:.25);
        }
        private void Generate(double now)
        {
            for(int i=0;i<Names.Length;i++)
            {
                var c=(Commodity)i;
                // Even exhausted orders retain their side until expiry.
                if(Orders.Exists(o=>o.Commodity==c))continue;
                bool sells=Eligible(c,true),buys=Eligible(c,false);
                if(!sells&&!buys)continue;
                // Preserve specialist exports; otherwise choose fairly when both sides qualify.
                bool side=sells&&(!buys||(!Wildcard&&PrimaryExport(c))||rng.Next(2)==0);
                Orders.Add(Create(c,side,now));
            }
        }
        private double nextRefresh=300;
        public void Advance(double now)
        {
            advanced=true;
            for(int i=Orders.Count-1;i>=0;i--)
            {
                var o=Orders[i];
                if(now>=o.Expiry){Orders.RemoveAt(i);continue;}
                // Equal absolute recovery rate for every colony level.
                o.Recovery+=(now-o.LastUpdate)/12.0;o.LastUpdate=now;
                int units=(int)Math.Min(o.Recovery,int.MaxValue);
                if(units>0){o.Quantity=Mathf.Min(o.Capacity,o.Quantity+units);o.Recovery-=units;}
                if(o.Quantity==o.Capacity)o.Recovery=0;
            }
            if(now<nextRefresh)return;
            nextRefresh=now+300;
            Generate(now);
        }
    }

    public sealed partial class SpaceMovementPrototype
    {
        private readonly Dictionary<Body,CommodityMarket> commodityMarkets=new Dictionary<Body,CommodityMarket>();
        private readonly WorldTraffic.CargoManifest playerCargo=new WorldTraffic.CargoManifest();
        private readonly decimal[] playerAverageCosts=new decimal[CommodityMarket.Names.Length];
        private string AverageCostLabel(Commodity commodity)
        {
            return playerCargo.Quantity(commodity)>0 ? playerAverageCosts[(int)commodity].ToString("0.00") : "—";
        }
        private long playerCredits;
        private long playerBankCredits=500;
        private double marketTime;
        private CommodityMarket.Order selectedSale,selectedOffer,transactionOrder;
        private int transactionQuantity=1;
        private string transactionText="1",marketMessage="";
        private Vector2 salesScroll,offersScroll;
        public long PlayerCredits=>playerCredits;
        public long PlayerBankCredits=>playerBankCredits;
        // The player's chosen payment source for purchases: the Wallet (shipboard credits) or
        // the CGB account. It pays first, and the other covers any shortfall. One setting for the
        // Market and Hangar selectors, saved with the pilot.
        private bool payFromBank;
        // Pirate Havens have no CGB access, whatever is chosen.
        private bool BankPaymentAllowed=>dockedStation==null||!GalaxyChunkPrototype.IsOutlawStation(dockedStation.StationType);
        private bool UsingBankBalance=>payFromBank&&BankPaymentAllowed;
        // Saturating total for affordability checks; neither account may go negative.
        public long AvailablePurchaseCredits=>!BankPaymentAllowed?playerCredits:
            playerCredits>long.MaxValue-playerBankCredits?long.MaxValue:playerCredits+playerBankCredits;
        // How an affordable cost is divided between the accounts: the chosen one first.
        private void SplitPayment(long cost,out long fromWallet,out long fromBank)
        {
            if(UsingBankBalance){fromBank=System.Math.Min(playerBankCredits,cost);fromWallet=cost-fromBank;}
            else{fromWallet=System.Math.Min(playerCredits,cost);fromBank=cost-fromWallet;}
        }
        private string PaymentSource(long cost)
        {
            if(cost<=0)return "Nothing to pay.";
            if(cost>AvailablePurchaseCredits)return BankPaymentAllowed?"Not enough credits.":"Not enough in your Wallet (no CGB access here).";
            SplitPayment(cost,out long fromWallet,out long fromBank);
            string wallet="Wallet "+fromWallet.ToString("N0")+" ₵",bank="CGB Balance "+fromBank.ToString("N0")+" ₵";
            if(fromBank==0)return "Pays from: "+wallet;
            if(fromWallet==0)return "Pays from: "+bank;
            return "Pays from: "+(UsingBankBalance?bank+" + "+wallet:wallet+" + "+bank);
        }
        // Sits at the right-hand end of the given line.
        private void DrawPaymentSourceSelector(Rect line)
        {
            const float labelWidth=112f,bankWidth=112f,walletWidth=66f;
            float x=line.xMax-labelWidth-bankWidth-walletWidth;
            GUI.Label(new Rect(x,line.y,labelWidth,22),"Payment Source:");
            var bank=new Rect(x+labelWidth,line.y,bankWidth,22);
            bool old=GUI.enabled;GUI.enabled=old&&BankPaymentAllowed;
            if(GUI.Toggle(bank,UsingBankBalance,"CGB Balance")&&!UsingBankBalance&&BankPaymentAllowed)payFromBank=true;
            GUI.enabled=old;
            if(!BankPaymentAllowed)QueueHudTooltip(bank,"No CGB access at Pirate Havens.");
            if(GUI.Toggle(new Rect(bank.xMax,line.y,walletWidth,22),!UsingBankBalance,"Wallet")&&UsingBankBalance)payFromBank=false;
        }
        private bool TrySpendCredits(long amount,EarningsKind purpose)
        {
            if(amount<0||amount>AvailablePurchaseCredits)return false;
            SplitPayment(amount,out long fromWallet,out long fromBank);
            playerCredits-=fromWallet;
            playerBankCredits-=fromBank;
            earnings.Record(purpose,-amount);
            return true;
        }
        public int PlayerCargoQuantity(Commodity commodity)=>playerCargo.Quantity(commodity);
        public int PlayerCargoUsed=>playerCargo.Total+playerShipments.Volume;
        public int PlayerCargoCapacity=>activeShipDefinition==null?0:Mathf.Max(0,Mathf.FloorToInt(activeShipDefinition.cargoCapacity));
        private void InitializeCommodityMarkets(int seed)
        {
            commodityMarkets.Clear();stationContactRecords.Clear();leadVisits.Clear();illicitStationRecords.Clear();playerCargo.Clear();Array.Clear(playerAverageCosts,0,playerAverageCosts.Length);playerCredits=0;playerBankCredits=500;payFromBank=false;marketTime=0;ResetShipLog();
            ResetMissions();
            earnings.Clear();
            var rng=new System.Random(unchecked(seed^0x4D41524B));
            foreach(var body in galaxy.Bodies)
                if(body.Kind==GalaxyChunkPrototype.BodyKind.Station && body.StationType!=GalaxyChunkPrototype.StationArchetype.BanditOutpost)
                    commodityMarkets.Add(body,new CommodityMarket(body,rng.Next()));
            InitializeShipMarkets(seed);
            ResetMarketSelection();
        }
        private void ResetMarketSelection()
        {
            selectedSale=selectedOffer=transactionOrder=null;
            selectedShipOffer=shipPurchase=null;shipMarketScroll=Vector2.zero;
            salesScroll=offersScroll=Vector2.zero;marketMessage="";
        }
        private CommodityMarket CurrentMarket()
        {
            if(dockedStation==null || !commodityMarkets.TryGetValue(dockedStation,out var market))return null;
            market.Advance(marketTime);return market;
        }
        private int EffectiveCommodityPrice(CommodityMarket.Order order)=>freeStuff?0:order.Price;
        private int MaxTransaction(CommodityMarket.Order order)
        {
            if(order==null)return 0;
            if(order.StationSells)
                return Mathf.Max(0,Mathf.Min(order.Quantity,Mathf.Min(PlayerCargoCapacity-PlayerCargoUsed,
                    (freeStuff?int.MaxValue:(int)Math.Min(int.MaxValue,AvailablePurchaseCredits/order.Price)))));
            return Mathf.Min(order.Quantity,Mathf.Min(playerCargo.Saleable(order.Commodity,dockedStation.SystemIndex,marketTime),(freeStuff?int.MaxValue:(int)Math.Min(int.MaxValue,(long.MaxValue-playerCredits)/order.Price))));
        }
        private bool ExecuteTransaction(CommodityMarket.Order order,int quantity)
        {
            var market=CurrentMarket();
            if(market==null || !market.Orders.Contains(order) || quantity<=0 || quantity>MaxTransaction(order))return false;
            long total=(long)quantity*EffectiveCommodityPrice(order);
            int index=(int)order.Commodity;
            if(order.StationSells)
            {
                int held=playerCargo.Quantity(order.Commodity);
                playerAverageCosts[index]=(playerAverageCosts[index]*held+total)/(held+quantity);
                if(!TrySpendCredits(total,EarningsKind.Trading))return false;
                playerCargo.Add(order.Commodity,quantity);
            }
            else
            {
                if(total>long.MaxValue-playerCredits)return false;
                playerCargo.RemoveForSale(order.Commodity,quantity,dockedStation.SystemIndex,marketTime);
                playerCredits+=total;
                earnings.Record(EarningsKind.Trading,total);
                if(playerCargo.Quantity(order.Commodity)==0)playerAverageCosts[index]=0;
            }
            order.Quantity-=quantity;
            marketMessage=(order.StationSells?"Purchased ":"Sold ")+quantity+" "+CommodityMarket.Names[(int)order.Commodity]+" for "+total+" ₵.";
            // The log is read later and elsewhere, so it also names the station.
            shipLog.Add(marketTime,ShipLog.Category.Commerce,(order.StationSells?"Purchased ":"Sold ")+quantity+" "+CommodityMarket.Names[(int)order.Commodity]+
                " for "+total.ToString("N0")+" ₵ at "+dockedStation.Name+".").Station=dockedStation;
            return true;
        }
        private void DrawCommodityMarket(Rect rect)
        {
            var market=CurrentMarket();
            if(market==null){GUI.Label(rect,"No commodity market available.");return;}
            if(!market.Orders.Contains(selectedSale)||!OrderVisible(selectedSale))selectedSale=null;
            if(!market.Orders.Contains(selectedOffer)||!OrderVisible(selectedOffer))selectedOffer=null;
            GUI.Label(new Rect(rect.x,rect.y,rect.width,22),"Available Credits: "+AvailablePurchaseCredits+" ₵     Cargo: "+PlayerCargoUsed+" / "+PlayerCargoCapacity);
            DrawPaymentSourceSelector(new Rect(rect.x,rect.y,rect.width,22));
            float width=(rect.width-8)/2;
            DrawOrderSheet(new Rect(rect.x,rect.y+26,width,rect.height-50),market,true,ref selectedSale,ref salesScroll);
            DrawOrderSheet(new Rect(rect.x+width+8,rect.y+26,width,rect.height-50),market,false,ref selectedOffer,ref offersScroll);
            GUI.Label(new Rect(rect.x,rect.yMax-22,rect.width,22),marketMessage);
        }
        private void DrawOrderSheet(Rect rect,CommodityMarket market,bool sells,ref CommodityMarket.Order selected,ref Vector2 scroll)
        {
            GUI.Box(rect,GUIContent.none);
            GUI.Label(new Rect(rect.x+5,rect.y+3,rect.width-10,22),sells?"STATION SALES":"STATION OFFERS");
            // Keep commodity names readable at narrow window sizes.
            float w=Mathf.Max(250f,rect.width-25);
            var style=new GUIStyle(GUI.skin.label){fontSize=11};
            float nameWidth=w-90f;
            var priceStyle=new GUIStyle(style);
            var viewport=new Rect(rect.x+4,rect.y+25,rect.width-8,Mathf.Max(1,rect.height-61));
            var orders=market.Orders.FindAll(o=>o.StationSells==sells&&OrderVisible(o));
            orders.Sort((a,b)=>a.Commodity.CompareTo(b.Commodity));
            scroll=GUI.BeginScrollView(viewport,scroll,new Rect(0,0,w,Mathf.Max(20,orders.Count*26+22)));
            GUI.Label(new Rect(4,0,nameWidth-4,20),"Commodity",style);
            GUI.Label(new Rect(nameWidth,0,34,20),"Qty",style);
            GUI.Label(new Rect(nameWidth+34,0,56,20),"₵/unit",style);
            for(int i=0;i<orders.Count;i++)
            {
                var o=orders[i];float y=22+i*26;
                if(GUI.Toggle(new Rect(0,y,w,25),selected==o,GUIContent.none,"Button"))selected=o;
                DrawCommodityIcon(new Rect(4,y+4,17,17),(int)o.Commodity);
                GUI.Label(new Rect(24,y,nameWidth-24,25),CommodityMarket.Names[(int)o.Commodity],style);
                GUI.Label(new Rect(nameWidth,y,34,25),o.Quantity.ToString(),style);
                int price=EffectiveCommodityPrice(o);
                priceStyle.normal.textColor=style.normal.textColor;
                int delta=price-CommodityMarket.ReferencePrice(o.Commodity);
                bool favourable=sells?delta<0:delta>0;
                priceStyle.normal.textColor=delta==0?new Color(.65f,.65f,.65f):
                    favourable?new Color(.40f,.90f,.55f):new Color(1f,.40f,.40f);
                GUI.Label(new Rect(nameWidth+34,y,56,25),price.ToString(),priceStyle);
            }
            GUI.EndScrollView();
            bool enabled=GUI.enabled;GUI.enabled=enabled && MaxTransaction(selected)>0;
            if(GUI.Button(new Rect(rect.x+5,rect.yMax-31,rect.width-10,26),sells?"Buy":"Sell"))
            {
                transactionOrder=selected;transactionQuantity=1;transactionText="1";
            }
            GUI.enabled=enabled;
            if(!sells&&selected!=null&&playerCargo.StolenIn(selected.Commodity,dockedStation.SystemIndex,marketTime)>0)QueueHudTooltip(new Rect(rect.x+5,rect.yMax-31,rect.width-10,26),"Locally stolen cargo cannot be sold for five minutes.");
        }
        private const float BlackMarketStanding=-3f;
        private bool OrderVisible(CommodityMarket.Order order)=>order!=null&&
            (order.Commodity!=WorldTraffic.Commodity.BlackMarketGoods||FederationStanding<=BlackMarketStanding);
        private void DrawCommodityTransaction(Rect outer)
        {
            var market=CurrentMarket();var order=transactionOrder;
            // Standing can change while the dialog is open.
            if(order!=null&&!OrderVisible(order)){transactionOrder=null;return;}
            if(market==null || !market.Orders.Contains(order))
            {transactionOrder=null;marketMessage="Order expired.";Log(ShipLog.Category.Warning,marketMessage);return;}
            float w=Mathf.Min(440,outer.width-20),h=Mathf.Min(300,outer.height-20);
            var rect=new Rect(outer.center.x-w/2,outer.center.y-h/2,w,h);
            DrawOpaqueDockingBackground(rect);GUI.Box(rect,order.StationSells?"BUY COMMODITY":"SELL COMMODITY");
            float x=rect.x+16,y=rect.y+32,inner=w-32;
            int max=MaxTransaction(order);
            DrawCommodityIcon(new Rect(x,y+3,18,18),(int)order.Commodity);
            GUI.Label(new Rect(x+22,y,inner-22,24),CommodityMarket.Names[(int)order.Commodity]+" — "+EffectiveCommodityPrice(order)+" ₵/unit (avg: "+AverageCostLabel(order.Commodity)+" ₵/unit)");
            GUI.Label(new Rect(x,y+28,inner,24),"Units Available: "+order.Quantity+"    In cargo: "+playerCargo.Quantity(order.Commodity));
            GUI.Label(new Rect(x,y+54,inner,24),"Available Credits: "+AvailablePurchaseCredits+"    Cargo: "+PlayerCargoUsed+" / "+PlayerCargoCapacity);
            GUI.Label(new Rect(x,y+80,inner-90,22),"Units:");
            GUI.Label(new Rect(x+inner-80,y+80,80,22),"Total Units");
            int slider=Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(x,y+110,inner-90,22),Mathf.Clamp(transactionQuantity,0,max),0,Mathf.Max(1,max)));
            slider=Mathf.Clamp(slider,0,max);
            if(slider!=Mathf.Clamp(transactionQuantity,0,max)){transactionQuantity=slider;transactionText=slider.ToString();}
            string entered=GUI.TextField(new Rect(x+inner-80,y+103,80,27),transactionText,10);
            if(entered!=transactionText){transactionText=entered;int.TryParse(entered,out transactionQuantity);}
            bool valid=int.TryParse(transactionText,out int amount)&&amount>0&&amount<=max;
            GUI.Label(new Rect(x,y+140,inner,24),"Total ₵: "+(valid?((long)amount*EffectiveCommodityPrice(order)).ToString("N0"):"Invalid quantity"));
            if(order.StationSells&&valid)
                GUI.Label(new Rect(x,y+160,inner,24),PaymentSource((long)amount*EffectiveCommodityPrice(order)));
            bool enabled=GUI.enabled;GUI.enabled=enabled&&valid;
            if(GUI.Button(new Rect(x,rect.yMax-48,inner*.55f-4,34),"Confirm "+(order.StationSells?"Buy":"Sell")))
            {
                if(ExecuteTransaction(order,amount))transactionOrder=null;
                else {marketMessage="Order changed. Review quantity.";Log(ShipLog.Category.Warning,marketMessage);}
            }
            GUI.enabled=enabled;
            if(GUI.Button(new Rect(x+inner*.55f,rect.yMax-48,inner*.45f,34),"Cancel"))transactionOrder=null;
        }
    }
}
