using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace UniCom.Prototype
{
    // How map icons look (#83). The settings are in Assets/Resources/MapIcons/icons.json and the images
    // beside it. A map says which icon goes where; image, size, colour, outline and draw priority come from here.
    public static class MapIconLibrary
    {
        public const string Folder = "MapIcons/";
        public const string DefaultId = "default";

        [Serializable]
        public sealed class Icon
        {
            public string id;
            public string image;
            // Height on screen in pixels, including any transparent margin in the image unless fill is set.
            public float size = 14f;
            // Share of the image height that the shape covers. When set, sizes measure the shape itself.
            public float fill;
            // For a body that scales with map zoom: the smallest size of this icon when it is a moon.
            public float moonSize;
            public bool scalesWithBody;
            // Higher is drawn on top, and wins a click where icons overlap.
            public int priority;
            // Set only where winning a click differs from being drawn on top (#89).
            public int clickPriority;
            public int ClickPriority => clickPriority > 0 ? clickPriority : priority;
            // A colour name from the list in the file, or a #RRGGBB value.
            public string color;
            public bool rotates;
            public bool outline;
        }
        [Serializable]
        public sealed class NamedColor
        {
            public string name;
            public string hex;
        }
        [Serializable]
        public sealed class Settings
        {
            public NamedColor[] colors;
            public Icon[] icons;
        }

        private static Dictionary<string, Icon> icons;
        private static Dictionary<string, Color> colors;
        private static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();

        // Read again each time Play starts, so edits to the file show without restarting Unity.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            icons = null;
            colors = null;
            textures.Clear();
        }

        public static Settings Load()
        {
            var file = Resources.Load<TextAsset>(Folder + "icons");
            return file != null ? JsonUtility.FromJson<Settings>(file.text) : null;
        }

        private static void Ensure()
        {
            if (icons != null) return;
            icons = new Dictionary<string, Icon>();
            colors = new Dictionary<string, Color>();
            var settings = Load();
            if (settings == null) Debug.LogWarning("UniCom: missing map icon settings " + Folder + "icons");
            foreach (var color in settings?.colors ?? new NamedColor[0])
                if (ColorUtility.TryParseHtmlString(color.hex, out var parsed)) colors[color.name] = parsed;
            foreach (var icon in settings?.icons ?? new Icon[0])
                icons[icon.id] = icon;
            if (!icons.ContainsKey(DefaultId))
                icons[DefaultId] = new Icon { id = DefaultId, image = DefaultId };
        }

        // Anything without an entry of its own uses the default entry.
        public static Icon Get(string id)
        {
            Ensure();
            return !string.IsNullOrEmpty(id) && icons.TryGetValue(id, out var icon) ? icon : icons[DefaultId];
        }

        public static Color Colour(string name)
        {
            Ensure();
            if (string.IsNullOrEmpty(name)) return Color.white;
            if (colors.TryGetValue(name, out var color)) return color;
            return ColorUtility.TryParseHtmlString(name, out var parsed) ? parsed : Color.white;
        }

        private static Texture2D Texture(string image)
        {
            if (!textures.TryGetValue(image ?? "", out var texture))
            {
                texture = Resources.Load<Texture2D>(Folder + image);
                if (texture == null) Debug.LogWarning("UniCom: missing map icon image " + Folder + image);
                textures[image ?? ""] = texture;
            }
            return texture;
        }

        // size 0 uses the entry's own size; callers pass one only for legends and bodies that scale with zoom.
        public static void Draw(string id, float x, float y, Color? tint = null, float angle = 0f, float size = 0f)
        {
            var icon = Get(id);
            var texture = Texture(icon.image);
            if (texture == null) texture = Texture(Get(DefaultId).image);
            if (texture == null) return;
            float height = size > 0f ? size : icon.size;
            if (icon.fill > 0f) height /= icon.fill;
            float width = height * texture.width / texture.height;
            var rect = new Rect(x - width * .5f, y - height * .5f, width, height);
            var oldColor = GUI.color;
            var oldMatrix = GUI.matrix;
            if (icon.rotates && angle != 0f) GUIUtility.RotateAroundPivot(angle, new Vector2(x, y));
            Color color = tint ?? Colour(icon.color);
            if (icon.outline)
            {
                GUI.color = new Color(0f, 0f, 0f, color.a);
                for (int ox = -1; ox <= 1; ox++)
                    for (int oy = -1; oy <= 1; oy++)
                        if (ox != 0 || oy != 0)
                            GUI.DrawTexture(new Rect(rect.x + ox, rect.y + oy, rect.width, rect.height), texture);
            }
            GUI.color = color;
            GUI.DrawTexture(rect, texture);
            GUI.matrix = oldMatrix;
            GUI.color = oldColor;
        }
    }

    // Collects one map's icons so they draw in priority order, with brackets and labels over all of them.
    public sealed class MapIconLayer
    {
        private readonly List<KeyValuePair<int, Action>> items = new List<KeyValuePair<int, Action>>();
        private readonly List<Action> selected = new List<Action>();
        private readonly List<Action> overlays = new List<Action>();

        // A selected object draws above every other icon except the player's own.
        public void Add(string id, Action draw, bool isSelected = false)
        {
            if (isSelected) selected.Add(draw);
            else items.Add(new KeyValuePair<int, Action>(MapIconLibrary.Get(id).priority, draw));
        }
        public void Overlay(Action draw) => overlays.Add(draw);

        public void Draw(Action player)
        {
            // OrderBy keeps the order of adding for equal priorities.
            foreach (var item in items.OrderBy(item => item.Key)) item.Value();
            foreach (var draw in selected) draw();
            foreach (var overlay in overlays) overlay();
            player();
            items.Clear();
            selected.Clear();
            overlays.Clear();
        }
    }
}
