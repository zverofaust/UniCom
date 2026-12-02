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
            int cherub = Array.FindIndex(sprites, s => s.name == "ship_shuttle_cherub");
            Select(cherub >= 0 ? cherub : 0);
            DiffuseSpriteShadow.AttachShip(spriteRenderer);
            if (sprites.Length == 0)
                Debug.LogWarning("UniCom: no ship sprites found. Copy PNGs into Assets/Resources/Ships and set Texture Type=Sprite.");
        }

        public void SetShipVisible(bool visible){if(spriteRenderer!=null)spriteRenderer.enabled=visible;}
        public void SelectLifepod(){
            definition=ShipDefinition.Resolve("shuttle_cherub");
            definition.id="lifepod";definition.displayName="Lifepod";definition.shipType="lifepod";
            definition.visualLength=1.8f;definition.mass=10;definition.hull=1;definition.shields=0;definition.cargoCapacity=0;definition.auxiliarySlots=0;definition.ordnanceCapacity=0;definition.fireControlCapacity=0;
            spriteRenderer.sprite=Resources.Load<Sprite>("Ships/ship_lifepod");
            definition.sprite="ship_lifepod";
            if(spriteRenderer.sprite!=null){float scale=definition.visualLength/Mathf.Max(.01f,spriteRenderer.sprite.bounds.size.y);spriteRenderer.transform.localScale=new Vector3(scale,scale,1);}
            flight.ConfigureShip(definition);durability.Initialize(definition);
        }
        public bool HasShip(string id) => Array.Exists(sprites,s=>s.name==ShipDefinition.Resolve(id).sprite);
        public bool SelectShip(string id)
        {
            int next=Array.FindIndex(sprites,s=>s.name==ShipDefinition.Resolve(id).sprite);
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

    }
}
