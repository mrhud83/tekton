// Fetches the open map data for the ground around a point and moves it into metres.
//
// The data is OpenStreetMap, cut into small squares ("vector tiles") and served free by
// OpenFreeMap. A phone needs one to four squares for a game, a few hundred kilobytes in all.
// Metres are worked out with the same sums as the game rules (games/rules/src/geo.js), so a
// point the rules call (x, y) lands on the same spot of ground here.
import Pbf from "pbf";
import { VectorTile } from "@mapbox/vector-tile";

export const SOURCE = "https://tiles.openfreemap.org/planet";
export const CREDIT = "© OpenStreetMap contributors · OpenMapTiles · OpenFreeMap";
const Z = 14, R = 6371000, D2R = Math.PI / 180;
// (street names are not on the road lines themselves: they come in their own layer, matched to
// the lines in prep.js)
const LAYERS = ["building", "transportation", "transportation_name", "water", "waterway", "landcover", "landuse", "park", "poi"];

const tileX = (lng) => ((lng + 180) / 360) * 2 ** Z;
const tileY = (lat) => ((1 - Math.log(Math.tan(lat * D2R) + 1 / Math.cos(lat * D2R)) / Math.PI) / 2) * 2 ** Z;

/// The squares that cover everything within `half` metres of the point.
export function tilesFor(lng, lat, half) {
  const dLat = half / R / D2R, dLng = half / (R * Math.cos(lat * D2R)) / D2R;
  const x0 = Math.floor(tileX(lng - dLng)), x1 = Math.floor(tileX(lng + dLng));
  const y0 = Math.floor(tileY(lat + dLat)), y1 = Math.floor(tileY(lat - dLat));
  const out = [];
  for (let x = x0; x <= x1; x++) for (let y = y0; y <= y1; y++) out.push({ z: Z, x, y });
  return out;
}

// ---- cutting shapes to a box -------------------------------------------------------------------
// Each square repeats a margin of its neighbours. Cutting everything back to the square
// itself means nothing is drawn, or counted, twice.
function clipRing(ring, lo, hi) {
  let pts = ring;
  for (const [axis, bound, keepBelow] of [[0, lo, false], [0, hi, true], [1, lo, false], [1, hi, true]]) {
    const out = [];
    const inside = (p) => (keepBelow ? p[axis] <= bound : p[axis] >= bound);
    for (let i = 0; i < pts.length; i++) {
      const a = pts[i], b = pts[(i + 1) % pts.length], ia = inside(a), ib = inside(b);
      if (ia) out.push(a);
      if (ia !== ib) { const t = (bound - a[axis]) / (b[axis] - a[axis]); out.push([a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t]); }
    }
    pts = out;
    if (pts.length < 3) return [];
  }
  return pts;
}
export function clipLine(line, x0, y0, x1, y1) {
  const parts = [];
  let cur = null;
  for (let i = 0; i < line.length - 1; i++) {
    const a = line[i], b = line[i + 1], dx = b[0] - a[0], dy = b[1] - a[1];
    let t0 = 0, t1 = 1, ok = true;
    for (const [p, q] of [[-dx, a[0] - x0], [dx, x1 - a[0]], [-dy, a[1] - y0], [dy, y1 - a[1]]]) {
      if (p === 0) { if (q < 0) ok = false; } else { const r = q / p; if (p < 0) { if (r > t1) ok = false; else if (r > t0) t0 = r; } else { if (r < t0) ok = false; else if (r < t1) t1 = r; } }
    }
    if (!ok || t0 >= t1) { cur = null; continue; }
    const s = [a[0] + dx * t0, a[1] + dy * t0], e = [a[0] + dx * t1, a[1] + dy * t1];
    if (cur && t0 === 0) cur.push(e); else { cur = [s, e]; parts.push(cur); }
    if (t1 < 1) cur = null;
  }
  return parts;
}
const ringArea = (r) => { let a = 0; for (let i = 0; i < r.length; i++) { const p = r[i], q = r[(i + 1) % r.length]; a += p[0] * q[1] - q[0] * p[1]; } return a / 2; };

/// One square's worth of data, in metres east and north of the origin.
export function decodeTile(bytes, { x, y }, origin, centre = [0, 0]) {
  const tile = new VectorTile(new Pbf(new Uint8Array(bytes)));
  const kx = R * D2R * Math.cos(origin.lat * D2R), ky = R * D2R, n = 2 ** Z;
  const out = {};
  for (const name of LAYERS) {
    const layer = tile.layers[name], list = (out[name] = []);
    if (!layer) continue;
    const E = layer.extent;
    const metres = ([px, py]) => {
      const lng = ((x + px / E) / n) * 360 - 180;
      const lat = Math.atan(Math.sinh(Math.PI * (1 - (2 * (y + py / E)) / n))) / D2R;
      return [(lng - origin.lng) * kx - centre[0], (lat - origin.lat) * ky - centre[1]];
    };
    for (let i = 0; i < layer.length; i++) {
      const f = layer.feature(i), geom = f.loadGeometry().map((ring) => ring.map((p) => [p.x, p.y]));
      if (f.type === 1) {
        // points: kept only for the places of note (what a building is used for, place.js)
        if (name === "poi") for (const ring of geom) for (const [px, py] of ring) if (px >= 0 && py >= 0 && px <= E && py <= E) list.push({ pt: metres([px, py]), props: f.properties });
      } else if (f.type === 2) {
        for (const line of geom) for (const part of clipLine(line, 0, 0, E, E)) list.push({ line: part.map(metres), props: f.properties });
      } else if (f.type === 3) {
        // Outer rings and holes turn opposite ways; a ring turning the same way as the first starts a new shape.
        let sign = 0, poly = null;
        for (const ring of geom) {
          if (ring.length > 1 && ring[0][0] === ring[ring.length - 1][0] && ring[0][1] === ring[ring.length - 1][1]) ring.pop();
          const a = ringArea(ring);
          if (!sign) sign = Math.sign(a);
          const cut = clipRing(ring, 0, E).map(metres);
          if (Math.sign(a) === sign) { poly = cut.length ? [cut] : null; if (poly) list.push({ poly, props: f.properties }); }
          else if (poly && cut.length) poly.push(cut);
        }
      }
    }
  }
  return out;
}

/// Everything within `half` metres of a point: every square fetched, decoded and joined.
/// `origin` is where metres are counted from; `centre` (metres from it) is the middle of
/// what is wanted, and what comes back is measured from that centre.
export async function loadArea(origin, half, fetchFn = fetch, centre = [0, 0]) {
  const mid = { lat: origin.lat + centre[1] / R / D2R, lng: origin.lng + centre[0] / (R * Math.cos(origin.lat * D2R)) / D2R };
  const info = await (await fetchFn(SOURCE)).json();
  const pattern = info.tiles[0];
  // Joined in a fixed order, so every phone in a game builds exactly the same world.
  const tiles = tilesFor(mid.lng, mid.lat, half);
  const parts = await Promise.all(tiles.map(async (t) => {
    const res = await fetchFn(pattern.replace("{z}", t.z).replace("{x}", t.x).replace("{y}", t.y));
    if (res.status === 204 || res.status === 404) return null;        // open sea
    if (!res.ok) throw new Error(`map data: ${res.status}`);
    return decodeTile(await res.arrayBuffer(), t, origin, centre);
  }));
  const all = Object.fromEntries(LAYERS.map((l) => [l, []]));
  for (const one of parts) if (one) for (const l of LAYERS) all[l].push(...one[l]);
  return all;
}
