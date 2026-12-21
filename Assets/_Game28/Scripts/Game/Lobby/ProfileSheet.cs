using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>
    /// "Your name": opened from the player chip on the start screen. A name field and the six face colours, then Save. The name and face are
    /// kept on the phone (the same ones the Play together screen uses), shown on the start screen, and told to friends at a shared table.
    /// </summary>
    public sealed class ProfileSheet : LobbySheet
    {
        public readonly Button SaveBtn;
        public readonly TMP_InputField NameField;
        readonly List<GameObject> faceViews = new List<GameObject>();
        readonly RectTransform faceRow;
        int face;

        /// <summary>The name as typed, trimmed; empty when the player left it blank (the start screen then says Guest Player).</summary>
        public string PlayerName => (NameField.text ?? "").Trim();
        public int Face => face;

        public ProfileSheet(Transform parent, ArtLibrary art) : base(parent, art, "Profile")
        {
            var d = Themes.Current;
            float saveY = 248.2f + 382.8f + 70f;
            MakeCardPanel(saveY + FootH + 54f);
            Head("Your profile", "Your name", true);

            var box = SK.Box(Panel, "NameBox", X0, 248.2f, CW, 382.8f, SK.Kind.Group, SK.Soft, SK.SoftLine);
            SK.T(box.transform, "Name at the table", SK.Q(2.6f), d.Dim, 36.7f, 32.4f, 779.8f, 42.1f, TextAlignmentOptions.MidlineLeft, true, false, 22f, true);
            NameField = LobbyKit.Input(box.transform, "Name", 36.7f, 100.4f, 779.8f, 120.5f, SK.Q(4.4f), d.Fg, SK.Alpha(d.Fg, 0.08f),
                SK.Alpha(SK.Line, 0.6f), "Type your name", TextAlignmentOptions.MidlineLeft, false, SK.Q(2.6f));
            NameField.characterLimit = 12;
            NameField.shouldHideMobileInput = true; // the sheet lifts above the keyboard, so no second text bar on top of it
            NameField.onValueChanged.AddListener(_ => DrawFaces());
            faceRow = UIKit.NewRect("Faces", box.transform);
            SK.Place(faceRow, 36.7f, 246.8f, 779.8f, 103.7f);

            var note = SK.T(Panel, "Friends see this name at the table.", SK.Q(2.9f), d.Dim, X0, 248.2f + 382.8f + 16f, CW, 46.7f, TextAlignmentOptions.Midline, false);
            note.textWrappingMode = TextWrappingModes.Normal;

            SaveBtn = SK.Btn(Panel, art, "Save", X0, saveY, CW, FootH, SK.Kind.Btn, d.Acc, d.Acc, d.AccFg, "Save");
            CloseBtn.onClick.AddListener(() => Hide());

            var lifter = Root.gameObject.AddComponent<KeyboardLift>();
            lifter.Root = Root;
            lifter.Panel = Panel;
            lifter.Apply = SetLift;
        }

        /// <summary>Shows the saved name and face when the sheet opens.</summary>
        public void Set(string name, int faceIndex)
        {
            NameField.SetTextWithoutNotify(name ?? "");
            face = Mathf.Clamp(faceIndex, 0, LobbyKit.Faces.Length - 1);
            DrawFaces();
        }

        void DrawFaces()
        {
            foreach (var g in faceViews) if (g != null) UnityEngine.Object.Destroy(g);
            faceViews.Clear();
            var d = Themes.Current;
            string initial = LobbyKit.Initial(NameField.text);
            for (int i = 0; i < LobbyKit.Faces.Length; i++)
            {
                int idx = i;
                var cell = UIKit.NewRect("Face" + i, faceRow);
                SK.Place(cell, i * 123.1f - 20f, -20f, 143.7f, 143.7f);
                faceViews.Add(cell.gameObject);
                bool on = i == face;
                LobbyKit.FaceDisc(cell, 71.85f, 71.85f, 103.7f, LobbyKit.Faces[i], initial, on ? d.Acc : SK.Alpha(SK.Line, 0.4f),
                    on ? SK.Q(0.6f) : SK.Q(0.3f), SK.Q(0.5f), SK.Q(4.6f));
                var hit = SK.Rect(cell, "Hit", 20f, 20f, 103.7f, 103.7f, Color.clear, 999f);
                hit.raycastTarget = true;
                var b = hit.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => { face = idx; Fx.Toggle(); DrawFaces(); });
            }
        }
    }
}
