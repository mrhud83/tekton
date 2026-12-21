#!/usr/bin/env node
// Make a Tekton world for a point on the map.
//
//   node cli.mjs --at <lat>,<lng> [--name home] [--half 400] [--chunk 100] [--out ../../private] [--offline]
//
// Takes a latitude and longitude, never an address: no address is sent to a search service.
// Map tiles and height tiles are fetched once and kept in <out>/<name>/cache, so later runs are
// offline and give the same world. By default everything goes to the repo's private/ folder,
// which git ignores: the owner's home stays on the machine. Only the public Old Town sample
// belongs in samples/ (npm run sample).
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { makeWorld } from "./src/world.js";
import { cachedFetch } from "./src/cache.js";

const here = path.dirname(fileURLToPath(import.meta.url));
const repo = path.resolve(here, "../..");
const args = process.argv.slice(2), opt = {};
for (let i = 0; i < args.length; i++) {
  const a = args[i];
  if (!a.startsWith("--")) continue;
  const next = args[i + 1];
  if (next === undefined || next.startsWith("--")) opt[a.slice(2)] = true; else { opt[a.slice(2)] = next; i++; }
}
const m = String(opt.at || "").match(/^\s*(-?\d+(?:\.\d+)?)\s*,\s*(-?\d+(?:\.\d+)?)\s*$/);
if (!m) { console.error("usage: node cli.mjs --at <lat>,<lng> [--name home] [--half 400] [--chunk 100] [--out dir] [--offline]"); process.exit(2); }
const at = { lat: +m[1], lng: +m[2] };
const name = String(opt.name || "home").replace(/[^\w-]/g, "");
const out = path.resolve(opt.out ? String(opt.out) : path.join(repo, "private"), name);

// Anything written inside the repo but outside private/ must be the public Old Town sample.
const OLD_TOWN = { lat: 38.8048, lng: -77.0469 };
const inRepo = out.startsWith(repo + path.sep), inPrivate = out.startsWith(path.join(repo, "private") + path.sep);
const isOldTown = Math.abs(at.lat - OLD_TOWN.lat) < 0.01 && Math.abs(at.lng - OLD_TOWN.lng) < 0.01;
if (inRepo && !inPrivate && !isOldTown) {
  console.error("Refusing to write a world for this point into the public repo. Use the default (private/) or a folder outside the repo.");
  process.exit(2);
}

const fetchFn = cachedFetch(path.join(out, "cache"), { offline: !!opt.offline });
const t0 = Date.now();
const world = await makeWorld(at, { half: +opt.half || 400, chunk: +opt.chunk || 100, fetchFn, say: (s) => console.log("·", s) });
fs.rmSync(path.join(out, "chunks"), { recursive: true, force: true });
fs.mkdirSync(path.join(out, "chunks"), { recursive: true });
fs.writeFileSync(path.join(out, "world.json"), JSON.stringify(world.manifest, null, 1));
if (world.height) fs.writeFileSync(path.join(out, "height.json"), JSON.stringify(world.height));
let bytes = 0;
for (const [n, c] of world.chunks) { const s = JSON.stringify(c); bytes += s.length; fs.writeFileSync(path.join(out, "chunks", `${n}.json`), s); }
const total = (k) => world.manifest.chunks.reduce((s, c) => s + (c.count[k] || 0), 0);
console.log(`${world.chunks.size} chunks, ${(bytes / 1024).toFixed(0)} KB; buildings ${total("buildings")}, streets ${total("streets")}, trees ${total("trees")}, lots ${total("lots")}; regions ${world.manifest.regions.length}; heights ${world.height ? "yes" : "flat"}; roles`, world.manifest.roles, `(${Date.now() - t0} ms)`);
console.log("written to", out);
