import os, sys, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cards import *

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'out', 'project')
os.makedirs(OUT, exist_ok=True)

BEFORE = {'deco': '/_blob/fe2bb7dc9f1ddeb462de706b9a1a7865', 'heir': '/_blob/b9d509b9b514dfc31f890b567f730419',
          'tour': '/_blob/a6b1a4ff541104b56299982d20a28dee', 'obs': '/_blob/6835941ad087df180ad4f96fcce8981a'}

FONT_LINK = ('<link href="https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;700&family=Josefin+Sans:wght@700'
             '&family=Playfair+Display:wght@900&family=Archivo:wght@800&family=Manrope:wght@800&display=swap" rel="stylesheet">')

HELMET = f'''<helmet>
{FONT_LINK}
<style>
body{{margin:0}}
.cd{{display:block;flex:none}}
.sheet{{display:grid;grid-template-columns:repeat(8,minmax(0,1fr));gap:12px}}
.t{{font-family:Inter,system-ui,sans-serif}}
</style>
</helmet>'''


def page(title, w, h, body):
    return f'''<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>{title}</title>
<script src="./support.js"></script>
</head>
<body>
<x-dc>
{HELMET}
{DEFS}
<div class="t" style="width:{w}px;height:{h}px;box-sizing:border-box;position:relative;overflow:hidden;{body[0]}">
{body[1]}
</div>
</x-dc>
<script type="text/x-dc" data-dc-script data-props='{{"$preview":{{"width":{w},"height":{h}}}}}'>
class Component extends DCLogic {{
renderVals() {{ return {{}}; }}
}}
</script>
</body>
</html>
'''


def sw(c, label, light=True):
    return (f'<div style="display:flex;align-items:center;gap:8px"><span style="width:26px;height:26px;border-radius:6px;background:{c};'
            f'border:1px solid rgba(255,255,255,.35);flex:none"></span><span style="font-size:13px;font-weight:600">{label} <span style="opacity:.85;font-weight:500">{c}</span></span></div>')


# ---------------------------------------------------------------- theme boards
THEME_BG = {'deco': ('#2F0B14', '#F3E3C0', '#D9BC86'), 'heir': ('#241810', '#F1E6CC', '#D6BE8E'),
            'tour': ('#0E1F17', '#F4F6F2', '#BFD0C6'), 'obs': ('#0B1430', '#EEE4C8', '#C9C0A2')}
THEME_TAG = {'deco': 'A', 'heir': 'B', 'tour': 'C', 'obs': 'D'}
THEME_FACTS = {
    'deco': ('Josefin Sans Bold for every rank, set large and geometric.',
             'Gold stepped-corner frame with a faint sunburst behind the pips; court cards sit in a stepped Art Deco arch.',
             'Before: 9, J and A carried tiny diamond dots for points, and the court cards were a small letter in a box.'),
    'heir': ('Playfair Display Black, upright with lining numerals. The old italic made Q look like 2 and J like 7.',
             'Engraved double border with a dotted inner rule; court cards sit in an oval medallion.',
             'Before: hairline pips and italic capitals; the J, Q and K were hard to tell apart and to read.'),
    'tour': ('Archivo ExtraBold: heavy, plain, scoreboard-like.',
             'Clean square rule with a faint ruled grid; court cards in a plain panel. Four-colour suits are gone: clubs are black, diamonds are red.',
             'Before: clubs were green and diamonds blue, on a green table, and the point badges were green too.'),
    'obs': ('Manrope ExtraBold. Marcellus was too thin to read at hand size.',
            'Double rule with a faint orbit ring and a few stars; court cards in a pill-shaped panel.',
            'Before: thin index, spades and clubs in the same navy, and three near-identical medallion court cards.'),
}


