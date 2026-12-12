#!/usr/bin/env python3
"""Paint the tree atlas: foliage cards, bark, and side/top pictures of whole trees for five species.

  make_trees.py <Assets/Resources/Map/trees.png>

Everything is drawn procedurally, so there is nothing to license. Layout (2048 x 2048, one 384 px row
per species: sugar maple, broadleaf, paper birch, white pine, spruce/fir):
  x 0..383 side view A | 384..767 side view B | 768..1151 top view | 1152..1407 foliage card | 1408..1535 bark
Trees.cs holds the same layout and the same crown proportions.
"""
import math, random, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

T, CARD, BARKW, SIZE = 384, 256, 128, 2048
SPECIES = [
    # name, kind, crown radius / height in the pictures, leaf colours (dark, mid, light), bark colours
    dict(name="maple", kind="round", rh=0.40, cy=0.62, ry=0.38, leaf=[(38, 74, 24), (62, 108, 36), (98, 146, 52)], leafpx=26, leaves=120, bark=[(58, 50, 42), (92, 82, 70)]),
    dict(name="broadleaf", kind="round", rh=0.46, cy=0.60, ry=0.36, leaf=[(34, 66, 26), (54, 96, 38), (84, 128, 54)], leafpx=22, leaves=150, bark=[(50, 44, 38), (84, 76, 66)]),
    dict(name="birch", kind="round", rh=0.26, cy=0.62, ry=0.36, leaf=[(64, 100, 30), (96, 138, 44), (140, 172, 66)], leafpx=15, leaves=130, bark=[(186, 184, 176), (232, 230, 222)]),
    dict(name="pine", kind="pine", rh=0.28, leaf=[(22, 52, 36), (36, 76, 50), (60, 104, 70)], bark=[(52, 42, 36), (88, 70, 58)]),
    dict(name="spruce", kind="spruce", rh=0.20, leaf=[(16, 40, 28), (26, 60, 38), (44, 84, 52)], bark=[(48, 40, 36), (78, 66, 58)]),
]


def mix(a, b, t): return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))
def tone(sp, rnd): t = rnd.random() * 2; c = sp["leaf"]; return mix(c[0], c[1], t) if t < 1 else mix(c[1], c[2], t - 1)


def leaf_card(sp, rnd):
    S = CARD * 2
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    if sp["kind"] == "round":
        twig = mix(sp["bark"][0], (40, 34, 28), 0.5)
        for k in range(5):
            a = math.radians(-90 + (k - 2) * 28 + rnd.uniform(-8, 8)); L = S * rnd.uniform(0.3, 0.44)
            d.line([S / 2, S * 0.96, S / 2 + math.cos(a) * L, S * 0.62 + math.sin(a) * L], fill=twig + (255,), width=5)
        n, lp = sp["leaves"], sp["leafpx"] * 2
        for i in range(n):
            # leaves fill a rounded blob, later ones (drawn on top) lighter
            a, r = rnd.uniform(0, 2 * math.pi), math.sqrt(rnd.random()) * S * 0.44
            x, y = S / 2 + math.cos(a) * r, S * 0.47 + math.sin(a) * r * 0.92
            L, W, rot = lp * rnd.uniform(0.75, 1.2), lp * rnd.uniform(0.42, 0.6), rnd.uniform(0, math.pi)
            col = tone(sp, rnd); col = mix(col, sp["leaf"][2], 0.35 * i / n)
            pts = []
            for k in range(10):
                t = k / 10 * 2 * math.pi
                px, py = math.cos(t) * L / 2 * (1 + 0.25 * math.cos(t)), math.sin(t) * W / 2
                pts.append((x + px * math.cos(rot) - py * math.sin(rot), y + px * math.sin(rot) + py * math.cos(rot)))
            d.polygon(pts, fill=mix(col, (0, 0, 0), 0.35) + (255,))
            d.polygon([(x + (qx - x) * 0.82, y + (qy - y) * 0.82) for qx, qy in pts], fill=col + (255,))
    elif sp["kind"] == "pine":
        twig = sp["bark"][0]
        d.line([S * 0.04, S * 0.5, S * 0.8, S * 0.46], fill=twig + (255,), width=7)
        for k in range(18):
            t = 0.12 + k / 18 * 0.85; x, y = S * t, S * (0.5 - 0.04 * t) + rnd.uniform(-1, 1) * S * 0.2 * t
            d.line([S * (t - 0.08), S * (0.5 - 0.04 * t), x, y], fill=twig + (255,), width=4)
            for j in range(46):                     # a tuft of long needles
                a, L = rnd.uniform(0, 2 * math.pi), S * rnd.uniform(0.09, 0.17)
                d.line([x, y, x + math.cos(a) * L, y + math.sin(a) * L * 0.9], fill=tone(sp, rnd) + (255,), width=4)
    else:
        twig = sp["bark"][0]
        d.line([S * 0.03, S * 0.5, S * 0.97, S * 0.5], fill=twig + (255,), width=6)
        for k in range(26):                         # side shoots, longer near the trunk, covered in short needles
            t = 0.04 + k / 26 * 0.93; span = S * 0.42 * (1 - t * 0.75)
            for sgn in (-1, 1):
                ex, ey = S * (t + 0.1), S * 0.5 + sgn * span
                d.line([S * t, S * 0.5, ex, ey], fill=twig + (255,), width=3)
                for j in range(int(60 * (1 - t * 0.6))):
                    u = rnd.random(); x, y = S * t + (ex - S * t) * u, S * 0.5 + (ey - S * 0.5) * u
                    a, L = rnd.uniform(0, 2 * math.pi), S * rnd.uniform(0.028, 0.05)
                    d.line([x, y, x + math.cos(a) * L, y + math.sin(a) * L], fill=tone(sp, rnd) + (255,), width=6)
    return im.resize((CARD, CARD), Image.LANCZOS)


