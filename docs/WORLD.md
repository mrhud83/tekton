# The world: one guide for every piece

This guide keeps Tekton one place as it grows. Read it before you build a wall, a plant, a light, a mark or a
frame. `docs/DECISIONS.md` stays the record of what the owner decided; if the two disagree, DECISIONS wins.

Every rule carries one of three tags:

- **[OWNER]** the owner said it. Their words are quoted.
- **[READING]** our reading of the owner's words, already recorded in DECISIONS. Not confirmed by the owner.
- **[PROPOSAL]** new in this guide (2026-12-22). Nobody has approved it, and no number tagged this way has been
  rendered or measured. Section 12 lists the proposals that most need the owner's answer.

The owner's aim for this guide: "take this project to a whole other level, unseen before in games" and "be
incredibly intentional and thinking longer term than right now".

## 1. What this place is

**Decided.** "You are in a humble greek-inspired village" on "an island in a fantasy world" [OWNER]. "You are
learning magic" and "fellow players are also experimenting with magic for better or for worse" [OWNER]. The look is
"that greek mythological/earthsea look" with "lots of mist", "closer to the land, more organic, more free....but
with some magic here and there" [OWNER]. "The more mysterious the better" [OWNER]. "No palaces. just humble
mysterious temple-like structures here and there where it makes sense" [OWNER]. We take the feeling of the Homeric
world and of Earthsea and nothing else: no names, places, maps, runes, characters or scenes from either [READING].

**Our own myth [PROPOSAL, every name below is ours and is not yet checked against existing works].**

- **The Lull.** An old mist wanders the sea. It is not weather. It carries the memory of places.
- **The Settled Isles.** Where the Lull rests long enough, a place settles out of it, as salt settles out of
  brine. Paths settle first, because a path is the oldest memory a place has. Then walls. Then growth.
- **Your island is your own neighbourhood, remembered by the Lull.** The streets run where your streets run. Each
  building stands in its real outline. But the Lull remembers what a place is for, not what it looks like, so a
  car park comes back as a meadow and a main road as an old processional way.
- **The Lull only sets down what was there.** This is the myth behind the hard rule: nothing built stands where
  the map has no building. Past the mapped edge the island finishes itself: shore, crag, sea, far isles.
- **Nobody built the old shrines.** They settled out with everything else, older than the village around them.
  Nobody on the island knows what they remember. They are never explained.

**How magic feels here [PROPOSAL].** Magic is called **tending**. It uses no spoken words, names, signs or tools.
It is attention and patience: you ask a place to be a little more fully what it already is. So magic and
weathering are the same force. A good working looks like a hundred kind years arrived in one spot. A bad working,
a **forcing**, pushes a place against its grain and leaves a **scald** (section 4). Tending is slow. That is why
"the game is about practice, learning, becoming wise" [OWNER].

**What makes it unlike any existing game.**

1. It is your real neighbourhood dreamed differently. You can walk your own street and know the corner. [OWNER:
   "be ultra-creative about transforming the map you have into the map you wish you had"; streets and outlines
   stay "so players recognise their own neighbourhood" is our recorded reading.]
2. Magic is shown only by light, colour, mist, stillness and the state of stone and growth. "Nothing hovers,
   sparkles or buzzes" [READING of OWNER: "no corny things buzing around"].
3. Growing wise makes your home look older and more settled, not bigger or richer [PROPOSAL, section 8].
4. The real sky can drive the island's sky: hour, season, weather [PROPOSAL; "snow only if it's really snowing"
   is OWNER].
5. Other learners are present as what their magic left behind [PROPOSAL; how players appear is open, section 12].

## 2. Laws of shape

"If anything looks too digital or straight or awkward you need to adjust and make it feel organic, natural.
nothing out of place" [OWNER]. Everything below serves that sentence.

**The four causes.** Every bend, stain and break must come from one of four causes: **weight** (things sag and
spread), **water** (runs down, stains, feeds growth, rots feet), **feet and hands** (wear tracks, polish
thresholds, chip corners at hip height), **wind and sun** (lean trees, bleach the south side, strip the weather
side). If you cannot name the cause, remove the detail. Random jitter with no cause is still the digital look.

**How things age [PROPOSAL, built on the Fable grey-pass review].**

- **Walls** spread at the foot (batter 2 to 4%), wander 2 to 5 cm over 2 to 3 m, and round at the corners to a
  6 to 10 cm radius, more at hip height where carts and shoulders rub.
- **Tops** sag between supports: parapets and ridges dip up to 5 cm per 3 m. A roof line is never level.
- **Timber** bows under load (1 in 60 to 1 in 120 of the span), twists, splits at the ends, and goes silver on
  the weather side and dark under the eave. **Posts** lean 1 to 4 degrees, each a different way.
