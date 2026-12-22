# Reproducibility: does it hold anywhere?

The bar is that the result can be "reproduced anywhere, with variations for building size and type". The first part of this page is the state on 2026-12-22; the survey of 2026-12-21, which found faults B1-B12, is kept below it for the record. Numbers come from `core/Tekton.Probe`; nothing is from memory.

## State on 2026-12-22

Eight public places, two seeds each (1 and 7), on the merged code. No crash, exception or NaN in any of the 16 slices, no wall beside no footprint, and every building with a free wall long enough for a door has one.

| Place | Street picked | Built width | Wall closeness 0-1 | Fronting (houses) | Buildings | Doors over 0.9 m up / worst | No door | Walls buried > 3 m | Street > 1 m inside a footprint | Triangles (seeds 1, 7) | Build time, busy machine |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Old Town (sample) | road | 6.5 m | 0.74 | 6 (6) | 29 | 0 / 0.6 m | 0 | 0 | 0 | 4.0, 4.0 M | 7-8 s |
| Castle Combe | road | 3.6 m | 1.00 | 7 (7) | 28 | 0 / 0.6 m | 0 | 0 | 0 | 5.3, 5.2 M | 5-6 s |
| Levittown | residential road | 6.5 m | 0.25 | 4 (4) | 19 | 0 / 0.3 m | 0 | 0 | 0 | 4.4, 5.0 M | 15-18 s |
| Chicago Loop | main street | 10 m | 0.67 | 5 (3) | 13 | 0 / 0.6 m | 0 | 0 | 3 | 2.3, 2.3 M | 9-11 s |
| Oia | road | 3.8 m | 0.81 | 5 (4) | 18 | 1-2 / 1.3 m | 0 | 0 | 0 | 4.3, 4.0 M | 24 s |
| Siena | pedestrian lane | 2.8 m | 1.00 | 7 (6) | 41 | 10 / 4.5 m | 6 | 4 | 2 | 2.9, 2.9 M | 15-17 s |
| Alfama, Lisbon | road | 4.4 m | 1.00 | 8 (8) | 86 | 47 / 5.3 m | 1 | 10 | 1 | 4.3, 4.4 M | 19 s |
| Positano | road | 3.5 m | 1.00 | 7 (7) | 63 | 99-101 / 6.5 m | 1 | 46 | 0 | 7.0, 6.7 M | 38-40 s |

Doors are measured as built, against the finished ground 1 m in front of the sill. Build times were taken while other work shared the machine, so read them as upper bounds. The buildings still without a door in Siena and Positano have no free wall of 2.5 m: neighbours stand against nearly every side. The one in Alfama (`bgg8jjd`) has since been given a door onto the passage beside it (seed 1 surveyed again: none without a door).

### What changed

- **The picker looks for a village lane** (`Slice.cs`). It measures how close the walls stand on each side every 3 m along the stretch, counts houses, joined houses, trees and open ground, and marks down main roads, service alleys, big blocks, steep ground, stretches under buildings and the edge of the map. Pavements, aisles, drives, steps and field paths are never picked; pedestrian lanes can be. `picks <world>` prints the ten best streets and the reasons. B5 is fixed and B6 is a penalty.
- **A house faces its road, not the pavement before it** (`Plan.cs`), and never through another building. Before this, pavements took the fronts: in Old Town the default street scored 10.4, and with fronts given back to the roads three other streets score over 13.
- **Every building gets a way in**: where no street reaches it, the free wall that best faces the nearest street becomes its door side (`Edge.DoorSide`). B8 is fixed as far as free walls allow.
- **A street is no wider than the gap between its walls.** The map gives a class width (6.5 m for a road); `Plan` narrows it to the tightest tenth of the street and never widens it. Streets inside footprints (B7) fell from 9 to 0 in Positano and from 7 to 1 in Alfama, though the last also has a new stretch.
- **Home mode**: `slice <world> --home` builds round the player's own building, the one at the world's origin or the nearest house-sized one within 40 m. `Views.cs` finds the cameras (`home`, `door`, `out`, `yard`, `above`) by trying standing places, so none stands in a wall, trunk or prop.
- `--radius` and `--density` make a lighter slice for a check render on a small machine.

