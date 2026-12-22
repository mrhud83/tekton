"""The 'look' material pass: the chosen CC0 family graded to one set of albedo anchors.

Each scan's real mean colour is measured (in linear light) and a per-channel gain brings it to its
anchor (sRGB albedo targets from the Fable material review), so the family holds together whatever
the sources were. Surfaces blend by the generator's vertex weights (attribute "Color": R rubble,
G dirt, B wear). UVs are world metres, so every scale below is a physical size.
"""
import bpy, os, json, math
from PIL import Image

CACHE = os.path.join(os.environ.get("TEKTON_ASSET_CACHE", os.path.expanduser("~/tekton-asset-cache")), "polyhaven")
RES = "2k"

# albedo anchors, sRGB 0-255 (docs/assets/FABLE-materials.md)
ANCHOR = {
    "lime": (208, 196, 180), "rubble": (160, 146, 124), "dust": (184, 164, 140), "aggregate": (170, 150, 126),
    "verge": (150, 132, 108), "stone": (172, 158, 136), "timber": (82, 67, 57), "roof": (168, 148, 124),
    "linen": (205, 190, 165), "ashlar": (176, 160, 136),
}
SRC = {
    "lime": "white_stucco_02", "rubble": "stone_wall", "dust": "baseball_playground", "aggregate": "rocky_trail",
    "verge": "rocks_ground_06", "stone": "rock_boulder_dry", "timber": "wood_trunk_wall", "roof": "mud_cracked_dry_riverbed_002",
    "linen": "hessian_380", "door": "weathered_plank_siding", "ashlar": "sandstone_blocks_05",
    "bark": "wood_trunk_wall", "hill": "dry_ground_01",
}
ANCHOR["bark"] = (96, 86, 74); ANCHOR["hill"] = (164, 146, 116)
HAZE = (0.52, 0.64, 1.0)   # linear; the far air colour, warm-neutral under a late-morning sky
ANCHOR["door"] = (92, 78, 66)

def lin(c):
    c = c / 255.0
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

_gain_cache = {}
def gain(key):
    """Per-channel linear gain that brings the scan's mean albedo to its anchor."""
    if key in _gain_cache: return _gain_cache[key]
    f = tex_path(SRC[key], "diff")
    im = Image.open(f).convert("RGB").resize((256, 256))
    px = list(im.getdata()); n = len(px)
    mean = [sum(lin(p[i]) for p in px) / n for i in range(3)]
    g = [lin(ANCHOR[key][i]) / max(mean[i], 1e-4) for i in range(3)]
    _gain_cache[key] = g
    return g

def tex_path(asset, kind):
    d = os.path.join(CACHE, asset, RES)
    for f in os.listdir(d):
        if f"_{kind}_" in f: return os.path.join(d, f)
    raise FileNotFoundError(f"{asset} {kind} in {d}")

