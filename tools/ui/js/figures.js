// PLACEHOLDER FIGURE. The real figure is a modelled, clothed person as real as the houses.
// Until it exists nothing here pretends to be it: the figure is a dark shape standing in the hut's doorway,
// seen from behind against the mist, with the fire's light along one side. Proportions, hair and the hang of
// the cloth are true enough to choose by; the face is not shown at all.
(function () {
  'use strict';
  const H = window.Hand, { noise, fbm, clamp, smooth, blobPts, tracePts } = H;
  const rgb = (c, a) => 'rgba(' + (c[0] | 0) + ',' + (c[1] | 0) + ',' + (c[2] | 0) + ',' + (a == null ? 1 : a) + ')';
  const mul = (c, k) => [c[0] * k, c[1] * k, c[2] * k];

  const CHOICES = {
    who: ['girl', 'boy'],
    hair: ['cropped', 'tied back', 'loose', 'braided'],
    hairC: [['black', [34, 29, 27]], ['dark brown', [74, 51, 36]], ['red-brown', [128, 68, 38]], ['straw', [182, 150, 94]], ['grey', [150, 146, 138]]],
    clothes: ['tunic', 'smock', 'shirt and breeches', 'cloak'],
    clothC: [['undyed wool', [196, 182, 152]], ['woad blue', [76, 98, 122]], ['madder red', [150, 72, 50]], ['weld green', [110, 114, 66]], ['walnut brown', [100, 74, 54]]],
    skinC: [['', [240, 212, 186]], ['', [224, 184, 150]], ['', [198, 150, 112]], ['', [162, 114, 80]], ['', [122, 82, 56]], ['', [86, 58, 42]]]
  };
  const DEFAULT = { who: 0, hair: 3, hairC: 1, clothes: 0, clothC: 1, skinC: 2 };
  function resolve(look) {
    return Object.assign({}, look, { hairC: CHOICES.hairC[look.hairC][1], clothC: CHOICES.clothC[look.clothC][1], skinC: CHOICES.skinC[look.skinC][1] });
  }

  // The body in its own colours, from behind. c: centre x, g: ground y, T: height. Nothing is outlined.
  function body(ctx, c, g, T, look0, flat) {
    const look = resolve(look0), girl = look0.who === 0, k = look0.clothes;
    const sh = girl ? 0.097 : 0.107, sway = 0.014;
    // the weight is on one leg, so the hips and shoulders tip a little against each other
    const pt = (x, y) => [c + (x + sway * Math.sin((y - 0.1) * 3.4)) * T, g - y * T];
    const fill = (pts, col) => { ctx.fillStyle = flat ? (col === flat.show || (flat.also && col === flat.also) ? flat.on : flat.off) : rgb(col); tracePts(ctx, pts, true); ctx.fill(); };
    const skin = look.skinC, cloth = look.clothC, hair = look.hairC, dark = k === 2 ? cloth : mul(cloth, 0.6);
    const cloak = k === 3;
    if (flat) { flat.show = flat.part === 'hair' ? hair : cloth; }

    for (const s of [-1, 1]) {            // legs and soft shoes
      const hx = s * 0.047, kx = s * 0.05 + (s > 0 ? 0.008 : 0), ax = s * 0.046 + (s > 0 ? 0.016 : 0);
      fill([pt(hx + s * 0.05, 0.5), pt(hx + s * 0.05, 0.4), pt(kx + s * 0.035, 0.285), pt(kx + s * 0.032, 0.24), pt(kx + s * 0.04, 0.17), pt(ax + s * 0.024, 0.07), pt(ax + s * 0.02, 0.035),
        pt(ax - s * 0.02, 0.035), pt(ax - s * 0.022, 0.08), pt(kx - s * 0.032, 0.17), pt(kx - s * 0.027, 0.25), pt(kx - s * 0.036, 0.4), pt(hx - s * 0.046, 0.49)], k === 2 ? dark : skin);
      if (k === 2) fill([pt(ax + s * 0.026, 0.2), pt(ax + s * 0.024, 0.07), pt(ax + s * 0.02, 0.035), pt(ax - s * 0.02, 0.035), pt(ax - s * 0.022, 0.08), pt(ax - s * 0.027, 0.2)], skin);
      fill([pt(ax - s * 0.026, 0.05), pt(ax - s * 0.027, 0.012), pt(ax + s * 0.004, 0.0), pt(ax + s * 0.04, 0.004), pt(ax + s * 0.046, 0.022), pt(ax + s * 0.026, 0.05)], [58, 44, 34]);
    }
    if (!cloak) for (const s of [-1, 1]) {   // arms, hanging; the off hand a little forward of the hip
      const o = s > 0 ? 0.01 : 0, end = [0.7, 0.5, 0.6][k];
      const arm = [pt(s * (sh - 0.012), 0.835), pt(s * (sh + 0.024), 0.8), pt(s * (sh + 0.036), 0.66), pt(s * (sh + 0.034 - o), 0.5), pt(s * (sh + 0.036 - o), 0.455), pt(s * (sh + 0.024 - o), 0.418),
        pt(s * (sh + 0.004 - o), 0.44), pt(s * (sh + 0.006 - o), 0.5), pt(s * (sh - 0.006), 0.66), pt(s * (sh - 0.03), 0.76)];
      fill(arm, skin);
      const w = k === 1 ? 0.012 : 0.004;
      fill([arm[0], arm[1], pt(s * (sh + 0.038 + w), 0.66 > end ? 0.66 : end + 0.03), pt(s * (sh + 0.036 + w), end), pt(s * (sh - 0.004 - w), end - 0.006), pt(s * (sh - 0.012 - w), 0.68), arm[9]], cloth);
    }
    // what is worn: each hangs its own way
    const B = k === 0 ? [[sh, 0.836], [sh - 0.006, 0.73], [0.079, 0.61], [0.092, 0.52], [0.124, 0.345], [0.06, 0.33], [0, 0.338]]
      : k === 1 ? [[sh, 0.836], [sh - 0.004, 0.73], [0.094, 0.6], [0.118, 0.4], [0.15, 0.185], [0.07, 0.172], [0, 0.18]]
      : k === 2 ? [[sh, 0.836], [sh - 0.006, 0.73], [0.083, 0.6], [0.094, 0.5], [0.1, 0.455], [0.05, 0.445], [0, 0.45]]
      : [[sh + 0.014, 0.83], [sh + 0.038, 0.7], [0.15, 0.5], [0.168, 0.33], [0.176, 0.225], [0.09, 0.205], [0, 0.215]];
    const shape = [pt(-0.03, 0.862), pt(0.03, 0.862)];
    B.forEach(p => shape.push(pt(p[0], p[1])));
    B.slice(0, -1).reverse().forEach((p, i) => shape.push(pt(-p[0] * (i === 1 ? 0.94 : 1), p[1] + (i < 2 ? 0.012 : 0))));   // the hem never hangs level
    fill(shape, cloth);
    if (k === 0) fill([pt(-0.082, 0.618), pt(0, 0.607), pt(0.082, 0.62), pt(0.082, 0.6), pt(0, 0.589), pt(-0.082, 0.598)], [52, 38, 26]);
    if (cloak) fill([pt(-0.075, 0.842), pt(-0.05, 0.888), pt(0.05, 0.89), pt(0.078, 0.845), pt(0.045, 0.79), pt(0, 0.772), pt(-0.045, 0.792)], flat ? cloth : mul(cloth, 0.74));   // the hood, lying back
    // neck, ears, head
    fill([pt(-0.024, 0.895), pt(-0.029, 0.85), pt(0.029, 0.85), pt(0.024, 0.895)], mul(skin, 0.9));
    const hc = pt(0.002, 0.928), rx = T * 0.054, ry = T * 0.071;
    const oval = (cx, cy, ax, ay, n) => { const o = []; for (let i = 0; i < n; i++) { const a = i / n * Math.PI * 2; o.push([cx + Math.cos(a) * ax * (1 - 0.1 * Math.max(0, Math.sin(a))), cy + Math.sin(a) * ay]); } return o; };
    fill(oval(hc[0], hc[1], rx, ry, 18), skin);
    for (const s of [-1, 1]) fill(oval(hc[0] + s * rx * 0.99, hc[1] + ry * 0.12, rx * 0.15, ry * 0.2, 8), mul(skin, 0.92));
    // hair, from behind: it covers the back of the head and then does what it was told
    const hk = look0.hair, seed = 'hair' + hk;
    const cap = []; for (let i = 0; i <= 14; i++) { const a = Math.PI * (0.94 + i / 14 * 1.12); cap.push([hc[0] + Math.cos(a) * rx * 1.09, hc[1] + Math.sin(a) * ry * 1.1]); }
    const nape = hk === 0 ? 0.5 : 0.74;
    for (let i = 0; i <= 6; i++) { const t = i / 6; cap.push([hc[0] + rx * (1.02 - t * 2.04), hc[1] + ry * (nape + 0.2 * Math.sin(t * Math.PI) + (noise(i * 1.7, hk, 4) - 0.5) * 0.16)]); }
    if (hk === 2) fill([[hc[0] - rx * 1.12, hc[1] - ry * 0.2], [hc[0] - rx * 1.3, hc[1] + ry * 0.9], [hc[0] - rx * 1.38, hc[1] + ry * 1.75], [hc[0] - rx * 0.7, hc[1] + ry * 2.05], [hc[0] + rx * 0.1, hc[1] + ry * 1.95], [hc[0] + rx * 0.8, hc[1] + ry * 2.1], [hc[0] + rx * 1.36, hc[1] + ry * 1.7], [hc[0] + rx * 1.27, hc[1] + ry * 0.9], [hc[0] + rx * 1.1, hc[1] - ry * 0.2]], hair);
    fill(cap, hair);
    if (hk === 1) fill([[hc[0] - rx * 0.3, hc[1] + ry * 0.7], [hc[0] - rx * 0.36, hc[1] + ry * 1.3], [hc[0] - rx * 0.2, hc[1] + ry * 2.2], [hc[0] + rx * 0.16, hc[1] + ry * 2.75], [hc[0] + rx * 0.36, hc[1] + ry * 2.1], [hc[0] + rx * 0.38, hc[1] + ry * 1.3], [hc[0] + rx * 0.3, hc[1] + ry * 0.7]], hair);
    if (hk === 3) for (let i = 0; i < 11; i++) { const t = i / 10, bx = hc[0] + rx * (0.05 + 0.16 * Math.sin(t * 2.6) + (i % 2 ? 0.1 : -0.1)), by = hc[1] + ry * (0.75 + t * 3.1); fill(blobPts(bx, by, rx * (0.37 - t * 0.14), seed + i, 0.2, 8).map(p => [p[0], by + (p[1] - by) * 1.25]), hair); }
  }

  // The figure as the room shows it: nearly all dark, the fire finding the side that faces it.
  // fire: -1 the fire is to the left, 1 to the right. Painted small and drawn up, so its edge is soft.
  function stand(ctx, c, g, T, look, fire) {
    const q = 2, w = Math.ceil(T * 0.7), h = Math.ceil(T * 1.12), mk = () => { const cv = document.createElement('canvas'); cv.width = Math.ceil(w / q); cv.height = Math.ceil(h / q); const x = cv.getContext('2d'); x.scale(1 / q, 1 / q); return [cv, x]; };
    const [A, a] = mk(), [L, l] = mk();
    body(a, w / 2, h - T * 0.05, T, look);
    l.drawImage(A, 0, 0, w, h);
    // light: strongest low and to the fire's side, gone before the middle of the back
    l.globalCompositeOperation = 'multiply';
    const fx = w / 2 + (fire || -1) * T * 0.36, gr = l.createRadialGradient(fx, h - T * 0.42, T * 0.1, fx, h - T * 0.42, T * 0.62);
    gr.addColorStop(0, '#ffb060'); gr.addColorStop(0.42, '#a8521c'); gr.addColorStop(0.62, '#2a1206'); gr.addColorStop(0.8, '#000');
    l.fillStyle = gr; l.fillRect(0, 0, w, h);
    l.globalCompositeOperation = 'destination-in'; l.drawImage(A, 0, 0, w, h);
    a.globalCompositeOperation = 'source-atop'; a.fillStyle = 'rgba(9,8,8,0.9)'; a.fillRect(0, 0, w, h);
    a.globalCompositeOperation = 'lighter'; a.globalAlpha = 0.9; a.drawImage(L, 0, 0, w, h);
    ctx.save(); ctx.imageSmoothingQuality = 'high';
    // the mist eats a little into the edge of anything that stands against it
    ctx.globalAlpha = 0.34; ctx.drawImage(A, c - w / 2 - 1.5, g - h + T * 0.05, w + 3, h + 1.5);
    ctx.globalAlpha = 1; ctx.drawImage(A, c - w / 2, g - h + T * 0.05, w, h);
    ctx.restore();
  }

  // The doorway the figure stands in, painted point by point so that nothing in it has a drawn edge.
  // box: {cx, top, bottom, half} of the opening in points. fire: side the fire is on.
  function doorway(w, h, dpr, box, fire) {
    const q = 2, cw = Math.ceil(w / q), chh = Math.ceil(h / q), cv = document.createElement('canvas'); cv.width = cw; cv.height = chh;
    const x = cv.getContext('2d'), im = x.createImageData(cw, chh), d = im.data, u = (box.bottom - box.top) / 400;
    const fx = box.cx + (fire || -1) * w * 0.75, fy = box.bottom + 20 * u;
    for (let j = 0; j < chh; j++) for (let i = 0; i < cw; i++) {
      const X = i * q, Y = j * q, o = (j * cw + i) * 4;
      // the opening: jambs of rough stone, a sagging lintel
      const edge = box.half + (fbm(Y / (26 * u), 3, 11, 3) - 0.5) * 16 * u * (X < box.cx ? 1 : 0.5) + (noise(Y / (7 * u), X < box.cx ? 1 : 2, 5) - 0.5) * 4 * u;
      const lint = box.top + (fbm(X / (60 * u), 2, 13, 3) - 0.5) * 9 * u + Math.abs(X - box.cx) * 0.03;
      const sill = box.bottom + (fbm(X / (40 * u), 5, 17, 3) - 0.5) * 5 * u;
      const inX = smooth(2.2 * u, -2.2 * u, Math.abs(X - box.cx) - edge), open = inX * smooth(-2 * u, 2 * u, Y - lint) * smooth(2 * u, -2 * u, Y - sill);
      // outside: mist, a roof and a wall lost in it, the lane going off
      const t = clamp((Y - box.top) / (box.bottom - box.top), 0, 1), n = fbm(X / (90 * u), Y / (50 * u), 23, 4);
      let v = 0.8 - 0.2 * t + (n - 0.5) * 0.09;
      v -= 0.13 * smooth(0.5, 0.56, t + (fbm(X / (70 * u), 1, 29, 3) - 0.5) * 0.12) * smooth(0.84, 0.7, t);          // a far roof
      v -= 0.1 * smooth(0.68, 0.74, t + (fbm(X / (44 * u), 4, 31, 3) - 0.5) * 0.06);                                    // a wall, nearer
      v -= 0.12 * smooth(0.86, 1, t);
      const out = [v * 232, v * 238, v * 232];
      // inside: wall and floor, dark, the fire reaching them from one side and the door from the front
      const floor = Y > sill + 3 * u, wm = 1 / (1 + Math.pow(Math.hypot(X - fx, (Y - fy) * 1.5) / (250 * u), 2.2));
      const tex = 0.5 + 1.0 * fbm(X / (floor ? 70 : 46) / u, Y / (floor ? 13 : 30) / u, floor ? 41 : 43, 5) * (0.88 + 0.24 * noise(X / (9 * u), Y / (7 * u), 47));
      let wr = 5 + 150 * wm * tex, wg = 4 + 82 * wm * tex, wb = 4 + 36 * wm * tex;
      if (floor) {    // the door's light lies on the earth floor and widens towards us
        const dy = (Y - sill) / (h - sill + 1), spread = box.half * (0.9 + dy * 2.6), lay = smooth(spread * 1.25, spread * 0.3, Math.abs(X - box.cx + dy * 34 * u)) * (0.62 - 0.4 * dy) * tex;
        wr += 80 * lay; wg += 88 * lay; wb += 86 * lay;
      } else { const rim = Math.exp(-Math.pow((Math.abs(X - box.cx) - edge) / (9 * u), 2)) * smooth(lint - 6 * u, lint + 20 * u, Y) * 0.5 * tex; wr += 70 * rim; wg += 78 * rim; wb += 76 * rim; }   // the jamb catches it
      d[o] = out[0] * open + wr * (1 - open); d[o + 1] = out[1] * open + wg * (1 - open); d[o + 2] = out[2] * open + wb * (1 - open); d[o + 3] = 255;
    }
    x.putImageData(im, 0, 0);
    const big = document.createElement('canvas'); big.width = Math.round(w * dpr); big.height = Math.round(h * dpr);
    const b = big.getContext('2d'); b.imageSmoothingQuality = 'high'; b.drawImage(cv, 0, 0, big.width, big.height);
    return big;
  }

  // A small picture of one choice, pale on the dark: `part` is 'hair' (head and shoulders) or 'clothes' (the whole figure).
  function thumb(part, look, size, dpr) {
    const cv = document.createElement('canvas'); cv.width = Math.round(size * dpr); cv.height = Math.round(size * dpr);
    const x = cv.getContext('2d'); x.scale(dpr, dpr);
    const flat = { part, on: '#f1ead8', off: '#6f6a60' };
    if (part === 'hair') body(x, size / 2, size * 2.42, size * 2.56, look, flat);
    else body(x, size / 2, size * 0.97, size * 0.95, look, flat);
    return cv;
  }

  window.Figures = { CHOICES, DEFAULT, resolve, stand, doorway, thumb };
})();
