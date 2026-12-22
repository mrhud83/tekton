#!/usr/bin/env python3
"""Top-down plot and statistics of where the scanned objects were placed.

  dotnet run --project core/Tekton.Cli -- scatter samples/old-town --plot plan.json
  python3 tools/scatter/plot.py plan.json out.png [--ppm 12] [--pad 30]

The street runs left to right. Footprints dark, the worn track pale, door corridors as red ticks,
every instance a dot coloured by kind and sized by its scale. Judge it by eye: growth in a lane, or
sprinkles? The numbers printed after are a second opinion, not the verdict.
"""
import json, math, random, sys
from PIL import Image, ImageDraw

KIND = {  # colour, footprint radius at scale 1 (m)
    "grass": ((122, 150, 60), 0.17), "tallgrass": ((60, 110, 40), 0.22), "shrub": ((40, 70, 50), 0.5),
    "stone": ((120, 116, 108), 0.07), "rubble": ((150, 120, 90), 0.4), "rock": ((70, 70, 78), 1.0),
}
PROP = (176, 60, 150)


def seg_dist(p, a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]; L = dx * dx + dy * dy
    t = max(0, min(1, ((p[0] - a[0]) * dx + (p[1] - a[1]) * dy) / L)) if L > 0 else 0
    return math.hypot(p[0] - a[0] - dx * t, p[1] - a[1] - dy * t)


def line_dist(p, line):
    return min(seg_dist(p, line[i - 1], line[i]) for i in range(1, len(line)))


def inside(ring, p):
    k = False; j = len(ring) - 1
    for i in range(len(ring)):
        a, b = ring[i], ring[j]
        if (a[1] > p[1]) != (b[1] > p[1]) and p[0] < (b[0] - a[0]) * (p[1] - a[1]) / (b[1] - a[1]) + a[0]: k = not k
        j = i
    return k


