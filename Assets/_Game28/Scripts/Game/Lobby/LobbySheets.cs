using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>Shared pieces of the lobby sheets: the head (eyebrow, title, close button) and the rules strip.</summary>
    public abstract class LobbySheet : Sheet
    {
        protected const float X0 = 59.4f, CW = 853.2f, Gap = 38.88f, FootH = 144.7f;
        protected TextMeshProUGUI Eyebrow, Title;
        public Button CloseBtn { get; protected set; }

        protected LobbySheet(Transform parent, ArtLibrary art, string name) : base(parent, art, name, Sheet.ScrimAlpha) { }

        protected void Head(string eyebrow, string title, bool withClose)
        {
            var d = Themes.Current;
            Eyebrow = SK.T(Panel, eyebrow, SK.Q(2.7f), d.Dim, X0, 57.4f, 760f, 43.7f, TextAlignmentOptions.MidlineLeft, true, false, 22f, true);
            Title = SK.T(Panel, title, SK.Q(8.4f), d.Fg, X0, 109.6f, withClose ? CW - 102.6f - 24f : CW, 99.8f, TextAlignmentOptions.MidlineLeft, false, true);
            // a long title shrinks to fit beside the close button instead of running under it
            Title.enableAutoSizing = true;
            Title.fontSizeMax = SK.Q(8.4f);
            Title.fontSizeMin = SK.Q(6f);
            if (!withClose) return;
            CloseBtn = SK.Btn(Panel, Art, "Close", X0 + CW - 102.6f, 59.4f, 102.6f, 102.6f, SK.Kind.X, SK.Mix(d.Sheet, d.Fg, 0.10f), SK.Line, d.Fg, null);
            SK.Icon(CloseBtn.transform, Art, "sk-close", (102.6f - 47.5f) * 0.5f, (102.6f - 47.5f) * 0.5f, 47.5f, d.Fg);
        }

        /// <summary>"House rules: Standard · first to 15", with an optional Change link on the right.</summary>
        protected TextMeshProUGUI RulesStrip(float y, bool change, out Button changeBtn, Transform parent = null)
        {
            var d = Themes.Current;
            var box = SK.Box(parent != null ? parent : Panel, "Rules", X0, y, CW, 100.4f, SK.Kind.Match, SK.Soft, SK.SoftLine);
            var t = SK.T(box.transform, "", SK.Q(3f), d.Dim, 36.7f, 25.9f, 640f, 48.6f, TextAlignmentOptions.MidlineLeft, false);
            changeBtn = null;
            if (change)
            {
                var hit = SK.Rect(box.transform, "Change", 703f, 25.9f, 113.5f, 48.6f, Color.clear);
                hit.raycastTarget = true;
                changeBtn = hit.gameObject.AddComponent<Button>();
                changeBtn.transition = Selectable.Transition.None;
                SK.T(hit.transform, "<u>Change</u>", SK.Q(3f), d.Acc, 0f, 0f, 113.5f, 48.6f, TextAlignmentOptions.MidlineRight, false);
            }
            return t;
        }

        /// <summary>A boxed note with a warning icon (the design's .notice): returns the box so it can be shown or hidden.</summary>
        protected SdfGraphic NoticeBox(Transform parent, string rich, float y, float h, out TextMeshProUGUI text)
        {
            var d = Themes.Current;
            var box = SK.Box(parent, "Notice", X0, y, CW, h, SK.Kind.Match, SK.Soft, SK.SoftLine);
            SK.Icon(box.transform, Art, "sk-warn", 36.7f, 28.1f + 3.2f, 54f, d.Acc);
            float tx = 36.7f + 54f + 26f;
            text = SK.T(box.transform, rich, SK.Q(2.9f), d.Dim, tx, 28.1f, CW - tx - 36.7f, h - 56.2f, TextAlignmentOptions.TopLeft, false);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.lineSpacing = 14f;
            return box;
        }

        protected static string B(string s) => "<b><color=#" + ColorUtility.ToHtmlStringRGB(Themes.Current.Fg) + ">" + s + "</color></b>";

        /// <summary>A short line of status under a control: red for a problem, green for progress.</summary>
        protected TextMeshProUGUI Status(float y)
        {
            var t = SK.T(Panel, "", SK.Q(3f), Theme.Coral, X0, y, CW, 46.7f, TextAlignmentOptions.Midline, false);
            t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }
    }

    /// <summary>Screen 1: your name and face, then Host a table or Join a table.</summary>
    public sealed class FriendsSheet : LobbySheet
    {
        public readonly Button HostBtn, JoinBtn;
        public readonly TMP_InputField NameField;
        readonly List<GameObject> faceViews = new List<GameObject>();
        readonly RectTransform faceRow, modeRow;
        TextMeshProUGUI hostSub, joinSub;
        int face;
        bool online;

        public string PlayerName => string.IsNullOrWhiteSpace(NameField.text) ? "Player" : NameField.text.Trim();
        public int Face => face;
        public event Action Changed;
        /// <summary>The player switched between Same Wi-Fi (false) and Online (true).</summary>
        public event Action<bool> ModeChosen;
        public bool Online => online;

        public FriendsSheet(Transform parent, ArtLibrary art) : base(parent, art, "Friends")
        {
            var d = Themes.Current;
            MakeCardPanel(1454.7f);
            Head("With friends · same Wi-Fi", "Play together", true);

            var box = SK.Box(Panel, "NameBox", X0, 248.2f, CW, 382.8f, SK.Kind.Group, SK.Soft, SK.SoftLine);
            SK.T(box.transform, "Your name", SK.Q(2.6f), d.Dim, 36.7f, 32.4f, 779.8f, 42.1f, TextAlignmentOptions.MidlineLeft, true, false, 22f, true);
            NameField = LobbyKit.Input(box.transform, "Name", 36.7f, 100.4f, 779.8f, 120.5f, SK.Q(4.4f), d.Fg, SK.Alpha(d.Fg, 0.08f),
                SK.Alpha(SK.Line, 0.6f), "Your name", TextAlignmentOptions.MidlineLeft, false, SK.Q(2.6f));
            NameField.characterLimit = 12;
            NameField.onValueChanged.AddListener(_ => { DrawFaces(); Changed?.Invoke(); });
            faceRow = UIKit.NewRect("Faces", box.transform);
            SK.Place(faceRow, 36.7f, 246.8f, 779.8f, 103.7f);

            modeRow = UIKit.NewRect("Mode", Panel);
            SK.Place(modeRow, 0f, 0f, 972f, 900f);
            HostBtn = Choice(878.8f, true, "sk-host", "Host a table", out hostSub);
            JoinBtn = Choice(1149.2f, false, "sk-join", "Join a table", out joinSub);
            Apply();
        }

        /// <summary>Same Wi-Fi or Online, as remembered from last time.</summary>
        public void SetOnline(bool value)
        {
            online = value;
            Apply();
        }

        void Apply()
        {
            Eyebrow.text = online ? "With friends · online" : "With friends · same Wi-Fi";
            hostSub.text = online ? "Friends join from anywhere with your code." : "Your phone runs the match. Friends join with a code.";
            joinSub.text = online ? "Type the 4-letter code your friend sent you." : "Find a table nearby, or type its 4-letter code.";
            DrawMode();
        }

        /// <summary>Two choices in one box: Same Wi-Fi and Online, the chosen one filled.</summary>
        void DrawMode()
        {
            for (int i = modeRow.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(modeRow.GetChild(i).gameObject);
            var d = Themes.Current;
            const float bh = 144f, tile = 96f, gap = 26f;
            var box = SK.Box(modeRow, "ModeBox", X0, 669.9f, CW, bh + 26f, SK.Kind.Group, SK.Soft, SK.SoftLine);
            float w = (CW - 13f * 3f) * 0.5f;
            for (int i = 0; i < 2; i++)
            {
                bool isOnline = i == 1, on = online == isOnline;
                Color fg = on ? d.AccFg : d.Fg;
                var b = SK.Btn(box.transform, Art, isOnline ? "ModeOnline" : "ModeWifi", 13f + i * (w + 13f), 13f, w, bh, SK.Kind.Btn,
                    on ? d.Acc : SK.Alpha(d.Acc, 0f), on ? d.Acc : SK.Alpha(d.Acc, 0f), fg, null);
                // the icon sits in a padded tile (like the Host and Join rows), then the label, the pair centred in the button
                var t = SK.T(b.transform, isOnline ? "Online" : "Same Wi-Fi", SK.Q(3.5f), fg, 0f, 0f, w, bh, TextAlignmentOptions.MidlineLeft);
                var tileGfx = SK.Rect(b.transform, "IconTile", 0f, 0f, tile, tile, on ? SK.Alpha(d.AccFg, 0.14f) : SK.Alpha(d.Acc, 0.16f), SK.IconRadius);
                var icon = SK.Icon(b.transform, Art, isOnline ? "sk-globe" : "sk-wifi", 0f, 0f, tile - 36f, on ? d.AccFg : d.Acc);
                var fit = b.gameObject.AddComponent<TileLabelFit>();   // measured when the sheet opens
                fit.Text = t;
                fit.Tile = tileGfx.rectTransform;
                fit.Icon = icon.rectTransform;
                fit.W = w;
                fit.H = bh;
                fit.TileSize = tile;
                fit.Gap = gap;
                if (b.gameObject.activeInHierarchy) fit.Fit();   // redrawn while the sheet is open: it will not be enabled again
                b.onClick.AddListener(() =>
                {
                    if (online == isOnline) return;
                    online = isOnline;
                    Fx.Toggle();
                    Apply();
                    ModeChosen?.Invoke(isOnline);
                });
            }
        }

        public void Set(string name, int faceIndex)
        {
            NameField.SetTextWithoutNotify(name ?? "");
            face = Mathf.Clamp(faceIndex, 0, LobbyKit.Faces.Length - 1);
            DrawFaces();
        }

        void DrawFaces()
        {
            foreach (var g in faceViews) if (g != null) UnityEngine.Object.Destroy(g);
            faceViews.Clear();
            var d = Themes.Current;
            string initial = LobbyKit.Initial(NameField.text);
            for (int i = 0; i < LobbyKit.Faces.Length; i++)
            {
                int idx = i;
                var cell = UIKit.NewRect("Face" + i, faceRow);
                SK.Place(cell, i * 123.1f - 20f, -20f, 143.7f, 143.7f);
                faceViews.Add(cell.gameObject);
                bool on = i == face;
                LobbyKit.FaceDisc(cell, 71.85f, 71.85f, 103.7f, LobbyKit.Faces[i], initial, on ? d.Acc : SK.Alpha(SK.Line, 0.4f),
                    on ? SK.Q(0.6f) : SK.Q(0.3f), SK.Q(0.5f), SK.Q(4.6f));
                var hit = SK.Rect(cell, "Hit", 20f, 20f, 103.7f, 103.7f, Color.clear, 999f);
                hit.raycastTarget = true;
                var b = hit.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => { face = idx; Fx.Toggle(); DrawFaces(); Changed?.Invoke(); });
            }
        }

        Button Choice(float y, bool main, string icon, string title, out TextMeshProUGUI subText)
        {
            string sub = "";
            var d = Themes.Current;
            var b = SK.Btn(Panel, Art, title, X0, y, CW, 231.5f, SK.Kind.Group, main ? SK.Mix(d.Sheet, d.Acc, 0.16f) : SK.Soft, main ? d.Acc : SK.SoftLine, d.Fg, null);
            var t = b.transform;
            SK.Rect(t, "IconTile", 36.7f, 56.4f, 118.8f, 118.8f, SK.Alpha(d.Acc, 0.16f), SK.IconRadius);
            SK.Icon(t, Art, icon, 36.7f + 27f, 56.4f + 27f, 64.8f, d.Acc);
            SK.T(t, title, SK.Q(4.4f), d.Fg, 190.1f, 36.7f, 626.4f, 71.3f, TextAlignmentOptions.MidlineLeft);
            var s = SK.T(t, sub, SK.Q(2.9f), d.Dim, 190.1f, 113.4f, 626.4f, 81.4f, TextAlignmentOptions.MidlineLeft, false);
            s.textWrappingMode = TextWrappingModes.Normal;
            s.lineSpacing = 8f;
            subText = s;
            return b;
        }
    }

    /// <summary>Screen 2: the host's table. The room code, where everyone sits, the house rules, Close and Start.</summary>
    public sealed class HostSheet : LobbySheet
    {
        public readonly Button StartBtn, ChangeRulesBtn, ShareBtn, CopyBtn;
        readonly TextMeshProUGUI[] letters = new TextMeshProUGUI[4];
        readonly TextMeshProUGUI net, rules, codeHint;
        readonly TableDiagram table;
        readonly CenterRow netRow;
        readonly RectTransform below;
        readonly RectTransform codeBox;
        readonly GameObject netDot;
        string onlineHint;
        const float ShareH = 150f, BaseHeight = 1900.8f + ShareH, OnlineShift = 65.3f;
        bool online;

        public HostSheet(Transform parent, ArtLibrary art) : base(parent, art, "Host")
        {
            var d = Themes.Current;
            MakeCardPanel(BaseHeight);
            Head("Your table · 1 of 4 people", "Waiting for friends", true);

            var code = SK.Box(Panel, "Code", X0, 248.2f, CW, 473.3f + ShareH, SK.Kind.Group, SK.Mix(d.Sheet, d.Acc, 0.10f), SK.Alpha(d.Acc, 0.6f));
            var ct = code.transform;
            codeBox = code.rectTransform;
            SK.T(ct, "Room code", SK.Q(2.6f), d.Dim, 0f, 36.7f, CW, 42.1f, TextAlignmentOptions.Midline, true, false, 22f, true);
            for (int i = 0; i < 4; i++)
            {
                var box = Sdf.Rounded(ct, "Letter" + i, SK.Mix(d.Sheet, Color.black, 0.3f), SK.CardRadius, SK.Alpha(d.Acc, 0.45f), 3.24f);
                SK.Place(box.rectTransform, 88.6f + i * 174.9f, 96.1f, 151.2f, 183.6f);
                letters[i] = SK.T(box.transform, "·", SK.Q(11f), d.Acc, 0f, 0f, 151.2f, 183.6f, TextAlignmentOptions.Midline, false, true);
            }
            var p = SK.T(ct, WifiHint, SK.Q(2.9f), d.Dim, 0f, 297f, CW, 84.5f, TextAlignmentOptions.Midline, false);
            p.lineSpacing = 14f;
            codeHint = p;
            var dot = SK.Disc(ct, "Dot", 0f, 0f, SK.Q(1.6f), Theme.Mint);
            netDot = dot.gameObject;
            var halo = SK.Disc(dot.transform, "Halo", SK.Q(0.8f), SK.Q(0.8f), SK.Q(3.2f), SK.Alpha(Theme.Mint, 0.25f));
            halo.transform.SetAsFirstSibling();
            net = SK.T(ct, "", SK.Q(2.6f), d.Dim, 0f, 398.8f, 400f, 42.1f, TextAlignmentOptions.MidlineLeft, false, false, 6f);
            netRow = code.gameObject.AddComponent<CenterRow>();
            netRow.Icon = dot.rectTransform;
            netRow.Text = net;
            netRow.Width = CW;
            netRow.Top = 398.8f;
            netRow.Height = 42.1f;
            netRow.Gap = SK.Q(1.4f);
            netRow.IconSize = SK.Q(1.6f);

            // send the code to friends through any messaging app, or copy it
            float bw = (CW - 2f * 88.6f - 20f) * 0.5f;
            ShareBtn = SK.Btn(ct, art, "Share", 88.6f, 473.3f - 8f, bw, 100f, SK.Kind.Btn, d.Acc, d.Acc, d.AccFg, "Share code", null, SK.Q(3.2f));
            CopyBtn = SK.Btn(ct, art, "Copy", 88.6f + bw + 20f, 473.3f - 8f, bw, 100f, SK.Kind.Btn, SK.Mix(d.Sheet, d.Fg, 0.08f), SK.Alpha(d.Acc, 0.6f), d.Acc, "Copy", null, SK.Q(3.2f));

            // everything under the code box moves down together when the online notice is shown
            below = UIKit.NewRect("Below", Panel);
            SK.Place(below, 0f, ShareH, 972f, 1900f);
            table = new TableDiagram(below, art, X0 + SK.Q(1f), 760.3f);
            modeRow = UIKit.NewRect("Mode", below);
            SK.Place(modeRow, 0f, 0f, 972f, 1600f);
            DrawMode();
            // the mode buttons end at 1524; the rules strip and the footer each sit one Gap below the row above, like the rest of the sheet
            rules = RulesStrip(1562.9f, true, out var change, below);
            ChangeRulesBtn = change;

            var close = SK.Btn(below, art, "CloseTable", X0, 1702.2f, 364.8f, FootH, SK.Kind.Btn, d.Sheet, SK.Alpha(Theme.Coral, 0.65f), Theme.Coral, "Close", "sk-close");
            close.onClick.AddListener(() => CloseBtn.onClick.Invoke());
            StartBtn = SK.Btn(below, art, "Start", X0 + 397.2f, 1702.2f, 456f, FootH, SK.Kind.Btn, d.Acc, d.Acc, d.AccFg, "Start", "sk-play");
            SK.SetEnabled(StartBtn, false);
            // what Start will use up at an online table (a free game or coins), under the footer
            entryLine = SK.T(below, "", SK.Q(2.7f), d.Dim, X0, 1862f, CW, 44f, TextAlignmentOptions.Midline, false);
            entryLine.richText = true;
            entryLine.gameObject.SetActive(false);
        }

        readonly TextMeshProUGUI entryLine;

        /// <summary>The line under Start at an online table, e.g. "Start uses 1 free game · 4 left today". Null or empty hides it.</summary>
        public void SetEntryLine(string rich)
        {
            bool show = online && !string.IsNullOrEmpty(rich);
            entryLine.gameObject.SetActive(show);
            if (show) entryLine.text = rich;
        }

        readonly RectTransform modeRow;
        bool single;

        /// <summary>The host chose Single Round (true) or Multi Round (false).</summary>
        public event Action<bool> ModeChosen;

        public void SetMode(bool isSingle)
        {
            single = isSingle;
            DrawMode();
        }

        /// <summary>Two choices side by side: Multi Round and Single Round, the chosen one filled.</summary>
        void DrawMode()
        {
            for (int i = modeRow.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(modeRow.GetChild(i).gameObject);
            var d = Themes.Current;
            SK.T(modeRow, "Game", SK.Q(2.6f), d.Dim, X0 + SK.Q(1f), 1382.4f, 400f, 36f, TextAlignmentOptions.MidlineLeft, true, false, 22f, true);
            float w = (CW - 20f) * 0.5f;
            for (int i = 0; i < 2; i++)
            {
                bool isSingle = i == 1, on = single == isSingle;
                var b = SK.Btn(modeRow, Art, isSingle ? "Single" : "Multi", X0 + i * (w + 20f), 1424f, w, 100f, SK.Kind.Btn,
                    on ? d.Acc : SK.Soft, on ? d.Acc : SK.SoftLine, on ? d.AccFg : d.Fg, GameMode.Name(isSingle), null, SK.Q(3.4f));
                b.onClick.AddListener(() =>
                {
                    if (single == isSingle) return;
                    single = isSingle;
                    Fx.Toggle();
                    DrawMode();
                    ModeChosen?.Invoke(isSingle);
                });
            }
        }

        string WifiHint => "On the same Wi-Fi, friends tap " + B("Join a table") + ".\nTheir phone lists yours, or they type this code.";

        /// <summary>This table is on Wi-Fi (false) or online (true): the hint under the code changes, and online drops the network line so the sheet is shorter.</summary>
        public void SetOnline(bool value)
        {
            online = value;
            onlineHint = "Send this code to your friends.\nThey tap " + B("Online") + ", then " + B("Join a table") + ", and type it.";
            codeHint.text = online ? onlineHint : WifiHint;
            float shift = online ? OnlineShift : 0f;
            netDot.SetActive(!online);
            net.gameObject.SetActive(!online);
            SK.Place(codeBox, X0, 248.2f, CW, 473.3f + ShareH - shift);
            float bw = (CW - 2f * 88.6f - 20f) * 0.5f, by = 473.3f - 8f - shift;
            SK.Place((RectTransform)ShareBtn.transform, 88.6f, by, bw, 100f);
            SK.Place((RectTransform)CopyBtn.transform, 88.6f + bw + 20f, by, bw, 100f);
            SK.Place(below, 0f, ShareH - shift, 972f, 1900f);
            SetPanelHeight(BaseHeight - shift + (online ? 56f : 0f));
            if (!online) entryLine.gameObject.SetActive(false);
        }

        public void SetCode(string code, string address)
        {
            for (int i = 0; i < 4; i++) letters[i].text = code != null && code.Length == 4 ? code.Substring(i, 1) : "·";
            if (online) codeHint.text = onlineHint;
            else net.text = "On Wi-Fi · " + address;
            if (netRow.isActiveAndEnabled) netRow.Fit();
        }

        /// <summary>An online table that is still being opened: no code yet.</summary>
        public void SetOpening()
        {
            for (int i = 0; i < 4; i++) letters[i].text = "·";
            codeHint.text = "Opening your table…";
        }

        public void SetRules(string text, bool isSingle = false) => rules.text = "House rules: " + B(text) + (isSingle ? " · one deal" : " · first to 15");

        /// <summary>The people in join order (the host first): their names, faces and where they will sit.</summary>
        public void SetPeople(IReadOnlyList<string> names, IReadOnlyList<int> faces, string fresh)
        {
            int n = names.Count;
            Eyebrow.text = (online ? "Online table" : "Your table") + " · " + n + " of 4 people";
            Title.text = n < 2 ? "Waiting for friends" : "Ready to play";
            table.Set(Lobby.Spots(names, faces, 0, fresh), 0);
            SK.SetEnabled(StartBtn, n >= 2);
        }
    }

    /// <summary>Screen 3: tables nearby (Android) and the code field.</summary>
    public sealed class JoinSheet : LobbySheet
    {
        public sealed class Room
        {
            public string Host, Code;
            public int People, Face;
            public bool Single;
            public object Tag;
        }

        public readonly TMP_InputField CodeField;
        public readonly Button JoinBtn, BackBtn;
        public event Action<Room> RoomChosen;

        readonly RectTransform list, lower, scanRow;
        readonly TextMeshProUGUI scanText, status, codeLab;
        readonly List<GameObject> rows = new List<GameObject>();
        readonly bool canList;
        readonly CenterRow scanFit;
        readonly GameObject ringGo;
        bool online;
        float statusH;

        /// <summary>Tables nearby are listed on Android over Wi-Fi; an online table is only ever joined by its code.</summary>
        bool Listing => canList && !online;

        public string Code => (CodeField.text ?? "").Trim().ToUpperInvariant();

        public JoinSheet(Transform parent, ArtLibrary art, bool canListNearby) : base(parent, art, "Join")
        {
            canList = canListNearby;
            var d = Themes.Current;
            MakeCardPanel(1167.3f);
            Head("Same Wi-Fi", "Join a table", true);

            scanRow = UIKit.NewRect("Scan", Panel);
            SK.Place(scanRow, 0f, 0f, 972f, 300f);
            var ring = Sdf.Ring(scanRow, "Ring", d.Acc, SK.Q(0.4f));
            var glow = SK.Disc(ring.transform, "Glow", SK.Q(1.1f), SK.Q(1.1f), SK.Q(2.2f), SK.Alpha(d.Acc, 0.6f));
            glow.rectTransform.anchorMin = glow.rectTransform.anchorMax = glow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            glow.rectTransform.anchoredPosition = Vector2.zero;
            glow.transform.SetAsFirstSibling();
            var pulse = glow.gameObject.AddComponent<ScanPulse>();
            pulse.Glow = glow;
            pulse.Tint = d.Acc;
            pulse.Size = SK.Q(2.2f);
            scanText = SK.T(scanRow, canList ? "Looking for tables on this Wi-Fi…" : "Type the 4-letter code the host's phone shows.", SK.Q(2.9f), d.Dim, 0f, 248.3f, 700f, 47f, TextAlignmentOptions.MidlineLeft, false);
            var row = scanRow.gameObject.AddComponent<CenterRow>();
            scanFit = row;
            ringGo = ring.gameObject;
            row.Icon = ring.rectTransform;
            row.Text = scanText;
            row.LeftAligned = true;
            row.Left = X0 + SK.Q(1f);
            row.Top = 248.3f;
            row.Height = 47f;
            row.Gap = SK.Q(2f);
            row.IconSize = SK.Q(2.2f);
            if (!canList) ring.gameObject.SetActive(false);

            list = UIKit.NewRect("List", Panel);
            SK.Place(list, X0, 312.5f, CW, 0f);

            lower = UIKit.NewRect("Lower", Panel);
            SK.Place(lower, 0f, 0f, 972f, 600f);
            codeLab = SK.T(lower, "Or type the code", SK.Q(2.6f), d.Dim, X0 + SK.Q(1f), 0f, 842f, 42.1f, TextAlignmentOptions.MidlineLeft, true, false, 22f, true);
            CodeField = LobbyKit.Input(lower, "Code", X0, 59.4f, CW, 195f, SK.Q(9f), d.Acc, SK.Mix(d.Sheet, Color.black, 0.3f), SK.Alpha(d.Acc, 0.45f),
                "····", TextAlignmentOptions.Midline, true, SK.Q(4.5f), 50f);
            CodeField.characterLimit = 4;
            CodeField.shouldHideMobileInput = true; // the sheet itself lifts above the keyboard, so no second text bar on top of it
            CodeField.contentType = TMP_InputField.ContentType.Alphanumeric;
            var lifter = Root.gameObject.AddComponent<KeyboardLift>();
            lifter.Root = Root;
            lifter.Panel = Panel;
            lifter.Apply = SetLift;
            CodeField.onValidateInput = (text, index, c) =>
            {
                c = char.ToUpperInvariant(c);
                return Net.RoomCode.Letters.IndexOf(c) >= 0 ? c : '\0';
            };
            CodeField.onValueChanged.AddListener(_ => { SetStatus(null, false); SK.SetEnabled(JoinBtn, Code.Length == 4); });
            status = SK.T(lower, "", SK.Q(3f), Theme.Coral, X0, 0f, CW, 46.7f, TextAlignmentOptions.Midline, false);
            status.textWrappingMode = TextWrappingModes.Normal;
            BackBtn = SK.Btn(lower, art, "Back", X0, 0f, 364.8f, FootH, SK.Kind.Btn, SK.Mix(d.Sheet, d.Fg, 0.09f), SK.Line, d.Fg, "Back", "sk-back");
            JoinBtn = SK.Btn(lower, art, "JoinCode", X0 + 397.2f, 0f, 456f, FootH, SK.Kind.Btn, d.Acc, d.Acc, d.AccFg, "Join");
            SK.SetEnabled(JoinBtn, false);
            SetRooms(new List<Room>());
        }

        /// <summary>Joining a table on this Wi-Fi (false) or an online one (true): online has no list, only the code.</summary>
        public void SetOnline(bool value)
        {
            online = value;
            var d = Themes.Current;
            Eyebrow.text = online ? "Online" : "Same Wi-Fi";
            codeLab.text = online ? "The code" : "Or type the code";
            ringGo.SetActive(Listing);
            if (online)
            {
                scanFit.enabled = false;
                scanText.text = "Ask the host for their 4-letter code. It works from anywhere with an internet connection.";
                scanText.textWrappingMode = TextWrappingModes.Normal;
                scanText.lineSpacing = 12f;
                SK.Place(scanText.rectTransform, X0 + SK.Q(1f), 248.3f, CW - SK.Q(1f), 93.3f);
            }
            else
            {
                scanText.textWrappingMode = TextWrappingModes.NoWrap;
                scanText.lineSpacing = 0f;
                scanText.text = canList ? "Looking for tables on this Wi-Fi…" : "Type the 4-letter code the host's phone shows.";
                SK.Place(scanText.rectTransform, 0f, 248.3f, 700f, 47f);
                scanFit.enabled = true;
                scanFit.Fit();
            }
            SetRooms(new List<Room>());
        }

        /// <summary>The tables heard on this Wi-Fi. The sheet grows or shrinks with the list.</summary>
        public void SetRooms(IReadOnlyList<Room> rooms)
        {
            foreach (var g in rows) if (g != null) UnityEngine.Object.Destroy(g);
            rows.Clear();
            var d = Themes.Current;
            float y;
            if (!Listing) y = 248.3f + (online ? 93.3f : 47f) + Gap;
            else if (rooms.Count == 0)
            {
                var none = SK.T(list, "No tables yet. Ask the host to open one, or type its code.", SK.Q(2.9f), d.Dim, 0f, 0f, CW, 46.7f, TextAlignmentOptions.MidlineLeft, false);
                rows.Add(none.gameObject);
                y = 312.5f + 46.7f + Gap;
            }
            else
            {
                float h = 162f * rooms.Count;
                var group = SK.Box(list, "Group", 0f, 0f, CW, h, SK.Kind.Group, SK.Soft, SK.SoftLine);
                rows.Add(group.gameObject);
                for (int i = 0; i < rooms.Count; i++) RoomRow(group.transform, rooms[i], i);
                y = 312.5f + h + Gap;
            }
            Layout(y);
        }

        void RoomRow(Transform group, Room r, int i)
        {
            var d = Themes.Current;
            float top = i * 162f;
            bool full = r.People >= 4;
            if (i > 0) SK.Rect(group, "Divider", 3.24f, top, CW - 6.48f, 2.7f, SK.Alpha(SK.Line, 0.35f));
            var hit = SK.Rect(group, "Row", 0f, top, CW, 162f, Color.clear);
            hit.raycastTarget = !full;
            var b = hit.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.interactable = !full;
            b.onClick.AddListener(() => RoomChosen?.Invoke(r));
            LobbyKit.FaceDisc(group, 36.7f + 50.75f, top + 30.3f + 50.75f, 101.5f, LobbyKit.Face(r.Face), LobbyKit.Initial(r.Host), LobbyKit.Face(r.Face), SK.Q(0.4f), SK.Q(0.5f), SK.Q(4.2f));
            SK.T(group, r.Host + "'s table", SK.Q(4f), d.Fg, 170.6f, top + 33.4f, 472f, 51.8f, TextAlignmentOptions.MidlineLeft);
            SK.T(group, r.People + " of 4 · " + GameMode.Name(r.Single) + " · " + r.Code, SK.Q(2.9f), d.Dim, 170.6f, top + 89.5f, 472f, 39.1f, TextAlignmentOptions.MidlineLeft, false);
            if (full) SK.T(group, "Full", SK.Q(2.8f), d.Dim, 700f, top + 58.4f, 116.5f, 45.3f, TextAlignmentOptions.MidlineRight, false);
            else
            {
                var pill = SK.Rect(group, "Go", 675.1f, top + 36.2f, 141.3f, 89.6f, d.Acc, SK.ButtonRadius);
                SK.T(pill.transform, "Join", SK.Q(3.4f), d.AccFg, 0f, 0f, 141.3f, 89.6f, TextAlignmentOptions.Midline);
            }
        }

        /// <summary>A problem (red) or progress (green) under the code field, or nothing.</summary>
        public void SetStatus(string text, bool good)
        {
            status.text = text ?? "";
            status.color = good ? Theme.Mint : Theme.Coral;
            statusH = string.IsNullOrEmpty(text) ? 0f : (text.Length > 46 ? 93.3f : 46.7f);
            Layout(lastY);
        }

        float lastY = 360f;

        void Layout(float y)
        {
            lastY = y;
            SK.Place(lower, 0f, y, 972f, 600f);
            float s = 59.4f + 195f + Gap;
            status.gameObject.SetActive(statusH > 0f);
            SK.Place(status.rectTransform, X0, s, CW, statusH);
            float f = s + (statusH > 0f ? statusH + Gap : 0f);
            SK.Place((RectTransform)BackBtn.transform, X0, f, 364.8f, FootH);
            SK.Place((RectTransform)JoinBtn.transform, X0 + 397.2f, f, 456f, FootH);
            if (Panel != null) SetPanelHeight(y + f + FootH + 54f);
        }

        public void ClearCode()
        {
            CodeField.SetTextWithoutNotify("");
            SK.SetEnabled(JoinBtn, false);
            SetStatus(null, false);
        }
    }

    /// <summary>Screen 4: you joined someone's table and wait for them to start.</summary>
    public sealed class WaitSheet : LobbySheet
    {
        public readonly Button LeaveBtn;
        readonly TableDiagram table;
        readonly TextMeshProUGUI hint, rules;
        /// <summary>The table is an online one: the eyebrow says so.</summary>
        public bool Online;
        string Suffix => Online ? " · online" : "";

        public WaitSheet(Transform parent, ArtLibrary art) : base(parent, art, "Wait")
        {
            var d = Themes.Current;
            MakeCardPanel(1340.5f);
            Head("", "You're in", false);
            table = new TableDiagram(Panel, art, X0 + SK.Q(1f), 248.3f);
            hint = SK.T(Panel, "", SK.Q(3.2f), d.Dim, X0, 870.4f, CW, 93.3f, TextAlignmentOptions.Midline, false);
            hint.textWrappingMode = TextWrappingModes.Normal;
            hint.lineSpacing = 12f;
            rules = RulesStrip(1002.5f, false, out _);
            LeaveBtn = SK.Btn(Panel, art, "Leave", X0, 1141.8f, CW, FootH, SK.Kind.Btn, d.Sheet, SK.Alpha(Theme.Coral, 0.65f), Theme.Coral, "Leave the table", "sk-door");
        }

        /// <summary>Back after a drop-out: the match is running, so the seats are drawn as they are (names and faces by seat; -1 a computer).</summary>
        public void SetBack(string hostName, string code, string[] namesBySeat, int[] facesBySeat, int mySeat)
        {
            Eyebrow.text = hostName + "'s table · " + code + Suffix;
            Title.text = "You're back";
            var spots = new TableDiagram.Spot[4];
            for (int s = 0; s < 4; s++)
            {
                bool person = facesBySeat != null && s < facesBySeat.Length && facesBySeat[s] >= 0;
                bool partner = (s & 1) == (mySeat & 1);
                spots[s] = new TableDiagram.Spot
                {
                    Person = person, Name = namesBySeat[s], Face = person ? facesBySeat[s] : 0,
                    Tag = s == mySeat ? "You" : s == 0 ? "Host" : partner ? "Your partner" : "Opponent",
                };
            }
            table.Set(spots, mySeat);
            hint.text = "The computer is finishing this deal for you. You play from the next one.";
            rules.text = "House rules: " + B(hostName + "'s") + " · first to 15";
        }

        /// <param name="names">People in join order, the host first.</param>
        public void Set(string hostName, string code, IReadOnlyList<string> names, IReadOnlyList<int> faces, int mine, bool back)
        {
            Eyebrow.text = hostName + "'s table · " + code + Suffix;
            Title.text = back ? "You're back" : "You're in";
            var plan = Core.SeatPlanner.Seats(Mathf.Clamp(names.Count, 1, 4));
            table.Set(Lobby.Spots(names, faces, mine, null), plan[Mathf.Clamp(mine, 0, plan.Length - 1)]);
            hint.text = back
                ? "The computer is finishing this deal for you. You play from the next one."
                : "Waiting for " + B(hostName) + " to start the match. More friends can still join.";
            rules.text = "House rules: " + B(hostName + "'s") + " · first to 15";
        }
    }

    /// <summary>Screen 3b: an online table could not be opened or joined (no internet, or the server said no).</summary>
    public sealed class ProblemSheet : LobbySheet
    {
        public readonly Button BackBtn, RetryBtn;
        readonly TextMeshProUGUI message;

        public ProblemSheet(Transform parent, ArtLibrary art) : base(parent, art, "Problem")
        {
            var d = Themes.Current;
            MakeCardPanel(669.3f);
            Head("Online", "No internet", false);
            NoticeBox(Panel, "", 248.3f, 183.4f, out message);
            BackBtn = SK.Btn(Panel, art, "Back", X0, 470.6f, 364.8f, FootH, SK.Kind.Btn, SK.Mix(d.Sheet, d.Fg, 0.09f), SK.Line, d.Fg, "Back", "sk-back");
            RetryBtn = SK.Btn(Panel, art, "Retry", X0 + 397.2f, 470.6f, 456f, FootH, SK.Kind.Btn, d.Acc, d.Acc, d.AccFg, "Try again");
        }

        /// <summary>A network failure says "No internet"; anything else shows the reason under the title "Online problem".</summary>
        void Labels(string back, string retry)
        {
            var b = BackBtn.GetComponentInChildren<TextMeshProUGUI>();
            var r = RetryBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (b != null && b.text != back && (b.text == "Back" || b.text == "No thanks")) b.text = back;
            if (r != null && (r.text == "Try again" || r.text == "Resume")) r.text = retry;
        }

        /// <summary>The app was closed in the middle of an online match: offer to open the same table again.</summary>
        public void SetResume(string code)
        {
            Labels("No thanks", "Resume");
            Title.text = "Resume your table?";
            message.text = B("Table " + code + " was open when the game closed.") + " Your friends can come back to it. The score is kept and the deal you were playing is dealt again.";
        }

        public void Set(string reason)
        {
            Labels("Back", "Try again");
            bool net = string.IsNullOrEmpty(reason) || reason.IndexOf("internet", StringComparison.OrdinalIgnoreCase) >= 0 || reason.IndexOf("reach", StringComparison.OrdinalIgnoreCase) >= 0;
            Title.text = net ? "No internet" : "Online problem";
            message.text = net
                ? B("This phone can't reach the server.") + " Check the Wi-Fi or mobile data, then try again. Playing on the same Wi-Fi still works without internet."
                : reason;
        }
    }

    /// <summary>Screen 7: the host left, so the match is over.</summary>
    public sealed class ClosedSheet : LobbySheet
    {
        public readonly Button HomeBtn;
        readonly TextMeshProUGUI hint;

        public ClosedSheet(Transform parent, ArtLibrary art) : base(parent, art, "Closed")
        {
            var d = Themes.Current;
            MakeCardPanel(579.2f);
            Head("", "The table closed", false);
            hint = SK.T(Panel, "", SK.Q(3.2f), d.Dim, X0, 248.3f, CW, 93.3f, TextAlignmentOptions.MidlineLeft, false);
            hint.textWrappingMode = TextWrappingModes.Normal;
            hint.lineSpacing = 12f;
            HomeBtn = SK.Btn(Panel, art, "Home", X0, 380.5f, CW, FootH, SK.Kind.Btn, d.Acc, d.Acc, d.AccFg, "Back to the start", "sk-play");
        }

        public void Set(string hostName, string reason, int you, int them)
        {
            Eyebrow.text = string.IsNullOrEmpty(hostName) ? "Playing with friends" : hostName + "'s table";
            string score = you == them ? "level at " + B(you + " – " + them) : B(Mathf.Max(you, them) + " – " + Mathf.Min(you, them)) + (you > them ? " to your team" : " to them");
            hint.text = reason + " The score was " + score + ".";
        }
    }

    /// <summary>A notice at the top of the table that fades after a few seconds: someone dropped out or came back.</summary>
    public sealed class TableNotice
    {
        readonly RectTransform root;
        readonly CanvasGroup group;
        readonly TextMeshProUGUI text;
        readonly MonoBehaviour host;
        Coroutine running;

        public TableNotice(Transform layer, ArtLibrary art, MonoBehaviour host)
        {
            this.host = host;
            var d = Themes.Current;
            var box = SK.Box(layer, "Notice", 64.8f, 162f, 950.4f, 146.9f, SK.Kind.Match, SK.Alpha(d.Sheet, 0.92f), SK.Alpha(Theme.Coral, 0.6f));
            root = box.rectTransform;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
            root.pivot = new Vector2(0.5f, 1f);
            root.anchoredPosition = new Vector2(0f, -SK.Q(24f)); // under the top bar
            group = SK.Fade(box.gameObject, 0f);
            group.blocksRaycasts = false;
            SK.Rect(box.transform, "IconTile", 34.5f, 28.1f, 90.7f, 90.7f, SK.Alpha(Theme.Coral, 0.18f), SK.IconRadius);
            SK.Icon(box.transform, art, "sk-plug", 34.5f + 20.5f, 28.1f + 20.5f, 49.7f, Theme.Coral);
            text = SK.T(box.transform, "", SK.Q(3f), d.Dim, 153.3f, 29.7f, 762.5f, 87.5f, TextAlignmentOptions.MidlineLeft, false);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.lineSpacing = 16f;
            box.gameObject.SetActive(false);
        }

        public void Show(string rich, float seconds = 5f)
        {
            text.text = rich;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            if (running != null) host.StopCoroutine(running);
            running = host.StartCoroutine(Run(seconds));
        }

        /// <summary>Changes the words of a notice that is already showing (a countdown), without showing it again.</summary>
        public void SetText(string rich) { if (root.gameObject.activeSelf) text.text = rich; }

        public bool IsShown => root.gameObject.activeSelf;

        public void Hide()
        {
            if (running != null) host.StopCoroutine(running);
            running = null;
            group.alpha = 0f;
            root.gameObject.SetActive(false);
        }

        System.Collections.IEnumerator Run(float seconds)
        {
            yield return Tw.Run(0.25f, k => group.alpha = k, Tw.OutCubic);
            yield return Tw.Wait(seconds);
            yield return Tw.Run(0.4f, k => group.alpha = 1f - k, Tw.OutCubic);
            root.gameObject.SetActive(false);
        }
    }

    /// <summary>Helpers shared by the lobby screens.</summary>
    public static class Lobby
    {
        /// <summary>The diagram's four seats for people in join order, seated by the seat rule; empty seats are computers.</summary>
        public static TableDiagram.Spot[] Spots(IReadOnlyList<string> names, IReadOnlyList<int> faces, int mine, string fresh)
        {
            int n = Mathf.Clamp(names.Count, 1, 4);
            var plan = Core.SeatPlanner.Seats(n);
            int mySeat = plan[Mathf.Clamp(mine, 0, n - 1)];
            var spots = new TableDiagram.Spot[4];
            for (int s = 0; s < 4; s++) spots[s] = new TableDiagram.Spot { Person = false, Tag = (s & 1) == (mySeat & 1) ? "Your partner" : "Opponent" };
            for (int i = 0; i < n; i++)
            {
                int s = plan[i];
                bool partner = (s & 1) == (mySeat & 1);
                spots[s] = new TableDiagram.Spot
                {
                    Person = true, Name = names[i], Face = i < faces.Count ? faces[i] : 0, Fresh = names[i] == fresh,
                    Tag = i == mine ? "You" : i == 0 ? "Host" : partner ? "Your partner" : "Opponent",
                };
            }
            return spots;
        }
    }
}
