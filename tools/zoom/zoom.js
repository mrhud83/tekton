// The zoom's maths for the browser. The same as unity/Packages/com.tekton.core/Runtime/Zoom.cs, line for line;
// `node tools/zoom/table.js` writes the values ZoomTests compares.
(function (root) {
  'use strict';
  const Deg = 180 / Math.PI, InkFrom = 0.40, InkTo = 1.9, LostFrom = 60, LostAt = 360, OverHome = 620, Street = -0.2, Lowest = 12, Highest = 86, Opening = 2300, OpeningTilt = 13, Bold = 1.3, Flat = 0.7, Title = [887, 700];
  const clamp = (a, b, x) => Math.max(a, Math.min(b, x));
  const ease = (a, b, A) => { const t = clamp(0, 1, Math.log(A / a) / Math.log(b / a)); return t * t * t * (t * (t * 6 - 15) + 10); };
  const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];

  class Zoom {
    // eye, look: [east, up, north]; chart: the record in data/home.json
    constructor(eye, look, fov, chart, aspect) {
      this.c = chart; this.aspect = aspect; this.look = look; this.fov0 = fov; this.small = Math.min(1, aspect); this.metres = chart.r / chart.homeR;
      const d = [look[0] - eye[0], look[1] - eye[1], look[2] - eye[2]];
      this.tilt0 = Math.atan2(-d[1], Math.hypot(d[0], d[2])) * Deg; this.heading0 = Math.atan2(d[0], d[2]) * Deg;
      this.a0 = 2 * Math.hypot(...d) * Math.tan(fov / 2 / Deg) * this.small; this.island = 2 * chart.r;
      // furthest out: a wide screen shows the whole sheet; a tall one the title, whole and centred at the top, and all the height of the map under it
      const up = aspect < 1, tall = up ? Math.max(chart.h, Title[1] * 1.08 / aspect) : Math.max(chart.h, chart.w / aspect) * 1.04, wide = tall * aspect; this.a1 = tall * this.metres * this.small;
      this.rest = this.toPlan(up ? [wide < chart.w ? clamp(wide / 2, chart.w - wide / 2, Title[0]) : chart.w / 2, tall / 2 - (tall - chart.h) * 0.8] : [chart.w / 2, chart.h / 2]);
    }
    toSheet(p) { return [this.c.home[0] + (p[0] - this.c.mid[0]) / this.metres, this.c.home[1] - (p[1] - this.c.mid[1]) / this.metres]; }
    toPlan(s) { return [this.c.mid[0] + (s[0] - this.c.home[0]) * this.metres, this.c.mid[1] - (s[1] - this.c.home[1]) * this.metres]; }
    pinch(z, ratio, least = 0) { return clamp(least, 1, z - Math.log(ratio) / Math.log(this.a1 / this.a0)); }
    zFor(across) { return Math.log(across / this.a0) / Math.log(this.a1 / this.a0); }
    // who: { eye, heading, tilt, fov }, someone standing in the street; below 0 the view comes down to their eyes
    // free: { pan, turn, lean, rise }, what a hand has changed of the view in the sky
    at(z, pan, who, free) {
      const A = this.a0 * Math.pow(this.a1 / this.a0, z), inkTo = this.island * InkTo, end = Math.max(this.a1, inkTo * 1.5), v = { z, across: A, aspect: this.aspect };
      v.drawn = ease(this.island * InkFrom, inkTo, A); v.flat = ease(this.island * InkFrom * 2, inkTo, A);
      const sheet = ease(inkTo, end, A); v.sheet = sheet; v.lift = 1 + (this.c.lift - 1) * sheet;
      v.told = clamp(0, 1, Math.log(A / (this.island * 0.95)) / Math.log(end * 0.94 / (this.island * 0.95)));
      v.fov = this.fov0 + (24 - this.fov0) * ease(1200, 13000, A);
      v.tilt = this.tilt0 + (90 - this.tilt0) * ease(100, this.island * Flat, A);      // straight down before the island fills the screen, and nothing leans after
      v.heading = 0;      // north, at every height: the view never turns by itself, only a hand turns it, and the sheet at the very top lies straight again
      const k2 = this.sheetward(A), l = this.look, hand = this.hand(A);
      if (free) { v.heading += ((free.turn % 360 + 540) % 360 - 180) * (1 - k2); v.tilt = Math.max(Math.min(v.tilt, Lowest), Math.min(Math.max(v.tilt, Highest), v.tilt + free.lean * hand)); }
      v.focus = [l[0] + (this.rest[0] - l[0]) * k2, l[1] * (1 - ease(100, 6000, A)), l[2] + (this.rest[1] - l[2]) * k2];      // straight up over the place below; only at the very top does the sheet draw the view to its own middle
      if (pan) { v.focus[0] += pan[0] * k2; v.focus[2] += pan[1] * k2; }   // a drag on the chart, let go again on the way home
      if (free) { v.focus[0] += free.pan[0] * (1 - k2); v.focus[2] += free.pan[1] * (1 - k2); v.focus[1] += free.rise * hand; }
      v.distance = A / this.small / (2 * Math.tan(v.fov / 2 / Deg));
      let eye = null; v.afoot = 0; if (z < 0 && who) {
        const u = Math.min(1, z / Street), k = u * u * u * (u * (u * 6 - 15) + 10); let way = (who.heading - v.heading) % 360; if (way > 180) way -= 360; if (way < -180) way += 360;
        eye = this.aim(v).map((e, i) => e + (who.eye[i] - e) * k); v.heading += way * k; v.tilt += (who.tilt - v.tilt) * k; v.fov += (who.fov - v.fov) * k; v.afoot = k;
      }
      const from = this.aim(v); v.eye = eye || from; if (eye) v.focus = eye.map((e, i) => e + v.forward[i] * v.distance); return v;
    }
    aim(v) {
      const h = v.heading / Deg, t = v.tilt / Deg, sh = Math.sin(h), ch = Math.cos(h), st = Math.sin(t), ct = Math.cos(t);
      v.forward = [sh * ct, -st, ch * ct]; v.right = [ch, 0, -sh]; v.up = [sh * st, ct, ch * st];
      return v.focus.map((f, i) => f - v.forward[i] * v.distance);
    }
    // ---- a hand on the map ----
    hand(across) { return 1 - ease(6000, this.island * Flat, across); }
    sheetward(across) { const inkTo = this.island * InkTo; return ease(inkTo * 0.8, Math.max(this.a1, inkTo * 1.5), across); }
    slide(z, pan, free, by) {
      const k = this.sheetward(this.a0 * Math.pow(this.a1 / this.a0, z)), all = k * k + (1 - k) * (1 - k), g = (1 - k) / all;
      if (k > 0) pan = this.drag(pan, [by[0] * k / all, by[1] * k / all]); let p = [free.pan[0] + by[0] * g, free.pan[1] + by[1] * g];
      const far = Math.hypot(...p), most = this.c.r * 1.1; if (far > most) p = p.map(a => a * most / far); return { pan, free: { ...free, pan: p } };
    }
    under(v, sx, sy, h) {
      const t = Math.tan(v.fov / 2 / Deg), d = [0, 1, 2].map(i => v.forward[i] + v.right[i] * sx * t * v.aspect + v.up[i] * sy * t), most = v.distance * 9 / Math.sqrt(d[0] * d[0] + d[2] * d[2] + 1e-12), k = Math.max(0, Math.min(d[1] < -1e-6 ? (h - v.eye[1]) / d[1] : 1e18, most));
      return [v.eye[0] + d[0] * k, v.eye[2] + d[2] * k];
    }
    fly(z0, a, z1, b, t) {
      const { S, r0, d, w0 } = this.way(z0, a, z1, b), u = clamp(0, 1, t), k = u * u * u * (u * (u * 6 - 15) + 10), s = S * k; let w, along, turn = (b.turn - a.turn) % 360; if (turn > 180) turn -= 360; if (turn < -180) turn += 360;
      if (d < 1e-3 * w0) { w = w0 * Math.pow(this.a1 / this.a0, (z1 - z0) * k); along = k; }
      else { w = w0 * Math.cosh(r0) / Math.cosh(Bold * s + r0); along = w0 / (Bold * Bold) * (Math.cosh(r0) * Math.tanh(Bold * s + r0) - Math.sinh(r0)) / d; }
      return { z: this.zFor(w), free: { pan: [a.pan[0] + (b.pan[0] - a.pan[0]) * along, a.pan[1] + (b.pan[1] - a.pan[1]) * along], turn: a.turn + turn * k, lean: a.lean + (b.lean - a.lean) * k, rise: a.rise + (b.rise - a.rise) * along } };
    }
    seconds(z0, a, z1, b) { return clamp(1.6, 7.5, 1.4 + 0.92 * this.way(z0, a, z1, b).S); }
    way(z0, a, z1, b) {
      const w0 = this.a0 * Math.pow(this.a1 / this.a0, z0), w1 = this.a0 * Math.pow(this.a1 / this.a0, z1), d = Math.hypot(b.pan[0] - a.pan[0], b.pan[1] - a.pan[1]), q = Bold * Bold; if (d < 1e-3 * w0) return { S: Math.abs(Math.log(w1 / w0)) / Bold, r0: 0, d, w0 };
      const R = e => e > 0 ? -Math.log(Math.sqrt(e * e + 1) + e) : Math.log(Math.sqrt(e * e + 1) - e), r0 = R((w1 * w1 - w0 * w0 + q * q * d * d) / (2 * w0 * q * d)), r1 = R((w1 * w1 - w0 * w0 - q * q * d * d) / (2 * w1 * q * d));
      return { S: (r1 - r0) / Bold, r0, d, w0 };
    }
    open(heading) {
      let z = this.zFor(2 * Opening * Math.tan(this.fov0 / 2 / Deg) * this.small); for (let i = 0; i < 12; i++) { const w = this.at(z); z = this.zFor(w.across * Opening / w.distance); }
      const v = this.at(z); let turn = (heading - v.heading) % 360; if (turn > 180) turn -= 360; if (turn < -180) turn += 360; return { z, free: { pan: [0, 0], turn, lean: OpeningTilt - v.tilt, rise: 0 } };
    }
    // ---- past the edge of the chart ----
    beyond(s) { const x = Math.abs(s[0] - this.c.w / 2) - this.c.w / 2, y = Math.abs(s[1] - this.c.h / 2) - this.c.h / 2; return Math.hypot(Math.max(x, 0), Math.max(y, 0)) + Math.min(0, Math.max(x, y)); }
    adrift(plan) { const t = clamp(0, 1, (this.beyond(this.toSheet(plan)) + LostFrom) / (LostFrom + LostAt)); return t * t * t * (t * (t * 6 - 15) + 10); }
    drag(pan, by) {
      const a = [this.rest[0] + pan[0], this.rest[1] + pan[1]]; let b = [a[0] + by[0], a[1] + by[1]], after = this.beyond(this.toSheet(b));
      if (after > this.beyond(this.toSheet(a))) { const k = 1 - 0.9 * this.adrift(a); b = [a[0] + by[0] * k, a[1] + by[1] * k]; after = this.beyond(this.toSheet(b)); }
      if (after > LostAt) { const s = this.toSheet(b), on = [clamp(0, this.c.w, s[0]), clamp(0, this.c.h, s[1])], k = LostAt / after; b = this.toPlan([on[0] + (s[0] - on[0]) * k, on[1] + (s[1] - on[1]) * k]); }
      return [b[0] - this.rest[0], b[1] - this.rest[1]];
    }
    homeward(z, pan, t) { const S = (a, b) => { const u = clamp(0, 1, (t - a) / (b - a)); return u * u * u * (u * (u * 6 - 15) + 10); }, k = 1 - S(0, 0.55); return { z: z + (this.zFor(OverHome) - z) * S(0.2, 1), pan: [pan[0] * k, pan[1] * k] }; }
    place(v, p, height) { return [p[0], height * (1 - v.flat), p[1] + this.c.shear * v.lift * height * v.flat]; }
    project(v, p) { const d = p.map((q, i) => q - v.eye[i]), z = dot(d, v.forward), t = Math.tan(v.fov / 2 / Deg); return [dot(d, v.right) / (z * t * v.aspect), dot(d, v.up) / (z * t), z]; }
  }
  Object.assign(Zoom, { HomewardSeconds: 9, Street, Lowest, Highest }); root.Zoom = Zoom; if (typeof module !== 'undefined') module.exports = Zoom;
})(typeof window !== 'undefined' ? window : globalThis);
