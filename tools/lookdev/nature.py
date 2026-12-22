"""Scanned nature from the CC0 set (Poly Haven), placed at the generator's positions.

Works with no private library, and adds variety beside one. The files are fetched by name into
$TEKTON_ASSET_CACHE/polyhaven by tools/assets/fetch-polyhaven.mjs (never into git):

    node tools/assets/fetch-polyhaven.mjs <ids from ITEMS> --res 2k
    python tools/lookdev/nature.py prepare          # measures them, writes $TEKTON_ASSET_CACHE/nature/manifest.json
    python tools/lookdev/nature.py sheet out.png    # contact sheet at true scale in mist light

The manifest has the shape tools/assets/prep-fab.py writes (name, kind "scan", size_m, variants with
lods, files, mean_linear) plus "plays": the placement kinds an item can stand in for. One Poly Haven
file holds several scans side by side; each is a variant here, named by its node.

Kinds. The generator's own (Growth.cs): stone, rock, rubble, shrub, tallgrass, firewood. New here:
driftwood, stump, fern, flower. Until the generator writes those itself they are grown from their
hosts by habitat (docs/SCATTER.md: growth belongs where water and shelter are, in bunches):
  fern      the shaded north foot of a rock or rubble heap, one to three together
  flower    a drift of one species in the skirt of tall grass or a shrub
  stump     beside a shrub now and then: what was cut, and what grew back
  driftwood low ground only, lodged against stone
Everything is drawn from `pick` and the host's place, so a place always gets the same thing, and a
variant is never repeated within SIGHT metres of itself.
"""
import bpy, json, math, os, sys
from mathutils import Vector, Euler, Matrix

CACHE = os.environ.get("TEKTON_ASSET_CACHE", os.path.expanduser("~/tekton-asset-cache"))
LIB = os.path.join(CACHE, "polyhaven"); MANIFEST = os.path.join(CACHE, "nature", "manifest.json"); RES = "2k"

# Poly Haven id -> kinds it can play. All CC0 (https://polyhaven.com/license); rows in ASSETS.md.
ITEMS = {
    "stone_01": ["stone"], "rock_07": ["stone", "rock"], "rock_09": ["stone", "rock"], "namaqualand_stones_01": ["stone", "rubble"],
    "boulder_01": ["rock"], "rock_moss_set_01": ["rock", "stone"], "rock_moss_set_02": ["rock", "rubble", "stone"], "rock_face_01": ["rock"], "rock_face_02": ["rock"],
    "namaqualand_rocks_01": ["rubble", "stone"],
    "shrub_02": ["shrub"], "shrub_03": ["shrub"], "shrub_04": ["shrub"], "wild_rooibos_bush": ["shrub"],
    "weed_plant_02": ["tallgrass"], "nettle_plant": ["tallgrass", "fern"], "fern_02": ["fern"],
    "dandelion_01": ["flower"], "periwinkle_plant": ["flower"], "flower_ursinia": ["flower"], "shrub_sorrel_01": ["flower"],
    "tree_stump_01": ["stump"], "tree_stump_02": ["stump"], "pine_roots": ["stump"], "root_cluster_01": ["stump"],
    "dead_tree_trunk": ["driftwood"], "dead_quiver_trunk": ["driftwood"], "single_root": ["driftwood"], "dry_branches_medium_01": ["driftwood", "firewood"],
}
# dropped on review, with the reason; kept here so nobody wires them back in
DROPPED = {"namaqualand_stones_01": "pink and orange desert granite on the sheet: off the island's grey limestone",
           "namaqualand_rocks_01": "the same pink granite",
           "rock_face_01": "a slab cut from a cliff, open-backed and straight-edged when stood alone; keep for cliff dressing only",
           "rock_face_02": "the same",
           "wild_rooibos_bush": "renders black: its leaves are cards that need the separate alpha map, not wired",
           "root_cluster_01": "a lump of red earth", "single_root": "a flat rectangular patch of ground with a straight edge",
           "pine_roots": "flat mats with a visible cut outline",
           "periwinkle_plant": "a hot-pink tropical garden flower: reads as a modern flowerbed, not this island"}
# believable largest dimension by kind, metres (lo, hi): a scan outside it is brought inside, seeded
RANGE = {"stone": (0.12, 0.55), "rock": (0.7, 2.6), "rubble": (0.5, 2.2), "shrub": (0.5, 1.6), "tallgrass": (0.35, 1.1), "firewood": (0.4, 1.2),
         "driftwood": (0.9, 3.2), "stump": (0.45, 1.3), "fern": (0.3, 0.9), "flower": (0.12, 0.45)}
