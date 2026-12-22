#!/usr/bin/env python3
"""The Great Chart: a hand-inked chart of the whole archipelago, grown from a seed.

    python3 tools/chart/chart.py samples/old-town --seed old-town --out out/chart

Writes <out>.png and <out>.svg. Needs only numpy and Pillow. Everything drawn here is our own:
coastlines come from noise, names from the small language in names.py, letters from letters.py.
See docs/CHART.md.
"""
import argparse, base64, glob, hashlib, io, json, math, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import homeland, letters, names

W, H, G = 2400, 1560, 2            # chart size in px; field grid step
SS = 2                             # ink supersampling for the PNG
NIB = math.radians(-38)            # the angle the reed is held at
INK = {'sepia': (48, 34, 22), 'blue': (84, 102, 106), 'rust': (128, 52, 30), 'faint': (104, 82, 58)}
VELLUM = (233, 218, 184)
LETTER_NIB = math.radians(-16)    # lettering is written with a flatter nib: thick uprights, thin bars
WIND = math.radians(22)            # woods lean this far from upright, away from the prevailing wind


def seeded(seed, tag=''):
    h = hashlib.sha256((str(seed) + '/' + tag).encode()).digest()
    return np.random.RandomState(int.from_bytes(h[:4], 'little'))


def fbm(rng, shape, cell, octaves=4, gain=0.5):
    """Smooth noise in 0..1: random grids, scaled up bicubic, summed."""
    h, w = shape
    out = np.zeros(shape, np.float32); amp = 1.0; tot = 0.0
    for _ in range(octaves):
        gh, gw = max(2, int(h / cell) + 2), max(2, int(w / cell) + 2)
        g = Image.fromarray(rng.rand(gh, gw).astype(np.float32))
        out += amp * np.asarray(g.resize((w, h), Image.BICUBIC)); tot += amp
        amp *= gain; cell = max(1.5, cell / 2)
    return np.clip(out / tot, 0, 1)


def blur(a, r):
    """Gaussian blur of a float grid (Pillow will not blur float images)."""
    a = np.asarray(a, np.float32); n = max(1, int(math.ceil(r * 2.6)))
    k = np.exp(-0.5 * (np.arange(-n, n + 1) / r) ** 2).astype(np.float32); k /= k.sum()
    for ax in (0, 1):
        pad = [(n, n) if i == ax else (0, 0) for i in (0, 1)]
        b = np.pad(a, pad, mode='edge'); out = np.zeros_like(a); L = a.shape[ax]
        for i, w in enumerate(k):
            out += w * (b[i:i + L, :] if ax == 0 else b[:, i:i + L])
        a = out
    return a


def samp(a, x, y):
    """Bilinear sample of a grid by chart px."""
    gx = min(max(x / G, 0), a.shape[1] - 1.001); gy = min(max(y / G, 0), a.shape[0] - 1.001)
    i, j = int(gy), int(gx); fy, fx = gy - i, gx - j
    return (a[i, j] * (1 - fx) + a[i, j + 1] * fx) * (1 - fy) + (a[i + 1, j] * (1 - fx) + a[i + 1, j + 1] * fx) * fy


def contours(v, t):
    """Marching squares. Returns chains of (x, y) in grid units; closed ones repeat their first point."""
    b = v > t
    hx = b[:, :-1] != b[:, 1:]; vx = b[:-1, :] != b[1:, :]
    h, w = v.shape
    pt = {}
    for i, j in zip(*np.nonzero(hx)):
        a, c = v[i, j], v[i, j + 1]; pt[(0, i, j)] = (j + (t - a) / (c - a), float(i))
    for i, j in zip(*np.nonzero(vx)):
        a, c = v[i, j], v[i + 1, j]; pt[(1, i, j)] = (float(j), i + (t - a) / (c - a))
    link = {k: [] for k in pt}
    cells = (hx[:-1, :].astype(np.int8) + hx[1:, :] + vx[:, :-1] + vx[:, 1:]) > 0
    for i, j in zip(*np.nonzero(cells)):
        e = [k for k in ((0, i, j), (1, i, j + 1), (0, i + 1, j), (1, i, j)) if k in pt]
        if len(e) == 2: pairs = [(e[0], e[1])]
        elif len(e) == 4: pairs = [(e[0], e[1]), (e[2], e[3])] if b[i, j] else [(e[0], e[3]), (e[1], e[2])]
        else: pairs = []
        for p, q in pairs: link[p].append(q); link[q].append(p)
    seen = set(); out = []
    starts = [k for k in sorted(link) if len(link[k]) == 1] + sorted(link)
    for s in starts:
        if s in seen or not link[s]: continue
        chain = [s]; seen.add(s); cur = s
        while True:
            nx = [n for n in link[cur] if n not in seen]
            if not nx:
                if len(link[cur]) == 2 and s in link[cur] and len(chain) > 2: chain.append(s)
                break
            cur = nx[0]; seen.add(cur); chain.append(cur)
        if len(chain) > 3: out.append(np.array([pt[k] for k in chain], np.float32))
    return out


def chaikin(p, n=1, closed=False):
    for _ in range(n):
        q = np.roll(p, -1, 0) if closed else p[1:]
        a = p if closed else p[:-1]
        s = np.empty((len(a) * 2, 2), np.float32); s[0::2] = a * .75 + q * .25; s[1::2] = a * .25 + q * .75
        p = s if closed else np.vstack([p[:1], s, p[-1:]])
    return p


def area(p):
    return 0.5 * float(np.sum(p[:-1, 0] * p[1:, 1] - p[1:, 0] * p[:-1, 1]))


