"""Look-development renders of a generated slice in headless Blender (Cycles).

    python render.py <slice dir> <out dir> [--mode grey|look] [--cams street,reverse] [--samples 64] [--width 1280] [--paint 0|1]
        [--passes-only] (small machines: run once with it, then again without; the fog's passes are kept between)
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
scene.cycles.use_denoising = True; scene.cycles.max_bounces = 6; scene.cycles.transparent_max_bounces = 32; scene.cycles.diffuse_bounces = 3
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
def mem(what):
    """Hands freed memory back to the system (Linux), and with TEKTON_MEM set says how much is in use."""
    if not sys.platform.startswith("linux"): return
    import ctypes; ctypes.CDLL("libc.so.6").malloc_trim(0)
    if os.environ.get("TEKTON_MEM"): print("mem", what, int(open("/proc/self/statm").read().split()[1]) * 4 // 1024, "MB", flush=True)
mem("import")
for o in objs:
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005); bm.to_mesh(o.data); bm.free()
    o.data.shade_smooth(); o.data.set_sharp_from_angle(angle=math.radians(35 if o.name.split(".")[0] not in ("leaf", "land", "ground", "grass") else 80))
mem("normals")
far = None   # the generator now builds the land beyond the map

# ---- materials ----
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import materials, grade
WEATHER = opt("--weather", "clear")
L = dict(grade.LIGHT); L.update(grade.WEATHER[WEATHER])
if "haze" in L and MODE == "look": import look; look.HAZE = L["haze"]
if MODE == "look": import look; look.WET = float(opt("--wet", L.get("wet", 0.4)))
materials.apply(objs, far, MODE, paint=PAINT)
# scanned objects from the private library ($TEKTON_FAB), at the generator's positions
import scans
_cam_points = [Vector((c["at"][0], -c["at"][2], c["at"][1])) for c in frames["cameras"] if c["name"] in CAMS]
print("scans", scans.load(scene, SLICE, _cam_points, finish=(__import__("look").aerial if MODE == "look" else None)))

to_bl_ = lambda p: Vector((p[0], -p[2], p[1]))
import trees, fire
if os.environ.get("TEKTON_LOWMEM"):   # small machines: textures capped at 1k and a compact geometry index; for small frames only
    scene.render.use_simplify = True; scene.cycles.texture_limit_render = "1024"; scene.cycles.debug_use_compact_bvh = True
print("standing trees", trees.load(scene, SLICE, finish=(__import__("look").aerial if MODE == "look" else None)))
# ---- light: one sun and a gradient sky, values from grade.LIGHT (docs/LIGHTING.md) ----
if "--light" in argv: L.update(json.load(open(opt("--light", ""))))
PASS = opt("--pass", "all")   # all | sun | sky : calibration renders one light at a time
if "sun_ahead" in L:   # the sun stands this many degrees to the right of the first camera's view, low, so mist glows
    _c = next(c for c in frames["cameras"] if c["name"] in CAMS); _v = math.atan2(-(_c["look"][2] - _c["at"][2]), _c["look"][0] - _c["at"][0]) - math.radians(L["sun_ahead"])
    frames["sunElevation"] = L["sun_elevation"]; frames["sunDir"] = [-math.cos(_v), math.sin(_v)]
el = math.radians(frames["sunElevation"]); dx, dz = frames["sunDir"]   # plan direction the light travels, file axes (x east, z south)
travel = Vector((dx * math.cos(el), -dz * math.cos(el), -math.sin(el))).normalized()   # Blender axes: x east, y north, z up
sun = bpy.data.lights.new("sun", "SUN"); sun.angle = math.radians(L.get("sun_angle", 0.55)); sun.color = L["sun_color"]
sun.energy = float(opt("--sun", L["sun_strength"])) if PASS != "sky" else 0.0
so = bpy.data.objects.new("sun", sun); scene.collection.objects.link(so)
so.rotation_mode = "QUATERNION"; so.rotation_quaternion = travel.to_track_quat("-Z", "Y")
GAPS, SHIFT = None, (0.0, 0.0)
if "cloud" in L:   # the cloud as a shadow-only sheet, its gaps from the map the mist also reads
    import mist, numpy as np
    GAPS = mist.cloud_gaps(L["cloud"]); n_ = len(GAPS); ts = -travel
    c_ = next(c for c in frames["cameras"] if c["name"] in CAMS); a_, b_ = Vector((c_["at"][0], -c_["at"][2], c_["at"][1])), Vector((c_["look"][0], -c_["look"][2], c_["look"][1]))
    want = a_ + (b_ - a_).normalized() * 17.0; want.z = 0
    # shift the cloud so that a wide gap lights the middle ground of the first camera
    k_ = np.exp(-((np.arange(n_) - n_ / 2) ** 2) / (2 * 9.0 ** 2)); K = np.fft.fft2(np.fft.ifftshift(np.outer(k_, k_))); soft = np.fft.ifft2(np.fft.fft2(GAPS) * K).real
    wide = np.exp(-((np.arange(n_) - n_ / 2) ** 2) / (2 * 40.0 ** 2)); W = np.fft.fft2(np.fft.ifftshift(np.outer(wide, wide))); area = np.fft.ifft2(np.fft.fft2(GAPS) * W).real
    j_, i_ = np.unravel_index(np.argmax(soft / soft.max() - 0.8 * area / area.max()), soft.shape); t_ = mist.CLOUD_HEIGHT / ts.z
    SHIFT = (want.x + ts.x * t_ - (i_ + 0.5) / n_ * mist.CLOUD_TILE, want.y + ts.y * t_ - (j_ + 0.5) / n_ * mist.CLOUD_TILE)
    R = 9 * mist.CLOUD_TILE; me_ = bpy.data.meshes.new("cloudsheet"); H_ = mist.CLOUD_HEIGHT
    me_.from_pydata([(SHIFT[0] + sx * R, SHIFT[1] + sy * R, H_) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))], [], [(0, 1, 2, 3)]); uv_ = me_.uv_layers.new()
    for q_, (u_, v_) in enumerate(((-9, -9), (9, -9), (9, 9), (-9, 9))): uv_.data[q_].uv = (u_, v_)
    img_ = bpy.data.images.new("gaps", n_, n_, float_buffer=True, is_data=True); px = np.ones((n_, n_, 4), "float32"); px[..., :3] = GAPS[..., None]; img_.pixels.foreach_set(px.ravel()); img_.update()
    mc = bpy.data.materials.new("cloudsheet"); mc.use_nodes = True; tr = mc.node_tree; tr.nodes.clear()
    ti, tb, to_ = tr.nodes.new("ShaderNodeTexImage"), tr.nodes.new("ShaderNodeBsdfTransparent"), tr.nodes.new("ShaderNodeOutputMaterial"); ti.image = img_
    tr.links.new(ti.outputs["Color"], tb.inputs["Color"]); tr.links.new(tb.outputs[0], to_.inputs[0]); me_.materials.append(mc)
    sheet = bpy.data.objects.new("cloudsheet", me_); scene.collection.objects.link(sheet)
    sheet.visible_camera = sheet.visible_diffuse = sheet.visible_glossy = sheet.visible_transmission = False
LAMPS = [fire.build(scene, to_bl_(p["at"]), to_bl_(p["door"]), to_bl_(p["out"]), p["half"], p["strength"] * L.get("fire", 1.0), p["size"], i) for i, p in enumerate(frames.get("lamps", []))]
world = bpy.data.worlds.new("sky"); scene.world = world; world.use_nodes = True
if GAPS is not None: world.cycles.sampling_method = "NONE"   # sky light must not be shadowed by the cloud sheet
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
mem("scene")
def to_bl(p):  # file axes (x, y up, z south) -> Blender (x, y north, z up)
    return Vector((p[0], -p[2], p[1]))
def _hole(m):
    """The socket that says where a material has a hole: Principled's Alpha, or the mask that mixes in a Transparent."""
    for n in m.node_tree.nodes:
        if n.type == "BSDF_PRINCIPLED" and n.inputs["Alpha"].is_linked: return n.inputs["Alpha"].links[0].from_socket
        if n.type == "MIX_SHADER" and n.inputs[0].is_linked and n.inputs[1].is_linked and n.inputs[1].links[0].from_node.type == "BSDF_TRANSPARENT": return n.inputs[0].links[0].from_socket
