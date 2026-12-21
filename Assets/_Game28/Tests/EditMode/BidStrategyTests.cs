using System;
using System.Collections.Generic;
using System.Linq;
using Game28.Core;
using NUnit.Framework;
using static Game28.Tests.TestDeals;

namespace Game28.Tests
{
    public class BidStrategyTests
    {
        /// <summary>Gives each seat the listed cards as its first four; the rest of the pack is dealt out to fill the hands.</summary>
        static Card[][] DealWith(string seat0, string seat1, string seat2, string seat3)
        {
            var firsts = new[] { Hand(seat0), Hand(seat1), Hand(seat2), Hand(seat3) };
            var used = new HashSet<Card>(firsts.SelectMany(h => h));
            var rest = new Queue<Card>(Deck.Full().Where(c => !used.Contains(c)));
            return firsts.Select(h => h.Concat(Enumerable.Range(0, 4).Select(_ => rest.Dequeue())).ToArray()).ToArray();
        }

        // four hands of first cards that never overlap, so any of them can sit in any seat
        const string Weak = "S7 H7 D7 C7", Weak2 = "S8 H8 D8 C8", Weak3 = "SQ HQ DQ CQ", Weak4 = "SK HK DK CK";
        const string Strong = "SJ HJ S9 SA", Strong2 = "DJ CJ D9 DA";

        /// <summary>Dealer 3, so seat 0 must open; seat 0 bids 14 and the bid goes to seat 1.</summary>
        static Round AfterOpening(Card[][] deal, RuleSet rules = null)
        {
            var round = new Round(rules ?? RuleSet.Standard(), 3, deal);
            Assert.IsTrue(round.TryBid(0, round.MinimumBidFor(0)));
            return round;
        }

        [Test]
        public void TheForcedOpenerBidsTheMinimumWhateverTheyHold()
        {
            var round = new Round(RuleSet.Standard(), 3, DealWith(Weak, Strong, Weak2, Weak3));
            Assert.IsFalse(round.CanPass(0));
            Assert.AreEqual(round.MinimumBidFor(0), BidStrategy.Choose(round, 0));
        }

        [Test]
        public void ANothingHandPassesAnOpponentsBid()
        {
            var round = AfterOpening(DealWith(Weak, Weak2, Strong, Weak3));
            Assert.AreEqual(0, BidStrategy.Choose(round, 1));
        }

        [Test]
        public void AStrongHandBidsAfterAnOpponentsMinimumBid()
        {
            var round = AfterOpening(DealWith(Weak, "SJ HJ DJ S9", Weak2, Weak3));
            Assert.GreaterOrEqual(BidStrategy.Choose(round, 1), round.MinimumBidFor(1));
        }

        [Test]
        public void MoreJacksNeverMeanFewerBids()
        {
            // across many hands, a hand with more Jacks is never less willing to bid than the same hand with one fewer
            int checkedPairs = 0;
            for (int seed = 0; seed < 300; seed++)
            {
                var rng = new Random(seed);
                var deal = Deck.Deal(rng);
                var round = new Round(RuleSet.Standard(), 3, deal);
                round.TryBid(0, 14);
                var a = BidStrategy.Assess(round, 1);
                // swap a Jack into seat 1's first four from wherever it sits
                var four = round.FirstFour(1);
                int blank = -1;
                for (int i = 0; i < 4 && blank < 0; i++) if (four[i].Points == 0) blank = i;
                if (four.Any(c => c.Rank == Rank.Jack) || blank < 0) continue;
                var swapped = deal.Select(h => h.ToArray()).ToArray();
                var jack = deal.SelectMany((h, s) => h.Select((c, i) => (c, s, i))).First(x => x.c.Rank == Rank.Jack && x.s != 1);
                (swapped[1][blank], swapped[jack.s][jack.i]) = (swapped[jack.s][jack.i], swapped[1][blank]);
                var round2 = new Round(RuleSet.Standard(), 3, swapped);
                round2.TryBid(0, 14);
                var b = BidStrategy.Assess(round2, 1);
                Assert.GreaterOrEqual(b.ExpectedPoints, a.ExpectedPoints - 1e-9, "seed " + seed);
                checkedPairs++;
            }
            Assert.Greater(checkedPairs, 50);
        }

        [Test]
        public void AnOrdinaryHandLeavesItsPartnersBidAlone()
        {
            // seat 0 bids, seat 1 passes, seat 2's turn is not first: build via the real flow and look at seat 2 (partner of seat 0)
            var round = new Round(RuleSet.Standard(), 3, DealWith(Strong, Weak, Weak4, Weak2));
            round.TryBid(0, 14);
            round.TryPass(1);
            Assert.AreEqual(0, BidStrategy.Choose(round, 2), "no reason to take the contract off a partner who holds the strong hand");
        }

