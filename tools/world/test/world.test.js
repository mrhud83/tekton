// Checks on the world tool, run offline from the Old Town sample's cached map bytes.
// These check the data, not the look: the look is judged by frames.
import { test } from "node:test";
import assert from "node:assert/strict";
import path from "node:path";
import fs from "node:fs";
import os from "node:os";
import { execFileSync, spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";
import { makeWorld } from "../src/world.js";
import { cachedFetch } from "../src/cache.js";
import { roleOf } from "../src/uses.js";

const here = path.dirname(fileURLToPath(import.meta.url));
const repo = path.resolve(here, "../../..");
const CACHE = path.join(repo, "samples/old-town/cache");
const OLD_TOWN = { lat: 38.8048, lng: -77.0469 };
const build = () => makeWorld(OLD_TOWN, { fetchFn: cachedFetch(CACHE, { offline: true }) });

test("roles follow the Tekton rules", () => {
  assert.equal(roleOf("worship", 10, 8), "sanctuary");
  assert.equal(roleOf("infirmary", 10, 8), "asclepeion");
  assert.equal(roleOf("market", 10, 8), "agora");
  assert.equal(roleOf(undefined, 50, 8), "stoa");
  assert.equal(roleOf(undefined, 12, 7), "house");
});

test("Old Town builds offline, the same every time", async () => {
  const a = await build(), b = await build();
  assert.equal(JSON.stringify(a.manifest), JSON.stringify(b.manifest));
  assert.deepEqual([...a.chunks.keys()], [...b.chunks.keys()]);
  for (const [k, c] of a.chunks) assert.equal(JSON.stringify(c), JSON.stringify(b.chunks.get(k)));
});

test("every building is kept once, inside its chunk, with a unique id", async () => {
  const w = await build();
  const ids = new Set();
  let n = 0;
  for (const c of w.chunks.values()) for (const b of c.buildings || []) {
    n++;
    assert.ok(!ids.has(b.id), `duplicate id ${b.id}`); ids.add(b.id);
    const cx = b.ring.reduce((s, p) => s + p[0], 0) / b.ring.length, cy = b.ring.reduce((s, p) => s + p[1], 0) / b.ring.length;
    assert.ok(cx >= c.box[0] - 1e-6 && cx <= c.box[2] + 1e-6 && cy >= c.box[1] - 1e-6 && cy <= c.box[3] + 1e-6, `${b.id} outside its chunk`);
    assert.ok(b.h > 0 && b.ring.length >= 3);
  }
  // Layr's own Old Town scene, from the same map, has 1332 footprints
  assert.ok(n > 1200 && n < 1500, `buildings: ${n}`);
});

test("street pieces stay inside their chunk", async () => {
  const w = await build();
  for (const c of w.chunks.values()) for (const s of c.streets || []) for (const [x, y] of s.line) {
    assert.ok(x >= c.box[0] - 0.01 && x <= c.box[2] + 0.01 && y >= c.box[1] - 0.01 && y <= c.box[3] + 0.01);
  }
});

test("heights are real ground, not flat or spiked", async () => {
  const w = await build();
  assert.ok(w.height, "no heights");
  const d = w.height.d, max = Math.max(...d) * w.height.q;
  assert.equal(d.length, w.height.n * w.height.n);
  assert.ok(max > 2 && max < 80, `relief ${max} m`);
});

test("the tool refuses to write anything but Old Town into the public repo", () => {
  const cli = path.join(repo, "tools/world/cli.mjs");
  const r = spawnSync(process.execPath, [cli, "--at", "40.0,-75.0", "--out", path.join(repo, "samples"), "--offline"], { encoding: "utf8" });
  assert.equal(r.status, 2);
  assert.match(r.stderr, /Refusing/);
  assert.ok(!fs.existsSync(path.join(repo, "samples/home")));
});

test("the CLI writes a manifest whose chunk list matches the files", () => {
  const out = fs.mkdtempSync(path.join(os.tmpdir(), "tekton-"));
  fs.cpSync(CACHE, path.join(out, "t", "cache"), { recursive: true });
  execFileSync(process.execPath, [path.join(repo, "tools/world/cli.mjs"), "--at", "38.8048,-77.0469", "--name", "t", "--out", out, "--offline"]);
  const m = JSON.parse(fs.readFileSync(path.join(out, "t/world.json"), "utf8"));
  assert.equal(m.format, "tekton-world");
  for (const c of m.chunks) assert.ok(fs.existsSync(path.join(out, "t", c.file)), c.file);
  assert.equal(fs.readdirSync(path.join(out, "t/chunks")).length, m.chunks.length);
  fs.rmSync(out, { recursive: true, force: true });
});
