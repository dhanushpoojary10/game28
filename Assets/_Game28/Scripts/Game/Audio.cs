using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Game28.Game
{
    /// <summary>
    /// Plays the sound files in Resources/Audio (made by Docs/audio/make_sfx.py). Files named like card_play_1, card_play_2 are variations
    /// of one sound "card_play": each play picks one other than the last and nudges the pitch a little, so repeats never sound identical.
    /// Files named music_* loop as music and cross-fade. A missing file simply plays nothing.
    /// </summary>
    public sealed class SoundBank : MonoBehaviour
    {
        public static SoundBank Instance { get; private set; }

        const int Voices = 10;
        static readonly Regex VariantSuffix = new Regex(@"^(.*)_(\d+)$");

        readonly Dictionary<string, List<AudioClip>> clips = new Dictionary<string, List<AudioClip>>();
        readonly Dictionary<string, int> lastVariant = new Dictionary<string, int>();
        AudioSource[] voices;
        AudioSource music;
        int nextVoice;
        string wantedMusic;
        float musicBase;

        /// <summary>Sound effects on or off.</summary>
        public bool Enabled { get; set; } = true;

        bool musicOn = true;
        public bool MusicEnabled { get => musicOn; set { musicOn = value; } }

        /// <summary>True when at least one music file exists, so the menu knows whether to offer the Music switch.</summary>
        public bool HasMusic => clips.ContainsKey("music_table") || clips.ContainsKey("music_menu");

        public static SoundBank Create(Transform parent)
        {
            var go = new GameObject("[Sound]");
            go.transform.SetParent(parent, false);
            var sb = go.AddComponent<SoundBank>();
            sb.Init();
            Instance = sb;
            return sb;
        }

        void Init()
        {
            foreach (var clip in Resources.LoadAll<AudioClip>("Audio"))
            {
                var m = VariantSuffix.Match(clip.name);
                string key = m.Success ? m.Groups[1].Value : clip.name;
                if (!clips.TryGetValue(key, out var list)) clips[key] = list = new List<AudioClip>();
                list.Add(clip);
            }
            voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                voices[i] = gameObject.AddComponent<AudioSource>();
                voices[i].playOnAwake = false;
                voices[i].spatialBlend = 0f;
            }
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.loop = true;
            music.spatialBlend = 0f;
            music.volume = 0f;
        }

        public bool Has(string key) => clips.ContainsKey(key);

        public void Play(string key, float volume = 1f, float pitchVariation = 0f)
        {
            if (!Enabled || voices == null) return;
            if (!clips.TryGetValue(key, out var list) || list.Count == 0) return;
            int pick = 0;
            if (list.Count > 1)
            {
                int last = lastVariant.TryGetValue(key, out int l) ? l : -1;
                pick = Random.Range(0, last >= 0 ? list.Count - 1 : list.Count);
                if (last >= 0 && pick >= last) pick++;
                lastVariant[key] = pick;
            }
            var src = voices[nextVoice];
            nextVoice = (nextVoice + 1) % Voices;
            src.Stop();
            src.clip = list[pick];
            src.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
            src.volume = Mathf.Clamp01(volume);
            src.Play();
        }

        /// <summary>Starts a looping music file (music_table, music_menu) with a cross-fade. Null stops the music.</summary>
        public void PlayMusic(string key, float volume = 0.3f)
        {
            wantedMusic = key;
            musicBase = volume;
        }

        void Update()
        {
            if (music == null) return;
            AudioClip want = null;
            if (musicOn && wantedMusic != null && clips.TryGetValue(wantedMusic, out var list) && list.Count > 0) want = list[0];

            float dt = Time.unscaledDeltaTime;
            if (music.clip != want)
            {
                // fade the old track out, then switch
                music.volume = Mathf.MoveTowards(music.volume, 0f, dt / 0.6f);
                if (music.volume <= 0.001f)
                {
                    music.Stop();
                    music.clip = want;
                    if (want != null) music.Play();
                    Fx.Trace("music " + (want != null ? want.name + " (" + want.length.ToString("F0") + " s)" : "stopped"));
                }
            }
            else if (want != null)
            {
                music.volume = Mathf.MoveTowards(music.volume, musicBase, dt / 0.9f * musicBase);
            }
        }
    }

    /// <summary>Vibration. Light taps for buttons and cards, firmer ones for game events. Android uses the system vibrator; iOS a small native plugin.</summary>
    public static class Haptics
    {
        public enum Kind { Tick = 0, Light = 1, Medium = 2, Heavy = 3, Success = 4, Warning = 5, Turn = 6 }   // Turn: two soft ticks, 60 ms apart (your turn begins)

        const string PrefKey = "g28.haptics";
        static bool? enabled;
        static float lastAt = -1f;

        public static bool Enabled
        {
            get
            {
                if (!enabled.HasValue) enabled = PlayerPrefs.GetInt(PrefKey, 1) == 1;
                return enabled.Value;
            }
            set
            {
                enabled = value;
                PlayerPrefs.SetInt(PrefKey, value ? 1 : 0);
            }
        }

        /// <summary>True on a phone: the editor and desktop have nothing to vibrate, so the menu can say so.</summary>
        public static bool Supported =>
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            true;
#else
            false;
#endif

        public static void Play(Kind kind)
        {
            if (!Enabled) return;
            // two vibrations closer than 40 ms blur into one buzz; drop the second
            float now = Time.realtimeSinceStartup;
            if (now - lastAt < 0.04f) return;
            lastAt = now;
            Fx.Trace("haptic " + kind);
            Native(kind);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator;
        static AndroidJavaClass effect;
        static int sdk;
        static bool ready, ok;

        static void Setup()
        {
            ready = true;
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                }
                using (var v = new AndroidJavaClass("android.os.Build$VERSION")) sdk = v.GetStatic<int>("SDK_INT");
                if (sdk >= 26) effect = new AndroidJavaClass("android.os.VibrationEffect");
                ok = vibrator != null && vibrator.Call<bool>("hasVibrator");
            }
            catch (System.Exception) { ok = false; }
        }

        static void Native(Kind kind)
        {
            if (!ready) Setup();
            if (!ok) return;
            try
            {
                if (sdk >= 29 && kind != Kind.Success && kind != Kind.Warning && kind != Kind.Light && kind != Kind.Turn)
                {
                    // the phone's own tick / click / heavy-click effects feel crisper than a timed buzz
                    int id = kind == Kind.Tick ? 2 : kind == Kind.Medium ? 0 : 5;
                    using (var e = effect.CallStatic<AndroidJavaObject>("createPredefined", id)) vibrator.Call("vibrate", e);
                    return;
                }
                if (sdk >= 26)
                {
                    AndroidJavaObject e;
                    switch (kind)
                    {
                        case Kind.Success: e = effect.CallStatic<AndroidJavaObject>("createWaveform", new long[] { 0, 28, 55, 45 }, new int[] { 0, 160, 0, 255 }, -1); break;
                        case Kind.Warning: e = effect.CallStatic<AndroidJavaObject>("createWaveform", new long[] { 0, 40, 50, 40 }, new int[] { 0, 200, 0, 200 }, -1); break;
                        case Kind.Turn: e = effect.CallStatic<AndroidJavaObject>("createWaveform", new long[] { 0, 22, 60, 22 }, new int[] { 0, 150, 0, 200 }, -1); break;
                        case Kind.Heavy: e = effect.CallStatic<AndroidJavaObject>("createOneShot", 38L, 255); break;
                        case Kind.Medium: e = effect.CallStatic<AndroidJavaObject>("createOneShot", 24L, 170); break;
                        case Kind.Light: e = effect.CallStatic<AndroidJavaObject>("createOneShot", 14L, 110); break;
                        default: e = effect.CallStatic<AndroidJavaObject>("createOneShot", 8L, 70); break;
                    }
                    using (e) vibrator.Call("vibrate", e);
                }
                else
                {
                    if (kind == Kind.Turn) { vibrator.Call("vibrate", new long[] { 0, 22, 60, 22 }, -1); return; }
                    vibrator.Call("vibrate", kind == Kind.Heavy || kind == Kind.Success ? 35L : kind == Kind.Tick ? 8L : 20L);
                }
            }
            catch (System.Exception) { ok = false; }
        }
