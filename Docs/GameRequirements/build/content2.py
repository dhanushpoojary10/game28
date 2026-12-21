from dsl import *

# =============================================================== 5 GAME MODES
h1("Game Modes")
p("When the player taps **Play** (against the computer), or when a host opens a table (with friends), the game asks which kind of game to play. There are two modes.")
table(["", "Single Round", "Multi Round"],
      [["What it is", "One deal only.", "A match made of several rounds."],
       ["How it ends", "After the eight tricks (or earlier in Single Hand). One team wins, the other loses.", "When one team reaches **15 game points**."],
       ["Game points", "None are kept.", "Kept for each team across the rounds."],
       ["Between rounds", "Not applicable.", "The result sheet has a \"Next round\" button. The dealer moves one seat."],
       ["Match-point warning", "Not shown.", "At 13 and 14 points the table shows \"2 to win\" / \"1 to win\"."],
       ["Result dialog", "A win or a loss for the round.", "Round result plus the match score. When a team reaches 15: \"Match over\" with **Home** and **New match**."],
       ["Rules of play", "Exactly the same in both modes: two-stage bidding, hidden trump, overcall, Single Hand, Jack rule.", ""]],
      widths=[0.2, 0.4, 0.4])
h2("Choosing the mode")
p("The mode is chosen on the \"Choose your game\" sheet (see the pictures in Section 3). The choice is remembered for next time. At a table with friends, the **host** chooses the mode on the host sheet (Multi Round or Single Round), and everyone plays it.")
h2("Difficulty levels (games against the computer)")
p("Against the computer, a player also picks a difficulty level. The rules are identical at every level. What changes is how well the computer players bid and play.")
table(["Level", "How the computer plays", "Shown to the player as"],
      [["Beginner (default)", "Bids only on good hands and never above 16. Plays with the cards on the table and in its own hand.", "\"Careful opponents who bid only on good hands. Your partner plays well.\""],
       ["Intermediate", "Bids with a statistical model that reads the other players' bids. Remembers every card already played and works out which of its cards are the highest left.", "\"Opponents who bid sensibly and remember the cards played.\""],
       ["Expert", "As Intermediate, plus: notices who has run out of a suit, and imagines many ways the unseen cards could be dealt, then plays each choice out to the end.", "\"Opponents who remember every card and read the table. A serious game.\""]],
      widths=[0.2, 0.52, 0.28])
ul("A computer **partner** of a human player always plays at least at Intermediate level, so the human is never let down by a weak partner. The two opponents play at the chosen level.",
   "A computer player only knows what a person at the table could know: its own cards, the bids, and the cards already played. It does not see the other hands or the hidden trump.",
   "The game keeps the last results for each level and may **suggest** (never force) a higher level after four wins in the last five games, or a lower level after five losses in the last six. The level never changes during a game.")

# =============================================================== 6 SCREENS
h1("Application Screens and User Interactions")
p("This section walks through every main screen in the order a player meets it. All pictures are real screens of the game, captured on an Android phone unless the caption says otherwise. "
  "In pictures that need game numbers to be shown (for example the match result), the numbers are real game results or sample values as noted.")
h2("The complete player journey")
figs(("diagram_lifecycle", "The journey of a player, from opening the app to a result."), w=16)
ol("**Open the app.** The first time only, the Welcome screens ask for a name, age and privacy agreement (6.2).",
   "**Start screen.** The player chooses Play with computer or Play with friends, or opens How to play, House rules, the profile or Settings (6.3).",
   "**Choose your game.** Single Round or Multi Round, and the difficulty level. Tap Start (6.4).",
   "**The round begins.** The first four cards are dealt. The player sees the table (6.5).",
   "**Stage 1 bidding.** When it is their turn the player bids or passes (6.6).",
   "**Trump choice.** If the player won the bidding, they lay one card face down (6.7). Otherwise they watch the winner do it.",
   "**Second deal.** The other four cards arrive, and Stage 2 opens (6.8).",
   "**Overcall or Single Hand.** The player may overcall, call Single Hand, or pass (6.8).",
   "**Eight tricks.** The player plays one card per trick. They may ask for the trump when they cannot follow suit (6.5).",
   "**Round result.** A dialog shows who made or missed the bid and the game points (6.10).",
   "**Next round or match result.** In Multi Round the next round starts. When a team reaches 15 the match result appears with Home and New match (6.10).",
   "**Anytime:** the menu button opens Sound, Music, Haptics, How to play and Leave (6.11).")
