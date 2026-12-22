// The hand: seeded chance, soft noise, a pen that wanders, swells and tapers, washes and vellum.
// Every mark the interface makes goes through here, so nothing is ruled, stamped or repeated.
(function () {
  'use strict';

  function hash(str) {
    let h = 2166136261 >>> 0;
    str = String(str);
    for (let i = 0; i < str.length; i++) { h ^= str.charCodeAt(i); h = Math.imul(h, 16777619); }
    return h >>> 0;
  }
  function rng(seed) {
    let a = (typeof seed === 'number' ? seed : hash(seed)) >>> 0;
    return function () {
      a = (a + 0x6D2B79F5) >>> 0;
      let t = a;
      t = Math.imul(t ^ (t >>> 15), t | 1);
      t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
      return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    };
  }
  function h2(ix, iy, s) {
    let h = Math.imul(ix, 374761393) ^ Math.imul(iy, 668265263) ^ Math.imul(s, 2147483647);
    h = Math.imul(h ^ (h >>> 13), 1274126177);
    return ((h ^ (h >>> 16)) >>> 0) / 4294967296;
  }
  // value noise, 0..1, smooth
  function noise(x, y, s) {
    s = s | 0;
    const ix = Math.floor(x), iy = Math.floor(y);
    let fx = x - ix, fy = y - iy;
    fx = fx * fx * fx * (fx * (fx * 6 - 15) + 10);
    fy = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
    const a = h2(ix, iy, s), b = h2(ix + 1, iy, s), c = h2(ix, iy + 1, s), d = h2(ix + 1, iy + 1, s);
    return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy;
  }
  // several sizes of noise laid over each other, each turned so no lattice shows
  function fbm(x, y, s, oct) {
    let v = 0, amp = 0.5, tot = 0;
    for (let o = 0; o < (oct || 4); o++) {
      v += amp * noise(x, y, s + o * 17);
      tot += amp; amp *= 0.5;
      const nx = x * 1.62 + y * 1.18 + 7.3, ny = y * 1.62 - x * 1.18 + 3.1;
      x = nx; y = ny;
    }
    return v / tot;
  }
  const lerp = (a, b, t) => a + (b - a) * t;
  const clamp = (v, a, b) => v < a ? a : v > b ? b : v;
  const smooth = (a, b, v) => { const t = clamp((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); };

  // Walk a polyline at even steps.
  function resample(pts, step) {
    const out = [pts[0]];
    let carry = 0;
    for (let i = 1; i < pts.length; i++) {
      const a = pts[i - 1], b = pts[i];
      const dx = b[0] - a[0], dy = b[1] - a[1], len = Math.hypot(dx, dy);
      if (len < 1e-6) continue;
      let d = step - carry;
      while (d <= len) { out.push([a[0] + dx * d / len, a[1] + dy * d / len]); d += step; }
      carry = len - (d - step);
    }
    const l = pts[pts.length - 1], o = out[out.length - 1];
    if (Math.hypot(l[0] - o[0], l[1] - o[1]) > step * 0.3) out.push(l);
    return out;
  }

  // One stroke of a held nib. `upto` (0..1) draws only the first part, for a line being drawn.
  function pen(ctx, pts, o) {
    o = o || {};
    const w = o.w || 1.2, seed = hash(o.seed || 'p') % 9973, wob = o.wobble == null ? 1 : o.wobble;
    const step = o.step || Math.max(1.2, w * 0.9);
    const p = resample(pts, step), n = p.length;
    if (n < 2) return;
    const end = Math.max(2, Math.round(n * (o.upto == null ? 1 : o.upto)));
    ctx.save();
    ctx.lineCap = 'round'; ctx.lineJoin = 'round';
    ctx.strokeStyle = o.color || '#241a13';
    const baseA = o.alpha == null ? 1 : o.alpha;
    let px = 0, py = 0;
    for (let i = 0; i < end; i++) {
      const t = i / (n - 1);
      const k = i * step;
      const ox = (fbm(k / 46 + seed, 1.7, seed, 3) - 0.5) * 5.2 * wob + (noise(k / 7 + seed, 9.1, seed) - 0.5) * 0.9 * wob;
      const oy = (fbm(k / 46 + seed, 31.3, seed, 3) - 0.5) * 5.2 * wob + (noise(k / 7 + seed, 77.7, seed) - 0.5) * 0.9 * wob;
      // the wander fades at both ends so strokes still meet what they were aimed at
      const pin = o.free ? 1 : Math.min(1, Math.min(i, n - 1 - i) / 9);
      const x = p[i][0] + ox * pin, y = p[i][1] + oy * pin;
      if (i > 0) {
        let ww = w * (0.62 + 0.8 * fbm(k / 23 + seed * 3, 5.5, seed + 5, 2));
        const tap = o.taper == null ? 0.16 : o.taper;
        if (tap > 0) ww *= 0.3 + 0.7 * Math.min(1, t / tap, (1 - t) / (tap * 0.7) + 0.25);
        // a pen runs dry now and then
        const dry = o.dry ? smooth(0.62, 0.8, noise(k / 31 + seed, 2.2, seed + 9)) * o.dry : 0;
        ctx.globalAlpha = baseA * (1 - dry) * (0.82 + 0.18 * noise(k / 5, 1, seed));
        ctx.lineWidth = Math.max(0.25, ww);
        ctx.beginPath(); ctx.moveTo(px, py); ctx.lineTo(x, y); ctx.stroke();
      }
      px = x; py = y;
    }
    // ink pools where the nib stops
    if (o.pool && end === n) {
      ctx.globalAlpha = baseA * 0.8;
      ctx.fillStyle = ctx.strokeStyle;
      ctx.beginPath(); ctx.arc(px, py, w * 0.62, 0, 7); ctx.fill();
    }
    ctx.restore();
  }

  // A closed, uneven outline round a centre: a dab, a stone, a stain. Returns the path points.
  function blobPts(x, y, r, seed, rough, n) {
    const s = hash(seed) % 7919, pts = [];
    n = n || 22; rough = rough == null ? 0.35 : rough;
    for (let i = 0; i < n; i++) {
      const a = i / n * Math.PI * 2;
      const rr = r * (1 - rough + 2 * rough * fbm(Math.cos(a) * 1.3 + s, Math.sin(a) * 1.3 + s * 0.7, s, 3));
      pts.push([x + Math.cos(a) * rr, y + Math.sin(a) * rr * (0.82 + 0.3 * noise(s, 3, s))]);
    }
    return pts;
  }
  function tracePts(ctx, pts, closed) {
    ctx.beginPath();
    if (closed) {
      const n = pts.length;
      ctx.moveTo((pts[n - 1][0] + pts[0][0]) / 2, (pts[n - 1][1] + pts[0][1]) / 2);
      for (let i = 0; i < n; i++) {
        const a = pts[i], b = pts[(i + 1) % n];
        ctx.quadraticCurveTo(a[0], a[1], (a[0] + b[0]) / 2, (a[1] + b[1]) / 2);
      }
      ctx.closePath();
    } else {
      ctx.moveTo(pts[0][0], pts[0][1]);
      for (let i = 1; i < pts.length; i++) ctx.lineTo(pts[i][0], pts[i][1]);
    }
  }
  // A wash of colour: several thin uneven layers, darker where the water dried at the rim.
  function wash(ctx, x, y, r, color, seed, o) {
    o = o || {};
    const layers = o.layers || 3;
    ctx.save();
    ctx.fillStyle = color;
    for (let i = 0; i < layers; i++) {
      ctx.globalAlpha = (o.alpha == null ? 0.3 : o.alpha) * (i === 0 ? 1 : 0.7);
      const p = blobPts(x + (i ? (noise(i, 1, hash(seed)) - 0.5) * r * 0.25 : 0), y, r * (1 - i * 0.13), seed + ':' + i, o.rough == null ? 0.3 : o.rough, 26);
      if (o.sx || o.sy) for (const q of p) { q[0] = x + (q[0] - x) * (o.sx || 1); q[1] = y + (q[1] - y) * (o.sy || 1); }
      tracePts(ctx, p, true); ctx.fill();
    }
    ctx.restore();
  }

  // Vellum the size of the screen, made once, never tiled.
  function paper(w, h, dpr, seed, tone) {
    const c = document.createElement('canvas');
    const q = 3; // work at a third, then let the browser soften it
    const sw = Math.ceil(w / q), sh = Math.ceil(h / q);
    const small = document.createElement('canvas'); small.width = sw; small.height = sh;
    const sx = small.getContext('2d'), img = sx.createImageData(sw, sh), d = img.data;
    const s = hash(seed) % 4001;
    const base = tone || [231, 221, 196];
    for (let j = 0; j < sh; j++) for (let i = 0; i < sw; i++) {
      const x = i * q, y = j * q;
      const big = fbm(x / 330 + s, y / 330, s, 4) - 0.5;
      const mid = fbm(x / 60, y / 60 + s, s + 3, 3) - 0.5;
      const fine = noise(x / 2.6, y / 2.6, s + 8) - 0.5;
      // old skin darkens at its edges, unevenly
      const ex = Math.min(x, w - x) / w, ey = Math.min(y, h - y) / h;
      const edge = smooth(0.0, 0.2, Math.min(ex * 1.2, ey * 2.2) + (fbm(x / 90, y / 90, s + 21, 3) - 0.5) * 0.14);
      const stain = smooth(0.6, 0.8, fbm(x / 150 + 40, y / 150, s + 31, 4)) * 0.07;
      const v = 1 + big * 0.13 + mid * 0.06 + fine * 0.035 - (1 - edge) * 0.14 - stain;
      const o = (j * sw + i) * 4;
      d[o] = base[0] * v; d[o + 1] = base[1] * (v - (1 - edge) * 0.02 - stain * 0.3); d[o + 2] = base[2] * (v - (1 - edge) * 0.07 - stain); d[o + 3] = 255;
    }
    sx.putImageData(img, 0, 0);
    c.width = Math.round(w * dpr); c.height = Math.round(h * dpr);
    const ctx = c.getContext('2d');
    ctx.imageSmoothingQuality = 'high';
    ctx.drawImage(small, 0, 0, c.width, c.height);
    // foxing and a few hairs in the skin
    ctx.scale(dpr, dpr);
    const r = rng(seed + 'fox');
    for (let i = 0; i < 26; i++) {
      // foxing gathers in a couple of places, it is not sprinkled
      const gx = (i % 3 === 0 ? r() : 0.12 + r() * 0.2) * w, gy = (i % 3 === 0 ? r() : 0.7 + r() * 0.25) * h;
      wash(ctx, gx, gy, 0.6 + r() * r() * 5, '#8a5a2c', seed + 'f' + i, { alpha: 0.05 + r() * 0.07, layers: 2 });
    }
    for (let i = 0; i < 9; i++) {
      const x = r() * w, y = r() * h, a = r() * 6.28, l = 8 + r() * 30;
      pen(ctx, [[x, y], [x + Math.cos(a) * l * 0.5, y + Math.sin(a) * l * 0.5 + 3], [x + Math.cos(a) * l, y + Math.sin(a) * l]], { w: 0.4, color: '#6b5335', alpha: 0.13, seed: seed + 'h' + i, wobble: 0.6 });
    }
    return c;
  }

  // The one sign in the game: a ring drawn by hand, never quite closed.
  function ring(ctx, x, y, r, o) {
    o = o || {};
    const s = hash(o.seed || 'ring') % 911, pts = [];
    const start = -2.2 + (noise(s, 1, s) - 0.5), sweep = Math.PI * 2 * (o.sweep || 1.04);
    for (let i = 0; i <= 44; i++) {
      const t = i / 44, a = start + sweep * t;
      const rr = r * (1 + (fbm(t * 2.2 + s, 4, s, 2) - 0.5) * 0.22 + t * 0.07);
      pts.push([x + Math.cos(a) * rr, y + Math.sin(a) * rr * 0.93]);
    }
    pen(ctx, pts, { w: o.w || 1.5, color: o.color || '#241a13', alpha: o.alpha, seed: 'rg' + s, wobble: 0.14, taper: 0.22, upto: o.upto, step: 1.1, pool: true, free: true });
  }

  window.Hand = { hash, rng, noise, fbm, lerp, clamp, smooth, resample, pen, blobPts, tracePts, wash, paper, ring };
})();
