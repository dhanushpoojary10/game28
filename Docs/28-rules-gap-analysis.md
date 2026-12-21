# 28 (Kerala house rules): gap analysis and implementation plan

Status: analysis and planning only. No code has been changed.

Sources read:

- **Doc A** – `28 Card Game.docx` ("28 Card Game – Custom House Rules"). This is the colleague's own text and is treated as **primary**.
- **Doc B** – `Software Requirements Document - 28 (Lelam) Card Game Mobile App (1).pdf`. It says it is *"Derived from Custom House Rules"*, so it is a second-hand rewrite of Doc A. It adds rules Doc A does not contain and contradicts Doc A in a few places. Where they disagree I follow Doc A and flag the difference. Where Doc B adds something, I label it **SRD-only**.

Code reviewed: everything under `Assets/_Game28/Scripts/Core` (`Cards.cs`, `RuleSet.cs`, `Round.cs`, `Match.cs`, `Bots.cs`), the game flow in `Scripts/Game/GameController.cs`, the settings and bidding screens in `Scripts/Game/Sheets.cs`, and the EditMode tests.

---

## 0. Headline findings

The current game is a **single-stage 28 with a suit-only hidden trump, forced trump-asking and ±1 scoring to 6 points**. The colleague describes a **two-stage deal with a physical face-down trump card, an optional ask-or-discard, an overcall stage, Thani (solo slam), tiered scoring to 15 points, and redeal rules**. These are structurally different games, so this is a rules-engine change in `Round`/`Match`, not a settings tweak.

The biggest gaps, in order of gameplay impact:

1. **Stage 2 does not exist.** There is no second deal, no 22–28 overcall, no trump replacement, no Thani.
2. **The hidden trump is a suit, not a card.** The bidder keeps all 8 cards in hand and can play any of them. In the described game the trump card leaves the hand and goes face down, so the bidder holds 7 cards until the trump is revealed.
3. **A void player is forced to ask for trump.** The colleague says they *may either discard or ask*. This changes how long trump stays hidden, which is the heart of the game's strategy.
4. **Scoring is wrong.** The code gives +1 / −1 and plays to 6 or 10. The colleague describes +1/+2/+3 tiers, failed bids giving points to the opponents (never negative), a 15-point target, and 13/14 warnings.
5. **None of the invalid-deal redeals exist** (four Jacks, zero-point hand, all 8 trumps in the bidding team).
6. **Phase 1 legality rules are missing:** the bidder-lead restriction and the Jack-discard prohibition.
7. **The Pair (K+Q of trump) rule is in our code but not in the colleague's rules.** It needs confirmation or removal.
8. **The "dealer must bid" rule is attached to the wrong seat.** It applies to the dealer when all pass. The colleague says the player to the dealer's right must bid.

The rank order, card points, partnerships, anticlockwise order, follow-suit, trick-winner logic and "bid made when points ≥ bid" are already correct.

---

## 1. Source notes: where the documents disagree

| # | Topic | Doc A (colleague) | Doc B (SRD) | Treatment |
|---|---|---|---|---|
| S1 | Who may lead trump while hidden | Bidder cannot lead the hidden trump suit unless they hold no other suit | FR-PH1-02 agrees, but FR-PLAY-01 says *"Bidder can lead the trick with trump unless its opened"* | Contradiction inside Doc B. Almost certainly a typo for "cannot". Follow Doc A. Confirm (Q8). |
| S2 | Stage 1 high call | "20 or above … winners 2, loser's opponent 3". The table says only "20". | 20–28 | Compatible. Confirm 21–28 are included (Q13). |
| S3 | Stage 2 overcall range for scoring | Table says **22 – 27** | 22–28, plus a **flat vs tiered (+2 for 22–24, +3 for 25–28)** host setting, tiered by default | Tiered scoring is SRD-only. Doc A's table leaves **28** unscored (Q4). |
| S4 | Redeal condition 3 timing | "The bidding team holds all 8 trump cards." No timing given. | Evaluated after the trump is locked (after both stages) | SRD-only timing. Confirm (Q11). |
| S5 | Dealer rotation | Not mentioned | Rotates anticlockwise each round; a redeal keeps the same dealer | Doc A only says redeal is "by the same dealer". Rotation is SRD-only (Q12). |
| S6 | Bidder holding 7 cards | Trump card placed face down "before the remaining cards are dealt" | FR-STG2-01 says the bidder has **7 cards in hand + 1 face down** | Consistent. It exposes an unanswered question about trick 8 (Q1). |
| S7 | Trump never revealed | Not mentioned | FR-PH2-02 says the face-down card "still belongs to the bidder's hand/tricks as applicable" | Vague. See Q1. |
| S8 | Bidder asking for trump | "ask the bidder to reveal" (asker is another player) | FR-PH1-03: *"The bidder cannot ask to reveal trump when void … or if they choose to reveal, they must follow the same play mandate"* | Ambiguous. See Q6. |
| S9 | Jack discard rule | Written inside the Phase 1 section, as one run-on sentence | Calls it a "Global Constraint" (all phases) | Doc B's reading is an interpretation. See Q7. |
| S10 | Forced first bid | "Dealer's right person **by default** must call minimum 14 or above" | "he cannot pass" | Doc B turns "by default" into an absolute rule. See Q2. |
| S11 | Warnings at 13/14 | A one-line mention | A UI indicator plus an audio cue | Rule content unknown. See Q14. |

