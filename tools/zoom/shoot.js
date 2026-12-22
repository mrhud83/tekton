// Takes the strip and times the frames: node tools/zoom/shoot.js <out dir> [--time] [--size WxH] [z ...]
// Playwright's chromium; on a machine without a graphics card it draws in software, which is slow but true.
const path = require('path'), fs = require('fs'), os = require('os'); let pw; try { pw = require('playwright'); } catch { pw = require('/opt/node-tools/node_modules/playwright'); }
(async () => {
  const a = process.argv.slice(2), out = a.shift(), time = a.includes('--time'), si = a.indexOf('--size'), [w, h] = (si >= 0 ? a.splice(si, 2)[1] : '780x1170').split('x').map(Number), zs = a.filter(s => !s.startsWith('--')).map(Number); fs.mkdirSync(out, { recursive: true });
  const b = await pw.chromium.launch({ args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] }), p = await b.newPage({ viewport: { width: w, height: h } });
  p.on('console', m => m.type() === 'error' && console.log('page:', m.text())); await p.goto('file://' + path.join(__dirname, 'index.html') + '?still&dpr=1'); await p.waitForFunction(() => window.READY || window.FAILED, null, { timeout: 120000 }); const f = await p.evaluate(() => window.FAILED); if (f) throw new Error(f);
  if (time) { const r = await p.evaluate(zs => { const T = window.TEKTON_ZOOM, o = []; for (const z of zs) { T.draw(z); T.finish(); const t = []; for (let i = 0; i < 9; i++) { const s = performance.now(); T.draw(z, 12 + i / 60); T.finish(); t.push(performance.now() - s); } t.sort((a, b) => a - b); o.push({ z, ms: +t[4].toFixed(1), worst: +t[8].toFixed(1), triangles: T.tris() }); } const g = T.gl, e = g.getExtension('WEBGL_debug_renderer_info'); return { by: e && g.getParameter(e.UNMASKED_RENDERER_WEBGL), o }; }, zs); console.log(os.cpus()[0].model, os.cpus().length + ' cores,', w + 'x' + h, r.by); console.table(r.o); }
  else for (const [i, z] of zs.entries()) { const v = await p.evaluate(z => window.TEKTON_ZOOM.draw(z), z); await p.screenshot({ path: path.join(out, `${i + 1}.png`) }); console.log(i + 1, 'z', z, 'across', Math.round(v.across), 'm, drawn', v.drawn.toFixed(2)); }
  await b.close();
})().catch(e => { console.error(e); process.exit(1); });
