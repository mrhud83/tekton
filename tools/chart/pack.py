"""Join a sheet's many small pictures into a few larger ones that load as one comes closer.  python3 pack.py sheet_folder out_folder"""
import json, os, re, shutil, sys
from concurrent.futures import ProcessPoolExecutor
from PIL import Image

LIMIT = 7.5e6                     # the most pixels in one joined picture, so a phone can open it


def join(job):
    name, files, wide, src, out = job
    ims = [Image.open(os.path.join(src, f)).convert('RGBA') for f in files]
    rows = [list(range(i, min(i + wide, len(ims)))) for i in range(0, len(ims), wide)]
    spots, y, W = {}, 0, 0
    for r in rows:
        x = 0
        for i in r: spots[files[i]] = [name, x, y, ims[i].width, ims[i].height]; x += ims[i].width
        W = max(W, x); y += max(ims[i].height for i in r)
    A = Image.new('RGBA', (W, y), (0, 0, 0, 0))
    for f, im in zip(files, ims): A.paste(im, tuple(spots[f][1:3]))
    if A.getextrema()[3][0] == 255: A = A.convert('RGB')
    A.save(os.path.join(out, 'pack-%s.webp' % name), quality=88, method=4)
    return spots


if __name__ == '__main__':
    src, out = sys.argv[1:3]
    os.makedirs(out, exist_ok=True)
    tiles, cards = {}, {}
    for f in os.listdir(src):
        m = re.fullmatch(r'([a-e])(\d+)(?:-(\d+))?\.webp', f)
        if not m: shutil.copy(os.path.join(src, f), out); continue
        k, i, j = m[1], int(m[2]), int(m[3] or 0)
        if k in 'ab': tiles.setdefault('%s%d-%d' % (k, i // 3, j // 3), []).append((i, j, f))
        else: cards.setdefault(k, []).append((i, f))
    jobs = []
    for name, q in sorted(tiles.items()): q.sort(); jobs.append((name, [f for *_, f in q], len({j for _, j, _ in q}), src, out))
    for k, q in sorted(cards.items()):
        run, area = [], 0
        for _, f in sorted(q):
            w, h = Image.open(os.path.join(src, f)).size
            if run and area + w * h > LIMIT: jobs.append(('%s%d' % (k, sum(j[0][0] == k for j in jobs)), run, 1, src, out)); run, area = [], 0
            run.append(f); area += w * h
        jobs.append(('%s%d' % (k, sum(j[0][0] == k for j in jobs)), run, 1, src, out))
    index = {}
    with ProcessPoolExecutor(4) as ex:
        for s in ex.map(join, jobs): index.update(s)
    d = json.load(open(os.path.join(src, 'village.json'))); d['packs'] = index
    json.dump(d, open(os.path.join(out, 'village.json'), 'w'), separators=(',', ':'))
    print(len(index), 'pictures in', len(jobs), 'files')
