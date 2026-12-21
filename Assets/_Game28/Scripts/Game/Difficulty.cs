using Game28.Core;
using UnityEngine;

namespace Game28.Game
{
    /// <summary>
    /// The computer level chosen on this phone, remembered between launches. New players start at Beginner. It changes only what the
    /// computer players know how to do; the rules are the same at every level.
    /// </summary>
    public static class Difficulty
    {
        const string Key = "g28.level";

        public static BotLevel Level
        {
            get => (BotLevel)Mathf.Clamp(PlayerPrefs.GetInt(Key, (int)BotLevel.Beginner), 0, 2);
            set
            {
                PlayerPrefs.SetInt(Key, (int)value);
                PlayerPrefs.Save();
            }
        }

        // ---- results at each level, so the game can offer (never force) a change -------------------------------------------------------------

        const int Remember = 8;

        static string HistoryKey(BotLevel level) => "g28.hist" + (int)level;

        /// <summary>The last results at this level, oldest first: '1' a win, '0' a loss.</summary>
        public static string History(BotLevel level) => PlayerPrefs.GetString(HistoryKey(level), "");

        /// <summary>Notes the result of a finished game against the computer (a Single Round, or a whole Multi Round match).</summary>
        public static void Record(BotLevel level, bool won)
        {
            string h = History(level) + (won ? "1" : "0");
            if (h.Length > Remember) h = h.Substring(h.Length - Remember);
            PlayerPrefs.SetString(HistoryKey(level), h);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// A line offering a different level, or null. Winning four of the last five suggests the next level up; losing five of the last six
        /// suggests the one below. It only ever words a suggestion: the level changes when the player picks it, and never during a game.
        /// </summary>
        public static string Suggestion(BotLevel level, out BotLevel suggested)
        {
            suggested = level;
            string h = History(level);
            if (level < BotLevel.Expert && h.Length >= 5)
            {
                int wins = Count(h, 5);
                if (wins >= 4)
                {
                    suggested = level + 1;
                    return "You won " + wins + " of your last 5 on " + Name(level) + ". Ready to try " + Name(suggested) + "?";
                }
            }
            if (level > BotLevel.Beginner && h.Length >= 6)
            {
                int wins = Count(h, 6);
                if (wins <= 1)
                {
                    suggested = level - 1;
                    return "Tough run on " + Name(level) + ". " + Name(suggested) + " is a good place to practise.";
                }
            }
            return null;
        }

        static int Count(string history, int last)
        {
            int wins = 0;
            for (int i = history.Length - last; i < history.Length; i++) if (history[i] == '1') wins++;
            return wins;
        }

        public static string Name(BotLevel level)
        {
            switch (level)
            {
                case BotLevel.Beginner: return "Beginner";
                case BotLevel.Expert: return "Expert";
                default: return "Intermediate";
            }
        }

        public static string Blurb(BotLevel level)
        {
            switch (level)
            {
                case BotLevel.Beginner: return "Careful opponents who bid only on good hands. Your partner plays well.";
                case BotLevel.Expert: return "Opponents who remember every card and read the table. A serious game.";
                default: return "Opponents who bid sensibly and remember the cards played.";
            }
        }
    }
}
