#!/usr/bin/env node
// Builds the asset ledger and the coverage report from real evidence in the asset cache.
//
//   node tools/assets/report.mjs
//
// docs/assets/ledger.csv    one row per candidate or delivered file set, Manifest.csv columns.
//   Poly Haven rows come from $TEKTON_ASSET_CACHE/polyhaven/<id>/evidence.json (downloaded, then
//   inspected once the file signature and pixel size are read back). Restricted leads (Fab/Quixel
//   in docs/art-brief/Candidates.md) are listed as blocked with the reason and an alternative.
//   docs/assets/blocked.csv, if present, adds or overrides hand-written rows (same columns).
// docs/assets/COVERAGE.md   every Sourcing.csv row -> its candidates, chosen files or the gap.
// Only metadata goes into git: no source files, no credentials.
import fs from "node:fs";
import path from "node:path";
import os from "node:os";
import { fileURLToPath } from "node:url";

const here = path.dirname(fileURLToPath(import.meta.url));
const repo = path.resolve(here, "../..");
const CACHE = path.join(process.env.TEKTON_ASSET_CACHE || path.join(os.homedir(), "tekton-asset-cache"), "polyhaven");

const parseCsv = (text) => {
  const rows = []; let row = [], cur = "", q = false;
  for (let i = 0; i < text.length; i++) {
    const c = text[i];
    if (q) { if (c === '"' && text[i + 1] === '"') { cur += '"'; i++; } else if (c === '"') q = false; else cur += c; }
    else if (c === '"') q = true; else if (c === ",") { row.push(cur); cur = ""; } else if (c === "\n") { row.push(cur); rows.push(row); row = []; cur = ""; } else if (c !== "\r") cur += c;
  }
  if (cur || row.length) { row.push(cur); rows.push(row); }
  const [head, ...body] = rows;
  return body.filter((r) => r.length > 1).map((r) => Object.fromEntries(head.map((h, i) => [h, r[i] ?? ""])));
};
const toCsv = (cols, rows) => [cols.join(","), ...rows.map((r) => cols.map((c) => { const v = String(r[c] ?? ""); return /[",\n]/.test(v) ? `"${v.replace(/"/g, '""')}"` : v; }).join(","))].join("\n") + "\n";

/// Width and height read from a JPG or PNG's own header.
function pixelSize(file) {
  const b = fs.readFileSync(file);
  if (b[0] === 0x89 && b[1] === 0x50) return [b.readUInt32BE(16), b.readUInt32BE(20)];
  if (b[0] === 0xff && b[1] === 0xd8) {
    for (let o = 2; o < b.length;) {
      if (b[o] !== 0xff) { o++; continue; }
      const m = b[o + 1], len = b.readUInt16BE(o + 2);
      if (m >= 0xc0 && m <= 0xcf && m !== 0xc4 && m !== 0xc8 && m !== 0xcc) return [b.readUInt16BE(o + 7), b.readUInt16BE(o + 5)];
      o += 2 + len;
    }
  }
  return null;
}

const COLS = parseCsv(fs.readFileSync(path.join(repo, "docs/art-brief/Manifest.csv"), "utf8") + "\nx").length ? fs.readFileSync(path.join(repo, "docs/art-brief/Manifest.csv"), "utf8").trim().split(",") : [];
const shortlist = parseCsv(fs.readFileSync(path.join(repo, "docs/assets/polyhaven-shortlist.csv"), "utf8"));
const classesOf = new Map();
for (const r of shortlist) if (r.id) classesOf.set(r.id, [...(classesOf.get(r.id) || []), r.class]);

const ledger = [];
// ---- Poly Haven: what is actually in the cache ----
for (const id of fs.existsSync(CACHE) ? fs.readdirSync(CACHE).sort() : []) {
  const ev = path.join(CACHE, id, "evidence.json");
  if (!fs.existsSync(ev)) continue;
  const e = JSON.parse(fs.readFileSync(ev, "utf8"));
  const sizes = [], bad = [];
  for (const d of e.downloaded) {
    const f = path.join(CACHE, id, d.rel);
    if (!fs.existsSync(f)) { bad.push(`${d.rel} missing`); continue; }
    if (d.kind === "jpg" || d.kind === "png") { const s = pixelSize(f); if (s) sizes.push(s.join("x")); else bad.push(`${d.rel} unreadable`); }
  }
  ledger.push({
    id: `ph:${id}`, category: (classesOf.get(id) || []).join("|"), status: bad.length ? "rejected" : sizes.length ? "inspected" : "downloaded",
    source_title: e.name, author: Object.keys(e.authors || {}).join("|"), source_url: e.page, license: "CC0-1.0",
    license_evidence: "Poly Haven API info + https://polyhaven.com/license (page not reachable from the build container; recheck)", access_date: e.accessed,
    ai_use_review: "CC0: no restriction", public_repo_review: "CC0: allowed (we commit metadata only)", web_distribution_review: "CC0: allowed",
    attribution: "not required (CC0); credit Poly Haven and author", source_format: [...new Set(e.downloaded.map((d) => d.kind))].join("|"),
    source_path: `$TEKTON_ASSET_CACHE/polyhaven/${id}`, sha256: e.downloaded.map((d) => `${path.basename(d.rel)}:${d.sha256.slice(0, 16)}`).join(" "),
    source_bytes: e.downloaded.reduce((s, d) => s + d.bytes, 0), physical_size_m: (e.dimensions_mm || []).map((v) => v / 1000).join("x"),
    texture_resolution: [...new Set(sizes)].join("|"), notes: bad.join("; ") || `maps: ${e.downloaded.map((d) => d.rel.split("/").pop().replace(id + "_", "")).join(" ")}`,
  });
}
// ---- leads that this build cannot take ----
const BLOCKED = [
  ["fab:e55754f9", "rock|stones", "Quixel Limestone Rocks (open scan)", "https://www.fab.com/listings/e55754f9-21fa-4cba-865b-d9a101df1c89"],
  ["fab:617f9045", "rock|cliff", "Alternate limestone (Fab)", "https://www.fab.com/listings/617f9045-57f1-4b7c-bb55-cdfc0389b6cd"],
  ["fab:dc22ec1b", "plaster", "Rough Plaster Wall (Fab)", "https://www.fab.com/listings/dc22ec1b-5c92-4c03-9757-b6d933b81baa"],
  ["fab:bfc33074", "plaster", "Plaster Wall (Fab)", "https://www.fab.com/listings/bfc33074-f69b-4096-8d03-04d4af159622"],
  ["fab:1eebe9a1", "olive", "Ancient Leaning Olive Tree (Fab)", "https://www.fab.com/listings/1eebe9a1-6f94-4de9-a4c3-63509ba9ef18"],
];
for (const [id, category, title, url] of BLOCKED) ledger.push({
  id, category, status: "blocked", source_title: title, source_url: url, license: "Fab Standard/Personal licence (terms not yet read: fab.com unreachable from this container)",
  public_repo_review: "not CC0: source files must never enter the public repo", web_distribution_review: "unknown until terms read",
  ai_use_review: "do not send restricted files to AI tools", source_format: "wanted: FBX/GLB + 2K PBR maps",
  blocker: "fab.com not reachable here; download needs the owner's Epic account and acceptance of the Fab EULA (not done on the owner's behalf)",
  alternative: category.includes("olive") ? "original sculpted olive in Blender (no CC0 olive on Poly Haven)" : "Poly Haven CC0 scans in this ledger",
  notes: "Manual route: owner downloads to $TEKTON_ASSET_CACHE/fab/<listing-id>/ and runs node tools/assets/report.mjs",
});
const extra = path.join(repo, "docs/assets/blocked.csv");
if (fs.existsSync(extra)) for (const r of parseCsv(fs.readFileSync(extra, "utf8"))) { const i = ledger.findIndex((l) => l.id === r.id); if (i >= 0) ledger[i] = { ...ledger[i], ...r }; else ledger.push(r); }
fs.writeFileSync(path.join(repo, "docs/assets/ledger.csv"), toCsv(COLS, ledger));

// ---- coverage ----
const sourcing = parseCsv(fs.readFileSync(path.join(repo, "docs/art-brief/Sourcing.csv"), "utf8"));
const chosenFile = path.join(repo, "docs/assets/chosen.csv");   // class,id,role (written once a family is picked)
const chosen = fs.existsSync(chosenFile) ? parseCsv(fs.readFileSync(chosenFile, "utf8")) : [];
let md = "# Asset coverage\n\nGenerated by `node tools/assets/report.mjs`. One row per line of `docs/art-brief/Sourcing.csv`. Status words are the ledger's: candidate, blocked, downloaded, inspected (signature and size read back), chosen.\n\n| Class | Goal | Poly Haven candidates in cache | Chosen | Blocked leads | Gap / plan |\n|---|---|---|---|---|---|\n";
for (const s of sourcing) {
  const inCache = ledger.filter((l) => l.id.startsWith("ph:") && l.category.split("|").includes(s.class) && l.status === "inspected").map((l) => l.id.slice(3));
  const listed = shortlist.filter((r) => r.class === s.class && r.id).map((r) => r.id);
  const blk = ledger.filter((l) => l.status === "blocked" && l.category.split("|").includes(s.class)).map((l) => l.source_title);
  const pick = chosen.filter((c) => c.class === s.class).map((c) => `${c.id} (${c.role})`);
  const gap = pick.length ? "" : inCache.length ? "pick pending (Fable review)" : listed.length ? "models listed, not downloaded yet" : "no CC0 match: author custom or source elsewhere";
  md += `| ${s.class} | ${s.goal} | ${inCache.length ? `${inCache.length}: ${inCache.slice(0, 4).join(", ")}${inCache.length > 4 ? "…" : ""}` : listed.length ? `listed: ${listed.slice(0, 3).join(", ")}` : "none"} | ${pick.join(", ") || "-"} | ${blk.join("; ") || "-"} | ${gap} |\n`;
}
fs.writeFileSync(path.join(repo, "docs/assets/COVERAGE.md"), md);
console.log(`ledger: ${ledger.length} rows (${ledger.filter((l) => l.status === "inspected").length} inspected, ${ledger.filter((l) => l.status === "blocked").length} blocked) -> docs/assets/ledger.csv, COVERAGE.md`);
