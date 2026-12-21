# Generates static SVG markup for the improved Game 28 card faces (4 themes x 32 cards).
import math

RANKS = ['7', '8', '9', '10', 'J', 'Q', 'K', 'A']
SUITS = ['S', 'H', 'D', 'C']
SUITNAME = {'S': 'spades', 'H': 'hearts', 'D': 'diamonds', 'C': 'clubs'}
RANKNAME = {'7': 'Seven', '8': 'Eight', '9': 'Nine', '10': 'Ten', 'J': 'Jack', 'Q': 'Queen', 'K': 'King', 'A': 'Ace'}
POINTS = {'J': 3, '9': 2, 'A': 1, '10': 1}
SUITSYM = {'S': 'sp', 'H': 'ht', 'D': 'dm', 'C': 'cl'}

THEMES = {
    'deco': dict(name='Velvet Room', ink='#17141A', red='#B8122B', p0='#FCF6E6', p1='#F0E1BE', edge='#C9AA66', gold='#B8893A',
                 badge='#E2B65A', badgeInk='#2A0A10', font="'Josefin Sans', sans-serif", fw=700, panel='#F6EAD0', panelLine='#B8893A'),
    'heir': dict(name='Heirloom', ink='#1B1714', red='#B3202B', p0='#FAF3E2', p1='#EFE3C6', edge='#C4AE80', gold='#A8843E',
                 badge='#D6B46A', badgeInk='#1E150D', font="'Playfair Display', serif", fw=900, panel='#F4EAD2', panelLine='#A8843E'),
    'tour': dict(name='Tournament', ink='#14171A', red='#D3213A', p0='#FFFFFF', p1='#F3F5F0', edge='#CBD2C8', gold='#C79A2A',
                 badge='#F0BF48', badgeInk='#111111', font="'Archivo', sans-serif", fw=800, panel='#F2F4EF', panelLine='#C3CBC0'),
    'obs': dict(name='Observatory', ink='#101834', red='#B5213B', p0='#FAF4E4', p1='#EEE3C8', edge='#C9B88A', gold='#B8964A',
                badge='#E6C677', badgeInk='#0B1430', font="'Manrope', sans-serif", fw=800, panel='#F3ECD8', panelLine='#B8964A'),
}

SYMBOLS = (
    '<symbol id="sp" viewBox="0 0 100 100"><path d="M50 4C58 22 93 38 93 62C93 77 80 86 66 82C62 81 58 79 55 76C56 85 60 92 69 96L31 96C40 92 44 85 45 76C42 79 38 81 34 82C20 86 7 77 7 62C7 38 42 22 50 4Z"/></symbol>'
    '<symbol id="ht" viewBox="0 0 100 100"><path d="M50 94C14 66 4 48 4 31C4 15 16 6 30 6C40 6 47 12 50 21C53 12 60 6 70 6C84 6 96 15 96 31C96 48 86 66 50 94Z"/></symbol>'
    '<symbol id="dm" viewBox="0 0 100 100"><path d="M50 2L90 50L50 98L10 50Z"/></symbol>'
    '<symbol id="cl" viewBox="0 0 100 100"><circle cx="50" cy="27" r="22"/><circle cx="26" cy="62" r="22"/><circle cx="74" cy="62" r="22"/><path d="M43 58C43 76 40 88 33 96L67 96C60 88 57 76 57 58Z"/></symbol>'
    '<symbol id="jack" viewBox="0 0 100 100"><path d="M50 2L60 14V66H40V14Z"/><rect x="47.5" y="16" width="5" height="46" fill="#fff" opacity=".45"/><rect x="16" y="66" width="68" height="10" rx="4"/><rect x="44" y="76" width="12" height="14"/><circle cx="50" cy="94" r="6"/></symbol>'
    '<symbol id="queen" viewBox="0 0 100 100"><path d="M10 34L23 58L30 28L41 58L50 18L59 58L70 28L77 58L90 34L85 80H15Z"/><circle cx="10" cy="30" r="6"/><circle cx="30" cy="22" r="6"/><circle cx="50" cy="12" r="7"/><circle cx="70" cy="22" r="6"/><circle cx="90" cy="30" r="6"/><rect x="13" y="80" width="74" height="12" rx="3"/><circle cx="30" cy="68" r="4" fill="#fff" opacity=".7"/><circle cx="50" cy="68" r="4" fill="#fff" opacity=".7"/><circle cx="70" cy="68" r="4" fill="#fff" opacity=".7"/></symbol>'
    '<symbol id="king" viewBox="0 0 100 100"><path d="M8 38L32 58L50 30L68 58L92 38L86 80H14Z"/><circle cx="8" cy="34" r="6"/><circle cx="92" cy="34" r="6"/><rect x="45.5" y="2" width="9" height="30" rx="1.5"/><rect x="36" y="11" width="28" height="9" rx="1.5"/><rect x="12" y="80" width="76" height="12" rx="3"/><circle cx="32" cy="68" r="4" fill="#fff" opacity=".7"/><circle cx="50" cy="68" r="4" fill="#fff" opacity=".7"/><circle cx="68" cy="68" r="4" fill="#fff" opacity=".7"/></symbol>'
)

