using System;
using System.Collections.Generic;
using System.Linq;
using Game28.Core;
using NUnit.Framework;
using static Game28.Tests.TestDeals;

namespace Game28.Tests
{
    /// <summary>
    /// The house rule "No Jack discards" (Docs/jack-discard-cases.md), case by case. In these examples the trump is spades.
    /// "Knows" means the player knows the trump: the bidder while it is hidden, everybody once it is shown.
    /// </summary>
    public class JackRuleTests
    {
        static Card[] Options(string hand, bool knows, bool revealed, Suit trump = Suit.Spades) =>
            JackRule.Discards(Hand(hand), trump, revealed, knows);

        static void AssertMay(string hand, string card, bool knows, bool revealed, bool expected, string why)
        {
            Assert.AreEqual(expected, Options(hand, knows, revealed).Contains(C(card)), why);
        }

        // ------------------------------------------------------------ part 1: the bidder, trump hidden

        [Test] public void Case1_TheBiddersJackOfTrumpStaysEvenWhenEveryCardIsTrump() => AssertMay("SJ S9 S7", "SJ", true, false, false, "case 1");
        [Test] public void Case2_BidderWithNoTrumpCardsKeepsHisJack() => AssertMay("HJ D9 D7", "HJ", true, false, false, "case 2");
        [Test] public void Case3_TheJackOfTrumpStaysWhenOtherSuitsAreHeld() => AssertMay("SJ H9 D7", "SJ", true, false, false, "case 3");
        [Test] public void Case4_AJackOfAnotherSuitMayGoWhenTheHandHoldsTrump() => AssertMay("HJ S9 S7", "HJ", true, false, true, "case 4");

        [Test]
        public void Case5_TwoJacksOfOtherSuitsMayBothGoWhenTheHandHoldsTrump()
        {
            AssertMay("HJ DJ S9", "HJ", true, false, true, "case 5, J of hearts");
            AssertMay("HJ DJ S9", "DJ", true, false, true, "case 5, J of diamonds");
        }

        [Test]
        public void Case6_TheJackOfTrumpCountsAsAHeldTrumpButStaysItself()
        {
            AssertMay("SJ HJ D9", "SJ", true, false, false, "case 6, J of spades");
            AssertMay("SJ HJ D9", "HJ", true, false, true, "case 6, J of hearts");
            CollectionAssert.AreEquivalent(new[] { C("HJ"), C("D9") }, Options("SJ HJ D9", true, false));
        }

        [Test]
        public void Case7_AHandOfOnlyJacksMayPlayAnyOfThem()
        {
            CollectionAssert.AreEquivalent(new[] { C("HJ"), C("DJ") }, Options("HJ DJ", true, false));
            CollectionAssert.AreEquivalent(new[] { C("SJ") }, Options("SJ", true, false), "even a lone Jack of trump, so a hand is never stuck");
        }

        // ------------------------------------------------------------ part 2: the other players, trump hidden

        [Test] public void Case8_AnotherPlayersJackIsBlocked() => AssertMay("HJ H9 D7", "HJ", false, false, false, "case 8");

        [Test]
        public void Case9_AnotherPlayerHoldingOnlySpadesStillMayNotDiscardTheJack()
        {
            AssertMay("SJ S9 S7", "SJ", false, false, false, "case 9: it must be greyed out, so the screen cannot show that these cards are trump");
        }

        [Test] public void Case10_AnotherPlayerWithAJackAndSpadesStillMayNotDiscardTheJack() => AssertMay("HJ S9 S7", "HJ", false, false, false, "case 10");

        [Test]
        public void AnotherPlayerWithOnlyJacksMayPlayAny()
        {
            CollectionAssert.AreEquivalent(new[] { C("HJ"), C("DJ") }, Options("HJ DJ", false, false));
        }

