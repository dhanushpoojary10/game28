using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Game28.Game
{
    /// <summary>CSS timing functions, so the start screen eases exactly as the design artifact does.</summary>
    public static class CssEase
    {
        public readonly struct Bez
        {
            readonly float x1, y1, x2, y2;

            public Bez(float x1, float y1, float x2, float y2) { this.x1 = x1; this.y1 = y1; this.x2 = x2; this.y2 = y2; }

            static float Cubic(float a, float b, float s) { float u = 1f - s; return 3f * u * u * s * a + 3f * u * s * s * b + s * s * s; }
            static float Slope(float a, float b, float s) { float u = 1f - s; return 3f * u * u * a + 6f * u * s * (b - a) + 3f * s * s * (1f - b); }

            /// <summary>Output for a time fraction 0..1 (the curve may overshoot 1, as the artifact's springs do).</summary>
            public float At(float x)
            {
                if (x <= 0f) return 0f;
                if (x >= 1f) return 1f;
                float s = x;
                for (int i = 0; i < 8; i++)
                {
                    float e = Cubic(x1, x2, s) - x;
                    if (Mathf.Abs(e) < 1e-5f) break;
                    float d = Slope(x1, x2, s);
                    if (Mathf.Abs(d) < 1e-5f) break;
                    s = Mathf.Clamp01(s - e / d);
                }
                // bisection polish for flat spots
                float lo = 0f, hi = 1f;
                if (Mathf.Abs(Cubic(x1, x2, s) - x) > 1e-3f)
                {
                    for (int i = 0; i < 20; i++)
                    {
                        s = 0.5f * (lo + hi);
                        if (Cubic(x1, x2, s) < x) lo = s; else hi = s;
                    }
                }
                return Cubic(y1, y2, s);
            }
        }

        public static readonly Bez Linear = new Bez(0f, 0f, 1f, 1f);
        public static readonly Bez Ease = new Bez(0.25f, 0.1f, 0.25f, 1f);
        public static readonly Bez EaseInOut = new Bez(0.42f, 0f, 0.58f, 1f);
        public static readonly Bez EaseIn = new Bez(0.42f, 0f, 1f, 1f);
        public static readonly Bez Settle = new Bez(0.2f, 0.8f, 0.2f, 1f);          // cubic-bezier(.2,.8,.2,1)
        public static readonly Bez Curtain = new Bez(0.7f, 0f, 0.2f, 1f);           // cubic-bezier(.7,0,.2,1)
        public static readonly Bez Deal = new Bez(0.3f, 1.35f, 0.5f, 1f);           // cubic-bezier(.3,1.35,.5,1)
        public static readonly Bez Pop = new Bez(0.3f, 1.6f, 0.5f, 1f);             // cubic-bezier(.3,1.6,.5,1)
    }

    /// <summary>
    /// One animated value as a CSS keyframe animation: delay, duration, the same timing function on every step, and either one run
    /// (held at its first value before the delay and its last value after, like fill-mode both) or an endless loop. Allocation-free.
    /// </summary>
    public sealed class Track
    {
        readonly float[] times, values;
        readonly CssEase.Bez ease;
        readonly float delay, duration;
        readonly bool loop, alternate, holdBefore, holdAfter;

        public Track(float delay, float duration, CssEase.Bez ease, float[] times, float[] values, bool loop = false, bool alternate = false, bool holdBefore = true, bool holdAfter = true)
        {
            this.delay = delay; this.duration = duration; this.ease = ease; this.times = times; this.values = values;
            this.loop = loop; this.alternate = alternate; this.holdBefore = holdBefore; this.holdAfter = holdAfter;
        }

        /// <summary>A two-key run from <paramref name="a"/> to <paramref name="b"/>.</summary>
        public static Track FromTo(float delay, float duration, CssEase.Bez ease, float a, float b)
        {
            return new Track(delay, duration, ease, new[] { 0f, 1f }, new[] { a, b });
        }

        /// <summary>A looping animation with the keyframes at the given times (0..1 of the duration).</summary>
        public static Track Loop(float delay, float duration, CssEase.Bez ease, float[] times, float[] values, bool alternate = false)
        {
            return new Track(delay, duration, ease, times, values, true, alternate, false, false);
        }

        /// <summary>The value at <paramref name="time"/> seconds; <paramref name="outside"/> is returned when the animation is not running and holds nothing.</summary>
        public float At(float time, float outside = 0f)
        {
            float local = time - delay;
            if (local < 0f) return holdBefore ? values[0] : outside;
            float p;
            if (loop)
            {
                float n = Mathf.Floor(local / duration);
                p = (local - n * duration) / duration;
                if (alternate && ((int)n & 1) == 1) p = 1f - p;
            }
            else
            {
                if (local >= duration) return holdAfter ? values[values.Length - 1] : outside;
                p = local / duration;
            }
            int last = times.Length - 1;
            if (p <= times[0]) return values[0];
            for (int i = 0; i < last; i++)
            {
                if (p < times[i + 1])
                {
                    float k = (p - times[i]) / (times[i + 1] - times[i]);
                    return Mathf.LerpUnclamped(values[i], values[i + 1], ease.At(k));
                }
            }
            return values[last];
        }
    }

    /// <summary>
    /// Press, release and hover feedback for the start screen's controls, driven by two springs. <see cref="Apply"/> receives
    /// (press 0..1, hover 0..1) and moves whatever the control moves. The pointer-down sound and haptic play unless the control is switched off.
    /// </summary>
    public sealed class MenuPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public Action<float, float> Apply;
        public bool Interactable = true;
        Motion.Spring press = new Motion.Spring(0f, 1200f, 1f);
        Motion.Spring hover = new Motion.Spring(0f, 700f, 1f);

        public void OnPointerDown(PointerEventData e)
        {
            if (!Interactable) return;
            press.Target = 1f;
            Fx.Button();
        }

        public void OnPointerUp(PointerEventData e) { press.Target = 0f; }
        public void OnPointerEnter(PointerEventData e) { if (Interactable && e.pointerId == -1) hover.Target = 1f; }

        public void OnPointerExit(PointerEventData e)
        {
            press.Target = 0f;
            hover.Target = 0f;
        }

        void OnDisable()
        {
            press = new Motion.Spring(0f, 1200f, 1f);
            hover = new Motion.Spring(0f, 700f, 1f);
            Apply?.Invoke(0f, 0f);
        }

        void Update()
        {
            if (press.AtRest && hover.AtRest) return;
            float dt = Time.unscaledDeltaTime;
            Apply?.Invoke(Mathf.Clamp(press.Step(dt), -0.1f, 1.1f), hover.Step(dt));
        }
    }
}
