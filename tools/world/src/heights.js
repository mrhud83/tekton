// Ground heights around a point, from Terrarium elevation tiles (Mapzen / USGS and others, on AWS
// open data). Ported from Layr (games/world/src/place.js); PNGs are decoded here, with no canvas,
// so nothing colour-manages them (one step of red is 256 m of height).
import { inflateSync } from "node:zlib";

const TERRARIUM = "https://s3.amazonaws.com/elevation-tiles-prod/terrarium";
const R = 6371000, D2R = Math.PI / 180;

/// Ground heights in the scene's format ({ n, step, min, q, d }), from Terrarium tiles decoded on
/// here. Returns null if they cannot be read.
export async function heights(origin, half, fetchFn = fetch, step = 8) {
  const z = 15, S = 256 * 2 ** z;
  const kx = R * D2R * Math.cos(origin.lat * D2R), ky = R * D2R;
  const px = (lng) => ((lng + 180) / 360) * S;
  const py = (lat) => ((1 - Math.log(Math.tan(lat * D2R) + 1 / Math.cos(lat * D2R)) / Math.PI) / 2) * S;
  const x0 = px(origin.lng - half / kx), x1 = px(origin.lng + half / kx), y0 = py(origin.lat + half / ky), y1 = py(origin.lat - half / ky);
  const tx0 = Math.floor(x0 / 256), tx1 = Math.floor(x1 / 256), ty0 = Math.floor(y0 / 256), ty1 = Math.floor(y1 / 256);
  const W = (tx1 - tx0 + 1) * 256, Hh = (ty1 - ty0 + 1) * 256;
  // Decoded in script: a canvas would let a browser colour-manage them
  // (Safari on iPhone does), and one step of red is 256 m of height - spikes everywhere.
  const data = new Uint8Array(W * Hh * 4);
  const jobs = [];
  for (let tx = tx0; tx <= tx1; tx++) for (let ty = ty0; ty <= ty1; ty++) jobs.push((async () => {
    const res = await fetchFn(`${TERRARIUM}/${z}/${tx}/${ty}.png`, { mode: "cors" });
    if (!res.ok) throw new Error(`heights: ${res.status}`);
    const img = await decodePng(new Uint8Array(await res.arrayBuffer()));
    const ox = (tx - tx0) * 256, oy = (ty - ty0) * 256;
    for (let y = 0; y < 256; y++) data.set(img.subarray(y * 256 * 4, (y + 1) * 256 * 4), ((oy + y) * W + ox) * 4);
  })());
  try { await Promise.all(jobs); } catch { return null; }
  const at = (i, j) => { const o = (Math.min(Hh - 1, Math.max(0, j)) * W + Math.min(W - 1, Math.max(0, i))) * 4; return data[o] * 256 + data[o + 1] + data[o + 2] / 256 - 32768; };
  const n = Math.floor((2 * half) / step) + 1, hs = new Array(n * n);
  for (let j = 0; j < n; j++) for (let i = 0; i < n; i++) {
    const x = -half + i * step, y = -half + j * step;
    const fx = px(origin.lng + x / kx) - tx0 * 256, fy = py(origin.lat + y / ky) - ty0 * 256;
    const a = Math.floor(fx), b = Math.floor(fy), u = fx - a, v = fy - b;
    hs[j * n + i] = (at(a, b) * (1 - u) + at(a + 1, b) * u) * (1 - v) + (at(a, b + 1) * (1 - u) + at(a + 1, b + 1) * u) * v;
  }
  // Any lone spike or pit left (a bad pixel in the source) is pulled to its neighbours' median.
  despike(hs, n);
  // Sea and holes in the data come back far below zero: hold them to the lowest real ground.
  const real = hs.filter((h) => h > -100);
  if (!real.length) return null;
  const floor = Math.min(...real);
  for (let k = 0; k < hs.length; k++) if (hs[k] < floor) hs[k] = floor;
  const lo = floor, q = 0.1;
  return { n, step, min: Math.round(lo * 10) / 10, q, d: hs.map((h) => Math.round((h - lo) / q)) };
}

