# A real sky from a photograph: only graded, never redrawn. In: an equirect picture. Out: its upper half, 6144 x 1536.
#   python3 sky.py in.jpg out.jpg blue|cloudy|stormy|monster
import sys
import numpy as np
from PIL import Image
from scipy import ndimage as ni
W, H = 6144, 1536
#        brightness, local contrast, whole contrast, colour kept, tint
MOOD = {'blue': (.98, .35, 1.10, .90, (1.0, .99, .97)), 'cloudy': (1.02, .75, 1.25, .40, (1.0, 1.0, .985)), 'stormy': (.50, .95, 1.75, .38, (.96, 1.0, 1.05)), 'monster': (.40, 1.9, 2.3, .55, (.95, 1.02, 1.0))}
def main(src, dst, mood):
    b, loc, con, sat, tint = MOOD[mood]; im = Image.open(src).convert('RGB'); A = np.asarray(im.crop((0, 0, im.width, im.height // 2)).resize((W, H), Image.LANCZOS), np.float32) / 255
    if mood == 'monster': A = np.stack([ni.median_filter(A[..., c], 7, mode='wrap') for c in range(3)], 2)      # its stars go out
    l = A @ np.array([.3, .6, .1], np.float32); s = np.asarray(Image.fromarray(ni.gaussian_filter(np.asarray(Image.fromarray(l).resize((W // 8, H // 8), Image.BOX)), 14, mode=('nearest', 'wrap'))).resize((W, H), Image.BICUBIC)); m = float(l.mean())
    t = (s - m) * con + m + (l - s) * (1 + loc); t = np.clip(t * b / m * .62, 0, 4); t = np.where(t > .6, .6 + .4 * (1 - np.exp(-(t - .6) / .4)), t)      # bright cloud rolls off, never clips flat
    c = l[..., None] + (A - l[..., None]) * sat; out = np.clip(c * (t / np.maximum(l, .02))[..., None] * np.array(tint, np.float32), 0, 1)
    out += np.random.default_rng(1).normal(0, .004, (H, W, 1)); Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8)).save(dst, quality=84, optimize=True, progressive=True)
if __name__ == '__main__': main(*sys.argv[1:4])
