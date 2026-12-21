"""
Adds the `users` and `config` branches to Docs/firebase-rules.json WITHOUT touching anything else in the file.

The file is live in the Firebase console. This script only inserts text before the closing braces of the top-level "rules" object, and it
is safe to run again: it replaces its own earlier insertion (between the BEGIN/END markers is not possible in JSON, so it finds the two
branches by key and cuts them out first). It then checks that every other line of the old file is still there, byte for byte.

    python Tools/firebase/merge_wallet_rules.py            # edits Docs/firebase-rules.json
    python Tools/firebase/merge_wallet_rules.py --check    # only checks that the file is merged and the old parts are untouched

The numbers below (100, 5, 10, 20, 30000, 5, 19800000) are the economy's: keep them equal to Game/Economy/EconomyConfig.cs.
"""
import json, re, sys, pathlib

ROOT = pathlib.Path(__file__).resolve().parents[2]
RULES = ROOT / "Docs" / "firebase-rules.json"

TODAY = "((now + 19800000) - (now + 19800000) % 86400000) / 86400000"


def n(f): return "newData.child('%s').val()" % f
def o(f): return "data.child('%s').val()" % f


NOADS = "root.child('users').child($uid).child('flags').child('noAds').val() === true"
FIELDS = ["coins", "earned", "day", "freeUsed", "adsToday", "refundsToday", "lastAdAt", "dailyDay", "lastDay", "lastKey", "lastKind", "refunded"]


def same(*fs): return " && ".join("%s === %s" % (n(f), o(f)) for f in fs)


SAME_ENTRY = same("lastKey", "lastKind", "lastDay", "refunded")

CREATE = " && ".join([
    "!data.exists()", n("coins") + " === 100", n("earned") + " === 100", n("day") + " === " + TODAY, n("freeUsed") + " === 0", n("adsToday") + " === 0",
    n("refundsToday") + " === 0", n("lastAdAt") + " === 0", n("dailyDay") + " === 0", n("lastDay") + " === 0", n("lastKey") + " === ''", n("lastKind") + " === ''",
    n("refunded") + " === true"])

ROLL = " && ".join([
    "data.exists()", o("day") + " < " + TODAY, n("day") + " === " + TODAY, n("freeUsed") + " === 0", n("adsToday") + " === 0", n("refundsToday") + " === 0",
    same("coins", "earned", "lastAdAt", "dailyDay", "lastDay", "lastKey", "lastKind", "refunded")])

AD = " && ".join([
    "%s === %s + 20" % (n("coins"), o("coins")), "%s === %s + 20" % (n("earned"), o("earned")), "%s === %s + 1" % (n("adsToday"), o("adsToday")), n("adsToday") + " <= 10",
    n("lastAdAt") + " === now", "now - %s >= 30000" % o("lastAdAt"), same("freeUsed", "refundsToday", "dailyDay"), SAME_ENTRY])

DAILY = " && ".join([
    "%s === %s + 10" % (n("coins"), o("coins")), "%s === %s + 10" % (n("earned"), o("earned")), o("dailyDay") + " < " + TODAY, n("dailyDay") + " === " + TODAY,
    same("adsToday", "lastAdAt", "freeUsed", "refundsToday"), SAME_ENTRY])

ENTRY = " && ".join([
    n("lastKey") + " !== ''", "(%s !== %s || %s === true)" % (n("lastKey"), o("lastKey"), o("refunded")), n("refunded") + " === false", n("lastDay") + " === " + TODAY,
    same("earned", "adsToday", "lastAdAt", "dailyDay", "refundsToday"),
    "((%s === 'free' && %s && %s === %s + 1 && %s <= (%s ? 10 : 5)) || (%s === 'coins' && %s >= 20 && %s === %s - 20 && %s))" % (
        n("lastKind"), same("coins"), n("freeUsed"), o("freeUsed"), n("freeUsed"), NOADS, n("lastKind"), o("coins"), n("coins"), o("coins"), same("freeUsed"))])

REFUND = " && ".join([
    o("refunded") + " === false", n("refunded") + " === true", o("lastKey") + " !== ''", same("lastKey", "lastKind", "lastDay", "earned", "adsToday", "lastAdAt", "dailyDay"),
    "%s === %s + 1" % (n("refundsToday"), o("refundsToday")), n("refundsToday") + " <= 5",
    "((%s === 'coins' && %s === %s + 20 && %s) || (%s === 'free' && %s && %s === %s - (%s === %s ? 1 : 0)))" % (
        o("lastKind"), n("coins"), o("coins"), same("freeUsed"), o("lastKind"), same("coins"), n("freeUsed"), o("freeUsed"), o("lastDay"), o("day"))])

NORMAL = "data.exists() && %s === %s && %s === %s && ((%s) || (%s) || (%s) || (%s))" % (o("day"), TODAY, n("day"), TODAY, AD, DAILY, ENTRY, REFUND)

