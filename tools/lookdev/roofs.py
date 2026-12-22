"""Roof surfaces (Thatching.cs): thatch laid in courses, its loose straw, driftwood shingle and stone slab.

The generator's roof UVs are x = metres along the eave, y = courses up the slope (whole numbers are the
course lines). Every course takes its own strip of the scan, so the scan never tiles and each course
ends in a shadowed butt line. Weights: R ridge, G damp at the eave (1 = cut straw ends), B tone
(thatch 0 fresh .. 0.8 old, 1 turf).
"""
import look

lin = look.lin


def _courses(g):
    tc = g.node("ShaderNodeTexCoord"); sep = g.node("ShaderNodeSeparateXYZ"); g.link(tc, "UV", sep, "Vector")
    k = g.math("FLOOR", (sep, "Y")); f = g.math("FRACT", (sep, "Y"))
    wn = g.node("ShaderNodeTexWhiteNoise", noise_dimensions="1D"); g.link(k, 0, wn, "W")
    ws = g.node("ShaderNodeSeparateColor"); g.link(wn, "Color", ws, "Color")
    return sep, k, f, wn, ws


def _strip(g, sep, f, ws, uscale, vspan, v0, vrange):
    """Texture coordinates for one course: its own offset along, its own strip of the scan up the slope."""
    u = g.math("ADD", g_(g.math("MULTIPLY", (sep, "X"), uscale)), g_(g.math("MULTIPLY", (ws, "Red"), 7.0)))
    v = g.math("ADD", g_(g.math("MULTIPLY", (f, 0), vspan)), g_(g.math("ADD", g_(g.math("MULTIPLY", (ws, "Green"), vrange)), v0)))
    c = g.node("ShaderNodeCombineXYZ"); g.link(u, 0, c, "X"); g.link(v, 0, c, "Y"); return c


def g_(m): return (m, 0)


def _mul(g, fac, src, col):
    return g.mix(fac if isinstance(fac, (int, float)) else (fac, 0), src, col, blend="MULTIPLY")


def _north(g):
    geo = g.node("ShaderNodeNewGeometry"); s = g.node("ShaderNodeSeparateXYZ"); g.link(geo, "Normal", s, "Vector")
    return look._ramp(g, (s, "Y"), 0.0, 0.5)


