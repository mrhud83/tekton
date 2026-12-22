"""Surfaces of the wonders (Wonders.cs): the quiet magic of the place. Nothing here is bright. The two
lights (sea-pale in the standing stone, warm in the split boulder) are faint enough to vanish in sun and
are seen because of the mist and shade round them. Vertex weights are described on each generator.
"""
import look

lin = look.lin
ANCHOR = {"wonderstone": (124, 122, 114), "seamstone": (150, 140, 124)}
SRC = {"wonderstone": "rock_boulder_dry", "seamstone": "rock_boulder_dry"}
look.ANCHOR.update(ANCHOR); look.SRC.update(SRC)
GREY = {"wonderstone": 0.4, "seamstone": 0.5, "wonderwater": 0.08, "salt": 0.8, "scorch": 0.1, "hushgreen": 0.3, "petal": 0.8}
SEA_PALE = (0.62, 0.80, 0.84); WARM_WHITE = (1.0, 0.80, 0.56)
STONE_LIGHT = 0.3; SEAM_LIGHT = 2.2; WATER_LIGHT = 0.05


def _rgb(c): return (lin(c[0]), lin(c[1]), lin(c[2]), 1)


def _clear(g, fac):
    """Let the surface through where fac is 0 (keeps one output link for look.aerial)."""
    src = g.out.inputs[0].links[0].from_socket
    tr = g.node("ShaderNodeBsdfTransparent"); mx = g.node("ShaderNodeMixShader")
    g.link(fac[0], fac[1], mx, 0); g.link(tr, 0, mx, 1); g.l.new(src, mx.inputs[2]); g.link(mx, 0, g.out, 0)


def stone(mat, key, light, strength, veins=3.0):
    """Old weathered rock. Damp (weight G) darkens and smooths it; the light (weight R) sits in the stone's
    own grain, in soft veins and patches, never as an even glow."""
    g = look.simple_scan(mat, key, 1.3, 0.86, 1.0, macro_amt=0.1)
    w = look._weights(g); src = g.bsdf.inputs["Base Color"].links[0].from_socket
    damp = g.math("MULTIPLY", (w, "Green"), 0.5)
    m = g.node("ShaderNodeMix", data_type="RGBA", blend_type="MULTIPLY"); g.link(damp, 0, m, "Factor"); g.l.new(src, m.inputs["A"]); m.inputs["B"].default_value = (0.42, 0.45, 0.46, 1)
    # lichen: pale grey-green crusts on the dry upper stone
    li = g.world_noise(1.6, 5.0); l1 = look._ramp(g, (li, "Fac"), 0.56, 0.68); dry = g.math("SUBTRACT", 1.0, (w, "Green"))
    l2 = g.math("MULTIPLY", (l1, 0), (dry, 0)); l3 = g.math("MULTIPLY", (l2, 0), 0.55)
    m2 = g.mix((l3, 0), (m, "Result"), _rgb((150, 152, 124)))
    g.link(m2, "Result", g.bsdf, "Base Color")
    r0 = g.bsdf.inputs["Roughness"].links[0].from_socket; rs = g.math("MULTIPLY", (w, "Green"), 0.38); r1 = g.node("ShaderNodeMath", operation="SUBTRACT")
    g.l.new(r0, r1.inputs[0]); g.link(rs, 0, r1, 1); g.link(r1, 0, g.bsdf, "Roughness")
    v = g.world_noise(veins, 6.0); v1 = look._ramp(g, (v, "Fac"), 0.36, 0.7); big = g.world_noise(0.9, 2.0); v2 = look._ramp(g, (big, "Fac"), 0.3, 0.75)
    k0 = g.math("MULTIPLY", (v1, 0), (v2, 0)); k1 = g.math("ADD", (k0, 0), 0.12); k2 = g.math("POWER", (w, "Red"), 1.6)
    k = g.math("MULTIPLY", (k1, 0), (k2, 0)); e = g.math("MULTIPLY", (k, 0), strength)
    g.bsdf.inputs["Emission Color"].default_value = (*light, 1); g.link(e, 0, g.bsdf, "Emission Strength")
    return g


def water(mat):
    """Still, dark, clear water: a mirror for the mist, with the least sea-pale light toward its middle."""
    g = look.G(mat); w = look._weights(g)
    g.bsdf.inputs["Base Color"].default_value = (0.05, 0.10, 0.11, 1); g.bsdf.inputs["Roughness"].default_value = 0.02
    g.bsdf.inputs["IOR"].default_value = 1.33; g.bsdf.inputs["Specular IOR Level"].default_value = 0.6
    g.bsdf.inputs["Transmission Weight"].default_value = 0.55
    e = g.math("MULTIPLY", (w, "Red"), WATER_LIGHT)
    g.bsdf.inputs["Emission Color"].default_value = (*SEA_PALE, 1); g.link(e, 0, g.bsdf, "Emission Strength")
    return g


