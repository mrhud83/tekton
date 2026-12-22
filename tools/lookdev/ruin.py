"""An old temple just beyond the village: columns of the island's own basalt, a still pool, and a way down into the hill.

    python tools/lookdev/ruin.py <out.png> [--cam court|door|below] [--samples 48] [--width 1280] [--height 720] [--seed 1]

A look study. The fire that made the island left a hillside of standing basalt columns; somebody, long before the
village, cleared a court among them, floored it with their broken ends and cut a stair in between. No carving, no
writing, nothing Greek: only stones no one would raise now. Nothing is a repeated piece but the grass and fern scans.
"""
import bpy, math, os, sys, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import grade, kit
from kit import *
from mathutils import Euler
A = sys.argv[1:]
def opt(k, d): return A[A.index(k) + 1] if k in A else d
OUT, SEED, CAM = A[0], int(opt("--seed", "1")), opt("--cam", "court"); T0 = time.time(); scene = kit.start(SEED)
S = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(max(0.0, min(1.0, (x - a) / (b - a))))
CY, CR = 8.0, 5.4            # the court's middle and radius
DOOR = 13.6                  # where the stair goes into the hill

def ground(x, y):
    d = math.hypot(x * 0.92, y - CY); court = S(CR + 2.6, CR - 0.4, d + 0.8 * nz((x, y, 0), 0.35))
    hill = 7.5 * S(12.2, 25, y + 0.10 * x * x * 0.35 + 1.2 * nz((x, y, 9), 0.22)) + 5.5 * S(5, 19, abs(x) + 1.5 * nz((x, y, 4), 0.2)) * S(-2, 13, y) + 0.10 * max(0, y - 12)
    z = 0.75 + hill + 0.42 * nz((x, y, 2), 0.28) + 0.16 * nz((x, y, 5), 0.8) + 0.05 * nz((x, y, 7), 2.4)
    z = z * (1 - court) + court * (0.06 * nz((x, y, 1), 0.7))
    path = math.exp(-((x + 0.25 * math.sin(y * 0.5)) / 0.75) ** 2) * S(5, -1, y); z -= 0.14 * path
    cut = S(1.75, 1.35, abs(x)) * S(DOOR - 1.6, DOOR - 0.7, y); return z * (1 - cut) + cut * min(z, -0.05 - 0.45 * max(0, y - DOOR + 0.7))

# ------------------------------------------------------------------ stuff
def mossed(m, amount=1.0, wet=0.0):
    """Moss and lichen lie where rain rests: on what faces up, in drifts, never in an even coat."""
    nt = m.node_tree; N, L = nt.nodes.new, nt.links.new; b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"); base = b.inputs["Base Color"].links[0].from_socket; nor = b.inputs["Normal"].links[0].from_socket
    geo, sep, tc = N("ShaderNodeNewGeometry"), N("ShaderNodeSeparateXYZ"), N("ShaderNodeTexCoord"); L(nor, sep.inputs[0])
    n1 = N("ShaderNodeTexNoise"); n1.inputs["Scale"].default_value = 1.1; n1.inputs["Detail"].default_value = 8; n1.inputs["Roughness"].default_value = 0.68; L(tc.outputs["Object"], n1.inputs["Vector"])
    ad = N("ShaderNodeMath"); ad.operation = "MULTIPLY_ADD"; L(sep.outputs[2], ad.inputs[0]); ad.inputs[1].default_value = 0.55; L(n1.outputs[0], ad.inputs[2]); r = N("ShaderNodeMapRange"); r.interpolation_type = "SMOOTHSTEP"; L(ad.outputs[0], r.inputs[0]); r.inputs[1].default_value, r.inputs[2].default_value, r.inputs[4].default_value = 0.70, 0.98, amount
    n2 = N("ShaderNodeTexNoise"); n2.inputs["Scale"].default_value = 26; n2.inputs["Detail"].default_value = 6; L(tc.outputs["Object"], n2.inputs["Vector"]); cr = N("ShaderNodeValToRGB"); cr.color_ramp.elements[0].position, cr.color_ramp.elements[1].position = 0.32, 0.72; cr.color_ramp.elements[0].color, cr.color_ramp.elements[1].color = (0.022, 0.030, 0.008, 1), (0.105, 0.120, 0.030, 1); L(n2.outputs[0], cr.inputs[0])
    mx = N("ShaderNodeMix"); mx.data_type = "RGBA"; L(r.outputs[0], mx.inputs["Factor"]); L(base, mx.inputs["A"]); L(cr.outputs[0], mx.inputs["B"])
    # pale crusts of lichen, in blots
    v = N("ShaderNodeTexNoise"); v.inputs["Scale"].default_value = 3.7; v.inputs["Detail"].default_value = 9; v.inputs["Roughness"].default_value = 0.75; L(tc.outputs["Object"], v.inputs["Vector"]); q = N("ShaderNodeMapRange"); L(v.outputs[0], q.inputs[0]); q.inputs[1].default_value, q.inputs[2].default_value, q.inputs[4].default_value = 0.61, 0.68, 0.55
    m2 = N("ShaderNodeMix"); m2.data_type = "RGBA"; L(q.outputs[0], m2.inputs["Factor"]); L(mx.outputs["Result"], m2.inputs["A"]); m2.inputs["B"].default_value = (0.26, 0.27, 0.22, 1); L(m2.outputs["Result"], b.inputs["Base Color"])
    bu = N("ShaderNodeBump"); bu.inputs["Strength"].default_value = 0.7; bu.inputs["Distance"].default_value = 0.03; mu = N("ShaderNodeMath"); mu.operation = "MULTIPLY"; L(n2.outputs[0], mu.inputs[0]); L(r.outputs[0], mu.inputs[1]); L(mu.outputs[0], bu.inputs["Height"]); L(nor, bu.inputs["Normal"]); L(bu.outputs[0], b.inputs["Normal"]); return m
