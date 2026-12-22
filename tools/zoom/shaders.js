// The prototype's shaders. All colours are linear light until `film`.
window.SHADERS = (() => {
  const head = `#version 300 es
precision highp float; precision highp int; precision highp sampler2D;
uniform mat4 uView; uniform vec3 uEye; uniform vec4 uPlace;      // flat, shear * lift, drawn, told
uniform vec4 uSheet;                                             // home px x, y; metres per px; Sref: screen px (of 1000) per sheet px
uniform vec2 uMid; uniform float uAcross, uTime, uSettle;
vec3 place(vec2 p, float h) { return vec3(p.x, h * (1. - uPlace.x), p.y + uPlace.y * h * uPlace.x); }
vec2 toSheet(vec2 p) { return uSheet.xy + vec2(p.x - uMid.x, uMid.y - p.y) / uSheet.z; }
`;
  // three nested squares of ground, eased into one another
  const levels = `
uniform vec3 uL0, uL1, uL2;      // centre and half size
float in1(vec2 p) { vec2 d = abs(p - uL1.xy) / uL1.z; return 1. - smoothstep(.86, .98, max(d.x, d.y)); }
float in2(vec2 p) { vec2 d = abs(p - uL2.xy) / uL2.z; return 1. - smoothstep(.80, .98, max(d.x, d.y)); }
vec2 uvOf(vec3 L, vec2 p) { return vec2(p.x - L.x, L.y - p.y) / L.z * .5 + .5; }
`;
  const ground = `
uniform sampler2D uH0, uH1, uH2;
float tap(sampler2D t, vec2 uv) { ivec2 n = textureSize(t, 0); vec2 g = clamp(uv, 0., 1.) * vec2(n - 1); ivec2 i = min(ivec2(g), n - 2); vec2 f = g - vec2(i);
  return mix(mix(texelFetch(t, i, 0).r, texelFetch(t, i + ivec2(1, 0), 0).r, f.x), mix(texelFetch(t, i + ivec2(0, 1), 0).r, texelFetch(t, i + ivec2(1, 1), 0).r, f.x), f.y); }
float height(vec2 p) { float h = tap(uH0, uvOf(uL0, p)), a = in1(p), b = in2(p); if (a > 0.) h = mix(h, tap(uH1, uvOf(uL1, p)), a); if (b > 0.) h = mix(h, tap(uH2, uvOf(uL2, p)), b); return h; }
`;
  const skin = `
uniform sampler2D uN0, uN1, uN2, uNoise, uFar, uMask, uPaper, uInk;
uniform vec2 uPx; uniform vec4 uHole;
const vec3 SUN = normalize(vec3(-.62, .60, .50));
vec4 N(vec2 p) { return texture(uNoise, p); }
// the same noise never lines up with itself: turned and stretched between its two readings
float fb(vec2 p) { return N(p).r * .6 + N(mat2(.8, .6, -.6, .8) * p * 2.63 + .37).r * .4; }
float soft(vec2 p) { return textureLod(uNoise, p, 3.).r * .62 + textureLod(uNoise, mat2(.8, .6, -.6, .8) * p * 2.37 + .21, 2.5).r * .38; }      // broad shapes only, no ragged edge
float fine(vec2 p) { return N(p).g * .55 + N(mat2(.6, -.8, .8, .6) * p * 1.71 + .11).g * .45; }
vec3 lin(vec3 c) { return c * (c * (c * .305306011 + .682171111) + .012522878); }

struct Land { vec3 n; float shore, sun; };
Land land(vec2 p) {
  vec2 u0 = uvOf(uL0, p); vec4 a = texture(uN0, u0); float w1 = in1(p), w2 = in2(p);
  if (w1 > 0.) a = mix(a, texture(uN1, uvOf(uL1, p)), w1); if (w2 > 0.) { vec4 b = texture(uN2, uvOf(uL2, p)); b.a = mix(a.a, b.a, .3); a = mix(a, b, w2); }
  Land l; vec2 g = a.xy * 2. - 1.; l.n = vec3(g.x, sqrt(max(.02, 1. - dot(g, g))), g.y); l.shore = (a.z - .502) * 40.; l.sun = a.a; return l;
}
// irregular plots: distance to the nearest edge, and which plot
vec2 hash2(vec2 p) { return fract(sin(vec2(dot(p, vec2(127.1, 311.7)), dot(p, vec2(269.5, 183.3)))) * 43758.5453); }
vec2 plots(vec2 p) { vec2 i = floor(p), f = p - i; float a = 9., b = 9., id = 0.;
  for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { vec2 g = vec2(x, y), o = hash2(i + g); float d = length(g + o * .9 - f); if (d < a) { b = a; a = d; id = o.x; } else if (d < b) b = d; }
  return vec2(b - a, id); }

vec3 groundColour(vec2 p, float h, Land l, out float rough) {
  float steep = 1. - l.n.y, big = fb(p / 5200.), mid = fb(p / 940. + 3.1), sm = fb(p / 170. + 7.7), near = smoothstep(2600., 500., uAcross);
  float t = mid * .6 + sm * .4;
  vec3 c = mix(vec3(.056, .080, .027), vec3(.128, .118, .054), smoothstep(.36, .66, t));                 // turf, lush to dry
  c = mix(c, vec3(.036, .056, .021), smoothstep(.52, .62, mid) * smoothstep(420., 120., h) * .75);
  c = mix(c, vec3(.105, .080, .050), smoothstep(150., 520., h + (big - .5) * 500. + (sm - .5) * 160.));  // heath on the high ground
  c = mix(c, vec3(.080, .066, .058), smoothstep(560., 860., h + (mid - .5) * 420.));                     // ash and clinker
  c = mix(c, vec3(.125, .068, .046), smoothstep(.55, .72, big) * smoothstep(420., 800., h) * .6);
  float rock = smoothstep(.13, .30, steep + (sm - .5) * .16);
  c = mix(c, mix(vec3(.050, .046, .044), vec3(.115, .100, .088), sm * sm * 1.6), rock);
  // woods lie in drifts in the folds
  float w = smoothstep(.56, .66, fb(p / 1500. + 11.) * .62 + mid * .38) * smoothstep(420., 220., h) * smoothstep(8., 26., h) * (1. - rock); c = mix(c, vec3(.022, .042, .014) * (.6 + 1. * fine(p / 90.)), w * .9);
  // worked land on gentle ground, thickest round the village
  float d = length(p - uL2.xy + (vec2(big, mid) - .5) * 900.); float worked = smoothstep(2300., 700., d) * smoothstep(.055, .025, steep) * (1. - w) * smoothstep(2., 6., h) * (1. - in2(p));
  if (worked > .01 && uAcross < 26000.) {
    vec2 q = p / 78. + (vec2(soft(p / 1900.), soft(p / 1900. + 5.)) - .5) * 9.; vec2 v = plots(q * vec2(1., .72)); float show = smoothstep(26000., 9000., uAcross);
    vec3 crop = mix(mix(vec3(.070, .095, .031), vec3(.155, .132, .058), smoothstep(.3, .7, v.y)), vec3(.082, .062, .040), smoothstep(.78, .84, v.y));
    c = mix(c, crop * (.82 + .36 * sm), worked * .72 * show); c = mix(c, vec3(.034, .042, .021), worked * show * smoothstep(.10, .02, v.x + (sm - .5) * .07) * smoothstep(.30, .55, mid * .5 + sm * .5) * .75);
  }
  // the village's own ground: trodden earth between the houses
  float in_ = in2(p); vec4 m = vec4(0);
  if (in_ > 0.) { vec2 wp = p + (vec2(fb(p / 23.), fb(p / 23. + 9.)) - .5) * 5.; m = texture(uMask, uvOf(uL2, wp)); 
    float earth = smoothstep(.20, .62, m.r + (fb(p / 13.) - .5) * .62 + (fine(p / 4.) - .5) * .22);
    vec3 dirt = mix(vec3(.105, .080, .054), vec3(.180, .146, .102), fb(p / 9.)) * (.72 + .56 * fine(p / 3.1));
    c = mix(c, dirt, earth * in_ * .92); c *= 1. - .45 * m.g * in_; }
  // stem and clod, only where they can be seen
  if (near > 0.) { float g1 = fine(p / 1.9), g2 = N(p / .83 + fb(p / 6.) * .6).b, g3 = fb(p / 5.3); float turf = 1. - m.r; c *= mix(1., (.50 + .65 * g1 + .55 * g2 * turf) * (.78 + .44 * g3), near * .85); c = mix(c, c * vec3(1.12, .96, .80), near * smoothstep(.5, .7, g3) * .7); }
  float beach = smoothstep(4.5, .8, l.shore + (sm - .5) * 3.) * smoothstep(.22, .08, steep); c = mix(c, vec3(.060, .054, .050) * (.8 + .5 * sm), beach);
  rough = rock; return c;
}

vec3 seaColour(vec2 p, float shore, float far) {
  float t = uTime * .35; float big = fb(p / 6100. + 2.), mid = fb(p / 1300. + vec2(t * .002, 0.)); float k = smoothstep(9000., 60., uAcross);
  vec3 c = mix(vec3(.010, .040, .056), vec3(.016, .058, .074), big * .7 + mid * .4);
  c = mix(c, vec3(.030, .110, .112), smoothstep(-19.5, -3., shore) * .85); c = mix(c, vec3(.070, .105, .085), smoothstep(-5., .2, shore) * .7);
  c += vec3(.030, .044, .050) * smoothstep(2600., 200., far) * (mid - .2) * .6;
  float sw = N(vec2(dot(p, vec2(.8, .6)) / 260., dot(p, vec2(-.6, .8)) / 720.) + vec2(t * .012, 0.)).r, sw2 = fine(p / 61. + vec2(t * .02, t * .013)); c *= 1. + (sw - .5) * .5 * k + (sw2 - .5) * .7 * smoothstep(3000., 200., uAcross);
  // the skin of light the wind lays on far water
  c += vec3(.045, .055, .060) * smoothstep(.50, .78, fb(p / vec2(9000., 3600.) + 4.)) * .55;
  float f = fine(p / 34. + vec2(t * .01, 0.)); float wash = smoothstep(-2.6 - 2. * f, -.2, shore) * smoothstep(.50, .72, f + .16 * sin(t * 1.3 + p.x / 45. + p.y / 60.)); c = mix(c, vec3(.50, .54, .53), wash * .55 * smoothstep(3200., 700., uAcross));
  c = mix(c, vec3(.34, .39, .39), smoothstep(-1.6, -.1, shore) * .45 * smoothstep(900., 3000., uAcross) * smoothstep(16000., 6000., uAcross)); return c;
}

float bell(float a, float b, float c, float d, float x) { return smoothstep(a, b, x) * (1. - smoothstep(c, d, x)); }

// ---- from here the picture is made: living, drying, drawn ----
vec3 paperAt(vec2 s) {
  vec3 c = lin(texture(uPaper, s / vec2(2400., 1560.)).rgb);
  // the skin's own grain, always about the same size on the screen: two sizes traded as you pass between them
  float e = log2(max(uSheet.w, .05)), f = fract(e), k = exp2(floor(e)); float g = mix(fine(s * k / 90.), fine(s * k * 2. / 90.), smoothstep(0., 1., f)), g2 = mix(fb(s * k / 300.), fb(s * k * 2. / 300.), smoothstep(0., 1., f));
  return c * (1. + (g - .5) * .11 + (g2 - .5) * .13);
}

vec3 picture(vec3 living, vec3 albedo, bool isLand, float h, float shore, float shade, vec2 plan, vec2 s, float far, vec2 frag) {
  float W = uPlace.z; vec4 ink = texture(uInk, frag); vec3 col = living; float e = log2(max(uSheet.w, .05)), kf = exp2(floor(e)), ff = smoothstep(0., 1., fract(e));
  float blot = soft(s / 78. + 1.7) * .72 + soft(s / 21. + 4.) * .20 + fb(s / 9.) * .08;
  if (W > 0.) {
    vec3 paper = paperAt(s); float order, a; vec3 wash;
    if (isLand) {
      order = .22 + .26 * smoothstep(60., 850., h) + .20 * (1. - shade) + (blot - .5) * .75;      // open lit ground dries first; colour lingers in the folds and on the mountain
      vec3 t = albedo / max(.02, dot(albedo, vec3(.33))); t = pow(clamp(t, .25, 2.2), vec3(.62)); vec3 pig = vec3(.80, .74, .56) * mix(vec3(1), t, .85); pig *= mix(1., .80, smoothstep(250., 900., h));
      float rest_ = mix(.86, .30, smoothstep(.25, 1., W)); rest_ = mix(rest_, .22, uSettle);
      wash = mix(vec3(1), mix(pig * mix(.55, 1.08, shade), vec3(.97, .90, .78), uSettle * .8), rest_ * (.72 + .56 * blot));
    } else {
      order = .50 - .46 * smoothstep(0., 8500., far) + (soft(s / 95. + 2.) * .75 + soft(s / 30.) * .25 - .5) * .52;      // the wet edge draws in toward the shore, in broad scallops
      float pool = exp(-far / 1500.) * .62 + exp(-far / 5200.) * .42; pool *= .45 + 1.1 * blot;
      wash = mix(vec3(1), vec3(.40, .60, .62), clamp(pool * mix(1.5, .62, smoothstep(.4, 1., W)), 0., .92));
      float still = 1. - smoothstep(.30, .95, W); wash = mix(wash, vec3(.42, .62, .66), still * .55 * smoothstep(12000., 1500., far));
    }
    order = clamp(order, 0.02, .70); a = smoothstep(order, order + .25, W * .98); 
    float tide = exp(-pow((W * .98 - order - .225) / .022, 2.)) * smoothstep(1., .8, W);                      // colour gathers where the wet edge last stood
    // first the light goes flat, then the colour thins and the skin shows through it
    if (!isLand) { living = mix(living, vec3(.075, .172, .195) * (.80 + .4 * blot), smoothstep(.0, .42, W) * .9); a = smoothstep(order - .04, order + .34, W * .98); }      // the sea pales to a wash before it goes
    vec3 flatc = mix(living, albedo * 1.15 + .012, .35); vec3 mid = mix(living, flatc, smoothstep(order - .22, order + .05, W));
    vec3 dry = paper * wash * (1. - tide * vec3(.15, .13, .11)); col = exp(mix(log(mid + .004), log(dry + .004), a)) - .004;
  }
  // ink: worn and unevenly loaded, sunk a little into the skin
  float wear = fb(s / 24.), gr = mix(fine(s * kf / 40.), fine(s * kf * 2. / 40.), ff); vec3 q = clamp(ink.rgb * (.70 + .46 * wear) * (.80 + .42 * gr), 0., 1.) * .95;
  col *= 1. - q.r * (1. - vec3(.030, .016, .008)); col = mix(col, col * vec3(.24, .045, .016), q.g); col = mix(col, col * vec3(.12, .17, .19), q.b);
  return col;
}
vec3 film(vec3 c, float drawn) { vec3 a = c * 1.42; a = a * (2.51 * a + .03) / (a * (2.43 * a + .59) + .14); c = mix(a, c, smoothstep(0., .75, drawn)); return pow(clamp(c, 0., 1.), vec3(1. / 2.2)); }
vec3 mist(vec3 c, vec2 p, float h) {
  float k = bell(900., 4200., 8500., 17000., uAcross); if (k <= 0.) return c; vec2 d = vec2(uTime * 3., uTime * 1.2);
  float m = smoothstep(.44, .78, soft((p + d) / 15000. + 6.) * .56 + soft((p + d * 1.6) / 4700.) * .28 + fb((p + d * 2.) / 2600.) * .16) * smoothstep(460., 40., h); return mix(c, vec3(.52, .57, .60), m * k * .62);
}
`;
  const landV = head + levels + ground + `
uniform vec4 uGrid;      // centre, half, points a side
out vec2 vP; out float vH;
void main() { int n = int(uGrid.w); vec2 p = uGrid.xy + (vec2(gl_VertexID % n, gl_VertexID / n) / float(n - 1) * 2. - 1.) * uGrid.z; float h = height(p); vP = p; vH = h; h = max(h, 0.);
  vec3 w = place(p, h); gl_Position = uView * vec4(w, 1.); vec4 near = uView * vec4(w + normalize(uEye - w) * h * .6 * uPlace.x, 1.); gl_Position.z = near.z / near.w * gl_Position.w; }`;
  const landF = head + levels + skin + `
in vec2 vP; in float vH; out vec4 o; uniform mat4 uBack;
void main() {
  if (uHole.z > 0. && max(abs(vP.x - uHole.x), abs(vP.y - uHole.y)) < uHole.z) discard;
  Land l = land(vP); float far = texture(uFar, uvOf(uL0, vP)).r * 14000.; bool isLand = l.shore > 0.; vec2 frag = gl_FragCoord.xy * uPx;
  // the place on the sheet behind this pixel: the skin of the chart never slides with the hills
  vec4 a = uBack * vec4(frag * 2. - 1., -1., 1.), b = uBack * vec4(frag * 2. - 1., 1., 1.); vec3 A = a.xyz / a.w, B = b.xyz / b.w; vec2 s = toSheet((A + (B - A) * (A.y / (A.y - B.y))).xz);
  vec3 col, alb; float shade = 1.;
  if (isLand) {
    float r; alb = groundColour(vP, vH, l, r); vec3 n = l.n; float fineN = smoothstep(9000., 1500., uAcross);
    vec2 bump = vec2(fb(vP / 61.) - fb(vP / 61. + .045), fb(vP / 61. + 3.) - fb(vP / 61. + 3.045)); n = normalize(n + vec3(bump.x, 0., bump.y) * (.55 + 2.2 * r) * fineN);
    float near = smoothstep(900., 200., uAcross); if (near > 0.) { vec2 b2 = vec2(fine(vP / 2.7) - fine(vP / 2.7 + .012), fine(vP / 2.7 + 4.) - fine(vP / 2.7 + 4.012)); n = normalize(n + vec3(b2.x, 0., b2.y) * 1.7 * near); }
    float d = max(0., dot(n, SUN)) * l.sun; shade = clamp(max(0., dot(l.n, SUN)) * l.sun * 1.35, 0., 1.);
    col = alb * (vec3(2.35, 2.05, 1.62) * d + vec3(.34, .42, .52) * (.55 + .45 * n.y)); col = mist(col, vP, vH);
  } else { alb = seaColour(vP, l.shore, far); col = alb * (1.12 + .25 * l.sun); col = mist(col, vP, 0.); }
  float hz = smoothstep(3000., 30000., uAcross) * .10; col = mix(col, vec3(.40, .47, .52), hz);
  o = vec4(film(picture(col, alb, isLand, max(vH, 0.), l.shore, shade, vP, s, far, frag), uPlace.z), 1.);
}`;
  // everything that is not island: open sea, or bare skin
  const seaV = head + `void main() { gl_Position = vec4(vec2(gl_VertexID % 2, gl_VertexID / 2) * 4. - 1., .99999, 1.); }`;
  const seaF = head + levels + skin + `
out vec4 o; uniform mat4 uBack;
void main() { vec2 frag = gl_FragCoord.xy * uPx; vec4 a = uBack * vec4(frag * 2. - 1., -1., 1.), b = uBack * vec4(frag * 2. - 1., 1., 1.); vec3 A = a.xyz / a.w, B = b.xyz / b.w; vec2 p = (A + (B - A) * (A.y / (A.y - B.y))).xz;
  vec2 u = uvOf(uL0, p), d = max(abs(u - .5) - .5, 0.) * 2. * uL0.z; float far = min(14000., texture(uFar, clamp(u, .001, .999)).r * 14000. + length(d));
  vec3 alb = uPlace.z < 1. ? seaColour(p, -20., far) : vec3(.02), col = alb * 1.37; if (uPlace.z < 1.) col = mist(col, p, 0.); col = mix(col, vec3(.40, .47, .52), smoothstep(3000., 30000., uAcross) * .10);
  o = vec4(film(picture(col, alb, false, 0., -20., 1., p, toSheet(p), far, frag), uPlace.z), 1.); }`;
  const roofV = head + levels + ground + `
layout(location=0) in vec3 aP; layout(location=1) in vec3 aN; layout(location=2) in vec4 aC; out vec3 vN, vP; out vec4 vC;
void main() { vP = aP; vN = aN; vC = aC; gl_Position = uView * vec4(place(aP.xz, aP.y), 1.); }`;
  const roofF = head + levels + skin + `
in vec3 vN, vP; in vec4 vC; out vec4 o; uniform mat4 uBack; uniform float uRoof;      // vC: across the slope m, down the slope m, seed, 0 wall 1 roof
void main() { vec3 n = normalize(vN); vec2 frag = gl_FragCoord.xy * uPx; float k = smoothstep(500., 90., uAcross); vec3 c;
  if (vC.w > .5) { float a = N(vec2(vC.x / 3.7, vC.y / 15.) + vC.z * 7.).g, b = N(vec2(vC.x / 1.3, vC.y / 6.) + vC.z * 3.).b, m = fb(vP.xz / 7. + vC.z * 9.);
    c = mix(vec3(.150, .118, .070), vec3(.082, .074, .062), smoothstep(.15, .8, fract(vC.z * 5.3))); c = mix(c, vec3(.200, .150, .078), step(.86, fract(vC.z * 9.1))); c = mix(c, c * vec3(.46, .62, .32), smoothstep(.40, .74, m + (vC.y - 3.) * .03) * .75); c *= mix(1., .42 + .75 * a + .55 * b, .35 + .65 * k);
    n = normalize(n + vec3(a - .5, 0., b - .5) * .8 * k); c *= mix(1., .7, smoothstep(.5, .0, vC.y)); }
  else { float st = fine(vP.xz / 2.1 + vP.y / 1.7), j = N(vec2(vC.x / 2.4, vP.y / 1.3)).b; c = vec3(.270, .225, .165) * (.45 + .6 * st + .45 * j); }
  float d = max(0., dot(n, SUN)); c = c * (vec3(2.35, 2.05, 1.62) * d + vec3(.34, .42, .52) * (.55 + .45 * n.y)); c = mist(c, vP.xz, vP.y);
  o = vec4(film(c, uPlace.z), uRoof); }`;
  // pen strokes: a line of stations opened out to either side
  const inkV = head + `
layout(location=0) in vec2 aMid; layout(location=1) in vec2 aHalf; layout(location=2) in vec4 aA; layout(location=3) in vec2 aB;      // aA: height, rise north, birth, lod; aB: ink, side
uniform vec4 uPen;      // scale of aMid, 1 for the home island, width factor, sheet px across a screen px
flat out int vInk; out float vA, vE; out float vW;
void main() { int code = int(aB.x + .5); vInk = code / 64; float a = float(code % 64) / 63.; vec2 mid = aMid * uPen.x; float w = uPen.z, S = uSheet.w, on;
  if (uPen.y > .5) {
    on = smoothstep(aA.z, aA.z + .035, uPlace.z * 1.04); float lod = aA.w; if (lod > .01) on *= smoothstep(lod * .72, lod * 1.25, S); if (lod < -.01) on *= smoothstep(-lod * 1.12, -lod * .78, S);
    on *= smoothstep(0., .3, 1. + uPlace.y * aA.y); vec2 p = uMid + vec2(mid.x, -mid.y) * uSheet.z; vec2 hw = aHalf * w * on; vW = length(hw) / uPen.w; hw *= max(1., .42 / max(vW, .05)); a *= clamp(vW / .42, 0., 1.);
    vec3 q = place(p, aA.x); q.xz += vec2(hw.x, -hw.y) * uSheet.z * aB.y; gl_Position = uView * vec4(q, 1.);
  } else {
    on = smoothstep(aA.z * .93, aA.z * .93 + .07, uPlace.w); if (vInk == 3) { a = on; w = 1.; on = 1.; }
    vec2 hw = aHalf * w * mix(.4, 1., on); vW = length(hw) / uPen.w; if (vInk != 3) { a *= on; hw *= max(1., .42 / max(vW, .05)); a *= clamp(vW / .42, 0., 1.); }
    vec2 s = mid + hw * aB.y; vec2 p = uMid + vec2(s.x - uSheet.x, uSheet.y - s.y) * uSheet.z; gl_Position = uView * vec4(p.x, 0., p.y, 1.);
  }
  gl_Position.z = 0.; vA = a; vE = aB.y; }`;
  const inkF = `#version 300 es
precision highp float; flat in int vInk; in float vA, vE, vW; out vec4 o;
void main() { if (vA < .004) discard; o = vInk == 3 ? vec4(0, 0, 0, vA) : vec4(vInk == 0 ? vA : 0., vInk == 1 ? vA : 0., vInk == 2 ? vA : 0., vA); }`;
  return { landV, landF, seaV, seaF, roofV, roofF, inkV, inkF };
})();