def salt(mat):
    """Pale salt crust: matt, faintly rose and grey in patches, light sinking a little way in, cracked
    like dried mud into plates, dusty where it meets the ground (weight G)."""
    g = look.G(mat); w = look._weights(g)
    tone = g.world_noise(2.4, 4.0); c0 = g.mix((look._ramp(g, (tone, "Fac"), 0.35, 0.7), 0), _rgb((224, 220, 212)), _rgb((232, 218, 206)))
    grey = g.world_noise(7.0, 3.0); c1 = g.mix((g.math("MULTIPLY", (look._ramp(g, (grey, "Fac"), 0.5, 0.8), 0), 0.5), 0), (c0, "Result"), _rgb((188, 186, 180)))
    tc = g.node("ShaderNodeTexCoord"); warp = g.node("ShaderNodeTexNoise", in_Scale=3.0, in_Detail=3.0)
    g.link(tc, "Object", warp, "Vector"); mixv = g.node("ShaderNodeMix", data_type="VECTOR"); mixv.inputs["Factor"].default_value = 0.06
    g.link(tc, "Object", mixv, "A"); g.link(warp, "Color", mixv, "B")
    vo = g.node("ShaderNodeTexVoronoi", feature="DISTANCE_TO_EDGE", in_Scale=17.0); g.link(mixv, "Result", vo, "Vector")
    crack = look._ramp(g, (vo, "Distance"), 0.035, 0.0)   # 1 in the crack
    c2 = g.mix((g.math("MULTIPLY", (crack, 0), 0.4), 0), (c1, "Result"), _rgb((150, 140, 128)))
    c3 = g.mix((g.math("MULTIPLY", (w, "Green"), 0.5), 0), (c2, "Result"), _rgb((176, 160, 136)))
    g.link(c3, "Result", g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.62
    g.bsdf.inputs["Subsurface Weight"].default_value = 0.35; g.bsdf.inputs["Subsurface Radius"].default_value = (0.03, 0.028, 0.024); g.bsdf.inputs["Subsurface Scale"].default_value = 1.0
    grain = g.world_noise(60.0, 3.0); h0 = g.math("MULTIPLY", (grain, "Fac"), 0.25); plate = g.math("MULTIPLY", (look._ramp(g, (vo, "Distance"), 0.0, 0.12), 0), 0.6)
    h = g.math("ADD", (h0, 0), (plate, 0)); bump = g.node("ShaderNodeBump", in_Strength=0.5, in_Distance=0.02)
    g.link(h, 0, bump, "Height"); g.link(bump, 0, g.bsdf, "Normal")
    return g


def scorch(mat):
    """A shadow burnt into plaster: warm brown-black, matt, uneven as a stain is; clear where weight R is 0."""
    g = look.G(mat); w = look._weights(g)
    n = g.world_noise(14.0, 4.0); c = g.mix((n, "Fac"), _rgb((44, 36, 32)), _rgb((70, 58, 50)))
    g.link(c, "Result", g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.95; g.bsdf.inputs["Specular IOR Level"].default_value = 0.05
    blot = g.world_noise(30.0, 3.0); b1 = look._ramp(g, (blot, "Fac"), 0.2, 0.6); b2 = g.math("MULTIPLY", (b1, 0), 0.3); b3 = g.math("ADD", (b2, 0), 0.62)
    a = g.math("MULTIPLY", (w, "Red"), (b3, 0), clamp=True)
    _clear(g, (a, 0)); return g


def green(mat):
    """Spring growth: a wet, living green the dry island does not have in summer. R cover, G tone, B tip."""
    g = look.G(mat); w = look._weights(g)
    c0 = g.mix((w, "Green"), _rgb((74, 104, 52)), _rgb((122, 138, 70)))
    c1 = g.mix((g.math("MULTIPLY", (w, "Blue"), 0.55), 0), (c0, "Result"), _rgb((158, 170, 96)))
    leafy = g.world_noise(90.0, 2.0); c2 = g.mix((g.math("MULTIPLY", (leafy, "Fac"), 0.45), 0), (c1, "Result"), _rgb((40, 78, 36)))
    g.link(c2, "Result", g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.5; g.bsdf.inputs["Specular IOR Level"].default_value = 0.3
    look._translucent(g, (c2, "Result"), 0.3)
    # the carpet breaks into leaf at its rim instead of ending in a drawn line
    br = g.world_noise(55.0, 2.0); b = g.math("ADD", (w, "Red"), (g.math("MULTIPLY", (g.math("SUBTRACT", (br, "Fac"), 0.5), 0), 0.9), 0))
    a = look._ramp(g, (b, 0), 0.5, 0.66)
    _clear(g, (a, 0)); return g


def petal(mat):
    """Small flowers: white, pale yellow, violet (weight R 0, 0.5, 1), a touch deeper at the heart (G)."""
    g = look.G(mat); w = look._weights(g)
    r = g.node("ShaderNodeValToRGB"); g.link(w, "Red", r, "Fac"); e = r.color_ramp.elements
    e[0].position = 0.2; e[0].color = _rgb((238, 234, 222)); e[1].position = 0.8; e[1].color = _rgb((146, 122, 190))
    mid = r.color_ramp.elements.new(0.5); mid.color = _rgb((232, 196, 84)); r.color_ramp.interpolation = "CONSTANT"
    e = r.color_ramp.elements; e[0].position = 0.0; e[1].position = 0.25; e[2].position = 0.75
    heart = g.math("SUBTRACT", 1.0, (w, "Green")); c = g.mix((g.math("MULTIPLY", (heart, 0), 0.5), 0), (r, "Color"), _rgb((206, 170, 70)))
    g.link(c, "Result", g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.6
    look._translucent(g, (c, "Result"), 0.35); return g


TABLE = {
    "wonderstone": lambda m: stone(m, "wonderstone", SEA_PALE, STONE_LIGHT),
    "seamstone": lambda m: stone(m, "seamstone", WARM_WHITE, SEAM_LIGHT, 5.0),
    "wonderwater": water, "salt": salt, "scorch": scorch, "hushgreen": green, "petal": petal,
}
