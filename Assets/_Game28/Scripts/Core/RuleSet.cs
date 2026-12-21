using System;

namespace Game28.Core
{
    /// <summary>
    /// The house rules a table plays by. Players pick a preset, change anything, and save it under their own name.
    /// </summary>
    /// <summary>How long a game lasts. Multi Round is the match to 15 game points; Single Round is one deal that ends in a win or a loss, with no game points.</summary>
    public enum MatchMode
    {
        Multi,
        Single
    }

    [Serializable]
    public sealed class RuleSet
    {
        public int MinBid = 14;
        /// <summary>After asking for the trump, a player holding a trump must play one.</summary>
        public bool MustCutAfterAsk = true;
        /// <summary>Single Round or Multi Round. Not part of a rule preset (see <see cref="SameAs"/>): it is chosen when a game starts.</summary>
        public MatchMode Mode = MatchMode.Multi;
        public bool IsSingle => Mode == MatchMode.Single;
        /// <summary>The house match target. It is fixed at 15 for now (the rules document), so the settings screen does not offer others.</summary>
        public const int HouseGameTo = 15;

        /// <summary>Game points needed to win the match.</summary>
        public int GameTo = HouseGameTo;

        public RuleSet Clone() => (RuleSet)MemberwiseClone();

        public bool SameAs(RuleSet other) =>
            other != null && MinBid == other.MinBid && MustCutAfterAsk == other.MustCutAfterAsk
            && GameTo == other.GameTo;

        public static RuleSet Standard() => new RuleSet();

        public static RuleSet Relaxed() => new RuleSet
        {
            MinBid = 15,
            MustCutAfterAsk = false,
            GameTo = HouseGameTo
        };
    }
}
