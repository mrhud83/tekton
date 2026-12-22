"""The inside of the hut, seen sitting by the fire and looking out of the open door.

    python tools/lookdev/interior.py <out.png> [--view picture.png] [--samples 48] [--width 1280] [--height 720] [--seed 1] [--cam wake|hearth]

A look study, made straight in Blender: one round-cornered room of unhewn stone and earth, poles, reed thatch black
with smoke, a fire on the floor. `--view` is a finished frame shown outside the door (a render of the home stays in
private/). Nothing is a repeated piece: every stone, pole and reed is made on its own from the seed.
Two lights only, the fire and the day at the door, and smoke for them to stand in.
"""
import bpy, math, os, random, sys, time
from mathutils import Vector, Matrix, noise
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fire, grade

A = sys.argv[1:]
def opt(k, d): return A[A.index(k) + 1] if k in A else d
OUT, VIEW, SEED, CAM = A[0], opt("--view", None), int(opt("--seed", "1")), opt("--cam", "wake")
LIB = os.path.join(os.environ["TEKTON_ASSET_CACHE"], "polyhaven"); rng = random.Random(SEED); T0 = time.time()
bpy.ops.wm.read_factory_settings(use_empty=True); scene = bpy.context.scene
W, D, EAVE, RIDGE = 2.55, 5.0, 1.72, 3.55            # half width, depth, wall top, ridge
DX0, DX1, DH, WT = 0.10, 1.22, 1.86, 0.62            # the door in the far wall; how thick the walls are
FIRE = Vector((-0.62, 2.45, 0.05))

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

STONE = [stuff("stone_a", "rock_boulder_dry", 0.9, (0.56, 0.60, 0.64), soot=0.5, vary=0.5, bump=1.0), stuff("stone_b", "rock_face_03", 1.1, (0.42, 0.46, 0.52), soot=0.5, vary=0.5, bump=1.0), stuff("stone_c", "rock_pitted_mossy", 0.8, (0.60, 0.62, 0.60), soot=0.45, vary=0.45, bump=1.0)]
HEARTH = stuff("hearthstone", "rock_boulder_dry", 0.7, (0.30, 0.27, 0.25), vary=0.4)
EARTH = stuff("earth", "brown_mud_03", 1.6, (0.62, 0.52, 0.43), vary=0, bump=0.9); FILL = stuff("clay", "brown_mud_03", 0.8, (0.50, 0.40, 0.31), soot=0.6, vary=0)
POLE = stuff("pole", "bark_willow", 0.5, (0.70, 0.56, 0.44), uv=True, soot=0.45, vary=0.3); WOOD = stuff("wood", "weathered_planks", 1.0, (0.62, 0.48, 0.36), uv=True, vary=0.25, soot=0.4); LOGS = stuff("firewood", "bark_brown_02", 0.45, (0.75, 0.62, 0.5), uv=True, vary=0.3)
REED = stuff("reed", "reed_roof_03", 0.6, (1.05, 0.80, 0.50), soot=0.45, vary=0.6, bump=0.2); STRAW = stuff("straw", "reed_roof_03", 0.5, (1.0, 0.80, 0.50), vary=0.45, bump=0.2); HERB = stuff("herb", "reed_roof_03", 0.4, (0.36, 0.38, 0.20), vary=0.6, bump=0.1)
WOOL = stuff("wool", "rough_linen", 0.35, (0.46, 0.37, 0.28), uv=True, vary=0, bump=1.0, spec=0.05); CLOAK = stuff("cloak", "rough_linen", 0.30, (0.30, 0.40, 0.46), uv=True, vary=0, bump=1.0, spec=0.05); ROPE = stuff("rope", "rough_linen", 0.1, (0.55, 0.42, 0.28), uv=True, vary=0.1)
CLAY = stuff("pot", "brown_mud_03", 0.7, (1.7, 1.15, 0.85), vary=0.45, bump=0.35, rough=0.7); IRON = stuff("blackpot", "brown_mud_03", 0.5, (0.09, 0.08, 0.075), vary=0.1, bump=0.4, rough=0.6)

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

