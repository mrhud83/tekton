"""The painted and ink finish as a screen pass: the look-development version of the pass Unity will run.
It goes over the finished photographic frame (after mist) and can be switched off; strength 0 returns the frame.

Works on the linear frame plus three buffers: world position, world normal, material id (buffers.py).
Everything hand-made in it (dab cells, wobble, line weight, grain, hatching) is a function of WORLD
position, so it sits on the surfaces and does not swim when the camera moves.

    PAINT  each pixel belongs to a brush dab: a cell of a jittered brick grid laid on the surface (the grid
           lies in the plane the normal faces most, long side level on walls). The pixel takes part of the
           colour the frame has at the middle of its dab, so colour gathers into dab-shaped pieces while
           the picture's own detail stays under it. Dabs are about `dab_px` on screen at any distance (two
           sizes an octave apart, cross-faded). More gathering in shade, less in light. Each dab carries a
           little more or less pigment, and a fine grain settles in the darks.
    INK    lines where the surface steps away (silhouette), folds (crease) or changes material. Found with
           four taps at a radius that swells and tapers along the line, from a point nudged by a slow wobble.
           Lines break up where the light is strong, fade with distance and go with the mist. Warm brown,
           laid as a stain, never black. A few hatch strokes in the deepest shade only.

Cost on a phone: pass 1, 5 taps of the depth/normal/id buffers and 2 noise taps, writes the line mask
(one 8-bit channel). Pass 2, 3 frame taps (pixel and two dab middles), 2 id/depth taps, 4 mask taps
(bilinear, so the line is smooth) and about 8 taps of a small RGBA 3D noise texture (each tap gives four
of the noise values used here). No loops, no blur. The two can be one pass with a harder line.
Materials come in three ink classes by id: firm (default), "rough" (bark, rubble: creases drawn faintly)
and "soft" (leaves, grass, reeds: painted but never lined). See docs/INK.md for the shader recipe.
"""
import math

INK = {
    "dab_px": 7.0, "dab_aspect": 1.6, "dab_mix": (0.6, 0.92),      # length on screen at 960 wide, length/width, gather in light / in shade
    "dab_load": 0.17, "dab_tint": 0.035, "dab_seam": (0.05, 0.10),
    "dab_bend": 1.5, "dab_edge": (0.5, 0.2), "dab_keep": (0.3, 0.6),      # bend of the grid in dabs; width of a dab's soft edge in light / in shade
    "grain": 0.05, "grain_size": 0.012,            # pigment per dab, grain depth, grain size in metres at 1 m
    "lift": (0.012, 0.009, 0.006),                                   # the darkest paint is never black
    "line": (0.125, 0.072, 0.042), "line_amount": 0.7, "line_px": 1.15,   # linear colour, opacity, mean half-width at 960 px wide
    "swell": 0.55, "swell_size": 0.7, "wobble_px": 1.2, "wobble_size": 1.1,
    "step": 0.045, "crease": 0.42, "material": 0.55,                 # how far a step must be (of distance), crease angle, weight of material edges
    "sun_break": (0.3, 1.0), "fade": 60.0, "mist_power": 1.5,      # luminance where lines start to break / are mostly gone, metres, power of the mist's transmittance
    "rough": (), "rough_crease": 0.3,                                # ids of bark and rubble: their many small folds are drawn faintly
    "soft": (),                                                      # ids of leaves, grass, reeds: no lines inside them, a faint outline only
    "hatch": 0.32, "hatch_shade": 0.035, "hatch_gap": 0.035, "hatch_far": 14.0,
}

def _noise(p, seed):
    import mist
    return mist._noise(p, seed)

def _hash(i, j, k):
    """0..1 from whole-number cell coordinates."""
    import numpy as np
    n = (i.astype(np.int64) * 73856093) ^ (j.astype(np.int64) * 19349663) ^ (np.int64(k) * 83492791)
    n = (n ^ (n >> 13)) * 1274126177
    return (((n ^ (n >> 16)) & 0xFFFF) / 65535.0).astype("float32")

def _take(a, y, x):
    import numpy as np
    h, w = a.shape[:2]
    return a[np.clip(np.rint(y), 0, h - 1).astype(np.int64), np.clip(np.rint(x), 0, w - 1).astype(np.int64)]

def _smooth(x, a, b):
    import numpy as np
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

