using System;
using System.Collections.Generic;
using System.Linq;
using Game28.Core;
using NUnit.Framework;
using static Game28.Tests.TestDeals;

namespace Game28.Tests
{
    public class BotSkillTests
    {
        static readonly BotLevel[] Levels = { BotLevel.Beginner, BotLevel.Intermediate, BotLevel.Expert };

        sealed class Mixed : IBot
        {
            readonly SimpleBot[] bots;
            public Mixed(SimpleBot[] bots) { this.bots = bots; }
            public int ChooseBid(Round r, int s) => bots[s].ChooseBid(r, s);
            public int ChooseOvercall(Round r, int s) => bots[s].ChooseOvercall(r, s);
            public Suit ChooseTrump(Round r, int s) => bots[s].ChooseTrump(r, s);
            public Card ChooseTrumpCard(Round r, int s) => bots[s].ChooseTrumpCard(r, s);
            public bool ShouldAskTrump(Round r, int s) => bots[s].ShouldAskTrump(r, s);
            public Card ChooseCard(Round r, int s, IReadOnlyList<Card> l) => bots[s].ChooseCard(r, s, l);
        }

        [Test]
        public void EveryLevelAlwaysMakesLegalMovesInEveryMode()
        {
            int finished = 0;
            for (int seed = 0; seed < 900; seed++)
            {
                var rng = new Random(seed);
                var rules = seed % 2 == 0 ? RuleSet.Standard() : RuleSet.Relaxed();
                rules.Mode = seed % 3 == 0 ? MatchMode.Single : MatchMode.Multi;
                var round = new Round(rules, seed % 4, Deck.Deal(rng));
                var bots = Enumerable.Range(0, 4).Select(i => new SimpleBot(new Random(rng.Next()), Levels[(seed + i) % 3])).ToArray();
                var driver = new Mixed(bots);
                int guard = 0;
                while (round.Phase != RoundPhase.Finished && round.Phase != RoundPhase.Redeal)
                {
                    BotDriver.Act(round, driver); // throws on an illegal move
                    Assert.Less(++guard, 200);
                }
                if (round.Phase == RoundPhase.Finished) finished++;
            }
            Assert.Greater(finished, 700);
        }

        [Test]
        public void ABotCannotTellWhatItShouldNotKnow()
        {
            // two worlds: the leader's own cards and the whole bidding are identical, everyone else's cards differ (so the hidden trump differs too)
            int compared = 0, trumpDiffered = 0;
            for (int level = 0; level < 3; level++)
            for (int seed = 0; seed < 300; seed++)
            {
                var rng = new Random(seed * 3 + level);
                var dealA = Deck.Deal(rng);
                int dealer = seed % 4, leader = (dealer + 1) & 3, bidder = (leader + 1) & 3;
                var dealB = Reshuffle(dealA, leader, rng);

                var a = ToPlay(dealA, dealer, bidder, level, seed, out var botA);
                var b = ToPlay(dealB, dealer, bidder, level, seed, out var botB);
                if (a == null || b == null) continue;
                Assert.AreEqual(leader, a.TurnSeat);
                if (a.Trump != b.Trump) trumpDiffered++;
                var cardA = botA.ChooseCard(a, leader, a.GetLegalMoves(leader).Cards);
                var cardB = botB.ChooseCard(b, leader, b.GetLegalMoves(leader).Cards);
                Assert.AreEqual(cardA, cardB, $"level {level}, seed {seed}: the lead changed with cards the leader cannot see");
                Assert.AreEqual(botA.ShouldAskTrump(a, leader), botB.ShouldAskTrump(b, leader));
                compared++;
            }
            Assert.Greater(compared, 600);
            Assert.Greater(trumpDiffered, 100, "the test must include worlds where the hidden trump differs");
        }

