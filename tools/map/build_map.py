#!/usr/bin/env python3
"""Convert Overture Maps + terrain tiles for Newport, Vermont into game data.

Usage: build_map.py <raw_dir> <out_dir>
  raw_dir: parquet files from fetch_overture.py and dem.npz from fetch_dem.py
  out_dir: Unity Assets/Resources/Map
Writes map.json, heights.bytes (uint16 LE grid), ground.jpg (albedo).
World units are metres: +x east, +z north, y up with the lake surface at y=0.
"""
import sys, os, json, math, random
import numpy as np
import pyarrow.parquet as pq
from shapely import wkb
from shapely.geometry import box, LineString, Polygon, MultiPolygon, Point
from shapely.ops import substring, unary_union
from shapely.affinity import affine_transform
from PIL import Image, ImageDraw, ImageFilter
from scipy.ndimage import map_coordinates, gaussian_filter, distance_transform_edt
from scipy.spatial import cKDTree

RAW, OUT = sys.argv[1], sys.argv[2]
os.makedirs(OUT, exist_ok=True)
random.seed(7); np.random.seed(7)

W, S, E, N = -72.235, 44.915, -72.180, 44.960
LAT0, LON0 = 44.9364, -72.2051            # Main Street, downtown Newport
p = math.radians(LAT0)
MLAT = 111132.92 - 559.82 * math.cos(2 * p) + 1.175 * math.cos(4 * p)
MLON = 111412.84 * math.cos(p) - 93.5 * math.cos(3 * p)
XMIN, XMAX = (W - LON0) * MLON, (E - LON0) * MLON
ZMIN, ZMAX = (S - LAT0) * MLAT, (N - LAT0) * MLAT
CELL = 6.0
GW, GH = int((XMAX - XMIN) / CELL) + 1, int((ZMAX - ZMIN) / CELL) + 1
XMAX, ZMAX = XMIN + (GW - 1) * CELL, ZMIN + (GH - 1) * CELL
TEX = 4096
WORLD = box(XMIN, ZMIN, XMAX, ZMAX)
# lon/lat -> local metres as a shapely affine matrix [a,b,d,e,xoff,yoff]
AFF = [MLON, 0, 0, MLAT, -LON0 * MLON, -LAT0 * MLAT]

def load(name):
    out = []
    for r in pq.read_table(os.path.join(RAW, name + ".parquet")).to_pylist():
        g = affine_transform(wkb.loads(r["geometry"]), AFF)
        r["g"] = g
        r["name"] = (r.get("names") or {}).get("primary") or ""
        out.append(r)
    return out

def polys(g):
    g = g.intersection(WORLD) if not g.is_empty else g
    if g.geom_type == "Polygon": return [g] if not g.is_empty else []
    if g.geom_type in ("MultiPolygon", "GeometryCollection"):
        return [q for q in g.geoms if q.geom_type == "Polygon" and not q.is_empty]
    return []

def raster(geoms, w, h, line_width_m=None):
    """Boolean mask (row 0 = ZMIN) of polygons, or of lines buffered to a width."""
    sx, sz = (w - 1) / (XMAX - XMIN), (h - 1) / (ZMAX - ZMIN)
    img = Image.new("L", (w, h), 0); d = ImageDraw.Draw(img)
    tp = lambda cs: [((x - XMIN) * sx, (z - ZMIN) * sz) for x, z in cs]
    for g in geoms:
        if line_width_m is not None:
            wd = line_width_m(g) if callable(line_width_m) else line_width_m
            geom = g[0] if isinstance(g, tuple) else g
            wd = g[1] if isinstance(g, tuple) else wd
            d.line(tp(geom.coords), fill=255, width=max(1, int(round(wd * sx))), joint="curve")
        else:
            for q in polys(g):
                d.polygon(tp(q.exterior.coords), fill=255)
                for hole in q.interiors: d.polygon(tp(hole.coords), fill=0)
    return np.asarray(img) > 0

segs, blds, water = load("segment"), load("building"), load("water")
land, land_use, land_cover = load("land"), load("land_use"), load("land_cover")
infra, places = load("infrastructure"), load("place")

