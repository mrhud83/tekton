// Turns raw map data (tiles.js) into the small scene description the world is built from.
//
// Everything is in metres around the origin, x east and y north. Touching houses become rows
// that share a roof line, roads keep their centre lines and widths, and trees are planted in
// the woods the map knows about plus a scatter in the gardens between houses. Nothing is
// drawn here; that is world.js. The same input always gives the same scene, so every phone
// in a game stands in the same world.
import { rng, segDist, rect, Grid } from "./geo.js";
import { clipLine } from "./tiles.js";

const round = (v, n = 2) => Math.round(v * 10 ** n) / 10 ** n;
const area = (r) => { let a = 0; for (let i = 0; i < r.length; i++) { const p = r[i], q = r[(i + 1) % r.length]; a += p[0] * q[1] - q[0] * p[1]; } return a / 2; };
const bbox = (r) => { let x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9; for (const [x, y] of r) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; } return [x0, y0, x1, y1]; };
/// Drop points that add nothing: repeats, and points on a straight run.
function tidy(ring) {
  const out = [];
  for (let i = 0; i < ring.length; i++) {
    const a = out.length ? out[out.length - 1] : ring[(i + ring.length - 1) % ring.length], p = ring[i], b = ring[(i + 1) % ring.length];
    if (Math.hypot(p[0] - a[0], p[1] - a[1]) < 0.12) continue;
    if (segDist(p[0], p[1], a[0], a[1], b[0], b[1]) < 0.12 && (p[0] - a[0]) * (b[0] - p[0]) + (p[1] - a[1]) * (b[1] - p[1]) > 0) continue;
    out.push(p);
  }
  return out;
}

// How the map's road classes are treated: [kind, width in metres].
const ROADS = {
  motorway: ["main", 16], trunk: ["main", 14], primary: ["main", 13], secondary: ["main", 10], tertiary: ["main", 8.5],
  minor: ["road", 6.5], busway: ["road", 6.5], raceway: ["road", 6.5], service: ["road", 3.8],
  track: ["trail", 2.6], path: ["trail", 1.7],
};

/// Street names onto the road lines. The map's tiles carry names in a layer of their own
/// (transportation_name: the same roads, joined into longer runs), so each road line takes the
/// name (else the ref) of the named run it lies along: most of its points within 3 m of it.
/// Lines with no such run stay unnamed. Same input, same result.
export function nameLines(lines, named) {
  const CELL = 24, grid = new Map(), segs = [];
  for (const f of named) {
    const label = String(f.props.name || f.props.name_en || f.props.ref || "").trim();
    if (!f.line || !label || label.length > 48) continue;
    for (let i = 1; i < f.line.length; i++) {
      const a = f.line[i - 1], b = f.line[i], s = segs.length;
      segs.push([a[0], a[1], b[0], b[1], label]);
      for (let cx = Math.floor(Math.min(a[0], b[0]) / CELL); cx <= Math.floor(Math.max(a[0], b[0]) / CELL); cx++)
        for (let cy = Math.floor(Math.min(a[1], b[1]) / CELL); cy <= Math.floor(Math.max(a[1], b[1]) / CELL); cy++) {
          const key = cx * 100003 + cy; if (!grid.has(key)) grid.set(key, []); grid.get(key).push(s);
        }
    }
  }
  if (!segs.length) return 0;
  const nearest = (x, y) => {
    let best = null, bd = 3;
    for (const s of grid.get(Math.floor(x / CELL) * 100003 + Math.floor(y / CELL)) || []) { const g = segs[s], d = segDist(x, y, g[0], g[1], g[2], g[3]); if (d < bd) { bd = d; best = g[4]; } }
    return best;
  };
  let n = 0;
  for (const l of lines) {
    // sample the line every few metres (its points and between them)
    const votes = new Map(); let total = 0;
    for (let i = 1; i < l.p.length; i++) {
      const [ax, ay] = l.p[i - 1], [bx, by] = l.p[i], k = Math.max(1, Math.ceil(Math.hypot(bx - ax, by - ay) / 4));
      for (let j = i === 1 ? 0 : 1; j <= k; j++) { const t = j / k, nm = nearest(ax + (bx - ax) * t, ay + (by - ay) * t); total++; if (nm) votes.set(nm, (votes.get(nm) || 0) + 1); }
    }
    let best = null, bv = 0;
    for (const [nm, v] of votes) if (v > bv || (v === bv && nm < best)) { best = nm; bv = v; }
    if (best && bv >= total * 0.6) { l.name = best; n++; }
  }
  return n;
}