def roofz(x): return EAVE + (RIDGE - EAVE) * (1 - abs(x) / (W + 0.35)) + 0.10
# ------------------------------------------------------------------ the shell
def wall(p0, p1, inward, top, hole=None):
    """Field stones laid dry with earth pushed between: big ones low, thin ones to level up, none in line."""
    p0, p1, inn = Vector(p0), Vector(p1), Vector(inward); ax = (p1 - p0).normalized(); ln = (p1 - p0).length; z = 0.0; rows = 0
    while z < top(0.5) + 0.35 and rows < 16:
        big = 0.17 - 0.055 * min(1, z / 1.6); h = big * rng.uniform(0.72, 1.2); u = -rng.uniform(0, 0.3)
        while u < ln + 0.1:
            w = rng.uniform(0.75, 2.3) * h * 1.35; c = u + w / 2; zc = z + h * 0.5 + 0.045 * nz((c * 2, z * 3, 5), 1.0) * 2 + rng.uniform(-0.02, 0.02); u += w * 0.93; hh = h * rng.uniform(0.85, 1.25)
            if zc > top(c / ln) + 0.05: continue
            if hole and hole[0] - w * 0.30 < c < hole[1] + w * 0.30 and zc < hole[2]: continue
            stone(ST, p0 + ax * c + Vector((0, 0, zc)) - inn * (0.16 + rng.uniform(-0.035, 0.03)), Euler((rng.uniform(-0.10, 0.10), rng.uniform(-0.12, 0.12), math.atan2(ax.y, ax.x) + rng.uniform(-0.12, 0.12))), (w * 0.60, 0.20, hh * 0.62), rng.choice((0, 0, 1, 2)))
            if rng.random() < 0.5: s = rng.uniform(0.03, 0.055); stone(ST, p0 + ax * (c + w * 0.5) + Vector((0, 0, zc + hh * 0.5)) - inn * 0.06, Euler((rng.random() * 6, rng.random() * 6, 0)), (s * 1.5, s, s * 0.8), rng.choice((0, 1, 2)))
        z += h * 0.93; rows += 1

ST = Mesh()
wall((-W, D, 0), (W, D, 0), (0, -1, 0), lambda t: 2.05, (DX0 + W, DX1 + W, DH)); wall((-W, 0, 0), (-W, D, 0), (1, 0, 0), lambda t: EAVE); wall((W, D, 0), (W, 0, 0), (-1, 0, 0), lambda t: EAVE); wall((W, 0, 0), (-W, 0, 0), (0, 1, 0), lambda t: 2.0)
for x in (DX0 - 0.13, DX1 + 0.13):        # the jambs go back through the wall's whole thickness
    z = 0
    while z < DH - 0.05: h = rng.uniform(0.16, 0.30); stone(ST, Vector((x + rng.uniform(-0.02, 0.02), D + 0.34, z + h / 2)), Euler((0, rng.uniform(-0.06, 0.06), rng.uniform(-0.05, 0.05))), (0.17, 0.38, h * 0.56), rng.choice((0, 1))); z += h * 0.95
stone(ST, Vector(((DX0 + DX1) / 2, D + 0.22, -0.02)), Euler((0, 0, 0.03)), (0.66, 0.42, 0.07), 0, 0.4)     # the threshold, worn hollow by feet
ST.make("stones", STONE)
def sheet(name, mat, at, nu, nv):
    m = Mesh(); m.add([Vector(at(i / nu, j / nv)) for j in range(nv + 1) for i in range(nu + 1)], [(j * (nu + 1) + i, j * (nu + 1) + i + 1, (j + 1) * (nu + 1) + i + 1, (j + 1) * (nu + 1) + i) for j in range(nv) for i in range(nu)], [(i / nu, j / nv) for j in range(nv + 1) for i in range(nu + 1)]); return m.make(name, mat)
rag = lambda p, a=0.05: a * nz(p, 2.3) + a * 0.5 * nz(p, 7)
for s in (-1, 1): sheet("clayside", FILL, lambda u, v: (s * (W + 0.10 + rag((u * 5, v * 2, s))), u * D, v * (EAVE + 0.3)), 90, 40)
sheet("clayback", FILL, lambda u, v: ((u * 2 - 1) * W, -0.10 + rag((u * 5, 3, v * 2)), v * 3.6), 90, 60)
for u0, u1, z0, z1 in ((-W, DX0 - 0.1, 0, 3.6), (DX1 + 0.1, W, 0, 3.6), (DX0 - 0.1, DX1 + 0.1, DH + 0.12, 3.6)): sheet("clayfront", FILL, lambda u, v: (u0 + (u1 - u0) * u, D + 0.12 + rag((u * 5, 9, v * 2)), z0 + (z1 - z0) * v), 60, 60)
core = Mesh()
def slab(x0, x1, y0, y1, z0, z1): core.add([Vector((x, y, z)) for x in (x0, x1) for y in (y0, y1) for z in (z0, z1)], [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)])
for q in ((-W - 0.7, -W - 0.22, -0.7, D + 0.7, -0.2, EAVE + 0.15), (W + 0.22, W + 0.7, -0.7, D + 0.7, -0.2, EAVE + 0.15), (-W - 0.7, W + 0.7, -0.7, -0.25, -0.2, 3.8), (-W - 0.7, DX0 - 0.16, D + 0.24, D + 0.6, -0.2, 3.8), (DX1 + 0.16, W + 0.7, D + 0.24, D + 0.6, -0.2, 3.8), (DX0 - 0.2, DX1 + 0.2, D + 0.24, D + 0.6, DH + 0.14, 3.8)): slab(*q)
core.make("core", FILL, False)
def floorz(x, y):
    d = math.hypot(x - FIRE.x, y - FIRE.y); path = math.exp(-((x - (0.62 - 0.12 * (D - y))) / 0.42) ** 2) * min(1, max(0, (y - 0.8) / 2))
    return 0.030 * nz((x, y, 0), 0.9) + 0.012 * nz((x, y, 3), 3.1) + 0.005 * nz((x, y, 7), 9) - 0.035 * path - 0.05 * math.exp(-(d / 0.36) ** 2)
