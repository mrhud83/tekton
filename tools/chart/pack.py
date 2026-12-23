"""Bundle a sheet's many small pictures into a few files that load as one comes closer.  python3 pack.py sheet_folder out_folder"""
import json, os, re, shutil, sys

src, out = sys.argv[1:3]
os.makedirs(out, exist_ok=True)
groups, index = {}, {}
for f in sorted(os.listdir(src)):
    m = re.fullmatch(r'([a-e])(\d+)(?:-(\d+))?\.webp', f)
    if not m: shutil.copy(os.path.join(src, f), out); continue
    k, i, j = m[1], int(m[2]), int(m[3] or 0)
    name = {'a': 'a%d-%d' % (i // 4, j // 4), 'b': 'far', 'c': 'c%d' % (i // 8), 'd': 'd%d' % (i // 16), 'e': 'far'}[k]
    groups.setdefault(name, []).append(f)
for name, files in groups.items():
    at = 0
    with open(os.path.join(out, 'pack-%s.bin' % name), 'wb') as h:
        for f in files:
            b = open(os.path.join(src, f), 'rb').read(); h.write(b); index[f] = [name, at, len(b)]; at += len(b)
d = json.load(open(os.path.join(src, 'village.json'))); d['packs'] = index
json.dump(d, open(os.path.join(out, 'village.json'), 'w'), separators=(',', ':'))
print(len(index), 'pictures in', len(groups), 'files')
