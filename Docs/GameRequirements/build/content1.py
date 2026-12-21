from dsl import *

# =============================================================== 1 INTRODUCTION
h1("Introduction")
h2("What is LELAM 28?")
p("LELAM 28 (also called Kerala 28, or simply \"28\") is a card game for four players. The players form two teams of two. "
  "Over a round, the teams compete for 28 points that are hidden in the cards. One player bids how many of the 28 points their team can win, "
  "secretly chooses a trump suit, and then the four players play eight \"tricks\". If the bidding team wins at least the points it promised, it wins the round. "
  "If it falls short, the other team wins the round.")
p("This product is a mobile game for Android (built with Unity). It is shown in the store as **Bid Royale 28**, and its start screen reads **LELAM**. "
  "A player can play against three computer players, or play with friends on the same Wi-Fi or over the internet.")
h2("Objective of the game")
ul("**In a round:** your team wants to collect enough of the 28 card points. The team that made the highest bid must reach its bid. The other team tries to stop it.",
   "**In a match (Multi Round):** teams collect \"game points\" from each round. The first team to reach **15 game points** wins the match.",
   "**In a Single Round game:** the game is one deal only. It ends in a win or a loss, with no game points.")
h2("Purpose and scope of this document")
p("This document explains the game and the application so that someone who has never played 28 can understand it. It covers the rules as they are built into the app, every main screen, "
  "the scoring, the extra features, and the points that are still waiting for a decision. It is written for management and other stakeholders.")
h2("Sources used")
p("Nothing in this document was invented. Each statement comes from one of these sources:")
table(["Source", "What it gave us"],
      [["The application's source code (rules engine and screens)", "The exact behaviour of bidding, trump, play, scoring, modes and screens. When the code and a written rule differ, the code is described and the difference is listed in Section 10."],
       ["The colleague's written house rules (\"28 Card Game – Custom House Rules\") and the related Software Requirements Document", "The rule set the game is based on. Summarised and compared with the app in the project file Docs/28-rules-gap-analysis.md. The original files were not re-read for this document."],
       ["Project notes in the Docs folder", "Rule decisions and review sheets: rules-check-for-colleague.md, jack-discard-cases.md, bidding-rules-review.html, single-round-rules-baseline.html, difficulty.md, online-multiplayer-plan.md, the monetization and Firebase plans."],
       ["Screenshots", "Taken from the real game running on an Android phone (1080 x 2340 pixels), plus a few taken in the Unity editor at the same size where noted. See Appendix A."]],
      widths=[0.34, 0.66])
note("The Docs/28-rules-gap-analysis.md file was written before most rules were built. It lists many items as \"missing\" that the app now has. "
     "This document describes the app as it is today.", "warn", "Older analysis")
h2("How to read the status labels")
table(["Label", "Meaning"],
      [["Implemented", "Built into the app and covered by the project's automated tests and/or seen working on a phone while writing this document."],
       ["To confirm", "Built, but based on a decision where the written rules were silent or unclear. It needs confirmation from the rule owner."],
       ["Planned", "Not built yet, or built but not released."]],
      widths=[0.22, 0.78], status_col=0)

# =============================================================== 2 GAME OVERVIEW
h1("Game Overview")
h2("Players and teams")
p("There are always **four players** at the table, in **two teams of two**. Team mates (\"partners\") sit opposite each other. "
  "In the app you always see your own seat at the bottom of the screen, your partner at the top, and the two opponents on your left and right.")
figs(("diagram_seating", "The table. You and your partner are one team. The two opponents are the other team. Play moves anticlockwise: you, then the player on your right, then your partner, then the player on your left."), w=9.2)
p("In a game against the computer, you play one seat and the app plays the other three. In a game with friends, two, three or four seats can be real people and the app fills any empty seats with computer players (see Section 8).")
h2("The cards")
p("The game uses **32 cards**: seven, eight, nine, ten, Jack, Queen, King and Ace in each of the four suits (Spades, Hearts, Diamonds, Clubs). "
  "Only four ranks carry points, and the points add up to 28 in the whole pack.")
