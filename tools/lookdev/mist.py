"""Mist as a screen pass: the look-development version of the pass Unity will run.

Works on the finished linear frame and a frame of world positions. Along each pixel's view ray it adds
up three layers of water in the air (heights in metres above the street, which is 0):

    air     thin everywhere, so distance always pales
    sea     thick at the water, gone by the height of the crag's walls: tall things stand out of it
    drift   banks a few metres deep that lie in hollows and wander into the town's edges

Each layer is density * exp(-height / depth); the last two are broken up by slow 3D noise so nothing
forms an even sheet. The mist takes the sky's light, warmer and brighter towards the sun.
"""
import math

MIST = {
    "color": (0.60, 0.645, 0.665), "glow": (0.98, 0.80, 0.60), "glow_power": 5.0, "glow_amount": 0.55, "glow_base": 0.0,
    "air": 1 / 3800.0,
    "sea": (1 / 170.0, 34.0, 170.0),          # density at height 0, depth, size of the breaks
    "drift": (1 / 38.0, 2.6, 24.0),
    "far": 14000.0, "steps": 36, "clear": 5.0,  # the first metres before the eye stay clear
}

def _noise(p, seed):
    """Value noise 0..1 on (n, 3) positions, cheap enough for a whole frame."""
    import numpy as np
    i = np.floor(p).astype(np.int64); f = (p - i).astype("float32"); f = f * f * (3 - 2 * f)
    def h(dx, dy, dz):
        k = (i[:, 0] + dx) * 73856093 ^ (i[:, 1] + dy) * 19349663 ^ (i[:, 2] + dz) * 83492791 ^ seed
        k = (k ^ (k >> 13)) * 1274126177; return (((k ^ (k >> 16)) & 0xFFFF) / 65535.0).astype("float32")
    x, y, z = f[:, 0], f[:, 1], f[:, 2]
    def lerp(a, b, t): return a + (b - a) * t
    return lerp(lerp(lerp(h(0, 0, 0), h(1, 0, 0), x), lerp(h(0, 1, 0), h(1, 1, 0), x), y),
                lerp(lerp(h(0, 0, 1), h(1, 0, 1), x), lerp(h(0, 1, 1), h(1, 1, 1), x), y), z)

def _breaks(p, size, seed, lo, hi):
    import numpy as np
    n = 0.65 * _noise(p / np.array([size, size, size * 0.35], "float32"), seed) + 0.35 * _noise(p / np.array([size * 0.31, size * 0.31, size * 0.12], "float32") + 7.3, seed + 1)
    t = np.clip((n - lo) / (hi - lo), 0, 1); return t * t * (3 - 2 * t)

def _layer(za, zb, depth):
    """Mean of exp(-z / depth) over a straight segment from height za to zb (exact, so a ray that dives
    through a thin layer in one step is still right), and how far along the segment most of it lies."""
    import numpy as np
    ea, eb = np.exp(-np.clip(za, -12, 4000) / depth), np.exp(-np.clip(zb, -12, 4000) / depth); dz = (np.clip(zb, -12, 4000) - np.clip(za, -12, 4000)) / depth
    flat = np.abs(dz) < 1e-3; m = np.where(flat, (ea + eb) / 2, (ea - eb) / np.where(flat, 1, dz))
    return m.astype("float32"), np.where(flat, 0.5, np.clip(np.log(np.maximum(2 / (ea + eb), 1e-9)) * depth - np.clip(za, -12, 4000), None, None) / np.where(flat, 1, dz * depth)).clip(0, 1).astype("float32")

CLOUD_TILE, CLOUD_HEIGHT = 900.0, 420.0

