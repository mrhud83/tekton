# Scatter: where stone and growth go

The owner's direction: plants, grass above all, must not look procedurally scattered. They should be
bunched in ways that make sense and stand where you would expect them. This note records what the
best placement systems do, which of their methods Tekton uses, and how to check the result.
Methods only were taken: no code, assets, names or layouts.

Code: `unity/Packages/com.tekton.core/Runtime/Growth.cs`, called from `Scatter.Build`.

## What the best systems do

1. **Density comes from causes, not from dice.** Horizon Zero Dawn keeps a stack of 2D world maps
   (roads, water, slope, objects, painted masks) and each asset's density is a small formula over
   them, grouped into "ecotopes" [1]. Far Cry 5 and Ghost Recon Wildlands derive terrain masks in
   Houdini (slope, curvature, occlusion, water flow, distance to roads) and place each species where
   its conditions hold [2][3][4]. Houdini's height-field tools make the same masks standard: mask by
   slope, by occlusion, by flow, and scatter debris where flow carries it [5].
2. **Density is turned into points by a fixed pattern with a threshold per point**, not by a random
   stream. Horizon dithers the density map against an ordered pattern, so a point exists or not from
   local data alone. That makes placement deterministic and "locally stable": editing or streaming
   one area never moves plants elsewhere [1].
3. **Large things go first; small things fill in and avoid them.** Horizon places layer by layer
   with each layer reading what the earlier ones left [1]. Unreal's procedural foliage gives each
   type a collision and shade radius and a priority; its PCG graph has "self pruning" that removes
   overlaps large to small [6][7].
4. **Plants compete and clump.** Deussen and others simulate seeding, growth and self-thinning:
   where two plants' neighbourhoods overlap the weaker one dies, and offspring land near parents,
   so species form patches with dense cores [8]. Unreal's foliage tool is a simplified version of
   the same idea: seeds spread a set distance from a parent for a number of steps [6].
5. **No two plants interpenetrate, yet nothing sits on a grid.** Poisson-disc (blue-noise) sampling
   gives a minimum distance between points [9]; variable-radius forms let the distance follow a
   size or density function [10].
6. **Clumping has a name in statistics.** A Neyman-Scott process draws parent points, then offspring
   around each: Gaussian round the parent (Thomas) or uniform in a disc (Matern) [11]. It is the
   standard model for plant patches, and it is the opposite of a uniform sprinkle.
7. **Edges collect things.** Rain, wind and feet move seed, soil and stone until something stops
   them: the foot of a wall, the uphill side of a rock, an inside corner, the lip of a track. The
   studio pipelines express this with distance-to-object and occlusion masks [1][2][5].

## What Tekton adopts

| Method | In Tekton | Why |
|---|---|---|
| Density from causes [1][2][5] | `Growth.At(p)` reads the plan at a point: distance beyond every street's worn track (3.6 m wide at most), the corridor from each door to the track, shelter and shade at wall feet (the sun's plan direction as in `Town.cs`), inside corners and slots between buildings, hollows and slope of the height field, lots, tree crowns, standing rocks and heavy props. Each kind has its own formula over these. | Growth stands where there is a reason for it. Nothing is placed because a random number said so. |
| Long bare and thick stretches | Two octaves of value noise (11 m and 4.5 m) gate the open verge; a 5 m noise breaks wall-foot growth and stone into runs. | A whole stretch of lane is bare, another is overgrown. Even cover reads as generated. |
| Size hierarchy, large to small [1][6][7] | Order: rocks, rubble, stones, shrubs, tall grass, grass. Each layer reads the ones before: scree is graded by distance from rocks, grass hugs rocks and shrubs and keeps off their footprints. | Big things explain where small things lie. |
| Clustered process inside the field [8][11] | Grass and tall grass: drift parents are drawn with a chance that rises with habitat; each drift is an ellipse lying along the wall or track edge (downhill on open slopes), dense at the core and thinning to nothing. Small drifts seed from the skirts of large ones. Stone: "spill" parents at verge edges and wall feet. | Patches with cores and ragged skirts, drawn out the way water and feet draw them. |
| Thresholded fixed pattern [1] | A world-anchored jittered lattice (0.2 m for grass and stone). The point in each cell, its threshold, size, turn and variant come from a hash of the cell and the seed. A point exists when its threshold is under the density there. | Deterministic and local: the world streams in 32 m cells, and a cell must come out the same whoever asks. |
| Minimum distance, variable radius [7][9][10] | After thresholding, a plant is removed when a larger one stands within their two footprint radii (footprint grows with scale). The test looks only at neighbours, so it is local too. | No interpenetration; the largest plants keep the core of a drift. |
| Group, never a row | At most one rock group per 12 m cell, on the best of ten sites tried; a lead boulder and up to three smaller ones each about 137 degrees further round it. | Three stones in a line look placed by hand or by a loop. |
| Tall grass kept rare | The tall-grass scan is waist-high wheat. It is placed small (scale 0.4-0.6) and only in dead corners and untrodden lots, never before a facade, near a door or in a keep-out. | At full size in the street it hides the houses. |
| Shrinking, not thinning | Where the ground is poor a drift's edge pulls in. Low density is cut to zero instead of being drawn as isolated tufts. | A thin even scatter of single plants is exactly the look to avoid. |

