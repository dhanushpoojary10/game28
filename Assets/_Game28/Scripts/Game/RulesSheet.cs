using System;
using Game28.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>
    /// How to play, one idea per page (the "Pages" mockup): a picture made of real cards and plaques, a short title, and two to four short
    /// lines. Back and Next (or a swipe) turn the page, dots show where you are, and the last page closes the sheet. The scoring page follows
    /// the game mode in use, a table of points for Multi Round, a win-or-lose pair for Single Round.
    /// </summary>
    public sealed class RulesSheet : Sheet
    {
        public const int PageCount = 6;
        public readonly Button BackBtn, NextBtn, CloseBtn;

        const float X0 = 59.4f, CW = 853.2f;
        const float IllusY = 190f, IllusH = 600f, TitleY = 825f, BulletY = 962f, BulletGap = 26f;
        const float DotsY = 1476f, FootY = 1522f, FootH = 130f;
        const float PicH = 520f;   // the pictures are drawn for this height and centred in the box

        readonly RectTransform content;
        readonly CanvasGroup contentGroup;
        readonly TextMeshProUGUI eyebrow;
        readonly SdfGraphic[] dots = new SdfGraphic[PageCount];
        int page;

        /// <summary>The sheet of the current build of the screens (the editor test items reach it here).</summary>
        public static RulesSheet Current { get; private set; }

        public int Page => page;

        public RulesSheet(Transform parent, ArtLibrary art) : base(parent, art, "RulesSheet", Sheet.ScrimAlpha)
        {
            var d = Themes.Current;
            MakeCardPanel(FootY + FootH + 54f);

            eyebrow = SK.T(Panel, "", SK.Q(2.7f), d.Dim, X0, 59.4f + 28f, 700f, 43.7f, TextAlignmentOptions.MidlineLeft, true, false, 22f, true);
            CloseBtn = SK.Btn(Panel, art, "Close", X0 + CW - 102.6f, 59.4f, 102.6f, 102.6f, SK.Kind.X, SK.Mix(d.Sheet, d.Fg, 0.10f), SK.Line, d.Fg, null);
            SK.Icon(CloseBtn.transform, art, "sk-close", (102.6f - 47.5f) * 0.5f, (102.6f - 47.5f) * 0.5f, 47.5f, d.Fg);
            CloseBtn.onClick.AddListener(() => Hide());

            content = UIKit.NewRect("Page", Panel);
            UIKit.Fill(content);
            contentGroup = content.gameObject.AddComponent<CanvasGroup>();
            contentGroup.blocksRaycasts = false;

            // the dots, the current one a longer bar
            for (int i = 0; i < PageCount; i++)
            {
                dots[i] = SK.Rect(Panel, "Dot" + i, 0f, DotsY, 16f, 16f, Color.clear, 8f);
            }

            BackBtn = SK.Btn(Panel, art, "Back", X0, FootY, 270f, FootH, SK.Kind.Btn, SK.Mix(d.Sheet, d.Fg, 0.09f), SK.Line, d.Fg, "Back");
            NextBtn = SK.Btn(Panel, art, "Next", X0 + 270f + 27f, FootY, CW - 297f, FootH, SK.Kind.Btn, d.Acc, d.Acc, d.AccFg, "Next");
            BackBtn.onClick.AddListener(() => Go(page - 1));
            NextBtn.onClick.AddListener(() => { if (page >= PageCount - 1) Hide(); else Go(page + 1); });
            Panel.gameObject.AddComponent<Swipe>().OnSwipe = dir => Go(page + dir);
            Current = this;
        }

        public override void Show()
        {
            base.Show();
            Build(0);   // built once the sheet is active, so the text can be measured
        }

        /// <summary>Turns to a page (0 to 5), with a short fade.</summary>
        public void Go(int to)
        {
            to = Mathf.Clamp(to, 0, PageCount - 1);
            if (to == page) return;
            Build(to);
            Tw.Start(Tw.Run(0.2f, k => { if (contentGroup != null) contentGroup.alpha = k; }, Tw.OutCubic));
        }

        // ================================================================================ a page

        void Build(int n)
        {
            page = n;
            var d = Themes.Current;
            for (int i = content.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(content.GetChild(i).gameObject);
            contentGroup.alpha = 1f;
            eyebrow.text = "Step " + (n + 1) + " of " + PageCount;

            var illus = SK.Box(content, "Illustration", X0, IllusY, CW, IllusH, SK.Kind.Group, SK.Mix(d.Sheet, SK.Felt, 0.55f), SK.SoftLine);
            illus.raycastTarget = false;
            var pic = UIKit.NewRect("Pic", illus.transform);
            SK.Place(pic, 0f, (IllusH - PicH) * 0.5f, CW, PicH);
            bool single = GameMode.Single;
            string title;
            string[] lines;
            switch (n)
            {
                case 0: title = "28 points to win"; lines = PointsPage(pic); break;
                case 1: title = "Bid"; lines = BidPage(pic); break;
                case 2: title = "Hide a trump"; lines = TrumpPage(pic); break;
                case 3: title = "Overcall"; lines = OvercallPage(pic); break;
                case 4: title = "Play the tricks"; lines = PlayPage(pic); break;
                default: title = "Making the bid"; lines = ScorePage(pic, single); break;
            }

            SK.T(content, title, SK.Q(6.6f), d.Fg, X0, TitleY, CW, 110f, TextAlignmentOptions.MidlineLeft, false, true);
            float by = BulletY;
            for (int i = 0; i < lines.Length; i++)
            {
                var t = SK.T(content, lines[i], SK.Q(3.5f), SK.Alpha(d.Fg, 0.92f), X0 + 46f, by, CW - 46f, 100f, TextAlignmentOptions.TopLeft, false);
                t.textWrappingMode = TextWrappingModes.Normal;
                t.lineSpacing = d.Index == 0 ? 8f : 0f;
                t.rectTransform.sizeDelta = new Vector2(CW - 46f, 400f);
                t.ForceMeshUpdate();
                float h = Mathf.Ceil(t.GetRenderedValues(false).y);
                SK.Place(t.rectTransform, X0 + 46f, by, CW - 46f, h);
                var mark = SK.Rect(content, "Mark", X0 + 6f, by + SK.Q(3.5f) * 0.5f - 3f, 15f, 15f, d.Acc);
                mark.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
                by += h + BulletGap;
            }

            // dots, centred; the current page is a longer bar
            float total = (PageCount - 1) * 16f + 52f + (PageCount - 1) * 12f;
            float x = (972f - total) * 0.5f;
            for (int i = 0; i < PageCount; i++)
            {
                bool on = i == n;
                float w = on ? 52f : 16f;
                SK.Place(dots[i].rectTransform, x, DotsY, w, 16f);
                dots[i].color = on ? d.Acc : SK.Alpha(d.Dim, 0.4f);
                dots[i].SetVerticesDirty();
                x += w + 12f;
            }

            SK.SetEnabled(BackBtn, n > 0);
            UIKit.SetLabel(NextBtn, n == PageCount - 1 ? "Done" : "Next");
        }

        static string Hl(string s) => "<b><color=#" + ColorUtility.ToHtmlStringRGB(Themes.Current.Acc) + ">" + s + "</color></b>";

        // ---------------------------------------------------------------------------- pictures

        /// <summary>A real card, placed by its centre inside a box (canvas px from the box's top-left).</summary>
        CardView PlaceCard(Transform box, Suit suit, Rank rank, float cx, float cy, float scale, float rot = 0f, bool faceUp = true)
        {
            var cv = CardView.Create(box, Art, new Card(suit, rank), faceUp);
            var rt = cv.Rt;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(cx, -cy);
            rt.localScale = Vector3.one * scale;
            rt.localEulerAngles = new Vector3(0f, 0f, rot);
            cv.Group.blocksRaycasts = false;
            return cv;
        }

        TextMeshProUGUI Caption(Transform box, string s, float y, float size = 2.5f, bool upper = true, Color? color = null)
        {
            var t = SK.T(box, s, SK.Q(size), color ?? Themes.Current.Dim, 0f, y, CW, SK.Q(size) * 1.5f, TextAlignmentOptions.Midline, true, false, upper ? 18f : 0f, upper);
            return t;
        }

        string[] PointsPage(Transform box)
        {
            Caption(box, "28 points in the pack", 34f);
            const float sc = 0.74f, step = 196f;
            float x0 = CW * 0.5f - 1.5f * step;
            var cards = new[] { (Suit.Spades, Rank.Jack), (Suit.Hearts, Rank.Nine), (Suit.Diamonds, Rank.Ace), (Suit.Clubs, Rank.Ten) };
            for (int i = 0; i < 4; i++) PlaceCard(box, cards[i].Item1, cards[i].Item2, x0 + i * step, 250f, sc);
            Caption(box, "K    Q    8    7   score nothing", 448f, 2.9f, false);
            return new[]
            {
                "Four ranks score: " + Hl("J = 3") + ", " + Hl("9 = 2") + ", " + Hl("A = 1") + ", " + Hl("10 = 1") + ".",
                "K, Q, 8 and 7 are worth nothing.",
                "Order, high to low: J, 9, A, 10, K, Q, 8, 7.",
            };
        }

        string[] BidPage(Transform box)
        {
            var d = Themes.Current;
            Caption(box, "Your first  four cards", 34f);   // two spaces: some theme fonts kern the single one away in capitals
            var hand = new[] { (Suit.Hearts, Rank.Jack), (Suit.Spades, Rank.Nine), (Suit.Diamonds, Rank.Ace), (Suit.Clubs, Rank.King) };
            for (int i = 0; i < 4; i++) PlaceCard(box, hand[i].Item1, hand[i].Item2, 130f + i * 100f, 262f + Mathf.Abs(i - 1.5f) * 10f, 0.72f, (i - 1.5f) * 7f);

            var plate = SK.Box(box, "Plate", 580f, 140f, 250f, 240f, SK.Kind.Match, d.Acc, d.Acc);
            SK.T(plate.transform, "OPEN AT", SK.Q(2.2f), d.AccFg, 0f, 22f, 250f, 36f, TextAlignmentOptions.Midline, true, false, 16f, true);
            SK.T(plate.transform, "14", SK.Q(13f), d.AccFg, 0f, 52f, 250f, 150f, TextAlignmentOptions.Midline, false, true);
            SK.T(plate.transform, "OR MORE", SK.Q(2.2f), d.AccFg, 0f, 194f, 250f, 36f, TextAlignmentOptions.Midline, true, false, 16f, true);
            Caption(box, "How many of the 28 points will your team take?", 438f, 2.5f, false);
            return new[]
            {
                "You get four cards. Say how many of the 28 points your team will take.",
                "Each player bids once, anticlockwise.",
                "The first bidder must bid " + Hl("14 or more") + " and cannot pass.",
                "If your partner holds the bid, you may only pass, or jump to 20 or more.",
            };
        }

        string[] TrumpPage(Transform box)
        {
            var d = Themes.Current;
            SK.T(box, "FACE DOWN", SK.Q(2.5f), d.Dim, 40f, 34f, 240f, 40f, TextAlignmentOptions.Midline, true, false, 18f, true);
            var down = PlaceCard(box, Suit.Hearts, Rank.Jack, 160f, 255f, 0.72f, -5f, false);
            var rib = SK.Box(box, "Ribbon", 160f - 98f, 310f, 196f, 56f, SK.Kind.X, d.Acc, d.Acc);
            rib.rectTransform.localEulerAngles = new Vector3(0f, 0f, 8f);
            SK.T(rib.transform, "TRUMP", SK.Q(2.7f), d.AccFg, 0f, 8f, 196f, 40f, TextAlignmentOptions.Midline, true, false, 14f, true);
            var h = new[] { (Suit.Spades, Rank.Nine), (Suit.Hearts, Rank.Ace), (Suit.Diamonds, Rank.King), (Suit.Clubs, Rank.Ten) };
            SK.T(box, "YOUR HAND", SK.Q(2.5f), d.Dim, 400f, 34f, 420f, 40f, TextAlignmentOptions.Midline, true, false, 18f, true);
            for (int i = 0; i < 4; i++) PlaceCard(box, h[i].Item1, h[i].Item2, 420f + i * 100f, 255f, 0.72f, (i - 1.5f) * 4f);
            Caption(box, "Nobody sees the card, only that a trump is set", 438f, 2.5f, false);
            return new[]
            {
                "The " + Hl("top bidder") + " lays one card face down.",
                "Its suit is the trump. It stays secret, and has no power until it is shown.",
                "Then everyone gets four more cards.",
            };
        }

        string[] OvercallPage(Transform box)
        {
            var d = Themes.Current;
            Caption(box, "Outbid with", 34f);
            const float cw = 112f, gap = 14f;
            float x = (CW - (6 * cw + 5 * gap)) * 0.5f;
            for (int i = 0; i < 6; i++)
            {
                var chip = SK.Box(box, "Chip", x + i * (cw + gap), 96f, cw, 118f, SK.Kind.Match, SK.Mix(d.Sheet, d.Fg, 0.10f), SK.Line);
                SK.T(chip.transform, (22 + i).ToString(), SK.Q(5.4f), d.Fg, 0f, 14f, cw, 90f, TextAlignmentOptions.Midline, false, true);
            }
            Caption(box, "or", 232f, 2.7f, false);
            var plate = SK.Box(box, "Single", 80f, 288f, CW - 160f, 150f, SK.Kind.Match, d.Acc, d.Acc);
            SK.T(plate.transform, "Single Hand", SK.Q(5.2f), d.AccFg, 0f, 16f, CW - 160f, 84f, TextAlignmentOptions.Midline, false, true);
            SK.T(plate.transform, "NO TRUMP  ·  ALL  8 TRICKS  ·  28 POINTS", SK.Q(2.2f), d.AccFg, 0f, 102f, CW - 160f, 36f, TextAlignmentOptions.Midline, true, false, 10f, true);
            return new[]
            {
                "With all eight cards, each player gets one turn to outbid with " + Hl("22 to 27") + ". If your partner holds the highest overcall, you wait, and then may only pass or call Single Hand.",
                "The new bidder lays their own card face down. The old one goes back to its owner.",
                "Or call " + Hl("Single Hand") + ": no trump, and you must win all 8 tricks yourself (28 points). You lead the first trick. Your partner plays too but must not win a trick.",
            };
        }

        string[] PlayPage(Transform box)
        {
            var d = Themes.Current;
            Caption(box, "A trick, hearts led", 34f);
            const float sc = 0.66f;
            PlaceCard(box, Suit.Hearts, Rank.Nine, CW * 0.5f - 225f, 245f, sc, 6f);
            PlaceCard(box, Suit.Hearts, Rank.Ten, CW * 0.5f - 75f, 275f, sc, 2f);
            var win = PlaceCard(box, Suit.Hearts, Rank.Jack, CW * 0.5f + 75f, 245f, sc, -3f);
            PlaceCard(box, Suit.Hearts, Rank.King, CW * 0.5f + 225f, 275f, sc, -7f);
            // a gold ring marks the winner
            var ring = Sdf.Rounded(win.Rt, "Win", Color.clear, CardView.W * 0.068f, d.Acc, 9f);
            UIKit.Fill(ring.rectTransform);
            ring.raycastTarget = false;
            Caption(box, "Highest card of the suit led wins. A shown trump beats it.", 438f, 2.5f, false);
            return new[]
            {
                "Follow the suit that was led.",
                "Can't? Discard a card (a Jack only in rare cases), or ask for the trump to be shown.",
                "The bidder may show their own trump this way too.",
                "Then you must play a trump if you hold one.",
            };
        }

        string[] ScorePage(Transform box, bool single)
        {
            var d = Themes.Current;
            if (single)
            {
                var a = SK.Box(box, "Made", 40f, 60f, CW - 80f, 170f, SK.Kind.Match, SK.Alpha(d.TeamA, 0.16f), d.TeamA);
                SK.T(a.transform, "Bid made", SK.Q(4.4f), d.Fg, 36f, 22f, 500f, 60f, TextAlignmentOptions.MidlineLeft, false, true);
                SK.T(a.transform, "The bidding team wins", SK.Q(3f), d.Dim, 36f, 92f, 500f, 50f, TextAlignmentOptions.MidlineLeft, false);
                var b = SK.Box(box, "Missed", 40f, 270f, CW - 80f, 170f, SK.Kind.Match, SK.Alpha(Theme.Coral, 0.14f), Theme.Coral);
                SK.T(b.transform, "Bid missed", SK.Q(4.4f), d.Fg, 36f, 22f, 500f, 60f, TextAlignmentOptions.MidlineLeft, false, true);
                SK.T(b.transform, "The other team wins", SK.Q(3f), d.Dim, 36f, 92f, 500f, 50f, TextAlignmentOptions.MidlineLeft, false);
                return new[]
                {
                    "If the bidding team takes at least its bid in card points, it wins. If not, the other team wins.",
                    Hl("Single Hand") + ": the caller must win all 8 tricks. A trick won by the caller's partner loses it.",
                    "You are playing " + Hl("Single Round") + ": one deal, then a win or a loss. There are no game points.",
                };
            }

            string[,] rows =
            {
                { "Bid 14 to 19", "+1 you", "+2 them" },
                { "Bid 20 or more", "+2 you", "+3 them" },
                { "Overcall 22 to 24", "+2 you", "+3 them" },
                { "Overcall 25 to 27", "+3 you", "+3 them" },
                { "Single Hand", "+3 you", "+4 them" },
            };
            const float c1 = 24f, c2 = 430f, c3 = 640f, rowH = 76f;
            SK.T(box, "CONTRACT", SK.Q(2.1f), d.Dim, c1, 26f, 380f, 36f, TextAlignmentOptions.MidlineLeft, true, false, 14f, true);
            SK.T(box, "MADE", SK.Q(2.1f), d.Dim, c2, 26f, 200f, 36f, TextAlignmentOptions.Midline, true, false, 14f, true);
            SK.T(box, "MISSED", SK.Q(2.1f), d.Dim, c3, 26f, 200f, 36f, TextAlignmentOptions.Midline, true, false, 14f, true);
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                float y = 78f + i * rowH;
                SK.Rect(box, "Rule", 18f, y, CW - 36f, 2.7f, SK.Alpha(SK.Line, 0.4f));
                bool sh = i == rows.GetLength(0) - 1;
                SK.T(box, rows[i, 0], SK.Q(3.2f), sh ? d.Acc : d.Fg, c1, y + 14f, 400f, 48f, TextAlignmentOptions.MidlineLeft, true);
                SK.T(box, rows[i, 1], SK.Q(3.2f), d.TeamA, c2, y + 14f, 200f, 48f, TextAlignmentOptions.Midline, true);
                SK.T(box, rows[i, 2], SK.Q(3.2f), Theme.Coral, c3, y + 14f, 200f, 48f, TextAlignmentOptions.Midline, true);
            }
            return new[]
            {
                "Game points go to the bidding team if it makes its bid, and to the other team if it misses.",
                "First team to " + Hl("15") + " wins the match.",
                "Tables differ, so open " + Hl("House rules") + " to set the lowest Stage 2 overcall bid.",
            };
        }

        // ---------------------------------------------------------------------------- swipe

        /// <summary>A swipe across the panel: left turns to the next page, right to the one before.</summary>
        sealed class Swipe : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
        {
            public Action<int> OnSwipe;
            Vector2 down;

            public void OnPointerDown(PointerEventData e) => down = e.position;

            public void OnPointerUp(PointerEventData e)
            {
                Vector2 d = e.position - down;
                if (Mathf.Abs(d.x) > 90f && Mathf.Abs(d.x) > Mathf.Abs(d.y) * 1.5f) OnSwipe?.Invoke(d.x < 0f ? 1 : -1);
            }
        }
    }
}
