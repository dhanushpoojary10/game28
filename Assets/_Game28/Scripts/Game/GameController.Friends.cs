using System.Collections.Generic;
using System.Linq;
using System.Net;
using Game28.Core;
using Game28.Game.Money;
using Game28.Game.Net;
using UnityEngine;

namespace Game28.Game
{
    /// <summary>
    /// Playing with friends on the same Wi-Fi: the lobby screens (Docs/visual-directions/lobby.html), hosting a table (this phone runs the
    /// match) or joining one (this phone shows its own seat and sends the player's choices to the host).
    /// </summary>
    public sealed partial class GameController
    {
        FriendsSheet friendsSheet;
        HostSheet hostSheet;
        JoinSheet joinSheet;
        WaitSheet waitSheet;
        ClosedSheet closedSheet;
        ProblemSheet problemSheet;
        TableNotice notice;
        ChatSheet chatSheet;

        TcpHost tcpHost;
        FirebaseHost onlineHost;
        bool onlineMode;
        System.Action problemRetry;
        HostRoom hostRoom;
        LanBeacon beacon;
        ClientRoom client;
        IPaced clientPaced;
        bool appPaused, resumeOffered;
        float nextAwayText;
        LanBrowser browser;
        string roomCode, joinedHost, lastRules;
        float nextScan;
        List<string> lastLobbyNames = new List<string>();

        const string NameKey = "g28.name", FaceKey = "g28.face", OnlineKey = "g28.online", AuthKey = "g28.fbrefresh";

        bool SharedTable => hostRoom != null || client != null;

        static bool CanListNearby => Application.platform == RuntimePlatform.Android;

        void BuildFriendsUi(Transform sheets)
        {
            friendsSheet = new FriendsSheet(sheets, art);
            hostSheet = new HostSheet(sheets, art);
            joinSheet = new JoinSheet(sheets, art, CanListNearby || Application.isEditor);
            waitSheet = new WaitSheet(sheets, art);
            closedSheet = new ClosedSheet(sheets, art);
            problemSheet = new ProblemSheet(sheets, art);
            notice = new TableNotice(sheets, art, this);
            chatSheet = new ChatSheet(sheets, art);
            chatSheet.Picked += SendChat;
            table.ChatBtn.onClick.AddListener(() => { if (SharedTable) chatSheet.Open(); });

            // an online phone keeps the same sign-in between runs, so its table identity stays the same
            Fb.Log = s => Debug.LogWarning("[Game28] online: " + s);
            Fb.UsageLog = s => Debug.Log("[Game28] " + s);
            FbClient.LoadRefreshToken = () => PlayerPrefs.GetString(AuthKey, "");
            FbClient.SaveRefreshToken = token => { PlayerPrefs.SetString(AuthKey, token); PlayerPrefs.Save(); };
            onlineMode = PlayerPrefs.GetInt(OnlineKey, 0) == 1;
            friendsSheet.ModeChosen += on => { onlineMode = on; PlayerPrefs.SetInt(OnlineKey, on ? 1 : 0); PlayerPrefs.Save(); };
            problemSheet.BackBtn.onClick.AddListener(() =>
            {
                problemSheet.Hide();
                if (resumeOffered) { resumeOffered = false; HostSnapshotStore.Clear(); Economy.SettleEntry(); return; } // "No thanks": the saved table is let go, and its entry settled
                friendsSheet.Show();
            });
            problemSheet.RetryBtn.onClick.AddListener(() => { problemSheet.Hide(); problemRetry?.Invoke(); });

            home.OnlineBtn.onClick.AddListener(OpenFriends);
            StartCoroutine(OfferResume());
            friendsSheet.CloseBtn.onClick.AddListener(() => { SaveProfile(); friendsSheet.Hide(); });
            friendsSheet.HostBtn.onClick.AddListener(() => { SaveProfile(); StartHosting(); });
            friendsSheet.JoinBtn.onClick.AddListener(() => { SaveProfile(); OpenJoin(); });

            hostSheet.ShareBtn.onClick.AddListener(() =>
            {
                if (string.IsNullOrEmpty(roomCode)) return;
                if (!NativeShare.Text("Bid Royale 28", NativeShare.Invitation(roomCode, onlineMode)))
                    notice.Show("<b><color=#" + ColorUtility.ToHtmlStringRGB(Themes.Current.Fg) + ">Invitation copied.</color></b> Paste it into any chat.", 3f);
            });
            hostSheet.CopyBtn.onClick.AddListener(() =>
            {
                if (string.IsNullOrEmpty(roomCode)) return;
                GUIUtility.systemCopyBuffer = roomCode;
                notice.Show("<b><color=#" + ColorUtility.ToHtmlStringRGB(Themes.Current.Fg) + ">Code " + roomCode + " copied.</color></b>", 2.5f);
            });
            hostSheet.CloseBtn.onClick.AddListener(() => { StopFriends(); hostSheet.Hide(); friendsSheet.Show(); });
            hostSheet.ChangeRulesBtn.onClick.AddListener(() => houseSheet.Show());
            hostSheet.StartBtn.onClick.AddListener(StartHostedMatch);
            hostSheet.ModeChosen += single =>
            {
                GameMode.Single = single;
                lastRules = null; // redraw the rules line
                RefreshHostSheet();
            };

            joinSheet.CloseBtn.onClick.AddListener(() => { StopFriends(); joinSheet.Hide(); friendsSheet.Show(); });
            joinSheet.BackBtn.onClick.AddListener(() => { StopFriends(); joinSheet.Hide(); friendsSheet.Show(); });
            joinSheet.JoinBtn.onClick.AddListener(JoinByCode);
            joinSheet.RoomChosen += r =>
            {
                var f = (FoundRoom)r.Tag;
                Connect(f.Address, f.Port, f.HostName, f.Code);
            };

            waitSheet.LeaveBtn.onClick.AddListener(() => { StopFriends(); waitSheet.Hide(); friendsSheet.Show(); });
            closedSheet.HomeBtn.onClick.AddListener(() => { closedSheet.Hide(); LeaveToHome(); });
        }

