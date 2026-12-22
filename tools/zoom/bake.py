#!/usr/bin/env python3
"""Packs the island and its chart for the zoom prototype. Needs numpy and Pillow.

    dotnet run -c Release --project core/Tekton.Cli -- zoom samples/old-town --out tools/zoom/bake
    python3 tools/zoom/bake.py samples/old-town --places tools/chart/places.json

Reads tools/zoom/bake, writes tools/zoom/data/*.js (so index.html opens from disk) and data/home.json, the
chart's own shore in sheet px, which ZoomTests holds against the generator's shore.
"""
import argparse, base64, gzip, io, json, math, os, sys
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(HERE, '..', 'chart'))
import chart, homeland

INKS = {'sepia': (0, 1.0), 'faint': (0, 0.68), 'rust': (1, 1.0), 'blue': (2, 1.0), 'paper': (3, 1.0)}


def pack(**a):
    """Named arrays, each as differences from the entry before, split into byte planes: gzip likes it."""
    head = []; body = b''
    for k, v in a.items():
        v = np.asarray(v); d = np.diff(v.astype(np.int64), prepend=0).astype({1: np.uint8, 2: np.uint16}[v.dtype.itemsize])
        b = d.tobytes() if v.dtype.itemsize == 1 else (d & 255).astype(np.uint8).tobytes() + (d >> 8).astype(np.uint8).tobytes()
        head.append([k, v.dtype.name, len(v)]); body += b
    return {'arrays': head, 'gz': base64.b64encode(gzip.compress(body, 9, mtime=0)).decode()}


def ears(p):
    """Triangles of a simple polygon."""
    p = [tuple(q) for q in p]; n = len(p); a = sum(p[i][0] * p[(i + 1) % n][1] - p[(i + 1) % n][0] * p[i][1] for i in range(n))
    if a < 0: p = p[::-1]
    cr = lambda o, u, v: (u[0] - o[0]) * (v[1] - o[1]) - (u[1] - o[1]) * (v[0] - o[0]); out = []
    while len(p) > 3:
        for i in range(len(p)):
            u, v, w = p[i - 1], p[i], p[(i + 1) % len(p)]
            if cr(u, v, w) <= 0: continue
            if any(q not in (u, v, w) and cr(u, v, q) >= 0 and cr(v, w, q) >= 0 and cr(w, u, q) >= 0 for q in p): continue
            out.append((u, v, w)); p.pop(i); break
        else: p.pop(0)
    return out + [tuple(p)] if len(p) == 3 else out


class Ribbons:
    """Every mark is a ribbon: a line of stations, each a middle and half a width to either side."""
    def __init__(self): self.rows = []
    def add(self, mid, half, ink, a, birth, lod=0.0, h=0.0, gy=0.0):
        n = len(mid); f = lambda v: np.broadcast_to(np.asarray(v, float), (n,)); ch, k = INKS[ink]
        self.rows.append(np.column_stack([mid, half, f(h), f(gy), f(birth), f(lod), f(ch * 64 + round(min(1, a * k) * 63)), np.r_[1, np.zeros(n - 1)]]))
    def pack(self, span):
        r = np.vstack(self.rows); i16 = lambda v, k: np.clip(np.round(v * k), -32767, 32767).astype(np.int16); i8 = lambda v, k: np.clip(np.round(v * k), -127, 127).astype(np.int8); u8 = lambda v, k: np.clip(np.round(v * k), 0, 255).astype(np.uint8)
        k = 32767 / span; d = pack(x=i16(r[:, 0], k), y=i16(r[:, 1], k), dx=i8(r[:, 2], 24), dy=i8(r[:, 3], 24), h=i16(r[:, 4], 10), gy=i8(r[:, 5], 60), birth=u8(r[:, 6], 255), lod=i8(r[:, 7], 20), ink=u8(r[:, 8], 1), start=u8(r[:, 9], 1))
        d['span'] = span; d['stations'] = len(r); d['strokes'] = len(self.rows); return d


