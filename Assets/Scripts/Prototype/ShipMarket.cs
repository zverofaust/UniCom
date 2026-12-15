using System;
using System.Collections.Generic;
using UnityEngine;
using Body=UniCom.Prototype.GalaxyChunkPrototype.Body;
using Commodity=UniCom.Prototype.WorldTraffic.Commodity;

namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private sealed class ShipOffer
        {
            public ShipDefinition Definition;
            public long Price;
            public int Stock;
        }
        private sealed class ShipStock
        {
            public int Seed;
            public long Epoch=-1;
            public readonly List<ShipOffer> Offers=new List<ShipOffer>();
        }
        private readonly Dictionary<Body,ShipStock> shipMarkets=new Dictionary<Body,ShipStock>();
        private readonly List<ShipDefinition> marketHulls=new List<ShipDefinition>();
        private readonly HashSet<string> reservedHulls=new HashSet<string>();
        private ShipOffer selectedShipOffer,shipPurchase;
        private Vector2 shipMarketScroll;
        private static readonly string[] ShipTypes={"shuttle","corvette","transport","freighter","frigate","cruiser","battlecruiser","battleship"};
        private static readonly double[] ShipBase={1750,22500,18500,45000,60000,150000,375000,1125000};
        private static readonly double[] YardChance={.95,.55,.40,.20,.15,.05,.01,.002};
        private static readonly double[] OtherChance={.85,.15,.05,.02,0,0,0,0};
        private static int ShipTier(ShipDefinition d)=>Math.Max(0,Array.IndexOf(ShipTypes,d.shipType));
        private static bool IsUnityMarket(Body b)=>b.SystemIndex==0&&b.Name=="Unity Stardock";
        private long BaseShipValue(ShipDefinition d)
        {
            if(d.id=="shuttle_cherub"||d.id=="lifepod")return 0;
            int tier=ShipTier(d);
            double score=ShipScore(d),sum=0;int count=0;
            foreach(var h in marketHulls)if(ShipTier(h)==tier){sum+=ShipScore(h);count++;}
            double relative=count>0?score/Math.Max(1,sum/count):1;
            if(d.id=="cruiser_odyssey")relative=.825; // Merchant cruiser: below nominal tier price.
            return Math.Max(1,(long)Math.Round(ShipBase[tier]*Math.Max(.65,Math.Min(1.45,relative))));
        }
        private static double ShipScore(ShipDefinition d)=>Math.Max(1,
            d.visualLength*12+d.hull+d.shields+d.cargoCapacity*2+
            d.maxSpeed*3+d.rdInSystemSpeed*.2+d.forwardThrust/d.CurrentMass*5+
            d.lateralThrust/d.CurrentMass*5+d.auxiliarySlots*60+d.sensorRange*.005);
        private void InitializeShipMarkets(int seed)
        {
            shipMarkets.Clear();marketHulls.Clear();reservedHulls.Clear();
            var ids=Array.ConvertAll(ShipCatalogue.Sprites(),ShipCatalogue.IdOf);
            foreach(string id in ids)
                if(ShipCatalogue.IsUniCom(id))reservedHulls.Add(ShipCatalogue.WithoutUniCom(id));
            foreach(string id in ids)
            {
                if(id=="shuttle_cherub"||id=="lifepod")continue;
                string sale=ShipCatalogue.SaleOf(id);
                // Never for sale, and NPC-only UniCom hulls unless their own file lists them for Unity (#91).
                if(sale=="never"||ShipCatalogue.IsUniCom(id)&&sale!="unity")continue;
                marketHulls.Add(ShipDefinition.Resolve(id));
            }
            marketHulls.Sort((a,b)=>{int t=ShipTier(a).CompareTo(ShipTier(b));return t!=0?t:string.CompareOrdinal(a.id,b.id);});
            var rng=new System.Random(seed^0x53484950);
            foreach(var b in galaxy.Bodies)if(b.Kind==GalaxyChunkPrototype.BodyKind.Station)
                shipMarkets.Add(b,new ShipStock{Seed=rng.Next()});
        }
        private ShipStock CurrentShipStock()
        {
            if(dockedStation==null||!HasHangar(dockedStation)||!shipMarkets.TryGetValue(dockedStation,out var stock))return null;
            long epoch=ShipStockEpoch;
            if(stock.Epoch!=epoch)GenerateShipStock(dockedStation,stock,epoch);
            return stock;
        }
        private long ShipStockEpoch=>(long)(marketTime/21600);
        private void GenerateShipStock(Body station,ShipStock stock,long epoch)
        {
            stock.Epoch=epoch;
            stock.Offers.Clear();
            var rng=new System.Random(unchecked(stock.Seed+(int)epoch*7919));
            bool unity=IsUnityMarket(station),yard=station.StationType==GalaxyChunkPrototype.StationArchetype.Shipyard,haven=station.StationType==GalaxyChunkPrototype.StationArchetype.PirateHaven;
            foreach(var d in marketHulls)
            {
                int tier=ShipTier(d);
                // Pirate hulls are only sold at Pirate Havens and Freeports, always in stock; Unity-only
                // hulls only at Unity Stardock (#91).
                bool pirateHull=d.sale=="pirate",unityHull=d.sale=="unity";
                if(pirateHull&&!haven||unityHull&&!unity||pirateHull&&unity)continue;
                if(!unity&&!pirateHull)
                {
                    if(reservedHulls.Contains(d.id)||!StationSellsHull(station,tier))continue;
                    if(!haven&&!yard&&tier==2&&d.cargoCapacity>250)continue;
                    if(rng.NextDouble()>=(yard||haven?YardChance:OtherChance)[tier])continue;
                }
                stock.Offers.Add(new ShipOffer{Definition=d,Price=Math.Max(1,(long)Math.Round(BaseShipValue(d)*(.75+rng.NextDouble()*.5))),
                    Stock=unity?10:tier==0?rng.Next(1,3):yard&&tier==1?rng.Next(1,4):1});
            }
        }
        private long TradeInValue()=>freeStuff||activeShipDefinition==null||activeShipDefinition.id=="shuttle_cherub"||lifepodActive?0:BaseShipValue(ShipDefinition.Resolve(activeShipDefinition.id))/2+activeShipDefinition.upgradeInvestment/3+activeShipDefinition.moduleInvestment/3;
        private long EffectiveShipPrice(ShipOffer offer)=>freeStuff?0:offer.Price;
        private int[] ExcessCargo(ShipDefinition d,out long credit)
        {
            int remaining=Mathf.Max(0,PlayerCargoUsed-Mathf.FloorToInt(d.cargoCapacity));
            int[] excess=new int[CommodityMarket.Names.Length];
            var indices=new List<int>();for(int i=0;i<excess.Length;i++)indices.Add(i);
            indices.Sort((a,b)=>{int c=playerAverageCosts[a].CompareTo(playerAverageCosts[b]);return c!=0?c:a.CompareTo(b);});
            decimal value=0;
            foreach(int i in indices)
            {
                int n=Math.Min(remaining,playerCargo.Saleable((Commodity)i,dockedStation.SystemIndex,marketTime));
                excess[i]=n;remaining-=n;value+=n*playerAverageCosts[i]*.5m;
            }
            credit=freeStuff?0:(long)Math.Floor(value);return excess;
        }
        private long NetShipPrice(ShipOffer offer,out long cargoCredit)
        {
            ExcessCargo(offer.Definition,out cargoCredit);
            return EffectiveShipPrice(offer)-TradeInValue()-cargoCredit;
        }
        // Why the player cannot buy this hull yet (#91): Standing, or the Commonwealth Sanction. Null when nothing stops them.
        private string ShipLockReason(ShipDefinition d)
        {
            // The Sanction comes first: it is shown whatever the Standing.
            if(d.saleSanction&&!commonwealthSanction)return "Commonwealth Sanction";
            if(!d.StandingMeetsSale(FederationStanding))
                return d.sale=="pirate"?"Standing "+d.saleStanding.ToString("0.#")+" or lower":"Standing "+d.saleStanding.ToString("0.#")+" or higher";
            return null;
        }
        private bool CanPurchaseShip(ShipOffer offer,long net)
        {
            if(offer!=null&&ShipLockReason(offer.Definition)!=null)return false;
            if(offer==null||offer.Stock<=0||ship==null||net>AvailablePurchaseCredits||net<0&&playerCredits>long.MaxValue+net)return false;
            if(playerCargo.StolenIn(dockedStation.SystemIndex,marketTime)+playerShipments.Volume>Mathf.FloorToInt(offer.Definition.cargoCapacity))return false;
            var runtime=ship.GetComponent<ShipSpriteRuntime>();
            return runtime!=null&&runtime.HasShip(offer.Definition.id);
        }
        private bool ExecuteShipPurchase(ShipOffer offer)
        {
            var stock=CurrentShipStock();
            if(stock==null||!stock.Offers.Contains(offer))return false;
            var excess=ExcessCargo(offer.Definition,out long credit);
            long net=EffectiveShipPrice(offer)-TradeInValue()-credit;
            if(!CanPurchaseShip(offer,net))return false;
            if(!ship.GetComponent<ShipSpriteRuntime>().SelectShip(offer.Definition.id))return false;
            if(lifepodActive){lifepodActive=false;recoveryOffer=false;systemPower[0]=systemPower[1]=systemPower[2]=systemPower[3]=systemPower[4]=3;ApplyShipDefinition(activeShipDefinition);combatShipId=null;EnsureCombatShip();playerDurability.Initialize(activeShipDefinition);}
            for(int i=0;i<excess.Length;i++)
            {
                if(excess[i]>0)playerCargo.RemoveForSale((Commodity)i,excess[i],dockedStation.SystemIndex,marketTime);
                if(playerCargo.Quantity((Commodity)i)==0)playerAverageCosts[i]=0;
            }
            Log(ShipLog.Category.Commerce,"Acquired "+offer.Definition.displayName+"-class. "+(net<0?"Net reimbursement: "+(-net).ToString("N0"):"Net cost: "+net.ToString("N0"))+" ₵.");
            if(net<0){playerCredits-=net;earnings.Record(EarningsKind.Ships,-net);}
            else if(!TrySpendCredits(net,EarningsKind.Ships))return false;
            earnings.Record(EarningsKind.Trading,credit);
            earnings.Record(EarningsKind.Ships,-credit);
            offer.Stock--;selectedShipOffer=null;shipPurchase=null;
            return true;
        }
        private void DrawShipMarket(Rect rect)
        {
            var stock=CurrentShipStock();if(stock==null)return;
            if(!stock.Offers.Contains(selectedShipOffer)||selectedShipOffer.Stock<=0)selectedShipOffer=null;
            GUI.Label(new Rect(rect.x,rect.y,rect.width,22),"Available Credits: "+AvailablePurchaseCredits.ToString("N0")+" ₵");
            DrawPaymentSourceSelector(new Rect(rect.x,rect.y,rect.width,22));
            var view=new Rect(rect.x,rect.y+24,rect.width,Mathf.Max(1,rect.height-60));
            DrawReadoutInset(view);
            float w=Mathf.Max(1,view.width-24);
            var right=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleRight};
            var offers=new List<ShipOffer>(stock.Offers);
            offers.Sort((a,b)=>{int t=ShipTier(a.Definition).CompareTo(ShipTier(b.Definition));if(t!=0)return t;t=EffectiveShipPrice(a).CompareTo(EffectiveShipPrice(b));return t!=0?t:string.CompareOrdinal(a.Definition.displayName,b.Definition.displayName);});
            shipMarketScroll=GUI.BeginScrollView(new Rect(view.x+4,view.y+4,view.width-8,Mathf.Max(1,view.height-8)),shipMarketScroll,new Rect(0,0,w,Mathf.Max(48,offers.Count*26+24)));
            GUI.Label(new Rect(5,0,w*.39f,22),"Ship Class");
            GUI.Label(new Rect(w*.40f,0,w*.25f,22),"Ship Type");
            GUI.Label(new Rect(w*.65f,0,w*.10f,22),"Stock",right);
            GUI.Label(new Rect(w*.76f,0,w*.24f-5,22),"Cost (₵)",right);
            for(int i=0;i<offers.Count;i++){
                var o=offers[i];float y=24+i*26;
                Rect row=new Rect(3,y,w-6,25);
                string lockReason=ShipLockReason(o.Definition);
                if(o.Stock>0&&lockReason==null&&GUI.enabled&&Event.current.type==EventType.MouseDown&&Event.current.button==0&&row.Contains(Event.current.mousePosition)){selectedShipOffer=o;Event.current.Use();}
                if(selectedShipOffer==o)DrawRadarLine(row,new Color(.18f,.35f,.45f));
                else if(i%2==0)DrawRadarLine(row,new Color(.10f,.15f,.19f));
                Color oldColor=GUI.contentColor;if(o.Stock<=0||lockReason!=null)GUI.contentColor=new Color(.48f,.53f,.58f);
                GUI.Label(new Rect(6,y,w*.39f-6,25),o.Definition.displayName+"-class");
                GUI.Label(new Rect(w*.40f,y,w*.25f,25),ShipTypeLabel(o.Definition));
                if(lockReason!=null)GUI.Label(new Rect(w*.55f,y,w*.45f-5,25),"Requires "+lockReason,right);
                else
                {
                    GUI.Label(new Rect(w*.65f,y,w*.10f,25),o.Stock.ToString(),right);
                    GUI.Label(new Rect(w*.76f,y,w*.24f-5,25),EffectiveShipPrice(o).ToString("N0"),right);
                }
                GUI.contentColor=oldColor;
            }
            if(offers.Count==0)GUI.Label(new Rect(5,24,w-10,24),"No ships available.");
            GUI.EndScrollView();
            bool old=GUI.enabled;GUI.enabled=old&&selectedShipOffer!=null;
            if(GUI.Button(new Rect(rect.x,rect.yMax-30,rect.width,28),"Purchase")){shipPurchase=selectedShipOffer;purchaseProfileScroll=Vector2.zero;}
            GUI.enabled=old;
        }
        private static string ShipTypeLabel(ShipDefinition d)=>char.ToUpperInvariant(d.shipType[0])+d.shipType.Substring(1);
        private void DrawShipPurchase(Rect outer)
        {
            var stock=CurrentShipStock();var o=shipPurchase;
            if(stock==null||!stock.Offers.Contains(o)||o.Stock<=0){shipPurchase=null;return;}
            var d=o.Definition;
            float w=Mathf.Min(610,outer.width-16),h=outer.height-16;
            var rect=new Rect(outer.center.x-w/2,outer.y+8,w,h);
            DrawOpaqueDockingBackground(rect);GUI.Box(rect,"PURCHASE SHIP");
            float x=rect.x+12,y=rect.y+28,inner=w-24;
            var heading=new GUIStyle(GUI.skin.label){fontSize=16,fontStyle=FontStyle.Bold};
            GUI.Label(new Rect(x,y,inner,24),d.displayName+"-class — "+ShipTypeLabel(d),heading);
            float profileHeight=Mathf.Max(60,rect.height-320);
            DrawShipProfile(new Rect(x,y+28,inner,profileHeight),ref purchaseProfileScroll,d,activeShipDefinition,true);
            y+=profileHeight+34;
            long net=NetShipPrice(o,out long cargoCredit);
            GUI.Label(new Rect(x,y,inner,22),"Purchase price: "+EffectiveShipPrice(o).ToString("N0")+" ₵");
            GUI.Label(new Rect(x,y+22,inner,22),"Current ship trade-in: "+TradeInValue().ToString("N0")+" ₵");
            GUI.Label(new Rect(x,y+44,inner,22),"Excess cargo credit: "+cargoCredit.ToString("N0")+" ₵");
            GUI.Label(new Rect(x,y+68,inner,24),(net<0?"Net reimbursement: "+(-net).ToString("N0"):"Final cost: "+net.ToString("N0"))+" ₵    Available: "+AvailablePurchaseCredits.ToString("N0")+" ₵",heading);
            if(net>0)GUI.Label(new Rect(x,y+92,inner,22),PaymentSource(net));
            var wrap=new GUIStyle(GUI.skin.label){wordWrap=true};
            GUI.Label(new Rect(x,y+114,inner,65),freeStuff?"Free Stuff enabled: current ship surrendered without reimbursement. Highest-value cargo transfers first; excess cargo is removed without credit.":"Your current ship will be surrendered at 50% of its factory value plus one third of paid upgrade costs. Cargo transfers highest acquisition value first; excess cargo is liquidated at 50% of its weighted acquisition cost and credited toward the purchase.",wrap);
            if(playerShipments.Volume>Mathf.FloorToInt(d.cargoCapacity))
                GUI.Label(new Rect(x,rect.yMax-66,inner,20),"Your Cargo Shipments ("+playerShipments.Volume+" m³) do not fit this hull.",new GUIStyle(GUI.skin.label){normal={textColor=new Color(1f,.45f,.45f)}});
            bool old=GUI.enabled;GUI.enabled=old&&CanPurchaseShip(o,net);
            if(GUI.Button(new Rect(x,rect.yMax-44,inner*.5f-4,34),"Confirm"))ExecuteShipPurchase(o);
            GUI.enabled=old;
            if(GUI.Button(new Rect(x+inner*.5f+4,rect.yMax-44,inner*.5f-4,34),"Cancel"))shipPurchase=null;
        }
    }
}
