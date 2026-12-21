# Phase 1: play against the computer

Goal: judge the look and feel of the game on a real phone before any server work.
Phase 1 has **no** pass-and-play, online, voice, accounts or shop. The code leaves room for them.

## Look: Velvet Room (chosen 2026-12-01)
The game uses the **Velvet Room** direction from `Docs/visual-directions/` (artifact: https://claude.ai/artifact/CtX9kpaVUFbuLWiTapYnRE).
- **Cards:** 32 pre-drawn faces `Art/CardFaces/card_<S|H|C|D>_<J|9|A|10|K|Q|8|7>.png` (500 x 700, ivory stock, gold chamfered frame,
  Jack/9/Ace/10 carry 3/2/1/1 gold lozenges). Drawn from the same code as the artifact. Card size is 220 x 308 (5:7). Default back is `back_artdeco`.
- **Table:** `Art/Table/table_velvet.png` is the velvet oval with the brass rail baked in. A sunburst of 28 rays (drawn in `TableView`) is the score:
  your points light rays clockwise from the top (brass), theirs anticlockwise (jade), a brass diamond marks the bid.
- **UI:** chamfered lacquer plaques with a brass hairline (`UIKit.Plaque`, `UIKit.Chamfered`, `Shapes.Chamfer`), palette in `Theme`.
- **Fonts:** Josefin Sans (Regular, with Bold as its bold weight) for all text and numbers; Limelight only for headings (`UIKit.Display`).
  Limelight's "8" looks like an "S", so it is not used for numbers or the logo. Files are in `Assets/_Game28/Fonts` (SIL OFL licences included);
  menu **Game28 > Setup Fonts** rebuilds the TMP assets in `Resources/Fonts`.
- **Start screen:** the same velvet table with its brass rail across the top, cards, logo and buttons on top.
- **Match tally (2026-12-01):** the top bar shows a number and a track per team toward 15, with a brass tick at 13 and a "1 to win" chip when a team is within two points. **Not done yet:** accessibility four-colour suit setting.
- Faces are regenerated from `Docs/visual-directions/index.html` (card code in its script) if the design changes.

## Rendering and motion (2026-12-01)
- **Gamma colour space, no HDR**, so blending matches the web artifact. Textures for cards, avatars and backs use mipmaps, trilinear filtering and ASTC 4x4 at quality 100.
- **Shapes are drawn by a shader** (`Resources/Game28Sdf.shader`, component `Sdf/SdfGraphic.cs`): plaques, rings, shadows, the velvet table with its rail, the 28-ray
  sunburst, card faces. Edges are crisp at any resolution. Per-shape data travels in UV channels (the canvas rescales normals and tangents, so never use those).
- **Canvas layers** (`UIKit.Layer`): static, sunburst, board, cards, pill, pulse, pill avatar, HUD, overlay, sheets. Animating a layer re-batches only that layer.
- **Layout is in the artifact's cqw units** (`Layout.cs`, `L.Top`, `L.Bottom`); 1 cqw = 10.8 canvas pixels. The canvas scaler uses Expand on a 1080 x 2340 stage.
- **Motion** (`Motion.cs`): springs and easings; `ButtonMotion` (press to 0.94, springy release); card glow and dim ease with springs; the "your turn" pulse is the
  artifact's 1.6 s breathing ring; the sunburst fills ray by ray; banners and flights ease.
- **Parity check**: `Docs/visual-directions/parity/` has `capture-artifact.ps1`, `compare.py` and `run-unity.sh`. Menu **Game28 > Toggle Parity State** shows the
  artifact's moment in Unity. Last result: mean difference 4.4 of 255, 2.8% of pixels differ visibly (sub-pixel edges and the team label).
- The start screen, bid sheet, result sheet and rules sheets still use the older layouts; they only got the new plaque look. They are the next pass.

## Status
Playable in the Unity editor. A full match against three computer players works: home, bidding, hidden trump, eight
tricks, result, house rules, rules sheet. Verified in play mode with simulated taps and screenshots.
Not yet verified: drag-up to play a card, the Ask for trump and Declare pair buttons (code paths are tested by bots
and unit tests but not seen on a human turn), sound by ear, an Android device run. An Android debug APK was built once (`Builds/Android/Game28.apk`) before the Velvet Room restyle; rebuild to see the new look on a phone.

## Decisions
- Project: `D:\Unity\Projects\Game28`, 2D URP template, portrait, reference canvas 1080 x 2340.
- Editor: **6000.6.5f1** (installed, with Android tools). It is a 6.6 release, not necessarily an LTS. Consider an LTS before shipping.
- Targets: **Android and iOS.** iOS builds need a Mac. Android builds work from this PC.
- UI: uGUI + TextMeshPro, built entirely from code (`Scripts/Game`), so layouts change by editing scripts.
- Backend later: Nakama or Spring Boot (not part of Phase 1).

## Layout
```text
Assets/_Game28/
  Scripts/Core/     Pure C# rules engine and bots. No UnityEngine code (noEngineReferences).
  Scripts/Game/     The game: Bootstrap, GameController, TableView, CardView, HandView, SeatView, sheets, home.
  Editor/           Game28Setup: menu Game28 > Setup Project and testing helpers.
  Tests/EditMode/   27 NUnit tests for the Core assembly.
  Art/              Sprites (SVG suits and icons), Avatars, CardBacks, Table (felt).
  Resources/        Game28ArtLibrary.asset (sprites looked up by name).
  Scenes/Main.unity One object (Bootstrap) that builds everything at start.
Docs/               Design plan, HTML mockup, art notes and AI art prompts.
```

## Try it
1. Open `Assets/_Game28/Scenes/Main.unity` and press Play.
2. First time only: menu **Game28 > Setup Project** (creates the sprite library, scene and player settings).
3. Menu **Game28 > Game View Phone Size** sets the Game window to 1080 x 2340.
4. Menu **Game28 > Toggle Auto Player** makes a bot play your seat, to watch whole rounds hands-free (editor only).

## Known limits and decisions to make
- Sound: 21 effects in `Assets/_Game28/Resources/Audio`, synthesized by `Docs/audio/make_sfx.py` (edit a function and re-run to retune). `SoundBank` plays them with variations (`card_play_1..3`), pitch jitter and cross-faded music (`music_table`, `music_menu`; drop files named so into that folder and a Music switch appears in the menu). `Fx` in `Audio.cs` maps every game moment to its sound and vibration in one place.
- Haptics: `Haptics` in `Audio.cs` (Android system vibrator, iOS plugin `Plugins/iOS/G28Haptics.mm`), on/off in the menu. The Android VIBRATE permission is added at build time by `Editor/AndroidVibratePermission.cs`. Menu `Game28/Toggle Sound and Haptic Trace` logs every sound and vibration to the console.
- Only English. The mockup's Malayalam option is not built.
- Four of the generated vector files (felt, rings, panels, table-ring) are unused; the game draws those shapes in code (`Shapes`).
- The four card backs are art deco (default), scrollwork, grid and night sky. The default is set in `CardView.BackKey`; there is no picker yet.
- Avatars 02, 06, 07 and 08 are imported but not shown yet.

## Core (done)
| File | What it holds |
|---|---|
| `Cards.cs` | Suit, Rank, Card (points and strength), Deck, Seat helpers |
| `RuleSet.cs` | House rules: minimum bid, all-pass rule, must-cut, pair, play-to. Presets Standard and Relaxed. |
| `Round.cs` | One deal: bidding, hidden trump, legal moves, ask-for-trump, tricks, pair, result |
| `Match.cs` | Game points across rounds and the match winner |
| `Bots.cs` | `IBot`, `SimpleBot` ("Normal"), and `BotDriver` that performs one step per call |

## Tests
```powershell
unity test . --mode EditMode -o Logs/editmode-results.xml
```
Close the editor first (the project cannot be open twice). 27 tests, including 400 bot-played rounds.

## Next milestones
1. Test on an Android phone; adjust sizes, timings and touch targets.
2. Real recorded sound effects and music (the synthesized ones are placeholders that work).
3. Card back and avatar pickers, bot reactions with more personality.
4. Pass-and-play (Phase 2), then online with a server-authoritative `Round` (Phase 3).

## Rules the UI must respect (for later online play)
- Never show another player's cards or the hidden trump before it is revealed.
- The Core `Round` is the single source of truth. On a server it runs there, and the client only sends moves.

## Table themes (the four directions from the design artifact)
- Settings (start screen) lets the player pick Velvet Room, Heirloom, Tournament or Observatory; the choice is saved and the whole UI rebuilds in it. Defined in `Scripts/Game/Themes.cs` (`ThemeDef`: palette, corner radii, fonts, table style, score style; values copied from the artifact CSS tokens). `Theme` colours are reassigned from the chosen `ThemeDef`; `Look.Plaque` builds the right plaque shape per theme.
- Table, rails, felt, room backdrops and centre art (28 rays, 28 moons with ticks and stars, tooled oval, bridge mat) are drawn by `Game28Sdf.shader` (shapes 3, 10 to 13); the theme id travels in the vertex parameters. Heirloom adds a peg-rail scoreboard and Tournament a 28-segment bar (`TableView.Score.cs`); the other two keep the chip above the trick.
- Card faces are rendered from the artifact's own SVG card code: `index.html#export=<theme>` lays out 32 cards, Edge screenshots it, and they are sliced into `Art/Themes/<theme>/<theme>_card_S_J.png`. Fonts: Manrope, Archivo, Playfair Display, Marcellus (static weights cut from the Google variable fonts, OFL texts beside them), built into TMP assets by Game28 > Setup Fonts.
- Parity: `Docs/visual-directions/parity/run-theme.sh <deco|heir|tour|obs> "<menu name>"` renders the artifact (`#parity=<theme>`) and the Unity table in the same moment and compares. Mean difference per theme at the last run: Velvet 3.5, Heirloom 3.8, Tournament 3.6, Observatory 3.4 (of 255).
- Known differences from the artifact: the match tally in the top bar is a number and a progress track toward 15 (the artifact draws six dots toward 6); sheets (bid, result, rules, settings) follow each theme's palette and corners but are not in the artifact.

## Menu and bidding sheets (redesign)

The menu, the bid sheet and the trump step follow the page `Docs/visual-directions/sheets-redesign.html` in all four themes.
- Menu: match score strip, switches for sound, music and haptics (animated), How to play, Leave (asks first) and Resume. `MenuSheet.cs`.
- Bid sheet: the four bids in one row, the bid on a 14 to 28 scale with the higher stakes marked from 20, make/miss stakes, Pass and Bid. The trump step has four suit tiles. `BidSheet.cs`.
- Shared pieces (plaques with cut or rounded corners, switch, seat pulse): `SheetKit.cs`. The shader's Plaque shape got a border that follows the cut corners (prm.y = 1).
- Checking: `Docs/visual-directions/parity/run-sheet.sh <deco|heir|tour|obs> <menu|bid|trump> <a|b>` renders the page and the Unity sheet in the same state and compares the panel area (mean difference 2.8 to 8.4 of 255; the rest is text anti-aliasing and font metrics). `offsets.py` lists the pixel shift of each element.
- Known differences: seat avatars are initials as on the page (the table seats use portraits); suit tiles use the game's suit icons instead of font glyphs; long titles in Playfair and Archivo sit about 10 px left of the page.

## Phase 2, step 1: the table split into a session and a presenter

Groundwork for local multiplayer (plan: `C:\Users\Dhanush\.claude\plans\it-should-have-local-shimmying-rocket.md`).
- `Scripts/Game/Session/TableSession.cs` runs the real game (Round, Match, the computer seats) and waits for human seats' actions in a per-seat inbox. It checks every action with the rules and refuses illegal ones.
- It tells each listener what happened from that listener's seat (`TableEvent`, `Session/TableEvents.cs`): a seat gets only its own cards, and the hidden trump only if it bid. Cards travel as codes (suit * 8 + rank).
- `Session/TablePresenter.cs` draws those events for one seat and sends that player's choices (`PlayerAction`). The table is turned so that seat sits at the bottom, and "you" and "your team" follow it.
- `GameController` now only wires the home screen, the sheets and one session plus one presenter. The bid sheet and the result sheet take plain data instead of a Round or a Match.
- Editor test aids: **Game28 > Toggle Scripted Human** plays seat 0 through the human input paths (bid sheet, hand, Ask, Pair, and a refused card first), and **Game28 > Local Seat/n** plays from another seat.
- Not done yet: portraits stay with screen positions, so from a seat other than 0 the faces do not follow the names. This gets fixed with the lobby's player avatars.

## Phase 2, step 2: messages and the in-memory transport

- `Scripts/Game/Net/NetMessage.cs`: the messages between phones (Hello, Lobby, Start, Event, Action, Ping, Bye, Refused) as JSON, with a protocol version, plus the transport interfaces `IHostTransport` and `IClientTransport`.
- `Scripts/Game/Net/MemoryTransport.cs`: host and clients in one process. Messages arrive in order and only when polled, and a closed side is noticed. It is used by the tests and by the transport-independent code paths.
- `Scripts/Game/Net/Rooms.cs`:
  - `HostRoom` keeps the lobby (refusing a full table, a running match or another version), seats people with `Core/SeatPlanner.cs`, starts the `TableSession` and sends each phone the events of its own seat. When someone drops out during a match, a computer player takes their seat.
  - `ClientRoom` joins, receives its seat and the events, and sends the player's actions.
- `Tests/EditMode/NetLoopbackTests.cs`:
  - 2, 3 and 4 people each play 200 rounds over messages; every phone agrees with the host on every result.
  - A leak check confirms no phone is ever sent another seat's card or the hidden trump. A separate test proves the check catches both.
  - An illegal card from a phone is refused and changes nothing.
  - A drop-out is replaced by a computer player and the others play on.
  - Seats follow the join order.

## Phase 2, step 3: Wi-Fi connection, room code, finding games nearby

- `Scripts/Game/Net/TcpTransport.cs`:
  - `TcpHost` listens on the first free room port (47828, 47838, 47848 or 47858). `TcpJoin` connects in the background with a 5-second limit.
  - Each message is a 4-byte length plus UTF-8 JSON. Reading runs on background threads, and everything received waits in a queue until the main thread polls.
  - Both sides send a heartbeat every second and drop a phone that has been silent for 6 seconds.
- `Scripts/Game/Net/RoomCode.cs`:
  - The 4-letter code holds the last two numbers of the host's address and its port. The joining phone takes the first two numbers from its own address. Letters I and O are not used.
  - `LanAddress.Find` picks the phone's Wi-Fi or hotspot address.
- `Scripts/Game/Net/LanDiscovery.cs`: the host announces its room by UDP broadcast once a second on port 47827, and `LanBrowser` lists the rooms it hears. On Android it holds a multicast lock while listening. iOS joins by code only.
- Permissions: the Android build adds INTERNET, ACCESS_NETWORK_STATE, ACCESS_WIFI_STATE and CHANGE_WIFI_MULTICAST_STATE (checked in the built APK). iOS builds add NSLocalNetworkUsageDescription (`Editor/IosLocalNetwork.cs`).
- `Tests/EditMode/TcpTransportTests.cs`:
  - Four players complete 40 rounds over real TCP on this computer and agree on every result, with no leaks.
  - Phones learn when the host leaves, and a silent phone is dropped after the timeout.
  - Discovery finds a room, and room codes round-trip, are unique and refuse bad input.
  - 73 EditMode tests pass in total.

## Phase 2, step 4: the lobby screens

Built from `Docs/visual-directions/lobby.html` (approved), in all four themes. Compared with the page using `parity/run-sheet.sh <theme> <start|host|join|wait|ready|closed|drop> a`: mean difference 2.7 to 7.4 of 255 (the drop-out notice is higher only because the table behind it differs).
- **Start screen:** the second tile is now "Play with friends · Same Wi-Fi" (`HomeView.BuildTiles`).
- **Sheets** (`Scripts/Game/Lobby/LobbySheets.cs`):
  - `FriendsSheet`: name and face, saved in `g28.name` and `g28.face`.
  - `HostSheet`: room code, Wi-Fi address, the table diagram, house rules, Close and Start.
  - `JoinSheet`: tables nearby (Android), the code field, status.
  - `WaitSheet`: also "You're back" after a drop-out.
  - `ClosedSheet` and `TableNotice`.
  - Shared pieces are in `LobbyKit.cs` (faces, text field, `TableDiagram`).
- **The round result** (`ResultSheet`) now follows screen 6. At a shared table it shows who is ready, and Ready waits for the others.
- **Faces:** people at a shared table show their face colour and initial on the table instead of a portrait (`TableView.SetFace`).
- **Session:**
  - `TableSession` takes faces and sends `ReadyState` and `SeatChanged`.
  - `Rejoin` gives a returning player their seat back from the next deal. `HostRoom` recognises them by device id.
- **Wiring:** `GameController.Friends.cs` handles hosting (TcpHost, HostRoom, LanBeacon), joining (list or code, ClientRoom, TcpJoin), leaving, and the host closing.
- **Editor test aids:**
  - **Game28 > Parity Sheet > Lobby …** shows each lobby screen as the page does, for comparison.
  - `g28.autojoin` set to a room code makes the editor join that table on play and play its seat through the normal controls. Clear it with **Game28 > Auto Join Off**.
- **Test between real devices (2026-12-04):** the phone hosted and the editor joined by code over the PC hotspot.
  - Lobby, start, bidding and tricks stayed in sync, each from its own seat.
  - The drop-out notice appeared at once, and the computer played the seat.
  - Rejoining showed "You're back" and handed the seat back at the next deal.
  - Closing the host app showed "The table closed".
- **Fixes after that test:**
  - Computer portraits now follow the seat on every phone.
  - The "You're back" sheet shows the host's name and the real seats.
  - The result names the round that ended.
  - The notice sits under the top bar.
  - Long titles shrink beside the close button.
  - The screen stays awake in the lobby and at the table.
  - The heartbeat timeout is now 12 s.
  - The friends tile says OPEN.
