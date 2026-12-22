using TMPro;
using UnityEngine;

namespace Game28.Game
{
    /// <summary>
    /// The round's points in plain words, in a panel on the left edge under the menu button: what each team has taken against what it
    /// needs (the bidders need their bid, the others need enough to stop it), a bar for each, and a gold edge on the team in front.
    /// The numbers count up when a trick is won. The rays (and the moons, oval and mat of the other themes) stay only as quiet decoration.
    /// </summary>
    public sealed partial class TableView
    {
        const float RpW = 28f, RpH = 33f, RpPad = Sp.S + 0.4f, RpInner = RpW - 2f * RpPad;

        RectTransform roundRt;
        TextMeshProUGUI rpYouLabel, rpThemLabel, rpYouNum, rpThemNum, rpYouOf, rpThemOf, rpBid, rpNeed;
        SdfGraphic[] rpBarBg = new SdfGraphic[2], rpBarFill = new SdfGraphic[2], rpLead = new SdfGraphic[2];
        int rpShown0, rpShown1;
        Coroutine rpCo0, rpCo1;

        TextMeshProUGUI RoundText(string name, string text, float sizeCq, Color color, float x, float y, float w, float h,
            TextAlignmentOptions align, bool display = false, bool upper = false, bool wrap = false)
        {
            var t = UIKit.Txt(roundRt, name, text, L.C(sizeCq), color, FontStyles.Bold | (upper ? FontStyles.UpperCase : 0), align);
            if (display) UIKit.Display(t);
            t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.richText = true;
            Place(t.rectTransform, x, y, w, h);
            return t;
        }

        void Place(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.sizeDelta = new Vector2(L.C(w), L.C(h));
            r.anchoredPosition = new Vector2(L.C(x), -L.C(y));
        }

        // vertical rhythm, in cqw from the panel's top
        const float RowY0 = 6.4f, RowStep = 7.8f;

        void BuildRoundPanel(Transform layer)
        {
            // a pill-shaped chip (Heirloom, Observatory) would cut the text off at the corners: a panel this size gets a soft corner instead
            var box = Look.Radius(Look.Kind.Chip) >= 99f
                ? Sdf.Rounded(layer, "RoundPanel", Chip, L.C(2.4f), Theme.Brass, L.C(0.25f))
                : Look.Plaque(layer, "RoundPanel", Look.Kind.Chip, Chip, Theme.Brass, L.C(0.25f));
            roundRt = box.rectTransform;
            L.TopBox(roundRt, 3f, 22.5f, RpW, RpH);

            var head = RoundText("Label", "Round points", Sp.Eyebrow - 0.2f, Theme.TxtDim, RpPad, 2.4f, RpInner, 3f, TextAlignmentOptions.MidlineLeft, false, true);
            head.characterSpacing = 10f;

            var trackTint = new Color(1f, 0.9f, 0.7f, 0.14f);
            for (int i = 0; i < 2; i++)
            {
                float y = RowY0 + i * RowStep;
                var label = RoundText(i == 0 ? "YouLabel" : "ThemLabel", i == 0 ? "You" : "Them", Sp.Body - 0.3f, Theme.TxtDim, RpPad, y, 8f, 5f, TextAlignmentOptions.MidlineLeft);
                var num = RoundText(i == 0 ? "YouNum" : "ThemNum", "0", Sp.Value, Theme.Team(i), RpPad + 7f, y - 0.2f, 7f, 5.4f, TextAlignmentOptions.MidlineRight);
                var of = RoundText(i == 0 ? "YouOf" : "ThemOf", "", Sp.Eyebrow, Theme.TxtDim, RpPad + 14.4f, y + 0.5f, RpInner - 14.4f, 4.4f, TextAlignmentOptions.MidlineLeft);
                if (i == 0) { rpYouLabel = label; rpYouNum = num; rpYouOf = of; } else { rpThemLabel = label; rpThemNum = num; rpThemOf = of; }

                rpBarBg[i] = Sdf.Rounded(roundRt, "BarBg" + i, trackTint, L.C(0.45f));
                Place(rpBarBg[i].rectTransform, RpPad, y + 5.2f, RpInner, 0.9f);
                rpBarFill[i] = Sdf.Rounded(roundRt, "BarFill" + i, Theme.Team(i), L.C(0.45f));
                Place(rpBarFill[i].rectTransform, RpPad, y + 5.2f, 0.1f, 0.9f);
                // a thin gold edge on the left of the row for the team in front
                rpLead[i] = Sdf.Rounded(roundRt, "Lead" + i, Theme.Gold, L.C(0.2f));
                Place(rpLead[i].rectTransform, 0.9f, y + 0.2f, 0.4f, 6f);
                rpLead[i].gameObject.SetActive(false);
            }

            var rule = Sdf.Rounded(roundRt, "Rule", new Color(Theme.Brass.r, Theme.Brass.g, Theme.Brass.b, 0.5f), 0f);
            Place(rule.rectTransform, RpPad, RowY0 + 2f * RowStep + 0.4f, RpInner, 0.25f);

            float by = RowY0 + 2f * RowStep + 1.8f;
            rpBid = RoundText("Bid", "", Sp.Eyebrow, Theme.TxtDim, RpPad, by, RpInner, 3f, TextAlignmentOptions.MidlineLeft);
            rpNeed = RoundText("Need", "", 2.5f, Theme.Gold, RpPad, by + 3.2f, RpInner, 6.2f, TextAlignmentOptions.TopLeft, false, false, true);
            roundRt.gameObject.SetActive(false);
        }

