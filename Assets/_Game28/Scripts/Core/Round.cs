using System;
using System.Collections.Generic;
using System.Linq;

namespace Game28.Core
{
    public enum RoundPhase
    {
        Bidding,
        ChoosingTrump,
        /// <summary>Stage 2: all eight cards are dealt and each player gets one chance to overcall (22 to 27) or call Thani.</summary>
        Overcall,
        Playing,
        Finished,
        /// <summary>The deal is invalid (see <see cref="Round.Invalid"/>). The same dealer deals again.</summary>
        Redeal
    }

    /// <summary>What the bidding team has promised to do: a Stage 1 bid, a Stage 2 overcall (22 to 27), or Thani (all eight tricks, alone, no trump).</summary>
    public enum Contract
    {
        Normal,
        Overcall,
        Thani
    }

    public enum InvalidDeal
    {
        None,
        /// <summary>A player holds all four Jacks.</summary>
        FourJacks,
        /// <summary>A player has no card points across all eight cards.</summary>
        ZeroPointHand,
        /// <summary>The bidding team holds all eight cards of the trump suit.</summary>
        AllTrumpsInBiddingTeam
    }

    /// <summary>The three invalid-deal rules. A round that fails one is cancelled and the same dealer deals again.</summary>
    public static class DealCheck
    {
        /// <summary>The two rules that only need the eight cards of each hand: four Jacks in one hand, or a hand with no card points.</summary>
        public static InvalidDeal CheckHands(IReadOnlyList<Card>[] hands)
        {
            foreach (var h in hands)
                if (h.Count(c => c.Rank == Rank.Jack) == 4) return InvalidDeal.FourJacks;
            foreach (var h in hands)
                if (h.Sum(c => c.Points) == 0) return InvalidDeal.ZeroPointHand;
            return InvalidDeal.None;
        }

        /// <summary>The third rule, which needs the final trump: the bidding team holds all eight cards of it.</summary>
        public static InvalidDeal CheckTrumps(IReadOnlyList<Card>[] hands, Suit trump, int biddingTeam)
        {
            int trumps = 0;
            for (int s = 0; s < hands.Length; s++)
                if (Seat.Team(s) == biddingTeam) trumps += hands[s].Count(c => c.Suit == trump);
            return trumps == 8 ? InvalidDeal.AllTrumpsInBiddingTeam : InvalidDeal.None;
        }

        public static InvalidDeal Check(IReadOnlyList<Card>[] hands, Suit trump, int biddingTeam)
        {
            var first = CheckHands(hands);
            return first != InvalidDeal.None ? first : CheckTrumps(hands, trump, biddingTeam);
        }
    }

    /// <summary>One bidding turn in Stage 1, as everybody at the table saw it.</summary>
    public readonly struct BidEntry
    {
        public readonly int Seat;
        /// <summary>The bid, or 0 for a pass.</summary>
        public readonly int Amount;
        /// <summary>The highest bid standing when the seat acted (0 before the first bid).</summary>
        public readonly int Level;
        /// <summary>The opening bid, which the first player cannot pass. It says nothing about their hand.</summary>
        public readonly bool Forced;
        /// <summary>A pass by a seat that was allowed to bid. A seat that is not allowed to bid (its partner holds 20 or more) says nothing by passing.</summary>
        public readonly bool Free;

        public BidEntry(int seat, int amount, int level, bool forced, bool free)
        {
            Seat = seat;
            Amount = amount;
            Level = level;
            Forced = forced;
            Free = free;
        }

        public bool IsPass => Amount == 0;
    }

    public readonly struct PlayedCard
    {
        public readonly int Seat;
        public readonly Card Card;
        /// <summary>
        /// The trump was already shown when this card was played. A trump-suit card played before that (a player who could not follow suit and
        /// discarded it without asking for the trump) is only a discard, even if the trump is shown later in the same trick: it cannot win.
        /// </summary>
        public readonly bool Live;

        public PlayedCard(int seat, Card card, bool live = true)
        {
            Seat = seat;
            Card = card;
            Live = live;
        }
    }

    public readonly struct LegalMoves
    {
        /// <summary>The cards the player may play right now.</summary>
        public readonly Card[] Cards;
        /// <summary>
        /// True when the player cannot follow suit and the trump is still hidden. They may then ask for it to be shown,
        /// or play (discard) a card without asking. The choice is theirs.
        /// </summary>
        public readonly bool CanAskTrump;

        public LegalMoves(Card[] cards, bool canAskTrump)
        {
            Cards = cards;
            CanAskTrump = canAskTrump;
        }
    }

