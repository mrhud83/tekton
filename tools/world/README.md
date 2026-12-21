# tools/world

Point on the map -> Tekton world description (see `docs/WORLD-FORMAT.md`). Node 22+.

```bash
cd tools/world && npm ci
npm run sample                                  # Old Town -> samples/old-town (public)
node cli.mjs --at <lat>,<lng> --name home       # -> private/home (git-ignored)
npm test                                        # offline, from the Old Town cache
```

It takes coordinates only, never an address, so no address goes to a search service. The map and height tiles it fetches (OpenFreeMap vector tiles, Terrarium heights on AWS) are cached in `<out>/<name>/cache`; `--offline` builds from that cache alone. It refuses to write any place but Old Town into the repo outside `private/`.

Ported from Layr (`games/world/src`): `tiles.js`, `prep.js` (here `scene.js`), `lots.js` (here `ground.js`), `world-tools.js` (here `geo.js`), the height and use code from `place.js`, and the role rules from the Tekton branch's `tekton.js`.