        [Test]
        public void AFarStrongerHandMayJumpOverItsPartnersBidButOnlyToTwentyOrMore()
        {
            int jumps = 0;
            for (int seed = 0; seed < 2000; seed++)
            {
                var round = new Round(RuleSet.Standard(), 3, Deck.Deal(new Random(seed)));
                round.TryBid(0, 14);
                round.TryPass(1);
                int call = BidStrategy.Choose(round, 2);
                if (call == 0) continue;
                jumps++;
                Assert.GreaterOrEqual(call, Scoring.HighBidFrom, "seed " + seed);
            }
            Assert.Less(jumps, 100, "a partner is rarely overbid");
        }

        [Test]
        public void ThereIsNoActionWhenAPartnerHoldsABidOfTwentyOrMore()
        {
            var round = new Round(RuleSet.Standard(), 3, DealWith(Strong, Weak, Strong2, Weak2));
            round.TryBid(0, 20);
            round.TryPass(1);
            Assert.IsFalse(round.CanBid(2));
            Assert.AreEqual(0, BidStrategy.Choose(round, 2));
        }

        [Test]
        public void TheSameSituationAlwaysGivesTheSameAnswer()
        {
            for (int seed = 0; seed < 100; seed++)
            {
                var deal = Deck.Deal(new Random(seed));
                var a = new Round(RuleSet.Standard(), seed % 4, deal);
                var b = new Round(RuleSet.Standard(), seed % 4, deal);
                Assert.AreEqual(BidStrategy.Choose(a, a.BidTurn), BidStrategy.Choose(b, b.BidTurn));
            }
        }

        [Test]
        public void BidLogRecordsEveryActionInOrder()
        {
            var round = new Round(RuleSet.Standard(), 3, Deck.Deal(new Random(1)));
            round.TryBid(0, 14);
            round.TryPass(1);
            round.TryPass(3);
            round.TryPass(2);
            Assert.AreEqual(4, round.BidLog.Count);
            Assert.IsTrue(round.BidLog[0].Forced);
            Assert.AreEqual(14, round.BidLog[0].Amount);
            Assert.IsTrue(round.BidLog[1].IsPass && round.BidLog[1].Free);
            Assert.AreEqual(14, round.BidLog[1].Level);
        }

        [Test]
        public void WhateverTheTableDoesTheActionIsAlwaysLegal()
        {
            // random players bid and pass at random, and the strategy answers every turn it gets; the driver rejects an illegal answer
            int turns = 0;
            for (int seed = 0; seed < 1500; seed++)
            {
                var rng = new Random(seed);
                var rules = seed % 3 == 0 ? RuleSet.Relaxed() : RuleSet.Standard();
                var round = new Round(rules, seed % 4, Deck.Deal(rng));
                var smart = new SimpleBot(rng);
                int guard = 0;
                while (round.Phase == RoundPhase.Bidding)
                {
                    int seat = round.BidTurn;
                    if (seat % 2 == 0)
                    {
                        BotDriver.Act(round, smart);
                    }
                    else if (round.CanPass(seat) && rng.Next(3) > 0) round.TryPass(seat);
                    else round.TryBid(seat, round.MinimumBidFor(seat) + rng.Next(4));
                    turns++;
                    Assert.Less(++guard, 60, "seed " + seed);
                }
            }
            Assert.Greater(turns, 3000);
        }

        [Test]
        public void ChancesFallAsTheBidRisesAndSumsAreSane()
        {
            var t = BidTuning.Default();
            double last = 1;
            for (int bid = 14; bid <= 28; bid++)
            {
                double p = BidStrategy.MakeChance(14, bid, t);
                Assert.Less(p, last);
                Assert.That(p, Is.InRange(0.0, 1.0));
                last = p;
            }
            Assert.AreEqual(0.5, BidStrategy.Phi(0), 1e-6);
            Assert.AreEqual(0.8413, BidStrategy.Phi(1), 1e-3);
        }

        [Test]
        public void SingleRoundBreaksEvenAtHalfAndMultiRoundNeedsMore()
        {
            Assert.AreEqual(0.5, BidStrategy.BreakEven(14, true), 1e-9);
            Assert.Greater(BidStrategy.BreakEven(14, false), 0.6);
            Assert.AreEqual(0.0, BidStrategy.Value(BidStrategy.BreakEven(14, false), 14, false), 1e-9);
        }

        [Test]
        public void SingleRoundPlayersBidMoreOftenThanMultiRoundPlayers()
        {
            int single = 0, multi = 0;
            for (int seed = 0; seed < 1500; seed++)
            {
                var deal = Deck.Deal(new Random(seed));
                var a = new Round(RuleSet.Standard(), 3, deal);
                a.TryBid(0, 14);
                var b = new Round(Single(), 3, deal);
                b.TryBid(0, 14);
                if (BidStrategy.Choose(a, 1) > 0) multi++;
                if (BidStrategy.Choose(b, 1) > 0) single++;
            }
            Assert.Greater(single, multi);
        }

        static RuleSet Single()
        {
            var r = RuleSet.Standard();
            r.Mode = MatchMode.Single;
            return r;
        }
    }
}