# stone is brought toward the palette's stone anchor so quarries sit together; (sRGB anchor, how much of the scan's own colour stays)
GRADE = {"stone": ((150, 142, 128), 0.45), "rock": ((146, 140, 128), 0.5), "rubble": ((148, 138, 122), 0.4), "driftwood": ((150, 146, 138), 0.3), "stump": ((96, 86, 74), 0.6)}
# CC0 surfaces fetched with the models (Poly Haven ids, 2k, diff/nor_gl/rough/disp), for the material owners to
# blend in by name through look.tex_path(id, "diff"): none is wired into a material here.
SURFACES = {"moss": "mossy_rock", "moss_pitted": "rock_pitted_mossy", "wet_mud": "brown_mud_03", "mud_leaves": "brown_mud_leaves_01", "wet_pebbles": "ganges_river_pebbles",
            "lichen_rock": "lichen_rock", "cliff_strata": "cliff_side", "old_bark": "bark_platanus", "reed_thatch": "reed_roof_03", "silver_timber": "weathered_planks",
            "damp_plaster": "worn_mossy_plasterwall", "leaf_litter": "forest_leaves_02"}
SIGHT = 14.0        # no variant twice within this distance
FAR = 70.0          # ferns and flowers are not drawn beyond this
NEW = ("fern", "flower", "stump", "driftwood")
LAY = {"dead_quiver_trunk": 0.13}      # scanned standing; as driftwood it lies, raised by its own radius


def lin(c):
    c = c / 255.0
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def h(*xs):
    """A stable 32-bit hash of integers (no Python hash(): that changes per run)."""
    v = 2166136261
    for x in xs:
        v = ((v ^ (int(x) & 0xffffffff)) * 16777619) & 0xffffffff
        v ^= v >> 15; v = (v * 2246822519) & 0xffffffff; v ^= v >> 13
    return v


def u(*xs): return h(*xs) / 4294967296.0


# ---------------------------------------------------------------- the library
_objs = {}
def _import(name):
    """Every scan in one file as its own mesh: foot at the origin, in metres, Blender axes."""
    if name in _objs: return _objs[name]
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(LIB, name, RES, f"{name}_{RES}.gltf"))
    new = [o for o in bpy.data.objects if o not in before]; out = {}
    for o in sorted((o for o in new if o.type == "MESH"), key=lambda o: o.name):
        me = o.data; me.transform(o.matrix_world)
        xs = [v.co for v in me.vertices]
        lo = Vector((min(v.x for v in xs), min(v.y for v in xs), min(v.z for v in xs))); hi = Vector((max(v.x for v in xs), max(v.y for v in xs), max(v.z for v in xs)))
        me.transform(Matrix.Translation((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z)))
        me.update(); out[o.name.split(".")[0]] = (me, tuple(round(c, 3) for c in (hi - lo)))
    for o in new: bpy.data.objects.remove(o)
    _objs[name] = out
    return out


def prepare():
    from PIL import Image
    manifest = []
    for name, plays in ITEMS.items():
        if name in DROPPED or not os.path.isdir(os.path.join(LIB, name, RES)): print("missing", name); continue
        g = json.load(open(os.path.join(LIB, name, RES, f"{name}_{RES}.gltf")))
        uris = [i["uri"] for i in g.get("images", [])]
        find = lambda tag: next((os.path.join(RES, x) for x in uris if f"_{tag}_" in x), None)
        files = {k: v for k, v in {"basecolor": find("diff"), "normal": find("nor_gl"), "roughness": find("rough") or find("arm")}.items() if v}
        px = list(Image.open(os.path.join(LIB, name, files["basecolor"])).convert("RGB").resize((128, 128)).getdata())
        px = [p for p in px if sum(p) > 24] or px      # atlases keep black between the leaves
        mean = [round(sum(lin(p[i]) for p in px) / len(px), 4) for i in range(3)]
        variants = {v: {"size_m": list(size), "lods": {"lod0": {"file": f"{RES}/{name}_{RES}.gltf", "node": v, "triangles": sum(len(p.vertices) - 2 for p in me.polygons)}}}
                    for v, (me, size) in _import(name).items()}
        ev = json.load(open(os.path.join(LIB, name, "evidence.json")))
        manifest.append({"name": name, "kind": "scan", "plays": plays, "source": "Poly Haven", "page": ev.get("page"), "licence": "CC0 1.0", "authors": ev.get("authors"),
                         "size_m": max(max(v["size_m"]) for v in variants.values()), "variants": variants, "files": files, "mean_linear": mean})
        print("prepared", name, plays, len(variants), "variants", [v["size_m"] for v in variants.values()][:3])
    os.makedirs(os.path.dirname(MANIFEST), exist_ok=True); json.dump(manifest, open(MANIFEST, "w"), indent=1)
    print("wrote", len(manifest), "items,", sum(len(i["variants"]) for i in manifest), "variants to", MANIFEST)


