"""Parts for one finished corner of a village: every stone, shake, straw, root and leaf is its own piece, grown from a
seed. Local frame in metres: x along the lane, y into the houses, z up; the house front stands on y = 0."""
import bpy, math, os, sys, random
import numpy as np
from mathutils import Vector, Matrix, Euler, noise
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "lookdev"))
import kit
from kit import Mesh, nz, tex, pole
R = kit.rng
S = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(max(0.0, min(1.0, (x - a) / (b - a))))
BALLS = {k: kit._ball(k) for k in (2, 3, 4)}

# ------------------------------------------------------------------ surfaces
def surf(name, asset, scale=1.0, tint=(1, 1, 1), vary=0.25, uv=False, moss=0.0, bump=0.6, rough=None, sat=1.0, second=None, low=0.0, depth=0.012, attr=None):
    """A scanned surface; each piece its own patch and tone; moss where rain sits, damp at the foot, a second scan in drifts."""
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); N, L = nt.nodes.new, nt.links.new
    out, b = N("ShaderNodeOutputMaterial"), N("ShaderNodeBsdfPrincipled"); L(b.outputs[0], out.inputs[0]); b.inputs["Specular IOR Level"].default_value = 0.22
    tc, geo = N("ShaderNodeTexCoord"), N("ShaderNodeNewGeometry")
    def M(op, a, c=0.0, d=None, clamp=False):
        n = N("ShaderNodeMath"); n.operation = op; n.use_clamp = clamp
        for i, v in enumerate((a, c) if d is None else (a, c, d)):
            if isinstance(v, (int, float)): n.inputs[i].default_value = v
            else: L(v, n.inputs[i])
        return n.outputs[0]
    def noi(sc, det=5, dist=0.0):
        n = N("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = sc; n.inputs["Detail"].default_value = det; n.inputs["Distortion"].default_value = dist; L(geo.outputs["Position"], n.inputs["Vector"]); return n.outputs["Fac"]
    def step(v, a, c): r = N("ShaderNodeMapRange"); r.interpolation_type = "SMOOTHSTEP"; L(v, r.inputs[0]); r.inputs[1].default_value, r.inputs[2].default_value = a, c; return r.outputs[0]
    def mix(f, a, c, mode="MIX"):
        n = N("ShaderNodeMix"); n.data_type = "RGBA"; n.blend_type = mode
        for v, k in ((f, 0), (a, 6), (c, 7)):
            if isinstance(v, tuple): n.inputs[k].default_value = (*v, 1)
            elif isinstance(v, (int, float)): n.inputs[k].default_value = v
            else: L(v, n.inputs[k])
        return n.outputs[2]
    mp = N("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (1 / scale,) * 3; L(tc.outputs["UV"] if uv else geo.outputs["Position"], mp.inputs["Vector"])
    sh = N("ShaderNodeVectorMath"); sh.operation = "SCALE"; sh.inputs[0].default_value = (17.3, 9.1, 5.7); L(geo.outputs["Random Per Island"], sh.inputs["Scale"]); L(sh.outputs[0], mp.inputs["Location"])
    def im(asset, kind, data):
        f = tex(asset, kind)
        if not f: return None
        t = N("ShaderNodeTexImage"); t.image = bpy.data.images.load(f, check_existing=True); t.image.colorspace_settings.name = "Non-Color" if data else "sRGB"
        if not uv: t.projection = "BOX"; t.projection_blend = 0.35
        L(mp.outputs[0], t.inputs[0]); return t.outputs[0]
    c = im(asset, "diff", False)
    if second: c = mix(step(noi(second[2], 6, 0.6), 0.44, 0.60), c, mix(1.0, im(second[0], "diff", False), tuple(second[1]), "MULTIPLY"))
    c = mix(1.0, c, tuple(tint), "MULTIPLY")
    if sat != 1: hs = N("ShaderNodeHueSaturation"); hs.inputs["Saturation"].default_value = sat; L(c, hs.inputs["Color"]); c = hs.outputs[0]
    tone = M("MULTIPLY", M("ADD", 1 - vary, M("MULTIPLY", geo.outputs["Random Per Island"], 2 * vary)), M("ADD", 0.62, M("MULTIPLY", noi(1.3, 6), 0.76)))
    sp = N("ShaderNodeSeparateXYZ"); L(geo.outputs["Position"], sp.inputs[0]); sn = N("ShaderNodeSeparateXYZ"); L(geo.outputs["Normal"], sn.inputs[0])
    if low: tone = M("MULTIPLY", tone, M("SUBTRACT", 1.0, M("MULTIPLY", step(M("ADD", sp.outputs[2], M("MULTIPLY", noi(2.2), -1.1)), 0.35, -0.55), low)))
    sc = N("ShaderNodeVectorMath"); sc.operation = "SCALE"; L(c, sc.inputs[0]); L(tone, sc.inputs["Scale"]); c = sc.outputs[0]; ro = im(asset, "rough", True) if rough is None else rough
    if moss:
        w = step(M("ADD", M("MULTIPLY", sn.outputs[2], 0.62), M("MULTIPLY", noi(3.1, 8, 0.8), 1.5)), 1.32 - 0.62 * moss, 1.52 - 0.55 * moss); w = M("MULTIPLY", w, step(noi(26, 3), 0.28, 0.5))
        g = mix(noi(9, 4), (0.030, 0.042, 0.012), (0.115, 0.118, 0.030)); c = mix(w, c, g)
    L(c, b.inputs["Base Color"])
    if ro is None or isinstance(ro, (int, float)): b.inputs["Roughness"].default_value = ro or 0.88
    else: L(ro, b.inputs["Roughness"])
    h = im(asset, "disp", True) or im(asset, "diff", False); bu = N("ShaderNodeBump"); bu.inputs["Strength"].default_value = bump; bu.inputs["Distance"].default_value = depth; L(h, bu.inputs["Height"]); L(bu.outputs[0], b.inputs["Normal"]); return m

def tinted(name, lo, hi, rough=0.8, through=0.0, old=None):
    """Thin things (straw, leaves, herbs): each piece its own colour between two, some of them old."""
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); N, L = nt.nodes.new, nt.links.new; out, b, g, r, n = N("ShaderNodeOutputMaterial"), N("ShaderNodeBsdfPrincipled"), N("ShaderNodeNewGeometry"), N("ShaderNodeValToRGB"), N("ShaderNodeTexNoise")
    L(g.outputs["Random Per Island"], r.inputs[0]); e = r.color_ramp.elements; e[0].color, e[1].color = (*lo, 1), (*hi, 1)
    if old: k = r.color_ramp.elements.new(0.9); k.color = (*hi, 1); e[-1].color = (*old, 1)
    n.inputs["Scale"].default_value = 1.6; n.inputs["Detail"].default_value = 5; L(g.outputs["Position"], n.inputs["Vector"]); mr = N("ShaderNodeMapRange"); L(n.outputs[0], mr.inputs[0]); mr.inputs[1].default_value, mr.inputs[2].default_value, mr.inputs[3].default_value, mr.inputs[4].default_value = 0.3, 0.7, 0.5, 1.35
    s = N("ShaderNodeVectorMath"); s.operation = "SCALE"; L(r.outputs[0], s.inputs[0]); L(mr.outputs[0], s.inputs["Scale"]); L(s.outputs[0], b.inputs["Base Color"]); b.inputs["Roughness"].default_value = rough; b.inputs["Specular IOR Level"].default_value = 0.2
    if through: t, mx = N("ShaderNodeBsdfTranslucent"), N("ShaderNodeMixShader"); L(s.outputs[0], t.inputs[0]); mx.inputs[0].default_value = through; L(b.outputs[0], mx.inputs[1]); L(t.outputs[0], mx.inputs[2]); L(mx.outputs[0], out.inputs[0])
    else: L(b.outputs[0], out.inputs[0])
    return m

def lit(name, col, power):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); o, e = nt.nodes.new("ShaderNodeOutputMaterial"), nt.nodes.new("ShaderNodeEmission"); nt.links.new(e.outputs[0], o.inputs[0]); e.inputs[0].default_value = (*col, 1); e.inputs[1].default_value = power; return m