        string thaniWho;
        int thaniTricks;
        bool thaniYou;

        /// <summary>In a Thani round the panel counts tricks instead of points: who plays alone, and how many of the 8 tricks they have. Null for a normal round.</summary>
        public void SetThani(string caller, int tricksWon, bool you = false)
        {
            thaniWho = caller;
            thaniTricks = tricksWon;
            thaniYou = you;
        }

        void SetBar(int team, int points, int goal, bool made)
        {
            float w = RpInner * Mathf.Clamp01(goal > 0 ? points / (float)goal : 0f);
            rpBarFill[team].gameObject.SetActive(w > 0.05f);
            rpBarFill[team].color = made ? Theme.Mint : Theme.Team(team);
            Place(rpBarFill[team].rectTransform, RpPad, RowY0 + team * RowStep + 5.2f, Mathf.Max(0.1f, w), 0.9f);
        }

        /// <summary>Shows what each team has taken this round and what it needs. Hidden until a bid is set.</summary>
        void SetRoundPoints(int p0, int p1, int bidderTeam, int target)
        {
            if (bidderTeam < 0)
            {
                roundRt.gameObject.SetActive(false);
                rpShown0 = rpShown1 = 0;
                return;
            }
            bool wasOn = roundRt.gameObject.activeSelf;
            roundRt.gameObject.SetActive(true);
            rpYouLabel.text = teamA;
            rpThemLabel.text = teamB;

            // the bidders need their bid; the others need enough to stop it (28 points in all)
            int stop = 28 - target + 1;
            int goal0 = bidderTeam == 0 ? target : stop, goal1 = bidderTeam == 1 ? target : stop;
            rpYouOf.text = "/ " + goal0;
            rpThemOf.text = "/ " + goal1;

            if (!wasOn) { rpShown0 = p0; rpShown1 = p1; }
            if (rpCo0 != null) Tw.Stop(rpCo0);
            if (rpCo1 != null) Tw.Stop(rpCo1);
            rpCo0 = UiFx.CountTo(rpYouNum, rpShown0, p0);
            rpCo1 = UiFx.CountTo(rpThemNum, rpShown1, p1);
            if (p0 != rpShown0) UiFx.Punch(rpYouNum.rectTransform, 0.16f);
            if (p1 != rpShown1) UiFx.Punch(rpThemNum.rectTransform, 0.16f);
            rpShown0 = p0;
            rpShown1 = p1;

            int mine = bidderTeam == 0 ? p0 : p1, other = bidderTeam == 0 ? p1 : p0;
            int need = Mathf.Max(0, target - mine);
            bool made = need == 0, broken = !made && other >= stop; // the others have enough to stop it: the bid cannot be made
            SetBar(0, p0, goal0, made && bidderTeam == 0);
            SetBar(1, p1, goal1, made && bidderTeam == 1);
            rpLead[0].gameObject.SetActive(p0 > p1);
            rpLead[1].gameObject.SetActive(p1 > p0);

            rpBid.text = (bidderTeam == 0 ? "Your team bid " : "Their team bid ") + target;
            rpNeed.text = made ? "Bid made" : broken ? "Bid stopped" : (bidderTeam == 0 ? "Need " + need + " more" : "They need " + need + " more");
            rpNeed.color = made ? Theme.Mint : broken ? Theme.Coral : Theme.Gold;
            if (thaniWho != null)
            {
                rpBid.text = thaniYou ? "Single Hand: you must win all 8" : "Single Hand: " + thaniWho + " must win all 8";
                rpNeed.text = "Tricks won: " + thaniTricks + " of 8. One lost ends it.";
                rpNeed.color = Theme.Gold;
            }
        }
    }
}
