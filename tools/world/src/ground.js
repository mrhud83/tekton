// The open ground the map knows about but the old town has no use for in its modern form, read
// from the map's tiles and kept on the scene as `lots`: car parks become pastures and paddocks,
// schoolyards and sports pitches greens (tilting grounds), big lawns and parks meadows, the
// service yards behind shops and works stable yards. Nothing here is a building: each lot is only
// an outline on open ground (the houses and the roads are cut out of it).
//
// The map's tiles carry car parks only as points (the `poi` layer's parking places, at the middle
// of the car park) and as the aisles drawn through them (`transportation` service lines of the
// `parking_aisle` kind), so a car park is grown on a one-metre grid out from its aisles (a bay's
// depth either side) or, with no aisles, round its point, stopped by houses and roads.
//
// Also tags the road lines with what the map says they are (`s`: alley, aisle, drive, steps,
// foot, ped...), so a lane can be dressed as what it is. Same input, same result.
import { segDist } from "./geo.js";

const KEEP_S = { parking_aisle: "aisle", alley: "alley", driveway: "drive", steps: "steps", footway: "foot", pedestrian: "ped", path: "path", cycleway: "cycle", bridleway: "bridle", track: "track" };
const BROAD = { motorway: "main", trunk: "main", primary: "main", secondary: "main", tertiary: "main", minor: "road", busway: "road", raceway: "road", service: "road", track: "trail", path: "trail" };

/// What the map calls each road line (`s` on the line), by the map's own line it lies along: most
/// of its points within 2.5 m of a map line of the same broad kind. Returns how many were tagged.
export function tagLines(lines, transportation = []) {
  const CELL = 16, grid = new Map(), segs = [];
  for (const f of transportation) {
    if (!f.line || f.props.brunnel === "tunnel") continue;
    const s = KEEP_S[f.props.service] || (f.props.class === "path" || f.props.class === "track" ? KEEP_S[f.props.subclass] || null : null);
    const k = BROAD[f.props.class]; if (!k) continue;
    const tag = s ? s + (f.props.surface === "unpaved" ? ":u" : "") : f.props.surface === "unpaved" ? "u" : "";
    for (let i = 1; i < f.line.length; i++) {
      const a = f.line[i - 1], b = f.line[i], id = segs.length;
      segs.push([a[0], a[1], b[0], b[1], k, tag]);
      for (let cx = Math.floor(Math.min(a[0], b[0]) / CELL); cx <= Math.floor(Math.max(a[0], b[0]) / CELL); cx++)
        for (let cy = Math.floor(Math.min(a[1], b[1]) / CELL); cy <= Math.floor(Math.max(a[1], b[1]) / CELL); cy++) {
          const key = cx * 100003 + cy; let g = grid.get(key); if (!g) grid.set(key, (g = [])); g.push(id);
        }
    }
  }
  let n = 0;
  for (const l of lines) {
    delete l.s;
    const votes = new Map(); let total = 0;
    for (let i = 1; i < l.p.length; i++) {
      const [ax, ay] = l.p[i - 1], [bx, by] = l.p[i], m = Math.max(1, Math.ceil(Math.hypot(bx - ax, by - ay) / 3));
      for (let j = i === 1 ? 0 : 1; j <= m; j++) {
        const x = ax + (bx - ax) * j / m, y = ay + (by - ay) * j / m; total++;
        let best = null, bd = 2.5;
        for (const id of grid.get(Math.floor(x / CELL) * 100003 + Math.floor(y / CELL)) || []) {
          const g = segs[id]; if (g[4] !== (l.k === "trail" ? "trail" : l.k === "main" ? "main" : "road")) continue;
          const d = segDist(x, y, g[0], g[1], g[2], g[3]); if (d < bd) { bd = d; best = g[5]; }
        }
        if (best !== null) votes.set(best, (votes.get(best) || 0) + 1);
      }
    }
    let best = "", bv = 0;
    for (const [t, v] of votes) if (v > bv || (v === bv && t < best)) { best = t; bv = v; }
    if (best && bv >= total * 0.5) { l.s = best; n++; }
  }
  return n;
}

