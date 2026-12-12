# Newport Drive

An open-world walk-and-drive game built in Unity (URP, WebGL target). The first level is a
real-scale copy of **Newport, Vermont** generated from open map data: every street, 2,300
building footprints with their real heights, Lake Memphremagog's shoreline, the rail line,
the bridges and the hills.

- `NewportDrive/` – the Unity project (Unity 6000.7, URP). The town is generated at start-up
  by `Assets/Scripts/WorldBuilder.cs` from the data in `Assets/Resources/Map/`.
- `tools/map/` – the pipeline that produces that data (run in this order):
  1. `fetch_overture.py` – buildings, roads, water, land use and places from Overture Maps
  2. `fetch_dem.py` – coarse terrain tiles (fallback when lidar is not used)
  3. `fetch_lidar.py <map.json> <raw_dir>` – Vermont's 2023 1 m lidar: bare earth and surface models
  4. `fetch_aerial.py <map.json> <raw_dir>` – Vermont's public aerial photos, as four 4096 px tiles
  5. `build_map.py <raw_dir> NewportDrive/Assets/Resources/Map` – writes `map.json`, `heights.bytes`, `ground.jpg`;
     copy the `aerial_*.jpg` tiles into the same folder

  With lidar present, terrain, building heights, roof ridges and tree positions all come from it.
  To build a different town, change the bounding box and origin at the top of the scripts.

## Your own building photos

Every wall has a photo slot. In the game press **P**: the top-left corner shows the file name for the
wall nearest you (for example `77c46083_6.jpg`) and its size. Save a straight-on photo of that wall
under that name in `NewportDrive/Assets/Resources/Facades/` and rebuild; it replaces the generated
siding on that wall. Walls without a photo keep the generated look.

## Trees

Each of the ~33,500 trees is a lidar canopy peak: `tools/map/build_map.py` records its
position, height and crown radius, and uses the aerial photo to tell evergreens from
broadleaf trees. `tools/map/make_trees.py` paints the tree atlas (maple, a generic
broadleaf, birch, pine, spruce) with no downloaded models. In game, `Trees.cs` builds
full 3D trees (bark trunk plus leaf cards, casting shadows) within about 120 m of the
camera and flat cutouts of the same trees beyond that.

## Placeholder facades and road surface from Mapillary

`tools/map/fetch_facades.py` matches Mapillary street-level photos to walls using each
photo's reconstructed camera pose, warps the wall out of the best photo and writes it to
`NewportDrive/Assets/Resources/Facades/<building>_<wall>.jpg` (the same slots your own
photos go in; replace or delete any file). Photo positions are only good to a few metres,
so crops are rough and anything that looks like lawn, sky or bare road is discarded.
`tools/map/make_asphalt.py` turns VTrans pavement-survey scans into the asphalt grain
used on every road. Both need a Mapillary access token available to `curl` for
`graph.mapillary.com`. Mapillary imagery is CC BY-SA 4.0; see `Facades/credits.txt`.

## Controls

Click to capture the mouse · WASD move/drive · Shift run · Z walk/jog · C crouch · Space jump/handbrake ·
F enter/exit car · R put car back on the road · M town map (click to travel) · V or scroll: camera
near/medium/far · right mouse: aim view (Q swaps shoulder) · [ ] mouse-look speed ·
G aerial photo / drawn map ground · P photo slots · H help.

The level opens on a balloon-camera shot looking straight down on about a square mile, then drops to
the player; any click or key skips it.

## Player character

`NewportDrive/Assets/CharacterKit` is the rigged, animated player model. **Newport ▸ Build player prefab**
(run automatically by Configure and the web build) copies it to `Assets/Resources/Player` with URP
materials; without it the game falls back to a simple block figure.

## Building for the web

In the Editor: **Newport ▸ Build for web** (output in `NewportDrive/Build/web`), or headless:
`Unity -batchmode -projectPath NewportDrive -executeMethod Newport.EditorTools.NewportSetup.BuildWeb`.

## Playing it from a website

`docs/` holds a ready-to-serve copy of the web build (refresh it by copying
`NewportDrive/Build/web/Build/` over `docs/Build/` after a new build). To host it
with GitHub Pages: repository Settings → Pages → "Deploy from a branch", pick the
branch and the `/docs` folder. Any static web host works the same way.

## Data credits

Map data © OpenStreetMap contributors and Overture Maps Foundation (ODbL / CDLA).
Lidar elevation and aerial imagery from the Vermont Center for Geographic Information (VCGI).
Fallback elevation from USGS 3DEP via Mapzen/AWS terrain tiles.