        void SaveProfile()
        {
            // a blank field keeps the name already saved (the start screen's profile), instead of saving "Player"
            if (!string.IsNullOrWhiteSpace(friendsSheet.NameField.text)) PlayerPrefs.SetString(NameKey, friendsSheet.PlayerName);
            PlayerPrefs.SetInt(FaceKey, friendsSheet.Face);
            PlayerPrefs.Save();
            home.SetPlayerName(SavedName());
        }

        void OpenFriends()
        {
            if (!PlayerProfile.MayPlayWithOthers)
            {
                notice.Show("<b><color=#" + ColorUtility.ToHtmlStringRGB(Themes.Current.Fg) + ">Tables with friends open at 13.</color></b> For now you can play against the computer.", 5f);
                return;
            }
            friendsSheet.Set(SavedName(), PlayerPrefs.GetInt(FaceKey, 0));
            friendsSheet.SetOnline(onlineMode);
            friendsSheet.Show();
        }

        static string DeviceId => SystemInfo.deviceUniqueIdentifier;

        // ------------------------------------------------------------------ hosting

        void StartHosting()
        {
            if (onlineMode) { StartHostingOnline(); return; }
            var address = LanAddress.Find();
            if (address == null)
            {
                closedSheet.Set(null, "This phone is not on a Wi-Fi network or a hotspot.", 0, 0);
                friendsSheet.Hide();
                closedSheet.Show();
                return;
            }
            try { tcpHost = new TcpHost(); }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Game28] cannot host: " + e.Message);
                closedSheet.Set(null, "This phone could not open a table on this network.", 0, 0);
                friendsSheet.Hide();
                closedSheet.Show();
                return;
            }
            hostSheet.SetOnline(false);
            roomCode = RoomCode.Encode(address, tcpHost.Port);
            hostRoom = new HostRoom(tcpHost, DeviceId, friendsSheet.PlayerName, friendsSheet.Face) { Level = Difficulty.Level };
            hostRoom.Changed += RefreshHostSheet;
            hostRoom.ChatHeard += OnChatHeard;
            beacon = new LanBeacon(friendsSheet.PlayerName, roomCode, tcpHost.Port, 1, null, GameMode.Single);
            hostSheet.SetCode(roomCode, address.ToString());
            hostSheet.SetMode(GameMode.Single);
            lastRules = null;
            RefreshHostSheet();
            friendsSheet.Hide();
            hostSheet.Show();
        }

        /// <summary>Opens a table through the internet: the code appears when the server has given one out.</summary>
        void StartHostingOnline(HostSnapshot resume = null)
        {
            if (onlineHost != null && onlineHost.Code.Length == 0) return; // a table is already being opened: a second tap must not open another
            if (resume == null && Economy.UpdateRequired) { UpdateNeeded(); return; }
            StopFriends();
            resumeOffered = false;
            var host = new FirebaseHost(resume?.code, resume != null);
            onlineHost = host;
            hostRoom = new HostRoom(host, DeviceId, resume != null ? SavedName() : friendsSheet.PlayerName, resume != null ? PlayerPrefs.GetInt(FaceKey, 0) : friendsSheet.Face) { Level = Difficulty.Level };
            hostRoom.Changed += RefreshHostSheet;
            hostRoom.ChatHeard += OnChatHeard;
            roomCode = null;
            host.Opened += code =>
            {
                if (onlineHost != host) return;
                roomCode = code;
                if (resume != null) { ResumeHostedMatch(resume); return; }
                hostSheet.SetCode(code, null);
                Fx.Toggle();
            };
            host.Failed += why =>
            {
                if (onlineHost != host) return;
                Debug.LogWarning("[Game28] online table: " + why);
                if (hostRoom != null && hostRoom.Started) { TableClosed(null, "This phone lost its internet connection, so the match has ended."); return; }
                ShowProblem(why, () => StartHostingOnline(resume));
            };
            if (resume != null)
            {
                notice.Show("<b><color=#" + ColorUtility.ToHtmlStringRGB(Themes.Current.Fg) + ">Opening your table…</color></b>", 4f);
                return;
            }
            hostSheet.SetOnline(true);
            UpdateEntryLine();
            hostSheet.SetOpening();
            hostSheet.SetMode(GameMode.Single);
            lastRules = null;
            RefreshHostSheet();
            friendsSheet.Hide();
            hostSheet.Show();
        }

        /// <summary>An online table could not be opened or joined: the problem screen with Back and Try again.</summary>
        void ShowProblem(string why, System.Action retry)
        {
            StopFriends();
            hostSheet.Hide();
            joinSheet.Hide();
            waitSheet.Hide();
            problemRetry = retry;
            problemSheet.Set(why);
            problemSheet.Show();
        }

        void RefreshHostSheet()
        {
            if (hostRoom == null || hostRoom.Started) return;
            var people = hostRoom.People;
            var names = people.Select(p => p.Name).ToList();
            string fresh = names.Count > lastLobbyNames.Count ? names.Last() : null;
            if (fresh != null && names.Count > 1) Fx.Toggle();
            lastLobbyNames = names;
            hostSheet.SetPeople(names, people.Select(p => p.Avatar).ToList(), fresh);
            beacon?.Update(friendsSheet.PlayerName, roomCode, tcpHost.Port, names.Count, GameMode.Single);
        }

        void StartHostedMatch()
        {
            if (hostRoom == null || hostRoom.People.Count < 2) return;
            if (onlineHost != null) { BeginOnlineEntry(); return; } // an online table opens its first game with an entry (free game or coins)
            LaunchHostedMatch();
        }

        void LaunchHostedMatch()
        {
            if (hostRoom == null || hostRoom.People.Count < 2) return;
            beacon?.Dispose();
            beacon = null;
            var s = hostRoom.Start(GameMode.Apply, rng.Next());
            if (onlineHost != null) { s.Checkpoint = SaveSnapshot; WireOnlineEconomy(s); }
            hostSheet.Hide();
            StartSharedTable(s, hostRoom.HostSeat);
        }

        /// <summary>
        /// A table saved before the app closed is opened again: same code, score kept, the deal that was interrupted dealt again. It is the same game,
        /// so its entry is the one already open (no second charge); the entry is only made again if it had been given back in between.
        /// </summary>
        void ResumeHostedMatch(HostSnapshot snap)
        {
            if (string.IsNullOrEmpty(snap.entryKey)) { FinishResume(snap); return; } // saved before the economy existed: no entry to keep
            var host = onlineHost;
            Economy.StartEntry(snap.code, Mathf.Max(1, snap.matchNo), r =>
            {
                if (onlineHost != host || hostRoom == null) return;
                if (r.outcome == EntryOutcome.Started)
                {
                    if (snap.dealFinished) Economy.RoundFinished();
                    FinishResume(snap);
                }
                else if (r.outcome == EntryOutcome.Limit) ShowEntryLimit(() => ResumeHostedMatch(snap), () => TableClosed(null, "There is no free game or coin left to open this table again."));
                else ShowProblem("This phone can't reach the server.", () => StartHostingOnline(snap));
            });
        }

        void FinishResume(HostSnapshot snap)
        {
            var s = hostRoom.Resume(snap, GameMode.Apply, rng.Next());
            s.Checkpoint = SaveSnapshot;
            WireOnlineEconomy(s);
            friendsSheet.Hide();
            StartSharedTable(s, hostRoom.HostSeat);
        }

        /// <summary>Called at the start of every deal at an online table this phone hosts.</summary>
        void SaveSnapshot()
        {
            if (onlineHost == null || hostRoom == null || string.IsNullOrEmpty(roomCode)) return;
            var s = hostRoom.Snapshot(roomCode);
            if (s == null) return;
            var open = Economy.Pending();
            if (open != null && open.room == roomCode) { s.entryKey = open.key; s.entryKind = open.kind; s.dealFinished = open.dealFinished; }
            HostSnapshotStore.Save(s);
        }

        /// <summary>Soon after the game starts: if the app closed in the middle of an online match this phone was hosting, offer to open that table again.</summary>
        System.Collections.IEnumerator OfferResume()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            var snap = HostSnapshotStore.Usable();
            Economy.SettleLeftOver(snap?.entryKey); // an entry an earlier run left open is settled, unless that table can still be opened again
            if (snap == null) { HostSnapshotStore.Clear(); yield break; }
            if (!PlayerProfile.MayPlayWithOthers || hostRoom != null || client != null) yield break;
            resumeOffered = true;
            problemRetry = () => StartHostingOnline(snap);
            problemSheet.SetResume(snap.code);
            problemSheet.Show();
        }

        /// <summary>The host's own screen: this phone runs the session and shows the host's seat.</summary>
        void StartSharedTable(TableSession s, int seat)
        {
            StopTable();
            session = s;
            presenter = new TablePresenter(this, table, bidSheet, resultSheet, art, seat, false) { Shared = true, Notice = notice };
            presenter.Send = a => s.Submit(seat, a);
            presenter.GoHome = LeaveShared;
            s.AddListener(seat, presenter);
            ShowTable();
            flow = StartCoroutine(s.Run());
        }

        /// <summary>Someone else at the table said a quick-chat phrase.</summary>
        void OnChatHeard(int seat, int id)
        {
            if (ChatSheet.Muted || presenter == null) return;
            presenter.ShowChat(seat, Game28.Game.Net.ChatPhrases.Text(id));
        }

        /// <summary>This player picked a phrase: everyone else gets it, and the bubble shows at once on this phone.</summary>
        void SendChat(int id)
        {
            if (presenter == null) return;
            if (hostRoom != null) hostRoom.SendChat(id);
            else client?.SendChat(id);
            presenter.ShowChat(presenter.LocalSeat, Game28.Game.Net.ChatPhrases.Text(id));
        }

        void ShowTable()
        {
            table.SetChatVisible(SharedTable && PlayerProfile.MayPlayWithOthers);
            home.Root.gameObject.SetActive(false);
            table.Root.gameObject.SetActive(true);
            sound.PlayMusic(TableMusic, 0.22f);
        }

        // ------------------------------------------------------------------ joining

        void OpenJoin()
        {
            joinSheet.SetOnline(onlineMode);
            joinSheet.ClearCode();
            joinSheet.SetRooms(new List<JoinSheet.Room>());
            if (CanListNearby && !onlineMode && browser == null)
            {
                try { browser = new LanBrowser(); }
                catch (System.Exception e) { Debug.LogWarning("[Game28] cannot listen for tables: " + e.Message); }
            }
            nextScan = 0f;
            friendsSheet.Hide();
            joinSheet.Show();
        }

        void JoinByCode()
        {
            if (onlineMode)
            {
                string typed = joinSheet.Code;
                if (typed.Length != RoomCode.Length) { joinSheet.SetStatus("A room code has 4 letters, like KQPM.", false); return; }
                Connect(new FirebaseJoin(typed), null, typed, true);
                return;
            }
            var local = LanAddress.Find();
            if (local == null) { joinSheet.SetStatus("This phone is not on a Wi-Fi network or a hotspot.", false); return; }
            if (!RoomCode.TryDecode(joinSheet.Code, local, out var ip, out int port)) { joinSheet.SetStatus("A room code has 4 letters, like KQPM.", false); return; }
            Connect(ip, port, null, joinSheet.Code);
        }

        void Connect(IPAddress ip, int port, string hostName, string code) => Connect(new TcpJoin(ip, port), hostName, code, false);

        void Connect(IClientTransport transport, string hostName, string code, bool viaInternet)
        {
            client?.Leave();
            waitSheet.Online = viaInternet;
            joinSheet.SetStatus("Joining" + (hostName != null ? " " + hostName + "'s table" : "") + "…", true);
            joinedHost = hostName;
            roomCode = code;
            bool connected = false;
            ClientRoom c = null;
            c = new ClientRoom(transport, DeviceId, friendsSheet.PlayerName, friendsSheet.Face, (seat, names) =>
            {
                StopTable();
                var p = new TablePresenter(this, table, bidSheet, resultSheet, art, seat, false) { Shared = true, Notice = notice, Scripted = autoScripted };
                p.Send = a => c.SendAction(a);
                Debug.Log("[Game28] joined, seat " + seat + (c.Rejoined ? " (back after a drop-out)" : ""));
                p.GoHome = LeaveShared;
                presenter = p;
                return p;
            });
            c.ChatHeard += OnChatHeard;
            clientPaced = transport as IPaced;
            c.HostAwayChanged += away =>
            {
                if (away) { nextAwayText = 0f; notice.Show(AwayText(c), 190f); }
                else if (notice.IsShown) notice.Hide();
            };
            c.LobbyChanged += m =>
            {
                connected = true;
                joinedHost = m.names != null && m.names.Length > 0 ? m.names[0] : joinedHost;
                var faces = m.faces != null && m.faces.Length == m.names.Length ? m.faces.ToList() : m.names.Select(_ => 0).ToList();
                waitSheet.Set(joinedHost, roomCode, m.names, faces, m.seat, false);
                if (!waitSheet.IsOpen) { joinSheet.Hide(); waitSheet.Show(); }
                Fx.Toggle();
            };
            c.Started += () =>
            {
                connected = true;
                if (string.IsNullOrEmpty(joinedHost) && c.Names != null && c.Names.Length > 0) joinedHost = c.Names[0];
                browser?.Dispose();
                browser = null;
                joinSheet.Hide();
                if (c.Rejoined)
                {
                    // back after a drop-out: the computer finishes this deal, then the seat is yours again
                    if (string.IsNullOrEmpty(joinedHost) && c.Names != null && c.Names.Length > 0) joinedHost = c.Names[0]; // the host always sits in seat 0
                    waitSheet.SetBack(joinedHost, roomCode, c.Names, c.Faces, c.Seat);
                    if (!waitSheet.IsOpen) waitSheet.Show();
                    StartCoroutine(HideWaitAtNextDeal());
                }
                else waitSheet.Hide();
                ShowTable();
            };
            c.Refused += why => { joinSheet.SetStatus(why, false); DropClient(); };
            c.HostLeft += why =>
            {
                if (!connected)
                {
                    DropClient();
                    if (transport is FirebaseJoin online)
                    {
                        string f = online.Failure ?? "";
                        if (f.StartsWith("No table")) joinSheet.SetStatus("No table has that code. Check the letters with the host, and that they have opened their table.", false);
                        else ShowProblem(f, () => { OpenJoin(); joinSheet.CodeField.text = code; JoinByCode(); });
                        return;
                    }
                    joinSheet.SetStatus("No table with that code on this Wi-Fi. Check the letters with the host.", false);
                    return;
                }
                TableClosed(joinedHost, (joinedHost ?? "The host") + " left, so the match has ended.");
            };
            client = c;
        }

        System.Collections.IEnumerator HideWaitAtNextDeal()
        {
            while (waitSheet.IsOpen && presenter != null && presenter.DealsSeen == 0) yield return null;
            waitSheet.Hide();
        }

        void DropClient()
        {
            var c = client;
            client = null;
            c?.Leave();
        }

        // ------------------------------------------------------------------ leaving

        /// <summary>The match at a shared table ends for this phone: the host closes the table for everyone, a guest leaves it.</summary>
        void LeaveShared()
        {
            StopFriends();
            LeaveToHome();
        }

        void TableClosed(string hostName, string reason)
        {
            int you = presenter != null ? presenter.MatchYou : 0, them = presenter != null ? presenter.MatchThem : 0;
            StopFriends();
            StopTable();
            bidSheet.Hide();
            resultSheet.Hide();
            menuSheet.Hide();
            waitSheet.Hide();
            joinSheet.Hide();
            closedSheet.Set(hostName, reason, you, them);
            closedSheet.Show();
        }

        /// <summary>Closes the table or leaves it, and stops listening on the network.</summary>
        void StopFriends(bool keepForResume = false)
        {
            if (hostRoom != null)
            {
                if (keepForResume && onlineHost != null && hostRoom.Started)
                {
                    // the app is closing in the middle of an online match: leave the table standing so this phone can open it again, and tell nobody
                    onlineHost.Suspend();
                    hostRoom.Shutdown(false);
                }
                else
                {
                    hostRoom.Shutdown();
                    HostSnapshotStore.Clear();
                    if (onlineHost != null) Economy.SettleEntry(); // the table is closed for good: an entry for a game no round of which finished is given back
                }
                hostRoom = null;
            }
            tcpHost = null;
            onlineHost = null;
            beacon?.Dispose();
            beacon = null;
            DropClient();
            clientPaced = null;
            browser?.Dispose();
            browser = null;
            lastLobbyNames.Clear();
        }

        string AwayText(ClientRoom c)
        {
            int s = Mathf.Max(0, c.AwaySeconds);
            return "<b><color=#" + ColorUtility.ToHtmlStringRGB(Themes.Current.Fg) + ">Waiting for the host…</color></b> No news for a while: " + s / 60 + ":" + (s % 60).ToString("00") + " left before the match ends.";
        }

        /// <summary>How often the online phone looks at its mailbox: quickly while a match is played, slowly in the lobby and on the result screen, not at all in the background.</summary>
        Pace OnlinePace()
        {
            if (appPaused) return Pace.Paused;
            bool playing = table.Root.gameObject.activeSelf && !resultSheet.IsOpen;
            return playing ? Pace.Fast : Pace.Slow;
        }

        void OnApplicationPause(bool paused)
        {
            appPaused = paused;
            if (!paused) Economy.Refresh(); // back from the background: the day may have changed
        }

        void Update()
        {
            TickEconomy();
            if (onlineHost != null || clientPaced != null)
            {
                var pace = OnlinePace();
                if (onlineHost != null && onlineHost.Pace != pace) onlineHost.Pace = pace;
                if (clientPaced != null && clientPaced.Pace != pace) clientPaced.Pace = pace;
            }
            if (client != null && client.HostAway && Time.unscaledTime >= nextAwayText)
            {
                nextAwayText = Time.unscaledTime + 1f;
                notice.SetText(AwayText(client));
            }

            // the screen stays on in the lobby and at the table; a phone that sleeps stops answering its friends
            int sleep = SharedTable || table.Root.gameObject.activeSelf ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
            if (Screen.sleepTimeout != sleep) Screen.sleepTimeout = sleep;

            hostRoom?.Poll();
            client?.Poll();
            if (browser != null && joinSheet.IsOpen && Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 1f;
                joinSheet.SetRooms(browser.Rooms.Select(f => new JoinSheet.Room
                {
                    Host = f.HostName, Code = f.Code, People = f.People, Single = f.Single, Face = Mathf.Abs(f.HostName.GetHashCode()) % LobbyKit.Faces.Length, Tag = f,
                }).ToList());
            }
            if (hostSheet.IsOpen && hostRoom != null)
            {
                string rules = PresetStore.NameFor(PresetStore.Current);
                if (rules != lastRules) { lastRules = rules; hostSheet.SetRules(rules, GameMode.Single); }
            }
        }

        void OnApplicationQuit() => StopFriends(true);

