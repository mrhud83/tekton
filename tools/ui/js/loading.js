// The first launch: the island is drawn in ink while it is being made.
// Each stage on the page is a real stage of the build, and each count is the true count of the sample.
// In this prototype only the clock is acted: the real build reports its own progress.
(function () {
  'use strict';
  const H = window.Hand, { rng, noise, fbm, lerp, clamp, smooth, pen, wash, blobPts, tracePts, ring } = H;
  const INK = '#2a1e15', PENCIL = '#6a5a48', RUST = '#7c3016';

  const STAGES = [
    { key: 'streets', from: 0.02, to: 0.13 },
    { key: 'ground', from: 0.13, to: 0.24 },
    { key: 'shore', from: 0.24, to: 0.37 },
    { key: 'roofs', from: 0.37, to: 0.72 },
    { key: 'trees', from: 0.72, to: 0.83 },
    { key: 'sea', from: 0.83, to: 0.95 },
    { key: 'hearth', from: 0.95, to: 1.0 }
  ];

  // box: where on the page the finished island sits (points). Z: how much closer the drawing starts.
  function build(box, dpr, home) {
    const data = window.OLD_TOWN, Z = 2.5;
    const C = [0, 330], EA = 780, EB = 1330;              // the island's middle and reach, in metres
    // the shore: an uneven round, pushed out wherever the map still has a roof
    const N = 240, need = new Float32Array(N);
    for (const b of data.b) for (let i = 0; i < b.length; i += 2) {
      const dx = b[i] - C[0], dy = b[i + 1] - C[1], a = Math.atan2(dy, dx), k = ((Math.round(a / (2 * Math.PI) * N) % N) + N) % N;
      const d = Math.hypot(dx, dy) + 90;
      for (let j = -9; j <= 9; j++) { const kk = (k + j + N) % N; need[kk] = Math.max(need[kk], d - j * j * 2.2); }
    }
    const shore = [];
    for (let i = 0; i < N; i++) {
      const a = i / N * Math.PI * 2, ca = Math.cos(a), sa = Math.sin(a);
      let rr = 1 / Math.sqrt((ca / EA) * (ca / EA) + (sa / EB) * (sa / EB));
      rr *= 0.78 + 0.46 * fbm(ca * 1.7 + 3, sa * 1.7 + 8, 77, 4);
      const bite = Math.exp(-Math.pow((a - Math.PI * 1.42) / 0.16, 2)) * 120 + Math.exp(-Math.pow((a - Math.PI * 0.2) / 0.2, 2)) * 210;   // a harbour, and a bay
      rr = Math.max(rr - bite, need[i] + 40 * fbm(ca * 2.6, sa * 2.6, 83, 3));
      rr += (fbm(ca * 7 + 1, sa * 7, 81, 3) - 0.5) * 130 + (fbm(ca * 19, sa * 19 + 4, 85, 2) - 0.5) * 46;   // capes, coves and the small teeth of a real coast
      shore.push([C[0] + ca * rr, C[1] + sa * rr]);
    }
    let x0 = 1e9, x1 = -1e9, y0 = 1e9, y1 = -1e9;
    for (const p of shore) { x0 = Math.min(x0, p[0]); x1 = Math.max(x1, p[0]); y0 = Math.min(y0, p[1]); y1 = Math.max(y1, p[1]); }
    const pad = 80;
    const k = Math.min(box.w / (x1 - x0 + pad * 2), box.h / (y1 - y0 + pad * 2));     // points per metre when finished
    const mx = (x0 + x1) / 2, my = (y0 + y1) / 2;
    // finished-page position of a world point
    const page = (x, y) => [box.x + box.w / 2 + (x - mx) * k, box.y + box.h / 2 - (y - my) * k];
    // the ink is kept on its own sheet, Z times finer, so the close view at the start is sharp
    const cw = Math.ceil(box.w * Z * dpr), ch = Math.ceil(box.h * Z * dpr);
    const cv = document.createElement('canvas'); cv.width = cw; cv.height = ch;
    const ctx = cv.getContext('2d');
    const q = Z * dpr;                 // sheet pixels per page point
    // a drawn map is never square to the sheet: everything bends a little, lanes and roofs together
    const bend = (x, y) => [x + (fbm(x / 310 + 5, y / 310, 201, 3) - 0.5) * 70, y + (fbm(x / 310, y / 310 + 9, 207, 3) - 0.5) * 70];
    const P = (x0, y0) => { const b = bend(x0, y0), p = page(b[0], b[1]); return [(p[0] - box.x) * q, (p[1] - box.y) * q]; };
    // how far the surveyed streets reach before they thin to tracks: an uneven edge, not the square of the data
    const reach = (x, y) => { const a = Math.atan2(y, x); return Math.hypot(x, y) / (330 + 150 * fbm(Math.cos(a) * 1.4 + 2, Math.sin(a) * 1.4, 211, 3)); };
    const m = k * q;                   // sheet pixels per metre
    const items = [];
    const add = (at, fn) => items.push({ at, fn });
    const inStage = (key, f) => { const s = STAGES.find(s2 => s2.key === key); return lerp(s.from, s.to, f); };
    const r = rng('island');

    // --- 1 the streets you know: light, as if in pencil, nearest home first
    const streets = data.s.map((s, i) => { const pts = []; for (let j = 2; j < s.length; j += 2) pts.push([s[j], s[j + 1]]); return { pts, kind: s[0], i, d: Math.hypot(pts[0][0] - home[0], pts[0][1] - home[1]) }; }).sort((a, b) => a.d - b.d);
    streets.forEach((s, n) => add(inStage('streets', n / streets.length), () => {
      // walked in short lengths, so a lane can thin and give out where the survey ends
      const fine = H.resample(s.pts, 14);
      let run = [];
      const flush = (edge) => { if (run.length > 1) pen(ctx, run.map(p => P(p[0], p[1])), { w: (s.kind === 'm' ? 1.5 : s.kind === 'r' ? 1.1 : 0.7) * dpr * (edge ? 0.7 : 1), color: PENCIL, alpha: (s.kind === 't' ? 0.5 : 0.75) * (edge ? 0.6 : 1), seed: 'st' + s.i + run.length, wobble: 0.8 * dpr, taper: edge ? 0.5 : 0.1, dry: edge ? 1 : 0.7, step: 2.2 }); run = []; };
      for (const p of fine) {
        const rc = reach(p[0], p[1]);
        if (rc > 1.12 + noise(s.i, 3, 5) * 0.2) { flush(true); continue; }
        run.push(p);
      }
      flush(false);
    }));

    // --- 2 the lie of the ground: the old cone to the north, its spurs, and the fall of the slopes
    const cone = [40, C[1] + 640], cw2 = 400, chh = 330;
    const coneLines = [];
    const rimL = [cone[0] - cw2 * 0.24, cone[1] + chh], rimR = [cone[0] + cw2 * 0.2, cone[1] + chh * 0.9];
    coneLines.push([[cone[0] - cw2, cone[1] - 20], [cone[0] - cw2 * 0.62, cone[1] + chh * 0.34], [cone[0] - cw2 * 0.4, cone[1] + chh * 0.72], rimL]);
    coneLines.push([rimR, [cone[0] + cw2 * 0.42, cone[1] + chh * 0.6], [cone[0] + cw2 * 0.7, cone[1] + chh * 0.26], [cone[0] + cw2 * 1.08, cone[1] - 40]]);
    coneLines.push([rimL, [cone[0] - cw2 * 0.12, cone[1] + chh * 0.84], [cone[0] + cw2 * 0.03, cone[1] + chh * 0.93], [cone[0] + cw2 * 0.1, cone[1] + chh * 0.8], rimR]);   // the broken lip
    coneLines.forEach((l, n) => add(inStage('ground', n * 0.08), () => pen(ctx, l.map(p => P(p[0], p[1])), { w: 1.7 * dpr, color: INK, seed: 'cone' + n, wobble: 1.1 * dpr, pool: true, step: 2 })));
    for (let n = 0; n < 46; n++) {      // hachure down the flanks, thicker on the side away from the light
      const t = r(), left = n % 3 !== 0, top = left ? [lerp(cone[0] - cw2 * 0.85, rimL[0], t), lerp(cone[1] + 60, rimL[1], t)] : [lerp(rimR[0], cone[0] + cw2 * 0.9, t), lerp(rimR[1], cone[1] + 40, t)];
      const len = 40 + r() * 110 * (left ? 1 : 0.7);
      add(inStage('ground', 0.25 + r() * 0.4), () => pen(ctx, [P(top[0] + (left ? 12 : -12), top[1] - 8), P(top[0] + (left ? 30 : -24) + (r() - 0.5) * 20, top[1] - len)], { w: (left ? 1.0 : 0.7) * dpr, color: INK, alpha: 0.8, seed: 'hach' + n, wobble: 0.7 * dpr, taper: 0.5, step: 2 }));
    }
    add(inStage('ground', 0.3), () => pen(ctx, [P(cone[0] - 10, cone[1] + chh * 0.95), P(cone[0] - 2, cone[1] + chh * 1.14), P(cone[0] - 22, cone[1] + chh * 1.3), P(cone[0] - 4, cone[1] + chh * 1.5)], { w: 0.9 * dpr, color: PENCIL, alpha: 0.7, seed: 'steam', wobble: 0.5 * dpr, taper: 0.6, step: 2, dry: 0.6 }));
    // spurs and lesser heights, each a different shape
    const spurs = [[-430, C[1] + 470, 120, 66], [420, C[1] + 380, 84, 44], [300, C[1] + 1010, 70, 34]];
    spurs.forEach((s, n) => {
      add(inStage('ground', 0.45 + n * 0.08), () => {
        const lean = (noise(n, 2, 5) - 0.5) * 0.6;
        pen(ctx, [P(s[0] - s[2], s[1]), P(s[0] - s[2] * 0.4, s[1] + s[3] * 0.6), P(s[0] + s[2] * lean, s[1] + s[3]), P(s[0] + s[2] * 0.5, s[1] + s[3] * 0.42), P(s[0] + s[2] * 1.1, s[1] - 6)], { w: 1.3 * dpr, color: INK, seed: 'spur' + n, wobble: 1.2 * dpr, step: 2 });
        for (let j = 0; j < 5; j++) pen(ctx, [P(s[0] - s[2] * (0.7 - j * 0.14), s[1] + s[3] * (0.2 + j * 0.15)), P(s[0] - s[2] * (0.6 - j * 0.14), s[1] - 6 - j * 3)], { w: 0.8 * dpr, color: INK, alpha: 0.7, seed: 'sph' + n + j, wobble: 0.6 * dpr, taper: 0.5, step: 2 });
      });
    });
    // form lines where the mapped ground falls: short, uneven, gathered on the steeper side
    for (let n = 0; n < 70; n++) {
      const x = (r() * 2 - 1) * 520, y = -430 + r() * 900;
      if (fbm(x / 260, y / 260, 19, 3) < 0.52) continue;
      const a = fbm(x / 400, y / 400, 23, 2) * 3 + 0.4, l = 18 + r() * 44;
      add(inStage('ground', 0.6 + r() * 0.4), () => pen(ctx, [P(x, y), P(x + Math.cos(a) * l * 0.5, y + Math.sin(a) * l * 0.5 + 5), P(x + Math.cos(a) * l, y + Math.sin(a) * l)], { w: 0.6 * dpr, color: PENCIL, alpha: 0.55, seed: 'form' + n, wobble: 0.6 * dpr, taper: 0.4, step: 2 }));
    }

    // --- 3 a shore, where the map gives out: one line walked right round, then the cliffs
    const SEG = 60, start = Math.round(N * 0.74);
    for (let n = 0; n < SEG; n++) {
      const a = start + Math.floor(n * N / SEG), b = start + Math.floor((n + 1) * N / SEG) + 1, pts = [];
      for (let j = a; j <= b; j++) { const p = shore[j % N]; pts.push(P(p[0], p[1])); }
      add(inStage('shore', n / SEG * 0.8), () => pen(ctx, pts, { w: 1.9 * dpr, color: INK, seed: 'shore' + n, wobble: 1.0 * dpr, taper: 0, step: 2, free: true }));
    }
    for (let n = 0; n < 170; n++) {
      const j = (r() * N) | 0, p = shore[j], a = Math.atan2(p[1] - C[1], p[0] - C[0]);
      const cliff = fbm(Math.cos(a) * 2.2, Math.sin(a) * 2.2, 55, 3);
      if (cliff < 0.5) continue;        // cliffs stand in stretches; the rest is low shore
      const l = 14 + r() * 26;
      add(inStage('shore', 0.8 + r() * 0.2), () => pen(ctx, [P(p[0] - Math.cos(a) * 4, p[1] - Math.sin(a) * 4), P(p[0] - Math.cos(a) * l + (r() - 0.5) * 8, p[1] - Math.sin(a) * l - 6)], { w: 0.9 * dpr, color: INK, alpha: 0.85, seed: 'clf' + n, wobble: 0.5 * dpr, taper: 0.5, step: 2 }));
    }
    // sea stacks off the north-west, no two the same size or the same way apart, and one alone to the south-east
    for (const [af, out, size] of [[0.705, 70, 26], [0.722, 150, 11], [0.76, 96, 17], [0.768, 210, 7], [0.81, 60, 9], [1.83, 130, 14]]) {
      const a = Math.PI * af, j = Math.round(a / (2 * Math.PI) * N) % N, p = shore[j];
      const sx = p[0] + Math.cos(a) * out, sy = p[1] + Math.sin(a) * out, rr = size * m, n = af;
      add(inStage('shore', 0.9 + noise(af * 9, 1, 3) * 0.1), () => { const pp = P(sx, sy); const bp = blobPts(pp[0], pp[1], rr, 'stack' + n, 0.5, 9).map(q2 => [q2[0], pp[1] + (q2[1] - pp[1]) * 0.8]); bp.push(bp[0]); pen(ctx, bp, { w: 1.2 * dpr, color: INK, seed: 'stk' + n, wobble: 0.3 * dpr, step: 1.6, free: true }); for (let k = 0; k < 3; k++) pen(ctx, [[pp[0] - rr * (0.5 - k * 0.3), pp[1] - rr * 0.3], [pp[0] - rr * (0.3 - k * 0.3), pp[1] + rr * 0.55]], { w: 0.8 * dpr, color: INK, alpha: 0.8, seed: 'stkh' + n + k, wobble: 0.2 }); });
    }

    // --- 4 roofs, each on its own footprint, home first and outward
    const roofs = data.b.map((b, i) => { let cx = 0, cy = 0; for (let j = 0; j < b.length; j += 2) { cx += b[j]; cy += b[j + 1]; } cx /= b.length / 2; cy /= b.length / 2; return { b, i, d: Math.hypot(cx - home[0], cy - home[1]) }; }).sort((a, b) => a.d - b.d);
    roofs.forEach((h, n) => add(inStage('roofs', n / roofs.length), () => {
      const b = h.b, np = b.length / 2;
      let cx = 0, cy = 0; for (let j = 0; j < b.length; j += 2) { cx += b[j]; cy += b[j + 1]; } cx /= np; cy /= np;
      let best = 0, ux = 1, uy = 0, per = 0;
      for (let j = 0; j < np; j++) { const x1 = b[j * 2], y1 = b[j * 2 + 1], x2 = b[((j + 1) % np) * 2], y2 = b[((j + 1) % np) * 2 + 1], l = Math.hypot(x2 - x1, y2 - y1); per += l; if (l > best) { best = l; ux = (x2 - x1) / l; uy = (y2 - y1) / l; } }
      let u0 = 0, u1 = 0, v0 = 0, v1 = 0;
      for (let j = 0; j < np; j++) { const dx = b[j * 2] - cx, dy = b[j * 2 + 1] - cy, u = dx * ux + dy * uy, v = -dx * uy + dy * ux; u0 = Math.min(u0, u); u1 = Math.max(u1, u); v0 = Math.min(v0, v); v1 = Math.max(v1, v); }
      const wide = v1 - v0, jit = (k) => (noise(h.i, k, 7) - 0.5) * 2.4;
      if (wide > 17) {       // a big footprint is outlined and hatched, as a yard of joined sheds would be
        const ring2 = []; for (let j = 0; j <= np; j++) ring2.push(P(b[(j % np) * 2] + jit(j), b[(j % np) * 2 + 1] + jit(j + 40)));
        pen(ctx, ring2, { w: 0.9 * dpr, color: INK, seed: 'big' + h.i, wobble: 0.3 * dpr, step: 1.6, free: true, taper: 0.05 });
        const rows = Math.max(2, Math.round(wide / 7));
        for (let k = 1; k < rows; k++) { const v = lerp(v0, v1, k / rows) + jit(k + 9); pen(ctx, [P(cx + (u0 + 2) * ux - v * uy, cy + (u0 + 2) * uy + v * ux), P(cx + (u1 - 2) * ux - v * uy, cy + (u1 - 2) * uy + v * ux)], { w: 0.75 * dpr, color: INK, alpha: 0.7, seed: 'bigh' + h.i + k, wobble: 0.35 * dpr, step: 1.6, dry: 1, taper: 0.3 }); }
        return;
      }
      const vm = (v0 + v1) / 2 + jit(3) * 0.4, a0 = u0 + wide * 0.22, a1 = u1 - wide * 0.22;
      pen(ctx, [P(cx + a0 * ux - vm * uy + jit(1), cy + a0 * uy + vm * ux + jit(2)), P(cx + a1 * ux - vm * uy + jit(4), cy + a1 * uy + vm * ux + jit(5))], { w: Math.max(1.1 * dpr, wide * m * (0.62 + noise(h.i, 6, 3) * 0.3)), color: INK, alpha: 0.72 + noise(h.i, 5, 11) * 0.26, seed: 'roof' + h.i, wobble: 0.22 * dpr, step: 1.2, taper: 0.28, free: true });
    }));

    // --- 5 trees, walls and plots
    data.t.forEach((t, n) => add(inStage('trees', n / data.t.length * 0.6), () => {
      const p = P(t[0], t[1]), s = (2.4 + t[2] * 0.25) * dpr;
      pen(ctx, [[p[0] - s, p[1]], [p[0] - s * 0.5, p[1] - s * 1.1], [p[0] + s * 0.3, p[1] - s * 1.2], [p[0] + s, p[1] - s * 0.2], [p[0] + s * 0.4, p[1] + s * 0.3]], { w: 0.8 * dpr, color: INK, seed: 'tr' + n, wobble: 0.25 * dpr, step: 1.4, free: true });
    }));
    for (let n = 0; n < 60; n++) {      // terraces on the slopes between the village and the cone
      const x = (r() * 2 - 1) * 520, y = 470 + r() * 520;
      if (fbm(x / 210, y / 210, 61, 3) < 0.53) continue;
      const rows = 2 + (r() * 4 | 0), len = 50 + r() * 90, tilt = (fbm(x / 500, y / 500, 3, 2) - 0.5) * 1.2;
      for (let j = 0; j < rows; j++) add(inStage('trees', 0.5 + r() * 0.5), () => pen(ctx, [P(x, y - j * 15), P(x + len * 0.5, y - j * 15 + tilt * len * 0.5 + 5), P(x + len * (0.8 + r() * 0.3), y - j * 15 + tilt * len)], { w: 0.7 * dpr, color: INK, alpha: 0.75, seed: 'ter' + n + j, wobble: 0.6 * dpr, dry: 0.8, step: 2 }));
    }

    // --- 6 the sea, and the mist over it
    for (const [off, al] of [[34, 0.8], [68, 0.55], [104, 0.35]]) {
      const SEG2 = 46;
      for (let n = 0; n < SEG2; n++) {
        if (noise(n * 1.3, off, 71) < 0.3 + off / 400) continue;   // the lining breaks, more so farther out
        const a = Math.floor(n * N / SEG2), b = a + Math.floor(N / SEG2 * (0.5 + noise(n, off, 73) * 0.5)), pts = [];
        for (let j = a; j <= b; j++) { const p = shore[j % N], an = Math.atan2(p[1] - C[1], p[0] - C[0]); pts.push(P(p[0] + Math.cos(an) * off * (0.8 + 0.4 * noise(j / 9, off, 75)), p[1] + Math.sin(an) * off * (0.8 + 0.4 * noise(j / 9, off, 75)))); }
        add(inStage('sea', n / SEG2 * 0.6 + off / 400), () => pen(ctx, pts, { w: 0.7 * dpr, color: '#3d4a50', alpha: al, seed: 'sea' + off + n, wobble: 0.5 * dpr, taper: 0.3, dry: 0.6, step: 2, free: true }));
      }
    }
    add(inStage('sea', 0.7), () => {     // a thin wash of sea set a little off the line, as a printed chart has it
      ctx.save(); ctx.globalCompositeOperation = 'multiply';
      ctx.beginPath(); ctx.rect(0, 0, cw, ch);
      shore.forEach((p, i) => { const s = P(p[0] + 9, p[1] - 7); i ? ctx.lineTo(s[0], s[1]) : ctx.moveTo(s[0], s[1]); }); ctx.closePath();
      ctx.clip('evenodd');
      for (let n = 0; n < 40; n++) { const j = (n * 6 + 3) % N, p = shore[j], an = Math.atan2(p[1] - C[1], p[0] - C[0]), s = P(p[0] + Math.cos(an) * 70, p[1] + Math.sin(an) * 70); wash(ctx, s[0], s[1], (120 + noise(n, 1, 3) * 120) * m, '#8fa3a3', 'seaw' + n, { alpha: 0.085, rough: 0.5, layers: 2 }); }
      ctx.restore();
    });
    for (let n = 0; n < 7; n++) {         // mist lies in from the north-west and over the cone's shoulder
      const x = -520 + noise(n, 1, 91) * 760, y = C[1] + 420 + noise(n, 2, 93) * 620;
      add(inStage('sea', 0.75 + n * 0.035), () => { const p = P(x, y); ctx.save(); ctx.globalCompositeOperation = 'destination-out'; wash(ctx, p[0], p[1], (120 + noise(n, 3, 95) * 150) * m, '#000', 'mist' + n, { alpha: 0.2, sx: 1.9, sy: 0.5, rough: 0.5, layers: 3 }); ctx.restore(); });
    }

    // --- 7 your hearth: the one ring on the sheet, and a thread of smoke
    const hp = P(home[0], home[1]);
    for (let n = 0; n < 12; n++) add(inStage('hearth', n / 12 * 0.7), () => { /* drawn live below so the ring can be seen being closed */ });
    items.sort((a, b) => a.at - b.at);

    let done = 0, drawnTo = -1;
    function drawUpTo(t) {
      if (t < drawnTo) { ctx.clearRect(0, 0, cw, ch); done = 0; }
      drawnTo = t;
      while (done < items.length && items[done].at <= t) { items[done].fn(); done++; }
    }
    // put the sheet on the page: close on your own streets at first, then drawing back as the shore is found
    function show(target, t, still) {
      const e = smooth(0.1, 0.4, t), z = lerp(Z * 0.92, 1, e);
      const hb2 = bend(home[0], home[1]), hpPage = page(hb2[0], hb2[1]);
      const fx = lerp(hpPage[0], box.x + box.w / 2, e), fy = lerp(hpPage[1], box.y + box.h / 2, e);   // what sits at the middle of the box
      const dw = box.w * z, dh = box.h * z;
      const ox = box.x + box.w / 2 - (fx - box.x) * z, oy = box.y + box.h / 2 - (fy - box.y) * z;
      target.save();
      target.globalCompositeOperation = 'multiply';
      target.drawImage(cv, ox, oy, dw, dh);
      target.restore();
      const hs = STAGES[6], ht = clamp((t - hs.from) / (hs.to - hs.from), 0, 1);
      if (ht > 0) {
        const rx = ox + (hpPage[0] - box.x) * z, ry = oy + (hpPage[1] - box.y) * z;
        ring(target, rx, ry, 9, { color: RUST, w: 1.7, upto: smooth(0, 0.75, ht), seed: 'home-ring' });
        if (ht > 0.7) pen(target, [[rx + 1, ry - 2], [rx + 4, ry - 9], [rx + 1, ry - 16], [rx + 5, ry - 24]], { w: 0.8, color: PENCIL, alpha: 0.7 * smooth(0.7, 1, ht), seed: 'smoke', wobble: 0.3, taper: 0.5 });
      }
      void still; void hp;
    }

    const counts = { streets: data.s.length, soundings: 101 * 101, roofs: data.b.length, trees: data.t.length };
    return { drawUpTo, show, counts, STAGES };
  }

  window.Island = { build, STAGES };
})();
