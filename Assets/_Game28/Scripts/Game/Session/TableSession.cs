using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game28.Core;

namespace Game28.Game
{
    /// <summary>
    /// The one real game: deal, bid, hidden trump, eight tricks, result, match. It owns the Round and the Match, plays the computer seats and
    /// waits for the human seats' actions (from this phone or, later, from other phones). It never draws anything: it tells every
    /// listener what happened, each from its own seat, so nobody receives cards they should not see.
    /// </summary>
    public sealed class TableSession
    {
        public enum SeatKind { Human, Bot }

        readonly SeatKind[] kinds;
        readonly string[] names;
        readonly Func<RuleSet> rulesSource;
        readonly System.Random rng;
        readonly SimpleBot[] bots = new SimpleBot[4];
        readonly Queue<PlayerAction>[] inbox = { new Queue<PlayerAction>(), new Queue<PlayerAction>(), new Queue<PlayerAction>(), new Queue<PlayerAction>() };
        readonly List<KeyValuePair<int, ITableListener>> listeners = new List<KeyValuePair<int, ITableListener>>();

        RuleSet rules;
        int dealer = -1; // the seat that deals; -1 until the first deal (see ChooseDealer)
        bool redealSameDealer;
        int turnId;
        bool skipRound;

        /// <summary>Seconds a person has to choose on their turn before the computer picks a safe move for them. 0 turns the timer off.</summary>
        public float TurnSeconds;

        /// <summary>
        /// After a round, the seconds the table waits for every person to be ready. Then it goes on: a person who has not tapped Ready is counted
        /// as ready, keeps their seat, and their turns are made for them by the turn timer until they act. 0 waits for ever (playing alone).
        /// </summary>
        public float ReadySeconds;

        /// <summary>Seconds on a clock the tests can replace; the ready deadline is measured with it.</summary>
        public Func<double> Seconds = () => System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;

        /// <summary>Pause between moves. Unity time by default; tests pass one that does not wait.</summary>
        public Func<float, IEnumerator> Wait = s => Tw.Wait(s);

        public Round Round { get; private set; }
        /// <summary>This deal's four hands. Only the host has them; tests use them to check that no seat is told another seat's cards.</summary>
        public Card[][] Dealt { get; private set; }
        public Match Match { get; private set; }
        /// <summary>The seat that dealt the deal being played (or last dealt).</summary>
        public int Dealer => dealer;

        /// <summary>Called at the start of every deal, the quiet moment when a table can be saved (see <see cref="HostSnapshot"/>).</summary>
        public Action Checkpoint;

        int[] restore; // rounds played, points of team 0, points of team 1, dealer, game number: a table opened again after its host phone stopped

        /// <summary>Starts the match from a saved score instead of from nothing; the deal that was being played is dealt again by the same dealer. Call before Run.</summary>
        public void Restore(int dealerSeat, int roundsPlayed, int team0, int team1, int matchNo = 1) => restore = new[] { roundsPlayed, team0, team1, dealerSeat, Math.Max(1, matchNo) };

        /// <summary>The number of the game being played at this table: 1 for the first, and one more each time a game ends and the table goes on with the next.</summary>
        public int MatchNo { get; private set; } = 1;

        /// <summary>Called once a round has been scored, with the number of the game it belongs to (the hook the online entry is settled by).</summary>
        public Action<int> RoundFinished;

        public enum Gate { Go, Wait, Close }

        /// <summary>
        /// Asked before every game after the first (never before a game that is being opened again after a restart), with that game's number.
        /// Wait: the table holds and asks again next frame. Go: deal. Close: the table ends here.
        /// </summary>
        public Func<int, Gate> NextGameGate;

        /// <summary>Seats whose person let the ready time run out after the last round instead of tapping Ready.</summary>
        public readonly bool[] ReadyTimedOut = new bool[4];

        readonly int[] faces;
        readonly List<KeyValuePair<int, ITableListener>> rejoining = new List<KeyValuePair<int, ITableListener>>();

        /// <summary>The computer level for opponents. A computer partner of a person plays at least Intermediate (see <see cref="BotProfile.PartnerLevel"/>).</summary>
        public BotLevel Level { get; }
        readonly int[] botSeeds = new int[4];

