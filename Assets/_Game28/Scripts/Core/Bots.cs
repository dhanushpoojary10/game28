using System;
using System.Collections.Generic;
using System.Linq;

namespace Game28.Core
{
    /// <summary>
    /// A computer player. Implementations should only use their own cards and public information.
    /// The Round object holds every hand, so honesty here is by convention for now.
    /// </summary>
    public interface IBot
    {
        /// <summary>Returns 0 to pass, or the amount to bid.</summary>
        int ChooseBid(Round round, int seat);
        /// <summary>Stage 2: 0 to pass, an amount from 22 to 27 to overcall, or <see cref="Round.ThaniCall"/> to play alone for all eight tricks.</summary>
        int ChooseOvercall(Round round, int seat);
        Suit ChooseTrump(Round round, int seat);
        /// <summary>The card to lay face down as trump: one of the first four in Stage 1, one of all eight after an overcall.</summary>
        Card ChooseTrumpCard(Round round, int seat);
        /// <summary>Called when the player cannot follow suit with the trump hidden: ask for it, or discard instead.</summary>
        bool ShouldAskTrump(Round round, int seat);
        Card ChooseCard(Round round, int seat, IReadOnlyList<Card> legal);
    }

    public enum BotActionKind { Bid, Pass, ChooseTrump, AskTrump, PlayCard, Overcall, PassOvercall, CallThani }

    public readonly struct BotAction
    {
        public readonly BotActionKind Kind;
        public readonly int Seat;
        public readonly int Amount;
        public readonly Suit Suit;
        public readonly Card Card;
        public readonly PlayOutcome Outcome;

        public BotAction(BotActionKind kind, int seat, int amount = 0, Suit suit = default, Card card = default, PlayOutcome outcome = default)
        {
            Kind = kind;
            Seat = seat;
            Amount = amount;
            Suit = suit;
            Card = card;
            Outcome = outcome;
        }
    }

    /// <summary>
    /// Performs exactly one step for whichever seat is to act. The UI calls it once per animation beat,
    /// so a bot that must ask for the trump first does that in one call and plays its card in the next.
    /// </summary>
    public static class BotDriver
    {
        public static BotAction Act(Round round, IBot bot)
        {
            switch (round.Phase)
            {
                case RoundPhase.Bidding:
                {
                    int seat = round.BidTurn;
                    int amount = bot.ChooseBid(round, seat);
                    // a partner may have no room to raise (see Round.MinimumBidFor): the only move is then to pass
                    if ((amount <= 0 || !round.CanBid(seat)) && round.CanPass(seat))
                    {
                        Require(round.TryPass(seat), "pass");
                        return new BotAction(BotActionKind.Pass, seat);
                    }
                    amount = Math.Max(amount, round.MinimumBidFor(seat));
                    if (amount > Round.MaxBid)
                    {
                        Require(round.TryPass(seat), "pass");
                        return new BotAction(BotActionKind.Pass, seat);
                    }
                    Require(round.TryBid(seat, amount), "bid");
                    return new BotAction(BotActionKind.Bid, seat, amount);
                }
                case RoundPhase.Overcall:
                {
                    int seat = round.OvercallTurn;
                    int call = bot.ChooseOvercall(round, seat);
                    if (call == Round.ThaniCall && round.CanCallThani(seat))
                    {
                        Require(round.TryCallThani(seat), "call Thani");
                        return new BotAction(BotActionKind.CallThani, seat);
                    }
                    if (call >= Round.OvercallFrom && call != Round.ThaniCall && round.CanOvercall(seat))
                    {
                        int amount = Math.Max(call, round.MinimumOvercallFor(seat));
                        if (amount <= Round.OvercallMax)
                        {
                            Require(round.TryOvercall(seat, amount), "overcall");
                            return new BotAction(BotActionKind.Overcall, seat, amount);
                        }
                    }
                    Require(round.TryPassOvercall(seat), "pass the overcall");
                    return new BotAction(BotActionKind.PassOvercall, seat);
                }
                case RoundPhase.ChoosingTrump:
                {
                    int seat = round.HighBidder;
                    var card = bot.ChooseTrumpCard(round, seat);
                    Require(round.TrySetTrump(seat, card), "set trump");
                    return new BotAction(BotActionKind.ChooseTrump, seat, suit: card.Suit, card: card);
                }
                case RoundPhase.Playing:
                {
                    int seat = round.TurnSeat;
                    var legal = round.GetLegalMoves(seat);
                    if (legal.CanAskTrump && bot.ShouldAskTrump(round, seat))
                    {
                        Require(round.TryAskTrump(seat), "ask trump");
                        return new BotAction(BotActionKind.AskTrump, seat);
                    }
                    var card = bot.ChooseCard(round, seat, legal.Cards);
                    Require(round.TryPlay(seat, card, out var outcome), "play " + card);
                    return new BotAction(BotActionKind.PlayCard, seat, card: card, outcome: outcome);
                }
                default:
                    throw new InvalidOperationException("Nothing for a bot to do in phase " + round.Phase);
            }
        }

