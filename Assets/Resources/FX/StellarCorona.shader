Shader "UniCom/Stellar Corona"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _StarTint ("Stellar tint", Color) = (1,.7,.3,1)
        _Phase ("Phase", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="False" }
        Cull Off ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _StarTint;
            float _Phase;
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; };
            v2f vert(appdata v)
            {
                v2f o; o.vertex=UnityObjectToClipPos(v.vertex); o.uv=v.uv; return o;
            }
            float hash(float n) { return frac(sin(n*127.1+_Phase)*43758.5453); }
            float4 frag(v2f i):SV_Target
            {
                // Radius 1 is the stellar photosphere; the quad reaches 3.5 radii.
                float2 p=(i.uv*2-1)*3.5;
                float r=length(p);
                float angle=atan2(p.y,p.x);
                float t=_Time.y+_Phase;
                float pulse=.92+.08*sin(t*1.6)+.035*sin(t*3.1);
                float core=.76*exp(-r*r*1.45)*pulse;
                float haze=.30*exp(-r*r*.53)*pulse;
                float limb=.12*exp(-pow((r-1.04)/.34,2));
                float rays=pow(saturate(.5+.5*cos(angle*8+.35*sin(t*.42))),8);
                rays+=.45*pow(saturate(.5+.5*cos(angle*13-t*.19)),6);
                float burst=rays*.23*exp(-r*.85)*smoothstep(.25,1.0,r)*pulse;
                float wisps=0;
                [unroll] for(int j=0;j<6;j++)
                {
                    float seed=j+1;
                    float life=frac(t*(.24+.12*hash(seed+8))+hash(seed+15));
                    float direction=hash(seed)*6.2831853+floor(t*(.24+.12*hash(seed+8))+hash(seed+15))*2.399963;
                    float d=angle-direction-.24*life*sin(r*3+seed);
                    float angular=atan2(sin(d),cos(d));
                    float front=1.0+life*1.25;
                    float envelope=smoothstep(0,.13,life)*pow(1-life,2);
                    wisps+=.36*envelope*exp(-pow(angular/(.07+.10*life),2))
                        *exp(-pow((r-front)/(.15+.25*life),2));
                }
                float edge=1-smoothstep(2.65,3.45,r);
                float alpha=saturate((core+haze+limb+burst+wisps)*edge);
                float3 tint=lerp(saturate(_StarTint.rgb),float3(1,1,1),saturate(core*1.25+.15));
                return float4(tint*alpha,alpha);
            }
            ENDCG
        }
    }
}
