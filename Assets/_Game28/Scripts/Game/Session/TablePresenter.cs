using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game28.Core;
using UnityEngine;

namespace Game28.Game
{
    /// <summary>
    /// Draws the table for the player on this phone. It only knows what the session told this seat (its own cards, counts of the others,
    /// the hidden trump only if it bid), plays the events one after another with their animations, and sends this player's choices back.
    /// The table is turned so this player always sits at the bottom, and "you" and "your team" always mean this player.
    /// </summary>
    public sealed class TablePresenter : ITableListener
    {
        readonly MonoBehaviour host;
        readonly TableView table;
        readonly BidSheet bidSheet;
        readonly ResultSheet resultSheet;
        readonly ArtLibrary art;
        readonly int local;
        readonly bool auto;
        readonly Queue<TableEvent> queue = new Queue<TableEvent>();
        readonly List<CardView> trickViews = new List<CardView>();
        readonly System.Random rng = new System.Random();
        Coroutine pump;
        bool busy;

        /// <summary>Sends this player's choice to the session.</summary>
        public Action<PlayerAction> Send;
        /// <summary>The player chose Home on the result sheet.</summary>
        public Action GoHome;
        /// <summary>Editor testing aid: this seat is played through the same input paths a person uses (bid sheet, hand, Ask).</summary>
        public bool Scripted;

        // what this seat knows
        string[] names = { "You", "", "", "" };
        int[] faces = { -1, -1, -1, -1 };

        /// <summary>A table shared with friends on other phones: the result sheet waits for everyone to be ready.</summary>
        public bool Shared;
        /// <summary>Where "someone dropped out" and "someone is back" appear.</summary>
        public TableNotice Notice;
        int[] cardsLeft = new int[4];
        int bidder = -1, highBid, target, bidderTeam = -1, turnSeat = -1, roundNo = 1;
        int trumpSuit = -1;
        int contract, sitOut = -1;   // Game28.Core.Contract of this round, and in Thani the partner whose cards are out of play
        int[] tricks = new int[2];   // tricks won per real team
        bool secondDealt;            // the other four cards are dealt: from here the bidder's tag shows
        bool trumpRevealed, playing, resolving, myTurn;
        int decidedTeam = -1;     // the team already sure to win this round (real team 0 or 1), or -1
        int bidStage = 1;         // 1 = first call, 2 = overcall round
        bool choosingTrump;
        bool lookBeat, lookSkip;  // the pause after the deal, to look at your cards before the bidding opens
        Coroutine timerCo;            // the 30-second reminder
        bool reminderShown;
        Action<bool> reminderShow;
        string cuedTurn = "", remindedTurn = "", lastHint = "";   // the turns that already had their cue and their reminder, and the hint to put back
        int[] points = new int[2], matchPoints = new int[2];
        int gameTo = RuleSet.HouseGameTo;
        bool single; // Single Round: one deal, a win or a loss, no game points
        readonly List<Card> myHand = new List<Card>();
        readonly List<KeyValuePair<int, Card>> trick = new List<KeyValuePair<int, Card>>();
        HashSet<Card> legal = new HashSet<Card>();
        // A card you tapped on a shared table: it is already flying to the table while the host decides (the reply can take a second online).
        CardView pendingView;
        bool pendingLanded;
        Coroutine pendingFly;
        string myTurnKey = "";

        public TablePresenter(MonoBehaviour host, TableView table, BidSheet bidSheet, ResultSheet resultSheet, ArtLibrary art, int localSeat, bool auto)
        {
            this.host = host;
            this.table = table;
            this.bidSheet = bidSheet;
            this.resultSheet = resultSheet;
            this.art = art;
            local = localSeat;
            this.auto = auto;
            table.Hand.OnChosen = OnChosen;
            table.AskBtn.onClick.RemoveAllListeners();
            table.AskBtn.onClick.AddListener(() => { if (myTurn) SendAction(PlayerAction.Simple(Act.AskTrump)); });
            table.SkipBtn.onClick.RemoveAllListeners();
            table.SkipBtn.onClick.AddListener(() =>
            {
                if (!playing) return;
                // finish the round: no more cards are played by hand, the rest is played for you
                table.ShowSkip(false);
                table.AskBtn.gameObject.SetActive(false);
                table.Hand.SetLegal(null);
                table.SetHint("Finishing the round…");
                myTurn = false;
                SendAction(PlayerAction.Simple(Act.Skip));
            });
            pump = host.StartCoroutine(Pump());
        }

        public bool Idle => queue.Count == 0 && !busy;

        void SendAction(PlayerAction a)
        {
            StopTimer();
            Send?.Invoke(a);
        }

        // ------------------------------------------------------- your turn: the cue and the 30-second reminder

        /// <summary>How long a person thinks before the friendly reminder shows, and how long it stays. There is no time limit: nobody is ever played for.</summary>
        public static float ReminderAfterSeconds = 30f, ReminderShownSeconds = 4f;

        /// <summary>
        /// Your turn begins. The sound, the buzz, the glow and the "YOUR TURN" chip happen once per turn (<paramref name="key"/> names the turn, so asking for trump,
        /// a refresh or a re-sync of the same turn does not repeat them). Returns true when this turn is new.
        /// </summary>
        bool StartMyTurn(string key, bool glow, Action<bool> remind)
        {
            StopReminder();
            bool fresh = cuedTurn != key;
            cuedTurn = key;
            if (glow) table.Cue.Set(true, fresh);
            if (fresh) Fx.YourTurn();
            if (Shared && !auto && remindedTurn != key) timerCo = host.StartCoroutine(Remind(key, remind));
            return fresh;
        }

        /// <summary>After 30 seconds, once per turn: a soft line saying it is still your turn. Nothing is played, and no sound or buzz.</summary>
        IEnumerator Remind(string key, Action<bool> show)
        {
            float end = Time.unscaledTime + ReminderAfterSeconds;
            while (Time.unscaledTime < end) yield return null;
            remindedTurn = key;
            reminderShown = true;
            reminderShow = show;
            show(true);
            end = Time.unscaledTime + ReminderShownSeconds;
            while (Time.unscaledTime < end) yield return null;
            reminderShown = false;
            show(false);
            timerCo = null;
        }

