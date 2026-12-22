# Assets and licences

Each asset gets one row: file, source (original or the site it came from), licence and author.

| File | Source | Licence | Author |
|---|---|---|---|
| `samples/old-town/` | OpenStreetMap via OpenFreeMap vector tiles | ODbL 1.0 (© OpenStreetMap contributors) | OpenStreetMap contributors |
| `samples/old-town/cache/` (height tiles) | Terrarium elevation tiles, AWS Open Data | per source (USGS public domain and others; see the AWS terrain tiles attribution) | Mapzen and data providers |
| `tools/chart/` (generator, `letters.py` stroke alphabet, `names.py` naming language, `places.json` with place names from `docs/VOYAGE.md`, `shore.sample.json` derived from `samples/old-town`, ODbL) | original; no font, map, name or symbol taken from elsewhere | project licence | Tekton |
| `docs/chart/sample.png` | output of `tools/chart/chart.py samples/old-town --seed old-town --places tools/chart/places.json --scale 0.75`; home island outline derived from `samples/old-town` | ODbL 1.0 for the derived outline (© OpenStreetMap contributors); the rest original | Tekton |
