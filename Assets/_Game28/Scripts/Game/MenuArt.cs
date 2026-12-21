using System.Collections.Generic;
using UnityEngine;

namespace Game28.Game
{
    /// <summary>
    /// Textures for the start screen that are drawn by code, once per theme: the backdrop, the drape folds, the curtain, the spotlight cones,
    /// the sparkle star and the gradients that TextMeshPro paints the title with. No image files are needed.
    /// </summary>
    public static class MenuArt
    {
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();

        const float Css = 1080f / 390f;   // canvas pixels per design pixel

        static Texture2D NewTex(int w, int h, TextureWrapMode wrap = TextureWrapMode.Clamp)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = wrap, filterMode = FilterMode.Bilinear, name = "MenuArt" };
        }

        static Sprite ToSprite(Texture2D t)
        {
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        static Color Stops(float t, Color c0, float t0, Color c1, float t1, Color c2, float t2, Color c3, float t3)
        {
            if (t <= t0) return c0;
            if (t < t1) return Color.Lerp(c0, c1, (t - t0) / (t1 - t0));
            if (t < t2) return Color.Lerp(c1, c2, (t - t1) / (t2 - t1));
            if (t < t3) return Color.Lerp(c2, c3, (t - t2) / (t3 - t2));
            return c3;
        }

        /// <summary>radial-gradient(120% 64% at 50% 30%, centre 0, mid 45%, base 80%, edge 100%) over the 390 x 844 stage.</summary>
        public static Sprite Backdrop(MenuStyle s, int theme)
        {
            string key = "bd" + theme;
            if (sprites.TryGetValue(key, out var hit) && hit != null) return hit;
            const int w = 98, h = 212;
            var tex = NewTex(w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float cy = (1f - (y + 0.5f) / h) * 844f;
                for (int x = 0; x < w; x++)
                {
                    float cx = (x + 0.5f) / w * 390f;
                    float dx = (cx - 195f) / 468f, dy = (cy - 253f) / 540f;
                    float t = Mathf.Sqrt(dx * dx + dy * dy);
                    px[y * w + x] = Stops(t, s.BgCentre, 0f, s.BgMid, 0.45f, s.BgBase, 0.8f, s.BgEdge, 1f);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return sprites[key] = ToSprite(tex);
        }

        /// <summary>repeating-linear-gradient(90deg, black 24% 0, highlight 5% 17px, black 24% 34px): the vertical folds of the drapes.</summary>
        public static Sprite Folds(MenuStyle s, int theme)
        {
            string key = "fold" + theme;
            if (sprites.TryGetValue(key, out var hit) && hit != null) return hit;
            const int w = 1080, h = 2;
            var tex = NewTex(w, h);
            var px = new Color32[w * h];
            for (int x = 0; x < w; x++)
            {
                float css = (x + 0.5f) / w * 390f;
                float p = css % 34f;
                float k = p < 17f ? p / 17f : (34f - p) / 17f;
                float a = Mathf.Lerp(0.24f, 0.05f, k);
                float pr = Mathf.Lerp(0f, s.FoldLight.r * 0.05f, k), pg = Mathf.Lerp(0f, s.FoldLight.g * 0.05f, k), pb = Mathf.Lerp(0f, s.FoldLight.b * 0.05f, k);
                var c = new Color32((byte)(pr / a * 255f), (byte)(pg / a * 255f), (byte)(pb / a * 255f), (byte)(a * 255f));
                for (int y = 0; y < h; y++) px[y * w + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return sprites[key] = ToSprite(tex);
        }

        // error function (Abramowitz and Stegun 7.1.26), for the soft shade at the foot of the curtains
        static float Erf(float x)
        {
            float s = Mathf.Sign(x);
            x = Mathf.Abs(x);
            float t = 1f / (1f + 0.3275911f * x);
            float y = 1f - (((((1.061405429f * t - 1.453152027f) * t) + 1.421413741f) * t - 0.284496736f) * t + 0.254829592f) * t * Mathf.Exp(-x * x);
            return s * y;
        }

        /// <summary>One curtain, 52% of the stage wide: stripes of dark, light, dark every 23 px, shaded toward its foot (inset 0 -60px 80px 45% black).</summary>
        public static Sprite Curtain(MenuStyle s, int theme)
        {
            string key = "cur" + theme;
            if (sprites.TryGetValue(key, out var hit) && hit != null) return hit;
            const int w = 562, h = 256;
            var tex = NewTex(w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float cy = (1f - (y + 0.5f) / h) * 844f;
                float shade = 0.45f * 0.5f * (1f + Erf((cy - (844f - 60f)) / 40f / 1.41421356f));
                for (int x = 0; x < w; x++)
                {
                    float css = (x + 0.5f) / w * 202.8f;
                    float p = css % 23f;
                    float k = p < 11f ? p / 11f : 1f - (p - 11f) / 12f;
                    Color c = Color.Lerp(s.CurtainDark, s.CurtainLight, k) * (1f - shade);
                    c.a = 1f;
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return sprites[key] = ToSprite(tex);
        }

        /// <summary>
        /// A light cone: the trapezoid polygon(topLeft 0, topRight 0, 100% 100%, 0 100%) filled with a vertical fade from alpha a0 to nothing at
        /// <paramref name="stop"/> of the height. The artifact blurs the box before clipping it, so the sides stay sharp and only the top edge softens.
        /// </summary>
        public static Sprite Cone(string key, float wCss, float hCss, float topLeft, float topRight, float a0, float stop, float blurCss, Color rgb)
        {
            if (sprites.TryGetValue(key, out var hit) && hit != null) return hit;
            int w = Mathf.RoundToInt(wCss), h = Mathf.RoundToInt(hCss);
            var tex = NewTex(w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float cy = (h - 1 - y + 0.5f);               // design px from the top
                float f = cy / hCss;
                float xl = topLeft * wCss * (1f - f);
                float xr = topRight * wCss + (wCss - topRight * wCss) * f;
                float fade = Mathf.Clamp01(1f - cy / (stop * hCss));
                float soft = 0.5f * (1f + Erf(cy / blurCss / 1.41421356f));
                for (int x = 0; x < w; x++)
                {
                    float cx = x + 0.5f;
                    float cov = Mathf.Clamp01(cx - xl + 0.5f) * Mathf.Clamp01(xr - cx + 0.5f);
                    px[y * w + x] = new Color32((byte)(rgb.r * 255f), (byte)(rgb.g * 255f), (byte)(rgb.b * 255f), (byte)(a0 * fade * soft * cov * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return sprites[key] = ToSprite(tex);
        }

        /// <summary>The four-point sparkle: polygon(50% 0, 60% 40%, 100% 50%, 60% 60%, 50% 100%, 40% 60%, 0 50%, 40% 40%).</summary>
        public static Sprite Star()
        {
            const string key = "star";
            if (sprites.TryGetValue(key, out var hit) && hit != null) return hit;
            const int n = 64;
            var tex = NewTex(n, n);
            var px = new Color32[n * n];
            var poly = new[] { new Vector2(.5f, 0f), new Vector2(.6f, .4f), new Vector2(1f, .5f), new Vector2(.6f, .6f), new Vector2(.5f, 1f), new Vector2(.4f, .6f), new Vector2(0f, .5f), new Vector2(.4f, .4f) };
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int inside = 0;
                    for (int sy = 0; sy < 3; sy++)
                        for (int sx = 0; sx < 3; sx++)
                            if (Inside(poly, new Vector2((x + (sx + 0.5f) / 3f) / n, 1f - (y + (sy + 0.5f) / 3f) / n))) inside++;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(inside / 9f * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return sprites[key] = ToSprite(tex);
        }

        static bool Inside(Vector2[] poly, Vector2 p)
        {
            bool c = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) c = !c;
            }
            return c;
        }

        // ------------------------------------------------------------------ text gradients

        /// <summary>The 28's gold: a vertical gradient with four stops (0, 42%, 70%, 100%), top of the picture at the top of the digits.</summary>
        public static Texture2D TitleFace(MenuStyle s, int theme)
        {
            string key = "tface" + theme;
            if (textures.TryGetValue(key, out var hit) && hit != null) return hit;
            const int h = 256;
            var tex = NewTex(2, h);
            var px = new Color32[2 * h];
            for (int y = 0; y < h; y++)
            {
                float t = 1f - (y + 0.5f) / h;
                Color c = Stops(t, s.TitleTop, 0f, s.TitleMid, 0.42f, s.TitleLow, 0.70f, s.TitleEdge, 1f);
                px[y * 2] = c;
                px[y * 2 + 1] = c;
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return textures[key] = tex;
        }

        /// <summary>
        /// The glint across the 28: linear-gradient(105deg, clear 42%, white 90% at 50%, clear 58%) on a box three times as wide as the digits.
        /// The picture is 3 box widths long, so a window one third wide that slides along it is the artifact's background-position animation.
        /// </summary>
        public static Texture2D GlintBand() => GlintBand(191.2f, 150f);

        /// <summary>The same glint for a text block <paramref name="textW"/> x <paramref name="boxH"/> design pixels (the title sign's ROYALE).</summary>
        public static Texture2D GlintBand(float textW, float boxH)
        {
            string key = "glint" + textW + "x" + boxH;
            if (textures.TryGetValue(key, out var hit) && hit != null) return hit;
            const int w = 768, h = 64;
            float boxW = textW * 3f;
            float len = boxW * 0.9659f + boxH * 0.2588f;
            var tex = NewTex(w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float cy = (1f - (y + 0.5f) / h) * boxH;
                for (int x = 0; x < w; x++)
                {
                    float cx = (x + 0.5f) / w * boxW;
                    float t = ((cx - boxW * 0.5f) * 0.9659f + (cy - boxH * 0.5f) * 0.2588f) / len + 0.5f;
                    float a = t < 0.42f || t > 0.58f ? 0f : (t < 0.5f ? (t - 0.42f) / 0.08f : (0.58f - t) / 0.08f) * 0.9f;
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return textures[key] = tex;
        }

        /// <summary>The tagline's shimmer: base colour with a bright band at 50% of a box 2.5 times as wide as the text.</summary>
        public static Texture2D Shimmer(Color baseColor, Color bright, int theme)
        {
            string key = "shim" + theme;
            if (textures.TryGetValue(key, out var hit) && hit != null) return hit;
            const int w = 1024;
            var tex = NewTex(w, 2);
            var px = new Color32[w * 2];
            for (int x = 0; x < w; x++)
            {
                float t = (x + 0.5f) / w;
                float k = t < 0.4f || t > 0.6f ? 0f : (t < 0.5f ? (t - 0.4f) / 0.1f : (0.6f - t) / 0.1f);
                Color c = Color.Lerp(baseColor, bright, k);
                px[x] = c;
                px[w + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return textures[key] = tex;
        }

        // ---------------------------------------------------------------- soft card

        /// <summary>
        /// A genuinely blurred copy of a card picture, for the two cards at the edge of the screen. The picture is scaled down to
        /// <paramref name="width"/> x <paramref name="height"/>, padded by <paramref name="pad"/> pixels so the blur can spread past the edge,
        /// and smoothed with three box passes of <paramref name="radius"/> (about a Gaussian). Colour is blurred premultiplied, so the edge fades
        /// without a dark fringe. One small texture per card, made once when the screen is built.
        /// </summary>
        public static Texture2D Soften(Texture src, int width, int height, int radius, int pad)
        {
            if (src == null) return null;
            var big = RenderTexture.GetTemporary(width * 2, height * 2, 0, RenderTextureFormat.ARGB32);
            big.filterMode = FilterMode.Bilinear;
            Graphics.Blit(src, big);
            var small = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            small.filterMode = FilterMode.Bilinear;
            Graphics.Blit(big, small);
            RenderTexture.ReleaseTemporary(big);

            var prev = RenderTexture.active;
            RenderTexture.active = small;
            var read = new Texture2D(width, height, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            read.Apply(false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(small);
            var px = read.GetPixels32();
            UnityEngine.Object.Destroy(read);

            int W = width + 2 * pad, H = height + 2 * pad, n = W * H;
            var r = new float[n]; var g = new float[n]; var b = new float[n]; var a = new float[n];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    var p = px[y * width + x];
                    int i = (y + pad) * W + x + pad;
                    float al = p.a / 255f;
                    r[i] = p.r / 255f * al; g[i] = p.g / 255f * al; b[i] = p.b / 255f * al; a[i] = al;
                }
            }
            for (int pass = 0; pass < 3; pass++)
            {
                BoxBlur(r, W, H, radius); BoxBlur(g, W, H, radius); BoxBlur(b, W, H, radius); BoxBlur(a, W, H, radius);
            }
            var outPx = new Color32[n];
            for (int i = 0; i < n; i++)
            {
                float al = a[i];
                if (al < 0.002f) { outPx[i] = new Color32(0, 0, 0, 0); continue; }
                outPx[i] = new Color32((byte)Mathf.Clamp(r[i] / al * 255f, 0f, 255f), (byte)Mathf.Clamp(g[i] / al * 255f, 0f, 255f),
                    (byte)Mathf.Clamp(b[i] / al * 255f, 0f, 255f), (byte)Mathf.Clamp(al * 255f, 0f, 255f));
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "SoftCard" };
            tex.SetPixels32(outPx);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>One box blur pass along both axes with a running sum; pixels past the edge count as zero.</summary>
        static void BoxBlur(float[] d, int w, int h, int r)
        {
            float inv = 1f / (2 * r + 1);
            var line = new float[Mathf.Max(w, h)];
            for (int y = 0; y < h; y++)
            {
                float sum = 0f;
                for (int x = -r; x <= r; x++) if (x >= 0 && x < w) sum += d[y * w + x];
                for (int x = 0; x < w; x++)
                {
                    line[x] = sum * inv;
                    int add = x + r + 1, rem = x - r;
                    if (add < w) sum += d[y * w + add];
                    if (rem >= 0) sum -= d[y * w + rem];
                }
                for (int x = 0; x < w; x++) d[y * w + x] = line[x];
            }
            for (int x = 0; x < w; x++)
            {
                float sum = 0f;
                for (int y = -r; y <= r; y++) if (y >= 0 && y < h) sum += d[y * w + x];
                for (int y = 0; y < h; y++)
                {
                    line[y] = sum * inv;
                    int add = y + r + 1, rem = y - r;
                    if (add < h) sum += d[add * w + x];
                    if (rem >= 0) sum -= d[rem * w + x];
                }
                for (int y = 0; y < h; y++) d[y * w + x] = line[y];
            }
        }
    }
}
