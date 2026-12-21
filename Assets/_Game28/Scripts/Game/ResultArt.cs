using System;
using UnityEngine;

namespace Game28.Game
{
    /// <summary>
    /// The pictures of the round result card, drawn once into white textures (tinted by the theme where they are used): the star, the crack
    /// across a lost round's crest, the trophy of a won match, and the soft red edge glow of a loss. Coordinates are the design's 120 x 120.
    /// </summary>
    public static class ResultArt
    {
        static Sprite star, crack, trophy, vignette;

        public static Sprite Star => star != null ? star : star = Make(256, (x, y) => InPoly(Star5, x, y));
        public static Sprite Crack => crack != null ? crack : crack = Make(256, (x, y) => NearLine(CrackLine, x, y, 1.8f));
        public static Sprite Trophy => trophy != null ? trophy : trophy = Make(256, InTrophy);

        /// <summary>A 9-slice frame: transparent inside, a soft white glow along the edges (tinted red by the caller, drawn with a sliced Image).</summary>
        public static Sprite Vignette
        {
            get
            {
                if (vignette != null) return vignette;
                const int n = 64, edge = 31;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "ResultVignette" };
                var px = new Color32[n * n];
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++)
                    {
                        int dist = Mathf.Min(Mathf.Min(i, n - 1 - i), Mathf.Min(j, n - 1 - j));
                        float k = Mathf.Clamp01(1f - dist / (float)edge);
                        float a = Mathf.Pow(Mathf.SmoothStep(0f, 1f, k), 1.6f);
                        px[j * n + i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                    }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                return vignette = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(edge, edge, edge, edge));
            }
        }

        static readonly Vector2[] Star5 =
        {
            new Vector2(60, 28), new Vector2(67, 49), new Vector2(89, 49), new Vector2(71, 62), new Vector2(78, 83),
            new Vector2(60, 70), new Vector2(42, 83), new Vector2(49, 62), new Vector2(31, 49), new Vector2(53, 49),
        };

        static readonly Vector2[] CrackLine = { new Vector2(66, 8), new Vector2(56, 38), new Vector2(68, 52), new Vector2(54, 72), new Vector2(63, 112) };

        static readonly Vector2[] Bowl = BowlPoly();
        static readonly Vector2[] HandleL = { new Vector2(36, 36), new Vector2(28, 37), new Vector2(26, 46), new Vector2(31, 55), new Vector2(38, 58) };
        static readonly Vector2[] HandleR = { new Vector2(84, 36), new Vector2(92, 37), new Vector2(94, 46), new Vector2(89, 55), new Vector2(82, 58) };
        static readonly Vector2[] InnerStar = ScaledStar(60f, 52f, 0.42f);

        static Vector2[] BowlPoly()
        {
            var l = new System.Collections.Generic.List<Vector2> { new Vector2(36, 30), new Vector2(84, 30), new Vector2(84, 52) };
            // C 84 68 73 78 60 78, then C 47 78 36 68 36 52
            for (int i = 1; i <= 12; i++) l.Add(Bez(new Vector2(84, 52), new Vector2(84, 68), new Vector2(73, 78), new Vector2(60, 78), i / 12f));
            for (int i = 1; i <= 12; i++) l.Add(Bez(new Vector2(60, 78), new Vector2(47, 78), new Vector2(36, 68), new Vector2(36, 52), i / 12f));
            return l.ToArray();
        }

        static Vector2 Bez(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t)
        {
            float u = 1f - t;
            return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
        }

        static Vector2[] ScaledStar(float cx, float cy, float s)
        {
            var o = new Vector2[Star5.Length];
            for (int i = 0; i < o.Length; i++) o[i] = new Vector2(cx + (Star5[i].x - 60f) * s * 2f, cy + (Star5[i].y - 49f) * s * 2f);
            return o;
        }

        static bool InTrophy(float x, float y)
        {
            if (InPoly(Bowl, x, y) && !InPoly(InnerStar, x, y)) return true;
            if (NearLine(HandleL, x, y, 2.5f) || NearLine(HandleR, x, y, 2.5f)) return true;
            if (x >= 55f && x <= 65f && y >= 78f && y <= 90f) return true;
            return x >= 42f && x <= 78f && y >= 90f && y <= 98f;
        }

        internal static bool InPoly(Vector2[] p, float x, float y)
        {
            bool inside = false;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
                if ((p[i].y > y) != (p[j].y > y) && x < (p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y) + p[i].x) inside = !inside;
            return inside;
        }

        internal static bool NearLine(Vector2[] p, float x, float y, float halfWidth)
        {
            var q = new Vector2(x, y);
            for (int i = 0; i + 1 < p.Length; i++)
            {
                var a = p[i];
                var ab = p[i + 1] - a;
                float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude);
                if ((q - (a + ab * t)).sqrMagnitude <= halfWidth * halfWidth) return true;
            }
            return false;
        }

        /// <summary>Rasterises a shape given in 120 x 120 design units, 3 x 3 samples a pixel for smooth edges.</summary>
        internal static Sprite Make(int n, Func<float, float, bool> inside)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "ResultArt" };
            var px = new Color32[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int hit = 0;
                    for (int sy = 0; sy < 3; sy++)
                        for (int sx = 0; sx < 3; sx++)
                        {
                            float x = (i + (sx + 0.5f) / 3f) / n * 120f;
                            float y = (1f - (j + (sy + 0.5f) / 3f) / n) * 120f;
                            if (inside(x, y)) hit++;
                        }
                    px[j * n + i] = new Color32(255, 255, 255, (byte)(hit * 255 / 9));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
