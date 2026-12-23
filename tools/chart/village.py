"""The village sheet: the player's own streets, houses, woods and streams as a pen-and-wash bird's-eye map,
in the hand of the Great Chart. The few houses worth visiting are drawn large and written to a small file of places.

  python3 tools/chart/village.py plan.json out_dir [--seed s] [--name "Name"]

plan.json comes from tools/street/plan.py and must hold "helpers" (tools/street/chosen.py).
Writes village.jpg and village.json (where each place is on the sheet, and where to stand in the world)."""
import sys, os, json, math, argparse
import numpy as np
from PIL import Image, ImageDraw
from numba import njit
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import chart as C, isle
from scipy.ndimage import distance_transform_edt as edt, binary_fill_holes
from chart import seeded, fbm, blur, contours, chaikin

PER = 36                          # sheet units to one of the Great Chart's
AT = (540, 542)                   # where the sheet's corner lies on the Great Chart
W, H = 109 * PER, 138 * PER
C.W, C.H = W, H
S, Q, V = 1.0, 0.74, 0.80        # px a metre across; how far the ground is tipped back; how tall things stand
TOWN = int((637.5 - AT[1]) * PER)  # the plain begins below the crater water
MID = 197                         # the middle of the known map, metres east of the door
BIG = 2.35                        # houses are drawn this much larger than the ground they stand on, so the town crowds together
TOP = 0                           # where the houses begin


