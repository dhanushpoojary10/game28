// Generates the 28 card game SVG sprite set.
// Run from anywhere:  node build-svgs.js
// Output goes to the parent folder (unity-assets/<category>/*.svg) plus gallery.html.
// Only basic shapes, paths and one radial gradient are used, so Unity's Vector Graphics importer reads them.
const fs = require('fs');
const path = require('path');
// Optional first argument: output folder. For the Unity project use:
//   node build-svgs.js ../../../Assets/_Game28/Art/Sprites
const OUT = process.argv[2] ? path.resolve(process.argv[2]) : path.resolve(__dirname, '..');

const C = {
  felt1: '#14503F', felt2: '#0C3429', felt3: '#071F18', paper: '#F8F0DD', paperEdge: '#D9C9A0', ink: '#17211D',
  gold: '#E2B24B', goldDeep: '#A87A22', back: '#7A1F2A', white: '#FFFFFF'
};
const files = [];
function put(dir, name, svg) {
  const d = path.join(OUT, dir);
  fs.mkdirSync(d, { recursive: true });
  fs.writeFileSync(path.join(d, name + '.svg'), svg);
  files.push({ dir, name, svg });
}
const wrap = (w, h, body, vb) => `<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}" viewBox="${vb || `0 0 ${w} ${h}`}">\n${body}\n</svg>\n`;

/* ---------- suits (white, tint in Unity) ---------- */
const SUIT = {
  spade: '<path d="M12 2c-1 4-8 7.5-8 12.2A4.3 4.3 0 0 0 11 17.6c-.1 1.7-.8 3-2 4.4h6c-1.2-1.4-1.9-2.7-2-4.4a4.3 4.3 0 0 0 7-3.4C20 9.5 13 6 12 2z"/>',
  heart: '<path d="M12 21.5C5 16.4 2.5 12.8 2.5 9A5 5 0 0 1 12 6.6 5 5 0 0 1 21.5 9c0 3.8-2.5 7.4-9.5 12.5z"/>',
  diamond: '<path d="M12 1.5l7.5 10.5L12 22.5 4.5 12z"/>',
  club: '<circle cx="12" cy="7" r="4.6"/><circle cx="6.6" cy="14.2" r="4.6"/><circle cx="17.4" cy="14.2" r="4.6"/><path d="M12 12c0 4.5-1 7.3-3.2 10h6.4C13 19.3 12 16.5 12 12z"/>'
};
for (const [k, v] of Object.entries(SUIT)) put('suits', `suit-${k}`, wrap(512, 512, `<g fill="${C.white}">${v}</g>`, '0 0 24 24'));

