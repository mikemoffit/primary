#!/usr/bin/env python3
"""Placeholder building facades from Mapillary street-level photos.

  fetch_facades.py select <map.json> <heights.bytes> <images.json> <picks.json> [skip_user,skip_user]
  fetch_facades.py render <picks.json> <photo_cache_dir> <Assets/Resources/Facades>

`images.json` is a list of Mapillary image records with computed_geometry,
computed_rotation, computed_altitude, camera_parameters, width, height, captured_at
and creator. `select` projects every wall into every nearby photo using the photo's
reconstructed camera pose and keeps the photo that shows the wall largest and
unobstructed by other buildings. `render` downloads those photos (through `curl`,
which must already be authorised for graph.mapillary.com) and warps the wall
out of each into <buildingid>_<wall>.jpg, the name the game looks for.

Mapillary imagery is CC BY-SA 4.0; credits.txt lists the contributors.
"""
import json, math, os, subprocess, sys
import numpy as np


def rodrigues(r):
    r = np.asarray(r, float); th = np.linalg.norm(r)
    if th < 1e-9: return np.eye(3)
    k = r / th
    K = np.array([[0, -k[2], k[1]], [k[2], 0, -k[0]], [-k[1], k[0], 0]])
    return np.eye(3) + math.sin(th) * K + (1 - math.cos(th)) * K @ K


class Ground:
    def __init__(self, meta, path):
        self.m = meta
        self.g = np.frombuffer(open(path, 'rb').read(), '<u2').reshape(meta['gh'], meta['gw']).astype(np.float32) / meta['heightScale'] - meta['heightOffset']

    def h(self, x, z):
        m = self.m
        i = min(max(int(round((x - m['xmin']) / m['cell'])), 0), m['gw'] - 1)
        j = min(max(int(round((z - m['zmin']) / m['cell'])), 0), m['gh'] - 1)
        return float(self.g[j, i])


def project(cam, pts):
    """pts: Nx3 east,north,up relative to map origin -> pixel coords (thumbnail-independent, unit = max(w,h)) and depth."""
    pc = (cam['R'] @ (pts - cam['C']).T).T
    z = pc[:, 2]
    zz = np.where(z > 1e-6, z, 1e-6)
    u, v = pc[:, 0] / zz, pc[:, 1] / zz
    f, k1, k2 = cam['f'], cam['k1'], cam['k2']
    r2 = u * u + v * v
    d = 1 + k1 * r2 + k2 * r2 * r2
    return np.stack([f * d * u, f * d * v], 1), z