- **Cloth** hangs. A stall skin sags at least 8% of its span. No taut rectangles.
- **Lime** fails from the foot up and the top down: rubble shows at the footing first (0.45 to 0.85 m), then at
  the parapet. One old repair shows on each house front: newer lime, a re-set stone, a propped lintel.

**How things meet the earth.**

- Nothing sits on the ground. Everything sits **in** it: stones buried until only 1 to 3 cm shows on a track,
  boulders buried by a third, wall feet behind a ramp of dust, grit or growth.
- The ground rises to meet every wall foot by 5 to 15 cm and is darker and damper there on the shaded side.
- Water has a path. A roof drips somewhere, and that spot is stained, mossed or worn into a dish.
- Things lean on things: a jar against a wall, a pole in a fork. Nothing stands alone mid-street.
- The village follows the ground. Floors step with the slope. No terrain is flattened to suit a building.

**Placement** follows `docs/SCATTER.md`: density from causes, large things first, drifts with dense cores, whole
stretches bare. "Plants, grass above all, must not look procedurally scattered" (the owner's direction as recorded
there).

**The digital-look checklist [PROPOSAL: limits to be tested on frames, then tightened].** A piece fails if any
line is true.

| # | Fails when | Limit |
|---|---|---|
| 1 | A built edge is ruler-straight | Any edge over 2 m stays within 1 cm of a straight line |
| 2 | A line is dead level or dead plumb | Any ridge, parapet, lintel or post over 1.5 m is within 0.3 degrees of true |
| 3 | A corner is knife-sharp | Any outer corner nearer than 15 m has a radius under 2 cm |
| 4 | A surface is a flat plane | Any wall or ground patch over 4 m2 varies less than 2 cm in depth |
| 5 | Things repeat | Two copies of one mesh in one frame share turn (within 20 degrees) and size (within 10%) |
| 6 | Spacing is even | Gaps between rafters, posts, steps or stones vary by less than 15% of their mean |
| 7 | Things line up | Three or more loose objects sit on one line, or windows stack in a grid |
| 8 | Texture tiles | Any feature is seen twice within 8 m, or a seam or grid shows at any distance |
| 9 | Contact is hard | A clean, unbroken line where an object meets ground for more than 0.5 m |
| 10 | Something floats or cuts through | Any gap or overlap you can see at 640 px wide |
| 11 | Colour is a swatch | A surface over 1 m2 with under 3% tint change, or any hue more saturated than section 3 allows |
| 12 | Scatter is even | Plants or stones spread at one density; single tufts alone; nothing bare |
| 13 | Mist is a flat wall | Fewer than three distance layers can be told apart in a mist frame |
| 14 | Ground is a plane | A track with no crown, rut or verge rise; a horizon line of bare flat ground |
| 15 | Pattern is printed | A painted band or frieze that is crisp, unfaded, and the same along its length |

Mapped outlines stay where the map has them. The plan can be exact; the wall that stands on it may not be.

## 3. Laws of colour and light

**Two things are fixed [calibrated, see `docs/LIGHTING.md`].**

- **Materials are judged in clear late-morning light** ("Market"). Display sRGB: sky 166,183,215; sunlit plaster
  216,194,175; sunlit road 200,172,152; shade 93,87,85; far sea 136,157,189; far ridge 176,186,211.
- **The material family** is warm pale limestone, low in saturation. Albedo sRGB: plaster about 208,196,180; dust
  180,160,138; stone 165,150,128; timber 85,70,60.

**Rules that hold in every hour and weather [PROPOSAL].**

- Shade is never grey and never blue-black. In clear light it is warm (93,87,85). In mist it lifts and cools.
- No pixel reaches 250 and almost none sit at 8 or below (already true of the calibrated grade).
- Saturation (HSV) stays under 45% on anything larger than a hand. One accent per frame may reach 65%: a dyed
  cloth, a glazed jar, a painted door, a flower drift. It covers under 0.5% of the frame.
- Greens are grey-greens: olive leaf about 120,128,96; dry grass about 190,170,120. No lawn green, ever.
- Distance goes paler, cooler and softer in that order. Nothing far away is darker than something near.
- Mist has depth: clear for the first 15 to 30 m, then at least three readable layers before white.

**Anchors by hour and weather.** Display sRGB, in the order **lit plaster / shade on plaster / sky near horizon /
air colour**. The first row is calibrated. Every other row is a starting point [PROPOSAL, not yet rendered].

