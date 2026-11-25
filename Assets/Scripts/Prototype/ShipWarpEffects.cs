using UnityEngine;

namespace UniCom.Prototype
{
    // Shared player/NPC RD rendering; only visible ships own effect objects.
    public sealed class ShipWarpEffects
    {
        private readonly Transform ship, effectRoot;
        private readonly MonoBehaviour host;
        private Transform warpBubble;
        private static Sprite[] sharedFrames;
        private Sprite[] warpFrames;
        private float warpFrameTime, warpBubbleFade, warpWakePhase;
        private bool warpBubbleWasEngaged;
        private static Sprite warpCollapseSprite, warpWakeSprite, warpIgnitionSprite;
        private SpriteRenderer warpWake;
        private const float WarpBubbleFadeSeconds = 3f;

        public ShipWarpEffects(Transform ship, Transform effectRoot, MonoBehaviour host)
        {
            this.ship = ship;
            this.effectRoot = effectRoot;
            this.host = host;
            CreateWarpBubble();
        }

        private void CreateWarpBubble()
        {
            if (sharedFrames == null)
            {
            var textures = Resources.LoadAll<Texture2D>("FX/WarpFrames");
            System.Array.Sort(textures, (a,b) => string.CompareOrdinal(a.name,b.name));
            var texture = textures.Length > 0 ? textures[0] : Resources.Load<Texture2D>("FX/Warp_Bubble");
            if (texture == null)
            {
                Debug.LogWarning("UniCom: missing Resources/FX/Warp_Bubble.png");
                return;
            }
            sharedFrames = new Sprite[Mathf.Max(1, textures.Length)];
            for (int i = 0; i < sharedFrames.Length; i++)
            {
                var frame = textures.Length > 0 ? textures[i] : texture;
                sharedFrames[i] = Sprite.Create(frame, new Rect(0,0,frame.width,frame.height), new Vector2(0.68f,0.5f),100f,0,SpriteMeshType.FullRect);
            }
            }
            warpFrames = sharedFrames;
            var bubble = new GameObject("Relativistic warp bubble");
            bubble.transform.SetParent(ship, false);
            warpBubble = bubble.transform;
            // Source image points right (+X); rotate that axis to ship forward (+Z).
            warpBubble.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.right);
            var renderer = bubble.AddComponent<SpriteRenderer>();
            renderer.sprite = warpFrames[0];
            renderer.sortingOrder = 21;
            bubble.SetActive(false);
        }

        public void Render(bool engaged, float dt, bool initial = false)
        {
            if (warpBubble == null) return;
            if (initial && engaged) { warpBubbleWasEngaged = true; warpBubbleFade = 1f; }
            bool entering = !warpBubbleWasEngaged && engaged;
            if (warpBubbleWasEngaged && !engaged)
                StartWarpCollapse();
            warpBubbleWasEngaged = engaged;
            warpBubble.gameObject.SetActive(engaged);
            if (!engaged)
            {
                warpFrameTime = 0f;
                warpBubbleFade = 0f;
                if (warpWake != null) warpWake.gameObject.SetActive(false);
                warpWakePhase = 0f;
                return;
            }
            warpBubbleFade = Mathf.MoveTowards(warpBubbleFade, 1f, dt / WarpBubbleFadeSeconds);
            var bubbleRenderer = warpBubble.GetComponent<SpriteRenderer>();
            Color tint = bubbleRenderer.color;
            tint.a = Mathf.SmoothStep(0f, 1f, warpBubbleFade);
            bubbleRenderer.color = tint;
            if (warpFrames != null && warpFrames.Length > 0)
            {
                warpFrameTime = (warpFrameTime + dt) % (warpFrames.Length * 0.14f);
                warpBubble.GetComponent<SpriteRenderer>().sprite = warpFrames[Mathf.Min(warpFrames.Length-1, Mathf.FloorToInt(warpFrameTime / 0.14f))];
            }
            var hull = ship.Find("Ship Sprite");
            var renderer = hull != null ? hull.GetComponent<SpriteRenderer>() : null;
            float length = 5f;
            float width = length * 0.7f;
            if (renderer != null && renderer.sprite != null)
            {
                length = renderer.sprite.bounds.size.y * Mathf.Abs(hull.localScale.y);
                width = renderer.sprite.bounds.size.x * Mathf.Abs(hull.localScale.x);
            }
            // Fit the hull into the broad forward portion, not the tapered tail.
            // Reserve clearance for the hull corners and transparent margins of the animated art.
            // Width is an independent constraint, not merely a fraction of hull length.
            float longitudinal = length * 2.8f;
            float requiredWidth = width * 2.5f;
            float transverse = Mathf.Max(requiredWidth, longitudinal / 2f);
            // Grow the entire envelope if widening alone would distort the artwork.
            longitudinal = Mathf.Max(longitudinal, transverse * 1.8f);
            var effect = warpBubble.GetComponent<SpriteRenderer>().sprite;
            warpBubble.localPosition = new Vector3(0f,0.95f,0f);
            warpBubble.localScale = new Vector3(longitudinal / effect.bounds.size.x,
                transverse / effect.bounds.size.y,1f);
            UpdateWarpWake(length, transverse, entering, dt);
        }