@njit(cache=True)
def erode(h, up, steps, k, m, dt):
    """Rain on a rising land: each cell drains to its lowest neighbour and is worn by the water that passes."""
    n, w = h.shape; N = n * w
    rec = np.zeros(N, np.int64); dist = np.ones(N); acc = np.ones(N)
    for _ in range(steps):
        f = h.ravel()
        for j in range(n):
            for i in range(w):
                a = j * w + i; rec[a] = a; best = 0.0
                if j == 0 or j == n - 1 or i == 0 or i == w - 1: continue
                for dj in (-1, 0, 1):
                    for di in (-1, 0, 1):
                        if di == 0 and dj == 0: continue
                        d = 1.4142 if di and dj else 1.0; s = (f[a] - f[(j + dj) * w + i + di]) / d
                        if s > best: best = s; rec[a] = (j + dj) * w + i + di; dist[a] = d
        order = np.argsort(f); acc[:] = 1.0
        for q in range(N - 1, -1, -1):
            a = order[q]
            if rec[a] != a: acc[rec[a]] += acc[a]
        for q in range(N):
            a = order[q]
            if rec[a] == a: continue
            c = k * dt * acc[a] ** m / dist[a]
            f[a] = (f[a] + dt * up[a // w, a % w] + c * f[rec[a]]) / (1 + c)
        h = f.reshape(n, w)
        g = h.copy()
        for j in range(1, n - 1):                    # loose ground creeps
            for i in range(1, w - 1): g[j, i] += 0.05 * (h[j - 1, i] + h[j + 1, i] + h[j, i - 1] + h[j, i + 1] - 4 * h[j, i])
        h = g
    return h, acc.reshape(n, w)


class Village(C.Chart):
    def __init__(self, plan, seed, name, outline):
        super().__init__(seed, None)
        self.rng = seeded(seed, 'village'); self.plan = plan; self.name = name; self.spots = []
        a = plan.get('north', 0.0)
        self.c0, self.s0 = (0.949, 0.316) if 'north' not in plan else (math.cos(plan['turn']), math.sin(plan['turn'])) if 'turn' in plan else (0.949, 0.316)
        gy, gx = np.mgrid[0:H // 8, 0:W // 8].astype(np.float32) * 8; from scipy.ndimage import map_coordinates as mc
        o = np.asarray(Image.open(outline).convert('L'), np.float32) / 255; o = mc(blur(o, 1.5), [((gy / PER + AT[1] - 550) * 8), ((gx / PER + AT[0] - 535) * 8)], order=1, mode='constant'); from scipy.ndimage import label as lab_; lb, _ = lab_(o > .5); sz = np.bincount(lb.ravel()); sz[0] = 0; o = o * (sz[lb] > 200); cu, cv = 594.5, 604.0; ux, uy = gx / PER + AT[0], gy / PER + AT[1]; o = np.clip(blur(((edt(o < .5) * 8 < 1.5 * PER) & (np.hypot(ux - cu, uy - cv) > 28 - 3 * np.sin(np.arctan2(uy - cv, ux - cu) * 3 + 1)) | (o > .5) & (np.hypot(ux - cu, uy - cv) > 26)).astype(np.float32), 1.2), 0, 1); an = np.arctan2(uy - cv, ux - cu)
        o = np.maximum(o, (np.hypot(ux - cu, uy - cv) < 20.8 + 1.2 * np.sin(an * 3 + .4) + .8 * np.sin(an * 7 + 2)).astype(np.float32)); self.outline = o; cone = ((cu - AT[0]) * PER, (cv - AT[1]) * PER, 20.8 * PER)
        rows = o > .5; lo_ = np.where(rows.any(1), rows.argmax(1), W // 16) * 8.; hi_ = np.where(rows.any(1), rows.shape[1] - rows[:, ::-1].argmax(1), W // 16) * 8.; sm = lambda a: np.convolve(np.pad(a, 12, 'edge'), np.ones(25) / 25, 'valid'); self.lo, self.hi = sm(lo_) + 150, sm(hi_) - 150
        p = np.array([self.east(h[0], h[1]) for h in plan['homes']]); self.box = (*p.min(0), *p.max(0)); self.foot = float(np.where(rows.any(1))[0].max() * 8 - 215); inn = edt(rows) * 8; self.push = np.gradient(blur(inn.astype(np.float32), 3)); self.inn0 = inn
        self.pts = [self.at(h[0], h[1]) for h in plan['homes']]
        self.rise, self.cone = isle.shape(W, H, seed, o, self.pts, erode, TOWN + 60, cone); self.home_mask = np.zeros((H // C.G, W // C.G), np.float32); self.fade = np.ones_like(self.home_mask)
        self.seen_y = isle.screen(isle.gauss(self.rise, 1.1), H, W, 2); land = self.seen_y >= 0; self.land = blur(land.astype(np.float32), 1.5) > .5; self.high = np.where(land, self.seen_y - np.arange(H // 2)[:, None] * 2, 0); self.off = edt(~self.land) * 2; self.inn = edt(self.land) * 2; self.height = self.home_mask
        self.woods = []; self.stream = None; self.things = []           # (sheet y, function): drawn from the back of the sheet to the front

    # ---------- ground ----------
    def east(self, x, y): return x * self.c0 - y * self.s0, x * self.s0 + y * self.c0

    def at(self, x, y, z=0.0):
        """A point of the world on the sheet."""
        # the real ground, bent to lie on the plain: north follows the crater's shore, each street keeps its neighbours
        e, n = self.east(x, y); x0, y0, x1, y1 = self.box; u, v = (e - x0) / (x1 - x0), (y1 - n) / (y1 - y0); u_ = min(1.06, max(-.06, u)); v = min(1.05, max(-.03, v))
        Y = TOWN + 118 + v * (self.foot - TOWN - 118) - 250 * (2 * u_ - 1) ** 2 * (1 - v); j = min(len(self.lo) - 1, max(0, int(Y / 8))); X = self.lo[j] + u * (self.hi[j] - self.lo[j])
        for _ in range(40):                                       # nothing stands in the surf
            a, b = min(H // 8 - 1, max(0, int(Y / 8))), min(W // 8 - 1, max(0, int(X / 8)))
            if self.inn0[a, b] > 118: break
            gy_, gx_ = self.push[0][a, b], self.push[1][a, b]; m = math.hypot(gx_, gy_)
            if m < 1e-3: X += 5 if X < W / 2 else -5; continue
            X += gx_ / m * 5; Y += gy_ / m * 5
        return X, Y - z * S * V

    def dry(self, X, Y, m=8):
        i, j = int(X / 2), int(Y / 2)
        return 0 <= i < W // 2 and 0 <= j < H // 2 and self.inn[j, i] > max(m, 0) and self.high[j, i] < 24

    def wash(self, poly, rgb, pure=False):
        if not pure: L = sum(rgb) / 3; rgb = tuple(1 - (1 - L) * .62 * k for k in (.78, .96, 1.25))      # the chart has one brown wash, thin or thinner
        self.items.append(('wash', np.asarray(poly, np.float32), rgb, 1.0))

    # ---------- houses ----------
    def house(self, x, y, yaw, w, d, rng, big=1.0, round_=False, tone=None, lamp=False, tall=1.0, town=False):
        """A cottage seen from the south and above; returns its outline on the sheet."""
        ox, oy = self.at(x, y); k = big
        a = yaw; ux = self.east(math.cos(a), math.sin(a)); uy = self.east(-math.sin(a), math.cos(a))
        p = lambda u, v, z: (ox + (ux[0] * u + uy[0] * v) * S * k, oy - (ux[1] * u + uy[1] * v) * S * Q * k - z * S * V * k)
        pen = lambda q, wt, **o: self.pen(q, wt, rng=rng, **{**dict(wob=0.25, taper=(0.05, 0.12), step=2.2, pool=0.12), **o})
        roof = tone or [(0.93, 0.80, 0.58), (0.88, 0.77, 0.60), (0.80, 0.73, 0.62), (0.91, 0.76, 0.52), (0.84, 0.79, 0.66)][rng.randint(5)]
        shade = tuple(c * 0.80 for c in roof); wall = (0.985, 0.95, 0.87); wsh = (0.80, 0.77, 0.72); ln = 1.2 if town else 1.55 if k < 2 else 1.9; tint = None
        if town: tint = [(1, .98, .94), (.98, .96, .92), (1, 1, 1), (.97, .95, .90)][rng.randint(4)]; coursed = rng.rand() < .62
        hw, up = 2.7 * tall, None
        if round_:
            R = min(w, d) / 2 * 1.05; self.base = [(ox - R * S * k, oy), (ox, oy + R * S * Q * k), (ox + R * S * k, oy)]; th = np.linspace(0, 2 * math.pi, 25); E = lambda R, z, t: (ox + R * math.cos(t) * S * k, oy - R * math.sin(t) * S * Q * k - z * S * V * k)
            lo = [E(R * .9, 0, t) for t in np.linspace(math.pi, 2 * math.pi, 14)]; hi = [E(R * .9, hw, t) for t in np.linspace(2 * math.pi, math.pi, 14)]
            self.erase(lo + hi); self.wash(lo + hi, wall); self.wash(lo[8:] + hi[:6], wsh); pen(lo, ln)
            pen([lo[0], hi[-1]], ln); pen([lo[-1], hi[0]], ln * 1.2)
            top = E(0, hw + R * 1.35, 0); ev = [E(R * 1.22, hw - .3, t) for t in np.linspace(math.pi * 0.97, math.pi * 2.03, 18)]
            self.erase([top] + ev); self.wash([top] + ev, roof); self.wash([top] + ev[10:], shade)
            pen(ev, ln * 1.3); pen([ev[0], ((ev[0][0] + top[0]) / 2 + 1.5 * k, (ev[0][1] + top[1]) / 2 - 2 * k), top], ln); pen([top, ((ev[-1][0] + top[0]) / 2 - 1.5 * k, (ev[-1][1] + top[1]) / 2 - 2 * k), ev[-1]], ln * 1.2)
            for i in range(1, 17): 
                if rng.rand() < (0.5 if i < 9 else 0.95): f = rng.rand() * .45 + .1; e = ev[i]; pen([(top[0] + (e[0] - top[0]) * f, top[1] + (e[1] - top[1]) * f), e], 0.85 * min(k, 1.3), a=.8, taper=(.3, .1), pool=0)
            self.door(E(R * .92, 0, math.pi * 1.5), k, lamp, rng, hw * .72); return [ev[0], top, ev[-1]] + [lo[-1], lo[7], lo[0]]
        if w < d: ux, uy = (uy, (-ux[0], -ux[1])); w, d = d, w; turned = True
        else: turned = False
        lean = rng.randn() * (.05 if town else .13); p = lambda u, v, z: (ox + (ux[0] * u + uy[0] * v + z * lean) * S * k, oy - (ux[1] * u + uy[1] * v) * S * Q * k - z * S * V * k)
        w2, d2 = w / 2, d / 2; rise = d2 * (1.45 + 0.45 * rng.rand()); ov = 0.55; hip = 0.30 if rng.rand() < .4 else 0.0
        near = -1 if uy[1] > 0 else 1                         # which long side faces us
        end = -1 if ux[1] > 0 else 1                          # which gable faces us
        flat = abs(ux[1]) > 0.18
        self.base = [p(u, v, 0) for u in (-w2, w2) for v in (-d2, d2)]
        L = [p(-w2, near * d2, 0), p(w2, near * d2, 0), p(w2, near * d2, hw), p(-w2, near * d2, hw)]
        G_ = [p(end * w2, -d2, 0), p(end * w2, d2, 0), p(end * w2, d2, hw), p(end * w2, 0, hw + rise * .97), p(end * w2, -d2, hw)]
        cs = lambda ex: ex > 0.1                              # a face turned east lies in shade
        lsh = cs(uy[0] * near); gsh = cs(ux[0] * end)
        if flat: self.erase(G_); self.wash(G_, wsh if gsh else wall)
        self.erase(L); self.wash(L, wsh if lsh else wall)
        pen([L[0], L[1]], ln); pen([L[0], L[3]], ln * .9); pen([L[1], L[2]], ln * .9)
        if flat: pen([G_[0], G_[1]], ln); pen([G_[0], G_[4]], ln * .9); pen([G_[1], G_[2]], ln * .9)
        # openings
        dv = near
        at = (rng.rand() - .5) * w * .4; self.door(p(at, dv * d2, 0), k, lamp, rng, hw * .74)
        for q in ([-.36, .36] if w > 7 else [.33 if at < 0 else -.33]):
            c = p(q * w + 0, dv * d2, hw * .55); s = 1.5 * k
            if abs(q * w - at) > 1.6: self.pen([(c[0], c[1] - s), (c[0], c[1] + s)], 2.3 * k ** .6, rng=rng, wob=0, taper=(0, 0), pool=0, step=1.2)
        # roof: the far slope, the near one, then the gable's edge
        r0, r1 = p(-w2 + (hip * d2 if hip else -ov * .5), 0, hw + rise), p(w2 - (hip * d2 if hip else -ov * .5), 0, hw + rise)
        ridge = [r0, ((r0[0] + r1[0]) / 2, (r0[1] + r1[1]) / 2 + (0.7 + .9 * rng.rand()) * S * V * k), r1]
        e0, e1 = p(-w2 - ov, near * (d2 + ov), hw - ov * .8), p(w2 + ov, near * (d2 + ov), hw - ov * .8)
        f0, f1 = p(-w2 - ov, -near * (d2 + ov), hw - ov * .8), p(w2 + ov, -near * (d2 + ov), hw - ov * .8)
        wp = (lambda q, c: self.wash(q, tuple(v * (.84 if c is shade else 1) for v in tint), True)) if town else self.wash
        far = [f0] + ridge + [f1]; ar = lambda a, b, c: (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]); seen = ar(e0, r0, r1) * ar(f0, r0, r1) < 0
        if seen: self.erase(far); wp(far, shade if cs(-uy[0] * near) else roof)
        if seen: pen([f0, f1], ln); pen([f0, r0], ln); pen([f1, r1], ln)
        n_ = [e0] + ridge + [e1]; self.erase(n_); wp(n_, shade if lsh else roof)
        if town:                                              # as small and plain as the map's other marks: paper on the light side, ink on the dark
            if lsh:
                self.inked([(r0[0] + 1, r0[1] + 1.2)] + ridge[1:] + [e1, (e0[0] + 1, e0[1])], .92)
                for i in range(max(1, int(w / 4))): t = (i + .4 + .3 * rng.rand()) / max(1, int(w / 4)); a0 = (r0[0] + (r1[0] - r0[0]) * t, r0[1] + (r1[1] - r0[1]) * t + 2.5); b0 = (e0[0] + (e1[0] - e0[0]) * t, e0[1] + (e1[1] - e0[1]) * t - 1.5); z = [(a0[0] - .7, a0[1]), (b0[0] - 1.0, b0[1]), (b0[0] + 1.0, b0[1]), (a0[0] + .7, a0[1])]; self.erase(z); self.wash(z, (.93, .9, .84), True)
            else:
                for i in range(max(2, int(w / 3.2))): t = (i + .3 + .4 * rng.rand()) / max(2, int(w / 3.2)); f = .1 + .4 * rng.rand(); a0 = (r0[0] + (r1[0] - r0[0]) * t, r0[1] + (r1[1] - r0[1]) * t); b0 = (e0[0] + (e1[0] - e0[0]) * t, e0[1] + (e1[1] - e0[1]) * t); pen([(a0[0] + (b0[0] - a0[0]) * f, a0[1] + (b0[1] - a0[1]) * f), (a0[0] + (b0[0] - a0[0]) * (f + .4), a0[1] + (b0[1] - a0[1]) * (f + .4))], .9, pool=0, taper=(.1, .4))
            if seen and cs(-uy[0] * near): self.inked(far, .9)
        if False and town and flat:                                     # storeys and timbers on the end wall
            for z in np.arange(2.7, hw - .8, 2.5): pen([p(end * w2, -d2, z), p(end * w2, d2, z)], .95, pool=0)
            for v in (-.55, 0, .55):
                if rng.rand() < .8: pen([p(end * w2, v * d2, .2), p(end * w2, v * d2, hw + rise * (1 - abs(v)) * .8)], .9, pool=0)
            for z in np.arange(1.5, hw + rise * .4, 2.5):
                for v in (-.3, .3):
                    if rng.rand() < .7: c = p(end * w2, v * d2, z); self.pen([(c[0], c[1] - 1.5), (c[0], c[1] + 1.5)], 2.0, rng=rng, wob=0, taper=(0, 0), pool=0, step=1)
        if town and hw > 6.5:
            for z in np.arange(4.0, hw - .6, 2.5):
                for u in np.arange(-w2 + 1.4, w2 - .8, 2.4):
                    if rng.rand() < .4: c = p(u, dv * d2, z); self.pen([(c[0], c[1] - 1.5), (c[0], c[1] + 1.5)], 2.0, rng=rng, wob=0, taper=(0, 0), pool=0, step=1)
        if town: m = 0
        elif town and coursed:                                  # slates and boards lie in courses
            m = 0; nc = max(3, int(math.hypot(e0[0] - r0[0], e0[1] - r0[1]) / 4.2))
            for j in range(1, nc):
                t = j / nc; a0 = (r0[0] + (e0[0] - r0[0]) * t, r0[1] + (e0[1] - r0[1]) * t); b0 = (r1[0] + (e1[0] - r1[0]) * t, r1[1] + (e1[1] - r1[1]) * t); u = .04 + .2 * rng.rand(); sag_ = (1 - t) * 1.2
                while u < .95:
                    v = min(.97, u + .2 + .5 * rng.rand()); L_ = lambda q: (a0[0] + (b0[0] - a0[0]) * q, a0[1] + (b0[1] - a0[1]) * q + sag_ * 4 * q * (1 - q))
                    if rng.rand() < (.95 if lsh else .72): pen([L_(u), L_((u + v) / 2), L_(v)], .85, a=.78, wob=.15, pool=0, taper=(.15, .25))
                    u = v + .04 + .08 * rng.rand()
        else: m = max(3, int(w * k * 1.0))
        for i in range(m):
            t = (i + .3 + .4 * rng.rand()) / m; a0 = (r0[0] + (r1[0] - r0[0]) * t, r0[1] + (r1[1] - r0[1]) * t); b0 = (e0[0] + (e1[0] - e0[0]) * t, e0[1] + (e1[1] - e0[1]) * t)
            f = .05 + .5 * rng.rand(); g = min(1, f + .3 + .4 * rng.rand())
            if rng.rand() < (.95 if lsh else .55): pen([(a0[0] + (b0[0] - a0[0]) * f, a0[1] + (b0[1] - a0[1]) * f), (a0[0] + (b0[0] - a0[0]) * g, a0[1] + (b0[1] - a0[1]) * g)], .85 * min(k, 1.3), a=.75, pool=0, taper=(.2, .4))
        pen([e0, e1], ln * 1.45); pen(ridge, ln * 1.15); pen([e0, r0], ln); pen([e1, r1], ln)
        for (a_, b_) in ((r0, r1), (r1, r0)) if not town or rng.rand() < .3 else ():                 # the ridge ends turn up like horns
            q = (a_[0] - b_[0], a_[1] - b_[1]); l_ = math.hypot(*q) + 1e-6; q = (q[0] / l_, q[1] / l_); h_ = (2.5 + 2.5 * rng.rand()) * k ** .5; pen([a_, (a_[0] + q[0] * h_ * .7, a_[1] + q[1] * h_ * .5 - h_ * .35), (a_[0] + q[0] * h_ * .9, a_[1] + q[1] * h_ * .4 - h_ * 1.25)], ln * 1.1, taper=(0, .6))
        if rng.rand() < .55 or k > 1: 
            c = p((rng.rand() - .5) * w * .7, 0, hw + rise); s = (.75 if town else .55) * S * k; up_ = 2.2 + 2.6 * rng.rand() if town else 1.6; l_ = rng.randn() * .6; q = [(c[0] - s, c[1] + s * .8), (c[0] - s * .9 + l_, c[1] - s * up_), (c[0] + s * .9 + l_, c[1] - s * up_), (c[0] + s, c[1] + s * .8)]
            self.erase(q); self.wash(q, wsh); pen(q, ln * .95); self.flue = (c[0], c[1] - s * up_ + 3)
            if town: pen([(q[1][0] - 1.1, q[1][1]), (q[2][0] + 1.1, q[2][1])], 1.7, pool=0); [pen([(q[1][0] + z * s * 1.8, q[1][1]), (q[1][0] + z * s * 1.8, q[1][1] - 3.4)], 1.5, wob=0, pool=0, taper=(0, 0)) for z in (.2, .8)[:1 + rng.randint(2)]]
        else: self.flue = None
        P = [L[0], L[1], e0, e1, r0, r1, f0, f1] + (G_ if flat else [])
        return P

    def door(self, c, k, lamp, rng, h):
        s = .62 * S * k; t = h * S * V * k
        q = [(c[0] - s, c[1]), (c[0] - s, c[1] - t), (c[0] + s, c[1] - t), (c[0] + s, c[1])]
        if lamp: self.erase(q); self.wash(q, (1.0, .66, .30), True); self.pen(q, 1.3 * k ** .5, rng=rng, wob=.1, step=1.5, pool=0)
        else: self.items.append(('poly', np.array(q, np.float32), 'sepia', .85))

    # ---------- trees ----------
    def inked(self, q, a=.94): self.items.append(('poly', np.array(q, np.float32), 'sepia', a))

    def leafy(self, X, Y, s, rng):
        """A broad tree as one dark mark: a lopsided crown on a stub of trunk, a sliver of light on its west side."""
        self.base = [(X, Y)]; s = s * .62; h = s * (1.9 + .5 * rng.rand()); w = s * (.72 + .2 * rng.rand()); l = rng.randn() * .8
        self.inked([(X - 1.1, Y), (X - .9, Y - h * .4), (X + .9, Y - h * .4), (X + 1.1, Y)]); t = np.linspace(0, 6.283, 13)[:-1]; k = 1 + .13 * rng.randn(12)
        q = [(X + l * .5 + w * a_ * math.cos(v) * (1 - .30 * max(0, -math.sin(v))), Y - h * .62 + h * .42 * a_ * math.sin(v)) for v, a_ in zip(t, k)]; self.inked(q)
        if s > 8: z = [(X - w * .55, Y - h * .55), (X - w * .42, Y - h * .85), (X - w * .22, Y - h * .92), (X - w * .30, Y - h * .6)]; self.erase(z); self.wash(z, (1, 1, 1), True)

    def pine(self, X, Y, s, rng):
        self.base = [(X, Y)]; s = s * .62; h = s * (2.6 + .7 * rng.rand()); w = s * (.62 + .14 * rng.rand()); self.inked([(X - .9, Y), (X - .9, Y - h * .3), (X + .9, Y - h * .3), (X + .9, Y)]); L, R_ = [], []
        for i in range(1, 4): t = i / 3; y = Y - h + h * .82 * t; L += [(X - w * t * (1 + .15 * rng.randn()), y), (X - w * t * .5, y - h * .05)]; R_ += [(X + w * t * (1 + .15 * rng.randn()), y), (X + w * t * .5, y - h * .05)]
        self.inked([(X, Y - h)] + R_[:-1] + L[:-1][::-1])

    def peak(self, X, Y, s, g):
        """One mountain: a broken line up the light side, the far side cut in solid black that frays as it falls."""
        self.base = [(X, Y)]; h = s * (.60 + .16 * g.rand()); ax = X + s * .10 * g.randn(); lf, rf = X - s * (.58 + .1 * g.rand()), X + s * (.56 + .12 * g.rand()); pen = lambda q, w=1.6, **o: self.pen(q, w, rng=g, **{**dict(wob=.35, pool=0, faded=False, step=2.5, taper=(.05, .45)), **o})
        def edge(x0, y0, x1, y1, n, j): t = np.linspace(0, 1, n + 1); c = .13 * s; return [(x0 + (x1 - x0) * u + (g.randn() * j if 0 < u < 1 else 0), y0 + (y1 - y0) * u + math.sin(u * math.pi) * c + (g.randn() * j * .8 if 0 < u < 1 else 0)) for u in t]
        n = max(4, int(s / 13)); L = edge(ax, Y - h, lf, Y, n, s * .022); R_ = edge(ax, Y - h, rf, Y, n, s * .026); self.erase(L[::-1] + R_[1:]); self.wash(L[::-1] + R_[1:], (1, 1, 1), True)
        pen(L, 1.5 + s / 110, taper=(.02, .6)); sp = edge(ax, Y - h, X + s * (.05 + .12 * g.rand()), Y - h * .06, n + 1, s * .045)
        cut = [(ax, Y - h)]                                       # the dark side, ragged along its lower edge
        m = len(R_) - 1
        for i in range(1, m): cut.append(R_[i])
        low = []
        for i in range(m - 1, 0, -1): a, b = sp[i], R_[i]; f = .18 + .5 * g.rand(); low += [(b[0] + (a[0] - b[0]) * f, b[1] + (a[1] - b[1]) * f + s * .05), (a[0] + (b[0] - a[0]) * .10, a[1] - s * .01)]
        self.inked(cut + low, .95); pen(R_, 1.4 + s / 120, taper=(.02, .4))
        for i in range(int(4 + s / 12)):                          # and strokes that run on out of it down the slope
            u = .25 + .7 * g.rand(); k = u * m; j = min(m - 1, int(k)); f = k - j; a = (sp[j][0] + (sp[j + 1][0] - sp[j][0]) * f, sp[j][1] + (sp[j + 1][1] - sp[j][1]) * f); b = (R_[j][0] + (R_[j + 1][0] - R_[j][0]) * f, R_[j][1] + (R_[j + 1][1] - R_[j][1]) * f); q = g.rand(); x, y = a[0] + (b[0] - a[0]) * q, a[1] + (b[1] - a[1]) * q; l = s * (.10 + .16 * g.rand()); y1 = min(Y + 2, y + l); pen([(x, y), (x + l * .22, (y + y1) / 2), (x + l * .55, y1)], 1.5 + s / 130, taper=(.02, .7))
        for i in range(int(s / 34)):                              # a few nicks in the light
            u = .3 + .5 * g.rand(); j = int(u * n); a = L[min(j, n)]; x = a[0] + s * (.05 + .08 * g.rand()); l = s * (.07 + .08 * g.rand()); pen([(x, a[1] + 3), (x - l * .35, a[1] + 3 + l)], 1.1)

    def grassy(self, X, Y, s, rng):
        for i in (-1, 0, 1): self.pen([(X + i * s * .4, Y), (X + i * s * .75, Y - s * (.8 + .3 * rng.rand()))], .85, a=.6, rng=rng, wob=0, taper=(0, .7), step=1.4, pool=0)

    def smoke(self, c, rng, n=3, tall=70):
        for k in range(n):
            t = np.linspace(0, 1, 16); u = rng.rand() * 6; L = tall * (.7 + .5 * rng.rand())
            self.pen(np.stack([c[0] + (k - n / 2) * 2.2 + t * L * .35 + np.sin(t * 8 + u) * L * .09 * t, c[1] - 4 - t * L], 1), 1.0, a=.55, rng=rng, wob=.3, taper=(.2, .6), pool=0, faded=False)

    # ---------- the sheet ----------
    def draw(self):
        d = self.plan; r = self.rng; homes = d['homes']; pts = [self.at(h[0], h[1]) for h in homes]
        self.quiet = []; self.sea(); isle.draw(self, self.rise, None);
        # paths: earth-coloured ribbons with a broken line each side; walkways beside a road are left out
        roads = [w for w in d['ways'] if w[0] >= 2.2]; taken = {}
        def near(X, Y, me, R):
            for a in range(int(X // 40) - 1, int(X // 40) + 2):
                for b in range(int(Y // 40) - 1, int(Y // 40) + 2):
                    for q in taken.get((a, b), ()):
                        if q[2] != me and math.hypot(q[0] - X, q[1] - Y) < R: return True
            return False
        lines = []; self.near_way = near
        for wi, w in enumerate(sorted(d['ways'], key=lambda w: -w[0])):
            p = np.array(w[2], np.float32).reshape(-1, 2)
            if w[0] < 6: continue
            q = np.array([self.at(*a) for a in p], np.float32)
            if len(q) < 2: continue
            seg = np.hypot(*(q[1:] - q[:-1]).T); s = np.concatenate([[0], np.cumsum(seg)]); n = max(2, int(s[-1] / 9)); u = np.linspace(0, s[-1], n)
            q = np.stack([np.interp(u, s, q[:, 0]), np.interp(u, s, q[:, 1])], 1)
            wob = np.interp(np.arange(n), np.linspace(0, n - 1, max(2, n // 7 + 2)), r.randn(max(2, n // 7 + 2)) * 2.4); q = q + np.stack([wob, -wob * .6], 1)
            run = []; small = w[0] < 2.2
            for X, Y in q:
                if self.dry(X, Y, 14) and Y > TOP - 40 and not near(X, Y, wi, 26 if small else 22): run.append((X, Y))
                else:
                    if len(run) > 4: lines.append((run, w[0]))
                    run = []
            if len(run) > 4: lines.append((run, w[0]))
            for X, Y in q: taken.setdefault((int(X // 40), int(Y // 40)), []).append((X, Y, wi))
        m = Image.new('L', (W // 2, H // 2), 0); md = ImageDraw.Draw(m)
        for w in d['ways']:
            if w[0] < 6.5: continue
            q = [self.at(w[2][i], w[2][i + 1]) for i in range(0, len(w[2]), 2)]; R = min(7.0, 4.4 + w[0] * .2)
            for (xa, ya), (xb, yb) in zip(q[:-1], q[1:]):
                n = max(1, int(math.hypot(xb - xa, yb - ya) / 3))
                for k in range(n + 1):
                    x, y = xa + (xb - xa) * k / n, ya + (yb - ya) * k / n; R_ = R * (1 + .25 * math.sin(x * .031 + y * .043) + .12 * math.sin(x * .11 - y * .07)); x += 2.5 * math.sin(y * .03); y += 2.5 * math.sin(x * .027)
                    if self.dry(x, y, 12) and y > TOP - 30: md.ellipse(((x - R_) / 2, (y - R_) / 2, (x + R_) / 2, (y + R_) / 2), fill=255)
        f = np.asarray(m, np.float32) / 255; f = blur(blur((blur(f, 5.0) > .30).astype(np.float32), 4.2) , .8); f = np.where(np.asarray(m) > 0, np.maximum(f, .62), f); from scipy.ndimage import label; f = blur(f, 1.2); isl, n_ = label(f < .5); sz = np.bincount(isl.ravel()); f = np.where((isl > 0) & (sz[isl] < 2600), .9, f); isl, n_ = label(f >= .5); sz = np.bincount(isl.ravel()); f = np.where((isl > 0) & (sz[isl] < 900), 0, f); from skimage.morphology import skeletonize; from scipy.ndimage import convolve, distance_transform_edt
        sk = skeletonize(blur(f.astype(np.float32), 2.5) > .45); K8 = np.ones((3, 3))
        for _ in range(26): sk = sk & ~((convolve(sk.astype(np.int32), K8, mode='constant') == 2) & sk)      # short stubs fall away
        lab, n_ = label(sk, np.ones((3, 3))); sz = np.bincount(lab.ravel()); sk = sk & (sz[lab] > 45)
        yy_, xx_ = np.mgrid[0:H // 2, 0:W // 2]; wd_ = 3.6 + 1.0 * np.sin(xx_ * .037 + yy_ * .023) + .8 * np.sin(xx_ * .11 - yy_ * .08); self.lane = blur(np.clip(wd_ - distance_transform_edt(~sk), -2, 2) / 4 + .5, 1.6).astype(np.float32)
        for i, h in [(0, 0)] + [(h['home'], h) for h in d['helpers']]: X, Y = pts[i]; self.lane = self.lane * np.clip((((xx_ * 2 - X) / 112) ** 2 + ((yy_ * 2 - Y - 4) / 68) ** 2 - 1) * 5, 0, 1)
        # follow each path from end to end and draw it as the foot wears it
        core = self.lane > .55; sk = skeletonize(core); nb = convolve(sk.astype(np.int32), K8, mode='constant') * sk; joint = nb > 3; J = blur(joint.astype(np.float32), 1.2) > .02; bits, n_ = label(sk & ~J, K8)
        for k in range(1, n_ + 1):
            yx = np.argwhere(bits == k)
            if len(yx) < 26: continue
            here = {tuple(q): 1 for q in yx}; nbr = lambda q: [(q[0] + a, q[1] + b) for a in (-1, 0, 1) for b in (-1, 0, 1) if (a or b) and (q[0] + a, q[1] + b) in here]
            st = next((q for q in here if len(nbr(q)) <= 1), next(iter(here))); run = [st]; del here[st]
            while True:
                q = nbr(run[-1])
                if not q: break
                q = min(q, key=lambda z: abs(z[0] - run[-1][0]) + abs(z[1] - run[-1][1])); run.append(q); del here[q]
            c = np.array([(x * 2., y * 2.) for y, x in run]); m_ = min(7, len(c) // 2)
            if m_ > 1: c = np.stack([np.convolve(np.pad(c[:, v], m_, 'edge'), np.ones(2 * m_ + 1) / (2 * m_ + 1), 'valid') for v in (0, 1)], 1)
            seg = np.concatenate([[0], np.cumsum(np.hypot(*(c[1:] - c[:-1]).T))]); u = 4 * r.rand()
            while u < seg[-1] - 6:                                    # uneven dashes, now on one side of the tread, now the other
                L = 9 + 15 * r.rand(); v = np.linspace(u, min(seg[-1], u + L), 5); q = np.stack([np.interp(v, seg, c[:, 0]), np.interp(v, seg, c[:, 1])], 1) + r.randn(2) * .9; self.pen(q, 1.5, a=.72, rng=r, wob=.25, taper=(.15, .25), pool=0); u += L + 7 + 7 * r.rand()
        on = lambda X, Y: self.lane[min(H // 2 - 1, max(0, int(Y / 2))), min(W // 2 - 1, max(0, int(X / 2)))]
        for run, wd in lines:
            if wd >= 2.2 or len(run) < 16: continue
            p = np.array(run, np.float32)
            for i in range(0, len(p) - 1, 2):
                if on(*p[i]) < .3: self.pen(p[i:i + 2], 1.5, a=.75, rng=r, wob=.1, taper=(.1, .1), pool=0)
        # streams, falling to the sea
        long_ = lambda s: sum(math.hypot(s[i + 2] - s[i], s[i + 3] - s[i + 1]) for i in range(0, len(s) - 3, 2))
        for si, s in enumerate([d['streams'][k] for k in sorted(range(len(d['streams'])), key=lambda k: (math.hypot(*d['streams'][k][:2]) > 260, -long_(d['streams'][k])))][:3]):
            q = np.array([self.at(s[i], s[i + 1]) for i in range(0, len(s), 2)], np.float32)
            if q[-1][1] < q[0][1]: q = q[::-1]
            x, y = q[-1]; tail = []
            for k in range(260):                              # on down to the water by the lowest open way
                if not self.dry(x, y, -6): break
                x += (-3 if si == 0 else .6) + 4.2 * math.sin(k * .11 + si * 2) + 3.4 * math.sin(k * .29 + si); y += 7 + 3 * math.sin(k * .17 + si); tail.append((x, y))
            if len(q) < 3: continue
            q = chaikin(np.vstack([q, np.array(tail, np.float32).reshape(-1, 2)]), 2); t = np.gradient(q, axis=0); t /= np.hypot(t[:, 0], t[:, 1])[:, None] + 1e-6; nr = np.stack([-t[:, 1], t[:, 0]], 1)
            hw = np.linspace(2.2, 7.5, len(q))[:, None]; self.stream = q if si == 0 else self.stream
            for X, Y in q[::3]: taken.setdefault((int(X // 40), int(Y // 40)), []).append((X, Y, -5))
            w8 = np.array_split(np.arange(len(q)), max(3, len(q) // 14))
            for n_, ix in enumerate(w8): self.pen(q[ix[0]:ix[-1] + 2], 1.5 + 2.4 * n_ / len(w8), rng=r, wob=.6, taper=(.02, .02), pool=0, faded=False, step=3)
            for n_ in range(3, len(w8) - 1, 3):                   # small waters coming in from the sides
                x, y = q[w8[n_][0]]; sd = 1 if r.rand() < .5 else -1; pts_ = [(x, y)]
                for _ in range(4 + r.randint(6)): x += sd * (6 + 7 * r.rand()); y -= 3 + 8 * r.rand(); sd = sd if r.rand() < .85 else -sd; pts_.append((x, y))
                self.pen(chaikin(np.array(pts_, np.float32), 1), 1.4, rng=r, wob=.5, taper=(.02, .5), pool=0, faded=False)
        # the chosen houses first claim their ground
        T = self.things; hold = []; helpers = d['helpers']; self.wonders_(T); big = {h['home']: h for h in helpers}; big[0] = dict(role='Home', line='Your door. The fire is still in.')
        for i, h in big.items(): X, Y = pts[i]; hold.append((X, Y - 14, 62, i)); hold.append((X, Y + 22, 88, i))
        clear = lambda X, Y, R=0: all(((X - a) / (b + R)) ** 2 + ((Y - c) / (b * .72 + R)) ** 2 > 1 for a, c, b, _ in hold)
        houses = {}
        stood = []
        for i, h in enumerate(homes):
            X, Y = pts[i]
            if i in big: continue
            if any(abs(X - pts[j][0]) < 26 and -40 < Y - pts[j][1] < 14 for j in big): self.under = getattr(self, 'under', 0) + 1; continue      # behind one of the nine
            stood.append((X, Y))
            g = seeded(self.seed, 'h%d' % i); L_, D_ = h[3], h[4]; nu, nv = (max(1, round(L_ / 8.5)), max(1, round(D_ / 13))) if L_ * D_ > 260 else (1, 1)
            while nu * nv > 40: nu, nv = max(1, nu - 1), max(1, nv - (nv > 3))
            for a_ in range(nu):                                  # a great building is drawn as many roofs climbing over one another
                for b_ in range(nv):
                    u, v_ = ((a_ + .5) / nu - .5) * L_, ((b_ + .5) / nv - .5) * D_; x, y = h[0] + u * math.cos(h[2]) - v_ * math.sin(h[2]), h[1] + u * math.sin(h[2]) + v_ * math.cos(h[2]); mid_ = 1 - max(abs(u) / L_, abs(v_) / D_) * 2 if nu * nv > 3 else 0; q = seeded(self.seed, 'u%d,%d,%d' % (i, a_, b_)); tower = q.rand() < (.10 if nu * nv > 6 else .022)
                    def f(x=x, y=y, h=h, q=q, tower=tower, mid_=mid_, w_=L_ / nu, d_=D_ / nv, one=nu * nv == 1):
                        if tower: self.house(x, y, 0, 5.4, 5.4, q, big=BIG, round_=True, town=True, tall=3.0 + 1.8 * q.rand(), lamp=q.rand() < .5); return
                        self.house(x, y, h[2] + q.randn() * .05 + (0 if one or q.rand() < .6 else math.pi / 2), min(w_, 15), min(d_, 15) * .94, q, big=BIG, town=True, tall=1.25 + 1.2 * q.rand() ** 1.4 + 1.5 * mid_, lamp=q.rand() < .10)
                        if self_flue(q): self.smoke(self.flue, q, 2, 40)
                    T.append((self.at(x, y)[1], f)); X_, Y_ = self.at(x, y); houses.setdefault((int(X_ // 50), int(Y_ // 50)), []).append((X_, Y_))
        self.count = len(stood); self.stood = stood
        self.flue = None; self_flue = lambda g: self.flue is not None and g.rand() < .07
        def built(X, Y, R):
            for a in range(int(X // 50) - 1, int(X // 50) + 2):
                for b in range(int(Y // 50) - 1, int(Y // 50) + 2):
                    for q in houses.get((a, b), ()):
                        if abs(q[0] - X) < R * 1.15 and abs(q[1] - Y) < R: return True
            return False
        wood = {}
        for t in d['trees']: wood[(int(t[0] // 30), int(t[1] // 30))] = wood.get((int(t[0] // 30), int(t[1] // 30)), 0) + 1
        ntree = 0; gw, gh = W // 10, H // 10; f = np.zeros((gh, gw), np.float32)
        for t in d['trees']:
            e_, n_e = self.east(t[0], t[1])
            if not (self.box[0] < e_ < self.box[2] and self.box[1] < n_e < self.box[3]): continue
            X, Y = self.at(t[0], t[1])
            if 0 <= X < W and 0 <= Y < H and self.dry(X, Y, 20): f[int(Y // 10), int(X // 10)] += 1
        f = blur(f, 2.7) * .30; hold2 = hold
        for j in range(gh):
            for i in range(gw):
                X, Y = i * 10, j * 10
                if f[j, i] > .02 and (not self.dry(X, Y, 30) or Y < TOP - 10 or on(X, Y) > .04 or on(X, Y - 26) > .3 or on(X - 14, Y - 8) > .3 or on(X + 14, Y - 8) > .3 or any(((X - a) / (b_ + 12)) ** 2 + ((Y - c) / (b_ * .72 + 12)) ** 2 < 1 for a, c, b_, _ in hold2) or built(X, Y - 8, 24)): f[j, i] = 0
        f = blur(f, 1.3); inwood = lambda X, Y: f[min(gh - 1, max(0, int(Y / 10))), min(gw - 1, max(0, int(X / 10)))]
        nr = lambda X, Y: self.stream is not None and np.min(np.hypot(self.stream[:, 0] - X, self.stream[:, 1] - Y)) < 15
        OT = self.oldest; gr = seeded(self.seed, 'wood'); got = {}; order_ = []
        for _ in range(60000):
            X, Y = gr.rand() * W, TOWN + gr.rand() * (H - TOWN); d_ = inwood(X, Y)
            if d_ < .012 or nr(X, Y): continue
            wild = math.exp(-((X - OT[0]) ** 2 + ((Y - OT[1]) * 1.3) ** 2) / 300 ** 2); gap = 25 - 5 * wild if d_ > .05 else 38
            if math.hypot((X - OT[0]) / 108, (Y - OT[1] - 24) / 46) < 1: continue
            if any(math.hypot(X - a, (Y - b) * 1.25) < gap for i_ in range(int(X // 40) - 1, int(X // 40) + 2) for j_ in range(int(Y // 40) - 1, int(Y // 40) + 2) for a, b in got.get((i_, j_), ())): continue
            got.setdefault((int(X // 40), int(Y // 40)), []).append((X, Y)); ntree += 1; g = seeded(self.seed, 'w%d,%d' % (X, Y)); T.append((Y, lambda X=X, Y=Y, g=g, wild=wild, z=pinewood(X, Y): (self.pine if z else self.leafy)(X, Y, (14 + 7 * wild) * (.85 + .35 * g.rand()), g)))
        rm = self.cone['rim']; gr = seeded(self.seed, 'range'); mt = []       # the crater's wall: rank on rank of peaks, greatest along the spine
        for _ in range(26000):
            X, Y = gr.rand() * W, gr.rand() * (TOWN + 500); u = isle.samp(isle.gauss(rm, 2) if not hasattr(self, 'rm_') else self.rm_, X, Y); self.rm_ = getattr(self, 'rm_', None) if hasattr(self, 'rm_') else isle.gauss(rm, 2)
            if u < 42: continue
            a_, b_ = int(Y / 2), int(X / 2)
            if any(self.seen_y[max(0, a_ - q), min(W // 2 - 1, max(0, b_ + z))] > Y + 60 for q in (2, 20) for z in (-24, 0, 24)): continue      # behind the great cone
            s_ = (44 + 150 * min(1, u / 300) ** 1.2) * (.8 + .4 * gr.rand())
            if any(math.hypot(X - a, (Y - b) * 2.1) < (s_ + c_) * .36 for a, b, c_ in mt): continue
            mt.append((X, Y, s_)); T.append((Y + 4, lambda X=X, Y=Y, s_=s_, g=seeded(self.seed, 'm%d,%d' % (X, Y)): self.peak(X, Y + s_ * .12, s_, g)))
        lone = {}
        for t in d['trees']:                                          # single trees by the houses: one stands for several
            X, Y = self.at(t[0], t[1])
            if inwood(X, Y) > .02 or r.rand() < .3 or not self.dry(X, Y, 20) or Y < TOP or not clear(X, Y, 8) or built(X, Y - 6, 30) or on(X, Y) > .1 or any(math.hypot(X - a, Y - b) < 60 for i_ in range(int(X // 90) - 1, int(X // 90) + 2) for j_ in range(int(Y // 90) - 1, int(Y // 90) + 2) for a, b in lone.get((i_, j_), ())): continue
            lone.setdefault((int(X // 90), int(Y // 90)), []).append((X, Y)); g = seeded(self.seed, 'l%d,%d' % (X, Y)); T.append((Y, lambda X=X, Y=Y, g=g: self.leafy(X, Y, 14 * (.85 + .4 * g.rand()), g)))
        for k in range(0):                                          # the wood climbs the mountain's foot and thins out
            X, u = 60 + r.rand() * (W - 120), r.rand() ** 2; Y = TOP - 6 - u * 170; g = seeded(self.seed, 'f%d' % k)
            if self.fade_at(X, Y) > .4 and (math.sin(X * .011) + math.sin(X * .027 + 2)) > -.5 + u * 1.5 and all(math.hypot(X - a, Y - b) > 26 for a, b in self.stair): T.append((Y, lambda X=X, Y=Y, g=g, s=12 - 5 * u: self.pine(X, Y, s, g)))
        for k in range(500):
            X, Y = 60 + r.rand() * (W - 120), TOP + r.rand() * (H - TOP - 300)
            if self.dry(X, Y, 14) and clear(X, Y) and not built(X, Y, 20) and on(X, Y) < .1 and fb(self, X, Y) > .5 and inwood(X, Y) < .01: self.grassy(X, Y, 7, r)
        self.stones_at = (-900, -900)
        for i, h in big.items(): T.append((pts[i][1] + 58, lambda i=i, h=h: self.place(i, h, homes[i], pts[i])))
        self.cards = []
        for y, f in sorted(T, key=lambda t: t[0]):
            n0 = len(self.items); self.base = None; f()
            if self.base is not None and len(self.items) > n0: self.cards.append((n0, len(self.items), self.base))
        self.letter(ntree)

    def ring_of_stones(self, X, Y):
        r = seeded(self.seed, 'ring'); O = []
        for k in range(9):
            a = k * 2 * math.pi / 9 + r.randn() * .08; x, y = X + 62 * math.cos(a), Y + 34 * math.sin(a)
            if k == 4: continue
            O.append((y, x, 17 + r.rand() * 17, r.randn() * 4))
        for y, x, h, l in sorted(O):
            p = [(x - 6, y), (x - 5 + l, y - h), (x + 2 + l, y - h - 3), (x + 6 + l, y - h + 3), (x + 7, y + 1)]
            self.erase(p); self.wash(p, (.88, .87, .83)); self.wash([p[2], p[3], p[4], (x + 1, y)], (.68, .69, .68)); self.pen(p, 1.6, rng=r, wob=.3, step=2.4)
            for q in range(3): self.pen([(x + 2 + l * .5, y - h * (.25 + .22 * q)), (x + 7, y - h * (.2 + .22 * q))], .9, rng=r, wob=.1, pool=0)
        for k in range(16): self.grassy(X + r.randn() * 45, Y + r.randn() * 22, 6, r)
        self.spots.append(dict(role='The Nine', line='Eight stones. Everyone counts nine.', x=X, y=Y, r=95, look=True))

    # ---------- the houses worth visiting ----------
    def place(self, i, hp, h, at):
        X, Y = at; self.base = [(X, Y + 20)]; S0 = len(self.items); g = seeded(self.seed, 'p' + hp['role']); role = hp['role'].split()[-1]; pen = lambda p, w=1.3, **o: self.pen(p, w, rng=g, **{**dict(wob=.25, step=2.2, pool=0, faded=False), **o})
        lamp = False; hull0 = None
        out = self.folk(role, X, Y + 14, g); x0, x1 = min(p[0] for p in out), max(p[0] for p in out); y0, y1 = min(p[1] for p in out), max(p[1] for p in out)
        front = (h[0] - math.sin(h[2]) * (h[4] / 2 + 7.5), h[1] + math.cos(h[2]) * (h[4] / 2 + 7.5)); yw = h[2] + math.pi       # stand before the door and face it
        self.spots.append(dict(role=hp['role'], line=hp['line'], home=i, at=[round(h[0], 2), round(h[1], 2)], x=(x0 + x1) / 2, y=(y0 + y1) / 2, r=max(x1 - x0, y1 - y0) * .5 + 26, edge=hull(out), stand=[round(front[0], 2), round(front[1], 2), round(math.atan2(math.sin(yw), math.cos(yw)), 3)], foot=Y + 24))

    def folk(self, role, X, Y, g):
        """One house each, and no two alike. Drawn from the front, base line at Y; returns the points of its outline."""
        F = .80; T_ = lambda q: [(X + a * F, Y - b * F) for a, b in q]; OUT = []
        pen = lambda q, w=1.7, **o: self.pen(T_(q), w, rng=g, **{**dict(wob=.45, step=2.2, pool=.1, faded=False, taper=(.06, .12)), **o})
        def body(q, c=(.96, .95, .92), w=1.9, main=True, close=True):
            r = T_(q); self.erase(r); self.wash(r, c)
            if main: OUT.extend(r)
            pen(q + ([q[0]] if close else []), w)
        dark = lambda q: self.items.append(('poly', np.array(T_(q), np.float32), 'sepia', .92))
        def glow(q): r = T_(q); self.erase(r); self.wash(r, (1.0, .66, .30), True); pen(q + [q[0]], 1.3, wob=.2)
        def fall(top, bot, n, lo=.0, hi=1.0, w=1.15, shade=.35):      # thatch or stone, combed from one line to another
            top, bot = np.array(top, float), np.array(bot, float); at = lambda L, t: np.array([np.interp(t, np.linspace(0, 1, len(L)), L[:, 0]), np.interp(t, np.linspace(0, 1, len(L)), L[:, 1])])
            for i in range(n):
                t = (i + g.rand()) / n
                if g.rand() > shade + (1 - shade) * t: continue
                a, b = at(top, t), at(bot, t); u = lo + (hi - lo) * .7 * g.rand(); v = min(hi, u + .16 + .34 * g.rand()); pen([tuple(a + (b - a) * u), tuple(a + (b - a) * v)], w, a=.85, wob=.25, pool=0, taper=(.15, .5))
        def stones(x0, x1, y0, y1, n):
            for _ in range(n): x, y = x0 + (x1 - x0) * g.rand(), y0 + (y1 - y0) * g.rand(); l = 3 + 4 * g.rand(); pen([(x, y), (x + l * .5, y + 1.6), (x + l, y + .2)], 1.0, a=.75, wob=.2, pool=0)
        def smoke(x, y, n, tall, w=1.15):
            for k in range(n):
                t = np.linspace(0, 1, 20); u = g.rand() * 6; L = tall * (.75 + .4 * g.rand()); self.pen(np.stack([X + x * F + (k - n / 2) * 2.4 + t * L * .3 + np.sin(t * 8 + u) * L * .10 * t, Y - y * F - t * L], 1), w, a=.62, rng=g, wob=.3, taper=(.15, .7), pool=0, faded=False)
        tuft = lambda x, y, s=6: [pen([(x + i * 2.2, y), (x + i * 3.6, y + s * (.7 + .5 * g.rand()))], 1.0, wob=0, pool=0, taper=(0, .7)) for i in (-1, 0, 1)]
        if role == 'Mage':          # a tower that leans to listen; its door is round the back, its tip has bent with age
            body([(-15, 0), (-13, 22), (-8, 44), (10, 46), (14, 22), (17, 0)]); stones(-12, 10, 3, 40, 16); fall([(6, 44), (12, 44)], [(9, 2), (16, 2)], 12, w=1.2, shade=.8)
            tip = [(-19, 39), (-12, 55), (-6, 74), (4, 92), (17, 102), (27, 99), (30, 91), (24, 95), (15, 91), (11, 76), (15, 58), (22, 41), (4, 36)]; body(tip, (.86, .86, .84), 2.1); fall([(-5, 78), (3, 88), (12, 84)], [(-17, 40), (2, 38), (20, 42)], 26, .05, 1)
            glow([(-3, 25), (-2, 33), (2, 35), (5, 32), (5, 25)]); pen([(1, 25), (1, 34)], .9, wob=0)
            for k in range(6): x = -44 + k * 5; pen([(x, -4 - 3 * math.sin(k)), (x + 1, 8 + 6 * g.rand())], 2.4, wob=.2)
            pen([(38, -4), (39, 40), (34, 49), (40, 56), (46, 49), (42, 44)], 2.6); tuft(28, -3); smoke(33, 96, 3, 74)
        elif role == 'Healer':      # she lives inside a tree that is still growing
            body([(-30, -3), (-20, 5), (-17, 22), (-20, 38), (20, 40), (17, 22), (21, 6), (33, -4), (14, 0), (0, -2), (-14, 0)]); fall([(-14, 38), (16, 39)], [(-19, 2), (22, 2)], 30, w=1.2, shade=.45)
            for sx, c in ((-24, 44), (24, 47), (-10, 60), (13, 62), (1, 45)):
                th = np.linspace(0, 2 * math.pi, 15)[:-1]; q = [(sx + 19 * math.cos(t) * (1 + .13 * math.sin(4 * t + sx)), c + 14 * math.sin(t) * (1 + .12 * math.sin(3 * t))) for t in th]; body(q, (.93, .93, .89), 1.8)
                for k in range(4): a = -.9 + k * .4; x, y = sx + 13 * math.cos(a), c + 9 * math.sin(a); pen([(x, y + 2), (x - 5, y - 4)], 1.1, wob=0, pool=0)
            th = np.linspace(0, math.pi, 10); q = [(8 * math.cos(t), 2 + 17 * math.sin(t)) for t in th]; dark(q); glow([(-3, 23), (-3, 28), (3, 28), (3, 23)])
            for x in (-14, 15): pen([(x, 32), (x + 1, 22)], 1.2); pen([(x - 2, 22), (x + 1, 17), (x + 4, 22)], 1.2)     # bundles hung to dry
            for m in range(3):
                for k in range(5): tuft(42 + k * 7, -8 + m * 8, 5)
            for k in range(3): x = -58 + k * 12; q = [(x + 5 * math.cos(t), -4 + 12 * math.sin(t)) for t in th]; body(q, main=False, w=1.5); pen([(x - 4, 2), (x + 4, 2)], 1.0)
        elif role == 'Teacher':     # a ship that came ashore keel upward, and stayed
            hull_ = [(-58, 10), (-62, 26), (-70, 41), (-62, 38), (-48, 36), (-20, 41), (10, 42), (40, 37), (56, 40), (68, 47), (61, 29), (56, 10)]; body([(-52, 0), (-52, 12), (52, 12), (52, 0)]); body(hull_, (.90, .88, .84), 2.2)
            for v in (.28, .52, .76): pen([(-60 + 2 * v, 10 + 17 * v), (-30, 10 + 28 * v), (5, 10 + 31 * v), (35, 10 + 27 * v), (60 - 2 * v, 10 + 20 * v)], 1.2)
            for x in range(-46, 52, 13): pen([(x, 10), (x + 1, 24), (x + 2 - x * .05, 38)], 1.2)
            for x in (-40, -14, 38): dark([(x - 2, 3), (x - 2, 8), (x + 2, 8), (x + 2, 3)])
            glow([(8, 0), (8, 11), (17, 11), (17, 0)])
            for k in range(8): t = math.pi * (.12 + .76 * k / 7); x, y = 8 + 46 * math.cos(t), -8 - 15 * math.sin(t); body([(x - 4, y), (x - 3, y + 6), (x + 3, y + 6), (x + 4, y)], main=False, w=1.3)
        elif role == 'Smith':       # half under the hill; the chimney is older than the house
            m = [(-52, -3), (-40, 13), (-22, 27), (2, 31), (26, 26), (46, 11), (56, -4)]; body(m, (.94, .93, .89), 2.1); fall([(4, 30), (24, 26)], [(14, 0), (52, -2)], 22, w=1.2, shade=.6); [tuft(x, y, 5) for x, y in ((-34, 17), (-12, 29), (12, 29), (36, 18))]
            q = [(16, 22), (18, 52), (14, 74), (29, 76), (30, 52), (36, 20)]; body(q, (.86, .85, .83)); stones(18, 28, 24, 70, 14); fall([(26, 72), (29, 72)], [(29, 22), (35, 22)], 12, w=1.2, shade=.9)
            th = np.linspace(0, math.pi, 12); body([(-8 + 19 * math.cos(t), 21 * math.sin(t)) for t in th], (.88, .87, .85)); glow([(-8 + 12 * math.cos(t), 14 * math.sin(t)) for t in th]); smoke(22, 78, 8, 130, 1.35)
            dark([(66, -9), (69, -3), (60, 3), (86, 3), (78, -3), (82, -9)])
            for k in range(7): x, y = -76 + (k % 4) * 8 + (k > 3) * 4, -8 + (k > 3) * 7; t = np.linspace(0, 6.3, 10); pen(list(zip(x + 3.8 * np.cos(t), y + 3.8 * np.sin(t))), 1.3, wob=.2)
        elif role == 'Baker':       # three old stone domes, warm to the hand all year
            th = np.linspace(0, math.pi, 14)
            for cx, r, hh in ((-26, 19, 30), (24, 17, 26), (0, 24, 48)):
                q = [(cx + r * math.cos(t) * (1 - .12 * math.sin(t)), hh * math.sin(t) ** .8) for t in th]; body(q, (.94, .92, .88))
                for v in np.arange(.14, .9, .16): w_ = r * math.sqrt(max(.02, 1 - v ** 2)) * .95; pen([(cx - w_, hh * v), (cx, hh * v - 2.4), (cx + w_, hh * v)], 1.0, a=.8, pool=0)
                fall([(cx, hh * .95), (cx + 3, hh * .9)], [(cx + r * .2, 1), (cx + r * .9, 1)], 10, w=1.15, shade=.8)
            glow([(10 * math.cos(t), 15 * math.sin(t)) for t in th]); dark([(-29, 0), (-29, 9), (-23, 9), (-23, 0)]); smoke(0, 48, 5, 84); smoke(24, 27, 2, 44)
            for k in range(4): body([(46 + k * 9, -6), (47 + k * 9, -1), (52 + k * 9, -1), (53 + k * 9, -6)], main=False, w=1.2)
        elif role == 'Fisher':      # a hut on legs under the ribs of something that swam here once
            for sd in (-1, 1): pen([(sd * 47, -6), (sd * 49, 24), (sd * 35, 53), (sd * 6, 66)], 4.0, wob=.3); pen([(sd * 37, -2), (sd * 38, 26), (sd * 27, 47), (sd * 8, 57)], 3.0, wob=.3)
            for x in (-20, -7, 8, 21): pen([(x, 14), (x * 1.15, -4)], 2.3)
            body([(-24, 12), (-23, 28), (24, 29), (25, 12)]); body([(-31, 25), (-18, 40), (-2, 49), (4, 48), (20, 41), (32, 26), (2, 28)], (.86, .85, .82), 2.1); fall([(-16, 40), (2, 46), (18, 40)], [(-28, 27), (2, 29), (30, 27)], 26); dark([(-4, 13), (-4, 24), (4, 24), (4, 13)]); glow([(12, 18), (12, 23), (17, 23), (17, 18)])
            pen([(-4, 12), (-14, -4)], 1.5); pen([(2, 12), (-8, -4)], 1.5); [pen([(-5.5 - 2 * k, 10 - 3.4 * k), (-.5 - 2 * k, 10 - 3.4 * k)], 1.1, wob=.1) for k in range(4)]
            for k in range(6): pen([(50, 26 - 3.6 * k), (62, 20 - 4 * k), (76, 26 - 4 * k)], 1.0)
            for k in range(6): pen([(51 + k * 5, 24 - 4 * math.sin(k / 5 * math.pi)), (52 + k * 4.6, 2 + 2 * math.sin(k))], 1.0)
            pen([(77, 28), (78, -6)], 2.2)
        elif role == 'Weaver':      # roof to the ground, and threads from it to everything
            body([(-27, -2), (-17, 22), (-8, 46), (-1, 68), (3, 78), (6, 67), (12, 45), (21, 22), (31, -3), (14, 0), (0, 1), (-14, 0)], (.90, .89, .85), 2.1); fall([(-4, 58), (3, 74), (7, 60)], [(-24, 1), (2, 34), (28, 0)], 34, .04, 1)
            body([(-10, 0), (-7, 18), (1, 32), (9, 18), (12, 0)], w=1.6); dark([(-3, 0), (-2, 12), (4, 13), (5, 0)]); glow([(-1, 18), (1, 23), (4, 18)])
            P_ = [(-62, 34), (-48, -8), (52, -10), (68, 32), (44, 58)]
            for x, y in P_: pen([(x, y - 30 if y > 20 else y - 8), (x + 1, y + 6)], 2.0)
            for x, y in P_:
                for k in range(3): pen([(3, 77 - 7 * k), ((x + 3) / 2, (y + 77) / 2 - 7 - 5 * k), (x, y + 4 - 3 * k)], .95, a=.9, wob=.2, pool=0)
            for k in range(3): x = 50 + k * 7; pen([(x, 23 - k * -2), (x + 1, 8), (x + 5, 7), (x + 6, 25 + k * 2)], 1.3)
        elif role == 'Herder':      # an old barrow. He asked before moving in
            m = [(-50, -3), (-36, 17), (-14, 30), (12, 31), (34, 19), (50, -3)]; body(m, (.94, .93, .88), 2.1); [tuft(x, y, 5) for x, y in ((-30, 21), (-8, 31), (14, 31), (30, 21), (-42, 6), (41, 7))]; fall([(10, 30), (28, 22)], [(18, 0), (47, -2)], 22, w=1.15, shade=.6)
            body([(-17, -2), (-19, 20), (-11, 22), (-9, -2)], (.86, .86, .84)); body([(10, -2), (11, 22), (19, 19), (18, -2)], (.86, .86, .84)); body([(-24, 19), (-22, 28), (22, 29), (25, 20)], (.88, .88, .86), 2.1); dark([(-9, -1), (-10, 19), (11, 19), (10, -1)]); glow([(-3, -1), (-3, 8), (3, 8), (3, -1)])
            pen([(-3, 29), (-13, 36), (-16, 47), (-10, 53)], 2.6, taper=(0, .6)); pen([(4, 29), (14, 36), (17, 47), (11, 53)], 2.6, taper=(0, .6))
            t = np.linspace(0, 2 * math.pi, 26); f = np.stack([X + 86 + 33 * np.cos(t), Y + 2 + 17 * np.sin(t)], 1); self.pen(f[2:], 1.4, rng=g, faded=False); [self.pen([q + [0, 2], q - [0, 10]], 1.7, rng=g, wob=.1, faded=False, pool=0) for q in f[2::2]]; [self.sheep(X + 74 + 9 * k, Y - 3 + 7 * (k % 3) * .9, g) for k in range(5)]
        else:                       # Home: small, crooked, lit
            body([(-23, 0), (-24, 19), (24, 20), (25, 0)]); stones(-20, 22, 2, 16, 12); body([(-34, 15), (-25, 33), (-14, 50), (-6, 47), (8, 45), (17, 51), (27, 33), (36, 14), (18, 18), (0, 19), (-18, 18)], (.92, .90, .85), 2.2); fall([(-14, 48), (2, 45), (17, 48)], [(-31, 17), (0, 20), (33, 16)], 40, .03, 1, shade=.45)
            body([(10, 44), (10, 60), (18, 61), (18, 47)], (.88, .87, .85), main=False); smoke(14, 62, 4, 80); glow([(-6, 0), (-6, 15), (4, 16), (4, 0)]); dark([(-17, 6), (-17, 12), (-12, 12), (-12, 6)]); dark([(12, 6), (12, 12), (17, 12), (17, 6)])
            for k in range(3): x = 36 + k * 11; body([(x - 3, 5), (x - 5, 0), (x - 3, -5), (x + 3, -5), (x + 5, 0), (x + 3, 5)], main=False, w=1.4)
            pen([(-52, -4), (-48, 22), (-52, 48), (-40, 66)], 4.2); pen([(-50, 36), (-62, 52), (-66, 64)], 2.6); pen([(-50, 46), (-36, 56), (-22, 70)], 2.4); pen([(-40, 66), (-42, 78)], 1.8); pen([(-62, 52), (-72, 56)], 1.6); pen([(-36, 56), (-24, 58)], 1.5)
        self.flue = None; return OUT

    def sheep(self, x, y, g):
        t = np.linspace(0, 2 * math.pi, 9); q = np.stack([x + 5 * np.cos(t), y + 3.2 * np.sin(t)], 1); self.erase(q); self.wash(q, (1, .99, .95)); self.pen(q, 1.0, rng=g, wob=.3, step=1.5, pool=0); self.blot(x + 5.5, y - 1.5, 1.8, rng=g)
        for d in (-2.5, 2.5): self.pen([(x + d, y + 3), (x + d, y + 6)], 1.0, rng=g, wob=0, pool=0)

    def boat(self, x, y, s, g):
        q = [(x - s, y - s * .32), (x - s * .6, y + s * .12), (x + s * .5, y + s * .14), (x + s * 1.05, y - s * .42), (x + s * .4, y - s * .14), (x - s * .4, y - s * .12)]
        self.erase(q); self.wash(q, (.84, .72, .56)); self.pen(chaikin(np.array(q + [q[0]], np.float32), 1), 1.6, rng=g, wob=.2, step=2, faded=False); self.pen([(x - s * .7, y - s * .08), (x + s * .7, y - s * .06)], 1.0, rng=g, wob=.2, faded=False)

    # ---------- the sea ----------
    def sea(self):
        """The coast in a heavy line, and the water lined round it as the Great Chart has it."""
        r = seeded(self.seed, 'sea'); f = blur(self.land.astype(np.float32), 1.6)
        for c in contours(f, .5):
            c = c * 2
            if len(c) < 30: continue
            i = np.clip(c.astype(int) // 2, 0, [W // 2 - 1, H // 2 - 1]); lowly = np.array([self.high[max(0, b - 4):b + 5, max(0, a - 4):a + 5].max() < 40 for a, b in i]); n = 0
            while n < len(c) - 2:
                if not lowly[n]: n += 1; continue
                e = n
                while e < len(c) and lowly[e] and e - n < 90: e += 1
                if e - n > 4: self.pen(c[n:e + 1][::2], 3.3, rng=r, wob=1.1, taper=(.05, .05), step=4, faded=False)
                n = e
            for k in range(0, len(c), 5):                         # broken rock along it
                if lowly[k] and r.rand() < .6: x, y = c[k]; L = 6 + 12 * r.rand(); self.pen([(x + r.randn() * 2, y - 2), (x + r.randn() * 3, y - L)], 1.3, a=.85, rng=r, wob=.2, taper=(0, .6), pool=0, faded=False)
        for _ in range(9000):                                     # skerries, thick off the points
            x, y = r.rand() * W, r.rand() * H; o_ = self.off[min(H // 2 - 1, int(y / 2)), min(W // 2 - 1, int(x / 2))]
            if not 9 < o_ < 64 or math.sin(x * .0061 + 1) + math.sin(y * .0073 + 2) + math.sin((x + y) * .013) < 1.25 or r.rand() < .45: continue
            z = 1.5 + 5.5 * r.rand() ** 3; t = np.linspace(0, 6.283, 8); q = np.stack([x + z * 1.3 * np.cos(t) * (1 + .25 * r.randn(8)), y + z * np.sin(t) * (1 + .25 * r.randn(8))], 1); q[-1] = q[0]
            self.inked(q) if z < 3 else self.pen(q, 1.5, rng=r, wob=.2, pool=0, faded=False)
        d = blur(np.minimum(self.off, 400).astype(np.float32), 5)
        for k in range(1, 5):
            for c in contours(d, 11 * k + 3.0 * k * k):
                c = c[::2] * 2; a = r.randint(6)
                while a < len(c) - 4: n = 9 + r.randint(34); self.pen(c[a:a + n], 1.6 - .1 * k, a=.78 - .075 * k, rng=r, wob=.6, taper=(.25, .35), pool=0, step=5, faded=False); a += n + r.randint(1, 3 + 2 * k)

    # ---------- the old secrets ----------
    def crown(self, X, cy, s, rng, wt=1.7):
        n = 8 + rng.randint(4); a0 = rng.rand() * 6; pts = []
        for i in range(n):
            a = a0 + (i + .16 * rng.randn()) * 2 * math.pi / n; R = s * (.66 + .14 * rng.rand()); q = s * (.36 + .1 * rng.rand())
            for t in (-1.25, -.75, -.25, .25, .75, 1.25): pts.append((X + R * math.cos(a) + q * math.cos(a + t), cy + (R * math.sin(a) + q * math.sin(a + t)) * .85))
        pts.append(pts[0]); p = np.array(pts, np.float32); self.erase(p); self.wash(p, (.90, .92, .82), True); self.pen(p, wt, rng=rng, wob=.3, taper=(.15, .15), step=2, pool=0, faded=False)
        for i in range(int(s * .5)): t = -.5 + 2.1 * rng.rand(); r_ = s * (.35 + .55 * rng.rand()); x, y = X + r_ * math.cos(t), cy + r_ * .85 * math.sin(t); self.pen([(x, y - s * .12), (x - s * .15, y + s * .12)], 1.15, a=.85, rng=rng, wob=0, taper=(.1, .5), pool=0, faded=False)

    def wonders_(self, T):
        """What was here before the town: the oldest tree, the empty crater, the bones."""
        X, Y = self.oldest = self.at(*[320 * a + 285 * b for a, b in ((self.c0, self.s0), (-self.s0, self.c0))])
        def tree(X=X, Y=Y):
            g = seeded(self.seed, 'oldest'); pen = lambda q, w=2.0, **o: self.pen(q, w, rng=g, **{**dict(wob=.5, pool=0, faded=False), **o}); self.base = [(X - 60, Y + 8), (X, Y + 24), (X + 60, Y + 8)]
            q = [(X - 92, Y + 22), (X - 58, Y + 4), (X - 36, Y - 34), (X - 30, Y - 95), (X - 58, Y - 170), (X + 62, Y - 170), (X + 30, Y - 98), (X + 38, Y - 36), (X + 62, Y + 6), (X + 98, Y + 20), (X + 44, Y + 17), (X + 16, Y + 28), (X - 14, Y + 18), (X - 44, Y + 28)]; q = [tuple(z) for z in chaikin(np.array(q, np.float32), 2, True)]; self.erase(q); self.wash(q, (.80, .74, .66), True); pen(q + q[:1], 2.8)
            for k in range(46): u = g.rand() * 2 - 1; pen([(X + u * 27, Y - 150 + 30 * g.rand()), (X + u * 25, Y - 90), (X + u * 33, Y - 36), (X + u * (48 + 22 * abs(u)), Y + 12)][:2 + g.randint(3)], 1.0 + 1.3 * max(0, u), a=.85, taper=(.2, .5))
            th = np.linspace(0, math.pi, 12); z = [(X - 4 + 15 * math.cos(t), Y - 14 - 40 * math.sin(t)) for t in th]; z = [(X + 13, Y + 10)] + z + [(X - 21, Y + 10)]; self.items.append(('poly', np.array(z, np.float32), 'sepia', .95)); z = [(X - 4 + (a + 4 - X) * .5, Y + 8 + (b - Y - 8) * .56) for a, b in z]; self.erase(z); self.wash(z, (1, .68, .32), True)
            C_ = sorted([(X + 158 * math.cos(a) * u, Y - 232 + 92 * math.sin(a) * u, 38 + 20 * g.rand()) for a, u in [(g.rand() * 6.283, g.rand() ** .5) for _ in range(44)]], key=lambda q: q[1])
            for a in (-1, 1): pen([(X + a * 20, Y - 120), (X + a * 80, Y - 180), (X + a * 128, Y - 190)], 7, taper=(0, .7))
            for a, b, s in C_: self.crown(a, b, s, g)
            for k in range(26): x = X + g.randn() * 80; y = Y - 160 + g.rand() * 14; pen([(x, y), (x + g.randn() * 3, y + 26 + 46 * g.rand())], 1.0, a=.7, taper=(.1, .6))
        T.append((Y + 20, tree))
        for k in range(11):                                       # stones standing about it
            a = k / 11 * 6.283 + .2; x, y = X + 118 * math.cos(a), Y + 26 + 50 * math.sin(a)
            def stone(x=x, y=y, k=k):
                g = seeded(self.seed, 'st%d' % k); w, h = 6 + 3 * g.rand(), 26 + 22 * g.rand(); l = g.randn() * 5; self.base = [(x - w, y), (x + w, y)]; q = [(x - w, y), (x - w * .8 + l, y - h), (x + w * .4 + l, y - h - 5), (x + w, y)]; self.erase(q); self.wash(q, (.85, .83, .79), True); self.pen(q + q[:1], 1.9, rng=g, wob=.4, pool=0, faded=False)
                for u in range(5): z = y - h * (.15 + .16 * u); self.pen([(x + w * .7 + l * .4, z), (x + 1, z + 6)], 1.1, rng=g, wob=.1, pool=0, faded=False)
            T.append((y, stone))
        cx, cy = self.cone['cx'], self.cone['cy']; pen = lambda q, w=1.8, **o: self.pen(q, w, rng=g, **{**dict(wob=.35, pool=0, faded=False), **o})
        g = seeded(self.seed, 'mouth'); th = np.linspace(0, 6.2832, 73)[:-1]      # the crater: a torn lip, bare rock, and no floor to be seen
        rim = [(cx + isle.MOUTH[0] * math.cos(t), cy + isle.MOUTH[1] * math.sin(t) - (isle.TALL + isle.lip(t)) * 1.0 + g.randn() * 4) for t in th]
        rim = np.array(rim); self.erase(rim); self.wash(rim, (.86, .83, .77), True); mid = rim.mean(0) + [0, 46]; self.mouth = [float(mid[0]), float(mid[1])]
        self.inked(mid + (rim - mid) * (.60 + .07 * np.sin(th * 7) + .05 * np.sin(th * 17 + 1))[:, None], .96)
        for k in range(260):                                      # rock ribs falling from the far lip into the dark
            t = math.pi * (1 + g.rand()); a = np.array([np.interp(t, th, rim[:, 0]), np.interp(t, th, rim[:, 1])]); d = mid - a; L = .12 + .42 * g.rand(); pen([tuple(a + d * .02), tuple(a + d * L * .5 + [g.randn() * 2, 0]), tuple(a + d * L)], 2.2 + 2.4 * g.rand(), taper=(.02, .8))
        for k in range(0, 72, 6): pen([tuple(v) for v in np.vstack([rim, rim[:1]])[k:k + 7]], 3.4)
        # the bones: where there is most empty shore by the sea
        w8 = np.zeros((H // 8, W // 8), bool); 
        for x, y in self.pts: w8[int(y / 8), int(x / 8)] = True
        dw = edt(~w8) * 8; dl = np.asarray(Image.fromarray((self.inn * (self.high < 20)).astype(np.float32)).resize((W // 8, H // 8), Image.BILINEAR)); f = np.minimum(dw, dl * 1.2); f[:TOWN // 8 + 60] = 0; j, i = np.unravel_index(np.argmax(blur(f.astype(np.float32), 3)), f.shape); bx, by = i * 8., j * 8.; self.bones = (bx, by, float(f[j, i])); z = min(1.25, max(.55, f[j, i] / 105))
        def bones():
            g = seeded(self.seed, 'bones'); pen = lambda q, w=2.0, **o: self.pen([(bx + a * z, by + b * z) for a, b in q], w * z ** .5, rng=g, **{**dict(wob=.4, pool=0, faded=False), **o}); self.base = [(bx, by + 30)]
            sp = chaikin(np.array([(-190, 34), (-140, -6), (-70, -22), (0, -12), (70, 8), (130, 2), (175, -26), (205, -58)], np.float32), 3)
            for k in range(4, len(sp) - 14, 4):
                u = k / len(sp); L = 74 * math.sin(math.pi * min(1, u * 1.15)) ** .8 + 6; x, y = sp[k]
                for a in (-1, 1): pen([(x, y), (x + a * L * .35 - 6, y - L * .55), (x + a * L * .52 - 12, y - L * (.95 if a < 0 else .62)), (x + a * L * .34 - 20, y - L * (1.18 if a < 0 else .3))], 3.0 * (.5 + .5 * math.sin(math.pi * u)), taper=(0, .75))
            pen(sp, 4.6)
            for k in range(2, len(sp), 2): x, y = sp[k]; pen([(x - 3, y - 6), (x + 2, y + 5)], 1.6)
            k_ = [(200, -52), (212, -84), (246, -92), (300, -66), (322, -48), (300, -42), (262, -44), (236, -34), (212, -34)]; q = [(bx + a * z, by + b * z) for a, b in k_]; self.erase(q); self.wash(q, (.97, .95, .90), True); pen(k_ + k_[:1], 2.6); pen([(216, -84), (196, -112), (170, -120)], 4.0, taper=(0, .8)); pen([(232, -90), (222, -116), (200, -132)], 3.4, taper=(0, .8)); self.blot(bx + 244 * z, by - 70 * z, 6 * z, rng=g); self.blot(bx + 296 * z, by - 60 * z, 2.5 * z, rng=g); pen([(236, -30), (276, -24), (314, -30)], 2.4)
            for a in range(8): pen([(258 + a * 7, -44), (260 + a * 7, -35)], 1.4, taper=(0, .7))
        T.append((by + 30, bones))
        g = seeded(self.seed, 'peak'); X, Y = self.mouth[0], self.mouth[1] - 14                # breath from the mountain, and cloud about its shoulders
        for x, y, w in ((X - 430, Y + 900, 180), (X + 400, Y + 640, 190), (X + 60, Y + 1130, 130)):
            q = []; n = 9
            for i in range(n): a = math.pi * (1 - i / (n - 1)); cx_, cy_ = x + w * .8 * math.cos(a), y - w * .15 * math.sin(a) * (1 + .4 * g.randn()); R_ = w * (.11 + .06 * math.sin(a) + .03 * g.rand()); q += [(cx_ + R_ * math.cos(t), cy_ - R_ * .8 * math.sin(t)) for t in np.linspace(math.pi * .95, .05 * math.pi, 7)]
            self.erase(q + [(x + w, y + 9), (x - w, y + 9)]); [self.pen(q[i * 7:i * 7 + 7], 1.7, rng=g, wob=.3, taper=(.2, .35), pool=0, faded=False) for i in range(n)]
            for i in range(6): a = x - w + g.rand() * w * 1.3; self.pen([(a, y + 6 + 5 * g.rand()), (a + w * .3, y + 4 + 5 * g.rand()), (a + w * .55, y + 8)], 1.1, a=.65, rng=g, wob=.4, pool=0, faded=False)

    # ---------- lettering ----------
    def letter(self, ntree):
        r = seeded(self.seed, 'letters'); self.say = lambda w_: (lambda n0: (self.text(w_, 0, 0, 100, rng=r, faded=False, hand='italic', track=.5, w=12.5), ''.join('M' + 'L'.join('%d %d' % (a, b) for a, b in q[1]) + 'Z' for q in self.items[n0:]), self.items.__delitem__(slice(n0, None)))[1])(len(self.items)); self.key = [self.say('The Key'), self.text_width('The Key', 100, .5, 'italic')]; put = lambda s, x, y, size, **o: self.text(s, x, y, size, rng=r, faded=False, **o)
        for s in self.spots:
            if s.get('look'): continue
            n0 = len(self.items); size = 100; tw = self.text_width(s['role'], size, .5, 'italic'); put(s['role'], 0, 0, size, hand='italic', track=.5, w=12.5)
            s['name'] = ''.join('M' + 'L'.join('%d %d' % (a, b) for a, b in q[1]) + 'Z' for q in self.items[n0:]); del self.items[n0:]; s['wide'] = tw

    # ---------- the drawings that stand up ----------
    def stand(self, out, K=3, wide=1536):
        """Each house, tree and special place as its own drawing, folded along the foot of its walls. A band of the sheet shares a picture."""
        rng = np.random.RandomState(4); grain = blur(rng.rand(1400, 1400).astype(np.float32), 1.1); grain = np.clip(.93 + (grain - grain.mean()) / grain.std() * .13, .5, 1.06); BAND, COL = 170, 680; bands = {}
        for n, (a, b, base) in enumerate(self.cards): bands.setdefault((int(max(q[1] for q in base) // BAND), int(np.clip(np.mean([q[0] for q in base]), 0, W - 1) // COL)), []).append((a, b, base))
        order = sorted(bands)
        def one(no):
            k = order[no]; rng = np.random.RandomState(no + 9); pics = []
            for a, b, base in bands[k]:
                it = self.items[a:b]; P = np.vstack([np.asarray(q[1]) for q in it]); x0, y0 = np.floor(P.min(0)) - 2; x1, y1 = np.ceil(P.max(0)) + 2; w, h = int(x1 - x0), int(y1 - y0); s = K * 2; w = min(w, (wide - 4) // K); h = min(h, 1300); col = Image.new('RGB', (w * s, h * s), (255, 255, 255)); cd = ImageDraw.Draw(col); al = Image.new('L', col.size, 0); ad = ImageDraw.Draw(al); ink = Image.new('L', col.size, 0); nk = ImageDraw.Draw(ink); f = self.fade_at(*base[0])
                for kind, q, c, o in it:
                    z = [((float(u) - x0) * s, (float(v) - y0) * s) for u, v in q]
                    if len(z) < 3: continue
                    if kind == 'wash': cd.polygon(z, fill=tuple(int(255 * (1 - (1 - min(1, v)) * f)) for v in c)); ad.polygon(z, fill=255)
                    elif c == 'paper': nk.polygon(z, fill=0); cd.polygon(z, fill=(255, 255, 255)); ad.polygon(z, fill=255)
                    else: nk.polygon(z, fill=int(255 * o))
                sz = (w * K, h * K); c_ = np.asarray(col.resize(sz, Image.BOX), np.float32) / 255; a_ = np.asarray(al.resize(sz, Image.BOX), np.float32) / 255; i_ = np.asarray(ink.resize(sz, Image.BOX), np.float32) / 255 * .95; u, v = rng.randint(0, 200, 2); g = np.resize(grain[u:u + sz[1], v:v + sz[0]], (sz[1], sz[0])) if sz[1] + u > 1400 or sz[0] + v > 1400 else grain[u:u + sz[1], v:v + sz[0]]
                i_ = np.clip(i_ * g, 0, 1); c_ = 1 - (1 - np.stack([blur(c_[:, :, j].astype(np.float32), 1.6) for j in range(3)], 2)) * (2 - g)[:, :, None]; rgb = c_ * (1 - i_[:, :, None] * (1 - np.array(C.INK['sepia'], np.float32) / 255 / (np.array(PAPER) / 255))); A = 1 - (1 - a_) * (1 - i_); solo = (np.array(C.INK['sepia'], np.float32) / np.array(PAPER)); rgb = np.where(a_[:, :, None] > .5, rgb, solo)
                pics.append((np.clip(np.dstack([rgb, A]), 0, 1), x0, y0, w, h, base))
            x = y = row = 0; at = {}
            for i in sorted(range(len(pics)), key=lambda i: -pics[i][4]):
                w, h = pics[i][3] * K + 4, pics[i][4] * K + 4
                if x + w > wide and x: x = 0; y += row; row = 0
                at[i] = (x + 2, y + 2); x += w; row = max(row, h)
            high = -(-(y + row) // 8) * 8; sheet = np.zeros((high, wide, 4), np.float32); V = []; I = []
            for i, (px, x0, y0, w, h, base) in enumerate(pics):
                ax, ay = at[i]; sheet[ay:ay + px.shape[0], ax:ax + px.shape[1]] = px; xs = sorted(base); foot = [xs[0]]
                if len(xs) > 2:                                   # the near side of the footprint: left corner, near corner, right corner
                    L_, R_ = xs[0], xs[-1]; foot = [L_] + [q for q in xs[1:-1] if q[1] > L_[1] + (R_[1] - L_[1]) * (q[0] - L_[0]) / max(R_[0] - L_[0], .1) + .5] + [R_]
                fx, fy = [q[0] for q in foot], [q[1] for q in foot]; cols = [x0] + [q for q in fx if x0 + 1 < q < x0 + w - 1 and len(foot) > 1] + [x0 + w]; o = len(V)
                for X in cols:
                    F = float(np.interp(X, fx, fy))
                    for Y in (y0, min(max(F, y0), y0 + h), y0 + h): V.append((X, F, F - Y, (ax + (X - x0) * K) / wide, (ay + (Y - y0) * K) / high))
                for c in range(len(cols) - 1):
                    for r_ in (0, 1): p = o + c * 3 + r_; I += [p, p + 1, p + 4, p, p + 4, p + 3]
            im = Image.fromarray((sheet * 255 + .5).astype(np.uint8), 'RGBA'); im.save(os.path.join(out, 'c%d.webp' % no), quality=78, alpha_quality=90, method=3)
            for nm, dv, ql in (('d', 2, 74), ('e', 6, 72)):
                q = sheet.copy(); q[:, :, :3] *= q[:, :, 3:]; q = np.dstack([np.asarray(Image.fromarray(q[:, :, j]).resize((wide // dv, high // dv), Image.BOX)) for j in range(4)]); q[:, :, :3] /= np.maximum(q[:, :, 3:], 1e-3); Image.fromarray((np.clip(q, 0, 1) * 255 + .5).astype(np.uint8), 'RGBA').save(os.path.join(out, '%s%d.webp' % (nm, no)), quality=ql, alpha_quality=88, method=4)
            return [k[0] * BAND, (k[0] + 1) * BAND, len(V), len(I), high, k[1] * COL, (k[1] + 1) * COL], np.array(V, '<f4').tobytes() + np.array(I, '<u4').tobytes()
        from multiprocessing import get_context
        global _strip; _strip = one
        with get_context('fork').Pool(min(4, os.cpu_count() or 1)) as pool: R_ = pool.map(_run, range(len(order)), 1)
        open(os.path.join(out, 'stand.bin'), 'wb').write(b''.join(b for _, b in R_)); return [m for m, _ in R_]

    # ---------- colour and ink ----------
    def picture(self, K, sink):
        """Paints the sheet at K times its size, a strip at a time, and hands each strip to sink(y, pixels)."""
        pp_ = self.paper(); lo_ = np.stack([blur(pp_[:, :, c].astype(np.float32), 40) for c in range(3)], 2); paper = (np.clip(pp_ / lo_ * np.array(PAPER, np.float32) / 255, 0, 1) * 255).astype(np.uint8); wash = Image.new('RGB', (W * K, H * K), (255, 255, 255)); wd = ImageDraw.Draw(wash)
        for kind, poly, ink, a in self.items:
            if kind == 'wash': wd.polygon([((float(x) - 1.0) * K, (float(y) + .8) * K) for x, y in poly], fill=tuple(int(255 * min(1, c)) for c in ink))
        rng = seeded(self.seed, 'wash'); n8 = lambda c, o: fbm(rng, (H // 8, W // 8), c, o, .55); g1, g2, mo, we, fa = n8(42, 4), n8(22, 3), fbm(rng, (H // 3, W // 3), 34, 5, .6), fbm(rng, (H // 2, W // 2), 22, 4, .6), blur(self.fade, 6)
        step = 900; pad = 24; es = isle.gauss(self.rise, 1.1); gyy, gxx = np.gradient(es, isle.G); lit = .5 + .75 * (gxx + gyy * .15) / np.sqrt(1 + gxx ** 2 + gyy ** 2); j_ = np.clip(self.seen_y / isle.G, 0, es.shape[0] - 1).astype(int); i_ = np.minimum(np.arange(W // 2) * 2 // isle.G, es.shape[1] - 1)[None, :]; tone = np.where(self.high > 14, np.clip(.62 - lit[j_, i_], 0, .6), 0); tone = tone * 0; tone = blur(tone.astype(np.float32), 3)
        lnd = blur(self.land.astype(np.float32), .8)[:, :, None]; sea_ = np.exp(-blur(np.minimum(self.off, 900).astype(np.float32), 4) / 80)[:, :, None] * .72; P0 = np.array(PAPER, np.float32); B = (1 + (np.array((178, 206, 186)) / P0 - 1) * sea_) * (1 - lnd) + (np.array((241, 227, 193)) / P0 * (1 - tone[:, :, None] * np.array((.36, .42, .50)))) * lnd
        Image.fromarray(np.uint8(np.clip(B * 180, 0, 255)))
        ink = [(np.asarray(p), k, a, float(p[:, 1].min()), float(p[:, 1].max())) for t, p, k, a in self.items if t != 'wash']
        im = Image.new('L', (W // 2, H // 2), 0); dd_ = ImageDraw.Draw(im)
        for c in self.woods: dd_.polygon([(float(x) / 2, float(y) / 2) for x, y in c], fill=255)
        wood = np.asarray(im, np.float32) / 255; wood = wood * (self.lane < .4); far_ = blur(wood, 26); edge_ = np.clip(1.25 - far_ * 1.25, 0, 1) * wood; wood = blur(wood, 2.2); edge_ = blur(edge_, 3)
        def strip(n):
            y0, y1 = n * step, min(H * K, (n + 1) * step); a0, a1 = max(0, y0 - pad), min(H * K, y1 + pad); hh, ww = a1 - a0, W * K; q = np.random.RandomState(n)
            def up(a): k = a.shape[0] / (H * K); return np.asarray(Image.fromarray(a).resize((ww, hh), Image.BICUBIC, box=(0, a0 * k, a.shape[1], a1 * k)))
            w = np.asarray(wash.crop((0, a0, ww, a1)), np.float32) / 255; yy = (np.arange(a0, a1, dtype=np.float32) / K)[:, None]
            wo = up(wood)[:, :, None]; ed = np.clip(up(edge_), 0, 1)[:, :, None]; ground = 1 - np.array([.012, .016, .03], np.float32) * wo
            bare = w.min(2) > .995; w = np.where(bare[:, :, None], ground, w).astype(np.float32); bs = np.stack([up(B[:, :, c]) for c in range(3)], 2)
            soft = np.stack([blur(w[:, :, c], .75 * K) for c in range(3)], 2); wide = np.stack([blur(w[:, :, c], 4 * K) for c in range(3)], 2); pool = np.clip(soft - wide, -.2, .2) * .35
            gran = blur(q.rand(hh, ww).astype(np.float32), .9 * K); st = np.clip(1 + 1.1 * (up(mo) - .5), .35, 1.5) * (1 + .7 * (gran - .5)); w = np.clip(1 - (1 - soft) * st[:, :, None] + pool, 0, 1)
            pp = np.asarray(Image.fromarray(paper).resize((ww, hh), Image.BICUBIC, box=(0, a0 / K, W, a1 / K)), np.float32) / 255; out = pp * bs * (1 - (1 - w) * np.clip(up(fa), 0, 1)[:, :, None])
            SS = 2; L = {k: Image.new('L', (ww * SS, hh * SS), 0) for k in C.INK}; D = {k: ImageDraw.Draw(v) for k, v in L.items()}
            for p, k, a, lo, hi in ink:
                if hi * K < a0 or lo * K > a1: continue
                z = p * (K * SS); z = [(float(x), float(y) - a0 * SS) for x, y in z]
                if k == 'paper': [d.polygon(z, fill=0) for d in D.values()]
                else: D[k].polygon(z, fill=int(255 * a))
            wear = (.72 + .4 * up(we)) * (.88 + .24 * blur(q.rand(hh, ww).astype(np.float32), .7 * K))
            for k, im in L.items():
                m = np.asarray(im.resize((ww, hh), Image.LANCZOS), np.float32) / 255
                if m.max() == 0: continue
                m = np.clip(m * wear, 0, 1) * .95; out = out * (1 - m[:, :, None] * (1 - np.array(C.INK[k], np.float32) / 255))
            sink(n, (np.clip(out[y0 - a0:y1 - a0], 0, 1) * 255 + .5).astype(np.uint8)); return n
        from multiprocessing import get_context
        n = -(-H * K // step); procs = []; cx = get_context('fork')
        global _strip; _strip = strip
        with cx.Pool(min(4, os.cpu_count() or 1)) as pool: pool.map(_run, range(n), 1)


def _run(n): return _strip(n)


PAPER = (225, 208, 170)      # the great chart's own paper, where the village lies on it
SIGN = 1
def pinewood(X, Y): return math.sin(X * .0043 + 1.1) + math.sin(Y * .0052 - 1.6 + X * .002) > .95


def hull(P):
    P = sorted((float(a), float(b)) for a, b in P)
    def half(P):
        o = []
        for p in P:
            while len(o) > 1 and (o[-1][0] - o[-2][0]) * (p[1] - o[-2][1]) - (o[-1][1] - o[-2][1]) * (p[0] - o[-2][0]) <= 0: o.pop()
            o.append(p)
        return o[:-1]
    return [[round(a), round(b)] for a, b in half(P) + half(P[::-1])]


_g = {}
def fb(v, X, Y):
    if 'a' not in _g: _g['a'] = fbm(seeded(v.seed, 'grass'), (H // 10, W // 10), 14, 3)
    return _g['a'][min(H // 10 - 1, int(Y // 10)), min(W // 10 - 1, int(X // 10))]


if __name__ == '__main__':
    ap = argparse.ArgumentParser(); ap.add_argument('plan'); ap.add_argument('out'); ap.add_argument('--seed', default='first'); ap.add_argument('--name', default='LOWHEARTH'); ap.add_argument('--scale', type=int, default=3); ap.add_argument('--isle', required=True, help="the island's outline, traced from the Great Chart: 8 pixels to a unit, corner at 535,550")
    o = ap.parse_args(); v = Village(json.load(open(o.plan)), o.seed, o.name, o.isle); v.draw(); os.makedirs(o.out, exist_ok=True); T = 900; K = o.scale; bands = v.stand(o.out); up_ = set(i for a, b, _ in v.cards for i in range(a, b)); marks = len(v.items); v.items = [q for i, q in enumerate(v.items) if i not in up_]
    def sink(n, px):
        im = Image.fromarray(px); im.resize((im.width // 2, im.height // 2), Image.LANCZOS).save(os.path.join(o.out, 'half-%02d.png' % n), compress_level=1)
        for c in range(-(-im.width // T)): im.crop((c * T, 0, min(im.width, c * T + T), im.height)).save(os.path.join(o.out, 'a%d-%d.webp' % (n, c)), quality=80, method=4)
    v.picture(K, sink); parts = [Image.open(os.path.join(o.out, 'half-%02d.png' % n)) for n in range(-(-H * K // T))]; im = Image.new('RGB', (W * K // 2, H * K // 2)); y = 0
    for n, p in enumerate(parts): im.paste(p, (0, y)); y += p.height; os.remove(os.path.join(o.out, 'half-%02d.png' % n))
    for r_ in range(-(-im.height // T)):
        for c in range(-(-im.width // T)): im.crop((c * T, r_ * T, min(im.width, c * T + T), min(im.height, r_ * T + T))).save(os.path.join(o.out, 'b%d-%d.webp' % (r_, c)), quality=80, method=4)
    im.resize((1360, 1360 * H // W), Image.LANCZOS).save(os.path.join(o.out, 'village.jpg'), quality=84, optimize=True, progressive=True)
    sh_ = max(contours(blur(np.pad(v.land, 4).astype(np.float32), 3), .5), key=lambda c: abs(C.area(c))) * 2 - 8
    json.dump(dict(key=v.key, shore=[[round(float(a)), round(float(b))] for a, b in sh_[::max(1, len(sh_) // 420)]], land=[241, 227, 193], vent=v.mouth, at=list(AT), per=PER, paper=list(PAPER), bands=bands, home=[round(float(q), 1) for q in v.at(*v.plan['homes'][0][:2])], size=[W, H], scale=K, tile=T, name=o.name, places=[{k: ([round(q, 3) if isinstance(q, float) else q for q in x] if isinstance(x, list) else round(x, 1) if isinstance(x, float) else x) for k, x in s.items() } for s in v.spots]), open(os.path.join(o.out, 'village.json'), 'w'), separators=(',', ':'), default=float)
    print(v.count, 'houses drawn,', getattr(v, 'under', 0), 'behind the nine, of', len(v.plan['homes']), marks, 'marks', len(v.cards), 'cards', os.path.getsize(os.path.join(o.out, 'village.jpg')) // 1024, 'KB')
