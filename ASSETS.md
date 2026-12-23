# Assets and licences

Each asset gets one row: file, source (original or the site it came from), licence and author.

| File | Source | Licence | Author |
|---|---|---|---|
| `samples/old-town/` | OpenStreetMap via OpenFreeMap vector tiles | ODbL 1.0 (© OpenStreetMap contributors) | OpenStreetMap contributors |
| `samples/old-town/cache/` (height tiles) | Terrarium elevation tiles, AWS Open Data | per source (USGS public domain and others; see the AWS terrain tiles attribution) | Mapzen and data providers |

Scanned nature (cached outside git in `$TEKTON_ASSET_CACHE/polyhaven/<id>/2k/`, fetched by `tools/assets/fetch-polyhaven.mjs <id> --res 2k`; each has an `evidence.json` with URLs and hashes). Poly Haven's stated licence for all its assets is CC0 (https://polyhaven.com/license); files came through its API on 2026-12-22. Recheck the licence page before release.

| File | Source | Licence | Author |
|---|---|---|---|
| `polyhaven/stone_01` (model, 2k) | Poly Haven, https://polyhaven.com/a/stone_01 | CC0 1.0 | Dario Barresi, Rico Cilliers |
| `polyhaven/rock_07` (model, 2k) | Poly Haven, https://polyhaven.com/a/rock_07 | CC0 1.0 | Jenelle van Heerden |
| `polyhaven/rock_09` (model, 2k) | Poly Haven, https://polyhaven.com/a/rock_09 | CC0 1.0 | Jenelle van Heerden |
| `polyhaven/namaqualand_stones_01` (model, 2k) | Poly Haven, https://polyhaven.com/a/namaqualand_stones_01 | CC0 1.0 | Greg Zaal, Jenelle van Heerden |
| `polyhaven/boulder_01` (model, 2k) | Poly Haven, https://polyhaven.com/a/boulder_01 | CC0 1.0 | Rico Cilliers |
| `polyhaven/rock_moss_set_01` (model, 2k) | Poly Haven, https://polyhaven.com/a/rock_moss_set_01 | CC0 1.0 | Kless Gyzen |
| `polyhaven/rock_moss_set_02` (model, 2k) | Poly Haven, https://polyhaven.com/a/rock_moss_set_02 | CC0 1.0 | Kless Gyzen |
| `polyhaven/island_tree_01` (tree model, 2k) | Poly Haven, https://polyhaven.com/a/island_tree_01 | CC0 1.0 | Rob Tuytel, Rico Cilliers |
| `polyhaven/island_tree_02` (tree model, 2k) | Poly Haven, https://polyhaven.com/a/island_tree_02 | CC0 1.0 | Rob Tuytel, Rico Cilliers |
| `polyhaven/island_tree_03` (tree model, 2k) | Poly Haven, https://polyhaven.com/a/island_tree_03 | CC0 1.0 | Rob Tuytel, Rico Cilliers |
| `polyhaven/tree_small_02` (tree model, 2k) | Poly Haven, https://polyhaven.com/a/tree_small_02 | CC0 1.0 | Rico Cilliers |
| `polyhaven/searsia_burchellii` (tree model, 2k) | Poly Haven, https://polyhaven.com/a/searsia_burchellii | CC0 1.0 | James Ray Cock, Jenelle van Heerden |
| `polyhaven/searsia_lucida` (tree model, 2k) | Poly Haven, https://polyhaven.com/a/searsia_lucida | CC0 1.0 | James Ray Cock, Jenelle van Heerden |
| `polyhaven/pine_sapling_medium` (tree model, 2k) | Poly Haven, https://polyhaven.com/a/pine_sapling_medium | CC0 1.0 | Rob Tuytel, Rico Cilliers |
| `polyhaven/pine_tree_01` (tree model, 2k) | Poly Haven, https://polyhaven.com/a/pine_tree_01 | CC0 1.0 | Rob Tuytel, Rico Cilliers |
| `polyhaven/jacaranda_tree` (tree model, 2k) | Poly Haven, https://polyhaven.com/a/jacaranda_tree | CC0 1.0 | Rob Tuytel, Rico Cilliers |
| `polyhaven/forrest_ground_01` (ground scan, 2k) | Poly Haven, https://polyhaven.com/a/forrest_ground_01 | CC0 1.0 | Rob Tuytel |
| `polyhaven/leafy_grass` (ground scan, 2k) | Poly Haven, https://polyhaven.com/a/leafy_grass | CC0 1.0 | Charlotte Baglioni |
| `polyhaven/rock_face_01` (model, 2k) | Poly Haven, https://polyhaven.com/a/rock_face_01 | CC0 1.0 | Dario Barresi |
| `polyhaven/rock_face_02` (model, 2k) | Poly Haven, https://polyhaven.com/a/rock_face_02 | CC0 1.0 | Dario Barresi, Rico Cilliers |
| `polyhaven/namaqualand_rocks_01` (model, 2k) | Poly Haven, https://polyhaven.com/a/namaqualand_rocks_01 | CC0 1.0 | Greg Zaal, Jenelle van Heerden |
| `polyhaven/shrub_02` (model, 2k) | Poly Haven, https://polyhaven.com/a/shrub_02 | CC0 1.0 | Rico Cilliers |
| `polyhaven/shrub_03` (model, 2k) | Poly Haven, https://polyhaven.com/a/shrub_03 | CC0 1.0 | Rico Cilliers |
| `polyhaven/shrub_04` (model, 2k) | Poly Haven, https://polyhaven.com/a/shrub_04 | CC0 1.0 | Rico Cilliers |
| `polyhaven/wild_rooibos_bush` (model, 2k) | Poly Haven, https://polyhaven.com/a/wild_rooibos_bush | CC0 1.0 | James Ray Cock, Jenelle van Heerden |
| `polyhaven/weed_plant_02` (model, 2k) | Poly Haven, https://polyhaven.com/a/weed_plant_02 | CC0 1.0 | Rob Tuytel, Rico Cilliers |
| `polyhaven/fern_02` (model, 2k) | Poly Haven, https://polyhaven.com/a/fern_02 | CC0 1.0 | Rob Tuytel, Rico Cilliers |
| `polyhaven/nettle_plant` (model, 2k) | Poly Haven, https://polyhaven.com/a/nettle_plant | CC0 1.0 | Rob Tuytel, Rico Cilliers |
| `polyhaven/dandelion_01` (model, 2k) | Poly Haven, https://polyhaven.com/a/dandelion_01 | CC0 1.0 | Rob Tuytel, Rico Cilliers |
| `polyhaven/periwinkle_plant` (model, 2k) | Poly Haven, https://polyhaven.com/a/periwinkle_plant | CC0 1.0 | Amal Kumar |
| `polyhaven/flower_ursinia` (model, 2k) | Poly Haven, https://polyhaven.com/a/flower_ursinia | CC0 1.0 | Jenelle van Heerden, Rico Cilliers |
| `polyhaven/shrub_sorrel_01` (model, 2k) | Poly Haven, https://polyhaven.com/a/shrub_sorrel_01 | CC0 1.0 | Rico Cilliers |
| `polyhaven/tree_stump_01` (model, 2k) | Poly Haven, https://polyhaven.com/a/tree_stump_01 | CC0 1.0 | Rob Tuytel |
| `polyhaven/tree_stump_02` (model, 2k) | Poly Haven, https://polyhaven.com/a/tree_stump_02 | CC0 1.0 | Rob Tuytel |
| `polyhaven/pine_roots` (model, 2k) | Poly Haven, https://polyhaven.com/a/pine_roots | CC0 1.0 | Rob Tuytel |
| `polyhaven/root_cluster_01` (model, 2k) | Poly Haven, https://polyhaven.com/a/root_cluster_01 | CC0 1.0 | Jenelle van Heerden, Rico Cilliers |
| `polyhaven/dead_tree_trunk` (model, 2k) | Poly Haven, https://polyhaven.com/a/dead_tree_trunk | CC0 1.0 | Rob Tuytel |
| `polyhaven/dead_quiver_trunk` (model, 2k) | Poly Haven, https://polyhaven.com/a/dead_quiver_trunk | CC0 1.0 | James Ray Cock, Dario Barresi, Rico Cilliers |
| `polyhaven/dry_branches_medium_01` (model, 2k) | Poly Haven, https://polyhaven.com/a/dry_branches_medium_01 | CC0 1.0 | Rico Cilliers |
| `polyhaven/single_root` (model, 2k) | Poly Haven, https://polyhaven.com/a/single_root | CC0 1.0 | Jenelle van Heerden |
| `polyhaven/wooden_bucket_01` (model, 2k) | Poly Haven, https://polyhaven.com/a/wooden_bucket_01 | CC0 1.0 | James Ray Cock |
| `polyhaven/jug_01` (model, 2k) | Poly Haven, https://polyhaven.com/a/jug_01 | CC0 1.0 | Kuutti Siitonen |
| `polyhaven/mossy_rock` (texture, 2k) | Poly Haven, https://polyhaven.com/a/mossy_rock | CC0 1.0 | Rob Tuytel |
| `polyhaven/brown_mud_leaves_01` (texture, 2k) | Poly Haven, https://polyhaven.com/a/brown_mud_leaves_01 | CC0 1.0 | Rob Tuytel |
| `polyhaven/ganges_river_pebbles` (texture, 2k) | Poly Haven, https://polyhaven.com/a/ganges_river_pebbles | CC0 1.0 | Amal Kumar |
| `polyhaven/lichen_rock` (texture, 2k) | Poly Haven, https://polyhaven.com/a/lichen_rock | CC0 1.0 | Rico Cilliers |
| `polyhaven/cliff_side` (texture, 2k) | Poly Haven, https://polyhaven.com/a/cliff_side | CC0 1.0 | James Ray Cock, Jenelle van Heerden, Dario Barresi |
| `polyhaven/bark_platanus` (texture, 2k) | Poly Haven, https://polyhaven.com/a/bark_platanus | CC0 1.0 | Dimitrios Savva |
| `polyhaven/reed_roof_03` (texture, 2k) | Poly Haven, https://polyhaven.com/a/reed_roof_03 | CC0 1.0 | Rob Tuytel |
| `polyhaven/weathered_planks` (texture, 2k) | Poly Haven, https://polyhaven.com/a/weathered_planks | CC0 1.0 | Dario Barresi, Dimitrios Savva |
| `polyhaven/worn_mossy_plasterwall` (texture, 2k) | Poly Haven, https://polyhaven.com/a/worn_mossy_plasterwall | CC0 1.0 | Amal Kumar |
| `polyhaven/forest_leaves_02` (texture, 2k) | Poly Haven, https://polyhaven.com/a/forest_leaves_02 | CC0 1.0 | Rob Tuytel |
| `polyhaven/rock_pitted_mossy` (texture, 2k) | Poly Haven, https://polyhaven.com/a/rock_pitted_mossy | CC0 1.0 | Dimitrios Savva, Rico Cilliers |
| `polyhaven/brown_mud_03` (texture, 2k) | Poly Haven, https://polyhaven.com/a/brown_mud_03 | CC0 1.0 | Rob Tuytel |
| `tools/chart/` (generator, `letters.py` stroke alphabet, `names.py` naming language, `places.json` with place names from `docs/VOYAGE.md`) | original; no font, map, name or symbol taken from elsewhere | project licence | Tekton |
| `tools/chart/` (generator, `letters.py` stroke alphabet, `names.py` naming language, `places.json` with place names from `docs/VOYAGE.md`, `shore.sample.json` derived from `samples/old-town`, ODbL) | original; no font, map, name or symbol taken from elsewhere | project licence | Tekton |
| `docs/chart/sample.png` | output of `tools/chart/chart.py samples/old-town --seed old-town --places tools/chart/places.json --home-land tools/zoom/bake --scale 0.75`; home island outline derived from `samples/old-town` | ODbL 1.0 for the derived outline (© OpenStreetMap contributors); the rest original | Tekton |
| `polyhaven/white_stucco_02` (texture, 2k) | Poly Haven, https://polyhaven.com/a/white_stucco_02 | CC0 1.0 | Dimitrios Savva |
| `polyhaven/rock_boulder_dry` (texture, 2k) | Poly Haven, https://polyhaven.com/a/rock_boulder_dry | CC0 1.0 | Dimitrios Savva, Rico Cilliers |
| `polyhaven/wood_trunk_wall` (texture, 2k) | Poly Haven, https://polyhaven.com/a/wood_trunk_wall | CC0 1.0 | Amal Kumar |
| `polyhaven/sparse_grass` (texture, 2k) | Poly Haven, https://polyhaven.com/a/sparse_grass | CC0 1.0 | Amal Kumar |
| `polyhaven/rocky_trail` (texture, 2k) | Poly Haven, https://polyhaven.com/a/rocky_trail | CC0 1.0 | Amal Kumar |
| `polyhaven/bark_willow` (texture, 2k) | Poly Haven, https://polyhaven.com/a/bark_willow | CC0 1.0 | Dario Barresi, Dimitrios Savva |
| `polyhaven/rock_face_03` (texture, 1k/2k) | Poly Haven, https://polyhaven.com/a/rock_face_03 | CC0 1.0 | Dario Barresi, Rico Cilliers |
| `polyhaven/wood_table_worn` (texture, 1k/2k) | Poly Haven, https://polyhaven.com/a/wood_table_worn | CC0 1.0 | Dimitrios Savva, Rico Cilliers |
| `polyhaven/thatch_roof_angled` (texture, 1k/2k) | Poly Haven, https://polyhaven.com/a/thatch_roof_angled | CC0 1.0 | Rob Tuytel, Dimitrios Savva |
| `polyhaven/hessian_230` (texture, 1k/2k) | Poly Haven, https://polyhaven.com/a/hessian_230 | CC0 1.0 | colormass, Rico Cilliers |
| `tools/zoom/data/near/*.jpg` | twelve Poly Haven surfaces, evened, graded and made small by `tools/zoom/surfaces.py`: `white_stucco_02`, `rock_boulder_dry`, `reed_roof_03`, `weathered_planks`, `wood_trunk_wall`, `sparse_grass`, `leafy_grass`, `brown_mud_03`, `rocky_trail`, `forrest_ground_01`, `bark_willow`, `worn_mossy_plasterwall` (rows of their own here) | CC0 1.0 | their authors; changes ours |
| `tools/zoom/data/names.js` | output of `tools/zoom/names.py samples/old-town`: street names and lines from the map, letters our own (`tools/chart/letters.py`) | ODbL 1.0 for names and lines (© OpenStreetMap contributors) | Tekton for the letters |
| `tools/zoom/data/near.js`, `near.bin` | output of `Tekton.Cli near` and `tools/zoom/near.js` for `samples/old-town`: our own houses, ground and planting on mapped outlines and lanes | ODbL 1.0 for the derived outlines (© OpenStreetMap contributors); the rest original | Tekton |
| `tools/zoom/data/`, `docs/zoom/strip.jpg`, `docs/zoom/adrift.jpg` | output of `Tekton.Cli zoom` and `tools/zoom/bake.py`: our own terrain, chart and shaders, with building outlines, lanes and ground heights derived from `samples/old-town` | ODbL 1.0 for the derived map data (© OpenStreetMap contributors); the rest original | Tekton |
## Look-development textures used by the landscape (not in the repo; fetched to a local cache by `tools/lookdev`)
- `medieval_blocks_05` (rough masonry: the crag's ruin, the mole, isle towers). Poly Haven, CC0.
- `rock_face_03` (cliff and stack rock). Poly Haven, CC0.

## Interface prototype (`tools/ui/`, `docs/ui/`)

| File | Source | Licence | Author |
|---|---|---|---|
| `tools/ui/fonts/IMFeENrm28P.ttf`, `IMFeENit28P.ttf` (IM Fell English, roman and italic) | Google Fonts repository, https://github.com/google/fonts/tree/main/ofl/imfellenglish | SIL Open Font License 1.1 (`tools/ui/fonts/OFL-IMFell.txt`) | Igino Marini. The Fell Types are digitally reproduced by Igino Marini, www.iginomarini.com |
| `tools/ui/fonts/IMFELLDoublePica-Regular.ttf`, `IMFELLDoublePica-Italic.ttf` (IM Fell Double Pica) | Google Fonts repository, https://github.com/google/fonts/tree/main/ofl/imfelldoublepica | SIL Open Font License 1.1 (`tools/ui/fonts/OFL-IMFell.txt`) | Igino Marini. The Fell Types are digitally reproduced by Igino Marini, www.iginomarini.com |
| `tools/ui/fonts/AtkinsonHyperlegible-Regular.ttf` | Google Fonts repository, https://github.com/google/fonts/tree/main/ofl/atkinsonhyperlegible | SIL Open Font License 1.1 (`tools/ui/fonts/OFL-AtkinsonHyperlegible.txt`) | Braille Institute of America, Inc. |
| `tools/ui/data/old-town.js` | made by `tools/ui/make-sample.mjs` from `samples/old-town/` (footprints, streets, trees) | ODbL 1.0 (© OpenStreetMap contributors) | OpenStreetMap contributors |
| `tools/ui/` (pages, scripts, the pen, the smoke shader in `js/smoke.js`, the lines said in the smoke, the placeholder doorway, village painting, figure shape and chart stand-in, and all wording) | original; drawn and written for this project, in code. No picture, name, wording, noise texture or layout taken from elsewhere | project's own | this project |
| `tools/ui/img/hut.jpg` (and `img/hut.js`, the same picture packed by `tools/ui/make-sample.mjs`) | original render of the generic hut interior, made with `tools/lookdev/interior.py`; shows no real place | project's own; the surface scans in it are Poly Haven, CC0 (listed above) | this project |
| `docs/ui/*.jpg`, `docs/ui/loading.webm` | pictures and a film of `tools/ui/` made by `tools/ui/shots.mjs` (the film frame by frame, encoded with Playwright's ffmpeg); the village is derived from `samples/old-town` | ODbL 1.0 for the map data shown (© OpenStreetMap contributors); the rest is the project's own | this project |

## Street kit (`tools/street/`)

No picture is in the repo; `get.py` fetches the scans and `paint.py` repaints them.

| Used for | Source | Licence | Author |
|---|---|---|---|
| painted surfaces: `stone_wall`, `rock_wall_04`, `old_stone_wall`, `grey_plaster_02`, `patterned_clay_plaster`, `riet_01`, `weathered_planks`, `wood_trunk_wall`, `leafy_grass`, `brown_mud_03`, `rock_face_03`, `rocky_trail` | Poly Haven, https://polyhaven.com | CC0 | Poly Haven authors |
| star positions on the live page (not in the repo) | Yale Bright Star Catalogue, via https://github.com/brettonw/YaleBrightStarCatalog | catalogue data; the repository's licence is still to be checked before release | Yale University Observatory |

## Skies (`tools/sky/`)
| What | Source | Licence |
|---|---|---|
| kloppenheim_06_puresky (blue), kloofendal_overcast_puresky (cloudy), table_mountain_2_puresky (stormy), kloppenheim_07_puresky (monster storm) | Poly Haven | CC0 |

The pictures are fetched when building and are not in the repo. The neighbourhood sheet (`tools/chart/village.py`) is drawn wholly by our own code.
