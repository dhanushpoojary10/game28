using System;
using System.Collections.Generic;
using Game28.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>
    /// The start screen: the Velvet Curtain design from Docs/menu-design, drawn in the colours and type of the chosen table theme. A curtain
    /// opens on a spotlit "28", four scoring cards fan out above a lacquer table, and two tiles start a game. Everything is positioned in the
    /// design's own pixels (390 x 844) and animated from the design's keyframes (see <see cref="Track"/>), so the screen can be compared with
    /// the artifact piece by piece.
    /// </summary>
    public sealed partial class HomeView
    {
        public RectTransform Root { get; private set; }
        public Button PlayBtn { get; private set; }
        public Button OnlineBtn { get; private set; }
        public Button HouseBtn { get; private set; }
        public Button RulesBtn { get; private set; }
        public Button SoundBtn { get; private set; }
        /// <summary>The player chip on the top bar: opens the name sheet.</summary>
        public Button ProfileBtn { get; private set; }
        TextMeshProUGUI profileName, profileHint;
        TextMeshProUGUI coinValue, coinFree;
        /// <summary>The coin chip under the player chip: coins and free online games left. A tap opens the Coins page.</summary>
        public Button CoinBtn { get; private set; }
        public Button SettingsBtn { get; private set; }

        /// <summary>True while the curtains are closing on a game that is about to start.</summary>
        public bool Busy => leaving;

        /// <summary>Online play is not in the game yet, so the second tile shows its "coming soon" state. Flip this when it ships.</summary>
        public const bool OnlineLive = false;

        const float S = 1080f / 390f;      // canvas pixels per design pixel
        const float StageH = 844f;
        const float IntroEnd = 2.4f;       // the entrance is over at this time; the loops carry on

        ArtLibrary art;
        ThemeDef th;
        MenuStyle st;
        int ix;

        RectTransform backLayer, lightLayer, stageLayer, fxRoot, overlay;
        CanvasGroup stageGroup;
        Image soundIcon;
        TextMeshProUGUI leaveText;
        RectTransform curtainL, curtainR;
        CanvasGroup flashGroup, overlayGroup, messageGroup;
        readonly List<Action<float>> ticks = new List<Action<float>>();
        readonly List<Texture2D> softTextures = new List<Texture2D>();
        readonly List<Material> ownedMaterials = new List<Material>();

        float t0;                  // Time.unscaledTime when the entrance started (moved back for a short entrance)
        float shownAt;
        bool shortEntrance;
        bool leaving, begun;
        float leaveStart, beginAt;
        float leaveT = -1f;        // seconds since the player chose a mode, or -1
        Action onBegin;

        /// <summary>The start screen in use, for the editor's test menu.</summary>
        public static HomeView Current { get; private set; }

        /// <summary>Editor testing aid: presses Play as a tap would.</summary>
        public void TestTap() { if (PlayBtn != null) PlayBtn.onClick.Invoke(); }

        float speed = 1f;   // editor testing aid: g28.menuspeed slows the entrance down so its frames can be captured

        public static HomeView Build(Transform parent, Transform fxParent, ArtLibrary art, bool firstLoad)
        {
            var hv = new HomeView { art = art };
            Current = hv;
            hv.Construct(parent, fxParent, firstLoad);
            return hv;
        }

        // ===================================================================== layout helpers (design pixels)

        static void SetTop(RectTransform r, float x, float y, float w, float h, Vector2? pivot = null)
        {
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
            var pv = pivot ?? new Vector2(0.5f, 0.5f);
            r.pivot = pv;
            r.sizeDelta = new Vector2(w * S, h * S);
            r.anchoredPosition = new Vector2((x + w * pv.x - 195f) * S, -(y + h * (1f - pv.y)) * S);
        }

        static void SetBottom(RectTransform r, float x, float y, float w, float h, Vector2? pivot = null)
        {
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
            var pv = pivot ?? new Vector2(0.5f, 0.5f);
            r.pivot = pv;
            r.sizeDelta = new Vector2(w * S, h * S);
            r.anchoredPosition = new Vector2((x + w * pv.x - 195f) * S, (StageH - (y + h * (1f - pv.y))) * S);
        }

        /// <summary>Positions inside a parent, measured from the parent's top-left corner.</summary>
        static void SetSub(RectTransform r, float x, float y, float w, float h, Vector2? pivot = null)
        {
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            var pv = pivot ?? new Vector2(0.5f, 0.5f);
            r.pivot = pv;
            r.sizeDelta = new Vector2(w * S, h * S);
            r.anchoredPosition = new Vector2((x + w * pv.x) * S, -(y + h * (1f - pv.y)) * S);
        }

        static RectTransform NewSub(Transform p, string name, float x, float y, float w, float h, Vector2? pivot = null)
        {
            var r = UIKit.NewRect(name, p);
            SetSub(r, x, y, w, h, pivot);
            return r;
        }

        static RectTransform NewTop(Transform p, string name, float x, float y, float w, float h, Vector2? pivot = null)
        {
            var r = UIKit.NewRect(name, p);
            SetTop(r, x, y, w, h, pivot);
            return r;
        }

        static RectTransform NewBottom(Transform p, string name, float x, float y, float w, float h, Vector2? pivot = null)
        {
            var r = UIKit.NewRect(name, p);
            SetBottom(r, x, y, w, h, pivot);
            return r;
        }

        static CanvasGroup Group(Component c) => c.gameObject.AddComponent<CanvasGroup>();

        static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);

        SdfGraphic Plaque(Transform p, string name, float x, float y, float w, float h, Color fill, float cut, Color? bottom = null, Color? line = null, float lineW = 0f)
        {
#if UNITY_EDITOR
            // preview aid: g28.menurect shows the start screen with square corners instead of cut ones
            if (UnityEditor.EditorPrefs.GetBool("g28.menurect", false)) cut = 0f;
#endif
            var g = Sdf.Plaque(p, name, fill, line ?? Color.clear, lineW * S, cut * S, bottom);
            SetSub(g.rectTransform, x, y, w, h);
            return g;
        }

        /// <summary>An octagon frame (cut corners of 30%): a gradient rim with a dark centre, like the design's round buttons.</summary>
        SdfGraphic Octagon(Transform p, string name, float x, float y, float size, float rim, Color top, Color bottom, Color inner)
        {
            var host = NewSub(p, name, x, y, size, size);
            Plaque(host, "Rim", 0, 0, size, size, top, size * 0.3f, bottom);
            float s2 = size - 2f * rim;
            return Plaque(host, "Face", rim, rim, s2, s2, inner, s2 * 0.3f);
        }

        Image Icon(Transform p, string key, float x, float y, float size, Color c)
        {
            var r = NewSub(p, "Icon", x, y, size, size);
            var im = r.gameObject.AddComponent<Image>();
            im.sprite = art.Get(key);
            im.color = c;
            im.preserveAspect = true;
            im.raycastTarget = false;
            return im;
        }

        SdfGraphic ShadowAt(Transform p, string name, float cx, float cy, float w, float h, float blurCss, float radiusCss, Color color)
        {
            float blur = blurCss * S;
            var g = Sdf.Shadow(p, name, color, blur, new Vector2(w * S, h * S), radiusCss * S);
            var r = g.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(w * S + 2f * (blur + 4f), h * S + 2f * (blur + 4f));
            r.anchoredPosition = new Vector2(cx * S, -cy * S);
            return g;
        }

        /// <summary>Re-aims a shadow made by <see cref="ShadowAt"/> (the tiles move their shadow when pressed).</summary>
        void MoveShadow(SdfGraphic g, float cx, float cy, float w, float h, float blurCss, float radiusCss, float alpha)
        {
            float blur = blurCss * S;
            var r = g.rectTransform;
            r.sizeDelta = new Vector2(w * S + 2f * (blur + 4f), h * S + 2f * (blur + 4f));
            r.anchoredPosition = new Vector2(cx * S, -cy * S);
            g.SetPrm(blur, w * S, h * S, radiusCss * S);
            g.color = A(g.color, alpha);
        }

        TextMeshProUGUI Tx(Transform p, string name, string s, float css, Color c, TMP_FontAsset f, float em, TextAlignmentOptions al, float x, float y, float w, float h)
        {
            var r = NewSub(p, name, x, y, w, h);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = f;
            t.text = s;
            t.fontSize = css * S;
            t.color = c;
            t.fontStyle = FontStyles.Normal;
            t.alignment = al;
            t.characterSpacing = em * 100f;
            if (em != 0f) t.fontFeatures = new List<UnityEngine.TextCore.OTL_FeatureTag>();   // tracked text is set without kerning pairs, as in the artifact
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        SdfGraphic Radial(Transform p, string name, Color centre, Color edge, float cx, float cy, float rx, float ry, float stop)
        {
            var g = Sdf.Make(p, name, SdfShape.Radial);
            g.color = centre;
            g.lineColor = edge;
            g.lineWidth = stop;
            g.prm = new Vector4(cx, cy, rx, ry);
            return g;
        }

        // ==================================================================== animation helpers

        void Fade(CanvasGroup g, Track tr) { ticks.Add(t => g.alpha = Mathf.Clamp01(tr.At(t))); }

        static Track FadeIn(float delay, float dur, CssEase.Bez e = default) => Track.FromTo(delay, dur, e.Equals(default(CssEase.Bez)) ? CssEase.Ease : e, 0f, 1f);

        // ========================================================================== construction

        void Construct(Transform parent, Transform fxParent, bool firstLoad)
        {
            th = Themes.Current;
            ix = th.Index;
            st = MenuStyle.For(ix);
#if UNITY_EDITOR
            speed = Mathf.Clamp(UnityEditor.EditorPrefs.GetFloat("g28.menuspeed", 1f), 0.05f, 4f);
#endif

            Root = UIKit.NewRect("Home", parent);
            UIKit.Fill(Root);
            backLayer = UIKit.Layer(Root, "Back", 1, true);
            lightLayer = UIKit.Layer(Root, "Light", 2);
            stageLayer = UIKit.Layer(Root, "Stage", 3, true);
            stageGroup = Group(stageLayer);

            BuildBackdrop();
            BuildLight();
            BuildTable();
            BuildTitle();
            BuildFootlights();
            BuildFan();
            BuildForeground();
            BuildTiles();
            BuildLinks();
            BuildTopBar();
            BuildCoinChip();
            BuildStrips();
            BuildValance(stageLayer);

            fxRoot = UIKit.NewRect("HomeFx", fxParent);
            UIKit.Fill(fxRoot);
            overlay = UIKit.Layer(fxRoot, "Curtains", 60);
            overlayGroup = Group(overlay);
            BuildOverlay();
            fxRoot.gameObject.AddComponent<Driver>().Owner = this;

            shortEntrance = !firstLoad;
            Restart();
        }

        // ---------------------------------------------------------------- backdrop and light

        sealed class SkipTap : MonoBehaviour, IPointerDownHandler
        {
            public Action OnTap;
            public void OnPointerDown(PointerEventData e) { OnTap?.Invoke(); }
        }

        void BuildBackdrop()
        {
            var bg = UIKit.Img(backLayer, "Backdrop", MenuArt.Backdrop(st, ix), Color.white, true);
            UIKit.Fill(bg.rectTransform);
            bg.gameObject.AddComponent<SkipTap>().OnTap = SkipEntrance;
            var folds = UIKit.Img(backLayer, "Folds", MenuArt.Folds(st, ix), Color.white);
            UIKit.Fill(folds.rectTransform);
        }

        void BuildLight()
        {
            // the brass sunburst behind the title: 30 rays turning once in 140 s, fading in from 0.5 s
            var sun = Sdf.Rays(lightLayer, "Sunburst", A(st.Gold, 0.15f), 12f, 3f, 144.2f * S, 288.5f * S);
            SetTop(sun.rectTransform, 195f - 340f, 230f - 340f, 680f, 680f);
            var sunG = Group(sun);
            var sunFade = FadeIn(0.5f, 1.2f);
            var sunSpin = Track.Loop(0f, 140f, CssEase.Linear, new[] { 0f, 1f }, new[] { 0f, 360f });
            var sunRt = sun.rectTransform;
            ticks.Add(t => { sunG.alpha = sunFade.At(t); sunRt.localEulerAngles = new Vector3(0f, 0f, -sunSpin.At(t)); });

            // the spotlight: fades in, then breathes from 2.4 s
            var spot = UIKit.Img(lightLayer, "Spot", MenuArt.Cone("spot" + ix, 440f, 600f, 0.43f, 0.57f, 0.26f, 0.88f, 10f, st.Spot), Color.white);
            SetTop(spot.rectTransform, -25f, -20f, 440f, 600f);
            var spotG = Group(spot);
            var spotIn = FadeIn(0.45f, 1f);
            var spotBreathe = Track.Loop(2.4f, 7f, CssEase.EaseInOut, new[] { 0f, 0.5f, 1f }, new[] { 1f, 0.78f, 1f });
            ticks.Add(t => spotG.alpha = t < 2.4f ? spotIn.At(t) : spotBreathe.At(t, 1f));

            // two searchlights that sway
            Beam("BeamL", -45f, -12f, 1.6f, 10f, -10f, -24f);
            Beam("BeamR", 285f, 12f, 1.8f, 12f, 10f, 24f);

            // dust motes drifting up through the light
            float[,] motes = { { 170, 420, 6, 2.2f }, { 214, 380, 7.5f, 3.1f }, { 150, 300, 8, 4.4f }, { 236, 460, 6.5f, 5.2f }, { 192, 250, 9, 2.8f }, { 128, 470, 7, 6f } };
            for (int i = 0; i < 6; i++) Mote(motes[i, 0], motes[i, 1], motes[i, 2], motes[i, 3]);
        }

        void Beam(string name, float left, float baseDeg, float delay, float period, float fromDeg, float toDeg)
        {
            var beam = UIKit.Img(lightLayer, name, MenuArt.Cone("beam" + ix, 150f, 560f, 0.44f, 0.56f, 0.24f, 0.85f, 8f, st.Spot), Color.white);
            SetTop(beam.rectTransform, left, 10f, 150f, 560f, new Vector2(0.5f, 1f));
            var g = Group(beam);
            var rt = beam.rectTransform;
            var fade = FadeIn(delay, 1.2f);
            var sway = Track.Loop(delay, period, CssEase.EaseInOut, new[] { 0f, 1f }, new[] { fromDeg, toDeg }, true);
            ticks.Add(t => { g.alpha = fade.At(t); rt.localEulerAngles = new Vector3(0f, 0f, -sway.At(t, baseDeg)); });
        }

        void Mote(float x, float y, float period, float delay)
        {
            var host = NewTop(lightLayer, "Mote", x - 6f, y - 6f, 15f, 15f);
            var glow = Radial(host, "Glow", A(st.Mote, 0.55f), A(st.Mote, 0f), 0.5f, 0.5f, 0.5f, 0.5f, 1f);
            SetSub(glow.rectTransform, 0, 0, 15, 15);
            var dot = Sdf.Disc(host, "Dot", st.Mote);
            SetSub(dot.rectTransform, 6, 6, 3, 3);
            var g = Group(host);
            var o = Track.Loop(delay, period, CssEase.EaseInOut, new[] { 0f, 0.3f, 1f }, new[] { 0f, 0.85f, 0f });
            var d = Track.Loop(delay, period, CssEase.EaseInOut, new[] { 0f, 1f }, new[] { 0f, 1f });
            var rt = host;
            var home = rt.anchoredPosition;
            ticks.Add(t =>
            {
                g.alpha = o.At(t);
                float k = d.At(t);
                rt.anchoredPosition = home + new Vector2(14f * k * S, 70f * k * S);
            });
        }

        // ------------------------------------------------------------------------------ table

        void BuildTable()
        {
            var table = NewBottom(stageLayer, "Table", 0f, 526f, 390f, 318f, new Vector2(0.5f, 1f));
            Plaque(table, "Top", 0, 0, 390, 318 * 0.38f, st.TableTop, 0, st.TableMid);
            Plaque(table, "Bottom", 0, 318 * 0.38f, 390, 318 * 0.62f, st.TableMid, 0, st.TableBottom);
            var glow = Radial(table, "Glow", A(st.Gold, 0.16f), A(st.Gold, 0f), 0.5f, 0f, 0.6f, 0.3f, 0.7f);
            SetSub(glow.rectTransform, 0, 0, 390, 318);

            // the brass rail across the top of the table, with its shadow cast upward
            ShadowAt(table, "RailShadow", 195f, -7f, 390f, 10f, 20f, 0f, new Color(0f, 0f, 0f, 0.6f));
            var rail = Sdf.Tile(table, "Rail", st.RailHi, st.RailMid, 0.5f, st.RailMid, 0.5001f, st.RailLo, 0f);
            SetSub(rail.rectTransform, 0, -6, 390, 10);
            Plaque(table, "InlayA", 22, 20, 346, 1, A(st.Brass, 0.45f), 0);
            Plaque(table, "InlayB", 22, 25.5f, 346, 1, A(st.Brass, 0.25f), 0);
        }

        // ----------------------------------------------------------------------- footlights

        void BuildFootlights()
        {
            // the soft pool of shadow under the card fan
            var sh = Radial(stageLayer, "FanShadow", new Color(0f, 0f, 0f, 0.6f), new Color(0f, 0f, 0f, 0f), 0.5f, 0.5f, 0.7071f, 0.7071f, 0.7f);
            SetBottom(sh.rectTransform, 70f, 498f, 250f, 26f);
            var shG = Group(sh);
            var shIn = FadeIn(1.2f, 0.6f);
            ticks.Add(t => shG.alpha = shIn.At(t));

            // nine bulbs along the rail: they switch on one after another, then a pulse of light runs along them
            for (int i = 0; i < 9; i++)
            {
                float cx = 20f + 43f * i;
                var host = NewBottom(stageLayer, "Footlight" + i, cx - 17f, 520f - 17f, 34f, 34f);
                var glow = Radial(host, "Glow", A(Theme.Hex("FFD678"), 0.45f), A(Theme.Hex("FFD678"), 0f), 0.5f, 0.5f, 0.5f, 0.5f, 1f);
                SetSub(glow.rectTransform, 0, 0, 34, 34);
                var bulb = Sdf.Disc(host, "Bulb", Theme.Hex("FFE7A6"));
                SetSub(bulb.rectTransform, 13, 13, 8, 8);
                var g = Group(host);
                var rt = host;
                var on = Track.FromTo(1.3f + 0.07f * i, 0.3f, CssEase.Ease, 0f, 1f);
                var scaleOn = Track.FromTo(1.3f + 0.07f * i, 0.3f, CssEase.Ease, 0f, 1f);
                var chaseA = Track.Loop(3.2f + 0.2f * i, 3.6f, CssEase.EaseInOut, new[] { 0f, 0.15f, 0.3f, 0.6f, 1f }, new[] { 0.45f, 1f, 1f, 0.45f, 0.45f });
                var chaseS = Track.Loop(3.2f + 0.2f * i, 3.6f, CssEase.EaseInOut, new[] { 0f, 0.15f, 0.3f, 0.6f, 1f }, new[] { 0.85f, 1.2f, 1.2f, 0.85f, 0.85f });
                float start = 3.2f + 0.2f * i;
                ticks.Add(t =>
                {
                    bool chasing = t >= start;
                    g.alpha = chasing ? chaseA.At(t) : on.At(t);
                    float s = chasing ? chaseS.At(t) : scaleOn.At(t);
                    rt.localScale = new Vector3(s, s, 1f);
                });
            }
        }

        static Shader faceShader;
        static Material faceTemplate;

        /// <summary>
        /// Paints a TextMeshPro text with a picture across the whole text block (its face texture). The font assets use TextMeshPro's mobile shader,
        /// which has no face texture, so the text gets its own material on the full Distance Field shader. Returns that material.
        /// </summary>
        Material PaintText(TextMeshProUGUI t, Texture tex, Vector2 tiling, Vector2 offset)
        {
            // The material asset in Resources is what carries the full shader (and its outline variant) into a build; Shader.Find only works in the editor.
            if (faceTemplate == null) faceTemplate = Resources.Load<Material>("Materials/MenuFaceText");
            Material mat;
            if (faceTemplate != null) mat = new Material(faceTemplate);
            else
            {
                if (faceShader == null) faceShader = Shader.Find("TextMeshPro/Distance Field");
                if (faceShader == null) return null;
                mat = new Material(faceShader);
            }
            mat.name = "Menu face " + t.name;
            mat.CopyPropertiesFromMaterial(t.fontSharedMaterial);
            mat.EnableKeyword(ShaderUtilities.Keyword_Outline);   // the one variant the build keeps; the width is 0 unless Outlined() sets it
            mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0f);
            t.horizontalMapping = TextureMappingOptions.Paragraph;
            t.verticalMapping = TextureMappingOptions.Paragraph;
            t.fontSharedMaterial = mat;
            mat.SetTexture(ShaderUtilities.ID_FaceTex, tex);
            mat.SetTextureScale(ShaderUtilities.ID_FaceTex, tiling);
            mat.SetTextureOffset(ShaderUtilities.ID_FaceTex, offset);
            ownedMaterials.Add(mat);
            return mat;
        }

        void Diamond(Transform p, float x, float y)
        {
            var d = Plaque(p, "Diamond", x, y, 6, 6, st.Gold, 0);
            d.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
        }

        void Sparkle(Transform p, float x, float y, float delay, float period)
        {
            var r = NewSub(p, "Sparkle", x, y, 14f, 14f);
            var im = r.gameObject.AddComponent<Image>();
            im.sprite = MenuArt.Star();
            im.color = st.Sparkle;
            im.raycastTarget = false;
            var g = Group(r);
            var a = Track.Loop(delay, period, CssEase.EaseInOut, new[] { 0f, 0.12f, 0.3f, 1f }, new[] { 0f, 1f, 0f, 0f });
            var s = Track.Loop(delay, period, CssEase.EaseInOut, new[] { 0f, 0.12f, 0.3f, 1f }, new[] { 0.2f, 1f, 0.3f, 0.2f });
            var rot = Track.Loop(delay, period, CssEase.EaseInOut, new[] { 0f, 0.12f, 0.3f, 1f }, new[] { 0f, 45f, 90f, 0f });
            ticks.Add(t =>
            {
                g.alpha = a.At(t);
                float k = s.At(t, 0.2f);
                r.localScale = new Vector3(k, k, 1f);
                r.localEulerAngles = new Vector3(0f, 0f, -rot.At(t));
            });
        }

        // ------------------------------------------------------------------------- card fan

        // the four cards that score; each face carries its own gold points coin
        static readonly Card[] FanCards = { new Card(Suit.Spades, Rank.Jack), new Card(Suit.Hearts, Rank.Nine), new Card(Suit.Clubs, Rank.Ace), new Card(Suit.Diamonds, Rank.Ten) };
        static readonly float[] FanAngles = { -22f, -7.5f, 7.5f, 22f };
        readonly CanvasGroup[] cardGroups = new CanvasGroup[4];

        void BuildFan()
        {
            var fan = NewBottom(stageLayer, "Fan", 195f, 516f, 0f, 0f);
            float cardW = 82f;                       // a real card face, 1.4 tall, a little wider than the design's 80
            float cardH = cardW * 1.4f;
            float scale = cardW * S / CardView.W;
            float originY = 576.4f - 516f;           // the cards turn about 190% of their height below their top edge
            var sway = Track.Loop(2.4f, 7f, CssEase.EaseInOut, new[] { 0f, 0.5f, 1f }, new[] { -1.2f, 1.2f, -1.2f });
            var swayIn = Track.FromTo(2.4f, 0.4f, CssEase.Ease, 0f, 1f);
            ticks.Add(t => fan.localEulerAngles = new Vector3(0f, 0f, -sway.At(t, 0f) * swayIn.At(t)));

            for (int i = 0; i < 4; i++)
            {
                int n = i;
                var host = UIKit.NewRect("FanCard" + n, fan);
                host.anchorMin = host.anchorMax = new Vector2(0.5f, 0.5f);
                host.pivot = new Vector2(0.5f, -0.9f);
                host.sizeDelta = new Vector2(cardW * S, cardH * S);
                var basePos = new Vector2(0f, -originY * S);
                host.anchoredPosition = basePos;
                var g = Group(host);
                cardGroups[n] = g;

                var cv = CardView.Create(host, art, FanCards[n], true);
                var crt = cv.Rt;
                crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
                crt.pivot = new Vector2(0.5f, 0.5f);
                crt.anchoredPosition = Vector2.zero;
                crt.localScale = new Vector3(scale, scale, 1f);

                float rot = FanAngles[n];
                var dealA = new Track(1f + 0.08f * n, 0.7f, CssEase.Deal, new[] { 0f, 0.55f, 1f }, new[] { 0f, 1f, 1f });
                var dealY = new Track(1f + 0.08f * n, 0.7f, CssEase.Deal, new[] { 0f, 0.55f, 1f }, new[] { 150f, 0f, 0f });
                var dealR = new Track(1f + 0.08f * n, 0.7f, CssEase.Deal, new[] { 0f, 0.55f, 1f }, new[] { 0f, 0f, rot });
                var lift = Track.Loop(3.4f + 0.5f * n, 8f, CssEase.EaseInOut, new[] { 0f, 0.05f, 0.1f, 1f }, new[] { 0f, -10f, 0f, 0f });
                ticks.Add(t =>
                {
                    if (leaveT >= 0f)
                    {
                        float k = CssEase.EaseIn.At(Mathf.Clamp01(leaveT / 0.4f));
                        g.alpha = 1f - k;
                        host.anchoredPosition = basePos + new Vector2(0f, -60f * k * S);
                        host.localEulerAngles = new Vector3(0f, 0f, -Mathf.Lerp(rot, 0f, k));
                        return;
                    }
                    g.alpha = Mathf.Clamp01(dealA.At(t));
                    host.anchoredPosition = basePos + new Vector2(0f, -(dealY.At(t) + lift.At(t)) * S);
                    host.localEulerAngles = new Vector3(0f, 0f, -dealR.At(t));
                });
            }
        }

        // --------------------------------------------------------------- blurred foreground cards

        void BuildForeground()
        {
            ForegroundCard("FgLeft", art.Get(CardView.BackKey), 14f, 500f, -18f, 30, 1.15f, 2.4f, -30f, -120f, 40f, 5f, -6f, 1f);
            ForegroundCard("FgRight", art.Get(CardView.FaceKey(new Card(Suit.Hearts, Rank.Ace))), 370f, 530f, 22f, 40, 1.3f, 2.4f, 36f, 120f, 40f, -5f, -5f, -1f);
        }

        void ForegroundCard(string name, Sprite face, float cx, float cy, float rotDeg, int texW, float delay, float driftDelay,
            float fromRot, float fromX, float fromY, float driftX, float driftY, float driftTurn)
        {
            bool left = driftTurn > 0f;
            ForegroundCardImpl(name, face, cx, cy, rotDeg, texW, delay, driftDelay, fromRot, fromX, fromY, driftX, driftY, driftTurn, left);
        }

        void ForegroundCardImpl(string name, Sprite face, float cx, float cy, float rotDeg, int texW, float delay, float driftDelay,
            float fromRot, float fromX, float fromY, float driftX, float driftY, float driftTurn, bool left)
        {
            var host = NewBottom(stageLayer, name, cx - 64f, cy - 92f, 128f, 184f);
            var g = Group(host);
            var rt = host;
            var home = rt.anchoredPosition;
            ShadowAt(host, "Shadow", 64f, 92f + 30f, 128f, 184f, 50f, 10f, new Color(0f, 0f, 0f, 0.65f));
            if (face != null)
            {
                var soft = MenuArt.Soften(face.texture, 192, 276, left ? 4 : 3, 12);
                if (soft != null)
                {
                    softTextures.Add(soft);
                    var rtImg = NewSub(host, "Card", -8, -8, 144, 200);
                    var ri = rtImg.gameObject.AddComponent<RawImage>();
                    ri.texture = soft;
                    ri.color = left ? new Color(0.55f, 0.5f, 0.5f, 1f) : new Color(0.82f, 0.8f, 0.78f, 1f);
                    ri.raycastTarget = false;
                }
            }
            var inA = Track.FromTo(delay, 1f, CssEase.Settle, 0f, 1f);
            var inRot = Track.FromTo(delay, 1f, CssEase.Settle, fromRot, rotDeg);
            var inX = Track.FromTo(delay, 1f, CssEase.Settle, fromX, 0f);
            var inY = Track.FromTo(delay, 1f, CssEase.Settle, fromY, 0f);
            var driftRot = Track.Loop(driftDelay, 9f, CssEase.EaseInOut, new[] { 0f, 0.5f, 1f }, new[] { rotDeg, rotDeg + driftTurn, rotDeg });
            var driftK = Track.Loop(driftDelay, 9f, CssEase.EaseInOut, new[] { 0f, 0.5f, 1f }, new[] { 0f, 1f, 0f });
            ticks.Add(t =>
            {
                if (leaveT >= 0f)
                {
                    float k = CssEase.EaseIn.At(Mathf.Clamp01(leaveT / 0.4f));
                    g.alpha = 1f - k;
                    rt.anchoredPosition = home + new Vector2(0f, -50f * k * S);
                    rt.localEulerAngles = new Vector3(0f, 0f, -rotDeg);
                    return;
                }
                g.alpha = Mathf.Clamp01(inA.At(t));
                float rot = t < driftDelay ? inRot.At(t) : driftRot.At(t, rotDeg);
                float dk = t < driftDelay ? 0f : driftK.At(t);
                // the drift is a translate after the rotate, so it is expressed in the card's own turned axes
                float a = rot * Mathf.Deg2Rad;
                float dx = driftX * dk, dy = driftY * dk;
                float rx = dx * Mathf.Cos(a) - dy * Mathf.Sin(a), ry = dx * Mathf.Sin(a) + dy * Mathf.Cos(a);
                rt.anchoredPosition = home + new Vector2((inX.At(t) + rx) * S, -(inY.At(t) + ry) * S);
                rt.localEulerAngles = new Vector3(0f, 0f, -rot);
            });
        }

        // ------------------------------------------------------------------------------ tiles

        void BuildTiles()
        {
            var gold = BuildTile(true, 20f, "PLAY WITH", "COMPUTER", "PLAY", "icon-robot", true);
            PlayBtn = gold;
            // playing with friends on the same Wi-Fi takes the second tile; online play can have it back later
            OnlineBtn = BuildTile(false, 202f, "PLAY WITH", "FRIENDS", "OPEN", "icon-friends", true);
        }

        Button BuildTile(bool primary, float x, string line1, string line2, string go, string iconKey, bool enabled)
        {
            const float W = 168f, H = 178f;
            var bold = st.Bold;
            var semi = st.Semi;

            // the cell wrapper rises into place; everything inside it is positioned from the tile's top-left
            var cell = NewBottom(stageLayer, primary ? "TilePlay" : "TileOnline", x, 558f, W, H);
            var cellG = Group(cell);
            float delay = primary ? 1.55f : 1.68f;
            var riseY = Track.FromTo(delay, 0.6f, CssEase.Settle, 26f, 0f);
            var riseA = Track.FromTo(delay, 0.6f, CssEase.Settle, 0f, 1f);
            var home = cell.anchoredPosition;

            Func<Color, Color> dim = c => enabled ? c : MenuStyle.Dimmed(c);

            CanvasGroup haloG = null;
            if (primary)
            {
                // a warm halo that breathes behind the gold tile
                var halo = Radial(cell, "Halo", A(st.Tile0, 0.55f), A(st.Tile0, 0f), 0.5f, 0.5f, 0.5f, 0.5f, 0.75f);
                SetSub(halo.rectTransform, -W * 0.08f - 14f, H * 0.1f - 14f, W * 1.16f + 28f, H * 1.0f + 28f);
                haloG = Group(halo);
            }

            var visual = NewSub(cell, "Visual", 0, 0, W, H);
            visual.anchorMin = Vector2.zero; visual.anchorMax = Vector2.one; visual.offsetMin = visual.offsetMax = Vector2.zero; visual.pivot = new Vector2(0.5f, 0.5f);

            SdfGraphic shadow, ledge = null, hover = null;
            SdfGraphic face;
            if (primary)
            {
                shadow = ShadowAt(visual, "Shadow", W / 2f, 92f + 14f, W, 184f, 16f, 12f, new Color(0f, 0f, 0f, 0.55f));
                ledge = Plaque(visual, "Ledge", 0, 6, W, H, st.Ledge, 12f);
                var tile = Sdf.Tile(visual, "Face", st.Tile0, st.Tile1, 0.42f, st.Tile2, 0.6f, st.Tile3, 12f * S);
                SetSub(tile.rectTransform, 0, 0, W, H);
                face = tile;
                Plaque(visual, "Hairline", 5, 5, W - 10, H - 10, Color.clear, 2f, null, A(st.Ink, 0.35f), 1f);

                var icon = Plaque(visual, "IconBox", 12, 14, 42, 42, st.Ink, 42 * 0.3f);
                Icon(visual, iconKey, 12 + 9, 14 + 9, 24, st.BrassHi);
                // no badge or subtitle: the two lines sit centred in the space between the icon and the button
                Tx(visual, "Line1", line1, 17f, st.Ink, bold, 0.05f, TextAlignmentOptions.Left, 12, 77f, 144, 19.05f);
                Tx(visual, "Line2", line2, 17f, st.Ink, bold, 0.05f, TextAlignmentOptions.Left, 12, 77f + 19.05f, 144, 19.05f);
                Plaque(visual, "GoBar", 12, 132, 144, 34, st.Ink, 7f);
                Tx(visual, "Go", go, 12f, st.BrassHi, bold, 0.14f, TextAlignmentOptions.Left, 24, 132, 100, 34);
                Icon(visual, "icon-chev", 130, 140, 18, st.BrassHi);
            }
            else
            {
                shadow = ShadowAt(visual, "Shadow", W / 2f, H / 2f + 8f, W, H, 12f, 12f, new Color(0f, 0f, 0f, 0.6f));
                Plaque(visual, "Rim", 0, 0, W, H, dim(st.BrassHi), 12f, dim(st.BrassLo));
                face = Plaque(visual, "Face", 1.5f, 1.5f, W - 3f, H - 3f, dim(st.LacquerTop), 12f, dim(st.LacquerBottom));
                hover = Plaque(visual, "Hover", 1.5f, 1.5f, W - 3f, H - 3f, A(st.IconHover, 0f), 12f, A(Color.Lerp(st.LacquerBottom, st.IconHover, 0.35f), 1f));
                hover.color = A(st.IconHover, 0f);

                Plaque(visual, "IconRim", 13.5f, 15.5f, 40, 40, dim(st.BrassHi), 12f, dim(st.BrassLo));
                Plaque(visual, "IconFace", 15.5f, 17.5f, 36, 36, dim(st.IconDeep), 10.8f);
                Icon(visual, iconKey, 15.5f + 7f, 17.5f + 7f, 22, dim(st.Gold));
                Tx(visual, "Line1", line1, 17f, dim(st.Cream), bold, 0.05f, TextAlignmentOptions.Left, 13.5f, 74f, 141, 19.05f);
                Tx(visual, "Line2", line2, 17f, dim(st.Cream), bold, 0.05f, TextAlignmentOptions.Left, 13.5f, 74f + 19.05f, 141, 19.05f);
                Plaque(visual, "GoBar", 13.5f, 130.5f, 141, 34, A(dim(st.Gold), 0.1f), 7f, null, dim(st.Brass), 1f);
                Tx(visual, "Go", go, 12f, dim(st.Gold), bold, 0.14f, TextAlignmentOptions.Left, 13.5f + 12f, 130.5f, 110, 34);
                if (enabled) Icon(visual, "icon-chev", 13.5f + 141f - 8f - 18f, 138.5f, 18, st.Gold);
            }

            // the touch area, and the press and hover feedback
            var hit = Sdf.Plaque(cell, "Hit", Color.clear, Color.clear, 0f, 0f);
            SetSub(hit.rectTransform, 0, 0, W, H);
            hit.raycastTarget = enabled;
            var btn = hit.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = hit;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.interactable = enabled;
            var press = hit.gameObject.AddComponent<MenuPress>();
            press.Interactable = enabled;
            var sheenGraphic = face as SdfGraphic;
            if (primary)
            {
                press.Apply = (p, h) =>
                {
                    float lift = h * (1f - p) * 2f;
                    visual.anchoredPosition = new Vector2(0f, (lift - 5f * p) * S);
                    ledge.rectTransform.anchoredPosition = new Vector2(W / 2f * S, -(6f - 5f * p + H / 2f) * S);
                    MoveShadow(shadow, W / 2f, 92f + Mathf.Lerp(14f, 4f, p), W, 184f, Mathf.Lerp(16f, 6f, p), 12f, Mathf.Lerp(0.55f, 0.5f, p));
                };
            }
            else
            {
                press.Apply = (p, h) =>
                {
                    visual.anchoredPosition = new Vector2(0f, -3f * p * S);
                    if (enabled) hover.color = A(st.IconHover, h);
                };
            }

            // entrance, halo and sheen
            var haloPulse = Track.Loop(2.4f, 3.2f, CssEase.EaseInOut, new[] { 0f, 0.5f, 1f }, new[] { 0.35f, 0.85f, 0.35f });
            var sheen = Track.Loop(2.8f, 5f, CssEase.Ease, new[] { 0f, 0.2f, 1f }, new[] { -90f, 240f, 240f });
            var tilePos = cell;
            ticks.Add(t =>
            {
                cellG.alpha = Mathf.Clamp01(riseA.At(t));
                tilePos.anchoredPosition = home + new Vector2(0f, -riseY.At(t) * S);
                if (primary)
                {
                    haloG.alpha = haloPulse.At(t, 0.35f);
                    float left = sheen.At(t, -90f);
                    sheenGraphic.SetSheen((left + 28f - W / 2f) * S, 28f * S, 0.364f, 0.6f);
                }
            });
            return btn;
        }

        // ------------------------------------------------------------------------------ links

        void BuildLinks()
        {
            var group = NewBottom(stageLayer, "Links", 0f, 770f, 390f, 44f);
            var g = Group(group);
            Fade(g, FadeIn(1.9f, 0.6f));
            RulesBtn = Link(group, "How to play", "icon-book", 29.2f, 148.7f);
            Diamond(group, 190.6f + 1.2f, 17.8f + 1.2f);
            HouseBtn = Link(group, "House rules", "icon-list", 211.8f, 149f);
        }

        Button Link(Transform p, string text, string icon, float x, float w)
        {
            var host = NewSub(p, text, x, 0, w, 44);
            Icon(host, icon, 6, 14, 16, st.Soft);
            Tx(host, "Label", text.ToUpperInvariant(), 13f, st.Soft, st.Semi, 0.14f, TextAlignmentOptions.Left, 29, 0, w - 29, 44);
            var hit = Sdf.Plaque(host, "Hit", Color.clear, Color.clear, 0f, 0f);
            SetSub(hit.rectTransform, 0, 0, w, 44);
            hit.raycastTarget = true;
            var b = hit.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.targetGraphic = hit;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            hit.gameObject.AddComponent<MenuPress>().Apply = (pr, h) => host.localScale = Vector3.one * (1f - 0.04f * pr);
            return b;
        }

        /// <summary>The coin chip, centred under the tagline: coins and free online games left. A tap opens the Coins page.</summary>
        void BuildCoinChip()
        {
            var host = NewTop(stageLayer, "CoinChip", 117f, 304f, 156f, 30f);
            var g = Group(host);
            Fade(g, FadeIn(1.9f, 0.6f));
            var cc = NewSub(host, "Coins", 0f, 0f, 156f, 30f);
            Plaque(cc, "Chip", 0, 0, 156, 30, A(st.Ink, 0.92f), 8f, null, A(st.Gold, 0.7f), 1.2f);
            Plaque(cc, "Dot", 9, 7, 16, 16, st.Gold, 8f);
            coinValue = Tx(cc, "Value", "0", 14f, st.Cream, st.Bold, 0.04f, TextAlignmentOptions.Left, 33f, 5f, 56f, 20f);
            coinFree = Tx(cc, "Free", "", 9f, st.Soft, st.Semi, 0.14f, TextAlignmentOptions.Left, 82f, 9f, 70f, 13f);
            var cHit = Sdf.Plaque(cc, "Hit", Color.clear, Color.clear, 0f, 0f);
            SetSub(cHit.rectTransform, 0, 0, 156, 30);
            cHit.raycastTarget = true;
            CoinBtn = cHit.gameObject.AddComponent<Button>();
            CoinBtn.transition = Selectable.Transition.None;
            CoinBtn.targetGraphic = cHit;
            CoinBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            cHit.gameObject.AddComponent<MenuPress>().Apply = (pr, h) => cc.localScale = Vector3.one * (1f - 0.04f * pr);
        }

        // ---------------------------------------------------------------------------- top bar

        void BuildTopBar()
        {
            var bar = NewTop(stageLayer, "TopBar", 0f, 30f, 390f, 44f);
            var g = Group(bar);
            var inA = FadeIn(1.7f, 0.6f);
            var inY = Track.FromTo(1.7f, 0.6f, CssEase.Ease, -14f, 0f);
            var home = bar.anchoredPosition;
            ticks.Add(t => { g.alpha = inA.At(t); bar.anchoredPosition = home + new Vector2(0f, -inY.At(t) * S); });

            // the player chip: the name (Guest Player until the player sets one) over a small hint; a tap opens the name sheet
            var chip = NewSub(bar, "Profile", 0f, 0f, 270f, 44f);
            Octagon(chip, "Avatar", 16f, 0f, 44f, 2f, st.BrassHi, st.BrassLo, st.Ink);
            Icon(chip, "icon-user", 16f + 11f, 11f, 22, st.Gold);
            profileName = Tx(chip, "Name", "Guest Player", 15f, st.Cream, st.Bold, 0.05f, TextAlignmentOptions.Left, 70f, 5f, 190, 19f);
            profileHint = Tx(chip, "Hint", "TAP TO SET YOUR NAME", 9f, st.Soft, st.Semi, 0.14f, TextAlignmentOptions.Left, 70f, 25f, 190, 13f);
            var pHit = Sdf.Plaque(chip, "Hit", Color.clear, Color.clear, 0f, 0f);
            SetSub(pHit.rectTransform, 0, 0, 270, 44);
            pHit.raycastTarget = true;
            ProfileBtn = pHit.gameObject.AddComponent<Button>();
            ProfileBtn.transition = Selectable.Transition.None;
            ProfileBtn.targetGraphic = pHit;
            ProfileBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            pHit.gameObject.AddComponent<MenuPress>().Apply = (pr, h) => chip.localScale = Vector3.one * (1f - 0.03f * pr);

            SoundBtn = RoundButton(bar, "Sound", 276f, "icon-speaker");
            soundIcon = SoundBtn.transform.Find("Icon").GetComponent<Image>();
            SettingsBtn = RoundButton(bar, "Settings", 330f, "icon-sliders");
        }

        Button RoundButton(Transform p, string name, float x, string iconKey)
        {
            var host = NewSub(p, name, x, 0, 44, 44);
            var inner = Octagon(host, "Frame", 0, 0, 44, 2f, st.BrassHi, st.BrassLo, st.Ink);
            var iconHost = NewSub(host, "Icon", 12, 12, 20, 20);
            var im = iconHost.gameObject.AddComponent<Image>();
            im.sprite = art.Get(iconKey);
            im.color = st.Gold;
            im.preserveAspect = true;
            im.raycastTarget = false;
            var hit = Sdf.Plaque(host, "Hit", Color.clear, Color.clear, 0f, 0f);
            SetSub(hit.rectTransform, 0, 0, 44, 44);
            hit.raycastTarget = true;
            var b = hit.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.targetGraphic = hit;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            hit.gameObject.AddComponent<MenuPress>().Apply = (pr, h) =>
            {
                host.localScale = Vector3.one * (1f - 0.08f * pr);
                inner.color = Color.Lerp(st.Ink, st.IconHover, h);
            };
            // the button's own icon is named "Icon" so the sound toggle can swap its sprite
            iconHost.SetParent(b.transform, false);
            iconHost.name = "Icon";
            return b;
        }

        // ---------------------------------------------------------------------------- valance

        void BuildValance(Transform p)
        {
            var host = NewTop(p, "Valance", 0f, 0f, 390f, 18f);
            ShadowAt(host, "Shadow", 195f, 9f + 4f, 390f, 18f, 14f, 0f, new Color(0f, 0f, 0f, 0.5f));
            Plaque(host, "Cloth", 0, 0, 390, 16, st.ValanceTop, 0, st.ValanceBottom);
            Plaque(host, "Edge", 0, 16, 390, 2, st.Brass, 0);
        }

        // ---------------------------------------------------------------------------- overlay

        void BuildOverlay()
        {
            float cw = 0.52f * 390f;
            var sprite = MenuArt.Curtain(st, ix);
            curtainL = Curtain("CurtainL", sprite, true, cw, overlay);
            curtainR = Curtain("CurtainR", sprite, false, cw, overlay);
            BuildValance(overlay);

            var flash = Radial(overlay, "Flash", new Color(1f, 0.886f, 0.588f, 0.6f), new Color(1f, 0.886f, 0.588f, 0f), 0.5f, 0.78f, 0.7f, 0.45f, 1f);
            UIKit.Fill(flash.rectTransform);
            flashGroup = Group(flash);
            flashGroup.alpha = 0f;

            leaveText = UIKit.Txt(overlay, "Message", "Shuffling the deck…", 26f * S, st.Gold, FontStyles.Normal);
            UIKit.Display(leaveText);
            leaveText.characterSpacing = 0f;
            SetTop(leaveText.rectTransform, 0f, 400f, 390f, 32f);
            messageGroup = Group(leaveText);
            messageGroup.alpha = 0f;
        }

        /// <summary>The drapes stay a sliver wide at both edges of the screen once they have opened (6% of each curtain).</summary>
        void BuildStrips()
        {
            float cw = 0.52f * 390f;
            var sprite = MenuArt.Curtain(st, ix);
            var l = Curtain("StripL", sprite, true, cw, stageLayer);
            var r = Curtain("StripR", sprite, false, cw, stageLayer);
            float travel = 0.94f * cw * S;
            l.anchoredPosition = new Vector2(-travel, 0f);
            r.anchoredPosition = new Vector2(travel, 0f);
        }

        RectTransform Curtain(string name, Sprite sprite, bool left, float wCss, Transform parent)
        {
            var r = UIKit.NewRect(name, parent);
            r.anchorMin = new Vector2(left ? 0f : 1f, 0f);
            r.anchorMax = new Vector2(left ? 0f : 1f, 1f);
            r.pivot = new Vector2(left ? 0f : 1f, 0.5f);
            r.sizeDelta = new Vector2(wCss * S, 0f);
            r.anchoredPosition = Vector2.zero;
            var im = r.gameObject.AddComponent<Image>();
            im.sprite = sprite;
            im.raycastTarget = false;
            // the brass edge on the inner side
            var edge = Sdf.Plaque(r, "Edge", st.Gold, Color.clear, 0f, 0f, st.BrassLo);
            var er = edge.rectTransform;
            er.anchorMin = new Vector2(left ? 1f : 0f, 0f);
            er.anchorMax = new Vector2(left ? 1f : 0f, 1f);
            er.pivot = new Vector2(left ? 1f : 0f, 0.5f);
            er.sizeDelta = new Vector2(3f * S, 0f);
            er.anchoredPosition = Vector2.zero;
            return r;
        }

        // ============================================================================ run time

        sealed class Driver : MonoBehaviour
        {
            public HomeView Owner;
            void Update() { Owner.Tick(); }
            void OnDestroy() { Owner.Release(); }
        }

        void Release()
        {
            foreach (var t in softTextures) if (t != null) UnityEngine.Object.Destroy(t);
            softTextures.Clear();
            foreach (var m in ownedMaterials) if (m != null) UnityEngine.Object.Destroy(m);
            ownedMaterials.Clear();
        }

        /// <summary>Starts the entrance: in full on the first launch, short (everything already in place, a quick fade) after that.</summary>
        void Restart()
        {
            leaving = false;
            begun = false;
            leaveT = -1f;
            shownAt = Time.unscaledTime;
            if (shortEntrance)
            {
                t0 = Time.unscaledTime - 2.6f / speed;
                overlay.gameObject.SetActive(false);
            }
            else
            {
                t0 = Time.unscaledTime;
                overlay.gameObject.SetActive(true);
            }
            stageGroup.alpha = shortEntrance ? 0f : 1f;
            flashGroup.alpha = 0f;
            messageGroup.alpha = 0f;
            Tick();
        }

        /// <summary>Called when the player comes back from a game.</summary>
        public void Show()
        {
            Root.gameObject.SetActive(true);
            shortEntrance = true;
            Restart();
        }

        void SkipEntrance()
        {
            float t = (Time.unscaledTime - t0) * speed;
            if (!leaving && t < IntroEnd) t0 -= (IntroEnd - t) / speed;
        }

        /// <summary>The player chose a mode: the tile drops, the room flashes, the cards fold away and the curtains close. <paramref name="begin"/> runs when they are shut.</summary>
        public void PlayTransition(Action begin)
        {
            if (leaving) return;
            leaving = true;
            begun = false;
            leaveStart = Time.unscaledTime;
            onBegin = begin;
            overlay.gameObject.SetActive(true);
            Fx.Shuffle();
        }

        static readonly Track Flash = new Track(0f, 0.7f, CssEase.Ease, new[] { 0f, 0.2f, 1f }, new[] { 0f, 1f, 0f });
        static readonly Track MessageIn = Track.FromTo(0.9f, 0.4f, CssEase.Ease, 0f, 1f);

        void Tick()
        {
            if (Root == null || overlay == null) return;
            float now = Time.unscaledTime;
            float t = (now - t0) * speed;
            bool homeShown = Root.gameObject.activeInHierarchy;

            if (leaving)
            {
                float lt = now - leaveStart;
                if (!begun && lt >= 1.05f)
                {
                    begun = true;
                    beginAt = now;
                    onBegin?.Invoke();
                }
                leaveT = begun ? Mathf.Max(lt, 1.05f) : lt;
            }
            else leaveT = -1f;

            // ---- the curtains
            float open;
            if (leaving)
            {
                float lt = now - leaveStart;
                if (!begun) open = lt < 0.3f ? 1f : 1f - CssEase.Curtain.At(Mathf.Clamp01((lt - 0.3f) / 0.6f));
                else
                {
                    float ot = now - beginAt - 0.35f;
                    open = ot <= 0f ? 0f : CssEase.Curtain.At(Mathf.Clamp01(ot / 1.15f)) * 1.065f;
                    if (ot > 1.2f) { leaving = false; leaveT = -1f; overlay.gameObject.SetActive(false); }
                }
                flashGroup.alpha = Flash.At(lt, 0f);
                float m = MessageIn.At(lt, 0f);
                if (begun) m *= 1f - Mathf.Clamp01((now - beginAt - 0.35f) / 0.3f);
                messageGroup.alpha = m;
            }
            else
            {
                open = CssEase.Curtain.At(Mathf.Clamp01((t - 0.15f) / 1.15f));
                if (t > 1.4f && overlay.gameObject.activeSelf) overlay.gameObject.SetActive(false);
            }
            float travel = open * 0.94f * curtainL.rect.width;
            curtainL.anchoredPosition = new Vector2(-travel, 0f);
            curtainR.anchoredPosition = new Vector2(travel, 0f);

            if (!homeShown) return;
            if (shortEntrance && !leaving) stageGroup.alpha = Mathf.Clamp01((now - shownAt) / 0.5f);
            else stageGroup.alpha = 1f;
            for (int i = 0; i < ticks.Count; i++) ticks[i](t);
        }

        /// <summary>The name on the player chip: the saved one, or Guest Player when none is set.</summary>
        public void SetPlayerName(string name)
        {
            bool set = !string.IsNullOrWhiteSpace(name);
            if (profileName != null) profileName.text = set ? name.Trim() : "Guest Player";
            if (profileHint != null) profileHint.text = set ? "TAP TO EDIT" : "TAP TO SET YOUR NAME";
        }

        /// <summary>The coin chip: the balance and the free online games left today ("3 FREE").</summary>
        public void SetCoins(int coins, int freeLeft, bool known)
        {
            if (coinValue == null) return;
            coinValue.text = known ? coins.ToString() : "·";
            coinFree.text = known ? freeLeft + " FREE" : "";
        }

        public void SetSoundIcon(bool on)
        {
            if (soundIcon != null) soundIcon.sprite = art.Get(on ? "icon-speaker" : "icon-speaker-off");
        }
    }
}
