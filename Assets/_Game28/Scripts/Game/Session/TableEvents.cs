using System;
using System.Collections.Generic;
using System.Linq;
using Game28.Core;

namespace Game28.Game
{
    /// <summary>What happened at the table, as the session tells it to one seat. Hidden cards appear only in that seat's copy.</summary>
    public enum Ev
    {
        RoundStart, BidStart, BidTurn, BidMade, TrumpChoice, Redeal, PlayStart, TurnStart, TrumpRevealed,
        CardPlayed, TrickWon, Say, RoundEnd, Rejected,
        ReadyState,   // after a round: who is ready for the next deal (readies)
        SeatChanged,  // a person dropped out (controlled = false, a computer plays the seat) or came back (controlled = true)
        SecondDeal,   // the other four cards are dealt: each seat gets all its cards (cards) and, for the holder, its own face-down card (hidden)
        TrumpCancelled, // an overcall or Thani cancelled the face-down trump: seat is its old holder, whose copy lists the cards back in hand (cards)
    }

    /// <summary>
    /// One table event. A flat class so it can be written with JsonUtility for the network. Cards travel as codes (see <see cref="CardCode"/>).
    /// Fields that a seat must not know (another hand, the hidden trump) are left empty in that seat's copy.
    /// </summary>
    [Serializable]
    public sealed class TableEvent
    {
        public Ev type;
        public int seat = -1;          // who acted or whose turn it is
        public int amount;             // a bid (0 = pass), trick points
        public int suit = -1;          // a trump suit, or -1 when this seat may not know it
        public int card = -1;          // a played card
        public int[] cards;            // this seat's own cards: hand, first four or legal moves
        public string text;            // Say bubbles, rejection reasons

        // round and match state
        public int roundNo, dealer;
        public int dealNo;             // counts every deal of the session, a redeal included, so a screen can tell a repeated or late event from a new deal
        public string[] names;
        public int[] faces;            // each seat's face colour (0 to 5) for people at a shared table; -1 shows the seat's portrait
        public int[] readies;          // ReadyState: 1 ready, 0 not yet, -1 a computer seat
        public int[] cardsLeft;        // per seat
        public int bidder = -1, highBid, target, bidderTeam = -1;
        public int[] bidOrder, bids;   // bidding: seat order and each seat's bid (Round.NoBid / Round.PassBid / amount)
        public int minimumBid, minBidRule;
        public bool canPass, canBid, canAsk, controlled; // controlled: the seat's player chooses (not a computer)
        public int turnId;
        public int decidedTeam = -1;   // the team already sure to win the round (0 or 1), or -1
        public bool skipped;           // RoundEnd: the round was finished early at the player's request
        public int hidden = -1;        // the bidder's own face-down trump card (only in the bidder's copy), or -1
        public float timeLimit;        // not used any more (there is no turn limit); kept so phones on an older version still read the message
        public bool byPlay;            // trump revealed by playing the face-down card, not by asking
        public int trumpCard = -1;     // TrumpRevealed: the face-down card itself, now known to everybody, or -1
        public int[] points = new int[2], tricks = new int[2];
        public int[] matchPoints = new int[2], matchBefore = new int[2];
        public int gameTo, warn0, warn1;
        public bool single;            // Single Round: one deal, a win or a loss, no game points
        public int[] trick;            // the completed trick: seat * 100 + card code
        public int winner = -1;
        public bool bidMade, matchOver;
        public int scoringTeam, awarded, winnerTeam = -1, invalid;

        // stage 2 (the overcall round) and Thani
        public int stage = 1;          // BidStart / BidTurn / BidMade / TrumpChoice: 1 the first bid, 2 the overcall round
        public int maxBid;             // BidTurn: the highest amount that may be named in this stage (Thani aside)
        public bool canThani;          // BidTurn: this seat may call Thani
        public bool partnerLocked;     // BidTurn: this seat's own partner holds the bid, so the seat may not casually raise it
        public int[] ocOrder, overcalls; // stage 2: the seats in turn order, and each seat's answer (Round.NoBid / PassBid / 22 to 27 / Round.ThaniCall)
        public int contract;           // Game28.Core.Contract: Normal, Overcall or Thani
        public int sitOut = -1;        // Thani: the caller's partner, whose cards are out of play

        public TableEvent Clone() => (TableEvent)MemberwiseClone();
    }

    public enum Act { Bid, Pass, Trump, Play, AskTrump, Ready, Skip, Thani }

    /// <summary>What a player chose. Sent from a phone to the session, which checks it with the rules before applying it.</summary>
    [Serializable]
    public sealed class PlayerAction
    {
        public Act type;
        public int amount;
        public int suit;
        public int card = -1;

