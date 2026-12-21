using UnityEngine;

namespace Game28.Game
{
    /// <summary>Two small outline icons drawn in code (white, tinted where used): a speech bubble for quick chat and the share symbol.</summary>
    public static class IconArt
    {
        static Sprite chat, share;

        // drawn in the 120 x 120 design space of ResultArt.Make: a 24 x 24 icon scaled by 5
        static readonly Vector2[] Bubble = Scale(new[] { new Vector2(4, 5), new Vector2(20, 5), new Vector2(20, 16), new Vector2(11, 16), new Vector2(6, 20), new Vector2(6, 16), new Vector2(4, 16), new Vector2(4, 5) });

        public static Sprite Chat => chat != null ? chat : chat = ResultArt.Make(128, (x, y) => ResultArt.NearLine(Bubble, x, y, 5f) || (Dot(x, y, 48f, 52f) || Dot(x, y, 60f, 52f) || Dot(x, y, 72f, 52f)));

        public static Sprite Share => share != null ? share : share = ResultArt.Make(128, ShareShape);

        static bool ShareShape(float x, float y)
        {
            // three nodes joined by two lines
            var a = new Vector2(90f, 25f);
            var b = new Vector2(30f, 60f);
            var c = new Vector2(90f, 95f);
            var p = new Vector2(x, y);
            if ((p - a).magnitude <= 14f || (p - b).magnitude <= 14f || (p - c).magnitude <= 14f) return true;
            return ResultArt.NearLine(new[] { b, a }, x, y, 4.5f) || ResultArt.NearLine(new[] { b, c }, x, y, 4.5f);
        }

        static bool Dot(float x, float y, float cx, float cy) => (x - cx) * (x - cx) + (y - cy) * (y - cy) <= 36f;

        static Vector2[] Scale(Vector2[] p)
        {
            for (int i = 0; i < p.Length; i++) p[i] *= 5f;
            return p;
        }
    }
}
