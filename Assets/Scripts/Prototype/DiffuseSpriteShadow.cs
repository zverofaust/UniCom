using UnityEngine;

namespace UniCom.Prototype
{
    // Cosmetic soft contact shadow. One cached texture for every hull and station.
    // The shadow is a child of the artwork, not a physical object.
    public sealed class DiffuseSpriteShadow : MonoBehaviour
    {
        private const string ShadowName = "Diffuse Contact Shadow";
        private static Sprite sharedSprite;
        private SpriteRenderer source, shadow;
        private Sprite lastSprite;

        private static Sprite ShadowSprite()
        {
            if (sharedSprite != null) return sharedSprite;
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "Diffuse contact shadow";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + .5f) / size * 2f - 1f;
                    float dy = (y + .5f) / size * 2f - 1f;
                    float r = dx * dx + dy * dy;
                    float alpha = Mathf.Exp(-r * 2.6f) * (1f - Mathf.SmoothStep(.52f, 1f, r));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            sharedSprite = Sprite.Create(texture, new Rect(0, 0, size, size),
                new Vector2(.5f, .5f), size, 0, SpriteMeshType.FullRect);
            return sharedSprite;
        }

        private static SpriteRenderer EnsureShadow(SpriteRenderer artwork)
        {
            var existing = artwork.transform.Find(ShadowName);
            if (existing != null) return existing.GetComponent<SpriteRenderer>();
            var obj = new GameObject(ShadowName);
            obj.transform.SetParent(artwork.transform, false);
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = ShadowSprite();
            return renderer;
        }

        private static void Fit(SpriteRenderer artwork, SpriteRenderer renderer)
        {
            if (artwork.sprite == null) return;
            Bounds bounds = artwork.sprite.bounds;
            // Soft edges extend past the hull; a modest offset adds separation.
            renderer.transform.localPosition = bounds.center +
                new Vector3(bounds.size.x * .05f, -bounds.size.y * .07f, 0f);
            renderer.transform.localScale = new Vector3(bounds.size.x * 1.65f,
                bounds.size.y * 1.5f, 1f);
            renderer.transform.localRotation = Quaternion.identity;
            renderer.sortingLayerID = artwork.sortingLayerID;
            renderer.sortingOrder = artwork.sortingOrder - 2;
        }

        private static void MatchVisibility(SpriteRenderer artwork, SpriteRenderer renderer)
        {
            renderer.enabled = artwork.enabled && artwork.sprite != null && artwork.color.a > .001f;
            renderer.color = new Color(0f, 0f, 0f, .58f * artwork.color.a);
        }

        // Static stations need no per-frame component; refresh after art changes.
        public static void RefreshStation(SpriteRenderer artwork)
        {
            if (artwork == null) return;
            var renderer = EnsureShadow(artwork);
            Fit(artwork, renderer);
            MatchVisibility(artwork, renderer);
        }

        public static void AttachShip(SpriteRenderer artwork)
        {
            if (artwork == null) return;
            var component = artwork.GetComponent<DiffuseSpriteShadow>();
            if (component == null) component = artwork.gameObject.AddComponent<DiffuseSpriteShadow>();
            component.source = artwork;
            component.shadow = EnsureShadow(artwork);
            component.lastSprite = null;
            component.Sync();
        }

        private void Sync()
        {
            if (source == null || shadow == null) return;
            if (lastSprite != source.sprite)
            {
                Fit(source, shadow);
                lastSprite = source.sprite;
            }
            MatchVisibility(source, shadow);
        }

        private void LateUpdate() => Sync();
        private void OnDisable()
        {
            if (shadow != null) shadow.enabled = false;
        }
    }
}
