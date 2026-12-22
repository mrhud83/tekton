#!/usr/bin/env python3
"""Packs the sky view's own data for the zoom prototype. Needs numpy and Pillow.

    dotnet run -c Release --project core/Tekton.Cli -- air samples/old-town --out tools/zoom/bake
    python3 tools/zoom/bake_air.py [--scans <asset cache>/polyhaven]

Reads tools/zoom/bake/air.json and air.bin (the generator's far houses, yards and holdings) and writes
data/air.js; with --scans it also writes data/surf.js, the surface scans the roofs and the ground are made of
(Poly Haven, CC0; listed in ASSETS.md). Colour only: no light is kept in any of them.
"""
import argparse, base64, gzip, io, json, os
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
# layer, scan, the part of it used (left, top, right, bottom as shares), and what it is for
SCANS = [('thatch', 'thatch_roof_angled', (0, 0, 1, 1)), ('straw', 'reed_roof_03', (0, 0.30, 1, 1)), ('lichen', 'riet_01', (0, 0, 1, 1)), ('planks', 'weathered_planks', (0, 0, 1, 1)),
         ('sward', 'leafy_grass', (0, 0, 1, 1)), ('lush', 'sparse_grass', (0, 0, 1, 1)), ('trodden', 'grass_path_2', (0, 0, 1, 1)), ('mud', 'brown_mud_03', (0, 0, 1, 1)), ('stone', 'rustic_stone_wall', (0, 0, 1, 1))]


def planes(v):
    """Differences from the entry before, split into byte planes: gzip likes it (the same packing as bake.py)."""
    v = np.asarray(v); w = v.dtype.itemsize; d = np.diff(v.astype(np.int64), prepend=0)
    return b''.join(((d >> (8 * k)) & 255).astype(np.uint8).tobytes() for k in range(w))


def air(src, out):
    m = json.load(open(os.path.join(src, 'air.json'))); raw = open(os.path.join(src, 'air.bin'), 'rb').read(); n, ni = m['vertices'], m['indices']; o = 0; arrays = []; body = b''
    for name, t in [('x', '<i2'), ('y', '<u2'), ('z', '<i2'), ('nx', 'i1'), ('ny', 'i1'), ('nz', 'i1'), ('u', '<i2'), ('v', '<i2'), ('w0', 'u1'), ('w1', 'u1'), ('w2', 'u1'), ('mat', 'u1'), ('id', '<u2'), ('tri', '<i4')]:
        k = ni if name == 'tri' else n; a = np.frombuffer(raw, t, k, o); o += a.nbytes; arrays.append([name, np.dtype(t).name, k]); body += planes(a)
    assert o == len(raw)
    m['arrays'] = arrays; m['gz'] = base64.b64encode(gzip.compress(body, 9, mtime=0)).decode()
    open(os.path.join(out, 'air.js'), 'w').write('window.TEKTON_AIR=' + json.dumps(m, separators=(',', ':')) + ';\n')
    return n, ni // 3


def even(im):
    """Take the broad light and colour drift out of a scan, so that laid side by side it shows no repeat."""
    a = np.asarray(im, np.float32); small = im.resize((8, 8), Image.BOX).resize(im.size, Image.BICUBIC); b = np.asarray(small, np.float32)
    return Image.fromarray(np.clip(a - b + b.mean((0, 1)), 0, 255).astype(np.uint8))


def surf(scans, out, size):
    layers = []
    for name, sid, (l, t, r, b) in SCANS:
        d = os.path.join(scans, sid); f = None
        for res in ('2k', '1k'):
            p = os.path.join(d, res, f'{sid}_diff_{res}.jpg')
            if os.path.exists(p): f = p; break
        im = Image.open(f).convert('RGB'); w, h = im.size; im = even(im.crop((int(l * w), int(t * h), int(r * w), int(b * h))).resize((size, size), Image.LANCZOS))
        buf = io.BytesIO(); im.save(buf, 'JPEG', quality=86); layers.append({'name': name, 'scan': sid, 'mean': [round(float(v) / 255, 4) for v in np.asarray(im, np.float32).mean((0, 1))], 'jpg': 'data:image/jpeg;base64,' + base64.b64encode(buf.getvalue()).decode()})
    open(os.path.join(out, 'surf.js'), 'w').write('window.TEKTON_SURF=' + json.dumps({'size': size, 'layers': layers}, separators=(',', ':')) + ';\n')


def main():
    ap = argparse.ArgumentParser(); ap.add_argument('--scans', default=None); ap.add_argument('--size', type=int, default=512); a = ap.parse_args()
    out = os.path.join(HERE, 'data'); os.makedirs(out, exist_ok=True)
    if os.path.exists(os.path.join(HERE, 'bake', 'air.json')): print('air: %d vertices, %d triangles' % air(os.path.join(HERE, 'bake'), out))
    if a.scans: surf(a.scans, out, a.size)
    print({f: os.path.getsize(os.path.join(out, f)) // 1024 for f in sorted(os.listdir(out))})


main()
