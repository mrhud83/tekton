// The zoom prototype: the living island and its chart in one picture. docs/ZOOM.md
(async () => {
  'use strict';
  const q = new URLSearchParams(location.search), canvas = document.getElementById('c'), stats = document.getElementById('s');
  const gl = canvas.getContext('webgl2', { antialias: true, alpha: false, preserveDrawingBuffer: q.has('still'), powerPreference: 'high-performance' });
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
  const S = window.SHADERS, P = { land: program(S.landV, S.landF), sea: program(S.seaV, S.seaF), roof: program(S.roofV, S.roofF), ink: program(S.inkV, S.inkF) };
  const units = {}; let unit = 0;
  const texture = (name, w, h, data, { fmt = [gl.RGBA8, gl.RGBA, gl.UNSIGNED_BYTE], mip = true, wrap = gl.CLAMP_TO_EDGE, near = false } = {}) => {
    const t = gl.createTexture(); units[name] = { t, i: unit++ }; gl.activeTexture(gl.TEXTURE0 + units[name].i); gl.bindTexture(gl.TEXTURE_2D, t); gl.pixelStorei(gl.UNPACK_ALIGNMENT, 1);
    if (data instanceof ImageBitmap || data instanceof HTMLCanvasElement) gl.texImage2D(gl.TEXTURE_2D, 0, ...fmt, data); else gl.texImage2D(gl.TEXTURE_2D, 0, fmt[0], w, h, 0, fmt[1], fmt[2], data);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, wrap); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, wrap);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, near ? gl.NEAREST : gl.LINEAR); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, near ? gl.NEAREST : mip ? gl.LINEAR_MIPMAP_LINEAR : gl.LINEAR); if (mip && !near) gl.generateMipmap(gl.TEXTURE_2D);
  };

  // ---------- the ground: heights, facing, shore, cast shade ----------
  const sun = (() => { const v = [-0.62, 0.50, 0.60], l = Math.hypot(...v); return v.map(a => a / l); })();   // east, north, up: the chart's own light
  G.forEach((g, L) => {
    const n = g.n, h = g.h, d = new Uint8Array(n * n * 4), ta = sun[2] / Math.hypot(sun[0], sun[1]), ux = sun[0] / Math.hypot(sun[0], sun[1]), uy = sun[1] / Math.hypot(sun[0], sun[1]), e = L === 2 ? 5 : 1;      // the mapped ground is coarse; its creases are eased
    for (let j = 0; j < n; j++) for (let i = 0; i < n; i++) {
      const k = j * n + i, H = Math.max(h[k], 0), gx = (h[j * n + Math.min(n - 1, i + e)] - h[j * n + Math.max(0, i - e)]) / (2 * e * g.step), gy = (h[Math.max(0, j - e) * n + i] - h[Math.min(n - 1, j + e) * n + i]) / (2 * e * g.step), l = 1 / Math.hypot(gx, gy, 1);
      let lit = 1; if (L < 2 && h[k] > -1) for (let s = 1.5; s < 60; s *= 1.28) { const x = i + ux * s, y = j - uy * s, xi = x | 0, yi = y | 0; if (xi < 0 || yi < 0 || xi >= n || yi >= n) break; lit = Math.min(lit, 1 - (h[yi * n + xi] - H - ta * s * g.step) / (s * g.step * 0.10)); if (lit <= 0) { lit = 0; break; } }
      d[k * 4] = (-gx * l * 0.5 + 0.5) * 255 + 0.5; d[k * 4 + 1] = (-gy * l * 0.5 + 0.5) * 255 + 0.5; d[k * 4 + 2] = (Math.max(-20, Math.min(20, h[k])) / 40 + 0.502) * 255; d[k * 4 + 3] = 255 * Math.max(0, Math.min(1, lit));
    }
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
  { // the village's trodden ground (red) and the shade under its walls (green)
    const n = 1024, g = G[2], cv = Object.assign(document.createElement('canvas'), { width: n, height: n }), x = cv.getContext('2d'), k = n / (2 * g.half), X = p => (p[0] - g.x + g.half) * k, Y = p => (g.y + g.half - p[1]) * k; x.fillStyle = '#000'; x.fillRect(0, 0, n, n);
    const path = (r, close) => { x.beginPath(); r.forEach((p, i) => i ? x.lineTo(X(p), Y(p)) : x.moveTo(X(p), Y(p))); if (close) x.closePath(); };
    x.globalCompositeOperation = 'lighter'; x.lineCap = x.lineJoin = 'round';
    x.filter = 'blur(3px)'; x.strokeStyle = 'rgb(105,0,0)'; for (const [, r] of meta.buildings) { path(r, true); x.lineWidth = 5; x.stroke(); }
    x.filter = 'blur(1.6px)'; for (const [w, l] of meta.lanes) { path(l); x.strokeStyle = 'rgb(165,0,0)'; x.lineWidth = Math.min(w, 5.5) * 0.72 * k; x.stroke(); }
    x.filter = 'blur(2px)'; x.fillStyle = 'rgb(0,230,0)'; x.translate(1.6 * k, 1.4 * k); for (const [, r] of meta.buildings) { path(r, true); x.fill(); } texture('uMask', n, n, cv);
  }
  { const im = await createImageBitmap(await (await fetch(CH.paper).catch(() => ({ blob: () => { const b = atob(CH.paper.split(',')[1]); return new Blob([Uint8Array.from(b, c => c.charCodeAt(0))], { type: 'image/jpeg' }); } }))).blob()); texture('uPaper', im.width, im.height, im); }

  // ---------- meshes ----------
  const indices = n => { const a = new Uint32Array((n - 1) * (n - 1) * 6); let o = 0; for (let j = 0; j < n - 1; j++) for (let i = 0; i < n - 1; i++) { const k = j * n + i; a[o++] = k; a[o++] = k + n; a[o++] = k + 1; a[o++] = k + 1; a[o++] = k + n; a[o++] = k + n + 1; } const v = gl.createVertexArray(), b = gl.createBuffer(); gl.bindVertexArray(v); gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, b); gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, a, gl.STATIC_DRAW); return { v, n, count: a.length }; };
  const M = [indices(448), indices(320), indices(160)], none = gl.createVertexArray();
  const attrs = (list, count) => { const v = gl.createVertexArray(); gl.bindVertexArray(v); list.forEach(([data, size, norm], i) => { const b = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, b); gl.bufferData(gl.ARRAY_BUFFER, data, gl.STATIC_DRAW); gl.enableVertexAttribArray(i); gl.vertexAttribPointer(i, size, data instanceof Float32Array ? gl.FLOAT : data instanceof Int16Array ? gl.SHORT : gl.UNSIGNED_BYTE, !!norm, 0, 0); }); return { v, count }; };
  // houses: walls on the mapped outline, a steep hipped roof of old thatch over the longest way; long ones broken into several
  const houses = (() => {
    const p = [], nn = [], c = []; const R = i => { const x = Math.sin(i * 91.7 + 4.1) * 43758.5; return x - Math.floor(x); };
    const tri = (a, b, d, ca, cb, cd) => { const u = b.map((v, i) => v - a[i]), w = d.map((v, i) => v - a[i]); let n = [u[1] * w[2] - u[2] * w[1], u[2] * w[0] - u[0] * w[2], u[0] * w[1] - u[1] * w[0]]; const l = Math.hypot(...n) || 1; n = n.map(v => v / l); if (n[1] < -0.01) n = n.map(v => -v); for (const [q, k] of [[a, ca], [b, cb], [d, cd]]) { p.push(...q); nn.push(...n); c.push(...k); } };
    meta.buildings.forEach(([H, ring], id) => {
      let best = null; for (let i = 0; i < ring.length; i++) { const a = ring[i], b = ring[(i + 1) % ring.length], l = Math.hypot(b[0] - a[0], b[1] - a[1]); if (l < 1) continue; const d = [(b[0] - a[0]) / l, (b[1] - a[1]) / l]; let u0 = 1e9, u1 = -1e9, v0 = 1e9, v1 = -1e9; for (const q of ring) { const u = q[0] * d[0] + q[1] * d[1], v = -q[0] * d[1] + q[1] * d[0]; u0 = Math.min(u0, u); u1 = Math.max(u1, u); v0 = Math.min(v0, v); v1 = Math.max(v1, v); } const A = (u1 - u0) * (v1 - v0); if (!best || A < best.A) best = { A, d, u0, u1, v0, v1 }; }
      if (!best) return; let { d, u0, u1, v0, v1 } = best; if (v1 - v0 > u1 - u0) { d = [-d[1], d[0]]; [u0, u1, v0, v1] = [v0, v1, -u1, -u0]; }
      // cut the outline into ranges as builders would have: uneven lengths, some turned, some low, a yard left open in the big ones
      const cuts = (x0, x1, least, most, k0) => { const o = [x0]; let k = k0; while (x1 - o[o.length - 1] > most) { o.push(o[o.length - 1] + least + (most - least) * R(k++)); if (x1 - o[o.length - 1] < least * 0.7) o.pop(), o.push((o[o.length - 1] + x1) / 2); if (o.length > 40) break; } o.push(x1); return o; };
      const D0 = d, vs = cuts(v0, v1, 6.5, 12.5, id * 7.3); const cells = []; for (let r = 0; r + 1 < vs.length; r++) { const us = cuts(u0, u1, 7, 17, id * 3.1 + r * 5.7); for (let k = 0; k + 1 < us.length; k++) cells.push([us[k], us[k + 1], vs[r], vs[r + 1]]); }
      cells.forEach(([A0, A1, B0, B1], k) => {
        const s = R(id * 7 + k * 3), big = cells.length > 3; if (big && R(id * 17 + k * 7) < 0.24) return; const low = cells.length > 1 && R(id * 23 + k) < 0.3 ? 0.62 : 1, r = 0; let e = 0.7;
        let a0 = A0 + e * R(id + k), a1 = A1 - e * R(id * 2 + k), b0 = B0 + 1.3 * e * R(id * 3 + k), b1 = B1 - 1.3 * e * R(id * 5 + k); d = D0; if (b1 - b0 > (a1 - a0) * 0.82 && R(id * 29 + k) < 0.6 || b1 - b0 > a1 - a0) { d = [-D0[1], D0[0]]; [a0, a1, b0, b1] = [b0, b1, -a1, -a0]; }
        const at = (u, v) => [d[0] * u - d[1] * v, d[1] * u + d[0] * v];
        const cs = [[a0, b0], [a1, b0], [a1, b1], [a0, b1]].map(([u, v]) => at(u, v)); let g = 1e9; for (const q of cs) g = Math.min(g, sample(G[2], ...q)); g = Math.max(g, 0.2); const eave = g + (2.1 + 0.7 * s) * (0.5 + 0.5 * low), w = (b1 - b0) / 2, L = a1 - a0, top = eave + Math.min(w, 5) * (0.80 + 0.45 * R(id + 9 + k * 5)) * low, hip = Math.min(L * 0.42, w * (0.45 + 0.5 * R(id * 11 + k))), o = 0.45, m = (b0 + b1) / 2, sag = 0.22 + 0.3 * R(id + 31);
        for (let i = 0; i < 4; i++) { const A = cs[i], B = cs[(i + 1) % 4], l = Math.hypot(B[0] - A[0], B[1] - A[1]), P0 = [A[0], g - 1.5, A[1]], P1 = [B[0], g - 1.5, B[1]], P2 = [B[0], eave - 0.12, B[1]], P3 = [A[0], eave - 0.12, A[1]], n0 = [(B[1] - A[1]) / l, 0, -(B[0] - A[0]) / l], k0 = [0, 0, s, 0], k1 = [l, 0, s, 0]; for (const [q, kk] of [[P0, k0], [P1, k1], [P2, k1], [P0, k0], [P2, k1], [P3, k0]]) { p.push(...q); nn.push(...n0); c.push(...kk); } }
        const N = Math.max(4, Math.ceil(L / 1.6)), sl = Math.hypot(w, top - eave), wob = j => (R(id * 13 + j) - 0.5) * 0.24;      // the slopes, in strips so the ridge can sag and the eave wander
        for (const sd of [-1, 1]) for (let j = 0; j < N; j++) { const f = j / N, f1 = (j + 1) / N, e0 = a0 - o + (L + 2 * o) * f, e1 = a0 - o + (L + 2 * o) * f1, r0 = a0 + hip + (L - 2 * hip) * f, r1 = a0 + hip + (L - 2 * hip) * f1, ve = m + sd * (w + o), y = t => top - sag * Math.sin(Math.PI * t), ey = t => eave - 0.38 + wob(Math.round(t * N) + (sd > 0 ? 50 : 0));
          const midv = t => m + sd * (w + o) * 0.5, q0 = [...at(e0, ve)], q1 = [...at(e1, ve)], h0 = at((e0 + r0) / 2, midv()), h1 = at((e1 + r1) / 2, midv()), t0 = at(r0, m), t1 = at(r1, m), bulge = 0.05, H0 = (y(f) + ey(f)) / 2 + bulge, H1 = (y(f1) + ey(f1)) / 2 + bulge, V = (q, yy) => [q[0], yy, q[1]];
          const A = V(q0, ey(f)), B = V(q1, ey(f1)), D = V(h0, H0), E = V(h1, H1), I = V(t0, y(f)), J = V(t1, y(f1)), ca = [e0, 0, s, 1], cb = [e1, 0, s, 1], cd = [e0, sl / 2, s, 1], ce = [e1, sl / 2, s, 1], ci = [e0, sl, s, 1], cj = [e1, sl, s, 1]; tri(A, B, E, ca, cb, ce); tri(A, E, D, ca, ce, cd); tri(D, E, J, cd, ce, cj); tri(D, J, I, cd, cj, ci); }
        for (const [ue, ur] of [[a0 - o, a0 + hip], [a1 + o, a1 - hip]]) { const r = at(ur, m), N2 = 4; for (let j = 0; j < N2; j++) { const v = b0 - o + (b1 - b0 + 2 * o) * j / N2, v1_ = b0 - o + (b1 - b0 + 2 * o) * (j + 1) / N2, A = at(ue, v), B = at(ue, v1_); tri([A[0], eave - 0.38, A[1]], [B[0], eave - 0.38, B[1]], [r[0], top, r[1]], [v, 0, s, 1], [v1_, 0, s, 1], [v, sl, s, 1]); } }
      });
    });
    return attrs([[new Float32Array(p), 3], [new Float32Array(nn), 3], [new Float32Array(c), 4]], p.length / 3);
  })();
  const strokes = async d => {
    const a = await unpack(d), n = a.x.length, mid = new Int16Array(n * 4), half = new Float32Array(n * 4), A = new Float32Array(n * 8), B = new Uint8Array(n * 4), B2 = new Float32Array(n * 4), ix = []; let links = 0;
    for (let i = 0; i < n; i++) { for (const s of [0, 1]) { const k = i * 2 + s; mid[k * 2] = a.x[i]; mid[k * 2 + 1] = a.y[i]; half[k * 2] = a.dx[i] / 24; half[k * 2 + 1] = a.dy[i] / 24; A[k * 4] = a.h[i] / 10; A[k * 4 + 1] = a.gy[i] / 60; A[k * 4 + 2] = a.birth[i] / 255; A[k * 4 + 3] = a.lod[i] / 20; B2[k * 2] = a.ink[i]; B2[k * 2 + 1] = s * 2 - 1; } if (i + 1 < n && !a.start[i + 1]) { const k = i * 2; ix.push(k, k + 1, k + 2, k + 2, k + 1, k + 3); links++; } }
    const m = attrs([[mid, 2], [half, 2], [A, 4], [B2, 2]], ix.length), b = gl.createBuffer(); gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, b); gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, new Uint32Array(ix), gl.STATIC_DRAW); m.scale = d.span / 32767; m.tris = links * 2; return m;
  };
  const inkHome = await strokes(CH.home), inkSheet = await strokes(CH.sheet); gl.bindVertexArray(null);

  // ---------- the ink's own picture ----------
  const ink = { w: 0, h: 0 }; texture('uInk', 1, 1, new Uint8Array(4), { mip: false }); ink.fb = gl.createFramebuffer(); ink.ms = gl.createFramebuffer(); ink.rb = gl.createRenderbuffer();
  const fit = () => { const r = +(q.get('dpr') || Math.min(2, window.devicePixelRatio || 1)), w = Math.round(canvas.clientWidth * r), h = Math.round(canvas.clientHeight * r); if (w === ink.w && h === ink.h) return; canvas.width = ink.w = w; canvas.height = ink.h = h;
    gl.activeTexture(gl.TEXTURE0 + units.uInk.i); gl.bindTexture(gl.TEXTURE_2D, units.uInk.t); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA8, w, h, 0, gl.RGBA, gl.UNSIGNED_BYTE, null);
    gl.bindFramebuffer(gl.FRAMEBUFFER, ink.fb); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, units.uInk.t, 0); gl.bindRenderbuffer(gl.RENDERBUFFER, ink.rb); gl.renderbufferStorageMultisample(gl.RENDERBUFFER, 4, gl.RGBA8, w, h);
    gl.bindFramebuffer(gl.FRAMEBUFFER, ink.ms); gl.framebufferRenderbuffer(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.RENDERBUFFER, ink.rb); zoom = new Zoom(eye, look, F.fov, C, w / h); };
  const eye = [F.eye[0], F.ground + F.up, F.eye[1]], look = [F.look[0], F.ground + F.lookUp, F.look[1]]; let zoom;

  // ---------- one frame ----------
  const mul = (a, b) => { const o = new Float64Array(16); for (let c = 0; c < 4; c++) for (let r = 0; r < 4; r++) for (let k = 0; k < 4; k++) o[c * 4 + r] += a[k * 4 + r] * b[c * 4 + k]; return o; };
  const camera = v => { const t = Math.tan(v.fov * Math.PI / 360), n = v.distance * 0.3, f = v.distance * 2.6, [r, u, w, e] = [v.right, v.up, v.forward, v.eye], d = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
    const view = [r[0], u[0], -w[0], 0, r[1], u[1], -w[1], 0, r[2], u[2], -w[2], 0, -d(r, e), -d(u, e), d(w, e), 1], proj = [1 / (t * v.aspect), 0, 0, 0, 0, 1 / t, 0, 0, 0, 0, -(f + n) / (f - n), -1, 0, 0, -2 * f * n / (f - n), 0];
    const inv = [r[0], r[1], r[2], 0, u[0], u[1], u[2], 0, -w[0], -w[1], -w[2], 0, e[0], e[1], e[2], 1], ip = [t * v.aspect, 0, 0, 0, 0, t, 0, 0, 0, 0, 0, -(f - n) / (2 * f * n), 0, 0, -1, (f + n) / (2 * f * n)]; return { m: mul(proj, view), back: mul(inv, ip) }; };
  let tris = 0;
  const draw = (z, time, pan) => {
    const v = zoom.at(z, pan), cam = camera(v), Sr = 1000 / (v.across / zoom.metres); tris = 0;
    const use = (pr, extra = {}) => { gl.useProgram(pr.p); const u = pr.u, set = { uEye: v.eye, uPlace: [v.flat, C.shear * v.lift, v.drawn, v.told], uSheet: [...C.home, zoom.metres, Sr], uMid: C.mid, uAcross: v.across, uTime: time, uSettle: v.sheet, uPx: [1 / ink.w, 1 / ink.h], uL0: [G[0].x, G[0].y, G[0].half], uL1: [G[1].x, G[1].y, G[1].half], uL2: [G[2].x, G[2].y, G[2].half], ...extra };
      if (u.uView) gl.uniformMatrix4fv(u.uView, false, cam.m); if (u.uBack) gl.uniformMatrix4fv(u.uBack, false, cam.back); for (const k in set) if (u[k] !== undefined) { const a = set[k]; if (typeof a === 'number') gl.uniform1f(u[k], a); else gl['uniform' + a.length + 'fv'](u[k], a); } for (const k in units) if (u[k] !== undefined) gl.uniform1i(u[k], units[k].i); };
    gl.viewport(0, 0, ink.w, ink.h);
    // ink
    gl.bindFramebuffer(gl.FRAMEBUFFER, ink.ms); gl.clearColor(0, 0, 0, 0); gl.clear(gl.COLOR_BUFFER_BIT); gl.disable(gl.DEPTH_TEST);
    if (v.drawn > 0) { gl.enable(gl.BLEND); gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA); const wide = Math.pow(Sr, -0.58) * 1.18, px = v.across / zoom.metres / Math.min(ink.w, ink.h), un = units.uInk; gl.activeTexture(gl.TEXTURE0 + un.i); gl.bindTexture(gl.TEXTURE_2D, null);
      if (v.told > 0) { use(P.ink, { uPen: [inkSheet.scale, 0, wide, px] }); gl.bindVertexArray(inkSheet.v); gl.drawElements(gl.TRIANGLES, inkSheet.count, gl.UNSIGNED_INT, 0); tris += inkSheet.tris; }
      use(P.ink, { uPen: [inkHome.scale, 1, wide, px] }); gl.bindVertexArray(inkHome.v); gl.drawElements(gl.TRIANGLES, inkHome.count, gl.UNSIGNED_INT, 0); tris += inkHome.tris; gl.disable(gl.BLEND); gl.bindTexture(gl.TEXTURE_2D, un.t); }
    gl.bindFramebuffer(gl.READ_FRAMEBUFFER, ink.ms); gl.bindFramebuffer(gl.DRAW_FRAMEBUFFER, ink.fb); gl.blitFramebuffer(0, 0, ink.w, ink.h, 0, 0, ink.w, ink.h, gl.COLOR_BUFFER_BIT, gl.NEAREST); gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    // sea or skin, then the ground, coarse to fine
    gl.enable(gl.DEPTH_TEST); gl.depthFunc(gl.LEQUAL); gl.clear(gl.DEPTH_BUFFER_BIT); use(P.sea); gl.bindVertexArray(none); gl.drawArrays(gl.TRIANGLES, 0, 3);
    const lv = v.across < 900 ? 2 : v.across < 14000 ? 1 : 0;
    for (let L = lv === 2 ? 1 : 0; L <= lv; L++) { const g = G[L], inner = L < lv ? G[L + 1] : null; use(P.land, { uGrid: [g.x, g.y, g.half, M[L].n], uHole: inner ? [inner.x, inner.y, inner.half - 5 * g.half / M[L].n, 0] : [0, 0, 0, 0] }); gl.bindVertexArray(M[L].v); gl.drawElements(gl.TRIANGLES, M[L].count, gl.UNSIGNED_INT, 0); tris += M[L].count / 3; }
    const roof = 1 - Math.max(0, Math.min(1, Math.log(v.across / 5000) / Math.log(2.6)));
    if (roof > 0) { gl.enable(gl.BLEND); gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA); use(P.roof, { uRoof: roof }); gl.bindVertexArray(houses.v); gl.drawArrays(gl.TRIANGLES, 0, houses.count); tris += houses.count / 3; gl.disable(gl.BLEND); }
    return v;
  };

  // ---------- hands ----------
  let z = +(q.get('z') || 0), want = z, pan = [0, 0], fps = []; fit(); new ResizeObserver(fit).observe(canvas);
  window.TEKTON_ZOOM = { draw: (a, t = 12) => { fit(); return draw(a, t, [0, 0]); }, finish: () => { const b = new Uint8Array(4); gl.readPixels(0, 0, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, b); }, tris: () => tris, zoom: () => zoom, gl };
  if (q.has('still')) { window.READY = true; return; }
  const move = r => { want = zoom.pinch(want, r); };
  canvas.addEventListener('wheel', e => { e.preventDefault(); move(Math.exp(-e.deltaY * (e.ctrlKey ? 0.012 : 0.0022))); }, { passive: false });
  const fingers = new Map(); let gap = 0;
  canvas.addEventListener('pointerdown', e => { canvas.setPointerCapture(e.pointerId); fingers.set(e.pointerId, [e.clientX, e.clientY]); gap = 0; });
  canvas.addEventListener('pointermove', e => { const o = fingers.get(e.pointerId); if (!o) return; const v = zoom.at(z), m = v.across / Math.min(canvas.clientWidth, canvas.clientHeight); if (fingers.size === 1) { pan[0] -= (e.clientX - o[0]) * m; pan[1] += (e.clientY - o[1]) * m; const s = C.r / C.homeR; pan[0] = Math.max(-C.w * s / 2, Math.min(C.w * s / 2, pan[0])); pan[1] = Math.max(-C.h * s / 4, Math.min(C.h * s / 4, pan[1])); }
    fingers.set(e.pointerId, [e.clientX, e.clientY]); if (fingers.size === 2) { const [a, b] = [...fingers.values()], g = Math.hypot(a[0] - b[0], a[1] - b[1]); if (gap) move(g / gap); gap = g; } });
  for (const n of ['pointerup', 'pointercancel']) canvas.addEventListener(n, e => { fingers.delete(e.pointerId); gap = 0; });
  addEventListener('keydown', e => { if (e.key === 'ArrowDown' || e.key === '-') move(0.8); if (e.key === 'ArrowUp' || e.key === '=') move(1.25); });
  if (q.has('stats')) stats.style.display = 'block'; let last = performance.now();
  const loop = now => { const dt = Math.min(0.1, (now - last) / 1000); last = now; if (q.has('play')) want = 0.5 - 0.5 * Math.cos(now / 9000); z += (want - z) * (1 - Math.exp(-dt * 9)); if (z < 0.86) pan = pan.map(p => p * Math.exp(-dt * 4)); const v = draw(z, now / 1000, pan);
    if (q.has('stats')) { fps.push(dt * 1000); if (fps.length > 60) fps.shift(); stats.textContent = `zoom ${z.toFixed(3)}  across ${v.across < 2000 ? v.across.toFixed(0) + ' m' : (v.across / 1000).toFixed(1) + ' km'}\ntilt ${v.tilt.toFixed(1)}  drawn ${v.drawn.toFixed(2)}\n${(fps.reduce((a, b) => a + b) / fps.length).toFixed(1)} ms  ${(tris / 1000).toFixed(0)}k triangles`; } requestAnimationFrame(loop); };
  requestAnimationFrame(loop); window.READY = true;
})().catch(e => { window.FAILED = String(e && e.stack || e); console.error(e); });
