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
    "color": (0.60, 0.645, 0.665), "glow": (0.98, 0.80, 0.60), "glow_power": 5.0, "glow_amount": 0.55,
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

def apply(rgb, pos, cover, eye, rays, to_sun, M=MIST, seed=7):
    """rgb (h,w,3) linear; pos (h,w,3) world hit points, z up; cover (h,w) 1 where something was hit;
    eye (3,); rays (h,w,3) unit view directions; to_sun (3,) unit. Returns the frame in mist."""
    import numpy as np
    h, w, _ = rgb.shape; eye = np.asarray(eye, "float32"); d = rays.reshape(-1, 3).astype("float32")
    hit = np.linalg.norm(pos.reshape(-1, 3) - eye, axis=1).astype("float32"); cov = cover.reshape(-1)
    dist = np.where(cov > 0.02, np.minimum(hit, M["far"]), M["far"])
    # even steps in log distance: close banks and far sea are sampled equally well
    n = M["steps"]; t0 = M["clear"]
    span = np.log(np.maximum(dist, t0 * 1.001) / t0); od = np.zeros(len(dist), "float32"); a = np.full(len(dist), t0, "float32")
    (sd, sh, ss), (dd, dh, ds) = M["sea"], M["drift"]
    for k in range(n):
        b = t0 * np.exp(span * (k + 1) / n); za, zb = eye[2] + d[:, 2] * a, eye[2] + d[:, 2] * b
        od += M["air"] * _layer(za, zb, 900.0)[0] * (b - a)
        lw, f = _layer(za, zb, sh); p = eye + d * (a + (b - a) * f)[:, None]; t = a + (b - a) * f
        od += sd * lw * (0.3 + 1.1 * _breaks(p, ss, 11, 0.25, 0.75)) * np.clip((t - 18) / 110, 0, 1) * (b - a)
        lw, f = _layer(za, zb, dh); near = (lw > 1e-3) & (a < 900)
        if near.any():
            t = (a + (b - a) * f)[near]; p = eye + d[near] * t[:, None]
            od[near] += dd * lw[near] * _breaks(p, ds, 23, 0.36, 0.72) * np.clip((t - 5) / 14, 0, 1) * (b - a)[near]
        a = b
    T = np.exp(-od)[:, None]
    s = np.clip(d @ np.asarray(to_sun, "float32"), 0, 1)[:, None] ** M["glow_power"] * M["glow_amount"]
    air = np.array(M["color"], "float32") * (1 - s) + np.array(M["glow"], "float32") * s
    return (rgb.reshape(-1, 3) * T + air * (1 - T)).reshape(h, w, 3)
