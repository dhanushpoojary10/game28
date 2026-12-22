using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>
    /// The end of a round (Docs/visual-directions/lobby.html, screen 6; the animated version is the "Round Result Dialogs" design): a crest,
    /// the headline, both teams' points of 28 counting up, the game points on a coin and the match score. A win rains confetti under turning
    /// rays; a loss shudders once, cracks the crest, glows red at the edges and lets ash drift down; a won match is the big version of a win.
    /// At a table shared with friends it also shows who is ready; the next deal starts when everyone is.
    /// </summary>
    public sealed class ResultSheet : LobbySheet
    {
        public sealed class ReadySeat
        {
            public string Name;
            public int Face;
            public bool Ready, Me;
        }

        enum Mode { Win, Lose, Match }

        sealed class Bit
        {
            public SdfGraphic G;
            public RectTransform Rt;
            public float X, Dx, Delay, Dur, Rot, W, H, Sway;
            public Color Col;
        }

        /// <summary>Drives the sheet's animation clock while it is on screen.</summary>
        sealed class Clock : MonoBehaviour
        {
            public Action<float> OnTick;
            float t;
            public void Restart() { t = 0f; }
            void Update() { t += Time.unscaledDeltaTime; OnTick?.Invoke(t); }
        }

        /// <summary>A text that is moved down the sheet by its top edge.</summary>
        sealed class Row
        {
            public RectTransform Rt;
            public float Bx, By;
            public void At(float y) { Rt.anchoredPosition = new Vector2(Bx, By - y); }
        }

        const int MaxBits = 90;
        const float CrestY = 185f, CrestD = 230f, ColW = 389.2f, BarW = 311f;
        readonly RectTransform fx, crest, titleBox, coin, pulse;
        readonly Image vignette, star, crack, trophy;
        readonly SdfGraphic rays, crestDisc, crestRing, pulseRing, coinDisc, coinRing, barBgA, barBgB, barA, barB;
        readonly TextMeshProUGUI scoreA, scoreB, line, readyLab, ofText, labA, labB, coinText;
        readonly Row lineRow, readyLabRow, scoreARow, scoreBRow, ofRow, labARow, labBRow, eyebrowRow;
        readonly RectTransform readyRow;
        readonly Button homeBtn, nextBtn;
        readonly CanvasGroup scoreGroup, readyGroup, homeGroup, nextGroup;
        readonly Clock clock;
        readonly List<Bit> bits = new List<Bit>();
        readonly List<GameObject> readyViews = new List<GameObject>();

        /// <summary>Whether the Home button is on a result: a single round or a finished match, never between the rounds of a match.</summary>
        public static bool ShowsHome(bool single, bool matchOver) => single || matchOver;

        Mode mode;
        bool withReady, iAmReady, hasCoin, showHome;
        int ptsA, ptsB, bitCount;
        string nextLabel = "Next round";
        IList<ReadySeat> lastReady;
        float scoreY;

        protected override int Standing => RankTable;

        public ResultSheet(Transform parent, ArtLibrary art) : base(parent, art, "ResultSheet")
        {
            Silent = true;
            var d = Themes.Current;

            // behind the card: the red edge glow, then the confetti and ash
            fx = UIKit.NewRect("Fx", Root);
            UIKit.Fill(fx);
            vignette = UIKit.Img(fx, "Vignette", ResultArt.Vignette, Color.clear, false, true, 240f);
            UIKit.Fill(vignette.rectTransform);
            for (int i = 0; i < MaxBits; i++)
            {
                var g = Sdf.Rounded(fx, "Bit", Color.white, 2f);
                var rt = g.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                g.gameObject.SetActive(false);
                bits.Add(new Bit { G = g, Rt = rt });
            }

            MakeCardPanel(1209f);

            // ---- the crest: rays and a ring pulse behind it, then the disc with the star, the cracked star or the trophy
            rays = Sdf.Rays(Panel, "Rays", SK.Alpha(d.Acc, 0.34f), 20f, 7f, 100f, 380f);
            Center(rays.rectTransform, 486f, CrestY, 760f, 760f);
            pulse = UIKit.NewRect("Pulse", Panel);
            Center(pulse, 486f, CrestY, CrestD, CrestD);
            pulseRing = Sdf.Ring(pulse, "Ring", d.Acc, 9f);
            UIKit.Fill(pulseRing.rectTransform);
            crest = UIKit.NewRect("Crest", Panel);
            Center(crest, 486f, CrestY, CrestD, CrestD);
            crestDisc = Sdf.Disc(crest, "Disc", SK.Mix(d.Sheet, Color.black, 0.35f));
            UIKit.Fill(crestDisc.rectTransform);
            crestRing = Sdf.Ring(crest, "Ring", d.Acc, 9f);
            UIKit.Fill(crestRing.rectTransform);
            star = Glyph(crest, "Star", ResultArt.Star, CrestD * 0.92f);
            crack = Glyph(crest, "Crack", ResultArt.Crack, CrestD * 0.92f);
            trophy = Glyph(crest, "Trophy", ResultArt.Trophy, CrestD * 0.92f);

            // ---- words
            eyebrowRow = new Row();
            Eyebrow = Centered(Panel, eyebrowRow, "", SK.Q(2.7f), d.Dim, 0f, 44f, true, false, 22f, true);
            titleBox = UIKit.NewRect("TitleBox", Panel);
            Center(titleBox, 486f, 430f, CW, 110f);
            Title = SK.T(titleBox, "", SK.Q(8.4f), d.Acc, 0f, 0f, CW, 110f, TextAlignmentOptions.Midline, false, true);
            Title.enableAutoSizing = true;
            Title.fontSizeMax = SK.Q(8.4f);
            Title.fontSizeMin = SK.Q(5f);

            // ---- both teams' points of 28, with a bar under each
            scoreGroup = UIKit.NewRect("Scores", Panel).gameObject.AddComponent<CanvasGroup>();
            var sg = (RectTransform)scoreGroup.transform;
            sg.anchorMin = Vector2.zero; sg.anchorMax = Vector2.one; sg.offsetMin = sg.offsetMax = Vector2.zero;
            scoreARow = new Row(); scoreBRow = new Row(); ofRow = new Row(); labARow = new Row(); labBRow = new Row();
            scoreA = Centered(sg, scoreARow, "0", SK.Q(13f), d.TeamA, 0f, 170f, false, true, 0f, false, X0, ColW);
            scoreB = Centered(sg, scoreBRow, "0", SK.Q(13f), d.TeamB, 0f, 170f, false, true, 0f, false, X0 + 464f, ColW);
            ofText = Centered(sg, ofRow, "of 28", SK.Q(3f), d.Dim, 0f, 48f, false, false, 0f, false, X0 + ColW, 74.8f);
            labA = Centered(sg, labARow, "Your team", SK.Q(2.8f), d.Dim, 0f, 45f, true, false, 16f, true, X0, ColW);
            labB = Centered(sg, labBRow, "Them", SK.Q(2.8f), d.Dim, 0f, 45f, true, false, 16f, true, X0 + 464f, ColW);
            barBgA = SK.Rect(sg, "BarBgA", 0f, 0f, BarW, 14f, SK.Alpha(d.Fg, 0.12f));
            barBgB = SK.Rect(sg, "BarBgB", 0f, 0f, BarW, 14f, SK.Alpha(d.Fg, 0.12f));
            barA = SK.Rect(sg, "BarA", 0f, 0f, 0f, 14f, d.TeamA);
            barB = SK.Rect(sg, "BarB", 0f, 0f, 0f, 14f, d.TeamB);

            // ---- the coin with this round's game points, and the line under it
            coin = UIKit.NewRect("Coin", Panel);
            Center(coin, 486f, 800f, 108f, 108f);
            coinDisc = Sdf.Disc(coin, "Disc", d.Acc);
            UIKit.Fill(coinDisc.rectTransform);
            coinRing = Sdf.Ring(coin, "Rim", SK.Mix(d.Acc, Color.black, 0.45f), 7f);
            UIKit.Fill(coinRing.rectTransform);
            coinText = SK.T(coin, "+1", SK.Q(4.6f), d.AccFg, 0f, 0f, 108f, 108f, TextAlignmentOptions.Midline, true, true);
            lineRow = new Row();
            line = Centered(Panel, lineRow, "", SK.Q(3f), d.Dim, 0f, 100f, false, false, 0f, false);
            line.textWrappingMode = TextWrappingModes.Normal;
            line.lineSpacing = 10f;

            // ---- who is ready (shared tables only) and the two buttons
            readyLabRow = new Row();
            readyLab = Centered(Panel, readyLabRow, "", SK.Q(2.6f), d.Dim, 0f, 42.1f, true, false, 22f, true);
            readyRow = UIKit.NewRect("Ready", Panel);
            readyGroup = readyRow.gameObject.AddComponent<CanvasGroup>();
            homeBtn = SK.Btn(Panel, art, "Home", X0, 0f, 364.8f, FootH, SK.Kind.Btn, SK.Mix(d.Sheet, d.Fg, 0.09f), SK.Line, d.Fg, "Home");
            nextBtn = SK.Btn(Panel, art, "Next", X0 + 397.2f, 0f, 456f, FootH, SK.Kind.Btn, d.Acc, d.Acc, d.AccFg, "Next round");
            homeGroup = SK.Fade(homeBtn.gameObject, 1f);
            nextGroup = SK.Fade(nextBtn.gameObject, 1f);

            clock = Root.gameObject.AddComponent<Clock>();
            clock.OnTick = Tick;
        }

        // ------------------------------------------------------------------------------------------------ building blocks

        static void Center(RectTransform r, float cx, float cy, float w, float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(cx, -cy);
        }

        static Image Glyph(Transform parent, string name, Sprite sprite, float size)
        {
            var im = UIKit.Img(parent, name, sprite, Color.white);
            im.preserveAspect = true;
            var r = im.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(size, size);
            r.anchoredPosition = Vector2.zero;
            return im;
        }

        /// <summary>A text in a column (the whole content width unless given), whose top edge <see cref="Row.At"/> moves.</summary>
        static TextMeshProUGUI Centered(Transform parent, Row row, string s, float px, Color c, float y, float h, bool bold, bool disp, float spacing, bool upper,
            float x = X0, float w = CW)
        {
            var t = SK.T(parent, s, px, c, x, y, w, h, TextAlignmentOptions.Midline, bold, disp, spacing, upper);
            row.Rt = t.rectTransform;
            row.Bx = row.Rt.anchoredPosition.x;
            row.By = row.Rt.anchoredPosition.y;
            return t;
        }

        static float P(float t, float start, float dur) => Mathf.Clamp01((t - start) / dur);

        // ------------------------------------------------------------------------------------------------ showing

        /// <param name="points">This round's points, your team first.</param>
        /// <param name="ready">At a shared table: everyone's ready state; null playing alone.</param>
        /// <param name="coin">The round's game points ("+3") for the coin, or null when none are given (a single round).</param>
        /// <param name="coinMine">Whether your team got them.</param>
        public void Show(int[] points, bool good, string eyebrow, string headline, string factLine, bool matchOver, bool single, IList<ReadySeat> ready,
            Action onNext, Action onHome, string coin = null, bool coinMine = true)
        {
            var d = Themes.Current;
            mode = !good ? Mode.Lose : (matchOver && !single) ? Mode.Match : Mode.Win;
            ptsA = points[0];
            ptsB = points[1];
            Eyebrow.text = eyebrow;
            Title.text = headline;
            line.text = factLine;
            hasCoin = !string.IsNullOrEmpty(coin);
            coinText.text = coin ?? "";
            var coinCol = coinMine ? d.Acc : Theme.Coral;
            coinDisc.color = coinCol;
            coinRing.lineColor = SK.Mix(coinCol, Color.black, 0.45f);
            coinText.color = coinMine ? d.AccFg : Color.white;

            Color acc = mode == Mode.Lose ? Theme.Coral : d.Acc;
            Title.color = acc;
            crestRing.lineColor = mode == Mode.Lose ? SK.Mix(Theme.Coral, d.Sheet, 0.45f) : d.Acc;
            star.color = mode == Mode.Lose ? SK.Mix(Theme.Coral, d.Sheet, 0.6f) : d.Acc;
            crack.color = Theme.Coral;
            trophy.color = d.Acc;
            star.gameObject.SetActive(mode != Mode.Match);
            crack.gameObject.SetActive(mode == Mode.Lose);
            trophy.gameObject.SetActive(mode == Mode.Match);
            rays.gameObject.SetActive(mode != Mode.Lose);
            pulseRing.gameObject.SetActive(mode != Mode.Lose);
            pulseRing.lineColor = d.Acc;
            vignette.color = Color.clear;

            withReady = ready != null;
            iAmReady = false;
            nextLabel = single ? (withReady ? "Ready" : "Play again") : matchOver ? "New match" : withReady ? "Ready" : "Next round";
            readyLab.gameObject.SetActive(withReady);
            readyRow.gameObject.SetActive(withReady);
            // between the rounds of a match there is no Home here (it would end the match unasked: Leave is in the table menu);
            // a single round and a finished match have nothing left to lose
            showHome = ShowsHome(single, matchOver);
            homeBtn.gameObject.SetActive(showHome);

            LayoutColumn();

            homeBtn.onClick.RemoveAllListeners();
            nextBtn.onClick.RemoveAllListeners();
            homeBtn.onClick.AddListener(() => onHome());
            nextBtn.onClick.AddListener(() =>
            {
                if (!withReady) { onNext(); return; }
                if (iAmReady) return;
                iAmReady = true;
                onNext();
                RefreshNext();
            });
            if (withReady) SetReady(ready);
            RefreshNext();
            BuildBits();
            clock.Restart();
            Tick(0f);
            Show();
        }

        /// <summary>Puts every block at its height for this result (with or without the coin and the ready row) and sizes the sheet to fit.</summary>
        void LayoutColumn()
        {
            float y = 330f;
            eyebrowRow.At(y);
            // headline box is fixed at 430 (centre); the scores follow
            scoreY = 505f;
            scoreARow.At(scoreY);
            scoreBRow.At(scoreY);
            ofRow.At(scoreY + 76f);
            float barY = scoreY + 180f;
            SK.Place(barBgA.rectTransform, X0 + (ColW - BarW) * 0.5f, barY, BarW, 14f);
            SK.Place(barBgB.rectTransform, X0 + 464f + (ColW - BarW) * 0.5f, barY, BarW, 14f);
            SK.Place(barA.rectTransform, X0 + (ColW - BarW) * 0.5f, barY, 0f, 14f);
            SK.Place(barB.rectTransform, X0 + 464f + (ColW - BarW) * 0.5f, barY, 0f, 14f);
            labARow.At(barY + 28f);
            labBRow.At(barY + 28f);
            y = barY + 28f + 45f + Gap;
            coin.gameObject.SetActive(hasCoin);
            if (hasCoin) { Center(coin, 486f, y + 54f, 108f, 108f); y += 108f + 18f; }
            lineRow.At(y);
            y += 100f + Gap * 0.5f;
            if (withReady)
            {
                readyLabRow.At(y);
                SK.Place(readyRow, X0, y + 59.4f, CW, 198.7f);
                y += 59.4f + 198.7f + Gap;
            }
            SK.Place((RectTransform)homeBtn.transform, X0, y, 364.8f, FootH);
            if (showHome) SK.Place((RectTransform)nextBtn.transform, X0 + 397.2f, y, 456f, FootH);
            else SK.Place((RectTransform)nextBtn.transform, X0, y, CW, FootH);   // the one button, the whole width
            // the label was made for the narrow button: keep it over the middle of whichever width this is
            var nextTx = nextBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (nextTx != null) SK.Place(nextTx.rectTransform, 0f, 0f, showHome ? 456f : CW, FootH);
            SetPanelHeight(y + FootH + 54f);
        }

        void BuildBits()
        {
            var d = Themes.Current;
            Color[] cols = mode == Mode.Lose
                ? new[] { new Color(0.48f, 0.29f, 0.27f), new Color(0.6f, 0.42f, 0.38f), new Color(0.35f, 0.19f, 0.19f) }
                : new[] { d.Acc, d.Fg, d.TeamB, Theme.Coral, d.Acc, Theme.Mint };
            bitCount = mode == Mode.Match ? 84 : mode == Mode.Win ? 48 : 20;
            bool win = mode != Mode.Lose;
            for (int i = 0; i < MaxBits; i++)
            {
                var b = bits[i];
                b.G.gameObject.SetActive(false);
                if (i >= bitCount) continue;
                float w = win ? 17f + Seed(i + 1) * 20f : 8f + Seed(i + 1) * 11f;
                b.W = w;
                b.H = win ? w * (0.5f + Seed(i + 2) * 1.2f) : w;
                b.Delay = (win ? 0.35f : 0.5f) + Seed(i + 3) * (win ? 1.5f : 3f);
                b.Dur = win ? 2.6f + Seed(i + 4) * 2f : 5f + Seed(i + 4) * 3f;
                b.Dx = (Seed(i + 5) - 0.5f) * (win ? 330f : 160f);
                b.Rot = (Seed(i + 6) > 0.5f ? 1f : -1f) * (360f + Seed(i + 7) * 720f);
                b.X = Seed(i + 9);
                b.Sway = Seed(i + 10) * 6f;
                b.Col = cols[i % cols.Length];
                b.G.prm = new Vector4(win && Seed(i + 8) > 0.6f ? Mathf.Min(b.W, b.H) * 0.5f : win ? 2f : b.W * 0.5f, 0, 0, 0);
                b.Rt.sizeDelta = new Vector2(b.W, b.H);
            }
        }

        static float Seed(int i)
        {
            float x = Mathf.Sin(i * 127.1f + 311.7f) * 43758.5453f;
            return x - Mathf.Floor(x);
        }

        // ------------------------------------------------------------------------------------------------ animation

        void Tick(float t)
        {
            var d = Themes.Current;
            bool lose = mode == Mode.Lose;
            Color acc = lose ? Theme.Coral : d.Acc;

            // the card rises into place; a loss shudders once
            float rise = Motion.OutCubic(P(t, 0f, 0.6f));
            float shake = 0f;
            if (lose) { float p = P(t, 0.7f, 0.5f); shake = Mathf.Sin(p * Mathf.PI * 5f) * (1f - p) * 16f; }
            Panel.anchoredPosition = new Vector2(shake, -(1f - rise) * 100f);

            // crest
            if (lose)
            {
                float p = P(t, 0.3f, 1.1f);
                float drop = Motion.OutCubic(Mathf.Clamp01(p / 0.45f));
                float sx = p > 0.5f ? Mathf.Sin((p - 0.5f) * Mathf.PI * 5f) * (1f - p) * 22f : 0f;
                crest.anchoredPosition = new Vector2(486f + sx, -CrestY + (1f - drop) * 90f);
                crest.localEulerAngles = new Vector3(0f, 0f, p > 0.5f ? -4f * Motion.OutCubic((p - 0.5f) / 0.5f) : 0f);
                crest.localScale = Vector3.one * Mathf.Lerp(1.1f, 1f, drop);
                SetAlpha(crest.gameObject, Mathf.Clamp01(p * 3f));
            }
            else
            {
                float p = P(t, 0.3f, 0.9f);
                crest.anchoredPosition = new Vector2(486f, -CrestY);
                crest.localEulerAngles = new Vector3(0f, 0f, -40f * (1f - Motion.OutCubic(p)));
                crest.localScale = Vector3.one * Motion.OutBack(p, 2.2f);
                SetAlpha(crest.gameObject, Mathf.Clamp01(p * 5f));
                rays.rectTransform.localEulerAngles = new Vector3(0f, 0f, -t * 20f);
                SetAlpha(rays.gameObject, P(t, 0.2f, 0.6f));
                // two (three for a match) rings ripple out of the crest
                float local = t - 0.35f;
                int rings = mode == Mode.Match ? 3 : 2;
                if (local >= 0f && local < 1.6f * rings)
                {
                    float u = (local % 1.6f) / 1.6f;
                    pulse.localScale = Vector3.one * Mathf.Lerp(0.6f, 1.7f, Motion.OutCubic(u));
                    SetAlpha(pulse.gameObject, 0.8f * (1f - u));
                }
                else SetAlpha(pulse.gameObject, 0f);
            }

            // words
            Eyebrow.alpha = P(t, 0.25f, 0.5f);
            if (lose)
            {
                float p = P(t, 0.7f, 0.8f);
                titleBox.localScale = Vector3.one;
                titleBox.anchoredPosition = new Vector2(486f, -430f + (1f - Motion.OutCubic(p)) * 40f);
                Title.color = new Color(acc.r, acc.g, acc.b, p);
            }
            else
            {
                float p = P(t, 0.55f, 0.7f);
                titleBox.anchoredPosition = new Vector2(486f, -430f);
                titleBox.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, Motion.OutBack(p, 2.4f));
                float phase = (t - 1.2f) / 1.4f, bump = 0f;
                if (phase >= 0f && phase < (mode == Mode.Match ? 3f : 1f)) bump = Mathf.Sin((phase % 1f) * Mathf.PI);
                var c = Color.Lerp(acc, Color.white, 0.8f * bump);
                Title.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(p * 4f));
            }
            float lineStart = hasCoin ? 1.8f : 1.0f;
            line.alpha = P(t, lineStart, 0.5f);

            // the points count up and the bars fill
            scoreGroup.alpha = P(t, 0.7f, 0.5f);
            float e = Motion.OutCubic(P(t, 0.9f, 1.2f));
            scoreA.text = Mathf.RoundToInt(ptsA * e).ToString();
            scoreB.text = Mathf.RoundToInt(ptsB * e).ToString();
            SetBar(barA, ptsA, e);
            SetBar(barB, ptsB, e);

            // the coin tumbles in
            if (hasCoin)
            {
                float p = P(t, 1.7f, 0.9f);
                float pop = p < 0.6f ? Mathf.Lerp(0.2f, 1.2f, Motion.OutCubic(p / 0.6f)) : Mathf.Lerp(1.2f, 1f, (p - 0.6f) / 0.4f);
                float flip = Mathf.Max(0.12f, Mathf.Abs(Mathf.Cos(p * 4f * Mathf.PI)));
                if (p >= 1f) flip = 1f;
                coin.localScale = new Vector3(pop * flip, pop, 1f);
                SetAlpha(coin.gameObject, Mathf.Clamp01(p * 4f));
            }

            readyGroup.alpha = P(t, 2.0f, 0.5f);
            readyLab.alpha = P(t, 2.0f, 0.5f);
            homeGroup.alpha = nextGroup.alpha = withReady && iAmReady ? nextGroup.alpha : P(t, 2.1f, 0.5f);
            if (withReady && iAmReady) homeGroup.alpha = P(t, 2.1f, 0.5f);

            // edge glow on a loss
            if (lose)
            {
                float u = P(t, 0f, 1.6f);
                float a = u < 0.3f ? u / 0.3f : 1f - (u - 0.3f) / 0.7f * 0.45f;
                vignette.color = new Color(Theme.Coral.r, Theme.Coral.g, Theme.Coral.b, 0.42f * a);
            }

            TickBits(t);
        }

        void SetBar(SdfGraphic bar, int pts, float e)
        {
            var r = bar.rectTransform;
            r.sizeDelta = new Vector2(Mathf.Max(0f, BarW * Mathf.Clamp01(pts / 28f) * e), r.sizeDelta.y);
        }

        static void SetAlpha(GameObject go, float a)
        {
            var cg = go.GetComponent<CanvasGroup>();
            if (cg == null) cg = go.AddComponent<CanvasGroup>();
            cg.alpha = a;
        }

        void TickBits(float t)
        {
            if (bitCount == 0) return;
            bool win = mode != Mode.Lose;
            float W = fx.rect.width, H = fx.rect.height + 60f;
            for (int i = 0; i < bitCount; i++)
            {
                var b = bits[i];
                float u = (t - b.Delay) / b.Dur;
                bool on = u >= 0f && u <= 1f;
                if (b.G.gameObject.activeSelf != on) b.G.gameObject.SetActive(on);
                if (!on) continue;
                float fall = win ? Mathf.Lerp(u, Motion.OutCubic(u), 0.5f) : u;
                float x = b.X * W + b.Dx * u + (win ? 0f : Mathf.Sin(u * b.Sway) * 28f);
                float y = -30f + (H + 30f) * fall;
                b.Rt.anchoredPosition = new Vector2(x, -y);
                b.Rt.localEulerAngles = new Vector3(0f, 0f, win ? b.Rot * u : 0f);
                float a = win ? Mathf.Min(1f, u / 0.08f) * Mathf.Lerp(1f, 0.9f, u) : Mathf.Sin(u * Mathf.PI) * 0.7f;
                b.G.color = new Color(b.Col.r, b.Col.g, b.Col.b, a);
            }
        }

        // ------------------------------------------------------------------------------------------------ ready row

        /// <summary>Who is ready for the next deal (people only; computer seats are always ready).</summary>
        public void SetReady(IList<ReadySeat> seats)
        {
            if (seats == null) return;
            lastReady = seats;
            foreach (var g in readyViews) if (g != null) UnityEngine.Object.Destroy(g);
            readyViews.Clear();
            var d = Themes.Current;
            int n = seats.Count, count = 0;
            float span = n * 97.2f + (n - 1) * 43.2f, x0 = (CW - span) * 0.5f;
            for (int i = 0; i < n; i++)
            {
                var s = seats[i];
                if (s.Ready) count++;
                if (s.Me && s.Ready) iAmReady = true;
                var cell = UIKit.NewRect("Seat" + i, readyRow);
                SK.Place(cell, x0 + i * 140.4f, 0f, 97.2f, 198.7f);
                readyViews.Add(cell.gameObject);
                var av = UIKit.NewRect("Face", cell);
                SK.Place(av, 0f, 0f, 97.2f, 97.2f);
                LobbyKit.FaceDisc(av, 48.6f, 48.6f, 97.2f, LobbyKit.Face(s.Face), LobbyKit.Initial(s.Name), s.Ready ? Theme.Mint : Color.clear, SK.Q(0.4f), SK.Q(0.5f), SK.Q(4f));
                SK.Fade(av.gameObject, s.Ready ? 1f : 0.45f);
                var c = s.Ready ? Theme.Mint : d.Dim;
                SK.T(cell, s.Me ? "You" : s.Name, SK.Q(2.6f), c, -30f, 106f, 157.2f, 42.1f, TextAlignmentOptions.Midline);
                SK.T(cell, s.Ready ? "Ready" : "…", SK.Q(2.6f), c, -30f, 156.5f, 157.2f, 42.1f, TextAlignmentOptions.Midline);
            }
            readyLab.text = count + " of " + n + " ready";
            RefreshNext();
        }

        void RefreshNext()
        {
            if (withReady && iAmReady)
            {
                string waiting = null;
                if (lastReady != null) foreach (var s in lastReady) if (!s.Ready && !s.Me) { waiting = s.Name; break; }
                UIKit.SetLabel(nextBtn, waiting != null ? "Waiting for " + waiting + "…" : "Starting…");
                SK.SetEnabled(nextBtn, false);
            }
            else
            {
                UIKit.SetLabel(nextBtn, nextLabel);
                SK.SetEnabled(nextBtn, true);
            }
        }
    }
}
