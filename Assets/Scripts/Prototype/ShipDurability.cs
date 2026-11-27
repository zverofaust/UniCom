using UnityEngine;

namespace UniCom.Prototype
{
    /// <summary>Mutable defence state for a ship instance. ShipDef values are maxima.</summary>
    public sealed class ShipDurability : MonoBehaviour
    {
        private ShipDefinition definition;
        private float lastShieldHitTime = float.NegativeInfinity;

        public float Hull { get; private set; }
        public float Armour { get; private set; }
        public float Shields { get; private set; }
        public float MaxHull => definition != null ? definition.hull : 0f;
        public float MaxArmour => definition != null ? definition.armour : 0f;
        public float MaxShields => definition != null ? definition.shields : 0f;
        public bool IsDestroyed => definition != null && Hull <= 0f;

        public void Initialize(ShipDefinition shipDef)
        {
            definition = shipDef;
            Hull = Mathf.Max(0f, shipDef.hull);
            Armour = Mathf.Max(0f, shipDef.armour);
            Shields = Mathf.Max(0f, shipDef.shields);
            lastShieldHitTime = float.NegativeInfinity;
        }

        private void Update()
        {
            if (definition == null || IsDestroyed || Shields >= MaxShields) return;
            if (Time.time - lastShieldHitTime < Mathf.Max(5f, definition.shieldRegenDelay)) return;
            Shields = Mathf.Min(MaxShields,
                Shields + Mathf.Max(0f, definition.shieldRegenRate) * Time.deltaTime);
        }

        /// <summary>Simple shield -> armour -> hull damage order; resistances are future work.</summary>
        public System.Func<float,float> DefensiveAbsorption;
        public void ApplyDamage(float amount) => ApplyDamage(amount, transform.forward);
        public void ApplyDamage(float amount, Vector3 incomingDirection)
        {
            if (definition == null || amount <= 0f || IsDestroyed) return;
            // Any incoming hit postpones shield regeneration, even after collapse.
            lastShieldHitTime = Time.time;
            float remaining = amount;
            if (Shields > 0f)
            {
                float absorbed = Mathf.Min(Shields, remaining);
                Shields -= absorbed;
                var visual=GetComponent<ShieldFieldVisual>();
                if(visual!=null)visual.Flash(incomingDirection);
                remaining -= absorbed;
                lastShieldHitTime = Time.time;
            }
            if (remaining > 0f && DefensiveAbsorption != null) remaining = Mathf.Clamp(DefensiveAbsorption(remaining),0f,remaining);
            if (remaining > 0f && Armour > 0f)
            {
                float absorbed = Mathf.Min(Armour, remaining);
                Armour -= absorbed;
                remaining -= absorbed;
            }
            if (remaining > 0f) Hull = Mathf.Max(0f, Hull - remaining);
        }

        public void RepairHull(float amount)
        {
            if (definition == null || amount <= 0f) return;
            Hull = Mathf.Min(MaxHull, Hull + amount);
        }

        public void RepairArmour(float amount)
        {
            if (definition == null || amount <= 0f) return;
            Armour = Mathf.Min(MaxArmour, Armour + amount);
        }
    }
}
