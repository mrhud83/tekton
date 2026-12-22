"""The home island for the chart, drawn from the island's true shore and relief.

`core/Tekton.Cli -- zoom` writes the ground (tools/zoom/bake). This turns it into pen strokes that lie on
that ground: the shore, the crests, the fall of the slopes, streams, woods, the village. Every point keeps
its place in plan metres and its height, so the same strokes serve the flat chart and the zoom, where they
are laid on the living island while one becomes the other (docs/ZOOM.md).
"""
import gzip, heapq, json, math, os
import numpy as np

SHEAR = 0.8                        # how far a height leans up the sheet, per metre: the view the island is drawn from
LIFT = 3.4                         # on the great sheet mountains stand taller than life, as a pen draws them
SUN = (-0.62, 0.50, 0.60)          # east, north, up: the chart's light, from the upper left


def blur(a, r):
    n = max(1, int(math.ceil(r * 2.6))); k = np.exp(-0.5 * (np.arange(-n, n + 1) / r) ** 2); k /= k.sum()
    for ax in (0, 1):
        b = np.pad(a, [(n, n) if i == ax else (0, 0) for i in (0, 1)], mode='edge'); out = np.zeros_like(a); L = a.shape[ax]
        for i, w in enumerate(k): out += w * (b[i:i + L, :] if ax == 0 else b[:, i:i + L])
        a = out
    return a


def grid(folder, name, meta, like=None):
    g = meta['grids'][like or name]; n = g['n']
    raw = np.frombuffer(gzip.open(os.path.join(folder, name + '.land.gz')).read(), np.uint8).reshape(2, n, n).astype(np.uint16)
    return np.cumsum(raw[0] + (raw[1] << 8), 1, dtype=np.uint16).astype(np.float64) * meta['unit'] - meta['lift'], g


def smooth(p, r, closed=False):
    """A line eased along its own length; ends stay where they are."""
    n = len(p)
    if n < 5: return p
    m = max(1, int(r * 2.5)); k = np.exp(-0.5 * (np.arange(-m, m + 1) / r) ** 2); k /= k.sum()
    if closed: q = np.vstack([p[(np.arange(-m, 0)) % n], p, p[np.arange(m) % n]])
    else: q = np.vstack([2 * p[0] - p[np.clip(np.arange(m, 0, -1), 0, n - 1)], p, 2 * p[-1] - p[np.clip(n - 2 - np.arange(m), 0, n - 1)]])
    return np.stack([np.convolve(q[:, i], k, 'valid') for i in range(p.shape[1])], 1)


def even(p, step):
    d = np.hypot(*(p[1:, :2] - p[:-1, :2]).T); s = np.concatenate([[0], np.cumsum(d)]); n = max(3, int(s[-1] / step) + 1); u = np.linspace(0, s[-1], n)
    return np.stack([np.interp(u, s, p[:, i]) for i in range(p.shape[1])], 1)


