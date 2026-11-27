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
        private static readonly string[] ShipTypes={"shuttle","cutter","merchant","transport","corvette","freighter","frigate","cruiser","battlecruiser","battleship"};
        private static readonly double[] ShipBase={1750,4500,9000,18500,22500,45000,60000,150000,375000,1125000};
        private static readonly double[] YardChance={.95,.75,.55,.40,.30,.20,.15,.05,.01,.002};
        private static readonly double[] OtherChance={.85,.15,.05,.02,.01,0,0,0,0,0};
        private static int ShipTier(ShipDefinition d)=>Math.Max(0,Array.IndexOf(ShipTypes,d.shipType));
        private static bool IsUnityMarket(Body b)=>b.SystemIndex==0&&b.Name=="Unity Station";
        private long BaseShipValue(ShipDefinition d)
        {
            int tier=ShipTier(d);
            double score=ShipScore(d),sum=0;int count=0;
            foreach(var h in marketHulls)if(ShipTier(h)==tier){sum+=ShipScore(h);count++;}
            double relative=count>0?score/Math.Max(1,sum/count):1;
            return Math.Max(1,(long)Math.Round(ShipBase[tier]*Math.Max(.65,Math.Min(1.45,relative))));
        }
        private static double ShipScore(ShipDefinition d)=>Math.Max(1,
            d.visualLength*12+d.hull+d.armour+d.shields+d.cargoCapacity*2+
            d.maxSpeed*3+d.rdInSystemSpeed*.2+d.forwardThrust/d.CurrentMass*5+
            d.lateralThrust/d.CurrentMass*5+d.auxiliarySlots*60+d.sensorRange*.005);
        private void InitializeShipMarkets(int seed)
        {
            shipMarkets.Clear();marketHulls.Clear();reservedHulls.Clear();
            var sprites=Resources.LoadAll<Sprite>("Ships");
            foreach(var s in sprites)if(s.name.StartsWith("ship_",StringComparison.Ordinal)&&s.name.EndsWith("_unicom",StringComparison.Ordinal))
                reservedHulls.Add(s.name.Substring(5,s.name.Length-12));
            foreach(var s in sprites)if(s.name.StartsWith("ship_",StringComparison.Ordinal)&&!s.name.EndsWith("_unicom",StringComparison.Ordinal))
                marketHulls.Add(ShipDefinition.Resolve(s.name.Substring(5)));
            marketHulls.Sort((a,b)=>{int t=ShipTier(a).CompareTo(ShipTier(b));return t!=0?t:string.CompareOrdinal(a.id,b.id);});
            var rng=new System.Random(seed^0x53484950);
            foreach(var b in galaxy.Bodies)if(b.Kind==GalaxyChunkPrototype.BodyKind.Station)
                shipMarkets.Add(b,new ShipStock{Seed=rng.Next()});
        }
        private ShipStock CurrentShipStock()
        {
            if(dockedStation==null||!shipMarkets.TryGetValue(dockedStation,out var stock))return null;
            long epoch=(long)(marketTime/21600);
            if(stock.Epoch==epoch)return stock;
            stock.Epoch=epoch;stock.Offers.Clear();
            var rng=new System.Random(unchecked(stock.Seed+(int)epoch*7919));
            bool unity=IsUnityMarket(dockedStation),yard=dockedStation.StationType==GalaxyChunkPrototype.StationArchetype.Shipyard;
            foreach(var d in marketHulls)
            {
                int tier=ShipTier(d);
                if(!unity)
                {
                    if(reservedHulls.Contains(d.id))continue;
                    if(!yard&&tier==3&&d.cargoCapacity>250)continue;
                    if(rng.NextDouble()>=(yard?YardChance:OtherChance)[tier])continue;
                }
                stock.Offers.Add(new ShipOffer{Definition=d,Price=Math.Max(1,(long)Math.Round(BaseShipValue(d)*(.75+rng.NextDouble()*.5))),
                    Stock=unity?10:tier==0?rng.Next(1,3):yard&&tier==1?rng.Next(1,4):1});
            }
            return stock;
        }
        private long TradeInValue()=>freeShips||activeShipDefinition==null?0:BaseShipValue(activeShipDefinition)/2;
        private long EffectiveShipPrice(ShipOffer offer)=>freeShips?0:offer.Price;
        private int[] ExcessCargo(ShipDefinition d,out long credit)
        {
            int remaining=Mathf.Max(0,PlayerCargoUsed-Mathf.FloorToInt(d.cargoCapacity));
            int[] excess=new int[CommodityMarket.Names.Length];
            var indices=new List<int>();for(int i=0;i<excess.Length;i++)indices.Add(i);
            indices.Sort((a,b)=>{int c=playerAverageCosts[a].CompareTo(playerAverageCosts[b]);return c!=0?c:a.CompareTo(b);});
            decimal value=0;
            foreach(int i in indices)
            {
                int n=Math.Min(remaining,playerCargo.Quantity((Commodity)i));
                excess[i]=n;remaining-=n;value+=n*playerAverageCosts[i]*.5m;
            }
            credit=freeShips?0:(long)Math.Floor(value);return excess;
        }
        private long NetShipPrice(ShipOffer offer,out long cargoCredit)
        {
            ExcessCargo(offer.Definition,out cargoCredit);
            return EffectiveShipPrice(offer)-TradeInValue()-cargoCredit;
        }
        private bool CanPurchaseShip(ShipOffer offer,long net)
        {
            if(offer==null||offer.Stock<=0||ship==null||net>playerCredits||net<0&&playerCredits>long.MaxValue+net)return false;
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
            for(int i=0;i<excess.Length;i++)
            {
                if(excess[i]>0)playerCargo.Remove((Commodity)i,excess[i]);
                if(playerCargo.Quantity((Commodity)i)==0)playerAverageCosts[i]=0;
            }
            Log(ShipLog.Category.Commerce,"Acquired "+offer.Definition.displayName+"-class. "+(net<0?"Net reimbursement: "+(-net).ToString("N0"):"Net cost: "+net.ToString("N0"))+" ₵.");
            playerCredits-=net;offer.Stock--;selectedShipOffer=null;shipPurchase=null;
            return true;
        }
        private void DrawShipMarket(Rect rect)
        {
            var stock=CurrentShipStock();if(stock==null)return;
            if(!stock.Offers.Contains(selectedShipOffer)||selectedShipOffer.Stock<=0)selectedShipOffer=null;
            GUI.Label(new Rect(rect.x,rect.y,rect.width,22),"Credits: "+playerCredits.ToString("N0")+" ₵");
            float w=Mathf.Max(360,rect.width-20);
            var view=new Rect(rect.x,rect.y+24,rect.width,Mathf.Max(1,rect.height-60));
            shipMarketScroll=GUI.BeginScrollView(view,shipMarketScroll,new Rect(0,0,w,Mathf.Max(24,stock.Offers.Count*26+24)));
            GUI.Label(new Rect(5,0,w*.38f,22),"Ship class");
            GUI.Label(new Rect(w*.40f,0,w*.24f,22),"Ship type");
            GUI.Label(new Rect(w*.65f,0,w*.12f,22),"Stock");
            GUI.Label(new Rect(w*.78f,0,w*.22f,22),"Cost (₵)");
            for(int i=0;i<stock.Offers.Count;i++)
            {
                var o=stock.Offers[i];float y=24+i*26;
                bool enabled=GUI.enabled;GUI.enabled=enabled&&o.Stock>0;
                if(GUI.Toggle(new Rect(0,y,w,25),selectedShipOffer==o,GUIContent.none,"Button"))selectedShipOffer=o;
                GUI.Label(new Rect(5,y,w*.38f,25),o.Definition.displayName+"-class");
                GUI.Label(new Rect(w*.40f,y,w*.24f,25),ShipTypeLabel(o.Definition));
                GUI.Label(new Rect(w*.65f,y,w*.12f,25),o.Stock.ToString());
                GUI.Label(new Rect(w*.78f,y,w*.22f,25),EffectiveShipPrice(o).ToString("N0"));
                GUI.enabled=enabled;
            }
            if(stock.Offers.Count==0)GUI.Label(new Rect(5,24,w-10,24),"No ships available.");
            GUI.EndScrollView();
            bool old=GUI.enabled;GUI.enabled=old&&selectedShipOffer!=null;
            if(GUI.Button(new Rect(rect.x,rect.yMax-30,rect.width,28),"Purchase"))shipPurchase=selectedShipOffer;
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
            string[] stats={
                "Max sublight: "+d.maxSpeed.ToString("0.#")+" SU/s",
                "In-system RDrive: "+d.rdInSystemSpeed.ToString("0.#")+" SU/s",
                "Interstellar RDrive: "+(d.maxSpeed*d.rdInterstellarMultiplier).ToString("0.#")+" SU/s",
                "Maneuver acceleration: "+(d.lateralThrust/d.CurrentMass).ToString("0.##")+" SU/s²",
                "Turn rate: "+d.maxTurnRate.ToString("0.#")+"°/s",
                "Hull: "+d.hull.ToString("0")+" HP",
                "Armour: "+d.armour.ToString("0")+" HP",
                "Shields: "+d.shields.ToString("0")+" HP",
                "Auxiliary slots: "+d.auxiliarySlots,
                "Cargo space: "+Mathf.FloorToInt(d.cargoCapacity),
                "Sensor range: "+d.sensorRange.ToString("0")+" SU",
                "RDrive spool / cooldown: "+d.rdSpoolTime.ToString("0.#")+" / "+d.rdCooldown.ToString("0.#")+" s"};
            for(int i=0;i<stats.Length;i++)GUI.Label(new Rect(x+(i%2)*inner*.5f,y+30+(i/2)*22,inner*.5f,22),stats[i]);
            long net=NetShipPrice(o,out long cargoCredit);
            GUI.Label(new Rect(x,y+170,inner,22),"Purchase price: "+EffectiveShipPrice(o).ToString("N0")+" ₵");
            GUI.Label(new Rect(x,y+194,inner,22),"Current ship trade-in: "+TradeInValue().ToString("N0")+" ₵");
            GUI.Label(new Rect(x,y+218,inner,22),"Excess cargo credit: "+cargoCredit.ToString("N0")+" ₵");
            GUI.Label(new Rect(x,y+244,inner,24),(net<0?"Net reimbursement: "+(-net).ToString("N0"):"Final cost: "+net.ToString("N0"))+" ₵    Wallet: "+playerCredits.ToString("N0")+" ₵",heading);
            var wrap=new GUIStyle(GUI.skin.label){wordWrap=true};
            GUI.Label(new Rect(x,y+275,inner,82),freeShips?"Free Ships enabled: current ship surrendered without reimbursement. Highest-value cargo transfers first; excess cargo is removed without credit.":"Your current ship will be surrendered at 50% of its base value. Cargo transfers highest acquisition value first; excess cargo is liquidated at 50% of its weighted acquisition cost and credited toward the purchase.",wrap);
            bool old=GUI.enabled;GUI.enabled=old&&CanPurchaseShip(o,net);
            if(GUI.Button(new Rect(x,rect.yMax-44,inner*.5f-4,34),"Confirm"))ExecuteShipPurchase(o);
            GUI.enabled=old;
            if(GUI.Button(new Rect(x+inner*.5f+4,rect.yMax-44,inner*.5f-4,34),"Cancel"))shipPurchase=null;
        }
    }
}
