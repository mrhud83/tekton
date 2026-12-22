# The forces: one small simulation under everything

Design on paper, 2026-12-22. Nothing here is built, run or approved. Read `docs/WORLD.md` first; this file gives
its sections 4 and 9 (marks, damage, healing) a single cause. Companion: `docs/GAMES.md`.

Tags, as in WORLD: **[OWNER]** the owner's words, quoted. **[READING]** our reading of them. **[PROPOSAL]**
ours, unapproved. Everything not tagged in this file is [PROPOSAL].

**About the numbers.** Each number is tagged *measured*, *published* or *est.* (estimated). Tonight nothing was
measured (no code exists) and no outside link could be opened (the session's network refused the hosts tried), so
**no number here is measured or published: every one is an estimate** and is marked *est.* Section 9 lists what to
measure first and which published figures to look up before anyone relies on them.

## 1. What the owner asked for

- "everything needs a kind of simulation for all the basic forces" [OWNER]
- "everything in this world can be demolished, that magic can change so many different things" [OWNER]
- It "must be buttery smooth" on an iPhone, with no corny effects [OWNER].
- "we need to nail down the map and your home first" [OWNER]. So this is a design to build toward, not yet.

Our reading [READING]: one set of plain rules that fire, flood, growth and ruin all fall out of, so that a new
situation needs no new code and no scripted effect. Magic is then a hand on those rules, never a separate system.

## 2. The shared state

Two kinds of thing hold state: **cells** of ground and air, and **pieces** (anything with a stable id: a wall
face, a beam, a roof bay, a tree, a jar, a boulder). Every value is a small whole number, 0 to 255.

**Per cell (8 bytes est.)**

| Value | Means | Shows as (no meters, ever) |
|---|---|---|
| heat | Warmth above or below the day's air | Stone drying pale, mist thinning above it, char when extreme |
| wet | Water held in the ground or surface | Stone a third darker (WORLD section 5), moss line, seep |
| water | Depth of standing or running water | The water itself; the flood line it leaves |
| life | Living growth | Grass, drift, moss, one season ahead or behind |
| fuel | Dead dry matter | Straw colour, litter; after fire, black |
| salt | Salt and spent minerals | Pale crust, nothing growing: this is the scald of WORLD section 4 |
| load | Loose matter lying here: silt, ash, rubble | Heaps, silt fans, ash on the lee side |
| charge | How much the place is being held still | The held breath: dead cloth, glass water, standing mist |

**Per piece (8 bytes est.)**: heat, wet, life (moss, ivy, rot on it), **strength**, **weight carried**, char,
age stage, and a flag for what it rests on. A piece reads the cell under it and writes back to it.

**Air** is a third, coarse layer: wind (two numbers), damp and warmth. **Mist is not stored.** Mist is simply
where the air is damp and cooler than it can bear, so it appears and clears by the rules below.

## 3. The seven rules

Each rule is one line of arithmetic between a cell and its neighbours, or a cell and the piece on it.

1. **Gravity.** Water, load and unsupported pieces go to the lowest neighbour. A piece falls when the weight it
   carries exceeds its strength; what it carried passes to its neighbours, which may then fall too. Rubble comes
   to rest at a slope, not a pile.
2. **Heat.** Spreads to neighbours, rises into the piece above, and leaves faster in wind. Sun adds it to lit
   cells; shade does not. Drying costs heat; that is why wet things are cool.
3. **Fire.** A cell or piece burns when its heat passes a threshold that rises with wet. Burning turns fuel and
   life into heat, char and ash, and takes strength. It reaches further downwind and uphill.
4. **Water.** Standing water soaks in as wet. Wet creeps to drier neighbours and a little way up walls. Heat and
   wind dry it. Moving water carries salt and load and drops them where it slows.
5. **Wind.** Comes from the day's weather, bends round high ground and buildings, and carries heat and damp. It
   pushes on anything with area: cloth, crowns, a wall already weak.
6. **Growth.** Life rises where wet is middling, light reaches, salt is low and heat is mild. Roots hold earth
   together (ground strength up) and pry masonry apart (wall strength down). Life becomes fuel when it dries.
7. **Decay.** Strength falls where dead matter stays wet (rot), where salt wets and dries by turns (crumbling),
   and wherever heat or wet changes **too fast** (cracking). Decayed matter becomes load, and load feeds life.

Two things follow that matter more than any single rule:

- **Nothing is created.** Heat, water, salt and matter move and change form. Fire's heat was fuel. A heap is the
  wall that fell (WORLD section 9, law 2: "nothing vanishes").
- **Speed is what breaks things.** Rule 7's last clause is the whole difference between tending and forcing.

## 4. How magic pushes on the rules

"Magic can change so many different things" [OWNER]. Proposal: the player has **four acts**, and each is only a
hand on the seven rules. None plays an effect. If the state does not change, nothing is drawn.

| Act | What it does to the rules |
|---|---|
| **Gather** | Draws one value (heat, wet, salt, life) from the cells around toward the place you attend to |
| **Give** | Lets what you gathered go into a place, at the rate you choose |
| **Hold** | Raises charge: every rule runs slower there. Fire does not spread, water does not fall, a wall does not drop |
| **Turn** | Bends a direction for a while: where the wind goes, which way water leaves a cell |

- **Magic is conserved.** To warm a hearth you cool something else; to wet a terrace you dry a hollow. The
  player's first real lesson is to ask where a thing will come from.
- **Tending** is acting slower than rule 7 notices. The place takes the change as if years did it.
- **Forcing** is acting faster. The gap between what you asked and what the place could take is paid in that
  cell: wet and life drop to nothing, salt rises, strength cracks along one direction. That is a **scald**,
  exactly as WORLD describes it (pale, crusted, dead-standing growth), and it now has a cause and a size.
- **Hold is borrowed time.** Held water still wants to fall. Release it gently and it runs; let go at once and
  the whole debt arrives together. Charged air before a storm is the island holding its own breath.
- **Reach and amount are limited by the place, not by a bar.** A cell's charge can only rise so far; a dry hill
  has little wet to gather. There is no mana, no cooldown, no level.
- **A kept place** is where state has been brought into balance and left: middling wet, high life, sound
  strength. It persists because the rules keep it, and fades when they stop (WORLD: about three months).

## 5. What follows by itself

None of these is scripted. Each is two or three rules meeting.

- **Seawater puts out the fire and kills the garden.** The salt stays until rain carries it down and out.
- **Fire-setting.** Heat a boulder slowly, then give it cold water at once: rule 7 cracks it. The same act
  done carelessly to a house wall brings the house down. Black means fire, pale means forcing (WORLD section 9).
- **Burnt ground is next year's greenest.** Ash is load, char holds wet, salt is low: rule 6 does the rest.
- **You can lay a mist.** Gather heat out of damp air in a hollow and mist forms and pools downhill. Warm it and
  it lifts. A fire in mist cuts a clear column that can be seen from the sea.
- **A fig mends a slope and ruins a wall.** Planted in a breach it holds the bank this year and splits the
  footing in three.
- **Rain can bring down a roof.** Wet earth weighs more; a beam already rotted at the foot gives way.
- **Drying a wet wall quickly cracks it.** The kindest-looking working (drying a flooded house) is a forcing.
- **A backfire saves a village.** Burn the dry terrace on a still day and a later fire stops at the black edge.
- **A held stream is a weapon and a debt.** Whoever holds it chooses when it runs, and must be there to let go.
- **Wind through a lane** dries the cloth, feeds the hearth fire, carries the mist off the harbour, all at once.
- **Salt travels.** A scald uphill of a well slowly sickens the well. The cause is found by walking uphill.

## 6. Keeping it cheap on a phone

Everything in this table is *est.* and unproven. The point is the shape: small grids, slow ticks, most of the
island asleep.

| Layer | Size (est.) | Step rate (est.) | Notes |
|---|---|---|---|
| Near ground | 1 m cells, 128 by 128 round the player: 16,384 cells, about 130 KB | 10 per second, half the cells each tick | Slides with the player in 16 m jumps |
| Island ground | 8 m cells; a 2 km island is 256 by 256: 65,536 cells, about 520 KB | 1 per second | Always present; near grid is refined from it |
| Air | 16 m cells, 3 heights: about 47,000 cells | 2 per second | Wind, damp, warmth; mist drawn from it |
| Awake pieces | At most 256 (est.) | 10 per second | All others asleep at zero cost |
| Far isles | No grid | None | State by formula from time away |

- **Sleep.** The ground is cut into 16 by 16 cell tiles. A tile whose values changed by less than one step in
  the last tick sleeps. A waking neighbour, a working, or weather wakes it. On a calm day we expect well under
  a tenth of tiles awake (est.); a village fire is the worst case and sets the budget.
- **Budget.** Aim: the whole simulation under 1 ms of a 120 Hz frame's 8.3 ms on the oldest phone we support
  (est. target, not a result). The simulation steps on a background thread and never holds up a frame.
- **Time away is not stepped.** When the player returns after hours or weeks, growth, decay, drying and healing
  are advanced by formula from elapsed real time and the recorded weather, in a few milliseconds (est.).
- **Falling is ruled, then shown.** Which pieces fall, in what order, and where the heap lies come from rule 1
  on whole numbers. The tumble the player watches is a local flourish with no say over the result.
- **What the GPU does: only looking.** The state is uploaded as two small textures (near and island). Shaders
  read them for wet darkening, moss, salt crust, char, silt lines, bent grass, and mist density. No simulation
  runs on the GPU, because GPU arithmetic differs between phones and would break section 8.
- **What is drawn costs nothing new.** A burnt wall is the same wall with a different mask. Demolition swaps a
  piece for its pre-made broken self and a heap; pieces are already separable with stable ids [READING of the
  owner's direction recorded in the common brief].

## 7. What is saved

"The world is the seed plus a saved list of changes" [READING]. The forces add three things to that list:

- **Events**, in order: each working (who, where, which act, how much, which tick), each weather sample used,
  each test that came. This is the truth. It is small: a working is about 16 bytes (est.).
- **A snapshot** of the island grid and of every piece that differs from its seeded state, written when the
  player leaves. About 520 KB raw, far less packed since most cells are at rest (est.). It only saves replay time.
- **Marks that outlive the grid:** scars, flood lines, heaps, the age stage of each ruin. These are pieces.

The near grid is never saved; it is rebuilt from the island grid and the pieces.

## 8. Several players, one island

- **Whole numbers only.** No floating point in the rules, a fixed visiting order, and randomness only from
  `Rng.For` on stable ids and the tick. Then the same events give the same island on every phone.
- **Players send acts, not state.** Each phone runs the rules itself. A checksum of each awake tile is compared
  every few seconds (est.); a tile that disagrees is replaced from the host's copy.
- **Slowness hides delay.** Nothing magical is seen to change in under 4 seconds (WORLD section 4). So an act
  can be scheduled a few ticks ahead (est. 200 to 300 ms) and nobody feels the wait. The art rule and the
  network rule are the same rule.
- **Visiting when the owner is away.** A visitor's acts are appended to the island's event list with their
  tick. Two acts on one cell in one tick are applied in a fixed order by player id.
- **Real weather is an input like any other.** It is sampled, written to the event list, and replayed from
  there, never read live inside the rules.
- **Limits.** Live play together is designed for 2 to 4 (est.). More can leave traces.

## 9. What to measure and look up first

1. *Measure:* cost of one tick of the seven rules on 16,384 whole-number cells on the oldest supported iPhone.
2. *Measure:* share of tiles awake on a calm day, in rain, and in a village fire.
3. *Measure:* packed snapshot size after a simulated month.
4. *Look up and link:* the display refresh rates of supported iPhones; the touch sampling rate; guidance on
   motion and microphone input for accessibility (see GAMES section 1). None is cited until checked.
5. *Test by eye:* does a wall wetted, dried too fast and cracked read as cause and effect with no words?

## 10. Weak points, said plainly

- **Seven rules may be two too many for a first build.** Gravity, heat and water with wet alone already give
  flood, fire-setting, mist and collapse. Growth and decay can come second; salt and charge third.
- **Collapse by rule may look stiff** against the organic standard. It needs the art to carry it.
- **"Conserved magic" may feel mean** to a new player who only wants to light a lamp. The answer proposed in
  GAMES is that small workings cost so little the debt is invisible; it has not been tested.
- **Eight values in a byte each is coarse.** Slow processes (a season of growth) will need fixed-point
  accumulators or they will not move at all. This is a known cost, not solved here.
- **This is not fluid dynamics.** Water is a height that moves downhill. Waves, splashes and smoke plumes are
  art, driven by the state, and must be judged as frames.
