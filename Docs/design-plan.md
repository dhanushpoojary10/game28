# 28: multiplayer, voice and engagement plan

## Context
The published mockup (`twenty-eight-mockup.html`, artifact https://claude.ai/artifact/Dwrt4fmahzCywUonxvCiCQ) only supports 1 human vs 3 bots. The user wants local and online multiplayer, voice chat (a colleague's request), and more features that improve gameplay and attract players. Decisions made:
- **Online in the mockup is simulated.** Bots join the lobby, talk and time out, but everything looks and behaves like the real thing.
- **Voice is table-wide only.** All 4 players hear each other. There is no partner-only channel, so it stays fair.

Part A is the game design for the real build. Part B is what gets added to the artifact now.

---

## Part A: Game design for the real build

### 1. Play modes
| Mode | How it works |
|---|---|
| **Vs computer** | Offline. Three bot difficulty levels: Easy, Normal and Expert. |
| **Pass and play** | Local multiplayer on one phone, with 2 to 4 humans and bots filling the empty seats. A "Pass to Rajan" privacy screen hides each hand between turns. |
| **Same Wi‑Fi / nearby** | One phone hosts and the others join with a room code or QR code. Works without internet, good for family gatherings. |
| **Online quick match** | Skill-based matchmaking. You can queue solo or with a partner as a team. |
| **Online private room** | 6-letter room code, plus an invite link to share on WhatsApp. Choose house rules, and fill empty seats with bots. |

Online fairness and reliability:
- The server deals the cards and checks every move.
- Each turn has a 20-second timer, and a bot plays if the timer runs out.
- A player who disconnects is replaced by a bot until they reconnect.
- Players can be reported.

### 2. Voice and social
- **Table voice:** all 4 hear all 4. Options are push-to-talk or open mic, a speaking ring around the avatar, per-player mute, and a "mute everyone" toggle.
- **Quick chat:** short phrases ("Nice!", "Well played", "Nice cut") plus emoji, with a phrase pack per language. This is for players who don't want voice or don't share a language.
- **Player card:** tap an avatar to see level, country, league and bid success %, or to mute, report or add a friend.
- **Friends list and spectating:** see which friends are online and watch their tables.

### 3. Features that make 28 stand out
1. **House-rule presets.** Rules vary between tables and countries, so players choose:
   - minimum bid (14, 15 or 16)
   - if everyone passes: dealer must bid, or redeal
   - after asking for trump: must cut, or may cut
   - pair on or off
   - match target (6 or 10)
   - doubling and redoubling (full build)

   Built-in presets are Standard and Relaxed. Players can save their own under any name, for example "Family night", and the lobby shows the preset. In the full build, presets sync to the player's account and can be shared with a room.
2. **Card ladder ranks.** Ranked leagues follow the card order of 28, from Seven up to Jack, with three tiers each. Seasons reset monthly.
3. **Daily deal.** Everyone in the world plays the same deal against the same bots, and a daily leaderboard compares scores. This is easy to share.
4. **Clubs.** Groups with their own leaderboard and weekend club tournaments.
5. **Seasonal events.** Table themes for festivals around the world, with limited card backs and felts.
6. **Global from day one.** Many languages (English, Spanish, Portuguese, French, German, Japanese, Arabic, Hindi, Malayalam and more), region-based servers, and matchmaking that prefers your region and language.
7. **Coach and replay.** A guided first hand, an optional hint button, and a replay of the last round showing where the points went.
8. **Stats.** Bid success %, average points, favourite trump and longest win streak.
9. **Shareable result card.** A result image with the score, bid and a "Play 28 with me" link, sized for messaging apps and stories.
10. **Cosmetics only, never pay-to-win.** Card backs, felts and avatar frames.
11. **Built for any phone.** Small download, works on weak mobile data, and offline play against bots.

### 4. Tech notes for the Unity build (later)
- **Networking:** use a server-authoritative backend, either Nakama or Photon Fusion. Rooms, matchmaking and reconnect come built in.
- **Local play:**
  - Pass and play needs no network.
  - Same Wi‑Fi play uses Unity Transport with LAN discovery.
- **Voice:** Vivox or Photon Voice. They handle push-to-talk, per-player mute and the speaking level for the avatar ring.
- **Game logic:** keep the rules engine as pure C#. The same code then runs on the server, in bots and in replays.

---

## Part B: What gets added to the artifact

All changes go in the one file, `twenty-eight-mockup.html`, in the session folder. It is then republished to the same URL. The existing game engine is reused unchanged in shape: `legal()`, `choose()`, `trickWinner()`, `playCard()`, `resolveTrick()`, `beginPlay()` and `simulate()`.

### B1. Engine changes
- **Seat config:** add `G.seats = [{kind:'human'|'bot'|'remote', name}]` to replace the hard-coded `PEOPLE`, and a `G.mode` of `'bots' | 'local' | 'online'`.
- **Turn routing:** `advance()` and the AI paths branch on the seat kind:
  - **human** seats wait for input
  - **bot** and **remote** seats use `choose()`
  - **remote** seats also get a turn timer and occasional chat
- **Viewer seat:** add `G.viewSeat`, the human whose hand is shown at the bottom. Screen position becomes `(seat - viewSeat + 4) % 4`, applied in `renderSeats()`, `renderTrick()` and the `POS` lookups. In pass and play it changes to each human in turn.
- **Turn-based bidding:** bidding becomes a loop over seats, so human seats in pass and play each get the bid sheet after a handoff screen.
- **House rules:** `G.rules = {minBid, pair, gameTo}` feeds the bid minimum, the Declare pair button and the match end.

### B2. New and changed screens
1. **Home**
   - A mode picker with Vs computer, Pass and play, and Online.
   - A small profile strip with avatar, level, a district rank such as "Thrissur · Tier 2", and an XP bar.
   - A "Daily deal" card.
2. **Pass-and-play setup**
   - Choose Human or Bot for each of the 4 seats, with editable names.
   - A house-rules row.
   - A "Start" button.
3. **Handoff screen**
   - A full-screen "Pass the phone to Rajan" message with tap-to-reveal, shown whenever the next human differs from the current viewer.
   - Cards stay hidden until it is tapped.
4. **Online**
   - A sheet with Quick match, Create private room and Join with code.
   - Quick match shows a matchmaking screen with a searching animation and players found one by one.
5. **Lobby** (private room)
   - The room code with a Copy button, and a "Share invite" control that copies the text.
   - 4 seat slots grouped by team, where bots "join" over a few seconds with ready ticks.
   - House-rules chips, which the host can edit.
   - Voice on/off, "Fill empty seats with bots", and Start.
6. **In-game additions**
   - **Voice:** a mic button in the top bar that toggles push-to-talk or mute. Simulated speaking rings pulse on remote avatars. Tapping an avatar opens a player card with stats, Mute and Report.
   - **Quick chat:** a chat button opens a tray of Manglish phrases and emoji. Your choice appears as a bubble over your avatar, and remote players sometimes react.
   - **Turn timer:** online mode shows a countdown ring around the active avatar. When your own timer expires, a bot plays a legal card for you.
   - **Connection demo:** one remote player can drop briefly, shown as "Sunny reconnecting… bot is playing" on their seat, then come back.
7. **House-rules sheet:** minimum bid 14/15/16, pair on/off and game to 6. These are wired into the engine. Doubling is shown but marked "coming in the build".
8. **Round result additions:** XP gained, rank progress, and a "Copy result" button that copies a text result for WhatsApp.
9. **Design notes panel:** updated to explain the modes, voice rules, district ranks, daily deal, clubs and festival themes. A short list says what is simulated.

### B3. Constraints
- The artifact cannot use the microphone or real networking, so voice and online are simulated. The notes panel says so.
- Keep the current visual language: felt, kasavu trim, cream cards and gold accents. Phone width and dark/light behaviour stay as they are.

### Verification
- Run `node --check` on the extracted script after the edits.
- Republish to the same artifact URL.
- Then walk through these flows once in the live artifact:
  - vs computer round
  - pass and play with 2 humans (handoff screens appear, hands stay hidden)
  - online private room: lobby, then game with timers, chat and voice rings
  - quick match
  - house rules: min bid 16 changes the slider minimum, pair off hides the Declare pair button
  - result screen with XP and Copy result
- If the live page can't be opened in the preview browser, say so and list which flows were only syntax-checked.