class Chart:
    def __init__(self, seed, sample, places=None, home=None, land=None):
        self.seed = seed; self.sample = sample
        self.home_file = home      # the home island's outline as a polyline file, or None to draw it from the sample
        self.land = homeland.HomeLand(land, seeded(seed, 'homeland'), contours, area) if land else None      # the island's true shore and relief
        self.places = places       # destinations from places.json, or None to invent them all
        self.placed = []           # every named place as drawn, in the shape places.json takes
        self.items = []            # ('poly', pts, ink, alpha) in drawing order; ink 'paper' erases
        self.boxes = []            # label boxes already taken
        self.log = {}

    def given(self, kind):
        return [p for p in (self.places or {}).get('places', []) if p.get('kind') == kind]

    def rec(self, kind, n, x, y):
        self.placed.append({'name': n[0], 'meaning': n[1], 'kind': kind, 'x': round(float(x) / W, 3), 'y': round(float(y) / H, 3)})

    def nearest(self, g, lo=60, hi=1e9):
        c = [s for s in self.islands if s['closed'] and lo < s['area'] < hi and not s.get('named')]
        return min(c, key=lambda s: math.hypot(s['c'][0] - g['x'] * W, s['c'][1] - g['y'] * H)) if c else None

    # ---------- the pen ----------
    def pen(self, pts, w=1.6, ink='sepia', a=1.0, taper=(0.3, 0.3), wob=0.5, rng=None, faded=True, step=3.0, contrast=None, pool=0.22, nib=NIB):
        rng = rng or self.rng
        p = np.asarray(pts, np.float32)
        if len(p) < 2: return
        d = np.hypot(*(p[1:] - p[:-1]).T); L = float(d.sum())
        if L < 0.6: return
        if faded:
            m = p[len(p) // 2]; f = self.fade_at(m[0], m[1])
            a *= f
            if a < 0.1: return
        n = max(3, int(L / step) + 1)
        s = np.concatenate([[0], np.cumsum(d)]); u = np.linspace(0, L, n)
        q = np.stack([np.interp(u, s, p[:, 0]), np.interp(u, s, p[:, 1])], 1)
        tg = np.gradient(q, axis=0); tl = np.hypot(tg[:, 0], tg[:, 1]) + 1e-6
        nr = np.stack([-tg[:, 1] / tl, tg[:, 0] / tl], 1)
        if wob > 0:                # the hand wanders: a slow drift across the line
            k = max(2, n // 5 + 2)
            drift = np.interp(np.linspace(0, 1, n), np.linspace(0, 1, k), rng.randn(k)) * wob
            q = q + nr * drift[:, None]
        t = u / L
        tap = np.ones(n)
        if taper[0] > 0: tap = np.minimum(tap, 0.18 + 0.82 * np.clip(t / taper[0], 0, 1) ** 0.7)
        if taper[1] > 0: tap = np.minimum(tap, 0.12 + 0.88 * np.clip((1 - t) / taper[1], 0, 1) ** 0.7)
        ang = np.arctan2(tg[:, 1], tg[:, 0])
        nib = 0.55 + 0.75 * np.abs(np.sin(ang - nib)) if contrast is None else (1 - contrast) + contrast * 1.45 * np.abs(np.sin(ang - nib))
        press = 1 + 0.22 * np.interp(np.linspace(0, 1, n), np.linspace(0, 1, max(2, n // 6 + 2)), rng.randn(max(2, n // 6 + 2)))
        hw = np.maximum(0.5 * w * tap * nib * press, 0.3)[:, None]
        poly = np.vstack([q + nr * hw, (q - nr * hw)[::-1]])
        self.items.append(('pen', poly, ink, float(min(1, a))))
        if pool and w >= 1.2 and L > 7 and rng.rand() < pool:          # ink pools where the pen stops
            e = q[-1] if rng.rand() < 0.75 else q[0]; r = min(1.15, w * (0.36 + 0.26 * rng.rand()))
            th = np.linspace(0, 2 * math.pi, 7)[:-1] + rng.rand() * 6; rr = r * (0.7 + 0.6 * rng.rand(6))
            self.items.append(('poly', np.stack([e[0] + rr * np.cos(th), e[1] + rr * np.sin(th)], 1), ink, float(min(1, a))))

    def blot(self, x, y, r, ink='sepia', a=1.0, rng=None):
        rng = rng or self.rng
        f = self.fade_at(x, y) * a
        if f < 0.1: return
        th = np.linspace(0, 2 * math.pi, 7)[:-1] + rng.rand() * 6
        rr = r * (0.7 + 0.6 * rng.rand(6))
        self.items.append(('poly', np.stack([x + rr * np.cos(th), y + rr * np.sin(th) * 0.85], 1), ink, float(min(1, f))))

    def erase(self, poly):
        self.items.append(('poly', np.asarray(poly, np.float32), 'paper', 1.0))

    def fade_at(self, x, y):
        return float(samp(self.fade, x, y))

    # ---------- lettering ----------
    def glyphs(self, s, hand):
        """The strokes and advance of each character of s, in the capitals or in the small italic hand."""
        out = []
        for ch in (s.upper() if hand == 'caps' else s):
            if hand != 'caps' and ch in letters.LOWER: out.append((letters.LOWER[ch], letters.LADV.get(ch, 3.3) + 0.9))
            elif ch.upper() in letters.GLYPHS: out.append((letters.GLYPHS[ch.upper()], letters.ADV.get(ch.upper(), 4) + (1.5 if hand == 'caps' else 1.0)))
            else: out.append((None, 3.0 if hand == 'caps' else 2.3))
        return out

    def text_width(self, s, size, track=0.0, hand='caps'):
        return sum(adv + track for _, adv in self.glyphs(s, hand)) * size / 6.0

    def text(self, s, x, y, size=14, ink='sepia', track=0.0, rot=0.0, curve=0.0, w=None, a=1.0, rng=None, hand='caps', faded=True):
        """Write s by hand. (x, y) is the middle of the baseline; size is the capital height.
        curve is the angle the whole line turns through: positive lets the ends fall, negative lifts them."""
        rng = rng or self.rng
        k = size / 6.0; gl = self.glyphs(s, hand); tot = sum(adv + track for _, adv in gl) * k
        ital = hand != 'caps'
        w = w or max(0.95, size * (0.135 if ital else 0.16))
        cr, sr = math.cos(rot), math.sin(rot); u = -tot / 2
        for st, adv in gl:
            adv = (adv + track) * k
            if st is not None:
                um = u + adv / 2
                if abs(curve) > 1e-3:
                    R = tot / curve; phi = um / R; ox, oy = R * math.sin(phi), R * (1 - math.cos(phi))
                else: phi = 0.0; ox, oy = um, 0.0
                sc = k * (1 + rng.randn() * 0.04); tilt = phi + rng.randn() * 0.035
                slant = (0.27 if ital else 0.09) + rng.randn() * 0.03; oy += rng.randn() * size * 0.028
                ct, stl = math.cos(tilt), math.sin(tilt)
                for stroke in st:
                    p = np.array(stroke, np.float32)
                    if len(p) >= 6: p = chaikin(p, 2)
                    gx = (p[:, 0] + (6 - p[:, 1]) * slant) * sc - adv / 2 + 0.5 * k; gy = (p[:, 1] - 6) * sc
                    lx = ox + gx * ct - gy * stl; ly = oy + gx * stl + gy * ct
                    self.pen(np.stack([x + lx * cr - ly * sr, y + lx * sr + ly * cr], 1), w, ink, a, taper=(0.1, 0.25),
                             wob=size * 0.02, rng=rng, step=max(1.1, size * 0.13), contrast=0.74, pool=0.1, faded=faded, nib=LETTER_NIB + rot)
            u += adv

    def free(self, box, margin=26):
        if box[0] < margin or box[1] < margin or box[2] > W - margin or box[3] > H - margin: return False
        return not any(box[0] < o[2] and o[0] < box[2] and box[1] < o[3] and o[1] < box[3] for o in self.boxes)

    def busy(self, box):
        """How much of a box lies on land or on the first water lines."""
        gh, gw = self.shore.shape
        j0, j1 = int(max(0, box[0] / G)), int(min(gw, box[2] / G + 1)); i0, i1 = int(max(0, box[1] / G)), int(min(gh, box[3] / G + 1))
        return float((self.shore[i0:i1, j0:j1] > 0.06).mean() + 5 * (self.height[i0:i1, j0:j1] > 0).mean()) if i1 > i0 and j1 > j0 else 1.0

    def around(self, isl, tw, th):
        """Places a name could sit beside an island: under it first, then the sides, then above, then further off."""
        c = isl['c']; P = isl['p'] - c; out = []
        for gap in (5, 11, 20, 34, 54, 80):
            for deg, pref in ((90, 0), (0, .03), (180, .04), (-90, .05), (60, .04), (120, .04), (30, .06), (150, .06), (-45, .07), (-135, .07)):
                dx, dy = math.cos(math.radians(deg)), math.sin(math.radians(deg))
                reach = float((P @ np.array([dx, dy], np.float32)).max()) + gap + abs(dx) * tw / 2 + abs(dy) * th / 2
                out.append((c[0] + dx * reach, c[1] + dy * reach, pref + gap * 0.006, 0 if abs(dy) < 0.6 else (1 if dy > 0 else -1)))
        return out

    def label(self, s, cands, size, hand='italic', sub=None, ink='sepia', track=0.3, rng=None, force=False, a=1.0, rot=0.0, curve=0.0, w=None, shy=9):
        """Letter a name at the best of the candidate spots: on clear water, off the land and off every other name."""
        rng = rng or self.rng
        tw = self.text_width(s, size, track, hand); th = size * (1.5 if hand != 'caps' else 1.25)
        if sub: tw = max(tw, self.text_width(sub, size * 0.7, 0.2, 'italic')); th += size * 0.9
        grow = tw * abs(curve) / 8 + abs(math.sin(rot)) * tw
        if callable(cands): cands = cands(tw + 10, th + grow + 6)
        best = None
        for cx, cy, pref, side in cands:
            box = (cx - tw / 2 - 5, cy - (th + grow) / 2 - 3, cx + tw / 2 + 5, cy + (th + grow) / 2 + 3)
            if not self.free(box): continue
            b = self.busy(box); sc = b * shy + pref
            if best is None or sc < best[0]: best = (sc, cx, cy, box, side, b)
            if b == 0 and pref < 0.02: break
        if best is None or (best[5] > 0.03 and not force): return False
        _, cx, cy, box, side, _b = best
        self.boxes.append(box if hand != 'caps' else (box[0] - 30, box[1] - 44, box[2] + 30, box[3] + 44))      # waters keep their distance from each other
        cv = -curve * side if side else 0.0; rt = rot if side else 0.0
        base = cy - (size * 0.38 if sub else 0) + size * 0.42
        fd = ink != 'rust' and (not force or samp(self.mist, cx, cy) > 0.15)      # a given name is only ever faint in the fog
        self.text(s, cx, base, size, ink, track, rt + rng.randn() * 0.012, cv, w=w, rng=rng, a=a, hand=hand, faded=fd)
        if sub: self.text(sub, cx + rng.randn() * 2, base + size * 0.95, size * 0.7, 'faint', 0.2, rt, cv, rng=rng, a=a, hand='italic', faded=fd)
        return True

    def outside(self, p, pad=2):
        """Split a line into the runs that lie clear of every lettered name."""
        p = np.asarray(p, np.float32)
        if not self.boxes or len(p) < 2: return [p]
        B = np.array(self.boxes, np.float32)
        ins = ((p[:, None, 0] > B[None, :, 0] - pad) & (p[:, None, 0] < B[None, :, 2] + pad) & (p[:, None, 1] > B[None, :, 1] - pad) & (p[:, None, 1] < B[None, :, 3] + pad)).any(1)
        runs = []; i = 0
        while i < len(p):
            if ins[i]: i += 1; continue
            j = i
            while j < len(p) and not ins[j]: j += 1
            if j - i >= 2: runs.append(p[i:j])
            i = j
        return runs

    # ---------- the sea and its lands ----------
    def home_outline(self):
        """The player's own map as an island. The built ground is the land; the widest streets, where they
        reach the edge, are drowned into inlets; the sea rounds the corners and bites bays into the sides."""
        if self.land:                                              # the true shore: north is up, so y turns over
            return [(q - self.land.mid) / self.land.r * (1, -1) for q in [self.land.main] + self.land.isles]
        if self.home_file:                                         # a given outline replaces everything below
            d = json.load(open(self.home_file)); polys = [np.array(q, np.float32) for q in (d['polygons'] if isinstance(d, dict) else d)]
            main = polys[0]; mid = (main.max(0) + main.min(0)) / 2; sc = np.hypot(*(main - mid).T).max()
            return [(q - mid) / sc for q in polys]
        N = 256; half = 560.0      # sea room round the mapped square
        im = Image.new('L', (N, N), 0); d = ImageDraw.Draw(im)
        st = Image.new('L', (N, N), 0); ds = ImageDraw.Draw(st)
        px = lambda p: ((p[0] + half) / (2 * half) * N, (half - p[1]) / (2 * half) * N)
        ws = []
        chunks = [json.load(open(f)) for f in sorted(glob.glob(os.path.join(self.sample, 'chunks', '*.json')))]
        for c in chunks: ws += [s.get('w', 3) for s in c.get('streets', [])]
        wide = np.percentile(ws, 88) if ws else 9e9
        for c in chunks:
            for b in c.get('buildings', []):
                if len(b['ring']) > 2: d.polygon([px(p) for p in b['ring']], fill=255)
            for s in c.get('streets', []):
                d.line([px(p) for p in s['line']], fill=130, width=2)
                if s.get('w', 3) >= wide: ds.line([px(p) for p in s['line']], fill=255, width=3)
        m = np.asarray(im.filter(ImageFilter.GaussianBlur(7)), np.float32) / 255.0
        m = m / np.percentile(m, 97)
        sm = np.asarray(st.filter(ImageFilter.GaussianBlur(2.5)), np.float32) / 255.0
        hr = seeded(self.seed, 'homeshore')
        yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
        cx, cy = float((xx * m).sum() / m.sum()), float((yy * m).sum() / m.sum())
        rad = np.hypot(xx - cx, yy - cy) / (400.0 / half * N / 2)            # 1 at the middle of each side of the mapped square
        ang = np.arctan2(yy - cy, xx - cx)
        wx, wy = (fbm(hr, (N, N), 40, 3) - 0.5) * 34, (fbm(hr, (N, N), 40, 3) - 0.5) * 34
        ii = np.clip(yy + wy, 0, N - 1).astype(int); jj = np.clip(xx + wx, 0, N - 1).astype(int)
        land = m[ii, jj] * (0.78 + 0.44 * fbm(hr, (N, N), 22, 4, 0.6))
        land -= 1.5 * sm[ii, jj] * np.clip((rad - 0.42) / 0.4, 0, 1)                # streets drowned from the shore inward
        k = 5 + hr.randint(0, 3)                                                    # the sea wears the outline unevenly round the compass
        wear = np.interp((ang + math.pi) % (2 * math.pi), np.linspace(0, 2 * math.pi, k + 1), (lambda v: np.r_[v, v[0]])(hr.rand(k)))
        land -= np.clip(rad - (0.80 + 0.42 * wear), 0, 1) * 2.2
        for _ in range(3 + hr.randint(0, 2)):                                       # bays bitten out of the sides
            a = hr.rand() * 2 * math.pi; r0 = (0.85 + 0.25 * hr.rand()) * 400.0 / half * N / 2; s = 9 + hr.rand() * 12
            land -= 0.75 * np.exp(-(((xx - cx - math.cos(a) * r0) / s) ** 2 + ((yy - cy - math.sin(a) * r0) / (s * (0.6 + 0.5 * hr.rand()))) ** 2))
        valley = (1 - np.abs(2 * fbm(hr, (N, N), 34, 3) - 1)) ** 5
        land -= 0.5 * valley * np.clip((rad - 0.3) / 0.5, 0, 1)
        land = blur(land, 1.3)
        cs = [c for c in contours(land, 0.5) if np.allclose(c[0], c[-1]) and area(c) > 0]
        cs.sort(key=lambda c: -abs(area(c)))
        main = cs[0]; keep = [main] + [c for c in cs[1:6] if abs(area(c)) > 14 and abs(area(c)) < 0.2 * abs(area(main))]
        mid = (main.max(0) + main.min(0)) / 2; sc = np.hypot(*(main - mid).T).max()
        return [(c - mid) / sc for c in keep]      # the island first, then its skerries; within the unit circle, north up

    def build_field(self):
        rng = seeded(self.seed, 'lands')
        gh, gw = H // G, W // G
        yy, xx = np.mgrid[0:gh, 0:gw].astype(np.float32) * G
        F = np.zeros((gh, gw), np.float32)
        self.regions = []

        wr = seeded(self.seed, 'warp')                             # the sea does not cut ellipses: every shape is bent before it is laid down
        xw = xx + (fbm(wr, (gh, gw), 13, 3, 0.55) - 0.5) * 46 + (fbm(wr, (gh, gw), 5, 2, 0.5) - 0.5) * 13
        yw = yy + (fbm(wr, (gh, gw), 13, 3, 0.55) - 0.5) * 46 + (fbm(wr, (gh, gw), 5, 2, 0.5) - 0.5) * 13
        F2 = np.zeros((gh, gw), np.float32)                        # the story's own isles, which must not be worn away

        def blob(x, y, rx, ry, ang, amp=1.0, into=None):
            into = F if into is None else into
            r = int(max(rx, ry) * 3 / G) + 12
            i0, i1 = max(0, int(y / G) - r), min(gh, int(y / G) + r); j0, j1 = max(0, int(x / G) - r), min(gw, int(x / G) + r)
            if i0 >= i1 or j0 >= j1: return
            dx = xw[i0:i1, j0:j1] - x; dy = yw[i0:i1, j0:j1] - y
            u = dx * math.cos(ang) + dy * math.sin(ang); v = -dx * math.sin(ang) + dy * math.cos(ang)
            into[i0:i1, j0:j1] += amp * np.exp(-((u / rx) ** 2 + (v / ry) ** 2))

        def isle(x, y, s, ang, amp=1.0, into=None):
            """One island with a character of its own: a body, points, a bitten bay, sometimes a tail of skerries."""
            blob(x, y, s * (1.0 + 0.9 * rng.rand()), s * (0.5 + 0.4 * rng.rand()), ang, amp, into)
            for _ in range(rng.randint(1, 4)):
                a = rng.rand() * 6.283; d = s * (0.7 + 0.45 * rng.rand())
                blob(x + math.cos(a) * d, y + math.sin(a) * d, s * (0.38 + 0.25 * rng.rand()), s * (0.18 + 0.16 * rng.rand()), a + rng.randn() * 0.4, amp * 0.6, into)
            if rng.rand() < 0.65:
                a = rng.rand() * 6.283; d = s * (0.7 + 0.35 * rng.rand())
                blob(x + math.cos(a) * d, y + math.sin(a) * d, s * (0.3 + 0.25 * rng.rand()), s * (0.25 + 0.2 * rng.rand()), a, -amp * 0.85, into)
            if rng.rand() < 0.38:
                a = ang + (0 if rng.rand() < 0.5 else math.pi) + rng.randn() * 0.35; d = s * 1.5; r = max(4.0, s * 0.2)
                for _ in range(rng.randint(2, 5)):
                    blob(x + math.cos(a) * d + rng.randn() * 2, y + math.sin(a) * d + rng.randn() * 2, r * 1.25, r, a, amp * 1.05, into)
                    d += r * 2.6 + 3; r = max(3.2, r * 0.8); a += rng.randn() * 0.15

        def arc(cx, cy, R, a0, a1, n, size, kind, jitter=0.07, big=0.5):
            ctr = []
            for k in range(n):
                t = (k + 0.5 + rng.randn() * 0.22) / n
                th = a0 + (a1 - a0) * t; rr = R * (1 + rng.randn() * jitter)
                x, y = cx + rr * math.cos(th), cy + rr * math.sin(th)
                s = size * (0.35 + 1.0 * math.sin(math.pi * min(1, max(0, t))) ** 1.5 * (0.5 + rng.rand())) * (1 + big * (rng.rand() < 0.2))
                tang = th + math.pi / 2 + rng.randn() * 0.3
                isle(x, y, s * math.exp(rng.randn() * 0.42), tang, 0.95 + 0.4 * rng.rand())
                for _ in range(rng.randint(0, 2)):          # skerries off the main isle
                    o = rng.randn(2) * s * 1.7
                    blob(x + o[0], y + o[1], s * 0.22 * (0.6 + rng.rand()), s * 0.16 * (0.6 + rng.rand()), rng.rand() * 3, 0.9)
                ctr.append((x, y))
            m = ctr[len(ctr) // 2]
            self.regions.append({'kind': kind, 'x': float(np.mean([c[0] for c in ctr])), 'y': float(np.mean([c[1] for c in ctr])), 'mid': m, 'r': R})

        def cluster(cx, cy, spread, n, size, kind):
            for k in range(n):
                o = rng.randn(2) * spread * np.array([1.25, 0.8])
                s = size * float(np.clip(math.exp(rng.randn() * 0.7) * 0.8, 0.28, 2.8))      # a few large, many small
                isle(cx + o[0], cy + o[1], s, rng.rand() * 3.14, 0.9 + 0.4 * rng.rand())
            self.regions.append({'kind': kind, 'x': cx, 'y': cy, 'mid': (cx, cy), 'r': spread * 1.5})

        j = lambda v, s: v + rng.randn() * s
        # tectonic arcs: long bows of high islands
        arc(j(W * 0.30, 60), j(H * 1.25, 60), H * 0.98, math.radians(j(-128, 4)), math.radians(j(-66, 4)), 11, 37, 'high', big=0.9)
        arc(j(W * 0.95, 50), j(H * -0.35, 50), H * 0.86, math.radians(j(100, 4)), math.radians(j(152, 4)), 10, 25, 'cinder', big=0.2)
        arc(j(W * 0.62, 40), j(H * 0.38, 40), H * 0.30, math.radians(j(10, 8)), math.radians(j(115, 8)), 7, 22, 'woods')
        # clusters
        few = bool(self.places)                                  # the story's own isles take the place of some of ours
        cluster(j(W * 0.20, 40), j(H * 0.66, 30), 95, 4 if few else 12, 16, 'home')
        cluster(j(W * 0.47, 40), j(H * 0.80, 25), 120, 8 if few else 18, 11, 'shoals')
        cluster(j(W * 0.80, 30), j(H * 0.24, 30), 105, 9, 19, 'mist')
        cluster(j(W * 0.10, 30), j(H * 0.30, 30), 70, 6, 16, 'woods')
        cluster(j(W * 0.93, 20), j(H * 0.70, 40), 80, 5, 14, 'edge')
        arc(j(W * 0.0, 30), j(H * 1.27, 30), H * 0.52, math.radians(j(-84, 4)), math.radians(j(-28, 4)), 5 if few else 8, 19, 'woods', big=0.2)
        cluster(j(W * 0.66, 30), j(H * 0.13, 20), 70, 5, 14, 'high')
        for _ in range(4 if few else 20):                        # lone isles and rocks in the open sea
            isle(rng.rand() * W, rng.rand() * H, 5 + 15 * rng.rand() ** 2, rng.rand() * 3, 1.1)
        # an island is raised at each destination in places.json, so the story's places are really there
        for g in (self.places or {}).get('places', []):
            if g.get('kind') in ('region', 'drowned'): continue
            sz = {'small': 10, 'mid': 19, 'large': 31}.get(g.get('size'), 15) * math.exp(rng.randn() * 0.22)
            isle(g['x'] * W, g['y'] * H, sz, rng.rand() * 3.14, 1.35, F2)
        # greater lands running off the edge
        blob(j(W * 0.03, 30), j(-H * 0.02, 20), 330, 200, 0.5, 1.5)
        blob(j(W * 0.66, 60), j(H * 1.07, 12), 430, 170, -0.08, 1.6)
        blob(j(W * 0.50, 60), j(-H * 0.07, 10), 260, 105, 0.1, 1.4)
        self.regions.append({'kind': 'mainland', 'x': W * 0.08, 'y': H * 0.07, 'mid': (W * 0.08, H * 0.07), 'r': 300})
        self.regions.append({'kind': 'mainland', 'x': W * 0.70, 'y': H * 0.97, 'mid': (W * 0.70, H * 0.97), 'r': 300})

        n1 = fbm(rng, (gh, gw), 52, 5, 0.62); n2 = fbm(rng, (gh, gw), 40, 4, 0.55); n3 = fbm(rng, (gh, gw), 6, 3, 0.6); n4 = fbm(rng, (gh, gw), 20, 3, 0.6)
        valley = (1 - np.abs(2 * n2 - 1)) ** 4                    # drowned valleys: thin ridged cuts
        Fp = (F * (0.36 + 1.15 * n1) + F2 * 0.92) * (0.72 + 0.56 * n4) + 0.30 * (n3 - 0.5) * np.clip((F + F2) * 2, 0, 1) - 0.50 * valley * np.clip(F, 0, 1.2)
        # clear water for the title, the wind mark and the home island
        hx, hy = self.regions[3]['x'] + rng.randn() * 30, self.regions[3]['y'] + rng.randn() * 20
        if self.places and self.places.get('home'): hx, hy = self.places['home']['x'] * W, self.places['home']['y'] * H
        self.home = (float(hx), float(hy)); self.home_r = 80.0
        self.wind_at = (W * 0.875, H * 0.875)
        for (cx, cy, rx, ry) in ((hx, hy, self.home_r * 1.45, self.home_r * 1.4), (self.wind_at[0], self.wind_at[1], 150, 150), (W * 0.37, H * 0.10, 480, 86)):
            Fp *= 1 - np.exp(-(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2) ** 2)
        # the player's own shore
        ho = self.home_outline(); self.home_polys = ho
        im = Image.new('L', (gw * 4, gh * 4), 0)
        for poly in ho: ImageDraw.Draw(im).polygon([((hx + q[0] * self.home_r) / G * 4, (hy + q[1] * self.home_r) / G * 4) for q in poly], fill=255)
        hm = np.asarray(im.resize((gw, gh), Image.BOX), np.float32) / 255.0
        hm = blur(hm, 0.6)
        self.height = Fp - 0.40
        self.height = np.maximum(self.height, (hm - 0.5) * 0.5); self.home_mask = hm
        self.raw = F + F2
        # where the ink gives out: mist, and the edge nobody has come back from
        fr = seeded(self.seed, 'fade')
        e = fbm(fr, (gh, gw), 120, 3)
        edge = np.clip((xx / W - (0.865 + 0.10 * (e - 0.5))) / 0.085, 0, 1)
        edge = np.maximum(edge, np.clip(((yy / H) - (0.90 + 0.12 * (e - 0.5)) - 0.5 * np.clip(0.55 - xx / W, -1, 1) * 0 - (xx / W < 0.33) * 0.0) / 0.07, 0, 1) * (xx / W < 0.30))
        mr = self.regions[5]
        if self.places and self.places.get('mist'): mr = {'x': self.places['mist']['x'] * W, 'y': self.places['mist']['y'] * H}
        self.mist_at = (mr['x'], mr['y'])
        mist = np.exp(-(((xx - mr['x']) / 250) ** 2 + ((yy - mr['y']) / 150) ** 2)) * (0.55 + 0.9 * fbm(fr, (gh, gw), 60, 3))
        self.mist = np.clip(mist * 1.25, 0, 1)
        self.fade = np.clip((1 - edge) * (1 - 0.66 * self.mist), 0, 1).astype(np.float32)
        self.fade[np.hypot(xx - self.wind_at[0], yy - self.wind_at[1]) < 150] = 1.0     # the wind mark sits in the blank
        self.wood = fbm(seeded(self.seed, 'woods'), (gh, gw), 26, 3)
        self.rough = fbm(seeded(self.seed, 'rough'), (gh, gw), 40, 3)
        gy, gx = np.gradient(self.height)
        self.sgy, self.sgx = np.gradient(blur(self.height, 3.0)); self.broad = blur(np.clip(self.height, -0.1, 0.6), 7.0)      # where the land is wide as well as high     # the broad fall of the land, for rivers
        self.shore = blur((self.height > 0).astype(np.float32), 4.0)      # falls from 0.5 at the shore to nothing about 20 px out
        self.gx, self.gy = gx, gy

    def region_at(self, x, y):
        return min(self.regions, key=lambda r: math.hypot(r['x'] - x, r['y'] - y) / (r['r'] + 150))

    # ---------- drawing the world ----------
    def coasts(self):
        rng = seeded(self.seed, 'coast')
        cs = contours(self.height, 0.0)
        self.islands = []
        if self.land:                                              # the home island's own line is drawn from the terrain, not from this grid
            polys = [q * self.home_r + self.home for q in self.home_polys]
            for q in polys:
                self.islands.append({'c': q.mean(0), 'area': abs(area(q)), 'p': q.astype(np.float32), 'closed': True, 'r': float(np.hypot(*(q - q.mean(0)).T).max()), 'true': True, 'named': True})
            cs = [c for c in cs if not any(np.hypot(*(q - (c * G).mean(0)).T).min() < 9 or self.inside(q, *(c * G).mean(0)) for q in polys)]
        for c in cs:
            p = chaikin(c * G, 1)
            closed = bool(np.allclose(c[0], c[-1]))
            ar = area(p) if closed else 0
            if closed and abs(ar) < 22: continue
            if closed and ar > 0 or not closed:
                cen = p.mean(0)
                self.islands.append({'c': cen, 'area': abs(ar) if closed else 60000.0, 'p': p, 'closed': closed,
                                     'r': float(np.hypot(*(p - cen).T).max())})
            # the shoreline, written in runs so the pen lifts and bites again
            i = 0
            while i < len(p) - 1:
                n = rng.randint(14, 44); seg = p[i:i + n + 1]; i += n
                f = self.fade_at(*seg[len(seg) // 2])
                if f < 0.5:                                # unfinished: a few touches of the pen
                    for k in range(0, len(seg) - 3, 5):
                        if rng.rand() < f * 1.8 + 0.12: self.pen(seg[k:k + 3 + rng.randint(0, 3)], 1.2, 'faint', 0.9, wob=0.3, rng=rng, faded=False)
                else:
                    self.pen(seg, 2.3, 'sepia', 1.0, taper=(0.1, 0.12), wob=0.8, rng=rng, faded=False, step=2.2)
        self.islands.sort(key=lambda s: -s['area'])
        cin = [s for s in self.islands if s['closed'] and 150 < s['area'] < 1400 and self.fade_at(*s['c']) > 0.8 and self.region_at(*s['c'])['kind'] == 'cinder']
        cin = [s for s in self.islands if s['closed'] and 150 < s['area'] < 1500 and self.fade_at(*s['c']) > 0.8]
        cr = [r for r in self.regions if r['kind'] == 'cinder'][0]
        self.perch_isle = min(cin, key=lambda s: math.hypot(s['c'][0] - cr['x'], s['c'][1] - cr['y']))
        if self.given('perch'): self.perch_isle = self.nearest(self.given('perch')[0], 100, 4000) or self.perch_isle
        self.keepout = [(self.perch_isle['c'][0], self.perch_isle['c'][1], 46)]
        self.log['islands'] = sum(1 for s in self.islands if s['closed'] and s['area'] >= 110); self.log['rocks'] = sum(1 for s in self.islands if s['area'] < 110)

    def waterlines(self):
        """Fine lines following every shore, thinner and more broken as they go out; they stop for lettering."""
        rng = seeded(self.seed, 'waterlines')
        for lvl, a, keep in ((0.36, 0.95, 0.92), (0.215, 0.88, 0.86), (0.10, 0.78, 0.72), (0.036, 0.62, 0.5), (0.009, 0.5, 0.3)):      # about 3, 6, 10, 14 and 19 px off the shore
            for c in contours(self.shore, lvl):
                for p in self.outside(chaikin(c * G, 2), 3):
                    i = 0
                    while i < len(p) - 1:
                        n = rng.randint(14, 80); seg = p[i:i + n]; i += n + rng.randint(1, 9)
                        if rng.rand() < keep and len(seg) > 4: self.pen(seg, 0.85, 'faint', a, taper=(0.3, 0.3), wob=0.22, rng=rng, pool=0)

    def cliffs(self):
        rng = seeded(self.seed, 'cliffs')
        for isl in self.islands:
            if isl.get('true'): continue
            p = isl['p']; reg = self.region_at(*isl['c'])['kind']
            base = {'cinder': 0.75, 'high': 0.45, 'mainland': 0.4, 'mist': 0.3}.get(reg, 0.18)
            i = 0
            while i < len(p) - 6:
                run = rng.randint(8, 40)
                if rng.rand() < base and isl['area'] > 250:
                    for k in range(i, min(i + run, len(p) - 1), 1):
                        if k % 2: continue
                        x, y = p[k]; gx, gy = samp(self.gx, x, y), samp(self.gy, x, y); gl = math.hypot(gx, gy)
                        if gl < 1e-5: continue
                        L = (3.5 + 4.5 * rng.rand()) * (1.3 if reg == 'cinder' else 1)
                        ix, iy = gx / gl, gy / gl
                        s = (x + ix * 1.2, y + iy * 1.2); e = (x + ix * L + rng.randn() * 0.8 + 0.8, y + iy * L + rng.randn() * 0.8)
                        self.pen([s, e], 1.3, 'sepia', 0.9, taper=(0, 0.8), wob=0.2, rng=rng, step=1.5)
                i += run + rng.randint(4, 30)

    def peak(self, x, y, s, rng, jag=0.0, shade=True):
        """One mountain, inked by hand: a lit left flank, a broken right flank and shading strokes."""
        ax, ay = x + rng.randn() * s * 0.08, y - s * (1.0 + 0.3 * rng.rand())
        lx, rx = x - s * (0.55 + 0.25 * rng.rand()), x + s * (0.6 + 0.3 * rng.rand())
        sag = s * (0.12 + 0.1 * rng.rand())
        left = [(lx, y), (lx + (ax - lx) * 0.5 + rng.randn() * s * 0.05, y + (ay - y) * 0.5 + sag), (ax, ay)]
        k = 4 + rng.randint(0, 3)
        right = [(ax, ay)]
        for i in range(1, k + 1):
            t = i / k
            right.append((ax + (rx - ax) * t + rng.randn() * s * (0.05 + jag), ay + (y - ay) * t ** (0.8) + rng.randn() * s * (0.03 + jag * 0.6)))
        self.erase(left + right[1:] + [(rx, y + 1), (lx, y + 1)])
        self.pen(chaikin(np.array(left, np.float32), 2), 1.5, taper=(0.5, 0.05), wob=0.3, rng=rng)
        self.pen(right, 1.9, taper=(0.05, 0.35), wob=0.3, rng=rng)
        if shade:
            n = int(2 + s / 4.2)
            for i in range(n):
                t = (i + 0.6) / (n + 0.6)
                sx, sy = ax + (rx - ax) * t * 0.92, ay + (y - ay) * t ** 0.8
                L = s * (0.22 + 0.3 * t) * (0.7 + 0.5 * rng.rand())
                self.pen([(sx, sy + 1), (sx - L * 0.55, sy + L)], 1.1, a=0.85, taper=(0.05, 0.7), wob=0.2, rng=rng, step=1.5)
            if s > 10:                                           # a spur down the lit side
                self.pen([(ax - s * 0.05, ay + s * 0.25), (ax - s * 0.22, ay + s * 0.55), (ax - s * 0.2, ay + s * 0.85)], 0.9, a=0.7, taper=(0.3, 0.6), rng=rng)
        return ax, ay

    def tree(self, x, y, s, rng):
        """A wind-bent tree: the trunk leans and the crown streams downwind."""
        lean = WIND + rng.randn() * 0.12
        tx, ty = x + math.sin(lean) * s * 0.9, y - math.cos(lean) * s * 0.9
        self.pen([(x, y), (x + (tx - x) * 0.4 - s * 0.05, y + (ty - y) * 0.5), (tx, ty)], 1.0, taper=(0.05, 0.4), wob=0.1, rng=rng, step=1.5)
        c = [(tx - s * 0.35, ty + s * 0.1), (tx - s * 0.1, ty - s * 0.4), (tx + s * 0.5, ty - s * 0.42), (tx + s * 1.0, ty - s * 0.12),
             (tx + s * 0.55, ty + s * 0.12), (tx + s * 0.05, ty + s * 0.2)]
        c = [(px + rng.randn() * s * 0.07, py + rng.randn() * s * 0.07) for px, py in c]
        self.erase(c)
        self.pen(chaikin(np.array(c[:5], np.float32), 2), 1.25, taper=(0.2, 0.5), wob=0.15, rng=rng, step=1.5)
        if rng.rand() < 0.6: self.pen([(tx + s * 0.1, ty), (tx + s * 0.6, ty - s * 0.08)], 0.8, a=0.7, taper=(0.3, 0.6), wob=0.1, rng=rng, step=1.5)

    def hill(self, x, y, s, rng):
        """A foothill: one low rounded stroke and a touch of shade."""
        pts = [(x - s, y), (x - s * 0.55, y - s * 0.5), (x + rng.randn() * s * 0.1, y - s * (0.7 + 0.2 * rng.rand())), (x + s * 0.6, y - s * 0.45), (x + s * 1.05, y + 0.5)]
        pts = [(a + rng.randn() * s * 0.06, b + rng.randn() * s * 0.05) for a, b in pts]
        self.erase(pts)
        self.pen(chaikin(np.array(pts, np.float32), 2), 1.2, taper=(0.35, 0.3), wob=0.2, rng=rng, step=1.5)
        for i in range(1 + (rng.rand() < 0.5)):
            self.pen([(x + s * (0.3 + 0.25 * i), y - s * (0.5 - 0.12 * i)), (x + s * (0.12 + 0.25 * i), y - s * 0.08)], 0.9, a=0.8, taper=(0.05, 0.7), wob=0.15, rng=rng, step=1.5)

    def inside(self, poly, x, y):
        px, py = poly[:-1, 0], poly[:-1, 1]; qx, qy = poly[1:, 0], poly[1:, 1]
        c = ((py > y) != (qy > y)) & (x < (qx - px) * (y - py) / (qy - py + 1e-9) + px)
        return bool(c.sum() % 2)

    def cone(self, x, y, s, rng, great=False):
        """A worn volcano: two sagging flanks, a broken rim, ridges running down from it and shade on the lee side."""
        rx, ry = s * (0.3 + 0.05 * rng.rand()), s * 0.1; ty = y - s * (0.78 + 0.1 * rng.rand()); tx = x + rng.randn() * s * 0.04
        lf = [(x - s * (1.0 + 0.15 * rng.rand()), y), (x - s * 0.62, y - s * 0.2), (x - s * 0.42, y - s * 0.5), (tx - rx, ty)]
        rf = [(tx + rx, ty + ry * 0.3), (x + s * 0.48, y - s * 0.46), (x + s * 0.74, y - s * 0.17), (x + s * (1.08 + 0.15 * rng.rand()), y + 0.5)]
        lf = [(a + rng.randn() * s * 0.025, b + rng.randn() * s * 0.02) for a, b in lf]; rf = [(a + rng.randn() * s * 0.025, b + rng.randn() * s * 0.02) for a, b in rf]
        self.erase(lf + rf)
        self.pen(chaikin(np.array(lf, np.float32), 2), 1.5, taper=(0.5, 0.05), wob=0.25, rng=rng, faded=not great)
        self.pen(chaikin(np.array(rf, np.float32), 2), 1.9, taper=(0.05, 0.4), wob=0.25, rng=rng, faded=not great)
        th = np.linspace(math.pi * 1.02, math.pi * 1.98, 12)                      # the far lip, thin
        self.pen(np.stack([tx + rx * np.cos(th), ty + ry * np.sin(th)], 1), 0.95, a=0.85, taper=(0.2, 0.2), wob=0.12, rng=rng, step=1.3, pool=0, faded=not great)
        gap = 0.55 + 0.5 * rng.rand()                                             # the near lip, broken where the wall fell
        for a0, a1 in ((0.0, gap - 0.28), (gap + 0.3, math.pi)):
            if a1 - a0 < 0.25: continue
            th = np.linspace(a0, a1, 9)
            self.pen(np.stack([tx + rx * np.cos(th), ty + ry * np.sin(th)], 1), 1.4, taper=(0.15, 0.25), wob=0.12, rng=rng, step=1.3, pool=0, faded=not great)
        for i in range(3 + great * 2):                                            # shadow inside the bowl
            u = -0.75 + i * (0.3 if great else 0.4)
            self.pen([(tx + rx * u, ty - ry * 0.75 * math.sqrt(max(0.05, 1 - u * u))), (tx + rx * u - s * 0.03, ty + ry * 0.3)], 0.85, a=0.8, taper=(0, 0.6), wob=0.08, rng=rng, step=1.1, pool=0, faded=not great)
        n = 9 if great else 4 + rng.randint(0, 2)
        for i in range(n):                                                        # ridges fanning down from the rim
            t = (i + 0.5 + rng.randn() * 0.15) / n; u = -0.9 + 1.8 * t
            sx, sy = tx + rx * u, ty + ry * math.sqrt(max(0.0, 1 - u * u)) + 1.2
            L = s * (0.34 + 0.34 * rng.rand()) * (1 - 0.35 * abs(u)); ex = sx + u * s * (0.55 + 0.2 * rng.rand()); ey = min(y - 1, sy + L)
            mid = ((sx + ex) / 2 + u * s * 0.06, (sy + ey) / 2 - s * 0.05)
            self.pen(chaikin(np.array([(sx, sy), mid, (ex, ey)], np.float32), 2), 1.15 if u > 0 else 0.95, a=0.9, taper=(0.05, 0.75), wob=0.2, rng=rng, step=1.5, pool=0, faded=not great)
            if u > 0.1:                                                           # shade between the ridges on the lee side
                for k in range(2 + great):
                    f = 0.3 + 0.25 * k; qx, qy = sx + (ex - sx) * f + 1.5, sy + (ey - sy) * f
                    self.pen([(qx, qy), (qx - s * 0.09, qy + s * 0.13)], 0.85, a=0.75, taper=(0, 0.7), wob=0.1, rng=rng, step=1.2, pool=0, faded=not great)
        return tx, ty, rx, ry, gap

    def sheet(self, p, h=0.0, lift=homeland.LIFT):
        """Plan metres and height to the sheet: north is up, and a height leans up the page."""
        k = self.home_r / self.land.r; p = np.asarray(p, float)
        return np.stack([self.home[0] + (p[:, 0] - self.land.mid[0]) * k, self.home[1] - (p[:, 1] - self.land.mid[1] + homeland.SHEAR * lift * h) * k], 1)

    def true_land(self):
        """The home island as the terrain has it. Only strokes that are worth drawing at this scale go on the sheet."""
        L = self.land; L.draw(); self.home_isle = min((s for s in self.islands if s.get('true')), key=lambda s: -s['area']); ink = 0
        for s in L.strokes:
            if s['lod'] > 1: continue
            q = self.sheet(s['p'], s['h']); hw = (s['hw'] * np.clip((1 + homeland.SHEAR * homeland.LIFT * s['gy']) / 0.25, 0, 1))[:, None]; n = s['n'] * (1, -1)
            if hw.max() > 0.2: self.items.append(('home', np.vstack([q + n * hw, (q - n * hw)[::-1]]), s['ink'], s['a'])); ink += 1
        x, y = self.sheet(L.home[None])[0]; self.harbour = (float(x), float(y)); self.log['home'] = {'metres_per_px': round(L.r / self.home_r, 1), 'strokes': len(L.strokes), 'on_sheet': ink}

    def home_land(self):
        if self.land: return self.true_land()
        self.drawn_land()

    def drawn_land(self):
        """The home island as the owner describes it: one great worn volcano with a broken caldera and a wisp of
        steam, old lava tongues reaching the sea, columnar cliffs, terraced fields and orchards on the lower
        slopes, and a small harbour. All of it is drawn inside whatever outline the island was given."""
        rng = seeded(self.seed, 'homeland'); R = self.home_r
        isl = min((s for s in self.islands if s['closed']), key=lambda s: math.hypot(s['c'][0] - self.home[0], s['c'][1] - self.home[1]))
        isl['named'] = isl.get('named', False); P = isl['p']; self.home_isle = isl
        land = lambda x, y, m=0.02: samp(self.height, x, y) > m

        def runs(pts, m=0.02):                                    # the parts of a line that lie on the island
            out = []; cur = []
            for q in pts:
                if land(q[0], q[1], m): cur.append(q)
                else:
                    if len(cur) > 2: out.append(cur)
                    cur = []
            if len(cur) > 2: out.append(cur)
            return out
        # the summit stands where the island is broadest
        best = None
        for _ in range(400):
            x, y = isl['c'] + rng.randn(2) * R * 0.16
            v = samp(self.broad, x, y)
            if land(x, y) and (best is None or v > best[0]): best = (v, x, y)
        _, sx, sy = best or (0, isl['c'][0], isl['c'][1])
        s = R * 0.5
        # old lava tongues first, so the mountain stands over their heads
        tongues = []; flows = []
        for a in (rng.rand() * 6.283 + k * 2.1 + rng.randn() * 0.3 for k in range(3)):
            x, y = sx + math.cos(a) * s * 0.55, sy + s * 0.3 + math.sin(a) * s * 0.25; pts = [(x, y)]; d = a
            for _i in range(80):
                d += rng.randn() * 0.16; x += math.cos(d) * 2.2; y += math.sin(d) * 2.2; pts.append((x, y))
                if not land(x, y, 0.0): break
            else: continue
            if len(pts) < 9: continue
            p = np.array(pts, np.float32); nrm = np.stack([-np.gradient(p[:, 1]), np.gradient(p[:, 0])], 1); nrm /= np.hypot(nrm[:, 0], nrm[:, 1])[:, None] + 1e-6
            u = np.linspace(0, 1, len(p)); ph = rng.rand() * 6
            for sd in (1, -1):                                   # two lobed banks, swelling and pinching as the flow cooled
                wd = (1.4 + 4.2 * u ** 0.8 + 1.5 * np.sin(u * (9 + 4 * rng.rand()) + ph + sd * 1.3))[:, None]
                bank = p + nrm * np.maximum(wd, 1.0) * sd; i = 0
                while i < len(bank) - 3:
                    n = rng.randint(5, 12)
                    self.pen(bank[i:i + n + 1], 1.05, a=0.9, taper=(0.25, 0.3), wob=0.35, rng=rng, step=1.5, pool=0, faded=False)
                    i += n + rng.randint(0, 2)
            for k in range(2, len(p) - 1):                       # clinker: a scatter of dots, thicker toward the toe
                for _d in range(1 + (u[k] > 0.5)):
                    o = rng.randn() * (0.6 + 2.2 * u[k]); self.blot(p[k, 0] + nrm[k, 0] * o + rng.randn() * 0.5, p[k, 1] + nrm[k, 1] * o + rng.randn() * 0.5, 0.6, a=0.8, rng=rng)
            e = p[-1]; t = p[-1] - p[-3]; t /= np.hypot(*t) + 1e-6
            for k in range(3): self.blot(e[0] + t[0] * (3 + 2.5 * k) + rng.randn() * 1.5, e[1] + t[1] * (3 + 2.5 * k) + rng.randn() * 1.5, 0.75, rng=rng)      # where it met the sea
            tongues.append(a % 6.283); flows.append(p)
        tx, ty, rx, ry, gap = self.cone(sx, sy + s * 0.45, s, rng, great=True)
        # a wisp of steam, leaning with the wind
        for k in range(2):
            x, y = tx - rx * 0.2 + k * rx * 0.5, ty - 1.5; pts = []
            for i in range(13 - k * 4):
                pts.append((x, y)); x += 0.9 + 0.5 * i * 0.3 + rng.randn() * 0.5 + math.sin(i * 1.3 + k) * 1.6; y -= 2.6 + rng.rand() * 0.6
            p = chaikin(np.array(pts, np.float32), 2)
            self.pen(p[:len(p) // 2], 1.0, 'sepia', 0.7, taper=(0.1, 0.5), wob=0.4, rng=rng, step=1.5, pool=0, faded=False)
            self.pen(p[len(p) // 2 + 2:], 0.9, 'sepia', 0.5, taper=(0.3, 0.7), wob=0.5, rng=rng, step=1.5, pool=0, faded=False)
        # terraced fields and orchards on the lower slopes, wherever the land leaves room between the flows
        spots = []
        for _ in range(1500):
            if len(spots) >= 6: break
            x, y = isl['c'] + (rng.rand(2) - 0.5) * 2 * R
            d = math.hypot(x - sx, y - sy)
            if d < s * 0.95 or (y < ty + 4 and abs(x - tx) < s * 0.8): continue            # not on the cone, nor behind it where the steam goes
            if not all(land(x + dx, y + dy, 0.05) for dx in (-8, 0, 8) for dy in (-6, 0, 6)): continue
            if any(np.hypot(f[:, 0] - x, f[:, 1] - y).min() < 11 for f in flows) or any(math.hypot(x - a, y - b) < 21 for a, b in spots): continue
            spots.append((x, y))
        for j, (ox, oy) in enumerate(spots):
            if j % 3 == 1:                                       # an orchard: trees set out in rows
                sh = rng.randn() * 0.3
                for r_ in range(4):
                    for c_ in range(5):
                        x, y = ox + (c_ - 2) * 3.6 + r_ * sh * 2 + rng.randn() * 0.4, oy + (r_ - 1.5) * 3.3 + rng.randn() * 0.4
                        if land(x, y, 0.05): self.blot(x, y, 0.8 + 0.2 * rng.rand(), a=0.85, rng=rng)
                continue
            a = math.atan2(oy - sy, ox - sx); d0 = math.hypot(ox - sx, oy - sy)
            for k in range(4 + rng.randint(0, 2)):               # terraces: short steps following the slope round
                rr = d0 + (k - 2) * 3.4; half = (9.0 + 3 * rng.rand()) / max(rr, 1); th = np.linspace(a - half, a + half + rng.randn() * 0.03, 9)
                line = [(sx + math.cos(t) * rr, sy + math.sin(t) * rr) for t in th]
                for run in runs(line, 0.05): self.pen(run, 0.9, a=0.9, taper=(0.25, 0.3), wob=0.25, rng=rng, step=1.5, pool=0, faded=False)
        # columnar cliffs where the coast faces us: close upright strokes under a broken top line
        c = P.mean(0); n = len(P); i0 = rng.randint(n); done = 0
        for off in range(0, n, 1):
            k = (i0 + off) % n; q = P[k]; out = q - c
            if not (out[1] > abs(out[0]) * 0.6): continue        # south-facing shore only
            if done > n * 0.16: break
            done += 1
            if off % 2: continue
            L = 3.6 + 2.6 * rng.rand() + 1.5 * math.sin(off * 0.5)
            self.pen([(q[0] + rng.randn() * 0.3, q[1] - 0.8), (q[0] + rng.randn() * 0.4, q[1] - L)], 1.0, a=0.9, taper=(0.05, 0.5), wob=0.08, rng=rng, step=1.2, pool=0, faded=False)
        # the harbour: a small hooked mole in the lee of the land, and a second stub facing it
        lee = max(range(n), key=lambda k: (P[k] - c) @ np.array([math.cos(WIND + 0.9), math.sin(WIND + 0.9)], np.float32) + rng.rand() * 4)
        q = P[lee]; o = q - c; o /= np.hypot(*o) + 1e-6; tq = np.array([-o[1], o[0]])
        self.pen(chaikin(np.array([q - o * 1.5, q + o * 6, q + o * 9 + tq * 4, q + o * 8 + tq * 8], np.float32), 2), 1.5, taper=(0.05, 0.25), wob=0.15, rng=rng, step=1.3, pool=0, faded=False)
        q2 = q + tq * 13 - o * 1.0
        self.pen([q2 - o * 1.5, q2 + o * 4.5, q2 + o * 5.5 - tq * 1.5], 1.3, taper=(0.05, 0.3), wob=0.1, rng=rng, step=1.3, pool=0, faded=False)
        self.harbour = (float(q[0]), float(q[1])); self.log['home'] = {'summit': [int(tx), int(ty)], 'tongues': len(tongues), 'harbour': [int(q[0]), int(q[1])]}

    def uplands(self):
        """Ranges are drawn as ridgelines: a spine walked along the high ground, a few tall peaks on it,
        spurs and foothills off it, rivers running down to the sea, a wood or two, and the rest left bare."""
        rng = seeded(self.seed, 'uplands')
        cand = []; rivers = []; gh, gw = self.height.shape
        hmins = {'high': 0.10, 'cinder': 0.08, 'mainland': 0.12, 'mist': 0.12, 'woods': 0.19, 'home': 0.16, 'shoals': 0.30, 'edge': 0.14}

        def ok(x, y):
            if not (12 < x < W - 12 and 12 < y < H - 12) or self.fade_at(x, y) < 0.55: return False
            if math.hypot(x - self.home[0], y - self.home[1]) < self.home_r * 1.1: return False
            return not any(abs(x - kx) < kr and -kr * 0.3 < y - ky < kr * 0.8 for kx, ky, kr in self.keepout)

        def stand(x, y, s):                                      # a peak's foot must be on land, clear of the shore
            return samp(self.height, x - s * 0.6, y) > 0.015 and samp(self.height, x + s * 0.65, y) > 0.015 and samp(self.height, x, y + 2) > 0.015

        near = sorted((s for s in self.islands if s['closed'] and 700 < s['area'] < 14000 and s is not self.perch_isle and self.home_r * 1.1 < math.hypot(s['c'][0] - self.home[0], s['c'][1] - self.home[1]) < 520),
                      key=lambda s: math.hypot(s['c'][0] - self.home[0], s['c'][1] - self.home[1]))
        arc = [s for s in near if abs(((math.atan2(s['c'][1] - self.home[1], s['c'][0] - self.home[0]) - (near and math.atan2(near[0]['c'][1] - self.home[1], near[0]['c'][0] - self.home[0]) or 0)) + math.pi / 2) % math.pi - math.pi / 2) < 0.75][:4]
        self.log['sisters'] = [[int(s['c'][0]), int(s['c'][1])] for s in arc]
        for s in arc: s['cone'] = True                           # the home island's sisters: one line of old fire through it
        for isl in self.islands:
            if isl['area'] < 130 or isl.get('true') or isl is self.perch_isle or math.hypot(isl['c'][0] - self.home[0], isl['c'][1] - self.home[1]) < self.home_r * 0.8: continue
            p = isl['p']; c = isl['c']; reg = self.region_at(*c)['kind']; hmin = hmins[reg]
            x0, y0 = np.maximum(p.min(0), 8); x1, y1 = np.minimum(p.max(0), (W - 8, H - 8))
            if x1 - x0 < 6 or y1 - y0 < 6: continue
            step = max(4.0, (x1 - x0) / 46, (y1 - y0) / 46)
            xs = np.arange(x0, x1, step); ys = np.arange(y0, y1, step)
            hh = self.height[np.ix_(np.clip((ys / G).astype(int), 0, gh - 1), np.clip((xs / G).astype(int), 0, gw - 1))]
            order = np.argsort(-self.broad[np.ix_(np.clip((ys / G).astype(int), 0, gh - 1), np.clip((xs / G).astype(int), 0, gw - 1))], axis=None)      # ranges rise from the body of the land
            q = p - c; ev, evec = np.linalg.eigh(np.cov(q.T)); ax = evec[:, 1]
            span = float((x1 - x0) * (y1 - y0)); wide = not isl['closed'] and span > 20000
            big = max(isl['area'], span * 0.6) if wide else isl['area']; rad = max(isl['r'], 170) if wide else isl['r']      # a land running off the sheet is larger than what shows
            nr = 1 if big < 9000 else 1 + rng.randint(0, 2) if big < 25000 else 2 + rng.randint(0, 2) if big < 70000 else 3 + rng.randint(0, 2)
            reach = int(np.clip(rad * (0.45 + 0.5 * rng.rand()) / 8, 1, 60))      # a range crosses part of an island, never all of it
            if reg in ('woods', 'home', 'shoals', 'edge') and rng.rand() < 0.55: nr -= 1
            if big < 900 and rng.rand() > {'cinder': 0.8, 'high': 0.6}.get(reg, 0.3): nr = 0
            spines = []; taken = []
            if isl.get('cone'):
                nr = 0; vs = float(np.clip(rad * 0.42, 9, 19))
                for flat in order[:600]:
                    i, j = divmod(int(flat), hh.shape[1]); tx, ty = float(xs[j]), float(ys[i])
                    if ok(tx, ty) and self.inside(p, tx, ty) and stand(tx, ty + vs * 0.5, vs * 1.1): cand.append((ty + vs * 0.5, 'v', tx, vs, reg)); taken.append((tx, ty)); break
            for flat in order[:3000]:
                if len(spines) >= nr: break
                i, j = divmod(int(flat), hh.shape[1]); tx, ty, th = float(xs[j]), float(ys[i]), float(hh[i, j])
                if th < hmin * 0.75: continue
                if not ok(tx, ty) or (isl['closed'] and not self.inside(p, tx, ty)): continue
                if any(math.hypot(tx - a, ty - b) < 60 for a, b in taken): continue

                def walk(x, y, d):
                    out = []
                    for _ in range(reach):
                        best = None; a0 = math.atan2(d[1], d[0])
                        for da in (0, -0.35, 0.35, -0.75, 0.75):
                            nx, ny = x + math.cos(a0 + da) * 8, y + math.sin(a0 + da) * 8
                            h = samp(self.height, nx, ny) - abs(da) * 0.025 + rng.randn() * 0.006
                            if best is None or h > best[0]: best = (h, nx, ny, a0 + da)
                        h, x, y, a1 = best
                        if h < hmin * 0.5 or not ok(x, y) or any(math.hypot(x - a, y - b) < 30 for a, b in taken): break
                        d = (math.cos(a1), math.sin(a1)); out.append((x, y, h))
                    return out
                sp = walk(tx, ty, -ax)[::-1] + [(tx, ty, th)] + walk(tx, ty, ax)
                spines.append(sp); taken += [(a, b) for a, b, _ in sp]
            n0 = len(cand)
            for sp in spines:
                S = np.array(sp, np.float32); n = len(S)
                seg = np.hypot(*(S[1:, :2] - S[:-1, :2]).T) if n > 1 else np.zeros(0); cum = np.concatenate([[0], np.cumsum(seg)]); L = float(cum[-1])
                tops = [rng.rand() * L for _ in range(1 + (L > 90) + (L > 220))]          # the few tall peaks of the range
                pos = 0.0; last_s = 10
                while pos <= L + 0.1:
                    x = float(np.interp(pos, cum, S[:, 0])) if n > 1 else S[0, 0]; y = float(np.interp(pos, cum, S[:, 1])) if n > 1 else S[0, 1]
                    h = float(np.interp(pos, cum, S[:, 2])) if n > 1 else S[0, 2]
                    k = min(n - 1, int(np.searchsorted(cum, pos))); t = S[min(k + 1, n - 1), :2] - S[max(k - 1, 0), :2]; tl = np.hypot(*t) + 1e-6; t = t / tl
                    nearest_top = min(abs(pos - tp) for tp in tops)
                    s = (8.5 + 36 * max(0.0, h - hmin)) * (1 + 0.75 * math.exp(-(nearest_top / 16.0) ** 2)) * (0.8 + 0.4 * rng.rand())
                    s = float(np.clip(s, 7, max(8.5, min(28, rad * 0.42)))) * (1.12 if reg == 'cinder' else 1)
                    px_, py_ = x + rng.randn() * 2.2, y + s * 0.5 + rng.randn() * 1.5
                    for _try in range(4):
                        if stand(px_, py_, s): cand.append((py_, 'm', px_, s, reg)); last_s = s; break
                        s *= 0.72; py_ -= s * 0.12
                        if s < 6.2: break
                    if rng.rand() < 0.6:                                              # a foothill to one side
                        sd = 1 if rng.rand() < 0.5 else -1; dist = s * (0.9 + 0.9 * rng.rand())
                        fx, fy = x - t[1] * sd * dist + rng.randn() * 3, y + t[0] * sd * dist + s * 0.5 + abs(rng.randn()) * 4
                        fs = 4.2 + 2.8 * rng.rand()
                        if samp(self.height, fx, fy) > 0.035 and stand(fx, fy, fs) and ok(fx, fy): cand.append((fy, 'f', fx, fs, reg))
                    pos += max(7.0, s * (0.7 + 0.45 * rng.rand())) + (14 + 18 * rng.rand() if rng.rand() < 0.13 else 0)      # now and then a pass
                    if L == 0: break
                for _ in range(0 if n < 5 else rng.randint(0, 2)):                    # spurs running off the spine
                    k = rng.randint(1, n - 1); t = S[min(k + 1, n - 1), :2] - S[k - 1, :2]; a = math.atan2(t[1], t[0]) + (1 if rng.rand() < 0.5 else -1) * (1.0 + 0.5 * rng.rand())
                    x, y = S[k, 0], S[k, 1]; s = last_s * 0.72
                    for _i in range(2 + rng.randint(0, 3)):
                        x += math.cos(a) * s * 0.8; y += math.sin(a) * s * 0.8; a += rng.randn() * 0.2
                        if samp(self.height, x, y) < 0.05 or not ok(x, y) or not stand(x, y + s * 0.5, s): break
                        cand.append((y + s * 0.5, 'm' if s > 7.5 else 'f', x, max(4.5, s), reg)); s *= 0.76
                for _w in range((big > 1800 and rng.rand() < 0.75) + (big > 9000) + (big > 30000 and rng.rand() < 0.6)):      # rivers, from the heights to the sea
                    best = None
                    for _try in range(7):
                        k = rng.randint(0, n); t = S[min(k + 1, n - 1), :2] - S[max(k - 1, 0), :2]; tl = np.hypot(*t) + 1e-6
                        sd = 1 if rng.rand() < 0.5 else -1; x, y = S[k, 0] - t[1] / tl * sd * 9, S[k, 1] + t[0] / tl * sd * 9 + 5
                        pts = [(x, y)]; vx = vy = 0.0; hit = False; ph = rng.rand() * 6.283; wl = 9 + rng.rand() * 9
                        for _i in range(260):
                            gx, gy = samp(self.sgx, x, y), samp(self.sgy, x, y); gl = math.hypot(gx, gy) + 1e-9
                            m = 0.5 * math.sin(_i / wl + ph)                      # it wanders as it falls
                            dx, dy = -gx / gl, -gy / gl; dx, dy = dx - dy * m, dy + dx * m
                            vx = 0.6 * vx + 0.4 * dx + rng.randn() * 0.1; vy = 0.6 * vy + 0.4 * dy + rng.randn() * 0.1
                            vl = math.hypot(vx, vy) + 1e-9; x += vx / vl * 2.4; y += vy / vl * 2.4
                            if not (8 < x < W - 8 and 8 < y < H - 8): break
                            pts.append((x, y))
                            if samp(self.height, x, y) <= 0.004: hit = True; break
                        if hit and len(pts) >= 14 and ok(*pts[len(pts) // 2]) and (best is None or len(pts) > len(best)) and all(np.hypot(*(np.array(pts[-1]) - r[-1])) > 30 for r in rivers): best = pts
                    if best: rivers.append(np.array(best, np.float32))
            if not any(c[1] in 'mv' for c in cand[n0:]) and big > 500 and rng.rand() < 0.8:                         # no range: a few low downs on the highest ground
                for flat in order[:200]:
                    i, j = divmod(int(flat), hh.shape[1]); tx, ty = float(xs[j]), float(ys[i])
                    if not ok(tx, ty) or (isl['closed'] and not self.inside(p, tx, ty)) or samp(self.height, tx, ty) < 0.06: continue
                    for _ in range(3 + rng.randint(0, 3 + (big > 4000) * 3)):
                        fx, fy = tx + rng.randn() * min(30, rad * 0.4), ty + rng.randn() * min(14, rad * 0.22); fs = 5.5 + 4.5 * rng.rand()
                        if samp(self.height, fx, fy) > 0.04 and stand(fx, fy, fs) and ok(fx, fy): cand.append((fy, 'f', fx, fs, reg))
                    taken.append((tx, ty)); break
            # woods: one or two stands on low ground, bunched, never spread evenly
            nw = {'woods': 1 + rng.randint(0, 3), 'home': rng.randint(0, 2), 'mainland': 1 + rng.randint(0, 2), 'high': rng.randint(0, 2), 'mist': rng.randint(0, 2), 'edge': rng.randint(0, 2)}.get(reg, 0)
            if big < 900: nw = 1 if rng.rand() < {'woods': 0.55, 'home': 0.3}.get(reg, 0.12) else 0
            if big > 30000: nw += 1
            for _ in range(nw):
                for _try in range(40):
                    wx_, wy_ = x0 + rng.rand() * (x1 - x0), y0 + rng.rand() * (y1 - y0)
                    h = samp(self.height, wx_, wy_)
                    if 0.05 < h < hmin + 0.08 and ok(wx_, wy_) and all(math.hypot(wx_ - a, wy_ - b) > 16 for a, b in taken): break
                else: continue
                R = min((11 + rng.rand() * 26) * (1.4 if reg == 'woods' else 1), isl['r'] * 0.55) if big >= 900 else 9
                for ty in np.arange(wy_ - R * 0.8, wy_ + R * 0.8, 6.5):
                    for tx in np.arange(wx_ - R * 1.3, wx_ + R * 1.3, 8.5):
                        x, y = tx + rng.randn() * 2.6, ty + rng.randn() * 2.0
                        dd = math.hypot((x - wx_) / 1.3, (y - wy_) / 0.8) / R + (samp(self.wood, x, y) - 0.5) * 1.3
                        if dd < 1 and samp(self.height, x, y) > 0.035 and samp(self.height, x + 6, y - 5) > 0.01 and ok(x, y) and all(math.hypot(x - a, y - b) > 10 for a, b in taken):
                            cand.append((y, 't', x, 5.6 + 2.8 * rng.rand(), reg))
            if reg == 'cinder' and big > 500:                                         # burnt ground, hatched in patches
                for _ in range(int(big / 160)):
                    x, y = x0 + rng.rand() * (x1 - x0), y0 + rng.rand() * (y1 - y0)
                    if samp(self.height, x, y) > 0.05 and samp(self.rough, x, y) > 0.52 and ok(x, y): cand.append((y, 'h', x, 3, reg))
            for _ in range(rng.randint(0, 3) if big > 500 else 0):                    # a tuft of bent grass on bare ground
                x, y = x0 + rng.rand() * (x1 - x0), y0 + rng.rand() * (y1 - y0)
                if samp(self.height, x, y) > 0.06 and ok(x, y) and all(math.hypot(x - a, y - b) > 14 for a, b in taken): cand.append((y, 'g', x, 3, reg))
        for r in rivers:
            self.pen(r, 1.8, 'sepia', 0.95, taper=(0.6, 0.0), wob=0.25, rng=rng, step=2.0, pool=0)
        self.log['rivers'] = len(rivers); self.log['peaks'] = sum(1 for c in cand if c[1] == 'm')
        cand.sort(key=lambda c: c[0])
        for y, k, x, s, reg in cand:
            if k == 'm': self.peak(x, y, s, rng, jag=0.07 if reg == 'cinder' else 0.0)
            elif k == 'v': self.cone(x, y, s, rng)
            elif k == 'f': self.hill(x, y, s, rng)
            elif k == 't': self.tree(x, y, s, rng)
            elif k == 'h':
                L = 5 + rng.rand() * 5
                self.pen([(x, y), (x - L * 0.6, y + L)], 1.0, a=0.6, taper=(0.1, 0.6), wob=0.3, rng=rng, step=1.5)
            else:
                for i in range(3): self.pen([(x + i * 1.6, y), (x + i * 1.6 + 2.2, y - 3.5 - i * 0.6)], 0.8, a=0.7, taper=(0, 0.7), wob=0.1, rng=rng, step=1.2)

    def sea_marks(self):
        rng = seeded(self.seed, 'sea')
        # reefs: small crossed strokes and stipple just off chosen shores
        rn = fbm(rng, self.height.shape, 30, 2)
        for _ in range(9000):
            x, y = rng.rand() * W, rng.rand() * H
            h = samp(self.shore, x, y)
            if not (0.02 < h < 0.3) or samp(self.height, x, y) > 0 or not self.free((x - 3, y - 3, x + 3, y + 3), 0): continue
            reg = self.region_at(x, y)['kind']
            if samp(rn, x, y) < {'shoals': 0.45, 'cinder': 0.56, 'edge': 0.55}.get(reg, 0.66): continue
            if rng.rand() < 0.3:
                s = 2.2 + rng.rand() * 1.6; r = rng.rand() * 3
                for q in (r, r + 1.4 + rng.randn() * 0.2):
                    self.pen([(x - math.cos(q) * s, y - math.sin(q) * s), (x + math.cos(q) * s, y + math.sin(q) * s)], 1.0, a=0.85, taper=(0.3, 0.4), wob=0.15, rng=rng, step=1.2)
            else: self.blot(x, y, 0.75, a=0.8, rng=rng)
        # currents: streamlines of a flow that bends round the land
        gh, gw = self.height.shape
        land = blur(np.clip(self.raw, 0, 1.5), 26)
        psi = fbm(rng, (gh, gw), 260, 2) * 3.0 + fbm(rng, (gh, gw), 70, 2) * 0.55 + land * 1.6 + np.linspace(0, 1.6, gh, dtype=np.float32)[:, None]
        py, px = np.gradient(psi)
        made = 0; streams = []
        for _ in range(400):
            if made >= 5: break
            x, y = 60 + rng.rand() * (W - 120), 60 + rng.rand() * (H - 120)
            if samp(self.shore, x, y) > 0.002 or self.fade_at(x, y) < 0.7: continue
            last = (x, y); pts = [(x, y)]
            for _s in range(rng.randint(30, 62)):
                vx, vy = samp(py, x, y), -samp(px, x, y); vl = math.hypot(vx, vy) + 1e-9
                if len(pts) > 1 and (vx * (x - pts[-2][0]) + vy * (y - pts[-2][1])) / vl < 2.5: break      # the stream will not double back
                x += vx / vl * 5; y += vy / vl * 5
                if not (30 < x < W - 30 and 30 < y < H - 30) or samp(self.shore, x, y) > 0.012: break
                if samp(self.mist, x, y) > 0.3 or not self.free((x - 7, y - 7, x + 7, y + 7), 0): break      # names are lettered on clear water
                pts.append((x, y))
            if len(pts) < 22: continue
            p = np.array(pts, np.float32); ch = p[-1] - p[0]; cl = np.hypot(*ch) + 1e-6
            if np.abs((p[:, 0] - p[0, 0]) * ch[1] - (p[:, 1] - p[0, 1]) * ch[0]).max() < 0.13 * cl: continue   # no ruled lines at sea
            d = np.diff(p, axis=0); tu = np.abs(np.diff(np.unwrap(np.arctan2(d[:, 1], d[:, 0]))))
            if tu.max() > 0.5: continue                          # and no corners: water turns slowly
            if any(np.hypot(p[:, None, 0] - o[None, :, 0], p[:, None, 1] - o[None, :, 1]).min() < 70 for o in streams): continue      # nor do two streams cross
            streams.append(p)
            made += 1
            nrm = np.stack([-np.gradient(p[:, 1]), np.gradient(p[:, 0])], 1); nrm /= np.hypot(nrm[:, 0], nrm[:, 1])[:, None] + 1e-6
            lines = [p]                                          # streams run in company: one or two drawn beside the first
            for sd in ((1,), (1, -1), (-1,), ())[rng.randint(4)]:
                a, b_ = rng.randint(1, 6), rng.randint(3, 9)
                lines.append((p + nrm * sd * (7 + rng.rand() * 4) * (0.8 + 0.4 * np.sin(np.linspace(0, 3.1, len(p))))[:, None])[a:len(p) - b_])
            for q in lines:
                i = 0
                while i < len(q) - 6:                            # a long line, lifted and resumed
                    n = rng.randint(14, 40)
                    self.pen(q[i:i + n], 1.25, 'blue', 0.7, taper=(0.5, 0.5), wob=0.8, rng=rng, pool=0)
                    i += n + rng.randint(2, 6)
            e = p[-1]; t = p[-1] - p[-4]; t = t / (np.hypot(*t) + 1e-6)   # the hooked tail shows the set of the stream
            self.pen([e, e - t * 7 + np.array([-t[1], t[0]]) * 4.5], 1.1, 'blue', 0.7, taper=(0, 0.6), wob=0.1, rng=rng, step=1.5)
        # the open sea: small wave marks, in drifts, never evenly spread
        wn = fbm(rng, self.height.shape, 90, 3)
        for _ in range(5200):
            x, y = rng.rand() * W, rng.rand() * H
            if samp(self.shore, x, y) > 0.001 or samp(wn, x, y) < 0.53 or rng.rand() < 0.4: continue
            if any(o[0] < x < o[2] and o[1] < y < o[3] for o in self.boxes): continue
            L = 5 + rng.rand() * 7
            self.pen([(x, y), (x + L * 0.3, y - 1.6), (x + L * 0.6, y + 0.3), (x + L, y - 1.0)], 0.95, 'blue', 0.6, taper=(0.4, 0.5), wob=0.25, rng=rng, step=1.5)
        # sandbanks in the shoals: dotted round, the way a pilot marks ground he would not cross
        for c in contours(self.shore, 0.003):
            p = c * G
            if self.region_at(*p.mean(0))['kind'] != 'shoals' and rng.rand() < 0.8: continue
            for k in range(0, len(p), 3):
                if self.region_at(*p[k])['kind'] == 'shoals' and rng.rand() < 0.8: self.blot(p[k][0] + rng.randn() * 0.6, p[k][1] + rng.randn() * 0.6, 0.8, 'sepia', 0.75, rng=rng)
        # mist: unfinished ink, level strokes that never close
        for _ in range(3400):
            x, y = rng.rand() * W, rng.rand() * H
            m = samp(self.mist, x, y)
            if m < 0.18 or rng.rand() > m * 0.8: continue
            L = 14 + rng.rand() * 50; k = 5
            pts = [(x + L * i / k, y + math.sin(i * 1.3 + rng.rand()) * 1.6 + rng.randn() * 0.5) for i in range(k + 1)]
            for run in self.outside(pts, 2): self.pen(run, 0.95, 'faint', 0.35 + 0.45 * rng.rand(), taper=(0.5, 0.5), wob=0.7, rng=rng, faded=False, pool=0)

    # ---------- small things worth sailing to ----------
    def ruin(self, x, y, rng, s=1.0):
        hs = [9, 6.5, 10, 4]
        self.erase([(x - 11 * s, y - 12 * s), (x + 15 * s, y - 12 * s), (x + 15 * s, y + 2), (x - 11 * s, y + 2)])
        for i, h in enumerate(hs):
            cx = x + (i - 1.5) * 4.2 * s + rng.randn() * 0.4
            self.erase([(cx - 1.6, y), (cx - 1.6, y - h * s), (cx + 1.6, y - h * s), (cx + 1.6, y)])
            self.pen([(cx - 1.1, y), (cx - 0.9 + rng.randn() * 0.3, y - h * s)], 1.1, taper=(0, 0.1), wob=0.15, rng=rng, step=1.5)
            self.pen([(cx + 1.1, y), (cx + 1.0 + rng.randn() * 0.3, y - h * s)], 1.4, taper=(0, 0.1), wob=0.15, rng=rng, step=1.5)
            self.pen([(cx - 1.7, y - h * s), (cx + 1.8, y - h * s + rng.randn() * 0.5)], 1.2, taper=(0, 0), wob=0.1, rng=rng, step=1.5)
        self.pen([(x - 8.5 * s, y - 10.4 * s), (x - 1.5 * s, y - 10.9 * s)], 1.6, taper=(0, 0.2), wob=0.2, rng=rng, step=1.5)   # what is left of the lintel
        self.pen([(x - 9 * s, y + 0.8), (x + 9 * s, y + 1.2)], 1.0, a=0.8, taper=(0.3, 0.3), rng=rng)
        self.pen([(x + 9.5 * s, y - 0.5), (x + 13 * s, y - 1.5)], 1.8, taper=(0.1, 0.3), rng=rng, step=1.5)                 # a fallen drum

    def stones(self, x, y, rng):
        n = 5 + rng.randint(0, 3)
        for i in range(n):
            th = math.pi * (1.05 + 0.9 * i / (n - 1)) if i < n else 0
            th = 2 * math.pi * i / n + 0.3
            sx, sy = x + math.cos(th) * 12, y + math.sin(th) * 5
            h = 7 + rng.rand() * 4 + (3 if i == 1 else 0)
            if i == 0: self.erase([(x - 15, y - 14), (x + 15, y - 14), (x + 15, y + 7), (x - 15, y + 7)])
            self.pen([(sx, sy), (sx + rng.randn() * 0.6 + 0.5, sy - h)], 2.7, taper=(0, 0.35), wob=0.15, rng=rng, step=1.5)
        self.pen([(x - 5, y + 5.5), (x + 6, y + 5.8)], 0.8, a=0.6, taper=(0.4, 0.4), rng=rng)

    def perch(self, x, y, rng):
        """The dragon's crag: one leaning spire with a hooked top, clawed bare, and nothing growing."""
        s = 50; y0 = y
        l = [(x - 17, y), (x - 11, y - 16), (x - 8, y - 31), (x - 2, y - s), (x + 4, y - s - 12), (x + 12, y - s - 9)]
        r = [(x + 12, y - s - 9), (x + 8, y - s - 1), (x + 11, y - 36), (x + 10, y - 20), (x + 19, y - 12), (x + 24, y)]
        l = [(a + rng.randn() * 0.8, b + rng.randn() * 0.8) for a, b in l]; r = [l[-1]] + [(a + rng.randn() * 0.8, b + rng.randn() * 0.8) for a, b in r[1:]]
        self.erase(l + r[1:])
        self.pen(l, 1.7, taper=(0.3, 0.05), wob=0.4, rng=rng)
        self.pen(r, 2.2, taper=(0.05, 0.3), wob=0.4, rng=rng)
        for i in range(11):
            t = (i + 1) / 12.0; sx = x + 9 - t * 1 + (9 * max(0, t - 0.6)); sy = y - s + t * s
            self.pen([(sx, sy), (sx - 5 - 3 * t, sy + 4 + 4 * t)], 1.1, a=0.85, taper=(0, 0.7), wob=0.2, rng=rng, step=1.5)
        for i in range(3):                                       # three long scores down the lit face
            self.pen([(x - 4 + i * 2.6, y - 36 + i), (x - 7.5 + i * 2.6, y - 18 + i)], 0.9, a=0.8, taper=(0.1, 0.7), wob=0.2, rng=rng, step=1.5)
        for i in range(7): self.blot(x - 16 + rng.rand() * 40, y + 2 + rng.rand() * 4, 0.8, rng=rng)

    def drowned(self, x, y, rng):
        """A place the sea took: a shore that is only remembered, and stone tops above the water."""
        th = np.linspace(0, 2 * math.pi, 40); rr = 62 * (1 + 0.22 * np.interp(th, np.linspace(0, 2 * math.pi, 9), np.r_[rng.randn(8), 0]))
        ring = np.stack([x + rr * np.cos(th) * 1.5, y + rr * np.sin(th) * 0.8], 1)
        for i in range(0, 38, 3):
            if rng.rand() < 0.85: self.pen(ring[i:i + 2 + rng.randint(0, 2)], 1.0, 'faint', 0.8, taper=(0.3, 0.3), wob=0.3, rng=rng)
        for i in range(7):
            tx, ty = x + rng.randn() * 34, y + rng.randn() * 13; h = 5 + rng.rand() * 8
            self.pen([(tx - 1, ty), (tx - 0.8, ty - h)], 1.0, taper=(0, 0.1), wob=0.1, rng=rng, step=1.5)
            self.pen([(tx + 1.2, ty), (tx + 1, ty - h + rng.randn())], 1.3, taper=(0, 0.1), wob=0.1, rng=rng, step=1.5)
            self.pen([(tx - 5, ty + 1), (tx - 1.5, ty + 0.3), (tx + 2, ty + 1.2), (tx + 6, ty + 0.4)], 0.9, 'blue', 0.8, taper=(0.4, 0.4), wob=0.3, rng=rng, step=1.5)
        for i in range(9):
            tx, ty = x + rng.randn() * 52, y + rng.randn() * 20
            self.pen([(tx - 6, ty), (tx - 2, ty - 1), (tx + 2, ty + 0.6), (tx + 7, ty - 0.4)], 0.8, 'blue', 0.6, taper=(0.4, 0.4), wob=0.3, rng=rng, step=1.5)

    def wind_mark(self, x, y, rng):
        """Our own wind mark: a tall leaf for the north, hatched down one side, three plain leaves for the
        other quarters, and between them four reeds bent the way the prevailing wind bends everything here."""
        turn = math.radians(-3 + rng.randn() * 1.5)               # set down by eye, not by rule

        def leaf(deg, L, wd, hatch):
            a = math.radians(deg) + turn + rng.randn() * 0.012; d = np.array([math.cos(a), math.sin(a)]); n = np.array([-d[1], d[0]])
            o = np.array([x, y]) + d * 7; tip = o + d * L
            for sg in (-1, 1):
                side = [o, o + d * L * 0.22 + n * sg * wd, o + d * L * 0.5 + n * sg * wd * 0.8, o + d * L * 0.8 + n * sg * wd * 0.35, tip]
                self.pen(chaikin(np.array(side, np.float32), 2), 1.5 if sg > 0 else 1.15, taper=(0.15, 0.5), wob=0.6, rng=rng, faded=False, step=2)
            if hatch:
                for t in np.arange(0.1, 0.86, 3.0 / L):
                    wdt = wd * (0.95 - 0.75 * t) if t > 0.22 else wd * (0.4 + t * 2.4)
                    c0 = o + d * L * (t + rng.randn() * 0.004)
                    self.pen([c0 + n * 0.3, c0 + n * wdt * 0.95 + d * 2.2], 1.25, a=0.95, taper=(0.05, 0.5), wob=0.12, rng=rng, faded=False, step=1.5, pool=0)
            return tip
        tip = leaf(-90, 118, 8.5, True)
        leaf(90, 72, 6.5, False); leaf(0, 58, 5.6, False); leaf(180, 58, 5.6, False)
        for deg, L, bend in ((-45, 46, 0.55), (45, 36, 0.5), (135, 41, 0.55), (225, 48, 0.45)):
            a = math.radians(deg) + turn; pts = []
            for i in range(9):
                t = i / 8.0; b = a + bend * t * t
                pts.append((x + math.cos(a) * 9 + math.cos(b) * L * t, y + math.sin(a) * 9 + math.sin(b) * L * t))
            self.pen(pts, 1.5, taper=(0.05, 0.8), wob=0.5, rng=rng, faded=False, pool=0)
        th = np.linspace(0.6, 2 * math.pi + 0.9, 20); rr = np.linspace(5.2, 4.4, 20)          # the knot, wound once and not closed
        self.pen(np.stack([x + rr * np.cos(th), y + rr * np.sin(th) * 0.92], 1), 1.3, taper=(0.2, 0.3), wob=0.2, rng=rng, faded=False, step=1.5)
        a0 = 0.0
        for run in (1.35, 0.9, 1.6, 1.1):                                                     # a ring in four unequal runs of the pen
            th = np.linspace(a0 + 0.2, a0 + run, 16) + turn; rr = 36 + rng.randn() * 0.6
            self.pen(np.stack([x + rr * np.cos(th), y + rr * np.sin(th) * 0.97], 1), 1.0, 'faint', 0.9, taper=(0.3, 0.4), wob=0.35, rng=rng, faded=False, step=2, pool=0)
            a0 += run + 0.22
        self.text('the cold', tip[0] + 2, tip[1] - 9, 11, 'faint', 0.3, rng=rng, hand='italic')

    def wreck(self, x, y, rng):
        """A hull on a reef: keel, a few ribs and the stump of a mast. Small enough to be missed."""
        a = 0.3 + rng.randn() * 0.15; ca, sa = math.cos(a), math.sin(a)
        R = lambda u, v: (x + 1.45 * (u * ca - v * sa), y + 1.45 * (u * sa + v * ca))
        keel = [(-12, 1.5), (-6, 4.6), (2, 4.4), (9, 1.5), (12.5, -2.5)]
        self.pen(chaikin(np.array([R(*q) for q in keel], np.float32), 2), 1.5, taper=(0.3, 0.3), wob=0.3, rng=rng, step=1.5)
        for u, v, h in ((-7, 4.1, 5), (-3.2, 4.8, 6.5), (0.8, 4.6, 6.8), (4.6, 3.4, 5.5), (8, 1.9, 3.6)):
            self.pen([R(u, v), R(u + 0.9, v - h * 0.55), R(u + 0.3 + rng.randn() * 0.4, v - h)], 0.95, taper=(0.05, 0.5), wob=0.15, rng=rng, step=1.3, pool=0)
        self.pen([R(-1, 4), R(-3.5, -6), R(-4.2, -11)], 1.2, taper=(0.05, 0.3), wob=0.2, rng=rng, step=1.5)
        self.pen([R(-4.2, -11), R(-0.5, -9.5)], 0.9, taper=(0, 0.6), wob=0.1, rng=rng, step=1.3, pool=0)
        for i in range(5):
            qx, qy = x + rng.randn() * 15, y + 6 + rng.rand() * 6; s = 2.2
            self.pen([(qx - s, qy - s * 0.6), (qx + s, qy + s * 0.6)], 0.9, a=0.8, wob=0.1, rng=rng, step=1.2, pool=0)
            self.pen([(qx - s * 0.5, qy + s), (qx + s * 0.6, qy - s)], 0.9, a=0.8, wob=0.1, rng=rng, step=1.2, pool=0)

    def wonders(self):
        """Three things to find on a second look: a shape in the water-lining, a wreck, and something
        the chart-maker began to draw at the edge of the fog and did not finish."""
        rng = seeded(self.seed, 'wonders')
        # the shape in the water: a row of humps drawn exactly as water lines are, where no island is
        for _ in range(4000):
            x, y = W * (0.12 + 0.62 * rng.rand()), H * (0.2 + 0.68 * rng.rand())
            box = (x - 44, y - 30, x + 150, y + 14)
            if not self.free(box) or self.fade_at(x, y) < 0.95 or self.busy((box[0] - 30, box[1] - 30, box[2] + 30, box[3] + 30)) > 0: continue
            if not (40 < min(math.hypot(x - s['c'][0], y - s['c'][1]) - s['r'] for s in self.islands) < 150): continue
            self.boxes.append((box[0], box[1] - 20, box[2], box[3] + 44)); r = 20 + rng.rand() * 4; cx = x      # and the water round it is left quiet
            for i in range(5):
                cy = y + math.sin(i * 1.05 + 0.4) * 3.5
                for k in range(3 if i < 2 else 2 if i < 4 else 1):
                    rr = r + k * 4.2; th = np.linspace(math.radians(196 + rng.randn() * 4), math.radians(344 + rng.randn() * 4), 14)
                    arc = np.stack([cx + rr * np.cos(th), cy + rr * np.sin(th) * 0.8], 1)
                    cut = rng.randint(4, 10)
                    self.pen(arc[:cut], 0.85, 'faint', 0.62, taper=(0.3, 0.3), wob=0.22, rng=rng, pool=0)
                    self.pen(arc[cut + 1:], 0.85, 'faint', 0.62, taper=(0.3, 0.3), wob=0.22, rng=rng, pool=0)
                if i == 0:                                           # the foremost hump carries a little further and dips
                    self.pen([(cx - r * 0.95, cy - 2), (cx - r * 1.35, cy - 4.5), (cx - r * 1.75, cy - 2.6), (cx - r * 1.9, cy + 0.5)], 0.85, 'faint', 0.62, taper=(0.2, 0.5), wob=0.2, rng=rng, pool=0)
                cx += r * 1.9; r *= 0.76
            self.log['beast'] = [int(x), int(y)]; break
        # a wreck on a reef
        for _ in range(4000):
            x, y = W * (0.1 + 0.7 * rng.rand()), H * (0.15 + 0.75 * rng.rand())
            h = samp(self.shore, x, y)
            if not (0.02 < h < 0.12) or samp(self.height, x, y) > 0 or self.fade_at(x, y) < 0.95 or not self.free((x - 20, y - 16, x + 20, y + 16)): continue
            self.boxes.append((x - 20, y - 16, x + 20, y + 16)); self.wreck(x, y, rng); self.log['wreck'] = [int(x), int(y)]; break
        # at the edge of the fog: a doorway taller than any mountain, begun and left
        s = 1.0 + 0.15 * rng.rand(); x, y = W * 0.945, H * 0.275
        for _ in range(200):                                     # it stands in open water, where nothing else was drawn
            qx, qy = W * (0.90 + 0.065 * rng.rand()), H * (0.17 + 0.3 * rng.rand()); box = (qx - 80, qy - 150, qx + 70, qy + 36)
            if self.free(box, 10) and self.busy(box) == 0 and samp(self.mist, qx, qy - 60) > 0.12: x, y = qx, qy; break
        lean = rng.randn() * 0.03
        frame = [(-34, 2), (-31, -30), (-29, -64), (-27, -96), (-22, -120), (-10, -134), (4, -137), (18, -128), (26, -108), (29, -70), (31, -34), (35, 3)]
        inner = [(-22, 0), (-20, -52), (-18, -96), (-12, -113), (2, -119), (14, -110), (18, -90)]
        for line, a, w in ((frame, 0.55, 1.5), (inner, 0.34, 1.0)):
            p = chaikin(np.array([(x + (u + v * lean) * s, y + v * s) for u, v in line], np.float32), 3); i = 0
            while i < len(p) - 3:                                # long soft runs of the pen, lifted where the fog was thick
                n = rng.randint(7, 22)
                self.pen(p[i:i + n + 1], w, 'faint', a * (0.7 + 0.5 * rng.rand()), taper=(0.35, 0.45), wob=0.9, rng=rng, faded=False, pool=0)
                i += n + rng.randint(2, 7)
        for i in range(9):                                                                  # the fog goes through it
            fx, fy = x + rng.randn() * 46, y - rng.rand() * 125 * s; Ln = 18 + rng.rand() * 40
            self.pen([(fx + Ln * k / 4, fy + math.sin(k * 1.3 + i) * 1.4) for k in range(5)], 0.95, 'faint', 0.4, taper=(0.5, 0.5), wob=0.6, rng=rng, faded=False, pool=0)
        self.boxes.append((x - 50, y - 140, x + 50, y + 10))
        self.text('a door ? gone by noon', x - 26, y + 22, 10, 'rust', 0.2, rot=-0.05, rng=rng, hand='italic', a=0.8, faded=False)

    def stroke_out(self, x0, y0, x1, y1, rng, ink='rust'):
        self.pen([(x0, y0), ((x0 + x1) / 2, (y0 + y1) / 2 + rng.randn() * 1.5), (x1, y1)], 1.5, ink, 0.9, taper=(0.1, 0.4), wob=0.8, rng=rng, faded=False)

    def features(self):
        rng = seeded(self.seed, 'features'); nm = names.Namer(seeded(self.seed, 'names'))
        self.nm = nm
        for g in (self.places or {}).get('places', []): nm.used.add(g['name'].lower())
        closed = [s for s in self.islands if s['closed'] and self.fade_at(*s['c']) > 0.6 and math.hypot(s['c'][0] - self.home[0], s['c'][1] - self.home[1]) > self.home_r * 1.1]      # nothing is invented on the home island
        byreg = lambda k: [s for s in closed if self.region_at(*s['c'])['kind'] == k]
        used = []

        def spot(isl, hmin=0.05, hmax=0.3):
            for _ in range(80):
                x, y = isl['c'] + rng.randn(2) * isl['r'] * 0.35
                if hmin < samp(self.height, x, y) < hmax and all(math.hypot(x - u[0], y - u[1]) > 30 for u in used): used.append((x, y)); return x, y
            return None

        marks = []
        sunk = lambda x, y: {'c': np.array([x, y], np.float32), 'p': np.array([(x + 95 * math.cos(t), y + 46 * math.sin(t)) for t in np.linspace(0, 6.283, 24)], np.float32)}
        # the dragon's perch: a lone crag in the cinder arc
        d = self.perch_isle
        self.perch(d['c'][0] - 3, d['c'][1] + 10, rng); used.append(tuple(d['c']))
        self.log['perch'] = [int(d['c'][0]), int(d['c'][1])]
        g = self.given('perch')
        n = (g[0]['name'], g[0].get('meaning') or 'where the old one sits') if g else (nm.pick(['zar', 'ker', 'ag'], ['ath', 'dra', 'akhe', 'ipe'])[0], 'where the old one sits')
        marks.append((d, n, None)); self.rec('perch', n, *d['c'])
        d['named'] = True
        # ruins and standing stones, a few, on islands big enough to have had builders
        mid = [s for s in closed if 1500 < s['area'] < 40000 and not s.get('named')]
        rng.shuffle(mid)
        for kind, auto, draw in (('ruin', mid[:5], lambda x, y: self.ruin(x, y, rng, 1.5)), ('stones', mid[5:10], lambda x, y: self.stones(x, y, rng))):
            todo = [(self.nearest(g, 24), g) for g in self.given(kind)] if self.places else [(isl, None) for isl in auto]
            for isl, g in todo:
                if isl is None: continue
                p = (g['x'] * W, g['y'] * H) if g and 0.04 < samp(self.height, g['x'] * W, g['y'] * H) < 0.3 else spot(isl, 0.04)
                if not p: continue
                draw(p[0], p[1])
                n = (g['name'], g.get('meaning')) if g else nm.island()
                marks.append((isl, n, None)); isl['named'] = True; self.rec(kind, n, *p)
        # a drowned place in open water
        g = self.given('drowned')
        for _ in range(3000 if not self.places else len(g)):
            x, y = W * (0.15 + 0.65 * rng.rand()), H * (0.2 + 0.65 * rng.rand())
            if g:
                x, y = g[_]['x'] * W, g[_]['y'] * H; self.drowned(x, y, rng); n = (g[_]['name'], g[_].get('meaning'))
                marks.append((sunk(x, y), n, None)); self.rec('drowned', n, x, y); continue
            if all(samp(self.shore, x + dx, y + dy) < 0.001 for dx in (-75, 0, 75) for dy in (-32, 0, 32)) and self.fade_at(x, y) > 0.9:
                self.drowned(x, y, rng)
                n = nm.pick(['oul'], ['ombe', 'onde', 'emn', 'ene', 'oura']); marks.append((sunk(x, y), n, None)); self.rec('drowned', n, x, y); break
        self.marks = marks

    def water(self, s, x, y, rng, sub=None, size=18.5, tight=False):
        """Name a water: large spaced capitals laid across open sea on a slow curve."""
        cands = [(x + dx, y + dy, math.hypot(dx, dy * 1.6) * 0.0022, 1 if rng.rand() < 0.5 else -1)
                 for dy in sorted(range(-231, 232, 21), key=abs) for dx in sorted(range(-374, 375, 34), key=abs)]
        return self.label(s, cands, size, 'caps', sub, 'sepia', track=(1.6 if tight else 3.6) + 2.6 * rng.rand(), rng=rng, force=True, a=0.85, curve=0.09 + 0.12 * rng.rand(), w=size * 0.14, shy=90)

    def note(self, s, x, y, rng, size=10.5, ink='rust', force=False, sub=None):
        """A small note in the italic hand, set near (x, y) where the water is clear."""
        cands = [(x + dx, y + dy, math.hypot(dx, dy) * 0.002, 0) for dy in (0, 15, -15, 30, -30, 48, -48) for dx in (0, 45, -45, 95, -95)]
        return self.label(s, cands, size, 'italic', sub, ink, track=0.2, rng=rng, force=force, a=0.9)

    def name_isle(self, isl, name, sub, rng, force=False):
        """Set a place name in the small italic hand beside its island; on the larger ones it follows the coast in a gentle curve."""
        big = isl.get('area', 0); size = 17 if big > 9000 else 14.5 if big > 2500 else 13
        rot = curve = 0.0
        if big > 3500:
            q = isl['p'] - isl['c']; ev, evec = np.linalg.eigh(np.cov(q.T)); curve = 0.2 + 0.2 * rng.rand()
            if math.sqrt(ev[1] / (ev[0] + 1e-6)) > 1.7:
                a = (math.atan2(evec[1, 1], evec[0, 1]) + math.pi / 2) % math.pi - math.pi / 2; rot = float(np.clip(a, -0.28, 0.28))
        return self.label(name, lambda tw, th: self.around(isl, tw, th), size, 'italic', sub, rng=rng, force=force, rot=rot, curve=curve)

    def lettering(self):
        """Three hands: spaced capitals for the sea and its waters, a small italic for places, a smaller one for notes."""
        rng = seeded(self.seed, 'lettering'); nm = self.nm
        tx, ty = W * 0.37, H * 0.098
        sea = nm.pick(sorted(names.DESC), names.SEA)
        if self.places and self.places.get('sea'): sea = (self.places['sea']['name'], self.places['sea'].get('meaning') or '')
        self.sea = sea
        self.text('THE SEA OF ' + sea[0], tx, ty, 33, track=2.8, curve=0.05, rng=rng, w=5.2)
        self.text(('which is to say ' + sea[1] + ', ' if sea[1] else '') + 'and all its isles as far as any have gone', tx, ty + 31, 14.5, 'faint', 0.3, curve=0.04, rng=rng, hand='italic')
        self.pen([(tx - 250 + i * 36, ty + 47 + math.sin(i * 1.1) * 2.2) for i in range(15)], 1.2, 'faint', 0.9, taper=(0.45, 0.45), wob=1.0, rng=rng, pool=0)
        self.boxes.append((tx - 400, ty - 46, tx + 400, ty + 56))
        wx, wy = self.wind_at
        self.boxes.append((wx - 80, wy - 160, wx + 80, wy + 92))
        self.boxes.append((self.home[0] - self.home_r, self.home[1] - self.home_r, self.home[0] + self.home_r, self.home[1] + self.home_r)); hb = self.harbour; self.boxes.append((hb[0] - 14, hb[1] - 14, hb[0] + 14, hb[1] + 14)); home_box = len(self.boxes) - 2
        self.boxes.append((W * 0.862 - 150, H * 0.44 - 20, W, H * 0.44 + 30))
        self.boxes.append((W * 0.045 - 10, H * 0.955 - 14, W * 0.045 + 215, H * 0.955 + 26))
        # landmarks first, then the story's isles: every name on clear water
        pc = self.perch_isle['c']; self.boxes.append((pc[0] - 24, pc[1] - 70, pc[0] + 28, pc[1] + 8))
        for isl, n, sub in self.marks:
            self.name_isle(isl, n[0], sub or n[1], rng, True)
            if 'area' not in isl: q = isl['p']; self.boxes.append((q[:, 0].min(), q[:, 1].min(), q[:, 0].max(), q[:, 1].max()))      # a drowned place keeps its water
        for g in self.given('isle'):
            isl = self.nearest(g, 24)
            if isl is None: continue
            n = (g['name'], g.get('meaning')); isl['named'] = True; self.rec('isle', n, *isl['c'])
            self.name_isle(isl, n[0], n[1], rng, True)
        # the waters
        for g in self.given('region'):
            n = (g['name'], g.get('meaning')); small = g.get('size') == 'small'
            self.water(n[0], g['x'] * W, g['y'] * H, rng, n[1], 14.5 if small else 21 if g.get('size') == 'large' else 18.5, small); self.rec('region', n, g['x'] * W, g['y'] * H)
        seen = set()
        for r in (self.regions if not self.places else []):
            if r['kind'] in seen or r['kind'] in ('edge',): continue
            seen.add(r['kind'])
            n = nm.region(r['kind']); x, y = r['mid']
            if r['kind'] == 'home': y += 110
            if r['kind'] == 'mainland': x, y = W * 0.10, H * 0.27
            self.rec('region', n, x, y); self.water(n[0], x, y, rng, n[1], 22)
        if not self.places:
            sth = nm.pick(['ith', 'oly', 'khal', 'myr'], ['kor', 'akhe', 'emn'])
            self.water(sth[0], W * 0.66, H * 0.885, rng, sth[1] + ', a coast without end', 20)
        # the rest of the islands, largest first, as far as there is room
        k = 0
        for isl in self.islands:
            if not isl['closed'] or isl.get('named') or isl['area'] < 420 or self.fade_at(*isl['c']) < 0.75: continue
            if k >= 30 or (self.places and self.places.get('name_the_rest') is False): break
            n = nm.island()
            if self.name_isle(isl, n[0], n[1] if (isl['area'] > 2500 and k % 2 == 0) else None, rng):
                k += 1; isl['named'] = True; self.rec('isle', n, *isl['c'])
        self.log['names'] = k
        self.boxes[home_box] = (0, 0, 0, 0)      # names kept off the home island; its water lines are still drawn

    def navigator(self):
        """A later hand, in rust ink: corrections, doubts and the places he turned back."""
        rng = seeded(self.seed, 'navigator'); nm = self.nm
        closed = [s for s in self.islands if s['closed'] and self.fade_at(*s['c']) > 0.8 and math.hypot(s['c'][0] - self.home[0], s['c'][1] - self.home[1]) > self.home_r * 1.3]
        # an island that was not there: crossed through
        small = [s for s in closed if 120 < s['area'] < 700 and not s.get('named') and self.region_at(*s['c'])['kind'] in ('shoals', 'woods', 'high')]
        if small:
            s = small[rng.randint(len(small))]; x, y = s['c']; r = s['r'] + 5
            self.stroke_out(x - r, y - r * 0.7, x + r, y + r * 0.7, rng); self.stroke_out(x - r, y + r * 0.6, x + r, y - r * 0.8, rng)
            self.label('not here', lambda tw, th: self.around(s, tw, th), 11.5, 'italic', 'sought three days', 'rust', rng=rng, force=True)
        # a shore drawn again where the first hand had it wrong
        mids = [s for s in closed if 3000 < s['area'] < 16000]
        if mids:
            s = mids[rng.randint(len(mids))]; p = s['p']; i0 = rng.randint(0, max(1, len(p) - 80)); seg = p[i0:i0 + 70:3]
            out = seg - s['c']; out = out / (np.hypot(out[:, 0], out[:, 1])[:, None] + 1e-6)
            off = 6 + 7 * np.sin(np.linspace(0, math.pi, len(seg))) ** 1.5
            g = seg + out * off[:, None]
            for run in self.outside(g):
                for k in range(0, len(run) - 2, 3): self.pen(run[k:k + 3], 1.25, 'rust', 0.85, taper=(0.2, 0.4), wob=0.5, rng=rng, faded=False, pool=0)
            m = g[len(g) // 2] + out[len(g) // 2] * 18
            self.note('the shore lies so', m[0], m[1], rng)
        # a name struck out and written again
        for _ in range(300):
            x, y = W * (0.15 + 0.6 * rng.rand()), H * (0.2 + 0.6 * rng.rand())
            old = 'Xxxxxxx'; tw = 90
            box = (x - tw / 2 - 30, y - 22, x + tw / 2 + 44, y + 40)
            if not self.free(box) or self.busy(box) > 0 or self.fade_at(x, y) < 0.9: continue
            old = nm.island()[0]; new = nm.island(); tw = self.text_width(old, 14, 0.3, 'italic')
            self.boxes.append(box)
            self.text(old, x, y, 14, 'sepia', 0.3, rng=rng, a=0.75, hand='italic')
            self.stroke_out(x - tw / 2 - 4, y - 4, x + tw / 2 + 5, y - 6, rng)
            self.text(new[0], x + 14, y + 18, 12.5, 'rust', 0.3, rot=-0.04, rng=rng, hand='italic')
            self.text('they call it ' + new[1], x + 14, y + 31, 9.5, 'rust', 0.2, rot=-0.04, rng=rng, a=0.9, hand='italic')
            break
        # notes in open water
        notes = ['no bottom found', 'mist here in every season', 'seen once at dawn, not found again', 'the water runs uphill here',
                 'a bell heard, no land', 'good water, no one living', 'lights at night']
        rng.shuffle(notes); put = 0
        for _ in range(900):
            if put >= 4: break
            x, y = W * (0.06 + 0.8 * rng.rand()), H * (0.14 + 0.76 * rng.rand())
            s = notes[put]
            if s.startswith('mist'): x, y = self.mist_at[0] + rng.randn() * 60, self.mist_at[1] + 120 + rng.randn() * 20
            elif self.fade_at(x, y) < 0.9: continue
            if self.busy((x - 70, y - 22, x + 70, y + 22)) > 0: continue
            put += bool(self.note(s, x, y, rng, 10.5))
        # the edge: where the chart stops
        ex, ey = W * 0.862, H * 0.44
        self.text('here I turned back', ex, ey, 14, 'rust', 0.3, rot=-0.06, rng=rng, hand='italic')
        self.text('none who went on have told of it', ex + 6, ey + 19, 10.5, 'rust', 0.2, rot=-0.06, rng=rng, hand='italic')
        # a track sailed, in short dashes, out from the home waters and back short of the edge
        a = np.array(self.home) + np.array([self.home_r * 1.5, -8])
        way = [a, a + (150, -30), a + (300, -150), (W * 0.45, H * 0.56), (W * 0.56, H * 0.47), (W * 0.66, H * 0.52), (W * 0.76, H * 0.45), (ex - 135, ey - 4)]
        way = chaikin(np.array(way, np.float32), 3)
        d = np.hypot(*(way[1:] - way[:-1]).T); s = np.concatenate([[0], np.cumsum(d)]); u = 0
        while u < s[-1] - 10:
            p0 = (np.interp(u, s, way[:, 0]), np.interp(u, s, way[:, 1])); p1 = (np.interp(u + 7, s, way[:, 0]), np.interp(u + 7, s, way[:, 1]))
            if samp(self.shore, *p0) < 0.2 and samp(self.shore, *p1) < 0.2 and len(self.outside([p0, p1], 3)) == 1:
                self.pen([p0, p1], 1.15, 'rust', 0.75, taper=(0.1, 0.4), wob=0.3, rng=rng, faded=False, step=2, pool=0)
            u += 13 + rng.rand() * 3
        # soundings: small tally strokes in the shoals
        sh = self.regions[4]
        for _ in range(60):
            x, y = sh['x'] + rng.randn() * 190, sh['y'] + rng.randn() * 80
            if samp(self.shore, x, y) < 0.004 and rng.rand() < 0.3 and self.free((x - 4, y - 8, x + 14, y + 3), 0):
                for i in range(rng.randint(1, 5)): self.pen([(x + i * 2.6, y), (x + i * 2.6 + 0.8, y - 5.5)], 0.9, 'rust', 0.7, taper=(0, 0.5), wob=0.1, rng=rng, step=1.5, pool=0)

    def home_ring(self):
        rng = seeded(self.seed, 'ring')
        x, y = self.harbour; r = 10.5      # the ring is drawn round the harbour: the doorstep, not the whole island
        th = np.linspace(-2.2, -2.2 + 2 * math.pi * 1.04, 60); rr = r * (1 + 0.035 * np.sin(th * 2 + 1) + 0.02 * np.cos(th * 3))
        rr = rr + np.linspace(0, 2.2, 60)                         # drawn once, the end overshooting the start
        self.pen(np.stack([x + rr * np.cos(th), y + rr * np.sin(th) * 0.96], 1), 1.5, 'sepia', 0.95, taper=(0.06, 0.2), wob=0.4, rng=rng, faded=False)

    def scale_bar(self):
        rng = seeded(self.seed, 'scale')
        x, y = W * 0.045, H * 0.955
        self.pen([(x, y), (x + 100, y - 1), (x + 205, y + 0.5)], 1.4, taper=(0.05, 0.1), wob=0.5, rng=rng, faded=False)
        for i, dx in enumerate((0, 49, 103, 152, 205)):
            self.pen([(x + dx, y + 1), (x + dx + rng.randn() * 0.6, y - (8 if i % 2 == 0 else 5))], 1.2, taper=(0, 0.3), wob=0.1, rng=rng, faded=False, step=1.5)
        self.text('one day under a fair wind', x + 102, y + 21, 12, 'faint', 0.2, rng=rng, hand='italic', faded=False)

    def generate(self):
        self.rng = seeded(self.seed, 'misc')
        self.build_field(); self.coasts(); self.cliffs(); self.uplands(); self.home_land(); self.features()
        self.land or self.home_ring(); self.wind_mark(self.wind_at[0], self.wind_at[1], seeded(self.seed, 'wind'))
        self.lettering()                       # names take the clear water first; everything after goes round them
        self.wonders(); self.navigator(); self.waterlines(); self.sea_marks(); self.scale_bar()
        self.log['strokes'] = len(self.items)

    # ---------- paper and output ----------
    def paper(self, home=True):
        """Vellum with a sea wash, mottling, stains and folds, as an RGB float image. Without `home`, the home
        island's own washes are left out: the zoom lays them itself, from the living island's colours."""
        rng = seeded(self.seed, 'paper')
        base = np.ones((H, W, 3), np.float32) * np.array(VELLUM, np.float32) / 255.0
        up = lambda a: np.asarray(Image.fromarray(a.astype(np.float32)).resize((W, H), Image.BICUBIC))
        mott = fbm(rng, (H // 4, W // 4), 60, 5, 0.55); fine = fbm(rng, (H // 2, W // 2), 3, 2, 0.6)
        tone = 1 + 0.10 * (up(mott) - 0.5) + 0.035 * (up(fine) - 0.5)
        fib = rng.rand(H // 2, W // 6).astype(np.float32)        # long faint fibres
        tone += 0.02 * (up(fib) - 0.5)
        yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
        ed = np.minimum(np.minimum(xx, W - xx), np.minimum(yy, H - yy)) / 150.0
        edn = up(fbm(rng, (H // 8, W // 8), 30, 3))
        tone *= 1 - 0.20 * np.clip(1 - ed - 0.4 * (edn - 0.5), 0, 1) ** 1.6      # handled, browned edges
        base *= tone[:, :, None]
        # washes: faded sea-blue pooled along the coasts, a breath of ochre on the land
        land = (self.height > 0).astype(np.float32)
        if not home: land *= blur(self.home_mask, 2.0) < 0.004
        near = blur(land, 13)
        far = blur(land, 48)
        brush = fbm(rng, land.shape, 40, 4, 0.6)
        seaw = np.clip(near * 2.6 + far * 1.5, 0, 1) * (1 - land) * (0.45 + 0.9 * brush) * self.fade
        seaw = up(blur(seaw, 1.2))
        landw = up(blur(land * (0.5 + 0.7 * brush) * self.fade, 1.5))
        blue = np.array([0.62, 0.76, 0.78], np.float32); ochre = np.array([0.97, 0.90, 0.74], np.float32)
        seaw = np.roll(seaw, (3, -4), (0, 1)); landw = np.roll(landw, (-2, 3), (0, 1))      # the wash never sits quite on the line
        base *= 1 - np.clip(seaw, 0, 1)[:, :, None] * 0.30 * (1 - blue)
        base *= 1 - np.clip(landw, 0, 1)[:, :, None] * 0.45 * (1 - np.array([0.96, 0.91, 0.82], np.float32))
        # water stains: tide-marked rings
        for _ in range(4):
            cx, cy, r = rng.rand() * W, rng.rand() * H, 50 + rng.rand() * 150
            x0, x1, y0, y1 = int(max(0, cx - r * 1.6)), int(min(W, cx + r * 1.6)), int(max(0, cy - r * 1.6)), int(min(H, cy + r * 1.6))
            if x1 - x0 < 8 or y1 - y0 < 8: continue
            sx, sy = xx[y0:y1, x0:x1] - cx, yy[y0:y1, x0:x1] - cy
            wob = up(fbm(rng, (H // 8, W // 8), 9, 4, 0.6))[y0:y1, x0:x1]
            d = np.hypot(sx * (0.8 + 0.5 * rng.rand()), sy * 1.2) / (r * (0.35 + 1.3 * wob))
            ring = np.exp(-((d - 1) / 0.03) ** 2) * 0.07 * np.clip(wob * 2.4 - 0.5, 0, 1) + np.clip(1 - d, 0, 1) ** 0.3 * 0.03
            base[y0:y1, x0:x1] *= (1 - ring[:, :, None] * np.array([0.7, 0.9, 1.25], np.float32))
        for _ in range(60):                                       # foxing
            cx, cy, r = rng.rand() * W, rng.rand() * H, 1.5 + rng.rand() ** 3 * 7
            x0, x1, y0, y1 = int(max(0, cx - r * 3)), int(min(W, cx + r * 3)), int(max(0, cy - r * 3)), int(min(H, cy + r * 3))
            if x1 <= x0 or y1 <= y0: continue
            d = np.hypot(xx[y0:y1, x0:x1] - cx, yy[y0:y1, x0:x1] - cy) / r
            base[y0:y1, x0:x1] *= 1 - (np.exp(-d * d) * 0.09)[:, :, None] * np.array([0.6, 1.0, 1.5], np.float32)
        for fx in (W / 3.0 + rng.randn() * 8, 2 * W / 3.0 + rng.randn() * 8):    # folds
            d = (xx - fx - 5 * np.sin(yy / 190.0) - 3 * np.sin(yy / 37.0 + fx))
            base *= (1 - 0.035 * np.exp(-(d / 2.6) ** 2) + 0.02 * np.exp(-((d - 5) / 4.5) ** 2))[:, :, None]
        d = (yy - H / 2.0 - 4 * np.sin(xx / 240.0))
        base *= (1 - 0.03 * np.exp(-(d / 2.6) ** 2) + 0.02 * np.exp(-((d - 5) / 4.5) ** 2))[:, :, None]
        return np.clip(base, 0, 1)

    def png(self, path, scale=1.0):
        paper = self.paper()
        layers = {k: Image.new('L', (W * SS, H * SS), 0) for k in INK}
        draws = {k: ImageDraw.Draw(v) for k, v in layers.items()}
        for _, poly, ink, a in self.items:
            pts = [(float(x) * SS, float(y) * SS) for x, y in poly]
            if ink == 'paper':
                for d in draws.values(): d.polygon(pts, fill=0)
            else: draws[ink].polygon(pts, fill=int(255 * a))
        rng = seeded(self.seed, 'inkwear')
        wear = np.asarray(Image.fromarray(fbm(rng, (H // 2, W // 2), 22, 4, 0.6)).resize((W, H), Image.BICUBIC))
        grain = blur(rng.rand(H // 1, W // 1).astype(np.float32), 0.7)
        out = paper
        for k, im in layers.items():
            m = np.asarray(im.resize((W, H), Image.LANCZOS), np.float32) / 255.0
            m = blur(m, 0.45)      # ink sinks into the skin a little
            m = np.clip(m * (0.62 + 0.5 * wear) * (0.86 + 0.28 * grain), 0, 1) * 0.93      # worn and unevenly loaded
            c = np.array(INK[k], np.float32) / 255.0
            out = out * (1 - m[:, :, None] * (1 - c))
        im = Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8))
        if scale != 1.0: im = im.resize((int(W * scale), int(H * scale)), Image.LANCZOS)
        im.save(path, optimize=True)
        return im

    def svg(self, path):
        pim = Image.fromarray((self.paper() * 255).astype(np.uint8)).resize((W // 2, H // 2), Image.LANCZOS)
        buf = io.BytesIO(); pim.convert('P', palette=Image.ADAPTIVE, colors=128).save(buf, 'PNG', optimize=True)
        o = ['<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" viewBox="0 0 %d %d" width="%d" height="%d">' % (W, H, W, H),
             '<image width="%d" height="%d" xlink:href="data:image/png;base64,%s"/>' % (W, H, base64.b64encode(buf.getvalue()).decode())]
        col = lambda k: '#%02x%02x%02x' % (VELLUM if k == 'paper' else INK[k])
        cur = None
        for _, poly, ink, a in self.items:
            key = (ink, round(a, 1))
            if key != cur:
                if cur: o.append('</g>')
                o.append('<g fill="%s" fill-opacity="%.1f">' % (col(ink), 0.9 if ink == 'paper' else key[1] * 0.9)); cur = key
            o.append('<path d="M' + 'L'.join('%.1f %.1f' % (x, y) for x, y in poly) + 'Z"/>')
        o.append('</g></svg>')
        open(path, 'w').write('\n'.join(o))


def main():
    ap = argparse.ArgumentParser(description=__doc__.split('\n')[0])
    ap.add_argument('sample', help='a world folder (world.json and chunks/), for the home island outline')
    ap.add_argument('--seed', default='old-town'); ap.add_argument('--out', default='chart')
    ap.add_argument('--scale', type=float, default=1.0, help='PNG scale; the SVG is always full size')
    ap.add_argument('--no-svg', action='store_true')
    ap.add_argument('--places', default=None, help='a places.json: destinations to draw as given (see docs/CHART.md)')
    ap.add_argument('--home-outline', default=None, help='a JSON polyline for the home island shore, in place of the one drawn from the sample')
    ap.add_argument('--home-land', default=None, help='a folder written by `Tekton.Cli zoom`: draw the home island from its true shore and relief')
    ap.add_argument('--write-home-outline', default=None, help='write the home outline this run used, in the form --home-outline reads')
    ap.add_argument('--write-places', default=None, help='write the places this run drew to a places.json you can edit')
    a = ap.parse_args()
    c = Chart(a.seed, a.sample, json.load(open(a.places)) if a.places else None, a.home_outline, a.home_land); c.generate()
    if a.write_home_outline:
        json.dump({'note': 'Home island shore for the chart. Each polygon is a closed list of [x, y]: x east, y south, any unit. The first is the island, the rest its skerries.',
                   'polygons': [[[round(float(x), 4), round(float(y), 4)] for x, y in q] for q in c.home_polys]}, open(a.write_home_outline, 'w'))
    if a.write_places:
        doc = {'about': 'Destinations on the great chart. x and y are fractions of the sheet, from the top left. kind is one of: isle, region, ruin, '
               'stones, perch, drowned. Move, rename or swap entries freely; isles and landmarks snap to the nearest fitting island. '
               'Set name_the_rest to false to leave every other island unnamed.',
               'sea': {'name': c.sea[0], 'meaning': c.sea[1]}, 'name_the_rest': True, 'places': c.placed}
        open(a.write_places, 'w').write(json.dumps(doc, indent=1).replace('{\n   ', '{').replace(',\n   ', ', ').replace('\n  }', '}') + '\n')
    os.makedirs(os.path.dirname(os.path.abspath(a.out)), exist_ok=True)
    c.png(a.out + '.png', a.scale)
    if not a.no_svg: c.svg(a.out + '.svg')
    print(json.dumps(c.log))


if __name__ == '__main__':
    main()