        [Test]
        public void BiddingDependsOnlyOnTheSeatsOwnCardsAndTheBidsSoFar()
        {
            int compared = 0;
            for (int level = 0; level < 3; level++)
            for (int seed = 0; seed < 300; seed++)
            {
                var rng = new Random(seed + 1000 * level);
                var dealA = Deck.Deal(rng);
                int dealer = seed % 4, opener = (dealer + 1) & 3, me = (opener + 1) & 3;
                var dealB = Reshuffle(dealA, me, rng);
                var ra = new Round(RuleSet.Standard(), dealer, dealA);
                var rb = new Round(RuleSet.Standard(), dealer, dealB);
                ra.TryBid(opener, 14);
                rb.TryBid(opener, 14);
                var botA = new SimpleBot(new Random(1), Levels[level]);
                var botB = new SimpleBot(new Random(1), Levels[level]);
                Assert.AreEqual(botA.ChooseBid(ra, me), botB.ChooseBid(rb, me), $"level {level}, seed {seed}");
                compared++;
            }
            Assert.AreEqual(900, compared);
        }

        /// <summary>The seat keeps its eight cards; the other 24 are dealt out again.</summary>
        static Card[][] Reshuffle(Card[][] deal, int keep, Random rng)
        {
            var others = Enumerable.Range(0, 4).Where(s => s != keep).SelectMany(s => deal[s]).OrderBy(_ => rng.Next()).ToList();
            var result = new Card[4][];
            int k = 0;
            for (int s = 0; s < 4; s++)
            {
                if (s == keep) { result[s] = deal[s].ToArray(); continue; }
                result[s] = others.Skip(k).Take(8).ToArray();
                k += 8;
            }
            return result;
        }

        /// <summary>The opener bids 14, the next seat 15 and wins the bidding; it lays its trump card, nobody overcalls, and play begins.</summary>
        static Round ToPlay(Card[][] deal, int dealer, int bidder, int level, int seed, out SimpleBot leaderBot)
        {
            leaderBot = new SimpleBot(new Random(5), Levels[level]);
            var round = new Round(RuleSet.Standard(), dealer, deal);
            int opener = (dealer + 1) & 3;
            for (int guard = 0; round.Phase == RoundPhase.Bidding; guard++)
            {
                int turn = round.BidTurn;
                bool ok = turn == opener ? round.TryBid(opener, 14) : turn == bidder ? round.TryBid(bidder, 15) : round.TryPass(turn);
                if (!ok || guard > 20) return null;
            }
            if (round.Phase != RoundPhase.ChoosingTrump) return null;
            var trumpBot = new SimpleBot(new Random(9), BotLevel.Intermediate);
            if (!round.TrySetTrump(bidder, trumpBot.ChooseTrumpCard(round, bidder))) return null;
            if (round.Phase == RoundPhase.Redeal) return null;
            while (round.Phase == RoundPhase.Overcall) round.TryPassOvercall(round.OvercallTurn);
            return round.Phase == RoundPhase.Playing ? round : null;
        }

        [Test]
        public void ACardMemoryKnowsOnlyItsOwnCardsAndWhatWasPlayed()
        {
            var deal = Deck.Deal(new Random(3));
            var round = new Round(RuleSet.Standard(), 3, deal);
            round.TryBid(0, 14);
            while (round.Phase == RoundPhase.Bidding) round.TryPass(round.BidTurn);
            round.TrySetTrump(0, new SimpleBot(new Random(1)).ChooseTrumpCard(round, 0));
            while (round.Phase == RoundPhase.Overcall) round.TryPassOvercall(round.OvercallTurn);
            if (round.Phase != RoundPhase.Playing) Assert.Inconclusive("redeal");

            int seat = 2;
            var mem = new CardMemory(round, seat);
            // 32 cards less this seat's eight; the bidder's face-down card sits among the unseen ones
            Assert.AreEqual(24, Deck.Full().Count(c => mem.IsUnseen(c)));
            foreach (var c in round.VisibleHand(seat)) Assert.IsFalse(mem.IsUnseen(c));

            var legal = round.GetLegalMoves(round.TurnSeat).Cards;
            int leader = round.TurnSeat;
            round.TryPlay(leader, legal[0], out _);
            var after = new CardMemory(round, seat);
            Assert.IsFalse(after.IsUnseen(legal[0]), "a card that was played is no longer unseen");
        }