/* ---------- UI icons (24 grid, 2px stroke, white) ---------- */
const mic = '<rect x="9" y="3" width="6" height="11" rx="3"/><path d="M5 11a7 7 0 0 0 14 0M12 18v3"/>';
const spk = '<path d="M4 9v6h4l5 4V5L8 9H4z"/>';
const lockBody = '<rect x="5" y="11" width="14" height="9" rx="2"/>';
const ICONS = {
  lock: lockBody + '<path d="M8 11V8a4 4 0 0 1 8 0v3"/>',
  unlock: lockBody + '<path d="M8 11V8a4 4 0 0 1 7.4-2.1"/>',
  microphone: mic,
  'microphone-off': mic + '<path d="M4 4l16 16"/>',
  speaker: spk + '<path d="M16 9a4 4 0 0 1 0 6M18.5 6.5a8 8 0 0 1 0 11"/>',
  'speaker-off': spk + '<path d="M16 9l5 6M21 9l-5 6"/>',
  chat: '<path d="M4 5h16v11H9l-5 4z"/>',
  'chevron-left': '<path d="M15 5l-7 7 7 7"/>',
  'chevron-right': '<path d="M9 5l7 7-7 7"/>',
  help: '<circle cx="12" cy="12" r="9"/><path d="M9.5 9.5a2.5 2.5 0 1 1 3.6 2.2c-.8.4-1.1 1-1.1 1.8M12 17h.01"/>',
  close: '<path d="M6 6l12 12M18 6L6 18"/>',
  home: '<path d="M4 11l8-7 8 7M6 10v10h12V10M10 20v-6h4v6"/>',
  trophy: '<path d="M8 4h8v6a4 4 0 0 1-8 0V4zM8 6H5a3 3 0 0 0 3 4M16 6h3a3 3 0 0 1-3 4M12 14v4M8 20h8M10 18h4"/>',
  friends: '<circle cx="9" cy="8" r="3"/><path d="M3 20a6 6 0 0 1 12 0"/><circle cx="17" cy="9" r="2.5"/><path d="M16 14.2a5 5 0 0 1 5 5.8"/>',
  settings: '<circle cx="12" cy="12" r="3"/><circle cx="12" cy="12" r="7"/><path d="M12 2.5v2.5M12 19v2.5M2.5 12H5M19 12h2.5M5.3 5.3l1.8 1.8M16.9 16.9l1.8 1.8M5.3 18.7l1.8-1.8M16.9 7.1l1.8-1.8"/>',
  copy: '<rect x="9" y="9" width="11" height="11" rx="2"/><path d="M5 15V6a2 2 0 0 1 2-2h8"/>',
  share: '<path d="M12 15V4M8 8l4-4 4 4M5 13v6a1 1 0 0 0 1 1h12a1 1 0 0 0 1-1v-6"/>',
  plus: '<path d="M12 5v14M5 12h14"/>',
  check: '<path d="M5 12.5l4.5 4.5L19 7.5"/>',
  flag: '<path d="M6 21V4M6 5h11l-2 4 2 4H6"/>',
  globe: '<circle cx="12" cy="12" r="9"/><path d="M3 12h18"/><ellipse cx="12" cy="12" rx="4" ry="9"/>',
  bolt: '<path d="M13 2L4 14h7l-1 8 9-12h-7z"/>',
  bell: '<path d="M6 17v-6a6 6 0 0 1 12 0v6l1.5 2h-15zM10 21a2 2 0 0 0 4 0"/>',
  eye: '<path d="M2 12s4-7 10-7 10 7 10 7-4 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/>'
};
for (const [k, v] of Object.entries(ICONS)) {
  put('icons', `icon-${k}`, wrap(256, 256,`<g fill="none" stroke="${C.white}" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">${v}</g>`, '0 0 24 24'));
}

/* ---------- card parts ---------- */
put('cards', 'card-frame', wrap(200, 294, `<rect x="1" y="1" width="198" height="292" rx="26" fill="${C.paper}" stroke="${C.paperEdge}" stroke-width="2"/>`));
put('cards', 'point-badge', wrap(128, 128, `<circle cx="64" cy="64" r="62" fill="${C.ink}"/><circle cx="64" cy="64" r="51" fill="none" stroke="${C.gold}" stroke-width="4"/>`));

