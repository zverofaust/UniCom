Shader "UniCom/Colony Night Lights"
{
    Properties
    {
        [PerRendererData] _MainTex ("Planet Shape", 2D) = "white" {}
        _Colony1 ("Colony 1", 2D) = "black" {}
        _Colony2 ("Colony 2", 2D) = "black" {}
        _Colony3 ("Colony 3", 2D) = "black" {}
        _Colony4 ("Colony 4", 2D) = "black" {}
        _Colony5 ("Colony 5", 2D) = "black" {}
        _ColonyCount ("Colony Level", Range(0,5)) = 0
        _LightStrength ("Night Light Strength", Range(0,1)) = 0.25
        _Defocus ("Defocus Strength", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend One One
        ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "PlanetSurface.cginc"
            sampler2D _MainTex, _Colony1, _Colony2, _Colony3, _Colony4, _Colony5;
            float _ColonyCount, _LightStrength, _Defocus;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }
            fixed3 Lights(fixed4 c)
            {
                // Only the brightest pixels glow; dark terrain/infrastructure
                // remains integrated into the planet through Overlay blending.
                fixed luminance = dot(c.rgb, fixed3(0.2126, 0.7152, 0.0722));
                return c.rgb * c.a * smoothstep(0.65, 0.95, luminance);
            }
            fixed4 frag(v2f i) : SV_Target
            {
                // Same spin and defocus as the surface. Each point is thresholded
                // before averaging, so small lights soften instead of vanishing.
                float2 uv = PlanetSpinUV(i.uv);
                float blur = PlanetBlurRadius(length(i.uv - .5), PLANET_LIMB, _Defocus);
                fixed3 light = 0;
                float total = 0;
                [loop]
                for (int tap = 0; tap < PLANET_TAPS; tap++)
                {
                    float2 at = uv + PlanetTapOffset(tap) * blur;
                    float weight = PlanetTapWeight(tap);
                    total += weight;
                    if (_ColonyCount >= 1) light += Lights(PlanetSample(_Colony1, at)) * weight;
                    if (_ColonyCount >= 2) light += Lights(PlanetSample(_Colony2, at)) * weight;
                    if (_ColonyCount >= 3) light += Lights(PlanetSample(_Colony3, at)) * weight;
                    if (_ColonyCount >= 4) light += Lights(PlanetSample(_Colony4, at)) * weight;
                    if (_ColonyCount >= 5) light += Lights(PlanetSample(_Colony5, at)) * weight;
                }
                light *= _LightStrength * PlanetBlur(_MainTex, uv, blur).a / total;
                return fixed4(light, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