def lines(pos, nrm, ident, cover, eye, lum, T=None, K=INK, seed=3):
    """Pass 1: the line mask (h, w) 0..1."""
    import numpy as np
    h, w = cover.shape; ys, xs = np.mgrid[0:h, 0:w].astype("float32"); P = pos.reshape(-1, 3)
    hit = cover > 0.5; dist = np.where(hit, np.linalg.norm(pos - np.asarray(eye, "float32"), axis=-1), 1e5).astype("float32")
    res = w / 960.0
    n1 = _noise(P / K["swell_size"], seed).reshape(h, w); n2 = _noise(P / (K["swell_size"] * 3.1) + 5.1, seed + 1).reshape(h, w)
    weight = np.clip(1 + K["swell"] * 2.2 * (0.6 * n1 + 0.4 * n2 - 0.5) * 2, 0.15, 2.2)         # swell and taper along the line
    r = K["line_px"] * res * weight
    wx = (_noise(P / K["wobble_size"] + 11.0, seed + 2).reshape(h, w) - 0.5) * 2 * K["wobble_px"] * res
    wy = (_noise(P / K["wobble_size"] + 23.0, seed + 3).reshape(h, w) - 0.5) * 2 * K["wobble_px"] * res
    cy, cx = ys + wy, xs + wx
    pc, nc, ic, dc, hc = _take(pos, cy, cx), _take(nrm, cy, cx), _take(ident, cy, cx), _take(dist, cy, cx), _take(hit, cy, cx)
    sil = np.zeros((h, w), "float32"); cre = np.zeros((h, w), "float32"); mat = np.zeros((h, w), "float32"); soft = np.isin(ic, K["soft"])
    for oy, ox in ((0, 1), (0, -1), (1, 0), (-1, 0)):
        y, x = cy + oy * r, cx + ox * r
        pn, nn, i_n, dn, hn = _take(pos, y, x), _take(nrm, y, x), _take(ident, y, x), _take(dist, y, x), _take(hit, y, x)
        firm = ~np.isin(i_n, K["soft"]); soft |= ~firm                    # nothing is drawn on or beside a leaf or a blade of grass
        # the neighbour lies behind this surface's own plane by more than `step` of the distance: a silhouette,
        # drawn on the near side only so the line is one line and sits on the thing itself
        behind = np.where(hn, -np.einsum("ijk,ijk->ij", nc, pn - pc), 1e4) / np.maximum(dc, 0.5)
        sil = np.maximum(sil, _smooth(behind, K["step"] * 0.5, K["step"]) * (dn > dc) * firm)
        same = hn & (np.abs(dn - dc) < 0.03 * dc + 0.02)
        cre = np.maximum(cre, _smooth(1 - np.einsum("ijk,ijk->ij", nc, nn), K["crease"] * 0.6, K["crease"]) * same)
        mat = np.maximum(mat, ((i_n != ic) & hn & (i_n < ic) & firm).astype("float32"))
    cre = cre * np.where(np.isin(ic, K["rough"]), K["rough_crease"], 0.8)
    edge = np.where(soft, 0.0, np.maximum(np.maximum(sil, cre), mat * K["material"])) * hc
    # broken where the light is strong: the bright side keeps only the heavy parts of the line
    sun = _smooth(lum, *K["sun_break"]); keep = _smooth(weight, 0.3 + 0.8 * sun, 0.7 + 0.8 * sun)
    edge *= (1 - 0.35 * sun) * np.maximum(keep, 0.0) * np.clip(weight, 0.5, 1.25)
    edge *= np.exp(-dc / K["fade"])
    if T is not None: edge *= np.clip(T, 0, 1) ** K["mist_power"]
    return edge.astype("float32")

