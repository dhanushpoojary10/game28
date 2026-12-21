"""Turns the raw screenshots in ../shots into document-ready images (rounded corners, thin frame) and draws the diagrams."""
import os, glob
from PIL import Image, ImageDraw, ImageFont, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
SHOTS = os.path.join(HERE, "..", "shots")
OUT = os.path.join(HERE, "img")
os.makedirs(OUT, exist_ok=True)

BURG = (90, 18, 40)
GOLD = (201, 162, 75)
INK = (38, 30, 34)
GREY = (120, 112, 116)
PAPER = (255, 255, 255)

def font(name, size):
    return ImageFont.truetype(os.path.join("C:/Windows/Fonts", name), size)

def frame(im, width=620, radius=34, border=3, border_col=(176, 160, 150)):
    im = im.convert("RGB")
    h = round(im.height * width / im.width)
    im = im.resize((width, h), Image.LANCZOS)
    scale = 3  # supersample the mask for smooth corners
    mask = Image.new("L", (width * scale, h * scale), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, width * scale - 1, h * scale - 1), radius * scale, fill=255)
    mask = mask.resize((width, h), Image.LANCZOS)
    pad = border + 2
    canvas = Image.new("RGB", (width + 2 * pad, h + 2 * pad), PAPER)
    d = ImageDraw.Draw(canvas)
    d.rounded_rectangle((pad - border, pad - border, pad + width + border - 1, pad + h + border - 1), radius + border, outline=border_col, width=border)
    canvas.paste(im, (pad, pad), mask)
    return canvas

def crop_top(im, top):
    """Drops the black status-bar strip at the top of a phone capture."""
    return im.crop((0, top, im.width, im.height))

for path in sorted(glob.glob(os.path.join(SHOTS, "*.png"))):
    name = os.path.splitext(os.path.basename(path))[0]
    im = Image.open(path)
    if name.startswith("s") or name.startswith("th_"):
        im = crop_top(im, 96) if im.height == 2340 and name.startswith(("s", "th_")) else im   # phone captures start with a black camera strip
    frame(im).save(os.path.join(OUT, name + ".jpg"), quality=86)

# ---- theme montage (four home screens side by side) ----
names = ["th_velvet", "th_heirloom", "th_tournament", "th_observatory"]
labels = ["Velvet Room", "Heirloom", "Tournament", "Observatory"]
tiles = [Image.open(os.path.join(OUT, n + ".jpg")) for n in names]
w = 330
tiles = [t.resize((w, round(t.height * w / t.width)), Image.LANCZOS) for t in tiles]
H = tiles[0].height + 70
m = Image.new("RGB", (w * 4 + 30 * 3, H), PAPER)
d = ImageDraw.Draw(m)
f = font("calibrib.ttf", 30)
for i, (t, lab) in enumerate(zip(tiles, labels)):
    x = i * (w + 30)
    m.paste(t, (x, 0))
    tw = d.textlength(lab, font=f)
    d.text((x + (w - tw) / 2, t.height + 14), lab, font=f, fill=INK)
m.save(os.path.join(OUT, "themes_montage.jpg"), quality=90)

# ---- diagram helpers ----
def box(d, xy, text, fill, fg=(255, 255, 255), fnt=None, radius=18, outline=None, sub=None, subfont=None):
    d.rounded_rectangle(xy, radius, fill=fill, outline=outline, width=3 if outline else 0)
    x0, y0, x1, y1 = xy
    lines = text.split("\n")
    fnt = fnt or font("calibrib.ttf", 30)
    lh = fnt.size + 6
    total = lh * len(lines) + (subfont.size + 8 if sub else 0)
    y = y0 + (y1 - y0 - total) / 2
    for ln in lines:
        tw = d.textlength(ln, font=fnt)
        d.text((x0 + (x1 - x0 - tw) / 2, y), ln, font=fnt, fill=fg)
        y += lh
    if sub:
        for sl in sub.split("\n"):
            tw = d.textlength(sl, font=subfont)
            d.text((x0 + (x1 - x0 - tw) / 2, y), sl, font=subfont, fill=fg)
            y += subfont.size + 4

def arrow(d, p0, p1, col=GREY, width=4):
    d.line([p0, p1], fill=col, width=width)
    import math
    ang = math.atan2(p1[1] - p0[1], p1[0] - p0[0])
    L = 16
    for s in (-0.45, 0.45):
        d.line([p1, (p1[0] - L * math.cos(ang + s), p1[1] - L * math.sin(ang + s))], fill=col, width=width)

# ---- seating diagram ----
W, Hh = 1100, 930
img = Image.new("RGB", (W, Hh), PAPER)
d = ImageDraw.Draw(img)
d.rounded_rectangle((250, 160, 850, 660), 250, fill=(110, 26, 50), outline=GOLD, width=6)
big = font("georgiab.ttf", 40); mid = font("calibrib.ttf", 30); small = font("calibri.ttf", 26)
d.text((550 - d.textlength("THE TABLE", font=mid) / 2, 380), "THE TABLE", font=mid, fill=GOLD)
d.text((550 - d.textlength("32 cards, 8 tricks", font=small) / 2, 425), "32 cards, 8 tricks", font=small, fill=(240, 220, 200))
seats = [
    ((550, 80), "Partner", "top", (0, 118, 110)),
    ((140, 410), "Opponent", "left", (150, 60, 50)),
    ((960, 410), "Opponent", "right", (150, 60, 50)),
    ((550, 745), "You", "bottom", (0, 118, 110)),
]
for (cx, cy), who, sub, col in seats:
    d.rounded_rectangle((cx - 120, cy - 52, cx + 120, cy + 52), 24, fill=col)
    d.text((cx - d.textlength(who, font=mid) / 2, cy - 38), who, font=mid, fill=(255, 255, 255))
    d.text((cx - d.textlength(sub, font=small) / 2, cy + 6), sub, font=small, fill=(255, 245, 230))