# ---------------------------------------------------------------- terrain
dem = np.load(os.path.join(RAW, "dem.npz"))
mos, tx0, ty0, tz = gaussian_filter(dem["mos"], 0.8), int(dem["x0"]), int(dem["y0"]), int(dem["z"])
def dem_at(x, z):
    lon, lat = x / MLON + LON0, z / MLAT + LAT0
    n = 2 ** tz
    px = ((lon + 180) / 360 * n - tx0) * 256 - 0.5
    py = ((1 - np.arcsinh(np.tan(np.radians(lat))) / math.pi) / 2 * n - ty0) * 256 - 0.5
    return map_coordinates(mos, [py, px], order=1, mode="nearest")
gx, gz = np.meshgrid(XMIN + np.arange(GW) * CELL, ZMIN + np.arange(GH) * CELL)
# Vermont's 1 m lidar is used when fetch_lidar.py has been run; otherwise the ~10 m terrain tiles
LIDAR = os.path.join(RAW, "lidar.npz")
NDSM = None
if os.path.exists(LIDAR):
    lz = np.load(LIDAR)
    ldem = lz["dem"].astype(np.float32)
    NDSM = np.clip(lz["dsm"].astype(np.float32) - ldem, 0, 80)          # height above ground, 1 m cells, row 0 = south
    smooth = gaussian_filter(ldem, CELL / 3.0)
    H = map_coordinates(smooth, [gz - ZMIN, gx - XMIN], order=1, mode="nearest").astype(np.float64)
    del lz, smooth
else:
    H = dem_at(gx, gz).astype(np.float64)

water_polys = [w["g"] for w in water if w["g"].geom_type in ("Polygon", "MultiPolygon") and w["class"] != "swimming_pool"]
lake = [w["g"] for w in water if w["class"] == "lake"]
lake_mask = raster(lake, GW, GH)
LAKE = float(np.median(H[lake_mask]))
H -= LAKE
wmask = raster(water_polys, GW, GH)
low = wmask & (H < 1.5)                      # water at lake level: carve a bed
depth = np.clip(distance_transform_edt(low) * CELL / 12.0, 0, 1)
H = np.where(low, np.minimum(H, -0.6 - 5.0 * depth), H)
# keep dry land clear of the water plane
H = np.where(~low & (H < 0.35), 0.35, H)

def terrain(x, z):
    fx, fz = (np.asarray(x) - XMIN) / CELL, (np.asarray(z) - ZMIN) / CELL
    return map_coordinates(H, [fz, fx], order=1, mode="nearest")

# ---------------------------------------------------------------- roads
DRIVE = {"motorway": 11, "trunk": 10, "primary": 9, "secondary": 8, "tertiary": 7.5,
         "residential": 6.5, "unclassified": 6, "living_street": 5.5, "service": 4, "track": 3.2, "unknown": 4}
WALK = {"path": 1.6, "footway": 1.8, "cycleway": 2.4, "steps": 1.6, "pedestrian": 3, "bridleway": 1.6}

def clip_lines(g):
    g = g.intersection(WORLD)
    if g.is_empty: return []
    if g.geom_type == "LineString": return [g]
    return [q for q in getattr(g, "geoms", []) if q.geom_type == "LineString"]

node_ix = {}; nodes = []
def node(x, z, r):
    k = (round(x, 1), round(z, 1))
    if k not in node_ix:
        node_ix[k] = len(nodes); nodes.append({"x": round(x, 2), "z": round(z, 2), "r": r, "y": -9999.0})
    n = nodes[node_ix[k]]; n["r"] = max(n["r"], r)
    return node_ix[k]