# ------------------------------------------------------------------ pieces
def rock(mesh, at, turn, size, mat=0, sub=3, square=0.5, cuts=11):
    """A field stone: pressed toward a block, split flat at odd angles, weathered. size = half extents."""
    k = R.random() * 90; cc = [(Vector((R.gauss(0, 1), R.gauss(0, 1), R.gauss(0, 1))).normalized(), R.uniform(0.60, 0.93)) for _ in range(cuts)]; vs = []
    for v in BALLS[sub][0]:
        p = Vector([math.copysign(abs(c) ** square, c) for c in v]); p *= 0.95 / max(0.75, p.length ** 0.3)
        for n, d in cc:
            e = p.dot(n) - d
            if e > 0: p -= n * e * 0.9
        p *= 1 + 0.09 * nz(v, 1.7, k) + 0.05 * nz(v, 4.5, k); q = Vector((p.x * size[0], p.y * size[1], p.z * size[2])); q.rotate(turn); vs.append(Vector(at) + q)
    mesh.add(vs, BALLS[sub][1], mat=mat)

def board(mesh, o, ax, up, n, ln, wd, th, mat=0, rag=0.03, seg=3):
    """A split board: o = middle of its head, ax down its length, up across its width, n its face; ends ragged, slightly warped."""
    ax, up, n = Vector(ax).normalized(), Vector(up).normalized(), Vector(n).normalized(); k = R.random() * 50; cu = R.gauss(0, 0.10) * wd; vs, uv, fs = [], [], []; tw = R.gauss(0, 0.05); us = R.random() * 5
    e0, e1 = [R.uniform(-rag, rag) for _ in range(2)], [R.uniform(-rag, rag) for _ in range(2)]
    for i in range(seg + 1):
        f = i / seg
        for j, (a, t) in enumerate(((-1, 0), (0, 0), (1, 0), (1, 1), (0, 1), (-1, 1))):
            w = wd * 0.5 * (1 + 0.10 * nz((f * 2, a * 3, k), 1.0)); l = ln * f + (e0 if i == 0 else e1 if i == seg else [0, 0])[0 if a < 0 else 1] * (0 if 0 < i < seg else 1); bow = cu * (f - 0.5) ** 2 * 3 + (cu if a == 0 else 0) + tw * a * f * wd
            vs.append(Vector(o) + ax * l + up * (a * w) + n * (bow - t * th * (1 - 0.25 * f))); uv.append((us + a * w, l + us * 3))
    for i in range(seg):
        for j in range(6): a, c = i * 6 + j, i * 6 + (j + 1) % 6; fs.append((a, c, c + 6, a + 6))
    fs += [(5, 4, 3, 2, 1, 0), tuple(seg * 6 + j for j in range(6))]; mesh.add(vs, fs, uv, mat)

