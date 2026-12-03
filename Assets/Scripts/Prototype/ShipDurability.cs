using UnityEngine;

namespace UniCom.Prototype
{
    /// <summary>Mutable defence state for a ship instance. ShipDef values are maxima.</summary>
    public sealed class ShipDurability : MonoBehaviour
    {
        private ShipDefinition definition;
        private float lastShieldHitTime = float.NegativeInfinity;

        private float regenerationMultiplier=1f;
        public float RegenerationMultiplier { get=>regenerationMultiplier; set { regenerationMultiplier=value;if(value<=0)Shields=0; } }
        public float ShieldDamageMultiplier=1f;
        public bool Invincible { get; set; }
        public float Hull { get; private set; }
        public float Shields { get; private set; }
        public float MaxHull => definition != null ? definition.hull : 0f;
        public float MaxShields => definition != null ? definition.shields : 0f;
        public bool IsDestroyed => definition != null && Hull <= 0f;

        public void Initialize(ShipDefinition shipDef)
        {
            definition = shipDef;
            Hull = Mathf.Max(0f, shipDef.hull);
            Shields = RegenerationMultiplier<=0?0:Mathf.Max(0f, shipDef.shields);
            lastShieldHitTime = float.NegativeInfinity;
        }

        // Used when resuming a saved ship. Call Initialize first.
        public void Restore(float hull,float shields)
        {
            Hull=Mathf.Clamp(hull,0f,MaxHull);
            Shields=RegenerationMultiplier<=0?0f:Mathf.Clamp(shields,0f,MaxShields);
        }

        public float ShieldRechargeRate=>definition==null?0f:Mathf.Max(0f,definition.shieldRegenRate*RegenerationMultiplier);
        public float ShieldRechargeDelayRemaining=>definition==null?0f:Mathf.Max(0f,definition.shieldRegenDelay-(Time.time-lastShieldHitTime));
        private void Update()
        {
            if(RegenerationMultiplier<=0){Shields=0;return;}
            if (definition == null || IsDestroyed || Shields >= MaxShields || ShieldRechargeDelayRemaining>0f) return;

            Shields = Mathf.Min(MaxShields,
                Shields + ShieldRechargeRate * Time.deltaTime);
        }

        /// <summary>Apply penetrating damage to shields, then hull.</summary>
        public void ApplyDamage(float amount) => ApplyDamage(amount, transform.forward);
        public void ApplyDamage(float amount, Vector3 incomingDirection)
        {
            if (Invincible || definition == null || definition.id=="lifepod" || amount <= 0f || IsDestroyed) return;
            // Any incoming hit postpones shield regeneration, even after collapse.
            lastShieldHitTime = Time.time;
            float remaining = amount;
            if (Shields > 0f)
            {
                float multiplier=Mathf.Max(.01f,ShieldDamageMultiplier);
                float absorbed = Mathf.Min(Shields, remaining*multiplier);
                Shields -= absorbed;
                var visual=GetComponent<ShieldFieldVisual>();
                if(visual!=null)visual.Flash(incomingDirection);
                remaining = Mathf.Max(0f,remaining-absorbed/multiplier);
                lastShieldHitTime = Time.time;
            }
            if (remaining > 0f) Hull = Mathf.Max(0f, Hull - remaining);
        }

        public void ApplyHullDamage(float amount){if(!Invincible&&definition!=null&&definition.id!="lifepod"&&!IsDestroyed&&amount>0)Hull=Mathf.Max(0,Hull-amount);}
        public void RepairHull(float amount)
        {
            if (definition == null || amount <= 0f) return;
            Hull = Mathf.Min(MaxHull, Hull + amount);
        }

    }
}
