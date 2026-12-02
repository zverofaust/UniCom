Shader "UniCom/Stellar Atmosphere"
{
    Properties
    {
        _Dust ("Protostar dust", Float) = 0
        _DustScroll ("Disk flow", Vector) = (0,0,0,0)
        _DustTwist ("Disk twist", Float) = 0
        _Radiation ("Neutron haze", Float) = 0
        _RadiationRadius ("Radiation system radius", Float) = 23000
        _BeamEnabled ("Beam active", Float) = 0
        _BeamCos ("Beam edge", Float) = .9961947
        _Aspect ("Viewport aspect", Float) = 1
        _Clock ("Atmosphere clock", Float) = 0
        _PlaneOrigin ("Flight plane origin", Vector) = (0,0,0,0)
        _PlaneU ("Flight plane U", Vector) = (1,0,0,0)
        _PlaneV ("Flight plane V", Vector) = (0,1,0,0)
        _BeamAxis ("Gamma beam axis", Vector) = (0,1,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Overlay+100" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest Always
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Dust,_Radiation,_BeamEnabled,_BeamCos,_Aspect,_Clock;
            float4 _PlaneOrigin,_PlaneU,_PlaneV,_BeamAxis,_DustScroll;
            float _DustTwist,_RadiationRadius;
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; };
            v2f vert(appdata v)
            {
                v2f o; o.vertex=UnityObjectToClipPos(v.vertex); o.uv=v.uv; return o;
            }
            float hash(float2 p)
            {
                p=frac(p*float2(123.34,456.21));
                p+=dot(p,p+45.32);
                return frac(p.x*p.y);
            }
            float noise2(float2 p)
            {
                float2 i=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            float clouds(float2 p)
            {
                float n=0, a=.56;
                [unroll] for(int j=0;j<4;j++)
                {
                    n+=a*noise2(p);
                    p=mul(float2x2(1.6,-1.2,1.2,1.6),p)+19.3;
                    a*=.48;
                }
                return n;
            }
            float4 frag(v2f i):SV_Target
            {
                float2 p=(i.uv-.5)*float2(_Aspect,1);
                float t=_Clock;
                float cs=cos(_DustTwist),sn=sin(_DustTwist);
                float2 rotated=mul(float2x2(cs,-sn,sn,cs),p);
                float2 dustP=rotated+_DustScroll.xy;
                float2 flowing=lerp(p+float2(t*.022,-t*.009),dustP,saturate(_Dust*2));
                float cloud=clouds(flowing*3.6);
                float wisps=clouds(lerp(p+float2(-t*.035,t*.016),rotated+_DustScroll.xy*1.65,saturate(_Dust*2))*9.0);
                float grain=noise2(dustP*210);
                float edge=saturate(dot(p/float2(max(_Aspect,1),1),p/float2(max(_Aspect,1),1))*2.6);
                float dustAlpha=_Dust*saturate(.13+.40*cloud+.075*wisps+.035*grain+.045*edge);
                float3 dustColor=lerp(float3(.20,.115,.105),float3(.68,.43,.30),saturate(cloud+.14*wisps));
                float2 cell=(rotated+_DustScroll.xy*2.4)*95;
                float mote=hash(floor(cell));
                float2 offset=frac(cell)-float2(hash(floor(cell)+3),hash(floor(cell)+11));
                float speck=(1-smoothstep(.025,.09,length(offset)))*step(.93,mote);
                dustAlpha=saturate(dustAlpha+_Dust*speck*.12);
                float2 plane=_PlaneOrigin.xy+i.uv.x*_PlaneU.xy+i.uv.y*_PlaneV.xy;
                float r=length(plane);
                // Radiation is a smooth, radially travelling field, not tinted dust.
                // Sample real flight-plane distance to retain direction when the
                // source is offscreen and avoid motion tied to the camera or zoom.
                float dist=r*_RadiationRadius;
                float2 radial=plane/max(r,.000001);
                float angularBlend=dist/(dist+120.0);
                float warp=(radial.x*.85+radial.y*.55+radial.x*radial.y*.65)*angularBlend;
                // Overlapping broad wavelengths and slightly different velocities
                // prevent evenly spaced, hard-edged rings or particulate structure.
                float waveA=.5+.5*sin((dist-t*33.0)*.018+warp*1.6);
                float waveB=.5+.5*sin((dist-t*51.0)*.0075-warp*2.3+1.2);
                float waveC=.5+.5*sin((dist-t*24.0)*.0038+warp*3.1+2.4);
                float field=.46*waveA+.34*waveB+.20*waveC;
                float blueAlpha=_Radiation*(.032+.12*field);
                float3 blueColor=lerp(float3(.085,.13,.34),float3(.19,.43,.66),waveB);
                blueColor=lerp(blueColor,float3(.34,.23,.57),waveC*.32);
                blueColor=lerp(blueColor,float3(.26,.57,.72),waveA*.22);
                float aim=abs(dot(plane/max(r,.000001),_BeamAxis.xy));
                // Soft, visible approach edges and a narrower luminous core.
                // The inner edge coincides with the actual damaging cone.
                float cone=smoothstep(_BeamCos-.011,_BeamCos,aim);
                float core=smoothstep(_BeamCos,.9998,aim);
                float beam=_BeamEnabled*(1-smoothstep(.97,1.0,r))*saturate(cone*.14+core*.23);
                float beamTexture=.74+.26*noise2(plane*80+float2(t*.55,0));
                beam*=beamTexture;
                float3 beamColor=lerp(float3(.19,.39,.85),float3(.64,.86,1),core);
                float3 rgb=dustColor*dustAlpha;
                float alpha=dustAlpha;
                rgb=blueColor*blueAlpha+rgb*(1-blueAlpha);
                alpha=blueAlpha+alpha*(1-blueAlpha);
                rgb=beamColor*beam+rgb*(1-beam);
                alpha=beam+alpha*(1-beam);
                return float4(rgb,alpha);
            }
            ENDCG
        }
    }
}
