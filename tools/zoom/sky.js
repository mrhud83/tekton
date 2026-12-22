// The sky over the island: where the sun and moon stand at each hour, what colour their light and the air are, the long
// shadows of the hills, cloud, birds and smoke. Everything under it is lit by TEKTON_LIGHT and by nothing else.
//   TEKTON_LIGHT = { hour, sunDir [east, up, north] toward the sun or the moon, sun, sky, ground, night 0..1, fog: { colour, density } }
//   TEKTON_LIGHT.set(hour) glides there, .jump(hour) is there at once; ?hour= opens at one. docs/ZOOM.md
(() => {
  'use strict';
  const RAD = Math.PI / 180, clamp = (a, b, x) => Math.max(a, Math.min(b, x)), step = (a, b, x) => { const t = clamp(0, 1, (x - a) / (b - a)); return t * t * (3 - 2 * t); };
  const LAT = 28 * RAD, NOON = 12.5, SUN = -11 * RAD, MOON = 20 * RAD, MOON_HIGH = 20;      // an island of the warm sea, late in its year; the moon three days from full
  const body = (hour, dec, high) => { const H = (hour - high) * 15 * RAD, up = Math.sin(LAT) * Math.sin(dec) + Math.cos(LAT) * Math.cos(dec) * Math.cos(H); return [-Math.cos(dec) * Math.sin(H), up, Math.cos(LAT) * Math.sin(dec) - Math.sin(LAT) * Math.cos(dec) * Math.cos(H)]; };
  const ramp = (t, x) => { if (x <= t[0][0]) return t[0][1]; for (let i = 1; i < t.length; i++) if (x <= t[i][0]) { const k = (x - t[i - 1][0]) / (t[i][0] - t[i - 1][0]); return t[i][1].map((b, j) => t[i - 1][1][j] + (b - t[i - 1][1][j]) * k); } return t[t.length - 1][1]; };
  // by how high the sun stands, in degrees: its own light, the light of the whole sky, the sky overhead and at its rim, the glow about the sun
  const T = {
    sun: [[-1.5, [0, 0, 0]], [0, [0.95, 0.30, 0.09]], [3, [2.0, 0.92, 0.36]], [8, [2.8, 1.62, 0.80]], [16, [2.9, 2.0, 1.22]], [25, [2.85, 2.2, 1.5]], [38, [2.15, 1.82, 1.36]], [51, [1.78, 1.60, 1.30]], [70, [1.7, 1.56, 1.3]]],      // the eye closes as the sun climbs: flat ground is much the same brightness all day
    sky: [[-18, [0.030, 0.040, 0.085]], [-10, [0.055, 0.062, 0.135]], [-5, [0.150, 0.122, 0.250]], [-1, [0.245, 0.205, 0.350]], [3, [0.27, 0.29, 0.44]], [10, [0.30, 0.36, 0.50]], [25, [0.34, 0.41, 0.52]], [60, [0.34, 0.42, 0.52]]],
    zenith: [[-18, [0.0035, 0.006, 0.016]], [-9, [0.012, 0.016, 0.045]], [-5, [0.034, 0.038, 0.115]], [0, [0.070, 0.115, 0.300]], [10, [0.090, 0.185, 0.395]], [30, [0.105, 0.205, 0.395]]],
    rim: [[-18, [0.010, 0.014, 0.028]], [-9, [0.050, 0.040, 0.085]], [-5, [0.230, 0.135, 0.200]], [0, [0.560, 0.380, 0.300]], [10, [0.520, 0.500, 0.480]], [30, [0.47, 0.50, 0.52]]],
    glow: [[-14, [0, 0, 0]], [-6, [0.50, 0.17, 0.10]], [0, [1.0, 0.52, 0.22]], [10, [0.90, 0.62, 0.38]], [30, [0.70, 0.56, 0.40]]],
    after: [[-13, [0, 0, 0]], [-6, [0.200, 0.095, 0.130]], [-2, [0.400, 0.190, 0.150]], [1.5, [0.240, 0.130, 0.080]], [6, [0, 0, 0]]],      // the bright rim of the sky as a soft light of its own, from where the sun went down or will come up
  };
  const at = hour => {
    const s = body(hour, SUN, NOON), m = body(hour, MOON, MOON_HIGH), e = Math.asin(s[1]) / RAD, night = step(-2, -10, e), moonUp = step(1, 9, Math.asin(m[1]) / RAD);
    const sun = ramp(T.sun, e), moon = [0.34, 0.43, 0.66].map(c => c * night * moonUp), day = e > -1.5, key = day ? s : m[1] > 0.02 ? m : [0.0995, 0.995, 0], light = day ? sun : moon, sky = ramp(T.sky, e).map((c, i) => c + [0.006, 0.008, 0.014][i] * night * moonUp);
    const up = Math.max(0, key[1]), ground = light.map((c, i) => (c * up * 0.10 + sky[i] * 0.30) * [1, 0.9, 0.74][i]), rim = ramp(T.rim, e), morning = hour < NOON;
    const mist = morning ? step(-5, 1, e) * step(24, 9, e) : 0.22 * step(5, -4, e) * step(-16, -8, e) + 0.12 * night;      // it lies in the hollows at dawn and is burnt off by mid morning; a little comes back at dusk
    const thick = 0.62 + 0.75 * step(22, 3, e) * step(-12, -3, e) + 0.35 * step(-3, -9, e);
    return { hour, sunDir: key, sun: light, sky, ground, night, fog: { colour: rim.map((c, i) => c * 0.75 + sky[i] * 0.5), density: thick }, sunAt: s, moonAt: m, height: e, zenith: ramp(T.zenith, e), rim, glow: ramp(T.glow, e), after: ramp(T.after, e), mist, lamps: step(3.5, -5, e), moon: night * moonUp };
  };
  const q = new URLSearchParams(location.search), L = window.TEKTON_LIGHT = { want: null, moved: 0 };
  const put = hour => { hour = ((hour % 24) + 24) % 24; const old = L.sunDir; Object.assign(L, at(hour)); if (!old || old[0] * L.sunDir[0] + old[1] * L.sunDir[1] + old[2] * L.sunDir[2] < 0.99996) L.moved++; };
  L.jump = hour => { L.want = null; put(+hour); L.now = true; }; L.set = hour => { L.want = ((+hour % 24) + 24) % 24; };
  // the hours go by at the clock's own pace unless asked to stand (?hour=, or a call); a glide takes the short way round in a few seconds
  L.step = dt => { if (L.want !== null) { let d = L.want - L.hour; if (d > 12) d -= 24; if (d < -12) d += 24; const go = Math.sign(d) * Math.min(Math.abs(d), dt * Math.max(1.2, Math.abs(d) * 0.9)); put(L.hour + go); if (Math.abs(d) < 1e-3) L.want = null; } else if (L.runs) put(L.hour + dt * L.runs / 3600); };
  L.at = at; L.runs = q.has('clock') ? +(q.get('clock') || 60) : 0;      // ?clock=600 runs the day at 600 times its pace
  put(q.has('hour') ? +q.get('hour') : 8.35);      // the morning the street level was lit for

  // ---------- what the hills keep the low sun and moon from: how high the land stands against the sky, four ways round ----------
  // The ways are those the sun rises and sets by; the light in between is too high for any hill here to matter.
  const WAYS = [6.95, 7.75, 17.25, 18.05].map(h => { const s = body(h, SUN, NOON), l = Math.hypot(s[0], s[2]); return [s[0] / l, s[2] / l]; });
  const S = window.TEKTON_SKY = { ways: WAYS, cloudBase: 520 };
  S.horizon = (g, wide, sample, n = g.n >> 1) => {
    const o = new Uint8Array(n * n * 4), st = 2 * g.half / n;
    for (let j = 0; j < n; j++) for (let i = 0; i < n; i++) { const x = g.x - g.half + (i + 0.5) * st, y = g.y + g.half - (j + 0.5) * st, h0 = Math.max(0, sample(g, x, y)), k = (j * n + i) * 4, room = g.half - Math.max(Math.abs(x - g.x), Math.abs(y - g.y));
      for (let w = 0; w < 4; w++) { const [dx, dy] = WAYS[w]; let t = 0; for (let d = st * 1.2; d < 13000; d *= 1.34) { const px = x + dx * d, py = y + dy * d, G = d < room - st ? g : wide; if (G === wide && (Math.abs(px - wide.x) > wide.half || Math.abs(py - wide.y) > wide.half)) break; const s = (sample(G, px, py) - h0) / d; if (s > t) t = s; } o[k + w] = Math.min(255, Math.sqrt(t / 2) * 255 + 0.5); } }
    return [n, o];
  };
  // how much each of the four ways counts for the light as it stands now
  const lean = d => { const l = Math.hypot(d[0], d[2]) || 1, a = [d[0] / l, d[2] / l], w = WAYS.map(v => Math.max(0, v[0] * a[0] + v[1] * a[1] - 0.80) ** 2 + 1e-5), s = w[0] + w[1] + w[2] + w[3]; return w.map(v => v / s); };

  // ---------- what every shader is told ----------
  const PEN = { sun: [2.35, 2.05, 1.62], sky: [0.34, 0.42, 0.52] };      // the chart's own light
  S.uniforms = (far, pen, time, surfaces) => { const chart = clamp(0, 1, (far - 0.62) / 0.38);      // the hour's light holds until the pen takes over, high up
    const low = step(14, 1, L.height) * (1 - L.night), ink = [1 + 0.06 * low - 0.36 * L.night, 1 - 0.07 * low - 0.50 * L.night, 1 - 0.20 * low - 0.68 * L.night];      // the chart keeps the hour: warm paper at dawn and dusk, lamplight at night
    const m = (a, b) => a.map((x, i) => x * (1 - chart) + b[i] * ink[i] * chart), k = 1 - chart, dir = L.sunDir.map((x, i) => x * (1 - chart) + pen[i] * chart), dl = Math.hypot(...dir), d = dir.map(v => v / dl), wind = [time * 5.2, time * 2.1];
    return { uSun: d, uSunC: m(L.sun, PEN.sun), uSkyC: m(L.sky, PEN.sky), uGndC: m(L.ground, [0.06, 0.06, 0.05]), uChart: chart, uSunAt: L.sunAt, uMoonAt: L.moonAt, uSkyZ: L.zenith, uSkyH: L.rim, uGlowC: L.glow, uRim: L.after.map(c => c * k),
      uFog: [...L.fog.colour, L.fog.density], uHour: [L.night * k, L.lamps * k, L.mist * k, k], uWind: [wind[0], wind[1], 0.585, time], uHz: lean(d), uKeyTan: d[1] / Math.max(1e-3, Math.hypot(d[0], d[2])), uSurfOn: surfaces ? 1 : 0 };
  };

  // ---------- each frame ----------
  let seen = -1, then = null, wait = 0;
  S.before = (time, street) => { const dt = then === null ? 0 : clamp(0, 0.1, time - then); then = time; L.step(dt); if (!street || !street.sunTo) return;
    wait--; if (seen !== L.moved && (wait <= 0 || L.now)) { street.sunTo(L.sunDir); seen = L.moved; wait = 3; L.now = false; S.casts = (S.casts || 0) + 1; } };      // the shadows are drawn again only when the light has moved, and then at most every third frame
  // cloud goes on last, over land, roofs and sea, and behind whatever hill stands higher
  S.after = (gl, use, v, cloud, none, count) => { if (v.drawn >= 1) return; const blend = gl.isEnabled(gl.BLEND); gl.enable(gl.BLEND); gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA); gl.depthMask(false);
    use(cloud, { uFlip: v.eye[1] > 605 ? 0 : 1 }); gl.bindVertexArray(none); gl.drawArrays(gl.TRIANGLES, 0, 60); count(20); gl.depthMask(true); if (!blend) gl.disable(gl.BLEND); };

  // ---------- the words every shader shares (put into shaders.js after its noise) ----------
  window.SKY_GLSL = `
uniform vec3 uSun, uSunC, uSkyC, uGndC, uSunAt, uMoonAt, uSkyZ, uSkyH, uGlowC, uRim; uniform vec4 uFog, uHour, uWind, uHz;      // uHour: night, lamps, ground mist, living (0 on the chart). uWind: how far the cloud has gone, its cover, time
uniform float uChart, uAir, uKeyTan, uSurfOn;
uniform sampler2D uS0, uS1; uniform highp sampler2DShadow uShadeN, uShadeF; uniform mat4 uLitN, uLitF; uniform float uHasN;
const float CLOUD_Y = 520.;
// cloud: one drifting field, read by the ground for its shadow and by the cloud itself for its body
float cover(vec2 p) { vec2 w = p - uWind.xy; float a = soft(w / 9000. + 3.) * .55 + soft(w / 3400. + 7.) * .30 + fb(w / 1500.) * .15; return smoothstep(uWind.z, uWind.z + .15, a); }
float cloudShade(vec3 p) { if (uHour.w <= 0. || uSun.y < .03) return 1.; return 1. - uHour.w * .80 * cover(p.xz + uSun.xz / max(uSun.y, .12) * (CLOUD_Y - p.y)); }
// the hills' own long shadows
float hillShade(vec2 p) { vec2 u0 = uvOf(uL0, p); vec4 h = texture(uS0, u0); float w1 = in1(p); if (w1 > 0.) h = mix(h, texture(uS1, uvOf(uL1, p)), w1); return smoothstep(-.012, .030, uKeyTan - dot(h * h * 2., uHz)); }
float mapped(highp sampler2DShadow m, vec3 q, float px) { float s = 0.; s += texture(m, vec3(q.xy + vec2(-.6, -.25) * px, q.z)); s += texture(m, vec3(q.xy + vec2(.25, -.6) * px, q.z)); s += texture(m, vec3(q.xy + vec2(.6, .25) * px, q.z)); s += texture(m, vec3(q.xy + vec2(-.25, .6) * px, q.z)); return s * .25; }
// how much of the sun or moon reaches a place: houses and trees, hills, cloud
float shaded(vec3 p) {
  if (uChart >= 1.) return 1.; float s = 1.; vec3 f = (uLitF * vec4(p, 1.)).xyz, n = (uLitN * vec4(p, 1.)).xyz; float a = smoothstep(.5, .42, max(abs(f.x - .5), abs(f.y - .5))) * step(f.z, 1.), b = uHasN * smoothstep(.5, .46, max(abs(n.x - .5), abs(n.y - .5)));
  if (a > 0. && b < 1.) s = mix(1., mapped(uShadeF, f - vec3(0., 0., .0011), 1.4 / 2048.), a); if (b > 0.) s = mix(s, mapped(uShadeN, n - vec3(0., 0., .0005), 1.1 / 2048.), b);
  return mix(s * hillShade(p.xz) * cloudShade(p), 1., uChart);
}
// the light of the sky and of the lit ground, and the rim of the sky where the sun has gone
vec3 ambient(vec3 n) { vec3 g = normalize(vec3(uSunAt.x, .22, uSunAt.z)); float r = .5 + .5 * dot(n, g); return uSkyC * (.55 + .45 * n.y) + uGndC * (.5 - .5 * n.y) + uRim * r * r; }
float hash2(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
// the air: thin overhead, thick along the ground, bright toward the sun. One law for every height, so nothing changes on the way down
vec3 heaven(vec3 d) {
  float h = max(d.y, 0.), day = smoothstep(-.10, .03, uSunAt.y); vec3 w = normalize(vec3(d.x, h, d.z)); float s = max(dot(w, uSunAt), 0.), side = max(dot(normalize(d.xz + 1e-5), normalize(uSunAt.xz)), 0.);
  vec3 c = mix(uSkyH, uSkyZ, 1. - exp(-h * 3.1)); c = mix(c, uGlowC, exp(-h * 7.) * (.18 + .55 * side * side) * smoothstep(-.26, -.02, uSunAt.y));
  return c + uGlowC * 1.4 * (pow(s, 10.) * .16 + pow(s, 220.) * .5) * day; }
vec3 skyAt(vec3 d) {
  vec3 c = heaven(d); if (d.y > .004) {
    float night = uHour.x; if (night > 0.) { vec2 g = d.xz / (d.y + .35) * 46.; vec2 i = floor(g), f = fract(g) - .5; float r = hash2(i), on = step(.93, r), big = fract(r * 71.); vec2 o = (vec2(fract(r * 13.7), fract(r * 5.3)) - .5) * .7; float st = on * smoothstep(.09 + .08 * big, 0., length(f - o)) * (.25 + .75 * big * big) * (.82 + .18 * sin(uTime * (2. + 5. * big) + r * 50.)); c += vec3(.75, .82, 1.) * mix(vec3(1., .85, .7), vec3(.8, .9, 1.), fract(r * 37.)) * st * night * smoothstep(.0, .22, d.y) * 1.3;
      float m = dot(d, uMoonAt), disc = smoothstep(.99992, .99996, m); c += vec3(.78, .84, .95) * (disc * (.82 + .18 * fb(d.xz * 40.)) * 1.5 + pow(max(m, 0.), 900.) * .10 + pow(max(m, 0.), 60.) * .018) * uHour.x * step(0., uMoonAt.y); }
    vec2 p = d.xz / (d.y + .10) + uWind.xy / 5200.; float a = soft(p * .21) * .55 + soft(p * vec2(.50, .62) + 3.) * .28 + fb(p * .9 + 7.) * .17, b = smoothstep(.50, .74, a) * smoothstep(.004, .10, d.y); float lit = soft((p - uSun.xz * .5) * .21) * .7 + .3 * a;
    vec3 top = uSunC * .30 + uSkyC * 1.1 + uRim * 1.3, under = uSkyC * .95 + uRim * .5; c = mix(c, mix(top, under, smoothstep(.42, .70, lit)), b * .72); }
  return c; }
vec3 air(vec3 c, vec3 p) {
  if (uAir <= 0.) return c; vec3 d = p - uEye; float L = length(d), H = 1100., k = d.y / H, e = abs(k) < 1e-3 ? 1. : (1. - exp(-k)) / k, t = L / 15500. * uFog.w * exp(-max(uEye.y, 0.) / H) * e; t += (1. - exp(-L / 900.)) * .05 * exp(-max(uEye.y, 0.) / 260.);
  d /= L; vec3 f = heaven(normalize(vec3(d.x, max(d.y, 0.) * .35 + .015, d.z))) * vec3(.92, .96, 1.02); c = mix(c, f, (1. - exp(-t)) * uAir);
  // mist lies in the hollows at first light: a low uneven sheet the roofs stand out of
  if (uHour.z > 0.) { vec2 w = p.xz + vec2(uTime * .5, uTime * .2); float top = 2. + 9. * smoothstep(.34, .74, soft(w / 1900. + 2.) * .6 + fb(w / 520.) * .4), lo = min(p.y, uEye.y), hi = max(p.y, uEye.y), in_ = clamp((top - lo) / max(hi - lo, .4), 0., 1.), path = min(L * in_, 420.);
    float m = 1. - exp(-path * uHour.z / 85.); c = mix(c, uFog.rgb * (1. + .5 * smoothstep(.0, .3, uSun.y) * dot(uSunC, vec3(.2))) , m * .80 * uAir); }
  return c; }
`;
})();
