"""Small kit for the look studies made straight in Blender (interior.py, ruin.py): scanned surfaces laid on hand-made
shapes, and the shapes themselves: field stones, poles, reeds. Every piece is made on its own from the seed."""
import bpy, math, os, random
from mathutils import Vector, Matrix, noise

LIB = os.path.join(os.environ["TEKTON_ASSET_CACHE"], "polyhaven"); rng = random.Random(1); scene = None
def start(seed):
    global scene
    rng.seed(seed); bpy.ops.wm.read_factory_settings(use_empty=True); scene = bpy.context.scene; return scene

# ------------------------------------------------------------------ stuff
def tex(asset, kind):
    for res in ("2k", "1k"):
        d = os.path.join(LIB, asset, res)
        if os.path.isdir(d):
            for f in os.listdir(d):
                if f"_{kind}_" in f: return os.path.join(d, f)
    return None

def stuff(name, asset, scale=1.0, tint=(1, 1, 1), uv=False, vary=0.25, soot=0.0, bump=0.6, rough=None, stretch=(1, 1, 1), spec=0.25):
    """A scanned surface laid from three sides (or along a pole's own length), each piece a little different, blackened toward the roof."""
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); N, L = nt.nodes.new, nt.links.new
    out, b = N("ShaderNodeOutputMaterial"), N("ShaderNodeBsdfPrincipled"); L(b.outputs[0], out.inputs[0]); b.inputs["Specular IOR Level"].default_value = spec
    tc, geo, mp = N("ShaderNodeTexCoord"), N("ShaderNodeNewGeometry"), N("ShaderNodeMapping"); mp.inputs["Scale"].default_value = tuple(s / scale for s in stretch)
    L(tc.outputs["UV" if uv else "Object"], mp.inputs["Vector"]); shift = N("ShaderNodeVectorMath"); shift.operation = "SCALE"; shift.inputs[0].default_value = (17.3, 9.1, 5.7); L(geo.outputs["Random Per Island"], shift.inputs["Scale"]); L(shift.outputs[0], mp.inputs["Location"])
    def im(kind, data):
        f = tex(asset, kind)
        if not f: return None
        t = N("ShaderNodeTexImage"); t.image = bpy.data.images.load(f, check_existing=True); t.image.colorspace_settings.name = "Non-Color" if data else "sRGB"
        if not uv: t.projection = "BOX"; t.projection_blend = 0.3
        L(mp.outputs[0], t.inputs[0]); return t
    def mth(op, a, c):
        n = N("ShaderNodeMath"); n.operation = op; n.use_clamp = op == "SMOOTHMIN"
        for i, v in enumerate((a, c)):
            if isinstance(v, (int, float)): n.inputs[i].default_value = v
            else: L(v, n.inputs[i])
        return n.outputs[0]
    c = im("diff", False); sc = N("ShaderNodeVectorMath"); sc.operation = "MULTIPLY"; L(c.outputs[0], sc.inputs[0]); sc.inputs[1].default_value = tint
    k = mth("ADD", 1 - vary, mth("MULTIPLY", geo.outputs["Random Per Island"], 2 * vary))
    big = N("ShaderNodeTexNoise"); big.inputs["Scale"].default_value = 1.7; big.inputs["Detail"].default_value = 5; L(tc.outputs["Object"], big.inputs["Vector"]); k = mth("MULTIPLY", k, mth("ADD", 0.55, mth("MULTIPLY", big.outputs["Fac"], 0.9)))
    if soot:
        sep = N("ShaderNodeSeparateXYZ"); L(geo.outputs["Position"], sep.inputs[0]); r = N("ShaderNodeMapRange"); r.inputs[1].default_value, r.inputs[2].default_value, r.inputs[3].default_value, r.inputs[4].default_value = 0.9, 2.7, 1.0, 1 - soot
        L(mth("ADD", sep.outputs[2], mth("MULTIPLY", mth("SUBTRACT", big.outputs["Fac"], 0.5), 1.6)), r.inputs[0]); k = mth("MULTIPLY", k, r.outputs[0])
    s2 = N("ShaderNodeVectorMath"); s2.operation = "SCALE"; L(sc.outputs[0], s2.inputs[0]); L(k, s2.inputs["Scale"]); L(s2.outputs[0], b.inputs["Base Color"])
    ro = im("rough", True)
    if ro and rough is None: L(ro.outputs[0], b.inputs["Roughness"])
    else: b.inputs["Roughness"].default_value = rough or 0.88
    h = im("disp", True); bu = N("ShaderNodeBump"); bu.inputs["Strength"].default_value = bump; bu.inputs["Distance"].default_value = 0.012; L((h or c).outputs[0], bu.inputs["Height"]); L(bu.outputs[0], b.inputs["Normal"])
    return m

class Mesh:
    def __init__(s): s.v, s.f, s.u, s.m = [], [], [], []
    def add(s, vs, fs, uv=None, mat=0):
        k = len(s.v); s.v += vs; s.f += [tuple(k + i for i in f) for f in fs]; s.m += [mat] * len(fs)
        for f in fs: s.u += [uv[i] if uv else (0, 0) for i in f]
    def make(s, name, mats, smooth=True):
        me = bpy.data.meshes.new(name); me.from_pydata([tuple(v) for v in s.v], [], s.f); l = me.uv_layers.new(name="UVMap")
        l.data.foreach_set("uv", [c for u in s.u for c in u]); me.polygons.foreach_set("material_index", s.m); me.polygons.foreach_set("use_smooth", [smooth] * len(s.f))
        for m in (mats if isinstance(mats, list) else [mats]): me.materials.append(m)
        me.validate(); o = bpy.data.objects.new(name, me); scene.collection.objects.link(o); return o

