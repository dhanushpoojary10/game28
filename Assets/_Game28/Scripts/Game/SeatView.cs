using Game28.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>Where a seat sits on the table and where its face-down trump card lies, all in artifact cqw.</summary>
    public struct SeatSpec
    {
        public Vector2 Avatar;      // centre of the avatar when no bid tag is shown
        public float FanX;          // left offset of the card fan behind the avatar, in cqw (artifact: 9, 8, -3)
        public Vector2 TrumpCard;   // centre of the face-down trump card
        public float TrumpRot;      // its tilt in degrees (artifact: 14)
        public float BubbleSide;    // +1 bubble to the right of the avatar, -1 to the left
    }

    /// <summary>
    /// A player at the table, drawn like the artifact: 12 cqw avatar with a team ring, a dark ring and a soft shadow, a fan of up to three
    /// face-down cards behind it, a square name chip and a brass bid tag for the bidder. The bidder's hidden trump is a real face-down card
    /// lying on the table. Seat 0 (you) has no avatar here: the "Your turn" pill draws it, and this object only supplies positions.
    /// </summary>
    public sealed class SeatView : MonoBehaviour
    {
        public int Seat { get; private set; }
        public RectTransform Rt { get; private set; }
        public RectTransform AvatarRt { get; private set; }

        ArtLibrary art;
        SeatSpec spec;
        SdfGraphic portraitDisc;
        TextMeshProUGUI initialTxt;
        Sprite defaultPortrait;
        Color team;
        TextMeshProUGUI nameTxt, tagTxt, bubbleTxt;
        SdfGraphic nameChip, tagChip, bubbleBg;
        readonly RectTransform[] fan = new RectTransform[3];
        RectTransform bubble, bubbleTail, dealerRt;
        CanvasGroup bubbleGroup;
        Coroutine bubbleRoutine;
        Motion.Spring lift = new Motion.Spring(0f, 300f, 1f);
        float baseY;

        // trump card
        RectTransform trumpRoot, trumpLabelRt;
        SdfGraphic trumpBack, trumpShadow, trumpFace;
        TextMeshProUGUI trumpLabel;
        bool chipOpen;

        public static SeatView Create(Transform parent, ArtLibrary art, int seat, Sprite portrait, Color team, SeatSpec spec, bool drawsAvatar)
        {
            var rt = UIKit.NewRect("Seat " + seat, parent);
            var sv = rt.gameObject.AddComponent<SeatView>();
            sv.Build(art, seat, portrait, team, spec, drawsAvatar);
            return sv;
        }

        void Build(ArtLibrary a, int seat, Sprite portrait, Color teamColor, SeatSpec s, bool drawsAvatar)
        {
            art = a;
            Seat = seat;
            team = teamColor;
            spec = s;
            Rt = (RectTransform)transform;
            baseY = s.Avatar.y;
            L.Top(Rt, s.Avatar.x, s.Avatar.y, 12f, 12f);
            AvatarRt = Rt;

            if (drawsAvatar)
            {
                BuildFan();
                BuildAvatar(portrait);
                BuildChips();
                dealerRt = DealerBadge.Create(Rt, 4.6f);
                dealerRt.anchoredPosition = new Vector2(-L.C(5.6f), -L.C(4.6f)); // lower left of the avatar ring, clear of the card fan above it
                dealerRt.gameObject.SetActive(false);
            }
            BuildTrumpCard(Rt.parent);
            BuildBubble();
        }

        RectTransform Child(string name, float cx, float cy, float wCq, float hCq)
        {
            var r = UIKit.NewRect(name, Rt);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(L.C(wCq), L.C(hCq));
            r.anchoredPosition = new Vector2(L.C(cx), -L.C(cy)); // cx, cy in cqw from the avatar centre, y down
            return r;
        }

        void BuildFan()
        {
            var backSprite = art != null ? art.Get(CardView.BackKey) : null;
            for (int i = 0; i < 3; i++)
            {
                float css = (i - 1) * 14f; // artifact: -14, 0, 14 degrees
                var root = Child("Fan" + i, spec.FanX + 1.2f * i - 3.5f, -5.25f, 5f, 7.5f);
                root.localEulerAngles = new Vector3(0, 0, -css);
                var sh = Sdf.Shadow(root, "Shadow", new Color(0, 0, 0, 0.5f), L.C(1f), new Vector2(L.C(5f), L.C(7.5f)), L.C(0.5f));
                var sr = sh.rectTransform;
                sr.anchorMin = sr.anchorMax = new Vector2(0.5f, 0.5f);
                sr.sizeDelta = new Vector2(L.C(5f) + 2f * (L.C(1f) + 4f), L.C(7.5f) + 2f * (L.C(1f) + 4f));
                sr.anchoredPosition = new Vector2(0, -L.C(0.4f));
                var card = Sdf.Card(root, "Back", backSprite);
                UIKit.Fill(card.rectTransform);
                fan[i] = root;
            }
        }

        void BuildAvatar(Sprite portrait)
        {
            // box-shadow: 0 0 0 .55cqw team, 0 0 0 1cqw rgba(0,0,0,.45), 0 1.5cqw 3cqw rgba(0,0,0,.55)
            float d = L.C(12f);
            var sh = Sdf.Shadow(Rt, "Shadow", new Color(0, 0, 0, 0.55f), L.C(3f), new Vector2(d, d), d * 0.5f);
            var sr = sh.rectTransform;
            sr.anchorMin = sr.anchorMax = new Vector2(0.5f, 0.5f);
            sr.sizeDelta = new Vector2(d + 2f * (L.C(3f) + 4f), d + 2f * (L.C(3f) + 4f));
            sr.anchoredPosition = new Vector2(0, -L.C(1.5f));

            var dark = Sdf.Disc(Rt, "Dark", new Color(0, 0, 0, 0.45f));
            dark.rectTransform.sizeDelta = new Vector2(L.C(14f), L.C(14f));
            var ring = Sdf.Disc(Rt, "Ring", team);
            ring.rectTransform.sizeDelta = new Vector2(L.C(13.1f), L.C(13.1f));
            var av = Sdf.TexDisc(Rt, "Portrait", portrait, Theme.Hex("0a0a0a"));
            av.rectTransform.sizeDelta = new Vector2(d, d);
            if (portrait == null) av.color = team;
            portraitDisc = av;
            defaultPortrait = portrait;
            initialTxt = UIKit.Display(UIKit.Txt(av.transform, "Initial", "", L.C(5.2f), Themes.Current.Sheet, FontStyles.Normal));
            UIKit.Fill(initialTxt.rectTransform);
        }

        /// <summary>A person at a shared table shows their chosen face colour and initial; null brings back the seat's portrait.</summary>
        public void SetFace(Color? face, string initial, Sprite portrait = null)
        {
            if (portraitDisc == null) return;
            if (face.HasValue)
            {
                portraitDisc.SetTexture(FaceTex.Clear);
                portraitDisc.color2 = face.Value;
                initialTxt.text = initial ?? "";
            }
            else
            {
                var pic = portrait != null ? portrait : defaultPortrait;
                portraitDisc.SetTexture(pic != null ? pic.texture : null);
                portraitDisc.color2 = Theme.Hex("0a0a0a");
                initialTxt.text = "";
            }
            portraitDisc.SetVerticesDirty();
        }

        void BuildChips()
        {
            var chipColor = Themes.Current.Chip;
            float chipR = L.C(Look.Radius(Look.Kind.Chip));
            nameChip = Sdf.Rounded(Rt, "NameChip", chipColor, chipR);
            Place(nameChip.rectTransform, 0f, 9.35f, 10f, 4.7f);
            nameTxt = UIKit.Txt(nameChip.transform, "Name", "", L.C(2.9f), Theme.Txt, FontStyles.Bold);
            nameTxt.characterSpacing = 2f;
            nameTxt.textWrappingMode = TextWrappingModes.NoWrap;
            UIKit.Fill(nameTxt.rectTransform);

            tagChip = Sdf.Rounded(Rt, "BidTag", Theme.Gold, chipR);
            Place(tagChip.rectTransform, 0f, 14.7f, 8f, 4f);
            tagTxt = UIKit.Txt(tagChip.transform, "Tag", "", L.C(2.4f), Theme.OnGold, FontStyles.Bold);
            tagTxt.characterSpacing = 12f;
            tagTxt.textWrappingMode = TextWrappingModes.NoWrap;
            UIKit.Fill(tagTxt.rectTransform);
            tagChip.gameObject.SetActive(false);
        }

        void Place(RectTransform r, float cx, float cyDown, float wCq, float hCq)
        {
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(L.C(wCq), L.C(hCq));
            r.anchoredPosition = new Vector2(L.C(cx), -L.C(cyDown));
        }

        // ------------------------------------------------------------------- trump card

        const float ChipW = 11f, ChipH = 15.4f; // the face-down trump card on the table, in the 1 : 1.4 proportion of a real card

        void BuildTrumpCard(Transform parent)
        {
            trumpRoot = UIKit.NewRect("TrumpCard " + Seat, parent);
            L.Top(trumpRoot, spec.TrumpCard.x, spec.TrumpCard.y, ChipW, ChipH);
            trumpRoot.localEulerAngles = new Vector3(0, 0, -spec.TrumpRot);

            var w = L.C(ChipW);
            var h = L.C(ChipH);
            trumpShadow = Sdf.Shadow(trumpRoot, "Shadow", new Color(0, 0, 0, 0.6f), L.C(2.4f), new Vector2(w, h), L.C(0.9f));
            var sr = trumpShadow.rectTransform;
            sr.anchorMin = sr.anchorMax = new Vector2(0.5f, 0.5f);
            sr.sizeDelta = new Vector2(w + 2f * (L.C(2.4f) + 4f), h + 2f * (L.C(2.4f) + 4f));
            sr.anchoredPosition = new Vector2(0, -L.C(1.2f));

            trumpBack = Sdf.Card(trumpRoot, "Back", art != null ? art.Get(CardView.BackKey) : null);
            UIKit.Fill(trumpBack.rectTransform);

            // the real card, face up once the trump is shown (its picture is set when it is known)
            trumpFace = Sdf.Card(trumpRoot, "Face", null);
            UIKit.Fill(trumpFace.rectTransform);
            trumpFace.gameObject.SetActive(false);

            trumpLabel = UIKit.Txt(parent, "TrumpLabel " + Seat, "TRUMP", L.C(2.2f), Theme.Gold, FontStyles.Bold);
            trumpLabel.characterSpacing = 14f;
            trumpLabel.textWrappingMode = TextWrappingModes.NoWrap;
            trumpLabelRt = trumpLabel.rectTransform;
            L.Top(trumpLabelRt, spec.TrumpCard.x, spec.TrumpCard.y + 10.2f, 12f, 4f);

            trumpRoot.gameObject.SetActive(false);
            trumpLabelRt.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------- bubble

        void BuildBubble()
        {
            bubble = UIKit.NewRect("Bubble", Rt);
            bubble.anchorMin = bubble.anchorMax = new Vector2(0.5f, 0.5f);
            bubbleBg = Sdf.Rounded(bubble, "Bg", Theme.Paper, L.C(2.2f));
            UIKit.Fill(bubbleBg.rectTransform);
            bubbleTxt = UIKit.Txt(bubble, "Text", "", L.C(3.4f), Theme.Ink, FontStyles.Bold);
            bubbleTxt.textWrappingMode = TextWrappingModes.NoWrap;
            UIKit.Fill(bubbleTxt.rectTransform, 12, 0, 12, 0);
            bubbleGroup = bubble.gameObject.AddComponent<CanvasGroup>();
            // above the cards on the table, so a phrase is never hidden behind a played card
            var bc = bubble.gameObject.AddComponent<Canvas>();
            bc.overrideSorting = true;
            bc.sortingOrder = 19;
            bc.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.TexCoord3;
            // the small tail, for a bubble that sits above the turn pill (your own messages)
            bubbleTail = Sdf.Rounded(bubble, "Tail", Theme.Paper, L.C(0.3f)).rectTransform;
            bubbleTail.SetSiblingIndex(1);
            bubbleTail.anchorMin = bubbleTail.anchorMax = new Vector2(0.5f, 0f);
            bubbleTail.pivot = new Vector2(0.5f, 0.5f);
            bubbleTail.sizeDelta = new Vector2(L.C(2.6f), L.C(2.6f));
            bubbleTail.localEulerAngles = new Vector3(0f, 0f, 45f);
            bubbleTail.anchoredPosition = Vector2.zero;
            bubbleTail.gameObject.SetActive(false);
            bubble.gameObject.SetActive(false);
        }

        // --------------------------------------------------------------------- state

        public void SetName(string name)
        {
            if (nameTxt == null) return;
            nameTxt.text = name;
            float w = nameTxt.GetPreferredValues(name).x + L.C(4f);
            nameChip.rectTransform.sizeDelta = new Vector2(w, L.C(4.7f));
        }

        /// <summary>Shows the brass bid tag for the bidder, or hides it.</summary>
        public void SetRole(string text, bool bidTag)
        {
            if (tagChip == null) return;
            tagChip.gameObject.SetActive(bidTag);
            if (bidTag)
            {
                tagTxt.text = text.ToUpperInvariant();
                float w = tagTxt.GetPreferredValues(tagTxt.text).x + L.C(3.2f);
                tagChip.rectTransform.sizeDelta = new Vector2(w, L.C(4f));
            }
            // the column is centred in the artifact, so the seat rises by half of the tag (1 gap + 4 tag = 5 cqw)
            lift.Target = bidTag ? L.C(2.5f) : 0f;
        }

        /// <summary>Shows how many cards the player holds as up to three face-down cards behind the avatar.</summary>
        public void SetCount(int n)
        {
            fanCount = n;
            ApplyFan();
        }

        int fanCount = 3;
        BidBadge badge;

        void ApplyFan()
        {
            bool hide = badge != null && badge.Visible; // the card fan steps aside for the bid badge
            for (int i = 0; i < 3; i++)
                if (fan[i] != null) fan[i].gameObject.SetActive(!hide && i < Mathf.Min(3, fanCount));
        }

        /// <summary>The seat's bidding answer, on the top rim of the avatar: its bid, Pass or a pulsing "...".</summary>
        public void SetBid(BidBadge.Kind kind, string text)
        {
            if (AvatarRt == null) return;
            if (badge == null) badge = BidBadge.Create(Rt);
            badge.Set(kind, text);
            ApplyFan();
        }

        public void ClearBid()
        {
            if (badge == null) return;
            badge.Clear();
            ApplyFan();
        }

        public void SetActive(bool on) { }

        CanvasGroup sitGroup;

        /// <summary>The partner of a Thani caller has no cards in play: the whole seat is dimmed.</summary>
        public void SetSitOut(bool on)
        {
            if (sitGroup == null)
            {
                if (!on) return;
                if (!Rt.TryGetComponent(out sitGroup)) sitGroup = Rt.gameObject.AddComponent<CanvasGroup>(); // (not ??: Unity's null check is overloaded)
            }
            sitGroup.alpha = on ? 0.45f : 1f;
        }

        /// <summary>Shows the dealer button on this seat's avatar (seat 0 has no avatar of its own: the pill carries the button there).</summary>
        public void SetDealer(bool on)
        {
            if (dealerRt != null) dealerRt.gameObject.SetActive(on);
        }

        void Update()
        {
            if (lift.AtRest) return;
            float y = lift.Step(Time.unscaledDeltaTime);
            L.Top(Rt, spec.Avatar.x, baseY);
            Rt.anchoredPosition += new Vector2(0f, y);
        }

        /// <summary>
        /// A quick-chat phrase as a bubble. Normally it sits beside the avatar. With <paramref name="above"/> it sits centred at that spot
        /// (relative to this seat) with its tail pointing down: your own seat uses it to put the phrase above the turn pill instead of on top of it.
        /// </summary>
        public void Say(string text, Vector2? above = null)
        {
            if (bubbleRoutine != null) Tw.Stop(bubbleRoutine);
            bubbleTxt.text = text;
            float width = Mathf.Clamp(bubbleTxt.GetPreferredValues(text).x + 40f, L.C(12f), L.C(40f));
            bubble.sizeDelta = new Vector2(width, L.C(8f));
            if (above.HasValue)
            {
                bubble.pivot = new Vector2(0.5f, 0f);
                bubble.anchoredPosition = above.Value;
                bubbleTail.gameObject.SetActive(true);
            }
            else
            {
                float side = spec.BubbleSide == 0f ? 1f : spec.BubbleSide;
                bubble.pivot = new Vector2(side > 0f ? 0f : 1f, 0.5f);
                bubble.anchoredPosition = new Vector2(side * L.C(7.6f), 0f);
                bubbleTail.gameObject.SetActive(false);
            }
            bubble.gameObject.SetActive(true);
            bubble.SetAsLastSibling();
            bubbleRoutine = Tw.Start(BubbleRoutine());
        }

        System.Collections.IEnumerator BubbleRoutine()
        {
            var g = bubbleGroup;
            yield return Tw.Run(0.22f, k =>
            {
                if (bubble == null) return;
                g.alpha = Mathf.Clamp01(k * 1.6f);
                bubble.localScale = Vector3.one * Mathf.LerpUnclamped(0.7f, 1f, k);
            }, t => Motion.OutBack(t, 1.4f));
            yield return Tw.Wait(1.8f);
            yield return Tw.Run(0.18f, k => { if (bubble != null) g.alpha = 1f - k; });
            if (bubble != null) bubble.gameObject.SetActive(false);
        }

        public void Pop(string text, Color color)
        {
            var t = UIKit.Txt(Rt, "Pop", text, L.C(7f), color, FontStyles.Bold);
            UIKit.Display(t);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            t.rectTransform.sizeDelta = new Vector2(L.C(20f), L.C(9f));
            t.rectTransform.anchoredPosition = Vector2.zero;
            Tw.Start(PopRoutine(t));
        }

        static System.Collections.IEnumerator PopRoutine(TextMeshProUGUI t)
        {
            var rt = t.rectTransform;
            Vector2 start = rt.anchoredPosition;
            yield return Tw.Run(1.1f, k =>
            {
                if (t == null) return;
                rt.anchoredPosition = start + new Vector2(0, L.C(10f) * Motion.OutCubic(k));
                float a = k < 0.2f ? k / 0.2f : 1f - (k - 0.2f) / 0.8f;
                var c = t.color; c.a = Mathf.Clamp01(a); t.color = c;
                rt.localScale = Vector3.one * (0.8f + 0.4f * Motion.OutBack(Mathf.Min(1f, k * 4f)));
            });
            if (t != null) Destroy(t.gameObject);
        }

        // ----------------------------------------------------------------- trump chip

        public void SetChip(bool visible, Suit suit, bool revealed, bool mine)
        {
            trumpRoot.gameObject.SetActive(visible);
            trumpLabelRt.gameObject.SetActive(visible);
            if (!visible) return;
            chipOpen = revealed;
            trumpBack.gameObject.SetActive(!revealed);
            trumpFace.gameObject.SetActive(revealed);
            trumpRoot.localScale = Vector3.one;
        }

        /// <summary>Flips the face-down trump card over to show which card it is.</summary>
        public Coroutine FlipChip(Card card)
        {
            return Tw.Start(FlipRoutine(card));
        }

        System.Collections.IEnumerator FlipRoutine(Card card)
        {
            if (chipOpen) yield break;
            chipOpen = true;
            yield return Tw.Run(0.2f, k => { if (trumpRoot != null) trumpRoot.localScale = new Vector3(1f - k, 1f + 0.12f * k, 1f); }, Motion.InCubic);
            if (trumpRoot == null) yield break;
            var face = art != null ? art.Get(CardView.FaceKey(card)) : null;
            trumpFace.SetTexture(face != null ? face.texture : null);
            trumpBack.gameObject.SetActive(false);
            trumpFace.gameObject.SetActive(true);
            yield return Tw.Run(0.32f, k => { if (trumpRoot != null) trumpRoot.localScale = new Vector3(k, 1.12f - 0.12f * k, 1f); }, t => Motion.OutBack(t, 1.2f));
        }
    }

    /// <summary>The dealer button: a small brass disc with a "D" on a dark rim, worn at the edge of the dealer's avatar.</summary>
    public static class DealerBadge
    {
        public static RectTransform Create(Transform parent, float sizeCqw)
        {
            var rim = Sdf.Disc(parent, "DealerBadge", new Color(0f, 0f, 0f, 0.55f));
            rim.rectTransform.sizeDelta = new Vector2(L.C(sizeCqw + 0.9f), L.C(sizeCqw + 0.9f));
            var disc = Sdf.Disc(rim.transform, "Disc", Theme.Gold);
            disc.rectTransform.sizeDelta = new Vector2(L.C(sizeCqw), L.C(sizeCqw));
            var t = UIKit.Txt(disc.transform, "D", "D", L.C(sizeCqw * 0.62f), Theme.OnGold, FontStyles.Bold);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            UIKit.Fill(t.rectTransform);
            return rim.rectTransform;
        }
    }

    /// <summary>A transparent texture: a portrait disc drawn with it shows only its background colour.</summary>
    public static class FaceTex
    {
        static Texture2D clear;

        public static Texture2D Clear
        {
            get
            {
                if (clear == null)
                {
                    clear = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                    clear.SetPixel(0, 0, new Color(0, 0, 0, 0));
                    clear.Apply();
                }
                return clear;
            }
        }
    }
}
