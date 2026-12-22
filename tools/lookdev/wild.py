"""Surfaces of the wild growth (Trees.cs, Overgrowth.cs): needles, broad leaves, herbs, moss, small flowers.
All procedural colour on real leaf geometry, no textures. Vertex weights (the "Color" attribute):
  needle     R per-leaf random   G age   B kind (0 pine: deep blue-green, 1 cypress: near-black green)
  broadleaf  R per-leaf random   G age   B kind (0 evergreen oak, 0.5 ivy, 1 fig)
  herb       R random            G age   B kind (0 fern, 0.5 thyme, 1 grey herbs and thistle)
  moss       R random            G damp
  flower     R random            B kind (0 cream petals, 1 mauve)
Leaves show a paler underside where the ray meets the back face, and pass a little light.
"""
import look
from look import G, lin, _translucent

def _c(rgb): return (lin(rgb[0]), lin(rgb[1]), lin(rgb[2]), 1)

def _foliage(mat, kinds, under, old, rough=0.5, through=0.22, spec=0.4, young=None):
    """kinds: list of (dark, light) sRGB pairs spread evenly over weight B from 0 to 1."""
    g = G(mat); w = g.attr(); geo = g.node("ShaderNodeNewGeometry")
    cols = [g.mix((w, "Red"), _c(d), _c(l)) for d, l in kinds]
    col = cols[0]; n = len(cols)
    for i in range(1, n):
        f = g.math("SUBTRACT", (w, "Blue"), (i - 1) / (n - 1)); f2 = g.math("MULTIPLY", (f, 0), float(n - 1), clamp=True)
        col = g.mix((f2, 0), (col, "Result"), (cols[i], "Result"))
    age = g.math("MULTIPLY", (w, "Green"), 0.55)
    c2 = g.mix((age, 0), (col, "Result"), _c(old))
    # drifts of tone across a crown or a wall, so a mass of leaves is never one flat green
    nz = g.world_noise(0.9, 3.0); k = g.math("SUBTRACT", (nz, "Fac"), 0.5); k2 = g.math("MULTIPLY", (k, 0), 0.5); k3 = g.math("ADD", (k2, 0), 1.0)
    sc = g.node("ShaderNodeVectorMath", operation="SCALE"); g.link(c2, "Result", sc, 0); g.link(k3, 0, sc, "Scale")
    if young:   # a few new leaves, paler and yellower, among the old
        y1 = g.math("SUBTRACT", (w, "Red"), 0.84); y2 = g.math("MULTIPLY", (y1, 0), 9.0, clamp=True); y3 = g.math("MULTIPLY", (y2, 0), 0.8)
        ym = g.mix((y3, 0), (sc, 0), _c(young)); sc = ym; so = "Result"
    else: so = 0
    back = g.mix(0.4, (sc, so), _c(under))
    c3 = g.mix((geo, "Backfacing"), (sc, so), (back, "Result"))
    g.link(c3, "Result", g.bsdf, "Base Color")
    g.bsdf.inputs["Roughness"].default_value = rough; g.bsdf.inputs["Specular IOR Level"].default_value = spec
    if through > 0: _translucent(g, (c3, "Result"), through)

def needle(mat):
    # pine needles are a light, warm green and thin enough to glow against the sky; cypress stays deep
    _foliage(mat, [((50, 74, 44), (98, 120, 66)), ((30, 50, 36), (58, 78, 50))], under=(70, 90, 60), old=(120, 100, 56), rough=0.6, through=0.2, spec=0.25)

def broadleaf(mat):
    # dark and leathery: no pale flash from the underside, a low dull sheen, almost no light through
    _foliage(mat, [((38, 54, 34), (62, 80, 48)), ((34, 64, 34), (66, 100, 50)), ((46, 74, 38), (80, 106, 52))],
             under=(84, 104, 66), old=(110, 96, 48), rough=0.5, through=0.14, spec=0.3, young=(128, 156, 70))

def herb(mat):
    _foliage(mat, [((52, 92, 44), (96, 132, 64)), ((70, 92, 62), (108, 122, 86)), ((126, 138, 118), (164, 172, 150))],
             under=(104, 122, 88), old=(140, 122, 78), rough=0.68, through=0.14, spec=0.2)

