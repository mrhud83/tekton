// A point on the map -> the Tekton world description: a small manifest, a height grid and one
// file per chunk of ground, so a big map streams in pieces and a phone loads only what is near.
//
// Coordinates are metres around the origin: x east, y north. Unity reads them as
// (x, height, y): x east, Unity y up, Unity z north. Heights are metres above `height.min`.
// The same input (the same cached map bytes) always gives the same world, byte for byte.
import { loadArea, clipLine, CREDIT } from "./tiles.js";
import { heights } from "./heights.js";
import { makeScene } from "./scene.js";
import { attachGround } from "./ground.js";
import { attachUses, attachRoles } from "./uses.js";

export const FORMAT = "tekton-world";
export const VERSION = 1;

/// Everything for a place, as plain objects: { manifest, height, chunks: Map(name -> chunk) }.
export async function makeWorld({ lat, lng }, { half = 400, chunk = 100, fetchFn = fetch, say = () => {} } = {}) {
  const origin = { lat, lng };
  say("map tiles");
  const layers = await loadArea(origin, half, fetchFn);
  say("heights");
  const height = await heights(origin, half, fetchFn);
  say("streets, buildings and ground");
  const scene = makeScene(layers, half);
  attachUses(scene, layers.poi);
  attachGround(scene, layers);
  const roles = attachRoles(scene);
  return chunkScene(scene, { origin, half, chunk, height, roles });
}

const r2 = (v) => Math.round(v * 100) / 100;
const centroid = (ring) => { let x = 0, y = 0; const n = ring.length; for (const p of ring) { x += p[0]; y += p[1]; } return [x / n, y / n]; };
const bboxOf = (ring) => { let x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9; for (const [x, y] of ring) { x0 = Math.min(x0, x); y0 = Math.min(y0, y); x1 = Math.max(x1, x); y1 = Math.max(y1, y); } return [x0, y0, x1, y1]; };
/// A short id that stays the same when the world is made again from the same map: player edits
/// are keyed on it. From the footprint's centre to the half metre.
function stableId(prefix, x, y, taken) {
  let h = 2166136261 >>> 0;
  for (const c of `${Math.round(x * 2)}:${Math.round(y * 2)}`) { h ^= c.charCodeAt(0); h = Math.imul(h, 16777619) >>> 0; }
  let id = prefix + h.toString(36);
  for (let k = 1; taken.has(id); k++) id = `${prefix}${h.toString(36)}-${k}`;
  taken.add(id);
  return id;
}

