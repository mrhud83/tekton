# Houses: what makes each one itself, and how they come apart

## Looks (Looks.cs)

Every house has a roof stuff (fresh thatch, old thatch, turf, driftwood shingle, basalt slab, thatch part
fallen in; the home alone has its own deep old thatch), a ridge kind (hipped, gabled, half-hipped, lean-to,
stepped), a wall stuff (basalt boulder, rubble with lime remnants, peeling lime, wattle and daub, driftwood
boards) and an eave height.

- The choice comes from ids and map data only, never from build order or what is streamed in.
- The map is cut into 25 m cells by footprint centre. Cells fall in four classes (odd or even each way),
  so touching cells never share a class. Each class owns its own block of the 150 triples; inside a cell
  houses take successive triples in the order of their hashed ids. So no two houses whose centres are
  within 25 m share all three. `LooksTests` counts look-alikes in Old Town and asserts zero.
- Houses that stand wall to wall take eaves 27 cm or more apart, each choosing against the touching
  neighbours that come before it in hashed order. A house with more such neighbours than there are
  heights keeps the widest gap it can; the test allows 2 % of pairs for that.
- `House.Far` and `House.Build` read the same look, and both roofs come from `Thatching.Build`, so the
  far skyline is the near one with fewer triangles.

## Roofs (Thatching.cs, tools/lookdev/roofs.py)

One rule for every outline: the roof's height is a function of the distance to the outline's sides.
All sides give a hip; only the long sides a gable; a capped mix a half-hip; one side a lean-to.
Roof UVs are metres along the eave and courses up the slope, so each course takes its own strip of the
scan and the scan never tiles. Thatch has a thick cut eave, loose stalks at eave, course and ridge
(about 200k triangles on the home), crossed spars, weighted ropes, moss on the shaded side and grass in
the hollows.

## Still to do: pieces that can fall and fly back

Today a house is built as surfaces per material. The plan for demolition and magical rebuilding:

1. Piece ids. `houseId/volume/kind/index`, where kind is one of wall-stretch (one facade between two
   openings or corners), stone (a loose stone of the face), lintel, post, door-leaf, shutter, beam,
   rafter, thatch-slab (one course over one bay, about 0.5 m by 1.2 m), ridge-roll, rope, weight-stone,
   hearth-stone. The index is the order the generator makes them in, which is already deterministic.
2. Thickness. Wall stretches get their true inner face and ends (the home's room already has inner
   faces); thatch slabs get an underside and sides; rafters and purlins are built under every roof, not
   only where a roof has fallen in.
3. In the mesh. `MeshBuilder` gains a piece stream beside the material parts: each triangle carries a
   piece number, written to the OBJ as groups and to Unity as a second UV channel, with one transform per
   piece. At rest every transform is the identity.
4. The change log. A change is `(piece id, state)` where state is gone, fallen at a pose, burnt, or
   replaced. Rebuilding is the same build with an empty log; a spell that mends plays the pose back to
   the identity. Nothing else in the generator needs to know.
5. Forces (docs/FORCES.md) act on pieces: fire spreads thatch-slab to thatch-slab and chars rafters,
   wind lifts slabs whose ropes are gone, a wall stretch with no lintel sheds its stones.
