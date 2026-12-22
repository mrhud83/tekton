# The interface

A first design, 2026-12-22. Nothing from any earlier interface is reused. Everything here is a **proposal**
until the owner has seen it; the open questions are at the end. Prototype: `tools/ui/`. Frames: `docs/ui/`.

The owner: "do not reuse previous UI. this should feel like it's straight out of Wizard of Earthsea. Organic,
humble, but full of potential and magic"; "nothing should look like it was done by a computer"; "i hate any
feel of patterns or anything"; no corny things buzzing about. We take the feeling only: no name, picture,
wording or layout comes from those books or from any game or film.

| | | |
|---|---|---|
| ![first launch](ui/01-first-launch.jpg) | ![the island being made](ui/03-loading-roofs.jpg) | ![out of doors](ui/09-outdoors-bare.jpg) |
| ![indoors](ui/08-indoors-attending.jpg) | ![the leaf](ui/12-leaf.jpg) | ![who you are](ui/05-figure.jpg) |

## Principles

1. **The world is the interface.** Out of doors the screen holds the picture and one small ring. No bars,
   meters, markers, map or buttons. What you need to know, the place itself shows (`docs/GAMES.md`).
2. **Words, not widgets.** Where the game must speak it uses a sentence, set in type like a line in a book.
   A choice is a row of words; the chosen one is inked and underlined by a pen. There is no switch, slider,
   panel, icon set, rounded box or drop shadow anywhere.
3. **Made by a hand.** Every mark (underline, ring, torn edge, colour dab, the island drawing) is drawn through
   one pen that wanders, swells and runs dry (`tools/ui/js/pen.js`), seeded by what it marks, so no two are the
   same and none is ruled. Vellum is made to the size of the screen and never tiled.
4. **Quiet magic.** Attending adds nothing to the picture: the edges of sight draw in, the mist stops drifting,
   and the thing itself answers. Nothing glows, floats, sparkles, pulses or counts.
5. **Honest.** The loading page shows real stages and real counts. The first page says plainly what leaves the
   phone. Placeholders are labelled.

## Upright or on its side

**Recommended: design for upright, and never lock it.** Upright is how a phone is held in one hand, and the
game is walked with one thumb; it shows more of the lane ahead of the figure; and the written pages read as
pages. The room indoors and the chart are wider than tall and are better on the side, so turning the phone is
always allowed and works like turning a map. Nothing is fixed to an edge that turning would break: the ring
keeps to the thumb's corner, and the leaf comes from the foot when upright and from the thumb's side when
turned (`16`, `17`, `18` in `docs/ui`).

## The screens

| Screen | What is on it |
|---|---|
| **First launch** | Night sea, the island far off, one hearth alight. Four sentences: what the game will do, what it must learn, what leaves the phone. Two choices in words. |
| **The island being made** | A sheet of vellum on which the island is drawn in ink as it is built: first your own streets, close up, then the ground, the shore, each roof outward from home, trees, sea and mist, and last one rust ring round your hearth. Beneath it a written account, one line per stage, with true counts, and a plain estimate of the time left. If the network fails the page says so and keeps what is drawn (`20`). You may choose your figure meanwhile. |
| **Who you are** | A sketchbook page: a study of the figure in a doorway, the same figure as seen from above, and the choices as words and dabs of pigment: girl or boy, four ways of hair, its colour, four sets of clothes, the dye, skin. Changed later at the chest by your door. |
| **Indoors** | Your own eyes. Nothing on screen but the ring. |
| **Out of doors** | From above, your figure a little below the middle. Nothing on screen but the ring, which fades while you walk. |
| **The leaf** | Touch the ring: a torn leaf of vellum rises with what is on your mind (never more than two sentences, never a list of chores) and four ways on: the chart, who you are, how to touch the world, settings. |
| **Settings**, **How to touch the world** | Written pages. The way back sits at the foot, under the thumb. |

**The chart has no screen.** Drawing back from the figure goes on through the island to the chart, in one
movement that another piece of work is building. The interface leaves it alone: place names belong to the chart
and are lettered on it; the ring fades out as the ground falls away; the loading page ends on the same island
drawing, so the first descent to your door can be that zoom run backwards.

## Touch

| The hand | The game |
|---|---|
| touch a place | you walk there; a far place, quicker. Indoors, touch the door to go out |
| touch and stay | you attend to that place (the core act of `docs/GAMES.md`) |
| the pace of the finger while attending | slow tends, fast forces |
| trace along what is there | turns a thing that way |
| slide (indoors) | look about |
| two fingers together or apart | draw back towards the chart, or come down |
| touch twice and slide on the second touch | the same, with one hand |
| touch the ring | the leaf; touch anywhere off it to put it away |

A touch that moves is never taken for a stay. With "steadied" on, a stay may wander 22 points and takes a
little longer to begin. Every touch target is at least 44 points tall.

## Type

- **Old type** (default): IM Fell English for text, IM Fell Double Pica for titles: revivals of seventeenth
  century punches, uneven as cut. On screen it is given a slight bite, as ink into paper.