def thatch(mat):
    look._key("thatch", "reed_roof_03", (146, 128, 98))
    g = look.G(mat); w = look._weights(g); sep, k, f, wn, ws = _courses(g)
    uv = _strip(g, sep, f, ws, 0.34, 0.17, 0.05, 0.44)
    t, col = g.graded("thatch", uv)
    # fresh straw is gold; old thatch has gone grey-brown and dark
    old = g.math("MULTIPLY", (w, "Blue"), 1.25, clamp=True)
    c = _mul(g, 1.0, (col, 0), (1.22, 1.1, 0.8, 1))
    c2 = _mul(g, 1.0, (col, 0), (0.7, 0.69, 0.68, 1))
    c = g.mix((old, 0), (c, "Result"), (c2, "Result"))
    # a newer, paler patch where the roof was mended
    pn = g.world_noise(0.45, 2.0); patch = look._ramp(g, (pn, "Fac"), 0.64, 0.66)
    c = g.mix(g_(g.math("MULTIPLY", (patch, "Result"), 0.5)), (c, "Result"), (lin(188), lin(164), lin(112), 1))
    # each course its own value; the top of a course lies in the shadow of the butts above it
    cv = g.math("ADD", g_(g.math("MULTIPLY", (wn, "Value"), 0.3)), 0.82)
    sc = g.node("ShaderNodeVectorMath", operation="SCALE"); g.link(c, "Result", sc, 0); g.link(cv, 0, sc, "Scale")
    sh = look._ramp(g, (f, 0), 0.72, 1.0); c = _mul(g, g.math("MULTIPLY", (sh, "Result"), 0.8), (sc, 0), (0.3, 0.27, 0.24, 1))
    butt = look._ramp(g, (f, 0), 0.1, 0.0); c = g.mix(g_(g.math("MULTIPLY", (butt, "Result"), 0.3)), (c, "Result"), (lin(170), lin(150), lin(112), 1))
    # damp darkens the eave; rain streaks run down the slope
    damp = g.math("MULTIPLY", (w, "Green"), 0.7); c = _mul(g, damp, (c, "Result"), (0.6, 0.55, 0.48, 1))
    sn = g.node("ShaderNodeTexNoise", in_Scale=1.0, in_Detail=3.0); smp = g.node("ShaderNodeMapping"); smp.inputs["Scale"].default_value = (1.6, 0.12, 1)
    tc = g.node("ShaderNodeTexCoord"); g.link(tc, "UV", smp, "Vector"); g.link(smp, 0, sn, "Vector")
    c = _mul(g, g.math("MULTIPLY", (look._ramp(g, (sn, "Fac"), 0.5, 0.75), "Result"), 0.45), (c, "Result"), (0.62, 0.58, 0.52, 1))
    # moss and lichen: on the shaded side, along the ridge, more on old roofs
    north = _north(g); mn = g.world_noise(1.9, 5.0); fine = g.world_noise(38.0, 3.0)
    thr = g.math("SUBTRACT", 0.74, g_(g.math("ADD", g_(g.math("MULTIPLY", (north, "Result"), 0.17)), g_(g.math("ADD", g_(g.math("MULTIPLY", (w, "Red"), 0.05)), g_(g.math("MULTIPLY", (w, "Blue"), 0.13)))))))
    mk = g.node("ShaderNodeMapRange", clamp=True); g.link(mn, "Fac", mk, "Value"); g.link(thr, 0, mk, "From Min"); g.link(g.math("ADD", (thr, 0), 0.05), 0, mk, "From Max")
    mk2 = g.math("MULTIPLY", (mk, "Result"), g_(g.math("ADD", g_(g.math("MULTIPLY", (look._ramp(g, (fine, "Fac"), 0.3, 0.6), "Result"), 0.7)), 0.3)))
    mc = g.mix((fine, "Fac"), (lin(58), lin(72), lin(36), 1), (lin(126), lin(132), lin(72), 1))
    c = g.mix(g_(g.math("MULTIPLY", (mk2, 0), 0.9)), (c, "Result"), (mc, "Result"))
    # cut ends at the eave: thousands of straw ends, pale tubes and dark gaps
    ends = g.node("ShaderNodeTexVoronoi", feature="F1", in_Scale=230.0); g.link(tc, "Object", ends, "Vector")
    ec = g.mix((look._ramp(g, (ends, "Distance"), 0.25, 0.6), "Result"), (lin(150), lin(128), lin(92), 1), (lin(38), lin(31), lin(24), 1))
    layer = g.node("ShaderNodeTexNoise", in_Scale=2.0, in_Detail=3.0); lmp = g.node("ShaderNodeMapping"); lmp.inputs["Scale"].default_value = (0.3, 0.3, 9.0)
    g.link(tc, "Object", lmp, "Vector"); g.link(lmp, 0, layer, "Vector")
    ec = _mul(g, g.math("MULTIPLY", (look._ramp(g, (layer, "Fac"), 0.4, 0.7), "Result"), 0.6), (ec, "Result"), (0.5, 0.46, 0.4, 1))
    ec = _mul(g, old, (ec, "Result"), (0.72, 0.7, 0.68, 1))
    cut = g.math("GREATER_THAN", (w, "Green"), 0.9)
    c = g.mix((cut, 0), (c, "Result"), (ec, "Result"))
    # turf: living sod, dry at the crown, in flower
    turf = g.math("GREATER_THAN", (w, "Blue"), 0.95); tn = g.world_noise(1.1, 4.0)
    tcol = g.mix((look._ramp(g, (tn, "Fac"), 0.35, 0.7), "Result"), (lin(84), lin(98), lin(50), 1), (lin(160), lin(146), lin(92), 1))
    tcol = g.mix((fine, "Fac"), (tcol, "Result"), (lin(64), lin(80), lin(40), 1))
    fl = g.node("ShaderNodeTexVoronoi", feature="F1", in_Scale=26.0); g.link(tc, "Object", fl, "Vector")
    fpatch = look._ramp(g, (g.world_noise(0.8, 2.0), "Fac"), 0.5, 0.6)
    fdot = g.math("MULTIPLY", (look._ramp(g, (fl, "Distance"), 0.11, 0.07), "Result"), (fpatch, "Result"))
    fcol = g.mix((look._ramp(g, (fl, "Color"), 0.3, 0.7), "Result"), (lin(232), lin(226), lin(200), 1), (lin(214), lin(178), lin(60), 1))
    tcol = g.mix((fdot, 0), (tcol, "Result"), (fcol, "Result"))
    earth = g.mix((cut, 0), (tcol, "Result"), (lin(66), lin(52), lin(40), 1))
    c = g.mix((turf, 0), (c, "Result"), (earth, "Result"))
    cm = look.macro(g, (c, "Result"), 0.08)
    g.link(cm, 0, g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.92; g.bsdf.inputs["Specular IOR Level"].default_value = 0.12
    n = g.image(look.SRC["thatch"], "nor_gl", uv, data=True); nm = g.normal_map(n, 1.5)
    saw = g.math("SUBTRACT", 1.0, (f, 0)); nt = g.math("MULTIPLY", (saw, 0), g_(g.math("SUBTRACT", 1.0, (turf, 0))))
    b1 = g.node("ShaderNodeBump", in_Strength=0.8, in_Distance=0.05); g.link(nt, 0, b1, "Height"); g.link(nm, 0, b1, "Normal")
    b2 = g.node("ShaderNodeBump", in_Strength=0.7, in_Distance=0.03); g.link(fine, "Fac", b2, "Height"); g.link(b1, 0, b2, "Normal")
    g.link(b2, 0, g.bsdf, "Normal")
    return g


def straw(mat):
    """Loose stalks at eave, course and ridge. Weight R is each stalk's own shade, G its tip, B the roof's tone."""
    g = look.G(mat); w = look._weights(g)
    c = g.mix((w, "Red"), (lin(104), lin(90), lin(66), 1), (lin(204), lin(182), lin(134), 1))
    c = _mul(g, g.math("MULTIPLY", (w, "Blue"), 1.2, clamp=True), (c, "Result"), (0.66, 0.65, 0.64, 1))
    c = _mul(g, g.math("SUBTRACT", 1.0, (w, "Green")), (c, "Result"), (0.7, 0.66, 0.6, 1))
    g.link(c, "Result", g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.6; g.bsdf.inputs["Specular IOR Level"].default_value = 0.25
    look._translucent(g, (c, "Result"), 0.25)
    return g


def _pieces(g, sep, ws, width):
    """Boards or slabs along a course: each its own number, and the dark joint between two."""
    x = g.math("ADD", g_(g.math("MULTIPLY", (sep, "X"), 1.0 / width)), g_(g.math("MULTIPLY", (ws, "Blue"), 13.0)))
    wob = g.world_noise(3.0, 2.0); x = g.math("ADD", (x, 0), g_(g.math("MULTIPLY", (wob, "Fac"), 0.25)))
    i = g.math("FLOOR", (x, 0)); fx = g.math("FRACT", (x, 0))
    wn = g.node("ShaderNodeTexWhiteNoise", noise_dimensions="2D"); cb = g.node("ShaderNodeCombineXYZ"); g.link(i, 0, cb, "X"); g.link(ws, "Red", cb, "Y"); g.link(cb, 0, wn, "Vector")
    ps = g.node("ShaderNodeSeparateColor"); g.link(wn, "Color", ps, "Color")
    return fx, ps


def _laid(mat, key, width, uscale, vspan, joint, tint_lo, tint_hi, rough, normal, lichen, swap=False):
    g = look.G(mat); w = look._weights(g); sep, k, f, wn, ws = _courses(g)
    fx, ps = _pieces(g, sep, ws, width)
    u = g.math("ADD", g_(g.math("MULTIPLY", (sep, "X"), uscale)), g_(g.math("MULTIPLY", (ps, "Red"), 9.0)))
    v = g.math("ADD", g_(g.math("MULTIPLY", (f, 0), vspan)), g_(g.math("MULTIPLY", (ps, "Green"), 5.0)))
    uv = g.node("ShaderNodeCombineXYZ"); g.link(u, 0, uv, "Y" if swap else "X"); g.link(v, 0, uv, "X" if swap else "Y")   # swap: the scan's grain runs along its x
    t, col = g.graded(key, uv)
    c = g.mix((ps, "Blue"), tint_lo, tint_hi); c = g.mix(1.0, (col, 0), (c, "Result"), blend="MULTIPLY")
    gap = g.math("MAXIMUM", (look._ramp(g, (fx, 0), joint, 0.0), "Result"), (look._ramp(g, (fx, 0), 1 - joint, 1.0), "Result"))
    sh = g.math("MAXIMUM", (gap, 0), (look._ramp(g, (f, 0), 0.82, 1.0), "Result"))
    c = _mul(g, g.math("MULTIPLY", (sh, 0), 0.85), (c, "Result"), (0.22, 0.2, 0.18, 1))
    north = _north(g); ln = g.world_noise(1.3, 5.0); fine = g.world_noise(30.0, 3.0)
    lk = g.math("MULTIPLY", (look._ramp(g, (ln, "Fac"), 0.56, 0.64), "Result"), g_(g.math("MULTIPLY", (look._ramp(g, (fine, "Fac"), 0.3, 0.55), "Result"), lichen)))
    c = g.mix((lk, 0), (c, "Result"), (lin(150), lin(150), lin(112), 1))
    mn = g.world_noise(2.4, 5.0); thr = g.math("SUBTRACT", 0.72, g_(g.math("MULTIPLY", (north, "Result"), 0.16)))
    mk = g.node("ShaderNodeMapRange", clamp=True); g.link(mn, "Fac", mk, "Value"); g.link(thr, 0, mk, "From Min"); g.link(g.math("ADD", (thr, 0), 0.04), 0, mk, "From Max")
    c = g.mix(g_(g.math("MULTIPLY", (mk, "Result"), 0.8)), (c, "Result"), (lin(74), lin(86), lin(46), 1))
    cm = look.macro(g, (c, "Result"), 0.08)
    g.link(cm, 0, g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = rough; g.bsdf.inputs["Specular IOR Level"].default_value = 0.2
    n = g.image(look.SRC[key], "nor_gl", uv, data=True); nm = g.normal_map(n, normal)
    hgt = g.math("SUBTRACT", g_(g.math("SUBTRACT", 1.0, (f, 0))), (gap, 0))
    b1 = g.node("ShaderNodeBump", in_Strength=0.9, in_Distance=0.04); g.link(hgt, 0, b1, "Height"); g.link(nm, 0, b1, "Normal")
    g.link(b1, 0, g.bsdf, "Normal")
    return g


def shingle(mat):
    """Driftwood boards laid down the slope: silvered, split, each its own grey."""
    look._key("shingle", "weathered_planks", (126, 118, 106))
    return _laid(mat, "shingle", 0.12, 0.5, 0.45, 0.05, (0.62, 0.6, 0.58, 1), (1.25, 1.22, 1.16, 1), 0.85, 1.6, 0.35, swap=True)


def slab(mat):
    """Heavy split-stone slabs, lapped like scales, lichened."""
    look._key("slab", "lichen_rock", (96, 94, 88))
    return _laid(mat, "slab", 0.5, 0.45, 0.3, 0.035, (0.6, 0.6, 0.62, 1), (1.2, 1.15, 1.08, 1), 0.88, 1.4, 0.3)   # dark basalt flags


def shake(mat):
    """One split-wood shake or plank (Thatching.cs lays each as its own piece): grain along its length, silvered by
    weather, no two the same value; dark wet butt ends (G), moss creeping up from the laps. UV is metres: x across, y along."""
    look._key("shake", "weathered_planks", (112, 103, 90))
    g = look.G(mat); w = look._weights(g); tc = g.node("ShaderNodeTexCoord"); sep = g.node("ShaderNodeSeparateXYZ"); g.link(tc, "UV", sep, "Vector")
    uv = g.node("ShaderNodeCombineXYZ"); g.link(g.math("MULTIPLY", (sep, "Y"), 0.55), 0, uv, "X"); g.link(g.math("MULTIPLY", (sep, "X"), 0.8), 0, uv, "Y")      # the scan's grain runs along its x
    t, col = g.graded("shake", uv)
    tint = g.mix((w, "Red"), (0.62, 0.58, 0.52, 1), (1.42, 1.42, 1.40, 1)); c = g.mix(1.0, (col, 0), (tint, "Result"), blend="MULTIPLY")
    warm = g.math("FRACT", g_(g.math("MULTIPLY", (w, "Red"), 17.3))); c = g.mix(1.0, (c, "Result"), (g.mix((warm, 0), (1.12, 0.98, 0.82, 1), (0.96, 1.0, 1.04, 1)), "Result"), blend="MULTIPLY")
    # fine riven grain
    gn = g.node("ShaderNodeTexNoise", in_Scale=1.0, in_Detail=4.0); mp = g.node("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (170.0, 5.0, 1.0); g.link(tc, "UV", mp, "Vector"); g.link(mp, 0, gn, "Vector")
    c = _mul(g, g.math("MULTIPLY", (look._ramp(g, (gn, "Fac"), 0.62, 0.4), "Result"), 0.5), (c, "Result"), (0.5, 0.46, 0.42, 1))
    c = _mul(g, g.math("MULTIPLY", (w, "Green"), 0.8), (c, "Result"), (0.35, 0.31, 0.27, 1))
    north = _north(g); mn = g.world_noise(2.1, 5.0); fine = g.world_noise(34.0, 3.0); thr = g.math("SUBTRACT", 0.70, g_(g.math("MULTIPLY", (north, "Result"), 0.12)))
    mk = g.node("ShaderNodeMapRange", clamp=True); g.link(mn, "Fac", mk, "Value"); g.link(thr, 0, mk, "From Min"); g.link(g.math("ADD", (thr, 0), 0.08), 0, mk, "From Max")
    mk2 = g.math("MULTIPLY", (mk, "Result"), (look._ramp(g, (fine, "Fac"), 0.35, 0.6), "Result")); c = g.mix(g_(g.math("MULTIPLY", (mk2, 0), 0.8)), (c, "Result"), (lin(82), lin(90), lin(48), 1))
    cm = look.macro(g, (c, "Result"), 0.1); g.link(cm, 0, g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.82; g.bsdf.inputs["Specular IOR Level"].default_value = 0.25
    b = g.node("ShaderNodeBump", in_Strength=0.8, in_Distance=0.006); g.link(gn, "Fac", b, "Height"); g.link(b, 0, g.bsdf, "Normal")
    return g
