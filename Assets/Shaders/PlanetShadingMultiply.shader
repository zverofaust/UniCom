Shader "UniCom/Planet Shading Multiply"
{
    Properties
    {
        [PerRendererData] _MainTex ("Shading Mask", 2D) = "white" {}
        _Color ("Multiplier Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest LEqual
        // Destination planet RGB multiplied by the shading mask RGB.
        // Alpha is handled in the fragment shader by blending mask toward white.
        Blend DstColor Zero
        ColorMask RGB

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };
            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };
            sampler2D _MainTex;
            fixed4 _Color;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 mask = tex2D(_MainTex, i.uv) * i.color;
                // White is neutral (unchanged), black fully darkens.
                // Transparent pixels are also neutral rather than black.
                fixed3 multiplier = lerp(fixed3(1,1,1), mask.rgb, mask.a);
                return fixed4(multiplier, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
