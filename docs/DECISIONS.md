# Decisions

| Date | Decision | Why |
|---|---|---|
| 2026-12-21 | **Engine: Unity (URP) on the owner's Mac.** Assets from Blender; map data through the Node tool in `tools/world`, which writes a chunked world description that Unity reads. Xcode only to deploy to the phone. | The Layr web build was "extremely slow" on the phone; native gives the ceiling the quality target needs. |
| 2026-12-21 | **Look: painted / illustrated at every distance.** Gritty, very textured, stylised, organic hand-drawn ink lines, no photo scans, no paper texture, magnificent from a distance. | The owner's standing direction, chosen over "cinematic realism". |
| 2026-12-21 | **The art brief in `docs/art-brief/` is adopted in Unity, not in Layr.** It was written for the three.js Layr Tekton branch; the owner kept Unity and this repo. | The engine decision stands; the brief's look, asset and slice specs carry over. |
| 2026-12-21 | **Look target replaced: Market + Ink-Lane.** Photographic late-morning daylight and real scanned surfaces first (Market.png), then a restrained painted finish and ink lines as an on/off toggle on the same geometry (Ink-Lane.png). Supersedes "painted at every distance, no photo scans". | The owner's choice on reading the new references. |
| 2026-12-21 | **Home location: the owner gives coordinates.** No address goes to a geocoder. Coordinates and anything built from them live only in `private/`. | The rule that the home address never reaches an outside service. Map tile requests still reveal the rough area (one z14 tile, about 2 km). |
| 2026-12-21 | **Bar for "done" on the look:** the frames match Market (photographic) and Ink-Lane (painted toggle) in light, materials, scale and finish at matching camera views, judged by a Fable review. The same must hold at a second real address and with a different seed: the same kit and material family, adapted to each building's real footprint size and role (house, row, stoa, agora, sanctuary). The generator must reproduce it anywhere. | The owner's direction. |
| 2026-12-21 | **Big decisions and look reviews go to a Fable agent**, whose verdict is used before committing to a direction. | The owner's direction. |

## The world is Homer's, as imagined (owner, 2026-12-21)

The owner: the world is "the world of the homer epics, the homer of our imaginations": "a fantastical
world rendered in incredible detail". Things "should be generally of the period but we don't need to
be historically perfect".

- "No people or animals" means no animated people. Statues are allowed.
- Carved stone, statues and grander pieces belong where an epic town would have them: sanctuary,
  agora, palace, citadel. Houses and lanes stay rubble, lime, timber and earth as in the references.
- The test is whether it feels Homeric and sits with the concept frames, not strict archaeology.
  Plainly modern things stay out.

## Palaces and temples on the big footprints (owner, 2026-12-22)

The owner: "perhaps there are palaces scattered about too where big buildings are. palaces and
temples. make sure to design them epically".

- The map's largest footprints become palaces and temples on an epic scale: colonnades, painted
  columns, great stairs, courts, terraces and upper storeys, statues and carved stone.
- They stand only where the map has a building, inside its real outline. Ordinary streets keep their
  humble houses, which is what makes the grand buildings read as grand.
- `Civic.cs` decides the kind by role, size and shape, and must do so anywhere on the map.

## Ancient Greece, not Troy (owner, 2026-12-22)

The owner: "we don't need to think of this as troy. this is ancient greece".

- The setting is ancient Greece broadly, still seen through Homer. It is not one city and not only
  the Bronze Age.
- Temples may have fluted colonnades, pediments, tiled roofs, marble and painted detail; stoas may be
  stone. Older terraced palaces with tapering painted columns stay in the mix.
- Ordinary streets stay as in Market: rubble, lime, timber and earth.

## Organic, nothing out of place (owner, 2026-12-22)

The owner: "if anything looks too digital or straight or awkward you need to adjust and make it feel
organic, natural. nothing out of place". Every frame is checked for this before it counts as done.