BASALT = mossed(stuff("basalt", "rock_boulder_dry", 1.7, (0.30, 0.31, 0.335), vary=0.28, bump=1.0, spec=0.3)); FLOOR = mossed(stuff("floor", "rock_boulder_dry", 1.4, (0.36, 0.36, 0.37), vary=0.35, bump=0.9), 0.8)
TURF = mossed(stuff("turfsoil", "forest_ground_04" if tex("forest_ground_04", "nor_gl") else "brown_mud_03", 2.2, (0.50, 0.46, 0.36), vary=0, bump=1.0), 1.0); DARK = stuff("deep", "rock_boulder_dry", 1.6, (0.22, 0.22, 0.23), vary=0.2, bump=1.0)

def leafy(name, tints, thin=0.45):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); N, L = nt.nodes.new, nt.links.new; o, d, t, g, mx = N("ShaderNodeOutputMaterial"), N("ShaderNodeBsdfPrincipled"), N("ShaderNodeBsdfTranslucent"), N("ShaderNodeNewGeometry"), N("ShaderNodeMixShader"); inf = N("ShaderNodeObjectInfo"); ad = N("ShaderNodeMath"); ad.operation = "MULTIPLY_ADD"; L(g.outputs["Random Per Island"], ad.inputs[0]); ad.inputs[1].default_value = 0.55; ml = N("ShaderNodeMath"); ml.operation = "MULTIPLY"; L(inf.outputs["Random"], ml.inputs[0]); ml.inputs[1].default_value = 0.45; L(ml.outputs[0], ad.inputs[2])
    c = N("ShaderNodeValToRGB"); e = c.color_ramp.elements; e[0].color = (*tints[0], 1); e[1].color = (*tints[-1], 1)
    for i, x in enumerate(tints[1:-1]): e.new((i + 1) / (len(tints) - 1)).color = (*x, 1)
    L(ad.outputs[0], c.inputs[0]); L(c.outputs[0], d.inputs["Base Color"]); d.inputs["Roughness"].default_value = 0.6; d.inputs["Specular IOR Level"].default_value = 0.25; L(c.outputs[0], t.inputs[0]); mx.inputs[0].default_value = thin; L(d.outputs[0], mx.inputs[1]); L(t.outputs[0], mx.inputs[2]); L(mx.outputs[0], o.inputs[0]); return m
GRASS = leafy("grass", [(0.030, 0.045, 0.010), (0.070, 0.090, 0.020), (0.135, 0.130, 0.040), (0.27, 0.22, 0.095)]); IVY = leafy("ivy", [(0.012, 0.026, 0.008), (0.030, 0.055, 0.014), (0.060, 0.085, 0.022)], 0.3); ROOT = stuff("root", "bark_willow", 0.6, (0.62, 0.54, 0.45), uv=True, vary=0.2)

