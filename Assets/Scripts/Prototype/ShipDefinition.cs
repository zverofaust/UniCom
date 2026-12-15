using System;
using System.Collections.Generic;
using System.Linq;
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
        // Map icon id in MapIcons/icons.json (#83). Set in the ship type file, or in a ship's own file
        // to differ from its type. Empty uses the default icon.
        public string mapIcon = "";
        public float mass = 50f;
        public float hull = 100f;
        public float shields = 50f;
        public float shieldRegenRate = 5f;
        public float shieldRegenDelay = 5f;
        public float sensorRange = 10000f;
        public float rdInSystemSpeed = 350f;
        public float rdSpoolTime = 3.75f;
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
        // Modules the hull is built with (#74). They always sit in the first slots and cannot be uninstalled;
        // a fresh Resolve starts with them, so they never carry over to another ship.
        public string[] builtInModules = new string[0];
        // Special modules this hull may use, such as the Cloaking Device. Set in the ship's own file.
        public string[] specialModules = new string[0];
        public bool CanUseSpecial(string moduleId)=>IsBuiltInModule(moduleId)||specialModules!=null&&Array.IndexOf(specialModules,moduleId)>=0;
        public long moduleInvestment;
        public bool IsBuiltInModule(string moduleId)=>builtInModules!=null&&Array.IndexOf(builtInModules,moduleId)>=0;
        // Used after loading a save: puts the built-in modules back and drops modules that no longer exist
        // or no longer fit this hull (for example Boarding Pods, or the Dreadnought's Interdictor Generator).
        public void NormalizeInstalledModules()
        {
            var catalogue=ModuleDefinition.Catalogue;
            var result=new List<string>();int used=0;
            foreach(string id in builtInModules){var m=catalogue.FirstOrDefault(a=>a.id==id);if(m==null||result.Contains(id))continue;result.Add(id);used+=m.slots;}
            bool dropped=false;long paid=0;
            foreach(string id in installedModules??new string[0])
            {
                if(result.Contains(id))continue;
                var m=catalogue.FirstOrDefault(a=>a.id==id);
                if(m==null||!m.Compatible(this)||used+m.slots>auxiliarySlots){dropped=true;continue;}
                result.Add(id);used+=m.slots;paid+=m.price;
            }
            installedModules=result.ToArray();
            if(dropped)moduleInvestment=Math.Min(moduleInvestment,paid);
        }
        public int fireControlCapacity=-1;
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
        public int FireControlCapacity=>fireControlCapacity>=0?fireControlCapacity:Mathf.CeilToInt((hull+shields)/(.875f*12f));
        public bool unicomVariant;
        // Where the hull is sold and who may buy it (#91), set in the ship's own file.
        // sale: "" = ordinary shipyards; "unity" = Unity Stardock only; "pirate" = Pirate Havens and Freeports
        // only; "never" = not for sale. Hulls named "_unicom" are NPC only unless their own file says "unity".
        // saleStanding: the least Standing needed at Unity Stardock, or the most allowed at a Pirate Haven
        // or Freeport (-3 means -3 or lower). saleSanction: the Commonwealth Sanction is also needed.
        public string sale = "";
        public float saleStanding = 0f;
        public bool saleSanction;
        public bool StandingMeetsSale(float standing)
        {
            if(sale=="unity")return standing>=saleStanding-.0001f;
            if(sale=="pirate")return standing<=saleStanding+.0001f;
            return true;
        }
        public string specializedCargo = "";
        // Instance-only upgrade progress; fresh Resolve always returns factory specifications.
        public int[] upgradeSteps = new int[5];
        public long upgradeInvestment;
        public float sublightUpgradeFactor=1f;
        public float CurrentMass => Mathf.Max(0.1f, mass);

        public static ShipDefinition Resolve(string id)
        {
            // Global -> type -> ship file -> UniCom variant file. JsonUtility.FromJsonOverwrite leaves omitted fields untouched.
            if(id=="cutter_osiris")id="corvette_osiris";
            // The Vanguard was a Battlecruiser before #26; older saves still name it that way.
            if(id=="battlecruiser_vanguard")id="battleship_vanguard";
            if(id=="transport_Herakles")id="transport_herakles";
            // The Bulwark was renamed Goshawk (#82); older saves still use the old name.
            if(id=="frigate_bulwark")id="frigate_goshawk";
            if(id=="lifepod")return new ShipDefinition{id="lifepod",displayName="Lifepod",shipType="lifepod",mapIcon="lifepod",sprite=ShipCatalogue.ImageNameOf("lifepod"),mass=10,hull=1,shields=0,cargoCapacity=0,auxiliarySlots=0,fireControlCapacity=0,visualLength=1.8f};
            var def = new ShipDefinition();
            var global = Resources.Load<TextAsset>("ShipDefs/defaults");
            if (global != null) JsonUtility.FromJsonOverwrite(global.text, def);
            bool unicom=ShipCatalogue.IsUniCom(id);
            string ownText=ShipCatalogue.Text(id);
            var own=ShipCatalogue.HeaderOf(ownText);
            // A variant file names its base ship and holds only what differs from it.
            bool variant=own!=null&&!string.IsNullOrEmpty(own.baseShip);
            string baseId=variant ? own.baseShip : own!=null ? id : ShipCatalogue.WithoutUniCom(id);
            string baseText=baseId==id ? ownText : ShipCatalogue.Text(baseId);
            var baseHeader=ShipCatalogue.HeaderOf(baseText);
            string[] parts = baseId.Split('_');
            string type = parts.Length > 1 ? parts[0] : "shuttle";
            if(!string.IsNullOrEmpty(baseHeader?.shipType))type=baseHeader.shipType;
            if(!string.IsNullOrEmpty(own?.shipType))type=own.shipType;
            // Type-level baseline; authored type/class JSON can override these
            // values for specialist courier, interceptor or capital hulls.
            switch(type)
            {
                case "shuttle": def.rdSpoolTime=3.75f;break;
                case "corvette": def.rdSpoolTime=4.125f;break;
                case "frigate": def.rdSpoolTime=4.5f;break;
                case "cruiser": def.rdSpoolTime=4.875f;break;
                case "battlecruiser": def.rdSpoolTime=5.25f;break;
                case "battleship": case "dreadnought": def.rdSpoolTime=6f;break;
                case "transport": def.rdSpoolTime=4.875f;break;
                case "freighter": def.rdSpoolTime=5.625f;break;
            }
            var typeAsset = Resources.Load<TextAsset>("ShipDefs/types/" + type);
            if (typeAsset != null) JsonUtility.FromJsonOverwrite(typeAsset.text, def);
            if (baseText != null) JsonUtility.FromJsonOverwrite(baseText, def);
            if (variant) JsonUtility.FromJsonOverwrite(ownText, def);
            def.id = id;
            def.installedModules = (string[])def.builtInModules.Clone();
            // A legacy "dreadnought" ID prefix still means the Battleship role.
            def.shipType = type == "dreadnought" ? "battleship" : type;
            if (baseText == null) def.displayName = parts.Length > 1 ? ToTitle(baseId.Substring(type.Length + 1)) : ToTitle(id);
            def.sprite = ShipCatalogue.ImageNameOf(id);
            def.unicomVariant=unicom;
            if(def.cargoCapacity<=0f)
            {
                switch(def.shipType)
                {
                    case "shuttle": def.cargoCapacity=25;break;
                    case "cutter": def.cargoCapacity=40;break;
                    case "merchant": def.cargoCapacity=100;break;
                    case "transport": def.cargoCapacity=250;break;
                    case "freighter": def.cargoCapacity=1500;break;
                    case "corvette": def.cargoCapacity=60;break;
                    case "frigate": def.cargoCapacity=80;break;
                    case "cruiser": def.cargoCapacity=120;break;
                    case "battlecruiser": def.cargoCapacity=160;break;
                    case "battleship": def.cargoCapacity=200;break;
                    default: def.cargoCapacity=25;break;
                }
            }
            // Pixel dimensions are the authored relative hull scale. Cherub anchors the world scale.
            var sprite=Resources.Load<Sprite>("Ships/"+def.sprite);
            var reference=Resources.Load<Sprite>("Ships/ship_shuttle_cherub");
            if(sprite!=null && reference!=null && reference.rect.height>0f)
                def.visualLength=5f*sprite.rect.height/reference.rect.height;
            // Provisional maximum-improvement profile until the upgrade system is implemented.
            if(unicom)
            {
                def.hull*=1.5f;def.shields*=1.5f;
                if(def.fireControlCapacity>=0)def.fireControlCapacity=Mathf.RoundToInt(def.fireControlCapacity*1.25f);
                def.shieldRegenRate*=1.5f;def.shieldRegenDelay*=.75f;
                def.forwardThrust*=1.5f;def.reverseThrust*=1.5f;def.lateralThrust*=1.5f;
                def.assistedBrakingThrust*=1.5f;def.brakingThrust*=1.5f;
                def.maxSpeed*=1.25f;def.angularAcceleration*=1.5f;def.maxTurnRate*=1.25f;def.angularBraking*=1.5f;
                def.sensorRange*=1.5f;def.rdSpoolTime*=.6f;def.rdCooldown*=.6f;
            }
            // Minimum Fire Control by hull type, for classes that do not author their own value.
            int minimumFireControl=20;
            switch(def.shipType)
            {
                case "shuttle":minimumFireControl=10;break;
                case "cutter":minimumFireControl=30;break;
                case "merchant":minimumFireControl=20;break;
                case "transport":minimumFireControl=25;break;
                case "freighter":minimumFireControl=30;break;
                case "corvette":minimumFireControl=100;break;
                case "frigate":minimumFireControl=150;break;
                case "cruiser":minimumFireControl=250;break;
                case "battlecruiser":minimumFireControl=350;break;
                case "battleship":minimumFireControl=500;break;
            }
            if(def.fireControlCapacity<0)def.fireControlCapacity=Mathf.Max(minimumFireControl,def.FireControlCapacity);
            def.shieldRegenDelay=Mathf.Max(5f,def.shieldRegenDelay);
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