    public readonly struct PlayOutcome
    {
        public readonly bool TrickComplete;
        public readonly int TrickWinner;
        public readonly int TrickPoints;
        public readonly bool RoundOver;
        /// <summary>The four cards of the finished trick in play order, or null if the trick is still open.</summary>
        public readonly PlayedCard[] Trick;
        /// <summary>True when this card was the bidder's face-down trump card, played as their last card, so the trump is now shown.</summary>
        public readonly bool RevealedTrump;

        public PlayOutcome(bool trickComplete, int trickWinner, int trickPoints, bool roundOver, PlayedCard[] trick, bool revealedTrump = false)
        {
            TrickComplete = trickComplete;
            TrickWinner = trickWinner;
            TrickPoints = trickPoints;
            RoundOver = roundOver;
            Trick = trick;
            RevealedTrump = revealedTrump;
        }
    }

    public readonly struct RoundResult
    {
        public readonly int BidderSeat;
        public readonly int Bid;
        public readonly int Target;
        public readonly int BidderTeamPoints;
        public readonly bool BidMade;
        /// <summary>Which promise was made: a Stage 1 bid, a Stage 2 overcall or Thani.</summary>
        public readonly Contract Contract;
        /// <summary>Tricks the bidding team took. Thani is made only with all eight.</summary>
        public readonly int BidderTeamTricks;

        public RoundResult(int bidderSeat, int bid, int target, int bidderTeamPoints, Contract contract = Contract.Normal, int bidderTeamTricks = 0)
        {
            BidderSeat = bidderSeat;
            Bid = bid;
            Target = target;
            BidderTeamPoints = bidderTeamPoints;
            Contract = contract;
            BidderTeamTricks = bidderTeamTricks;
            BidMade = contract == Contract.Thani ? bidderTeamTricks == Round.TotalTricks : bidderTeamPoints >= target;
        }

        public int BidderTeam => Seat.Team(BidderSeat);

        /// <summary>The team that scores game points: the bidders if they made the bid, otherwise their opponents.</summary>
        public int ScoringTeam => BidMade ? BidderTeam : 1 - BidderTeam;

        /// <summary>
        /// Game points the scoring team gets. A missed bid is never a negative score: the opponents gain points instead.
        /// The call is judged by the bid that was made.
        /// </summary>
        public int GamePointsAwarded => BidMade ? Scoring.ForMade(Contract, Bid) : Scoring.ForMissed(Contract, Bid);
    }

    /// <summary>The house scoring table: a Stage 1 bid, a Stage 2 overcall and Thani.</summary>
    public static class Scoring
    {
        /// <summary>From this bid up, the stakes are higher.</summary>
        public const int HighBidFrom = 20;
        /// <summary>A Stage 2 overcall from this bid up pays one more game point when made.</summary>
        public const int HighOvercallFrom = 25;

        public static bool IsHigh(int bid) => bid >= HighBidFrom;

        /// <summary>Game points the bidding team gets for making a Stage 1 bid: 14 to 19 pays 1, 20 and above pays 2.</summary>
        public static int ForMade(int bid) => IsHigh(bid) ? 2 : 1;

        /// <summary>Game points the opponents get when a Stage 1 bid is missed: 14 to 19 pays 2, 20 and above pays 3.</summary>
        public static int ForMissed(int bid) => IsHigh(bid) ? 3 : 2;

        /// <summary>Making the call: Stage 1 as above, an overcall pays 2 (3 from 25), Thani pays 3.</summary>
        public static int ForMade(Contract contract, int bid)
        {
            switch (contract)
            {
                case Contract.Overcall: return bid >= HighOvercallFrom ? 3 : 2;
                case Contract.Thani: return 3;
                default: return ForMade(bid);
            }
        }

        /// <summary>Missing the call, paid to the opponents: Stage 1 as above, an overcall pays 3, Thani pays 4.</summary>
        public static int ForMissed(Contract contract, int bid)
        {
            switch (contract)
            {
                case Contract.Overcall: return 3;
                case Contract.Thani: return 4;
                default: return ForMissed(bid);
            }
        }
    }

    /// <summary>
    /// The house rule "No Jack discards", for a player who cannot follow the led suit. A Jack is the most valuable card, so it is not thrown away lightly:
    /// <list type="bullet">
    /// <item>A hand of nothing but Jacks may play any of them, so a hand is never stuck.</item>
    /// <item>While the trump is hidden, only the bidder knows it. Every other player may not discard a Jack at all, so what the game allows never
    /// depends on (and never gives away) the trump.</item>
    /// <item>A player who knows the trump (the bidder while it is hidden, everybody once it is shown) may discard a Jack of another suit only when the
    /// hand also holds a trump card. The Jack of trump is not discarded while the trump is hidden; once it is shown, playing a trump is a cut, not
    /// a discard, so it is always allowed.</item>
    /// </list>
    /// Every other card is always allowed.
    /// </summary>
    public static class JackRule
    {
        public static Card[] Discards(IReadOnlyList<Card> hand, Suit trump, bool trumpRevealed, bool knowsTrump)
        {
            if (hand.All(c => c.Rank == Rank.Jack)) return hand.ToArray();
            bool holdsTrump = knowsTrump && hand.Any(c => c.Suit == trump);
            return hand.Where(c => c.Rank != Rank.Jack || MayGo(c, trump, trumpRevealed, knowsTrump, holdsTrump)).ToArray();
        }