sheet("floor", EARTH, lambda u, v: (lambda x, y: (x, y, floorz(x, y)))((u * 2 - 1) * (W + 0.1), v * (D + 2.4) - 0.1), 260, 360)

# ------------------------------------------------------------------ the roof: rafters, laths, and the thatch lying on them
PO = Mesh(); y = -0.05
while y < D + 0.4:
    for s in (-1, 1): r = rng.uniform(0.042, 0.062); pole(PO, (s * (W + 0.12), y + rng.uniform(-0.06, 0.06), EAVE + 0.10), (-s * 0.12, y + rng.uniform(-0.08, 0.08), RIDGE - 0.02), r, r * 0.72)
    y += rng.uniform(0.62, 0.86)
pole(PO, (0, -0.2, RIDGE - 0.10), (0.03, D + 0.4, RIDGE - 0.14), 0.075, 0.062)
for y, dz in ((1.55, 0), (3.75, 0.05)): pole(PO, (-W - 0.1, y, 1.98 + dz), (W + 0.1, y + 0.08, 2.03 + dz), 0.082, 0.068, bend=0.02)      # tie beams
pole(PO, (DX0 - 0.36, D + 0.02, DH + 0.06), (DX1 + 0.38, D + 0.0, DH + 0.09), 0.10, 0.085, bend=0.01); pole(PO, (DX0 - 0.32, D + 0.34, DH + 0.05), (DX1 + 0.35, D + 0.36, DH + 0.07), 0.10, 0.085, bend=0.01)      # the lintel
RE = Mesh(); LA = Mesh()
slope = math.hypot(W + 0.35, RIDGE - EAVE)
for s in (-1, 1):
    ex, ez = -s * (W + 0.35) / slope, (RIDGE - EAVE) / slope; org = Vector((s * (W + 0.35), 0, EAVE + 0.10)); up = Vector((ex, 0, ez)); n = Vector((s * ez, 0, s * -ex)); n = n if n.z > 0 else -n
    d = 0.12
    while d < slope: pole(LA, org + up * d + n * 0.055 + Vector((0, -0.1, 0)), org + up * (d + rng.uniform(-0.05, 0.05)) + n * 0.055 + Vector((0, D + 0.5, 0)), rng.uniform(0.010, 0.018), rng.uniform(0.008, 0.013), 6, 0.006, False); d += rng.uniform(0.15, 0.24)
    for i in range(15000):      # reeds on the laths, in handfuls that lie a little across one another
        y = rng.uniform(-0.1, D + 0.45); d = rng.uniform(-0.25, slope - 0.15); lean = 0.16 * nz((y * 2.2, d * 1.1, s * 4), 1.0) + rng.gauss(0, 0.035); l = rng.uniform(0.5, 0.95); a = org + up * d + n * (0.075 + rng.uniform(0, 0.035)) + Vector((0, y, 0))
        blade(RE, a, a + (up + Vector((0, lean, 0))).normalized() * l + n * rng.uniform(0, 0.03), rng.uniform(0.0022, 0.0045))
    for i in range(420):      # ends that have come loose and hang
        y = rng.uniform(0, D); d = rng.uniform(0.1, slope - 0.2); a = org + up * d + n * 0.05 + Vector((0, y, 0)); blade(RE, a, a - up * rng.uniform(0.05, 0.2) + Vector((rng.uniform(-0.03, 0.03), rng.uniform(-0.06, 0.06), -rng.uniform(0.05, 0.22))), 0.0025, 0.01)
    sheet("roofdark", REED, lambda u, v: org + up * (v * slope) + n * (0.13 + rag((u * 9, v * 4, s))) + Vector((0, u * (D + 0.6) - 0.1, 0)), 60, 40)
# the smoke's own way out: a gap below the ridge, where a little day comes in
RE.make("reeds", REED); LA.make("laths", POLE)

