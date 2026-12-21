using System;
using Game28.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>"Choose your game": Single Round or Multi Round, shown when Play is pressed.</summary>
    public sealed class GameModeSheet : LobbySheet
    {
        public readonly Button StartBtn;
        readonly RectTransform cards, levelRow;
        bool single;
        BotLevel level;

        public bool Single => single;

        public GameModeSheet(Transform parent, ArtLibrary art) : base(parent, art, "GameMode")
        {
            var d = Themes.Current;
            MakeCardPanel(1300f);
            Head("Play with the computer", "Choose your game", true);
            cards = UIKit.NewRect("Cards", Panel);
            SK.Place(cards, 0f, 0f, 972f, 800f);
            levelRow = UIKit.NewRect("Level", Panel);
            SK.Place(levelRow, 0f, 0f, 972f, 1200f);
            StartBtn = SK.Btn(Panel, art, "Start", X0, 1090f, CW, FootH, SK.Kind.Btn, d.Acc, d.Acc, d.AccFg, "Start", "sk-play");
            Draw();
        }

        public void Open()
        {
            single = GameMode.Single;
            level = Difficulty.Level;
            Show();
            Draw(); // after Show: the description is measured to place Start under it, which needs the sheet active
        }

        /// <summary>Saves the choice and returns it; the caller starts the game.</summary>
        public bool Commit()
        {
            GameMode.Single = single;
            Difficulty.Level = level;
            return single;
        }

        void Draw()
        {
            for (int i = cards.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(cards.GetChild(i).gameObject);
            Card(248.2f, true, "Single Round", "One deal only. It ends with a win or a loss, with no game points.", "Same bidding, same rules");
            Card(248.2f + 231.5f + Gap, false, "Multi Round", "Play for game points. The first team to 15 wins the match.", "Overcall 22 to 27 or Single Hand");
            DrawLevel();
        }

        /// <summary>Three choices side by side for the computer players, with a line about the one chosen. The rules are the same at every level.</summary>
        void DrawLevel()
        {
            for (int i = levelRow.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(levelRow.GetChild(i).gameObject);
            var d = Themes.Current;
            // the same 38.9 px gap under the second card as between the cards, then the label, its 17 px gap, the buttons
            float y = 248.2f + 2f * 231.5f + 2f * Gap;
            SK.T(levelRow, "Difficulty level", SK.Q(2.6f), d.Dim, X0 + SK.Q(1f), y, 600f, 42.1f, TextAlignmentOptions.MidlineLeft, true, false, 22f, true);
            y += 42.1f + 17.3f;
            float w = (CW - 40f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                var lv = (BotLevel)i;
                bool on = level == lv;
                var b = SK.Btn(levelRow, Art, "Level" + i, X0 + i * (w + 20f), y, w, 110f, SK.Kind.Btn,
                    on ? d.Acc : SK.Soft, on ? d.Acc : SK.SoftLine, on ? d.AccFg : d.Fg, Difficulty.Name(lv), null, SK.Q(2.9f));
                b.onClick.AddListener(() =>
                {
                    if (level == lv) return;
                    level = lv;
                    Fx.Toggle();
                    DrawLevel();
                });
            }
            y += 110f + 24f;
            var blurb = SK.T(levelRow, Difficulty.Blurb(level), SK.Q(2.7f), d.Dim, X0 + SK.Q(1f), y, CW - 20f, 80f, TextAlignmentOptions.TopLeft, false);
            blurb.textWrappingMode = TextWrappingModes.Normal;
            blurb.ForceMeshUpdate();
            y += Mathf.Max(40f, blurb.GetPreferredValues(blurb.text, CW - 20f, 0f).y) + 12f;
            string offer = Difficulty.Suggestion(level, out _);
            if (offer != null)
            {
                var note = SK.T(levelRow, offer, SK.Q(2.7f), d.Acc, X0 + SK.Q(1f), y, CW - 20f, 70f, TextAlignmentOptions.TopLeft, false);
                note.textWrappingMode = TextWrappingModes.Normal;
                y += Mathf.Max(40f, note.GetPreferredValues(note.text, CW - 20f, 0f).y) + 12f;
            }
            // Start sits one gap under the text, and the sheet ends its usual padding below it
            y += Gap - 12f;
            SK.Place((RectTransform)StartBtn.transform, X0, y, CW, FootH);
            SetPanelHeight(y + FootH + 54f);
        }

        void Card(float y, bool isSingle, string title, string line, string foot)
        {
            var d = Themes.Current;
            bool on = single == isSingle;
            var b = SK.Btn(cards, Art, title, X0, y, CW, 231.5f, SK.Kind.Group, on ? SK.Mix(d.Sheet, d.Acc, 0.16f) : SK.Soft, on ? d.Acc : SK.SoftLine, d.Fg, null);
            var t = b.transform;
            SK.T(t, title, SK.Q(4.4f), d.Fg, 36.7f, 30f, 640f, 71.3f, TextAlignmentOptions.MidlineLeft);
            var s = SK.T(t, line, SK.Q(2.9f), d.Dim, 36.7f, 105f, 780f, 81.4f, TextAlignmentOptions.TopLeft, false);
            s.textWrappingMode = TextWrappingModes.Normal;
            s.lineSpacing = 8f;
            if (on) SK.T(t, "Selected", SK.Q(2.6f), d.Acc, 600f, 38f, 216f, 56f, TextAlignmentOptions.MidlineRight, true, false, 14f, true);
            b.onClick.AddListener(() =>
            {
                if (single == isSingle) return;
                single = isSingle;
                Fx.Toggle();
                Draw();
            });
        }
    }
}
