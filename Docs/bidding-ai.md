# Computer bidding (Stage 1)

Code: `Assets/_Game28/Scripts/Core/BidStrategy.cs` (`BidStrategy`, `BidTuning`). `SimpleBot.ChooseBid` delegates to it, so every computer seat uses it.
The bid history it reads is `Round.BidLog` (`BidEntry`: seat, amount, level when acting, forced opener, free pass).

## What the old bot did
Opener's forced bid aside, it bid at random on 2 to 3 card points (55%), always at 4+, and over its own partner's 14 to 19 it jumped to 20+ on almost any hand.
It looked only at the point total of its four cards, ignored the bid level, the partner, and everybody's bids. In simulation its contracts were made 29.7% of the time
(break-even is about 67% in Multi Round), and 58 of every 100 rounds saw a partner raise; in about two thirds of those the raise lost a contract the partner's bid would have made.

## Rules the strategy lives with
- Stage 1 is bid on the **first four cards only**. Nobody, human or computer, sees the other four until after the bid, so a "full hand" estimate is only possible in Stage 2 (`ChooseOvercall`, unchanged).
- Opener (dealer + 1) cannot pass; partner of the high bidder may only pass or jump to 20+ (and only pass over 20+). `BotDriver` still guards legality.

## How a decision is made
1. **Hand value** from the four cards, fitted by regression on 590k simulated deals (card play by `SimpleBot`):
   Jack about +2.1 team points; Nine about 0 alone (+0.9 as trump); Ace +0.19; Ten +0.10; each trump card +0.83. The bidder's own trump is the suit `SimpleBot.BestSuit` would lay down.
   Other seats' hands count by what they are worth in any suit (their trump is unknown).
2. **Table reading**: unseen hands start from what is left in the pack (a Jack I hold is not theirs). A bid raises a seat's estimate by about 2.15 points (more per step above the minimum),
   a free pass lowers it by about 0.3. Forced bids say nothing. Values come from measured self-play.
3. **Team points** are modelled as a bell curve (mean from the four hands, sd 4.8). Checked against simulation, the predicted chance of making 14/16/18/20/22 matched the realised frequency to within a few points.
4. **Decision**: bid the lowest legal bid when its chance is within `Leniency` (0.07) of break-even for the real scoring (about 2 in 3 for 14-19, 3 in 5 for 20+; 1 in 2 in Single Round).
   Over its own partner it must clear passing by `PartnerEdge` (0.15 game points). A bidding seat stretches above the minimum only to a bid it expects to make 75% of the time (rare).
5. Deterministic: no dice, same situation, same answer.

## Why Leniency is a dial, not zero
Played purely for expected game points the bot hardly ever bids in Multi Round (a missed bid costs more than a made one earns), which is correct play but removes the auction.
Leniency 0.07 is the point where bidding is lively (about 10% of free turns) while still beating the old bot by a wide margin. Raise it for bolder computers, set it negative for a strict one.

## Reproducing the numbers
The simulator is outside the game project (it compiles `Scripts/Core/*.cs` in a console app). Commands used: `calib`, `fit`, `check`, `means`, `tourney <deals> <seed> <armA> <armB> [single|multi] [A-partner] [B-partner] [detail|signals]`
with arms `legacy` or `new:Field=value,...`. If the rules or the card-play bot change, refit `BidTuning` the same way.

## Limits
- Only Stage 1 bidding changed. Stage 2 overcall/Thani, trump choice (`BestSuit`) and card play are as before; results are bot-versus-bot.
- Signals assume opponents bid like this bot. A human who bids on nothing will be read as strong.
- The bell curve is slightly narrow at the top (skew 0.15); estimates above 22 are optimistic.


## Single call (2026-12-09)
Bidding is now one turn per player per stage (the house rule), replacing the looping auction. The turn order is the normal order from the dealer's right, with one exception: a seat whose own partner holds the highest bid when its turn comes waits until the seats after it have acted (once). If an opponent outbids the partner, the seat then answers freely; if not, it may only pass or jump to 20+ (Stage 1) or pass or call Thani (Stage 2). Rule code: `Round.AdvanceBidding`/`SettleBidTurn`, `Round.SettleOvercallTurn`.
Re-simulated under single call with no retuning of `BidTuning`: the measured signal shifts still match the fitted ones (bid +2.2 vs 2.15, pass -0.3 vs 0.3); Intermediate beats Beginner 54.9% (Single) and 50.3% of rounds with +0.17 net points (Multi); Expert vs Intermediate is 50.0%; equal levels 50% with the dealer rotated.


