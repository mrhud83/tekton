// Small tools shared by the pieces that must work without a screen.

/// A repeatable stream of numbers in 0...1: the same seed always gives the same world.
export function rng(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

const round = (v, n = 2) => Math.round(v * 10 ** n) / 10 ** n;

/// Distance from a point to a segment.
export function segDist(px, py, ax, ay, bx, by) {
  const dx = bx - ax, dy = by - ay, L = dx * dx + dy * dy;
  const t = L ? Math.max(0, Math.min(1, ((px - ax) * dx + (py - ay) * dy) / L)) : 0;
  return Math.hypot(px - ax - dx * t, py - ay - dy * t);
}

/// The tightest rectangle round a set of points: centre, long direction, half length, half width.
export function rect(points, filled) {
  const pts = [...points].sort((a, b) => a[0] - b[0] || a[1] - b[1]);
  const cross = (o, a, b) => (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0]);
  const lower = [], upper = [];
  for (const p of pts) { while (lower.length >= 2 && cross(lower[lower.length - 2], lower[lower.length - 1], p) <= 0) lower.pop(); lower.push(p); }
  for (const p of pts.reverse()) { while (upper.length >= 2 && cross(upper[upper.length - 2], upper[upper.length - 1], p) <= 0) upper.pop(); upper.push(p); }
  const hull = lower.slice(0, -1).concat(upper.slice(0, -1));
  let best = null;
  for (let i = 0; i < hull.length; i++) {
    const a = hull[i], b = hull[(i + 1) % hull.length], L = Math.hypot(b[0] - a[0], b[1] - a[1]);
    if (L < 1e-6) continue;
    const ux = (b[0] - a[0]) / L, uy = (b[1] - a[1]) / L;
    let s0 = 1e9, s1 = -1e9, t0 = 1e9, t1 = -1e9;
    for (const [x, y] of hull) { const s = x * ux + y * uy, t = -x * uy + y * ux; if (s < s0) s0 = s; if (s > s1) s1 = s; if (t < t0) t0 = t; if (t > t1) t1 = t; }
    const A = (s1 - s0) * (t1 - t0);
    if (!best || A < best.A) best = { A, ux, uy, s0, s1, t0, t1 };
  }
  if (!best) return null;
  let { ux, uy, s0, s1, t0, t1 } = best, l1 = s1 - s0, l2 = t1 - t0;
  const sm = (s0 + s1) / 2, tm = (t0 + t1) / 2, cx = sm * ux - tm * uy, cy = sm * uy + tm * ux;
  if (l1 < l2) { [ux, uy] = [-uy, ux]; [l1, l2] = [l2, l1]; }
  if (l1 < 0.5 || l2 < 0.5) return null;
  return { c: [round(cx), round(cy)], u: [round(ux, 4), round(uy, 4)], a: round(l1 / 2), b: round(l2 / 2), fill: filled / Math.max(1, l1 * l2) };
}

// ---- a coarse picture of the ground, one cell a metre, for asking "what is here?" --------------
export class Grid {
  constructor(half) { this.half = half; this.n = Math.ceil(2 * half); this.d = new Uint8Array(this.n * this.n); }
  at(x, y) { const i = Math.floor(x + this.half), j = Math.floor(y + this.half); return i >= 0 && j >= 0 && i < this.n && j < this.n ? this.d[j * this.n + i] : 0; }
  /// Fill shapes (holes stay empty).
  fill(rings) {
    const { n, half, d } = this;
    let y0 = 1e9, y1 = -1e9;
    for (const r of rings) for (const p of r) { if (p[1] < y0) y0 = p[1]; if (p[1] > y1) y1 = p[1]; }
    for (let j = Math.max(0, Math.floor(y0 + half)); j <= Math.min(n - 1, Math.floor(y1 + half)); j++) {
      const y = j - half + 0.5, xs = [];
      for (const r of rings) for (let i = 0; i < r.length; i++) {
        const a = r[i], b = r[(i + 1) % r.length];
        if ((a[1] > y) !== (b[1] > y)) xs.push(a[0] + ((y - a[1]) / (b[1] - a[1])) * (b[0] - a[0]));
      }
      xs.sort((p, q) => p - q);
      for (let k = 0; k + 1 < xs.length; k += 2) {
        for (let i = Math.max(0, Math.round(xs[k] + half)); i < Math.min(n, Math.round(xs[k + 1] + half)); i++) d[j * n + i] = 1;
      }
    }
  }
  /// Mark everything within `rad` metres of a line.
  stroke(pts, rad, closed = false) {
    const { n, half, d } = this, m = closed ? pts.length : pts.length - 1;
    for (let s = 0; s < m; s++) {
      const a = pts[s], b = pts[(s + 1) % pts.length], pieces = Math.max(1, Math.ceil(Math.hypot(b[0] - a[0], b[1] - a[1]) / 8));
      for (let q = 0; q < pieces; q++) {
        const ax = a[0] + ((b[0] - a[0]) * q) / pieces, ay = a[1] + ((b[1] - a[1]) * q) / pieces;
        const bx = a[0] + ((b[0] - a[0]) * (q + 1)) / pieces, by = a[1] + ((b[1] - a[1]) * (q + 1)) / pieces;
        const i0 = Math.max(0, Math.floor(Math.min(ax, bx) - rad + half)), i1 = Math.min(n - 1, Math.floor(Math.max(ax, bx) + rad + half));
        const j0 = Math.max(0, Math.floor(Math.min(ay, by) - rad + half)), j1 = Math.min(n - 1, Math.floor(Math.max(ay, by) + rad + half));
        for (let j = j0; j <= j1; j++) for (let i = i0; i <= i1; i++) {
          if (!d[j * n + i] && segDist(i - half + 0.5, j - half + 0.5, ax, ay, bx, by) <= rad) d[j * n + i] = 1;
        }
      }
    }
  }
}
