# Card faces v2

Generated, not hand-drawn: `cards.py` draws all 32 cards for the four themes as SVG (colours, fonts and frames per theme live in `THEMES`).
`export.py` writes one 8 x 4 sheet per theme, and the PNGs in `Assets/_Game28/Art/Themes/<theme>/` are cut from headless-Edge screenshots of those sheets
(500 x 700, transparent corners, same file names as before).

    python export.py html            # writes export_<theme>.html
    msedge --headless=new --default-background-color=00000000 --force-device-scale-factor=1 --window-size=4000,2800 --screenshot=shot_<theme>.png export_<theme>.html
    python export.py crop <outdir>   # cuts shot_<theme>.png into <outdir>/<theme>/<theme>_card_<S>_<R>.png

`build_design_boards.py` builds the review boards of the artifact "Game 28 Card Faces v2".
Rules: black and red only (no four-colour suits), large corner index, gold coin on J 3 / 9 2 / A 1 / 10 1, sword / pearl crown / cross crown for J / Q / K.
