using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game28.Core;
using UnityEngine;

namespace Game28.Game
{
    /// <summary>
    /// Runs a match of 28 against three computer players: deal, bid, hidden trump, eight tricks, result.
    /// The rules live in Game28.Core. This class only drives the screens and animations from the Round state.
    /// </summary>
    public sealed partial class GameController : MonoBehaviour
    {
        ArtLibrary art;
        SoundBank sound;
        HomeView home;
        bool homeBuilt;
        TableView table;
        BidSheet bidSheet;
        ResultSheet resultSheet;
        RulesSheet rulesSheet;
        ProfileSheet profileSheet;
        GameModeSheet gameModeSheet;
        HouseRulesSheet houseSheet;
        MenuSheet menuSheet;

        readonly System.Random rng = new System.Random();
        readonly string[] names = { "You", "Lena", "Asha", "Marco" };
        TableSession session;
        TablePresenter presenter;
        Coroutine flow;

        /// <summary>Editor-only testing aid: the human seat is played by a bot (menu Game28 > Toggle Auto Player).</summary>
        bool auto;

        Transform uiParent;
        RectTransform uiRoot;
        SettingsSheet settingsSheet;
        WelcomeSheet welcomeSheet;

        public void Init(ArtLibrary library, Transform parent)
        {
            art = library;
            uiParent = parent;
#if UNITY_EDITOR
            auto = UnityEditor.EditorPrefs.GetBool("g28.auto", false);
            TableSession.Trace = UnityEditor.EditorPrefs.GetBool("g28.trace", false); // logs every deal, bid and round end with session/deal/round numbers
#endif
            PresetStore.Load();
            Themes.LoadSaved();
#if UNITY_EDITOR
            // testing aid for the start screen: g28.menutheme = n shows table theme n without touching the saved choice
            int menuTheme = UnityEditor.EditorPrefs.GetInt("g28.menutheme", -1);
            if (menuTheme >= 0) Themes.Apply(menuTheme);
#endif
            sound = SoundBank.Create(transform);
            sound.Enabled = PlayerPrefs.GetInt("g28.sound", 1) == 1;
            sound.MusicEnabled = PlayerPrefs.GetInt("g28.music", 1) == 1;
            sound.PlayMusic("music_menu", 0.35f);

            BuildUi();
#if UNITY_EDITOR
            // testing aid: g28.themetest = n switches to theme n two seconds after launch, the way the Settings tiles do
            int testTheme = UnityEditor.EditorPrefs.GetInt("g28.themetest", -1);
            if (testTheme >= 0) { StartCoroutine(TestSwitch(testTheme)); return; }
            if (UnityEditor.EditorPrefs.GetBool("g28.parity", false) && !UnityEditor.EditorPrefs.GetBool("g28.menutest", false)) { ShowParityState(); return; }
#endif
            if (auto) StartGame();
#if UNITY_EDITOR
            else if (!string.IsNullOrEmpty(UnityEditor.EditorPrefs.GetString("g28.autojoin", ""))) StartCoroutine(AutoJoin(UnityEditor.EditorPrefs.GetString("g28.autojoin", "")));
            else if (UnityEditor.EditorPrefs.GetBool("g28.scripted", false)) StartGame();
            else MaybeWelcome();
#else
            else MaybeWelcome();
#endif
        }

        /// <summary>First run (or after "Delete my data"): the name, age and privacy screens come before the start screen.</summary>
        void MaybeWelcome()
        {
            if (PlayerProfile.Complete) return;
            welcomeSheet.Begin(SavedName(), PlayerPrefs.GetInt(PlayerProfile.FaceKey, 0), PlayerProfile.Age);
        }

        void WelcomeDone(string name, int face, int age)
        {
            PlayerProfile.Save(name, face, age);
            home.SetPlayerName(name);
            welcomeSheet.Hide();
            Fx.Toggle();
        }

        bool deleteArmed;

        /// <summary>Settings > Delete my data: asks to be tapped twice, then clears everything stored on this phone and starts over.</summary>
        void DeleteMyData()
        {
            if (!deleteArmed)
            {
                deleteArmed = true;
                settingsSheet.SetRowLabel(settingsSheet.DeleteBtn, "Tap again to delete everything");
                StartCoroutine(DisarmDelete());
                return;
            }
            deleteArmed = false;
            StopTable();
            StopFriends();
            PlayerProfile.DeleteAll();
            Themes.LoadSaved();
            sound.Enabled = true;
            sound.MusicEnabled = true;
            Haptics.Enabled = true;
            BuildUi();
            MaybeWelcome();
        }