def cloud_gaps(cover, seed=3, n=512):
    """A tiling (n, n) map of how much sun comes through the cloud: soft-edged gaps, 0 shade to 1 full sun.
    The same map shades the ground, lights the mist (so shafts and pools agree) and is one texture on a phone."""
    import numpy as np
    r = np.random.default_rng(seed); f = np.fft.fftfreq(n) * n; k = np.hypot(*np.meshgrid(f, f)); k[0, 0] = 1
    a = np.where((k >= 2) & (k < 60), k ** -1.75, 0); g = np.fft.ifft2(np.fft.fft2(r.standard_normal((n, n))) * a).real
    q = np.quantile(g, cover); w = g.std() * 0.32; t = np.clip((g - q + w) / (2 * w), 0, 1); return (t * t * (3 - 2 * t)).astype("float32")

def sun_through(p, to_sun, gaps, shift):
    """Sun reaching points p (n, 3) through the cloud map."""
    import numpy as np
    n = len(gaps); t = (CLOUD_HEIGHT - p[:, 2]) / to_sun[2]; u = (p[:, 0] + to_sun[0] * t - shift[0]) / CLOUD_TILE * n; v = (p[:, 1] + to_sun[1] * t - shift[1]) / CLOUD_TILE * n
    return gaps[np.floor(v).astype(np.int64) % n, np.floor(u).astype(np.int64) % n]

class SunShadow:
    """What the sun sees: along each sun ray, how near the sun the first solid thing is. centre (3,), right and
    up (3,) unit axes of the square seen, size in metres, first (n, n) = that thing's distance along to_sun
    (-1e9 for none). The engine's own shadow map does the same job on a phone."""
    def __init__(s, centre, right, up, to_sun, size, first): s.c, s.r, s.u, s.s, s.size, s.first, s.reach = centre, right, up, to_sun, size, first, size * 0.55
    def sees_sun(s, p):
        import numpy as np
        n = len(s.first); q = p - s.c; i = (q @ s.r / s.size + 0.5) * n; j = (0.5 - q @ s.u / s.size) * n
        ok = (i >= 0) & (i < n) & (j >= 0) & (j < n); out = np.ones(len(p), "float32"); ii, jj = i[ok].astype(int), j[ok].astype(int)
        out[ok] = (p[ok] @ s.s > s.first[jj, ii] - 0.3); return out

def collar(rgb, pos, cover, eye, rays, to_sun, peak, amount=0.85, seed=31):
    """The torn belt of cloud a great mountain wears on its shoulders. It lies on an upright sheet just before the
    mountain, so it crosses the slopes and runs a little way out into the sky on either side; nearer land stands before it."""
    import numpy as np
    h, w = cover.shape; eye = np.asarray(eye, "float32"); to = np.asarray(peak, "float32") - eye; far = float(np.hypot(to[0], to[1])); mid = np.arctan2(to[1], to[0]); d = rays.reshape(-1, 3).astype("float32")
    D = far * 0.78; flat = np.maximum(np.hypot(d[:, 0], d[:, 1]), 1e-4); az = np.arctan2(d[:, 1], d[:, 0]) - mid; az = (az + np.pi) % (2 * np.pi) - np.pi; z = d[:, 2] / flat * D; x = az * D
    dist = np.linalg.norm(pos.reshape(-1, 3) - eye, axis=-1); behind = np.where(cover.ravel() > 0.5, np.clip((dist - far * 0.45) / (far * 0.12), 0, 1), 1.0); top = float(to[2])
    use = (behind > 0) & (np.abs(x) < far * 0.62) & (z > top * 0.12) & (z < top * 0.85)
    if not use.any(): return rgb
    x, z, a = x[use], z[use], az[use]; q = np.stack([x / 900, z / 330, np.zeros(len(x))], -1).astype("float32")
    q[:, :2] += 0.5 * np.stack([_noise(q * 1.3 + 3, seed + 20), _noise(q * 1.3 + 13, seed + 21)], -1)
    def fbm(p): return sum(k * _noise(p * s + o, seed + i) for i, (k, s, o) in enumerate([(0.44, 1.0, 0), (0.25, 2.2, 5.1), (0.15, 4.9, 1.7), (0.09, 10.7, 8.8), (0.05, 23.0, 2.9), (0.02, 49.0, 6.1)]))
    n = fbm(q); line = top * (0.43 + 0.10 * (_noise(np.stack([x / 2300, x * 0, x * 0], -1) + 40, seed + 9) - 0.5)); wide = top * 0.13
    belt = np.exp(-((z - line) / np.where(z > line, wide * 1.25, wide * 0.7)) ** 2) * np.exp(-(a / 0.30) ** 4); c = np.clip((n * 0.9 + belt * 0.62 - 0.80) / 0.26, 0, 1); c = c * c * (3 - 2 * c) * amount * behind[use]
    s = np.asarray(to_sun, "float32"); right = np.sin(np.arctan2(s[1], s[0]) - mid); lit = np.clip((n - fbm(q + np.array([right * 0.12, 0.14, 0], "float32"))) * 4 + 0.6, 0, 1)[:, None]
    col = np.array([0.50, 0.57, 0.66], "float32") * (1 - lit) + np.array([1.0, 0.94, 0.86], "float32") * lit
    out = rgb.reshape(-1, 3).copy(); out[use] = out[use] * (1 - c[:, None]) + col * c[:, None]; return out.reshape(rgb.shape)

