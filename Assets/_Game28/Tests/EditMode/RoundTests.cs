using System;
using System.Collections.Generic;
using System.Linq;
using Game28.Core;
using NUnit.Framework;
using static Game28.Tests.TestDeals;

namespace Game28.Tests
{
    public class DeckTests
    {
        [Test]
        public void FullDeckHas32UniqueCardsAnd28Points()
        {
            var deck = Deck.Full();
            Assert.AreEqual(32, deck.Count);
            Assert.AreEqual(32, deck.Distinct().Count());
            Assert.AreEqual(Deck.TotalPoints, deck.Sum(c => c.Points));
        }

        [Test]
        public void DealGivesFourHandsOfEightWithNoDuplicates()
        {
            var hands = Deck.Deal(new Random(1));
            Assert.AreEqual(4, hands.Length);
            Assert.IsTrue(hands.All(h => h.Length == 8));
            Assert.AreEqual(32, hands.SelectMany(h => h).Distinct().Count());
        }

        [Test]
        public void RankOrderIsJackNineAceTenKingQueenEightSeven()
        {
            var order = new[] { "J", "9", "A", "10", "K", "Q", "8", "7" };
            var byStrength = Deck.Full().Where(c => c.Suit == Suit.Spades).OrderByDescending(c => c.Strength).Select(c => c.RankLabel);
            CollectionAssert.AreEqual(order, byStrength.ToArray());
        }
    }

    public class TrickTests
    {
        static PlayedCard[] Cards(params (int seat, string card)[] plays) =>
            plays.Select(p => new PlayedCard(p.seat, C(p.card))).ToArray();

        [Test]
        public void HighestCardOfLeadSuitWinsWhenNoTrumpIsPlayed()
        {
            var trick = Cards((1, "H7"), (2, "DJ"), (3, "CJ"), (0, "H8"));
            Assert.AreEqual(3, Trick.Winner(trick, Suit.Clubs, false));
        }

        [Test]
        public void RevealedTrumpBeatsTheLeadSuit()
        {
            var trick = Cards((1, "H7"), (2, "DJ"), (3, "CJ"), (0, "H8"));
            Assert.AreEqual(2, Trick.Winner(trick, Suit.Clubs, true));
        }

        [Test]
        public void HighestTrumpWinsWhenSeveralAreCut()
        {
            var trick = Cards((1, "HA"), (2, "C7"), (3, "C9"), (0, "H8"));
            Assert.AreEqual(2, Trick.Winner(trick, Suit.Clubs, true));
        }

        [Test]
        public void TrickPointsAddUpScoringCards()
        {
            var trick = Cards((1, "HJ"), (2, "D9"), (3, "CA"), (0, "H7"));
            Assert.AreEqual(3 + 2 + 1 + 0, Trick.Points(trick));
        }
    }

    public class BiddingTests
    {
        [Test]
        public void BiddingStartsWithTheSeatAfterTheDealer()
        {
            var round = new Round(RuleSet.Standard(), 0, DealA());
            Assert.AreEqual(1, round.BidTurn);
            Assert.AreEqual(14, round.MinimumBid);
        }

        [Test]
        public void BidsBelowTheMinimumAreRejectedAndEachBidMustRaise()
        {
            var round = new Round(RuleSet.Standard(), 0, DealA());
            Assert.IsFalse(round.TryBid(1, 13));
            Assert.IsTrue(round.TryBid(1, 14));
            Assert.IsFalse(round.TryBid(2, 14));
            Assert.IsTrue(round.TryBid(2, 15));
            Assert.AreEqual(2, round.HighBidder);
        }

        [Test]
        public void OnlyTheSeatWhoseTurnItIsCanBid()
        {
            var round = new Round(RuleSet.Standard(), 0, DealA());
            Assert.IsFalse(round.TryBid(3, 14));
            Assert.IsFalse(round.TryPass(2));
        }

