using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>Easing curves and a spring, shared by every animation so the whole game moves the same way.</summary>
    public static class Motion
    {
        public static float OutCubic(float t) { t = 1f - t; return 1f - t * t * t; }
        public static float OutQuint(float t) { t = 1f - t; return 1f - t * t * t * t * t; }
        public static float InCubic(float t) => t * t * t;
        public static float InOutCubic(float t) => t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
        public static float InOutSine(float t) => 0.5f - 0.5f * Mathf.Cos(Mathf.PI * t);

        public static float OutBack(float t, float overshoot = 1.70158f)
        {
            float u = t - 1f;
            return 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
        }

        /// <summary>Critically damped or slightly underdamped spring. Keep one per animated value.</summary>
        public struct Spring
        {
            public float Value, Velocity, Target;
            public float Stiffness, Damping;

            public Spring(float value, float stiffness = 600f, float dampingRatio = 1f)
            {
                Value = Target = value;
                Velocity = 0f;
                Stiffness = stiffness;
                Damping = 2f * Mathf.Sqrt(stiffness) * dampingRatio;
            }

            public bool AtRest => Mathf.Abs(Value - Target) < 0.0005f && Mathf.Abs(Velocity) < 0.005f;

            /// <summary>Steps in small fixed slices so a slow frame cannot make the spring explode.</summary>
            public float Step(float dt)
            {
                dt = Mathf.Min(dt, 0.05f);
                const float h = 1f / 240f;
                for (float t = 0f; t < dt; t += h)
                {
                    float step = Mathf.Min(h, dt - t);
                    Velocity += (Stiffness * (Target - Value) - Damping * Velocity) * step;
                    Value += Velocity * step;
                }
                if (AtRest) { Value = Target; Velocity = 0f; }
                return Value;
            }
        }
    }

    /// <summary>
    /// Press feedback for every button: it dips to 0.94 quickly on press and springs back with a small overshoot on release,
    /// so a tap feels physical. Driven by one spring, no coroutines and no allocations.
    /// </summary>
    public sealed class ButtonMotion : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public const float PressedScale = 0.94f;
        Motion.Spring scale = new Motion.Spring(1f, 900f, 0.55f);
        bool down;

        public void OnPointerDown(PointerEventData e)
        {
            // a button that is switched off stays silent
            var sel = GetComponent<Selectable>();
            if (sel == null || sel.IsInteractable()) Fx.Button();
            Press();
        }

        void Press() { down = true; scale.Target = PressedScale; scale.Stiffness = 1400f; scale.Damping = 2f * Mathf.Sqrt(1400f) * 0.9f; }
        public void OnPointerUp(PointerEventData e) { Release(); }
        public void OnPointerExit(PointerEventData e) { Release(); }

        void Release()
        {
            if (!down) return;
            down = false;
            scale.Target = 1f;
            scale.Stiffness = 700f;
            scale.Damping = 2f * Mathf.Sqrt(700f) * 0.42f; // underdamped: a visible but small bounce
        }

        void OnDisable()
        {
            down = false;
            scale = new Motion.Spring(1f, 900f, 0.55f);
            transform.localScale = Vector3.one;
        }

        void Update()
        {
            if (scale.AtRest && !down) return;
            float s = scale.Step(Time.unscaledDeltaTime);
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
