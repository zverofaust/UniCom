using System;
using System.Linq;
using UnityEngine;

namespace UniCom.Prototype
{
    /// <summary>Runtime sprite catalog and temporary ship/speed test UI.</summary>
    public sealed class ShipSpriteRuntime : MonoBehaviour
    {
        private SpaceMovementPrototype flight;
        private SpriteRenderer spriteRenderer;
        private Sprite[] sprites = Array.Empty<Sprite>();
        private int index;
        private ShipDefinition definition;
        private ShipDurability durability;

        public void Initialize(SpaceMovementPrototype owner, SpriteRenderer renderer)
        {
            flight = owner;
            durability = GetComponent<ShipDurability>();
            if (durability == null) durability = gameObject.AddComponent<ShipDurability>();
            spriteRenderer = renderer;
            sprites = Resources.LoadAll<Sprite>("Ships")
                .Where(s => s.name.StartsWith("ship_", StringComparison.Ordinal))
                .OrderBy(s => s.name, StringComparer.Ordinal).ToArray();
            int frankfurt = Array.FindIndex(sprites, s => s.name == "ship_shuttle_frankfurt");
            Select(frankfurt >= 0 ? frankfurt : 0);
            if (sprites.Length == 0)
                Debug.LogWarning("UniCom: no ship sprites found. Copy PNGs into Assets/Resources/Ships and set Texture Type=Sprite.");
        }

        public bool HasShip(string id) => Array.Exists(sprites,s=>s.name=="ship_"+id);
        public bool SelectShip(string id)
        {
            int next=Array.FindIndex(sprites,s=>s.name=="ship_"+id);
            if(next<0)return false;
            Select(next);return true;
        }
        private void Select(int next)
        {
            if (sprites.Length == 0) return;
            index = (next % sprites.Length + sprites.Length) % sprites.Length;
            Sprite sprite = sprites[index];
            string id = sprite.name.StartsWith("ship_", StringComparison.Ordinal)
                ? sprite.name.Substring(5) : sprite.name;
            definition = ShipDefinition.Resolve(id);
            spriteRenderer.sprite = sprite;
            float height = Mathf.Max(0.01f, sprite.bounds.size.y);
            float scale = definition.visualLength / height;
            spriteRenderer.transform.localScale = new Vector3(scale, scale, 1f);
            flight.ConfigureShip(definition);
            durability.Initialize(definition);
        }

        public void DrawDamageTesting(Rect rect)
        {
            if(definition==null||durability==null)return;
            GUI.Label(new Rect(rect.x,rect.y,rect.width,22),
                definition.displayName+"-class ("+definition.shipType+")");
            GUI.Label(new Rect(rect.x,rect.y+23,rect.width,22),
                "Hull "+durability.Hull.ToString("0")+"/"+durability.MaxHull.ToString("0")+
                "   Armour "+durability.Armour.ToString("0")+"/"+durability.MaxArmour.ToString("0"));
            GUI.Label(new Rect(rect.x,rect.y+46,rect.width,22),
                "Shields "+durability.Shields.ToString("0")+"/"+durability.MaxShields.ToString("0")+
                "   Regen "+definition.shieldRegenRate.ToString("0.#")+"/s");
            if(GUI.Button(new Rect(rect.x,rect.y+72,rect.width,25),"TEST HIT: 100"))
                durability.ApplyDamage(100f);
        }
    }
}
