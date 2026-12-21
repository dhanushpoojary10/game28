using System;
using Game28.Game.Net;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>
    /// Quick chat at a shared table (design "Welcome, Share and Chat", screen 7): a panel of ready-made phrases docked at the bottom. A tap
    /// sends the phrase (it shows as a bubble beside your seat on every phone) and closes the panel. Mute hides everyone's phrases on this
    /// phone only.
    /// </summary>
    public sealed class ChatSheet : Sheet
    {
        const string MuteKey = "g28.chatmute";
        public const float CooldownSeconds = 3f;
        const float X0 = 59.4f, CW = 853.2f, Gap = 30f, ChipH = 100f;

        /// <summary>The player chose a phrase (its number in <see cref="ChatPhrases"/>).</summary>
        public event Action<int> Picked;
        /// <summary>Whether this phone hides other players' phrases.</summary>
        public static bool Muted
        {
            get => PlayerPrefs.GetInt(MuteKey, 0) == 1;
            private set { PlayerPrefs.SetInt(MuteKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        readonly Button[] chips = new Button[8];
        readonly Button muteBtn;
        readonly TextMeshProUGUI hint;
        float nextAllowed;

        public ChatSheet(Transform parent, ArtLibrary art) : base(parent, art, "ChatSheet", 0.55f)
        {
            Silent = true;
            var d = Themes.Current;
            float h = 54f + 44f + 24f + 4 * ChipH + 3 * 20f + Gap + 110f + 54f;
            MakeCardPanel(h);
            Panel.anchorMin = new Vector2(0f, 0f);
            Panel.anchorMax = new Vector2(1f, 0f);
            Panel.pivot = new Vector2(0.5f, 0f);
            Panel.offsetMin = new Vector2(54f, 40f);
            Panel.offsetMax = new Vector2(-54f, 40f + h);

            // a tap outside the panel closes it
            var scrim = Root.Find("Scrim").gameObject;
            scrim.AddComponent<Button>().onClick.AddListener(Hide);

            SK.T(Panel, "Say something", SK.Q(2.7f), d.Dim, X0, 54f, 500f, 44f, TextAlignmentOptions.MidlineLeft, true, false, 22f, true);
            hint = SK.T(Panel, "Tap to send", SK.Q(2.5f), d.Acc, X0 + CW - 360f, 54f, 360f, 44f, TextAlignmentOptions.MidlineRight, true, false, 14f, true);
            float w = (CW - 20f) * 0.5f, y0 = 54f + 44f + 24f;
            for (int i = 0; i < 8; i++)
            {
                int id = i;
                float x = X0 + (i % 2) * (w + 20f), y = y0 + (i / 2) * (ChipH + 20f);
                chips[i] = SK.Btn(Panel, art, "Chip" + i, x, y, w, ChipH, SK.Kind.Btn, SK.Mix(d.Sheet, d.Fg, 0.08f), SK.Alpha(SK.Line, 0.7f), d.Fg, ChatPhrases.Text(i), null, SK.Q(3.2f));
                chips[i].onClick.AddListener(() => Pick(id));
            }
            float by = y0 + 4 * ChipH + 3 * 20f + Gap;
            muteBtn = SK.Btn(Panel, art, "Mute", X0, by, (CW - 20f) * 0.5f, 110f, SK.Kind.Btn, SK.Mix(d.Sheet, d.Fg, 0.08f), d.Acc, d.Acc, "Mute chat", null, SK.Q(3.2f));
            muteBtn.onClick.AddListener(() => { Muted = !Muted; Fx.Toggle(); ApplyMute(); });
            var close = SK.Btn(Panel, art, "Close", X0 + (CW - 20f) * 0.5f + 20f, by, (CW - 20f) * 0.5f, 110f, SK.Kind.Btn, SK.Mix(d.Sheet, d.Fg, 0.08f), SK.Line, d.Fg, "Close", null, SK.Q(3.2f));
            close.onClick.AddListener(Hide);
        }

        /// <summary>Opens the panel; phrases are dimmed for a few seconds after one was sent.</summary>
        public void Open()
        {
            ApplyMute();
            bool wait = Time.unscaledTime < nextAllowed;
            foreach (var c in chips) SK.SetEnabled(c, !wait);
            hint.text = wait ? "Wait a moment" : "Tap to send";
            Show();
        }

        void Pick(int id)
        {
            if (Time.unscaledTime < nextAllowed) return;
            nextAllowed = Time.unscaledTime + CooldownSeconds;
            Hide();
            Picked?.Invoke(id);
        }

        void ApplyMute() => UIKit.SetLabel(muteBtn, Muted ? "Unmute chat" : "Mute chat");
    }
}
