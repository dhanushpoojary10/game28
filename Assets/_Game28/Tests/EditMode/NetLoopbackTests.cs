using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game28.Core;
using Game28.Game;
using Game28.Game.Net;
using NUnit.Framework;

namespace Game28.Tests
{
    /// <summary>
    /// A person at the table, played by the test through the events of its own seat only (as a phone would see them).
    /// It records every round's result and flags any event that tells it something its seat must not know.
    /// </summary>
    sealed class TestPlayer : ITableListener
    {
        public readonly int Seat;
        public Action<PlayerAction> Send;
        public readonly List<string> Leaks = new List<string>();
        public readonly List<string> Results = new List<string>();
        public bool CheatOnce;
        public int Asked, Rejections, Turns, Asks, HiddenSeen, Timeouts, RevealedCards, BadReveals, SingleEnds;
        public int OvercallsSeen, ThanisSeen, CancelsSeen, ThaniRounds, OwnCancelledCards;
        public bool NeverReady; // does not tap Ready after a round (a phone left on the result screen)
        public bool Silent; // never answers: the turn timer has to act for this seat
        public bool SkipWhenDecided; // asks to skip as soon as its team is sure to win the round
        public bool SkipWhenLost; // asks to skip as soon as its team is sure to lose the round
        public int SkippedRounds, SkippedLosses, SkipMismatches;
        bool skipSent;
        int decided = -1;
        readonly Func<TableSession> host;
        readonly System.Random rng;
        bool revealed;

        public TestPlayer(int seat, Func<TableSession> host, int seed)
        {
            Seat = seat;
            this.host = host;
            rng = new System.Random(seed);
        }

        public bool Idle => true;

        public void OnEvent(TableEvent e)
        {
            Check(e);
            bool wantsSkip = (SkipWhenDecided && e.decidedTeam == (Seat & 1)) || (SkipWhenLost && e.decidedTeam >= 0 && e.decidedTeam != (Seat & 1));
            if (wantsSkip && !skipSent && e.type != Ev.RoundStart && e.type != Ev.RoundEnd)
            {
                skipSent = true;
                decided = e.decidedTeam;
                Send(PlayerAction.Simple(Act.Skip));
            }
            switch (e.type)
            {
                case Ev.RoundStart:
                    revealed = false;
                    skipSent = false;
                    decided = -1;
                    break;
                case Ev.BidTurn:
                    if (e.seat == Seat && e.controlled) Asked++;
                    if (e.seat != Seat || !e.controlled || Silent) break;
                    var info = BidInfo.From(e);
                    if (info.Stage == 2)
                    {
                        // the overcall round: now and then call Thani or overcall at the lowest amount, otherwise pass
                        if (info.CanThani && rng.Next(6) == 0) Send(PlayerAction.Thani());
                        else if (info.CanBid && rng.Next(4) == 0) Send(PlayerAction.Bid(info.MinimumBid));
                        else Send(PlayerAction.Simple(Act.Pass));
                        break;
                    }
                    int amount = info.CanBid && (!info.CanPass || rng.Next(3) == 0) ? info.MinimumBid : 0;
                    Send(PlayerAction.Bid(amount));
                    break;
                case Ev.BidMade:
                    if (e.stage == 2 && e.amount == Round.ThaniCall) ThanisSeen++;
                    else if (e.stage == 2 && e.amount >= Round.OvercallFrom) OvercallsSeen++;
                    break;
                case Ev.TrumpCancelled:
                    CancelsSeen++;
                    if (e.cards != null && e.cards.Length == 8 && e.seat == Seat) OwnCancelledCards++; // the old holder gets its card back, nobody else is told which it was
                    break;
                case Ev.TrumpChoice:
                    if (e.seat == Seat && e.controlled) Asked++;
                    if (Silent) break;
                    if (e.seat == Seat && e.controlled)
                    {
                        var choices = CardCode.To(e.cards);
                        Assert.AreEqual(e.stage == 2 ? 8 : 4, choices.Count, "the trump card is chosen from four cards, or from all eight after an overcall");
                        // half the time the card is sent, half the time only its suit (the older message): both must work
                        Send(rng.Next(2) == 0 ? PlayerAction.Trump(choices[0]) : PlayerAction.Trump(choices[0].Suit));
                    }
                    break;
                case Ev.PlayStart:
                    if (e.hidden >= 0) HiddenSeen++;
                    if (e.contract == (int)Contract.Thani)
                    {
                        ThaniRounds++;
                        if (e.suit >= 0 || e.hidden >= 0) Leaks.Add("Thani has no trump, but seat " + Seat + " was sent one");
                    }
                    break;
                case Ev.TurnStart:
                    if (e.seat != Seat || !e.controlled) break;
                    Turns++;
                    Asked++;
                    if (Silent) break;
                    var legal = CardCode.To(e.cards);
                    Assert.IsNotEmpty(legal, "a turn must come with the legal cards");
                    if (CheatOnce)
                    {
                        // a card this seat may not play: someone else's, or one of its own that breaks the rules
                        CheatOnce = false;
                        var wrong = Deck.Full().First(c => !legal.Contains(c));
                        Send(PlayerAction.Play(wrong));
                    }
                    if (e.canAsk && rng.Next(3) == 0) { Asks++; Send(PlayerAction.Simple(Act.AskTrump)); break; }
                    Send(PlayerAction.Play(legal[rng.Next(legal.Count)]));
                    break;
                case Ev.TrumpRevealed:
                    revealed = true;
                    // everybody is shown the actual face-down card, and it is a card of the trump suit
                    if (e.trumpCard >= 0 && (int)CardCode.To(e.trumpCard).Suit == e.suit) RevealedCards++;
                    else BadReveals++;
                    break;
                case Ev.Rejected:
                    Rejections++;
                    break;
                case Ev.RoundEnd:
                    if (skipSent && e.skipped)
                    {
                        SkippedRounds++;
                        if (decided != (Seat & 1)) SkippedLosses++;
                        if (e.scoringTeam != decided) SkipMismatches++; // what was decided must be what is scored
                    }
                    if (e.single && e.matchOver && e.matchPoints[0] == 0 && e.matchPoints[1] == 0) SingleEnds++;
                    Results.Add(e.roundNo + ":" + e.matchPoints[0] + "-" + e.matchPoints[1] + (e.matchOver ? " over" : ""));
                    if (!NeverReady) Send(PlayerAction.Simple(Act.Ready));
                    break;
            }
        }