def main():
    args = sys.argv[1:]
    opt = lambda k, d: float(args[args.index(k) + 1]) if k in args else d
    d = json.load(open(args[0])); out = args[1]; ppm = opt("--ppm", 12); pad = opt("--pad", 30); half = opt("--half", 17)
    dx, dy = d["dir"]; hero = d["hero"]
    rot = lambda p: (p[0] * dx + p[1] * dy, -p[0] * dy + p[1] * dx)          # along the street, to its left
    us = [rot(p)[0] for p in hero]; u0, u1 = min(us) - pad, max(us) + pad
    W, H = int((u1 - u0) * ppm), int(2 * half * ppm)
    px = lambda p: ((rot(p)[0] - u0) * ppm, (half - rot(p)[1]) * ppm)
    im = Image.new("RGB", (W, H), (214, 196, 166)); g = ImageDraw.Draw(im, "RGBA")
    for l in d["lots"]: g.polygon([px(p) for p in l], fill=(200, 200, 150))
    for s in d["streets"]: g.line([px(p) for p in s["line"]], fill=(224, 210, 184), width=max(1, int(s["w"] * ppm)), joint="curve")
    for s in d["streets"]: g.line([px(p) for p in s["line"]], fill=(240, 232, 214), width=max(1, int(2 * s["half"] * ppm)), joint="curve")
    for t in d["trees"]:
        x, y = px(t); r = max(1, t[2] * 0.45) * ppm; g.ellipse([x - r, y - r, x + r, y + r], outline=(70, 110, 60, 160), width=2)
    for b in d["buildings"]: g.polygon([px(p) for p in b], fill=(96, 82, 70), outline=(40, 34, 30))
    for at in d["doors"]:
        a = px(at); b = px((at[0] + at[2] * 1.2, at[1] + at[3] * 1.2)); g.line([a, b], fill=(210, 40, 30), width=max(2, int(at[4] * ppm * 0.5)))
    order = ["stone", "rubble", "rock", "grass", "tallgrass", "shrub"]
    for kind in order + ["prop"]:
        for k, x, y, sc in d["placed"]:
            if (k if k in KIND else "prop") != kind: continue
            cx, cy = px((x, y))
            if k in KIND:
                col, r0 = KIND[k]; r = max(0.9, r0 * sc * ppm)
                g.ellipse([cx - r, cy - r, cx + r, cy + r], fill=col + (235,))
            else:
                g.rectangle([cx - 3, cy - 3, cx + 3, cy + 3], fill=PROP)
    x = 8
    for k in order + ["prop"]:
        col = KIND[k][0] if k in KIND else PROP; g.rectangle([x, 8, x + 10, 18], fill=col); g.text((x + 14, 7), k, fill=(20, 20, 20)); x += 26 + 7 * len(k)
    g.line([(8, H - 10), (8 + 5 * ppm, H - 10)], fill=(0, 0, 0), width=2); g.text((12, H - 24), "5 m", fill=(0, 0, 0))
    im.save(out)

    # ---- statistics ----
    P = {k: [(x, y, s) for kk, x, y, s in d["placed"] if kk == k] for k in KIND}
    walls = [(b[i], b[(i + 1) % len(b)]) for b in d["buildings"] for i in range(len(b))]
    rocks = P["rock"]
    ext = [hero[0]] + hero + [hero[-1]]
    ext[0] = (hero[0][0] - dx * 30, hero[0][1] - dy * 30); ext[-1] = (hero[-1][0] + dx * 30, hero[-1][1] + dy * 30)
    on_track = lambda p: any(line_dist(p, s["line"]) < s["half"] for s in d["streets"])
    rnd = random.Random(1); xs = [p[0] for p in ext]; ys = [p[1] for p in ext]
    box = (min(xs) - 14, min(ys) - 14, max(xs) + 14, max(ys) + 14); free = []; tries = 6000
    for _ in range(tries):
        p = (rnd.uniform(box[0], box[2]), rnd.uniform(box[1], box[3]))
        if line_dist(p, ext) <= 14 and not on_track(p) and not any(inside(b, p) for b in d["buildings"]): free.append(p)
    area = (box[2] - box[0]) * (box[3] - box[1]) * len(free) / tries
    near_thing = lambda p: min(seg_dist(p, a, b) for a, b in walls) < 0.6 or any(math.hypot(p[0] - r[0], p[1] - r[1]) - r[2] < 0.6 for r in rocks)
    base = sum(near_thing(p) for p in free) / max(1, len(free))
    print(f"open ground {area:.0f} m2 (off the track, outside footprints); {base * 100:.0f}% of it lies within 0.6 m of a wall or rock")
    for k in ("grass", "tallgrass", "stone", "shrub"):
        pts = P[k]; n = len(pts)
        if n < 3: print(f"{k}: {n}"); continue
        cell = {}
        for i, p in enumerate(pts): cell.setdefault((int(p[0] // 1), int(p[1] // 1)), []).append(i)
        nn = []
        for i, p in enumerate(pts):
            best = 1e9; r = 1
            while best > r - 1 and r < 40:
                cx, cy = int(p[0] // 1), int(p[1] // 1)
                for a in range(cx - r, cx + r + 1):
                    for b in range(cy - r, cy + r + 1):
                        for j in cell.get((a, b), ()):
                            if j != i: best = min(best, math.hypot(p[0] - pts[j][0], p[1] - pts[j][1]))
                r += 1
            nn.append(best)
        nn.sort(); mean = sum(nn) / n; uni = 0.5 / math.sqrt(n / area)
        q = lambda f: nn[int(f * (n - 1))]
        hug = sum(near_thing(p) for p in pts) / n
        trk = sum(on_track(p) for p in pts)
        print(f"{k}: {n}; nearest neighbour mean {mean:.2f} m (min {nn[0]:.2f}, median {q(.5):.2f}, 90% {q(.9):.2f}) against {uni:.2f} m if uniform, "
              f"ratio {mean / uni:.2f} (1 = random, less = bunched); {hug * 100:.0f}% within 0.6 m of a wall or rock; on the track {trk}")
    print(f"rocks {len(rocks)}, rubble {len(P['rubble'])}; on the track: {sum(on_track(p) for k in KIND for p in P[k])} of all growth and stone")


main()
