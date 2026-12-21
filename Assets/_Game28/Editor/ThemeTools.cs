using UnityEditor;
using UnityEngine;

namespace Game28.EditorTools
{
    /// <summary>Editor shortcuts to pick the table theme for testing (the player picks it in Settings).</summary>
    public static class ThemeTools
    {
        static void Pick(int i)
        {
            PlayerPrefs.SetInt("g28.theme", i);
            PlayerPrefs.Save();
            Debug.Log("[Game28] Theme set to " + Game.Themes.All[i].Name + ". Enter play mode to see it.");
        }

        [MenuItem("Game28/Theme/Test Switch Off")] static void SwitchOff() => EditorPrefs.SetInt("g28.themetest", -1);
        [MenuItem("Game28/Theme/Test Switch To Heirloom")] static void SwitchHeir() => EditorPrefs.SetInt("g28.themetest", 1);
        [MenuItem("Game28/Theme/Test Switch To Tournament")] static void SwitchTour() => EditorPrefs.SetInt("g28.themetest", 2);
        [MenuItem("Game28/Theme/Test Switch To Observatory")] static void SwitchObs() => EditorPrefs.SetInt("g28.themetest", 3);

        [MenuItem("Game28/Test Short Screen (2224)")] static void Short() => EditorPrefs.SetInt("g28.gvh", 2224);
        [MenuItem("Game28/Test Normal Screen (2340)")] static void Normal() => EditorPrefs.SetInt("g28.gvh", 2340);

        [MenuItem("Game28/Theme/Velvet Room")] static void T0() => Pick(0);
        [MenuItem("Game28/Theme/Heirloom")] static void T1() => Pick(1);
        [MenuItem("Game28/Theme/Tournament")] static void T2() => Pick(2);
        [MenuItem("Game28/Theme/Observatory")] static void T3() => Pick(3);
    }
}
