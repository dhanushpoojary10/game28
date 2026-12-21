using Game28.Core;
using UnityEngine;

namespace Game28.Game
{
    /// <summary>
    /// The game length chosen on this phone: Single Round (one deal, a win or a loss, no game points) or Multi Round (the match to 15 game
    /// points). It is remembered between launches and is not part of a rules preset.
    /// </summary>
    public static class GameMode
    {
        const string Key = "g28.single";

        public static bool Single
        {
            get => PlayerPrefs.GetInt(Key, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(Key, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>The house rules for the next game, with the chosen game length.</summary>
        public static RuleSet Apply()
        {
            var rules = PresetStore.Current.Clone();
            rules.Mode = Single ? MatchMode.Single : MatchMode.Multi;
            return rules;
        }

        public static string Name(bool single) => single ? "Single Round" : "Multi Round";
    }
}