        [Test]
        public void TheOpenerCannotPassButTheOthersCan()
        {
            var round = new Round(RuleSet.Standard(), 0, DealA());
            Assert.IsFalse(round.CanPass(1));
            Assert.IsFalse(round.TryPass(1));
            Assert.IsTrue(round.TryBid(1, 14));
            Assert.IsTrue(round.CanPass(2));
            Assert.IsTrue(round.TryPass(2));
            Assert.IsTrue(round.TryPass(0), "seat 3 waits: its partner holds the bid, so the dealer goes first");
            Assert.IsTrue(round.TryPass(3));
            Assert.AreEqual(RoundPhase.ChoosingTrump, round.Phase);
            Assert.AreEqual(1, round.HighBidder);
        }

        [Test]
        public void TrumpMustBeASuitFromTheBiddersFirstFour()
        {
            var round = new Round(RuleSet.Standard(), 0, DealA());
            // seat 3 is seat 1's partner, so it only bids freely once an opponent (seat 2) has overbid
            round.TryBid(1, 14); round.TryBid(2, 15); round.TryBid(3, 16); round.TryPass(0);
            Assert.AreEqual(RoundPhase.ChoosingTrump, round.Phase);
            Assert.IsFalse(round.TrySetTrump(3, Suit.Hearts), "Seat 3 holds only clubs in its first four");
            Assert.IsFalse(round.TrySetTrump(2, Suit.Diamonds), "Only the high bidder chooses");
            Assert.IsTrue(round.TrySetTrump(3, Suit.Clubs));
            Assert.AreEqual(RoundPhase.Overcall, round.Phase, "The other four cards are dealt and Stage 2 opens");
            PassOvercall(round);
            Assert.AreEqual(RoundPhase.Playing, round.Phase);
            Assert.AreEqual(1, round.TurnSeat, "The seat after the dealer leads");
            Assert.AreEqual(16, round.Target);
        }

        [Test]
        public void EveryPlayerHasExactlyOneBiddingTurn()
        {
            var round = new Round(RuleSet.Standard(), 0, DealA());
            round.TryBid(1, 14); round.TryBid(2, 15);
            Assert.AreEqual(3, round.BidTurn, "an opponent of the holder acts in the normal order");
            round.TryBid(3, 16);
            Assert.AreEqual(0, round.BidTurn);
            Assert.IsFalse(round.TryBid(1, 17), "seat 1 has had its turn");
            Assert.IsTrue(round.TryPass(0));
            Assert.AreEqual(RoundPhase.ChoosingTrump, round.Phase, "the round ends after the fourth turn");
            Assert.AreEqual(3, round.HighBidder);
            Assert.AreEqual(16, round.HighBid);
        }

        [Test]
        public void APlayerWhosePartnerHoldsTheBidWaitsForTheDealer()
        {
            // seat 1 opens 14, seat 2 passes: seat 3 would be next, but its partner (seat 1) holds the bid, so the dealer (seat 0) goes first
            var round = new Round(RuleSet.Standard(), 0, DealA());
            round.TryBid(1, 14); round.TryPass(2);
            Assert.AreEqual(0, round.BidTurn);
            Assert.IsFalse(round.CanBid(3));
            Assert.IsTrue(round.TryBid(0, 15), "the dealer outbids seat 1");
            Assert.AreEqual(3, round.BidTurn, "seat 3 now answers, free to bid higher");
            Assert.AreEqual(16, round.MinimumBidFor(3));
            Assert.IsTrue(round.TryBid(3, 16));
            Assert.AreEqual(RoundPhase.ChoosingTrump, round.Phase, "seat 3 was the last turn");
            Assert.AreEqual(3, round.HighBidder);
        }

        [Test]
        public void IfTheDealerAlsoPassesThePartnerMayOnlyPassOrJumpToTwenty()
        {
            var round = new Round(RuleSet.Standard(), 0, DealA());
            round.TryBid(1, 14); round.TryPass(2); round.TryPass(0);
            Assert.AreEqual(3, round.BidTurn);
            Assert.AreEqual(20, round.MinimumBidFor(3));
            Assert.IsFalse(round.TryBid(3, 15));
            Assert.IsTrue(round.TryBid(3, 20));
            Assert.AreEqual(RoundPhase.ChoosingTrump, round.Phase);
        }

