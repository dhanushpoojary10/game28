# Phase 1 implementation notes (branch `feature/monetization-phase1`)

What was built for Phase 1 of the Technical Plan v1.1, how it differs from the plan, and what is still needed before it can ship.
Written 2026-12-21. Nothing here has been run on a phone or against the live database yet.

## What is in the game now

| Piece | Where |
|---|---|
| Wallet (coins, free games, ads today), every allowed change, and the game's copy of the database rules | `Scripts/Game/Economy/WalletState.cs`, `WalletLogic.cs` |
| The economy service: reads the wallet, entries, settling, ads, Remove Ads flag | `Economy/Economy.cs` (calls run on a background thread, answers delivered by `Economy.Pump()`) |
| Database access over REST under the signed-in uid | `Economy/WalletStore.cs` (`FbWalletStore`; `MemoryWalletStore` for tests) |
| Full-screen ad pace (every 3rd finished game vs computer, 4 min apart, 6 a day, none for new players, after 3 losses, or for Remove Ads) | `Economy/Ads.cs` (`InterstitialGate`), hooked in `TablePresenter` (result sheet) |
| Ad network and store behind interfaces | `Economy/Ads.cs`, `AdNetwork.cs`, `Store.cs` |
| Coins page, limit dialog, coin chip, line under Start | `Economy/EconomySheets.cs`, `HomeView.BuildCoinChip`, `HostSheet.SetEntryLine`, `GameController.Economy.cs` |
| Entry at Start, next game at the same table, resume, settle | `GameController.Economy.cs`, `GameController.Friends.cs`, `Economy/NextGameEntry.cs` |
| Table hooks: match number, round finished, next-game gate, "let the Ready time run out" | `Session/TableSession.cs` |
| Snapshot fields `matchNo`, `entryKey`, `entryKind`, `dealFinished` | `Net/HostSnapshot.cs`, `Net/Rooms.cs` |
| Rules for `users` and `config` merged into the published file | `Docs/firebase-rules.json` via `Tools/firebase/merge_wallet_rules.py` |
| Shared list of 62 wallet cases, run against the rules file and the game's copy | `Docs/firebase-tests/wallet-cases.json`, `Tools/firebase/rules_test.js`, `EconomyRulesCorpusTests` |
| Remote settings seed | `Docs/firebase-config-seed.json` |

`FirebaseTransport.cs` was not changed. `HostSnapshot.cs` (four fields) and `firebase-rules.json` (two new branches, old branches byte for byte) were.

## Where it differs from the Technical Plan v1.1

1. **Wallet fields.** `day` is a number (days since 1970 in India time), not the text "2026-12-18", because the rules can compute it from `now`. Added `refundsToday` and `lastDay`.
2. **Refund cap.** At most 5 refunds a day. The rules cannot know whether a round was really finished, so without a cap a cheating phone could open and "refund" tables for ever.
3. **Constants live in the rules.** The 100, 5, 10, 20, 30 s and 5 are written into the rules file, not read from `config/economy`, so a settings change cannot weaken them. `config/economy` carries only the ad pace and `minBuild`. Changing an economy number therefore means editing `EconomyConfig.cs`, `merge_wallet_rules.py`, and publishing the rules; the test `TheRulesFileAndTheGameAgreeOnTheNumbers` fails if they drift.
4. **Entry per game.** Section 5.2 of the plan was marked "to confirm". It is built that way: each new game at a table that plays on needs its own entry, held before the next deal, and a host who lets the 45 s Ready time run out at a game boundary is not charged: the table closes ("The host was away").
5. **Daily reward** (+10, once a day) is in Phase 1, as the plan's rules table lists it. Streaks stay in Phase 2.
6. **Placement.** The coin chip sits under the tagline on the start screen (the top bar has no room, and above the marquee it overlapped the title). The "Start uses 1 free game" line sits under the Close/Start buttons (there is no room above them).
7. **Resumed table.** It never charges a second time: `Economy.StartEntry` with the saved game number returns the open entry. If that entry had been given back in between (a failed resume cleared the table), it is made again, which is correct because it was refunded.

