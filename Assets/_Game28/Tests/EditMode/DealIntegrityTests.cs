using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Game28.Core;
using Game28.Game;
using NUnit.Framework;

namespace Game28.Tests
{
    /// <summary>
    /// What a deal is allowed to look like to a screen: dealt once, four cards then four more (the first four kept), bids that never deal,
    /// a redeal only for an invalid deal, points that add up, and the same events whatever the theme. These run the real session with four
    /// computer players and read it the way a phone does, through the events of one seat.
    /// </summary>
    public class DealIntegrityTests
    {
        sealed class Recorder : ITableListener
        {
            public readonly int Seat;
            public readonly List<TableEvent> Events = new List<TableEvent>();
            public int RoundEnds;
            public Recorder(int seat) { Seat = seat; }
            public bool Idle => true;
            public void OnEvent(TableEvent e)
            {
                Events.Add(e);
                if (e.type == Ev.RoundEnd) RoundEnds++;
            }
        }

        static IEnumerator NoWait(float seconds) { yield break; }

        static TableSession NewSession(int seed, bool single)
        {
            var kinds = new[] { TableSession.SeatKind.Bot, TableSession.SeatKind.Bot, TableSession.SeatKind.Bot, TableSession.SeatKind.Bot };
            var s = new TableSession(kinds, new[] { "A", "B", "C", "D" }, () =>
            {
                var r = RuleSet.Standard();
                if (single) r.Mode = MatchMode.Single;
                return r;
            }, seed);
            s.Wait = NoWait;
            return s;
        }

        static void Drive(TableSession s, Recorder watch, int rounds)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(s.Run());
            for (long i = 0; i < 40_000_000 && watch.RoundEnds < rounds; i++)
            {
                var top = stack.Peek();
                if (top.MoveNext())
                {
                    if (top.Current is IEnumerator inner) stack.Push(inner);
                }
                else
                {
                    stack.Pop();
                    if (stack.Count == 0) break;
                }
            }
            Assert.GreaterOrEqual(watch.RoundEnds, rounds, "the session stopped making progress");
        }

        static Recorder[] Play(int seed, int rounds, bool single = false)
        {
            var s = NewSession(seed, single);
            var rec = Enumerable.Range(0, 4).Select(i => new Recorder(i)).ToArray();
            foreach (var r in rec) s.AddListener(r.Seat, r);
            Drive(s, rec[0], rounds);
            return rec;
        }

