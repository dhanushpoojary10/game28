using System.Collections;
using Game28.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>
    /// The play screen, laid out in the artifact's cqw coordinates and split into canvas layers so that animation only re-batches
    /// the layer it lives on:
    ///   10 static (room, velvet table)   11 sunburst   12 board (seats, score chip, your-card slot)   13 cards (trick, hand)
    ///   14 turn pill   15 pulse ring   16 pill avatar   17 HUD (top bar, buttons)   18 overlay (banner).
    /// </summary>
    public sealed partial class TableView
    {
        /// <summary>Trick cards are 18 cqw wide, hand cards 23 cqw.</summary>
        public const float TrickScale = 18f / 23f;

        // the current theme's tokens (--hud-bg, --chip, --slot)
        static ThemeDef T => Themes.Current;
        static Color HudTop => T.HudTop;
        static Color Chip => T.Chip;
        static Color SlotColor => T.Slot;
        static Color? HudBottom => T.Chamfer > 0f ? T.HudBottom : (Color?)null;

        public RectTransform Root { get; private set; }
        public RectTransform Overlay { get; private set; }
        public SeatView[] Seats { get; } = new SeatView[4];
        public RectTransform[] Slots { get; } = new RectTransform[4];
        public HandView Hand { get; private set; }
        public Button AskBtn { get; private set; }
        /// <summary>"Skip to result", a pill above your hand once your team is sure to win the round.</summary>
        public Button SkipBtn { get; private set; }
        public Button MenuBtn { get; private set; }
        /// <summary>Opens quick chat; shown only at a table shared with friends.</summary>
        public Button ChatBtn { get; private set; }

        ArtLibrary art;
        Sprite[] portraits;

        // sunburst
        SdfGraphic sun;
        float litA, litB;
        int bidRay = -1;
        Coroutine sunRoutine;

        // top bar
        TextMeshProUGUI bidName, bidLabel, bidNumber, trumpLabel, trumpValue, tallyLabelA, tallyLabelB;
        RectTransform bidPlaque, trumpPlaque;
        SdfGraphic trumpThumb;
        RectTransform tallyPlaque;
        SdfGraphic tallyGfx, tallyChip;
        RectTransform tallyChipRt;
        TextMeshProUGUI tallyChipTxt;
        // match tally: one row per team, a number and a track toward the match target with a tick where the warning starts
        readonly TextMeshProUGUI[] tallyNum = new TextMeshProUGUI[2];
        readonly SdfGraphic[] trackBg = new SdfGraphic[2], trackFill = new SdfGraphic[2], trackTick = new SdfGraphic[2];
        readonly float[] shownPts = new float[2];
        float trackX, trackW;
        int tallyTo = RuleSet.HouseGameTo;
        Coroutine tallyRoutine, chipRoutine;
        string teamA = "You", teamB = "Them";

        // score chip
        RectTransform chipRt;
        TextMeshProUGUI chipTeam, chipNum, chipOf;

        // turn pill
        RectTransform pillRt, pillBgRt, pillAvRt, pulseRt;
        TextMeshProUGUI pillTitle, pillHint;
        SdfGraphic pillBg, pillTeamRing, pillAvatar;
        PulseRing pulse;
        int turnSeat = 0, dealerView = -1;
        RectTransform pillDealerRt;
        string turnTitle = "", turnHint = "";

        // banner
        CanvasGroup bannerGroup;
        TextMeshProUGUI bannerTxt;
        Coroutine bannerRoutine;

        /// <summary>The table of the current build of the screens (the editor test items reach it here).</summary>
        public static TableView Current { get; private set; }

        public static TableView Build(Transform parent, ArtLibrary art)
        {
            var tv = new TableView { art = art };
            tv.Construct(parent);
            Current = tv;
            return tv;
        }

        void Construct(Transform parent)
        {
            Root = UIKit.NewRect("Table", parent);
            UIKit.Fill(Root);
            portraits = new[] { art.Get("avatar_01"), art.Get("avatar_05"), art.Get("avatar_04"), art.Get("avatar_03") };

            var stat = UIKit.Layer(Root, "Static", 10);
            var sunL = UIKit.Layer(Root, "Sunburst", 11);
            var cueL = UIKit.Layer(Root, "TurnCue", 12);   // the glow of your turn: above the felt, below the cards
            var board = UIKit.Layer(Root, "Board", 12);
            var cards = UIKit.Layer(Root, "Cards", 13, true);
            var pillL = UIKit.Layer(Root, "PillBg", 14);
            var pulseL = UIKit.Layer(Root, "Pulse", 15);
            var pillAvL = UIKit.Layer(Root, "PillAvatar", 16);
            var hud = UIKit.Layer(Root, "Hud", 17, true);
            var over = UIKit.Layer(Root, "Overlay", 18);

            BuildStatic(stat);
            BuildSun(sunL);
            BuildDim(sunL); // last child of the sun layer: above the felt and rays, below the seats and the hand
            BuildBoard(board);
            BuildCards(cards);
            BuildPill(pillL, pulseL, pillAvL);
            Cue = TurnCue.Create(cueL, over, pillBg, pillBgRt, () => SkipBtn != null && SkipBtn.gameObject.activeSelf);
            BuildHud(hud);
            BuildBanner(over);
            Overlay = UIKit.NewRect("Flights", cards);
            UIKit.Fill(Overlay);
        }

        // ============================================================================== static

        void BuildStatic(Transform layer)
        {
            // --room: the Velvet Room's radial pool of light, Heirloom's walnut boards, the Tournament's flat black, the Observatory's stars
            if (T.Index == 0)
            {
                var room = Sdf.Make(layer, "Room", SdfShape.Radial);
                room.color = Theme.Hex("1A060B"); // the Velvet Room's pool of light, darkened with the felt
                room.lineColor = Theme.Hex("120306");
                room.lineWidth = 0.7f;
                room.SetPrm(0.5f, 0.4f, 1.2f, 0.7f);
                UIKit.Fill(room.rectTransform);
            }
            else
            {
                var room = Sdf.Make(layer, "Room", SdfShape.Room);
                room.SetPrm(0f, L.Cqw, T.Index, 0f);
                UIKit.Fill(room.rectTransform);
            }

            // felt: left/right -14cqw, top 15cqw, 137cqw high; the graphic adds 16cqw around it for the rail and its shadow
            const float m = 16f;
            var table = Sdf.Make(layer, "Velvet", SdfShape.Velvet);
            table.SetPrm(L.C(m), L.Cqw, T.Index, T.Grain);
            L.TopBox(table.rectTransform, -14f - m, 15f - m, 128f + 2f * m, 137f + 2f * m);
        }

        // ================================================================================ sun

        void BuildSun(Transform layer)
        {
            // the artifact's centre art: 28 brass rays (Velvet Room), 28 moons and a star chart (Observatory), a tooled oval (Heirloom)
            // or a printed bridge mat (Tournament)
            switch (T.Index)
            {
                case 0:
                {
                    sun = Sdf.Make(layer, "Rays", SdfShape.Sun);
                    var unlit = Theme.Gold; unlit.a = 0.10f; // decoration only, so it stays quiet
                    var lit = Theme.Gold; lit.a = 0.95f;
                    var litTheir = Theme.Jade; litTheir.a = 0.95f;
                    sun.color = unlit;
                    sun.lineColor = lit;
                    sun.color2 = litTheir;
                    break;
                }
                case 3:
                {
                    sun = Sdf.Make(layer, "Moons", SdfShape.Moons);
                    sun.lineColor = T.TeamA;
                    sun.color2 = T.TeamB;
                    break;
                }
                case 1:
                    sun = Sdf.Make(layer, "Oval", SdfShape.HeirMark);
                    break;
                default:
                    sun = Sdf.Make(layer, "Mat", SdfShape.TourMat);
                    break;
            }
            L.Top(sun.rectTransform, 50f, 97f, 100f, 100f);
            PushSun();

            if (T.Index == 2)
            {
                // compass letters on the bridge mat: N, W, E, S in Archivo ExtraBold, 3cqw, white at 38%
                var white = new Color(1f, 1f, 1f, 0.38f);
                var at = new[] { new Vector3(50f, 64.5f, 0), new Vector3(18.5f, 98f, 0), new Vector3(81.5f, 98f, 0), new Vector3(50f, 131.5f, 0) };
                var letter = new[] { "N", "W", "E", "S" };
                for (int i = 0; i < 4; i++)
                {
                    var t = UIKit.Display(UIKit.Txt(layer, "Compass" + letter[i], letter[i], L.C(3f), white, FontStyles.Bold));
                    L.Top(t.rectTransform, at[i].x, at[i].y, 6f, 4f);
                }
            }
        }

        /// <summary>The centre art is decoration only: nothing is lit and no bid is marked.</summary>
        void PushSun() { if (T.Index == 0 || T.Index == 3) sun.SetPrm(0f, 0f, L.Cqw, -1f); else sun.SetPrm(0f, 0f, L.Cqw, 0f); }

        // ================================================================================ board

        void BuildBoard(Transform layer)
        {
            // "Your card" slot: dashed outline at the south trick position
            var slot = Sdf.Make(layer, "YourCardSlot", SdfShape.Dashed);
            slot.color = SlotColor;
            slot.lineWidth = L.C(0.4f);
            slot.SetPrm(L.C(1.6f), L.C(0.85f), L.C(0.55f), 0);
            L.Top(slot.rectTransform, 50f, 114f, 18f, 25.2f);
            var st = UIKit.Txt(slot.transform, "Text", "YOUR\nCARD", L.C(2.4f), SlotColor, FontStyles.Bold | FontStyles.UpperCase);
            st.characterSpacing = 12f;
            UIKit.Fill(st.rectTransform);

            // seats: 0 is you (drawn by the pill), 1 east, 2 north (partner), 3 west
            var specs = new[]
            {
                new SeatSpec { Avatar = new Vector2(50f, 143f), TrumpCard = new Vector2(86f, 143f), TrumpRot = 14f, BubbleSide = 1f },
                new SeatSpec { Avatar = new Vector2(90.5f, 90.15f), FanX = -3f, TrumpCard = new Vector2(83f, 117f), TrumpRot = 14f, BubbleSide = -1f },
                new SeatSpec { Avatar = new Vector2(50f, 36.15f), FanX = 9f, TrumpCard = new Vector2(70f, 42f), TrumpRot = 14f, BubbleSide = -1f },
                new SeatSpec { Avatar = new Vector2(9.5f, 90.15f), FanX = 8f, TrumpCard = new Vector2(17f, 117f), TrumpRot = -14f, BubbleSide = 1f },
            };
            var teams = new[] { Theme.Team(0), Theme.Team(1), Theme.Team(0), Theme.Team(1) };
            for (int s = 0; s < 4; s++)
                Seats[s] = SeatView.Create(layer, art, s, portraits[s], teams[s], specs[s], s != 0);

            // score chip above the trick: "E-W 11 of 20"
            var chip = Look.Plaque(layer, "ScoreChip", Look.Kind.Chip, Chip, Theme.Brass, L.C(0.25f));
            chipRt = chip.rectTransform;
            L.Top(chipRt, 50f, 57f, 30f, 6.4f);
            chipTeam = UIKit.Txt(chip.transform, "Team", "YOU", L.C(2.6f), Theme.TxtDim, FontStyles.Bold | FontStyles.UpperCase, TextAlignmentOptions.Left);
            chipTeam.characterSpacing = 12f;
            chipNum = UIKit.Display(UIKit.Txt(chip.transform, "Num", "0", L.C(3.8f), Theme.Gold, FontStyles.Bold, TextAlignmentOptions.Left));
            chipOf = UIKit.Txt(chip.transform, "Of", "OF 20", L.C(2.6f), Theme.TxtDim, FontStyles.Bold | FontStyles.UpperCase, TextAlignmentOptions.Left);
            chipTeam.characterSpacing = 12f;
            chipOf.characterSpacing = 12f;
            foreach (var t in new[] { chipTeam, chipNum, chipOf }) t.textWrappingMode = TextWrappingModes.NoWrap;
            chip.gameObject.SetActive(false);
            BuildRoundPanel(layer); // the round points live on the left edge now, not in the middle of the table
        }

        // ================================================================================ cards

        void BuildCards(Transform layer)
        {
            // trick positions (artifact): north (50,80), west (31,97), east (69,97), you (50,114); css rotations 4, -6, -3, 0
            var pos = new[] { new Vector2(50f, 114f), new Vector2(69f, 97f), new Vector2(50f, 80f), new Vector2(31f, 97f) };
            var cssRot = T.Index == 2 ? new[] { 0f, 0f, 0f, 0f } : new[] { 0f, -3f, 4f, -6f }; // the Tournament lays its trick cards flat
            for (int s = 0; s < 4; s++)
            {
                var slot = UIKit.NewRect("Slot" + s, layer);
                L.Top(slot, pos[s].x, pos[s].y, 23f, 32.2f);
                slot.localEulerAngles = new Vector3(0, 0, -cssRot[s]);
                Slots[s] = slot;
            }
            Hand = HandView.Create(layer, art);
        }

        // ================================================================================== pill

        void BuildPill(Transform pillLayer, Transform pulseLayer, Transform avLayer)
        {
            pillBg = Look.Plaque(pillLayer, "Pill", Look.Kind.Chip, Chip, Theme.Brass, L.C(0.25f));
            pillBgRt = pillBg.rectTransform;
            pillRt = pillBgRt;
            pillTitle = UIKit.Display(UIKit.Txt(pillLayer, "PillTitle", "", L.C(3.6f), Theme.Gold, FontStyles.Bold, TextAlignmentOptions.Left));
            pillHint = UIKit.Txt(pillLayer, "PillHint", "", L.C(3.1f), Theme.Txt, FontStyles.Normal, TextAlignmentOptions.Left);   // the instruction line: 3.1 cqw (it was 2.7)
            pillHint.richText = true;
            foreach (var t in new[] { pillTitle, pillHint }) t.textWrappingMode = TextWrappingModes.NoWrap;

            // pulse: the artifact's box-shadow ring breathing out from the team ring and back, under the avatar
            var pg = Sdf.Disc(pulseLayer, "Pulse", Theme.Gold);
            pulseRt = pg.rectTransform;
            pulse = pg.gameObject.AddComponent<PulseRing>();
            pulse.Init(pg, 4.5f);

            pillTeamRing = Sdf.Disc(avLayer, "AvatarRing", Theme.Gold);
            pillAvatar = Sdf.TexDisc(avLayer, "Avatar", portraits[0], Theme.Hex("0a0a0a"));
            pillAvRt = pillAvatar.rectTransform;
            pillInitial = UIKit.Display(UIKit.Txt(pillAvatar.transform, "Initial", "", L.C(4f), Themes.Current.Sheet, FontStyles.Normal));
            UIKit.Fill(pillInitial.rectTransform);
            pillDealerRt = DealerBadge.Create(avLayer, 4.2f);
            pillDealerRt.gameObject.SetActive(false);
            SetTurn(0, "Your turn");
        }

        BidBadge pillBadge;

        /// <summary>A player's bidding answer on their avatar (view 0 is you, on the pill's avatar).</summary>
        public void SetSeatBid(int view, BidBadge.Kind kind, string text)
        {
            if (view == 0)
            {
                if (pillBadge == null) pillBadge = BidBadge.Create(pillAvRt);
                pillBadge.Set(kind, text);
            }
            else Seats[view].SetBid(kind, text);
        }

        public void ClearOneSeatBid(int view)
        {
            if (view == 0) { if (pillBadge != null) pillBadge.Clear(); }
            else Seats[view].ClearBid();
        }

        public void ClearSeatBids()
        {
            if (pillBadge != null) pillBadge.Clear();
            for (int s = 1; s < 4; s++) Seats[s].ClearBid();
        }

        /// <summary>Puts the dealer button on the dealer's avatar: view is the screen position (0 is the bottom, which is you), -1 for nobody.</summary>
        public void SetDealer(int view)
        {
            dealerView = view;
            for (int s = 1; s < 4; s++) Seats[s].SetDealer(s == view);
            LayoutPill();
        }

        readonly Color?[] faceColors = new Color?[4];
        readonly int[] portraitOf = { 0, 1, 2, 3 };
        readonly string[] faceInitials = new string[4];
        TextMeshProUGUI pillInitial;

        /// <summary>A person's face at a screen position (0 is the bottom): their colour and initial instead of a portrait; null for the portrait.</summary>
        /// <param name="portraitSeat">Whose portrait a computer seat shows (its seat number), so every phone shows the same face for it.</param>
        public void SetFace(int view, Color? face, string initial, int portraitSeat = -1)
        {
            faceColors[view] = face;
            faceInitials[view] = initial ?? "";
            portraitOf[view] = portraitSeat >= 0 ? portraitSeat & 3 : view;
            if (view != 0) Seats[view].SetFace(face, initial, portraits[portraitOf[view]]);
            if (turnSeat == view) SetTurn(turnSeat, turnTitle);
        }

        /// <summary>Who is acting, drawn in the pill: their avatar pulses and the title names them.</summary>
        public void SetTurn(int seat, string title)
        {
            turnSeat = seat;
            turnTitle = title;
            var team = Theme.Team(seat & 1);
            pillTitle.text = title;
            pillTeamRing.color = team;
            if (faceColors[seat].HasValue)
            {
                pillAvatar.SetTexture(FaceTex.Clear);
                pillAvatar.color2 = faceColors[seat].Value;
                pillInitial.text = faceInitials[seat];
            }
            else
            {
                pillAvatar.SetTexture(portraits[portraitOf[seat]] != null ? portraits[portraitOf[seat]].texture : null);
                pillAvatar.color2 = Theme.Hex("0a0a0a");
                pillInitial.text = "";
            }
            pillAvatar.SetVerticesDirty();
            pulse.SetColor(team);
            LayoutPill();
        }

        public void SetHint(string rich)
        {
            turnHint = rich ?? "";
            pillHint.text = turnHint.Length == 0 ? "" : "<font-weight=600>" + turnHint + "</font-weight>";
            LayoutPill();
        }

        float pillTextW;

        float pillTitleSize, pillHintSize;

        void LayoutPill()
        {
            // the pill never runs off the screen: past the widest it can be, its two lines shrink to fit (down to 70%)
            if (pillTitleSize <= 0f) { pillTitleSize = pillTitle.fontSize; pillHintSize = pillHint.fontSize; }
            pillTitle.fontSize = pillTitleSize;
            pillHint.fontSize = pillHintSize;
            float w1 = pillTitle.GetPreferredValues(pillTitle.text).x;
            float w2 = string.IsNullOrEmpty(turnHint) ? 0f : pillHint.GetPreferredValues(pillHint.text).x;
            // room for the Ask / Show chip is kept only while one is offered; otherwise the text may use the whole pill
            float rightMost = AskBtn != null && AskBtn.gameObject.activeSelf ? Mathf.Max(L.C(3.6f + 0.5f), L.C(ChipPad + ChipGap) + chipW) : L.C(3.6f + 0.5f);
            float maxText = L.C(100f - 2f * 3f) - L.C(1.2f + 9f + 2.4f) - rightMost;
            if (w1 > maxText) { pillTitle.fontSize = pillTitleSize * Mathf.Max(0.7f, maxText / w1); w1 = Mathf.Min(maxText, pillTitle.GetPreferredValues(pillTitle.text).x); }
            if (w2 > maxText) { pillHint.fontSize = pillHintSize * Mathf.Max(0.8f, maxText / w2); w2 = Mathf.Min(maxText, pillHint.GetPreferredValues(pillHint.text).x); }
            pillTextW = Mathf.Max(w1, w2);
            PlacePill();
        }

        void PlacePill()
        {
            // padding 1.2cqw 3.6cqw 1.2cqw 1.2cqw, avatar 9cqw, gap 2.4cqw, two text lines; with a chip on offer the right padding grows to
            // hold it (the chip, the gap before it and a small margin after it), which is what stretches the pill
            float textW = pillTextW;
            float e = actK * actK * (3f - 2f * actK);
            float rightPad = Mathf.Lerp(L.C(3.6f + 0.5f), L.C(ChipPad + ChipGap) + chipW, e);
            float widthPx = L.C(1.2f + 9f + 2.4f) + textW + rightPad;
            float heightPx = L.C(12.6f);
            L.Top(pillBgRt, 50f, 143f);
            pillBgRt.sizeDelta = new Vector2(widthPx, heightPx);

            float left = -widthPx * 0.5f;
            float avX = left + L.C(1.2f + 4.5f);
            float baseY = pillBgRt.anchoredPosition.y;
            SetAt(pillTeamRing.rectTransform, avX, baseY, L.C(10.1f));
            SetAt(pillAvRt, avX, baseY, L.C(9f));
            SetAt(pulseRt, avX, baseY, L.C(2f * (4.5f + 2.2f)));
            pulse.SetBase(4.5f);

            bool hasHint = !string.IsNullOrEmpty(turnHint);
            float tx = left + L.C(1.2f + 9f + 2.4f);
            SetTextAt(pillTitle.rectTransform, tx, baseY + (hasHint ? L.C(1.95f) : 0f), textW + 4f, L.C(4.4f));
            SetTextAt(pillHint.rectTransform, tx, baseY - L.C(1.95f), textW + 4f, L.C(3.8f));
            pillHint.gameObject.SetActive(hasHint);

            // the dealer button rides on the pill's avatar whenever the pill shows the dealer (the other seats carry their own)
            pillDealerRt.gameObject.SetActive(pillRt.gameObject.activeSelf && dealerView == turnSeat);
            pillDealerRt.anchorMin = pillDealerRt.anchorMax = new Vector2(0.5f, 1f);
            pillDealerRt.anchoredPosition = new Vector2(avX - L.C(3.4f), baseY - L.C(3.2f)); // lower left of the avatar, clear of the bid badge on its top rim (y grows upward here)

            // seat 0's bubble and pop-ups use the pill avatar as their anchor
            L.Top(Seats[0].Rt, 50f + (avX / L.Cqw), 143f);

            // the chip rides at the pill's right end, centred
            if (actGroup != null)
            {
                actGroup.alpha = Mathf.Clamp01((e - 0.45f) / 0.55f);   // they fade in once the pill is nearly wide enough, so none hangs outside it
                float x = pillBgRt.anchoredPosition.x + widthPx * 0.5f - L.C(ChipPad) - chipW * 0.5f;
                PlaceChip(AskBtn, 0, x, baseY, L.C(6.2f), heightPx, heightPx);
            }
        }

        static void SetAt(RectTransform r, float x, float y, float size)
        {
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(size, size);
            r.anchoredPosition = new Vector2(x, y);
        }

        static void SetTextAt(RectTransform r, float leftX, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
            r.pivot = new Vector2(0f, 0.5f);
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(leftX, y);
        }

        /// <summary>
        /// A quick-chat phrase from the player at a screen position (0 is you). Others get a bubble beside their avatar; yours rises from the
        /// turn pill into the free strip above it, so it never covers the instruction line.
        /// </summary>
        public void Say(int view, string text)
        {
            if (view != 0) { Seats[view].Say(text); return; }
            var up = pillBgRt.anchoredPosition - Seats[0].Rt.anchoredPosition;   // both are top-anchored at the same point, so this is the pill's centre
            up += new Vector2(0f, pillBgRt.rect.height * 0.5f + L.C(2.2f));
            Seats[0].Say(text, up);
        }

        /// <summary>The turn cue: glow, pill border and "YOUR TURN" chip.</summary>
        public TurnCue Cue { get; private set; }

        public void SetPillVisible(bool on)
        {
            pillBgRt.gameObject.SetActive(on);
            pillTitle.gameObject.SetActive(on);
            pillHint.gameObject.SetActive(on && !string.IsNullOrEmpty(turnHint));
            pillTeamRing.gameObject.SetActive(on);
            pillAvatar.gameObject.SetActive(on);
            pulseRt.gameObject.SetActive(on);
        }

        // ================================================================================== HUD

        /// <summary>The menu button: a rectangle (Velvet Room), a pill or circle (Heirloom, Observatory) or a small radius (Tournament).</summary>
        SdfGraphic HudPlaque(Transform p, string name, float cut)
        {
            return Look.Plaque(p, name, Look.Kind.Button, HudTop, Theme.Brass, L.C(0.25f), HudBottom, cut);
        }

        /// <summary>A top-bar tile: chamfered lacquer (Velvet Room), a double-ruled rounded tile (Heirloom), a small radius (Tournament) or a pill (Observatory).</summary>
        SdfGraphic HudTile(Transform p, string name)
        {
            return Look.Plaque(p, name, Look.Kind.Hud, HudTop, Theme.Brass, L.C(0.25f), HudBottom);
        }

        /// <summary>Shows or hides the quick-chat button.</summary>
        public void SetChatVisible(bool on) { if (ChatBtn != null) ChatBtn.gameObject.SetActive(on); }

        const float SkipW = 46f, SkipH = 10f, SkipBottom = 2.5f, SkipLift = 13f;   // cqw: a big button under your hand; the hand moves up to make room

        void BuildHud(Transform layer)
        {
            // flex row at top 10cqw, left/right 4cqw, 10cqw high, gap 2cqw: menu 10, bid 24.52, trump 24.52, tally 26.97
            const float top = 10f, h = 10f;

            var menu = HudPlaque(layer, "Menu", 0f);
            menu.raycastTarget = true;
            L.TopBox(menu.rectTransform, 4f, top, 10f, h);
            MenuBtn = menu.gameObject.AddComponent<Button>();
            MenuBtn.targetGraphic = menu;
            MenuBtn.transition = Selectable.Transition.None;
            menu.gameObject.AddComponent<ButtonMotion>();
            for (int i = 0; i < 3; i++)
            {
                var bar = Sdf.Rounded(menu.transform, "Bar" + i, Theme.Txt, L.C(0.3f));
                var r = bar.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                r.sizeDelta = new Vector2(L.C(4f), L.C(0.45f));
                r.anchoredPosition = new Vector2(0, (1 - i) * L.C(1.35f));
            }

            // quick chat: a speech bubble under the tally, at tables shared with friends
            var chat = HudPlaque(layer, "Chat", 0f);
            chat.raycastTarget = true;
            L.TopBox(chat.rectTransform, 86f, top + h + 2f, 10f, h);
            ChatBtn = chat.gameObject.AddComponent<Button>();
            ChatBtn.targetGraphic = chat;
            ChatBtn.transition = Selectable.Transition.None;
            chat.gameObject.AddComponent<ButtonMotion>();
            var chatIcon = UIKit.Img(chat.transform, "Icon", IconArt.Chat, Theme.Txt);
            var cr = chatIcon.rectTransform;
            cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 0.5f);
            cr.sizeDelta = new Vector2(L.C(5.2f), L.C(5.2f));
            cr.anchoredPosition = Vector2.zero;
            ChatBtn.gameObject.SetActive(false);

            var bid = HudTile(layer, "BidPlaque");
            bidPlaque = bid.rectTransform;
            L.TopBox(bidPlaque, 16f, top, 24.516f, h);
            bidLabel = HudSmall(bid.transform, "Label", "BID");
            bidName = HudSmall(bid.transform, "Name", "");
            bidNumber = UIKit.Display(UIKit.Txt(bid.transform, "Number", "—", L.C(6.4f), Theme.Gold, FontStyles.Bold, TextAlignmentOptions.Left));
            bidNumber.textWrappingMode = TextWrappingModes.NoWrap;
            SetBid(0, null);

            var tr = HudTile(layer, "TrumpPlaque");
            trumpPlaque = tr.rectTransform;
            L.TopBox(trumpPlaque, 42.78f, top, 24.54f, h);
            trumpThumb = Sdf.Card(tr.transform, "Back", art.Get(CardView.BackKey));
            var tt = trumpThumb.rectTransform;
            tt.anchorMin = tt.anchorMax = new Vector2(0f, 0.5f);
            tt.pivot = new Vector2(0.5f, 0.5f);
            tt.sizeDelta = new Vector2(L.C(5.4f), L.C(7.56f)); // the card back, which turns into the real trump card once it is shown
            tt.anchoredPosition = new Vector2(L.C(2.2f + 2.7f), 0);
            tt.localEulerAngles = new Vector3(0, 0, 8f);
            trumpLabel = HudSmall(tr.transform, "Label", "TRUMP");
            trumpValue = UIKit.Txt(tr.transform, "Value", "Hidden", L.C(2.9f), Theme.Txt, FontStyles.Bold, TextAlignmentOptions.Left);
            trumpValue.textWrappingMode = TextWrappingModes.NoWrap;
            PlaceTwoLines(trumpLabel, trumpValue, L.C(2.2f + 5.4f + 1.4f));

            var tally = HudTile(layer, "TallyPlaque");
            tallyGfx = tally;
            tallyPlaque = tally.rectTransform;
            L.TopBox(tallyPlaque, 69.44f, top, 26.56f, h);
            tallyLabelA = HudSmall(tally.transform, "LabelA", "YOU");
            tallyLabelB = HudSmall(tally.transform, "LabelB", "THEM");
            var trackTint = new Color(1f, 0.9f, 0.7f, 0.14f);
            for (int i = 0; i < 2; i++)
            {
                tallyNum[i] = UIKit.Txt(tally.transform, "Num" + i, "0", L.C(3.6f), Theme.Team(i), FontStyles.Bold, TextAlignmentOptions.Right);
                tallyNum[i].textWrappingMode = TextWrappingModes.NoWrap;
                trackBg[i] = Sdf.Rounded(tally.transform, "Track" + i, trackTint, L.C(0.4f));
                trackFill[i] = Sdf.Rounded(tally.transform, "Fill" + i, Theme.Team(i), L.C(0.4f));
                trackTick[i] = Sdf.Plaque(tally.transform, "Tick" + i, Theme.Brass, Theme.Brass, 0f, 0f);
            }

            // "1 TO WIN" chip on the top edge of the plaque, shown while a team is within two points of the target
            tallyChip = Sdf.Rounded(tally.transform, "WarnChip", Theme.Gold, L.C(0.6f));
            tallyChipRt = tallyChip.rectTransform;
            tallyChipTxt = UIKit.Txt(tallyChip.transform, "Text", "", L.C(2f), Theme.OnGold, FontStyles.Bold | FontStyles.UpperCase);
            tallyChipTxt.characterSpacing = 10f;
            tallyChipTxt.textWrappingMode = TextWrappingModes.NoWrap;
            UIKit.Fill(tallyChipTxt.rectTransform);
            tallyChip.gameObject.SetActive(false);
            SetMatchInstant(0, 0, RuleSet.HouseGameTo);
            BuildStatusTile(layer, top, h);

            // the action chip (Ask for trump) sits inside the turn pill, at its right end: the pill stretches to hold them, so they
            // are next to the line that explains them and never cover the trick above. They are solid gold, so they stand out from the dark pill.
            var acts = UIKit.NewRect("Actions", layer);
            UIKit.Fill(acts);
            actGroup = acts.gameObject.AddComponent<CanvasGroup>();
            AskBtn = ActionChip(acts, "Ask", "Ask for trump", 0);
            chipW = ChipLabelW(AskBtn) + L.C(5.2f);
            acts.gameObject.AddComponent<PillActions>().Tick = TickActions;
            AskBtn.gameObject.SetActive(false);

            // a filled button centred under the turn pill, above your hand: once the round is decided, won or lost, it finishes the round
            SkipBtn = UIKit.Btn(layer, "Skip", "", Theme.Gold, Theme.OnGold, L.C(4.2f), null, 40f);
            var skipRt = (RectTransform)SkipBtn.transform;
            skipRt.anchorMin = skipRt.anchorMax = new Vector2(0.5f, 0f);
            skipRt.pivot = new Vector2(0.5f, 0f);
            skipRt.sizeDelta = new Vector2(L.C(SkipW), L.C(SkipH));
            skipRt.anchoredPosition = new Vector2(0f, L.C(SkipBottom));
            skipText = SkipBtn.GetComponentInChildren<TextMeshProUGUI>();
            skipText.richText = true;
            SetSkipLabel(true);
            skipText.textWrappingMode = TextWrappingModes.NoWrap;
            skipText.alignment = TextAlignmentOptions.Midline;
            UIKit.Fill(skipText.rectTransform, L.C(Sp.S), 0, L.C(Sp.S), 0);
            skipGlow = AttentionGlow.Add(SkipBtn, true);   // a slow pulse on its gold outline
            SkipBtn.gameObject.SetActive(false);
        }

        TextMeshProUGUI skipText;
        AttentionGlow skipGlow;
        Coroutine skipMove;

        /// <summary>Shows or hides the Skip button under your hand, sliding the hand up to make room for it and back down.</summary>
        public void ShowSkip(bool on)
        {
            if (SkipBtn.gameObject.activeSelf == on && skipMove == null) return;
            SkipBtn.gameObject.SetActive(on);
            var runner = Hand.GetComponent<MonoBehaviour>();
            if (skipMove != null) runner.StopCoroutine(skipMove);
            float from = Hand.Rt.anchoredPosition.y, to = on ? L.C(SkipLift) : 0f;
            skipMove = runner.StartCoroutine(Tw.Run(0.3f, k => { if (Hand != null) Hand.Rt.anchoredPosition = new Vector2(0f, Mathf.Lerp(from, to, k)); }, Tw.OutCubic));
        }

        // ---------------------------------------------------------------------------- the pill's action chips

        const float ChipPad = 1.5f, ChipGap = 2.6f;      // cqw: from the pill's right edge to the chip, and from the text to the chip
        float chipW;                                     // px, both chips share one width
        float actK;                                      // 0 to 1: how far the pill has stretched to hold the chips
        bool askOn;
        CanvasGroup actGroup;
        readonly RectTransform[] chipHit = new RectTransform[2];

        Button ActionChip(Transform parent, string name, string label, int index)
        {
            var b = UIKit.Btn(parent, name, label, Theme.Gold, Theme.OnGold, L.C(2.9f), null, 30f);
            b.GetComponentInChildren<TextMeshProUGUI>().textWrappingMode = TextWrappingModes.NoWrap;
            // a tap lands on more than the visible chip: an invisible pad that reaches the edges of the pill, so a thumb does not need to be exact
            var hit = UIKit.NewRect("Hit", b.transform);
            var im = hit.gameObject.AddComponent<Image>();
            im.color = Color.clear;
            im.raycastTarget = true;
            chipHit[index] = hit;
            AttentionGlow.Add(b, false);
            return b;
        }

        static float ChipLabelW(Button b)
        {
            var t = b.GetComponentInChildren<TextMeshProUGUI>();
            return t.GetPreferredValues(t.text).x;
        }

        /// <summary>Called every frame by the actions object: the pill stretches when a chip is offered and shrinks back when none is.</summary>
        void TickActions()
        {
            bool a = AskBtn.gameObject.activeSelf;
            bool changed = a != askOn;
            if (changed) LayoutPill();   // the text may use the chip's room, or must give it up
            askOn = a;
            float target = a ? 1f : 0f;
            if (actK != target)
            {
                actK = Mathf.MoveTowards(actK, target, Time.unscaledDeltaTime / 0.22f);
                changed = true;
            }
            if (changed) PlacePill();
        }

        void PlaceChip(Button b, int index, float x, float y, float h, float hitH, float heightPx)
        {
            var r = (RectTransform)b.transform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(chipW, h);
            r.anchoredPosition = new Vector2(x, y);
            float padY = (hitH - h) * 0.5f, padX = L.C(0.6f);
            var hit = chipHit[index];
            hit.anchorMin = Vector2.zero;
            hit.anchorMax = Vector2.one;
            hit.offsetMin = new Vector2(-padX, -padY);
            hit.offsetMax = new Vector2(padX, padY);
        }

        /// <summary>What the skip pill says: the round is won or lost, then the way to its result.</summary>
        public void SetSkipLabel(bool won)
        {
            if (skipGlow != null) skipGlow.SetCalm(!won);   // a lost round gets the dimmer outline
            if (skipText == null) return;
            skipText.text = "<b>Skip</b>";
        }

        TextMeshProUGUI HudSmall(Transform p, string name, string text)
        {
            var t = UIKit.Txt(p, name, text, L.C(2.1f), Theme.TxtDim, FontStyles.Bold | FontStyles.UpperCase, TextAlignmentOptions.Left);
            t.characterSpacing = 14f;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        /// <summary>Two stacked small lines, left aligned at x from the plaque's left edge, vertically centred.</summary>
        void PlaceTwoLines(TextMeshProUGUI a, TextMeshProUGUI b, float x)
        {
            float ha = L.C(2.4f), hb = L.C(3.2f), gap = 0f;
            float total = ha + hb + gap;
            Anchor(a.rectTransform, x, total * 0.5f - ha * 0.5f, L.C(20f), ha);
            Anchor(b.rectTransform, x, -(total * 0.5f - hb * 0.5f), L.C(20f), hb);
        }

        static void Anchor(RectTransform r, float leftX, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f);
            r.pivot = new Vector2(0f, 0.5f);
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(leftX, y);
        }

        // ================================================================================ banner

        void BuildBanner(Transform layer)
        {
            var banner = Look.Plaque(layer, "Banner", Look.Kind.Hud, Theme.Paper, Theme.PaperEdge, L.C(0.25f), null, 1.8f);
            L.Top(banner.rectTransform, 50f, 157f, 90f, 11f);
            bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.alpha = 0f;
            bannerGroup.blocksRaycasts = false;
            bannerTxt = UIKit.Txt(banner.transform, "Text", "", L.C(3.4f), Theme.Ink, FontStyles.Bold);
            bannerTxt.overflowMode = TextOverflowModes.Ellipsis;
            UIKit.Fill(bannerTxt.rectTransform, 24, 6, 24, 6);
        }

        public void Banner(string text, float seconds = 2.4f)
        {
            if (bannerRoutine != null) Tw.Stop(bannerRoutine);
            bannerTxt.text = text;
            bannerRoutine = Tw.Start(BannerRoutine(seconds));
        }

        IEnumerator BannerRoutine(float seconds)
        {
            var rt = (RectTransform)bannerGroup.transform;
            Vector2 rest = rt.anchoredPosition;
            yield return Tw.Run(0.32f, k =>
            {
                bannerGroup.alpha = Mathf.Clamp01(k * 1.5f);
                rt.anchoredPosition = rest + new Vector2(0f, (1f - k) * -L.C(3f));
            }, t => Motion.OutBack(t, 1.1f));
            rt.anchoredPosition = rest;
            yield return Tw.Wait(seconds);
            yield return Tw.Run(0.25f, k => bannerGroup.alpha = 1f - k);
        }

        // ============================================================================= top bar API

        public void SetTeamLabels(string a, string b)
        {
            teamA = a;
            teamB = b;
            tallyLabelA.text = a;
            tallyLabelB.text = b;
            LayoutTally();
        }

        /// <param name="label">The small word over the name: "BID", or "THANI" for a Thani call (the number is then 28).</param>
        public void SetBid(int value, string who = null, string label = "BID")
        {
            bidNumber.text = value > 0 ? value.ToString() : "—";
            bidName.text = who ?? "";
            bidLabel.text = label;
            // centred row: [two small lines] 1.6cqw [number], padding 2.4cqw; the plaque is 24.516cqw wide
            float wl = Mathf.Max(bidLabel.GetPreferredValues(label.ToUpperInvariant()).x, string.IsNullOrEmpty(who) ? 0f : bidName.GetPreferredValues(who.ToUpperInvariant()).x);
            float wn = bidNumber.GetPreferredValues(bidNumber.text).x;
            float total = wl + L.C(1.6f) + wn;
            float x0 = (L.C(24.516f) - total) * 0.5f;
            float ha = L.C(2.4f);
            Anchor(bidLabel.rectTransform, x0, ha * 0.5f + (string.IsNullOrEmpty(who) ? 0f : 0f), wl + 4f, ha);
            Anchor(bidName.rectTransform, x0, -ha * 0.5f, wl + 4f, ha);
            Anchor(bidNumber.rectTransform, x0 + wl + L.C(1.6f), 0f, wn + 4f, L.C(7f));
            if (string.IsNullOrEmpty(who)) Anchor(bidLabel.rectTransform, x0, 0f, wl + 4f, ha);
        }

        /// <summary>The top-bar trump tile: a card back and "Hidden", or once shown the trump card itself and its suit.</summary>
        public void SetTrump(bool revealed, Suit suit, Card? card = null)
        {
            var pic = art.Get(revealed && card.HasValue ? CardView.FaceKey(card.Value) : CardView.BackKey);
            trumpThumb.gameObject.SetActive(true);
            PlaceTwoLines(trumpLabel, trumpValue, L.C(2.2f + 5.4f + 1.4f));
            trumpThumb.SetTexture(pic != null ? pic.texture : null);
            trumpValue.text = revealed ? suit.ToString() : "Hidden";
        }

        /// <summary>Thani is played without a trump: the tile says so and loses its card.</summary>
        public void SetNoTrump()
        {
            trumpThumb.gameObject.SetActive(false);
            PlaceTwoLines(trumpLabel, trumpValue, L.C(2.4f));
            trumpValue.text = "No trump";
        }

        /// <summary>
        /// Game points of the match, drawn in the top bar as a number and a track toward the target for each team. A brass tick marks where the
        /// warning starts (two points short). <paramref name="warnTeam"/> is the team within two points of winning (or -1), with <paramref name="warnLeft"/> points to go.
        /// </summary>
        public void SetMatch(int a, int b, int to, int warnTeam = -1, int warnLeft = 0)
        {
            tallyTo = Mathf.Max(1, to);
            LayoutTally();
            if (tallyRoutine != null) Tw.Stop(tallyRoutine);
            tallyRoutine = Tw.Start(TallyRoutine(a, b));
            SetWarning(warnTeam, warnLeft);
        }

        /// <summary>The match tally is hidden in a Single Round, which keeps no game points.</summary>
        public void SetMatchVisible(bool on)
        {
            if (tallyPlaque != null && tallyPlaque.gameObject.activeSelf != on) tallyPlaque.gameObject.SetActive(on);
        }

        /// <summary>Shows a match score without animation or a warning, for the first build and for screenshots.</summary>
        public void SetMatchInstant(int a, int b, int to)
        {
            tallyTo = Mathf.Max(1, to);
            shownPts[0] = a;
            shownPts[1] = b;
            LayoutTally();
            SetWarning(-1, 0);
        }

        void LayoutTally()
        {
            // padding 2.4 cqw, the longest label, the widest number ("15"), then the track to the right padding
            float labelW = Mathf.Max(tallyLabelA.GetPreferredValues(tallyLabelA.text.ToUpperInvariant()).x, tallyLabelB.GetPreferredValues(tallyLabelB.text.ToUpperInvariant()).x);
            float numX = L.C(2.4f) + labelW + L.C(0.6f);
            float numW = tallyNum[0].GetPreferredValues("15").x + 4f;
            trackX = numX + numW + L.C(1f);
            trackW = L.C(26.56f - 2.4f) - trackX;
            float rowY = L.C(2.4f);
            Anchor(tallyLabelA.rectTransform, L.C(2.4f), rowY, labelW + 4f, L.C(2.4f));
            Anchor(tallyLabelB.rectTransform, L.C(2.4f), -rowY, labelW + 4f, L.C(2.4f));
            float tickX = trackX + trackW * Mathf.Clamp01((tallyTo - Match.WarnWithin) / (float)tallyTo) - L.C(0.15f);
            for (int i = 0; i < 2; i++)
            {
                float y = (i == 0 ? 1f : -1f) * rowY;
                Anchor(tallyNum[i].rectTransform, numX, y, numW, L.C(4.6f));
                Anchor(trackBg[i].rectTransform, trackX, y, trackW, L.C(0.9f));
                Anchor(trackFill[i].rectTransform, trackX, y, 0f, L.C(0.9f));
                Anchor(trackTick[i].rectTransform, tickX, y, L.C(0.3f), L.C(2f));
            }
            ApplyTracks(shownPts[0], shownPts[1]);
        }

        void ApplyTracks(float a, float b)
        {
            shownPts[0] = a;
            shownPts[1] = b;
            for (int i = 0; i < 2; i++)
            {
                float v = shownPts[i];
                tallyNum[i].text = Mathf.RoundToInt(v).ToString();
                float w = trackW * Mathf.Clamp01(v / tallyTo);
                trackFill[i].gameObject.SetActive(w > 0.5f);
                trackFill[i].rectTransform.sizeDelta = new Vector2(w, L.C(0.9f));
            }
        }

        IEnumerator TallyRoutine(int a, int b)
        {
            float a0 = shownPts[0], b0 = shownPts[1];
            float dur = Mathf.Clamp(0.12f * (Mathf.Abs(a - a0) + Mathf.Abs(b - b0)), 0.01f, 0.8f);
            yield return Tw.Run(dur, k => ApplyTracks(Mathf.LerpUnclamped(a0, a, k), Mathf.LerpUnclamped(b0, b, k)), Motion.OutCubic);
            ApplyTracks(a, b);
        }

        int lastWarnTeam = -1, lastWarnLeft;

        /// <summary>A gold border and a "1 to win" chip while a team is within two points of the match target.</summary>
        void SetWarning(int team, int left)
        {
            bool on = team >= 0 && left > 0;
            var accent = on ? Theme.Team(team) : Theme.Brass;
            tallyGfx.Set(HudTop, accent, L.C(on ? 0.5f : 0.25f));
            if (HudBottom.HasValue) tallyGfx.color2 = HudBottom.Value;
            tallyChip.gameObject.SetActive(on);
            if (!on)
            {
                lastWarnTeam = -1;
                return;
            }
            tallyChip.color = accent;
            tallyChipTxt.text = (team == 0 ? teamA : teamB) + " · " + left + " to win";
            float w = tallyChipTxt.GetPreferredValues(tallyChipTxt.text.ToUpperInvariant()).x + L.C(3f);
            tallyChipRt.anchorMin = tallyChipRt.anchorMax = new Vector2(1f, 1f);
            // sits on top of the plaque edge (its bottom just overlaps the border) so it never covers the rows
            tallyChipRt.pivot = new Vector2(1f, 0f);
            tallyChipRt.sizeDelta = new Vector2(w, L.C(3.4f));
            tallyChipRt.anchoredPosition = new Vector2(-L.C(1.6f), -L.C(0.25f));
            if (team == lastWarnTeam && left == lastWarnLeft) return;
            lastWarnTeam = team;
            lastWarnLeft = left;
            if (chipRoutine != null) Tw.Stop(chipRoutine);
            chipRoutine = Tw.Start(Tw.Run(0.3f, k => { if (tallyChipRt != null) tallyChipRt.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, k); }, t => Motion.OutBack(t, 1.4f)));
        }

        // ============================================================================== score

        /// <summary>The round's points, shown in the Round points panel on the left edge (see TableView.RoundPanel.cs).</summary>
        public void SetScore(int p0, int p1, int bidderTeam, int target)
        {
            SetRoundPoints(p0, p1, bidderTeam, target);
        }

        void LayoutChip()
        {
            float g = L.C(0.8f);
            float w1 = chipTeam.GetPreferredValues(chipTeam.text.ToUpperInvariant()).x;
            float w2 = chipNum.GetPreferredValues(chipNum.text).x;
            float w3 = chipOf.GetPreferredValues(chipOf.text).x;
            float total = w1 + w2 + w3 + 2f * (g + L.C(0.4f)); // the number has .4cqw margin each side
            chipRt.sizeDelta = new Vector2(total + L.C(5.2f), L.C(6.4f));
            float x = L.C(2.6f);
            Anchor(chipTeam.rectTransform, x, 0, w1 + 4f, L.C(4f)); x += w1 + g + L.C(0.4f);
            Anchor(chipNum.rectTransform, x, 0, w2 + 4f, L.C(5f)); x += w2 + L.C(0.4f) + g;
            Anchor(chipOf.rectTransform, x, 0, w3 + 4f, L.C(4f));
        }

        IEnumerator SunRoutine(int p0, int p1)
        {
            float a0 = litA, b0 = litB;
            float dur = Mathf.Clamp(0.07f * (Mathf.Abs(p0 - a0) + Mathf.Abs(p1 - b0)), 0.01f, 0.9f);
            yield return Tw.Run(dur, k =>
            {
                litA = Mathf.LerpUnclamped(a0, p0, k);
                litB = Mathf.LerpUnclamped(b0, p1, k);
                PushSun();
            }, Motion.OutCubic);
            litA = p0; litB = p1;
            PushSun();
        }
    }

    /// <summary>
    /// The "your turn" pulse from the artifact: a disc of the team colour behind the avatar breathes from 0.6 to 2 cqw beyond the team ring
    /// and fades from 60% to nothing and back, 1.6 s per cycle with ease-in-out. It sits on its own canvas layer, so only this one quad
    /// is rebuilt each frame.
    /// </summary>
    public sealed class PulseRing : MonoBehaviour
    {
        const float Period = 1.6f;
        SdfGraphic g;
        Color color = Theme.Gold;
        float baseCq = 5.05f;

        public void Init(SdfGraphic graphic, float baseRadiusCq) { g = graphic; baseCq = baseRadiusCq; }
        public void SetBase(float avatarRadiusCq) { baseCq = avatarRadiusCq; }
        public void SetColor(Color c) { color = c; }

        void Update()
        {
            if (g == null) return;
            float u = (Time.unscaledTime % Period) / Period;
            float seg = u < 0.5f ? u * 2f : (1f - u) * 2f;
            float e = Motion.InOutSine(seg);
            float spread = Mathf.Lerp(0.6f, 2f, e);
            float alpha = Mathf.Lerp(0.6f, 0f, e);
            var c = color; c.a = alpha;
            g.color = c;
            g.SetPrm(L.C(baseCq + spread), 0f, 0f, 0f);
        }
    }
}
