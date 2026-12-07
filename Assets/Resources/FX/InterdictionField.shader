// Interdiction field (#78): a huge, nearly invisible glass sphere seen from above. Swirling scanline
// refraction flows over it, hexagons show faintly where arcing energy lights them (barely, where the streaks cross them),
// a very soft reflection sits inside a faint rippling rim, and now and then energy arcs. Deliberately subtle. Premultiplied blending
// lets the glass dim the starfield slightly while its light is added on top.
Shader "UniCom/InterdictionField"
{
    Properties
    {
        _GlassColor ("Glass Colour", Vector) = (0.56,0.64,0.65,1)
        _EnergyColor ("Energy Colour", Vector) = (0.50,0.82,0.76,1)
        _Radius ("Field Radius", Float) = 400
        _HexSize ("Hexagon Size", Float) = 60
        _Intensity ("Overall Intensity", Float) = 1
        _ArcStrength ("Arc Strength", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent+100" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _GlassColor;
            float4 _EnergyColor;
            float _Radius;
            float _HexSize;
            float _Intensity;
            float _ArcStrength;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            //--core
            float hash(float2 p)
            {
                float3 h = frac(float3(p.x, p.y, p.x) * 0.1031);
                h += dot(h, float3(h.y, h.z, h.x) + 33.33);
                return frac((h.x + h.y) * h.z);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1.0, 0.0)), f.x),
                            lerp(hash(i + float2(0.0, 1.0)), hash(i + float2(1.0, 1.0)), f.x), f.y);
            }

            float fbm(float2 p)
            {
                return vnoise(p) * 0.55 + vnoise(p * 2.13 + 17.0) * 0.3 + vnoise(p * 4.37 + 41.0) * 0.15;
            }

            float bump(float x, float width)
            {
                float d = x / width;
                return exp(-d * d);
            }

            // xy: position inside the hexagon cell. zw: the cell centre.
            float4 hexCell(float2 q)
            {
                float2 s = float2(1.0, 1.7320508);
                float2 a = q - s * floor(q / s) - s * 0.5;
                float2 h = q - s * 0.5;
                float2 b = h - s * floor(h / s) - s * 0.5;
                float2 g = dot(a, a) < dot(b, b) ? a : b;
                return float4(g.x, g.y, q.x - g.x, q.y - g.y);
            }

            float hexEdge(float2 g)
            {
                float2 ag = abs(g);
                return 0.5 - max(dot(ag, float2(0.5, 0.8660254)), ag.x);
            }

            // Arcs and eruptions. The sphere is divided into large squares, each firing on its own clock.
            // x: brightness of the arc itself. y: surge of energy through the surface around it.
            float2 arcs(float2 p, float t, float pixelWorld)
            {
                float size = 120.0;
                float2 id = floor(p / size);
                float2 local = p - (id + 0.5) * size;
                float seed = hash(id + 3.7);
                float period = 5.0 + 6.0 * seed;
                float clock = t / period + seed * 9.0;
                float turn = fmod(floor(clock), 97.0);
                float age = frac(clock) * period;
                float life = 0.7;
                float2 pick = id + turn * float2(7.31, 3.17);
                if (age > life || hash(pick + 11.0) < 0.45) return float2(0.0, 0.0);

                float angle = hash(pick) * 6.2831853;
                float2 dir = float2(cos(angle), sin(angle));
                float2 side = float2(-dir.y, dir.x);
                float2 centre = (float2(hash(pick + 1.0), hash(pick + 2.0)) - 0.5) * size * 0.25;
                float reach = size * (0.14 + 0.15 * hash(pick + 4.0));
                float2 start = centre - dir * reach;
                float along = dot(local - start, dir);
                float u = along / (2.0 * reach);
                float across = dot(local - start, side);
                float jitter = floor(t * 18.0);
                float taper = saturate(u * (1.0 - u) * 4.0);
                float inside = step(0.0, u) * step(u, 1.0);

                float bend = (fbm(float2(along * 0.09, jitter * 3.1 + turn)) - 0.5) * 26.0
                           + (vnoise(float2(along * 0.45, jitter * 7.7)) - 0.5) * 4.0;
                float d = abs(across - bend * taper);
                float fork = (fbm(float2(along * 0.13, jitter * 5.3 + 31.0)) - 0.5) * 34.0 + (u - 0.45) * 22.0;
                float d2 = abs(across - bend * taper - fork * saturate((u - 0.45) * 3.0));

                float core = max(pixelWorld * 0.65, 0.18);
                float bolt = bump(d, core) + exp(-d / 2.0) * 0.22;
                float branch = (bump(d2, core) * 0.6 + exp(-d2 / 1.5) * 0.10) * step(0.45, u);
                float flicker = 0.55 + 0.45 * hash(float2(jitter, turn));
                float fade = saturate(age / 0.05) * saturate((life - age) / (life * 0.6));
                float arc = (bolt + branch) * inside * saturate(taper * 3.0) * fade * flicker;

                // The eruption where the arc leaves the surface.
                float from = length(local - start);
                arc += exp(-from * from / 12.0) * fade * fade * 1.2;
                float edgeFade = saturate((size * 0.5 - max(abs(local.x), abs(local.y))) / 14.0);
                float2 toArc = float2(along - clamp(along, 0.0, 2.0 * reach), across);
                float surge = exp(-dot(toArc, toArc) / 1300.0) * fade * edgeFade;
                return float2(arc * edgeFade, surge);
            }

            // uv: 0..1 across the quad. slide: shifts the refraction as the sphere travels.
            float4 field(float2 uv, float t, float2 slide)
            {
                float2 c = uv * 2.0 - 1.0;
                float r = length(c);
                float soft = max(fwidth(r), 0.00001);
                if (r >= 1.0) return float4(0.0, 0.0, 0.0, 0.0);
                float2 facing = c / max(r, 0.001);
                float nz = sqrt(saturate(1.0 - r * r));
                float2 p = c * _Radius;
                float pixelWorld = max(fwidth(p.x) + fwidth(p.y), 0.0001) * 0.7;

                // Everything on the surface is wrapped over the sphere and foreshortens towards the rim.
                float2 wrapped = c * (asin(min(r, 0.97)) / max(r, 0.001)) * _Radius;

                // Swirling refraction: fine flowing lines, twisted by two slow layers of turbulence.
                float2 base = (wrapped + slide) / 190.0;
                float2 turbulence = float2(vnoise(base + float2(t * 0.021, -t * 0.013)),
                                           vnoise(base + float2(5.2, 1.3) - float2(t * 0.017, -t * 0.024)));
                // Smooth noise and a twist that grows and shrinks across the surface give long sweeping eddies.
                float angle = (vnoise(base * 0.75 + float2(-t * 0.011, t * 0.008)) - 0.5) * 3.4;
                float2 swirled = float2(base.x * cos(angle) - base.y * sin(angle), base.x * sin(angle) + base.y * cos(angle));
                float2 twisted = lerp(base, swirled, 0.18) + (turbulence - 0.5) * 0.6;
                float flowValue = vnoise(twisted * float2(0.7, 1.6) + float2(t * 0.012, 0.0)) * 2.4
                                + twisted.y * 7.0 + twisted.x * 1.2 - t * 0.09;
                float spacing = max(fwidth(flowValue), 0.0001);
                float strand = abs(frac(flowValue) - 0.5) * 2.0;
                float strands = smoothstep(1.0 - max(spacing * 3.5, 0.28), 1.0, strand) * saturate(1.5 - spacing * 3.5);
                float fineValue = flowValue * 2.6 + vnoise(twisted * 3.0) * 0.8;
                float fineSpacing = max(fwidth(fineValue), 0.0001);
                float fine = smoothstep(0.55, 1.0, abs(frac(fineValue) - 0.5) * 2.0) * saturate(1.4 - fineSpacing * 3.0);
                // Broken into scanlines.
                float scan = lerp(1.0, 0.55 + 0.45 * sin(p.y * 2.1 - t * 5.0), saturate(1.6 - pixelWorld * 1.1));
                float swathe = smoothstep(0.26, 0.64, fbm(twisted * 0.9 + 9.0 + float2(-t * 0.016, t * 0.011)));
                float toRim = smoothstep(0.1, 0.92, r);
                float refraction = (strands * 0.80 + fine * 0.30) * scan * swathe * (0.50 + 0.50 * toRim);

                // The pattern bends a little with the refraction passing over it.
                float2 q = (wrapped + (turbulence - 0.5) * 9.0) / _HexSize;
                float pixel = max(length(fwidth(wrapped / _HexSize)) * 0.7071, 0.0001);
                float2 split = facing * pixel * (0.3 + 1.2 * r * r);
                float3 edges = float3(hexEdge(hexCell(q + split).xy), hexEdge(hexCell(q).xy), hexEdge(hexCell(q - split).xy))
                               / (pixel * 0.8);
                float3 lines = exp(-edges * edges) * saturate(1.5 - pixel * 6.0);
                float2 spark = arcs(p, t, pixelWorld) * _ArcStrength * step(r, 0.93);

                // Soft reflection inside the upper-left edge, with a weaker one opposite.
                float breathe = 0.7 + 0.6 * fbm(c * 3.5 + turbulence * 1.5);
                float depth = r - 0.89;
                float band = bump(depth, depth > 0.0 ? 0.035 : 0.15);
                float sheen = band * breathe * (smoothstep(0.50, 1.0, dot(facing, float2(-0.80, 0.60))) * 0.11
                            + smoothstep(0.62, 1.0, dot(facing, float2(0.66, -0.75))) * 0.05);

                // A faint rim that ripples and breaks up, with a second ghost edge inside it.
                float ripple = vnoise(facing * 7.0 + float2(t * 0.18, -t * 0.11)) - 0.5;
                float broken = smoothstep(0.30, 0.72, fbm(facing * 4.0 + float2(-t * 0.07, t * 0.09)));
                float width = max(soft * 1.1, 0.0020);
                float rim = bump(r - (0.990 + ripple * 0.012), width) * (0.04 + 0.15 * broken)
                          + bump(r - (0.972 - ripple * 0.020), width * 1.4) * 0.045 * (1.0 - broken);
                float veil = pow(1.0 - nz, 2.0) * saturate((1.0 - r) / 0.012);

                // At play zoom only a small, dark part of the sphere is on screen, so surface detail is lifted there.
                float nearby = 1.0 + 0.6 * saturate((1.7 - pixelWorld) / 1.2);
                float3 light = float3(0.0, 0.0, 0.0);
                light += _EnergyColor.rgb * refraction * nearby * (0.075 + 0.05 * saturate(sheen * 6.0) + 0.10 * spark.y);
                // Hexagons show faintly where arcing energy lights them, and far more faintly where a
                // passing wave of the refraction crosses them.
                float passing = smoothstep(0.05, 0.85, strand) * saturate(1.5 - spacing * 3.5) * swathe * scan;
                light += lines * _EnergyColor.rgb * (spark.y * 0.22 + passing * 0.085 * nearby);
                light += _GlassColor.rgb * (sheen + veil * (0.035 + 0.025 * turbulence.x));
                light += _EnergyColor.rgb * rim;
                light += _EnergyColor.rgb * spark.x * 0.60 + float3(1.0, 1.0, 1.0) * pow(saturate(spark.x), 3.0) * 0.5;

                float dim = 0.03 + 0.07 * veil + sheen * 0.25;
                return float4(light * _Intensity, dim * saturate((1.0 - r) / soft));
            }
            //--end

            float4 frag(v2f i) : SV_Target
            {
                // The refraction slides a little as the sphere moves across space.
                float2 slide = fmod(_WorldSpaceCameraPos.xz * 0.22, 5890.0);
                float4 colour = field(i.uv, _Time.y, slide);
                // The look is tuned as on-screen brightness. In a Linear colour project the faint values
                // would otherwise show several times brighter, so convert them. (The colours above are
                // Vectors, not Colors, so that Unity does not convert them a second time.)
                #ifndef UNITY_COLORSPACE_GAMMA
                colour.rgb = GammaToLinearSpace(colour.rgb);
                colour.a = 1.0 - pow(saturate(1.0 - colour.a), 2.2);
                #endif
                return colour;
            }
            ENDCG
        }
    }
}