def _dabs(rgb, pos, nrm, ident, hit, dist, pix, level, K, seed):
    """Colour at the middle of each pixel's dab, for dabs of size 2^level, and each dab's pigment load."""
    import numpy as np
    h, w = hit.shape; ys, xs = np.mgrid[0:h, 0:w].astype("float32")
    size = (2.0 ** level).astype("float32") * 0.01; L, W = size, size / K["dab_aspect"]
    a = np.abs(nrm); up = (a[..., 2] >= a[..., 0]) & (a[..., 2] >= a[..., 1]); ex = (a[..., 0] > a[..., 1]) & ~up
    # the plane the surface faces most: ground (x, y); a wall facing east/west (y, z); facing north/south (x, z)
    iu = np.where(up, 0, np.where(ex, 1, 0)); iv = np.where(up, 1, 2)
    gy, gx = np.gradient(pos, axis=(0, 1))                                # ddx, ddy of world position
    pu = np.take_along_axis(pos, iu[..., None], -1)[..., 0]; pv = np.take_along_axis(pos, iv[..., None], -1)[..., 0]
    P = pos.reshape(-1, 3) / size.reshape(-1, 1)
    # the grid is bent by noise about as large as a dab, so no dab has a straight side or a square corner
    Q = P * np.array([1.0, 1.0, 1.0], "float32") * 1.15
    v = pv / W + (_noise(Q, seed + 40).reshape(h, w) - 0.5) * K["dab_bend"] + (_noise(Q * 0.31 + 9.1, seed + 42).reshape(h, w) - 0.5) * 2.0; row = np.floor(v)
    u = pu / L + _hash(row, level, seed) * 7.0 + (_noise(Q + 3.3, seed + 41).reshape(h, w) - 0.5) * K["dab_bend"]; col = np.floor(u)
    fu, fv = u - col, v - row; rim = np.minimum(np.minimum(fu, 1 - fu), np.minimum(fv, 1 - fv)) * 2      # 0 at the dab's edge, 1 in its middle
    du, dv = (col + 0.5 - u) * L, (row + 0.5 - v) * W                      # to the dab's middle, metres in the plane
    # the same step on screen, from the position derivatives (2 x 2 solve)
    a11, a12 = np.take_along_axis(gx, iu[..., None], -1)[..., 0], np.take_along_axis(gy, iu[..., None], -1)[..., 0]
    a21, a22 = np.take_along_axis(gx, iv[..., None], -1)[..., 0], np.take_along_axis(gy, iv[..., None], -1)[..., 0]
    det = a11 * a22 - a12 * a21; ok = np.abs(det) > 1e-12; det = np.where(ok, det, 1)
    sx, sy = (du * a22 - a12 * dv) / det, (a11 * dv - a21 * du) / det
    lim = K["dab_px"] * 1.6 * w / 960.0; m = np.sqrt(sx * sx + sy * sy); ok &= (m < lim * 3) & hit
    s = np.minimum(1, lim / np.maximum(m, 1e-6)); sx, sy = sx * s, sy * s
    c = _take(rgb, ys + sy, xs + sx); ok &= (_take(ident, ys + sy, xs + sx) == ident) & (np.abs(_take(dist, ys + sy, xs + sx) - dist) < 0.06 * dist + 0.05)
    return np.where(ok[..., None], c, rgb), np.where(hit, _hash(col, row, seed + 9), 0.5), rim