roads, paths, rails = [], [], []
water_union = unary_union([q for g in water_polys for q in polys(g)]).buffer(0)
for s in segs:
    g = s["g"]
    if s["subtype"] == "rail":
        for ln in clip_lines(g): rails.append(ln)
        continue
    if s["subtype"] != "road": continue
    cls = s["class"] or "unknown"
    if cls in WALK:
        for ln in clip_lines(g): paths.append((ln, WALK[cls], s["name"], cls))
        continue
    if cls not in DRIVE: continue
    width = DRIVE[cls]
    bridge_spans = [(f["between"] or [0, 1]) for f in (s["road_flags"] or []) if "is_bridge" in f["values"]]
    cuts = sorted({0.0, 1.0} | {c["at"] for c in (s["connectors"] or [])})
    for a, b in zip(cuts, cuts[1:]):
        if b - a < 1e-9: continue
        piece = substring(g, a, b, normalized=True)
        if piece.geom_type != "LineString" or piece.length < 0.5: continue
        for ln in clip_lines(piece):
            ln = ln.segmentize(4.0)
            xs, zs = np.array(ln.xy[0]), np.array(ln.xy[1])
            mid = (a + b) / 2
            tagged = any(lo <= mid <= hi for lo, hi in bridge_spans)
            over = np.array([water_union.contains(Point(x, z)) for x, z in zip(xs, zs)]) & (terrain(xs, zs) < 0.3)
            ys = []
            if tagged or over.any():
                # deck: straight line between the banks, clear of the water
                d = np.concatenate([[0], np.cumsum(np.hypot(np.diff(xs), np.diff(zs)))])
                t = terrain(xs, zs)
                idx = np.where(over)[0] if over.any() else np.arange(len(xs))
                i0, i1 = max(idx.min() - 2, 0), min(idx.max() + 2, len(xs) - 1)
                y0, y1 = max(t[i0], 2.2), max(t[i1], 2.2)
                deck = t.copy()
                span = max(d[i1] - d[i0], 1e-6)
                f = (d[i0:i1 + 1] - d[i0]) / span
                deck[i0:i1 + 1] = y0 + (y1 - y0) * f + 1.2 * np.sin(np.pi * f)
                # ease the approaches up to the deck ends
                for j in range(i0 - 1, -1, -1): deck[j] = max(t[j], deck[j + 1] - 0.05 * (d[j + 1] - d[j]))
                for j in range(i1 + 1, len(xs)): deck[j] = max(t[j], deck[j - 1] - 0.05 * (d[j] - d[j - 1]))
                ys = [round(float(v) + 0.25, 2) for v in deck]
            na, nb = node(xs[0], zs[0], width / 2), node(xs[-1], zs[-1], width / 2)
            if ys:
                nodes[na]["y"] = max(nodes[na]["y"], ys[0]); nodes[nb]["y"] = max(nodes[nb]["y"], ys[-1])
            surf = (s["road_surface"] or [{}])[0].get("value") or ("unpaved" if cls == "track" else "paved")
            roads.append({"name": s["name"].replace(";", " / "), "cls": cls, "width": width, "a": na, "b": nb,
                          "paved": surf not in ("unpaved", "gravel", "dirt"), "bridge": bool(ys),
                          "pts": [round(float(v), 2) for xz in zip(xs, zs) for v in xz], "ys": ys, "_g": ln})

# burn road profiles into the terrain so streets sit flat across their width
sx_, sz_, sh_, sw_ = [], [], [], []
for r in roads:
    if r["bridge"]: continue
    ln = r["_g"]; n = max(2, int(ln.length / 2.0))
    for i in range(n + 1):
        q = ln.interpolate(i / n, normalized=True); sx_.append(q.x); sz_.append(q.y); sw_.append(r["width"] / 2)
sx_, sz_, sw_ = map(np.array, (sx_, sz_, sw_))
sh_ = gaussian_filter(H, 1.0); sh_ = map_coordinates(sh_, [(sz_ - ZMIN) / CELL, (sx_ - XMIN) / CELL], order=1, mode="nearest")
dist, ix = cKDTree(np.c_[sx_, sz_]).query(np.c_[gx.ravel(), gz.ravel()], distance_upper_bound=40)
ok = np.isfinite(dist); ixc = np.where(ok, ix, 0)
inner = sw_[ixc] + 3.0
wgt = np.where(ok, np.clip(1 - (dist - inner) / 14.0, 0, 1), 0).reshape(H.shape)
wgt = wgt * wgt * (3 - 2 * wgt)
H = np.where(low, H, H * (1 - wgt) + sh_[ixc].reshape(H.shape) * wgt)
H = np.where(~low & (H < 0.35), 0.35, H)

