using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>
    /// Settings, laid out like the Pause menu (the "Ledger" mockup): the four tables as a list with a little picture, a name, a line about
    /// each and a tick on the one in use, then switches for sound, music and haptics. Choosing a table rebuilds every screen in its colours,
    /// type and card faces.
    /// </summary>
    public sealed class SettingsSheet : Sheet
    {
        public readonly Button[] ThemeBtns = new Button[4];
        public readonly Button SoundBtn, MusicBtn, HapticsBtn, CloseBtn, PrivacyBtn, TermsBtn, DeleteBtn;

        sealed class RowParts
        {
            public SdfGraphic Tile;
            public Image Glyph;
            public CanvasGroup Group;
            public SwitchView Switch;
        }

        const float X0 = 59.4f, CW = 853.2f, Gap = 32f, ThemeH = 150f, ThemeGap = 14f;

        // felt centre, rail and room colours for the little table drawn on each row
        static readonly string[] Felt = { "8A1E2E", "27412F", "26915F", "1E3266" };
        static readonly string[] Rail = { "D8B15F", "5A381F", "303532", "D2B068" };
        static readonly string[] Room = { "2A0A10", "3B2414", "0A0D0B", "050913" };

        readonly RowParts soundRow, musicRow, hapticsRow;

        public SettingsSheet(Transform parent, ArtLibrary art, bool hasMusic) : base(parent, art, "Settings", Sheet.ScrimAlpha)
        {
            var d = Themes.Current;
            int switchRows = hasMusic ? 3 : 2;
            float groupH = 151.5f + (switchRows - 1) * 153.5f;
            float themesH = 4 * ThemeH + 3 * ThemeGap;
            const float foot = 130f;
            const float linkH = 120f, dataH = 3 * linkH + 2 * 3f;
            float h = 59.4f + 150f + Gap + 42.1f + 14f + themesH + Gap + 42.1f + 17.3f + groupH + Gap + 42.1f + 17.3f + dataH + Gap + foot + 54f;
            MakeCardPanel(h);

            float y = 59.4f;
            // ---- head
            SK.T(Panel, "Preferences", SK.Q(2.7f), d.Dim, X0, y - 2f, 700f, 43.7f, TextAlignmentOptions.MidlineLeft, true, false, 22f, true);
            SK.T(Panel, "Settings", SK.Q(8.4f), d.Fg, X0, y + 50.2f, 700f, 99.8f, TextAlignmentOptions.MidlineLeft, false, true);
            var x = SK.Btn(Panel, art, "Close", X0 + CW - 102.6f, y, 102.6f, 102.6f, SK.Kind.X, SK.Mix(d.Sheet, d.Fg, 0.10f), SK.Line, d.Fg, null);
            SK.Icon(x.transform, art, "sk-close", (102.6f - 47.5f) * 0.5f, (102.6f - 47.5f) * 0.5f, 47.5f, d.Fg);
            x.onClick.AddListener(() => Hide());
            y += 150f + Gap;

            // ---- table theme
            SK.T(Panel, "Table theme", SK.Q(2.6f), d.Dim, X0 + SK.Q(1f), y, 842f, 42.1f, TextAlignmentOptions.MidlineLeft, true, false, 22f, true);
            y += 42.1f + 14f;
            int current = Themes.Current.Index;
            for (int i = 0; i < 4; i++)
            {
                ThemeBtns[i] = ThemeRow(art, i, y, i == current);
                y += ThemeH + ThemeGap;
            }
            y += Gap - ThemeGap;

            // ---- sound and feel
            SK.T(Panel, "Sound and feel", SK.Q(2.6f), d.Dim, X0 + SK.Q(1f), y, 842f, 42.1f, TextAlignmentOptions.MidlineLeft, true, false, 22f, true);
            y += 42.1f + 17.3f;
            var group = SK.Box(Panel, "Group", X0, y, CW, groupH, SK.Kind.Group, SK.Soft, SK.SoftLine);
            int row = 0;
            SoundBtn = SwitchRow(group.transform, art, row++, "sk-speaker", "Sound effects", "Cards, bids and buttons", out soundRow);
            if (hasMusic) MusicBtn = SwitchRow(group.transform, art, row++, "sk-music", "Music", "Plays on the menu and the table", out musicRow);
            HapticsBtn = SwitchRow(group.transform, art, row, "sk-haptics", "Haptics", "A tap when you play a card", out hapticsRow);
            y += groupH + Gap;

            // ---- privacy and data
            SK.T(Panel, "Privacy and data", SK.Q(2.6f), d.Dim, X0 + SK.Q(1f), y, 842f, 42.1f, TextAlignmentOptions.MidlineLeft, true, false, 22f, true);
            y += 42.1f + 17.3f;
            var data = SK.Box(Panel, "DataGroup", X0, y, CW, dataH, SK.Kind.Group, SK.Soft, SK.SoftLine);
            PrivacyBtn = LinkRow(data.transform, 0, "Privacy Policy", d.Fg);
            TermsBtn = LinkRow(data.transform, 1, "Terms of Use", d.Fg);
            DeleteBtn = LinkRow(data.transform, 2, "Delete my data", Theme.Coral);
            y += dataH + Gap;

            // ---- done
            CloseBtn = SK.Btn(Panel, art, "Done", X0, y, CW, foot, SK.Kind.Btn, d.Acc, d.Acc, d.AccFg, "Done");
        }

        /// <summary>One text row of the privacy group, with a divider above all but the first.</summary>
        Button LinkRow(Transform group, int index, string label, Color color)
        {
            var d = Themes.Current;
            float top = index * 123f;
            var btn = RowButton(group, top, 0f, 120f);
            if (index > 0) SK.Rect(group, "Divider", 3.24f, top - 3f, CW - 6.48f, 2.7f, SK.Alpha(SK.Line, 0.35f));
            LabelOf[btn] = SK.T(group, label, SK.Q(3.6f), color, 40f, top, CW - 140f, 120f, TextAlignmentOptions.MidlineLeft, false);
            SK.Icon(group, Art, "sk-chev", CW - 40f - 36f, top + 42f, 36f, d.Dim);
            return btn;
        }

        readonly System.Collections.Generic.Dictionary<Button, TextMeshProUGUI> LabelOf = new System.Collections.Generic.Dictionary<Button, TextMeshProUGUI>();

        /// <summary>Changes the words on a privacy row (the delete row asks to be tapped twice).</summary>
        public void SetRowLabel(Button b, string text) { if (LabelOf.TryGetValue(b, out var t)) t.text = text; }

        /// <summary>One table of the list: a little picture of it, its name and a line about it, and a tick when it is the one in use.</summary>
        Button ThemeRow(ArtLibrary art, int i, float y, bool selected)
        {
            var d = Themes.Current;
            var def = Themes.All[i];
            var b = SK.Btn(Panel, art, "Theme" + i, X0, y, CW, ThemeH, SK.Kind.Match, selected ? SK.Soft : Color.clear, selected ? d.Acc : SK.SoftLine, d.Fg, null);
            if (b.targetGraphic is SdfGraphic g) g.Set(selected ? SK.Soft : Color.clear, selected ? d.Acc : SK.SoftLine, selected ? 4.86f : 3.24f);
            var rt = b.transform;

            // a little table: the room, then an oval of felt inside its rail, with two cards on it in this table's colours
            const float tw = 208f, th = 118f, tx = 20f;
            float ty = (ThemeH - th) * 0.5f;
            var room = SK.Rect(rt, "Room", tx, ty, tw, th, Theme.Hex(Room[i]), 14f);
            var felt = Sdf.Rounded(room.transform, "Felt", Theme.Hex(Felt[i]), 999f, Theme.Hex(Rail[i]), 7f);
            SK.Place(felt.rectTransform, tw * 0.12f, th * 0.2f, tw * 0.76f, th * 0.6f);
            var card = Sdf.Rounded(felt.transform, "Card", def.Paper, 4f, def.PaperEdge, 1.5f);
            UIKit.Place(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-11f, 0f), new Vector2(27f, 40f));
            var card2 = Sdf.Rounded(felt.transform, "Card2", def.Paper, 4f, def.PaperEdge, 1.5f);
            UIKit.Place(card2.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(11f, 2f), new Vector2(27f, 40f));
            card2.rectTransform.localEulerAngles = new Vector3(0, 0, -8f);

            float textX = tx + tw + 26f;
            SK.T(rt, def.Name, SK.Q(4f), selected ? d.Acc : d.Fg, textX, 16f, 470f, 54f, TextAlignmentOptions.MidlineLeft, false, true);
            var blurb = SK.T(rt, def.Blurb, SK.Q(2.3f), d.Dim, textX, 72f, 480f, 74f, TextAlignmentOptions.TopLeft, false);
            blurb.textWrappingMode = TextWrappingModes.Normal;
            blurb.overflowMode = TextOverflowModes.Ellipsis;
            blurb.lineSpacing = Themes.Current.Index == 0 ? 14f : 0f;

            // the tick, or an empty ring
            const float rs = 62f;
            float rx = CW - rs - 28f, ry = (ThemeH - rs) * 0.5f;
            if (selected)
            {
                SK.Disc(rt, "Tick", rx + rs * 0.5f, ry + rs * 0.5f, rs, d.Acc);
                SK.Icon(rt, art, "sk-check", rx + 14f, ry + 14f, rs - 28f, d.AccFg);
            }
            else
            {
                var ring = Sdf.Disc(rt, "Ring", Color.clear);
                ring.Set(Color.clear, SK.Alpha(d.Dim, 0.45f), 3.24f);
                SK.Place(ring.rectTransform, rx, ry, rs, rs);
            }
            return b;
        }

        Button SwitchRow(Transform group, ArtLibrary art, int index, string icon, string title, string sub, out RowParts parts)
        {
            var d = Themes.Current;
            float top = index == 0 ? 0f : 151.5f + (index - 1) * 153.5f;
            float h = index == 0 ? 151.5f : 153.5f;
            float dy = 153.45f * index;
            var btn = RowButton(group, top, 0f, h);
            if (index > 0) SK.Rect(group, "Divider", 3.24f, top, CW - 6.48f, 2.7f, SK.Alpha(SK.Line, 0.35f));
            var tile = SK.Rect(group, "IconTile", 36.72f, 30.4f + dy, 90.72f, 90.72f, SK.Alpha(d.Acc, 0.16f), SK.IconRadius);
            tile.gameObject.AddComponent<CanvasGroup>();
            var glyph = SK.Icon(tile.transform, art, icon, 20.5f, 20.5f, 49.7f, d.Acc);
            SK.T(group, title, SK.Q(4f), d.Fg, 162f, 28.1f + dy, 483.9f, 51.8f, TextAlignmentOptions.MidlineLeft);
            SK.T(group, sub, SK.Q(2.9f), d.Dim, 162f, 84.3f + dy, 483.9f, 39.1f, TextAlignmentOptions.MidlineLeft, false);
            var sw = SwitchView.Create(group, 680.4f, 38f + dy, true);
            parts = new RowParts { Tile = tile, Glyph = glyph, Group = tile.GetComponent<CanvasGroup>(), Switch = sw };
            btn.onClick.AddListener(Fx.Toggle);
            return btn;
        }

        /// <summary>A transparent full-width button, the tap target of a row.</summary>
        static Button RowButton(Transform p, float y, float x, float h)
        {
            var g = SK.Rect(p, "Row", x, y, CW, h, Color.clear);
            g.raycastTarget = true;
            var b = g.gameObject.AddComponent<Button>();
            b.targetGraphic = g;
            b.transition = Selectable.Transition.None;
            return b;
        }

        void ApplyRow(RowParts r, bool on)
        {
            if (r == null) return;
            var d = Themes.Current;
            r.Switch.Set(on);
            r.Tile.color = on ? SK.Alpha(d.Acc, 0.16f) : SK.Alpha(d.Fg, 0.10f);
            r.Tile.SetVerticesDirty();
            r.Glyph.color = on ? d.Acc : d.Dim;
            r.Group.alpha = on ? 1f : 0.45f;
        }

        public void SetSoundLabel(bool on) => ApplyRow(soundRow, on);
        public void SetMusicLabel(bool on) => ApplyRow(musicRow, on);
        public void SetHapticsLabel(bool on) => ApplyRow(hapticsRow, on);
    }
}