def select(map_path, heights_path, images_path, out_path, skip_users=''):
    skip = set(skip_users.split(','))
    from shapely.geometry import Polygon, LineString
    from shapely.strtree import STRtree
    M = json.load(open(map_path)); meta = M['meta']
    G = Ground(meta, heights_path)
    mlat = 111132.92 - 559.82 * math.cos(2 * math.radians(meta['originLat']))
    mlon = 111412.84 * math.cos(math.radians(meta['originLat'])) - 93.5 * math.cos(3 * math.radians(meta['originLat']))
    cams = []
    for im in json.load(open(images_path)):
        if im.get('camera_type') not in ('perspective', 'brown', None) or 'computed_rotation' not in im or 'computed_geometry' not in im: continue
        if (im.get('creator') or {}).get('username') in skip: continue      # e.g. downward-looking pavement surveys
        lon, lat = im['computed_geometry']['coordinates']
        x, z = (lon - meta['originLon']) * mlon, (lat - meta['originLat']) * mlat
        if not (meta['xmin'] < x < meta['xmax'] and meta['zmin'] < z < meta['zmax']): continue
        cp = im.get('camera_parameters') or [0.85, 0, 0]
        w, h = im.get('width', 4), im.get('height', 3)
        cams.append(dict(id=im['id'], x=x, z=z, C=np.array([x, z, G.h(x, z) + 2.2]), R=rodrigues(im['computed_rotation']),
                         f=cp[0], k1=cp[1] if len(cp) > 1 else 0, k2=cp[2] if len(cp) > 2 else 0,
                         hw=0.5 * w / max(w, h), hh=0.5 * h / max(w, h), w=w, h=h,
                         year=1970 + im.get('captured_at', 0) / 3.15576e10, by=(im.get('creator') or {}).get('username', '')))
    print(len(cams), 'usable photos')
    cx = np.array([c['x'] for c in cams]); cz = np.array([c['z'] for c in cams])
    polys = []
    for b in M['buildings']:
        p = b['pts']; ring = [(p[i], p[i + 1]) for i in range(0, len(p), 2)]
        polys.append(Polygon(ring).buffer(-0.3) if len(ring) >= 3 else Polygon())
    tree = STRtree(polys)
    picks = []
    for bi, b in enumerate(M['buildings']):
        p = b['pts']; ring = [(p[i], p[i + 1]) for i in range(0, len(p), 2)]
        n = len(ring)
        if n < 3: continue
        gs = [G.h(x, z) for x, z in ring]
        floor = min(gs) + (max(gs) - min(gs)) * 0.6 + 0.15; top = floor + b['h']
        for i in range(n):
            (x0, z0), (x1, z1) = ring[i], ring[(i + 1) % n]
            dx, dz = x1 - x0, z1 - z0; L = math.hypot(dx, dz)
            if L < 4 or b['h'] < 2.5: continue
            nx, nz = -dz / L, dx / L                       # outward
            mx, mz = (x0 + x1) / 2, (z0 + z1) / 2
            near = np.nonzero((np.abs(cx - mx) < 45) & (np.abs(cz - mz) < 45))[0]
            if not len(near): continue
            # image left = wall end p1 (see WorldBuilder: u runs 1 -> 0 from p0 to p1); order TL, TR, BR, BL
            corners = np.array([[x1, z1, top], [x0, z0, top], [x0, z0, floor], [x1, z1, floor]])
            best = None
            for ci in near:
                c = cams[ci]
                ox, oz = c['x'] - mx, c['z'] - mz; dist = math.hypot(ox, oz)
                side = ox * nx + oz * nz
                if side < 3 or dist > 45 or side / dist < 0.34: continue        # in front, not more than ~70 deg off the normal
                uv, depth = project(c, corners)
                if depth.min() < 1.5: continue
                if np.abs(uv[:, 0]).max() > c['hw'] * 0.99 or np.abs(uv[:, 1]).max() > c['hh'] * 0.99: continue
                wpx = min(np.linalg.norm(uv[0] - uv[1]), np.linalg.norm(uv[3] - uv[2])) * 2048    # at the 2048 thumbnail
                hpx = min(np.linalg.norm(uv[0] - uv[3]), np.linalg.norm(uv[1] - uv[2])) * 2048
                if wpx / L < 9 or hpx / b['h'] < 9: continue
                score = min(wpx / L, hpx / b['h']) * (1 + 0.04 * (c['year'] - 2013))
                if best is None or score > best[0]: best = (score, ci, uv)
            if best is None: continue
            # nothing else built between the camera and the wall
            score, ci, uv = best; c = cams[ci]; clear = True
            for t in (0.15, 0.5, 0.85):
                wx, wz = x0 + dx * t + nx * 0.4, z0 + dz * t + nz * 0.4
                ray = LineString([(c['x'], c['z']), (wx, wz)])
                for k in tree.query(ray):
                    if k != bi and polys[k].intersects(ray): clear = False; break
                if not clear: break
            if not clear: continue
            picks.append(dict(slot='%s_%d' % (b['id'], i), image=c['id'], by=c['by'], year=int(c['year']), score=round(float(score), 1),
                              len=round(L, 2), h=b['h'], quad=[[round(float(a), 5), round(float(q), 5)] for a, q in uv], hw=c['hw'], hh=c['hh']))
    json.dump(picks, open(out_path, 'w'))
    print(len(picks), 'walls matched,', len({q['image'] for q in picks}), 'photos,', len({q['slot'].split('_')[0] for q in picks}), 'buildings')