def heavy_sky(rgb, d, to_sun, seed=5, edge_sun=(1.5, 1.0, 0.58), disc=(1.0, 0.62, 0.32), light=1.0):
    """Torn cloud over the plain sky: dark bellies, edges lit towards the sun. d (n, 3) view directions."""
    import numpy as np
    up = np.maximum(d[:, 2], 0.02); q = np.stack([d[:, 0] / (up + 0.10), d[:, 1] / (up + 0.10), np.zeros(len(d))], -1).astype("float32")
    def fbm(q): return sum(a * _noise(q * s + o, seed + i) for i, (a, s, o) in enumerate([(0.5, 0.9, 0), (0.26, 2.1, 3.1), (0.14, 4.7, 9.7), (0.07, 10.3, 5.5), (0.03, 23.0, 2.2)]))
    q[:, 0] += 0.6 * _noise(q * 1.3 + 4, seed + 9); n = fbm(q); toward = np.array([to_sun[0], to_sun[1], 0.0], "float32"); lit = np.clip((n - fbm(q + toward * 0.10)) * 7 + 0.35, 0, 1)
    c = np.clip((n - 0.36) / 0.26, 0, 1); c = (c * c * (3 - 2 * c))[:, None] * np.clip(d[:, 2:3] * 9, 0, 1)
    s = np.clip(d @ np.asarray(to_sun, "float32"), 0, 1)[:, None]
    belly = np.array([0.115, 0.155, 0.18], "float32"); edge = np.array([0.62, 0.60, 0.55], "float32") * (1 - s ** 3) + np.array(edge_sun, "float32") * s ** 3
    belly, edge = belly * light, edge * light; sky = rgb + np.array(disc, "float32") * light * (0.55 * s ** 10 + 0.9 * s ** 90)
    return sky * (1 - c * 0.93) + (belly + (edge - belly) * (lit[:, None] ** 1.6) * (0.35 + 0.65 * s)) * c * 0.93

