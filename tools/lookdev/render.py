"""Look-development renders of a generated slice in headless Blender (Cycles).

    python render.py <slice dir> <out dir> [--mode grey|look] [--cams street,reverse] [--samples 64] [--width 1280] [--paint 0|1]
        [--only land,sea,...] [--pass sun|sky] [--light override.json] [--keep-exr]

The slice dir holds slice.obj and frames.json from `dotnet run --project core/Tekton.Cli -- slice
<world> --out <dir>`. The sun, cameras and seed come from frames.json, so frames are repeatable.
`grey` is the neutral pass the brief asks for first (depth, contact, shadow). `look` applies the
material family (tools/lookdev/materials.py) from the asset cache ($TEKTON_ASSET_CACHE).
Light and the display grade are the fixed values in grade.py, recorded in docs/LIGHTING.md; frames
render to linear EXR and grade.py writes the PNG, so the grade is plain arithmetic Unity can copy.
Never loads a reference picture.
"""
import bpy, json, math, os, sys, time
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
def opt(k, d):
    return argv[argv.index(k) + 1] if k in argv else d
SLICE, OUT = argv[0], argv[1]
MODE = opt("--mode", "grey"); CAMS = opt("--cams", "street,reverse,side,roof,60m,overhead").split(",")
SAMPLES = int(opt("--samples", "64")); WIDTH = int(opt("--width", "1280")); PAINT = float(opt("--paint", "0"))
os.makedirs(OUT, exist_ok=True)
frames = json.load(open(os.path.join(SLICE, "frames.json")))

bpy.ops.wm.read_factory_settings(use_empty=True)
# TEKTON_DEVICE=GPU renders on the machine's GPU (Metal, OptiX, CUDA...: the first kind that has a device)
DEVICE = os.environ.get("TEKTON_DEVICE", "CPU")
if DEVICE == "GPU":
    _p = bpy.context.preferences.addons["cycles"].preferences
    for _kind in ("METAL", "OPTIX", "CUDA", "HIP", "ONEAPI"):
        try: _p.compute_device_type = _kind
        except TypeError: continue
        _p.get_devices()
        if any(d.type == _kind for d in _p.devices):
            for d in _p.devices: d.use = True
            break
# TEKTON_PYLIB: a folder with Pillow, for Blender builds whose Python lacks it
if os.environ.get("TEKTON_PYLIB"): sys.path.insert(0, os.environ["TEKTON_PYLIB"])
scene = bpy.context.scene
scene.render.engine = "CYCLES"; scene.cycles.device = DEVICE; scene.cycles.samples = SAMPLES
scene.cycles.use_denoising = True; scene.cycles.max_bounces = 6; scene.cycles.diffuse_bounces = 3
scene.render.resolution_x = WIDTH; scene.render.resolution_y = int(WIDTH * 941 / 1672)
scene.view_settings.view_transform = "Standard"   # frames are written linear and graded below (grade.py)
scene.render.image_settings.file_format = "OPEN_EXR"; scene.render.image_settings.color_depth = "32"
ONLY = opt("--only", "").split(",") if "--only" in argv else None   # e.g. --only land,sea,ashlar for landscape work

# ---- geometry ----
bpy.ops.wm.obj_import(filepath=os.path.join(SLICE, "slice.obj"), forward_axis="NEGATIVE_Z", up_axis="Y", import_vertex_groups=False)
objs = [o for o in scene.objects if o.type == "MESH"]
if ONLY:
    for o in [o for o in objs if o.name.split(".")[0] not in ONLY]: bpy.data.objects.remove(o)
    objs = [o for o in scene.objects if o.type == "MESH"]
# normals from the (displaced) geometry: smooth within 35 degrees, hard edges beyond
import bmesh
for o in objs:
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005); bm.to_mesh(o.data); bm.free()
    o.data.shade_smooth(); o.data.set_sharp_from_angle(angle=math.radians(35 if o.name.split(".")[0] not in ("leaf", "land", "ground", "grass") else 80))
far = None   # the generator now builds the land beyond the map

# ---- materials ----
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import materials, grade
WEATHER = opt("--weather", "clear")
L = dict(grade.LIGHT); L.update(grade.WEATHER[WEATHER])
if "haze" in L and MODE == "look": import look; look.HAZE = L["haze"]
materials.apply(objs, far, MODE, paint=PAINT)
# scanned objects from the private library ($TEKTON_FAB), at the generator's positions
import scans
_cam_points = [Vector((c["at"][0], -c["at"][2], c["at"][1])) for c in frames["cameras"] if c["name"] in CAMS]
print("scans", scans.load(scene, SLICE, _cam_points, finish=(__import__("look").aerial if MODE == "look" else None)))

