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
