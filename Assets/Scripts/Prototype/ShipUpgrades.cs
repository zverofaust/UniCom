using System;
using System.Collections.Generic;
using UnityEngine;
namespace UniCom.Prototype
{
    public sealed partial class SpaceMovementPrototype
    {
        private static readonly string[] UpgradeNames={"Sublight Drive","R-Drive","Shields","Sensors","Cargohold"};
        // Multipliers are authored independently per class, relative to resolved factory stats.
        private static readonly Dictionary<string,float[]> UpgradeProfiles=new Dictionary<string,float[]>
        {
            {"shuttle_cherub",new float[]{1.35f,1.5f,2f,2f,3.6f}},
            {"shuttle_eidelon",new float[]{1.2f,1.25f,1.75f,1.75f,2.5f}},
            {"shuttle_valkyrie",new float[]{1.5f,1.35f,1.5f,2f,2f}},
            {"shuttle_takara",new float[]{1.15f,1.3f,2.5f,1.5f,2.5f}},
            {"shuttle_argo",new float[]{1.25f,1.4f,1.75f,1.5f,2.22f}},
            {"corvette_meerkat",new float[]{1.4f,1.2f,1.6f,2.4f,2.5f}},
            {"corvette_osiris",new float[]{1.25f,1.65f,2f,2f,2.2f}},
            {"corvette_antilles",new float[]{1.2f,1.3f,2.4f,1.6f,3f}},
            {"corvette_swift",new float[]{1.45f,1.4f,1.6f,2f,2.6f}},
            {"frigate_pilum",new float[]{1.2f,1.3f,2.1f,1.7f,2.4f}},
            {"cruiser_odyssey",new float[]{1.3f,1.7f,1.8f,2.5f,3f}},
            {"transport_zeppelin",new float[]{1.25f,1.5f,1.5f,1.6f,2.2f}},
            {"transport_mule",new float[]{1.3f,1.3f,1.8f,1.5f,3f}},
            {"transport_pellion",new float[]{1.4f,1.4f,1.6f,2f,2.5f}},
            {"transport_patrician",new float[]{1.15f,1.25f,2.2f,1.5f,2.45f}},
            {"freighter_startrotter",new float[]{1.3f,1.5f,1.6f,2f,2.3f}},
            {"freighter_providence",new float[]{1.15f,1.35f,2f,1.5f,2f}},
            {"frigate_goshawk",new float[]{1.2f,1.25f,2.4f,1.8f,3.2f}},
            {"frigate_viceroy",new float[]{1.4f,1.4f,1.8f,2.4f,3.5f}},
            {"frigate_falcon",new float[]{1.4f,1.45f,1.7f,2.3f,3.5f}},
            {"frigate_bowhead",new float[]{1.15f,1.25f,2.5f,1.6f,3f}},
            {"frigate_havoc",new float[]{1.3f,1.35f,2f,2f,4f}},
            {"cruiser_carrack",new float[]{1.25f,1.4f,2f,2f,3.5f}},
            {"cruiser_calliope",new float[]{1.4f,1.55f,1.75f,2.5f,3f}},
            {"cruiser_nebula",new float[]{1.2f,1.3f,2.2f,3f,3.2f}},
            {"cruiser_imperium",new float[]{1.2f,1.25f,2.4f,1.8f,3.8f}},
            {"battlecruiser_spartan",new float[]{1.35f,1.4f,1.9f,2.2f,3.5f}},
            {"battlecruiser_hammerhead",new float[]{1.2f,1.3f,2.3f,1.7f,3.2f}},
            {"battleship_vanguard",new float[]{1.25f,1.45f,2.1f,2f,3.6f}},
            {"battleship_valiant",new float[]{1.3f,1.4f,2f,2.4f,3.2f}},
            {"battleship_dreadnought",new float[]{1.15f,1.25f,2.5f,1.8f,3.5f}},
        };
        private static float[] UpgradeProfile(ShipDefinition d)
        {
            string id=d.id.EndsWith("_unicom",StringComparison.Ordinal)?d.id.Substring(0,d.id.Length-7):d.id;
            if(UpgradeProfiles.TryGetValue(id,out var p))return p;
            switch(d.shipType)
            {
                case "transport":case "freighter":return new[]{1.2f,1.35f,1.8f,1.6f,2.5f};
                case "merchant":return new[]{1.3f,1.4f,1.8f,2f,2.7f};
                case "shuttle":return new[]{1.3f,1.4f,2f,2f,3f};
                default:return new[]{1.25f,1.35f,2f,2f,3.5f};
            }
        }
        private int upgradeCategory,upgradeQuantity=1;
        private static int UpgradeLimit(ShipDefinition factory,int i)
        {
            float cap=UpgradeProfile(factory)[i];
            return i==4?Mathf.Max(0,Mathf.RoundToInt(factory.cargoCapacity*cap)-Mathf.FloorToInt(factory.cargoCapacity)):Mathf.Max(0,Mathf.CeilToInt((cap-1f)*100f-0.001f));
        }
        private static float UpgradeFactor(ShipDefinition factory,int i,int steps)
        {
            int limit=UpgradeLimit(factory,i);
            return limit==0?1f:Mathf.Lerp(1f,UpgradeProfile(factory)[i],Mathf.Clamp01((float)steps/limit));
        }
        private long UpgradeCost(ShipDefinition factory,int i,int start,int quantity)
        {
            int limit=UpgradeLimit(factory,i);
            double value=BaseShipValue(factory);
            // Cargo costs per hold; other systems per percentage point of factory performance.
            double unit=i==4?Math.Max(5,value/Math.Max(1,factory.cargoCapacity)*.12):value*.006;
            long total=0;
            for(int j=0;j<quantity&&start+j<limit;j++)
            {
                double progress=(double)(start+j)/Math.Max(1,limit);
                total+=Math.Max(1,(long)Math.Ceiling(unit*(1+2*progress*progress)));
            }
            return total;
        }
        private void ApplyPurchasedUpgrades(ShipDefinition d,ShipDefinition f)
        {
            float sub=UpgradeFactor(f,0,d.upgradeSteps[0]),rd=UpgradeFactor(f,1,d.upgradeSteps[1]),sh=UpgradeFactor(f,2,d.upgradeSteps[2]);
            d.sublightUpgradeFactor=sub;
            d.maxSpeed=f.maxSpeed*sub;
            d.forwardThrust=f.forwardThrust*sub;d.reverseThrust=f.reverseThrust*sub;d.lateralThrust=f.lateralThrust*sub;
            d.assistedBrakingThrust=f.assistedBrakingThrust*sub;d.brakingThrust=f.brakingThrust*sub;
            d.angularAcceleration=f.angularAcceleration*sub;d.angularBraking=f.angularBraking*sub;d.maxTurnRate=f.maxTurnRate*sub;
            d.rdInSystemSpeed=f.rdInSystemSpeed*rd;
            // Keep independent drives independent: interstellar absolute speed is factory speed times RD factor.
            d.rdInterstellarMultiplier=f.maxSpeed*f.rdInterstellarMultiplier*rd/d.maxSpeed;
            d.rdSpoolTime=f.rdSpoolTime/rd;d.rdCooldown=f.rdCooldown/rd;
            d.shields=f.shields*sh;d.shieldRegenRate=f.shieldRegenRate*sh;
            d.sensorRange=f.sensorRange*UpgradeFactor(f,3,d.upgradeSteps[3]);
            d.cargoCapacity=f.cargoCapacity+d.upgradeSteps[4];
            ApplyShipDefinition(d);
        }
        private static string UpgradeReadout(ShipDefinition f,int i,int steps)
        {
            float k=UpgradeFactor(f,i,steps);
            switch(i)
            {
                case 0:return (f.maxSpeed*k).ToString("0.0")+" SU/s | turn "+(f.maxTurnRate*k).ToString("0")+" deg/s";
                case 1:return (f.rdInSystemSpeed*k).ToString("0")+" / "+(f.maxSpeed*f.rdInterstellarMultiplier*k).ToString("0")+" SU/s | "+(f.rdSpoolTime/k).ToString("0.0")+"s spool";
                case 2:return (f.shields*k).ToString("0.0")+" HP | "+(f.shieldRegenRate*k).ToString("0.0")+" HP/s";
                case 3:return (f.sensorRange*k).ToString("N0")+" SU";
                default:return (f.cargoCapacity+steps).ToString("0")+" units";
            }
        }
        private void DrawShipUpgrades(Rect rect)
        {
            var d=activeShipDefinition;if(d==null)return;
            var f=ShipDefinition.Resolve(d.id);
            GUI.Label(new Rect(rect.x,rect.y,rect.width,22),"Available Credits: "+AvailablePurchaseCredits.ToString("N0")+" ₵");
            DrawPaymentSourceSelector(new Rect(rect.x,rect.y,rect.width,22));
            float w=rect.width/5f;
            for(int i=0;i<5;i++)if(GUI.Toggle(new Rect(rect.x+i*w,rect.y+25,w-2,28),upgradeCategory==i,UpgradeNames[i],"Button")&&upgradeCategory!=i){upgradeCategory=i;upgradeQuantity=1;}
            if(!StationOffersUpgrade(dockedStation,upgradeCategory)){GUI.Label(new Rect(rect.x,rect.y+62,rect.width,24),"This upgrade is not offered here.");return;}
            int c=upgradeCategory, current=d.upgradeSteps[c],limit=UpgradeLimit(f,c),remaining=limit-current;
            float y=rect.y+62;
            GUI.Label(new Rect(rect.x,y,rect.width,24),"Factory: "+UpgradeReadout(f,c,0));y+=25;
            GUI.Label(new Rect(rect.x,y,rect.width,24),"Current: "+UpgradeReadout(f,c,current));y+=25;
            GUI.Label(new Rect(rect.x,y,rect.width,24),"Maximum: "+UpgradeReadout(f,c,limit));y+=30;
            if(remaining<=0){GUI.Label(new Rect(rect.x,y,rect.width,24),"Maximum performance reached.");return;}
            upgradeQuantity=Mathf.Clamp(upgradeQuantity,1,remaining);
            if(remaining>1)upgradeQuantity=Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(rect.x,y,rect.width,20),upgradeQuantity,1,remaining));
            y+=22;
            GUI.Label(new Rect(rect.x,y,rect.width,24),"Purchase: +"+upgradeQuantity+(c==4?" holds":" performance increments"));y+=24;
            GUI.Label(new Rect(rect.x,y,rect.width,24),"Result: "+UpgradeReadout(f,c,current+upgradeQuantity));y+=24;
            long cost=freeStuff?0:UpgradeCost(f,c,current,upgradeQuantity);
            GUI.Label(new Rect(rect.x,y,rect.width,24),"Cost: "+cost.ToString("N0")+" ₵");y+=22;
            GUI.Label(new Rect(rect.x,y,rect.width,24),PaymentSource(cost));y+=25;
            bool old=GUI.enabled;GUI.enabled=old&&StationOffersUpgrade(dockedStation,c)&&cost<=AvailablePurchaseCredits;
            if(GUI.Button(new Rect(rect.x,y,rect.width,30),"PURCHASE UPGRADE")&&StationOffersUpgrade(dockedStation,c)&&cost<=AvailablePurchaseCredits&&upgradeQuantity<=remaining)
            {
                if(!TrySpendCredits(cost,EarningsKind.Upgrades)){GUI.enabled=old;return;}d.upgradeInvestment+=cost;d.upgradeSteps[c]+=upgradeQuantity;
                ApplyPurchasedUpgrades(d,f);
                Log(ShipLog.Category.Commerce,UpgradeNames[c]+" upgraded for "+cost.ToString("N0")+" ₵.");
                upgradeQuantity=1;
            }
            GUI.enabled=old;
        }
    }
}
