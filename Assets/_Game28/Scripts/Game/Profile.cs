using UnityEngine;

namespace Game28.Game
{
    /// <summary>Where the privacy policy and terms live (public web pages the stores ask for) and who to write to. Replace before release.</summary>
    public static class AppLinks
    {
        public const string PrivacyUrl = "https://example.com/bid-royale-28/privacy";
        public const string TermsUrl = "https://example.com/bid-royale-28/terms";
        public const string SupportEmail = "support@example.com";

        public static void Open(string url)
        {
            try { Application.OpenURL(url); }
            catch (System.Exception e) { Debug.LogWarning("[Game28] cannot open " + url + ": " + e.Message); }
        }
    }

    /// <summary>
    /// What the welcome screens collect, kept on the phone only: the name and face (also told to friends at a table), the age (never sent
    /// anywhere; it only decides whether tables with friends, online play and chat are open) and whether the privacy policy was accepted.
    /// </summary>
    public static class PlayerProfile
    {
        public const string NameKey = "g28.name", FaceKey = "g28.face", AgeKey = "g28.age", ConsentKey = "g28.consent";
        /// <summary>Raise this when the privacy policy changes in a way people must agree to again.</summary>
        public const int ConsentVersion = 1;
        /// <summary>The youngest age that may play with other people (friends tables, online, chat).</summary>
        public const int OthersMinAge = 13;

        public static int Age => PlayerPrefs.GetInt(AgeKey, 0);
        public static bool Consented => PlayerPrefs.GetInt(ConsentKey, 0) >= ConsentVersion;
        public static string Name => PlayerPrefs.GetString(NameKey, "").Trim();

        /// <summary>The welcome screens have been completed: a name, an age and the policy accepted.</summary>
        public static bool Complete => Age > 0 && Consented && Name.Length > 0 && Name != "Player";

        /// <summary>Whether this player may use tables with friends, online play and chat.</summary>
        public static bool MayPlayWithOthers => Age >= OthersMinAge;

        public static void Save(string name, int face, int age)
        {
            PlayerPrefs.SetString(NameKey, name.Trim());
            PlayerPrefs.SetInt(FaceKey, face);
            PlayerPrefs.SetInt(AgeKey, age);
            PlayerPrefs.SetInt(ConsentKey, ConsentVersion);
            PlayerPrefs.Save();
        }

        /// <summary>Removes everything this game stored on the phone: profile, settings, scores and the online sign-in.</summary>
        public static void DeleteAll()
        {
            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
        }
    }
}
