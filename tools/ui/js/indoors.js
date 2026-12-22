// PLACEHOLDER SCENE. Indoors the game is seen through the player's own eyes; the real room is rendered.
// This one is painted here, by this file: one small room, a hearth with a live fire, a door ajar on the mist.
(function () {
  'use strict';
  const H = window.Hand, { rng, noise, fbm, lerp, clamp, smooth, pen, wash, blobPts, tracePts } = H;
  const rgb = (c, a) => 'rgba(' + (c[0] | 0) + ',' + (c[1] | 0) + ',' + (c[2] | 0) + ',' + (a == null ? 1 : a) + ')';

  // where things are, as fractions of the painted width and of the height
  const AT = { hearth: [0.36, 0.635], door: [0.665, 0.42], chest: [0.555, 0.655], slit: [0.1, 0.36] };

  function build(w, h, dpr) {
    const PW = Math.max(w * 1.45, 860);
    const cv = document.createElement('canvas'); cv.width = Math.round(PW * dpr); cv.height = Math.round(h * dpr);
    const ctx = cv.getContext('2d'); ctx.scale(dpr, dpr);
    const floorY = h * 0.64, hx = PW * AT.hearth[0], hy = h * AT.hearth[1], dx = PW * AT.door[0];
    const u = h / 852;   // the room is drawn to the height of the screen
    const r = rng('room');
    // light at a point: warm from the fire, cold from the door, almost nothing else
    const warmAt = (x, y) => 1 / (1 + Math.pow(Math.hypot(x - hx, (y - hy + 30 * u) * 1.2) / (120 * u), 2));
    const coldAt = (x, y) => 0.75 / (1 + Math.pow(Math.hypot((x - dx) * 1.5, (y - h * 0.5) * 0.8) / (120 * u), 2.4));
    const lit = (base, x, y, k) => {
      const wm = warmAt(x, y), cd = coldAt(x, y), a = 0.075;
      return [base[0] * (a + wm * 1.25 + cd * 0.6) * k, base[1] * (a + wm * 0.68 + cd * 0.68) * k, base[2] * (a + wm * 0.3 + cd * 0.74) * k];
    };

    ctx.fillStyle = '#080605'; ctx.fillRect(0, 0, PW, h);

    // the back wall: rubble, mostly lost in the dark; a stone shows only where light reaches its near side
    const top = h * 0.13;
    const wall = document.createElement('canvas'); wall.width = cv.width; wall.height = cv.height;
    const wx = wall.getContext('2d'); wx.scale(dpr, dpr);
    for (let k = 0; k < 1100; k++) {
      const x = r() * PW, y = top + r() * (floorY - top + 8), rr = (7 + r() * r() * 26) * u;
      const tone = [132 + r() * 30, 122 + r() * 24, 108 + r() * 22];
      const p = blobPts(x, y, rr, 'ws' + k, 0.2, 7 + (r() * 4 | 0));
      for (const q of p) q[1] = y + (q[1] - y) * (0.5 + r() * 0.2);
      wx.fillStyle = 'rgba(0,0,0,0.3)'; tracePts(wx, p.map(q => [q[0] + 1.5, q[1] + 2.5]), true); wx.fill();     // the joint below it
      const c0 = lit(tone, x, y, 0.34 + r() * 0.2);
      wx.fillStyle = rgb(c0); tracePts(wx, p, true); wx.fill();
      // the side of the stone that faces the fire, or the door, is a little lighter
      const toFire = Math.atan2(hy - y, hx - x), wm = warmAt(x, y), cd = coldAt(x, y);
      const ang = cd > wm ? Math.atan2(h * 0.45 - y, dx - x) : toFire;
      wx.save(); tracePts(wx, p, true); wx.clip();
      wx.fillStyle = rgb(lit(tone, x, y, 0.75)); wx.globalAlpha = 0.55;
      tracePts(wx, blobPts(x + Math.cos(ang) * rr * 0.75, y + Math.sin(ang) * rr * 0.5, rr * 0.62, 'wl' + k, 0.3, 8), true); wx.fill();
      wx.restore();
    }
    ctx.save(); ctx.filter = 'blur(' + (3.2 * u).toFixed(2) + 'px)'; ctx.setTransform(1, 0, 0, 1, 0, 0); ctx.drawImage(wall, 0, 0); ctx.restore();
    // smoke-browned lime clinging in patches, and damp low down
    for (let k = 0; k < 12; k++) { const x = r() * PW, y = top + r() * (floorY - top) * 0.8; wash(ctx, x, y, (40 + r() * 70) * u, rgb(lit([170, 150, 122], x, y, 0.7)), 'lm' + k, { alpha: 0.05, rough: 0.5 }); }
    const dg = ctx.createLinearGradient(0, floorY - 90 * u, 0, floorY + 8 * u); dg.addColorStop(0, 'rgba(0,0,0,0)'); dg.addColorStop(1, 'rgba(0,0,0,0.5)');
    ctx.fillStyle = dg; ctx.fillRect(0, floorY - 90 * u, PW, 100 * u);

    // floor: beaten earth, smooth and a little shiny where it is trodden
    const fq = 3, fw = Math.ceil(PW / fq), fh = Math.ceil((h - floorY + 12) / fq);
    const fl = document.createElement('canvas'); fl.width = fw; fl.height = fh;
    const fx = fl.getContext('2d'), fim = fx.createImageData(fw, fh), fd = fim.data;
    for (let j = 0; j < fh; j++) for (let i = 0; i < fw; i++) {
      const x = i * fq, y = floorY - 6 * u + j * fq, t = clamp((y - floorY) / (h - floorY), 0, 1);
      const edge = floorY + (fbm(x / 90, 2, 7, 3) - 0.5) * 9 * u;
      const X = (x - PW * 0.5) / (0.35 + t * 1.3), Z = 60 / (0.12 + t);
      const n1 = fbm(X / 70, Z / 26, 33, 4), n2 = noise(X / 6, Z / 3, 37);
      const wm = 1 / (1 + Math.pow(Math.hypot(x - hx, (y - hy - 20 * u) * 2.3) / (150 * u), 2)), cd = coldAt(x, floorY) * 0.25;
      const v = 0.07 + wm * 0.95 + cd, m = 0.7 + n1 * 0.5 + (n2 - 0.5) * 0.16;
      const o = (j * fw + i) * 4;
      fd[o] = 104 * v * m; fd[o + 1] = 80 * (0.07 + wm * 0.6 + cd * 1.1) * m; fd[o + 2] = 60 * (0.07 + wm * 0.3 + cd * 1.3) * m; fd[o + 3] = y < edge ? 0 : 255;
    }
    fx.putImageData(fim, 0, 0);
    ctx.imageSmoothingQuality = 'high'; ctx.drawImage(fl, 0, floorY - 6 * u, PW, fh * fq);
    for (let k = 0; k < 60; k++) {      // a few stones and straws on the floor, gathered at the foot of the wall
      const x = r() * PW, t = r() * r() * r(), y = floorY + 6 * u + t * (h - floorY), rr = (1.5 + t * 7) * u;
      const wm = warmAt(x, y * 0.9);
      ctx.fillStyle = rgb([150 * (0.1 + wm), 120 * (0.1 + wm * 0.6), 90 * (0.1 + wm * 0.3)], 0.8);
      tracePts(ctx, blobPts(x, y, rr, 'fs' + k, 0.3, 8).map(q => [q[0], y + (q[1] - y) * 0.45]), true); ctx.fill();
    }

    // rafters and the underside of the thatch, going up into the dark
    ctx.fillStyle = '#060504'; ctx.fillRect(0, 0, PW, top * 0.7);
    for (let k = 0; k < 9; k++) {
      const x0 = PW * (0.02 + k * 0.118 + (r() - 0.5) * 0.03), lean = (x0 - PW * 0.45) * 0.55;
      const wm = warmAt(x0, top + 30) * 0.7 + 0.05;
      pen(ctx, [[x0 + lean, -10], [x0 + lean * 0.4, top * 0.6], [x0, top * 1.32 + r() * 14 * u]], { w: (13 + r() * 9) * u, color: rgb([92 * wm + 8, 62 * wm + 6, 38 * wm + 5]), seed: 'raf' + k, wobble: 0.8, taper: 0 });
    }
    for (let k = 0; k < 260; k++) { const x = r() * PW, y = r() * top * 1.05, wm = warmAt(x, top + 60) * 0.5; ctx.strokeStyle = rgb([130 * wm + 9, 104 * wm + 8, 62 * wm + 6], 0.5); ctx.lineWidth = 0.6 + r(); ctx.beginPath(); ctx.moveTo(x, y); ctx.lineTo(x + (r() - 0.5) * 26, y + 9 + r() * 22); ctx.stroke(); }
    // a bunch of herbs hung to dry: a shape against the wall, nothing more
    const bx = PW * 0.215, by = top * 1.1;
    pen(ctx, [[bx, by - 12 * u], [bx + 2, by + 34 * u]], { w: 1.2, color: '#050404', seed: 'cord', wobble: 0.3 });
    for (let k = 0; k < 34; k++) pen(ctx, [[bx + (r() - 0.5) * 7, by + 30 * u], [bx + (r() - 0.5) * 44 * u, by + (72 + r() * 46) * u]], { w: 1 + r() * 1.6, color: rgb(lit([70, 74, 46], bx + 30, by + 80, 0.55)), seed: 'hb' + k, wobble: 0.7 });

    // ---- the door, ajar: the only daylight
    const dt = h * 0.2, db = floorY + 9 * u, dw = 78 * u;
    const dq = [[dx - dw * 0.5, dt + 5 * u], [dx + dw * 0.5, dt], [dx + dw * 0.52, db], [dx - dw * 0.47, db + 3 * u]];
    ctx.save();
    ctx.beginPath(); dq.forEach((p, i) => i ? ctx.lineTo(p[0], p[1]) : ctx.moveTo(p[0], p[1])); ctx.closePath(); ctx.clip();
    const og = ctx.createLinearGradient(0, dt, 0, db);
    og.addColorStop(0, '#ccd2cf'); og.addColorStop(0.55, '#b3bbb5'); og.addColorStop(1, '#8f9689');
    ctx.fillStyle = og; ctx.fillRect(dx - dw, dt - 5, dw * 2, db - dt + 12);
    // outside, through the mist: a wall, a roof, the lane going off
    ctx.filter = 'blur(' + (7 * u).toFixed(1) + 'px)';
    wash(ctx, dx + 16 * u, dt + (db - dt) * 0.6, 60 * u, '#8a9490', 'far-roof', { alpha: 0.3, sy: 0.5, rough: 0.3 });
    wash(ctx, dx - 22 * u, dt + (db - dt) * 0.76, 66 * u, '#737c75', 'far-wall', { alpha: 0.36, sy: 0.34, rough: 0.3 });
    wash(ctx, dx, db + 4 * u, 80 * u, '#62665a', 'lane', { alpha: 0.5, sy: 0.3, rough: 0.3 });
    ctx.filter = 'none';
    ctx.restore();
    // the door leaf, swung in to the right, its edge catching the light
    const leaf = [[dx + dw * 0.5, dt], [dx + dw * 1.25, dt + 14 * u], [dx + dw * 1.22, db + 20 * u], [dx + dw * 0.52, db]];
    ctx.fillStyle = '#0d0a08'; ctx.beginPath(); leaf.forEach((p, i) => i ? ctx.lineTo(p[0], p[1]) : ctx.moveTo(p[0], p[1])); ctx.closePath(); ctx.fill();
    for (let k = 1; k < 5; k++) pen(ctx, [[dx + dw * (0.5 + k * 0.15), dt + k * 3 * u], [dx + dw * (0.52 + k * 0.14), db + k * 4 * u]], { w: 1.1, color: '#030202', seed: 'pl' + k, wobble: 0.5 });
    pen(ctx, [[dx + dw * 0.5, dt + 3], [dx + dw * 0.52, db - 2]], { w: 2.4 * u, color: '#aeb6b2', alpha: 0.8, seed: 'rim', wobble: 0.5, taper: 0.1 });
    // jamb stones standing proud of the light
    for (let k = 0; k < 15; k++) { const t = k / 14, y = lerp(dt, db, t), x = dx - dw * 0.5 + (r() - 0.6) * 9 * u; ctx.fillStyle = rgb([14 + r() * 8, 13 + r() * 6, 12]); tracePts(ctx, blobPts(x - 5 * u, y, (7 + r() * 5) * u, 'jb' + k, 0.3, 7).map(q => [q[0], y + (q[1] - y) * (0.7 + r() * 0.5)]), true); ctx.fill(); if (k % 3 === 1) pen(ctx, [[x + 6 * u, y - 5 * u], [x + 7 * u, y + 4 * u]], { w: 1, color: '#8a928e', alpha: 0.3, seed: 'jr' + k, wobble: 0.4, taper: 0.5 }); }
    pen(ctx, [[dx - dw * 0.62, dt - 2 * u], [dx + dw * 0.66, dt - 8 * u]], { w: 15 * u, color: '#15100c', seed: 'lintel', wobble: 0.5, taper: 0 });
    // light on the floor: a soft-sided wedge, broken by the unevenness of the earth
    ctx.save(); ctx.filter = 'blur(' + (12 * u).toFixed(1) + 'px)'; ctx.globalCompositeOperation = 'lighter';
    ctx.fillStyle = 'rgba(128,140,138,0.36)';
    ctx.beginPath(); ctx.moveTo(dx - dw * 0.4, db); ctx.lineTo(dx + dw * 0.45, db); ctx.lineTo(dx - dw * 0.3, h + 40); ctx.lineTo(dx - dw * 3.6, h + 40); ctx.closePath(); ctx.fill();
    ctx.restore();

    // ---- a slit of a window on the far side, barely lit
    const sx = PW * AT.slit[0], sy = h * AT.slit[1];
    ctx.fillStyle = '#7b8683'; tracePts(ctx, blobPts(sx, sy, 15 * u, 'slit', 0.15, 10).map(p => [sx + (p[0] - sx) * 0.3, p[1]]), true); ctx.fill();
    wash(ctx, sx + 10 * u, sy + 6 * u, 34 * u, '#59605c', 'slitglow', { alpha: 0.12, rough: 0.3 });

    // ---- the chest by the door: where what you wear is kept
    const cx = PW * AT.chest[0], cy = h * AT.chest[1];
    ctx.fillStyle = '#17110c';
    ctx.beginPath(); ctx.moveTo(cx - 44 * u, cy - 26 * u); ctx.lineTo(cx + 42 * u, cy - 29 * u); ctx.lineTo(cx + 46 * u, cy + 22 * u); ctx.lineTo(cx - 47 * u, cy + 25 * u); ctx.closePath(); ctx.fill();
    ctx.fillStyle = '#2a211a';
    ctx.beginPath(); ctx.moveTo(cx - 44 * u, cy - 26 * u); ctx.lineTo(cx - 34 * u, cy - 40 * u); ctx.lineTo(cx + 48 * u, cy - 43 * u); ctx.lineTo(cx + 42 * u, cy - 29 * u); ctx.closePath(); ctx.fill();
    pen(ctx, [[cx - 33 * u, cy - 40 * u], [cx + 47 * u, cy - 43 * u]], { w: 1.6, color: '#8f9893', alpha: 0.55, seed: 'chr', wobble: 0.5, dry: 1 });
    pen(ctx, [[cx - 44 * u, cy - 26 * u], [cx + 42 * u, cy - 29 * u]], { w: 1.2, color: '#040303', seed: 'chl', wobble: 0.5 });
    for (let k = 0; k < 3; k++) pen(ctx, [[cx + (-30 + k * 30) * u, cy - 25 * u], [cx + (-31 + k * 31) * u, cy + 22 * u]], { w: 1, color: '#060404', alpha: 0.7, seed: 'chp' + k, wobble: 0.6 });
    wash(ctx, cx + 12 * u, cy - 44 * u, 20 * u, '#5d6c78', 'cloth', { alpha: 0.75, sy: 0.4, rough: 0.2 });   // folded cloth on the lid
    wash(ctx, cx + 16 * u, cy - 47 * u, 13 * u, '#8e9aa0', 'clothl', { alpha: 0.3, sy: 0.3, rough: 0.3 });

    // ---- the hearth: a kerb of stones on the floor, a back stone, soot up the wall
    wash(ctx, hx, hy - 180 * u, 70 * u, '#020202', 'soot', { alpha: 0.3, sy: 2.2, rough: 0.5, layers: 4 });
    const back = [[hx - 74 * u, hy + 6 * u], [hx - 78 * u, hy - 60 * u], [hx - 66 * u, hy - 128 * u], [hx - 20 * u, hy - 140 * u], [hx + 40 * u, hy - 134 * u], [hx + 72 * u, hy - 118 * u], [hx + 80 * u, hy - 40 * u], [hx + 76 * u, hy + 6 * u]];
    let bg = ctx.createRadialGradient(hx, hy - 6 * u, 6 * u, hx, hy - 20 * u, 130 * u);
    bg.addColorStop(0, '#4e2610'); bg.addColorStop(0.45, '#1f100a'); bg.addColorStop(1, '#090605');
    ctx.fillStyle = bg; tracePts(ctx, back, true); ctx.fill();
    ctx.save(); tracePts(ctx, back, true); ctx.clip();
    for (let k = 0; k < 16; k++) wash(ctx, hx + (r() - 0.5) * 120 * u, hy - (10 + r() * 110) * u, (10 + r() * 26) * u, '#000', 'bk' + k, { alpha: 0.2, rough: 0.5, sy: 0.7 });
    ctx.restore();
    wash(ctx, hx, hy + 10 * u, 96 * u, '#050403', 'ashbed', { alpha: 0.95, sy: 0.36, rough: 0.12 });
    wash(ctx, hx + 4 * u, hy + 10 * u, 74 * u, '#2e2a27', 'ash', { alpha: 0.6, sy: 0.28, rough: 0.3 });
    for (let k = 0; k < 17; k++) {        // kerb stones: dark, with the fire on their inner faces only
      const a2 = Math.PI * (0.04 + k / 16 * 0.92 + (r() - 0.5) * 0.03), x = hx + Math.cos(a2) * 108 * u * (0.93 + r() * 0.14), y = hy + 16 * u + Math.sin(a2) * 30 * u;
      const rr = (8 + r() * r() * 16) * u, p = blobPts(x, y, rr, 'hs' + k, 0.2, 8).map(q => [q[0], y + (q[1] - y) * 0.62]);
      ctx.fillStyle = 'rgba(0,0,0,0.7)'; tracePts(ctx, p.map(q => [q[0] + (x - hx) * 0.06, q[1] + 5 * u]), true); ctx.fill();
      ctx.fillStyle = rgb([34 + r() * 14, 26 + r() * 8, 20]); tracePts(ctx, p, true); ctx.fill();
      ctx.save(); tracePts(ctx, p, true); ctx.clip();
      const gl = ctx.createRadialGradient(hx, hy - 8 * u, 30 * u, hx, hy - 8 * u, 150 * u);
      gl.addColorStop(0, 'rgba(206,96,34,0.7)'); gl.addColorStop(0.62, 'rgba(140,56,20,0.36)'); gl.addColorStop(1, 'rgba(90,30,10,0)');
      ctx.fillStyle = gl;
      tracePts(ctx, blobPts(x + (hx - x) * 0.16, y - rr * 0.36, rr * 0.6, 'hg' + k, 0.4, 9).map(q => [q[0], y - rr * 0.36 + (q[1] - y + rr * 0.36) * 0.4]), true); ctx.fill();
      ctx.restore();
    }
    // an iron pot, and a jug that has stood there for years
    const px = hx + 128 * u, py = hy + 34 * u;
    wash(ctx, px, py, 26 * u, '#0c0a09', 'pot', { alpha: 1, sy: 0.92, rough: 0.07, layers: 1 });
    pen(ctx, [[px - 21 * u, py - 8 * u], [px - 23 * u, py + 6 * u], [px - 15 * u, py + 18 * u]], { w: 3.4 * u, color: '#c26a2a', alpha: 0.75, seed: 'potl', wobble: 0.3, taper: 0.3 });
    pen(ctx, [[px - 19 * u, py - 24 * u], [px + 19 * u, py - 25 * u]], { w: 3 * u, color: '#261c15', seed: 'potrim', wobble: 0.3 });
    const jx = hx - 132 * u, jy = hy + 14 * u;
    wash(ctx, jx, jy, 21 * u, '#4d2f1d', 'jug', { alpha: 1, sy: 1.3, rough: 0.07, layers: 1 });
    wash(ctx, jx, jy - 32 * u, 9 * u, '#4d2f1d', 'jugn', { alpha: 1, sy: 1.1, rough: 0.07, layers: 1 });
    pen(ctx, [[jx + 12 * u, jy - 18 * u], [jx + 17 * u, jy + 2 * u], [jx + 12 * u, jy + 20 * u]], { w: 3.6 * u, color: '#d98a44', alpha: 0.7, seed: 'jugl', wobble: 0.3, taper: 0.3 });
    wash(ctx, jx - 16 * u, jy + 27 * u, 28 * u, '#000', 'jugs', { alpha: 0.5, sy: 0.25 });

    // the dark closes in at the sides and overhead
    const vg = ctx.createRadialGradient(PW * 0.5, h * 0.55, h * 0.25, PW * 0.5, h * 0.55, PW * 0.75);
    vg.addColorStop(0, 'rgba(0,0,0,0)'); vg.addColorStop(1, 'rgba(0,0,0,0.6)');
    ctx.fillStyle = vg; ctx.fillRect(0, 0, PW, h);
    return { canvas: cv, PW, h, u, hearth: [hx, hy], door: [dx, (dt + db) / 2, dw, db - dt], chest: [cx, cy] };
  }

  // The fire, drawn every frame: coals with the colour of their heat, and a few flames. banked 0..1 lowers it.
  function fire(ctx, room, t, banked) {
    const [hx, hy] = room.hearth, u = room.u, r = rng('coals');
    const live = 1 - 0.8 * (banked || 0);
    const flick = 0.86 + 0.14 * noise(t * 2.7, 1, 3) + 0.05 * Math.sin(t * 9.1);
    ctx.save();
    ctx.globalCompositeOperation = 'lighter';
    let g = ctx.createRadialGradient(hx, hy - 22 * u, 4, hx, hy - 22 * u, 300 * u);
    g.addColorStop(0, 'rgba(255,150,60,' + (0.24 * flick * live) + ')'); g.addColorStop(0.35, 'rgba(210,90,30,' + (0.1 * flick * live) + ')'); g.addColorStop(1, 'rgba(120,40,10,0)');
    ctx.fillStyle = g; ctx.fillRect(hx - 320 * u, hy - 330 * u, 640 * u, 620 * u);
    ctx.restore();
    // logs
    pen(ctx, [[hx - 52 * u, hy + 6 * u], [hx + 30 * u, hy - 6 * u]], { w: 15 * u, color: '#140d09', seed: 'log1', wobble: 0.4, taper: 0 });
    pen(ctx, [[hx - 22 * u, hy - 10 * u], [hx + 56 * u, hy + 8 * u]], { w: 13 * u, color: '#1a110b', seed: 'log2', wobble: 0.4, taper: 0 });
    // coals: red where they are cooling, yellow-white where the air reaches them
    for (let k = 0; k < 48; k++) {
      const x = hx + (r() - 0.5) * 104 * u, y = hy + 5 * u + (r() - 0.5) * 22 * u, rr = (2.5 + r() * 6) * u;
      const heat = clamp(0.25 + 0.75 * noise(k * 3.1, t * 0.55 + k, 9) - Math.abs(x - hx) / (150 * u), 0, 1) * (0.4 + 0.6 * live);
      const c = heat > 0.66 ? [255, 214, 140] : heat > 0.4 ? [246, 128, 40] : [150, 34, 14];
      ctx.fillStyle = rgb(c, 0.35 + heat * 0.6);
      tracePts(ctx, blobPts(x, y, rr, 'coal' + k, 0.35, 8), true); ctx.fill();
    }
    if (banked > 0.02) { ctx.globalAlpha = Math.min(0.85, banked); wash(ctx, hx, hy + 3 * u, 62 * u, '#57514b', 'banked', { alpha: 0.75, sy: 0.34, rough: 0.25 }); ctx.globalAlpha = 1; }
    // flames: each its own height and lean, hottest low down. Nothing flies off them.
    // They are painted small and drawn up, which softens their edges as a blur would, at a fraction of the cost.
    const fq = 3, fs = 280 * u, fc = room.flame || (room.flame = document.createElement('canvas'));
    if (fc.width !== Math.ceil(fs / fq)) { fc.width = Math.ceil(fs / fq); fc.height = Math.ceil(fs / fq); }
    const f = fc.getContext('2d'); f.setTransform(1, 0, 0, 1, 0, 0); f.clearRect(0, 0, fc.width, fc.height);
    f.setTransform(1 / fq, 0, 0, 1 / fq, -(hx - fs / 2) / fq, -(hy - fs * 0.8) / fq);
    f.globalCompositeOperation = 'lighter';
    const tongue = (bx, base, tall, lean, wd, col) => {
      f.fillStyle = col;
      f.beginPath(); f.moveTo(bx - wd, base);
      f.bezierCurveTo(bx - wd * 1.5, base - tall * 0.34, bx + lean * 0.2 - wd * 0.9, base - tall * 0.55, bx + lean * 0.7 - wd * 0.16, base - tall * 0.8);
      f.quadraticCurveTo(bx + lean * 0.9, base - tall * 0.94, bx + lean, base - tall);
      f.quadraticCurveTo(bx + lean * 0.86 + wd * 0.3, base - tall * 0.8, bx + lean * 0.5 + wd * 0.75, base - tall * 0.5);
      f.bezierCurveTo(bx + wd * 1.6, base - tall * 0.3, bx + wd * 1.3, base - tall * 0.1, bx + wd, base);
      f.closePath(); f.fill();
    };
    for (let k = 0; k < 6; k++) {
      const bx = hx + (k - 2.5) * 15 * u + (noise(k, 4, 2) - 0.5) * 14 * u;
      const tall = (40 + 78 * noise(k * 1.9, t * 1.3 + k * 7, 5)) * u * live * (k === 2 ? 1.3 : k === 3 ? 1.1 : 0.8);
      if (tall < 8 * u) continue;
      const lean = (noise(k * 2.3, t * 0.9, 6) - 0.45) * 30 * u, wd = (9 + 6 * noise(k, t * 1.7, 8)) * u;
      tongue(bx, hy + 2 * u, tall * 1.06, lean, wd * 1.5, 'rgba(150,36,8,0.22)');
      tongue(bx, hy + 2 * u, tall, lean, wd * 1.2, 'rgba(190,56,12,0.3)');
      tongue(bx, hy + 2 * u, tall * 0.8, lean * 0.8, wd * 0.9, 'rgba(236,116,26,0.42)');
      tongue(bx, hy + 2 * u, tall * 0.5, lean * 0.5, wd * 0.6, 'rgba(255,206,110,0.5)');
      tongue(bx, hy + 2 * u, tall * 0.26, lean * 0.3, wd * 0.4, 'rgba(255,244,214,0.5)');
    }
    f.fillStyle = 'rgba(255,190,100,' + (0.16 * live * flick) + ')';
    for (const k of [1, 0.7, 0.45]) { f.beginPath(); f.ellipse(hx, hy - 4 * u, 62 * u * k, 20 * u * k, 0, 0, 7); f.fill(); }
    ctx.save(); ctx.globalCompositeOperation = 'lighter'; ctx.imageSmoothingQuality = 'high';
    ctx.drawImage(fc, hx - fs / 2, hy - fs * 0.8, fs, fs);
    ctx.restore();
  }

  window.Indoors = { build, fire, AT };
})();