        [Test]
        public void ASeatThatDoesNotFollowSuitIsRememberedAsOutOfIt()
        {
            var deal = TestDeals.DealA(); // seat 0 spades first, seat 1 hearts, ...
            var round = new Round(RuleSet.Standard(), 3, deal);
            round.TryBid(0, 14);
            while (round.Phase == RoundPhase.Bidding) round.TryPass(round.BidTurn);
            round.TrySetTrump(0, TestDeals.C("SA"));
            while (round.Phase == RoundPhase.Overcall) round.TryPassOvercall(round.OvercallTurn);
            Assert.AreEqual(RoundPhase.Playing, round.Phase);
            // leader is seat 0 (dealer 3); every seat plays its first legal card until one fails to follow
            int guard = 0;
            while (round.TricksPlayed == 0 && guard++ < 10)
            {
                var legal = round.GetLegalMoves(round.TurnSeat).Cards;
                round.TryPlay(round.TurnSeat, legal[0], out _);
            }
            var mem = new CardMemory(round, 0);
            var log = round.PlayedLog;
            var led = log[0].Card.Suit;
            for (int k = 1; k < 4; k++)
                Assert.AreEqual(log[k].Card.Suit != led, mem.IsVoid(log[k].Seat, led));
        }

        [Test]
        public void ABeginnerNeverBidsOverItsPartnerAndNeverPastItsLimit()
        {
            var bot = new SimpleBot(new Random(1), BotLevel.Beginner);
            int overPartner = 0, tooHigh = 0, bids = 0;
            for (int seed = 0; seed < 3000; seed++)
            {
                var round = new Round(RuleSet.Standard(), seed % 4, Deck.Deal(new Random(seed)));
                while (round.Phase == RoundPhase.Bidding)
                {
                    int seat = round.BidTurn;
                    int bid = bot.ChooseBid(round, seat);
                    if (bid > 0 && round.CanPass(seat))
                    {
                        bids++;
                        if (round.PartnerHoldsBid(seat)) overPartner++;
                        if (bid > bot.Profile.PointsMaxBid) tooHigh++;
                    }
                    BotDriver.Act(round, new Mixed(Enumerable.Repeat(bot, 4).ToArray()));
                }
            }
            Assert.Greater(bids, 200);
            Assert.AreEqual(0, overPartner);
            Assert.AreEqual(0, tooHigh);
        }

        // ---------------------------------------------------------------------------------------------------------------- the game plan

        [Test]
        public void AFollowersChoiceDoesNotDependOnCardsItCannotSee()
        {
            // the leader and the second player hold the same cards in both worlds; the other two seats (one of them the bidder, so the trump
            // differs) are dealt differently. After the leader's card, the second player must decide the same in both worlds.
            int compared = 0, trumpDiffered = 0;
            for (int level = 1; level < 3; level++)
            for (int seed = 0; seed < 300; seed++)
            {
                var rng = new Random(seed * 5 + level);
                var dealA = Deck.Deal(rng);
                int dealer = seed % 4, leader = (dealer + 1) & 3, me = (leader + 1) & 3, bidder = (leader + 3) & 3;
                var dealB = ReshuffleOthers(dealA, new[] { leader, me }, rng);
                var a = ToPlay(dealA, dealer, bidder, level, seed, out var botA);
                var b = ToPlay(dealB, dealer, bidder, level, seed, out var botB);
                if (a == null || b == null) continue;
                var lead = botA.ChooseCard(a, leader, a.GetLegalMoves(leader).Cards);
                Assert.AreEqual(lead, botB.ChooseCard(b, leader, b.GetLegalMoves(leader).Cards));
                Assert.IsTrue(a.TryPlay(leader, lead, out _));
                Assert.IsTrue(b.TryPlay(leader, lead, out _));
                if (a.Trump != b.Trump) trumpDiffered++;
                var legalA = a.GetLegalMoves(me);
                var legalB = b.GetLegalMoves(me);
                var cardA = botA.ChooseCard(a, me, legalA.Cards);
                var cardB = botB.ChooseCard(b, me, legalB.Cards);
                Assert.AreEqual(cardA, cardB, $"level {level}, seed {seed}: the play changed with cards the player cannot see");
                Assert.AreEqual(legalA.CanAskTrump, legalB.CanAskTrump);
                if (legalA.CanAskTrump) Assert.AreEqual(botA.ShouldAskTrump(a, me), botB.ShouldAskTrump(b, me), $"level {level}, seed {seed}: asking changed");
                compared++;
            }
            Assert.Greater(compared, 300);
            Assert.Greater(trumpDiffered, 50, "the test must include worlds where the hidden trump differs");
        }

