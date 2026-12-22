using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>
    /// What tells the local player it is their turn: a glow under the hand, a thick breathing border and halo on the turn pill, two gold
    /// chevrons bobbing between the pill and the hand for as long as the turn lasts, a flash when it starts, and a short "YOUR TURN" chip
    /// that drops in and fades away. All in the theme's accent colour; the glows sit behind the cards and the text. The cue is
    /// switched on and off by <see cref="Set"/>; it fades in over 0.25 s and out over 0.2 s, and only draws while it is on.
    /// </summary>
    public sealed class TurnCue : MonoBehaviour
    {
        const float Period = 1.5f, FadeIn = 0.25f, FadeOut = 0.2f, TagSeconds = 1.3f;

        Image dockGlow, pillGlow;
        SdfGraphic pill, tagBg;
        RectTransform pillRt, tagRt;
        TextMeshProUGUI tagTxt;
        RectTransform chevRt;
        SdfGraphic[] chev = new SdfGraphic[4];
        CanvasGroup chevGroup;
        System.Func<bool> chevBlocked;
        float flashT = 1f;
        CanvasGroup tagGroup;
        Color borderColor;
        float borderWidth, level, tagT = -1f;
        bool on;

        static Sprite glowSprite;

        /// <summary>A soft ellipse that fades to nothing at its edge (white; tinted by the image).</summary>
        static Sprite Glow()
        {
            if (glowSprite != null) return glowSprite;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float a = 1f - d;
                    a = a * a * (3f - 2f * a);   // smooth falloff
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            glowSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return glowSprite;
        }

        static Image NewGlow(Transform parent, string name)
        {
            var rt = UIKit.NewRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Glow();
            img.raycastTarget = false;
            img.color = Color.clear;
            return img;
        }

        /// <param name="glowLayer">Behind the cards (above the felt).</param>
        /// <param name="tagLayer">Above the board, below nothing that matters: the chip is short-lived.</param>
        public static TurnCue Create(Transform glowLayer, Transform tagLayer, SdfGraphic pillBg, RectTransform pillBgRt, System.Func<bool> chevronsBlocked = null)
        {
            var go = UIKit.NewRect("TurnCue", glowLayer);
            var c = go.gameObject.AddComponent<TurnCue>();
            var d = Themes.Current;
            c.pill = pillBg;
            c.pillRt = pillBgRt;
            c.borderColor = pillBg.lineColor;
            c.borderWidth = pillBg.lineWidth;
            c.dockGlow = NewGlow(glowLayer, "DockGlow");
            L.Top(c.dockGlow.rectTransform, 50f, 178f, 170f, 92f);
            c.chevBlocked = chevronsBlocked;
            c.pillGlow = NewGlow(glowLayer, "PillGlow");

            // the chip: it drops in just above the pill, then fades into it
            c.tagBg = Sdf.Rounded(tagLayer, "YourTurnTag", d.Acc, L.C(1.2f));
            c.tagRt = c.tagBg.rectTransform;
            c.tagGroup = c.tagRt.gameObject.AddComponent<CanvasGroup>();
            c.tagGroup.blocksRaycasts = false;
            c.tagGroup.interactable = false;
            c.tagTxt = UIKit.Txt(c.tagRt, "Text", "YOUR TURN", L.C(2.8f), d.AccFg, FontStyles.Bold);
            c.tagTxt.characterSpacing = 18f;
            c.tagTxt.textWrappingMode = TextWrappingModes.NoWrap;
            UIKit.Fill(c.tagTxt.rectTransform);
            c.tagGroup.alpha = 0f;
            c.tagRt.gameObject.SetActive(false);

            // two chevrons pointing down at the hand, centred under the pill
            c.chevRt = UIKit.NewRect("YourTurnChevrons", tagLayer);
            c.chevRt.anchorMin = c.chevRt.anchorMax = new Vector2(0.5f, 1f);
            c.chevRt.sizeDelta = new Vector2(L.C(14f), L.C(10f));
            c.chevGroup = c.chevRt.gameObject.AddComponent<CanvasGroup>();
            c.chevGroup.blocksRaycasts = false;
            c.chevGroup.interactable = false;
            c.chevGroup.alpha = 0f;
            for (int i = 0; i < 4; i++)
            {
                int row = i / 2, arm = i % 2;
                var bar = Sdf.Rounded(c.chevRt, "Bar" + i, d.Acc, L.C(0.9f));
                var r = bar.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                r.sizeDelta = new Vector2(L.C(5.6f), L.C(1.8f));
                r.anchoredPosition = new Vector2(L.C(arm == 0 ? -2.3f : 2.3f), L.C(row == 0 ? 1.8f : -1.8f));
                r.localEulerAngles = new Vector3(0f, 0f, arm == 0 ? -35f : 35f);
                c.chev[i] = bar;
            }
            c.chevRt.gameObject.SetActive(false);
            return c;
        }

        /// <summary>Starts the cue (with the chip) or ends it. Calling it with the state it is already in does nothing.</summary>
        public void Set(bool active, bool withTag = true)
        {
            if (active == on) return;
            on = active;
            if (active && withTag) tagT = 0f;
            if (active) flashT = 0f;
        }

        public bool IsOn => on;

        void Update()
        {
            float target = on ? 1f : 0f;
            float speed = on ? 1f / FadeIn : 1f / FadeOut;
            level = Mathf.MoveTowards(level, target, Time.unscaledDeltaTime * speed);
            var d = Themes.Current;
            bool shown = level > 0.001f && pillRt != null && pillRt.gameObject.activeInHierarchy;

            dockGlow.gameObject.SetActive(shown);
            pillGlow.gameObject.SetActive(shown);
            if (shown)
            {
                float breath = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2f * Mathf.PI / Period - Mathf.PI * 0.5f));
                var gc = d.Acc;
                float flash = flashT < 1f ? (1f - flashT) * (1f - flashT) : 0f;   // a bright flash as the turn begins, easing away in 0.9 s
                gc.a = Mathf.Clamp01(level * (breath * 0.62f + flash * 0.5f));
                dockGlow.color = gc;
                gc.a = Mathf.Clamp01(level * (breath * 0.8f + flash * 0.4f));
                pillGlow.color = gc;
                // the halo follows the pill (its size changes with the text and the Ask chip)
                var pr = pillRt.rect;
                var prt = pillGlow.rectTransform;
                prt.anchorMin = pillRt.anchorMin; prt.anchorMax = pillRt.anchorMax; prt.pivot = pillRt.pivot;
                prt.sizeDelta = new Vector2(pr.width * 1.7f + L.C(10f), pr.height * 1.8f + L.C(10f));
                prt.anchoredPosition = pillRt.anchoredPosition + new Vector2((0.5f - pillRt.pivot.x) * pr.width, (0.5f - pillRt.pivot.y) * pr.height);

                var line = Color.Lerp(borderColor, d.Acc, level);
                line.a = Mathf.Lerp(borderColor.a, 1f, level);
                pill.SetLine(line, Mathf.Lerp(borderWidth, borderWidth * (2f + 1.6f * breath), level));
            }
            else if (!on && level <= 0.001f)
            {
                pill.SetLine(borderColor, borderWidth);
            }
            if (flashT < 1f) flashT = Mathf.Min(1f, flashT + Time.unscaledDeltaTime / 0.9f);
            UpdateChevrons();
            UpdateTag();
        }

        void UpdateChevrons()
        {
            bool show = level > 0.001f && pillRt != null && pillRt.gameObject.activeInHierarchy && !(chevBlocked != null && chevBlocked());
            if (chevRt.gameObject.activeSelf != show) chevRt.gameObject.SetActive(show);
            if (!show) return;
            chevGroup.alpha = level;
            float t = Time.unscaledTime * 2f * Mathf.PI / 0.9f;
            float bob = Mathf.Sin(t) * L.C(0.9f);
            // the two chevrons take turns: the nearer one brightens as the farther one fades, like an arrow pouring down
            float a0 = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(t - 0.8f)), a1 = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(t));
            for (int i = 0; i < 4; i++) { var c = Themes.Current.Acc; c.a = i < 2 ? a0 : a1; chev[i].color = c; }
            chevRt.anchoredPosition = new Vector2(pillRt.anchoredPosition.x, pillRt.anchoredPosition.y - pillRt.rect.height * 0.5f - L.C(6.5f) + bob);
        }

        void UpdateTag()
        {
            if (tagT < 0f)
            {
                if (tagRt.gameObject.activeSelf) tagRt.gameObject.SetActive(false);
                return;
            }
            if (!on) { tagT = -1f; return; }
            tagT += Time.unscaledDeltaTime;
            if (tagT >= TagSeconds) { tagT = -1f; return; }
            if (!tagRt.gameObject.activeSelf) tagRt.gameObject.SetActive(true);
            float k = tagT / TagSeconds;
            float a = k < 0.18f ? k / 0.18f : k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f;
            tagGroup.alpha = Mathf.Clamp01(a);
            // placed just above the pill, dropping 3 cqw into place and sinking a little as it fades
            float w = tagTxt.GetPreferredValues(tagTxt.text).x + L.C(8f);
            tagRt.anchorMin = tagRt.anchorMax = pillRt.anchorMin;
            tagRt.pivot = new Vector2(0.5f, 0f);
            tagRt.sizeDelta = new Vector2(w, L.C(6.2f));
            float drop = k < 0.18f ? Mathf.Lerp(L.C(3f), 0f, k / 0.18f) : k > 0.7f ? -L.C(2.4f) * ((k - 0.7f) / 0.3f) : 0f;
            float top = pillRt.anchoredPosition.y + (1f - pillRt.pivot.y) * pillRt.rect.height;
            tagRt.anchoredPosition = new Vector2(pillRt.anchoredPosition.x, top + L.C(1.6f) + drop);
        }
    }
}
