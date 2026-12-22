# Fab free-asset shortlist (2026-12-21)

A download list of free Fab listings for the material gaps named in `FABLE-materials.md` and `COVERAGE.md`, with ambientCG CC0 alternatives. Nothing here has been downloaded, claimed or added to the ledger.

## How this was checked, and what was not

- **Read from Fab:** 217 listing records, each fetched from `https://www.fab.com/i/listings/<id>` (the data behind the listing page): title, publisher, type, licence tiers and their prices, formats, tags and description. Every listing linked below is one of those 217. One HTML listing page (Rough Plaster Wall) was also read; it shows "Free" and the same licence data.
- **Search:** 48 search terms on `https://www.fab.com/i/listings/search?q=...&is_free=1`, each run twice (all publishers, then Quixel Megascans only), plus 24 more terms run once for surfaces and once for 3D models. All returned HTTP 200 with plain curl. No login, no account, no terms accepted, no asset file downloaded.
- **Not seen: any picture.** Preview images are on `media.fab.com`, which this session's network refuses (HTTP 403 from the proxy). So every pick is chosen from title, tags, description and scan size. Colour, pattern and how modern a surface looks are unverified. Open each link and look before downloading.
- **"Free" means:** the record lists USD 0 on every licence tier on 2026-12-21. Checkout was not tested. The search result's own `isFree` flag reads false for all Fab Standard listings, Megascans included, even though their tiers are USD 0 and the page says "Free"; it reads true only for CC BY listings.
- Four listings found by the free filter are free on the Personal tier only and cost money on Professional. They are marked and not picked.

## Licences and the public repo