# ---------------------------------------------------------------- node helpers
class G:
    def __init__(self, mat):
        self.m = mat; self.nt = mat.node_tree; self.n = self.nt.nodes; self.l = self.nt.links
        self.n.clear()
        self.out = self.n.new("ShaderNodeOutputMaterial")
        self.bsdf = self.n.new("ShaderNodeBsdfPrincipled")
        self.link(self.bsdf, 0, self.out, 0)
        self.bsdf.inputs["Specular IOR Level"].default_value = 0.35
    def link(self, a, ao, b, bi): self.l.new(a.outputs[ao] if not isinstance(ao, str) else a.outputs[ao], b.inputs[bi] if not isinstance(bi, str) else b.inputs[bi])
    def node(self, kind, **kw):
        x = self.n.new(kind)
        for k, v in kw.items():
            if k.startswith("in_"): x.inputs[k[3:]].default_value = v
            else: setattr(x, k, v)
        return x
    def uv(self, scale, rot=0.0, offset=(0, 0)):
        tc = self.node("ShaderNodeTexCoord"); mp = self.node("ShaderNodeMapping")
        mp.inputs["Scale"].default_value = (1 / scale, 1 / scale, 1); mp.inputs["Rotation"].default_value = (0, 0, rot)
        mp.inputs["Location"].default_value = (offset[0], offset[1], 0)
        self.link(tc, "UV", mp, "Vector"); return mp
    def image(self, asset, kind, vec, data=False):
        t = self.node("ShaderNodeTexImage"); t.image = bpy.data.images.load(tex_path(asset, kind), check_existing=True)
        t.image.colorspace_settings.name = "Non-Color" if data else "sRGB"; t.interpolation = "Cubic"
        self.link(vec, 0, t, "Vector"); return t
    def graded(self, key, vec):
        """The scan's colour times its anchor gain."""
        t = self.image(SRC[key], "diff", vec)
        g = gain(key); mul = self.node("ShaderNodeVectorMath", operation="MULTIPLY")
        mul.inputs[1].default_value = g
        self.link(t, "Color", mul, 0)
        return t, mul
    def math(self, op, a=None, b=None, clamp=False):
        m = self.node("ShaderNodeMath", operation=op, use_clamp=clamp)
        for i, v in enumerate((a, b)):
            if v is None: continue
            if isinstance(v, (int, float)): m.inputs[i].default_value = v
            else: self.link(v[0], v[1], m, i)
        return m
    def mix(self, fac, a, b, blend="MIX"):
        m = self.node("ShaderNodeMix", data_type="RGBA", blend_type=blend)
        if isinstance(fac, (int, float)): m.inputs["Factor"].default_value = fac
        else: self.link(fac[0], fac[1], m, "Factor")
        for slot, v in (("A", a), ("B", b)):
            if isinstance(v, tuple) and len(v) == 4: m.inputs[slot].default_value = v
            else: self.link(v[0], v[1], m, slot)
        return m
    def attr(self):
        a = self.node("ShaderNodeAttribute", attribute_name="Color"); sep = self.node("ShaderNodeSeparateColor")
        self.link(a, "Color", sep, "Color"); return sep   # outputs Red, Green, Blue
    def world_noise(self, scale, detail=2.0):
        tc = self.node("ShaderNodeTexCoord"); nz = self.node("ShaderNodeTexNoise", in_Scale=scale, in_Detail=detail)
        self.link(tc, "Object", nz, "Vector"); return nz
    def normal_map(self, tex, strength=1.0):
        nm = self.node("ShaderNodeNormalMap", in_Strength=strength); self.link(tex, "Color", nm, "Color"); return nm

def macro(g, color_node_out, amount=0.06):
    """World-scale 8-20 m variation of value and warmth, a few percent."""
    nz = g.world_noise(0.07, 1.0)
    shift = g.math("SUBTRACT", (nz, "Fac"), 0.5); amt = g.math("MULTIPLY", (shift, 0), amount * 2)
    add = g.math("ADD", (amt, 0), 1.0)
    mul = g.node("ShaderNodeVectorMath", operation="SCALE")
    g.link(color_node_out[0], color_node_out[1], mul, 0); g.link(add, 0, mul, "Scale")
    return mul

# ---------------------------------------------------------------- materials
def wall(mat):
    g = G(mat); w = g.attr()
    uv_lime = g.uv(3.0); uv_rub = g.uv(2.4)
    lime_t, lime = g.graded("lime", uv_lime)
    rub_t, rub = g.graded("rubble", uv_rub)
    rub_h = g.image(SRC["rubble"], "disp", uv_rub, data=True)
    # authored relief: broad trowel lumps (about 0.7 m) and finer drag marks
    lumps = g.world_noise(1.4, 4.0); drag = g.world_noise(5.5, 3.0)
    # rubble shows where the weight, broken by the stones' own height, crosses a threshold
    hb = g.math("ADD", (w, "Red"), None); hb.inputs[1].default_value = 0
    edge = g.math("MULTIPLY", (rub_h, "Color"), 0.45)
    s = g.math("ADD", (w, "Red"), (edge, 0)); s2 = g.math("SUBTRACT", (s, 0), 0.55)
    lumpy = g.math("MULTIPLY", (lumps, "Fac"), 0.35); s3 = g.math("ADD", (s2, 0), (lumpy, 0)); s4 = g.math("SUBTRACT", (s3, 0), 0.17)
    rubble_mask = g.math("MULTIPLY", (s4, 0), 6.0, clamp=True)
    base = g.mix((rubble_mask, 0), (lime, 0), (rub, 0))
    # dirt and ochre splash at the base
    streak = g.world_noise(3.0, 2.0)
    dirt = g.math("MULTIPLY", (w, "Green"), 0.55); dirt2 = g.math("MULTIPLY", (dirt, 0), (streak, "Fac"))
    splash = g.mix((dirt2, 0), (base, "Result"), (0.62, 0.5, 0.36, 1), blend="MULTIPLY")
    col = macro(g, (splash, "Result"), 0.05)
    g.link(col, 0, g.bsdf, "Base Color")
    rough = g.mix((rubble_mask, 0), (0.9, 0.9, 0.9, 1), (0.84, 0.84, 0.84, 1))
    g.link(rough, "Result", g.bsdf, "Roughness")
    # bump: lumps + drag + stucco micro + rubble relief where it shows
    lime_n = g.image(SRC["lime"], "nor_gl", uv_lime, data=True)
    nm = g.normal_map(lime_n, 0.8)
    b1 = g.node("ShaderNodeBump", in_Strength=0.55, in_Distance=0.05); g.link(lumps, "Fac", b1, "Height"); g.link(nm, 0, b1, "Normal")
    b2 = g.node("ShaderNodeBump", in_Strength=0.18, in_Distance=0.01); g.link(drag, "Fac", b2, "Height"); g.link(b1, 0, b2, "Normal")
    rh = g.math("MULTIPLY", (rub_h, "Color"), (rubble_mask, 0))
    b3 = g.node("ShaderNodeBump", in_Strength=0.9, in_Distance=0.05); g.link(rh, 0, b3, "Height"); g.link(b2, 0, b3, "Normal")
    g.link(b3, 0, g.bsdf, "Normal")