| State | Lit plaster | Shade | Sky | Air (haze or mist) | Notes |
|---|---|---|---|---|---|
| Clear late morning | 216,194,175 | 93,87,85 | 166,183,215 | 177,186,211 | Calibrated. Second weather |
| **Sea mist, morning** | 198,190,178 | 122,119,116 | 208,210,209 | 200,203,203 | The main look. Soft sun disc, faint shadows |
| Thick mist | 176,174,170 | 132,131,130 | 190,192,192 | 188,190,190 | Real fog. Sight under 80 m. No cast shadows |
| Dawn | 214,178,152 | 84,84,98 | 226,198,172 | 204,190,186 | Mist lies in hollows and on the sea only |
| Gold hour | 228,182,132 | 88,80,92 | 232,202,162 | 214,190,160 | Shade turns violet-grey. Long shadows |
| Blue hour | 122,126,142 | 60,64,80 | 112,126,162 | 104,116,146 | First lamp: 236,172,98 |
| Moonlit night | 64,74,94 | 24,29,40 | 32,40,60 | 44,54,74 | Readable, never black. Mist glows faintly |
| Rain | 152,148,142 | 92,90,90 | 150,156,162 | 156,160,164 | Wet stone darkens a third and mirrors sky |
| Snow (real snow only) | 206,204,204 | 150,160,178 | 198,202,208 | 204,208,214 | Lit snow 232,234,238. Never by art choice |
| **Charged air** | 192,188,160 | 68,78,84 | 126,136,130 | 150,160,150 | See below |

**Charged air: the held breath [PROPOSAL].** "The feeling of magic electric in the air (but no corny things
buzing around, i just mean the asthetics)" [OWNER]. Our reading: "charged light, stillness, wet stone, slightly
otherworldly colour" [READING]. This is the real light before a storm, held longer than nature holds it.

- **The values turn over.** The ground is lighter than the sky. This is the single strongest cue. Lit plaster
  must measure at least 40 levels brighter than the sky behind it.
- **A low band of light** sits under the dark sky at the horizon, about 214,206,170. Everything is lit from the
  side by it, so shadows are long and soft at any hour.
- **Colour shifts a little toward brass and sea-green**, at most 12 degrees of hue from the calm palette. Warm
  whites go faintly yellow-green. Shade goes teal-grey. The sea goes dark and flat: about 78,104,104.
- **Stillness.** Cloth hangs dead. Grass does not move. Mist stops drifting and stands in layers. Water is glass.
- **Stone is wet with no rain.** Wall feet and thresholds darken as if dew came at midday.
- No lightning, no glow, no flicker. It comes on over minutes, never as a cut.

**Real sky driving the island [PROPOSAL; the real sun path and date-based seasons existed in Layr and are listed
in the BRIEF as worth porting].**

| Real condition where the player is | On the island |
|---|---|
| Clock time and date | Sun position by the real sun path for the player's place |
| Clear | Mist on the sea, in hollows and at the town's edges; clear light in the streets |
| Cloud, overcast, haze | Sea mist through the village (the main look) |
| Fog | Thick mist |
| Rain, drizzle | Rain, wet stone, running gutters |
| Wind | Mist moves and tears; cloth and grass move. Calm days are still |
| Snow falling now, or lying after a real fall | Snow, for as long as it is real. "Snow only if it's really snowing" [OWNER] |
| Thunderstorm near | Open: see section 12, question 5 |

No network, or the player declines to share weather: use sea mist, with the hour from the device clock.

**Season [PROPOSAL].** The island keeps its own plants all year; the date changes their state. **Winter:** low
sun, the greenest ground of the year, wet dark stone, bare fig and vine, most mist. **Spring:** new grey-green
growth and flower drifts. **Summer:** straw, bleached dust, hard light, thinnest mist. **Autumn:** rust on vine
and fig, first rains darkening the dust, long gold hours.

## 4. Laws of magic made visible

Decided: magic is "here and there" [OWNER], with nothing "buzing around" [OWNER], and it can go "for better or
for worse" [OWNER]. "Magic is in the air, not in objects flying about: light, colour, mist, stillness, wet
stone" [READING]. Everything else in this section is [PROPOSAL].

**The one law.** "Magic can change so many different things" [OWNER]. Our proposal for how: magic may change the
**state** of anything, as far as you like: how old, wet, grown, worn, lit, still, heavy, hard or whole it is, where
water runs, where mist lies, which season a tree is in, whether a wall stands. It never adds a kind of thing that
an ordinary island could not hold. Tending can raise a fallen wall or bring a spring; forcing can bring a house
down (section 9). Neither can make a crystal, a glow or a floating stone.

**Quiet and still.**

- Magic makes no light of its own by day. By night it may make one: a lamp burning where nobody is [READING].
- Nothing magical moves faster than mist. No change you can see happening takes under 4 seconds.
- A quiet mark (a kept place or a scald) covers under 3% of any frame; at most one strong mark per street frame.
- You find it by noticing what is slightly wrong or slightly too right. It is never signposted.

**What a good working leaves: a kept place.**

- The spot looks older and kinder than its surroundings: moss and fern where the rest is dust, a threshold worn
  smooth as if by many more years of feet, lime that has not flaked.
- Water has come: a seep at a wall foot, a dish of clear water in a stone, a damp line that feeds a drift.
- Growth leans toward it. Plants within 2 to 3 m are fuller and one season ahead.
- Mist thins in a soft pocket above it, so it sits in slightly clearer, warmer light (at most 10 levels lift).
- Stones nearby have settled: a leaning wall stands truer, a fallen cope is back in place.

