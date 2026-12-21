using UnityEngine;

namespace Game28.Game
{
    /// <summary>Opens the phone's own share sheet with some text (messaging apps, mail and so on). Where that is not possible the text is copied instead.</summary>
    public static class NativeShare
    {
        /// <summary>The invitation sent to friends: the code and how to use it.</summary>
        public static string Invitation(string code, bool online) =>
            "Join my table on Bid Royale 28! Code: " + code + ". Open the game, tap Play with friends" + (online ? ", choose Online" : "") + ", then Join a table. " + (online ? "Works anywhere with internet." : "Same Wi-Fi or hotspot.");

        /// <summary>Returns true when the share sheet opened, false when the text was only copied to the clipboard.</summary>
        public static bool Text(string subject, string text)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var intent = new AndroidJavaObject("android.content.Intent"))
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    intent.Call<AndroidJavaObject>("setAction", "android.intent.action.SEND");
                    intent.Call<AndroidJavaObject>("setType", "text/plain");
                    intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.SUBJECT", subject);
                    intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", text);
                    using (var chooser = new AndroidJavaClass("android.content.Intent").CallStatic<AndroidJavaObject>("createChooser", intent, "Share your table"))
                        activity.Call("startActivity", chooser);
                    return true;
                }
            }
            catch (System.Exception e) { Debug.LogWarning("[Game28] share: " + e.Message); }
#endif
            GUIUtility.systemCopyBuffer = text;
            return false;
        }
    }
}
