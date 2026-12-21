using System.Linq;
using Game28.Game.Net;
using NUnit.Framework;

namespace Game28.Tests
{
    /// <summary>The online usage counters and the timing defaults (no internet needed).</summary>
    public class OnlineUsageTests
    {
        const string Db = "https://x-default-rtdb.asia-southeast1.firebasedatabase.app/";

        [TestCase(Db + "rooms/KQPM/toHost.json?auth=a", "toHost")]
        [TestCase(Db + "rooms/KQPM/toClient/uid123.json?auth=a&print=silent", "toClient")]
        [TestCase(Db + "rooms/KQPM/toClient.json?auth=a&print=silent", "toClient")]
        [TestCase(Db + "rooms/KQPM/host.json?auth=a", "host")]
        [TestCase(Db + "rooms/KQPM.json?auth=a&print=silent", "room")]
        [TestCase("https://securetoken.googleapis.com/v1/token?key=k", "auth")]
        [TestCase("https://identitytoolkit.googleapis.com/v1/accounts:signUp?key=k", "auth")]
        public void EachCallIsFiledUnderItsKind(string url, string kind)
        {
            Assert.AreEqual(kind, Fb.Category(url));
        }

        [Test]
        public void TheReportTotalsWhatWasCountedAndResetsOnRequest()
        {
            Fb.UsageReport(true);
            Fb.Count("GET", Db + "rooms/KQPM/toHost.json?auth=a", 300, 500);
            Fb.Count("GET", Db + "rooms/KQPM/toHost.json?auth=a", 300, 100);
            Fb.Count("PATCH", Db + "rooms/KQPM/toClient.json?auth=a", 800, 200);
            string report = Fb.UsageReport(true);
            StringAssert.StartsWith("online usage: 3 calls, out 1400 B, in 800 B", report);
            StringAssert.Contains("GET toHost: 2 calls, out 600 B, in 600 B", report);
            StringAssert.Contains("PATCH toClient: 1 calls", report);
            StringAssert.StartsWith("online usage: 0 calls", Fb.UsageReport());
        }

        [Test]
        public void TheDefaultsKeepTheTakeoverLimitAboveTheTimeAHostMayBeAway()
        {
            // the rules let another phone take a table whose "seen" is older than StaleMs; a host that is away for the 3-minute recovery window
            // (Phase 2) must never lose its table that way
            Assert.GreaterOrEqual(OnlineTiming.StaleMs, 600000);
            Assert.Greater(OnlineTiming.StaleMs, 3 * 60 * 1000 + 60000);
            Assert.Greater(OnlineTiming.TimeoutMs, 2 * OnlineTiming.HeartbeatMs, "a missed heartbeat or two must not count as gone");
            Assert.Greater(OnlineTiming.ReadySeconds, 0f);
        }

        [Test]
        public void TheRulesFileKeepsTheSameStaleLimitAsTheCode()
        {
            string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", "Docs", "firebase-rules.json"));
            string rules = System.IO.File.ReadAllText(path);
            StringAssert.Contains("now - " + OnlineTiming.StaleMs, rules);
            StringAssert.Contains("root.child('rooms').child($room).child('host').exists()", rules, "a late goodbye must not recreate a table");
        }
    }
}