def ribbon(mesh, pts, w, side, mat=0, tip=0.15):
    vs, fs = [], []; n = len(pts)
    for i, p in enumerate(pts): q = w * (1 - (1 - tip) * (i / (n - 1)) ** 2); vs += [p - side * q, p + side * q]
    for i in range(n - 1): fs.append((2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2))
    mesh.add(vs, fs, mat=mat)

def grid(name, mats, fn, nu, nv, uv=None):
    m = Mesh(); m.add([Vector(fn(i / nu, j / nv)) for j in range(nv + 1) for i in range(nu + 1)], [(j * (nu + 1) + i, j * (nu + 1) + i + 1, (j + 1) * (nu + 1) + i + 1, (j + 1) * (nu + 1) + i) for j in range(nv) for i in range(nu)], [((uv or (lambda a, b: (a, b)))(i / nu, j / nv)) for j in range(nv + 1) for i in range(nu + 1)]); return m.make(name, mats)

def leaf(mesh, p, n, d, size, mat=0, long=1.0, cup=0.15):
    p = Vector(p); n = Vector(n).normalized(); d = Vector(d); d = (d - n * d.dot(n)).normalized(); s = n.cross(d); vs = [p + d * size * long * y + s * size * x + n * size * (abs(x) * cup * 2 - cup * y * y) for x, y in ((0, 0), (-0.26, 0.32), (0, 0.36), (0.26, 0.32), (-0.20, 0.70), (0, 0.72), (0.20, 0.70), (0, 1.0))]
    mesh.add(vs, [(0, 2, 1), (0, 3, 2), (1, 2, 5, 4), (2, 3, 6, 5), (4, 5, 7), (5, 6, 7)], mat=mat)