def fair_sky(rgb, d, to_sun, seed=17):
    """Fair weather: loose white cloud in broken banks, soft-edged, bright where the sun strikes, grey-blue beneath,
    with blue sky between and high thin streaks. d (n, 3) view directions."""
    import numpy as np
    up = np.maximum(d[:, 2], 0.015); q = np.stack([d[:, 0] / (up + 0.16), d[:, 1] / (up + 0.16), np.zeros(len(d))], -1).astype("float32")
    def fbm(q): return sum(a * _noise(q * s + o, seed + i) for i, (a, s, o) in enumerate([(0.46, 0.8, 0), (0.25, 1.9, 3.1), (0.14, 4.3, 9.7), (0.08, 9.6, 5.5), (0.045, 21.0, 2.2), (0.025, 46.0, 7.7)]))
    q[:, :2] += 0.35 * np.stack([_noise(q * 1.7 + 4, seed + 9), _noise(q * 1.7 + 11, seed + 10)], -1); n = fbm(q)
    toward = np.array([to_sun[0], to_sun[1], 0.0], "float32"); lit = np.clip((n - fbm(q + toward * 0.13)) * 5 + 0.55, 0, 1)[:, None]
    c = np.clip((n - 0.47) / 0.24, 0, 1); c = (c * c * (3 - 2 * c))[:, None] * np.clip(d[:, 2:3] * 7, 0, 1)
    wisp = np.clip((_noise(q * np.array([0.5, 2.6, 1], "float32") + 20, seed + 12) - 0.5) * 1.2, 0, 1)[:, None] * 0.22 * np.clip(d[:, 2:3] * 4, 0, 1)
    s = np.clip(d @ np.asarray(to_sun, "float32"), 0, 1)[:, None]; white = np.array([0.98, 0.93, 0.86], "float32") * (0.86 + 0.5 * s ** 3); under = np.array([0.42, 0.49, 0.58], "float32")
    sky = rgb + np.array([1.0, 0.88, 0.68], "float32") * (0.18 * s ** 6 + 0.8 * s ** 300); sky = sky * (1 - wisp) + white * wisp
    return sky * (1 - 0.9 * c) + (under + (white - under) * lit) * 0.9 * c

def apply(rgb, pos, cover, eye, rays, to_sun, *a, **kw):
    """The mist, with near edges against distant land given each distance's own mist for its own share."""
    import numpy as np
    near, far, t, mixed = _rims(pos, cover, eye)
    if not mixed.any(): return _apply_sky(rgb, pos, cover, eye, rays, to_sun, *a, **kw)
    m = mixed[..., None]; one = _apply_sky(rgb, np.where(m, near, pos), cover, eye, rays, to_sun, *a, **kw); two = _apply_sky(rgb, np.where(m, far, pos), cover, eye, rays, to_sun, *a, **kw)
    return np.where(m, one * t[..., None] + two * (1 - t[..., None]), one)

def _apply_sky(rgb, pos, cover, eye, rays, to_sun, *a, **kw):
    """_apply, with clean edges: a pixel half leaf and half sky gets the leaf's mist and the sky's mist, each
    for its own share. One mist for both leaves a speckled, glowing rim round every tree and roof."""
    import numpy as np
    # looking down there is no sky: a hole there is only a ray lost among many leaves, so it stands on the ground
    down = (rays[..., 2] < -0.08) & (cover < 0.996)
    if down.any():
        ground = np.asarray(eye, "float32") + rays * (max(1.0, float(eye[2])) / np.maximum(-rays[..., 2], 0.08))[..., None]
        pos = np.where((down & (cover < 0.05))[..., None], ground, pos).astype("float32"); cover = np.where(down, 1.0, cover).astype("float32")
    edge = (cover > 0.004) & (cover < 0.996); solid = np.where(cover > 0.004, 1.0, 0.0).astype("float32"); own = rgb
    if not edge.any() or not (cover <= 0.004).any(): return _apply(rgb, pos, solid, eye, rays, to_sun, *a, **kw)
    # what the plain sky was behind those pixels: a smooth function of direction, fitted where only sky is seen
    def terms(d): x, y, z = d[..., 0], d[..., 1], d[..., 2]; return np.stack([np.ones_like(x), x, y, z, x * x, y * y, x * y, x * z, y * z], -1)
    sky = cover <= 0.004; A = terms(rays[sky])[::7]; k, *_ = np.linalg.lstsq(A.astype("float64"), rgb[sky][::7].astype("float64"), rcond=None); behind = np.maximum(terms(rays) @ k, 0).astype("float32")
    c = cover[..., None]; own = np.where(edge[..., None], np.clip((rgb - (1 - c) * behind) / np.maximum(c, 0.12), 0, np.maximum(rgb, 0)), rgb).astype("float32")
    out = _apply(own, pos, solid, eye, rays, to_sun, *a, **kw)
    h, w = cover.shape; half = _apply(behind[::2, ::2], pos[::2, ::2], np.zeros_like(cover[::2, ::2]), eye, rays[::2, ::2], to_sun, *a, **kw)
    far = np.repeat(np.repeat(half, 2, 0), 2, 1)[:h, :w]
    return np.where(edge[..., None], out * c + far * (1 - c), out)

