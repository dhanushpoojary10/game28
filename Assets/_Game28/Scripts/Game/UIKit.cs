using System;
using Game28.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>Small helpers for building uGUI by code. The reference canvas is 1080 x 2340, so numbers here are in those units.</summary>
    public static class UIKit
    {
        static TMP_FontAsset font, display;

        /// <summary>Forgets the cached fonts so the next text picks up the newly chosen theme's typefaces.</summary>
        public static void ResetFonts() { font = null; display = null; }

        /// <summary>Interface font of the current theme (Josefin Sans, Manrope or Archivo). Falls back to the TMP default if the asset is missing.</summary>
        public static TMP_FontAsset Font
        {
            get
            {
                if (font == null) font = Resources.Load<TMP_FontAsset>("Fonts/" + Themes.Current.UiFont + " SDF");
                if (font == null) font = TMP_Settings.defaultFontAsset;
                return font;
            }
            set { font = value; }
        }

        /// <summary>Display font of the current theme (Limelight, Playfair Display Black Italic, Archivo ExtraBold or Marcellus): big numbers and titles.</summary>
        public static TMP_FontAsset DisplayFont
        {
            get
            {
                if (display == null) display = Resources.Load<TMP_FontAsset>("Fonts/" + Themes.Current.DispFont + " SDF");
                return display != null ? display : Font;
            }
        }

        /// <summary>Switches a text to the display font. These faces have one weight, so bold is turned off to avoid a smeared fake bold.</summary>
        public static TextMeshProUGUI Display(TextMeshProUGUI t)
        {
            t.font = DisplayFont;
            t.fontStyle &= ~FontStyles.Bold;
            return t;
        }

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static void Fill(RectTransform r, float left = 0, float top = 0, float right = 0, float bottom = 0)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(left, bottom);
            r.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>Anchors to a single point (0..1) and places the rect there with a fixed size. Pivot defaults to the anchor.</summary>
        public static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            r.anchorMin = anchor;
            r.anchorMax = anchor;
            r.pivot = pivot ?? anchor;
            r.sizeDelta = size;
            r.anchoredPosition = pos;
        }

        /// <summary>Stretches horizontally between two anchors at a vertical anchor, with a fixed height.</summary>
        public static void PlaceRow(RectTransform r, float anchorY, float posY, float height, float left = 0, float right = 0)
        {
            r.anchorMin = new Vector2(0, anchorY);
            r.anchorMax = new Vector2(1, anchorY);
            r.pivot = new Vector2(0.5f, anchorY);
            r.offsetMin = new Vector2(left, posY - (anchorY < 0.5f ? 0 : height));
            r.offsetMax = new Vector2(-right, posY + (anchorY < 0.5f ? height : 0));
        }

        public static Image Img(Transform parent, string name, Sprite sprite, Color color, bool raycast = false, bool sliced = false, float corner = 0f)
        {
            var rt = NewRect(name, parent);
            var im = rt.gameObject.AddComponent<Image>();
            im.sprite = sprite;
            im.color = color;
            im.raycastTarget = raycast;
            if (sliced && sprite != null)
            {
                im.type = Image.Type.Sliced;
                if (corner > 0f) im.pixelsPerUnitMultiplier = sprite.border.x / corner;
            }
            return im;
        }

        public static Image Rounded(Transform parent, string name, Color color, float corner, bool raycast = false)
        {
            return Img(parent, name, Shapes.RoundedRect(24), color, raycast, true, corner);
        }

        /// <summary>Plaque with cut corners (no border). <paramref name="cut"/> is the size of the corner cut in canvas pixels.</summary>
        public static SdfGraphic Chamfered(Transform parent, string name, Color color, float cut, bool raycast = false)
        {
            var g = Sdf.Plaque(parent, name, color, Color.clear, 0f, cut);
            g.raycastTarget = raycast;
            return g;
        }

        /// <summary>Plaque with a thin border on its straight edges and optionally cut corners, like the artifact's HUD plaques.</summary>
        public static SdfGraphic Plaque(Transform parent, string name, float cut, Color line, Color fill, bool raycast = false, float lineWidth = 3f)
        {
            SdfGraphic g;
            var d = Themes.Current;
            if (d.SheetRadius <= 0f) g = Sdf.Plaque(parent, name, fill, line, lineWidth, cut);
            else g = Sdf.Rounded(parent, name, fill, d.SheetRadius, line, lineWidth);
            g.raycastTarget = raycast;
            return g;
        }

        /// <summary>
        /// A nested canvas that draws on its own, so a change inside it re-batches only that layer. Layers draw in sorting order.
        /// Interactive layers get their own raycaster.
        /// </summary>
        public static RectTransform Layer(Transform parent, string name, int order, bool interactive = false)
        {
            var rt = NewRect(name, parent);
            Fill(rt);
            var c = rt.gameObject.AddComponent<Canvas>();
            c.overrideSorting = true;
            c.sortingOrder = order;
            c.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 |
                                         AdditionalCanvasShaderChannels.TexCoord3;
            if (interactive) rt.gameObject.AddComponent<GraphicRaycaster>();
            return rt;
        }

        public static TextMeshProUGUI Txt(Transform parent, string name, string text, float size, Color color,
            FontStyles style = FontStyles.Normal, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var rt = NewRect(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (Font != null) t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.fontStyle = style;
            t.alignment = align;
            t.raycastTarget = false;
            t.overflowMode = TextOverflowModes.Overflow;
            t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }

        public static Button Btn(Transform parent, string name, string label, Color bg, Color fg, float fontSize, Action onClick, float corner = 40f)
        {
            // Solid buttons (brass) are plain cut plaques; glass buttons get a brass hairline on lacquer.
            float cut = Mathf.Min(corner * 0.45f, 24f);
            var th = Themes.Current;
            Graphic im;
            if (th.Chamfer > 0f)
            {
                im = bg.a < 0.6f
                    ? Plaque(parent, name, cut, new Color(Theme.Brass.r, Theme.Brass.g, Theme.Brass.b, 0.9f), new Color(Theme.Lacquer.r, Theme.Lacquer.g, Theme.Lacquer.b, 0.78f), true)
                    : Chamfered(parent, name, bg, cut, true);
            }
            else
            {
                // the rounded themes: a pill or a small radius from the theme, a hairline on glass buttons
                float r = Look.Radius(Look.Kind.Button) >= 99f ? 999f : L.C(Look.Radius(Look.Kind.Button));
                SdfGraphic g;
                if (bg.a < 0.6f) g = Sdf.Rounded(parent, name, new Color(Theme.Lacquer.r, Theme.Lacquer.g, Theme.Lacquer.b, 0.78f), r, Theme.Brass, 3f);
                else g = Sdf.Rounded(parent, name, bg, r);
                g.raycastTarget = true;
                im = g;
            }
            var b = im.gameObject.AddComponent<Button>();
            b.targetGraphic = im;
            var cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = Color.white;
            cb.selectedColor = Color.white;
            cb.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            cb.disabledColor = new Color(1f, 1f, 1f, 0.38f);
            cb.fadeDuration = 0.08f;
            b.colors = cb;
            var t = Txt(im.transform, "Label", label, fontSize, fg, FontStyles.Bold);
            Fill(t.rectTransform, 10, 0, 10, 0);
            im.gameObject.AddComponent<ButtonMotion>();
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        public static void SetLabel(Button b, string text)
        {
            var t = b.GetComponentInChildren<TextMeshProUGUI>();
            if (t != null) t.text = text;
        }

        public static Button IconBtn(Transform parent, string name, Sprite icon, float size, Action onClick)
        {
            var b = Btn(parent, name, "", Theme.Glass2, Theme.Txt, 10, onClick, size * 0.32f);
            var label = b.GetComponentInChildren<TextMeshProUGUI>();
            if (label != null) UnityEngine.Object.Destroy(label.gameObject);
            var ic = Img(b.transform, "Icon", icon, Theme.Txt);
            Place(ic.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.52f, size * 0.52f));
            ic.preserveAspect = true;
            return b;
        }

        public static Image SuitIcon(Transform parent, ArtLibrary art, Suit suit, Color color, float size)
        {
            var im = Img(parent, "Suit", art != null ? art.SuitSprite(suit) : null, color);
            im.preserveAspect = true;
            im.rectTransform.sizeDelta = new Vector2(size, size);
            return im;
        }
    }

    /// <summary>Slight press-down scale on any button.</summary>
    public sealed class PressFx : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public void OnPointerDown(PointerEventData e) { transform.localScale = new Vector3(0.96f, 0.96f, 1f); }
        public void OnPointerUp(PointerEventData e) { transform.localScale = Vector3.one; }
        public void OnPointerExit(PointerEventData e) { transform.localScale = Vector3.one; }
        void OnDisable() { transform.localScale = Vector3.one; }
    }
}