        [Test]
        public void IfTheOpponentOnTheLeftBidsTheOrderStaysNormal()
        {
            var round = new Round(RuleSet.Standard(), 0, DealA());
            round.TryBid(1, 14); round.TryBid(2, 15);
            Assert.AreEqual(3, round.BidTurn);
            Assert.IsTrue(round.CanBid(3));
            Assert.AreEqual(16, round.MinimumBidFor(3));
        }

        [Test]
        public void HandsShowOnlyTheFirstFourUntilTheTrumpIsChosen()
        {
            var round = new Round(RuleSet.Standard(), 0, DealA());
            Assert.AreEqual(4, round.VisibleHand(0).Count);
            round.TryBid(1, 14); round.TryBid(2, 15); round.TryBid(3, 16); round.TryPass(0);
            Assert.AreEqual(4, round.VisibleHand(3).Count);
            round.TrySetTrump(3, Suit.Clubs);
            Assert.AreEqual(7, round.VisibleHand(3).Count, "One card is face down");
        }
    }

    public class PlayTests
    {
        [Test]
        public void VoidPlayerMayDiscardWithoutAskingWhileTheTrumpIsHidden()
        {
            var round = StartedRound(DealA(), 3, Suit.Clubs);
            Play(round, 1, "HJ");
            var moves = round.GetLegalMoves(2);   // seat 2 holds no hearts
            Assert.IsTrue(moves.CanAskTrump);
            Assert.AreEqual(7, moves.Cards.Length, "Any card but the Jack may be discarded");
            Assert.IsFalse(moves.Cards.Contains(C("DJ")));
            Assert.IsTrue(round.TryPlay(2, C("D7"), out _));
            Assert.IsFalse(round.TrumpRevealed, "Discarding does not reveal the trump");
        }

        [Test]
        public void VoidPlayerMayInsteadAskForTheTrump()
        {
            var round = StartedRound(DealA(), 3, Suit.Clubs);
            Play(round, 1, "HJ");
            Assert.IsTrue(round.TryAskTrump(2));
            Assert.IsTrue(round.TrumpRevealed);
            Assert.IsFalse(round.CanAskTrump(2), "Already shown");
        }

        [Test]
        public void TheBidderWhoCannotFollowMayShowTheirOwnTrumpAndMustPlayIt()
        {
            var round = StartedRound(DealA(), 3, Suit.Clubs);
            Play(round, 1, "HJ");
            Play(round, 2, "D7");
            var moves = round.GetLegalMoves(3);   // seat 3 holds no hearts either
            Assert.IsTrue(moves.CanAskTrump, "the bidder may open their trump like anyone else");
            Assert.AreEqual(6, moves.Cards.Length, "Seven cards held, and the Jack of clubs may not be discarded");

            Assert.IsTrue(round.TryAskTrump(3));
            Assert.IsTrue(round.TrumpRevealed);
            var cut = round.GetLegalMoves(3);
            Assert.IsFalse(cut.CanAskTrump, "already shown");
            Assert.IsTrue(cut.Cards.All(c => c.Suit == Suit.Clubs), "after showing it the bidder must play a trump");
            Assert.IsTrue(cut.Cards.Contains(round.TrumpCard.Value), "the face-down card is back in the hand and may be played");
            Assert.IsTrue(round.TryPlay(3, round.TrumpCard.Value, out var outcome));
            Assert.AreEqual(3, round.CurrentTrick.Count, "three cards are now on the table");
        }

        [Test]
        public void ADiscardedTrumpHasNoPowerWhileTheTrumpIsHidden()
        {
            var round = StartedRound(DealA(), 3, Suit.Clubs);
            Play(round, 1, "HJ");
            Play(round, 2, "D7");
            Play(round, 3, "C7");                  // a trump card, thrown away
            Assert.IsTrue(round.TryPlay(0, C("H7"), out var outcome));
            Assert.AreEqual(1, outcome.TrickWinner, "The Jack of hearts still wins");
        }