        public TableSession(SeatKind[] seatKinds, string[] seatNames, Func<RuleSet> rules, int seed, int[] seatFaces = null, BotLevel level = BotLevel.Intermediate)
        {
            Level = level;
            kinds = (SeatKind[])seatKinds.Clone();
            names = (string[])seatNames.Clone();
            faces = seatFaces != null ? (int[])seatFaces.Clone() : new[] { -1, -1, -1, -1 };
            rulesSource = rules;
            rng = new System.Random(seed);
            for (int i = 0; i < 4; i++) botSeeds[i] = rng.Next();
            RefreshBots();
        }

        /// <summary>
        /// A computer seat plays the chosen level, except that the partner of a person plays at least Intermediate. Called again when a seat
        /// changes hands, since that changes who is whose partner.
        /// </summary>
        void RefreshBots()
        {
            for (int i = 0; i < 4; i++)
            {
                var lvl = Human(Seat.Partner(i)) ? BotProfile.PartnerLevel(Level) : Level;
                if (bots[i] == null || bots[i].Profile.Level != lvl) bots[i] = new SimpleBot(new System.Random(botSeeds[i]), lvl);
            }
        }

        /// <summary>Tells a seat's screen about the table. The same screen is only ever added once, since a second subscription would deliver every event twice.</summary>
        public void AddListener(int seat, ITableListener l)
        {
            if (listeners.Any(p => p.Value == l))
            {
                Log("listener added twice for seat " + seat + ": ignored");
                return;
            }
            listeners.Add(new KeyValuePair<int, ITableListener>(seat, l));
        }

        static int sessionCount;
        /// <summary>Names this session in the diagnostics, so a deal or a bid done twice shows up as two lines with the same ids.</summary>
        public readonly int Id = ++sessionCount;
        int dealNo;

        /// <summary>Diagnostics: when on, the deal, the bids, the second deal, redeals and round ends are logged with the session, deal and round numbers.</summary>
        public static bool Trace;

        void Log(string what)
        {
            if (Trace) UnityEngine.Debug.Log("[table " + Id + " deal " + dealNo + " round " + (Match != null ? Match.RoundsPlayed + 1 : 0) + "] " + what);
        }
        public void RemoveListener(ITableListener l) => listeners.RemoveAll(p => p.Value == l);

        /// <summary>A player's choice. It is checked against the rules when the session gets to it; an illegal one is refused.</summary>
        public void Submit(int seat, PlayerAction a)
        {
            if (seat >= 0 && seat < 4 && a != null) inbox[seat].Enqueue(a);
        }

        /// <summary>Makes a seat a computer player (someone left) or gives it back to a person, and tells the table.</summary>
        public void SetKind(int seat, SeatKind kind)
        {
            if (kinds[seat] == kind) return;
            kinds[seat] = kind;
            RefreshBots();
            if (Match == null) return;
            Emit(k => { var e = Base(Ev.SeatChanged, seat); e.controlled = kind == SeatKind.Human; e.text = names[seat]; return e; });
        }

        /// <summary>
        /// A person who dropped out is back. They take their seat again from the next deal (a deal in progress is finished by the
        /// computer), and from then on they get the table's events.
        /// </summary>
        public void Rejoin(int seat, ITableListener listener)
        {
            rejoining.RemoveAll(p => p.Key == seat);
            rejoining.Add(new KeyValuePair<int, ITableListener>(seat, listener));
        }

        bool Human(int seat) => kinds[seat] == SeatKind.Human;

        /// <summary>
        /// The deal passes one seat each deal, after a random first dealer, so every seat opens the bidding equally often (a fixed dealer
        /// made one side always open with the forced first bid, which cost it about four points of win rate against equal players).
        /// A cancelled deal is dealt again by the same dealer. Dealing is automatic, so it is only a label for who bids first.
        /// </summary>
        int ChooseDealer()
        {
            if (dealer < 0) return rng.Next(4);
            return redealSameDealer ? dealer : (dealer + 1) & 3;
        }

        /// <summary>
        /// A person may skip to the result once the round is decided, whether their team is sure to win it or sure to lose it (the bid can no
        /// longer be made): the result cannot change, so there is nothing left to play for. Only when one person plays: skipping ends the round
        /// for everyone, so a shared table does not offer it.
        /// </summary>
        bool CanSkip(int seat) => kinds.Count(k => k == SeatKind.Human) == 1 && Human(seat) && Round != null && Round.DecidedTeam >= 0;

