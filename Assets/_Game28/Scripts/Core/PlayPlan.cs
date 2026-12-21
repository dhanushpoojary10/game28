using System;
using System.Collections.Generic;
using System.Linq;

namespace Game28.Core
{
    /// <summary>
    /// The card-play game plan of the Intermediate and Expert computers.
    /// <para>Leading: the bidder with the trump shown draws the opponents' trumps when it holds the top one; otherwise it cashes the cards that
    /// cannot be beaten (the most valuable first) and, with none, leads its cheapest card and keeps the trump suit back.</para>
    /// <para>Following, and discarding: every legal card is scored by what it is worth to the player's team: the points on the trick if the team
    /// takes it, minus the points handed over if it does not, minus what the card is worth if kept for later. "Takes it" is a probability, worked
    /// out from the cards still unseen (everyone saw the cards already played) and, at Expert level, from who has shown they are out of a suit.
    /// So a high card is spent on a trick that is worth it and a later player is unlikely to beat, points go onto a partner's safe trick, and the
    /// cheapest card is thrown when the trick is lost anyway.</para>
    /// <para>Asking for the trump is scored the same way, against the best discard.</para>
    /// Nothing here looks at another player's hand, and the hidden trump suit is used only by a player who knows it (the bidder, or everyone once
    /// it is shown).
    /// </summary>
    public sealed class PlayPlan
    {
        readonly Round r;
        readonly int me;
        readonly CardMemory mem;
        readonly bool voids;
        readonly bool trumpKnown;           // this player knows which suit is trump
        readonly int[] others;              // the three other players
        readonly List<int> later = new List<int>();   // players still to play after this one in the open trick
        readonly List<Card> hand;
        readonly int tricksLeft;
        readonly List<PlayedCard> cur;

        // ---- tuning (fitted by simulation) -------------------------------------------------------------------------------------------------
        const double KeepPoint = 0.1;        // a card's points count this much when it is kept for later
        const double KeepMaster = 0.9;       // a card that wins its suit is worth this much to keep
        const double KeepStrength = 0.03;    // per step of rank
        const double RevealCost = 0.8;       // showing the trump takes the secret away from the bidder's side
        const double HiddenCutBidder = 0.2;  // chance the bidder shows and cuts when out of the led suit and the trump is still hidden
        const double HiddenCutOther = 0.05;

        public PlayPlan(Round round, int seat, bool useVoids)
        {
            r = round;
            me = seat;
            voids = useVoids;
            mem = new CardMemory(round, seat);
            trumpKnown = round.TrumpRevealed || seat == round.HighBidder;
            hand = round.VisibleHand(seat).ToList();
            cur = round.CurrentTrick.ToList();
            tricksLeft = Round.TotalTricks - round.TricksPlayed;

            var o = new List<int>();
            for (int s = 0; s < Seat.Count; s++) if (s != seat && s != round.SitOutSeat) o.Add(s);
            others = o.ToArray();

            int s2 = seat;
            int count = round.PlayersInTrick - cur.Count - 1;
            for (int i = 0; i < count; i++)
            {
                s2 = Seat.Next(s2);
                if (s2 == round.SitOutSeat) s2 = Seat.Next(s2);
                later.Add(s2);
            }
        }

        bool Mine(int s) => Seat.Team(s) == Seat.Team(me);

        // ------------------------------------------------------------------------------------------------------------------ probabilities

        /// <summary>Chance that one particular unseen card of this suit is in this player's hand.</summary>
        double Pe(int s, Suit suit)
        {
            int eligible = 0;
            foreach (int o in others) if (!(voids && mem.IsVoid(o, suit))) eligible++;
            if (eligible == 0) return 0;
            if (voids && mem.IsVoid(s, suit)) return 0;
            return 1.0 / eligible;
        }

        static double AtLeastOne(double p, int n) => n <= 0 || p <= 0 ? 0 : 1 - Math.Pow(1 - p, n);