#if UNITY_EDITOR
        /// <summary>
        /// Editor testing aid (g28.autojoin = a room code, or "address code" such as "100.101.2.3 KQPM" for a host on another network, for example over a
        /// VPN, or "online KQPM" for a table opened through the internet): joins that table as "Editor" and plays the seat through the human input paths.
        /// </summary>
        System.Collections.IEnumerator AutoJoin(string spec)
        {
            yield return Tw.Wait(1.5f);
            var parts = spec.Split(new[] { ' ', ',', ';' }, System.StringSplitOptions.RemoveEmptyEntries);
            string code = parts.Length > 0 ? parts[parts.Length - 1] : "";
            onlineMode = parts.Length > 1 && parts[0].ToLowerInvariant() == "online";
            Debug.Log("[Game28] auto-join " + spec + " from " + LanAddress.Find());
            friendsSheet.Set("Editor", 3);
            SaveProfile();
            OpenJoin();
            joinSheet.CodeField.text = code;
            autoScripted = true;
            if (onlineMode) JoinByCode();
            else if (parts.Length > 1 && IPAddress.TryParse(parts[0], out var hostIp) && RoomCode.TryPort(code, out int hostPort))
                Connect(hostIp, hostPort, null, code);
            else
                JoinByCode();
        }
#endif
        bool autoScripted;

