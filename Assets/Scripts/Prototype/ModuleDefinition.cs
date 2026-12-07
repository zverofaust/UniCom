using System;
using System.Linq;
using UnityEngine;
namespace UniCom.Prototype
{
    [Serializable] public sealed class ModuleDefinition
    {
        public string id,name,stationType,description;
        public int slots,price,minColony;
        public string[] compatibleClasses;
        // Never sold or installed: it only exists built into a hull (#80).
        public bool builtInOnly;
        [Serializable] private sealed class HullEntry { public string id; public int slots; }
        [Serializable] private sealed class HullList { public HullEntry[] entries; }
        private static HullList hulls;
        private static ModuleDefinition[] catalogue;
        public static ModuleDefinition[] Catalogue => catalogue ?? (catalogue=Resources.LoadAll<TextAsset>("ModuleDefs/Modules").Select(a=>JsonUtility.FromJson<ModuleDefinition>(a.text)).OrderBy(m=>m.slots).ThenBy(m=>m.name).ToArray());
        public static int SlotsFor(string id)
        {
            if(hulls==null){var a=Resources.Load<TextAsset>("ModuleDefs/hull_slots");if(a!=null)hulls=JsonUtility.FromJson<HullList>(a.text);}
            return hulls?.entries?.FirstOrDefault(e=>e.id==id)?.slots ?? 0;
        }
        public bool Compatible(ShipDefinition d)
        {
            string key=d.id.EndsWith("_unicom",StringComparison.Ordinal)?d.id.Substring(0,d.id.Length-7):d.id;
            // An empty compatibleClasses list means any hull with enough slots (#80).
            if(builtInOnly)return false;
            if(id=="transwarp"&&d.shipType=="freighter")return key=="freighter_hanuman"&&d.auxiliarySlots>=slots;
            if(id=="transwarp"&&(d.shipType=="shuttle"||d.shipType=="corvette"||d.shipType=="transport"))return false;
            if(key=="frigate_orthos"&&id=="transwarp")return d.auxiliarySlots>=slots;
            return d.auxiliarySlots>=slots&&(compatibleClasses==null||compatibleClasses.Length==0||Array.IndexOf(compatibleClasses,key)>=0);
        }
    }
}