def theme_board(tk):
    t = THEMES[tk]
    bg, fg, soft = THEME_BG[tk]
    f1, f2, f3 = THEME_FACTS[tk]
    hand = [('J', 'S'), ('9', 'H'), ('A', 'C'), ('10', 'D'), ('K', 'S'), ('Q', 'H'), ('8', 'C'), ('7', 'D')]
    trick = [('K', 'H'), ('10', 'S'), ('9', 'D'), ('J', 'C')]
    small = [('J', 'S'), ('9', 'H'), ('A', 'C'), ('10', 'D'), ('Q', 'H'), ('K', 'C'), ('8', 'D'), ('7', 'S')]
    cw = 124
    sheet_html = '<div style="display:grid;grid-template-columns:repeat(8,%dpx);gap:12px">%s</div>' % (
        cw, ''.join(card(tk, r, s, f'width:{cw}px') for s in SUITS for r in RANKS))
    # trick: four cards around a small table
    pos = [(70, 0, -4), (0, 62, -10), (140, 62, 9), (70, 126, 3)]
    trick_html = f'<div style="position:relative;width:{240 + 40}px;height:{126 + 126 + 30}px">' + ''.join(
        card(tk, r, s, f'position:absolute;left:{x + 20}px;top:{y + 10}px;width:90px;transform:rotate({a}deg);filter:drop-shadow(0 3px 5px rgba(0,0,0,.4))')
        for (r, s), (x, y, a) in zip(trick, pos)) + '</div>'
    small_html = '<div style="display:flex;gap:8px">' + ''.join(card(tk, r, s, 'width:56px') for r, s in small) + '</div>'
    body = f'''<div style="position:absolute;left:48px;top:40px;right:48px;display:flex;align-items:center;gap:20px">
<div style="width:56px;height:56px;border-radius:50%;background:{t["badge"]};color:{t["badgeInk"]};display:grid;place-items:center;font-weight:700;font-size:26px;flex:none">{THEME_TAG[tk]}</div>
<div style="flex:1"><h1 style="margin:0;font-size:40px;line-height:1.05;font-weight:700;color:{fg}">{t["name"]}</h1>
<p style="margin:6px 0 0;font-size:16px;line-height:1.4;color:{soft}">All 32 cards. Black and red only, a gold coin on scoring cards, a crest on every court card.</p></div>
<div style="display:flex;gap:22px;color:{fg}">{sw(t["ink"], "Black suits")}{sw(t["red"], "Red suits")}{sw(t["badge"], "Points coin")}</div>
</div>
<div style="position:absolute;left:48px;top:136px">{sheet_html}</div>
<div style="position:absolute;left:1180px;top:136px;width:252px;color:{fg}">
<p style="margin:0 0 6px;font-size:12px;font-weight:700;letter-spacing:.14em;color:{soft}">TYPE</p>
<p style="margin:0 0 18px;font-size:14px;line-height:1.45">{f1}</p>
<p style="margin:0 0 6px;font-size:12px;font-weight:700;letter-spacing:.14em;color:{soft}">FRAME AND COURT PANEL</p>
<p style="margin:0 0 18px;font-size:14px;line-height:1.45">{f2}</p>
<p style="margin:0 0 6px;font-size:12px;font-weight:700;letter-spacing:.14em;color:{soft}">WHAT WAS WRONG</p>
<p style="margin:0 0 14px;font-size:14px;line-height:1.45">{f3}</p>
<p style="margin:0 0 6px;font-size:12px;font-weight:700;letter-spacing:.14em;color:{soft}">BEFORE</p>
<img src="{BEFORE[tk]}" alt="The previous {t["name"]} card faces, all 32" style="width:252px;height:auto;border-radius:8px;display:block">
</div>
<div style="position:absolute;left:48px;top:884px;color:{fg}">
<p style="margin:0 0 4px;font-size:12px;font-weight:700;letter-spacing:.14em;color:{soft}">IN YOUR HAND</p>
{fan(tk, hand, 112, 44, 3.2)}
</div>
<div style="position:absolute;left:620px;top:884px;color:{fg}">
<p style="margin:0 0 4px;font-size:12px;font-weight:700;letter-spacing:.14em;color:{soft}">ON THE TABLE</p>
{trick_html}
</div>
<div style="position:absolute;left:940px;top:884px;width:492px;color:{fg}">
<p style="margin:0 0 10px;font-size:12px;font-weight:700;letter-spacing:.14em;color:{soft}">SMALLEST SIZE (56 PX WIDE)</p>
{small_html}
<p style="margin:14px 0 0;font-size:13px;line-height:1.45;color:{soft}">Rank, suit and the coin still read at the size cards shrink to when they are played to the table.</p>
</div>'''
    return page(f'{t["name"]} card faces', 1480, 1230, (f'background:{bg}', body))


# --------------------------------------------------------------------- overview
def mini_label(txt, c='#D8CDB6'):
    return f'<p style="margin:0 0 6px;font-size:12px;font-weight:700;letter-spacing:.14em;color:{c}">{txt}</p>'


def tile(x, y, w, h, title, text, inner):
    return (f'<div style="position:absolute;left:{x}px;top:{y}px;width:{w}px;height:{h}px;box-sizing:border-box;border:1px solid rgba(241,233,214,.22);border-radius:14px;padding:20px 22px;color:#F1E9D6">'
            f'<h3 style="margin:0 0 8px;font-size:19px;line-height:1.2;font-weight:700">{title}</h3>'
            f'<p style="margin:0 0 14px;font-size:14px;line-height:1.5;color:#D8CDB6">{text}</p>{inner}</div>')


def glyph(sym, c, size=44):
    return f'<svg viewBox="0 0 100 100" width="{size}" height="{size}" aria-hidden="true"><use href="#{sym}" fill="{c}"/></svg>'


