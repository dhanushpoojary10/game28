using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>Pieces of the playing-with-friends screens (Docs/visual-directions/lobby.html). Sizes in canvas px at 1080 wide.</summary>
    public static class LobbyKit
    {
        /// <summary>The six face colours a player picks from. They do not change with the theme.</summary>
        public static readonly Color[] Faces =
        {
            Theme.Hex("E2B65A"), Theme.Hex("66B9A3"), Theme.Hex("E07A84"), Theme.Hex("9DB7FF"), Theme.Hex("C9A0E8"), Theme.Hex("F09A5B"),
        };

        public static Color Face(int i) => Faces[Mathf.Clamp(i, 0, Faces.Length - 1)];

        public static string Initial(string name) => string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();

        /// <summary>A face: the colour disc with the initial, a gap ring in the sheet colour and an outer ring.</summary>
        public static TextMeshProUGUI FaceDisc(Transform p, float cx, float cy, float d, Color face, string initial, Color ring, float ringW, float gap, float fontPx)
        {
            var d0 = Themes.Current;
            if (ringW > 0f) SK.Disc(p, "Ring", cx, cy, d + 2f * (gap + ringW), ring);
            if (gap > 0f) SK.Disc(p, "Gap", cx, cy, d + 2f * gap, d0.Sheet);
            SK.Disc(p, "Face", cx, cy, d, face);
            return SK.T(p, initial, fontPx, d0.Sheet, cx - d * 0.5f, cy - d * 0.5f, d, d, TextAlignmentOptions.Midline, false, true);
        }

        /// <summary>A single-line text field with the sheet's look; the phone's keyboard opens on tap.</summary>
        public static TMP_InputField Input(Transform p, string name, float x, float y, float w, float h, float px, Color fg, Color fill, Color border,
            string placeholder, TextAlignmentOptions align, bool display, float padX, float spacing = 0f)
        {
            var d = Themes.Current;
            var box = Sdf.Rounded(p, name, fill, SK.CardRadius, border, 3.24f);
            SK.Place(box.rectTransform, x, y, w, h);
            box.raycastTarget = true;
            var area = UIKit.NewRect("Text Area", box.transform);
            UIKit.Fill(area, padX, 0, padX, 0);
            area.gameObject.AddComponent<RectMask2D>();
            var ph = UIKit.Txt(area, "Placeholder", placeholder, px, SK.Alpha(d.Fg, 0.22f), display ? FontStyles.Normal : FontStyles.Bold, align);
            var tx = UIKit.Txt(area, "Text", "", px, fg, display ? FontStyles.Normal : FontStyles.Bold, align);
            foreach (var t in new[] { ph, tx })
            {
                if (display) UIKit.Display(t);
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.characterSpacing = spacing;
                UIKit.Fill(t.rectTransform);
            }
            var inp = box.gameObject.AddComponent<TMP_InputField>();
            inp.textViewport = area;
            inp.textComponent = tx;
            inp.placeholder = ph;
            inp.targetGraphic = box;
            inp.transition = Selectable.Transition.None;
            inp.fontAsset = tx.font;
            inp.pointSize = px;
            inp.lineType = TMP_InputField.LineType.SingleLine;
            inp.customCaretColor = true;
            inp.caretColor = d.Acc;
            inp.caretWidth = 4;
            inp.selectionColor = SK.Alpha(d.Acc, 0.35f);
            return inp;
        }
    }

    /// <summary>An icon in a padded tile, then a label, the pair centred in a button. Measures when enabled, because the text width is not known before.</summary>
    public sealed class TileLabelFit : MonoBehaviour
    {
        public TextMeshProUGUI Text;
        public RectTransform Tile, Icon;
        public float W, H, TileSize, Gap;

        void OnEnable() => Fit();

        public void Fit()
        {
            if (Text == null || Tile == null || Icon == null) return;
            Text.ForceMeshUpdate();
            float tw = Text.preferredWidth;
            float x0 = (W - (TileSize + Gap + tw)) * 0.5f, ty = (H - TileSize) * 0.5f, pad = (TileSize - Icon.sizeDelta.x) * 0.5f;
            SK.Place(Tile, x0, ty, TileSize, TileSize);
            SK.Place(Icon, x0 + pad, ty + pad, Icon.sizeDelta.x, Icon.sizeDelta.x);
            SK.Place(Text.rectTransform, x0 + TileSize + Gap, 0f, tw + 4f, H);
        }
    }

    /// <summary>A pill sized to its text and centred on a point: the name and role tags under a face. Measures when enabled.</summary>
    public sealed class CenterPill : MonoBehaviour
    {
        public TextMeshProUGUI Text;
        public float CenterX, Top, Height, Pad, MinWidth;

        void OnEnable() => Fit();

        public void Fit()
        {
            if (Text == null) return;
            Text.ForceMeshUpdate();
            float w = Mathf.Max(MinWidth, Text.preferredWidth + Pad * 2f);
            SK.Place((RectTransform)transform, CenterX - w * 0.5f, Top, w, Height);
            SK.Place(Text.rectTransform, 0f, 0f, w, Height);
        }
    }

    /// <summary>An icon and a line of text centred together across a width (the Wi-Fi line, the searching line).</summary>
    public sealed class CenterRow : MonoBehaviour
    {
        public RectTransform Icon;
        public TextMeshProUGUI Text;
        public float Width, Top, Height, Gap, IconSize;
        public bool LeftAligned;
        public float Left;

        void OnEnable() => Fit();

        public void Fit()
        {
            if (Text == null) return;
            Text.ForceMeshUpdate();
            float tw = Text.preferredWidth;
            float x0 = LeftAligned ? Left : (Width - (IconSize + Gap + tw)) * 0.5f;
            SK.Place(Icon, x0, Top + (Height - IconSize) * 0.5f, IconSize, IconSize);
            SK.Place(Text.rectTransform, x0 + IconSize + Gap, Top, tw + 4f, Height);
        }
    }

    /// <summary>
    /// Keeps a centred sheet panel above the phone's keyboard. While the keyboard is up the panel slides up until its bottom edge clears the
    /// keyboard, never past a small margin from the top of the screen; when the keyboard closes it settles back to the middle.
    /// </summary>
    public sealed class KeyboardLift : MonoBehaviour
    {
        public RectTransform Root, Panel;
        public System.Action<float> Apply;
        float cur, held, keyboardSeen = -10f;

        /// <summary>How long the sheet stays up after the keyboard disappears. Tapping a button on the sheet closes the keyboard the moment the finger
        /// goes down; if the sheet then slides down at once, the button leaves from under the finger and the tap never lands.</summary>
        const float Grace = 0.45f;

        /// <summary>The keyboard's height in screen pixels, or 0 when none is showing. Falls back to a typical share of the screen if the phone does not report it.</summary>
        static float KeyboardPx()
        {
            if (!TouchScreenKeyboard.visible) return 0f;
            float h = TouchScreenKeyboard.area.height;
            return h > 1f ? h : Screen.height * 0.42f;
        }

        void Update()
        {
            if (Root == null || Panel == null || Apply == null || Screen.height <= 0) return;
            float target = 0f;
            float kb = KeyboardPx();
            if (kb > 0f)
            {
                keyboardSeen = Time.unscaledTime;
                float canvasH = Root.rect.height;
                float kbCanvas = kb * canvasH / Screen.height;
                float baseBottom = (canvasH - Panel.rect.height) * 0.5f; // where the panel's bottom edge sits with no lift
                target = Mathf.Clamp(kbCanvas + 30f - baseBottom, 0f, Mathf.Max(0f, baseBottom - 45f));
                held = target;
            }
            else if (Time.unscaledTime - keyboardSeen < Grace) target = held;   // keyboard just closed: keep the sheet where the finger is
            cur = Mathf.Abs(cur - target) < 0.5f ? target : Mathf.Lerp(cur, target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            Apply(cur);
        }

        void OnDisable()
        {
            cur = held = 0f;
            keyboardSeen = -10f;
            Apply?.Invoke(0f);
        }
    }

    /// <summary>A soft ring that pulses outward: the "looking for tables" light.</summary>
    public sealed class ScanPulse : MonoBehaviour
    {
        public SdfGraphic Glow;
        public Color Tint;
        public float Size;

        void Update()
        {
            float k = (Time.unscaledTime % 1.6f) / 1.6f;
            float s = Size + 2f * SK.Q(2.4f) * k;
            Glow.rectTransform.sizeDelta = new Vector2(s, s);
            Glow.color = SK.Alpha(Tint, 0.6f * (1f - k));
            Glow.SetVerticesDirty();
        }
    }

    /// <summary>
    /// The table drawn from above, as the lobby shows it: this phone's player at the bottom, the partner opposite, the opponents left and
    /// right, with each person's face and name, or a computer where nobody sits.
    /// </summary>
    public sealed class TableDiagram
    {
        public const float W = 831.6f, H = 583.2f;

        public struct Spot
        {
            public bool Person, Fresh;
            public string Name, Tag;
            public int Face;
        }

        readonly RectTransform root;
        readonly ArtLibrary art;
        readonly List<GameObject> spots = new List<GameObject>();
        static readonly Vector2[] At = { new Vector2(0.5f, 0.84f), new Vector2(0.86f, 0.5f), new Vector2(0.5f, 0.16f), new Vector2(0.14f, 0.5f) };

        public TableDiagram(Transform parent, ArtLibrary art, float x, float y)
        {
            this.art = art;
            var d = Themes.Current;
            root = UIKit.NewRect("Table", parent);
            SK.Place(root, x, y, W, H);
            var oval = Sdf.Rounded(root, "Oval", SK.Felt, 999f, SK.Rail, SK.Q(1f));
            SK.Place(oval.rectTransform, SK.Q(14f), SK.Q(8f), W - 2f * SK.Q(14f), H - 2f * SK.Q(8f));
            float cy = H * 0.5f;
            SK.T(root, "Your team", SK.Q(2.4f), d.TeamA, 0f, cy - 42.1f + 0.6f, W, 38.9f, TextAlignmentOptions.Midline, true, false, 16f, true);
            SK.T(root, "Them", SK.Q(2.4f), d.TeamB, 0f, cy + 3.2f, W, 38.9f, TextAlignmentOptions.Midline, true, false, 16f, true);
        }

        /// <summary>The four seats (by seat number) as this phone sees them: <paramref name="mySeat"/> is drawn at the bottom.</summary>
        public void Set(Spot[] bySeat, int mySeat)
        {
            foreach (var g in spots) if (g != null) Object.Destroy(g);
            spots.Clear();
            var d = Themes.Current;
            for (int s = 0; s < 4; s++)
            {
                int pos = (s - mySeat + 4) & 3;
                bool mine = (s & 1) == (mySeat & 1);
                var tc = mine ? d.TeamA : d.TeamB;
                var sp = bySeat[s];
                var g = UIKit.NewRect("Seat" + s, root);
                SK.Place(g, 0f, 0f, W, H);
                spots.Add(g.gameObject);
                float cx = At[pos].x * W, cy = At[pos].y * H, top = cy - 102.6f;
                if (sp.Person)
                {
                    bool me = s == mySeat;
                    if (me) SK.Disc(g, "Glow", cx, top + 54f, 108f + 2f * SK.Q(1.6f), SK.Alpha(d.Acc, 0.45f));
                    LobbyKit.FaceDisc(g, cx, top + 54f, 108f, LobbyKit.Face(sp.Face), LobbyKit.Initial(sp.Name), tc, SK.Q(0.5f), SK.Q(0.5f), SK.Q(4.4f));
                    if (sp.Fresh) g.gameObject.AddComponent<PopIn>();
                }
                else
                {
                    SK.Disc(g, "Ring", cx, top + 54f, 108f + 2f * SK.Q(0.8f), SK.Alpha(d.Fg, 0.25f));
                    SK.Disc(g, "Gap", cx, top + 54f, 108f + 2f * SK.Q(0.5f), d.Sheet);
                    SK.Disc(g, "Bot", cx, top + 54f, 108f, SK.Mix(d.Sheet, d.Fg, 0.16f));
                }
                if (!sp.Person) SK.Icon(g, art, "sk-bot", cx - 27f, top + 27f, 54f, d.Dim);
                Pill(g, sp.Person ? sp.Name : "Computer", SK.Q(3f), d.Fg, true, cx, top + 114.5f, 48.6f, SK.Q(1.2f), 0f, false);
                Pill(g, sp.Tag, SK.Q(2.2f), d.Dim, true, cx, top + 169.6f, 35.6f, SK.Q(1f), 14f, true);
            }
        }

        static void Pill(Transform p, string text, float px, Color c, bool bold, float cx, float top, float h, float pad, float spacing, bool upper)
        {
            var d = Themes.Current;
            var bg = Sdf.Rounded(p, "Pill", SK.Alpha(d.Sheet, 0.8f), SK.ButtonRadius);
            var t = SK.T(bg.transform, text, px, c, 0f, 0f, 10f, h, TextAlignmentOptions.Midline, bold, false, spacing, upper);
            var fit = bg.gameObject.AddComponent<CenterPill>();
            fit.Text = t;
            fit.CenterX = cx;
            fit.Top = top;
            fit.Height = h;
            fit.Pad = pad;
            fit.Fit();
        }
    }

    /// <summary>A face that just arrived fades in.</summary>
    public sealed class PopIn : MonoBehaviour
    {
        float t;
        CanvasGroup g;

        void OnEnable() { t = 0f; g = SK.Fade(gameObject, 0f); }

        void Update()
        {
            if (t >= 1f) return;
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / 0.5f);
            g.alpha = Tw.OutCubic(t);
        }
    }
}
