# Computer levels (Beginner / Intermediate / Expert)

Code: `Core/BotSkill.cs` (`BotLevel`, `BotProfile`), `Core/Bots.cs` (`SimpleBot`), `Core/CardMemory.cs`, `Core/BidStrategy.cs`, `Game/Difficulty.cs`, `Game/Session/TableSession.cs`.
Every level follows the same rules (all moves go through `Round`/`BotDriver`) and sees only what a person sees: its own cards, the bids and the cards already played.
`BotSkillTests` proves this: the lead and the bid do not change when the cards the bot cannot see (including the hidden trump) are reshuffled.

## What differs
| | Beginner | Intermediate | Expert |
|---|---|---|---|
| Stage 1 bid | Points style: lowest bid when it holds 2 Jacks, or a Jack and 4+ points; never over its partner, never above 16 | Fitted model (`BidStrategy`), reads bids and passes | Same model |
| Stage 2 | Overcall only with 14+ points, Thani only with 8 sure tricks | Overcall 11+ points and a long headed suit, Thani with 7 sure tricks (no dice) | Same |
| Card play | Open trick and own hand only | + remembers played cards: leads a card only when nothing higher of its suit is left, gives points only to a partner who cannot be beaten | + notices who is out of a suit, leads master trumps, avoids suits an opponent could trump |
| Ask for trump | Chance-based | When an opponent wins a trick worth 1+ point | Same |

The computer **partner of a person plays at least Intermediate**; opponents play the chosen level. The dealer rotates every deal from a random start.

## Measured (duplicate deals, teams swapped, Single Round / Multi Round)
- Intermediate beats Beginner: 57.6% / 54.7% of rounds (net +0.15 / +0.10 game points per round).
- Expert beats Beginner: 58.1% / 55.3%. **Expert beats Intermediate only 50.5% / 50.5%**: card-play inference and table reading are worth about half a point of win rate in this simulation. A real step up needs lookahead (sampling the unseen cards consistent with what the bot has seen, then playing the deal out), which is not built.
- Remembering played cards alone is worth about +4.7% over open-trick play; asking for the trump matters a lot (never asking: 40%).
- Old random bot vs the new bidding: contracts made 29.7% vs 65-77%.
- Fixed dealer cost the human side 4 points (46% Single); with rotation equal levels are exactly 50%.
- A Beginner seat with an Intermediate partner against two Beginners wins 53.8% / 52.1%; against two Intermediates 47.8% / 49.7%.

## Level suggestion
`Difficulty.Record` keeps the last 8 results per level; the Play sheet suggests (never forces) a level up after 4 wins in the last 5, and down after 5 losses in the last 6. The level never changes during a game.

## Not built yet
Post-game review panel (bid estimate from the first four cards, tricks and points, partner contribution), Settings-sheet difficulty row (the choice is on the Play sheet), Monte Carlo play for a stronger Expert, per-seat levels.
