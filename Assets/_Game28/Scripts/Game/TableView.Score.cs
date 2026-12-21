using TMPro;
using UnityEngine;

namespace Game28.Game
{
    /// <summary>The two extra score displays of the Heirloom and Tournament tables (the other two use the chip above the trick).</summary>
    public sealed partial class TableView
    {
        // ====================================================================== Heirloom peg rail

        const int Holes = 28;
        readonly SdfGraphic[] pegA = new SdfGraphic[2], pegShadow = new SdfGraphic[2];
        SdfGraphic pin;
        readonly TextMeshProUGUI[] pegNum = new TextMeshProUGUI[2], pegLabel = new TextMeshProUGUI[2];
        readonly Vector2[,] holePos = new Vector2[2, Holes];

        /// <summary>
        /// A walnut cribbage-style rail under the top bar: 28 holes per team in four groups of seven. The peg sits in the hole of the
        /// points and a brass pin marks the bid. Row 0 is the other team (like E-W in the artifact), row 1 is yours.
        /// </summary>
        void BuildPegRail(Transform layer)
        {
            // .pegrail: top 22, left/right 5, padding 1.1 / 2.4, two rows of 3cqw with .9 between; gradient #6A4326 > #4A2C17 > #3A2211
            var shade = Sdf.Shadow(layer, "PegRailShadow", new Color(0, 0, 0, 0.55f), L.C(2f), new Vector2(L.C(90f), L.C(9.1f)), L.C(1.6f));
            L.Top(shade.rectTransform, 50f, 22f + 4.55f + 1f, 90f + 2f * 2.4f, 9.1f + 2f * 2.4f);
            var rail = Sdf.Rounded(layer, "PegRail", Theme.Hex("6A4326"), L.C(1.6f));
            rail.color2 = Theme.Hex("3A2211");
            L.TopBox(rail.rectTransform, 5f, 22f, 90f, 9.1f);
            var lip0 = Sdf.Rounded(layer, "PegRailEdge", new Color(1f, 0.86f, 0.67f, 0.18f), L.C(1.6f));
            lip0.rectTransform.SetSiblingIndex(rail.rectTransform.GetSiblingIndex());
            L.TopBox(lip0.rectTransform, 5f, 21.7f, 90f, 9.1f);

            float innerLeft = 5f + 2.4f;
            float holesLeft = innerLeft + 8f + 1.8f;
            float groupW = (68.6f - 3f * 2.2f) / 4f;
            for (int row = 0; row < 2; row++)
            {
                float cy = 22f + 1.1f + 1.5f + row * 3.9f;
                pegLabel[row] = UIKit.Txt(layer, "PegLabel" + row, "", L.C(2.1f), Theme.Hex("E8D6B0"), FontStyles.Bold | FontStyles.UpperCase, TextAlignmentOptions.Left);
                pegLabel[row].characterSpacing = 12f;
                pegLabel[row].textWrappingMode = TextWrappingModes.NoWrap;
                L.Top(pegLabel[row].rectTransform, innerLeft + 4f, cy, 8f, 3f);
                pegNum[row] = UIKit.Display(UIKit.Txt(layer, "PegNum" + row, "0", L.C(3f), Theme.Hex("F3E6C8"), FontStyles.Bold, TextAlignmentOptions.Right));
                pegNum[row].textWrappingMode = TextWrappingModes.NoWrap;
                L.Top(pegNum[row].rectTransform, 95f - 2.4f - 2.5f, cy, 5f, 3.6f);
                for (int g = 0; g < 4; g++)
                {
                    float gx = holesLeft + g * (groupW + 2.2f);
                    float gap = (groupW - 7f * 1.45f) / 6f;
                    for (int j = 0; j < 7; j++)
                    {
                        float hx = gx + 0.725f + j * (1.45f + gap);
                        holePos[row, g * 7 + j] = new Vector2(hx, cy);
                        var lip = Sdf.Disc(layer, "HoleLip", new Color(1f, 0.86f, 0.67f, 0.15f));
                        L.Top(lip.rectTransform, hx, cy + 0.15f, 1.45f, 1.45f);
                        var hole = Sdf.Disc(layer, "Hole", Theme.Hex("1C0F06"));
                        L.Top(hole.rectTransform, hx, cy, 1.45f, 1.45f);
                    }
                }
            }
            for (int row = 0; row < 2; row++)
            {
                pegShadow[row] = Sdf.Disc(layer, "PegShadow" + row, new Color(0, 0, 0, 0.6f));
                pegA[row] = Sdf.Disc(layer, "Peg" + row, Theme.Team(row == 0 ? 1 : 0));
                pegShadow[row].gameObject.SetActive(false);
                pegA[row].gameObject.SetActive(false);
            }
            pin = Sdf.Ring(layer, "Pin", Theme.Hex("D8B15F"), L.C(0.4f));
            pin.gameObject.SetActive(false);
            UpdatePegs(0, 0, -1, 20);
        }

        void SetPeg(int row, int points, string label)
        {
            pegLabel[row].text = label;
            pegNum[row].text = points.ToString();
            bool on = points > 0;
            pegA[row].gameObject.SetActive(on);
            pegShadow[row].gameObject.SetActive(on);
            if (!on) return;
            var p = holePos[row, Mathf.Clamp(points, 1, Holes) - 1];
            L.Top(pegA[row].rectTransform, p.x, p.y, 1.45f, 1.45f);
            L.Top(pegShadow[row].rectTransform, p.x, p.y + 0.5f, 1.9f, 1.9f);
        }

