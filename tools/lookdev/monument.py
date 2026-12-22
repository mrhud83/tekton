"""Surfaces of the grand buildings (Civic.Monument.cs): warm marble, painted plaster in red, ochre and
blue, the cream painted band, fired roof tile. The same CC0 scans as the rest of the family, graded to
their own anchors; paint thins where the generator marks wear (weight B) and dust sits low (weight G).
"""
import look

ANCHOR = {"marble": (214, 200, 176), "paintred": (148, 60, 44), "paintochre": (194, 146, 72), "paintblue": (56, 78, 112),
          "band": (212, 190, 152), "tile": (158, 110, 84)}
SRC = {"marble": "rock_boulder_dry", "paintred": "grey_plaster_03", "paintochre": "grey_plaster_03", "paintblue": "grey_plaster_03",
       "band": "white_stucco_02", "tile": "mud_cracked_dry_riverbed_002"}
look.ANCHOR.update(ANCHOR); look.SRC.update(SRC)
GREY = {"thatch": 0.34, "marble": 0.66, "paintred": 0.3, "paintochre": 0.46, "paintblue": 0.24, "band": 0.6, "tile": 0.4}
lin = look.lin


def _finish(g, worn, wear_amt, dust_amt, lichen=0.3):
    """Wear shows the pale ground under the paint in blotches; dust and rain streaks over everything."""
    src = g.bsdf.inputs["Base Color"].links[0].from_socket; w = look._weights(g)
    blot = g.world_noise(2.3, 4.0); b1 = look._ramp(g, (blot, "Fac"), 0.48, 0.7)
    k0 = g.math("ADD", (w, "Blue"), 0.25); k1 = g.math("MULTIPLY", (b1, 0), (k0, 0)); k = g.math("MULTIPLY", (k1, 0), wear_amt, clamp=True)
    m = g.node("ShaderNodeMix", data_type="RGBA"); g.link(k, 0, m, "Factor"); g.l.new(src, m.inputs["A"]); m.inputs["B"].default_value = (*[lin(c) for c in worn], 1)
    d = g.math("MULTIPLY", (w, "Green"), dust_amt)
    m2 = g.mix((d, 0), (m, "Result"), (lin(180), lin(160), lin(132), 1))
    # lichen: grey-green and ochre crusts in patches, more of it low down and on stone left alone
    li = g.world_noise(0.9, 5.0); l1 = look._ramp(g, (li, "Fac"), 0.56, 0.72); l2 = g.math("MULTIPLY", (l1, 0), lichen)
    fine = g.world_noise(9.0, 3.0); l3 = g.math("MULTIPLY", (l2, 0), (look._ramp(g, (fine, "Fac"), 0.35, 0.6), 0))
    m3 = g.mix((l3, 0), (m2, "Result"), (lin(128), lin(128), lin(96), 1))
    g.link(m3, "Result", g.bsdf, "Base Color")
    return g


def marble(mat):
    """Warm, weathered marble or fine limestone: no polish, grey-brown staining in the hollows."""
    g = look.simple_scan(mat, "marble", 2.2, 0.8, 0.7, macro_amt=0.09)
    g.bsdf.inputs["Specular IOR Level"].default_value = 0.3
    return _finish(g, (176, 160, 138), 0.55, 0.4, 0.6)


def paint(mat, key, wear=0.8):
    g = look.simple_scan(mat, key, 1.6, 0.86, 0.9, macro_amt=0.1)
    g.bsdf.inputs["Specular IOR Level"].default_value = 0.2
    return _finish(g, (200, 184, 160), wear, 0.45)


def tile(mat):
    g = look.simple_scan(mat, "tile", 0.9, 0.88, 1.0, macro_amt=0.12)
    return _finish(g, (150, 120, 96), 0.7, 0.2, 0.7)


def thatch(mat):
    """Old thatch: grey-brown and weathered, darker in the wet hollows, moss in patches, combed down the slope."""
    g = look.G(mat)
    big = g.world_noise(0.6, 4.0); c1 = g.mix((big, "Fac"), (lin(104), lin(92), lin(76), 1), (lin(150), lin(134), lin(108), 1))
    moss = g.world_noise(0.35, 5.0); mk = look._ramp(g, (moss, "Fac"), 0.56, 0.68); fine = g.world_noise(14.0, 3.0)
    mk2 = g.math("MULTIPLY", (mk, 0), (look._ramp(g, (fine, "Fac"), 0.3, 0.6), 0))
    c2 = g.mix((mk2, 0), (c1, "Result"), (lin(92), lin(104), lin(62), 1))
    straw = look._obj_noise(g, 60.0, 4.0, (1, 1, 0.08), 0.6)
    c3 = g.mix((straw, "Fac"), (c2, "Result"), (0.55, 0.52, 0.48, 1), blend="MULTIPLY")
    m = g.mix(0.6, (c2, "Result"), (c3, "Result"))
    g.link(m, "Result", g.bsdf, "Base Color"); g.bsdf.inputs["Roughness"].default_value = 0.95; g.bsdf.inputs["Specular IOR Level"].default_value = 0.1
    b = g.node("ShaderNodeBump", in_Strength=0.9, in_Distance=0.05); g.link(straw, "Fac", b, "Height"); g.link(b, 0, g.bsdf, "Normal")
    return g