# ---- light: one sun and a gradient sky, values from grade.LIGHT (docs/LIGHTING.md) ----
if "--light" in argv: L.update(json.load(open(opt("--light", ""))))
PASS = opt("--pass", "all")   # all | sun | sky : calibration renders one light at a time
el = math.radians(frames["sunElevation"]); dx, dz = frames["sunDir"]   # plan direction the light travels, file axes (x east, z south)
travel = Vector((dx * math.cos(el), -dz * math.cos(el), -math.sin(el))).normalized()   # Blender axes: x east, y north, z up
sun = bpy.data.lights.new("sun", "SUN"); sun.angle = math.radians(L.get("sun_angle", 0.55)); sun.color = L["sun_color"]
sun.energy = float(opt("--sun", L["sun_strength"])) if PASS != "sky" else 0.0
so = bpy.data.objects.new("sun", sun); scene.collection.objects.link(so)
so.rotation_mode = "QUATERNION"; so.rotation_quaternion = travel.to_track_quat("-Z", "Y")
world = bpy.data.worlds.new("sky"); scene.world = world; world.use_nodes = True
nt = world.node_tree; bg = nt.nodes["Background"]
def N(kind, **kw):
    n = nt.nodes.new(kind)
    for k, v in kw.items(): setattr(n, k, v)
    return n
# sky colour by elevation e: horizon + (zenith - horizon) * sin(e)^p ; below the horizon the far ground's glow
tc = N("ShaderNodeTexCoord"); sep = N("ShaderNodeSeparateXYZ"); nt.links.new(tc.outputs["Generated"], sep.inputs[0])
up = N("ShaderNodeMath", operation="MAXIMUM"); nt.links.new(sep.outputs["Z"], up.inputs[0]); up.inputs[1].default_value = 0.0
pw = N("ShaderNodeMath", operation="POWER"); nt.links.new(up.outputs[0], pw.inputs[0]); pw.inputs[1].default_value = L["sky_power"]
m1 = N("ShaderNodeMix", data_type="RGBA"); nt.links.new(pw.outputs[0], m1.inputs["Factor"])
m1.inputs["A"].default_value = (*L["sky_horizon"], 1); m1.inputs["B"].default_value = (*L["sky_zenith"], 1)
dn = N("ShaderNodeMath", operation="MULTIPLY", use_clamp=True); nt.links.new(sep.outputs["Z"], dn.inputs[0]); dn.inputs[1].default_value = -8.0
m2 = N("ShaderNodeMix", data_type="RGBA"); nt.links.new(dn.outputs[0], m2.inputs["Factor"])
nt.links.new(m1.outputs["Result"], m2.inputs["A"]); m2.inputs["B"].default_value = (*L["sky_ground"], 1)
# what lights the scene is the sky times ambient_tint (diffuse rays only): the fill in the concept is
# warmer than its blue sky, as sky fill plus the glow of sunlit land would be; camera and mirror rays see the sky itself
lp = N("ShaderNodeLightPath"); tint = N("ShaderNodeMix", data_type="RGBA", blend_type="MULTIPLY"); tint.inputs["Factor"].default_value = 1.0
nt.links.new(m2.outputs["Result"], tint.inputs["A"]); tint.inputs["B"].default_value = (*(L["ambient_tint"] if PASS == "all" else (1, 1, 1)), 1)
m3 = N("ShaderNodeMix", data_type="RGBA"); nt.links.new(lp.outputs["Is Diffuse Ray"], m3.inputs["Factor"])
nt.links.new(m2.outputs["Result"], m3.inputs["A"]); nt.links.new(tint.outputs["Result"], m3.inputs["B"])
nt.links.new(m3.outputs["Result"], bg.inputs[0]); bg.inputs[1].default_value = float(opt("--sky", L["sky_strength"])) if PASS != "sun" else 0.0

# ---- cameras ----
def to_bl(p):  # file axes (x, y up, z south) -> Blender (x, y north, z up)
    return Vector((p[0], -p[2], p[1]))
