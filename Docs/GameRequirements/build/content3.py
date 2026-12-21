from dsl import *

# =============================================================== 8 ADDITIONAL FEATURES
h1("Additional Features")
h2("Table themes")
p("The player can choose one of four complete looks. A theme changes the colours of the table, the menus, the start screen and the music. It never changes the rules. Each phone keeps its own theme, even at a shared table.")
figs(("themes_montage", "The start screen in the four themes: Velvet Room (default), Heirloom, Tournament and Observatory."), w=16)
table(["Theme", "Style (as described in the Settings screen)"],
      [["Velvet Room", "Oxblood velvet, black lacquer and a brass-inlaid rail. The default."],
       ["Heirloom", "Walnut, green leather tooled in gold and engraved cards."],
       ["Tournament", "Green baize, bridge-club order and four-colour suits."],
       ["Observatory", "Midnight felt, brass instruments and a star chart."]],
      widths=[0.24, 0.76])
h2("Sound, music and haptics")
ul("**Sound effects:** short sounds for cards, bids and buttons.",
   "**Music:** plays on the start screen and the table, with a tune for each theme.",
   "**Haptics:** a short vibration when a card is played.",
   "Each can be switched on or off in Settings or in the menu. The speaker button on the start screen switches sound and music off together, or both back on.")
h2("Computer players")
p("Computer players fill every seat that no person takes. They are described in Section 5 (difficulty levels). In a game with friends the host's level applies to the computer seats.")
h2("Play with friends")
p("Besides the game against the computer, 2 to 4 people can play at the same table, each on their own phone. One phone is the **host**: it runs the game and the others join it. Everyone sees only their own cards. Empty seats are filled by computer players.")
h3("Two ways to connect")
table(["", "Same Wi-Fi", "Online"],
      [["Use when", "Everyone is on the same Wi-Fi network or one phone's hotspot.", "Friends are in different places."],
       ["How it connects", "Directly between the phones. The host's phone lists the table for nearby phones, and also shows a 4-letter code.", "Through an internet service (a Google Firebase database) that passes messages between the phones. The host's phone still runs the game."],
       ["Joining", "Tap Join a table and pick the table in the list, or type the 4-letter code.", "Tap Online, then Join a table, and type the 4-letter code."],
       ["Needs internet?", "No.", "Yes. If the internet is missing, a \"No internet\" message with Try again appears."]],
      widths=[0.2, 0.4, 0.4])
h3("Who sits where")
table(["People at the table", "Seats", "Computer players"],
      [["2", "The two people sit opposite teams (each has a computer partner).", "2, as the partners"],
       ["3", "Two of the people are partners. The third gets a computer partner.", "1, as the third person's partner"],
       ["4", "All four seats are people.", "None"]],
      widths=[0.24, 0.5, 0.26])
h3("How to host and join")
ol("The host taps **Play with friends**, chooses **Same Wi-Fi** or **Online**, and taps **Host a table**.",
   "The host's phone shows a **4-letter room code**, the people who have joined, the game type (Multi or Single Round) and the house rules. **Share code** sends the code through any messaging app. **Copy** copies it.",
   "Friends tap **Play with friends**, choose the same connection, tap **Join a table**, and tap the table or type the code.",
   "When two or more people have joined, the host taps **Start**.",
   "After each round everyone taps **Ready**. The next round starts when all are ready, or after 45 seconds.")
figs(("s29_friends", "\"Play together\" with Online selected: name, avatar colours, Host a table, Join a table."),
     ("s30_friends_wifi", "The same sheet with Same Wi-Fi selected."), w=5.6)
figs(("s31_host_wifi", "The host table: room code, Share code and Copy, the seats around the table (with the computer players waiting to be replaced), the game type, the house rules and Start."),
     ("s32_join", "The Join sheet: the phone looks for tables on the Wi-Fi, or the player types the 4-letter code."), w=5.6)