// ---- a one-metre grid over the scene ----
function makeGrid(half) {
  const N = Math.ceil(2 * half), a = new Uint8Array(N * N);
  const idx = (x, y) => { const i = Math.floor(x + half), j = Math.floor(y + half); return i >= 0 && j >= 0 && i < N && j < N ? j * N + i : -1; };
  return { N, a, idx, x: (i) => i - half + 0.5, y: (j) => j - half + 0.5 };
}
/// fill a ring (scanline, cell centres) with v
function fillRing(G, ring, v, half) {
  let y0 = 1e9, y1 = -1e9; for (const [, y] of ring) { y0 = Math.min(y0, y); y1 = Math.max(y1, y); }
  for (let j = Math.max(0, Math.floor(y0 + half)); j <= Math.min(G.N - 1, Math.ceil(y1 + half)); j++) {
    const y = G.y(j), xs = [];
    for (let k = 0, m = ring.length - 1; k < ring.length; m = k++) {
      const [xa, ya] = ring[m], [xb, yb] = ring[k];
      if ((ya > y) !== (yb > y)) xs.push(xa + (y - ya) / (yb - ya) * (xb - xa));
    }
    xs.sort((p, q) => p - q);
    for (let k = 0; k + 1 < xs.length; k += 2) for (let i = Math.max(0, Math.ceil(xs[k] + half - 0.5)); i <= Math.min(G.N - 1, Math.floor(xs[k + 1] + half - 0.5)); i++) v(j * G.N + i);
  }
}
/// every cell within r of a polyline
function strokeLine(G, p, r, v, half) {
  for (let k = 1; k < p.length; k++) {
    const [ax, ay] = p[k - 1], [bx, by] = p[k];
    for (let j = Math.max(0, Math.floor(Math.min(ay, by) - r + half)); j <= Math.min(G.N - 1, Math.ceil(Math.max(ay, by) + r + half)); j++)
      for (let i = Math.max(0, Math.floor(Math.min(ax, bx) - r + half)); i <= Math.min(G.N - 1, Math.ceil(Math.max(ax, bx) + r + half)); i++)
        if (segDist(G.x(i), G.y(j), ax, ay, bx, by) <= r) v(j * G.N + i);
  }
}
const ringArea = (r) => { let a = 0; for (let i = 0; i < r.length; i++) { const p = r[i], q = r[(i + 1) % r.length]; a += p[0] * q[1] - q[0] * p[1]; } return a / 2; };
/// Douglas-Peucker on a closed ring
function simplify(ring, tol) {
  const keep = new Uint8Array(ring.length); keep[0] = 1;
  let far = 0, fd = -1; for (let i = 1; i < ring.length; i++) { const d = Math.hypot(ring[i][0] - ring[0][0], ring[i][1] - ring[0][1]); if (d > fd) { fd = d; far = i; } }
  keep[far] = 1;
  const rec = (a, b) => {
    let bi = -1, bd = tol;
    for (let i = a + 1; i < b; i++) { const d = segDist(ring[i][0], ring[i][1], ring[a][0], ring[a][1], ring[b % ring.length][0], ring[b % ring.length][1]); if (d > bd) { bd = d; bi = i; } }
    if (bi >= 0) { keep[bi] = 1; rec(a, bi); rec(bi, b); }
  };
  rec(0, far); rec(far, ring.length);
  return ring.filter((_, i) => keep[i]);
}
/// The outer outline of one region of the grid (cells with lab[o] === id), by marching squares.
function outline(G, lab, id, box) {
  const [i0, j0, i1, j1] = box, at = (i, j) => (i >= i0 && j >= j0 && i <= i1 && j <= j1 && lab[j * G.N + i] === id ? 1 : 0);
  const segs = new Map(), key = (x, y) => Math.round(x * 2) * 100003 + Math.round(y * 2);
  const add = (ax, ay, bx, by) => segs.set(key(ax, ay), [ax, ay, bx, by]);
  for (let j = j0 - 1; j <= j1; j++) for (let i = i0 - 1; i <= i1; i++) {
    // corners of the square between cell centres (i, j) .. (i + 1, j + 1); edge midpoints
    const c = at(i, j) | (at(i + 1, j) << 1) | (at(i + 1, j + 1) << 2) | (at(i, j + 1) << 3);
    if (c === 0 || c === 15) continue;
    const B = [i + 0.5, j], Rr = [i + 1, j + 0.5], T = [i + 0.5, j + 1], L = [i, j + 0.5];
    // edges wound with the region on the left
    const E = { 1: [[L, B]], 2: [[B, Rr]], 3: [[L, Rr]], 4: [[Rr, T]], 5: [[L, T], [Rr, B]], 6: [[B, T]], 7: [[L, T]], 8: [[T, L]], 9: [[T, B]], 10: [[T, Rr], [B, L]], 11: [[T, Rr]], 12: [[Rr, L]], 13: [[Rr, B]], 14: [[B, L]] }[c];
    for (const [a, b] of E) add(a[0], a[1], b[0], b[1]);
  }
  let best = null, ba = 0;
  while (segs.size) {
    const [k0, s0] = segs.entries().next().value; segs.delete(k0);
    const ring = [[s0[0], s0[1]]]; let cur = s0;
    for (let guard = 0; guard < 1e6; guard++) {
      ring.push([cur[2], cur[3]]);
      const nk = key(cur[2], cur[3]), nx = segs.get(nk); if (!nx) break;
      segs.delete(nk); cur = nx;
    }
    ring.pop();
    const a = Math.abs(ringArea(ring)); if (a > ba) { ba = a; best = ring; }
  }
  return best ? best.map(([i, j]) => [G.x(0) + i, G.y(0) + j]) : null;
}

