"""Measure named colour patches on a frame and print them against the Daylight targets.

    python patches.py <frame.png> [--set street|coast] [--patches patches.json] [--size 0.02]
    python patches.py <Market.png> --reference        (the targets' own positions, to check the method)

A patch is the median of a square (default 2% of the frame width) whose top-left corner is given in
uv (0..1 from the top-left of the frame), as in docs/art-brief/Daylight.json. Composition differs
between the concept frame and a generated street, so a frame names its own patch positions:
patches.json is {"plaster": [u, v], ...}. The sets below are the Old Town sample, seed 1: `street`
(sky, plaster, road, shade) and `coast` (sea, ridge: the level street shows no water, so those two are
read from the coast camera, on the far water under the far coast). Needs only Pillow.
"""
import json, os, sys
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
DAYLIGHT = os.path.join(HERE, "..", "..", "docs", "art-brief", "Daylight.json")
# Old Town sample, seed 1, street camera (edit when the frame's composition changes)
STREET = {"sky": [0.40, 0.10], "plaster": [0.135, 0.33], "road": [0.50, 0.90], "shade": [0.44, 0.78]}
COAST = {"sea": [0.12, 0.215], "ridge": [0.12, 0.12]}
SETS = {"street": STREET, "coast": COAST}

def median_patch(im, u, v, size):
    W, H = im.size; n = max(3, int(round(size * W))); x, y = int(u * W), int(v * H)
    px = list(im.crop((x, y, min(W, x + n), min(H, y + n))).convert("RGB").tobytes()); px = [px[i:i + 3] for i in range(0, len(px), 3)]
    return tuple(sorted(p[i] for p in px)[len(px) // 2] for i in range(3))

def measure(path, patches=None, size=0.02):
    im = Image.open(path).convert("RGB")
    targets = json.load(open(DAYLIGHT))["displayTargets"]
    rows = []
    for name, t in targets.items():
        uv = (patches or STREET).get(name)
        if uv is None: continue
        got = median_patch(im, uv[0], uv[1], size)
        rows.append((name, got, tuple(t["displaySRGB"]), tuple(g - w for g, w in zip(got, t["displaySRGB"]))))
    return rows

def main(argv):
    path = argv[0]; size = float(argv[argv.index("--size") + 1]) if "--size" in argv else 0.02
    patches = None
    if "--set" in argv: patches = SETS[argv[argv.index("--set") + 1]]
    if "--patches" in argv: patches = json.load(open(argv[argv.index("--patches") + 1]))
    if "--reference" in argv:
        patches = {k: v["uvTopLeft"] for k, v in json.load(open(DAYLIGHT))["displayTargets"].items()}; size = 21 / 1672
    worst = 0
    print(f"{'patch':8} {'measured':>15} {'target':>15} {'delta':>15}")
    for name, got, want, d in measure(path, patches, size):
        worst = max(worst, max(abs(x) for x in d))
        print(f"{name:8} {str(got):>15} {str(want):>15} {str(d):>15}")
    print("worst channel difference:", worst)

if __name__ == "__main__":
    main(sys.argv[1:])
