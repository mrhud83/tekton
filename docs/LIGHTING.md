# Lighting and grade: the calibrated values

These numbers are the look-development light (`tools/lookdev/grade.py`, `render.py`) and the starting spec for Unity. They were solved against the six display targets in `docs/art-brief/Daylight.json`, on the Old Town sample, seed 1. Calibrated in headless Blender 5.3 (Cycles); nothing here has been run in Unity.

## Units
Light is given in **display-linear** units: with exposure 1.0, a surface radiance of 1.0 is display white. A colour written as sRGB below is the colour that surface or sky shows on screen (below the shoulder's knee).

## Values

| Quantity | Value |
|---|---|
| Sun elevation | 46° (from `frames.json`, unchanged) |
| Sun azimuth | 55° clockwise of the street's heading (from `frames.json`, unchanged) |
| Sun colour, linear | (1.0, 0.882, 0.833) |
| Sun strength | 4.252 (irradiance on a surface facing the sun; a white diffuse surface facing it returns 4.252 / π = 1.35) |
| Sun angular size | 0.55° |
| Sky at the horizon | sRGB (186, 195, 216) |
| Sky at the zenith | sRGB (104, 144, 206) |
| Sky by elevation e | horizon + (zenith − horizon) × sin(e)^1.2 |
| Below the horizon | sRGB (150, 135, 115), reached by 7° below |
| Ambient tint | (0.931, 0.763, 0.631): the sky as a light is the sky's colour times this |
| Exposure | 1.0 |
| Tone curve | none below 0.8; above, `0.8 + 0.2 × (1 − exp(−(x − 0.8) / 0.2))`; then the sRGB curve |
| Haze colour | linear (0.447, 0.502, 0.665), sRGB (177, 186, 211) |
| Haze | clear to 30 m; then `surface × T + haze × (1 − T)`, `T = exp(−(d − 30) / 4200)`; on the sea 4000 |
| Sea | water body linear (0.028, 0.125, 0.300) diffuse; sky mirror = Fresnel (IOR 1.33) × 0.45; roughness 0.10 |

### Two choices to know about
- **No film curve.** The earlier frames used AgX, which greyed the sunlit plaster to (190, 178, 168). The grade is now plain arithmetic: nothing changes hue or saturation below 0.8, and the shoulder above it never clips. It can be copied into a URP custom tonemap or a LUT exactly.
- **The ambient tint is art direction, not physics.** With the blue sky as the only fill, shade measured (100, 101, 108) against a target of (93, 87, 85). The concept's shade is warmer than its sky. So diffuse light from the sky is multiplied by the ambient tint, while the camera and mirror reflections see the sky itself. In Unity: the skybox uses the sky colours; the ambient gradient uses the sky colours times the tint.

## Measured patches
Final frames at 900 × 506, 32 samples. Each patch is the median of a square 2% of the frame's width (`tools/lookdev/patches.py`).

| Patch | Frame | Measured | Target | Difference |
|---|---|---|---|---|
| sky | street | (169, 183, 213) | (166, 183, 215) | (+3, 0, −2) |
| plaster, sunlit | street | (218, 195, 176) | (216, 194, 175) | (+2, +1, +1) |
| road, sunlit | street | (197, 171, 151) | (200, 172, 152) | (−3, −1, −1) |
| shade | street | (93, 88, 88) | (93, 87, 85) | (0, +1, +3) |
| sea | coast | (137, 153, 185) | (136, 157, 189) | (+1, −4, −4) |
| far ridge | coast | (180, 186, 207) | (176, 186, 211) | (+4, 0, −4) |

- **Sea and ridge are read from the coast camera**, not the street: the level street shows no water (see `docs/LANDSCAPE.md`). The patch is far water just under the far coast, the nearest equivalent of the concept's patch. Near water seen from above is deeper, about (101, 125, 161).
- **Highlights and shadows:** over the street, reverse, roof, coast and 60 m frames the brightest pixel is 249 and no pixel reaches 250; under 0.02% of pixels are at 8 or below.
- **Patch positions** are fixed uv points for this sample's composition (`STREET` and `COAST` in `patches.py`). When the street's content moves, the positions need to be re-picked.
- The targets are the brief's. Measuring the concept frame itself at the brief's positions with this tool gives plaster (226, 212, 204) and road (189, 160, 138); the brief's numbers were kept as the target.

## Repeating the calibration
Light adds, so the sun and the sky are rendered separately and solved by least squares per channel.

```
python tools/lookdev/render.py <slice> <dir> --mode look --cams street --pass sun --width 480 --samples 24
python tools/lookdev/render.py <slice> <dir> --mode look --cams street --pass sky --width 480 --samples 24
python tools/lookdev/calibrate.py <dir>            # prints sun strength, sun colour and ambient tint for grade.LIGHT
python tools/lookdev/patches.py <frame.png>        # street patches against the targets
python tools/lookdev/patches.py <coast frame.png> --set coast
```

The solve depends on the wall and road albedos. If those materials change, run it again; the sky colours do not need to change.