h3("During a game with friends")
ul("**Quick chat:** a chat button opens eight ready-made phrases (\"Nice play!\", \"Well bid!\", \"Good game\", \"Thanks, partner\", \"Oops!\", \"Your turn\", \"Hurry up\", \"Rematch?\"). The phrase appears as a bubble beside the sender. There is no free typing. A player can **mute** chat, and can send one phrase every 3 seconds.",
   "**Turn timer:** if a person takes more than 30 seconds on a turn, the game plays a safe move for them so the others are not kept waiting.",
   "**Lost connection:** if a player's connection drops, the computer finishes the deal for them and they play again from the next deal.",
   "**Table closed:** if the host leaves, the others see \"The table closed\" with a Home button.",
   "**No pause:** the menu does not freeze a shared game.",
   "**Online resume:** a host who closes the game by mistake can see \"Resume your table?\" within a few minutes.")
figs(("e08_quick_chat", "The quick-chat panel (captured in the Unity editor)."), w=5.4)
h2("Profile, age and privacy")
ul("A **name** and an **avatar colour** are chosen on the first run and can be changed from the start screen.",
   "An **age** is asked once. Players under 13 can play against the computer only. Tables with friends, online play and chat are switched off for them.",
   "The player must agree to the Privacy Policy and Terms of Use before playing.",
   "**Delete my data** (Settings) clears everything stored on the phone.",
   "The online service uses an anonymous ID. The privacy points shown to the player say there are no ads and no tracking (this must be revisited if ads are added, see Section 10).")
h2("Other helpful features")
ul("**Skip to result** when a round is already decided and you are the only person at the table.",
   "**Banner and pop-up messages** that explain every important event in plain words.",
   "**Hints** under the table that say what you must do now (\"Follow Hearts.\", \"No Clubs. Discard, or ask.\").",
   "**Greyed-out cards** so that you cannot play an illegal card.",
   "**Level suggestions** against the computer (Section 5).",
   "**Match-point warnings** at 13 and 14 game points.")

# =============================================================== 9 GAME FLOW
h1("Complete Game Flow")
p("This is the whole life of a game, from opening the app to the end of a match.")
figs(("diagram_lifecycle", "The lifecycle of a game."), w=16)
table(["Stage", "What the player does", "What the app does"],
      [["Start", "Opens the app and, the first time, completes the Welcome screens.", "Stores the name, age and agreement on the phone. Shows the start screen."],
       ["Set up", "Chooses Play with computer (mode and level) or Play with friends (host or join).", "Prepares the table. At a shared table the host's phone runs the game."],
       ["Deal 1", "Looks at their first four cards.", "Shuffles and deals four cards to each seat. Chooses the dealer."],
       ["Stage 1 bidding", "Bids or passes (one turn).", "Runs the bidding in order. Enforces the first-bidder and partner rules."],
       ["Trump", "The bidder lays one card face down.", "Hides the card and its suit."],
       ["Deal 2", "Looks at all eight cards.", "Deals the other four cards. Checks for the unfair-deal conditions and redeals if needed."],
       ["Stage 2", "Overcalls, calls Single Hand or passes (one turn).", "Cancels the old trump card if someone overcalls and lets the new bidder pick a card."],
       ["Eight tricks", "Plays a card per trick. May ask for the trump when out of a suit.", "Allows only legal cards. Decides each trick and gives its points to the winning team."],
       ["Counting", "Reads the result dialog.", "Compares the bidding team's card points with its bid. Adds game points."],
       ["Next", "Taps Next round (Multi Round) or Home.", "Repeats from Deal 1 with the next dealer, until a team has 15 game points."],
       ["Finish", "Taps New match or Home.", "Shows \"Match over\" and the final score."]],
      widths=[0.16, 0.42, 0.42])