        [Test]
        public void BidderCannotLeadTheHiddenTrumpSuitWhenTheyHoldAnotherSuit()
        {
            // seat 1 leads first and holds four hearts and four spades; it bids and chooses hearts
            var round = StartedRound(DealA(), 1, Suit.Hearts);
            Assert.AreEqual(1, round.TurnSeat);
            var moves = round.GetLegalMoves(1);
            Assert.AreEqual(4, moves.Cards.Length);
            Assert.IsTrue(moves.Cards.All(c => c.Suit == Suit.Spades));
            Assert.IsFalse(round.TryPlay(1, C("HJ"), out _));
            Assert.IsTrue(round.TryPlay(1, C("SK"), out _));
        }

        [Test]
        public void AnotherPlayerMayNotDiscardAJackWhileTheTrumpIsHidden()
        {
            var round = StartedRound(DealA(), 3, Suit.Clubs, RuleSet.Relaxed());   // relaxed: the asker need not cut
            Play(round, 1, "HJ");
            var moves = round.GetLegalMoves(2);   // seat 2 holds DJ and other diamonds
            Assert.IsFalse(moves.Cards.Any(c => c.Rank == Rank.Jack));
            // once the trump has been shown the hand holds a club, so the Jack of diamonds may go (see JackRuleTests)
            round.TryAskTrump(2);
            Assert.IsTrue(round.GetLegalMoves(2).Cards.Contains(C("DJ")));
        }

        [Test]
        public void TheFaceDownCardIsTheBiddersLowestOfTheChosenSuitAndLeavesTheirHand()
        {
            var round = StartedRound(DealA(), 3, Suit.Clubs);
            Assert.AreEqual(C("C10"), round.HiddenTrumpCard.Value);
            Assert.AreEqual(7, round.VisibleHand(3).Count);
            Assert.AreEqual(8, round.CardsLeft(3));
        }

        [Test]
        public void AskingReturnsTheFaceDownCardToTheBiddersHand()
        {
            var round = StartedRound(DealA(), 3, Suit.Clubs);
            Play(round, 1, "HJ");
            Assert.IsTrue(round.TryAskTrump(2));
            Assert.IsFalse(round.HiddenTrumpCard.HasValue);
            Assert.AreEqual(8, round.VisibleHand(3).Count);
        }

        [Test]
        public void IfNobodyAsksTheBidderPlaysTheFaceDownCardAsTheirLastAndTheTrumpIsShown()
        {
            int seen = 0;
            for (int seed = 1; seed <= 60; seed++)
            {
                var rng = new Random(seed);
                var round = new Round(RuleSet.Standard(), seed % 4, Deck.Deal(rng));
                var bot = new NeverAskBot(new Random(seed));
                int guard = 0;
                bool shown = false;
                while (round.Phase != RoundPhase.Finished && round.Phase != RoundPhase.Redeal)
                {
                    var act = BotDriver.Act(round, bot);
                    if (act.Kind == BotActionKind.PlayCard && act.Outcome.RevealedTrump) shown = true;
                    Assert.Less(++guard, 200);
                }
                if (round.Phase == RoundPhase.Redeal) continue;
                seen++;
                Assert.IsTrue(shown, "Seed " + seed + ": the face-down card was never played");
                Assert.IsTrue(round.TrumpRevealed);
                Assert.AreEqual(Deck.TotalPoints, round.Points[0] + round.Points[1]);
            }
            Assert.Greater(seen, 30);
        }

        [Test]
        public void OtherPlayersMayLeadAnySuitWhileTheTrumpIsHidden()
        {
            var round = StartedRound(DealA(), 3, Suit.Clubs);
            Assert.AreEqual(8, round.GetLegalMoves(1).Cards.Length);
        }

        [Test]
        public void PlayerHoldingTheLeadSuitMustFollowItAndNeverAsksForTrump()
        {
            var round = StartedRound(DealA(), 3, Suit.Clubs);
            Play(round, 1, "HJ");
            round.TryAskTrump(2);
            Play(round, 2, "CK");   // the asker holds a club, so must cut with it
            Play(round, 3, "C7");
            var moves = round.GetLegalMoves(0);
            Assert.IsFalse(moves.CanAskTrump);
            CollectionAssert.AreEquivalent(new[] { C("HK"), C("HQ"), C("H8"), C("H7") }, moves.Cards);
        }