        void Check(TableEvent e)
        {
            var s = host();
            if (e.cards != null)
                foreach (var code in e.cards)
                    if (!s.Dealt[Seat].Contains(CardCode.To(code)))
                        Leaks.Add(e.type + ": seat " + Seat + " was sent " + CardCode.To(code) + ", which is not its card");
            // the face-down card belongs to the first bidder until an overcall cancels it, and then to the new bidder
            bool holder = s.Round.HighBidder == Seat || s.Round.Stage1Bidder == Seat;
            if (e.hidden >= 0 && !holder)
                Leaks.Add(e.type + ": seat " + Seat + " was sent the face-down card of seat " + s.Round.HighBidder);
            if (e.suit >= 0 && e.type != Ev.TrumpRevealed && !revealed && !holder)
                Leaks.Add(e.type + ": seat " + Seat + " was told the hidden trump");
            if (e.trumpCard >= 0 && e.type != Ev.TrumpRevealed)
                Leaks.Add(e.type + ": seat " + Seat + " was sent the trump card before it was shown");
            // a cancelled trump goes back to its owner only
            if (e.type == Ev.TrumpCancelled && e.seat != Seat && ((e.cards != null && e.cards.Length > 0) || e.hidden >= 0 || e.suit >= 0)) // (a phone gets an empty array for none)
                Leaks.Add(e.type + ": seat " + Seat + " was told about the cancelled trump card of seat " + e.seat);
            // in Thani the caller's partner has no turn and plays no card
            if ((e.type == Ev.TurnStart || e.type == Ev.CardPlayed) && e.sitOut >= 0 && e.seat == e.sitOut)
                Leaks.Add(e.type + ": the sitting-out seat " + e.seat + " was given a turn");
        }
    }

    public class NetLoopbackTests
    {
        static IEnumerator NoWait(float seconds) { yield break; }

