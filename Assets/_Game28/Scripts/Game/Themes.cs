using System;
using UnityEngine;

namespace Game28.Game
{
    /// <summary>How the score is shown in a theme: a chip above the trick, a walnut peg rail, or a segmented bar.</summary>
    public enum ScoreStyle { Chip, PegRail, Segments }

    /// <summary>
    /// One of the four tables from the design artifact (Docs/visual-directions): colours, type, corner shapes, the table's rail and felt
    /// and the way the score is drawn. Every value below is copied from that page's theme tokens (--hud-bg, --acc, --rad and so on).
    /// </summary>
    public sealed class ThemeDef
    {
        public string Key;            // art file prefix: deco, heir, tour, obs
        public string Name, Blurb;
        public string BackKey;        // card back sprite
        public string UiFont, DispFont;
        public bool DispIsBigNumber = true;

        public Color HudTop, HudBottom, Line, Fg, Dim, Acc, AccFg, TeamA, TeamB, Chip, Slot;
        public Color Paper, PaperEdge, Ink, SuitRed, SuitLite, Sheet, Scrim;
        public Color RoomEdge;        // used for the start screen backdrop and scrims

        public float Rad, RadBtn, RadChip; // corner radii in cqw; 999 is a pill
        public float Chamfer;              // HUD plaque corner cut in cqw (the Velvet Room's lacquer plaques); 0 for the rounded themes
        public bool DoubleRule;            // Heirloom: a second hairline inside every plaque
        public float Grain;                // felt noise strength from the artifact (--grain)
        public ScoreStyle Score;
        public int Index;                  // shader theme id
        public float SheetRadius;          // corner radius of the big sheets, canvas px (0: chamfered like the plaques)
        public bool FourColourSuits;      // off in every theme: the card faces are black and red only, so players never confuse a third or fourth colour

        public Color Glass => new Color(Fg.r, Fg.g, Fg.b, 0.07f);
        public Color Glass2 => new Color(Fg.r, Fg.g, Fg.b, 0.13f);
    }

    public static class Themes
    {
        static Color H(string hex, float a = 1f)
        {
            var c = Theme.Hex(hex);
            c.a = a;
            return c;
        }

        static Color Rgba(float r, float g, float b, float a) => new Color(r / 255f, g / 255f, b / 255f, a);

        public static readonly ThemeDef[] All =
        {
            new ThemeDef
            {
                Key = "deco", Index = 0, Name = "Velvet Room", Blurb = "Oxblood velvet, black lacquer and a brass-inlaid rail.",
                BackKey = "back_artdeco", UiFont = "JosefinSans-Regular", DispFont = "Limelight-Regular",
                HudTop = H("22080D"), HudBottom = H("140407"), Line = H("B8893A"), Fg = H("F3E3C0"), Dim = H("C7A774"),
                Acc = H("E2B65A"), AccFg = H("2A0A10"), TeamA = H("E2B65A"), TeamB = H("66B9A3"),
                Chip = Rgba(14, 3, 5, 0.78f), Slot = Rgba(242, 214, 150, 0.45f),
                Paper = H("F6ECD5"), PaperEdge = H("CDB273"), Ink = H("1B1920"), SuitRed = H("9A1C2C"), SuitLite = H("E07A84"),
                Sheet = H("1A060B"), Scrim = new Color(0.05f, 0.01f, 0.02f, 0.7f), RoomEdge = H("120306"),
                Rad = 0f, RadBtn = 0f, RadChip = 0f, Chamfer = 1.8f, DoubleRule = false, Grain = 0.32f, Score = ScoreStyle.Chip, SheetRadius = 0f,
            },
            new ThemeDef
            {
                Key = "heir", Index = 1, Name = "Heirloom", Blurb = "Walnut, green leather tooled in gold and engraved cards.",
                BackKey = "back_scrollwork", UiFont = "Manrope-SemiBold", DispFont = "PlayfairDisplay-BlackItalic",
                HudTop = H("1E150D"), HudBottom = H("1E150D"), Line = H("B8944F"), Fg = H("F1E6CC"), Dim = H("BFA779"),
                Acc = H("D6B46A"), AccFg = H("1E150D"), TeamA = H("EDE2C6"), TeamB = H("C0483A"),
                Chip = Rgba(22, 15, 9, 0.8f), Slot = Rgba(214, 180, 106, 0.45f),
                Paper = H("F6EEDC"), PaperEdge = H("CDBB92"), Ink = H("15201A"), SuitRed = H("A3242B"), SuitLite = H("A3242B"),
                Sheet = H("1E150D"), Scrim = new Color(0.07f, 0.04f, 0.02f, 0.72f), RoomEdge = H("331E10"),
                Rad = 1.4f, RadBtn = 999f, RadChip = 999f, Chamfer = 0f, DoubleRule = true, Grain = 0.22f, Score = ScoreStyle.PegRail, SheetRadius = 26f,
            },
            new ThemeDef
            {
                Key = "tour", Index = 2, Name = "Tournament", Blurb = "Green baize, bridge-club order and four-colour suits.",
                BackKey = "back_grid", UiFont = "Archivo-Bold", DispFont = "Archivo-ExtraBold",
                HudTop = H("0F1512"), HudBottom = H("0F1512"), Line = H("2F3C35"), Fg = H("F4F6F2"), Dim = H("93A39A"),
                Acc = H("F0BF48"), AccFg = H("111111"), TeamA = H("F0BF48"), TeamB = H("7FB2FF"),
                Chip = Rgba(10, 14, 12, 0.82f), Slot = Rgba(255, 255, 255, 0.4f),
                Paper = H("FBFBF7"), PaperEdge = H("D3D9CF"), Ink = H("16181A"), SuitRed = H("D2283A"), SuitLite = H("D2283A"),
                Sheet = H("0F1512"), Scrim = new Color(0.02f, 0.04f, 0.03f, 0.72f), RoomEdge = H("0A0D0B"),
                Rad = 1.4f, RadBtn = 0.9f, RadChip = 0.9f, Chamfer = 0f, DoubleRule = false, Grain = 0.4f, Score = ScoreStyle.Segments, SheetRadius = 18f,
            },
            new ThemeDef
            {
                Key = "obs", Index = 3, Name = "Observatory", Blurb = "Midnight felt, brass instruments and a star chart.",
                BackKey = "back_nightsky", UiFont = "Manrope-SemiBold", DispFont = "Marcellus-Regular",
                HudTop = Rgba(9, 16, 38, 0.92f), HudBottom = Rgba(9, 16, 38, 0.92f), Line = Rgba(214, 182, 110, 0.7f), Fg = H("EEE4C8"), Dim = H("A9A07F"),
                Acc = H("E6C677"), AccFg = H("0B1430"), TeamA = H("E6C677"), TeamB = H("9DB7FF"),
                Chip = Rgba(6, 11, 28, 0.8f), Slot = Rgba(230, 198, 119, 0.45f),
                Paper = H("F6EFDF"), PaperEdge = H("CDB98A"), Ink = H("1A2747"), SuitRed = H("A3263C"), SuitLite = H("E07A84"),
                Sheet = H("091026"), Scrim = new Color(0.02f, 0.03f, 0.08f, 0.72f), RoomEdge = H("050913"),
                Rad = 999f, RadBtn = 999f, RadChip = 999f, Chamfer = 0f, DoubleRule = false, Grain = 0.2f, Score = ScoreStyle.Chip, SheetRadius = 48f,
            },
        };