# ------------------------------------------------------------------ basalt
def column(mesh, foot, ax, h, r, mat=0, flat=1.0):
    """One column as the lava cracked: five to seven unequal faces, its corners worn, broken across by ball-and-socket joints that have slipped a little, snapped off aslant."""
    k = rng.random() * 90; n = rng.choice((5, 6, 6, 6, 7)); ang = sorted((i + rng.uniform(-0.23, 0.23)) / n * 6.2832 for i in range(n)); rad = [r * rng.uniform(0.86, 1.12) for _ in ang]; ax = Vector(ax).normalized(); s = ax.orthogonal().normalized(); t = ax.cross(s); outl = []
    for i in range(n):
        a, b = Vector((math.cos(ang[i]) * rad[i], math.sin(ang[i]) * rad[i])), Vector((math.cos(ang[(i + 1) % n]) * rad[(i + 1) % n], math.sin(ang[(i + 1) % n]) * rad[(i + 1) % n])); outl += [a.lerp(b, f) * (1 - 0.05 * (abs(f - 0.5) > 0.42)) for f in (0.04, 0.16, 0.36, 0.5, 0.64, 0.84, 0.96)]
    m = len(outl); z, zs, joints = 0.0, [], []; nxt = rng.uniform(0.3, 0.9) * r * 2
    while z < h: zs.append(z); z += 0.085 * max(0.6, r / 0.35)
    zs.append(h); sx = sy = 0.0; vs, fs, cut = [], [], (rng.uniform(-0.5, 0.5) * r * 1.6 * flat, rng.uniform(-0.5, 0.5) * r * 1.6 * flat)
    for z in zs:
        j = 0.0
        if z > nxt: sx += rng.gauss(0, 0.018 * r / 0.35); sy += rng.gauss(0, 0.018 * r / 0.35); nxt = z + rng.uniform(0.7, 2.0) * r * 1.6; j = 1
        f = z / h; edge = S(h, h - 0.16 * r / 0.35, z)
        for i, p in enumerate(outl):
            w = 1 - 0.05 * j - 0.16 * (0.4 + 0.6 * flat) * (1 - edge) + 0.035 * noise.noise(Vector((p.x * 3 + k, p.y * 3, z * 1.3))) + 0.025 * noise.noise(Vector((p.x * 9 + k, p.y * 9, z * 5))); q = Vector((p.x * w + sx, p.y * w + sy)); zz = z + (q.x * cut[0] + q.y * cut[1]) / r * S(h - 0.6 * r, h, z) * 0.9
            vs.append(Vector(foot) + s * q.x + t * q.y + ax * zz)
    for l in range(len(zs) - 1):
        for i in range(m): a, b = l * m + i, l * m + (i + 1) % m; fs.append((a, b, b + m, a + m))
    base = (len(zs) - 1) * m      # the broken head, in rings, dished or domed
    dish = rng.uniform(-0.12, 0.16) * r * flat; ringn = 5; c = sum((vs[base + i] for i in range(m)), Vector()) / m
    for q in range(1, ringn):
        g = q / ringn
        for i in range(m): p = vs[base + i].lerp(c, g); vs.append(p + ax * (dish * g + 0.05 * r * flat * noise.noise(p * 5 + Vector((k, 0, 0)))))
        o0 = base + (q - 1) * m if q == 1 else len(vs) - 2 * m; o1 = len(vs) - m
        for i in range(m): fs.append((o0 + i, o0 + (i + 1) % m, o1 + (i + 1) % m, o1 + i))
    vs.append(c + ax * dish); o1 = len(vs) - 1 - m; fs += [(o1 + i, o1 + (i + 1) % m, len(vs) - 1) for i in range(m)]; mesh.add(vs, fs, mat=mat)

B, F = Mesh(), Mesh(); feet = []
def cluster(x, y, n, tall, r, lean=(0, 0), fall=0.35):
    """A stand of columns packed as they cooled, tallest at the heart, stepping down and broken outward."""
    for i in range(n):
        a, d = i * 2.39996 + rng.uniform(-0.12, 0.12), r * 1.72 * math.sqrt(i + 0.15); px, py = x + math.cos(a) * d, y + math.sin(a) * d; h = tall * (1 - fall * (d / (r * 1.72 * math.sqrt(n))) ** 1.3) * rng.uniform(0.70, 1.08); h = h * rng.uniform(0.25, 0.6) if rng.random() < 0.20 else h; g = ground(px, py)
        column(B, (px, py, g - 0.5), (lean[0] + rng.uniform(-0.012, 0.012), lean[1] + rng.uniform(-0.012, 0.012), 1), h + 0.5, r * rng.uniform(0.9, 1.08)); feet.append((px, py, r * 1.1))
