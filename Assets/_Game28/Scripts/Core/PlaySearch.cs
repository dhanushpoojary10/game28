using System;
using System.Collections.Generic;
using System.Linq;

namespace Game28.Core
{
    /// <summary>
    /// A bare-bones copy of the play of a round, held in bit masks so that thousands of whole rounds can be played out per second. It follows the
    /// same rules as <see cref="Round"/> (following suit, the hidden trump, asking for it, cutting, the Jack discard rule, the bidder's last card).
    /// Card index = suit * 8 + rank, as in <see cref="Card"/>.
    /// </summary>
    internal sealed class SimState
    {
        public static readonly int[] PointsOf = { 0, 0, 0, 0, 1, 1, 2, 3 };   // by rank: Ten and Ace 1, Nine 2, Jack 3
        const uint JackMask = (1u << 7) | (1u << 15) | (1u << 23) | (1u << 31);

        public readonly uint[] H = new uint[4];
        public int Hidden = -1;          // the bidder's face-down trump card, -1 when none (or already turned over)
        public int Bidder;
        public int Trump;
        public bool Revealed;
        public int MustCut = -1;
        public bool MustCutRule;
        public int Turn;
        public int Count;                // cards on the table in the open trick
        public readonly int[] TSeat = new int[4];
        public readonly int[] TCard = new int[4];
        public readonly bool[] TLive = new bool[4];   // the card was played with the trump already shown (a trump-suit card played earlier is only a discard)
        public readonly int[] Pts = new int[2];   // card points won so far, by team
        public int TricksLeft;           // including the open one

        public static int SuitOf(int card) => card >> 3;
        public static int RankOf(int card) => card & 7;
        public static uint SuitMask(int suit) => 0xFFu << (suit * 8);
        public static int Team(int seat) => seat & 1;

        public void CopyFrom(SimState o)
        {
            Array.Copy(o.H, H, 4);
            Hidden = o.Hidden; Bidder = o.Bidder; Trump = o.Trump; Revealed = o.Revealed; MustCut = o.MustCut; MustCutRule = o.MustCutRule;
            Turn = o.Turn; Count = o.Count;
            Array.Copy(o.TSeat, TSeat, 4); Array.Copy(o.TCard, TCard, 4); Array.Copy(o.TLive, TLive, 4);
            Pts[0] = o.Pts[0]; Pts[1] = o.Pts[1];
            TricksLeft = o.TricksLeft;
        }

        /// <summary>The cards a seat may play now; <paramref name="canAsk"/> says whether it may also ask for the hidden trump.</summary>
        public uint Legal(int seat, out bool canAsk)
        {
            canAsk = false;
            uint hand = H[seat];
            if (hand == 0 && Hidden >= 0 && seat == Bidder) return 1u << Hidden;   // the eighth trick: the face-down card turns over
            if (Count == 0)
            {
                if (!Revealed && seat == Bidder)
                {
                    uint others = hand & ~SuitMask(Trump);
                    if (others != 0) return others;
                }
                return hand;
            }
            uint follow = hand & SuitMask(SuitOf(TCard[0]));
            if (follow != 0) return follow;
            if (!Revealed)
            {
                canAsk = true;
                return Discards(hand, seat == Bidder);
            }
            if (MustCutRule && MustCut == seat)
            {
                uint trumps = hand & SuitMask(Trump);
                if (trumps != 0) return trumps;
            }
            return Discards(hand, true);
        }

        /// <summary>
        /// The cards that may be played off-suit (the "No Jack discards" rule, as in Round.DiscardOptions): a hand of only Jacks may play any;
        /// a player who does not know the trump may not discard a Jack; one who does may discard a Jack of another suit when the hand holds a
        /// trump card, and the Jack of trump only once the trump is shown (then it is a cut).
        /// </summary>
        uint Discards(uint hand, bool knowsTrump)
        {
            if ((hand & ~JackMask) == 0) return hand;
            uint allowed = hand & ~JackMask;
            if (knowsTrump)
            {
                uint trumpCards = SuitMask(Trump);
                if ((hand & trumpCards) != 0) allowed |= hand & JackMask & ~trumpCards;
                if (Revealed) allowed |= hand & JackMask & trumpCards;
            }
            return allowed;
        }

