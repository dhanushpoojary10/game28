using System;
using System.Collections.Generic;
using System.Linq;
using Game28.Core;
using NUnit.Framework;
using static Game28.Tests.TestDeals;

namespace Game28.Tests
{
    /// <summary>The partner restriction in Stage 1: you may not casually raise your own partner's bid.</summary>
    public class PartnerBiddingTests
    {
        // dealer 0: bidding goes 1, 2, 3, 0. Partners are 0 and 2, and 1 and 3.
        static Round Fresh() => new Round(RuleSet.Standard(), 0, DealA());

        [Test]
        public void OverYourPartnersLowBidYouMustPassOrJumpToTwenty()
        {
            var round = Fresh();
            round.TryBid(1, 14);
            round.TryPass(2);                                   // an opponent passes: nobody overcalled
            round.TryPass(0);                                   // seat 3 waited for the dealer, who also passes
            Assert.AreEqual(20, round.MinimumBidFor(3), "seat 3's partner (seat 1) holds a bid of 14");
            Assert.IsTrue(round.CanPass(3));
            Assert.IsFalse(round.TryBid(3, 15));
            Assert.IsFalse(round.TryBid(3, 19));
            Assert.IsTrue(round.TryBid(3, 20));
        }

        [Test]
        public void OverYourPartnersHighBidYouCanOnlyPass()
        {
            var round = Fresh();
            round.TryBid(1, 20);
            round.TryPass(2);
            round.TryPass(0);
            Assert.IsFalse(round.CanBid(3));
            Assert.IsFalse(round.TryBid(3, 21));
            Assert.IsTrue(round.TryPass(3));
        }

        [Test]
        public void OnceAnOpponentOverbidsThePartnerIsFreeAgain()
        {
            var round = Fresh();
            round.TryBid(1, 14);
            round.TryBid(2, 15);                                // an opponent of seats 1 and 3 overcalls
            Assert.AreEqual(16, round.MinimumBidFor(3), "seat 3 may make any valid higher bid");
            Assert.IsTrue(round.TryBid(3, 16));
        }

        [Test]
        public void TheRuleFollowsTheHolderSoTheNextPartnerIsNotLimited()
        {
            var round = Fresh();
            round.TryBid(1, 14);
            round.TryBid(2, 15);
            round.TryBid(3, 16);                                // seat 3 now holds, and its partner (seat 1) has already acted
            Assert.AreEqual(17, round.MinimumBidFor(0), "seat 0's partner (seat 2) does not hold the bid");
        }

        [Test]
        public void TheOpenerIsNeverLimitedByThisRule()
        {
            var round = Fresh();
            Assert.AreEqual(14, round.MinimumBidFor(1));
        }
    }

    public class OvercallTests
    {
        // DealA, dealer 0. Seat 1 opens with 14, seat 3 (its partner) jumps to the given bid (20 or more) with clubs, seats 2 and 0 pass.
        // Stage 2 then goes 1, 2, 3, 0: everybody has a turn, the Stage 1 winner (seat 3) too.
        static Round HolderIs3(int stage1Bid = 20)
        {
            var round = new Round(RuleSet.Standard(), 0, DealA());
            round.TryBid(1, 14); round.TryPass(2); round.TryPass(0); round.TryBid(3, stage1Bid);
            Assert.IsTrue(round.TrySetTrump(3, Suit.Clubs));
            Assert.AreEqual(RoundPhase.Overcall, round.Phase);
            return round;
        }

        // Seat 1 opens with 14 and holds with hearts, everybody else passes. Stage 2 then goes 1, 2, 3, 0.
        static Round HolderIs1()
        {
            var round = new Round(RuleSet.Standard(), 0, DealA());
            round.TryBid(1, 14); round.TryPass(2); round.TryPass(0); round.TryPass(3);
            Assert.IsTrue(round.TrySetTrump(1, Suit.Hearts));
            Assert.AreEqual(RoundPhase.Overcall, round.Phase);
            return round;
        }

