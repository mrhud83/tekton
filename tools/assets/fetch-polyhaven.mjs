#!/usr/bin/env node
// Downloads Poly Haven files (CC0) through its documented API into the external asset cache, with
// evidence. Never into git.
//
//   node tools/assets/fetch-polyhaven.mjs <id> [<id>...] [--res 1k] [--maps Diffuse,nor_gl,Rough,AO,Displacement,arm] [--offline]
//
// Textures: the listed maps as JPG (PNG for normals/displacement when JPG is absent). Models: the
// glTF with its textures. HDRIs: the HDR file. Layout:
//   $TEKTON_ASSET_CACHE/polyhaven/<id>/<res>/...     the files untouched, as served
//   $TEKTON_ASSET_CACHE/polyhaven/<id>/evidence.json  info + files listing, URLs, sizes, md5 and sha256, date
// Each file is checked against Poly Haven's own md5 and byte count and its signature (JPG, PNG, EXR,
// HDR, glTF JSON, bin); an HTML page or a short file is rejected. Unchanged files are skipped.
import fs from "node:fs";
import path from "node:path";
import os from "node:os";
import crypto from "node:crypto";

const API = "https://api.polyhaven.com", UA = { "User-Agent": "tekton-asset-tools" };
const args = process.argv.slice(2), ids = [], opt = { res: "1k", maps: "Diffuse,nor_gl,Rough,AO,Displacement,arm" };
for (let i = 0; i < args.length; i++) { if (args[i].startsWith("--")) { const k = args[i].slice(2); opt[k] = args[i + 1] && !args[i + 1].startsWith("--") ? args[++i] : true; } else ids.push(args[i]); }
const ROOT = path.join(process.env.TEKTON_ASSET_CACHE || path.join(os.homedir(), "tekton-asset-cache"), "polyhaven");

const sig = (b) => b[0] === 0xff && b[1] === 0xd8 ? "jpg" : b[0] === 0x89 && b[1] === 0x50 ? "png" : b.readUInt32LE(0) === 20000630 ? "exr"
  : b.subarray(0, 10).toString() === "#?RADIANCE" ? "hdr" : /^\s*[{[]/.test(b.subarray(0, 16).toString()) ? "json" : /^\s*</.test(b.subarray(0, 16).toString()) ? "html" : "bin";
const md5 = (b) => crypto.createHash("md5").update(b).digest("hex"), sha = (b) => crypto.createHash("sha256").update(b).digest("hex");
async function json(url) {
  const res = await fetch(url, { headers: UA });
  if (!res.ok || !/json/.test(res.headers.get("content-type") || "")) throw new Error(`${url}: ${res.status}`);
  return res.json();
}
async function grab(entry, rel, dir) {
  const file = path.join(dir, rel);
  if (fs.existsSync(file)) { const b = fs.readFileSync(file); if (md5(b) === entry.md5) return { rel, url: entry.url, bytes: b.length, md5: entry.md5, sha256: sha(b), kind: sig(b), skipped: true }; }
  if (opt.offline) throw new Error(`offline and not cached: ${rel}`);
  const res = await fetch(entry.url, { headers: UA });
  if (!res.ok) throw new Error(`${entry.url}: ${res.status}`);
  const b = Buffer.from(await res.arrayBuffer()), kind = sig(b);
  if (kind === "html") throw new Error(`${entry.url}: got an HTML page`);
  if (b.length !== entry.size || md5(b) !== entry.md5) throw new Error(`${entry.url}: size or md5 mismatch (${b.length} vs ${entry.size})`);
  fs.mkdirSync(path.dirname(file), { recursive: true });
  fs.writeFileSync(file, b);
  return { rel, url: entry.url, bytes: b.length, md5: entry.md5, sha256: sha(b), kind };
}

for (const id of ids) {
  const dir = path.join(ROOT, id), evFile = path.join(dir, "evidence.json");
  let info, files;
  if (opt.offline) ({ info, files } = JSON.parse(fs.readFileSync(evFile, "utf8")));
  else { info = await json(`${API}/info/${id}`); files = await json(`${API}/files/${id}`); }
  const res = String(opt.res), got = [];
  if (info.type === 0) {                                     // hdri
    const e = files.hdri?.[res]?.hdr; if (!e) throw new Error(`${id}: no ${res} hdr`);
    got.push(await grab(e, `${res}/${id}_${res}.hdr`, dir));
  } else if (info.type === 1) {                              // texture
    for (const m of String(opt.maps).split(",")) {
      const v = files[m]?.[res]; if (!v) continue;
      const e = v.jpg || v.png || v.exr; const ext = v.jpg ? "jpg" : v.png ? "png" : "exr";
      got.push(await grab(e, `${res}/${path.basename(new URL(e.url).pathname) || `${m}.${ext}`}`, dir));
    }
  } else {                                                   // model
    const g = files.gltf?.[res]?.gltf; if (!g) throw new Error(`${id}: no ${res} gltf`);
    got.push(await grab(g, `${res}/${id}_${res}.gltf`, dir));
    for (const [rel, e] of Object.entries(g.include || {})) got.push(await grab(e, `${res}/${rel}`, dir));
    // the glTF leaves out the cut-out of leaves and twigs: fetch it beside the other maps
    for (const [k, v] of Object.entries(files)) if (/alpha$/i.test(k) && v[res]?.png) got.push(await grab(v[res].png, `${res}/textures/${path.basename(new URL(v[res].png.url).pathname)}`, dir));
  }
  const evidence = {
    source: "Poly Haven", id, page: `https://polyhaven.com/a/${id}`, api: [`${API}/info/${id}`, `${API}/files/${id}`],
    license: "CC0 1.0 (Poly Haven states all assets are CC0: https://polyhaven.com/license; recheck before release)",
    authors: info.authors, name: info.name, files_hash: info.files_hash, dimensions_mm: info.dimensions, accessed: new Date().toISOString().slice(0, 10),
    downloaded: got.map(({ skipped, ...g }) => g), info, files,
  };
  fs.mkdirSync(dir, { recursive: true });
  fs.writeFileSync(evFile, JSON.stringify(evidence, null, 1));
  console.log(`${id}: ${got.length} files, ${(got.reduce((s, g) => s + g.bytes, 0) / 1048576).toFixed(1)} MiB${got.every((g) => g.skipped) ? " (cached)" : ""}`);
}