        public void Ask(int seat)
        {
            Revealed = true;
            if (MustCutRule) MustCut = seat;
            if (Hidden >= 0) { H[Bidder] |= 1u << Hidden; Hidden = -1; }
        }

        /// <summary>The seat plays the card; when the trick is complete it is scored and the winner leads.</summary>
        public void Play(int seat, int card)
        {
            if (card == Hidden && seat == Bidder) { Revealed = true; Hidden = -1; }
            else H[seat] &= ~(1u << card);
            if (MustCut == seat) MustCut = -1;
            TSeat[Count] = seat; TCard[Count] = card; TLive[Count] = Revealed; Count++;
            if (Count < 4) { Turn = (seat + 1) & 3; return; }

            int led = SuitOf(TCard[0]);
            bool cut = false;
            if (Revealed) for (int i = 0; i < 4; i++) if (SuitOf(TCard[i]) == Trump && TLive[i]) { cut = true; break; }
            int winSuit = cut ? Trump : led;
            int best = -1, bi = 0, pts = 0;
            for (int i = 0; i < 4; i++)
            {
                int c = TCard[i];
                pts += PointsOf[RankOf(c)];
                if (SuitOf(c) == winSuit && (winSuit != Trump || TLive[i] || led == Trump) && RankOf(c) > best) { best = RankOf(c); bi = i; }
            }
            int winner = TSeat[bi];
            Pts[Team(winner)] += pts;
            Count = 0;
            TricksLeft--;
            Turn = winner;
        }

        public int WinningIndex()
        {
            int led = SuitOf(TCard[0]);
            bool cut = false;
            if (Revealed) for (int i = 0; i < Count; i++) if (SuitOf(TCard[i]) == Trump && TLive[i]) { cut = true; break; }
            int winSuit = cut ? Trump : led;
            int best = -1, bi = 0;
            for (int i = 0; i < Count; i++)
                if (SuitOf(TCard[i]) == winSuit && (winSuit != Trump || TLive[i] || led == Trump) && RankOf(TCard[i]) > best) { best = RankOf(TCard[i]); bi = i; }
            return bi;
        }

        public int TrickPoints()
        {
            int p = 0;
            for (int i = 0; i < Count; i++) p += PointsOf[RankOf(TCard[i])];
            return p;
        }
    }

    /// <summary>
    /// The Expert computer's card play: it imagines many ways the hidden cards could be dealt (using only what a player at the table can know:
    /// its own hand, the cards already played, who has shown a void, and for the others the unknown trump suit), plays each candidate move out
    /// to the end in every imagined deal, and takes the move that does best on average for its team. The last few tricks are solved exactly.
    /// </summary>
    public sealed class PlaySearch
    {
        public int Samples = 48;
        public int ExactTricks = 3;
        public double MaxMilliseconds = 250;

        readonly Round r;
        readonly int me;
        readonly Random rng;
        readonly CardMemory mem;
        readonly int bidderTeam;
        readonly int myTeam;
        readonly int target;
        readonly double wMade, wMissed;
        readonly bool single;

        public PlaySearch(Round round, int seat, Random random)
        {
            r = round;
            me = seat;
            rng = random;
            mem = new CardMemory(round, seat);
            bidderTeam = round.BidderTeam;
            myTeam = Seat.Team(seat);
            target = round.Target;
            single = round.Rules.IsSingle;
            wMade = single ? 1 : Scoring.ForMade(round.Contract, round.HighBid);
            wMissed = single ? 1 : Scoring.ForMissed(round.HighBid);
        }

        // ------------------------------------------------------------------------------------------------------------------------- results

        /// <summary>Utility for this player's team of a finished round, from the card points the bidding team took.</summary>
        double Utility(SimState s)
        {
            int bp = s.Pts[bidderTeam];
            double u = bp >= target ? wMade : -wMissed;
            u += 0.02 * (bp - target);
            return myTeam == bidderTeam ? u : -u;
        }

        // ------------------------------------------------------------------------------------------------------------------------ sampling

