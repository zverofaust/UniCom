using System;
using UnityEngine;

namespace UniCom.Prototype
{
    // Mutable defaults are copied, then overwritten only by explicitly present JSON fields.
    [Serializable]
    public sealed class ShipDefinition
    {
        public string id = "shuttle_cherub";
        public string shipType = "shuttle";
        public string displayName = "Cherub";
        public string sprite = "ship_shuttle_cherub";
        public float mass = 50f;
        public float cargoMass = 0f;
        public float hull = 100f;
        public float shields = 50f;
        public float shieldRegenRate = 5f;
        public float shieldRegenDelay = 5f;
        public float sensorRange = 10000f;
        public float rdInSystemSpeed = 350f;
        public float rdInterstellarMultiplier = 25f;
        public float rdSpoolTime = 5f;
        public float rdCooldown = 10f;
        public float forwardThrust = 1100f;
        public float reverseThrust = 550f;
        public float lateralThrust = 550f;
        public float assistedBrakingThrust = 500f;
        public float brakingThrust = 1750f;
        public float maxSpeed = 45f;
        public float angularAcceleration = 260f;
        public float maxTurnRate = 135f;
        public float angularBraking = 360f;
        public float visualLength = 5f;
        public float cargoCapacity = 0f;
        public int auxiliarySlots = 0;
        public string[] installedModules = new string[0];
        public long moduleInvestment;
        public int maximumDrones = -1, droneControlCapacity = -1, defensiveDroneCapacity = -1;
        public int ordnanceCapacity=-1, fireControlCapacity=-1;
        public float offensiveEfficiency=1f, defensiveEfficiency=1f;
        public int OrdnanceCapacity=>ordnanceCapacity>=0?ordnanceCapacity:Mathf.Max(2*Mathf.Max(0,maximumDrones),10*Mathf.CeilToInt((hull+shields)*2f/.875f/10f));
        public float FireControlRange
        {
            get
            {
                switch(shipType)
                {
                    case "cutter":return 110f;
                    case "corvette":return 120f;
                    case "frigate":return 140f;
                    case "cruiser":return 160f;
                    case "battlecruiser":return 170f;
                    case "battleship":return 180f;
                    default:return 100f;
                }
            }
        }
        public int FireControlCapacity=>fireControlCapacity>=0?fireControlCapacity:Mathf.Max(droneControlCapacity,Mathf.CeilToInt((hull+shields)/(.875f*12f)));
        public bool unicomVariant;
        public string specializedCargo = "";
        // Instance-only upgrade progress; fresh Resolve always returns factory specifications.
        public int[] upgradeSteps = new int[5];
        public long upgradeInvestment;
        public float sublightUpgradeFactor=1f;
        public float CurrentMass => Mathf.Max(0.1f, mass + cargoMass);