        [Test]
        public void WhatAnotherPlayerMayDoNeverDependsOnTheTrump()
        {
            // the rule must not leak the hidden trump: the allowed cards are the same whichever suit it is
            var rng = new Random(11);
            var deck = Deck.Full();
            for (int n = 0; n < 2000; n++)
            {
                var hand = deck.OrderBy(_ => rng.Next()).Take(1 + rng.Next(8)).ToArray();
                var baseline = JackRule.Discards(hand, Suit.Spades, false, false);
                foreach (Suit trump in Enum.GetValues(typeof(Suit)))
                    CollectionAssert.AreEqual(baseline, JackRule.Discards(hand, trump, false, false), "the trump changed what a player who does not know it may play");
            }
        }

        // ------------------------------------------------------------ the trump has been shown

        [Test]
        public void Case13_AfterTheShowAJackIsStillKeptWhenTheHandHoldsNoTrump() => AssertMay("HJ H9 C7", "HJ", true, true, false, "case 13");

        [Test]
        public void AfterTheShowAJackOfAnotherSuitMayGoWhenTheHandHoldsTrump() => AssertMay("HJ S9 C7", "HJ", true, true, true, "the same rule as the bidder's");

        [Test]
        public void AfterTheShowTheJackOfTrumpIsACutSoItMayAlwaysBePlayed()
        {
            AssertMay("SJ H9 C7", "SJ", true, true, true, "a trump played after the show is a cut, not a discard");
            AssertMay("SJ", "SJ", true, true, true, "a lone Jack of trump");
        }

        // ------------------------------------------------------------ never stuck, never nothing to play

        [Test]
        public void ThereIsAlwaysACardToPlayAndEveryOptionIsInTheHand()
        {
            var rng = new Random(5);
            var deck = Deck.Full();
            for (int n = 0; n < 5000; n++)
            {
                var hand = deck.OrderBy(_ => rng.Next()).Take(1 + rng.Next(8)).ToArray();
                var trump = (Suit)rng.Next(4);
                bool revealed = rng.Next(2) == 0;
                bool knows = revealed || rng.Next(2) == 0;
                var options = JackRule.Discards(hand, trump, revealed, knows);
                Assert.IsNotEmpty(options, "a hand must never be stuck");
                Assert.IsTrue(options.All(hand.Contains));
                Assert.IsTrue(hand.Where(c => c.Rank != Rank.Jack).All(options.Contains), "a card that is not a Jack is always allowed");
            }
        }

        // ------------------------------------------------------------ inside a real round

        [Test]
        public void ARoundAppliesTheRuleToEachSeatByWhatItKnows()
        {
            // seat 0 bids with spades. Seat 1 leads hearts, and seat 2 (holds DJ and no spade) cannot follow.
            var round = StartedRound(DealA(), 0, Suit.Spades, RuleSet.Relaxed());
            Play(round, 1, "HJ");
            var hidden = round.GetLegalMoves(2);
            Assert.IsTrue(hidden.CanAskTrump);
            Assert.AreEqual(7, hidden.Cards.Length, "the Jack of diamonds may not be discarded");
            Assert.IsFalse(hidden.Cards.Contains(C("DJ")));

            Assert.IsTrue(round.TryAskTrump(2));
            var shown = round.GetLegalMoves(2);
            Assert.IsFalse(shown.Cards.Contains(C("DJ")), "seat 2 holds no spade, so the Jack is still kept after the show (case 13)");
            Assert.AreEqual(7, shown.Cards.Length);
        }

        [Test]
        public void ARoundLetsAJackOfAnotherSuitGoOnceTheHandHoldsTheShownTrump()
        {
            var round = StartedRound(DealA(), 3, Suit.Clubs, RuleSet.Relaxed());   // seat 2 holds DJ and the King of clubs
            Play(round, 1, "HJ");
            Assert.IsFalse(round.GetLegalMoves(2).Cards.Contains(C("DJ")), "hidden: another player may not discard a Jack");
            round.TryAskTrump(2);
            Assert.IsTrue(round.GetLegalMoves(2).Cards.Contains(C("DJ")), "shown: the hand holds a club, so the Jack of diamonds may go");
        }
    }
}