        /// <summary>The seats in <paramref name="keep"/> keep their eight cards; the other seats' cards are dealt out again.</summary>
        static Card[][] ReshuffleOthers(Card[][] deal, int[] keep, Random rng)
        {
            var movers = Enumerable.Range(0, 4).Where(s => !keep.Contains(s)).ToArray();
            var pool = movers.SelectMany(s => deal[s]).OrderBy(_ => rng.Next()).ToList();
            var result = new Card[4][];
            int k = 0;
            for (int s = 0; s < 4; s++)
            {
                if (keep.Contains(s)) { result[s] = deal[s].ToArray(); continue; }
                result[s] = pool.Skip(k).Take(8).ToArray();
                k += 8;
            }
            return result;
        }

        static Round PlayFirstTrick(Card[][] deal, int bidder, Suit trump, params string[] plays)
        {
            var round = StartedRound(deal, bidder, trump);
            int seat = round.TurnSeat;
            foreach (var card in plays) { Play(round, seat, card); seat = round.TurnSeat; }
            return round;
        }

        [Test]
        public void ALastPlayerGivesPointsToAPartnersTrickNothingCanBeat()
        {
            // seat 1 leads S7, partner seat 2 wins with the Jack, seat 3 follows low: seat 0 plays last and may put its Ace on the partner's trick
            var deal = DealWith("SA S8 H7 H8 D7 D8 C7 C8", "S7 SK H9 H10 D9 D10 CQ CK", "SJ S9 HA HJ DA DJ CA C10", "SQ S10 CJ C9 HQ HK DQ DK");
            var round = PlayFirstTrick(deal, 3, Suit.Clubs, "S7", "SJ", "SQ");
            Assert.AreEqual(0, round.TurnSeat);
            foreach (var level in new[] { BotLevel.Intermediate, BotLevel.Expert })
            {
                var bot = new SimpleBot(new Random(1), level);
                Assert.AreEqual(C("SA"), bot.ChooseCard(round, 0, round.GetLegalMoves(0).Cards), level + " gives its Ace to its partner's trick");
            }
        }

        [Test]
        public void ALastPlayerTakesAWorthwhileTrickInsteadOfDuckingIt()
        {
            // seat 1 leads the ten of spades, the others follow low: seat 0 holds the Jack and the Eight, and the Jack takes the ten and the points with it
            var deal = DealWith("SJ S8 H7 H8 D7 D8 C7 C8", "S10 SK H9 H10 D9 D10 CQ CK", "S7 S9 HA HJ DA DJ CA C10", "SQ SA CJ C9 HQ HK DQ DK");
            var round = PlayFirstTrick(deal, 3, Suit.Clubs, "S10", "S7", "SQ");
            Assert.AreEqual(0, round.TurnSeat);
            foreach (var level in new[] { BotLevel.Intermediate, BotLevel.Expert })
            {
                var bot = new SimpleBot(new Random(1), level);
                Assert.AreEqual(C("SJ"), bot.ChooseCard(round, 0, round.GetLegalMoves(0).Cards), level + " takes the trick with the points on it");
            }
        }

        [Test]
        public void TheGamePlanBeatsTheOldMemoryPlay()
        {
            // same bidding, same deals, teams swapped: only the card play differs
            int wins = 0, rounds = 0;
            for (int seed = 0; seed < 3000; seed++)
            {
                var deal = Deck.Deal(new Random(seed + 77));
                for (int swap = 0; swap < 2; swap++)
                {
                    var rules = RuleSet.Standard();
                    rules.Mode = MatchMode.Single;
                    var round = new Round(rules, seed % 4, deal);
                    var rng = new Random(seed * 2 + swap);
                    var bots = Enumerable.Range(0, 4).Select(i =>
                    {
                        var profile = BotProfile.For(BotLevel.Intermediate);
                        if ((i & 1) != swap) profile.Play = PlayStyle.Memory;   // the other team plays as the Intermediate computer used to
                        return new SimpleBot(new Random(rng.Next()), profile);
                    }).ToArray();
                    var driver = new Mixed(bots);
                    int guard = 0;
                    while (round.Phase != RoundPhase.Finished && round.Phase != RoundPhase.Redeal)
                    {
                        BotDriver.Act(round, driver);
                        Assert.Less(++guard, 200);
                    }
                    if (round.Phase != RoundPhase.Finished) continue;
                    rounds++;
                    if (round.Result.ScoringTeam == swap) wins++;
                }
            }
            double rate = wins / (double)rounds;
            TestContext.WriteLine($"The game plan beat the old play in {rate:P1} of {rounds} Single Round games.");
            Assert.Greater(rate, 0.505);
        }

