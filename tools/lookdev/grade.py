"""The fixed light and display grade for look-development frames (the Unity lighting spec, docs/LIGHTING.md).

Light is given in display-linear units: with exposure 1.0 a surface radiance of 1.0 is display white,
so the sky colours below are the colours the sky shows on screen. The grade is plain arithmetic:

    x = linear * exposure
    x = x                                    for x <= knee
        knee + (1 - knee) * (1 - exp(-(x - knee) / (1 - knee)))   above (a soft shoulder, never clips)
    out = sRGB OETF(x), 8 bit

No film curve and no hue or saturation change below the knee, so the calibration patches
(docs/art-brief/Daylight.json) can be solved by linear algebra (calibrate.py).
"""
import math

def srgb8(c):  # sRGB 0-255 -> linear
    c = c / 255.0
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

LIGHT = {
    "sun_color": (1.0, 0.882, 0.833),
    "sun_strength": 4.252,                       # Blender sun strength = irradiance on a facing surface
    "sky_horizon": tuple(srgb8(c) for c in (186, 195, 216)),
    "sky_zenith": tuple(srgb8(c) for c in (104, 144, 206)),
    "sky_ground": tuple(srgb8(c) for c in (150, 135, 115)),
    "sky_power": 1.2,
    "sky_strength": 1.0,
    "ambient_tint": (0.931, 0.763, 0.631),           # the sky as a light = the sky's colour times this
    "exposure": 1.0,
    "knee": 0.8,
}