h2("First-run Welcome screens")
p("The first time the app is opened it shows three steps. The answers are stored on the phone only.")
table(["Step", "What it asks", "Buttons"],
      [["1 of 3: Who is playing?", "A name (shown to friends at the table) and one of six avatar colours.", "Continue"],
       ["2 of 3: How old are you?", "An age with minus and plus buttons. Players **under 13** can still play against the computer. Tables with friends, online play and chat are switched off for them.", "Back, Continue"],
       ["3 of 3: Your privacy", "Four short points about how data is handled, links to the Privacy Policy and Terms of Use, and a checkbox.", "Back, Agree and play (enabled after the checkbox is ticked)"]],
      widths=[0.24, 0.52, 0.24])
figs(("e05_welcome_name", "Step 1: name and avatar."), ("e06_welcome_age", "Step 2: age."), ("e07_welcome_privacy", "Step 3: privacy agreement."), w=5.2)
note("These three pictures were captured in the Unity editor at phone size with a sample name and age, because the first-run screens appear only once on a phone.", "note", "How these were captured")
h2("Start screen")
figs(("s01_home", "The start screen."), w=5.4)
table(["Element", "What it does"],
      [["Profile button and name (top left)", "Opens \"Your name\", where the player edits their name and avatar colour."],
       ["Speaker button (top)", "Master switch: turns all sound and music off, or back on."],
       ["Settings button (top right)", "Opens Settings: table theme, sound, music, haptics, privacy and data."],
       ["LELAM sign and the 28 medallion", "The title of the game, with the line \"Bid. Hide the trump. Take the points.\""],
       ["Play with computer / Play", "Opens \"Choose your game\" (mode and difficulty)."],
       ["Play with friends / Open", "Opens \"Play together\" for tables with other people."],
       ["How to play", "Opens the six-page rules guide."],
       ["House rules", "Opens the options for minimum bid and \"must cut\"."]],
      widths=[0.34, 0.66])
h2("Choose your game")
p("This sheet (shown in Section 3) has two big choices and a button:")
ul("**Single Round / Multi Round**: the type of game (Section 5).",
   "**Difficulty level**: Beginner, Intermediate or Expert, with a one-line description under the chosen level.",
   "**Start**: begins the game. The **X** button closes the sheet.")
h2("The table")
p("This is the main game screen. The picture below is a real screen with numbers added to explain each part.")
figs(("anno_table", "The game table with its parts numbered."), w=6.4)
table(["No.", "Part", "What it shows or does"],
      [["1", "Menu button", "Opens the pause menu (6.11). In a game against the computer the menu pauses the game (it is titled \"Round N · Paused\")."],
       ["2", "Bid pill", "The highest bid and who holds it, for example \"BID MARCO 15\". It updates during bidding. In Single Hand it reads \"SINGLE HAND\" and 28."],
       ["3", "Trump pill", "\"Hidden\" until the trump is shown, then the suit and its card. \"No trump\" in Single Hand."],
       ["4", "Match score", "In Multi Round: the game points of YOU and THEM with a bar towards 15. A gold border and \"1 to win\" or \"2 to win\" appear at match point. In Single Round a status tile shows the stage and the tricks instead."],
       ["5", "Round points panel", "The card points each team has won in this round, what each team needs (\"You 13 / 14\", \"Them 15 / 15\"), and a sentence such as \"Their team bid 15. They need 12 more.\""],
       ["6", "Partner seat (top)", "Avatar, name and the backs of the cards the partner still holds."],
       ["7", "Left opponent", "The same. The gold \"D\" badge marks the dealer. During bidding a badge on the avatar shows the player's answer (\"Bid 15\" or \"Pass\")."],
       ["8", "Right opponent", "The same as the left opponent."],
       ["9", "Trump card", "The bidder's face-down trump card with the label TRUMP. It turns face up when the trump is shown."],
       ["10", "Trick area", "Each played card lies in front of its player. The player's own slot says \"Your card\". The trick winner is highlighted by a gold ring."],
       ["11", "Turn bar", "Says whose turn it is (\"Your turn\" or \"Asha is thinking…\") with a hint such as \"Follow Clubs.\" or \"No Diamonds left. Play a card.\" A gold chip \"Ask for trump\" (or \"Show trump\" for the bidder) appears here when asking is allowed."],
       ["12", "Your hand", "Your cards, fanned out. Cards you may play are bright. Cards you may not play are grey. Tap a bright card to play it."]],
      widths=[0.08, 0.2, 0.72])
