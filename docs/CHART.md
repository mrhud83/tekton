# The Great Chart

The owner asked for "an even larger map ... the fantastical map". This is it: a hand-inked chart of the
whole archipelago, in which the player's real neighbourhood is one small island marked by a single ink
ring. We take the wonder, the scale and the craft of such maps and nothing else: every coastline, name,
letter and symbol is generated here and is our own.

![sample](chart/sample.png)

## Run

    python3 tools/chart/chart.py samples/old-town --seed old-town --out out/chart

Needs Python with numpy and Pillow. Writes a 2400 x 1560 PNG and an SVG. The same seed and sample always
give the same chart (checked: two runs, identical PNG). `--scale 0.75` shrinks the PNG; `--no-svg` skips the SVG.

## How it works (`tools/chart/`)

- **Lands** (`build_field`): a height field on a 2 px grid. Islands are stretched bumps laid along
  tectonic arcs and in clusters, with skerries beside them and three greater lands running off the edge.
  Noise at three sizes roughens the shores, and thin ridged noise cuts drowned valleys into them.
  Marching squares (`contours`) turns the field into coastlines and into the water lines beside them.
- **Home island** (`home_outline`): the sample's buildings and streets are painted, blurred and bent by
  noise; the outline of where they stand thickest becomes the island's shore. No names or features of
  the real place are drawn, only that shape. One ink ring goes round it, drawn once and not quite closed.
- **The pen** (`pen`): every mark is one stroke through this function. The line wanders a little, swells
  and tapers, and is widest across the angle the reed is held at. Nothing is drawn with a stroke of
  fixed width, and nothing comes from a font or a stamped symbol: each peak, tree and letter is redrawn.
- **Regions**: each arc or cluster has a character that sets what grows there: high ranges inked peak by
  peak along ridges, wind-bent woods (all leaning one way), bare hatched cinder isles with hachured
  cliffs, low shoals with reefs and dotted sandbanks, and a mist reach where the ink is left unfinished.
- **Things to sail to**: ruins, standing stones, one dragon's-perch crag, one drowned place, currents
  (streamlines of a flow that bends round the land, so they sometimes close into whirls).
- **Where the chart stops**: east and far south-west the ink thins to touches, then to bare skin.
- **Lettering** (`letters.py`): our own single-stroke capitals on a 4 x 6 grid, slanted, jittered and
  written with the same pen. No font, no runes.
- **Names** (`names.py`): a small invented language with a Greek-island sound. A name is a describing
  root plus a thing root (`dyr` + `thes` = Dyrthes, "the Unanswered Mists"); the meaning is read off the
  roots. A ban list throws back real islands and names from known invented worlds.
- **A later hand** (`navigator`): rust ink for an island crossed out ("not here"), a name struck out and
  rewritten, a shore redrawn, soundings, notes, and the track sailed from home to "here I turned back".
- **The skin** (`paper`): vellum tone, mottling, browned edges, folds, foxing, tide-marked water stains
  and a faded sea-blue wash pooled along the coasts. Ink is multiplied on and worn unevenly.
- **The wind mark**: eight reeds bound at a knot, the tallest with a seed head pointing to "the cold".
  The SVG holds every stroke as a path over the skin as an embedded image; the PNG is the reference.

## The ladder of scales

| Rung | What you see | Where it comes from |
|---|---|---|
| Chart | the whole sea, about a hundred islands, regions and blank edges | this generator, from the seed |
| Home island | one island of the chart; its shore is the player's own map | `Landscape.cs`, `Archipelago.cs` |
| Village | the mapped streets and buildings as their island selves | `Town.cs`, `House.cs`, `Ground.cs` |
| Lane | one worn track between walls, at eye height | the slice renders in `tools/lookdev` |

Each rung is a closer look at one point of the rung above; all four grow from the same seed and map.

## Not done yet

- The chart's home shore and `Landscape.cs`'s shore are made separately and do not yet match exactly.
- Neighbouring players' islands are not placed; the chart has room for them in the home cluster.
- Tuned on one seed and one sample. Other seeds run but have not been looked at one by one.