# ------------------------------------------------------------------ roofs over a height field
class Roof:
    """z(x, y) over [x0, x1] x [y0, y1], ridge along x; the same field carries straw or boards."""
    def __init__(s, x0, x1, y0, y1, eave, ridge, base=0.0, sag=0.16, brow=None, bell=0.88, seed=0, dents=()):
        s.x0, s.x1, s.y0, s.y1, s.eave, s.ridge, s.base, s.sag, s.brow, s.bell, s.k, s.dents = x0, x1, y0, y1, eave, ridge, base, sag, brow, bell, seed * 7.7, dents; s.ym = (y0 + y1) / 2
    def z(s, x, y):
        u = (x - s.x0) / (s.x1 - s.x0); t = 1 - abs(y - s.ym) / (s.y1 - s.ym); t = max(0.0, t); z = s.eave + (s.ridge - s.eave) * t ** s.bell
        z -= s.sag * math.sin(math.pi * u) * (0.35 + t) ; z += 0.10 * nz((x, y, s.k), 0.55) + 0.035 * nz((x, y, s.k + 3), 1.9)
        if s.brow and y < s.ym: bx, bw, bh = s.brow; z += bh * math.exp(-((x - bx) / bw) ** 2) * S(0.55, 0.0, t)
        for dx, dy, dr, dd in s.dents: z -= dd * math.exp(-((x - dx) ** 2 + (y - dy) ** 2) / dr ** 2)
        return s.base + z
    def p(s, x, y): return Vector((x, y, s.z(x, y)))
    def frame(s, x, y, e=0.06):
        sg = -1 if y < s.ym else 1; a = s.p(x, y); d = (s.p(x, y + sg * e) - a).normalized(); r = (s.p(x + e, y) - a).normalized(); n = r.cross(d) * (1 if sg > 0 else -1); n = n if n.z > 0 else -n; return a, d, r, n.normalized()