function lattice(x0, y0, x1, y1, step) {
  const segs = [];
  for (let c = x0 - y1; c <= x1 - y0; c += step) { // y = x - c
    const xa = Math.max(x0, c + y0), xb = Math.min(x1, c + y1);
    if (xb > xa) segs.push(`M${xa} ${xa - c}L${xb} ${xb - c}`);
  }
  for (let c = x0 + y0; c <= x1 + y1; c += step) { // y = c - x
    const xa = Math.max(x0, c - y1), xb = Math.min(x1, c - y0);
    if (xb > xa) segs.push(`M${xa} ${c - xa}L${xb} ${c - xb}`);
  }
  return segs.join('');
}
const latticeInk = '#AE693B'; // gold mixed 50% into the wine background, so no opacity is needed
put('cards', 'card-back', wrap(200, 294, [
  `<rect width="200" height="294" rx="26" fill="${C.back}"/>`,
  `<rect x="8" y="8" width="184" height="278" rx="20" fill="none" stroke="${C.paper}" stroke-width="5"/>`,
  `<rect x="16" y="16" width="168" height="262" rx="14" fill="none" stroke="${C.goldDeep}" stroke-width="2"/>`,
  `<path d="${lattice(26, 26, 174, 268, 16)}" fill="none" stroke="${latticeInk}" stroke-width="1.4" stroke-linecap="round"/>`,
  `<polygon points="100,98 132,147 100,196 68,147" fill="${C.back}" stroke="${C.gold}" stroke-width="3" stroke-linejoin="round"/>`,
  `<polygon points="100,116 118,147 100,178 82,147" fill="none" stroke="${C.gold}" stroke-width="1.6" stroke-linejoin="round"/>`
].join('\n')));

/* ---------- panels (white, tint and set alpha in Unity; 9-slice with border = radius) ---------- */
for (const r of [16, 24, 32]) {
  put('panels', `panel-r${r}`, wrap(128, 128, `<rect width="128" height="128" rx="${r}" fill="${C.white}"/>`));
  put('panels', `panel-outline-r${r}`, wrap(128, 128, `<rect x="1" y="1" width="126" height="126" rx="${r - 1}" fill="none" stroke="${C.white}" stroke-width="2"/>`));
}
let shadow = '';
for (let i = 0; i < 14; i++) {
  const o = i * 6;
  shadow += `<rect x="${o}" y="${o}" width="${256 - 2 * o}" height="${256 - 2 * o}" rx="${Math.max(10, 52 - i * 3)}" fill="#000000" fill-opacity="0.04"/>`;
}
put('panels', 'soft-shadow', wrap(256, 256, shadow));
put('panels', 'sheet-top-edge', wrap(512, 24, `<rect y="6" width="512" height="3" fill="${C.gold}"/><rect y="14" width="512" height="3" fill="${C.gold}"/>`));

/* ---------- table ---------- */
put('table', 'felt', wrap(1080, 2340,
  `<defs><radialGradient id="felt" cx="0.5" cy="0.36" r="0.8"><stop offset="0" stop-color="${C.felt1}"/><stop offset="0.55" stop-color="${C.felt2}"/><stop offset="1" stop-color="${C.felt3}"/></radialGradient></defs><rect width="1080" height="2340" fill="url(#felt)"/>`));
put('table', 'table-ring', wrap(1024, 1024, `<ellipse cx="512" cy="512" rx="470" ry="430" fill="none" stroke="${C.gold}" stroke-width="5"/>`));
let trim = `<rect y="8" width="256" height="3" fill="${C.gold}"/><rect y="37" width="256" height="3" fill="${C.gold}"/>`;
for (let k = 0; k < 4; k++) {
  const cx = 16 + 64 * k, dx = 48 + 64 * k;
  trim += `<polygon points="${cx},15 ${cx + 9},24 ${cx},33 ${cx - 9},24" fill="${C.gold}"/><circle cx="${dx}" cy="24" r="3" fill="${C.gold}"/>`;
}
put('table', 'trim-strip-tile', wrap(256, 48, trim));
put('table', 'watermark-28', wrap(1024, 768, `<g fill="none" stroke="${C.white}" stroke-width="80" stroke-linecap="round" stroke-linejoin="round">`
  + `<path d="M190 300A130 130 0 1 1 430 380C380 450 260 520 180 620L470 620"/>`
  + `<circle cx="730" cy="275" r="100"/><circle cx="730" cy="495" r="120"/></g>`));