**What a bad working leaves: a scald.**

- The spot looks spent: ground bleached pale and crusted like dried salt, lime powdered off to the rubble.
- Growth is dead and standing, grey as driftwood, not burnt black. Living plants lean away over 1 to 2 m.
- Stone is glazed or cracked along one direction, as if it dried too fast.
- Mist will not enter. It parts and leaves a hard-edged clear pocket: the one hard edge mist is ever allowed.
- Shadows there are a touch too cold and too dark (at most 12 levels). Sound would be dead; colour is drained.
- A scald has a ragged outline that follows the ground. It is never a circle, ring, star or line.

**How marks from many players build up and heal.**

- Marks belong to a place (a stable feature id), not to a player. Two workings on one spot **deepen one mark**
  through three steps (faint, clear, strong). They never add a second object.
- Limits for these quiet marks: at most 3 per 32 m cell, at most 1 strong, under 1% of the village's ground.
  The limits do not cover demolition, fire and flood, which may be as large as their cause (section 9).
- **A scald heals in the open, over real time:** bare and crusted, then rain-darkened, then the first pioneer
  plants at its edge, then a drift across it, then only a paler scar. About six weeks without help. Tending by
  any player speeds it. A healed scald leaves a scar forever: the island remembers.
- **A kept place fades if nobody tends it,** back to ordinary over about three months. Its worn stone stays.
- Old, healed, layered marks are the richest thing on the island. A village with a year of history should show
  it in its scars and kept corners, and should never look vandalised or decorated.

**Hard limits against cliché.** None of these, ever:

- glowing runes, sigils, written spells, magic circles, floating letters, or any script or symbol from elsewhere;
- particles, sparkles, motes, wisps, orbs, auras, beams, bolts, rings of light, lens flare, swirling clouds;
- anything that hovers or orbits: rocks, crystals, books, islands;
- neon or saturated purple, cyan, magenta or acid green; glowing mushrooms, eyes, water or crystals; portals;
- wizard towers, pointed hats, staffs, wands, cauldrons and spell books as props;
- black scorch as the sign of a failed working. Black means real fire (section 9). A scald is pale and dry.

## 5. Materials and plants by habitat

The material family is fixed in section 3. This table says what belongs where [PROPOSAL, built on
`docs/art-brief/Materials.csv` and `docs/SCATTER.md`]. Plants are Aegean kinds; none is invented.

| Habitat | Ground and stone | Plants, bunched where they would really grow |
|---|---|---|
| Worn track | Pale dust, buried slabs, ruts | None. Bare |
| Track edge | Grit, small stones in spills | Low trampled grass, plantain, in broken runs |
| Wall foot, sunny | Dust ramp, fallen lime, rubble showing | Dry grass, mallow, caper trailing from cracks |
| Wall foot, shaded | Damp dark earth, moss on the low course | Pellitory, fern in the dampest spot, ivy on old walls |
| Corner and slot | Drifted leaves, broken pot, stones | Tall grass (small, rare), nettle, a self-sown fig |
| Yard of a home | Swept earth, a paved patch at the door | Olive, a fig by the wall, vine on poles, herbs in pots |
| Untrodden lot | Rough ground, outcrop | Grass drifts, thistle, wild fennel, asphodel |
| Meadow (was a car park) | Level turf over old paving, one standing stone | Grass in wide drifts, poppy and daisy in spring |
| Grove (was a roundabout or park) | Leaf litter, roots lifting the ground | Holm oak, laurel, cypress, deep shade, little grass |
| Stream (was a drain) | Rounded pebbles, dark wet stone, silt | Reed, rush, oleander, one plane tree |
| Terraced slope | Drystone walls, turned red-brown soil | Vine rows, old olives, grass on the wall tops |
| Hill scrub | Pale limestone, scree below rock | Lentisk, kermes oak, broom, juniper, thyme and sage cushions |
| Crag and cliff | Bedded rock, ledges, orange lichen in spray | Caper, fig in cracks, spurge on ledges |
| Shore | Dark wet rock, pebbles, silver driftwood, weed line | Tamarisk, sea lavender, samphire, sea squill |
| Old shrine | Larger, darker, older stone than the village | Ivy, one very old cypress or olive, moss, fern |

- **The village is made of four things:** lime, rubble, timber, earth. "Houses and lanes stay rubble, lime, timber
  and earth as in the references" [READING]. Dressed stone belongs only to the old shrines.
- **Shrine stone is a different stone** from the village's, so age reads at a glance [PROPOSAL].
- **Wet changes everything:** darker by about a third, a little more saturated, mirror-like only where water
  stands. Wet is how rain, mist, charged air and kept places all show on the same materials.