        static bool MayGo(Card jack, Suit trump, bool trumpRevealed, bool knowsTrump, bool holdsTrump)
        {
            if (!knowsTrump) return false;
            return jack.Suit == trump ? trumpRevealed : holdsTrump;
        }
    }

    public static class Trick
    {
        /// <summary>
        /// Index of the winning card. The highest card of the lead suit wins, unless the trump has been
        /// revealed and someone played one, in which case the highest trump wins. A trump-suit card played before the trump was shown is a
        /// plain discard (see <see cref="PlayedCard.Live"/>) and takes no part in that, unless trump was the suit led.
        /// </summary>
        public static int Winner(IReadOnlyList<PlayedCard> cards, Suit trump, bool trumpRevealed)
        {
            Suit lead = cards[0].Card.Suit;
            bool cut = false;
            if (trumpRevealed)
                for (int i = 0; i < cards.Count; i++)
                    if (cards[i].Card.Suit == trump && cards[i].Live) { cut = true; break; }
            Suit winning = cut ? trump : lead;

            int best = -1, bestIndex = 0;
            for (int i = 0; i < cards.Count; i++)
            {
                var c = cards[i].Card;
                bool counts = c.Suit != trump || cards[i].Live || lead == trump; // a discarded trump card cannot win
                if (c.Suit == winning && counts && c.Strength > best)
                {
                    best = c.Strength;
                    bestIndex = i;
                }
            }
            return bestIndex;
        }

        public static int Points(IReadOnlyList<PlayedCard> cards)
        {
            int sum = 0;
            for (int i = 0; i < cards.Count; i++) sum += cards[i].Card.Points;
            return sum;
        }
    }

    /// <summary>
    /// One deal of 28, from the first four cards to the last trick. This class knows every hand, so on a
    /// server it is the single source of truth. A client must never be shown another player's cards or
    /// the hidden trump before it is revealed.
    /// </summary>
    public sealed class Round
    {
        public const int CardsPerHand = 8;
        public const int FirstDeal = 4;
        public const int TotalTricks = 8;
        public const int MaxBid = 28;
        public const int NoBid = -1;
        public const int PassBid = 0;

        readonly List<Card>[] hands = new List<Card>[Seat.Count];
        readonly Card[][] firstFour = new Card[Seat.Count][];
        readonly int[] bids = { NoBid, NoBid, NoBid, NoBid };
        readonly int[] bidOrder = new int[Seat.Count];
        readonly List<PlayedCard> trick = new List<PlayedCard>(4);
        readonly Card[][] allEight = new Card[Seat.Count][];
        readonly int[] overcalls = { NoBid, NoBid, NoBid, NoBid };
        readonly List<int> overcallOrder = new List<int>(3);
        int bidTurn;          // the seat whose turn it is to bid
        int bidTurns;         // turns taken so far (the first turn cannot be a pass)
        readonly List<int> bidQueue = new List<int>(4);       // the seats still to bid, in the order they will act
        readonly bool[] bidDeferred = new bool[Seat.Count];   // the seat's turn has been put back once already (see SettleBidTurn)
        readonly bool[] overcallDeferred = new bool[Seat.Count];
        int overcallHolder = -1;   // the seat holding the highest Stage 2 overcall, or -1 while there is none (the Stage 1 bid does not limit anyone in Stage 2)
        readonly bool[] hasBid = new bool[Seat.Count]; // the seat has made a Stage 1 bid at some point (even if it later passed)
        int overcallIndex;
        int mustCutSeat = -1;
        bool secondDealt;
        Card? hiddenCard;

        /// <summary>A Stage 2 overcall starts here.</summary>
        public const int OvercallFrom = 22;
        /// <summary>The highest overcall; above it only Thani is left.</summary>
        public const int OvercallMax = 27;
        /// <summary>Stored as a seat's Stage 2 answer when it called Thani.</summary>
        public const int ThaniCall = 99;

