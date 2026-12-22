// The sky view's fixed frames: five views at four hours, and what a frame costs.
//   node tools/zoom/skyshoot.js <out dir> [--hours dawn,noon,twilight,night or numbers] [--views phone,wide,mid,low,foothill,z0.78] [--scale 1] [--sheet file.jpg]
// Playwright's chromium; without a graphics card it draws in software, which says nothing about speed.
const path = require('path'), fs = require('fs'), http = require('http'); let pw; try { pw = require('playwright'); } catch { pw = require('/opt/node-tools/node_modules/playwright'); }
const VIEWS = { phone: [390, 844, 620], wide: [1280, 720, 560], mid: [390, 844, 250], low: [390, 844, 95], foothill: [1280, 720, 5200] };      // width, height, metres across the short side
const HOURS = { dawn: 7.75, noon: 12.5, twilight: 18.55, night: 23 };
(async () => {
  const a = process.argv.slice(2), out = a.shift(), opt = k => { const i = a.indexOf('--' + k); return i >= 0 ? a[i + 1] : null; };
  const hours = (opt('hours') || Object.keys(HOURS).join(',')).split(',').map(h => [h, HOURS[h] ?? +h]), views = (opt('views') || Object.keys(VIEWS).join(',')).split(','), scale = +(opt('scale') || 1), t = +(opt('time') || 40);
  fs.mkdirSync(out, { recursive: true });
  const b = await pw.chromium.launch({ args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] }), p = await b.newPage({ viewport: { width: 390, height: 844 }, deviceScaleFactor: 1 });
  p.on('console', m => (m.type() === 'error' || m.text().startsWith('sky:')) && console.log('page:', m.text())); p.on('pageerror', e => console.log('page error:', e.message));
  const kind = { '.html': 'text/html', '.js': 'text/javascript', '.jpg': 'image/jpeg' }, server = http.createServer((q, r) => { const f = path.join(__dirname, path.normalize(decodeURIComponent(q.url.split('?')[0]))); fs.readFile(f, (e, d) => { r.writeHead(e ? 404 : 200, { 'content-type': kind[path.extname(f)] || 'application/octet-stream' }); r.end(d); }); }); await new Promise(o => server.listen(0, '127.0.0.1', o));
  const t0 = Date.now(); await p.goto(`http://127.0.0.1:${server.address().port}/index.html?still&dpr=1`); await p.waitForFunction(() => window.READY || window.FAILED, null, { timeout: 240000 }); const f = await p.evaluate(() => window.FAILED); if (f) throw new Error(f); console.log('opened in', ((Date.now() - t0) / 1000).toFixed(1), 's');
  for (const v of views) { const [w, h, across] = VIEWS[v] || [390, 844, -v.slice(1)];      // a view named z0.78 is that point of the climb, upright await p.setViewportSize({ width: Math.round(w * scale), height: Math.round(h * scale) });
    for (const [name, hour] of hours) { const r = await p.evaluate(([across, hour, t]) => { const T = window.TEKTON_ZOOM; T.draw(0); if (window.TEKTON_LIGHT) window.TEKTON_LIGHT.jump(hour); const z = across < 0 ? -across : T.zoom().zFor(across), s = T.draw(z, t); T.finish(); return { z, across: s.across, tris: T.tris(), calls: T.calls(), MB: Math.round(T.memory() / 1e6) }; }, [across, hour, t]);
      await p.screenshot({ path: path.join(out, `${v}-${name}.png`) }); console.log(v, name, 'z', r.z.toFixed(3), Math.round(r.tris / 1000) + 'k triangles,', r.calls, 'calls,', r.MB, 'MB'); } }
  await b.close(); server.close();
  const sheet = opt('sheet'); if (sheet) require('child_process').execFileSync('python3', [path.join(__dirname, 'sheet.py'), out, sheet, hours.map(h => h[0]).join(','), views.join(',')], { stdio: 'inherit' });
})().catch(e => { console.error(e); process.exit(1); });