/// The lots: [{ k: "pasture" | "green" | "meadow" | "yard", p: [[x, y]...] (closed ring, metres), a: area }].
export function makeLots(scene, layers = {}) {
  const half = scene.half || 400, G = makeGrid(half), N = G.N;
  const BLOCK = 1, ROAD = 2;
  const blk = new Uint8Array(N * N);
  for (const w of scene.walls || []) { fillRing(G, w.p, (o) => { blk[o] = BLOCK; }, half); strokeLine(G, w.p, 1.2, (o) => { blk[o] = BLOCK; }, half); }
  for (const p of scene.water || []) fillRing(G, p[0], (o) => { blk[o] = BLOCK; }, half);
  for (const p of scene.pools || []) fillRing(G, p[0] || p, (o) => { blk[o] = BLOCK; }, half);
  // the streets (not the car parks' own aisles and drives, nor footpaths)
  for (const l of scene.lines || []) if (l.k !== "trail" && !/^(aisle|drive)/.test(l.s || "")) strokeLine(G, l.p, l.w / 2 + 0.6, (o) => { if (!blk[o]) blk[o] = ROAD; }, half);
  const kind = new Uint8Array(N * N);   // 1 pasture, 2 green, 3 yard, 4 meadow
  const tr = layers.transportation || [], poi = layers.poi || [];
  // ---- car parks -> pastures: grown out from the aisles, a bay and a half either side ----
  const dist = new Float32Array(N * N).fill(1e9), queue = [];
  for (const f of tr) {
    if (!f.line || f.props.brunnel === "tunnel" || f.props.service !== "parking_aisle") continue;
    strokeLine(G, f.line, 0.8, (o) => { if (blk[o] !== BLOCK && dist[o] > 0) { dist[o] = 0; queue.push(o); } }, half);
  }
  const grow = (q, lim) => {
    for (let h = 0; h < q.length; h++) {
      const o = q[h], i = o % N, j = (o - i) / N, d0 = dist[o];
      for (const [di, dj, s] of [[1, 0, 1], [-1, 0, 1], [0, 1, 1], [0, -1, 1], [1, 1, 1.414], [-1, 1, 1.414], [1, -1, 1.414], [-1, -1, 1.414]]) {
        const a = i + di, b = j + dj; if (a < 0 || b < 0 || a >= N || b >= N) continue;
        const p = b * N + a, d = d0 + s; if (blk[p] || d > lim || d >= dist[p]) continue;
        dist[p] = d; q.push(p);
      }
    }
  };
  grow(queue, 7.5);
  for (let o = 0; o < N * N; o++) if (dist[o] < 1e9 && blk[o] !== BLOCK) kind[o] = 1;
  // car parks with no aisles drawn: round their point, if it is not in a house (a garage) and
  // no pasture is already near
  for (const f of poi) {
    if (f.props.class !== "parking" || !f.pt) continue;
    const o = G.idx(f.pt[0], f.pt[1]); if (o < 0 || blk[o] === BLOCK) continue;
    let near = false;
    const i = o % N, j = (o - i) / N;
    for (let b = Math.max(0, j - 10); b <= Math.min(N - 1, j + 10) && !near; b++) for (let a = Math.max(0, i - 10); a <= Math.min(N - 1, i + 10); a++) if (kind[b * N + a] === 1) { near = true; break; }
    if (near) continue;
    const q = [o]; dist[o] = 0; grow(q, 11);
    for (const p of q) if (blk[p] !== BLOCK) kind[p] = 1;
  }
  // ---- pitches, playgrounds, school grounds, recreation grounds -> greens ----
  const polys = (arr, test) => arr.filter((f) => f.poly && test(f.props)).map((f) => f.poly[0]);
  const greens = [...polys(layers.landuse || [], (p) => ["pitch", "playground", "school", "stadium", "track"].includes(p.class)), ...polys(layers.landcover || [], (p) => p.subclass === "recreation_ground")];
  for (const r of greens) fillRing(G, r, (o) => { if (!blk[o] && !kind[o]) kind[o] = 2; }, half);
  // ---- service yards behind shops and works -> stable yards: open ground in commercial, retail and
  // industrial land within 9 m of a service road (not an alley, a drive or a car park's aisle) ----
  const work = new Uint8Array(N * N);
  for (const r of polys(layers.landuse || [], (p) => ["commercial", "retail", "industrial"].includes(p.class))) fillRing(G, r, (o) => { work[o] = 1; }, half);
  for (const f of tr) {
    if (!f.line || f.props.brunnel === "tunnel" || f.props.class !== "service" || f.props.service) continue;
    strokeLine(G, f.line, 9, (o) => { if (work[o] && !blk[o] && !kind[o]) kind[o] = 3; }, half);
  }
  // ---- big lawns and parks -> meadows (and the scene's own lawns, for scenes made without tiles) ----
  const lawns = [...polys(layers.landcover || [], (p) => p.class === "grass" && ["park", "grass", "garden", "allotments", "scrub"].includes(p.subclass)), ...polys(layers.park || [], () => true)];
  for (const r of lawns) if (Math.abs(ringArea(r)) > 600) fillRing(G, r, (o) => { if (!blk[o] && !kind[o]) kind[o] = 4; }, half);
  for (const l of scene.lawns || []) if (l.p && l.p[0] && Math.abs(ringArea(l.p[0])) > 600) fillRing(G, l.p[0], (o) => { if (!blk[o] && !kind[o]) kind[o] = l.k === "lawn" ? 4 : 2; }, half);

  // ---- regions -> outlines ----
  const NAMES = [null, "pasture", "green", "yard", "meadow"], MIN = [0, 90, 150, 70, 400];
  const lab = new Int32Array(N * N).fill(-1), lots = [];
  let id = 0;
  for (let o = 0; o < N * N; o++) {
    if (!kind[o] || lab[o] >= 0) continue;
    const k = kind[o], q = [o]; lab[o] = id;
    let i0 = 1e9, j0 = 1e9, i1 = -1, j1 = -1;
    for (let h = 0; h < q.length; h++) {
      const p = q[h], i = p % N, j = (p - i) / N;
      i0 = Math.min(i0, i); i1 = Math.max(i1, i); j0 = Math.min(j0, j); j1 = Math.max(j1, j);
      for (const [a, b] of [[i + 1, j], [i - 1, j], [i, j + 1], [i, j - 1]]) { if (a < 0 || b < 0 || a >= N || b >= N) continue; const r = b * N + a; if (kind[r] === k && lab[r] < 0) { lab[r] = id; q.push(r); } }
    }
    if (q.length >= MIN[k]) {
      const ring = outline(G, lab, id, [i0, j0, i1, j1]);
      if (ring && ring.length > 3) {
        const p = simplify(ring, 0.7).map(([x, y]) => [Math.round(x * 10) / 10, Math.round(y * 10) / 10]);
        if (p.length >= 3) lots.push({ k: NAMES[k], p, a: q.length });
      }
    }
    id++;
  }
  return lots;
}

/// Both of the above on a scene, from the layers tiles.js loadArea returns.
export function attachGround(scene, layers) {
  const tagged = tagLines(scene.lines || [], layers.transportation || []);
  scene.lots = makeLots(scene, layers);
  return { tagged, lots: scene.lots.length };
}