# Weathers. "clear" is LIGHT itself, the calibrated late morning. "mist": the same sun through sea mist, so it
# is weaker and wide, and the pale sky does more of the lighting. mist.py adds the mist itself.
WEATHER = {
    "clear": {"wet": 0.1},
    "mist": {
        "wet": 0.6, "sun_strength": 2.5, "sun_color": (1.0, 0.86, 0.72), "sun_angle": 5.0,
        "sky_horizon": tuple(srgb8(c) for c in (205, 211, 214)), "sky_zenith": tuple(srgb8(c) for c in (142, 165, 188)),
        "ambient_tint": (0.92, 0.90, 0.86), "haze": tuple(srgb8(c) for c in (196, 203, 207)),
    },
    # "charged": the air before something happens. Low gold sun ahead and to one side, coming through gaps in heavy
    # cloud, so warm pools and shafts lie among cool blue-green shade; denser banks; a dark, lit-from-within sky.
    "charged": {
        "wet": 0.75, "sun_strength": 6.4, "sun_color": (1.0, 0.72, 0.43), "sun_angle": 1.4, "sun_elevation": 19.0, "sun_ahead": 58.0,
        "sky_horizon": tuple(srgb8(c) for c in (176, 186, 180)), "sky_zenith": tuple(srgb8(c) for c in (74, 98, 116)),
        "ambient_tint": (0.80, 0.98, 1.02), "haze": tuple(srgb8(c) for c in (150, 168, 168)), "exposure": 1.05, "knee": 0.72,
        "cloud": 0.62, "mist": {
            "color": (0.30, 0.375, 0.385), "glow": (1.0, 0.70, 0.40), "glow_power": 3.0, "glow_amount": 1.25, "glow_base": 0.42,
            "air": 1 / 4200.0, "sea": (1 / 120.0, 26.0, 240.0), "drift": (1 / 26.0, 2.3, 22.0), "clear": 6.0},
    },
    # "hush": still fog soon after sunrise. The fog is deep and near, the sun a pale disc that lights it from inside.
    # Things 15 m off are plain, 35 m off are shapes, 80 m off are gone. Nothing is warm but a fire.
    "hush": {
        "wet": 0.8, "sun_strength": 2.3, "sun_color": (1.0, 0.93, 0.82), "sun_angle": 4.0, "sun_elevation": 15.0, "sun_ahead": 34.0,
        "sky_horizon": tuple(srgb8(c) for c in (186, 196, 198)), "sky_zenith": tuple(srgb8(c) for c in (112, 134, 148)),
        "ambient_tint": (0.88, 0.98, 1.02), "haze": tuple(srgb8(c) for c in (164, 176, 178)), "exposure": 1.22, "knee": 0.75,
        "cloud": 0.45, "mist": {
            "color": (0.315, 0.365, 0.38), "glow": (0.98, 0.90, 0.76), "glow_power": 4.0, "glow_amount": 0.75, "glow_base": 0.40,
            "air": 1 / 2600.0, "sea": (1 / 95.0, 22.0, 150.0), "drift": (1 / 13.0, 7.0, 30.0), "clear": 5.0,
            "sky_edge": (1.02, 0.95, 0.82), "sky_sun": (1.0, 0.92, 0.78)},
    },
    # "morning": the fog has burnt off. A clear warm sun from the side, blue sky with a few clouds, long shadows on wet
    # grass; only a thin breath of mist left lying in the low ground far off.
    "morning": {
        "wet": 0.12, "sun_strength": 6.2, "sun_color": (1.0, 0.86, 0.67), "sun_angle": 0.6, "sun_elevation": 27.0, "sun_ahead": 104.0,
        "sky_horizon": tuple(srgb8(c) for c in (196, 210, 220)), "sky_zenith": tuple(srgb8(c) for c in (92, 136, 188)),
        "ambient_tint": (0.95, 0.93, 0.92), "haze": tuple(srgb8(c) for c in (186, 200, 208)), "exposure": 0.95, "knee": 0.76, "clouds": "fair", "fire": 0.35, "collar": 0.85,
        "mist": {
        "wet": 0.6,     "color": (0.46, 0.55, 0.62), "glow": (1.0, 0.86, 0.66), "glow_power": 4.0, "glow_amount": 0.5, "glow_base": 0.25,
            "air": 1 / 15000.0, "sea": (1 / 900.0, 14.0, 160.0), "drift": (1 / 420.0, 1.6, 30.0), "clear": 12.0},
    },
    # "lamplit": the blue half hour after the sun has gone. The last light is in the sky; fires and lamps own the ground.
    "lamplit": {
        "wet": 0.5, "sun_strength": 0.22, "sun_color": (0.62, 0.78, 1.0), "sun_angle": 9.0, "sun_elevation": 24.0, "sun_ahead": 40.0,
        "sky_horizon": tuple(srgb8(c) for c in (92, 108, 120)), "sky_zenith": tuple(srgb8(c) for c in (30, 43, 62)),
        "ambient_tint": (0.80, 0.95, 1.10), "haze": tuple(srgb8(c) for c in (70, 84, 96)), "exposure": 1.7, "knee": 0.72,
        "cloud": 0.5, "mist": {
            "color": (0.060, 0.080, 0.100), "glow": (0.13, 0.16, 0.19), "glow_power": 3.0, "glow_amount": 0.5, "glow_base": 0.2,
            "air": 1 / 3200.0, "sea": (1 / 110.0, 22.0, 180.0), "drift": (1 / 16.0, 5.0, 28.0), "clear": 5.0,
            "sky_edge": (0.62, 0.55, 0.52), "sky_sun": (0.50, 0.40, 0.36), "sky_light": 0.22},
    },
}

def grade(lin, L=LIGHT):
    """lin: numpy float array (..., 3) scene-linear -> uint8 sRGB."""
    import numpy as np
    x = np.maximum(lin * L["exposure"], 0.0); k = L["knee"]
    x = np.where(x <= k, x, k + (1 - k) * (1 - np.exp(-(x - k) / (1 - k))))
    s = np.where(x <= 0.0031308, x * 12.92, 1.055 * np.power(np.maximum(x, 1e-9), 1 / 2.4) - 0.055)
    return (np.clip(s, 0, 1) * 255 + 0.5).astype("uint8")

def load_exr(path):
    """Linear float pixels (h, w, 3), top row first."""
    import bpy, numpy as np
    im = bpy.data.images.load(path); w, h = im.size
    a = np.empty(w * h * 4, dtype="float32"); im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    return a.reshape(h, w, 4)[::-1, :, :3]

def exr_to_png(exr, png, L=LIGHT, post=None):
    from PIL import Image
    lin = load_exr(exr)
    Image.fromarray(grade(post(lin) if post else lin, L)).save(png)
