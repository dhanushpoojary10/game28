using System;
using System.Collections.Generic;
using System.Linq;

namespace Game28.Core
{
    /// <summary>
    /// The numbers behind the computer's Stage 1 bidding. They are not guesses: every default was fitted on simulated deals played out with the
    /// game's own rules and card-play logic (see Docs/bidding-ai.md), and can be refitted the same way if the rules or the play logic change.
    /// </summary>
    [Serializable]
    public sealed class BidTuning
    {
        // ---- a bidder's own four cards ---------------------------------------------------------------------------------------------------
        // Expected card points these cards add to the bidding team's total when their owner is the bidder. The Jack is the only card that wins
        // its suit outright, so it carries almost everything. A Nine is worth nothing alone (the Jack beats it) but is the second-best trump.
        // The bidder also chooses the trump, so each card in the trump suit adds control.
        public double WJack = 1.985, WNine = -0.031, WAce = 0.189, WTen = 0.102;
        public double WTrumpLen = 0.831, WJackInTrump = 0.237, WNineInTrump = 0.927;

        // ---- a partner's or an opponent's four cards ----------------------------------------------------------------------------------------
        // The bidder's trump is not known yet, so only what the cards are worth in any suit counts. A Jack is worth the same to the bidder's
        // team in a partner's hand as in its own; in an opponent's hand it is worth the same to the other side.
        public double SJack = 2.057, SNine = 0.318, SAce = 0.108, STen = 0.026;

        /// <summary>The average value of a random hand as a bidder, and as a supporter, so each is judged against an ordinary hand.</summary>
        public double BidderMean = 3.167, SupportMean = 1.255;

        // ---- the team's points -------------------------------------------------------------------------------------------------------------
        /// <summary>Average card points (of 28) the bidding team takes with ordinary hands all round.</summary>
        public double TeamMean = 14.32;
        /// <summary>How far the team's points spread around their expected value (standard deviation) when the other hands are not known.</summary>
        public double Sigma = 4.8;

        // ---- what a seat's bidding says about its hand (in hand-value points) --------------------------------------------------------------
        /// <summary>A seat that bid one step over the minimum holds a hand this much better than ordinary (about a Jack and a half), plus this much for every further step.</summary>
        public double BidShift = 2.15, BidShiftPerStep = 1.4;
        /// <summary>A seat that could have bid and passed holds a hand this much worse than ordinary, less this much for every step the bid had climbed. A pass says little.</summary>
        public double PassShift = 0.3, PassShiftPerStep = 0.0;
        /// <summary>The share of a bidding signal that applies to a hand's value as a supporter rather than as a bidder (it is mostly Jacks, which count for both).</summary>
        public double SupportShare = 0.85;

        // ---- decisions ----------------------------------------------------------------------------------------------------------------------
        /// <summary>
        /// How much less than break-even the chance of making a bid may be before the bot stops bidding it. A bid breaks even at the chance where
        /// its expected game points are zero (two in three for 14 to 19, three in five from 20). Zero bids only when that is expected to pay;
        /// larger values are bolder. Playing purely for expected points the bot would hardly ever bid at all (a missed bid costs the bidders more
        /// than a made one earns them, so it pays to let somebody else take the contract), which makes for no auction. This is the dial.
        /// </summary>
        public double Leniency = 0.07;
        /// <summary>
        /// Over its own partner's bid a seat may only pass or jump to 20 or more. It jumps only when that is worth at least this many expected
        /// game points more than leaving its partner's contract alone.
        /// </summary>
        public double PartnerEdge = 0.15;
        /// <summary>
        /// A seat that has decided to bid asks for what it is confident of rather than the bare minimum: the highest bid it expects to make with
        /// at least this chance, within <see cref="MaxStretch"/> steps of the lowest legal bid and never above <see cref="StretchCeiling"/>. A hand
        /// that is only just worth a bid still bids the minimum. Above 1 turns this off.
        /// </summary>
        public double Comfort = 0.75;
        public int MaxStretch = 4, StretchCeiling = 21;

        public static BidTuning Default() => new BidTuning();
    }

    /// <summary>What the strategy worked out, for tests and for explaining a decision.</summary>
    public readonly struct BidAssessment
    {
        /// <summary>0 to pass, otherwise the bid.</summary>
        public readonly int Bid;
        /// <summary>Expected card points for this seat's team if it were the bidder.</summary>
        public readonly double ExpectedPoints;
        /// <summary>Chance the team makes the best bid (or the lowest legal bid when none is worth it).</summary>
        public readonly double MakeChance;
        /// <summary>Expected game points of the best bid, and of passing.</summary>
        public readonly double BidValue, PassValue;

        public BidAssessment(int bid, double expectedPoints, double makeChance, double bidValue, double passValue)
        {
            Bid = bid;
            ExpectedPoints = expectedPoints;
            MakeChance = makeChance;
            BidValue = bidValue;
            PassValue = passValue;
        }
    }

