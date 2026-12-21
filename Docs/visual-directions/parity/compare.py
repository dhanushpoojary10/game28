"""Compares the Unity capture with the artifact capture.
usage: python compare.py artifact.png unity.png out_dir
Writes side_by_side.png, diff.png (heat map) and prints a mean difference per 6 x 12 grid cell plus the worst cells."""
import sys, os
import numpy as np
from PIL import Image

a_path, u_path, out = sys.argv[1:4]
os.makedirs(out, exist_ok=True)
a = Image.open(a_path).convert("RGB")
u = Image.open(u_path).convert("RGB").resize(a.size, Image.LANCZOS)
A = np.asarray(a).astype(np.int16); U = np.asarray(u).astype(np.int16)
d = np.abs(A - U).sum(axis=2) / 3.0
heat = np.zeros(A.shape, np.uint8); v = np.clip(d * 3, 0, 255).astype(np.uint8)
heat[..., 0] = v; heat[..., 1] = v // 3; heat[..., 2] = 0
Image.fromarray(heat).save(os.path.join(out, "diff.png"))
w, h = a.size
side = Image.new("RGB", (w * 3, h)); side.paste(a, (0, 0)); side.paste(u, (w, 0)); side.paste(Image.fromarray(heat), (2 * w, 0))
side.resize((w * 3 // 3, h // 3)).save(os.path.join(out, "side_by_side.png"))
gx, gy = 6, 12; cells = []
for j in range(gy):
    for i in range(gx):
        c = d[j * h // gy:(j + 1) * h // gy, i * w // gx:(i + 1) * w // gx]
        cells.append((float(c.mean()), i, j))
print("mean abs diff (0-255): %.2f" % d.mean())
print("share of pixels differing by more than 24: %.1f%%" % (100.0 * (d > 24).mean()))
print("worst cells (col,row,diff):", ", ".join("(%d,%d,%.1f)" % (i, j, m) for m, i, j in sorted(cells, reverse=True)[:8]))
