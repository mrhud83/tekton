#!/usr/bin/env node
// Shortlists Poly Haven assets (CC0) for each row of docs/art-brief/Sourcing.csv, from Poly Haven's
// documented public API (https://api.polyhaven.com). Reads only listings: nothing is downloaded.
//
//   node tools/assets/search-polyhaven.mjs [--top 6] [--offline]
//
// Writes docs/assets/polyhaven-shortlist.csv (one row per candidate) and keeps the raw listings in
// $TEKTON_ASSET_CACHE/polyhaven/listings (default ~/tekton-asset-cache), outside git.
import fs from "node:fs";
import path from "node:path";
import os from "node:os";
import { fileURLToPath } from "node:url";

const here = path.dirname(fileURLToPath(import.meta.url));
const repo = path.resolve(here, "../..");
const args = process.argv.slice(2);
const TOP = +(args[args.indexOf("--top") + 1] || 0) || 6, OFFLINE = args.includes("--offline");
const CACHE = path.join(process.env.TEKTON_ASSET_CACHE || path.join(os.homedir(), "tekton-asset-cache"), "polyhaven", "listings");
const API = "https://api.polyhaven.com";
const UA = { "User-Agent": "tekton-asset-tools" };

async function listing(type) {
  fs.mkdirSync(CACHE, { recursive: true });
  const file = path.join(CACHE, `${type}.json`);
  if (OFFLINE || fs.existsSync(file) && Date.now() - fs.statSync(file).mtimeMs < 864e5) return JSON.parse(fs.readFileSync(file, "utf8"));
  const res = await fetch(`${API}/assets?t=${type}`, { headers: UA });
  if (!res.ok || !/json/.test(res.headers.get("content-type") || "")) throw new Error(`poly haven ${type}: ${res.status}`);
  const d = await res.json();
  fs.writeFileSync(file, JSON.stringify(d));
  return d;
}

// Which Poly Haven type and categories each sourcing class can come from, and words that rule an
// asset out (modern, wet, painted, mossy...).
const CLASS = {
  plaster: { t: "textures", cats: ["plaster", "plaster-concrete", "wall"] },
  rubble: { t: "textures", cats: ["wall", "rock", "brick"] },
  ashlar: { t: "textures", cats: ["wall", "brick", "sandstone"] },
  terrain: { t: "textures", cats: ["terrain", "sand", "gravel", "floor"] },
  paving: { t: "textures", cats: ["floor", "cobblestone", "road"] },
  cliff: { t: "textures", cats: ["rock", "terrain", "sandstone"] },
  gravel: { t: "models", cats: ["rocks", "ground cover"], also: { t: "textures", cats: ["gravel"] } },
  stones: { t: "models", cats: ["rocks", "ground cover"] },
  chips: { t: "models", cats: ["rocks", "ground cover"] },
  rock: { t: "models", cats: ["rocks"] },
  timber: { t: "textures", cats: ["wood", "raw wood"] },
  roof: { t: "textures", cats: ["roofing", "terrain"] },
  props: { t: "models", cats: ["containers", "vases", "props", "decorative"] },
  fabric: { t: "textures", cats: ["fabric", "hessian", "cotton", "woven"] },
  ground_litter: { t: "models", cats: ["ground cover", "nature"] },
  olive: { t: "models", cats: ["trees"], also: { t: "textures", cats: ["bark"] } },
  plants: { t: "models", cats: ["plants", "grass", "ground cover"] },
  cypress: { t: "models", cats: ["trees"] },
  vine: { t: "models", cats: ["plants"] },
  lighting: { t: "hdris", cats: ["clear", "midday", "morning-afternoon"] },
  water: { t: "textures", cats: [] },
  civic: { t: "textures", cats: ["wall", "sandstone"] },
  construction: { t: "models", cats: ["structures", "tools"] },
  boat: { t: "models", cats: ["ships"] },
  pasture: { t: "models", cats: ["creature"] },
};
const REJECT = /\b(painted|paint|graffiti|modern|asphalt|concrete|tile|tiles|metal|rust|plastic|snow|moss|mossy|wet|pine|brick_wall|red_brick|neon|car|tire|industrial|office|electronic)\b/i;

const words = (s) => String(s || "").toLowerCase().split(/[^a-z0-9]+/).filter((w) => w.length > 2);
function score(asset, terms, cats) {
  const hay = new Set([...words(asset.name), ...(asset.tags || []).flatMap(words), ...(asset.categories || []).flatMap(words), ...words(asset.description), ...words(asset.category)]);
  let s = 0;
  for (const t of terms) if (hay.has(t)) s += 1;
  for (const c of asset.categories || []) if (cats.includes(c)) s += 1.5;
  const text = [asset.name, ...(asset.tags || []), asset.description].join(" ");
  if (REJECT.test(text)) s -= 3;
  return s;
}

const rows = fs.readFileSync(path.join(repo, "docs/art-brief/Sourcing.csv"), "utf8").trim().split("\n").slice(1).map((l) => {
  const m = l.match(/^([^,]+),([^,]+),([^,]+),(.*)$/);
  return { cls: m[1], terms: words(m[2]), goal: m[3], rule: m[4] };
});
const lists = { textures: await listing("textures"), models: await listing("models"), hdris: await listing("hdris") };
const out = [["class", "rank", "id", "type", "name", "score", "categories", "max_resolution_or_dims", "authors", "page", "thumbnail", "selection_rule"]];
for (const r of rows) {
  const spec = CLASS[r.cls];
  if (!spec) continue;
  const pools = [spec, spec.also].filter(Boolean);
  const cands = [];
  for (const p of pools) for (const [id, a] of Object.entries(lists[p.t])) {
    const s = score({ ...a, name: `${a.name} ${id}` }, r.terms, p.cats);
    if (s >= 2.5) cands.push({ id, a, t: p.t, s });
  }
  cands.sort((x, y) => y.s - x.s || (y.a.download_count || 0) - (x.a.download_count || 0));
  cands.slice(0, TOP).forEach((c, k) => out.push([r.cls, k + 1, c.id, c.t, c.a.name, c.s.toFixed(1), (c.a.categories || []).join("|"),
    (c.a.max_resolution || c.a.dimensions || []).join("x"), Object.keys(c.a.authors || {}).join("|"), `https://polyhaven.com/a/${c.id}`, c.a.thumbnail_url || "", r.rule]));
  if (!cands.length) out.push([r.cls, 0, "", "", "(no Poly Haven match)", "", "", "", "", "", "", r.rule]);
}
const csv = out.map((r) => r.map((v) => /[",\n]/.test(String(v)) ? `"${String(v).replace(/"/g, '""')}"` : v).join(",")).join("\n") + "\n";
fs.mkdirSync(path.join(repo, "docs/assets"), { recursive: true });
fs.writeFileSync(path.join(repo, "docs/assets/polyhaven-shortlist.csv"), csv);
console.log(`${out.length - 1} rows -> docs/assets/polyhaven-shortlist.csv`);
