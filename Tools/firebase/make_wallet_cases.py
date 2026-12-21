"""
Writes Docs/firebase-tests/wallet-cases.json: one list of wallet changes with the answer each must get. The same list is run against
  - the rules file (node Tools/firebase/rules_test.js), and
  - the game's own copy of the rules (EconomyRulesCorpusTests, WalletRules.Allows),
so the two cannot drift apart. Edit the cases here, then run this script.
"""
import json, pathlib

ROOT = pathlib.Path(__file__).resolve().parents[2]
NOW = 1797572690000          # 2026-12-18 about 11:14 India time
D = (NOW + 19800000) // 86400000

BASE = dict(coins=100, earned=100, day=D, freeUsed=0, adsToday=0, refundsToday=0, lastAdAt=0, dailyDay=0, lastDay=0, lastKey="", lastKind="", refunded=True)
cases = []
OPS = {"create": "new", "new day": "roll", "ad": "ad", "daily": "daily", "entry": "entry", "refund": "refund"}


def case(name, old, new, allow, noAds=False, now=NOW, omit=()):
    n = dict(old) if old is not None else dict(BASE)
    n.update(new)
    for k in omit:
        n.pop(k, None)
    # the kind of change an allowed case is (the field "op" a phone writes); a refused case has none
    op = OPS.get(name.split(":")[0]) if allow else None
    cases.append(dict(name=name, old=old, new=n, noAds=noAds, now=now, allow=allow, op=op))


def W(**kw):
    w = dict(BASE); w.update(kw); return w


# ---- creating the wallet
case("create: the starting wallet", None, {}, True)
case("create: 1000 coins is not the start", None, dict(coins=1000, earned=1000), False)
case("create: a game already used", None, dict(freeUsed=1), False)
case("create: another day", None, dict(day=D - 1), False)
case("create: a field missing", None, {}, False, omit=["lastDay"])
case("create: pretending to have claimed today's reward", None, dict(dailyDay=D), False)

# ---- a new day
old = W(day=D - 1, freeUsed=3, adsToday=4, refundsToday=2, coins=70, earned=150, lastKey="A-1", lastKind="free", lastDay=D - 1, refunded=False)
case("new day: counters start again", old, dict(day=D, freeUsed=0, adsToday=0, refundsToday=0), True)
case("new day: coins may not change", old, dict(day=D, freeUsed=0, adsToday=0, refundsToday=0, coins=90), False)
case("new day: free games not reset", old, dict(day=D, adsToday=0, refundsToday=0), False)
case("new day: a day in the future", old, dict(day=D + 1, freeUsed=0, adsToday=0, refundsToday=0), False)
case("new day: refunds not reset", old, dict(day=D, freeUsed=0, adsToday=0), False)

# ---- a rewarded ad
w = W(lastAdAt=NOW - 31000, adsToday=3)
ad = dict(coins=120, earned=120, adsToday=4, lastAdAt=NOW)
case("ad: +20 coins", w, ad, True)
case("ad: the ad time is not the server's", w, dict(ad, lastAdAt=NOW - 1), False)
case("ad: less than 30 seconds after the last", W(lastAdAt=NOW - 10000, adsToday=3), ad, False)
case("ad: exactly 30 seconds after the last", W(lastAdAt=NOW - 30000, adsToday=3), ad, True)
case("ad: the tenth of the day", W(lastAdAt=NOW - 31000, adsToday=9), dict(ad, adsToday=10), True)
case("ad: the eleventh of the day", W(lastAdAt=NOW - 31000, adsToday=10), dict(ad, adsToday=11), False)
case("ad: 40 coins for one ad", w, dict(ad, coins=140, earned=140), False)
case("ad: coins without counting the ad", w, dict(coins=120, earned=120, lastAdAt=NOW), False)
case("ad: also resets the free games", W(lastAdAt=NOW - 31000, adsToday=3, freeUsed=4), dict(ad, freeUsed=0), False)
case("ad: also marks the daily reward", w, dict(ad, dailyDay=D), False)

# ---- the daily reward
case("daily: +10 coins", W(), dict(coins=110, earned=110, dailyDay=D), True)
case("daily: twice in a day", W(dailyDay=D, coins=110, earned=110), dict(coins=120, earned=120, dailyDay=D), False)
case("daily: 11 coins", W(), dict(coins=111, earned=111, dailyDay=D), False)
case("daily: the reward flag alone", W(), dict(dailyDay=D), False)
case("daily: a day ahead", W(), dict(coins=110, earned=110, dailyDay=D + 1), False)

