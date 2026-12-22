# python3 plot.py in.svg out.png
# Rasterises the probe's simple SVG plots (rect, polygon, polyline, line, circle, text) with Pillow.
import re, sys
from PIL import Image, ImageDraw
src, dst = sys.argv[1], sys.argv[2]
s = open(src).read()
W = int(float(re.search(r"width='([\d.]+)'", s).group(1))); H = int(float(re.search(r"height='([\d.]+)'", s).group(1)))
img = Image.new("RGB", (W, H), "#efe6d2"); d = ImageDraw.Draw(img, "RGBA")
def attr(t, k, default=None):
    m = re.search(k + r"='([^']*)'", t); return m.group(1) if m else default
def col(c, op=1.0):
    if c in (None, "none"): return None
    c = c.lstrip("#"); c = "".join(ch * 2 for ch in c) if len(c) == 3 else c; return (int(c[0:2], 16), int(c[2:4], 16), int(c[4:6], 16), int(255 * op))
def pts(t): return [tuple(float(v) for v in p.split(",")) for p in attr(t, "points").split()]
for m in re.finditer(r"<(polygon|polyline|line|circle|text)\b([^>]*)>(?:([^<]*)</text>)?", s):
    kind, t, body = m.group(1), m.group(2), m.group(3)
    if kind == "polygon":
        p = pts(t)
        if len(p) >= 3:
            d.polygon(p, fill=col(attr(t, "fill")))
            sw = float(attr(t, "stroke-width", "0"))
            if attr(t, "stroke") and sw > 0: d.line(p + [p[0]], fill=col(attr(t, "stroke")), width=max(1, int(round(sw))))
    elif kind == "polyline":
        p = pts(t); w = max(1, int(round(float(attr(t, "stroke-width", "1")))))
        if len(p) >= 2:
            d.line(p, fill=col(attr(t, "stroke")), width=w, joint="curve")
            for q in (p[0], p[-1]): d.ellipse([q[0] - w / 2, q[1] - w / 2, q[0] + w / 2, q[1] + w / 2], fill=col(attr(t, "stroke")))
    elif kind == "line":
        d.line([float(attr(t, "x1")), float(attr(t, "y1")), float(attr(t, "x2")), float(attr(t, "y2"))], fill=col(attr(t, "stroke")), width=max(1, int(round(float(attr(t, "stroke-width", "1"))))))
    elif kind == "circle":
        x, y, r = float(attr(t, "cx")), float(attr(t, "cy")), float(attr(t, "r"))
        f = col(attr(t, "fill"), float(attr(t, "fill-opacity", "1")))
        if f: d.ellipse([x - r, y - r, x + r, y + r], fill=f)
        else: d.ellipse([x - r, y - r, x + r, y + r], outline=col(attr(t, "stroke")))
    elif kind == "text":
        d.text((float(attr(t, "x")), float(attr(t, "y")) - 14), body or "", fill=(0, 0, 0, 255))
img.save(dst)
