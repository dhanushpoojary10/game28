using System;
using System.Collections;
using System.Collections.Generic;
using Game28.Core;
using UnityEngine;

namespace Game28.Game
{
    /// <summary>Colors from the HTML mockup. Every screen reads from here so a seasonal theme is one change.</summary>
    public static class Theme
    {
        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            return c;
        }

        // The colours of the chosen table (see Themes.cs). Same names as before so every screen keeps working; Apply() reassigns them.
        public static Color Felt1, Felt2, Felt3;
        public static Color Paper, PaperEdge, Ink, SuitRed, SuitLite;
        public static Color Gold, GoldDeep, GoldBright, Brass, Lacquer, Jade;
        public static readonly Color Coral = Hex("E8694C");
        public static readonly Color Mint = Hex("7ED6A8");
        public static Color Txt, TxtDim, Sheet, Wine, Glass, Glass2, Scrim, OnGold;

        public static void Apply(ThemeDef d)
        {
            Felt3 = d.RoomEdge; Felt2 = Color.Lerp(d.RoomEdge, d.HudTop, 0.4f); Felt1 = Color.Lerp(d.RoomEdge, d.HudTop, 0.8f);
            Paper = d.Paper; PaperEdge = d.PaperEdge; Ink = d.Ink; SuitRed = d.SuitRed; SuitLite = d.SuitLite;
            Gold = d.Acc; GoldBright = Color.Lerp(d.Acc, Color.white, 0.35f); GoldDeep = Color.Lerp(d.Acc, Color.black, 0.25f);
            Brass = d.Line; Lacquer = d.HudBottom; Jade = d.TeamB;
            Txt = d.Fg; TxtDim = d.Dim; Sheet = d.Sheet; Wine = d.HudTop; Glass = d.Glass; Glass2 = d.Glass2; Scrim = d.Scrim; OnGold = d.AccFg;
        }

