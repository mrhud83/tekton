"""Places scanned objects from the private asset library at the generator's positions.

The generator writes instances.json beside slice.obj (kind, position, yaw, tilt, scale, pick). The
library is the folder tools/assets/prep-fab.py writes ($TEKTON_FAB, with manifest.json): Fab Standard
License files the owner downloaded, kept in private/, never in git. With no library this does
nothing and the generator's own built props stand in.

Each kind maps to the library items whose names match; `pick` chooses the item and its variant, so a
place always gets the same object. The detail level follows distance to the nearest camera. Stone is
graded to the palette's stone anchor so scans from different quarries sit together.
"""
import bpy, json, math, os
from mathutils import Vector, Euler

# kind -> name fragments of library items that can play it (first that exist are used)
KINDS = {
    "pot": ["pot_clay"], "pitcher": ["clay_pitcher"], "basket": ["basket_wicker"], "sack": ["sack_burlap", "sack_hemp", "sack_jute"],
    "rope": ["rope_coil", "rope_hemp", "tangled_rope"], "firewood": ["firewood"], "ladder": ["ladder"], "spear": ["spear"],
    "tool": ["farm_tool"], "stool": ["wooden_stool"], "bench": ["wooden_bench"], "trough": ["trough"], "millstone": ["millstone"],
    "cart": ["farm_cart"], "rock": ["limestone_rocks"], "stone": ["small_limestone_rock"], "rubble": ["limestone_rubble"],
    "grass": ["dry_grass"], "tallgrass": ["wheat_grass", "dry_grass"], "shrub": ["dead_shrubs"],
    "statue": ["statue"], "plinth": ["plinth"], "capital": ["capital"], "stair": ["stair_stone"], "boat": ["wooden_boat"], "standing": ["limestone_slab"],
}
# kinds whose base colour is brought to an anchor (sRGB), so quarries and fields match the palette
GRADE = {"rock": (172, 158, 136), "stone": (172, 158, 136), "rubble": (166, 152, 130), "grass": (186, 164, 112), "tallgrass": (190, 170, 118), "shrub": (128, 112, 88)}
SATURATION = {"grass": 0.5, "tallgrass": 0.3, "shrub": 0.5, "rock": 0.25, "stone": 0.15, "rubble": 0.2}      # how much of the scan's own colour stays
NEAR, MID = 14.0, 45.0
# Largest believable dimension in metres. Some packs are authored in centimetres and nothing in the file
# says so; a basket 41 "metres" across is 41 cm. Checked by kind, since a cliff really can be 14 m.
LARGEST = {"pot": 2, "pitcher": 1, "basket": 1.5, "sack": 1.5, "rope": 2.5, "firewood": 2, "ladder": 6, "spear": 3.5, "tool": 2.5, "stool": 1,
           "bench": 3, "trough": 4, "millstone": 2, "cart": 5, "rock": 6, "stone": 1, "rubble": 6, "grass": 1.5, "tallgrass": 2, "shrub": 3,
           "statue": 5, "plinth": 3, "capital": 2.5, "stair": 6, "boat": 12, "standing": 4}
# set pieces are brought to a true size, whatever the scan was: (which axis, metres at scale 1)
TRUE_SIZE = {"statue": (2, 1.75), "plinth": (2, 1.0), "boat": (1, 5.2), "standing": (1, 2.1)}
UPRIGHT = {"standing"}      # a slab stood on end, its foot in the earth


def unit_scale(item, variant, kind):
    """1, or 0.01 for a pack in centimetres. Raises if neither gives a believable size."""
    if kind in TRUE_SIZE: axis, metres = TRUE_SIZE[kind]; return metres / item["variants"][variant]["size_m"][axis]
    size = max(item["variants"][variant]["size_m"]); limit = LARGEST[kind]
    for k in (1.0, 0.01):
        if size * k <= limit: return k
    raise ValueError(f"{item['name']} {variant}: {size} m is not a believable {kind}")


