using System;
using System.Linq;
using Game28.Core;

namespace Game28.Tests
{
    /// <summary>Hand-built deals so each test can set up an exact situation.</summary>
    internal static class TestDeals
    {
        public static Card C(string id)
        {
            Suit suit;
            switch (id[0])
            {
                case 'S': suit = Suit.Spades; break;
                case 'H': suit = Suit.Hearts; break;
                case 'C': suit = Suit.Clubs; break;
                case 'D': suit = Suit.Diamonds; break;
                default: throw new ArgumentException("Bad suit in " + id);
            }
            Rank rank;
            switch (id.Substring(1))
            {
                case "J": rank = Rank.Jack; break;
                case "9": rank = Rank.Nine; break;
                case "A": rank = Rank.Ace; break;
                case "10": rank = Rank.Ten; break;
                case "K": rank = Rank.King; break;
                case "Q": rank = Rank.Queen; break;
                case "8": rank = Rank.Eight; break;
                case "7": rank = Rank.Seven; break;
                default: throw new ArgumentException("Bad rank in " + id);
            }
            return new Card(suit, rank);
        }

        public static Card[] Hand(string cards) => cards.Split(' ').Select(C).ToArray();

        /// <summary>Each seat holds one suit's four scoring cards in front, so first fours are easy to reason about.</summary>
        public static Card[][] DealA() => new[]
        {
            Hand("SJ S9 SA S10 HK HQ H8 H7"),
            Hand("HJ H9 HA H10 SK SQ S8 S7"),
            Hand("DJ D9 DA D10 CK DQ D8 D7"),
            Hand("CJ C9 CA C10 DK CQ C8 C7")
        };

        /// <summary>Seat 0 all spades, seat 1 all hearts, seat 2 has diamonds and clubs, seat 3 the rest.</summary>
        public static Card[][] DealB() => new[]
        {
            Hand("SJ S9 SA S10 SK SQ S8 S7"),
            Hand("HJ H9 HA H10 HK HQ H8 H7"),
            Hand("DJ D9 DA D10 CK CQ C8 C7"),
            Hand("CJ C9 CA C10 DK DQ D8 D7")
        };

        /// <summary>A round at the start of Stage 2: the bidder has laid a card of the trump suit face down and nobody has answered yet.</summary>
        public static Round AtOvercall(Card[][] deal, int bidder, Suit trump, RuleSet rules = null)
        {
            var round = new Round(rules ?? RuleSet.Standard(), 0, deal);
            // The opener cannot pass and bids the minimum; the bidder (if someone else) outbids it when their turn comes; everyone else passes.
            int opener = round.BidOrder[0];
            while (round.Phase == RoundPhase.Bidding)
            {
                int seat = round.BidTurn;
                bool ok = seat == bidder || seat == opener ? round.TryBid(seat, round.MinimumBidFor(seat)) : round.TryPass(seat);
                if (!ok) throw new InvalidOperationException("Seat " + seat + " could not act in the bidding set-up.");
            }
            if (round.Phase != RoundPhase.ChoosingTrump) throw new InvalidOperationException("Bidding did not finish as expected.");
            if (!round.TrySetTrump(bidder, trump)) throw new InvalidOperationException("Trump rejected.");
            return round;
        }

        /// <summary>Everybody passes the Stage 2 overcall round, so the Stage 1 bid and trump stand.</summary>
        public static void PassOvercall(Round round)
        {
            while (round.Phase == RoundPhase.Overcall)
                if (!round.TryPassOvercall(round.OvercallTurn)) throw new InvalidOperationException("Pass refused.");
        }

        /// <summary>A round with the trump set and nobody overcalling, ready for the first trick (the trump card is face down).</summary>
        public static Round StartedRound(Card[][] deal, int bidder, Suit trump, RuleSet rules = null)
        {
            var round = AtOvercall(deal, bidder, trump, rules);
            PassOvercall(round);
            return round;
        }

        /// <summary>A deal where the given hands start with the listed cards; every other card is dealt out in deck order.</summary>
        public static Card[][] DealWith(string s0, string s1 = null, string s2 = null, string s3 = null)
        {
            var fixedHands = new[] { s0, s1, s2, s3 }.Select(s => s == null ? new Card[0] : Hand(s)).ToArray();
            var used = fixedHands.SelectMany(h => h).ToList();
            var rest = Deck.Full().Where(c => !used.Contains(c)).ToList();
            var result = new Card[4][];
            for (int i = 0; i < 4; i++)
            {
                var h = fixedHands[i].ToList();
                while (h.Count < 8) { h.Add(rest[0]); rest.RemoveAt(0); }
                result[i] = h.ToArray();
            }
            return result;
        }

        public static void Play(Round round, int seat, string card)
        {
            if (!round.TryPlay(seat, C(card), out _))
                throw new InvalidOperationException($"Seat {seat} could not play {card}.");
        }
    }
}
