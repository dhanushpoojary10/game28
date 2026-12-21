using TMPro;
using UnityEngine;

namespace Game28.Game
{
    /// <summary>
    /// The top bar's right-hand tile in a Single Round, where there is no match tally to show: the mode and the stage while bidding, then
    /// the trick count (yours against theirs) while playing. Same slot and look as the tally, so a Multi Round is untouched.
    /// </summary>
    public sealed partial class TableView
    {
        RectTransform statusPlaque;
        TextMeshProUGUI statusEyebrow, statusValue;
        string statusLast = "";

        void BuildStatusTile(Transform layer, float top, float h)
        {
            var tile = HudTile(layer, "StatusPlaque");
            statusPlaque = tile.rectTransform;
            L.TopBox(statusPlaque, 69.44f, top, 26.56f, h);
            statusEyebrow = HudSmall(tile.transform, "Eyebrow", "SINGLE ROUND");
            statusValue = UIKit.Txt(tile.transform, "Value", "", L.C(Sp.Label), Theme.Txt, FontStyles.Bold, TextAlignmentOptions.Left);
            statusValue.textWrappingMode = TextWrappingModes.NoWrap;
            statusValue.richText = true;
            statusValue.enableAutoSizing = true;
            statusValue.fontSizeMax = L.C(Sp.Label);
            statusValue.fontSizeMin = L.C(2.2f);
            PlaceTwoLines(statusEyebrow, statusValue, L.C(Sp.S + 0.4f));
            statusEyebrow.rectTransform.sizeDelta = new Vector2(L.C(26.56f - 2f * (Sp.S + 0.4f)), L.C(2.4f));
            statusValue.rectTransform.sizeDelta = new Vector2(L.C(26.56f - 2f * (Sp.S + 0.4f)), L.C(3.6f));
            statusPlaque.gameObject.SetActive(false);
        }

        /// <summary>Shows the status tile (Single Round only) with a small line over a bigger one. Rich text is allowed in <paramref name="value"/>.</summary>
        public void SetStatus(string eyebrow, string value)
        {
            if (statusPlaque == null) return;
            bool on = eyebrow != null;
            if (statusPlaque.gameObject.activeSelf != on) statusPlaque.gameObject.SetActive(on);
            if (!on) return;
            statusEyebrow.text = eyebrow;
            bool changed = statusLast != value;
            statusLast = value;
            statusValue.text = value;
            if (changed) UiFx.Punch(statusValue.rectTransform, 0.08f);
        }
    }
}
