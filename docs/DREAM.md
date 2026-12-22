# Dreaming the map

The map you have becomes the map you wish you had. Every mapped line and outline stays exactly where
it is, at its own width, so a player still knows their corner; what it *is* changes. `Dream.Role(street)`
and `Dream.Role(lot)` give the chosen identity (stable for the feature id and seed); `Dream.Build` makes
the built ones. Nothing here is a building: only stone, growth and marks on the ground.

Each feature has a few answers. The seed picks among those its surroundings allow: slope, nearness
to water, size, what it touches. Roles marked * are built today; the rest are the grammar to grow into.

## Streets (kind, tag, width, shape)

| On the map | Island self | Chosen when |
|---|---|---|
| wide main road, 8 m and over | *`processional-way`: three loose files of great flags, kept in stretches and lost in others where turf comes in from the edges; stumpy kerb stones in broken runs | level or gently sloping ground (55%) |
| | *`dry-streambed`: a meandering band of water-worn stone down one half, coarse in the middle, flat crossing stones; the worn path keeps the other half | the road runs downhill, or towards water (45%) |
| | `causeway`: the road raised a hand's height on packed stone over wet ground, reeds either side | within 60 m of water or in a hollow |
| ordinary road | *`sunken-lane`: dry-stone banks close on both edges, growth thick on the bank side | 65%; always where the ground rises either side |
| | *`walled-lane`: lower garden walls set back a little, more gaps, more fallen stretches | 35%; where houses are detached |
| alley | `back-lane`: no walls of its own; nettle-like growth at the wall feet, a midden corner, one flat washing stone | always |
| driveway | `garden-path`: a single file of stepping flags from the wall gap to the door, herbs either side | always; the gap in the wall is already kept |
| car park aisle | `meadow-track`: two faint wheel lines through the meadow that the lot has become | always |
| footpath, trail | `goat-path` (bare thread, loose stone on the low side) or `pilgrim-path` (a small set stone every 40 m, one hollowed for rainwater) | goat on slopes; pilgrim when it leads to a sanctuary, a wood or water |
| steps | `rock-stair`: treads cut in the living rock, each worn into a bowl | always |
| pedestrian square | `paved-court`: fitted flags, a well-head sized ring of kerb left open in the middle | always |
| dead end, turning circle | *`threshing floor`: a round of fitted flags worn hollow about a hub stone, a broken ring of low kerb open to the road | a road that joins nothing at its end; radius from the road width, shrunk to clear every wall |
| | `drying green`: the same round left as turf, post holes, one flat stone | dead ends too tight for a floor |
| loop, roundabout | *`grove-ring`: the island keeps one old stone, off centre, small stones at its foot, long grass, three low trees if it is wide enough | a closed line under 130 m round |
| crossroads, T-junction | *`cairn`: a small heap of stones off the track in one corner | 40% of joins, never where a door or drive opens |
| bridge | `clapper`: two great slabs on a pier of boulders | any street crossing a water line |

## Lots and green (kind, area, edges)

| On the map | Island self | Chosen when |
|---|---|---|
| car park, vacant lot (`pasture`, `meadow`) | *`misty-meadow`: long grass in dense-cored drifts with bare stretches between, a desire path to the nearest street left bare, a single thorn tree with a sitting stone | the default |
| | `salt-pan`: shallow clay-lined squares with low earth lips, white crust, a rake's lines | large, flat and low near the sea (role is chosen; built as meadow for now) |
| small lot | *`herb-garth`: short dense growth, no tree | under 150 m2 |
| yard | `walled-garden` / `herb-garth`: beds edged with set stones, one fig or pomegranate at the warm wall | by size |
| sports field, big green | `common`: cropped turf, a ring of worn seat stones at one end, a single boundary stone at each corner | over 3000 m2 |
| park, lawn | `grove` or `misty-meadow`: open trees over grass, a spring stone where the ground is lowest | smaller greens |
| wood | `wild-wood`: untended, fallen trunks, moss, no path but the mapped ones | always |
| water area | `tarn` or `tide pool`: still, dark, stepping stones only where a mapped path crosses | by height above the sea |
| drain, creek, water line | `stream with stepping stones`; a dry one becomes a `gully` of rounded stone | by slope |
| lot or garden edge | *low tumbled garden wall along the mapped ring | every lot over 60 m2 |

## Buildings (outline kept; see House.cs and Civic.cs)

Not Dream's to build, but the same grammar: a garage or shed is a `byre` or a boat store; a church is a
humble shrine court; a school or hall is a `long house`; a petrol station is a `well court`; a tower
block's outline is a `walled terrace garth` on rock. No palaces.

## How the walls are made

A wall is a boundary, never a building. It follows a mapped road edge or lot ring and:
- weaves 40 cm off its line and drifts up to 1.5 m away from the road, rises and sags, leans;
- is gone for whole stretches (robbed long ago), is never shorter than 3 m (6 m on a road edge), and a
  road wall gives way where a lot's own wall runs beside it;
- is two faces of big stones, a smaller course, a cope here and there, with stones missing above;
- falls for whole stretches to a spill of stones on the downhill side, with the grass through them;
- stops, with a taller jamb stone and a chock, at every door way (the 14 m from each threshold out),
  every joining street, drive and path, every wall of a house and everything already standing;
- has growth in runs at its foot, mostly on one side.

## Rules it keeps

- Streets and outlines are never moved. Stone on the carriageway is flush (flags) or low and to one
  side (the stream bed); the worn track and every door way stay clear.
- Deterministic: `Rng.For(feature id, seed)` and one seeded noise field; rebuilding one street leaves
  the rest alone. Lots have no id on the map, so theirs is their centroid to the metre.
- Budget: 400k triangles a slice, spent nearest the slice centre first, in phases with their own
  shares (floors 8%, wide roads 20%, road walls 34%, lot walls 16%, meadows 20%, cairns 2%); far walls
  use lighter stones. Old Town uses about 215k, the Levittown sample about 280k.
- Materials: all stone is `ground` as bare rock (weights x = y = 0, z dust), grass is `grass`, the
  tree is the olive generator's `bark` and `leaf`.

## Not yet

Water (the world file's `water` and `waterLines` regions are not loaded into `World`), the salt pan,
the common's seats, garden-path flags, a thorn of its own rather than a small olive, moss on the cope.
