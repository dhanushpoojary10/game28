using System.Collections.Generic;
using System.Linq;

namespace Game28.Core
{
    /// <summary>
    /// What a player at the table could remember: the cards in their own hand, every card already played (everyone saw those), and who has
    /// shown they hold none of a suit. Built only from public state and the seat's own cards, never from the other hands.
    /// </summary>
    public sealed class CardMemory
    {
        readonly Round round;
        readonly int seat;
        readonly HashSet<Card> unseen = new HashSet<Card>();
        readonly bool[,] void_ = new bool[Seat.Count, 4];

        public CardMemory(Round round, int seat)
        {
            this.round = round;
            this.seat = seat;
            foreach (var c in Deck.Full()) unseen.Add(c);
            foreach (var c in round.VisibleHand(seat)) unseen.Remove(c);
            // the bidder's own face-down trump card is its own business: the others cannot know it, and it is not in a hand they could see
            foreach (var p in round.PlayedLog) unseen.Remove(p.Card);
            if (seat == round.HighBidder && round.HiddenTrumpCard.HasValue) unseen.Remove(round.HiddenTrumpCard.Value);

            // a seat that did not follow the suit led is out of that suit
            var log = round.PlayedLog;
            int per = round.PlayersInTrick;
            for (int i = 0; i + per <= log.Count; i += per)
            {
                var led = log[i].Card.Suit;
                for (int k = 1; k < per; k++)
                    if (log[i + k].Card.Suit != led) void_[log[i + k].Seat, (int)led] = true;
            }
            // and one that is yet to follow in the trick in progress
            var cur = round.CurrentTrick;
            for (int k = 1; k < cur.Count; k++)
                if (cur[k].Card.Suit != cur[0].Card.Suit) void_[cur[k].Seat, (int)cur[0].Card.Suit] = true;
        }

        /// <summary>The card is still out there in someone else's hand (or the bidder's face-down card).</summary>
        public bool IsUnseen(Card c) => unseen.Contains(c);

        /// <summary>Every card that is neither in this player's hand nor played yet: somewhere in the other players' hands.</summary>
        public IEnumerable<Card> Unseen => unseen;

        public int UnseenCount(Suit suit) => unseen.Count(c => c.Suit == suit);

        /// <summary>The seat has failed to follow this suit at some point.</summary>
        public bool IsVoid(int s, Suit suit) => void_[s, (int)suit];

        /// <summary>No unseen card of the suit is higher: this card wins its suit unless someone trumps it.</summary>
        public bool IsMaster(Card c) => !unseen.Any(u => u.Suit == c.Suit && u.Strength > c.Strength);

        /// <summary>
        /// Could a later player still beat the card that is winning the open trick? Only players of the other team are counted. A player who is
        /// known to be out of the led suit can only beat it by trumping (when the trump is known to the table), otherwise by a higher card of the suit.
        /// </summary>
        public bool CanStillBeBeaten(bool useVoids)
        {
            var cur = round.CurrentTrick;
            if (cur.Count == 0) return false;
            int per = round.PlayersInTrick;
            int winnerIdx = Trick.Winner(cur, round.Trump, round.TrumpRevealed);
            var win = cur[winnerIdx].Card;
            var led = cur[0].Card.Suit;
            bool trumpKnown = round.TrumpRevealed;
            int me = seat;
            // seats still to play after the one acting now
            int s = seat;
            for (int k = cur.Count + 1; k < per; k++)
            {
                s = (s + 1) & 3;
                if (round.SitOutSeat == s) s = (s + 1) & 3;
                if (Seat.Team(s) == Seat.Team(me)) continue;
                bool outOfLed = useVoids && IsVoid(s, led);
                bool higherInSuit = !outOfLed && unseen.Any(u => u.Suit == led && u.Strength > win.Strength && win.Suit == led);
                if (higherInSuit) return true;
                if (trumpKnown && round.Trump != led)
                {
                    // a trump can beat any card that is not itself a higher trump
                    bool winIsTrump = win.Suit == round.Trump;
                    bool couldHoldTrump = unseen.Any(u => u.Suit == round.Trump && (!winIsTrump || u.Strength > win.Strength));
                    if (couldHoldTrump && (!useVoids || outOfLed)) return true;
                }
            }
            return false;
        }

    }
}