table(["Rank (highest to lowest)", "Card", "Points", "Cards in the pack", "Points in the pack"],
      [["1st (highest)", "Jack (J)", "3", "4", "12"],
       ["2nd", "Nine (9)", "2", "4", "8"],
       ["3rd", "Ace (A)", "1", "4", "4"],
       ["4th", "Ten (10)", "1", "4", "4"],
       ["5th", "King (K)", "0", "4", "0"],
       ["6th", "Queen (Q)", "0", "4", "0"],
       ["7th", "Eight (8)", "0", "4", "0"],
       ["8th (lowest)", "Seven (7)", "0", "4", "0"],
       ["**Total**", "", "", "**32**", "**28**"]],
      widths=[0.26, 0.2, 0.14, 0.2, 0.2])
note("The order is unusual: the Nine ranks above the Ace, and the Ten ranks above the King. The app shows the points on every card in a small gold circle, so a new player can see which cards matter.", "tip", "Good to know")
figs(("s18_howto1", "The in-app \"How to play\" page 1 shows the four scoring ranks and the order of the cards (J, 9, A, 10, K, Q, 8, 7)."), w=5.4)
h2("Seating, partners and direction of play")
ul("One team is the player at the bottom and the player at the top. The other team is the two players on the sides.",
   "Everything moves **anticlockwise**: dealing, bidding and playing cards. After you, the next player is the one on your right.",
   "One player is the **dealer** (marked with a small \"D\" badge). The dealer's turn to deal passes one seat after each round. The player to the dealer's right bids first and leads the first trick.")
h2("Terms used in this document")
table(["Term", "Simple meaning"],
      [["Round (or deal)", "One full hand of the game: dealing the cards, bidding, playing eight tricks and counting the points."],
       ["Match", "A series of rounds. In Multi Round the first team to 15 game points wins the match."],
       ["Trick", "One turn around the table where each of the four players plays one card. Eight tricks are played in a round."],
       ["Lead", "To play the first card of a trick. The suit of that card is the **suit led**."],
       ["Follow suit", "To play a card of the same suit as the card that was led. This is compulsory when you have such a card."],
       ["Discard", "To play a card of a different suit when you cannot follow suit."],
       ["Bid", "A promise about how many of the 28 card points your team will win (14 to 28)."],
       ["Bidder / bidding team", "The player with the highest bid, and that player's partner."],
       ["Trump", "A secret suit chosen by the bidder. Once it is shown, a card of the trump suit beats cards of other suits."],
       ["Face-down trump card", "The one card the bidder lays face down to set the trump. Nobody else knows which suit it is until it is shown."],
       ["Ask for trump", "When you cannot follow suit, you may ask for the trump to be shown. The face-down card is turned over and returned to the bidder's hand."],
       ["Cut", "To win a trick by playing a trump card when you cannot follow suit."],
       ["Overcall", "A second, higher bid (22 to 27) made after all eight cards are dealt, to take the bid away from the first bidder."],
       ["Single Hand", "A very bold call: no trump, and you must win all eight tricks. The app's name for the rule written as \"Thani\" in the rule documents."],
       ["Game points", "The points a team collects across rounds. They decide who wins the match. They are not the same as card points."],
       ["Card points", "The 28 points on the cards (Jack 3, Nine 2, Ace 1, Ten 1)."],
       ["Redeal", "A cancelled deal that the same dealer deals again, because the cards are unfair (see Section 4.4)."]],
      widths=[0.24, 0.76])

# =============================================================== 3 SETUP
h1("Game Setup")
h2("Starting a game")
p("From the start screen the player chooses how to play. Playing against the computer takes three taps:")
ol("Tap **Play** in the \"Play with computer\" tile.",
   "On **Choose your game**, pick **Single Round** or **Multi Round**, and a **difficulty level** (Beginner, Intermediate or Expert).",
   "Tap **Start**. The cards are dealt and the first round begins.")
figs(("s01_home", "Start screen. Top: profile (player name), sound and settings buttons. Middle: the LELAM sign. Bottom: Play with computer, Play with friends, How to play and House rules."),
     ("s02_mode", "\"Choose your game\": Single Round or Multi Round, then the difficulty level, then Start."),
     ("s03_mode_multi", "The same sheet with Multi Round selected (first team to 15 game points wins the match)."), w=5.2)
h2("Seating and dealer")
ul("You always sit at the bottom of the screen. In a game against the computer, your partner (top) and the two opponents are computer players.",
   "The first dealer is chosen at random. After each round the deal moves one seat anticlockwise. The dealer carries a \"D\" badge on the table.",
   "If a deal is cancelled (a \"redeal\"), the **same dealer** deals again.",
   "The player to the dealer's right bids first and also leads the first trick.")
