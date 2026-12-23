"""The healer's house, yard and lane, built whole and saved as one scene.

    python tools/corner/healer.py out.blend [--wide 6.3] [--deep 13.7] [--seed 5] [--near 1.0]

She lives where a tree older than the village has grown down over the house: its roots are the door posts, its limbs go
out through the thatch. Three things are hidden here: a carved stone the tree is swallowing, a stair under the roots,
and a jar that is not quite dark. The footprint comes from the real map; everything else grows from the seed."""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from parts import *
import time
A = sys.argv[1:]; opt = lambda k, d: A[A.index(k) + 1] if k in A else d
W, D, SEED, NEAR = float(opt("--wide", "6.3")), float(opt("--deep", "13.7")), int(opt("--seed", "5")), float(opt("--near", "1")); H = W / 2; T0 = time.time(); scene = kit.start(SEED)
def say(*a): print(round(time.time() - T0), "s", *a, flush=True)

# ------------------------------------------------------------------ land: a lane worn into a hillside
TREE = Vector((1.72, -0.05, 0)); DOOR = (0.02, 1.0)      # the door's middle and width
PUD = [(-1.5, -6.3, 0.75, 0.38), (1.9, -7.3, 1.15, 0.42), (-5.4, -7.1, 0.9, 0.36), (5.6, -6.2, 0.7, 0.3), (0.5, -9.0, 0.6, 0.3)]
def base(x, y): return 0.085 * x + 0.05 * S(6, 20, abs(x)) * x + 0.0
def lane(x): return -6.9 + 0.55 * math.sin(x * 0.21 + 0.6) + 0.25 * nz((x, 0, 0), 0.4)
def rawground(x, y):
    lv = base(x, y); d = y - lane(x); w = 1 - S(1.5, 2.5, abs(d)); z = lv
    yard = S(-4.9, -4.1, y); z += 0.42 * yard + 0.10 * S(-2.5, 0, y)      # the yards sit above the lane
    bank = S(-9.1, -12.5, y + 0.7 * nz((x, y, 0), 0.4)); z += bank * (1.0 + 0.5 * nz((x, y, 3), 0.25)) + 0.10 * max(0, -12.5 - y)
    z -= 0.16 * w + 0.05 * w * (math.exp(-((d - 0.62) / 0.24) ** 2) + math.exp(-((d + 0.62) / 0.24) ** 2)); z += 0.10 * nz((x, y, 1), 0.7) * (1 - 0.5 * w) + 0.045 * nz((x, y, 2), 2.1) + 0.016 * nz((x, y, 5), 6.5) + 0.006 * nz((x, y, 8), 17)
    back = S(D * 0.7, D + 16, y); z += back * (3.2 + 1.6 * nz((x, y, 6), 0.13)) + 0.16 * max(0, y - D - 6)
    r = math.hypot(x - TREE.x, (y - TREE.y) * 1.1); z += 0.34 * S(2.6, 0.7, r); return z
LEV = [(x, y, r, min(rawground(x + math.cos(a) * r * 0.9, y + math.sin(a) * r * 0.6) for a in [k * 0.785 for k in range(8)]) - 0.01) for x, y, r, _ in PUD]
def ground(x, y):
    z = rawground(x, y)
    for px, py, r, lv in LEV:
        q = math.hypot(x - px, (y - py) * 1.5) / r + 0.35 * nz((x, y, px), 1.6); z = z + (min(z, lv - 0.07 * S(1.0, 0.35, q)) - z) * S(1.35, 0.85, q)
    path = math.exp(-((x - DOOR[0] - 0.25 * math.sin(y)) / 0.62) ** 2) * S(-5.6, -4.6, y) * S(0.6, -0.4, y); z -= 0.10 * path
    if abs(x - DOOR[0]) < 1.3: z -= 0.30 * path * S(-3.9, -4.7, y)
    return z
def masks(x, y):
    d = abs(y - lane(x)); tread = 1 - S(1.0, 2.1, d + 0.5 * nz((x, y, 11), 0.9)); path = math.exp(-((x - DOOR[0] - 0.25 * math.sin(y)) / 0.75) ** 2) * S(-5.6, -4.6, y) * S(0.6, -0.4, y); foot = max(tread, path * 0.95)
    wet = max([0.0] + [S(1.95, 0.9, math.hypot(x - a, (y - b) * 1.5) / r + 0.3 * nz((x, y, a), 1.4)) for a, b, r, _ in LEV]); wet = max(wet, 0.75 * S(0.15, 0.5, nz((x, y, 21), 0.55)) * tread); green = (1 - foot) * S(-0.35, 0.25, nz((x, y, 31), 0.6) + 0.25); return foot, wet, green

