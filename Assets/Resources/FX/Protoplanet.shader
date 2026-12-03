Shader "UniCom/Protoplanet"
{
    Properties
    {
        [PerRendererData] _MainTex ("Protoplanet", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Assets/Shaders/PlanetSurface.cginc"

            sampler2D _MainTex;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p*float2(123.34,456.21));
                p += dot(p,p+45.32);
                return frac(p.x*p.y);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(Hash(cell),Hash(cell+float2(1,0)),f.x),
                            lerp(Hash(cell+float2(0,1)),Hash(cell+1),f.x),f.y);
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 p = i.uv-.5;
                float r = length(p);
                float time = _Time.y;

                // Rotate the painted globe as a solid body. Bounded shear beyond
                // its limb moves the painted dust and debris without winding them up.
                float outsideLimb = smoothstep(.33,.44,r);
                float shear = .20*sin(time*.023+(r-.33)*17) - .20*sin((r-.33)*17);
                float2 artUV = PlanetRotate(p,-time*PLANET_SPIN_SPEED+outsideLimb*shear)+.5;
                // The globe defocuses toward its limb (about .33 here); the painted
                // dust and debris beyond it return to the slight central softness.
                float blur = lerp(PlanetBlurRadius(r,.33,1), PlanetBlurRadius(0,.33,1),
                    smoothstep(.33,.40,r));
                float4 art = PlanetBlur(_MainTex,artUV,blur);

                // Two softly masked, elongated noise fields drift around the globe.
                float2 flow = PlanetRotate(p,-time*.044+r*13);
                float broad = Noise(flow*10+float2(r*22,0));
                float fine = Noise(PlanetRotate(p,-time*.058+r*19)*23+float2(0,r*36));
                float envelope = smoothstep(.32,.36,r)*(1-smoothstep(.43,.495,r));
                float wisps = envelope*.16*smoothstep(.46,.82,.64*broad+.36*fine);
                float3 dustColor = float3(.48,.25,.13);

                float visibleDust = wisps*(1-art.a);
                float alpha = art.a+visibleDust;
                float3 rgb = art.rgb*art.a+dustColor*visibleDust;
                return float4(rgb*i.color.rgb*i.color.a,alpha*i.color.a);
            }
            ENDCG
        }
    }
}