        public static PlayerAction Bid(int amount) => new PlayerAction { type = amount > 0 ? Act.Bid : Act.Pass, amount = amount };
        public static PlayerAction Trump(Suit s) => new PlayerAction { type = Act.Trump, suit = (int)s };
        /// <summary>The card the bidder places face down. Its suit becomes the trump.</summary>
        public static PlayerAction Trump(Card c) => new PlayerAction { type = Act.Trump, suit = (int)c.Suit, card = CardCode.Of(c) };
        public static PlayerAction Play(Card c) => new PlayerAction { type = Act.Play, card = CardCode.Of(c) };
        public static PlayerAction Simple(Act a) => new PlayerAction { type = a };
        /// <summary>Stage 2: play alone for all eight tricks.</summary>
        public static PlayerAction Thani() => Simple(Act.Thani);
    }

    /// <summary>Cards as small integers for events and messages: suit * 8 + rank.</summary>
    public static class CardCode
    {
        public static int Of(Card c) => (int)c.Suit * 8 + (int)c.Rank;
        public static Card To(int code) => new Card((Suit)(code / 8), (Rank)(code % 8));

        public static int[] Of(IEnumerable<Card> cards)
        {
            var l = new List<int>();
            foreach (var c in cards) l.Add(Of(c));
            return l.ToArray();
        }

        public static List<Card> To(int[] codes)
        {
            var l = new List<Card>();
            if (codes != null) foreach (var c in codes) l.Add(To(c));
            return l;
        }
    }

    /// <summary>Somebody who watches the table from one seat: the screen on this phone, or a connection to another phone.</summary>
    public interface ITableListener
    {
        void OnEvent(TableEvent e);
        /// <summary>False while it is still animating earlier events; the session waits for it so the table never runs ahead of the screen.</summary>
        bool Idle { get; }
    }

    /// <summary>The bidding as the bid sheet needs it, without the hidden cards of a Round.</summary>
    public sealed class BidInfo
    {
        public int[] Order = new int[4];
        public int[] Bids = new int[4];
        public int HighBid, HighBidder = -1, MinimumBid, MinBidRule;
        public bool CanPass, CanBid;

        // stage 2
        public int Stage = 1;
        public int MaxBid = Round.MaxBid;
        public bool CanThani, PartnerLocked;
        public int[] OvercallOrder = new int[0];
        public int[] Overcalls = { Round.NoBid, Round.NoBid, Round.NoBid, Round.NoBid };

        public int BidOf(int seat) => Bids[seat];
        /// <summary>A seat's answer in the overcall round: Round.NoBid not yet, PassBid, 22 to 27, or Round.ThaniCall.</summary>
        public int OvercallOf(int seat) => Overcalls[seat];

        public static BidInfo From(TableEvent e) => new BidInfo
        {
            Order = e.bidOrder ?? new int[4], Bids = e.bids ?? new int[4], HighBid = e.highBid, HighBidder = e.bidder,
            MinimumBid = e.minimumBid, MinBidRule = e.minBidRule, CanPass = e.canPass, CanBid = e.canBid,
            Stage = e.stage, MaxBid = e.maxBid > 0 ? e.maxBid : Round.MaxBid, CanThani = e.canThani, PartnerLocked = e.partnerLocked,
            OvercallOrder = e.ocOrder ?? new int[0],
            Overcalls = e.overcalls ?? new[] { Round.NoBid, Round.NoBid, Round.NoBid, Round.NoBid },
        };

        /// <summary>From a live round, for the seat whose options are shown.</summary>
        public static BidInfo From(Round r, int seat)
        {
            bool stage2 = r.Phase == RoundPhase.Overcall;
            var b = new BidInfo
            {
                HighBid = r.HighBid, HighBidder = r.HighBidder, MinBidRule = r.Rules.MinBid, Stage = stage2 ? 2 : 1,
                MinimumBid = stage2 ? r.MinimumOvercallFor(seat) : Math.Min(r.MinimumBidFor(seat), Round.MaxBid + 1),
                MaxBid = stage2 ? Round.OvercallMax : Round.MaxBid,
                CanPass = stage2 ? r.CanPassOvercall(seat) : r.CanPass(seat),
                CanBid = stage2 ? r.CanOvercall(seat) : r.CanBid(seat),
                CanThani = r.CanCallThani(seat), PartnerLocked = r.IsPartnerLocked(seat),
                OvercallOrder = r.OvercallOrder.ToArray(),
            };
            for (int i = 0; i < 4; i++) { b.Order[i] = r.BidOrder[i]; b.Bids[i] = r.BidOf(i); b.Overcalls[i] = r.OvercallOf(i); }
            return b;
        }
    }
}
