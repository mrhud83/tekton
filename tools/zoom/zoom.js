// The zoom's maths for the browser. The same as unity/Packages/com.tekton.core/Runtime/Zoom.cs, line for line;
// `node tools/zoom/table.js` writes the values ZoomTests compares.
(function (root) {
  'use strict';
  const Deg = 180 / Math.PI, InkFrom = 0.40, InkTo = 1.9, LostFrom = 60, LostAt = 360, OverHome = 620, Street = -0.2;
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
      const tall = Math.min(chart.h, chart.w / aspect) * 0.985, wide = tall * aspect; this.a1 = tall * this.metres * this.small;
      this.rest = this.toPlan([clamp(wide / 2, chart.w - wide / 2, aspect < 1 ? chart.home[0] : chart.w / 2), chart.h / 2]);
    }
    toSheet(p) { return [this.c.home[0] + (p[0] - this.c.mid[0]) / this.metres, this.c.home[1] - (p[1] - this.c.mid[1]) / this.metres]; }
    toPlan(s) { return [this.c.mid[0] + (s[0] - this.c.home[0]) * this.metres, this.c.mid[1] - (s[1] - this.c.home[1]) * this.metres]; }
    pinch(z, ratio, least = 0) { return clamp(least, 1, z - Math.log(ratio) / Math.log(this.a1 / this.a0)); }
    zFor(across) { return Math.log(across / this.a0) / Math.log(this.a1 / this.a0); }
    // who: { eye, heading, tilt, fov }, someone standing in the street; below 0 the view comes down to their eyes
    at(z, pan, who) {
      const A = this.a0 * Math.pow(this.a1 / this.a0, z), inkTo = this.island * InkTo, end = Math.max(this.a1, inkTo * 1.5), v = { z, across: A, aspect: this.aspect };
      v.drawn = ease(this.island * InkFrom, inkTo, A); v.flat = ease(this.island * InkFrom * 2, inkTo, A);
      const sheet = ease(inkTo, end, A); v.sheet = sheet; v.lift = 1 + (this.c.lift - 1) * sheet;
      v.told = clamp(0, 1, Math.log(A / (this.island * 0.95)) / Math.log(end * 0.94 / (this.island * 0.95)));
      v.fov = this.fov0 + (24 - this.fov0) * ease(150, 13000, A);
      const hold = Math.atan(1 / this.c.shear) * Deg; v.tilt = this.tilt0 + (hold - this.tilt0) * ease(100, 5000, A) + (90 - hold) * sheet;
      let turn = -this.heading0; while (turn > 180) turn -= 360; while (turn < -180) turn += 360; v.heading = this.heading0 + turn * ease(60, 7000, A);
      const k1 = ease(3000, 30000, A), k2 = ease(inkTo * 0.8, end, A), l = this.look, m = this.c.mid;
      v.focus = [l[0] + (m[0] - l[0]) * k1 + (this.rest[0] - m[0]) * k2, l[1] * (1 - ease(100, 6000, A)), l[2] + (m[1] - l[2]) * k1 + (this.rest[1] - m[1]) * k2];
      if (pan) { v.focus[0] += pan[0] * k2; v.focus[2] += pan[1] * k2; }   // a drag on the chart, let go again on the way home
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
  Zoom.HomewardSeconds = 9; Zoom.Street = Street; root.Zoom = Zoom; if (typeof module !== 'undefined') module.exports = Zoom;
})(typeof window !== 'undefined' ? window : globalThis);