        /// <summary>Steps a coroutine (and the ones it yields) the way Unity would, calling <paramref name="tick"/> once per step.</summary>
        static void Drive(IEnumerator root, Action tick, Func<bool> done, int maxSteps = 20_000_000)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            for (int i = 0; i < maxSteps && !done(); i++)
            {
                tick();
                var top = stack.Peek();
                if (top.MoveNext())
                {
                    if (top.Current is IEnumerator inner) stack.Push(inner);
                }
                else
                {
                    stack.Pop();
                    if (stack.Count == 0) return;
                }
            }
            Assert.IsTrue(done(), "the match stopped making progress");
        }

        sealed class Table
        {
            public MemoryHost Hub;
            public HostRoom Room;
            public TableSession Session;
            public TestPlayer Host;
            public readonly List<ClientRoom> Clients = new List<ClientRoom>();
            public readonly List<MemoryClient> Links = new List<MemoryClient>();
            public readonly List<TestPlayer> Players = new List<TestPlayer>(); // the joined phones' players, in join order

            public void Pump()
            {
                Room.Poll();
                foreach (var c in Clients) c.Poll();
            }
        }

        static Table Setup(int people, int seed, bool single = false)
        {
            var t = new Table { Hub = new MemoryHost() };
            t.Room = new HostRoom(t.Hub, "host-device", "Host");
            for (int i = 1; i < people; i++)
            {
                int idx = i;
                var link = t.Hub.Connect();
                ClientRoom room = null;
                room = new ClientRoom(link, "device-" + i, "Player " + i, 0, (seat, names) =>
                {
                    var p = new TestPlayer(seat, () => t.Session, seed * 10 + idx) { Send = a => room.SendAction(a) };
                    t.Players.Add(p);
                    return p;
                });
                t.Clients.Add(room);
                t.Links.Add(link);
            }
            for (int k = 0; k < 6; k++) t.Pump();
            Assert.AreEqual(people, t.Room.People.Count, "everyone joined the lobby");

            t.Session = t.Room.Start(() => { var r = RuleSet.Standard(); if (single) r.Mode = MatchMode.Single; return r; }, seed);
            t.Session.Wait = NoWait;
            int hostSeat = t.Room.HostSeat;
            t.Host = new TestPlayer(hostSeat, () => t.Session, seed);
            t.Host.Send = a => t.Session.Submit(hostSeat, a);
            t.Session.AddListener(hostSeat, t.Host);
            for (int k = 0; k < 4; k++) t.Pump();
            Assert.AreEqual(people - 1, t.Players.Count, "every joined phone got its seat");
            return t;
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void PeoplePlayTwoHundredRoundsOverMessagesAndAgree(int people)
        {
            var t = Setup(people, 11 + people);
            Drive(t.Session.Run(), t.Pump, () => t.Host.Results.Count >= 200);
            for (int k = 0; k < 10; k++) t.Pump(); // let the last messages arrive

            var all = new List<TestPlayer> { t.Host };
            all.AddRange(t.Players);
            foreach (var p in all)
            {
                CollectionAssert.IsEmpty(p.Leaks, "seat " + p.Seat + " learned something it must not know");
                Assert.Greater(p.Turns, 100, "seat " + p.Seat + " played its own cards");
                int n = Math.Min(p.Results.Count, t.Host.Results.Count);
                Assert.GreaterOrEqual(n, 199);
                CollectionAssert.AreEqual(t.Host.Results.Take(n).ToList(), p.Results.Take(n).ToList(), "seat " + p.Seat + " saw the same results as the host");
            }
            Assert.Greater(all.Sum(p => p.Asks), 0, "someone asked for the trump");
            Assert.Greater(all.Sum(p => p.HiddenSeen), 0, "a bidder was told which card is face down");
            Assert.Greater(all.Sum(p => p.RevealedCards), 0, "the face-down card was shown to everybody when the trump was revealed");
            Assert.AreEqual(0, all.Sum(p => p.BadReveals), "every reveal named the card, and it is of the trump suit");
            Assert.Greater(all.Sum(p => p.OvercallsSeen), 0, "someone overcalled in Stage 2");
            Assert.Greater(all.Sum(p => p.ThanisSeen), 0, "someone called Thani");
            Assert.Greater(all.Sum(p => p.ThaniRounds), 0, "a Thani round was played");
            Assert.Greater(all.Sum(p => p.CancelsSeen), 0, "a face-down trump was cancelled");
            Assert.Greater(all.Sum(p => p.OwnCancelledCards), 0, "its owner was given the card back");
        }

        [Test]
        public void SingleRoundEndsAfterEveryDealWithNoGamePointsForEveryPhone()
        {
            var t = Setup(3, 29, true);
            Drive(t.Session.Run(), t.Pump, () => t.Host.Results.Count >= 60);
            for (int k = 0; k < 10; k++) t.Pump();
            var all = new List<TestPlayer> { t.Host };
            all.AddRange(t.Players);
            foreach (var p in all)
            {
                CollectionAssert.IsEmpty(p.Leaks, "seat " + p.Seat + " learned something it must not know");
                Assert.GreaterOrEqual(p.SingleEnds, 59, "every deal ended the game with no game points, seat " + p.Seat);
                Assert.AreEqual(p.Results.Count, p.Results.Count(r => r.EndsWith(" over")), "each result was a finished game");
            }
        }

        [Test]
        public void ASlowPlayerIsNeverPlayedForAndTheOthersJustWait()
        {
            var t = Setup(2, 33);
            double now = 0;
            t.Session.Seconds = () => now;
            t.Players[0].Silent = true; // the phone never answers
            var stack = new Stack<IEnumerator>();
            stack.Push(t.Session.Run());
            for (int i = 0; i < 400000 && stack.Count > 0; i++)
            {
                t.Pump();
                now += 60; // a minute passes on every step: far beyond the old 30-second limit
                var top = stack.Peek();
                if (top.MoveNext()) { if (top.Current is IEnumerator inner) stack.Push(inner); }
                else stack.Pop();
            }
            for (int k = 0; k < 10; k++) t.Pump();
            Assert.GreaterOrEqual(t.Players[0].Asked, 1, "the silent seat was asked for a choice");
            Assert.AreEqual(0, t.Host.Results.Count, "nothing was decided for the silent person, so no round could finish");
            Assert.AreEqual(0, t.Players[0].Rejections);
            CollectionAssert.IsEmpty(t.Players[0].Leaks);
        }

        [Test]
        public void APersonWhoNeverTapsReadyDoesNotStopTheTableForLongerThanTheDeadline()
        {
            var t = Setup(2, 41);
            t.Session.ReadySeconds = 45f;
            double now = 0;
            t.Session.Seconds = () => now;
            t.Players[0].NeverReady = true;
            // the fake clock moves half a second on every step, so the 45 s deadline arrives after 90 steps
            Drive(t.Session.Run(), () => { t.Pump(); now += 0.5; }, () => t.Host.Results.Count >= 3);
            for (int k = 0; k < 10; k++) t.Pump();
            Assert.GreaterOrEqual(t.Host.Results.Count, 3, "rounds went on although one person never tapped Ready");
            CollectionAssert.IsEmpty(t.Players[0].Leaks);
        }

        [Test]
        public void WithNoDeadlineTheTableStillWaitsForEveryPerson()
        {
            var t = Setup(2, 43);
            t.Session.ReadySeconds = 0f; // no deadline
            double now = 0;
            t.Session.Seconds = () => now;
            t.Players[0].NeverReady = true;
            var root = t.Session.Run();
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            for (int i = 0; i < 200000 && t.Host.Results.Count < 2; i++)
            {
                t.Pump();
                now += 100; // a very long time passes
                var top = stack.Peek();
                if (top.MoveNext()) { if (top.Current is IEnumerator inner) stack.Push(inner); }
                else stack.Pop();
            }
            Assert.AreEqual(1, t.Host.Results.Count, "with ReadySeconds at 0 the second deal never starts while someone is not ready");
        }

        [Test]
        public void WhenYourTeamHasWonTheRoundYouCanSkipToTheResult()
        {
            TableSession session = null;
            var kinds = new[] { TableSession.SeatKind.Human, TableSession.SeatKind.Bot, TableSession.SeatKind.Bot, TableSession.SeatKind.Bot };
            session = new TableSession(kinds, new[] { "You", "Lena", "Asha", "Marco" }, () => RuleSet.Standard(), 77);
            session.Wait = NoWait;
            var me = new TestPlayer(0, () => session, 5) { SkipWhenDecided = true };
            me.Send = a => session.Submit(0, a);
            session.AddListener(0, me);
            Drive(session.Run(), () => { }, () => me.Results.Count >= 60);
            Assert.Greater(me.SkippedRounds, 0, "some rounds were skipped once the win was certain");
            Assert.AreEqual(0, me.SkipMismatches, "a skipped round scores for the team that was sure to win it");
            CollectionAssert.IsEmpty(me.Leaks);
        }

        [Test]
        public void WhenYourTeamHasLostTheRoundYouCanSkipToTheResultToo()
        {
            TableSession session = null;
            var kinds = new[] { TableSession.SeatKind.Human, TableSession.SeatKind.Bot, TableSession.SeatKind.Bot, TableSession.SeatKind.Bot };
            session = new TableSession(kinds, new[] { "You", "Lena", "Asha", "Marco" }, () => RuleSet.Standard(), 77);
            session.Wait = NoWait;
            var me = new TestPlayer(0, () => session, 5) { SkipWhenLost = true };
            me.Send = a => session.Submit(0, a);
            session.AddListener(0, me);
            Drive(session.Run(), () => { }, () => me.Results.Count >= 60);
            Assert.Greater(me.SkippedLosses, 3, "some rounds were skipped once the loss was certain");
            Assert.AreEqual(me.SkippedRounds, me.SkippedLosses, "only lost rounds were skipped by this player");
            Assert.AreEqual(0, me.SkipMismatches, "a skipped lost round scores for the team that was sure to win it, the other one");
            CollectionAssert.IsEmpty(me.Leaks);
        }

        [Test]
        public void SkippingIsNotOfferedAtATableWithSeveralPeople()
        {
            var t = Setup(2, 52);
            t.Host.SkipWhenDecided = true;
            Drive(t.Session.Run(), t.Pump, () => t.Host.Results.Count >= 30);
            Assert.AreEqual(0, t.Host.SkippedRounds, "a shared table never skips a round");
            Assert.Greater(t.Host.Rejections, 0, "the request to skip was refused");
        }

        [Test]
        public void QuickChatPhrasesReachEveryoneElseWithTheSendersSeat()
        {
            var t = Setup(3, 61);
            var hostHeard = new List<(int seat, int id)>();
            var heard = new List<List<(int seat, int id)>> { new List<(int, int)>(), new List<(int, int)>() };
            t.Room.ChatHeard += (s, id) => hostHeard.Add((s, id));
            for (int i = 0; i < 2; i++) { int k = i; t.Clients[k].ChatHeard += (s, id) => heard[k].Add((s, id)); }

            t.Clients[0].SendChat(2);
            for (int k = 0; k < 6; k++) t.Pump();
            Assert.AreEqual(new[] { (t.Players[0].Seat, 2) }, hostHeard, "the host heard the phrase and who said it");
            Assert.IsEmpty(heard[0], "the sender does not get its own phrase back");
            Assert.AreEqual(new[] { (t.Players[0].Seat, 2) }, heard[1], "the other guest heard it");

            t.Room.SendChat(5);
            for (int k = 0; k < 6; k++) t.Pump();
            Assert.AreEqual((t.Room.HostSeat, 5), heard[0].Single(), "the host's own phrase reaches the guests");
            Assert.AreEqual(t.Room.HostSeat, heard[1].Last().seat);
        }

        [Test]
        public void QuickChatIgnoresPhrasesThatAreNotOnTheListAndFlooding()
        {
            var t = Setup(2, 62);
            var hostHeard = new List<int>();
            t.Room.ChatHeard += (s, id) => hostHeard.Add(id);
            t.Clients[0].SendChat(99);   // not a phrase: never sent
            t.Clients[0].SendChat(-1);
            t.Clients[0].SendChat(1);
            t.Clients[0].SendChat(3);    // straight after: too soon, dropped by the host
            for (int k = 0; k < 6; k++) t.Pump();
            CollectionAssert.AreEqual(new[] { 1 }, hostHeard);
        }

        [Test]
        public void TheTrumpCanBeChosenAsACardAndTheSuitStillWorks()
        {
            foreach (bool asCard in new[] { true, false })
            {
                var round = new Round(RuleSet.Standard(), 0, Tests.TestDeals.DealA());
                round.TryBid(1, 14); round.TryPass(2); round.TryPass(0); round.TryPass(3);
                var four = round.FirstFour(1);
                var pick = four.OrderBy(c => c.Strength).First(c => c.Suit == four[0].Suit);
                Assert.IsTrue(asCard ? round.TrySetTrump(1, pick) : round.TrySetTrump(1, pick.Suit));
                Assert.IsTrue(round.HiddenTrumpCard.HasValue || round.Phase == RoundPhase.Redeal);
                if (asCard && round.HiddenTrumpCard.HasValue) Assert.AreEqual(pick, round.HiddenTrumpCard.Value, "the card the player chose goes face down");
            }
        }


        [Test]
        public void TheLeakCheckCatchesAnotherSeatsCardAndTheHiddenTrump()
        {
            var t = Setup(2, 41);
            Drive(t.Session.Run(), t.Pump, () => t.Session.Round != null && t.Session.Round.Phase == RoundPhase.Playing);
            var p = t.Players[0];
            int other = (p.Seat + 1) & 3;
            p.OnEvent(new TableEvent { type = Ev.Say, cards = new[] { CardCode.Of(t.Session.Dealt[other][0]) } });
            Assert.AreEqual(1, p.Leaks.Count, "a card from another hand is flagged");
            if (t.Session.Round.HighBidder != p.Seat && t.Session.Round.Stage1Bidder != p.Seat && !t.Session.Round.TrumpRevealed)
            {
                p.OnEvent(new TableEvent { type = Ev.PlayStart, suit = (int)t.Session.Round.Trump });
                Assert.AreEqual(2, p.Leaks.Count, "the hidden trump is flagged");
            }
        }

        [Test]
        public void SeatsFollowTheJoinOrder()
        {
            CollectionAssert.AreEqual(new[] { 0, 1 }, SeatPlanner.Seats(2));       // two people: opposite teams
            CollectionAssert.AreEqual(new[] { 0, 2, 1 }, SeatPlanner.Seats(3));    // three: the first two are partners
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, SeatPlanner.Seats(4));

            var t = Setup(3, 5);
            CollectionAssert.AreEqual(new[] { 2, 1 }, t.Players.Select(p => p.Seat).ToArray());
            Assert.AreEqual(0, Seat.Team(t.Host.Seat));
            Assert.AreEqual(Seat.Team(t.Host.Seat), Seat.Team(t.Players[0].Seat), "the host and the first to join are partners");
            Assert.AreNotEqual(Seat.Team(t.Host.Seat), Seat.Team(t.Players[1].Seat));
        }