# the ring round the court: no two stands alike, two gone, one leaning out
for x, y, n, tall, r, lean in ((-3.3, 13.5, 7, 6.4, 0.40, (0.01, 0.0)), (3.25, 13.7, 8, 7.4, 0.43, (-0.02, 0.01)), (-5.9, 11.4, 5, 5.2, 0.37, (0.03, -0.02)), (6.1, 11.2, 4, 3.1, 0.39, (0, 0)), (-6.9, 7.4, 4, 6.3, 0.38, (-0.10, 0.03)), (7.0, 7.3, 6, 5.5, 0.36, (0.02, 0)), (-5.7, 3.7, 3, 1.5, 0.40, (0, 0)), (6.2, 3.3, 3, 3.9, 0.35, (0.13, -0.05))): cluster(x, y, n, tall, r, lean)
for i in range(26): x = rng.uniform(3.4, 12) * rng.choice((-1, 1)); y = rng.uniform(15, 24); cluster(x, y, rng.randint(3, 7), rng.uniform(1.2, 4.2), rng.uniform(0.36, 0.5), (rng.uniform(-0.04, 0.04), 0.02), 0.6)      # the hillside they were taken from
# fallen ones, sunk in the turf, broken where they struck
for x, y, a, ln, r in ((-3.7, 5.4, 0.55, 2.3, 0.38), (-1.75, 4.15, 0.62, 1.2, 0.37), (4.1, 5.2, 2.5, 2.7, 0.36), (4.9, 9.8, 1.9, 1.5, 0.38), (-4.6, 9.4, -0.9, 1.6, 0.35), (2.5, 1.5, 0.2, 1.7, 0.36)):
    d = Vector((math.cos(a), math.sin(a), 0.0)); p, q = (x, y), (x + d.x * ln, y + d.y * ln); d.z = (ground(*q) - ground(*p)) / ln + rng.uniform(-0.03, 0.03); column(B, (x, y, ground(x, y) + r * 0.52), d, ln, r); feet += [(x + d.x * ln * f, y + d.y * ln * f, r) for f in (0, 0.33, 0.66, 1)]
# the door: two great stones, a cracked one across, and the way down between standing columns
for s in (-1, 1):
    for i in range(9): column(B, (s * (1.42 + rng.uniform(-0.03, 0.05)), DOOR - 0.35 + i * 0.72, -1.2 - 0.42 * i), (s * 0.012, 0, 1), 4.35 + 0.30 * i + rng.uniform(-0.12, 0.10), 0.41 * rng.uniform(0.95, 1.08), mat=0 if i < 2 else 1)
for i, (y, z, r) in enumerate(((DOOR - 0.42, 3.20, 0.46), (DOOR + 0.40, 3.24, 0.42), (DOOR + 1.15, 3.16, 0.42), (DOOR + 1.9, 3.0, 0.42), (DOOR + 2.65, 2.75, 0.42), (DOOR + 3.4, 2.45, 0.42), (DOOR + 4.1, 2.1, 0.42), (DOOR + 4.9, 1.7, 0.42), (DOOR + 5.7, 1.3, 0.42))): column(B, (-2.35 + rng.uniform(-0.1, 0.1), y, z + 0.05), (1, rng.uniform(-0.02, 0.02), 0.012), 4.7 + rng.uniform(-0.2, 0.2), r, mat=0 if i < 2 else 1)
for i in range(16): y = DOOR - 0.75 + i * 0.36; z = -0.02 - i * 0.185; stone(B, Vector((rng.uniform(-0.05, 0.05), y, z - 0.09)), Euler((rng.uniform(-0.02, 0.02), rng.uniform(-0.03, 0.03), rng.uniform(-0.03, 0.03))), (1.22, 0.27, 0.13), 0 if i < 3 else 1, 0.35, 0.5)
stone(B, Vector((0, DOOR + 6.2, -1.6)), Euler((0, 0, 0)), (2.4, 0.4, 3.2), 1)
B.make("basalt", [BASALT, DARK])
# the floor: the columns' own ends, laid close, worn, some sunk and some gone to grass
x0 = -CR - 0.6; row = 0; R0 = 0.40
while x0 < CR + 0.6:
    y = CY - CR - 0.6 + (row % 2) * R0 * 0.88
    while y < DOOR - 0.6:
        px, py = x0 + rng.uniform(-0.05, 0.05), y + rng.uniform(-0.05, 0.05); d = math.hypot(px, py - CY); y += R0 * 1.76
        if d > CR + 0.5 * nz((px, py, 3), 0.6) and not (abs(px) < 1.3 and py > CY): continue
        if math.hypot(px * 0.8, py - CY + 0.4) < 1.72 or nz((px, py, 8), 0.5) > 0.33: continue
        column(F, (px, py, -0.55), (rng.uniform(-0.03, 0.03), rng.uniform(-0.03, 0.03), 1), 0.58 + 0.03 * nz((px, py, 1), 0.8) + rng.uniform(-0.02, 0.02), R0 * 1.02, flat=0.12)
    x0 += R0 * 1.53; row += 1
