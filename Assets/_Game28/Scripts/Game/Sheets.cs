using System;
using System.Collections.Generic;
using System.Linq;
using Game28.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game28.Game
{
    /// <summary>Rule presets: built in (Standard) plus named custom ones, saved on the device.</summary>
    public static class PresetStore
    {
        [Serializable]
        public class Saved
        {
            public string name;
            public RuleSet rules;
        }

        [Serializable]
        class Bag
        {
            public List<Saved> items = new List<Saved>();
        }

        const string BagKey = "g28.presets";
        const string RulesKey = "g28.rules";
        static Bag bag = new Bag();

        public static RuleSet Current = RuleSet.Standard();
        public static IReadOnlyList<Saved> Custom => bag.items;

        public static IEnumerable<Saved> All()
        {
            yield return new Saved { name = "Standard", rules = RuleSet.Standard() };
            foreach (var s in bag.items) yield return s;
        }

        public static void Load()
        {
            try
            {
                string j = PlayerPrefs.GetString(BagKey, "");
                bag = string.IsNullOrEmpty(j) ? new Bag() : JsonUtility.FromJson<Bag>(j) ?? new Bag();
                string c = PlayerPrefs.GetString(RulesKey, "");
                if (!string.IsNullOrEmpty(c)) Current = JsonUtility.FromJson<RuleSet>(c) ?? RuleSet.Standard();
                // the match target is fixed at 15 for now; older saves carried 6 or 10
                Current.GameTo = RuleSet.HouseGameTo;
                foreach (var item in bag.items) if (item.rules != null) item.rules.GameTo = RuleSet.HouseGameTo;
                // the mode is chosen per game: older saves carried no mode
                Current.Mode = MatchMode.Multi;
                foreach (var item in bag.items) if (item.rules != null) item.rules.Mode = MatchMode.Multi;
                // the opening bid and "must cut" are fixed now; older saves carried 15 or 16 and "may cut"
                Normalize(Current);
                foreach (var item in bag.items) if (item.rules != null) Normalize(item.rules);
            }
            catch (Exception)
            {
                bag = new Bag();
                Current = RuleSet.Standard();
            }
        }

        static void Normalize(RuleSet r)
        {
            r.MinBid = 14;
            r.MustCutAfterAsk = true;
            r.MinOvercall = r.OvercallFloor;
        }

        public static void SaveCurrent()
        {
            PlayerPrefs.SetString(RulesKey, JsonUtility.ToJson(Current));
            PlayerPrefs.SetString(BagKey, JsonUtility.ToJson(bag));
            PlayerPrefs.Save();
        }

        public static string NameFor(RuleSet rules)
        {
            foreach (var p in All()) if (p.rules.SameAs(rules)) return p.name;
            return "Custom";
        }

        public static void SaveAsNew()
        {
            int n = bag.items.Count + 1;
            bag.items.Add(new Saved { name = "My rules " + n, rules = Current.Clone() });
            SaveCurrent();
        }

        public static void DeleteCustom(int index)
        {
            if (index < 0 || index >= bag.items.Count) return;
            bag.items.RemoveAt(index);
            SaveCurrent();
        }
    }

    /// <summary>
    /// The soft shadow and the faint accent glow behind a dialog panel, so it reads as a raised surface over the dimmed screen. It follows
    /// the panel every frame (its size, position and the open animation's scale), so panels that change height need nothing extra.
    /// </summary>
    sealed class PanelHalo : MonoBehaviour
    {
        const float ShadeBlur = 70f, GlowBlur = 38f, ShadeDrop = 26f;
        RectTransform panel, self, shadeRt, glowRt;
        SdfGraphic shade, glow;

        public static void Attach(RectTransform panel, float radius)
        {
            var go = new GameObject("PanelHalo", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(panel.parent, false);
            rt.SetSiblingIndex(panel.GetSiblingIndex());
            var h = go.AddComponent<PanelHalo>();
            h.panel = panel;
            h.self = rt;
            h.shade = Sdf.Shadow(rt, "Shade", new Color(0f, 0f, 0f, 0.7f), ShadeBlur, Vector2.one, radius);
            h.glow = Sdf.Shadow(rt, "Glow", SK.Alpha(Theme.Gold, 0.3f), GlowBlur, Vector2.one, radius);
            h.shadeRt = h.shade.rectTransform;
            h.glowRt = h.glow.rectTransform;
            h.shadeRt.anchorMin = h.shadeRt.anchorMax = h.glowRt.anchorMin = h.glowRt.anchorMax = new Vector2(0.5f, 0.5f);
            h.shadeRt.pivot = h.glowRt.pivot = new Vector2(0.5f, 0.5f);
            h.Follow();
        }

        void LateUpdate() => Follow();

        void Follow()
        {
            if (panel == null) { Destroy(gameObject); return; }
            self.anchorMin = panel.anchorMin;
            self.anchorMax = panel.anchorMax;
            self.pivot = panel.pivot;
            self.offsetMin = panel.offsetMin;
            self.offsetMax = panel.offsetMax;
            self.localScale = panel.localScale;
            Vector2 size = panel.rect.size;
            Fit(shade, shadeRt, size, ShadeBlur, -ShadeDrop);
            Fit(glow, glowRt, size, GlowBlur, 0f);
        }

        static void Fit(SdfGraphic g, RectTransform rt, Vector2 size, float blur, float drop)
        {
            var box = size + Vector2.one * (2f * (blur + 4f));
            if (rt.sizeDelta != box) rt.sizeDelta = box;
            var pos = new Vector2(0f, drop);
            if (rt.anchoredPosition != pos) rt.anchoredPosition = pos;
            g.SetPrm(blur, size.x, size.y, g.prm.w);
        }
    }

    /// <summary>A full-screen layer with a dimming scrim and a panel that fades in.</summary>
    public abstract class Sheet
    {
        /// <summary>How dark every dialog's backdrop is. The bid bar has none: the table dimmer behind it does that job.</summary>
        public const float ScrimAlpha = 0.86f;

        public RectTransform Root { get; }
        bool hasScrim;
        protected RectTransform Panel;
        protected readonly ArtLibrary Art;
        readonly CanvasGroup group;
        /// <summary>Sheets that have their own event sounds (bidding, the round result) skip the open and close whoosh.</summary>
        protected bool Silent;

        // ---- one dialog at a time ---------------------------------------------------------------------------------------------------------------

        /// <summary>What a dialog is. A bigger rank wins: when it opens it closes every open dialog of a smaller rank, so two dialogs never lie on top of each other.</summary>
        public const int RankPlayer = 0, RankTable = 1, RankTableGone = 2;

        /// <summary>0 a dialog the player opened (menu, rules, settings, chat, a lobby step), 1 something that happens at the table (the bid bar, an
        /// event, the round result), 2 the table is gone (the host left, the connection failed).</summary>
        protected virtual int Standing => RankPlayer;

        static readonly List<Sheet> every = new List<Sheet>();

        /// <summary>Whether a dialog of this rank may open while dialogs of these ranks are open. Something that happens at the table never opens
        /// over the "table is gone" dialog; the player's own dialogs are not held back here (a button on the dialog that is open decides what comes next).</summary>
        public static bool MayOpen(int rank, IEnumerable<int> openRanks) => rank != RankTable || !openRanks.Contains(RankTableGone);

        /// <summary>The open dialogs that must close for one of this rank to open: every smaller rank.</summary>
        public static bool MustClose(int openRank, int rank) => openRank < rank;

        IEnumerable<Sheet> OpenOthers()
        {
            every.RemoveAll(s => s.Root == null); // dialogs of an earlier theme build are gone
            return every.Where(s => s != this && s.Root.gameObject.activeSelf).ToList();
        }

        protected Sheet(Transform parent, ArtLibrary art, string name, float scrimAlpha)
        {
            Art = art;
            every.Add(this);
            Root = UIKit.NewRect(name, parent);
            UIKit.Fill(Root);
            group = Root.gameObject.AddComponent<CanvasGroup>();
            var scrim = UIKit.Img(Root, "Scrim", null, new Color(Theme.Scrim.r, Theme.Scrim.g, Theme.Scrim.b, scrimAlpha), true);
            UIKit.Fill(scrim.rectTransform);
            hasScrim = scrimAlpha > 0f;
            Root.gameObject.SetActive(false);
        }

        void AddHalo(float radius)
        {
            if (hasScrim && Panel != null) PanelHalo.Attach(Panel, radius);
        }

        protected RectTransform MakePanel(float left, float top, float right, float bottom, float corner = 70f)
        {
            var bg = UIKit.Plaque(Root, "Panel", 34f, Theme.Brass, Theme.Sheet, true, 4f);
            // The panel keeps the height it was designed for (2340 minus its top and bottom margins) and sits where those margins put it
            // relative to the screen centre. Stretching it to the real screen height squeezed it on phones whose usable screen is shorter
            // than 2340, so its rows spilled out of the bottom.
            var r = bg.rectTransform;
            float h = 2340f - top - bottom;
            float off = (bottom - top) * 0.5f;
            r.anchorMin = new Vector2(0f, 0.5f);
            r.anchorMax = new Vector2(1f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.offsetMin = new Vector2(left, off - h * 0.5f);
            r.offsetMax = new Vector2(-right, off + h * 0.5f);
            Panel = r;
            AddHalo(34f);
            return Panel;
        }

        /// <summary>The sheet panel of the redesigned menu and bid sheets: 972 px wide, centred, with the theme's border and an inner hairline.</summary>
        protected RectTransform MakeCardPanel(float height)
        {
            var bg = SK.Box(Root, "Panel", 0f, 0f, 972f, height, SK.Kind.Panel, Theme.Sheet, SK.Line, 4.86f);
            bg.raycastTarget = true;
            var r = bg.rectTransform;
            r.anchorMin = new Vector2(0f, 0.5f);
            r.anchorMax = new Vector2(1f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            Panel = r;
            SetPanelHeight(height);
            SK.PanelRule(r, 972f, height);
            AddHalo(34f);
            return r;
        }

        float panelH, lift;

        protected void SetPanelHeight(float height)
        {
            panelH = height;
            ApplyPanel();
        }

        /// <summary>Moves a card panel up by this many canvas px (the phone's keyboard is open); 0 puts it back in the middle.</summary>
        protected void SetLift(float px)
        {
            if (Mathf.Approximately(lift, px)) return;
            lift = px;
            if (Panel != null && panelH > 0f) ApplyPanel();
        }

        void ApplyPanel()
        {
            Panel.offsetMin = new Vector2(54f, -panelH * 0.5f + lift);
            Panel.offsetMax = new Vector2(-54f, panelH * 0.5f + lift);
        }

        public virtual void Show()
        {
            var others = OpenOthers().ToList();
            if (!MayOpen(Standing, others.Select(s => s.Standing))) return;
            foreach (var s in others) if (MustClose(s.Standing, Standing)) s.Hide();
            if (!Silent && !Root.gameObject.activeSelf) Fx.SheetOpen();
            Root.gameObject.SetActive(true);
            Root.SetAsLastSibling();
            Tw.Start(Tw.Run(0.28f, k =>
            {
                if (Root == null) return;
                group.alpha = k;
                if (Panel != null) Panel.localScale = Vector3.one * Mathf.LerpUnclamped(0.94f, 1f, k);
            }, Tw.OutCubic));
        }

        public virtual void Hide()
        {
            if (!Silent && Root.gameObject.activeSelf) Fx.SheetClose();
            Root.gameObject.SetActive(false);
        }

        public bool IsOpen => Root.gameObject.activeSelf;

        protected TextMeshProUGUI Label(Transform p, string text, float size, Color c, Vector2 anchor, Vector2 pos, Vector2 box,
            FontStyles style = FontStyles.Bold, TextAlignmentOptions al = TextAlignmentOptions.Center)
        {
            var t = UIKit.Txt(p, "Text", text, size, c, style, al);
            UIKit.Place(t.rectTransform, anchor, pos, box);
            return t;
        }
    }

    // ======================================================================== house rules

    public sealed class HouseRulesSheet : Sheet
    {
        RectTransform presetRow, rulesBody;
        readonly List<GameObject> spawned = new List<GameObject>();
        TextMeshProUGUI status;
        Action changed;

        public HouseRulesSheet(Transform parent, ArtLibrary art, Action onChanged) : base(parent, art, "HouseRulesSheet", Sheet.ScrimAlpha)
        {
            changed = onChanged;
            MakePanel(0, 330, 0, 0, 90f);
            UIKit.Display(Label(Panel, "House rules", 68, Theme.Txt, new Vector2(0.5f, 1), new Vector2(-60, -90), new Vector2(800, 100), FontStyles.Bold, TextAlignmentOptions.Left));
            var close = UIKit.IconBtn(Panel, "Close", art.Get("icon-close"), 110, () => { Hide(); });
            UIKit.Place((RectTransform)close.transform, new Vector2(1, 1), new Vector2(-34, -34), new Vector2(110, 110));
            Label(Panel, "Every table plays 28 a little differently. Start from a preset, change anything, and save it. Changes apply from the next deal.",
                32, Theme.TxtDim, new Vector2(0.5f, 1), new Vector2(0, -215), new Vector2(920, 130), FontStyles.Bold);
            presetRow = UIKit.NewRect("Presets", Panel);
            UIKit.Place(presetRow, new Vector2(0.5f, 1), new Vector2(0, -370), new Vector2(960, 110));
            rulesBody = UIKit.NewRect("Rules", Panel);
            UIKit.Place(rulesBody, new Vector2(0.5f, 1), new Vector2(0, -520), new Vector2(960, 900));
            status = Label(Panel, "", 34, Theme.Gold, new Vector2(0.5f, 0), new Vector2(0, 220), new Vector2(920, 50));
            var save = UIKit.Btn(Panel, "Save", "Save as new preset", Theme.Glass2, Theme.Txt, 44, () => { PresetStore.SaveAsNew(); Rebuild(); }, 46f);
            UIKit.Place((RectTransform)save.transform, new Vector2(0.5f, 0), new Vector2(0, 60), new Vector2(760, 130));
        }

        public override void Show()
        {
            Rebuild();
            base.Show();
        }

        void Rebuild()
        {
            foreach (var g in spawned) if (g != null) UnityEngine.Object.Destroy(g);
            spawned.Clear();
            var cur = PresetStore.Current;
            string active = PresetStore.NameFor(cur);
            status.text = "Playing by: " + active + (active == "Custom" ? " (not saved)" : "");

            float x = 0;
            int customIndex = 0;
            var all = PresetStore.All().ToList();
            for (int i = 0; i < all.Count; i++)
            {
                var p = all[i];
                bool on = p.name == active;
                bool builtin = i < 2;
                int ci = i - 2;
                float w = Mathf.Max(190f, p.name.Length * 26f + 60f);
                var b = UIKit.Btn(presetRow, "Preset", p.name, on ? Theme.Paper : Theme.Glass2, on ? Theme.Ink : Theme.Txt, 38, () =>
                {
                    PresetStore.Current = p.rules.Clone();
                    PresetStore.SaveCurrent();
                    Rebuild();
                    changed?.Invoke();
                }, 44f);
                UIKit.Place((RectTransform)b.transform, new Vector2(0, 0.5f), new Vector2(x, 0), new Vector2(w, 96), new Vector2(0, 0.5f));
                spawned.Add(b.gameObject);
                x += w + 14;
                if (!builtin)
                {
                    customIndex = ci;
                    var del = UIKit.Btn(presetRow, "Del", "×", Theme.Glass2, Theme.Coral, 48, () => { PresetStore.DeleteCustom(ci); Rebuild(); }, 44f);
                    UIKit.Place((RectTransform)del.transform, new Vector2(0, 0.5f), new Vector2(x - 4, 0), new Vector2(84, 96), new Vector2(0, 0.5f));
                    spawned.Add(del.gameObject);
                    x += 84 + 14;
                }
            }

            float y = 0;
            AddRule("Minimum overcall bid", "Lowest Stage 2 overcall", new[] { "22", "23", "24" }, cur.OvercallFloor - RuleSet.DefaultMinOvercall, i => { cur.MinOvercall = RuleSet.DefaultMinOvercall + i; }, ref y);
        }

        void AddRule(string label, string sub, string[] options, int selected, Action<int> set, ref float y)
        {
            var row = UIKit.NewRect("Rule", rulesBody);
            UIKit.Place(row, new Vector2(0.5f, 1), new Vector2(0, -y), new Vector2(960, 150), new Vector2(0.5f, 1));
            spawned.Add(row.gameObject);
            var l = UIKit.Txt(row, "Label", label, 40, Theme.Txt, FontStyles.Bold, TextAlignmentOptions.Left);
            UIKit.Place(l.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 26), new Vector2(520, 56), new Vector2(0, 0.5f));
            var s = UIKit.Txt(row, "Sub", sub, 30, Theme.TxtDim, FontStyles.Bold, TextAlignmentOptions.Left);
            UIKit.Place(s.rectTransform, new Vector2(0, 0.5f), new Vector2(0, -28), new Vector2(520, 44), new Vector2(0, 0.5f));

            float bw = options.Length == 3 ? 124f : 190f;
            float x = 0;
            var buttons = new Button[options.Length];
            for (int i = options.Length - 1; i >= 0; i--)
            {
                int idx = i;
                bool on = i == selected;
                var b = UIKit.Btn(row, "Opt", options[i], on ? Theme.Paper : Theme.Glass2, on ? Theme.Ink : Theme.Txt, 34, null, 36f);
                UIKit.Place((RectTransform)b.transform, new Vector2(1, 0.5f), new Vector2(-x, 0), new Vector2(bw + (options[i].Length > 7 ? 40 : 0), 96), new Vector2(1, 0.5f));
                x += bw + (options[i].Length > 7 ? 40 : 0) + 10;
                buttons[i] = b;
                b.onClick.AddListener(() =>
                {
                    set(idx);
                    PresetStore.SaveCurrent();
                    Rebuild();
                    changed?.Invoke();
                });
            }
            y += 160;
        }
    }
}
