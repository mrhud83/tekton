# The Great Chart

The owner asked for "an even larger map ... the fantastical map", "straight out of a real illustration".
This is the pen-and-ink frontispiece chart of the whole archipelago; the player's real neighbourhood is one
small island marked by a single ink ring. Every coastline, name, letter and symbol is our own.

![sample](chart/sample.png)

## Run

    python3 tools/chart/chart.py samples/old-town --seed old-town --places tools/chart/places.json --out out/chart

Needs numpy and Pillow. Writes a 2400 x 1560 PNG and an SVG; `--scale 0.75` shrinks the PNG. The same
seed, sample and places give the same chart (checked: two runs, identical PNG).

## Destinations (`tools/chart/places.json`)

One line per place: name, kind (isle, ruin, stones, drowned, perch, region), position as fractions of the
sheet, and a size (a region's size sets its lettering). The chart raises an island at each, so to move, rename or swap a destination you edit
its line and run again. The file holds the 26 places and 7 waters of `docs/VOYAGE.md`, set by bearing and
days from home. Without `--places` the chart invents every name; `--write-places f.json` saves what it drew.

## How it works (`tools/chart/`)

- **Lands** (`build_field`): a height field. Each island is a body with capes, a bitten bay and sometimes
  a tail of skerries, laid along tectonic arcs and in clusters and bent by a slow warp so that no shape is
  an oval. Sizes run from rocks to great lands that leave the sheet. Marching squares gives the coasts.
- **Home island** (`home_outline`): the sample's buildings are painted and blurred, its widest streets
  let the sea in as inlets, and bays are bitten from the edge. Nothing else of the real place is drawn.
- **The pen** (`pen`): every mark is a stroke through this one function: it wanders, swells, tapers and
  pools ink where it stops. Nothing is a font or a stamp; each peak, tree and letter is drawn afresh.
- **Uplands** (`uplands`): a range is a ridgeline walked along the high ground from the body of the land,
  with a few tall peaks, passes, spurs and foothills; rivers fall from it to the sea; woods stand in one
  or two bunches; islands with no range get a few low downs. Most land is left bare.
- **Lettering** (`letters.py`, `label`): three hands of our own strokes, all thick and thin from a held
  nib: spaced capitals for waters, a small italic for places, a smaller one for notes. Each name tries
  the spots round its island and takes clear water, some on a curve along the coast. Water lines, reefs
  and currents are drawn after the names and stop for them. No runes.
- **Names** (`names.py`): an invented language with a Greek-island sound: a describing root plus a thing
  root (`dyr` + `thes` = Dyrthes, "the Unanswered Mists"). Real and known invented names are thrown back.
- **Things to find**: ruins, standing stones, a dragon's-perch crag, a drowned place; then, on a second
  look (`wonders`), a wreck on a reef, a row of humps in the water-lining, a doorway half drawn in the fog.
- **A later hand** (`navigator`): rust ink for an island crossed out, a name rewritten, a shore redrawn,
  soundings, notes, and the track sailed from home to "here I turned back".
- **The skin** (`paper`): vellum, browned edges, folds, foxing, water stains and a thin sea wash set a
  few pixels off the line. East and far south-west the ink thins to bare skin. The wind mark is a
  hatched leaf pointing to "the cold", three lesser leaves and four bent reeds in a broken ring.

## The ladder of scales (each rung is a closer look at one point of the rung above)

| Rung | What you see | Where it comes from |
|---|---|---|
| Chart | the whole sea, about a hundred islands, the waters and the blank edges | this generator |
| Home island | one island of the chart; its shore is the player's own map | `Landscape.cs`, `Archipelago.cs` |
| Village | the mapped streets and buildings as their island selves | `Town.cs`, `House.cs`, `Ground.cs` |
| Lane | one worn track between walls, at eye height | the slice renders in `tools/lookdev` |

**Not done yet.** The chart's home shore and `Landscape.cs`'s shore are made separately and do not match.
Region character does not follow VOYAGE's waters, and the mist sits north-east, not in the middle.