- **No plant stands for a different climate:** no lawn, clipped hedge, palm, pine plantation or garden flower bed.
- Every scan and texture has its source and licence in `ASSETS.md`. Original art only.

## 6. How the map is read

**The owner's rule: "your home should be designed as a home, but all the other structures are up for creative
interpretation" [OWNER].** And: "Don't put buildings where the map has none" (hard rule). Every mapped thing
becomes its island self in the same place and the same outline.

**Your home.** Always a home: humble, lived in, cared for. It has a door you would use, a swept threshold, a
lamp niche, a yard thing (olive, fig, vine or pots), and smoke-darkened lime over the hearth vent. It is never a
shrine, a ruin, a store or a landmark, and never grander than its neighbours. Section 8 says how it changes.

**Everything else.** The rows marked [READING] are in DECISIONS. The rest are [PROPOSAL].

| On the real map | On the island | Tag |
|---|---|---|
| Houses, attached or detached | Village houses, mostly. Some may be a workshop, a store or a roofless shell | PROPOSAL |
| Big buildings (stores, offices, warehouses) | "Barns, boat sheds, storehouses, walled yards". Rooms round a court, never one giant house | READING |
| Long buildings (schools, strips) | Net loft, rope walk, long open shed on timber bays | PROPOSAL |
| Places of worship, and a few odd lone buildings | A small, old, overgrown shrine, part-ruined, on the mapped outline | READING |
| Shops, cafes, fuel stations, clinics | Potter's, dyer's, oil press, lamp-oil store, herb court: open fronts, benches, jars | PROPOSAL |
| Main road | "An old processional way or a dry stream bed" | READING |
| Street, alley, footpath | A worn track (3 to 4 m of wear in the real width, rocky verge beside it); a stepped foot path | PROPOSAL |
| Car park | "A misty meadow with a standing stone" | READING |
| Turning circle | "A threshing floor" | READING |
| Roundabout | "A grove" | READING |
| Drain, culvert, ditch | "A stream" | READING |
| Park, green | Common pasture or an old grove | PROPOSAL |
| Sports pitch, playground | Drying ground, fallow terraces, a field of low walls | PROPOSAL |
| Pool, pond, reservoir | Cistern, spring pool, with steps worn down into it | PROPOSAL |
| Cemetery | A field of small, plain, leaning stones in long grass | PROPOSAL |
| Railway, power line | An old causeway or a line of boundary stones on the same line | PROPOSAL |
| Fence, hedge, wall; bridge; water | Drystone wall, part fallen; stone slab bridge; water, all in the same place | PROPOSAL |
| Mapped tree | A tree in the same place: olive, fig, cypress, oak, plane by habitat | PROPOSAL |
| Past the mapped edge | Shore and sea on every side; crag, far isles, mist | READING |

**Rules for interpreting.**

- **Keep the footprint, change the nature.** A player must be able to point at a shrine and say which real
  building it is.
- **Humble first.** In any stretch, at least 8 in 10 buildings are plain village things. Strange ones are rare
  enough to be found. "The village you live in" is "humble of origin" [OWNER].
- **Shrines:** a few, small, old, and "where it makes sense" [OWNER]: at a street end, on a rise, by water, at a
  crossing. Never two in one frame [PROPOSAL]. No pediments with crisp painted bands; no colonnade longer than a
  porch. They are closed or roofless, and their purpose is never shown.
- **Roofless is allowed.** An unloved real building can be a shell with a tree in it. It is still a building.
- **The same building is the same thing for every player and every visit** (stable feature id and seed).
- Statues are allowed [READING: "no people" means no animated people]. Our proposal: only at shrines, worn
  faceless with age, at most one in a frame.

## 7. Composition: what a great frame here has

[PROPOSAL, built on the Market and Ink-Lane references and the Fable grey-pass review.]

1. **A near thing that frames:** an overhang, a trunk, a wall edge, dark and close on one side.
2. **A worn track that leads** the eye in and out of sight, never straight down the centre.
3. **Ground you could walk on** fills about 45% of a street frame and is the most worked surface in it.
4. **Three depths in the air:** near and clear, middle and softened, far and nearly lost.
5. **A closed end:** crag, sea, far isle or mist bank. Never bare flat ground running to a horizon line.
6. **One dark doorway** or deep shade that you want to enter.
7. **One mystery:** something half hidden, half grown over or not quite explained. One, not five.
8. **One accent of colour** at most, small.
9. **Quiet sky.** The sky is the rest in the frame. Drama there is saved for charged air.
10. **Big, simple shapes of light and shade** that read at thumbnail size, with detail inside them.
11. **Signs of people, no people:** a jar by a door, a stool, swept ground, a propped gate.
12. **Nothing centred, nothing symmetrical, nothing repeated** in a way a ruler could find.

From above, the test changes: the village must read as roofs of different heights gathered along wandering
tracks, with growth pooling in the gaps, not as blocks on a board.