        public RuleSet Rules { get; }
        /// <summary>The promise being played: the Stage 1 bid, a Stage 2 overcall or Thani. Settled when Stage 2 ends.</summary>
        public Contract Contract { get; private set; }
        /// <summary>Who won the Stage 1 bidding, and with what, even after an overcall has taken over.</summary>
        public int Stage1Bidder { get; private set; } = -1;
        public int Stage1Bid { get; private set; }
        /// <summary>Thani: the caller, who must win all eight tricks. Their partner plays too, but must not win a trick either. -1 otherwise.</summary>
        public int ThaniSeat { get; private set; } = -1;
        /// <summary>A seat whose cards are out of play. Nobody sits out any more (in Thani the partner plays, it just may not win a trick), so this stays -1.</summary>
        public int SitOutSeat { get; private set; } = -1;
        public bool IsThani => Contract == Contract.Thani;
        /// <summary>True once an overcall or Thani has sent the Stage 1 trump card back to its owner's hand.</summary>
        public bool TrumpCancelled { get; private set; }
        /// <summary>Why the deal was cancelled, when <see cref="Phase"/> is Redeal.</summary>
        public InvalidDeal Invalid { get; private set; }
        /// <summary>The bidder's face-down trump card. It is out of their hand until the trump is shown. Never show it to other players.</summary>
        public Card? HiddenTrumpCard => hiddenCard;
        /// <summary>The card the bidder laid face down as trump, kept after it is shown. Everyone may see it once <see cref="TrumpRevealed"/> is true, and nobody before.</summary>
        public Card? TrumpCard { get; private set; }
        public int Dealer { get; }
        public RoundPhase Phase { get; private set; }

        // Bidding
        public int HighBid { get; private set; }
        public int HighBidder { get; private set; } = -1;

        // Trump and play
        public Suit Trump { get; private set; }
        public bool TrumpRevealed { get; private set; }
        public int TurnSeat { get; private set; } = -1;
        public int Target { get; private set; }
        public int TricksPlayed { get; private set; }
        public int[] Points { get; } = new int[2];
        public int[] TricksWon { get; } = new int[2];
        public RoundResult Result { get; private set; }

        /// <summary>
        /// The team that is already sure to take this round's game points, or -1 while the round is still open: the bidding team once it has its
        /// target, or the other team once the bid can no longer be made. Card points only go up, so what is decided now cannot change.
        /// </summary>
        public int DecidedTeam
        {
            get
            {
                if (Phase != RoundPhase.Playing || IsThani) return -1; // Thani is not counted in card points: it ends the moment a trick is lost
                int bidders = BidderTeam;
                int remaining = Deck.TotalPoints - Points[0] - Points[1];
                if (Points[bidders] >= Target) return bidders;
                if (Points[bidders] + remaining < Target) return 1 - bidders;
                return -1;
            }
        }

        public Round(RuleSet rules, int dealer, Card[][] dealt)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            if (dealer < 0 || dealer >= Seat.Count) throw new ArgumentOutOfRangeException(nameof(dealer));
            if (dealt == null || dealt.Length != Seat.Count) throw new ArgumentException("Four hands are required.", nameof(dealt));

            var seen = new HashSet<Card>();
            for (int s = 0; s < Seat.Count; s++)
            {
                if (dealt[s] == null || dealt[s].Length != CardsPerHand)
                    throw new ArgumentException("Each hand needs eight cards.", nameof(dealt));
                foreach (var c in dealt[s])
                    if (!seen.Add(c)) throw new ArgumentException("Duplicate card " + c, nameof(dealt));
            }

            Rules = rules.Clone();
            Dealer = dealer;
            for (int s = 0; s < Seat.Count; s++)
            {
                hands[s] = new List<Card>(dealt[s]);
                allEight[s] = dealt[s].ToArray();
                firstFour[s] = dealt[s].Take(FirstDeal).ToArray();
                bidOrder[s] = (dealer + 1 + s) & 3;
            }
            Phase = RoundPhase.Bidding;
            bidQueue.AddRange(bidOrder);
            bidTurn = bidQueue[0];
        }

        // ---------------------------------------------------------------- bidding

        public IReadOnlyList<int> BidOrder => bidOrder;
        public int BidOf(int seat) => bids[seat];
        readonly List<BidEntry> bidLog = new List<BidEntry>();
        /// <summary>Every Stage 1 bid and pass so far, in order. Public information: the computer players read it to judge their partner and opponents.</summary>
        public IReadOnlyList<BidEntry> BidLog => bidLog;
        public int BidTurn => Phase == RoundPhase.Bidding ? bidTurn : -1;
        /// <summary>The lowest bid anybody could make right now. Use <see cref="MinimumBidFor"/> for a particular seat: a partner may have less room.</summary>
        public int MinimumBid => Math.Max(Rules.MinBid, HighBid + 1);
        public int BidderTeam => HighBidder < 0 ? -1 : Seat.Team(HighBidder);