        static void Require(bool ok, string what)
        {
            if (!ok) throw new InvalidOperationException("Bot made an illegal move: " + what);
        }
    }

    /// <summary>
    /// A computer player. How well it plays comes from its <see cref="BotProfile"/> (the difficulty level); it follows the same rules as a
    /// person and works only from what a person at the table could see.
    /// </summary>
    public sealed class SimpleBot : IBot
    {
        readonly Random rng;

        public BotProfile Profile { get; }

        public SimpleBot(Random rng, BotProfile profile = null)
        {
            this.rng = rng ?? throw new ArgumentNullException(nameof(rng));
            Profile = profile ?? BotProfile.For(BotLevel.Intermediate);
        }

        public SimpleBot(Random rng, BotLevel level) : this(rng, BotProfile.For(level)) { }

        /// <summary>The numbers the bidding model runs on. Tests and tuning tools may swap them; the defaults are the fitted ones.</summary>
        public BidTuning Bidding { get => Profile.Bidding; set => Profile.Bidding = value; }

        /// <summary>0 to pass, or the bid. See <see cref="BidStrategy"/>.</summary>
        public int ChooseBid(Round round, int seat) =>
            Profile.Bid == BidStyle.Points ? BidStrategy.ChoosePoints(round, seat, Profile) : BidStrategy.Choose(round, seat, Bidding);

        /// <summary>
        /// Stage 2, with all eight cards in hand. A strong hand (many card points and a long suit headed by the Jack or the Nine) overcalls the
        /// lowest amount it may; Thani is called only with about seven sure tricks, which is rare. Beginners ask for more.
        /// </summary>
        public int ChooseOvercall(Round round, int seat)
        {
            var hand = round.AllCards(seat);
            if (round.CanCallThani(seat) && SureTricks(hand) >= Profile.ThaniSureTricks) return Round.ThaniCall;
            if (!round.CanOvercall(seat)) return 0;
            int min = round.MinimumOvercallFor(seat);
            int points = hand.Sum(c => c.Points);
            int length = Profile.OvercallSuitLength;
            bool longHeadedSuit = hand.GroupBy(c => c.Suit).Any(g => g.Count() >= length && g.Any(c => c.Rank == Rank.Jack || c.Rank == Rank.Nine));
            int needed = Profile.OvercallPoints + (min - Round.OvercallFrom); // the higher the call, the stronger the hand it needs
            return points >= needed && longHeadedSuit ? min : 0;
        }

        /// <summary>Tricks a hand is sure to win alone: the unbroken run of top cards (Jack, Nine, Ace, Ten...) in each suit.</summary>
        public static int SureTricks(IReadOnlyList<Card> hand)
        {
            int sure = 0;
            foreach (var group in hand.GroupBy(c => c.Suit))
            {
                var ranks = new HashSet<Rank>(group.Select(c => c.Rank));
                for (int r = (int)Rank.Jack; r >= 0 && ranks.Contains((Rank)r); r--) sure++;
            }
            return sure;
        }

        public Suit ChooseTrump(Round round, int seat)
        {
            return BestSuit(round.TrumpChoices(seat));
        }

        /// <summary>The lowest card of the best suit goes face down, so the cards that win tricks stay in the hand.</summary>
        public Card ChooseTrumpCard(Round round, int seat)
        {
            var choices = round.TrumpChoices(seat);
            var suit = BestSuit(choices);
            return choices.Where(c => c.Suit == suit).OrderBy(c => c.Strength).First();
        }

        bool UsesPlan => Profile.Play == PlayStyle.Plan || Profile.Play == PlayStyle.Inference;

