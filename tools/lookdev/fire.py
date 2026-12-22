"""A real hearth fire. Everything warm in a frame comes from here.

Wood flames shine because soot in them glows at about 1,900 K; embers glow at 1,000 to 1,300 K. So the light
is deep orange, never lemon or red; the flames look yellow only where they are too bright for the eye;
and the light has size (soft shadows), comes from low down, and falls off with the square of distance.

build() makes the split logs, the bed of embers and ash, the flames (a glowing volume, not a card) and the
light they throw, and returns what the fog needs to know (mist.py: _spill).

In the engine: the same three parts with a flame flipbook made from this volume, one shadowed light whose
strength wanders slowly (1/f noise, 0.5 to 8 Hz, about 12%) and whose place shifts a few centimetres.
"""
import bpy, math, random
from mathutils import Vector, Euler

FLAME = (1.0, 0.40, 0.085)      # 1,900 K in linear sRGB, brightest channel 1


def _nodes(mat):
    mat.use_nodes = True; nt = mat.node_tree; nt.nodes.clear(); return nt, nt.nodes.new, nt.links.new


def _math(nt, op, a, b=None, clamp=False):
    n = nt.nodes.new("ShaderNodeMath"); n.operation = op; n.use_clamp = clamp
    for i, v in enumerate((a, b)):
        if v is None: continue
        if isinstance(v, (int, float)): n.inputs[i].default_value = v
        else: nt.links.new(v, n.inputs[i])
    return n.outputs[0]