# ------------------------------------------------------------------ what a person keeps
HS = Mesh(); a = 0
while a < 6.05: s = rng.uniform(0.075, 0.125); stone(HS, FIRE + Vector((math.cos(a) * 0.45, math.sin(a) * 0.45, 0.005 + s * 0.3)), Euler((rng.uniform(-0.2, 0.2), rng.uniform(-0.2, 0.2), a + 1.57)), (s * 1.35, s, s * 0.8), 0); a += s * 2.55 / 0.45
HS.make("hearth", HEARTH)
def lathe(mesh, at, prof, seg=56, lump=0.012, tilt=0.0):
    k = rng.random() * 40; vs = []; rot = Euler((tilt, tilt * 0.6, rng.random() * 6))
    for r, z in prof:
        for j in range(seg):
            w = 2 * math.pi * j / seg; q = Vector((r * math.cos(w), r * math.sin(w), z)); q *= 1 + lump * nz((math.cos(w) * 1.2, math.sin(w) * 1.2, z * 5 + k), 1.0) * 2; q.rotate(rot); vs.append(Vector(at) + q)
    n = len(prof); mesh.add(vs, [(i * seg + j, i * seg + (j + 1) % seg, (i + 1) * seg + (j + 1) % seg, (i + 1) * seg + j) for i in range(n - 1) for j in range(seg)])
def pot(r, h, mouth, neck=0.8):
    t = 0.012; out = [(0.0, 0), (r * 0.55, 0.0), (r * 0.62, h * 0.03)] + [(r * (0.62 + 0.38 * math.sin(min(1, f / 0.55) * 1.5708)) if f < 0.55 else r + (mouth * neck - r) * ((f - 0.55) / 0.33) ** 1.4 if f < 0.88 else mouth * (neck + (1 - neck) * (f - 0.88) / 0.12), h * f) for f in [i / 24 for i in range(2, 25)]]
    return out + [(mouth - t * 0.4, h + 0.006), (mouth - t, h)] + [(max(0.004, q[0] - t), q[1]) for q in out[-6:2:-3]]
PT = Mesh(); BK = Mesh()
lathe(BK, FIRE + Vector((0, 0, 0.50)), pot(0.165, 0.23, 0.135), lump=0.006)        # the black pot over the fire, on three poles
top = FIRE + Vector((0.02, 0.0, 1.62))
for a in (0.5, 2.55, 4.6): pole(PO, FIRE + Vector((math.cos(a) * 0.66, math.sin(a) * 0.66, -0.02)), top + Vector((-math.cos(a) * 0.09, -math.sin(a) * 0.09, 0.14)), 0.021, 0.014, 9, 0.02)
RP = Mesh(); pole(RP, top, FIRE + Vector((0, 0, 0.95)), 0.006, 0.006, 6, 0.0, False)
for a in (0.3, 3.44): pole(RP, FIRE + Vector((0, 0, 0.95)), FIRE + Vector((math.cos(a) * 0.14, math.sin(a) * 0.14, 0.72)), 0.004, 0.004, 6, 0.0, False)
for i in range(7): pole(RP, top + Vector((-0.045, -0.045, -0.03 + i * 0.012)), top + Vector((0.045, 0.045, -0.02 + i * 0.011)), 0.007, 0.007, 6, 0.2, False)

PL = Mesh()
def plank(a, b, wide, thick, up=(0, 0, 1), mat=0):
    a, b = Vector(a), Vector(b); ax = b - a; ln = ax.length; ax.normalize(); u = Vector(up); u = (u - ax * u.dot(ax)).normalized(); s = ax.cross(u); k = rng.random() * 50; n = max(6, int(ln / 0.05)); vs, uv, fs = [], [], []; prof = [(-1, -0.7), (-0.93, -1), (0, -1.04), (0.93, -1), (1, -0.7), (1, 0.7), (0.93, 1), (0, 0.96), (-0.93, 1), (-1, 0.7)]; m = len(prof); off = rng.random() * 3
    for i in range(n + 1):
        f = i / n; ww = wide / 2 * (1 + 0.10 * nz((f * ln, k, 0), 2.2)); sw = 0.012 * nz((f * ln, 0, k), 1.3)
        for j, (x, z) in enumerate(prof): vs.append(a + ax * (f * ln + (0.012 * nz((x, k, z), 2) if i in (0, n) else 0)) + s * (x * ww + sw) + u * (z * thick / 2 * (1 + 0.15 * nz((f * ln * 3, x, k), 1.5)) + sw)); uv.append((x * ww + off, f * ln + (0.3 if z > 0 else 0)))
    for i in range(n):
        for j in range(m): p = i * m + j; q = i * m + (j + 1) % m; fs.append((p, q, q + m, p + m))
    fs += [tuple(range(m - 1, -1, -1)), tuple(n * m + j for j in range(m))]; PL.add(vs, fs, uv, mat)
