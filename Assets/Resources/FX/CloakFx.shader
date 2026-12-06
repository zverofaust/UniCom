// Cloaked-ship look (#76): a dark, faint ship whose art ripples like heat haze.
// _Progress (0..1) sweeps the cloak from nose to tail. The front creeps unevenly: bright raised detail
// cloaks a little ahead, dark sunken detail and noisy patches lag behind, with a thin glow along the front.
// URP has no grab pass, so it warps the ship's own art rather than the space behind it.
Shader "UniCom/CloakFx"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _CloakTint ("Cloak Tint", Color) = (0.10,0.17,0.24,1)
        _FrontGlow ("Front Glow", Color) = (0.45,0.85,1,1)
        _Body ("Body Visibility", Float) = 0.16
        _Edge ("Edge Glow", Float) = 0.35
        _Progress ("Sweep Progress", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _CloakTint;
            fixed4 _FrontGlow;
            float _Body;
            float _Edge;
            float _Progress;

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            float hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x),
                            lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _Time.y;
                float2 uv0 = i.uv;
                float2 uv = uv0;

                // Slow waves bend the art.
                float wave = sin(uv.y * 45.0 + t * 3.0) * 0.5 + sin(uv.x * 33.0 - t * 2.0 + uv.y * 12.0) * 0.5;
                uv.x += wave * 0.010;
                uv.y += cos(uv.x * 40.0 + t * 2.5) * 0.005;

                fixed4 raw = tex2D(_MainTex, uv0);
                fixed4 c = tex2D(_MainTex, uv);
                float a = c.a * i.color.a;

                // Faint outline from the neighbouring pixels so the shape still reads.
                float2 px = _MainTex_TexelSize.xy * 1.5;
                float around = tex2D(_MainTex, uv + float2(px.x, 0)).a + tex2D(_MainTex, uv - float2(px.x, 0)).a
                             + tex2D(_MainTex, uv + float2(0, px.y)).a + tex2D(_MainTex, uv - float2(0, px.y)).a;
                float edge = saturate(c.a - around * 0.25) * 1.6;

                float body = _Body * (0.8 + 0.2 * wave);
                float3 cloakRgb = lerp(c.rgb * 0.3, _CloakTint.rgb, 0.6) * body + _CloakTint.rgb * 2.0 * edge * _Edge;
                float cloakA = a * (body + edge * _Edge);

                // Sweep: nose (top of the art) first. Raised bright detail leads, sunken dark detail and
                // noisy patches lag, so the front follows the hull instead of being a straight line.
                float lum = dot(raw.rgb, float3(0.30, 0.59, 0.11));
                float lag = -lum * 0.12 + (vnoise(uv0 * float2(9.0, 15.0)) - 0.5) * 0.16 + (vnoise(uv0 * 40.0) - 0.5) * 0.05;
                float front = _Progress * 1.5 - 0.25;
                float d = front - ((1.0 - uv0.y) + lag);
                float cloaked = smoothstep(0.0, 0.025, d);
                float band = smoothstep(-0.015, 0.01, d) * (1.0 - smoothstep(0.01, 0.075, d));

                float3 origRgb = raw.rgb * i.color.rgb * raw.a * i.color.a;
                float origA = raw.a * i.color.a;
                float3 rgb = lerp(origRgb, cloakRgb * a, cloaked) + _FrontGlow.rgb * band * origA * 1.1;
                float alpha = lerp(origA, cloakA, cloaked);
                return fixed4(rgb, alpha);
            }
            ENDCG
        }
    }
}