        /// <summary>The seat's own partner holds the highest bid, so the seat may not casually raise it.</summary>
        public bool PartnerHoldsBid(int seat) => HighBidder >= 0 && Seat.Partner(HighBidder) == seat;

        /// <summary>
        /// The lowest bid this seat may make in Stage 1. Over its own partner's bid (14 to 19) it must jump to 20 or more, and over a partner's
        /// bid of 20 or more it may not bid at all (int.MaxValue). Once an opponent has overcalled, the partner is the holder no more and is free.
        /// </summary>
        public int MinimumBidFor(int seat)
        {
            int min = MinimumBid;
            if (Phase == RoundPhase.Bidding && PartnerHoldsBid(seat))
                return HighBid >= Scoring.HighBidFrom ? int.MaxValue : Math.Max(min, Scoring.HighBidFrom);
            return min;
        }

        public bool CanBid(int seat) => Phase == RoundPhase.Bidding && seat == BidTurn && MinimumBidFor(seat) <= MaxBid;

        public bool CanPass(int seat)
        {
            if (Phase != RoundPhase.Bidding || seat != BidTurn) return false;
            // the player to the dealer's right opens the bidding and cannot pass, so a round always has a bidder
            return bidTurns > 0;
        }

        public bool TryBid(int seat, int amount)
        {
            if (!CanBid(seat) || amount < MinimumBidFor(seat) || amount > MaxBid) return false;
            bidLog.Add(new BidEntry(seat, amount, HighBid, bidTurns == 0, false));
            bids[seat] = amount;
            hasBid[seat] = true;
            HighBid = amount;
            HighBidder = seat;
            AdvanceBidding();
            return true;
        }

        public bool TryPass(int seat)
        {
            if (!CanPass(seat)) return false;
            bidLog.Add(new BidEntry(seat, 0, HighBid, false, CanBid(seat)));
            bids[seat] = PassBid;
            AdvanceBidding();
            return true;
        }

        /// <summary>
        /// Single call: every player has exactly one turn, in order from the player to the dealer's right. The one exception is a player whose own
        /// partner holds the highest bid when their turn comes: they wait until the players after them have acted, so they can answer if an opponent
        /// outbids their partner (see <see cref="SettleBidTurn"/>). The bidding ends when everyone has had their turn.
        /// </summary>
        void AdvanceBidding()
        {
            bidTurns++;
            bidQueue.RemoveAt(0);
            if (bidQueue.Count == 0)
            {
                Phase = RoundPhase.ChoosingTrump;
                return;
            }
            SettleBidTurn();
        }

        /// <summary>Puts a turn back to the end of the line when the seat's partner holds the highest bid and somebody else is still to act. Once only.</summary>
        void SettleBidTurn()
        {
            while (bidQueue.Count > 1 && PartnerHoldsBid(bidQueue[0]) && !bidDeferred[bidQueue[0]])
            {
                int seat = bidQueue[0];
                bidDeferred[seat] = true;
                bidQueue.RemoveAt(0);
                bidQueue.Add(seat);
            }
            bidTurn = bidQueue[0];
        }

        // ------------------------------------------------------------------ trump

        /// <summary>The cards the bidder may lay face down now: their first four in Stage 1, all eight after an overcall.</summary>
        public IReadOnlyList<Card> TrumpChoices(int seat) => secondDealt ? (IReadOnlyList<Card>)hands[seat] : firstFour[seat];

        /// <summary>The bidder places one card of the chosen suit face down. Here it is their lowest card of that suit.</summary>
        public bool TrySetTrump(int seat, Suit suit)
        {
            if (Phase != RoundPhase.ChoosingTrump || seat != HighBidder) return false;
            var inSuit = TrumpChoices(seat).Where(c => c.Suit == suit).ToList();
            if (inSuit.Count == 0) return false;
            return TrySetTrump(seat, inSuit.OrderBy(c => c.Strength).First());
        }

        /// <summary>
        /// The bidder places this card face down; its suit is the trump. In Stage 1 it is one of the first four, and the bidding moves on to the
        /// overcall round. After an overcall it is one of the new bidder's eight, and play starts.
        /// </summary>
        public bool TrySetTrump(int seat, Card card)
        {
            if (Phase != RoundPhase.ChoosingTrump || seat != HighBidder) return false;
            if (!TrumpChoices(seat).Contains(card)) return false;
            bool stage1 = !secondDealt;
            Trump = card.Suit;
            Target = HighBid;
            hands[seat].Remove(card);
            hiddenCard = card;
            TrumpCard = card;

            if (stage1)
            {
                // the other four cards are dealt now: the deal can be checked against the rules that need no trump
                Stage1Bidder = seat;
                Stage1Bid = HighBid;
                secondDealt = true;
                Invalid = DealCheck.CheckHands(allEight);
                if (Invalid != InvalidDeal.None)
                {
                    Phase = RoundPhase.Redeal;
                    return true;
                }
                OpenOvercall();
                return true;
            }
            BeginPlay();
            return true;
        }