        /// <summary>Takes a skip request from a person who has just asked for it (a computer is playing, so nobody is waiting on them).</summary>
        bool TrySkip()
        {
            for (int s = 0; s < 4; s++)
            {
                if (!Human(s)) continue;
                var q = inbox[s];
                for (int n = q.Count; n > 0; n--)
                {
                    var a = q.Dequeue();
                    if (a.type == Act.Skip && CanSkip(s)) skipRound = true;
                    else q.Enqueue(a);
                }
            }
            return skipRound;
        }

        /// <summary>Plays the rest of the round at once with the computer players' choices, without waits or events.</summary>
        void FinishQuickly()
        {
            var r = Round;
            for (int guard = 0; r.Phase == RoundPhase.Playing && guard < 64; guard++)
            {
                int s = r.TurnSeat;
                if (r.CanAskTrump(s) && bots[s].ShouldAskTrump(r, s)) r.TryAskTrump(s);
                r.TryPlay(s, bots[s].ChooseCard(r, s, r.GetLegalMoves(s).Cards), out _);
            }
        }

        public IEnumerator Run()
        {
            rules = rulesSource();
            Match = new Match(rules);
            if (restore != null)
            {
                Match.Restore(restore[0], restore[1], restore[2]);
                dealer = restore[3];
                MatchNo = restore[4];
                redealSameDealer = true;
                restore = null;
            }
            while (true)
            {
                yield return PlayRound();
                if (!Match.IsOver) continue;
                MatchNo++;
                Match = new Match(rules);
                if (NextGameGate == null) continue;
                Gate g;
                while ((g = NextGameGate(MatchNo)) == Gate.Wait) yield return null;
                if (g == Gate.Close) yield break;
            }
        }

        // ------------------------------------------------------------------ telling the listeners

        void Emit(Func<int, TableEvent> make)
        {
            foreach (var p in listeners.ToArray())
            {
                var e = make(p.Key);
                if (e != null) p.Value.OnEvent(e);
            }
        }

        void Emit(TableEvent shared) => Emit(_ => shared.Clone());

        IEnumerator Settle()
        {
            while (listeners.Any(p => !p.Value.Idle)) yield return null;
        }

        TableEvent Base(Ev type, int seat = -1)
        {
            var r = Round;
            var e = new TableEvent { type = type, seat = seat, dealNo = dealNo, names = (string[])names.Clone(), faces = (int[])faces.Clone(), dealer = dealer, roundNo = Match.RoundsPlayed + 1, single = Match.Rules.IsSingle };
            if (r == null) return e;
            e.cardsLeft = new int[4];
            for (int i = 0; i < 4; i++) e.cardsLeft[i] = r.CardsLeft(i);
            e.bidder = r.HighBidder;
            e.highBid = r.HighBid;
            e.target = r.Target;
            e.bidderTeam = r.BidderTeam;
            e.points = new[] { r.Points[0], r.Points[1] };
            e.tricks = new[] { r.TricksWon[0], r.TricksWon[1] };
            e.matchPoints = new[] { Match.GamePoints[0], Match.GamePoints[1] };
            e.gameTo = rules.GameTo;
            e.warn0 = Match.Warning(0);
            e.warn1 = Match.Warning(1);
            e.decidedTeam = r.DecidedTeam;
            e.bidOrder = r.BidOrder.ToArray();
            e.bids = new int[4];
            for (int i = 0; i < 4; i++) e.bids[i] = r.BidOf(i);
            e.minimumBid = r.MinimumBid;
            e.minBidRule = r.Rules.MinBid;
            e.stage = r.OvercallOrder.Count > 0 ? 2 : 1; // the overcall round opens when the other four cards are dealt
            e.ocOrder = r.OvercallOrder.ToArray();
            e.overcalls = new int[4];
            for (int i = 0; i < 4; i++) e.overcalls[i] = r.OvercallOf(i);
            e.contract = (int)r.Contract;
            e.sitOut = r.SitOutSeat;
            return e;
        }

