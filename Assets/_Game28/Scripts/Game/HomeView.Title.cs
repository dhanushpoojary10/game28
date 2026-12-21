using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Game28.Game
{
    /// <summary>
    /// The start screen's title: a bulb-lit theatre marquee that reads LELAM, with 28 hanging under it on a swinging disc, so the two
    /// words are one lockup (the "Marquee Night" concept from the design canvas). It is set in Alfa Slab One in every theme; only the colours
    /// follow the table theme (<see cref="MenuStyle.SignTop"/>, <see cref="MenuStyle.Gold"/> and the rest). Everything is in design pixels
    /// (390 x 844) and driven by the same clock as the rest of the screen, so the short entrance and the slow-motion test speed still apply.
    /// </summary>
    public sealed partial class HomeView
    {
        // the sign body and the pendant, in design pixels from the top-left of the stage
        // The block is kept compact on purpose: the stage is anchored top and bottom, and a phone's safe area (a camera cut-out or status bar of
        // about 36 design pixels) pushes the title down while the card fan stays put, so the tagline must clear the lifted fan with room to spare.
        const float SignX = 30f, SignY = 84f, SignW = 330f, SignH = 104f;
        const float ApexY = SignY + SignH - 1f;                 // where the two chains meet, on the sign's bottom edge
        const float DiscCx = 195f, DiscCy = ApexY + 47f, DiscR = 36f;
        const float TagY = 276f;                                // the tagline sits under the pendant

        sealed class Bulb
        {
            public readonly RectTransform Rt;
            public readonly CanvasGroup Group;
            public readonly float Start;
            public Bulb(RectTransform rt, CanvasGroup g, float start) { Rt = rt; Group = g; Start = start; }
        }

        static Color BulbCore => Theme.Hex("FFE7A6");
        static Color BulbGlow => Theme.Hex("FFD678");

        /// <summary>Sets the text's size so that its single line is <paramref name="designW"/> design pixels wide.</summary>
        static void FitWidth(TextMeshProUGUI t, float designW)
        {
            t.ForceMeshUpdate();
            float pw = t.preferredWidth;
            if (pw > 1f) { t.fontSize *= designW * S / pw; t.ForceMeshUpdate(); }
        }

        /// <summary>A bulb: a soft glow and a bright core in a host that can fade and pop in.</summary>
        Bulb MakeBulb(Transform parent, float cx, float cy, float glowSize, float coreSize, float start)
        {
            var host = NewSub(parent, "Bulb", cx - glowSize * 0.5f, cy - glowSize * 0.5f, glowSize, glowSize);
            var glow = Radial(host, "Glow", A(BulbGlow, 0.6f), A(BulbGlow, 0f), 0.5f, 0.5f, 0.5f, 0.5f, 1f);
            SetSub(glow.rectTransform, 0, 0, glowSize, glowSize);
            var core = Sdf.Disc(host, "Core", BulbCore);
            float o = (glowSize - coreSize) * 0.5f;
            SetSub(core.rectTransform, o, o, coreSize, coreSize);
            return new Bulb(host, Group(host), start);
        }

        /// <summary>Gives a text the full Distance Field material with a picture across its face and a dark outline.</summary>
        Material Outlined(TextMeshProUGUI t, Texture face, Color outline, float width)
        {
            var m = PaintText(t, face, Vector2.one, Vector2.zero);
            if (m == null) return null;
            m.EnableKeyword(ShaderUtilities.Keyword_Outline);
            m.SetFloat(ShaderUtilities.ID_OutlineWidth, width);
            m.SetFloat(ShaderUtilities.ID_OutlineSoftness, 0f);
            m.SetColor(ShaderUtilities.ID_OutlineColor, outline);
            return m;
        }

        void BuildTitle()
        {
            var logo = st.Logo;
            var dark = Color.Lerp(st.SignBottom, Color.black, 0.62f);
            var mark = NewTop(stageLayer, "TitleMark", 0f, 0f, 390f, 330f);

            // a warm pool of light behind the sign, and its shadow on the curtain
            var glow = Radial(mark, "SignGlow", A(st.Gold, 0.34f), A(st.Gold, 0f), 0.5f, 0.5f, 0.5f, 0.5f, 1f);
            SetSub(glow.rectTransform, SignX - 40f, SignY - 30f, SignW + 80f, SignH + 60f);
            var glowG = Group(glow);
            var glowIn = FadeIn(0.3f, 0.9f);
            var glowBreathe = Track.Loop(2.4f, 3.4f, CssEase.EaseInOut, new[] { 0f, 0.5f, 1f }, new[] { 0.55f, 1f, 0.55f });
            ticks.Add(t => glowG.alpha = glowIn.At(t) * (t < 2.4f ? 0.8f : glowBreathe.At(t, 0.8f)));
            ShadowAt(mark, "SignShadow", SignX + SignW * 0.5f, SignY + SignH * 0.5f + 9f, SignW, SignH, 24f, 16f, new Color(0f, 0f, 0f, 0.55f));

            // everything on the sign pops in together about its centre
            var root = NewSub(mark, "Sign", 0f, 0f, 390f, 330f, new Vector2(0.5f, 1f - (SignY + SignH * 0.5f) / 330f));
            var rootG = Group(root);
            var popS = Track.FromTo(0.05f, 0.75f, CssEase.Pop, 0.9f, 1f);
            var popA = Track.FromTo(0.05f, 0.3f, CssEase.Ease, 0f, 1f);
            ticks.Add(t => { rootG.alpha = popA.At(t); float s = popS.At(t); root.localScale = new Vector3(s, s, 1f); });

            // the body: a chamfered plate with a gold edge, and a fine line inside it
            var body = NewSub(root, "Body", SignX, SignY, SignW, SignH);
            Plaque(body, "Plate", 0f, 0f, SignW, SignH, st.SignTop, 12f, st.SignBottom, st.Gold, 2.6f);
            Plaque(body, "Inner", 5.5f, 5.5f, SignW - 11f, SignH - 11f, Color.clear, 8f, null, A(st.Cream, 0.32f), 0.6f);

            // the bulbs round the sign, in three groups that take turns to dim (the chase)
            var chase = new RectTransform[3];
            var chaseG = new CanvasGroup[3];
            for (int p = 0; p < 3; p++) { chase[p] = NewSub(root, "Chase" + p, 0f, 0f, 390f, 330f); chaseG[p] = Group(chase[p]); }
            var pts = new List<Vector2>();
            const float l = 40f, r = 350f, tp = SignY + 10f, bt = SignY + SignH - 10f;
            for (int i = 0; i < 15; i++) pts.Add(new Vector2(l + (r - l) * i / 14f, tp));
            for (int k = 1; k <= 3; k++) pts.Add(new Vector2(r, tp + (bt - tp) * k / 4f));
            for (int i = 0; i < 15; i++) pts.Add(new Vector2(r - (r - l) * i / 14f, bt));
            for (int k = 1; k <= 3; k++) pts.Add(new Vector2(l, bt - (bt - tp) * k / 4f));
            var bulbs = new List<Bulb>();
            for (int i = 0; i < pts.Count; i++) bulbs.Add(MakeBulb(chase[i % 3], pts[i].x, pts[i].y, 21f, 6.4f, 0.55f + 0.03f * i));

            // the sign's one word, LELAM, sits in the middle of the plate; the 28 hangs below on the disc
            var face = NewSub(root, "Face", 0f, 0f, 390f, 330f);
            var faceG = Group(face);
            var flick = new Track(0.35f, 1.1f, CssEase.Linear, new[] { 0f, 0.06f, 0.10f, 0.16f, 0.22f, 0.30f, 1f }, new[] { 0f, 1f, 0.15f, 1f, 0.35f, 1f, 1f });
            ticks.Add(t => faceG.alpha = flick.At(t));

            const float royY = SignY + SignH * 0.5f;

            // LELAM: a dark hard shadow, the gold face with its outline, and a glint that crosses it
            const float roW = 272f, roH = 56f;
            var shadeTx = Tx(face, "NameShade", "LELAM", 54f, Color.white, logo, 0.02f, TextAlignmentOptions.Center, 195f - roW * 0.5f + 1.2f, royY - roH * 0.5f + 3.6f, roW, roH);
            var faceTx = Tx(face, "Name", "LELAM", 54f, Color.white, logo, 0.02f, TextAlignmentOptions.Center, 195f - roW * 0.5f, royY - roH * 0.5f, roW, roH);
            var glintTx = Tx(face, "NameGlint", "LELAM", 54f, Color.white, logo, 0.02f, TextAlignmentOptions.Center, 195f - roW * 0.5f, royY - roH * 0.5f, roW, roH);
            FitWidth(faceTx, 246f);
            shadeTx.fontSize = glintTx.fontSize = faceTx.fontSize;
            shadeTx.color = A(dark, 0.92f);
            Outlined(shadeTx, Texture2D.whiteTexture, dark, 0.22f);
            Outlined(faceTx, MenuArt.TitleFace(st, ix), dark, 0.2f);
            var glintMat = PaintText(glintTx, MenuArt.GlintBand(roW, roH), new Vector2(1f / 3f, 1f), new Vector2(1f, 0f));
            var glintSweep = Track.Loop(3.0f, 6f, CssEase.Ease, new[] { 0f, 0.22f, 1f }, new[] { 1.5f, -0.5f, -0.5f });
            ticks.Add(t =>
            {
                if (glintMat != null) glintMat.SetTextureOffset(ShaderUtilities.ID_FaceTex, new Vector2(glintSweep.At(t, 1.5f) * (2f / 3f), 0f));
            });

            // ---------------------------------------------------------------- the pendant: two chains and a disc that swings
            const float hostW = 96f, hostH = 90f;
            float lcx = hostW * 0.5f, lcy = DiscCy - ApexY;     // the disc's centre, from the pendant's top-left
            var pend = NewSub(mark, "Pendant", DiscCx - hostW * 0.5f, ApexY, hostW, hostH, new Vector2(0.5f, 1f));
            var pendG = Group(pend);

            const float attach = 38f * Mathf.Deg2Rad;
            for (int s = -1; s <= 1; s += 2)
            {
                float ex = lcx + s * DiscR * Mathf.Sin(attach), ey = lcy - DiscR * Mathf.Cos(attach);
                float dx = ex - lcx, dy = ey;
                float len = Mathf.Sqrt(dx * dx + dy * dy);
                var chain = Plaque(pend, "Chain", (lcx + ex) * 0.5f - 0.85f, ey * 0.5f - len * 0.5f, 1.7f, len, st.Gold, 0f);
                chain.rectTransform.localEulerAngles = new Vector3(0f, 0f, Mathf.Asin(dx / len) * Mathf.Rad2Deg);
            }
            var apex = Sdf.Disc(pend, "Apex", st.BrassHi); SetSub(apex.rectTransform, lcx - 2.8f, -2.8f, 5.6f, 5.6f);

            var rimShade = Sdf.Disc(pend, "RimShade", new Color(0f, 0f, 0f, 0.4f)); SetSub(rimShade.rectTransform, lcx - DiscR, lcy - DiscR + 2.4f, DiscR * 2f, DiscR * 2f);
            var rim = Sdf.Disc(pend, "Rim", st.Gold); SetSub(rim.rectTransform, lcx - DiscR, lcy - DiscR, DiscR * 2f, DiscR * 2f);
            var rimEdge = Sdf.Ring(pend, "RimEdge", st.BrassLo, 1.4f * S); SetSub(rimEdge.rectTransform, lcx - DiscR, lcy - DiscR, DiscR * 2f, DiscR * 2f);
            float faceR = DiscR * 0.78f;
            var disc = Sdf.Disc(pend, "DiscFace", Color.Lerp(st.SignTop, st.SignBottom, 0.4f)); SetSub(disc.rectTransform, lcx - faceR, lcy - faceR, faceR * 2f, faceR * 2f);
            var shine = Radial(pend, "DiscShine", A(Color.white, 0.2f), A(Color.white, 0f), 0.5f, 0.28f, 0.5f, 0.5f, 1f); SetSub(shine.rectTransform, lcx - faceR, lcy - faceR, faceR * 2f, faceR * 2f);
            var faceEdge = Sdf.Ring(pend, "DiscEdge", dark, 1.2f * S); SetSub(faceEdge.rectTransform, lcx - faceR, lcy - faceR, faceR * 2f, faceR * 2f);

            var discChase = new RectTransform[3];
            var discChaseG = new CanvasGroup[3];
            for (int p = 0; p < 3; p++) { discChase[p] = NewSub(pend, "Chase" + p, 0f, 0f, hostW, hostH); discChaseG[p] = Group(discChase[p]); }
            for (int i = 0; i < 15; i++)
            {
                float a = (-90f + i * 24f) * Mathf.Deg2Rad;
                float rr = DiscR * 0.875f;
                bulbs.Add(MakeBulb(discChase[i % 3], lcx + rr * Mathf.Cos(a), lcy + rr * Mathf.Sin(a), 15f, 4.8f, 1.5f + 0.04f * i));
            }

            var n28Shade = Tx(pend, "Disc28Shade", "28", 24f, A(dark, 0.8f), logo, 0.02f, TextAlignmentOptions.Center, lcx - 25f, lcy - 17f + 1.6f, 50f, 34f);
            var n28 = Tx(pend, "Disc28", "28", 24f, st.Cream, logo, 0.02f, TextAlignmentOptions.Center, lcx - 25f, lcy - 17f, 50f, 34f);
            FitWidth(n28, 32f);
            n28Shade.fontSize = n28.fontSize;

            var home = pend.anchoredPosition;
            var drop = Track.FromTo(1.15f, 0.9f, CssEase.Deal, 56f, 0f);
            var dropA = Track.FromTo(1.15f, 0.35f, CssEase.Ease, 0f, 1f);
            var swing = Track.Loop(2.4f, 7.2f, CssEase.EaseInOut, new[] { 0f, 0.5f, 1f }, new[] { -4f, 4f, -4f });
            var swingIn = Track.FromTo(2.4f, 0.6f, CssEase.Ease, 0f, 1f);
            ticks.Add(t =>
            {
                pendG.alpha = dropA.At(t);
                pend.anchoredPosition = home + new Vector2(0f, drop.At(t) * S);
                pend.localEulerAngles = new Vector3(0f, 0f, -swing.At(t, 0f) * swingIn.At(t));
            });

            // the bulbs: they light one after another, then the three groups take turns to dim
            bool settled = false;
            var run = Track.Loop(0f, 1.35f, CssEase.Linear, new[] { 0f, 0.30f, 0.38f, 1f }, new[] { 1f, 1f, 0.3f, 0.3f });
            ticks.Add(t =>
            {
                if (t < 3f)
                {
                    for (int i = 0; i < bulbs.Count; i++)
                    {
                        var b = bulbs[i];
                        float k = Mathf.Clamp01((t - b.Start) / 0.35f);
                        b.Group.alpha = k;
                        float s = Mathf.Lerp(0.4f, 1f, CssEase.Settle.At(k));
                        b.Rt.localScale = new Vector3(s, s, 1f);
                    }
                }
                else if (!settled)
                {
                    settled = true;
                    for (int i = 0; i < bulbs.Count; i++) { bulbs[i].Group.alpha = 1f; bulbs[i].Rt.localScale = Vector3.one; }
                }
                float blend = Mathf.Clamp01((t - 2f) / 0.5f);
                for (int p = 0; p < 3; p++)
                {
                    float a = Mathf.Lerp(1f, run.At(t + p * 0.45f), blend);
                    chaseG[p].alpha = a;
                    discChaseG[p].alpha = a;
                }
            });

            // sparkles round the sign
            Sparkle(mark, 346f, 80f, 1.9f, 3.6f);
            Sparkle(mark, 32f, 134f, 2.7f, 4.2f);
            Sparkle(mark, 276f, 222f, 3.3f, 3.4f);
            Sparkle(mark, 112f, 236f, 4.1f, 4.0f);

            // the tagline
            var tag = Tx(stageLayer, "Tagline", "Bid. Hide the trump. Take the points.", 13f, Color.white, st.Semi, 0.04f, TextAlignmentOptions.Center, 0, 0, 390, 12.8f);
            SetTop(tag.rectTransform, 0f, TagY, 390f, 12.8f);
            var tagG = Group(tag);
            var shimmerMat = PaintText(tag, MenuArt.Shimmer(st.Soft, Color.Lerp(st.Soft, Color.white, 0.75f), ix), new Vector2(0.4f, 1f), Vector2.zero);
            var tagIn = FadeIn(1.5f, 0.8f);
            var tagSweep = Track.Loop(3.5f, 7f, CssEase.Ease, new[] { 0f, 0.22f, 1f }, new[] { 1.5f, -0.5f, -0.5f });
            ticks.Add(t =>
            {
                tagG.alpha = tagIn.At(t);
                if (shimmerMat != null) shimmerMat.SetTextureOffset(ShaderUtilities.ID_FaceTex, new Vector2(tagSweep.At(t, 1.5f) * 0.6f, 0f));
            });
        }
    }
}
