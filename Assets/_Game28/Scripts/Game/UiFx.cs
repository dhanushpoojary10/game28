using TMPro;
using UnityEngine;

namespace Game28.Game
{
    /// <summary>Two small motions the table screen reuses: a number that counts up to its new value, and a short scale punch.</summary>
    public static class UiFx
    {
        /// <summary>Counts the text from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public static Coroutine CountTo(TextMeshProUGUI t, int from, int to, System.Func<int, string> format = null)
        {
            if (t == null) return null;
            format = format ?? (v => v.ToString());
            if (from == to) { t.text = format(to); return null; }
            float dur = Mathf.Clamp(0.1f * Mathf.Abs(to - from), 0.12f, 0.6f);
            return Tw.Start(Tw.Run(dur, k =>
            {
                if (t != null) t.text = format(Mathf.RoundToInt(Mathf.LerpUnclamped(from, to, k)));
            }, Motion.OutCubic));
        }

        /// <summary>A quick scale-up and back, for a value that just changed.</summary>
        public static Coroutine Punch(RectTransform rt, float amount = 0.14f)
        {
            if (rt == null) return null;
            return Tw.Start(Tw.Run(0.32f, k =>
            {
                if (rt != null) rt.localScale = Vector3.one * (1f + amount * Mathf.Sin(k * Mathf.PI));
            }, Motion.OutCubic));
        }
    }
}