# play direction arrows (anticlockwise: you -> right -> top -> left -> you)
arr = GOLD
arrow(d, (720, 700), (930, 505), arr, 6)
arrow(d, (900, 300), (700, 130), arr, 6)
arrow(d, (400, 130), (200, 300), arr, 6)
arrow(d, (200, 505), (400, 700), arr, 6)
d.text((20, 840), "Teal = one team (You and your Partner)", font=small, fill=(0, 118, 110))
d.text((20, 872), "Red = the other team (the two Opponents)", font=small, fill=(150, 60, 50))
d.text((20, 904), "Gold arrows = the order of play, bidding and dealing (anticlockwise)", font=small, fill=GREY)
img.save(os.path.join(OUT, "diagram_seating.jpg"), quality=92)

# ---- round flow diagram ----
steps = [
    ("1  Deal 4 cards each", "Everyone sees only their own first four cards", BURG),
    ("2  Stage 1 bidding", "One turn each, 14 to 28. The first bidder cannot pass", BURG),
    ("3  Hide the trump", "The highest bidder lays one card face down", BURG),
    ("4  Deal the other 4 cards", "Everyone now has eight. Invalid deals are dealt again", BURG),
    ("5  Stage 2: overcall or Single Hand", "One turn each: overcall 22 to 27, call Single Hand, or pass", BURG),
    ("6  Play 8 tricks", "Follow suit. If you cannot, discard or ask for the trump", BURG),
    ("7  Count the points", "Did the bidding team reach its bid?", BURG),
    ("8  Game points and next round", "Winner of the match: first to 15 (Multi Round)", GOLD),
]
bw, bh, gap = 900, 92, 34
W2 = bw + 120
H2 = len(steps) * (bh + gap) + 20
img = Image.new("RGB", (W2, H2), PAPER)
d = ImageDraw.Draw(img)
t = font("calibrib.ttf", 32); s = font("calibri.ttf", 25)
for i, (a, b, col) in enumerate(steps):
    y = 10 + i * (bh + gap)
    x0 = 60
    fg = (255, 255, 255) if col == BURG else INK
    d.rounded_rectangle((x0, y, x0 + bw, y + bh), 20, fill=col)
    d.text((x0 + 28, y + 12), a, font=t, fill=fg)
    d.text((x0 + 28, y + 54), b, font=s, fill=(240, 225, 215) if col == BURG else INK)
    if i < len(steps) - 1:
        arrow(d, (W2 / 2, y + bh + 4), (W2 / 2, y + bh + gap - 4), GREY, 4)
img.save(os.path.join(OUT, "diagram_round_flow.jpg"), quality=92)

# ---- match lifecycle diagram (horizontal) ----
W3, H3 = 1500, 370
img = Image.new("RGB", (W3, H3), PAPER)
d = ImageDraw.Draw(img)
t = font("calibrib.ttf", 30); s = font("calibri.ttf", 24)
nodes = [
    ("Open the app", "First run: Welcome", 40),
    ("Home", "Choose how to play", 330),
    ("Choose your game", "Single or Multi Round", 620),
    ("Rounds", "Deal, bid, play, score", 910),
    ("Result", "Round / match result", 1200),
]
for a, b, x in nodes:
    d.rounded_rectangle((x, 90, x + 260, 250), 22, fill=BURG)
    d.text((x + 130 - d.textlength(a, font=t) / 2, 120), a, font=t, fill=(255, 255, 255))
    d.text((x + 130 - d.textlength(b, font=s) / 2, 175), b, font=s, fill=(240, 225, 215))
for i in range(len(nodes) - 1):
    arrow(d, (nodes[i][2] + 264, 170), (nodes[i + 1][2] - 4, 170), GREY, 4)
# loop back from Result to Rounds (multi round) and Home
d.line([(1330, 254), (1330, 310), (1040, 310), (1040, 256)], fill=GOLD, width=5)
arrow(d, (1040, 300), (1040, 256), GOLD, 5)
d.text((700, 322), "Multi Round: the next round starts until a team reaches 15", font=s, fill=GREY)
img.save(os.path.join(OUT, "diagram_lifecycle.jpg"), quality=92)
print("done", len(os.listdir(OUT)), "images")

# ---- annotated table screen (numbers placed on a real capture) ----
def annotate(name, marks, out, radius=21):
    im = Image.open(os.path.join(OUT, name + ".jpg")).convert("RGB")
    d = ImageDraw.Draw(im)
    f = font("calibrib.ttf", 27)
    for n, (px, py) in marks.items():
        x = px * 1.476 + 5
        y = py * 1.476 - 50.1
        d.ellipse((x - radius - 3, y - radius - 3, x + radius + 3, y + radius + 3), fill=(255, 255, 255))
        d.ellipse((x - radius, y - radius, x + radius, y + radius), fill=(20, 140, 130))
        tw = d.textlength(str(n), font=f)
        d.text((x - tw / 2, y - 17), str(n), font=f, fill=(255, 255, 255))
    im.save(os.path.join(OUT, out + ".jpg"), quality=88)

annotate("s11_void_discard", {
    1: (37, 131), 2: (118, 131), 3: (232, 131), 4: (350, 131), 5: (60, 290),
    6: (160, 192), 7: (22, 376), 8: (404, 372), 9: (108, 548), 10: (210, 442),
    11: (80, 640), 12: (24, 700)}, "anno_table")