| Licence shown on Fab | Source files (textures, meshes) in this public git repo? | Notes |
|---|---|---|
| Fab Standard License (tiers Personal, Professional; some also "UEFN - Reference only") | **No.** | Fab's summary: you may use, modify and ship the asset inside your project, and share it with collaborators "directly, via a private repository or in the Project". You may not "resell or redistribute the asset for free on a standalone basis". Keep files in `private/` or outside the repo; the built app may contain them. Both tiers grant the same rights. No credit required. |
| CC BY (Fab's licence page links CC BY 4.0) | **Yes, with credit.** | Record title, author, listing URL and licence in `ASSETS.md`, and say if the file was changed. |
| CC0 (ambientCG) | **Yes.** | No conditions. Still record the source in `ASSETS.md`. |

Two more points. Fab marks some listings "AI forbidden" (in this list: Mediterranean Vegetation Plant Pack I and FREE Canvas - 8K Textures); `Candidates.md` already says not to send restricted third-party files to an AI service, and that applies to all Fab Standard files. Megaplants and several packs ship in Unreal Engine format only and are noted as such.

## The five ledger leads

| Lead | Result |
|---|---|
| Quixel Limestone Rocks, open scan (`e55754f9`) | Readable. USD 0, Fab Standard, open mesh 1.99 x 2.22 x 0.79 m. Picked in gap 4. |
| Alternate limestone (`617f9045`) | Readable. USD 0, Fab Standard, open mesh 1.3 x 2.35 x 0.47 m. Same family as the first. |
| Rough Plaster Wall (`dc22ec1b`) | Readable. USD 0, Fab Standard, 2 x 2 m surface. Picked first in gap 1. |
| Plaster Wall (`bfc33074`) | Readable. USD 0, Fab Standard. Tags include Bare and Brick, so likely plaster over brick: not picked. |
| Ancient Leaning Olive Tree (`1eebe9a1`, Stilguard) | Readable. **Not free: USD 9.99.** A free CC BY olive scan is in gap 5. |

## Download these 12 first

1. [Rough Plaster Wall](https://www.fab.com/listings/dc22ec1b-5c92-4c03-9757-b6d933b81baa): lime render base (Fab Standard)
2. [Cob Wall](https://www.fab.com/listings/dd4a566d-8074-4c89-a137-6e0acc42972e): lumpy lime-over-earth render (Fab Standard)
3. [Damaged Plaster Wall](https://www.fab.com/listings/a50aa98b-a6fc-44ba-a4da-c7e518dcd34e): broken plaster edge for lime over rubble (Fab Standard)
4. [Roman Limestone Wall](https://www.fab.com/listings/d8e4cf18-01f7-4e5c-bc6a-be51f317905c): pale limestone rubble wall (Fab Standard)
5. [Dry Soil Ground](https://www.fab.com/listings/229dfc91-750d-416a-a833-3cc3519bfac6): dry village ground (Fab Standard)
6. [Hard Clay Ground](https://www.fab.com/listings/dc1f3068-adf6-4358-a4f5-f280cc7aaa90): packed earth lane (Fab Standard)
7. [Roman Stone Floor](https://www.fab.com/listings/e195504c-3230-4505-ba2a-71d89d33c085): worn paving slab meshes (Fab Standard)
8. [Limestone Slab](https://www.fab.com/listings/d1613201-373d-4403-92a6-fa43e2673c83): limestone slab and bedrock (Fab Standard)
9. [Limestone Rocks](https://www.fab.com/listings/e55754f9-21fa-4cba-865b-d9a101df1c89): limestone ground patch (Fab Standard)
10. [Old Wooden Beam](https://www.fab.com/listings/60f16cdb-5683-45c7-a757-7d1e80ea1886): beam with end grain (Fab Standard)
11. [Fabric Clothes Cotton Plain Weave White](https://www.fab.com/listings/5b36dee7-0dfc-4d85-929f-85e07554b807): plain weave for linen (Fab Standard)
12. [Historic Bazaar Pot Clay Old 01](https://www.fab.com/listings/8b0e287f-98f3-4762-99cb-8eb2fca8d5ad): clay jar family (Fab Standard)

All twelve are Fab Standard, so none may be committed here. If a redistributable copy is needed for the same job, the CC BY row in each gap table and the ambientCG list below are the options.

## Shortlist by gap

### 1. Lime / whitewash plaster, rough and patchy, damaged plaster over stone

| Title | Publisher | Type | Licence shown | Free? | Source files in a public repo? | Why it fits |
|---|---|---|---|---|---|---|
| [Rough Plaster Wall](https://www.fab.com/listings/dc22ec1b-5c92-4c03-9757-b6d933b81baa) | Quixel Megascans | surface | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | 2 x 2 m scan tagged Exterior, Jagged, Weathered, Worn: the roughest exterior render found; grade to albedo ~208,196,180. Was a blocked ledger lead. |
| [Cob Wall](https://www.fab.com/listings/dd4a566d-8074-4c89-a137-6e0acc42972e) | Quixel Megascans | surface | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | Tagged Cob, Lime, Medieval, Old, Rough: hand-applied lime over earth, the closest match to lumpy trowelled render. 2 x 2 m. |
| [Damaged Plaster Wall](https://www.fab.com/listings/a50aa98b-a6fc-44ba-a4da-c7e518dcd34e) | Quixel Megascans | surface | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | Tagged Broken, Chipped, Rough, Worn: plaster breaking away, a source for the lime-over-rubble edge mask and height. 2 x 2 m. |
| [Whitewashed cement wall + embedded rocks - Scan](https://www.fab.com/listings/aa496fac-39c0-450b-b5e7-36e4ec5c8966) | TijerinArt | 3D | CC BY 4.0 | Yes (USD 0) | Yes, with credit | Photogrammetry of a whitewashed wall with stones showing through, made for texture extraction. The only pick here that may sit in the public repo. |

Also read, not picked: [Stone wall with white whitewashed cement - Scan](https://www.fab.com/listings/642bf879-f36f-4f89-bcca-eee010c4fc84) (CC BY, whitewash over granite blocks, good second redistributable source); [Old Plaster Wall](https://www.fab.com/listings/13f43901-adf4-4706-9dcd-8e83bb6e150e) (Rough, Stained, Worn); [Plaster Wall](https://www.fab.com/listings/bfc33074-f69b-4096-8d03-04d4af159622) (ledger lead: tags say Bare, Brick, so brick may show under the plaster); [Mud Plastered Wall](https://www.fab.com/listings/8e9b0f35-50ff-4d0b-9560-9c7555845312) (straw-tempered mud plaster, for earthen roof parapets); [Old Stucco](https://www.fab.com/listings/3efde513-63c4-4664-b107-ccb4031cb989) (tagged Paint, Facade: likely reads modern).

### 2. Dry-stone / rubble masonry in pale limestone

| Title | Publisher | Type | Licence shown | Free? | Source files in a public repo? | Why it fits |
|---|---|---|---|---|---|---|
| [Roman Limestone Wall](https://www.fab.com/listings/d8e4cf18-01f7-4e5c-bc6a-be51f317905c) | Quixel Megascans | surface | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | Tagged Limestone, Hispania, Chipped, Rough, Worn: real ancient Mediterranean limestone walling. 2 x 2 m. |
| [Rough Stone Wall](https://www.fab.com/listings/834b1b9d-f2e1-426e-b27e-5fdf27d34bab) | Quixel Megascans | surface | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | Tagged Countryside, Mortar, Rough, Rural, Stonewall, Temple: irregular rubble in mortar. Five more variants share the title. |
| [Stone Wall](https://www.fab.com/listings/6800af94-c591-4c78-a62a-1772d26299eb) | Quixel Megascans | surface | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | Tagged Dry, Countryside, Mortar, Rough, Rural, Shaped: roughly shaped field stone. 2 x 2 m. |
| [Beige stone wall](https://www.fab.com/listings/b6db0c12-f7af-4f29-af65-d532c28775d4) | SKRUNDA | 3D | CC BY 4.0 | Yes (USD 0) | Yes, with credit | Phone photogrammetry (56 photos, one 8K texture) of a beige stone wall in Sicily: right region and colour, and redistributable. Lower scan quality than Megascans. |

Also read, not picked: [Rough Stone Wall](https://www.fab.com/listings/7e2aedb1-18b8-4e0e-aafc-10477a2cb30b) and [Rough Stone Wall](https://www.fab.com/listings/1e3ada53-e6f0-4bff-84b8-eafc52a1f864) (rural mortar variants); [Fort Stone Wall](https://www.fab.com/listings/f89afe41-0002-43b8-a017-ea21237cd129) (Fort, Mortar); [Stacked Stone Wall](https://www.fab.com/listings/0fc95aaa-bc8b-48aa-a56c-ce7ea105c51a) (tagged Decorative: likely modern cladding); [Village stone wall](https://www.fab.com/listings/d97b81fc-97e0-4857-bbf9-6f911f278203) (CC BY, Poland, flat light, not game ready).

### 3. Pale dusty dirt road / packed earth with small stones

| Title | Publisher | Type | Licence shown | Free? | Source files in a public repo? | Why it fits |
|---|---|---|---|---|---|---|
| [Dry Soil Ground](https://www.fab.com/listings/229dfc91-750d-416a-a833-3cc3519bfac6) | Quixel Megascans | surface | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | Tagged Arid, Dry, Dirt, Gravel, Grit, Stone, Village: dry village ground with grit. 2 x 2 m. Five more variants share the title. |
| [Hard Clay Ground](https://www.fab.com/listings/dc1f3068-adf6-4358-a4f5-f280cc7aaa90) | Quixel Megascans | surface | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | Tagged Arid, Clay, Dry, Flat, Rocky, Stone, Village: packed flat earth with stones, the lane surface. 2 x 2 m. |
| [Rocky Stone Path Scan](https://www.fab.com/listings/85333ece-52d0-418c-a555-5a7b906af638) | PersScans | plant (3D) | CC BY 4.0 | Yes (USD 0) | Yes, with credit | A 3D scan of a dry path with rocks set in it (tags Desert, Dry, Path), delit, 4K maps, Blender file. Redistributable; use as real geometry for stones sunk in dust. |
| [Dirt Road](https://www.fab.com/listings/04e25963-1790-4b85-bc1e-dc96b4f35af0) | Quixel Megascans | surface | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | Tagged Broken, Dry, Dirt, Road, Sand, Stone. Scan area is only 0.87 m, so use the six same-title variants as a rotation set against tiling. |

Also read, not picked: [Gravel Dirt Road](https://www.fab.com/listings/ceea31b4-4b19-492f-9691-506a0336460b) (Dust, Dusty, Pebble, 2 x 4 m, no displacement map listed); [Trampled Sandy Soil](https://www.fab.com/listings/c1f1ed56-3df4-459f-97b9-b53336a5cf43) and [Dry Trampled Sand](https://www.fab.com/listings/6070d054-2ab0-47c6-a318-212c5886f521) (trampled, but tagged Footprint: check for shoe prints); [Thai Packed Clay Road](https://www.fab.com/listings/ffc57cd3-71da-43c2-8dfe-6d4682b8ad23) (packed clay road, likely too red); [Forest Mediterranean Ground Sand Rough](https://www.fab.com/listings/38f6bae5-9bf5-4f6e-b195-3ccaaed5fbbe) (Mediterranean woodland sand); [Dusty foot path way in grass garden](https://www.fab.com/listings/a7e1f25b-f8ff-4b5e-89e6-086cfda9507e) (free on Personal only; Professional USD 4.99).

### 4. Flat limestone bedrock / paving slabs, scanned rocks and boulders, outcrops and cliffs

| Title | Publisher | Type | Licence shown | Free? | Source files in a public repo? | Why it fits |
|---|---|---|---|---|---|---|
| [Limestone Slab](https://www.fab.com/listings/d1613201-373d-4403-92a6-fa43e2673c83) | Quixel Megascans | 3D | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | Closed-mesh limestone slab, 1.4 x 2.23 x 0.83 m, 5058 px/m: flat bedrock and step stones. Two smaller slabs share the title ([Limestone Slab](https://www.fab.com/listings/e02988c0-9120-43d1-a1be-4eb1b83e5b84), [Limestone Slab](https://www.fab.com/listings/6fb71592-9db4-440c-bbab-b76bad7e6be5)). |
| [Roman Stone Floor](https://www.fab.com/listings/e195504c-3230-4505-ba2a-71d89d33c085) | Quixel Megascans | 3D | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | 3D scan of worn, cracked Roman paving from Merida, 1.61 x 1.06 x 0.08 m: real slab meshes for the worn road, as the Fable review asks. A matching 2 x 2 m surface exists ([Roman Stone Floor](https://www.fab.com/listings/7beab933-dd26-47f0-8e39-2795a9ab3551)). |
| [Limestone Rocks](https://www.fab.com/listings/e55754f9-21fa-4cba-865b-d9a101df1c89) | Quixel Megascans | 3D | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | Open-mesh limestone ground patch, 1.99 x 2.22 x 0.79 m. Ledger lead: open mesh means no underside, so sink it into the terrain. Second lead [Limestone Rocks](https://www.fab.com/listings/617f9045-57f1-4b7c-bb55-cdfc0389b6cd) is the same family (1.3 x 2.35 x 0.47 m). |
| [Quarry Cliff](https://www.fab.com/listings/97662b16-c6f6-48c9-9cbc-25b1ccf7b7f6) | Quixel Megascans | 3D | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | Limestone quarry cliff, 5.53 x 13.82 x 6.61 m, open mesh: hillside cliff faces. Smaller pieces: [Quarry Cliff](https://www.fab.com/listings/1184ba2c-4fde-49a2-b770-ba5de21fe91a) (2.9 x 8.8 x 4.3 m), [Quarry Outcrop](https://www.fab.com/listings/923599d7-76d2-4392-b7f8-380bd663ae83) (outcrop, 3 x 4 x 0.95 m). |

Also read, not picked: [Small Limestone Rock](https://www.fab.com/listings/01243246-0180-4bc0-af7a-b379418e49eb) (24 same-title scatter stones about 0.1 to 0.25 m); [Limestone Rubble](https://www.fab.com/listings/6a6bfa70-8307-4b76-b55f-7fad9cbfcdea) (rubble patch); [Flagstone Floor](https://www.fab.com/listings/dc4b0b27-88b3-4e9c-afe7-fffcc9543feb) (4 x 4 m surface, tags Dust, Old, Rural); [Forest Mediterranean Rock Cliff Stone Medium 01](https://www.fab.com/listings/4c332991-604b-4cdb-81c1-869cfdd924d3) and [Forest Mediterranean Rock Ledge Stone Medium 01](https://www.fab.com/listings/7acaa309-0ff6-49e1-9f97-cb1b7c3e18bf) (Mediterranean woodland cliff and ledge); [Cliff Rock Boulder Field](https://www.fab.com/listings/31a6384e-d154-4c03-bf1b-1b7e99a69089) (CC BY, Pyrenees boulder field, 8K, redistributable); [Free Sample - Realistic Rock Set (Limestone Rock Strata)](https://www.fab.com/listings/d2c74eb7-4278-40ab-861a-fdca41855f5a) (Unreal Engine format only).

### 5. Dry Mediterranean grass, scrub and maquis; olive

| Title | Publisher | Type | Licence shown | Free? | Source files in a public repo? | Why it fits |
|---|---|---|---|---|---|---|
| [Dry Grass](https://www.fab.com/listings/472c99c7-2d67-4190-9ad4-3bb04cfc80f3) | Quixel Megascans | plant (3D) | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | Tagged Clump, Dead, Dry, Tuft, Variation, Wasteland: dry tufts with variations for hillside scatter. |
| [Dead Shrubs](https://www.fab.com/listings/d8fbec55-5d03-41ba-bce3-1c7ee42512a4) | Quixel Megascans | plant (3D) | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | Tagged Arid, Dry, Dead, Shrub, Twig, Weathered: woody dry scrub. A second set shares the title ([Dead Shrubs](https://www.fab.com/listings/fd6fc816-8ede-469f-b900-60d3a1773971)). |
| [Grass Clumps](https://www.fab.com/listings/d22b2fc3-9389-4d39-894c-5369a7e49ddf) | Quixel Megascans | plant (3D) | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | Tagged Brown, Dead, Dry, Tuft, Patch (also Green, Lawn): mixed dry and green clumps for verges. |
| [Thousand-year-old olive (Olea europaea) - Godall](https://www.fab.com/listings/e5944637-2650-48bd-bfce-15db612b7c13) | 4DATUM | 3D | CC BY 4.0 | Yes (USD 0) | Yes, with credit | Photogrammetry of a real thousand-year-old olive in Catalonia (OBJ). Redistributable. Scanned leaves are usually poor: use the trunk and rebuild the canopy. |

Also read, not picked: [Olive Tree for Italian Panorama](https://www.fab.com/listings/7e103045-81b6-41dd-82a8-5a1d1e276115) (Fab Standard, USD 0, about 10k triangles, 7 m tall: a distance olive); [Milk Thistle](https://www.fab.com/listings/9053cb84-3692-4069-949b-3afdd14930a8) (dry milk thistle atlas, a true Mediterranean weed; 15 same-title atlases); [Dry Shrub](https://www.fab.com/listings/b6fbe8b4-d96d-4a21-b804-959a2ce85145) (dry shrub atlas); [Wheat Grass](https://www.fab.com/listings/9070350f-dea8-40ec-ba57-0777a2c1fb24); [Giant Reed](https://www.fab.com/listings/7df9d5b8-6567-4a4d-9b37-53d63e7e6cd8) (Arundo, for stream beds); [Thyme](https://www.fab.com/listings/1ad9d499-4b4c-4e9e-bbd6-8591c6c2e618) (tags Bouquet, Bundle, Kitchen: probably cut herbs, not a growing plant); [Megaplants: Lavender](https://www.fab.com/listings/52eee7ec-6597-4046-a708-b41c81dc1206) and [Megaplants: Aleppo Pine](https://www.fab.com/listings/a441387b-c3e0-4982-82c4-5f661ccca6dd) (Megaplants: Unreal Engine procedural format, not usable in Blender or Unity as is); [Mediterranean Vegetation: Plant Pack I](https://www.fab.com/listings/41b3889d-1a98-41e1-850e-c8b417840da0) (Unreal Engine only, and flagged AI-forbidden); [Rosemary Shrub 3D Model](https://www.fab.com/listings/2f68c4c8-cce8-4ebd-8c95-c69094c6d524) (free on Personal only; Professional USD 20.99).

### 6. Weathered old timber beams with end grain, rough planks

| Title | Publisher | Type | Licence shown | Free? | Source files in a public repo? | Why it fits |
|---|---|---|---|---|---|---|
| [Old Wooden Beam](https://www.fab.com/listings/60f16cdb-5683-45c7-a757-7d1e80ea1886) | Quixel Megascans | 3D | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | Closed-mesh scan of a 4.02 m beam (0.42 x 0.27 m section), tagged Old, Rough, Weathered, Hand: the closed mesh includes the cut ends, so it carries real end grain. |
| [Old Wooden Beam](https://www.fab.com/listings/222dbc0d-0e31-4e0c-b1fb-017a310d5f83) | Quixel Megascans | 3D | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | Squared beam 3.32 m long, 0.63 x 0.47 m section, closed mesh: lintels and roof beams with scanned ends. |
| [Weathered Wooden Planks](https://www.fab.com/listings/d67d93f9-4a94-4846-9c18-df281559f2e6) | Quixel Megascans | surface | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | 2 x 2 m surface tagged Cracked, Exterior, Farm, Countryside: sun-greyed planks for doors and shutters. |
| [Old Planks](https://www.fab.com/listings/ebe0009c-c5e6-4eec-873f-1fcee8c5a51f) | Gilded 8 | 3D | CC BY 4.0 | Yes (USD 0) | Yes, with credit | Low-poly old plank and beam set with 4K maps. Redistributable. Hand-made, not a scan, so use as a base mesh. |

Also read, not picked: [Wooden Beam](https://www.fab.com/listings/db9d60cf-e577-437b-b67a-654cd2fefce4) (1.23 m, Chipped, Weathered); [Historic Medieval Beam Wood Worn 05](https://www.fab.com/listings/fcdafd44-1851-431a-965d-2ece288c8ce9) (1.61 m); [Worn Wooden Planks](https://www.fab.com/listings/61ea6886-66ce-4305-b1b3-5c4ab81e75b4) (4 x 4 m surface, has nails); [Old Wood Boards](https://www.fab.com/listings/06e08a3f-2172-4bf6-92c6-d03930f35e2a) (0.81 m board).

### 7. Linen / canvas cloth

| Title | Publisher | Type | Licence shown | Free? | Source files in a public repo? | Why it fits |
|---|---|---|---|---|---|---|
| [Fabric Clothes Cotton Plain Weave White](https://www.fab.com/listings/5b36dee7-0dfc-4d85-929f-85e07554b807) | Quixel Megascans | surface | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | 1 x 1 m plain-weave scan at 8192 px/m: plain weave is the right structure for linen; grade to unbleached cream. |
| [Fabric Generic Jute Plain Weave](https://www.fab.com/listings/60b9ca37-09eb-4393-b90e-f1d9c474f8b9) | Quixel Megascans | surface | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | 0.25 m scan at 32768 px/m of coarse jute plain weave: sacking and rough awning detail layer. |
| [Canopy - Cloth and Wood Stand](https://www.fab.com/listings/e629326d-2f9e-423c-821b-654cf7a6de46) | marc sawyer | 3D | CC BY 4.0 | Yes (USD 0) | Yes, with credit | Cloth canopy on a timber frame (model). Redistributable. Use for awning drape and sag shapes; retexture. |
| [Historic Bazaar Sack Jute Old 01](https://www.fab.com/listings/51e41253-55cb-4b28-a18d-6959c463cec6) | Quixel Megascans | 3D | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | Photogrammetry of an old jute sack from the Historic Bazaar set: market-stall prop with real cloth folds. Sibling [Historic Bazaar Sack Jute Old 02](https://www.fab.com/listings/f70f10d2-090d-41d1-8514-85195eb846f1). |

Also read, not picked: [Historic Bazaar Pile Fabric Old](https://www.fab.com/listings/d8df1815-d1cc-4e3b-a469-60bd055aa049) (pile of old cloth); [FREE Canvas - 8K Textures](https://www.fab.com/listings/e7fb7fb0-9327-487d-b4e8-4464a9365fc5) (8K canvas scan; tagged Industrial and flagged AI-forbidden); [Hanging cloth A](https://www.fab.com/listings/d943489a-b3a2-47eb-bb9b-e674bef58b37) (free on Personal only; Professional USD 4.99). Fab has no free listing titled linen that is a surface.

### 8. Terracotta / clay pottery, wicker

| Title | Publisher | Type | Licence shown | Free? | Source files in a public repo? | Why it fits |
|---|---|---|---|---|---|---|
| [Historic Bazaar Pot Clay Old 01](https://www.fab.com/listings/8b0e287f-98f3-4762-99cb-8eb2fca8d5ad) | Quixel Megascans | 3D | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | Photogrammetry of an old clay pot; the Historic Bazaar set has dozens more (Pot Clay Old 02 to 44), giving a varied jar family. |
| [Old Clay Pitcher](https://www.fab.com/listings/75dd4c34-0e67-4b06-9272-4aa980817101) | Quixel Megascans | 3D | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | Dusty terracotta wine-cellar pitcher from Spain, 0.22 x 0.23 x 0.33 m, 5953 px/m: unglazed Mediterranean coarse ware. Sibling [Old Clay Pitcher](https://www.fab.com/listings/ee3d64d7-2e8f-45ac-b9a2-29d740f9bc3c). |
| [Historic Bazaar Basket Wicker Old 01](https://www.fab.com/listings/6bb44ac7-8a45-4ee1-b08d-860e0947b6bf) | Quixel Megascans | 3D | Fab Standard License (Personal/Professional) | Yes (USD 0 on every tier) | No | Photogrammetry of an old wicker basket; the set has about 24 basket variants. |
| [Terracotta Jar](https://www.fab.com/listings/e3beeb7c-f951-4e59-845f-19013fb4a790) | NablaDeveloper | 3D | CC BY 4.0 | Yes (USD 0) | Yes, with credit | Small terracotta jar with removable lid, described as for ancient ruins. Redistributable; hand-modelled. |

Also read, not picked: [Old Wicker Basket](https://www.fab.com/listings/ced46ddf-404d-47c6-934c-577a85f6b27e) and [Wicker Basket](https://www.fab.com/listings/7c7dfb52-96c8-4a53-a005-c31886aae59f) (Megascans baskets); [Wicker Basket](https://www.fab.com/listings/7543783a-8e50-424c-b5b1-fa8034675eac) (CC BY basket with lid); [Premium Wicker Materials - 4K PBR](https://www.fab.com/listings/9081c139-d2f5-4254-963e-f0d5701d8695) (CC BY tileable wicker surfaces); [Large Clay Jug](https://www.fab.com/listings/7b1d1561-b32c-4856-9d0e-8f03aa7f2bd3) and [Clay Vase](https://www.fab.com/listings/1e2b8e31-725e-4db0-a0ef-793267f657ca) (Megascans clay jug and vase; listed sizes look ten times too small, check scale); [Historic Miscellaneous Mat Wicker Old](https://www.fab.com/listings/8571634b-e59b-45be-b6a2-937fecdbd3ad) (woven mat); [Clay Terracotta Tiles](https://www.fab.com/listings/3ff2e937-0a41-4ff4-99af-472f3a9a71c9) (floor tiles, for terracotta colour only); [Ancient clay pot](https://www.fab.com/listings/649ba13c-7f3c-4741-b449-0051a6aafbb7) (free on Personal only; Professional USD 3.99).

## ambientCG CC0 alternatives

Queried through `https://ambientcg.com/api/v2/full_json` (HTTP 200). Chosen from tags and capture method only; previews were not viewed. "Photo" means the height comes from photogrammetry; "procedural" means it was authored. Page for each id: `https://ambientcg.com/a/<id>`.

| Gap | Asset ids, best first | Notes |
|---|---|---|
| 1 plaster | `Plaster007`, `PaintedPlaster017`, `PaintedPlaster006`, `Plaster001` | Plaster007: broken old white plaster (photo). PaintedPlaster017: white painted plaster (photo). PaintedPlaster006: broken patches on a facade (photo). Plaster001: white rough stucco (procedural, tagged modern). `PaintedPlaster014` to `016` are white but break to brick, the wrong substrate. |
| 2 rubble wall | `Bricks099`, `Bricks100`, `Bricks098`, `Rocks025` | All photo scans. Bricks099: beige medieval sandstone wall. Bricks100: beige old stone wall. Bricks098: beige and brown, uneven. Rocks025: medieval rock wall or floor. |
| 3 dusty ground | `Ground102`, `Ground109`, `Ground105`, `Ground104` | All photo scans tagged beige. Ground102: compressed dry sandy dirt. Ground109: dry dirt with scattered pebbles. Ground105: dry eroded ground. Ground104: crumbly soil. Also `Ground079L` / `Ground079S` (dirt with rocks) and `Gravel037`, `Gravel038` (light beige gravel). |
| 4 rock and paving | `Rock052`, `Rock019`, `Rock055`, `PavingStones054` | Rock052 and Rock055: beige cliff (photo). Rock019: light beige to white cliff (photo); `Rock017`, `Rock018` are similar. PavingStones054, `055` and `069`: old Roman-road paving (photo). `Rock042L` / `Rock042S`: smooth beige rock for bedrock. Surfaces only; the `type=3DModel` filter returned materials, so ambientCG rock meshes were not listed. |
| 5 dry plants, olive | `Foliage003`, `Foliage004`, `LeafSet030`, `Foliage006` | Weak. Grass and weed atlases and one dried-leaf set. No dry Mediterranean scrub and no olive ("dry grass" returned 0). |
| 6 timber | `Planks039`, `Wood080`, `Planks021`, `Bark015` | Planks039: large, dirty, medieval, rough planks (photo). Wood080: old planks (photo). Planks021: raw rough planks (photo). Bark015: old damaged bark. No end grain ("end grain" and "beam" returned 0). |
| 7 cloth | `Fabric043`, `Fabric045`, `Fabric061`, `Fabric019` | Fabric043: grey rough cloth (photo). Fabric045: rough white rug weave (photo). Fabric061 to `066`: rough cloth (procedural). Fabric019: white woven wool. No linen, canvas or burlap ("canvas" and "burlap" returned 0; "linen" returned one checked dish towel, `Fabric087`). |
| 8 clay and wicker | `Clay003`, `Clay001`, `Wicker008B`, `Wicker010B` | Clay003: bright orange clay; Clay001, `Clay002`: brown clay (all procedural, smooth, so pottery needs added wear). Wicker008B: old light wicker; Wicker010B: dirty old wicker; `Wicker007A`: basket weave. The `GlazedTerracotta` set is glazed tile, not coarse ware. |

## What this does not settle

- Whether any pick matches the family anchor (plaster ~208,196,180; dust ~180,160,138; stone ~165,150,128; timber ~85,70,60). That needs the files and a measured mean albedo.
- Whether "Free" survives checkout for an account in the owner's region.
- Mediterranean scrub and olive remain thin on both sites: one CC BY trunk scan, one low-poly olive, dry tufts and dead shrubs. Cypress, vine and living maquis shrubs still need authoring or another source.
