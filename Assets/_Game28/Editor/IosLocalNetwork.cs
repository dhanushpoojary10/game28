#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace Game28.EditorTools
{
    /// <summary>
    /// iOS asks the player before an app talks to other devices on the local network. This adds the sentence shown in that request
    /// to the Xcode project's Info.plist, so playing with friends on the same Wi-Fi can ask for it.
    /// </summary>
    public static class IosLocalNetwork
    {
        [PostProcessBuild(100)]
        public static void OnPostprocessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            string plistPath = Path.Combine(path, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetString("NSLocalNetworkUsageDescription", "Bid Royale 28 connects to your friends' phones on the same Wi-Fi so you can play together.");
            plist.WriteToFile(plistPath);
        }
    }
}
#endif
