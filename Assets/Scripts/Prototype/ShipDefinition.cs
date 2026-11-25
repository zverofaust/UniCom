using System;
using UnityEngine;

namespace UniCom.Prototype
{
    // Mutable defaults are copied, then overwritten only by explicitly present JSON fields.
    [Serializable]
    public sealed class ShipDefinition
    {
        public string id = "shuttle_axiom";
        public string shipType = "shuttle";
        public string displayName = "Axiom";
        public string sprite = "ship_shuttle_axiom";
        public float mass = 50f;
        public float cargoMass = 0f;
        public float hull = 100f;
        public float armour = 25f;
        public float shields = 50f;
        public float shieldRegenRate = 5f;
        public float shieldRegenDelay = 4f;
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
        public float CurrentMass => Mathf.Max(0.1f, mass + cargoMass);

        public static ShipDefinition Resolve(string id)
        {
            // Global -> type -> class. JsonUtility.FromJsonOverwrite leaves omitted fields untouched.
            var def = new ShipDefinition();
            var global = Resources.Load<TextAsset>("ShipDefs/defaults");
            if (global != null) JsonUtility.FromJsonOverwrite(global.text, def);
            string[] parts = id.Split('_');
            string type = parts.Length > 1 ? parts[0] : "shuttle";
            var typeAsset = Resources.Load<TextAsset>("ShipDefs/types/" + type);
            if (typeAsset != null) JsonUtility.FromJsonOverwrite(typeAsset.text, def);
            var classAsset = Resources.Load<TextAsset>("ShipDefs/classes/" + id);
            if (classAsset != null) JsonUtility.FromJsonOverwrite(classAsset.text, def);
            def.id = id;
            // Legacy asset ID stays dreadnought_dreadnought; the role is Battleship.
            def.shipType = type == "dreadnought" ? "battleship" : type;
            if (classAsset == null) def.displayName = parts.Length > 1 ? ToTitle(id.Substring(type.Length + 1)) : ToTitle(id);
            def.sprite = "ship_" + id;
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