        PlaySearch Searcher(Round round, int seat) => new PlaySearch(round, seat, rng) { Samples = Profile.SearchSamples, ExactTricks = Profile.SearchExactTricks };

        public bool ShouldAskTrump(Round round, int seat)
        {
            if (round.IsThani) return false;
            // Using only what it can see: ask when an opponent is winning a trick worth something, since a trump might take it.
            if (Seat.Team(round.CurrentWinnerSeat) == Seat.Team(seat)) return false;
            int worth = Trick.Points(round.CurrentTrick);
            if (Profile.Play == PlayStyle.Search) return Searcher(round, seat).Best(round.GetLegalMoves(seat).Cards, true) == null;
            if (UsesPlan) return new PlayPlan(round, seat, Profile.Play == PlayStyle.Inference).ShouldAsk(round.GetLegalMoves(seat).Cards);
            if (Profile.Play != PlayStyle.Visible) return worth >= Profile.AskWorth;
            return worth >= 1 ? rng.NextDouble() < 0.8 : rng.NextDouble() < 0.2;
        }

        public Card ChooseCard(Round round, int seat, IReadOnlyList<Card> legal)
        {
            if (round.IsThani) return ChooseThaniCard(round, seat, legal);
            if (Profile.Play == PlayStyle.Search) return Searcher(round, seat).Best(legal, false) ?? legal[0];
            if (UsesPlan) return new PlayPlan(round, seat, Profile.Play == PlayStyle.Inference).Choose(legal);
            return Profile.Play == PlayStyle.Visible ? ChooseVisible(round, seat, legal) : ChooseRemembering(round, seat, legal);
        }

        /// <summary>Plays from the open trick and its own hand only.</summary>
        Card ChooseVisible(Round round, int seat, IReadOnlyList<Card> legal)
        {
            // Bots only know the trump if they chose it or it has been revealed.
            bool knowsTrump = round.TrumpRevealed || seat == round.HighBidder;

            if (round.CurrentTrick.Count == 0)
            {
                var pool = knowsTrump ? legal.Where(c => c.Suit != round.Trump).ToList() : legal.ToList();
                if (pool.Count == 0) pool = legal.ToList();
                return pool.OrderByDescending(c => c.Strength).First();
            }

            int winnerSeat = round.CurrentWinnerSeat;
            if (Seat.Team(winnerSeat) == Seat.Team(seat))
                return legal.OrderByDescending(c => c.Points).ThenBy(c => c.Strength).First();

            var winners = legal.Where(c => round.WouldWin(seat, c)).ToList();
            if (winners.Count > 0) return winners.OrderBy(c => c.Strength).First();

            // Nothing wins, so throw away the cheapest card, keeping the trump suit when the bot knows which it is.
            var cheap = knowsTrump ? legal.Where(c => c.Suit != round.Trump).ToList() : legal.ToList();
            if (cheap.Count == 0) cheap = legal.ToList();
            return cheap.OrderBy(c => c.Points).ThenBy(c => c.Strength).First();
        }

        /// <summary>
        /// Also remembers the cards played so far. It leads a card only when nothing higher of that suit is left (and, at the top level, when no
        /// opponent has shown they could trump it), gives points to a partner whose card cannot be beaten, and otherwise plays cheap.
        /// </summary>
        Card ChooseRemembering(Round round, int seat, IReadOnlyList<Card> legal)
        {
            bool inference = Profile.Play == PlayStyle.Inference;
            bool knowsTrump = round.TrumpRevealed || seat == round.HighBidder;
            var mem = new CardMemory(round, seat);

            if (round.CurrentTrick.Count == 0)
            {
                var pool = knowsTrump ? legal.Where(c => c.Suit != round.Trump).ToList() : legal.ToList();
                if (pool.Count == 0) pool = legal.ToList();
                // with the trump out, a top trump is as sure a winner as a top card of any suit (and draws the opponents' trumps)
                var candidates = inference && round.TrumpRevealed ? legal : (IReadOnlyList<Card>)pool;
                var masters = candidates.Where(c => mem.IsMaster(c) && !CouldBeTrumped(round, mem, seat, c.Suit, inference)).ToList();
                if (masters.Count > 0) return masters.OrderByDescending(c => c.Points).ThenByDescending(c => c.Strength).First();
                // nothing is sure to win: lead low and keep the strong cards for tricks they can win
                return pool.OrderBy(c => c.Points).ThenBy(c => c.Strength).First();
            }

            int winnerSeat = round.CurrentWinnerSeat;
            if (Seat.Team(winnerSeat) == Seat.Team(seat))
            {
                if (!mem.CanStillBeBeaten(inference))
                    return legal.OrderByDescending(c => c.Points).ThenBy(c => c.Strength).First(); // a sure win for the partner: give it points
                // the partner may still be beaten: take the trick safely if a card of mine wins and nothing can beat it, else play cheap
                var safe = legal.Where(c => round.WouldWin(seat, c)).OrderBy(c => c.Strength).ToList();
                if (safe.Count > 0 && Trick.Points(round.CurrentTrick) > 0) return safe[0];
                return Cheapest(round, legal, knowsTrump);
            }

            var winners = legal.Where(c => round.WouldWin(seat, c)).ToList();
            if (winners.Count > 0) return winners.OrderBy(c => c.Strength).First();
            return Cheapest(round, legal, knowsTrump);
        }