## Closer to the world of Earthsea (owner, 2026-12-22)

The owner: "we are adjusting the general idea to fit more with the world of earthsea".

Our reading, until the owner says otherwise:

- It blends with ancient Greece; it does not replace it. Market stays the bar for the streets.
- We take the feeling: an archipelago of many isles, small harbours and boats, sea light, mist and
  weather, weathered stone and timber, and a quiet sense of old magic.
- The world stays our own. No names, places, maps, characters, runes or scenes from the books, their
  illustrations or their adaptations.
- Fiction still lives beyond the map. The mapped streets and buildings stay true.

## Mist, closer to the land, and learning magic (owner, 2026-12-22)

The owner: "yes, lots of mist - resuse all the ancient greece to feel more in line with earthsea";
"everything is still closer to the land, more organic, more free....but with some magic here and
there"; "you are learning magic".

- This confirms the blend: everything built for ancient Greece stays and is reshaped to that feeling.
- **Mist is a main element**: over the sea, between the isles, in the hollows and drifting into the
  town's edges. The clear late-morning light of Market stays as a second weather, and it is still the
  light we calibrate materials against.
- **Closer to the land**: buildings grow out of rock and slope, roofs and walls follow the ground,
  paths wander, planting is looser and wilder. Mapped streets and outlines stay where the map has them.
- **Magic here and there**: rare and quiet, never a spectacle. Our reading: a faint light in the mist,
  an old standing stone, a lamp burning where nobody is.
- **You are learning magic**: our reading is that the player is a newcomer who slowly learns magic, so
  the quiet signs are things to notice and come to understand. The magic is our own design. The look
  comes first; no play systems are built yet.

## A humble village, shared with other learners (owner, 2026-12-22)

The owner: "you are in a humble greek-inspired village. fellow players are also experimenting with
magic for better or for worse".

- Home is a humble village. Palaces and temples are rare landmarks, kept to the map's biggest buildings.
- Other players share the world and their magic can go well or badly. Our reading: its results can
  leave marks on the place, so the look should allow for places touched by magic, good and bad.
- Open: how other players appear. The standing rule is no animated people. The owner decides later
  between visible figures and only the traces their magic leaves.

## An island, and mystery over grandeur (owner, 2026-12-22)

The owner: "don't worry too much about temples and the like. we are on an island in a fantasy world.
design them with an air of mystery - ancient, overgrown, perhaps. the more mysterious the better".

- The player's land is an island: beyond the map there is shore and sea on every side.
- This replaces "design them epically". Temples and palaces are low priority and rare; those that
  exist are ancient, part-ruined, overgrown and mysterious, and so is the citadel.
- The effort goes into the island, the village and the mist.

## What the game is about (owner, 2026-12-22): for later, the look comes first

The owner: "the game is about practice, learning, becoming wise. and then being challenged when you
have enough skills to meet the moment. your island is ambushed, there's a dragon, etc"; then "but keep
focusing on the look, that greek mythological/earthsea look".

- Long quiet stretches of practice, then a moment that tests what you have learned. Nothing of this is
  built yet; it only shapes the island: a harbour raiders could enter, crags and ruins a dragon could claim.
- Creatures and events will be our own designs. Our reading: a dragon is an exception to "no animals".
- The focus is the look: Greek myth and the feeling of Earthsea.

## Humble, charged with magic, and the map dreamed anew (owner, 2026-12-22)

The owner: "make the village you live in humble of origin. no palaces. just humble mysterious
temple-like structures here and there where it makes sense"; "this should all be about atmoshpere and
the feeling of magic electric in the air (but no corny things buzing around, i just mean the
asthetics)"; "be ultra-creative about transforming the map you have into the map you wish you had".

- No palaces at all. Big map buildings become humble village things: barns, boat sheds, storehouses,
  walled yards. A few small, old, mysterious shrines stand where they make sense, always on a mapped
  building.
