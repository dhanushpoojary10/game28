# Bid Royale 28 – online multiplayer plan (plan only, nothing built)

## Goal
Friends in different places play one 4-seat table over the internet: private rooms with a code first, then "find me a game". Computers fill empty seats, exactly as in local play.
Phones are the only clients (Android now, iOS later). Cards stay hidden: no client may ever receive another seat's cards.

## What we already have (and what it saves us)
- **Host-authoritative table.** One `TableSession` runs the match; each seat gets *its own filtered* `TableEvent`s and sends back `PlayerAction`s (`Net/Rooms.cs`, `Session/`).
- **Transport is already an interface** (`IHostTransport` / `IClientTransport`, JSON `NetMessage`, protocol version, heartbeat and timeout in `TcpTransport.cs`). Online is a new transport plus a place to run the table.
- **Core is pure C#** (rules, scoring, bots, `BidStrategy`) and `TableSession` only touches Unity through `Tw.Wait`, which is already injectable. It can run on a server with little change.
- Lobby, drop-out → computer takes the seat, rejoin from the next deal, 30 s turn timer, ready strip: all exist and were tested on phones over Wi-Fi.

What does **not** carry over: room codes (they encode a LAN address), UDP discovery, and trusting the host (on the internet the host's phone could read every hand).

## The one big decision: where does the table run?
| Option | How | For | Against |
|---|---|---|---|
| **A. Dedicated game server (recommended)** | Small .NET service runs `TableSession` per room; phones connect over secure WebSocket | Fair (no one sees hands), survives anyone leaving, reuses Core and the protocol, cheap to run, we control rules/version | We write and host a server; need monitoring |
| B. Relay for a host phone | Keep host-authoritative, relay traffic (Unity Relay or own) | Least new code | Host can cheat; host leaving or backgrounding ends the table; battery/NAT pain; no real matchmaking |
| C. Third-party framework (Photon, Nakama, PlayFab) | Use their rooms/matchmaking | Fast start, accounts/leaderboards included | Our table logic must be reshaped to their model; vendor cost and lock-in |

Recommendation: **A**. B only if you want a "friends only, trust each other" release very fast; it is throwaway work once A exists.

## Target architecture (option A)
```
Phone (Unity)  ──wss──►  Gateway/Room service (.NET, same Core + Session code)
  TablePresenter           ├─ Rooms: code → TableSession (+ seats, listeners)
  ClientRoom               ├─ Auth: verifies identity token, issues session
  WebSocketClient          ├─ Matchmaking queue (phase 3)
  (IClientTransport)       └─ Store: users, rooms, results (small DB)
```
- **Same message flow as today**: Hello → Lobby → Start → Event/Action. The server plays the role `HostRoom` plays now; `ClientRoom` stays almost unchanged and gets a `WebSocketClient`.
- **Rooms:** server-issued 4-letter codes (same alphabet) replace LAN codes. A room holds a lobby, then a `TableSession`, then results.
- **Shared code:** move `Core` plus the engine-free parts of `Session` and `NetMessage` into a shared assembly (`Game28.Shared`) that both Unity and the server compile. Replace Unity's `JsonUtility` with one serializer both sides use (keep the field names so the wire format barely changes), and bump `ProtocolVersion`.
- **Time on the server:** the turn clock and bot "thinking" delays use an injected time source (`Wait` is already a hook), no coroutines.

## Identity and accounts
- Phase 1: anonymous device identity (what `deviceId` already is), name and face chosen in the app. Enough for private rooms.
- Phase 2: sign-in with Google Play Games (Android) and Sign in with Apple (iOS, required by Apple if any social login exists); server verifies the token. Needed for friends lists, ranking, and rejoining from a new phone.
- Never trust the client for anything: seat, hand, score and turn order all come from the server.

## Cheating and fairness
- Server sends each seat only its own cards; hidden-trump card only to the bidder (already how events are filtered).
- Every action is validated by `Round` on the server (already true for `Submit`). Rate-limit and size-limit messages, drop malformed ones.
- Turn timer enforced on the server; timeout → computer plays for that seat (already designed).
- Collusion over voice chat between partners can't be prevented; note it, don't chase it.
- Optional later: the server keeps every deal's seed and action list for dispute review and replays.

## Connection quality (the part local play never had)
- Heartbeat and timeout exist; lengthen for mobile networks, and add **reconnect with resume**: server keeps the seat for ~60 s and replays the current state (today rejoin is "from the next deal"; online should resync mid-round with a full state snapshot event per seat).
- Handle app backgrounding (Android pauses sockets): reconnect on resume, show "reconnecting…".
- Server restarts/deploys: drain rooms, or persist round state so a restart doesn't kill tables.
- Latency is not a concern for a turn-based card game; the UI animations already run per event on the client.

## Matchmaking and social (later phases)
- Private room by code, invite by share link/deep link (Android app links; iOS universal links).
- Quick match: queue for 1–4 humans, wait a few seconds, then fill with computers; optional ranked ladder using game points.
- Friends list, recent players, report/block, simple name filter. Required before a public release: privacy policy, age rating, data-deletion path (Play Store and App Store).

## Phases
1. **Foundations (≈2 weeks).** Shared assembly; headless `TableSession` host in a console app; one serializer; a loopback test running 4 simulated clients against the server in-process. Gate: all existing tests + server-run 1000 simulated matches.
2. **Private online rooms (≈3 weeks).** WebSocket server, room codes, `WebSocketClient`, "Play online → Create/Join" in the lobby sheets, reconnect with mid-round resume, deploy to one small VM behind TLS. Gate: 4 real phones on mobile data and Wi-Fi finish a match; kill a phone's network mid-bid and it comes back.
3. **Accounts and friends (≈2–3 weeks).** Google Play Games / Apple sign-in, user store, friends, invite links, reporting.
4. **Quick match and ranking (≈2 weeks).** Queue with computer back-fill, ladder, anti-abuse (leaving mid-match penalty).
5. **Hardening and launch (≈2 weeks).** Load test (hundreds of concurrent tables), monitoring/alerts, crash and analytics, store listings, privacy docs, staged rollout.
(Estimates are rough, for one developer working with Claude; accounts/store paperwork can add calendar time.)

## Hosting and cost
- A single small VM (about 2 vCPU) holds hundreds of tables; the game is tiny in CPU and bandwidth. Expect roughly US$10–40 a month at the start (VM, domain, TLS, small managed DB), growing with players, plus store developer fees (Google one-time, Apple yearly).
- Choose a provider with a region near most of your players (Kerala/India first), and add a second region only if latency complaints appear.

## Testing
- Server-side deterministic simulations (seeded deals, bots in all seats) comparing results with the in-app engine.
- Fault injection: dropped packets, delayed/duplicated/out-of-order messages, client disappears mid-trick, two phones claiming one seat, old app version.
- Existing `NetLoopbackTests` pattern extended to a WebSocket loopback.
- Soak test: 500 simulated tables for several hours.

## Risks
- **Mid-round resync** touches `TablePresenter` (896 lines) which today assumes it sees every event from the start of a deal. This is the riskiest client change.
- Serializer swap must keep Unity (IL2CPP, stripping) and server in agreement; cover with round-trip tests of every event type.
- Apple review needs sign-in with Apple and privacy details; plan for a week or two of review loops.
- Support burden once strangers play (abuse, disconnect disputes). Start with private rooms to learn before opening quick match.

## Decisions needed from you before phase 1
1. Option A (own server, recommended) vs B (host phone + relay, faster but cheatable) vs C (third-party framework).
2. Private rooms first, or quick match from day one?
3. Android only at launch, or iOS too (adds Apple sign-in and review)?
4. Anonymous play allowed, or sign-in required?
5. Budget and who hosts/operates the server (you, or a cloud account we set up).
