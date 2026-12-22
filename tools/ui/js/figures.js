// PLACEHOLDER FIGURES. The real figure is a modelled, clothed person as real as the houses.
// These are ink-and-wash studies drawn by this file, so the choosing can be tried and the layout judged.
(function () {
  'use strict';
  const H = window.Hand, { rng, noise, fbm, lerp, pen, wash, blobPts, tracePts } = H;
  const rgb = (c, a) => 'rgba(' + (c[0] | 0) + ',' + (c[1] | 0) + ',' + (c[2] | 0) + ',' + (a == null ? 1 : a) + ')';
  const mul = (c, k) => [c[0] * k, c[1] * k, c[2] * k];

  const CHOICES = {
    who: ['a girl', 'a boy'],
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

  function shape(ctx, pts, fill, alpha) {
    ctx.save(); ctx.globalAlpha = alpha == null ? 0.88 : alpha; ctx.fillStyle = fill;
    tracePts(ctx, pts, true); ctx.fill(); ctx.restore();
  }

  // c: centre x, g: ground y, T: height of the figure in points
  function study(ctx, c, g, T, look0, opt) {
    const look = resolve(look0), girl = look0.who === 0, seed = 'fig' + JSON.stringify(look0);
    const r = rng('figure-pose');
    const INK = '#2a1e15';
    const sh = girl ? 0.098 : 0.112, lean = 0.012;
    const X = (xf) => c + xf * T, Y = (yf) => g - yf * T, pt = (xf, yf) => [X(xf + lean * yf), Y(yf)];
    const skin = look.skinC, cloth = look.clothC, hair = look.hairC, shade = mul(cloth, 0.72);
    const lw = Math.max(0.9, T * 0.0052);
    const line = (pts, o) => pen(ctx, pts, Object.assign({ w: lw, color: INK, seed: seed + pts[0][0], wobble: 0.3, step: 1.5, dry: 0.5 }, o || {}));

    // the doorway behind, lightly: the figure is the subject
    if (!opt || opt.door !== false) {
      const dw = T * 0.27, dt = T * 1.1;
      // the dark of the room behind: uneven washes that stop short of the frame, with no ruled edge anywhere
      for (let k = 0; k < 7; k++) wash(ctx, c + (r() - 0.5) * dw * 0.5, g - dt * (0.14 + k * 0.125), dw * (0.74 + r() * 0.16), '#3d342c', 'door-dark' + k, { alpha: 0.07, sy: 0.6 + r() * 0.5, rough: 0.4 });
      for (const side of [-1, 1]) line([[c + side * dw, g + 2], [c + side * dw * (1.02 + side * 0.01), g - dt * 0.5], [c + side * dw * 0.98, g - dt]], { alpha: 0.4, w: lw * 1.2, color: '#6a5a48', wobble: 0.9 });
      line([[c - dw * 1.15, g - dt * 1.0], [c, g - dt * 1.03], [c + dw * 1.18, g - dt * 0.99]], { alpha: 0.4, w: lw * 2.6, color: '#6a5a48', wobble: 0.9 });
    }
    wash(ctx, c - T * 0.05, g + T * 0.012, T * 0.2, '#3a3028', 'gshadow', { alpha: 0.2, sy: 0.14, rough: 0.3 });

    const cloak = look0.clothes === 3;
    if (cloak) {   // the cloak hangs behind and round the shoulders
      shape(ctx, [pt(-sh - 0.02, 0.85), pt(-sh - 0.055, 0.62), pt(-0.165, 0.36), pt(-0.12, 0.29), pt(0, 0.3), pt(0.13, 0.285), pt(0.17, 0.37), pt(sh + 0.05, 0.62), pt(sh + 0.02, 0.85), pt(0, 0.875)], rgb(mul(cloth, 0.62)), 0.92);
    }
    // legs
    const hem = [0.335, 0.15, 0.47, 0.335][look0.clothes];
    const legCol = look0.clothes === 2 ? rgb(mul(cloth, 0.55)) : rgb(skin);
    for (const side of [-1, 1]) {
      const hipx = side * 0.047, kx = side * 0.052 + (side < 0 ? 0.006 : 0), ax = side * 0.045 + (side > 0 ? 0.012 : 0);
      const leg = [pt(hipx - 0.038, 0.5), pt(kx - 0.03, 0.275), pt(kx - 0.03, 0.2), pt(ax - 0.019, 0.045), pt(ax + 0.019, 0.045), pt(kx + 0.03, 0.2), pt(kx + 0.03, 0.275), pt(hipx + 0.038, 0.5)];
      if (look0.clothes === 2) {
        shape(ctx, [pt(ax - 0.016, 0.2), pt(ax - 0.015, 0.045), pt(ax + 0.015, 0.045), pt(ax + 0.017, 0.2)], rgb(skin), 0.9);
        shape(ctx, [pt(hipx - 0.042, 0.5), pt(kx - 0.036, 0.3), pt(kx - 0.032, 0.2), pt(kx + 0.032, 0.2), pt(kx + 0.036, 0.3), pt(hipx + 0.042, 0.5)], legCol, 0.92);
        line([pt(kx - 0.034, 0.2), pt(kx + 0.034, 0.2)]);
      } else shape(ctx, leg, legCol, 0.9);
      if (look0.clothes !== 2) line([pt(kx - 0.028, Math.min(hem, 0.3)), pt(ax - 0.018, 0.05)], { alpha: 0.75 });
      if (look0.clothes !== 2 && side > 0) line([pt(kx + 0.028, Math.min(hem, 0.3)), pt(ax + 0.018, 0.05)], { alpha: 0.45 });
      // a soft shoe, turned out a little
      const foot = [pt(ax - 0.02, 0.05), pt(ax - 0.022 + side * 0.012, 0.012), pt(ax + side * 0.045, 0.0), pt(ax + side * 0.05, 0.018), pt(ax + 0.02, 0.05)];
      shape(ctx, foot, '#5a4636', 0.9);
      line([foot[1], foot[2], foot[3]], { alpha: 0.8 });
    }
    // what is worn
    let body;
    if (look0.clothes === 1) body = [pt(-sh, 0.84), pt(-sh + 0.006, 0.73), pt(-0.1, 0.56), pt(-0.132, 0.3), pt(-0.152, hem), pt(0, hem - 0.012), pt(0.158, hem + 0.006), pt(0.134, 0.3), pt(0.1, 0.56), pt(sh - 0.006, 0.73), pt(sh, 0.84), pt(0.03, 0.862), pt(-0.03, 0.862)];
    else if (look0.clothes === 2) body = [pt(-sh, 0.84), pt(-sh + 0.008, 0.73), pt(-0.086, 0.6), pt(-0.098, hem), pt(0, hem - 0.01), pt(0.1, hem + 0.004), pt(0.086, 0.6), pt(sh - 0.008, 0.73), pt(sh, 0.84), pt(0.03, 0.862), pt(-0.03, 0.862)];
    else body = [pt(-sh, 0.84), pt(-sh + 0.008, 0.73), pt(-0.078, 0.6), pt(-0.1, 0.48), pt(-0.122, hem), pt(0, hem - 0.014), pt(0.126, hem + 0.006), pt(0.1, 0.48), pt(0.078, 0.6), pt(sh - 0.008, 0.73), pt(sh, 0.84), pt(0.03, 0.862), pt(-0.03, 0.862)];
    const bodyCol = cloak ? rgb(mul(cloth, 1.12)) : rgb(cloth);
    shape(ctx, body, cloak ? rgb([188, 176, 150]) : bodyCol, 0.93);
    // shadow side, and the folds a belt makes
    ctx.save(); tracePts(ctx, body, true); ctx.clip();
    wash(ctx, X(-sh * 0.75), Y(0.56), T * 0.085, cloak ? '#6f6656' : rgb(mul(cloth, 0.55)), seed + 'shd', { alpha: 0.42, sy: 3.6, rough: 0.3 });
    for (let k = 0; k < 6; k++) { const x = -0.09 + k * 0.036 + r() * 0.012; line([pt(x * 0.75, look0.clothes === 0 || cloak ? 0.59 : 0.74), pt(x * 1.1 + (r() - 0.5) * 0.01, hem + 0.03 + r() * 0.07)], { alpha: 0.36, w: lw * 0.8 }); }
    ctx.restore();
    if (look0.clothes === 0 || cloak) { line([pt(-0.082, 0.603), pt(0, 0.592), pt(0.082, 0.605)], { w: lw * 2.6, color: '#4a3524' }); line([pt(0.02, 0.595), pt(0.03, 0.52)], { w: lw * 1.8, color: '#4a3524' }); }
    // arms
    for (const side of [-1, 1]) {
      const sx = side * sh, ex = side * (sh + 0.026), wx = side * (sh + 0.02 - (side > 0 ? 0.012 : 0));
      const sleeveEnd = look0.clothes === 0 ? 0.72 : look0.clothes === 1 ? 0.56 : 0.64;
      const arm = [pt(sx - side * 0.012, 0.835), pt(ex - side * 0.03, 0.65), pt(wx - side * 0.022, 0.5), pt(wx + side * 0.008, 0.5), pt(ex + side * 0.012, 0.65), pt(sx + side * 0.02, 0.825)];
      if (!cloak) {
        shape(ctx, arm, rgb(skin), 0.9);
        const t = (0.835 - sleeveEnd) / 0.335;
        const sl = [arm[0], [lerp(arm[0][0], arm[2][0], t) - side * T * 0.006, Y(sleeveEnd)], [lerp(arm[5][0], arm[3][0], t) + side * T * 0.008, Y(sleeveEnd - 0.004)], arm[5]];
        shape(ctx, sl, bodyCol, 0.95);
        line([sl[1], sl[2]]);
        line([arm[5], arm[4], arm[3]], { alpha: 0.85 });
      } else {
        shape(ctx, [pt(sx - side * 0.05, 0.85), pt(ex - side * 0.075, 0.6), pt(side * 0.16, 0.37), pt(side * 0.175, 0.36), pt(ex + side * 0.03, 0.64), pt(sx + side * 0.024, 0.845)], rgb(mul(cloth, side < 0 ? 0.7 : 0.9)), 0.95);
        line([pt(sx + side * 0.024, 0.845), pt(ex + side * 0.03, 0.64), pt(side * 0.172, 0.365)], { alpha: 0.85 });
        line([pt(side * 0.035, 0.85), pt(side * (sh - 0.035), 0.62), pt(side * 0.118, 0.34)], { alpha: 0.6 });
      }
      // hands
      const hd = pt(wx - side * 0.006, 0.475);
      if (!cloak) { shape(ctx, blobPts(hd[0], hd[1], T * 0.019, seed + 'hand' + side, 0.2, 10).map(p => [p[0], hd[1] + (p[1] - hd[1]) * 1.4]), rgb(mul(skin, 0.96)), 0.92); }
    }
    // outline, broken as a quick drawing is
    const half = Math.ceil(body.length / 2);
    line(body.slice(0, half - 1), { alpha: 0.9 }); line(body.slice(half, body.length - 2), { alpha: 0.9 });
    line([body[half - 2], body[half - 1], body[half]], { alpha: 0.7 });
    // neck, head
    shape(ctx, [pt(-0.022, 0.875), pt(-0.026, 0.845), pt(0.026, 0.845), pt(0.022, 0.875)], rgb(mul(skin, 0.86)), 0.95);
    if (cloak) { shape(ctx, [pt(-0.07, 0.865), pt(-0.05, 0.9), pt(0.05, 0.9), pt(0.07, 0.865), pt(0, 0.83)], rgb(mul(cloth, 0.8)), 0.95); line([pt(-0.07, 0.865), pt(0, 0.832), pt(0.07, 0.865)], { alpha: 0.8 }); }
    const hc = pt(0.004, 0.927), hrx = T * (girl ? 0.05 : 0.049), hry = T * 0.064;
    const head = []; for (let k = 0; k < 20; k++) { const a = k / 20 * Math.PI * 2; head.push([hc[0] + Math.cos(a) * hrx * (1 - 0.1 * Math.max(0, Math.sin(a))), hc[1] + Math.sin(a) * hry]); }
    shape(ctx, head, rgb(skin), 0.96);
    ctx.save(); tracePts(ctx, head, true); ctx.clip(); wash(ctx, hc[0] - hrx * 0.8, hc[1] + hry * 0.2, hrx * 0.8, rgb(mul(skin, 0.6)), seed + 'hs', { alpha: 0.35, sy: 1.6 }); ctx.restore();
    line(head.slice(1, 10), { alpha: 0.8 });
    // hair: the same head of hair is shown from above out of doors
    const hairCol = rgb(hair), hk = look0.hair;
    const cap = []; for (let k = 0; k <= 12; k++) { const a = Math.PI * (1.06 + k / 12 * 0.9) + 0.02; cap.push([hc[0] + Math.cos(a) * hrx * 1.1, hc[1] + Math.sin(a) * hry * 1.1]); }
    cap.push([hc[0] + hrx * 0.86, hc[1] - hry * 0.12], [hc[0] + hrx * 0.3, hc[1] - hry * 0.5], [hc[0] - hrx * 0.5, hc[1] - hry * 0.42], [hc[0] - hrx * 0.9, hc[1] + hry * 0.02]);
    if (hk === 2) {
      shape(ctx, [[hc[0] - hrx * 1.1, hc[1] - hry * 0.3], [hc[0] - hrx * 1.34, hc[1] + hry * 0.8], [hc[0] - hrx * 1.25, hc[1] + hry * 1.6], [hc[0] - hrx * 0.5, hc[1] + hry * 1.42], [hc[0] - hrx * 0.84, hc[1] + hry * 0.3]], hairCol, 0.94);
      shape(ctx, [[hc[0] + hrx * 1.08, hc[1] - hry * 0.3], [hc[0] + hrx * 1.3, hc[1] + hry * 0.8], [hc[0] + hrx * 1.2, hc[1] + hry * 1.52], [hc[0] + hrx * 0.52, hc[1] + hry * 1.4], [hc[0] + hrx * 0.86, hc[1] + hry * 0.3]], hairCol, 0.94);
    }
    if (hk === 1) shape(ctx, blobPts(hc[0] + hrx * 0.95, hc[1] + hry * 1.02, hrx * 0.5, seed + 'tail', 0.25, 10).map(p => [p[0], hc[1] + hry * 1.02 + (p[1] - hc[1] - hry * 1.02) * 1.9]), hairCol, 0.94);
    shape(ctx, cap, hairCol, 0.96);
    if (hk === 3) for (let k = 0; k < 9; k++) { const t = k / 8, bx = hc[0] - hrx * (0.95 + 0.35 * Math.sin(t * 2.2)) + t * T * 0.018, by = hc[1] + hry * (0.25 + t * 2.75); shape(ctx, blobPts(bx, by, hrx * (0.3 - t * 0.09), seed + 'br' + k, 0.25, 8), hairCol, 0.96); if (k) line([[bx - hrx * 0.2, by - hry * 0.1], [bx + hrx * 0.2, by - hry * 0.22]], { alpha: 0.5, w: lw * 0.7 }); }
    for (let k = 0; k < 7; k++) { const a = Math.PI * (1.12 + k / 6 * 0.76); line([[hc[0] + Math.cos(a) * hrx * 1.06, hc[1] + Math.sin(a) * hry * 1.06], [hc[0] + Math.cos(a) * hrx * 0.5 + (r() - 0.5) * 3, hc[1] + Math.sin(a) * hry * 0.5 - hry * 0.1]], { alpha: 0.14, w: lw * 0.7 }); }
  }

  window.Figures = { CHOICES, DEFAULT, resolve, study };
})();