F.make("paving", FLOOR)
for i in range(130): a = rng.random() * 6.28; d = rng.uniform(2.0, 9); x, y = math.cos(a) * d, CY + math.sin(a) * d - 1; s = rng.uniform(0.03, 0.17) * rng.random() ** 0.5; m = i == 0 and Mesh() or m; (y < 12.5) and stone(m, Vector((x, y, ground(x, y) + s * 0.25)), Euler((rng.random() * 6, rng.random() * 6, 0)), (s * 1.4, s, s * 0.8), 0)
m.make("rubble", BASALT)

# ------------------------------------------------------------------ ground, water, growth
def sheet(name, mat, at, nu, nv):
    m = Mesh(); m.add([Vector(at(i / nu, j / nv)) for j in range(nv + 1) for i in range(nu + 1)], [(j * (nu + 1) + i, j * (nu + 1) + i + 1, (j + 1) * (nu + 1) + i + 1, (j + 1) * (nu + 1) + i) for j in range(nv) for i in range(nu)], [(i / nu, j / nv) for j in range(nv + 1) for i in range(nu + 1)]); return m.make(name, mat)
def basin(x, y): return 0.55 * S(1.75, 1.2, math.hypot(x * 0.8, y - CY + 0.4) + 0.22 * nz((x, y, 6), 1.0))
sheet("ground", TURF, lambda u, v: (lambda x, y: (x, y, ground(x, y) - basin(x, y) - 0.02))((u - 0.5) * 34, -5 + v * 33), 420, 400)
wm = bpy.data.materials.new("water"); wm.use_nodes = True; b = wm.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (0.006, 0.010, 0.010, 1); b.inputs["Roughness"].default_value = 0.015; b.inputs["IOR"].default_value = 1.33; sheet("pool", wm, lambda u, v: ((u - 0.5) * 5, CY - 0.4 + (v - 0.5) * 4, -0.11), 2, 2)
for i in range(34): a = i / 34 * 6.283 + rng.uniform(-0.05, 0.05); r = 1.66 + rng.uniform(-0.06, 0.08); K = i == 0 and Mesh() or K; s = rng.uniform(0.12, 0.24); stone(K, Vector((math.cos(a) * r / 0.8, CY - 0.4 + math.sin(a) * r, -0.06)), Euler((rng.uniform(-0.1, 0.1), rng.uniform(-0.1, 0.1), a + 1.57)), (s * 1.3, s, 0.12), 0)
K.make("kerb", FLOOR)
def tuft(n, h, spread, bend):
    m = Mesh()
    for _ in range(n):
        a, d = rng.random() * 6.28, spread * rng.random() ** 0.7; x, y = math.cos(a) * d, math.sin(a) * d; l = h * rng.uniform(0.45, 1.0); la = a + rng.gauss(0, 0.9); b = bend * rng.uniform(0.3, 1.3) * l; w = rng.uniform(0.0016, 0.0032) * (1 + h); s = Vector((-math.sin(la), math.cos(la), 0)) * w; vs = []
        for i in range(5): f = i / 4; c = Vector((x + math.cos(la) * b * f * f, y + math.sin(la) * b * f * f, l * (f - 0.18 * f * f * bend * 2))); q = (1 - f ** 2.2); vs += [c - s * q, c + s * q]
        m.add(vs, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(4)])
    o = m.make("tuft", GRASS); scene.collection.objects.unlink(o); return o.data
