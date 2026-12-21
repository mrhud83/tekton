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
