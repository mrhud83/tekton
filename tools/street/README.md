# The street kit

Turns any place's map into a village on an island, live in the browser (three.js), from rules.

- `plan.py`: map data (`samples/old-town` shape) to one small plan: houses, ways, trees, heights.
- `kit.js`: the modular pieces (wall, roof, door, window, chimney, lean-to, yard things, walls and fences) and `house()`, which builds a whole house from a footprint and a seed.
- `town.js`: raises the plan: land, worn ways, houses near and far, grass, trees, smoke, sea, cloud, one sun with real shade, day to night. No way is a road: each one widens, thins, splits into ruts, turns to stones, dust, gravel or bedrock, or is lost in grass.
- `get.py`, `paint.py`: fetch the surface scans and repaint them with brush strokes (12 surfaces).
- `crags.py`: gullies and ribs for the island's mountain. `chart_isle.py`: the same island in pen on the old chart, and the shore its fire follows.

The page that uses it holds the owner's home, so it is not in this repo.