# =============================================================== 10 REQUIREMENTS
h1("Requirements and Pending Clarifications")
h2("Functional requirements")
p("Each requirement describes what the game does today. The status column uses the labels from Section 1. \"Implemented\" means the behaviour is built and covered by the project's automated tests (more than 270 at the time of writing) and, for most player-facing items, seen on a phone while this document was prepared.")
FR = [
 ["FR-01", "The game is played by 4 players in 2 teams, with partners sitting opposite.", "Implemented"],
 ["FR-02", "The game uses 32 cards. J=3, 9=2, A=1, 10=1, all others 0, for 28 points. Rank order J, 9, A, 10, K, Q, 8, 7.", "Implemented"],
 ["FR-03", "Cards are dealt in two steps of four. The first four cards are used for Stage 1 bidding.", "Implemented"],
 ["FR-04", "Dealing, bidding and play go anticlockwise. The player to the dealer's right bids first and leads the first trick. The dealer moves one seat each round and stays the same after a redeal.", "Implemented"],
 ["FR-05", "Stage 1: one turn per player. The first bidder cannot pass and must bid at least the minimum bid (14 by default). Each bid is higher than the last, up to 28.", "Implemented"],
 ["FR-06", "A player whose partner holds the highest bid waits once, and may then only pass or raise to 20 or more. Over a partner's bid of 20 or more, only pass.", "Implemented, to confirm"],
 ["FR-07", "The highest bidder lays one of their first four cards face down. Its suit is the hidden trump, known only to the bidder.", "Implemented"],
 ["FR-08", "The deal is cancelled and redealt by the same dealer for: four Jacks in one hand; a hand with no points; the bidding team holding all eight trumps.", "Implemented"],
 ["FR-09", "Stage 2: each player has one turn to overcall (22 to 27, above the Stage 1 bid), call Single Hand (where allowed) or pass. The Stage 1 winner also has a turn.", "Implemented, to confirm"],
 ["FR-10", "An overcall returns the Stage 1 trump card to its owner's hand. The new bidder lays one of all eight cards face down.", "Implemented"],
 ["FR-11", "Single Hand: no trump; the caller must win all eight tricks and leads every trick won; the caller's partner plays but must not win a trick.", "Implemented, to confirm"],
 ["FR-12", "A player must follow suit if able. The app allows only legal cards.", "Implemented"],
 ["FR-13", "A player who cannot follow suit while the trump is hidden may discard or ask for the trump. The bidder may show their own trump the same way.", "Implemented"],
 ["FR-14", "A player who asked for the trump must play a trump card if they have one (\"Must cut\"). This can be changed to \"May cut\" in House rules.", "Implemented"],
 ["FR-15", "A trump-suit card played while the trump is hidden is only a discard and cannot win the trick.", "Implemented, to confirm"],
 ["FR-16", "No Jack discards: rules as described in Section 4.6.", "Implemented, to confirm"],
 ["FR-17", "While the trump is hidden the bidder may not lead the trump suit unless they hold nothing else. The face-down card is played as the bidder's last card if nobody asked.", "Implemented, to confirm"],
 ["FR-18", "A trick is won by the highest trump (once shown) or otherwise the highest card of the suit led. The winner leads the next trick.", "Implemented"],
 ["FR-19", "The bidding team makes its bid when its card points are at least its bid. Game points follow the table in Section 7. Game points are never taken away.", "Implemented"],
 ["FR-20", "Multi Round: the first team to 15 game points wins the match. Warnings are shown at 13 and 14.", "Implemented"],
 ["FR-21", "Single Round: one deal, a win or a loss, no game points.", "Implemented"],
 ["FR-22", "House rules: minimum bid 14, 15 or 16; Must cut / May cut; presets Standard and Relaxed; saving custom presets.", "Implemented"],
 ["FR-23", "Computer players at three levels (Beginner, Intermediate, Expert). They use only information a person at the table could have. A person's computer partner plays at least at Intermediate.", "Implemented, device play-test pending for Expert"],
 ["FR-24", "Hints, greyed-out illegal cards, banners and pop-up messages explain each step.", "Implemented"],
 ["FR-25", "A round that is already decided can be skipped to its result (one person at the table only).", "Implemented"],
 ["FR-26", "Four table themes, with sound effects, music and haptics that can be switched on and off.", "Implemented"],
 ["FR-27", "First-run Welcome: name, avatar colour, age, privacy agreement. Under-13 players are limited to games against the computer.", "Implemented"],
 ["FR-28", "Settings: themes, sound, music, haptics, Privacy Policy, Terms of Use, Delete my data.", "Implemented, links are placeholders"],
 ["FR-29", "Play with friends on the same Wi-Fi: host a table, join from a list or with a 4-letter code, share the code, 2 to 4 people with computer players in empty seats.", "Implemented, two-phone device test pending"],
 ["FR-30", "Play with friends online through an internet service, with the same table, code and seating rules.", "Implemented, two-phone test on different networks pending"],
 ["FR-31", "Quick chat with eight preset phrases, mute, and rate limits. No free text.", "Implemented, two-phone device test pending"],
 ["FR-32", "At shared tables: a 30-second turn timer, a 45-second ready wait, computer takeover when a player drops, a \"table closed\" message when the host leaves.", "Implemented"],
 ["FR-33", "Leave and menu: Leave asks for confirmation. In a game against the computer the menu pauses the game.", "Implemented"],
 ["FR-34", "Entry charge for online tables (host only), free daily allowance, coins, rewarded ads, a Remove Ads purchase and interstitial ads after finished games against the computer.", "Planned"],
]
table(["ID", "Requirement", "Status"], FR, widths=[0.09, 0.69, 0.22], status_col=2, small=True)