- Magic is in the air, not in objects flying about: light, colour, mist, stillness, wet stone.
  Nothing hovers, sparkles or buzzes.
- Every real thing on the map becomes its island self: a main road an old processional way or a dry
  stream bed, a car park a misty meadow with a standing stone, a turning circle a threshing floor, a
  roundabout a grove, a drain a stream. Streets and outlines stay where the map has them, so players
  recognise their own neighbourhood.

## The great chart (owner, 2026-12-22)

The owner: "there should be an even larger map that is inspired by LOTR and Eathsea, the fantastical map".

- Beyond the home island lies a whole archipelago, shown as a hand-drawn chart. The player's
  neighbourhood is one small, humble island on it. We take the scale and wonder only; every name,
  coast and symbol is our own.

## Home is a home (owner, 2026-12-22)

The owner: "your home should be designed as a home, but all the other structures are up for creative
interpretation".

- The player's own building always reads as a humble, lived-in home on its real outline: door, hearth,
  stores, small yard. It comes from House.cs, never from the shrine or barn designs.
- Every other mapped building may become something stranger, as long as it stands where the map has one.

## Everything can be changed, and you travel far (owner, 2026-12-22)

The owner: "you must remember that everything in this world can be demolished, that magic can change so
many different things, and that you must grow with this game, go on missions, etc. you might start at
your home but drift far from it eventually".

- Every wall, tree and stretch of ground must be able to break, burn, flood, heal or be changed by
  magic, and stay that way. So the world is the seed plus a saved list of changes, never baked in.
- The player starts at home, grows over time, and goes on missions far across the archipelago. The
  generator must be able to build places with no real map beneath them.
- The look still comes first; nothing built now may rule this out.

## Order of work, forces and the journey (owner, 2026-12-22)

The owner: "yes, everything needs a kind of simulation for all the basic forces"; "while we also nail
down the look"; "the question is how we handle terrain and how far does your map go or should go. i
figure it's a starting point and over time you go out on your journey and sleep in different
environments perhaps"; "but we need to nail down the map and your home first"; "stop worrying about old
town, just use my address for now".

- First: the map and the player's home, together with the look. The owner's own home is the scene we
  design and judge by, kept private. Old Town stays only as the public sample for tests.
- Fire, water, wind, gravity, heat, growth and decay follow simple shared rules that magic pushes on.
- Proposal for terrain: real ground for one to two kilometres around home, then our own coast, so the
  map becomes one island. Beyond it, islands are generated from the seed as you near them. The size is
  to be measured on a phone.

## A whole world, every look a wonder (owner, 2026-12-22)

The owner: "an incredibly expansive island (make the world bigger than we've had it), with unbelievable
detail. The terrain should be accurate where you are but have mountainous regions far away as well as
the ocean surrounding the whole thing. the complete map should be a whole world essentially, just like
earthsea with many destinations and backstories. You will travel to most of them just like a novel. As
you progress in the story, you will be taken on an epic voyage. We will need a whole mechanics for
travel, first boat, then flying or something. We will need teachers, alleys, enemies, monsters, etc.";
"but the point is to make my humble origins feel incredible both in realistic detail and as if I'm
transported to Earthsea myself"; "make sure it's less generic and repetitive. every look around is a
wonder to behold"; on the chart: "incredibly tasteful, real, and straight out of a real illustration";
"nothing should look like it was done by a computer"; on play: "a range of ways to practice and
challenge others. a mixture of exciting games and more mindful challenges".

- The home and its lane get the most care. Every frame answers two questions: would you believe you
  could touch it, and are you carried off to an island where magic is real?
- No repeated pieces in sight of each other. Judge by turning a full circle at the doorstep.
- The chart follows the craft of the classic pen-and-ink fantasy-book map, with our own coasts, names
  and lettering. Destinations stay easy to move, rename or swap.

## Humble island style, true fog, all about mystery (owner, 2026-12-22)