def thatch(roof, name, mats, near=1.0, thick=0.34, n=26000, holes=()):
    """Straw laid in shaggy courses from the eave up, each course its own tone; a thick cut edge, a bound ridge, strays."""
    cov = Mesh(); nx, ny = int((roof.x1 - roof.x0) / 0.12), int((roof.y1 - roof.y0) / 0.12); X = lambda i: roof.x0 + (roof.x1 - roof.x0) * i / nx; Y = lambda j: roof.y0 + (roof.y1 - roof.y0) * j / ny; g = lambda i, j: j * (nx + 1) + i; b = (nx + 1) * (ny + 1)
    top = [roof.p(X(i), Y(j)) - Vector((0, 0, 0.05)) for j in range(ny + 1) for i in range(nx + 1)]; under = [p - Vector((0, 0, thick * (0.8 + 0.3 * nz(p, 1.1)))) for p in top]; fs = [(g(i, j), g(i + 1, j), g(i + 1, j + 1), g(i, j + 1)) for j in range(ny) for i in range(nx)]; fs += [tuple(b + k for k in f[::-1]) for f in list(fs)]
    ed = [(g(i, 0), g(i + 1, 0)) for i in range(nx)] + [(g(i + 1, ny), g(i, ny)) for i in range(nx)] + [(g(nx, j), g(nx, j + 1)) for j in range(ny)] + [(g(0, j + 1), g(0, j)) for j in range(ny)]; fs += [(c, a, a + b, c + b) for a, c in ed]; cov.add(top + under, fs); cov.make(name + "_core", mats[0])
    m = Mesh(); half = roof.y1 - roof.ym; course = 0.27
    for _ in range(int(n * near)):
        x = R.uniform(roof.x0 - 0.02, roof.x1 + 0.02); sg = -1 if R.random() < 0.72 else 1; d = R.random() * half; y = roof.ym + sg * d; k = (d + 0.10 * nz((x, 0, roof.k), 1.6) + 0.05 * nz((x, 1, roof.k), 5)) / course; f = k - math.floor(k); lift = 0.012 + 0.075 * f ** 1.6 + 0.02 * nz((x, y, 1), 3)
        if any(abs(x - a) < c and abs(y - e) < c for a, e, c in holes): continue
        a, dn, rt, nn = roof.frame(x, max(roof.y0, min(roof.y1, y))); ln = R.uniform(0.16, 0.42); w = R.uniform(0.0035, 0.0075) / min(1, near ** 0.5); dv = (dn + rt * R.gauss(0, 0.13) + nn * R.gauss(0.0, 0.05)).normalized(); s = dv.cross(nn).normalized(); s.rotate(Matrix.Rotation(R.uniform(-0.7, 0.7), 3, dv)); p = a + nn * (lift + R.uniform(-0.01, 0.022))
        sagv = Vector((0, 0, -1)) * ln * R.uniform(0, 0.10); ribbon(m, [p - dv * ln * 0.5, p, p + dv * ln * 0.5 + sagv], w, s, mat=1 if f > 0.86 and R.random() < 0.6 else 0)
    for sg in (-1, 1):      # the cut edge: a deep brush of ends, hanging unevenly
        for _ in range(int((9000 if sg < 0 else 2500) * near * (roof.x1 - roof.x0) / 6.5)):
            x = R.uniform(roof.x0, roof.x1); y = roof.y0 if sg < 0 else roof.y1; h = R.random(); a, dn, rt, nn = roof.frame(x, y); p = a - Vector((0, 0, 1)) * (h * thick * 1.05) + Vector((0, -sg * R.uniform(-0.05, 0.12) * -1, 0)); ln = R.uniform(0.08, 0.24) * (1.5 if R.random() < 0.05 else 1) * (1.0 + 0.5 * nz((x, sg, 5), 2.2)); dv = (dn + Vector((R.gauss(0, 0.16), 0, -0.25 - R.random() * 0.35 * h))).normalized(); s = Vector((1, 0, 0)); s.rotate(Matrix.Rotation(R.uniform(-1, 1), 3, dv)); w = R.uniform(0.0035, 0.007) / min(1, near ** 0.5)
            ribbon(m, [p, p + dv * ln * 0.6, p + dv * ln + Vector((0, 0, -ln * R.uniform(0.02, 0.22)))], w, s, mat=0 if h < 0.5 else 1)
    for side in (roof.x0, roof.x1):
        for _ in range(int(4200 * near)):
            y = R.uniform(roof.y0, roof.y1); h = R.random(); a, dn, rt, nn = roof.frame(side, y); o = Vector((-1 if side == roof.x0 else 1, 0, 0)); p = a - nn * h * thick - o * 0.03; dv = (o * R.uniform(0.3, 1) + dn * 0.9 + Vector((0, 0, -0.25))).normalized(); ribbon(m, [p, p + dv * R.uniform(0.06, 0.17)], R.uniform(0.004, 0.007), dv.cross(nn).normalized(), mat=0 if h < 0.5 else 1)
    for _ in range(int(5200 * near * (roof.x1 - roof.x0) / 6.5)):      # bundles bent over the ridge
        x = R.uniform(roof.x0, roof.x1); w = 0.34 + 0.12 * nz((x, 2, roof.k), 1.4); hh = 0.05 + 0.05 * abs(nz((x, 7, roof.k), 2.3)) + R.uniform(0, 0.03); sk = R.gauss(0, 0.06); pts = []
        for f in (-1, -0.5, 0, 0.5, 1): y = roof.ym + f * w * R.uniform(0.8, 1.15); a, dn, rt, nn = roof.frame(x + sk * f, y); pts.append(a + nn * (hh * (1.2 - 0.6 * abs(f))) + Vector((0, 0, 0.04 * (1 - abs(f)))))
        ribbon(m, pts, R.uniform(0.004, 0.008), Vector((1, 0, 0)), mat=0, tip=0.6)
    m.make(name + "_straw", [mats[1], mats[2]], False); pl = Mesh()
    for sg in (-1, 1):      # hazel rods that hold the ridge down, pinned with split spars
        for off in (0.22, 0.40):
            x = roof.x0 + 0.1
            while x < roof.x1 - 0.2: l = R.uniform(0.9, 1.6); xe = min(roof.x1 - 0.05, x + l); f = lambda q, o_: (lambda a: a[0] + a[3] * 0.115)(roof.frame(q, roof.ym + sg * (o_ + 0.03 * nz((q, sg, o_), 2)))); pole(pl, f(x, off), f(xe, off), 0.012, 0.009, 6, 0.008); x = xe - 0.12
    for i in range(int((roof.x1 - roof.x0) / 0.3)):
        x = roof.x0 + 0.15 + i * 0.3 + R.uniform(-0.05, 0.05); sg = -1; a = roof.frame(x, roof.ym - 0.20); c = roof.frame(x + R.choice((-1, 1)) * 0.17, roof.ym - 0.42); pole(pl, a[0] + a[3] * 0.12, c[0] + c[3] * 0.12, 0.008, 0.007, 5, 0.01)
    pl.make(name + "_rods", mats[3])