#elif UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void _G28Haptic(int kind);
        static void Native(Kind kind) { _G28Haptic((int)kind); }
#else
        static void Native(Kind kind) { }
#endif
    }

    /// <summary>
    /// One place that says what each game moment sounds and feels like. Callers name the moment; the sound file and the vibration are
    /// chosen here, so the whole feel can be tuned in one file.
    /// </summary>
    public static class Fx
    {
        static bool? trace;

        /// <summary>Editor aid: with the pref g28.fxtrace on, every sound and vibration is written to the console.</summary>
        public static void Trace(string what)
        {
#if UNITY_EDITOR
            if (!trace.HasValue) trace = UnityEditor.EditorPrefs.GetBool("g28.fxtrace", false);
            if (trace.Value) Debug.Log("[fx] " + what);
#endif
        }

        static void Snd(string key, float volume = 1f, float pitch = 0f)
        {
            Trace("sound " + key);
            var s = SoundBank.Instance;
            if (s != null) s.Play(key, volume, pitch);
        }

        // ---- interface
        public static void Button() { Snd("ui_tap", 0.55f, 0.03f); Haptics.Play(Haptics.Kind.Tick); }
        public static void Toggle() { Snd("ui_toggle", 0.6f); Haptics.Play(Haptics.Kind.Light); }
        public static void SheetOpen() => Snd("ui_sheet_open", 0.5f);
        public static void SheetClose() => Snd("ui_sheet_close", 0.45f);

        // ---- cards
        public static void CardPickup() { Snd("card_pickup", 0.5f, 0.04f); Haptics.Play(Haptics.Kind.Tick); }
        public static void CardFlick(float volume = 0.45f) => Snd("card_deal", volume, 0.05f);
        public static void CardLand(bool mine)
        {
            Snd("card_play", mine ? 0.95f : 0.7f, 0.04f);
            if (mine) Haptics.Play(Haptics.Kind.Light);
        }
        public static void Shuffle() => Snd("card_shuffle", 0.6f);
        public static void Refused() { Haptics.Play(Haptics.Kind.Warning); }

        /// <summary>A burst of card flicks, one per card, for a deal.</summary>
        public static IEnumerator DealBurst(int count, float delay, float gap = 0.075f)
        {
            if (delay > 0f) yield return Tw.Wait(delay);
            for (int i = 0; i < count; i++)
            {
                CardFlick(0.4f);
                yield return Tw.Wait(gap);
            }
        }

        // ---- turns, bids, trump
        public static void YourTurn() { Snd("ui_turn", 0.55f); Haptics.Play(Haptics.Kind.Turn); }
        public static void Bid(bool mine) { Snd("bid_place", mine ? 0.85f : 0.55f, 0.03f); if (mine) Haptics.Play(Haptics.Kind.Medium); }
        public static void Pass(bool mine) { Snd("ui_toggle", mine ? 0.5f : 0.35f); if (mine) Haptics.Play(Haptics.Kind.Tick); }
        public static void TrumpReveal(bool mine) { Snd("trump_reveal", 0.85f); Haptics.Play(mine ? Haptics.Kind.Heavy : Haptics.Kind.Medium); }
        public static void Redeal() { Snd("redeal", 0.8f); Haptics.Play(Haptics.Kind.Warning); }

        // ---- tricks and rounds
        public static void TrickWon(bool mine)
        {
            if (mine) { Snd("trick_win", 0.8f); Haptics.Play(Haptics.Kind.Medium); }
            else Snd("trick_lose", 0.5f);
        }
        public static void TrickSweep() => Snd("trick_sweep", 0.7f);
        public static void RoundEnd(bool good)
        {
            Snd(good ? "round_win" : "round_lose", 0.8f);
            Haptics.Play(good ? Haptics.Kind.Success : Haptics.Kind.Warning);
        }
    }
}
