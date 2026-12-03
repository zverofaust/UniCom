Shader "UniCom/Planet Colony Overlay"
{
    Properties
    {
        [PerRendererData] _MainTex ("Planet", 2D) = "white" {}
        _Colony1 ("Colony Level 1", 2D) = "gray" {}
        _Colony2 ("Colony Level 2", 2D) = "gray" {}
        _Colony3 ("Colony Level 3", 2D) = "gray" {}
        _Colony4 ("Colony Level 4", 2D) = "gray" {}
        _Colony5 ("Colony Level 5", 2D) = "gray" {}
        _ColonyCount ("Colony Level", Range(0,5)) = 0
        _OverlayStrength ("Overlay Strength", Range(0,1)) = 0.55
        _Color ("Tint", Color) = (1,1,1,1)
        _Defocus ("Defocus Strength", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "PlanetSurface.cginc"
            sampler2D _MainTex, _Colony1, _Colony2, _Colony3, _Colony4, _Colony5;
            fixed4 _Color;
            float _ColonyCount, _OverlayStrength, _Defocus;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }
            fixed3 ApplyOverlay(fixed3 baseRgb, fixed4 layer)
            {
                // Photoshop Overlay: multiply below mid-grey, screen above.
                // Blend the result using the overlay PNG's original alpha.
                // Photoshop-style Overlay operates on display-encoded RGB.
                // Unity samples sRGB textures as linear in Linear projects.
                #ifndef UNITY_COLORSPACE_GAMMA
                baseRgb = LinearToGammaSpace(baseRgb);
                layer.rgb = LinearToGammaSpace(layer.rgb);
                #endif
                fixed3 result = lerp(2.0 * baseRgb * layer.rgb,
                    1.0 - 2.0 * (1.0 - baseRgb) * (1.0 - layer.rgb),
                    step(0.5, baseRgb));
                fixed3 blended = lerp(baseRgb, saturate(result),
                    saturate(layer.a * _OverlayStrength));
                #ifndef UNITY_COLORSPACE_GAMMA
                blended = GammaToLinearSpace(blended);
                #endif
                return blended;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                // Terrain and colonies turn together under the fixed day/night mask.
                float2 uv = PlanetSpinUV(i.uv);
                float blur = PlanetBlurRadius(length(i.uv - .5), PLANET_LIMB, _Defocus);
                fixed4 planet = PlanetBlur(_MainTex, uv, blur) * i.color;
                fixed3 rgb = planet.rgb;
                if (_ColonyCount >= 1) rgb = ApplyOverlay(rgb, PlanetBlur(_Colony1, uv, blur));
                if (_ColonyCount >= 2) rgb = ApplyOverlay(rgb, PlanetBlur(_Colony2, uv, blur));
                if (_ColonyCount >= 3) rgb = ApplyOverlay(rgb, PlanetBlur(_Colony3, uv, blur));
                if (_ColonyCount >= 4) rgb = ApplyOverlay(rgb, PlanetBlur(_Colony4, uv, blur));
                if (_ColonyCount >= 5) rgb = ApplyOverlay(rgb, PlanetBlur(_Colony5, uv, blur));
                return fixed4(rgb, planet.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
