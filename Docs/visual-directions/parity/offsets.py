"""Finds the best (dx, dy) shift of each element of the Unity capture against the artifact capture.
usage: python offsets.py artifact.png unity.png dump.txt   (positive dy: Unity is lower than the artifact)"""
import sys
import numpy as np
from PIL import Image
a = np.asarray(Image.open(sys.argv[1]).convert("L")).astype(np.float32)
u = np.asarray(Image.open(sys.argv[2]).convert("L").resize((a.shape[1], a.shape[0]), Image.LANCZOS)).astype(np.float32)
for line in open(sys.argv[3]):
    f = line.rstrip("\n").split("|")
    if len(f) < 6 or not f[5].strip(): continue
    x, y, w, h = [float(v) for v in f[1:5]]
    if w < 8 or h < 8: continue
    x0, y0, x1, y1 = int(x) - 4, int(y) - 4, int(x + w) + 4, int(y + h) + 4
    ref = a[y0:y1, x0:x1]
    best = None
    for dy in range(-14, 15):
        for dx in range(-10, 11):
            cand = u[y0 + dy:y1 + dy, x0 + dx:x1 + dx]
            if cand.shape != ref.shape: continue
            d = float(np.abs(cand - ref).mean())
            if best is None or d < best[0]: best = (d, dx, dy)
    base = float(np.abs(u[y0:y1, x0:x1] - ref).mean())
    print("%-22s %-28s dx=%+d dy=%+d  (diff %.1f -> %.1f)" % (f[0][:22], f[5][:28], best[1], best[2], base, best[0]))