        /// <summary>One imagined deal consistent with everything this player has seen. Returns false if none could be built.</summary>
        bool TrySample(SimState s, List<int> unseen, int[] need, bool[,] isVoid, int bidderSeat, bool trumpKnownToMe, int trumpSuit, List<int> trumpCandidates)
        {
            // 1. which suit is trump, and which card of it lies face down (only when the trump is still hidden)
            int trump = trumpSuit;
            int hidden = -1;
            var pool = new List<int>(unseen);
            if (!trumpKnownToMe)
            {
                trump = trumpCandidates[rng.Next(trumpCandidates.Count)];
                var cand = pool.Where(c => SimState.SuitOf(c) == trump).ToList();
                hidden = cand[rng.Next(cand.Count)];
                pool.Remove(hidden);
            }

            // 2. deal the rest to the other three seats: respecting the number of cards each holds and the suits each has shown they lack
            for (int attempt = 0; attempt < 25; attempt++)
            {
                for (int i = pool.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (pool[i], pool[j]) = (pool[j], pool[i]); }
                var cap = (int[])need.Clone();
                var hands = new uint[4];
                bool ok = true;
                // the most constrained cards first: those whose suit most seats lack
                var order = pool.OrderByDescending(c => VoidCount(isVoid, SimState.SuitOf(c), cap)).ToList();
                foreach (int c in order)
                {
                    int suit = SimState.SuitOf(c);
                    int total = 0;
                    for (int q = 0; q < 4; q++) if (cap[q] > 0 && !isVoid[q, suit]) total += cap[q];
                    if (total == 0) { ok = false; break; }
                    int pick = rng.Next(total);
                    for (int q = 0; q < 4; q++)
                    {
                        if (cap[q] <= 0 || isVoid[q, suit]) continue;
                        if (pick < cap[q]) { hands[q] |= 1u << c; cap[q]--; break; }
                        pick -= cap[q];
                    }
                }
                if (!ok) continue;
                for (int q = 0; q < 4; q++) if (q != me) s.H[q] = hands[q];
                s.Hidden = hidden;
                s.Trump = trump;
                return true;
            }
            return false;
        }

        static int VoidCount(bool[,] isVoid, int suit, int[] cap)
        {
            int n = 0;
            for (int q = 0; q < 4; q++) if (cap[q] > 0 && isVoid[q, suit]) n++;
            return n;
        }

        // ------------------------------------------------------------------------------------------------------------------------ the search

        /// <summary>The best card from <paramref name="legal"/>, or (when <paramref name="includeAsk"/>) null if asking for the trump scores better.</summary>
        public Card? Best(IReadOnlyList<Card> legal, bool includeAsk)
        {
            if (!includeAsk && legal.Count == 1) return legal[0];

            // ---- what this player knows
            bool trumpKnown = r.TrumpRevealed || me == r.HighBidder;
            var unseen = mem.Unseen.Select(c => (int)c.Suit * 8 + (int)c.Rank).ToList();
            var need = new int[4];
            int tricksDone = r.TricksPlayed;
            var cur = r.CurrentTrick;
            for (int q = 0; q < 4; q++)
            {
                if (q == me) continue;
                bool played = cur.Any(p => p.Seat == q);
                need[q] = Round.TotalTricks - tricksDone - (played ? 1 : 0);
            }
            // the bidder's face-down card is not in its hand
            bool hiddenExists = !r.TrumpRevealed;
            if (hiddenExists && r.HighBidder != me) need[r.HighBidder] -= 1;
            var isVoid = new bool[4, 4];
            for (int q = 0; q < 4; q++) for (int su = 0; su < 4; su++) isVoid[q, su] = q != me && mem.IsVoid(q, (Suit)su);

            // ---- which suit could the hidden trump be: not one the bidder has been seen to lack, nor one it led while the trump was hidden
            List<int> candidates = null;
            if (!trumpKnown)
            {
                var banned = new HashSet<int>();
                var log = r.PlayedLog;
                for (int i = 0; i < log.Count; i += 4) if (log[i].Seat == r.HighBidder) banned.Add((int)log[i].Card.Suit);
                if (cur.Count > 0 && cur[0].Seat == r.HighBidder) banned.Add((int)cur[0].Card.Suit);
                candidates = new List<int>();
                for (int su = 0; su < 4; su++)
                {
                    if (isVoid[r.HighBidder, su] || banned.Contains(su)) continue;
                    if (unseen.Any(c => SimState.SuitOf(c) == su)) candidates.Add(su);
                }
                if (candidates.Count == 0)
                    for (int su = 0; su < 4; su++) if (!isVoid[r.HighBidder, su] && unseen.Any(c => SimState.SuitOf(c) == su)) candidates.Add(su);
                if (candidates.Count == 0) candidates.Add(unseen.Count > 0 ? SimState.SuitOf(unseen[0]) : 0);
            }

            // ---- the actions to compare
            var actions = new List<int>();   // card index, or -1 for asking
            foreach (var c in legal) actions.Add((int)c.Suit * 8 + (int)c.Rank);
            if (includeAsk) actions.Add(-1);
            var sum = new double[actions.Count];
            int worlds = 0;

            var world = new SimState();
            var work = new SimState();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int w = 0; w < Samples; w++)
            {
                if (w >= 8 && watch.Elapsed.TotalMilliseconds > MaxMilliseconds) break;
                BuildBase(world, trumpKnown);
                if (!TrySample(world, unseen, need, isVoid, r.HighBidder, trumpKnown, world.Trump, candidates)) continue;
                worlds++;
                for (int a = 0; a < actions.Count; a++)
                {
                    work.CopyFrom(world);
                    sum[a] += ValueOf(work, actions[a]);
                }
            }
            if (worlds == 0) return legal[0];