        /// <summary>Starts play with the trump set: the one rule that needs the final trump is checked, then the first player leads.</summary>
        void BeginPlay()
        {
            Invalid = DealCheck.CheckTrumps(allEight, Trump, BidderTeam);
            if (Invalid != InvalidDeal.None)
            {
                Phase = RoundPhase.Redeal;
                return;
            }
            Phase = RoundPhase.Playing;
            TurnSeat = Seat.Next(Dealer);
        }

        // ------------------------------------------------------------ stage 2: overcall and Thani

        void OpenOvercall()
        {
            Phase = RoundPhase.Overcall;
            overcallOrder.Clear();
            overcallOrder.AddRange(bidOrder); // everyone, the Stage 1 winner too: same order as Stage 1, from the dealer's right
            overcallIndex = 0;
            overcallHolder = -1;
            TurnSeat = -1;
            SettleOvercallTurn();
        }

        /// <summary>The seats in Stage 2 order. A seat may be left out of its turn (see <see cref="SettleOvercallTurn"/>); it then has no answer.</summary>
        public IReadOnlyList<int> OvercallOrder => overcallOrder;
        /// <summary>A seat's Stage 2 answer: <see cref="NoBid"/> not asked yet (or skipped), <see cref="PassBid"/>, an amount 22 to 27, or <see cref="ThaniCall"/>.</summary>
        public int OvercallOf(int seat) => overcalls[seat];
        public int OvercallTurn => Phase == RoundPhase.Overcall ? overcallOrder[overcallIndex] : -1;
        public int MinimumOvercallFor(int seat) => Math.Max(Rules.OvercallFloor, HighBid + 1);

        /// <summary>The seat's own partner holds the highest Stage 2 overcall. Only an overcall counts here, not the Stage 1 bid.</summary>
        public bool PartnerHoldsOvercall(int seat) => overcallHolder >= 0 && Seat.Partner(overcallHolder) == seat;

        /// <summary>Whether the seat is held back by its partner's bid: the Stage 1 bid in Stage 1, the highest overcall in Stage 2.</summary>
        public bool IsPartnerLocked(int seat) => Phase == RoundPhase.Overcall ? PartnerHoldsOvercall(seat) : PartnerHoldsBid(seat);

        /// <summary>
        /// Stage 2 is one turn each, in the Stage 1 order, and the Stage 1 winner has a turn too. A seat whose partner holds the highest overcall at its
        /// turn waits until the seats after it have answered. If its partner still holds the top overcall by then, it still has its turn, but may only
        /// pass or call Single Hand: it cannot bid higher than its own teammate.
        /// </summary>
        void SettleOvercallTurn()
        {
            while (overcallIndex < overcallOrder.Count)
            {
                int seat = overcallOrder[overcallIndex];
                if (PartnerHoldsOvercall(seat) && !overcallDeferred[seat] && overcallIndex < overcallOrder.Count - 1)
                {
                    overcallDeferred[seat] = true;
                    overcallOrder.RemoveAt(overcallIndex);
                    overcallOrder.Add(seat);
                    continue;
                }
                return;
            }
            FinishOvercall();
        }

        /// <summary>A seat may overcall unless its own partner holds the highest overcall (it may then only pass or call Single Hand), and unless nothing is left between the current bid and 27.</summary>
        public bool CanOvercall(int seat) =>
            Phase == RoundPhase.Overcall && seat == OvercallTurn && !PartnerHoldsOvercall(seat) && MinimumOvercallFor(seat) <= OvercallMax;

        public bool CanPassOvercall(int seat) => Phase == RoundPhase.Overcall && seat == OvercallTurn;

        /// <summary>
        /// Single Hand may be called on a seat's Stage 2 turn by a player who made no bid, by the Stage 1 winner, and by the partner of the player
        /// holding the highest overcall (who may not bid higher but may call it).
        /// </summary>
        public bool CanCallThani(int seat) =>
            Phase == RoundPhase.Overcall && seat == OvercallTurn && (!hasBid[seat] || seat == Stage1Bidder || PartnerHoldsOvercall(seat));

        public bool TryOvercall(int seat, int amount)
        {
            if (!CanOvercall(seat) || amount < MinimumOvercallFor(seat) || amount > OvercallMax) return false;
            CancelHiddenTrump();
            overcalls[seat] = amount;
            overcallHolder = seat;
            HighBid = amount;
            HighBidder = seat;
            Contract = Contract.Overcall;
            AdvanceOvercall();
            return true;
        }

