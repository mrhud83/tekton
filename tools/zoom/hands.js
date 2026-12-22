// Hands on the view, as on a phone's map: drag, glide, pinch, twist, tip, double-tap, press to fly down. docs/ZOOM.md
window.HANDS = o => {
  'use strict';
  const { canvas, G, sample, meta, street, view: at, zoom, open } = o, me = { z: 0, want: 0, pan: [0, 0], free: { pan: [0, 0], turn: 0, lean: 0, rise: 0 } };
  const clamp = (a, b, x) => Math.max(a, Math.min(b, x)), still = () => ({ pan: [0, 0], turn: 0, lean: 0, rise: 0 }), NEARBY = 55, SETTLE = 0.05, TAP = 10, near = street ? street.NEAR : null;
  let flight = null, back = null, grip = null, glide = null, spin = [0, 0], down = false, held = null, waiting = 0, lastTap = null, two = null, solo = null;
  const fingers = new Map(), keys = new Set(), look = () => zoom().look, afoot = () => street && street.ready && me.z < Zoom.Street * 0.8;
  const high = (x, y) => { for (const L of [2, 1, 0]) { const g = G[L]; if (Math.abs(x - g.x) < g.half * .98 && Math.abs(y - g.y) < g.half * .98 || !L) return Math.max(0, sample(g, x, y)); } };
  me.high = high; me.indoors = (x, y) => indoors(x, y); const v = () => at(me.z, me.pan, me.free), size = () => [canvas.clientWidth, canvas.clientHeight];
  const toScreen = (x, y) => { const [w, h] = size(); return [x / w * 2 - 1, 1 - y / h * 2]; };
  // rows at or over the horizon hold the ground a little under it, or a drag there would fling the island away
  const row = (w, sy) => Math.min(sy, Math.tan((w.tilt - 5) / 57.2958) / Math.tan(w.fov / 114.5916));

  // ---------- what lies under a finger ----------
  const homes = meta.buildings.map(([, r]) => ({ r, b: [Math.min(...r.map(q => q[0])), Math.min(...r.map(q => q[1])), Math.max(...r.map(q => q[0])), Math.max(...r.map(q => q[1]))] }));
  const indoors = (x, y) => homes.some(({ r, b }) => { if (x < b[0] || y < b[1] || x > b[2] || y > b[3]) return false; let c = false; for (let i = 0, j = r.length - 1; i < r.length; j = i++) if ((r[i][1] > y) !== (r[j][1] > y) && x < (r[j][0] - r[i][0]) * (y - r[i][1]) / (r[j][1] - r[i][1]) + r[i][0]) c = !c; return c; });
  const pick = (sx, sy, roofs) => {
    const w = v(), z = zoom(); if (w.flat > 0) return [...Zoom.prototype.under.call(z, w, sx, row(w, sy), 0), 0]; sy = roofs ? sy : row(w, sy);
    const t = Math.tan(w.fov / 114.5916), d = [0, 1, 2].map(i => w.forward[i] + w.right[i] * sx * t * w.aspect + w.up[i] * sy * t), p = k => w.eye.map((e, i) => e + d[i] * k), over = k => { const q = p(k); return q[1] - high(q[0], q[2]); };
    let k = 0, step = w.distance * .02; const far = w.distance * 9 + 200; while (k < far && over(k) > 0) { k += step; step = Math.max(step, Math.min(k * .03, over(k) * .4)); } if (k >= far) return roofs ? null : [...z.under(w, sx, sy, 0), 0];
    let a = Math.max(0, k - step), b = k; for (let i = 0; i < 24; i++) { const m = (a + b) / 2; if (over(m) > 0) a = m; else b = m; }
    if (roofs) for (let c = Math.max(0, b - 60); c < b; c += .7) { const q = p(c); if (over(c) < 5 && indoors(q[0], q[2])) return [q[0], q[2], high(q[0], q[2])]; }
    const q = p(b); return [q[0], q[2], q[1]]; };
  const hold = (x, y) => { const s = toScreen(x, y); return { s, p: pick(...s) }; };
  // slide the ground until what was held lies under the finger again
  const keep = g => { for (let i = 0; i < 4; i++) { const w = v(), u = zoom().under(w, g.s[0], row(w, g.s[1]), g.p[2]), by = [g.p[0] - u[0], g.p[1] - u[1]]; if (Math.hypot(...by) < w.across * 1e-5) break; const s = zoom().slide(me.z, me.pan, me.free, by); me.pan = s.pan; me.free = s.free; } };
  const turned = (turn, lean) => { me.free.turn += turn; const own = at(me.z, me.pan, still(), true).tilt; me.free.lean = clamp(Math.min(0, Zoom.Lowest - own), Math.max(0, Zoom.Highest - own), me.free.lean + lean); };

  /// The place under a point of the picture: east, north, height.
  me.under = (x, y) => hold(x, y).p;

  // ---------- flying ----------
  const focus = () => { const l = look(); return [l[0] + me.free.pan[0], l[2] + me.free.pan[1]]; }, riseAt = (x, y) => high(x, y) - high(look()[0], look()[2]);
  const least = me.least = () => street && street.ready && Math.hypot(focus()[0] - near.door[0], focus()[1] - near.door[1]) < NEARBY ? Zoom.Street : Math.max(0, zoom().zFor(38));
  const stop = () => { if (flight || back) me.want = me.z; flight = back = glide = null; spin = [0, 0]; clearTimeout(waiting); };
  const fly = me.fly = (z, free) => { stop(); grip = null; const a = { ...me.free, pan: [...me.free.pan] }; flight = { z0: me.z, a, z1: z, b: free, t: 0, pan: [...me.pan], T: zoom().seconds(me.z, a, z, free) }; };
  const stood = () => { const w = street.walker, l = look(); return { pan: [w.at[0] - l[0], w.at[1] - l[2]], turn: w.heading - zoom().heading0, lean: 0, rise: street.ground(...w.at) - street.ground(l[0], l[2]) }; };
  /// Come down and stand in the open nearest a place; without one, where the way down was laid out by the door.
  me.comeDown = p => { if (!street || !street.ready) return false; if (p) street.put(street.spot(p[0], p[1], v().heading)); else street.put(near.stand); down = true; fly(Zoom.Street, stood()); return true; };
  me.home = () => { if (me.z > .86) { stop(); me.free = open().free; back = { z: me.z, pan: [...me.pan], t: 0 }; } else { const h = open(); fly(h.z, h.free); } };
  const tap = (x, y) => { const w = v(); if (afoot()) return; if (w.drawn > .3) { const p = pick(...toScreen(x, y)); if (high(p[0], p[1]) > 1) { const h = open(); fly(h.z, h.free); } return; }
    const m = o.mark(), [W, H] = size(); if (m && Math.hypot((m[0] + 1) / 2 * W - x, (1 - m[1]) / 2 * H - y) < 26) { me.comeDown(); return; }
    const p = pick(...toScreen(x, y), true); if (p && p[2] > .3) me.comeDown(p); };

  const zoomBy = me.zoomBy = (r, x, y) => { if (flight || back) stop(); glide = null; me.want = zoom().pinch(me.want, r, Math.min(me.z, least())); if (afoot()) { grip = null; return; } const [W, H] = size(); grip = hold(x === undefined ? W / 2 : x, y === undefined ? H / 2 : y); };

  // ---------- events ----------
  const spots = () => [...fingers.values()], mid = () => { const [a, b] = spots(); return [(a.x + b.x) / 2, (a.y + b.y) / 2]; };
  const pair = () => { const [a, b] = spots(); two = { gap: Math.hypot(a.x - b.x, a.y - b.y), way: Math.atan2(b.y - a.y, b.x - a.x), y: [a.y, b.y], how: null, twist: 0, turning: false, t: performance.now(), far: 0, at: mid(), gap0: Math.hypot(a.x - b.x, a.y - b.y) }; if (!afoot()) grip = hold(...mid()); };
  canvas.addEventListener('pointerdown', e => {
    canvas.setPointerCapture(e.pointerId); stop(); me.want = me.z; const now = performance.now(); fingers.set(e.pointerId, { x: e.clientX, y: e.clientY }); held = null;
    if (fingers.size === 1) { two = null; solo = { x: e.clientX, y: e.clientY, t: now, far: 0, v: [0, 0], last: now, tip: e.button === 2 || e.button === 0 && e.ctrlKey, again: !!lastTap && now - lastTap.t < 320 && Math.hypot(lastTap.x - e.clientX, lastTap.y - e.clientY) < 40 && !afoot() }; lastTap = null; if (afoot()) held = { t: now, far: 0, go: false }; else grip = hold(e.clientX, e.clientY); }
    else if (fingers.size === 2) { solo = null; pair(); } });
  canvas.addEventListener('pointermove', e => {
    const f = fingers.get(e.pointerId); if (!f) return; const dx = e.clientX - f.x, dy = e.clientY - f.y, now = performance.now(); f.x = e.clientX; f.y = e.clientY;
    if (fingers.size === 1 && solo) { solo.far = Math.max(solo.far, Math.hypot(e.clientX - solo.x, e.clientY - solo.y)); const dt = Math.max(1, now - solo.last) / 1000; solo.last = now;
      if (afoot()) { const k = o.lens() / canvas.clientHeight * 1.15; street.walker.heading -= dx * k; street.walker.tilt = clamp(-65, 60, street.walker.tilt - dy * k); spin = [-dx * k, -dy * k]; if (held) held.far = solo.far; return; }
      if (solo.tip) { turned(dx * .32, dy * .24); grip = null; return; }
      if (solo.again) { if (solo.far > 6) { me.want = me.z = zoom().pinch(me.z, Math.exp(dy * .008), least()); if (grip) keep(grip); } return; }
      if (solo.far < 4 || !grip) return; const k = 1 - Math.exp(-dt * 28); solo.v = [solo.v[0] + (dx / dt - solo.v[0]) * k, solo.v[1] + (dy / dt - solo.v[1]) * k]; grip.s = toScreen(e.clientX, e.clientY); keep(grip); }
    else if (fingers.size === 2 && two) { const [a, b] = spots(), gap = Math.hypot(a.x - b.x, a.y - b.y), way = Math.atan2(b.y - a.y, b.x - a.x), ya = a.y - two.y[0], yb = b.y - two.y[1], m = mid(); two.far = Math.max(two.far, Math.hypot(m[0] - two.at[0], m[1] - two.at[1]), Math.abs(gap - two.gap0));
      let turn = way - two.way; if (turn > Math.PI) turn -= 2 * Math.PI; if (turn < -Math.PI) turn += 2 * Math.PI; turn *= 57.2958;
      if (!two.how) { two.twist += turn; two.way = way; if (Math.abs(gap - two.gap0) > 12 || Math.abs(two.twist) > 9 || Math.abs(m[0] - two.at[0]) > 16) two.how = 'map'; else if (!afoot() && ya * yb > 0 && Math.min(Math.abs(ya), Math.abs(yb)) > 9) two.how = 'tip'; else return; two.gap = gap; two.y = [a.y, b.y]; if (two.how === 'map' && !afoot()) grip = hold(...m); return; }
      if (two.how === 'tip') { turned(0, (ya + yb) / 2 * .24); two.y = [a.y, b.y]; return; }
      if (gap > 8 && two.gap > 8) me.z = me.want = zoom().pinch(me.z, gap / two.gap, Math.min(me.z, least())); two.gap = gap; two.way = way;
      if (!two.turning) { two.twist += turn; if (Math.abs(two.twist) > 9) two.turning = true; } else if (!afoot()) turned(-turn, 0);
      if (!afoot()) { if (!grip) grip = hold(...m); grip.s = toScreen(...m); keep(grip); } } });
  const up = (e, off) => {
    if (!fingers.has(e.pointerId)) return; const was = fingers.size, now = performance.now(); fingers.delete(e.pointerId); held = null;
    if (was === 2 && two) { if (!off && two.far < TAP && !two.how && now - two.t < 380 && !two.done) zoomBy(.5, ...two.at); const f = spots()[0]; two = null; if (f && !afoot()) { const g = grip; solo = { x: f.x, y: f.y, t: 0, far: 99, v: [0, 0], last: now }; if (me.want === me.z) grip = hold(f.x, f.y); else grip = g; } return; }
    if (was !== 1 || !solo) return; const s = solo; solo = null; if (off) return; if (afoot() || s.tip) return;
    if (s.far < TAP && now - s.t < 380) { if (s.again) { zoomBy(2, e.clientX, e.clientY); return; } lastTap = { x: e.clientX, y: e.clientY, t: now }; const { clientX: x, clientY: y } = e; waiting = setTimeout(() => { lastTap = null; tap(x, y); }, 330); return; }
    if (now - s.last < 70 && Math.hypot(...s.v) > 60 && grip && !s.again) glide = { v: s.v, x: e.clientX, y: e.clientY }; };
  canvas.addEventListener('pointerup', e => up(e, false)); canvas.addEventListener('pointercancel', e => up(e, true));
  canvas.addEventListener('contextmenu', e => e.preventDefault()); addEventListener('blur', () => { keys.clear(); fingers.clear(); held = solo = two = null; });
  canvas.addEventListener('wheel', e => { e.preventDefault(); clearTimeout(waiting); const u = e.deltaMode === 1 ? 24 : 1; zoomBy(Math.exp(-clamp(-240, 240, e.deltaY * u) * (e.ctrlKey ? .012 : .0022)), e.clientX, e.clientY); }, { passive: false });
  const WALK = { w: [0, 1], s: [0, -1], a: [-1, 0], d: [1, 0], ArrowUp: [0, 1], ArrowDown: [0, -1], ArrowLeft: [-1, 0], ArrowRight: [1, 0] }, named = e => e.key.length === 1 ? e.key.toLowerCase() : e.key;
  addEventListener('keydown', e => { if (e.metaKey || e.ctrlKey || e.altKey) return; const k = named(e); if (k === '-' || k === '_') zoomBy(.7); else if (k === '=' || k === '+') zoomBy(1.43); else if (WALK[k]) { if (!e.repeat) { if (flight || back) stop(); if (!afoot()) { grip = null; me.want = me.z; } } keys.add(k); e.preventDefault(); } });
  addEventListener('keyup', e => keys.delete(named(e)));

  // ---------- each frame ----------
  let push = [0, 0];
  me.step = (dt, now) => {
    let arrow = [0, 0]; for (const k of keys) arrow = [arrow[0] + WALK[k][0], arrow[1] + WALK[k][1]];
    if (flight) { const f = flight; f.t = Math.min(1, f.t + dt / f.T); const s = zoom().fly(f.z0, f.a, f.z1, f.b, f.t); me.z = me.want = s.z; me.free = s.free; if (f.t >= 1) { me.z = me.want = f.z1; me.pan = [0, 0]; flight = null; } }
    else if (back) { back.t = Math.min(1, back.t + dt / Zoom.HomewardSeconds); const h = zoom().homeward(back.z, back.pan, back.t); me.z = me.want = h.z; me.pan = h.pan; if (back.t >= 1) back = null; }
    else {
      const gap = me.want - me.z; if (Math.abs(gap) > 1e-5) { me.z += gap * (1 - Math.exp(-dt * (me.want < .05 ? 4.5 : 9))); if (Math.abs(me.want - me.z) < 1e-5) me.z = me.want; if (grip && !fingers.size && me.z > 0) keep(grip); }
      if (!fingers.size && glide) { const g = glide; g.x += g.v[0] * dt; g.y += g.v[1] * dt; g.v = g.v.map(a => a * Math.exp(-dt * 2.9)); const s = toScreen(g.x, g.y); if (!grip || Math.abs(s[0]) > 1.4 || Math.abs(s[1]) > 1.4) { const [W, H] = size(); g.x = W / 2; g.y = H / 2; grip = hold(g.x, g.y); } else { grip.s = s; keep(grip); } if (Math.hypot(...g.v) < 8) glide = null; }
      if (!afoot()) { push = push.map((a, i) => a + (arrow[i] - a) * (1 - Math.exp(-dt * 7))); if (Math.hypot(...push) > .004) { const w = v(), h = w.heading / 57.2958, m = Math.min(w.distance, w.across * 2) * .55 * dt, s = zoom().slide(me.z, me.pan, me.free, [(Math.cos(h) * push[0] + Math.sin(h) * push[1]) * m, (Math.cos(h) * push[1] - Math.sin(h) * push[0]) * m]); me.pan = s.pan; me.free = s.free; } }
      // the view rides over the hills, and tips up sooner than let one stand in its way
      if (me.z > SETTLE * .5) { const f = focus(), k = 1 - Math.exp(-dt * 6), r = riseAt(...f) - me.free.rise; if (Math.abs(r) > .01) { me.free.rise += r * k; if (grip && fingers.size) keep(grip); } }
    }
    if (me.z > .02 && !back) { const w = v(); if (w.flat <= 0) { const short = high(w.eye[0], w.eye[2]) + 2 + w.distance * .05 - w.eye[1]; if (short > 0 && !flight) { me.free.lean += Math.min(30, short / w.distance * 57.3) * (1 - Math.exp(-dt * 10)); if (grip && fingers.size) keep(grip); } } }
    if (!(zoom().sheetward(v().across) > 0)) me.pan = [0, 0];      // a drag on the chart has no part in the sky
    if (street && street.ready) {
      if (me.z > SETTLE && !flight) down = false; else if (!down && me.z <= SETTLE && me.want < SETTLE) { street.put(street.spot(...focus(), v().heading)); down = true; }
      let go = [0, 0]; if (held && !held.go && held.far < 9 && now - held.t > 220) held.go = true;
      if (afoot()) { if (held && held.go) go = [0, 1]; go = [go[0] + arrow[0], go[1] + arrow[1]]; const l = Math.hypot(...go); if (l > 1) go = go.map(a => a / l); if (!fingers.size) { street.walker.heading += spin[0]; street.walker.tilt = clamp(-65, 60, street.walker.tilt + spin[1]); } spin = spin.map(a => a * Math.exp(-dt * 7)); }
      street.step(dt, go); if (me.z < Zoom.Street * .995 && !flight) me.free = stood();      // so the way up starts over wherever one has walked to
    }
  };
  me.set = (z, free) => { stop(); grip = null; me.z = me.want = z; me.free = { ...still(), ...free }; me.free.pan = [...me.free.pan]; };
  Object.defineProperty(me, 'afoot', { get: afoot }); Object.defineProperty(me, 'busy', { get: () => !!(flight || back || glide || fingers.size) });
  return me;
};