        /// <summary>The events of one seat as a text, for comparing two runs.</summary>
        static string Signature(Recorder r)
        {
            var sb = new StringBuilder();
            foreach (var e in r.Events)
            {
                sb.Append(e.type).Append(':').Append(e.seat).Append(':').Append(e.amount).Append(':').Append(e.card).Append(':').Append(e.dealNo);
                if (e.cards != null) sb.Append(":[").Append(string.Join(",", e.cards)).Append(']');
                if (e.points != null) sb.Append(":p").Append(e.points[0]).Append('-').Append(e.points[1]);
                sb.Append('\n');
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------------------------------ dealing

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void EachDealStartsOnceDealsFourThenFourMoreAndKeepsItsFirstFour(int seed)
        {
            var rec = Play(seed, 150);
            foreach (var r in rec)
            {
                bool inDeal = false, second = false, bidding = false;
                int starts = 0, ends = 0, redeals = 0, secondDeals = 0, lastDealNo = 0;
                List<int> first = null;
                foreach (var e in r.Events)
                {
                    if (e.dealNo > 0) Assert.GreaterOrEqual(e.dealNo, lastDealNo, "an event of an earlier deal arrived late (seat " + r.Seat + ")");
                    switch (e.type)
                    {
                        case Ev.RoundStart:
                            Assert.IsFalse(inDeal, "a new deal started while the previous one was still running (seat " + r.Seat + ", deal " + e.dealNo + ")");
                            Assert.AreEqual(lastDealNo + 1, e.dealNo, "every deal has its own number");
                            Assert.AreEqual(4, e.cards.Length, "the first deal is four cards");
                            inDeal = true; second = false; bidding = true;
                            first = e.cards.ToList();
                            starts++;
                            break;
                        case Ev.BidMade:
                            Assert.IsTrue(inDeal, "a bid was made outside a deal");
                            break;
                        case Ev.SecondDeal:
                            Assert.IsTrue(inDeal && bidding, "the second four cards came without a first deal");
                            Assert.IsFalse(second, "the second four cards were dealt twice in one deal (seat " + r.Seat + ", deal " + e.dealNo + ")");
                            second = true;
                            secondDeals++;
                            var all = e.cards.ToList();
                            if (e.hidden >= 0) all.Add(e.hidden);
                            Assert.AreEqual(8, all.Count, "the second deal shows all eight cards");
                            foreach (int c in first) CollectionAssert.Contains(all, c, "a card of the first four vanished from the hand");
                            break;
                        case Ev.PlayStart:
                            Assert.IsTrue(second, "play started before the other four cards were dealt");
                            bidding = false;
                            break;
                        case Ev.Redeal:
                            Assert.IsTrue(inDeal && second, "a redeal came outside a deal");
                            inDeal = false; redeals++;
                            break;
                        case Ev.RoundEnd:
                            Assert.IsTrue(inDeal && second, "a round ended that never had its second deal");
                            inDeal = false; ends++;
                            break;
                    }
                    if (e.dealNo > 0) lastDealNo = e.dealNo;
                }
                Assert.AreEqual(starts - (inDeal && !second ? 1 : 0), secondDeals, "exactly one second deal per started deal");
                Assert.AreEqual(starts, ends + redeals + (inDeal ? 1 : 0), "every deal ended as a round or a redeal");
            }
        }

        [Test]
        public void AllFourSeatsSeeTheSameDealsInTheSameOrder()
        {
            var rec = Play(7, 60);
            var types0 = rec[0].Events.Select(e => e.type).ToList();
            for (int s = 1; s < 4; s++)
                CollectionAssert.AreEqual(types0.Take(rec[s].Events.Count).ToList(), rec[s].Events.Select(e => e.type).Take(types0.Count).ToList(), "seat " + s + " saw other events than seat 0");
        }

        [Test]
        public void ARedealComesOnlyFromAnInvalidDealAndKeepsTheRoundNumber()
        {
            // the rule check on its own: a hand of four Jacks, or no card points at all, is invalid; an ordinary deal is not
            var normal = Deck.Deal(new Random(5)).Select(h => (IReadOnlyList<Card>)h).ToArray();
            if (DealCheck.CheckHands(normal) != InvalidDeal.None) normal = Deck.Deal(new Random(6)).Select(h => (IReadOnlyList<Card>)h).ToArray();
            Assert.AreEqual(InvalidDeal.None, DealCheck.CheckHands(normal));
            var jacks = new IReadOnlyList<Card>[]
            {
                new[] { new Card(Suit.Spades, Rank.Jack), new Card(Suit.Hearts, Rank.Jack), new Card(Suit.Clubs, Rank.Jack), new Card(Suit.Diamonds, Rank.Jack), new Card(Suit.Spades, Rank.Ace), new Card(Suit.Spades, Rank.Ten), new Card(Suit.Spades, Rank.Nine), new Card(Suit.Spades, Rank.King) },
                normal[1], normal[2], normal[3]
            };
            Assert.AreEqual(InvalidDeal.FourJacks, DealCheck.CheckHands(jacks));

            // and in a long run, the round number only moves when a round is finished, never on a redeal
            CheckRoundNumbers(Play(21, 300)[0], 21);
        }

        /// <summary>
        /// Each deal's round number follows how the last one ended: the same after a redeal, one more after a finished round, and back to 1
        /// when that round ended the match (the number on a RoundEnd already counts the next deal, so only RoundStarts are compared).
        /// </summary>
        static void CheckRoundNumbers(Recorder r, int seed)
        {
            int round = 0;
            Ev prev = Ev.RoundEnd;
            bool over = true;
            int redeals = 0;
            foreach (var e in r.Events.Where(e => e.type == Ev.RoundStart || e.type == Ev.RoundEnd || e.type == Ev.Redeal))
            {
                if (e.type == Ev.RoundStart)
                {
                    int expect = round == 0 || (prev == Ev.RoundEnd && over) ? 1 : prev == Ev.RoundEnd ? round + 1 : round;
                    Assert.AreEqual(expect, e.roundNo, "deal " + e.dealNo + " (seed " + seed + ") after a " + (prev == Ev.Redeal ? "redeal" : "finished round") + " has the wrong round number");
                    round = e.roundNo;
                }
                else if (e.type == Ev.Redeal) redeals++;
                else over = e.matchOver;
                prev = e.type;
            }
        }

        [Test]
        public void TheSameSeedDealsTheSameWhateverTheTheme()
        {
            string baseline = null;
            int keep = Themes.Current.Index;
            try
            {
                for (int t = 0; t < 4; t++)
                {
                    Themes.Apply(t); // a theme only recolours and restyles: the engine never reads it, so nothing may change
                    string sig = Signature(Play(33, 25)[0]);
                    if (baseline == null) baseline = sig;
                    else Assert.AreEqual(baseline, sig, "theme " + t + " changed what the table dealt, bid or scored");
                }
            }
            finally { Themes.Apply(keep); }
        }

        [Test]
        public void ASecondSubscriptionOfTheSameScreenDoesNotDoubleTheEvents()
        {
            var s = NewSession(9, false);
            var once = new Recorder(0);
            s.AddListener(0, once);
            s.AddListener(0, once);
            s.AddListener(0, once);
            Drive(s, once, 3);
            int redeals = once.Events.Count(e => e.type == Ev.Redeal);
            Assert.AreEqual(3 + redeals, once.Events.Count(e => e.type == Ev.RoundStart), "each of the three deals was told once, not once per subscription");
            Assert.AreEqual(3 + redeals, once.Events.Count(e => e.type == Ev.SecondDeal), "each second deal was told once");
        }

        // ------------------------------------------------------------------------------------------ bidding

        [Test]
        public void BiddingNeverDealsAndTheHandIsTheSameFromTheFirstBidToTheSecondDeal()
        {
            var rec = Play(14, 120)[0];
            int bids = 0;
            bool afterStart = false;
            foreach (var e in rec.Events)
            {
                if (e.type == Ev.RoundStart) afterStart = true;
                if (e.type == Ev.BidMade) { bids++; Assert.IsTrue(afterStart); }
                if (e.type == Ev.BidTurn || e.type == Ev.BidMade) Assert.IsNull(e.cards, "a bid event carried cards, so it could redraw the hand");
            }
            Assert.Greater(bids, 100, "the run made bids");
        }

        // ------------------------------------------------------------------------------------------ scoring

        [Test]
        public void TrickPointsAreAwardedToTheWinnersTeamAndAddUpTo28()
        {
            var rec = Play(5, 150)[0];
            int[] cum = new int[2];
            int tricks = 0, full = 0;
            foreach (var e in rec.Events)
            {
                if (e.type == Ev.RoundStart) { cum = new int[2]; tricks = 0; }
                if (e.type == Ev.TrickWon)
                {
                    int pts = e.trick.Sum(x => CardCode.To(x % 100).Points);
                    Assert.AreEqual(pts, e.amount, "the trick's points are the points of its four cards");
                    cum[e.winner & 1] += pts;
                    tricks++;
                    Assert.AreEqual(cum[0], e.points[0], "team 0's points after trick " + tricks);
                    Assert.AreEqual(cum[1], e.points[1], "team 1's points after trick " + tricks);
                    if (tricks == 8) { Assert.AreEqual(28, cum[0] + cum[1], "the eight tricks hold all 28 points"); full++; }
                }
            }
            Assert.Greater(full, 20, "enough complete rounds were played to check");
        }

        [Test]
        public void ABidIsMadeExactlyWhenItsTeamReachedTheTargetAndTheScoreboardShowsTheSamePoints()
        {
            var rec = Play(8, 200)[0];
            int[] last = new int[2];
            int checkedRounds = 0;
            foreach (var e in rec.Events)
            {
                if (e.type == Ev.TrickWon) last = (int[])e.points.Clone();
                if (e.type != Ev.RoundEnd || e.skipped || e.contract == (int)Contract.Thani) continue;
                Assert.AreEqual(last[0], e.points[0], "the round end shows other points than the last trick did");
                Assert.AreEqual(last[1], e.points[1]);
                Assert.AreEqual(last[e.bidderTeam] >= e.target, e.bidMade, "bid " + e.target + " with " + last[e.bidderTeam] + " points");
                checkedRounds++;
            }
            Assert.Greater(checkedRounds, 100);
        }

        // ------------------------------------------------------------------------------------------ modes

        [Test]
        public void ASingleRoundEndsTheGameAfterEveryDealAndAMultiRoundGameCountsRounds()
        {
            var single = Play(3, 40, true)[0];
            Assert.AreEqual(40, single.Events.Count(e => e.type == Ev.RoundEnd && e.matchOver && e.single), "every Single Round deal was a finished game");

            CheckRoundNumbers(single, 3); // every Single Round deal is round 1 of its own game
            Assert.IsTrue(single.Events.Where(e => e.type == Ev.RoundStart).All(e => e.roundNo == 1), "a Single Round game is always round 1");

            var multi = Play(3, 40, false)[0];
            CheckRoundNumbers(multi, 3);
            Assert.Greater(multi.Events.Where(e => e.type == Ev.RoundStart).Max(e => e.roundNo), 1, "a Multi Round game goes on to a second round");
        }
    }
}