The owner: "humble origins, do not feel stuck to the greek look"; "this should be all about vibes and
mystery and magic in the air"; "nothing fake. everything ultra real"; "capture the way fog really works
and how it interacts with light"; "must also have different weather patterns and times of day of course.
do not reuse previous UI. this should feel like it's straight out of Wizard of Earthsea. Organic,
humble, but full of potential and magic".

- The Greek manner is no longer a rule. We build our own island style: low rough stone, thatch and
  turf, driftwood, net sheds, smoke and moss.
- Fog takes light and shadow: it lies low, glows towards the sun, and walls and trees cast shadows in it.
- Later: dawn, noon, dusk, lamplit night, rain, storm and still fog, following real local time and
  weather. Any interface is designed fresh and nearly invisible; nothing from the earlier UI is reused.

## One continuous zoom (owner, 2026-12-22)

The owner: "You should be able to zoom out and out as you do the island comes clear and it smoothly
morphs into this larger handrawn map".

- There is no map screen. Pulling back from the doorstep rises over the lane, the village and the
  whole island in its mist, and the living picture becomes ink and wash until it is the great chart.
  Coastlines line up exactly at every step, so the island in the world is the island on the chart.

## Humble and never repetitive (owner, 2026-12-22)

The owner: "The streets and buildings should look humble and not repetitive."

- Each house and each stretch of lane is chosen with its neighbours in view, so nothing within sight
  is a twin. The choice comes only from map ids and data, so it is the same in any build order.
- Humble means low, small, hand-made and mended. A big mapped footprint reads as several small
  joined buildings and yards inside its outline. Lanes are worn tracks, not paved streets.

## A quiet volcanic island, a farming and trading town (owner, 2026-12-22)

The owner: "The reference is outdated a little now, though the quality holds. Your goal is a magical
island, in the air, though unseen and as real as possible. An ancient humble town, down to earth.
Farming, trading, a simple idilic" and "We are on a kind of volcanic magical island fyi".

- The Market picture now sets the bar for realism and richness only, no longer the subject.
- The magic is felt in the air and never shown. The island does not float (our reading of the words).
- The island is an old volcano, quiet but not dead: a great worn cone or caldera on the skyline, dark
  basalt, columnar cliffs, black sand, warm coves, rich green lower slopes with terraced fields.
- The town lives by farming, fishing and small trade: plots, hay, nets, walls, a trading corner. Work
  just laid down, nobody in sight.

## Trees and fire must look completely real (owner, 2026-12-22)

"Please make the trees look real." "Please make any fire light look completely real too."

- Trees are whole real models (CC0), one shared copy per variant, on every tree the map has.
- Firelight comes only from a fire: flames and embers with the colour of their heat. No glowing panels.

## Buildings first, few trees, all of it breakable (owner, 2026-12-22)

"Yes we don't need many trees. Make sure the buildings are fully real, real textured roofs, materials,
variety." "And remember, everything can be destroyed as well as magically rebuilt."

- Only trees that stand together in a copse are kept from the map, plus one great tree by the home.
- Roofs and walls use photographed materials at true scale; at least five of each in a street.
- A house is made of real pieces with thickness and stable ids. Breaking moves pieces; rebuilding by
  magic brings each one back to its place, because the build itself never changes.

## Every house has its own need (owner, 2026-12-22)

"Different houses should have different needs in your neighborhood. Medicine, lessons, food, tools, etc"

- "Not every neighbor": most houses are simply homes. A few have a calling: what they give and what they are
  short of (`Callings.cs`, 19 callings). The needs form a web, so one errand leads to another. The nearest
  few always hold medicine, lessons, food and tools.
- No markers over doors. The calling shows in what stands about the house.
- The player's own house has no calling yet: finding it is theirs.
- "You will meet and learn and be challenged by these different sources, and practice in your
  neighborhood" (owner): each neighbour is a teacher, a practice nearby and a test. See `docs/NEIGHBOURS.md`.