def library():
    if not os.path.exists(MANIFEST): return {}
    by = {}
    for item in json.load(open(MANIFEST)):
        if item["name"] in DROPPED or not os.path.isdir(os.path.join(LIB, item["name"], RES)): continue
        for k in item["plays"]:
            by.setdefault(k, []).extend((item, v) for v in sorted(item["variants"]))
    return by


_graded = set()
def _material(me, item, kind, finish):
    for m in me.materials:
        if not m or m.name in _graded: continue
        _graded.add(m.name); nt = m.node_tree; bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if not bsdf: continue
        grade = GRADE.get(item["plays"][0]); links = bsdf.inputs["Base Color"].links
        if grade and links:
            # most of the scan's own colour out, then to the anchor's brightness and tint (as scans.py does for stone)
            anchor, keep = grade; src = links[0].from_socket; a = [lin(v) for v in anchor]
            lum = lambda c: 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2]
            k = min(3.0, lum(a) / max(lum(item["mean_linear"]), 1e-3)); k = 1 + (k - 1) * 0.7      # moss and lichen keep some of their own value
            hs = nt.nodes.new("ShaderNodeHueSaturation"); hs.inputs["Saturation"].default_value = keep + 0.25; nt.links.new(src, hs.inputs["Color"])
            mx = nt.nodes.new("ShaderNodeMixRGB"); mx.blend_type = "MULTIPLY"; mx.inputs[0].default_value = 1.0
            mx.inputs[2].default_value = tuple(k * (1 + (c / lum(a) - 1) * (1 - keep)) for c in a) + (1,)
            nt.links.new(hs.outputs["Color"], mx.inputs[1])
            cl = nt.nodes.new("ShaderNodeVectorMath"); cl.operation = "MINIMUM"; cl.inputs[1].default_value = (0.72, 0.70, 0.66)
            nt.links.new(mx.outputs[0], cl.inputs[0]); nt.links.new(cl.outputs[0], bsdf.inputs["Base Color"])
        if finish: finish(m)


def _mesh(item, variant, kind, finish):
    me, _ = _import(item["name"])[variant]; me.shade_smooth() if hasattr(me, "shade_smooth") else None
    _material(me, item, kind, finish)
    return me


def fit(item, variant, kind, seed):
    """Scale that brings the scan inside the kind's believable size; 1 when it already is."""
    size = max(item["variants"][variant]["size_m"]); lo, hi = RANGE[kind]
    if lo <= size <= hi: return 1.0
    return (lo + (hi - lo) * (0.35 + 0.5 * u(seed, 77))) / size if size > hi else lo * (1.0 + 0.4 * u(seed, 78)) / size


