using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Game28.Game
{
    /// <summary>
    /// Colours and type of the start screen in each table theme. The layout, shapes and motion are the same for all four (the Velvet Curtain
    /// design); only these values change. The Velvet Room values are the design artifact's own.
    /// </summary>
    public sealed class MenuStyle
    {
        // backdrop: radial stops at 0, 45%, 80% and 100%
        public Color BgCentre, BgMid, BgBase, BgEdge;
        public Color FoldLight;                 // highlight of the drape folds
        public Color CurtainDark, CurtainLight;
        public Color ValanceTop, ValanceBottom;

        public Color Gold, Brass, BrassHi, BrassLo, Cream, Soft, Ink;
        public Color TitleTop, TitleMid, TitleLow, TitleEdge, TitleShadow;   // the 28's four gradient stops and its hard shadow
        public Color Spot, Sparkle, Mote;
        public Color TableTop, TableMid, TableBottom;
        public Color RailHi, RailMid, RailLo;

        public Color Tile0, Tile1, Tile2, Tile3;   // the gold tile's gradient (stops at 0, 42%, 60%, 100%)
        public Color Ledge, TileSub;
        public Color LacquerTop, LacquerBottom, IconDeep, IconHover;

        public Color SignTop, SignBottom;       // the title marquee's body (top and bottom of its gradient)

        public string BoldFont, SemiFont;
        public const string LogoFont = "AlfaSlabOne-Regular";   // the title sign is set in this font in every theme
        public TMP_FontAsset Logo => Font(LogoFont);

        static Color H(string hex, float a = 1f)
        {
            var c = Theme.Hex(hex);
            c.a = a;
            return c;
        }

        static readonly Dictionary<string, TMP_FontAsset> fonts = new Dictionary<string, TMP_FontAsset>();

        public static TMP_FontAsset Font(string name)
        {
            if (fonts.TryGetValue(name, out var f) && f != null) return f;
            f = Resources.Load<TMP_FontAsset>("Fonts/" + name + " SDF");
            if (f == null) f = UIKit.Font;
            fonts[name] = f;
            return f;
        }

        public TMP_FontAsset Bold => Font(BoldFont);
        public TMP_FontAsset Semi => Font(SemiFont);

        public static MenuStyle For(int theme)
        {
            switch (theme)
            {
                case 1: return heir ?? (heir = Heirloom());
                case 2: return tour ?? (tour = Tournament());
                case 3: return obs ?? (obs = Observatory());
                default: return deco ?? (deco = Velvet());
            }
        }

        static MenuStyle deco, heir, tour, obs;

        static MenuStyle Velvet() => new MenuStyle
        {
            BgCentre = H("7A1626"), BgMid = H("4A0C17"), BgBase = H("22060B"), BgEdge = H("140407"),
            FoldLight = H("FF8CA0"), CurtainDark = H("33060E"), CurtainLight = H("701628"),
            ValanceTop = H("5A0F1C"), ValanceBottom = H("2E060D"),
            Gold = H("E2B65A"), Brass = H("B8893A"), BrassHi = H("F1CF7E"), BrassLo = H("8C6424"),
            Cream = H("F3E3C0"), Soft = H("D9BC86"), Ink = H("2A0A10"),
            TitleTop = H("FBE7AE"), TitleMid = H("E2B65A"), TitleLow = H("A8762A"), TitleEdge = H("E9C473"), TitleShadow = H("3A0A12"),
            Spot = H("FFE2AA"), Sparkle = H("FFF3C8"), Mote = H("FBE7AE"),
            TableTop = H("1E080E"), TableMid = H("0E0305"), TableBottom = H("070203"),
            RailHi = H("F6D88A"), RailMid = H("B8893A"), RailLo = H("6E4C18"),
            Tile0 = H("F8DE96"), Tile1 = H("E8BE62"), Tile2 = H("C99A44"), Tile3 = H("B8893A"),
            Ledge = H("5A3A10"), TileSub = H("4A1A1F"),
            LacquerTop = H("2E0C14"), LacquerBottom = H("12040A"), IconDeep = H("1A060B"), IconHover = H("45111C"),
            SignTop = H("B5233B"), SignBottom = H("5A0E1E"),
            BoldFont = "JosefinSans-Bold", SemiFont = "JosefinSans-SemiBold",
        };

        static MenuStyle Heirloom() => new MenuStyle
        {
            BgCentre = H("5E3B22"), BgMid = H("3C2616"), BgBase = H("24160B"), BgEdge = H("140C06"),
            FoldLight = H("FFDFA0"), CurtainDark = H("15291D"), CurtainLight = H("2F5C42"),
            ValanceTop = H("3A2616"), ValanceBottom = H("1E150D"),
            Gold = H("D6B46A"), Brass = H("B8944F"), BrassHi = H("F3D995"), BrassLo = H("6B4F1E"),
            Cream = H("F1E6CC"), Soft = H("DCC894"), Ink = H("1E150D"),
            TitleTop = H("FBEBC0"), TitleMid = H("D6B46A"), TitleLow = H("9C7A36"), TitleEdge = H("E6CB86"), TitleShadow = H("2A1B0E"),
            Spot = H("FFDDA6"), Sparkle = H("FFF3D0"), Mote = H("F5DFA8"),
            TableTop = H("24170D"), TableMid = H("120B06"), TableBottom = H("090503"),
            RailHi = H("F3D995"), RailMid = H("B8944F"), RailLo = H("6B4F1E"),
            Tile0 = H("F5DD9C"), Tile1 = H("E4C676"), Tile2 = H("C9A455"), Tile3 = H("A8843E"),
            Ledge = H("6B4F1E"), TileSub = H("4A3418"),
            LacquerTop = H("33241A"), LacquerBottom = H("1A110A"), IconDeep = H("1E150D"), IconHover = H("3A2818"),
            SignTop = H("8E2A32"), SignBottom = H("481419"),
            BoldFont = "Manrope-Bold", SemiFont = "Manrope-SemiBold",
        };

        static MenuStyle Tournament() => new MenuStyle
        {
            BgCentre = H("1D6644"), BgMid = H("11402B"), BgBase = H("08231A"), BgEdge = H("060F0B"),
            FoldLight = H("A8FFD6"), CurtainDark = H("0A2418"), CurtainLight = H("1B5C3C"),
            ValanceTop = H("17492F"), ValanceBottom = H("0A2216"),
            Gold = H("F0BF48"), Brass = H("C79A2A"), BrassHi = H("FFD36B"), BrassLo = H("8A6410"),
            Cream = H("F4F6F2"), Soft = H("C3CFC7"), Ink = H("111111"),
            TitleTop = H("FFEBA6"), TitleMid = H("F0BF48"), TitleLow = H("B88A1A"), TitleEdge = H("F8D468"), TitleShadow = H("07170F"),
            Spot = H("FFF0C8"), Sparkle = H("FFF6D8"), Mote = H("FFE9A8"),
            TableTop = H("0B1A13"), TableMid = H("060E0A"), TableBottom = H("040806"),
            RailHi = H("FFD36B"), RailMid = H("D9A12C"), RailLo = H("8A6410"),
            Tile0 = H("FFD36B"), Tile1 = H("F0BF48"), Tile2 = H("D9A12C"), Tile3 = H("C08F1E"),
            Ledge = H("7A5A0C"), TileSub = H("3A2C08"),
            LacquerTop = H("15271E"), LacquerBottom = H("09130E"), IconDeep = H("07130E"), IconHover = H("1B3326"),
            SignTop = H("1E8A58"), SignBottom = H("0B4128"),
            BoldFont = "Archivo-ExtraBold", SemiFont = "Archivo-Bold",
        };

        static MenuStyle Observatory() => new MenuStyle
        {
            BgCentre = H("22357A"), BgMid = H("14204A"), BgBase = H("0B1430"), BgEdge = H("050913"),
            FoldLight = H("9DB7FF"), CurtainDark = H("0B1430"), CurtainLight = H("1F3174"),
            ValanceTop = H("14204A"), ValanceBottom = H("0B1430"),
            Gold = H("E6C677"), Brass = H("D6B66E"), BrassHi = H("F6E4AE"), BrassLo = H("8A6E2E"),
            Cream = H("EEE4C8"), Soft = H("C9C0A2"), Ink = H("0B1430"),
            TitleTop = H("FFF3CF"), TitleMid = H("E6C677"), TitleLow = H("B8964A"), TitleEdge = H("F2D78F"), TitleShadow = H("050913"),
            Spot = H("D6E2FF"), Sparkle = H("FFFFFF"), Mote = H("DCE6FF"),
            TableTop = H("0B1430"), TableMid = H("060B1E"), TableBottom = H("03060F"),
            RailHi = H("F6E4AE"), RailMid = H("D6B66E"), RailLo = H("8A6E2E"),
            Tile0 = H("F6E4AE"), Tile1 = H("E6C677"), Tile2 = H("C9A455"), Tile3 = H("B8964A"),
            Ledge = H("6B5A2E"), TileSub = H("2E3A5C"),
            LacquerTop = H("14204A"), LacquerBottom = H("0A1330"), IconDeep = H("070D22"), IconHover = H("1D2C66"),
            SignTop = H("2F4DB0"), SignBottom = H("14246A"),
            BoldFont = "Manrope-Bold", SemiFont = "Manrope-SemiBold",
        };

        /// <summary>The look of a switched-off control: the artifact's saturate(.35) brightness(.75).</summary>
        public static Color Dimmed(Color c)
        {
            float g = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
            return new Color(Mathf.Lerp(g, c.r, 0.35f) * 0.75f, Mathf.Lerp(g, c.g, 0.35f) * 0.75f, Mathf.Lerp(g, c.b, 0.35f) * 0.75f, c.a);
        }
    }
}