h2("Differences between the written rules and the app")
p("The written rules come from the colleague's house-rules document and the Software Requirements Document (SRD). Where the documents are silent, unclear or contradict each other, the product owner made a decision. These are listed here instead of being chosen silently. "
  "\"Product owner decided\" means the decision is recorded in the project, not that the rule owner has confirmed it in writing.")
DIFF = [
 ["D1", "Single Hand: the caller's partner", "The partner's cards are face down and out of play.", "The partner plays but must not win a trick. If the partner wins one, the caller loses.", "Product owner decided. Confirm with the rule owner."],
 ["D2", "Who may call Single Hand", "Any player who did not make a bid in Stage 2.", "Players who made no bid in Stage 1, the Stage 1 winner, and the partner of the highest overcaller.", "Product owner decided."],
 ["D3", "Trump card played before the trump is shown", "Silent. Trump cards have \"no special power\" while the trump is hidden.", "Such a card is only a discard and cannot win, even if the trump is shown later in the same trick.", "Product owner decided (December 2026). An older review sheet still shows the earlier behaviour."],
 ["D4", "No Jack discards", "One run-on sentence. \"J or Jack\" is repeated and the scope is unclear. The SRD makes it global.", "Applies in both phases. Rules as in Section 4.6, built from 14 worked cases from the colleague.", "One assumption open: after the trump is shown the bidder's rule is used for everyone."],
 ["D5", "The bidder when void and the trump is hidden", "Document A: the bidder may discard any trump. SRD: the bidder cannot ask to reveal.", "The bidder may discard or show their own trump (then must cut).", "Product owner decided."],
 ["D6", "The bidder's face-down card on trick 8", "Unclear (the bidder has 7 cards in hand).", "If nobody asked, it is played as the last card and shows the trump.", "To confirm."],
 ["D7", "First bidder", "\"By default\" must bid 14 or more.", "Always forced to bid. Cannot pass.", "To confirm that it is not optional."],
 ["D8", "Partner of a Stage 1 bid of 20 or more", "Only 14 to 19 is covered.", "Only pass.", "To confirm."],
 ["D9", "Minimum overcall", "Overcall 22 to 27 (SRD: to 28).", "22 to 27 and above the Stage 1 bid (after 24, the minimum is 25). 28 is reached only by Single Hand.", "To confirm."],
 ["D10", "Overcall scoring", "Document A: 22 to 27, +2 / +3; 28 unspecified. SRD: tiered, +3 from 25.", "Tiered: 22 to 24 pays +2 when made; 25 to 27 pays +3. A missed overcall pays +3.", "SRD-only detail adopted."],
 ["D11", "Multiple bids per stage", "A setting for multiple bids is requested.", "Not built. Only one turn per player per stage.", "Not built."],
 ["D12", "Dealer rotation", "Document A: silent. SRD: rotates; same dealer after a redeal.", "The first dealer is random, then it moves one seat each round. A redeal keeps the dealer.", "Follows the SRD."],
 ["D13", "Warnings at 13 and 14", "A one-line mention; the rule content is unknown.", "A \"2 to win\" / \"1 to win\" chip and a message. Nothing else happens.", "To confirm."],
 ["D14", "Pair (King and Queen of trump)", "Not in the written rules.", "An earlier build had it. It was removed completely.", "Product owner decided."],
 ["D15", "Extra house-rule options", "Not in the written rules.", "Minimum bid 15 or 16 and \"May cut\" (preset Relaxed) exist as player options.", "App-only options."],
 ["D16", "Redeal timing", "Three conditions; timing not stated (SRD: after the final trump for the third).", "Four Jacks and zero-point hand checked after the second deal. All eight trumps checked once the final trump is set.", "Follows the SRD."],
 ["D17", "Bidder leading the trump", "Document A: cannot lead hidden trump. One SRD line says the opposite.", "Cannot lead it unless holding only trump.", "Follows Document A."],
]
table(["No.", "Topic", "Written rule", "What the app does", "Status"], DIFF, widths=[0.06, 0.15, 0.24, 0.32, 0.23], small=True)

