using System;
using System.Collections.Generic;
using UnityEngine;
using Commodity = UniCom.Prototype.WorldTraffic.Commodity;
using Body = UniCom.Prototype.GalaxyChunkPrototype.Body;

namespace UniCom.Prototype
{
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
            ResetMarketFeed();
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
        // What a trade of this many units costs or pays. An order read from the economy is priced
        // at the midpoint of the trade.
        private long CommodityTotal(CommodityMarket.Order order,int quantity)=>freeStuff?0:(long)quantity*order.PriceFor(quantity);
        private int MaxTransaction(CommodityMarket.Order order)
        {
            if(order==null)return 0;
            if(order.StationSells)
            {
                int most=Mathf.Max(0,Mathf.Min(order.Quantity,Mathf.Min(PlayerCargoCapacity-PlayerCargoUsed,
                    (freeStuff?int.MaxValue:(int)Math.Min(int.MaxValue,AvailablePurchaseCredits/order.Price)))));
                // The price rises as the stock is bought, so the whole trade may cost more than the first unit.
                for(int tries=0;tries<40&&!freeStuff&&most>0&&CommodityTotal(order,most)>AvailablePurchaseCredits;tries++)
                    most=(int)Math.Max(0,Math.Min(most-1,AvailablePurchaseCredits/Math.Max(1,order.PriceFor(most))));
                return most;
            }
            return Mathf.Min(order.Quantity,Mathf.Min(playerCargo.Saleable(order.Commodity,dockedStation.SystemIndex,marketTime),(freeStuff?int.MaxValue:(int)Math.Min(int.MaxValue,(long.MaxValue-playerCredits)/order.Price))));
        }
        private bool ExecuteTransaction(CommodityMarket.Order order,int quantity)
        {
            var market=CurrentMarket();
            if(market==null || !market.Orders.Contains(order) || quantity<=0 || quantity>MaxTransaction(order))return false;
            long total=CommodityTotal(order,quantity);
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
            order.Take(quantity,marketTime);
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
            GUI.Label(new Rect(x,y+140,inner,24),"Total ₵: "+(valid?CommodityTotal(order,amount).ToString("N0"):"Invalid quantity"));
            if(order.StationSells&&valid)
                GUI.Label(new Rect(x,y+160,inner,24),PaymentSource(CommodityTotal(order,amount)));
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