        public static Color Team(int team) => team == 0 ? Themes.Current.TeamA : Themes.Current.TeamB;
        public static Color SuitColor(Suit s)
        {
            if (Themes.Current.FourColourSuits)
                return s == Suit.Hearts ? Hex("D2283A") : s == Suit.Clubs ? Hex("127A4B") : s == Suit.Diamonds ? Hex("1F5FBF") : Hex("16181A");
            return (s == Suit.Hearts || s == Suit.Diamonds) ? SuitRed : Ink;
        }
        public static Color SuitOnDark(Suit s) => (s == Suit.Hearts || s == Suit.Diamonds) ? SuitLite : Txt;
    }

    /// <summary>Tiny coroutine tweening helper, so Phase 1 needs no third-party animation package.</summary>
    public static class Tw
    {
        sealed class Runner : MonoBehaviour { }

        static Runner runner;

        static Runner R
        {
            get
            {
                if (runner == null)
                {
                    var go = new GameObject("[Tween]");
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    runner = go.AddComponent<Runner>();
                }
                return runner;
            }
        }

        public static Coroutine Start(IEnumerator routine) => R.StartCoroutine(routine);

        public static void Stop(Coroutine c)
        {
            if (c != null && runner != null) runner.StopCoroutine(c);
        }

        public static float OutCubic(float t) { t = 1f - t; return 1f - t * t * t; }
        public static float InCubic(float t) => t * t * t;
        public static float InOutQuad(float t) => t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) * 0.5f;
        public static float OutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        public static IEnumerator Run(float duration, Action<float> step, Func<float, float> ease = null)
        {
            if (duration <= 0f) { step(1f); yield break; }
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / duration);
                step(ease != null ? ease(k) : k);
                yield return null;
            }
            step(ease != null ? ease(1f) : 1f);
        }

        public static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }
    }

    /// <summary>Anti-aliased shapes generated at runtime, so rounded panels and rings need no image files.</summary>
    public static class Shapes
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        static Texture2D NewTex(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "ProceduralShape"
            };
            return tex;
        }

        /// <summary>9-sliced rounded rectangle. The sprite border equals radius + 2 pixels.</summary>
        public static Sprite RoundedRect(int radius = 24)
        {
            string key = "rr" + radius;
            if (cache.TryGetValue(key, out var cached) && cached != null) return cached;

            int size = (radius + 2) * 2;
            var tex = NewTex(size, size);
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            float half = size * 0.5f - 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Abs(x - c) - (half - radius);
                    float qy = Mathf.Abs(y - c) - (half - radius);
                    float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                    float d = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    byte a = (byte)(Mathf.Clamp01(0.5f - d) * 255f);
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            float b = size * 0.5f;
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            cache[key] = sprite;
            return sprite;
        }

        /// <summary>Filled circle (thickness 1) or ring (thickness 0..1 of the radius).</summary>
        public static Sprite Ring(float thickness = 1f)
        {
            string key = "ring" + thickness.ToString("0.000");
            if (cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int size = 256;
            var tex = NewTex(size, size);
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            float outer = size * 0.5f - 1f;
            float inner = outer * (1f - Mathf.Clamp01(thickness));
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float a = Mathf.Clamp01(outer - r + 0.5f);
                    if (thickness < 0.999f) a *= Mathf.Clamp01(r - inner + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            cache[key] = sprite;
            return sprite;
        }

        const int ChamferTex = 12;

        /// <summary>
        /// 9-sliced rectangle with cut (chamfered) corners, the Velvet Room plaque shape. Pair it with <see cref="UIKit.Chamfered"/>,
        /// which converts a cut size in canvas pixels into the slice scale.
        /// </summary>
        public static Sprite Chamfer()
        {
            const string key = "chamfer";
            if (cache.TryGetValue(key, out var cached) && cached != null) return cached;

            int size = (ChamferTex + 2) * 2;
            var tex = NewTex(size, size);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = Mathf.Min(x + 0.5f, size - x - 0.5f);
                    float v = Mathf.Min(y + 0.5f, size - y - 0.5f);
                    float a = Mathf.Clamp01((u + v - ChamferTex) / 1.4142f + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            float b = size * 0.5f;
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            cache[key] = sprite;
            return sprite;
        }

        /// <summary>Slice border divided by the chamfer cut, so a cut of N canvas pixels needs a corner of N * this.</summary>
        public static float ChamferScale => (ChamferTex + 2f) / ChamferTex;

        /// <summary>
        /// One ray of the 28-ray sunburst, drawn in a rect that is 64 wide and RayOuter tall with its pivot at the bottom centre (the table
        /// centre). The flared wedge starts at RayInner and ends at RayOuter.
        /// </summary>
        public const float RayInner = 320f, RayOuter = 410f, RayWidth = 64f;

        public static Sprite Ray()
        {
            const string key = "ray";
            if (cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 64, h = 256;
            var tex = NewTex(w, h);
            var px = new Color32[w * h];
            float hwIn = 8.8f, hwOut = 26.6f;
            for (int y = 0; y < h; y++)
            {
                float r = (y + 0.5f) / h * RayOuter;
                for (int x = 0; x < w; x++)
                {
                    float a = 0f;
                    if (r >= RayInner)
                    {
                        float hw = Mathf.Lerp(hwIn, hwOut, (r - RayInner) / (RayOuter - RayInner));
                        a = Mathf.Clamp01(hw - Mathf.Abs(x + 0.5f - w * 0.5f) + 0.5f);
                    }
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 100f);
            cache[key] = sprite;
            return sprite;
        }

        /// <summary>Soft elliptical gradient used as the table cloth base color.</summary>
        public static Sprite TableGradient(bool velvet = false)
        {
            string key = velvet ? "tablegrad_velvet" : "tablegrad";
            Color c1 = velvet ? Theme.Hex("7A1A2B") : Theme.Felt1;
            Color c2 = velvet ? Theme.Hex("43101C") : Theme.Felt2;
            Color c3 = velvet ? Theme.Hex("1A060B") : Theme.Felt3;
            if (cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int size = 256;
            var tex = NewTex(size, size);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1) - 0.5f;
                    float v = y / (float)(size - 1) - 0.62f; // gradient centre sits a little above the middle
                    float t = Mathf.Sqrt((u / 0.85f) * (u / 0.85f) + (v / 0.75f) * (v / 0.75f));
                    Color col = t < 0.55f
                        ? Color.Lerp(c1, c2, t / 0.55f)
                        : Color.Lerp(c2, c3, Mathf.Clamp01((t - 0.55f) / 0.45f));
                    px[y * size + x] = col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            cache[key] = sprite;
            return sprite;
        }
    }

}