        public bool TryPassOvercall(int seat)
        {
            if (!CanPassOvercall(seat)) return false;
            overcalls[seat] = PassBid;
            AdvanceOvercall();
            return true;
        }

        /// <summary>
        /// The caller must win all eight tricks, with no trump. Everybody plays, the caller's partner included, and the round is lost the moment
        /// anyone else takes a trick, the partner too. Nothing outranks it, so Stage 2 ends.
        /// </summary>
        public bool TryCallThani(int seat)
        {
            if (!CanCallThani(seat)) return false;
            CancelHiddenTrump();
            overcalls[seat] = ThaniCall;
            HighBid = MaxBid;
            HighBidder = seat;
            Contract = Contract.Thani;
            ThaniSeat = seat;
            Trump = default;
            FinishOvercall();
            return true;
        }

        /// <summary>The first overcall (or Thani) cancels the Stage 1 trump: its card goes back to its owner's hand.</summary>
        void CancelHiddenTrump()
        {
            if (!hiddenCard.HasValue) return;
            ReturnHiddenCard();
            TrumpCard = null;
            TrumpCancelled = true;
        }

        void AdvanceOvercall()
        {
            overcallIndex++;
            SettleOvercallTurn();
        }

        void FinishOvercall()
        {
            switch (Contract)
            {
                case Contract.Thani:
                    Target = Deck.TotalPoints;
                    Phase = RoundPhase.Playing;
                    TurnSeat = ThaniSeat; // the caller starts the first trick, and then leads every trick he wins (he must win them all)
                    break;
                case Contract.Overcall:
                    Phase = RoundPhase.ChoosingTrump; // the new bidder lays their own card face down, from all eight
                    TurnSeat = -1;
                    break;
                default:
                    BeginPlay(); // nobody overcalled: the Stage 1 contract and its trump stand
                    break;
            }
        }

        /// <summary>The seat after this one (a seat that sits out would be skipped; none does now).</summary>
        int NextActive(int seat)
        {
            int next = Seat.Next(seat);
            return next == SitOutSeat ? Seat.Next(next) : next;
        }

        /// <summary>Players in each trick: four.</summary>
        public int PlayersInTrick => SitOutSeat >= 0 ? 3 : 4;

        // ------------------------------------------------------------------ hands

        /// <summary>The cards a player can currently see: the first four until the other four are dealt, then the cards still held.</summary>
        public IReadOnlyList<Card> VisibleHand(int seat) =>
            (secondDealt || Phase == RoundPhase.Playing || Phase == RoundPhase.Finished) ? (IReadOnlyList<Card>)hands[seat] : firstFour[seat];

        public IReadOnlyList<Card> FirstFour(int seat) => firstFour[seat];

        public int FirstFourPoints(int seat) => firstFour[seat].Sum(c => c.Points);

        /// <summary>Every card of the seat as dealt (all eight), for the computer players' Stage 2 decisions about their own hand.</summary>
        public IReadOnlyList<Card> AllCards(int seat) => allEight[seat];

        public int CardsLeft(int seat) => !secondDealt
            ? FirstDeal : hands[seat].Count + (hiddenCard.HasValue && seat == HighBidder ? 1 : 0);

        // ------------------------------------------------------------------- play

        public IReadOnlyList<PlayedCard> CurrentTrick => trick;

        /// <summary>Every card played so far in this round, in order. Anyone at the table has seen these, so a player may remember them.</summary>
        public IReadOnlyList<PlayedCard> PlayedLog => playedLog;
        readonly List<PlayedCard> playedLog = new List<PlayedCard>();

        /// <summary>Seat currently winning the open trick, or -1 if no card has been played yet.</summary>
        public int CurrentWinnerSeat => trick.Count == 0 ? -1 : trick[Trick.Winner(trick, Trump, TrumpRevealed)].Seat;