        IEnumerator DisarmDelete()
        {
            yield return new WaitForSecondsRealtime(4f);
            if (!deleteArmed) yield break;
            deleteArmed = false;
            settingsSheet.SetRowLabel(settingsSheet.DeleteBtn, "Delete my data");
        }

        /// <summary>Builds every screen in the current theme. Called again (after leaving any game) when the theme changes.</summary>
        void BuildUi()
        {
            if (uiRoot != null) Destroy(uiRoot.gameObject);
            uiRoot = UIKit.NewRect("UI", uiParent);
            UIKit.Fill(uiRoot);
            var parent = uiRoot;

            // every screen is its own canvas layer: home (1), table (10 to 18), sheets (100)
            var homeLayer = UIKit.Layer(parent, "HomeLayer", 1, true);
            var sheets = UIKit.Layer(parent, "SheetLayer", 100, true);
            home = HomeView.Build(homeLayer, parent, art, !homeBuilt);
            homeBuilt = true;
            table = TableView.Build(parent, art);
            bidSheet = new BidSheet(sheets, art);
            resultSheet = new ResultSheet(sheets, art);
            rulesSheet = new RulesSheet(sheets, art);
            houseSheet = new HouseRulesSheet(sheets, art, null);
            menuSheet = new MenuSheet(sheets, art, sound.HasMusic);
            settingsSheet = new SettingsSheet(sheets, art, sound.HasMusic);
            profileSheet = new ProfileSheet(sheets, art);
            welcomeSheet = new WelcomeSheet(sheets, art);
            new EventSheet(sheets, art); // the dialog for redeals, trump asked and the like; reached through EventSheet.Current
            BuildFriendsUi(sheets);

            gameModeSheet = new GameModeSheet(sheets, art);
            home.PlayBtn.onClick.AddListener(() => gameModeSheet.Open());
            gameModeSheet.CloseBtn.onClick.AddListener(() => gameModeSheet.Hide());
            gameModeSheet.StartBtn.onClick.AddListener(() =>
            {
                gameModeSheet.Commit();
                gameModeSheet.Hide();
                home.PlayTransition(StartGame);
            });
            home.HouseBtn.onClick.AddListener(() => houseSheet.Show());
            home.RulesBtn.onClick.AddListener(() => rulesSheet.Show());
            home.SettingsBtn.onClick.AddListener(() => settingsSheet.Show());
            home.SoundBtn.onClick.AddListener(ToggleAllSound);
            home.SetPlayerName(SavedName());
            home.ProfileBtn.onClick.AddListener(OpenProfile);
            profileSheet.SaveBtn.onClick.AddListener(SaveName);
            welcomeSheet.Finished += WelcomeDone;
            welcomeSheet.PolicyBtn.onClick.AddListener(() => AppLinks.Open(AppLinks.PrivacyUrl));
            welcomeSheet.TermsBtn.onClick.AddListener(() => AppLinks.Open(AppLinks.TermsUrl));
            settingsSheet.PrivacyBtn.onClick.AddListener(() => AppLinks.Open(AppLinks.PrivacyUrl));
            settingsSheet.TermsBtn.onClick.AddListener(() => AppLinks.Open(AppLinks.TermsUrl));
            settingsSheet.DeleteBtn.onClick.AddListener(DeleteMyData);
            table.MenuBtn.onClick.AddListener(() =>
            {
                if (presenter != null) menuSheet.SetMatch(presenter.MatchYou, presenter.MatchThem, presenter.GameTo, presenter.RoundNo, presenter.IsSingle);
                menuSheet.Show();
            });
            menuSheet.CloseBtn.onClick.AddListener(() => menuSheet.Hide());
            menuSheet.HowBtn.onClick.AddListener(() => { menuSheet.Hide(); rulesSheet.Show(); });
            menuSheet.SoundBtn.onClick.AddListener(ToggleSound);
            menuSheet.HapticsBtn.onClick.AddListener(ToggleHaptics);
            if (menuSheet.MusicBtn != null) menuSheet.MusicBtn.onClick.AddListener(ToggleMusic);
            menuSheet.LeaveBtn.onClick.AddListener(() => { menuSheet.Hide(); if (SharedTable) LeaveShared(); else LeaveToHome(); });
            settingsSheet.CloseBtn.onClick.AddListener(() => settingsSheet.Hide());
            settingsSheet.SoundBtn.onClick.AddListener(ToggleSound);
            settingsSheet.HapticsBtn.onClick.AddListener(ToggleHaptics);
            if (settingsSheet.MusicBtn != null) settingsSheet.MusicBtn.onClick.AddListener(ToggleMusic);
            for (int i = 0; i < settingsSheet.ThemeBtns.Length; i++)
            {
                int idx = i;
                settingsSheet.ThemeBtns[i].onClick.AddListener(() => ChangeTheme(idx));
            }

            table.Root.gameObject.SetActive(false);
            home.Root.gameObject.SetActive(true);
            ApplySoundIcons();
        }

#if UNITY_EDITOR
        IEnumerator TestSwitch(int index)
        {
            yield return Tw.Wait(1.5f);
            ChangeTheme(index);
            yield return Tw.Wait(1f);
            if (auto) StartGame();
        }
#endif