#if UNITY_EDITOR
        /// <summary>The lobby screens as the design page shows them (Docs/visual-directions/lobby.html, #parity), for the comparison captures.</summary>
        void ParityLobby(int which)
        {
            switch (which)
            {
                case 5:
                    friendsSheet.Set("Dhanya", 0);
                    friendsSheet.Show();
                    break;
                case 6:
                    hostSheet.SetCode("KQPM", "192.168.1.23");
                    hostSheet.SetRules("Standard");
                    hostSheet.SetPeople(new[] { "Dhanya", "Asha", "Dev" }, new[] { 0, 2, 3 }, null);
                    hostSheet.Show();
                    break;
                case 7:
                    joinSheet.ClearCode();
                    joinSheet.SetRooms(new List<JoinSheet.Room>
                    {
                        new JoinSheet.Room { Host = "Meera", Face = 1, People = 2, Code = "KQPM" },
                        new JoinSheet.Room { Host = "Ravi", Face = 3, People = 4, Code = "BTRW" },
                    });
                    joinSheet.Show();
                    break;
                case 8:
                    waitSheet.Set("Meera", "KQPM", new[] { "Meera", "Dhanya", "Dev" }, new[] { 1, 0, 3 }, 1, false);
                    waitSheet.Show();
                    break;
                case 9:
                    string fg = ColorUtility.ToHtmlStringRGB(Themes.Current.Fg);
                    string B(string t) => "<b><color=#" + fg + ">" + t + "</color></b>";
                    resultSheet.Show(new[] { 19, 9 }, true, "Round 4 complete", "Bid made", "Game points: " + B("+1") + " for your team · match " + B("7 – 5") + " of 15", false, false,
                        new List<ResultSheet.ReadySeat>
                        {
                            new ResultSheet.ReadySeat { Name = "Dhanya", Face = 0, Me = true },
                            new ResultSheet.ReadySeat { Name = "Asha", Face = 2, Ready = true },
                            new ResultSheet.ReadySeat { Name = "Dev", Face = 3 },
                        }, () => { }, () => { });
                    break;
                case 10:
                    closedSheet.Set("Meera", "Meera left, so the match has ended.", 7, 5);
                    closedSheet.Show();
                    break;
                case 13:
                case 14:
                case 15:
                {
                    string f2 = ColorUtility.ToHtmlStringRGB(Themes.Current.Fg);
                    string B2(string t) => "<b><color=#" + f2 + ">" + t + "</color></b>";
                    if (which == 13) resultSheet.Show(new[] { 19, 9 }, true, "Round 4 complete", "Round won!", "Game points: " + B2("+1") + " for your team · match " + B2("7 – 5") + " of 15", false, false, null, () => { }, () => { }, "+1", true);
                    else if (which == 14) resultSheet.Show(new[] { 16, 12 }, false, "Round 4 complete", "Round lost", "Game points: " + B2("+3") + " for them · match " + B2("5 – 8") + " of 15", false, false, null, () => { }, () => { }, "+3", false);
                    else resultSheet.Show(new[] { 21, 7 }, true, "Match over", "You win the match", "Game points: " + B2("+1") + " for your team · match " + B2("15 – 11") + " of 15", true, false, null, () => { }, () => { }, "+1", true);
                    break;
                }
                case 12:
                    gameModeSheet.Open();
                    break;
                case 16:
                    friendsSheet.Set("Dhanya", 0);
                    friendsSheet.SetOnline(true);
                    friendsSheet.Show();
                    break;
                case 17:
                    hostSheet.SetOnline(true);
                    hostSheet.SetCode("KQPM", null);
                    hostSheet.SetRules("Standard");
                    hostSheet.SetPeople(new[] { "Dhanya", "Asha" }, new[] { 0, 2 }, null);
                    hostSheet.Show();
                    break;
                case 18:
                    joinSheet.SetOnline(true);
                    joinSheet.ClearCode();
                    joinSheet.Show();
                    break;
                case 20:
                case 21:
                case 22:
                    welcomeSheet.Begin("Dhanya", 0, 24);
                    welcomeSheet.Go(which - 19);
                    break;
                case 23:
                    table.SetChatVisible(true);
                    table.Seats[1].Say("Nice play!");
                    table.Seats[3].Say("Hurry up");
                    chatSheet.Open();
                    break;
                case 24:
                    settingsSheet.Show();
                    break;
                case 19:
                    problemSheet.Set("Could not reach the server. Check the internet connection.");
                    problemSheet.Show();
                    break;
                case 11:
                    notice.Show("<b><color=#" + ColorUtility.ToHtmlStringRGB(Themes.Current.Fg) + ">Dev lost the connection.</color></b> The computer plays that seat until Dev joins again with the code.", 600f);
                    break;
            }
        }
#endif
    }
}