Not adopted: a growth simulation over time [8] (the clustered process gives the same patches in one
pass and stays local); Wang tiles (the hash lattice already streams without seams); painted masks
(there is no artist in the loop; the map is the mask).

## Hard rules (checked)

- Nothing on a worn track, inside a footprint, or in a doorway.
- Same seed, same result; another seed, another result.
- Local: the same ground placed as part of a stretch 8 m further along comes out identical.
- Budget at density 1 for the 36 m stretch plus 30 m each end, 14 m each side: 1,500-4,000 grass,
  300-600 stones. `Scatter.Build(..., density: x)` scales it; the lattice gets finer, drifts do not move.

```bash
dotnet run --project core/Tekton.Cli -- scatter samples/old-town --plot plan.json --check-scatter
python3 tools/scatter/plot.py plan.json plan.png            # the whole placed region
python3 tools/scatter/plot.py plan.json zoom.png --ppm 26 --pad 4 --half 15
```

Old Town at seed 1: `docs/scatter/old-town.png` and `old-town-zoom.png`. The plot is the judge: growth in a lane, or sprinkles? The statistics it prints are a second opinion
(nearest-neighbour distance against a uniform scatter of the same count; share of plants within
0.6 m of a wall or rock against the share of open ground that lies there).

## Known limits

- Footprint radii at scale 1 are estimates (`RGrass` and the rest at the top of `Growth.cs`); set
  them from the real scans.
- The height grid is 8 m, so hollows and slope are coarse. A finer grid would let stone follow gullies.
- `Scatter.Drifts(...)` returns the drift ellipses so grass built as mesh can stand in the same patches.
- `Town.cs` places an olive, a stall and its own mesh grass and loose stones that this code cannot
  see. `Scatter.Build` takes `keepOut` circles for them.
- About 2 s for one stretch on a laptop core. Fine for baking; a phone would evaluate per streamed cell.

## Sources

1. Jaap van Muijden, "GPU-Based Run-Time Procedural Placement in Horizon Zero Dawn", GDC 2017.
   https://www.guerrilla-games.com/read/gpu-based-procedural-placement-in-horizon-zero-dawn
   (slides: https://www.guerrilla-games.com/media/News/Files/GDC2017_VanMuijden_GPUBasedProceduralPlacementInHorizonZeroDawn.pdf)
2. Etienne Carrier, "Procedural World Generation of Far Cry 5", GDC 2018.
   https://gdcvault.com/play/1025557/Procedural-World-Generation-of-Far and https://www.sidefx.com/learn/talks/procedural-world-generation-far-cry-5/
3. Guillaume Werle and Benoit Martinez, "Ghost Recon Wildlands: Terrain Tools and Technology", GDC 2017.
   https://gdcvault.com/play/1024029/
4. 80 Level, "Procedural Technology in Ghost Recon Wildlands". https://80.lv/articles/procedural-technology-in-ghost-recon-wildlands/
5. SideFX Houdini documentation, height-field nodes (Mask by Feature, Flow Field, Scatter). https://www.sidefx.com/docs/houdini/
6. Epic Games, "Procedural Foliage Tool in Unreal Engine" and the Open World Tools property reference.
   https://dev.epicgames.com/documentation/en-us/unreal-engine/procedural-foliage-tool-in-unreal-engine and
   https://dev.epicgames.com/documentation/en-us/unreal-engine/open-world-tools-property-reference-in-unreal-engine
7. Epic Games, "Procedural Content Generation Framework Node Reference" (Density Filter, Self Pruning).
   https://dev.epicgames.com/documentation/en-us/unreal-engine/procedural-content-generation-framework-node-reference-in-unreal-engine
8. Deussen, Hanrahan, Lintermann, Mech, Pharr, Prusinkiewicz, "Realistic Modeling and Rendering of Plant Ecosystems", SIGGRAPH 1998.
   https://www.algorithmicbotany.org/papers/ecosys.sig98.html
9. Robert Bridson, "Fast Poisson Disk Sampling in Arbitrary Dimensions", SIGGRAPH 2007 sketches.
   https://www.cs.ubc.ca/~rbridson/docs/bridson-siggraph07-poissondisk.pdf
10. Dwork, Baron, Johnson, O'Connor, Pauly, Larson, "Fast Variable Density Poisson-Disc Sample Generation with Directional Variation". https://arxiv.org/pdf/2004.06789
11. Wolfram Language reference, `NeymanScottPointProcess` and `ThomasPointProcess` (definitions of the parent-offspring cluster processes).
    https://reference.wolfram.com/language/ref/NeymanScottPointProcess.html and https://reference.wolfram.com/language/ref/ThomasPointProcess.html

Sources 2, 3 and 5 were read as session pages and summaries, not the full recordings: the masks named
for them (slope, occlusion, flow, distance to roads) are those tools' standard terms, not a claim
about one slide.