        void UpdatePegs(int p0, int p1, int bidderTeam, int target)
        {
            SetPeg(0, p1, teamB);
            SetPeg(1, p0, teamA);
            bool hasBid = bidderTeam >= 0;
            pin.gameObject.SetActive(hasBid);
            if (hasBid)
            {
                int row = bidderTeam == 0 ? 1 : 0;
                var p = holePos[row, Mathf.Clamp(target, 1, Holes) - 1];
                L.Top(pin.rectTransform, p.x, p.y, 2.25f, 2.25f);
            }
        }

        // ================================================================== Tournament scoreboard

        const int Segs = 28;
        readonly SdfGraphic[] seg = new SdfGraphic[Segs];
        SdfGraphic segBid, segBar;
        TextMeshProUGUI segLeft, segRight;
        float segX0, segW;

        /// <summary>A 28-segment bar under the top bar: segments fill in the bidding team's colour and a gold line marks the bid.</summary>
        void BuildSegments(Transform layer)
        {
            // .sbar: top 22.5, left/right 4, padding 1.3 / 2.4, gap 2, radius 1.4cqw, tabular numbers at 2.6cqw
            segBar = Look.Plaque(layer, "ScoreBar", Look.Kind.Hud, Themes.Current.HudTop, Theme.Brass, L.C(0.25f));
            L.TopBox(segBar.rectTransform, 4f, 22.5f, 92f, 5.2f + 0.5f);
            segLeft = UIKit.Txt(layer, "SegLeft", "", L.C(2.6f), Theme.Txt, FontStyles.Bold, TextAlignmentOptions.Left);
            segRight = UIKit.Txt(layer, "SegRight", "", L.C(2.6f), Theme.Txt, FontStyles.Bold, TextAlignmentOptions.Right);
            segLeft.richText = segRight.richText = true;
            segLeft.textWrappingMode = segRight.textWrappingMode = TextWrappingModes.NoWrap;
            for (int i = 0; i < Segs; i++) seg[i] = Sdf.Rounded(layer, "Seg" + i, new Color(1f, 1f, 1f, 0.12f), L.C(0.3f));
            segBid = Sdf.Rounded(layer, "BidLine", Theme.Gold, L.C(0.3f));
            UpdateSegments(0, 0, -1, 20);
        }

        void LayoutSegments(string left, string right)
        {
            segLeft.text = left;
            segRight.text = right;
            float w1 = segLeft.GetPreferredValues(left).x, w2 = segRight.GetPreferredValues(right).x;
            float cy = 22.5f + 0.25f + 1.3f + 1.3f;
            float x = 4f + 0.25f + 2.4f;
            L.TopBox(segLeft.rectTransform, x, cy - 1.8f, w1 / L.Cqw + 0.4f, 3.6f);
            segX0 = x * L.Cqw + w1 + L.C(2f);
            float endX = (96f - 0.25f - 2.4f) * L.Cqw - w2 - L.C(2f);
            segW = endX - segX0;
            L.TopBox(segRight.rectTransform, (endX + L.C(2f)) / L.Cqw, cy - 1.8f, w2 / L.Cqw + 0.4f, 3.6f);
            float gap = L.C(0.35f);
            float cell = (segW - gap * (Segs - 1)) / Segs;
            for (int i = 0; i < Segs; i++)
            {
                var r = seg[i].rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
                r.pivot = new Vector2(0f, 0.5f);
                r.sizeDelta = new Vector2(cell, L.C(2.6f));
                r.anchoredPosition = new Vector2(segX0 + i * (cell + gap), -L.C(cy));
            }
        }

        void UpdateSegments(int p0, int p1, int bidderTeam, int target)
        {
            int team = bidderTeam < 0 ? 1 : bidderTeam;
            int pts = bidderTeam < 0 ? 0 : (bidderTeam == 0 ? p0 : p1);
            string name = bidderTeam == 0 ? teamA : teamB;
            string dim = ColorUtility.ToHtmlStringRGB(Theme.TxtDim);
            LayoutSegments("<color=#" + dim + ">" + name + "</color> " + pts,
                           "<color=#" + dim + ">bid</color> " + (bidderTeam < 0 ? "–" : target.ToString()));
            var on = Theme.Team(team);
            for (int i = 0; i < Segs; i++)
            {
                bool tg = bidderTeam >= 0 && i == target - 1;
                seg[i].Set(i < pts ? on : new Color(1f, 1f, 1f, 0.12f), tg ? Theme.Gold : Color.clear, tg ? L.C(0.3f) : 0f);
            }
            segBid.gameObject.SetActive(bidderTeam >= 0);
            if (bidderTeam >= 0)
            {
                var r = segBid.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
                r.pivot = new Vector2(0f, 0.5f);
                r.sizeDelta = new Vector2(L.C(0.5f), L.C(2.6f + 2f));
                r.anchoredPosition = new Vector2(segX0 + segW * (target / (float)Segs) - L.C(0.45f), -L.C(22.5f + 0.25f + 1.3f + 1.3f));
            }
        }
    }
}