def groundmat():
    m = bpy.data.materials.new("ground"); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); N, L = nt.nodes.new, nt.links.new; out, b = N("ShaderNodeOutputMaterial"), N("ShaderNodeBsdfPrincipled"); L(b.outputs[0], out.inputs[0]); geo = N("ShaderNodeNewGeometry"); at = N("ShaderNodeVertexColor"); at.layer_name = "mask"; sp = N("ShaderNodeSeparateColor"); L(at.outputs[0], sp.inputs[0])
    def M(op, a, c):
        n = N("ShaderNodeMath"); n.operation = op
        for i, v in enumerate((a, c)):
            if isinstance(v, (int, float)): n.inputs[i].default_value = v
            else: L(v, n.inputs[i])
        return n.outputs[0]
    def noi(s, det=6, dist=0.0): n = N("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = s; n.inputs["Detail"].default_value = det; n.inputs["Distortion"].default_value = dist; L(geo.outputs["Position"], n.inputs["Vector"]); return n.outputs[0]
    def step(v, a, c): r = N("ShaderNodeMapRange"); r.interpolation_type = "SMOOTHSTEP"; L(v, r.inputs[0]); r.inputs[1].default_value, r.inputs[2].default_value = a, c; return r.outputs[0]
    def mix(f, a, c, mode="MIX"):
        n = N("ShaderNodeMix"); n.data_type = "RGBA"; n.blend_type = mode
        for v, k in ((f, 0), (a, 6), (c, 7)):
            if isinstance(v, tuple): n.inputs[k].default_value = (*v, 1)
            elif isinstance(v, (int, float)): n.inputs[k].default_value = v
            else: L(v, n.inputs[k])
        return n.outputs[2]
    def im(asset, kind, sc, rot, data):
        mp = N("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (1 / sc,) * 3; mp.inputs["Rotation"].default_value = (0, 0, rot); L(geo.outputs["Position"], mp.inputs[0]); t = N("ShaderNodeTexImage"); t.image = bpy.data.images.load(tex(asset, kind) or tex(asset, "diff"), check_existing=True); t.image.colorspace_settings.name = "Non-Color" if data else "sRGB"; L(mp.outputs[0], t.inputs[0]); return t.outputs[0]
    cs = [("brown_mud_03", 2.3, 0.4, (0.95, 0.80, 0.62)), ("rocky_trail", 2.9, 1.3, (0.60, 0.52, 0.42)), ("forest_ground_04", 2.1, 2.2, (0.80, 0.74, 0.60)), ("brown_mud_leaves_01", 2.6, 0.9, (0.55, 0.66, 0.42))]; col = [mix(1.0, im(a, "diff", s, r, False), t, "MULTIPLY") for a, s, r, t in cs]; hg = [im(a, "disp", s, r, True) for a, s, r, t in cs]
    n1, n2 = noi(0.8, 8, 0.7), noi(2.6, 8, 0.4); f1 = step(n1, 0.45, 0.58); f2 = M("MULTIPLY", step(n2, 0.50, 0.62), 0.8); c = mix(f2, mix(f1, col[0], col[1]), col[2]); h = mix(f2, mix(f1, hg[0], hg[1]), hg[2]); g = step(M("ADD", sp.outputs[2], M("MULTIPLY", M("SUBTRACT", noi(5, 6), 0.5), 0.9)), 0.35, 0.62); c = mix(g, c, col[3]); h = mix(g, h, hg[3])
    wet = step(M("ADD", sp.outputs[1], M("MULTIPLY", M("SUBTRACT", noi(3.5, 8), 0.5), 0.8)), 0.25, 0.75); c = mix(1.0, c, mix(wet, (1.12, 1.06, 0.98), (0.30, 0.27, 0.24)), "MULTIPLY"); c = mix(1.0, c, mix(noi(0.45, 5), (0.66, 0.66, 0.68), (1.28, 1.22, 1.12)), "MULTIPLY"); L(c, b.inputs["Base Color"])
    r = N("ShaderNodeMapRange"); L(wet, r.inputs[0]); r.inputs[3].default_value, r.inputs[4].default_value = 0.93, 0.32; L(r.outputs[0], b.inputs["Roughness"]); b.inputs["Specular IOR Level"].default_value = 0.35; bu = N("ShaderNodeBump"); bu.inputs["Strength"].default_value = 0.75; bu.inputs["Distance"].default_value = 0.03; L(h, bu.inputs["Height"]); L(bu.outputs[0], b.inputs["Normal"]); return m
GM = groundmat()
def patch(name, x0, x1, y0, y1, st, hole=None):
    nx, ny = int((x1 - x0) / st), int((y1 - y0) / st); vs = []; col = []
    for j in range(ny + 1):
        for i in range(nx + 1): x, y = x0 + (x1 - x0) * i / nx, y0 + (y1 - y0) * j / ny; vs.append((x, y, ground(x, y))); col.append((*masks(x, y), 1))
    g = lambda i, j: j * (nx + 1) + i; fs = [(g(i, j), g(i + 1, j), g(i + 1, j + 1), g(i, j + 1)) for j in range(ny) for i in range(nx) if not (hole and hole[0] < x0 + (i + 0.5) * (x1 - x0) / nx < hole[1] and hole[2] < y0 + (j + 0.5) * (y1 - y0) / ny < hole[3])]
    me = bpy.data.meshes.new(name); me.from_pydata(vs, [], fs); a = me.color_attributes.new("mask", "FLOAT_COLOR", "POINT"); a.data.foreach_set("color", [c for q in col for c in q]); me.polygons.foreach_set("use_smooth", [True] * len(fs)); me.materials.append(GM); o = bpy.data.objects.new(name, me); scene.collection.objects.link(o); return o
patch("ground_near", -9, 9, -11, 2, 0.05); patch("ground_far", -46, 52, -34, 62, 0.4, (-8.9, 8.9, -10.9, 1.9)); say("ground")
wm = bpy.data.materials.new("water"); wm.use_nodes = True; b = wm.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (0.012, 0.012, 0.010, 1); b.inputs["Roughness"].default_value = 0.03; b.inputs["IOR"].default_value = 1.33
for x, y, r, lv in LEV: grid("water", wm, lambda u, v: (x + (u - 0.5) * r * 2.8, y + (v - 0.5) * r * 2, lv - 0.012), 1, 1)

# ------------------------------------------------------------------ stuff
STONE = [surf("stone_a", "rock_boulder_dry", 0.9, (0.52, 0.50, 0.46), 0.34, moss=0.45, low=0.4), surf("stone_b", "rock_face_03", 0.8, (0.62, 0.60, 0.58), 0.34, sat=0.55, moss=0.35, low=0.4)]
DARKROCK = surf("rock", "rock_face_03", 1.3, (0.42, 0.43, 0.44), 0.2, sat=0.4, moss=0.55, depth=0.03)
CLAY = surf("clay", "grey_plaster_02", 2.6, (0.80, 0.68, 0.50), 0.0, low=0.62, bump=0.8, second=("patterned_clay_plaster", (0.62, 0.55, 0.46), 0.9), moss=0.12); CLAY2 = surf("clay2", "grey_plaster_03", 2.4, (0.62, 0.60, 0.56), 0.0, low=0.6, second=("worn_mossy_plasterwall", (0.75, 0.73, 0.66), 0.7), moss=0.15)
WOOD = surf("oldwood", "white_oak_veneer", 0.7, (0.36, 0.33, 0.30), 0.36, uv=True, bump=1.0, low=0.3, moss=0.12); DOORW = surf("doorwood", "white_oak_veneer", 0.6, (0.24, 0.18, 0.125), 0.25, uv=True, bump=1.0); SHAKE = surf("shake", "white_oak_veneer", 0.55, (0.34, 0.325, 0.31), 0.42, uv=True, bump=1.0, moss=0.32); SHAKE2 = surf("shake2", "white_oak_veneer", 0.6, (0.30, 0.25, 0.20), 0.42, uv=True, bump=1.0, moss=0.42)
BARK = surf("bark", "bark_willow", 1.1, (0.86, 0.80, 0.72), 0.0, moss=0.62, bump=1.0, depth=0.03, second=("bark_brown_02", (0.55, 0.50, 0.42), 0.6)); TWIG = tinted("twig", (0.05, 0.042, 0.034), (0.10, 0.085, 0.07))
STRAW = tinted("straw", (0.135, 0.105, 0.062), (0.36, 0.285, 0.165), 0.75, old=(0.09, 0.085, 0.045)); STRAWD = tinted("straw_dark", (0.045, 0.034, 0.020), (0.16, 0.12, 0.066), 0.85); CORE = tinted("core", (0.035, 0.026, 0.015), (0.05, 0.036, 0.02), 0.95); ROD = surf("rod", "bark_willow", 0.4, (1.3, 1.1, 0.9), 0.3, uv=True)
STR2, STR3 = tinted("straw_old", (0.095, 0.088, 0.066), (0.24, 0.215, 0.155), 0.8, old=(0.07, 0.085, 0.035)), tinted("straw_old_d", (0.035, 0.030, 0.020), (0.11, 0.095, 0.06), 0.85)
DARK = bpy.data.materials.new("dark"); DARK.use_nodes = True; DARK.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.012, 0.009, 0.007, 1)
LEAF = tinted("leaves", (0.055, 0.070, 0.018), (0.150, 0.135, 0.035), 0.6, 0.35, old=(0.23, 0.12, 0.03)); IVY = tinted("ivy", (0.014, 0.030, 0.010), (0.045, 0.070, 0.022), 0.45, 0.2); HERB = tinted("herb", (0.045, 0.075, 0.030), (0.13, 0.155, 0.070), 0.6, 0.3); DRY = tinted("dryherb", (0.12, 0.085, 0.045), (0.25, 0.20, 0.13), 0.8, 0.25, old=(0.19, 0.13, 0.17)); GRASS = tinted("grass", (0.040, 0.054, 0.016), (0.125, 0.128, 0.042), 0.6, 0.3, old=(0.22, 0.18, 0.09))
JAR = surf("jar", "red_plaster_weathered", 0.7, (0.42, 0.33, 0.25), 0.35, bump=0.3, rough=0.6, sat=0.8, low=0.2); ROPE = surf("rope", "hessian_230", 0.1, (0.5, 0.42, 0.3), 0.2, uv=True); BONE = tinted("bone", (0.42, 0.38, 0.30), (0.60, 0.55, 0.45), 0.6)
FIRE, CANDLE, OLDLIGHT = lit("fire", (1.0, 0.36, 0.085), 5.5), lit("candle", (1.0, 0.44, 0.13), 7.0), lit("oldlight", (0.28, 0.95, 0.72), 1.2)
G0 = lambda x: ground(x, -0.35)

# ------------------------------------------------------------------ the healer's house
f0 = 0.55; DX0, DX1, DTOP = DOOR[0] - DOOR[1] / 2, DOOR[0] + DOOR[1] / 2, f0 + 1.92
win = (-2.05, -1.42, f0 + 0.98, f0 + 1.58); gaps = [(DX0 - 0.05, DX1 + 0.05, -1, DTOP), win]
roof = Roof(-H - 0.12, H + 0.16, -0.72, 8.3, 2.62, 6.35, 0, sag=0.30, brow=(DOOR[0], 0.85, 0.46), seed=SEED, dents=((TREE.x, 0.0, 0.8, -0.25), (-1.9, 1.6, 0.8, 0.12)))
top = lambda x: roof.z(x, 0.05) - 0.12; line = lambda x: f0 + 0.52 + 0.30 * nz((x, 0, 2), 0.9) + 0.9 * S(-2.3, -3.1, x) + 0.5 * S(0.9, 1.6, x)
clay("healer_clay", CLAY, -H, H, top, 0.0, gaps); m = Mesh(); rubble(m, -H - 0.05, H + 0.05, line, -0.02, gaps=gaps, z0=0.0); rubble(m, -1.3, -0.62, lambda x: f0 + 1.75 + 0.2 * nz((x, 5, 0), 3), 0.03, out=0.03, gaps=gaps, z0=f0 + 1.15, size=(0.10, 0.2)); m.make("healer_stones", STONE)
thatch(roof, "healer_roof", [CORE, STRAW, STRAWD, ROD], NEAR, 0.40, 60000, holes=()); say("healer roof")
grid("healer_side", CLAY, lambda u, v: (-H + 0.02, 8.3 * u, -0.5 + v * (0.5 + roof.z(-H, 8.3 * u) - 0.25)), 40, 30); grid("healer_side", CLAY, lambda u, v: (H - 0.02, 8.3 * u, -0.5 + v * (0.5 + roof.z(H, 8.3 * u) - 0.25)), 40, 30)
if D > 9:      # the back wing, lower, the length the map gives the house
    r2 = Roof(-H * 0.80, H * 0.86, 7.4, D + 0.3, 2.9, 4.9, 0.3, sag=0.2, seed=SEED + 9); thatch(r2, "back_roof", [CORE, STR2, STR3, ROD], NEAR * 0.45, 0.3, 22000)
    for yy in (D,): clay("back_wall", CLAY, -H * 0.76, H * 0.82, lambda x: r2.z(x, D) - 0.1, D)
    for sx in (-H * 0.76, H * 0.82): grid("back_side", CLAY, lambda u, v: (sx, 7.4 + (D - 7.4) * u, 0.2 + v * (r2.z(sx, 7.4 + (D - 7.4) * u) - 0.35)), 30, 20)
# door: heavy boards, ajar; behind it a low firelit room
grid("room", CLAY, lambda u, v: (DX0 - 1.3 + 3.2 * u, 3.0, f0 + 2.3 * v), 8, 8); grid("room", CLAY, lambda u, v: (DX0 - 1.3, 0.06 + 2.94 * u, f0 + 2.3 * v), 8, 8); grid("room", CLAY, lambda u, v: (DX0 + 1.9, 0.06 + 2.94 * u, f0 + 2.3 * v), 8, 8); grid("room", WOOD, lambda u, v: (DX0 - 1.3 + 3.2 * u, 0.06 + 2.94 * v, f0 + 2.3), 6, 6); grid("room", GM, lambda u, v: (DX0 - 1.3 + 3.2 * u, -0.1 + 3.1 * v, f0 + 0.01 * nz((u * 9, v * 9, 0), 1)), 12, 12)
m = Mesh(); th = math.radians(68); hinge = Vector((DX0 + 0.03, 0.10, f0 + 0.03)); ax = Vector((math.cos(th), math.sin(th), 0))
for i in range(5): w = 0.185; board(m, hinge + ax * (0.10 + i * 0.187) + Vector((0, 0, 1.80 - 0.05 * abs(i - 2) + R.uniform(-0.02, 0.02))), (0, 0, -1), ax, Vector((ax.y, -ax.x, 0)), 1.78, w, 0.045, rag=0.012)
for zz in (0.35, 1.38): board(m, hinge + Vector((0, 0, zz)) + ax * 0.04 + Vector((ax.y, -ax.x, 0)) * 0.03, ax, (0, 0, 1), Vector((ax.y, -ax.x, 0)), 0.86, 0.13, 0.03)
m.make("healer_door", DOORW, False)
m = Mesh(); pole(m, (DX0 - 0.07, -0.03, f0 - 0.4), (DX0 - 0.02, 0.0, DTOP + 0.02), 0.095, 0.075, 12, 0.02); pole(m, (DX0 - 0.35, -0.04, DTOP + 0.02), (DX1 + 0.6, -0.02, DTOP + 0.12), 0.10, 0.09, 12, 0.03); a, b, c, d = win; pole(m, (a - 0.16, -0.05, d + 0.05), (b + 0.16, -0.05, d + 0.07), 0.06, 0.055, 9, 0.02); pole(m, (a - 0.02, -0.02, c), (a, -0.02, d + 0.03), 0.04, 0.04, 8, 0.01); pole(m, (b + 0.02, -0.02, c), (b, -0.02, d + 0.03), 0.04, 0.04, 8, 0.01)
for q in (0.33, 0.66): pole(m, (a + (b - a) * q, 0.02, c), (a + (b - a) * q + 0.02, 0.02, d), 0.014, 0.012, 6, 0.02)
for i in range(9): x = -H + 0.2 + i * 0.72 + R.uniform(-0.08, 0.08); pole(m, (x, 0.35, roof.z(x, 0.35) - 0.50), (x + R.uniform(-0.03, 0.03), -0.58, roof.z(x, -0.55) - 0.47), 0.05, 0.04, 9, 0.02)      # rafter feet under the straw
m.make("healer_posts", WOOD); m = Mesh(); board(m, (a - 0.12, -0.10, c - 0.03), (1, 0, 0.02), (0, 1, 0.1), (0, -0.1, 1), b - a + 0.26, 0.24, 0.05); board(m, (a - 0.30, -0.05, d + 0.02), (0.05, 0, -1), (1, 0.25, 0), (0.25, -1, 0), d - c + 0.02, 0.30, 0.03); m.make("healer_sill", WOOD, False)
grid("window_dark", DARK, lambda u, v: (a - 0.05 + (b - a + 0.1) * u, 0.30, c - 0.05 + (d - c + 0.1) * v), 1, 1)
def lamp(name, at, power, col, size=0.08): l = bpy.data.lights.new(name, "POINT"); l.energy = power; l.color = col; l.shadow_soft_size = size; o = bpy.data.objects.new(name, l); o.location = at; scene.collection.objects.link(o); return o
WARM = (1.0, 0.42, 0.13); lamp("L_hearth", (DX0 + 0.95, 2.1, f0 + 0.45), 75, WARM, 0.18); lamp("L_window", ((a + b) / 2 + 0.05, 0.17, c + 0.16), 2.2, WARM, 0.03)
grid("candle", CANDLE, lambda u, v: ((a + b) / 2 + 0.07 + 0.018 * (u - 0.5) * math.sin(math.pi * min(1, v * 1.1 + 0.1)), 0.14, c + 0.13 + 0.05 * v), 2, 5); m = Mesh(); pole(m, ((a + b) / 2 + 0.07, 0.14, c), ((a + b) / 2 + 0.07, 0.14, c + 0.125), 0.02, 0.017, 9, 0); m.make("wax", BONE)

# ------------------------------------------------------------------ the tree
t = Mesh(); tw = Mesh(); tips = []; B = TREE + Vector((0, 0, ground(TREE.x, TREE.y - 0.6)))
spine = [B + Vector(v) for v in ((0.10, 0.0, -0.5), (0.0, -0.05, 0.5), (-0.10, -0.18, 1.5), (0.02, -0.42, 2.5), (0.30, -0.42, 3.5), (0.42, -0.10, 4.5), (0.20, 0.25, 5.4))]; rad = [0.92, 0.70, 0.58, 0.54, 0.50, 0.45, 0.36]
for i in range(6): pole(t, spine[i], spine[i + 1], rad[i], rad[i + 1], 16, 0.02)
for i in range(7):      # strands that wound round it when it was young
    a0 = i / 7 * 6.283; pts = [spine[j] + Vector((math.cos(a0 + j * 0.42), math.sin(a0 + j * 0.42), 0)) * rad[j] * 0.86 for j in range(7)]
    for j in range(6): pole(t, pts[j], pts[j + 1], 0.25 - 0.025 * j, 0.225 - 0.025 * j, 9, 0.04)
def root(a, reach, r, rise=0.75, bend=0.0, start=None):
    p = start or (B + Vector((math.cos(a) * 0.45, math.sin(a) * 0.45, rise))); n = 9; k = R.random() * 50; q = p
    for i in range(1, n + 1): f = i / n; aa = a + bend * f + 0.55 * nz((k, f * 2, 0), 1.6); q2 = Vector((q.x + math.cos(aa) * reach / n, q.y + math.sin(aa) * reach / n, 0)); g = ground(q2.x, q2.y); q2.z = g + (p.z - B.z) * (1 - f) ** 2.6 + 0.07 * (1 - f) - 0.20 * f ** 3 + 0.05 * nz((k, f * 5, 3), 1); pole(t, q, q2, r * (1 - 0.86 * (i - 1) / n), r * (1 - 0.86 * i / n), 9, 0.03); q = q2
for a, l, r, b in ((-1.35, 2.3, 0.26, 0.3), (-0.75, 3.0, 0.28, -0.3), (-0.15, 2.2, 0.24, 0.4), (-2.0, 1.9, 0.22, 0.5), (-1.05, 1.5, 0.18, 0.2), (-0.45, 1.7, 0.17, 0.3), (-1.7, 1.3, 0.16, -0.4), (-2.35, 1.3, 0.17, 0.7)): root(a, l, r, R.uniform(0.5, 0.95), b)
arch = [B + Vector((-0.40, -0.18, 1.15)), Vector((DX1 + 0.24, -0.26, f0 + 1.95)), Vector((DX1 - 0.10, -0.30, f0 + 2.18)), Vector((DX0 + 0.28, -0.29, f0 + 2.14)), Vector((DX0 - 0.12, -0.26, f0 + 1.78)), Vector((DX0 - 0.23, -0.27, f0 + 1.05)), Vector((DX0 - 0.20, -0.32, f0 + 0.35)), Vector((DX0 - 0.34, -0.48, f0 - 0.35))]; ar = [0.25, 0.20, 0.17, 0.155, 0.15, 0.145, 0.16, 0.13]      # a root thrown over the door like an arm
for i in range(7): pole(t, arch[i], arch[i + 1], ar[i], ar[i + 1], 10, 0.05)
for off in (0.10, -0.09):
    for i in range(6): pole(t, arch[i] + Vector((off * 0.8, -0.07, off)), arch[i + 1] + Vector((-off * 0.8, -0.06, -off)), 0.07, 0.06, 7, 0.06)
for dx in (0.0, 0.32): pole(t, B + Vector((-0.55 + dx, -0.38, 1.2)), (DX1 + 0.12 + dx * 1.2, -0.42 - dx * 0.4, f0 - 0.2), 0.17, 0.13, 9, 0.05)
for s, d, r, l, dp in ((5, (-1.0, 0.15, 0.62), 0.27, 4.6, 3), (6, (0.55, 0.7, 0.8), 0.27, 4.0, 3), (4, (1.0, -0.45, 0.42), 0.25, 4.6, 3), (6, (-0.35, -0.55, 0.9), 0.25, 3.8, 3), (5, (-0.55, -1.0, 0.30), 0.20, 3.7, 3), (6, (0.1, 0.2, 1.0), 0.24, 3.6, 3)): grow(t, tw, spine[s].copy(), Vector(d), r, l, dp, Vector((0, 0, 0.08)), tips)
fuse("tree_body", t, BARK, 0.034 if NEAR >= 1 else 0.05, 0.055); tw.make("tree_twigs", TWIG); say("tree", len(tips), "tips")
lf = Mesh()
for p, d in tips:
    if nz((p.x, p.y, p.z), 0.33) < -0.20: continue      # some limbs are dead
    for _ in range(R.randint(9, 20)): q = p + Vector((R.gauss(0, 0.17), R.gauss(0, 0.17), R.gauss(0, 0.13))) - d * R.uniform(0, 0.55); leaf(lf, q, (R.gauss(0, 0.6), R.gauss(0, 0.6), 1), d + Vector((R.gauss(0, 0.7), R.gauss(0, 0.7), -0.5)), R.uniform(0.055, 0.105), long=1.15)
lf.make("tree_leaves", LEAF, False)
# ------------------------------------------------------------------ secrets
c = Mesh(); cs = Vector((3.02, -1.22, ground(3.0, -1.2))); rock(c, cs + Vector((0, 0, 0.42)), Euler((0.10, -0.16, 0.35)), (0.36, 0.17, 0.92), sub=4, square=0.36, cuts=5); c.make("old_stone", DARKROCK)
mk = Mesh(); fr = Matrix.Rotation(0.35, 3, "Z")      # marks nobody reads: rings that do not close, cut deep; they answer at dusk
def cut(cx, cz, r, a0, a1, w=0.011):
    n = max(5, int(abs(a1 - a0) * r / 0.03)); pts = [Vector((cx + math.cos(a0 + (a1 - a0) * i / n) * r, 0, cz + math.sin(a0 + (a1 - a0) * i / n) * r)) for i in range(n + 1)]
    for i in range(n):
        q = []
        for p in (pts[i], pts[i + 1]): v = Vector((p.x, -0.6, p.z)); v.rotate(fr); q.append(cs + v)
        SEG.append((q[0], q[1], w))
SEG = []; cut(0, 0.92, 0.17, 0.5, 5.6); cut(0.01, 0.92, 0.095, 2.4, 7.6); cut(0, 0.92, 0.03, 0, 6.28); cut(0.02, 0.56, 0.13, 3.5, 6.1); cut(-0.02, 0.46, 0.13, 3.6, 5.9); cut(0.28, 0.72, 0.30, 2.75, 3.6)
dg = bpy.context.evaluated_depsgraph_get(); st = bpy.data.objects["old_stone"]; fd = Vector((0, 1, 0)); fd.rotate(fr)
for p, q, w in SEG:
    h1, a1, n1, _ = st.ray_cast(p, fd); h2, a2, n2, _ = st.ray_cast(q, fd)
    if h1 and h2: sd = (a2 - a1).cross(n1).normalized() * w; mk.add([a1 - sd + n1 * 0.004, a1 + sd + n1 * 0.004, a2 + sd + n2 * 0.004, a2 - sd + n2 * 0.004], [(0, 1, 2, 3)])
mk.make("old_marks", surf("marks", "rock_face_03", 0.5, (0.10, 0.11, 0.10), 0, sat=0.2), False)
for a in (0.35, 0.02): p = [B + Vector((0.55, -0.5, 0.9 - a)), cs + Vector((-0.30, -0.10, 0.70 - a)), cs + Vector((0.08, -0.26, 0.50 - a)), cs + Vector((0.42, -0.12, 0.10 - a * 0.4))]; g = Mesh(); [pole(g, p[i], p[i + 1], 0.10 - 0.02 * i, 0.08 - 0.02 * i, 9, 0.06) for i in range(3)]; fuse("tree_grip", g, BARK, 0.025, 0.03)      # the tree is swallowing it

def lathe(mesh, at, prof, mat=0, seg=28, lump=0.01, tilt=0.0):
    k = R.random() * 50; e = Euler((tilt, tilt * 0.4, R.random() * 6)); vs = []
    for r, z in prof:
        for j in range(seg): a = j / seg * 6.283; q = r * (1 + lump * 6 * nz((math.cos(a), math.sin(a), z * 2 + k), 1.0)); v = Vector((math.cos(a) * q, math.sin(a) * q, z)); v.rotate(e); vs.append(Vector(at) + v)
    n = len(prof); mesh.add(vs, [(i * seg + j, i * seg + (j + 1) % seg, (i + 1) * seg + (j + 1) % seg, (i + 1) * seg + j) for i in range(n - 1) for j in range(seg)], mat=mat)
def pot(r, h, mouth, neck=0.8): body = [(r * (0.55 + 0.45 * math.sin(math.pi * min(1, (i / 9) ** 0.85))) if i < 7 else r * (0.95 - (i - 6) * 0.10), h * 0.82 * i / 9) for i in range(10)]; return [(0.0, 0.0), *body, (mouth * neck, h * 0.88), (mouth, h), (mouth * 0.88, h * 1.0), (mouth * 0.72, h * 0.90), (mouth * 0.7, h * 0.45)]
j = Mesh(); gz = lambda x, y: ground(x, y) - 0.02
for x, y, r, h, mo in ((-2.75, -0.45, 0.19, 0.46, 0.12), (-2.42, -0.62, 0.14, 0.30, 0.10), (-2.98, -0.80, 0.11, 0.21, 0.08), (-1.02, -0.42, 0.12, 0.26, 0.07)): lathe(j, (x, y, gz(x, y)), pot(r, h, mo), tilt=R.uniform(-0.04, 0.04))
for i, x in enumerate((-1.98, -1.86, -1.55)): lathe(j, (x, -0.13, c_ if False else win[2] + 0.0), pot(0.045 - 0.005 * i, 0.12 - 0.02 * i, 0.028), seg=16)
j.make("jars", JAR); bench = Mesh(); board(bench, (-2.45, -0.33 - 0.55, gz(-1.8, -0.9) + 0.42), (1, 0.03, 0.03), (0, 1, 0), (0, 0, 1), 1.25, 0.32, 0.07, seg=6); bench.make("bench", WOOD, False); bs = Mesh(); [rock(bs, (x, -0.88, gz(x, -0.88) + 0.17), Euler((0, 0, R.random())), (0.16, 0.15, 0.21), sub=3) for x in (-2.25, -1.42)]; bs.make("bench_stones", STONE[0])
o = Mesh(); lathe(o, (-1.75, -0.86, gz(-1.8, -0.9) + 0.44), [(0, 0), (0.10, 0.0), (0.13, 0.05), (0.145, 0.10), (0.12, 0.10), (0.08, 0.05), (0, 0.045)], seg=24); o.make("mortar", STONE[0]); o = Mesh(); pole(o, (-1.72, -0.86, gz(-1.8, -0.9) + 0.49), (-1.60, -0.93, gz(-1.8, -0.9) + 0.70), 0.02, 0.028, 8, 0); o.make("pestle", WOOD)
hb = Mesh(); hs = Mesh(); rp = Mesh()      # herbs drying under the eave, roots and small bones among them
rail = [Vector((-2.95, -0.42, 2.42)), Vector((-0.75, -0.42, 2.50))]; pole(rp, rail[0], rail[1], 0.022, 0.018, 7, 0.02)
for i in range(11):
    f = (i + R.uniform(-0.3, 0.3)) / 10; p = rail[0].lerp(rail[1], max(0.02, min(0.98, f))); ln = R.uniform(0.24, 0.48); kind = 0 if R.random() < 0.6 else 1
    for _ in range(26):
        e = p + Vector((R.gauss(0, 0.055), R.gauss(0, 0.05), -ln * R.uniform(0.7, 1.05))); pole(hs, p - Vector((0, 0, 0.03)), e, 0.0022, 0.0016, 3, 0.03, False)
        for _ in range(9): q = p.lerp(e, R.uniform(0.35, 1)); leaf(hb, q, (R.gauss(0, 1), R.gauss(0, 1), R.gauss(0, 0.4)), (R.gauss(0, 0.8), R.gauss(0, 0.8), -1), R.uniform(0.02, 0.042), mat=kind)
    pole(rp, p + Vector((0, 0, 0.03)), p - Vector((0, 0, 0.09)), 0.014, 0.016, 7, 0)
hb.make("herbs", [HERB, DRY], False); hs.make("stems", TWIG); rp.make("rail", ROD)
ch = Mesh(); cb = Mesh(); lm = Vector((-0.75, -2.55, 5.2))      # a charm of bone and shell that turns when there is no wind
for i, (dx, l) in enumerate(((-0.16, 0.6), (-0.05, 0.86), (0.08, 0.7), (0.17, 0.5))): p = Vector((DX0 + 0.45 + dx * 1.5, -0.62, f0 + 2.34)); e = p - Vector((0, 0, l * 0.75)); pole(ch, p, e, 0.0022, 0.0022, 4, 0, False); [pole(cb, e + Vector((R.gauss(0, 0.01), 0, k * 0.09)), e + Vector((R.gauss(0, 0.02), 0, k * 0.09 + 0.055)), 0.008, 0.012, 7, 0) for k in range(3 + i % 2)]
ch.make("charm_string", ROPE); cb.make("charm", BONE)
ln = Vector((DX0 - 0.42, -0.50, f0 + 1.62)); m = Mesh(); [pole(m, ln + Vector((math.cos(a) * 0.075, math.sin(a) * 0.075, 0)), ln + Vector((math.cos(a) * 0.06, math.sin(a) * 0.06, 0.24)), 0.007, 0.007, 5, 0) for a in (0.4, 1.97, 3.54, 5.11)]; pole(m, ln + Vector((0, 0, 0.24)), ln + Vector((0.03, 0.18, 0.52)), 0.006, 0.006, 5, 0.03); lathe(m, ln, [(0, 0), (0.095, 0), (0.095, 0.02), (0, 0.022)], seg=12); lathe(m, ln + Vector((0, 0, 0.23)), [(0.09, 0), (0.05, 0.05), (0, 0.07)], seg=12); m.make("lantern", DOORW); grid("flame", CANDLE, lambda u, v: (ln.x + 0.034 * (u - 0.5) * math.sin(math.pi * min(1, v + 0.12)), ln.y, ln.z + 0.05 + 0.085 * v), 2, 5); lamp("L_lantern", ln + Vector((0, -0.02, 0.1)), 9, WARM, 0.03)
# ------------------------------------------------------------------ neighbours, none alike
def smallwin(name, x, z, w=0.5, h=0.5, y=0.0):
    m = Mesh(); pole(m, (x - w / 2 - 0.12, y - 0.05, z + h), (x + w / 2 + 0.12, y - 0.05, z + h + 0.02), 0.055, 0.05, 8, 0.02); pole(m, (x - w / 2, y - 0.04, z - 0.03), (x - w / 2, y - 0.04, z + h), 0.04, 0.04, 8, 0.01); pole(m, (x + w / 2, y - 0.04, z - 0.03), (x + w / 2, y - 0.04, z + h), 0.04, 0.04, 8, 0.01); pole(m, (x - w / 2 - 0.1, y - 0.07, z - 0.04), (x + w / 2 + 0.1, y - 0.07, z - 0.04), 0.045, 0.05, 8, 0.01); pole(m, (x, y, z), (x, y, z + h), 0.016, 0.016, 6, 0.01); m.make(name, WOOD); grid(name + "_d", DARK, lambda u, v: (x + (u - 0.5) * w, y + 0.05, z + v * h), 1, 1)
def plankdoor(name, x, z, w=0.95, h=1.9, y=0.0):
    m = Mesh(); k = 5
    for i in range(k): board(m, (x - w / 2 + (i + 0.5) * w / k, y - 0.0, z + h - R.uniform(0, 0.03)), (0, 0, -1), (1, 0, 0), (0, -1, 0), h, w / k * 0.97, 0.05, rag=0.015)
    for q in (0.4, 1.4): board(m, (x - w / 2 + 0.03, y - 0.03, z + q), (1, 0, 0.01), (0, 0, 1), (0, -1, 0), w - 0.06, 0.13, 0.03)
    m.make(name, DOORW, False); m = Mesh(); pole(m, (x - w / 2 - 0.08, y - 0.05, z - 0.2), (x - w / 2 - 0.06, y - 0.05, z + h + 0.05), 0.085, 0.075, 10, 0.02); pole(m, (x + w / 2 + 0.08, y - 0.05, z - 0.2), (x + w / 2 + 0.05, y - 0.05, z + h + 0.05), 0.085, 0.075, 10, 0.02); pole(m, (x - w / 2 - 0.3, y - 0.06, z + h + 0.06), (x + w / 2 + 0.3, y - 0.06, z + h + 0.12), 0.095, 0.09, 10, 0.02); m.make(name + "_posts", WOOD)
def chimney(name, x, y, z0, z1, r=0.32):
    m = Mesh(); z = z0
    while z < z1:
        rr = r * (1 - 0.18 * (z - z0) / (z1 - z0)); n = 7
        for i in range(n): a = (i + R.uniform(-0.15, 0.15)) / n * 6.283 + z * 3; rock(m, (x + math.cos(a) * rr, y + math.sin(a) * rr, z), Euler((0, 0, a + 1.57)), (rr * 0.48, 0.11, 0.085), sub=2, mat=R.choice((0, 1)))
        z += 0.14
    m.make(name, STONE)
def neighbour(i, x0, w, kind, near):
    x1 = x0 + w; xm = (x0 + x1) / 2; g = ground(xm, -0.4) + 0.05; n = f"n{i}"; y0 = R.uniform(-0.3, 0.7); ea, ri = R.uniform(2.2, 2.75), R.uniform(5.0, 6.6); r = Roof(x0 - 0.05, x1 + 0.05, y0 - 0.55, y0 + R.uniform(7.4, 8.6), ea, ri, g, sag=R.uniform(0.1, 0.34), seed=SEED + i * 3, bell=R.uniform(0.84, 1.02)); T = lambda x: r.z(x, y0) - 0.06; dx = xm + R.uniform(-0.25, 0.25) * w; wx = x0 + 0.24 * w if dx > xm else x1 - 0.24 * w; gp = [(dx - 0.52, dx + 0.52, g - 1, g + 1.95), (wx - 0.27, wx + 0.27, g + 0.95, g + 1.45)]
    if kind[0] == "p":      # split boards on a stone foot
        m = Mesh(); rubble(m, x0, x1, lambda x: g + 0.42 + 0.15 * nz((x, i, 0), 1), y0 - 0.02, gaps=gp, z0=g - 0.6, sub=3 if near >= 1 else 2); m.make(n + "_stones", STONE); m = Mesh(); x = x0
        while x < x1: q = R.uniform(0.13, 0.27); zt = T(x + q / 2); hole = [k for k in gp if k[0] - 0.05 < x + q / 2 < k[1] + 0.05]; zb = hole[0][3] + 0.03 if hole else g + 0.3; board(m, (x + q / 2, y0 + R.uniform(-0.01, 0.015), zt), (0, 0, -1), (1, 0, 0), (0, -1, 0), max(0.1, zt - zb), q * 0.97, 0.04, rag=0.03, seg=5); x += q
        m.make(n + "_boards", WOOD, False); grid(n + "_back", DARK, lambda u, v: (x0 + w * u, y0 + 0.10, g + v * (T(x0 + w * u) - g)), 10, 6)
    else:
        clay(n + "_clay", CLAY2 if kind[0] == "g" else CLAY, x0, x1, T, y0, gp, low=g - 0.5); m = Mesh(); full = kind[0] == "s"; rubble(m, x0, x1, (lambda x: T(x) - 0.05) if full else (lambda x: g + 0.6 + 0.5 * nz((x, i, 4), 0.8)), y0 - (0.05 if full else 0.02), gaps=gp, z0=g - 0.6, sub=3 if near >= 1 else 2); m.make(n + "_stones", STONE)
    if kind[1] == "t": thatch(r, n + "_roof", [CORE, *([STR2, STR3] if i % 2 else [STRAW, STRAWD]), ROD], NEAR * near * (0.8 if near >= 1 else 1), 0.34, 48000)
    else: boards(r, n + "_roof", SHAKE if i % 2 else SHAKE2, DARK, near, step=R.uniform(0.20, 0.27))
    for s in (x0 + 0.02, x1 - 0.02): grid(n + "_side", CLAY2, lambda u, v: (s, y0 + (r.y1 - y0 - 0.4) * u, g - 0.8 + v * (r.z(s, y0 + (r.y1 - y0 - 0.4) * u) - 0.2 - g + 0.8)), 30, 20)
    plankdoor(n + "_door", dx, g, y=y0 + 0.02); smallwin(n + "_win", wx, g + 0.95, y=y0)
    if i % 2: chimney(n + "_chim", x0 + w * R.uniform(0.25, 0.75), r.ym + 0.5, g + ri - 0.6, g + ri + 0.75)
    say("house", i, kind); return r
kinds = {-1: ("pb", 1.0), 1: ("sb", 1.0), -2: ("gt", 0.5), 2: ("gt", 0.5), -3: ("sb", 0.3), 3: ("pb", 0.3), -4: ("gt", 0.25), 4: ("st", 0.25)}
for i, (k, n) in kinds.items(): x0 = -H + i * (W + 0.04) + (0 if i < 0 else 0.02); neighbour(i, x0, W, k, n)
chimney("healer_chim", -1.35, 4.2, roof.z(-1.35, 4.2) - 0.7, roof.z(-1.35, 4.2) + 0.7)

# ------------------------------------------------------------------ yard, wall, stones
wl = Mesh(); feet = []
def drywall(x0, x1, y, h, sub=3):
    f = lambda x: ground(x, y + 0.15); lv = [0.0]; z = 0.0
    while z < h:
        x = x0 + R.uniform(-0.1, 0.1); hh = R.uniform(0.10, 0.17)
        while x < x1:
            w = R.uniform(0.18, 0.46); xm = x + w / 2; tp = h * (0.80 + 0.34 * nz((xm, y, 0), 0.8)) * S(x0 - 0.1, x0 + 0.7, xm) * S(x1 + 0.1, x1 - 0.7, xm) + 0.12
            if z < tp:
                for dy in (-0.13, 0.13): rock(wl, (xm, y + dy + 0.25 * nz((xm, 0, 0), 0.5) + R.uniform(-0.03, 0.03), f(xm) + z + hh / 2 - 0.08), Euler((R.gauss(0, 0.08), R.gauss(0, 0.08), R.gauss(0, 0.12))), (w * 0.54, 0.17, hh * 0.58), sub=sub, mat=R.choice((0, 1)))
            x += w * 0.95
        z += hh * 0.92
    for _ in range(int((x1 - x0) * 2.2)): x = R.uniform(x0, x1); d = R.choice((-1, 1)) * R.uniform(0.35, 0.75); s = R.uniform(0.06, 0.17); rock(wl, (x, y + d, ground(x, y + d) + s * 0.2), Euler((R.random(), R.random(), R.random() * 6)), (s * 1.3, s, s * 0.8), sub=sub, mat=R.choice((0, 1)))
    feet.append((x0, x1, y))
drywall(-3.2, -0.85, -4.35, 0.72); drywall(0.95, 3.3, -4.45, 0.62); drywall(-9.2, -4.4, -4.5, 0.6); drywall(4.6, 9.0, -4.4, 0.7); drywall(-22, -10.6, -4.6, 0.6, 2); drywall(10.4, 24, -4.6, 0.6, 2); wl.make("walls", STONE)
stp = Mesh()
for i, y in enumerate((-0.55, -1.25, -1.95, -2.7, -3.35, -4.0, -4.5, -4.95)): x = DOOR[0] + 0.25 * math.sin(y) * 0.6 + R.uniform(-0.10, 0.10); s = R.uniform(0.27, 0.36) if i else 0.62; rock(stp, (x, y, ground(x, y) + (0.0 if i else 0.10)), Euler((R.gauss(0, 0.03), R.gauss(0, 0.03), R.uniform(-0.3, 0.3) if i else 0)), (s * 1.15, s * 0.8 if i else 0.30, 0.075 if i else 0.12), sub=4, square=0.42, cuts=9)
stp.make("steps", STONE)
wt = Mesh()      # wattle round her beds
def wattle(p0, p1, h=0.42):
    a, b = Vector((*p0, 0)), Vector((*p1, 0)); n = int((b - a).length / 0.28)
    for i in range(n + 1): q = a.lerp(b, i / n); g = ground(q.x, q.y); pole(wt, (q.x, q.y, g - 0.1), (q.x + R.gauss(0, 0.02), q.y, g + h + R.uniform(0, 0.14)), 0.016, 0.013, 6, 0.02)
    for r in range(int(h / 0.034)):
        for i in range(n): sg = 1 if (i + r) % 2 else -1; q0, q1 = a.lerp(b, i / n), a.lerp(b, (i + 1) / n); nn = Vector((-(b - a).y, (b - a).x, 0)).normalized() * 0.018 * sg; pole(wt, (*(q0 - nn).xy, ground(q0.x, q0.y) + 0.03 + r * 0.034 + R.uniform(-0.006, 0.006)), (*(q1 + nn).xy, ground(q1.x, q1.y) + 0.03 + r * 0.034 + R.uniform(-0.006, 0.006)), 0.010, 0.009, 5, 0.01, False)
wattle((-2.9, -3.55), (-1.0, -3.45)); wattle((-1.0, -3.45), (-1.05, -2.0)); wattle((-1.05, -2.0), (-2.9, -2.1)); wt.make("wattle", ROD)
# scanned rocks sunk in the bank and the lane's edge, in families
LIBR = [kit.scan(n, (0, 0, 0), only=k, link=False).data for n, k in (("rock_moss_set_01", 0), ("rock_moss_set_01", 2), ("rock_moss_set_02", 1), ("rock_moss_set_02", 4), ("namaqualand_stones_01", 1), ("namaqualand_stones_01", 3), ("rock_07", 0), ("rock_09", 0))]
dim = [max(max(v.co[i] for v in me.vertices) - min(v.co[i] for v in me.vertices) for i in range(3)) for me in LIBR]; stones = []
def setrock(x, y, s, sink=0.3): k = R.randrange(len(LIBR)); o = bpy.data.objects.new("srock", LIBR[k]); q = s / dim[k]; o.scale = (q, q, q * R.uniform(0.7, 1)); o.location = (x, y, ground(x, y) - s * sink * 0.5); o.rotation_euler = (R.gauss(0, 0.2), R.gauss(0, 0.2), R.random() * 6.28); scene.collection.objects.link(o); stones.append((x, y, s * 0.42))
for cx, cy, n, s in ((-3.8, -9.7, 7, 1.0), (3.6, -10.2, 8, 1.2), (-7.8, -9.4, 6, 0.8), (8.0, -9.6, 7, 1.0), (0.2, -10.8, 6, 0.9), (3.35, -5.0, 4, 0.45), (-3.6, -5.0, 4, 0.4), (3.0, -2.2, 3, 0.35), (12, -10, 7, 1.4), (-13, -10, 7, 1.3), (17, -9.4, 5, 1.0), (-19, -9.5, 5, 1.0)):
    for i in range(n): q = s * (1 if i == 0 else R.uniform(0.2, 0.6)); setrock(cx + R.gauss(0, s * 0.8), cy + R.gauss(0, s * 0.35), q)
peb = Mesh(); pk = []
for _ in range(3400):      # small stones where feet and water leave them: along ruts, wall feet, pool rims
    x, y = R.uniform(-8.5, 8.5), R.uniform(-10.2, -0.4); d = y - lane(x); w = 0.18 + 0.9 * math.exp(-((abs(d) - 1.3) / 0.35) ** 2) + 0.55 * math.exp(-(d / 0.3) ** 2) + 0.6 * max(math.exp(-((math.hypot(x - a, (y - b) * 1.5) / r - 1.15) / 0.2) ** 2) for a, b, r, _ in LEV)
    if R.random() > w * S(-0.25, 0.3, nz((x, y, 41), 0.9) + 0.1) or (abs(x) < H and y > -0.5): continue
    s = 0.011 + 0.045 * R.random() ** 3.2; rock(peb, (x, y, ground(x, y) + s * 0.25), Euler((R.random() * 0.4, R.random() * 0.4, R.random() * 6)), (s * R.uniform(1, 1.6), s, s * 0.7), sub=2, mat=R.choice((0, 1)), cuts=5)
peb.make("pebbles", STONE); say("stones")

# ------------------------------------------------------------------ what grows, where it would
def tuft(n, h, spread, bend, mat):
    m = Mesh()
    for _ in range(n):
        a, d = R.random() * 6.28, spread * R.random() ** 0.7; x, y = math.cos(a) * d, math.sin(a) * d; l = h * R.uniform(0.45, 1.0); la = a + R.gauss(0, 0.9); q = bend * R.uniform(0.3, 1.3) * l; ribbon(m, [Vector((x + math.cos(la) * q * f * f, y + math.sin(la) * q * f * f, l * (f - 0.3 * f * f * bend))) for f in (0, 0.3, 0.6, 0.85, 1)], R.uniform(0.0016, 0.0032) * (1 + h), Vector((-math.sin(la), math.cos(la), 0)), tip=0.05)
    o = m.make("tuft", mat); scene.collection.objects.unlink(o); return o.data
SHORT = [tuft(60, R.uniform(0.06, 0.12), 0.12, 0.5, GRASS) for _ in range(8)]; LONG = [tuft(55, R.uniform(0.25, 0.5), 0.10, 0.6, GRASS) for _ in range(8)]; plants = []
def put(me, x, y, k, name="g", sink=0.012): o = bpy.data.objects.new(name, me); o.location = (x, y, ground(x, y) - sink); o.rotation_euler = (0, 0, R.random() * 6.28); o.scale = (k, k, k * R.uniform(0.85, 1.15)); scene.collection.objects.link(o)
def wallness(x, y): return max([math.exp(-(max(0, abs(y - wy) - 0.28) / 0.16) ** 2) * S(a - 0.3, a, x) * S(b + 0.3, b, x) for a, b, wy in feet] + [math.exp(-(max(0, math.hypot(x - a, y - b) - r) / 0.14) ** 2) for a, b, r in stones] + [math.exp(-((y + 0.15) / 0.22) ** 2) if abs(x - DOOR[0]) > 0.75 else 0])
blocked = lambda x, y: any(abs(y - wy) < 0.2 and a < x < b for a, b, wy in feet) or any(math.hypot(x - a, y - b) < r * 0.8 for a, b, r in stones) or math.hypot(x - TREE.x, y - TREE.y) < 0.95 or (-0.1 < y < D and abs(x) < 29)
cnt = 0
for _ in range(26000):
    x, y = R.gauss(0, 7.5), R.uniform(-13.5, -0.05); foot, wet, green = masks(x, y); wn = wallness(x, y); w = nz((x, y, 51), 0.5) + 0.6 * nz((x, y, 57), 1.7)
    if blocked(x, y) or R.random() < foot * 1.05 - 0.55 * wn: continue
    if wn > 0.5 and R.random() < 0.55: put(R.choice(LONG), x, y, R.uniform(0.5, 1.15)); cnt += 1
    elif w > 0.10: put(R.choice(LONG if w > 0.42 and R.random() < 0.7 else SHORT), x, y, R.uniform(0.7, 1.4) * (1 + 0.4 * w)); cnt += 1
    elif w > -0.12 and R.random() < 0.3: put(R.choice(SHORT), x, y, R.uniform(0.6, 1.1)); cnt += 1
say("tufts", cnt)
def fam(name, kinds): return [kit.scan(name, (0, 0, 0), only=k, link=False).data for k in kinds]
FERN, NET, WEED, SOR, PERI = fam("fern_02", (0, 1, 2)), fam("nettle_plant", (0, 1, 2)), fam("weed_plant_02", (0, 1, 2)), fam("shrub_sorrel_01", (0, 4, 6)), fam("periwinkle_plant", (0, 2))
def bunch(lib, cx, cy, n, sp, k0, k1):
    for _ in range(n):
        x, y = cx + R.gauss(0, sp), cy + R.gauss(0, sp * 0.5)
        if not blocked(x, y): put(R.choice(lib), x, y, R.uniform(k0, k1), "plant", 0.02)
for a in ((FERN, 2.9, -0.55, 5, 0.35, 0.6, 1.0), (FERN, 0.95, -1.75, 3, 0.2, 0.4, 0.7), (FERN, -3.0, -1.3, 4, 0.3, 0.5, 0.9), (NET, -2.0, -2.7, 9, 0.45, 0.45, 0.8), (SOR, -1.4, -3.0, 6, 0.3, 0.8, 1.3), (WEED, 1.7, -4.05, 6, 0.4, 0.6, 1.1), (WEED, -2.4, -4.8, 6, 0.5, 0.5, 1.0), (NET, 2.8, -4.9, 5, 0.35, 0.4, 0.8), (FERN, -4.2, -9.4, 8, 0.7, 0.7, 1.2), (FERN, 4.3, -9.8, 9, 0.8, 0.7, 1.2), (PERI, 3.2, -3.4, 5, 0.4, 0.6, 1.0), (WEED, 6.3, -4.9, 8, 0.8, 0.6, 1.1), (NET, -6.5, -3.9, 8, 0.8, 0.5, 0.9)): bunch(*a)
hbd = Mesh(); fl = Mesh()      # her beds: low herbs in rough rows
for row in range(4):
    for i in range(13):
        x, y = -2.75 + i * 0.135 + R.gauss(0, 0.03), -3.28 + row * 0.30 + R.gauss(0, 0.03); g = ground(x, y); h = R.uniform(0.09, 0.22) * (1.3 if row % 2 else 0.8)
        for _ in range(26): a = R.random() * 6.28; q = Vector((x + math.cos(a) * R.random() * 0.075, y + math.sin(a) * R.random() * 0.075, g + h * R.uniform(0.15, 1))); leaf(hbd, q, (math.cos(a) * 0.5, math.sin(a) * 0.5, 1), (math.cos(a), math.sin(a), 0.35), R.uniform(0.028, 0.055) * (1.4 if row == 1 else 1))
        if row == 2: [leaf(fl, Vector((x + R.gauss(0, 0.03), y + R.gauss(0, 0.03), g + h + 0.03)), (R.gauss(0, 0.5), R.gauss(0, 0.5), 1), (R.gauss(0, 1), R.gauss(0, 1), 0.2), 0.017) for _ in range(9)]
hbd.make("bed_herbs", HERB, False); fl.make("bed_flowers", tinted("flower", (0.45, 0.42, 0.52), (0.62, 0.60, 0.66), 0.6, 0.3), False)
iv = Mesh(); ist = Mesh()      # ivy: up her left wall, over her neighbour's stones, into the tree
def climb(x, z0, h, y, spread, dens):
    k = R.random() * 60; p = Vector((x, y - 0.05, z0)); n = int(h / 0.05)
    for i in range(n):
        f = i / n; p2 = p + Vector((0.05 * (nz((k, f * h, 0), 1.3) * 2.2 + spread), 0, 0.045)); pole(ist, p, p2, 0.009 * (1 - f) + 0.003, 0.009 * (1 - f) + 0.002, 4, 0, False); p = p2
        for _ in range(int(dens * (0.5 + 1.4 * max(0, 0.4 + nz((k, i * 0.09, 5), 1))))): q = p + Vector((R.gauss(0, 0.10), -R.uniform(0.02, 0.10), R.gauss(0, 0.08))); leaf(iv, q, (R.gauss(0, 0.4), -1, R.gauss(0.25, 0.3)), (R.gauss(0, 0.5), 0, -1), R.uniform(0.045, 0.09), long=0.9)
for x, h, s in ((-3.12, 2.3, 0.1), (-2.95, 1.9, 0.35), (-3.05, 2.5, -0.1), (-3.3, 2.6, -0.5), (-3.6, 2.0, -0.6), (2.95, 2.3, 0.3), (3.4, 2.4, 0.5), (2.75, 1.8, -0.2)): climb(x, ground(x, -0.2), h, -0.10 if abs(x) < H else -0.18, s, 11)
iv.make("ivy", IVY, False); ist.make("ivy_stems", TWIG); mo = Mesh()
for _ in range(120): a = R.uniform(3.3, 6.0); r = R.uniform(0.75, 1.25); x, y = TREE.x + math.cos(a) * r, TREE.y + math.sin(a) * r; g = ground(x, y); s = R.uniform(0.008, 0.024); h = R.uniform(0.02, 0.07); pole(mo, (x, y, g - 0.01), (x + R.gauss(0, 0.006), y, g + h), s * 0.25, s * 0.2, 5, 0, False); lathe(mo, (x, y, g + h - s * 0.2), [(s, 0), (s * 0.85, s * 0.4), (s * 0.4, s * 0.7), (0, s * 0.8)], seg=8)
mo.make("mushrooms", tinted("mush", (0.42, 0.32, 0.20), (0.62, 0.52, 0.38), 0.5, 0.2))
lt = Mesh()      # fallen leaves gather under the tree, along the wall, at the pools
for _ in range(2600):
    x, y = R.gauss(1.2, 3.4), R.gauss(-3.4, 2.4)
    if y > -0.25 or y < -10 or (wallness(x, y) < 0.3 and nz((x, y, 61), 0.8) < 0.05 and R.random() < 0.85): continue
    leaf(lt, (x, y, ground(x, y) + R.uniform(0.006, 0.02)), (R.gauss(0, 0.3), R.gauss(0, 0.3), 1), (R.gauss(0, 1), R.gauss(0, 1), 0), R.uniform(0.05, 0.09), cup=0.3)
lt.make("litter", tinted("litter", (0.10, 0.055, 0.022), (0.26, 0.17, 0.065), 0.7, old=(0.30, 0.13, 0.03)), False)
say("growth", sum(len(o.data.polygons) for o in scene.objects if o.type == "MESH" and o.name[:2] not in ("g.", "pl")), "faces")
bpy.context.preferences.filepaths.use_relative_paths = False; bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(A[0]), compress=False); say("saved")