    /// <summary>
    /// Stage 1 bidding for the computer players. It estimates how many card points its team will take (from its own four cards, and from what
    /// the others' bids say about theirs), turns that into the chance of making each bid, and then picks the action with the best expected game
    /// points under the real scoring table. It uses no dice: the same situation always gives the same answer.
    /// </summary>
    public static class BidStrategy
    {
        /// <summary>The bid to make (0 to pass) for the seat to act. Always a legal action for that seat.</summary>
        public static int Choose(Round round, int seat, BidTuning t = null) => Assess(round, seat, t).Bid;

        /// <summary>
        /// A newcomer's bid: the lowest legal bid when the four cards hold the Jacks or points it asks for, never over its own partner, never
        /// high. It does not read the table. See <see cref="BotProfile"/> (the Points* dials).
        /// </summary>
        public static int ChoosePoints(Round round, int seat, BotProfile p)
        {
            if (!round.CanBid(seat)) return 0;
            int min = round.MinimumBidFor(seat);
            if (!round.CanPass(seat)) return min; // the opener must bid
            if (round.PartnerHoldsBid(seat) || min > p.PointsMaxBid) return 0;
            var four = round.FirstFour(seat);
            int jacks = 0, pts = 0;
            foreach (var c in four) { if (c.Rank == Rank.Jack) jacks++; pts += c.Points; }
            bool good = jacks >= p.PointsJacks || (jacks >= 1 && pts >= p.PointsWithJack) || pts >= p.PointsAlone;
            return good ? min : 0;
        }

        public static BidAssessment Assess(Round round, int seat, BidTuning t = null)
        {
            t = t ?? BidTuning.Default();
            if (!round.CanBid(seat)) return new BidAssessment(0, 0, 0, 0, 0); // a partner with no room to raise passes

            var four = round.FirstFour(seat);
            int min = round.MinimumBidFor(seat);
            bool single = round.Rules.IsSingle;
            bool mustBid = !round.CanPass(seat);

            double myBidder = BidderValue(four, t), mySupport = SupportValue(four, t);
            ReadTable(round, seat, four, t, out var asBidder, out var asSupport);
            int partner = Seat.Partner(seat), left = (seat + 1) & 3, right = (seat + 3) & 3;
            double c = t.TeamMean - t.BidderMean + t.SupportMean;   // so an ordinary hand all round gives the average team total

            // if this seat becomes the bidder: its own hand, its partner's, and the two opponents'
            double mu = c + myBidder + asSupport[partner] - asSupport[left] - asSupport[right];

            // what passing leaves behind
            double passValue = 0;
            if (round.HighBidder >= 0)
            {
                int holder = round.HighBidder, b = round.HighBid;
                if (holder == partner)
                {
                    // the partner keeps the contract: the team's points are the partner's hand (as bidder) plus this one
                    double muP = c + asBidder[partner] + mySupport - asSupport[left] - asSupport[right];
                    passValue = Value(MakeChance(muP, b, t), b, single);
                }
                else
                {
                    // an opponent keeps the contract; it makes it with the chance its team's points reach the bid
                    int theirPartner = Seat.Partner(holder);
                    double muO = c + asBidder[holder] + asSupport[theirPartner] - mySupport - asSupport[partner];
                    passValue = -Value(MakeChance(muO, b, t), b, single);
                }
            }

            // the lowest legal bid is the safest, so it is the one to judge; a bid is made when the chance of making it is close enough to
            // break-even to be worth the contract
            double chance = MakeChance(mu, min, t);
            double value = Value(chance, min, single);
            bool justified = chance >= BreakEven(min, single) - t.Leniency;
            if (justified && round.HighBidder >= 0 && Seat.Partner(round.HighBidder) == seat)
                justified = value > passValue + t.PartnerEdge; // never take the contract off a partner without a clear gain
            if (!mustBid && !justified) return new BidAssessment(0, mu, chance, value, passValue);

            // ask for what the hand can be trusted with: the highest bid still comfortably likely to be made
            int bid = min;
            for (int next = min + 1; next <= min + t.MaxStretch && next <= t.StretchCeiling && next <= Round.MaxBid; next++)
            {
                if (MakeChance(mu, next, t) < t.Comfort) break;
                bid = next;
            }
            if (bid != min) { chance = MakeChance(mu, bid, t); value = Value(chance, bid, single); }
            return new BidAssessment(bid, mu, chance, value, passValue);
        }

        /// <summary>The chance of making a bid at which its expected game points are zero: missing costs more than making pays.</summary>
        public static double BreakEven(int bid, bool single) =>
            single ? 0.5 : Scoring.ForMissed(bid) / (double)(Scoring.ForMade(bid) + Scoring.ForMissed(bid));

        // ------------------------------------------------------------------------------------------------------------------ hand values