/* ---------- avatar and rings (white, tint in Unity) ---------- */
put('avatar', 'avatar-disc', wrap(128, 128, `<circle cx="64" cy="64" r="56" fill="${C.white}"/>`));
put('avatar', 'avatar-ring', wrap(128, 128, `<circle cx="64" cy="64" r="61" fill="none" stroke="${C.white}" stroke-width="5"/>`));
put('rings', 'ring-thick', wrap(256, 256, `<circle cx="128" cy="128" r="116" fill="none" stroke="${C.white}" stroke-width="24"/>`));
put('rings', 'ring-thin', wrap(256, 256, `<circle cx="128" cy="128" r="120" fill="none" stroke="${C.white}" stroke-width="8"/>`));

/* ---------- gallery ---------- */
const SECTIONS = [
  ['suits', 'Suits', 'Tint in Unity. Black suits use ink or white, red suits use #C4362A.'],
  ['icons', 'UI icons', '24 grid, 2px stroke, white. Tint per state.'],
  ['cards', 'Card parts', 'Frame, point badge and card back.'],
  ['panels', 'Panels', 'White shapes. 9-slice with the border equal to the corner radius, tint and set alpha on the Image.'],
  ['table', 'Table', 'Felt gradient, ring, tileable trim strip and watermark (use about 5 to 20 percent alpha).'],
  ['avatar', 'Avatar', 'Disc and a separate ring so they can use different colors.'],
  ['rings', 'Timer and speaking rings', 'Use as Filled Radial 360 Images.']
];
let html = `<!doctype html><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>28 sprite set</title>
<style>body{margin:0;background:#071F18;color:#EAF3EC;font:14px/1.5 system-ui,sans-serif;padding:24px}h1{margin:0 0 4px}h2{margin:32px 0 2px;font-size:18px}p{margin:0 0 12px;color:#9DB8AB}
.g{display:flex;flex-wrap:wrap;gap:14px}.t{background:#0C3429;border-radius:12px;padding:10px;text-align:center;font-size:11px;color:#9DB8AB}.t svg{display:block;margin:0 auto 6px;max-width:100%;height:auto}
.light{background:#F8F0DD}.red svg{color:#C4362A}.big svg{height:180px;width:auto}.wide svg{width:260px}</style>
<h1>28 sprite set</h1><p>${files.length} SVG files. Generated by tools/build-svgs.js.</p>`;
for (const [dir, title, note] of SECTIONS) {
  html += `<h2>${title}</h2><p>${note}</p><div class="g">`;
  for (const f of files.filter(x => x.dir === dir)) {
    let cls = 't', size = '';
    let svg = f.svg.replace(/<svg ([^>]*?)width="(\d+)" height="(\d+)"/, (m, a, w, h) => {
      const s = dir === 'icons' ? 64 : dir === 'suits' ? 72 : dir === 'avatar' ? 72 : dir === 'rings' ? 96 : null;
      return s ? `<svg ${a}width="${s}" height="${s}"` : `<svg ${a}width="${w}" height="${h}"`;
    });
    if (dir === 'cards') cls += ' big';
    if (dir === 'table' && f.name !== 'felt') cls += ' wide';
    if (f.name === 'felt') svg = svg.replace(/width="1080" height="2340"/, 'width="120" height="260"');
    if (dir === 'panels') svg = svg.replace(/width="(\d+)" height="(\d+)"/, 'width="96" height="96"');
    if (dir === 'panels' && f.name === 'sheet-top-edge') svg = svg.replace('width="96" height="96"', 'width="260" height="24"');
    if (dir === 'panels' && f.name === 'soft-shadow') svg = svg.replace('width="96" height="96"', 'width="140" height="140"');
    if (f.name === 'suit-heart' || f.name === 'suit-diamond') svg = svg.replace(`fill="${C.white}"`, 'fill="#FF8A74"');
    html += `<div class="${cls}">${svg}${f.name}</div>`;
  }
  html += '</div>';
}
fs.writeFileSync(path.join(OUT, 'gallery.html'), html);
console.log(`Wrote ${files.length} SVG files and gallery.html to ${OUT}`);
