using UnityEngine;

namespace UniCom.Prototype
{
    // Cosmetic soft contact shadow. One cached texture for every hull and station.
    // The shadow is a child of the artwork, not a physical object.
    // Ship shadows show only inside the outlines of stations and jump bridges.
    public sealed class DiffuseSpriteShadow : MonoBehaviour
    {
        private const string ShadowName = "Diffuse Contact Shadow";
        private const string ReceiverName = "Ship Shadow Receiver";
        private static Sprite sharedSprite, shipShadowSprite;
        private SpriteRenderer source, shadow;
        private Sprite lastSprite;

        private static Sprite ShadowSprite(bool ship)
        {
            Sprite cached=ship?shipShadowSprite:sharedSprite;
            if(cached!=null)return cached;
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
                    // SmoothStep interpolates values; normalize the radius to
                    // create an actual edge fade with a fully opaque center.
                    float alpha=ship?Mathf.Exp(-r*1.45f)*(1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.48f,1f,r))):
                        Mathf.Exp(-r * 2.6f) * (1f - Mathf.SmoothStep(.52f, 1f, r));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            cached = Sprite.Create(texture, new Rect(0, 0, size, size),
                new Vector2(.5f, .5f), size, 0, SpriteMeshType.FullRect);
            if(ship)shipShadowSprite=cached;else sharedSprite=cached;
            return cached;
        }

        private static SpriteRenderer EnsureShadow(SpriteRenderer artwork,bool ship)
        {
            var existing = artwork.transform.Find(ShadowName);
            if(existing!=null)
            {
                var current=existing.GetComponent<SpriteRenderer>();
                if(current!=null){current.sprite=ShadowSprite(ship);return current;}
            }
            var obj = new GameObject(ShadowName);
            obj.transform.SetParent(artwork.transform, false);
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = ShadowSprite(ship);
            return renderer;
        }

        private static void Fit(SpriteRenderer artwork, SpriteRenderer renderer,bool ship)
        {
            if (artwork.sprite == null) return;
            Bounds bounds = artwork.sprite.bounds;
            // Soft edges extend past the hull; a modest offset adds separation.
            renderer.transform.localPosition = bounds.center +
                new Vector3(bounds.size.x*(ship?.20f:.05f),-bounds.size.y*(ship?.19f:.07f),0f);
            renderer.transform.localScale = new Vector3(bounds.size.x*(ship?1.95f:1.65f),
                bounds.size.y*(ship?1.85f:1.5f),1f);
            renderer.transform.localRotation = Quaternion.identity;
            renderer.sortingLayerID = artwork.sortingLayerID;
            renderer.sortingOrder = artwork.sortingOrder - 2;
        }

        private static void MatchVisibility(SpriteRenderer artwork, SpriteRenderer renderer,bool ship)
        {
            renderer.enabled = artwork.enabled && artwork.sprite != null && artwork.color.a > .001f;
            renderer.color = new Color(0f,0f,0f,(ship?.83f:.58f)*artwork.color.a);
            renderer.sortingLayerID=artwork.sortingLayerID;
            renderer.sortingOrder=artwork.sortingOrder-2;
        }

        // Static stations need no per-frame component; refresh after art changes.
        public static void RefreshStation(SpriteRenderer artwork)
        {
            if (artwork == null) return;
            var renderer = EnsureShadow(artwork,false);
            Fit(artwork, renderer,false);
            MatchVisibility(artwork, renderer,false);
            RefreshReceiver(artwork);
        }

        // Marks this artwork's outline as a place ship shadows may fall.
        // Call again whenever the picture changes.
        public static void RefreshReceiver(SpriteRenderer artwork)
        {
            if(artwork==null)return;
            var existing=artwork.transform.Find(ReceiverName);
            SpriteMask mask=existing!=null?existing.GetComponent<SpriteMask>():null;
            if(mask==null)
            {
                var obj=new GameObject(ReceiverName);
                obj.transform.SetParent(artwork.transform,false);
                mask=obj.AddComponent<SpriteMask>();
                mask.alphaCutoff=.35f;
            }
            mask.sprite=artwork.sprite;
        }

        public static void AttachShip(SpriteRenderer artwork)
        {
            if (artwork == null) return;
            var component = artwork.GetComponent<DiffuseSpriteShadow>();
            if (component == null) component = artwork.gameObject.AddComponent<DiffuseSpriteShadow>();
            component.source = artwork;
            component.shadow = EnsureShadow(artwork,true);
            component.shadow.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            component.lastSprite = null;
            component.Sync();
        }

        private void Sync()
        {
            if (source == null || shadow == null) return;
            if (lastSprite != source.sprite)
            {
                Fit(source, shadow,true);
                lastSprite = source.sprite;
            }
            MatchVisibility(source, shadow,true);
        }

        private void LateUpdate() => Sync();
        private void OnDisable()
        {
            if (shadow != null) shadow.enabled = false;
        }
    }
}