def bark(sp, rnd, nrnd):
    H = T
    coarse = np.asarray(Image.fromarray((nrnd.random((H // 6, BARKW // 10)) * 255).astype(np.uint8)).resize((BARKW, H), Image.BICUBIC), np.float32) / 255
    fine = nrnd.random((H, BARKW)).astype(np.float32)
    v = np.clip(coarse * 0.75 + fine * 0.25, 0, 1)
    if sp["name"] == "birch":
        v = 0.75 + v * 0.25
        for i in range(46):                         # dark lenticels and the odd black scar
            y, x, w = rnd.randrange(H), rnd.randrange(BARKW), rnd.randrange(8, 40)
            v[y:y + rnd.randrange(1, 3), x:x + w] *= 0.35
        for i in range(5):
            y, x = rnd.randrange(H), rnd.randrange(BARKW); v[y:y + rnd.randrange(6, 16), x:x + rnd.randrange(12, 30)] *= 0.15
    a, b = np.array(sp["bark"][0], np.float32), np.array(sp["bark"][1], np.float32)
    rgb = a + (b - a) * v[..., None]
    return Image.fromarray(np.dstack([rgb, np.full((H, BARKW), 255)]).astype(np.uint8), "RGBA")


def shade(sprite, k):
    a = np.asarray(sprite, np.float32).copy(); a[..., :3] = np.clip(a[..., :3] * k, 0, 255)
    return Image.fromarray(a.astype(np.uint8), "RGBA")


def paste(dst, sprite, cx, cy, w, h, rot, k, flip=False):
    w, h = max(4, int(w)), max(4, int(h))
    s = sprite.transpose(Image.FLIP_LEFT_RIGHT) if flip else sprite
    s = shade(s.resize((w, h), Image.BILINEAR), k).rotate(rot, Image.BILINEAR, expand=True)
    dst.alpha_composite(s, (int(cx - s.width / 2), int(cy - s.height / 2))) if 0 <= int(cx - s.width / 2) and 0 <= int(cy - s.height / 2) and int(cx - s.width / 2) + s.width <= dst.width and int(cy - s.height / 2) + s.height <= dst.height else \
        dst.alpha_composite(s.crop((max(0, -int(cx - s.width / 2)), max(0, -int(cy - s.height / 2)), min(s.width, dst.width - int(cx - s.width / 2)), min(s.height, dst.height - int(cy - s.height / 2)))),
                            (max(0, int(cx - s.width / 2)), max(0, int(cy - s.height / 2))))


def tree_views(sp, card, brk, rnd, top=False):
    """One picture of the whole tree. The tile spans the tree's height and 2.2 crown radii across."""
    S = T * 2; card2 = card.resize((CARD * 2, CARD * 2), Image.BILINEAR)
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    L = np.array([-0.45, 0.75, 0.5]); L /= np.linalg.norm(L)                         # light from upper left, towards the viewer
    X = lambda x: S / 2 + x / 1.1 * S / 2                                              # x in crown radii
    Y = lambda y: S * (1 - y)                                                          # y in tree heights
    bcol = mix(sp["bark"][0], sp["bark"][1], 0.5)
    if sp["kind"] == "round":
        if not top:
            tw = 0.07 if sp["name"] != "birch" else 0.05
            d.polygon([(X(-tw), Y(0)), (X(tw), Y(0)), (X(tw * 0.5), Y(sp["cy"])), (X(-tw * 0.5), Y(sp["cy"]))], fill=bcol + (255,))
            for k in range(5):
                a = rnd.uniform(-1, 1); d.line([X(0), Y(sp["cy"] - 0.2 + k * 0.04), X(a * 0.6), Y(sp["cy"] + 0.02 + abs(a) * 0.1)], fill=bcol + (255,), width=6)
        pts = []
        for i in range(110):
            u, v = rnd.uniform(0, 2 * math.pi), math.acos(rnd.uniform(-1, 1)); r = rnd.uniform(0.5, 0.95)
            n = np.array([math.sin(v) * math.cos(u), math.cos(v), math.sin(v) * math.sin(u)])
            pts.append((n * r, n))
        pts.sort(key=lambda q: q[0][1] if top else q[0][2])                             # far ones first
        for p, n in pts:
            k = 0.5 + 0.6 * max(0.0, float(n @ L)) + (0.12 * p[1] if not top else 0)
            if top: paste(im, card2, X(p[0]), S / 2 + p[2] / 1.1 * S / 2, S * 0.36, S * 0.36, rnd.uniform(0, 360), min(1.25, k + 0.2 * p[1]))
            else: paste(im, card2, X(p[0]), Y(sp["cy"] + p[1] * sp["ry"]), S * 0.36, S * 0.36 * sp["rh"] / 0.4 * 0.62, rnd.uniform(-40, 40), k, rnd.random() < 0.5)
    else:
        pine = sp["kind"] == "pine"
        y0, y1, tiers = (0.36, 0.96, 10) if pine else (0.1, 0.97, 16)
        if not top:
            d.polygon([(X(-0.09), Y(0)), (X(0.09), Y(0)), (X(0.02), Y(0.98)), (X(-0.02), Y(0.98))], fill=bcol + (255,))
        for ti in range(tiers):
            t = ti / (tiers - 1); y = y0 + (y1 - y0) * t
            R = (1 - 0.72 * t) * (rnd.uniform(0.7, 1.0) if pine else 1.0) if pine else (1 - t) ** 0.85 + 0.04
            br = sorted([rnd.uniform(0, 2 * math.pi) for _ in range(11 if pine else 13)], key=lambda a: math.sin(a))
            for a in br:
                k = 0.62 + 0.3 * math.sin(a) + 0.3 * t + rnd.uniform(-0.06, 0.06)
                if top:
                    cx, cz = math.cos(a) * R * 0.5, math.sin(a) * R * 0.5
                    paste(im, card2, X(cx), S / 2 + cz / 1.1 * S / 2, R * S * 0.46, R * S * 0.4, -math.degrees(a), min(1.3, 0.55 + 0.75 * t))
                else:
                    c = math.cos(a); w = max(0.3, abs(c)) * R
                    droop = (6 if pine else 20) * (1 if c >= 0 else -1) * (-1 if pine else 1)
                    paste(im, card2, X(math.copysign(w / 2, c)), Y(y - (0 if pine else 0.035 * R)), w / 1.1 * S / 2, S * (0.24 if pine else 0.17) * (0.6 + R * 0.6), -droop, k, flip=c < 0)
    return im.resize((T, T), Image.LANCZOS)


def bleed(tile):
    """Give see-through pixels the foliage colour so shrunken copies of the picture do not get dark fringes."""
    a = np.asarray(tile, np.float32).copy(); m = a[..., 3] > 128
    if m.any(): a[~m, :3] = a[m, :3].mean(0)
    return Image.fromarray(a.astype(np.uint8), "RGBA")


atlas = Image.new("RGBA", (SIZE, SIZE), (60, 90, 45, 0))
for row, sp in enumerate(SPECIES):
    rnd = random.Random(100 + row); nrnd = np.random.default_rng(100 + row)
    card, brk = leaf_card(sp, rnd), bark(sp, rnd, nrnd)
    y = row * T
    atlas.paste(bleed(tree_views(sp, card, brk, random.Random(1 + row))), (0, y))
    atlas.paste(bleed(tree_views(sp, card, brk, random.Random(51 + row))), (T, y))
    atlas.paste(bleed(tree_views(sp, card, brk, random.Random(91 + row), top=True)), (2 * T, y))
    atlas.paste(bleed(card), (3 * T, y))
    atlas.paste(brk, (3 * T + CARD, y))
    print(sp["name"], flush=True)
atlas.save(sys.argv[1])
