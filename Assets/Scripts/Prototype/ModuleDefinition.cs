using System;
using System.Linq;
using UnityEngine;
namespace UniCom.Prototype
{
    [Serializable] public sealed class ModuleDefinition
    {
        public string id,name,stationType,description;
        public int slots,price,minColony;
        // Never sold or installed: it only exists built into a hull (#80).
        public bool builtInOnly;
        // Special modules fit only the hulls that list them in their ship file; all others fit any hull
        // with enough slots. profileLabel names the "Can Use ..." line on the ship info screens.
        public bool special;
        public string profileLabel;
        private static ModuleDefinition[] catalogue;
        public static ModuleDefinition[] Catalogue => catalogue ?? (catalogue=Resources.LoadAll<TextAsset>("ModuleDefs/Modules").Select(a=>JsonUtility.FromJson<ModuleDefinition>(a.text)).OrderBy(m=>m.slots).ThenBy(m=>m.name).ToArray());
        public bool Compatible(ShipDefinition d)=>
            !builtInOnly&&d.auxiliarySlots>=slots&&(!special||d.CanUseSpecial(id));
    }
}