        /// <summary>Takes the next action of a human seat that the check accepts. Refused actions are reported to that seat.</summary>
        IEnumerator Await(int seat, Func<PlayerAction, bool> accept, Action<PlayerAction> taken, Func<PlayerAction> onTimeout = null)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (true)
            {
                while (inbox[seat].Count == 0)
                {
                    if (!Human(seat)) yield break; // the player left; the computer takes over from here
                    if (onTimeout != null && TurnSeconds > 0f && clock.Elapsed.TotalSeconds >= TurnSeconds)
                    {
                        var safe = onTimeout(); // too slow: the safe move is made for them
                        if (safe != null && accept(safe)) { taken(safe); yield break; }
                        clock.Restart();
                    }
                    yield return null;
                }
                var a = inbox[seat].Dequeue();
                if (accept(a)) { taken(a); yield break; }
                int s = seat;
                Emit(k => k == s ? new TableEvent { type = Ev.Rejected, seat = s, text = a.type.ToString() } : null);
            }
        }

        // ---------------------------------------------------------------------- a round

        IEnumerator PlayRound()
        {
            foreach (var p in rejoining)
            {
                RemoveListener(p.Value);
                AddListener(p.Key, p.Value);
                SetKind(p.Key, SeatKind.Human);
            }
            rejoining.Clear();
            dealNo++;
            dealer = ChooseDealer(); // rotates every deal so each seat opens equally often
            Log("deal " + (redealSameDealer ? "again by the same dealer " : "by dealer ") + dealer);
            redealSameDealer = false;
            try { Checkpoint?.Invoke(); } catch (Exception e) { UnityEngine.Debug.LogWarning("[Game28] checkpoint failed: " + e.Message); }
            rules = rulesSource();
            Dealt = Deck.Deal(rng);
            Round = new Round(rules, dealer, Dealt);
            var r = Round;
            for (int i = 0; i < 4; i++) inbox[i].Clear();
            skipRound = false;

            Emit(k => { var e = Base(Ev.RoundStart); e.cards = CardCode.Of(r.FirstFour(k)); return e; });
            yield return Settle();
            Log("first four cards dealt");

            // ---- stage 1: bidding on the first four cards
            Emit(k => { var e = Base(Ev.BidStart); e.maxBid = Round.MaxBid; return e; });
            yield return Settle();
            while (r.Phase == RoundPhase.Bidding)
            {
                int s = r.BidTurn;
                bool human = Human(s);
                Emit(k =>
                {
                    var e = Base(Ev.BidTurn, s);
                    e.controlled = human;
                    e.canPass = r.CanPass(s);
                    e.canBid = r.CanBid(s);
                    e.minimumBid = Math.Min(r.MinimumBidFor(s), Round.MaxBid + 1); // over its own partner a seat may have less room (see Round.MinimumBidFor)
                    e.maxBid = Round.MaxBid;
                    e.partnerLocked = r.IsPartnerLocked(s);
                    e.timeLimit = human ? TurnSeconds : 0f;
                    return e;
                });
                yield return Settle();
                int amount = 0;
                bool done = false;
                if (human)
                {
                    yield return Await(s, a =>
                        (a.type == Act.Pass && r.TryPass(s)) || (a.type == Act.Bid && r.TryBid(s, a.amount)),
                        a => { amount = a.type == Act.Bid ? a.amount : 0; done = true; },
                        () => r.CanPass(s) ? PlayerAction.Bid(0) : PlayerAction.Bid(r.MinimumBidFor(s)));
                }
                if (!done)
                {
                    yield return Wait(0.8f + (float)rng.NextDouble() * 0.5f);
                    var act = BotDriver.Act(r, bots[s]);
                    amount = act.Kind == BotActionKind.Pass ? 0 : act.Amount;
                }
                Log("bid by seat " + s + ": " + (amount > 0 ? amount.ToString() : "pass"));
                Emit(k => { var e = Base(Ev.BidMade, s); e.amount = amount; return e; });
                yield return Settle();
            }

            // ---- stage 1: the hidden trump, from the first four cards
            yield return ChooseTrump();

            // ---- the other four cards are dealt (each seat keeps its first four and gets four more: this is the only second distribution of a deal)
            Log("second four cards dealt");
            Emit(k =>
            {
                var e = Base(Ev.SecondDeal, r.Stage1Bidder);
                e.cards = CardCode.Of(r.VisibleHand(k));
                e.suit = k == r.Stage1Bidder ? (int)r.Trump : -1;
                e.hidden = k == r.Stage1Bidder && r.HiddenTrumpCard.HasValue ? CardCode.Of(r.HiddenTrumpCard.Value) : -1; // your own face-down card
                return e;
            });
            yield return Settle();
            if (r.Phase == RoundPhase.Redeal)
            {
                yield return Redeal();
                yield break;
            }

            // ---- stage 2: each other seat may overcall (22 to 27) or, if allowed, call Thani
            Emit(k => { var e = Base(Ev.BidStart); e.maxBid = Round.OvercallMax; return e; });
            yield return Settle();
            bool cancelAnnounced = false;
            while (r.Phase == RoundPhase.Overcall)
            {
                int s = r.OvercallTurn;
                bool human = Human(s);
                Emit(k =>
                {
                    var e = Base(Ev.BidTurn, s);
                    e.controlled = human;
                    e.canPass = r.CanPassOvercall(s);
                    e.canBid = r.CanOvercall(s);
                    e.canThani = r.CanCallThani(s);
                    e.partnerLocked = r.IsPartnerLocked(s);
                    e.minimumBid = r.MinimumOvercallFor(s);
                    e.maxBid = Round.OvercallMax;
                    e.timeLimit = human ? TurnSeconds : 0f;
                    return e;
                });
                yield return Settle();
                int amount = 0;
                bool done = false;
                if (human)
                {
                    yield return Await(s, a =>
                        (a.type == Act.Pass && r.TryPassOvercall(s)) || (a.type == Act.Bid && r.TryOvercall(s, a.amount)) || (a.type == Act.Thani && r.TryCallThani(s)),
                        a => { amount = a.type == Act.Bid ? a.amount : a.type == Act.Thani ? Round.ThaniCall : 0; done = true; },
                        () => PlayerAction.Simple(Act.Pass)); // too slow: the safe move is to let the others have it
                }
                if (!done)
                {
                    yield return Wait(0.8f + (float)rng.NextDouble() * 0.5f);
                    var act = BotDriver.Act(r, bots[s]);
                    amount = act.Kind == BotActionKind.Overcall ? act.Amount : act.Kind == BotActionKind.CallThani ? Round.ThaniCall : 0;
                }
                Emit(k => { var e = Base(Ev.BidMade, s); e.amount = amount; return e; });
                yield return Settle();
                if (r.TrumpCancelled && !cancelAnnounced)
                {
                    cancelAnnounced = true;
                    // the face-down card goes back to its owner's hand; nobody else is told which card it was
                    int owner = r.Stage1Bidder;
                    Emit(k => { var e = Base(Ev.TrumpCancelled, owner); if (k == owner) e.cards = CardCode.Of(r.VisibleHand(k)); return e; });
                    yield return Settle();
                }
            }

            // ---- stage 2: the new bidder lays one of all eight cards face down
            if (r.Phase == RoundPhase.ChoosingTrump) yield return ChooseTrump();

            // an invalid deal is cancelled and the same dealer deals again
            if (r.Phase == RoundPhase.Redeal)
            {
                yield return Redeal();
                yield break;
            }

            // ---- play
            int bidder = r.HighBidder;
            Emit(k =>
            {
                var e = Base(Ev.PlayStart, bidder);
                e.cards = CardCode.Of(r.VisibleHand(k));
                e.suit = k == bidder && !r.IsThani ? (int)r.Trump : -1; // Thani has no trump
                e.hidden = k == bidder && r.HiddenTrumpCard.HasValue ? CardCode.Of(r.HiddenTrumpCard.Value) : -1; // your own face-down card, for your hand
                return e;
            });
            yield return Settle();

            while (r.Phase == RoundPhase.Playing)
            {
                yield return Turn(r.TurnSeat);
                if (skipRound) break;
            }
            if (skipRound) FinishQuickly();

            yield return EndRound(skipRound);
        }

