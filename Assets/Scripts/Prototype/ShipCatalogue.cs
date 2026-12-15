using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace UniCom.Prototype
{
    // A ship exists because it has a definition file in Resources/ShipDefs/classes. The file's name is
    // the ship's id; it names the ship's image and holds its stats, armament and sprite effects.
    internal static class ShipCatalogue
    {
        public const string DefinitionFolder = "ShipDefs/classes";
        private const string UniComSuffix = "_unicom";

        // The few lines that have to be read before the rest of a definition can be applied.
        [Serializable]
        public sealed class Header
        {
            public string shipType;
            public string baseShip;
            public string sprite;
            public string sale;
        }

        private static Sprite[] sprites;
        private static readonly Dictionary<string, string> idsByImage = new Dictionary<string, string>(StringComparer.Ordinal);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Refresh()
        {
            sprites = null;
            idsByImage.Clear();
        }

        // Every ship that has both a definition and its image, ordered by image name.
        // Seeded traffic picks by position in this list, so the order matters.
        public static Sprite[] Sprites()
        {
            if (sprites == null) Build();
            return (Sprite[])sprites.Clone();
        }

        public static string IdOf(Sprite sprite)
        {
            if (sprites == null) Build();
            if (idsByImage.TryGetValue(sprite.name, out string id)) return id;
            return sprite.name.StartsWith("ship_", StringComparison.Ordinal) ? sprite.name.Substring(5) : sprite.name;
        }

        public static Sprite SpriteOf(string id) => Array.Find(Sprites(), sprite => IdOf(sprite) == id);

        public static bool IsUniCom(string id) => id.EndsWith(UniComSuffix, StringComparison.Ordinal);

        public static string WithoutUniCom(string id) => IsUniCom(id) ? id.Substring(0, id.Length - UniComSuffix.Length) : id;

        // Hull role by id, such as "frigate_". The Interdictor's id has no role, so it matches none.
        public static bool IsType(Sprite sprite, string type) => IdOf(sprite).StartsWith(type + "_", StringComparison.Ordinal);

        public static string Text(string id)
        {
            var asset = Resources.Load<TextAsset>(DefinitionFolder + "/" + id);
            return asset == null ? null : asset.text;
        }

        public static Header HeaderOf(string text) => text == null ? null : JsonUtility.FromJson<Header>(text);

        // The ship's own "sale" setting (#91); a UniCom variant does not inherit its base ship's.
        public static string SaleOf(string id)
        {
            var header=HeaderOf(Text(id));
            return header==null||header.sale==null?"":header.sale;
        }

        public static string ImageNameOf(string id)
        {
            var header = HeaderOf(Text(id));
            return header == null || string.IsNullOrEmpty(header.sprite) ? "ship_" + id : header.sprite;
        }

        // A named block such as "armament". A UniCom variant without its own uses its base ship's.
        public static string Block(string id, string key)
        {
            string block = ShipFileText.Block(Text(id), key);
            if (block != null || !IsUniCom(id)) return block;
            return ShipFileText.Block(Text(WithoutUniCom(id)), key);
        }

        private static void Build()
        {
            idsByImage.Clear();
            var images = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            foreach (var image in Resources.LoadAll<Sprite>("Ships"))
                images[image.name] = image;
            var found = new List<Sprite>();
            foreach (var asset in Resources.LoadAll<TextAsset>(DefinitionFolder))
            {
                string imageName = ImageNameOf(asset.name);
                if (!images.TryGetValue(imageName, out Sprite image))
                {
                    Debug.LogWarning("UniCom ships: " + asset.name + " has no image named " + imageName + " in Resources/Ships, so it is left out.");
                    continue;
                }
                idsByImage[imageName] = asset.name;
                found.Add(image);
            }
            foreach (string imageName in images.Keys.Where(name => !idsByImage.ContainsKey(name)))
                Debug.LogWarning("UniCom ships: image " + imageName + " has no definition file, so it is not a ship.");
            sprites = found.OrderBy(sprite => sprite.name, StringComparer.Ordinal).ToArray();
        }
    }
}