# the door, swung in against the wall, its planks and two ledges
hx, hy, ang = DX1 + 0.02, D - 0.04, math.radians(-78); dr = Vector((math.cos(ang), math.sin(ang), 0)); face = Vector((dr.y, -dr.x, 0)); w = 0.02
while w < 1.02: b = rng.uniform(0.15, 0.24); plank(Vector((hx, hy, 0.05 + rng.uniform(0, 0.03))) + dr * (w + b / 2), Vector((hx, hy, DH - 0.06 + rng.uniform(-0.03, 0.02))) + dr * (w + b / 2), b * 0.965, 0.036, face); w += b
for z in (0.42, 1.42): plank(Vector((hx, hy, z)) + dr * 0.04 + face * -0.035, Vector((hx, hy, z + 0.03)) + dr * 1.0 + face * -0.035, 0.12, 0.034, face); plank(Vector((hx, hy, z)) + dr * 0.04 + face * 0.035, Vector((hx, hy, z + 0.03)) + dr * 1.0 + face * 0.035, 0.12, 0.034, face)
# a shelf on the left wall with its pots, on pegs driven between the stones
sy0, sy1 = 2.7, 4.55; plank((-W + 0.17, sy0, 1.26), (-W + 0.18, sy1, 1.28), 0.27, 0.04)
for y in (2.95, 4.25): pole(PO, (-W - 0.05, y, 1.17), (-W + 0.31, y, 1.215), 0.022, 0.018, 9)
y = sy0 + 0.17
while y < sy1 - 0.1: r = rng.uniform(0.065, 0.125); h = r * rng.uniform(1.5, 2.6); lathe(PT, (-W + 0.18 + rng.uniform(-0.02, 0.03), y, 1.29), pot(r, h, r * rng.uniform(0.45, 0.85), rng.uniform(0.7, 0.95)), 48); y += r * 2 + rng.uniform(0.03, 0.12)
for x, y, r, h in ((-W + 0.42, 4.42, 0.25, 0.62), (-W + 0.36, 3.86, 0.18, 0.40), (-W + 0.80, 4.60, 0.14, 0.27)): lathe(PT, (x, y, floorz(x, y) - 0.015), pot(r, h, r * 0.5, 0.8), lump=0.01, tilt=rng.uniform(-0.03, 0.03))
# herbs drying from the tie beam and the shelf's end
HB = Mesh()
for i in range(9):
    x = -1.95 + i * 0.27 + rng.uniform(-0.09, 0.09) if i < 5 else 1.55 + (i - 5) * 0.23 + rng.uniform(-0.05, 0.05); yb = 3.75 + 0.08 * (x + W) / (2 * W); z = 1.99; l = rng.uniform(0.24, 0.44); pole(RP, (x, yb, z + 0.03), (x, yb, z - 0.10), 0.005, 0.005, 5, 0, False)
    for j in range(170):
        a, s = rng.random() * 6.28, abs(rng.gauss(0, 0.42)); q = l * rng.uniform(0.55, 1.0); tip = Vector((x + math.cos(a) * s * q * 0.42, yb + math.sin(a) * s * q * 0.42, z - 0.08 - q)); blade(HB, (x + math.cos(a) * 0.012, yb + math.sin(a) * 0.012, z - 0.06), tip, 0.0016, 0, 0)
        for t in range(4): c = Vector((x, yb, z - 0.06)).lerp(tip, rng.uniform(0.45, 1)); blade(HB, c, c + Vector((rng.gauss(0, 0.02), rng.gauss(0, 0.02), rng.uniform(-0.03, 0.012))), rng.uniform(0.003, 0.006), 0, 0)
HB.make("herbs", HERB)
# the bed: poles, straw, a rough blanket thrown back
bx0, bx1, by0, by1 = 1.42, 2.44, 1.25, 3.15
for x in (bx0, bx1): pole(PO, (x, by0 - 0.1, 0.36), (x, by1 + 0.12, 0.37), 0.045, 0.04)
for x in (bx0, bx1):
    for y in (by0, by1): pole(PO, (x, y, -0.03), (x, y, 0.50 + rng.uniform(0, 0.1)), 0.042, 0.038)
