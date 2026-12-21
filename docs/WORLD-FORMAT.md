# World description (format `tekton-world`, v1)

Made by `tools/world` from a latitude and longitude. One folder per place:

```
world.json        manifest: origin, half size, chunk size, height grid info, role tally, large regions, chunk index
height.json       ground heights: { n, step, min, q, d }  height(i, j) = min + d[j * n + i] * q, x = -half + i * step
chunks/<i>_<j>.json   everything whose centre lies in that chunk (default 100 m square)
```

Coordinates are metres from the origin, **x east, y north**. Unity reads them as `(x, height, y)`. Chunk `i_j` covers `[-half + i*chunk, -half + j*chunk]` to the next corner (`box`). The same cached map bytes always give byte-identical files.

## Chunk contents (lists are omitted when empty)

| Key | Item | Notes |
|---|---|---|
| `buildings` | `{ id, ring, h, tone, role, row?, small?, use?, useAt?, name? }` | `ring` open polygon, `h` eave height in m. `id` is stable across rebuilds (hash of the centre): player edits key on it. `row` groups touching footprints (a terrace). `role`: house, stoa, agora, sanctuary, asclepeion |
| `roofs` | `{ c, u, a, b, h, rise, tone, row? }` | a pitched roof fitted to a house or a row: centre, long axis, half length, half width, eave, rise |
| `streets` | `{ id, kind, w, line, tag?, name? }` | cut at chunk edges; pieces of one street share `id`, which is stable across rebuilds (from its two ends and kind). `kind` main / road / trail; `tag` what the map says (alley, steps, foot, aisle, drive...; `:u` unpaved) |
| `water`, `pools` | `{ rings }` | first ring outer, then holes |
| `waterLines` | `{ w, line }` | streams and rivers |
| `green` | `{ k, rings }` | wood, lawn, pitch, play |
| `lots` | `{ k, ring }` | open ground re-read for the old world: pasture (car parks), green (pitches, schoolyards), yard (service yards), meadow (big lawns) |
| `trees` | `[x, y, size, kind, id]` | kind 0 woodland, 1 garden or verge; `id` stable (from the position) |

Shapes bigger than a chunk (a river, a big park) go once into the manifest's `regions`, with `kind` naming the list they belong to.

No building is ever made where the map has none: `buildings` are the map's own footprints.