        /// <summary>Switches the table theme: saves it, then rebuilds every screen on the next frame and reopens Settings.</summary>
        void ChangeTheme(int index)
        {
            if (index == Themes.Current.Index) return;
            Themes.Save(index);
            StartCoroutine(RebuildForTheme(index));
        }

        IEnumerator RebuildForTheme(int index)
        {
            yield return null; // let the tapped button finish its press
            StopTable();
            Themes.Apply(index);
            BuildUi();
            settingsSheet.Show();
        }

        /// <summary>
        /// Puts the table into the exact moment the artifact's phone shows (Docs/visual-directions, #parity), so the two can be compared
        /// pixel by pixel. Editor testing aid: menu Game28 > Toggle Parity State.
        /// </summary>
        void ShowParityState()
        {
            home.Root.gameObject.SetActive(false);
            table.Root.gameObject.SetActive(true);
            table.SetTeamLabels("N–S", "E–W");
            table.SetBid(20, "LENA");
            table.SetTrump(false, Suit.Spades);
            table.SetMatchInstant(2, 3, RuleSet.HouseGameTo);
            // the artifact shows E-W (Lena, east) bidding with 11 of 20 and N-S on 6; the Velvet Room and Observatory light their rays and moons
            // from the top for that count, so they use the first team's slot instead
            if (Themes.Current.Index == 0 || Themes.Current.Index == 3) table.SetScore(11, 0, 0, 20);
            else table.SetScore(6, 11, 1, 20);
            for (int i = 0; i < 4; i++)
            {
                table.Seats[i].SetName(names[i]);
                table.Seats[i].SetCount(8);
                table.Seats[i].SetRole(i == 1 ? "Bid 20" : "", i == 1);
            }
            table.Seats[1].SetChip(true, Suit.Spades, false, false);
            table.SetTurn(0, "Your turn");
            table.SetHint("Follow spades · J♠ takes it");

            // trick: K♠ north, 10♠ west, 9♠ east (winning); your slot stays empty
            var trick = new[] { (2, new Card(Suit.Spades, Rank.King), false), (3, new Card(Suit.Spades, Rank.Ten), false), (1, new Card(Suit.Spades, Rank.Nine), true) };
            foreach (var (seat, card, win) in trick)
            {
                var cv = CardView.Create(table.Overlay, art, card, true);
                var slot = table.Slots[seat];
                cv.Rt.position = slot.position;
                cv.Rt.eulerAngles = slot.eulerAngles;
                cv.Rt.localScale = Vector3.one * TableView.TrickScale;
                cv.SetWinner(win);
            }

            var hand = new[]
            {
                new Card(Suit.Spades, Rank.Jack), new Card(Suit.Spades, Rank.Seven), new Card(Suit.Hearts, Rank.Ace),
                new Card(Suit.Hearts, Rank.Queen), new Card(Suit.Clubs, Rank.Eight), new Card(Suit.Diamonds, Rank.Nine),
            };
            table.Hand.SetCards(hand, true, false);
            table.Hand.SetLegal(new HashSet<Card> { hand[0], hand[1] });

#if UNITY_EDITOR
            // optional: show a sheet over the parity table, to check it (menu Game28 > Parity Sheet)
            int sheet = UnityEditor.EditorPrefs.GetInt("g28.paritysheet", 0);
            int variant = UnityEditor.EditorPrefs.GetInt("g28.parityvar", 0);
            if (sheet == 1) ParityMenu(variant == 1);
            else if (sheet == 2) rulesSheet.Show();
            else if (sheet == 3 || sheet == 4) ParityBid(sheet == 4, variant == 1);
            else if (sheet == 90) StartCoroutine(ParityOverlap());
            else if (sheet >= 5) ParityLobby(sheet);
#endif
        }

#if UNITY_EDITOR
        /// <summary>Editor check of the one-dialog rule: the menu is open when the round ends, so only the result may be on screen afterwards.</summary>
        System.Collections.IEnumerator ParityOverlap()
        {
            menuSheet.SetMatch(6, 11, 15, 4);
            menuSheet.Show();
            yield return new WaitForSecondsRealtime(1.2f);
            resultSheet.Show(new[] { 19, 9 }, true, "Round 4 complete", "Round won!", "Game points: +1 for your team · match 7 - 5 of 15", false, false, null, () => { }, () => { }, "+1", true);
            Debug.Log("[Game28] overlap check: menu open = " + menuSheet.IsOpen + ", result open = " + resultSheet.IsOpen);
        }