SW = Mesh()
for i in range(7000): x, y = rng.uniform(bx0 - 0.03, bx1), rng.uniform(by0, by1); a = rng.random() * 6.28; x = max(x, bx0 + 0.05); l = rng.uniform(0.12, 0.30); z = 0.36 + 0.13 * math.sin(math.pi * min(1, max(0, (x - bx0) / (bx1 - bx0)))) ** 0.5 + rng.uniform(-0.05, 0.02); blade(SW, (x, y, z), (x + math.cos(a) * l * 0.5, y + math.sin(a) * l, z + rng.uniform(-0.05, 0.03)), rng.uniform(0.0015, 0.0032), -0.01)
for i in range(4200):      # rushes strewn on the floor: thick at the walls and the bed, worn away where people walk and by the fire
    x, y = rng.uniform(-W, W), rng.uniform(0.1, D); d = math.hypot(x - FIRE.x, y - FIRE.y); walk = math.exp(-((x - (0.62 - 0.12 * (D - y))) / 0.5) ** 2)
    if d < 0.75 or rng.random() < walk * 0.9 or nz((x, y, 2), 1.3) + rng.uniform(-0.25, 0.25) < 0.02 - 0.3 * (abs(x) / W) ** 3: continue
    a = rng.random() * 6.28; l = rng.uniform(0.08, 0.34); q = (x + math.cos(a) * l, y + math.sin(a) * l); blade(SW, (x, y, floorz(x, y) + 0.004), (q[0], q[1], floorz(*q) + rng.uniform(0.003, 0.02)), rng.uniform(0.0014, 0.003), -0.004)
SW.make("straw", STRAW)
def blanket(u, v):
    x = bx1 + 0.02 - u * 1.42; y = by0 + 0.30 + v * 1.55 + 0.06 * nz((u * 3, v * 2, 1), 1.0); over = max(0, bx0 - 0.03 - x); f = 0.038 * abs(math.sin(7 * v + 5 * nz((u * 1.2, v * 2.0, 4), 1) * 2 + 2.5 * u)) ** 1.6 * (0.3 + u) + 0.06 * nz((u * 1.8, v * 2.4, 8), 1.0) + 0.004 * nz((u * 9, v * 11, 2), 1.0)
    return (max(x, bx0 - 0.13 - 0.5 * f) if over else x, y, 0.50 + f - (over * 1.45 if over else 0) - 0.09 * max(0, u - 0.35) ** 2)
o = sheet("blanket", WOOL, blanket, 170, 190); m = o.modifiers.new("thick", "SOLIDIFY"); m.thickness = 0.014
# a cloak on a peg by the door, and a staff leaning there
def cloak(u, v):
    a = (u - 0.5) * 2; spread = 0.09 + 0.24 * v ** 0.7; fold = 0.045 * v ** 0.5 * math.sin(a * 11 + 1.5 * nz((a * 2, v * 1.5, 3), 1) * 2); return (-0.52 + a * spread + 0.02 * nz((a, v * 3, 1), 1), D - 0.10 - 0.07 * (1 - a * a) - fold, 1.70 - v * (1.08 + 0.05 * nz((a * 3, 0, 6), 1)) - 0.10 * a * a * (1 - v))
o = sheet("cloak", CLOAK, cloak, 160, 120); m = o.modifiers.new("thick", "SOLIDIFY"); m.thickness = 0.010; pole(PO, (-0.52, D + 0.05, 1.70), (-0.52, D - 0.19, 1.74), 0.017, 0.014, 8)
pole(PO, (-0.09, D - 0.52, -0.02), (-0.03, D - 0.06, 1.72), 0.017, 0.021, 9, 0.02)
# firewood by the wall, a stool and a basket
LG = Mesh()
for row in range(4):
    for i in range(7 - row): r = rng.uniform(0.045, 0.075); y = 1.0 + (i + row * 0.5) * 0.145 + rng.uniform(-0.015, 0.015); pole(LG, (-W + 0.06 + rng.uniform(0, 0.05), y, 0.06 + row * 0.115), (-W + 0.52 + rng.uniform(-0.06, 0.08), y + rng.uniform(-0.03, 0.03), 0.06 + row * 0.115 + rng.uniform(-0.01, 0.01)), r, r * 0.92, 13, 0.02)
LG.make("firewood", LOGS)
def scan(name, at, turn, size, only=0):
    before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=os.path.join(LIB, name, "2k", f"{name}_2k.gltf")); new = [o for o in bpy.data.objects if o not in before]; ms = sorted((o for o in new if o.type == "MESH"), key=lambda o: o.name); me = ms[only].data; me.transform(ms[only].matrix_world)
    for o in new: bpy.data.objects.remove(o)
    lo = Vector([min(v.co[i] for v in me.vertices) for i in range(3)]); hi = Vector([max(v.co[i] for v in me.vertices) for i in range(3)]); s = size / (hi.z - lo.z); me.transform(Matrix.Scale(s, 4) @ Matrix.Translation((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z))); o = bpy.data.objects.new(name, me); scene.collection.objects.link(o); o.location = at; o.rotation_euler = (0, 0, turn); return o