        [Test]
        public void TrumpCutWinsTheTrickAndTheWinnerLeads()
        {
            var round = StartedRound(DealA(), 3, Suit.Clubs);
            Play(round, 1, "HJ");
            round.TryAskTrump(2);
            Play(round, 2, "CK");
            Play(round, 3, "CJ");
            Assert.IsTrue(round.TryPlay(0, C("H7"), out var outcome));
            Assert.IsTrue(outcome.TrickComplete);
            Assert.AreEqual(3, outcome.TrickWinner);
            Assert.AreEqual(6, outcome.TrickPoints);
            Assert.AreEqual(3, round.TurnSeat);
            Assert.AreEqual(6, round.Points[1]);
            Assert.AreEqual(1, round.TricksWon[1]);
        }

        [Test]
        public void MustCutRuleForcesTheAskerToPlayATrumpIfTheyHoldOne()
        {
            var round = StartedRound(DealB(), 3, Suit.Clubs);   // seat 2 is not the bidder and holds four clubs
            Play(round, 1, "HJ");
            Assert.IsTrue(round.TryAskTrump(2));
            var moves = round.GetLegalMoves(2);
            Assert.AreEqual(4, moves.Cards.Length);
            Assert.IsTrue(moves.Cards.All(c => c.Suit == Suit.Clubs));
        }

        [Test]
        public void RelaxedRulesLetTheAskerPlayAnyCard()
        {
            var round = StartedRound(DealB(), 3, Suit.Clubs, RuleSet.Relaxed());
            Play(round, 1, "HJ");
            Assert.IsTrue(round.TryAskTrump(2));
            Assert.AreEqual(8, round.GetLegalMoves(2).Cards.Length);
        }

        [Test]
        public void PlayingOutOfTurnOrWithACardNotHeldIsRejected()
        {
            var round = StartedRound(DealA(), 3, Suit.Clubs);
            Assert.IsFalse(round.TryPlay(0, C("SJ"), out _), "Not seat 0's turn");
            Assert.IsFalse(round.TryPlay(1, C("SJ"), out _), "Seat 1 does not hold SJ");
        }
    }

    public class InvalidDealTests
    {
        static Round Bid(Card[][] deal)
        {
            var round = new Round(RuleSet.Standard(), 0, deal);
            round.TryBid(1, 14); round.TryPass(2); round.TryPass(0); round.TryPass(3);
            Assert.AreEqual(RoundPhase.ChoosingTrump, round.Phase);
            return round;
        }

        [Test]
        public void FourJacksInOneHandCancelTheDeal()
        {
            var round = Bid(DealWith("SJ HJ DJ CJ SK SQ S8 S7"));
            Assert.IsTrue(round.TrySetTrump(1, round.FirstFour(1)[0].Suit));
            Assert.AreEqual(RoundPhase.Redeal, round.Phase);
            Assert.AreEqual(InvalidDeal.FourJacks, round.Invalid);
        }

        [Test]
        public void AHandWithNoCardPointsCancelsTheDeal()
        {
            var round = Bid(DealWith("SK SQ S8 S7 HK HQ H8 H7"));
            round.TrySetTrump(1, round.FirstFour(1)[0].Suit);
            Assert.AreEqual(RoundPhase.Redeal, round.Phase);
            Assert.AreEqual(InvalidDeal.ZeroPointHand, round.Invalid);
        }

        [Test]
        public void TheBiddingTeamHoldingAllEightTrumpsCancelsTheDeal()
        {
            // seat 1 bids and seat 3 is its partner: together they hold every spade. The check needs the final trump, so it runs once Stage 2 is over.
            var round = Bid(DealWith(null, "SJ S9 SA S10", null, "SK SQ S8 S7"));
            Assert.IsTrue(round.TrySetTrump(1, Suit.Spades));
            Assert.AreEqual(RoundPhase.Overcall, round.Phase, "Four Jacks and zero points are checked first; this deal passes them");
            PassOvercall(round);
            Assert.AreEqual(RoundPhase.Redeal, round.Phase);
            Assert.AreEqual(InvalidDeal.AllTrumpsInBiddingTeam, round.Invalid);
        }

