"""Solve the sun from two calibration renders (run with the Blender python).

    render.py <slice> <dir> --mode look --cams street --pass sun   (sun only)
    render.py <slice> <dir> --mode look --cams street --pass sky   (sky only)
    python calibrate.py <dir> [--cam street] [--patches patches.json]

Light adds, so frame = a * sun_pass + g * sky_pass per channel. The sky's own colours are display
colours, fixed by the sky patch; this finds the sun gain a and the ambient tint g (the sky as a light)
that bring the plaster, road and shade patches closest to their targets, and writes the combined
frame. Put the values it prints into grade.LIGHT.
"""
import json, os, sys
import numpy as np
import grade, patches as P

def main(argv):
    d = argv[0]; cam = argv[argv.index("--cam") + 1] if "--cam" in argv else "street"
    pts = json.load(open(argv[argv.index("--patches") + 1])) if "--patches" in argv else P.STREET
    sun = grade.load_exr(os.path.join(d, f"{cam}-look-sun.exr")); sky = grade.load_exr(os.path.join(d, f"{cam}-look-sky.exr"))
    H, W, _ = sun.shape; n = max(3, int(round(0.02 * W)))
    def med(a, name):
        u, v = pts[name]; x, y = int(u * W), int(v * H)
        return np.median(a[y:y + n, x:x + n].reshape(-1, 3), axis=0)
    targets = {k: np.array([grade.srgb8(c) for c in v["displaySRGB"]]) for k, v in json.load(open(P.DAYLIGHT))["displayTargets"].items()}
    names = [k for k in ("plaster", "road", "shade") if k in pts]
    # per channel, least squares for the sun gain a and the ambient tint g: a*sun + g*sky = target
    a = np.zeros(3); g = np.zeros(3)
    for c in range(3):
        A = np.array([[med(sun, k)[c], med(sky, k)[c]] for k in names]); t = np.array([targets[k][c] for k in names])
        a[c], g[c] = np.linalg.lstsq(A, t, rcond=None)[0]
    L = grade.LIGHT; col = np.array(L["sun_color"]) * L["sun_strength"] * a; st = float(col.max())
    print(f"sun_strength {st:.3f}, sun_color {tuple(round(float(c / st), 3) for c in col)}, ambient_tint {tuple(round(float(x), 3) for x in g)}")
    comb = sun * a + sky * g
    # the sky itself is seen untinted: wherever the sun pass is black and nothing is in front
    skymask = (sun.sum(axis=2) < 1e-4)[..., None]
    out = grade.grade(np.where(skymask, sky, comb), L)
    from PIL import Image
    f = os.path.join(d, f"{cam}-calibrated.png"); Image.fromarray(out).save(f)
    for k in pts:
        print(f"  {k:8} sun {np.round(med(sun, k), 3)} sky {np.round(med(sky, k), 3)}")
    P.main([f] + (["--patches", argv[argv.index("--patches") + 1]] if "--patches" in argv else []))

if __name__ == "__main__":
    main(sys.argv[1:])