        // The wake artwork points down its local Y axis (aft).
        private Sprite CreateWarpWakeSprite()
        {
            const int size = 512;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "RD directional energy filaments";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float across = (x + 0.5f) / size * 2f - 1f;
                float aft = 1f - (y + 0.5f) / size;
                float envelope = Mathf.SmoothStep(0f, 1f, aft / 0.09f) * Mathf.Pow(1f - aft, 1.7f);
                float haze = 0.32f * Mathf.Exp(-across * across / (0.07f + aft * 0.13f));
                float filaments = 0f;
                for (int i = -5; i <= 5; i++)
                {
                    float axis = i * (0.018f + aft * 0.11f);
                    float bend = 0.018f * Mathf.Sin(aft * 19f + i * 2.4f) * aft;
                    float width = 0.005f + 0.008f * (1f - aft);
                    float ray = Mathf.Exp(-Mathf.Pow((across - axis - bend) / width, 2f));
                    float modulation = 0.55f + 0.45f * Mathf.Sin(aft * (24f + Mathf.Abs(i) * 4f) + i * 4.1f);
                    filaments += ray * modulation * (1f - Mathf.Abs(i) * 0.085f);
                }
                float core = Mathf.Exp(-across * across * 90f - Mathf.Pow((aft - 0.09f) * 13f, 2f));
                float alpha = Mathf.Clamp01((haze + filaments * 0.75f + core) * envelope);
                float white = Mathf.Clamp01(filaments + core);
                pixels[y * size + x] = new Color(Mathf.Lerp(0.35f, 1f, white), Mathf.Lerp(0.7f, 1f, white), 1f, alpha);
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.96f), size, 0, SpriteMeshType.FullRect);
        }

        private Sprite CreateWarpIgnitionSprite()
        {
            const int size = 512;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "RD ignition diffraction rays";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            // Seeded, center-weighted distribution; cache ray parameters outside the pixel loop.
            var random = new System.Random(7319);
            const int rayCount = 27;
            var spreads = new float[rayCount];
            var widths = new float[rayCount];
            var intensities = new float[rayCount];
            var lengths = new float[rayCount];
            for (int j = 0; j < rayCount; j++)
            {
                float u = (float)random.NextDouble() * 2f - 1f;
                spreads[j] = Mathf.Sign(u) * Mathf.Pow(Mathf.Abs(u), 2.1f);
                widths[j] = Mathf.Lerp(0.55f, 1.65f, (float)random.NextDouble());
                intensities[j] = Mathf.Lerp(0.18f, 1f, Mathf.Pow((float)random.NextDouble(), 1.6f));
                lengths[j] = Mathf.Lerp(0.82f, 1f, (float)random.NextDouble());
            }
            // A few sparse, strongly off-axis rays preserve the broad silhouette.
            spreads[0] = -0.93f;
            spreads[1] = 0.84f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float across = (x + 0.5f) / size * 2f - 1f;
                float aft = 1f - (y + 0.5f) / size;
                float envelope = Mathf.SmoothStep(0f, 1f, aft / 0.09f) * Mathf.Pow(1f - aft, 1.7f);
                float haze = 0.24f * Mathf.Exp(-across * across / (0.025f + aft * aft * 0.65f));
                float filaments = 0f;
                // Uneven, straight rays diverge from a compact ignition origin.
                for (int i = 0; i < rayCount; i++)
                {
                    float spread = spreads[i];
                    float axis = spread * aft * 1.65f;
                    float width = (0.003f + 0.008f * aft) * widths[i];
                    float distance = across - axis;
                    float ray = Mathf.Exp(-Mathf.Pow(distance / width, 2f));
                    float glow = 0.25f * Mathf.Exp(-Mathf.Pow(distance / (width * 4f), 2f));
                    float brightness = intensities[i];
                    // Outer rays terminate earlier than axial rays, with soft tips.
                    float rayLength = Mathf.Lerp(0.34f, 0.98f, Mathf.Pow(1f - Mathf.Clamp01(Mathf.Abs(spread)), 1.35f)) * lengths[i];
                    float tipFade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(rayLength * 0.65f, rayLength, aft));
                    filaments += (ray + glow) * brightness * tipFade;
                }
                envelope *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 1f, Mathf.Abs(across)));
                float core = Mathf.Exp(-across * across * 90f - Mathf.Pow((aft - 0.09f) * 13f, 2f));
                float alpha = Mathf.Clamp01((haze + filaments * 0.75f + core) * envelope);
                float white = Mathf.Clamp01(filaments + core);
                pixels[y * size + x] = new Color(Mathf.Lerp(0.35f, 1f, white), Mathf.Lerp(0.38f, 1f, white), 1f, alpha);
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.96f), size, 0, SpriteMeshType.FullRect);
        }

        private void UpdateWarpWake(float length, float transverse, bool entering, float dt)
        {
            if (warpWakeSprite == null) warpWakeSprite = CreateWarpWakeSprite();
            if (warpWake == null)
            {
                var wake = new GameObject("RD energy wake");
                wake.transform.SetParent(ship, false);
                wake.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
                warpWake = wake.AddComponent<SpriteRenderer>();
                warpWake.sprite = warpWakeSprite;
                warpWake.sortingOrder = 19;
            }
            warpWake.gameObject.SetActive(true);
            warpWakePhase += dt;
            float flicker = Mathf.PerlinNoise(warpWakePhase * 19f, 0.37f);
            float pulse = Mathf.PerlinNoise(warpWakePhase * 11f, 7.2f);
            warpWake.transform.localPosition = new Vector3(0f, 0.65f, -length * 0.35f);
            warpWake.transform.localScale = new Vector3(transverse * (0.975f + flicker * 0.225f), length * (6f + pulse * 2.25f), 1f);
            warpWake.color = new Color(1f, 1f, 1f, (0.16f + flicker * 0.18f) * Mathf.Lerp(0.35f, 1f, warpBubbleFade));
            if (entering)
            {
                var flash = new GameObject("RD ignition energy discharge");
                flash.transform.SetParent(effectRoot, true);
                flash.transform.position = ship.position - ship.forward * length * 0.35f + Vector3.up * 1.05f;
                flash.transform.rotation = Quaternion.LookRotation(Vector3.up, ship.forward);
                var renderer = flash.AddComponent<SpriteRenderer>();
                if (warpIgnitionSprite == null) warpIgnitionSprite = CreateWarpIgnitionSprite();
                renderer.sprite = warpIgnitionSprite;
                renderer.sortingOrder = 22;
                host.StartCoroutine(AnimateWarpIgnition(renderer, length, transverse));
                // A complementary optical flash at the ignition origin.
                StartWarpCollapse(0.825f);
            }
        }

        private System.Collections.IEnumerator AnimateWarpIgnition(SpriteRenderer renderer, float length, float transverse)
        {
            const float duration = 0.16f;
            float elapsed = 0f;
            while (renderer != null && elapsed < duration)
            {
                float t = elapsed / duration;
                renderer.transform.localScale = new Vector3(transverse * Mathf.Lerp(5f, 7.5f, t), length * Mathf.Lerp(15f, 22.5f, t), 1f);
                renderer.color = new Color(1f, 1f, 1f, Mathf.Exp(-t * 5f) * (1f - t));
                yield return null;
                elapsed += Time.deltaTime;
            }
            if (renderer != null) UnityEngine.Object.Destroy(renderer.gameObject);
        }

        private void StartWarpCollapse(float sizeMultiplier = 1f)
        {
            if (warpCollapseSprite == null)
            {
                const int size = 512;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                texture.name = "Procedural RD diffraction flash";
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Bilinear;
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float core = Mathf.Exp(-r * r * 180f);
                    float haze = 0.72f * Mathf.Exp(-r * r * 13f) + 0.16f * Mathf.Exp(-r * r * 3.5f);
                    float spikes = 0f;
                    for (int axis = 0; axis < 4; axis++)
                    {
                        float angle = axis * Mathf.PI / 4f + 0.12f;
                        float along = Mathf.Abs(dx * Mathf.Cos(angle) + dy * Mathf.Sin(angle));
                        float across = dx * -Mathf.Sin(angle) + dy * Mathf.Cos(angle);
                        float width = 0.004f + 0.025f * Mathf.Exp(-along * 9f);
                        float profile = Mathf.Exp(-Mathf.Pow(across / width, 2f));
                        float falloff = Mathf.Exp(-along * (axis % 2 == 0 ? 2.8f : 5.5f));
                        spikes += profile * falloff * (axis % 2 == 0 ? 0.95f : 0.45f);
                    }
                    float alpha = Mathf.Clamp01(core * 2f + haze + spikes) *
                        (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1f, r)));
                    float white = Mathf.Clamp01(core * 3f + spikes);
                    pixels[y * size + x] = new Color(Mathf.Lerp(0.62f, 1f, white), Mathf.Lerp(0.83f, 1f, white), 1f, alpha);
                }
                texture.SetPixels(pixels);
                texture.Apply(false, true);
                warpCollapseSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            }
            var burst = new GameObject("RD collapse diffraction flash");
            burst.transform.SetParent(effectRoot, true);
            burst.transform.position = ship.position + Vector3.up * 1.05f;
            burst.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var renderer = burst.AddComponent<SpriteRenderer>();
            renderer.sprite = warpCollapseSprite;
            renderer.sortingOrder = 22;
            var bubbleRenderer = warpBubble.GetComponent<SpriteRenderer>();
            float diameter = Mathf.Max(bubbleRenderer.bounds.size.x, bubbleRenderer.bounds.size.z);
            host.StartCoroutine(AnimateWarpCollapse(renderer, Mathf.Max(5f, diameter) * sizeMultiplier));
        }

        private System.Collections.IEnumerator AnimateWarpCollapse(SpriteRenderer renderer, float diameter)
        {
            const float duration = 0.12f;
            float elapsed = 0f;
            while (renderer != null && elapsed < duration)
            {
                float t = elapsed / duration;
                float expansion = 1f - Mathf.Pow(1f - t, 2f);
                renderer.transform.localScale = Vector3.one * diameter * Mathf.Lerp(4f, 5.125f, expansion);
                renderer.color = new Color(1f, 1f, 1f, Mathf.Exp(-t * 6f) * (1f - t));
                yield return null;
                elapsed += Time.deltaTime;
            }
            if (renderer != null) UnityEngine.Object.Destroy(renderer.gameObject);
        }


    }
}
