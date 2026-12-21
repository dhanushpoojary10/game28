"""Renders the Game 28 card faces to 500 x 700 PNGs.

usage: python export.py html           writes export_<theme>.html (one 8 x 4 sheet per theme, cards at 500 px wide, transparent page)
       python export.py crop <outdir>  cuts the Edge screenshots shot_<theme>.png into <outdir>/<theme>/<theme>_card_<S>_<R>.png
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from cards import *

FONTS = '''@font-face{font-family:"Josefin Sans";font-weight:700;src:url(fonts/JosefinSans-Bold.ttf)}
@font-face{font-family:"Playfair Display";font-weight:900;src:url(fonts/PlayfairDisplay-Black.ttf)}
@font-face{font-family:"Archivo";font-weight:800;src:url(fonts/Archivo-ExtraBold.ttf)}
@font-face{font-family:"Manrope";font-weight:800;src:url(fonts/Manrope-ExtraBold.ttf)}'''

W, H = 500, 700


def html(tk):
    cells = ''.join(card(tk, r, s, f'width:{W}px;height:{H}px') for s in SUITS for r in RANKS)
    return (f'<!doctype html><meta charset="utf-8"><style>{FONTS} html,body{{margin:0;padding:0;background:transparent}} '
            f'.sheet{{display:grid;grid-template-columns:repeat(8,{W}px);grid-auto-rows:{H}px;gap:0}} .cd{{display:block}}</style>{DEFS}'
            f'<div class="sheet">{cells}</div>')


if __name__ == '__main__':
    if sys.argv[1] == 'html':
        for tk in THEMES:
            open(os.path.join(HERE, f'export_{tk}.html'), 'w', encoding='utf-8').write(html(tk))
        print('ok')
    else:
        from PIL import Image
        out = sys.argv[2]
        for tk in THEMES:
            im = Image.open(os.path.join(HERE, f'shot_{tk}.png')).convert('RGBA')
            os.makedirs(os.path.join(out, tk), exist_ok=True)
            for si, s in enumerate(SUITS):
                for ri, r in enumerate(RANKS):
                    c = im.crop((ri * W, si * H, (ri + 1) * W, (si + 1) * H))
                    c.save(os.path.join(out, tk, f'{tk}_card_{s}_{r}.png'))
            print(tk, im.size)