        /// <summary>
        /// What four cards are worth to a bidder who holds them, in card points of the team's final total. The trump is the suit the bot would
        /// choose from these cards (<see cref="SimpleBot.BestSuit"/>), so the estimate is for the trump it would really lay down.
        /// </summary>
        public static double BidderValue(IReadOnlyList<Card> four, BidTuning t)
        {
            var trump = SimpleBot.BestSuit(four);
            double v = 0;
            int trumpLen = 0;
            bool jackInTrump = false, nineInTrump = false;
            foreach (var c in four)
            {
                switch (c.Rank)
                {
                    case Rank.Jack: v += t.WJack; break;
                    case Rank.Nine: v += t.WNine; break;
                    case Rank.Ace: v += t.WAce; break;
                    case Rank.Ten: v += t.WTen; break;
                }
                if (c.Suit != trump) continue;
                trumpLen++;
                if (c.Rank == Rank.Jack) jackInTrump = true;
                if (c.Rank == Rank.Nine) nineInTrump = true;
            }
            return v + t.WTrumpLen * trumpLen + (jackInTrump ? t.WJackInTrump : 0) + (nineInTrump ? t.WNineInTrump : 0);
        }

        /// <summary>What four cards are worth to the team that holds them when somebody else is the bidder: what they are worth in any suit.</summary>
        public static double SupportValue(IReadOnlyList<Card> four, BidTuning t)
        {
            double v = 0;
            foreach (var c in four)
            {
                switch (c.Rank)
                {
                    case Rank.Jack: v += t.SJack; break;
                    case Rank.Nine: v += t.SNine; break;
                    case Rank.Ace: v += t.SAce; break;
                    case Rank.Ten: v += t.STen; break;
                }
            }
            return v;
        }

        /// <summary>Chance a team reaches <paramref name="bid"/> card points, taking its points as a bell curve around the expectation.</summary>
        public static double MakeChance(double expected, int bid, BidTuning t) => 1.0 - Phi((bid - 0.5 - expected) / t.Sigma);

        /// <summary>Expected game points for the bidding team of holding this bid: what it earns when made against what its opponents earn when missed.</summary>
        public static double Value(double chance, int bid, bool single) =>
            single ? 2 * chance - 1 : chance * Scoring.ForMade(bid) - (1 - chance) * Scoring.ForMissed(bid);

        // ------------------------------------------------------------------------------------------------------------ reading the table

        /// <summary>
        /// What every other seat's hand is probably worth, as a bidder and as a supporter (this seat's own slot is unused). Before anyone has
        /// spoken it is what is left in the pack: a Jack this seat holds is a Jack the others do not. Each bid, and each pass a seat was free
        /// to avoid, then moves its estimate.
        /// </summary>
        static void ReadTable(Round round, int seat, IReadOnlyList<Card> four, BidTuning t, out double[] asBidder, out double[] asSupport)
        {
            // an unseen hand holds (4 - n) / 7 of a rank's cards when this seat holds n of them, against 4 / 8 for a random hand
            double bidderPrior = t.BidderMean + t.WJack * Spread(four, Rank.Jack) + t.WNine * Spread(four, Rank.Nine) + t.WAce * Spread(four, Rank.Ace) + t.WTen * Spread(four, Rank.Ten);
            double supportPrior = t.SupportMean + t.SJack * Spread(four, Rank.Jack) + t.SNine * Spread(four, Rank.Nine) + t.SAce * Spread(four, Rank.Ace) + t.STen * Spread(four, Rank.Ten);
            asBidder = new double[Seat.Count];
            asSupport = new double[Seat.Count];
            for (int x = 0; x < Seat.Count; x++)
            {
                if (x == seat) continue;
                double shift = Signal(round, x, t);
                asBidder[x] = bidderPrior + shift;
                asSupport[x] = supportPrior + shift * t.SupportShare;
            }
        }

        static double Spread(IReadOnlyList<Card> four, Rank rank)
        {
            int held = 0;
            foreach (var c in four) if (c.Rank == rank) held++;
            return (4 - held) / 7.0 - 0.5;
        }

        /// <summary>What a seat's bidding so far says about its four cards: better than ordinary if it bid, worse if it passed when it could have bid.</summary>
        static double Signal(Round round, int seat, BidTuning t)
        {
            int topBid = 0;
            int lastFreePassLevel = -1;
            foreach (var e in round.BidLog)
            {
                if (e.Seat != seat) continue;
                if (e.Amount > 0)
                {
                    if (!e.Forced && e.Amount > topBid) topBid = e.Amount;
                }
                else if (e.Free) lastFreePassLevel = e.Level;
            }
            if (topBid > 0) return t.BidShift + t.BidShiftPerStep * Math.Max(0, topBid - round.Rules.MinBid - 1);
            if (lastFreePassLevel >= 0) return -(t.PassShift - t.PassShiftPerStep * (lastFreePassLevel - round.Rules.MinBid));
            return 0;
        }

        // ------------------------------------------------------------------------------------------------------------------ the bell curve

        /// <summary>The standard normal distribution function.</summary>
        public static double Phi(double z)
        {
            // Abramowitz and Stegun 7.1.26: good to about 1e-7, which is far finer than anything here needs
            double x = Math.Abs(z) / Math.Sqrt(2.0);
            double u = 1.0 / (1.0 + 0.3275911 * x);
            double y = 1.0 - (((((1.061405429 * u - 1.453152027) * u) + 1.421413741) * u - 0.284496736) * u + 0.254829592) * u * Math.Exp(-x * x);
            return 0.5 * (1.0 + (z >= 0 ? y : -y));
        }
    }
}
