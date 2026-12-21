#if UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace Game28.EditorTools
{
    /// <summary>
    /// Permissions Unity cannot see the game needs, added to the generated Gradle project's manifest at build time (the manifest merger
    /// carries them into the app): VIBRATE for haptics through the system service, and for playing with friends on the same Wi-Fi the
    /// internet (local sockets), network and Wi-Fi state, and the multicast lock that lets the phone hear rooms announced nearby.
    /// </summary>
    public sealed class AndroidVibratePermission : IPostGenerateGradleAndroidProject
    {
        static readonly string[] Permissions =
        {
            "android.permission.VIBRATE",
            "android.permission.INTERNET",
            "android.permission.ACCESS_NETWORK_STATE",
            "android.permission.ACCESS_WIFI_STATE",
            "android.permission.CHANGE_WIFI_MULTICAST_STATE",
        };

        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifest = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifest)) return;
            var doc = new XmlDocument();
            doc.Load(manifest);
            const string ns = "http://schemas.android.com/apk/res/android";
            var root = doc.DocumentElement;
            foreach (var perm in Permissions)
            {
                bool has = false;
                foreach (XmlNode n in root.ChildNodes)
                    if (n.Name == "uses-permission" && n.Attributes?["android:name"]?.Value == perm) has = true;
                if (has) continue;
                var e = doc.CreateElement("uses-permission");
                var a = doc.CreateAttribute("android", "name", ns);
                a.Value = perm;
                e.Attributes.Append(a);
                root.InsertBefore(e, root.FirstChild);
            }
            doc.Save(manifest);
        }
    }
}
#endif
