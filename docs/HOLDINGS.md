# Holdings: the working life of the village

`Runtime/Holdings.cs` lays fields, places for animals and a market on the open ground the map leaves, and
`Town.BuildSlice` calls it once (result in `TownResult.Holdings`; its circles join `KeepOut`, so grass, trees,
yards and door plots stay out). Everything is decided from the seed by `Rng.For`.

## What is made
- **Fields.** Open ground is measured on a 1.5 m grid: off every mapped footprint (1.3 m clear), off the full
  mapped width of every lane, off doorways (8 m out), door plots, pools and the ground before the home. Seeds on
  the widest gaps spread at a noisy pace, so a field has the shape of its gap; a way is left between two fields,
  narrow spills are cut off, and a share of the gaps stays common ground. Furrows run across the slope (the long
  way on the flat), bend, and die out at the headland. One to three patches a field: barley, a half-cut harvest
  with swathes and stooks, stubble, beans, kale, flax, onions (some rows lifted and drying), fallow with weeds
  in drifts, plough. The bound is stretches of dry field stone, wattle and earth bank, with gaps, a way in
  (stile stones or a hurdle pulled half across), trodden mud there and a path worn along the headland.
- **Places for animals.** A goat fold of stone, a sheep fold part mended with wattle, a fold of tied hurdles;
  a pigsty (stone pen, a thatch cover on two posts, a board trough, mud); a hen place (a wattle box on four
  stones with a thatch lid and a ramp, dust hollows, a perch, a water bowl); one shelter for the ox and donkey:
  six forked poles, rafters and thatch, open on two sides, roof under 12 square metres (`ShelterMost`), with a
  manger, bedding, a tether post and a stone trough. None has four walls and a door.
- **Market.** Where lanes meet, on the side with most room and out of the home's view: four to eight pitches
  round a trodden patch, each a different kind (cloth on three poles and a rope; boards on stone piers with
  pots; a mat of onions and greens; a hand-cart of fleeces; rope on a tripod; bread on a board over two
  baskets), one or two standing empty. Inside a wide mapped street a pitch may stand only beside the worn
  track, never on it.
- **Anchors, no animals.** `HoldingsResult.Anchors`: kind, position, facing, how many: `goat`, `sheep`, `hen`,
  `pig` (not asked for; the sty needed one), one each of `ox`, `donkey`, `dog`, `cat`. See `docs/DECISIONS.md`.

## Cost
Budget 350,000 triangles for all of it (`Holdings.Budget`); detail falls with distance from the home
(`Detail`: full to 30 m, half at 60 m, walls become one ridge of stone past about 100 m, a holding past 170 m
is a few hundred). Once half the budget is spent what is left is made plainer. Old Town, seed 1: 21 holdings,
139,015 triangles (12 fields 69,961; 3 folds 29,755; market 21,717; 2 sties 11,629; shelter 3,738;
2 hen places 2,215). Nearest is the market at 48 m. A stone fold at full detail is about 64,000.

## Looking at it
`dotnet run --project core/Tekton.Cli -- holdings samples/old-town --plan plan.svg --out scenes` prints the
list, draws the plan and writes one scene per kind (`scenes/<kind>/`, as `tools/lookdev/render.py` reads) with
cameras `eye`, `close`, `over`, `high`. There the eye stands at the holding, so it is made at full detail.

![market](holdings/market-eye.jpg) ![market from above](holdings/market-over.jpg)
![field](holdings/field-eye.jpg) ![field from above](holdings/field-over.jpg)
![fold](holdings/fold-eye.jpg) ![fold from above](holdings/fold-over.jpg)

## Tested (`HoldingsTests`)
Nothing on a footprint or lane (outlines, pieces, and no mesh vertex inside a house); doorways and the home's
view open; same seed, same mesh and anchors, and the layout does not change with detail; budget held, also a
smaller one; no NaN, unit normals, weights in range; faces wound the way their normals point.

## Weak or unproven
- Old Town is dense: its fields are small courtyard plots, none nearer than 59 m, so the 350,000 limit is not
  strained there. Wide open ground near a home is covered by the budget rule but has not been looked at.
- The frames are near-detail scenes at the holding (morning, 12 samples), not the view from the home, and have
  no trees or meadow grass. The whole town with holdings in it was built in tests but not rendered.
- Cloth, fleeces and sacks all use the one bleached `linen`; no material was added. Thatch lids read thin.
- Stones are rounded and mossy like the lane's rocks; earth banks are too smooth; crops are single blades
  over a dark body, right at ten metres and thin within two.
- Beyond 70 m the town draws lanes as ribbons that stray differently from the near ground; holdings keep off
  the mapped width there, not off the drawn track. Look scenes pass no doors, so a pitch there may face one.