p("Other items on the table that are not numbered:")
ul("**Banner messages** at the bottom, such as \"Marco bid 15. Trump is hidden.\"",
   "**Skip to result** pill (above the hand): appears when you are the only person at the table and the round is already decided. It ends the round at once.",
   "**Chat button** (under the match score) at tables with friends: opens the quick-chat phrases (8.4).",
   "**Pop-up messages** for important moments: Trump asked, Single Hand called, Redeal (6.9).")
figs(("s08_trump_set_my_lead", "A banner explains what just happened: \"Marco bid 15. Trump is hidden.\" Marco's face-down trump card is shown with the label TRUMP. It is the player's turn to lead.") , w=5.4)
h2("Bidding dialog (Stage 1)")
p("The dialog opens from the bottom of the screen when it is the player's turn to bid. The player's four cards stay visible under it.")
table(["Element", "What it does"],
      [["Header \"YOUR BID\" and status chip", "The chip says \"No bids yet\" or who holds the highest bid (\"Marco · 15\")."],
       ["Minus and plus buttons, big number", "Change the bid. The number starts at the lowest bid allowed (14, or one above the current bid, or 20 when your partner holds the bid)."],
       ["One-line hint", "Explains the situation: \"You open the bidding · at least 14\", \"Your team needs 16 of the 28 points\", or \"Your partner holds the bid · raise it only with 20 or more, or pass\"."],
       ["Pass", "Passes. Greyed out for the first bidder, who cannot pass."],
       ["Bid N", "Makes the bid shown in the number box."]],
      widths=[0.34, 0.66])
p("The pictures are in Section 4 (the opening bid, the bids shown on the seats, and the partner variant).")
h2("Trump choice dialog")
p("Shown to the player who won the bidding. It lists the four cards. The player taps one, reads a confirming sentence (for example \"Seven of Diamonds goes face down. Diamonds is trump. You hold 2.\") and taps **Place face down**. Nothing else is needed. The pictures are in Section 4.")
h2("Stage 2 dialog: overcall and Single Hand")
table(["Element", "What it does"],
      [["Header \"OVERCALL · 22 TO 27\"", "Names the choice. The chip on the right shows who holds the bid."],
       ["Stepper and number", "The overcall amount. It starts at 22 or one above the current bid, whichever is higher."],
       ["Pass / Bid N", "Pass, or overcall with the amount shown."],
       ["Single Hand", "Shown only to a player who is allowed to call it (Section 4.5). The first tap arms it and changes the text to \"Call it\". A second tap confirms."]],
      widths=[0.34, 0.66])
p("If your partner holds the highest overcall, the Bid button is not offered. You may only pass or call Single Hand.")
h2("Pop-up messages")
p("At important moments the game shows a short message in the middle of the screen. It closes by itself after a few seconds (a bar shows the time left) or when the player taps it.")
figs(("s23_trump_asked_dialog", "\"Trump asked\": shows the trump card for everyone."),
     ("s37_single_hand_called", "\"Single Hand\": explains what the call does."),
     ("e09_redeal", "\"Redeal\": explains why the deal was cancelled."), w=5.2)
