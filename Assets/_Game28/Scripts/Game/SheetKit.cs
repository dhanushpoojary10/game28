using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>
    /// Building blocks of the menu and bidding sheets, copied from the design page (Docs/visual-directions/sheets-redesign.html).
    /// All sizes are canvas pixels at the 1080 wide reference (1 cqw = 10.8 px); positions are measured from a parent's top-left corner,
    /// y pointing down, exactly as the page lays them out.
    /// </summary>
    public static class SK
    {
        public const float Cq = 10.8f;
        public static float Q(float cqw) => cqw * Cq;

        public enum Kind { Panel, Group, Match, Btn, X, Seat, Stake, Tile }

        /// <summary>Corner shape per theme: radii in px (999 = round), the Velvet Room cuts its corners instead.</summary>
        sealed class Style
        {
            public bool Chamfer;
            public float PanelR, BtnR, CardR, IconR, SwitchR, KnobR, CellR;
            public Color Line, Felt, Rail;
        }

        static Style[] styles;

        static Style Cur
        {
            get
            {
                if (styles == null)
                {
                    styles = new[]
                    {
                        new Style { Chamfer = true, Line = Theme.Hex("B8893A"), Felt = Theme.Hex("8A1E2E"), Rail = Theme.Hex("D8B15F") },
                        new Style { PanelR = Q(2.6f), BtnR = 999f, CardR = Q(2f), IconR = 999f, SwitchR = 999f, KnobR = 999f, CellR = Q(1.2f), Line = Theme.Hex("B8944F"), Felt = Theme.Hex("27412F"), Rail = Theme.Hex("5A381F") },
                        new Style { PanelR = Q(1.7f), BtnR = Q(1.5f), CardR = Q(1.2f), IconR = Q(1f), SwitchR = Q(1.2f), KnobR = Q(0.8f), CellR = Q(0.8f), Line = Theme.Hex("46574D"), Felt = Theme.Hex("26915F"), Rail = Theme.Hex("303532") },
                        new Style { PanelR = Q(2.4f), BtnR = 999f, CardR = Q(2f), IconR = 999f, SwitchR = 999f, KnobR = 999f, CellR = Q(1.2f), Line = Theme.Hex("8E7C52"), Felt = Theme.Hex("1E3266"), Rail = Theme.Hex("D2B068") },
                    };
                }
                return styles[Themes.Current.Index];
            }
        }

        public static bool Chamfered => Cur.Chamfer;
        public static Color Line => Cur.Line;
        public static float ButtonRadius => Cur.BtnR;
        public static float IconRadius => Cur.IconR;
        public static float CellRadius => Cur.CellR;
        public static float SwitchRadius => Cur.SwitchR;
        public static float KnobRadius => Cur.KnobR;
        public static float PanelRadius => Cur.PanelR;
        public static float CardRadius => Cur.CardR;
        public static Color Felt => Cur.Felt;
        public static Color Rail => Cur.Rail;

        static ThemeDef D => Themes.Current;

        /// <summary>CSS color-mix(in srgb, b t, a): t of b over a.</summary>
        public static Color Mix(Color a, Color b, float t) => new Color(Mathf.Lerp(a.r, b.r, t), Mathf.Lerp(a.g, b.g, t), Mathf.Lerp(a.b, b.b, t), 1f);

        /// <summary>A per-theme pixel nudge: Velvet Room, Heirloom, Tournament, Observatory.</summary>
        public static float Nudge(float deco, float heir, float tour, float obs)
        {
            switch (Themes.Current.Index) { case 1: return heir; case 2: return tour; case 3: return obs; default: return deco; }
        }

        public static Color Alpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        public static Color Sheet => D.Sheet;
        /// <summary>The soft panel colour of rows and plaques: 6% of the text colour over the sheet.</summary>
        public static Color Soft => Mix(D.Sheet, D.Fg, 0.06f);
        public static Color SoftLine => Alpha(Line, 0.5f);

        public static void Place(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(x, -y);
        }

        static float Cut(Kind k)
        {
            switch (k)
            {
                case Kind.Panel: return Q(3.6f);
                case Kind.Group: return Q(2.4f);
                case Kind.Match: return Q(1.8f);
                case Kind.Btn: return Q(2f);
                case Kind.X: return Q(1.4f);
                case Kind.Seat: return Q(1.6f);
                case Kind.Stake: return Q(1.6f);
                default: return Q(2.4f);
            }
        }

        static float Radius(Kind k)
        {
            var s = Cur;
            switch (k)
            {
                case Kind.Panel: return s.PanelR;
                case Kind.Btn:
                case Kind.X: return s.BtnR;
                default: return s.CardR;
            }
        }

        /// <summary>A bordered plaque of the theme: cut corners in the Velvet Room, rounded corners elsewhere.</summary>
        public static SdfGraphic Box(Transform parent, string name, float x, float y, float w, float h, Kind kind, Color fill, Color border, float bw = 3.24f)
        {
            SdfGraphic g;
            if (Cur.Chamfer)
            {
                g = Sdf.Plaque(parent, name, fill, border, bw, Cut(kind));
                g.prm = new Vector4(Cut(kind), 1f, 0f, 0f);
            }
            else g = Sdf.Rounded(parent, name, fill, Radius(kind), border, bw);
            Place(g.rectTransform, x, y, w, h);
            return g;
        }

        public static SdfGraphic Rect(Transform parent, string name, float x, float y, float w, float h, Color fill, float radius = 0f)
        {
            var g = Sdf.Rounded(parent, name, fill, radius);
            Place(g.rectTransform, x, y, w, h);
            return g;
        }

        public static SdfGraphic Disc(Transform parent, string name, float cx, float cy, float diameter, Color fill)
        {
            var g = Sdf.Disc(parent, name, fill);
            Place(g.rectTransform, cx - diameter * 0.5f, cy - diameter * 0.5f, diameter, diameter);
            return g;
        }

        public static TextMeshProUGUI T(Transform p, string s, float px, Color c, float x, float y, float w, float h,
            TextAlignmentOptions al = TextAlignmentOptions.MidlineLeft, bool bold = true, bool disp = false, float spacing = 0f, bool upper = false)
        {
            var style = (bold ? FontStyles.Bold : FontStyles.Normal) | (upper ? FontStyles.UpperCase : 0);
            var t = UIKit.Txt(p, "T", s, px, c, style, al);
            if (disp) UIKit.Display(t);
            t.characterSpacing = spacing;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.richText = true;
            // text sits a little differently in each typeface: nudged so each theme's lines land where the design page puts them
            float[] bodyDy = { 0f, 0.125f, 0.07f, 0.09f }, dispDy = { 0f, 0.12f, 0.066f, 0.078f };
            int ti = Themes.Current.Index;
            Place(t.rectTransform, x, y - px * 0.07f + px * (disp ? dispDy[ti] : bodyDy[ti]), w, h);
            return t;
        }

        public static Image Icon(Transform p, ArtLibrary art, string key, float x, float y, float size, Color color)
        {
            var im = UIKit.Img(p, "Icon", art != null ? art.Get(key) : null, color);
            im.preserveAspect = true;
            Place(im.rectTransform, x, y, size, size);
            return im;
        }

        /// <summary>Greys a group out the way the page does with opacity.</summary>
        public static CanvasGroup Fade(GameObject go, float alpha)
        {
            var cg = go.GetComponent<CanvasGroup>();
            if (cg == null) cg = go.AddComponent<CanvasGroup>();
            cg.alpha = alpha;
            return cg;
        }

        /// <summary>The page's button: a plaque with a centred label and an optional icon to its left.</summary>
        public static Button Btn(Transform parent, ArtLibrary art, string name, float x, float y, float w, float h, Kind kind, Color fill, Color border, Color fg,
            string label, string iconKey = null, float fontPx = -1f)
        {
            var g = Box(parent, name, x, y, w, h, kind, fill, border);
            g.raycastTarget = true;
            var b = g.gameObject.AddComponent<Button>();
            b.targetGraphic = g;
            b.transition = Selectable.Transition.None;
            g.gameObject.AddComponent<ButtonMotion>();
            if (!string.IsNullOrEmpty(label))
            {
                float px = fontPx > 0f ? fontPx : Q(4.1f);
                var t = T(g.transform, label, px, fg, 0, 0, w, h, TextAlignmentOptions.Midline);
                if (iconKey != null)
                {
                    // icon and label side by side, centred as a pair; measured when the sheet becomes active
                    var ic = Icon(g.transform, art, iconKey, 0, 0, Q(4.6f), fg);
                    var fit = g.gameObject.AddComponent<IconLabelFit>();
                    fit.Text = t;
                    fit.Icon = ic.rectTransform;
                    fit.W = w;
                    fit.H = h;
                }
            }
            return b;
        }

        public static void SetEnabled(Button b, bool on, float dimAlpha = 0.38f)
        {
            if (b == null) return;
            b.interactable = on;
            Fade(b.gameObject, on ? 1f : dimAlpha);
        }

        /// <summary>The inner hairline drawn inside a sheet panel.</summary>
        public static void PanelRule(Transform panel, float w, float h)
        {
            SdfGraphic g;
            float inset;
            var rule = Alpha(Line, 0.55f);
            if (Cur.Chamfer)
            {
                inset = Q(1.6f);
                g = Sdf.Plaque(panel, "Rule", Color.clear, rule, Q(0.25f), Q(2.4f));
                g.prm = new Vector4(Q(2.4f), 1f, 0f, 0f);
            }
            else
            {
                inset = Q(1.5f);
                g = Sdf.Rounded(panel, "Rule", Color.clear, Mathf.Max(0f, Cur.PanelR - Q(1f)), rule, Q(0.25f));
            }
            g.rectTransform.anchorMin = Vector2.zero;
            g.rectTransform.anchorMax = Vector2.one;
            g.rectTransform.offsetMin = new Vector2(inset, inset);
            g.rectTransform.offsetMax = new Vector2(-inset, -inset);
        }
    }

    /// <summary>The on/off switch of the menu: a track and a knob that slides with a small overshoot while the colours blend.</summary>
    public sealed class SwitchView : MonoBehaviour
    {
        public const float W = 136.08f, H = 75.6f, Knob = 56.16f, Pad = 9.72f, Travel = 60.48f;

        SdfGraphic track, knob;
        float t, target;
        bool on;

        public bool On => on;

        public static SwitchView Create(Transform parent, float x, float y, bool value)
        {
            var g = SK.Rect(parent, "Switch", x, y, W, H, Color.clear, SK.SwitchRadius);
            var sv = g.gameObject.AddComponent<SwitchView>();
            sv.track = g;
            sv.knob = SK.Rect(g.transform, "Knob", Pad, Pad, Knob, Knob, Color.white, SK.KnobRadius);
            sv.on = value;
            sv.t = sv.target = value ? 1f : 0f;
            sv.Apply();
            return sv;
        }

        public void Set(bool value, bool instant = false)
        {
            on = value;
            target = value ? 1f : 0f;
            if (instant || !isActiveAndEnabled) { t = target; Apply(); }
        }

        void OnEnable() { t = target; Apply(); }

        void Update()
        {
            if (Mathf.Approximately(t, target)) return;
            t = Mathf.MoveTowards(t, target, Time.unscaledDeltaTime / 0.26f);
            Apply();
        }

        void Apply()
        {
            var d = Themes.Current;
            float c = Mathf.Clamp01(t / 0.85f);
            var offFill = SK.Alpha(d.Fg, 0.2f);
            var offLine = SK.Alpha(SK.Line, 0.6f);
            var onLine = SK.Alpha(d.AccFg, 0.25f);
            track.Set(Color.Lerp(offFill, d.Acc, c), Color.Lerp(offLine, onLine, c), 3.24f);
            if (track.shape == SdfShape.Rounded) track.SetPrm(SK.SwitchRadius);
            knob.Set(Color.Lerp(d.Fg, d.AccFg, c), Color.clear, 0f);
            // the knob overshoots a little at the end of its run
            float e = t >= 1f ? 1f : (t <= 0f ? 0f : Tw.OutBack(t));
            ((RectTransform)knob.transform).anchoredPosition = new Vector2(Pad + Travel * e, -Pad);
        }
    }

    /// <summary>The expanding, fading ring around the avatar of the seat whose turn it is (the artifact's 1.6 s pulse).</summary>
    public sealed class SeatPulse : MonoBehaviour
    {
        SdfGraphic disc;
        public Color Tint;
        float baseRadius;

        public static SeatPulse Attach(SdfGraphic g, float radius, Color tint)
        {
            var p = g.gameObject.AddComponent<SeatPulse>();
            p.disc = g;
            p.baseRadius = radius;
            p.Tint = tint;
            return p;
        }

        void Update()
        {
            float ph = (Time.unscaledTime % 1.6f) / 1.6f;
            float a, s;
            if (ph < 0.3f) { float k = ph / 0.3f; a = 0.45f * k; s = Mathf.Lerp(1f, 1.8f, k); }
            else if (ph < 0.6f) { float k = (ph - 0.3f) / 0.3f; a = 0.45f * (1f - k); s = Mathf.Lerp(1.8f, 2.4f, k); }
            else { a = 0f; s = 1f; }
            float d = (baseRadius + SK.Q(s)) * 2f;
            var rt = disc.rectTransform;
            var centre = rt.anchoredPosition + new Vector2(rt.sizeDelta.x * 0.5f, -rt.sizeDelta.y * 0.5f);
            rt.sizeDelta = new Vector2(d, d);
            rt.anchoredPosition = centre + new Vector2(-d * 0.5f, d * 0.5f);
            disc.Set(SK.Alpha(Tint, a), Color.clear, 0f);
        }
    }

    /// <summary>Centres an icon and a label as one group inside a button. Measures the text when the button is enabled.</summary>
    public sealed class IconLabelFit : MonoBehaviour
    {
        public TextMeshProUGUI Text;
        public RectTransform Icon;
        public float W, H;

        void OnEnable() => Fit();

        public void Fit()
        {
            if (Text == null || Icon == null) return;
            Text.ForceMeshUpdate();
            float tw = Text.preferredWidth;
            float icon = Icon.sizeDelta.x, gap = SK.Q(2f);
            float x0 = (W - (icon + gap + tw)) * 0.5f;
            SK.Place(Icon, x0, (H - icon) * 0.5f, icon, icon);
            SK.Place(Text.rectTransform, x0 + icon + gap, 0f, tw + 4f, H);
            Text.alignment = TextAlignmentOptions.MidlineLeft;
        }
    }

    /// <summary>Sizes a bid status pill to its text (at least 97.2 px wide, 15 px of padding each side).</summary>
    public sealed class PillFit : MonoBehaviour
    {
        public TextMeshProUGUI Text;
        public float BoxW = 198.7f, Top = 200.3f, H = 58.3f;

        void OnEnable() => Fit();

        public void Fit()
        {
            if (Text == null) return;
            Text.ForceMeshUpdate();
            float w = Mathf.Max(97.2f, Text.preferredWidth + 30.2f);
            SK.Place((RectTransform)transform, (BoxW - w) * 0.5f, Top, w, H);
            SK.Place(Text.rectTransform, 0f, -2f + SK.Nudge(0f, 2f, 2f, 2f), w, H);
        }
    }
}