        public static ShipDefinition Resolve(string id)
        {
            // Global -> type -> class. JsonUtility.FromJsonOverwrite leaves omitted fields untouched.
            if(id=="cutter_osiris")id="corvette_osiris";
            if(id=="transport_Herakles")id="transport_herakles";
            if(id=="lifepod")return new ShipDefinition{id="lifepod",displayName="Lifepod",shipType="lifepod",sprite="ship_lifepod",mass=10,hull=1,shields=0,cargoCapacity=0,auxiliarySlots=0,ordnanceCapacity=0,fireControlCapacity=0,visualLength=1.8f};
            var def = new ShipDefinition();
            var global = Resources.Load<TextAsset>("ShipDefs/defaults");
            if (global != null) JsonUtility.FromJsonOverwrite(global.text, def);
            bool unicom=id.EndsWith("_unicom",StringComparison.Ordinal);
            string baseId=unicom ? id.Substring(0,id.Length-7) : id;
            string[] parts = baseId.Split('_');
            string type = parts.Length > 1 ? parts[0] : "shuttle";
            // Type-level baseline; authored type/class JSON can override these
            // values for specialist courier, interceptor or capital hulls.
            switch(type)
            {
                case "shuttle": def.rdSpoolTime=5f;break;
                case "corvette": def.rdSpoolTime=5.5f;break;
                case "frigate": def.rdSpoolTime=6f;break;
                case "cruiser": def.rdSpoolTime=6.5f;break;
                case "battlecruiser": def.rdSpoolTime=7f;break;
                case "battleship": case "dreadnought": def.rdSpoolTime=8f;break;
                case "transport": def.rdSpoolTime=6.5f;break;
                case "freighter": def.rdSpoolTime=7.5f;break;
            }
            var typeAsset = Resources.Load<TextAsset>("ShipDefs/types/" + type);
            if (typeAsset != null) JsonUtility.FromJsonOverwrite(typeAsset.text, def);
            var classAsset = Resources.Load<TextAsset>("ShipDefs/classes/" + baseId);
            if (classAsset != null) JsonUtility.FromJsonOverwrite(classAsset.text, def);
            def.id = id;
            def.auxiliarySlots = ModuleDefinition.SlotsFor(baseId);
            // Legacy asset ID stays dreadnought_dreadnought; the role is Battleship.
            def.shipType = type == "dreadnought" ? "battleship" : type;
            if (classAsset == null) def.displayName = parts.Length > 1 ? ToTitle(baseId.Substring(type.Length + 1)) : ToTitle(id);
            def.sprite = id=="transport_herakles"?"ship_transport_Herakles":"ship_" + id;
            def.unicomVariant=unicom;
            if(def.cargoCapacity<=0f)
            {
                switch(def.shipType)
                {
                    case "shuttle": def.cargoCapacity=25;break;
                    case "cutter": def.cargoCapacity=40;break;
                    case "merchant": def.cargoCapacity=100;break;
                    case "transport": def.cargoCapacity=250;break;
                    case "freighter": def.cargoCapacity=500;break;
                    case "corvette": def.cargoCapacity=60;break;
                    case "frigate": def.cargoCapacity=80;break;
                    case "cruiser": def.cargoCapacity=120;break;
                    case "battlecruiser": def.cargoCapacity=160;break;
                    case "battleship": def.cargoCapacity=200;break;
                    default: def.cargoCapacity=25;break;
                }
            }
            if(baseId=="transport_zeppelin")def.specializedCargo="Volatiles";
            if(baseId=="freighter_startrotter")def.specializedCargo="Passengers";
            // Pixel dimensions are the authored relative hull scale. Cherub anchors the world scale.
            var sprite=Resources.Load<Sprite>("Ships/"+def.sprite);
            var reference=Resources.Load<Sprite>("Ships/ship_shuttle_cherub");
            if(sprite!=null && reference!=null && reference.rect.height>0f)
                def.visualLength=5f*sprite.rect.height/reference.rect.height;
            // Provisional maximum-improvement profile until the upgrade system is implemented.
            if(unicom)
            {
                def.hull*=1.5f;def.shields*=1.5f;
                if(def.ordnanceCapacity>=0)def.ordnanceCapacity=Mathf.RoundToInt(def.ordnanceCapacity*1.5f);
                if(def.fireControlCapacity>=0)def.fireControlCapacity=Mathf.RoundToInt(def.fireControlCapacity*1.25f);
                def.shieldRegenRate*=1.5f;def.shieldRegenDelay*=.75f;
                def.forwardThrust*=1.5f;def.reverseThrust*=1.5f;def.lateralThrust*=1.5f;
                def.assistedBrakingThrust*=1.5f;def.brakingThrust*=1.5f;
                def.maxSpeed*=1.25f;def.angularAcceleration*=1.5f;def.maxTurnRate*=1.25f;def.angularBraking*=1.5f;
                def.sensorRange*=1.5f;def.rdSpoolTime*=.6f;def.rdCooldown*=.6f;
            }
            int max=80, attack=20, defence=20;
            switch(def.shipType)
            {
                case "shuttle":max=30;attack=10;defence=10;break;
                case "cutter":max=80;attack=30;defence=20;break;
                case "merchant":max=150;attack=20;defence=50;break;
                case "transport":max=250;attack=25;defence=100;break;
                case "freighter":max=400;attack=30;defence=150;break;
                case "corvette":max=200;attack=100;defence=40;break;
                case "frigate":max=400;attack=150;defence=100;break;
                case "cruiser":max=800;attack=250;defence=200;break;
                case "battlecruiser":max=1200;attack=350;defence=300;break;
                case "battleship":max=2000;attack=500;defence=500;break;
            }
            if(def.maximumDrones<0)def.maximumDrones=max;
            if(def.droneControlCapacity<0)def.droneControlCapacity=attack;
            if(def.defensiveDroneCapacity<0)def.defensiveDroneCapacity=defence;
            def.shieldRegenDelay=Mathf.Max(5f,def.shieldRegenDelay);
            def.ordnanceCapacity=def.OrdnanceCapacity;
            def.fireControlCapacity=def.FireControlCapacity;
            return def;
        }

        private static string ToTitle(string value)
        {
            var words = value.Replace('_', ' ').Split(' ');
            for (int i = 0; i < words.Length; i++)
                if (words[i].Length > 0)
                    words[i] = char.ToUpperInvariant(words[i][0]) + words[i].Substring(1);
            return string.Join(" ", words);
        }
    }
}
