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

def _foliage(mat, kinds, under, old, rough=0.5, through=0.22, spec=0.4):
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
    back = g.mix(0.4, (sc, 0), _c(under))
    c3 = g.mix((geo, "Backfacing"), (sc, 0), (back, "Result"))
    g.link(c3, "Result", g.bsdf, "Base Color")
    g.bsdf.inputs["Roughness"].default_value = rough; g.bsdf.inputs["Specular IOR Level"].default_value = spec
    if through > 0: _translucent(g, (c3, "Result"), through)

def needle(mat):
    _foliage(mat, [((40, 62, 46), (66, 90, 62)), ((22, 38, 30), (40, 58, 42))], under=(52, 70, 54), old=(96, 84, 50), rough=0.68, through=0.06, spec=0.2)

def broadleaf(mat):
    # dark and leathery: no pale flash from the underside, a low dull sheen, almost no light through
    _foliage(mat, [((34, 46, 32), (56, 70, 46)), ((20, 38, 24), (40, 62, 36)), ((46, 74, 38), (80, 106, 52))],
             under=(70, 86, 60), old=(96, 84, 44), rough=0.62, through=0.08, spec=0.22)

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