h2("How the cards are dealt")
p("The cards are dealt in **two steps** of four cards each. This is an important feature of the game, because the bidding starts when each player has seen only half of their hand.")
table(["Step", "What happens", "Who sees what"],
      [["1. First deal", "The 32 cards are shuffled. Each player gets 4 cards.", "You see only your own four cards. The other seats show card backs."],
       ["2. Bidding and trump", "Stage 1 bidding is played with these four cards. The highest bidder lays one of the four cards face down to set the trump.", "Only the bidder knows the trump suit."],
       ["3. Second deal", "Each player gets the other 4 cards. Everyone now has 8 cards (the bidder has 7 in hand plus the face-down card).", "You see all eight of your own cards."]],
      widths=[0.22, 0.46, 0.32])
figs(("s04_first_four", "The first deal. The player sees four cards and the message \"Marco deals. Look at your first four cards, then bid.\""),
     ("s35_second_deal", "The second deal. The message says \"Your last four cards. Look at all eight, then the overcall round opens.\" The face-down trump card is tagged TRUMP."), w=5.6)
h2("Starting position and default settings")
table(["Item", "Value at the start"],
      [["Game points", "0 for both teams."],
       ["House rules", "\"Standard\": minimum bid 14, a player who asks for trump must then cut (play a trump if they have one). Match target: 15 game points (fixed)."],
       ["Game mode", "Single Round is pre-selected on the \"Choose your game\" sheet. The last choice is remembered."],
       ["Difficulty", "Beginner for a new player. The last choice is remembered."],
       ["Table theme", "Velvet Room (four themes are available, see Section 8)."],
       ["Sound, music, haptics", "All on."]],
      widths=[0.28, 0.72])

# =============================================================== 4 RULES
h1("Complete Gameplay and Rules")
h2("A round in one page")
p("Every round follows the same eight steps. The rest of this section explains each step in the order a player meets it.")
figs(("diagram_round_flow", "The steps of one round."), w=8.6)
h2("Stage 1: bidding")
p("Bidding decides which team will try to win the points, and how many. In Stage 1 each player has seen only four cards.")
h3("The rules")
ul("Every player gets **one turn**, in anticlockwise order, starting with the player to the dealer's right. Nobody gets a second turn in Stage 1.",
   "On a turn a player **bids** a number or **passes**.",
   "The **first bidder cannot pass**. They must bid at least **14**, so every round has a bidder.",
   "Every bid must be **higher** than the highest bid so far. The highest possible bid is **28** (all the points).",
   "The lowest opening bid is 14. This can be changed to 15 or 16 in the House rules (Section 8).",
   "A bid of **20 or more** counts as a \"high call\" and is worth more game points (see Section 7).",
   "The **highest bidder wins the bidding** and becomes the bidder.")
h3("Bidding with a partner")
ul("If your **partner** holds the highest bid when your turn comes, you cannot simply outbid your own partner. You may **pass**, or raise it only to **20 or more**.",
   "If your partner's bid is already **20 or more**, you may only pass.",
   "If your partner holds the highest bid, you **wait**: your turn is put back until the other players have acted, so you can answer if an opponent outbids your partner. This happens only once.")
note("The rule document describes the partner rule only for partner bids of 14 to 19. The app also stops you from raising a partner's bid of 20 or more. This is listed in Section 10 for confirmation.", "warn", "To confirm")
h3("Example")
p("Marco is the dealer. You are first to bid and must bid at least 14, so you bid 14. Lena passes. Asha passes. Marco bids 15. Bidding is over (everyone had one turn) and Marco, with 15, is the bidder. His team must win at least 15 of the 28 points. Your team must win at least 14 to stop him.")
figs(("s05_bid_open", "Your bid dialog when you open the bidding: a number stepper, Pass (greyed out, because the first bidder cannot pass) and \"Bid 14\"."),
     ("s06_bids_shown", "After the bidding. Each seat shows its answer: \"Bid 14\" (you), \"Pass\" (Asha and Lena), \"Bid 15\" (Marco). The top bar shows \"BID MARCO 15\"."),
     ("s19_partner_holds_bid", "When your partner (Asha) holds the bid of 15, the dialog explains: \"raise it only with 20 or more, or pass\". The number starts at 20."), w=5.2)
