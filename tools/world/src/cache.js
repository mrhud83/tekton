// A fetch that keeps every answer on disk, so a place is downloaded once and every later run (and
// every test) builds from the same bytes, offline. Keyed by a hash of the URL.
import fs from "node:fs";
import path from "node:path";
import crypto from "node:crypto";

export function cachedFetch(dir, { offline = false, fetchFn = globalThis.fetch } = {}) {
  fs.mkdirSync(dir, { recursive: true });
  return async (url, opts) => {
    const key = crypto.createHash("sha256").update(String(url)).digest("hex").slice(0, 32);
    const file = path.join(dir, key), meta = file + ".status";
    if (fs.existsSync(meta)) {
      const status = +fs.readFileSync(meta, "utf8");
      const body = fs.existsSync(file) ? fs.readFileSync(file) : Buffer.alloc(0);
      return new Response(status === 204 ? null : body, { status });
    }
    if (offline) throw new Error(`not in the cache (offline): ${url}`);
    const res = await fetchFn(url, opts);
    if (res.ok || res.status === 204 || res.status === 404) {
      const body = Buffer.from(await res.arrayBuffer());
      fs.writeFileSync(file, body);
      fs.writeFileSync(meta, String(res.status));
      return new Response(res.status === 204 ? null : body, { status: res.status });
    }
    return res;
  };
}
