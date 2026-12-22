"""The scanned surfaces of the street level: each brought to its albedo, its broad blotches evened so it does not
show where it repeats, and written small. data/near/<n>.jpg is colour, <n>n.jpg facing. docs/ZOOM.md

    python3 tools/zoom/surfaces.py <asset cache>/polyhaven [--out tools/zoom/data/near]
"""
import argparse, glob, os
import numpy as np
from PIL import Image, ImageFilter

# in the order the shader counts them: scan, albedo wanted (sRGB)
LAYERS = [("white_stucco_02", (196, 178, 150)), ("rock_boulder_dry", (112, 103, 93)), ("reed_roof_03", (146, 126, 94)), ("weathered_planks", (128, 118, 104)),
          ("wood_trunk_wall", (96, 78, 62)), ("sparse_grass", (104, 106, 62)), ("leafy_grass", (92, 104, 50)), ("brown_mud_03", (140, 116, 88)),
          ("rocky_trail", (142, 122, 98)), ("forrest_ground_01", (106, 94, 64)), ("bark_willow", (112, 98, 80)), ("worn_mossy_plasterwall", (158, 132, 98))]
lin = lambda c: np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
srgb = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.clip(c, 0, None) ** (1 / 2.4) - .055)

def main():
    ap = argparse.ArgumentParser(); ap.add_argument("cache"); ap.add_argument("--out", default=os.path.join(os.path.dirname(os.path.abspath(__file__)), "data/near")); a = ap.parse_args(); os.makedirs(a.out, exist_ok=True); total = 0
    for i, (name, want) in enumerate(LAYERS):
        def scan(kind): return Image.open(sorted(glob.glob(f"{a.cache}/{name}/2k/*_{kind}_2k.jpg"))[0]).convert("RGB")
        im = scan("diff").resize((1024, 1024), Image.LANCZOS); c = lin(np.asarray(im, np.float32) / 255); n = 1024
        # even the broad blotches, wrapping round the edges
        k = np.fft.fftfreq(n) * n; low = np.exp(-(k[:, None] ** 2 + k[None] ** 2) / (2 * 2.2 ** 2)); g = c.mean(2) + 1e-3; b = np.real(np.fft.ifft2(np.fft.fft2(g) * low)); c = c * (g.mean() / np.clip(b, g.mean() * .4, None))[..., None] ** .8
        t = lin(np.array(want, np.float32) / 255); m = c.mean((0, 1)); grey = c.mean(2, keepdims=True) / c.mean() * t; k2 = .55 if i in (5, 6, 9) else .25; c = c * (t / m) * (1 - k2) + grey * k2
        Image.fromarray((np.clip(srgb(c), 0, 1) * 255 + .5).astype(np.uint8)).save(f"{a.out}/{i}.jpg", quality=82, subsampling=0)
        scan("nor_gl").resize((512, 512), Image.LANCZOS).save(f"{a.out}/{i}n.jpg", quality=84, subsampling=0)
        total += os.path.getsize(f"{a.out}/{i}.jpg") + os.path.getsize(f"{a.out}/{i}n.jpg")
    print(f"{len(LAYERS)} surfaces, {total / 1e6:.1f} MB")
main()