## Stage 2 one turn each, winner included (2026-12-10)
Built from the reviewed rules page (`Docs/bidding-rules-review.html`). Stage 2 now runs in the Stage 1 order with all four seats, the Stage 1 winner too, and the Stage 1 bid no longer limits anyone: only the highest Stage 2 overcall holds a partner back. A seat whose partner holds the top overcall waits until the others have answered (once); if its partner still holds then, it has no turn, and no Single Hand call either. Code: `Round.OpenOvercall`, `SettleOvercallTurn`, `PartnerHoldsOvercall`, `IsPartnerLocked`. Re-simulated: levels keep their order (Intermediate over Beginner 53.7% Single, Expert about equal), and contracts lost to an overcall rose from 1.6 to 5.3 per 100 rounds because more seats may now overcall.


## Stage 2 partner turn and Single Hand eligibility (2026-12-14)
Changed after the rules author's review. A player whose partner holds the top overcall still waits once, but no longer loses the turn: at the end the turn is theirs and they may only pass or call Single Hand (never bid higher). Single Hand may be called on a Stage 2 turn by a player who made no bid, by the Stage 1 winner, and by the partner of the top overcall holder. Code: `Round.SettleOvercallTurn`, `Round.CanCallThani`. Tests in `Stage2Tests.cs`; 166 Unity tests pass.

## Pair rule removed (2026-12-14)
The K+Q-of-trump pair declaration was never part of the house rules and is now gone from the code (rules, round, session, UI chip, tests). The Ask chip is the only chip left in the turn pill.

## Intermediate game plan: card play (2026-12-14)
New `Core/PlayPlan.cs`, used by Intermediate (`PlayStyle.Plan`) and Expert (`PlayStyle.Inference`, which also uses who has shown a void). The old Intermediate play is still available as `PlayStyle.Memory` for comparisons.
- **Leading:** the bidder with the trump shown and the top trump leads it (draws the opponents' trumps); otherwise cards nothing left can beat (highest points first; at Expert level not in a suit an opponent could cut), otherwise the cheapest card; a player who knows the trump keeps it back.
- **Following and discarding:** each legal card is scored = points on the trick if the team takes it, minus points handed over if not, minus what the card is worth later. "Takes it" is a probability from the unseen cards (and voids at Expert level), including the chance of being cut. Points go onto a partner's safe trick; the cheapest card goes on a lost trick; short suits are shed first.
- **Asking for trump:** scored the same way against the best discard (the bidder knows its trump, others assume about two chances in three).
- Tried and dropped: scoring low leads (worse than "cheapest card"), partner-suit and short-suit leads, trump-suit weights (no effect), leading trump freely (clearly worse).
- Simulation (30000 deals x2, teams swapped, same bidding): new Intermediate scores 52.3% of Single Round games against the old Intermediate play (52.5% Multi) and 55.5% against Beginner (was 53.7%). Expert with voids is level with the new Intermediate (50.2%): the Expert gain has to come from the simulation phase.
- Tests: hidden information (a follower's play and asking do not change when the unseen cards or the hidden trump change), two behaviour tests, and "the plan beats the old play" (> 50.5%).

## Expert card play: search over imagined deals (2026-12-14)
New `Core/PlaySearch.cs` (`PlayStyle.Search`, used by Expert). Before each play (and each "ask for trump" decision) the bot:
1. Imagines `SearchSamples` (120) ways the unseen cards could be dealt. Only what a player at the table can know is used: its own hand, the cards played, the seats that have shown a void, how many cards each hand holds. When the trump is hidden and it is not the bidder, the trump suit is imagined too (not a suit the bidder was seen to lack, nor one it led while the trump was hidden), together with the face-down card.
2. For each candidate move (every legal card, plus asking for the trump) plays the round out in each imagined deal with a quick policy (`SimState` is a bit-mask copy of the Round rules). The last 3 tricks are solved exactly (alpha-beta).
3. Takes the move with the best average result for its team (made or missed contract, scaled by the game points in Multi Round).
Cost: about 1.5 ms per decision at 64 samples on this PC single-threaded, capped at 250 ms. Solving 4 or more tricks exactly was far slower and no better.
Simulation (same bidding, teams swapped): Expert 56.3% vs Intermediate (Single), 55.7% (Multi), 61.2% vs Beginner. More samples help a little (24: 53.4%, 64: 55.0%, 160: 55.9%); a smarter rollout policy added about half a point. Not tried yet: Expert bidding/Stage 2/Single Hand by simulation, weighting the imagined trump suit, using the bidding to weight the imagined hands.
Tests: the hidden-information tests run Expert too; `ExpertSearchBeatsTheGamePlan` (55.6% over 786 games).
