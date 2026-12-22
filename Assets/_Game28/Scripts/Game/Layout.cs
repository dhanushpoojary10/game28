using UnityEngine;

namespace Game28.Game
{
    /// <summary>
    /// The artifact lays everything out in cqw (1 cqw = 1% of the phone width, and the phone is 100 x 216.67 cqw). The canvas is 1080 wide,
    /// so 1 cqw = 10.8 canvas pixels. Positions are measured from the top-left of the stage for top-anchored elements and the
    /// bottom-left for bottom-anchored ones (the hand), so taller phones simply get more room between the two.
    /// </summary>
    /// <summary>
    /// One spacing and type scale for the table screen, in cqw. Padding, gaps and text sizes come from here so the pieces line up:
    /// text never sits closer than <see cref="S"/> to its border, and nothing touchable is smaller than <see cref="Touch"/>.
    /// </summary>
    public static class Sp
    {
        public const float Xs = 1f, S = 2f, M = 3f, Lg = 4f, Xl = 5.5f;
        public const float Touch = 9.5f;
        // type: eyebrow (small caps), body, label, value, big value
        public const float Eyebrow = 2.4f, Body = 3.0f, Label = 3.1f, Value = 4.2f, Big = 6.4f;
    }

    public static class L
    {
        public const float Cqw = 10.8f;
        public const float StageW = 100f;
        public const float StageH = 216.667f;

        public static float C(float cq) => cq * Cqw;

        public static Vector2 V(float cqx, float cqy) => new Vector2(cqx * Cqw, cqy * Cqw);

        /// <summary>Places the rect's pivot at design position (cx, cy) in cqw from the stage's top-left. Anchors to the top centre.</summary>
        public static void Top(RectTransform rt, float cx, float cy, float widthCq = -1f, float heightCq = -1f, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            if (widthCq >= 0f || heightCq >= 0f)
                rt.sizeDelta = new Vector2(widthCq >= 0f ? widthCq * Cqw : rt.sizeDelta.x, heightCq >= 0f ? heightCq * Cqw : rt.sizeDelta.y);
            rt.anchoredPosition = new Vector2((cx - StageW * 0.5f) * Cqw, -cy * Cqw);
        }

        /// <summary>Same, but measured from the bottom of the stage (design y still counts from the top, so the same numbers work).</summary>
        public static void Bottom(RectTransform rt, float cx, float cy, float widthCq = -1f, float heightCq = -1f, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            if (widthCq >= 0f || heightCq >= 0f)
                rt.sizeDelta = new Vector2(widthCq >= 0f ? widthCq * Cqw : rt.sizeDelta.x, heightCq >= 0f ? heightCq * Cqw : rt.sizeDelta.y);
            rt.anchoredPosition = new Vector2((cx - StageW * 0.5f) * Cqw, (StageH - cy) * Cqw);
        }

        /// <summary>Sets a top-anchored rect to span left..right (cqw) with a given height, its top edge at <paramref name="topCq"/>.</summary>
        public static void TopBox(RectTransform rt, float leftCq, float topCq, float widthCq, float heightCq)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(widthCq * Cqw, heightCq * Cqw);
            rt.anchoredPosition = new Vector2((leftCq - StageW * 0.5f) * Cqw, -topCq * Cqw);
        }
    }
}
