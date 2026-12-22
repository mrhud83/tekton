# The continuous zoom

One pinch from the outdoor camera (`follow`) over the village and the island to the great chart, and back.

![strip](zoom/strip.jpg)

Open `tools/zoom/index.html` in a browser and scroll or pinch; drag to move about the chart. `?play` runs it out and
back, `?stats` shows numbers, `?z=0.8` opens part way. It is Old Town, seed 1.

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
| 50 to 116 km | 0.92 to 1 | the chart; on a tall screen it fills the height, so drag to see the rest |

## Rebuild

    dotnet run -c Release --project core/Tekton.Cli -- zoom samples/old-town --out tools/zoom/bake
    python3 tools/zoom/bake.py samples/old-town --places tools/chart/places.json
    node tools/zoom/table.js            # the browser's maths, for ZoomTests
    node tools/zoom/shoot.js out 0 0.3 0.52 0.68 0.77 0.795 0.83 1      # add --time to time frames

## Checked (2026-12-22)

- `ZoomTests`, 11 passed. The generator's own shore (200 points) and the line the pen follows stay within 4.6 px on a
  1179 px wide screen; a shore stroke is about 9 px there. The gap is the 22 m grid the chart's shore is traced on. The
  pen then wanders a pixel or two more, which the test does not count. Moving the chart 150 m makes the test fail, as it should.
- 600 even steps from end to end at 260 x 390: no step changed the picture over 1.35 times as much as its neighbours.
  A last change to wall tops and ground grain came after that run.
- Scrolling all the way out and back in the live page returned to the start.

## Cost

Only a 4-core Intel Xeon at 2.3 GHz with **no graphics card** was available. In software, 780 x 1170 takes 0.7 to 3.0 s a
frame and 390 x 585 takes 0.3 to 1.7 s. That says nothing about a phone except which part is dearest: the change, where
each pixel works out both the living and the drawn picture.

A frame has 0.45 to 0.8 million triangles, of which ink is about 0.19 million. For the phone: bake the ground colours to
textures (the prototype makes them from noise in every pixel), drop the chart's strokes until they are wanted, and
use fewer ground triangles. Data is 3 MB. The target is 60 frames a second, not yet measured.

## Unproven

- Any phone, any graphics card, and Unity: nothing here is in the game yet. "Buttery smooth" is shown for the motion, not for the frame rate.
- The hand-over from the game's real village and materials to a far view. The prototype has its own simple roofs and colours.
- The light. The pen shades from the upper left, so the prototype's sun stands there. The game's sun must swing round, or soften, as the camera climbs.
- Any home but the sample.

## Seen on the way

- From about 1 km up, the mapped square shows: a flat, straight-sided plateau with streaked slopes at its rim. That is the
  terrain's blend at the map's edge, and it needs softening there.
- A real street grid reads as a grid from above. Trees, yards and mixed roofs must break it up.