h2("Pending clarifications")
p("The questions below should be put to the rule owner. The first eleven are the ones already on the project's \"rules check for colleague\" sheet. Each has a current behaviour that the player sees today.")
table(["No.", "Question", "How the app plays it now"],
      [["1", "Single Hand: is the caller's partner out of play (as written), or may the partner play without winning a trick?", "The partner plays but must not win a trick."],
       ["2", "Does the Stage 1 winner get a turn in Stage 2, and may they call Single Hand?", "Yes to both."],
       ["3", "Is the first bidder always forced to bid at least 14?", "Yes. Nobody can open with a pass."],
       ["4", "A partner holds a Stage 1 bid of 20 or more: may you bid?", "No. Pass only."],
       ["5", "Does only a Stage 2 overcall (not the Stage 1 bid) hold the partner back in Stage 2?", "Yes."],
       ["6", "Must an overcall beat the Stage 1 bid?", "Yes. After a bid of 27, only Single Hand is left."],
       ["7", "A trump-suit card discarded before the trump is asked for: does it count?", "No. It is only a discard."],
       ["8", "No Jack discards: which hands may discard a Jack, and what do players who do not know the trump see?", "Section 4.6: players who do not know the trump may not discard a Jack at all."],
       ["9", "What does the bidder play on trick 8 if the trump was never asked for?", "The face-down card, which shows the trump."],
       ["10", "Warnings at 13 and 14: is it only a message, or a rule (for example a call that must be made)?", "A chip and a message only."],
       ["11", "Does the deal pass one seat each round, and does a cancelled deal keep the dealer?", "Yes to both."],
       ["12", "What should a Stage 2 bid of 28 score? Is a multiple-bid mode wanted?", "Not possible / not built."],
       ["13", "Should \"Relaxed\" (minimum bid 15, May cut) stay as a preset?", "It is available today."]],
      widths=[0.07, 0.55, 0.38], small=True)