def _rims(pos, cover, eye):
    """Pixels holding a near edge and distant land at once have a position averaged between the two, which is nowhere.
    Returns the near and the far position beside each, and the near one's share (1 where the pixel is honest)."""
    import numpy as np
    d = np.where(cover > 0.004, np.linalg.norm(pos - np.asarray(eye, "float32"), axis=-1), np.nan); h, w = d.shape
    lo, hi, pl, ph = d.copy(), d.copy(), pos.copy(), pos.copy()
    for dy in range(-2, 3):
        for dx in range(-2, 3):
            yy = np.clip(np.arange(h) + dy, 0, h - 1)[:, None]; xx = np.clip(np.arange(w) + dx, 0, w - 1)[None]; e, q = d[yy, xx], pos[yy, xx]
            m = e < lo; lo[m] = e[m]; pl[m] = q[m]; m = e > hi; hi[m] = e[m]; ph[m] = q[m]
    mixed = (hi > lo * 1.6) & (hi > lo + 6) & (d > lo * 1.12) & (d < hi * 0.97)
    return pl, ph, np.where(mixed, np.clip((hi - d) / np.maximum(hi - lo, 1e-3), 0, 1), 1.0).astype("float32"), mixed

def _apply(rgb, pos, cover, eye, rays, to_sun, M=MIST, seed=7, gaps=None, shift=(0, 0), clouds=False, shadow=None, hearths=(), lamps=()):
    """rgb (h,w,3) linear; pos (h,w,3) world hit points, z up; cover (h,w) 1 where something was hit;
    eye (3,); rays (h,w,3) unit view directions; to_sun (3,) unit. Returns the frame in mist."""
    import numpy as np
    h, w, _ = rgb.shape; eye = np.asarray(eye, "float32"); d = rays.reshape(-1, 3).astype("float32")
    hit = np.linalg.norm(pos.reshape(-1, 3) - eye, axis=1).astype("float32"); cov = cover.reshape(-1)
    dist = np.where(cov > 0.02, np.minimum(hit, M["far"]), M["far"])
    # even steps in log distance: close banks and far sea are sampled equally well
    n = M["steps"]; t0 = M["clear"]
    span = np.log(np.maximum(dist, t0 * 1.001) / t0); T = np.ones(len(dist), "float32"); lit = np.zeros(len(dist), "float32"); full = np.zeros(len(dist), "float32"); a = np.full(len(dist), t0, "float32")
    (sd, sh, ss), (dd, dh, ds) = M["sea"], M["drift"]
    yy, xx = np.mgrid[0:h, 0:w]; jit = ((52.9829189 * ((0.06711056 * xx + 0.00583715 * yy) % 1)) % 1).reshape(-1).astype("float32")
    for k in range(n):
        b = t0 * np.exp(span * (k + 1) / n); za, zb = eye[2] + d[:, 2] * a, eye[2] + d[:, 2] * b
        od = M["air"] * _layer(za, zb, 900.0)[0] * (b - a); mid = eye + d * ((a + b) / 2)[:, None]
        lw, f = _layer(za, zb, sh); p = eye + d * (a + (b - a) * f)[:, None]; t = a + (b - a) * f
        od += sd * lw * (0.3 + 1.1 * _breaks(p, ss, 11, 0.25, 0.75)) * np.clip((t - 12) / 70, 0, 1) * (b - a)
        lw, f = _layer(za, zb, dh); near = (lw > 1e-3) & (a < 900)
        if near.any():
            t = (a + (b - a) * f)[near]; p = eye + d[near] * t[:, None]
            od[near] += dd * lw[near] * _breaks(p, ds, 23, 0.36, 0.72) * np.clip((t - 5) / 14, 0, 1) * (b - a)[near]
        step = T * (1 - np.exp(-od)); T *= np.exp(-od); full += step
        g = sun_through(mid, to_sun, gaps, shift) if gaps is not None else np.ones(len(dist), "float32")
        if shadow is not None and k and a.min() < shadow.reach:   # walls and trees throw shadows through the mist
            g = g * (0.35 + 0.65 * sum(shadow.sees_sun(eye + d * (a + (b - a) * ((j + jit) / 3 % 1))[:, None]) for j in range(3)) / 3)      # mist scatters light into its own shadows: a shaft never has a hard dark side
        lit += step * g; a = b
    if shadow is not None:   # the jitter's grain goes, the shafts stay: a small blur of how sunlit each ray's mist is
        q = (lit / np.maximum(full, 1e-6)).reshape(h, w); r = max(2, w // 130)
        for ax in (0, 1):
            pad = np.pad(q, [(r + 1, r) if i == ax else (0, 0) for i in (0, 1)], mode="edge"); c = np.cumsum(pad, axis=ax, dtype="float64"); m = 2 * r + 1
            q = ((c[m:, :] - c[:-m, :]) if ax == 0 else (c[:, m:] - c[:, :-m])) / m
        lit = (q.reshape(-1) * full).astype("float32")
    T = T[:, None]; full = full[:, None]; lit = lit[:, None]
    s = np.clip(d @ np.asarray(to_sun, "float32"), 0, 1)[:, None] ** M["glow_power"] * M["glow_amount"] + M["glow_base"]
    air = np.array(M["color"], "float32") * (full - lit * np.minimum(s, 1)) + np.array(M["glow"], "float32") * s * lit
    base = rgb.reshape(-1, 3)
    if clouds == "fair": base = np.where(cov[:, None] < 0.999, base * cov[:, None] + fair_sky(base, d, to_sun) * (1 - cov[:, None]), base)
    elif clouds: base = np.where(cov[:, None] < 0.999, base * cov[:, None] + heavy_sky(base, d, to_sun, edge_sun=M.get("sky_edge", (1.5, 1.0, 0.58)), disc=M.get("sky_sun", (1.0, 0.62, 0.32)), light=M.get("sky_light", 1.0)) * (1 - cov[:, None]), base)
    out = base * T + air
    for lamp in lamps:
        if np.hypot(lamp["flame"][0] - eye[0], lamp["flame"][1] - eye[1]) < 140: out = _spill(out, lamp, eye, d, np.where(cov > 0.5, hit, 400.0), M)
    for i, h0 in enumerate(hearths):
        if np.hypot(h0[0] - eye[0], h0[1] - eye[1]) < 160: out = _smoke(out, h0, eye, d, np.where(cov > 0.5, hit, 1e6), to_sun, M, i, gaps, shift)
    return out.reshape(h, w, 3)

def _spill(rgb, lamp, eye, d, hit, M, steps=22):
    """Firelight in the fog: the light that gets out through a doorway, and only that. Each view ray is walked
    through the space in front of the door; a point is lit if the line from the flames to it passes the opening
    (soft-edged, because flames are not a point), and gets light by the square of its distance."""
    import numpy as np
    f, c, n = (np.asarray(lamp[k], "float32") for k in ("flame", "door", "out")); hw, hh = lamp["half"]; side = np.array([-n[1], n[0], 0], "float32")
    m = np.clip(d @ (c - eye), 0, None); t0, t1 = np.maximum(m - 9, 0.3), np.minimum(np.minimum(m + 9, hit), 60.0); go = np.nonzero((t1 > t0) & (np.linalg.norm(eye + d * m[:, None] - c, axis=1) < 9))[0]
    if not len(go): return rgb
    dg, a, b = d[go], t0[go], t1[go]; total = np.zeros(len(go), "float32"); depth = float((c - f) @ n); step = (b - a) / steps
    air0 = M["drift"][0] * 0.45 + M["sea"][0] * 0.5
    for k in range(steps):
        p = eye + dg * (a + step * (k + 0.5))[:, None]; q = p - f; along = q @ n; s = depth / np.maximum(along, 1e-3); at = f + q * s[:, None] - c     # where the light crossed the plane of the door
        soft = 0.05 + 0.10 * np.clip(along / depth - 1, 0, 3); ou, ov = np.abs(at @ side), np.abs(at[:, 2])
        w = np.clip((hw - ou) / soft + 0.5, 0, 1) * np.clip((hh - ov) / soft + 0.5, 0, 1) * (along > depth)
        w = np.where((along <= depth) & (along > -1.5) & (np.abs(q @ side) < 1.6), 1.0, w)       # smoke and steam in the room itself
        total += w * step / (np.sum(q * q, axis=1) + 0.05) * np.exp(-np.maximum(p[:, 2], 0) / (2 * M["drift"][1]))
    out = rgb.copy(); out[go] += (lamp["strength"] * 1.15 * air0 * total * np.exp(-np.linalg.norm(c - eye) * air0 * 0.5))[:, None] * np.array(lamp["color"], "float32"); return out

def _smoke(rgb, at, eye, d, hit, to_sun, M, i, gaps, shift):
    """A thin thread of hearth smoke: rises, leans with a breath of wind, widens, breaks up and is gone by 14 m.
    One closest-approach per ray, so it costs a phone one small transparent quad."""
    import numpy as np
    at = np.asarray(at, "float32"); wind = np.array([0.55, 0.32], "float32"); flat = np.maximum((d[:, :2] ** 2).sum(1), 1e-6); s = np.full(len(d), 2.0, "float32")
    def axis(s): 
        k = wind * (np.maximum(s, 0) ** 1.35)[:, None] * 0.42; curl = 0.05 * np.maximum(s, 0)
        return at[:2] + k + np.stack([np.sin(s * 0.9 + i * 2.1) * curl, np.cos(s * 0.7 + i) * curl], -1)
    for _ in range(5):
        t = ((axis(s) - eye[:2]) * d[:, :2]).sum(1) / flat; s = np.clip(eye[2] + d[:, 2] * t - at[2], -1, 16).astype("float32")
    p = eye + d * t[:, None]; off = np.hypot(*(p[:, :2] - axis(s)).T); r = 0.12 + 0.07 * np.maximum(s, 0)
    ok = (t > 1) & (t < hit + 0.2) & (s > 0) & (s < 15.9) & (off < 3 * r)
    if not ok.any(): return rgb
    q = p[ok]; q[:, 2] -= 1.7 * i; so, ro = s[ok], r[ok]
    n = 0.6 * _noise(q / np.array([0.5, 0.5, 0.9], "float32"), 71 + i) + 0.4 * _noise(q / np.array([0.17, 0.17, 0.3], "float32"), 97 + i)
    a = 1 - np.exp(-0.8 * np.exp(-(off[ok] / ro) ** 2) * np.clip(n * 2.3 - 0.55, 0, 1.4) * (0.13 / ro) ** 0.55 * np.clip(so / 0.5, 0, 1) * np.clip((9.5 - so) / 8, 0, 1) ** 1.5)
    a = (a * np.exp(-t[ok] / 180.0))[:, None]; g = (sun_through(p[ok], to_sun, gaps, shift) if gaps is not None else np.ones(ok.sum()))[:, None]
    c = np.clip(d[ok] @ np.asarray(to_sun, "float32"), 0, 1)[:, None]
    col = np.array(M["color"], "float32") * 1.1 + np.array(M["glow"], "float32") * (0.18 + 0.55 * c ** 3) * g
    out = rgb.copy(); out[ok] = rgb[ok] * (1 - a) + col * a; return out
