# Tekton: the brief

Rewritten 2026-12-22, after the direction settled. The first handoff (Layr, the Aegean city) is kept in
`docs/archive/BRIEF-layr-handoff.md`; its lessons still hold, its look does not. The owner's own words, in
order, are in `docs/DECISIONS.md`; where this page and that one differ, the newest entry there wins.

## What it is

A native iPhone game (Unity, URP). It takes the real map around the player's own home and makes it the
beginning of an epic: a humble, ancient farming and trading village on an old volcanic island, in the spirit
of A Wizard of Earthsea, with all names, places and designs our own. The player learns to feel and move real
forces (heat, water, wind, growth, weight), practises with a few neighbours, is tested when it matters, and
one day sails away from home into a whole world of islands.

"The point is to make my humble origins feel incredible both in realistic detail and as if I'm transported to
Earthsea myself."

## The look

- **Ultra real.** Real textured roofs, stone, timber, trees and fire. "Nothing should look like it was done
  by a computer." The old Market picture sets the bar for quality only, not the subject.
- **Vibes, mystery, magic in the air.** Fog that behaves like fog, light through it, a little smoke, majestic
  land beyond. The magic is felt and never shown. Nothing floats, sparkles or buzzes.
- **Humble and never repetitive.** Low, small, mended houses; no two alike within sight; lanes, not streets;
  worked land. No palaces. A quiet, half-ruined shrine here and there.
- **Volcanic island.** Dark basalt, sea stacks, black sand, green terraces, one worn cone on the skyline.
- **Few trees**, each a real one, placed where they frame something.
- **Weather and times of day** (`tools/lookdev/grade.py`): `hush` dawn fog, `lamplit` blue dusk, `charged`
  storm gold, `mist`, `clear`. Rain, night and storm are still to come.
- **One continuous zoom** from the doorstep to the hand-drawn chart. No separate map screen, none of the
  earlier user interface.

## How the world works

- The generator is plain C# (`unity/Packages/com.tekton.core`), the same everywhere from the same map data.
  Terrain and building outlines near home are true to the map. No building where the map has none.
- Everything can be destroyed and magically rebuilt: real pieces with stable ids, and a log of changes over a
  world that always builds the same (`docs/STREAMING.md`, `docs/FORCES.md`).
- A few houses have a calling (healer, teacher, baker, toolmaker...): what they give, what they need, what
  they teach (`docs/NEIGHBOURS.md`). Most are just homes.
- Proposals waiting for the owner: `docs/WORLD.md`, `docs/GAMES.md`, `docs/VOYAGE.md`, `docs/FORCES.md`.

## How we work

1. Judge by frames, never by tests alone. Fixed cameras: `home door out turn0-4 yard above coast island
   inland shore`. A separate reviewer looks at every important frame.
2. Finish one place first: the owner's home, its lane, and what is seen from it.
3. Blender finds the look; Unity must then match it on a phone, buttery smooth.
4. Privacy: the home scene lives in `private/` only. Old Town Alexandria is the public sample.

```
cd tools/world && node cli.mjs --at <lat>,<lng> --name home                 # private/home (never committed)
dotnet run -c Release --project core/Tekton.Cli -- slice private/home --home --list-trees --radius 45 --out private/home/slice
blender -b --python tools/lookdev/render.py -- private/home/slice private/frames/x --mode look --weather hush --cams home,out
```

## Where it stands (2026-12-22)

| Part | State |
|---|---|
| Generator, tests, any-town proof | Working. Full suite 2026-12-22: 135 passed, 0 failed, 4 skipped as known gaps |
| Home village look | Strong in fog from `home` and `out`. Weak: ivy like flat patches, flat dark panels beside the door, eave edge without straw, far row of houses still plain boxes |
| Island, volcano, sea stacks | Built and seen in small frames only |
| Hearth fire, fog light | Built; the fire stands on a real hearth (`House.HomeHearth`) in a sparse room |
| Hand-drawn chart | Second pass done; all names are placeholders |
| Ink finish | Built apart, not joined to the renderer, never tested in clear light |
| Unity | An early build that lags far behind the Blender look and draws about ten times too many triangles |
| Zoom to the chart, moving water, wind, destruction, any play | Not started |

Handover notes: trade signs still ignore `Callings.For`; piece ids for destruction are only planned
(`docs/HOUSES.md`); a small machine (16 GB) must use `--radius 14`, `TEKTON_TREE_REACH=45`, few tree models, and render
in two runs, first with `--passes-only`; at full size, render on the owner's Mac (they approve each command there).

## Next, in order

1. Close views at the home: thatch, wall, door, the room with the fire.
2. The Unity build catches up: scanned models, materials, fog, detail levels, frame rate on a real phone.
3. The continuous zoom, with the chart's home island taken from the true shore.
4. One playable thing: carry a coal from your hearth to a cold lamp through the wet village (`docs/GAMES.md`).