        [Test]
        public void OpponentsHoldingAllOfASuitIsFine()
        {
            var round = Bid(DealWith("SJ S9 SA S10", "HJ H9 HA H10", "SK SQ S8 S7"));
            Assert.IsTrue(round.TrySetTrump(1, Suit.Hearts));
            PassOvercall(round);
            Assert.AreEqual(RoundPhase.Playing, round.Phase);
            Assert.AreEqual(InvalidDeal.None, round.Invalid);
        }

        [Test]
        public void AnOrdinaryDealIsAccepted()
        {
            var round = Bid(DealA());
            Assert.IsTrue(round.TrySetTrump(1, Suit.Hearts));
            PassOvercall(round);
            Assert.AreEqual(RoundPhase.Playing, round.Phase);
        }
    }

    /// <summary>A computer player that never asks for the trump, so the bidder's face-down card stays down to the eighth trick.</summary>
    public sealed class NeverAskBot : IBot
    {
        readonly SimpleBot inner;
        public NeverAskBot(Random rng) { inner = new SimpleBot(rng); }
        public int ChooseBid(Round round, int seat) => inner.ChooseBid(round, seat);
        public int ChooseOvercall(Round round, int seat) => 0; // always passes, so the Stage 1 bid and its face-down trump card stay
        public Suit ChooseTrump(Round round, int seat) => inner.ChooseTrump(round, seat);
        public Card ChooseTrumpCard(Round round, int seat) => inner.ChooseTrumpCard(round, seat);
        public bool ShouldAskTrump(Round round, int seat) => false;
        public Card ChooseCard(Round round, int seat, IReadOnlyList<Card> legal) => inner.ChooseCard(round, seat, legal);
    }

    public class MatchTests
    {
        // team of seat: 0 and 2 are team 0, 1 and 3 are team 1
        static RoundResult Made(int bidderSeat, int bid = 14) => new RoundResult(bidderSeat, bid, bid, bid + 2);
        static RoundResult Missed(int bidderSeat, int bid = 14) => new RoundResult(bidderSeat, bid, bid, bid - 2);

        [TestCase(14, 1, 2)]
        [TestCase(19, 1, 2)]
        [TestCase(20, 2, 3)]
        [TestCase(24, 2, 3)]
        [TestCase(28, 2, 3)]
        public void ScoringTableByBid(int bid, int made, int missed)
        {
            Assert.AreEqual(made, Scoring.ForMade(bid));
            Assert.AreEqual(missed, Scoring.ForMissed(bid));
        }

        [Test]
        public void MadeLowBidGivesTheBiddersOnePoint()
        {
            var match = new Match(RuleSet.Standard());
            match.Apply(Made(0, 16));
            Assert.AreEqual(1, match.GamePoints[0]);
            Assert.AreEqual(0, match.GamePoints[1]);
        }

        [Test]
        public void MadeHighBidGivesTheBiddersTwoPoints()
        {
            var match = new Match(RuleSet.Standard());
            match.Apply(Made(2, 21));
            Assert.AreEqual(2, match.GamePoints[0]);
        }

        [Test]
        public void MissedBidGivesThePointsToTheOpponentsAndNeverGoesNegative()
        {
            var match = new Match(RuleSet.Standard());
            match.Apply(Missed(0, 16));
            Assert.AreEqual(0, match.GamePoints[0]);
            Assert.AreEqual(2, match.GamePoints[1]);
            match.Apply(Missed(1, 22));
            Assert.AreEqual(3, match.GamePoints[0]);
            Assert.AreEqual(2, match.GamePoints[1]);
        }

        [Test]
        public void ScoreIsJudgedByTheBidNotByTheTarget()
        {
            // bid 20, target recorded as 16, bidders took 17: made, and still scored as a 20 bid
            var result = new RoundResult(0, 20, 16, 17);
            Assert.IsTrue(result.BidMade);
            Assert.AreEqual(2, result.GamePointsAwarded);
        }

        [Test]
        public void DefaultMatchTargetIsFifteen()
        {
            Assert.AreEqual(15, RuleSet.Standard().GameTo);
            Assert.AreEqual(15, RuleSet.Relaxed().GameTo);
        }