        void StopReminder()
        {
            if (timerCo != null) host.StopCoroutine(timerCo);
            timerCo = null;
            if (reminderShown) { reminderShown = false; reminderShow?.Invoke(false); }
        }

        /// <summary>Your turn is over (or was never yours): the glow fades and the reminder is cancelled.</summary>
        void StopTimer()
        {
            StopReminder();
            table.Cue.Set(false);
        }

        /// <summary>The seat this phone plays.</summary>
        public int LocalSeat => local;

        /// <summary>A quick-chat phrase as a bubble beside the seat of whoever said it.</summary>
        public void ShowChat(int seat, string text)
        {
            if (seat < 0 || seat > 3 || string.IsNullOrEmpty(text)) return;
            table.Say(V(seat), text);
        }

        public int MatchYou => matchPoints[local & 1];
        public int MatchThem => matchPoints[1 - (local & 1)];
        public int GameTo => gameTo;
        public bool IsSingle => single;
        public int RoundNo => roundNo;
        /// <summary>How many deals this screen has shown (a phone that rejoined waits for its first one).</summary>
        public int DealsSeen { get; private set; }

        public void OnEvent(TableEvent e) => queue.Enqueue(e);

        public void Stop()
        {
            if (pump != null) host.StopCoroutine(pump);
            pump = null;
            table.SetDim(false);
            queue.Clear();
            busy = false;
            ClearTrick();
        }

        IEnumerator Pump()
        {
            while (true)
            {
                if (queue.Count == 0) { yield return null; continue; }
                busy = true;
                yield return Handle(queue.Dequeue());
                busy = false;
            }
        }

        // ------------------------------------------------------------------ seats as this phone sees them

        /// <summary>Where a seat sits on this screen: this player at the bottom (0), then east, north, west.</summary>
        int V(int seat) => (seat - local) & 3;
        /// <summary>A team as this phone sees it: 0 is this player's team.</summary>
        int Rel(int team) => team < 0 ? -1 : team ^ (local & 1);
        string Name(int seat) => seat == local ? "You" : names[seat];

        // ---------------------------------------------------------------------- events

        int lastDealNo;

        /// <summary>
        /// A deal's events arrive once and in order. A second RoundStart for the same deal would wipe the hand and deal it again, and an event
        /// from an earlier deal would draw over the current one, so both are refused (and logged) here instead of corrupting the screen.
        /// </summary>
        bool IsRepeat(TableEvent e)
        {
            if (e.dealNo <= 0) return false;    // a bare refusal carries no deal
            if (e.type == Ev.RoundStart)
            {
                if (e.dealNo == lastDealNo) { Debug.LogWarning("[table] deal " + e.dealNo + " was started twice: the second RoundStart was ignored"); return true; }
                lastDealNo = e.dealNo;
                return false;
            }
            if (lastDealNo > 0 && e.dealNo < lastDealNo) { Debug.LogWarning("[table] " + e.type + " from deal " + e.dealNo + " arrived during deal " + lastDealNo + ": ignored"); return true; }
            return false;
        }

        IEnumerator Handle(TableEvent e)
        {
            if (IsRepeat(e)) yield break;
            Take(e);
            switch (e.type)
            {
                case Ev.RoundStart: yield return RoundStart(e); break;
                case Ev.BidStart:
                    // the bid bar only opens on your own turn; what the others say shows on their avatars
                    table.ClearSeatBids();
                    bidStage = e.stage;
                    choosingTrump = false;
                    RefreshStatus();
                    bidSheet.Begin(BidInfo.From(e), names, local, e.roundNo);
                    if (e.stage == 2) table.Banner("Overcall round. Beat the bid with 22 to 27, or pass.", 2.4f);
                    break;
                case Ev.BidTurn: BidTurn(e); break;
                case Ev.BidMade:
                {
                    bool thani = e.amount == Round.ThaniCall;
                    if (e.amount <= 0) Fx.Pass(e.seat == local); else Fx.Bid(e.seat == local);
                    var made = BidInfo.From(e);
                    bidSheet.Update(made, -1);
                    RefreshBidBadges(made, -1);
                    if (e.amount > 0) ShowBidTile(); // the top bar follows the highest bid in both calls
                    break;
                }
                case Ev.SecondDeal: yield return SecondDeal(e); break;
                case Ev.TrumpCancelled: yield return TrumpCancelled(e); break;
                case Ev.TrumpChoice:
                    table.ClearSeatBids(); // the bidding is over
                    choosingTrump = true;
                    RefreshStatus();
                    if (e.seat == local && e.controlled && !auto)
                    {
                        var choices = CardCode.To(e.cards); // four cards after the first bid, all eight after an overcall
                        table.SetDim(true);
                        table.SetPillVisible(false);
                        bidSheet.Show();
                        table.Hand.Rt.gameObject.SetActive(false); // the cards are in the dock while you choose
                        Action<Card> pickTrump = c => SendAction(PlayerAction.Trump(c));
                        bidSheet.ShowTrump(e.highBid, choices, pickTrump);
                        StartMyTurn("k" + e.dealNo + ":" + e.highBid + ":" + e.contract, false, bidSheet.SetReminder);   // the sheet itself shows it is your turn: the sound and the buzz, no glow
                        if (Scripted) host.StartCoroutine(Later(0.6f, () => pickTrump(choices[rng.Next(choices.Count)])));
                    }
                    break;
                case Ev.Redeal:
                    table.ClearSeatBids();
                    table.SetDim(false);
                    table.SetPillVisible(true);
                    StopTimer();
                    table.Hand.Rt.gameObject.SetActive(true);
                    bidSheet.Hide();
                    Fx.Redeal();
                    yield return Tell("Redeal", "New deal", RedealReason((InvalidDeal)e.invalid) + "\nThe same dealer deals again.", null, 4.5f);
                    break;
                case Ev.PlayStart: yield return PlayStart(e); break;
                case Ev.TurnStart: TurnStart(e); break;
                case Ev.TrumpRevealed: yield return TrumpRevealed(e); break;
                case Ev.CardPlayed: yield return CardPlayed(e); break;
                case Ev.TrickWon: yield return TrickWon(e); break;
                case Ev.Say: table.Say(V(e.seat), e.text); break;
                case Ev.RoundEnd: RoundEnd(e); break;
                case Ev.Rejected:   // the session refused the move: choose again
                    if (pendingView != null) TakeBackCard(); else myTurn = true;
                    break;
                case Ev.ReadyState: if (Shared) resultSheet.SetReady(ReadySeats(e.readies)); break;
                case Ev.SeatChanged:
                    if (Notice != null && e.seat != local)
                    {
                        string who = names[e.seat];
                        Notice.Show(e.controlled
                            ? "<b><color=#" + ColorUtility.ToHtmlStringRGB(Themes.Current.Fg) + ">" + who + " is back.</color></b> " + who + " plays from this deal."
                            : "<b><color=#" + ColorUtility.ToHtmlStringRGB(Themes.Current.Fg) + ">" + who + " lost the connection.</color></b> The computer plays that seat until " + who + " joins again with the code.");
                    }
                    break;
            }
        }