def simple_scan(mat, key, scale, rough=0.85, normal=0.8, rot=0.0, macro_amt=0.05):
    g = G(mat); uv = g.uv(scale, rot)
    t, col = g.graded(key, uv)
    c = macro(g, (col, 0), macro_amt)
    g.link(c, 0, g.bsdf, "Base Color")
    r = g.image(SRC[key], "rough", uv, data=True)
    rr = g.math("MULTIPLY", (r, "Color"), 0.25); rr2 = g.math("ADD", (rr, 0), rough * 0.8)
    g.link(rr2, 0, g.bsdf, "Roughness")
    n = g.image(SRC[key], "nor_gl", uv, data=True); nm = g.normal_map(n, normal); g.link(nm, 0, g.bsdf, "Normal")
    return g

def _gain_tint(self, key, bw):
    """A grey value as the anchor's colour at that brightness (inside ground() only)."""
    a = [lin(c) for c in ANCHOR[key]]; lum = 0.2126 * a[0] + 0.7152 * a[1] + 0.0722 * a[2]
    v = self.node("ShaderNodeVectorMath", operation="SCALE"); v.inputs[0].default_value = [c / max(lum, 1e-4) for c in a]
    self.link(bw, "Val", v, "Scale"); return v
G.gain_tint = _gain_tint