GRADS = ''.join(
    f'<linearGradient id="pp-{k}" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="{t["p0"]}"/><stop offset="1" stop-color="{t["p1"]}"/></linearGradient>'
    for k, t in THEMES.items())

DEFS = f'<svg width="0" height="0" style="position:absolute" aria-hidden="true"><defs>{SYMBOLS}{GRADS}</defs></svg>'


def suit_color(t, s):
    return t['red'] if s in 'HD' else t['ink']


def use(sym, cx, cy, size, fill, rot=0):
    x, y = cx - size / 2, cy - size / 2
    tr = f' transform="rotate({rot} {cx:g} {cy:g})"' if rot else ''
    return f'<use href="#{sym}" x="{x:g}" y="{y:g}" width="{size:g}" height="{size:g}" fill="{fill}"{tr}/>'


def pip_positions(rank):
    L, C, R = 93, 125, 157
    top, bot = 70, 280
    h = bot - top
    P = []
    if rank == '7':
        for y in (top, top + h / 2, bot):
            P += [(L, y), (R, y)]
        P.append((C, top + h / 4))
    elif rank == '8':
        for y in (top, top + h / 2, bot):
            P += [(L, y), (R, y)]
        P += [(C, top + h / 4), (C, top + 3 * h / 4)]
    elif rank == '9':
        for k in range(4):
            y = top + h * k / 3
            P += [(L, y), (R, y)]
        P.append((C, top + h / 2))
    elif rank == '10':
        for k in range(4):
            y = top + h * k / 3
            P += [(L, y), (R, y)]
        P += [(C, top + h / 6), (C, top + 5 * h / 6)]
    return P


def frame(tk, t):
    g, e = t['gold'], t['edge']
    if tk == 'deco':
        rays = ''.join(
            f'<line x1="125" y1="350" x2="{125 + 420 * math.cos(math.radians(a)):.1f}" y2="{350 - 420 * math.sin(math.radians(a)):.1f}"/>'
            for a in range(20, 161, 10))
        return (f'<g stroke="{g}" stroke-opacity=".16" stroke-width="2">{rays}</g>'
                f'<path d="M20 8H230L242 20V330L230 342H20L8 330V20Z" fill="none" stroke="{g}" stroke-width="2.4"/>'
                f'<path d="M24 14H226L236 24V326L226 336H24L14 326V24Z" fill="none" stroke="{g}" stroke-width="1" opacity=".7"/>')
    if tk == 'heir':
        return (f'<rect x="9" y="9" width="232" height="332" rx="11" fill="none" stroke="{g}" stroke-width="2.4"/>'
                f'<rect x="15" y="15" width="220" height="320" rx="7" fill="none" stroke="{g}" stroke-width="1.4" stroke-dasharray="1 5" stroke-linecap="round"/>'
                + ''.join(f'<circle cx="{x}" cy="{y}" r="3.2" fill="{g}"/>' for x, y in ((9, 9), (241, 9), (9, 341), (241, 341))))
    if tk == 'tour':
        return (f'<rect x="8" y="8" width="234" height="334" rx="6" fill="none" stroke="{e}" stroke-width="2"/>'
                f'<g stroke="{e}" stroke-width="1" opacity=".55">' + ''.join(f'<line x1="70" y1="{y}" x2="180" y2="{y}"/>' for y in range(60, 300, 30)) + '</g>')
    stars = ''.join(f'<circle cx="{x}" cy="{y}" r="{r}" fill="{g}" opacity=".6"/>' for x, y, r in
                    ((190, 64, 2.2), (204, 120, 1.6), (60, 230, 1.8), (196, 258, 2), (88, 320, 1.6), (160, 40, 1.4)))
    return (f'<rect x="9" y="9" width="232" height="332" rx="16" fill="none" stroke="{g}" stroke-width="2.2"/>'
            f'<rect x="15" y="15" width="220" height="320" rx="11" fill="none" stroke="{g}" stroke-width="1" opacity=".6"/>'
            f'<circle cx="125" cy="175" r="104" fill="none" stroke="{g}" stroke-width="1.2" opacity=".28"/>{stars}')


