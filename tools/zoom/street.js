// The street level: the houses, floor, grass and light about the door, and a pair of eyes that can walk there. docs/ZOOM.md
window.STREET = (gl, h) => {
  'use strict';
  const NEAR = window.TEKTON_NEAR; if (!NEAR || !NEAR.stand) return null;
  const { program, texture, attrs, S, meta, where, houses } = h, Pn = {}, D = NEAR.door, at = [D[0], NEAR.base, D[1], NEAR.unit], size = NEAR.floor.n, FH = (size - 1) * NEAR.floor.step / 2;
  const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]], unit = a => { const l = Math.hypot(...a); return a.map(v => v / l); };
  const me = { NEAR, at, ready: false, shown: 0, hole: 0, floor: null, full: new Set(NEAR.full) };

  // ---------- on foot ----------
  // a wall is a wall: nobody comes nearer than this to one, and a slide along it is as good as a step
  const ROOM = 0.42, LEASH = 48, walls = meta.buildings.filter(([, r]) => r.some(q => Math.hypot(q[0] - D[0], q[1] - D[1]) < 90)).map(b => b[1]);
  const posts = NEAR.trees.map(t => [t[1], t[3], 0.55]).concat(NEAR.placed.filter(p => ['rock', 'bench', 'firewood', 'shrub'].includes(p[0])).map(p => [p[1], p[3], 0.4]));
  me.clear = (x, z) => {
    let m = 1e9; for (const r of walls) { let c = false; for (let i = 0, j = r.length - 1; i < r.length; j = i++) { const ax = r[j][0], az = r[j][1], dx = r[i][0] - ax, dz = r[i][1] - az, t = Math.max(0, Math.min(1, ((x - ax) * dx + (z - az) * dz) / (dx * dx + dz * dz || 1))); m = Math.min(m, Math.hypot(ax + dx * t - x, az + dz * t - z)); if ((r[i][1] > z) !== (az > z) && x < (ax - r[i][0]) * (z - r[i][1]) / (az - r[i][1]) + r[i][0]) c = !c; } if (c) return -m; }
    for (const p of posts) m = Math.min(m, Math.hypot(p[0] - x, p[1] - z) - p[2] + ROOM); return m; };
  me.ground = (x, z) => { if (!me.floor) return NEAR.base; const u = Math.max(0, Math.min(size - 1.001, (x - D[0] + FH) / NEAR.floor.step)), v = Math.max(0, Math.min(size - 1.001, (D[1] + FH - z) / NEAR.floor.step)), i = u | 0, j = v | 0, a = u - i, b = v - j, k = j * size + i, q = me.floor; return (q[k] * (1 - a) + q[k + 1] * a) * (1 - b) + (q[k + size] * (1 - a) + q[k + size + 1] * a) * b; };
  me.walker = { at: [...NEAR.stand.at], heading: NEAR.stand.heading, tilt: -5, foot: null, speed: [0, 0], stride: 0 };
  me.put = s => { Object.assign(me.walker, { at: [...s.at], heading: s.heading, tilt: -5, foot: null, speed: [0, 0] }); };
  // the open ground nearest a place, and the way to face there: room ahead, the mountain if it can be had, else the way you came
  me.spot = (x, z, way) => {
    let best = null; const dx = x - D[0], dz = z - D[1], l = Math.hypot(dx, dz), most = LEASH - 1; if (l > most) { x = D[0] + dx / l * most; z = D[1] + dz / l * most; }
    for (let r = 0; r < 60 && !best; r += .8) for (let i = 0, n = Math.max(1, Math.ceil(r * 5)); i < n; i++) { const a = i / n * 6.2832, p = [x + Math.cos(a) * r, z + Math.sin(a) * r]; if (Math.hypot(p[0] - D[0], p[1] - D[1]) > most) continue; const c = me.clear(...p); if (c > 1.5 && (!best || c > best.c)) best = { c, at: p }; }
    if (!best) return NEAR.stand; const peak = Math.atan2(NEAR.peak[0] - best.at[0], NEAR.peak[2] - best.at[1]), off = (a, b) => Math.abs(Math.atan2(Math.sin(a - b), Math.cos(a - b))); let top = -1e9, h = 0;
    for (let i = 0; i < 48; i++) { const a = i / 48 * 6.2832, room = b => { let t = 1; while (t < 16 && me.clear(best.at[0] + Math.sin(b) * t, best.at[1] + Math.cos(b) * t) > .5) t += .7; return t; }, s = Math.min(room(a), room(a + .3), room(a - .3)) + room(a + Math.PI) * .15 - off(a, peak) * 3.2 - off(a, way / 57.2958) * 1.6; if (s > top) { top = s; h = a; } }
    return { at: best.at, heading: h * 57.2958 }; };
  me.step = (dt, go) => {      // go: [aside, ahead], 0 to 1; slow to start, soft to stop, about a stroll
    const w = me.walker, a = w.heading * Math.PI / 180, want = [Math.sin(a) * go[1] + Math.cos(a) * go[0], Math.cos(a) * go[1] - Math.sin(a) * go[0]], k = 1 - Math.exp(-dt * 6); for (let i = 0; i < 2; i++) w.speed[i] += (want[i] * 1.9 - w.speed[i]) * k;
    let left = Math.hypot(...w.speed) * dt; w.stride += left; const parts = Math.max(1, Math.ceil(left / 0.12));
    for (let n = 0; n < parts; n++) for (const i of [0, 1]) { const to = [...w.at]; to[i] += w.speed[i] * dt / parts; if ((me.clear(...to) >= ROOM || me.clear(...to) > me.clear(...w.at)) && Math.hypot(to[0] - D[0], to[1] - D[1]) < LEASH) w.at = to; else w.speed[i] *= 0.5; }
    const g = me.ground(...w.at); w.foot = w.foot === null ? g : w.foot + (g - w.foot) * (1 - Math.exp(-dt * 10)); };
  me.who = aspect => { const w = me.walker, f = w.foot === null ? me.ground(...w.at) : w.foot; return { eye: [w.at[0], f + 1.62 + Math.sin(w.stride * 4.4) * 0.012 * Math.min(1, Math.hypot(...w.speed)), w.at[1]], heading: w.heading, tilt: w.tilt, fov: aspect < 1 ? 66 : 54 }; };
  // the outdoor camera, standing behind and above the same spot and facing the same way
  me.above = () => { const s = NEAR.stand, a = s.heading * Math.PI / 180, g = me.ground(...s.at); return { eye: [s.at[0] - Math.sin(a) * 7.9, g + 10.5, s.at[1] - Math.cos(a) * 7.9], look: [s.at[0], g + 0.9, s.at[1]] }; };

  // ---------- the sun's own view of the village, drawn once ----------
  let sun = [0, 1, 0]; const ortho = (mid, half, deep) => { const r = unit(cross([0, 1, 0], sun)), u = cross(sun, r); const m = (s, o) => { const a = r.map(v => v / half * s), b = u.map(v => v / half * s), c = sun.map(v => -v / deep * s); return [a[0], b[0], c[0], 0, a[1], b[1], c[1], 0, a[2], b[2], c[2], 0, -dot(a, mid) + o, -dot(b, mid) + o, -dot(c, mid) + o, 1]; }; return { draw: m(1, 0), read: m(0.5, 0.5) }; };
  const shadeMap = (name, n) => { texture(name, n, n, null, { fmt: [gl.DEPTH_COMPONENT16, gl.DEPTH_COMPONENT, gl.UNSIGNED_SHORT], mip: false, mem: 2 }); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_COMPARE_MODE, gl.COMPARE_REF_TO_TEXTURE); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_COMPARE_FUNC, gl.LEQUAL); const f = gl.createFramebuffer(); gl.bindFramebuffer(gl.FRAMEBUFFER, f); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.TEXTURE_2D, h.units[name].t, 0); gl.drawBuffers([gl.NONE]); gl.readBuffer(gl.NONE); gl.viewport(0, 0, n, n); gl.clearDepth(1); gl.clear(gl.DEPTH_BUFFER_BIT); return f; };
  const N = 2048, NF = 1536, fb = { F: shadeMap('uShadeF', NF), N: shadeMap('uShadeN', N) }; Pn.shade = program(S.shadeV, S.shadeF);
  const cast = (f, m, list, n) => { gl.bindFramebuffer(gl.FRAMEBUFFER, f); gl.viewport(0, 0, n, n); gl.enable(gl.DEPTH_TEST); gl.depthMask(true); gl.clear(gl.DEPTH_BUFFER_BIT); gl.useProgram(Pn.shade.p); gl.uniformMatrix4fv(Pn.shade.u.uView, false, m); gl.enable(gl.POLYGON_OFFSET_FILL); gl.polygonOffset(1.5, 2); for (const [vao, where_, go] of list) { gl.uniform4fv(Pn.shade.u.uAt, where_); gl.bindVertexArray(vao); go(); } gl.disable(gl.POLYGON_OFFSET_FILL); gl.bindFramebuffer(gl.FRAMEBUFFER, null); };
  const far = [houses.v, [0, 0, 0, 1], () => gl.drawArrays(gl.TRIANGLES, 0, houses.count)];
  // when the sun or the moon has moved a third of a degree the two maps are drawn again; otherwise they cost nothing
  let full = false; me.relight = dir => {
    const moved = dot(sun, dir) < .999983, first = me.ready && !full; if (!moved && !first) return; if (moved) { sun = unit(dir); me.litF = ortho([D[0], NEAR.base, D[1]], 420, 900); me.litN = ortho([D[0], NEAR.base + 3, D[1]], 66, 160); gl.disable(gl.BLEND); cast(fb.F, me.litF.draw, [far], NF); }
    if (me.ready) { full = true; cast(fb.N, me.litN.draw, [[mesh.v, at, () => gl.drawElements(gl.TRIANGLES, NEAR.tris * 3, gl.UNSIGNED_INT, 0)], [houses.v, [0, 0, 0, 1], () => houses.tiles.forEach(t => { if (!t.near) gl.drawArrays(gl.TRIANGLES, t.from, t.count); })]], N); } gl.bindVertexArray(null); };

  // ---------- what comes over the wire ----------
  const unzip = async b => new Uint8Array(await new Response(new Blob([b]).stream().pipeThrough(new DecompressionStream('gzip'))).arrayBuffer());
  const array = (v, i, buf, n, type, norm, stride, off, each = 0) => { gl.bindVertexArray(v); gl.bindBuffer(gl.ARRAY_BUFFER, buf); gl.enableVertexAttribArray(i); gl.vertexAttribPointer(i, n, type, norm, stride, off); if (each) gl.vertexAttribDivisor(i, each); };
  const buffer = (d, kind = gl.ARRAY_BUFFER, use = gl.STATIC_DRAW) => { const b = gl.createBuffer(); if (kind === gl.ELEMENT_ARRAY_BUFFER) { gl.bindBuffer(kind, b); } else gl.bindBuffer(kind, b); gl.bufferData(kind, d, use); return b; };
  let mesh, disc, blade, tufts;
  me.load = async () => {
    const got = await fetch(where + '/near.bin'); if (!got.ok) throw new Error('near.bin ' + got.status); const whole = await got.arrayBuffer(), B = {}; await Promise.all(NEAR.blobs.map(async ([k, o, n]) => { B[k] = await unzip(whole.slice(o, o + n)); }));
    const LAYERS = 12, arrays = [['uSurf', 768, '', gl.RGBA8, gl.RGBA, 4], ['uFace', 384, 'n', gl.RG8, gl.RG, 2]]; for (const [name, n, tail, inner, fmt, deep] of arrays) { const t = gl.createTexture(); h.claim(name, t, LAYERS * n * n * deep * 1.34); gl.bindTexture(gl.TEXTURE_2D_ARRAY, t); gl.texStorage3D(gl.TEXTURE_2D_ARRAY, Math.floor(Math.log2(n)) + 1, inner, n, n, LAYERS); gl.texParameteri(gl.TEXTURE_2D_ARRAY, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR); const e = gl.getExtension('EXT_texture_filter_anisotropic'); if (e) gl.texParameterf(gl.TEXTURE_2D_ARRAY, e.TEXTURE_MAX_ANISOTROPY_EXT, 4);
      const ims = await Promise.all(Array.from({ length: LAYERS }, async (_, i) => createImageBitmap(await (await fetch(`${window.TEKTON_SURFACES || 'data/near'}/${i}${tail}.jpg`)).blob(), { resizeWidth: n, resizeHeight: n, resizeQuality: 'high' }))); gl.activeTexture(gl.TEXTURE0 + h.units[name].i); gl.bindTexture(gl.TEXTURE_2D_ARRAY, t); ims.forEach((im, i) => { gl.texSubImage3D(gl.TEXTURE_2D_ARRAY, 0, 0, 0, i, n, n, 1, fmt, gl.UNSIGNED_BYTE, im); im.close(); }); gl.generateMipmap(gl.TEXTURE_2D_ARRAY); }
    const fh = new Int16Array(B.floor.buffer), F = new Float32Array(fh.length); for (let i = 0; i < F.length; i++) F[i] = fh[i] * NEAR.unit + NEAR.base; me.floor = F; texture('uFloor', size, size, F, { fmt: [gl.R32F, gl.RED, gl.FLOAT], near: true }); texture('uMade', size, size, B.made); texture('uGlow', size, size, B.light);
    { const v = gl.createVertexArray(), b = buffer(B.verts); array(v, 0, b, 4, gl.SHORT, false, 20, 0); array(v, 1, b, 4, gl.BYTE, true, 20, 8); array(v, 2, b, 2, gl.SHORT, false, 20, 12); array(v, 3, b, 4, gl.UNSIGNED_BYTE, true, 20, 16); buffer(new Uint32Array(B.index.buffer), gl.ELEMENT_ARRAY_BUFFER); mesh = { v, bytes: B.verts.length + B.index.length }; }
    { // the floor: rings that widen outward
      const rs = [0]; let r = 0; while (r < 62.5) { r += Math.min(1.7, 0.22 + r * 0.030); rs.push(r); } const A = 144, p = new Float32Array(rs.length * A * 2), ix = []; rs.forEach((q, j) => { for (let i = 0; i < A; i++) { const a = (i + (j & 1) * 0.5) / A * 6.28318530718; p[(j * A + i) * 2] = Math.cos(a) * q; p[(j * A + i) * 2 + 1] = Math.sin(a) * q; } });
      for (let j = 0; j + 1 < rs.length; j++) for (let i = 0; i < A; i++) { const i1 = (i + 1) % A, a = j * A + i, b = j * A + i1, c = a + A, d = b + A; if (j & 1) ix.push(a, c, b, b, c, d); else ix.push(a, c, d, a, d, b); } const v = gl.createVertexArray(); array(v, 0, buffer(p), 2, gl.FLOAT, false, 0, 0); buffer(new Uint16Array(ix), gl.ELEMENT_ARRAY_BUFFER); disc = { v, count: ix.length }; }
    { // two clumps: many bent blades for under the eye, few broad ones for farther off
      const clump = (n, bends, wide, s0) => { const p = []; let s = s0; const R = () => (s = (s * 16807) % 2147483647) / 2147483647; for (let k = 0; k < n; k++) { const a = R() * 6.283, d = Math.sqrt(R()) * 0.13, x = Math.cos(a) * d, z = Math.sin(a) * d; let l = [x, z, -wide, 0], r = [x, z, wide, 0]; for (let q = 1; q <= bends; q++) { const t = q / bends; if (q === bends) p.push(...l, ...r, x, z, 0, 1); else { const l1 = [x, z, -wide, t], r1 = [x, z, wide, t]; p.push(...l, ...r, ...r1, ...l, ...r1, ...l1); l = l1; r = r1; } } } return new Float32Array(p); };
      tufts = new Int16Array(B.grass.buffer); blade = [clump(15, 3, 1, 71), clump(8, 1, 1.9, 1234)].map(d => { const v = gl.createVertexArray(); array(v, 0, buffer(d), 4, gl.FLOAT, false, 0, 0); const b = buffer(NEAR.tufts * 12, gl.ARRAY_BUFFER, gl.DYNAMIC_DRAW); array(v, 1, b, 3, gl.SHORT, false, 12, 0, 1); array(v, 2, b, 3, gl.SHORT, false, 12, 6, 1); return { v, b, verts: d.length / 4, n: 0, list: new Int16Array(NEAR.tufts * 6) }; }); }
    gl.bindVertexArray(null); for (const [k, a, b] of [['near', S.nearV, S.nearF], ['floor', S.floorV, S.floorF], ['grass', S.grassV, S.grassF]]) Pn[k] = program(a, b);
    gl.bindVertexArray(null); me.ready = true;
  };

  // ---------- one frame ----------
  let last = null;
  me.draw = (use, v, cam, seen, count) => {
    const show = me.shown; if (!me.ready || show <= 0) return; const own = { uShow: show, uAt: at, uFloorIs: [size, NEAR.floor.step] };
    use(Pn.near, own); gl.bindVertexArray(mesh.v); let from = -1, n = 0; const flush = () => { if (n) { gl.drawElements(gl.TRIANGLES, n, gl.UNSIGNED_INT, from * 4); count(n / 3); } from = -1; n = 0; };
    for (const [a, c, b] of NEAR.tiles) { if (!seen(b)) { flush(); continue; } if (from < 0) from = a; n += c; } flush();
    if (v.across < 170 || v.afoot > 0) {      // grass only where it can be told from the ground
      const e = v.eye, f = v.forward, moved = !last || Math.hypot(e[0] - last[0], e[1] - last[1], e[2] - last[2]) > 0.35 || dot(f, last[3]) < 0.9995; const SPLIT = 11 + 2 * v.afoot, OUT = 52;
      if (moved) { last = [...e, [...f]]; const wide = Math.tan(v.fov * Math.PI / 360) * Math.hypot(1, v.aspect) + 0.12, near = Math.cos(Math.atan(wide)); for (const b of blade) b.n = 0;
        for (let i = 0; i < NEAR.tufts; i++) { const q = i * 6, x = at[0] + tufts[q] * at[3] - e[0], y = at[1] + tufts[q + 1] * at[3] - e[1], z = at[2] + tufts[q + 2] * at[3] - e[2], d = Math.hypot(x, y, z); if (d > OUT || (d > 1.5 && (x * f[0] + y * f[1] + z * f[2]) / d < near)) continue; const g = blade[d < SPLIT ? 0 : 1]; if (d >= SPLIT * 2.4 && i % 2) continue; g.list.set(tufts.subarray(q, q + 6), g.n++ * 6); }
        for (const b of blade) if (b.n) { gl.bindBuffer(gl.ARRAY_BUFFER, b.b); gl.bufferSubData(gl.ARRAY_BUFFER, 0, b.list, 0, b.n * 6); } }
      gl.disable(gl.CULL_FACE); const tall = v.afoot > 0 ? 1 : Math.max(0, Math.min(1, (170 - v.across) / 90)); blade.forEach((b, i) => { if (!b.n) return; use(Pn.grass, { ...own, uThin: [i ? 1 : 1, OUT], uTall: tall }); gl.bindVertexArray(b.v); gl.drawArraysInstanced(gl.TRIANGLES, 0, b.verts, b.n); count(b.verts / 3 * b.n); }); }
    use(Pn.floor, own); gl.bindVertexArray(disc.v); gl.drawElements(gl.TRIANGLES, disc.count, gl.UNSIGNED_SHORT, 0); count(disc.count / 3);
  };
  return me;
};
