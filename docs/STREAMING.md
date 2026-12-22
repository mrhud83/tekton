# Streaming: a whole neighbourhood, and a world that can change

Code: `Runtime/Stream.cs`, `Runtime/Simplify.cs`. Tests: `core/Tekton.Core.Tests/StreamTests.cs`.
Measure: `dotnet run -c Release --project core/Tekton.Probe -- stream <world dir | island> [--metres 200]`.

Numbers are marked **M** measured here, **P** published or **E** estimated. Measurements are one x86
desktop core shared with other jobs, so milliseconds are noisy and are not phone times.

A chunk is a pure function of **(world data, seed, change log, chunk key)**: no neighbour's mesh, no
build order, no thread, no clock. Any chunk can be built alone, and a change rebuilds only what it touches.

## Chunks and rings

Chunks are 32 m squares on a world grid. Ring is chosen by distance from viewer to chunk centre.

| ring | out to | ground cell | buildings | repeated things | budget (E) |
|---|---|---|---|---|---|
| hero | 40 m | 0.5 m | `House.Build` / `Civic.Make` in full | all grass clumps, stones, trees, rubble | 500k tris |
| near | 88 m | 1 m | the same without stones, clustered at 0.3 m | the first 40% of each list | 350k |
| middle | 184 m | 2 m | clustered at 1.4 m (`Simplify.Cluster`) | trees | 250k |
| far | 400 m | 4 m | `House.Far` / `Civic.Far`, clustered at 1 m | far trees | 200k |
| horizon | 800 m | 8 m | the far mass clustered at 2.5 m | none | 100k |

Whole-frame budget for an iPhone 13 class phone and up: **1.4M triangles, 150 draw calls, 60k
instances, 300 MB of mesh and texture** (all E, to be re-measured on a phone). iPhone 13: A15 chip,
4 GB of memory, 60 Hz screen, so 16.7 ms a frame (P, Apple's technical specifications, recalled and not
re-checked tonight). The memory iOS allows an app is not published; we plan for under half the device
(E). Mesh memory at 1.4M triangles is about 50 MB at 32 bytes a vertex and 32-bit indices (E).

Draw calls (E): one mesh per material per hero chunk; near chunks merged 2x2, middle, far and horizon
into 128 m and 256 m tiles per material after building; one instanced call per kind of repeated thing.

## No seams

- Ground height, normal and weights are functions of world position only, on power-of-two lattices,
  so two chunks sharing a point compute bit-identical values (tested with exact equality).
- Where two rings meet, both chunks stitch that edge to the **coarser** ring (`ChunkKey` carries the
  ring of each edge, set by `Needed`); the finer side's extra points lie on the coarser side's lines
  (tested to 1e-9 m). So a chunk's ground is rebuilt when a neighbour's ring changes.
- A building belongs wholly to the chunk that holds its centroid, so no wall is ever cut by an edge.

## No popping

- **Hysteresis**: a held chunk keeps its ring until the viewer is 8 m past the line (`RingFor`).
  Pacing on a line swaps nothing (tested). 8 m is a quarter chunk (E, to be tuned by eye).
- **Cross-fade** (engine side, not built): both levels are drawn for 0.5 s with a blue-noise dither,
  old out and new in. Instance lists are prefixes of each other between hero and near, so a swap only
  adds or removes clumps and never moves one; added clumps grow from zero scale.
- **Mist hides the far swap honestly**: visual range is 3.912 / extinction (P, Koschmieder). With a
  visual range of 400 m or less, contrast is under 2% at the far-to-horizon line and under 0.04% at
  800 m where the world ends. In clear weather only the dither covers it. Not checked against `mist.py`.

## Build time

Builds run on worker threads; the frame only uploads finished meshes, at most 2 ms a frame (E).

Measured, 200 m walk along the longest street in 2 m steps, one thread (M):

| world | peak tris | hero peak | worst chunk build | worst step | first load |
|---|---|---|---|---|---|
| island, no map | 206k | 49k | 55 ms | 85 ms | 0.2 s |
| old-town | 1.24M | 793k (over) | 594 ms (middle) | 1.1 s | 6.0 s |
| siena | 1.38M | 567k (over; middle 536k, over) | 763 ms (middle) | 1.2 s | 7.2 s |
| positano | 1.99M | 1.25M (over; near and middle over too) | 768 ms (middle) | 1.7 s | 5.8 s |

