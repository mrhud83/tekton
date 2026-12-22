// The sky view's fixed frames: five views at four hours, and what a frame costs.
//   node tools/zoom/skyshoot.js <out dir> [--hours 6.4,12.5,19.3,23] [--views phone,wide,mid,low,foothill] [--scale 1] [--sheet file.jpg] [--cost]
// Playwright's chromium; without a graphics card it draws in software, which says nothing about speed.
const path = require('path'), fs = require('fs'); let pw; try { pw = require('playwright'); } catch { pw = require('/opt/node-tools/node_modules/playwright'); }
const VIEWS = { phone: [390, 844, 620], wide: [1280, 720, 560], mid: [390, 844, 250], low: [390, 844, 95], foothill: [1280, 720, 5200] };      // width, height, metres across the short side
const HOURS = { dawn: 6.4, noon: 12.5, twilight: 19.3, night: 23 };
(async () => {
  const a = process.argv.slice(2), out = a.shift(), opt = k => { const i = a.indexOf('--' + k); return i >= 0 ? a[i + 1] : null; };
  const hours = (opt('hours') || Object.keys(HOURS).join(',')).split(',').map(h => [h, HOURS[h] ?? +h]), views = (opt('views') || Object.keys(VIEWS).join(',')).split(','), scale = +(opt('scale') || 1), t = +(opt('time') || 40);
  fs.mkdirSync(out, { recursive: true });
  const b = await pw.chromium.launch({ args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] }), p = await b.newPage({ viewport: { width: 390, height: 844 }, deviceScaleFactor: 1 });
  p.on('console', m => (m.type() === 'error' || m.text().startsWith('sky:')) && console.log('page:', m.text())); p.on('pageerror', e => console.log('page error:', e.message));
  const t0 = Date.now(); await p.goto('file://' + path.join(__dirname, 'index.html') + '?still&dpr=1'); await p.waitForFunction(() => window.READY || window.FAILED, null, { timeout: 240000 }); const f = await p.evaluate(() => window.FAILED); if (f) throw new Error(f); console.log('opened in', ((Date.now() - t0) / 1000).toFixed(1), 's');
  for (const v of views) { const [w, h, across] = VIEWS[v]; await p.setViewportSize({ width: Math.round(w * scale), height: Math.round(h * scale) });
    for (const [name, hour] of hours) { const r = await p.evaluate(([across, hour, t]) => { const T = window.TEKTON_ZOOM; T.draw(0); if (window.TEKTON_LIGHT) window.TEKTON_LIGHT.jump(hour); const z = T.zoom().zFor(across), s = T.draw(z, t); T.finish(); return { z, across: s.across, tris: T.tris(), cost: window.TEKTON_SKY && window.TEKTON_SKY.cost ? window.TEKTON_SKY.cost() : null }; }, [across, hour, t]);
      await p.screenshot({ path: path.join(out, `${v}-${name}.png`) }); console.log(v, name, 'z', r.z.toFixed(3), Math.round(r.tris / 1000) + 'k triangles', r.cost ? JSON.stringify(r.cost) : ''); } }
  await b.close();
  const sheet = opt('sheet'); if (sheet) require('child_process').execFileSync('python3', [path.join(__dirname, 'sheet.py'), out, sheet, hours.map(h => h[0]).join(','), views.join(',')], { stdio: 'inherit' });
})().catch(e => { console.error(e); process.exit(1); });