h2("Result dialogs")
p("When the round ends, a result dialog appears over the table. It shows an icon and a headline, the card points of both teams out of 28, the game points that were scored, and a short sentence. In Multi Round it also shows the match score.")
table(["Element", "What it shows"],
      [["Icon and headline", "A gold star for \"Round won!\", a cracked red star for \"Round lost\" or \"Single Hand failed\", a trophy for \"You win the match\". When someone else made their bid it says, for example, \"Marco's team made 15\"."],
       ["Card points", "Your team and the other team, each out of 28."],
       ["Game points chip", "A round badge with the game points scored (for example \"+1\")."],
       ["Summary line", "For example \"Game points: +1 for them · match 0 - 1 of 15\"."],
       ["Buttons", "\"Next round\" in Multi Round. \"Home\" and \"New match\" when the match is over."]],
      widths=[0.3, 0.7])
figs(("s16_round_result_missed", "A real result: \"Round 1 complete. Marco's team made 15.\" Your team 13, the other team 15. +1 game point for them."),
     ("s39_single_hand_failed", "A real Single Hand result: \"A trick was lost. Single Hand failed.\" +4 game points for the opponents."), w=5.6)
figs(("e02_result_win", "Round won (sample numbers)."), ("e03_result_lose", "Round lost (sample numbers)."), ("e04_result_match", "Match won, with Home and New match (sample numbers)."), w=5.2)
h2("Menu and leaving a game")
p("The menu button at the top left of the table opens the menu. In a game against the computer the game is paused while the menu is open (the menu is titled \"Round N · Paused\").")
table(["Element", "What it does"],
      [["Score strip", "Game points of YOU and THEM, and \"First team to 15 wins\"."],
       ["Sound effects, Music, Haptics", "Three switches. They apply at once."],
       ["How to play", "Opens the six-page rules guide (6.12)."],
       ["Leave", "Asks \"Leave the match? The match score is lost.\" (in a Single Round, \"Leave this round?\"). Choose **Stay** or **Leave**."],
       ["Resume", "Closes the menu and continues the game."]],
      widths=[0.34, 0.66])
figs(("s17_menu", "The pause menu."), ("s25_leave_confirm", "The question after tapping Leave."), w=5.6)
h2("How to play")
p("A six-page guide in the app, available from the start screen and the menu. It uses real card pictures and short sentences. Page 1 is shown in Section 2.")
figs(("s18_howto2", "Page 2: Bid"), ("s18_howto3", "Page 3: Hide a trump"), ("s18_howto4", "Page 4: Overcall"), w=5.2)
figs(("s18_howto5", "Page 5: Play the tricks"), ("s18_howto6", "Page 6: Making the bid (the scoring table)"), w=5.2)
h2("House rules")
p("A sheet that lets the player or the table host adjust two options, and save the set as a named preset. The changes apply from the next deal.")
table(["Option", "Choices", "Meaning"],
      [["Minimum bid", "14, 15 or 16", "The lowest bid anyone may open with (and the lowest the first bidder must make)."],
       ["After asking for trump", "Must cut / May cut", "Must cut: the player who asked for the trump must play a trump card if they have one. May cut: they may play any card."],
       ["Presets", "Standard, Relaxed, My rules…", "Standard is 14 and Must cut. Relaxed is 15 and May cut. \"Save as new preset\" stores the player's own set."]],
      widths=[0.24, 0.26, 0.5])
