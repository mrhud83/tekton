# Tekton: fresh start (handoff from the Layr thread)

You are starting a new repo, **tekton**. Its goal is a world generated from real map data that opens at the player's address and turns their neighbourhood into a mythic Aegean / Late Bronze Age city. The quality target is far beyond the Layr prototype: much more detail, pushing what the hardware can do.

The final product is a native iPhone app. The Layr repo (`mrhud83/layr`) stays as the archive and reference. Read code from it; don't copy its visuals.

## Confirm with the owner first
1. **Engine.** The recommendation is **Unity on the Mac now**; Xcode is needed only for deploying to the phone, and the owner is waiting on an admin update for it. Assets come from Blender. Map data goes through a small **Node tool** that turns an address into a world description file Unity reads. The alternative is staying in three.js for quick sharing, with a lower ceiling: the Layr web build was "extremely slow" on the phone.
2. **Look target** (settled 2026-12-21 as Market + Ink-Lane, see docs/DECISIONS.md). The earlier direction:
   - painted and illustrated at every distance, like a Miyazaki / Ghibli background;
   - gritty, very textured, stylised;
   - organic hand-drawn ink lines;
   - no paper texture (photo scans now allowed: see docs/DECISIONS.md);
   - magnificent from a distance.

   Astra (ChatGPT, the art director) leaned toward "cinematic realism". Settle this before building.

## Method (agreed)
1. **One hero street** of about 60 m at the owner's home location, brought to final quality first: walls, steps, doorways, a shrine, plants, ground, light and haze.
2. **A real modular part kit** with fixed sizes:
   - walls with thickness and worn corners;
   - stairs, column porches;
   - flat roofs with parapets, doors, shutters;
   - olive and cypress trees, potted plants.

   Astra supplies painted textures and colour schemes.
3. **Fixed comparison frames:** street level, 60 m and from above, compared side by side with Astra's concept comp after every change.
4. **Then the generator** places the kit across the whole map. Phone tuning comes after that: streaming, LOD, smoothness.

## Lessons from Layr (hard-won)
- **Judge by frames, never by tests.** Astra's Tekton branch passed 41 tests and "looks awful".
- **Look first, phone tuning second.** Optimising early locked in a weak look.
- **Textured boxes never read as architecture.** Detail has to be modelled.
- **Finish one place** before scaling to the map.
- **Distance matters.** Distant views need to be just as considered as close ones; the owner judges both.
- **Smoothness is a requirement:** "buttery smooth".

## Worth porting from Layr (read in `mrhud83/layr`, branch `claude/trusting-ramanujan-uhcx4c`, folder `games/world/`)

| What | Where | Notes |
|---|---|---|
| Map data: OpenFreeMap vector tiles, Terrarium heights | `src/tiles.js`, `src/corner/locate.js`, `tools/terrain.py`, `tools/prep.py` | address → tiles → scene; the core, engine-neutral |
| Land uses and named lines | `tools/uses.mjs`, `src/lots.js` | classify plots |
| Building roles (worship → sanctuary, medical → healing court, long → stoa), gates, coast, islands | branch `Tekton`: `src/corner/tekton.js`, `aegean.js`, `TEKTON.md` | keep the logic, drop the visuals |
| Street kinds; car parks → pastures | `src/corner/streets.js`, `lots.js` | |
| Wall line and gate choice | `src/corner/wall.js` | |
| Countryside: irregular fields, hedges, streams, no tiling | `src/corner/wild.js`, `hex.js` | hex tiling breaks repeats |
| Real sun path, sunrise to sunset; seasons from the date | `src/corner/main.js` (`dayBounds`, `dayAt`), `season.js` | |
| Shadows fitted to the visible ground | `src/corner/shadowfit.js` | |
| Organic ink lines: generator-authored strokes, wobble, taper | `src/corner/inklines.js`, `ink.js` | port as a URP shader |
| Interior: two-floor home, rooms and furniture from the outline, editable | `src/corner/interior-gen.js`, `furniture.js`, `interior.js` | |
| Location marker: dot plus engraved rune ring, customisable | `src/corner/ring.js`, `marker.js` | |
| Player editing and persistence | `src/corner/edit*.js` | |

The test sample is Old Town Alexandria: `data/old-town.json`, 38.8048,-77.0469.

## Bigger vision (design for it, don't build it yet)
- The world is the board for many games, IRL and virtual: Capture the Flag, Zombie Apocalypse, Wander. Challenges and rewards; it grows and evolves.
- Each player's changes persist, including in worlds they invite friends into. Open world, a private world, or a shared world with friends.
- Deep customisation: building, interiors, trading and selling.
- Businesses can build branded stores in the setting.
- Architectural rules: nothing floating, stability feedback. Treehouses, communes and farms.
- Big maps, so keep the world description light and chunked.

## Owner rules (hard)
- **Address and home data:**
  - Render frames at the owner's own address. The home scene, its coordinates and the street name never go into the repo, a push or any outside service. Renders of it go only to the owner.
  - Before each commit, check that the staged diff doesn't contain the owner's street name. Ask the owner for it and don't write it down anywhere.
  - Repo tests and samples use Old Town.
- **Scene content:**
  - Don't put buildings where the map has none.
  - No people or animals.
  - No visible tiling.
  - Snow only if it's really snowing.
- **Art:** original only. Take methods, never assets, names or layouts from existing games or films. Keep a licence manifest (CC0 or original).
- **Process:**
  - No PR unless the owner asks.
  - Never force-push.
  - Confirm before outward-facing actions.
  - Report what was verified and what wasn't.