        /// <summary>Keeps the shared facts every event carries.</summary>
        void Take(TableEvent e)
        {
            if (e.names != null && e.names.Length == 4) names = e.names;
            if (e.faces != null && e.faces.Length == 4) faces = e.faces;
            if (e.cardsLeft != null && e.cardsLeft.Length == 4) cardsLeft = e.cardsLeft;
            if (e.type != Ev.RoundEnd)
            {
                bidder = e.bidder;
                highBid = e.highBid;
                target = e.target;
                bidderTeam = e.bidderTeam;
                if (e.points != null && e.points.Length == 2) points = e.points;
            }
            if (e.names != null && e.names.Length == 4)
            {
                // events built by the session from the round (not a bare refusal) carry the contract and the tricks
                contract = e.contract;
                sitOut = e.sitOut;
                single = e.single;
                if (e.tricks != null && e.tricks.Length == 2) tricks = e.tricks;
            }
            if (e.matchPoints != null && e.matchPoints.Length == 2) matchPoints = e.matchPoints;
            if (e.gameTo > 0) gameTo = e.gameTo;
            roundNo = e.roundNo;
            decidedTeam = e.decidedTeam;
            RefreshSkip();
        }

        /// <summary>The skip button shows once the round is decided, won or lost (on a table with only you playing). The pill says which.</summary>
        void RefreshSkip()
        {
            bool decided = playing && !Shared && decidedTeam >= 0;
            if (decided) table.SetSkipLabel(decidedTeam == (local & 1));
            table.ShowSkip(decided);   // it pops in when it appears, then its outline pulses
        }

        IEnumerator RoundStart(TableEvent e)
        {
            DealsSeen++;
            resultSheet.Hide();
            playing = resolving = myTurn = false;
            trumpSuit = -1;
            trumpRevealed = false;
            secondDealt = false;
            contract = 0;
            sitOut = -1;
            tricks = new int[2];
            table.SetThani(null, 0);
            for (int v = 1; v < 4; v++) table.Seats[v].SetSitOut(false);
            trick.Clear();
            legal.Clear();
            ClearTrick();
            myHand.Clear();
            myHand.AddRange(CardCode.To(e.cards));

            table.ClearSeatBids();
            table.SetPillVisible(true);
            table.SetTeamLabels("You", "Them");
            table.SetBid(0, null);
            ShowMatchScore(e.warn0, e.warn1);
            bidStage = 1;
            choosingTrump = false;
            RefreshStatus();
            table.SetTurn(0, "Your hand");
            table.SetTrump(false, Suit.Spades);
            table.SetScore(0, 0, -1, 0);
            table.SetDealer(V(e.dealer));
            table.SetHint("Look at your first four cards, then bid.");
            table.AskBtn.gameObject.SetActive(false);
            for (int s = 0; s < 4; s++)
            {
                table.SetFace(V(s), faces[s] >= 0 ? LobbyKit.Face(faces[s]) : (Color?)null, LobbyKit.Initial(names[s]), s);
                table.Seats[V(s)].SetName(Name(s));
                table.Seats[V(s)].SetChip(false, Suit.Spades, false, false);
            }
            RefreshSeats(e.type);
            table.Hand.Clear();
            table.Hand.SetCards(myHand, true, true);

            Fx.Shuffle();
            Tw.Start(Fx.DealBurst(4, 0.55f));
            string warn = WarningBanner(e.warn0, e.warn1);
            if (warn != null) table.Banner(warn, 2.0f);
            table.Hand.Rt.gameObject.SetActive(true);

            // a pause to look at your four cards before the bidding opens
            table.SetHint((e.dealer == local ? "You deal" : names[e.dealer] + " deals") + ". Look at your cards, then bid.");
            yield return LookAtYourCards();
        }

        /// <summary>A pause to look at your cards: they lift and light up, and a tap on one ends the pause early.</summary>
        IEnumerator LookAtYourCards()
        {
            bool quick = auto || Scripted;
            yield return Tw.Wait(quick ? 0.3f : 0.8f);
            lookBeat = !quick;
            lookSkip = false;
            if (lookBeat) table.Hand.SetLegal(new HashSet<Card>(myHand));
            float held = 0f;
            while (lookBeat && held < 2.5f && !lookSkip) { held += Time.unscaledDeltaTime; yield return null; }
            lookBeat = false;
            table.Hand.SetLegal(null);
        }

