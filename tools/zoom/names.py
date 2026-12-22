"""The street names a view may carry, and the hand they are lettered in: data/names.js

    python3 tools/zoom/names.py samples/old-town [--out tools/zoom/data]

Names and lines are the map's (OpenStreetMap). The letters are tools/chart/letters.py, our own reed hand. For a real
home write to its private data folder: a street's name must never reach git.
"""
import argparse, glob, json, math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(HERE, '..', 'chart'))
import letters as L


def chain(parts):
    """The longest run of one street's pieces, joined end to end."""
    parts = [list(map(tuple, p)) for p in parts if len(p) > 1]; best = []
    size = lambda c: sum(math.dist(a, b) for a, b in zip(c, c[1:])); parts.sort(key=size, reverse=True)
    while parts:
        c = parts.pop(0); grew = True
        while grew:
            grew = False
            for k, p in enumerate(parts):
                for q in (p, p[::-1]):
                    for front in (False, True):
                        a, b = (q[-1], c[0]) if front else (c[-1], q[0])
                        if math.dist(a, b) > 2.5: continue
                        d1 = (c[-1][0] - c[-2][0], c[-1][1] - c[-2][1]) if not front else (c[0][0] - c[1][0], c[0][1] - c[1][1]); d2 = (q[1][0] - q[0][0], q[1][1] - q[0][1]) if not front else (q[-2][0] - q[-1][0], q[-2][1] - q[-1][1])
                        if (d1[0] * d2[0] + d1[1] * d2[1]) < 0.3 * math.hypot(*d1) * math.hypot(*d2): continue
                        c = q + c[1:] if front else c + q[1:]; grew = True; break
                    if grew: break
                if grew: parts.pop(k); break
        if size(c) > size(best or c[:1]): best = c
    return best


def ease(c, step=9.0, soft=2.2):
    """The line at even steps with its corners eased, so letters can sit along it."""
    at = [0.0]
    for a, b in zip(c, c[1:]): at.append(at[-1] + math.dist(a, b))
    n = max(2, int(at[-1] / step) + 1); out = []; k = 0
    for i in range(n):
        s = at[-1] * i / (n - 1)
        while k + 2 < len(at) and at[k + 1] < s: k += 1
        t = (s - at[k]) / max(1e-9, at[k + 1] - at[k]); out.append((c[k][0] + (c[k + 1][0] - c[k][0]) * t, c[k][1] + (c[k + 1][1] - c[k][1]) * t))
    r = int(soft * 2.5); w = [math.exp(-0.5 * (q / soft) ** 2) for q in range(-r, r + 1)]; done = []
    for i in range(n):
        m = min(i, n - 1 - i, r); ks = range(-m, m + 1); tot = sum(w[q + r] for q in ks); done.append([round(sum(out[i + q][a] * w[q + r] for q in ks) / tot, 1) for a in (0, 1)])
    return done, at[-1]


if __name__ == '__main__':
    ap = argparse.ArgumentParser(); ap.add_argument('sample'); ap.add_argument('--out', default=os.path.join(HERE, 'data')); a = ap.parse_args(); by = {}
    for f in sorted(glob.glob(os.path.join(a.sample, 'chunks', '*.json'))):
        for s in json.load(open(f)).get('streets', []):
            if s.get('name') and s.get('kind') != 'trail': by.setdefault(s['name'], []).append(s['line'])
    known = lambda ch: ch == ' ' or ch in L.GLYPHS or ch in L.LOWER; streets = []
    for name, parts in by.items():
        line, long = ease(chain(parts))
        if long >= 55: streets.append({'name': name, 'long': round(long), 'line': line})
    streets.sort(key=lambda s: (-s['long'], s['name'])); used = {ch for s in streets for ch in s['name']}; odd = sorted(ch for ch in used if not known(ch))
    if odd: print('no letter yet for', odd)
    adv = getattr(L, 'LADV', None) or getattr(L, 'LOWER_ADV', {}); glyphs = {}
    for ch in sorted(used - {' '} - set(odd)):
        low = ch in L.LOWER; st = L.LOWER[ch] if low else L.GLYPHS[ch]; wide = max(x for q in st for x, _ in q)
        glyphs[ch] = {'s': st, 'w': round((adv.get(ch) if low and adv.get(ch) else L.ADV.get(ch, wide) if not low else wide) + 1.25, 2)}
    text = 'window.TEKTON_NAMES = ' + json.dumps({'credit': '© OpenStreetMap contributors', 'glyphs': glyphs, 'streets': streets}, ensure_ascii=False, separators=(',', ':')) + ';\n'
    open(os.path.join(a.out, 'names.js'), 'w').write(text); print(len(streets), 'streets,', len(text) // 1024, 'KB')
