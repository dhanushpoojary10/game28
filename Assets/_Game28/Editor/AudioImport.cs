using UnityEditor;
using UnityEngine;

namespace Game28.EditorTools
{
    /// <summary>
    /// Import rules for Resources/Audio. Short effects are mono ADPCM, decoded on load, so they start instantly with no decode hitch.
    /// Music (files named music_*) is stereo Vorbis, streamed.
    /// </summary>
    public sealed class AudioImport : AssetPostprocessor
    {
        const string Folder = "/_Game28/Resources/Audio/";

        [MenuItem("Game28/Reimport Audio")]
        public static void ReimportAll()
        {
            AssetDatabase.ImportAsset("Assets/_Game28/Resources/Audio", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            Debug.Log("[Game28] Audio reimported.");
        }

        [MenuItem("Game28/Toggle Sound and Haptic Trace")]
        static void ToggleTrace()
        {
            bool on = !EditorPrefs.GetBool("g28.fxtrace", false);
            EditorPrefs.SetBool("g28.fxtrace", on);
            Debug.Log("[Game28] Sound and haptic trace " + (on ? "ON" : "OFF"));
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.Contains(Folder)) return;
            var imp = (AudioImporter)assetImporter;
            bool music = System.IO.Path.GetFileName(assetPath).StartsWith("music_");
            imp.forceToMono = !music;
            imp.loadInBackground = false;
            imp.ambisonic = false;

            var s = imp.defaultSampleSettings;
            if (music)
            {
                s.loadType = AudioClipLoadType.Streaming;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.6f;
            }
            else
            {
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.ADPCM;
            }
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            imp.defaultSampleSettings = s;
            imp.SetOverrideSampleSettings("Android", s);
            imp.SetOverrideSampleSettings("iOS", s);
        }
    }
}