        [Test]
        public void MatchEndsWhenATeamReachesFifteenAndCanOvershoot()
        {
            var match = new Match(RuleSet.Standard());
            for (int i = 0; i < 14; i++) match.Apply(Made(0));
            Assert.IsFalse(match.IsOver);
            Assert.AreEqual(14, match.GamePoints[0]);
            match.Apply(Made(0, 22));
            Assert.IsTrue(match.IsOver);
            Assert.AreEqual(0, match.WinnerTeam);
            Assert.AreEqual(16, match.GamePoints[0]);
        }

        [Test]
        public void MatchDoesNotEndOnNegativeScores()
        {
            var match = new Match(RuleSet.Standard());
            for (int i = 0; i < 7; i++) match.Apply(Missed(1));
            Assert.AreEqual(14, match.GamePoints[0]);
            Assert.IsFalse(match.IsOver);
        }

        [Test]
        public void NoMoreScoringOnceTheMatchIsOver()
        {
            var match = new Match(RuleSet.Standard());
            for (int i = 0; i < 15; i++) match.Apply(Made(0));
            Assert.IsTrue(match.IsOver);
            match.Apply(Made(1));
            Assert.AreEqual(0, match.GamePoints[1]);
        }

        [Test]
        public void WarningAtThirteenAndFourteen()
        {
            var match = new Match(RuleSet.Standard());
            for (int i = 0; i < 12; i++) match.Apply(Made(0));
            Assert.AreEqual(0, match.Warning(0), "12 of 15 is not yet a warning");
            match.Apply(Made(0));
            Assert.AreEqual(2, match.Warning(0), "13 is two points from winning");
            match.Apply(Made(0));
            Assert.AreEqual(1, match.Warning(0), "14 is one point from winning");
            Assert.AreEqual(0, match.Warning(1), "The other team is not warned");
        }
    }

    public class SimulationTests
    {
        [Test]
        public void BotsCanPlayHundredsOfCompleteRoundsWithoutIllegalMoves()
        {
            int finished = 0, redeals = 0, decidedRounds = 0, overcalls = 0, thanis = 0;
            for (int seed = 0; seed < 400; seed++)
            {
                var rng = new Random(seed);
                var rules = seed % 2 == 0 ? RuleSet.Standard() : RuleSet.Relaxed();
                var round = new Round(rules, seed % 4, Deck.Deal(rng));
                var bot = new SimpleBot(rng);

                int guard = 0, decided = -1;
                while (round.Phase != RoundPhase.Finished && round.Phase != RoundPhase.Redeal)
                {
                    BotDriver.Act(round, bot);
                    if (decided < 0 && round.Phase == RoundPhase.Playing) decided = round.DecidedTeam;
                    Assert.Less(++guard, 200, $"Round for seed {seed} did not finish");
                }
                if (decided >= 0) { decidedRounds++; Assert.AreEqual(decided, round.Result.ScoringTeam, $"A round decided for team {decided} was scored for the other team, seed {seed}"); }

                if (round.Phase == RoundPhase.Redeal) { redeals++; continue; }

                finished++;
                if (round.Contract == Contract.Overcall) overcalls++;
                if (round.Contract == Contract.Thani)
                {
                    // Thani ends the moment the caller loses a trick, so the usual totals do not apply
                    thanis++;
                    Assert.AreEqual(round.TricksWon[round.BidderTeam] == Round.TotalTricks, round.Result.BidMade, $"Thani result for seed {seed}");
                    continue;
                }
                Assert.AreEqual(Deck.TotalPoints, round.Points[0] + round.Points[1], $"Points for seed {seed}");
                Assert.AreEqual(Round.TotalTricks, round.TricksWon[0] + round.TricksWon[1], $"Tricks for seed {seed}");
                for (int seat = 0; seat < 4; seat++)
                    Assert.AreEqual(0, round.VisibleHand(seat).Count, $"Seat {seat} still holds cards, seed {seed}");
            }
            Assert.GreaterOrEqual(finished, 200);
            Assert.Greater(decidedRounds, 100, "most rounds are decided before the last trick");
            TestContext.WriteLine($"Finished {finished} rounds, {redeals} redeals, {overcalls} overcalls, {thanis} Thani.");
        }
    }
}