def looks_like_wall(im):
    """Photo positions are only good to a few metres, so some crops land on lawn, trees or sky. Reject those."""
    a = np.asarray(im.resize((64, 64)), np.float32); r, g, b = a[..., 0], a[..., 1], a[..., 2]
    veg = (g > r * 1.04) & (g > b * 1.08)
    sky = (b > r * 1.12) & (b > g * 1.02) & (b > 120)
    grey = a.mean(2)
    detail = float(np.abs(np.diff(grey, axis=0)).mean() + np.abs(np.diff(grey, axis=1)).mean())    # bare pavement is featureless
    return float((veg | sky).mean()) < 0.33 and detail > 9


def homography(src, dst):
    A = []
    for (x, y), (u, v) in zip(src, dst):
        A.append([x, y, 1, 0, 0, 0, -u * x, -u * y]); A.append([0, 0, 0, x, y, 1, -v * x, -v * y])
    return np.linalg.solve(np.array(A, float), np.array(dst, float).reshape(8))


def render(picks_path, cache, out_dir, limit=100000):
    from PIL import Image
    os.makedirs(cache, exist_ok=True); os.makedirs(out_dir, exist_ok=True)
    picks = sorted(json.load(open(picks_path)), key=lambda q: -q['score'])[:limit]
    done = 0; credits = {}
    for q in picks:
        out = os.path.join(out_dir, q['slot'] + '.jpg')
        credits.setdefault(q['by'] or 'unknown', set()).add(q['image'])
        if os.path.exists(out): done += 1; continue
        src = os.path.join(cache, q['image'] + '.jpg')
        if not os.path.exists(src):
            r = subprocess.run(['curl', '-s', '-m', '30', 'https://graph.mapillary.com/%s?fields=thumb_2048_url' % q['image']], capture_output=True, text=True)
            try: url = json.loads(r.stdout)['thumb_2048_url']
            except Exception: print('no url', q['image'], r.stdout[:120]); continue
            if subprocess.run(['curl', '-s', '-f', '-m', '60', '-o', src, url]).returncode != 0:
                print('download failed', q['image'], url.split('/')[2]); 
                if os.path.exists(src): os.remove(src)
                continue
        try: im = Image.open(src).convert('RGB')
        except Exception: os.remove(src); continue
        W, H = im.size; s = max(W, H)
        quad = [(u * s + W / 2, v * s + H / 2) for u, v in q['quad']]            # TL, TR, BR, BL in pixels
        oh = 256; ow = int(min(1024, max(64, round(oh * q['len'] / q['h'] / 16) * 16)))
        co = homography([(0, 0), (ow, 0), (ow, oh), (0, oh)], quad)            # output -> source
        crop = im.transform((ow, oh), Image.PERSPECTIVE, tuple(co), Image.BICUBIC)
        if not looks_like_wall(crop): credits[q['by'] or 'unknown'].discard(q['image']); continue
        crop.save(out, quality=82)
        done += 1
        if done % 50 == 0: print(done, flush=True)
    with open(os.path.join(out_dir, 'credits.txt'), 'w') as f:
        f.write('Facade photos are crops of Mapillary street-level images (https://www.mapillary.com), licensed CC BY-SA 4.0.\nContributors: '
                + ', '.join('%s (%d photos)' % (k, len(v)) for k, v in sorted(credits.items(), key=lambda kv: -len(kv[1]))) + '\n')
    print(done, 'facades in', out_dir)


if __name__ == '__main__':
    if sys.argv[1] == 'select': select(*sys.argv[2:7])
    else: render(sys.argv[2], sys.argv[3], sys.argv[4], *(int(a) for a in sys.argv[5:6]))
