using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>
    /// The first-run screens (design "Welcome, Share and Chat"): who is playing (name and face), how old (kept on the phone, decides whether
    /// friends tables, online play and chat are open) and the privacy agreement. Done gives back the name, face and age.
    /// </summary>
    public sealed class WelcomeSheet : LobbySheet
    {
        /// <summary>The player finished: name, face and age.</summary>
        public event Action<string, int, int> Finished;
        public readonly Button PolicyBtn, TermsBtn;

        const int MinAge = 5, MaxAge = 99;
        readonly RectTransform s1, s2, s3, faceRow;
        readonly TMP_InputField nameField;
        readonly Button next1, next2, agree;
        readonly TextMeshProUGUI ageNum;
        readonly GameObject tickMark;
        readonly SdfGraphic ageNote;
        readonly List<GameObject> faceViews = new List<GameObject>();
        int step, face, age = 18;
        bool agreed;

        string TypedName => (nameField.text ?? "").Trim();

        public WelcomeSheet(Transform parent, ArtLibrary art) : base(parent, art, "Welcome")
        {
            Silent = true;
            var d = Themes.Current;
            MakeCardPanel(1210f);
            Head("Welcome · 1 of 3", "Who is playing?", false);

            // ---- step 1: name and face
            s1 = Group("Step1");
            var box = SK.Box(s1, "NameBox", X0, 248.2f, CW, 382.8f, SK.Kind.Group, SK.Soft, SK.SoftLine);
            SK.T(box.transform, "Your name", SK.Q(2.6f), d.Dim, 36.7f, 32.4f, 779.8f, 42.1f, TextAlignmentOptions.MidlineLeft, true, false, 22f, true);
            nameField = LobbyKit.Input(box.transform, "Name", 36.7f, 100.4f, 779.8f, 120.5f, SK.Q(4.4f), d.Fg, SK.Alpha(d.Fg, 0.08f),
                SK.Alpha(SK.Line, 0.6f), "Type your name", TextAlignmentOptions.MidlineLeft, false, SK.Q(2.6f));
            nameField.characterLimit = 12;
            nameField.shouldHideMobileInput = true;
            nameField.onValueChanged.AddListener(_ => { DrawFaces(); SK.SetEnabled(next1, TypedName.Length > 0); });
            faceRow = UIKit.NewRect("Faces", box.transform);
            SK.Place(faceRow, 36.7f, 246.8f, 779.8f, 103.7f);
            var note = SK.T(s1, "Friends see this name at the table.", SK.Q(2.9f), d.Dim, X0, 248.2f + 382.8f + 16f, CW, 46.7f, TextAlignmentOptions.Midline, false);
            note.textWrappingMode = TextWrappingModes.Normal;
            next1 = SK.Btn(s1, art, "Next1", X0, 733.6f, CW, FootH, SK.Kind.Btn, d.Acc, d.Acc, d.AccFg, "Continue");
            next1.onClick.AddListener(() => Go(2));

            // ---- step 2: age
            s2 = Group("Step2");
            var blurb = SK.T(s2, "We ask so we can keep younger players safe. Your age stays on this phone.", SK.Q(2.9f), d.Dim, X0, 248.2f, CW, 100f, TextAlignmentOptions.TopLeft, false);
            blurb.textWrappingMode = TextWrappingModes.Normal;
            blurb.lineSpacing = 10f;
            float sy = 372f;
            var minus = SK.Btn(s2, art, "Minus", X0, sy + 30f, 130f, 130f, SK.Kind.X, SK.Mix(d.Sheet, d.Fg, 0.10f), SK.Line, d.Fg, "−", null, SK.Q(6.5f));
            var plus = SK.Btn(s2, art, "Plus", X0 + CW - 130f, sy + 30f, 130f, 130f, SK.Kind.X, SK.Mix(d.Sheet, d.Fg, 0.10f), SK.Line, d.Fg, "+", null, SK.Q(6.5f));
            SK.Box(s2, "Well", X0 + 154f, sy, CW - 308f, 190f, SK.Kind.Group, SK.Soft, SK.SoftLine);
            ageNum = SK.T(s2, "18", SK.Q(14f), d.Acc, X0 + 154f, sy, CW - 308f, 190f, TextAlignmentOptions.Midline, false, true);
            minus.onClick.AddListener(() => StepAge(-1));
            plus.onClick.AddListener(() => StepAge(1));
            ageNote = SK.Box(s2, "Under13", X0, 601f, CW, 220f, SK.Kind.Group, SK.Mix(d.Sheet, d.Acc, 0.08f), SK.Alpha(d.Acc, 0.5f));
            SK.T(ageNote.transform, "Under 13?", SK.Q(2.6f), d.Acc, 36.7f, 30f, 700f, 42.1f, TextAlignmentOptions.MidlineLeft, true, false, 22f, true);
            var under = SK.T(ageNote.transform, "You can still play against the computer. Tables with friends, online play and chat open at 13.", SK.Q(2.9f), d.Fg, 36.7f, 84f, CW - 73.4f, 110f, TextAlignmentOptions.TopLeft, false);
            under.textWrappingMode = TextWrappingModes.Normal;
            under.lineSpacing = 10f;
            var back2 = SK.Btn(s2, art, "Back2", X0, 860f, 364.8f, FootH, SK.Kind.Btn, SK.Mix(d.Sheet, d.Fg, 0.09f), SK.Line, d.Fg, "Back");
            next2 = SK.Btn(s2, art, "Next2", X0 + 397.2f, 860f, 456f, FootH, SK.Kind.Btn, d.Acc, d.Acc, d.AccFg, "Continue");
            back2.onClick.AddListener(() => Go(1));
            next2.onClick.AddListener(() => Go(3));

            // ---- step 3: privacy
            s3 = Group("Step3");
            string[] points =
            {
                "Your name is shown to the players at your table. Nobody else sees it.",
                "Your age and your name stay on this phone.",
                "Online tables use an anonymous ID. It is deleted when the table closes.",
                "No ads, no tracking, and we never sell data.",
            };
            float y = 248.2f;
            foreach (var p in points)
            {
                SK.Rect(s3, "Dot", X0 + 4f, y + 6f, 20f, 20f, d.Acc, 4f);
                var t = SK.T(s3, p, SK.Q(2.9f), d.Fg, X0 + 52f, y, CW - 52f, 96f, TextAlignmentOptions.TopLeft, false);
                t.textWrappingMode = TextWrappingModes.Normal;
                t.lineSpacing = 8f;
                y += 110f;
            }
            y += Gap - 14f;
            PolicyBtn = Link(s3, "Privacy Policy", X0, y, 380f);
            TermsBtn = Link(s3, "Terms of Use", X0 + 420f, y, 380f);
            y += 56f + Gap;
            var check = SK.Box(s3, "Agree", X0, y, CW, 150f, SK.Kind.Group, SK.Soft, SK.SoftLine);
            check.raycastTarget = true;
            var checkBtn = check.gameObject.AddComponent<Button>();
            checkBtn.targetGraphic = check;
            checkBtn.transition = Selectable.Transition.None;
            var tickBox = SK.Box(check.transform, "Tick", 36.7f, 40f, 70f, 70f, SK.Kind.Match, Color.clear, d.Acc, 4f);
            var tick = SK.Icon(tickBox.transform, art, "sk-check", 12f, 12f, 46f, d.Acc);
            tickMark = tick.gameObject;
            var ct = SK.T(check.transform, "I have read and agree to the Privacy Policy and the Terms of Use.", SK.Q(2.9f), d.Fg, 134f, 16f, CW - 134f - 30f, 118f, TextAlignmentOptions.MidlineLeft, false);
            ct.textWrappingMode = TextWrappingModes.Normal;
            ct.lineSpacing = 8f;
            checkBtn.onClick.AddListener(() => { agreed = !agreed; Fx.Toggle(); ApplyAgree(); });
            y += 150f + Gap;
            var back3 = SK.Btn(s3, art, "Back3", X0, y, 364.8f, FootH, SK.Kind.Btn, SK.Mix(d.Sheet, d.Fg, 0.09f), SK.Line, d.Fg, "Back");
            agree = SK.Btn(s3, art, "Agree", X0 + 397.2f, y, 456f, FootH, SK.Kind.Btn, d.Acc, d.Acc, d.AccFg, "Agree and play");
            back3.onClick.AddListener(() => Go(2));
            agree.onClick.AddListener(() => { if (agreed) Finished?.Invoke(TypedName, face, age); });

            var lifter = Root.gameObject.AddComponent<KeyboardLift>();
            lifter.Root = Root;
            lifter.Panel = Panel;
            lifter.Apply = SetLift;
        }

        RectTransform Group(string name)
        {
            var g = UIKit.NewRect(name, Panel);
            SK.Place(g, 0f, 0f, 972f, 1300f);
            return g;
        }

        /// <summary>An underlined accent-coloured link with a generous tap area.</summary>
        static Button Link(Transform p, string text, float x, float y, float w)
        {
            var d = Themes.Current;
            var hit = SK.Rect(p, "Link", x, y, w, 56f, Color.clear);
            hit.raycastTarget = true;
            var b = hit.gameObject.AddComponent<Button>();
            b.targetGraphic = hit;
            b.transition = Selectable.Transition.None;
            SK.T(hit.transform, "<u>" + text + "</u>", SK.Q(3f), d.Acc, 0f, 0f, w, 56f, TextAlignmentOptions.MidlineLeft, true);
            return b;
        }

        /// <summary>Starts from the first screen, filled in with what is already saved (if anything).</summary>
        public void Begin(string name, int faceIndex, int savedAge)
        {
            nameField.SetTextWithoutNotify(name ?? "");
            face = Mathf.Clamp(faceIndex, 0, LobbyKit.Faces.Length - 1);
            age = savedAge >= MinAge ? savedAge : 18;
            agreed = false;
            ageNum.text = age.ToString();
            DrawFaces();
            SK.SetEnabled(next1, TypedName.Length > 0);
            ApplyAgree();
            Go(1);
            Show();
        }

        /// <summary>Shows screen 1, 2 or 3.</summary>
        public void Go(int s)
        {
            step = s;
            s1.gameObject.SetActive(s == 1);
            s2.gameObject.SetActive(s == 2);
            s3.gameObject.SetActive(s == 3);
            Eyebrow.text = s == 1 ? "Welcome · 1 of 3" : s == 2 ? "A quick question · 2 of 3" : "One last thing · 3 of 3";
            Title.text = s == 1 ? "Who is playing?" : s == 2 ? "How old are you?" : "Your privacy";
            SetPanelHeight(s == 1 ? 932f : s == 2 ? 1060f : 1210f);
        }

        void StepAge(int dir)
        {
            age = Mathf.Clamp(age + dir, MinAge, MaxAge);
            ageNum.text = age.ToString();
            Fx.Toggle();
        }

        void ApplyAgree()
        {
            tickMark.SetActive(agreed);
            SK.SetEnabled(agree, agreed);
        }

        void DrawFaces()
        {
            foreach (var g in faceViews) if (g != null) UnityEngine.Object.Destroy(g);
            faceViews.Clear();
            var d = Themes.Current;
            string initial = LobbyKit.Initial(nameField.text);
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
