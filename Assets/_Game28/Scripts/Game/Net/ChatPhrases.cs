namespace Game28.Game.Net
{
    /// <summary>
    /// The ready-made phrases of quick chat. Only the phrase number travels over the network, so nobody can type anything: there is nothing to
    /// moderate or translate, and the list is safe for younger players. Add to the end only, so numbers keep their meaning between versions.
    /// </summary>
    public static class ChatPhrases
    {
        public static readonly string[] All =
        {
            "Nice play!", "Well bid!", "Good game", "Thanks, partner",
            "Oops!", "Your turn", "Hurry up", "Rematch?",
        };

        public static bool Valid(int id) => id >= 0 && id < All.Length;
        public static string Text(int id) => Valid(id) ? All[id] : "";
    }
}
