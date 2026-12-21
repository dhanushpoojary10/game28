using System;
using System.Collections.Generic;

namespace Game28.Core
{
    /// <summary>Suit order is the display order used in a player's hand (black, red, black, red).</summary>
    public enum Suit { Spades = 0, Hearts = 1, Clubs = 2, Diamonds = 3 }

    /// <summary>Ascending strength: Seven is the weakest card in a suit, Jack the strongest.</summary>
    public enum Rank { Seven = 0, Eight = 1, Queen = 2, King = 3, Ten = 4, Ace = 5, Nine = 6, Jack = 7 }

    public readonly struct Card : IEquatable<Card>
    {
        public readonly Suit Suit;
        public readonly Rank Rank;

        public Card(Suit suit, Rank rank)
        {
            Suit = suit;
            Rank = rank;
        }

        /// <summary>Higher beats lower within a suit.</summary>
        public int Strength => (int)Rank;

        /// <summary>Only J (3), 9 (2), A (1) and 10 (1) score. The pack holds 28 points in total.</summary>
        public int Points
        {
            get
            {
                switch (Rank)
                {
                    case Rank.Jack: return 3;
                    case Rank.Nine: return 2;
                    case Rank.Ace: return 1;
                    case Rank.Ten: return 1;
                    default: return 0;
                }
            }
        }

        public string RankLabel
        {
            get
            {
                switch (Rank)
                {
                    case Rank.Jack: return "J";
                    case Rank.Nine: return "9";
                    case Rank.Ace: return "A";
                    case Rank.Ten: return "10";
                    case Rank.King: return "K";
                    case Rank.Queen: return "Q";
                    case Rank.Eight: return "8";
                    default: return "7";
                }
            }
        }

        public char SuitLetter => "SHCD"[(int)Suit];

        /// <summary>Short stable id such as "SJ" or "H10". Useful for sprite names and logs.</summary>
        public string Id => SuitLetter + RankLabel;

        public bool Equals(Card other) => Suit == other.Suit && Rank == other.Rank;
        public override bool Equals(object obj) => obj is Card c && Equals(c);
        public override int GetHashCode() => ((int)Suit << 3) | (int)Rank;
        public static bool operator ==(Card a, Card b) => a.Equals(b);
        public static bool operator !=(Card a, Card b) => !a.Equals(b);
        public override string ToString() => Id;
    }

    public static class Deck
    {
        public const int TotalPoints = 28;

        /// <summary>The 32 cards: 7 to Ace in each suit.</summary>
        public static List<Card> Full()
        {
            var cards = new List<Card>(32);
            for (int s = 0; s < 4; s++)
                for (int r = 0; r < 8; r++)
                    cards.Add(new Card((Suit)s, (Rank)r));
            return cards;
        }

        /// <summary>Shuffles the deck and returns four hands of eight cards, indexed by seat.</summary>
        public static Card[][] Deal(Random rng)
        {
            var cards = Full();
            for (int i = cards.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                var tmp = cards[i];
                cards[i] = cards[j];
                cards[j] = tmp;
            }

            var hands = new Card[Seat.Count][];
            for (int s = 0; s < Seat.Count; s++)
            {
                hands[s] = new Card[Round.CardsPerHand];
                for (int k = 0; k < Round.CardsPerHand; k++)
                    hands[s][k] = cards[s * Round.CardsPerHand + k];
            }
            return hands;
        }
    }

    /// <summary>
    /// Seats are numbered 0 to 3 in the order play moves (anticlockwise on screen).
    /// Partners sit opposite each other, so seats 0 and 2 are one team and 1 and 3 the other.
    /// </summary>
    public static class Seat
    {
        public const int Count = 4;
        public static int Next(int seat) => (seat + 1) & 3;
        public static int Partner(int seat) => (seat + 2) & 3;
        public static int Team(int seat) => seat & 1;
    }
}