        /// <summary>Chance that this later player takes the trick away from the card <paramref name="w"/> (currently winning, in the suit <paramref name="led"/>).</summary>
        double PBeat(int s, Card w, Suit led, bool trumpOut)
        {
            Suit trump = trumpKnown || trumpOut ? r.Trump : default; // never read unless the suit is known to this player
            if (trumpOut && w.Suit == trump)
                return AtLeastOne(Pe(s, trump), mem.Unseen.Count(u => u.Suit == trump && u.Strength > w.Strength));

            int higher = w.Suit == led ? mem.Unseen.Count(u => u.Suit == led && u.Strength > w.Strength) : 0;
            double pHi = AtLeastOne(Pe(s, led), higher);
            int ul = mem.UnseenCount(led);
            double pVoid = voids && mem.IsVoid(s, led) ? 1 : (ul == 0 ? 1 : Math.Pow(1 - Pe(s, led), ul));
            double pCut = 0;
            if (trumpOut && led != trump)
                pCut = pVoid * AtLeastOne(Pe(s, trump), mem.UnseenCount(trump));
            else if (!trumpOut && !Mine(s))
            {
                // the trump is hidden, but a player out of the led suit may still ask for it and cut
                double willing = s == r.HighBidder ? HiddenCutBidder : HiddenCutOther;
                double has = trumpKnown ? AtLeastOne(Pe(s, trump), mem.UnseenCount(trump)) : 1.0;
                pCut = pVoid * willing * has;
            }
            return 1 - (1 - pHi) * (1 - pCut);
        }

        double AvgUnseenPoints(Suit suit)
        {
            int n = 0, pts = 0;
            foreach (var u in mem.Unseen) if (u.Suit == suit) { n++; pts += u.Points; }
            return n == 0 ? 0.4 : (double)pts / n;
        }

        // ------------------------------------------------------------------------------------------------------------------------ scoring

        /// <summary>Probability that this team ends up with the trick if the card is played, and the expected points on it.</summary>
        void Outcome(Card c, bool trumpOut, out double pWin, out double points)
        {
            var list = new List<PlayedCard>(cur) { new PlayedCard(me, c) };
            Suit led = list[0].Card.Suit;
            int idx = Trick.Winner(list, r.Trump, trumpOut);
            int ws = list[idx].Seat;
            var w = list[idx].Card;

            if (Mine(ws))
            {
                pWin = 1;
                foreach (int s in later) if (!Mine(s)) pWin *= 1 - PBeat(s, w, led, trumpOut);
            }
            else
            {
                // an opponent is ahead: only a partner still to play can take it back
                int partner = Seat.Partner(me);
                pWin = 0;
                if (later.Contains(partner))
                {
                    int after = later.Count(s => !Mine(s) && later.IndexOf(s) > later.IndexOf(partner));
                    pWin = PBeat(partner, w, led, trumpOut) * Math.Pow(0.75, after);
                }
            }

            points = Trick.Points(list);
            double avg = AvgUnseenPoints(led);
            points += avg * later.Count;
        }

        double Keep(Card c)
        {
            double v = KeepPoint * c.Points + KeepStrength * c.Strength;
            if (tricksLeft > 1 && mem.IsMaster(c)) v += KeepMaster;
            if (trumpKnown && c.Suit == r.Trump) v += 0.5;
            return v;
        }

        int SuitCount(Suit s) => hand.Count(c => c.Suit == s);

        double Score(Card c, bool trumpOut)
        {
            Outcome(c, trumpOut, out double pWin, out double pts);
            double ev = pts * (2 * pWin - 1) - Keep(c);
            if (cur.Count > 0 && c.Suit != cur[0].Card.Suit)
                ev += 0.12 * (5 - SuitCount(c.Suit)); // throw from the short suit, so that it can be cut next time
            return ev;
        }

        // --------------------------------------------------------------------------------------------------------------------------- picks

        public Card Choose(IReadOnlyList<Card> legal) => cur.Count == 0 ? Lead(legal) : Follow(legal);

