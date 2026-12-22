# The land beyond the map

`Landscape.cs` builds everything past the mapped town: hills, a crag with a citadel, the sea, islands and a far coast. It is fiction, and it obeys one rule above all: **it starts beyond the mapped extent and never touches the map.** No building, no wall and no change of ground height falls on mapped ground.

## Where the map ends
The mapped extent is measured, not assumed. `MeasureRim` walks 720 bearings from the slice's centre and keeps, for each one, the furthest of:
- the edge of the world square (`world.half`);
- any building corner, street point, lot corner or tree within 1.5° of that bearing.

It adds 15 m, and never returns less than the slice's own ground disc plus 30 m. `Rim(direction)` is that distance. Every height in `Height(p)` is the real height field until `Rim`, then blends to the generated land over the next 140 m. The citadel's platform and cliff are placed only where all of their outline is at least 25 m past `Rim`; if the map reaches further, the crag moves further out along the same bearing.

`Landscape.Town` (450 m) is only the radius to which `Town.cs` draws simplified houses. It no longer decides where the fiction starts.

Check: run the CLI with `TEKTON_LAND_DEBUG=1`. It prints `mapped points with reshaped ground: 0 of N` (every building corner and street point is tested), the citadel's bearing, height and distance, and the roofline by bearing. On the Old Town sample the count is 0 of 9561 for seeds 1 and 2. No second world is in this repo, so other cities have not been run here.

## Layout: from the street's axis, the open side and the seed
Bearings are measured at the street camera's position (the near end of the stretch, eye height 1.62 m), from straight ahead, positive toward the open side (the side away from the fronting row).

| Element | Rule |
|---|---|
| Citadel bearing | The middle of the widest gap in the town's roofline between −10° and +30°, plus 1°. A gap is a run of bearings where no mapped building stands higher than 2° above eye level: the street's own vista, or a break between houses. With no gap 6° wide: the bearing near +14° with the lowest roofline. |
| Citadel distance | 600–680 m from the eye (seed), or further until the crag clears `Rim`. At that range the 270 m platform fills about a fifth of the 50° street frame. |
| Citadel height | The platform stands where the foot of its walls is 1.2° above the highest roof within ±9° of its bearing, at least 7° and at most 13° above eye level, and 70–175 m above the street. |
| Crag orientation | The long face is turned 38° from square-on toward the sun's side, so the street sees it three-quarter and lit. |
| Gate and ramp | On the landward flank, where the cliff is lowered to a saddle. |
| Hills | From the citadel's bearing round the open side and behind; mountains from 1.3 km inland. |
| Sea | Level 0.8 m below the lowest height in the map, and at least 3 m below the street. Open water from 5–11° to the built side of the citadel round to 95–125° on the built side; a bay between the town's edge and the crag. Three islands and a far coast at 6–9 km. |

### What the street camera can and cannot see
- **Citadel:** always above the roofs by construction, as long as nothing nearer than the mapped buildings stands in the way. The generator does not know about the foreground olive that `Town.cs` plants on the open side; on the sample it hides the right half of the crag. Hook: pass foreground occluders to `Landscape`, or keep the olive out of the gap.
- **Sea:** from eye height on flat ground the sea is hidden. A ray that clears level ground 150 m away has dropped too little to reach water nearer than about 1 km, and the vista is closed by the crag. On the Old Town sample the street frame shows no water. The sea and the far coast show from the roof, 60 m and coast cameras. A street that runs downhill to the map's edge would show it; nothing in the generator can make a level street show it without lifting the camera or reshaping mapped ground.

## Terrain
- **Mesh:** rings round the slice centre, 600 segments, 5.5 m apart at the map's nearest edge and growing 3.2% with distance, out to 12.5 km. The crag has its own mesh in rings round the platform, about 1 m across the cliff. The sea is one sheet to 60 km.
- **Forms:** ridged noise in five octaves, each weighted by the one before, so detail gathers on crests. Old field terraces in patches on the lower slopes. The cliff has buttresses, gullies and ledges along its beds.
- **Scrub:** bush geometry in clumps within 420 m of the map's edge (18 triangles a lump, five to eight lumps a bush within 320 m of the street camera), low five-sided mounds to 1 km past the edge, then the material's own mottling. Beyond 900 m from the slice the density falls with the square of distance, so a large map does not multiply the count.
- **Boulders:** squared blocks, most on steep ground and under the crag.
- **Weights** on the `land` mesh (one material): x rock, y bush, z tone.