SHORT, LONG = [tuft(70, rng.uniform(0.07, 0.13), 0.13, 0.5) for _ in range(9)], [tuft(60, rng.uniform(0.28, 0.55), 0.11, 0.55) for _ in range(9)]
def put(me, at, turn, k, tilt=(0, 0)): o = bpy.data.objects.new("g", me); o.location = at; o.rotation_euler = (*tilt, turn); o.scale = (k, k, k * rng.uniform(0.85, 1.15)); scene.collection.objects.link(o)
near = lambda x, y, pad: any(abs(x - a) < r + pad and abs(y - b) < r + pad for a, b, r in feet)
for i in range(15000):
    y = -4 + 25 * rng.random() ** 1.35; x = rng.uniform(-1, 1) * (4.5 + 0.62 * (y + 5)); d = math.hypot(x, y - CY); w = nz((x, y, 0), 0.45) + 0.5 * nz((x, y, 5), 1.7); inside = d < CR
    if abs(x) < 1.8 and y > DOOR - 1.6 and y < 19 or math.hypot(x * 0.8, y - CY + 0.4) < 1.85: continue
    if inside and nz((x, y, 8), 0.5) < 0.30 and rng.random() < 0.95: continue
    track = math.exp(-((x + 0.25 * math.sin(y * 0.5)) / 0.62) ** 2) * S(5, 0, y); at_foot = near(x, y, 0.30)
    if near(x, y, -0.06) or rng.random() < track * 0.93: continue
    if at_foot and rng.random() < 0.75 or w > 0.22 and rng.random() < 0.55: put(rng.choice(LONG), (x, y, ground(x, y) - 0.02), rng.random() * 6.28, rng.uniform(0.6, 1.25) * (0.7 if inside else 1))
    elif w > -0.42: put(rng.choice(SHORT), (x, y, ground(x, y) - 0.015), rng.random() * 6.28, rng.uniform(0.8, 1.7) * (1 + 0.5 * w))
ferns = []
for only in range(3):
    try: o = scan("fern_02", (0, 0, 0), only=only, link=False); ferns.append(o.data)
    except Exception as e: print("fern", e)
if ferns:
    for x, y, k in [(sx * rng.uniform(1.9, 2.6), DOOR + rng.uniform(-1.3, -0.4), rng.uniform(0.7, 1.1)) for sx in (-1, 1) for _ in range(4)] + [(a + rng.uniform(-0.8, 0.8), b - rng.uniform(0.4, 0.8), rng.uniform(0.5, 1.1)) for a, b, r in rng.sample(feet, 26)]:
        if not near(x, y, -0.1): put(rng.choice(ferns), (x, y, ground(x, y) - 0.02), rng.random() * 6.28, k)
# ivy: a stem finds its way up, and leaves come off it on their own stalks, thick where it is old
IV = Mesh(); RT = Mesh()
def leaf(p, n, down, size):
    n = n.normalized(); d = (down - n * down.dot(n)).normalized(); s = n.cross(d); o = [(0, 0), (0.42, 0.05), (0.60, 0.36), (0.28, 0.48), (0.0, 1.0), (-0.28, 0.48), (-0.60, 0.36), (-0.42, 0.05)]; cup = rng.uniform(0.05, 0.25)
    IV.add([p + (s * x * 0.8 + d * y) * size + n * (abs(x) * cup * size) for x, y in o] + [p + d * 0.4 * size], [(i, (i + 1) % 8, 8) for i in range(8)])
def vine(x, y, z0, h, r, a, dens, hang=False):
    k = rng.random() * 50; pts = []; n = int(h / 0.05)
    for i in range(n): f = i / n; a += 0.10 * nz((f * h * 1.2, k, 0), 1.0); rr = r * (1.05 + 0.03 * nz((k, f * 4, 1), 1)); pts.append((Vector((x + math.cos(a) * rr, y + math.sin(a) * rr, z0 + (-1 if hang else 1) * f * h)), Vector((math.cos(a), math.sin(a), 0.15))))
    for i in range(0, n - 4, 4): pole(RT, pts[i][0], pts[i + 4][0], 0.012 * (1 - i / n) + 0.003, 0.012 * (1 - i / n) + 0.002, 5, 0, False)
    for i, (p, nrm) in enumerate(pts):
        for _ in range(int(dens * (1.3 - i / n) * (0.4 + 1.2 * max(0, 0.5 + nz((i * 0.09, k, 3), 1))) + rng.random())):
            w = Vector((rng.gauss(0, 1), rng.gauss(0, 1), rng.gauss(0, 0.8))) * 0.085; nn = nrm + Vector((rng.gauss(0, 0.4), rng.gauss(0, 0.4), rng.gauss(0.1, 0.35))); leaf(p + w - nrm * w.dot(nrm) * 0.6 + nrm * rng.uniform(0.01, 0.07), nn, Vector((rng.gauss(0, 0.35), rng.gauss(0, 0.35), -1)), rng.uniform(0.035, 0.085))