## 2026-12-22, morning: the look first, seen from above too (owner)
- "No let's nail the look": the look comes before a phone build.
- "Roofs should all be variations on thatched roofs? Or some wood, others thatch." Village houses are thatch in every
  age and state (fresh, old, mossed, part fallen), about a third weathered wood (split shakes or long planks), each piece
  real. No turf or slate on them. "And fix the weird tiled roof": wood is never a drawn pattern.
- "The ground doesn't look quite right where it's smooth and green": scanned sward and real blades, never a flat green.
- "Tree needs to realistically go into the ground": soil, moss and grass are heaped over a great tree's roots.
- "Make sure mist ends gradually": leaf and sky in one pixel each get their own mist; shafts have soft sides.
- "Let's see with less mist and more sunshine": weather `morning`.
- People and animals, replacing the earlier "no people or animals": "What kind of farm animals should we include? Will need
  to design the people who wander in this game. But they are sparse."
- The player: "there should be a walking/running figure of the user seen from above (but when inside, no). They need to have
  a girl and boy option, different clothes and hair options. Make this overhead view of the character super realistic
  without crashing our space. Or best to just be a magical indicator?" Outdoors the game is seen from above (camera
  `follow`), indoors through the player's own eyes. Our proposal, awaiting the owner: a real figure, not an indicator.
- Ground: "let's really get the terrain right", "i hate any feel of patterns or anything". Finely shaped round the home,
  through bent noise, with tussocks and a path worn from lane to door. "when wet, the dirt should feel wetter and darker.
  when dry, it should feel lighter, more like sand": each weather has a `wet` value that drives the earth's look.
- The mountain: "Make sure there is a huge mountain in the background somewhere. Needs to be just like Earthsea. Background
  needs to look majestic and realistic." The island's own volcano, near twice its old height, stands square in the view from
  the front door, bare rock above and green below, with cloud on its shoulders. No snow on it unless it is really snowing.
- Far houses are real houses (roofs, doors, windows, varied walls, ricks, wood stacks, fences), not plain boxes.
- The interface: "Way too wordy. Simplify. Make it feel real, organic." While the island is made there is "a smoky animation,
  mythical. With a short poem or wisdom that alludes to awakening." It ends by opening on the inside of the hut.
- The inside of the hut: `tools/lookdev/interior.py`, by the fire, looking out of the open door at the mountain.
- "figure out how your neighborhood fits within the later picture of the island. it should look naturally set up on the island
  at the foot of the mountain. some islands have bigger mountains or more mountains than others. make sure they're not all the
  same mountains."
- Around the village: "we also need to establish some basic designs within the neighborhood, like farm land, places for animals,
  humble markets, etc. there should also be remnants of an ancient mysterious past in certain places, some ancient temples
  falling apart here and there. deep mysterious places to explore." The ruins stand "just beyond the village", outside the map.
- Past the edge of the player's world: "it should say you have drifted off course and might be lost ... and give them the
  option to look over their home."

## The mountain, arriving, and the hut on a phone (owner, 2026-12-22)

- "There should be a way to eventually explore the mountain and the surrounding region. And to see your village from the mountain", "once you've climbed it with the mage". So the climb is a journey with the teacher, not open from the start.
- "The mountains need to render in full detail when you get there. Need to have a way to obviously render full detail wherever you are. Ok to reload if outside your neighborhood."
- "When loading into your home, you can have a bit of wisdom or mysterious ancient lines of text. The smoke should morph and into your current view."
- "Mobile view inside your home needs to look a lot more realistic. Find ways to optimize without sacrificing so much quality. Keep it humble and detailed."
- "We're going to need to see the real characters in this world." So the people who teach and trade are seen, not only heard. They stay sparse; the finest detail is kept for the player and whoever they are with, within a strict phone budget.
- "Will the actual game experience be fluid with plenty of fps." The aim is a steady 60 frames a second; unproven until it runs on an iPhone.

