using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace UniCom.Prototype.Tests
{
    // Checks the ship definition files themselves, so a typing slip or a missing image is caught here.
    public sealed class ShipDefinitionTests
    {
        private static TextAsset[] Definitions() => Resources.LoadAll<TextAsset>(ShipCatalogue.DefinitionFolder);

        // The names of a file's own settings, not those inside its armament or effects blocks.
        private static List<string> KeysOf(string text)
        {
            var keys = new List<string>();
            int depth = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '{' || text[i] == '[') depth++;
                else if (text[i] == '}' || text[i] == ']') depth--;
                else if (text[i] == '"')
                {
                    int close = text.IndexOf('"', i + 1);
                    int next = close + 1;
                    while (next < text.Length && char.IsWhiteSpace(text[next])) next++;
                    if (depth == 1 && next < text.Length && text[next] == ':')
                        keys.Add(text.Substring(i + 1, close - i - 1));
                    i = close;
                }
            }
            return keys;
        }

        [Test]
        public void EveryDefinitionHasItsImage()
        {
            foreach (var file in Definitions())
            {
                string image = ShipCatalogue.ImageNameOf(file.name);
                Assert.IsNotNull(Resources.Load<Sprite>("Ships/" + image), file.name + " names a missing image: " + image);
            }
        }

        [Test]
        public void EveryShipImageHasADefinition()
        {
            var named = new HashSet<string>(Definitions().Select(file => ShipCatalogue.ImageNameOf(file.name)));
            foreach (var image in Resources.LoadAll<Sprite>("Ships"))
                Assert.IsTrue(named.Contains(image.name), "No definition names the image " + image.name);
        }

        [Test]
        public void NoDefinitionHasAMisspelledSetting()
        {
            var known = new HashSet<string>(typeof(ShipDefinition).GetFields().Select(field => field.Name));
            known.Add("baseShip");
            known.Add("armament");
            known.Add("spriteFx");
            // Written in the Dreadnought's file and the defaults, but nothing uses armour yet.
            known.Add("armour");
            foreach (var file in Definitions())
                foreach (string key in KeysOf(file.text))
                    Assert.IsTrue(known.Contains(key), file.name + " has a setting the game does not read: " + key);
        }

        [Test]
        public void EveryVariantNamesAShipThatExists()
        {
            foreach (var file in Definitions())
            {
                string baseShip = ShipCatalogue.HeaderOf(file.text).baseShip;
                if (string.IsNullOrEmpty(baseShip)) continue;
                Assert.IsNotNull(ShipCatalogue.Text(baseShip), file.name + " is based on a missing ship: " + baseShip);
            }
        }

        [Test]
        public void EveryShipExceptTheLifepodHasArmamentAndEveryShipHasEffects()
        {
            foreach (var file in Definitions())
            {
                if (file.name != "lifepod")
                    Assert.IsNotNull(ShipArmament.Load(file.name), file.name + " has no armament block");
                Assert.IsNotNull(ShipCatalogue.Block(file.name, "spriteFx"), file.name + " has no spriteFx block");
            }
        }

        [Test]
        public void ReplacingABlockLeavesTheRestOfTheFileAlone()
        {
            string text = "{\n  \"hull\": 100,\n  \"armament\": {\n    \"note\": \"a } inside text\"\n  },\n  \"shields\": 50\n}\n";

            string result = ShipFileText.WithBlock(text, "armament", "{\n    \"mounts\": []\n}");

            Assert.AreEqual("{\n  \"hull\": 100,\n  \"armament\": {\n      \"mounts\": []\n  },\n  \"shields\": 50\n}\n", result);
        }

        [Test]
        public void SavingANewBlockAddsItToTheEndOfTheFile()
        {
            string result = ShipFileText.WithBlock("{\r\n  \"hull\": 100\r\n}\r\n", "spriteFx", "{}");

            Assert.AreEqual("{\r\n  \"hull\": 100,\r\n  \"spriteFx\": {}\r\n}\r\n", result);
        }
    }
}