rails_out = []
for ln in rails:
    ln = ln.segmentize(5.0); xs, zs = np.array(ln.xy[0]), np.array(ln.xy[1])
    t = terrain(xs, zs); over = t < 0.3
    ys = np.maximum(t, 1.6)
    if over.any():
        ys = gaussian_filter(np.where(over, 1.8, ys), 3.0, mode="nearest"); ys = np.maximum(ys, np.maximum(t, 1.6))
    rails_out.append({"pts": [round(float(v), 2) for xz in zip(xs, zs) for v in xz], "ys": [round(float(v), 2) for v in ys]})

# ---------------------------------------------------------------- buildings
buildings = []
codes = set()
for b in blds:
    g = b["g"]
    if not WORLD.contains(g) or g.area < 8: continue
    g = g.simplify(0.25)
    ring = list(g.exterior.coords)[:-1]
    if Polygon(ring).exterior.is_ccw: ring.reverse()          # clockwise seen from above
    kind = b["subtype"] or b["class"] or ""
    h = b["height"] or (b["num_floors"] or 0) * 3.2 or (9.0 if kind in ("commercial", "civic", "education") else 6.0)
    h = float(min(max(h, 3.0), 60.0))
    small = g.area < 420 and kind in ("", "residential", "outbuilding", "religious")
    rise = 0.0
    if NDSM is not None:
        # measured from lidar: eave/parapet height and how far the roof rises above it
        x0, z0, x1, z1 = g.bounds
        c0, r0 = int(x0 - XMIN), int(z0 - ZMIN)
        w_, h_ = int(x1 - XMIN) - c0 + 1, int(z1 - ZMIN) - r0 + 1
        m = Image.new("L", (w_, h_), 0)
        inner = g.buffer(-0.8)
        if not inner.is_empty and inner.geom_type == "Polygon":
            ImageDraw.Draw(m).polygon([(x - XMIN - c0, z - ZMIN - r0) for x, z in inner.exterior.coords], fill=1)
        vals = NDSM[r0:r0 + h_, c0:c0 + w_][np.asarray(m) > 0]
        vals = vals[vals > 1.5]
        if len(vals) >= 8:
            lo, mid, hi = np.percentile(vals, [20, 60, 96])
            if small and hi - lo > 1.0:
                # pitched roof: the ridge is what lidar measures best; the pitch comes from the footprint's width
                rect = list(g.minimum_rotated_rectangle.exterior.coords)
                half = min(math.dist(rect[0], rect[1]), math.dist(rect[1], rect[2])) / 2
                rise = float(min(half * 0.72, hi * 0.45))
                h = float(hi - rise)
            else: h, small = float(mid), False
            h = float(min(max(h, 2.4), 60.0))
    n = 8
    while b["id"].replace("-", "")[:n] in codes: n += 1
    code = b["id"].replace("-", "")[:n]; codes.add(code)
    buildings.append({"id": code, "name": b["name"], "kind": kind, "h": round(h, 1), "rise": round(rise, 1), "roof": 1 if small else 0,
                      "pts": [round(v, 2) for xz in ring for v in xz]})

