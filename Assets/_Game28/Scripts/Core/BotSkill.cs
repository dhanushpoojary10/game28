using System;

namespace Game28.Core
{
    public enum BotLevel { Beginner = 0, Intermediate = 1, Expert = 2 }

    /// <summary>How a computer player chooses its Stage 1 bid.</summary>
    public enum BidStyle
    {
        /// <summary>Counts the Jacks and card points in its four cards, as a careful newcomer would. Ignores what the others' bids show.</summary>
        Points,
        /// <summary>The fitted model in <see cref="BidStrategy"/>: expected team points, the chance of making each bid, the scoring table.</summary>
        Model,
    }

    /// <summary>How a computer player chooses its cards.</summary>
    public enum PlayStyle
    {
        /// <summary>Only what is on the table right now: the open trick and its own hand.</summary>
        Visible,
        /// <summary>Also remembers every card already played, so it knows which of its cards are the highest left in their suit.</summary>
        Memory,
        /// <summary>The game plan of <see cref="Plan"/>, and also uses who has shown they are out of a suit.</summary>
        Inference,
        /// <summary>
        /// A game plan (<see cref="PlayPlan"/>): every legal card is scored by the points the team is likely to win or lose with it and by what it is
        /// worth later, from the cards still unseen. Voids are not used.
        /// </summary>
        Plan,
        /// <summary>Imagines many ways the hidden cards could be dealt and plays each candidate move out to the end (<see cref="PlaySearch"/>).</summary>
        Search,
    }

    /// <summary>
    /// What makes one difficulty level different from another. Every level obeys the same rules and sees only what a person at the table
    /// sees; the levels differ in how well they use it. Each part is independent, so tuning one does not move the others.
    /// </summary>
    [Serializable]
    public sealed class BotProfile
    {
        public BotLevel Level = BotLevel.Intermediate;
        public BidStyle Bid = BidStyle.Model;
        public PlayStyle Play = PlayStyle.Plan;

        /// <summary>The numbers behind <see cref="BidStyle.Model"/>.</summary>
        public BidTuning Bidding = BidTuning.Default();

        // ---- BidStyle.Points: bids the lowest legal bid when the four cards look good enough ----------------------------------------------
        /// <summary>Jacks that make a hand worth a bid by themselves.</summary>
        public int PointsJacks = 2;
        /// <summary>A single Jack is enough with this many card points in the four cards.</summary>
        public int PointsWithJack = 4;
        /// <summary>With no Jack at all, a hand needs this many card points (never reached in practice: the Nine, Ace and Ten are 4 in all).</summary>
        public int PointsAlone = 99;
        /// <summary>A newcomer does not push the bidding past this.</summary>
        public int PointsMaxBid = 16;

        // ---- Stage 2 ----------------------------------------------------------------------------------------------------------------------
        /// <summary>Card points (of the eight) an overcall of the lowest amount needs; each step higher needs one more.</summary>
        public int OvercallPoints = 11;
        /// <summary>Overcall only with a suit of at least this length headed by the Jack or the Nine.</summary>
        public int OvercallSuitLength = 4;
        /// <summary>Thani needs at least this many sure tricks (8 means a hand that wins every trick on top cards alone).</summary>
        public int ThaniSureTricks = 7;

        // ---- asking for the hidden trump ----------------------------------------------------------------------------------------------------
        /// <summary>The trick has to be worth at least this many points before an opponent winning it makes this bot ask.</summary>
        public int AskWorth = 1;

        // ---- PlayStyle.Search ---------------------------------------------------------------------------------------------------------------
        /// <summary>How many imagined deals each decision is averaged over.</summary>
        public int SearchSamples = 120;
        /// <summary>The last this many tricks are solved exactly.</summary>
        public int SearchExactTricks = 3;

        public static BotProfile For(BotLevel level)
        {
            switch (level)
            {
                case BotLevel.Beginner:
                    return new BotProfile
                    {
                        Level = BotLevel.Beginner,
                        Bid = BidStyle.Points,
                        Play = PlayStyle.Visible,
                        OvercallPoints = 14,
                        ThaniSureTricks = 8,
                    };
                case BotLevel.Expert:
                    return new BotProfile { Level = BotLevel.Expert, Bid = BidStyle.Model, Play = PlayStyle.Search };
                default:
                    return new BotProfile { Level = BotLevel.Intermediate, Bid = BidStyle.Model, Play = PlayStyle.Plan };
            }
        }

        /// <summary>
        /// A computer partner never plays below Intermediate, so a person facing the table is not left with a partner as weak as a beginner's
        /// opponents are meant to be. Opponents play the chosen level.
        /// </summary>
        public static BotLevel PartnerLevel(BotLevel chosen) => chosen < BotLevel.Intermediate ? BotLevel.Intermediate : chosen;
    }
}