            int best = 0;
            for (int a = 1; a < actions.Count; a++)
            {
                if (sum[a] > sum[best] + 1e-9) best = a;
                else if (Math.Abs(sum[a] - sum[best]) <= 1e-9 && actions[a] >= 0 && actions[best] >= 0 && SimState.RankOf(actions[a]) < SimState.RankOf(actions[best])) best = a;
            }
            return actions[best] < 0 ? (Card?)null : legal[best];
        }

        /// <summary>The public part of the position and this player's own hand; the others' hands are filled in by the sampler.</summary>
        void BuildBase(SimState s, bool trumpKnown)
        {
            s.Hidden = -1;
            s.Bidder = r.HighBidder;
            s.Revealed = r.TrumpRevealed;
            s.MustCut = -1;
            s.MustCutRule = r.Rules.MustCutAfterAsk;
            s.Pts[0] = r.Points[0];
            s.Pts[1] = r.Points[1];
            s.TricksLeft = Round.TotalTricks - r.TricksPlayed;
            s.Count = 0;
            var cur = r.CurrentTrick;
            for (int i = 0; i < cur.Count; i++) { s.TSeat[i] = cur[i].Seat; s.TCard[i] = (int)cur[i].Card.Suit * 8 + (int)cur[i].Card.Rank; s.TLive[i] = cur[i].Live; s.Count++; }
            s.Turn = me;
            for (int q = 0; q < 4; q++) s.H[q] = 0;
            foreach (var c in r.VisibleHand(me)) s.H[me] |= 1u << ((int)c.Suit * 8 + (int)c.Rank);
            if (trumpKnown)
            {
                s.Trump = (int)r.Trump;
                // a bidder who knows it still holds its face-down card, if it has not been shown
                if (me == r.HighBidder && r.HiddenTrumpCard.HasValue && !r.TrumpRevealed)
                    s.Hidden = (int)r.HiddenTrumpCard.Value.Suit * 8 + (int)r.HiddenTrumpCard.Value.Rank;
            }
        }

        // -------------------------------------------------------------------------------------------------------------------------- values

        double ValueOf(SimState s, int action)
        {
            if (action >= 0)
            {
                s.Play(me, action);
                return Continue(s, 0);
            }
            // asking: the trump is shown, and then this player chooses the best card it may play
            s.Ask(me);
            uint legal = s.Legal(me, out _);
            double best = double.NegativeInfinity;
            var tmp = new SimState();
            for (int c = 0; c < 32; c++)
            {
                if ((legal & (1u << c)) == 0) continue;
                tmp.CopyFrom(s);
                tmp.Play(me, c);
                best = Math.Max(best, Continue(tmp, 0));
            }
            return best;
        }