def ground(mat):
    """The walked ground, blended by the generator's weights (R track, G verge, B wheel paths; rock
    set in the ground has R = G = 0 and B is the dust lying on it) and by the scans' own heights.

    No scan is ever seen alone or on one grid: each layer is two samples at different scales,
    rotations and offsets mixed by a world noise, all relief comes from the blended heights (so a
    rotated sample still lights correctly), and value and warmth drift at 3, 14 and 40 m.
    """
    ANCHOR.setdefault("slab", (188, 169, 142)); SRC.setdefault("slab", "rock_boulder_dry")
    ANCHOR.setdefault("earth", (160, 138, 112)); SRC.setdefault("earth", "baseball_playground")
    ANCHOR.setdefault("verge2", (150, 132, 110)); SRC.setdefault("verge2", "rocks_ground_06")
    ANCHOR.setdefault("gravel", (174, 152, 128)); SRC.setdefault("gravel", "rocky_trail")
    ANCHOR.setdefault("lane", (192, 162, 132)); SRC.setdefault("lane", "baseball_playground")
    g = G(mat); w = g.attr()
    def weight(ch):
        """The OBJ importer reads vertex colours as sRGB and hands them over linear: undo that, so
        the weights are the generator's own numbers (and 1 - R - G is 0 on plain dirt)."""
        p = g.math("POWER", (w, ch), 1 / 2.4); m = g.math("MULTIPLY", (p, 0), 1.055); return (g.math("SUBTRACT", (m, 0), 0.055, clamp=True), 0)
    R, Gn, B = weight("Red"), weight("Green"), weight("Blue")
    def sm(x, lo, hi):
        a = g.math("SUBTRACT", x, lo); return (g.math("MULTIPLY", (a, 0), 1.0 / (hi - lo), clamp=True), 0)
    def nz(scale, detail=2.0, seed=0.0):
        tc = g.node("ShaderNodeTexCoord"); mp = g.node("ShaderNodeMapping"); mp.inputs["Location"].default_value = (seed * 37.1, seed * 11.3, seed * 5.7)
        n = g.node("ShaderNodeTexNoise", in_Scale=scale, in_Detail=detail)
        g.link(tc, "Object", mp, "Vector"); g.link(mp, 0, n, "Vector"); return (n, "Fac")
    def fmix(f, a, b):
        d = g.math("SUBTRACT", b, a); m = g.math("MULTIPLY", (d, 0), f); return (g.math("ADD", a, (m, 0)), 0)
    def add(*xs):
        r = xs[0]
        for x in xs[1:]: r = (g.math("ADD", r, x), 0)
        return r
    def mul(a, b): return (g.math("MULTIPLY", a, b), 0)
    def layer(key, scale, depth, k, desat=0.0):
        """Colour and height (metres) of one scan, two samples mixed in 5-10 m patches."""
        uv1 = g.uv(scale, 0.35 * k, (0.13 * k, 0.29 * k)); uv2 = g.uv(scale * 1.37, 2.2 + 0.5 * k, (0.37, 0.61 + 0.2 * k))
        m = sm(nz(0.13 + 0.02 * k, 3.0, k + 1.0), 0.42, 0.58)
        _, c1 = g.graded(key, uv1); _, c2 = g.graded(key, uv2)
        col = g.mix(m, (c1, 0), (c2, 0))
        if desat:
            bw = g.node("ShaderNodeRGBToBW"); g.link(col, "Result", bw, "Color"); gk = g.gain_tint(key, bw)
            col = g.mix(desat, (col, "Result"), (gk, 0))
        h1 = g.image(SRC[key], "disp", uv1, data=True); h2 = g.image(SRC[key], "disp", uv2, data=True)
        h = fmix(m, (h1, "Color"), (h2, "Color"))
        return (col, "Result"), h, mul((g.math("SUBTRACT", h, 0.5), 0), depth)
    dust, dust_h, dust_m = layer("lane", 3.2, 0.02, 0)
    agg, agg_h, agg_m = layer("gravel", 2.6, 0.04, 1, desat=0.35)
    verge, verge_h, verge_m = layer("verge2", 3.0, 0.05, 2)
    scree, scree_h, scree_m = layer("earth", 4.1, 0.015, 3)
    slab, slab_h, slab_m = layer("slab", 2.2, 0.06, 4)

    # the lane: packed dust, stones showing on the crown and the track's edges, paler wheel paths
    crown = mul(R, (g.math("SUBTRACT", 1.0, mul(B, 0.85)), 0))
    stony = sm(add(mul(crown, 0.3), nz(0.55, 3.0, 5.0), mul(agg_h, 0.25)), 0.8, 0.95)
    # grit through the dust everywhere, loose stones where the mask opens
    grit = (g.math("MAXIMUM", stony, 0.42), 0)
    road = g.mix(grit, dust, agg); road_m = fmix(grit, dust_m, agg_m)
    paths = mul(B, 0.55)
    road = g.mix(paths, (road, "Result"), (lin(206), lin(186), lin(158), 1))
    # the verges: stony dry ground in two kinds, coming in over the lane's edge by height
    cam = g.node("ShaderNodeCameraData"); dist = (cam, "View Distance")
    vkind = sm(add(nz(0.22, 3.0, 6.0), mul((g.math("SUBTRACT", nz(0.045, 2.0, 14.0), 0.5), 0), 0.9), mul((g.math("SUBTRACT", 0.5, verge_h), 0), 0.5)), 0.52, 0.66)
    # from far off the stony patches thin out to plain earth: their stones are too small to carry there
    vkind = (g.math("SUBTRACT", 1.0, mul((g.math("SUBTRACT", 1.0, vkind), 0), (g.math("SUBTRACT", 1.0, mul(sm(dist, 40.0, 100.0), 0.85)), 0))), 0)
    vcol = g.mix(vkind, verge, scree); v_m = fmix(vkind, verge_m, scree_m); v_h = fmix(vkind, verge_h, scree_h)
    vmask = sm(add(Gn, mul((g.math("SUBTRACT", nz(0.9, 4.0, 7.0), 0.5), 0), 1.3)), 0.22, 0.82)
    base = g.mix(vmask, (road, "Result"), (vcol, "Result")); base_m = fmix(vmask, road_m, v_m)
    # no kerb: where lane and verge meet, dust and dry litter lie in drifts across the join
    band = mul(mul(Gn, (g.math("SUBTRACT", 1.0, Gn), 0)), 4.0)
    litter = mul(mul(band, sm(nz(1.7, 4.0, 15.0), 0.42, 0.62)), 0.45)
    base = g.mix(litter, (base, "Result"), (lin(186), lin(164), lin(122), 1))
    drift2 = mul(mul(band, sm(nz(0.6, 3.0, 16.0), 0.4, 0.6)), 0.6)
    base = g.mix(drift2, (base, "Result"), dust)
    # rock set in the ground, the dust drifted over its low parts and its rim
    rock = (g.math("SUBTRACT", (g.math("SUBTRACT", 1.0, R), 0), Gn, clamp=True), 0)
    rmask = sm(add(rock, mul((g.math("SUBTRACT", nz(4.0, 4.0, 8.0), 0.5), 0), 0.7)), 0.38, 0.62)
    drift = sm(add(B, mul((g.math("SUBTRACT", nz(3.0, 4.0, 9.0), 0.5), 0), 0.9), mul((g.math("SUBTRACT", 0.5, slab_h), 0), 0.9)), 0.46, 0.68)
    # standing faces are bare and weathered darker; flat tops are scuffed and sun-bleached
    geo = g.node("ShaderNodeNewGeometry"); gs = g.node("ShaderNodeSeparateXYZ"); g.link(geo, "Normal", gs, "Vector")
    lit = (g.math("ADD", mul(sm((gs, "Z"), 0.45, 0.95), 0.3), 0.7), 0)
    slab_d = g.node("ShaderNodeVectorMath", operation="SCALE"); g.link(slab[0], slab[1], slab_d, 0); g.link(lit[0], lit[1], slab_d, "Scale")
    rcol = g.mix(drift, (slab_d, 0), dust); r_m = fmix(drift, slab_m, dust_m)
    # fine grit over all the dirt: the same gravel heights at a third of the size
    fine_h = g.image(SRC["gravel"], "disp", g.uv(0.9, 1.1, (0.21, 0.47)), data=True)
    base_m = add(base_m, mul((g.math("SUBTRACT", (fine_h, "Color"), 0.5), 0), 0.014))
    col = g.mix(rmask, (base, "Result"), (rcol, "Result")); h_m = fmix(rmask, base_m, r_m)
    # a dark seam of damp dirt where the stone meets the ground
    seam = mul(mul(rmask, (g.math("SUBTRACT", 1.0, rmask), 0)), 1.0)
    col = g.mix(seam, (col, "Result"), (lin(120), lin(100), lin(80), 1))
    # value and warmth drift at three scales
    v1 = g.math("SUBTRACT", nz(0.3, 2.0, 10.0), 0.5); v2 = g.math("SUBTRACT", nz(0.07, 1.0, 11.0), 0.5); v3 = g.math("SUBTRACT", nz(0.025, 1.0, 12.0), 0.5)
    v0 = g.math("SUBTRACT", nz(1.1, 3.0, 13.0), 0.5)
    val = add(1.0, mul((v0, 0), 0.14), mul((v1, 0), 0.26), mul((v2, 0), 0.2))
    sc = g.node("ShaderNodeVectorMath", operation="SCALE"); g.link(col, "Result", sc, 0); g.link(val[0], val[1], sc, "Scale")
    warm = g.mix(sm((v3, 0), -0.12, 0.12), (1.05, 1.0, 0.93, 1), (0.96, 1.0, 1.06, 1))
    out = g.mix(1.0, (sc, 0), (warm, "Result"), blend="MULTIPLY")
    g.link(out, "Result", g.bsdf, "Base Color")
    rough = fmix(rmask, 0.94, 0.84); g.link(rough[0], rough[1], g.bsdf, "Roughness")
    g.bsdf.inputs["Specular IOR Level"].default_value = 0.25
    # relief in metres; it fades with distance where it would only alias
    near = g.math("SUBTRACT", 1.0, sm(dist, 18.0, 60.0))
    b = g.node("ShaderNodeBump", in_Distance=1.0); g.link(h_m[0], h_m[1], b, "Height"); g.link(near, 0, b, "Strength")
    g.link(b, 0, g.bsdf, "Normal")