        public static ThemeDef Current { get; private set; } = All[0];

        const string PrefKey = "g28.theme";

        /// <summary>Loads the saved choice (the Velvet Room by default) and applies it.</summary>
        public static void LoadSaved()
        {
            int i = Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, 0), 0, All.Length - 1);
            Apply(i);
        }

        public static void Save(int index)
        {
            PlayerPrefs.SetInt(PrefKey, index);
            PlayerPrefs.Save();
        }

        /// <summary>Points every colour, font and card sprite name at the chosen theme. The screens must be rebuilt afterwards.</summary>
        public static void Apply(int index)
        {
            var d = All[Mathf.Clamp(index, 0, All.Length - 1)];
            Current = d;
            Theme.Apply(d);
            CardView.BackKey = d.BackKey;
            UIKit.ResetFonts();
        }
    }

    /// <summary>Builds the plaque shapes of the current theme so every screen picks up its corners and borders.</summary>
    public static class Look
    {
        public enum Kind { Hud, Button, Chip }

        public static float Radius(Kind k)
        {
            var d = Themes.Current;
            return k == Kind.Hud ? d.Rad : k == Kind.Button ? d.RadBtn : d.RadChip;
        }

        /// <summary>A bordered plaque (HUD tile, chip, pill) in the current theme's corner style. Sizes in canvas px, the chamfer in cqw.</summary>
        public static SdfGraphic Plaque(Transform parent, string name, Kind kind, Color fill, Color line, float lineWidth, Color? bottom = null, float chamferCq = -1f)
        {
            var d = Themes.Current;
            float cut = chamferCq >= 0f ? chamferCq : d.Chamfer;
            SdfGraphic g;
            if (d.Chamfer > 0f && kind == Kind.Hud)
            {
                g = Sdf.Plaque(parent, name, fill, line, lineWidth, L.C(cut), bottom);
            }
            else if (d.Chamfer > 0f)
            {
                g = Sdf.Plaque(parent, name, fill, line, lineWidth, 0f, bottom); // the Velvet Room's buttons and chips are plain rectangles
            }
            else
            {
                g = Sdf.Rounded(parent, name, fill, L.C(Radius(kind)), line, lineWidth);
                if (bottom.HasValue) g.color2 = bottom.Value;
                if (d.DoubleRule && kind == Kind.Hud && lineWidth > 0f) g.prm = new Vector4(g.prm.x, 2f, 1f, 0f); // an inner hairline 2 px inside the border
            }
            return g;
        }
    }
}