        /// <summary>
        /// The high bidder lays a card face down: one of the first four after the first bid, one of all eight after an overcall. A computer
        /// bidder (or a person who left or ran out of time) lays the card the computer would.
        /// </summary>
        IEnumerator ChooseTrump()
        {
            var r = Round;
            int bidder = r.HighBidder;
            bool chose = false;
            if (Human(bidder))
            {
                Emit(k =>
                {
                    var e = Base(Ev.TrumpChoice, bidder);
                    e.controlled = true;
                    if (k == bidder) e.cards = CardCode.Of(r.TrumpChoices(k));
                    e.timeLimit = TurnSeconds;
                    return e;
                });
                yield return Settle();
                yield return Await(bidder,
                    a => a.type == Act.Trump && (a.card >= 0 ? r.TrySetTrump(bidder, CardCode.To(a.card)) : r.TrySetTrump(bidder, (Suit)a.suit)),
                    a => chose = true,
                    () => PlayerAction.Trump(bots[bidder].ChooseTrumpCard(r, bidder))); // the safe choice: the computer's suit, its lowest card face down
            }
            if (!chose)
            {
                yield return Wait(1.0f);
                BotDriver.Act(r, bots[bidder]);
            }
        }

        IEnumerator Redeal()
        {
            var r = Round;
            Log("redeal: " + r.Invalid);
            Emit(k => { var e = Base(Ev.Redeal); e.invalid = (int)r.Invalid; return e; });
            yield return Settle();
            redealSameDealer = true;
        }