# ---------------------------------------------------------------- habitat: the new kinds, grown from their hosts
def companions(instances):
    """fern, flower, stump and driftwood by habitat, unless the generator already wrote them."""
    if any(i["kind"] in NEW for i in instances): return []
    out = []
    low = sorted(i["at"][1] for i in instances)[len(instances) // 4] if instances else 0.0
    for i in instances:
        x, y, z = i["at"]; s = h(i["pick"], round(x * 50), round(z * 50)); k = i["kind"]
        def put(kind, dx, dz, n, scale=1.0, pick=None, yaw=None):
            out.append({"kind": kind, "at": [x + dx, y - 0.02, z + dz], "yaw": u(s, n, 1) * math.tau if yaw is None else yaw, "tilt": (u(s, n, 2) - 0.5) * 0.12,
                        "scale": scale * (0.8 + 0.4 * u(s, n, 3)), "pick": h(s, n, 4) if pick is None else pick, "host": k})
        r = 0.35 * i.get("scale", 1.0) * (1.6 if k == "rock" else 1.0)
        if k in ("rock", "rubble") and u(s, 10) < 0.6:
            # shade and seep: the north foot (file z points south, so north is -z), fanning a little either way
            for n in range(1 + int(u(s, 11) * 3)):
                a = (u(s, 12, n) - 0.5) * 1.6; d = r + 0.15 + 0.35 * u(s, 13, n)
                put("fern", math.sin(a) * d, -math.cos(a) * d, 20 + n, scale=1.0 - 0.2 * n)
        if k in ("tallgrass", "shrub") and u(s, 30) < 0.55:
            # one species to a drift, thick at the core and thinning out along one line
            species = h(s, 31); along = u(s, 32) * math.tau
            for n in range(3 + int(u(s, 33) * 5)):
                t = u(s, 34, n) ** 1.7 * 1.5 + 0.25; side = (u(s, 35, n) - 0.5) * 0.5 * t
                put("flower", math.cos(along) * t - math.sin(along) * side, math.sin(along) * t + math.cos(along) * side, 40 + n,
                    scale=1.1 - 0.3 * t / 1.75, pick=species + 7 * (h(s, 36, n) % 5) * 1000003)
        if k == "shrub" and u(s, 50) < 0.3:
            a = u(s, 51) * math.tau; put("stump", math.cos(a) * 0.9, math.sin(a) * 0.9, 60)
        if k in ("rock", "rubble", "stone") and y <= low and u(s, 70) < (0.5 if k != "stone" else 0.05):
            a = u(s, 71) * math.tau; put("driftwood", math.cos(a) * (r + 0.5), math.sin(a) * (r + 0.5), 80, yaw=a + math.pi / 2 + (u(s, 72) - 0.5) * 0.6)
    return out


SINK = {"rock": 0.36, "rubble": 0.22, "stone": 0.2, "stump": 0.08, "driftwood": 0.12}
def sink(o, kind):
    """A stone that has lain long is part of the ground: a third of a big rock's height is under the earth."""
    k = SINK.get(kind)
    if not k: return
    zs = [c[2] for c in o.bound_box]; o.location.z -= k * (max(zs) - min(zs)) * o.scale[2] + min(zs) * o.scale[2] * 0.0


def takes(inst, fab_pool, by=None):
    """True if this instance is nature's to place. With a private library holding the kind as well,
    the two share it: the instance's pick decides, in proportion to what each can offer."""
    by = library() if by is None else by; mine = len(by.get(inst["kind"], ()))
    if not mine: return False
    if not fab_pool: return True
    return (h(inst["pick"], 5) % (fab_pool * 3 + mine)) >= fab_pool * 3      # a Fab item counts for its three variants


def load(scene, slice_dir, cam_points, finish=None, fab_pools=None):
    """Adds the CC0 nature to the scene. fab_pools: kind -> number of private library items that can
    play it (those keep their share). Returns the number placed by kind."""
    by = library(); path = os.path.join(slice_dir, "instances.json")
    if not by or not os.path.exists(path): return {}
    instances = [i for i in json.load(open(path)) if i["kind"] in by or i["kind"] in ("tallgrass", "shrub")]
    instances += companions(instances)
    coll = bpy.data.collections.new("nature"); scene.collection.children.link(coll); count = {}; seen = {}
    for n, inst in enumerate(instances):
        kind = inst["kind"]; pool = by.get(kind)
        if not pool or not takes(inst, (fab_pools or {}).get(kind, 0), by): continue
        at = Vector((inst["at"][0], -inst["at"][2], inst["at"][1]))      # file (x, y up, z south) -> Blender (x, y north, z up)
        if kind in ("fern", "flower") and cam_points and min((at - c).length for c in cam_points) > FAR: continue
        # the seeded choice, stepped on until nothing like it stands within sight
        start = h(inst["pick"], 9) % len(pool); cell = (int(at.x // SIGHT), int(at.y // SIGHT))
        near = [q for dx in (-1, 0, 1) for dy in (-1, 0, 1) for q in seen.get((cell[0] + dx, cell[1] + dy), ())]
        best = -1.0
        for step in range(len(pool)):
            cand = pool[inst["pick"] % len(pool)] if kind == "flower" else pool[(start + step) % len(pool)]   # a drift keeps its species
            gap = min(((p - at).length for k, p in near if k == (kind, cand[0]["name"], cand[1])), default=SIGHT)
            if gap > best: best = gap; item, variant = cand      # where stones lie thicker than there are scans, the one whose twin is farthest
            if kind == "flower" or gap >= SIGHT: break
        seen.setdefault(cell, []).append(((kind, item["name"], variant), at))
        o = bpy.data.objects.new(f"nature_{kind}_{n}", _mesh(item, variant, kind, finish)); coll.objects.link(o)
        s = inst.get("scale", 1.0) if kind in NEW or kind not in ("stone", "rock", "rubble") else 0.75 + 0.5 * u(inst["pick"], 6)
        o.scale = (s * fit(item, variant, kind, inst["pick"]),) * 3
        o.location = at; sink(o, kind)
        o.rotation_euler = Euler((inst.get("tilt", 0.0) * (0.3 if kind == "rock" else 1.0), 0.0, inst["yaw"]), "ZXY")
        if item["name"] in LAY: o.rotation_euler = Euler((math.pi / 2 - 0.05, 0.0, inst["yaw"]), "ZXY"); o.location.z += LAY[item["name"]] * o.scale[0]
        count[kind] = count.get(kind, 0) + 1
    return count


# ---------------------------------------------------------------- contact sheet
def sheet(out, kinds=None, width=1800):
    """Every variant at true scale (as placed, mid-range), a row per kind, in mist light. The banded
    staff at the left of each row is 2 m, banded each half metre."""
    by = library(); scene = bpy.context.scene
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    kinds = kinds or [k for k in RANGE if k in by]
    y = 0.0; span = 0.0
    def mat(name, rgb, rough=0.9):
        m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = rgb + (1,); b.inputs["Roughness"].default_value = rough; return m
    dark, pale = mat("band_dark", (0.05, 0.045, 0.04)), mat("band_pale", (0.6, 0.57, 0.5))
    for kind in kinds:
        seen = []; x = 1.0; depth = 0.5
        for b in range(4):
            bpy.ops.mesh.primitive_cylinder_add(radius=0.025, depth=0.5, location=(0, y, 0.25 + 0.5 * b)); bpy.context.object.data.materials.append(dark if b % 2 else pale)
        for item, variant in by[kind]:
            if (item["name"], variant) in seen: continue
            seen.append((item["name"], variant)); size = item["variants"][variant]["size_m"]; s = fit(item, variant, kind, 1)
            w = max(size[0], size[1]) * s; o = bpy.data.objects.new(f"{kind}_{item['name']}_{variant}", _mesh(item, variant, kind, None)); scene.collection.objects.link(o)
            o.scale = (s,) * 3; o.location = (x + w / 2, y, 0); x += w + 0.25; depth = max(depth, w)
            if item["name"] in LAY: w = size[2] * s; o.rotation_euler = Euler((0, math.pi / 2 - 0.05, 0)); o.location = (x + w / 2, y, LAY[item["name"]] * s); x += w
        span = max(span, x); y -= depth + 0.8
    bpy.ops.mesh.primitive_plane_add(size=400, location=(0, 0, 0)); bpy.context.object.data.materials.append(mat("earth", (0.16, 0.14, 0.11), 0.95))
    w = bpy.data.worlds.new("mist"); w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.56, 0.62, 0.70, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 0.9; scene.world = w
    sun = bpy.data.lights.new("sun", "SUN"); sun.energy = 1.1; sun.angle = math.radians(35); sun.color = (1.0, 0.95, 0.86)
    so = bpy.data.objects.new("sun", sun); scene.collection.objects.link(so); so.rotation_euler = Euler((math.radians(55), 0, math.radians(40)))
    cam = bpy.data.cameras.new("cam"); cam.type = "ORTHO"; co = bpy.data.objects.new("cam", cam); scene.collection.objects.link(co); scene.camera = co
    tall = -y; pitch = math.radians(62); cam.ortho_scale = span + 1.0
    scene.render.resolution_x = width; scene.render.resolution_y = int(width * (tall * math.cos(pitch) + 2.6) / (span + 1.0))
    centre = Vector((span / 2 - 0.3, y / 2 + 0.6, 0.6)); co.rotation_euler = Euler((pitch, 0, 0)); co.location = centre + Vector((0, -math.sin(pitch), math.cos(pitch))) * 60
    scene.render.engine = "CYCLES"; scene.cycles.samples = 24; scene.cycles.use_denoising = True; scene.view_settings.view_transform = "Filmic" if "Filmic" in [i.identifier for i in type(scene.view_settings).bl_rna.properties["view_transform"].enum_items] else "AgX"
    scene.render.filepath = out; scene.render.image_settings.file_format = "PNG"; bpy.ops.render.render(write_still=True)
    print("sheet", out, kinds, scene.render.resolution_x, scene.render.resolution_y)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    if a and a[0] == "prepare": prepare()
    elif a and a[0] == "sheet":      # sheet out.png [kinds,kinds ...]: one image per group of kinds, out-<first kind>.png
        if len(a) < 3: sheet(a[1])
        for g in a[2:]: sheet(a[1].replace(".png", f"-{g.split(',')[0]}.png"), g.split(","))
    else: print(__doc__)