        double Continue(SimState s, int depth)
        {
            if (s.TricksLeft <= ExactTricks) return Solve(s, double.NegativeInfinity, double.PositiveInfinity);
            Rollout(s);
            return Utility(s);
        }

        // ------------------------------------------------------------------------------------------------------------ the exact end game

        SimState[] frames = new SimState[40];

        double Solve(SimState s, double alpha, double beta) => Solve(s, alpha, beta, 0);

        double Solve(SimState s, double alpha, double beta, int depth)
        {
            if (s.TricksLeft <= 0) return Utility(s);
            int seat = s.Turn;
            bool maximise = SimState.Team(seat) == myTeam;
            uint legal = s.Legal(seat, out bool canAsk);
            if (frames[depth] == null) frames[depth] = new SimState();
            var child = frames[depth];
            double best = maximise ? double.NegativeInfinity : double.PositiveInfinity;
            for (int c = -1; c < 32; c++)
            {
                if (c < 0) { if (!canAsk) continue; }
                else if ((legal & (1u << c)) == 0) continue;
                child.CopyFrom(s);
                double v;
                if (c < 0) { child.Ask(seat); v = SolveAfterAsk(child, alpha, beta, depth + 1, seat); }
                else { child.Play(seat, c); v = Solve(child, alpha, beta, depth + 1); }
                if (maximise) { if (v > best) best = v; if (best > alpha) alpha = best; }
                else { if (v < best) best = v; if (best < beta) beta = best; }
                if (alpha >= beta) break;
            }
            return best;
        }

        /// <summary>After an ask the same seat plays on, now with the trump shown.</summary>
        double SolveAfterAsk(SimState s, double alpha, double beta, int depth, int seat)
        {
            bool maximise = SimState.Team(seat) == myTeam;
            uint legal = s.Legal(seat, out _);
            if (frames[depth] == null) frames[depth] = new SimState();
            var child = frames[depth];
            double best = maximise ? double.NegativeInfinity : double.PositiveInfinity;
            for (int c = 0; c < 32; c++)
            {
                if ((legal & (1u << c)) == 0) continue;
                child.CopyFrom(s);
                child.Play(seat, c);
                double v = Solve(child, alpha, beta, depth + 1);
                if (maximise) { if (v > best) best = v; if (best > alpha) alpha = best; }
                else { if (v < best) best = v; if (best < beta) beta = best; }
                if (alpha >= beta) break;
            }
            return best;
        }

        // ------------------------------------------------------------------------------------------------------------------------- rollouts

        void Rollout(SimState s)
        {
            int guard = 0;
            while (s.TricksLeft > 0 && guard++ < 80)
            {
                int seat = s.Turn;
                uint legal = s.Legal(seat, out bool canAsk);
                int card = Policy(s, seat, legal, canAsk);
                if (card < 0)
                {
                    s.Ask(seat);
                    legal = s.Legal(seat, out _);
                    card = Policy(s, seat, legal, false);
                }
                s.Play(seat, card);
            }
        }