def overview():
    d = THEMES['deco']
    heirs = THEMES['heir']
    # tile contents
    swatches = ('<div style="display:flex;gap:10px;align-items:center"><span style="display:flex;gap:6px;background:#F6EBD3;border-radius:10px;padding:6px 8px">'
                + glyph('sp', d['ink']) + glyph('cl', d['ink']) + glyph('ht', d['red']) + glyph('dm', d['red']) + '</span>'
                + '<span style="width:1px;height:40px;background:rgba(241,233,214,.3);margin:0 6px"></span>'
                + '<span style="display:flex;flex-direction:column;gap:6px;font-size:12px;color:#D8CDB6"><span style="display:flex;align-items:center;gap:8px">'
                + glyph('cl', '#17824B', 22) + '<s>green clubs</s></span><span style="display:flex;align-items:center;gap:8px">' + glyph('dm', '#1F5FBF', 22) + '<s>blue diamonds</s></span></span></div>')
    fan3 = '<div style="position:relative;height:120px">' + ''.join(
        card('deco', r, s, f'position:absolute;left:{i * 52}px;top:{abs(i - 1) * 3}px;width:82px;transform:rotate({(i - 1) * 4}deg);transform-origin:50% 140%;filter:drop-shadow(0 3px 5px rgba(0,0,0,.4))')
        for i, (r, s) in enumerate([('J', 'H'), ('9', 'S'), ('A', 'D')])) + '</div>'
    coins = ('<div style="display:flex;gap:10px">' + ''.join(
        f'<div style="text-align:center;font-size:12px;color:#D8CDB6"><div style="width:48px;height:48px;border-radius:50%;background:{d["badge"]};border:2px solid {d["badgeInk"]};color:{d["badgeInk"]};display:grid;place-items:center;font-weight:700;font-size:24px;margin:0 auto 4px">{p}</div>{n}</div>'
        for n, p in (('Jack', 3), ('Nine', 2), ('Ace', 1), ('Ten', 1))) + '<div style="margin-left:10px;font-size:13px;line-height:1.4;color:#D8CDB6;align-self:center">4 suits x 7 points<br>= 28 in the pack</div></div>')
    crests = ('<div style="display:flex;gap:12px">' + ''.join(
        f'<div style="text-align:center;font-size:12px;color:#D8CDB6"><div style="background:#F6EBD3;border-radius:10px;padding:8px;margin-bottom:6px">{glyph(sym, d["ink"], 56)}</div><div>{n}</div></div>'
        for sym, n in (('jack', 'Jack: sword'), ('queen', 'Queen: pearl crown'), ('king', 'King: cross crown'))) + '</div>')
    pips = '<div style="display:flex;gap:8px">' + ''.join(card('deco', r, 'H', 'width:62px') for r in ('7', '8', '9', '10')) + '</div>'
    frames = '<div style="display:flex;gap:10px">' + ''.join(
        f'<div style="text-align:center;font-size:11px;color:#D8CDB6">{card(k, "K", "H", "width:66px;margin-bottom:4px")}{THEMES[k]["name"]}</div>' for k in THEMES) + '</div>'
    order = '<div style="display:flex;gap:12px">' + ''.join(card('deco', r, 'H', 'width:112px') for r in ('J', '9', 'A', '10', 'K', 'Q', '8', '7')) + '</div>'
    before = ''.join(
        f'<div style="position:absolute;left:{48 + i * 357}px;top:204px;width:333px;color:#F1E9D6"><img src="{BEFORE[k]}" alt="Previous {THEMES[k]["name"]} faces" style="width:333px;height:auto;border-radius:8px;display:block">'
        f'<p style="margin:10px 0 0;font-size:13px;line-height:1.45;color:#D8CDB6"><b style="color:#F1E9D6">{THEMES[k]["name"]}.</b> {txt}</p></div>'
        for i, (k, txt) in enumerate((
            ('deco', 'Index about 12% of the card and thin; court cards are a tiny letter in a frame; points shown as tiny diamond dots nobody decodes.'),
            ('heir', 'Italic display capitals: Q reads as 2, J as 7. Hairline pips. Court cards differ only by the letter.'),
            ('tour', 'Four-colour suits: green clubs and blue diamonds, on a green table, with green point badges.'),
            ('obs', 'Hairline index; spades and clubs share one navy; the three court cards are near-identical medallions.'))))
    body = f'''<div style="position:absolute;left:48px;top:40px;right:48px;color:#F1E9D6">
<h1 style="margin:0;font-size:46px;line-height:1.05;font-weight:700">Card faces v2</h1>
<p style="margin:10px 0 0;font-size:18px;line-height:1.45;color:#D8CDB6;max-width:1000px">Players could not tell some cards apart, and the green cards in Tournament were confusing. Every card in all four themes is redrawn so rank, suit and points read at a glance, in two colours only.</p>
</div>
<div style="position:absolute;left:48px;top:166px;color:#F1E9D6">{mini_label("BEFORE: WHAT PLAYERS WERE STRUGGLING WITH")}</div>
{before}
<div style="position:absolute;left:48px;top:560px;color:#F1E9D6">{mini_label("WHAT CHANGED, IN SIX RULES")}</div>
{tile(48, 588, 452, 270, "1. Two colours, no green", "Black and red only. Spades and clubs, hearts and diamonds are told apart by their shape, drawn larger and heavier. The four-colour option is removed.", swatches)}
{tile(514, 588, 452, 270, "2. An index you can read in a fan", "Rank and suit take the left quarter of the card, in a heavy face at about 20% of the card height: the strip that stays visible when cards overlap in your hand.", fan3)}
{tile(980, 588, 452, 270, "3. A gold coin marks every scoring card", "Jack 3, Nine 2, Ace 1, Ten 1. The coin sits under the suit in the corner index, so it is seen in the hand too. King, Queen, 8 and 7 have no coin.", coins)}
{tile(48, 872, 452, 270, "4. Court cards you can tell apart", "Each court card has its own crest in the suit colour, plus a large rank letter and the suit: a sword, a pearl crown and a cross crown.", crests)}
{tile(514, 872, 452, 270, "5. Standard pip layouts", "7, 8, 9 and 10 use the layouts every card player knows, with larger pips and clear space around the corner index.", pips)}
{tile(980, 872, 452, 270, "6. The theme lives in the frame", "Fonts, borders, the court panel shape and faint background ornaments differ by theme; the reading layer on top is identical.", frames)}
<div style="position:absolute;left:48px;top:1170px;color:#F1E9D6">{mini_label("STRENGTH ORDER IN 28, SHOWN ON THE VELVET ROOM FACES")}
<div style="margin-top:6px">{order}</div>
<p style="margin:12px 0 0;font-size:14px;line-height:1.5;color:#D8CDB6;max-width:1100px">Jack beats Nine, Ace, Ten, King, Queen, 8, 7. The coins follow the same order for the first four, so the cards that win tricks are also the ones that carry points.</p></div>
<div style="position:absolute;left:48px;top:1460px;width:1384px;box-sizing:border-box;border:1px solid rgba(241,233,214,.22);border-radius:14px;padding:18px 22px;color:#F1E9D6">
<p style="margin:0 0 6px;font-size:12px;font-weight:700;letter-spacing:.14em;color:#D8CDB6">HOW THIS REACHES THE GAME (NOT STARTED)</p>
<p style="margin:0;font-size:14px;line-height:1.6;color:#D8CDB6">The 128 faces become PNGs at 500 x 700 with the same file names in Art/Themes, so the game loads them unchanged. Four-colour suits are switched off in Themes.cs (Tournament). Nothing in the game has been changed yet: this is the design for review.</p>
</div>'''
    return page('Card faces v2 overview', 1480, 1600, ('background:#17151A', body))