        IEnumerator Turn(int seat)
        {
            var r = Round;
            if (skipRound || TrySkip()) yield break;
            turnId++;
            if (Human(seat))
            {
                while (true)
                {
                    var legal = r.GetLegalMoves(seat);
                    Emit(k =>
                    {
                        var e = Base(Ev.TurnStart, seat);
                        e.controlled = true;
                        e.turnId = turnId;
                        e.timeLimit = TurnSeconds;
                        if (k == seat)
                        {
                            e.cards = CardCode.Of(legal.Cards);
                            e.canAsk = legal.CanAskTrump;
                        }
                        return e;
                    });
                    yield return Settle();

                    PlayerAction got = null;
                    yield return Await(seat, a =>
                        a.type == Act.Skip ? CanSkip(seat)
                        : a.type == Act.AskTrump ? r.CanAskTrump(seat)
                        : a.type == Act.Play && a.card >= 0 && legal.Cards.Contains(CardCode.To(a.card)),
                        a => got = a,
                        () => PlayerAction.Play(bots[seat].ChooseCard(r, seat, legal.Cards)));
                    if (got == null) break; // the player left: a computer plays this turn

                    if (got.type == Act.Skip)
                    {
                        skipRound = true;
                        yield break;
                    }

                    if (got.type == Act.AskTrump)
                    {
                        if (r.TryAskTrump(seat)) yield return Revealed(seat, false);
                        continue;
                    }
                    yield return Play(seat, CardCode.To(got.card));
                    yield break;
                }
            }

            // a computer seat
            Emit(k => { var e = Base(Ev.TurnStart, seat); e.turnId = turnId; return e; });
            yield return Settle();
            yield return Wait(0.75f + (float)rng.NextDouble() * 0.5f);
            if (TrySkip()) yield break; // the person asked to skip while the computer was thinking
            if (r.CanAskTrump(seat) && bots[seat].ShouldAskTrump(r, seat))
            {
                r.TryAskTrump(seat);
                yield return Revealed(seat, false);
            }
            var moves = r.GetLegalMoves(seat);
            yield return Play(seat, bots[seat].ChooseCard(r, seat, moves.Cards));
        }

        IEnumerator Revealed(int seat, bool byPlay)
        {
            var r = Round;
            int bidder = r.HighBidder;
            Emit(k =>
            {
                var e = Base(Ev.TrumpRevealed, seat);
                e.suit = (int)r.Trump;
                e.trumpCard = r.TrumpCard.HasValue ? CardCode.Of(r.TrumpCard.Value) : -1; // it is face up on the table now: every seat sees the card
                e.byPlay = byPlay;
                if (k == bidder) e.cards = CardCode.Of(r.VisibleHand(k)); // the face-down card returns to the bidder's hand
                return e;
            });
            yield return Settle();
        }

