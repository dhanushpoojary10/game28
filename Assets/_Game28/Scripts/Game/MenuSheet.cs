using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>
    /// The menu behind the hamburger button, laid out like the page Docs/visual-directions/sheets-redesign.html: the match score, switches for
    /// sound, music and haptics, how to play, and Leave or Resume. Leave asks first.
    /// </summary>
    public sealed class MenuSheet : Sheet
    {
        public readonly Button HowBtn, SoundBtn, HapticsBtn, MusicBtn, LeaveBtn, CloseBtn;

        sealed class RowParts
        {
            public SdfGraphic Tile;
            public Image Glyph;
            public CanvasGroup Group;
            public SwitchView Switch;
        }

        const float X0 = 59.4f, CW = 853.2f, Gap = 38.88f;

        readonly RowParts soundRow, musicRow, hapticsRow;
        readonly TextMeshProUGUI eyebrow, youNum, themNum;
        TextMeshProUGUI matchNote, leaveAsk, leaveNote;
        readonly SdfGraphic youBar, themBar;
        readonly GameObject footNormal, footConfirm;
        readonly float hNormal, hConfirm;
        int shownTo = 15;

        public MenuSheet(Transform parent, ArtLibrary art, bool hasMusic) : base(parent, art, "Menu", Sheet.ScrimAlpha)
        {
            var d = Themes.Current;
            int switchRows = hasMusic ? 3 : 2;
            float groupH = 151.5f + (switchRows - 1) * 153.5f;
            // 59.4 padding, head 150, match 231.6, label 42.1 + 17.3 + group, how to play 151.5, foot 144.7, 54 padding, 38.88 between blocks
            float foot = 144.7f;
            hNormal = 59.4f + 150f + Gap + 231.6f + Gap + 42.1f + 17.3f + groupH + Gap + 151.5f + Gap + foot + 54f;
            hConfirm = hNormal + 136.1f;
            MakeCardPanel(hNormal);

            float y = 59.4f;
            // ---- head
            eyebrow = SK.T(Panel, "Round 1 · Paused", SK.Q(2.7f), d.Dim, X0, y - 2f, 700f, 43.7f, TextAlignmentOptions.MidlineLeft, true, false, 22f, true);
            SK.T(Panel, "Menu", SK.Q(8.4f), d.Fg, X0, y + 50.2f, 700f, 99.8f, TextAlignmentOptions.MidlineLeft, false, true);
            var x = SK.Btn(Panel, art, "Close", X0 + CW - 102.6f, y, 102.6f, 102.6f, SK.Kind.X, SK.Mix(d.Sheet, d.Fg, 0.10f), SK.Line, d.Fg, null);
            SK.Icon(x.transform, art, "sk-close", (102.6f - 47.5f) * 0.5f, (102.6f - 47.5f) * 0.5f, 47.5f, d.Fg);
            x.onClick.AddListener(() => Hide());
            y += 150f + Gap;

            // ---- match
            var match = SK.Box(Panel, "Match", X0, y, CW, 231.6f, SK.Kind.Match, SK.Soft, SK.SoftLine);
            BuildTeam(match.transform, 36.72f, "You", d.TeamA, out youNum, out youBar);
            BuildTeam(match.transform, 36.72f + 368.28f + 43.2f, "Them", d.TeamB, out themNum, out themBar);
            matchNote = SK.T(match.transform, "First team to 15 wins", SK.Q(2.5f), d.Dim, 0f, 161f, CW, 40.5f, TextAlignmentOptions.Midline, false, false, 8f);
            y += 231.6f + Gap;

            // ---- sound and feel
            SK.T(Panel, "Sound and feel", SK.Q(2.6f), d.Dim, X0 + SK.Q(1f), y, 842f, 42.1f, TextAlignmentOptions.MidlineLeft, true, false, 22f, true);
            y += 42.1f + 17.3f;
            var group = SK.Box(Panel, "Group", X0, y, CW, groupH, SK.Kind.Group, SK.Soft, SK.SoftLine);
            int row = 0;
            SoundBtn = SwitchRow(group.transform, art, row++, "sk-speaker", "Sound effects", "Cards, bids and buttons", out soundRow);
            if (hasMusic) MusicBtn = SwitchRow(group.transform, art, row++, "sk-music", "Music", "Plays on the menu and the table", out musicRow);
            HapticsBtn = SwitchRow(group.transform, art, row, "sk-haptics", "Haptics", "A tap when you play a card", out hapticsRow);
            y += groupH + Gap;

            // ---- how to play
            var how = SK.Box(Panel, "HowGroup", X0, y, CW, 151.5f, SK.Kind.Group, SK.Soft, SK.SoftLine);
            HowBtn = RowButton(how.transform, 0f, 0f, 151.5f);
            Tile(how.transform, art, "sk-guide", 36.72f, 30.3f, true);
            SK.T(how.transform, "How to play", SK.Q(4f), d.Fg, 162f, 28.0f, 583.3f, 51.8f, TextAlignmentOptions.MidlineLeft);
            SK.T(how.transform, "The rules of 28 in one page", SK.Q(2.9f), d.Dim, 162f, 84.2f, 583.3f, 39.1f, TextAlignmentOptions.MidlineLeft, false);
            SK.Icon(how.transform, art, "sk-chev", 779.8f, 57.3f, 36.72f, d.Dim);
            y += 151.5f + Gap;

            // ---- foot: Leave and Resume, or the question first
            footNormal = Foot(Panel, y);
            var ask = SK.Btn(footNormal.transform, art, "Leave", 0f, 0f, 364.8f, foot, SK.Kind.Btn, d.Sheet, SK.Alpha(Theme.Coral, 0.65f), Theme.Coral, "Leave", "sk-door");
            CloseBtn = SK.Btn(footNormal.transform, art, "Resume", 397.2f, 0f, 456f, foot, SK.Kind.Btn, d.Acc, d.Acc, d.AccFg, "Resume", "sk-play");
            ask.onClick.AddListener(() => SetConfirm(true));

            footConfirm = Foot(Panel, y);
            leaveAsk = SK.T(footConfirm.transform, "Leave this round?", SK.Q(3.2f), d.Fg, 0f, 0f, CW, 51.9f, TextAlignmentOptions.Midline, false);
            leaveNote = SK.T(footConfirm.transform, "The cards dealt so far are lost.", SK.Q(2.8f), d.Dim, 0f, 58.3f, CW, 45.3f, TextAlignmentOptions.Midline, false);
            var stay = SK.Btn(footConfirm.transform, art, "Stay", 0f, 136f, 364.8f, foot, SK.Kind.Btn, SK.Mix(d.Sheet, d.Fg, 0.09f), SK.Line, d.Fg, "Stay");
            LeaveBtn = SK.Btn(footConfirm.transform, art, "ConfirmLeave", 397.2f, 136f, 456f, foot, SK.Kind.Btn, d.Sheet, SK.Alpha(Theme.Coral, 0.65f), Theme.Coral, "Leave", "sk-door");
            stay.onClick.AddListener(() => SetConfirm(false));
            footConfirm.SetActive(false);
        }

        static GameObject Foot(Transform p, float y)
        {
            var rt = UIKit.NewRect("Foot", p);
            SK.Place(rt, X0, y, CW, 144.7f);
            return rt.gameObject;
        }

        void BuildTeam(Transform p, float x, string label, Color team, out TextMeshProUGUI num, out SdfGraphic bar)
        {
            var d = Themes.Current;
            SK.T(p, label, SK.Q(2.6f), d.Dim, x, 53.5f, 200f, 42f, TextAlignmentOptions.MidlineLeft, true, false, 16f, true);
            num = SK.T(p, "0", SK.Q(6.4f), team, x + 368.28f - 200f, 28.1f, 200f, 69.1f, TextAlignmentOptions.MidlineRight, false, true);
            SK.Rect(p, "Track", x, 110.2f, 368.28f, 14.04f, SK.Alpha(d.Fg, 0.14f), 999f);
            bar = SK.Rect(p, "Fill", x, 110.2f, 0f, 14.04f, team, 999f);
        }

        Button SwitchRow(Transform group, ArtLibrary art, int index, string icon, string title, string sub, out RowParts parts)
        {
            var d = Themes.Current;
            float top = index == 0 ? 0f : 151.5f + (index - 1) * 153.5f;
            float h = index == 0 ? 151.5f : 153.5f;
            float dy = 153.45f * index;
            var btn = RowButton(group, top, 0f, h);
            if (index > 0) SK.Rect(group, "Divider", 3.24f, top, CW - 6.48f, 2.7f, SK.Alpha(SK.Line, 0.35f));
            var tile = Tile(group, art, icon, 36.72f, 30.4f + dy, true);
            SK.T(group, title, SK.Q(4f), d.Fg, 162f, 28.1f + dy, 483.9f, 51.8f, TextAlignmentOptions.MidlineLeft);
            SK.T(group, sub, SK.Q(2.9f), d.Dim, 162f, 84.3f + dy, 483.9f, 39.1f, TextAlignmentOptions.MidlineLeft, false);
            var sw = SwitchView.Create(group, 680.4f, 38f + dy, true);
            parts = new RowParts { Tile = tile.Item1, Glyph = tile.Item2, Group = tile.Item1.GetComponent<CanvasGroup>(), Switch = sw };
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

        static (SdfGraphic, Image) Tile(Transform p, ArtLibrary art, string icon, float x, float y, bool on)
        {
            var d = Themes.Current;
            var g = SK.Rect(p, "IconTile", x, y, 90.72f, 90.72f, SK.Alpha(d.Acc, 0.16f), SK.IconRadius);
            g.gameObject.AddComponent<CanvasGroup>();
            var glyph = SK.Icon(g.transform, art, icon, 20.5f, 20.5f, 49.7f, d.Acc);
            return (g, glyph);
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

        void SetConfirm(bool ask)
        {
            footNormal.SetActive(!ask);
            footConfirm.SetActive(ask);
            SetPanelHeight(ask ? hConfirm : hNormal);
        }

        /// <summary>Editor aid: opens the leave question.</summary>
        public void PreviewConfirm() => SetConfirm(true);

        public override void Show()
        {
            SetConfirm(false);
            base.Show();
        }

        /// <summary>Fills the match strip: points of each team out of the target, and the round being played.</summary>
        public void SetMatch(int you, int them, int to, int round, bool single = false)
        {
            shownTo = Mathf.Max(1, to);
            eyebrow.text = single ? "Single Round · Paused" : "Round " + round + " · Paused";
            if (matchNote != null) matchNote.text = single ? "One deal · no game points" : "First team to " + shownTo + " wins";
            // leaving in the middle of a match ends the whole match, not just this deal
            leaveAsk.text = single ? "Leave this round?" : "Leave the match?";
            leaveNote.text = single ? "The cards dealt so far are lost." : "The match score is lost.";
            youNum.text = single ? "–" : you.ToString();
            themNum.text = single ? "–" : them.ToString();
            if (single) you = them = 0;
            youBar.rectTransform.sizeDelta = new Vector2(368.28f * Mathf.Clamp01(you / (float)shownTo), 14.04f);
            themBar.rectTransform.sizeDelta = new Vector2(368.28f * Mathf.Clamp01(them / (float)shownTo), 14.04f);
        }

        public void SetSoundLabel(bool on) => ApplyRow(soundRow, on);
        public void SetMusicLabel(bool on) => ApplyRow(musicRow, on);
        public void SetHapticsLabel(bool on) => ApplyRow(hapticsRow, on);
    }
}
