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
    "linen": "hessian_380", "door": "weathered_plank_siding", "ashlar": "medieval_blocks_05", "cliff": "rock_face_03",
    "bark": "wood_trunk_wall", "hill": "dry_ground_01",
}
ANCHOR["bark"] = (96, 86, 74); ANCHOR["hill"] = (170, 150, 118); ANCHOR["cliff"] = (188, 174, 154); ANCHOR["ashlar"] = (186, 170, 146)
# Aerial perspective (docs/LIGHTING.md). HAZE is the far air's colour in display-linear light: the sky's
# horizon colour a shade deeper, which is what the concept's far ridge measures. Clear for the first
# HAZE_CLEAR metres, then surface * T + HAZE * (1 - T) with T = exp(-(d - clear) / HAZE_LENGTH).
HAZE = (0.447, 0.502, 0.665)   # sRGB (177, 186, 211)
HAZE_LENGTH = 4200.0; HAZE_LENGTH_SEA = 9000.0; HAZE_LENGTH_LAND = 20000.0; HAZE_CLEAR = 30.0   # the island is 20 km long: its far capes must still show
ANCHOR["door"] = (92, 78, 66)

WET = 0.4      # the ground's wetness, 0 dust-dry to 1 just rained on; render.py sets it from the weather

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

# Private surfaces: when the owner's Fab library is on this machine ($TEKTON_FAB) these replace the CC0
# scans above. Files stay in private/; without them the CC0 family renders unchanged.
FAB = os.environ.get("TEKTON_FAB")
FAB_SRC = {"lime": "cob_wall", "dust": "dry_soil_ground", "awning": "fabric_clothes_cotton_plain_weave_white", "ashlar": "roman_limestone_wall"}
FAB_FILE = {"diff": "base.jpg", "nor_gl": "normal.jpg", "rough": "rough.jpg", "disp": "ao.jpg"}   # no height map in the packs: occlusion stands in
# how far a scan's variation round its mean is stretched (the cob wall is lit nearly white, so its stains come out faint)
CONTRAST = {}
if FAB:
    for _k, _a in FAB_SRC.items():
        if os.path.isdir(os.path.join(FAB, _a)): SRC[_k] = "fab:" + _a
    if SRC["lime"].startswith("fab:"): CONTRAST["lime"] = 2.6

def tex_path(asset, kind):
    if asset.startswith("fab:"): return os.path.join(FAB, asset[4:], FAB_FILE[kind])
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
        self.link(vec, 0, t, "Vector")
        if kind == "nor_gl" and asset.startswith("fab:"):      # these packs carry DirectX normals: green points the other way
            sp = self.node("ShaderNodeSeparateColor"); self.link(t, "Color", sp, "Color"); inv = self.math("SUBTRACT", 1.0, (sp, "Green"))
            cb = self.node("ShaderNodeCombineColor"); self.link(sp, "Red", cb, "Red"); self.link(inv, 0, cb, "Green"); self.link(sp, "Blue", cb, "Blue")
            return cb
        return t
    def graded(self, key, vec):
        """The scan's colour times its anchor gain."""
        t = self.image(SRC[key], "diff", vec)
        g = gain(key); mul = self.node("ShaderNodeVectorMath", operation="MULTIPLY")
        mul.inputs[1].default_value = g
        self.link(t, "Color", mul, 0)
        k = CONTRAST.get(key)
        if k:      # anchor + k * (colour - anchor), kept above black
            an = tuple(lin(v) for v in ANCHOR[key])
            sc = self.node("ShaderNodeVectorMath", operation="SCALE"); sc.inputs["Scale"].default_value = k; self.link(mul, 0, sc, 0)
            ad = self.node("ShaderNodeVectorMath", operation="ADD"); ad.inputs[1].default_value = tuple(a * (1 - k) for a in an); self.link(sc, 0, ad, 0)
            mx = self.node("ShaderNodeVectorMath", operation="MAXIMUM"); mx.inputs[1].default_value = tuple(0.18 * a for a in an); self.link(ad, 0, mx, 0)
            return t, mx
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
def _key(key, src, anchor):
    SRC.setdefault(key, src); ANCHOR.setdefault(key, anchor)

def _obj_noise(g, scale, detail=2.0, stretch=(1, 1, 1), rough=0.5):
    """World noise with its own axis scaling (Blender axes: z is up)."""
    tc = g.node("ShaderNodeTexCoord"); mp = g.node("ShaderNodeMapping"); mp.inputs["Scale"].default_value = stretch
    g.link(tc, "Object", mp, "Vector")
    nz = g.node("ShaderNodeTexNoise", in_Scale=scale, in_Detail=detail, in_Roughness=rough); g.link(mp, 0, nz, "Vector")
    return nz

def _ramp(g, src, lo, hi):
    """Clamped (x - lo) / (hi - lo)."""
    m = g.node("ShaderNodeMapRange", clamp=True); m.inputs["From Min"].default_value = lo; m.inputs["From Max"].default_value = hi
    g.link(src[0], src[1], m, "Value"); return m

