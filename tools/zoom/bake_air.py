#!/usr/bin/env python3
"""Packs the sky view's own data for the zoom prototype. Needs numpy and Pillow.

    dotnet run -c Release --project core/Tekton.Cli -- air samples/old-town --out tools/zoom/bake
    python3 tools/zoom/bake_air.py

Reads tools/zoom/bake/air.json and air.bin (the generator's far houses, yards and holdings) and writes
data/air.js. Roofs and walls take their surfaces from the street level's own scans (surfaces.py), so both agree.
"""
import argparse, base64, gzip, io, json, os
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))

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


def main():
    ap = argparse.ArgumentParser(); a = ap.parse_args()
    out = os.path.join(HERE, 'data'); os.makedirs(out, exist_ok=True)
    if os.path.exists(os.path.join(HERE, 'bake', 'air.json')): print('air: %d vertices, %d triangles' % air(os.path.join(HERE, 'bake'), out))
    print({f: os.path.getsize(os.path.join(out, f)) // 1024 for f in sorted(os.listdir(out))})


main()