        [Test]
        public void AnIllegalCardFromAPhoneIsRefusedAndChangesNothing()
        {
            var t = Setup(2, 21);
            t.Players[0].CheatOnce = true;
            Drive(t.Session.Run(), t.Pump, () => t.Host.Results.Count >= 3);
            for (int k = 0; k < 10; k++) t.Pump();
            Assert.AreEqual(1, t.Players[0].Rejections, "the illegal card was refused once");
            CollectionAssert.IsEmpty(t.Players[0].Leaks);
            CollectionAssert.AreEqual(t.Host.Results, t.Players[0].Results.Take(t.Host.Results.Count).ToList());
        }

        [Test]
        public void APlayerWhoDropsOutIsReplacedAndTheOthersPlayOn()
        {
            var t = Setup(3, 31);
            int seat = t.Players[1].Seat;
            bool dropped = false;
            Drive(t.Session.Run(), () =>
            {
                // the second phone loses its Wi-Fi after two rounds
                if (!dropped && t.Host.Results.Count >= 2) { dropped = true; t.Links[1].Close(); }
                t.Pump();
            }, () => t.Host.Results.Count >= 12);
            Assert.IsFalse(t.Room.People.First(p => p.Seat == seat).Connected, "the host noticed the drop");
            CollectionAssert.IsEmpty(t.Players[0].Leaks);
            int n = Math.Min(t.Players[0].Results.Count, t.Host.Results.Count);
            Assert.GreaterOrEqual(n, 11);
            CollectionAssert.AreEqual(t.Host.Results.Take(n).ToList(), t.Players[0].Results.Take(n).ToList());
        }
    }
}