scan("tree_stump_01", (0.52, 2.05, floorz(0.52, 2.05) - 0.03), 0.8, 0.36); scan("wooden_bucket_01", (2.10, 4.35, floorz(2.10, 4.35)), 1.9, 0.33); lathe(PT, (0.50, 2.03, floorz(0.52, 2.05) + 0.318), [(0, 0), (0.03, 0), (0.05, 0.012), (0.072, 0.04), (0.080, 0.066), (0.077, 0.068), (0.066, 0.042), (0.03, 0.014), (0.002, 0.012)], lump=0.012)
WV = Mesh(); cx, cy = 1.75, 3.72      # a withy basket, woven rod by rod
for k in range(24): a = k / 24 * 6.283; pole(WV, (cx + math.cos(a) * 0.17, cy + math.sin(a) * 0.17, floorz(cx, cy)), (cx + math.cos(a) * 0.235, cy + math.sin(a) * 0.235, 0.335 + rng.uniform(-0.01, 0.015)), 0.0055, 0.0045, 6, 0.0, False)
for row in range(26):
    z = 0.012 + row * 0.0122; rad = 0.17 + 0.065 * z / 0.33; vs, fs, uv = [], [], []; seg = 144
    for j in range(seg):
        a = j / seg * 6.283; rr = rad + 0.0075 * math.cos(12 * a + math.pi * row); c = Vector((cx + math.cos(a) * rr, cy + math.sin(a) * rr, floorz(cx, cy) + z + 0.002 * nz((a * 2, row, 0), 1)))
        for q in range(5): w = q / 5 * 6.283; vs.append(c + Vector((math.cos(a) * math.cos(w), math.sin(a) * math.cos(w), math.sin(w))) * 0.0058); uv.append((q * 0.01, a * rad))
    for j in range(seg):
        for q in range(5): n1 = (j + 1) % seg; fs.append((j * 5 + q, n1 * 5 + q, n1 * 5 + (q + 1) % 5, j * 5 + (q + 1) % 5))
    WV.add(vs, fs, uv)
WV.make("basket", stuff("withy", "bark_willow", 0.4, (0.75, 0.52, 0.32), uv=True, vary=0.3))
PO.make("poles", POLE); PL.make("planks", WOOD, False); PT.make("pots", CLAY); BK.make("pot", IRON); RP.make("rope", ROPE)

# ------------------------------------------------------------------ light, smoke, the eye
fire.build(scene, FIRE + Vector((0, 0, -0.005)), Vector((0.6, D, 1)), Vector((0, 1, 0)), 0.5, strength=float(opt("--fire", "1.0")), size=0.80, seed=SEED)
cam = bpy.data.cameras.new("eye"); co = bpy.data.objects.new("eye", cam); scene.collection.objects.link(co); scene.camera = co
at, to, fov = {"wake": ((0.62, 0.12, 1.30), (0.02, 4.6, 1.02), 80), "hearth": ((0.95, 1.05, 1.02), (-0.95, 3.9, 0.85), 66)}[CAM]
co.location = at; co.rotation_euler = (Vector(to) - Vector(at)).to_track_quat("-Z", "Y").to_euler(); cam.angle = math.radians(fov); cam.clip_start = 0.05
def glow(name, color, power, img=None):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); o, e = nt.nodes.new("ShaderNodeOutputMaterial"), nt.nodes.new("ShaderNodeEmission"); nt.links.new(e.outputs[0], o.inputs[0]); e.inputs[0].default_value = (*color, 1); e.inputs[1].default_value = power
    if img: t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.abspath(img)); t.extension = "EXTEND"; nt.links.new(t.outputs[0], e.inputs[0])
    return m
DAY = float(opt("--day", "0.9"))
if VIEW:      # the finished frame outside stands where its own camera saw it: same eye height, same horizon
    dist = 7.0; asp = 16 / 9; w = 2 * dist * math.tan(math.radians(30)) * 1.18; h = w / asp; hz = float(opt("--horizon", "0.46")); cxv = float(opt("--slide", "0.39")); mid = (DX0 + DX1) / 2 + 0.2
    m = Mesh(); x0 = mid - w * cxv; z0 = at[2] - h * (1 - hz); m.add([Vector((x0, D + dist, z0)), Vector((x0 + w, D + dist, z0)), Vector((x0 + w, D + dist, z0 + h)), Vector((x0, D + dist, z0 + h))], [(0, 1, 2, 3)], [(0, 0), (1, 0), (1, 1), (0, 1)]); o = m.make("view", glow("view", (1, 1, 1), DAY * 1.25, VIEW)); o.visible_diffuse = o.visible_glossy = o.visible_shadow = o.visible_volume_scatter = False