def apply(rgb, pos, nrm, ident, cover, eye, fov, T=None, strength=1.0, K=INK, seed=3, parts=("paint", "ink")):
    """rgb (h,w,3) linear, after mist; pos, nrm (h,w,3) world, z up; ident (h,w) whole numbers; cover (h,w);
    eye (3,); fov vertical, degrees; T (h,w) the mist's transmittance or None. Returns the finished frame."""
    import numpy as np
    if strength <= 0: return rgb
    h, w, _ = rgb.shape; hit = cover > 0.5; eye = np.asarray(eye, "float32")
    pos = np.where(hit[..., None], pos, 0).astype("float32"); P = pos.reshape(-1, 3)
    dist = np.where(hit, np.linalg.norm(pos - eye, axis=-1), 1e5).astype("float32")
    lum = rgb @ np.array([0.2126, 0.7152, 0.0722], "float32")
    out = rgb.astype("float32")
    pix = dist * (2 * math.tan(math.radians(fov) / 2) / h)                # metres one pixel covers
    facing = np.abs(np.einsum("ijk,ijk->ij", nrm, (pos - eye) / np.maximum(dist, 1e-3)[..., None]))
    pix = pix / np.sqrt(np.clip(facing, 0.12, 1))                          # larger dabs on ground seen at a slant, so they do not shrink to threads
    if "paint" in parts:
        lv = np.log2(np.maximum(pix * K["dab_px"] * (w / 960.0), 1e-4) / 0.01); l0 = np.floor(lv); f = _smooth(lv - l0, 0.3, 0.7)
        c0, g0, k0 = _dabs(out, pos, nrm, ident, hit, dist, pix, l0, K, seed); c1, g1, k1 = _dabs(out, pos, nrm, ident, hit, dist, pix, l0 + 1, K, seed)
        dab = c0 + (c1 - c0) * f[..., None]; load = g0 + (g1 - g0) * f; rim = k0 + (k1 - k0) * f
        shade = 1 - _smooth(lum, 0.04, 0.45)                              # soft in light, firmer in shade
        k = (K["dab_mix"][0] + (K["dab_mix"][1] - K["dab_mix"][0]) * shade) * strength * hit
        edge = _smooth(rim, 0.0, K["dab_edge"][0] + (K["dab_edge"][1] - K["dab_edge"][0]) * shade)       # a dab's edge: soft in light, firmer in shade
        air = np.clip(T, 0, 1) if T is not None else 1.0                  # in mist the paint goes soft with the air
        ld = dab @ np.array([0.2126, 0.7152, 0.0722], "float32")
        keep = 1 - _smooth(np.abs(ld - lum) / (np.maximum(ld, lum) + 0.02), *K["dab_keep"])                # a dab never carries colour across a strong edge
        k = k * edge * air * keep
        out = out + (dab - out) * k[..., None]
        amt = strength * hit * air
        out = out * (1 + K["dab_load"] * (load - 0.5) * 2 * edge * amt)[..., None]
        tint = (((load * 7.31) % 1.0) - 0.5) * 2 * K["dab_tint"] * edge * amt                               # some dabs a little warmer, some cooler
        out = out * (1 + tint[..., None] * np.array([1.0, 0.15, -1.0], "float32"))
        out = out * (1 - (K["dab_seam"][0] + (K["dab_seam"][1] - K["dab_seam"][0]) * shade) * (1 - _smooth(rim, 0.0, 0.3)) * amt)[..., None]   # pigment gathers where dabs meet
        # grain: pigment settles in the surface's small hollows; stronger in the darks, anchored at two sizes
        gs = K["grain_size"] * (2.0 ** np.floor(np.log2(np.maximum(dist, 0.5)))).reshape(-1, 1)
        gf = (np.log2(np.maximum(dist, 0.5)) % 1.0)
        g = _noise(P / gs, seed + 60).reshape(h, w) * (1 - gf) + _noise(P / (gs * 2), seed + 60).reshape(h, w) * gf
        out = out * (1 - K["grain"] * strength * (0.5 + shade) * (g - 0.45) * 2 * hit)[..., None]
        out = out + np.array(K["lift"], "float32") * strength * shade[..., None]
    if "ink" in parts:
        a = lines(pos, nrm, ident, cover, eye, lum, T, K, seed)
        # pass 2 reads the mask with four bilinear taps: a small tent, so the line has a soft edge
        p = np.pad(a, 1, mode="edge"); a = (p[1:-1, 1:-1] * 4 + p[:-2, 1:-1] + p[2:, 1:-1] + p[1:-1, :-2] + p[1:-1, 2:]) / 8 * 1.25
        # hatching: a few strokes across the deepest shade, close by only
        Kh = K["hatch_gap"]; q = (pos[..., 0] * 0.62 + pos[..., 1] * 0.48 + pos[..., 2] * 0.62) / Kh + (_noise(P / 0.25, seed + 70).reshape(h, w) - 0.5) * 3
        stroke = _smooth(np.abs((q % 1.0) - 0.5), 0.36, 0.47) * _smooth(_noise(P / 0.11 + 2.0, seed + 71).reshape(h, w), 0.35, 0.6)
        patch = _smooth(_noise(P / 0.9, seed + 72).reshape(h, w), 0.55, 0.72)
        hatch = stroke * patch * (1 - _smooth(lum, K["hatch_shade"] * 0.5, K["hatch_shade"])) * np.exp(-dist / K["hatch_far"]) * hit * K["hatch"]
        if T is not None: hatch = hatch * np.clip(T, 0, 1) ** K["mist_power"]
        a = np.clip(np.maximum(a * K["line_amount"], hatch) * strength, 0, 0.9)[..., None]
        line = np.array(K["line"], "float32")
        out = out * (1 - a) + (line * (0.4 + 0.6 * np.sqrt(np.maximum(out, 0)))) * a      # a stain: the ground shows through, never black
    return out
