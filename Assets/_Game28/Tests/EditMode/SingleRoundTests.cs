using System;
using Game28.Core;
using NUnit.Framework;

namespace Game28.Tests
{
    /// <summary>Single Round: one deal, a win or a loss, no game points. And the house-rule checks the Single Round work confirmed.</summary>
    public class SingleRoundTests
    {
        static RuleSet Single()
        {
            var rules = RuleSet.Standard();
            rules.Mode = MatchMode.Single;
            return rules;
        }

        // team of seat: 0 and 2 are team 0, 1 and 3 are team 1
        static RoundResult Made(int bidderSeat, int bid = 14) => new RoundResult(bidderSeat, bid, bid, bid + 2);
        static RoundResult Missed(int bidderSeat, int bid = 14) => new RoundResult(bidderSeat, bid, bid, bid - 2);

        [Test]
        public void MultiRoundIsTheDefault()
        {
            Assert.AreEqual(MatchMode.Multi, RuleSet.Standard().Mode);
            Assert.IsFalse(RuleSet.Standard().IsSingle);
        }

        [Test]
        public void ModeIsNotPartOfAPreset()
        {
            Assert.IsTrue(RuleSet.Standard().SameAs(Single()), "a preset stays the same preset in either mode");
        }

        [Test]
        public void OneMadeDealEndsTheMatchWithTheBiddersWinning()
        {
            var match = new Match(Single());
            match.Apply(Made(0, 16));
            Assert.IsTrue(match.IsOver);
            Assert.AreEqual(0, match.WinnerTeam);
            Assert.AreEqual(0, match.GamePoints[0] + match.GamePoints[1], "no game points in a Single Round");
        }

        [Test]
        public void OneMissedDealEndsTheMatchWithTheOpponentsWinning()
        {
            var match = new Match(Single());
            match.Apply(Missed(1, 22));
            Assert.IsTrue(match.IsOver);
            Assert.AreEqual(0, match.WinnerTeam, "seat 1 is team 1; the other team wins");
            Assert.AreEqual(0, match.GamePoints[0] + match.GamePoints[1]);
        }

        [Test]
        public void SingleRoundNeverWarns()
        {
            var match = new Match(Single());
            Assert.AreEqual(0, match.Warning(0));
            Assert.AreEqual(0, match.Warning(1));
        }

        [Test]
        public void MultiRoundIsUnchanged()
        {
            var match = new Match(RuleSet.Standard());
            match.Apply(Made(0, 16));
            Assert.IsFalse(match.IsOver);
            Assert.AreEqual(1, match.GamePoints[0]);
        }

        [Test]
        public void ASingleRoundPlaysThroughOvercallAndThaniToTheEnd()
        {
            int overcalls = 0, thanis = 0, finished = 0;
            for (int seed = 0; seed < 300; seed++)
            {
                var rng = new Random(seed);
                var round = new Round(Single(), seed % 4, Deck.Deal(rng));
                var bot = new SimpleBot(rng);
                int guard = 0;
                while (round.Phase != RoundPhase.Finished && round.Phase != RoundPhase.Redeal)
                {
                    BotDriver.Act(round, bot);
                    Assert.Less(++guard, 200, "seed " + seed);
                }
                if (round.Phase == RoundPhase.Redeal) continue;
                finished++;
                if (round.Contract == Contract.Overcall) overcalls++;
                if (round.Contract == Contract.Thani) thanis++;
                var match = new Match(Single());
                match.Apply(round.Result);
                Assert.IsTrue(match.IsOver);
                Assert.AreEqual(round.Result.ScoringTeam, match.WinnerTeam, "seed " + seed);
            }
            Assert.Greater(finished, 150);
            TestContext.WriteLine($"{finished} rounds, {overcalls} overcalls, {thanis} Thani.");
        }

        // ---- house rules confirmed with the colleague's PDF

        [Test]
        public void TheFirstBidderCannotPassAndOpensAtFourteen()
        {
            var round = new Round(RuleSet.Standard(), 0, TestDeals.DealA());
            int first = round.BidTurn;
            Assert.AreEqual(1, first, "the player after the dealer opens");
            Assert.IsFalse(round.CanPass(first));
            Assert.IsFalse(round.TryPass(first));
            Assert.AreEqual(14, round.MinimumBidFor(first));
            Assert.IsTrue(round.CanBid(first));
        }

        [Test]
        public void SomeoneAlwaysBidsSoAllFourPassingCannotHappen()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var rng = new Random(seed);
                var round = new Round(RuleSet.Standard(), seed % 4, Deck.Deal(rng));
                int turns = 0;
                // everyone who may pass, passes; the first bidder cannot, so a bid always exists
                while (round.Phase == RoundPhase.Bidding)
                {
                    int s = round.BidTurn;
                    if (!round.TryPass(s)) Assert.IsTrue(round.TryBid(s, round.MinimumBidFor(s)));
                    Assert.Less(++turns, 5);
                }
                Assert.GreaterOrEqual(round.HighBidder, 0);
            }
        }

        [Test]
        public void SecondCallStartsAtTwentyTwoAndTheFirstPlayerMayPass()
        {
            var round = new Round(RuleSet.Standard(), 0, TestDeals.DealA());
            round.TryBid(1, 14); round.TryPass(2); round.TryPass(0); round.TryPass(3);
            Assert.IsTrue(round.TrySetTrump(1, round.TrumpChoices(1)[0]));
            Assert.AreEqual(RoundPhase.Overcall, round.Phase);
            int first = round.OvercallTurn;
            Assert.AreEqual(22, round.MinimumOvercallFor(first));
            Assert.IsTrue(round.CanPassOvercall(first));
        }

        [Test]
        public void ARevealedTrumpBeatsTheLeadSuitButAHiddenOneIsJustAnotherCard()
        {
            var played = new[]
            {
                new PlayedCard(0, new Card(Suit.Hearts, Rank.King)),
                new PlayedCard(1, new Card(Suit.Spades, Rank.Seven)), // a trump card, not yet shown
                new PlayedCard(2, new Card(Suit.Hearts, Rank.Queen)),
                new PlayedCard(3, new Card(Suit.Hearts, Rank.Eight)),
            };
            Assert.AreEqual(0, Trick.Winner(played, Suit.Spades, false), "hidden: the highest card of the led suit wins");
            Assert.AreEqual(1, Trick.Winner(played, Suit.Spades, true), "shown: the trump wins");
        }
    }
}