for x, y, h in ((-3.3, 13.5, 4.6), (3.25, 13.7, 5.6), (-6.9, 7.4, 3.8), (7.0, 7.3, 3.2), (-5.9, 11.4, 4.2)):
    for _ in range(5): a = -1.57 + rng.uniform(-1.5, 1.5); vine(x, y, ground(x, y) - 0.1, h * rng.uniform(0.5, 1), rng.uniform(0.72, 1.05), a, 4.2)
for i in range(17): x = -2.1 + i * 0.26 + rng.uniform(-0.09, 0.09); vine(x, DOOR - 0.36, 3.42 + rng.uniform(-0.05, 0.05), rng.uniform(0.35, 1.5) * (0.55 + 0.45 * abs(x) / 2.1), 0.55, -1.57 + rng.uniform(-0.2, 0.2), 3.4, True)      # a torn curtain over the door
IV.make("ivy", IVY, False)
# roots of what stands above, feeling down for the dark
for i in range(15):
    x = rng.uniform(-2.7, 2.7); p = Vector((x, DOOR + rng.uniform(-0.1, 0.5), 3.6 + rng.uniform(-0.1, 0.3))); r = rng.uniform(0.022, 0.065); side = 1 if x > 0 else -1; q = Vector((x + side * rng.uniform(-0.1, 0.4), DOOR - 0.88 - rng.uniform(0, 0.12), 3.1))
    pole(RT, p, q, r, r * 0.9, 8, 0.05)
    for _ in range(rng.randint(3, 8)):
        z = q.z - rng.uniform(0.35, 0.6); t = Vector((q.x + rng.uniform(-0.16, 0.16) + side * 0.06, q.y + rng.uniform(-0.05, 0.05), z)); pole(RT, q, t, r * 0.9, r * 0.72, 8, 0.08); q = t; r *= 0.74
        if z < ground(q.x, q.y): break
RT.make("roots", ROOT)
try: scan("island_tree_01", (4.6, 18.5, ground(4.6, 18.5) - 0.2), 1.1, 6.5)
except Exception as e: print("tree", e)