        /// <summary>A quick, sensible way to play every seat in an imagined round (it knows only its own hand, the table and what is shown). -1 asks for the trump.</summary>
        static int Policy(SimState s, int seat, uint legal, bool canAsk)
        {
            bool knowsTrump = s.Revealed || seat == s.Bidder;
            uint noTrump = knowsTrump ? legal & ~SimState.SuitMask(s.Trump) : legal;
            if (s.Count == 0)
            {
                // the bidder with the trump shown draws the opponents' trumps with its top trump
                uint trumpsMine = s.H[seat] & SimState.SuitMask(s.Trump);
                if (s.Revealed && seat == s.Bidder && Bits(trumpsMine) >= 2)
                {
                    uint theirs = (s.H[0] | s.H[1] | s.H[2] | s.H[3]) & ~s.H[seat] & SimState.SuitMask(s.Trump);
                    int topMine = HighestStrength(trumpsMine);
                    if (theirs != 0 && (theirs & Above(topMine)) == 0 && (legal & (1u << topMine)) != 0) return topMine;
                }
                uint pool = noTrump != 0 ? noTrump : legal;
                // cards that nothing left can beat first (the most valuable one), otherwise the cheapest card
                uint others = (s.H[0] | s.H[1] | s.H[2] | s.H[3]) & ~s.H[seat];
                if (s.Hidden >= 0 && seat != s.Bidder) others |= 1u << s.Hidden;
                uint masters = 0;
                for (int c = 0; c < 32; c++)
                    if ((pool & (1u << c)) != 0 && (others & Above(c)) == 0) masters |= 1u << c;
                if (masters != 0) return MostValuable(masters);
                return Cheapest(pool);
            }
            int wi = s.WinningIndex();
            int winnerSeat = s.TSeat[wi];
            int winCard = s.TCard[wi];
            if (SimState.Team(winnerSeat) == SimState.Team(seat))
                return MostPoints(legal);
            if (canAsk && s.TrickPoints() >= 2) return -1;
            // the cheapest card that takes the trick
            int bestWin = -1;
            for (int c = 0; c < 32; c++)
            {
                if ((legal & (1u << c)) == 0) continue;
                if (Beats(s, c, winCard) && (bestWin < 0 || Order(s, c) < Order(s, bestWin))) bestWin = c;
            }
            if (bestWin >= 0) return bestWin;
            uint dump = noTrump != 0 ? noTrump : legal;
            return Cheapest(dump);
        }

        static readonly uint[] AboveTable = BuildAbove();

        static uint[] BuildAbove()
        {
            var a = new uint[32];
            for (int c = 0; c < 32; c++)
            {
                int suit = c >> 3, rank = c & 7;
                for (int k = rank + 1; k < 8; k++) a[c] |= 1u << (suit * 8 + k);
            }
            return a;
        }

        /// <summary>The cards of the same suit that rank higher than this one.</summary>
        static uint Above(int c) => AboveTable[c];

        static int Bits(uint x) { int n = 0; while (x != 0) { x &= x - 1; n++; } return n; }

        static int MostValuable(uint set)
        {
            int best = -1, bp = -1, br = -1;
            for (int c = 0; c < 32; c++)
            {
                if ((set & (1u << c)) == 0) continue;
                int p = SimState.PointsOf[SimState.RankOf(c)], rk = SimState.RankOf(c);
                if (p > bp || (p == bp && rk > br)) { bp = p; br = rk; best = c; }
            }
            return best;
        }

        static int Order(SimState s, int c) => (s.Revealed && SimState.SuitOf(c) == s.Trump ? 100 : 0) + SimState.RankOf(c);

        static bool Beats(SimState s, int c, int winCard)
        {
            int cs = SimState.SuitOf(c), ws = SimState.SuitOf(winCard);
            if (cs == ws) return SimState.RankOf(c) > SimState.RankOf(winCard);
            return s.Revealed && cs == s.Trump;
        }

        static int HighestStrength(uint set)
        {
            int best = -1, br = -1;
            for (int c = 0; c < 32; c++) if ((set & (1u << c)) != 0 && SimState.RankOf(c) > br) { br = SimState.RankOf(c); best = c; }
            return best;
        }

        static int MostPoints(uint set)
        {
            int best = -1, bp = -1, br = 99;
            for (int c = 0; c < 32; c++)
            {
                if ((set & (1u << c)) == 0) continue;
                int p = SimState.PointsOf[SimState.RankOf(c)], rk = SimState.RankOf(c);
                if (p > bp || (p == bp && rk < br)) { bp = p; br = rk; best = c; }
            }
            return best;
        }

        static int Cheapest(uint set)
        {
            int best = -1, bp = 99, br = 99;
            for (int c = 0; c < 32; c++)
            {
                if ((set & (1u << c)) == 0) continue;
                int p = SimState.PointsOf[SimState.RankOf(c)], rk = SimState.RankOf(c);
                if (p < bp || (p == bp && rk < br)) { bp = p; br = rk; best = c; }
            }
            return best;
        }
    }
}
