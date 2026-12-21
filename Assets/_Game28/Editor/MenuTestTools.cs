using UnityEngine;
using UnityEditor;

namespace Game28.EditorTools
{
    /// <summary>Editor testing aid for the start screen: with this on, play mode always opens on the start screen, whatever the parity flag says.</summary>
    public static class MenuTestTools
    {
        [MenuItem("Game28/Menu Test On")] static void On() => EditorPrefs.SetBool("g28.menutest", true);
        [MenuItem("Game28/Menu Test Off")] static void Off() => EditorPrefs.SetBool("g28.menutest", false);
        [MenuItem("Game28/Menu Theme/0 Velvet Room")] static void T0() => EditorPrefs.SetInt("g28.menutheme", 0);
        [MenuItem("Game28/Menu Theme/1 Heirloom")] static void T1() => EditorPrefs.SetInt("g28.menutheme", 1);
        [MenuItem("Game28/Menu Theme/2 Tournament")] static void T2() => EditorPrefs.SetInt("g28.menutheme", 2);
        [MenuItem("Game28/Menu Theme/3 Observatory")] static void T3() => EditorPrefs.SetInt("g28.menutheme", 3);
        [MenuItem("Game28/Preview Event Dialog/Trump asked")] static void EvTrump() => PreviewEvent(0);
        [MenuItem("Game28/Preview Event Dialog/Redeal")] static void EvRedeal() => PreviewEvent(1);
        static void PreviewEvent(int kind)
        {
            if (!Application.isPlaying || Game.EventSheet.Current == null) return;
            var sheet = Game.EventSheet.Current;
            if (kind == 0) Game.Tw.Start(sheet.Tell("Trump asked", "Lena asked for trump", "The trump is Jack of Hearts.", new Game28.Core.Card(Game28.Core.Suit.Hearts, Game28.Core.Rank.Jack), 12f));
            else Game.Tw.Start(sheet.Tell("Redeal", "New deal", "A player holds all four Jacks.\nThe same dealer deals again.", null, 12f));
        }
        static bool holdAskSkip;
        [MenuItem("Game28/Preview Event Dialog/Show Ask and Skip")] static void AskSkip()
        {
            if (!Application.isPlaying) return;
            if (holdAskSkip) return;
            holdAskSkip = true;
            EditorApplication.update += KeepAskSkip;
        }
        static void KeepAskSkip()
        {
            var t = Game.TableView.Current;
            if (!Application.isPlaying || t == null) { holdAskSkip = false; EditorApplication.update -= KeepAskSkip; return; }
            if (!t.AskBtn.gameObject.activeSelf) t.AskBtn.gameObject.SetActive(true);
            if (!t.SkipBtn.gameObject.activeSelf) { t.SetSkipLabel(true); t.SkipBtn.gameObject.SetActive(true); }
        }
        [MenuItem("Game28/Rules/Open")] static void RulesOpen() { if (Application.isPlaying) Game.RulesSheet.Current?.Show(); }
        [MenuItem("Game28/Rules/Next page")] static void RulesNext() { var r = Game.RulesSheet.Current; if (Application.isPlaying && r != null) r.Go(r.Page + 1); }
        [MenuItem("Game28/Menu Test Tap Online")] static void TapOnline() => Game.HomeView.Current?.OnlineBtn?.onClick.Invoke();
        [MenuItem("Game28/Menu Test Tap Profile")] static void TapProfile() => Game.HomeView.Current?.ProfileBtn?.onClick.Invoke();
        [MenuItem("Game28/Menu Test Save Name")] static void SaveName()
        {
            var gc = Object.FindFirstObjectByType<Game.GameController>();
            if (!Application.isPlaying || gc == null) return;
            var f = typeof(Game.GameController).GetField("profileSheet", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var sheet = (Game.ProfileSheet)f.GetValue(gc);
            sheet.NameField.text = "Dhanush";
            sheet.SaveBtn.onClick.Invoke();
        }
        [MenuItem("Game28/Menu Test Clear Name")] static void ClearName() { foreach (var k in new[] { "g28.name", "g28.sound", "g28.music" }) PlayerPrefs.DeleteKey(k); PlayerPrefs.Save(); }
        [MenuItem("Game28/Menu Test Tap Sound")] static void TapSound() => Game.HomeView.Current?.SoundBtn?.onClick.Invoke();
        [MenuItem("Game28/Menu Rect On")] static void RectOn() => EditorPrefs.SetBool("g28.menurect", true);
        [MenuItem("Game28/Menu Rect Off")] static void RectOff() => EditorPrefs.SetBool("g28.menurect", false);
        [MenuItem("Game28/Menu Test Tap Settings")] static void TapSettings() => Game.HomeView.Current?.SettingsBtn?.onClick.Invoke();
        [MenuItem("Game28/Menu Test Tap Play")] static void Tap() => Game.HomeView.Current?.TestTap();
        [MenuItem("Game28/Menu Speed/Normal")] static void S1() => EditorPrefs.SetFloat("g28.menuspeed", 1f);
        [MenuItem("Game28/Menu Speed/Slow")] static void S2() => EditorPrefs.SetFloat("g28.menuspeed", 0.2f);
        [MenuItem("Game28/Menu Theme/Off")] static void TOff() => EditorPrefs.SetInt("g28.menutheme", -1);
    }
}
