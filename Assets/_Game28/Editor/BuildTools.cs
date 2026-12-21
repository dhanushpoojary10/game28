using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game28.EditorTools
{
    public static class BuildTools
    {
        [MenuItem("Game28/Build Android APK")]
        public static void BuildAndroid()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) { Debug.LogError("[Game28] No scenes in Build Settings. Run Game28 > Setup Project."); return; }
            Directory.CreateDirectory("Builds/Android");
            var opts = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = "Builds/Android/Game28.apk",
                target = BuildTarget.Android,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log("[Game28] Build " + report.summary.result + ", " + (report.summary.totalSize / 1048576) + " MB, " + report.summary.totalErrors + " errors, " + report.summary.totalTime);
        }
    }
}
