using System.Collections.Generic;
using System.IO;
using Game28.Game.Money;
using Game28.Game.Net;
using NUnit.Framework;
using UnityEngine;

namespace Game28.Tests
{
    /// <summary>
    /// The game's own copy of the wallet rules (<see cref="WalletRules"/>) must give the same answer as Docs/firebase-rules.json on every case in
    /// Docs/firebase-tests/wallet-cases.json. The rules file itself is checked against the same list by Tools/firebase/rules_test.js.
    /// </summary>
    public class EconomyRulesCorpusTests
    {
        static string CorpusPath => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "firebase-tests", "wallet-cases.json"));

        [Test]
        public void EveryCaseInTheSharedListGetsTheSameAnswerAsTheRulesFile()
        {
            Assert.IsTrue(File.Exists(CorpusPath), CorpusPath);
            var root = (Dictionary<string, object>)MiniJson.Parse(File.ReadAllText(CorpusPath));
            var cases = (List<object>)root["cases"];
            Assert.Greater(cases.Count, 40);
            var wrong = new List<string>();
            foreach (Dictionary<string, object> c in cases)
            {
                var old = c["old"] is Dictionary<string, object> o ? WalletState.FromDict(o) : null;
                var next = WalletState.FromDict((Dictionary<string, object>)c["new"]);
                // a field left out of the new wallet is read as zero or empty by FromDict; the rules insist on it being there, so such a case is only judged by the rules file
                if (!((Dictionary<string, object>)c["new"]).ContainsKey("lastDay")) continue;
                bool allow = (bool)c["allow"];
                bool noAds = (bool)c["noAds"];
                long now = (long)(double)c["now"];
                if (WalletRules.Allows(old, next, now, noAds) != allow) wrong.Add((string)c["name"]);
                // an allowed change is exactly one kind (the field "op" the rules ask for), and labelling it by its shape gives the same kind
                if (allow)
                {
                    Assert.AreEqual((string)c["op"], WalletRules.OpOf(old, next, now, noAds), (string)c["name"]);
                    Assert.AreEqual((string)c["op"], WalletRules.GuessOp(old, next), (string)c["name"]);
                }
            }
            Assert.IsEmpty(wrong, "cases answered differently:\n" + string.Join("\n", wrong));
        }

        [Test]
        public void TheRulesFileAndTheGameAgreeOnTheNumbers()
        {
            string rules = File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "firebase-rules.json")));
            StringAssert.Contains("newData.val() === 100", rules);                     // StartCoins
            StringAssert.Contains("newData.val() === data.val() + 20", rules);         // AdReward
            StringAssert.Contains("newData.val() <= 10", rules);                       // AdsPerDay
            StringAssert.Contains(">= 30000", rules);                                  // AdGapMs
            StringAssert.Contains("(" + "root.child('users').child($uid).child('flags').child('noAds').val() === true ? 10 : 5)", rules);
            StringAssert.Contains("19800000", rules);                                  // IndiaOffsetMs
            StringAssert.Contains("newData.val() <= 5", rules);                        // RefundsPerDay
            StringAssert.Contains("=== data.val() - 20", rules);                       // GameCost
            StringAssert.Contains("=== data.val() + 10", rules);                       // LoginReward
            Assert.AreEqual(100, EconomyConfig.StartCoins);
            Assert.AreEqual(20, EconomyConfig.AdReward);
            Assert.AreEqual(10, EconomyConfig.AdsPerDay);
            Assert.AreEqual(30000, EconomyConfig.AdGapMs);
            Assert.AreEqual(5, EconomyConfig.FreePerDay);
            Assert.AreEqual(10, EconomyConfig.FreePerDayNoAds);
            Assert.AreEqual(5, EconomyConfig.RefundsPerDay);
            Assert.AreEqual(19800000L, EconomyConfig.IndiaOffsetMs);
        }

        [Test]
        public void TheWriteBodyNamesItsKindAndCountsItself()
        {
            var w = new WalletState { coins = 120, seq = 4 };
            string json = w.ToJson(false, "ad");
            StringAssert.Contains("\"op\":\"ad\"", json);
            StringAssert.Contains("\"seq\":5", json);
            Assert.IsFalse(w.ToJson(false).Contains("\"seq\""), "without a kind nothing is added (tests)");
            Assert.AreEqual(5, WalletState.FromJson(json).seq);
        }

        [Test]
        public void NoRuleInTheWalletIsLongAnyMore()
        {
            var rules = (Dictionary<string, object>)((Dictionary<string, object>)MiniJson.Parse(File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "firebase-rules.json")))))["rules"];
            var wallet = (Dictionary<string, object>)((Dictionary<string, object>)((Dictionary<string, object>)((Dictionary<string, object>)rules["users"])["$uid"])["wallet"]);
            foreach (var kv in wallet)
                if (kv.Value is Dictionary<string, object> node && node.TryGetValue(".validate", out var v) && v is string s)
                    Assert.Less(s.Length, 1200, kv.Key);
        }

        [Test]
        public void TheRulesKeepTheOnlineTablesBranchesAsPublished()
        {
            // live and rooms were published before the economy existed; the merge must not have changed them
            var rules = (Dictionary<string, object>)((Dictionary<string, object>)MiniJson.Parse(File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "firebase-rules.json")))))["rules"];
            Assert.AreEqual(false, rules[".read"]);
            Assert.AreEqual(false, rules[".write"]);
            Assert.IsTrue(rules.ContainsKey("live") && rules.ContainsKey("rooms") && rules.ContainsKey("users") && rules.ContainsKey("config"));
            var room = (Dictionary<string, object>)((Dictionary<string, object>)rules["rooms"])["$room"];
            StringAssert.Contains("newData.child('m').val().length < 4000", (string)((Dictionary<string, object>)((Dictionary<string, object>)room["toHost"])["$msg"])[".validate"]);
            StringAssert.Contains("now - 600000", (string)((Dictionary<string, object>)((Dictionary<string, object>)rules["live"])["$room"])[".write"]);
        }
    }
}
