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
        /// <summary>The lowest Stage 1 bid. Fixed at 14 (the rules document); it is no longer offered in House rules.</summary>
        public int MinBid = 14;
        /// <summary>The lowest Stage 2 overcall a table allows: 22, 23 or 24. The overcall must still beat the Stage 1 bid.</summary>
        public int MinOvercall = DefaultMinOvercall;
        public const int DefaultMinOvercall = 22, MaxMinOvercall = 24;
        /// <summary>After asking for the trump, a player holding a trump must play one. Always true in the app (no longer offered in House rules); the engine and its tests still support false.</summary>
        public bool MustCutAfterAsk = true;
        /// <summary>Single Round or Multi Round. Not part of a rule preset (see <see cref="SameAs"/>): it is chosen when a game starts.</summary>
        public MatchMode Mode = MatchMode.Multi;
        public bool IsSingle => Mode == MatchMode.Single;
        /// <summary>The house match target. It is fixed at 15 for now (the rules document), so the settings screen does not offer others.</summary>
        public const int HouseGameTo = 15;

        /// <summary>Game points needed to win the match.</summary>
        public int GameTo = HouseGameTo;

        public RuleSet Clone() => (RuleSet)MemberwiseClone();

        /// <summary>The Stage 2 minimum as the engine uses it: 22, 23 or 24, whatever an older save or a message carried.</summary>
        public int OvercallFloor => Math.Min(MaxMinOvercall, Math.Max(DefaultMinOvercall, MinOvercall));

        public bool SameAs(RuleSet other) =>
            other != null && MinBid == other.MinBid && MinOvercall == other.MinOvercall && MustCutAfterAsk == other.MustCutAfterAsk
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
