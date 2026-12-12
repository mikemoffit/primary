#!/usr/bin/env python3
"""Download Vermont's 2023 QL1 lidar (VCGI) for the mapped area at 1 m.

Usage: fetch_lidar.py <map.json> <raw_dir>
Writes <raw_dir>/lidar.npz with dem (bare earth) and dsm (first return: roofs, tree tops),
metres above sea level, row 0 = south, linear in lon/lat so it lines up with the game grid.
"""
import sys, os, json, io, math, subprocess, urllib.parse
import numpy as np
from PIL import Image

meta = json.load(open(sys.argv[1]))["meta"]
BASE = "https://maps.vcgi.vermont.gov/arcgis/rest/services/EGC_services/%s/ImageServer/exportImage"
p = math.radians(meta["originLat"])
MLAT = 111132.92 - 559.82 * math.cos(2 * p) + 1.175 * math.cos(4 * p)
MLON = 111412.84 * math.cos(p) - 93.5 * math.cos(3 * p)
lon = lambda x: meta["originLon"] + x / MLON
lat = lambda z: meta["originLat"] + z / MLAT
W, H = int(round(meta["xmax"] - meta["xmin"])), int(round(meta["zmax"] - meta["zmin"]))
STRIP = 2048

def grab(service):
    out = np.zeros((H, W), np.float32)
    for r0 in range(0, H, STRIP):
        for c0 in range(0, W, STRIP):
            h, w = min(STRIP, H - r0), min(STRIP, W - c0)
            x0, z0 = meta["xmin"] + c0, meta["zmin"] + r0
            # the server stretches the bbox to the pixel aspect ratio, so ask for pixels that are square in degrees
            # (wider than the 1 m grid) and resample to the grid afterwards
            ww = int(round(w * MLAT / MLON))
            q = {"bbox": f"{lon(x0)},{lat(z0)},{lon(x0 + w)},{lat(z0 + h)}", "bboxSR": 4326, "imageSR": 4326, "size": f"{ww},{h}",
                 "format": "tiff", "pixelType": "F32", "interpolation": "RSP_BilinearInterpolation", "f": "image"}
            data = subprocess.run(["curl", "-sf", "-m", "300", BASE % service + "?" + urllib.parse.urlencode(q)], check=True, capture_output=True).stdout
            out[r0:r0 + h, c0:c0 + w] = np.array(Image.open(io.BytesIO(data)).convert('F').resize((w, h), Image.BILINEAR), np.float32)[::-1]
            print(service[9:17], r0, c0, flush=True)
    return out

dem = grab("IMG_VCGI_LIDARDEM_SP_NOCACHE_v1")
dsm = grab("IMG_VCGI_LIDARDSM_SP_NOCACHE_V1")
np.savez_compressed(os.path.join(sys.argv[2], "lidar.npz"), dem=dem, dsm=dsm)
print(dem.shape, float(dem.min()), float(dem.max()), float(np.percentile(dsm - dem, 99)))
