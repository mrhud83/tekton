// What each building is for, from the map's places of note, and the Aegean role it takes.
// `use` is ported from Layr (games/world/src/place.js attachUses); `role` keeps the logic of
// Layr's Tekton branch (src/corner/tekton.js typeOfSite) without its visuals.
import { rect } from "./geo.js";

export const USES = [
  // [use, classes and subclasses that mean it], most telling first
  ["worship", ["place_of_worship", "church", "chapel", "cathedral", "mosque", "synagogue", "temple"]],
  ["infirmary", ["hospital", "clinic", "doctors", "nursing_home"]],
  ["watch", ["fire_station", "police"]],
  ["guildhall", ["town_hall", "townhall", "courthouse", "government", "embassy"]],
  ["school", ["school", "college", "university", "kindergarten"]],
  ["scriptorium", ["library"]],
  ["market", ["grocery", "supermarket", "marketplace", "greengrocer", "butcher", "bakery", "convenience"]],
  ["coaching", ["hotel", "motel", "guest_house", "hostel", "lodging"]],
  ["inn", ["bar", "pub", "beer", "restaurant", "cafe", "fast_food", "ice_cream", "biergarten"]],
  ["counting", ["bank", "atm", "bureau_de_change"]],
  ["smithy", ["fuel", "car_repair", "car", "bicycle"]],
  ["shop", ["shop", "clothing_store", "jewelry", "books", "gift", "hardware", "pharmacy", "chemist", "alcohol_shop", "furniture", "art_gallery"]],
];
const OPEN_GROUND = new Set(["park", "parking", "stadium", "pitch", "sports_centre", "playground", "garden", "cemetery"]);
const useOf = (props = {}) => {
  const c = props.class, sc = props.subclass;
  if (OPEN_GROUND.has(c) || OPEN_GROUND.has(sc)) return null;
  for (let i = 0; i < USES.length; i++) if (USES[i][1].includes(sc) || USES[i][1].includes(c)) return i;
  return null;
};
function inRing(p, x, y) { let k = false; for (let i = 0, j = p.length - 1; i < p.length; j = i++) { const [xi, yi] = p[i], [xj, yj] = p[j]; if (yi > y !== yj > y && x < ((xj - xi) * (y - yi)) / (yj - yi) + xi) k = !k; } return k; }
function ringDist(p, x, y) {
  let d = 1e9;
  for (let i = 1; i < p.length; i++) { const [ax, ay] = p[i - 1], [bx, by] = p[i], dx = bx - ax, dy = by - ay, L = dx * dx + dy * dy || 1, t = Math.max(0, Math.min(1, ((x - ax) * dx + (y - ay) * dy) / L)); d = Math.min(d, Math.hypot(ax + dx * t - x, ay + dy * t - y)); }
  return d;
}
/// Sets `use`, `useAt` (where the place of note is) and `useName` (when the map names it) on the
/// scene's footprints; returns how many.
export function attachUses(scene, pois = []) {
  if (!pois || !pois.length || !scene.walls) return 0;
  const best = new Map();
  for (const f of pois) {
    const u = useOf(f.props); if (u === null || !f.pt) continue;
    const [x, y] = f.pt;
    let hit = -1, hd = 15;
    scene.walls.forEach((w, i) => {
      if (hit >= 0 && hd === 0) return;
      const ax = w.p[0][0], ay = w.p[0][1]; if (Math.abs(ax - x) > 120 || Math.abs(ay - y) > 120) return;
      if (inRing(w.p, x, y)) { hit = i; hd = 0; return; }
      const d = ringDist(w.p, x, y); if (d < hd) { hd = d; hit = i; }
    });
    if (hit < 0) continue;
    const was = best.get(hit);
    if (!was || u < was.u) best.set(hit, { u, at: [Math.round(x * 10) / 10, Math.round(y * 10) / 10], name: f.props.name || f.props["name:latin"] || "" });
  }
  for (const [i, { u, at, name }] of best) { scene.walls[i].use = USES[u][0]; scene.walls[i].useAt = at; if (name) scene.walls[i].useName = String(name).slice(0, 60); }
  return best.size;
}

export const ROLES = ["house", "sanctuary", "asclepeion", "agora", "stoa"];
/// The Aegean role of one footprint: worship -> sanctuary, medical -> healing court (asclepeion),
/// market -> agora, schools and long or deep buildings -> stoa, else a house. Length and width are
/// the full sides of its tightest rectangle, in metres.
export function roleOf(use, length, width) {
  if (use === "worship") return "sanctuary";
  if (use === "infirmary") return "asclepeion";
  if (use === "market") return "agora";
  if (use === "school" || width >= 17 || length > 42 || (length > 24 && width > 11)) return "stoa";
  return "house";
}
/// Sets `role` on every footprint; returns a tally.
export function attachRoles(scene) {
  const tally = {};
  for (const w of scene.walls || []) {
    const ring = w.p.slice(0, -1), r = rect(ring, 0);
    w.role = r ? roleOf(w.use, 2 * r.a, 2 * r.b) : "house";
    tally[w.role] = (tally[w.role] || 0) + 1;
  }
  return tally;
}
