using System;
using System.Collections.Generic;
using System.Linq;
using Game28.Core;
using UnityEngine;

namespace Game28.Game
{
    /// <summary>The player's fan of cards at the bottom of the screen.</summary>
    public sealed class HandView : MonoBehaviour
    {
        public RectTransform Rt { get; private set; }
        public readonly List<CardView> Cards = new List<CardView>();
        public Action<CardView> OnChosen;

        ArtLibrary art;

        public static HandView Create(Transform parent, ArtLibrary art)
        {
            var rt = UIKit.NewRect("Hand", parent);
            UIKit.Fill(rt);
            var hv = rt.gameObject.AddComponent<HandView>();
            hv.Rt = rt;
            hv.art = art;
            return hv;
        }

        public void Clear()
        {
            foreach (var c in Cards)
                if (c != null) Destroy(c.gameObject);
            Cards.Clear();
        }

        /// <summary>
        /// Replaces the hand. New cards slide up from below the screen when <paramref name="deal"/> is true. <paramref name="faceDown"/> is this
        /// player's own face-down trump card: it stays in the hand, at the right end, as a marked card back.
        /// </summary>
        public void SetCards(IEnumerable<Card> cards, bool faceUp, bool deal, Card? faceDown = null)
        {
            var wanted = cards.OrderBy(c => (int)c.Suit).ThenByDescending(c => c.Strength).ToList();
            if (faceDown.HasValue) { wanted.RemoveAll(c => c == faceDown.Value); wanted.Add(faceDown.Value); }
            var keep = new List<CardView>();
            foreach (var card in wanted)
            {
                var existing = Cards.FirstOrDefault(c => c != null && c.Card == card);
                if (existing != null)
                {
                    keep.Add(existing);
                    continue;
                }
                var cv = CardView.Create(Rt, art, card, faceUp);
                cv.OnChosen = v => OnChosen?.Invoke(v);
                cv.Rt.anchoredPosition = new Vector2(0, -L.C(30f));
                if (deal) cv.Group.alpha = 0f;
                keep.Add(cv);
            }
            foreach (var c in Cards)
                if (c != null && !keep.Contains(c)) Destroy(c.gameObject);
            Cards.Clear();
            Cards.AddRange(keep);
            foreach (var c in Cards) c.SetMarked(faceDown.HasValue && c.Card == faceDown.Value);
            Layout(true, deal);
        }

        public CardView Find(Card card) => Cards.FirstOrDefault(c => c != null && c.Card == card);

        public void Release(CardView cv)
        {
            Cards.Remove(cv);
            Layout(true, false);
        }

        /// <summary>
        /// The artifact's fan: card i of n sits at x = 50 + o * pitch cqw and y = 184 + o^2 * .75 cqw (o is the offset from the middle),
        /// tilted o * 5 degrees, with playable cards lifted 5 cqw. Pitch and tilt tighten for 7 or 8 cards so the fan stays on screen.
        /// </summary>
        public void Layout(bool animated, bool deal)
        {
            int n = Cards.Count;
            float mid = (n - 1) * 0.5f;
            float pitch = n > 1 ? Mathf.Min(12.6f, 71f / (n - 1)) : 0f;
            float tilt = n > 1 ? Mathf.Min(5f, 12.5f / mid) : 0f;
            for (int i = 0; i < n; i++)
            {
                var c = Cards[i];
                float o = i - mid;
                float lift = c.Mode == CardView.State.Playable ? 5f : 0f;
                float cx = 50f + o * pitch;
                float cy = 184f + o * o * 0.75f - lift;
                var pos = new Vector2((cx - 50f) * L.Cqw, (L.StageH - cy) * L.Cqw);
                float rot = -o * tilt;
                c.HomePos = pos;
                c.HomeRot = rot;
                c.HomeScale = 1f;
                c.Rt.SetSiblingIndex(i);
                if (deal)
                {
                    float delay = i * 0.055f;
                    c.MoveLocal(pos, rot, 1f, 0.5f, delay);
                    if (c.Group.alpha < 0.99f) Tw.Start(FadeIn(c, delay));
                }
                else if (animated) c.MoveLocal(pos, rot, 1f, 0.28f);
                else
                {
                    c.Rt.anchoredPosition = pos;
                    c.Rt.localEulerAngles = new Vector3(0, 0, rot);
                    c.Rt.localScale = Vector3.one;
                    c.Group.alpha = 1f;
                }
            }
        }

        static System.Collections.IEnumerator FadeIn(CardView c, float delay)
        {
            yield return Tw.Wait(delay);
            if (c == null) yield break;
            yield return Tw.Run(0.2f, k => { if (c != null) c.Group.alpha = k; });
        }

        /// <summary>Playable cards lift and glow, the rest dim. Pass null to show every card normally.</summary>
        public void SetLegal(ICollection<Card> legal)
        {
            foreach (var c in Cards)
            {
                if (c == null) continue;
                if (legal == null) c.SetMode(CardView.State.Normal);
                else c.SetMode(legal.Contains(c.Card) ? CardView.State.Playable : CardView.State.Dimmed);
            }
            Layout(true, false);
        }
    }
}