def lin(c):
    c = c / 255.0
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def _material(lib, item, kind, finish):
    name = f"scan_{item['name']}_{kind if kind in GRADE else ''}"
    if name in bpy.data.materials: return bpy.data.materials[name]
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; bsdf = nt.nodes["Principled BSDF"]
    def tex(key, data):
        f = item.get("files", {}).get(key)
        if not f: return None
        n = nt.nodes.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(os.path.join(lib, item["name"], f), check_existing=True)
        if data: n.image.colorspace_settings.name = "Non-Color"
        return n
    base = tex("basecolor", False) or tex("base", False)
    if base:
        out = base.outputs["Color"]
        if kind in GRADE and item.get("mean_linear"):
            # pull the scan's own colour most of the way out, then lift it to the anchor's brightness and tint.
            # (A per-channel gain on a dark scan only amplifies its noise.)
            keep = SATURATION.get(kind, 0.4)
            hs = nt.nodes.new("ShaderNodeHueSaturation"); hs.inputs["Saturation"].default_value = keep; nt.links.new(out, hs.inputs["Color"])
            lum = lambda c: 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2]
            anchor = [lin(v) for v in GRADE[kind]]; k = min(1.6 if item.get("files", {}).get("opacity") else 5.0, lum(anchor) / max(lum(item["mean_linear"]), 1e-3))
            tint = [1 + (a_ / lum(anchor) - 1) * (1 - keep) for a_ in anchor]
            g = nt.nodes.new("ShaderNodeMix"); g.data_type = "RGBA"; g.blend_type = "MULTIPLY"; g.inputs["Factor"].default_value = 1.0
            # a Mix node has float, vector and colour sockets under the same names: take the colour ones
            ca = [i for i in g.inputs if i.name == "A" and i.type == "RGBA"][0]; cb = [i for i in g.inputs if i.name == "B" and i.type == "RGBA"][0]
            cb.default_value = (k * tint[0], k * tint[1], k * tint[2], 1); nt.links.new(hs.outputs["Color"], ca)
            out = [o for o in g.outputs if o.type == "RGBA"][0]
            # a lifted scan's palest texels would pass white and render as glowing orange: hold them to a real albedo
            cl = nt.nodes.new("ShaderNodeVectorMath"); cl.operation = "MINIMUM"; cl.inputs[1].default_value = (0.62, 0.56, 0.44) if item.get("files", {}).get("opacity") else (0.72, 0.70, 0.66)
            nt.links.new(out, cl.inputs[0]); out = cl.outputs[0]
        nt.links.new(out, bsdf.inputs["Base Color"])
    rough = tex("roughness", True) or tex("rough", True)
    if rough and not item.get("files", {}).get("opacity"): nt.links.new(rough.outputs["Color"], bsdf.inputs["Roughness"])
    else: bsdf.inputs["Roughness"].default_value = 0.85
    plant = bool(item.get("files", {}).get("opacity"))
    nor = None if plant else tex("normal", True)      # thin blades have no usable tangent frame
    if nor:
        nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(nor.outputs["Color"], nm.inputs["Color"]); nt.links.new(nm.outputs[0], bsdf.inputs["Normal"])
    # opacity maps are for the packs' card levels; the top level is real blade geometry, which goes
    # invisible under them, so alpha is used only for low-triangle (card) variants
    cards = max(l["triangles"] for v in item["variants"].values() for l in v["lods"].values()) < 3000
    op = tex("opacity", True) if cards else None
    if op:
        nt.links.new(op.outputs["Color"], bsdf.inputs["Alpha"])
        tr = tex("translucency", False)
        try: bsdf.inputs["Subsurface Weight"].default_value = 0.0
        except KeyError: pass
    if finish: finish(m)
    return m


_mesh_cache = {}
def _mesh(lib, item, variant, lod):
    key = (item["name"], variant, lod)
    if key in _mesh_cache: return _mesh_cache[key]
    v = item["variants"][variant]; lods = v["lods"]
    label = lod if lod in lods else ("lod1" if "lod1" in lods and lod == "lod2" else sorted(lods)[-1] if lod != "lod0" else sorted(lods)[0])
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(lib, item["name"], lods[label]["file"]))
    new = [o for o in bpy.data.objects if o not in before]
    mesh = next(o.data for o in new if o.type == "MESH")
    for o in new: bpy.data.objects.remove(o)
    mesh.shade_smooth()
    mesh.materials.clear()      # the importer adds one to show vertex colours (plants carry wind weights there)
    _mesh_cache[key] = mesh
    return mesh