        /// <summary>The other four cards are dealt. Your eight cards show (your face-down trump card marked), then the overcall round opens.</summary>
        IEnumerator SecondDeal(TableEvent e)
        {
            StopTimer();
            secondDealt = true;
            table.ClearSeatBids();
            bidSheet.Hide();
            table.SetDim(false);
            table.SetPillVisible(true);
            int holder = e.seat;
            trumpSuit = e.suit;
            var shown = trumpSuit >= 0 ? (Suit)trumpSuit : Suit.Spades;
            myHand.Clear();
            myHand.AddRange(CardCode.To(e.cards));
            ShowBidTile();
            table.SetTrump(false, shown);
            SetScore();
            table.Seats[V(holder)].SetChip(true, shown, false, holder == local);
            table.Hand.Rt.gameObject.SetActive(true);
            // your own face-down trump card stays in your hand, marked TRUMP; nobody else is ever sent it
            table.Hand.SetCards(myHand, true, true, e.hidden >= 0 ? CardCode.To(e.hidden) : (Card?)null);
            table.SetTurn(0, "Your hand");
            table.SetHint("Last four cards. Look at all eight, then overcall.");
            Tw.Start(Fx.DealBurst(4, 0f));
            table.Banner(names[holder] + " bid " + highBid + ". Trump is hidden.", 2.2f);
            RefreshSeats(e.type);
            yield return LookAtYourCards();
            table.SetHint(""); // the long hint would peek out from either side of the bid bar
        }

        /// <summary>An overcall or Thani cancelled the face-down trump: the chip leaves the table and the card goes back to its owner's hand.</summary>
        IEnumerator TrumpCancelled(TableEvent e)
        {
            int holder = e.seat;
            table.Seats[V(holder)].SetChip(false, Suit.Spades, false, false);
            if (holder == local && e.cards != null && e.cards.Length > 0)
            {
                myHand.Clear();
                myHand.AddRange(CardCode.To(e.cards));
                table.Hand.SetCards(myHand, true, false); // all eight in your hand again, none marked
            }
            trumpSuit = -1;
            ShowBidTile();
            RefreshSeats(e.type);
            bool thani = e.contract == (int)Contract.Thani;
            string caller = Name(bidder);
            string whose = holder == local ? "Your" : names[holder] + "'s";
            string back = holder == local ? "your" : "their";
            yield return Tell(thani ? "Single Hand" : "Overcall",
                thani ? caller + (bidder == local ? " call Single Hand" : " calls Single Hand") : caller + (bidder == local ? " overcall with " : " overcalls with ") + highBid,
                whose + " trump card goes back to " + back + " hand" + (thani ? ", and there is no trump." : "."), null, 4.5f);
        }

        /// <summary>The top bar's bid tile: the highest bid and who holds it, or THANI.</summary>
        void ShowBidTile()
        {
            if (bidder < 0) { table.SetBid(0, null); return; }
            bool thani = contract == (int)Contract.Thani;
            table.SetBid(highBid, names[bidder].ToUpperInvariant(), thani ? "SINGLE HAND" : "BID");
        }

        void BidTurn(TableEvent e)
        {
            StopTimer();
            var info0 = BidInfo.From(e);
            bidSheet.Update(info0, e.seat);
            bool mine = e.seat == local && e.controlled && !auto;
            RefreshBidBadges(info0, mine ? -1 : e.seat);
            if (mine)
            {
                Action<int> choose = a =>
                {
                    bidSheet.HideBidControls();
                    bidSheet.Hide(); // the bar is only there while it is your turn
                    table.SetPillVisible(true);
                    table.SetDim(false);
                    StopTimer();
                    SendAction(a == Round.ThaniCall ? PlayerAction.Thani() : PlayerAction.Bid(a));
                };
                table.SetDim(true);
                table.SetPillVisible(false); // the turn pill sits behind the bar; on a see-through bar its text would ghost through
                bidSheet.Show();
                bidSheet.ShowBidControls(choose);
                StartMyTurn("b" + e.dealNo + ":" + e.stage + ":" + e.seat, false, bidSheet.SetReminder);
                if (Scripted)
                {
                    var info = BidInfo.From(e);
                    int pick;
                    if (info.Stage == 2)
                        pick = info.CanThani && rng.NextDouble() < 0.2 ? Round.ThaniCall : info.CanBid && rng.NextDouble() < 0.4 ? info.MinimumBid : 0;
                    else pick = info.CanBid && (info.HighBid < 16 || !info.CanPass) ? info.MinimumBid : 0;
                    host.StartCoroutine(Later(0.6f, () => choose(pick)));
                }
            }
        }

        /// <summary>
        /// Every seat's answer so far, on its avatar: the bid (the highest in brass), Pass, or a pulsing "..." for the seat that is deciding.
        /// In the overcall round the Stage 1 winner shows what they held.
        /// </summary>
        void RefreshBidBadges(BidInfo info, int turnSeat)
        {
            bool stage2 = info.Stage == 2;
            int top = 0;
            for (int s = 0; s < 4; s++) top = Mathf.Max(top, info.BidOf(s));
            int firstWinner = -1;
            if (stage2) for (int s = 0; s < 4; s++) if (info.BidOf(s) == top && top > 0) firstWinner = s; // the Stage 1 winner (everyone has a Stage 2 turn now)
            for (int seat = 0; seat < 4; seat++)
            {
                int view = V(seat), b = info.BidOf(seat);
                if (stage2)
                {
                    int o = info.OvercallOf(seat);
                    if (o == Round.ThaniCall) table.SetSeatBid(view, BidBadge.Kind.Top, "Single Hand");
                    else if (o >= Round.OvercallFrom) table.SetSeatBid(view, info.HighBidder == seat ? BidBadge.Kind.Top : BidBadge.Kind.Bid, "Bid " + o);
                    else if (turnSeat == seat) table.SetSeatBid(view, BidBadge.Kind.Thinking, "...");
                    else if (seat == firstWinner) table.SetSeatBid(view, info.HighBidder == seat ? BidBadge.Kind.Top : BidBadge.Kind.Bid, "Held " + b);
                    else if (o == Round.PassBid) table.SetSeatBid(view, BidBadge.Kind.Pass, "Pass");
                    else table.ClearOneSeatBid(view);
                }
                else if (turnSeat == seat) table.SetSeatBid(view, BidBadge.Kind.Thinking, "..."); // each seat answers once: the seat deciding now shows "...", the others keep their answer
                else if (b == Round.PassBid) table.SetSeatBid(view, BidBadge.Kind.Pass, "Pass");
                else if (b > 0) table.SetSeatBid(view, b == top ? BidBadge.Kind.Top : BidBadge.Kind.Bid, "Bid " + b);
                else table.ClearOneSeatBid(view);
            }
        }

