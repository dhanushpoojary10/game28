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
  constructor(v, parent) { this.v = v === undefined ? null : v; this.p = parent || null; }
  child(p) {
    let cur = this.v;
    for (const k of String(p).split('/')) cur = cur !== null && typeof cur === 'object' && k in cur ? cur[k] : null;
    return new Snap(cur, this);
  }
  parent() { return this.p; }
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

const OPS = ['new', 'roll', 'ad', 'daily', 'entry', 'refund'];

// Would a write of the whole wallet `newWallet` (it carries its own "op" and "seq") replacing `oldWallet` at users/UID/wallet by UID be accepted?
function acceptedWrite(oldWallet, newWallet, now, noAds) {
  const uid = 'u1';
  const rootBefore = { users: { [uid]: { wallet: oldWallet, flags: noAds ? { noAds: true } : null } } };
  const node = rules.users.$uid.wallet;
  const base = { auth: { uid }, now, uid, root: new Snap(rootBefore) };
  const oldSnap = new Snap(oldWallet), newSnap = new Snap(newWallet);
  const at = (data, nd) => ({ ...base, data, newData: nd });
  if (!evalRule(node['.write'], at(oldSnap, newSnap))) return false;
  if (!evalRule(node['.validate'], at(oldSnap, newSnap))) return false;
  for (const k of Object.keys(newWallet)) {
    const childRule = node[k] || node.$other;
    if (!childRule) return false;
    if (childRule['.validate'] !== undefined && !evalRule(childRule['.validate'], at(oldSnap.child(k), newSnap.child(k)))) return false;
  }
  return true;
}

// The corpus lists wallets, not ops or counters. Each attempt below is one phone's write: the right counter, and a claimed kind of change.
function attempts(oldWallet, newWallet, now, noAds, op) {
  const seq = oldWallet ? 7 : 0;
  const oldW = oldWallet ? { ...oldWallet, seq } : null;
  return (op ? [op] : OPS).map(o => acceptedWrite(oldW, { ...newWallet, seq: seq + 1, op: o }, now, noAds) ? o : null).filter(Boolean);
}

let bad = 0;
for (const c of corpus.cases) {
  let got, passed = [];
  try { passed = attempts(c.old, c.new, c.now, c.noAds, null); got = passed.length > 0; } catch (e) { got = 'ERROR ' + e.message; }
  if (got !== c.allow) { bad++; console.log('FAIL  ' + c.name + '  expected ' + c.allow + ', got ' + got + ' ' + passed); }
  else if (c.allow && !(passed.length === 1 && passed[0] === c.op)) { bad++; console.log('FAIL  ' + c.name + '  allowed as ' + passed + ', expected only ' + c.op); }
}

// A single field cannot be changed on its own: the wallet's .write needs seq to go up by one, and a one-field write leaves it where it was.
{
  const w = { ...corpus.cases.find(c => c.name === 'ad: +20 coins').old, seq: 7, op: 'ad' };
  const ctx = (data, nd) => ({ auth: { uid: 'u1' }, now: corpus.now, uid: 'u1', root: new Snap({ users: { u1: { wallet: w } } }), data, newData: nd });
  const after = { ...w, coins: 5000 };                  // someone writes users/u1/wallet/coins = 5000
  const oneField = evalRule(rules.users.$uid.wallet['.write'], ctx(new Snap(w), new Snap(after)));
  if (oneField) { bad++; console.log('FAIL  a write of one field alone is accepted'); }
  const replay = evalRule(rules.users.$uid.wallet['.write'], ctx(new Snap(w), new Snap({ ...w, seq: 7 })));
  if (replay) { bad++; console.log('FAIL  a write that repeats the counter is accepted'); }
  const skip = evalRule(rules.users.$uid.wallet['.write'], ctx(new Snap(w), new Snap({ ...w, seq: 9 })));
  if (skip) { bad++; console.log('FAIL  a write that skips the counter is accepted'); }
}
// No rule in the wallet is long any more
for (const [k, v] of Object.entries(rules.users.$uid.wallet)) if (v && typeof v['.validate'] === 'string' && v['.validate'].length > 1200) { bad++; console.log('FAIL  rule for ' + k + ' is ' + v['.validate'].length + ' characters'); }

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
