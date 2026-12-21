using TMPro;
using UnityEngine;

namespace Game28.Game
{
    /// <summary>
    /// What a player has said in the bidding, as a small pill sitting on the top rim of their avatar: the bid (the highest one in brass),
    /// Pass (muted), or a soft pulsing "..." while it is their turn. It is drawn on the seat so nobody has to read a list, and it goes away
    /// when the bidding is over.
    /// </summary>
    public sealed class BidBadge : MonoBehaviour
    {
        public enum Kind { Top, Bid, Pass, Thinking }

        SdfGraphic bg;
        TextMeshProUGUI label;
        CanvasGroup group;
        RectTransform rt;
        Kind kind;
        float pop = 1f, shown;

        /// <summary>True while a badge is showing (the seat's card fan steps aside for it).</summary>
        public bool Visible { get; private set; }

        /// <summary>The pill sits on the top edge of <paramref name="avatar"/>, centred.</summary>
        public static BidBadge Create(RectTransform avatar)
        {
            var r = UIKit.NewRect("BidBadge", avatar);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
            r.pivot = new Vector2(0.5f, 0.35f);
            r.anchoredPosition = Vector2.zero;
            var b = r.gameObject.AddComponent<BidBadge>();
            b.rt = r;
            b.group = r.gameObject.AddComponent<CanvasGroup>();
            b.group.blocksRaycasts = false;
            b.group.interactable = false;
            b.bg = Sdf.Rounded(r, "Bg", Color.black, 999f, Color.clear, 0f);
            UIKit.Fill(b.bg.rectTransform);
            b.bg.raycastTarget = false;
            b.label = UIKit.Txt(r, "Text", "", L.C(2.9f), Color.white, FontStyles.Bold);
            b.label.textWrappingMode = TextWrappingModes.NoWrap;
            UIKit.Fill(b.label.rectTransform);
            r.gameObject.SetActive(false);
            return b;
        }

        public void Set(Kind k, string text)
        {
            var d = Themes.Current;
            bool changed = !Visible || kind != k || label.text != text;
            kind = k;
            Visible = true;
            gameObject.SetActive(true);
            label.text = text;
            Color fill, line, ink;
            switch (k)
            {
                case Kind.Top: fill = d.Acc; line = d.Acc; ink = d.AccFg; break;
                case Kind.Bid: fill = SK.Mix(d.Sheet, d.Fg, 0.14f); line = SK.Alpha(d.Fg, 0.55f); ink = d.Fg; break;
                case Kind.Pass: fill = SK.Alpha(d.Sheet, 0.78f); line = SK.Alpha(d.Fg, 0.22f); ink = SK.Alpha(d.Fg, 0.62f); break;
                default: fill = SK.Alpha(d.Sheet, 0.7f); line = SK.Alpha(d.Acc, 0.7f); ink = d.Acc; break;
            }
            bg.Set(fill, line, 3f);
            label.color = ink;
            float w = Mathf.Max(L.C(k == Kind.Thinking ? 6.5f : 8.5f), label.GetPreferredValues(text).x + L.C(3.6f));
            rt.sizeDelta = new Vector2(w, L.C(4.6f));
            if (changed && k != Kind.Thinking) pop = 0f; // a real answer pops in
        }

        public void Clear()
        {
            Visible = false;
            if (this != null) gameObject.SetActive(false);
        }

        void Update()
        {
            if (!Visible) return;
            pop = Mathf.Min(1f, pop + Time.unscaledDeltaTime * 5f);
            float s = Motion.OutBack(pop, 1.6f);
            rt.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, s);
            shown = Mathf.Min(1f, shown + Time.unscaledDeltaTime * 6f);
            float a = shown;
            if (kind == Kind.Thinking) a *= 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f)); // breathing "..."
            group.alpha = a;
        }

        void OnEnable() { shown = 0f; }
    }
}