Cost on the sample: about 1.2 million triangles for land, scrub, boulders and citadel (the whole slice is 1.9 million). This is look-development geometry; Unity needs LOD bands and instanced scrub.

## The island (supersedes the far coast and mountains described above)
The player's land is an island in an archipelago of our own design. Nothing here is taken from any book, film or game: no names, places, maps or signs.
- **Shore on every side.** Close under the town where the street looks out (the sea corridor, `corr0..corr1`, kept clear of scrub and boulders; the crag stands 17 degrees to its open side). Behind the town the island runs 10 to 17 km: headlands, coves, low cliffs or long beaches by the seed.
- **Inland** (`Inland()`): foothills, a lake in a hollow (a water sheet at `lakeH`), the valley of its stream down to a drowned inlet, and a range 900 to 1,600 m high about 8 km off, with ridges and gullies. Woods lie in belts on the middle slopes (the `bush` weight), bare rock above 800 to 1,100 m. No snow. Nothing built.
- `Landscape.HeightAt(V2)` gives the island's height anywhere: the real map inside the mapped extent, our land beyond. The real heights still blend out over 140 m, not 1 to 2 km.
- The stream itself is not modelled (the far rings are 50 to 400 m across; a 10 m channel cannot show). There is no erosion pass: gullies are ridged noise.
- Rings grow 3.6% per ring to 20 km; quads wholly under deep water are dropped. `land` on the sample: about 875,000 triangles in all (terrain, crag, scrub, isles, ruins).

## The isles (`Archipelago.cs`)
Sea stacks, terraced hills, skerries, domes and one high peak far out, in bands at 0.3, 0.8, 1.5, 3 and 6 km, only where there is open water. Stacks are sheer on one side only, with a talus skirt on the lee, leaning beds and a notched crown; some have a sea arch. Nearer isles carry low scrub on their ledges.

## The cove
`FindHarbour()` puts a small cove where the sea corridor meets the shore: a hooked mole of rough blocks, three net sheds with drying racks, four beached and three moored boats. `Landscape.Boats` is the public list (`Kind` "boat", `At`, `Yaw` radians from east toward north, `Scale` 1 = 6.4 m); `Landscape.FallbackBoats` (static, default true) builds a plain lofted hull at each place and should be turned off when scans are placed.

## Quiet places (`Landscape.Magic`, a public list of kind and position)
`stone-ring` (on a headland, on an isle, and on the crag's brow), `tower` (a lone broken tower on an isle), `stair` (cut down an isle to the water), `drowned-stair` (a stair into the sea beside the cove and two rows of stubby columns walking out until the water covers them), `light` (a far isle's top: a position only, nothing is built or lit). Nothing hovers or glows.

