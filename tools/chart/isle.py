"""The shape of the player's own island, and how a pen draws it: a drowned crater, broken on one side, with a great cone
standing in the water and the town on the broad shore below. Everything here is made by rule from the houses' places."""
import math, numpy as np
from numba import njit
from scipy.ndimage import distance_transform_edt, gaussian_filter as gauss, label
from chart import seeded, fbm

G = 8
MOUTH = (400, 165)                # the crater's half width, and its half depth as we see it
TALL = 1330                       # how high its lip stands


def spine(pts, n=60):
    p = np.array(pts, float); s = np.concatenate([[0], np.cumsum(np.hypot(*(p[1:, :2] - p[:-1, :2]).T))]); u = np.linspace(0, s[-1], n); from scipy.interpolate import PchipInterpolator as I
    return np.stack([I(s, p[:, k])(u) for k in range(p.shape[1])], 1)


def lip(a):
    """How the crater's edge rises and breaks as one goes round it: high at the back, torn low in front."""
    return 62 * np.sin(3 * a + 1.0) + 40 * np.sin(5 * a + 2.6) + 26 * np.sin(11 * a) + 17 * np.sin(23 * a + 1) - 95 * np.clip(np.sin(a), -.6, 1)


def on_cone(cone, a, t):
    """A place on the ground of the cone: round it by a, down it by t."""
    return cone['cx'] + (MOUTH[0] + (cone['R'] - MOUTH[0]) * t) * math.cos(a), cone['cy'] + (MOUTH[1] + (cone['R'] - MOUTH[1]) * t) * math.sin(a)


def shape(W, H, seed, outline, houses, erode, town, cone):
    """The height of the land, in sheet units, on a grid of G; below nought is water. outline: the island's own shore as the
    Great Chart draws it, one value a sheet unit wide; houses: where no crag may rise; town: the sheet height where the plain begins."""
    nx, ny = W // G, H // G; gy, gx = np.mgrid[0:ny, 0:nx].astype(np.float64) * G; r = seeded(seed, 'isle'); N = lambda c, o=5, g=.55: fbm(r, (ny, nx), c, o, g).astype(np.float64) - .5
    n1, n2, n3 = N(60), N(24), N(9, 4); land = gauss(outline, 1.2) + .30 * n3 + .22 * n2 * (np.abs(gauss(outline, 3) - .5) < .4) > .5; lb, _ = label(land); sz = np.bincount(lb.ravel()); land &= sz[lb] > 14; lb, _ = label(~land); sz = np.bincount(lb.ravel()); land |= (lb > 0) & (sz[lb] < 40)
    n4, n5 = N(26, 3), N(13, 3); ridge = np.clip(np.abs(n4) * 2.6 + np.abs(n5) * 1.0, 0, .8)       # sharp crests, round gullies
    cx, cy, R = cone; core = np.hypot(gx - cx, gy - cy) < R * 1.16; core &= land; inn = distance_transform_edt(land) * G
    m = np.zeros((ny, nx))
    for x, y in houses: m[min(ny - 1, max(0, int(y / G))), min(nx - 1, max(0, int(x / G)))] = 1
    near = distance_transform_edt(m < 1) * G; wall = land & ~core       # the crater's broken wall, highest where it is broadest
    up = 330 * np.clip((inn - 8) / 175, 0, 1) ** .85 * (1.1 - 1.35 * ridge + .5 * n2) * np.clip((town - gy) / 330 + .35, 0, 1) * np.clip((near - 110) / 230, 0, 1) * (wall > 0)
    rim = up; dx, dy = gx - cx, gy - cy; lo, hi = np.zeros_like(up) - .6, np.ones_like(up) * 1.6      # the wall is drawn peak by peak; the cone is shaped here
    for _ in range(18):                                           # t runs from the lip, nought, to the shore, one
        t = (lo + hi) / 2; out = (dx / np.maximum(MOUTH[0] + (R - MOUTH[0]) * t, 1)) ** 2 + (dy / np.maximum(MOUTH[1] + (R - MOUTH[1]) * t, 1)) ** 2 > 1; lo, hi = np.where(out, t, lo), np.where(out, hi, t)
    th = np.arctan2(dy / MOUTH[1], dx / MOUTH[0]); t1 = np.clip(t * (1 + .26 * n1 + .14 * n2), -.3, 1.2); fl = np.zeros_like(up)
    for a, b, c in ((6, 1.0, 1.2), (11, .7, 4.0), (19, .40, 2.2), (37, .2, .4)): fl += b * (1 - np.abs(np.sin(a * th / 2 + c + 4 * n1 + 2.0 * n2 + t * 1.1)) ** .7 * 1.5)      # buttresses running down from the lip
    k = (TALL + lip(th)) * (np.clip(1 - np.clip(t1, 0, 1), 0, 1) ** 1.32 * .93 + .07 * (t1 < 1)) * (1 + .30 * np.clip(fl, -.9, 1.1) * np.clip(t * 4, 0, 1) * np.clip(1.15 - t, 0, 1)); k = np.where(core, k * np.clip(inn / 36, 0, 1), 0)
    e = np.where(land, k + 3 + 60 * n3 * np.clip(k / 200, 0, 1) + 90 * n2 * np.clip(k / 300, 0, 1) * np.clip(t * 6, 0, 1), -1.0); e = np.where(land & (t < 0), np.maximum(3, k - 330 * np.clip(-t * 4, 0, 1)), e)
    e = np.where(land & (k < 1), 3.0, e)
    return e, dict(rim=rim, cx=float(cx), cy=float(cy), R=float(R))