        IEnumerator Play(int seat, Card card)
        {
            var r = Round;
            r.TryPlay(seat, card, out var o);
            Emit(k => { var e = Base(Ev.CardPlayed, seat); e.card = CardCode.Of(card); return e; });
            yield return Settle();
            if (o.RevealedTrump) yield return Revealed(seat, true);
            if (!o.TrickComplete) yield break;

            var trick = o.Trick.Select(p => p.Seat * 100 + CardCode.Of(p.Card)).ToArray();
            Emit(k =>
            {
                var e = Base(Ev.TrickWon, o.TrickWinner);
                e.winner = o.TrickWinner;
                e.amount = o.TrickPoints;
                e.trick = trick;
                return e;
            });
            yield return Settle();
            MaybeReact(o.TrickWinner, o.TrickPoints);
        }

        /// <summary>Now and then a computer player says something about the trick.</summary>
        void MaybeReact(int winner, int points)
        {
            if (rng.NextDouble() > 0.4) return;
            var botSeats = Enumerable.Range(0, 4).Where(i => !Human(i)).ToArray();
            if (botSeats.Length == 0) return;
            int s = botSeats[rng.Next(botSeats.Length)];
            bool happy = s % 2 == winner % 2;
            string[] pool = happy
                ? (points >= 3 ? new[] { "Nice!", "Well played", "Wow" } : new[] { "Sheri", "Good" })
                : (points >= 3 ? new[] { "Oops", "Nice cut", "Hmm" } : new[] { "Hmm", "OK" });
            string text = pool[rng.Next(pool.Length)];
            Emit(k => { var e = Base(Ev.Say, s); e.text = text; return e; });
        }

        IEnumerator EndRound(bool skipped = false)
        {
            var r = Round;
            var res = r.Result;
            var before = new[] { Match.GamePoints[0], Match.GamePoints[1] };
            Match.Apply(res);
            try { RoundFinished?.Invoke(MatchNo); } catch (Exception e) { UnityEngine.Debug.LogWarning("[Game28] round-finished hook failed: " + e.Message); }
            Log("round end: bid " + res.Bid + (res.BidMade ? " made" : " lost") + ", points " + r.Points[0] + "-" + r.Points[1] + (skipped ? " (skipped)" : ""));
            Emit(k =>
            {
                var e = Base(Ev.RoundEnd, res.BidderSeat);
                e.matchBefore = before;
                e.highBid = res.Bid;
                e.target = res.Target;
                e.bidMade = res.BidMade;
                e.scoringTeam = res.ScoringTeam;
                e.awarded = res.GamePointsAwarded;
                e.skipped = skipped;
                e.matchOver = Match.IsOver;
                e.winnerTeam = Match.WinnerTeam;
                return e;
            });
            yield return Settle();

            // the next deal starts when every person at the table is ready (computer seats always are)
            var ready = new bool[4];
            int[] Readies() => Enumerable.Range(0, 4).Select(i => !Human(i) ? -1 : ready[i] ? 1 : 0).ToArray();
            for (int i = 0; i < 4; i++) { ready[i] = !Human(i); ReadyTimedOut[i] = false; }
            Emit(k => { var e = Base(Ev.ReadyState); e.readies = Readies(); return e; });
            double readyStart = Seconds();
            while (!ready.All(x => x))
            {
                bool changed = false;
                if (ReadySeconds > 0f && Seconds() - readyStart >= ReadySeconds)
                {
                    // too long: the table goes on without them (they are not removed; the turn timer plays their turns until they act)
                    for (int i = 0; i < 4; i++) if (!ready[i]) { ready[i] = true; changed = true; ReadyTimedOut[i] = true; }
                    Log("ready deadline passed: the table goes on");
                    Emit(k => { var e = Base(Ev.ReadyState); e.readies = Readies(); return e; });
                    break;
                }
                for (int i = 0; i < 4; i++)
                {
                    if (!Human(i)) { if (!ready[i]) { ready[i] = true; changed = true; } continue; }
                    while (inbox[i].Count > 0) if (inbox[i].Dequeue().type == Act.Ready && !ready[i]) { ready[i] = true; changed = true; }
                }
                if (changed) Emit(k => { var e = Base(Ev.ReadyState); e.readies = Readies(); return e; });
                yield return null;
            }
        }
    }
}
