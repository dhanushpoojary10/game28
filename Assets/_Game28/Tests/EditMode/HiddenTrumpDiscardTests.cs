using System.Linq;
using Game28.Core;
using NUnit.Framework;
using static Game28.Tests.TestDeals;

namespace Game28.Tests
{
    /// <summary>A trump-suit card thrown away before the trump is shown is only a discard, even if someone shows the trump later in the same trick.</summary>
    public class HiddenTrumpDiscardTests
    {
        // Diamonds are trump. Seats in playing order: right (leads clubs, bidder), teammate, left, then me (the dealer).
        static Round Table(out int right, out int mate, out int left, out int me)
        {
            right = Seat.Next(0); // the dealer is seat 0, so the player after him leads
            mate = (right + 1) & 3; left = (right + 2) & 3; me = (right + 3) & 3;
            var hands = new string[4];
            hands[right] = "DQ CA C10 C9 C8 H7 H8 H9";
            hands[mate] = "CK CQ CJ C7 DJ H10 HJ HA";
            hands[left] = "D9 DA D10 DK HK HQ SK SQ";
            hands[me] = "D7 S9 SA S10 D8 SJ S7 S8";
            var r = new Round(RuleSet.Standard(), 0, DealWith(hands[0], hands[1], hands[2], hands[3]));
            while (r.Phase == RoundPhase.Bidding)
            {
                int seat = r.BidTurn;
                if (!(seat == right ? r.TryBid(seat, r.MinimumBidFor(seat)) : r.TryPass(seat))) Assert.Fail("bidding stuck at seat " + seat + " phase " + r.Phase);
            }
            Assert.AreEqual(RoundPhase.ChoosingTrump, r.Phase, "phase after bidding; high bidder " + r.HighBidder + " expected " + right);
            Assert.AreEqual(right, r.HighBidder);
            Assert.IsTrue(r.TrySetTrump(right, Suit.Diamonds), "first four of the bidder: " + string.Join(" ", r.FirstFour(right).Select(c => c.ToString())));
            PassOvercall(r);
            return r;
        }

        [Test]
        public void ATrumpSuitCardDiscardedBeforeTheTrumpIsShownCannotWinTheTrick()
        {
            var round = Table(out int right, out int mate, out int left, out int me);
            Assert.AreEqual(right, round.TurnSeat);
            Play(round, right, "CA");
            Play(round, mate, "CQ");
            Play(round, left, "D9");                       // cannot follow, does not ask for the trump: a plain discard
            Assert.IsFalse(round.TrumpRevealed);
            Assert.IsTrue(round.TryAskTrump(me), "I ask for the trump to be shown");
            Play(round, me, "D7");                         // and cut with it

            Assert.AreEqual(3, round.Points[Seat.Team(me)], "my team took the trick: A of clubs 1 + 9 of diamonds 2");
            Assert.AreEqual(0, round.Points[Seat.Team(left)], "the left player's team got nothing from it");
            Assert.AreEqual(me, round.TurnSeat, "the winner leads the next trick");
        }

        [Test]
        public void TheSameDiscardBeatsNothingWhenNobodyCutsAfterwards()
        {
            var round = Table(out int right, out int mate, out int left, out int me);
            Play(round, right, "CA");
            Play(round, mate, "CQ");
            Play(round, left, "D9");
            Play(round, me, "S7");                         // I discard too: the highest club wins
            Assert.AreEqual(right, round.TurnSeat);
            Assert.IsFalse(round.TrumpRevealed);
        }

        [Test]
        public void ADiscardedTrumpCardDoesNotCountEvenWhenTheWinnerIsWorkedMidTrick()
        {
            var cards = new[]
            {
                new PlayedCard(0, C("CA")),
                new PlayedCard(1, C("CQ")),
                new PlayedCard(2, C("D9"), false),         // played before the trump was shown
                new PlayedCard(3, C("D7"), true),
            };
            Assert.AreEqual(3, Trick.Winner(cards, Suit.Diamonds, true), "the cut played after the reveal wins");
            var onlyDiscard = new[]
            {
                new PlayedCard(0, C("CA")),
                new PlayedCard(1, C("CQ")),
                new PlayedCard(2, C("D9"), false),
                new PlayedCard(3, C("C8")),
            };
            Assert.AreEqual(0, Trick.Winner(onlyDiscard, Suit.Diamonds, true), "a discarded trump card never wins by itself");
        }
    }
}