        IEnumerator PlayStart(TableEvent e)
        {
            pendingView = null;
            table.ClearSeatBids();
            table.SetDim(false);
            table.SetPillVisible(true);
            bidSheet.Hide();
            playing = true;
            secondDealt = true;
            bool thani = e.contract == (int)Contract.Thani;
            trumpSuit = e.suit;
            myHand.Clear();
            myHand.AddRange(CardCode.To(e.cards));
            var shown = trumpSuit >= 0 ? (Suit)trumpSuit : Suit.Spades;
            ShowBidTile();
            if (thani) table.SetNoTrump(); else table.SetTrump(false, shown);
            SetScore();
            for (int v = 0; v < 4; v++) table.Seats[v].SetChip(false, Suit.Spades, false, false);
            if (!thani) table.Seats[V(bidder)].SetChip(true, shown, false, bidder == local);
            table.Hand.Rt.gameObject.SetActive(true);
            bool iSitOut = thani && sitOut == local;
            if (thani && sitOut >= 0 && !iSitOut) table.Seats[V(sitOut)].SetSitOut(true);
            // your own face-down trump card stays in your hand, at the right end, marked TRUMP; nobody else is ever sent it.
            // The partner of a Thani caller has no cards in play: its hand is shown face down.
            table.Hand.SetCards(myHand, !iSitOut, false, e.hidden >= 0 ? CardCode.To(e.hidden) : (Card?)null);
            table.SetTurn(0, iSitOut ? "Sitting out" : "Round starts");
            table.SetHint(iSitOut ? "Your cards are out of play." : "");
            string line;
            if (thani)
            {
                int partnerSeat = Seat.Partner(bidder);
                string who = bidder == local ? "Your partner" : Name(partnerSeat);
                line = Name(bidder) + (bidder == local ? " call" : " calls") + " Single Hand: all 8 tricks, no trump. " + who + " must not win a trick.";
            }
            else if (contract == (int)Contract.Overcall)
                line = Name(bidder) + " overcalled to " + highBid + ". Trump is hidden.";
            else line = names[bidder] + " bid " + highBid + ". Trump is hidden.";
            table.Banner(line, 2.6f);
            RefreshSeats(e.type);
            yield return Tw.Wait(1.4f);
        }

        void TurnStart(TableEvent e)
        {
            turnSeat = e.seat;
            RefreshSeats(e.type);
            if (e.seat == local && e.controlled)
            {
                var moves = CardCode.To(e.cards);
                legal = new HashSet<Card>(moves);
                table.Hand.SetLegal(legal);
                UIKit.SetLabel(table.AskBtn, e.seat == bidder ? "Show trump" : "Ask for trump");   // the bidder opens their own trump
                table.AskBtn.gameObject.SetActive(e.canAsk);
                table.SetTurn(0, "Your turn");
                lastHint = HumanHint(moves, e.canAsk);
                table.SetHint(lastHint);
                myTurnKey = "t" + e.dealNo + ":" + e.turnId;
                bool fresh = StartMyTurn(myTurnKey, true, on =>
                {
                    if (on) table.SetHint("<color=#E2B65A><b>Still your turn.</b></color> Take your time.");
                    else if (myTurn) table.SetHint(lastHint);
                }); // once per turn, not again after asking for trump
                myTurn = true;
                if (Scripted) host.StartCoroutine(ScriptedTurn(moves, e.canAsk, fresh));
                return;
            }
            myTurn = false;
            StopTimer();
            table.Hand.SetLegal(null);
            table.AskBtn.gameObject.SetActive(false);
            table.SetTurn(V(e.seat), e.seat == local ? "Your turn" : names[e.seat] + " is thinking…");
            table.SetHint(contract == (int)Contract.Thani && sitOut == local ? "Your cards are out of play." : "");
        }

        /// <summary>The player picked a card in their hand.</summary>
        void OnChosen(CardView cv)
        {
            if (cv == null) return;
            if (lookBeat)
            {
                lookSkip = true; // a tap on your cards ends the pause
                cv.MoveLocal(cv.HomePos, cv.HomeRot, cv.HomeScale, 0.2f);
                return;
            }
            if (cv.Marked && !(myTurn && legal.Contains(cv.Card)))
            {
                table.Banner("This is your trump card. It stays aside until the trump is shown, or it is your last card.", 2.6f);
                return;
            }
            if (myTurn && legal.Contains(cv.Card))
            {
                myTurn = false;
                table.AskBtn.gameObject.SetActive(false);
                table.SetHint("");
                table.Hand.SetLegal(null);
                SendAction(PlayerAction.Play(cv.Card));
                if (Shared && !cv.Marked) pendingFly = host.StartCoroutine(FlyAhead(cv));
                return;
            }
            Fx.Refused();
            cv.MoveLocal(cv.HomePos, cv.HomeRot, cv.HomeScale, 0.2f); // refused: it snaps back (the hint says why)
        }