        static Card Cheapest(Round round, IReadOnlyList<Card> legal, bool knowsTrump)
        {
            var cheap = knowsTrump ? legal.Where(c => c.Suit != round.Trump).ToList() : legal.ToList();
            if (cheap.Count == 0) cheap = legal.ToList();
            return cheap.OrderBy(c => c.Points).ThenBy(c => c.Strength).First();
        }

        /// <summary>The trump is out and an opponent has shown they hold none of this suit, so a card led in it could be cut.</summary>
        static bool CouldBeTrumped(Round round, CardMemory mem, int seat, Suit suit, bool inference)
        {
            if (!inference || !round.TrumpRevealed || suit == round.Trump || mem.UnseenCount(round.Trump) == 0) return false;
            for (int s = 0; s < Seat.Count; s++)
                if (s != seat && Seat.Team(s) != Seat.Team(seat) && s != round.SitOutSeat && mem.IsVoid(s, suit)) return true;
            return false;
        }

        /// <summary>
        /// Thani has no trump and ends the moment the caller fails to win a trick. The caller plays its top cards, and wins the trick with the highest
        /// card it may play. The opponents lead their best card and try to win a trick as cheaply as they can, since one is enough. The caller's
        /// partner plays low and tries not to win a trick.
        /// </summary>
        static Card ChooseThaniCard(Round round, int seat, IReadOnlyList<Card> legal)
        {
            bool leading = round.CurrentTrick.Count == 0;
            bool following = !leading && legal.All(c => c.Suit == round.CurrentTrick[0].Card.Suit);
            if (seat == round.ThaniSeat)
            {
                if (leading || following) return legal.OrderByDescending(c => c.Strength).First();
                return legal.OrderBy(c => c.Strength).First(); // nothing to follow with: throw the weakest card
            }
            if (Seat.Team(seat) == Seat.Team(round.ThaniSeat))
            {
                // the caller's partner may not win a trick either (that loses it for the caller). When the caller is winning, it sheds its highest
                // card that does not beat the caller's, so it is not left holding a card that would be forced to win later; otherwise the weakest.
                var safe = legal.Where(c => !round.WouldWin(seat, c)).ToList();
                if (safe.Count > 0)
                    return round.CurrentWinnerSeat == round.ThaniSeat ? safe.OrderByDescending(c => c.Strength).First() : safe.OrderBy(c => c.Strength).First();
                return legal.OrderBy(c => c.Strength).First();
            }
            if (leading) return legal.OrderByDescending(c => c.Strength).First();
            var winners = legal.Where(c => round.WouldWin(seat, c)).ToList();
            return winners.Count > 0 ? winners.OrderBy(c => c.Strength).First() : legal.OrderBy(c => c.Strength).First();
        }

        public static Suit BestSuit(IReadOnlyList<Card> cards)
        {
            Suit best = cards[0].Suit;
            double bestScore = -1;
            foreach (Suit suit in Enum.GetValues(typeof(Suit)))
            {
                var inSuit = cards.Where(c => c.Suit == suit).ToList();
                if (inSuit.Count == 0) continue;
                double score = inSuit.Count * 10 + inSuit.Sum(c => c.Points * 2 + c.Strength / 4.0);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = suit;
                }
            }
            return best;
        }
    }
}