def boards(roof, name, mat, under, near=1.0, wide=(0.10, 0.24), step=0.23, thick=0.022, lost=0.012):
    """Split shakes in wandering courses, none the same width, some slipped, a few lost."""
    nx, ny = 30, 40; X = lambda u: roof.x0 + (roof.x1 - roof.x0) * u; grid(name + "_core", under, lambda u, v: roof.p(X(u), roof.y0 + (roof.y1 - roof.y0) * v) - Vector((0, 0, 0.05)), nx, ny); m = Mesh(); half = roof.y1 - roof.ym
    sl = math.hypot(half, roof.ridge - roof.eave) / half; rows = int(half * sl / (step / near ** 0.4))
    for sg in (-1, 1):
        if sg > 0 and near < 1: continue
        for r in range(rows):
            x = roof.x0 - 0.05; d0 = half * (1 - (r + 0.0) / rows)
            while x < roof.x1 + 0.03:
                w = R.uniform(*wide) / near ** 0.5; ln = half * sl / rows * R.uniform(1.75, 2.1); xm = x + w / 2; d = d0 + 0.05 * nz((x, roof.k, r * 0.3), 1.1) + R.gauss(0, 0.008); x += w + R.uniform(0.002, 0.009)
                if R.random() < lost: continue
                slip = 0.07 * R.random() if R.random() < 0.05 else 0; y = roof.ym + sg * max(0.02, min(half - 0.01, d)); a, dn, rt, nn = roof.frame(max(roof.x0, min(roof.x1, xm)), y); yaw = R.gauss(0, 0.022) + (R.gauss(0, 0.10) if R.random() < 0.04 else 0); dn2 = (dn + rt * yaw).normalized(); rt2 = (rt - dn * yaw).normalized(); a = Vector((xm, a.y, a.z)) + dn * slip; tilt = 0.075
                board(m, a - dn2 * ln * 0.93 + nn * 0.016, (dn2 + nn * tilt), rt2, nn, ln, w, thick * R.uniform(0.7, 1.4), rag=0.012)
    x = roof.x0
    while x < roof.x1:      # ridge boards, leaning over one another
        w = R.uniform(0.35, 0.7)
        for sg in (-1, 1): a, dn, rt, nn = roof.frame(min(roof.x1, x + w / 2), roof.ym + sg * 0.05); board(m, a + Vector((-w / 2 - 0.03, 0, 0.05)) + dn * 0.08 + nn * 0.03, (1, 0, R.gauss(0, 0.02)), dn, nn, w + 0.06, 0.20, 0.022, rag=0.01)
        x += w
    m.make(name + "_shakes", mat, False)

# ------------------------------------------------------------------ walls
def rubble(mesh, x0, x1, top, y, out=0.07, size=(0.13, 0.30), gaps=(), z0=-0.25, sub=3, turn=0.0, at=(0, 0, 0), depth=0.16):
    """Courses of field stones that wander; top(x) = how high; gaps = boxes left clear."""
    z = z0; mt = Matrix.Rotation(turn, 3, "Z"); at = Vector(at)
    while z < max(top(x0 + (x1 - x0) * i / 20) for i in range(21)):
        h = R.uniform(size[0], size[1]) * 0.75; x = x0 + R.uniform(-0.1, 0.05)
        while x < x1:
            w = R.uniform(size[0] * 1.1, size[1] * 1.6); hh = h * R.uniform(0.82, 1.15); cx, cz = x + w / 2, z + h / 2 + 0.05 * nz((x, z, 0), 1.3); x += w * 0.97
            if cz > top(cx) or any(a - w * 0.42 < cx < b + w * 0.42 and c - hh * 0.4 < cz < d + hh * 0.4 for a, b, c, d in gaps): continue
            p = Vector((cx, y - out + R.uniform(-0.025, 0.025) + depth * 0.5, cz)); p.rotate(mt); rock(mesh, at + p, Euler((R.gauss(0, 0.05), R.gauss(0, 0.07), turn + R.gauss(0, 0.05))), (w * 0.52, depth * R.uniform(0.85, 1.1), hh * 0.54), sub=sub, mat=R.choice((0, 0, 1)))
        z += h * 0.93

