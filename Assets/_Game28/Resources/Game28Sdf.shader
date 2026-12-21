// Game28 UI shapes drawn analytically per pixel (signed distance fields), so edges are crisp at any resolution.
// One material draws every shape; the shape and its parameters travel in the vertices (written by SdfGraphic):
//   color    : fill colour rgb; its alpha is the group alpha (CanvasGroup). The fill alpha itself is uv0.z
//   uv0      : (u, v, fill alpha, second colour packed as r*65536+g*256+b, or -1 for none); u,v run 0..1 (v = 0 at the bottom)
//   uv1      : (width px, height px, shape id, line width px)   sizes are in canvas pixels
//   uv2      : line colour (rgba)
//   uv3      : shape parameters (see each shape)
// Shapes: 0 rounded rect, 1 plaque (square or chamfered, border drawn on the straight edges only), 2 disc or ring,
//         3 table (all four themes), 4 sunburst, 5 soft shadow, 6 radial gradient, 7 textured disc, 8 textured card face, 9 dashed rounded rect,
//         10 room backdrop, 11 observatory moons, 12 heirloom centre, 13 tournament mat, 14 start-screen tile (4-stop gradient + sheen),
//         15 start-screen sunburst rays.
Shader "Game28/UI/Sdf"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                float4 uv2 : TEXCOORD2;
                float4 uv3 : TEXCOORD3;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                nointerpolation float4 info : TEXCOORD1;
                nointerpolation float4 lineCol : TEXCOORD2;
                nointerpolation float4 prm : TEXCOORD3;
                nointerpolation float4 col2 : TEXCOORD4;
                float4 world : TEXCOORD5;
            };

            sampler2D _MainTex;
            float4 _ClipRect;

            v2f vert(appdata v)
            {
                v2f o;
                o.world = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv0.xy;
                o.info = v.uv1;
                o.prm = v.uv3;
                // vertex alpha carries only the CanvasGroup / renderer alpha. The fill alpha is uv0.z and the second colour is packed
                // as r*65536 + g*256 + b in uv0.w (negative = none). Normals and tangents are NOT used: the canvas rescales them.
                o.color = float4(v.color.rgb, v.uv0.z * v.color.a);
                o.lineCol = float4(v.uv2.rgb, v.uv2.a * v.color.a);
                float pk = v.uv0.w;
                float pr = floor(pk / 65536.0);
                float pg = floor((pk - pr * 65536.0) / 256.0);
                float pb = pk - pr * 65536.0 - pg * 256.0;
                o.col2 = pk < 0.0 ? float4(0, 0, 0, -1.0) : float4(pr, pg, pb, 255.0) / 255.0 * float4(1, 1, 1, v.color.a);
                return o;
            }

            // ---------------------------------------------------------------- helpers
            float Cov(float d)
            {
                float w = fwidth(d);
                return saturate(0.5 - d / max(w, 1e-5));
            }

            float SdBox(float2 p, float2 h)
            {
                float2 q = abs(p) - h;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0);
            }

            float SdRBox(float2 p, float2 h, float r)
            {
                r = min(r, min(h.x, h.y));
                float2 q = abs(p) - h + r;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            void Over(inout float3 c, inout float a, float3 sc, float sa)
            {
                float ao = sa + a * (1.0 - sa);
                c = ao > 1e-5 ? (sc * sa + c * a * (1.0 - sa)) / ao : c;
                a = ao;
            }

            float3 Hex(float r, float g, float b) { return float3(r, g, b) / 255.0; }

            // distance to the velvet felt outline (rectangle with 50% / 24% elliptical corners), pos is y up
            float FeltD(float2 p, float2 hf, float ry)
            {
                float2 q = abs(p);
                float yp = max((q.y - (hf.y - ry)) / ry, 0.0);
                float xn = q.x / hf.x;
                float F = sqrt(xn * xn + yp * yp);
                float2 g = yp > 0.0 ? float2(xn / (hf.x * max(F, 1e-4)), yp / (ry * max(F, 1e-4))) : float2(1.0 / hf.x, 0.0);
                return (F - 1.0) / max(length(g), 1e-6);
            }

            // ---------------------------------------------------------------- shapes
            float4 ShapeRounded(float2 pos, v2f i)
            {
                float2 h = i.info.xy * 0.5;
                float r = i.prm.x;
                float d = SdRBox(pos, h, r);
                float cov = Cov(d);
                float lw = i.info.w;
                float4 fill = i.col2.a < 0.0 ? i.color : lerp(i.col2, i.color, i.uv.y);   // optional vertical gradient (top = fill, bottom = second colour)
                float4 lc = i.lineCol;
                float inner = lw > 0.0 ? 1.0 - Cov(SdRBox(pos, h - lw, max(r - lw, 0.0))) : 0.0;
                float4 c = lerp(fill, lc, inner);
                // double rule (Heirloom): prm.y = gap inside the border, prm.z = width of a second hairline
                if (i.prm.z > 0.0 && lw > 0.0)
                {
                    float o = lw + i.prm.y;
                    float ring = Cov(SdRBox(pos, h - o, max(r - o, 0.0)))
                               * (1.0 - Cov(SdRBox(pos, h - o - i.prm.z, max(r - o - i.prm.z, 0.0))));
                    c = lerp(c, lc, ring);
                }
                c.a *= cov;
                return c;
            }

            float4 ShapePlaque(float2 pos, v2f i)
            {
                float2 h = i.info.xy * 0.5;
                float cut = i.prm.x;
                float d = SdBox(pos, h);
                if (cut > 0.0)
                    d = max(d, (abs(pos.x) + abs(pos.y) - (h.x + h.y - cut)) * 0.70710678);
                float cov = Cov(d);
                float lw = i.info.w;
                float di = SdBox(pos, h - lw);
                // prm.y = 1: the border follows the cut corners too (the sheets); otherwise only the straight edges get one
                if (cut > 0.0 && i.prm.y > 0.5)
                    di = max(di, (abs(pos.x) + abs(pos.y) - (h.x + h.y - cut) + lw * 1.41421356) * 0.70710678);
                float inner = lw > 0.0 ? 1.0 - Cov(di) : 0.0;
                float4 fill = i.col2.a < 0.0 ? i.color : lerp(i.col2, i.color, i.uv.y);   // vertical gradient: top = fill colour, bottom = second colour
                float4 c = lerp(fill, i.lineCol, inner);
                c.a *= cov;
                return c;
            }

            float4 ShapeDisc(float2 pos, v2f i)
            {
                float R = i.prm.x > 0.0 ? i.prm.x : min(i.info.x, i.info.y) * 0.5;
                float d = length(pos) - R;
                float cov = Cov(d);
                float lw = i.info.w;
                float inner = lw > 0.0 ? 1.0 - Cov(d + lw) : 0.0;
                float4 c = lerp(i.color, i.lineCol, inner);
                c.a *= cov;
                return c;
            }

            float4 ShapeShadow(float2 pos, v2f i)
            {
                float blur = max(i.prm.x, 0.01);
                float2 h = float2(i.prm.y, i.prm.z) * 0.5;
                float d = SdRBox(pos, h, i.prm.w);
                float a = 1.0 - smoothstep(-blur, blur, d);
                return float4(i.color.rgb, i.color.a * a);
            }

            float4 ShapeRadial(float2 pos, v2f i)
            {
                // prm = (centre x, centre y from top, radius x, radius y) as fractions of the rect; info.w = stop of the second colour
                float2 sz = i.info.xy;
                float2 uv = float2(i.uv.x, 1.0 - i.uv.y);
                float2 q = (uv - i.prm.xy) / i.prm.zw;
                float t = saturate(length(q) / max(i.info.w, 1e-4));
                float4 c = lerp(i.color, i.lineCol, t);
                return c;
            }

            float4 ShapeTexDisc(float2 pos, v2f i)
            {
                float R = min(i.info.x, i.info.y) * 0.5;
                float cov = Cov(length(pos) - R);
                float4 t = tex2D(_MainTex, i.uv);
                float3 rgb = lerp(i.col2.rgb, t.rgb, t.a);
                return float4(rgb * i.color.rgb, cov * i.color.a);
            }

            float4 ShapeTexCard(float2 pos, v2f i)
            {
                float4 t = tex2D(_MainTex, i.uv);
                float g = dot(t.rgb, float3(0.299, 0.587, 0.114));
                float3 rgb = lerp(float3(g, g, g), t.rgb, i.prm.y) * i.prm.x;
                return float4(rgb * i.color.rgb, t.a * i.color.a);
            }

            float4 ShapeDashed(float2 pos, v2f i)
            {
                float2 h = i.info.xy * 0.5;
                float lw = i.info.w;
                float d = SdRBox(pos, h, i.prm.x);
                float ring = Cov(d) * (1.0 - Cov(SdRBox(pos, h - lw, max(i.prm.x - lw, 0.0))));
                float t = (abs(pos.x) / h.x > abs(pos.y) / h.y) ? pos.y : pos.x;
                float period = i.prm.y + i.prm.z;
                float f = frac(t / period) * period;
                float dashCov = saturate((i.prm.y - f) / max(fwidth(t), 1e-4) + 0.5) * saturate(f / max(fwidth(t), 1e-4) + 0.5);
                return float4(i.color.rgb, i.color.a * ring * dashCov);
            }

            // The table of each theme. prm = (margin px, cqw px, theme id, grain). Rails, shadow, felt gradient and the gold lines on the felt
            // are the artifact's box-shadow stacks and radial gradients (--rail, --felt, .felt-tool).
            float4 ShapeVelvet(float2 pos, v2f i)
            {
                float m = i.prm.x;
                float cq = i.prm.y;
                int th = (int)(i.prm.z + 0.5);
                float grain = i.prm.w;
                float2 hf = i.info.xy * 0.5 - m;
                float ry = 0.48 * hf.y;
                float d = FeltD(pos, hf, ry);

                float3 col = float3(0, 0, 0);
                float a = 0.0;

                // soft shadow (offset y, blur, spread, alpha)
                float4 sh = th == 0 ? float4(2.0, 8.0, 6.0, 0.75) : th == 1 ? float4(2.0, 7.0, 6.0, 0.6) : th == 2 ? float4(1.5, 6.0, 5.0, 0.6) : float4(2.0, 8.0, 6.0, 0.75);
                float dS = FeltD(pos + float2(0.0, sh.x * cq), hf, ry) - sh.z * cq;
                Over(col, a, float3(0, 0, 0), sh.w * (1.0 - smoothstep(-sh.y * cq, sh.y * cq, dS)));

                // rail bands, outermost first
                if (th == 0)
                {
                    Over(col, a, Hex(138, 100, 39), Cov(d - 5.8 * cq));
                    Over(col, a, Hex(14, 3, 5), Cov(d - 5.4 * cq));
                    Over(col, a, Hex(216, 177, 95), Cov(d - 1.45 * cq));
                    Over(col, a, Hex(122, 84, 32), Cov(d - 1.0 * cq));
                    Over(col, a, Hex(240, 207, 126), Cov(d - 0.45 * cq));
                }
                else if (th == 1)
                {
                    Over(col, a, Hex(42, 23, 11), Cov(d - 5.0 * cq));
                    Over(col, a, Hex(90, 56, 31), Cov(d - 4.6 * cq));
                    Over(col, a, Hex(10, 14, 11), Cov(d - 0.4 * cq));
                }
                else if (th == 2)
                {
                    Over(col, a, Hex(48, 53, 50), Cov(d - 4.5 * cq));
                    Over(col, a, Hex(18, 21, 19), Cov(d - 4.2 * cq));
                }
                else
                {
                    Over(col, a, Hex(5, 9, 19), Cov(d - 4.4 * cq));
                    Over(col, a, Hex(210, 176, 104), 0.7 * Cov(d - 3.9 * cq));
                    Over(col, a, Hex(10, 16, 38), Cov(d - 3.6 * cq));
                    Over(col, a, Hex(210, 176, 104), Cov(d - 0.3 * cq));
                }

                // felt: elliptical radial gradient (centre fractions, radius fractions of the felt box) with three or four stops
                float2 fs = hf * 2.0;
                float yd = -pos.y;
                float4 g = th == 0 ? float4(0.50, 0.48, 0.62, 0.48) : th == 1 ? float4(0.42, 0.42, 0.70, 0.50) : th == 2 ? float4(0.50, 0.46, 0.70, 0.50) : float4(0.50, 0.47, 0.60, 0.46);
                float2 cen = float2((g.x - 0.5) * fs.x, (g.y - 0.5) * fs.y);
                float t = saturate(sqrt(pow((pos.x - cen.x) / (g.z * fs.x), 2.0) + pow((yd - cen.y) / (g.w * fs.y), 2.0)));
                float3 felt;
                if (th == 0)
                {
                    float3 c0 = Hex(138, 30, 46), c1 = Hex(90, 15, 28), c2 = Hex(50, 7, 17);
                    felt = t < 0.55 ? lerp(c0, c1, t / 0.55) : lerp(c1, c2, (t - 0.55) / 0.45);
                }
                else if (th == 1)
                {
                    float3 c0 = Hex(39, 65, 47), c1 = Hex(24, 41, 31), c2 = Hex(13, 23, 17);
                    felt = t < 0.55 ? lerp(c0, c1, t / 0.55) : lerp(c1, c2, (t - 0.55) / 0.45);
                }
                else if (th == 2)
                {
                    float3 c0 = Hex(38, 145, 95), c1 = Hex(28, 112, 73), c2 = Hex(17, 79, 49);
                    felt = t < 0.55 ? lerp(c0, c1, t / 0.55) : lerp(c1, c2, (t - 0.55) / 0.45);
                }
                else
                {
                    float3 c0 = Hex(30, 50, 102), c1 = Hex(18, 32, 74), c2 = Hex(10, 20, 48), c3 = Hex(7, 14, 34);
                    felt = t < 0.5 ? lerp(c0, c1, t / 0.5) : t < 0.8 ? lerp(c1, c2, (t - 0.5) / 0.3) : lerp(c2, c3, (t - 0.8) / 0.2);
                }
                felt *= 0.45;                      // the table is shaded to 45% so the cards, seats and popups stand out from it
                float n = Hash(floor(i.world.xy * 1.0 + 0.5) + 17.0);
                felt *= 1.035 + 0.17 * grain;      // the artifact's overlay noise (--grain) lifts the felt slightly on average
                felt += (n - 0.5) * grain * 0.05;
                Over(col, a, felt, Cov(d));

                // gold lines tooled into the Heirloom leather (.felt-tool before / after), inset 2.4 and 3.4 cqw
                if (th == 1)
                {
                    Over(col, a, Hex(201, 164, 92), 0.7 * Cov(abs(d + 2.55 * cq) - 0.15 * cq) * Cov(d));
                    Over(col, a, Hex(201, 164, 92), 0.7 * Cov(abs(d + 3.475 * cq) - 0.075 * cq) * Cov(d));
                }
                // the Tournament table's dashed stitch line just outside the felt (inset -2.4 cqw, .3 wide, white 22%)
                if (th == 2)
                {
                    float ang = atan2(pos.x / hf.x, pos.y / hf.y);
                    float per = 3.14159265 * (hf.x + hf.y);
                    float dashes = per / (0.9 * cq);
                    float u = ang / 6.2831853 * dashes;
                    float f = frac(u);
                    float dash = saturate((0.667 - f) / max(fwidth(u), 1e-4) + 0.5);
                    Over(col, a, float3(1, 1, 1), 0.22 * Cov(abs(d - 2.25 * cq) - 0.15 * cq) * dash);
                }
                return float4(col, a);
            }

            // The room behind the table: Heirloom's walnut boards, the Tournament's flat black and the Observatory's four stars.
            // prm.z = theme id, prm.y = cqw px.
            float4 ShapeRoom(float2 pos, v2f i)
            {
                int th = (int)(i.prm.z + 0.5);
                float cq = i.prm.y;
                float w = i.info.x, h = i.info.y;
                float2 px = float2(i.uv.x * w, (1.0 - i.uv.y) * h);
                if (th == 1)
                {
                    // repeating-linear-gradient(91deg, #3B2414 0 .9cqw, #45291A .9 2.1, #331E10 2.1 2.6, #40261A 2.6 4.2)
                    float2 dir = float2(0.99984769, 0.01745241);
                    float len = abs(w * dir.x) + abs(h * dir.y);
                    float s = dot(px - 0.5 * float2(w, h), dir) + 0.5 * len;
                    float u = s / cq;
                    u = u - 4.2 * floor(u / 4.2);
                    float3 c = u < 0.9 ? Hex(59, 36, 20) : u < 2.1 ? Hex(69, 41, 26) : u < 2.6 ? Hex(51, 30, 16) : Hex(64, 38, 26);
                    return float4(c * 0.6, 1.0);   // darker walnut boards, to match the darker felt
                }
                if (th == 2) return float4(Hex(10, 13, 11), 1.0);
                float3 col = Hex(5, 9, 19);
                float4 st[4] = { float4(0.20, 0.08, 1, 0.533), float4(0.78, 0.05, 1, 0.4), float4(0.88, 0.96, 1, 0.333), float4(0.08, 0.92, 1, 0.4) };
                for (int k = 0; k < 4; k++)
                {
                    float r = length(px - float2(st[k].x * w, st[k].y * h));
                    col = lerp(col, float3(1, 1, 1), st[k].w * saturate(1.0 - r));
                }
                return float4(col, 1.0);
            }

            float SdStar4(float2 p, float r)
            {
                float an = 0.78539816;           // pi / 4: four points
                float en = 1.2566371;            // pi / 2.5: how sharp the points are
                float2 acs = float2(cos(an), sin(an));
                float2 ecs = float2(cos(en), sin(en));
                float bn = fmod(atan2(p.x, p.y) + 6.2831853, 2.0 * an) - an;
                p = length(p) * float2(cos(bn), abs(sin(bn)));
                p -= r * acs;
                p += ecs * clamp(-dot(p, ecs), 0.0, r * acs.y / ecs.y);
                return length(p) * sign(p.x);
            }

            // Observatory centre: a dotted ring, two thin rings, degree ticks, 28 moons (lit for each team, a ring on the bid moon) and four stars.
            // prm = (lit A, lit B, cqw px, bid index); lineColor = team A (also the brass of the rings), col2 = team B
            float4 ShapeMoons(float2 pos, v2f i)
            {
                float cq = i.prm.z;
                float TAU = 6.28318531;
                float sec = TAU / 28.0;
                float r = length(pos);
                float ang = atan2(pos.x, pos.y);
                float a2 = ang < 0.0 ? ang + TAU : ang;
                float3 gold = i.lineCol.rgb;
                float3 col = float3(0, 0, 0);
                float a = 0.0;

                float arc = r * a2;
                float per = 1.8 * cq;
                float f = frac(arc / per) * per;
                float dash = saturate((0.6 * cq - f) / max(fwidth(arc), 1e-4) + 0.5) * saturate(f / max(fwidth(arc), 1e-4) + 0.5);
                Over(col, a, gold, 0.30 * Cov(abs(r - 25.0 * cq) - 0.09 * cq) * dash);
                Over(col, a, gold, 0.35 * Cov(abs(r - 41.0 * cq) - 0.09 * cq));
                Over(col, a, gold, 0.20 * Cov(abs(r - 43.5 * cq) - 0.06 * cq));

                // degree ticks every 6 degrees, longer every 30
                float k6 = floor(a2 / (TAU / 60.0) + 0.5);
                float da = a2 - k6 * (TAU / 60.0);
                float xl6 = r * cos(da), yl6 = r * sin(da);
                float tl = fmod(k6, 5.0) < 0.5 ? 2.2 : 1.0;
                float dTick = max(max(41.0 * cq - xl6, xl6 - (41.0 + tl) * cq), abs(yl6) - 0.07 * cq);
                Over(col, a, gold, 0.35 * Cov(dTick));

                // moons
                float k = floor(a2 / sec);
                float dl = a2 - (k + 0.5) * sec;
                float xl = r * cos(dl), yl = r * sin(dl);
                float2 mp = float2(xl - 33.0 * cq, yl);
                float rm = length(mp);
                float litAm = saturate(i.prm.x - k);
                float litBm = saturate(i.prm.y - (27.0 - k));
                float3 litCol = lerp(gold, i.col2.rgb, litBm * (1.0 - litAm));
                float lit = max(litAm, litBm);
                // unlit moon: dark disc, thin outline, and a faint crescent on the clockwise side
                float disc = Cov(rm - 1.35 * cq);
                float outline = Cov(abs(rm - 1.325 * cq) - 0.1 * cq);
                float inCres = disc * Cov(-mp.y) * (1.0 - Cov(length(float2(mp.y / 0.7, mp.x / 1.35)) * 0.95 - 0.95));
                Over(col, a, Hex(11, 21, 52), disc * (1.0 - lit));
                Over(col, a, gold, 0.5 * outline * (1.0 - lit));
                Over(col, a, gold, 0.22 * inCres * (1.0 - lit));
                Over(col, a, litCol, Cov(rm - 1.45 * cq) * lit);

                if (i.prm.w >= 0.0)
                {
                    float ba = (i.prm.w + 0.5) * sec;
                    float2 u = float2(sin(ba), cos(ba));
                    float rb = length(pos - u * 33.0 * cq);
                    Over(col, a, Hex(243, 221, 160), Cov(abs(rb - 2.5 * cq) - 0.175 * cq));
                }

                // four guide stars
                float2 sp[4] = { float2(32.0, 32.0), float2(32.0, -32.0), float2(-32.0, 32.0), float2(-32.0, -32.0) };
                for (int s = 0; s < 4; s++)
                    Over(col, a, gold, 0.7 * Cov(SdStar4(pos - sp[s] * cq, 2.0 * cq)));
                return float4(col, a);
            }

            // Heirloom centre: a tooled oval with a diamond at each of its four points
            float4 ShapeHeirMark(float2 pos, v2f i)
            {
                float cq = i.prm.z;
                float3 gold = Hex(201, 164, 92);
                float3 col = float3(0, 0, 0);
                float a = 0.0;
                float d1 = (length(pos / (float2(36.0, 40.0) * cq)) - 1.0) * 38.0 * cq;
                float d2 = (length(pos / (float2(34.4, 38.4) * cq)) - 1.0) * 36.4 * cq;
                Over(col, a, gold, 0.6 * Cov(abs(d1) - 0.15 * cq));
                Over(col, a, gold, 0.5 * Cov(abs(d2) - 0.06 * cq));
                float2 pts[4] = { float2(0.0, 40.0), float2(0.0, -40.0), float2(-36.0, 0.0), float2(36.0, 0.0) };
                for (int k = 0; k < 4; k++)
                {
                    float2 q = pos - pts[k] * cq;
                    Over(col, a, gold, 0.8 * Cov((abs(q.x) + abs(q.y) - 1.838 * cq) * 0.70710678));
                }
                return float4(col, a);
            }

            float SdSeg(float2 p, float2 a, float2 b, float w)
            {
                float2 pa = p - a, ba = b - a;
                float h2 = saturate(dot(pa, ba) / dot(ba, ba));
                return length(pa - ba * h2) - w;
            }

            // Tournament centre: a printed bridge mat. Cross lines, a small circle and a slot for each seat (letters are text on top).
            float4 ShapeTourMat(float2 pos, v2f i)
            {
                float cq = i.prm.z;
                float3 col = float3(0, 0, 0);
                float a = 0.0;
                float3 wh = float3(1, 1, 1);
                Over(col, a, wh, 0.12 * Cov(SdSeg(pos, float2(0, -41.0 * cq), float2(0, 41.0 * cq), 0.09 * cq)));
                Over(col, a, wh, 0.12 * Cov(SdSeg(pos, float2(-38.0 * cq, 0), float2(38.0 * cq, 0), 0.09 * cq)));
                Over(col, a, wh, 0.14 * Cov(abs(length(pos) - 5.0 * cq) - 0.09 * cq));
                float2 cs[4] = { float2(0, 17.0), float2(-19.0, 0), float2(19.0, 0), float2(0, -17.0) };
                for (int k = 0; k < 4; k++)
                {
                    float2 q = pos - cs[k] * cq;
                    float2 hh = float2(9.0, 12.6) * cq;
                    float d = SdRBox(q, hh, 1.4 * cq);
                    Over(col, a, float3(0, 0, 0), 0.08 * Cov(d));
                    Over(col, a, wh, 0.22 * Cov(abs(d + 0.1 * cq) - 0.1 * cq));
                }
                return float4(col, a);
            }

            float4 ShapeSun(float2 pos, v2f i)
            {
                float cq = i.prm.z;
                float TAU = 6.28318531;
                float sec = TAU / 28.0;
                float r = length(pos);
                float ang = atan2(pos.x, pos.y);
                float a2 = ang < 0.0 ? ang + TAU : ang;
                float k = floor(a2 / sec);
                float dl = a2 - (k + 0.5) * sec;
                float xl = r * cos(dl);
                float yl = r * sin(dl);
                float xin = 28.99 * cq, xout = 38.51 * cq;
                float hw = lerp(0.86 * cq, 2.62 * cq, saturate((xl - xin) / (xout - xin)));
                float dTrap = max(max(xin - xl, xl - xout), abs(yl) - hw);
                float cov = Cov(dTrap);

                float la = saturate(i.prm.x - k);
                float lb = saturate(i.prm.y - (27.0 - k));
                float4 ray = lerp(i.color, i.lineCol, la);
                ray = lerp(ray, float4(i.col2.rgb, 0.95), lb);

                float3 col = float3(0, 0, 0);
                float a = 0.0;
                // faint diamond outline and two thin rings behind the rays
                float2 gp = float2(1.0 / (42.0 * cq), 1.0 / (48.0 * cq));
                float dD = (abs(pos.x) * gp.x + abs(pos.y) * gp.y - 1.0) / length(gp);
                Over(col, a, Hex(226, 182, 90), 0.12 * Cov(abs(dD) - 0.125 * cq));
                Over(col, a, Hex(226, 182, 90), 0.30 * Cov(abs(r - 27.5 * cq) - 0.09 * cq));
                Over(col, a, Hex(226, 182, 90), 0.30 * Cov(abs(r - 40.0 * cq) - 0.09 * cq));
                Over(col, a, ray.rgb, ray.a * cov);

                // bid marker: a short tick and a diamond outside the rays
                if (i.prm.w >= 0.0)
                {
                    float ba = (i.prm.w + 0.5) * sec;
                    float2 u = float2(sin(ba), cos(ba));
                    float2 pp = float2(-u.y, u.x);
                    float al = dot(pos, u);
                    float lat = dot(pos, pp);
                    float dTick = max(max(40.5 * cq - al, al - 44.0 * cq), abs(lat) - 0.4 * cq);
                    float dDia = (abs(al - 45.5 * cq) + abs(lat) - 1.414 * cq) * 0.70710678;
                    float3 mk = Hex(246, 218, 146);
                    Over(col, a, mk, Cov(dTick));
                    Over(col, a, mk, Cov(dDia));
                }
                return float4(col, a);
            }

            float3 Unpack24(float pk)
            {
                float r = floor(pk / 65536.0);
                float g = floor((pk - r * 65536.0) / 256.0);
                float b = pk - r * 65536.0 - g * 256.0;
                return float3(r, g, b) / 255.0;
            }

            // Start-screen mode tile face: a chamfered plaque with a four-stop vertical gradient and a skewed sheen band.
            // color = top colour, col2 = bottom colour, prm = (cut px, colour of stop 1, colour of stop 2, floor(p1 * 1000) * 1024 + floor(p2 * 1000)).
            // The line colour carries the sheen: (centre x px, half width px, skew, strength).
            float4 ShapeTile(float2 pos, v2f i)
            {
                float2 h = i.info.xy * 0.5;
                float cut = i.prm.x;
                float d = SdBox(pos, h);
                if (cut > 0.0)
                    d = max(d, (abs(pos.x) + abs(pos.y) - (h.x + h.y - cut)) * 0.70710678);
                float cov = Cov(d);
                float t = 1.0 - i.uv.y;
                float hi = floor(i.prm.w / 1024.0);
                float p1 = hi / 1000.0;
                float p2 = (i.prm.w - hi * 1024.0) / 1000.0;
                float3 c1 = Unpack24(i.prm.y);
                float3 c2 = Unpack24(i.prm.z);
                float3 rgb = t < p1 ? lerp(i.color.rgb, c1, t / max(p1, 1e-4))
                           : t < p2 ? lerp(c1, c2, (t - p1) / max(p2 - p1, 1e-4))
                           : lerp(c2, i.col2.rgb, (t - p2) / max(1.0 - p2, 1e-4));
                float band = saturate(1.0 - abs(pos.x - (i.lineCol.r + i.lineCol.b * pos.y)) / max(i.lineCol.g, 1e-3));
                rgb = lerp(rgb, float3(1.0, 1.0, 1.0), i.lineCol.a * band);
                return float4(rgb, i.color.a * cov);
            }

            // Sunburst of thin rays that fade out with distance. prm = (period deg, ray width deg, radius px where alpha is 55%, radius px where it is 0).
            float4 ShapeRays(float2 pos, v2f i)
            {
                float r = length(pos);
                float deg = degrees(atan2(pos.x, pos.y));
                deg = deg < 0.0 ? deg + 360.0 : deg;
                float period = max(i.prm.x, 0.1);
                float f = deg - floor(deg / period) * period;
                float aa = max(fwidth(deg), 1e-3);
                float ray = saturate((i.prm.y - f) / aa + 0.5) * saturate(f / aa + 0.5);
                float r1 = max(i.prm.z, 1.0);
                float m = r < r1 ? lerp(1.0, 0.55, r / r1) : lerp(0.55, 0.0, saturate((r - r1) / max(i.prm.w - r1, 1.0)));
                return float4(i.color.rgb, i.color.a * ray * m);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 pos = (i.uv - 0.5) * i.info.xy;
                int shape = (int)(i.info.z + 0.5);
                float4 c;
                if (shape == 0) c = ShapeRounded(pos, i);
                else if (shape == 1) c = ShapePlaque(pos, i);
                else if (shape == 2) c = ShapeDisc(pos, i);
                else if (shape == 3) c = ShapeVelvet(pos, i);
                else if (shape == 4) c = ShapeSun(pos, i);
                else if (shape == 5) c = ShapeShadow(pos, i);
                else if (shape == 6) c = ShapeRadial(pos, i);
                else if (shape == 7) c = ShapeTexDisc(pos, i);
                else if (shape == 8) c = ShapeTexCard(pos, i);
                else if (shape == 9) c = ShapeDashed(pos, i);
                else if (shape == 10) c = ShapeRoom(pos, i);
                else if (shape == 11) c = ShapeMoons(pos, i);
                else if (shape == 12) c = ShapeHeirMark(pos, i);
                else if (shape == 13) c = ShapeTourMat(pos, i);
                else if (shape == 14) c = ShapeTile(pos, i);
                else c = ShapeRays(pos, i);

                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