## Still to do before release (needs you)

1. **Publish the rules.** Back up the current rules in the console (copy them), then paste `Docs/firebase-rules.json`. The wallet check is now split into one short rule per field (the longest is about 800 characters; it was one expression of about 5,800), so the console should not call it too complex. Try a few writes in the Rules Playground first, including one that writes only `users/<uid>/wallet/coins` (it must be refused).
2. **Create `config/economy`** in the database from `Docs/firebase-config-seed.json`, and check that `users/…/wallet` is created when the game is run once.
3. **Google AdMob.** Create the AdMob app and two ad units (rewarded, interstitial). Import the Google Mobile Ads Unity plugin, put the AdMob app id in its settings, add `GOOGLE_MOBILE_ADS` to the Android scripting define symbols, and put the real unit ids in `AdNetwork.cs` (they are Google's public test ids now). `AdMobAds` was written from the plugin's documented API and has **not been compiled**.
4. **Remove Ads purchase.** `IStoreProvider` is ready and the Coins page uses it, but no Unity IAP adapter exists yet: a release build shows the button as "Soon". Needs the Unity IAP package, a product `remove_ads` in Play Console, and the adapter.
5. **Version number.** Raise `BuildInfo.Build` and `AndroidBundleVersionCode` together with each release. To force an update, set `minBuild` in `config/economy` to the first good build.
6. **Device test.** Nothing was tried on a phone: ads, the Coins page on a real screen, two phones playing a second game at a table, closing the app and resuming, a table closed before the first round (refund).

## How the wallet rules work (changed from the first version)

Every wallet write carries two extra fields the game fills in: `op`, the kind of change (`new`, `roll`, `ad`, `daily`, `entry`, `refund`), and `seq`, a counter that must go up by exactly 1 in each write. Each field has its own short rule saying what that field may do under each kind (for example `coins` may rise by 20 under `ad`, fall by 20 or stay under `entry`). All field rules must pass, so a write is accepted only if every field fits one and the same kind: the same result as the earlier single long rule. The `.write` rule on the wallet requires the counter step, which also stops anyone from changing one field alone (such a write leaves `seq` where it was). The shared list of 62 cases now also says which kind each allowed case is, and `rules_test.js` checks that exactly that kind passes and no other. Wallets written by an earlier version of the rules do not exist (nothing was published), so there is nothing to migrate.

## Known gaps

- **A new uid is a new wallet.** "Delete my data", clearing the app's storage, or reinstalling gives a fresh uid with 100 coins and 5 free games. Linking the account (Play Games) is Phase 2.
- **Phase 1 trusts the phone for ads and refunds.** The rules bound what a cheating phone can get (20 coins per 30 s, 10 ads a day, 5 refunds a day) but cannot see an ad or a finished round. That is acceptable only because nothing but Remove Ads is sold; coin packs wait for server checks (Phase 1b).
- **The resume window runs from the start of the last deal** (3 minutes), not from the moment the app closed. A host whose app dies late in a long deal may find the snapshot already expired; money is safe (the entry is settled as closed), but the "Resume your table?" prompt is lost. In the online workstream's files; unchanged.
- **The rules were checked with a stand-in evaluator, not the Firebase emulator** (no Java on this PC): `node Tools/firebase/rules_test.js`. It proves the logic of our expressions, not Firebase's own limits.
- **`minBuild` is only checked when hosting.** Old guests are already refused by the protocol version.

## How to check it

```powershell
node Tools/firebase/rules_test.js                 # the rules file against the shared list
python Tools/firebase/merge_wallet_rules.py --check   # the file is merged and the old branches are untouched
unity command test run --filter Game28.Tests --async-tests    # with the editor open on the project
```

Editor testing aid: `EditorPrefs g28.fakewallet = true` keeps the wallet in memory so the screens can be looked at without the database. The editor and development builds use pretend ads and a pretend store; release builds do not (no SDK means no ads and nothing is paid).
