# The continuous zoom

One pinch from the great chart down over the island and the village to standing in the street, and back.

![strip](zoom/strip.jpg)

Serve the folder and open it: `python3 -m http.server 8000`, then `http://localhost:8000/tools/zoom/`. Nothing is asked
of any other site. It opens in the sky over home. `?play` goes down and back, `?meter` shows frame time, triangles, calls
and memory, `?z=0.8` opens part way (`?z=-0.2` in the street). It is Old Town, seed 1.

![opening, names, and a press down to a street](zoom/open.jpg)

## Hands (`hands.js`, `over.js`)

| | Phone | Computer |
|---|---|---|
| Move | one finger; the ground stays under it, and glides on after a flick | drag, or arrows |
| Zoom | pinch about the fingers; double-tap in, two-finger tap out; double-tap and slide | wheel or trackpad pinch at the cursor, double-click, + and - |
| Turn, tip | twist; two fingers up or down | right-drag or ctrl-drag |
| Fly down | press a street or house | the same |
| On foot | drag to look, hold to walk, pinch in to rise | the same, or W A S D |

- **Free and authored views.** `Zoom.At` still gives the authored view for a zoom. A hand's changes are kept beside it (`Free`:
  slid, turned, tipped, raised) and added, less and less from 6 km across, so the chart is always square to you and nothing jumps.
- **A press** flies along one smooth path (`Zoom.Fly`) to the open ground nearest the press, 1.5 m or more from any wall, and faces
  you where there is room and, if it can be had, the mountain. Only the ground within 48 m of the door has a street level: a press
  farther off lands at the nearest place inside that.
- **The ember** stands over the door and goes out as you land. Press it to come down by the door itself.
- **Street names** are off until the small A (or N) is pressed. The letters are the chart's own (`tools/chart/letters.py`), set along
  each street, upright to the reader, few at a time, gone below 130 m across and above 4.6 km.
- **The staff** (`staff.js`) is raised by the small stick, or F, on foot only. Press again to send its light out; hold, or G, puts it
  away. `?staff=1` and `?rays=2.3` hold it, and its light that many seconds on, for a picture; add `&z=-0.2&still`.
- **The map credit** shows in the opening smoke and on the help page, with its link.

`node tools/zoom/hands.test.js` tries every gesture in a real page, with touches sent as a phone sends them.

## How it works

- **One number.** `Zoom.At(z)` (`Runtime/Zoom.cs`) gives the camera and every share of the change. Nothing is remembered
  or timed, so it runs backwards exactly. The ground across the screen grows by the same ratio for the same pinch.
- **One place.** The chart lies on the sea's surface, at true scale. A shore point and its place on the chart are the
  same point in space, so no camera can part them. The ink of crests and slopes lies on the terrain itself.
- **Hills onto paper.** The island is drawn as seen from 51 degrees down, the tilt the camera holds through the change.
  Heights then sink along that line of sight, so the drawing barely moves. Only then does the camera turn to face the
  sheet, and the drawn mountain grows to 3.4 times its height, as a pen would have it.
- **What you see.** The pen sets out from the village and runs both ways round the coast; crests are inked from the
  summit down, then the shaded slopes, woods and streams. The far sea dries to bare vellum first and draws in to the
  shore. Lit ground dries before the folds and the mountain. The other islands are written outward from home.
- **The chart's home island** is now the generator's (`tools/chart/homeland.py`, `chart.py --home-land`). Fine strokes
  drop out as you pull back, and lines keep a pen's width on the screen.

| Across a tall phone | z | |
|---|---|---|
| 5 m to 10 km | 0 to 0.76 | living island; the view turns to north by 7 km |
| 10 to 50 km | 0.76 to 0.92 | the change |
| 50 to 118 km | 0.92 to 1 | the chart; on a tall screen it fills the height, so drag to see the rest |

## Rebuild

    dotnet run -c Release --project core/Tekton.Cli -- zoom samples/old-town --out tools/zoom/bake
    python3 tools/zoom/bake.py samples/old-town --places tools/chart/places.json
    python3 tools/zoom/names.py samples/old-town
    node tools/zoom/table.js            # the browser's maths, for ZoomTests
    node tools/zoom/shoot.js out 0 0.3 0.52 0.68 0.77 0.795 0.83 1      # add --time to time frames