`Town.BuildSlice` is one 4.1M triangle mesh for a 70 m disc (task brief, not re-measured). Far and
horizon rings fit everywhere; ground and instances alone fit with room to spare.

**What this means.** The structure streams; the houses are still too heavy. At 1.4 m/s (E) a 2 m step
takes 1.4 s, and the worst step needed 1.1 to 1.7 s of desktop building; a phone core is slower (E, 2 to
3 times), so one worker falls behind in dense streets. Next: build one step ahead of what is shown, two
workers, a middle level from `House.Far`-like massing instead of clustering the full house, and a disk
cache of built chunks keyed by (seed, key, hash of the changes that touch it).

## Changes: everything can be broken, burnt, flooded, grown, healed or transmuted

`Change` = target id, kind, place, radius, strength 0..1, time (game ticks), author; `ChangeLog` saves as text.

- **Order**: a total order (time, kind, target, place, radius, strength, author), and every effect
  commutes (depths add, weights take the maximum, removed triangles are a union). Same time stamp, any
  arrival order, same world (tested).
- **Heal** cancels earlier changes inside its circle; the chunk returns bit for bit (tested).
- **Rebuilds**: `Touched(change)` is the chunks its circle reaches plus its target's owner; all other
  chunks stay bit-identical (tested).
- **Stable piece ids**: `b:<building>`, `b:<building>/w<edge>` (wall run on a footprint edge),
  `b:<building>/r<edge>` (roof bay nearest that edge), `t:<tree>`, `g:<ix>,<iz>` (4 m ground cell,
  used for growth). `Chunk.Pieces` gives each building piece's triangle range per material; the
  ground is one piece per chunk for now.
- **Built and tested**: Break on ground (crater with a thrown-up rim, weights to bare rock), Burn (ash
  in weight z), Heal, Break on a targeted wall run (cut to a ragged line, what fell lies there as
  `rubble` instances: 572 to 92 triangles and 160 stones, M). **Built, untested**: Break on buildings
  by circle, burnt or cratered ground losing its grass, Grow (denser clumps).
- **Not built**: Flood, Transmute, single trees, and rebuilding one piece without its chunk. Today a
  change rebuilds whole chunks on a worker (up to 0.6 s for a dense hero chunk, M), not within a frame.

**No map beneath**: `WorldStream.Island(seed, half)` streams a seeded noise dome with no map; any
`Func<V2,double>` can be the base height. Tested for seams, changes and budget.

## What other files need (not changed here)

1. **House.cs**: detail settings between full and `Far` (about 15k and 3k triangles a house) so hero
   and middle fit; skipped test S1 states it. A wall-top hook `Func<int, double, double> cut` (edge
   index, metres along, surviving height) so a broken wall is capped, not left open as now. The task
   named `House.Make`; this commit only has `House.Build`, which is what is called.
2. **Ground.cs**: a `GroundField` built from (plan, seed) alone, without `Slice` or `Landscape`, with
   `Height(p)` and `At(p)` pure in place; passed as the base height it brings track, ruts and verges to
   every chunk. Today chunks use raw terrain and a plain track weight. A fourth weight for char.
3. **Plants.cs, Props.cs, Scatter.cs**: tufts, rocks and boulders bake triangles; each should offer one
   unit mesh drawn from `Chunk.Instances` ("grass", "stone", "tree", "tree-far", "rubble"), and
   `Scatter.Build` a form keyed by ground cell, not by slice.
4. **Landscape.cs**: sea, coast and far range as a height function; `Needed` stops at the map's square.
5. **Plan.cs**: `Plan.Site` fills a dictionary on first use and is not thread safe; `WorldStream` fills
   it for every building up front (0.6 to 6 s, M). Make it lazy and locked.
6. **Hook**: none in `Town.cs`; the engine calls `Needed` as the viewer moves and `Build` on workers.
   The only edit to an existing file is the `stream` line in `Tekton.Probe/Program.cs`.

## Not verified

Nothing ran on a phone or in Unity and no frame was rendered: cross-fade, dither and the mist claim are
designs. Thread safety of `House.Build` and `Civic.Make` rests on one parallel build of 10 chunks.