/// A 256x256 PNG as RGBA bytes, decoded in script (no canvas, so no colour management).
export async function decodePng(buf) {
  const u32 = (o) => ((buf[o] << 24) | (buf[o + 1] << 16) | (buf[o + 2] << 8) | buf[o + 3]) >>> 0;
  let o = 8, w = 0, h = 0, depth = 0, ctype = 0, pal = null, trns = null;
  const idat = [];
  while (o < buf.length) {
    const len = u32(o), type = String.fromCharCode(buf[o + 4], buf[o + 5], buf[o + 6], buf[o + 7]), d = buf.subarray(o + 8, o + 8 + len);
    if (type === "IHDR") { w = u32(o + 8); h = u32(o + 12); depth = d[8]; ctype = d[9]; if (d[12]) throw new Error("png: interlaced"); }
    else if (type === "PLTE") pal = d;
    else if (type === "tRNS") trns = d;
    else if (type === "IDAT") idat.push(d);
    else if (type === "IEND") break;
    o += 12 + len;
  }
  if (depth !== 8) throw new Error("png: depth " + depth);
  const total = idat.reduce((n, c) => n + c.length, 0), z = new Uint8Array(total);
  let p = 0; for (const c of idat) { z.set(c, p); p += c.length; }
  const raw = await inflate(z);
  const ch = { 0: 1, 2: 3, 3: 1, 4: 2, 6: 4 }[ctype], bpp = ch, stride = w * bpp;
  const out = new Uint8Array(w * h * 4), cur = new Uint8Array(stride), prev = new Uint8Array(stride);
  for (let y = 0, r = 0; y < h; y++) {
    const f = raw[r++];
    for (let x = 0; x < stride; x++) {
      const a = x >= bpp ? cur[x - bpp] : 0, b = prev[x], c = x >= bpp ? prev[x - bpp] : 0;
      let v = raw[r++];
      if (f === 1) v += a; else if (f === 2) v += b; else if (f === 3) v += (a + b) >> 1;
      else if (f === 4) { const pp = a + b - c, pa = Math.abs(pp - a), pb = Math.abs(pp - b), pc = Math.abs(pp - c); v += pa <= pb && pa <= pc ? a : pb <= pc ? b : c; }
      cur[x] = v & 255;
    }
    for (let x = 0; x < w; x++) {
      const q = (y * w + x) * 4, s = x * bpp;
      if (ctype === 2 || ctype === 6) { out[q] = cur[s]; out[q + 1] = cur[s + 1]; out[q + 2] = cur[s + 2]; out[q + 3] = ctype === 6 ? cur[s + 3] : 255; }
      else if (ctype === 3) { const i = cur[s]; out[q] = pal[i * 3]; out[q + 1] = pal[i * 3 + 1]; out[q + 2] = pal[i * 3 + 2]; out[q + 3] = trns && i < trns.length ? trns[i] : 255; }
      else { out[q] = out[q + 1] = out[q + 2] = cur[s]; out[q + 3] = ctype === 4 ? cur[s + 1] : 255; }
    }
    prev.set(cur);
  }
  return out;
}

async function inflate(z) { return new Uint8Array(inflateSync(z)); }

function despike(hs, n) {
  const src = hs.slice();
  for (let j = 0; j < n; j++) for (let i = 0; i < n; i++) {
    const nb = [];
    for (let dj = -1; dj <= 1; dj++) for (let di = -1; di <= 1; di++) {
      if (!di && !dj) continue;
      const a = i + di, b = j + dj;
      if (a >= 0 && b >= 0 && a < n && b < n) nb.push(src[b * n + a]);
    }
    nb.sort((x, y) => x - y);
    const med = nb[nb.length >> 1];
    if (Math.abs(src[j * n + i] - med) > 15) hs[j * n + i] = med;
  }
}