WALLET_VALIDATE = "newData.hasChildren([%s]) && ((%s) || (%s) || (%s))" % (", ".join("'%s'" % f for f in FIELDS), CREATE, ROLL, NORMAL)

BRANCHES = {
    "users": {
        "$uid": {
            "wallet": {
                ".read": "auth != null && auth.uid === $uid",
                ".write": "auth != null && auth.uid === $uid && newData.exists()",
                ".validate": WALLET_VALIDATE,
                "coins": {".validate": "newData.isNumber() && newData.val() >= 0"},
                "earned": {".validate": "newData.isNumber() && newData.val() >= 0"},
                "day": {".validate": "newData.isNumber()"},
                "freeUsed": {".validate": "newData.isNumber() && newData.val() >= 0"},
                "adsToday": {".validate": "newData.isNumber() && newData.val() >= 0"},
                "refundsToday": {".validate": "newData.isNumber() && newData.val() >= 0"},
                "lastAdAt": {".validate": "newData.isNumber() && newData.val() >= 0"},
                "dailyDay": {".validate": "newData.isNumber() && newData.val() >= 0"},
                "lastDay": {".validate": "newData.isNumber() && newData.val() >= 0"},
                "lastKey": {".validate": "newData.isString() && newData.val().length <= 24"},
                "lastKind": {".validate": "newData.isString() && (newData.val() === '' || newData.val() === 'free' || newData.val() === 'coins')"},
                "refunded": {".validate": "newData.isBoolean()"},
                "$other": {".validate": False},
            },
            "flags": {
                ".read": "auth != null && auth.uid === $uid",
                ".write": "auth != null && auth.uid === $uid",
                "noAds": {".validate": "newData.isBoolean() && newData.val() === true"},
                "$other": {".validate": False},
            },
            "$other": {".validate": False},
        }
    },
    "config": {".read": "auth != null", ".write": False},
}


def dumps(key, value, indent):
    body = json.dumps(value, indent=2)
    body = body.replace("\n", "\n" + " " * indent)
    return " " * indent + json.dumps(key) + ": " + body


def cut(text, key):
    """Removes a top-level (inside "rules") branch by key, text-wise, if present."""
    m = re.search(r'^    "%s": ' % re.escape(key), text, re.M)
    if not m:
        return text
    start = m.start()
    depth, i, seen = 0, m.end(), False
    while i < len(text):
        c = text[i]
        if c == '"':
            i += 1
            while text[i] != '"':
                i += 2 if text[i] == "\\" else 1
        elif c in "{[":
            depth += 1; seen = True
        elif c in "}]":
            depth -= 1
            if seen and depth == 0:
                i += 1
                break
        i += 1
    end = i
    # take the comma before (if the cut one was last) or after
    before = text[:start].rstrip()
    after = text[end:]
    if after.lstrip().startswith(","):
        after = after.lstrip()[1:]
        return before + ("\n" if not before.endswith("{") else "") + after.lstrip("\n").rjust(len(after.lstrip("\n")) + 0) if False else text[:start] + after.lstrip(" \n").join(["", ""]) if False else text[:start] + after.lstrip("\n")
    if before.endswith(","):
        before = before[:-1]
    return before + after


def main():
    check = "--check" in sys.argv
    text = RULES.read_text(encoding="utf-8")
    json.loads(text)
    clean = text
    for k in BRANCHES:
        clean = cut(clean, k)
    json.loads(clean)
    # insert before the end of "rules"
    m = re.search(r"\n  \}\n\}\s*$", clean)
    assert m, "unexpected shape of the rules file"
    head = clean[:m.start()].rstrip()
    parts = [dumps(k, v, 4) for k, v in BRANCHES.items()]
    merged = head + ",\n" + ",\n".join(parts) + clean[m.start():]
    merged = merged.rstrip() + "\n"
    obj = json.loads(merged)
    # the old branches must be exactly as they were
    old = json.loads(clean)["rules"]
    for k in old:
        assert obj["rules"][k] == old[k], k
    for k in ("live", "rooms"):
        assert k in obj["rules"]
    assert obj["rules"][".read"] is False and obj["rules"][".write"] is False
    # and every old line is still there, unchanged, in order
    old_lines = [l for l in clean.splitlines() if l.strip()]
    new_lines = merged.splitlines()
    it = iter(new_lines)
    for l in old_lines:
        assert any(l == x or l.rstrip(",") == x.rstrip(",") for x in it), "line changed: " + l
    if check:
        print("merged" if merged == text else "NOT merged / differs")
        sys.exit(0 if merged == text else 1)
    RULES.write_text(merged, encoding="utf-8", newline="\n")
    print("wrote", RULES, "- live and rooms untouched; users and config added;", len(WALLET_VALIDATE), "characters in the wallet rule")


if __name__ == "__main__":
    main()