/// `layers` is what tiles.js loadArea returns. `canopy(x, y)`, if given, says whether an
/// aerial picture shows tree cover at a point; trees then go where they really are.
export function makeScene(layers, half = 400, { canopy = null } = {}) {
  const rnd = rng(7);
  const near = (b, pad = 0) => b[2] > -half - pad && b[0] < half + pad && b[3] > -half - pad && b[1] < half + pad;
  const fix = (pts) => pts.map(([x, y]) => [round(x), round(y)]);

  // ---- roads and paths ----
  const lines = [];
  for (const f of layers.transportation) {
    if (!f.line || f.props.brunnel === "tunnel") continue;
    const spec = ROADS[f.props.class];
    if (!spec) continue;
    let [k, w] = spec;
    if (f.props.class === "path" && f.props.subclass === "pedestrian") w = 3;
    if (f.props.class === "path" && f.props.subclass === "cycleway") w = 2.2;
    for (const part of clipLine(f.line, -half, -half, half, half)) {
      let len = 0;
      for (let i = 1; i < part.length; i++) len += Math.hypot(part[i][0] - part[i - 1][0], part[i][1] - part[i - 1][1]);
      if (len > 4) lines.push({ k, w, p: fix(part) });
    }
  }
  nameLines(lines, layers.transportation_name || []);

  // ---- water ----
  const water = [], pools = [], waterLines = [];
  for (const f of layers.water) {
    if (!f.poly || f.props.brunnel === "tunnel" || !near(bbox(f.poly[0]))) continue;
    (f.props.class === "swimming_pool" ? pools : water).push(f.poly.map(fix));
  }
  for (const f of layers.waterway) {
    if (!f.line || f.props.brunnel === "tunnel") continue;
    for (const part of clipLine(f.line, -half, -half, half, half)) waterLines.push({ w: f.props.class === "river" ? 6.4 : 4.4, p: fix(part) });
  }

  // ---- buildings ----
  const units = [];
  for (const f of layers.building) {
    if (!f.poly || f.props.hide_3d) continue;
    const ring = tidy(f.poly[0]), A = Math.abs(area(ring));
    if (ring.length < 3 || A < 6) continue;
    const b = bbox(ring);
    if (!near([(b[0] + b[2]) / 2, (b[1] + b[3]) / 2, (b[0] + b[2]) / 2, (b[1] + b[3]) / 2])) continue;
    // The map says 5 m when it does not know the height.
    const h = +f.props.render_height;
    units.push({ ring, A, b, h: h && h !== 5 ? h : 0 });
  }
  // Houses that touch are one row under one roof line, as terraces really are.
  const parent = units.map((_, i) => i);
  const find = (i) => { while (parent[i] !== i) { parent[i] = parent[parent[i]]; i = parent[i]; } return i; };
  {
    const cell = 40, buckets = new Map();
    units.forEach((u, i) => {
      for (let cx = Math.floor((u.b[0] - 1) / cell); cx <= Math.floor((u.b[2] + 1) / cell); cx++)
        for (let cy = Math.floor((u.b[1] - 1) / cell); cy <= Math.floor((u.b[3] + 1) / cell); cy++) {
          const key = cx * 100003 + cy;
          if (!buckets.has(key)) buckets.set(key, []);
          buckets.get(key).push(i);
        }
    });
    const touching = (p, q) => {
      if (p.b[0] > q.b[2] + 0.45 || q.b[0] > p.b[2] + 0.45 || p.b[1] > q.b[3] + 0.45 || q.b[1] > p.b[3] + 0.45) return false;
      for (const [m, o] of [[p.ring, q.ring], [q.ring, p.ring]])
        for (const [x, y] of m) for (let i = 0; i < o.length; i++) { const a = o[i], b = o[(i + 1) % o.length]; if (segDist(x, y, a[0], a[1], b[0], b[1]) < 0.45) return true; }
      return false;
    };
    for (const list of buckets.values())
      for (let a = 0; a < list.length; a++) for (let b = a + 1; b < list.length; b++) {
        const i = find(list[a]), j = find(list[b]);
        if (i !== j && touching(units[list[a]], units[list[b]])) parent[Math.max(i, j)] = Math.min(i, j);
      }
  }
  const groups = new Map();
  units.forEach((u, i) => { const g = find(i); if (!groups.has(g)) groups.set(g, []); groups.get(g).push(u); });

  const walls = [], roofs = [], flats = [];
  let gi = 0;
  for (const mine of groups.values()) {
    const known = mine.map((u) => u.h).filter(Boolean).sort((a, b) => a - b);
    const total0 = mine.reduce((s, u) => s + u.A, 0);
    const small = mine.every((u) => u.A < 28);
    const big = total0 > 900 || (known.length && known[known.length >> 1] > 13);
    const total = Math.max(2.4, known.length ? known[known.length >> 1] : small ? 2.6 : big ? 9.5 : 6.4 + rnd() * 1.6);
    const tone = rnd();
    const r = big ? null : rect(mine.flatMap((u) => u.ring), total0);
    const row = !!r && r.fill > 0.72 && r.b < 9;
    let rise = 0, eave = 0;
    if (row) { rise = Math.min(4.2, Math.max(1.2, r.b * 0.62)); eave = Math.max(2.2, total - rise * 0.55); }
    mine.forEach((u, ui) => {
      const ur = row || big ? null : rect(u.ring, u.A);
      const own = !!ur && ur.fill > 0.7 && ur.b < 9;
      let h = row ? eave : total;
      const gid = gi * 64 + (ui % 64);
      if (row) {
        // Each house in a row keeps its own stretch of the roof, a little higher or lower
        // than its neighbours, so a terrace reads as houses and not as one long barn.
        let s0 = 1e9, s1 = -1e9;
        for (const [x, y] of u.ring) { const s = (x - r.c[0]) * r.u[0] + (y - r.c[1]) * r.u[1]; if (s < s0) s0 = s; if (s > s1) s1 = s; }
        s0 = Math.max(-r.a, s0); s1 = Math.min(r.a, s1);
        if (s1 - s0 > 1) {
          const mid = (s0 + s1) / 2;
          h = eave + (rnd() - 0.5) * 1.1;
          const ut = rnd() < 0.8 ? tone : rnd();
          roofs.push({ c: [round(r.c[0] + r.u[0] * mid), round(r.c[1] + r.u[1] * mid)], u: r.u, a: round((s1 - s0) / 2), b: r.b, h: round(h), r: round(rise * (0.9 + rnd() * 0.25)), t: round(ut, 3), g: gid, row: 1 });
        }
      }
      if (own) {
        const up = Math.min(4.2, Math.max(1.0, ur.b * 0.62));
        h = Math.max(2.2, total - up * 0.55);
        roofs.push({ c: ur.c, u: ur.u, a: ur.a, b: ur.b, h: round(h), r: round(up), t: round(tone, 3), g: gid });
      }
      const ring = fix([...u.ring, u.ring[0]]);
      walls.push({ p: ring, h: round(h), t: round((tone + rnd() * 0.25) % 1, 3), s: small ? 1 : 0, g: gid });
      if (!row && !own) flats.push({ p: ring, h: round(h), t: round(tone, 3), g: gi });
    });
    gi++;
  }

  // ---- green ----
  const wood = [], lawns = [];
  for (const f of layers.landcover) {
    if (!f.poly || !near(bbox(f.poly[0]))) continue;
    if (f.props.class === "wood") wood.push(f.poly.map(fix));
    else if (f.props.class === "grass") lawns.push({ k: "lawn", p: f.poly.map(fix) });
  }
  for (const f of layers.landuse) {
    if (!f.poly || !near(bbox(f.poly[0]))) continue;
    const k = f.props.class === "pitch" || f.props.class === "stadium" ? "pitch" : f.props.class === "playground" ? "play" : f.props.class === "cemetery" ? "lawn" : null;
    if (k) lawns.push({ k, p: f.poly.map(fix) });
  }
  for (const f of layers.park) if (f.poly && near(bbox(f.poly[0]))) lawns.push({ k: "lawn", p: f.poly.map(fix) });

  // ---- trees ----
  const hard = new Grid(half), deep = new Grid(half), garden = new Grid(half);
  for (const l of lines) hard.stroke(l.p, l.w / 2 + (l.k === "trail" ? 0.6 : 2));
  for (const w of walls) { hard.fill([w.p]); hard.stroke(w.p, 3.2); garden.stroke(w.p, 18); }
  for (const p of water) { hard.fill(p); hard.stroke(p[0], 0.8, true); }
  for (const l of waterLines) hard.stroke(l.p, l.w / 2 + 0.8);
  for (const p of pools) hard.fill(p);
  for (const l of lawns) if (l.k !== "lawn") hard.fill(l.p);
  for (const p of wood) deep.fill(p);
  const trees = [], step = 6.5, n = Math.floor((2 * half) / step);
  for (let i = 0; i < n; i++) for (let j = 0; j < n; j++) {
    const x = -half + (i + 0.5 + (rnd() - 0.5) * 0.9) * step, y = -half + (j + 0.5 + (rnd() - 0.5) * 0.9) * step;
    const roll = rnd(), size = rnd();
    if (hard.at(x, y)) continue;
    const inWood = deep.at(x, y);
    if (canopy) {
      if (canopy(x, y) && roll < 0.9) trees.push([round(x, 1), round(y, 1), round((inWood ? 5.5 : 4.5) + size * 4.5, 1), inWood ? 0 : 1]);
    } else if (inWood) {
      if (roll < 0.86) trees.push([round(x, 1), round(y, 1), round(5.5 + size * 4.5, 1), 0]);
    } else if (roll < (garden.at(x, y) ? 0.17 : 0.06)) {
      // A garden or verge tree: smaller, and never on a road, a roof or a pitch.
      trees.push([round(x, 1), round(y, 1), round(4.0 + size * 3.5, 1), 1]);
    }
  }

  // v 2: road lines may carry a street name ({ name }); scenes without it (v 1) draw them unnamed
  return { v: 2, half, walls, roofs, flats, lines, water, waterLines, pools, wood, lawns, trees };
}
