using System;
using Game28.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>
    /// One playing card in the Velvet Room look: the pre-drawn face sprite (card_S_J and so on) drawn by the SDF shader, two soft drop
    /// shadows under it, and two gold glows that fade in for a playable or winning card. The dim state (brightness .55, saturation .6)
    /// and the glows ease with springs, so nothing snaps. Cards are 23 cqw wide (the artifact's hand size) and scaled for the trick.
    /// </summary>
    public sealed class CardView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
    {
        public const float W = 23f * L.Cqw, H = W * 1.4f;
        public static string BackKey = "back_artdeco";

        public enum State { Normal, Playable, Dimmed }

        public Card Card { get; private set; }
        public bool IsFaceUp { get; private set; }
        public RectTransform Rt { get; private set; }
        public CanvasGroup Group { get; private set; }
        public State Mode { get; private set; }
        /// <summary>This player's own trump card (it is face down on the table), kept in the hand face up with a gold outline and a TRUMP ribbon.</summary>
        public bool Marked { get; private set; }
        public Action<CardView> OnChosen;

        public Vector2 HomePos;
        public float HomeRot;
        public float HomeScale = 1f;

        SdfGraphic shadowA, shadowB, glowA, glowB, face, back;
        Motion.Spring glow = new Motion.Spring(0f, 260f, 1f);
        Motion.Spring glowBig = new Motion.Spring(0f, 200f, 1f);
        Motion.Spring dim = new Motion.Spring(0f, 260f, 1f);
        bool winner;
        GameObject markObj;
        Vector2 pressPos;
        bool dragging;
        Coroutine anim;

        public static CardView Create(Transform parent, ArtLibrary art, Card card, bool faceUp)
        {
            var rt = UIKit.NewRect("Card " + card.Id, parent);
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(W, H);
            var cv = rt.gameObject.AddComponent<CardView>();
            cv.Build(art, card, faceUp);
            return cv;
        }

        /// <summary>Art key of a face sprite, e.g. card_S_J (suit letter S/H/C/D, rank label J/9/A/10/K/Q/8/7).</summary>
        public static string FaceKey(Card c)
        {
            char s = c.Suit == Suit.Spades ? 'S' : c.Suit == Suit.Hearts ? 'H' : c.Suit == Suit.Clubs ? 'C' : 'D';
            return Themes.Current.Key + "_card_" + s + "_" + c.RankLabel;
        }

        static readonly Color GlowColor = new Color(0.886f, 0.714f, 0.353f, 1f); // the artifact's --acc

        SdfGraphic Shadow(string name, Color color, float blurCq, float offsetCq)
        {
            float blur = L.C(blurCq);
            var g = Sdf.Shadow(Rt, name, color, blur, new Vector2(W, H), W * 0.068f);
            var r = g.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(W + 2f * (blur + 4f), H + 2f * (blur + 4f));
            r.anchoredPosition = new Vector2(0f, -L.C(offsetCq));
            return g;
        }

        void Build(ArtLibrary art, Card card, bool faceUp)
        {
            Rt = (RectTransform)transform;
            Group = gameObject.AddComponent<CanvasGroup>();
            Card = card;

            // drop-shadow(0 .3cqw .3cqw rgba(0,0,0,.45)) drop-shadow(0 1.4cqw 2cqw rgba(0,0,0,.4)); a CSS filter's blur is a standard deviation, so the
            // shader's blur (half-width of the fade) is twice the CSS value
            shadowB = Shadow("ShadowSoft", new Color(0, 0, 0, 0.6f), 4f, 1.4f);   // stronger shadows lift the cards off the darker table
            shadowA = Shadow("ShadowTight", new Color(0, 0, 0, 0.6f), 0.6f, 0.3f);
            glowB = Shadow("GlowWide", new Color(GlowColor.r, GlowColor.g, GlowColor.b, 0f), 3.2f, 0f);
            glowA = Shadow("GlowEdge", new Color(GlowColor.r, GlowColor.g, GlowColor.b, 0f), 1.0f, 0f);

            face = Sdf.Card(Rt, "Face", art != null ? art.Get(FaceKey(card)) : null);
            UIKit.Fill(face.rectTransform);
            face.raycastTarget = true;
            back = Sdf.Card(Rt, "Back", art != null ? art.Get(BackKey) : null);
            UIKit.Fill(back.rectTransform);
            back.raycastTarget = true;
            SetFaceUp(faceUp);
        }

        public void SetFaceUp(bool up)
        {
            IsFaceUp = up;
            face.gameObject.SetActive(up);
            back.gameObject.SetActive(!up);
        }

        /// <summary>
        /// Marks the card as the player's own trump: it stays face up (you know what it is), with a gold outline and a TRUMP ribbon, and it is
        /// not greyed out even while it cannot be played. Unmarking removes both.
        /// </summary>
        public void SetMarked(bool on)
        {
            if (Marked == on) return;
            Marked = on;
            SetFaceUp(true);
            if (on && markObj == null)
            {
                var root = UIKit.NewRect("Mark", Rt);
                UIKit.Fill(root);
                var ring = Sdf.Rounded(root, "Ring", Color.clear, W * 0.068f, Theme.Gold, L.C(0.6f));
                UIKit.Fill(ring.rectTransform);
                var rib = Sdf.Rounded(root, "Ribbon", Theme.Gold, L.C(0.9f));
                var r = rib.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
                r.pivot = new Vector2(0.5f, 0f);
                r.sizeDelta = new Vector2(W * 0.86f, L.C(4.8f));
                r.anchoredPosition = new Vector2(0f, L.C(1.4f));
                var t = UIKit.Txt(rib.transform, "Mark", "TRUMP", L.C(2.9f), Theme.OnGold, FontStyles.Bold | FontStyles.UpperCase);
                t.characterSpacing = 10f;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                UIKit.Fill(t.rectTransform);
                markObj = root.gameObject;
            }
            if (markObj != null) markObj.SetActive(on);
            dim.Target = Mode == State.Dimmed && !Marked ? 1f : 0f;
        }

        public void SetMode(State mode)
        {
            Mode = mode;
            if (!winner)
            {
                glow.Target = mode == State.Playable ? 1f : 0f;
                glowBig.Target = mode == State.Playable ? 0.55f : 0f;   // playable cards glow wide as well as along the edge
            }
            dim.Target = mode == State.Dimmed && !Marked ? 1f : 0f; // your own trump card is never greyed out
        }

        public void SetWinner(bool on)
        {
            winner = on;
            glow.Target = on || Mode == State.Playable ? 1f : 0f;
            glowBig.Target = on ? 1f : 0f;
        }

        static void SetAlpha(SdfGraphic g, float a)
        {
            var c = g.color;
            if (Mathf.Abs(c.a - a) < 0.002f) return;
            c.a = a;
            g.color = c;
        }

        void Update()
        {
            if (glow.AtRest && glowBig.AtRest && dim.AtRest) return;
            float dt = Time.unscaledDeltaTime;
            float g1 = glow.Step(dt), g2 = glowBig.Step(dt), d = dim.Step(dt);
            SetAlpha(glowA, Mathf.Clamp01(g1));
            SetAlpha(glowB, Mathf.Clamp01(g2));
            // brightness 1 -> .55 and saturation 1 -> .6 as the card dims
            face.SetPrm(Mathf.Lerp(1f, 0.4f, d), Mathf.Lerp(1f, 0.5f, d));
            back.SetPrm(Mathf.Lerp(1f, 0.4f, d), Mathf.Lerp(1f, 0.6f, d));
        }

        // ------------------------------------------------------------------ input

        public void OnPointerDown(PointerEventData e)
        {
            if (Mode != State.Playable) return;
            pressPos = e.position;
            dragging = false;
            Fx.CardPickup();
        }

        public void OnDrag(PointerEventData e)
        {
            if (Mode != State.Playable) return;
            if ((e.position - pressPos).magnitude > 14f) dragging = true;
            if (dragging)
            {
                Tw.Stop(anim);
                Rt.position += (Vector3)e.delta;
            }
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (Mode != State.Playable)
            {
                if (Marked) OnChosen?.Invoke(this); // tapping the face-down trump explains why it cannot be played yet
                return;
            }
            float dy = e.position.y - pressPos.y;
            if (!dragging || dy > Screen.height * 0.06f) OnChosen?.Invoke(this);
            else MoveLocal(HomePos, HomeRot, HomeScale, 0.18f);
            dragging = false;
        }

        // -------------------------------------------------------------- animation

        /// <summary>Animates in the parent's local space (used for the hand fan).</summary>
        public Coroutine MoveLocal(Vector2 pos, float rot, float scale, float duration, float delay = 0f)
        {
            Tw.Stop(anim);
            anim = Tw.Start(MoveLocalRoutine(pos, rot, scale, duration, delay));
            return anim;
        }

        System.Collections.IEnumerator MoveLocalRoutine(Vector2 pos, float rot, float scale, float duration, float delay)
        {
            if (delay > 0f) yield return Tw.Wait(delay);
            if (this == null) yield break;
            Vector2 p0 = Rt.anchoredPosition;
            float r0 = Rt.localEulerAngles.z;
            float s0 = Rt.localScale.x;
            yield return Tw.Run(duration, k =>
            {
                if (this == null) return;
                Rt.anchoredPosition = Vector2.LerpUnclamped(p0, pos, k);
                Rt.localEulerAngles = new Vector3(0, 0, Mathf.LerpAngle(r0, rot, Mathf.Clamp01(k)));
                float s = Mathf.LerpUnclamped(s0, scale, k);
                Rt.localScale = new Vector3(s, s, 1f);
            }, Motion.OutQuint);
        }

        /// <summary>Animates in world space (used to fly between the hand, the table and the seats).</summary>
        public Coroutine Fly(Vector3 worldPos, float rot, float scale, float duration, Func<float, float> ease = null)
        {
            Tw.Stop(anim);
            anim = Tw.Start(FlyRoutine(worldPos, rot, scale, duration, ease));
            return anim;
        }

        System.Collections.IEnumerator FlyRoutine(Vector3 worldPos, float rot, float scale, float duration, Func<float, float> ease)
        {
            Vector3 p0 = Rt.position;
            float r0 = Rt.eulerAngles.z;
            float s0 = Rt.localScale.x;
            // a slight arc: the card rises a little in the middle of the flight, like a hand throwing it
            Vector3 mid = (worldPos - p0);
            float arc = Mathf.Min(mid.magnitude * 0.08f, 60f * Rt.lossyScale.x);
            yield return Tw.Run(duration, k =>
            {
                if (this == null) return;
                float lin = Mathf.Clamp01(k);
                Rt.position = Vector3.LerpUnclamped(p0, worldPos, k) + new Vector3(0f, Mathf.Sin(lin * Mathf.PI) * arc, 0f);
                Rt.eulerAngles = new Vector3(0, 0, Mathf.LerpAngle(r0, rot, lin));
                float s = Mathf.LerpUnclamped(s0, scale, k);
                Rt.localScale = new Vector3(s, s, 1f);
            }, ease ?? Motion.OutCubic);
        }

        public Coroutine FadeOut(float duration)
        {
            return Tw.Start(Tw.Run(duration, k => { if (this != null) Group.alpha = 1f - k; }));
        }
    }
}