h2("Choosing the hidden trump")
p("The player who won the bidding now chooses the trump suit, in secret:")
ol("The bidder looks at their **first four cards**.",
   "The bidder taps one of them. That card is laid **face down** on the table, near the bidder's seat, with the label TRUMP.",
   "The **suit of that card becomes the trump suit**, but only the bidder knows it. The other players see only a card back.",
   "The face-down card is **out of the bidder's hand**. The bidder plays with 7 cards in hand until the trump is shown.")
figs(("s33_trump_choice_empty", "The bidder's first four cards. The dialog says \"Tap a card to put it face down. Only you see it.\""),
     ("s34_trump_choice_picked", "After tapping a card, the text says which card goes face down and that its suit is the trump, and how many cards of that suit the bidder holds. Then \"Place face down\" confirms."), w=5.6)
note("While the trump is hidden, a trump-suit card has no special power. The trump only matters after it is shown (see Section 4.6).", "note", "Remember")
h2("The second deal and the check for unfair deals")
p("After the trump card is laid, the other four cards are dealt to everyone. The game then checks the deal. The deal is **cancelled and dealt again by the same dealer** if any of these is true:")
ul("a player holds **all four Jacks**;",
   "a player's eight cards have **no points at all**;",
   "the bidding team holds **all eight cards of the trump suit** (this is checked once the final trump is known).")
p("When this happens, a \"Redeal – New deal\" message explains the reason.")
figs(("e09_redeal", "The redeal message, here for four Jacks in one hand (captured in the Unity editor in the Tournament theme)."), w=5.2)
h2("Stage 2: overcall or Single Hand")
p("After the second deal everyone has all eight cards. Stage 2 gives each player **one turn** to react to the Stage 1 bid, in the same order as Stage 1 (starting with the player to the dealer's right). "
  "**All four players** have a turn, including the player who won Stage 1.")
h3("Overcall")
ul("An **overcall** is a new, higher bid between **22 and 27**.",
   "An overcall must also beat the Stage 1 bid. For example, after a Stage 1 bid of 24 the lowest overcall is 25. After 27, only Single Hand is left.",
   "If a player overcalls, the **Stage 1 trump card goes back to its owner's hand**, and the overcaller becomes the new bidder. The overcaller now picks their own face-down trump card, this time from **all eight** of their cards.",
   "If several players overcall, each must go higher than the last one. The highest overcall wins.",
   "A player whose **partner holds the highest overcall** waits one turn. If the partner is still the highest, the player may only **pass or call Single Hand**. They cannot bid higher than their own partner.",
   "If **nobody overcalls**, the Stage 1 bid and the Stage 1 trump stand.")
figs(("s07_overcall", "Stage 2 for a player who did not win Stage 1: \"Overcall 22 to 27\" with a stepper, Pass and \"Bid 22\". The chip on the right shows that Marco holds 15."),
     ("s36_overcall_holder", "Stage 2 for the Stage 1 winner: \"You hold the bid. Raise it with 22 or more, or pass.\" The Single Hand button is also available."), w=5.6)
h3("Single Hand (written as \"Thani\" in the rule documents)")
p("Single Hand is the boldest call in the game. The player who calls it says: \"I will win every trick.\"")
ul("There is **no trump** in a Single Hand round. The Stage 1 trump card goes back to its owner's hand.",
   "The caller must win **all eight tricks**. The round is lost the moment anyone else wins a trick.",
   "The caller **leads the first trick** and leads every trick they win.",
   "The caller's partner still plays, but must **not** win a trick. If the partner wins a trick, the caller loses.",
   "It pays **3 game points** if the caller wins all eight tricks, and **4 game points to the opponents** if they do not.",
   "Single Hand can be called on a player's Stage 2 turn by: a player who made **no bid** in Stage 1; **the Stage 1 winner**; and the partner of the player who holds the highest overcall.",
   "To avoid a mistake, the first tap on **Single Hand** only arms it. The button changes to \"Call it\", and a second tap confirms.")
figs(("s20_overcall_single_hand", "The Stage 2 dialog for a player who may call Single Hand. The extra Single Hand button is under Pass and Bid."),
     ("s21_single_hand_confirm", "After the first tap, the text explains the rule and the button changes to \"Call it\" (tap again to confirm)."),
     ("s37_single_hand_called", "After the call: \"You call Single Hand. Marco's trump card goes back to their hand, and there is no trump.\""), w=5.2)
