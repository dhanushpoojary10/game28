using System.Collections.Generic;
using System;
using System.Linq;
using Game28.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>
    /// Bidding and the hidden-trump step as a slim bar at the bottom of the table: the highest bid in one line, the four players' bids in one
    /// row, your number with minus and plus, then Pass and Bid. The trump is chosen from your four cards. The bar stops above your hand and the
    /// table behind it is dimmed by the presenter, so your cards and the seats stay clear.
    /// </summary>
    public sealed class BidSheet : Sheet
    {
        const float X0 = 59.4f, CW = 853.2f, Gap = 22f, BtnH = 110f, PanelW = 972f;
        // the bidding bar, top to bottom (px): header, number, caption, buttons; Thani gets a row of its own under them
        const float HeadY = 44f, HeadH = 52f, NumY = 124f, NumH = 120f, CapY = 268f, CapH = 64f, ActY = 360f, BottomPad = 44f; // 28 px between rows, 44 px inside the edges
        const float BidH = ActY + BtnH + BottomPad, ThaniRowH = BtnH + Gap;
        const float ButtonGap = 24f, HalfW = (CW - ButtonGap) * 0.5f; // Pass and Bid are the same size
        const float TrumpH = 650f;
        // where the bar's lower edge sits, measured up from the bottom of the 2340 high screen
        const float BidFromBottom = 550f, TrumpFromBottom = 270f; // the trump bar sits higher so it covers the "your turn" pill
        const float TrumpCardScale = 0.72f;
        // eight cards (after an overcall) go in two rows of four, smaller, and the bar grows to hold them
        const float TrumpCardScale8 = 0.6f, TrumpExtra8 = 168f;

        readonly RectTransform bidGroup, trumpGroup, picker, chrome;
        readonly SdfGraphic topChip, topDot, well;
        readonly TextMeshProUGUI eyebrow, topTxt;
        readonly CanvasGroup pickerGroup;
        readonly TextMeshProUGUI bigNum, hint, trumpHint, pickHint, lockNote;
        readonly Button passBtn, goBtn, minus, plus, dealBtn, thaniBtn;
        readonly Vector2 pickHintPos, dealPos;
        bool thaniArmed; // the first tap on Thani asks "are you sure"; the second calls it
        readonly List<CardView> trumpCards = new List<CardView>();
        readonly ArtLibrary artLib;

        BidInfo info = new BidInfo();
        int localSeat;
        string[] names;
        int value, min, bidTurn = -1;
        bool controlsOn;
        Action<int> onBid;
        Card? pickedCard;
        Action<Card> onTrump;

        public BidSheet(Transform parent, ArtLibrary art) : base(parent, art, "BidSheet", 0f)
        {
            Silent = true;
            artLib = art;
            var d = Themes.Current;
            // the bar does not dim the table itself (the table does that) or catch touches meant for it
            var scrim = Root.Find("Scrim").GetComponent<Image>();
            scrim.raycastTarget = false;
            MakeCardPanel(BidH);
            Panel.anchorMin = new Vector2(0f, 0f);
            Panel.anchorMax = new Vector2(1f, 0f);
            Panel.pivot = new Vector2(0.5f, 0f);
            SetDock(BidH, BidFromBottom);

            bidGroup = UIKit.NewRect("BidGroup", Panel);
            Centre(bidGroup, BidH);
            trumpGroup = UIKit.NewRect("TrumpGroup", Panel);
            Centre(trumpGroup, TrumpH);
            chrome = UIKit.NewRect("Chrome", Panel); // the countdown sits in the header, whichever step is showing
            Centre(chrome, 100f);

            picker = UIKit.NewRect("Picker", bidGroup);
            SK.Place(picker, 0f, 0f, PanelW, BidH);
            pickerGroup = picker.gameObject.AddComponent<CanvasGroup>();

            // ---- header: what this is (your bid, the overcall, Thani) on the left, who holds the bid now on the right
            eyebrow = SK.T(bidGroup, "YOUR BID", SK.Q(Sp.Eyebrow), d.Dim, X0, HeadY, 440f, HeadH, TextAlignmentOptions.MidlineLeft, true, false, 14f, true);
            topChip = Sdf.Rounded(bidGroup, "TopChip", SK.Mix(d.Sheet, d.Fg, 0.08f), 999f, SK.Alpha(d.Acc, 0.55f), 3f);
            SK.Place(topChip.rectTransform, X0 + CW - 300f, HeadY, 300f, HeadH);
            topDot = SK.Disc(topChip.transform, "Dot", 30f, HeadH * 0.5f, 20f, Theme.Team(0));
            topTxt = SK.T(topChip.transform, "", SK.Q(Sp.Label), d.Fg, 52f, 0f, 240f, HeadH, TextAlignmentOptions.MidlineLeft, true);
            topTxt.textWrappingMode = TextWrappingModes.NoWrap;

            // ---- your number: round minus and plus either side of a recessed well holding the big gold number
            minus = RoundBtn(bidGroup, X0, NumY + (NumH - RoundSize) * 0.5f, false, () => Step(-1));
            plus = RoundBtn(bidGroup, X0 + CW - RoundSize, NumY + (NumH - RoundSize) * 0.5f, true, () => Step(1));
            well = SK.Rect(bidGroup, "Well", X0 + RoundSize + Gap, NumY, CW - 2f * (RoundSize + Gap), NumH, SK.Mix(d.Sheet, d.Fg, 0.05f), SK.Nudge(24f, 60f, 18f, 60f));
            bigNum = SK.T(bidGroup, "18", SK.Q(11f), d.Acc, X0 + RoundSize + Gap, NumY + SK.Nudge(0f, 6f, -4f, -5f), CW - 2f * (RoundSize + Gap), NumH, TextAlignmentOptions.Midline, false, true);

            // ---- one short line under the number: what your team needs, or the one rule that applies
            hint = SK.T(bidGroup, "", SK.Q(Sp.Label), d.Dim, X0, CapY, CW, CapH, TextAlignmentOptions.Midline, false);
            hint.textWrappingMode = TextWrappingModes.Normal;
            hint.lineSpacing = 6f;
            hint.richText = true;
            hint.enableAutoSizing = true;   // a long rule shrinks a little (never below 2.6) instead of running out of its box
            hint.fontSizeMax = SK.Q(Sp.Label);
            hint.fontSizeMin = SK.Q(2.6f);

            // ---- Pass (quiet) and Bid (the one bright button)
            passBtn = SK.Btn(bidGroup, art, "Pass", X0, ActY, HalfW, BtnH, SK.Kind.Btn, SK.Mix(d.Sheet, d.Fg, 0.09f), SK.Line, d.Fg, "Pass");
            goBtn = SK.Btn(bidGroup, art, "Bid", X0 + HalfW + ButtonGap, ActY, HalfW, BtnH, SK.Kind.Btn, d.Acc, d.Acc, d.AccFg, "Bid 18");
            passBtn.onClick.AddListener(() => Choose(0));
            goBtn.onClick.AddListener(() => Choose(value));

            // ---- Thani (overcall round only): outlined in the accent colour so it reads as the big call
            thaniBtn = SK.Btn(bidGroup, art, "Single Hand", X0, ActY + ThaniRowH, CW, BtnH, SK.Kind.Btn, SK.Mix(d.Sheet, d.Acc, 0.16f), d.Acc, d.Acc, "Single Hand");
            thaniBtn.onClick.AddListener(OnThani);
            thaniBtn.gameObject.SetActive(false);

            // ---- where the number goes, when there is no number to choose: why (your partner holds the bid, or only Thani is left)
            lockNote = SK.T(bidGroup, "", SK.Q(Sp.Label), d.Fg, X0, NumY, CW, NumH + CapH, TextAlignmentOptions.Midline, false);
            lockNote.textWrappingMode = TextWrappingModes.Normal;
            lockNote.lineSpacing = 10f;
            lockNote.gameObject.SetActive(false);

            // ---- trump step: your four cards, tap the one to put face down
            trumpHint = SK.T(trumpGroup, "Tap a card to put it face down. Only you see it.", SK.Q(2.8f), d.Dim, X0, 30f, CW, 50f, TextAlignmentOptions.Midline, false);
            pickHint = SK.T(trumpGroup, "", SK.Q(2.7f), d.Dim, X0, 392f, CW, 84f, TextAlignmentOptions.Midline, false);
            pickHint.textWrappingMode = TextWrappingModes.Normal;
            pickHint.lineSpacing = 10f;
            dealBtn = SK.Btn(trumpGroup, art, "Deal", X0, 500f, CW, BtnH, SK.Kind.Btn, d.Acc, d.Acc, d.AccFg, "Place face down");
            dealBtn.onClick.AddListener(ConfirmTrump);
            pickHintPos = pickHint.rectTransform.anchoredPosition;
            dealPos = ((RectTransform)dealBtn.transform).anchoredPosition;
        }

        /// <summary>A content column of the bar's usual width, centred, so a wider screen leaves equal margins instead of pushing it left.</summary>
        static void Centre(RectTransform r, float height)
        {
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
            r.pivot = new Vector2(0.5f, 1f);
            r.sizeDelta = new Vector2(PanelW, height);
            r.anchoredPosition = Vector2.zero;
        }

        /// <summary>Puts the bar at the bottom of the screen, <paramref name="fromBottom"/> px above the lower edge.</summary>
        void SetDock(float height, float fromBottom)
        {
            // the usual 972 px wide, centred (a wider screen gets bigger margins, not a stretched bar)
            Panel.anchorMin = Panel.anchorMax = new Vector2(0.5f, 0f);
            Panel.pivot = new Vector2(0.5f, 0f);
            Panel.sizeDelta = new Vector2(PanelW, height);
            Panel.anchoredPosition = new Vector2(0f, fromBottom);
        }

        public const string ReminderText = "Still your turn. Take your time.";
        const string TrumpHintText = "Tap a card to put it face down. Only you see it.";
        string bidNote = "";

        /// <summary>The friendly 30-second reminder: the sheet's one-line instruction says it is still your turn, until it is switched off again.</summary>
        public void SetReminder(bool on)
        {
            if (trumpGroup.gameObject.activeSelf) trumpHint.text = on ? ReminderText : TrumpHintText;
            else hint.text = on ? ReminderText : bidNote;
        }

        // ------------------------------------------------------------------ pieces

        const float RoundSize = 104f;

        Button RoundBtn(Transform p, float x, float y, bool plusSign, Action onClick)
        {
            var d = Themes.Current;
            var g = Sdf.Rounded(p, plusSign ? "Plus" : "Minus", SK.Mix(d.Sheet, d.Fg, 0.09f), 999f, SK.Line, 3.24f);
            SK.Place(g.rectTransform, x, y, RoundSize, RoundSize);
            g.raycastTarget = true;
            var b = g.gameObject.AddComponent<Button>();
            b.targetGraphic = g;
            b.transition = Selectable.Transition.None;
            g.gameObject.AddComponent<ButtonMotion>();
            b.onClick.AddListener(() => onClick());
            const float len = 28f, th = 6f;
            SK.Rect(g.transform, "Bar", (RoundSize - len) * 0.5f, (RoundSize - th) * 0.5f, len, th, d.Fg, th * 0.5f);
            if (plusSign) SK.Rect(g.transform, "Bar2", (RoundSize - th) * 0.5f, (RoundSize - len) * 0.5f, th, len, d.Fg, th * 0.5f);
            return b;
        }

        // ------------------------------------------------------------------ bidding

        public void Begin(BidInfo bids, string[] playerNames, int local, int roundNumber = 1)
        {
            info = bids;
            localSeat = local;
            names = playerNames;
            ClearTrumpCards();
            bidBarH = BidH;
            SetDock(BidH, BidFromBottom);
            bidGroup.gameObject.SetActive(true);
            trumpGroup.gameObject.SetActive(false);
            SetControls(false);
            RefreshList(-1);
        }

        /// <summary>New bidding state from the table, then the list redrawn with the seat whose turn it is.</summary>
        public void Update(BidInfo bids, int turnSeat)
        {
            info = bids;
            RefreshList(turnSeat);
        }

        public void RefreshList(int turnSeat)
        {
            bidTurn = turnSeat;
        }

        void SetControls(bool on)
        {
            controlsOn = on;
            pickerGroup.alpha = on ? 1f : 0.35f;
            if (!on)
            {
                thaniArmed = false;
                LayoutControls(true, false);
                passBtn.interactable = goBtn.interactable = minus.interactable = plus.interactable = false;
                hint.text = "Waiting for the other players…";
            }
        }

        /// <summary>
        /// The middle is the number with its two buttons, or (when there is nothing to choose) the reason. Under it, Pass and Bid (or Thani)
        /// side by side, the same size; when both Bid and Thani are allowed, Thani gets a full-width row of its own and the bar grows by it.
        /// </summary>
        void LayoutControls(bool canBid, bool canThani)
        {
            minus.gameObject.SetActive(canBid);
            plus.gameObject.SetActive(canBid);
            bigNum.gameObject.SetActive(canBid);
            well.gameObject.SetActive(canBid);
            hint.gameObject.SetActive(canBid);
            lockNote.gameObject.SetActive(!canBid);
            goBtn.gameObject.SetActive(canBid);
            thaniBtn.gameObject.SetActive(canThani);
            const float passW = HalfW, restX = X0 + HalfW + ButtonGap, restW = HalfW;
            bool thaniRow = canBid && canThani;
            if (canBid) { Fit(passBtn, X0, ActY, passW); Fit(goBtn, restX, ActY, restW); }
            else if (canThani) { Fit(passBtn, X0, ActY, passW); }
            else Fit(passBtn, X0, ActY, CW);
            if (thaniRow) Fit(thaniBtn, X0, ActY + ThaniRowH, CW);
            else if (canThani) Fit(thaniBtn, restX, ActY, restW);
            float h = BidH + (thaniRow ? ThaniRowH : 0f);
            if (!Mathf.Approximately(h, bidBarH) && bidGroup.gameObject.activeSelf)
            {
                bidBarH = h;
                SetDock(h, BidFromBottom);
            }
            bidGroup.sizeDelta = new Vector2(PanelW, h);
        }

        float bidBarH = BidH;

        /// <summary>Moves and resizes a bar button, label included.</summary>
        static void Fit(Button b, float x, float y, float w)
        {
            var rt = (RectTransform)b.transform;
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, BtnH);
            var t = b.GetComponentInChildren<TextMeshProUGUI>();
            if (t != null) t.rectTransform.sizeDelta = new Vector2(w, BtnH);
            var g = b.targetGraphic;
            if (g != null) g.SetVerticesDirty();
        }

        public void ShowBidControls(Action<int> callback)
        {
            onBid = callback;
            thaniArmed = false;
            bidBarH = BidH;
            SetDock(BidH, BidFromBottom);
            bidGroup.gameObject.SetActive(true);
            trumpGroup.gameObject.SetActive(false);
            min = info.MinimumBid;
            value = Mathf.Min(info.MaxBid, min);
            SetControls(true);
            UpdateNumber();
        }

        public void HideBidControls()
        {
            SetControls(false);
        }

        void Step(int delta)
        {
            if (!controlsOn) return;
            thaniArmed = false;
            value = Mathf.Clamp(value + delta, min, info.MaxBid);
            UpdateNumber();
        }

        /// <summary>Editor aids for the parity captures.</summary>
        public void PreviewValue(int v) { value = Mathf.Clamp(v, min, info.MaxBid); UpdateNumber(); }
        public void PreviewPick(Suit s)
        {
            var cv = trumpCards.FirstOrDefault(c => c.Card.Suit == s);
            if (cv == null) return;
            pickedCard = cv.Card;
            RefreshCards();
        }

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        void UpdateNumber()
        {
            var d = Themes.Current;
            bool canBid = info.CanBid, canThani = info.CanThani, stage2 = info.Stage == 2;
            LayoutControls(canBid, canThani);
            bigNum.text = value.ToString();
            UIKit.SetLabel(goBtn, "Bid " + value);
            UIKit.SetLabel(thaniBtn, thaniArmed ? "Call it" : "Single Hand");
            SK.SetEnabled(passBtn, controlsOn && info.CanPass);
            SK.SetEnabled(goBtn, controlsOn && canBid);
            SK.SetEnabled(thaniBtn, controlsOn && canThani);
            SK.SetEnabled(minus, controlsOn && canBid && value > min);
            SK.SetEnabled(plus, controlsOn && canBid && value < info.MaxBid);

            string fg = Hex(d.Fg);
            string B(string t) => "<b><color=#" + fg + ">" + t + "</color></b>";
            string holder = info.HighBidder < 0 ? "" : (info.HighBidder == localSeat ? "You" : names[info.HighBidder]);

            // header: what this step is, and who holds the bid right now
            eyebrow.text = thaniArmed ? "Single Hand" : stage2 ? "Overcall · " + info.MinimumBid + " to " + info.MaxBid : "Your bid";
            RefreshTopChip(holder);

            // the one line under the number
            string take = "Your team needs " + B(value.ToString()) + " of 28 points";
            string note;
            if (thaniArmed)
                note = B("Single Hand") + ": no trump, and you must win all 8 tricks yourself. Your partner plays too but must not win a trick. Tap Call it to confirm.";
            else if (stage2) note = (info.HighBidder == localSeat ? "You hold the bid · raise it with " + info.MinimumBid + " or more, or pass · " : "Overcall to take the bid · ") + take;
            else if (info.HighBid == 0) note = (info.CanPass ? "No bids yet · " : "You open · at least " + info.MinBidRule + " · ") + take;
            else if (info.PartnerLocked) note = "Your partner holds the bid · raise it only with " + Scoring.HighBidFrom + " or more, or pass";
            else note = take;
            bidNote = note;
            hint.text = note;

            if (!canBid)
            {
                // nothing to choose with a number: say why
                if (stage2)
                    lockNote.text = (info.PartnerLocked ? "Your partner holds the bid." : "The bid is already " + info.HighBid + ".") + "\n" +
                                    (canThani ? "Pass, or call Single Hand." : "You can only pass.");
                else
                    lockNote.text = "Your partner holds " + info.HighBid + ", a bid of " + Scoring.HighBidFrom + " or more.\nYou can only pass.";
            }
        }

        /// <summary>The chip at the right of the header: a dot in the holder's team colour, their name and the bid, or "No bids yet".</summary>
        void RefreshTopChip(string holder)
        {
            bool any = info.HighBid > 0 && info.HighBidder >= 0;
            topDot.gameObject.SetActive(any);
            if (any)
            {
                topDot.color = Theme.Team(((info.HighBidder ^ localSeat) & 1) == 0 ? 0 : 1);
                topTxt.text = holder + " · " + info.HighBid;
            }
            else topTxt.text = "No bids yet";
            float pad = SK.Q(Sp.S);
            float w = topTxt.GetPreferredValues(topTxt.text).x + pad * 2f + (any ? 40f : 0f);
            var rt = topChip.rectTransform;
            rt.sizeDelta = new Vector2(w, HeadH);
            rt.anchoredPosition = new Vector2(X0 + CW - w, -HeadY);
            var tr = topTxt.rectTransform;
            tr.anchoredPosition = new Vector2(any ? 52f : pad, 0f);
            tr.sizeDelta = new Vector2(w - (any ? 52f : pad) - pad, HeadH);
        }

        void Choose(int amount)
        {
            var cb = onBid;
            onBid = null;
            thaniArmed = false;
            cb?.Invoke(amount);
        }

        /// <summary>Thani is the biggest call, so it takes two taps: the first asks "are you sure" in the hint, the second calls it.</summary>
        void OnThani()
        {
            if (!controlsOn || !info.CanThani) return;
            if (!thaniArmed) { thaniArmed = true; UpdateNumber(); return; }
            Choose(Round.ThaniCall);
        }

        // ------------------------------------------------------------------ trump step

        static string RankWord(Card c)
        {
            switch (c.Rank)
            {
                case Rank.Jack: return "Jack";
                case Rank.Nine: return "Nine";
                case Rank.Ace: return "Ace";
                case Rank.Ten: return "Ten";
                case Rank.King: return "King";
                case Rank.Queen: return "Queen";
                case Rank.Eight: return "Eight";
                default: return "Seven";
            }
        }

        void ClearTrumpCards()
        {
            foreach (var c in trumpCards) if (c != null) UnityEngine.Object.Destroy(c.gameObject);
            trumpCards.Clear();
        }

        protected override int Standing => RankTable;

        public override void Hide()
        {
            ClearTrumpCards();
            base.Hide();
        }

        /// <summary>
        /// Your cards, in the bar: your first four, or all eight after an overcall (two rows, so the bar is taller). You tap the one to put
        /// face down: its suit becomes the trump.
        /// </summary>
        public void ShowTrump(int highBid, IReadOnlyList<Card> choices, Action<Card> callback)
        {
            onTrump = callback;
            pickedCard = null;
            bool eight = choices.Count > 4;
            float barH = eight ? TrumpH + TrumpExtra8 : TrumpH;
            float scale = eight ? TrumpCardScale8 : TrumpCardScale;
            liftPx = eight ? 24f : 40f;
            SetDock(barH, TrumpFromBottom);
            trumpGroup.sizeDelta = new Vector2(trumpGroup.sizeDelta.x, barH);
            // the hint and the button sit under the cards, so they move down with the extra row
            pickHint.rectTransform.anchoredPosition = pickHintPos - new Vector2(0f, eight ? TrumpExtra8 : 0f);
            ((RectTransform)dealBtn.transform).anchoredPosition = dealPos - new Vector2(0f, eight ? TrumpExtra8 : 0f);
            bidGroup.gameObject.SetActive(false);
            trumpGroup.gameObject.SetActive(true);
            ClearTrumpCards();
            var sorted = choices.OrderBy(c => (int)c.Suit).ThenByDescending(c => c.Strength).ToList();
            float step = CardView.W * scale + (eight ? 22f : 34f);
            int perRow = 4;
            for (int i = 0; i < sorted.Count; i++)
            {
                int row = i / perRow, col = i % perRow, inRow = Mathf.Min(perRow, sorted.Count - row * perRow);
                var cv = CardView.Create(trumpGroup, artLib, sorted[i], true);
                // card centre, measured down from the bar's top: 235 px for one row, 205 and 432 px for two
                float fromTop = eight ? (row == 0 ? 205f : 205f + CardView.H * scale + 18f) : 235f;
                var pos = new Vector2((col - (inRow - 1) * 0.5f) * step, barH - fromTop);
                cv.Rt.localScale = Vector3.one * scale;
                cv.Rt.anchoredPosition = pos;
                cv.HomePos = pos;
                cv.HomeScale = scale;
                cv.SetMode(CardView.State.Playable);
                cv.OnChosen = PickCard;
                trumpCards.Add(cv);
            }
            RefreshCards();
        }

        float liftPx = 40f;

        void PickCard(CardView cv)
        {
            if (cv == null) return;
            pickedCard = cv.Card;
            RefreshCards();
        }

        void RefreshCards()
        {
            var d = Themes.Current;
            foreach (var cv in trumpCards)
            {
                bool sel = pickedCard.HasValue && pickedCard.Value == cv.Card;
                cv.SetWinner(sel);
                cv.MoveLocal(sel ? cv.HomePos + new Vector2(0f, liftPx) : cv.HomePos, 0f, cv.HomeScale, 0.18f);
            }
            if (pickedCard.HasValue)
            {
                var c = pickedCard.Value;
                int held = trumpCards.Count(x => x.Card.Suit == c.Suit);
                pickHint.text = "<b><color=#" + Hex(d.Fg) + ">" + RankWord(c) + " of " + c.Suit + "</color></b> goes face down. <b><color=#" + Hex(d.Fg) + ">" + c.Suit + "</color></b> is trump. You hold " + held + ".";
            }
            else pickHint.text = trumpCards.Count > 4 ? "Tap one of your eight cards." : "Tap one of your four cards.";
            SK.SetEnabled(dealBtn, pickedCard.HasValue);
        }

        void ConfirmTrump()
        {
            if (!pickedCard.HasValue) return;
            var cb = onTrump;
            onTrump = null;
            cb?.Invoke(pickedCard.Value);
        }
    }
}
