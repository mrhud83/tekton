"""Real trees: whole scanned and hand-built CC0 trees (Poly Haven), standing where the generator says.

    node tools/assets/fetch-polyhaven.mjs island_tree_01 ... --res 2k       # the ids in ITEMS, never into git
    blender -b --python tools/lookdev/trees.py -- prepare                   # -> $TEKTON_ASSET_CACHE/trees/trees.blend
    blender -b --python tools/lookdev/trees.py -- sheet out.png

The generator writes trees.json (kind, at, size, yaw, id). Every tree of one variant shares one mesh, so
five thousand cost little more memory than ten. A grove keeps its species: which tree stands where
comes from slow noise over the ground, never from a dice throw per tree.
"""
import bpy, json, math, os, sys
from mathutils import Vector, Matrix, Euler
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

CACHE = os.environ.get("TEKTON_ASSET_CACHE", os.path.expanduser("~/tekton-asset-cache"))
LIB, OUT, RES = os.path.join(CACHE, "polyhaven"), os.path.join(CACHE, "trees"), "2k"
BLEND, INDEX = os.path.join(OUT, "trees.blend"), os.path.join(OUT, "index.json")
ITEMS = ["island_tree_01", "island_tree_02", "island_tree_03", "tree_small_02", "searsia_burchellii", "searsia_lucida",
         "pine_sapling_medium", "pine_tree_01", "jacaranda_tree"]
LEAFY = ("leaves", "leaf", "twig")


def _material(mat, folder):
    """The scan's own maps, plus what the glTF leaves out: the cut-out of each leaf, and light coming through it."""
    nt = mat.node_tree; maps = {}
    for n in nt.nodes:
        if n.type == "TEX_IMAGE" and n.image:
            f = os.path.basename(bpy.path.abspath(n.image.filepath)) or n.image.name
            for k in ("diff", "nor_gl", "arm"):
                if f"_{k}_" in f: maps[k] = os.path.join(folder, "textures", f)
    if "diff" not in maps: print("  no maps in", mat.name); return
    alpha = maps["diff"].replace("_diff_", "_alpha_").rsplit(".", 1)[0] + ".png"
    nt.nodes.clear(); new, link = nt.nodes.new, nt.links.new
    def tex(path, data):
        t = new("ShaderNodeTexImage"); t.image = bpy.data.images.load(path, check_existing=True)
        if data: t.image.colorspace_settings.name = "Non-Color"
        return t
    out, b = new("ShaderNodeOutputMaterial"), new("ShaderNodeBsdfPrincipled"); d = tex(maps["diff"], False)
    leafy = any(w in mat.name.lower() for w in LEAFY)
    oi, hs = new("ShaderNodeObjectInfo"), new("ShaderNodeHueSaturation"); link(d.outputs["Color"], hs.inputs["Color"])
    def rnd(lo, hi, k):   # each tree a little its own colour
        m = new("ShaderNodeMath"); m.operation = "MULTIPLY"; link(oi.outputs["Random"], m.inputs[0]); m.inputs[1].default_value = k
        f = new("ShaderNodeMath"); f.operation = "FRACT"; link(m.outputs[0], f.inputs[0]); r = new("ShaderNodeMapRange"); link(f.outputs[0], r.inputs["Value"]); r.inputs["To Min"].default_value = lo; r.inputs["To Max"].default_value = hi; return r.outputs["Result"]
    link(rnd(0.485, 0.515, 7.0), hs.inputs["Hue"]); link(rnd(0.80, 1.05, 13.0), hs.inputs["Value"]); hs.inputs["Saturation"].default_value = 0.86 if leafy else 0.9
    link(hs.outputs["Color"], b.inputs["Base Color"]); b.inputs["Specular IOR Level"].default_value = 0.35 if leafy else 0.25
    if "arm" in maps: s = new("ShaderNodeSeparateColor"); link(tex(maps["arm"], True).outputs["Color"], s.inputs[0]); link(s.outputs["Green"], b.inputs["Roughness"])
    if "nor_gl" in maps: n = new("ShaderNodeNormalMap"); link(tex(maps["nor_gl"], True).outputs["Color"], n.inputs["Color"]); link(n.outputs[0], b.inputs["Normal"])
    sh = b.outputs[0]
    if leafy:
        t, mx = new("ShaderNodeBsdfTranslucent"), new("ShaderNodeMixShader"); g = new("ShaderNodeHueSaturation"); link(hs.outputs["Color"], g.inputs["Color"]); g.inputs["Saturation"].default_value = 1.2; g.inputs["Value"].default_value = 1.5
        link(g.outputs[0], t.inputs["Color"]); mx.inputs[0].default_value = 0.32; link(sh, mx.inputs[1]); link(t.outputs[0], mx.inputs[2]); sh = mx.outputs[0]
        if os.path.exists(alpha):
            a, c, tr, m2 = tex(alpha, True), new("ShaderNodeMath"), new("ShaderNodeBsdfTransparent"), new("ShaderNodeMixShader"); c.operation = "GREATER_THAN"; c.inputs[1].default_value = 0.4
            link(a.outputs["Color"], c.inputs[0]); link(c.outputs[0], m2.inputs[0]); link(tr.outputs[0], m2.inputs[1]); link(sh, m2.inputs[2]); sh = m2.outputs[0]
        else: print("  no cut-out for", mat.name)
    link(sh, out.inputs["Surface"])