- **Plain letters**: Atkinson Hyperlegible, clean, no bite, no italics carrying meaning.
- Text 17 pt, notes 14.5 pt, titles 34 pt, words over the world 19 pt; four sizes: 0.88, 1, 1.2, 1.42.
- Lines are ragged right, never justified, never in capitals. Italic is for what is not chosen and for asides.
- All three are under the SIL Open Font License; files and sources are in `ASSETS.md`.

## Colour

Taken from the island, and few. `tools/ui/ui.css` holds the values.

| Name | Value | Used for | Contrast on vellum |
|---|---|---|---|
| vellum | `#e7ddc4` | pages, the leaf | |
| basalt ink | `#2a1e15` | text | 12.0 : 1 |
| faded ink | `#57493b` | what is not chosen, notes | 6.4 : 1 (measured on the page: 6.2) |
| rust | `#7c3016` | the pen's own marks: underline, ring, the line now being written | measured on the page: 7.0 |
| mist | `#f1ead8` | words and the ring over the world | on its shade, measured: 6.3 to 12.5 : 1 |

Ember orange is never an interface colour: it appears only where there is a fire.

## What is never shown

Bars, meters, numbers for health, skill, mana or progress; points, levels, ranks; a compass, a small map, a
marker over a door or a person, an arrow to follow; a clock, a countdown, a list of tasks; a spinner or a
progress bar; a badge, a banner, a pop-up; a shop, coins, an advertisement, a request to rate the game;
runes or invented script; a glow, sparkle, floating light or moving ornament; a button with a frame, an
icon in a circle, a panel, a tab bar; anything repeated as a border or a background.

## For every player

- **Size of the words**: four sizes; pages scroll and re-flow (`14`), words over the world re-wrap (`19`).
- **Contrast**: page text is 6 : 1 or better. Words over the world always lie on a soft shade and carry their
  own shadow; "firm" makes the shade much darker. A choice is never shown by colour alone: it is also upright
  against italic and underlined.
- **Less motion**: "gentle" (taken at first from the phone's own setting) holds the mist still, moves the view
  without easing, fades nothing slowly, and shows the island stage by stage with no moving pen.
- **One hand**: the ring, the leaf, the way back and every first choice lie in the lower half; the ring moves
  to the left thumb on request; no act needs two fingers.
- **Hearing and touch**: nothing depends on sound; whatever the hand is told by a tick is also shown.
- **Screen readers**: choices are real radio groups with spoken names, including the colours.
- **Dark nights**: "lighter, so I can see" (not built).

## The prototype

Plain HTML, canvas and script; no build step. Open `tools/ui/index.html` in a browser (it shows an upright
phone; add `?land=1` for one on its side), or go straight to a screen:
`index.html?screen=outdoors&at=baker&say=baker`. The top of `js/app.js` lists every switch.

    node tools/ui/make-sample.mjs     # packs samples/old-town into tools/ui/data/old-town.js
    node tools/ui/shots.mjs           # retakes docs/ui/*.jpg (Playwright Chromium, deviceScaleFactor 2)

The scenes are **placeholders painted in the browser**: the outdoor ground uses the Old Town sample's own
footprints, lanes and trees; the room, the night sea and the figures are drawn by the scripts. They are there
to give the interface something true to scale to sit on, and are not a proposal for the look of the world.

## Not proven

- Nothing has run on a phone: no real touch, haptics, sound, notch or frame rate. The tick in the hand is one
  line of code that desktop browsers ignore.
- Contrast over the world was measured on these misty frames only. Clear noon, snowless bright ground and
  firelit night each need measuring on real renders.
- The loading clock is acted (48 seconds). The stages are our reading of the build; the real pipeline must
  report its own, and its true time on a phone is not known.
- VoiceOver was not tried; only the roles and names were checked.
- The pen and vellum are written for a browser. In Unity they need writing again (a shader or baked strokes).
- Pace of the finger, tracing, and two fingers resting to raise the leaf are described but not built.

## Questions for the owner

1. **Upright first, turning always allowed**: is that right, or should the game be held on its side?
2. **The ring** is the only standing sign, and on the loading drawing it marks your hearth. The chart at
   present rings the harbour. Should the ring always mean home?
3. **The telling**: may the game speak at all in sentences over the picture ("The baker's oven is cold...")?
   If yes, how often? We propose: only when you stop, one or two sentences, and never an instruction after
   the first minute.
4. **The figure**: we assumed a real figure, seen from about 16 m of lane across the screen. Skin tone is
   offered though not asked for. Should the figure have a name?
5. **Another place**: with no service to look up an address, a place other than where you stand is given as
   two numbers. Is that acceptable for players, or should they point on a plain map?
6. **What the first page promises** ("nothing nearer than that leaves this phone") must be true of the game
   as shipped. Is it?
7. **The sky**: always the real hour and weather, with only "lighter nights" as a help? Or may a player choose?
8. **The old type**: is Fell the right voice, or too antique? A plainer old-style face is an easy swap.
9. **Waking at your own hearth** after the island is made, and choosing your figure while it is made: agreed?
10. **Other players** have no interface yet; it waits on how they appear.