def _cutouts(shift):
    """The position material for every surface with a cut-out (leaves): the holes must stay holes, or the fog
    is worked out for a solid card and leaves a smudge round each spray."""
    out = {}
    for m in list(bpy.data.materials):
        if not m.use_nodes or not m.node_tree or m.users == 0 or m.name.startswith("pos:"): continue
        if not _hole(m): continue
        c = bpy.data.materials.get("pos:" + m.name)
        if not c:
            c = m.copy(); c.name = "pos:" + m.name; t = c.node_tree
            al = _hole(c)
            for n in [n for n in t.nodes if n.type == "OUTPUT_MATERIAL"]: t.nodes.remove(n)
            ge, ad, em, tr, mx, ou = (t.nodes.new("ShaderNode" + k) for k in ("NewGeometry", "VectorMath", "Emission", "BsdfTransparent", "MixShader", "OutputMaterial"))
            ad.inputs[1].default_value = (shift,) * 3; t.links.new(ge.outputs["Position"], ad.inputs[0]); t.links.new(ad.outputs[0], em.inputs["Color"])
            t.links.new(al, mx.inputs[0]); t.links.new(tr.outputs[0], mx.inputs[1]); t.links.new(em.outputs[0], mx.inputs[2]); t.links.new(mx.outputs[0], ou.inputs["Surface"])
        out[m.name] = c
    return out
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
    vl.material_override = mt; scene.cycles.samples = 16; scene.cycles.transparent_max_bounces = 64; scene.cycles.use_denoising = False; scene.render.film_transparent = True
    im.color_mode = "RGBA"; im.color_depth = "32"; scene.render.filepath = path; scene.cycles.sample_clamp_direct = scene.cycles.sample_clamp_indirect = 0
    # emission cannot be negative: shift everything up, and back again below
    sh = 100000.0; e_ = mt.node_tree.nodes["Emission"]; g_ = mt.node_tree.nodes["Geometry"]
    if "Vector Math" not in mt.node_tree.nodes:
        v = mt.node_tree.nodes.new("ShaderNodeVectorMath"); v.inputs[1].default_value = (sh,) * 3
        mt.node_tree.links.new(g_.outputs["Position"], v.inputs[0]); mt.node_tree.links.new(v.outputs[0], e_.inputs["Color"])
    # a surface with holes keeps them; everything else takes the plain position material
    cut = _cutouts(sh); vl.material_override = None; old = []
    for me in {o.data for o in bpy.data.objects if o.type == "MESH"}:
        if not me.materials: me.materials.append(None)
        for i, m in enumerate(me.materials): old.append((me, i, m)); me.materials[i] = cut.get(m.name, mt) if m else mt
    slots = [(s, s.material) for o in bpy.data.objects if o.type == "MESH" for s in o.material_slots if s.link == "OBJECT"]
    for s, m in slots: s.material = cut.get(m.name, mt) if m else mt
    bpy.ops.render.render(write_still=True)
    for me, i, m in old: me.materials[i] = m
    for s, m in slots: s.material = m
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
    scene.camera = co; bpy.context.view_layer.update()   # the fog needs the camera's turn before any render has run
    if MODE == "look": trees.clear_way(at, look, 2.7 if cam["name"] == "follow" else 0)
    stem = os.path.join(OUT, f"{cam['name']}-{MODE}{'-paint' if PAINT else ''}{'' if WEATHER == 'clear' else '-' + WEATHER}" + ("" if PASS == "all" else "-" + PASS))
    scene.render.filepath = stem + ".exr"
    t = time.time(); path = stem + ".png"
    post = None
    if WEATHER != "clear":
        import mist, numpy as np
        kept = stem + "-passes.npz"; have = os.path.exists(kept) and "--passes-only" not in argv; saved = np.load(kept) if have else None
        pos, cover = (saved["pos"], saved["cover"]) if have else position_frame(stem + "-pos.exr")
        h, w = cover.shape; ty = math.tan(cd.angle / 2); m = np.array(co.matrix_world.to_3x3() if co.matrix_world else None)
        xs = ((np.arange(w) + 0.5) / w * 2 - 1) * ty * w / h; ys = (1 - (np.arange(h) + 0.5) / h * 2) * ty
        r = np.stack([np.broadcast_to(xs, (h, w)), np.broadcast_to(ys[:, None], (h, w)), np.full((h, w), -1.0)], -1); r /= np.linalg.norm(r, axis=-1, keepdims=True)
        # the sun's own view of the scene around the middle of the shot
        ts_ = -travel; mid_ = at + (look - at).normalized() * 34; sc_ = bpy.data.cameras.new("suncam"); sc_.type = "ORTHO"; sc_.ortho_scale = 130; sc_.clip_end = 3000
        cam_ = bpy.data.objects.new("suncam", sc_); scene.collection.objects.link(cam_); cam_.location = mid_ + ts_ * 400; cam_.rotation_mode = "QUATERNION"; cam_.rotation_quaternion = travel.to_track_quat("-Z", "Y")
        res_ = (scene.render.resolution_x, scene.render.resolution_y); scene.render.resolution_x = scene.render.resolution_y = 1024; scene.camera = cam_; bpy.context.view_layer.update()
        ps_, cs_ = (saved["ps"], saved["cs"]) if have else position_frame(stem + "-sun.exr")
        if have: os.remove(kept)
        if "--passes-only" in argv: np.savez(kept, pos=pos, cover=cover, ps=ps_, cs=cs_); print("passes", cam["name"], round(time.time() - t, 1)); continue
        b_ = np.array(cam_.matrix_world.to_3x3()); s3 = np.array(ts_, "float32")
        shadow = mist.SunShadow(np.array(mid_, "float32"), b_[:, 0].astype("float32"), b_[:, 1].astype("float32"), s3, 130.0, np.where(cs_ > 0.4, ps_ @ s3, -1e9).astype("float32"))
        scene.render.resolution_x, scene.render.resolution_y = res_; scene.camera = co; bpy.data.objects.remove(cam_)
        post = lambda lin: mist.apply(lin, pos, cover, tuple(at), r @ m.T, tuple(-travel), {**mist.MIST, **L.get("mist", {})}, gaps=GAPS, shift=SHIFT, clouds=L.get("clouds", "cloud" in L), shadow=shadow, lamps=LAMPS, hearths=[tuple(to_bl(p)) for p in frames.get("hearths", [])])
        if L.get("collar") and "peak" in frames:
            fog_ = post; pk_ = tuple(to_bl(frames["peak"])); post = lambda lin: mist.collar(fog_(lin), pos, cover, tuple(at), r @ m.T, tuple(-travel), pk_, L["collar"])
    # the frame itself comes last: before it no picture has been loaded, so the passes above cost little memory
    bpy.ops.render.render(write_still=True)
    for im_ in bpy.data.images: im_.buffers_free()
    grade.exr_to_png(stem + ".exr", path, L, post)   # the fixed display grade
    if PASS == "all" and "--keep-exr" not in argv: os.remove(stem + ".exr")
    results.append((cam["name"], round(time.time() - t, 1), path))
for r in results: print("frame", *r)
