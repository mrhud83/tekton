// A stand-in for the sky's clock, used only until sky.js brings the real one: the same shape, so nothing else need change.
// TEKTON_LIGHT = { hour, sunDir: [east, up, north] toward the sun or the moon, sun, sky, ground: [r, g, b], night: 0..1, fog: { colour, density }, set(hour) }
if (!window.TEKTON_LIGHT) window.TEKTON_LIGHT = (() => {
  'use strict';
  const near = window.TEKTON_NEAR, s0 = near ? near.sun : [0.5826, 0.4226, -0.6943], az0 = Math.atan2(s0[0], s0[2]), el0 = Math.asin(s0[1]), MORNING = 8, noon = Math.min(1.05, el0 / Math.sin(Math.PI * 2 / 12)), S = (a, b, x) => { const t = Math.max(0, Math.min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); }, mix = (a, b, t) => a.map((v, i) => v + (b[i] - v) * t);
  const L = { hour: MORNING, sunDir: [...s0], sun: [2.85, 2.20, 1.50], sky: [0.34, 0.41, 0.52], ground: [0.42, 0.33, 0.23], night: 0, fog: { colour: [0.47, 0.50, 0.52], density: 1 / 15500 } };
  L.set = hour => {
    hour = ((hour % 24) + 24) % 24; const e = noon * Math.sin(Math.PI * (hour - 6) / 12), day = S(-0.02, 0.10, e), high = S(el0 * 0.7, noon, e), low = S(el0, 0.04, e), night = S(0.05, -0.20, e), moon = S(-0.07, -0.24, e), dir = (az, el) => [Math.sin(az) * Math.cos(el), Math.sin(el), Math.cos(az) * Math.cos(el)];
    L.hour = hour; L.night = night; L.sunDir = e > -0.04 ? dir(az0 + (hour - MORNING) * Math.PI / 12, Math.max(0.03, e)) : dir(az0 + (((hour + 6) % 24) - 4) * Math.PI / 14, 0.32 + 0.38 * -e);
    const sun = mix(mix([2.85, 2.20, 1.50], [3.15, 2.80, 2.35], high), [2.30, 1.05, 0.42], low); L.sun = e > -0.04 ? sun.map(v => v * day) : [0.150, 0.200, 0.290].map(v => v * moon);
    L.sky = mix(mix(mix([0.34, 0.41, 0.52], [0.42, 0.50, 0.62], high), [0.22, 0.215, 0.27], low), [0.026, 0.038, 0.066], night); L.fog.colour = L.sky.map((v, i) => v * [1.38, 1.22, 1.0][i]); return L; };
  return L;
})();
