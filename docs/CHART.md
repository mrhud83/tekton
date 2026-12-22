# The Great Chart

The owner asked for "an even larger map ... the fantastical map", then for it to look "straight out of a
real illustration" with "nothing ... done by a computer". This is the pen-and-ink frontispiece chart of the
whole archipelago; the player's real neighbourhood is one small island marked by a single ink ring. We take
the craft of that kind of map and nothing else: every coastline, name, letter and symbol is our own.

![sample](chart/sample.png)

## Run

    python3 tools/chart/chart.py samples/old-town --seed old-town --places tools/chart/places.json --out out/chart

Needs Python with numpy and Pillow. Writes a 2400 x 1560 PNG and an SVG. The same seed, sample and places
give the same chart (checked: two runs, identical PNG). `--scale 0.75` shrinks the PNG.

## Destinations (`tools/chart/places.json`)

One line per place: name, kind (isle, ruin, stones, drowned, perch, region), position as fractions of the
sheet, and a size. The chart raises an island at each, so to move, rename or swap a destination you edit
its line and run again. The file holds the 26 places and 7 waters of `docs/VOYAGE.md`, set by bearing and
days from home. Without `--places` the chart invents every name; `--write-places f.json` saves what it drew.

## How it works (`tools/chart/`)

- **Lands** (`build_field`): a height field. Islands are stretched bumps along tectonic arcs and in
  clusters, with three greater lands running off the edge. Noise at three sizes roughens the shores and
  thin ridged noise cuts drowned valleys. Marching squares gives the coasts and the water lines beside them.
- **Home island** (`home_outline`): the sample's buildings and streets are painted, blurred and bent by
  noise; the outline of where they stand thickest is the shore. Nothing else of the real place is drawn.
- **The pen** (`pen`): every mark is a stroke through this one function. The line wanders, swells and
  tapers, is widest across the angle the reed is held at, and pools ink where it stops. Nothing is a font
  or a stamp: each peak, tree and letter is redrawn from its own strokes.
- **Regions**: ranges inked peak by peak along ridges, wind-bent woods all leaning one way, hatched cinder
  isles with hachured cliffs, shoals with reefs and dotted sandbanks, a mist reach left unfinished.
- **Things to sail to**: ruins, standing stones, a dragon's-perch crag, a drowned place, and currents
  (streamlines of a flow that bends round the land, so some close into whirls).
- **Where the chart stops**: east and far south-west the ink thins to touches, then to bare skin.
- **Lettering** (`letters.py`): our own single-stroke capitals, slanted, jittered, same pen. No runes.
- **Names** (`names.py`): an invented language with a Greek-island sound. A describing root plus a thing
  root (`dyr` + `thes` = Dyrthes, "the Unanswered Mists"). Real islands, names from known invented worlds
  and anything one letter from them are thrown back.
- **A later hand** (`navigator`): rust ink for an island crossed out, a name rewritten, a shore redrawn,
  soundings, notes, and the track sailed from home to "here I turned back".
- **The skin** (`paper`): vellum, browned edges, folds, foxing, water stains and a very thin sea wash set
  a few pixels off the line. The sheet is mostly line. The SVG holds each stroke as a path over the skin.
- **The wind mark**: eight reeds bound at a knot, the tallest with a seed head pointing to "the cold".

## The ladder of scales

| Rung | What you see | Where it comes from |
|---|---|---|
| Chart | the whole sea, about a hundred islands, the waters and the blank edges | this generator |
| Home island | one island of the chart; its shore is the player's own map | `Landscape.cs`, `Archipelago.cs` |
| Village | the mapped streets and buildings as their island selves | `Town.cs`, `House.cs`, `Ground.cs` |
| Lane | one worn track between walls, at eye height | the slice renders in `tools/lookdev` |

Each rung is a closer look at one point of the rung above; all four grow from the same seed and map.

## Not done yet

- The chart's home shore and `Landscape.cs`'s shore are made separately and do not yet match.
- Region character (peaks, woods, cinder) does not follow VOYAGE's waters, and the mist sits north-east.
- Tuned on one seed and one sample; two other seeds were looked at once. Some names still touch land.