## 8. How time and wisdom show

"The game is about practice, learning, becoming wise. and then being challenged when you have enough skills to
meet the moment. your island is ambushed, there's a dragon, etc" [OWNER]. No play systems exist. This section is
about the look only, and all of it is [PROPOSAL].

**The principle: wisdom looks like care and age, never like wealth.** A wise learner's home is not bigger, taller
or more decorated. It is more settled into its ground. The home stays a humble home at every stage.

| After about | Your home | Your village |
|---|---|---|
| First days | Bare yard, raw lime patch, one pot. A first clumsy scald or two near the door | As found: dusty, part overgrown, shrines closed |
| A month | Threshold worn smooth. Herbs in pots. A water dish that stays full. Early scalds healing | A mended wall top. One path cleared. Others' first marks |
| Three months | A vine a real season long. A kept corner with moss and fern. A lamp in its niche at dusk | A spring running again. A terrace rebuilt. Scars and kept places in layers |
| A year | An olive visibly fuller. Lime with soft, even age. Deep shade. Few new marks: restraint | An old shrine half cleared, never fully. The village looks tended, and older |

- **Skill shows as fewer and finer marks.** A beginner's street is busy with scalds. A wise one's is quiet.
- **Practice leaves ordinary things:** stacked stones, bowls of water, a worn sitting place facing the sea.
- **Nothing resets.** Scars stay, growth keeps its real age, and shrines never give up their whole secret.

**Before an ambush from the sea (visuals only).**

- The charged air of section 3 comes on over minutes.
- The mist, always present, draws back from the harbour mouth and leaves one clear lane of dark water.
- The sea goes flat and the wrong colour. The far isles, usually lost, stand sharp and near.
- Every lamp niche in the village is dark. Stall cloths hang dead. Doors that stood ajar are shut.
- No ships are drawn until the owner decides how others appear. The clear lane is the threat.

**Before a dragon (visuals only; the creature is not designed here).**

- The mist lifts off the high crag alone, and the crag stands hard and dry against a brass sky.
- Light warms and thins as if through smoke, with no smoke: lit plaster drifts toward 214,186,140.
- Shade loses its coolness. Wet stone dries pale from the top of the island downward.
- A fine pale ash-coloured dust lies on the lee side of stones and roofs on the crag side of the village.
- Growth on the crag side holds still and looks a season drier than the rest.
- One huge, soft-edged shadow may cross the mist once, slowly. Nothing else is seen.

Both use only light, mist, colour, wetness and stillness, so both obey section 4. What follows them, if the
moment goes badly, is section 9.

## 9. Breaking, changing and healing

"You must remember that everything in this world can be demolished, that magic can change so many different
things" [OWNER]. So every piece is built to be broken, and the broken thing must be as true and as beautiful as
the whole one. The laws and numbers below are [PROPOSAL].

**Six laws of damage.**

1. **Damage has a cause and a direction.** Fire climbs and leans with the wind. Water runs downhill and leaves
   its load where it slows. A wall falls away from the push. A frame must let you read which way it came.
2. **Nothing vanishes.** What falls lies somewhere. A rubble heap holds about 1.3 times the volume that is
   missing, spreads 0.6 to 1 times the fallen height, and throws its biggest stones furthest.
3. **Things break along how they were made.** Walls step down along their courses. Timber splits along its
   grain. Pots break into curved shards. No clean cut, no straight crack, no round crater, no sliced mesh.
4. **The inside is a different colour.** Fresh-broken limestone is paler (about 222,212,196). A wall core is
   earth and small rubble. Split timber is honey inside the grey. Fresh damage is the brightest thing nearby.
5. **The outline stays.** A demolished mapped building leaves its footing and its heap inside its real outline.
   The map stays true and the player can still name the building.
6. **Ruin has ages.** *Fresh:* sharp, pale, dust on everything within a few metres. *Settled* (weeks): rain-washed,
   dust gone, first weeds in the heap. *Old* (months): softened, grown over, part of the place. The old stage
   is what the shrines already are. Time is real time and never runs backwards (section 4).

**How each thing breaks, burns, floods, overgrows, turns and heals.** "Turns" is what magic does to it: tended
first, forced second.