def write(name, html):
    open(os.path.join(OUT, name), 'w', encoding='utf-8').write(html)


write('Main.dc.html', overview())
files = {'deco': 'A-Velvet-Room.dc.html', 'heir': 'B-Heirloom.dc.html', 'tour': 'C-Tournament.dc.html', 'obs': 'D-Observatory.dc.html'}
for k, fn in files.items():
    write(fn, theme_board(k))

idx = {"v": 3, "createdOnFiles": {"v": 1, "at": "2026-12-04T10:00:00Z"}, "title": "Game 28 Card Faces v2",
       "launch": {"view": "canvas"}, "pages": [],
       "boards": {"Main.dc.html": {"x": 0, "y": 0, "w": 1480, "h": 1600, "title": "Overview: what changed and why"},
                  files['deco']: {"x": 0, "y": 1960, "w": 1480, "h": 1230, "title": "A · Velvet Room"},
                  files['heir']: {"x": 1560, "y": 1960, "w": 1480, "h": 1230, "title": "B · Heirloom"},
                  files['tour']: {"x": 0, "y": 3430, "w": 1480, "h": 1230, "title": "C · Tournament"},
                  files['obs']: {"x": 1560, "y": 3430, "w": 1480, "h": 1230, "title": "D · Observatory"}},
       "order": ["Main.dc.html"] + list(files.values()),
       "notes": {"t1": {"x": 0, "y": 1730, "text": "The four themes, all 32 cards each", "kind": "title1", "maxW": 3040}},
       "designSystems": []}
open(os.path.join(OUT, 'canvas.json'), 'w', encoding='utf-8').write(json.dumps(idx, indent=1))
print({fn: os.path.getsize(os.path.join(OUT, fn)) for fn in os.listdir(OUT)})