figs(("s38_single_hand_table", "The Single Hand table: the top bar shows \"SINGLE HAND YOU 28\" and \"No trump\". The panel shows \"Tricks won: 0 of 8. One lost ends it.\""),
     ("s39_single_hand_failed", "A real Single Hand result. The caller won five tricks and lost the sixth: \"Single Hand failed\", \"+4 for them\"."), w=5.6)
h2("Playing the eight tricks")
h3("Who leads")
p("The player to the dealer's right leads the first trick. After that, the **winner of a trick leads the next one**. In a Single Hand round the caller leads every trick.")
h3("Following suit")
p("Whatever suit the leader plays, every other player **must play a card of that suit if they have one**. The app only lets you tap the cards you are allowed to play, and shows the others in grey. A hint under the table says, for example, \"Follow Clubs.\"")
figs(("s09_trick_in_play", "A trick in progress. Cards are played into the middle. The \"Your card\" slot waits for you. Round points are shown at the top left."),
     ("s13_follow_suit", "Clubs were led. Only the Jack of Clubs (the only club in the hand) is bright and tappable. The hint says \"Follow Clubs.\""), w=5.6)
h3("When you cannot follow suit")
p("If you have no card of the suit led, you have a choice:")
ol("**Discard** any card you are allowed to discard; or",
   "**Ask for trump** (only while the trump is still hidden). The face-down card is turned over for everyone, and goes back into the bidder's hand.")
p("A gold chip \"Ask for trump\" appears inside the turn bar when asking is possible. The bidder, when void and the trump is hidden, sees \"Show trump\" instead, and may turn over their own card the same way.")
figs(("s22_ask_for_trump_chip", "No Clubs left: \"Discard, or ask.\" The \"Ask for trump\" chip is on the right. The Jack of Spades is greyed (see the Jack rule below)."),
     ("s23_trump_asked_dialog", "After asking, everybody sees which card is the trump: \"You asked for trump. The trump is Queen of Diamonds.\""),
     ("s24_must_cut", "After the reveal the asker must play a trump: \"Trump is Diamonds. You must play one.\" Only the diamonds are bright."), w=5.2)
h3("After the trump is shown")
ul("The face-down card returns to the bidder's hand and the trump is visible on the table (the top bar changes from \"Hidden\" to the suit).",
   "The player who **asked** for the trump must then **play a trump card if they have one** (this is the house rule \"Must cut\"; it can be changed to \"May cut\").",
   "From now on, any player who cannot follow suit may play a trump card to **cut**, or discard another card.",
   "A trick that contains trump cards is won by the **highest trump card**. A trick with no trump is won by the highest card of the suit led.")
h3("A trump card played before the trump is shown")
p("While the trump is hidden, a trump-suit card played as a plain discard has **no power**. If someone later asks for the trump in the same trick, "
  "that earlier card still cannot win the trick. Only trump cards played after the trump is shown count.")
note("Example: Diamonds are the hidden trump. Clubs are led. The player on the left has no clubs and discards the 9 of Diamonds without asking. The next player also has no clubs, asks for the trump, and plays the 7 of Diamonds. "
     "The 7 of Diamonds wins the trick, because the earlier 9 was only a discard.", "tip", "Worked example")
h3("The \"No Jack discards\" rule")
p("A Jack is worth three points, so the house rules protect it. When you cannot follow suit and want to discard:")
ul("A hand made only of Jacks may play any of them, so a player is never stuck.",
   "While the trump is hidden, **only the bidder knows the trump**. Every other player may **not** discard a Jack at all, so the app never depends on, or gives away, the trump suit.",
   "The bidder (and everyone, once the trump is shown) may discard a Jack of another suit only if the hand **also holds a trump card**. The Jack of the trump suit is not thrown away while the trump is hidden.",
   "After the trump is shown, playing a trump Jack is a cut, not a discard, so it is allowed.",
   "In Single Hand there is no trump, so this rule does not apply.")
h3("Rules that apply only to the bidder")
ul("**No leading the trump suit while it is hidden**: the bidder may not lead a card of the hidden trump suit, unless the hand has no other suit.",
   "**The face-down card on the last trick:** if nobody has asked for the trump by the eighth trick, the bidder's last card is the face-down card. It is played, turned over, and shows the trump.",
   "**Void bidder:** if the bidder cannot follow suit and the trump is hidden, the bidder can discard or show their own trump (and then must cut).")
