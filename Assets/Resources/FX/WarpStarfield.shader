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
            // Faint dust and nebula layer; values are set by StarfieldDetail.cs.
            sampler2D _DetailMasks;
            float4 _DetailCell; // cell x, cell y, seed, strength
            float4 _DetailView; // offset in the cell, viewport size in cells
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata v) { v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv; return o; }
            float3 sampleStars(float2 uv)
            {
                return tex2D(_MainTex,uv).rgb;
            }
            float4 detailHash(float2 p)
            {
                float4 p4 = frac(p.xyxy*float4(.1031,.1030,.0973,.1099));
                p4 += dot(p4,p4.wzxy+33.33);
                return frac((p4.xxyz+p4.yzzw)*p4.zywx);
            }
            // Every cell holds a cloud: dust, or rarely a nebula. Returns linear light to add. A cloud reaches at most one cell from its cell center,
            // so the four nearest cells are enough.
            float3 starfieldDetail(float2 viewUV, float2 pixel)
            {
                if (_DetailCell.w < 0.001) return 0;
                float2 coord = _DetailView.xy+(viewUV-0.5)*_DetailView.zw;
                float2 first = floor(coord-0.5);
                float3 tint = 0;
                for (int n=0;n<4;n++)
                {
                    float2 cell = first+float2(n%2,n/2);
                    float2 seeded = _DetailCell.xy+cell+_DetailCell.z*float2(1.37,2.11);
                    float4 h = detailHash(seeded);
                    bool nebula = h.x > 0.97;
                    float4 k = detailHash(seeded+57.3);
                    float2 local = coord-(cell+0.5+(h.yz-0.5)*0.6);
                    local /= lerp(0.35,0.7,h.w);
                    if (dot(local,local) >= 1) continue;
                    float s, c;
                    sincos(k.x*6.2831853,s,c);
                    local = float2(c*local.x-s*local.y, s*local.x+c*local.y);
                    float4 masks = tex2Dlod(_DetailMasks,float4(local*0.5+0.5,0,0));
                    float4 channel = float4(k.z<0.25, k.z>=0.25&&k.z<0.5, k.z>=0.5&&k.z<0.75, k.z>=0.75);
                    // Peak brightness in screen (sRGB) levels above black.
                    float3 color = nebula ? float3(17,14,26)/255 : float3(15,14,12)/255;
                    tint += color*dot(masks,channel)*lerp(0.4,1,k.y);
                }
                if (dot(tint,tint) <= 0) return 0;
                // Dither by one screen level to hide banding in such dark gradients.
                float dither = frac(52.9829189*frac(dot(pixel,float2(0.06711056,0.00583715))))-0.5;
                tint = max(0,tint*_DetailCell.w+dither/255*_DetailCell.w);
                #ifndef UNITY_COLORSPACE_GAMMA
                tint = GammaToLinearSpace(tint);
                #endif
                return tint;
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
                float3 detail = starfieldDetail(i.uv,i.pos.xy);
                if (strength < 0.001) return float4(baseColor*_BaseColor.rgb+detail,1);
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
                return float4(lerp(baseColor,trail,strength)*_BaseColor.rgb+detail,1);
            }
            ENDCG
        }
    }
    Fallback Off
}