def _noise(nt, vec, scale, detail=3.0, stretch=(1, 1, 1), shift=0.0):
    m = nt.nodes.new("ShaderNodeMapping"); nt.links.new(vec, m.inputs["Vector"]); m.inputs["Scale"].default_value = stretch; m.inputs["Location"].default_value = (shift, shift * 1.7, shift * 0.6)
    n = nt.nodes.new("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = scale; n.inputs["Detail"].default_value = detail; nt.links.new(m.outputs[0], n.inputs["Vector"]); return n.outputs["Fac"]


def _coal(name, hot):
    """Charred wood: black, cracked, grey ash on top, and heat showing through the cracks."""
    mat = bpy.data.materials.new(name); nt, new, link = _nodes(mat); out, b = new("ShaderNodeOutputMaterial"), new("ShaderNodeBsdfPrincipled"); link(b.outputs[0], out.inputs["Surface"])
    geo, tc = new("ShaderNodeNewGeometry"), new("ShaderNodeTexCoord"); pos = geo.outputs["Position"]
    ash = _math(nt, "MULTIPLY", _noise(nt, pos, 30.0, 4.0), 0.5); mix = new("ShaderNodeMix"); mix.data_type = "RGBA"; link(ash, mix.inputs["Factor"]); mix.inputs["A"].default_value = (0.012, 0.010, 0.009, 1); mix.inputs["B"].default_value = (0.22, 0.205, 0.19, 1)
    link(mix.outputs["Result"], b.inputs["Base Color"]); b.inputs["Roughness"].default_value = 0.95
    v = new("ShaderNodeTexVoronoi"); v.feature = "DISTANCE_TO_EDGE"; v.inputs["Scale"].default_value = 42.0; link(pos, v.inputs["Vector"])
    crack = _math(nt, "SUBTRACT", 1.0, _math(nt, "MULTIPLY", v.outputs["Distance"], 9.0, True)); patch = _math(nt, "MULTIPLY", _math(nt, "SUBTRACT", _noise(nt, pos, 11.0, 2.0), 0.44), 5.0, True)
    heat = _math(nt, "MULTIPLY", _math(nt, "ADD", _math(nt, "MULTIPLY", crack, 0.75), 0.25), patch)
    bb = new("ShaderNodeBlackbody"); link(_math(nt, "ADD", _math(nt, "MULTIPLY", heat, 420.0), 930.0), bb.inputs[0]); link(bb.outputs[0], b.inputs["Emission Color"]); link(_math(nt, "MULTIPLY", heat, hot), b.inputs["Emission Strength"])
    bu = new("ShaderNodeBump"); bu.inputs["Strength"].default_value = 0.8; bu.inputs["Distance"].default_value = 0.006; link(v.outputs["Distance"], bu.inputs["Height"]); link(bu.outputs[0], b.inputs["Normal"])
    return mat


def _flames(seed, size):
    """Tongues of flame as a volume in object space, metres: wide and pale at the wood, torn upward into points."""
    mat = bpy.data.materials.new("flames"); nt, new, link = _nodes(mat); out, em, tc = new("ShaderNodeOutputMaterial"), new("ShaderNodeEmission"), new("ShaderNodeTexCoord")
    o = tc.outputs["Object"]; sep = new("ShaderNodeSeparateXYZ"); link(o, sep.inputs[0]); H = 0.62 * size; h = _math(nt, "DIVIDE", sep.outputs["Z"], H, True)
    # the sway grows with height; the pattern is drawn out upward, as rising hot gas is
    push = lambda k: _math(nt, "MULTIPLY", _math(nt, "SUBTRACT", _noise(nt, o, 5.5 / size, 2.0, (1, 1, 0.55), seed * 3.1 + k), 0.5), _math(nt, "MULTIPLY", h, 0.42 * size))
    x, y = _math(nt, "ADD", sep.outputs["X"], push(0.0)), _math(nt, "ADD", sep.outputs["Y"], push(7.7)); r = _math(nt, "SQRT", _math(nt, "ADD", _math(nt, "MULTIPLY", x, x), _math(nt, "MULTIPLY", y, y)))
    c = new("ShaderNodeCombineXYZ"); link(x, c.inputs[0]); link(y, c.inputs[1]); link(_math(nt, "MULTIPLY", sep.outputs["Z"], 0.28), c.inputs[2])
    tongue = _noise(nt, c.outputs[0], 17.0 / size, 2.5, (1, 1, 1), seed * 1.3)
    wide = _math(nt, "MULTIPLY", _math(nt, "POWER", _math(nt, "SUBTRACT", 1.0, h), 0.75), 0.21 * size)
    body = _math(nt, "MULTIPLY", _math(nt, "SUBTRACT", wide, r), 11.0 / size, True)
    torn = _math(nt, "MULTIPLY", _math(nt, "SUBTRACT", tongue, _math(nt, "ADD", 0.40, _math(nt, "MULTIPLY", h, 0.17))), 9.0, True)
    foot = _math(nt, "MULTIPLY", h, 9.0, True); fire = _math(nt, "MULTIPLY", _math(nt, "MULTIPLY", body, torn), foot)
    bb = new("ShaderNodeBlackbody"); link(_math(nt, "SUBTRACT", 2050.0, _math(nt, "MULTIPLY", h, 420.0)), bb.inputs[0]); link(bb.outputs[0], em.inputs[0]); link(_math(nt, "MULTIPLY", fire, 85.0 / size), em.inputs["Strength"]); link(em.outputs[0], out.inputs["Volume"])
    return mat


def _log(name, length, rad, rng, mat):
    """A split billet: a wedge section, bent a little, its ends not square."""
    n, rings = 9, 9; vs, fs = [], []; cut = rng.random() * 6.28; bend = rng.uniform(-0.03, 0.03)
    for i in range(rings):
        t = i / (rings - 1); burn = 1 - 0.35 * math.exp(-((t - 0.5) / 0.22) ** 2)       # thinned where it has burned
        for k in range(n):
            a = k / n * 6.2832; rr = rad * burn * (0.62 if math.cos(a - cut) > 0.35 else 1.0) * (1 + rng.uniform(-0.10, 0.10)); vs.append(((t - 0.5) * length + (rng.uniform(-0.012, 0.012) if i in (0, rings - 1) else 0), math.cos(a) * rr + bend * math.sin(t * 3.14), math.sin(a) * rr))
    for i in range(rings - 1):
        for k in range(n): a, b = i * n + k, i * n + (k + 1) % n; fs.append((a, b, b + n, a + n))
    fs += [tuple(range(n - 1, -1, -1)), tuple((rings - 1) * n + k for k in range(n))]
    me = bpy.data.meshes.new(name); me.from_pydata(vs, [], fs); me.materials.append(mat); return bpy.data.objects.new(name, me)


def build(scene, at, door, out, half, strength=1.0, size=1.0, seed=0):
    rng = random.Random(1000 + seed); coll = bpy.data.collections.new(f"fire{seed}"); scene.collection.children.link(coll)
    coal, bed = _coal("charred", 9.0), _coal("embers", 16.0)
    for i in range(6):      # three laid across, three leaning together over them
        a = i * 1.05 + rng.uniform(-0.25, 0.25); o = _log(f"log{i}", rng.uniform(0.36, 0.50) * size, rng.uniform(0.028, 0.044) * size, rng, coal); coll.objects.link(o); lean = 0.10 if i < 3 else rng.uniform(0.62, 0.85)
        o.rotation_euler = Euler((rng.uniform(0, 6.28), -lean, a)); off = Vector((math.cos(a), math.sin(a), 0)) * (-0.02 if i < 3 else -0.10) * size; o.location = at + off + Vector((0, 0, (0.045 + 0.028 * i if i < 3 else 0.15) * size))
    vs, fs = [], []
    for i in range(260):      # embers and ash, thick in the middle, thinning out
        r = abs(rng.gauss(0, 0.13)) * size; a = rng.random() * 6.28; s = rng.uniform(0.006, 0.020) * size; c = Vector((math.cos(a) * r, math.sin(a) * r, 0.028 * size * math.exp(-(r / (0.13 * size)) ** 2) + s * 0.4)); k = len(vs)
        vs += [tuple(c + Vector((dx * s * rng.uniform(0.6, 1.2), dy * s * rng.uniform(0.6, 1.2), dz * s * rng.uniform(0.5, 0.9)))) for dx in (-1, 1) for dy in (-1, 1) for dz in (-1, 1)]
        fs += [tuple(k + j for j in q) for q in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3))]
    me = bpy.data.meshes.new("embers"); me.from_pydata(vs, [], fs); me.materials.append(bed); o = bpy.data.objects.new("embers", me); coll.objects.link(o); o.location = at
    w, H = 0.30 * size, 0.66 * size; me = bpy.data.meshes.new("flames"); me.from_pydata([(x, y, z) for x in (-w, w) for y in (-w, w) for z in (0, H)], [], [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)])
    me.materials.append(_flames(seed + 1, size)); o = bpy.data.objects.new("flames", me); coll.objects.link(o); o.location = at + Vector((0, 0, 0.05 * size)); o.visible_shadow = o.visible_diffuse = o.visible_glossy = False
    for i, (z, share) in enumerate(((0.12, 0.30), (0.27, 0.45), (0.44, 0.25))):      # the light those flames throw, as three soft sources up their height
        l = bpy.data.lights.new("firelight", "POINT"); l.energy = 150.0 * strength * share; l.color = FLAME; l.shadow_soft_size = (0.13 - 0.03 * i) * size
        o = bpy.data.objects.new("firelight", l); coll.objects.link(o); o.location = at + Vector((rng.uniform(-0.04, 0.04), rng.uniform(-0.04, 0.04), z)) * size; o.visible_camera = False
    scene.cycles.volume_step_rate = 0.5
    return {"flame": tuple(at + Vector((0, 0, 0.30 * size))), "door": tuple(door), "out": tuple(Vector((out[0], out[1], 0)).normalized()), "half": half, "strength": strength, "color": FLAME}
