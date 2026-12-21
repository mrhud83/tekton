# Fable review: material family (2026-12-21)

Reviewer: an agent on the Fable model, judging 11 Poly Haven contact sheets, 24 full-resolution diffuse maps and measured mean albedos against Market.png and Ink-Lane.png. Nothing was lit in an engine. The picks are in `chosen.csv`.

**Verdict: No, Poly Haven alone does not reach Market.** Stone, cliff, timber and roof are usable after grading. The three surfaces that fill most of the Market frame must be authored:
- **Lime render:** an authored 3 m lumpy trowel height and normal map, with stucco as micro-detail, and a height-blended lime-over-rubble shader driven by vertex weights, with ochre splash and base dust.
- **Worn road:** real slab meshes sunk into the dust, not a tiling paving texture.
- **Pale dust:** a graded scan, or ambientCG / Fab if grading flattens it.

Also authored: timber end grain, and possibly a plain-weave linen.

**Family anchor:** warm pale limestone, R minus B of about 28-45, low saturation. Target albedo sRGB: plaster ~208,196,180; dust ~180,160,138; stone ~165,150,128; timber ~85,70,60.

**Risks**
1. Too dark and orange (Poly Haven dirt averages about 146,111,76). Lock the albedo targets and check each graded mean.
2. Plaster reading as modern stucco. Fix with macro lumps, soft non-planar walls and base staining.
3. Tiling and baked shadow or lichen. Fix with rotated variants, a world-space macro tint, lime overlay and corner stones, lifted blacks and green removed.

**Open question for the owner:** Market shows slab or tile eaves, but Materials.csv says packed earthen roof. Which governs?
