#!/usr/bin/env python3
"""Seamless asphalt detail tile from pavement-survey scans (e.g. VTrans scans on Mapillary).

  make_asphalt.py <dir of scan jpgs> <Assets/Resources/Map/asphalt.bytes>

Writes 256x256 8-bit grey, mean 128. Paint lines, banding and lighting are removed so
only the surface grain, cracks and patches remain; the game multiplies it into the road colour.
"""
import os, sys
import numpy as np
from PIL import Image, ImageFilter

N, CROP = 256, 768
best = []
for f in sorted(os.listdir(sys.argv[1])):
    im = Image.open(os.path.join(sys.argv[1], f)).convert('L')
    a = np.asarray(im, np.float32)
    flat = a - np.asarray(im.filter(ImageFilter.GaussianBlur(40)), np.float32)     # drop scan banding and lighting
    for y in range(0, a.shape[0] - CROP, CROP // 2):
        for x in range(0, a.shape[1] - CROP, CROP // 2):
            p = flat[y:y + CROP, x:x + CROP]
            best.append((float(np.percentile(np.abs(p), 99.5)), f, x, y, p))       # low = no paint, manholes or seams
best.sort(key=lambda t: t[0])
acc = np.zeros((N, N), np.float32)
tiles = [np.asarray(Image.fromarray(t[4]).resize((N, N), Image.LANCZOS), np.float32) for t in best[:4]]
# blend four clean patches across a wrapped cosine window so the result tiles without a seam
w = 0.5 - 0.5 * np.cos(2 * np.pi * (np.arange(N) + 0.5) / N); w2 = np.outer(w, w)
a, b = tiles[0], np.roll(tiles[1], (N // 2, N // 2), (0, 1))
c, d = np.roll(tiles[2], N // 2, 0), np.roll(tiles[3], N // 2, 1)
wa, wb = w2, np.roll(w2, (N // 2, N // 2), (0, 1)); wc, wd = np.roll(w2, N // 2, 0), np.roll(w2, N // 2, 1)
out = (a * wa + b * wb + c * wc + d * wd) / np.sqrt(wa ** 2 + wb ** 2 + wc ** 2 + wd ** 2)
out = np.clip(128 + out / (out.std() + 1e-6) * 30, 0, 255).astype(np.uint8)
open(sys.argv[2], 'wb').write(out.tobytes())
print('asphalt tile from', [t[1] for t in best[:4]])