def wall(mat):
    """Lime render over rubble. The generator carries the form (render standing proud, real stones on
    a mortar bed); here each of the three surfaces gets its own colour and relief, chosen by the vertex
    weight R (0 lime, 0.5 mortar, 1 stone). G is the ground stain, B the house tone or the stone tint."""
    _key("masonry", "rock_boulder_dry", (98, 91, 84))   # the island is volcanic: dark weathered basalt, grey-brown to charcoal
    g = G(mat); w = _weights(g)
    stone_m = g.math("GREATER_THAN", (w, "Red"), 0.75); bed_m = g.math("GREATER_THAN", (w, "Red"), 0.25)
    uv_lime = g.uv(3.0); uv_fine = g.uv(1.1, 0.6, (0.37, 0.11)); uv_st = g.uv(0.9)

    # ---- lime: the scan at two sizes so neither tiles, then age, blotches and rain streaks
    _, lime_a = g.graded("lime", uv_lime); _, lime_b = g.graded("lime", uv_fine)
    big = g.world_noise(0.45, 3.0); mid = g.world_noise(1.2, 6.0)
    lime = g.mix((big, "Fac"), (lime_a, 0), (lime_b, 0))
    aged = g.math("MULTIPLY", (w, "Blue"), 1.0)
    lime = g.mix((aged, 0), (lime, "Result"), (0.84, 0.8, 0.73, 1), blend="MULTIPLY")   # house to house, about 12% in value
    # wattle and daub (B = 1): earth, straw and dung, never white
    daub = g.math("MULTIPLY", g_out(g.math("GREATER_THAN", (w, "Blue"), 0.97)), 0.78)
    lime = g.mix((daub, 0), (lime, "Result"), (lin(160), lin(128), lin(90), 1))
    blotch = _ramp(g, (mid, "Fac"), 0.38, 0.8); blotch2 = g.math("MULTIPLY", (blotch, 0), 0.3)
    lime = g.mix((blotch2, 0), (lime, "Result"), (0.80, 0.76, 0.70, 1), blend="MULTIPLY")
    streak = _obj_noise(g, 5.0, 3.0, (1, 1, 0.07)); st = _ramp(g, (streak, "Fac"), 0.5, 0.8); st2 = g.math("MULTIPLY", (st, 0), 0.4)
    lime = g.mix((st2, 0), (lime, "Result"), (0.78, 0.72, 0.64, 1), blend="MULTIPLY")
    # dust held in the hollows between trowel pats
    hollow = g.node("ShaderNodeTexVoronoi", feature="SMOOTH_F1", in_Scale=7.5); hollow.inputs["Smoothness"].default_value = 0.6
    tc0 = g.node("ShaderNodeTexCoord"); g.link(tc0, "Object", hollow, "Vector")
    hl = _ramp(g, (hollow, "Distance"), 0.35, 0.75); hl2 = g.math("MULTIPLY", (hl, 0), 0.2)
    lime = g.mix((hl2, 0), (lime, "Result"), (0.80, 0.73, 0.63, 1), blend="MULTIPLY")
    # fresher, chalkier patches where the wash has held
    chalk = _ramp(g, (big, "Fac"), 0.55, 0.8); chalk2 = g.math("MULTIPLY", (chalk, 0), 0.25)
    lime = g.mix((chalk2, 0), (lime, "Result"), (lin(226), lin(217), lin(202), 1))

    # over its whole height the wall is blotched from cream to ochre: old washes, damp, earth blown at it
    och_n = g.world_noise(0.7, 6.0, ); ob = _ramp(g, (och_n, "Fac"), 0.4, 0.75); ob2 = g.math("MULTIPLY", (ob, 0), 0.3)
    lime = g.mix((ob2, 0), (lime, "Result"), (lin(210), lin(184), lin(146), 1))
    # rust-coloured earth staining: runs below the top and around scars
    rust_n = _obj_noise(g, 2.2, 5.0, (1, 1, 0.22), 0.65); ru = _ramp(g, (rust_n, "Fac"), 0.62, 0.8); ru2 = g.math("MULTIPLY", (ru, 0), 0.22)
    lime = g.mix((ru2, 0), (lime, "Result"), (lin(170), lin(118), lin(78), 1))
    # flaking at a smaller size: chips of the wash gone, paler chalk beneath
    fl_n = g.world_noise(6.5, 5.0); flake = _ramp(g, (fl_n, "Fac"), 0.6, 0.62)
    lime = g.mix((g.math("MULTIPLY", (flake, 0), 0.5), 0), (lime, "Result"), (lin(222), lin(210), lin(190), 1))
    # scars: knocks and pits down to the dark undercoat
    sc_n = g.world_noise(17.0, 4.0); scar = _ramp(g, (sc_n, "Fac"), 0.68, 0.7)
    lime = g.mix((g.math("MULTIPLY", (scar, 0), 0.55), 0), (lime, "Result"), (0.6, 0.52, 0.42, 1), blend="MULTIPLY")
    # the last thin skim has come away in places, showing a browner undercoat with a crisp little edge
    sk_n = g.world_noise(0.9, 5.0); skim = _ramp(g, (sk_n, "Fac"), 0.56, 0.585)
    under = g.mix((skim, 0), (lime, "Result"), (0.86, 0.79, 0.68, 1), blend="MULTIPLY")
    lime = under
    # hairline cracks, only here and there
    tcc = g.node("ShaderNodeTexCoord"); cw = g.world_noise(1.3, 3.0)
    cwv = g.node("ShaderNodeVectorMath", operation="SCALE"); g.link(cw, "Color", cwv, 0); cwv.inputs["Scale"].default_value = 0.5
    cadd = g.node("ShaderNodeVectorMath", operation="ADD"); g.link(tcc, "Object", cadd, 0); g.link(cwv, 0, cadd, 1)
    cr = g.node("ShaderNodeTexVoronoi", feature="DISTANCE_TO_EDGE", in_Scale=1.1); g.link(cadd, 0, cr, "Vector")
    crl = _ramp(g, (cr, "Distance"), 0.004, 0.0); where = _ramp(g, (big, "Fac"), 0.63, 0.7)
    crack = g.math("MULTIPLY", (crl, "Result"), (where, "Result"))
    ck = g.math("MULTIPLY", (crack, 0), 0.4)
    lime = g.mix((ck, 0), (lime, "Result"), (0.45, 0.4, 0.34, 1), blend="MULTIPLY")

    # round every loss the render is thin: discoloured, flaking to its undercoat in a feathered zone
    halo = _ramp(g, (w, "Red"), 0.09, 0.2)
    hd = g.math("MULTIPLY", (halo, "Result"), 0.25)
    lime = g.mix((hd, 0), (lime, "Result"), (0.84, 0.74, 0.6, 1), blend="MULTIPLY")
    hf_n = g.world_noise(11.0, 6.0); hthr = g.math("MULTIPLY", (halo, "Result"), -0.34); hthr2 = g.math("ADD", (hthr, 0), 0.82)
    hflake = g.math("GREATER_THAN", (hf_n, "Fac"), (hthr2, 0)); hfl2 = g.math("MULTIPLY", (hflake, 0), 0.6)
    lime = g.mix((hfl2, 0), (lime, "Result"), (lin(184), lin(164), lin(134), 1))

    # ---- mortar bed: earthy lime mud, pitted
    grit = g.world_noise(23.0, 4.0)
    bed = g.mix((grit, "Fac"), (lin(46), lin(40), lin(34), 1), (lin(86), lin(74), lin(60), 1))   # dark earth packed between the stones

    # ---- stones: one rock scan, each stone with its own value and warmth
    _, rock = g.graded("masonry", uv_st)
    val = g.math("MULTIPLY", (w, "Blue"), 0.75); val2 = g.math("ADD", (val, 0), 0.58)
    rock_v = g.node("ShaderNodeVectorMath", operation="SCALE"); g.link(rock, 0, rock_v, 0); g.link(val2, 0, rock_v, "Scale")
    warm = g.math("FRACT", g_out(g.math("MULTIPLY", (w, "Blue"), 7.31)))
    rock_c = g.mix((warm, 0), (1.08, 1.0, 0.88, 1), (0.94, 0.97, 1.0, 1))
    rock2 = g.mix(1.0, (rock_v, 0), (rock_c, "Result"), blend="MULTIPLY")
    # now and then a red-brown block of cinder among the basalt
    redm = g.math("GREATER_THAN", g_out(g.math("FRACT", g_out(g.math("MULTIPLY", (w, "Blue"), 13.7)))), 0.92)
    rock2 = g.mix((redm, 0), (rock2, "Result"), (1.5, 0.92, 0.7, 1), blend="MULTIPLY")
    # lichen: pale grey-green and ochre crusts over about a quarter of the stone
    li_n = g.world_noise(4.2, 5.0); li_f = g.world_noise(46.0, 3.0)
    li = g.math("MULTIPLY", (_ramp(g, (li_n, "Fac"), 0.55, 0.72), "Result"), (_ramp(g, (li_f, "Fac"), 0.4, 0.75), "Result"))
    _key("lichenrock", "lichen_rock", (150, 148, 122)); _, li_c = g.graded("lichenrock", g.uv(0.7, 0.4, (0.21, 0.63)))
    rock2 = g.mix((g.math("MULTIPLY", (li, 0), 0.6), 0), (rock2, "Result"), (li_c, 0))

    # remains of the render cling to the masonry: thick near the broken edge (R just under 1), thin elsewhere
    near = _ramp(g, (w, "Red"), 0.99, 0.88); rem_n = g.world_noise(9.0, 5.0)
    thr = g.math("MULTIPLY", (near, "Result"), -0.08); thr2 = g.math("ADD", (thr, 0), 0.66)   # every stone's rim counts as near: more than this paints a pale joint round each
    rem = g.math("GREATER_THAN", (rem_n, "Fac"), (thr2, 0)); rem2 = g.math("MULTIPLY", (rem, 0), 0.5)
    rock3 = g.mix((rem2, 0), (rock2, "Result"), (lime, "Result"))
    bed_w = g.mix((g.math("MULTIPLY", (rem, 0), 0.12), 0), (bed, "Result"), (lime, "Result"))
    base = g.mix((bed_m, 0), (lime, "Result"), (bed_w, "Result"))
    base = g.mix((stone_m, 0), (base, "Result"), (rock3, "Result"))

    # ---- ground stain: an ochre wash that climbs the wall unevenly, and darker dust at the very foot
    climb = g.world_noise(1.1, 3.0); cl0 = g.math("MULTIPLY", (climb, "Fac"), 1.3); cl = g.math("ADD", (cl0, 0), 0.35)
    gg = g.math("POWER", (w, "Green"), 1.7); och = g.math("MULTIPLY", (gg, 0), (cl, 0)); och2 = _ramp(g, (och, 0), 0.12, 0.95)
    less = g.math("MULTIPLY", (bed_m, 0), -0.55); less2 = g.math("ADD", (less, 0), 0.8)
    och3 = g.math("MULTIPLY", (och2, 0), (less2, 0))
    stained = g.mix((och3, 0), (base, "Result"), (lin(120), lin(100), lin(76), 1))   # the island's soil is dark
    # the deepest of it in the last metre above the ground
    low = g.math("POWER", (w, "Green"), 5.0); low2 = g.math("MULTIPLY", (low, 0), (cl, 0)); low3 = _ramp(g, (low2, 0), 0.05, 0.6)
    low4 = g.math("MULTIPLY", (low3, 0), (less2, 0)); low5 = g.math("MULTIPLY", (low4, 0), 0.45)
    stained = g.mix((low5, 0), (stained, "Result"), (lin(88), lin(76), lin(60), 1))
    foot = _ramp(g, (w, "Green"), 0.8, 1.0); foot2 = g.math("MULTIPLY", (foot, 0), 0.3)
    stained = g.mix((foot2, 0), (stained, "Result"), (0.74, 0.66, 0.56, 1), blend="MULTIPLY")
    mossy = _apply_moss(g, stained.outputs["Result"], w)
    mnode = g.node("ShaderNodeMix", data_type="RGBA"); mnode.inputs["Factor"].default_value = 0.0; g.l.new(mossy, mnode.inputs["A"])
    col = macro(g, (mnode, "Result"), 0.05)
    g.link(col, 0, g.bsdf, "Base Color")
    rough = g.mix((stone_m, 0), (0.93, 0.93, 0.93, 1), (0.84, 0.84, 0.84, 1))
    g.link(rough, "Result", g.bsdf, "Roughness")
    g.bsdf.inputs["Specular IOR Level"].default_value = 0.2

    # ---- relief: trowelled lumps and drag on the lime, the scan's own grain on the stones
    lime_n = g.image(SRC["lime"], "nor_gl", uv_fine, data=True); nm = g.normal_map(lime_n, 0.9)
    lumps = g.world_noise(1.6, 4.0); drag = _obj_noise(g, 9.0, 3.0, (1, 1, 0.45), 0.6)
    # trowel strokes: overlapping pats the size of a hand, pressed in at their rims
    tc = g.node("ShaderNodeTexCoord"); warp = g.world_noise(3.0, 2.0)
    wv = g.node("ShaderNodeVectorMath", operation="SCALE"); g.link(warp, "Color", wv, 0); wv.inputs["Scale"].default_value = 0.3
    wadd = g.node("ShaderNodeVectorMath", operation="ADD"); g.link(tc, "Object", wadd, 0); g.link(wv, 0, wadd, 1)
    pats = g.node("ShaderNodeTexVoronoi", feature="SMOOTH_F1", in_Scale=5.5); pats.inputs["Smoothness"].default_value = 0.8
    g.link(wadd, 0, pats, "Vector")
    b1 = g.node("ShaderNodeBump", in_Strength=0.5, in_Distance=0.16); g.link(lumps, "Fac", b1, "Height"); g.link(nm, 0, b1, "Normal")
    b1b = g.node("ShaderNodeBump", in_Distance=0.03, invert=True); g.link(pats, "Distance", b1b, "Height"); g.link(b1, 0, b1b, "Normal")
    pvar = _ramp(g, (mid, "Fac"), 0.3, 0.7); pv2 = g.math("MULTIPLY", (pvar, 0), 0.38); pv3 = g.math("ADD", (pv2, 0), 0.07); g.link(pv3, 0, b1b, "Strength")
    b2a = g.node("ShaderNodeBump", in_Strength=0.4, in_Distance=0.015); g.link(drag, "Fac", b2a, "Height"); g.link(b1b, 0, b2a, "Normal")
    relief0 = g.math("SUBTRACT", (skim, "Result"), (crack, 0)); relief1 = g.math("ADD", (relief0, 0), (flake, "Result"))
    sc3 = g.math("MULTIPLY", (scar, "Result"), 3.0); relief2 = g.math("SUBTRACT", (relief1, 0), (sc3, 0))
    hf3 = g.math("MULTIPLY", (hflake, 0), 2.0); relief = g.math("SUBTRACT", (relief2, 0), (hf3, 0))
    b2 = g.node("ShaderNodeBump", in_Strength=1.0, in_Distance=0.004, invert=True); g.link(relief, 0, b2, "Height"); g.link(b2a, 0, b2, "Normal")
    rock_n = g.image(SRC["masonry"], "nor_gl", uv_st, data=True); rnm = g.normal_map(rock_n, 1.4)
    b3 = g.node("ShaderNodeBump", in_Strength=0.5, in_Distance=0.01); g.link(grit, "Fac", b3, "Height"); g.link(rnm, 0, b3, "Normal")
    nmix = g.node("ShaderNodeMix", data_type="VECTOR")   # sockets by index: 0 factor, 4 and 5 the vectors, output 1
    g.link(bed_m, 0, nmix, 0); g.link(b2, 0, nmix, 4); g.link(b3, 0, nmix, 5)
    g.link(nmix, 1, g.bsdf, "Normal")

def g_out(m): return (m, 0)

def _weights(g):
    """The generator's vertex weights as written (the OBJ importer reads vertex colours as sRGB and
    hands them over linear, so they are turned back here)."""
    a = g.node("ShaderNodeAttribute", attribute_name="Color"); gm = g.node("ShaderNodeGamma"); gm.inputs["Gamma"].default_value = 1 / 2.2
    g.link(a, "Color", gm, "Color"); sep = g.node("ShaderNodeSeparateColor"); g.link(gm, "Color", sep, "Color"); return sep