def flat(mat, rgb, rough=0.85):
    g = G(mat); g.bsdf.inputs["Base Color"].default_value = (*[lin(c) for c in rgb], 1); g.bsdf.inputs["Roughness"].default_value = rough
    return g

def pottery(mat):
    """Low-fired coarse ware, long in use: mottled red-buff body, pale bloom in patches, faint
    throwing ridges, and dust and splash up from the foot (weight G)."""
    g = G(mat); w = g.attr(); tc = g.node("ShaderNodeTexCoord")
    mott = g.world_noise(4.5, 6.0); blot = g.world_noise(2.2, 3.0); fine = g.world_noise(60.0, 3.0)
    m1 = g.math("SUBTRACT", (mott, "Fac"), 0.36); m2 = g.math("MULTIPLY", (m1, 0), 3.4, clamp=True)
    body = g.mix((m2, 0), (lin(104), lin(72), lin(54), 1), (lin(170), lin(124), lin(96), 1))
    bm = g.math("SUBTRACT", (blot, "Fac"), 0.5); bm2 = g.math("MULTIPLY", (bm, 0), 5.0, clamp=True); bm3 = g.math("MULTIPLY", (bm2, 0), 0.7)
    bloom = g.mix((bm3, 0), (body, "Result"), (lin(192), lin(170), lin(146), 1))
    dn = g.math("MULTIPLY", (mott, "Fac"), 0.8); d1 = g.math("ADD", (w, "Green"), (dn, 0)); d2 = g.math("SUBTRACT", (d1, 0), 0.5); d3 = g.math("MULTIPLY", (d2, 0), 2.2, clamp=True); d4 = g.math("MULTIPLY", (d3, 0), 0.85)
    col = g.mix((d4, 0), (bloom, "Result"), (lin(180), lin(160), lin(136), 1))
    # a film of the lane's dust over everything, thicker in drifts
    film = g.world_noise(1.6, 5.0); f1 = g.math("SUBTRACT", (film, "Fac"), 0.3); f2 = g.math("MULTIPLY", (f1, 0), 1.6, clamp=True); f3 = g.math("MULTIPLY", (f2, 0), 0.45)
    col = g.mix((f3, 0), (col, "Result"), (lin(176), lin(156), lin(134), 1))
    g.link(col, "Result", g.bsdf, "Base Color")
    r = g.math("MULTIPLY", (fine, "Fac"), 0.2); r2 = g.math("ADD", (r, 0), 0.7); g.link(r2, 0, g.bsdf, "Roughness")
    g.bsdf.inputs["Specular IOR Level"].default_value = 0.3
    ridge = g.node("ShaderNodeTexWave", wave_type="BANDS", bands_direction="Z", in_Scale=14.0, in_Distortion=0.6); ridge.inputs["Detail"].default_value = 1.0
    g.link(tc, "Object", ridge, "Vector")
    b1 = g.node("ShaderNodeBump", in_Strength=0.25, in_Distance=0.004); g.link(ridge, "Fac", b1, "Height")
    pit = g.math("ADD", (fine, "Fac"), (mott, "Fac"))
    b2 = g.node("ShaderNodeBump", in_Strength=0.5, in_Distance=0.004); g.link(pit, 0, b2, "Height"); g.link(b1, 0, b2, "Normal")
    g.link(b2, 0, g.bsdf, "Normal")

