// Renders one artifact page with headless Edge over the DevTools protocol.
// usage: node cdp.mjs <url> <out.png> [dump.txt]
// Waits for fonts, takes a 1080 x 2340 screenshot and saves the text of #dump (element rectangles) when present.
import { spawn } from 'node:child_process';
import { writeFileSync, mkdtempSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

const [url, png, dumpPath] = process.argv.slice(2);
const edge = 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';
const port = 9300 + Math.floor(Math.random() * 500);
const dir = mkdtempSync(join(tmpdir(), 'edge-'));
const proc = spawn(edge, ['--headless=new', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=1', `--remote-debugging-port=${port}`,
  `--user-data-dir=${dir}`, '--window-size=1080,2340', '--no-first-run', '--remote-allow-origins=*', 'about:blank'], { stdio: 'ignore' });

const sleep = ms => new Promise(r => setTimeout(r, ms));
let list;
for (let i = 0; i < 60; i++) {
  try { list = await (await fetch(`http://127.0.0.1:${port}/json`)).json(); if (list.some(t => t.type === 'page' && t.url === 'about:blank')) break; } catch { }
  await sleep(250);
}
const page = list.find(t => t.type === 'page' && t.url === 'about:blank');
const ws = new WebSocket(page.webSocketDebuggerUrl);
await new Promise(r => ws.addEventListener('open', r));
ws.addEventListener('close', e => console.log('ws close', e.code)); ws.addEventListener('error', e => console.log('ws error', e.message));
let id = 0; const pend = new Map();
ws.addEventListener('message', e => { const m = JSON.parse(e.data); if (m.id && pend.has(m.id)) { pend.get(m.id)(m); pend.delete(m.id); } });
const send = (method, params = {}) => new Promise(r => { const i = ++id; pend.set(i, r); ws.send(JSON.stringify({ id: i, method, params })); });

await send('Emulation.setDeviceMetricsOverride', { width: 1080, height: 2340, deviceScaleFactor: 1, mobile: false });
await send('Page.navigate', { url });
await sleep(1500);
for (let i = 0; i < 40; i++) {
  const r = await send('Runtime.evaluate', { expression: "document.readyState === 'complete' && (!location.hash.startsWith('#parity') || !!document.getElementById('dump'))" });
  if (r.result?.result?.value) break;
  await sleep(300);
}
await sleep(600);
if (dumpPath) {
  const r = await send('Runtime.evaluate', { expression: "(document.getElementById('dump')||{}).textContent||''" });
  writeFileSync(dumpPath, r.result?.result?.value ?? '');
}
const shot = await send('Page.captureScreenshot', { format: 'png', clip: { x: 0, y: 0, width: 1080, height: 2340, scale: 1 }, captureBeyondViewport: false });
writeFileSync(png, Buffer.from(shot.result.data, 'base64'));
await send('Browser.close').catch(() => {});
proc.kill();
process.exit(0);