/// The scene (Layr's flat format, see scene.js) cut into chunks of `chunk` metres.
export function chunkScene(scene, { origin, half, chunk = 100, height = null, roles = {} }) {
  const n = Math.ceil((2 * half) / chunk);
  const cellOf = (x, y) => [Math.min(n - 1, Math.max(0, Math.floor((x + half) / chunk))), Math.min(n - 1, Math.max(0, Math.floor((y + half) / chunk)))];
  const chunks = new Map();
  const get = (i, j) => {
    const name = `${i}_${j}`;
    if (!chunks.has(name)) chunks.set(name, { format: FORMAT, v: VERSION, i, j, box: [i * chunk - half, j * chunk - half, (i + 1) * chunk - half, (j + 1) * chunk - half], buildings: [], roofs: [], streets: [], water: [], waterLines: [], pools: [], green: [], lots: [], trees: [] });
    return chunks.get(name);
  };
  // Large shapes (a river, a big park) are kept once, in the manifest, not cut up.
  const regions = [];
  const place = (kind, item, ring) => {
    const b = bboxOf(ring);
    if (b[2] - b[0] > chunk || b[3] - b[1] > chunk) { regions.push({ kind, ...item }); return; }
    const [i, j] = cellOf((b[0] + b[2]) / 2, (b[1] + b[3]) / 2);
    get(i, j)[kind].push(item);
  };

  // buildings: one footprint each, with the row (g) it belongs to; ids are stable
  // footprints that touch share a row (a terrace under one roof line): g is row * 64 + house
  const taken = new Set(), groupSize = new Map();
  for (const w of scene.walls) { const g = Math.floor(w.g / 64); groupSize.set(g, (groupSize.get(g) || 0) + 1); }
  for (const w of scene.walls) {
    const ring = w.p.slice(0, -1), [cx, cy] = centroid(ring), [i, j] = cellOf(cx, cy);
    const id = stableId("b", cx, cy, taken);
    const b = { id, ring, h: w.h, tone: w.t, role: w.role || "house" };
    if (w.s) b.small = 1;
    if (groupSize.get(Math.floor(w.g / 64)) > 1) b.row = `r${Math.floor(w.g / 64)}`;
    if (w.use) { b.use = w.use; b.useAt = w.useAt; }
    if (w.useName) b.name = w.useName;
    get(i, j).buildings.push(b);
  }
  // pitched roofs the scene fitted (rows and simple houses); flat-roofed footprints have none
  for (const r of scene.roofs) { const [i, j] = cellOf(r.c[0], r.c[1]); get(i, j).roofs.push({ c: r.c, u: r.u, a: r.a, b: r.b, h: r.h, rise: r.r, tone: r.t, ...(r.row ? { row: `r${Math.floor(r.g / 64)}` } : {}) }); }
  // streets: cut at chunk edges so each chunk carries only its own stretch
  const sTaken = new Set();
  for (const l of scene.lines) {
    // stable: from the line's two ends and its kind, so a rebuild keeps the id
    const a = l.p[0], z = l.p[l.p.length - 1], [ex, ey] = a[0] + a[1] < z[0] + z[1] ? [a, z] : [z, a];
    const id = stableId(`s${l.k[0]}`, (ex[0] * 7919 + ey[0]) % 1e5, (ex[1] * 7919 + ey[1]) % 1e5, sTaken);
    const b = bboxOf(l.p);
    for (let i = cellOf(b[0], 0)[0]; i <= cellOf(b[2], 0)[0]; i++) for (let j = cellOf(0, b[1])[1]; j <= cellOf(0, b[3])[1]; j++) {
      const c = get(i, j);
      for (const part of clipLine(l.p, c.box[0], c.box[1], c.box[2], c.box[3])) {
        const s = { id, kind: l.k, w: l.w, line: part.map(([x, y]) => [r2(x), r2(y)]) };
        if (l.s) s.tag = l.s;
        if (l.name) s.name = l.name;
        c.streets.push(s);
      }
    }
  }
  for (const c of chunks.values()) c.streets = c.streets.filter((s) => s.line.length > 1);
  for (const p of scene.water) place("water", { rings: p }, p[0]);
  for (const p of scene.pools) place("pools", { rings: p }, p[0]);
  for (const l of scene.waterLines) place("waterLines", { w: l.w, line: l.p }, l.p);
  for (const p of scene.wood) place("green", { k: "wood", rings: p }, p[0]);
  for (const l of scene.lawns) place("green", { k: l.k, rings: l.p }, l.p[0]);
  for (const l of scene.lots || []) place("lots", { k: l.k, ring: l.p }, l.p);
  // trees: [x, y, size, kind, id]; the id is stable (from the position)
  const tTaken = new Set();
  for (const [x, y, s, k] of scene.trees) { const [i, j] = cellOf(x, y); get(i, j).trees.push([x, y, s, k, stableId("t", x, y, tTaken)]); }

  // drop empty lists and empty chunks; a fixed order so the output is the same every time
  const names = [...chunks.keys()].sort((a, b) => { const [ai, aj] = a.split("_").map(Number), [bi, bj] = b.split("_").map(Number); return aj - bj || ai - bi; });
  const out = new Map(), index = [];
  for (const name of names) {
    const c = chunks.get(name), count = {};
    for (const k of Object.keys(c)) if (Array.isArray(c[k]) && k !== "box") { if (!c[k].length) delete c[k]; else count[k] = c[k].length; }
    if (!Object.keys(count).length) continue;
    out.set(name, c);
    index.push({ i: c.i, j: c.j, file: `chunks/${name}.json`, count });
  }
  const manifest = {
    format: FORMAT, v: VERSION,
    origin: { lat: origin.lat, lng: origin.lng },
    half, chunk, grid: n,
    axes: "metres from the origin: x east, y north; Unity (x, up, y)",
    credit: CREDIT,
    height: height ? { file: "height.json", n: height.n, step: height.step, min: height.min, q: height.q } : null,
    roles,
    regions,
    chunks: index,
  };
  return { manifest, height, chunks: out };
}