        /// <summary>The menu as the design page shows it (variant 1: sound and haptics off, the leave question open).</summary>
        void ParityMenu(bool b)
        {
            menuSheet.SetMatch(6, 11, 15, 4);
            menuSheet.Show();
            if (b)
            {
                menuSheet.SetSoundLabel(false);
                menuSheet.SetHapticsLabel(false);
                menuSheet.PreviewConfirm();
            }
            else
            {
                menuSheet.SetSoundLabel(true);
                menuSheet.SetMusicLabel(true);
                menuSheet.SetHapticsLabel(true);
            }
        }

        /// <summary>The bid sheet as the design page shows it: Asha 16, Dev passed, Meera 17 and you to bid (or, for the trump step, you won with 18).</summary>
        void ParityBid(bool trump, bool b)
        {
            var rules = RuleSet.Standard();
            var pn = new[] { "You", "Asha", "Dev", "Meera" };
            Round r = null;
            for (int seed = 1; seed < 20000; seed++)
            {
                r = new Round(rules, 0, Deck.Deal(new System.Random(seed)));
                if (!trump) break;
                var h = r.FirstFour(0);
                // the page's hand: two spades, a heart, a club and no diamonds
                if (h.Count(c => c.Suit == Suit.Spades) == 2 && h.Count(c => c.Suit == Suit.Hearts) == 1 && h.Count(c => c.Suit == Suit.Clubs) == 1) break;
            }
            r.TryBid(1, 16);
            r.TryPass(2);
            r.TryBid(3, 17);
            if (trump)
            {
                r.TryBid(0, 18);
                bidSheet.Begin(BidInfo.From(r, 0), pn, 0, 4);
                bidSheet.Show();
                bidSheet.ShowTrump(r.HighBid, r.FirstFour(0), s => { });
                if (b) bidSheet.PreviewPick(Suit.Hearts);
                return;
            }
            bidSheet.Begin(BidInfo.From(r, 0), pn, 0, 4);
            bidSheet.Show();
            bidSheet.RefreshList(0);
            bidSheet.ShowBidControls(a => { });
            if (b) bidSheet.PreviewValue(24);
        }
#endif

        void ToggleSound()
        {
            sound.Enabled = !sound.Enabled;
            PlayerPrefs.SetInt("g28.sound", sound.Enabled ? 1 : 0);
            ApplySoundIcons();
        }

        /// <summary>The speaker on the start screen is the master switch: any sound playing, it turns the effects and the music off together; both off, it turns both back on.</summary>
        void ToggleAllSound()
        {
            bool turnOn = !(sound.Enabled || sound.MusicEnabled);
            sound.Enabled = turnOn;
            sound.MusicEnabled = turnOn;
            PlayerPrefs.SetInt("g28.sound", turnOn ? 1 : 0);
            PlayerPrefs.SetInt("g28.music", turnOn ? 1 : 0);
            ApplySoundIcons();
            if (turnOn) Fx.Toggle();
        }