## Cities and shared buildings (owner, 2026-12-22; for later, not the prototype)

- "If you are in the same building and playing the game in the same world, one lives in the upstairs floor. If there are more than 2 people in the same building, they'll need to be to the buildings right or left." Always a building the map has. Open: a block with dozens of players.
- Cities: the owner agreed ("that works") to real streets and building shapes read as a crowded old harbour town, towers as stacked houses, terraces or rocky heights, full detail only near the player, mist beyond, some doors that open. To be proven on one real block first.
- Servers and multiplayer: "we can worry about it later, now is the poc prototype stage."

## The hut's size and rooms, and the order of work (owner, 2026-12-22)

- "Your hut is as wide and long as your house on the real map." The inside follows the mapped outline.
- "If it's a large house, you might need to have walls within it to break it up."
- What the owner is most anxious to see: "what this will really look like on my computer and phone. From the sky view up to the map view, and down to street view." Order: that live move; the hut on a phone, true to size and divided; farms and market; the old temple; the people; the first iPhone test once the move runs smoothly on a computer. Cities, multiplayer and servers come after.

## The sky view (owner, 2026-12-22)

- "I really need the sky view to look incredible. I'm worried the roofs will look too similar, the streets too repetitive and boring. Everything should have a variable and real world look to it. When we're up in the sky, feel free to add a soft cloud if that makes sense, birds flying by, etc." Birds in the sky view are therefore wanted: a few real ones, not decoration near the ground.
- "We should open with this sky view and a beautifully small indicator which shows where we are. We should be able to stylishly overlay the street names if we wish. We should be able to fly down to street view with a press."
- "The neighborhood should be organically fitted on the foothills of the mountain, close to the ocean. Your home should be somewhere in the middle of the neighborhood with plenty of room in all directions to look around."
- "We should be able to see dawn, noon, twilight and night all rendered." A sun slider if it is cheap enough; if not, four baked times.
- "Should be able to navigate using gestures identical to using a map on a phone or computer."
- The map credit is to sit somewhere out of the way, such as the help page. See docs/UI.md for what the licence asks.

## The staff (owner, 2026-12-22)

- "Also build an option in street view to take out your staff and use it as a firelight glow. And shoot incredible waving rays of magic into the distance." One press raises it and its warm light falls on what is near; a second sends the rays. Light in mist, nothing cartoonish.

## The village's outline (owner, 2026-12-22)

- "For the map, make sure the neighborhood doesn't just look like a circle or square - have it stretch a bit around the mountain and feel naturally spread out as it would in real life." Mapped houses and streets stay where they are; the outline decides which of them stand, long round the mountain's foot and toward the shore, thinning into fields and paths.
- "The sky view that morphs into the map should be a really awesome, beautiful and inspiring effect - stunning transition. The skyview should look like you are literally up in the sky." Real height, air and moving cloud; the land becomes ink in one continuous change, never a cross-fade.

## Illustrated styles, as a trial (owner, 2026-12-22)

- "While you are exploring the ultra realistic, can you show me what the inside and outside view from our hut would look like in a few different procedurally illustrated styles? I just want to see if there is something stylized that would bring out performance way up and allow for far more interaction and depth."
- "Make sure the style matches the genre perfectly while also being incredibly artistic and stunning, full of atmosphere, power, clarity, and force." The realistic look stays the direction until the owner chooses.

## The live look must meet the stills (owner, 2026-12-22)

- On the first live frames: "those images look extremely fake" and "why is there such a huge gap in quality?" The live street is judged beside a still of the same view until the two are close; light and fine detail are worked out ahead of time.

## Straight up, and a sky view that looks real (owner, 2026-12-22)