def _lamp(coll, inst):
    """A small oil flame in the open: a point of warm light and the glow it is seen by."""
    at = Vector((inst["at"][0], -inst["at"][2], inst["at"][1]))
    l = bpy.data.lights.new("lamp", "POINT"); l.energy = 14.0; l.color = (1.0, 0.56, 0.22); l.shadow_soft_size = 0.03
    o = bpy.data.objects.new("lamp", l); coll.objects.link(o); o.location = at + Vector((0, 0, 0.12))
    m = bpy.data.materials.get("flame")
    if not m:
        m = bpy.data.materials.new("flame"); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Emission Color"].default_value = (1.0, 0.5, 0.16, 1); b.inputs["Emission Strength"].default_value = 9.0
    import bmesh
    me = bpy.data.meshes.new("flame"); bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=6, radius=0.02); bmesh.ops.scale(bm, vec=(1, 1, 2.2), verts=bm.verts); bm.to_mesh(me); bm.free()
    me.materials.append(m); f = bpy.data.objects.new("flame", me); coll.objects.link(f); f.location = at + Vector((0, 0, 0.05))


def load(scene, slice_dir, cam_points, finish=None):
    """Adds the instances to the scene. cam_points: camera positions in Blender axes. finish(material)
    lets the caller add its aerial perspective. Returns the number placed by kind."""
    lib = os.environ.get("TEKTON_FAB"); path = os.path.join(slice_dir, "instances.json")
    import nature      # CC0 scans: all of the natural kinds with no private library, a share of them beside one
    if not lib or not os.path.exists(os.path.join(lib, "manifest.json")) or not os.path.exists(path): return nature.load(scene, slice_dir, cam_points, finish)
    items = [i for i in json.load(open(os.path.join(lib, "manifest.json"))) if i.get("kind") == "scan" and i.get("variants")]
    by_kind = {k: [i for i in items if any(f in i["name"] for f in frags)] for k, frags in KINDS.items()}
    coll = bpy.data.collections.new("scans"); scene.collection.children.link(coll); count = {}
    for n, inst in enumerate(json.load(open(path))):
        if inst["kind"] == "lamp": _lamp(coll, inst); count["lamp"] = count.get("lamp", 0) + 1; continue
        pool = by_kind.get(inst["kind"])
        if not pool or nature.takes(inst, len(pool)): continue
        item = pool[inst["pick"] % len(pool)]; names = sorted(item["variants"]); variant = names[(inst["pick"] // 7) % len(names)]
        at = Vector((inst["at"][0], -inst["at"][2], inst["at"][1]))      # file (x, y up, z south) -> Blender (x, y north, z up)
        d = min(((at - c).length for c in cam_points), default=0.0)
        mesh = _mesh(lib, item, variant, "lod0" if d < NEAR else "lod1" if d < MID else "lod2")
        if not mesh.materials: mesh.materials.append(_material(lib, item, inst["kind"], finish))
        o = bpy.data.objects.new(f"scan_{inst['kind']}_{n}", mesh); coll.objects.link(o)
        o.location = at; o.scale = (inst["scale"] * unit_scale(item, variant, inst["kind"]),) * 3
        o.rotation_euler = Euler((inst.get("tilt", 0.0) * (0.3 if inst["kind"] == "rock" else 1.0), 0.0, inst["yaw"]), "ZXY"); nature.sink(o, inst["kind"])
        if inst["kind"] in UPRIGHT: o.rotation_euler = Euler((math.radians(84), 0.0, inst["yaw"]), "ZXY"); o.location.z += 0.75
        count[inst["kind"]] = count.get(inst["kind"], 0) + 1
    for k, v in nature.load(scene, slice_dir, cam_points, finish, {k: len(v) for k, v in by_kind.items()}).items(): count[k] = count.get(k, 0) + v
    return count