def nz(p, s, k=0.0): return noise.noise(Vector((p[0] * s + k, p[1] * s - k * 1.3, p[2] * s + k * 0.7)))

def _ball(sub):
    import bmesh
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0); vs = [v.co.copy() for v in bm.verts]; fs = [tuple(v.index for v in f.verts) for f in bm.faces]; bm.free(); return vs, fs
BALL = _ball(4)

def stone(mesh, at, rot, size, mat, square=0.42, rough=1.0):
    """One field stone: a ball pressed toward a block, its faces split flat at odd angles, then weathered."""
    k = rng.random() * 90; cuts = []
    for _ in range(14):
        n = Vector((rng.gauss(0, 1), rng.gauss(0, 1), rng.gauss(0, 1))).normalized(); cuts.append((n, rng.uniform(0.52, 0.90)))
    vs = []
    for v in BALL[0]:
        p = Vector([math.copysign(abs(c) ** square, c) for c in v]); p = p * (0.92 / max(0.7, p.length ** 0.35))
        for n, d in cuts:
            e = p.dot(n) - d
            if e > 0: p -= n * e * 0.96
        p *= 1 + rough * (0.10 * nz(v, 1.6, k) + 0.05 * nz(v, 4.5, k) + 0.035 * nz(v, 10, k)); q = Vector((p.x * size[0], p.y * size[1], p.z * size[2])); q.rotate(rot); vs.append(at + q)
    mesh.add(vs, BALL[1], mat=mat)

from mathutils import Euler
def pole(mesh, a, b, r0, r1, sides=11, bend=0.03, knots=True, mat=0):
    """A pole with its own bend, taper and swellings; its bark runs along it."""
    a, b = Vector(a), Vector(b); ax = b - a; ln = ax.length; ax.normalize(); s = ax.orthogonal().normalized(); t = ax.cross(s); k = rng.random() * 50; n = max(4, int(ln / 0.07)); vs, uv, fs = [], [], []
    bs, bt = rng.uniform(-1, 1) * bend * ln, rng.uniform(-1, 1) * bend * ln
    for i in range(n + 1):
        f = i / n; c = a + ax * (ln * f) + (s * bs + t * bt) * math.sin(math.pi * f) + (s * nz((f * ln, k, 0), 1.7) + t * nz((f * ln, 0, k), 1.7)) * 0.03 * min(1, ln); r = r0 + (r1 - r0) * f
        for j in range(sides + 1):
            w = 2 * math.pi * j / sides; d = s * math.cos(w) + t * math.sin(w); q = r * (1 + (0.16 * nz((math.cos(w), math.sin(w), f * ln * 3 + k), 1.1) if knots else 0)); vs.append(c + d * q); uv.append((j / sides * 2 * math.pi * r0, f * ln))
    for i in range(n):
        for j in range(sides): p = i * (sides + 1) + j; fs.append((p, p + 1, p + sides + 2, p + sides + 1))
    fs += [tuple(range(sides - 1, -1, -1)), tuple(n * (sides + 1) + j for j in range(sides))]; mesh.add(vs, fs, uv, mat)

def blade(mesh, a, b, w, sag=0.0, mat=0):
    """One reed or straw: a thin three-sided stalk, bowed."""
    a, b = Vector(a), Vector(b); ax = (b - a); s = ax.orthogonal().normalized(); s.rotate(Matrix.Rotation(rng.random() * 6.28, 3, ax.normalized())); t = ax.normalized().cross(s); vs, fs = [], []
    for i in range(4):
        f = i / 3; c = a + ax * f + Vector((0, 0, -sag * math.sin(math.pi * f))); r = w * (1 - 0.45 * f)
        vs += [c + s * r, c - s * r * 0.5 + t * r * 0.8, c - s * r * 0.5 - t * r * 0.8]
    for i in range(3):
        for j in range(3): fs.append((i * 3 + j, i * 3 + (j + 1) % 3, i * 3 + 3 + (j + 1) % 3, i * 3 + 3 + j))
    mesh.add(vs, fs, mat=mat)


def scan(name, at, turn=0.0, size=None, only=0, tilt=(0, 0), link=True):
    """One scanned object, its foot on the ground, `size` metres high."""
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(LIB, name, "2k", f"{name}_2k.gltf")); new = [o for o in bpy.data.objects if o not in before]; ms = sorted((o for o in new if o.type == "MESH"), key=lambda o: o.name); me = ms[only % len(ms)].data; me.transform(ms[only % len(ms)].matrix_world)
    for o in new: bpy.data.objects.remove(o)
    lo = Vector([min(v.co[i] for v in me.vertices) for i in range(3)]); hi = Vector([max(v.co[i] for v in me.vertices) for i in range(3)]); s = size / (hi.z - lo.z) if size else 1; me.transform(Matrix.Scale(s, 4) @ Matrix.Translation((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z))); o = bpy.data.objects.new(name, me); o.location = at; o.rotation_euler = (tilt[0], tilt[1], turn)
    if link: scene.collection.objects.link(o)
    return o