        [Test]
        public void Stage2ShowsAllEightCardsAndEverySeatHasATurnTheStage1WinnerToo()
        {
            var round = HolderIs3();
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 0 }, round.OvercallOrder.ToArray());
            Assert.AreEqual(1, round.OvercallTurn);
            Assert.AreEqual(8, round.VisibleHand(0).Count);
            Assert.AreEqual(7, round.VisibleHand(3).Count, "the bidder's trump card is face down");
            Assert.AreEqual(8, round.CardsLeft(3));
        }

        static Round HolderIs3With(RuleSet rules, int stage1Bid)
        {
            var round = new Round(rules, 0, DealA());
            round.TryBid(1, 14); round.TryPass(2); round.TryPass(0); round.TryBid(3, stage1Bid);
            Assert.IsTrue(round.TrySetTrump(3, Suit.Clubs));
            return round;
        }

        [TestCase(22), TestCase(23), TestCase(24)]
        public void TheHouseRuleRaisesTheLowestOvercall(int floor)
        {
            var rules = RuleSet.Standard(); rules.MinOvercall = floor;
            var round = HolderIs3With(rules, 20);
            round.TryPassOvercall(1); round.TryPassOvercall(2);
            Assert.AreEqual(floor, round.MinimumOvercallFor(3));
            if (floor > 22) Assert.IsFalse(round.TryOvercall(3, floor - 1), "below the table's lowest overcall");
            Assert.IsTrue(round.TryOvercall(3, floor));
        }

        [Test]
        public void ABidAboveTheHouseMinimumStillSetsTheFloor()
        {
            var rules = RuleSet.Standard(); rules.MinOvercall = 23;
            var round = HolderIs3With(rules, 24);
            round.TryPassOvercall(1); round.TryPassOvercall(2);
            Assert.AreEqual(25, round.MinimumOvercallFor(3));
        }

        [TestCase(0, 22), TestCase(21, 22), TestCase(25, 24), TestCase(23, 23)]
        public void AnOutOfRangeMinimumIsKeptInside22To24(int saved, int expected)
        {
            var rules = RuleSet.Standard(); rules.MinOvercall = saved;
            Assert.AreEqual(expected, rules.OvercallFloor);
        }

        [Test]
        public void TheStage1WinnerMayOvercallHimselfAndThenLaysANewTrumpCard()
        {
            var round = HolderIs3();
            round.TryPassOvercall(1); round.TryPassOvercall(2);
            Assert.AreEqual(3, round.OvercallTurn);
            Assert.IsTrue(round.CanOvercall(3));
            Assert.AreEqual(22, round.MinimumOvercallFor(3));
            Assert.IsTrue(round.TryOvercall(3, 22));
            Assert.IsTrue(round.TrumpCancelled);
            Assert.AreEqual(3, round.Stage1Bidder);
            Assert.AreEqual(3, round.HighBidder);
            Assert.IsTrue(round.TryPassOvercall(0));
            Assert.AreEqual(RoundPhase.ChoosingTrump, round.Phase);
            Assert.AreEqual(8, round.TrumpChoices(3).Count);
            Assert.IsTrue(round.TrySetTrump(3, round.TrumpChoices(3)[0]));
        }

        [Test]
        public void TheStage1WinnerMayAlsoJustPassAndKeepHisBid()
        {
            var round = HolderIs3();
            round.TryPassOvercall(1); round.TryPassOvercall(2);
            Assert.IsTrue(round.CanCallThani(3), "the Stage 1 winner may call Single Hand even though he bid");
            Assert.IsTrue(round.TryPassOvercall(3));
            Assert.IsTrue(round.TryPassOvercall(0));
            Assert.AreEqual(RoundPhase.Playing, round.Phase);
            Assert.AreEqual(Contract.Normal, round.Contract);
            Assert.AreEqual(3, round.HighBidder);
        }

        [Test]
        public void ThePartnerOfTheStage1WinnerIsNotHeldBackInStage2()
        {
            var round = HolderIs3();
            Assert.AreEqual(1, round.OvercallTurn, "seat 1 is the winner's partner");
            Assert.IsFalse(round.IsPartnerLocked(1), "only a Stage 2 overcall holds a partner back, not the Stage 1 bid");
            Assert.IsTrue(round.CanOvercall(1));
            Assert.IsTrue(round.TryOvercall(1, 22));
        }

        [Test]
        public void AFirstCallersPartnerWaitsAndAnswersWhenTheDealerOutbids()
        {
            var round = HolderIs3();
            Assert.IsTrue(round.TryOvercall(1, 22));             // seat 1 holds; its partner (seat 3) now waits
            Assert.IsTrue(round.TryPassOvercall(2));
            Assert.AreEqual(0, round.OvercallTurn, "seat 3 is put behind the dealer");
            Assert.IsTrue(round.TryOvercall(0, 23));             // the dealer takes the top bid from seat 1
            Assert.AreEqual(3, round.OvercallTurn, "so seat 3 answers now");
            Assert.IsTrue(round.CanOvercall(3));
            Assert.AreEqual(24, round.MinimumOvercallFor(3));
            Assert.IsTrue(round.TryPassOvercall(3));
            Assert.AreEqual(RoundPhase.ChoosingTrump, round.Phase);
            Assert.AreEqual(0, round.HighBidder);
        }

        [Test]
        public void APartnerWhoIsStillHoldingAtTheEndMayOnlyPassOrCallSingleHand()
        {
            var round = HolderIs3();
            Assert.IsTrue(round.TryOvercall(1, 22));
            Assert.IsTrue(round.TryPassOvercall(2));
            Assert.IsTrue(round.TryPassOvercall(0));             // the dealer passes: seat 3's partner still holds
            Assert.AreEqual(RoundPhase.Overcall, round.Phase);
            Assert.AreEqual(3, round.OvercallTurn, "seat 3 now has its turn");
            Assert.IsFalse(round.CanOvercall(3), "it may not bid higher than its own teammate");
            Assert.IsFalse(round.TryOvercall(3, 23));
            Assert.IsTrue(round.CanPassOvercall(3));
            Assert.IsTrue(round.CanCallThani(3), "but it may declare Single Hand, even though it bid in Stage 1");
            Assert.IsTrue(round.TryPassOvercall(3));
            Assert.AreEqual(RoundPhase.ChoosingTrump, round.Phase);
            Assert.AreEqual(1, round.HighBidder);
        }

        [Test]
        public void ThePartnerCanCallSingleHandInsteadOfPassing()
        {
            var round = HolderIs3();
            round.TryOvercall(1, 22); round.TryPassOvercall(2); round.TryPassOvercall(0);
            Assert.IsTrue(round.TryCallThani(3));
            Assert.AreEqual(Contract.Thani, round.Contract);
            Assert.AreEqual(3, round.HighBidder);
        }

        [Test]
        public void IfTheDealerRaisesTheWaitingStage1WinnerMayBidHigherOrCallSingleHand()
        {
            var round = HolderIs3();
            Assert.IsTrue(round.TryOvercall(1, 22));
            Assert.IsTrue(round.TryPassOvercall(2));
            Assert.IsTrue(round.TryOvercall(0, 23));             // the dealer raises over seat 1
            Assert.AreEqual(3, round.OvercallTurn);
            Assert.IsTrue(round.CanOvercall(3));
            Assert.IsTrue(round.CanCallThani(3), "the Stage 1 winner may call Single Hand here");
            Assert.IsTrue(round.TryCallThani(3));
        }

        [Test]
        public void ThePartnerOfAnOpponentsOvercallHasALimitedLastTurn()
        {
            var round = HolderIs3();
            Assert.IsTrue(round.TryPassOvercall(1));
            Assert.IsTrue(round.TryOvercall(2, 22));             // seat 0 is seat 2's partner and has never bid
            Assert.IsTrue(round.TryPassOvercall(3));
            Assert.AreEqual(0, round.OvercallTurn);
            Assert.IsFalse(round.CanOvercall(0), "its partner holds the top overcall");
            Assert.IsTrue(round.CanCallThani(0));
            Assert.IsTrue(round.TryPassOvercall(0));
            Assert.AreEqual(RoundPhase.ChoosingTrump, round.Phase);
        }

        [Test]
        public void EverySeatActsExactlyOnceInEachStageWhateverIsChosen()
        {
            for (int seed = 0; seed < 300; seed++)
            {
                var rng = new System.Random(seed);
                var round = new Round(RuleSet.Standard(), seed % 4, Deck.Deal(rng));
                var acted = new int[4];
                while (round.Phase == RoundPhase.Bidding)
                {
                    int s = round.BidTurn;
                    acted[s]++;
                    bool bid = !round.CanPass(s) || (round.CanBid(s) && rng.Next(3) == 0);
                    Assert.IsTrue(bid ? round.TryBid(s, round.MinimumBidFor(s)) : round.TryPass(s));
                }
                for (int s = 0; s < 4; s++) Assert.AreEqual(1, acted[s], "seed " + seed + " seat " + s);
                Assert.IsTrue(round.TrySetTrump(round.HighBidder, round.TrumpChoices(round.HighBidder)[0]));
                var answered = new int[4];
                while (round.Phase == RoundPhase.Overcall)
                {
                    int s = round.OvercallTurn;
                    answered[s]++;
                    if (round.PartnerHoldsOvercall(s)) Assert.IsFalse(round.CanOvercall(s), "a seat held back by its partner may only pass or call Single Hand");
                    if (round.CanOvercall(s) && rng.Next(3) == 0) round.TryOvercall(s, round.MinimumOvercallFor(s));
                    else Assert.IsTrue(round.TryPassOvercall(s));
                }
                for (int s = 0; s < 4; s++) Assert.LessOrEqual(answered[s], 1, "seed " + seed + " seat " + s);
            }
        }

        [Test]
        public void OnlyTheSeatWhoseTurnItIsMayAnswer()
        {
            var round = HolderIs3();
            Assert.AreEqual(1, round.OvercallTurn);
            Assert.IsFalse(round.TryPassOvercall(2));
            Assert.IsFalse(round.TryOvercall(0, 22));
        }

        [Test]
        public void AnOpponentOvercallsFrom22AndTheOldTrumpGoesBackToItsOwner()
        {
            var round = HolderIs1();
            Assert.IsTrue(round.TryPassOvercall(1));             // the Stage 1 winner goes first and passes
            Assert.AreEqual(22, round.MinimumOvercallFor(2));
            Assert.IsFalse(round.TryOvercall(2, 21));
            Assert.IsFalse(round.TryOvercall(2, 28), "28 is not an overcall; that is Thani");
            Assert.IsTrue(round.TryOvercall(2, 22));
            Assert.IsFalse(round.HiddenTrumpCard.HasValue, "the old hidden card is cancelled");
            Assert.IsTrue(round.TrumpCancelled);
            Assert.AreEqual(8, round.VisibleHand(1).Count, "and returned to the old bidder's hand");
            Assert.AreEqual(2, round.HighBidder);
            Assert.AreEqual(22, round.HighBid);
            Assert.AreEqual(Contract.Overcall, round.Contract);
            Assert.AreEqual(1, round.Stage1Bidder);
            Assert.AreEqual(14, round.Stage1Bid);
        }

        [Test]
        public void ALaterOvercallMustBeHigherAndThePartnerOfTheHolderIsSkipped()
        {
            var round = HolderIs1();
            round.TryPassOvercall(1);
            round.TryOvercall(2, 23);
            Assert.AreEqual(24, round.MinimumOvercallFor(3));
            Assert.IsFalse(round.TryOvercall(3, 23));
            Assert.IsTrue(round.TryPassOvercall(3));
            Assert.IsFalse(round.CanOvercall(0), "seat 0's partner (seat 2) holds the overcall: it may only pass or call Single Hand");
            Assert.IsTrue(round.TryPassOvercall(0));
            Assert.AreEqual(RoundPhase.ChoosingTrump, round.Phase);
            Assert.AreEqual(2, round.HighBidder);
        }

        [Test]
        public void TheNewBidderLaysOneOfTheirEightCardsFaceDownAndPlayStarts()
        {
            var round = HolderIs1();
            round.TryPassOvercall(1);
            round.TryOvercall(2, 22);
            round.TryPassOvercall(3);
            round.TryPassOvercall(0);
            Assert.AreEqual(8, round.TrumpChoices(2).Count, "all eight cards, not just the first four");
            Assert.IsFalse(round.TrySetTrump(1, Suit.Hearts), "only the new bidder chooses");
            Assert.IsFalse(round.TrySetTrump(2, C("SJ")), "the card must be one of the bidder's own");
            Assert.IsTrue(round.TrySetTrump(2, C("CK")), "a card from the second four is allowed");
            Assert.AreEqual(Suit.Clubs, round.Trump);
            Assert.AreEqual(C("CK"), round.HiddenTrumpCard.Value);
            Assert.AreEqual(7, round.VisibleHand(2).Count);
            Assert.AreEqual(RoundPhase.Playing, round.Phase);
            Assert.AreEqual(1, round.TurnSeat);
            Assert.AreEqual(22, round.Target);
        }

        [Test]
        public void WithNoOvercallTheStage1BidAndTrumpStand()
        {
            var round = HolderIs3();
            Assert.IsTrue(round.TryPassOvercall(1));
            Assert.IsTrue(round.TryPassOvercall(2));
            Assert.IsTrue(round.TryPassOvercall(3));
            Assert.IsTrue(round.TryPassOvercall(0));
            Assert.AreEqual(RoundPhase.Playing, round.Phase);
            Assert.AreEqual(Contract.Normal, round.Contract);
            Assert.AreEqual(3, round.HighBidder);
            Assert.AreEqual(C("C10"), round.HiddenTrumpCard.Value);
            Assert.IsFalse(round.TrumpCancelled);
        }

        [Test]
        public void TheOvercallMustBeatTheStage1BidWhenThatIsAlready22OrMore()
        {
            var round = HolderIs3(24);
            round.TryPassOvercall(1);
            Assert.AreEqual(25, round.MinimumOvercallFor(2));
            Assert.IsFalse(round.TryOvercall(2, 24));
            Assert.IsTrue(round.TryOvercall(2, 25));
        }

        [Test]
        public void At27OnlyThaniIsLeft()
        {
            var round = HolderIs3(27);
            round.TryPassOvercall(1);
            Assert.IsFalse(round.CanOvercall(2));
            Assert.IsTrue(round.CanCallThani(2));
        }

        [Test]
        public void ThaniIsForPlayersWhoNeverBid()
        {
            // Stage 1: seat 1 opens 14, seat 2 bids 15 and holds; seats 3 and 0 pass. Stage 2 order: 1, 2, 3, 0.
            var round = new Round(RuleSet.Standard(), 0, DealA());
            round.TryBid(1, 14); round.TryBid(2, 15); round.TryPass(3); round.TryPass(0);
            round.TrySetTrump(2, Suit.Diamonds);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 0 }, round.OvercallOrder.ToArray());

            Assert.IsFalse(round.CanCallThani(1), "seat 1 bid 14 in Stage 1");
            round.TryPassOvercall(1);
            Assert.IsTrue(round.CanCallThani(2), "seat 2 holds the Stage 1 bid, and the Stage 1 winner may call Single Hand");
            round.TryPassOvercall(2);
            Assert.IsTrue(round.CanCallThani(3), "seat 3 passed in Stage 1, so it never bid");
        }

        [Test]
        public void StageTwoScoringRowsMatchTheRulebook()
        {
            Assert.AreEqual(2, Scoring.ForMade(Contract.Overcall, 22));
            Assert.AreEqual(2, Scoring.ForMade(Contract.Overcall, 24));
            Assert.AreEqual(3, Scoring.ForMade(Contract.Overcall, 25));
            Assert.AreEqual(3, Scoring.ForMade(Contract.Overcall, 27));
            Assert.AreEqual(3, Scoring.ForMissed(Contract.Overcall, 22));
            Assert.AreEqual(3, Scoring.ForMissed(Contract.Overcall, 27));
            Assert.AreEqual(3, Scoring.ForMade(Contract.Thani, 28));
            Assert.AreEqual(4, Scoring.ForMissed(Contract.Thani, 28));
            Assert.AreEqual(1, Scoring.ForMade(Contract.Normal, 14));
            Assert.AreEqual(3, Scoring.ForMissed(Contract.Normal, 20));
        }

        [Test]
        public void AnOvercallResultIsScoredByTheOvercallRow()
        {
            var made = new RoundResult(2, 25, 25, 25, Contract.Overcall, 5);
            Assert.IsTrue(made.BidMade);
            Assert.AreEqual(3, made.GamePointsAwarded);
            var missed = new RoundResult(2, 22, 22, 18, Contract.Overcall, 4);
            Assert.IsFalse(missed.BidMade);
            Assert.AreEqual(1, missed.ScoringTeam);
            Assert.AreEqual(3, missed.GamePointsAwarded);
        }

        [Test]
        public void ANewBidderHoldingAllEightTrumpsWithTheirPartnerCancelsTheDealAtTheEndOfStage2()
        {
            // seats 0 and 2 (one team) hold every spade; seat 1 holds with hearts, seat 2 overcalls and lays a spade face down
            var round = new Round(RuleSet.Standard(), 0, DealWith("SJ S9 SA S10", "HJ H9 HA H10", "SK SQ S8 S7"));
            round.TryBid(1, 14); round.TryPass(2); round.TryPass(0); round.TryPass(3);
            Assert.IsTrue(round.TrySetTrump(1, Suit.Hearts));
            Assert.AreEqual(RoundPhase.Overcall, round.Phase);
            Assert.IsTrue(round.TryPassOvercall(1));
            Assert.IsTrue(round.TryOvercall(2, 22));
            round.TryPassOvercall(3);
            round.TryPassOvercall(0);                           // seat 0, seat 2's partner, may only pass
            Assert.IsTrue(round.TrySetTrump(2, Suit.Spades));
            Assert.AreEqual(RoundPhase.Redeal, round.Phase);
            Assert.AreEqual(InvalidDeal.AllTrumpsInBiddingTeam, round.Invalid);
        }
    }

    public class ThaniTests
    {
        // Seat 2 calls Thani and wins every trick. Seat 0, its partner, plays too but must not win one. The caller leads the first trick,
        // then leads every trick it wins (order 2, 3, 0, 1).
        static Card[][] CallerWinsAll() => new[]
        {
            Hand("DJ D10 DK DQ D8 D7 CK CQ"),   // seat 0, the caller's partner: no spades or hearts, so it never wins
            Hand("SK SQ S8 S7 D9 DA C8 C7"),    // seat 1 (opponent)
            Hand("SJ S9 SA S10 HJ H9 HA H10"),  // seat 2 calls Thani
            Hand("HK HQ H8 H7 CJ C9 CA C10"),   // seat 3 (opponent)
        };

        // The caller's SK is beaten by the opponent's SJ.
        static Card[][] OpponentTakesTheFirstTrick() => new[]
        {
            Hand("DJ D10 DK DQ D8 D7 CK CQ"),
            Hand("SJ SQ S8 S7 D9 DA C8 C7"),
            Hand("SK S9 SA S10 HJ H9 HA H10"),
            Hand("HK HQ H8 H7 CJ C9 CA C10"),
        };

        // The caller's partner holds the Jack of spades, which beats the caller's Nine.
        static Card[][] PartnerTakesTheFirstTrick() => new[]
        {
            Hand("SJ D10 DK DQ D8 D7 CK CQ"),
            Hand("SK SQ S8 S7 D9 DA C8 C7"),
            Hand("DJ S9 SA S10 HJ H9 HA H10"),
            Hand("HK HQ H8 H7 CJ C9 CA C10"),
        };

        /// <summary>Seat 1 wins Stage 1 with spades, then seat 2 (who has not bid) calls Thani. The dealer may be seat 0, 2 or 3 (seat 1 and seat 2 may not open).</summary>
        static Round ThaniRound(Card[][] deal, int dealer = 0)
        {
            var round = new Round(RuleSet.Standard(), dealer, deal);
            while (round.Phase == RoundPhase.Bidding)
            {
                int seat = round.BidTurn;
                if (seat == 1 || seat == round.BidOrder[0]) Assert.IsTrue(round.TryBid(seat, round.MinimumBidFor(seat)));
                else Assert.IsTrue(round.TryPass(seat));
            }
            Assert.AreEqual(1, round.HighBidder);
            Assert.IsTrue(round.TrySetTrump(1, Suit.Spades));
            Assert.AreEqual(RoundPhase.Overcall, round.Phase);
            while (round.OvercallTurn != 2) Assert.IsTrue(round.TryPassOvercall(round.OvercallTurn));
            Assert.IsTrue(round.TryCallThani(2));
            return round;
        }

        [Test]
        public void ThaniStartsPlayWithNoTrumpAndEveryoneInTheGame()
        {
            var round = ThaniRound(CallerWinsAll());
            Assert.AreEqual(RoundPhase.Playing, round.Phase);
            Assert.AreEqual(Contract.Thani, round.Contract);
            Assert.AreEqual(2, round.ThaniSeat);
            Assert.AreEqual(-1, round.SitOutSeat, "nobody sits out: the partner plays");
            Assert.AreEqual(8, round.VisibleHand(0).Count, "the partner keeps all eight cards in play");
            Assert.AreEqual(2, round.HighBidder);
            Assert.IsFalse(round.HiddenTrumpCard.HasValue, "the old trump card is cancelled");
            Assert.AreEqual(8, round.VisibleHand(1).Count, "and is back in its owner's hand");
            Assert.AreEqual(4, round.PlayersInTrick);
        }

        [Test]
        public void TheThaniCallerLeadsTheFirstTrickWhoeverTheDealerIs()
        {
            foreach (int dealer in new[] { 0, 2, 3 })
            {
                var round = ThaniRound(CallerWinsAll(), dealer);
                Assert.AreEqual(2, round.TurnSeat, "the caller starts the first trick (dealer " + dealer + ")");
                Assert.AreEqual(8, round.GetLegalMoves(2).Cards.Length, "and may lead any card");
                Assert.AreEqual(0, round.GetLegalMoves(1).Cards.Length, "nobody else may play before the caller leads");
            }
        }

        [Test]
        public void ThaniEndsStage2AtOnceSoLaterSeatsGetNoTurn()
        {
            var round = ThaniRound(CallerWinsAll());
            Assert.AreEqual(-1, round.OvercallTurn);
            Assert.IsFalse(round.TryPassOvercall(3));
        }

        [Test]
        public void ThaniHasNoAskingNoJackRuleAndNoLeadingRule()
        {
            var round = ThaniRound(CallerWinsAll());
            Assert.IsFalse(round.GetLegalMoves(2).CanAskTrump);
            Play(round, 2, "SJ");
            var discards = round.GetLegalMoves(3);                              // seat 3 has no spades: anything goes, Jacks included
            Assert.IsFalse(discards.CanAskTrump);
            Assert.AreEqual(8, discards.Cards.Length);
            Assert.IsTrue(discards.Cards.Contains(C("CJ")));
            Play(round, 3, "C10");
            var partner = round.GetLegalMoves(0);                               // the partner has no spades either
            Assert.AreEqual(8, partner.Cards.Length);
            Assert.IsTrue(partner.Cards.Contains(C("DJ")), "a Jack may be played when the suit cannot be followed");
        }

        [Test]
        public void TheTurnGoesRoundAllFourSeatsIncludingThePartner()
        {
            var round = ThaniRound(CallerWinsAll());
            Play(round, 2, "SJ");
            Assert.AreEqual(3, round.TurnSeat);
            Play(round, 3, "C10");
            Assert.AreEqual(0, round.TurnSeat, "the caller's partner plays its card");
            Play(round, 0, "D7");
            Assert.AreEqual(1, round.TurnSeat);
            Assert.IsTrue(round.TryPlay(1, C("SK"), out var outcome));
            Assert.IsTrue(outcome.TrickComplete, "a trick is four cards");
            Assert.AreEqual(2, outcome.TrickWinner);
            Assert.AreEqual(2, round.TurnSeat, "the caller leads the next trick");
            Assert.AreEqual(RoundPhase.Playing, round.Phase);
        }

        [Test]
        public void TheHighestCardOfTheLedSuitWinsBecauseThereIsNoTrump()
        {
            var round = ThaniRound(CallerWinsAll());
            Play(round, 2, "S9");
            Play(round, 3, "CJ");                                               // a Jack of another suit does not win
            Play(round, 0, "D7");
            Assert.IsTrue(round.TryPlay(1, C("SK"), out var outcome));          // the King of spades is lower than the Nine
            Assert.AreEqual(2, outcome.TrickWinner);
        }

        [Test]
        public void TheCallerWinningAllEightTricksMakesThani()
        {
            var round = ThaniRound(CallerWinsAll());
            // the caller takes every trick and leads the next, so the order is always 2, 3, 0, 1
            Play(round, 2, "SJ"); Play(round, 3, "C10"); Play(round, 0, "D7"); Play(round, 1, "SK");
            Play(round, 2, "S9"); Play(round, 3, "CA"); Play(round, 0, "D8"); Play(round, 1, "SQ");
            Play(round, 2, "SA"); Play(round, 3, "C9"); Play(round, 0, "CQ"); Play(round, 1, "S8");
            Play(round, 2, "S10"); Play(round, 3, "CJ"); Play(round, 0, "DQ"); Play(round, 1, "S7");
            // hearts: the caller holds the top four, the opponents hold the rest
            Play(round, 2, "HJ"); Play(round, 3, "H7"); Play(round, 0, "DK"); Play(round, 1, "D9");
            Play(round, 2, "H9"); Play(round, 3, "H8"); Play(round, 0, "D10"); Play(round, 1, "DA");
            Play(round, 2, "HA"); Play(round, 3, "HQ"); Play(round, 0, "CK"); Play(round, 1, "C8");
            Assert.IsTrue(round.TryPlay(2, C("H10"), out _));
            Assert.IsTrue(round.TryPlay(3, C("HK"), out _));
            Assert.IsTrue(round.TryPlay(0, C("DJ"), out _));
            Assert.IsTrue(round.TryPlay(1, C("C7"), out var last));
            Assert.IsTrue(last.RoundOver);
            Assert.AreEqual(RoundPhase.Finished, round.Phase);
            Assert.AreEqual(8, round.TricksWon[0]);
            Assert.AreEqual(28, round.Points[0], "the caller's team took all 28 points");
            Assert.IsTrue(round.Result.BidMade);
            Assert.AreEqual(0, round.Result.ScoringTeam);
            Assert.AreEqual(3, round.Result.GamePointsAwarded);
        }

        [Test]
        public void ThaniIsLostTheMomentAnOpponentTakesATrickAndTheOpponentsScoreFour()
        {
            var round = ThaniRound(OpponentTakesTheFirstTrick());
            Play(round, 2, "SK");
            Play(round, 3, "C10");                                              // no spades: a discard
            Assert.AreEqual(RoundPhase.Playing, round.Phase);
            Play(round, 0, "D7");
            Assert.IsTrue(round.TryPlay(1, C("SJ"), out var outcome));          // the opponent's Jack beats the caller's King
            Assert.IsTrue(outcome.TrickComplete);
            Assert.AreEqual(1, outcome.TrickWinner);
            Assert.IsTrue(outcome.RoundOver, "Thani ends at once");
            Assert.AreEqual(RoundPhase.Finished, round.Phase);
            Assert.IsFalse(round.Result.BidMade);
            Assert.AreEqual(1, round.Result.ScoringTeam);
            Assert.AreEqual(4, round.Result.GamePointsAwarded);
        }

        [Test]
        public void ThaniIsAlsoLostWhenTheCallersOwnPartnerWinsATrick()
        {
            var round = ThaniRound(PartnerTakesTheFirstTrick());
            Play(round, 2, "S9");
            Play(round, 3, "C10");
            Assert.IsTrue(round.TryPlay(0, C("SJ"), out var played));           // the partner has to follow with its only spade, and it beats the Nine
            Assert.IsFalse(played.TrickComplete);
            Assert.IsTrue(round.TryPlay(1, C("SK"), out var outcome));
            Assert.AreEqual(0, outcome.TrickWinner, "the partner won the trick");
            Assert.IsTrue(outcome.RoundOver, "a trick the caller did not win ends Thani, even when the partner won it");
            Assert.IsFalse(round.Result.BidMade);
            Assert.AreEqual(1, round.Result.ScoringTeam);
            Assert.AreEqual(4, round.Result.GamePointsAwarded);
        }
    }

    /// <summary>A computer player that calls Thani whenever it may, to exercise the whole of Thani with the bots.</summary>
    sealed class ThaniHappyBot : IBot
    {
        readonly SimpleBot inner;
        public ThaniHappyBot(Random rng) { inner = new SimpleBot(rng); }
        public int ChooseBid(Round round, int seat) => inner.ChooseBid(round, seat);
        public int ChooseOvercall(Round round, int seat) => round.CanCallThani(seat) ? Round.ThaniCall : inner.ChooseOvercall(round, seat);
        public Suit ChooseTrump(Round round, int seat) => inner.ChooseTrump(round, seat);
        public Card ChooseTrumpCard(Round round, int seat) => inner.ChooseTrumpCard(round, seat);
        public bool ShouldAskTrump(Round round, int seat) => inner.ShouldAskTrump(round, seat);
        public Card ChooseCard(Round round, int seat, IReadOnlyList<Card> legal) => inner.ChooseCard(round, seat, legal);
    }

    /// <summary>A computer player that overcalls at the lowest amount whenever it may.</summary>
    sealed class OvercallHappyBot : IBot
    {
        readonly SimpleBot inner;
        public OvercallHappyBot(Random rng) { inner = new SimpleBot(rng); }
        public int ChooseBid(Round round, int seat) => inner.ChooseBid(round, seat);
        public int ChooseOvercall(Round round, int seat) => round.CanOvercall(seat) ? round.MinimumOvercallFor(seat) : 0;
        public Suit ChooseTrump(Round round, int seat) => inner.ChooseTrump(round, seat);
        public Card ChooseTrumpCard(Round round, int seat) => inner.ChooseTrumpCard(round, seat);
        public bool ShouldAskTrump(Round round, int seat) => inner.ShouldAskTrump(round, seat);
        public Card ChooseCard(Round round, int seat, IReadOnlyList<Card> legal) => inner.ChooseCard(round, seat, legal);
    }

    public class Stage2SimulationTests
    {
        [Test]
        public void BotsPlayThaniWheneverAllowedWithoutIllegalMoves()
        {
            int finished = 0, redeals = 0, made = 0, lost = 0, nobodyMayCall = 0;
            for (int seed = 0; seed < 400; seed++)
            {
                var rng = new Random(seed);
                var round = new Round(RuleSet.Standard(), seed % 4, Deck.Deal(rng));
                var bot = new ThaniHappyBot(rng);
                int guard = 0;
                while (round.Phase != RoundPhase.Finished && round.Phase != RoundPhase.Redeal)
                {
                    BotDriver.Act(round, bot);
                    Assert.Less(++guard, 200, $"Round for seed {seed} did not finish");
                }
                if (round.Phase == RoundPhase.Redeal) { redeals++; continue; }
                // Thani is only open to a seat that never bid, so a round where every Stage 2 seat bid in Stage 1 stays Normal
                if (round.Contract != Contract.Thani) { nobodyMayCall++; continue; }
                finished++;
                var result = round.Result;
                Assert.AreEqual(result.BidMade, round.TricksWon[result.BidderTeam] == Round.TotalTricks, $"Thani made for seed {seed}");
                Assert.AreEqual(result.BidMade ? result.BidderTeam : 1 - result.BidderTeam, result.ScoringTeam);
                Assert.AreEqual(result.BidMade ? 3 : 4, result.GamePointsAwarded);
                Assert.AreEqual(-1, round.SitOutSeat, $"Nobody sits out, seed {seed}");
                if (result.BidMade) Assert.AreEqual(28, round.Points[result.BidderTeam], $"A made Thani takes all 28 points, seed {seed}");
                if (result.BidMade) made++; else lost++;
            }
            TestContext.WriteLine($"Thani: {finished} finished, {nobodyMayCall} with nobody allowed to call, {redeals} redeals, {made} made, {lost} lost.");
            Assert.Greater(finished, 100);
            Assert.Greater(lost, made, "most Thani calls fail");
        }

        [Test]
        public void BotsPlayOvercallsWheneverAllowedWithoutIllegalMoves()
        {
            int finished = 0, overcalls = 0;
            for (int seed = 0; seed < 400; seed++)
            {
                var rng = new Random(seed);
                var round = new Round(RuleSet.Standard(), seed % 4, Deck.Deal(rng));
                var bot = new OvercallHappyBot(rng);
                int guard = 0;
                while (round.Phase != RoundPhase.Finished && round.Phase != RoundPhase.Redeal)
                {
                    BotDriver.Act(round, bot);
                    Assert.Less(++guard, 200, $"Round for seed {seed} did not finish");
                }
                if (round.Phase == RoundPhase.Redeal) continue;
                finished++;
                Assert.AreEqual(Deck.TotalPoints, round.Points[0] + round.Points[1]);
                var result = round.Result;
                if (round.Contract == Contract.Overcall)
                {
                    overcalls++;
                    Assert.GreaterOrEqual(result.Bid, Round.OvercallFrom);
                    Assert.LessOrEqual(result.Bid, Round.OvercallMax);
                    Assert.AreEqual(result.BidMade ? Scoring.ForMade(Contract.Overcall, result.Bid) : 3, result.GamePointsAwarded);
                }
            }
            TestContext.WriteLine($"Overcalls: {overcalls} of {finished} finished rounds.");
            Assert.Greater(overcalls, 100);
        }
    }
}
