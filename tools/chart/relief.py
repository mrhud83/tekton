"""The mountains of the great chart. Every island has a character of its own, and every height on it is drawn
from its own profile: nothing is a stamp. See docs/CHART.md for the characters places.json can ask for.

All lengths are sheet px, y down. A mass is described by its skyline (height against place along the foot) and
by how its sides fall; its ribs, broken ground and shading are found from that skyline each time.
"""
import math
import numpy as np

KINDS = ('giant', 'range', 'domes', 'twins', 'caldera', 'cuesta', 'spires', 'table', 'downs', 'cleft', 'terraces', 'bowl', 'pans', 'none')
#           how often a land with no story gets each, by size: small, middling, great
ODDS = {'giant': (.02, .11, .3), 'range': (.06, .22, .9), 'domes': (.18, .17, .6), 'twins': (.08, .12, .3), 'caldera': (.02, .10, .2), 'cuesta': (.17, .13, .4),
        'spires': (.12, .09, .2), 'table': (.08, .11, .5), 'downs': (.32, .20, .3), 'cleft': (.05, .08, .0)}


def rough(rng, n, amount):
    """A broken line by halving: big breaks first, small ones on them; 0 at both ends."""
    m = 1
    while m < n - 1: m *= 2
    a = np.zeros(m + 1); step = m; s = amount
    while step > 1:
        k = np.arange(step // 2, m, step); a[k] = (a[k - step // 2] + a[k + step // 2]) / 2 + rng.randn(len(k)) * s; step //= 2; s *= 0.55
    return np.interp(np.linspace(0, m, n), np.arange(m + 1), a)


class Relief:
    def __init__(self, chart):
        self.c = chart; self.log = []

    # ---------- one mass ----------
    def mass(self, x, y, w, h, sky, rng, jag=0.05, ribs=5, shade=1.0, rhythm=None, bow=0.12, line=1.6, open_foot=True):
        """x, y: the middle of the foot. w: half its width. sky: height 0-1 for u in -1..1."""
        if w < 11: ribs = min(ribs, 2); shade *= 0.55               # a small height is drawn with few strokes, or it clots
        c = self.c; n = int(np.clip(w * 1.1, 18, 90)); u = np.linspace(-1, 1, n); f = np.clip(np.array([sky(v) for v in u]), 0, None); f = np.maximum(f + rough(rng, n, jag) * np.minimum(1, f * 3), 0)
        lean = rng.randn() * 0.05 * h; X = x + u * w + f * lean + rng.randn(n) * 0.12; Y = y - f * h; foot = y + bow * w * (1 - u * u) + rough(rng, n, 0.02 * w)
        c.erase(np.vstack([np.stack([X, Y], 1), np.stack([X, foot], 1)[::-1]])); c.solid.append(np.vstack([np.stack([X, Y], 1), np.stack([X, foot], 1)[::-1]]))
        # the skyline: a lighter hand where it climbs to the light, a heavier one where it falls away, lifted here and there low down
        i = 0; top = int(np.argmax(f)); slope = np.gradient(f)
        while i < n - 2:
            m = rng.randint(6, 16); j = min(n - 1, i + m)
            if i < top < j: j = top
            j = max(j, i + 2); j = min(j, n - 1); fall = slope[i:j + 1].mean() < 0
            if f[i:j + 1].max() > 0.05 or rng.rand() < 0.5: c.pen(np.stack([X, Y], 1)[i:j + 1], line * (1.18 if fall else 0.85), taper=(0.35 if i == 0 else 0.04, 0.35 if j == n - 1 else 0.05), wob=0.18, rng=rng, step=1.6, pool=0.08)
            i = j + (1 if rng.rand() < 0.08 and f[min(j, n - 1)] < 0.4 else 0)
        r = rhythm or {}; gap = r.get('gap', 2.6 + 1.6 * rng.rand()); turn = r.get('turn', 0.35 + 0.35 * rng.rand()); long = r.get('long', 0.20 + 0.22 * rng.rand()); bend = r.get('bend', rng.randn() * 0.12); wt = r.get('w', 0.85 + 0.25 * rng.rand())
        # ribs run down toward us from the high points of the skyline and from wherever else they please
        peaks = [k for k in range(2, n - 2) if f[k] >= f[k - 1] and f[k] > f[k + 1] and f[k] > 0.25]; peaks.sort(key=lambda k: -f[k])
        ks = [k for k in peaks[:ribs]]; tries = 0
        while len(ks) < ribs and tries < 60:
            tries += 1; k = rng.randint(2, n - 2)
            if f[k] > 0.22 and all(abs(k - q) > n / (ribs * 2.6) for q in ks): ks.append(k)
        rib = []
        for k in ks:
            d = (foot[k] - Y[k]) * (0.35 + 0.6 * rng.rand()) * (1.0 if k in peaks[:2] else 0.8)
            if d < 3: continue
            m = max(5, int(d / 2.4)); t = np.linspace(0, 1, m); out = (u[k] + rng.randn() * 0.22) * w * 0.42; zig = rough(rng, m, 0.06 * d + 0.4)
            p = np.stack([X[k] + out * t ** (0.8 + 0.7 * rng.rand()) + zig, Y[k] + 0.6 + d * t], 1); rib.append(p); c.pen(p, 1.05 + 0.3 * rng.rand(), a=0.9, taper=(0.04, 0.65), wob=0.12, rng=rng, step=1.5, pool=0)
        # shade lies on the side away from the light: under the falling skyline and to the right of each rib
        if shade > 0:
            def stroke(px, py, room, dark):
                L = min(room * 0.85, h * long * (0.6 + 0.8 * rng.rand()) + 2.2)
                if L < 1.8: return
                a = turn + rng.randn() * 0.06; ex, ey = px - math.sin(a) * L, py + math.cos(a) * L; mx, my = (px + ex) / 2 + bend * L, (py + ey) / 2
                c.pen([(px, py), (mx, my), (ex, ey)], wt * (0.75 + 0.5 * dark), a=0.86, taper=(0.06, 0.7), wob=0.08, rng=rng, step=1.4, pool=0)
            s = 0.0; k = top; lit = r.get('bare', 0.12)
            for k in range(1, n - 1):
                s += math.hypot(X[k] - X[k - 1], Y[k] - Y[k - 1])
                if slope[k] < -0.004 and f[k] > 0.10 and s > gap * (0.7 + 0.6 * rng.rand()):
                    s = 0
                    if rng.rand() > lit: stroke(X[k] - 0.3, Y[k] + 1.0, foot[k] - Y[k], min(1, -slope[k] * n / 3) * shade)
            for p in rib:
                q = 0
                while q < len(p) - 2:
                    q += max(1, int(round(gap * (0.7 + 0.6 * rng.rand()) / 2.4)))
                    if q < len(p) - 1 and rng.rand() < 0.62 * shade: stroke(p[q, 0] + h * long * 0.42 + 0.8, p[q, 1] + 0.3, h * long * 0.9, 0.4)
        return X, Y, foot

    # ---------- skylines ----------
    @staticmethod
    def lone(rng):
        """One summit: how sharp, how hollow each flank, how far to one side, and a shoulder on one of them."""
        at = rng.randn() * 0.16; pl, pr = 1.05 + 1.1 * rng.rand(), 1.05 + 1.1 * rng.rand(); sh = (rng.rand() < 0.7) * (0.10 + 0.16 * rng.rand()); sa = at + (1 if rng.rand() < 0.5 else -1) * (0.25 + 0.2 * rng.rand()); sw = 0.07 + 0.07 * rng.rand(); cut = 0.90 + 0.12 * rng.rand()
        def f(u):
            t = (at - u) / (at + 1) if u < at else (u - at) / (1 - at); return min(cut, max(0, 1 - t) ** (pl if u < at else pr)) + sh * math.exp(-((u - sa) / sw) ** 2) * (1 - abs(u))
        return f

    @staticmethod
    def dome(rng):
        k = 1.7 + 1.6 * rng.rand(); at = rng.randn() * 0.14; dip = rng.rand() * 0.12; da = rng.randn() * 0.4
        return lambda u: max(0, 1 - abs((u - at) / (1 + (at if u < at else -at))) ** k) - dip * math.exp(-((u - da) / 0.16) ** 2)

    @staticmethod
    def pair(rng):
        a, b = -0.30 - 0.14 * rng.rand(), 0.26 + 0.18 * rng.rand(); lo = 0.58 + 0.30 * rng.rand(); ha, hb = (1, lo) if rng.rand() < 0.5 else (lo, 1); pa, pb = 1.0 + 0.5 * rng.rand(), 1.0 + 0.5 * rng.rand(); wa, wb = 0.62 + 0.16 * rng.rand(), 0.62 + 0.16 * rng.rand()
        return lambda u: max(ha * max(0, 1 - abs(u - a) / wa) ** pa, hb * max(0, 1 - abs(u - b) / wb) ** pb) * min(1, (1 - abs(u)) * 5)

    @staticmethod
    def scarp(rng, right):
        """A long easy slope up to a lip, then a cliff."""
        lip = 0.28 + 0.28 * rng.rand(); p = 1.25 + 0.7 * rng.rand(); drop = 0.10 + 0.10 * rng.rand(); ph = rng.rand(2) * 6.28; step = 0.05 + 0.05 * rng.rand(); tal = 0.22 + 0.14 * rng.rand()
        def f(u):
            u = u if right else -u
            if u < lip: t = (u + 1) / (1 + lip); return t ** p + step * math.sin(t * 9 + ph[0]) * t * (1 - t) * 2.4 + 0.03 * math.sin(t * 23 + ph[1]) * t
            return tal * (1 - u) / (1 - lip) + (1 - tal) * max(0, 1 - (u - lip) / drop)
        return f

    @staticmethod
    def flat(rng):
        l, r = 0.12 + 0.16 * rng.rand(), 0.12 + 0.16 * rng.rand(); tilt = rng.randn() * 0.10; notch = [(rng.rand() * 1.3 - 0.65, 0.05 + 0.05 * rng.rand(), 0.2 + 0.5 * rng.rand()) for _ in range(rng.randint(0, 3))]
        def f(u):
            v = min(1, (1 + u) / l, (1 - u) / r) ** 0.8 * (1 + tilt * u)
            for a, w, d in notch: v *= 1 - d * math.exp(-((u - a) / w) ** 4)
            return v
        return f

    # ---------- where things may stand ----------
    def fits(self, x, y, w, hold):
        """The half width that keeps both ends of a foot ashore."""
        for _ in range(12):
            if all(self.c.land_at(x + k * w * 0.92, y) > 0.012 for k in (-1, -0.5, 0, 0.5, 1)) and self.c.land_at(x, y + w * 0.10) > 0.0: return w
            w *= 0.86
        return w if w > hold else 0

    def site(self, isl, order, rng, want, taken=(), apart=0):
        """The place on a land that best holds a foot this wide, near its heart."""
        best = None
        for x, y in order:
            if any(math.hypot(x - a, (y - b) * 1.5) < apart for a, b in taken): continue
            w = self.fits(x, y, want, 3)
            if w and (best is None or w > best[2] * 1.12): best = (x, y, w)
            if best and best[2] >= want * 0.95: break
        return best

    def spine(self, isl, order, rng, reach):
        """A wandering line along the long way of the land."""
        q = isl['p'] - isl['c']; ev, vec = np.linalg.eigh(np.cov(q.T)); a = math.atan2(vec[1, 1], vec[0, 1]); x0, y0 = order[0] if len(order) else isl['c']; out = [(x0, y0)]
        for sg in (1, -1):
            x, y, b = x0, y0, a + (0 if sg > 0 else math.pi)
            for _ in range(int(reach / 6)):
                ok = [(self.c.land_at(x + 6 * math.cos(b + t), y + 6 * math.sin(b + t)) - 0.02 * abs(t) + rng.randn() * 0.01, t) for t in (0, .3, -.3, .7, -.7)]; v, t = max(ok)
                if v < 0.03 or not self.c.dry_at(x, y): break
                b += t; x += 6 * math.cos(b); y += 6 * math.sin(b); out = out + [(x, y)] if sg > 0 else [(x, y)] + out
        return out

    # ---------- characters: each returns [(foot y, draw)] so all lands can be drawn from the back forward ----------
    def plan(self, isl, kind, tall, order, rng):
        """tall: 0 low to 1 giant."""
        r = min(isl['r'], 190); R = math.sqrt(isl['area'] / math.pi) if isl['closed'] else r * 0.8; out = []; taken = []; big = R; R = min(R, 36)      # no single height is wider than this, however great the land
        def put(x, y, w, h, sky, **k): out.append((y, lambda: self.mass(x, y, w, h, sky, rng, **k))); taken.append((x, y))
        def feet(near, many, lo, hi):
            for _ in range(many):
                x, y = near[0] + rng.randn() * near[2] * 0.75, near[1] + 2 + abs(rng.randn()) * near[2] * 0.30; w = self.fits(x, y, lo + (hi - lo) * rng.rand(), lo * 0.7)
                if w: put(x, y, w, w * (0.35 + 0.35 * rng.rand()), self.dome(rng), jag=0.02, ribs=0, shade=0.6, line=1.15)
        if kind == 'giant':
            s = self.site(isl, order, rng, R * 0.95)
            if s: h = s[2] * (0.95 + 0.75 * tall) + 8 * tall; put(s[0], s[1], s[2], h, self.lone(rng), jag=0.05, ribs=5 + rng.randint(0, 4), line=1.85); feet(s, rng.randint(1, 4), 5, 9)
        elif kind == 'range':
            for sp in range(1 if isl['area'] < 40000 else 2 + rng.randint(0, 2)):
                od = [q for q in order if all(math.hypot(q[0] - a, q[1] - b) > 95 for a, b in taken)]
                if not len(od): break
                line = np.array(self.spine(isl, od, rng, r * (0.75 + 0.3 * rng.rand()))); L = len(line) * 6.0; crown = rng.rand(); wide = 0.25 + 0.2 * rng.rand(); pos = 3 * rng.rand(); base = 9 + 13 * tall
                while pos < L:
                    x, y = line[min(len(line) - 1, int(pos / 6))]; e = 0.45 + 0.85 * math.exp(-((pos / L - crown) / wide) ** 2); h = base * e * (0.65 + 0.7 * rng.rand()); w = self.fits(x, y + h * 0.25, h * (0.65 + 0.75 * rng.rand()), 4)
                    if w: put(x + rng.randn() * 2, y + h * 0.25 + rng.randn() * 2, w, min(h, w * 2.2), (self.pair if rng.rand() < 0.16 else self.lone)(rng), jag=0.04 + 0.05 * rng.rand(), ribs=1 + rng.randint(0, 4), shade=0.6 + 0.5 * rng.rand())
                    pos += max(6, w * (0.75 + 0.75 * rng.rand())) + (18 * rng.rand() if rng.rand() < 0.16 else 0)
        elif kind == 'domes':
            for k in range(2 + int(big / 14) + rng.randint(0, 2)):
                s = self.site(isl, order[rng.randint(0, max(1, len(order) // 6)):], rng, R * (0.60 - 0.09 * min(k, 4)) * (0.8 + 0.4 * rng.rand()), taken, R * 0.42)
                if s: put(s[0], s[1], s[2], s[2] * (0.42 + 0.35 * rng.rand()) * (0.75 + 0.6 * tall), self.dome(rng), jag=0.012, ribs=0, shade=0.8, rhythm={'turn': 0.75 + 0.4 * rng.rand(), 'bend': 0.22, 'long': 0.30, 'gap': 2.8 + rng.rand(), 'w': 0.8}, bow=0.2)
        elif kind == 'twins':
            s = self.site(isl, order, rng, R * 0.95)
            if s: put(s[0], s[1], s[2], s[2] * (0.75 + 0.75 * tall), self.pair(rng), jag=0.05, ribs=4 + rng.randint(0, 3), line=1.7); feet(s, rng.randint(0, 3), 5, 8)
        elif kind == 'cuesta':
            right = rng.rand() < 0.5
            for k in range(1 + (big > 26) + (big > 46)):
                s = self.site(isl, order, rng, R * (0.85 - 0.2 * k) * 0.9, taken, R * 0.6)
                if s: self.tilted(out, s, (s[2] * (0.55 + 0.65 * tall) + 2) * (1 - 0.15 * k), right, rng); taken.append(s[:2])
        elif kind == 'spires':
            s = self.site(isl, order, rng, R * 0.8)
            if s:
                n = 4 + int(R / 9) + rng.randint(0, 3)
                for k in range(n):
                    t = rng.randn() * 0.5; x, y = s[0] + t * s[2] * 0.8, s[1] + rng.randn() * s[2] * 0.22; w = self.fits(x, y, 2.6 + 3.4 * rng.rand() + 2 * tall, 1.8)
                    if w: put(x, y, w, (9 + 22 * tall) * (0.45 + 0.8 * rng.rand()) * math.exp(-t * t * 0.8), self.needle(rng), jag=0.07, ribs=1, shade=1.1, rhythm={'turn': 0.06 + 0.1 * rng.rand(), 'gap': 1.9, 'long': 0.3, 'w': 0.85}, bow=0.1, line=1.4)
        elif kind == 'table':
            s = self.site(isl, order, rng, R * 0.95)
            if s: self.tableland(out, s, s[2] * (0.26 + 0.28 * tall) + 3, rng); taken.append(s[:2])
        elif kind == 'downs':
            for k in range(2 + int(big / 17) + rng.randint(0, 2)):
                s = self.site(isl, order[rng.randint(0, max(1, len(order) // 3)):], rng, R * (0.24 + 0.85 * rng.rand() ** 1.7), taken, R * (0.30 + 0.5 * rng.rand()))
                if s: put(s[0], s[1], s[2], 1.8 + s[2] * (0.08 + 0.16 * rng.rand()), self.dome(rng), jag=0.012, ribs=0, shade=0.35, line=1.05, bow=0.05)
        elif kind == 'cleft':
            s = self.site(isl, order, rng, R * 0.95)
            if s: self.cloven(out, s, s[2] * (0.85 + 0.5 * tall), rng); taken.append(s[:2])
        elif kind == 'terraces':
            s = self.site(isl, order, rng, R * 0.8)
            if s: self.stepped(out, s, s[2] * (0.75 + 0.4 * tall), rng); taken.append(s[:2])
        elif kind in ('caldera', 'bowl'):
            s = self.site(isl, order, rng, R * (0.95 if kind == 'caldera' else 0.8))
            if s: self.ring(out, s, s[2] * (0.30 + 0.5 * tall) if kind == 'caldera' else 3.5, rng, kind == 'bowl', bool(isl.get('tarn'))); taken.append(s[:2])
        elif kind == 'pans':
            s = self.site(isl, order, rng, R * 0.8)
            if s: self.pans(out, s, rng); taken.append(s[:2])
        self.log.append((kind, round(float(tall), 2))); return out, taken

    @staticmethod
    def needle(rng):
        at = rng.randn() * 0.25; p, q = 0.55 + 0.35 * rng.rand(), 0.55 + 0.35 * rng.rand(); br = rng.rand() < 0.35; b = 0.80 + 0.1 * rng.rand()
        def f(u):
            t = (at - u) / (at + 1) if u < at else (u - at) / (1 - at); v = max(0, 1 - t) ** (1 / p if u < at else 1 / q); return min(v, b) if br else v
        return f

    def tilted(self, out, s, h, right, rng):
        x, y, w = s; sg = 1 if right else -1; sky = self.scarp(rng, right)
        def draw():
            X, Y, F = self.mass(x, y, w, h, sky, rng, jag=0.055, ribs=0, shade=0, bow=0.16, line=1.6); c = self.c; k = int(np.argmin(Y)); step = sg; n = len(X)
            # the cliff: short upright strokes down from the lip, and beds of rock running back under the slope
            q = -0.10 * w
            while q < w * 0.42:                                                                              # q runs from just past the lip back into the hill
                i = int(np.clip(np.searchsorted(X, X[k] - sg * q), 1, n - 2)); deep = max(0, 1 - max(0, q) / (w * 0.42)); room = F[i] - Y[i]; L = room * (0.18 + 0.55 * deep) * (0.5 + 0.7 * rng.rand())
                if L > 1.8: c.pen([(X[i], Y[i] + 0.8 + room * 0.16 * rng.rand() * (1 - deep)), (X[i] + sg * 0.6 + rng.randn() * 0.5, Y[i] + L * 0.55), (X[i] + sg * 1.4 + rng.randn() * 0.6, Y[i] + L)], 0.9 + 0.35 * deep, a=0.9, taper=(0.05, 0.6), wob=0.12, rng=rng, step=1.3, pool=0)
                q += (1.6 + 1.5 * rng.rand()) * (1.7 - 0.8 * deep)
            for b in range(2 + rng.randint(0, 3)):
                f0 = 0.24 + 0.22 * b + 0.10 * rng.rand(); m = int(n * (0.10 + 0.16 * rng.rand())); ids = [k - step * (3 + int(n * 0.12 * b * rng.rand()) + q) for q in range(m) if 0 <= k - step * (2 + q) < n]
                if len(ids) > 4: c.pen(np.array([(X[q], Y[q] + (F[q] - Y[q]) * f0 * (1 - 0.5 * abs(q - k) / n) + 1) for q in ids]), 0.85, a=0.75, taper=(0.05, 0.6), wob=0.25, rng=rng, step=1.8, pool=0)
        out.append((y, draw))

    def tableland(self, out, s, h, rng):
        x, y, w = s; sky = self.flat(rng); rim = 0.30 + 0.25 * rng.rand()
        def draw():
            X, Y, F = self.mass(x, y, w, h, sky, rng, jag=0.05, ribs=0, shade=0, bow=0.16, line=1.45); c = self.c; n = len(X); back = np.clip(1 - np.linspace(-1, 1, n) ** 2, 0, 1)
            edge = Y + back * h * rim * 1.1 + rough(rng, n, h * 0.10) + 0.5; i = 3                          # the near lip of the top: scalloped, with the cliff hung under it
            while i < n - 5:
                m = rng.randint(6, 15); p = np.stack([X, edge], 1)[i:min(n - 2, i + m + 1)]
                if len(p) > 2: c.pen(p, 1.35, taper=(0.1, 0.1), wob=0.25, rng=rng, step=1.5, pool=0)
                i += m
            q = X[2]
            while q < X[-3]:
                k = int(np.clip(np.searchsorted(X, q), 1, n - 2)); L = (F[k] - edge[k]) * (0.35 + 0.45 * rng.rand()); right = (q - x) / w
                if L > 1.6 and rng.rand() < 0.72 + 0.25 * right: c.pen([(q, edge[k] + 0.4), (q + rng.randn() * 0.5, edge[k] + L)], 0.95 + 0.2 * max(0, right), a=0.88, taper=(0.04, 0.55), wob=0.08, rng=rng, step=1.4, pool=0)
                q += (1.7 + 1.7 * rng.rand()) * (1.5 - 0.6 * right) + (5 * rng.rand() if rng.rand() < 0.12 else 0)
        out.append((y, draw))

    def cloven(self, out, s, h, rng):
        """A steep mass split to the foot; a town could hide in the split."""
        x, y, w = s; g = -0.05 + 0.2 * rng.randn(); a, b = self.lone(rng), self.lone(rng); lo = 0.68 + 0.2 * rng.rand()
        def draw():
            c = self.c; c0 = x + g * w * 0.5; self.mass(x + w * 0.46, y - w * 0.10, w * 0.56, h * lo, b, rng, jag=0.06, ribs=3, rhythm={'turn': 0.15, 'gap': 2.4, 'long': 0.34}); self.mass(x - w * 0.42, y, w * 0.60, h, a, rng, jag=0.06, ribs=4, rhythm={'turn': 0.12, 'gap': 2.2, 'long': 0.4})
            p = np.array([(c0 + w * 0.10, y - h * 0.46), (c0 + w * 0.02, y - h * 0.24), (c0 + w * 0.09, y - h * 0.06), (c0 + w * 0.04, y + w * 0.10)]); c.pen(p, 1.3, taper=(0.4, 0.05), wob=0.4, rng=rng, step=1.4, pool=0)
            for k in range(5): q = p[0] + (p[3] - p[0]) * (0.1 + 0.17 * k); c.pen([(q[0] + 2.2, q[1]), (q[0] + 2 + 1.6 * rng.rand(), q[1] + 2.5 + 2.5 * rng.rand())], 1.05, taper=(0, 0.5), wob=0.05, rng=rng, step=1.1, pool=0)
        out.append((y, draw))

    def stepped(self, out, s, h, rng):
        """One hill cut into narrow fields, with a worn stair up it."""
        x, y, w = s; sky = self.dome(rng)
        def draw():
            c = self.c; X, Y, F = self.mass(x, y, w, h, sky, rng, jag=0.0, ribs=0, shade=0, bow=0.22); n = len(X); st = rng.randn() * 0.12; f = 0.16
            while f < 0.96:
                e = np.minimum((F - Y), 1e9); ids = np.nonzero(e > h * f * 0.62 + 1)[0]
                if len(ids) > 6:
                    i = 1
                    while i < len(ids) - 3:
                        m = rng.randint(6, 18); j = ids[i:i + m]; i += m + rng.randint(0, 3); u = (X[j] - x) / w; c.pen(np.stack([X[j], F[j] - (F[j] - Y[j]) * (1 - f)], 1), 0.8 + 0.25 * rng.rand(), a=0.85, taper=(0.2, 0.25), wob=0.18, rng=rng, step=1.6, pool=0)
                f += 0.10 + 0.045 * rng.rand()
            k = int(n * (0.5 + st)); c.pen(np.array([(X[k], Y[k] + 1), (X[k] + 1, (Y[k] * 2 + F[k]) / 3), (X[k] - 0.8, (Y[k] + 2 * F[k]) / 3), (X[k] + 0.5, F[k])]), 1.5, taper=(0.1, 0.1), wob=0.3, rng=rng, step=1.4, pool=0)
        out.append((y, draw))

    def ring(self, out, s, h, rng, low, tarn):
        """A burst mountain: the far wall, the hollow, and two near arms that do not meet. A closed one holds a lake."""
        x, y, w = s; gap = math.pi / 2 + rng.randn() * 0.45; half = 0.0 if tarn or low else 0.38 + 0.2 * rng.rand(); d = w * (0.36 + 0.08 * rng.rand()); N = 72; th = np.linspace(0, 2 * math.pi, N, endpoint=False); ph = rng.rand(3) * 6.28
        wall = h * (0.72 + 0.20 * np.sin(th + ph[0]) + 0.13 * np.sin(2 * th + ph[1]) + 0.10 * np.sin(5 * th + ph[2])); away = np.abs((th - gap + math.pi) % (2 * math.pi) - math.pi); open_ = np.clip((away - half) / 0.35, 0, 1) if half else np.ones(N); wall *= open_ * (1 - 0.35 * np.clip(np.sin(th), 0, 1)); wall += rough(rng, N, h * 0.05) * open_; wob = 1 + 0.07 * np.sin(2 * th + ph[1]) + 0.05 * np.sin(3 * th + ph[2])
        rx, ry = x + w * 0.66 * wob * np.cos(th), y - h * 0.1 + d * 0.66 * wob * np.sin(th); fx, fy = x + w * wob * np.cos(th), y + d * wob * np.sin(th)      # the lip's plan, and the outer foot
        def draw():
            c = self.c; hull = np.vstack([np.stack([fx, fy], 1)[: N // 2], np.stack([rx - w * 0.10, ry - wall], 1)[N // 2:]]); c.erase(hull); c.solid.append(hull); top = np.stack([rx, ry - wall], 1)
            def arc(a, b, wd, al=1.0):
                i = a
                while i < b - 1:
                    m = rng.randint(5, 13); j = min(b, i + m); ids = np.arange(i, j + 1) % N; i = j
                    if open_[ids].min() > 0.05: c.pen(top[ids], wd * (0.9 + 0.2 * rng.rand()), a=al, taper=(0.06, 0.08), wob=0.15, rng=rng, step=1.4, pool=0)
            arc(N // 2 - 3, N + 3, 1.6)                                                                      # the far wall against the sky
            for k in range(N // 2, N):                                                                       # its inner face, in shade on the left where the light comes over
                if low or rng.rand() < (0.30 if th[k] > 4.9 else 0.68): L = (wall[k] * 0.95 + d * 0.18) * (0.45 + 0.5 * rng.rand()); 
                else: L = 0
                if L > 2: c.pen([top[k] + (0, 0.8), (top[k][0] + (x - top[k][0]) * 0.07 + rng.randn() * 0.4, top[k][1] + L)], 0.85, a=0.85, taper=(0.04, 0.6), wob=0.1, rng=rng, step=1.4, pool=0)
            q = np.stack([x + w * 0.34 * wob * np.cos(th), y - h * 0.02 + d * 0.30 * wob * np.sin(th)], 1)      # still water inside
            if not low:
                for a in range(0, N, 12): c.pen(q[np.arange(a, a + 11) % N], 0.95, 'blue' if not tarn else 'sepia', 0.9, taper=(0.15, 0.2), wob=0.15, rng=rng, step=1.5, pool=0)
                for k in range(3): c.pen([(x - w * (0.16 - 0.05 * k), y - h * 0.02 + (k - 1) * d * 0.12), (x + w * (0.12 - 0.02 * k), y - h * 0.02 + (k - 1) * d * 0.12 + 0.3)], 0.7, 'blue', 0.8, taper=(0.4, 0.4), wob=0.2, rng=rng, step=1.6, pool=0)
            else:                                                                                            # glazed ground, cracked all one way
                for k in range(9): a, b = rng.randn(2) * (w * 0.24, d * 0.2); L = w * (0.10 + 0.16 * rng.rand()); c.pen([(x + a - L, y + b - L * 0.25), (x + a, y + b + rng.randn() * 0.8), (x + a + L, y + b + L * 0.28)], 0.75, a=0.8, taper=(0.2, 0.6), wob=0.4, rng=rng, step=1.5, pool=0)
            arc(1, N // 2, 1.75)                                                                             # the near lip, and its outer side falling toward us
            for k in range(-4, N // 2 + 5):
                k %= N; out_ = np.array([fx[k], fy[k]]) - top[k]; L = (0.35 + 0.5 * rng.rand()); right = math.cos(th[k])
                if open_[k] > 0.3 and np.hypot(*out_) > 3 and rng.rand() < 0.55 + 0.4 * right: c.pen([top[k] + out_ * 0.06, top[k] + out_ * L * 0.5 + (0.4, 0), top[k] + out_ * L], 0.95 + 0.25 * max(0, right), a=0.88, taper=(0.05, 0.65), wob=0.12, rng=rng, step=1.4, pool=0)
        out.append((y + d * 0.5, draw))

    def pans(self, out, s, rng):
        """Level ground cut into shallow pans, no two of a size."""
        x, y, w = s
        def draw():
            c = self.c; ys = [y - w * 0.30]
            while ys[-1] < y + w * 0.34: ys.append(ys[-1] + 3.4 + 2.6 * rng.rand())
            for a, b in zip(ys, ys[1:]):
                q = x - w * 0.8 * math.sqrt(max(0.05, 1 - ((a - y) / (w * 0.42)) ** 2)) + 5 * rng.rand(); e = 2 * x - q
                while q < e:
                    m = q + 5 + 9 * rng.rand()
                    if c.land_at(q, a) > 0.03 and c.land_at(m, b) > 0.03 and rng.rand() < 0.8: c.pen([(q, a), ((q + m) / 2, a + rng.randn() * 0.5), (m, a + 0.2)], 0.85, a=0.8, taper=(0.1, 0.2), wob=0.2, rng=rng, step=1.5, pool=0); c.pen([(m, a), (m - 1 + rng.randn() * 0.5, b)], 0.8, a=0.75, taper=(0.1, 0.3), wob=0.12, rng=rng, step=1.3, pool=0)
                    q = m
        out.append((y, draw))