        public LegalMoves GetLegalMoves(int seat)
        {
            if (Phase != RoundPhase.Playing || seat != TurnSeat) return new LegalMoves(Array.Empty<Card>(), false);
            var hand = hands[seat];

            // Thani has no trump: follow the led suit if you can, otherwise play anything. Nothing to ask for, no Jack rule, no leading rule.
            // This holds for all four seats, the caller's partner included.
            if (IsThani)
            {
                if (trick.Count == 0) return new LegalMoves(hand.ToArray(), false);
                var following = hand.Where(c => c.Suit == trick[0].Card.Suit).ToArray();
                return new LegalMoves(following.Length > 0 ? following : hand.ToArray(), false);
            }

            // the bidder's last card is the face-down trump card, played on the eighth trick if nobody asked for it before
            if (hand.Count == 0 && hiddenCard.HasValue && seat == HighBidder)
                return new LegalMoves(new[] { hiddenCard.Value }, false);

            if (trick.Count == 0)
            {
                // While the trump is hidden the bidder may not lead its suit, unless they hold nothing else.
                if (!TrumpRevealed && seat == HighBidder)
                {
                    var others = hand.Where(c => c.Suit != Trump).ToArray();
                    if (others.Length > 0) return new LegalMoves(others, false);
                }
                return new LegalMoves(hand.ToArray(), false);
            }

            Suit lead = trick[0].Card.Suit;
            var follow = hand.Where(c => c.Suit == lead).ToArray();
            if (follow.Length > 0) return new LegalMoves(follow, false);

            if (!TrumpRevealed)
            {
                // Cannot follow, trump still hidden: discard any card, or ask for the trump to be shown. This holds for the bidder too: a bidder
                // who is void in the led suit may show their own face-down trump and cut with it (it comes back to their hand, and they must play a trump).
                return new LegalMoves(DiscardOptions(hand, seat == HighBidder), true);
            }

            if (Rules.MustCutAfterAsk && mustCutSeat == seat)
            {
                var trumps = hand.Where(c => c.Suit == Trump).ToArray();
                if (trumps.Length > 0) return new LegalMoves(trumps, false);
            }
            // the trump is known to everyone now, so the Jack rule is checked against it
            return new LegalMoves(DiscardOptions(hand, true), false);
        }

        /// <summary>The cards a player may play off-suit, by the "No Jack discards" house rule (see <see cref="JackRule"/>).</summary>
        Card[] DiscardOptions(List<Card> hand, bool knowsTrump) => JackRule.Discards(hand, Trump, TrumpRevealed, knowsTrump);

        public bool CanAskTrump(int seat) => GetLegalMoves(seat).CanAskTrump;

        /// <summary>A player who cannot follow suit may ask for the hidden trump to be shown. The card goes back to the bidder's hand.</summary>
        public bool TryAskTrump(int seat)
        {
            if (!CanAskTrump(seat)) return false;
            TrumpRevealed = true;
            mustCutSeat = seat;
            ReturnHiddenCard();
            return true;
        }

        void ReturnHiddenCard()
        {
            if (!hiddenCard.HasValue) return;
            hands[HighBidder].Add(hiddenCard.Value);
            hiddenCard = null;
        }

        public bool TryPlay(int seat, Card card, out PlayOutcome outcome)
        {
            outcome = default;
            var legal = GetLegalMoves(seat);
            if (!legal.Cards.Contains(card)) return false;

            // playing the face-down card (the bidder's last) turns it over
            bool revealedNow = hiddenCard.HasValue && card.Equals(hiddenCard.Value);
            if (revealedNow)
            {
                TrumpRevealed = true;
                ReturnHiddenCard();
            }

            hands[seat].Remove(card);
            trick.Add(new PlayedCard(seat, card, TrumpRevealed));
            playedLog.Add(new PlayedCard(seat, card, TrumpRevealed));
            if (mustCutSeat == seat) mustCutSeat = -1;

            if (trick.Count < PlayersInTrick)
            {
                TurnSeat = NextActive(seat);
                outcome = new PlayOutcome(false, -1, 0, false, null, revealedNow);
                return true;
            }

            var played = trick.ToArray();
            int winnerSeat = played[Trick.Winner(played, Trump, TrumpRevealed)].Seat;
            int pts = Trick.Points(played);
            int team = Seat.Team(winnerSeat);
            Points[team] += pts;
            TricksWon[team]++;
            TricksPlayed++;
            trick.Clear();
            TurnSeat = winnerSeat;

            // Thani is lost the moment anyone but the caller takes a trick (an opponent, or the caller's own partner), so the round ends there; otherwise it ends after the eighth trick
            bool thaniLost = IsThani && winnerSeat != ThaniSeat;
            bool over = TricksPlayed == TotalTricks || thaniLost;
            if (over)
            {
                Phase = RoundPhase.Finished;
                TurnSeat = -1;
                Result = new RoundResult(HighBidder, HighBid, Target, Points[BidderTeam], Contract, TricksWon[BidderTeam]);
            }
            outcome = new PlayOutcome(true, winnerSeat, pts, over, played, revealedNow);
            return true;
        }

        /// <summary>Would this card be winning the open trick if played now? A leading card always counts as winning.</summary>
        public bool WouldWin(int seat, Card card)
        {
            var list = new List<PlayedCard>(trick) { new PlayedCard(seat, card, TrumpRevealed) };
            return Trick.Winner(list, Trump, TrumpRevealed) == list.Count - 1;
        }
    }
}