        [Test]
        public void ExpertSearchBeatsTheGamePlan()
        {
            // same bidding, same deals, teams swapped: Expert (which searches the imagined deals) against Intermediate (the game plan)
            int wins = 0, rounds = 0;
            for (int seed = 0; seed < 400; seed++)
            {
                var deal = Deck.Deal(new Random(seed + 501));
                for (int swap = 0; swap < 2; swap++)
                {
                    var rules = RuleSet.Standard();
                    rules.Mode = MatchMode.Single;
                    var round = new Round(rules, seed % 4, deal);
                    var rng = new Random(seed * 2 + swap);
                    var bots = Enumerable.Range(0, 4).Select(i =>
                    {
                        var profile = BotProfile.For((i & 1) == swap ? BotLevel.Expert : BotLevel.Intermediate);
                        profile.SearchSamples = 48;   // quicker than the real game, which uses more
                        return new SimpleBot(new Random(rng.Next()), profile);
                    }).ToArray();
                    var driver = new Mixed(bots);
                    int guard = 0;
                    while (round.Phase != RoundPhase.Finished && round.Phase != RoundPhase.Redeal)
                    {
                        BotDriver.Act(round, driver);
                        Assert.Less(++guard, 200);
                    }
                    if (round.Phase != RoundPhase.Finished) continue;
                    rounds++;
                    if (round.Result.ScoringTeam == swap) wins++;
                }
            }
            double rate = wins / (double)rounds;
            TestContext.WriteLine($"Expert beat Intermediate in {rate:P1} of {rounds} Single Round games.");
            Assert.Greater(rate, 0.5);
        }

        [Test]
        public void AComputerPartnerNeverPlaysBelowIntermediate()
        {
            Assert.AreEqual(BotLevel.Intermediate, BotProfile.PartnerLevel(BotLevel.Beginner));
            Assert.AreEqual(BotLevel.Intermediate, BotProfile.PartnerLevel(BotLevel.Intermediate));
            Assert.AreEqual(BotLevel.Expert, BotProfile.PartnerLevel(BotLevel.Expert));
        }

        [Test]
        public void HigherLevelsWinMoreOften()
        {
            // the same deals, played twice with the teams swapped, so seating and luck cancel out
            int wins = 0, rounds = 0;
            for (int seed = 0; seed < 2500; seed++)
            {
                var deal = Deck.Deal(new Random(seed));
                for (int swap = 0; swap < 2; swap++)
                {
                    var rules = RuleSet.Standard();
                    rules.Mode = MatchMode.Single;
                    var round = new Round(rules, seed % 4, deal);
                    var rng = new Random(seed * 2 + swap);
                    var bots = Enumerable.Range(0, 4).Select(i => new SimpleBot(new Random(rng.Next()), (i & 1) == swap ? BotLevel.Intermediate : BotLevel.Beginner)).ToArray();
                    var driver = new Mixed(bots);
                    int guard = 0;
                    while (round.Phase != RoundPhase.Finished && round.Phase != RoundPhase.Redeal)
                    {
                        BotDriver.Act(round, driver);
                        Assert.Less(++guard, 200);
                    }
                    if (round.Phase != RoundPhase.Finished) continue;
                    rounds++;
                    if (round.Result.ScoringTeam == swap) wins++;
                }
            }
            double rate = wins / (double)rounds;
            TestContext.WriteLine($"Intermediate beat Beginner in {rate:P1} of {rounds} Single Round games.");
            Assert.Greater(rate, 0.52);
        }
    }
}