# ---------------------------------------------------------------- ground texture
def cmask(geoms): return raster(geoms, TEX, TEX)
rng = np.random.default_rng(3)
fine = rng.normal(0, 1, (TEX, TEX)).astype(np.float32)
coarse = gaussian_filter(rng.normal(0, 1, (TEX // 8, TEX // 8)), 6).astype(np.float32)
coarse = np.array(Image.fromarray(coarse).resize((TEX, TEX), Image.BICUBIC)); coarse /= coarse.std()
tex = np.empty((TEX, TEX, 3), np.float32); tex[:] = (96, 128, 62)                    # meadow grass
def paint(mask, rgb, a=1.0):
    tex[mask] = tex[mask] * (1 - a) + np.array(rgb, np.float32) * a
by = lambda rows, key, vals: [r["g"] for r in rows if r[key] in vals and r["g"].geom_type in ("Polygon", "MultiPolygon")]
paint(cmask(by(land_cover, "subtype", ("crop",))), (140, 150, 78))
paint(cmask(by(land_cover, "subtype", ("shrub",))), (92, 116, 60))
paint(cmask(by(land_cover, "subtype", ("barren",))), (150, 138, 112))
paint(cmask(by(land_cover, "subtype", ("urban",))), (118, 132, 92), 0.6)
forest_m = cmask(by(land_cover, "subtype", ("forest",)) + by(land, "class", ("wood", "forest")))
paint(forest_m, (58, 84, 44))
wet_m = cmask(by(land_cover, "subtype", ("wetland",)) + by(land, "class", ("wetland",)))
paint(wet_m, (86, 104, 62))
paint(cmask(by(land, "class", ("beach", "sand"))), (214, 198, 150))
paint(cmask(by(land_use, "class", ("park", "cemetery", "fairway", "pitch", "school"))), (104, 146, 66))
pitch_m = cmask(by(land_use, "class", ("pitch",))); paint(pitch_m, (92, 150, 70))
golf_m = cmask(by(land_use, "class", ("fairway", "green", "tee", "bunker")))
paint(cmask(by(land_use, "class", ("green", "tee"))), (112, 172, 82))
paint(cmask(by(land_use, "class", ("bunker",))), (222, 208, 164))
paint(cmask(by(land_use, "class", ("farmland",))), (146, 154, 84), 0.7)
tex += (fine * 7 + coarse * 9)[..., None]
water_m = cmask(water_polys); paint(water_m, (52, 92, 110))
shore = gaussian_filter(water_m.astype(np.float32), 3); paint((shore > 0.08) & ~water_m, (150, 140, 110), 0.5)
park_m = cmask(by(infra, "class", ("parking", "helipad")))
paint(park_m, (88, 88, 90)); 
bld_geoms = [Polygon(np.array(b["pts"]).reshape(-1, 2)) for b in buildings]
pad_m = cmask([g.buffer(1.8) for g in bld_geoms]); paint(pad_m, (128, 124, 116), 0.8)
path_m = raster([(ln, w + 0.6) for ln, w, _, _ in paths], TEX, TEX, 1.0); paint(path_m, (168, 160, 144))
rail_m = raster([(ln, 5.0) for ln in rails], TEX, TEX, 1.0); paint(rail_m, (110, 102, 94))
dirt_m = raster([(r["_g"], r["width"] + 1.0) for r in roads if not r["paved"]], TEX, TEX, 1.0); paint(dirt_m, (134, 118, 94))
road_m = raster([(r["_g"], r["width"] + 1.6) for r in roads if r["paved"]], TEX, TEX, 1.0); paint(road_m, (70, 70, 74))
tex[road_m | park_m | dirt_m] += fine[road_m | park_m | dirt_m][..., None] * 4
img = Image.fromarray(np.clip(tex, 0, 255).astype(np.uint8)[::-1])   # image row 0 = north
img.filter(ImageFilter.GaussianBlur(0.6)).save(os.path.join(OUT, "ground.jpg"), quality=88)

# ---------------------------------------------------------------- trees
blocked = road_m | dirt_m | park_m | water_m | rail_m | path_m | pitch_m | golf_m | cmask([g.buffer(3.5) for g in bld_geoms])
blocked |= cmask(by(land_use, "class", ("cemetery", "farmland"))) | cmask(by(land_cover, "subtype", ("crop",)))
px_area = (XMAX - XMIN) * (ZMAX - ZMIN) / TEX / TEX
def scatter(mask, per_m2, cap):
    ys, xs = np.nonzero(mask & ~blocked)
    n = min(cap, int(len(xs) * px_area * per_m2))
    pick = rng.choice(len(xs), n, replace=False) if n < len(xs) else np.arange(len(xs))
    x = XMIN + (xs[pick] + rng.random(n)) / TEX * (XMAX - XMIN)
    z = ZMIN + (ys[pick] + rng.random(n)) / TEX * (ZMAX - ZMIN)
    return x, z
fx, fz = scatter(forest_m, 1 / 55.0, 26000)
ox, oz = scatter(~forest_m & ~wet_m, 1 / 1500.0, 7000)
wx, wz = scatter(wet_m & ~forest_m, 1 / 500.0, 2500)
tx, tz_ = np.concatenate([fx, ox, wx]), np.concatenate([fz, oz, wz])
keep = terrain(tx, tz_) > 0.5
tx, tz_ = tx[keep], tz_[keep]
scale = rng.uniform(0.7, 1.35, len(tx)); pine = rng.random(len(tx)) < 0.38
if NDSM is not None:
    # real trees: crowns are local high points of the lidar canopy, away from roofs, roads and water
    from scipy.ndimage import maximum_filter
    hh, ww = NDSM.shape
    can = gaussian_filter(NDSM, 1.5)
    solid = raster([g.buffer(2.5) for g in bld_geoms], ww, hh) | raster(water_polys, ww, hh)
    solid |= raster([(r["_g"], r["width"] + 1.0) for r in roads], ww, hh, 1.0) | raster([(ln, 6.0) for ln in rails], ww, hh, 1.0)
    solid |= raster(by(infra, "class", ("power_line", "bridge")), ww, hh)
    peak = (can == maximum_filter(can, size=9)) & (can > 3.5) & (can < 45) & ~solid
    rz, cx_ = np.nonzero(peak)
    ht = can[rz, cx_] * 1.12
    tx, tz_ = XMIN + cx_ + 0.5, ZMIN + rz + 0.5
    # evergreens stay green in the leaf-off spring photos; everything else reads brown or grey
    pine = np.zeros(len(tx), bool)
    try:
        for t in range(4):
            im = np.asarray(Image.open(os.path.join(RAW, f"aerial_{t % 2}_{t // 2}.jpg")).convert("RGB"), np.float32)[::-1]
            u = (tx - XMIN) / (XMAX - XMIN) * 2 - t % 2; v = (tz_ - ZMIN) / (ZMAX - ZMIN) * 2 - t // 2
            inside = (u >= 0) & (u < 1) & (v >= 0) & (v < 1)
            vi = np.clip((v[inside] * im.shape[0]).astype(int), 2, im.shape[0] - 3); ui = np.clip((u[inside] * im.shape[1]).astype(int), 2, im.shape[1] - 3)
            px = np.mean([im[vi + dy, ui + dx] for dy in (-2, 0, 2) for dx in (-2, 0, 2)], axis=0)
            # in the leaf-off photo conifers are the dark crowns that are not browner than they are green
            pine[inside] = (px.mean(1) < 76) & (px[:, 1] >= px[:, 0] * 0.99)
    except FileNotFoundError:
        pine = rng.random(len(tx)) < 0.35
    in_forest = forest_m[np.clip(((tz_ - ZMIN) / (ZMAX - ZMIN) * TEX).astype(int), 0, TEX - 1), np.clip(((tx - XMIN) / (XMAX - XMIN) * TEX).astype(int), 0, TEX - 1)]
    CAP = 42000
    drop = in_forest & (rng.random(len(tx)) > max(0.0, (CAP - (~in_forest).sum())) / max(1, in_forest.sum()))
    tx, tz_, ht, pine = tx[~drop], tz_[~drop], ht[~drop], pine[~drop]
    # crown radius: how much canopy around the peak stays above 60% of its height
    rz, cx_ = (tz_ - ZMIN).astype(int), (tx - XMIN).astype(int)
    crown = np.zeros(len(tx), np.float32); K = 8
    pad = np.pad(can, K, mode="constant")
    yy, xx = np.mgrid[-K:K + 1, -K:K + 1]; disc = (yy * yy + xx * xx) <= K * K
    for i in range(len(tx)):
        win = pad[rz[i]:rz[i] + 2 * K + 1, cx_[i]:cx_[i] + 2 * K + 1]
        crown[i] = math.sqrt(float(((win > can[rz[i], cx_[i]] * 0.6) & disc).sum()) / math.pi)
    # in closed canopy that fills the window, so a crown is also no wider than the gap to its neighbours allows
    from scipy.spatial import cKDTree
    nn = cKDTree(np.c_[tx, tz_]).query(np.c_[tx, tz_], k=3)[0]
    crown = np.clip(np.minimum(crown * 1.15, nn[:, 1:].mean(1) * 0.62), 1.0, 8.0)
    scale = ht
    print(f"lidar trees {len(tx)} ({int(pine.sum())} evergreen), town {int((~in_forest[~drop]).sum())}")
if NDSM is None: scale, crown = scale * 9.0, scale * 2.6      # no lidar: plausible sizes
# x, z, height, crown radius
tree = lambda m: [round(float(v), 1) for t in zip(tx[m], tz_[m], scale[m], crown[m]) for v in t]

# ---------------------------------------------------------------- props + places
piers = []
for r in infra:
    if r["class"] in ("pier", "boardwalk"):
        g = r["g"]
        for ln in (clip_lines(g) if g.geom_type == "LineString" else [q.exterior for q in polys(g)]):
            piers.append({"closed": g.geom_type != "LineString", "pts": [round(v, 2) for xz in ln.coords for v in xz]})
pts_of = lambda cls: [round(v, 1) for r in infra if r["class"] in cls and r["g"].geom_type == "Point" and WORLD.contains(r["g"]) for v in (r["g"].x, r["g"].y)]
plist = []
seen = set()
for r in places:
    if not r["name"] or (r["confidence"] or 0) < 0.6 or not WORLD.contains(r["g"]) or r["name"] in seen: continue
    seen.add(r["name"]); plist.append({"name": r["name"], "cat": r["basic_category"] or "", "x": round(r["g"].x, 1), "z": round(r["g"].y, 1)})
for b, g in zip(buildings, bld_geoms):
    if b["name"] and b["name"] not in seen:
        seen.add(b["name"]); c = g.centroid; plist.append({"name": b["name"], "cat": b["kind"], "x": round(c.x, 1), "z": round(c.y, 1)})
# named buildings (city hall, library, churches, schools) lead the list: the town map labels the first ones it has room for
bnames = {b["name"] for b in buildings if b["name"]}
plist.sort(key=lambda q: q["name"] not in bnames)
labels = [{"name": w["name"], "cat": "water", "x": round(c.x, 1), "z": round(c.y, 1)} for w in water if w["name"]
          for c in [w["g"].intersection(WORLD).representative_point() if not w["g"].intersection(WORLD).is_empty else None] if c is not None]

for r in roads: del r["_g"]
HS, HO = 50.0, 100.0
(np.clip((H + HO) * HS, 0, 65535).astype("<u2")).tofile(os.path.join(OUT, "heights.bytes"))
meta = {"place": "Newport, Vermont", "originLat": LAT0, "originLon": LON0, "xmin": XMIN, "zmin": ZMIN, "xmax": XMAX, "zmax": ZMAX,
        "cell": CELL, "gw": GW, "gh": GH, "heightScale": HS, "heightOffset": HO, "lakeLevel": LAKE,
        "attribution": "Map data (c) OpenStreetMap contributors, Overture Maps Foundation. Elevation: USGS 3DEP via Mapzen terrain tiles. Aerial imagery: Vermont Center for Geographic Information. Street photos and pavement scans: Mapillary contributors incl. VTrans, CC BY-SA."}
data = {"meta": meta, "roads": roads, "nodes": nodes, "rails": rails_out, "buildings": buildings,
        "paths": [{"name": n, "cls": c, "width": w, "pts": [round(v, 2) for xz in ln.coords for v in xz]} for ln, w, n, c in paths],
        "trees": tree(~pine), "pines": tree(pine), "piers": piers, "poles": pts_of(("power_pole", "power_tower")),
        "signals": pts_of(("traffic_signals",)), "places": plist, "labels": labels}
json.dump(data, open(os.path.join(OUT, "map.json"), "w"), separators=(",", ":"))
print(f"world {XMAX-XMIN:.0f} x {ZMAX-ZMIN:.0f} m, grid {GW}x{GH}, lake {LAKE:.1f} m, height {H.min():.1f}..{H.max():.1f}")
print(f"roads {len(roads)} ({sum(r['bridge'] for r in roads)} bridge pieces) nodes {len(nodes)} rails {len(rails_out)} buildings {len(buildings)} "
      f"trees {len(tx)} places {len(plist)} piers {len(piers)}")
print({k: os.path.getsize(os.path.join(OUT, k)) for k in os.listdir(OUT)})