        /// <summary>The name the player saved, or empty. "Player" was what an earlier version saved for a blank name, so it counts as not set.</summary>
        string SavedName()
        {
            string n = PlayerPrefs.GetString("g28.name", "").Trim();
            return n == "Player" ? "" : n;
        }

        void OpenProfile()
        {
            profileSheet.Set(SavedName(), PlayerPrefs.GetInt("g28.face", 0));
            profileSheet.Show();
        }

        void SaveName()
        {
            PlayerPrefs.SetString("g28.name", profileSheet.PlayerName);
            PlayerPrefs.SetInt("g28.face", profileSheet.Face);
            PlayerPrefs.Save();
            home.SetPlayerName(profileSheet.PlayerName);
            profileSheet.Hide();
        }

        void ToggleHaptics()
        {
            Haptics.Enabled = !Haptics.Enabled;
            ApplySoundIcons();
            Haptics.Play(Haptics.Kind.Medium); // a buzz confirms "on"; nothing when it was just switched off
        }

        void ToggleMusic()
        {
            sound.MusicEnabled = !sound.MusicEnabled;
            PlayerPrefs.SetInt("g28.music", sound.MusicEnabled ? 1 : 0);
            ApplySoundIcons();
        }

        void ApplySoundIcons()
        {
            home.SetSoundIcon(sound.Enabled || sound.MusicEnabled);
            menuSheet.SetSoundLabel(sound.Enabled);
            settingsSheet.SetSoundLabel(sound.Enabled);
            settingsSheet.SetMusicLabel(sound.MusicEnabled);
            settingsSheet.SetHapticsLabel(Haptics.Enabled);
            menuSheet.SetMusicLabel(sound.MusicEnabled);
            menuSheet.SetHapticsLabel(Haptics.Enabled);
        }

        // ------------------------------------------------------------------ session

        /// <summary>
        /// A match against the computer: this phone runs the table (TableSession) and draws it from seat 0 (TablePresenter).
        /// With the auto player (editor only) the computer also plays seat 0.
        /// </summary>
        void StartGame()
        {
            StopTable();
            int me = 0;
#if UNITY_EDITOR
            // testing aid: g28.localseat = n plays from seat n, to check the table turned to another seat
            me = Mathf.Clamp(UnityEditor.EditorPrefs.GetInt("g28.localseat", 0), 0, 3);
#endif
            var kinds = new TableSession.SeatKind[4];
            for (int i = 0; i < 4; i++) kinds[i] = i == me && !auto ? TableSession.SeatKind.Human : TableSession.SeatKind.Bot;
            var seatNames = (string[])names.Clone();
            if (me != 0) { seatNames[me] = names[0]; seatNames[0] = names[me]; }
            session = new TableSession(kinds, seatNames, GameMode.Apply, rng.Next(), null, Difficulty.Level);
            presenter = new TablePresenter(this, table, bidSheet, resultSheet, art, me, auto);
            var s = session;
            presenter.Send = a => s.Submit(me, a);
            presenter.GoHome = LeaveToHome;
#if UNITY_EDITOR
            presenter.Scripted = !auto && UnityEditor.EditorPrefs.GetBool("g28.scripted", false);
#endif
            session.AddListener(me, presenter);
            home.Root.gameObject.SetActive(false);
            table.Root.gameObject.SetActive(true);
            sound.PlayMusic(TableMusic, 0.22f);
            flow = StartCoroutine(session.Run());
        }

        /// <summary>The table's music for the current theme (music_table_heir, _tour, _obs); the Velvet Room and any missing track use music_table.</summary>
        string TableMusic
        {
            get
            {
                string themed = "music_table_" + Themes.Current.Key;
                return sound.Has(themed) ? themed : "music_table";
            }
        }

        void StopTable()
        {
            if (flow != null) StopCoroutine(flow);
            flow = null;
            presenter?.Stop();
            presenter = null;
            session = null;
        }

        void LeaveToHome()
        {
            StopTable();
            bidSheet.Hide();
            resultSheet.Hide();
            table.Hand.Clear();
            table.Root.gameObject.SetActive(false);
            home.Show();
            sound.PlayMusic("music_menu", 0.35f);
        }
    }
}
