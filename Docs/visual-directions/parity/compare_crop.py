"""Compares a region of the Unity capture with the artifact capture.
usage: python compare_crop.py artifact.png unity.png out_prefix x y w h
Writes <out_prefix>_side.png (artifact | unity | difference) and prints the mean difference and the worst grid cells of the region."""
import sys
import numpy as np
from PIL import Image

a_path, u_path, out, x, y, w, h = sys.argv[1:8]
x, y, w, h = int(float(x)), int(float(y)), int(float(w)), int(float(h))
a = Image.open(a_path).convert("RGB")
u = Image.open(u_path).convert("RGB").resize(a.size, Image.LANCZOS)
box = (x, y, x + w, y + h)
ac, uc = a.crop(box), u.crop(box)
A = np.asarray(ac).astype(np.int16); U = np.asarray(uc).astype(np.int16)
d = np.abs(A - U).sum(axis=2) / 3.0
heat = np.zeros(A.shape, np.uint8); v = np.clip(d * 3, 0, 255).astype(np.uint8)
heat[..., 0] = v; heat[..., 1] = v // 3
side = Image.new("RGB", (w * 3, h)); side.paste(ac, (0, 0)); side.paste(uc, (w, 0)); side.paste(Image.fromarray(heat), (2 * w, 0))
side.save(out + "_side.png")
gx, gy = 4, 10; cells = []
for j in range(gy):
    for i in range(gx):
        c = d[j * h // gy:(j + 1) * h // gy, i * w // gx:(i + 1) * w // gx]
        cells.append((float(c.mean()), i, j))
print("%s mean diff %.2f | >24: %.1f%% | worst (col,row,diff): %s" % (out.split('/')[-1], d.mean(), 100.0 * (d > 24).mean(),
      ", ".join("(%d,%d,%.0f)" % (i, j, m) for m, i, j in sorted(cells, reverse=True)[:5])))