| Thing | Breaks | Burns | Floods | Overgrows | Turns | Heals |
|---|---|---|---|---|---|---|
| Lime on rubble wall | From the top and beside openings, in steps; fan of rubble at the foot | Lime goes pink-grey (200,170,160) and flakes; soot fan above each opening | Dark band to the water line, pale silt edge on top, lime gone below | Caper and fig in the breach, then ivy, then a tree | Stands truer / powders to the rubble | Re-set stones a shade off; a lime patch bright for a season |
| Timber | Long splinters; hangs by its last fibres | Chars in small squares (52,46,42), thins to points; ends survive in the wall | Swells, lifts, lodges as drift on the upstream side | Moss, then rot from the foot up | Sound and silver / warped and twisted | New pale wood spliced beside old grey |
| Earth or tile roof | Sags, then falls inward; joists left like ribs | Falls in; floor of ash and tile | Earth washes down the wall face in streaks | Grass and a fig on the roof | Sheds water well / cracks like dried mud | Fresh earth, a darker patch |
| Track and ground | Ruts, slumps at soft edges | Black one season (38,34,32), then the greenest patch of the year | Gullies; a fan of gravel where the water slowed; silt (150,138,120) | Narrows from both edges | Firm and drained / scalded pale | Feet wear it back |
| Olive, fig, vine | Limbs tear and hang | Scorched crown; shoots from the base next season | Stands; silt skirt and wrack in the forks | Suckers, deadwood, ivy | A season ahead / dead and grey, standing | Slowly; the scar stays in the trunk |
| Cypress, tall grass, scrub | Snaps or flattens one way | Goes fast; cypress dies standing, black | Flattened downstream, combed like hair | It is the overgrowth | Fuller / leaning away | Grass first, always |
| Jars, cloth, baskets | Shards that stay for years; cloth tears along the weave | Cloth gone, hems left; clay blackened but whole | Carried and dropped along the wrack line | Half buried, a plant growing through | Holds clear water / crazed and dry | Not at all: replaced, and the shards remain |
| Shrine stone | Topples in whole blocks that lie where they fall | Does not burn; blackens and spalls at the edges | Stands; weed and silt to the line | Already half taken | Moss and seep / glazed and cracked one way | Blocks are too heavy to clear; growth softens them |
| Shore and sea | Rock falls leave a pale face and a boulder apron | Driftwood only | Its own element; storms move the wrack line | Weed, lichen in the spray | Calm in one cove / flat and wrong | The next tides |

- **Fire is real and black; a scald is pale and dry.** The two never look alike. Black scorch means real fire.
- **Flood is read by its line.** One level line of silt and wrack across every wall, trunk and stone it reached.
  That line is the one place where a dead-level line is right.
- **Damage obeys section 2 and section 3.** A ruin still sits in the earth, and soot, char and silt stay inside
  the palette. No orange embers left glowing for days, no green slime, no purple rot.
- **Beauty test:** a broken wall must show more of how it was made than the whole wall did.

## 10. Growing, drifting far, and coming home

"You must grow with this game, go on missions, etc. you might start at your home but drift far from it
eventually" [OWNER]. All of this is [PROPOSAL], and visual only.

**What grows with the player.**

- **How far you can see.** The Lull lets you see as far as you are ready to go. Early on, the far isles are
  lost in it. Later one stands out, then a chain. The world gets bigger in the frame before you ever leave.
- **Your home and village**, by care and age (section 8).
- **Your boat and your few things:** the same humble objects, more worn, mended and fitted to your hand.
- **Your traces:** kept places far from home, a healed scald on another shore, a cairn where you landed.
- Never: glowing gear, bigger houses, gold, a costume that marks rank.

**How the look changes with distance.** The laws of shape, magic and damage hold everywhere. Each step outward
changes at most two of these: the stone, the plant set, how the mist behaves, the temperature of the light.

| Ring | What is under it | How it looks |
|---|---|---|
| 1. Your street | The real map, exact | The most detailed and most lived-in place in the world. The calm palette of section 3 |
| 2. Your village | The real map | Humble, known, tended. Shrines rare |
| 3. The far side of your island | The real map, further from home | Remembered less clearly: more roofless shells, more growth, fewer lamps, older stone. Outlines stay true |
| 4. The channels | Nothing | Mist, dark water, sea stacks. The Lull is thickest here. Sight is short |
| 5. Other learners' islands | Their real map | Their own neighbourhood, dreamed. Same laws, their own stone and light |
| 6. The unmapped isles | No real map at all | Older and stranger with distance. See below |

**The unmapped isles.** With no map beneath, "nothing built where the map has none" cannot apply. The rule that
replaces it: a built thing stands only where the ground gives a reason (water, shelter, a landing, a high place),
and settlements there are fewer, smaller and emptier than home. Each isle is named by its stone, for example:

- **Dark isles:** grey-black rock (70,68,70), black sand, heavy low mist, pale lichen as the only bright thing.
- **Red isles:** ochre earth and rock (168,110,82), warm haze in place of mist, thorn and dry grass.
- **White isles:** chalk-pale stone (226,222,214), hard light, almost no growth, long blue shadows.
- **Wet isles:** green-grey stone under moss, rain most days, ferns and oak down to the shore.
- **Drowned isles:** walls and steps going down into clear shallow water; the flood line law at full size.

Strangeness rises with distance, in shape first (bigger rock forms, older and larger ruins), in colour last.
Even the furthest isle obeys the saturation limits and the cliché limits.

**What home feels like when you return.**