class HomeLand:
    def __init__(self, folder, seeded, contours, area):
        self.meta = json.load(open(os.path.join(folder, 'place.json'))); self.h, g = grid(folder, 'island', self.meta)
        self.n = g['n']; self.step = 2 * g['half'] / (self.n - 1); self.x0 = g['x'] - g['half']; self.y1 = g['y'] + g['half']
        self.rng = seeded; self.strokes = []
        bare = grid(folder, 'bare', self.meta, 'island')[0]                                  # the land without its isles: the pen follows the land's own shore
        rings = lambda a: [self.plan(c.astype(np.float64)) for c in contours(np.clip(a, -20, 20).astype(np.float32), 0.0) if np.allclose(c[0], c[-1])]
        own = sorted(rings(bare), key=lambda q: -abs(area(q))); self.main = own[0]; self.skerries = [q for q in own[1:] if abs(area(q)) > 900 and not self.within(q[0])]      # bits of the land itself that stand off its coast
        self.isles = sorted([q for q in rings(np.where(bare > 0, -bare, self.h)) if 9000 < abs(area(q)) < 0.3 * abs(area(self.main))] + self.skerries, key=lambda q: -abs(area(q)))      # each isle for itself, even one hard against the coast
        lo, hi = self.main.min(0), self.main.max(0); self.mid = (lo + hi) / 2; self.r = float(np.hypot(*(self.main - self.mid).T).max())
        self.soft = blur(self.h, 1.3); self.broad = blur(self.h, 3.2); self.vast = blur(self.h, 6.0); self.form = blur(self.h, 17.0)
        self.grads = {k: np.gradient(v, self.step) for k, v in (('soft', self.soft), ('broad', self.broad), ('vast', self.vast), ('form', self.form))}     # d/drow points south
        land = np.maximum(self.vast, 0); j, i = np.unravel_index(land.argmax(), land.shape); self.summit = self.plan(np.array([[i, j]], float))[0]
        self.home = np.array(self.meta['follow']['stand'], float)

    def within(self, p):
        x, y = self.main.T; x2, y2 = np.roll(x, -1), np.roll(y, -1); m = (y > p[1]) != (y2 > p[1]); return bool(np.count_nonzero(m & (p[0] < (x2 - x) * (p[1] - y) / (y2 - y + 1e-12) + x)) % 2)

    def plan(self, c): return np.stack([self.x0 + c[:, 0] * self.step, self.y1 - c[:, 1] * self.step], 1)

    def at(self, a, x, y):
        gx = np.clip((np.asarray(x) - self.x0) / self.step, 0, self.n - 1.001); gy = np.clip((self.y1 - np.asarray(y)) / self.step, 0, self.n - 1.001)
        i, j = gy.astype(int), gx.astype(int); fy, fx = gy - i, gx - j
        return (a[i, j] * (1 - fx) + a[i, j + 1] * fx) * (1 - fy) + (a[i + 1, j] * (1 - fx) + a[i + 1, j + 1] * fx) * fy

    def put(self, p, w, birth, lod=0.0, ink='sepia', a=1.0, taper=(0.2, 0.3), h=None, wob=0.0, step=None, flat=False):
        """One stroke. p: plan metres. w: width on the sheet in its px. birth: when the pen comes by, 0-1, at each point or (start, end).
        lod: how many screen px a sheet px must fill before the stroke is worth drawing; 0 is always, below 0 only while it fills fewer."""
        p = np.asarray(p, float)
        if len(p) < 2: return
        b = birth if np.ndim(birth) and len(birth) == len(p) and len(p) != 2 else np.linspace(birth[0], birth[1], len(p)) if np.ndim(birth) else np.full(len(p), birth)
        q = np.column_stack([p, b] + ([h] if h is not None else [])); q = even(q, step or 60.0); n = len(q)
        if h is None: q = np.column_stack([q, np.maximum(self.at(self.soft, q[:, 0], q[:, 1]), 0)])
        if flat: q[:, 3] = 0
        u = np.linspace(0, 1, n); r = self.rng; k = max(2, n // 6 + 2)
        t = np.gradient(q[:, :2], axis=0); t /= np.hypot(*t.T)[:, None] + 1e-9; nr = np.stack([-t[:, 1], t[:, 0]], 1)
        if wob: q[:, :2] += nr * (np.interp(u, np.linspace(0, 1, k), r.randn(k)) * wob * np.minimum(1, 4 * np.minimum(u, 1 - u)))[:, None]
        tap = np.ones(n)
        if taper[0]: tap = np.minimum(tap, 0.15 + 0.85 * np.clip(u / taper[0], 0, 1) ** 0.7)
        if taper[1]: tap = np.minimum(tap, 0.10 + 0.90 * np.clip((1 - u) / taper[1], 0, 1) ** 0.7)
        press = np.clip(1 + 0.22 * np.interp(u, np.linspace(0, 1, k), r.randn(k)), 0.5, 1.6); ang = np.arctan2(-t[:, 1], t[:, 0])
        hw = 0.5 * w * tap * press * (0.62 + 0.62 * np.abs(np.sin(ang + math.radians(38))))
        gy = -self.at(self.grads['broad'][0], q[:, 0], q[:, 1])                            # rise to the north: ground that falls away behind a crest is hidden
        self.strokes.append({'p': q[:, :2], 'h': q[:, 3], 'n': nr, 'hw': hw, 'birth': np.clip(q[:, 2], 0, 1), 'gy': np.zeros(n) if flat else gy, 'lod': lod, 'ink': ink, 'a': a})

    # ---------- what is drawn ----------
    def draw(self):
        self.shores(); self.skylines(); self.crests(); self.slopes(); self.hills(); self.cliffs(); self.streams(); self.growth(); self.village(); self.steam()
        return self.strokes

    def from_home(self, p):
        """How far round the shore a point is from the village: the pen sets out there and runs both ways."""
        d = np.hypot(*(p[1:] - p[:-1]).T); s = np.concatenate([[0], np.cumsum(d)]); i = int(np.hypot(*(p - self.home).T).argmin()); L = s[-1]; e = np.abs(s - s[i]); return np.minimum(e, L - e) / (L / 2)

    def shores(self):
        r = self.rng; p = smooth(self.main[:-1], 0.7, True); p = np.vstack([p, p[:1]]); b = 0.02 + 0.56 * self.from_home(p) ** 0.9; i = 0
        while i < len(p) - 1:                                                             # the pen lifts and bites again; runs lap so the line holds
            n = r.randint(60, 260); s = slice(max(0, i - 2), min(len(p), i + n + 1)); i += n
            if s.stop - s.start > 4: self.put(p[s], 2.1 + 0.5 * r.rand(), b[s], taper=(0.06, 0.08), wob=5, step=34)
        far = lambda q: np.hypot(*(q.mean(0) - self.home)) / 16000
        for q in self.isles:
            size = np.hypot(*(q.max(0) - q.min(0))); q = smooth(q[:-1], 0.8, True); q = np.roll(q, r.randint(len(q)), 0); q = np.vstack([q, q[:3]]); b = 0.12 + 0.5 * far(q)
            self.put(q, 1.0 + min(1.0, size / 2500), (b, b + 0.1), 0.0 if size > 700 else 2.2, taper=(0.08, 0.1), wob=5, step=30)

    def great(self): return [q for q in self.isles if np.hypot(*(q.max(0) - q.min(0))) > 1500]
    def on_great(self, pts):
        o = np.zeros(len(pts), bool)
        for q in self.great(): o |= ((pts > q.min(0)) & (pts < q.max(0))).all(1)
        return o

    def skylines(self):
        """The great isles as they stand: the farthest line of ground you would see from where the sheet is drawn, taken
        column by column off the true heights, so a range, a crater and a tableland each make their own outline."""
        r = self.rng; far = lambda q: np.hypot(*(q.mean(0) - self.home)) / 16000; T = self.step * 1.4
        top_ = float(self.vast.max()); cone = self.summit + np.array([(-3600., -3000.), (3600., 3000.)])      # and the mountain over the village the same way
        for q in [cone] + self.great():
            lo, hi = q.min(0), q.max(0); xs = np.arange(lo[0] + T, hi[0] - T, T); ys = np.arange(lo[1], hi[1], T); X, Y = np.meshgrid(xs, ys); H = self.at(self.soft, X, Y); up = np.where(H > 3, Y + SHEAR * LIFT * H, -1e9); j = up.argmax(0); top = up.max(0); h = H[j, np.arange(len(xs))]
            y = ys[j]; good = (top > -1e8) & (h > (0.26 * top_ if q is cone else 0.10 * H.max())); b = 0.16 + 0.5 * far(q); tall = min(1, H.max() / 900); i = 0
            while i < len(xs) - 3:
                k = i
                while k + 1 < len(xs) and good[k] and good[k + 1] and abs(top[k + 1] - top[k]) < 420: k += 1
                if k - i > 3: p = np.column_stack([xs[i:k + 1], smooth(y[i:k + 1, None], 0.7)[:, 0]]); self.put(p, 1.25 + 0.6 * tall, (b, b + 0.12), taper=(0.12, 0.10), wob=6, step=40, h=smooth(h[i:k + 1, None], 0.6)[:, 0])
                i = k + 1

    def crests(self):
        """Ridges are the streams of the island turned upside down: walk uphill, and lines gather on the crests."""
        k = 2; H = self.broad[::k, ::k]; n = H.shape[0]; st = self.step * k; idx = np.argsort(H, axis=None); f = H.ravel(); acc = np.ones(n * n); rec = np.arange(n * n)
        best = np.zeros(n * n)
        for dj, di in ((0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (1, -1), (-1, 1), (-1, -1)):
            s = (np.roll(H, (-dj, -di), (0, 1)) - H) / math.hypot(dj, di); s[0], s[-1], s[:, 0], s[:, -1] = 0, 0, 0, 0; s = s.ravel()
            m = s > best; best[m] = s[m]; rec[m] = (np.arange(n * n) + dj * n + di)[m]
        lnd = idx[f[idx] > 4]
        for c in lnd:
            if rec[c] != c: acc[rec[c]] += acc[c]
        for c in idx[f[idx] <= 4]: acc[c] = 0
        r = self.rng; used = np.zeros(n * n, bool); sj, si = divmod(np.arange(n * n), n)
        pos = lambda c: np.array([self.x0 + (c % n) * st, self.y1 - (c // n) * st])
        for T, w, lod, need in ((240, 1.75, 0.0, 30), (100, 1.2, 1.7, 22), (45, 0.9, 3.0, 16)):
            strong = acc >= T; feeds = np.zeros(n * n, bool); src = np.nonzero(strong)[0]; feeds[rec[src][rec[src] != src]] = True
            heads = src[~feeds[src]]; heads = heads[np.argsort(-f[heads])]
            for c in heads:
                line = [c]
                while rec[c] != c and not used[c]: c = rec[c]; line.append(c)
                if len(line) < need: continue
                used[line] = True; p = np.array([pos(q) for q in line])[::-1]                                  # from the top down
                p = smooth(p + r.randn(*p.shape) * 9, 2.2); hh = self.at(self.broad, p[:, 0], p[:, 1]); slope = np.hypot(self.at(self.grads['broad'][0], p[:, 0], p[:, 1]), self.at(self.grads['broad'][1], p[:, 0], p[:, 1]))
                i = 0
                while i < len(p) - 4:                                                     # broken where the crest goes soft
                    m = r.randint(9, 34); s = p[i:i + m]; i += m + r.randint(1, 5)
                    if len(s) < 7 or lod and hh[max(0, i - m)] < 90 or slope[min(i, len(p) - 1)] < 0.07 and r.rand() < 0.6: continue
                    d = np.hypot(*(s - self.summit).T); b = 0.10 + 0.42 * np.clip(d / 13000, 0, 1); hi = np.clip(hh[max(0, i - m)] / 500, 0, 1)
                    self.put(s, w * (0.75 + 0.5 * hi), b, lod, taper=(0.12, 0.55), wob=14)

    def slopes(self):
        """Strokes down the fall of the ground, close and heavy where a slope is steep and turned from the light, none where it is lit."""
        r = self.rng; cell = 40.0; N = int(self.n * self.step / cell) + 2; taken = np.zeros((N, N), np.int32); sid = 0; l = np.array(SUN) / np.linalg.norm(SUN)
        for level, lod, gap, reach, tries, w0 in (('vast', 0.0, 430, 1300, 9000, 1.05), ('vast', 1.7, 225, 760, 30000, 0.85), ('broad', 3.0, 120, 420, 80000, 0.62)):
            gy, gx = self.grads[level]; pts = np.column_stack([self.x0 + r.rand(tries) * (self.n - 1) * self.step, self.y1 - r.rand(tries) * (self.n - 1) * self.step])
            G = np.stack([self.at(gx, *pts.T), -self.at(gy, *pts.T)], 1); nz = 1 / np.sqrt(1 + (G ** 2).sum(1) * 2.2); lit = (-G[:, 0] * 1.48 * l[0] - G[:, 1] * 1.48 * l[1] + l[2]) * nz; steep = np.hypot(*G.T)
            dark = np.clip((0.60 - lit) * 2.6, 0, 1) * np.clip(steep / 0.20, 0, 1); ok = (dark > 0.10 + 0.32 * r.rand(tries)) & (self.at(self.h, *pts.T) > 12)
            # an illustrator shades the big forms and leaves the rest bare: small slopes are drawn only on the dark side of a large rise
            fy, fx = self.at(self.grads['form'][0], *pts.T), self.at(self.grads['form'][1], *pts.T); big = np.clip(((fx * -l[0] + fy * l[1]) - 0.012) / 0.045, 0, 1); big = np.maximum(big, np.clip((np.hypot(fx, fy) - 0.13) / 0.1, 0, 1)); dark = dark * big; ok &= dark > 0.16 + 0.25 * r.rand(tries)
            if lod == 0: ok &= (np.hypot(*(pts - self.summit).T) < 5200) & (self.at(self.vast, *pts.T) > 150) | self.on_great(pts) & (self.at(self.soft, *pts.T) > 60)      # on the great sheet only the mountain is shaded; the hills are little pictures
            for (x, y), dk in zip(pts[ok], dark[ok]):
                sid += 1; line = []; L = reach * (0.45 + 0.75 * r.rand()) * (0.6 + 0.6 * dk); ds = 38.0; g = gap * (1.45 - 0.7 * dk); m = max(1, int(round(g / cell / 2)))
                for _ in range(int(L / ds) + 1):
                    ci, cj = int((x - self.x0) / cell), int((self.y1 - y) / cell)
                    if not (m <= ci < N - m and m <= cj < N - m): break
                    w = taken[cj - m:cj + m + 1, ci - m:ci + m + 1]
                    if ((w != 0) & (w != sid)).any(): break
                    line.append((x, y)); a, b = float(self.at(gx, x, y)), -float(self.at(gy, x, y)); q = math.hypot(a, b)
                    if q < 0.03: break
                    x -= a / q * ds; y -= b / q * ds
                    if self.at(self.h, x, y) < 5: break
                if len(line) * ds < reach * 0.34 or len(line) < 3: continue
                for a, b in line: taken[int((self.y1 - b) / cell), int((a - self.x0) / cell)] = sid
                p = np.array(line); d = math.hypot(*(p[0] - self.summit)); b0 = 0.30 + 0.36 * min(1, d / 13000) + 0.10 * r.rand() + 0.03 * lod
                self.put(p, w0 * (0.7 + 0.75 * dk), (b0, b0 + 0.07), lod, a=0.92, taper=(0.12, 0.8), wob=7, step=45)

    def hills(self):
        """For the great sheet only: a small hill drawn on each real rise that stands above its neighbours. Closer in, the ground's own strokes take over."""
        r = self.rng; w = blur(self.h, 22.0); v = blur(np.maximum(self.h, 0), 60.0) / (blur((self.h > 0).astype(float), 60.0) + 0.05); up = w - v; j, i = np.nonzero((up > 9) & (w > 90)); o = np.argsort(-up[j, i]); got = []
        for a in o[::7]:
            c = self.plan(np.array([[i[a], j[a]]], float))[0]
            if math.hypot(*(c - self.summit)) < 4300 or np.hypot(*(self.main - c).T).min() < 1150 or math.hypot(*(c - self.home)) < 2000 or any(abs(c[0] - q[0]) < 2000 and abs(c[1] - q[1]) < 800 for q in got): continue
            got.append(c)
            if len(got) >= 15: break
        for c in sorted(got, key=lambda c: -c[1]):
            s = 1000 * (0.65 + 0.7 * r.rand()); top = 0.95 + 0.35 * r.rand(); k = r.randn() * 0.12
            l = [(-s, -0.1 * s), (-0.55 * s, 0.42 * s * top), ((k - 0.08) * s, 0.72 * s * top), ((k + 0.2) * s, 0.66 * s * top), (0.62 * s, 0.3 * s), (1.05 * s, -0.14 * s)]
            q = smooth(even(np.array(l), 60), 3); self.symbol(c[0], c[1], [q], 1.25, 0.5, -2.0)
            for m in range(r.randint(3, 6)):
                f = 0.26 + 0.15 * m + r.randn() * 0.02; e = q[min(len(q) - 1, int((0.5 + f * 0.5) * len(q)))]
                self.symbol(c[0], c[1], [[e + (-10, -25), e + (-0.10 * s, -s * (0.36 - 0.05 * m) * (0.7 + 0.5 * r.rand()))]], 0.85, 0.5, -2.0)

    def cliffs(self):
        """Short strokes up from the shore wherever the land stands steep out of the sea."""
        r = self.rng; gy, gx = self.grads['soft']
        for ring in [self.main] + self.isles[:14]:
            p = smooth(ring[:-1], 0.7, True); b = 0.10 + 0.56 * (self.from_home(p) if ring is self.main else np.full(len(p), 0.5)); i = 0
            while i < len(p):
                x, y = p[i]; a, c = float(self.at(gx, x, y)), -float(self.at(gy, x, y)); q = math.hypot(a, c); i += r.randint(3, 8)
                if q < 0.16 or r.rand() < 0.22: continue
                L = (95 + 230 * r.rand()) * min(1.5, 0.5 + q); lod = 0.0 if r.rand() < 0.16 else 2.0 if r.rand() < 0.45 else 3.2
                e = (x + a / q * L + r.randn() * 14, y + c / q * L + r.randn() * 14); m = ((x + e[0]) / 2 + r.randn() * 8, (y + e[1]) / 2 + r.randn() * 8)
                self.put([(x + a / q * 20, y + c / q * 20), m, e], 1.05, (b[min(i, len(p) - 1)] + 0.05,) * 2, lod, taper=(0, 0.8), step=40)

    def streams(self):
        for q in self.meta['rivers']:
            p = smooth(np.array(q, float), 2.5); d = np.hypot(*(p - self.summit).T); b = 0.34 + 0.3 * np.clip(d / 13000, 0, 1); n = len(p); i = 0
            while i < n - 4:
                m = self.rng.randint(14, 50); self.put(p[i:i + m + 1], 0.75 + 0.55 * min(1, i / n + 0.2), b[i:i + m + 1], 1.5, 'blue', 0.95, taper=(0.12, 0.12), wob=9); i += m + self.rng.randint(0, 2)

    def symbol(self, x, y, lines, w, birth, lod):
        """A small upright picture standing on one point of the ground; lines are in metres across and up the sheet."""
        z = max(0.0, float(self.at(self.soft, x, y)))
        for l in lines:
            l = np.array(l, float); n0 = len(self.strokes); self.put(l + (x, y), w, birth, lod, taper=(0.1, 0.25), h=np.full(len(l), z), step=22)
            for s in self.strokes[n0:]: s['gy'] = np.full(len(s['p']), float(-self.at(self.grads['broad'][0], x, y)))

    def growth(self):
        """Woods stand in the folds of the lower slopes: a dense heart, thinning to single trees."""
        r = self.rng; gy, gx = self.grads['broad']; hollow = blur(self.h, 9.0) - self.broad; found = 0
        for _ in range(6000):
            if found >= 17: break
            i, j = r.randint(40, self.n - 40, 2); h = self.broad[j, i]
            if not 25 < h < 330 or hollow[j, i] < 7 or math.hypot(gx[j, i], gy[j, i]) > 0.3: continue
            c = self.plan(np.array([[i, j]], float))[0]
            if math.hypot(*(c - self.home)) < 1300 or any(math.hypot(*(c - o)) < 1900 for o in getattr(self, 'woods', [])): continue
            self.woods = getattr(self, 'woods', []) + [c]; found += 1; way = r.rand() * 3.14; long = 330 + 480 * r.rand(); spots = []
            for _k in range(r.randint(14, 46)):
                t, s = r.randn() * 0.75, r.randn() * 0.33; q = c + long * np.array([t * math.cos(way) - s * math.sin(way), t * math.sin(way) + s * math.cos(way)])
                if self.at(self.h, *q) > 15 and all(math.hypot(*(q - o)) > 112 for o, _ in spots): spots.append((q, math.hypot(t, s)))
            for q, off in sorted(spots, key=lambda s: -s[0][1]):
                s = 84 * (0.75 + 0.5 * r.rand()) * (1.15 - 0.25 * min(1, off)); a0 = -0.5 + r.randn() * 0.2; th = np.linspace(a0, a0 + 4.1 + r.randn() * 0.4, 9)
                crown = np.stack([s * 0.62 * np.cos(th) * (1 + 0.14 * r.randn(9)), s * (0.85 + 0.62 * np.sin(th) * (1 + 0.14 * r.randn(9)))], 1); b = 0.55 + 0.18 * r.rand()
                self.symbol(q[0], q[1], [crown, [(0, 0), (r.randn() * 4, s * 0.45)]] + ([[(s * 0.45, s * 0.5), (s * 0.2, s * 0.35)]] if r.rand() < 0.6 else []), 0.8, (b, b + 0.06), 0.0 if off < 0.34 and r.rand() < 0.4 else 2.1)

    def village(self):
        """The village where it stands: a few roofs from the mapped houses, the two longest lanes, and one ink ring."""
        r = self.rng; bs = sorted(self.meta['buildings'], key=lambda b: -abs(sum(p[0] * q[1] - q[0] * p[1] for p, q in zip(b[1], b[1][1:] + b[1][:1])))); put = []
        for _, ring in bs:
            c = np.array(ring).mean(0)
            if len(put) < 13 and all(abs(c[0] - o[0]) > 150 or abs(c[1] - o[1]) > 118 for o in put): put.append(c)
        for k, c in enumerate(sorted(put, key=lambda c: -c[1])):
            s = 54 * (0.85 + 0.4 * r.rand()); w = s * (0.9 + 0.5 * r.rand()); f = r.randn() * 5; b = 0.02 + 0.10 * r.rand()
            self.symbol(c[0], c[1], [[(-w, s * 0.5), (-w * 0.62, s * 1.25 + f), (w * 0.66, s * 1.2 - f), (w * 1.05, s * 0.45)], [(-w * 0.82, s * 0.62), (-w * 0.8, 0), (w * 0.8, r.randn() * 4), (w * 0.86, s * 0.55)], [(-w * 1.05, s * 0.52), (w * 1.0, s * 0.46)]], 0.85, (b, b + 0.05), 1.9 if k % 3 else 0.0)
        th = np.linspace(-2.2, -2.2 + 2 * math.pi * 1.05, 64); rr = 830 * (1 + 0.035 * np.sin(th * 2 + 1) + 0.02 * np.cos(th * 3)) + np.linspace(0, 120, 64); c = self.home + (0, 30)
        z = float(self.at(self.soft, *self.home)); self.put(np.stack([c[0] + rr * np.cos(th), c[1] + rr * np.sin(th) * 0.95], 1), 1.5, (0.86, 1.0), taper=(0.06, 0.2), h=np.full(64, z), wob=14)
        self.strokes[-1]['gy'][:] = 0; self.ring = c

    def steam(self):
        """The old mountain breathes: one thin line that wavers up out of the bowl and leans with the wind."""
        r = self.rng; v = np.array(self.meta['vent'], float); z = float(self.at(self.vast, *v)); u = np.linspace(0, 1, 40)
        for k in range(2):
            p = np.stack([v[0] + k * 150 + 700 * u ** 1.7 + 95 * u * np.sin(u * 9 + 2 * k), v[1] + 120 + (1900 - 500 * k) * u], 1)
            self.put(p, 0.8, (0.8, 0.95), a=0.6, taper=(0.1, 0.8), h=np.full(40, z), step=50); self.strokes[-1]['gy'][:] = 0