## On the crag
Not a town and not a fortress: what is left of something very old. A broken ring of rough wall in pieces (most down to a few courses, two thirds gone, fallen stones where it was), one leaning tower stump on the corner the town sees, standing stones on the brow, a few stubby columns, seven wind-bent trees (trunk and crown swept along the seed's wind), a worn stair slanting up the landward face, scrub in drifts on the ledges. The platform dips and is hummocked; the cliff is sheer on some bearings and broken slope on others.
(`Gate`, `Platform`, `GreatHall`, `Stoa`, `Hall` remain in the file unused.)

## Hooks for the integrator
- `Landscape.Rim(V2 direction)`, `CitadelAt`, `CitadelTop`, `CitadelBearing`, `Eye`, `EyeY` are public.
- `Landscape` repeats two of `Town.cs`'s numbers: the camera's place (2 m before the stretch, 1.62 m eye) and the sun at −55° from the street's heading. If either changes in `Town.cs`, change it here.
- `Town.cs` still draws far houses and streets to a fixed 450 m; it should stop at `Rim` too (it only draws what the map holds, so nothing is misplaced, but the constant is misleading).
- `Town` does not yet pass `Landscape.Boats` or `Landscape.Magic` on (to `frames.json`/instances): that is the hook for the scan loader and for any light or mist placed at the quiet places.

## The island is a volcano (round two; supersedes the range, the lake and the pale limestone above)
The owner: "We are on a kind of volcanic magical island"; "an ancient humble town, down to earth. Farming, trading". The volcano is long quiet but not dead, and it decides the geology everywhere. No lava, no glow, no eruption. All of it is our own design.

- **The cone** (`SetInland`, `Inland`): one great worn cone 6.0 to 6.6 km behind the town is the back of the whole island, 3,300 to 3,700 m high before erosion (raised 2026-12-22: "a huge mountain in the background") and 5.0 to 5.6 km in radius. The near hills lie low on its bearing (`vale` in `Height`), so from the home it was tuned on it stands about 13 degrees clear of them; the `out` camera faces it (`TownResult.Peak`), and in weather `morning` a torn belt of cloud lies on its shoulders (`mist.collar`). Its slopes are concave (an exponential profile): gentle at the foot, steepening to the rim. The rim is notched all the way round and fallen away on one side (`breach`); inside it the caldera drops 190 to 280 m to a floor with a crater lake (a water sheet at `lakeH`). Two side cones with their own small craters stand on the flanks. The older ridged hills are buried under the cone's flows inside its footprint. `Landscape.Vent` and a `Magic` entry of kind `steam` give the place on the caldera floor where one thin thread of steam may be drawn; nothing is built or lit there.
- **Erosion** (`LandErosion.cs`): the analytic land is sampled once on a 640 x 640 grid (39 m) over the whole island. Every hollow is given a way out (the sea floods up in order of height and a gorge is cut wherever a cell lies below the cell the water reached it from), then 26 rounds of stream-power cutting, solved implicitly lowest cell first, each followed by slumping of slopes too steep to stand. A cell that gathers no water but its own is all but spared, so crests keep their height. Rock hardness varies across the island, so no two valleys are cut alike. The difference is kept and `Height()` adds it, faded in from 220 to 760 m beyond the mapped extent and kept off the crag, so no mapped point moves (`mapped points with reshaped ground: 0 of 9561` still holds). About 1.8 s on the sample, cached in the process by seed and place. `TEKTON_LAND_PGM=<file>` writes a shaded picture of the result for checking by eye.
- **The inland mesh** is the erosion grid itself from 1.25 km past the mapped extent (`BuildGrid`), each cell split along the diagonal that lies in the fold of the ground, so ridges and gullies stay sharp. The ring mesh stops where the grid begins and the grid's inner edge laps 3 m under it.
- **Rivers** (`Landscape.Rivers`): the five largest streams that reach the sea, traced up to their springs on the eroded grid. Each bed never rises downstream and has a level floor one cell to each side; the water is a ribbon in the `sea` material, 3.5 m wide at the spring to 26 m at the mouth, with pools and narrows.
- **The coast**: far from the town the island's two long shores wander (capes and bights), the far coast has bays at three scales, and beside the street's view of the water low rocky points run out with coves between. The island is about 20 km long.
- **Real heights carry outward**: the height of the real ground at the map's edge is the base of our land and settles to the street's level over 1.5 km (it was 140 m). Mapped points are unchanged.
- **Sea stacks** (`LandStacks.cs`) are no longer height fields. Each keeps the outline its height field gave it but is built level by level round its summit: beds of uneven thickness, hard ones proud and soft ones weathered back, joints that lean and run a band or two, scars where a slab has fallen with rubble at the foot, turf on ledges, a crown broken into teeth. Bed thickness, dip, jointing and lean are drawn per stack, so no two are alike. A family of four small stacks and a reef stand close in beside the cove, and up to five more (`ShoreStacks`) stand in the shallows 60 to 200 m off its beach. A torn collar of foam lies at each near stack's waterline, wider to windward; there is no other foam.
- **Rock is basalt** (`look.py`, `land`): two dark cliff scans traded in broad patches, beds of red-brown ash between flows, columnar jointing (a Voronoi pattern drawn out down the fall line, leaning a few degrees, in tiers that stop at the ash beds, only on steep faces), pale streaks of guano and salt and dark runs of water from the generator's weight, lichen in patches, turf wherever the surface faces the sky.
- **Rich soil** (`Weight`): very green lower slopes; worked land in patches wherever the slope is gentle (in the material: a dark wall every 3.4 m of height following the contours, irregular plots on level ground, each strip its own crop); woods in the gullies the erosion cut and on shaded slopes; bare ash and rock above about 700 m; black sand on the beaches. No buildings.
- **Weights on `land`**: x rock. y on the ground itself: 0 to 0.12 green, 0.14 to 0.2 worked land, 0.25 to 0.45 woodland (bush geometry carries 1). z on rock: streaking, pale above 0.5 and dark below; z on open ground above 0.6: black sand and ash.
- **The sea** (`look.py`, `sea`): darker body, no small chop (that was the flakes), two crossing swells as relief only (70 m and 31 m crest to crest), mirror by Fresnel up to 0.55. Weight x on the `sea` mesh is foam.
- **Haze**: `land` and `sea` use their own aerial lengths (12 km and 9 km) so the far capes of a 20 km island still show.
- **The far mapped town** (`LandFields.cs`): a 4 m grid holds the distance from every mapped building and street. Open ground beyond the detailed slice is green, and worked plots where there is 7 m and more of room; copses (thickets with up to 110 trees among them) stand only where the map leaves 6.5 m clear, thick in some quarters and absent from others. No walls are built as geometry yet: field walls are drawn by the material.
- **Winding**: `FixWinding` turns every `land` triangle to agree with its vertex normals at the end of `Build` (rings, isles, half the scrub and the standing stones were wound the other way). `LandWindingTests` guards it. `KnownBugs` B3 asks for "no triangle faces down", which bush undersides and arches rightly do, so it stays skipped.
- **Cameras** (`Landscape.Cameras()`, added by one line in `Town.cs`): `island` (620 m up and 3.6 km out over the sea beyond the town: from 3 km up the volcano lay flat under the haze, from here it stands against the sky with the mist below it), `inland` (eye height on the first rise past the town from which the volcano is in sight; kept clear of scrub), `shore` (at the water's edge beside the cove, looking out between the two nearest stacks), and a new `coast` (48 m up above the last roofs, the sea beyond them).

- **The shore for the chart**: `Landscape.ShoreOutline(200)` is the island's shore as a closed polyline in plan metres (the outermost land on each bearing from the island's middle). With `TEKTON_SHORE_OUT=<file>` set, the generator writes it and the isles in the form `tools/chart/chart.py --home-outline` reads (x east, y south).

### Not done
- Mist does not lie in the inland valleys: `mist.py` measures height from the street, not from the ground. It needs `Landscape.HeightAt`.
- The steam is a position only. Lava-tube caves, the warm cove and orchards are not built.
- From eye height in the town the sea cannot show on level ground (see "What the street camera can and cannot see"); the near stacks are tall enough to stand above the roofs in some views.

## The village in the land (2026-12-22)
- **No square edge.** The map ends in a square; the ground no longer does. `Soft` rounds the mapped outline outward, the
  village's own gentle ground runs a wandering 0 to 460 m past it, and `Beyond` mirrors and softens the real heights
  outward, so no edge value is dragged into streaks. Nothing inside the mapped extent moves. The near shore wanders with it.
- **At the mountain's foot.** From the village's edge the ground climbs slowly on the volcano's bearing (`way` in `Height`).
- **No grid in the hills.** Water picks between near-equal ways differently in each cell and round (`Route`), the result is
  read smoothly and a little astray (`Eroded`), and mesh nodes stand off their places (`Jog`).
- **The great isles** (`GreatIsles`): beside the lone peak, up to six far isles of different make: a long range, twin peaks, a
  drowned crater, a land tipped on edge, spires, a tableland. The seed sets which stand where and how high (170 to 1,500 m).

## The way up, and full detail wherever you stand

- `LandAscent.cs`. `Ascent` is a walked way from the village's edge to a ledge 400 m or more up, found by cost on foot, so it winds on steep ground; small cairns mark it at unequal distances. `Lookout` is the ledge: the ground falls away and the whole village lies open below. Camera `lookout`. Both seeds tested find one.
- `WildHeight` is the ground as feet find it: smooth turf and ash, with bedrock breaking out in ledges. It depends on place alone, so `WorldStream` can build any chunk of the mountain at the hero ring's 0.5 m cells (tested at ten places on the climb). In the look frames `BuildStand` does the same about one point; `TEKTON_STAND=rim` or a share of the climb (0 to 1) moves it (camera `stand`).
- Arriving far from home may show the loading smoke; walking there from the village streams.
- The crater's floor lies below its lowest saddle, and `FillCrater` sets the lake after erosion, so it can't hang in the air.
- Not built: rock faces and plants of the high ground at the phone's budget, and the mage.

## The old temple

`tools/lookdev/ruin.py` is a look study, not yet placed on the island: a court among standing basalt columns, paved with their broken ends, a still pool, and a stair into the hill. No carving, no writing. Its stair (`--cam below`) is unfinished.