        Card Lead(IReadOnlyList<Card> legal)
        {
            // the bidder with the trump shown, holding the top trump: lead it, so that the opponents' trumps fall and cannot cut later
            if (me == r.HighBidder && r.TrumpRevealed && mem.UnseenCount(r.Trump) > 0 && SuitCount(r.Trump) >= 2)
            {
                var top = legal.Where(x => x.Suit == r.Trump && mem.IsMaster(x)).ToList();
                if (top.Count > 0) return top.OrderByDescending(x => x.Strength).First();
            }
            // a player who knows the trump keeps it back for cutting, unless the trump is all it has
            var pool = legal.Where(x => !(trumpKnown && x.Suit == r.Trump)).ToList();
            if (pool.Count == 0) pool = legal.ToList();
            // cards that nothing left can beat; at Expert level, not in a suit an opponent could cut
            var masters = pool.Where(x => mem.IsMaster(x) && !CouldBeCut(x.Suit)).ToList();
            if (masters.Count > 0) return masters.OrderByDescending(x => x.Points).ThenByDescending(x => x.Strength).First();
            // nothing is sure: lead low and keep the strong cards for tricks they can win
            return pool.OrderBy(x => x.Points).ThenBy(x => x.Strength).First();
        }

        /// <summary>The trump is out and an opponent has shown they hold none of this suit, so a card led in it could be cut.</summary>
        bool CouldBeCut(Suit suit)
        {
            if (!voids || !r.TrumpRevealed || suit == r.Trump || mem.UnseenCount(r.Trump) == 0) return false;
            foreach (int o in others) if (!Mine(o) && mem.IsVoid(o, suit)) return true;
            return false;
        }

        Card Follow(IReadOnlyList<Card> legal)
        {
            Card best = legal[0];
            double bestScore = double.NegativeInfinity;
            foreach (var c in legal)
            {
                double sc = Score(c, r.TrumpRevealed);
                if (sc > bestScore + 1e-9 || (Math.Abs(sc - bestScore) <= 1e-9 && c.Strength < best.Strength))
                {
                    bestScore = sc;
                    best = c;
                }
            }
            return best;
        }

        /// <summary>
        /// Out of the led suit with the trump hidden. Asking shows the trump and means cutting with it: worth it when the trick carries enough points
        /// and the other team is ahead. The bidder knows its own trump; anyone else is guessing that it holds a trump about two times in three.
        /// </summary>
        public bool ShouldAsk(IReadOnlyList<Card> discards)
        {
            if (cur.Count == 0 || r.TrumpRevealed) return false;
            var list0 = new List<PlayedCard>(cur);
            int ws0 = list0[Trick.Winner(list0, r.Trump, false)].Seat;
            if (Mine(ws0)) return false;

            double bestDiscard = double.NegativeInfinity;
            foreach (var c in discards) bestDiscard = Math.Max(bestDiscard, Score(c, false));

            double pts0 = Trick.Points(list0) + AvgUnseenPoints(cur[0].Card.Suit) * later.Count;
            double askValue;
            if (me == r.HighBidder)
            {
                var cuts = hand.Where(c => c.Suit == r.Trump).ToList();
                if (r.HiddenTrumpCard.HasValue) cuts.Add(r.HiddenTrumpCard.Value);
                if (cuts.Count == 0) return false;
                askValue = double.NegativeInfinity;
                foreach (var c in cuts)
                {
                    Outcome(c, true, out double pWin, out double pts);
                    double keep = KeepPoint * c.Points + KeepStrength * c.Strength;
                    askValue = Math.Max(askValue, pts * (2 * pWin - 1) - keep - RevealCost);
                }
            }
            else
            {
                const double pHold = 0.65, pCutWins = 0.8;
                double pWin = pHold * pCutWins;
                askValue = pts0 * (2 * pWin - 1) - RevealCost;
            }
            return askValue > bestDiscard;
        }
    }
}