l = bpy.data.lights.new("day", "AREA"); l.shape = "RECTANGLE"; l.size, l.size_y = 1.5, 2.1; l.energy = 58 * DAY; l.color = (0.74, 0.86, 1.0); o = bpy.data.objects.new("day", l); scene.collection.objects.link(o); o.location = ((DX0 + DX1) / 2 + 0.1, D + 1.3, 1.75); o.rotation_euler = (Vector((0.45, 1.6, 0)) - o.location).to_track_quat("-Z", "Y").to_euler(); o.visible_camera = False
s = bpy.data.lights.new("sun", "SUN"); s.energy = 5.5 * DAY; s.color = (1.0, 0.80, 0.56); s.angle = 0.012; o = bpy.data.objects.new("sun", s); scene.collection.objects.link(o); o.rotation_euler = Vector((-0.34, -1.0, -0.62)).to_track_quat("-Z", "Y").to_euler()
world = bpy.data.worlds.new("w"); scene.world = world; world.use_nodes = True; world.node_tree.nodes["Background"].inputs[0].default_value = (0.30, 0.42, 0.60, 1); world.node_tree.nodes["Background"].inputs[1].default_value = 0.5 * DAY
bpy.ops.mesh.primitive_cube_add(size=1, location=(0, D / 2 + 0.2, 1.75)); o = bpy.context.object; o.scale = (2 * W + 0.3, D + 0.9, 3.7); sm = bpy.data.materials.new("smoke"); sm.use_nodes = True; nt = sm.node_tree; nt.nodes.clear(); N, L = nt.nodes.new, nt.links.new
out, v, tc, mp, n1, r = N("ShaderNodeOutputMaterial"), N("ShaderNodeVolumeScatter"), N("ShaderNodeNewGeometry"), N("ShaderNodeMapping"), N("ShaderNodeTexNoise"), N("ShaderNodeMapRange"); L(v.outputs[0], out.inputs["Volume"]); L(tc.outputs["Position"], mp.inputs[0]); mp.inputs["Scale"].default_value = (1, 1, 1.9); L(mp.outputs[0], n1.inputs[0]); n1.inputs["Scale"].default_value = 1.5; n1.inputs["Detail"].default_value = 5; n1.inputs["Distortion"].default_value = 1.6
L(n1.outputs[0], r.inputs[0]); dens = float(opt("--smoke", "0.017")); r.inputs[1].default_value, r.inputs[2].default_value, r.inputs[3].default_value, r.inputs[4].default_value = 0.40, 0.72, dens * 0.35, dens * 2.6; L(r.outputs[0], v.inputs["Density"]); v.inputs["Anisotropy"].default_value = 0.45; v.inputs["Color"].default_value = (0.92, 0.93, 0.95, 1); o.data.materials.append(sm)

print("built", round(time.time() - T0, 1), "s", sum(len(o.data.polygons) for o in bpy.data.objects if o.type == "MESH"), "faces", flush=True)
c = scene.cycles; scene.render.engine = "CYCLES"; c.samples = int(opt("--samples", "48")); c.use_denoising = True; c.max_bounces = 7; c.diffuse_bounces = 4; c.volume_bounces = 1; c.sample_clamp_indirect = 4; c.volume_step_rate = 1.0
if os.environ.get("TEKTON_LOWMEM"): scene.render.use_simplify = True; c.texture_limit_render = "1024"
if opt("--device", "") : 
    p = bpy.context.preferences.addons["cycles"].preferences; p.compute_device_type = opt("--device", ""); p.get_devices(); [setattr(d, "use", True) for d in p.devices]; c.device = "GPU"
scene.render.resolution_x, scene.render.resolution_y = int(opt("--width", "1280")), int(opt("--height", "720")); scene.view_settings.view_transform = "Raw"; im = scene.render.image_settings; im.file_format = "OPEN_EXR"; im.color_depth = "32"
stem = os.path.abspath(OUT)[:-4]; os.makedirs(os.path.dirname(stem), exist_ok=True); scene.render.filepath = stem + ".exr"; bpy.ops.render.render(write_still=True)
def adapt(x):      # an eye by firelight takes the fire for nearly white, and the day at the door for blue
    import numpy as np
    x = x * np.array([0.84, 1.0, 1.22], "float32"); g = x @ np.array([0.3, 0.6, 0.1], "float32"); return g[..., None] + (x - g[..., None]) * 0.86
grade.exr_to_png(stem + ".exr", OUT, {**grade.LIGHT, "exposure": float(opt("--exposure", "1.7")), "knee": 0.5}, adapt); os.remove(stem + ".exr"); print("frame", OUT, round(time.time() - T0, 1))
