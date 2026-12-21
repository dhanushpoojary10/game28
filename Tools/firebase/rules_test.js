// Runs Docs/firebase-tests/wallet-cases.json against the "users" rules in Docs/firebase-rules.json.
//
// This is NOT the Firebase emulator (that needs Java and is not installed here). It evaluates the rule expressions with a small stand-in for
// the rules language: the expressions only use JavaScript-compatible operators plus data/newData/root snapshots, now and $uid, so the same
// text can be run as JavaScript. It checks the logic of our rules, not Firebase's own handling (cascading, size limits). Before publishing,
// also try a few writes in the console's Rules Playground.
//
//   node Tools/firebase/rules_test.js
const fs = require('fs');
const path = require('path');
const root = path.resolve(__dirname, '..', '..');
const rules = JSON.parse(fs.readFileSync(path.join(root, 'Docs', 'firebase-rules.json'), 'utf8')).rules;
const corpus = JSON.parse(fs.readFileSync(path.join(root, 'Docs', 'firebase-tests', 'wallet-cases.json'), 'utf8'));

class Snap {
  constructor(v) { this.v = v === undefined ? null : v; }
  child(p) {
    let cur = this.v;
    for (const k of String(p).split('/')) cur = cur !== null && typeof cur === 'object' && k in cur ? cur[k] : null;
    return new Snap(cur);
  }
  val() { return this.v; }
  exists() { return this.v !== null; }
  hasChildren(keys) { return this.v !== null && typeof this.v === 'object' && (!keys || keys.every(k => k in this.v && this.v[k] !== null)); }
  isNumber() { return typeof this.v === 'number'; }
  isString() { return typeof this.v === 'string'; }
  isBoolean() { return typeof this.v === 'boolean'; }
}

function evalRule(expr, ctx) {
  if (typeof expr === 'boolean') return expr;
  const fn = new Function('auth', 'now', 'data', 'newData', 'root', '$uid', '"use strict"; return (' + expr + ');');
  return !!fn(ctx.auth, ctx.now, ctx.data, ctx.newData, ctx.root, ctx.uid);
}

// Would a write of `wallet` (replacing `old`) at users/UID/wallet by UID be accepted?
function allowed(oldWallet, newWallet, now, noAds) {
  const uid = 'u1';
  const rootBefore = { users: { [uid]: { wallet: oldWallet, flags: noAds ? { noAds: true } : null } } };
  const node = rules.users.$uid.wallet;
  const ctxBase = { auth: { uid }, now, uid, root: new Snap(rootBefore) };
  const w = (data, nd) => ({ ...ctxBase, data: new Snap(data), newData: new Snap(nd) });
  if (!evalRule(node['.write'], w(oldWallet, newWallet))) return false;
  if (!evalRule(node['.validate'], w(oldWallet, newWallet))) return false;
  for (const k of Object.keys(newWallet)) {
    const childRule = node[k] || node.$other;
    if (!childRule) return false;
    if (childRule['.validate'] !== undefined && !evalRule(childRule['.validate'], w(oldWallet ? oldWallet[k] : null, newWallet[k]))) return false;
  }
  return true;
}

let bad = 0;
for (const c of corpus.cases) {
  let got;
  try { got = allowed(c.old, c.new, c.now, c.noAds); } catch (e) { got = 'ERROR ' + e.message; }
  if (got !== c.allow) { bad++; console.log('FAIL  ' + c.name + '  expected ' + c.allow + ', got ' + got); }
}

// Other places in the file
function simple(label, ok) { if (!ok) { bad++; console.log('FAIL  ' + label); } }
simple('root is closed', rules['.read'] === false && rules['.write'] === false);
simple('config is read-only for everyone', rules.config['.write'] === false && /auth != null/.test(rules.config['.read']));
simple('live and rooms are still there', !!rules.live && !!rules.rooms && !!rules.rooms.$room.toHost);
simple('users: nobody else may read a wallet', /auth\.uid === \$uid/.test(rules.users.$uid.wallet['.read']));
simple('users: no unknown children under a user', rules.users.$uid.$other['.validate'] === false);
simple('flags: noAds may only be switched on', /=== true/.test(rules.users.$uid.flags.noAds['.validate']));

console.log(corpus.cases.length + ' wallet cases, ' + bad + ' failed');
process.exit(bad ? 1 : 0);