def position_frame(path):
    """World position of what each pixel sees, and how much of the pixel is covered: a second, very cheap
    render with every surface showing its own position."""
    import numpy as np
    vl = scene.view_layers[0]; mt = bpy.data.materials.get("position")
    if not mt:
        mt = bpy.data.materials.new("position"); mt.use_nodes = True; t = mt.node_tree; t.nodes.clear()
        g_, e_, o_ = t.nodes.new("ShaderNodeNewGeometry"), t.nodes.new("ShaderNodeEmission"), t.nodes.new("ShaderNodeOutputMaterial")
        t.links.new(g_.outputs["Position"], e_.inputs["Color"]); t.links.new(e_.outputs[0], o_.inputs[0])
    im, keep = scene.render.image_settings, (scene.cycles.samples, scene.cycles.use_denoising, scene.render.film_transparent, scene.render.image_settings.color_mode, scene.render.image_settings.color_depth, scene.render.filepath, scene.cycles.sample_clamp_direct, scene.cycles.sample_clamp_indirect)
    vl.material_override = mt; scene.cycles.samples = 4; scene.cycles.use_denoising = False; scene.render.film_transparent = True
    im.color_mode = "RGBA"; im.color_depth = "32"; scene.render.filepath = path; scene.cycles.sample_clamp_direct = scene.cycles.sample_clamp_indirect = 0
    # emission cannot be negative: shift everything up, and back again below
    sh = 100000.0; e_ = mt.node_tree.nodes["Emission"]; g_ = mt.node_tree.nodes["Geometry"]
    if "Vector Math" not in mt.node_tree.nodes:
        v = mt.node_tree.nodes.new("ShaderNodeVectorMath"); v.inputs[1].default_value = (sh,) * 3
        mt.node_tree.links.new(g_.outputs["Position"], v.inputs[0]); mt.node_tree.links.new(v.outputs[0], e_.inputs["Color"])
    bpy.ops.render.render(write_still=True)
    vl.material_override = None
    scene.cycles.samples, scene.cycles.use_denoising, scene.render.film_transparent, im.color_mode, im.color_depth, scene.render.filepath, scene.cycles.sample_clamp_direct, scene.cycles.sample_clamp_indirect = keep
    img = bpy.data.images.load(path); img.alpha_mode = "CHANNEL_PACKED"; w, h = img.size; a = np.empty(w * h * 4, dtype="float32"); img.pixels.foreach_get(a); bpy.data.images.remove(img); os.remove(path)
    a = a.reshape(h, w, 4)[::-1].astype("float64"); c = a[..., 3]
    return (a[..., :3] / np.maximum(c, 1e-6)[..., None] - sh).astype("float32"), c.astype("float32")
results = []
for cam in frames["cameras"]:
    if cam["name"] not in CAMS: continue
    cd = bpy.data.cameras.new(cam["name"]); cd.sensor_fit = "VERTICAL"; cd.angle = math.radians(cam["fov"]); cd.clip_end = 80000
    co = bpy.data.objects.new(cam["name"], cd); scene.collection.objects.link(co)
    at, look = to_bl(cam["at"]), to_bl(cam["look"])
    co.location = at; co.rotation_mode = "QUATERNION"; co.rotation_quaternion = (look - at).to_track_quat("-Z", "Y")
    scene.camera = co
    stem = os.path.join(OUT, f"{cam['name']}-{MODE}{'-paint' if PAINT else ''}{'' if WEATHER == 'clear' else '-' + WEATHER}" + ("" if PASS == "all" else "-" + PASS))
    scene.render.filepath = stem + ".exr"
    t = time.time(); bpy.ops.render.render(write_still=True)
    path = stem + ".png"
    post = None
    if WEATHER == "mist":
        import mist, numpy as np
        pos, cover = position_frame(stem + "-pos.exr")
        h, w = cover.shape; ty = math.tan(cd.angle / 2); m = np.array(co.matrix_world.to_3x3() if co.matrix_world else None)
        xs = ((np.arange(w) + 0.5) / w * 2 - 1) * ty * w / h; ys = (1 - (np.arange(h) + 0.5) / h * 2) * ty
        r = np.stack([np.broadcast_to(xs, (h, w)), np.broadcast_to(ys[:, None], (h, w)), np.full((h, w), -1.0)], -1); r /= np.linalg.norm(r, axis=-1, keepdims=True)
        post = lambda lin: mist.apply(lin, pos, cover, tuple(at), r @ m.T, tuple(-travel))
    grade.exr_to_png(stem + ".exr", path, L, post)   # the fixed display grade
    if PASS == "all" and "--keep-exr" not in argv: os.remove(stem + ".exr")
    results.append((cam["name"], round(time.time() - t, 1), path))
for r in results: print("frame", *r)