@njit(cache=True)
def project(e, G, H, W, step):
    """For every point of the sheet, which piece of ground is seen there; and for every piece whether it is seen at all."""
    ny, nx = e.shape; seen = np.zeros((ny, nx), np.uint8); top = np.full(nx, 1e9); crest = np.zeros((ny, nx), np.uint8)
    for i in range(nx):
        t = 1e9
        for j in range(ny - 1, -1, -1):
            s = j * G - max(e[j, i], 0.0)
            if s < t + 1.5:
                seen[j, i] = 1
                if s < t: t = s
                if e[j, i] > 26:                       # the ground behind falls away out of sight: a skyline
                    best = 0.0
                    for q in range(1, 7):
                        if j - q < 0: break
                        best = max(best, (j * G - e[j, i]) and ((j - q) * G - max(e[j - q, i], 0.0)) - s)
                    fall = True
                    for q in range(1, 4):
                        if j - q >= 0 and (j - q) * G - max(e[j - q, i], 0.0) < s: fall = False
                    if fall and best > 5: crest[j, i] = 1
    return seen, crest


def draw(v, e, land):
    """Puts the mountains on the sheet v (a Chart): paper first, then a thin shade, the skylines, and strokes that run as water would."""
    H, W = e.shape[0] * G, e.shape[1] * G; r = seeded(v.seed, 'crag'); ny, nx = e.shape; es = gauss(e, 1.1); gyy, gxx = np.gradient(es, G); seen, crest = project(es, G, H, W, 1)
    P = lambda x, y: (x, y - max(0.0, float(samp(es, x, y)))); hi = es > 20
    # clean paper where the high ground stands before the sea
    for i in range(nx - 1):
        a = np.where(hi[:, i] & (seen[:, i] > 0))[0]
        if len(a):
            for g in np.split(a, np.where(np.diff(a) > 1)[0] + 1):
                pass
    L = lambda j, i: .5 + .9 * (gxx[j, i] * -.80 + gyy[j, i] * -.10) / math.sqrt(1 + gxx[j, i] ** 2 + gyy[j, i] ** 2)      # the light comes from the west
    shade = np.clip(.62 - (.5 + .9 * (gxx * -.80 * -1 + gyy * .25) / np.sqrt(1 + gxx ** 2 + gyy ** 2)), 0, 1)
    lit = .5 + .75 * (gxx * 1.0 + gyy * .15) / np.sqrt(1 + gxx ** 2 + gyy ** 2)               # climbing to the east faces west, and is light
    # skylines, linked from column to column
    used = np.zeros_like(crest); runs = []
    for i in range(nx):
        for j in np.where((crest[:, i] > 0) & (used[:, i] == 0))[0]:
            run = [(i, j)]; used[j, i] = 1; a, b = i, j
            while a + 1 < nx:
                s0 = b * G - es[b, a]; best = None
                for q in range(max(0, b - 5), min(ny, b + 6)):
                    if crest[q, a + 1] and not used[q, a + 1]:
                        dlt = abs(q * G - es[q, a + 1] - s0)
                        if dlt < 34 and (best is None or dlt < best[0]): best = (dlt, q)
                if best is None: break
                a += 1; b = best[1]; used[b, a] = 1; run.append((a, b))
            if len(run) >= 4: runs.append(run)
    cov = {}
    for run in sorted(runs, key=len, reverse=True):
        q = np.array([(a * G, b * G - es[b, a]) for a, b in run], np.float32)
        key = [(int(x // 10), int(y // 10)) for x, y in q]; free = [k not in cov for k in key]
        if sum(free) < .55 * len(q): continue
        for k in key:
            for dx in (-1, 0, 1):
                for dy in (-1, 0, 1): cov[(k[0] + dx, k[1] + dy)] = 1
        h = max(es[b, a] for a, b in run); v.pen(q, 1.6 + min(1.9, h / 420) + (.6 if len(q) > 25 else 0), rng=r, wob=.7, faded=False, taper=(.12, .2), step=3)
    # strokes down the slopes: many and dark in the shade, few in the light
    grid = {}; n = 0
    for _ in range(230000):
        x, y = r.rand() * (W - 20) + 8, r.rand() * (H * .70); j, i = int(y / G), int(x / G)
        if not hi[j, i] or not seen[j, i]: continue
        l = lit[j, i]; sl = math.hypot(gxx[j, i], gyy[j, i])
        if sl < .16: continue
        dark = np.clip((.60 - l) * 2.5, 0, 1); need = 3.1 + 34 * (1 - dark) ** 1.15; sx, sy = P(x, y); kx, ky = int(sx // 6), int(sy // 6); R = int(need // 6) + 1
        if any((q[0] - sx) ** 2 + ((q[1] - sy) * .45) ** 2 < need * need for a in range(-R, R + 1) for b in range(-R, R + 1) for q in grid.get((kx + a, ky + b), ())): continue
        if dark < .12 and r.rand() < .94: continue
        line = []; X, Y = x, y; Ls = (14 + 46 * r.rand()) * (.6 + dark * .7); go = 0
        while go < Ls:
            jj, ii = int(Y / G), int(X / G)
            if not (0 < jj < ny - 1 and 0 < ii < nx - 1) or es[jj, ii] < 6 or not seen[jj, ii]: break
            q = P(X, Y); line.append(q); gx_, gy_ = samp(gxx, X, Y), samp(gyy, X, Y) * .7; m = math.hypot(gx_, gy_) + 1e-6; X -= gx_ / m * 4; Y -= gy_ / m * 4
            if len(line) > 1: go += math.hypot(line[-1][0] - line[-2][0], line[-1][1] - line[-2][1]) + .5
            if len(line) > 60: break
        if len(line) < 4: continue
        for q in line[::3]: grid.setdefault((int(q[0] // 6), int(q[1] // 6)), []).append(q)
        v.pen(np.array(line, np.float32), .9 + 4.0 * dark ** 1.8, a=.85 + .15 * dark, rng=r, wob=.3, faded=False, taper=(.12, .6), pool=0, step=3); n += 1
    return n, es, seen, lit


def samp(a, x, y):
    x /= G; y /= G; i, j = min(max(int(x), 0), a.shape[1] - 2), min(max(int(y), 0), a.shape[0] - 2); u, w = x - i, y - j
    return (a[j, i] * (1 - u) + a[j, i + 1] * u) * (1 - w) + (a[j + 1, i] * (1 - u) + a[j + 1, i + 1] * u) * w


def screen(es, H, W, step=2):
    """How high the ground stands and how light it is, laid out as the sheet sees it."""
    ny, nx = es.shape; h, w = H // step, W // step; out = np.full((h, w), -1.0, np.float32); _paint(es, out, G, step); return out


@njit(cache=True)
def _paint(es, out, G, step):
    h, w = out.shape; ny, nx = es.shape
    for x in range(w):
        fx = min(x * step / G, nx - 1.01); i = int(fx); u = fx - i; t = 1e9; last = -1.0
        for jj in range((ny - 1) * 4 - 1, -1, -1):
            fy = jj / 4.0; j = int(fy); a = fy - j; z = (es[j, i] * (1 - u) + es[j, i + 1] * u) * (1 - a) + (es[j + 1, i] * (1 - u) + es[j + 1, i + 1] * u) * a
            if es[min(ny - 1, int(fy + .5)), min(nx - 1, int(fx + .5))] < -.45:
                last = -1.0; continue
            s = fy * G - max(z, 0.0); y1 = int(min(t, max(s + G / 4.0 + step, last + step)) / step); last = s
            for y in range(max(0, int(s / step)), min(h, y1 + 1)): 
                if y * step < t: out[y, x] = fy * G
            if s < t: t = s