# ------------------------------------------------------------------ light and air
at, to, fov = {"court": ((-1.5, -0.6, 2.35), (0.30, 12.0, 1.75), 66), "door": ((-1.5, 6.1, 1.45), (0.25, 14.0, 1.25), 56), "below": ((0.15, DOOR + 3.9, -0.55), (-0.1, 6.0, 1.75), 66)}[CAM]
cam = bpy.data.cameras.new("eye"); co = bpy.data.objects.new("eye", cam); scene.collection.objects.link(co); scene.camera = co; co.location = at; co.rotation_euler = (Vector(to) - Vector(at)).to_track_quat("-Z", "Y").to_euler(); cam.angle = math.radians(fov); cam.clip_start = 0.05
s = bpy.data.lights.new("sun", "SUN"); s.energy = float(opt("--sun", "8.0")); s.color = (1.0, 0.82, 0.58); s.angle = 0.02; o = bpy.data.objects.new("sun", s); scene.collection.objects.link(o); o.rotation_euler = Vector((0.80, 0.16, -0.46)).to_track_quat("-Z", "Y").to_euler()
l = bpy.data.lights.new("deep", "AREA"); l.size = 1.6; l.energy = 9; l.color = (0.50, 0.78, 0.85); o = bpy.data.objects.new("deep", l); scene.collection.objects.link(o); o.location = (0, DOOR + 5.3, -1.6); o.rotation_euler = Vector((0, -1, 0.25)).to_track_quat("-Z", "Y").to_euler(); o.visible_camera = False      # something pale and far down; it could be water, with the sky on it
w = bpy.data.worlds.new("w"); scene.world = w; w.use_nodes = True; nt = w.node_tree; N, L = nt.nodes.new, nt.links.new; bg = nt.nodes["Background"]; tc, sp, r = N("ShaderNodeTexCoord"), N("ShaderNodeSeparateXYZ"), N("ShaderNodeValToRGB"); L(tc.outputs["Generated"], sp.inputs[0]); L(sp.outputs[2], r.inputs[0]); r.color_ramp.elements[0].color = (0.78, 0.76, 0.70, 1); r.color_ramp.elements[1].color = (0.25, 0.36, 0.50, 1); r.color_ramp.elements[1].position = 0.75
cn, cm, mr, mx = N("ShaderNodeTexNoise"), N("ShaderNodeMapping"), N("ShaderNodeMapRange"), N("ShaderNodeMix"); cm.inputs["Scale"].default_value = (1, 1, 3.2); L(tc.outputs["Generated"], cm.inputs[0]); L(cm.outputs[0], cn.inputs[0]); cn.inputs["Scale"].default_value = 2.2; cn.inputs["Detail"].default_value = 9; cn.inputs["Distortion"].default_value = 0.6; L(cn.outputs[0], mr.inputs[0]); mr.inputs[1].default_value, mr.inputs[2].default_value, mr.inputs[4].default_value = 0.42, 0.70, 0.85; mx.data_type = "RGBA"; L(mr.outputs[0], mx.inputs["Factor"]); L(r.outputs[0], mx.inputs["A"]); mx.inputs["B"].default_value = (0.80, 0.80, 0.78, 1); L(mx.outputs["Result"], bg.inputs[0]); bg.inputs[1].default_value = 0.95
bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 11, 6)); o = bpy.context.object; o.scale = (60, 46, 17); fm = bpy.data.materials.new("mist"); fm.use_nodes = True; nt = fm.node_tree; nt.nodes.clear(); N, L = nt.nodes.new, nt.links.new; out, v, g, sp, n1, e1, m1, m2 = N("ShaderNodeOutputMaterial"), N("ShaderNodeVolumeScatter"), N("ShaderNodeNewGeometry"), N("ShaderNodeSeparateXYZ"), N("ShaderNodeTexNoise"), N("ShaderNodeMapRange"), N("ShaderNodeMath"), N("ShaderNodeMath"); L(v.outputs[0], out.inputs["Volume"]); L(g.outputs["Position"], sp.inputs[0]); L(g.outputs["Position"], n1.inputs["Vector"]); n1.inputs["Scale"].default_value = 0.35; n1.inputs["Detail"].default_value = 4; n1.inputs["Distortion"].default_value = 1.0
L(sp.outputs[2], e1.inputs[0]); e1.interpolation_type = "SMOOTHERSTEP"; e1.inputs[1].default_value, e1.inputs[2].default_value, e1.inputs[3].default_value, e1.inputs[4].default_value = 0.0, 6.0, 1.0, 0.22; m1.operation = "MULTIPLY"; L(e1.outputs[0], m1.inputs[0]); mr = N("ShaderNodeMapRange"); L(n1.outputs[0], mr.inputs[0]); mr.inputs[1].default_value, mr.inputs[2].default_value, mr.inputs[3].default_value, mr.inputs[4].default_value = 0.35, 0.7, 0.3, 2.0; L(mr.outputs[0], m1.inputs[1]); m2.operation = "MULTIPLY"; L(m1.outputs[0], m2.inputs[0]); m2.inputs[1].default_value = float(opt("--mist", "0.009")); L(m2.outputs[0], v.inputs["Density"]); v.inputs["Anisotropy"].default_value = 0.55; o.data.materials.append(fm)

print("built", round(time.time() - T0, 1), "s", sum(len(o.data.polygons) for o in bpy.data.objects if o.type == "MESH" and o.name[0] != "g"), "faces", len(bpy.data.objects), "objects", flush=True)
c = scene.cycles; scene.render.engine = "CYCLES"; c.samples = int(opt("--samples", "48")); c.use_denoising = True; c.max_bounces = 6; c.diffuse_bounces = 3; c.volume_bounces = 0; c.sample_clamp_indirect = 4
if os.environ.get("TEKTON_LOWMEM"): scene.render.use_simplify = True; c.texture_limit_render = "1024"
if opt("--device", ""):
    p = bpy.context.preferences.addons["cycles"].preferences; p.compute_device_type = opt("--device", ""); p.get_devices(); [setattr(d, "use", True) for d in p.devices]; c.device = "GPU"
scene.render.resolution_x, scene.render.resolution_y = int(opt("--width", "1280")), int(opt("--height", "720")); scene.view_settings.view_transform = "Raw"; im = scene.render.image_settings; im.file_format = "OPEN_EXR"; im.color_depth = "32"
stem = os.path.abspath(OUT)[:-4]; os.makedirs(os.path.dirname(stem), exist_ok=True); scene.render.filepath = stem + ".exr"; bpy.ops.render.render(write_still=True)
grade.exr_to_png(stem + ".exr", OUT, {**grade.LIGHT, "exposure": float(opt("--exposure", "1.35")), "knee": 0.55}); os.remove(stem + ".exr"); print("frame", OUT, round(time.time() - T0, 1))
