# Architecture (Fable review, 2026-12-21)

Decided by an agent on the Fable model after reading the brief, the world format, the Old Town sample, the art brief, Market.png and Ink-Lane.png. Unity version advice is from knowledge and has not been checked against current releases. Nothing has been run in Unity yet.

## Render pipeline
- **URP on Unity 6.3 LTS** (6000.3.x, patch pinned in the repo). Forward+, linear, HDR, MSAA 4x. HDRP does not run on iPhone, and the frames must come from the renderer that ships.
- **Lighting that ships** (per-address worlds cannot bake GI in the editor):
  - one realtime sun at 46° elevation, frozen;
  - on desktop, cascades; on phone, one fitted, texel-snapped 1024 shadow map over 32 m;
  - sky fill from a small filtered sky as ambient SH;
  - sky visibility and warm ground bounce (5–8% of key) computed per vertex at generation time, by Burst raycasts against the shells.
- **Calibration only:** bake APV on the hero slice as ground truth, and tune the per-vertex approximation until doorway and under-stall shade match.
- **Not in shipping frames:** SSAO and contact shadows. Cavities live in vertices and the ground bake.
- **Haze and tone:** blue-grey aerial perspective in the lit shader, clear for the first 30 m. One tone curve, tuned to the `Daylight.json` patches.

## Painted finish and ink lines
- **One HLSL shader, `Tekton/Surface`,** that separates direct diffuse, indirect and specular.
- **Toggles:** the global floats `_TektonPaint` and `_TektonLine`. No keywords and no material swaps, so geometry, light, shadow and exposure are identical by construction.
- **Paint:** a soft 7-band staircase on direct-diffuse luminance only (15–25% mix), plus a 2–4% world-space triplanar brush modulation that fades with distance.
- **Lines:** a URP renderer feature after opaques that reads depth only.
  - It detects relative discontinuity against four neighbours, with slope and sky suppression.
  - Lines are 0.7–1.1 px, tapering to zero by 40 m, with world-space wobble.
  - Creases that depth misses are authored strokes in the trim atlas.
  - No normals buffer.

## Generation
- **Runtime C#, one code path;** the editor "build slice" command calls the same library.
- **`Tekton.Core`:** plain C# with no UnityEngine dependency (reader, plan, seeds, mesh builders into arrays), tested with `dotnet test`. A thin Unity layer uploads the meshes.
- **Stages:**
  1. A whole-place plan: frontage, party walls from `row`, and door, stair and socket reservations.
  2. 32 m render cells.
  3. Burst jobs, with uploads capped at about 2 ms per frame and an atomic swap.
- **Parametric C#:** shells with thickness, recessed openings with jambs and a room return, stairs, gallery, terrace roof, stall, field wall.
- **Blender kit:** headless scripts, exported as FBX with `_LOD0–2` meshes and `SOCKET_*` empties. It covers the olive, footing courses, stones, outcrop, jar, basket.
- **LOD bands** at 18, 65 and 250 m, then merged volumes, with 15% hysteresis. Solid geometry at every level.
- **Seeds:** `hash(featureId, worldSeed, purpose, slot)`, with separate streams for structure, wear, yard and vegetation. Overrides are keyed by building `id`.

## Fixed comparison frames
- **Cameras:** `frames.json` defines each camera by feature id, distance along the street, offset, height, heading and FOV, with sun, seed and exposure pinned.
- **Frames:** street at eye height (Market framing), reverse under the gallery, rooftop, 60 m, overhead.
- **Capture:** `Unity -batchmode -executeMethod Tekton.Capture.Run` renders paint 0 and paint 1 at 1672×941, plus a wireframe, into `private/frames/<commit>/`.
- **Comparison:** a Node sheet puts each frame beside Market or Ink-Lane, with patch medians. The eye, and a Fable review, is the gate.

## First steps
H means done headlessly in the repo; M needs the owner's Mac.

1. H: project skeleton.
2. H: `Tekton.Core` reader, seeds and plan.
3. H: slice picker.
4. H: parametric shells, with grey previews in headless Blender.
5. H: Blender kit scripts.
6. M: grey scene with the capture command.
7. M: walk the slice; fix depth, contact, collision and shadows.
8. H→M: scans, blends and macro variation; match Market.
9. H→M: paint and line feature; match Ink-Lane.
10. M: second seed, home coordinates, iPhone build.

## Risks to the look
- **Flat ambient.** Mitigation: per-vertex sky visibility and bounce, calibrated against APV.
- **Shells reading as boxes.** Mitigation: a grey-frame gate, batter, bevels, modelled footings and beam ends.
- **A card-free olive** too heavy or too costly. Mitigation: build it first.
- **Scan repetition.** Mitigation: macro variation, vertex blends, stochastic ground.
- **Line shimmer.** Mitigation: judge in motion at phone width.
- **The references are concept art with an invented citadel and sea.** A flat real street won't compose like Market. Mitigation: compare surfaces and light, not composition, and add ridges early so the haze has something to act on.
- **Desktop extras drifting the look.** Mitigation: frames use the shipping path.