- **You see it first from the water, through mist,** and the first thing you see is your own lamp, lit. (The
  lamp burning where nobody is.)
- **It is the warm pale one.** After dark, red and white stone, the calm limestone palette reads as rest. Home's
  palette is the neutral of the whole world, so nothing far away may borrow it.
- **It is smaller than you remembered,** because far isles have bigger forms. Home's scale never grows.
- **Real time has passed.** The vine is longer by the real weeks you were gone. There is dust on the threshold,
  leaves in the corner, a new mark of someone else's in the lane, an old scald grown over.
- **You bring one thing back:** a stone of the far isle's colour, set on the sill or in the wall. Over years the
  home's one accent becomes a row of small foreign stones.

## 11. Review sheet

Score every frame on each question from 0 to 10. **0** fails outright. **3** the problem is the first thing you
see. **5** passable at a glance, wrong when you look. **8** holds beside Market and Ink-Lane. **10** better than
the references. A frame **passes** with a mean of 8 or more and nothing under 6. Questions 11 and 12 are hard
rules: under 10 on either fails the frame. Write one line of evidence beside every score.

| # | Question |
|---|---|
| 1 | **Organic.** Does anything look digital, straight, awkward or out of place? (Run the section 2 checklist.) |
| 2 | **Earth.** Does everything sit in the ground, with wear, damp and drift where it meets it? |
| 3 | **Age and damage.** Can you name the cause and direction of every stain, sag and break? Is broken as true as whole? |
| 4 | **Growth.** Are plants and stones bunched where they would really be, with bare stretches? |
| 5 | **Material.** Do lime, rubble, timber and earth read as real at 1:1 scale, with no tiling or swatches? |
| 6 | **Light.** Do the patches match the anchors for this hour and weather? Is shade the right temperature? |
| 7 | **Air.** Does the mist or haze have depth, at least three layers, and a closed end to the view? |
| 8 | **Humble.** Is this a humble village? Is anything too grand, too clean, too decorated or too many? |
| 9 | **Mystery and charge.** Is there one thing you want to walk toward, and a sense that something is held back? |
| 10 | **Frame.** Does it have the near frame, the leading track, the dark doorway and big simple shapes? |
| 11 | **Map truth (hard).** Is every built thing on a mapped building, every street in its place, your home a home? |
| 12 | **Our own, and clean (hard).** No people or animals, no cliché from section 4, nothing borrowed, no snow unless real? |

**First use, 2026-12-22, the three `mist3` look frames (market, roof, coast).** One reviewer, no second opinion.
They do not pass. Weakest answers: question 8 (crisp painted frieze bands on a tall block and a pedimented
colonnade survive from the palace direction the owner has since dropped), question 1 (long ruler-straight
parapets, flat wall planes and box massing fail checklist lines 1, 2, 4 and 15), question 7 (the mist is one
even veil; the sea reads as flat tiled patches from the coast camera) and question 4 (ground is mostly empty,
with growth as small isolated tufts). Strongest: the timber gallery, the buried stones and the crag as a closed
end.

## 12. Open questions for the owner

Each has our recommendation. Until answered, the matching rules above stay [PROPOSAL].

1. **The myth and its names** (the Lull, the Settled Isles, tending, forcing, scald, kept place). *Recommend:*
   adopt the idea that the mist remembers your neighbourhood, because it explains every hard rule from inside the
   world. Treat the names as working names until someone checks them against existing books and games.
2. **How other players appear.** Already open in DECISIONS. *Recommend:* traces only: their marks, their kept
   places, a lamp lit in their window. It keeps "no people", keeps the mystery, and is new.
3. **How far magic may go.** "Magic can change so many different things" is decided; its edge is not. *Recommend:*
   the one law of section 4 (any state, no new kind of thing), the pale scald for a failed working, and the
   starting limits there (six weeks to heal, 3 marks per cell). To decide: may another player's forcing damage
   your own home? *Recommend:* only inside a shared world you chose to open.
4. **Real weather and time driving the island.** *Recommend:* yes, by default, with sea mist as the fallback.
   It needs the player's rough location and a weather service, so it must respect the privacy rules.
5. **Who owns the charged air.** *Recommend:* keep it for the island's own events and great workings, so it
   always means something. A real thunderstorm gets rain and dark sky but not the turned-over values.
6. **Mist against clear light.** "Lots of mist" is decided; the share is not. *Recommend:* mist somewhere in every
   frame, and through the streets on about two real days in three.
7. **What a demolished mapped building becomes.** *Recommend:* a ruin inside its real outline that ages by
   section 9, and that may be raised again only on that outline, so the map stays true for ever.
8. **The unmapped isles.** With no real map beneath, the hard rule about buildings has nothing to hold on to.
   *Recommend:* the rule in section 10 (build only where the ground gives a reason; fewer and emptier than home),
   and allow grandeur there only as ancient ruin, so "no palaces" stays true of every lived place.