def timber(mat, key="timber_sea", scale=1.5):
    """Weathered structural timber: the scan along the grain, silvered where the sun has had it, dark
    checked end grain where the generator marks it (weight B = 1), dust low down."""
    _key("timber_sea", "wood_trunk_wall", (128, 116, 100))   # sea-worn and salt-silvered, never near-black
    g = G(mat); w = _weights(g); uv = g.uv(scale, 1.5708)
    _, col = g.graded(key, uv)
    silver = g.world_noise(1.7, 3.0); sv = _ramp(g, (silver, "Fac"), 0.35, 0.8); sv2 = g.math("MULTIPLY", (sv, 0), 0.72)
    c = g.mix((sv2, 0), (col, 0), (lin(156), lin(148), lin(134), 1))
    grain = _obj_noise(g, 30.0, 5.0, (1, 1, 1), 0.7)
    end = g.math("GREATER_THAN", (w, "Blue"), 0.9)
    rings = g.world_noise(38.0, 2.0); rg = g.mix((rings, "Fac"), (0.30, 0.27, 0.24, 1), (0.62, 0.56, 0.5, 1))
    endc = g.mix(1.0, (c, "Result"), (rg, "Result"), blend="MULTIPLY")
    c2 = g.mix((end, 0), (c, "Result"), (endc, "Result"))
    checks = _ramp(g, (grain, "Fac"), 0.5, 0.62); ck = g.math("MULTIPLY", (checks, 0), 0.3)
    c2 = g.mix((ck, 0), (c2, "Result"), (0.5, 0.46, 0.42, 1), blend="MULTIPLY")
    dust = g.math("MULTIPLY", (w, "Green"), 0.3)
    c3 = g.mix((dust, 0), (c2, "Result"), (lin(170), lin(150), lin(124), 1))
    cm = macro(g, (c3, "Result"), 0.08)
    g.link(cm, 0, g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.86
    g.bsdf.inputs["Specular IOR Level"].default_value = 0.2
    n = g.image(SRC[key], "nor_gl", uv, data=True); nm = g.normal_map(n, 1.6)
    b = g.node("ShaderNodeBump", in_Strength=0.6, in_Distance=0.012); g.link(grain, "Fac", b, "Height"); g.link(nm, 0, b, "Normal")
    g.link(b, 0, g.bsdf, "Normal")

def _moss(g, w, strength=1.0):
    """Moss and lichen mask for shaded (north-facing) surfaces low on a wall, and the two colours."""
    geo = g.node("ShaderNodeNewGeometry"); sep = g.node("ShaderNodeSeparateXYZ"); g.link(geo, "Normal", sep, "Vector")
    north = _ramp(g, (sep, "Y"), 0.2, 0.8); low = _ramp(g, (w, "Green"), 0.3, 0.85)
    n1 = g.world_noise(3.5, 5.0); n2 = g.world_noise(14.0, 4.0)
    a = g.math("MULTIPLY", (north, "Result"), (low, "Result")); thr = g.math("MULTIPLY", (a, 0), -0.45); thr2 = g.math("ADD", (thr, 0), 0.9)
    moss = g.math("GREATER_THAN", (n1, "Fac"), (thr2, 0)); moss2 = g.math("MULTIPLY", (moss, 0), 0.5 * strength)
    lthr = g.math("MULTIPLY", (north, "Result"), -0.16); lthr2 = g.math("ADD", (lthr, 0), 0.74)
    lich = g.math("GREATER_THAN", (n2, "Fac"), (lthr2, 0)); lich2 = g.math("MULTIPLY", (lich, 0), 0.55 * strength)
    return moss2, lich2

def _apply_moss(g, src, w, strength=1.0):
    moss, lich = _moss(g, w, strength)
    m1 = g.node("ShaderNodeMix", data_type="RGBA"); g.link(lich, 0, m1, "Factor"); g.l.new(src, m1.inputs["A"]); m1.inputs["B"].default_value = (lin(172), lin(166), lin(128), 1)
    m2 = g.node("ShaderNodeMix", data_type="RGBA"); g.link(moss, 0, m2, "Factor"); g.link(m1, "Result", m2, "A"); m2.inputs["B"].default_value = (lin(96), lin(96), lin(62), 1)
    return m2.outputs["Result"]

def roof(mat):
    """Packed-earth roof: the cracked mud scan, re-laid in patches of newer and older mud (weight R),
    darker damp and wind-blown dust along the parapets (weight G), drain stains."""
    g = simple_scan(mat, "roof", 4.0, 0.92, 0.7, macro_amt=0.1)
    src = g.bsdf.inputs["Base Color"].links[0].from_socket; w = _weights(g)
    def over(fac, col, blend="MIX"):
        nonlocal src
        m = g.node("ShaderNodeMix", data_type="RGBA", blend_type=blend); g.link(fac[0], fac[1], m, "Factor"); g.l.new(src, m.inputs["A"]); m.inputs["B"].default_value = col
        src = m.outputs["Result"]
    edge_n = g.world_noise(2.5, 4.0)
    pa = g.math("ADD", (w, "Red"), g_out(g.math("MULTIPLY", (edge_n, "Fac"), 0.25)))
    new = _ramp(g, (pa, 0), 0.68, 0.71); over((g.math("MULTIPLY", (new, "Result"), 0.5), 0), (lin(196), lin(180), lin(152), 1))
    old = _ramp(g, (pa, 0), 0.42, 0.39); over((g.math("MULTIPLY", (old, "Result"), 0.35), 0), (0.78, 0.7, 0.6, 1), "MULTIPLY")
    damp = g.math("MULTIPLY", (w, "Green"), (edge_n, "Fac")); over((_ramp(g, (damp, 0), 0.15, 0.6), "Result"), (0.74, 0.68, 0.6, 1), "MULTIPLY")
    st = g.world_noise(0.9, 5.0); over((g.math("MULTIPLY", (_ramp(g, (st, "Fac"), 0.55, 0.75), "Result"), 0.4), 0), (0.7, 0.62, 0.52, 1), "MULTIPLY")
    # a few old roofs have gone to turf: dry summer grass and thyme over the mud (weight B = 1)
    turf = g.math("GREATER_THAN", (w, "Blue"), 0.9); tn = g.world_noise(1.8, 5.0); tf = _ramp(g, (tn, "Fac"), 0.3, 0.5)
    tfac = g.math("MULTIPLY", (turf, 0), (tf, "Result")); fine = g.world_noise(60.0, 3.0)
    tc = g.mix((fine, "Fac"), (lin(120), lin(118), lin(66), 1), (lin(190), lin(170), lin(110), 1))
    m = g.node("ShaderNodeMix", data_type="RGBA"); g.link(tfac, 0, m, "Factor"); g.l.new(src, m.inputs["A"]); g.link(tc, "Result", m, "B"); src = m.outputs["Result"]
    g.l.new(src, g.bsdf.inputs["Base Color"])
    nsrc = g.bsdf.inputs["Normal"].links[0].from_socket
    th = g.math("MULTIPLY", (fine, "Fac"), (tfac, 0)); b = g.node("ShaderNodeBump", in_Strength=1.0, in_Distance=0.05); g.link(th, 0, b, "Height"); g.l.new(nsrc, b.inputs["Normal"])
    g.link(b, 0, g.bsdf, "Normal")

def thatch(mat):
    """Old thatch (or turf, weight B = 1): grey-brown straw in streaks down the slope, dark and damp at
    the eave (G), moss along the ridge (R) and on the north side."""
    g = G(mat); w = _weights(g)
    streak = _obj_noise(g, 26.0, 4.0, (1, 1, 0.12), 0.6); blot = g.world_noise(1.3, 5.0)
    c = g.mix((streak, "Fac"), (lin(92), lin(82), lin(64), 1), (lin(156), lin(140), lin(108), 1))
    c = g.mix((g.math("MULTIPLY", (_ramp(g, (blot, "Fac"), 0.4, 0.7), "Result"), 0.45), 0), (c, "Result"), (0.7, 0.66, 0.6, 1), blend="MULTIPLY")
    c = g.mix((g.math("MULTIPLY", (w, "Green"), 0.5), 0), (c, "Result"), (0.62, 0.56, 0.48, 1), blend="MULTIPLY")
    geo = g.node("ShaderNodeNewGeometry"); sep = g.node("ShaderNodeSeparateXYZ"); g.link(geo, "Normal", sep, "Vector")
    north = _ramp(g, (sep, "Y"), 0.0, 0.6); mn = g.world_noise(2.6, 5.0)
    grow = g.math("ADD", g_out(g.math("MULTIPLY", (w, "Red"), 0.45)), g_out(g.math("MULTIPLY", (north, "Result"), 0.3)))
    turf = g.math("GREATER_THAN", (w, "Blue"), 0.9); grow2 = g.math("ADD", (grow, 0), g_out(g.math("MULTIPLY", (turf, 0), 0.5)))
    thr = g.math("SUBTRACT", 1.0, (grow2, 0)); moss = g.math("GREATER_THAN", (mn, "Fac"), (thr, 0))
    fine = g.world_noise(55.0, 3.0); mc = g.mix((fine, "Fac"), (lin(70), lin(82), lin(44), 1), (lin(132), lin(134), lin(78), 1))
    c = g.mix((g.math("MULTIPLY", (moss, 0), 0.85), 0), (c, "Result"), (mc, "Result"))
    col = macro(g, (c, "Result"), 0.08)
    g.link(col, 0, g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.95; g.bsdf.inputs["Specular IOR Level"].default_value = 0.1
    b1 = g.node("ShaderNodeBump", in_Strength=0.9, in_Distance=0.05); g.link(streak, "Fac", b1, "Height")
    b2 = g.node("ShaderNodeBump", in_Strength=0.6, in_Distance=0.04); g.link(fine, "Fac", b2, "Height"); g.link(b1, 0, b2, "Normal")
    g.link(b2, 0, g.bsdf, "Normal")

def ember(mat):
    """The room behind the home's door: clay darkened by years of smoke. It gives no light; the fire does (fire.py)."""
    g = G(mat); n = g.world_noise(1.7, 4.0); m = g.node("ShaderNodeMix", data_type="RGBA"); g.link(n, "Fac", m, "Factor")
    m.inputs["A"].default_value = (0.10, 0.065, 0.042, 1); m.inputs["B"].default_value = (0.24, 0.165, 0.11, 1)
    g.l.new(m.outputs["Result"], g.bsdf.inputs["Base Color"]); g.bsdf.inputs["Roughness"].default_value = 0.92

def stone(mat):
    """Steps, slabs and copings: the rock scan with the ground's dust in its lower faces."""
    g = simple_scan(mat, "stone", 1.2, 0.86, 1.2, macro_amt=0.08)
    g.bsdf.inputs["Specular IOR Level"].default_value = 0.2
    src = g.bsdf.inputs["Base Color"].links[0].from_socket; w = _weights(g)
    dust = g.math("MULTIPLY", (w, "Green"), 0.45)
    m = g.node("ShaderNodeMix", data_type="RGBA"); g.link(dust, 0, m, "Factor"); g.l.new(src, m.inputs["A"]); m.inputs["B"].default_value = (lin(186), lin(164), lin(134), 1)
    g.l.new(_apply_moss(g, m.outputs["Result"], w, 0.8), g.bsdf.inputs["Base Color"])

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
    ANCHOR["slab"] = (84, 82, 80); SRC.setdefault("slab", "rock_boulder_dry")      # a volcanic island: dark weathered basalt
    def have(a): return os.path.isdir(os.path.join(CACHE, a, RES))
    # a damp island's earth: dark, peaty, stony, with leaf litter in it; never pale sand
    ANCHOR["earth"] = (64, 52, 42); SRC["earth"] = "brown_mud_leaves_01" if have("brown_mud_leaves_01") else "baseball_playground"
    ANCHOR["verge2"] = (78, 70, 60); SRC.setdefault("verge2", "rocks_ground_06")
    ANCHOR["gravel"] = (104, 98, 90); SRC.setdefault("gravel", "rocky_trail")
    ANCHOR["lane"] = (96, 78, 60); SRC["lane"] = "brown_mud_03" if have("brown_mud_03") else "baseball_playground"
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
    def layer(key, scale, depth, k, desat=0.0, flatten=0.0):
        """Colour and height (metres) of one scan, two samples mixed in 5-10 m patches."""
        uv1 = g.uv(scale, 0.35 * k, (0.13 * k, 0.29 * k)); uv2 = g.uv(scale * 1.37, 2.2 + 0.5 * k, (0.37, 0.61 + 0.2 * k))
        m = sm(nz(0.13 + 0.02 * k, 3.0, k + 1.0), 0.3, 0.7)
        _, c1 = g.graded(key, uv1); _, c2 = g.graded(key, uv2)
        col = g.mix(m, (c1, 0), (c2, 0))
        if desat:
            bw = g.node("ShaderNodeRGBToBW"); g.link(col, "Result", bw, "Color"); gk = g.gain_tint(key, bw)
            col = g.mix(desat, (col, "Result"), (gk, 0))
        if flatten:   # pull the scan's extremes toward its mean, so pale stone does not read as paint
            col = g.mix(flatten, (col, "Result"), tuple(lin(c) for c in ANCHOR[key]) + (1,))
        h1 = g.image(SRC[key], "disp", uv1, data=True); h2 = g.image(SRC[key], "disp", uv2, data=True)
        h = fmix(m, (h1, "Color"), (h2, "Color"))
        return (col, "Result"), h, mul((g.math("SUBTRACT", h, 0.5), 0), depth)
    dust, dust_h, dust_m = layer("lane", 3.2, 0.02, 0)
    agg, agg_h, agg_m = layer("gravel", 2.6, 0.04, 1, desat=0.35)
    verge, verge_h, verge_m = layer("verge2", 3.0, 0.05, 2, flatten=0.35)
    scree, scree_h, scree_m = layer("earth", 4.1, 0.015, 3)
    slab, slab_h, slab_m = layer("slab", 2.2, 0.06, 4, flatten=0.2)
    # the sward between the blades: scanned turf with its twigs, clover and dead leaves, never a flat green
    ANCHOR["sward"] = (88, 88, 60); SRC["sward"] = "forrest_ground_01" if have("forrest_ground_01") else "rocks_ground_06"
    ANCHOR["sward2"] = (92, 84, 58); SRC["sward2"] = "leafy_grass" if have("leafy_grass") else "rocks_ground_06"
    sw1, sw1_h, sw1_m = layer("sward", 2.3, 0.05, 5, desat=0.15); sw2, sw2_h, sw2_m = layer("sward2", 2.0, 0.05, 6, desat=0.15)

    # the lane: packed dust, stones showing on the crown and the track's edges, paler wheel paths
    crown = mul(R, (g.math("SUBTRACT", 1.0, mul(B, 0.85)), 0))
    stony = sm(add(mul(crown, 0.3), nz(0.55, 3.0, 5.0), mul(agg_h, 0.25)), 0.8, 0.95)
    # grit through the dust everywhere, loose stones where the mask opens
    grit = (g.math("ADD", mul(stony, 0.75), 0.06), 0)      # the worn track is trodden earth; stone shows at its crown and edges only
    road = g.mix(grit, dust, agg); road_m = fmix(grit, dust_m, agg_m)
    # A misty island: the wheel paths and the hollows hold the damp. Dark wet earth there, near-black
    # standing patches in the deepest ruts; only the crown stays warm and dry.
    hollow = sm(nz(0.45, 3.0, 21.0), 0.48, 0.7)
    wet = sm(add(mul(B, 1.1), mul(hollow, 0.55), mul((g.math("SUBTRACT", nz(2.2, 4.0, 22.0), 0.5), 0), 0.5)), 0.4, 0.8)
    wet = mul(min(1.0, 0.25 + WET * 1.1), (g.math("MAXIMUM", wet, mul((g.math("SUBTRACT", 1.0, mul(crown, sm(nz(0.3, 3.0, 25.0), 0.35, 0.6))), 0), 0.75)), 0)); wet = mul(wet, R)
    road = g.mix(wet, (road, "Result"), (0.6, 0.59, 0.57, 1), blend="MULTIPLY")   # darkened, its grit and stones still showing
    polish = mul(mul(crown, sm(nz(1.3, 3.0, 29.0), 0.55, 0.7)), 0.35)   # foot-polished patches on the crown
    road = g.mix(polish, (road, "Result"), (lin(122), lin(106), lin(86), 1))
    # standing water in the ruts and the low places of the track: dark, flat, a mirror for the sky
    puddle = mul(sm(add(mul(B, 1.0), mul(nz(0.5, 2.0, 23.0), 0.75)), 0.74, 0.86), mul(sm(R, 0.5, 0.8), min(1.0, WET * 1.6)))
    road = g.mix(mul(puddle, 0.92), (road, "Result"), (lin(30), lin(28), lin(24), 1))
    road_m = fmix(puddle, road_m, -0.004)
    # the verges: stony dry ground in two kinds, coming in over the lane's edge by height
    cam = g.node("ShaderNodeCameraData"); dist = (cam, "View Distance")
    vkind = sm(add(nz(0.22, 3.0, 6.0), mul((g.math("SUBTRACT", nz(0.045, 2.0, 14.0), 0.5), 0), 0.9), mul((g.math("SUBTRACT", 0.5, verge_h), 0), 0.5)), 0.3, 0.56)
    # from far off the stony patches thin out to plain earth: their stones are too small to carry there
    vkind = (g.math("SUBTRACT", 1.0, mul((g.math("SUBTRACT", 1.0, vkind), 0), (g.math("SUBTRACT", 1.0, mul(sm(dist, 22.0, 65.0), 0.96)), 0))), 0)
    vcol = g.mix(vkind, verge, scree); v_m = fmix(vkind, verge_m, scree_m); v_h = fmix(vkind, verge_h, scree_h)
    vmask = sm(add(Gn, mul((g.math("SUBTRACT", nz(0.9, 4.0, 7.0), 0.5), 0), 1.3)), 0.22, 0.82)
    base = g.mix(vmask, (road, "Result"), (vcol, "Result")); base_m = fmix(vmask, road_m, v_m)
    # damp, shaded ground off the track (weight B there): short green-gold turf, moss in its heart
    damp = mul(B, sm(Gn, 0.75, 0.97))
    # and turf creeps in along the lane's edges, where feet do not kill it
    edge = mul(mul(Gn, (g.math("SUBTRACT", 1.0, Gn), 0)), 2.6)
    damp = (g.math("MAXIMUM", damp, mul(edge, sm(nz(0.35, 3.0, 24.0), 0.38, 0.6))), 0)
    # off the track the land is mostly under a rough sward, in drifts, with dark bare earth and stone between
    damp = (g.math("MAXIMUM", damp, mul(mul(sm(Gn, 0.6, 0.95), sm(add(nz(0.17, 4.0, 41.0), mul(nz(1.1, 3.0, 42.0), 0.35)), 0.4, 0.66)), 0.8)), 0)
    # wet earth in the hollows off the track too
    vwet = mul(mul(sm(B, 0.35, 0.85), sm(Gn, 0.5, 0.9)), 0.2 + 0.5 * WET)
    base = g.mix(vwet, (base, "Result"), (0.66, 0.64, 0.6, 1), blend="MULTIPLY")
    # how much water the bare earth holds today: the weather's own share (WET), more in hollows and shade, drying in
    # ragged patches. Dry earth is pale, loose and sandy; wet earth has half the brightness, more colour and a sheen.
    moist = sm(add(WET * 1.1 - 0.12, mul(B, 0.5), mul((g.math("SUBTRACT", nz(0.7, 4.0, 51.0), 0.5), 0), 0.7), mul((g.math("SUBTRACT", nz(5.0, 3.0, 52.0), 0.5), 0), 0.25), mul((g.math("SUBTRACT", 0.5, dust_h), 0), 0.3)), 0.12, 0.75)
    arid = (g.math("SUBTRACT", 1.0, moist), 0)
    bw_ = g.node("ShaderNodeRGBToBW"); g.link(base, "Result", bw_, "Color"); lum = (g.math("POWER", (g.math("MULTIPLY", (bw_, 0), 1 / 0.13), 0), 0.55), 0)
    grains = (g.math("ADD", mul(nz(420.0, 2.0, 53.0), 0.5), 0.75), 0); lum = mul(lum, grains)
    sandc = g.node("ShaderNodeVectorMath", operation="SCALE"); sandc.inputs[0].default_value = (lin(186), lin(164), lin(128)); g.link(lum[0], lum[1], sandc, "Scale")
    base = g.mix(mul(arid, 0.72), (base, "Result"), (sandc, 0)); base_m = fmix(mul(arid, 0.55), base_m, mul(dust_m, 0.6))
    base = g.mix(moist, (base, "Result"), (0.50, 0.44, 0.38, 1), blend="MULTIPLY")
    turf = sm(add(damp, mul((g.math("SUBTRACT", nz(1.4, 4.0, 18.0), 0.5), 0), 0.8), mul((g.math("SUBTRACT", nz(6.0, 3.0, 33.0), 0.5), 0), 0.4)), 0.3, 0.7)
    tcol = g.mix(sm(nz(7.0, 3.0, 19.0), 0.35, 0.65), (lin(112), lin(122), lin(66), 1), (lin(136), lin(140), lin(98), 1))
    tcol = g.mix(sm(nz(16.0, 3.0, 34.0), 0.6, 0.75), (tcol, "Result"), (lin(150), lin(140), lin(96), 1))
    moss = sm(add(damp, mul((g.math("SUBTRACT", nz(5.0, 4.0, 20.0), 0.5), 0), 0.6)), 0.72, 0.9)
    tcol = g.mix(mul(moss, 0.6), (tcol, "Result"), (lin(96), lin(100), lin(62), 1))
    # broken: earth shows through in flecks and bare scuffs, and the sward has its own fine grain
    broken = mul(sm(add(nz(9.0, 3.0, 30.0), mul(nz(40.0, 2.0, 31.0), 0.5), mul(turf, 0.35)), 0.62, 0.86), turf)
    tgrain = (g.math("ADD", mul(nz(120.0, 2.0, 32.0), 0.9), 0.55), 0)
    tsc = g.node("ShaderNodeVectorMath", operation="SCALE"); g.link(tcol, "Result", tsc, 0); g.link(tgrain[0], tgrain[1], tsc, "Scale")
    swk = sm(nz(0.4, 3.0, 43.0), 0.4, 0.6); sward = g.mix(swk, sw1, sw2); sw_m = fmix(swk, sw1_m, sw2_m)
    sward = g.mix(0.22, (sward, "Result"), (tsc, 0))      # a little of the drift of green to straw over it
    cov = sm(add(turf, mul(broken, 0.4), mul((g.math("SUBTRACT", fmix(swk, sw1_h, sw2_h), 0.5), 0), 0.7)), 0.3, 0.62)      # it comes in over the earth by its own height
    base = g.mix(cov, (base, "Result"), (sward, "Result")); base_m = fmix(cov, base_m, sw_m)
    # no kerb: where lane and verge meet, dust and dry litter lie in drifts across the join
    band = mul(mul(Gn, (g.math("SUBTRACT", 1.0, Gn), 0)), 4.0)
    litter = mul(mul(band, sm(nz(1.7, 4.0, 15.0), 0.42, 0.62)), 0.45)
    base = g.mix(litter, (base, "Result"), (lin(128), lin(108), lin(78), 1))
    drift2 = mul(mul(band, sm(nz(0.6, 3.0, 16.0), 0.4, 0.6)), 0.3)
    base = g.mix(drift2, (base, "Result"), dust)
    # rock set in the ground, the dust drifted over its low parts and its rim
    rock = (g.math("SUBTRACT", (g.math("SUBTRACT", 1.0, R), 0), Gn, clamp=True), 0)
    rmask = sm(add(rock, mul((g.math("SUBTRACT", nz(4.0, 4.0, 8.0), 0.5), 0), 0.7)), 0.38, 0.62)
    drift = sm(add(B, mul((g.math("SUBTRACT", nz(3.0, 4.0, 9.0), 0.5), 0), 0.9), mul((g.math("SUBTRACT", 0.5, slab_h), 0), 0.9)), 0.46, 0.68)
    # standing faces are bare and weathered darker; flat tops are scuffed and sun-bleached
    geo = g.node("ShaderNodeNewGeometry"); gs = g.node("ShaderNodeSeparateXYZ"); g.link(geo, "Normal", gs, "Vector")
    lit = (g.math("ADD", mul(sm((gs, "Z"), 0.45, 0.95), 0.3), 0.7), 0)
    slab_d = g.node("ShaderNodeVectorMath", operation="SCALE"); g.link(slab[0], slab[1], slab_d, 0); g.link(lit[0], lit[1], slab_d, "Scale")
    # lichen in patches on the rock, moss low on it
    lich = mul(sm(add(nz(2.6, 4.0, 26.0), mul(nz(11.0, 2.0, 27.0), 0.25)), 0.62, 0.72), 0.75)
    slab_l = g.mix(lich, (slab_d, 0), (lin(140), lin(148), lin(118), 1))
    slab_l = g.mix(mul(sm(add(B, mul(nz(4.0, 3.0, 28.0), 0.4)), 0.75, 1.0), 0.8), (slab_l, "Result"), (lin(92), lin(104), lin(58), 1))
    rcol = g.mix(mul(drift, 0.6), (slab_l, "Result"), (base, "Result")); r_m = fmix(drift, slab_m, dust_m)   # what lies on the stone is the earth around it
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
    # Towards the rim of the detailed ground (radius 70 m about the slice centre, Town.BuildSlice's
    # groundRadius) the dirt becomes the land's own ground, built here as land() builds it, so the two
    # meet without a change of colour. Lanes and rock keep their own look.
    tc = g.node("ShaderNodeTexCoord"); pl = g.node("ShaderNodeMapping"); pl.inputs["Scale"].default_value = (1, 1, 0); g.link(tc, "Object", pl, "Vector")
    rad = g.node("ShaderNodeVectorMath", operation="LENGTH"); g.link(pl, 0, rad, 0)
    rr = add((rad, "Value"), mul((g.math("SUBTRACT", nz(0.09, 3.0, 17.0), 0.5), 0), 14.0))
    lm = mul(mul(sm(rr, 50.0, 63.0), (g.math("SUBTRACT", 1.0, sm(R, 0.2, 0.7)), 0)), (g.math("SUBTRACT", 1.0, rmask), 0))
    _, dry = g.graded("hill", g.uv(25.0)); _, dry2 = g.graded("hill", g.uv(7.0, 0.9))
    lbase = g.mix(0.5, (dry, 0), (dry2, 0))
    grassn = g.world_noise(0.021, 5.0); lc = g.mix(sm((grassn, "Fac"), 0.40, 0.60), (lbase, "Result"), (lin(202), lin(180), lin(128), 1))
    scrub = g.world_noise(0.012, 6.0); lfine = g.world_noise(0.09, 4.0)
    lmask = sm(add((g.math("SUBTRACT", (scrub, "Fac"), 0.5), 0), (lfine, "Fac")), 0.46, 0.46 + 1 / 3.0)
    lc0 = g.mix(lmask, (lc, "Result"), (lin(118), lin(114), lin(82), 1))
    sp = sm(g.world_noise(0.55, 2.0) and (g.world_noise(0.55, 2.0), "Fac"), 0.56, 0.56 + 1 / 9.0)
    sp4 = (g.math("MULTIPLY", mul(sp, (scrub, "Fac")), 1.3, clamp=True), 0)
    lc1 = g.mix(sp4, (lc0, "Result"), (lin(88), lin(92), lin(62), 1))
    lcol = macro(g, (lc1, "Result"), 0.1)
    out = g.mix(lm, (out, "Result"), (lcol, 0))
    g.link(out, "Result", g.bsdf, "Base Color")
    rough = fmix(rmask, 0.94, 0.84); rough = fmix(mul(wet, (g.math("SUBTRACT", 1.0, vmask), 0)), rough, 0.5); rough = fmix(mul(sm(wet, 0.8, 0.97), (g.math("SUBTRACT", 1.0, vmask), 0)), rough, 0.2); rough = fmix(vwet, rough, 0.45); rough = fmix(mul(puddle, (g.math("SUBTRACT", 1.0, vmask), 0)), rough, 0.04); g.link(rough[0], rough[1], g.bsdf, "Roughness")
    rough = fmix(mul(mul(moist, (g.math("SUBTRACT", 1.0, cov), 0)), 0.8), rough, 0.42); g.link(rough[0], rough[1], g.bsdf, "Roughness")      # wet earth shines a little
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
    straw = g.mix((age, "Fac"), (lin(176), lin(160), lin(130), 1), (lin(128), lin(114), lin(92), 1))      # weathered withy and rush: grey-brown, not gold
    st4 = g.math("ADD", (g.math("MULTIPLY", (st3, 0), 0.62), 0), (g.math("MULTIPLY", (nz, "Fac"), 0.45), 0), clamp=True)
    c = g.mix((st4, 0), (lin(92), lin(78), lin(58), 1), (straw, "Result"))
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
    # plant dyes (weights: madder, weld, woad), faded in drifts by sun and washing
    w = _weights(g); fade = g.math("ADD", (g.math("MULTIPLY", (g.world_noise(2.4, 5.0), "Fac"), 0.7), 0), 0.45)
    for ch, dye in (("Red", (150, 74, 56)), ("Green", (178, 142, 70)), ("Blue", (84, 104, 122))):
        k = g.math("MULTIPLY", (w, ch), (fade, 0), clamp=True); c = g.mix((k, 0), (c, "Result"), tuple(lin(q) * 1.35 for q in dye) + (1,), blend="MULTIPLY")
    g.link(c, "Result", g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.9
    g.bsdf.inputs["Specular IOR Level"].default_value = 0.15
    h = g.image(SRC["awning"], "disp", uv, data=True)
    b = g.node("ShaderNodeBump", in_Strength=0.6, in_Distance=0.004); g.link(h, "Color", b, "Height"); g.link(b, 0, g.bsdf, "Normal")
    tr = g.node("ShaderNodeBsdfTranslucent"); g.link(c, "Result", tr, "Color"); g.link(b, 0, tr, "Normal")
    mixs = g.node("ShaderNodeMixShader"); mixs.inputs[0].default_value = 0.38
    g.link(g.bsdf, 0, mixs, 1); g.link(tr, 0, mixs, 2); g.link(mixs, 0, g.out, 0)

def _translucent(g, color, amount):
    """Thin blades pass light: mix a translucent lobe into the surface (keeps the output link for aerial())."""
    tr = g.node("ShaderNodeBsdfTranslucent")
    if len(color) == 4: tr.inputs["Color"].default_value = color
    else: g.link(color[0], color[1], tr, "Color")
    mx = g.node("ShaderNodeMixShader"); mx.inputs[0].default_value = amount
    g.link(g.bsdf, 0, mx, 1); g.link(tr, 0, mx, 2); g.link(mx, 0, g.out, 0)

def turf(mat):
    """Short living turf (Town.Turf): olive through grey-green to straw by weight R, dead stems and
    fallen leaves brown (G), low leaves a deeper green (B); darker at the foot; light comes through."""
    g = G(mat); w = g.attr(); tc = g.node("ShaderNodeTexCoord"); sep = g.node("ShaderNodeSeparateXYZ"); g.link(tc, "UV", sep, "Vector")
    r1 = g.math("MULTIPLY", (w, "Red"), 2.0, clamp=True); r2 = g.math("SUBTRACT", (w, "Red"), 0.5); r3 = g.math("MULTIPLY", (r2, 0), 2.0, clamp=True)
    c = g.mix((r1, 0), (lin(98), lin(108), lin(62), 1), (lin(124), lin(130), lin(98), 1))
    c = g.mix((r3, 0), (c, "Result"), (lin(176), lin(160), lin(110), 1))
    c = g.mix((w, "Blue"), (c, "Result"), (lin(84), lin(104), lin(58), 1))
    c = g.mix((w, "Green"), (c, "Result"), (lin(128), lin(100), lin(66), 1))
    f1 = g.math("MULTIPLY", (sep, "Y"), 0.6); f2 = g.math("ADD", (f1, 0), 0.5)
    sc = g.node("ShaderNodeVectorMath", operation="SCALE"); g.link(c, "Result", sc, 0); g.link(f2, 0, sc, "Scale")
    g.link(sc, 0, g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.6
    g.bsdf.inputs["Specular IOR Level"].default_value = 0.2
    tr = g.node("ShaderNodeBsdfTranslucent"); g.link(sc, 0, tr, "Color")
    mixs = g.node("ShaderNodeMixShader"); mixs.inputs[0].default_value = 0.3
    g.link(g.bsdf, 0, mixs, 1); g.link(tr, 0, mixs, 2); g.link(mixs, 0, g.out, 0)

def grass(mat):
    """Dry summer grass: bleached straw, varied per blade and per clump, darker and greyer at the
    foot, seed heads a little browner. Weights: R per blade, G per clump, B seed head. UV v = base to tip."""
    g = G(mat); w = g.attr()
    tc = g.node("ShaderNodeTexCoord"); sep = g.node("ShaderNodeSeparateXYZ"); g.link(tc, "UV", sep, "Vector")
    blade = g.mix((w, "Red"), (lin(132), lin(142), lin(84), 1), (lin(170), lin(158), lin(104), 1))
    drift = g.world_noise(0.5, 2.0)
    k = g.math("MULTIPLY", (w, "Green"), (drift, "Fac")); k2 = g.math("MULTIPLY", (k, 0), 1.1, clamp=True)
    c = g.mix((k2, 0), (blade, "Result"), (lin(104), lin(122), lin(70), 1))
    # green at the foot, bleaching to straw only toward the tips
    tipf = g.math("SUBTRACT", (sep, "Y"), 0.55); tip2 = g.math("MULTIPLY", (tipf, 0), 1.7, clamp=True)
    c = g.mix((tip2, 0), (c, "Result"), (lin(198), lin(180), lin(128), 1))
    head = g.math("MULTIPLY", (w, "Blue"), 0.6)
    c2 = g.mix((head, 0), (c, "Result"), (lin(150), lin(112), lin(70), 1))
    foot = g.math("MULTIPLY", (sep, "Y"), 2.2, clamp=True); f2 = g.math("MULTIPLY", (foot, 0), 0.62); f3 = g.math("ADD", (f2, 0), 0.38)
    sc = g.node("ShaderNodeVectorMath", operation="SCALE"); g.link(c2, "Result", sc, 0); g.link(f3, 0, sc, "Scale")
    g.link(sc, 0, g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.55
    g.bsdf.inputs["Specular IOR Level"].default_value = 0.25
    _translucent(g, (sc, 0), 0.3)

def leaf(mat):
    """Olive leaves as real blades. The upper face is dark grey-green and waxy, the underside pale and
    silvery (chosen by which face the ray meets); a little light passes through. Weights: R per leaf,
    G age (duller, yellower), B per shoot."""
    g = G(mat); w = g.attr(); geo = g.node("ShaderNodeNewGeometry")
    up0 = g.mix((w, "Red"), (lin(78), lin(88), lin(72), 1), (lin(112), lin(122), lin(102), 1))
    shoot = g.math("MULTIPLY", (w, "Blue"), 0.35)
    up1 = g.mix((shoot, 0), (up0, "Result"), (lin(112), lin(122), lin(92), 1))
    age = g.math("MULTIPLY", (w, "Green"), 0.4)
    up2 = g.mix((age, 0), (up1, "Result"), (lin(120), lin(112), lin(62), 1))
    lo = g.mix((w, "Red"), (lin(164), lin(172), lin(150), 1), (lin(192), lin(196), lin(172), 1))
    col = g.mix((geo, "Backfacing"), (up2, "Result"), (lo, "Result"))
    g.link(col, "Result", g.bsdf, "Base Color")
    rough = g.mix((geo, "Backfacing"), (0.52, 0.52, 0.52, 1), (0.75, 0.75, 0.75, 1)); g.link(rough, "Result", g.bsdf, "Roughness")
    g.bsdf.inputs["Specular IOR Level"].default_value = 0.5
    _translucent(g, (lin(140), lin(154), lin(100), 1), 0.26)

BARK_SCAN = "bark_willow"
def bark(mat):
    """Olive bark: a CC0 bark scan graded to a warm grey, wrapped round each limb (UV u in whole tiles
    round, v along, in metres). Hollows and creases go dark (weight R), the foot takes ground dust (G),
    and young twigs are smooth and pale grey-green (B)."""
    asset = BARK_SCAN if os.path.isdir(os.path.join(CACHE, BARK_SCAN, RES)) else SRC["bark"]
    SRC["olivebark"] = asset; ANCHOR["olivebark"] = (150, 134, 114)
    g = G(mat); w = g.attr(); uv = g.uv(0.7)
    t, col = g.graded("olivebark", uv)
    # lichen and sun-bleach in metre-wide patches, so limbs do not share one tone
    patch = g.world_noise(1.3, 3.0); pm = g.math("SUBTRACT", (patch, "Fac"), 0.45); pm2 = g.math("MULTIPLY", (pm, 0), 2.2, clamp=True); pm3 = g.math("MULTIPLY", (pm2, 0), 0.45)
    c1 = g.mix((pm3, 0), (col, 0), (lin(156), lin(150), lin(132), 1))
    dust = g.math("MULTIPLY", (w, "Green"), 0.45); c2 = g.mix((dust, 0), (c1, "Result"), (lin(176), lin(156), lin(130), 1))
    cav = g.math("MULTIPLY", (w, "Red"), 0.93, clamp=True); c3 = g.mix((cav, 0), (c2, "Result"), (lin(22), lin(18), lin(15), 1))
    c4 = g.mix((w, "Blue"), (c3, "Result"), (lin(132), lin(128), lin(104), 1))
    g.link(c4, "Result", g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.88
    g.bsdf.inputs["Specular IOR Level"].default_value = 0.2
    n = g.image(asset, "nor_gl", uv, data=True); nm = g.normal_map(n, 1.3)
    hgt = g.image(asset, "disp", uv, data=True); old = g.math("SUBTRACT", 1.0, (w, "Blue")); hh = g.math("MULTIPLY", (hgt, "Color"), (old, 0))
    b = g.node("ShaderNodeBump", in_Strength=1.0, in_Distance=0.06); g.link(hh, 0, b, "Height"); g.link(nm, 0, b, "Normal")
    g.link(b, 0, g.bsdf, "Normal")

def land(mat):
    """The land beyond the map, one material blended by the generator's weights (R rock, G bush, B tone):
    dry ground with straw-coloured grass in drifts and darker low scrub between the bushes, bedded rock
    on steep ground and outcrops, grey-green maquis on the bush geometry."""
    g = G(mat); w = g.attr()
    # The file's vertex colours arrive linearised (read as sRGB). The rock weight and the bush tests were
    # tuned on those values and keep them; the banded weights (G on the ground, B) are decoded back.
    def decoded(ch):
        pw = g.math("POWER", (w, ch), 1 / 2.4); return (g.math("SUBTRACT", (g.math("MULTIPLY", (pw, 0), 1.055), 0), 0.055, clamp=True), 0)
    wG = decoded("Green"); wB = decoded("Blue")
    _, dry = g.graded("hill", g.uv(25.0)); _, dry2 = g.graded("hill", g.uv(7.0, 0.9))
    base = g.mix(0.5, (dry, 0), (dry2, 0))
    grassn = g.world_noise(0.021, 5.0); gm = g.math("SUBTRACT", (grassn, "Fac"), 0.40); gm2 = g.math("MULTIPLY", (gm, 0), 5.0, clamp=True)
    c = g.mix((gm2, 0), (base, "Result"), (lin(202), lin(180), lin(128), 1))
    scrub = g.world_noise(0.012, 6.0); fine = g.world_noise(0.09, 4.0)
    m1 = g.math("SUBTRACT", (scrub, "Fac"), 0.5); m3 = g.math("ADD", (m1, 0), (fine, "Fac")); m4 = g.math("SUBTRACT", (m3, 0), 0.46); mask = g.math("MULTIPLY", (m4, 0), 3.0, clamp=True)
    c0 = g.mix((mask, 0), (c, "Result"), (lin(118), lin(114), lin(82), 1))
    # garrigue: knee-high cushions of thyme and spurge, a speckle of dark olive a metre or two across
    sp = g.world_noise(0.55, 2.0); sp1 = g.math("SUBTRACT", (sp, "Fac"), 0.56); sp2 = g.math("MULTIPLY", (sp1, 0), 9.0, clamp=True)
    sp3 = g.math("MULTIPLY", (sp2, 0), (scrub, "Fac")); sp4 = g.math("MULTIPLY", (sp3, 0), 1.3, clamp=True)
    c1 = g.mix((sp4, 0), (c0, "Result"), (lin(88), lin(92), lin(62), 1))
    # ---- rock. Two cliff scans box-projected at different sizes and traded in broad patches, so neither
    # repeats; strata as beds of uneven thickness, each with its own value and warmth; no drawn fissures
    # (the faces themselves carry joints and scars); pale and dark streaks from the generator's weight
    # (B: above 0.5 guano and dried salt, below it lichen and running water), broken along the fall line;
    # lichen in patches; turf and moss wherever the rock lies back far enough to hold soil.
    ANCHOR["cliff"] = (84, 80, 78); ANCHOR["cliff2"] = (66, 63, 62); SRC.setdefault("cliff2", "cliff_side")   # basalt: the island is a volcano
    ANCHOR.setdefault("lichen", (150, 146, 118)); SRC.setdefault("lichen", "lichen_rock")
    ANCHOR.setdefault("mossrock", (96, 110, 66)); SRC.setdefault("mossrock", "mossy_rock")
    tc = g.node("ShaderNodeTexCoord")
    def boxed(key, size):
        mp = g.node("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (1 / size, 1 / size, 1 / size); g.link(tc, "Object", mp, "Vector")
        t, col = g.graded(key, mp); t.projection = "BOX"; t.projection_blend = 0.3; return t, col
    def stretched(sx, sz, detail=3.0, rough=0.55):
        mp = g.node("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (sx, sx, sz); g.link(tc, "Object", mp, "Vector")
        nzz = g.node("ShaderNodeTexNoise", in_Scale=1.0, in_Detail=detail, in_Roughness=rough); g.link(mp, 0, nzz, "Vector"); return nzz
    def ramp(v, lo, hi):
        r = g.node("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP"); r.inputs["From Min"].default_value = lo; r.inputs["From Max"].default_value = hi
        g.link(v[0], v[1], r, "Value"); return (r, 0)
    rt, rockA = boxed("cliff", 16.0); rt2, rockB = boxed("cliff2", 43.0); _, lich = boxed("lichen", 9.0); _, mossc = boxed("mossrock", 6.0)
    trade = g.world_noise(0.006, 3.0); rock = g.mix(ramp((trade, "Fac"), 0.4, 0.6), (rockA, 0), (rockB, 0))
    # beds: wide in plan, thin in height, bent a little so they are not ruled lines
    bedn = stretched(0.004, 0.23, 4.0, 0.6); bedf = stretched(0.011, 1.3, 2.0)
    bv = g.math("MULTIPLY", (g.math("SUBTRACT", (bedn, "Fac"), 0.5), 0), 1.15); bv2 = g.math("MULTIPLY", (g.math("SUBTRACT", (bedf, "Fac"), 0.5), 0), 0.30)
    beds = g.math("ADD", (g.math("ADD", (bv, 0), (bv2, 0)), 0), 1.0)
    warm = g.mix(ramp((bedn, "Fac"), 0.35, 0.7), (0.94, 0.97, 1.03, 1), (1.08, 1.0, 0.90, 1))
    rockw = g.mix(1.0, (rock, "Result"), (warm, "Result"), blend="MULTIPLY")
    rockv0 = g.node("ShaderNodeVectorMath", operation="SCALE"); g.link(rockw, "Result", rockv0, 0); g.link(beds, 0, rockv0, "Scale")
    # between the flows lie beds of red-brown ash and rubble: thin, uneven, pinching out
    ashn = stretched(0.0055, 0.31, 3.0); ashm = g.math("MULTIPLY", ramp((ashn, "Fac"), 0.60, 0.66), ramp((trade, "Fac"), 0.25, 0.6))
    rocka = g.mix((g.math("MULTIPLY", (ashm, 0), 0.85), 0), (rockv0, 0), (lin(128), lin(74), lin(54), 1))
    # columnar jointing: where a thick flow cooled slowly it split into six-sided columns. Cells of a
    # Voronoi pattern drawn out along the fall line and leaning a few degrees, in tiers that stop at the
    # ash beds, only on faces steep enough to show them; elsewhere the flow is massive or rubbly.
    cmap = g.node("ShaderNodeMapping"); cmap.inputs["Scale"].default_value = (0.42, 0.42, 0.022); cmap.inputs["Rotation"].default_value = (0.07, -0.05, 0.6); g.link(tc, "Object", cmap, "Vector")
    cwarp = g.world_noise(0.05, 2.0); cvec = g.node("ShaderNodeVectorMath", operation="ADD"); g.link(cmap, 0, cvec, 0); g.link(cwarp, "Color", cvec, 1)
    colv = g.node("ShaderNodeTexVoronoi", feature="DISTANCE_TO_EDGE", in_Scale=1.0); g.link(cvec, 0, colv, "Vector")
    colc = g.node("ShaderNodeTexVoronoi", feature="F1", in_Scale=1.0); g.link(cvec, 0, colc, "Vector")
    geo0 = g.node("ShaderNodeNewGeometry"); sep0 = g.node("ShaderNodeSeparateXYZ"); g.link(geo0, "True Normal", sep0, 0)
    tier = g.math("MULTIPLY", (g.math("MULTIPLY", ramp((stretched(0.003, 0.11, 2.0), "Fac"), 0.44, 0.52), (g.math("SUBTRACT", 1.0, (ashm, 0)), 0)), 0), ramp((g.math("ABSOLUTE", (sep0, "Z")), 0), 0.72, 0.5))
    joint = g.math("MULTIPLY", (g.math("SUBTRACT", 1.0, ramp((colv, "Distance"), 0.0, 0.085)), 0), (tier, 0))
    cellv = g.math("ADD", (g.math("MULTIPLY", (g.math("MULTIPLY", (g.math("SUBTRACT", (colc, "Color"), 0.5), 0), 0.5), 0), (tier, 0)), 0), 1.0)   # each column its own value
    rockcol = g.node("ShaderNodeVectorMath", operation="SCALE"); g.link(rocka, "Result", rockcol, 0); g.link(cellv, 0, rockcol, "Scale")
    rockv = g.mix((g.math("MULTIPLY", (joint, 0), 0.8), 0), (rockcol, 0), (lin(18), lin(18), lin(20), 1))
    # streaks down the fall line: narrow, long, ragged
    run = stretched(0.42, 0.028, 4.0, 0.65); runm = ramp((run, "Fac"), 0.38, 0.62)
    pale = g.math("MULTIPLY", (g.math("MULTIPLY", (g.math("SUBTRACT", wB, 0.54), 0), 2.6, clamp=True), 0), runm)
    dark = g.math("MULTIPLY", (g.math("MULTIPLY", (g.math("SUBTRACT", 0.46, wB), 0), 2.6, clamp=True), 0), (g.math("SUBTRACT", 1.15, runm), 0), clamp=True)
    r1 = g.mix((g.math("MULTIPLY", (pale, 0), 0.5), 0), (rockv, "Result"), (lin(206), lin(202), lin(188), 1))
    r2 = g.mix((g.math("MULTIPLY", (dark, 0), 0.6), 0), (r1, "Result"), (lin(30), lin(34), lin(30), 1))
    lpatch = g.world_noise(0.035, 4.0); r3 = g.mix((g.math("MULTIPLY", ramp((lpatch, "Fac"), 0.56, 0.68), 0.4), 0), (r2, "Result"), (lich, 0))
    # turf on the ledges: where the true surface faces the sky
    geo = g.node("ShaderNodeNewGeometry"); sepn = g.node("ShaderNodeSeparateXYZ"); g.link(geo, "True Normal", sepn, 0)
    ledge = g.math("MULTIPLY", ramp((g.math("ADD", (sepn, "Z"), (g.math("MULTIPLY", (g.math("SUBTRACT", (fine, "Fac"), 0.5), 0), 0.35), 0)), 0), 0.60, 0.80), ramp((scrub, "Fac"), 0.36, 0.5))
    turfc = g.mix((fine, "Fac"), (mossc, 0), (lin(132), lin(128), lin(82), 1))
    rockc = g.mix((ledge, 0), (r3, "Result"), (turfc, "Result"))
    rm = g.math("MULTIPLY", (fine, "Fac"), 0.5); rm2 = g.math("ADD", (w, "Red"), (rm, 0)); rm3 = g.math("SUBTRACT", (rm2, 0), 0.62); rmask = g.math("MULTIPLY", (rm3, 0), 4.0, clamp=True)
    # Rich volcanic soil (G on the ground itself): 0 to 0.12 how green the grass is; 0.14 to 0.2 worked
    # land; 0.25 to 0.45 woodland. B above 0.6 off the rock is black sand and bare ash.
    notbush = (g.math("LESS_THAN", wG, 0.6), 0)
    lushm = g.math("MULTIPLY", (g.math("MULTIPLY", ramp(wG, 0.01, 0.11), (g.math("ADD", ramp((grassn, "Fac"), 0.2, 0.6), 0.75, clamp=True), 0)), 0), notbush)
    ANCHOR.setdefault("soil", (104, 112, 66)); SRC.setdefault("soil", "brown_mud_03")
    _, soil = g.graded("soil", g.uv(9.0, 0.4)); greenc0 = g.mix((scrub, "Fac"), (lin(96), lin(124), lin(62), 1), (lin(136), lin(140), lin(78), 1))
    greenc = g.mix(0.4, (greenc0, "Result"), (soil, 0))
    c1b = g.mix((g.math("MULTIPLY", (lushm, 0), 0.94), 0), (c1, "Result"), (greenc, "Result"))
    # worked land: terraces following the contours where the ground slopes (a wall every 3.4 m of height,
    # wavering), and irregular plots where it lies level; each strip and plot its own crop, green, gold
    # or turned dark earth; the walls are the island's own dark stone
    sepz = g.node("ShaderNodeSeparateXYZ"); g.link(tc, "Object", sepz, 0)
    tz = g.math("ADD", (g.math("MULTIPLY", (sepz, "Z"), 1 / 3.4), 0), (g.math("MULTIPLY", (scrub, "Fac"), 0.9), 0))
    tfr = g.math("FRACT", (tz, 0)); tline = g.math("SUBTRACT", 1.0, ramp((tfr, 0), 0.06, 0.2))
    pmap = g.node("ShaderNodeMapping"); pmap.inputs["Scale"].default_value = (1 / 46.0, 1 / 46.0, 1 / 400.0); g.link(tc, "Object", pmap, "Vector")
    # plot boundaries wander as walls built by hand do: a slow bend and a small wobble
    pwarp = g.world_noise(0.02, 2.0); pvec0 = g.node("ShaderNodeVectorMath", operation="ADD"); g.link(pmap, 0, pvec0, 0); g.link(pwarp, "Color", pvec0, 1)
    pw2 = g.world_noise(0.16, 3.0); pw2s = g.node("ShaderNodeVectorMath", operation="SCALE"); pw2s.inputs["Scale"].default_value = 0.22; g.link(pw2, "Color", pw2s, 0)
    pvec = g.node("ShaderNodeVectorMath", operation="ADD"); g.link(pvec0, 0, pvec, 0); g.link(pw2s, 0, pvec, 1)
    plot = g.node("ShaderNodeTexVoronoi", feature="DISTANCE_TO_EDGE", in_Scale=1.0); g.link(pvec, 0, plot, "Vector")
    plotc = g.node("ShaderNodeTexVoronoi", feature="F1", in_Scale=1.0); g.link(pvec, 0, plotc, "Vector")
    pline = g.math("SUBTRACT", 1.0, ramp((g.math("ADD", (plot, "Distance"), (g.math("MULTIPLY", (fine, "Fac"), 0.03), 0)), 0), 0.03, 0.065))
    wallm = g.math("MAXIMUM", (tline, 0), (pline, 0))
    crop_i = g.node("ShaderNodeTexWhiteNoise", noise_dimensions="1D"); g.link(g.math("FLOOR", (tz, 0)), 0, crop_i, "W")
    crop = g.math("FRACT", (g.math("ADD", (crop_i, "Value"), (plotc, "Color")), 0))
    cropa = g.mix(ramp((crop, 0), 0.30, 0.36), (lin(98), lin(128), lin(58), 1), (lin(170), lin(156), lin(92), 1))
    cropb = g.mix(ramp((crop, 0), 0.62, 0.68), (cropa, "Result"), (lin(74), lin(58), lin(46), 1))
    cropc = g.mix(ramp((crop, 0), 0.86, 0.9), (cropb, "Result"), (lin(70), lin(98), lin(52), 1))
    cropv = g.mix((g.math("ADD", (g.math("MULTIPLY", (fine, "Fac"), 0.45), 0), (g.math("MULTIPLY", (grassn, "Fac"), 0.45), 0), clamp=True), 0), (cropc, "Result"), (c1b, "Result"))   # crops stand unevenly: the plain green shows through
    fieldc = g.mix((g.math("MULTIPLY", (wallm, 0), 0.85), 0), (cropv, "Result"), (lin(46), lin(44), lin(44), 1))
    workm = g.math("MULTIPLY", ramp((g.math("ADD", wG, (g.math("MULTIPLY", (g.math("SUBTRACT", (fine, "Fac"), 0.5), 0), 0.02), 0)), 0), 0.13, 0.15), (g.math("LESS_THAN", wG, 0.23), 0))
    c1w = g.mix((workm, 0), (c1b, "Result"), (fieldc, "Result"))
    # black sand and ash
    ashg = g.math("MULTIPLY", ramp((g.math("ADD", wB, (g.math("MULTIPLY", (g.math("SUBTRACT", (fine, "Fac"), 0.5), 0), 0.2), 0)), 0), 0.62, 0.85), notbush)
    ashc = g.mix((grassn, "Fac"), (lin(44), lin(42), lin(44), 1), (lin(82), lin(70), lin(64), 1))
    c1a = g.mix((ashg, 0), (c1w, "Result"), (ashc, "Result"))
    # the woods: crowns in clumps, each clump its own green, the wood's edge ragged
    crown = g.world_noise(0.085, 3.0); stand = g.world_noise(0.012, 2.0)
    wedge = g.math("ADD", wG, (g.math("MULTIPLY", (g.math("SUBTRACT", (crown, "Fac"), 0.5), 0), 0.10), 0)); wm = (g.math("MULTIPLY", ramp((wedge, 0), 0.27, 0.36), notbush), 0)
    woodc0 = g.mix(ramp((stand, "Fac"), 0.35, 0.65), (lin(44), lin(66), lin(40), 1), (lin(78), lin(98), lin(52), 1))
    woodc = g.mix(ramp((crown, "Fac"), 0.3, 0.7), (lin(26), lin(38), lin(26), 1), (woodc0, "Result"))
    c1c = g.mix(wm, (c1a, "Result"), (woodc, "Result"))
    c2f = g.mix((rmask, 0), (c1c, "Result"), (rockc, "Result"))
    # Underfoot. All the above is drawn to be seen from a hundred metres and more; within reach the ground is stone,
    # grit and turf at their own size, and the great beds and cracks stand back.
    ANCHOR.setdefault("nearrock", (88, 84, 81)); SRC.setdefault("nearrock", "rock_boulder_dry")
    far = ramp((g.node("ShaderNodeCameraData"), "View Distance"), 25.0, 130.0); near = g.math("SUBTRACT", 1.0, far)
    _, nrA = boxed("nearrock", 2.6); _, nrB = boxed("nearrock", 7.3); nrc0 = g.mix(ramp((g.world_noise(0.13, 4.0), "Fac"), 0.40, 0.60), (nrA, 0), (nrB, 0)); nl = g.world_noise(0.9, 6.0)
    mossd = g.mix(0.62, (mossc, 0), (lin(98), lin(96), lin(66), 1))      # hill moss is dry and brown-green, not a garden's
    nrc1 = g.mix((g.math("MULTIPLY", ramp((nl, "Fac"), 0.56, 0.66), 0.55), 0), (nrc0, "Result"), (lich, 0)); nrc = g.mix((g.math("MULTIPLY", ramp((sepn, "Z"), 0.86, 0.99), ramp((nl, "Fac"), 0.50, 0.66)), 0), (nrc1, "Result"), (mossd, "Result"))
    _, gr1 = g.graded("soil", g.uv(1.9, 0.7)); _, gr2 = g.graded("soil", g.uv(5.3, 2.1)); grit = g.mix(ramp((g.world_noise(0.21, 3.0), "Fac"), 0.42, 0.58), (gr1, 0), (gr2, 0))
    gritk = g.mix(1.0, (c1c, "Result"), (grit, "Result"), blend="MULTIPLY"); gritv = g.node("ShaderNodeVectorMath", operation="SCALE"); gritv.inputs["Scale"].default_value = 5.0; g.link(gritk, "Result", gritv, 0)
    gritd = g.mix(0.42, (gritv, 0), (c1c, "Result")); gritq = g.mix(0.22, (gritd, "Result"), (lin(118), lin(108), lin(78), 1)); nearc = g.mix((rmask, 0), (gritq, "Result"), (nrc, "Result")); c2 = g.mix(far, (nearc, "Result"), (c2f, "Result"))
    # maquis: dusty grey-greens, a tone to each bush, darker in its own hollows
    # three tones by the bush's own weight: deep lentisk green, grey sage, sun-dried broom
    b01 = g.math("MULTIPLY", (w, "Blue"), 1.7, clamp=True); b12 = g.math("SUBTRACT", (w, "Blue"), 0.68); b12b = g.math("MULTIPLY", (b12, 0), 3.2, clamp=True)
    bush0 = g.mix((b01, 0), (lin(66), lin(78), lin(58), 1), (lin(138), lin(146), lin(120), 1))
    bushc = g.mix((b12b, 0), (bush0, "Result"), (lin(176), lin(166), lin(124), 1))
    leafn = g.world_noise(1.6, 2.0); leaff = g.world_noise(11.0, 3.0); lf = g.math("ADD", (leafn, "Fac"), (leaff, "Fac"))
    lk = g.math("MULTIPLY", (lf, 0), 0.30); lk2 = g.math("ADD", (lk, 0), 0.72)
    bushv = g.node("ShaderNodeVectorMath", operation="SCALE"); g.link(bushc, "Result", bushv, 0); g.link(lk2, 0, bushv, "Scale")
    bm = g.math("GREATER_THAN", (w, "Green"), 0.5)
    c3 = g.mix((bm, 0), (c2, "Result"), (bushv, 0))
    col = macro(g, (c3, "Result"), 0.1)
    g.link(col, 0, g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.95
    g.bsdf.inputs["Specular IOR Level"].default_value = 0.15
    mat["aerial_length"] = HAZE_LENGTH_LAND
    b = g.node("ShaderNodeBump", in_Strength=0.5, in_Distance=1.5); g.link(g.math("MULTIPLY", (fine, "Fac"), far), 0, b, "Height")
    rh = g.math("MULTIPLY", (rt, "Color"), (rmask, 0)); rh2 = g.math("MULTIPLY", (bedn, "Fac"), (rmask, 0)); rh3 = g.math("ADD", (rh, 0), (g.math("MULTIPLY", (rh2, 0), 1.6), 0))
    b2 = g.node("ShaderNodeBump", in_Strength=0.9, in_Distance=1.2); g.link(g.math("MULTIPLY", (rh3, 0), far), 0, b2, "Height"); g.link(b, 0, b2, "Normal")
    # the woods' canopy: rounded crowns catching the light
    ch = g.math("MULTIPLY", (crown, "Fac"), wm); bw = g.node("ShaderNodeBump", in_Strength=1.0, in_Distance=7.0); g.link(ch, 0, bw, "Height"); g.link(b2, 0, bw, "Normal"); b2 = bw
    nh = g.mix((rmask, 0), (grit, "Result"), (nrc0, "Result")); bn = g.node("ShaderNodeBump", in_Strength=1.0, in_Distance=0.16); g.link(g.math("MULTIPLY", (nh, "Result"), (near, 0)), 0, bn, "Height"); g.link(b2, 0, bn, "Normal"); b2 = bn
    # leaf relief on the bushes only
    lh = g.math("MULTIPLY", (leaff, "Fac"), (bm, 0)); b3 = g.node("ShaderNodeBump", in_Strength=0.8, in_Distance=0.25); g.link(lh, 0, b3, "Height"); g.link(b2, 0, b3, "Normal")
    g.link(b3, 0, g.bsdf, "Normal")

def ashlar(mat):
    """Cyclopean masonry seen from far off: great irregular blocks (1-1.6 m), their joints held back so the
    wall reads as one weathered face, with rain streaks down it and a paler dusty foot."""
    g = G(mat); uv = g.uv(6.5)
    t, col = g.graded("ashlar", uv)
    mean = (*[lin(c) for c in ANCHOR["ashlar"]], 1)
    soft = g.mix(0.6, mean, (col, 0))
    tc = g.node("ShaderNodeTexCoord"); sm = g.node("ShaderNodeMapping"); sm.inputs["Scale"].default_value = (0.5, 0.5, 0.05); g.link(tc, "Object", sm, "Vector")
    st = g.node("ShaderNodeTexNoise", in_Scale=1.0, in_Detail=3.0); g.link(sm, 0, st, "Vector")
    s1 = g.math("SUBTRACT", (st, "Fac"), 0.5); s2 = g.math("MULTIPLY", (s1, 0), 0.5); s3 = g.math("ADD", (s2, 0), 1.0)
    streak = g.node("ShaderNodeVectorMath", operation="SCALE"); g.link(soft, "Result", streak, 0); g.link(s3, 0, streak, "Scale")
    c = macro(g, (streak, 0), 0.10)
    g.link(c, 0, g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.9
    n = g.image(SRC["ashlar"], "nor_gl", uv, data=True); nm = g.normal_map(n, 1.6); g.link(nm, 0, g.bsdf, "Normal")

def sea(mat):
    """Deep, dark, still water. A long swell from one quarter and a lesser one crossing it (wave bands
    bent by noise, 70 m and 31 m from crest to crest, relief only), no small chop at all, so the surface
    takes the sky in long soft lights instead of sparkling. Fresnel mirror held to SEA_MIRROR. Foam only
    where the generator's weight (R) says rock stands in the water, torn by noise; rivers share this."""
    g = G(mat); n = g.n; n.remove(g.bsdf); w = g.attr()
    foamn = g.world_noise(0.55, 5.0); fedge = g.math("ADD", (w, "Red"), (g.math("MULTIPLY", (g.math("SUBTRACT", (foamn, "Fac"), 0.5), 0), 0.9), 0))
    fr_ = g.node("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP"); fr_.inputs["From Min"].default_value = 0.42; fr_.inputs["From Max"].default_value = 0.72; g.link(fedge, 0, fr_, "Value")
    foam = g.math("MULTIPLY", (fr_, 0), (g.math("GREATER_THAN", (w, "Red"), 0.02), 0))
    bodyc = g.mix((g.math("MULTIPLY", (foam, 0), 0.8), 0), (*SEA_BODY, 1), (0.62, 0.66, 0.64, 1))
    body = g.node("ShaderNodeBsdfDiffuse"); g.link(bodyc, "Result", body, "Color")
    gl = g.node("ShaderNodeBsdfGlossy"); gl.inputs["Roughness"].default_value = 0.16
    tc = g.node("ShaderNodeTexCoord")
    def swell(length, turn, dist, strength):
        mp = g.node("ShaderNodeMapping"); mp.inputs["Rotation"].default_value = (0, 0, turn); g.link(tc, "Object", mp, "Vector")
        wv = g.node("ShaderNodeTexWave", wave_type="BANDS", bands_direction="X", wave_profile="SIN", in_Scale=0.314 / length, in_Distortion=dist, in_Detail=2.0)   # sin(20 * scale * x)
        wv.inputs["Detail Scale"].default_value = 0.4
        g.link(mp, 0, wv, "Vector"); return wv, strength
    s1, k1 = swell(70.0, 0.6, 2.2, 1.0); s2, k2 = swell(31.0, 1.9, 3.0, 0.4)
    hsum = g.math("ADD", (s1, "Fac"), (g.math("MULTIPLY", (s2, "Fac"), k2), 0))
    b1 = g.node("ShaderNodeBump", in_Strength=1.0, in_Distance=0.9); g.link(hsum, 0, b1, "Height")
    g.link(b1, 0, body, "Normal"); g.link(b1, 0, gl, "Normal")
    fr = g.node("ShaderNodeFresnel"); fr.inputs["IOR"].default_value = 1.33; g.link(b1, 0, fr, "Normal")
    k = g.math("MULTIPLY", (g.math("ADD", (fr, 0), 0.02), 0), SEA_MIRROR, clamp=True); k2_ = g.math("MULTIPLY", (k, 0), (g.math("SUBTRACT", 1.0, (foam, 0)), 0))
    mix = g.node("ShaderNodeMixShader"); g.link(k2_, 0, mix, 0); g.link(body, 0, mix, 1); g.link(gl, 0, mix, 2)
    g.link(mix, 0, g.out, "Surface")
    mat["aerial_length"] = HAZE_LENGTH_SEA
SEA_BODY = (0.010, 0.026, 0.034); SEA_MIRROR = 0.55   # dark, still water: about sRGB (34, 58, 66) seen from above

def aerial(mat, length=None, amount=1.0):
    """Aerial perspective in the shader: clear near, then toward the far air's colour with view distance."""
    length = mat.get("aerial_length", length or HAZE_LENGTH)
    nt = mat.node_tree; out = nt.nodes["Material Output"]; src = out.inputs["Surface"].links[0].from_socket
    cam = nt.nodes.new("ShaderNodeCameraData")
    c0 = nt.nodes.new("ShaderNodeMath"); c0.operation = "SUBTRACT"; nt.links.new(cam.outputs["View Distance"], c0.inputs[0]); c0.inputs[1].default_value = HAZE_CLEAR
    c1 = nt.nodes.new("ShaderNodeMath"); c1.operation = "MAXIMUM"; nt.links.new(c0.outputs[0], c1.inputs[0]); c1.inputs[1].default_value = 0.0
    d = nt.nodes.new("ShaderNodeMath"); d.operation = "DIVIDE"; nt.links.new(c1.outputs[0], d.inputs[0]); d.inputs[1].default_value = -length
    e = nt.nodes.new("ShaderNodeMath"); e.operation = "EXPONENT"; nt.links.new(d.outputs[0], e.inputs[0])
    f = nt.nodes.new("ShaderNodeMath"); f.operation = "SUBTRACT"; f.inputs[0].default_value = 1.0; nt.links.new(e.outputs[0], f.inputs[1])
    k = nt.nodes.new("ShaderNodeMath"); k.operation = "MULTIPLY"; k.use_clamp = True; nt.links.new(f.outputs[0], k.inputs[0]); k.inputs[1].default_value = amount
    em = nt.nodes.new("ShaderNodeEmission"); em.inputs["Color"].default_value = (*HAZE, 1); em.inputs["Strength"].default_value = AIR_STRENGTH
    mix = nt.nodes.new("ShaderNodeMixShader"); nt.links.new(k.outputs[0], mix.inputs[0]); nt.links.new(src, mix.inputs[1]); nt.links.new(em.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs["Surface"])
AIR_STRENGTH = 1.0

def apply(objs, far, paint=0.0):
    mats = {}
    def get(name, fn):
        if name not in mats:
            m = bpy.data.materials.new("look_" + name); m.use_nodes = True; fn(m); aerial(m); mats[name] = m
        return mats[name]
    table = {
        "wall": lambda m: wall(m),
        "roof": lambda m: roof(m),
        "timber": lambda m: timber(m),
        "door": lambda m: simple_scan(m, "door", 1.6, 0.8, 1.0, rot=1.5708),
        "stone": lambda m: stone(m),
        "thatch": lambda m: thatch(m),
        "ember": lambda m: ember(m),
        "ground": lambda m: ground(m),
        "turf": lambda m: turf(m),
        "interior": lambda m: flat(m, (14, 11, 9), 0.95),
        "pottery": lambda m: pottery(m),
        "basket": lambda m: basket(m),
        "linen": lambda m: linen(m),
        "bark": lambda m: bark(m),
        "leaf": lambda m: leaf(m),
        "grass": lambda m: grass(m),
        "reed": lambda m: flat(m, (170, 150, 104), 0.85),
        "ashlar": lambda m: ashlar(m),
        "land": lambda m: land(m),
        "sea": lambda m: sea(m),
        # the grand buildings (tools/lookdev/monument.py)
        "marble": lambda m: __import__("monument").marble(m),
        "paintred": lambda m: __import__("monument").paint(m, "paintred"),
        "paintochre": lambda m: __import__("monument").paint(m, "paintochre"),
        "paintblue": lambda m: __import__("monument").paint(m, "paintblue"),
        "band": lambda m: __import__("monument").paint(m, "band", 0.5),
        "tile": lambda m: __import__("monument").tile(m),
        "needle": lambda m: __import__("wild").needle(m),
        "broadleaf": lambda m: __import__("wild").broadleaf(m),
        "herb": lambda m: __import__("wild").herb(m),
        "moss": lambda m: __import__("wild").moss(m),
        "pinebark": lambda m: __import__("wild").pinebark(m), "pool": lambda m: __import__("wild").pool(m),
        "flower": lambda m: __import__("wild").flower(m),
        # roofs (tools/lookdev/roofs.py)
        "thatch": lambda m: __import__("roofs").thatch(m),
        "straw": lambda m: __import__("roofs").straw(m),
        "shingle": lambda m: __import__("roofs").shingle(m),
        "slab": lambda m: __import__("roofs").slab(m),
        "shake": lambda m: __import__("roofs").shake(m),
        **__import__("wonder").TABLE,   # the wonders (tools/lookdev/wonder.py)
    }
    for o in objs:
        key = o.name.split(".")[0]
        if key not in table: print("no look material for", key); continue
        o.data.materials.clear(); o.data.materials.append(get(key, table[key]))
