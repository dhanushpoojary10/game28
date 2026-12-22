using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Game28.Core;

namespace Game28.Game
{
    /// <summary>
    /// The dialog that tells the player what just happened at the table: a redeal and why, who asked for the trump and what it is, an overcall
    /// that cancels the face-down trump. It stays up for a few seconds with a shrinking timer, or until a tap, and the game
    /// waits for it, so nothing important flashes past. A card, when there is one, shows above the words.
    /// </summary>
    public sealed class EventSheet : Sheet
    {
        /// <summary>The dialog of the current build of the screens (it is rebuilt when the table theme changes).</summary>
        public static EventSheet Current;

        const float X0 = 59.4f, CW = 853.2f, CardScale = 0.78f;

        readonly TextMeshProUGUI eyebrow, title, body, hint;
        readonly SdfGraphic track, fill;
        CardView cardView;
        bool tapped;

        public EventSheet(Transform parent, ArtLibrary art) : base(parent, art, "Event", 0.62f)
        {
            Silent = true; // the event has its own sound
            var d = Themes.Current;
            MakeCardPanel(640f);

            eyebrow = SK.T(Panel, "", SK.Q(2.7f), d.Acc, X0, 59.4f, CW, 43.7f, TextAlignmentOptions.Midline, true, false, 22f, true);
            title = SK.T(Panel, "", SK.Q(5.4f), d.Fg, X0, 112f, CW, 96f, TextAlignmentOptions.Midline, false, true);
            title.enableAutoSizing = true;
            title.fontSizeMax = SK.Q(5.4f);
            title.fontSizeMin = SK.Q(3.4f);
            body = SK.T(Panel, "", SK.Q(3.5f), SK.Alpha(d.Fg, 0.86f), X0, 240f, CW, 230f, TextAlignmentOptions.Top, false);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.lineSpacing = 14f;
            track = SK.Rect(Panel, "Track", X0, 500f, CW, 10f, SK.Alpha(d.Fg, 0.14f), 999f);
            fill = SK.Rect(track.transform, "Fill", 0f, 0f, CW, 10f, d.Acc, 999f);
            hint = SK.T(Panel, "Tap to continue", SK.Q(2.5f), d.Dim, X0, 530f, CW, 40f, TextAlignmentOptions.Midline, false, false, 8f);

            // a tap anywhere closes it
            var tap = UIKit.Img(Root, "Tap", null, Color.clear, true);
            UIKit.Fill(tap.rectTransform);
            var b = tap.gameObject.AddComponent<Button>();
            b.targetGraphic = tap;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => tapped = true);
            Current = this;
        }

        protected override int Standing => RankTable;

        /// <summary>Shows the dialog and waits until the time is up or the player taps. <paramref name="quick"/> (a computer playing all seats) keeps it short.</summary>
        public IEnumerator Tell(string eyebrowText, string titleText, string message, Card? card, float seconds, bool quick = false)
        {
            if (quick) seconds = Mathf.Min(seconds, 0.6f);
            eyebrow.text = eyebrowText;
            title.text = titleText;
            body.text = message;

            if (cardView != null) { Object.Destroy(cardView.Rt.gameObject); cardView = null; }
            float bodyY = 240f, bodyH = 150f;
            if (card.HasValue)
            {
                cardView = CardView.Create(Panel, Art, card.Value, true);
                var rt = cardView.Rt;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, -232f);
                rt.localScale = Vector3.one * CardScale;
                rt.localRotation = Quaternion.identity;
                bodyY = 232f + CardView.H * CardScale + 26f;
                bodyH = 170f;
            }
            SK.Place(body.rectTransform, X0, bodyY, CW, bodyH);
            float trackY = bodyY + bodyH + 12f;
            SK.Place(track.rectTransform, X0, trackY, CW, 10f);
            SK.Place(hint.rectTransform, X0, trackY + 30f, CW, 40f);
            hint.gameObject.SetActive(!quick);
            SetPanelHeight(trackY + 30f + 40f + 54f);

            tapped = false;
            Show();
            float t = 0f;
            while (!tapped && t < seconds)
            {
                t += Time.unscaledDeltaTime;
                fill.rectTransform.sizeDelta = new Vector2(CW * Mathf.Clamp01(1f - t / seconds), 10f);
                yield return null;
            }
            Hide();
            if (cardView != null) { Object.Destroy(cardView.Rt.gameObject); cardView = null; }
            // a short, uneven beat before the computers carry on, so the table does not snap back the instant the dialog closes
            yield return Tw.Wait(quick ? 0.1f : Random.Range(0.5f, 0.95f));
        }
    }
}
