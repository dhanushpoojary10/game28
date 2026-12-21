using UnityEngine;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>
    /// A calm "look here" for a button that has just appeared (the Ask for trump chip, the Skip to result pill). Everything
    /// stays inside the button's own outline, so it never spills onto the cards around it: the button pops in with a small overshoot and a
    /// quick light wash, and the skip pill keeps a slow pulse on its gold outline for as long as it shows. It starts again each time the
    /// button is switched on. The wash and the pulse run through a CanvasGroup in a canvas of their own, so the motion never rebuilds the
    /// layer the button is in.
    /// </summary>
    public sealed class AttentionGlow : MonoBehaviour
    {
        const float Breath = 1.7f;                       // seconds for the outline to brighten and dim once
        const float PopTime = 0.4f;

        RectTransform rt;
        CanvasGroup fxGroup;
        SdfGraphic edge;
        float shownAt;
        bool pulse, calm, popDone, built, quiet;

        /// <summary>Adds the effect to a button that is already built. <paramref name="pulse"/> keeps a slow outline pulse going while it shows; without it the button only pops in with a wash.</summary>
        public static AttentionGlow Add(Button button, bool pulse)
        {
            var a = button.gameObject.AddComponent<AttentionGlow>();
            a.Build(button, pulse);
            return a;
        }

        /// <summary>A dimmer pulse for a button that offers something to finish rather than something to do (a lost round).</summary>
        public void SetCalm(bool on)
        {
            if (calm == on) return;
            calm = on;
        }

        void Build(Button b, bool withPulse)
        {
            rt = (RectTransform)transform;
            pulse = withPulse;
            var back = b.targetGraphic as SdfGraphic;
            bool plaque = back != null && back.shape == SdfShape.Plaque;
            float radius = back != null ? (plaque ? back.prm.x * 0.9f : back.prm.x) : 30f;

            var fx = UIKit.NewRect("AttentionFx", rt);
            UIKit.Fill(fx);
            var canvas = fx.gameObject.AddComponent<Canvas>();
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 |
                                              AdditionalCanvasShaderChannels.TexCoord3;
            fxGroup = fx.gameObject.AddComponent<CanvasGroup>();
            fxGroup.blocksRaycasts = false;
            fxGroup.alpha = 0f;

            // the pulse is a bright outline; the wash is a pale fill over the whole button
            var fill = pulse ? Color.clear : new Color(1f, 0.97f, 0.88f, 0.62f);
            var line = pulse ? Theme.GoldBright : Color.clear;
            float lineW = pulse ? 4f : 0f;
            edge = plaque
                ? Sdf.Plaque(fx, "Edge", fill, line, lineW, back.prm.x)
                : Sdf.Rounded(fx, "Edge", fill, radius, line, lineW);
            UIKit.Fill(edge.rectTransform);
            built = true;
            Restart();
        }

        void Restart()
        {
            shownAt = Time.unscaledTime;
            popDone = false;
            quiet = false;
            Tick(0f);
        }

        void OnEnable()
        {
            if (built) Restart();
        }

        void Update()
        {
            if (!built || (quiet && popDone)) return;
            Tick(Time.unscaledTime - shownAt);
        }

        void Tick(float t)
        {
            // the pop: it grows in with a small overshoot, then the press feedback owns the scale again
            if (!popDone)
            {
                if (t >= PopTime) { popDone = true; rt.localScale = Vector3.one; }
                else
                {
                    float s = 0.8f + 0.2f * Motion.OutBack(t / PopTime, 2.4f);
                    rt.localScale = new Vector3(s, s, 1f);
                }
            }

            float fade = Mathf.Clamp01(t / 0.08f);                   // starts clear, so the first frame never flashes a half-built shape
            float flash = Mathf.Exp(-t * 4.5f);                      // a bright moment as it appears
            if (pulse)
            {
                float breath = 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI * 2f / Breath);   // 0 to 1 and back, starting at 0
                float body = calm ? 0.55f : 1f;
                fxGroup.alpha = Mathf.Clamp01(fade * body * (Mathf.Lerp(0.45f, 1f, breath) + 0.4f * flash));
            }
            else
            {
                bool done = t > 1.4f;
                fxGroup.alpha = done ? 0f : fade * flash;
                quiet = done;
            }
        }
    }
}
