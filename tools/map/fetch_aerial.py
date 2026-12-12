#!/usr/bin/env python3
"""Download Vermont's public orthophotos (VCGI "best of color") for the mapped area.

Usage: fetch_aerial.py <map.json> <out_dir>
Writes aerial_<ix>_<iz>.jpg: a 2x2 grid of 4096 px tiles, (0,0) = south-west,
each linear in lon/lat so it lines up with the game's local metre grid.
"""
import sys, os, json, io, math, subprocess, urllib.parse
from PIL import Image

meta = json.load(open(sys.argv[1]))["meta"]
OUT = sys.argv[2]; os.makedirs(OUT, exist_ok=True)
URL = "https://maps.vcgi.vermont.gov/arcgis/rest/services/EGC_services/IMG_VCGI_CLR_WM_CACHE/ImageServer/exportImage"
p = math.radians(meta["originLat"])
MLAT = 111132.92 - 559.82 * math.cos(2 * p) + 1.175 * math.cos(4 * p)
MLON = 111412.84 * math.cos(p) - 93.5 * math.cos(3 * p)
lon = lambda x: meta["originLon"] + x / MLON
lat = lambda z: meta["originLat"] + z / MLAT
T, SUB, N = 4096, 2048, 2
dx, dz = (meta["xmax"] - meta["xmin"]) / N, (meta["zmax"] - meta["zmin"]) / N

# the server stretches the bbox to the pixel aspect ratio, so ask for pixels that are square in degrees and resample
WW = int(round(SUB * (dx / MLON) / (dz / MLAT)))

for ix in range(N):
    for iz in range(N):
        tile = Image.new("RGB", (T, T))
        for sx in range(T // SUB):
            for sz in range(T // SUB):
                x0 = meta["xmin"] + ix * dx + sx * dx * SUB / T; z0 = meta["zmin"] + iz * dz + sz * dz * SUB / T
                q = {"bbox": f"{lon(x0)},{lat(z0)},{lon(x0 + dx * SUB / T)},{lat(z0 + dz * SUB / T)}", "bboxSR": 4326, "imageSR": 4326,
                     "size": f"{WW},{SUB}", "format": "jpgpng", "interpolation": "RSP_BilinearInterpolation", "f": "image"}
                data = subprocess.run(["curl", "-sf", "-m", "180", URL + "?" + urllib.parse.urlencode(q)], check=True, capture_output=True).stdout
                tile.paste(Image.open(io.BytesIO(data)).convert("RGB").resize((SUB, SUB), Image.LANCZOS), (sx * SUB, T - (sz + 1) * SUB))
        tile.save(os.path.join(OUT, f"aerial_{ix}_{iz}.jpg"), quality=86)
        print("tile", ix, iz, flush=True)
