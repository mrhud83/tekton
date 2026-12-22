// The first launch: smoke, and the island gathering in it while it is made.
// One fragment shader, written for this project. The smoke is a field bent through itself and carried slowly
// upward; it is lit from low on one side by comparing its thickness towards the light. The island is not drawn:
// it is where the smoke lies thicker and darker, so it has no edge. `made` (0..1) is the build's true progress
// and is the only thing that decides how much island there is. `open` (0..1) parts the smoke at the end.
(function () {
  'use strict';

  const VERT = 'attribute vec2 a; void main(){ gl_Position = vec4(a, 0., 1.); }';
  const FRAG = `
precision highp float;
uniform vec2 R;        // size in pixels
uniform float T;       // seconds
uniform float P;       // how much of the island is made, 0..1
uniform float O;       // how far the smoke has parted, 0..1
uniform float K;       // 1 = part as smoke does, 0 = plain fade (less motion)
uniform vec2 F;        // where the fire is behind the smoke, 0..1, y up
uniform float seed;
uniform sampler2D V;    // the view you are arriving at, whatever it is
uniform float M;       // how far the smoke has become that view, 0..1
uniform float I;        // how much of the island is let show: 1 in the making, 0 where there is only smoke

float hash(vec2 p){ p = fract(p * vec2(123.34, 456.21) + seed); p += dot(p, p + 45.32); return fract(p.x * p.y); }
vec2 grad(vec2 i){ float a = 6.2831853 * hash(i); return vec2(cos(a), sin(a)); }
// gradient noise: no lattice of values to show through
float gn(vec2 p){
  vec2 i = floor(p), f = fract(p), u = f*f*f*(f*(f*6.-15.)+10.);
  float a = dot(grad(i), f), b = dot(grad(i+vec2(1.,0.)), f-vec2(1.,0.));
  float c = dot(grad(i+vec2(0.,1.)), f-vec2(0.,1.)), d = dot(grad(i+vec2(1.,1.)), f-vec2(1.,1.));
  return mix(mix(a,b,u.x), mix(c,d,u.x), u.y);
}
float fbm(vec2 p){
  float v = 0., a = .5;
  for (int i = 0; i < 5; i++){ v += a * gn(p); p = mat2(1.62,-1.22,1.22,1.62) * p + 17.3; a *= .48; }
  return v;
}
// smoke: the field is bent by itself twice, and everything drifts up and a little aside
float smoke(vec2 p, float t){
  p.y -= t * .028; p.x += t * .006;
  vec2 q = vec2(fbm(p * .9 + vec2(0., t * .018)), fbm(p * .9 + vec2(5.2, 1.3) - vec2(t * .013, 0.)));
  vec2 r = vec2(fbm(p * 1.2 + 1.1 * q + vec2(1.7, 9.2) + t * .022), fbm(p * 1.2 + 1.1 * q + vec2(8.3, 2.8) - t * .017));
  return fbm(p + 1.35 * r);
}
float soft(float v, float w){ return smoothstep(-w, w, v); }

void main(){
  vec2 uv = gl_FragCoord.xy / R;
  float asp = R.x / R.y;
  vec2 p = vec2((uv.x - .5) * asp * 1.25, uv.y * .8) * 1.55;     // billows taller than wide: smoke rises
  float s = smoke(p, T);
  // thickness towards the low light (down and to the right): thinner that way means this smoke is lit
  vec2 L = normalize(vec2(.8, -.42));
  float s2 = smoke(p + L * .16, T);
  float dn = smoothstep(-.36, .42, s);
  float lit = smoothstep(0., 1., .5 + (s - s2) * 1.7);
  // a second, slower sheet that passes in front of everything
  float veil = smoothstep(-.12, .46, fbm(p * .62 + vec2(T * .011, -T * .02) + 31.));

  // dark at first, pale as the island nears being made; the foot of the picture stays darker
  float tone = smoothstep(0., 1., P) * mix(.42, 1., smoothstep(.12, .62, uv.y));
  vec3 shade = mix(vec3(.012, .012, .014), vec3(.40, .41, .41), tone);
  vec3 light = mix(vec3(.26, .19, .13), vec3(.83, .80, .73), tone);
  vec3 col = mix(shade, light, lit * (.25 + .6 * dn) + .12 * dn);
  col *= .74 + .26 * dn;

  // ---- the island, as thicker and darker smoke
  float sc = mix(1., 1.7, step(1., asp));
  float x = (uv.x - .5) * asp / sc - .02;
  float hz = mix(.47, .40, step(1., asp));
  float wob = s * .075 + (veil - .5) * .03;                       // its edges move with the smoke
  float y = (uv.y - hz) / sc + wob;
  float a1 = I * smoothstep(.06, .44, P), a2 = I * smoothstep(.30, .62, P), a3 = I * smoothstep(.48, .80, P);
  // the great mountain: long hollow flanks running out past the edges of sight, a blunt broken head
  float cx = min(1., abs(x) / (x < 0. ? .225 : .185));
  float cone = .29 * (exp(-cx * 2.3) - .1) / .9;
  cone -= max(0., cone - .15) * .78;                              // worn down: the head is broad, not a point
  cone -= .022 * exp(-pow((x - .008) / .026, 2.)) - .008 * exp(-pow((x + .05) / .02, 2.));
  cone += (.012 * gn(vec2(x * 13., 3.7)) + .005 * gn(vec2(x * 41., 1.2))) * (1. - cx);
  // nearer ground: low ridges of no two heights, in front of the mountain's foot
  float ridge = .05 * exp(-pow((x + .125) / .05, 2.)) + .03 * exp(-pow((x - .13) / .036, 2.)) + .018 * exp(-pow((x - .03) / .07, 2.))
              + (.008 + .012 * gn(vec2(x * 9., 8.1))) * smoothstep(.245, .17, abs(x + .012));
  float ground = smoothstep(-.05, .02, y);
  float far = soft(cone - y - .012, .04) * a1 * ground, near = soft(ridge - y - .006, .02) * a2 * ground;
  vec3 dark = vec3(.02, .023, .028);
  vec3 farc = mix(shade, dark, .72) * (.85 + .3 * dn);             // far things are paler: there is more smoke before them
  farc += light * .1 * smoothstep(-.02, .12, x) * smoothstep(.0, .2, cone - y);   // the flank that faces the light
  col = mix(col, farc, far * (.9 - .34 * veil));
  col = mix(col, mix(shade * .5, dark, .7), near * (.84 - .3 * veil));

  // ---- shore and sea: calmer and flatter than the air, paler where the water meets the land
  float below = smoothstep(.03, -.05, y);
  vec3 sea = mix(shade * .5 + vec3(.012, .016, .02), col, .36);
  col = mix(col, sea, below * a3 * .66);
  col += light * .1 * a3 * exp(-pow((y + .012) / .02, 2.)) * (.5 + dn) * smoothstep(.0, .25, abs(x) - .1 + .5 * (1. - near));

  // ---- the front sheet of smoke passes over land and sea alike
  col = mix(col, mix(shade, light, .35 + .4 * lit), veil * .42);

  // ---- a few hearths, last of all: small, steady, dimmed only by the smoke that crosses them
  vec3 fire = vec3(1., .56, .24);
  for (int i = 0; i < 4; i++){
    float fi = float(i);
    // set down by hand: no two the same way apart, at the same height or as bright
    vec3 h = i == 0 ? vec3(-.118, .016, .8) : i == 1 ? vec3(-.035, .006, 1.) : i == 2 ? vec3(.02, .024, .55) : vec3(.1, .01, .7);
    float on = I * smoothstep(.80 + fi * .035, .87 + fi * .035, P) * h.z;
    float d = length(vec2(x - h.x, (y - wob) - h.y));
    col += fire * on * (.85 * exp(-pow(d / .0026, 2.)) + .1 * exp(-pow(d / .017, 2.))) * (1. - .75 * veil);
  }

  // ---- arriving: the smoke becomes the view. Nothing is uncovered and nothing is faded across:
  // the smoke takes on the view's great lights and darks while still moving, then the shapes stop and sharpen.
  float clear = 0.;
  if (M > 0.) {
    float m = clamp(M + (s + veil - .5) * .4 * sin(M * 3.14159) * K, 0., 1.);     // no two places arrive together
    float gather = smoothstep(0., .5, m), settle = smoothstep(.3, 1., m);
    clear = smoothstep(.74, 1., m);
    float loose = pow(1. - settle, 1.05);
    vec2 fl = vec2(fbm(p * .8 + vec2(3.1, T * .03)), fbm(p * .8 + vec2(9.7, -T * .025)));
    vec2 vuv = uv + (fl * .3 + vec2(0., (s2 - s) * .1)) * loose * K;          // carried by the same drift as the smoke
    float bias = 7. * loose, r = .035 * loose;
    vec3 view = texture2D(V, vuv, bias).rgb;
    if (loose > .01) view = (view * 2. + texture2D(V, vuv + vec2(r, r * .6), bias).rgb + texture2D(V, vuv - vec2(r, r * .6), bias).rgb
                         + texture2D(V, vuv + vec2(-r, r) * .8, bias).rgb + texture2D(V, vuv + vec2(r, -r) * .8, bias).rgb) / 6.;
    vec3 body = view * mix(.6 + .8 * lit * dn + .16 * dn, 1., settle);          // while it moves it is lit and shaded as smoke is
    body += light * .09 * dn * lit * (1. - settle);
    col = mix(col, body, gather);
    // the last of it goes out by the brightest opening and up under the roof
    float lum = dot(texture2D(V, uv, 5.).rgb, vec3(.3, .6, .1));
    float way = clamp(lum * 1.5 + smoothstep(.5, 1., uv.y) * .7, 0., 1.);
    float wisp = smoothstep(.0, .45, s + veil * .5 - .12) * way * smoothstep(.3, .7, m) * (1. - smoothstep(.86, 1., m));
    col = mix(col, light * (.45 + .45 * lit), wisp * .7);
  }

  // the corners fall away, and a fine grain keeps the dark from banding
  vec2 c = uv - .5;
  col *= 1. - .55 * dot(c, c) * 1.6 * (1. - clear);
  col += (hash(gl_FragCoord.xy + fract(T) * 61.) - .5) * .022 * (1. - clear);

  // ---- parting (used where the chart goes adrift): the smoke thins first round one place
  float dist = length(vec2((uv.x - F.x) * asp, uv.y - F.y)) + s * .55 + (veil - .5) * .2;
  float parted = smoothstep(O * 1.55 - .5, O * 1.55, dist) * (1. - O * O * O * O);
  float alpha = mix(1., mix(1. - O, parted, K), step(.001, O)) * (1. - smoothstep(.95, 1., M));
  gl_FragColor = vec4(max(col, 0.) * alpha, alpha);
}`;

  function make(canvas) {
    const gl = canvas.getContext('webgl', { premultipliedAlpha: true, alpha: true, antialias: false, preserveDrawingBuffer: true });
    if (!gl) return null;
    const sh = (type, src) => { const s = gl.createShader(type); gl.shaderSource(s, src); gl.compileShader(s); if (!gl.getShaderParameter(s, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(s)); return s; };
    const pr = gl.createProgram();
    gl.attachShader(pr, sh(gl.VERTEX_SHADER, VERT)); gl.attachShader(pr, sh(gl.FRAGMENT_SHADER, FRAG)); gl.linkProgram(pr);
    if (!gl.getProgramParameter(pr, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(pr));
    gl.useProgram(pr);
    const buf = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, buf);
    gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 3, -1, -1, 3]), gl.STATIC_DRAW);
    const loc = gl.getAttribLocation(pr, 'a'); gl.enableVertexAttribArray(loc); gl.vertexAttribPointer(loc, 2, gl.FLOAT, false, 0, 0);
    const U = {}; for (const n of ['R', 'T', 'P', 'O', 'K', 'F', 'seed', 'I', 'M', 'V']) U[n] = gl.getUniformLocation(pr, n);
    // the view is kept at a power-of-two size so the shader can ask for it as blurred as it likes
    const tex = gl.createTexture(), vc = document.createElement('canvas');
    gl.bindTexture(gl.TEXTURE_2D, tex); gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL, true);
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, 1, 1, 0, gl.RGBA, gl.UNSIGNED_BYTE, new Uint8Array([0, 0, 0, 255]));
    gl.uniform1i(U.V, 0);
    return {
      setView(source) {      // any picture or canvas, drawn to fill the screen as it will be shown
        const wide = canvas.width > canvas.height; vc.width = wide ? 1024 : 512; vc.height = wide ? 512 : 1024;
        const x = vc.getContext('2d'); x.imageSmoothingQuality = 'high'; x.drawImage(source, 0, 0, vc.width, vc.height);
        gl.bindTexture(gl.TEXTURE_2D, tex); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, vc);
        gl.generateMipmap(gl.TEXTURE_2D);
        gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
        gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.MIRRORED_REPEAT); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.MIRRORED_REPEAT);
      },
      draw(o) {
        gl.viewport(0, 0, canvas.width, canvas.height);
        gl.uniform2f(U.R, canvas.width, canvas.height); gl.uniform1f(U.T, o.time); gl.uniform1f(U.P, o.made); gl.uniform1f(U.O, o.open || 0); gl.uniform1f(U.M, o.morph || 0);
        gl.uniform1f(U.K, o.plain ? 0 : 1); gl.uniform2f(U.F, o.fire[0], o.fire[1]); gl.uniform1f(U.seed, o.seed || 0); gl.uniform1f(U.I, o.island == null ? 1 : o.island);
        gl.drawArrays(gl.TRIANGLES, 0, 3);
      }
    };
  }

  // What is said in the smoke: one of these for each arrival, taken in turn. All written for this game.
  // HOME: three short pieces about waking, then fragments of something older than the village.
  // FAR: for arriving somewhere a long way from your own door.
  const HOME = [
    ['Ash over the coal all night.', 'Lift it.', 'Still red.'],
    ['Before the first fire', 'someone was already cold.'],
    ['The stone was warm', 'when we found it.'],
    ['First the hill,', 'then the roofs,', 'then your own hands on the blanket.'],
    ['Salt first.', 'Then names.'],
    ['Older than the path', 'is the reason for it.'],
    ['The sea was here', 'before the word for it.'],
    ['You slept as a stone sleeps.', 'The tide came twice and did not wake you.', 'Now it has.'],
    ['Whoever woke first', 'lit this.'],
    ['Nothing in this house is new', 'but the morning.'],
    ['Ask the ash', 'what the fire said.'],
    ['The door faces east', 'because we did.']
  ];
  const FAR = [
    ['You have walked past', 'the last name you know.'],
    ['The same wind,', 'with nothing in it you could call home.'],
    ['Further than the smoke carries.'],
    ['No one here', 'has heard your door close.'],
    ['The ground does not ask', 'where you slept.']
  ];

  window.Smoke = { make, HOME, FAR };
})();