def prepare(items=ITEMS):
    import numpy as np
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    index, keep = {}, set()
    for name in items:
        folder = os.path.join(LIB, name, RES); path = os.path.join(folder, f"{name}_{RES}.gltf")
        if not os.path.exists(path): print("missing", name); continue
        before = set(bpy.data.objects); old = set(bpy.data.materials); bpy.ops.import_scene.gltf(filepath=path)
        bpy.context.view_layer.update(); new = [o for o in bpy.data.objects if o not in before]
        for m in set(bpy.data.materials) - old: _material(m, folder)
        for o in sorted((o for o in new if o.type == "MESH"), key=lambda o: o.name):
            if "LOD" in o.name and "LOD0" not in o.name: continue
            me = o.data; me.transform(o.matrix_world); n = len(me.vertices); co = np.empty(n * 3, "float32"); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
            lo, hi = co.min(0), co.max(0); foot = co[co[:, 2] < lo[2] + 0.03 * (hi[2] - lo[2])]; c = np.median(foot, axis=0)      # stand it on its bole, not on the middle of its crown
            me.transform(Matrix.Translation((-float(c[0]), -float(c[1]), -float(lo[2])))); key = "tree_" + o.name.replace("_LOD0", "").split(".")[0]; me.name = key; me.use_fake_user = True; keep.add(me)
            index[key] = {"item": name, "height": round(float(hi[2] - lo[2]), 2), "span": round(float(max(hi[0] - lo[0], hi[1] - lo[1])), 2), "triangles": len(me.loop_triangles) or sum(1 for _ in me.polygons)}
            print("prepared", key, index[key])
        for o in new: bpy.data.objects.remove(o)
    os.makedirs(OUT, exist_ok=True); bpy.data.libraries.write(BLEND, keep, path_remap="ABSOLUTE", fake_user=True); json.dump(index, open(INDEX, "w"), indent=1)
    print("wrote", BLEND, round(os.path.getsize(BLEND) / 1e6), "MB")


def meshes(names):
    with bpy.data.libraries.load(BLEND, link=False) as (src, dst): dst.meshes = [n for n in src.meshes if n in names]
    return {m.name.split(".")[0]: m for m in dst.meshes}


# what stands for each kind the generator names: (tree, its height range here in metres). Sizes given as a crown span are turned to a height by the tree's own shape.
BROAD = [("tree_island_tree_01", 4.5, 8.0), ("tree_island_tree_02", 3.4, 6.0), ("tree_tree_small_02", 4.5, 8.5), ("tree_island_tree_03", 2.6, 4.2), ("tree_searsia_burchellii_large", 2.8, 4.4)]
TALL = [("tree_pine_tree_01_b", 11.0, 16.0), ("tree_pine_tree_01_c", 12.0, 18.0), ("tree_pine_sapling_medium_a", 8.0, 12.5), ("tree_pine_sapling_medium_b", 6.5, 10.0), ("tree_pine_sapling_medium_c", 5.0, 8.0)]
GIANT = [("tree_jacaranda_tree", 9.0, 15.0)]
UNDER = ["tree_searsia_lucida_a", "tree_searsia_lucida_b", "tree_searsia_burchellii_medium"]
SPAN = ("olive", "fig", "oak")

def _u(*k):
    v = 2166136261
    for x in k: v = ((v ^ (int(x) & 0xffffffff)) * 16777619) & 0xffffffff; v ^= v >> 15; v = (v * 2246822519) & 0xffffffff; v ^= v >> 13
    return v / 4294967296.0

def _slow(x, y, size, seed):
    """Smooth noise 0..1 over the ground, so neighbours belong together."""
    x, y = x / size + 1000, y / size + 1000; i, j = math.floor(x), math.floor(y); f, g = x - i, y - j; f, g = f * f * (3 - 2 * f), g * g * (3 - 2 * g)
    return (_u(i, j, seed) * (1 - f) + _u(i + 1, j, seed) * f) * (1 - g) + (_u(i, j + 1, seed) * (1 - f) + _u(i + 1, j + 1, seed) * f) * g

def choose(t):
    """(tree, height) for one entry of trees.json."""
    x, y, z = t["at"]; a, b, c = (_u(round(x * 20), round(z * 20), k) for k in (1, 2, 3)); grove = _slow(x, z, 46.0, 5); wet = _slow(x, z, 90.0, 8)
    if t["great"]: return GIANT[0][0], 14.0
    k = t["kind"]
    if k in ("pine", "cypress"): pool = TALL if k == "pine" else TALL[2:]
    elif k == "oak": pool = GIANT if a < 0.35 else BROAD[:3]
    elif k == "wood": pool = (TALL if grove > 0.52 else (GIANT if a < 0.10 else BROAD[:3])) if b > 0.12 else BROAD
    else: pool = BROAD
    main = int(wet * 0.999 * len(pool)); name, lo, hi = pool[main if c < 0.6 else int(a * 0.999 * len(pool))]      # one species leads a grove, others mix in
    return name, lo + (hi - lo) * (0.25 * a + 0.75 * min(1.0, max(0.0, (t["size"] - 3.5) / 6.5))) * (0.8 + 0.4 * c)

