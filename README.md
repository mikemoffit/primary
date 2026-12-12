# Newport Drive

An open-world walk-and-drive game built in Unity (URP, WebGL target). The first level is a
real-scale copy of **Newport, Vermont** generated from open map data: every street, 2,300
building footprints with their real heights, Lake Memphremagog's shoreline, the rail line,
the bridges and the hills.

- `NewportDrive/` – the Unity project (Unity 6000.7, URP). The town is generated at start-up
  by `Assets/Scripts/WorldBuilder.cs` from the data in `Assets/Resources/Map/`.
- `tools/map/` – the pipeline that produces that data:
  1. `fetch_overture.py` – downloads buildings, roads, water, land use and places from Overture Maps
  2. `fetch_dem.py` – downloads terrain elevation tiles
  3. `build_map.py <raw_dir> NewportDrive/Assets/Resources/Map` – writes `map.json`, `heights.bytes`, `ground.jpg`

  To build a different town, change the bounding box and origin at the top of the three scripts.

## Controls

Click to capture the mouse · WASD move/drive · Shift run · Space jump/handbrake · F enter/exit car ·
R put car back on the road · M town map (click to travel) · H help.

## Building for the web

In the Editor: **Newport ▸ Build for web** (output in `NewportDrive/Build/web`), or headless:
`Unity -batchmode -projectPath NewportDrive -executeMethod Newport.EditorTools.NewportSetup.BuildWeb`.

## Data credits

Map data © OpenStreetMap contributors and Overture Maps Foundation (ODbL / CDLA).
Elevation from USGS 3DEP via Mapzen/AWS terrain tiles.