- "when you zoom out, you shouldn't spin or anything - you should go straight up". The view never turns by itself; only a hand or a press turns it. To keep the chart upright, the opening looks north and the invented mountain is laid to the north of home. No house moves.
- "the sky view does not look real at all". The live sky view is judged beside a traced still of the same view, as the street is.

## The sky view: detail, power, mythic (owner, 2026-12-22)

- "the sky view should have a lot more detail and power and mythic quality". It comes from scale, weather, light and old half-lost things, never from glow effects.
- "the neighborhood still an unnatural square". The village is long and bent along shore and mountain foot, thinned house by house, with no block or street grid to be read from above.

## Zoomed all the way out (owner, 2026-12-22)

- On a computer the whole map is in view. On a phone the title is centred at the top, with as much of the map as fits.
- The home isle need not be in the middle: near the top the map slides, barely felt, to its own full resting place. No tilt on the map: straight up and square to the screen.

## The piece of the real map (owner, 2026-12-22)

- "the map that you are automatically pulling shouldn't be a square but a section that makes sense for the island (which itself is procedurally shaped and terrained). Need to build an engine for this alone."
- "on the outskirts should be ancient temples, and other mysterious structures you can explore at some point". They are invented ruins beyond the last real houses, so they may stand where the map has nothing.

## The map grows as you do (owner, 2026-12-22)

- "maybe when you first start the game only a few islands are known to you, but as you grow in the game, the map gets bigger".
- How: the chart starts with the home isle and a few neighbours, and "all the way out" shows the whole of what is known, with the title. New isles are inked in when you sail to them or hear of them from a teacher or traveller; the sheet then reaches further. What is unknown is bare paper, never fog or a lock.

- On the island from above: "does not look good or stylized or detailed or mysterious", "looks incredibly generic". It gets a design of its own, chosen from three studies: a silhouette one could draw from memory, land that tells what happened, painted light between photograph and map plate.

## 2026-12-22: styles and closeness (owner)
- Of the drawn styles the owner likes ink, gouache and woodblock, not charcoal. Ink must have sharp lines, like a graphic novel.
- "Realism breaks down up close." A new style, painted light, works out every surface live, so it stays sharp at the wall. The owner's word on it so far: "Great", and keep pushing until there is no pixelation.
- For the real look: things nearer than about a metre may go softly out of focus, so the room a few metres off keeps its realism.
- Moving the phone may turn the view, as a choice.
- Owner's iPhone on the real hut page before the focus change: 59, 30 and 29 frames a second. The aim stays a steady 60.
- "Ink and the real look the best", then corrected to "painted light ... looks best": painted light and the real look are the two to push. No sharp corners in the real one, "as in the stone".
- Owner's iPhone on painted light: 25 and 28 frames a second at 533x1016. Each frame is now drawn smaller and the picture gathered finer; not yet measured on the phone.
- It must feel like the first person: your own hand and staff, weight in the step. The staff is held level to fire, "straight, not up". When the magic is let go, a wave may run out round you and the view may shake a little.
- Trees must look grown, "not 3d objects stuffed together". Animals must look real. Lines "buttery smooth and fine". No awkward straight lines.
- The island: the owner likes the broken crown (A) and the drowned ring (B), "go with what you think is best". Chosen: B is the home island, an old crater the sea came into by one door, a young black cone inside. A becomes a neighbouring island for later.
- The painted look (owner): "they look like filters instead of real incredible drawings... flickering, artifacting, and super lowres in the distance", "the scene itself is also very boring and unmytical". So: strokes that belong to things instead of patterns drawn over them, and a composed scene (looming mountain, sea light, sunken lane, old carved stones in use) instead of plain houses on a lawn. The same holds for the real one outside.
- The real hut (owner): "looks good but the fire looks fake. and i can't go outside". The fire comes from a solved flow; the outside is being built.
- One view first (owner: "very discouraged by the poor quality", "how can we really elevate the look, the mystique, the beauty"): the hut's doorway looking out at the mountain through mist, composed like a painting, from scans, light worked out ahead. Nothing is widened until the owner loves it. It must come from a kit and rules driven by the map ("procedural too so applies to anyone's neighborhood"), light bake included. The land is exaggerated: more hilly, rocky, dramatic.
- A second look to try on the real hut: realism with a very subtle hand-drawn touch, painted into the surfaces, never laid over the screen.
- The sky view (owner): the earlier project's overhead view was "sharp... a lot of detail and a sense of mystery". Take its method: open low over the roofs of home (some 60-120 m across), raking low sun with deep soft shadow, trees of real leaves, worn earth with litter and wheel ruts, smoke, haze in the light. Not its houses, tiles or timber: ours are thatch and stone. The patchwork of small fields goes.

