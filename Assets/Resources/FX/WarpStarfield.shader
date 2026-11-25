Shader "UniCom/WarpStarfield"
{
    Properties
    {
        _MainTex ("Starfield", 2D) = "black" {}
        _SecondTex ("Alternate starfield", 2D) = "black" {}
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
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _SecondTex;
            float4 _MainTex_ST, _BaseColor, _WarpDirection, _WarpCenter;
            float _WarpStrength, _ViewportAspect;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata v) { v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv; return o; }
            float3 sampleStars(float2 uv)
            {
                float2 tile = floor(uv);
                float choice = frac(sin(dot(tile,float2(127.1,311.7)))*43758.5453);
                float2 local = frac(uv);
                return choice < 0.5 ? tex2D(_MainTex,local).rgb : tex2D(_SecondTex,local).rgb;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 aspect = float2(max(0.01,_ViewportAspect),1);
                float2 dir = normalize(_WarpDirection.xy + float2(0,0.00001));
                float2 side = float2(-dir.y,dir.x);
                float2 p = (i.uv-_WarpCenter.xy)*aspect;
                float along = dot(p,dir), across = dot(p,side);
                float envelope = exp(-along*along*12-across*across*35);
                float strength = _WarpStrength;
                // Inverse mapping: pull samples toward the axis to displace stars outward.
                float2 warped = p - side*across*envelope*strength*0.72;
                warped += dir*envelope*strength*(0.055 + along*0.32);
                float2 uv = (warped/aspect+_WarpCenter.xy)*_MainTex_ST.xy+_MainTex_ST.zw;
                float3 baseColor = sampleStars(uv);
                if (strength < 0.001) return float4(baseColor*_BaseColor.rgb,1);
                float2 streak = dir/aspect*_MainTex_ST.xy*(0.035+0.11*strength)*strength;
                float3 trail = baseColor;
                // Directional max-filter preserves bright star cores instead of blurring them away.
                [unroll] for (int k=1;k<=16;k++)
                {
                    float t=k/16.0;
                    trail=max(trail,sampleStars(uv+streak*t)*(1-t*0.83));
                }
                return float4(lerp(baseColor,trail,strength)*_BaseColor.rgb,1);
            }
            ENDCG
        }
    }
    Fallback Off
}
