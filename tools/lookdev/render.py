"""Look-development renders of a generated slice in headless Blender (Cycles).

    python render.py <slice dir> <out dir> [--mode grey|look] [--cams street,reverse] [--samples 64] [--width 1280] [--paint 0|1]

The slice dir holds slice.obj and frames.json from `dotnet run --project core/Tekton.Cli -- slice
<world> --out <dir>`. The sun, cameras and seed come from frames.json, so frames are repeatable.
`grey` is the neutral pass the brief asks for first (depth, contact, shadow). `look` applies the
material family (tools/lookdev/materials.py) from the asset cache ($TEKTON_ASSET_CACHE).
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
scene = bpy.context.scene
scene.render.engine = "CYCLES"; scene.cycles.device = "CPU"; scene.cycles.samples = SAMPLES
scene.cycles.use_denoising = True; scene.cycles.max_bounces = 6; scene.cycles.diffuse_bounces = 3
scene.render.resolution_x = WIDTH; scene.render.resolution_y = int(WIDTH * 941 / 1672)
scene.view_settings.view_transform = "AgX"; scene.view_settings.exposure = float(opt("--exposure", "-0.35"))
try: scene.view_settings.look = "AgX - Base Contrast"
except TypeError: pass

# ---- geometry ----
bpy.ops.wm.obj_import(filepath=os.path.join(SLICE, "slice.obj"), forward_axis="NEGATIVE_Z", up_axis="Y", import_vertex_groups=False)
objs = [o for o in scene.objects if o.type == "MESH"]
# normals from the (displaced) geometry: smooth within 35 degrees, hard edges beyond
import bmesh
for o in objs:
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005); bm.to_mesh(o.data); bm.free()
    o.data.shade_smooth(); o.data.set_sharp_from_angle(angle=math.radians(35 if o.name.split(".")[0] not in ("leaf", "land", "ground", "grass") else 80))
far = None   # the generator now builds the land beyond the map

# ---- materials ----
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import materials
materials.apply(objs, far, MODE, paint=PAINT)

# ---- light: one sun, a physical sky for fill ----
el = math.radians(frames["sunElevation"]); dx, dz = frames["sunDir"]   # plan direction the light travels, file axes (x east, z south)
travel = Vector((dx * math.cos(el), -dz * math.cos(el), -math.sin(el))).normalized()   # Blender axes: x east, y north, z up
sun = bpy.data.lights.new("sun", "SUN"); sun.energy = float(opt("--sun", "7.5")); sun.angle = math.radians(0.55); sun.color = (1.0, 0.74, 0.52)
so = bpy.data.objects.new("sun", sun); scene.collection.objects.link(so)
so.rotation_mode = "QUATERNION"; so.rotation_quaternion = travel.to_track_quat("-Z", "Y")
world = bpy.data.worlds.new("sky"); scene.world = world; world.use_nodes = True
nt = world.node_tree; bg = nt.nodes["Background"]
sky = nt.nodes.new("ShaderNodeTexSky")
try:
    sky.sun_disc = False
    sky.sun_elevation = el
    sky.sun_rotation = math.atan2(-travel.x, -travel.y) if False else math.atan2(-travel.y, -travel.x) - math.pi / 2
    sky.air_density = 1.0; sky.aerosol_density = 1.6
except AttributeError:
    pass
nt.links.new(sky.outputs[0], bg.inputs[0]); bg.inputs[1].default_value = float(opt("--sky", "0.13"))
if "--haze" in argv: materials.haze(scene, MODE)

# ---- cameras ----
def to_bl(p):  # file axes (x, y up, z south) -> Blender (x, y north, z up)
    return Vector((p[0], -p[2], p[1]))
results = []
for cam in frames["cameras"]:
    if cam["name"] not in CAMS: continue
    cd = bpy.data.cameras.new(cam["name"]); cd.sensor_fit = "VERTICAL"; cd.angle = math.radians(cam["fov"]); cd.clip_end = 12000
    co = bpy.data.objects.new(cam["name"], cd); scene.collection.objects.link(co)
    at, look = to_bl(cam["at"]), to_bl(cam["look"])
    co.location = at; co.rotation_mode = "QUATERNION"; co.rotation_quaternion = (look - at).to_track_quat("-Z", "Y")
    scene.camera = co
    path = os.path.join(OUT, f"{cam['name']}-{MODE}{'-paint' if PAINT else ''}.png")
    scene.render.filepath = path
    t = time.time(); bpy.ops.render.render(write_still=True)
    results.append((cam["name"], round(time.time() - t, 1), path))
for r in results: print("frame", *r)
