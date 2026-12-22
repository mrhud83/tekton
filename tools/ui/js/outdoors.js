// PLACEHOLDER SCENE. The game's outdoor picture is the real rendered village; this is a painting made in
// the browser from the public Old Town sample so the interface has something true to scale to sit on.
// Footprints and lanes are the map's own; walls, thatch, mist and everything else here is drawn by this file.
(function () {
  'use strict';
  const H = window.Hand, { rng, noise, fbm, lerp, clamp, smooth, pen, wash, blobPts, tracePts, hash } = H;

  const KY = 0.80, KZ = 0.60;           // the camera leans: ground squashed, heights stand up
  const CX = 250, CY = 220;             // the part of the sample we walk in (metres)
  const RX = 24, RY = 38;               // half size of the painted ground (metres)
  const HOME = [250, 212];
  const SUN = norm([0.72, -0.38, 0.58]); // low in the east-south-east, through mist

  function inside(pts, x, y) { let c = false; for (let i = 0, j = pts.length - 1; i < pts.length; j = i++) { const a = pts[i], b = pts[j]; if ((a[1] > y) !== (b[1] > y) && x < (b[0] - a[0]) * (y - a[1]) / (b[1] - a[1]) + a[0]) c = !c; } return c; }
  function norm(v) { const l = Math.hypot(v[0], v[1], v[2]); return [v[0] / l, v[1] / l, v[2] / l]; }
  function rgb(c, a) { return 'rgba(' + (c[0] | 0) + ',' + (c[1] | 0) + ',' + (c[2] | 0) + ',' + (a == null ? 1 : a) + ')'; }
  function mix(a, b, t) { return [lerp(a[0], b[0], t), lerp(a[1], b[1], t), lerp(a[2], b[2], t)]; }
  function mul(a, k) { return [a[0] * k, a[1] * k, a[2] * k]; }

  function build(S) {            // S = canvas pixels per metre
    const W = Math.round(RX * 2 * S), Hh = Math.round((RY * 2 * KY + 6) * S);
    const cv = document.createElement('canvas'); cv.width = W; cv.height = Hh;
    const ctx = cv.getContext('2d');
    const P = (x, y, z) => [(x - CX + RX) * S, (RY - (y - CY)) * KY * S - (z || 0) * KZ * S + 5 * S];
    const data = window.OLD_TOWN;
    const scene = { canvas: cv, S, P, W, H: Hh, houses: [], home: HOME, KY, KZ, CX, CY, RX, RY };

    // ---- ground: turf, bare earth, wet hollows. No two patches the same; nothing repeats.
    const q = 4, gw = Math.ceil(W / q), gh = Math.ceil(Hh / q);
    const g = document.createElement('canvas'); g.width = gw; g.height = gh;
    const gx = g.getContext('2d'), img = gx.createImageData(gw, gh), d = img.data;
    const turf = [61, 68, 44], pale = [116, 112, 76], earth = [78, 66, 54], wet = [46, 42, 38], moss = [70, 82, 46];
    for (let j = 0; j < gh; j++) for (let i = 0; i < gw; i++) {
      const x = i * q / S, y = j * q / (S * KY);
      const a = fbm(x / 13, y / 13, 11, 4), b = fbm(x / 4.1 + 50, y / 4.1, 23, 3), c = fbm(x / 31 + 9, y / 31 + 4, 37, 4), f = noise(x / 0.33, y / 0.33, 5);
      let col = mix(turf, pale, smooth(0.38, 0.7, a * 0.6 + b * 0.4));
      col = mix(col, moss, smooth(0.55, 0.75, c) * 0.6);
      col = mix(col, earth, smooth(0.56, 0.7, b * 0.5 + (1 - c) * 0.5) * 0.75);
      col = mix(col, wet, smooth(0.6, 0.78, fbm(x / 19 + 70, y / 19, 53, 4)) * 0.7);
      const v = 0.86 + f * 0.2 + (b - 0.5) * 0.25;
      const o = (j * gw + i) * 4;
      d[o] = col[0] * v; d[o + 1] = col[1] * v; d[o + 2] = col[2] * v; d[o + 3] = 255;
    }
    gx.putImageData(img, 0, 0);
    ctx.imageSmoothingQuality = 'high';
    ctx.drawImage(g, 0, 0, W, Hh);

    const inRegion = (x, y, m) => Math.abs(x - CX) < RX + (m || 0) && Math.abs(y - CY) < RY + (m || 0);

    // ---- lanes: worn tracks, never a ruled street
    const lanes = [];
    for (const s of data.s) {
      const pts = [];
      for (let i = 2; i < s.length; i += 2) pts.push([s[i], s[i + 1]]);
      if (!pts.some(p => inRegion(p[0], p[1], 12))) continue;
      const bent = H.resample(pts, 2).map(p => [p[0] + (fbm(p[0] / 26, p[1] / 26, 401, 3) - 0.5) * 4.4, p[1] + (fbm(p[0] / 26 + 60, p[1] / 26, 409, 3) - 0.5) * 4.4]);
      lanes.push({ kind: s[0], w: Math.min(2.6, Math.max(1.0, s[1] * 0.36)) * (0.8 + 0.5 * noise(pts[0][0], pts[0][1], 5)), pts: bent });
    }
    scene.lanes = lanes;
    lanes.forEach((l, li) => {
      const sp = l.pts.map(p => P(p[0], p[1]));
      const w = l.w * S;
      pen(ctx, sp, { w: w * 1.9, color: rgb([92, 84, 62]), alpha: 0.22, seed: 'lv' + li, wobble: S * 0.16, taper: 0, step: S * 0.5 });
      pen(ctx, sp, { w: w * 1.25, color: rgb([88, 74, 58]), alpha: 0.5, seed: 'lm' + li, wobble: S * 0.13, taper: 0, step: S * 0.4 });
      pen(ctx, sp, { w: w * 0.8, color: rgb([97, 82, 64]), alpha: 0.6, seed: 'lc' + li, wobble: S * 0.11, taper: 0, step: S * 0.35 });
      if (l.kind !== 't') for (const side of [-1, 1]) {
        const off = sp.map((p, i) => { const a = sp[Math.max(0, i - 1)], b = sp[Math.min(sp.length - 1, i + 1)]; const dx = b[0] - a[0], dy = b[1] - a[1], ll = Math.hypot(dx, dy) || 1; return [p[0] - dy / ll * side * w * 0.2, p[1] + dx / ll * side * w * 0.2 * KY]; });
        pen(ctx, off, { w: S * 0.16, color: rgb([58, 48, 40]), alpha: 0.2, seed: 'rut' + li + side, wobble: S * 0.12, taper: 0, dry: 0.6, step: S * 0.3 });
      }
    });
    // stones trodden into the lanes, and standing water where the ground is wet
    const r0 = rng('lane-stones');
    for (const l of lanes) for (let i = 1; i < l.pts.length; i++) {
      const a = l.pts[i - 1], b = l.pts[i], len = Math.hypot(b[0] - a[0], b[1] - a[1]);
      for (let k = 0; k < len * 2.4; k++) {
        const t = r0(), x = lerp(a[0], b[0], t) + (r0() - 0.5) * l.w * 1.3, y = lerp(a[1], b[1], t) + (r0() - 0.5) * l.w * 1.3;
        if (!inRegion(x, y, 0)) continue;
        const gather = fbm(x / 3.3, y / 3.3, 91, 3);
        if (gather < 0.5) continue;                      // stones lie in drifts, not sprinkled
        const p = P(x, y), rr = S * (0.035 + r0() * r0() * 0.12), tone = 70 + r0() * 70;
        ctx.fillStyle = rgb([tone, tone * 0.95, tone * 0.86], 0.75);
        tracePts(ctx, blobPts(p[0], p[1], rr, 'st' + i + k + x, 0.3, 9), true); ctx.fill();
        ctx.fillStyle = 'rgba(20,16,14,0.3)';
        tracePts(ctx, blobPts(p[0] - rr * 0.3, p[1] + rr * 0.45, rr * 0.9, 'sts' + k + x, 0.3, 8), true); ctx.fill();
      }
      for (let k = 0; k < len / 11; k++) {
        const t = r0(), x = lerp(a[0], b[0], t) + (r0() - 0.5) * l.w * 1.4, y = lerp(a[1], b[1], t) + (r0() - 0.5) * l.w * 1.4;
        if (fbm(x / 19 + 70, y / 19, 53, 4) < 0.56 || !inRegion(x, y, 0)) continue;
        const p = P(x, y), rr = S * (0.3 + r0() * r0() * 0.9), sq = 0.3 + r0() * 0.35;
        ctx.save();
        wash(ctx, p[0], p[1], rr * 1.5, rgb([44, 38, 33]), 'pw' + i + k, { alpha: 0.2, sx: 1 + r0(), sy: sq * 1.2, rough: 0.6 });
        wash(ctx, p[0], p[1], rr, rgb([38, 36, 35]), 'pd' + i + k, { alpha: 0.3, sx: 1 + r0() * 0.8, sy: sq, rough: 0.6, layers: 2 });
        wash(ctx, p[0] + rr * (r0() - 0.5), p[1], rr * 0.5, rgb([150, 158, 158]), 'pl' + i + k, { alpha: 0.13, sx: 1.4, sy: sq * 0.7, rough: 0.6, layers: 2 });
        ctx.restore();
      }
    }

    // ---- grass that stands up: bunched along walls and verges, thin on the trodden ground
    const laneNear = (x, y) => {
      let best = 99;
      for (const l of lanes) for (let i = 1; i < l.pts.length; i++) {
        const a = l.pts[i - 1], b = l.pts[i], dx = b[0] - a[0], dy = b[1] - a[1];
        const t = clamp(((x - a[0]) * dx + (y - a[1]) * dy) / (dx * dx + dy * dy || 1), 0, 1);
        best = Math.min(best, Math.hypot(x - a[0] - dx * t, y - a[1] - dy * t) - l.w * 0.6);
      }
      return best;
    };
    const r1 = rng('grass');
    for (let k = 0; k < 15000; k++) {
      const x = CX + (r1() * 2 - 1) * RX, y = CY + (r1() * 2 - 1) * RY;
      const bunch = fbm(x / 2.6, y / 2.6, 131, 3);
      if (bunch < 0.47 + r1() * 0.1) continue;
      if (laneNear(x, y) < 0.1) continue;
      const p = P(x, y), n = 2 + (r1() * 5 | 0), tall = S * (0.12 + bunch * 0.3);
      const dry = fbm(x / 9, y / 9, 177, 3);
      for (let j = 0; j < n; j++) {
        const lean = (r1() - 0.4) * tall * 0.7, bx = p[0] + (r1() - 0.5) * S * 0.25, by = p[1] + (r1() - 0.5) * S * 0.12;
        const c = dry > 0.56 ? [128 + r1() * 40, 120 + r1() * 30, 72] : [56 + r1() * 44, 74 + r1() * 44, 38 + r1() * 12];
        ctx.strokeStyle = rgb(c, 0.5 + r1() * 0.35); ctx.lineWidth = S * 0.018 + r1() * S * 0.012;
        ctx.beginPath(); ctx.moveTo(bx, by); ctx.quadraticCurveTo(bx + lean * 0.3, by - tall * 0.6, bx + lean, by - tall * (0.7 + r1() * 0.5)); ctx.stroke();
      }
    }

    // ---- houses, far ones first
    const houses = [];
    data.b.forEach((ring, bi) => {
      const pts = [];
      for (let i = 0; i < ring.length; i += 2) pts.push([ring[i], ring[i + 1]]);
      let cx = 0, cy = 0; for (const p of pts) { cx += p[0]; cy += p[1]; } cx /= pts.length; cy /= pts.length;
      if (!inRegion(cx, cy, 10)) return;
      houses.push({ pts, cx, cy, id: bi });
    });
    houses.sort((a, b) => b.cy - a.cy);
    // where each house's door is: in the longest wall that faces us
    const insideAny = (x, y, not) => houses.some(h2 => h2 !== not && inside(h2.pts, x, y));
    for (const h of houses) {
      const pts = h.pts, n = pts.length, rd = rng('door' + h.id);
      const orient = pts.reduce((s2, p, i) => { const q2 = pts[(i + 1) % n]; return s2 + (p[0] * q2[1] - q2[0] * p[1]); }, 0) > 0 ? 1 : -1;
      let bestL = 2.6; h.doorEdge = -1;
      for (let i = 0; i < n; i++) {
        const a = pts[i], b = pts[(i + 1) % n], ny = -(b[0] - a[0]) * orient, l = Math.hypot(b[0] - a[0], b[1] - a[1]);
        if (ny < -0.01 && l > bestL) { bestL = l; h.doorEdge = i; }
      }
      if (h.doorEdge < 0) continue;
      const a = pts[h.doorEdge], b = pts[(h.doorEdge + 1) % n], nx = (b[1] - a[1]) * orient, ny = -(b[0] - a[0]) * orient, nl = Math.hypot(nx, ny);
      h.doorT = 0.3 + rd() * 0.4;
      const mx = lerp(a[0], b[0], h.doorT), my = lerp(a[1], b[1], h.doorT);
      h.door = [mx + nx / nl * 0.7, my + ny / nl * 0.7];
      // open: nothing stands between the door and us for a few steps, so the walker can be seen there
      h.open = ![1.2, 2.4, 3.6, 5, 6.5].some(d2 => insideAny(mx + nx / nl * d2 * 0.3, my - d2, h)) && Math.abs(h.cx - CX) < RX - 7 && Math.abs(h.cy - CY) < RY - 12;
    }
    // home is the open-doored house nearest the chosen doorstep; the baker is the next such, a little way off
    const openOnes = houses.filter(h => h.open).sort((p1, p2) => Math.hypot(p1.cx - HOME[0], p1.cy - HOME[1]) - Math.hypot(p2.cx - HOME[0], p2.cy - HOME[1]));
    const hb = openOnes[0] || houses[0];
    const baker = openOnes.find(h => h !== hb && Math.hypot(h.cx - hb.cx, h.cy - hb.cy) > 11) || openOnes[1] || null;
    scene.homeHouse = hb; scene.baker = baker;

    // soft shadows first, so no house's shadow lies on another's roof. They are laid on a small sheet and
    // drawn up once: a blur the size of a house is slow at full size.
    const sq = 4, shc = document.createElement('canvas'); shc.width = Math.ceil(W / sq); shc.height = Math.ceil(Hh / sq);
    const sx2 = shc.getContext('2d'); sx2.scale(1 / sq, 1 / sq);
    sx2.filter = 'blur(' + (S * 0.5 / sq).toFixed(1) + 'px)';
    sx2.fillStyle = 'rgba(14,16,18,0.34)';
    for (const h of houses) {
      const hh = 2.2 + noise(h.id, 1, 3) * 0.6 + 1.4;
      const off = (p) => P(p[0] - hh * 0.95, p[1] + hh * 0.5);
      sx2.beginPath();
      h.pts.forEach((p, i) => {
        const q2 = h.pts[(i + 1) % h.pts.length], a = P(p[0], p[1]), b = P(q2[0], q2[1]), c = off(q2), e = off(p);
        sx2.moveTo(a[0], a[1]); sx2.lineTo(b[0], b[1]); sx2.lineTo(c[0], c[1]); sx2.lineTo(e[0], e[1]); sx2.closePath();
      });
      h.pts.forEach((p, i) => { const s = off(p); i ? sx2.lineTo(s[0], s[1]) : sx2.moveTo(s[0], s[1]); });
      sx2.closePath(); sx2.fill('nonzero');
    }
    for (const t of data.t) {
      if (!inRegion(t[0], t[1], 2)) continue;
      const rad = Math.min(3.4, 1.6 + t[2] * 0.28), base = P(t[0], t[1]);
      sx2.beginPath(); sx2.ellipse(base[0] - rad * S * 0.9, base[1] - rad * S * 0.25, rad * S * 1.05, rad * S * 0.6, -0.2, 0, 7); sx2.fill();
    }
    ctx.drawImage(shc, 0, 0, W, Hh);

    const thatches = [
      { a: [146, 128, 88], b: [98, 86, 60] },    // straw a few seasons old
      { a: [120, 112, 92], b: [78, 72, 60] },    // grey old thatch
      { a: [104, 104, 70], b: [66, 72, 46] },    // mossed
      { a: [168, 148, 98], b: [116, 100, 66] },  // new straw
      { a: [112, 100, 86], b: [70, 62, 54] }     // weathered wood, split
    ];
    const walls = [[104, 98, 90], [90, 84, 76], [124, 116, 102], [78, 76, 74], [112, 100, 86]];

    for (const h of houses) {
      const r = rng('house' + h.id), pts = h.pts, n = pts.length;
      const eave = 1.9 + r() * 0.7;
      // the long way of the house
      let best = 0, ux = 1, uy = 0;
      for (let i = 0; i < n; i++) { const a = pts[i], b = pts[(i + 1) % n], l = Math.hypot(b[0] - a[0], b[1] - a[1]); if (l > best) { best = l; ux = (b[0] - a[0]) / l; uy = (b[1] - a[1]) / l; } }
      let u0 = 1e9, u1 = -1e9, v0 = 1e9, v1 = -1e9;
      for (const p of pts) { const u = (p[0] - h.cx) * ux + (p[1] - h.cy) * uy, v = -(p[0] - h.cx) * uy + (p[1] - h.cy) * ux; u0 = Math.min(u0, u); u1 = Math.max(u1, u); v0 = Math.min(v0, v); v1 = Math.max(v1, v); }
      if (v1 - v0 > u1 - u0) { const t = ux; ux = -uy; uy = t; [u0, u1, v0, v1] = [v0, v1, -u1, -u0]; }
      const hw = (v1 - v0) / 2, vm = (v0 + v1) / 2, rise = Math.min(3.4, hw * (0.78 + r() * 0.3));
      const ra = u0 + hw * (0.55 + r() * 0.35), rb = Math.max(ra + 0.2, u1 - hw * (0.55 + r() * 0.35));
      const sag = 0.1 + r() * 0.22;   // old ridges sag
      const toW = (u, v) => [h.cx + u * ux - v * uy, h.cy + u * uy + v * ux];
      const ridgeOf = (p) => { const u = clamp((p[0] - h.cx) * ux + (p[1] - h.cy) * uy, ra, rb); const t = (u - ra) / (rb - ra || 1); const w = toW(u, vm); return [w[0], w[1], eave + rise - sag * Math.sin(t * Math.PI) * rise * 0.5]; };
      const kind = thatches[(r() * 5) | 0 % 5], wood = kind === thatches[4];
      const wallC = walls[(r() * walls.length) | 0], limed = r() < 0.4;
      const over = 0.42;  // thatch hangs well past the wall
      const eavePts = pts.map((p, i) => { const dx = p[0] - h.cx, dy = p[1] - h.cy, l = Math.hypot(dx, dy) || 1, o2 = over * (1 + (noise(h.id, i, 31) - 0.5) * 0.9); return [p[0] + dx / l * o2 * 1.25 + (noise(h.id, i, 33) - 0.5) * 0.3, p[1] + dy / l * o2 * 1.25 + (noise(h.id, i, 35) - 0.5) * 0.3]; });
      const sil = new Path2D();   // what hides the walker when they go behind
      const silPts = [];

      // walls that face us
      const orient = pts.reduce((s, p, i) => { const q2 = pts[(i + 1) % n]; return s + (p[0] * q2[1] - q2[0] * p[1]); }, 0) > 0 ? 1 : -1;
      const faceWalls = [];
      for (let i = 0; i < n; i++) {
        const a = pts[i], b = pts[(i + 1) % n];
        const nx = (b[1] - a[1]) * orient, ny = -(b[0] - a[0]) * orient;   // outward
        if (ny >= -0.01) continue;
        faceWalls.push({ a, b, l: Math.hypot(b[0] - a[0], b[1] - a[1]), nx, ny, i });
      }
      faceWalls.sort((p1, p2) => p2.l - p1.l);
      for (const fw of faceWalls) {
        const { a, b, l } = fw;
        const nl = Math.hypot(fw.nx, fw.ny) || 1, lit = 0.62 + 0.38 * Math.max(0, (fw.nx * SUN[0] + fw.ny * SUN[1]) / nl);
        const A = P(a[0], a[1]), B = P(b[0], b[1]), A2 = P(a[0], a[1], eave), B2 = P(b[0], b[1], eave);
        ctx.save();
        ctx.beginPath(); ctx.moveTo(A[0], A[1]); ctx.lineTo(B[0], B[1]); ctx.lineTo(B2[0], B2[1]); ctx.lineTo(A2[0], A2[1]); ctx.closePath();
        ctx.clip();
        ctx.fillStyle = rgb(mul(wallC, lit * 0.5)); ctx.fillRect(0, 0, W, Hh);
        // rubble: stones of every size, laid as they came to hand
        const cnt = Math.round(l * eave * 16);
        for (let k = 0; k < cnt; k++) {
          const t = r(), z = r() * eave, w0 = [lerp(a[0], b[0], t), lerp(a[1], b[1], t)];
          const p = P(w0[0], w0[1], z), rr = S * (0.07 + r() * r() * 0.2), tone = lit * (0.55 + r() * 0.6) * (0.55 + 0.45 * z / eave);
          ctx.fillStyle = rgb(mul(mix(wallC, [120, 112, 100], r() * 0.5), tone), 0.9);
          const bp = blobPts(p[0], p[1], rr, 'w' + h.id + k, 0.28, 8);
          for (const q3 of bp) q3[1] = p[1] + (q3[1] - p[1]) * 0.62;
          tracePts(ctx, bp, true); ctx.fill();
        }
        if (limed) for (let k = 0; k < 5; k++) {
          const t = r(), p = P(lerp(a[0], b[0], t), lerp(a[1], b[1], t), eave * (0.3 + r() * 0.6));
          wash(ctx, p[0], p[1], S * (0.5 + r() * 1.2), rgb(mul([170, 160, 140], lit)), 'lime' + h.id + k, { alpha: 0.13, rough: 0.5 });
        }
        // a door in the longest wall that faces us
        if (fw.i === h.doorEdge) {
          const t = h.doorT, dw = 0.5 / l, dh = Math.min(eave - 0.25, 1.65);
          const d0 = [lerp(a[0], b[0], t - dw), lerp(a[1], b[1], t - dw)], d1 = [lerp(a[0], b[0], t + dw), lerp(a[1], b[1], t + dw)];
          const q0 = P(d0[0], d0[1]), q1 = P(d1[0], d1[1]), q2 = P(d1[0], d1[1], dh), q3 = P(d0[0], d0[1], dh * (0.97 + r() * 0.05));
          ctx.fillStyle = h === hb ? 'rgba(58,36,20,0.96)' : 'rgba(16,13,11,0.94)';
          ctx.beginPath(); ctx.moveTo(q0[0], q0[1]); ctx.lineTo(q1[0], q1[1]); ctx.lineTo(q2[0], q2[1]); ctx.lineTo(q3[0], q3[1]); ctx.closePath(); ctx.fill();
          if (h === hb) {  // a fire is alight inside: warmth in the doorway only, no glowing panel
            const gg = ctx.createRadialGradient((q0[0] + q1[0]) / 2, q0[1], 0, (q0[0] + q1[0]) / 2, q0[1], S * 1.2);
            gg.addColorStop(0, 'rgba(230,140,60,0.55)'); gg.addColorStop(1, 'rgba(230,140,60,0)');
            ctx.fillStyle = gg; ctx.fill();
          }
          pen(ctx, [[q3[0] - S * 0.12, q3[1]], [q2[0] + S * 0.12, q2[1]]], { w: S * 0.14, color: rgb(mul([86, 68, 50], lit)), seed: 'lin' + h.id, wobble: 0.3, taper: 0 });
        }
        // the eave's shadow, and damp rising from the foot of the wall
        const sh = ctx.createLinearGradient(0, Math.min(A2[1], B2[1]), 0, Math.min(A2[1], B2[1]) + eave * KZ * S * 0.6);
        sh.addColorStop(0, 'rgba(8,8,10,0.72)'); sh.addColorStop(1, 'rgba(8,8,10,0)');
        ctx.fillStyle = sh; ctx.fillRect(0, 0, W, Hh);
        const dm = ctx.createLinearGradient(0, Math.max(A[1], B[1]) - S * 0.5, 0, Math.max(A[1], B[1]));
        dm.addColorStop(0, 'rgba(30,36,24,0)'); dm.addColorStop(1, 'rgba(30,36,24,0.55)');
        ctx.fillStyle = dm; ctx.fillRect(0, 0, W, Hh);
        ctx.restore();
        sil.moveTo(A[0], A[1]); sil.lineTo(B[0], B[1]); sil.lineTo(B2[0], B2[1]); sil.lineTo(A2[0], A2[1]); sil.closePath();
      }

      // roof faces
      const faces = [];
      for (let i = 0; i < n; i++) {
        const a = eavePts[i], b = eavePts[(i + 1) % n];
        const Ra = ridgeOf(a), Rb = ridgeOf(b);
        const drop = 0.12;
        const a3 = [a[0], a[1], eave - drop], b3 = [b[0], b[1], eave - drop];
        const e1 = [b3[0] - a3[0], b3[1] - a3[1], 0], e2 = [Ra[0] - a3[0], Ra[1] - a3[1], Ra[2] - a3[2]];
        let nn = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]];
        if (nn[2] < 0) nn = [-nn[0], -nn[1], -nn[2]];
        nn = norm(nn);
        const sp = [P(a3[0], a3[1], a3[2]), P(b3[0], b3[1], b3[2]), P(Rb[0], Rb[1], Rb[2]), P(Ra[0], Ra[1], Ra[2])];
        let ar = 0; for (let k = 0; k < 4; k++) { const p1 = sp[k], p2 = sp[(k + 1) % 4]; ar += p1[0] * p2[1] - p2[0] * p1[1]; }
        // seen from the back, a face is hidden by the ridge
        const facing = nn[1] * (-KZ) + nn[2] * KY;
        if (facing <= 0.02 || Math.abs(ar) < 4) continue;
        // the way straight up this face from its eave, as far as the ridge is high, on the screen
        const el = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, ix = -(b[1] - a[1]) / el, iy = (b[0] - a[0]) / el;
        const inw = ((h.cx - a[0]) * ix + (h.cy - a[1]) * iy) > 0 ? 1 : -1, run = hw + over * 1.2;
        const u0p = P(a[0], a[1], eave - drop), u1p = P(a[0] + ix * inw * run, a[1] + iy * inw * run, eave + rise);
        faces.push({ sp, nn, a3, b3, Ra, Rb, my: (a[1] + b[1]) / 2, len: el, up: [u1p[0] - u0p[0], u1p[1] - u0p[1]] });
      }
      faces.sort((f1, f2) => f2.my - f1.my);
      for (const f of faces) {
        const lit = 0.5 + 0.5 * Math.max(0, f.nn[0] * SUN[0] + f.nn[1] * SUN[1] + f.nn[2] * SUN[2]) + 0.12 * f.nn[2];
        const sp = f.sp;
        ctx.save();
        ctx.beginPath(); sp.forEach((p, i) => i ? ctx.lineTo(p[0], p[1]) : ctx.moveTo(p[0], p[1])); ctx.closePath();
        ctx.clip();
        ctx.fillStyle = rgb(mul(kind.b, lit)); ctx.fillRect(0, 0, W, Hh);
        const slope = Math.hypot(sp[3][0] - sp[0][0], sp[3][1] - sp[0][1]) + 1;
        const cnt = Math.round(f.len * (wood ? 26 : 60) * Math.max(0.4, slope / (S * 2.4)));
        for (let k = 0; k < cnt; k++) {
          const t = r(), s0 = r() * 0.95, s1 = Math.min(1.02, s0 + (wood ? 0.25 + r() * 0.5 : 0.08 + r() * 0.3));
          const tt = lerp(-0.25, 1.25, t);
          const ex = lerp(sp[0][0], sp[1][0], tt), ey = lerp(sp[0][1], sp[1][1], tt);
          const rx = ex + f.up[0] + (r() - 0.5) * S * (wood ? 0.02 : 0.12), ry = ey + f.up[1];
          const patch = fbm(t * f.len / 1.4 + h.id, s0 * 2.2, h.id + 7, 3);   // straw weathers in patches
          const c = mix(kind.b, kind.a, clamp(r() * 0.8 + patch * 0.8 - 0.3, 0, 1));
          ctx.strokeStyle = rgb(mul(c, lit * (0.72 + r() * 0.5) * (0.82 + 0.26 * s0)), 0.55 + r() * 0.4);
          ctx.lineWidth = S * (wood ? 0.05 + r() * 0.1 : 0.018 + r() * 0.035);
          ctx.beginPath(); ctx.moveTo(lerp(ex, rx, s0), lerp(ey, ry, s0)); ctx.lineTo(lerp(ex, rx, s1) + (r() - 0.5) * S * 0.05, lerp(ey, ry, s1)); ctx.stroke();
        }
        // moss where it stays damp, and darker straw where rain has run
        const damp = clamp(0.5 - f.nn[0] * 0.5 + f.nn[1] * 0.4, 0, 1);
        for (let k = 0; k < 7; k++) {
          if (r() > damp * 0.9 + (kind === thatches[2] ? 0.4 : 0)) continue;
          const t = r(), s0 = r() * r();
          const x = lerp(lerp(sp[0][0], sp[1][0], t), lerp(sp[3][0], sp[2][0], t), s0), y = lerp(lerp(sp[0][1], sp[1][1], t), lerp(sp[3][1], sp[2][1], t), s0);
          wash(ctx, x, y, S * (0.3 + r() * 0.9), rgb(mul([70, 88, 44], lit)), 'moss' + h.id + k + t, { alpha: 0.26, rough: 0.5 });
        }
        for (let k = 0; k < 3; k++) {
          const t = r();
          const x = lerp(sp[3][0], sp[2][0], t), y = lerp(sp[3][1], sp[2][1], t);
          wash(ctx, lerp(x, lerp(sp[0][0], sp[1][0], t), 0.4), lerp(y, lerp(sp[0][1], sp[1][1], t), 0.4), S * (0.25 + r() * 0.5), 'rgba(20,18,14,1)', 'run' + h.id + k + t, { alpha: 0.12, sy: 1.8, rough: 0.5, layers: 2 });
        }
        ctx.restore();
        // the cut edge of the thatch along the eave
        pen(ctx, [sp[0], sp[1]], { w: S * (wood ? 0.07 : 0.16), color: rgb(mul(kind.b, 0.42)), seed: 'ev' + h.id + f.my, wobble: 0.5, taper: 0.05, step: S * 0.12 });
        pen(ctx, [[sp[0][0], sp[0][1] - S * 0.07], [sp[1][0], sp[1][1] - S * 0.07]], { w: S * 0.05, color: rgb(mul(kind.a, lit * 1.05)), alpha: 0.55, seed: 'evl' + h.id + f.my, wobble: 0.5, dry: 1, step: S * 0.12 });
        pen(ctx, [sp[1], sp[2]], { w: S * 0.06, color: rgb(mul(kind.b, 0.5)), alpha: 0.6, seed: 'hip' + h.id + f.my, wobble: 0.4, step: S * 0.12 });
        sp.forEach((p, i) => i ? sil.lineTo(p[0], p[1]) : sil.moveTo(p[0], p[1])); sil.closePath();
        for (const p of sp) silPts.push(p);
      }
      // the ridge: turf or twisted straw laid along the top
      const R0 = ridgeOf(toW(ra, vm)), R1 = ridgeOf(toW(rb, vm)), Rm = ridgeOf(toW((ra + rb) / 2, vm));
      pen(ctx, [P(R0[0], R0[1], R0[2]), P(Rm[0], Rm[1], Rm[2]), P(R1[0], R1[1], R1[2])], { w: S * 0.3, color: rgb(mul(mix(kind.b, [60, 70, 40], 0.5), 0.78)), seed: 'rdg' + h.id, wobble: 0.6, taper: 0.1, step: S * 0.14 });
      pen(ctx, [P(R0[0], R0[1], R0[2] + 0.08), P(Rm[0], Rm[1], Rm[2] + 0.08), P(R1[0], R1[1], R1[2] + 0.08)], { w: S * 0.09, color: rgb(mul(kind.a, 0.95)), alpha: 0.5, seed: 'rdl' + h.id, wobble: 0.6, dry: 1, step: S * 0.14 });
      h.sil = sil; h.eave = eave; h.top = eave + rise; h.smoke = r() < 0.3 || h === hb; h.vent = P(Rm[0], Rm[1], Rm[2]);
      h.minY = Math.min.apply(null, pts.map(p => p[1]));
      scene.houses.push(h);
    }

    // ---- a few trees, each its own shape, standing where the map has them
    const trees = data.t.filter(t => inRegion(t[0], t[1], 2)).sort((a, b) => b[1] - a[1]);
    scene.trees = trees;
    for (const t of trees) {
      const r = rng('tree' + t[0] + t[1]), rad = Math.min(3.4, 1.6 + t[2] * 0.28), top = 4.5 + r() * 2.5;
      const base = P(t[0], t[1]);
      pen(ctx, [base, P(t[0] + 0.2, t[1], top * 0.5)], { w: S * 0.34, color: 'rgb(48,40,34)', seed: 'trk' + t[0], wobble: 0.5, taper: 0 });
      for (let k = 0; k < 520; k++) {
        const a = r() * 6.283, rr = Math.sqrt(r()) * rad, zz = top * (0.5 + 0.5 * r()) - rr * rr * 0.28;
        const lump = fbm(Math.cos(a) * rr * 0.6 + t[0], Math.sin(a) * rr * 0.6 + t[1], 41, 3);
        if (lump < 0.44) continue;
        const p = P(t[0] + Math.cos(a) * rr, t[1] + Math.sin(a) * rr, zz);
        const lit = 0.34 + 0.6 * clamp(Math.cos(a) * 0.55 + (zz / top - 0.62) * 1.5 + (lump - 0.5) * 1.6 + (r() - 0.5) * 0.4, -0.3, 1);
        wash(ctx, p[0], p[1], S * (0.1 + r() * 0.26), rgb(mul([52 + r() * 22, 66 + r() * 20, 40 + r() * 8], lit)), 'lf' + t[0] + k, { alpha: 0.7, rough: 0.55, layers: 1 });
      }
    }

    // ---- things left where the work stopped: a woodpile, hay drying, a wall half mended
    const r2 = rng('things');
    function near(h, dx, dy) { return [h.cx + dx, h.minY + dy]; }
    if (baker) {
      const d0 = baker.door;
      for (let k = 0; k < 46; k++) {         // split logs, stacked against the wall by the door
        const row = k % 6, col = (k / 6) | 0, p = P(d0[0] + 1.1 + col * 0.19 + (r2() - 0.5) * 0.05, d0[1] + 0.5, 0.12 + row * 0.15);
        ctx.fillStyle = rgb(mul([150, 122, 86], 0.55 + r2() * 0.5));
        tracePts(ctx, blobPts(p[0], p[1], S * 0.085, 'log' + k, 0.25, 8), true); ctx.fill();
        ctx.fillStyle = 'rgba(40,28,20,0.6)'; ctx.beginPath(); ctx.arc(p[0], p[1], S * 0.02, 0, 7); ctx.fill();
      }
      const sk = P(d0[0] - 1.0, d0[1] + 0.15, 0.35);    // a sack of kindling, dark with wet
      wash(ctx, sk[0], sk[1], S * 0.42, 'rgb(74,62,48)', 'sack', { alpha: 0.9, sy: 1.25, rough: 0.2 });
      for (let k = 0; k < 9; k++) pen(ctx, [[sk[0] + (r2() - 0.5) * S * 0.4, sk[1] - S * 0.35], [sk[0] + (r2() - 0.5) * S * 0.7, sk[1] - S * (0.7 + r2() * 0.3)]], { w: S * 0.035, color: 'rgb(58,46,36)', seed: 'kd' + k, wobble: 0.3 });
    }
    // ---- mist, made the size of the ground and never tiled; drawn live so it can drift
    const mq = 10, mw = Math.ceil(W / mq), mh = Math.ceil(Hh / mq);
    scene.mist = [0, 1].map(layer => {
      const m = document.createElement('canvas'); m.width = mw; m.height = mh;
      const mx = m.getContext('2d'), im = mx.createImageData(mw, mh), md = im.data;
      for (let j = 0; j < mh; j++) for (let i = 0; i < mw; i++) {
        const x = i * mq / S, y = j * mq / (S * KY);
        const v = fbm(x / (layer ? 17 : 34) + layer * 40, y / (layer ? 11 : 22), 301 + layer * 50, 5);
        const a = smooth(0.42, 0.74, v) * (layer ? 0.42 : 0.6);
        const warm = smooth(0.2, 0.9, i / mw);     // the mist takes the light on the sun's side
        const o = (j * mw + i) * 4;
        md[o] = lerp(188, 232, warm); md[o + 1] = lerp(196, 222, warm); md[o + 2] = lerp(204, 204, warm); md[o + 3] = a * 255;
      }
      mx.putImageData(im, 0, 0);
      return m;
    });
    return scene;
  }

  // The walker: an honest placeholder for the real modelled figure, to true size.
  function walker(ctx, x, y, s, look, phase, heading, still) {
    const skin = look.skinC, hair = look.hairC, cloth = look.clothC;
    const sw = Math.sin(phase) * (still ? 0 : 1);
    const hx = Math.cos(heading), hy = -Math.sin(heading) * KY;      // which way they face, on the screen
    const side = [-hy, hx], sl = Math.hypot(side[0], side[1]) || 1;  // across the shoulders
    const ax = side[0] / sl, ay = side[1] / sl * 0.55;
    const tall = 1.62 * KZ * s, wide = 0.2 * s, long = [0.5, 0.22, 0.5, 0.3][look.clothes];
    const hip = [x, y - tall * 0.47], sh = [x + hx * s * 0.03, y - tall * 0.84 + hy * s * 0.03];
    ctx.save(); ctx.lineCap = 'round'; ctx.lineJoin = 'round';
    // shadow, thrown the way every shadow in the lane is thrown
    ctx.save(); ctx.fillStyle = '#0c0e10';
    for (const [k, a] of [[1.15, 0.1], [1, 0.12], [0.8, 0.14]]) { ctx.globalAlpha = a; ctx.beginPath(); ctx.ellipse(x - s * 0.42, y + s * 0.02, s * 0.56 * k, s * 0.13 * k, -0.3, 0, 7); ctx.fill(); } ctx.restore();
    const far = (hy < 0) ? 1 : -1;     // draw the far limb first
    const limb = (from, to, w, col) => { ctx.strokeStyle = col; ctx.lineWidth = w; ctx.beginPath(); ctx.moveTo(from[0], from[1]); ctx.lineTo(to[0], to[1]); ctx.stroke(); };
    const legCol = look.clothes === 2 ? rgb(mul(cloth, 0.52)) : rgb(mul(skin, 0.82));
    for (const sd of [-1, 1]) {
      const st = sw * sd * 0.26 * s, hp = [hip[0] + ax * sd * wide * 0.42, hip[1] + ay * sd * wide * 0.42];
      const ft = [x + ax * sd * wide * 0.4 + hx * st, y + ay * sd * wide * 0.4 + hy * st - Math.max(0, -sw * sd) * s * 0.04];
      const kn = [(hp[0] + ft[0]) / 2 + hx * s * 0.03, (hp[1] + ft[1]) / 2 + hy * s * 0.03];
      limb(hp, kn, s * 0.1, legCol); limb(kn, ft, s * 0.08, legCol);
      limb(ft, [ft[0] + hx * s * 0.07, ft[1] + hy * s * 0.07], s * 0.075, '#3c2e24');
    }
    // what is worn: from up here it shows as length, fall and colour
    const hemY = y - tall * long, flare = look.clothes === 1 || look.clothes === 3 ? 1.35 : 1.05;
    const body = [[sh[0] - ax * wide, sh[1] - ay * wide], [sh[0] + ax * wide, sh[1] + ay * wide], [x + ax * wide * flare + hx * sw * s * 0.03, hemY + ay * wide], [x - ax * wide * flare - hx * sw * s * 0.03, hemY - ay * wide]];
    ctx.fillStyle = rgb(cloth); tracePts(ctx, [body[0], [sh[0], sh[1] - s * 0.05], body[1], body[2], [x, hemY + s * 0.03], body[3]], true); ctx.fill();
    ctx.fillStyle = 'rgba(0,0,0,0.24)'; tracePts(ctx, [body[0], [sh[0] - ax * wide * 0.1, sh[1]], [x - ax * wide * 0.2, hemY], body[3]], true); ctx.fill();   // the side away from the light
    if (look.clothes === 0) limb([x - ax * wide * 0.9, y - tall * 0.6 - ay * wide], [x + ax * wide * 0.9, y - tall * 0.6 + ay * wide], s * 0.035, '#3c2a1c');
    for (const sd of [-1, 1]) {
      const st = -sw * sd * 0.2 * s, a0 = [sh[0] + ax * sd * wide, sh[1] + ay * sd * wide + s * 0.03], el2 = [a0[0] + ax * sd * s * 0.03 + hx * st * 0.4, a0[1] + tall * 0.2 + hy * st * 0.4], hd = [el2[0] + hx * st * 0.6, el2[1] + tall * 0.17 + hy * st * 0.6];
      const sleeve = look.clothes === 3 ? rgb(mul(cloth, 0.85)) : look.clothes === 0 ? rgb(mul(skin, 0.9)) : rgb(mul(cloth, 0.9));
      limb(a0, el2, s * 0.075, look.clothes === 0 ? rgb(mul(cloth, 0.92)) : sleeve); limb(el2, hd, s * 0.06, look.clothes === 3 ? sleeve : rgb(mul(skin, 0.92)));
    }
    if (look.clothes === 3) { ctx.fillStyle = rgb(mul(cloth, 0.78)); ctx.beginPath(); ctx.ellipse(sh[0] - hx * s * 0.04, sh[1] + s * 0.02 - hy * s * 0.04, wide * 1.2, s * 0.09, Math.atan2(ay, ax), 0, 7); ctx.fill(); }
    // head and hair: mostly hair, from above
    const hr = s * 0.105, hc = [sh[0] + hx * s * 0.025, sh[1] - hr * 0.95 + hy * s * 0.025];
    ctx.fillStyle = rgb(mul(skin, 0.95)); ctx.beginPath(); ctx.ellipse(hc[0], hc[1], hr * 0.9, hr, 0, 0, 7); ctx.fill();
    ctx.fillStyle = rgb(hair);
    ctx.beginPath(); ctx.ellipse(hc[0] - hx * hr * 0.3, hc[1] - hr * 0.34 - hy * hr * 0.3, hr * 1.0, hr * 0.84, 0, 0, 7); ctx.fill();
    if (look.hair === 1) { ctx.beginPath(); ctx.ellipse(hc[0] - hx * hr * 1.15, hc[1] + hr * 0.1 - hy * hr * 1.1, hr * 0.36, hr * 0.5, 0, 0, 7); ctx.fill(); }
    if (look.hair === 2) { ctx.beginPath(); ctx.ellipse(hc[0] - hx * hr * 0.5, hc[1] + hr * 0.45 - hy * hr * 0.4, hr * 1.12, hr * 1.05, 0, 0, 7); ctx.fill(); }
    if (look.hair === 3) { ctx.strokeStyle = rgb(hair); ctx.lineWidth = hr * 0.5; ctx.beginPath(); ctx.moveTo(hc[0] - hx * hr * 0.8, hc[1] - hy * hr * 0.6); ctx.quadraticCurveTo(hc[0] - hx * hr * 1.7, hc[1] + hr * 1.5, hc[0] - hx * hr * 1.1 + sw * hr * 0.35, hc[1] + hr * 2.9); ctx.stroke(); }
    ctx.fillStyle = 'rgba(255,240,210,0.16)'; ctx.beginPath(); ctx.ellipse(hc[0] + hr * 0.3, hc[1] - hr * 0.55, hr * 0.4, hr * 0.26, 0, 0, 7); ctx.fill();
    ctx.restore();
  }

  window.Outdoors = { build, walker, KY, KZ, HOME };
})();
