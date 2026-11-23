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
        private bool showRoster;

        public void Initialize(SpaceMovementPrototype owner, SpriteRenderer renderer)
        {
            flight = owner;
            durability = GetComponent<ShipDurability>();
            if (durability == null) durability = gameObject.AddComponent<ShipDurability>();
            spriteRenderer = renderer;
            sprites = Resources.LoadAll<Sprite>("Ships")
                .OrderBy(s => s.name, StringComparer.Ordinal).ToArray();
            int axiom = Array.FindIndex(sprites, s => s.name == "ship_shuttle_axiom");
            Select(axiom >= 0 ? axiom : 0);
            if (sprites.Length == 0)
                Debug.LogWarning("UniCom: no ship sprites found. Copy PNGs into Assets/Resources/Ships and set Texture Type=Sprite.");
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

        private void OnGUI()
        {
            if (flight == null) return;
            float navX = Screen.width - 234f;
            float navY = Screen.height - 350f;
            GUI.Box(new Rect(navX, navY, 220f, 76f), "SPEED MODE");
            if (GUI.Button(new Rect(navX + 10f, navY + 24f, 98f, 25f),
                    flight.SoftSpeedMode ? "Hard Limit" : "[Hard Limit]"))
                flight.SetSpeedMode(false);
            if (GUI.Button(new Rect(navX + 112f, navY + 24f, 98f, 25f),
                    flight.SoftSpeedMode ? "[Soft Limit]" : "Soft Limit"))
                flight.SetSpeedMode(true);
            GUI.Label(new Rect(navX + 10f, navY + 52f, 200f, 20f),
                "Speed " + flight.ShipSpeed.ToString("0.0") + "  Mass " + flight.ShipMass.ToString("0.0"));

            const float x = 14f, y = 14f;
            GUI.Box(new Rect(x, y, 230f, showRoster ? 396f : 146f), "SHIP TESTING");
            if (sprites.Length == 0)
            {
                GUI.Label(new Rect(x + 10f, y + 28f, 210f, 40f), "No sprites installed in Resources/Ships.");
                return;
            }
            GUI.Label(new Rect(x + 10f, y + 24f, 210f, 20f),
                definition.displayName + "-class (" + definition.shipType + ")");
            if (GUI.Button(new Rect(x + 10f, y + 49f, 62f, 25f), "Prev")) Select(index - 1);
            if (GUI.Button(new Rect(x + 78f, y + 49f, 62f, 25f), "Next")) Select(index + 1);
            if (GUI.Button(new Rect(x + 146f, y + 49f, 74f, 25f), "Roster"))
                showRoster = !showRoster;
            GUI.Label(new Rect(x + 10f, y + 82f, 210f, 20f),
                "Hull " + durability.Hull.ToString("0") + "/" + durability.MaxHull.ToString("0") +
                "   Armour " + durability.Armour.ToString("0") + "/" + durability.MaxArmour.ToString("0"));
            GUI.Label(new Rect(x + 10f, y + 102f, 210f, 20f),
                "Shields " + durability.Shields.ToString("0") + "/" + durability.MaxShields.ToString("0") +
                "   Regen " + definition.shieldRegenRate.ToString("0.#") + "/s");
            if (GUI.Button(new Rect(x + 10f, y + 123f, 210f, 20f), "TEST HIT: 100"))
                durability.ApplyDamage(100f);
            if (!showRoster) return;
            int start = Mathf.Clamp(index - 5, 0, Mathf.Max(0, sprites.Length - 10));
            for (int i = start; i < Mathf.Min(start + 10, sprites.Length); i++)
            {
                string label = sprites[i].name.Replace("ship_", "").Replace('_', ' ');
                if (GUI.Button(new Rect(x + 10f, y + 150f + (i - start) * 23f, 210f, 22f), label))
                    Select(i);
            }
        }
    }
}
