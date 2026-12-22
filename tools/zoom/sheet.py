#!/usr/bin/env python3
"""A contact sheet of skyshoot.js frames: hours down, views across.  sheet.py <frames dir> <out.jpg> <hours> <views> [cell height]"""
import os, sys
from PIL import Image

src, out, hours, views = sys.argv[1], sys.argv[2], sys.argv[3].split(','), sys.argv[4].split(',')
H = int(sys.argv[5]) if len(sys.argv) > 5 else 520; gap = 8
rows = [[Image.open(os.path.join(src, f'{v}-{h}.png')).convert('RGB') for v in views] for h in hours]
rows = [[im.resize((round(im.width * H / im.height), H), Image.LANCZOS) for im in r] for r in rows]
W = sum(im.width for im in rows[0]) + gap * (len(views) + 1)
sheet = Image.new('RGB', (W, (H + gap) * len(hours) + gap), (16, 14, 12))
for j, r in enumerate(rows):
    x = gap
    for im in r: sheet.paste(im, (x, gap + j * (H + gap))); x += im.width + gap
sheet.save(out, quality=88); print(out, sheet.size)