h3("Who wins a trick")
table(["Situation", "Winner"],
      [["No trump has been played (or the trump is still hidden)", "The highest card of the **suit led** (order J, 9, A, 10, K, Q, 8, 7)."],
       ["The trump is shown and at least one trump card was played after that", "The **highest trump card** (same order)."],
       ["A trump-suit card was discarded while the trump was hidden", "That card is ignored, unless the trump suit was the suit led."],
       ["Single Hand (no trump)", "The highest card of the suit led."]],
      widths=[0.52, 0.48])
p("**Example.** Hearts are led. The four cards are the 10 of Hearts, the King of Hearts, the Ace of Hearts and the 9 of Hearts. The order is J, 9, A, 10, K, so the **9 of Hearts wins**. "
  "The trick holds 1 + 0 + 1 + 2 = **4 points**, which go to the winner's team.")
figs(("s10_trump_shown", "Once the trump is shown, the top bar changes from \"Hidden\" to \"TRUMP Spades\" and the bidder's card (the Jack of Spades) is face up beside the bidder."),
     ("s15_cut_wins_trick", "A cut. Diamonds were led (the 10 of Diamonds). Two players discarded Hearts. The player had no Diamonds and cut with the Queen of Spades, the trump. It wins the trick, marked with a gold ring."), w=5.6)
h3("Counting points as you play")
p("The winner of a trick takes all the card points in it for their team. The panel at the top left, \"Round points\", shows each team's total so far and what each team needs.")
figs(("s12_trick_won_chat", "After a trick, the winner's team gets its points: here \"+5\" floats up from Asha, who won with a cut. The \"Round points\" panel now shows 5 for your team. A quick-chat message (\"Oops\") from Marco is also visible."),
     ("s11_void_discard", "Diamonds were led and the trump (Spades) is already shown. The player has no diamonds, so the hint says \"No Diamonds left. Play a card.\" Asha has already cut with the 9 of Spades."),
     ("s14_cut_option", "A later trick. Diamonds were led, and two players discarded Hearts. The player has no Diamonds and may discard, or cut with a Spade."), w=5.2)
h2("Scoring, success and failure")
p("After the eighth trick (or earlier in Single Hand when a trick is lost), the round is counted:")
ul("The **bidding team makes its bid** if the card points it won are **equal to or higher than its bid**.",
   "If it does, the bidding team gets the game points for that bid. If it does not, the **other team gets game points** and nobody loses points. Scores never go down.",
   "In **Single Hand**, the caller's team makes the bid only by winning all eight tricks.")
p("The full table of game points is in Section 7.")
h2("Round completion and winning")
ul("**Single Round:** one deal. The result is a win or a loss for each team. There are no game points.",
   "**Multi Round:** after each round the game points are added up. The first team to reach **15** wins the match. Then the match ends and the players can start a new match or go home.",
   "**Match point warning:** when a team is one or two points from winning (13 or 14 out of 15), the table shows a gold border and a chip \"2 to win\" or \"1 to win\".",
   "**Skip to result:** when you are the only person at the table and the round is already decided (your team is sure to win it, or sure to lose it), a \"Skip to result\" button lets you end it early. It is not offered at tables with several people.")
h2("Rules at a glance")
table(["Topic", "Rule"],
      [["Players", "4 players, 2 teams, partners opposite."],
       ["Cards", "32 cards, 28 points. Order J, 9, A, 10, K, Q, 8, 7."],
       ["Deal", "4 cards, bid, hide trump, 4 more cards."],
       ["Stage 1", "One turn each. First bidder bids 14 or more and cannot pass. Highest bid wins. Maximum 28."],
       ["Trump", "Bidder lays one card face down. Its suit is the secret trump."],
       ["Redeal", "Four Jacks in a hand, a hand with no points, or the bidding team holding all 8 trumps."],
       ["Stage 2", "One turn each. Overcall 22 to 27 (and above the Stage 1 bid), or Single Hand, or pass."],
       ["Play", "Follow suit. If you cannot, discard or ask for the trump. After asking, you must cut."],
       ["Winning a trick", "Highest card of the suit led, or the highest trump once it is shown."],
       ["Round result", "The bidding team makes its bid if its card points are at least the bid."],
       ["Game points", "See the table in Section 7. First to 15 wins the match."]],
      widths=[0.24, 0.76])
