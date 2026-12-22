// The prototype's shaders. All colours are linear light until `film`.
window.SHADERS = (() => {
  const head = `#version 300 es
precision highp float; precision highp int; precision highp sampler2D; precision highp sampler2DShadow;
uniform mat4 uView; uniform vec3 uEye; uniform vec4 uPlace;      // flat, shear * lift, drawn, told
uniform vec4 uSheet;                                             // home px x, y; metres per px; Sref: screen px (of 1000) per sheet px
uniform vec2 uMid; uniform float uAcross, uTime, uSettle, uLost, uFray;
uniform mat3 uRay;      // the view's right, up and forward, opened to the screen's edges
vec3 rayAt(vec2 frag) { return uRay * vec3(frag * 2. - 1., 1.); }
vec2 seaAt(vec3 d) { return uEye.xz - d.xz * (uEye.y / min(d.y, -1e-6)); }
vec3 place(vec2 p, float h) { return vec3(p.x, h * (1. - uPlace.x), p.y + uPlace.y * h * uPlace.x); }
vec2 toSheet(vec2 p) { return uSheet.xy + vec2(p.x - uMid.x, uMid.y - p.y) / uSheet.z; }
`;
  // three nested squares of ground, eased into one another
  const levels = `
uniform vec3 uL0, uL1, uL2, uL3;      // centre and half size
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
uniform sampler2D uN0, uN1, uN2, uNoise, uFar, uMask, uLand, uWet, uPaper, uInk;
uniform vec2 uPx; uniform vec4 uHole;
uniform vec3 uGlowC, uSkyT, uDawn; uniform float uNight, uMorn;      // the street level's own: the hour's sun and sky against the morning's (view.js)
vec4 N(vec2 p) { return texture(uNoise, p); }
// the same noise never lines up with itself: turned and stretched between its two readings
float fb(vec2 p) { return N(p).r * .6 + N(mat2(.8, .6, -.6, .8) * p * 2.63 + .37).r * .4; }
float soft(vec2 p) { return textureLod(uNoise, p, 3.).r * .62 + textureLod(uNoise, mat2(.8, .6, -.6, .8) * p * 2.37 + .21, 2.5).r * .38; }      // broad shapes only, no ragged edge
float fine(vec2 p) { return N(p).g * .55 + N(mat2(.6, -.8, .8, .6) * p * 1.71 + .11).g * .45; }
vec3 lin(vec3 c) { return c * (c * (c * .305306011 + .682171111) + .012522878); }
// the staff's own light (staff.js): a fire carried by the eye, and strands of light sent out over the land
uniform vec4 uFire, uCast; const vec3 FIRE = vec3(2.75, 1.12, .34);      // where, how strong. from x, z; heading; seconds since, or -1
vec3 fireOn(vec3 p, vec3 n, float wrap) { if (uFire.w <= 0.) return vec3(0.); vec3 d = uFire.xyz - p; float r2 = dot(d, d); return FIRE * uFire.w * max(0., dot(n, d) / sqrt(r2) * (1. - wrap) + wrap) / (r2 * .62 + .55) * smoothstep(700., 90., r2); }
vec3 fireMist(vec3 p) { if (uFire.w <= 0.) return vec3(0.); vec3 d = p - uEye, f = uFire.xyz - uEye; float L = length(d); d /= L; float b = dot(d, f), h = sqrt(max(dot(f, f) - b * b, 0.) + .012); return FIRE * uFire.w * (atan((L - b) / h) + atan(b / h)) / h * (.00012 + .00042 * uNight); }
vec2 strandWay(float i) { float a = uCast.z + (i - 3.) * .165 + .07 * sin(i * 7.3 + 1.); return vec2(sin(a), cos(a)); }
float strandOff(float i, float r, float T) { return smoothstep(0., 34., r) * (sin(r * .046 - T * .58 + i * 2.1) * (2.4 + r * .070) + sin(r * .118 + T * .80 + i * 4.7) * (.5 + r * .018)); }
float strandOn(float i, float r, float T) { float f = 150. * (1. - exp(-T * (.62 + .05 * sin(i * 5.)))), b = max(0., T - 1.5) * 21.; return smoothstep(f + 4., f - 26., r) * mix(1., smoothstep(b - 16., b + 26., r), smoothstep(1.5, 2.4, T)) * (1. - smoothstep(4.6, 8., T)) * exp(-r / 150.) * (.70 + .30 * sin(i * 3.1 + 1.)); }
vec3 strandHue(float i, float r, float v) { vec3 c = mix(vec3(1., .74, .36), vec3(1., .82, .55), smoothstep(6., 70., r)); c = mix(c, vec3(.62, .80, .74), smoothstep(45., 130., r) * .60 + .30 * v * smoothstep(8., 40., r)); return mix(c, vec3(.90, .66, .62), (.5 + .5 * sin(i * 2.6)) * .30 * v); }
vec3 raysOn(vec3 p) { if (uCast.w < 0.) return vec3(0.); vec2 q = p.xz - uCast.xy; if (dot(q, q) > 19600.) return vec3(0.); vec3 s = vec3(0.); for (float i = 0.; i < 7.; i++) { vec2 d = strandWay(i); float r = dot(q, d); if (r < 0.) continue; float x = q.x * d.y - q.y * d.x - strandOff(i, r, uCast.w); s += strandHue(i, r, 0.) * strandOn(i, r, uCast.w) * exp(-x * x / (2.2 + r * .16)) * smoothstep(0., 5., r); } return s * mix(.55, .80, 1. - uNight); }
${window.SKY_GLSL}

struct Land { vec3 n; float shore, sun; };
Land land(vec2 p) {
  vec2 u0 = uvOf(uL0, p); vec4 a = texture(uN0, u0); float w1 = in1(p), w2 = in2(p);
  if (w1 > 0.) a = mix(a, texture(uN1, uvOf(uL1, p)), w1); if (w2 > 0.) { vec4 b = texture(uN2, uvOf(uL2, p)); b.a = mix(a.a, b.a, .3); a = mix(a, b, w2); }
  Land l; vec2 g = a.xy * 2. - 1.; l.n = vec3(g.x, sqrt(max(.02, 1. - dot(g, g))), g.y); l.shore = (a.z - .502) * 40.; l.sun = mix(1., a.a, uChart); return l;      // the pen's own shade; the living hills are shaded by the hour (sky.js)
}
vec3 groundColour(vec2 p, float h, Land l, out float rough) {
  float steep = 1. - l.n.y, big = fb(p / 5200.), mid = fb(p / 940. + 3.1), sm = fb(p / 170. + 7.7), near = smoothstep(2600., 500., uAcross);
  float t = mid * .6 + sm * .4;
  vec3 c = mix(vec3(.056, .080, .027), vec3(.128, .118, .054), smoothstep(.36, .66, t));                 // turf, lush to dry
  c = mix(c, vec3(.036, .056, .021), smoothstep(.52, .62, mid) * smoothstep(420., 120., h) * .75);
  c = mix(c, vec3(.105, .080, .050), smoothstep(150., 520., h + (big - .5) * 500. + (sm - .5) * 160.));  // heath on the high ground
  c = mix(c, vec3(.080, .066, .058), smoothstep(560., 860., h + (mid - .5) * 420.));                     // ash and clinker
  c = mix(c, vec3(.125, .068, .046), smoothstep(.55, .72, big) * smoothstep(420., 800., h) * .6);
  float rock = smoothstep(.13, .30, steep + (sm - .5) * .16) * (1. - .85 * smoothstep(1500., 900., length(p - uL2.xy)) * smoothstep(70., 30., h) * smoothstep(3., 9., h));
  c = mix(c, mix(vec3(.050, .046, .044), vec3(.115, .100, .088), sm * sm * 1.6), rock);
  // woods lie in drifts in the folds
  float w = smoothstep(.56, .66, fb(p / 1500. + 11.) * .62 + mid * .38) * smoothstep(420., 220., h) * smoothstep(8., 26., h) * (1. - rock); c = mix(c, vec3(.022, .042, .014) * (.6 + 1. * fine(p / 90.)), w * .9);
  // small fields round the village, grown from the lie of the land (village.js); then its tracks, its water and the shade of its trees
  vec2 cu = uvOf(uL3, p), cd = abs(cu - .5); float show = smoothstep(30000., 9000., uAcross), trod = 0.;
  if (max(cd.x, cd.y) < .499 && show > 0.) {
    vec4 f = texture(uLand, cu), wt = texture(uWet, cu); float g = f.y;
    vec3 crop = g < .5 ? mix(vec3(.066, .090, .030), vec3(.110, .118, .046), g * 2.) : mix(vec3(.142, .122, .054), vec3(.094, .070, .045), smoothstep(.60, .86, g)); crop *= .80 + .34 * sm + .10 * fine(p / 7.); crop *= 1. + (fract(g * 7.) - .5) * .10;
    c = mix(c, crop, f.x * .78 * show * (.72 + .28 * mid)); 
    vec3 wall = mix(vec3(.030, .040, .018), vec3(.100, .094, .082), smoothstep(.52, .60, fb(p / 260. + 5.))); c = mix(c, wall * (.7 + .6 * fine(p / 3.)), f.z * .82 * show * smoothstep(.22, .5, fb(p / 9.) + f.z * .25));
    c = mix(c, vec3(.040, .062, .022) * (.7 + .6 * fine(p / 6.)), smoothstep(.05, .6, wt.y) * .62 * show); trod = smoothstep(.10, .42, f.w + (fb(p / 11.) - .5) * .30 * smoothstep(.02, .1, f.w));
    c = mix(c, mix(vec3(.172, .142, .098), vec3(.225, .188, .134), fb(p / 9.)) * (.76 + .48 * fine(p / 3.1)), trod * .85 * show); 
    c = mix(c, vec3(.030, .062, .064) + vec3(.10, .12, .12) * smoothstep(.5, .75, fine(p / vec2(5., 3.) + vec2(uTime * .02, uTime * .05))) * .6, smoothstep(.30, .70, wt.x) * show); if (in2(p) < .5) c *= 1. - .42 * wt.z * show * uChart;
  }
  // between the houses: rough grass gone thin and dry where it is crossed, trodden earth, dug beds
  float in_ = in2(p); vec4 m = vec4(0);
  if (in_ > 0.) { vec2 u2 = uvOf(uL2, p); vec2 wp = p + (vec2(fb(p / 23.), fb(p / 23. + 9.)) - .5) * 3.; m = texture(uMask, u2); m.r = texture(uMask, uvOf(uL2, wp)).r; float home = smoothstep(80., 14., texture(uWet, cu).a * 382. + (fb(p / 70.) - .5) * 70.);      // the worn green about the houses reaches as far as they do, and no farther
    float dry = fb(p / 31. + 2.) * .6 + fb(p / 88. + 6.) * .4; c = mix(c, mix(vec3(.052, .064, .026), vec3(.120, .100, .056), smoothstep(.30, .62, dry)) * (.82 + .36 * fine(p / 11.)), home * .86);
    float lie = m.r + (fb(p / 13.) - .5) * .50 + (fine(p / 4.) - .5) * .26, earth = smoothstep(.16, .66, lie);
    vec3 dirt = mix(vec3(.112, .080, .050), vec3(.232, .186, .128), smoothstep(.40, 1.05, lie) * .75 + .25 * fb(p / 9.)) * (.72 + .56 * fine(p / 3.1));      // palest down the middle, where most feet go
    dirt = mix(dirt, vec3(.050, .042, .034), smoothstep(.60, .68, fb(p / 14. + 4.) * .7 + fine(p / 5.) * .3) * smoothstep(.45, .8, m.r) * .8);      // ruts that hold the rain
    c = mix(c, mix(c, vec3(.130, .110, .062), .6), smoothstep(-.05, .3, lie - .02) * step(.02, m.r) * in_ * .7); c = mix(c, dirt, earth * in_ * .85);
    vec3 dug = vec3(.066, .048, .033) * (.7 + .6 * fine(p / 1.7)), stub = mix(vec3(.140, .112, .056), vec3(.190, .156, .076), fb(p / 7. + 1.)) * (.8 + .4 * fine(p / 1.4)), green = mix(vec3(.040, .078, .026), vec3(.084, .110, .038), fb(p / 5. + 3.)) * (.7 + .8 * fine(p / 1.1));
    c = mix(c, mix(mix(dug, stub, smoothstep(.08, .30, m.a)), green, smoothstep(.46, .66, m.a + (fine(p / 1.3) - .5) * .2)), smoothstep(.25, .6, m.b + (fb(p / 3.) - .5) * .3) * in_ * .9);
    c *= 1. - mix(.40, .50, uChart) * m.g * in_; }
  // stem and clod, only where they can be seen
  if (near > 0.) { float g1 = fine(p / 1.9), g2 = N(p / .83 + fb(p / 6.) * .6).b, g3 = fb(p / 5.3); float turf = 1. - m.r; c *= mix(1., (.50 + .65 * g1 + .55 * g2 * turf) * (.78 + .44 * g3), near * .85); c = mix(c, c * vec3(1.12, .96, .80), near * smoothstep(.5, .7, g3) * .7); }
  float beach = smoothstep(4.5, .8, l.shore + (sm - .5) * 3.) * smoothstep(170., 70., texture(uFar, uvOf(uL0, p)).r * 14000.) * smoothstep(.22, .08, steep); c = mix(c, vec3(.060, .054, .050) * (.8 + .5 * sm), beach);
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

// the sea under the hour's sky: its own colour lit, the sky laid on it at a low angle, and the sun's or the moon's broken path
vec3 seaLit(vec3 alb, vec3 q, vec3 way) {
  vec2 p = q.xz; float t = uTime, vis = hillShade(p) * cloudShade(q), L = length(q - uEye), nearby = 1. - smoothstep(700., 4000., L), mid = 1. - smoothstep(5000., 26000., L);      // ripples only where the eye could tell them apart: farther off they are one sheen, never a sparkle
  vec3 n = normalize(vec3((fine(p / 23. + vec2(t * .020, t * .011)) - .5) * .9 * nearby + (fb(p / 150. + t * .004) - .5) * .6 * mid, 5., (fine(p / 23. + 5. - vec2(t * .013, t * .020)) - .5) * .9 * nearby + (fb(p / 150. + 9. - t * .003) - .5) * .6 * mid));
  vec3 r = reflect(way, n); r.y = abs(r.y); float fres = pow(1. - max(0., -way.y), 5.) * .75 + .03, g = max(dot(r, uSun), 0.);
  float swell = soft(p / 2600. + t * .002) * .6 + fb(p / 700. - t * .003) * .4, slick = smoothstep(.40, .62, swell);      // wind lanes and slicks: the sea is never one blue
  vec3 c = alb * mix(.82, 1.14, slick) * (uSkyC * 1.9 + uSunC * (.10 + .10 * max(uSun.y, 0.))) * mix(.62, 1., vis); c = mix(c, heaven(r) * .8, fres * uAir * mix(.8, 1.15, slick));
  return c + uSunC * (pow(g, mix(60., 520., nearby)) * mix(.5, 3.0, nearby) + pow(g, 70.) * .30 + pow(g, 12.) * .06) * vis * uAir * mix(.9, .30 + 1.4 * fine(p / 9. + vec2(t * .03, 0.)), nearby) * mix(.75, 1.2, slick);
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
// past the edge of the sheet: the skin frays, then there is only mist. Lost, the mist comes in over the chart itself
vec3 unmapped(vec3 c, vec2 s, vec2 at) {
  if (uPlace.z < .5) return c; vec2 q = abs(s - vec2(1200., 780.)) - vec2(1200., 780.); float d = length(max(q, 0.)) + min(0., max(q.x, q.y)); if (d < -420. || uFray <= 0. && d < -4.) return c;
  vec2 go = vec2(uTime * 1.1, uTime * .45); float bays = soft(s / 470. + 8.) * .62 + soft(s / 170. + 5.) * .38, tongues = fb(s / 60.) * .6 + fb(s / 19. + 3.) * .4; vec2 lay = s * vec2(.36, 1.) + vec2(0., (soft(s / 900.) - .5) * 60.); float slow = soft((lay + go) / 460. + 2.) * .62 + soft((lay - go * .7) / 170.) * .30 + soft((lay + go * .4) / 62.) * .08;
  // the edge is eaten in bays and tongues, never along a line; while the eye is far from it, it holds
  float e = d + uFray * (smoothstep(.30, .72, bays) * 250. - 20. + (tongues - .5) * 95.), torn = smoothstep(-2., 7., e + (fine(s / 7.) - .5) * 14.);
  vec3 m = mix(vec3(.385, .395, .370), vec3(.545, .548, .505), smoothstep(.25, .75, slow));
  c *= 1. - .34 * smoothstep(-34., 4., e) * (1. - torn) * (.35 + 1.1 * tongues) * uFray;      // browned where it gave way
  float veil = smoothstep(-210. - 160. * uLost, 60., e + (slow - .5) * 420.) * .80 * uFray; veil = max(veil, uLost * smoothstep(.10, 1.1, length((at - .5) * 1.5) + (slow - .5) * 1.6 + uLost * .40));
  return mix(c, m, max(torn, veil) * smoothstep(.5, .95, uPlace.z));
}
vec3 film(vec3 c, float drawn) { vec3 a = c * 1.42; a = a * (2.51 * a + .03) / (a * (2.43 * a + .59) + .14); c = mix(a, c, smoothstep(0., .75, drawn)); return pow(clamp(c, 0., 1.), vec3(1. / 2.2)); }
vec3 mist(vec3 c, vec2 p, float h) { return c; }      // the cloud is a thing of its own now, above the land (cloudF)
`;
  const landV = head + levels + ground + `
uniform vec4 uGrid;      // centre, half, points a side
out vec2 vP; out float vH;
void main() { int n = int(uGrid.w); vec2 p = uGrid.xy + (vec2(gl_VertexID % n, gl_VertexID / n) / float(n - 1) * 2. - 1.) * uGrid.z; float h = height(p); vP = p; vH = h; h = max(h, 0.);
  vec3 w = place(p, h); gl_Position = uView * vec4(w, 1.); vec4 near = uView * vec4(w + normalize(uEye - w) * h * .6 * uPlace.x, 1.); gl_Position.z = near.z / near.w * gl_Position.w; }`;
  const landF = head + levels + skin + `
in vec2 vP; in float vH; out vec4 o; uniform vec4 uNear;      // the door, and how far out the street level has its own ground
void main() {
  if (uNear.z > 0. && length(vP - uNear.xy) < uNear.z) discard;
  if (uHole.z > 0. && max(abs(vP.x - uHole.x), abs(vP.y - uHole.y)) < uHole.z) discard;
  Land l = land(vP); float far = texture(uFar, uvOf(uL0, vP)).r * 14000.; bool isLand = l.shore > 0.; vec2 frag = gl_FragCoord.xy * uPx;
  // the place on the sheet behind this pixel: the skin of the chart never slides with the hills
  vec2 s = toSheet(seaAt(rayAt(frag)));
  vec3 col, alb; float shade = 1.;
  if (isLand) {
    float r; alb = groundColour(vP, vH, l, r); vec3 n = l.n; float fineN = smoothstep(9000., 1500., uAcross);
    vec2 bump = vec2(fb(vP / 61.) - fb(vP / 61. + .045), fb(vP / 61. + 3.) - fb(vP / 61. + 3.045)); n = normalize(n + vec3(bump.x, 0., bump.y) * (.55 + 2.2 * r) * fineN);
    float near = smoothstep(900., 200., uAcross); if (near > 0.) { vec2 b2 = vec2(fine(vP / 2.7) - fine(vP / 2.7 + .012), fine(vP / 2.7 + 4.) - fine(vP / 2.7 + 4.012)); n = normalize(n + vec3(b2.x, 0., b2.y) * 1.7 * near); }
    if (uAir > 0.) { float far_ = smoothstep(500., 1800., length(vec3(vP.x, vH, vP.y) - uEye)) * smoothstep(30., 260., vH) * smoothstep(9000., 2500., uAcross); if (far_ > 0.) { vec2 w = vP / 640.; float e = .010; vec2 g1 = vec2(N(w).b - N(w + vec2(e, 0.)).b, N(w).b - N(w + vec2(0., e)).b), w2 = vP / 210. + 3.; vec2 g2 = vec2(N(w2).b - N(w2 + vec2(e, 0.)).b, N(w2).b - N(w2 + vec2(0., e)).b); n = normalize(n + vec3(g1.x, 0., g1.y) * 2.2 * far_ + vec3(g2.x, 0., g2.y) * 1.3 * far_); alb *= mix(1., .66 + .62 * N(vP / 330. + 1.).b, far_); } }
    float d = max(0., dot(n, uSun)) * min(l.sun, shaded(vec3(vP.x, vH, vP.y) + l.n * .5)); shade = clamp(max(0., dot(l.n, uSun)) * l.sun * 1.35, 0., 1.);
    col = alb * (uSunC * d + ambient(n) + raysOn(vec3(vP.x, vH, vP.y))); col = mist(col, vP, vH); if (uAir > 0.) col = air(col, vec3(vP.x, max(vH, 0.), vP.y));
  } else { alb = seaColour(vP, l.shore, far); vec3 q = vec3(vP.x, 0., vP.y); col = mix(seaLit(alb, q, normalize(q - uEye)), alb * (1.12 + .25 * l.sun), uChart); col = mist(col, vP, 0.); if (uAir > 0.) col = air(col, q); }
  float hz = smoothstep(3000., 30000., uAcross) * .10; col = mix(col, vec3(.40, .47, .52), hz);
  o = vec4(film(unmapped(picture(col, alb, isLand, max(vH, 0.), l.shore, shade, vP, s, far, frag), s, frag), uPlace.z), 1.);
}`;
  // everything that is not island: open sea, or bare skin
  const seaV = head + `void main() { gl_Position = vec4(vec2(gl_VertexID % 2, gl_VertexID / 2) * 4. - 1., 1., 1.); }`;
  const seaF = head + levels + skin + `
out vec4 o;
void main() { vec2 frag = gl_FragCoord.xy * uPx; vec3 ray = rayAt(frag), way = normalize(ray); vec2 p = seaAt(ray);
  float rise = way.y + uEye.y * 1.2e-6; if (rise > -.0004) { o = vec4(film(skyAt(way) + fireMist(uEye + way * 400.), 0.), 1.); return; }
  vec2 u = uvOf(uL0, p), d = max(abs(u - .5) - .5, 0.) * 2. * uL0.z; float far = min(14000., texture(uFar, clamp(u, .001, .999)).r * 14000. + length(d));
  vec3 alb = uPlace.z < 1. ? seaColour(p, -20., far) : vec3(.02), col = mix(seaLit(alb, vec3(p.x, 0., p.y), way), alb * 1.37, uChart); if (uPlace.z < 1.) col = mist(col, p, 0.); if (uAir > 0.) col = air(col, vec3(p.x, 0., p.y)); col = mix(col, vec3(.40, .47, .52), smoothstep(3000., 30000., uAcross) * .10);
  o = vec4(film(unmapped(picture(col, alb, false, 0., -20., 1., p, toSheet(p), far, frag), toSheet(p), frag), uPlace.z), 1.); }`;
  // ---- cloud: ten thin sheets one above another, so it has a lit top and a shaded underside and slides against the land as the eye moves.
  // It is the same drifting field the ground reads for its shadow (cover, in sky.js), so each cloud's shadow lies under it. ----
  const cloudV = head + levels + ground + `
uniform float uFlip; out vec3 vP; out float vT;
void main() { int s = gl_VertexID / 6, c = gl_VertexID % 6; if (uFlip > .5) s = 9 - s; vec2 q = vec2(c == 1 || c == 2 || c == 4 ? 1. : -1., c == 2 || c == 4 || c == 5 ? 1. : -1.);
  vT = float(s) / 9.; vP = vec3(uEye.x + q.x * 45000., 520. + vT * 170., uEye.z + q.y * 45000.); gl_Position = uView * vec4(place(vP.xz, vP.y), 1.); }`;
  const cloudF = head + levels + skin + `
in vec3 vP; in float vT; out vec4 o;
void main() { if (uHour.w <= 0.) discard; vec2 w = vP.xz - uWind.xy; float a = soft(w / 9000. + 3.) * .55 + soft(w / 3400. + 7.) * .30 + fb(w / 1500.) * .15, d = (a - uWind.z) / .15; if (d <= 0.) discard;
  float det = fb(w / 520. + vT * 1.7) * .6 + fine(w / 140. + vT * 3.) * .4 - .5, dens = smoothstep(0., .35, min(1., pow(d, .7)) - vT + det * .5) * smoothstep(-.06, .14, vT + det * .12 + .03);
  vec2 ws = w + normalize(uSun.xz + 1e-4) * 240.; float a2 = soft(ws / 9000. + 3.) * .55 + soft(ws / 3400. + 7.) * .30 + fb(ws / 1500.) * .15, lit = clamp(.30 + .78 * vT - (a2 - a) * 7. * (1. - uSun.y) + det * .25, 0., 1.);
  vec3 top = uSunC * .36 + uSkyC * 1.15 + uRim * 1.3, under = uSkyC * .78 + uGndC * .5 + uRim * .5, c = air(mix(under, top, lit), vP);
  float alpha = dens * .46 * smoothstep(6., 70., abs(vP.y - uEye.y)) * uHour.w * (1. - smoothstep(9000., 30000., length(vP.xz - uEye.xz)));
  o = vec4(film(c, uPlace.z), alpha); }`;
  // ---- the street level (street.js) ----
  const dither = `const vec3 LAMP = vec3(1.55, .62, .19);
float flame(vec2 p) { float t = uTime * .9 + fb(p / 90.) * 17.; return .90 + .10 * sin(t * 1.7) * sin(t * .73 + 1.) + .05 * sin(t * 4.1); }      // a fire indoors: slow, never even
float grain(vec2 p) { return fract(52.9829189 * fract(dot(floor(p), vec2(.06711056, .00583715)))); }
uniform float uShow; uniform highp sampler2DArray uSurf, uFace;
vec3 lay(float i, vec2 u, vec2 dx, vec2 dy) { vec3 c = textureGrad(uSurf, vec3(u, i), dx, dy).rgb; return c * c * (c * .30 + .70); }
vec3 facing(float i, vec2 u, vec2 dx, vec2 dy) { return vec3(textureGrad(uFace, vec3(u, i), dx, dy).xy * 2. - 1., 1.); }
`;
  // ---- the village from the air (village.js): the generator's far houses, with the street level's own surfaces and colours ----
  const roofV = head + levels + ground + `
layout(location=0) in vec4 aP; layout(location=1) in vec4 aN; layout(location=2) in vec4 aU; layout(location=3) in vec4 aW; uniform vec4 uAt;      // aP: place in units of uAt.w, material. aU: along the eave and up the courses (1/32), whose it is, kind
out vec3 vN, vP; out vec2 vU; out vec4 vW; flat out int vM; flat out vec2 vId;
void main() { vP = uAt.xyz + aP.xyz * uAt.w; vN = aN.xyz; vU = aU.xy / 32.; vW = aW; vM = int(aP.w + .5); vId = aU.zw; gl_Position = uView * vec4(place(vP.xz, vP.y), 1.); }`;
  const roofF = head + levels + skin + dither + `
in vec3 vN, vP; in vec2 vU; in vec4 vW; flat in int vM; flat in vec2 vId; out vec4 o; uniform float uRoof, uKeep;
const vec3 MEAN[12] = vec3[12](vec3(.547, .442, .304), vec3(.159, .132, .106), vec3(.277, .199, .104), vec3(.210, .176, .135), vec3(.114, .073, .045), vec3(.133, .138, .043), vec3(.102, .133, .028), vec3(.248, .164, .090), vec3(.262, .188, .117), vec3(.138, .107, .046), vec3(.156, .116, .075), vec3(.331, .222, .116));
vec3 scan(float i, vec2 u, vec2 dx, vec2 dy) { return uSurfOn < .5 ? MEAN[int(i)] : lay(i, u, dx, dy); }      // until the scans have come, each one's own mean
void main() { if (uKeep < 1. && grain(gl_FragCoord.xy) >= uKeep) discard;
  vec3 n = normalize(vN), n0 = n, c = vec3(.1); vec2 u = vU, dx = dFdx(u), dy = dFdy(u); float sky = .92, through = 0., lamp = 0.; float big = fb(vP.xz / 9. + vP.y / 7.), mid = fb(vec2(dot(vP.xz, vec2(.7, .7)), vP.y) / 2.3);
  if (vM >= 4 && vM <= 8) { u = vec2(dot(vP.xz, vec2(-n.z, n.x)), vP.y); dx = dFdx(u); dy = dFdy(u); sky = .58; }      // walls: metres along and up
  // the same words as the street level's own shader (nearF), so a house is one colour on the way down
  if (vM == 0) {      // thatch: each course its own strip of the scan
    float wv = (N(vec2(u.x / 5.3, u.y / 11.)).r - .5) * .9 + (N(vec2(u.x / 1.1, u.y / 7.) + .4).g - .5) * .30, k = floor(u.y + wv), f = u.y + wv - k, ragged = smoothstep(.35, .7, N(vec2(u.x / 2.7, k * .37)).r), h1 = fract(sin(k * 12.9898 + 3.) * 43758.5), h2 = fract(sin(k * 78.233) * 24634.6); vec2 q = vec2(u.x * .42 + h1 * 7. + (N(u / 3.).r - .5) * .1, .38 + f * .16 + h2 * .40), gx = vec2(dx.x * .42, dx.y * .16), gy = vec2(dy.x * .42, dy.y * .16); c = scan(2., q, gx, gy);
    float old = clamp(vW.z * 1.25, 0., 1.); c *= mix(vec3(.60, .57, .53), vec3(.36, .355, .36), old); c *= .90 + .20 * h1; c *= 1. - .42 * ragged * smoothstep(.66, 1., f); c = mix(c, c * vec3(1.3, 1.24, 1.12), smoothstep(.16, .0, f) * .3 * ragged); c *= mix(vec3(.74, .72, .70), vec3(1.22, 1.16, 1.06), smoothstep(.3, .7, fb(vP.xz / 5.7 + 6.))); c *= .62 + .76 * N(vec2(u.x * 1.9, u.y * .11) + h1).g; c *= mix(vec3(1.), vec3(.52, .47, .40), vW.y * .75);
    c *= mix(1., .62, smoothstep(.5, .75, N(vec2(u.x / 1.9, u.y / 19.) + .3).r)); float moss = smoothstep(.60 - .10 * old, .74 - .08 * old, fb(vP.xz / 3.1 + 2.) + .10 * vW.x) * (.35 + .65 * fine(vP.xz / .9)); c = mix(c, mix(vec3(.040, .058, .016), vec3(.150, .165, .056), fine(vP.xz / .53)), moss * .45); if (vW.y > .9) c = vec3(.135, .102, .062) * (.35 + 1.1 * N(vP.xz * 1.9 + vP.y * 3.).g);
    c *= .86 + .28 * fract(vId.x * .7548);      // no two roofs were cut from the same reed bed
  } else if (vM == 1) {      // split shakes and boards, silvered
    vec2 q = vec2(u.y * .37 + vW.x * 3.1, u.x * .8 + vW.x * 5.); vec2 gx = vec2(dx.y * .37, dx.x * .8), gy = vec2(dy.y * .37, dy.x * .8); q = q.yx; gx = gx.yx; gy = gy.yx; c = scan(3., q, gx, gy);
    c *= mix(vec3(.55, .50, .44), vec3(1.02, .97, .90), vW.x) * (.80 + .4 * big) * (.78 + .44 * fract(vId.x * .7548)); c = mix(c, vec3(.060, .076, .026) * (.6 + .8 * fine(vP.xz / .7)), smoothstep(.60, .74, fb(vP.xz / 2.7 + 5.)) * .75); c *= mix(1., .55, vW.y * .5);
  } else if (vM == 2 || vM == 3 || vM == 5) { vec2 q = (vM == 5 ? u : vP.xz) / 1.1 + vW.z * 5.; c = scan(1., q, dFdx(q), dFdy(q)) * (.52 + .42 * vW.z) * vec3(1.04, 1., .92); c = mix(c, vec3(.050, .066, .022), smoothstep(.55, .72, fb(vP.xz / 1.3)) * max(0., n.y) * .7); }
  else if (vM == 4) {      // earth and lime on stone
    float r = vW.x, damp = vW.y; vec2 q = u / 2.7; vec3 lime = scan(0., q, dx / 2.7, dy / 2.7); q = u / 3.9 + .37; vec3 daub = scan(11., q, dx / 3.9, dy / 3.9);
    float tone = vW.z; c = mix(lime, daub, clamp(.30 + (big - .5) * 2.4 + (tone > .96 ? .55 : tone * .3), 0., 1.)); c *= mix(vec3(1.), vec3(.86, .78, .66), tone * .8); c *= (.74 + .46 * mid) * .74;
    float st = smoothstep(.55, .75, r); if (r > .25) { vec3 bed = vec3(.052, .042, .032) * (.6 + .9 * fine(u / .4)); q = u / .9 + tone * 7.; vec3 rock = scan(1., q, dx / .9, dy / .9) * (.40 + .62 * tone) * mix(vec3(1.10, 1., .86), vec3(.93, .97, 1.), fract(tone * 7.31)); rock = mix(rock, vec3(.20, .20, .13), smoothstep(.56, .70, fb(vP.xz / 1.9 + vP.y)) * .35); c = mix(mix(c, bed, smoothstep(.25, .40, r)), rock, st); }
    c = mix(c, vec3(.120, .092, .058) * (.7 + .6 * mid), smoothstep(.25, 1., damp * (.55 + .9 * mid)) * .72);
  } else if (vM == 6 || vM == 7) { bool door = vM == 7; vec2 q = door ? u / 1.3 : u.yx / 1.5; vec2 gx = door ? dx / 1.3 : dx.yx / 1.5, gy = door ? dy / 1.3 : dy.yx / 1.5; c = scan(door ? 3. : 4., q, gx, gy) * (door ? vec3(.62, .52, .42) : vec3(1.)); c *= .72 + .56 * vW.z; c = mix(c, vec3(.13, .10, .066), vW.y * .35); }
  else if (vM == 8) { c = vec3(.020, .015, .011); sky *= .3; float h = hash2(vec2(vId.x, 7.)); lamp = step(h, uHour.y * 1.15 - .12) * (.72 + .28 * sin(uTime * (5. + 9. * h) + h * 40.) * sin(uTime * 2.3 + h * 9.)); }      // a door or window: dark by day, and by night the hearth within
  else if (vM == 9) c = vec3(.43, .375, .285) * (.75 + .4 * mid);
  else if (vM == 10) c = mix(vec3(.16, .125, .075), vec3(.30, .235, .135), vW.z + (mid - .5) * .6) * (.6 + .8 * N(vP.xz * 1.3).g);
  else if (vM == 11) c = vec3(.108, .086, .060) * (.7 + .6 * mid);
  else {      // leaf: light on top, dark within
    float k = smoothstep(500., 90., uAcross), seed = fract(vId.x * .61803), a = fine(vP.xz / 1.5 + vP.y / 1.1), b = fb(vP.xz / 40. + seed); c = mix(vec3(.040, .060, .020), vec3(.076, .090, .032), fract(seed * 7.7)); c = mix(c, vec3(.090, .098, .050), step(.5, vId.y) * (1. - step(1.5, vId.y)) * fract(seed * 3.1)); c *= (.62 + .85 * mix(.55, a, .3 + .7 * k)) * (.9 + .5 * b); sky = .45 + .5 * (1. - vW.y) ; through = .3; n = normalize(n + (vec3(a, b, N(vP.xz / 2.1).b) - .5) * .9 * k); }
  bool two = through > 0.; float d = dot(n, uSun); float lit = shaded(vP + n0 * (two ? .2 : .35)); float f = two ? max(0., d) * .75 + through * (.35 + .65 * max(0., -d)) : max(0., d);
  sky = mix(sky, .85, uChart); c = c * (uSunC * f * lit + ambient(n) * (.10 + 1.02 * sky * sky + .10 * sky) + fireOn(vP, n, .05) + raysOn(vP)) + vec3(2.6, 1.05, .30) * lamp;
  c = mist(c, vP.xz, vP.y); c = air(c, vP); o = vec4(film(c, uPlace.z), uRoof); }`;
  const nearV = head + `
layout(location=0) in vec4 aP; layout(location=1) in vec4 aN; layout(location=2) in vec2 aU; layout(location=3) in vec4 aW; uniform vec4 uAt;      // door x, height, z; unit
out vec3 vP, vN; out vec2 vU; out vec4 vW; out float vSky, vLamp; flat out int vM;
void main() { vP = uAt.xyz + aP.xyz * uAt.w; vN = aN.xyz; vSky = aN.w * .5 + .5; vU = aU / 180.; vW = aW; int mw = int(aP.w + .5); vM = mw & 15; vLamp = float(mw >> 4) / 255.; gl_Position = uView * vec4(vP, 1.); }`;
  const nearF = head + levels + skin + dither + `
in vec3 vP, vN; in vec2 vU; in vec4 vW; in float vSky, vLamp; flat in int vM; out vec4 o; uniform vec4 uAt;
void main() {
  if (uShow < 1. && grain(gl_FragCoord.xy) < 1. - uShow) discard;
  vec3 n = normalize(vN), N0 = n, px = dFdx(vP), py = dFdy(vP), c = vec3(.1); vec2 u = vU, dx = dFdx(u), dy = dFdy(u); float sky = vSky, back = vW.w, through = 0., rough = 1.; vec3 b = vec3(0., 0., 1.); vec2 bu = u, bx = dx, by = dy; float bl = -1., bs = 1.;
  float big = fb(vP.xz / 9. + vP.y / 7.), mid = fb(vec2(dot(vP.xz, vec2(.7, .7)), vP.y) / 2.3);
  if (vM == 0) {      // earth and lime on stone
    float r = vW.x, damp = vW.y; vec2 q = u / 2.7; vec3 lime = lay(0., q, dx / 2.7, dy / 2.7); q = u / 3.9 + .37; vec3 daub = lay(11., q, dx / 3.9, dy / 3.9);
    float tone = vW.z; c = mix(lime, daub, clamp(.30 + (big - .5) * 2.4 + (tone > .96 ? .55 : tone * .3), 0., 1.)); c *= mix(vec3(1.), vec3(.86, .78, .66), tone * .8); c *= (.74 + .46 * mid) * .74; bl = 11.; bu = u / 3.9 + .37; bx = dx / 3.9; by = dy / 3.9;
    float st = smoothstep(.55, .75, r); if (r > .25) { vec3 bed = vec3(.052, .042, .032) * (.6 + .9 * fine(u / .4)); q = u / .9 + tone * 7.; vec3 rock = lay(1., q, dx / .9, dy / .9) * (.40 + .62 * tone) * mix(vec3(1.10, 1., .86), vec3(.93, .97, 1.), fract(tone * 7.31)); rock = mix(rock, vec3(.20, .20, .13), smoothstep(.56, .70, fb(vP.xz / 1.9 + vP.y)) * .35); c = mix(mix(c, bed, smoothstep(.25, .40, r)), rock, st); bl = 1.; bu = q; bx = dx / .9; by = dy / .9; }
    c = mix(c, vec3(.120, .092, .058) * (.7 + .6 * mid), smoothstep(.25, 1., damp * (.55 + .9 * mid)) * .72);
  } else if (vM == 1) {      // thatch: each course its own strip of the scan
    float wv = (N(vec2(u.x / 5.3, u.y / 11.)).r - .5) * .9 + (N(vec2(u.x / 1.1, u.y / 7.) + .4).g - .5) * .30, k = floor(u.y + wv), f = u.y + wv - k, ragged = smoothstep(.35, .7, N(vec2(u.x / 2.7, k * .37)).r), h1 = fract(sin(k * 12.9898 + 3.) * 43758.5), h2 = fract(sin(k * 78.233) * 24634.6); vec2 q = vec2(u.x * .42 + h1 * 7. + (N(u / 3.).r - .5) * .1, .38 + f * .16 + h2 * .40), gx = vec2(dx.x * .42, dx.y * .16), gy = vec2(dy.x * .42, dy.y * .16); c = lay(2., q, gx, gy); bl = 2.; bu = q; bx = gx; by = gy; bs = 1.4;
    float old = clamp(vW.z * 1.25, 0., 1.); c *= mix(vec3(.60, .57, .53), vec3(.36, .355, .36), old); c *= .90 + .20 * h1; c *= 1. - .42 * ragged * smoothstep(.66, 1., f); c = mix(c, c * vec3(1.3, 1.24, 1.12), smoothstep(.16, .0, f) * .3 * ragged); c *= mix(vec3(.74, .72, .70), vec3(1.22, 1.16, 1.06), smoothstep(.3, .7, fb(vP.xz / 5.7 + 6.))); c *= .62 + .76 * N(vec2(u.x * 1.9, u.y * .11) + h1).g; c *= mix(vec3(1.), vec3(.52, .47, .40), vW.y * .75);
    c *= mix(1., .62, smoothstep(.5, .75, N(vec2(u.x / 1.9, u.y / 19.) + .3).r)); float moss = smoothstep(.60 - .10 * old, .74 - .08 * old, fb(vP.xz / 3.1 + 2.) + .10 * vW.x) * (.35 + .65 * fine(vP.xz / .9)); c = mix(c, mix(vec3(.040, .058, .016), vec3(.150, .165, .056), fine(vP.xz / .53)), moss * .45); if (vW.y > .9) c = vec3(.135, .102, .062) * (.35 + 1.1 * N(vP.xz * 1.9 + vP.y * 3.).g);
  } else if (vM == 2) { c = mix(vec3(.085, .066, .040), vec3(.29, .23, .135), vW.x) * mix(vec3(1.), vec3(.5, .49, .47), min(1., vW.z * 1.2)) * (.6 + .4 * vW.y); through = .25; }
  else if (vM == 3) {      // split shakes, silvered
    vec2 q = vec2(u.y * .37 + vW.x * 3.1, u.x * .8 + vW.x * 5.); vec2 gx = vec2(dx.y * .37, dx.x * .8), gy = vec2(dy.y * .37, dy.x * .8); q = q.yx; gx = gx.yx; gy = gy.yx; c = lay(3., q, gx, gy); bl = 3.; bu = q; bx = gx; by = gy;
    c *= mix(vec3(.55, .50, .44), vec3(1.42, 1.36, 1.26), vW.x) * (.80 + .4 * big); c = mix(c, vec3(.060, .076, .026) * (.6 + .8 * fine(vP.xz / .7)), smoothstep(.60, .74, fb(vP.xz / 2.7 + 5.)) * .75); c *= mix(1., .55, vW.y * .5); }
  else if (vM == 4 || vM == 15) { bool door = vM == 15; vec2 q = door ? u / 1.3 : u.yx / 1.5; vec2 gx = door ? dx / 1.3 : dx.yx / 1.5, gy = door ? dy / 1.3 : dy.yx / 1.5; bl = door ? 3. : 4.; c = lay(bl, q, gx, gy) * (door ? vec3(.62, .52, .42) : vec3(1.)); bu = q; bx = gx; by = gy; c *= .72 + .56 * vW.z; c = mix(c, vec3(.13, .10, .066), vW.y * .35); }
  else if (vM == 5) { c = mix(vec3(.16, .125, .075), vec3(.30, .235, .135), vW.z + (mid - .5) * .6) * (.6 + .8 * N(vec2(u.x * 1.3, u.y * .15)).g); }
  else if (vM == 6) { bl = 1.; bu = u / 1.1 + vW.z * 5.; bx = dx / 1.1; by = dy / 1.1; c = lay(1., bu, bx, by) * (.52 + .42 * vW.z) * vec3(1.04, 1., .92); c = mix(c, vec3(.050, .066, .022), smoothstep(.55, .72, fb(vP.xz / 1.3)) * max(0., n.y) * .7); }
  else if (vM == 7) { float t = vW.x; c = mix(vec3(.022, .040, .014), vec3(.070, .088, .032), t * .8 + .3 * (big - .3)); c = mix(c, vec3(.115, .092, .036), step(.88, vW.z) * .6); c *= .70 + .5 * vU.y; through = .34; }
  else if (vM == 8) { bl = 10.; bu = u / .9; bx = dx / .9; by = dy / .9; c = lay(10., bu, bx, by) * .85; c = mix(c, vec3(.050, .070, .020), smoothstep(.5, .7, mid) * .5 * smoothstep(3., .0, vP.y - uAt.y)); }
  else if (vM == 9) { c = vec3(.205, .098, .056) * (.65 + .7 * mid); c = mix(c, vec3(.09, .06, .04), smoothstep(.5, .8, big) * .4); }
  else if (vM == 10) c = vec3(.24, .165, .085) * (.4 + 1.1 * N(vP.xz * 1.7 + vP.y * vec2(5., 2.)).g);
  else if (vM == 11) c = vec3(.43, .375, .285) * (.75 + .4 * mid);
  else if (vM == 12) { c = vec3(.020, .015, .011); sky *= .3; }
  else if (vM == 13) { c = mix(vec3(.028, .042, .014), vec3(.076, .090, .032), vW.y); through = .3; }
  else if (vM == 14) { c = vW.x > .5 ? vec3(.62, .56, .40) : vec3(.42, .20, .30); through = .4; }
  float away = length(vP - uEye), close = smoothstep(26., 5., away);
  if (bl >= 0. && close > 0.) { b = facing(bl, bu, bx, by); vec3 r1 = cross(py, n), r2 = cross(n, px); vec3 T = r1 * bx.x + r2 * by.x, B = r1 * bx.y + r2 * by.y; float m = max(dot(T, T), dot(B, B)); if (m > 0.) { m = inversesqrt(m); n = normalize(n + (T * b.x + B * b.y) * m * bs * .9 * close); } }
  bool two = through > 0.; float d = dot(n, uSun); if (two) { if (dot(N0, uEye - vP) < 0.) { n = -n; d = -d; } }
  float lit = shaded(vP + N0 * (two ? 0. : .05)); float f = two ? max(0., d) * .75 + through * (.35 + .65 * max(0., -d)) : max(0., d);
  sky = mix(sky, .85, uChart); vec3 up = ambient(n) * (.10 + 1.02 * sky * sky + .10 * sky); c = c * (uSunC * f * lit + up + uSunC * vec3(.42, .33, .23) * back * (.10 + .90 * max(uSun.y, 0.)) + (vM == 12 ? vec3(0.) : LAMP * vLamp * vLamp * 2. * uNight * flame(vP.xz) + fireOn(vP, n, two ? .35 : .05) * (.35 + .65 * sky) + raysOn(vP) * smoothstep(9., 1., vP.y - uAt.y)));
  if (vM == 12 && uNight > 0.) c += vec3(1.30, .50, .135) * vLamp * uNight * flame(vP.xz) * (.13 + .62 * smoothstep(.34, .70, fb(vP.xz * .23 + vP.y * vec2(.21, .33))) + .45 * smoothstep(16., 40., length(vP - uEye)));
  o = vec4(film(air(mist(c, vP.xz, vP.y), vP), 0.), 1.); }`;
  const floorV = head + levels + ground + `
layout(location=0) in vec2 aR; uniform vec4 uAt; uniform vec2 uFloorIs; uniform sampler2D uFloor; out vec3 vP; out float vR;      // points a side, step
void main() { vec2 p = uAt.xz + aR; vR = length(aR); vec2 g = vec2(aR.x, -aR.y) / uFloorIs.y + (uFloorIs.x - 1.) * .5; ivec2 i = clamp(ivec2(g), ivec2(0), ivec2(uFloorIs.x) - 2); vec2 f = clamp(g - vec2(i), 0., 1.);
  float h = mix(mix(texelFetch(uFloor, i, 0).r, texelFetch(uFloor, i + ivec2(1, 0), 0).r, f.x), mix(texelFetch(uFloor, i + ivec2(0, 1), 0).r, texelFetch(uFloor, i + ivec2(1, 1), 0).r, f.x), f.y), k = smoothstep(46., 60., vR); if (k > 0.) h = mix(h, height(p), k); vP = vec3(p.x, h, p.y); gl_Position = uView * vec4(vP, 1.); }`;
  const floorF = head + levels + skin + dither + `
in vec3 vP; in float vR; out vec4 o; uniform vec4 uAt; uniform vec2 uFloorIs; uniform sampler2D uFloor, uMade, uGlow;
float lie(vec2 g) { ivec2 i = clamp(ivec2(g), ivec2(0), ivec2(uFloorIs.x) - 2); vec2 f = clamp(g - vec2(i), 0., 1.); f = f * f * (3. - 2. * f); return mix(mix(texelFetch(uFloor, i, 0).r, texelFetch(uFloor, i + ivec2(1, 0), 0).r, f.x), mix(texelFetch(uFloor, i + ivec2(0, 1), 0).r, texelFetch(uFloor, i + ivec2(1, 1), 0).r, f.x), f.y); }
void main() {
  if (uShow < 1. && grain(gl_FragCoord.xy) < 1. - uShow) discard;
  vec2 p = vP.xz, uv = (vec2(p.x - uAt.x, uAt.z - p.y) / uFloorIs.y + uFloorIs.x * .5) / uFloorIs.x; float edge = smoothstep(59., 44., vR), away = length(vP - uEye), k = edge * smoothstep(95., 22., away);
  Land l = land(p); float rough; vec3 c = groundColour(p, vP.y, l, rough); vec2 fg = uv * uFloorIs.x - .5; vec3 n = normalize(mix(l.n, normalize(vec3(lie(fg - vec2(1.2, 0.)) - lie(fg + vec2(1.2, 0.)), 2.4 * uFloorIs.y, lie(fg + vec2(0., 1.2)) - lie(fg - vec2(0., 1.2)))), edge)); vec4 w = texture(uMade, uv), g = texture(uGlow, uv); float sky = mix(.92, g.r, edge), back = g.g * edge;
  vec2 dx = dFdx(p), dy = dFdy(p);
  if (k > 0.) {      // the scans, each read at two sizes and turned, so none shows where it repeats
    mat2 T1 = mat2(.921, .389, -.389, .921), T2 = mat2(-.545, .839, -.839, -.545); float m1 = smoothstep(.40, .60, fb(p / 6.1)), m2 = fb(p / 2.9 + 4.), m3 = fb(p / 17. + 1.);
    #define TWO(i, s) mix(lay(i, T1 * p / s, T1 * dx / s, T1 * dy / s), lay(i, T2 * p / (s * 1.43) + .31, T2 * dx / (s * 1.43), T2 * dy / (s * 1.43)), m1)
    float track = smoothstep(.22, .62, w.x + (m2 - .5) * .55), green = smoothstep(.10, .50, g.b * 1.3 + w.y * .55 + (m2 - .5) * .5 - w.x * .45);
    vec3 earth = mix(TWO(7., 2.3), TWO(8., 1.9), smoothstep(.38, .62, m3 + (m2 - .5) * .5)) * .52, sward = mix(TWO(5., 2.1), TWO(6., 1.7), smoothstep(.40, .64, m3)) * vec3(.56, .52, .56), litter = TWO(9., 2.4) * .62;
    vec3 s = mix(earth, litter, smoothstep(.0, .5, green) * (1. - track * .7)); s = mix(s, sward, smoothstep(.35, .9, green) * (1. - track)); s *= .80 + .42 * fb(p / 3.7 + 8.); s = mix(s, s * vec3(1.16, 1.03, .84), smoothstep(.45, .7, m3)); 
    c = mix(c, s, k); vec3 b = mix(facing(7., T1 * p / 2.3, T1 * dx / 2.3, T1 * dy / 2.3), facing(5., T1 * p / 2.1, T1 * dx / 2.1, T1 * dy / 2.1), green); n = normalize(n + vec3(b.x, 0., -b.y) * .85 * smoothstep(20., 4., away) * edge); }
  float d = max(0., dot(n, uSun)) * shaded(vP + vec3(0., .06, 0.)); c = c * (uSunC * d + ambient(n) * (.10 + 1.02 * sky * sky + .10 * sky) * mix(1., 1.05, edge) + uSunC * vec3(.42, .33, .23) * back * (.10 + .90 * max(uSun.y, 0.)) + LAMP * g.a * g.a * 2. * edge * uNight * flame(p) + (fireOn(vP, n, .06) * (.35 + .65 * sky) + raysOn(vP)) * edge);
  o = vec4(film(air(mist(c, p, vP.y), vP), 0.), 1.); }`;
  const grassV = head + levels + skin + `
layout(location=0) in vec4 aB; layout(location=1) in vec3 aAt; layout(location=2) in vec3 aIs;      // aB: root x, z; side; height. aIs: size, tone, light
uniform vec4 uAt; uniform vec2 uThin; uniform float uTall; out vec3 vC;
void main() {
  vec3 at = uAt.xyz + aAt * uAt.w; float size = aIs.x / 10000., tone = aIs.y / 32767., sky = floor(aIs.z / 128.) / 255., pick = mod(aIs.z, 128.) / 127., t = aB.w, sd = fract(aB.x * 91.7 + aB.y * 47.3 + pick), away = distance(uEye, at);
  size *= uTall * (1. - smoothstep(uThin.y * .72, uThin.y, away)) * (.55 + .75 * sd); float a = pick * 6.283, ca = cos(a), sa = sin(a); vec2 r = mat2(ca, sa, -sa, ca) * aB.xy * (.6 + size * 2.2); vec2 out_ = normalize(r + vec2(.001, .002)); float bend = (.25 + .75 * sd) * size * .75, gust = (fb(at.xz / 21. + vec2(uTime * .035, uTime * .02)) - .5) * size * .9;
  vec3 p = at + vec3(r.x, -.02, r.y); p.xz += out_ * bend * t * t + vec2(.8, .5) * gust * t * t; p.y += size * t * (1. - .22 * t); vec3 to = normalize(uEye - p); vec2 across = normalize(vec2(-to.z, to.x) + out_ * .5); p.xz += across * aB.z * (.0035 + size * .017) * uThin.x * (1. - t * .8) * (1. + away * .045);
  float lit = shaded(at + vec3(0., .1 + size * t, 0.)); vec3 g = mix(vec3(.040, .054, .019), vec3(.112, .100, .046), smoothstep(.25, .85, tone * .55 + .6 * fb(at.xz / 13. + 2.) + (sd - .5) * .3)); g = mix(g, vec3(.215, .175, .098), step(.84, fract(sd * 7.3 + tone)) * .8); g *= .34 + .82 * t;
  float glow = pow(max(0., dot(-to, uSun)), 3.) * .9; vec3 c = g * (uSunC * lit * (.52 + .35 * t + glow * t) + ambient(vec3(0., 1., 0.)) * (.12 + .95 * sky * sky) + fireOn(p, vec3(0., 1., 0.), .55) * (.4 + .6 * t) + raysOn(p)); vC = air(c, p); gl_Position = uView * vec4(p, 1.); }`;
  const grassF = head + levels + skin + dither + `in vec3 vC; out vec4 o; void main() { if (uShow < 1. && grain(gl_FragCoord.xy) < 1. - uShow) discard; o = vec4(film(vC, 0.), 1.); }`;
  const shadeV = `#version 300 es
layout(location=0) in vec4 aP; uniform mat4 uView; uniform vec4 uAt; void main() { gl_Position = uView * vec4(uAt.xyz + aP.xyz * uAt.w, 1.); }`;
  const shadeF = `#version 300 es
precision mediump float; void main() {}`;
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
  return { parts: { head, levels, skin, dither }, cloudV, cloudF, nearV, nearF, floorV, floorF, grassV, grassF, shadeV, shadeF, landV, landF, seaV, seaF, roofV, roofF, inkV, inkF };
})();