## The hut's surfaces, and two drawn versions (owner, 2026-12-22)
- Owner on the live hut: stones looked afloat, surfaces smooth, the roof ugly, the pot pixelated; the new fire is better. Walls must be mostly stone, each stone pressed against its neighbours, with thin clay joints. Every surface carries scanned grain up close.
- Check every direction (up, level, down, and close to the walls) at full size before showing the owner the hut.
- Two drawn versions asked for as stills: the real room with a very subtle touch of paint and ink; and one that is nearly all line, with minimal paint and shade. Strokes follow the actual pieces (outline, facing, grain, light), never a filter over the picture.
- Proposed, not yet decided: move the hut into Unity as the first finished piece once its look holds.

## One kit, painted, from door to chart (owner, 2026-12-23)
- "Need to create a procedural system! With modular items and real paint": the village is raised live from the map by one kit (`tools/street`). Nothing is modelled by hand for one place.
- "Real is probably too heavy. Need to compress using paint": Paint is the main look, with "shadow and depth as dark as real". The Real button is gone; Drawing and Pencil stay.
- The climb is one unbroken move: street, rooftops, village, the whole island (the drowned ring), the pen chart. The chart shows the same island in the same place.
- Ways: "don't look so uniform, more variation, not necessarily roads. Dirt, rocks, etc".
- The fire round the island on the chart: "a thin fire that burns on the edges. As if a laser went around it. Very thin, incredible animation, subtle".

## A new direction: one small place, and a map to it (owner, 2026-12-23)
- "Let's go. Follow your advice." The flight over the village is replaced by a drawn, living map of the player's own neighbourhood. Press a chosen house and it lights; press again and you stand out front. Only the chosen houses are built in full. "That way we can really focus on the areas outside those places."
- "The map should translate from real maps", "match every house on the map". Every real house of the tile is placed; some stand hidden behind the nine chosen ones. The special nine are drawn larger than life.
- The map is in the style of the great chart, so that "when you zoom in this naturally appears". Things are shown by small solid ink marks on open paper ("Like this when it comes to representing things"). Few trees, paths and no streets, nothing random. The marks stand up as one leans in ("2.5d").
- "No text" on the map: a press lights a house, a second press goes there, and nothing is written. The volcano stays broad, "less tall".
- No names on the map. The key is closed until pressed, and lists the places; the chosen one lights up.
- "Fantasy, remember. Mystery fantasy epic. Earthsea." The home isle: a drowned crater with a huge volcano in it, bigger than anything else, with a wide open mouth. No bridge to it, no fire, no smoke, no door.
- No wall. One was tried round the town and then round the caldera; the owner: "Nevermind, no wall".
- Invented, not on any real map: the volcano, the isle's outline, the oldest tree and its stones, the bones on the shore. They hold no houses.
- Skies: "Just make the sky look real". Photographed skies, graded only, no lines: blue, cloudy, stormy, monster storm.
- Light: "accurate to this kind of place. You had it right before." The misty dawn still is the measure: soft overcast light, warm fire only in doorways, mountain darker than the sky.
- "I hope in the meantime you are building the assets and system we need!" And of the map: "way less important than the works we need to build". Next is the kit itself, not more map.
