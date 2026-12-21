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

# The wallet is checked field by field instead of as one long expression. Every write says which kind of change it is in the field `op`
# (new, roll, ad, daily, entry or refund); each field's rule says what that field may do under each kind. All field rules must pass, so a
# write is allowed only when every field fits ONE kind. The field `seq` must go up by exactly 1 in each write (rule on the wallet's .write,
# which Firebase also evaluates for a write to a single field), so a single field cannot be changed on its own.
OP = "newData.parent().child('op').val()"
V = "newData.val()"
D = "data.val()"


def N(f): return "newData.parent().child('%s').val()" % f
def O(f): return "data.parent().child('%s').val()" % f


NOADS = "root.child('users').child($uid).child('flags').child('noAds').val() === true"
FIELDS = ["coins", "earned", "day", "freeUsed", "adsToday", "refundsToday", "lastAdAt", "dailyDay", "lastDay", "lastKey", "lastKind", "refunded", "op", "seq"]
OPS = ["new", "roll", "ad", "daily", "entry", "refund"]


def tern(cases, default):
    """cases: list of (ops, expression); the last else is `default`. Built as a chain of ?: ."""
    out = default
    for ops, expr in reversed(cases):
        cond = " || ".join("%s === '%s'" % (OP, o) for o in ops.split(","))
        out = "(%s) ? (%s) : %s" % (cond, expr, out) if "," in ops else "%s ? (%s) : %s" % (cond, expr, out)
    return out


def same(): return "%s === %s" % (V, D)


def field(base, cases, default=None):
    return {".validate": "%s && (%s)" % (base, tern(cases, default if default is not None else same()))}


NUM = "newData.isNumber() && newData.val() >= 0"
CAP = "(%s ? 10 : 5)" % NOADS

FIELD_RULES = {
    "coins": field(NUM, [
        ("new", V + " === 100"),
        ("ad", "%s === %s + 20" % (V, D)),
        ("daily", "%s === %s + 10" % (V, D)),
        ("entry", "(%s === 'free' && %s) || (%s === 'coins' && %s >= 20 && %s === %s - 20)" % (N("lastKind"), same(), N("lastKind"), D, V, D)),
        ("refund", "(%s === 'coins' && %s === %s + 20) || (%s === 'free' && %s)" % (O("lastKind"), V, D, O("lastKind"), same())),
    ]),
    "earned": field(NUM, [
        ("new", V + " === 100"),
        ("ad", "%s === %s + 20" % (V, D)),
        ("daily", "%s === %s + 10" % (V, D)),
    ]),
    "day": field("newData.isNumber()", [
        ("new", V + " === " + TODAY),
        ("roll", "%s < %s && %s === %s" % (D, TODAY, V, TODAY)),
    ], "%s === %s && %s === %s" % (D, TODAY, V, TODAY)),
    "freeUsed": field(NUM, [
        ("new,roll", V + " === 0"),
        ("entry", "%s === 'free' ? (%s === %s + 1 && %s <= %s) : %s" % (N("lastKind"), V, D, V, CAP, same())),
        ("refund", "%s === 'free' ? %s === %s - (%s === %s ? 1 : 0) : %s" % (O("lastKind"), V, D, O("lastDay"), O("day"), same())),
    ]),
    "adsToday": field(NUM, [
        ("new,roll", V + " === 0"),
        ("ad", "%s === %s + 1 && %s <= 10" % (V, D, V)),
    ]),
    "refundsToday": field(NUM, [
        ("new,roll", V + " === 0"),
        ("refund", "%s === %s + 1 && %s <= 5" % (V, D, V)),
    ]),
    "lastAdAt": field(NUM, [
        ("new", V + " === 0"),
        ("ad", "%s === now && now - %s >= 30000" % (V, D)),
    ]),
    "dailyDay": field(NUM, [
        ("new", V + " === 0"),
        ("daily", "%s < %s && %s === %s" % (D, TODAY, V, TODAY)),
    ]),
    "lastDay": field(NUM, [
        ("new", V + " === 0"),
        ("entry", V + " === " + TODAY),
    ]),
    "lastKey": field("newData.isString() && newData.val().length <= 24", [
        ("new", V + " === ''"),
        ("entry", "%s !== '' && (%s !== %s || %s === true)" % (V, V, D, O("refunded"))),
    ]),
    "lastKind": field("newData.isString() && (newData.val() === '' || newData.val() === 'free' || newData.val() === 'coins')", [
        ("new", V + " === ''"),
        ("entry", V + " !== ''"),
    ]),
    "refunded": field("newData.isBoolean()", [
        ("new", V + " === true"),
        ("entry", V + " === false"),
        ("refund", "%s === false && %s === true && %s !== ''" % (D, V, O("lastKey"))),
    ]),
    "op": {".validate": "newData.isString() && (data.parent().exists() ? (%s) : newData.val() === 'new')" % " || ".join("newData.val() === '%s'" % o for o in OPS[1:])},
    "seq": {".validate": "newData.isNumber() && newData.val() >= 1"},
}

WALLET_WRITE = "auth != null && auth.uid === $uid && newData.exists() && newData.child('seq').val() === (data.exists() ? data.child('seq').val() + 1 : 1)"
WALLET_VALIDATE = "newData.hasChildren([%s])" % ", ".join("'%s'" % f for f in FIELDS)

WALLET = {".read": "auth != null && auth.uid === $uid", ".write": WALLET_WRITE, ".validate": WALLET_VALIDATE}
WALLET.update(FIELD_RULES)
WALLET["$other"] = {".validate": False}

BRANCHES = {
    "users": {
        "$uid": {
            "wallet": WALLET,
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
    print("wrote", RULES, "- live and rooms untouched; users and config added; longest wallet expression:", max(len(v[".validate"]) for v in FIELD_RULES.values()), "characters")


if __name__ == "__main__":
    main()
