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
        private static Sprite chargeSprite;
        private SpriteRenderer chargeGlow;
        private SpriteRenderer[] chargeParticles;
        private float chargeClock;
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

        public void Render(bool engaged, float dt, bool initial = false, float charge = 0f)
        {
            RenderCharge(engaged?0f:charge,dt);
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

        private SpriteRenderer CreateChargeRenderer(string name,int order)
        {
            if(chargeSprite==null){
                const int size=64;
                var texture=new Texture2D(size,size,TextureFormat.RGBA32,false);
                texture.name="RD charging energy";texture.wrapMode=TextureWrapMode.Clamp;texture.filterMode=FilterMode.Bilinear;
                var pixels=new Color[size*size];
                for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                    float dx=(x+.5f)/size*2f-1f,dy=(y+.5f)/size*2f-1f;
                    float r=dx*dx+dy*dy;
                    pixels[y*size+x]=new Color(1,1,1,Mathf.Exp(-r*5f)*(1f-Mathf.SmoothStep(.65f,1f,r)));
                }
                texture.SetPixels(pixels);texture.Apply(false,true);
                chargeSprite=Sprite.Create(texture,new Rect(0,0,size,size),new Vector2(.5f,.5f),size,0,SpriteMeshType.FullRect);
            }
            var obj=new GameObject(name);obj.transform.SetParent(ship,false);
            obj.transform.localRotation=Quaternion.LookRotation(Vector3.up,Vector3.forward);
            var sr=obj.AddComponent<SpriteRenderer>();sr.sprite=chargeSprite;sr.sortingOrder=order;return sr;
        }
        private void RenderCharge(float progress,float dt)
        {
            if(progress<=0){
                chargeClock=0;
                if(chargeGlow!=null)chargeGlow.gameObject.SetActive(false);
                if(chargeParticles!=null)foreach(var p in chargeParticles)p.gameObject.SetActive(false);
                return;
            }
            progress=Mathf.Clamp01(progress);chargeClock+=dt;
            var hull=ship.Find("Ship Sprite");
            var sr=hull!=null?hull.GetComponent<SpriteRenderer>():null;
            float length=sr!=null&&sr.sprite!=null?sr.sprite.bounds.size.y*Mathf.Abs(hull.localScale.y):5f;
            float width=sr!=null&&sr.sprite!=null?sr.sprite.bounds.size.x*Mathf.Abs(hull.localScale.x):length*.7f;
            if(chargeGlow==null){
                chargeGlow=CreateChargeRenderer("RD charging glow",sr!=null?sr.sortingOrder-1:0);
                chargeParticles=new SpriteRenderer[24];
                for(int i=0;i<chargeParticles.Length;i++)chargeParticles[i]=CreateChargeRenderer("RD converging energy",20);
            }
            chargeGlow.gameObject.SetActive(true);
            chargeGlow.transform.localPosition=new Vector3(0,.02f,0);
            chargeGlow.transform.localScale=new Vector3(Mathf.Max(width*2.8f,length*1.4f),length*2.5f,1);
            chargeGlow.color=new Color(.38f,.67f,1f,Mathf.Lerp(.07f,.32f,progress));
            for(int i=0;i<chargeParticles.Length;i++){
                var p=chargeParticles[i];
                float cycle=chargeClock*(.85f+(i%5)*.11f)+i*.618034f;
                float t=cycle-Mathf.Floor(cycle);
                float angle=i*2.399963f+Mathf.Floor(cycle)*1.731f;
                float radius=length*Mathf.Lerp(2.1f,.12f,t*t);
                Vector3 direction=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                p.gameObject.SetActive(i<8+Mathf.RoundToInt(progress*16f));
                p.transform.localPosition=direction*radius+Vector3.up*.8f;
                p.transform.localRotation=Quaternion.LookRotation(Vector3.up,-direction);
                float size=Mathf.Max(.13f,length*.045f);
                p.transform.localScale=new Vector3(size,size*Mathf.Lerp(1.2f,4f,t),1);
                float alpha=Mathf.Sin(t*Mathf.PI)*Mathf.Lerp(.45f,.95f,progress);
                p.color=new Color(.65f,.85f,1f,alpha);
            }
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