Doc B items I deliberately ignored: UI/UX requirements, lobby, matchmaking, networking, timers, reconnection and performance.

---

## 2. Understanding of the traditional game as described

This is what Doc A describes, from the start of a match to its end.

**Table.** 4 players in 2 fixed partnerships, partners opposite. 32 cards (J, 9, A, 10, K, Q, 8, 7 in 4 suits). J=3, 9=2, A=1, 10=1, others 0, for 28 points in total. Rank in a suit runs J > 9 > A > 10 > K > Q > 8 > 7. The first team to **15 game points** wins. Warnings come at 13 and 14.

**Order.** Dealing, bidding and play all move anticlockwise, starting with the player to the dealer's right. The same player leads the first trick.

**Round flow.**

1. **Deal 4 cards each (Stage 1).**
2. **Stage 1 bidding.** Each player gets one turn (bid or pass). A turn is not repeated after bidding or passing. A setting can allow multiple bids per stage. The first bidder (dealer's right) must open at 14 or higher. Each bid must beat the last, with no upper limit up to 28. Bids of 14–19 are a *low call* (win +1, lose = opponents +2). Bids of 20 or more in Stage 1 are a *high call* (win +2, lose = opponents +3).
3. **Hidden trump.** The highest bidder places one card, face down, from their 4 cards. Its suit is trump, and only the bidder knows it.
4. **Deal the remaining 4 cards (Stage 2).** Everyone now has 8 cards, except that the bidder has 7 in hand plus the face-down card.
5. **Invalid-deal check.** Redeal with the same dealer if any player holds all four Jacks, any player's 8 cards have 0 points, or the bidding team holds all 8 cards of trump.
6. **Stage 2 (optional overcall).** Each player gets one anticlockwise chance to bid **22–28** to outbid the Stage 1 winner. A successful overcaller becomes the bidder. The old hidden card goes back to its owner's hand, and the new bidder puts down their own face-down trump card (from all 8 of their cards).
7. **Thani.** Any player who did not bid in Stage 2 may declare Thani. This is a solo slam: the partner's cards are face down and out of play, there is no trump, and the caller must win all 8 tricks.
8. **Play, Phase 1 (trump hidden).**
   - The highest card of the led suit wins, and trump suit cards have no power.
   - The bidder cannot lead the hidden trump suit unless they hold nothing else.
   - A player who cannot follow suit may either discard or ask for the trump to be shown. On a reveal the card returns to the bidder's hand, play moves to Phase 2, and the asker must play a trump if they have one.
   - No one may discard a Jack unless all their remaining cards are trump. While trump is hidden, even the bidder may discard a trump card.
9. **Play, Phase 2 (trump revealed).** The highest trump wins the trick. If no trump is played, the highest card of the led suit wins. The trick winner leads the next trick.
10. **Scoring.** After 8 tricks, the bidding team wins the round if its captured card points are at or above the bid. Game points follow the tier table. Failure gives the points to the opponents.

| Call | Bidding team wins | Opponents win (bid fails) |
|---|---|---|
| Stage 1 low, 14–19 | +1 | +2 |
| Stage 1 high, 20+ | +2 | +3 |
| Stage 2 overcall, 22–27 (28 unspecified) | +2 | +3 |
| Thani | +3 | +4 |

---

## 3. Map of the current implementation

| Area | Where | What it actually does |
|---|---|---|
| Deck, points, rank | `Cards.cs:7-10, 27-39, 73-107` | 32 cards. J/9/A/10 = 3/2/1/1. Strength 7<8<Q<K<10<A<9<J. `Deck.Deal` shuffles and gives **each seat 8 cards in one go**. |
| Seats and teams | `Cards.cs:114-120` | Seats 0–3 are numbered in play order. Team = `seat & 1`. Partner = `seat + 2`. |
| Rules / settings | `RuleSet.cs:19-26`; UI `Sheets.cs:505-510` | `MinBid` (14/15/16), `AllPass` (DealerMustBid or Redeal), `MustCutAfterAsk`, `PairEnabled`, `GameTo` (**6 or 10**). Presets "Standard" and "Relaxed". |
| Round state | `Round.cs:7-15` | Phases are `Bidding → ChoosingTrump → Playing → Finished`, plus `Redeal`. There is no second stage. |
| Bidding | `Round.cs:181, 191, 196-226` | Order starts at the seat after the dealer. Each seat gets exactly **one** turn. A bid must be ≥ max(MinBid, high+1) and ≤ 28. The forced-bid rule applies to the **last** bidder (the dealer) if everyone else passed. |
| Trump | `Round.cs:231-240` | `TrySetTrump(seat, Suit)` accepts a **suit** present in the bidder's first four cards. It sets `Target = HighBid`. No card is removed from any hand. |
| Hands | `Round.cs:245-253` | `hands[]` hold all 8 cards from the start. `firstFour` is just the first four. During bidding the UI shows `firstFour`. |
| Legal moves | `Round.cs:262-280` | Lead: any card. Follow suit if able. Void with trump **hidden**: no legal cards, the player **must** ask. Void with trump revealed: any card, except the asker, who must play a trump if they have one (when `MustCutAfterAsk`). |
| Trick winner | `Round.cs:89-109` | Led suit wins unless `trumpRevealed` and any trump-suit card is in the trick. This is evaluated **when the trick is resolved**, so it counts trump cards played before the reveal. |
| Pair | `Round.cs:343-358` | K+Q of trump in one hand, after the team has won a trick, moves the target by ∓4. A UI button exists. Default **on**. |
| Round result | `Round.cs:61-81` | `BidMade = points >= target`. `GamePointDelta = +1 / −1`. |
| Match | `Match.cs:17-33` | The bidding team gets +1 or −1. The match ends when a team reaches `GameTo` **or the other team falls to −GameTo**. |
| Dealer rotation | `GameController.cs:124` | `dealer = (dealer+1)&3` at the start of **every** round, including after a redeal. |
| Flow | `GameController.cs:122-216` | Bid → pick trump suit → show all 8 cards → play 8 tricks → result. Match game points appear only on the result sheet. The table HUD shows round card points. |
| Bots | `Bots.cs:101-166` | `SimpleBot` bids from the first four cards and never above 22. It picks a trump suit. When void it always asks. It has no Stage 2, Thani, discard choice or Jack rule. |
| Rules text | `Sheets.cs:421-430` | The in-game "How 28 works" text describes the current rules (±1, ask-when-void, Pair). |
| Persistence | `Sheets.cs:41-62` | `RuleSet` is saved with `JsonUtility` in PlayerPrefs, so existing devices hold old presets (e.g. `GameTo = 6`). |

---

## 4. Comparison (Phase 3)

Status key: **Missing** · **Incorrect** · **Different** (behaves differently) · **Incomplete** · **Correct** · **Config** (configurable variation) · **Unconfirmed** (our behaviour has no support in the colleague's text).

### 4.1 Already correct

| ID | Area | Colleague | Current | Note |
|---|---|---|---|---|
| OK-1 | Deck and points | 32 cards, J=3 9=2 A=1 10=1, 28 total | `Cards.cs:27-39`, covered by a test | Matches. |
| OK-2 | Rank order | J, 9, A, 10, K, Q, 8, 7 | `Cards.cs:10` | Matches. |
| OK-3 | Teams | 4 players, partners opposite | `Cards.cs:114-120` | Matches. |
| OK-4 | Direction | Anticlockwise from the dealer's right | `Round.cs:181, 238` | Matches, provided seat index order is anticlockwise on screen (comment at `Cards.cs:110` says it is). |
| OK-5 | Single-bid default | One turn per player per stage | `Round.cs:221-226` | Matches for Stage 1. |
| OK-6 | Bid ordering | Each bid higher, no ceiling to 28, min 14 | `Round.cs:191, 205` | Matches. `MinBid` is also a setting (14/15/16). |
| OK-7 | Trump source (Stage 1) | Trump comes from the bidder's own 4 cards | `Round.cs:234` | The suit must be in the first four. Matches. |
| OK-8 | Follow suit | Mandatory | `Round.cs:268-270` | Matches. |
| OK-9 | Hidden trump has no power | Highest led suit wins | `Round.cs:89-109` with `trumpRevealed=false` | Matches (see D-10 for a nuance). |
| OK-10 | Winner leads | Trick winner leads next | `Round.cs:318` | Matches. |
| OK-11 | First lead | Player to dealer's right | `Round.cs:238` | Matches. |
| OK-12 | Bid made | Captured points ≥ bid | `Round.cs:75` | Matches. |
| OK-13 | Asker must cut | Asking player must play trump if they hold one | `Round.cs:274` | Matches when `MustCutAfterAsk` is on. See C-1. |

### 4.2 Differences

| ID | Status | Area | Colleague's explanation | Current implementation | Difference / gameplay impact | Required change |
|---|---|---|---|---|---|---|
| M-1 | **Missing** | Stage 2 overcall | After the 8-card deal, each player gets one chance to bid 22–28 to outbid the Stage 1 winner | No second stage. `Round` ends bidding once and goes to trump. | Players cannot react to their full hand. This is a signature mechanic of the game. | New `Stage2Bidding` phase and overcall rules. |
| M-2 | **Missing** | Trump replacement | An overcaller cancels the old hidden trump. The old card returns to its owner's hand, and the new bidder places their own from 8 cards. | Not present | New bidder, new trump, a new card to return | Handle in the state machine and the `TrumpCard` model. |
| M-3 | **Missing** | Thani | Solo slam: partner's cards are out, no trump, win all 8 tricks (+3 / opponents +4) | Not present | A whole contract type is absent. It needs 3-player tricks and a no-trump trick resolution. | New contract kind, partner-out play, scoring. |
| M-4 | **Missing** | Invalid deals | Redeal with the same dealer on: four Jacks in one hand, a hand with 0 points, all 8 trumps in the bidding team | None | Degenerate hands are played out. | New `DealValidator`, a `Redeal(reason)` outcome, and a banner. |
| M-5 | **Missing** | Multi-bid setting | A toggle to allow multiple bids per stage | Setting absent. `bidIndex` runs 0–3 once. | The option the colleague asked for is missing. | New `RuleSet` flag and bidding loop. |
| M-6 | **Missing** | 13/14 warnings | First warning at 13, second at 14 | No match score on the table and no warning logic | Match-point awareness is absent. | Match-state events and a HUD element. Exact semantics are in Q14. |
| M-7 | **Missing** | Bidder lead restriction | The bidder cannot lead the hidden trump suit unless they hold no other suit | `Round.cs:266` lets the lead be any card. Only the bot avoids it, by convention (`Bots.cs:134`). | The human bidder can lead trump freely, which is illegal in the described game. | Add the rule to `GetLegalMoves`. |
| M-8 | **Missing** | Jack-discard prohibition | No Jack may be discarded unless the rest of the hand is all trump | None | Jacks are the most valuable cards (3 points). This changes discard strategy a lot. | Add to `GetLegalMoves`. The scope is unclear (Q7). |
| D-1 | **Different** | Hidden trump representation | A **card** is put face down. It leaves the bidder's hand and returns on reveal. | `TrySetTrump` takes a **suit**. All 8 cards stay in the bidder's hand. | The bidder can play the card that is "face down". The 7-card hand, the hand-count display, and "the bidder can't play the hidden card" are all absent. The bidder also never has to give a card up. | Replace the suit with `TrumpCard` (a card removed from the hand). Return it on reveal. Update views. |
| D-2 | **Different** | Void in the led suit, trump hidden | The player **may either discard any card or ask for the reveal** | `Round.cs:272` returns **no legal cards** and `NeedsTrumpAsk = true`. The player is forced to ask. | In our game trump is exposed at the first void, so Phase 1 is very short and discarding is not possible. This changes strategy and bot behaviour a lot. | Offer both choices. Discards are limited by the Jack rule. |
| D-3 | **Different** | The bidder void in the led suit | The bidder may discard any card, even trump, without revealing (SRD: "cannot ask to reveal", unclear) | Also forced to "ask" (`Round.cs:282-291`, `Bots.cs:80`). The bidder reveals their own trump. | The bidder can never keep trump hidden when void. | See Q6. |
| D-4 | **Different** | Scoring | Tiered +1/+2/+3/+3, with failures giving **points to the opponents** (+2/+3/+3/+4). Scores never go negative. | `GamePointDelta` is `+1 / −1`, applied to the bidding team (`Round.cs:80`, `Match.cs:20`). | Wrong magnitudes. A failed bid should reward the opposing team, not penalise the bidder. | New contract tier model, with `Match.Apply` crediting the winning team. |
| D-5 | **Different** | Match target | First to **15** | `GameTo` is 6 or 10 (`RuleSet.cs:26`, `Sheets.cs:510`). The match also ends when the opponent hits `−GameTo` (`Match.cs:27`). | Matches are much shorter than intended. The −target ending does not exist in the colleague's rules. | Default 15. Remove the −N ending. |
| D-6 | **Different** | Forced first bid | The player at the dealer's right "by default must call minimum 14 or above" | The forced bidder is the **dealer** (last to bid) and only when all others passed (`Round.cs:199`). | The wrong seat is forced. Under the colleague's rule a Stage 1 all-pass cannot occur. | Re-attach the rule to the first bidder. See Q2. |
| D-7 | **Different** | Redeal dealer | Same dealer deals again | The dealer advances after every round, including the all-pass redeal (`GameController.cs:124, 169-175`). | Dealer order drifts after a redeal. | Keep the dealer on a redeal. |
| D-8 | **Different** | Deal sequence | Deal 4, bid, trump card, deal 4 more, validate, Stage 2 | Eight cards are pre-dealt. The UI shows four, then all eight after trump selection. | The data model is a fair simulation but has no "second deal" event. Stage 2 bidding must show the full hand before any overcall. | Introduce explicit second-deal and "deal complete" steps. |
| D-9 | **Unconfirmed** | Pair (K+Q of trump) | Not mentioned anywhere in either document | Implemented, default **on**, with its own button (`Round.cs:343-358`, `RuleSet.cs:24`) | It changes the contract target by ±4. It could conflict with the colleague's scoring. | Do not remove it on assumption. Ask (Q15). Meanwhile default it off. |
| D-10 | **Unconfirmed** | Trick in which trump is revealed | Trump cards played before the reveal have "no special power" | `Trick.Winner` evaluates at resolution, so earlier trump-suit discards in the same trick count as cuts | A player who discarded a trump-suit card before someone asked could suddenly win the trick. | See Q9. |
| D-11 | **Unconfirmed** | Void players after the reveal | Only the asker is bound to cut | After the reveal, every other void player may play any card (`Round.cs:279`) | Consistent with the text, but the text is silent for later tricks. | See Q10. |
| D-12 | **Different** | Bot opening bid cap and trump choice | Opening bids may run to 28 | Bot never bids above 22 (`Bots.cs:117`) and chooses a suit | Not a rule bug, but bots cannot play the described game. | Rework the bot (section 7, module 7). |
| C-1 | **Config** | Must cut after asking | A rule, not an option | `MustCutAfterAsk` setting. "Relaxed" turns it off. | The colleague treats it as mandatory. Keep the setting but default it on, and decide whether "Relaxed" survives. | Confirm presets (Q16). |
| C-2 | **Config** | Minimum bid | 14 | 14/15/16 selectable | Fine as a variation. Default is correct. | Keep. |
| C-3 | **Config** | All pass | Not possible with a forced first bidder | `AllPass` setting (Dealer bids / Redeal) | The setting becomes meaningless if D-6 is fixed. | Retire it or repurpose it. See Q2. |
| C-4 | **Config** | Multi-bid / overcall tiers | A setting is explicitly requested (multi-bid). SRD adds a flat vs tiered Stage 2 setting. | None | | Add both. Tiered is SRD-only (Q4). |

### 4.3 Findings I considered and rejected

- *"Bots do not hide trump from the player."* The bot only knows the trump if it chose it or it is revealed (`Bots.cs:130`). No mismatch.
- *"Dealing direction."* Doc A says anticlockwise, and the code follows play order. No mismatch.
- *"Total points are not 28."* They sum to 28 (`RoundTests.cs:325`). This only changes under Thani (partner cards out), which is new.

---

## 5. Ambiguities and questions (Phase 4)

### 5.1 Confirmed, inferred and unresolved

| Class | Items |
|---|---|
| **Confirmed (Doc A states it)** | Deck, points, rank order; 4 players in fixed partnerships; anticlockwise; first bidder and first leader at the dealer's right; Stage 1 minimum 14 with no ceiling; each bid must beat the last; trump comes from a card placed face down from the first four; second deal of 4; overcall 22–28; trump returns to the original bidder on overcall; Thani as described; ask or discard when void; asker must cut; reveal returns the card to the bidder's hand; trump power after the reveal; scoring tiers; target 15; warnings at 13/14; the three redeal conditions; same-dealer redeal. |
| **Inferred (stated only by Doc B, or implied)** | Dealer rotates anticlockwise after each round; redeal timing; Stage 2 tiered setting; the bidder having 7 cards in hand; the Jack rule applying in all phases; the 20–28 range for the high call; Stage 1 high call also applies to a standing Stage 1 bid of 22+. |
| **Unresolved** | Everything in the question list below. |

### 5.2 Questions for the colleague

Questions are grouped by whether they **block the design**. The labels are P1 (blocks the engine design), P2 (changes behaviour but not structure) and P3 (polish).

#### P1: please answer first

**Q1. The trump card on trick 8, and what counts as its points (P1).**
- *Statements:* Doc A: the bidder puts one card face down before the second deal. Doc B FR-STG2-01: the bidder has 7 cards in hand plus 1 face down. Doc B FR-PH2-02: if trump is never asked for, the face-down card "still belongs to the bidder's hand/tricks as applicable".
- *Problem:* A bidder with 7 cards in hand cannot play 8 tricks. Something must happen to the face-down card before trick 8 if nobody ever asks.
- *Possible readings:*
  - (a) The card is automatically revealed and returned when the bidder has only one card left, or when it is their turn on trick 8.
  - (b) The bidder plays the face-down card last as their final card.
  - (c) The trump is automatically revealed after N tricks.
- *Impact:* This decides whether the trump can be revealed by the bidder, whether the hidden card's points can ever be "lost", and how the last trick works.
- *Ask:* "If nobody ever asks for trump, what does the bidder play on the 8th trick? Does the face-down card come back at some point? Does it count as part of the bidder's team points?"

**Q2. The forced first bid (P1).**
- *Statement:* "Dealer's right person by default must call minimum 14 or above." Doc B: "he cannot pass."
- *Unclear:* Does "by default" mean this is a setting? If the first bidder must bid, then nobody can all-pass. Is that the intent, or should an all-pass redeal remain as an option? Does the first bidder still get to raise their own bid later in multi-bid mode?
- *Impact:* This decides whether `AllPassRule` is deleted, and how the bot is forced to bid.
- *Ask:* "Is the first bidder always forced to bid at least 14? Is it an option, and what happens if it is off and everyone passes?"

**Q3. Who can overcall in Stage 2 and in what order (P1).**
- *Statement:* "players get one anti-clockwise chance to outbid the Stage 1 winner, starting at 22 (up to 28)."
- *Unclear:*
  - Who speaks first (dealer's right again, or the seat after the Stage 1 winner)?
  - Can the Stage 1 winner or their partner overcall?
  - If the Stage 1 bid was 24, must an overcall be at least 25, or is 22 always enough?
  - May several players overcall in turn, each higher than the last?
- *Impact:* This decides the whole Stage 2 loop and what the bidding UI offers.
- *Ask:* The four points above.

**Q4. Scoring for a Stage 2 overcall (P1).**
- *Statements:* Doc A table says "22 – 27: +2 / +3". Doc B says 22–28 and adds a flat vs tiered setting (+3 for 25–28).
- *Unclear:* What does an overcall of **28** score? Is the tiered option something you want, or an invention of the SRD writer?
- *Ask:* "What do bids of 28 score, and is there a tier above 24 at all?"

**Q5. Thani rules in detail (P1).**
- *Statement:* "Any player who did not make a bid in Stage 2 may declare Thani after the second distribution."
- *Unclear:*
  - Does "did not make a bid" include players who passed in Stage 2? The Stage 1 bidder? Their partner?
  - Does Thani outrank an overcall? If two players declare Thani, who wins?
  - Who leads the first trick if the player to the dealer's right is the Thani caller's partner, who is now out?
  - Do tricks have three cards, in the same order? Does follow-suit still apply? Does the Jack-discard rule apply with no trump?
  - Can a player declare Thani in Stage 1?
- *Impact:* This is a new contract type touching play order, trick size and the invalid-deal checks.
- *Ask:* The points above.

**Q6. The bidder when void in the led suit (P1).**
- *Statements:* Doc A: "While the trump is not open, even the bidder can also discard any trump." Doc B FR-PH1-03: the bidder cannot ask to reveal trump when void, "or if they choose to reveal, they must follow the same play mandate."
- *Unclear:* Can the bidder voluntarily reveal their own trump when void? If so, must they then cut like any asker?
- *Ask:* "When the bidder is void in the led suit and trump is hidden, what are their choices?"

**Q7. Scope and wording of the Jack-discard rule (P1).**
- *Statement:* "No one can discard J or Jack unless remaining all are trump in the hand."
- *Unclear:*
  - "J or Jack" repeats itself. Is something else meant, such as "J or 9"?
  - Does it apply only in Phase 1 (where Doc A places it) or also after the reveal (as Doc B reads it)?
  - Non-bidders do not know the trump suit while it is hidden. How can they, or the app, evaluate "all remaining are trump"? A permitted discard would also leak the trump suit. Is the intent that this exception applies only to the bidder?
  - If a player is void and holds only Jacks, what must they do?
- *Ask:* The four points above, with a worked example for the last one.

**Q8. Bidder leading trump while hidden (P1).**
- *Statements:* Doc A and FR-PH1-02: the bidder cannot lead the hidden trump suit unless they hold no other suit. FR-PLAY-01: "Bidder can lead the trick with trump unless its opened."
- *Ask:* "Please confirm the bidder **cannot** lead trump while it is hidden. Does this apply on every lead, or only the first trick?"

**Q9. The trick in which trump is revealed (P1).**
- *Statement:* "While the trump card is face down, trump cards have no special power." After the reveal, trump beats other suits.
- *Scenario:* Player 1 leads hearts. Player 2 is void and discards a club (clubs is the hidden trump). Player 3 is void and asks. Player 4 follows.
- *Possible readings:* (a) Only trump cards played **after** the reveal count in that trick. (b) All trump-suit cards in the trick count, including the earlier discard. Our code does (b).
- *Ask:* Which one is right?

**Q11. Invalid-deal redeal: automatic or by choice, and exact timing (P1).**
- *Statement:* "A round is cancelled and redealt by the same dealer if…" (three conditions).
- *Unclear:*
  - Is the redeal automatic, or does the player with the bad hand choose to call it?
  - Is it checked after the 8-card deal (after Stage 1 bidding has already happened) or at some other moment? Doc B says after the 8th card for conditions 1 and 2 and after the trump is final for condition 3.
  - For "bidding team holds all 8 trump cards": does the hidden card count, and is it checked again after an overcall?
  - Does anything apply to a Thani deal?
- *Ask:* The points above.

#### P2: changes behaviour

**Q10. Void players after the reveal.** After the reveal, are other void players free to discard, or must every void player cut? Does the asker's obligation to cut end after that one trick? (Our code: the asker's obligation applies to that trick only. Others are free.)

**Q13. Score boundaries.**
- Does a Stage 1 bid of 21–28 count as a "high call" (+2 / +3)?
- Please confirm failed bids never take points away from the bidding team. They only give points to the opponents.
- If both teams could pass 15 in one round (not possible with one winner per round), is the first to reach 15 the winner?

**Q16. Rule options.** Which presets should exist? Today we ship "Standard" and "Relaxed" (the latter turns off must-cut and the Pair rule and raises the minimum bid to 15). Should Relaxed remain? Should "Must cut" remain a toggle?

**Q17. Multi-bid mode.**
- Statement (Doc B): "continue raising anti-clockwise until three consecutive passes occur."
- Unclear: Once a player passes, may they come back in later in the same stage? Does the forced first bid still apply? Does multi-bid apply to Stage 2 too?

#### P3: polish

**Q12. Dealer rotation.** Rotation is stated only in Doc B. Who deals the first round, and does the deal pass to the right every round?

**Q14. The 13/14 warnings.** Is this a UI announcement only, or does it carry a rule (for example, an honour-system call that must be made)?

**Q15. The Pair rule.** Our app lets a team declare K+Q of trump to move the target by 4. Is this part of the Kerala game? If not, it should be removed rather than hidden.

---

## 6. Test impact (what will break)

`Assets/_Game28/Tests/EditMode/RoundTests.cs` and `TestDeals.cs` encode the current rules, so they must be rewritten alongside the engine:

- `VoidPlayerMustAskForTheHiddenTrumpBeforePlaying`, `PlayerHoldingTheLeadSuitMustFollow…`, `TrumpCutWinsTheTrick…` assume forced asking (D-2).
- `TrumpMustBeASuitFromTheBiddersFirstFour` and `HandsShowOnlyTheFirstFour…` assume suit-only trump and four-card bidding (D-1, M-1).
- `MadeBidScoresPlusOne…`, `MatchEndsWhen…` assume ±1 and the −target ending (D-4, D-5).
- `Pair…` tests depend on Q15.
- `SimulationTests` asserts that 28 points are captured and all hands end empty. Neither holds under Thani, and the hidden-card handling changes the end state.
- `TestDeals.StartedRound` assumes one bidding stage. It needs a Stage 2 pass-through helper.

---

## 7. Implementation roadmap (Phase 5)

### Principles

- Keep all rules in `Game28.Core` (the existing design intent in `GameController.cs:11-13`). The UI only renders `Round` state.
- Model the **physical card** (face-down trump) and the **contract** explicitly, so Stage 2, Thani and scoring tiers all fall out of one structure.
- Keep every doubtful rule behind a `RuleSet` flag until the colleague confirms, so a wrong guess is a one-line change.

### Module 1 – Rules and configuration  *(unblocked, start here)*

Files: `RuleSet.cs`, `Sheets.cs` (`PresetStore`, `HouseRulesSheet`).

- New fields: `GameTo = 15`, `MultiBid`, `FirstBidderMustBid`, `Stage2Scoring { Flat, Tiered }`, `ThaniEnabled`, `WarnAt13/14` (or constants), `PairEnabled` (default off until Q15).
- Remove or repurpose `AllPass` (C-3). Extend `SameAs`.
- Add a settings version number. Old `PlayerPrefs` presets (`g28.rules`, `g28.presets`) will carry `GameTo = 6`, so they need migrating rather than silently winning over the new default.
- Add a built-in preset named for the colleague's house rules (a working name such as "Kerala") as the default.
- Update the "How 28 works" text (`Sheets.cs:421-430`).

### Module 2 – Deck, dealing and invalid deals

Files: `Cards.cs`, `Round.cs`, `GameController.cs`.

- Split the deal into **stage 1 (4 cards)** and **stage 2 (4 cards)** steps in the `Round` API. This is cosmetic for the data (all cards can stay pre-dealt) but required for the flow.
- Add `DealValidator` with the three checks (all four Jacks, zero card points, bidding team holds all 8 trump cards).
- Add `RoundPhase.Redeal` with a **reason** (`FourJacks`, `ZeroPoints`, `AllTrumpsInTeam`) and a banner.
- Fix D-7: a redeal keeps the same dealer. Also stop `GameController.PlayOneRound` from advancing the dealer on a redeal.
- Depends on Q11 (automatic vs optional, timing).

### Module 3 – Bidding, trump card, Stage 2 and Thani  *(largest change)*

Files: `Round.cs` (state machine), `RuleSet.cs`, `Bots.cs`.

- New phases: `Stage1Bidding → TrumpCard → SecondDeal → DealCheck → Stage2Bidding → [TrumpCard again on overcall] → TrumpCheck → Playing → Finished`.
- A `Contract` value: kind (`Low`, `High`, `Overcall`, `Thani`), bid, bidder seat. Scoring reads this.
- Replace `TrySetTrump(Suit)` with `TryPlaceTrumpCard(seat, Card)`. The card is **removed from the hand** and held in `TrumpCard`. Stage 1 may only pick from the first four. An overcaller picks from all eight (M-2).
- Overcall: min 22, max 28, strictly above the current high bid (final rule per Q3). The old card returns to its owner's hand.
- Thani: partner's hand is marked out of play, `Trump = none`, tricks have three cards, and the caller needs all 8 (Q5).
- Multi-bid mode: loop until three consecutive passes (Q17).
- Forced first bid (Q2).
- Blocked on Q1, Q2, Q3, Q5, Q17. The physical-card change itself (D-1) can start once Q1 is answered.

### Module 4 – Turn order, tricks and legality

Files: `Round.cs` (`GetLegalMoves`, `TryAskTrump`, `TryPlay`, `Trick.Winner`).

- Add the **ask-or-discard** choice for a void player with trump hidden (D-2). `LegalMoves` becomes "cards you may discard" plus "may ask".
- Add the **bidder lead restriction** (M-7) and the **Jack-discard prohibition** (M-8).
- The bidder's hand is 7 cards while the trump card is face down. Define what happens on trick 8 (Q1).
- Reveal: the face-down card returns to the bidder's hand and the asker must cut (existing logic, adapted).
- Settle the same-trick reveal semantics (Q9) in `Trick.Winner`, probably by recording which cards were played before the reveal.
- Thani trick resolution: 3-card tricks, no trump.
- Blocked on Q1, Q6–Q10.

### Module 5 – Scoring, match completion and warnings

Files: `Round.cs` (`RoundResult`), `Match.cs`, `GameController.ShowResult`, `TableView`.

- Replace `GamePointDelta` with a contract-based award, `(winningTeam, points)`. Use the tier table: low 1/2, high 2/3, overcall 2/3 (tiered option per Q4), Thani 3/4.
- `Match.Apply` credits the **winning** team. Remove negative scores and the −target ending (D-4, D-5).
- Target 15. Raise warning events at 13 and 14 (M-6).
- Add a persistent match-score display on the table (today it appears only on the result sheet) and update the result sheet lines, which currently say "+1 / −1" (`GameController.cs:482`).
- Unblocked for the tiers in Doc A. Needs Q4 (28) and Q13.

### Module 6 – UI and controller flow

Files: `GameController.cs`, `Sheets.cs` (`BidSheet`), `TableView.cs`, `SeatView.cs`, `HandView.cs`.

- Bidding sheet: Stage 1 range (≥14 up to 28) and Stage 2 range (22–28 above the current bid), with Pass and Thani buttons when eligible. Multi-bid support.
- Trump step: choose a **card**, not a suit button. Show a face-down card slot near the bidder.
- Second-deal animation, a redeal banner, a bidder 7-card hand, the "ask or discard" prompt, dimmed illegal Jacks, and Thani partner cards face down.
- Show the 13/14 warning badges.

### Module 7 – Bots

File: `Bots.cs`.

- Stage 1 bidding on four cards (up to 28, no cap at 22). Overcall and Thani evaluation on eight cards.
- Which card to hide as trump. When to discard and when to ask. Obey the Jack rule and the bidder-lead restriction.
- `BotDriver.Act` must cover the new phases. It currently handles only bid, trump and play.

### Module 8 – Tests and verification

- Rewrite the affected tests (section 6). Add unit tests per rule: each invalid-deal condition, overcall and trump replacement, Thani win and loss, ask-or-discard, Jack rule, bidder lead rule, scoring table (including 28), match end at 15, warnings.
- Extend `SimulationTests` to run Stage 2 and Thani with bots and assert no illegal move and a consistent score total.

### Suggested order

| Step | Work | Needs answers first |
|---|---|---|
| 0 | Send the P1 questions to the colleague | — |
| 1 | Module 1 (settings, migration) and Module 5 for the Doc A tiers and the 15 target | Q13 |
| 2 | Module 2 (invalid deals, same-dealer redeal) | Q11 |
| 3 | Module 3/4: physical trump card, ask-or-discard, bidder lead, Jack rule | Q1, Q6–Q9 |
| 4 | Module 3: Stage 2 overcall and trump replacement | Q3, Q4 |
| 5 | Module 3: Thani | Q5 |
| 6 | Modules 6 and 7 (UI, bots) alongside the above | — |
| 7 | Module 8 throughout | — |

### Risks

- **Largest risk:** Q1. If the answer changes the 7-card model, Modules 3 and 4 change shape. Ask it before coding the trump card.
- **Information leaks:** the Jack-discard exception (Q7) can reveal the trump suit through what the app permits. This matters more if the game later moves to a server.
- **Saved settings:** old presets will override new defaults unless migrated.
- **Scope of tests:** most existing tests encode the old rules and will need rewriting.
