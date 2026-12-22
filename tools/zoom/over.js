// What lies over the picture: the ember at your door, the street names, and three quiet buttons. docs/ZOOM.md
window.OVER = o => {
  'use strict';
  const { gl, program, canvas, meta, street, zoom, high } = o, N = window.TEKTON_NAMES, me = { names: false, mark: null }, ease = (a, b, x) => { const t = Math.max(0, Math.min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); }, light = () => window.TEKTON_LIGHT || {};

  // ---------- the ember: one thread of light standing over the door ----------
  const P = program(`#version 300 es
precision highp float; uniform vec2 uAtPx, uPxs; uniform float uCss; out vec2 q;
void main() { vec2 c = vec2(gl_VertexID & 1, gl_VertexID >> 1); q = mix(vec2(-15., -13.), vec2(15., 40.), c); gl_Position = vec4(uAtPx + q * uCss / uPxs * 2., 0., 1.); }`, `#version 300 es
precision highp float; in vec2 q; out vec4 o; uniform float uOn, uTime, uDark;
void main() { float h = clamp(q.y / 34., 0., 1.), sway = (sin(q.y * .13 - uTime * .55) * .9 + sin(q.y * .071 + uTime * .31) * 1.3) * h * h, d = abs(q.x - sway), r = length(q * vec2(1., .92));
  float thread = exp(-d * d / mix(.75, .22, h)) * step(0., q.y) * pow(1. - h, 1.25), veil = exp(-d * d / 9.) * step(0., q.y) * pow(1. - h, 2.) * .34, core = exp(-r * r / 3.1), halo = exp(-r * r / 34.);
  float under = (exp(-r * r / 44.) * .50 + exp(-d * d / 7.) * step(0., q.y) * pow(1. - h, 1.6) * .34) * (1. - uDark);      // by day a breath of shade behind it, or it would be lost on pale ground
  vec3 c = vec3(1., .93, .74) * (core * 1.05 + thread * .95) + vec3(1., .52, .17) * (halo * mix(.50, .42, uDark) + veil); float a = clamp(max(under, core + thread * .85 + halo * .42), 0., 1.); o = vec4(min(c, vec3(a)), a) * uOn; }`), none = gl.createVertexArray();
  const at = street ? street.NEAR.door : [meta.follow.stand[0], meta.follow.stand[1]], up = high(...at) + 6.5;
  me.ember = (v, time, w, h) => { const on = ease(Math.log(34), Math.log(110), Math.log(v.across)) * (1 - v.afoot), s = zoom().project(v, zoom().place(v, [...at], up)); me.mark = s[2] > 0 && on > .2 ? s : null; if (on <= 0 || s[2] <= 0) return;
    gl.useProgram(P.p); gl.uniform2f(P.u.uAtPx, s[0], s[1]); gl.uniform2f(P.u.uPxs, w, h); gl.uniform1f(P.u.uCss, h / canvas.clientHeight); gl.uniform1f(P.u.uOn, on); gl.uniform1f(P.u.uTime, time); gl.uniform1f(P.u.uDark, light().night || 0);
    gl.disable(gl.DEPTH_TEST); gl.enable(gl.BLEND); gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA); gl.bindVertexArray(none); gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4); gl.disable(gl.BLEND); gl.enable(gl.DEPTH_TEST); return 2; };

  // ---------- street names, lettered along their streets with the chart's reed ----------
  const sheet = document.getElementById('n'), ctx = sheet.getContext('2d'), rnd = (s => () => (s = (s * 16807) % 2147483647) / 2147483647)(4211), VARY = 3, glyphs = {}, shown = new Map();
  if (N) for (const [ch, g] of Object.entries(N.glyphs)) glyphs[ch] = { w: g.w, ink: Array.from({ length: VARY }, () => { const p = new Path2D(), wob = () => (rnd() - .5) * .20;
    for (let s of g.s) { s = s.map(([x, y]) => [x + wob(), y + wob()]); if (s.length === 2) s = [s[0], [(s[0][0] + s[1][0]) / 2 + wob() * .8, (s[0][1] + s[1][1]) / 2 + wob() * .8], s[1]];
      const line = []; for (let i = 0; i + 1 < s.length; i++) { const a = s[Math.max(0, i - 1)], b = s[i], c = s[i + 1], d = s[Math.min(s.length - 1, i + 2)]; for (let k = 0; k < 4; k++) { const t = k / 4, f = q => .5 * (2 * b[q] + (c[q] - a[q]) * t + (2 * a[q] - 5 * b[q] + 4 * c[q] - d[q]) * t * t + (3 * b[q] - a[q] - 3 * c[q] + d[q]) * t * t * t); line.push([f(0), f(1)]); } } line.push(s[s.length - 1]);
      const nib = [.30, -.20]; for (let i = 0; i + 1 < line.length; i++) { const [a, b] = [line[i], line[i + 1]], turn = (b[0] - a[0]) * nib[1] - (b[1] - a[1]) * nib[0] > 0 ? 1 : -1, n = [nib[0] * turn, nib[1] * turn]; p.moveTo(a[0] - n[0], a[1] - n[1]); p.lineTo(b[0] - n[0], b[1] - n[1]); p.lineTo(b[0] + n[0], b[1] + n[1]); p.lineTo(a[0] + n[0], a[1] + n[1]); p.closePath(); } }
    return p; }) };
  const lines = N ? N.streets.map((s, i) => ({ ...s, i, pts: s.line.map(([x, y]) => [x, high(x, y) + 1, y]), wide: [...s.name].reduce((a, c) => a + (c === ' ' ? 3.2 : glyphs[c] ? glyphs[c].w : 0), 0) })) : [];
  // one name set along its street about a share of its length; null where it does not fit
  const lay = (v, s, share, W, H) => {
    const p = s.pts.map(q => { const a = zoom().project(v, q); return a[2] > 0 ? [(a[0] + 1) / 2 * W, (1 - a[1]) / 2 * H, a[2]] : null; }), mid = Math.round(share * (p.length - 1)); if (!p[mid] || p[mid][0] < 0 || p[mid][0] > W || p[mid][1] < 0 || p[mid][1] > H) return null;
    const size = 1.62 * Math.max(.74, Math.min(1.12, Math.pow(v.distance / p[mid][2], .45))), long = s.wide * size, run = [0]; for (let i = 1; i < p.length; i++) { if (!p[i] || !p[i - 1]) return null; run.push(run[i - 1] + Math.hypot(p[i][0] - p[i - 1][0], p[i][1] - p[i - 1][1])); }
    let from = run[mid] - long / 2; if (from < 4 || from + long > run[run.length - 1] - 4) return null; const old = shown.get(s.i), a0 = p[Math.max(0, mid - 3)], a1 = p[Math.min(p.length - 1, mid + 3)], dx = (a1[0] - a0[0]) / (Math.hypot(a1[0] - a0[0], a1[1] - a0[1]) || 1), back = old && Math.abs(dx) < .16 ? old.back : dx < 0;
    const spot = r => { let k = 0; while (k + 2 < run.length && run[k + 1] < r) k++; const t = (r - run[k]) / (run[k + 1] - run[k] || 1); return [p[k][0] + (p[k + 1][0] - p[k][0]) * t, p[k][1] + (p[k + 1][1] - p[k][1]) * t]; };
    const out = []; let x = 0; for (const [i, c] of [...s.name].entries()) { const g = glyphs[c], w = c === ' ' ? 3.2 : g ? g.w : 0; if (g) { const m = (x + w / 2) * size, r = back ? from + long - m : from + m, a = spot(r - 5), b = spot(r + 5), q = spot(r); let th = Math.atan2(b[1] - a[1], b[0] - a[0]); if (back) th += Math.PI; if (q[0] < 8 || q[0] > W - 8 || q[1] < 8 || q[1] > H - 8) return null; out.push([g, (i * 7 + s.i) % VARY, q[0], q[1], th, w]); } x += w; }
    return { out, size, back }; };
  let last = '', drawn = false; const FEW = () => Math.min(12, 4 + Math.round(canvas.clientWidth * canvas.clientHeight / 90000)), SHARES = [.5, .32, .68, .2, .8];
  me.write = (v, dt) => {
    const near = ease(Math.log(130), Math.log(230), Math.log(v.across)), all = N && me.names ? near * (1 - ease(Math.log(2600), Math.log(4600), Math.log(v.across))) : 0;
    if (all <= 0 && !shown.size) { if (drawn) { ctx.clearRect(0, 0, sheet.width, sheet.height); sheet.style.display = 'none'; drawn = false; } return; }
    const W = canvas.clientWidth, H = canvas.clientHeight, r = Math.min(2, window.devicePixelRatio || 1), taken = [], put = []; if (sheet.width !== Math.round(W * r) || sheet.height !== Math.round(H * r)) { sheet.width = Math.round(W * r); sheet.height = Math.round(H * r); }
    const key = [...v.eye, v.heading, v.tilt, v.fov, W, H].map(a => a.toFixed(3)).join() + all.toFixed(3); let moving = key !== last; for (const s of shown.values()) if (s.on !== s.to) moving = true; if (!moving && drawn && dt < 1) return; last = key; if (!drawn) { sheet.style.display = 'block'; drawn = true; }
    // names already up keep their place first; then the longest streets take what room is left
    const order = [...lines].sort((a, b) => (shown.has(b.i) ? 1 : 0) - (shown.has(a.i) ? 1 : 0) || a.i - b.i); let n = 0;
    for (const s of order) { const old = shown.get(s.i); let l = null, share = 0; if (all > 0 && n < FEW()) for (const sh of old ? [old.share, ...SHARES] : SHARES) { const q = lay(v, s, sh, W, H); if (!q) continue; if (q.out.some(a => taken.some(b => Math.abs(a[2] - b[0]) < 22 && Math.abs(a[3] - b[1]) < 22))) continue; if (old && sh !== old.share && old.on > 0) break; l = q; share = sh; break; }
      if (l) { n++; for (const a of l.out) taken.push([a[2], a[3]]); } if (!l && !old) continue; const e = old || { on: 0, share }; if (l) { e.share = share; e.l = l; e.back = l.back; } e.to = l ? 1 : 0; e.on = e.to > e.on ? Math.min(1, e.on + dt * 2.2) : Math.max(0, e.on - dt * 4); if (e.on <= 0 && !l) shown.delete(s.i); else { shown.set(s.i, e); if (!l) e.l = null; put.push(e); } }
    ctx.setTransform(1, 0, 0, 1, 0, 0); ctx.clearRect(0, 0, sheet.width, sheet.height); const night = light().night || 0; ctx.lineJoin = 'round';
    for (const pass of [0, 1]) for (const e of put) { if (!e.l) continue; const k = e.on * (all || 1); for (const [g, i, x, y, th, w] of e.l.out) { const c = Math.cos(th) * e.l.size * r, s = Math.sin(th) * e.l.size * r, lean = -.16; ctx.setTransform(c, s, c * lean - s, s * lean + c, x * r, y * r); ctx.translate(-w / 2 + .6 + .5, -4.2);
      if (pass) { ctx.globalAlpha = k * .96; ctx.fillStyle = night > .5 ? '#f0dcb4' : '#fbf1d8'; ctx.fill(g.ink[i]); } else { ctx.globalAlpha = k * .46; ctx.strokeStyle = '#2a1d10'; ctx.lineWidth = 1.25; ctx.stroke(g.ink[i]); } } } ctx.globalAlpha = 1; };

  // ---------- the buttons and the help page ----------
  const names = document.getElementById('names'), help = document.getElementById('help'), page = document.getElementById('page');
  me.setNames = on => { me.names = on && !!N; names.setAttribute('aria-pressed', me.names); last = ''; }; if (!N) names.style.display = 'none'; names.onclick = () => me.setNames(!me.names);
  const open = on => { page.classList.toggle('on', on); page.inert = !on; help.setAttribute('aria-expanded', on); if (on) page.focus(); else help.focus(); }; help.onclick = () => open(!page.classList.contains('on')); page.onclick = e => { if (!e.target.closest('a')) open(false); }; addEventListener('keydown', e => { if (e.key === 'Escape' && page.classList.contains('on')) open(false); if (e.key.toLowerCase() === 'n' && !e.metaKey && !e.ctrlKey) me.setNames(!me.names); });
  const wand = document.getElementById('staff'); let pressed = 0, put = false; const away = () => { put = true; TEKTON_ZOOM.staff.raise(false); }; wand.onpointerdown = () => { put = false; pressed = setTimeout(away, 650); }; for (const n of ['pointerup', 'pointerleave', 'pointercancel']) wand.addEventListener(n, () => clearTimeout(pressed)); wand.onclick = () => { if (!put) TEKTON_ZOOM.staff.press(); put = false; };
  addEventListener('keydown', e => { if (e.repeat || e.metaKey || e.ctrlKey || !TEKTON_ZOOM.staff || !TEKTON_ZOOM.hands.afoot) return; const k = e.key.toLowerCase(); if (k === 'f') TEKTON_ZOOM.staff.press(); if (k === 'g') away(); });
  me.quiet = (v, staff) => { wand.classList.toggle('away', !(staff && v.afoot > .9)); if (staff) wand.setAttribute('aria-pressed', staff.want > 0); names.classList.toggle('away', v.across < 120 || v.afoot > 0 || v.across > 5000); };
  return me;
};