        string HumanHint(List<Card> moves, bool canAsk)
        {
            const string on = "<color=#E2B65A>";
            if (myHand.Count == 0) return on + "<b>Your last card</b></color> is your trump.";
            if (trick.Count == 0)
            {
                bool trumpBarred = !trumpRevealed && bidder == local && moves.Count < myHand.Count;
                return trumpBarred
                    ? on + "<b>Your lead.</b></color> Lead any suit but trump."
                    : on + "<b>Your lead.</b></color> Play any card.";
            }
            var leadSuit = trick[0].Value.Suit;
            string lead = leadSuit.ToString();
            if (canAsk) return "No " + lead + ". " + on + "<b>Discard, or " + (bidder == local ? "show." : "ask.") + "</b></color>";   // the chip beside it says what to ask for, and keeps this short enough for the pill
            if (moves.All(c => c.Suit == leadSuit)) return on + "<b>Follow " + lead + ".</b></color> You must play that suit.";
            if (trumpRevealed && moves.All(c => (int)c.Suit == trumpSuit) && moves.Count < myHand.Count)
                return "Trump is " + (Suit)trumpSuit + ". " + on + "<b>You must play one.</b></color>";
            if (!trumpRevealed) return "No " + lead + " left. " + on + "<b>Discard a card.</b></color>";
            return "No " + lead + " left. " + on + "<b>Play a card.</b></color>";
        }

        IEnumerator TrumpRevealed(TableEvent e)
        {
            trumpSuit = e.suit;
            trumpRevealed = true;
            var suit = (Suit)e.suit;
            var card = e.trumpCard >= 0 ? CardCode.To(e.trumpCard) : new Card(suit, Rank.Jack); // the session always sends the card; the Jack is only a safe default
            Fx.TrumpReveal(e.seat == local);
            table.Seats[V(bidder)].FlipChip(card);
            table.SetTrump(true, suit, card);
            string which = CardName(card);
            if (e.byPlay)
            {
                yield return Tell("Trump played", Name(e.seat) + (e.seat == local ? " play the trump" : " plays the trump"),
                    "The face-down trump was the last card.\nThe trump is " + which + ".", card, 4f);
                yield break;
            }
            if (bidder == local && e.cards != null && e.cards.Length > 0)
            {
                myHand.Clear();
                myHand.AddRange(CardCode.To(e.cards));
                table.Hand.SetCards(myHand, true, false); // the face-down card returns to your hand
            }
            if (e.seat == bidder) yield return Tell("Trump shown", Name(e.seat) + (e.seat == local ? " show the trump" : " shows the trump"), "The trump is " + which + ".", card, 4f);
            else yield return Tell("Trump asked", Name(e.seat) + " asked for trump", "The trump is " + which + ".", card, 4f);
        }

        /// <summary>Tells the player what happened in a dialog that waits for them (a short banner if the dialog is not built).</summary>
        IEnumerator Tell(string eyebrow, string title, string message, Card? card, float seconds)
        {
            var sheet = EventSheet.Current;
            if (sheet == null)
            {
                table.Banner(title + ". " + message.Replace("\n", " "), seconds);
                yield return Tw.Wait(Mathf.Min(seconds, 2.5f));
                yield break;
            }
            yield return sheet.Tell(eyebrow, title, message, card, seconds, auto || Scripted);
        }

        /// <summary>"Jack of Hearts": a card in words, for the banners.</summary>
        static string CardName(Card c) => c.Rank + " of " + c.Suit;

        /// <summary>
        /// On a shared table the host decides every move, and over the internet its reply takes a moment. A dragged card is already on the table by
        /// then; a tapped one would sit in the hand until the reply came. So a tapped card starts its flight at once, and the host's answer only
        /// confirms it (<see cref="CardPlayed"/>) or sends it back (<see cref="Ev.Rejected"/>). The rules are still decided only by the host.
        /// </summary>
        IEnumerator FlyAhead(CardView cv)
        {
            pendingView = cv;
            pendingLanded = false;
            cv.SetMode(CardView.State.Normal);
            cv.Rt.SetParent(table.Overlay, true);   // above the hand, like every card on its way to the table
            var slot = table.Slots[V(local)];
            yield return cv.Fly(slot.position, slot.eulerAngles.z, TableView.TrickScale, 0.3f);
            pendingLanded = true;
            Fx.CardLand(true);
        }

        /// <summary>The host refused the card that was flying ahead: it goes back to the hand and the turn is yours again.</summary>
        void TakeBackCard()
        {
            var cv = pendingView;
            if (pendingFly != null) host.StopCoroutine(pendingFly);
            pendingFly = null;
            pendingView = null;
            if (cv != null)
            {
                cv.Rt.SetParent(table.Hand.Rt, true);
                cv.MoveLocal(cv.HomePos, cv.HomeRot, cv.HomeScale, 0.2f);
            }
            myTurn = true;
            table.Hand.SetLegal(legal);
            table.SetHint(lastHint);
            table.Cue.Set(true, false);
        }

        /// <summary>A different card was played for you than the one that flew ahead (for example by Skip): that card goes back to the hand unnoticed.</summary>
        void TakeBackCardQuietly()
        {
            var cv = pendingView;
            if (pendingFly != null) host.StopCoroutine(pendingFly);
            pendingFly = null;
            pendingView = null;
            if (cv == null) return;
            cv.Rt.SetParent(table.Hand.Rt, true);
            cv.MoveLocal(cv.HomePos, cv.HomeRot, cv.HomeScale, 0.01f);
        }

