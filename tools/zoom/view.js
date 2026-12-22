// The zoom prototype: the living island and its chart in one picture. docs/ZOOM.md
(async () => {
  'use strict';
  const q = new URLSearchParams(location.search), canvas = document.getElementById('c'), stats = document.getElementById('s');
  const gl = canvas.getContext('webgl2', { antialias: true, alpha: false, preserveDrawingBuffer: q.has('still'), powerPreference: 'high-performance' });
  const WHERE = window.TEKTON_DATA || 'data'; let calls = 0, bytes = 0;
  if (!gl) { document.body.textContent = 'This page needs WebGL 2.'; return; }
  const { meta, land } = window.TEKTON_LAND, CH = window.TEKTON_CHART, C = meta.chart, F = meta.follow;

  // ---------- unpacking ----------
  const unzip = async b64 => { const b = Uint8Array.from(atob(b64), c => c.charCodeAt(0)); return new Uint8Array(await new Response(new Blob([b]).stream().pipeThrough(new DecompressionStream('gzip'))).arrayBuffer()); };
  const grid = async name => {
    const g = meta.grids[name], n = g.n, r = await unzip(land[name]), h = new Float32Array(n * n);
    for (let j = 0; j < n; j++) { let v = 0; for (let i = 0; i < n; i++) { const k = j * n + i; v = (v + r[k] + (r[n * n + k] << 8)) & 0xffff; h[k] = v * meta.unit - meta.lift; } }
    return { ...g, h, step: 2 * g.half / (n - 1) };
  };
  const G = [await grid('island'), await grid('coast'), await grid('village')];
  const sample = (g, x, y) => { const n = g.n, fx = Math.max(0, Math.min(n - 1.001, (x - g.x + g.half) / g.step)), fy = Math.max(0, Math.min(n - 1.001, (g.y + g.half - y) / g.step)), i = fx | 0, j = fy | 0, u = fx - i, v = fy - j, k = j * n + i; return (g.h[k] * (1 - u) + g.h[k + 1] * u) * (1 - v) + (g.h[k + n] * (1 - u) + g.h[k + n + 1] * u) * v; };
  const unpack = async d => { const b = await unzip(d.gz), out = {}; let o = 0;
    for (const [k, t, n] of d.arrays) { const wide = t.includes('16'), a = new ({ int16: Int16Array, uint8: Uint8Array, int8: Int8Array }[t])(n); let v = 0; for (let i = 0; i < n; i++) { v += b[o + i] + (wide ? b[o + n + i] << 8 : 0); a[i] = v; } o += wide ? 2 * n : n; out[k] = a; } return out; };

  // ---------- GL helpers ----------
  const program = (v, f) => { const p = gl.createProgram(); for (const [t, s] of [[gl.VERTEX_SHADER, v], [gl.FRAGMENT_SHADER, f]]) { const x = gl.createShader(t); gl.shaderSource(x, s); gl.compileShader(x); if (!gl.getShaderParameter(x, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(x)); gl.attachShader(p, x); }
    gl.linkProgram(p); if (!gl.getProgramParameter(p, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(p)); const u = {}; for (let i = 0; i < gl.getProgramParameter(p, gl.ACTIVE_UNIFORMS); i++) { const n = gl.getActiveUniform(p, i).name; u[n] = gl.getUniformLocation(p, n); } return { p, u }; };
  const S = window.SHADERS, P = { land: program(S.landV, S.landF), sea: program(S.seaV, S.seaF), roof: program(S.roofV, S.roofF), cloud: program(S.cloudV, S.cloudF), ink: program(S.inkV, S.inkF) };
  const units = {}; let unit = 0; const claim = (name, t, size) => { units[name] = { t, i: unit++ }; bytes += size; gl.activeTexture(gl.TEXTURE0 + units[name].i); };
  const texture = (name, w, h, data, { fmt = [gl.RGBA8, gl.RGBA, gl.UNSIGNED_BYTE], mip = true, wrap = gl.CLAMP_TO_EDGE, near = false, mem } = {}) => {
    const t = gl.createTexture(); claim(name, t, (w || 0) * (h || 0) * (mem || (fmt[2] === gl.FLOAT ? 4 : fmt[1] === gl.RED ? 1 : 4)) * (mip && !near ? 1.34 : 1)); gl.bindTexture(gl.TEXTURE_2D, t); gl.pixelStorei(gl.UNPACK_ALIGNMENT, 1);
    if (data instanceof ImageBitmap || data instanceof HTMLCanvasElement) gl.texImage2D(gl.TEXTURE_2D, 0, ...fmt, data); else gl.texImage2D(gl.TEXTURE_2D, 0, fmt[0], w, h, 0, fmt[1], fmt[2], data);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, wrap); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, wrap);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, near ? gl.NEAREST : gl.LINEAR); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, near ? gl.NEAREST : mip ? gl.LINEAR_MIPMAP_LINEAR : gl.LINEAR); if (mip && !near) gl.generateMipmap(gl.TEXTURE_2D);
  };

  // ---------- the ground: heights, facing, shore, cast shade ----------
  const dawn = (() => { const v = window.TEKTON_NEAR ? window.TEKTON_NEAR.sun : [0.78, 0.42, -0.46], l = Math.hypot(...v); return v.map(a => a / l); })();      // east, up, north: the low morning sun the living island stands in
  const sun = (() => { const v = [-0.62, 0.50, 0.60], l = Math.hypot(...v); return v.map(a => a / l); })();   // east, north, up: the chart's own light
  G.forEach((g, L) => {
    const n = g.n, h = g.h, d = new Uint8Array(n * n * 4), ta = sun[2] / Math.hypot(sun[0], sun[1]), ux = sun[0] / Math.hypot(sun[0], sun[1]), uy = sun[1] / Math.hypot(sun[0], sun[1]), e = L === 2 ? 5 : 1;      // the mapped ground is coarse; its creases are eased
    for (let j = 0; j < n; j++) for (let i = 0; i < n; i++) {
      const k = j * n + i, H = Math.max(h[k], 0), gx = (h[j * n + Math.min(n - 1, i + e)] - h[j * n + Math.max(0, i - e)]) / (2 * e * g.step), gy = (h[Math.max(0, j - e) * n + i] - h[Math.min(n - 1, j + e) * n + i]) / (2 * e * g.step), l = 1 / Math.hypot(gx, gy, 1);
      let lit = 1; if (L < 2 && h[k] > -1) for (let s = 1.5; s < 60; s *= 1.28) { const x = i + ux * s, y = j - uy * s, xi = x | 0, yi = y | 0; if (xi < 0 || yi < 0 || xi >= n || yi >= n) break; lit = Math.min(lit, 1 - (h[yi * n + xi] - H - ta * s * g.step) / (s * g.step * 0.10)); if (lit <= 0) { lit = 0; break; } }
      d[k * 4] = (-gx * l * 0.5 + 0.5) * 255 + 0.5; d[k * 4 + 1] = (-gy * l * 0.5 + 0.5) * 255 + 0.5; d[k * 4 + 2] = (Math.max(-20, Math.min(20, h[k])) / 40 + 0.502) * 255; d[k * 4 + 3] = 255 * Math.max(0, Math.min(1, lit));
    }
    if (L < 2) { const [hn, hz] = window.TEKTON_SKY.horizon(g, G[0], sample); texture('uS' + L, hn, hn, hz, { mip: false }); }      // how high the land stands against the low sun and moon (sky.js)
    texture('uH' + L, n, n, h, { fmt: [gl.R32F, gl.RED, gl.FLOAT], near: true }); texture('uN' + L, n, n, d);
  });
  { // how far each place lies from the shore
    const g = G[0], n = 320, s = 2 * g.half / (n - 1), d = new Float32Array(n * n), on = new Uint8Array(n * n);
    for (let j = 0; j < n; j++) for (let i = 0; i < n; i++) on[j * n + i] = sample(g, g.x - g.half + i * s, g.y + g.half - j * s) > 0 ? 1 : 0;
    for (let j = 0; j < n; j++) for (let i = 0; i < n; i++) { const k = j * n + i, a = on[k]; d[k] = (i && on[k - 1] !== a) || (i < n - 1 && on[k + 1] !== a) || (j && on[k - n] !== a) || (j < n - 1 && on[k + n] !== a) ? 0.5 : 1e6; }
    const near = (k, m, w) => { if (d[m] + w < d[k]) d[k] = d[m] + w; }, r2 = Math.SQRT2;
    for (let j = 1; j < n; j++) for (let i = 1; i < n - 1; i++) { const k = j * n + i; near(k, k - 1, 1); near(k, k - n, 1); near(k, k - n - 1, r2); near(k, k - n + 1, r2); }
    for (let j = n - 2; j >= 0; j--) for (let i = n - 2; i > 0; i--) { const k = j * n + i; near(k, k + 1, 1); near(k, k + n, 1); near(k, k + n + 1, r2); near(k, k + n - 1, r2); }
    for (let i = 0; i < n; i++) { d[i] = d[n + i]; d[(n - 1) * n + i] = d[(n - 2) * n + i]; } for (let j = 0; j < n; j++) { d[j * n] = d[j * n + 1]; d[j * n + n - 1] = d[j * n + n - 2]; }
    texture('uFar', n, n, Uint8Array.from(d, v => Math.min(255, v * s / 14000 * 255)), { fmt: [gl.R8, gl.RED, gl.UNSIGNED_BYTE], mip: false });
  }
  { // noise that closes on itself: broad cloud, fine tooth, ridges
    const n = 512, d = new Uint8Array(n * n * 4); let s = 77; const rnd = () => ((s = Math.imul(s ^ (s >>> 15), 2246822519) + 1 | 0) >>> 0) / 4294967296;
    // each size of cloud is white noise blurred round, so no grid shows through as it does in lattice noise
    const round = r => { let o = Float32Array.from({ length: n * n }, () => rnd() - 0.5); const m = Math.ceil(r * 2.6), k = Array.from({ length: 2 * m + 1 }, (_, i) => Math.exp(-0.5 * ((i - m) / r) ** 2)); for (const st of [1, n]) { const w = new Float32Array(n * n); for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) { let v = 0; for (let i = -m; i <= m; i++) v += k[i + m] * o[st === 1 ? y * n + ((x + i) & 511) : ((y + i) & 511) * n + x]; w[y * n + x] = v; } o = w; } let q = 0; for (const v of o) q += v * v; q = Math.sqrt(q / o.length); return o.map(v => v / q); };
    const oct = rs => { const o = new Float32Array(n * n); let amp = 1, tot = 0; for (const r of rs) { const w = round(r); for (let k = 0; k < o.length; k++) o[k] += w[k] * amp; tot += amp * amp; amp *= 0.58; } tot = Math.sqrt(tot) * 6.4; return o.map(v => Math.max(0, Math.min(1, 0.5 + v / tot))); };
    const a = oct([36, 18, 9, 4.5, 2.2, 1.1]), b = oct([4.6, 2.3, 1.1, 0.6]), c = oct([7, 3.5, 1.7]); for (let k = 0; k < n * n; k++) { d[k * 4] = a[k] * 255; d[k * 4 + 1] = b[k] * 255; d[k * 4 + 2] = (1 - Math.abs(2 * c[k] - 1)) * 255; d[k * 4 + 3] = 255; }
    texture('uNoise', n, n, d, { wrap: gl.REPEAT });
  }
  const VG = window.VILLAGE(meta, G, sample, meta.buildings.map(b => b[1])); texture('uMask', VG.mask[0], VG.mask[0], VG.mask[1]); texture('uLand', VG.land[0], VG.land[0], VG.land[1]); texture('uWet', VG.wet[0], VG.wet[0], VG.wet[1]);
  { const im = await createImageBitmap(await (await fetch(CH.paper).catch(() => ({ blob: () => { const b = atob(CH.paper.split(',')[1]); return new Blob([Uint8Array.from(b, c => c.charCodeAt(0))], { type: 'image/jpeg' }); } }))).blob()); texture('uPaper', im.width, im.height, im); }

  // ---------- meshes ----------
  const indices = (n, g) => { const B = 7, a = new Uint32Array((n - 1) * (n - 1) * 6), blocks = []; let o = 0; const cut = k => Math.round(k * (n - 1) / B), st = 2 * g.half / (n - 1);
    for (let y = 0; y < B; y++) for (let x = 0; x < B; x++) { const from = o; let lo = 1e9, hi = -1e9; for (let j = cut(y); j < cut(y + 1); j++) for (let i = cut(x); i < cut(x + 1); i++) { const k = j * n + i; a[o++] = k; a[o++] = k + n; a[o++] = k + 1; a[o++] = k + 1; a[o++] = k + n; a[o++] = k + n + 1; }
      const X0 = g.x - g.half + cut(x) * st, X1 = g.x - g.half + cut(x + 1) * st, Y0 = g.y - g.half + cut(y) * st, Y1 = g.y - g.half + cut(y + 1) * st; for (let j = 0; j <= 40; j++) for (let i = 0; i <= 40; i++) { const h = sample(g, X0 + (X1 - X0) * i / 40, Y0 + (Y1 - Y0) * j / 40); lo = Math.min(lo, h); hi = Math.max(hi, h); } blocks.push({ from, count: o - from, box: [X0, Math.max(lo - 30, -5), Y0, X1, hi + 30, Y1], dry: hi > -3 }); }
    const v = gl.createVertexArray(), b = gl.createBuffer(); gl.bindVertexArray(v); gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, b); gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, a, gl.STATIC_DRAW); return { v, n, count: a.length, blocks }; };
  const M = [indices(448, G[0]), indices(320, G[1]), indices(160, G[2])], low = [indices(420, G[0]), indices(220, G[1]), indices(120, G[2])], none = gl.createVertexArray();
  const attrs = (list, count) => { const v = gl.createVertexArray(); gl.bindVertexArray(v); list.forEach(([data, size, norm], i) => { const b = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, b); gl.bufferData(gl.ARRAY_BUFFER, data, gl.STATIC_DRAW); gl.enableVertexAttribArray(i); gl.vertexAttribPointer(i, size, data instanceof Float32Array ? gl.FLOAT : data instanceof Int16Array ? gl.SHORT : data instanceof Int8Array ? gl.BYTE : gl.UNSIGNED_BYTE, !!norm, 0, 0); }); return { v, count }; };
  // houses, yards and trees as the sky sees them: the generator's own far houses (village.js, data/air.js)
  const houses = await window.VILLAGE_AIR(gl, { meta, G, sample, VG, where: WHERE, count: n => { bytes += n; } });
  const strokes = async d => {
    const a = await unpack(d), n = a.x.length, mid = new Int16Array(n * 4), half = new Float32Array(n * 4), A = new Float32Array(n * 8), B = new Uint8Array(n * 4), B2 = new Float32Array(n * 4), ix = []; let links = 0;
    for (let i = 0; i < n; i++) { for (const s of [0, 1]) { const k = i * 2 + s; mid[k * 2] = a.x[i]; mid[k * 2 + 1] = a.y[i]; half[k * 2] = a.dx[i] / 24; half[k * 2 + 1] = a.dy[i] / 24; A[k * 4] = a.h[i] / 10; A[k * 4 + 1] = a.gy[i] / 60; A[k * 4 + 2] = a.birth[i] / 255; A[k * 4 + 3] = a.lod[i] / 20; B2[k * 2] = a.ink[i]; B2[k * 2 + 1] = s * 2 - 1; } if (i + 1 < n && !a.start[i + 1]) { const k = i * 2; ix.push(k, k + 1, k + 2, k + 2, k + 1, k + 3); links++; } }
    const m = attrs([[mid, 2], [half, 2], [A, 4], [B2, 2]], ix.length), b = gl.createBuffer(); gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, b); gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, new Uint32Array(ix), gl.STATIC_DRAW); m.scale = d.span / 32767; m.tris = links * 2; return m;
  };
  const street = window.STREET(gl, { program, texture, attrs, claim, units, S, meta, where: WHERE, houses });
  const inkHome = await strokes(CH.home), inkSheet = await strokes(CH.sheet); gl.bindVertexArray(null);

  // ---------- the ink's own picture ----------
  const ink = { w: 0, h: 0 }; texture('uInk', 1, 1, new Uint8Array(4), { mip: false }); ink.fb = gl.createFramebuffer(); ink.ms = gl.createFramebuffer(); ink.rb = gl.createRenderbuffer();
  const fit = () => { const r = +(q.get('dpr') || ratio), w = Math.round(canvas.clientWidth * r), h = Math.round(canvas.clientHeight * r); if (w === ink.w && h === ink.h) return; canvas.width = ink.w = w; canvas.height = ink.h = h;
    gl.activeTexture(gl.TEXTURE0 + units.uInk.i); gl.bindTexture(gl.TEXTURE_2D, units.uInk.t); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA8, w, h, 0, gl.RGBA, gl.UNSIGNED_BYTE, null);
    gl.bindFramebuffer(gl.FRAMEBUFFER, ink.fb); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, units.uInk.t, 0); gl.bindRenderbuffer(gl.RENDERBUFFER, ink.rb); gl.renderbufferStorageMultisample(gl.RENDERBUFFER, 4, gl.RGBA8, w, h);
    gl.bindFramebuffer(gl.FRAMEBUFFER, ink.ms); gl.framebufferRenderbuffer(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.RENDERBUFFER, ink.rb); aim(); };
  // where there is a street to land in, the way down leads over the spot you will stand on, already facing the way you will look
  const aim = () => { const a = street && street.above(); zoom = new Zoom(a ? a.eye : eye, a ? a.look : look, F.fov, C, ink.w / ink.h); };
  let ratio = Math.min(2, window.devicePixelRatio || 1);
  const eye = [F.eye[0], F.ground + F.up, F.eye[1]], look = [F.look[0], F.ground + F.lookUp, F.look[1]]; let zoom;

  // ---------- one frame ----------
  const mul = (a, b) => { const o = new Float64Array(16); for (let c = 0; c < 4; c++) for (let r = 0; r < 4; r++) for (let k = 0; k < 4; k++) o[c * 4 + r] += a[k * 4 + r] * b[c * 4 + k]; return o; };
  const camera = v => { const t = Math.tan(v.fov * Math.PI / 360), k = v.afoot, hz = Math.max(0, Math.min(1, (900 - v.across) / 500)), n = Math.exp(Math.log(v.distance * 0.3) * (1 - k) + Math.log(0.11) * k), f = v.distance * 2.6 * (1 - hz) + 42000 * hz, [r, u, w, e] = [v.right, v.up, v.forward, v.eye], d = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
    const view = [r[0], u[0], -w[0], 0, r[1], u[1], -w[1], 0, r[2], u[2], -w[2], 0, -d(r, e), -d(u, e), d(w, e), 1], proj = [1 / (t * v.aspect), 0, 0, 0, 0, 1 / t, 0, 0, 0, 0, -(f + n) / (f - n), -1, 0, 0, -2 * f * n / (f - n), 0];
    const sides = [[r, 1 / v.aspect], [r.map(q => -q), 1 / v.aspect], [u, 1], [u.map(q => -q), 1]].map(([s, m]) => { const q = [0, 1, 2].map(i => w[i] * t - s[i] * m); return [...q, -d(q, e)]; });      // inside when all are above 0
    return { m: mul(proj, view), ray: [...r.map(q => q * t * v.aspect), ...u.map(q => q * t), ...w], seen: b => sides.every(q => q[0] * (q[0] > 0 ? b[3] : b[0]) + q[1] * (q[1] > 0 ? b[4] : b[1]) + q[2] * (q[2] > 0 ? b[5] : b[2]) + q[3] > 0) }; };
  let tris = 0;
  const draw = (z, time, pan) => {
    window.TEKTON_SKY.before(time, street);      // the hour moves on, and the shadows with it
    const v = zoom.at(z, pan, street && street.ready ? street.who(ink.w / ink.h) : null), cam = camera(v), Sr = 1000 / (v.across / zoom.metres), ease = (a, b) => { const t = Math.max(0, Math.min(1, Math.log(v.across / a) / Math.log(b / a))); return t * t * (3 - 2 * t); }; tris = calls = 0;
    // the light turns to the pen's own, and the air clears, while the view is too high to see either move
    const chart = ease(1800, 15000), turn = dawn.map((a, i) => a * (1 - chart) + [sun[0], sun[2], sun[1]][i] * chart), tl = Math.hypot(...turn), mix = (a, b) => a.map((x, i) => x * (1 - chart) + b[i] * chart), show = street && street.ready ? (1 - ease(330, 760)) * street.fade : 0; if (street) street.shown = show;
    const light = window.TEKTON_SKY.uniforms(chart, [sun[0], sun[2], sun[1]], time, street && street.ready);      // the hour's light, turning to the pen's own as the ground becomes a drawing (sky.js)
    const use = (pr, extra = {}) => { gl.useProgram(pr.p); const u = pr.u, set = { uEye: v.eye, uPlace: [v.flat, C.shear * v.lift, v.drawn, v.told], uSheet: [...C.home, zoom.metres, Sr], ...light, uAir: 1 - ease(5000, 17000), uHasN: show > 0 ? 1 : 0, uNear: street ? [...street.at.slice(0, 1), street.at[2], show >= 1 ? 60 : 0, 0] : [0, 0, 0, 0], uMid: C.mid, uAcross: v.across, uTime: time, uSettle: v.sheet, uLost: zoom.adrift([v.focus[0], v.focus[2]]), uFray: Math.max(0, Math.min(1, (zoom.beyond(zoom.toSheet([v.focus[0], v.focus[2]])) + 560) / 420)), uPx: [1 / ink.w, 1 / ink.h], uL0: [G[0].x, G[0].y, G[0].half], uL1: [G[1].x, G[1].y, G[1].half], uL2: [G[2].x, G[2].y, G[2].half], uL3: VG.country, ...extra };
      if (u.uView) gl.uniformMatrix4fv(u.uView, false, cam.m); if (u.uRay) gl.uniformMatrix3fv(u.uRay, false, cam.ray); if (street) { if (u.uLitN) gl.uniformMatrix4fv(u.uLitN, false, street.litN.read); if (u.uLitF) gl.uniformMatrix4fv(u.uLitF, false, street.litF.read); } for (const k in set) if (u[k] !== undefined) { const a = set[k]; if (typeof a === 'number') gl.uniform1f(u[k], a); else gl['uniform' + a.length + 'fv'](u[k], a); } for (const k in units) if (u[k] !== undefined) gl.uniform1i(u[k], units[k].i); };
    gl.viewport(0, 0, ink.w, ink.h);
    // ink
    gl.bindFramebuffer(gl.FRAMEBUFFER, ink.ms); gl.clearColor(0, 0, 0, 0); gl.clear(gl.COLOR_BUFFER_BIT); gl.disable(gl.DEPTH_TEST);
    if (v.drawn > 0) { gl.enable(gl.BLEND); gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA); const wide = Math.pow(Sr, -0.58) * 1.18, px = v.across / zoom.metres / Math.min(ink.w, ink.h), un = units.uInk; gl.activeTexture(gl.TEXTURE0 + un.i); gl.bindTexture(gl.TEXTURE_2D, null);
      if (v.told > 0) { use(P.ink, { uPen: [inkSheet.scale, 0, wide, px] }); gl.bindVertexArray(inkSheet.v); gl.drawElements(gl.TRIANGLES, inkSheet.count, gl.UNSIGNED_INT, 0); tris += inkSheet.tris; }
      use(P.ink, { uPen: [inkHome.scale, 1, wide, px] }); gl.bindVertexArray(inkHome.v); gl.drawElements(gl.TRIANGLES, inkHome.count, gl.UNSIGNED_INT, 0); tris += inkHome.tris; gl.disable(gl.BLEND); gl.bindTexture(gl.TEXTURE_2D, un.t); }
    gl.bindFramebuffer(gl.READ_FRAMEBUFFER, ink.ms); gl.bindFramebuffer(gl.DRAW_FRAMEBUFFER, ink.fb); gl.blitFramebuffer(0, 0, ink.w, ink.h, 0, 0, ink.w, ink.h, gl.COLOR_BUFFER_BIT, gl.NEAREST); gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    // sea or skin, then the ground, coarse to fine
    gl.enable(gl.DEPTH_TEST); gl.depthFunc(gl.LEQUAL); gl.clear(gl.DEPTH_BUFFER_BIT); const far = v.across < 900;
    if (street) street.draw(use, v, cam, cam.seen, n => { tris += n; calls++; });      // the nearest first, so what they hide is never coloured
    const sky = () => { use(P.sea); gl.bindVertexArray(none); gl.drawArrays(gl.TRIANGLES, 0, 3); calls++; };
    if (v.across > 5000 && v.across < 13500) sky();
    const lv = v.across < 900 ? 2 : v.across < 14000 ? 1 : 0;
    const seat = far ? low : M;
    for (let L = lv; L >= 0; L--) { const g = G[L], inner = L < lv ? G[L + 1] : null; use(P.land, { uGrid: [g.x, g.y, g.half, seat[L].n], uHole: inner ? [inner.x, inner.y, inner.half - 5 * g.half / seat[L].n, 0] : [0, 0, 0, 0] }); gl.bindVertexArray(seat[L].v); let from = -1, n = 0; const flush = () => { if (n) { gl.drawElements(gl.TRIANGLES, n, gl.UNSIGNED_INT, from * 4); tris += n / 3; calls++; } from = -1; n = 0; }; for (const b of seat[L].blocks) { if (v.flat <= 0 && (!b.dry || !cam.seen(b.box))) { flush(); continue; } if (from < 0) from = b.from; n += b.count; } flush(); }
    const roof = 1 - Math.max(0, Math.min(1, Math.log(v.across / 5000) / Math.log(2.6)));
    if (roof > 0) { gl.enable(gl.BLEND); gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA); if (roof >= 1) gl.disable(gl.BLEND); gl.bindVertexArray(houses.v); for (const near of [false, true]) { const keep = near ? 1 - show : 1; if (keep <= 0) continue; use(P.roof, { uRoof: roof, uKeep: keep, uAt: houses.at }); let from = -1, n = 0; const flush = () => { if (n) { houses.draw(from, n); tris += n / 3; calls++; } from = -1; n = 0; }; for (const t of houses.tiles) { if (!!t.near !== near || !cam.seen(t.box)) { flush(); continue; } if (from < 0) from = t.from; n += t.count; } flush(); } gl.disable(gl.BLEND); }
    if (roof >= 1 || !roof) sky(); 
    window.TEKTON_SKY.after(gl, use, v, P.cloud, none, n => { tris += n; calls++; });      // cloud, smoke, birds and hearth light (sky.js)
    return v;
  };

  // ---------- hands ----------
  const least = () => street && street.ready ? Zoom.Street : 0; let z = +(q.get('z') || 0), want = z, pan = [0, 0], fps = [], back = null; fit(); new ResizeObserver(fit).observe(canvas);
  window.TEKTON_ZOOM = { draw: (a, t = 12, p = [0, 0]) => { fit(); return draw(a, t, p); },
    /// For the interface: how far adrift, 0 to 1, and the way to look over home. Any touch takes the view back from it.
    get adrift() { const v = zoom.at(z, pan); return zoom.adrift([v.focus[0], v.focus[2]]); }, lookOverHome: () => { back = { z, pan: [...pan], t: 0 }; },
    /// Come down and stand in the street; the walker, for a frame taken from another spot.
    comeDown: () => { back = null; want = least(); }, street, least,
    finish: () => { const b = new Uint8Array(4); gl.readPixels(0, 0, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, b); }, tris: () => tris, calls: () => calls, memory: () => bytes, zoom: () => zoom, where: () => z, gl };
  if (street) { street.fade = 0; const come = street.load().then(() => { aim(); if (q.has('still')) street.fade = 1; }, e => { console.warn('no street level: ' + e.message); }); if (q.has('still') || q.get('z') < 0) await come; if (street.ready) street.fade = 1; }
  if (q.has('still')) { window.READY = true; return; }
  const move = r => { back = null; want = zoom.pinch(want, r, least()); };
  canvas.addEventListener('wheel', e => { e.preventDefault(); move(Math.exp(-e.deltaY * (e.ctrlKey ? 0.012 : 0.0022))); }, { passive: false });
  // one finger drags the chart; on foot it looks about, and held still it walks the way you look. Two fingers climb or come down
  const fingers = new Map(), keys = new Set(); let gap = 0, held = null, spin = [0, 0]; const afoot = () => z < Zoom.Street * 0.8, WALK = { w: [0, 1], s: [0, -1], a: [-1, 0], d: [1, 0], ArrowUp: [0, 1], ArrowDown: [0, -1], ArrowLeft: [-1, 0], ArrowRight: [1, 0] };
  canvas.addEventListener('pointerdown', e => { canvas.setPointerCapture(e.pointerId); if (back) { back = null; want = z; } fingers.set(e.pointerId, [e.clientX, e.clientY]); gap = 0; held = fingers.size === 1 ? { t: performance.now(), far: 0, go: false } : null; });
  canvas.addEventListener('pointermove', e => { const o = fingers.get(e.pointerId); if (!o) return; const dx = e.clientX - o[0], dy = e.clientY - o[1];
    if (fingers.size === 1 && afoot()) { const v = zoom.at(z, pan, street.who(ink.w / ink.h)), k = v.fov / canvas.clientHeight * 1.15; street.walker.heading -= dx * k; street.walker.tilt = Math.max(-65, Math.min(60, street.walker.tilt - dy * k)); spin = [-dx * k, -dy * k]; if (held) held.far += Math.hypot(dx, dy); }
    else if (fingers.size === 1) { const v = zoom.at(z), m = v.across / Math.min(canvas.clientWidth, canvas.clientHeight); pan = zoom.drag(pan, [-dx * m, dy * m]); }
    fingers.set(e.pointerId, [e.clientX, e.clientY]); if (fingers.size === 2) { const [a, b] = [...fingers.values()], g = Math.hypot(a[0] - b[0], a[1] - b[1]); if (gap) move(g / gap); gap = g; } });
  for (const n of ['pointerup', 'pointercancel']) canvas.addEventListener(n, e => { fingers.delete(e.pointerId); gap = 0; held = null; });
  canvas.addEventListener('contextmenu', e => e.preventDefault()); addEventListener('blur', () => { keys.clear(); fingers.clear(); held = null; });
  addEventListener('keydown', e => { const k = e.key.length === 1 ? e.key.toLowerCase() : e.key; if (k === '-') move(0.8); else if (k === '=' || k === '+') move(1.25); else if (afoot() && WALK[k]) { keys.add(k); e.preventDefault(); } else if (k === 'ArrowDown') move(0.8); else if (k === 'ArrowUp') move(1.25); }); addEventListener('keyup', e => keys.delete(e.key.length === 1 ? e.key.toLowerCase() : e.key));
  const meter = q.has('stats') || q.has('meter'); if (meter) stats.style.display = 'block'; let last = performance.now(), slow = 0, quick = 0;
  const loop = now => { const real = now - last, dt = Math.min(0.1, real / 1000); last = now; if (q.has('play')) want = least() + (1 - least()) * (0.5 - 0.5 * Math.cos(now / 9000)); if (back) { back.t = Math.min(1, back.t + dt / Zoom.HomewardSeconds); const h = zoom.homeward(back.z, back.pan, back.t); z = want = h.z; pan = h.pan; if (back.t >= 1) back = null; }
    else z += (want - z) * (1 - Math.exp(-dt * (want < 0.05 ? 4 : 9))); if (!back && z < 0.86) pan = pan.map(p => p * Math.exp(-dt * 4));
    if (street && street.ready) { street.fade = Math.min(1, street.fade + dt * 1.2); if (held && !held.go && held.far < 9 && now - held.t > 220) held.go = true; let go = [0, 0]; if (afoot()) { if (held && held.go) go = [0, 1]; for (const k of keys) go = [go[0] + WALK[k][0], go[1] + WALK[k][1]]; const l = Math.hypot(...go); if (l > 1) go = go.map(a => a / l); if (!fingers.size) { street.walker.heading += spin[0]; street.walker.tilt = Math.max(-65, Math.min(60, street.walker.tilt + spin[1])); } spin = spin.map(a => a * Math.exp(-dt * 7)); } street.step(dt, go); }
    const v = draw(z, now / 1000, pan);
    // if the frames come late the picture is drawn a little smaller; it is never stopped to wait
    if (!q.has('dpr') && !document.hidden) { if (real > 19.5) slow++; else if (slow > 0) slow -= 0.5; if (slow > 45 && ratio > 1) { ratio = Math.max(1, ratio * 0.86); slow = 0; fit(); } }
    if (meter) { fps.push(real); if (fps.length > 90) fps.shift(); const s = [...fps].sort((a, b) => a - b); stats.textContent = `${(fps.reduce((a, b) => a + b) / fps.length).toFixed(1)} ms a frame, slowest ${s[s.length - 1].toFixed(0)}\n${(tris / 1000).toFixed(0)}k triangles  ${calls} calls  ${(bytes / 1e6).toFixed(0)} MB\n${ink.w}x${ink.h}  zoom ${z.toFixed(3)}  ${v.across < 2000 ? v.across.toFixed(0) + ' m' : (v.across / 1000).toFixed(1) + ' km'}`; } requestAnimationFrame(loop); };
  requestAnimationFrame(loop); window.READY = true;
})().catch(e => { window.FAILED = String(e && e.stack || e); console.error(e); });
