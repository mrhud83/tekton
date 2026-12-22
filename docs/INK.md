# The painted and ink finish

A screen pass over the finished photographic frame, after mist, with one strength 0..1 (0 = the frame untouched).
Reference code: `tools/lookdev/ink.py` (`INK` holds every number below). Test buffers: `tools/lookdev/buffers.py`.
Target: the Ink-Lane reference (private). Judge it switched on and off over the same frame, in clear light and in mist.

## Inputs
- the frame (linear, after mist) and the mist's transmittance T (the mist pass writes it to alpha; 1 in clear air)
- world position (or depth + inverse view-projection), world normal, a material id (8 bits)
- per material, one of three ink classes: firm (default), rough (bark, rubble, land), soft (leaf, grass, reed)
- one tiling 3D value-noise texture (32^3, four unrelated channels), read at world positions

Everything hand-made is a function of **world position**, never of screen position or time, so dabs, wobble,
line weight and grain sit on the surfaces and do not swim when the camera moves.

## Pass 1: line mask (R8, full resolution). 5 buffer taps, 2 noise taps
1. `weight = 1 + 1.2 * (0.6 * n(p / 0.7 m) + 0.4 * n(p / 2.2 m) - 0.5) * 2`, clamped 0.15..2.2: swell and taper.
2. Centre = pixel + wobble: two noise reads at `p / 1.1 m`, +-1.2 px (at 960 wide; scale with resolution).
3. Four taps at centre +- `1.15 px * weight` in x and y. For each tap:
   - silhouette: the tap lies behind the centre's own plane by more than 4.5 % of its distance, and is farther.
     Drawn on the near side only, so there is one line and it sits on the object. Sky counts as far.
   - crease: `1 - dot(n, n_tap)` over 0.25..0.42, only where depth is continuous. Weight 0.8 (rough: 0.3).
   - material: id differs; drawn on the side with the higher id only. Weight 0.55.
   - if the centre or any tap is soft, nothing is drawn.
4. Break in light: `sun = smoothstep(0.3, 1.0, luminance)`; multiply by `1 - 0.35 * sun` and by
   `smoothstep(0.3 + 0.8 * sun, 0.7 + 0.8 * sun, weight)`: in light only the heavy stretches of a line stay.
5. Multiply by `exp(-distance / 60 m)` and by `T^1.5`: gone with distance, gone in mist.

## Pass 2: paint, then ink. 3 frame taps, 2 id/depth taps, 4 mask taps, about 8 RGBA noise taps
**Dabs.** Take the plane the normal faces most (ground: x,y; walls: the level axis and z). Dab length on the
ground is `7 px * metres-per-pixel / sqrt(|n . view|)`, snapped to a power of two; do the next steps for that
size and the next size up and cross-fade (`smoothstep(0.3, 0.7, fract(log2 size))`), so dabs keep their size
on screen at any distance without popping.
1. `u, v` = the two plane coordinates divided by dab length and width (length / 1.6). Bend both with noise
   about one dab large (+-0.75 dab) plus a slower drift on `v`, and shift each row by a hash: no straight sides.
2. The dab is `floor(u, v)`. Its middle in the world is known; turn that step into a screen offset with
   `ddx/ddy` of position (2 x 2 solve), clamp it to 11 px, and read the frame there.
3. Reject the read (use the pixel's own colour) if the id differs or depth differs by more than 6 %.
4. `rim` = distance to the dab's edge (0..1). Mix towards the dab colour by
   `lerp(0.6, 0.92, shade) * smoothstep(0, lerp(0.5, 0.2, shade), rim) * T * keep * strength`, where
   `shade = 1 - smoothstep(0.04, 0.45, luminance)` and `keep` drops to 0 when dab and pixel differ in
   luminance by 30..60 %. So: soft edges in light, firmer in shade; shadow edges, joints and texture survive.
5. Per dab (hash): value +-17 %, warm/cool +-3.5 %, both faded by `rim` and T. Where dabs meet, darken 5 %
   (light) to 10 % (shade).

**Grain.** `1 - 0.05 * (0.5 + shade) * (n(p / (1.2 cm * 2^floor(log2 distance))) - 0.45) * 2`, cross-faded
with the next octave. Then add `(0.012, 0.009, 0.006) * shade`: the darkest paint is warm, never black.

**Ink.** Read the mask with four bilinear taps (a small tent). Hatching, deepest shade only: stripes
`fract(dot(p, (0.62, 0.48, 0.62)) / 3.5 cm + noise)` inside noise patches, where luminance < 0.035, within
about 14 m, times T. `a = max(mask * 0.7, hatch * 0.32) * strength`, at most 0.9.
`colour = lerp(colour, (0.125, 0.072, 0.042) * (0.4 + 0.6 * sqrt(colour)), a)`: a warm brown stain.

## Notes for Unity
- URP renderer feature after the mist pass. Needs the depth and normals textures and an id: write the ink
  class into two spare G-buffer bits or a small extra target. On the lowest tier run pass 1 at half size.
- Sky is left alone (no position). Soft materials get paint but no lines.
- Not yet done here: lines under camera motion were reasoned, not filmed; test a walk for shimmer at the
  octave cross-fade and along thin lines before tuning further.