        IEnumerator CardPlayed(TableEvent e)
        {
            var card = CardCode.To(e.card);
            int seat = e.seat;
            trick.Add(new KeyValuePair<int, Card>(seat, card));
            CardView cv = null;
            if (seat == local && pendingView != null && pendingView.Card == card)
            {
                // the card you tapped has been flying since you tapped: the host's reply confirms it
                cv = pendingView;
                pendingView = null;
                pendingFly = null;
                myTurn = false;
                myHand.Remove(card);
                table.AskBtn.gameObject.SetActive(false);
                table.SetHint("");
                table.Hand.SetLegal(null);
                table.Hand.Release(cv);
                cv.OnChosen = null;
                trickViews.Add(cv);
                while (!pendingLanded && cv != null) yield return null;
                RefreshSeats(e.type);
                yield break;
            }
            if (seat == local)
            {
                if (pendingView != null) TakeBackCardQuietly();
                myTurn = false;
                myHand.Remove(card);
                table.AskBtn.gameObject.SetActive(false);
                table.SetHint("");
                table.Hand.SetLegal(null);
                cv = table.Hand.Find(card);
                if (cv != null && cv.Marked) cv.SetMarked(false); // the face-down trump turns over as it is played
            }
            if (cv == null)
            {
                cv = CardView.Create(table.Overlay, art, card, true);
                cv.Rt.position = table.Seats[V(seat)].AvatarRt.position;
                cv.Rt.localScale = Vector3.one * 0.35f;
                cv.Group.alpha = 0f;
                var fade = cv;
                Tw.Start(Tw.Run(0.18f, k => { if (fade != null) fade.Group.alpha = k; }));
            }
            else
            {
                table.Hand.Release(cv);
                cv.SetMode(CardView.State.Normal);
                cv.Rt.SetParent(table.Overlay, true);
            }
            cv.OnChosen = null;
            trickViews.Add(cv);
            var slot = table.Slots[V(seat)];
            if (seat != local) Fx.CardFlick(0.35f); // another player's card leaves their hand
            yield return cv.Fly(slot.position, slot.eulerAngles.z, TableView.TrickScale, 0.38f);
            Fx.CardLand(seat == local); // the slap lands with the card
            RefreshSeats(e.type);
        }

        IEnumerator TrickWon(TableEvent e)
        {
            resolving = true;
            table.SetHint("");
            RefreshSeats(e.type);
            int ws = e.winner;
            Card wc = trick.First(p => p.Key == ws).Value;
            foreach (var cv in trickViews) if (cv != null && cv.Card == wc) cv.SetWinner(true);
            yield return Tw.Wait(0.3f); // let the last card's slap land before the win or lose sound
            Fx.TrickWon(Rel(ws & 1) == 0);
            yield return Tw.Wait(0.7f);

            Fx.TrickSweep();
            Vector3 dest = table.Seats[V(ws)].AvatarRt.position;
            foreach (var cv in trickViews)
            {
                if (cv == null) continue;
                cv.SetWinner(false);
                cv.Fly(dest, 0f, 0.3f, 0.5f, Tw.InCubic);
                cv.FadeOut(0.5f);
            }
            table.Seats[V(ws)].Pop("+" + e.amount, Theme.Team(Rel(ws & 1)));
            SetScore();
            yield return Tw.Wait(0.6f);
            ClearTrick();
            trick.Clear();
            resolving = false;
        }

        void RoundEnd(TableEvent e)
        {
            int my = local & 1, their = 1 - my;
            playing = false;
            RefreshSkip();
            if (single) table.SetStatus("SINGLE ROUND", "Finished");
            if (e.skipped)
            {
                // the rest of the round was played for you at once: clear the table of what is left
                ClearTrick();
                trick.Clear();
                resolving = false;
                myTurn = false;
                StopTimer();
                myHand.Clear();
                table.Hand.Clear();
                table.AskBtn.gameObject.SetActive(false);
                table.SetHint("");
            }
            RefreshSeats(e.type);
            ShowMatchScore(e.warn0, e.warn1);
            int bt = Rel(e.bidderTeam);
            bool made = e.bidMade;
            string who = Name(e.seat);
            bool thani = e.contract == (int)Contract.Thani, overcall = e.contract == (int)Contract.Overcall;
            // what was played: a bid, an overcall (with its amount) or Thani
            string kind = thani ? "Single Hand" : overcall ? "Overcall " + e.highBid : "Bid";
            string headline = bt == 0 ? kind + (made ? " made" : " failed")
                : names[e.seat] + "'s team " + (made ? "made " + (thani ? "Single Hand" : e.target.ToString()) : "fell short");
            bool good = (made && bt == 0) || (!made && bt == 1);
            if (e.single)
            {
                // one deal decides it: the team that made its call wins, otherwise the other team does
                good = Rel(e.winnerTeam) == 0;
                headline = good ? "You won" : "You lost";
            }
            else if (e.matchOver)
            {
                good = Rel(e.winnerTeam) == 0;
                headline = good ? "You win the match" : "They win the match";
            }
            string fg = ColorUtility.ToHtmlStringRGB(Themes.Current.Fg);
            string B(string t) => "<b><color=#" + fg + ">" + t + "</color></b>";
            string fact, eyebrow;
            if (e.single)
            {
                string call = thani ? "Single Hand" : (overcall ? "Overcall " : "Bid ") + e.highBid;
                string by = bt == 0 ? "your team" : names[e.seat] + "'s team";
                fact = call + " by " + by + (made ? " · made" : " · missed");
                eyebrow = "Single Round" + (e.skipped ? " · finished early" : thani ? (made ? " · all 8 tricks won" : " · a trick was lost") : "");
            }
            else
            {
                // a missed bid gives the points to the other team, never takes them away
                fact = "Game points: " + B("+" + e.awarded) + (Rel(e.scoringTeam) == 0 ? " for your team" : " for them") +
                       " · match " + B(e.matchPoints[my] + " – " + e.matchPoints[their]) + " of " + e.gameTo;
                // roundNo already counts the next deal; a Thani round says how it ended (the fact line has no room for it)
                eyebrow = e.matchOver ? "Match over"
                    : "Round " + Mathf.Max(1, e.roundNo - 1) + (e.skipped ? " · finished early" : thani ? (made ? " · all 8 tricks won" : " · a trick was lost") : " complete");
            }
            Fx.RoundEnd(good);
            if ((e.single || e.matchOver) && !Shared && !auto && !Scripted) Difficulty.Record(Difficulty.Level, good); // for the level suggestion on the next Play
            if (Scripted) Debug.Log("[Game28] scripted round over: " + headline + ", refused cards so far " + ScriptedRefusals);
            resultSheet.Show(new[] { e.points[my], e.points[their] }, good, eyebrow, headline, fact, e.matchOver, e.single,
                Shared ? new List<ResultSheet.ReadySeat>() : null,
                () => { if (!Shared) resultSheet.Hide(); SendAction(PlayerAction.Simple(Act.Ready)); }, () => GoHome?.Invoke(),
                e.single ? null : "+" + e.awarded, Rel(e.scoringTeam) == 0);
            if (auto || Scripted) host.StartCoroutine(AutoNext());
        }