def clay(name, mat, x0, x1, top, y, gaps=(), low=-0.3, turn=None, lump=0.03, at=(0, 0, 0)):
    """Hand-laid clay: no flat place, soft at every opening."""
    nx, nz_ = int((x1 - x0) / 0.045), 70; m = Mesh(); vs = []; ok = []; mt = Matrix.Rotation(turn or 0, 3, "Z")
    for j in range(nz_ + 1):
        for i in range(nx + 1):
            x = x0 + (x1 - x0) * i / nx; z = low + (top(x) - low) * j / nz_; q = 0.0; hit = False
            for a, b, c, d in gaps:
                dx, dz = max(a - x, x - b), max(c - z, z - d); e = max(dx, dz); hit |= e < -0.02
                if e < 0.16: q = max(q, (1 - max(0, e) / 0.16) ** 2)
            p = Vector((x, y + lump * 1.3 * nz((x, z, y), 0.8) + lump * 0.5 * nz((x, z, y + 4), 3.1) + 0.006 * nz((x, z, 9), 9) + 0.07 * q, z)); p.rotate(mt); vs.append(Vector(at) + p); ok.append(not hit)
    g = lambda i, j: j * (nx + 1) + i; m.add(vs, [f for j in range(nz_) for i in range(nx) for f in [(g(i, j), g(i + 1, j), g(i + 1, j + 1), g(i, j + 1))] if all(ok[k] for k in f)]); return m.make(name, mat)

# ------------------------------------------------------------------ a tree that has had a thousand years
def fuse(name, mesh, mat, voxel=0.035, knots=0.05, keep=None):
    """Poles melted into one living body, then furrowed along their length."""
    o = mesh.make(name, mat); bpy.context.view_layer.objects.active = o; r = o.modifiers.new("r", "REMESH"); r.mode = "VOXEL"; r.voxel_size = voxel; s = o.modifiers.new("s", "SMOOTH"); s.factor = 0.5; s.iterations = 5
    dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(o.evaluated_get(dg)); o.modifiers.clear(); o.data = me; me.materials.clear(); me.materials.append(mat); co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", co); no = np.empty_like(co); me.vertices.foreach_get("normal", no); co, no = co.reshape(-1, 3), no.reshape(-1, 3)
    for i in range(len(co)): p = co[i]; a = 1 - abs(nz((p[0] * 5.2, p[1] * 5.2, p[2] * 1.1), 1.0)) * 2; co[i] += no[i] * (knots * 0.42 * a + knots * 0.9 * nz(p, 1.9) + 0.008 * nz((p[0] * 4, p[1] * 4, p[2]), 6))
    me.vertices.foreach_set("co", co.ravel()); me.polygons.foreach_set("use_smooth", [True] * len(me.polygons)); me.update(); return o

def grow(mesh, twigs, p, d, r, ln, depth, pull=Vector((0, 0, 0.1)), tips=None):
    """One limb and all that comes off it; joints heavy, reach crooked."""
    n = max(3, int(ln / 0.42)); q = p.copy(); d = d.normalized(); k = R.random() * 99
    for i in range(n):
        f0, f1 = i / n, (i + 1) / n; d = (d + Vector((nz((k, f0 * 3, 0), 1.7), nz((k, f0 * 3, 7), 1.7), nz((k, f0 * 3, 13), 1.4))) * 0.62 + pull * 0.35).normalized(); e = q + d * (ln / n); a, b = r * (1 - 0.48 * f0), r * (1 - 0.48 * f1); pole(mesh if r > 0.05 else twigs, q, e, a * 1.02, b, 9 if r > 0.05 else 5, 0.02, r > 0.05); q = e
        if depth > 0 and i > 0 and R.random() < (0.62 if r > 0.05 else 0.8):
            s = d.orthogonal().normalized(); s.rotate(Matrix.Rotation(R.random() * 6.283, 3, d)); grow(mesh, twigs, q, d * 0.55 + s * R.uniform(0.7, 1.1), b * R.uniform(0.45, 0.72), ln * R.uniform(0.42, 0.72), depth - 1, pull, tips)
    if depth > 0:
        for _ in range(2): s = d.orthogonal().normalized(); s.rotate(Matrix.Rotation(R.random() * 6.283, 3, d)); grow(mesh, twigs, q, d + s * R.uniform(0.4, 0.8), r * 0.5 * R.uniform(0.75, 1.0), ln * R.uniform(0.45, 0.75), depth - 1, pull, tips)
    elif tips is not None: tips.append((q, d))