def load(scene, slice_dir, finish=None):
    path = os.path.join(slice_dir, "trees.json")
    if not os.path.exists(path) or not os.path.exists(BLEND): return 0
    idx = json.load(open(INDEX)); todo = []
    reach = float(os.environ.get("TEKTON_TREE_REACH", "1e9")); eye = json.load(open(os.path.join(slice_dir, "frames.json")))["cameras"][0]["at"]      # a small machine draws the near ones only
    for t in json.load(open(path)):
        if math.hypot(t["at"][0] - eye[0], t["at"][2] - eye[2]) > reach and not t["great"]: continue
        if t["kind"] == "cypress" and _u(round(t["at"][0] * 20), round(t["at"][2] * 20), 21) > 0.35: continue      # few trees (owner): thin the rows
        name, h = choose(t)
        if name not in idx: name = min(idx, key=lambda k: abs(idx[k]["height"] - h) + (0 if idx[k]["height"] > 2.4 else 50))      # a library with fewer trees still works
        todo.append((name, h / idx[name]["height"], t))
        x, y, z = t["at"]
        if t["kind"] == "wood" and _u(round(x * 20), round(z * 20), 4) < 0.2:      # what grows in the half shade beneath
            q = 6.283 * _u(round(x * 20), round(z * 20), 5); u = UNDER[int(_u(round(x * 20), round(z * 20), 6) * 0.999 * len(UNDER))]
            if u in idx: todo.append((u, 0.7 + 0.6 * _u(round(x * 20), 7), {**t, "at": [x + 1.4 * math.cos(q), y, z + 1.4 * math.sin(q)], "yaw": q, "great": False}))
    if not todo: return 0
    ms = meshes({n for n, _, _ in todo}); coll = bpy.data.collections.new("trees"); scene.collection.children.link(coll)
    if finish:
        for m in {m for me in ms.values() for m in me.materials if m}: finish(m)
    for i, (name, s, t) in enumerate(todo):
        x, y, z = t["at"]; o = bpy.data.objects.new(f"standing_{i}", ms[name]); coll.objects.link(o); a, b = _u(i, 11) - 0.5, _u(i, 12) - 0.5
        o.location = (x, -z, y - 0.05 * s); k = 1 + 0.16 * a; o.scale = (s * k, s * k, s); lean = 0.0 if t["great"] else 0.07
        o.rotation_euler = Euler((lean * a, lean * b, t["yaw"]))
    scene.cycles.transparent_max_bounces = 48
    return len(todo)


def sheet(out):
    """Every tree side by side at true size against a pale sky; the staff at the left is 2 m."""
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    idx = json.load(open(INDEX)); ms = meshes(set(idx)); sc = bpy.context.scene; x = 0.0; top = 1.0
    bpy.ops.mesh.primitive_cylinder_add(radius=0.05, depth=2, location=(-1, 0, 1))
    for k in sorted(idx, key=lambda k: idx[k]["height"]):
        w = idx[k]["span"]; o = bpy.data.objects.new(k, ms[k]); sc.collection.objects.link(o); o.location = (x + w / 2 + 0.3, 0, 0); print("sheet", k, round(x + w / 2, 1)); x += w + 0.6; top = max(top, idx[k]["height"])
    bpy.ops.mesh.primitive_plane_add(size=400); g = bpy.data.materials.new("g"); g.use_nodes = True; g.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.12, 0.12, 0.08, 1); bpy.context.object.data.materials.append(g)
    sun = bpy.data.objects.new("s", bpy.data.lights.new("s", "SUN")); sun.data.energy = 3; sun.data.angle = 0.05; sun.rotation_euler = (0.9, 0.1, 0.7); sc.collection.objects.link(sun)
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.62, 0.68, 1)
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = "ORTHO"; cam.data.ortho_scale = x + 2; cam.location = (x / 2 - 0.5, -60, top / 2); cam.rotation_euler = (math.pi / 2, 0, 0)
    r = sc.render; r.engine = "CYCLES"; sc.cycles.samples = 24; sc.cycles.use_denoising = True; sc.cycles.transparent_max_bounces = 48; r.resolution_x = 2000; r.resolution_y = int(2000 * (top + 1) / (x + 2)); r.filepath = out
    if os.environ.get("TEKTON_DEVICE") == "GPU":
        p = bpy.context.preferences.addons["cycles"].preferences; p.compute_device_type = "METAL"; p.get_devices()
        for d in p.devices: d.use = True
        sc.cycles.device = "GPU"
    bpy.ops.render.render(write_still=True); print("sheet", out)


if __name__ == "__main__" and "--" in sys.argv:
    a = sys.argv[sys.argv.index("--") + 1:]
    if a[0] == "prepare": prepare(a[1:] or ITEMS)
    elif a[0] == "sheet": sheet(a[1])