**The default Old Town stretch has moved** to another street, because houses there now face their road. For frames that must match earlier ones, use `--street sr152uxy7`, which still gives the same 36 m.

### Still open

| | Fault | Repro | Suggested change | File |
|---|---|---|---|---|
| B2b | On a steep hillside house doors hang over the lane | skipped test `On_a_steep_hillside...`; Positano `bwtq3kx`: relief 8.5 m, sill 6.5 m up | `House.Massing` sets `Floor0 = max(front, hi - 0.9) + 0.15`. With a front, use `front + 0.15` whatever `hi` is, treat the back as cut into the hill, and raise the eave to at least `hi + 2.2` | House.cs |
| B2c | Large buildings have the same fault | skipped test `On_a_slope_a_large_building...`: gate 4.3 m up on a 20% slope; Siena `bd0quog`: 4.5 m | take the floor from the ground at the gate, or terrace the wings; add a flight of steps at the gate | Civic.cs |
| B3 | Far land faces down, so Unity would not draw it | skipped test `The_land_beyond_the_map_faces_up` | swap two indices in the `land` loop | Landscape.cs |
| B13 | A house front cut into two or three volumes gets a door in each, so a small house shows two to four front doors; a gallery can also sit at roof level on a one-storey house | `slice <levittown> --home --at 149.6,-240`; `--at -217,120` for the gallery | one front door for a footprint under about 200 m2, on the volume nearest the middle of the front; ask for a gallery only where `Floors` is 2 | House.cs |
| B7 | A lane that passes under a building still cuts through it | Siena 2, Chicago 3 | build a passage, or stop the ground cut at the wall | Ground.cs, Town.cs |
| B14 | The lane's own olive can stand in the `market` view: in the new default Old Town stretch it fills half the frame (`Views.Clear` moves the camera out of the crown, but the tree still blocks the lane) | `slice samples/old-town` | plant it at least 1.5 m to the side of the line from the market camera to its target | Town.cs |
| B11 | 2.3-7.0 M triangles and up to 2 GB of memory for one slice; two builds were killed for want of memory while other work ran | `survey` on Positano or Castle Combe | far land takes about 0.9 M, and grass up to 4 M at Castle Combe on the older stretch: thin both by distance | Landscape.cs, Growth.cs |

### Does each place hold up as the village?

One look render finished, the Siena `market` view in mist (640 px, 12 samples): it reads as an old lane by the sea, but it is dark, with most of the frame in shade and the mist showing only at the far end. The rest was judged on flat-shaded previews drawn straight from the mesh (no materials, light or mist pass), so this covers massing, framing and layout only. Home mode was looked at the same way for five Levittown houses, one in Old Town and one in Siena; in all seven the views stand on open ground and show the home. **Materials, light and mist have not been checked for Positano, Chicago or Levittown.**

- **An old lane (Siena): yes, for shape.** Walls close on both sides, doors, galleries and jars in reach, a bend at the end. The best of the four.
- **A steep hillside town (Positano): not yet.** The lane itself is good, but on the uphill side the doors hang metres up behind tall plain blocks of steps (B2b). It is the first thing the eye meets.
- **A dense city block (Chicago): no.** The street is 10 m wide and mostly bare earth, and the few large footprints give long plain walls with little to look at close by. The map has nothing smaller to offer, so the street surface has to carry it.
- **An American suburb (Levittown): the houses hold, the ground between them does not.** A single house with its olive, gallery and jars reads well from across the lane. The rest is a flat, bare plain with separate boxes on it: nothing marks a yard, a path or a lane edge, and the wall closeness is 0.25 against 0.74-1.00 elsewhere.

### What a suburban lot needs (for `Dream.cs`)

The map gives a 6.5 m road, houses set back 8-10 m and 5-8 m apart, a tree or two a lot, and lots only for the large open pieces. So nothing here may be a building or a wall that could pass for one. In order of effect:

1. **Narrow what the eye reads as the lane.** Keep the mapped road where it is, but wear only a 2.5-3 m track into it and let growth and loose stone take the rest up to the edge.
2. **Fill the front lawns.** Thick bunched maquis, thyme and grass from the lane's edge to about 2 m from the house wall, densest along the line between two lots, so each house stands in its own ground.
3. **A worn path from the lane to each door**, curved, with a few flat stones. Doors come from `TownResult.Doors`; on set-back houses the door wall is a front with `Edge.DoorSide` or a large `StreetGap`.
4. **The gaps between houses**: low growth and tumbled field stones, below knee height, so the row reads as joined.
5. **The yard behind** (`Slice.HomeYard` for the player's own): a trodden patch, a kitchen plot, a fig or olive only where the map has a tree. Today it is empty sand.
6. **Drives and aisles** (`Tag` drive or aisle): grass tracks, not bare earth as wide as a road.
7. **Mist lying low in the open ground** between houses, which hides how far apart they are.

## Survey of 2026-12-21

### How to repeat it

```bash
dotnet test core/Tekton.Core.Tests
cd tools/world && node cli.mjs --at <lat>,<lng> --name <place> --out <a folder outside the repo>
dotnet run --project core/Tekton.Probe -c Release -- survey <world> --seed 1 --svg plot.svg --json out.jsonl
dotnet run --project core/Tekton.Probe -c Release -- house-sweep <world>    # House on every footprint, alone
dotnet run --project core/Tekton.Probe -c Release -- civic-sweep <world>    # Civic on every footprint, alone
dotnet run --project core/Tekton.Probe -c Release -- civic <out dir>        # each civic type alone, to OBJ
dotnet run --project core/Tekton.Probe -c Release -- hook <world> --out <dir>   # the slice with Civic hooked in
python3 core/Tekton.Probe/plot.py plot.svg plot.png                         # the plot as a picture (needs Pillow)
```

Worlds for other places are never committed: only the Old Town sample lives in the repo.

## The places

Six public places chosen to be as unlike each other as possible, plus the Old Town sample. Each world is 800 m square. Coordinates are well-known public landmarks.

| Place | Point | What it tests | Footprints | Roles (house / stoa / sanctuary / agora / asclepeion) | Relief |
|---|---|---|---|---|---|
| Old Town Alexandria (sample) | 38.8048, -77.0469 | terraces on a grid | 1332 | 1202 / 114 / 11 / 4 / 1 | 11 m |
| Siena, Piazza del Campo | 43.3188, 11.3317 | dense medieval old town, lanes 2-3 m wide | 714 | 390 / 266 / 30 / 20 / 8 | 77 m |
| Levittown NY | 40.7259, -73.5143 | suburb, detached houses, curving streets | 469 | 439 / 27 / 0 / 2 / 1 | 9 m |
| Positano | 40.6281, 14.4850 | hillside town, strong relief | 759 | 613 / 136 / 6 / 4 / 0 | 327 m |
| Castle Combe | 51.4930, -2.2290 | rural hamlet, few buildings | 82 | 76 / 5 / 1 / 0 / 0 | 63 m |
| Chicago Loop | 41.8819, -87.6278 | grid city centre, very large footprints | 348 | 123 / 203 / 4 / 14 / 4 | 7 m |
| Oia, Santorini | 36.4618, 25.3753 | cliff-edge village, small irregular footprints | 197 | 160 / 25 / 7 / 5 / 0 | 149 m |

### The slice in each place (seeds 1 and 7)

The picker is deterministic and does not use the seed, so both seeds build the same stretch of street.

| Place | Slice found | Street picked | Fronting (houses) | Buildings | Footprint area min / median / p90 / max (m2) | Over 400 m2 | Floors 1 / 2 | Triangles (seed 1, 7) | Build time |
|---|---|---|---|---|---|---|---|---|---|
| Old Town | yes | road, 6.5 m | 5 (5) | 33 | 17 / 80 / 148 / 1465 | 1 | 1 / 32 | 722 k, 725 k | 0.7 s |
| Siena | yes | road, 3.8 m | 5 (3) | 24 | 7 / 17 / 1098 / 1350 | 6 | 10 / 14 | 680 k, 688 k | 0.6 s |
| Levittown | yes, a poor one | main road, 10 m | 2 (1) | 7 | 68 / 174 / 572 / 572 | 2 | 4 / 3 | 530 k, 524 k | 0.5 s |
| Positano | yes | road, 6.5 m | 7 (6) | 68 | 13 / 101 / 227 / 572 | 2 | 3 / 65 | 1209 k, 1213 k | 1.0 s |
| Castle Combe | yes | road, 6.5 m | 7 (7) | 22 | 29 / 103 / 227 / 612 | 2 | 3 / 19 | 871 k, 875 k | 0.7 s |
| Chicago Loop | yes, a poor one | rear alley, 3.8 m | 5 (1) | 13 | 10 / 433 / 1590 / 1905 | 7 | 8 / 5 | 399 k, 393 k | 0.4 s |
| Oia | yes | road, 6.5 m | 3 (1) | 7 | 65 / 162 / 695 / 695 | 1 | 3 / 4 | 660 k, 651 k | 0.6 s |

Faults counted in each slice (seed 1; seed 7 differs by at most one or two):

| Place | Crash or exception | NaN | Wall outside its footprint (B1) | Walls beside no footprint | Door sill > 0.9 m above the lane (B2) | Wall base buried > 3 m | Street > 1 m inside a footprint (B7) | No front and no door (B8) | Citadel on the map (B4) |
|---|---|---|---|---|---|---|---|---|---|
| Old Town | 0 | 0 | 0 | 0 | 4 of 33 | 0 | 0 | 0 | no |
| Siena | 0 | 0 | 1 (0.9 m) | 51 vertices | 9 of 24 | 10 | 2 | 4 | no |
| Levittown | 0 | 0 | 1 (2.7 m; 5.3 m at seed 7) | 407 vertices | 0 | 0 | 1 | 1 | no |
| Positano | 0 | 0 | 7 (0.7 m) | 126 vertices | 55 of 68 | 51 | 9 | 6 | no |
| Castle Combe | 0 | 0 | 2 (0.5 m; 0 at seed 7) | 0 | 16 of 22 | 3 | 2 | 1 | no |
| Chicago Loop | 0 | 0 | 0 | 108 vertices (the citadel) | 0 | 0 | 3 | 1 | **yes** |
| Oia | 0 | 0 | 1 (0.6 m) | 0 | 6 of 7 | 5 | 3 | 1 | no |

### Every footprint of each place, built alone by `House` (seed 1)

| Place | Footprints (concave) | Exceptions | NaN | Wall > 0.35 m outside (worst) | Roof not covering once | Door sill > 0.9 m above the lane | No front and no door | Street > 1 m inside | Party edges (one-sided) |
|---|---|---|---|---|---|---|---|---|---|
| Old Town | 1332 (663) | 0 | 0 | 10 (8.5 m) | 2 | 290 | 49 | 12 | 1567 (87) |
| Siena | 714 (412) | 0 | 0 | 58 (10.5 m) | 6 | 345 | 219 | 266 | 2674 (109) |
| Levittown | 469 (114) | 0 | 0 | 1 (2.7 m) | 0 | 5 | 204 | 2 | 8 (2) |
| Positano | 759 (457) | 0 | 0 | 60 (4.8 m) | 15 | 536 | 149 | 98 | 1409 (91) |
| Castle Combe | 82 (54) | 0 | 0 | 3 (3.3 m) | 1 | 30 | 8 | 9 | 98 (5) |
| Chicago Loop | 348 (104) | 0 | 0 | 4 (11.8 m) | 1 | 21 | 31 | 90 | 876 (47) |
| Oia | 197 (94) | 0 | 0 | 6 (1.2 m) | 0 | 87 | 33 | 18 | 39 (1) |

Every wall found outside its footprint belongs to a concave footprint.

## What held

- **Same world and seed give the same bytes.** `slice.obj` was built twice in separate processes for all six places at seeds 1 and 7: 12 of 12 byte-identical (45-136 MB each). The test builds Old Town twice from two independent loads and compares bytes. Seeds 1 and 7 differ in every place.
- **The world tool repeats.** Siena rebuilt with `--offline` from its tile cache: every file identical.
- **No crash, no exception, no NaN anywhere**: 14 slices, and 3,901 footprints built one by one.
- **Every footprint in a slice gets a building**, and the seed never adds or removes one.
- **`Rng.For` is pinned** (hash and first draws); streams are independent by id, seed, purpose and slot. One house built alone is byte-identical to the same house built after others.
- **Plan invariants**: all rings counter-clockwise, ids unique, streets sorted, one edge per ring side, outward normals point outside, fronts name a street with a gap under 14 m, every party edge lies against a neighbour.
- **Flat terraces work as designed**: in the Old Town slice no wall is more than 0.23 m outside its footprint (the footing), eaves, steps and galleries stay within 1.9 m, and no wall stands where the map has none. (Across the whole of Old Town 10 concave footprints still fail, see B1.)
- **Triangle count and time are steady** across places and seeds (0.4-1.2 M triangles, 0.4-1.0 s for a 70 m slice).

## What broke: faults in priority order

B1-B5 each had a skipped test in `core/Tekton.Core.Tests/KnownBugs.cs`. As of 2026-12-22 the tests for B1, B2, B4 and B5 are active and pass; B3 is still skipped.

**B1. A concave footprint gets walls and a roof across its notch.** `House.cs`, `Split` and `ClipBand` (used by `Build` and `Far`). `ClipBand` clips the ring between two lines across the long axis with Sutherland-Hodgman, which is only right for convex rings. When a band holds two separate pieces of the footprint (the two arms of a U, an L cut the wrong way) the clipper joins them with edges along the cut lines. Those edges match no site edge, so they stay `Party`, and `Facade` builds a full wall on them and `RoofOf` roofs the notch. Input: ring `(0,0) (16,0) (16,30) (11,30) (11,6) (5,6) (5,30) (0,30)`: a wall 3.0 m outside the footprint. Real case: Levittown `b1tk5zos`, 516 m2, 8 corners: 2.7 m at seed 1, 5.3 m at seed 7 (the cut position is seeded, so the fault comes and goes with the seed). Worst seen 11.8 m (Chicago `b1xdtulh`). This is a building where the map has none. Fix: split only where each band is one piece (test by counting crossings of the cut line: more than two means do not cut there), or clip with a polygon clipper that returns separate rings and make one volume per ring; and never build a facade on a cut edge.

**B2. On a slope, doors hang above the lane and walls are buried.** `House.Build` (and `Far`): `floor0 = site.GroundHigh + 0.15` puts the whole building's floor at its highest corner, and `Steps` adds at most one extra step. A terrace on ground rising 15% away from the lane has sills 1.7 m above it; Positano has sills up to 11 m up and wall bases 17 m deep (`b1051z69`, 16.7 m of relief under one footprint). 55 of 68 buildings in the Positano slice, 16 of 22 in Castle Combe, and 290 of 1332 across flat Old Town (deep footprints on gentle slopes). Fix: take the floor of each volume from the ground at that volume's own front edge, step the volumes down the slope, and build a real flight of steps where the sill is still high.

**B3. The land beyond the map faces down.** `Landscape.Build`: all 26,280 `land` triangles are wound against their stored normals (clockwise seen from above). Blender shows both sides so the renders look right; Unity culls back faces, so the far land would vanish. Fix: swap two indices of each triangle in the `land` index loop. (`ground` and `sea` are right.)

**B4. The citadel can stand on the mapped town.** `Landscape` constructor: `CitadelAt` is 650-800 m from the slice centre, but the map is a square 400 m either side of the world origin, not of the slice. With the slice 30 m from the south edge (Chicago) the citadel's walls and houses (`Mat.Wall`) land at (-265, 233), on mapped ground beside real footprints. The same mismatch means `Landscape.Town = 450` blends real ground with invented land by distance from the slice, so a slice near the edge has flat clamped heights and no buildings on one side while real map on the other side is replaced. Fix: measure both from the map square (`World.Half`), and place the citadel beyond it.

**B5. The picker needs party walls.** `Slice.Evaluate` returns null unless two fronting buildings share a party wall. A street of detached houses is never picked (test: six houses 3 m apart give no slice). In Levittown the only candidate is a commercial strip on a 10 m main road with one house; in Chicago it picks a rear alley (the alley penalty of -2 is the only choice left). Fix: accept two or more fronting buildings without party walls at a lower score, and prefer streets whose fronting buildings are houses.

**B6. The picker takes slices at the map's edge.** `Slice.Pick` has no margin: Old Town's slice is 61 m from the edge, Siena's 42 m, Chicago's 30 m, with a build radius of 70 m, so part of the hero disc has no map. Fix: skip stretches whose centre is within `radius + 30` of `World.Half`.

**B7. Streets run through houses.** In Siena 266 of 714 footprints have a carriageway more than 1 m inside them; Positano 98, Chicago 90. The map's lanes are 2-3 m wide but the world gives `alley` 3.8 m and `road` 6.5 m, and covered passages under buildings are drawn as streets. `Town.Ground` then cuts the carriageway into the house and `FarStreets` lays a ribbon through it. Fix: in `Plan`, clamp each street's half-width to the nearest footprint along its length, and ignore the stretch of a street that lies inside a footprint.

**B8. Buildings with no street front get no door.** `House.FrontOpenings` runs only on `Front` edges, and `Plan.Site` calls an edge a front only within 14 m of a street, nearly square on. 204 of 469 Levittown houses (set back behind lawns and drives) and 219 of 714 in Siena (courts, back plots) have no front and so no door at all. Fix: when a site has no front, treat its longest free edge facing the nearest street or open ground as the door side.

**B9. Height from the map is used only as "one storey or two".** `floors = b.Height >= 5.0 && !b.Small && area < 400 ? 2 : 1`. Every footprint over 400 m2 becomes one single-storey box whatever its shape: the Loop's 55 m towers become 3 m sheds with flat roofs the size of a city block. `Civic.cs` (below) replaces this for all such footprints.

**B10. Degenerate triangles.** Each slice holds 8-50 thousand zero-area triangles: `leaf` (the poles of `Plants.Blob`, 12-48 k), `pottery` and `basket` (lathe profiles that start or end at radius 0), `stone`, and a few `roof` (collinear ears from `MeshBuilder.Earcut`). Harmless in a render, wasted on a phone. Fix: fan the poles instead of collapsing a ring of quads.

**B11. Triangle budget.** One 70 m slice is 0.4-1.2 M triangles: `wall` up to 629 k (0.5 m grid on every face), `grass` 90-243 k, `leaf` 95-381 k. Not a correctness fault, but it will not be smooth on a phone without levels of detail.

**B12. Party walls are one-sided in 4-8% of cases.** `Plan.Site` classifies each edge alone: a short wall against a long one is `Party` for the short edge, but the long edge is shared over less than half its length and stays `Side` or `Front`, so `House` renders and weathers a wall face that is really covered. Old Town 87 of 1567. The test bounds it at 12%.

Also seen, not counted as a fault: the batter leans every wall towards the centroid of its own footprint, so two houses of a terrace part by up to 0.3 m at the eaves; roofs cover 86-96% of their footprint for the same reason.

## Building types: `Civic.cs`

`unity/Packages/com.tekton.core/Runtime/Civic.cs` is new and is **not wired into `Town.cs`**. It builds everything that is not a plain house, chosen by the map's role for the footprint and by its size and shape. `Civic.Build(mb, plan, site, seed)` returns true if it built the footprint, false if `House` should.

| Design | Chosen when | What is built |
|---|---|---|
| stoa | role stoa, the largest inside rectangle at least 12 m long, 4-16 m deep and 2.2 times longer than deep | back wall, short end walls, a row of down-tapering timber posts (or square stone piers, 35%) on stone bases under one long beam, cross beams, a flat roof slab with a stone coping, a platform with one step, a bench. Over 7.5 m deep: a row of rooms behind, one door to each bay. The open side faces the street. |
| sanctuary | role sanctuary, 80 m2 or more | a court wall on the real outline with a gate and timber lintel on the street side, a shrine hall at the back whose porch has two columns between the wall ends, a paved apron, a stepped altar block on the shrine's axis, a bench. |
| agora | role agora, 60 m2 or more | the whole footprint paved and left open: a low bench-kerb on the outline with gaps at each street side, two to six post-and-awning stalls, a stepped platform. No wall and no roof. |
| asclepeion | role asclepeion, room for a court | rooms round a court behind a gateway, porticoes on three sides of the court, a round basin. |
| compound | any role, over 400 m2, the inside rectangle at least 11 m across | four wings of rooms round a paved court, each wing one or two storeys with its own eave, a gateway through the front wing with a room over it, doors and a portico on the court, small high windows to the street. A court over 22 by 18 m holds a hall with a two-column porch facing the gate. |
| row | over 400 m2 but too narrow for a court | two to seven abutting halls of uneven height along the length, each with its own door. |

How it keeps map truth: the design sits in the largest rectangle that fits inside the footprint (found on a grid, then each side pushed out to touch the outline), and footprint the rectangle does not reach is closed by a yard wall on the real outline, so the plan silhouette is still the map's. Sanctuaries and agoras use the real outline itself for their wall and kerb. The floor is level with the highest ground under the footprint so terrain never shows through a court, and walls go down past the lowest ground. `Civic.Far` is the same building with walls as single quads and posts as square shafts, drawing the same seed values.

Checked: `civic-sweep` ran `Civic.Make` on all 3,901 footprints of the seven places. It took 720 of them, including every one of the 573 over 400 m2; no exception, no NaN, no flipped or zero-area triangle, and no vertex more than 4 mm outside its footprint. Tests cover each type on rectangles, an L, a U and a skewed quad: inside the footprint, repeatable, varying with the seed, agora open, stoa open to the street, sanctuary walled right round, compound court open, court floor clear of sloping ground. Small grey renders (12 samples) of the type sheet, of four types close up, and of the Chicago and Siena slices with the hook were looked at once each: the types read as intended from 60 m, and the Loop changes from flat sheds to courts, colonnades and an open market. Not checked: street-level frames, the look pass, Unity.

### The hook

In `Town.BuildSlice`, first line inside `foreach (var b in slice.Around)`:

```csharp
if (Civic.Build(mb, plan, plan.Site(b), seed)) { res.Houses++; continue; }
```

To keep thresholds for flags and props, use `var cv = Civic.Make(mb, plan, plan.Site(b), seed); if (cv != null) { foreach (var d in cv.Doors) doors.Add((d.at, d.outward, d.width, b)); res.Houses++; continue; }`. For the far town, in the `House.Far` loop: `if (Civic.Far(mb, plan, plan.Site(b), seed)) continue;`.

Open points for whoever wires it in:
- On a slope the gate threshold is above the lane by the relief under the footprint, the same as B2. Civic adds no steps outside the footprint.
- Civic walls are plain: no batter and no lumps, because it does not use `House.Displace`. Run the same displacement field over them if they should match the houses.
- `roleOf` in `tools/world/src/uses.js` calls every large building a stoa (266 of 714 in Siena). Civic only builds a colonnade for long narrow ones and makes the rest compounds, so the role tally overstates stoas.
- The picker scores `Role == "house"`; with compounds in the street the slice may want a different score.

## Tests

On 2026-12-22 two full runs were cut short when the test host died on a machine short of memory. The longer one had 105 passed, 0 failed and 3 skipped by then, so a complete run is still to be done.

`core/Tekton.Core.Tests` (xunit, net8.0). Groups: determinism (bytes, picker, seeds, `Rng` pins), plan invariants, map truth on the Old Town slice (geometry for every footprint, walls within 0.35 m, parts within 2.3 m, roofs, no wall beside no footprint, an empty plot stays empty, mesh soundness, doors face the street), the picker (success, and null for no buildings, no street, an unknown id, a short street, trails, aisles and drives), civic types, and the five known faults.

The allowances the tests use: a wall may be 0.35 m outside its footprint (rubble footing 0.12 m, lumps 0.035 m, measured maximum 0.23 m); eaves, door steps and a gallery 2.3 m (measured maximum 1.9 m). If the look work changes footings, eaves or galleries, change `MapTruthTests.WallAllowance` and `PartsAllowance` with it.