h2("Implemented, pending and planned")
table(["Area", "Status", "Notes"],
      [["Core rules (deal, two-stage bidding, hidden trump, overcall, Single Hand, tricks, scoring, redeal)", "Implemented", "Covered by automated tests. Played on a phone during this review."],
       ["Single Round and Multi Round, three difficulty levels, four themes, house rules", "Implemented", ""],
       ["Welcome flow, age limits, privacy items", "Implemented", "The Privacy Policy and Terms of Use links are placeholders (example.com). A real policy page is still to be published. A draft is in Docs/privacy. A Terms of Use text is not yet written."],
       ["Same Wi-Fi tables, online tables, quick chat, share code", "Implemented, device tests pending", "Tested by automated tests and in the editor. A test with two or more phones (same Wi-Fi, and online on different networks) is still to be done."],
       ["Latest rule fixes (hidden trump discard) and a shorter online host dialog", "Built, not in the installed build", "The screenshots in this document come from the build installed on 18 December. A new build is needed to include these two later changes."],
       ["Online service rules and costs", "Pending", "The database security rules are prepared in the project but must be published in the Firebase console. The service is on the free plan."],
       ["Monetization: entry charge for online hosts, coins, rewarded ads, Remove Ads, interstitial ads", "Planned", "A first version of the economy is built on a separate branch of the project. It is not in the released game. The numbers in the plan (free games per day, coin prices) are proposals."],
       ["Post-game review panel, stronger Expert play (more simulation), difficulty row in Settings", "Planned", ""],
       ["iOS", "Planned", "Android only for now. Sharing, privacy manifest and local network text are not done for iOS."],
       ["Store readiness (target Android level, signed app bundle, store data-safety form)", "Planned", ""]],
      widths=[0.4, 0.2, 0.4], status_col=1, small=True)

# =============================================================== APPENDICES
h1("Appendix A: Screenshots")
p("Almost all pictures in this document were taken directly from the game running on an Android phone (1080 x 2340 pixels) over a debugging connection, while playing real rounds against the computer. "
  "The black camera strip at the top of each capture was trimmed. No picture is drawn or generated. The two diagrams (the table seating and the flow of a round) and the numbers on the annotated table are the only added graphics.")
table(["Where captured", "Pictures"],
      [["Real Android phone", "Start screen, Choose your game, first four cards, bidding, trump choice, second deal, Stage 2 (overcall and Single Hand), tricks, Ask for trump and its pop-up, result dialogs for a lost round and a failed Single Hand, menu, Leave question, How to play, House rules, Settings, profile, Play together, host table, Join, and the four themes."],
       ["Unity editor at phone size (sample values)", "The three Welcome screens, the quick-chat panel, the redeal pop-up, and the \"Round won\", \"Round lost\" and \"Match won\" dialogs. They are shown by the editor's design-check tool, so their numbers are examples."]],
      widths=[0.3, 0.7])
h3("Screens that could not be captured")
ul("A **Single Round result** dialog (the Multi Round and Single Hand results were captured).",
   "The **online host** table with a live room code, because it would open a real room on the online service.",
   "The **table waiting, ready, drop-out and closed** screens for friends (they need at least two phones).",
   "The first-run Welcome screens **on the phone** (they appear only once; the editor versions are shown).",
   "The **Coins** pages and ad screens for monetization (not released).")
h1("Appendix B: Sources")
ul("Docs/28-rules-gap-analysis.md: comparison of the colleague's rules with an earlier build.",
   "Docs/rules-check-for-colleague.md: eleven points to confirm.",
   "Docs/jack-discard-cases.md and Docs/bidding-rules-review.html: worked cases and review sheet for the Jack rule and the bidding rules.",
   "Docs/single-round-rules-baseline.html and Docs/difficulty.md: Single Round baseline and computer levels.",
   "Docs/online-multiplayer-plan.md, Docs/PHASE1.md, Docs/firebase and Docs/monetization: multiplayer, online service and monetization plans.",
   "Source code in Assets/_Game28/Scripts (rules in Core/Round.cs, Core/Cards.cs, Core/RuleSet.cs, Core/Match.cs; screens in Game/).")
