# The Great Chart

The owner asked for "an even larger map ... the fantastical map", "straight out of a real illustration".
This is the pen-and-ink frontispiece chart of the whole archipelago; the player's real neighbourhood is one
small island marked by a single ink ring. Every coastline, name, letter and symbol is our own.

![sample](chart/sample.png)

## Run

    dotnet run -c Release --project core/Tekton.Cli -- zoom samples/old-town --out tools/zoom/bake
    python3 tools/chart/chart.py samples/old-town --seed old-town --places tools/chart/places.json --home-land tools/zoom/bake --out out/chart

Needs numpy and Pillow. Writes a 2400 x 1560 PNG and an SVG; `--scale 0.75` shrinks the PNG. The same
seed, sample and places give the same chart (checked: two runs, identical PNG).

## Destinations (`tools/chart/places.json`)

One line per place: name, kind (isle, ruin, stones, drowned, perch, region), position as fractions of the
sheet, and a size (a region's size sets its lettering). The chart raises an island at each, so to move, rename or swap a destination you edit
its line and run again. The file holds the 26 places and 7 waters of `docs/VOYAGE.md`, set by bearing and
days from home. Without `--places` the chart invents every name; `--write-places f.json` saves what it drew.

`relief` gives the land its kind of country and `height` runs from 0, low, to 1, a giant. Leave them out and the seed decides.

| relief | |
|---|---|
| `giant`, `twins`, `range` | one lone peak; two with a saddle; a long backbone |
| `caldera`, `bowl` | a burst ring open to the sea (`"tarn": true` closes it round a lake); a low rim round cracked ground |
| `cuesta`, `table`, `cleft` | one long slope to a cliff; a flat top behind cliffs; a steep mass split to its foot |
| `spires`, `domes`, `downs` | needles; old worn backs; low swells, no mountain |
| `terraces`, `pans`, `none` | one hill cut in steps with a stair; salt pans; bare |

## How it works (`tools/chart/`)

- **Lands** (`build_field`): a height field. Each island is a body with capes, a bitten bay and sometimes
  a tail of skerries, laid along arcs and in clusters and bent by a slow warp so no shape is an oval.
- **Home island, true** (`--home-land`, `homeland.py`): shore, crests, slopes, streams and village from the
  generator's own terrain; the ring is round the village. The great isles near home
  are drawn from their true heights too, by the line you would see against the sky. The zoom uses the same strokes (`docs/ZOOM.md`).
- **Home island, invented** (without it): its shore is a separate input, a polyline (`--home-outline f.json`, format in
  `shore.sample.json`), so it can later come from the real terrain for the zoom out from the
  doorstep. With none given, `home_outline` makes one from the sample's buildings, drowning the widest
  streets as inlets. Inside any shore `home_land` draws the owner's "volcanic magical island": one worn
  volcano with a broken caldera, ridges and a wisp of steam, old lava tongues to the sea, upright cliff
  hachure, terraces and orchards, and a small harbour. The single ink ring is round the harbour.
- **The pen** (`pen`): every mark is a stroke through this one function: it wanders, swells, tapers and
  pools ink where it stops. Nothing is a font or a stamp; each peak, tree and letter is drawn afresh.
- **Uplands** (`relief.py`, `uplands`): every height is drawn from a skyline of its own, and its ribs, rhythm of strokes and
  shade are found from that skyline, so no mountain is a stamp. Lands near each other are seldom of one kind; most are low,
  some middling, a few giants; a great land has several kinds of country. Rivers fall to the sea; woods stand in bunches. Most land is left bare.
- **Lettering** (`letters.py`, `label`): three hands of our own strokes, thick and thin from a held nib:
  spaced capitals for waters, a small italic for places, a smaller one for notes. Each name takes clear
  water by its island, some on a curve; water lines and currents are drawn after and stop for them.
- **Names** (`names.py`): an invented language with a Greek-island sound: a describing root plus a thing
  root (`dyr` + `thes` = Dyrthes, "the Unanswered Mists"). Real and known invented names are thrown back.
- **Things to find**: ruins, standing stones, a dragon's-perch crag, a drowned place; then, on a second
  look (`wonders`), a wreck on a reef, a row of humps in the water-lining, a doorway half drawn in the fog.
- **A later hand** (`navigator`): rust ink for an island crossed out, a name rewritten, a shore redrawn,
  notes, and the track sailed from home to "here I turned back". No runes anywhere.
- **The skin** (`paper`): vellum, folds, foxing, stains and a thin sea wash set a few pixels off the
  line. East and far south-west the ink thins to bare skin. The wind mark is a hatched leaf to "the cold".

## The ladder of scales (each rung is a closer look at one point of the rung above)

| Rung | What you see | Where it comes from |
|---|---|---|
| Chart | the whole sea, about a hundred islands, the waters and the blank edges | this generator |
| Home island | one island of the chart; its shore is the player's own map | `Landscape.cs`, `Archipelago.cs` |
| Village | the mapped streets and buildings as their island selves | `Town.cs`, `House.cs`, `Ground.cs` |
| Lane | one worn track between walls, at eye height | the slice renders in `tools/lookdev` |

**Not done yet.** Regions do not follow VOYAGE's waters.

## The neighbourhood sheet (`village.py`, `isle.py`, `village.js`)
- `python3 tools/chart/village.py plan.json out --scale 3 --isle outline.png` draws the home isle at the great chart's own place and scale (36 sheet units to one chart unit). `plan.json` comes from `tools/street/plan.py`; `outline.png` is the isle's shape traced from the finished chart. `--scale 1` is the quick look. Needs numba, scipy and scikit-image.
- `isle.py` shapes the volcano and draws it with downhill strokes. `village.py` bends the real ground onto the plain and draws houses, trees and sea. Everything that stands is cut out as a card, so `village.js` can lean the sheet back and let it rise.
- The sheet shows a real neighbourhood: a player's own must stay out of the repo.
- `python3 tools/chart/pack.py out packed` bundles the pictures into a few files for the web page.