figs(("s26_house_rules", "The House rules sheet."), w=5.4)
note("The match target (15 game points) is fixed and is not offered as an option.", "note")
h2("Settings and profile")
figs(("s27_settings", "Settings: four table themes, three switches and the privacy items."), ("s28_profile", "\"Your name\": the name and avatar colour shown to friends."), w=5.6)
table(["Item", "What it does"],
      [["Table theme", "Four looks for the table and menus (Section 8.1). The tick shows the one in use."],
       ["Sound effects, Music, Haptics", "Switch each on or off."],
       ["Privacy Policy, Terms of Use", "Open the written documents. The links are placeholders and must be replaced before release (Section 10)."],
       ["Delete my data", "Tapped twice to confirm. Clears everything stored on the phone (name, age, settings) and shows the Welcome screens again."]],
      widths=[0.3, 0.7])
h2("Play with friends screens")
p("These screens are covered in Section 8.4, with pictures of \"Play together\", the host table, the Join sheet and quick chat.")

# =============================================================== 7 SCORING
h1("Scoring and Results")
h2("Two kinds of points")
table(["Kind", "What they are", "What they decide"],
      [["Card points", "The 28 points printed on the cards (Jack 3, Nine 2, Ace 1, Ten 1). Teams collect them by winning tricks.", "Whether the bidding team made its bid in this round."],
       ["Game points", "The points a team collects from rounds, according to the table below.", "Who wins the match (first to 15)."]],
      widths=[0.18, 0.52, 0.3])
h2("Making or missing the bid")
ul("The **bidding team makes its bid** when its card points are **at least** its bid. A bid of 16 is made with 16 or more.",
   "The other team needs **29 minus the bid** to stop it. For a bid of 15 they need 14.",
   "In **Single Hand** the bidding team makes it only by winning all eight tricks.")
h2("Game points table")
table(["Contract", "Bidding team makes it", "Bidding team misses it"],
      [["Stage 1 bid, 14 to 19", "Bidding team gets **+1**", "Other team gets **+2**"],
       ["Stage 1 bid, 20 or more", "Bidding team gets **+2**", "Other team gets **+3**"],
       ["Overcall, 22 to 24", "Bidding team gets **+2**", "Other team gets **+3**"],
       ["Overcall, 25 to 27", "Bidding team gets **+3**", "Other team gets **+3**"],
       ["Single Hand (all 8 tricks, 28 points)", "Bidding team gets **+3**", "Other team gets **+4**"]],
      widths=[0.4, 0.3, 0.3])
p("Game points are never taken away. A missed bid gives points to the other team instead.")
h2("Worked examples")
table(["Situation", "Result"],
      [["Marco bids 15. His team wins 15 card points.", "Bid made. His team scores **+1**. (This is the real result in the picture of Section 6.)"],
       ["A team bids 16 and wins only 13 card points.", "Bid missed. The **other team** scores **+2**."],
       ["A team bids 20 and wins 21 card points.", "Bid made. +2."],
       ["A team overcalls with 23 and wins only 20 card points.", "Bid missed. The other team scores **+3**."],
       ["A team overcalls with 26 and makes it.", "+3 (the overcall is 25 or more)."],
       ["A player calls Single Hand, wins five tricks and loses the sixth.", "Single Hand failed. The opponents score **+4**. The round ends at once. (Real result in Section 6.)"]],
      widths=[0.54, 0.46])
h2("How results are shown")
ul("**During the round:** the \"Round points\" panel shows each team's card points and what it needs (Section 6, the table).",
   "**At the end of the round:** the result dialog shows both teams' card points and the game points scored (Section 6.10).",
   "**Across rounds:** the match score at the top right of the table and in the menu shows each team's game points with a bar towards 15.",
   "**At match point:** at 13 or 14 game points the team's tally gets a gold border and a chip \"2 to win\" or \"1 to win\". The game also announces it with a message such as \"You are 1 point from winning the match.\"")
h2("Who wins")
ul("**Multi Round:** the first team to reach **15 game points** wins the match. The \"Match over\" dialog says \"You win the match\" or names the other team, and offers Home and New match.",
   "**Single Round:** the team that made its bid (or the opponents of the team that missed) wins the round, and that is the whole game.")