def moss(mat):
    g = G(mat); w = g.attr()
    c = g.mix((w, "Red"), _c((58, 82, 34)), _c((104, 124, 50)))
    c2 = g.mix((w, "Green"), _c((122, 118, 62)), (c, "Result"))          # dry moss goes olive-gold, damp moss stays deep
    nz = g.world_noise(260.0, 2.0)
    k = g.math("MULTIPLY", (nz, "Fac"), 0.6); k2 = g.math("ADD", (k, 0), 0.7)
    sc = g.node("ShaderNodeVectorMath", operation="SCALE"); g.link(c2, "Result", sc, 0); g.link(k2, 0, sc, "Scale")
    g.link(sc, 0, g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.95; g.bsdf.inputs["Specular IOR Level"].default_value = 0.1
    b = g.node("ShaderNodeBump", in_Strength=0.6, in_Distance=0.004); g.link(nz, "Fac", b, "Height"); g.link(b, 0, g.bsdf, "Normal")
    g.bsdf.inputs["Sheen Weight"].default_value = 0.4

def flower(mat):
    g = G(mat); w = g.attr()
    a = g.mix((w, "Red"), _c((236, 230, 206)), _c((250, 246, 232)))
    b = g.mix((w, "Red"), _c((150, 124, 170)), _c((186, 164, 200)))
    c = g.mix((w, "Blue"), (a, "Result"), (b, "Result"))
    g.link(c, "Result", g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.7
    _translucent(g, (c, "Result"), 0.35)

def pinebark(mat):
    """The great pine's bark: a deeply plated bark scan with real relief (displacement on the dense bole and bump
    everywhere), fissures near black, plates warm red-grey with lichen in patches, moss creeping up from the foot
    (weight G) and dead wood bleached silver and smooth (weight B)."""
    import os, bpy
    asset = next((a for a in ("bark_brown_02", "bark_platanus", look.BARK_SCAN) if os.path.isdir(os.path.join(look.CACHE, a, look.RES))), look.SRC["bark"])
    look.SRC["pinebark"] = asset; look.ANCHOR["pinebark"] = (118, 98, 82)
    g = G(mat); w = g.attr(); uv = g.uv(1.0)
    _, col = g.graded("pinebark", uv)
    hgt = g.image(asset, "disp", uv, data=True)
    f1 = g.math("SUBTRACT", (hgt, "Color"), 0.22); f2 = g.math("MULTIPLY", (f1, 0), 3.2, clamp=True); f3 = g.math("MULTIPLY", (f2, 0), 0.8); f4 = g.math("ADD", (f3, 0), 0.2)
    sc = g.node("ShaderNodeVectorMath", operation="SCALE"); g.link(col, 0, sc, 0); g.link(f4, 0, sc, "Scale")
    patch = g.world_noise(0.8, 4.0); pm = g.math("SUBTRACT", (patch, "Fac"), 0.5); pm2 = g.math("MULTIPLY", (pm, 0), 3.0, clamp=True); pm3 = g.math("MULTIPLY", (pm2, 0), (f2, 0)); pm4 = g.math("MULTIPLY", (pm3, 0), 0.5)
    c1 = g.mix((pm4, 0), (sc, 0), _c((150, 152, 128)))                       # grey-green lichen on the plate faces
    mn = g.world_noise(2.3, 4.0); m1 = g.math("MULTIPLY", (w, "Green"), 1.6); m2 = g.math("ADD", (m1, 0), (mn, "Fac")); m3 = g.math("SUBTRACT", (m2, 0), 0.95); m4 = g.math("MULTIPLY", (m3, 0), 3.0, clamp=True); m5 = g.math("MULTIPLY", (m4, 0), 0.85)
    c2 = g.mix((m5, 0), (c1, "Result"), _c((66, 84, 40)))                    # moss at the foot
    grain = g.world_noise(9.0, 3.0); gr = g.mix((grain, "Fac"), _c((128, 124, 114)), _c((176, 172, 160)))
    dead = g.math("MULTIPLY", (w, "Blue"), 1.25, clamp=True)
    c3 = g.mix((dead, 0), (c2, "Result"), (gr, "Result"))
    g.link(c3, "Result", g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.9; g.bsdf.inputs["Specular IOR Level"].default_value = 0.2
    live = g.math("SUBTRACT", 1.0, (dead, 0)); hh = g.math("MULTIPLY", (hgt, "Color"), (live, 0))
    n = g.image(asset, "nor_gl", uv, data=True); nm = g.normal_map(n, 1.2)
    b = g.node("ShaderNodeBump", in_Strength=1.0, in_Distance=0.05); g.link(hh, 0, b, "Height"); g.link(nm, 0, b, "Normal")
    g.link(b, 0, g.bsdf, "Normal")
    d = g.node("ShaderNodeDisplacement"); d.inputs["Midlevel"].default_value = 0.5; d.inputs["Scale"].default_value = 0.045
    g.link(hh, 0, d, "Height"); g.link(d, 0, g.out, "Displacement")
    try: mat.displacement_method = "BOTH"
    except Exception: pass

def pool(mat):
    """Standing rain in a hollow: still, dark, peat-stained, a mirror for the sky."""
    g = G(mat)
    g.bsdf.inputs["Base Color"].default_value = (0.012, 0.012, 0.010, 1); g.bsdf.inputs["Roughness"].default_value = 0.025
    g.bsdf.inputs["Specular IOR Level"].default_value = 0.6