def basket(mat):
    """Coiled basketry: the coils are modelled; the stitches that bind them run slanting round the
    lathe UVs (u round the body, v up it), straw where they catch the light, darker between."""
    g = G(mat); tc = g.node("ShaderNodeTexCoord"); sep = g.node("ShaderNodeSeparateXYZ"); g.link(tc, "UV", sep, "Vector")
    u = g.math("MULTIPLY", (sep, "X"), 120.0); v = g.math("MULTIPLY", (sep, "Y"), 150.0)
    ph = g.math("ADD", (u, 0), (v, 0)); st = g.math("SINE", (ph, 0)); st2 = g.math("MULTIPLY", (st, 0), 0.5); st3 = g.math("ADD", (st2, 0), 0.5)
    nz = g.world_noise(9.0, 3.0); age = g.world_noise(2.5, 2.0)
    straw = g.mix((age, "Fac"), (lin(200), lin(170), lin(120), 1), (lin(166), lin(134), lin(90), 1))
    c = g.mix((st3, 0), (lin(124), lin(96), lin(62), 1), (straw, "Result"))
    k = g.math("MULTIPLY", (nz, "Fac"), 0.3); c2 = g.mix((k, 0), (c, "Result"), (lin(132), lin(104), lin(70), 1))
    g.link(c2, "Result", g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.82
    b = g.node("ShaderNodeBump", in_Strength=0.9, in_Distance=0.003); g.link(st3, 0, b, "Height"); g.link(b, 0, g.bsdf, "Normal")

def linen(mat):
    """Sun-bleached plain-weave cloth in a single sheet: the weave from a scan at true size, faint
    stains and seams of dust, and light coming through it (a third of the surface is translucent)."""
    ANCHOR.setdefault("awning", (216, 204, 180)); SRC.setdefault("awning", "rough_linen")
    g = G(mat); uv = g.uv(0.7, 0.2)
    _, col = g.graded("awning", uv)
    stain = g.world_noise(1.3, 4.0); s1 = g.math("SUBTRACT", (stain, "Fac"), 0.45); s2 = g.math("MULTIPLY", (s1, 0), 2.0, clamp=True); s3 = g.math("MULTIPLY", (s2, 0), 0.22)
    c = g.mix((s3, 0), (col, 0), (lin(170), lin(150), lin(120), 1))
    g.link(c, "Result", g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.9
    g.bsdf.inputs["Specular IOR Level"].default_value = 0.15
    h = g.image(SRC["awning"], "disp", uv, data=True)
    b = g.node("ShaderNodeBump", in_Strength=0.6, in_Distance=0.004); g.link(h, "Color", b, "Height"); g.link(b, 0, g.bsdf, "Normal")
    tr = g.node("ShaderNodeBsdfTranslucent"); g.link(c, "Result", tr, "Color"); g.link(b, 0, tr, "Normal")
    mixs = g.node("ShaderNodeMixShader"); mixs.inputs[0].default_value = 0.38
    g.link(g.bsdf, 0, mixs, 1); g.link(tr, 0, mixs, 2); g.link(mixs, 0, g.out, 0)

def grass(mat):
    """Dry summer grass: straw to pale olive, varied per tuft, thin blades let light through."""
    g = G(mat); oi = g.node("ShaderNodeObjectInfo"); nz = g.world_noise(2.2, 2.0)
    v = g.math("ADD", (nz, "Fac"), None); v.inputs[1].default_value = 0
    c = g.mix((v, 0), (lin(196), lin(172), lin(118), 1), (lin(150), lin(146), lin(96), 1))
    g.link(c, "Result", g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.8
    try:
        g.bsdf.inputs["Subsurface Weight"].default_value = 0.0
        g.bsdf.inputs["Transmission Weight"].default_value = 0.0
    except KeyError: pass

def leaf(mat):
    """Olive crown masses read as leaf clusters: voronoi cells (8-12 cm) as relief and as per-cluster
    colour, silver-green with paler undersides, darker in the cavities."""
    g = G(mat); tc = g.node("ShaderNodeTexCoord")
    vor = g.node("ShaderNodeTexVoronoi", in_Scale=11.0); g.link(tc, "Object", vor, "Vector")
    vor2 = g.node("ShaderNodeTexVoronoi", in_Scale=34.0); g.link(tc, "Object", vor2, "Vector")
    clump = g.world_noise(2.0, 3.0)
    c0 = g.mix((clump, "Fac"), (lin(64), lin(72), lin(44), 1), (lin(118), lin(122), lin(88), 1))
    pick = g.node("ShaderNodeSeparateColor"); g.link(vor, "Color", pick, "Color")
    c1 = g.mix((pick, "Red"), (c0, "Result"), (lin(150), lin(152), lin(124), 1)); 
    k = g.math("MULTIPLY", (pick, "Red"), 0.45); g.link(k, 0, c1, 0)
    cav = g.math("MULTIPLY", (vor, "Distance"), 2.2, clamp=True)
    c2 = g.mix((cav, 0), (lin(28), lin(32), lin(20), 1), (c1, "Result"))
    g.link(c2, "Result", g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.6
    h = g.math("ADD", (vor, "Distance"), (vor2, "Distance"))
    b = g.node("ShaderNodeBump", in_Strength=1.0, in_Distance=0.06); g.link(h, 0, b, "Height")
    g.link(b, 0, g.bsdf, "Normal")

def land(mat):
    """The hills beyond the map: dry ground, with scrub and darker maquis by slope and noise at 10-200 m."""
    g = G(mat); uv = g.uv(25.0)
    _, dry = g.graded("hill", uv)
    geo = g.node("ShaderNodeNewGeometry"); sep = g.node("ShaderNodeSeparateXYZ"); g.link(geo, "Normal", sep, "Vector")
    slope = g.math("SUBTRACT", 1.0, (sep, "Z"))
    scrub = g.world_noise(0.012, 6.0); fine = g.world_noise(0.09, 4.0)
    m1 = g.math("SUBTRACT", (scrub, "Fac"), 0.48); m2 = g.math("ADD", (m1, 0), (slope, 0))
    m3 = g.math("ADD", (m2, 0), (fine, "Fac")); m4 = g.math("SUBTRACT", (m3, 0), 0.62); mask = g.math("MULTIPLY", (m4, 0), 3.0, clamp=True)
    c = g.mix((mask, 0), (dry, 0), (lin(96), lin(98), lin(70), 1))
    rock = g.math("SUBTRACT", (slope, 0), 0.35); rock2 = g.math("MULTIPLY", (rock, 0), 4.0, clamp=True)
    c2 = g.mix((rock2, 0), (c, "Result"), (lin(170), lin(158), lin(138), 1))
    col = macro(g, (c2, "Result"), 0.1)
    g.link(col, 0, g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.95
    b = g.node("ShaderNodeBump", in_Strength=0.5, in_Distance=1.5); g.link(fine, "Fac", b, "Height"); g.link(b, 0, g.bsdf, "Normal")

def sea(mat):
    g = G(mat); g.bsdf.inputs["Base Color"].default_value = (0.02, 0.07, 0.11, 1)
    g.bsdf.inputs["Roughness"].default_value = 0.12
    nz = g.world_noise(0.25, 6.0); b = g.node("ShaderNodeBump", in_Strength=0.25, in_Distance=0.3)
    g.link(nz, "Fac", b, "Height"); g.link(b, 0, g.bsdf, "Normal")

def aerial(mat, length=2000.0, amount=0.9):
    """Aerial perspective in the shader: blend toward the far air with view distance (clear near)."""
    nt = mat.node_tree; out = nt.nodes["Material Output"]; src = out.inputs["Surface"].links[0].from_socket
    cam = nt.nodes.new("ShaderNodeCameraData")
    d = nt.nodes.new("ShaderNodeMath"); d.operation = "DIVIDE"; nt.links.new(cam.outputs["View Distance"], d.inputs[0]); d.inputs[1].default_value = -length
    e = nt.nodes.new("ShaderNodeMath"); e.operation = "EXPONENT"; nt.links.new(d.outputs[0], e.inputs[0])
    f = nt.nodes.new("ShaderNodeMath"); f.operation = "SUBTRACT"; f.inputs[0].default_value = 1.0; nt.links.new(e.outputs[0], f.inputs[1])
    k = nt.nodes.new("ShaderNodeMath"); k.operation = "MULTIPLY"; k.use_clamp = True; nt.links.new(f.outputs[0], k.inputs[0]); k.inputs[1].default_value = amount
    em = nt.nodes.new("ShaderNodeEmission"); em.inputs["Color"].default_value = (*HAZE, 1); em.inputs["Strength"].default_value = AIR_STRENGTH
    mix = nt.nodes.new("ShaderNodeMixShader"); nt.links.new(k.outputs[0], mix.inputs[0]); nt.links.new(src, mix.inputs[1]); nt.links.new(em.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs["Surface"])
AIR_STRENGTH = 1.2

def apply(objs, far, paint=0.0):
    mats = {}
    def get(name, fn):
        if name not in mats:
            m = bpy.data.materials.new("look_" + name); m.use_nodes = True; fn(m); aerial(m); mats[name] = m
        return mats[name]
    table = {
        "wall": lambda m: wall(m),
        "roof": lambda m: simple_scan(m, "roof", 4.0, 0.92, 0.6),
        "timber": lambda m: simple_scan(m, "timber", 1.5, 0.78, 1.0, rot=1.5708),
        "door": lambda m: simple_scan(m, "door", 1.6, 0.8, 1.0, rot=1.5708),
        "stone": lambda m: simple_scan(m, "stone", 1.2, 0.82, 1.0),
        "ground": lambda m: ground(m),
        "interior": lambda m: flat(m, (14, 11, 9), 0.95),
        "pottery": lambda m: pottery(m),
        "basket": lambda m: basket(m),
        "linen": lambda m: linen(m),
        "bark": lambda m: simple_scan(m, "bark", 0.9, 0.9, 1.2, rot=1.5708),
        "leaf": lambda m: leaf(m),
        "grass": lambda m: grass(m),
        "reed": lambda m: flat(m, (170, 150, 104), 0.85),
        "ashlar": lambda m: simple_scan(m, "ashlar", 2.0, 0.85, 0.8),
        "land": lambda m: land(m),
        "sea": lambda m: sea(m),
    }
    for o in objs:
        key = o.name.split(".")[0]
        if key not in table: print("no look material for", key); continue
        o.data.materials.clear(); o.data.materials.append(get(key, table[key]))