# ---- opening an entry
free = dict(lastKey="KQPM-1", lastKind="free", refunded=False, lastDay=D, freeUsed=1)
case("entry: the first free game", W(), free, True)
case("entry: the sixth free game", W(freeUsed=5), dict(free, freeUsed=6), False)
case("entry: the sixth free game, Remove Ads owner", W(freeUsed=5), dict(free, freeUsed=6), True, noAds=True)
case("entry: the eleventh free game, Remove Ads owner", W(freeUsed=10), dict(free, freeUsed=11), False, noAds=True)
case("entry: two free games at once", W(), dict(free, freeUsed=2), False)
case("entry: a free game that costs nothing and counts nothing", W(), dict(free, freeUsed=0), False)
case("entry: free but also takes coins", W(), dict(free, coins=80), False)
coin = dict(lastKey="KQPM-6", lastKind="coins", refunded=False, lastDay=D, coins=80)
case("entry: 20 coins", W(freeUsed=5), coin, True)
case("entry: 20 coins with only 19", W(freeUsed=5, coins=19), dict(coin, coins=-1), False)
case("entry: 10 coins", W(freeUsed=5), dict(coin, coins=90), False)
case("entry: 40 coins", W(freeUsed=5), dict(coin, coins=60), False)
case("entry: coins and a free game both", W(freeUsed=5), dict(coin, freeUsed=6), False)
case("entry: an unknown kind", W(), dict(free, lastKind="gift"), False)
case("entry: the same key again while it is open", W(lastKey="KQPM-1", lastKind="free", refunded=False, lastDay=D, freeUsed=1), dict(free, freeUsed=2), False)
case("entry: the same key again after it was given back", W(lastKey="KQPM-1", lastKind="free", refunded=True, lastDay=D, freeUsed=0, refundsToday=1), dict(free, refundsToday=1), True)
case("entry: another day on the note", W(), dict(free, lastDay=D - 1), False)
case("entry: an empty key", W(), dict(free, lastKey=""), False)
case("entry: a key that is too long", W(), dict(free, lastKey="K" * 30), False)

# ---- giving an entry back
open_free = W(lastKey="KQPM-1", lastKind="free", refunded=False, lastDay=D, freeUsed=1)
open_coin = W(lastKey="KQPM-6", lastKind="coins", refunded=False, lastDay=D, freeUsed=5, coins=80)
case("refund: a free game", open_free, dict(refunded=True, freeUsed=0, refundsToday=1), True)
case("refund: 20 coins", open_coin, dict(refunded=True, coins=100, refundsToday=1), True)
case("refund: 40 coins", open_coin, dict(refunded=True, coins=120, refundsToday=1), False)
case("refund: a free game gives coins", open_free, dict(refunded=True, coins=120, refundsToday=1), False)
case("refund: a free game gives back nothing", open_free, dict(refunded=True, refundsToday=1), False)
case("refund: a coin entry that gives back a free game", open_coin, dict(refunded=True, freeUsed=4, refundsToday=1), False)
case("refund: twice", W(lastKey="KQPM-1", lastKind="free", refunded=True, lastDay=D, freeUsed=0, refundsToday=1), dict(freeUsed=-1, refundsToday=2), False)
case("refund: the fifth of the day", dict(open_free, refundsToday=4), dict(refunded=True, freeUsed=0, refundsToday=5), True)
case("refund: the sixth of the day", dict(open_free, refundsToday=5), dict(refunded=True, freeUsed=0, refundsToday=6), False)
case("refund: without counting it", open_free, dict(refunded=True, freeUsed=0), False)
case("refund: changes the key", open_free, dict(refunded=True, freeUsed=0, refundsToday=1, lastKey="OTHER-1"), False)
yest = W(lastKey="KQPM-1", lastKind="free", refunded=False, lastDay=D - 1, freeUsed=0)
case("refund: yesterday's free game takes nothing from today's count", yest, dict(refunded=True, refundsToday=1), True)
case("refund: yesterday's free game, but today's count lowered", dict(yest, freeUsed=2), dict(refunded=True, freeUsed=1, refundsToday=1), False)
case("refund: a free game that was never opened", W(), dict(refunded=True, refundsToday=1), False)

# ---- general
case("general: coins from nowhere", W(), dict(coins=5000), False)
case("general: going back a day", W(), dict(day=D - 1), False)
case("general: negative free games", W(), dict(freeUsed=-1), False)
case("general: nothing changes", W(), {}, False)

out = ROOT / "Docs" / "firebase-tests" / "wallet-cases.json"
out.parent.mkdir(exist_ok=True)
out.write_text(json.dumps(dict(now=NOW, day=D, cases=cases), indent=1), encoding="utf-8", newline="\n")
print(len(cases), "cases ->", out)