        /// <summary>The people at the table (computer seats left out) and whether each is ready for the next deal.</summary>
        List<ResultSheet.ReadySeat> ReadySeats(int[] readies)
        {
            var list = new List<ResultSheet.ReadySeat>();
            if (readies == null || readies.Length != 4) return list;
            for (int k = 0; k < 4; k++)
            {
                int s = (local + k) & 3; // you first, then round the table
                if (readies[s] < 0) continue;
                list.Add(new ResultSheet.ReadySeat { Name = names[s], Face = Mathf.Max(0, faces[s]), Ready = readies[s] == 1, Me = s == local });
            }
            return list;
        }

        static IEnumerator Later(float seconds, Action a)
        {
            yield return Tw.Wait(seconds);
            a();
        }

        /// <summary>Scripted play: sometimes asks for trump, tries an illegal card first (it must snap back), then plays.</summary>
        IEnumerator ScriptedTurn(List<Card> moves, bool canAsk, bool fresh)
        {
            yield return Tw.Wait(0.5f);
            if (canAsk && fresh && rng.NextDouble() < 0.5) { table.AskBtn.onClick.Invoke(); yield break; }
            var wrong = table.Hand.Cards.FirstOrDefault(c => c != null && !legal.Contains(c.Card));
            if (wrong != null) { OnChosen(wrong); ScriptedRefusals++; yield return Tw.Wait(0.3f); }
            var cv = table.Hand.Find(moves[rng.Next(moves.Count)]);
            if (cv == null) { Debug.LogError("[Game28] scripted: legal card not in the hand view"); yield break; }
            OnChosen(cv);
        }

        public int ScriptedRefusals;

        IEnumerator AutoNext()
        {
            yield return Tw.Wait(4f);
            SendAction(PlayerAction.Simple(Act.Ready));
        }

        // ---------------------------------------------------------------------- helpers

        void RefreshSeats(Ev type)
        {
            bool afterBidding = playing || secondDealt || type == Ev.RoundEnd;
            bool thani = contract == (int)Contract.Thani;
            for (int s = 0; s < 4; s++)
            {
                var seat = table.Seats[V(s)];
                seat.SetCount(cardsLeft[s]);
                seat.SetActive(playing && !resolving && turnSeat == s);
                if (thani && s == sitOut) seat.SetRole("Sitting out", true);
                else if (bidder == s && afterBidding) seat.SetRole(thani ? "Single Hand" : "Bid " + highBid, true);
                else seat.SetRole("", false);
            }
        }

        void SetScore()
        {
            int my = local & 1;
            bool thani = contract == (int)Contract.Thani && bidder >= 0;
            // a Thani round is counted in tricks (all 8 or nothing), so the left panel shows those
            if (thani) table.SetThani(Name(bidder), tricks[bidder & 1], bidder == local);
            else table.SetThani(null, 0);
            table.SetScore(points[my], points[1 - my], Rel(bidderTeam), target);
            RefreshStatus();
        }

        /// <summary>The top bar's right tile in a Single Round: the stage while bidding, then the trick count while playing.</summary>
        void RefreshStatus()
        {
            if (!single) { table.SetStatus(null, null); return; }
            string C(int team, string s) => "<color=#" + ColorUtility.ToHtmlStringRGB(Theme.Team(team)) + ">" + s + "</color>";
            if (playing)
            {
                int my = local & 1;
                if (contract == (int)Contract.Thani && bidder >= 0)
                    table.SetStatus("SINGLE HAND · " + (bidder == local ? "YOU" : Name(bidder).ToUpperInvariant()), tricks[bidder & 1] + " of 8 tricks");
                else
                    table.SetStatus("TRICK<space=0.6em>" + Mathf.Min(8, tricks[0] + tricks[1] + 1) + "/8", C(0, "You " + tricks[my]) + "  ·  " + C(1, "Them " + tricks[1 - my]));
            }
            else table.SetStatus("SINGLE ROUND", choosingTrump ? "Choosing trump" : bidStage == 2 ? "Overcall" : "Bidding");
        }

        /// <summary>The match tally in the top bar, with the warning for a team within two points of the target.</summary>
        void ShowMatchScore(int warnA, int warnB)
        {
            table.SetMatchVisible(!single); // a Single Round has no game points to show
            int my = local & 1;
            int a = my == 0 ? warnA : warnB, b = my == 0 ? warnB : warnA;
            // when both are close, warn about the team that is closer; on a tie it is yours
            int team = a > 0 && (b == 0 || a <= b) ? 0 : (b > 0 ? 1 : -1);
            table.SetMatch(matchPoints[my], matchPoints[1 - my], gameTo, team, team == 0 ? a : b);
        }

        /// <summary>A banner at the start of a deal when a team is one or two points from winning the match.</summary>
        string WarningBanner(int warnA, int warnB)
        {
            int my = local & 1;
            int a = my == 0 ? warnA : warnB, b = my == 0 ? warnB : warnA;
            if (a == 0 && b == 0) return null;
            string P(int n) => n + (n == 1 ? " point" : " points");
            if (a > 0 && b > 0) return "Match point for both. You need " + P(a) + ", they need " + P(b) + ".";
            return a > 0 ? "You are " + P(a) + " from winning the match." : "They are " + P(b) + " from winning the match.";
        }

        static string RedealReason(InvalidDeal why)
        {
            switch (why)
            {
                case InvalidDeal.FourJacks: return "A player holds all four Jacks.";
                case InvalidDeal.ZeroPointHand: return "A player has no points in their eight cards.";
                default: return "The bidding team holds all eight trumps.";
            }
        }

        void ClearTrick()
        {
            foreach (var cv in trickViews) if (cv != null) UnityEngine.Object.Destroy(cv.gameObject);
            trickViews.Clear();
        }
    }
}