The street level, which needs the asset cache once and `npm i meshoptimizer` somewhere on `NODE_PATH`:

    python3 tools/zoom/surfaces.py <asset cache>/polyhaven          # data/near/*.jpg, the same for every place
    dotnet run -c Release --project core/Tekton.Cli -- near samples/old-town --out tools/zoom/bake/near      # 1 GB, 3 GB of memory
    node tools/zoom/near.js                                         # near.js and near.bin, about 4 minutes

Another place, kept out of git (`private/` is ignored; a real home's folder must never be anywhere else):

    P=private/zoom; W=<world folder>
    dotnet run -c Release --project core/Tekton.Cli -- zoom $W --home-reach 40 --out $P/bake
    dotnet run -c Release --project core/Tekton.Cli -- near $W --home-reach 40 --out $P/bake/near
    python3 tools/zoom/bake.py $W --places tools/chart/places.json --bake $P/bake --out $P/data
    python3 tools/zoom/names.py $W --out $P/data
    node tools/zoom/near.js --in $P/bake/near --place $P/bake/place.json --out $P/data      # --sun azimuth,height to choose the light

then serve the repo's root and open `/tools/zoom/?data=../../private/zoom/data`.

## Down to the street (`near.js`, `street.js`)

- Below z 0 the view leaves the outdoor camera and comes to a pair of eyes 1.62 m up, all the way at z -0.2
  (`Zoom.Street`, `Walker`). The outdoor camera stands behind and over the same spot, facing the same way, so nothing swings.
- `near.js` picks the spot: near the door, off the walls, with the mountain open ahead and houses to either side.
- Houses whose middle is within 74 m are the generator's own, thinned from 8 million triangles to about 350 thousand and cut in
  22 m tiles. They take the simple houses' place between 760 and 330 m across by an even dither. Their sky light and
  bounce are worked out per point (28 rays); the sun is a shadow map drawn once when the page opens.
- The ground keeps the island's own colour and lets the scans in only near the eye, so there is no ring where it changes.
  Grass stands where the core grew it, in clumps, and is thinned by distance.
- **Any hour.** The street level is lit by `TEKTON_LIGHT` (`sky.js` owns it; `?hour=21`
  sets it). No sun is baked in: only how much sky each point sees, how much open ground and wall it faces, and what falls on it
  from 133 lamps behind doors and windows, which come up with `night`. The sun or moon is two shadow maps, drawn again
  when it has moved a third of a degree and otherwise free.
- The sun is a low morning one from the south-east on the living island and turns to the pen's north-west light between
  1.8 and 15 km across. The air is one law of height and distance at every zoom.
- If frames come late the picture is drawn at fewer pixels, down to one per CSS pixel.

## The staff and its light (`staff.js`)

![by day, by the door at night, and its light at 0.8, 2.3 and 4.6 seconds](zoom/staff.jpg)

- The staff is our own shape, made in code. The coal is one real light on ground, grass, walls and thatch, with a little lit mist. It breathes
  slowly and unevenly. It casts no shadows: it is held so near the eye that they would hide behind what casts them.
- Seven strands go out over the land, up over roofs, each a soft cord under a standing veil. They wave by a few slow sines that
  the ground's own light follows too, so what is lit is always under what shines. They fade in eight seconds.
- Counted: 17 thousand triangles and 3 calls. Guessed, not measured: well under 2 ms on an iPhone 13. The strands' light on the ground is
  the dearest part (seven short sums a pixel, only while they shine); drop to four strands there first.

## The village in its land (`village.js`)

Buildings and lanes are the map's: none moved, none added. The rest is grown round them when the page opens: lanes worn
unevenly inside their mapped width and fading to turf, a bare step at each door, kitchen beds where there is room, scrub and trees in
bunches, roofs of many ages; then small uneven fields that thin outward, broken hedges and walls, tracks by the easiest
ground to the shore, the hills and the mountain, and the mountain's own river led past the houses to the sea.

## Past the edge of the chart

![adrift](zoom/adrift.jpg)

Dragged past its edge the sheet frays, the ink stops and there is only mist. Two things for the interface, which writes the words:

| | game (`Zoom.cs`) | prototype |
|---|---|---|
| How far adrift, 0 to 1 | `Adrift(view)` for a drag, `Adrift(place)` for a voyage | `TEKTON_ZOOM.adrift` |
| Look over home | `Homeward(z, pan, t)`, t from 0 to 1 over `HomewardSeconds` (9) | `TEKTON_ZOOM.lookOverHome()` |

It is 0 until the middle of the view is 60 sheet px from the edge, and 1 at 360 px past it. The way back draws home in under the eye, then sinks to
620 m across, looking down on the player's house and village. A touch stops it. `Drag` and `PanTo` move the chart; for "less motion" go straight to t = 1.

## Checked (2026-12-22)

- `ZoomTests`, 16 passed. The generator's own shore and the lines the pen follows stay within 6 px on a 1179 px wide screen;
  a shore stroke is about 9 px there. The shore is traced on the land without its isles, and a skerry that stands off the coast is a ring of its own.
- 600 even steps from end to end at 260 x 390: no step changed the picture over 1.35 times as much as its neighbours.
- In the live page a drag east reached 1, and looking over home came to rest at 620 m across.
- No isle of the real terrain overlaps an invented one on the chart.

## Cost

Only a 4-core Intel Xeon at 2.3 GHz with **no graphics card** was available. In software, 390 x 585 takes 0.3 to 1.5 s a frame. That says nothing about a phone except which part is dearest: the change, where
each pixel works out both the living and the drawn picture.

A frame has 0.45 to 1.3 million triangles, most of them roofs and trees near the village; ink is about 0.19 million. For the phone: bake the ground colours to
textures (the prototype makes them from noise in every pixel), drop the chart's strokes until they are wanted, and
use fewer ground triangles. Data is 3 MB. Growing the village takes some seconds here when the page opens; the game should bake it. The target is 60 frames a second, not yet measured.

## Unproven

- Any phone, any graphics card, and Unity: nothing here is in the game yet. "Buttery smooth" is shown for the motion, not for the frame rate.
- The hand-over from the game's real village and materials to a far view. The prototype has its own simple roofs and colours.
- The light. The pen shades from the upper left, so the prototype's sun stands there. The game's sun must swing round, or soften, as the camera climbs.
- Any home but the sample.

## Seen on the way

- The street grid still reads as a grid from above 500 m: buildings may not move, so only planting and wear soften it.

## The sky view (sky.js, village.js)

- **Light.** `TEKTON_LIGHT` (sky.js) is the one light: `hour`, `sunDir` (toward the sun, or the moon at night), `sun`, `sky`,
  `ground`, `night`, `fog`. `?hour=` opens at an hour, `TEKTON_LIGHT.set(hour)` glides there, `.jump(hour)` is there at once,
  `?clock=600` runs the day. The sun moves freely: the two shadow maps are cast again when it has moved (at most every third
  frame), and the hills' long shadows come from four baked horizon heights (`uS0`, `uS1`), so no light is painted into any
  colour picture. Only the dimness close under walls and leaves is kept in the ground's mask.
- **Houses.** `Tekton.Cli air` bakes every standing house as `House.Far` or `Civic.Far` makes it, with its doors, yards and
  the holdings' plan; `bake_air.py` packs it as `data/air.js`. The page shades them with the street level's own scans and
  formulas, so a roof is one roof at every height.

      dotnet run -c Release --project core/Tekton.Cli -- air samples/old-town --out tools/zoom/bake
      python3 tools/zoom/bake_air.py

- **Which houses stand.** `Village.Here(place)` in the core says how much village is at a place, 0 to 1, and
  `Village.Stands(building)` whether a mapped house stands. The outline lies long round the mountain's foot, is narrow up
  the slope, runs out along lanes and closes before the map's own edge. So far only the air bake and the page ask it.
- **Cloud.** Ten thin sheets one above another at 520 to 690 m, drawn last in one call; the ground reads the same drifting
  field for the cloud's shadow.
- **Frames.** `node tools/zoom/skyshoot.js <out> --sheet docs/zoom/sky-hours.jpg` renders five views at four hours;
  `--views z0.56,z0.62,...` renders points of the climb. Software rendering proves nothing about speed.
