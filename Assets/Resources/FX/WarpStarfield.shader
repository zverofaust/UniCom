Shader "UniCom/WarpStarfield"
{
    Properties
    {
        _MainTex ("Starfield", 2D) = "black" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _WarpStrength ("Warp strength", Range(0,1)) = 0
        _WarpDirection ("Direction", Vector) = (0,1,0,0)
        _WarpCenter ("Center", Vector) = (0.5,0.5,0,0)
        _ViewportAspect ("Aspect", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Opaque" }
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _MainTex_ST, _BaseColor, _WarpDirection, _WarpCenter;
            float _WarpStrength, _ViewportAspect;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata v) { v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv; return o; }
            float3 sampleStars(float2 uv)
            {
                return tex2D(_MainTex,uv).rgb;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 aspect = float2(max(0.01,_ViewportAspect),1);
                float2 dir = normalize(_WarpDirection.xy + float2(0,0.00001));
                float2 side = float2(-dir.y,dir.x);
                float2 p = (i.uv-_WarpCenter.xy)*aspect;
                float along = dot(p,dir), across = dot(p,side);
                float envelope = exp(-along*along*7-across*across*18);
                float strength = _WarpStrength;
                // Inverse mapping: pull samples toward the axis to displace stars outward.
                float2 warped = p - side*across*envelope*strength*0.92;
                warped += dir*envelope*strength*(0.12 + along*0.65);
                float2 uv = (warped/aspect+_WarpCenter.xy)*_MainTex_ST.xy+_MainTex_ST.zw;
                float3 baseColor = sampleStars(uv);
                if (strength < 0.001) return float4(baseColor*_BaseColor.rgb,1);
                float2 streak = dir/aspect*_MainTex_ST.xy*(0.035+0.11*strength)*strength;
                float3 trail = baseColor;
                // Directional max-filter preserves bright star cores instead of blurring them away.
                // Keep adjacent samples within one source texel, even when zoomed out.
                // Bound the work per pixel and shorten the trail only when necessary.
                const int maxSamples = 64;
                float texelLength = length(streak * _MainTex_TexelSize.zw);
                streak *= min(1.0, maxSamples / max(1.0, texelLength));
                int samples = (int)clamp(ceil(texelLength), 1.0, (float)maxSamples);
                [loop] for (int k=1;k<=samples;k++)
                {
                    float t=(float)k/(float)samples;
                    trail=max(trail,tex2Dlod(_MainTex,float4(uv+streak*t,0,0)).rgb*(1-t*0.83));
                }
                return float4(lerp(baseColor,trail,strength)*_BaseColor.rgb,1);
            }
            ENDCG
        }
    }
    Fallback Off
}