def panel(tk, t):
    pl, pf = t['panelLine'], t['panel']
    if tk == 'deco':
        return f'<path d="M72 300V112H90V88H106V64H144V88H160V112H178V300Z" fill="{pf}" stroke="{pl}" stroke-width="2.4"/>'
    if tk == 'heir':
        return (f'<ellipse cx="125" cy="182" rx="56" ry="124" fill="{pf}" stroke="{pl}" stroke-width="2.4"/>'
                f'<ellipse cx="125" cy="182" rx="50" ry="118" fill="none" stroke="{pl}" stroke-width="1" opacity=".7"/>')
    if tk == 'tour':
        return f'<rect x="72" y="58" width="106" height="244" rx="5" fill="{pf}" stroke="{pl}" stroke-width="2"/>'
    return f'<rect x="72" y="58" width="106" height="244" rx="53" fill="{pf}" stroke="{pl}" stroke-width="2.4"/>'


def index_block(t, rank, suit, col):
    fs = 50 if rank == '10' else 70
    ls = ' letter-spacing="-2"' if rank == '10' else ''
    s = (f'<text x="36" y="76" text-anchor="middle" font-family="{t["font"]}" font-weight="{t["fw"]}" font-size="{fs}"{ls} style="font-variant-numeric:lining-nums" fill="{col}">{rank}</text>'
         + use(SUITSYM[suit], 36, 106, 36, col))
    if rank in POINTS:
        s += (f'<circle cx="36" cy="147" r="16" fill="{t["badge"]}" stroke="{t["badgeInk"]}" stroke-width="1.6"/>'
              f'<text x="36" y="154" text-anchor="middle" font-family="\'Archivo\', \'Manrope\', sans-serif" font-weight="800" font-size="21" fill="{t["badgeInk"]}">{POINTS[rank]}</text>')
    return s


def card(tk, rank, suit, style=''):
    t = THEMES[tk]
    col = suit_color(t, suit)
    st = f' style="{style}"' if style else ''
    o = [f'<svg viewBox="0 0 250 350" class="cd" role="img" aria-label="{RANKNAME[rank]} of {SUITNAME[suit]}"{st}>',
         f'<rect x="2" y="2" width="246" height="346" rx="18" fill="url(#pp-{tk})" stroke="{t["edge"]}" stroke-width="2"/>',
         frame(tk, t)]
    sym = SUITSYM[suit]
    if rank in ('7', '8', '9', '10'):
        for (x, y) in pip_positions(rank):
            o.append(use(sym, x, y, 44, col, 180 if y > 176 else 0))
    elif rank == 'A':
        o.append(f'<circle cx="125" cy="175" r="74" fill="none" stroke="{t["gold"]}" stroke-width="2.2" opacity=".85"/>')
        o.append(use(sym, 125, 178, 118, col))
    else:
        o.append(panel(tk, t))
        o.append(use({'J': 'jack', 'Q': 'queen', 'K': 'king'}[rank], 125, 120, 74, col))
        o.append(f'<text x="125" y="226" text-anchor="middle" font-family="{t["font"]}" font-weight="{t["fw"]}" font-size="74" fill="{col}">{rank}</text>')
        o.append(use(sym, 125, 268, 44, col))
    o.append(index_block(t, rank, suit, col))
    o.append(f'<g transform="rotate(180 125 175)">{index_block(t, rank, suit, col)}</g>')
    o.append('</svg>')
    return ''.join(o)


def sheet(tk, cw=120):
    return '<div class="sheet">' + ''.join(card(tk, r, s, f'width:{cw}px') for s in SUITS for r in RANKS) + '</div>'


def fan(tk, cards, cw=104, step=40, arc=3.2):
    n = len(cards)
    W = int(step * (n - 1) + cw + 60)
    H = int(cw * 1.4 + 70)
    o = [f'<div class="fan" style="position:relative;width:{W}px;height:{H}px">']
    for i, (r, s) in enumerate(cards):
        k = i - (n - 1) / 2
        o.append(card(tk, r, s, f'position:absolute;left:{30 + i * step}px;top:{30 + abs(k) ** 2 * 1.6:.1f}px;width:{cw}px;transform:rotate({k * arc:.1f}deg);transform-origin:50% 160%;filter:drop-shadow(0 3px 5px rgba(0,0,0,.35))'))
    o.append('</div>')
    return ''.join(o)