def main():
    ap = argparse.ArgumentParser(); ap.add_argument('sample'); ap.add_argument('--seed', default='old-town'); ap.add_argument('--places', default=None); ap.add_argument('--bake', default=os.path.join(HERE, 'bake'), help='what `Tekton.Cli zoom` wrote'); ap.add_argument('--out', default=os.path.join(HERE, 'data'))
    a = ap.parse_args(); src, out = a.bake, a.out; os.makedirs(out, exist_ok=True)
    c = chart.Chart(a.seed, a.sample, json.load(open(a.places)) if a.places else None, land=src); c.generate(); L = c.land; hx, hy = c.home; k = c.home_r / L.r
    px = lambda p: np.stack([hx + (p[:, 0] - L.mid[0]) * k, hy - (p[:, 1] - L.mid[1]) * k], 1)
    home, sheet = Ribbons(), Ribbons()
    for s in L.strokes:      # in sheet px from the island's middle, y down; heights stay in metres
        home.add((px(s['p']) - (hx, hy)), s['n'] * (1, -1) * s['hw'][:, None], s['ink'], s['a'], s['birth'], s['lod'], s['h'], s['gy'])
    for kind, poly, ink, al in c.items:
        if kind == 'home': continue
        poly = np.asarray(poly, float); d = math.hypot(*(poly.mean(0) - (hx, hy))); b = lambda q: np.clip(np.log(np.maximum(np.hypot(q[:, 0] - hx, q[:, 1] - hy), 100) / 100) / math.log(27), 0, 1)
        if ink == 'paper':
            for t in ears(poly):
                t = np.array(t); m = np.array([t[0], (t[1] + t[2]) / 2]); sheet.add(m, [(0, 0), (t[1] - t[2]) / 2], ink, 1, b(m).max())
        elif kind == 'pen': n = len(poly) // 2; A, B = poly[:n], poly[n:][::-1]; sheet.add((A + B) / 2, (A - B) / 2, ink, al, b((A + B) / 2))
        else: A, B = poly[[0, 1, 2, 3]], poly[[0, 5, 4, 3]]; sheet.add((A + B) / 2, (A - B) / 2, ink, al, b((A + B) / 2))
    meta = L.meta; meta['chart'] = {'w': chart.W, 'h': chart.H, 'home': [round(hx, 3), round(hy, 3)], 'homeR': c.home_r, 'mid': [round(float(v), 2) for v in L.mid], 'r': round(L.r, 2), 'shear': homeland.SHEAR, 'lift': homeland.LIFT, 'summit': [round(float(v)) for v in L.summit]}
    land = {}
    for n in meta['grids']: land[n] = base64.b64encode(open(os.path.join(src, n + '.land.gz'), 'rb').read()).decode()
    open(os.path.join(out, 'land.js'), 'w').write('window.TEKTON_LAND=' + json.dumps({'meta': meta, 'land': land}, separators=(',', ':')) + ';\n')
    im = Image.fromarray((c.paper(home=False) * 255 + 0.5).astype(np.uint8)); buf = io.BytesIO(); im.save(buf, 'JPEG', quality=84, subsampling=0)
    H, S = home.pack(100.0 * 1.6), sheet.pack(2600.0)
    open(os.path.join(out, 'chart.js'), 'w').write('window.TEKTON_CHART=' + json.dumps({'home': H, 'sheet': S, 'paper': 'data:image/jpeg;base64,' + base64.b64encode(buf.getvalue()).decode()}, separators=(',', ':')) + ';\n')
    shore = homeland.smooth(L.main[:-1], 0.7, True)      # what the pen follows, before the hand wanders
    json.dump({'note': 'The home island on the chart: its shore in sheet px, as the pen follows it. ZoomTests holds it against Landscape.ShoreOutline.', **{q: meta['chart'][q] for q in meta['chart']}, 'follow': meta['follow'], 'skerries': [[[round(float(x), 3), round(float(y), 3)] for x, y in px(q)] for q in L.skerries], 'shore': [[round(float(x), 3), round(float(y), 3)] for x, y in px(shore)]}, open(os.path.join(out, 'home.json'), 'w'), separators=(',', ':'))
    print({'home': (H['strokes'], H['stations']), 'sheet': (S['strokes'], S['stations'])}, {f: os.path.getsize(os.path.join(out, f)) // 1024 for f in os.listdir(out)})


main()
