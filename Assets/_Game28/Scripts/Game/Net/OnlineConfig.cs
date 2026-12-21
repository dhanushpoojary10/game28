namespace Game28.Game.Net
{
    /// <summary>
    /// Where the online tables live: the project's Firebase Realtime Database and its web API key (the same two values as in
    /// google-services.json). The key is not committed: it lives in OnlineSecrets.cs (git-ignored; copy Docs/OnlineSecrets.cs.example and fill it in).
    /// What each phone may read or write is decided by the database rules in Docs/firebase-rules.json, and the key itself is restricted in Google Cloud.
    /// </summary>
    public static class OnlineConfig
    {
        public const string DatabaseUrl = "https://lelam-c2605-default-rtdb.asia-southeast1.firebasedatabase.app";
        public static readonly string ApiKey = OnlineSecrets.ApiKey; // kept out of the repository: see OnlineSecrets.cs
    }
}
