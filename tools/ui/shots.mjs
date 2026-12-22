// Takes the review pictures into docs/ui with the preinstalled Playwright Chromium, at deviceScaleFactor 2 (JPEG, quality 88).
//   node tools/ui/shots.mjs [name-filter]        (run from the repo root; one browser, closed at the end)
import { createRequire } from 'node:module';
import path from 'node:path';
import fs from 'node:fs';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const require = createRequire(fs.existsSync('/opt/node-tools/node_modules') ? '/opt/node-tools/node_modules/' : here + '/');
const { chromium } = require('playwright');
const out = path.resolve(here, '../../docs/ui');
const P = [393, 852], L = [852, 393];
export const shots = [
  ['01-first-launch', 'screen=launch', P],
  ['02-permission', 'screen=launch&ask=1', P],
  ['03-loading-dark', 'screen=loading&t=0.1&poem=0&line=0', P],
  ['04-loading-mountain', 'screen=loading&t=0.42&poem=0&line=1', P],
  ['05-loading-shore', 'screen=loading&t=0.72&poem=0&line=2', P],
  ['06-loading-hearths', 'screen=loading&t=1&poem=3&line=1', P],
  ['07-loading-becoming', 'screen=loading&t=1&open=0.6&line=9', P],
  ['08-loading-failed', 'screen=loading&t=0.31&fail=1', P],
  ['09-indoors', 'screen=indoors', P],
  ['10-indoors-attending', 'screen=indoors&attend=1&banked=0.55', P],
  ['11-figure', 'screen=figure&next=outdoors', P],
  ['12-figure-other', 'screen=figure&who=1&hair=2&hairC=3&clothes=3&clothC=2&skinC=4', P],
  ['13-outdoors', 'screen=outdoors&at=lane&walk=1', P],
  ['14-outdoors-hint', 'screen=outdoors&at=baker&say=hint', P],
  ['15-outdoors-attending', 'screen=outdoors&at=lane&attend=1', P],
  ['16-leaf', 'screen=outdoors&at=baker&leaf=1', P],
  ['17-settings', 'screen=settings', P],
  ['18-settings-large-plain-left', 'screen=settings&size=3&letters=plain&hand=left', P],
  ['19-loading-landscape', 'screen=loading&t=0.72&poem=2&line=1', L],
  ['20-outdoors-landscape', 'screen=outdoors&at=baker', L],
  ['21-adrift', 'screen=adrift&adrift=0.85', P],
  ['22-adrift-returning', 'screen=adrift&adrift=0.4', P],
  ['23-figure-landscape', 'screen=figure', L],
  ['24-loading-gentle', 'screen=loading&t=1&open=0.6&motion=gentle&line=9', P],
  ['25-far-smoke', 'screen=loading&far=1&t=0.6&poem=0', P],
  ['26-far-becoming', 'screen=loading&far=1&t=1&open=0.62&line=9', P],
  ['27-far-arrived', 'screen=loading&far=1&t=1&open=0.9&line=9', P]
];
if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const only = process.argv[2];
  const browser = await chromium.launch();
  try {
    for (const [name, q, [w, h]] of shots) {
      if (only && !name.includes(only)) continue;
      const page = await browser.newPage({ viewport: { width: w, height: h }, deviceScaleFactor: 2 });
      page.on('pageerror', (e) => console.log('  error in', name, e.message));
      await page.goto('file://' + path.join(here, 'index.html') + '?still=1&' + q);
      await page.waitForFunction('window.__ready === true', null, { timeout: 90000 });
      await page.waitForTimeout(500);
      await page.screenshot({ path: path.join(out, name + '.jpg'), type: 'jpeg', quality: 88 });
      await page.close();
      console.log(name);
    }
    if (!only || 'loading-strip'.includes(only)) {     // six moments of the making, side by side
      const page = await browser.newPage({ viewport: { width: 393 * 6 + 20, height: 852 }, deviceScaleFactor: 1 });
      await page.goto('file://' + path.join(here, 'strip.html'));
      for (const f of page.frames().slice(1)) await f.waitForFunction('window.__ready === true', null, { timeout: 90000 });
      await page.waitForTimeout(800);
      await page.screenshot({ path: path.join(out, 'loading.jpg'), type: 'jpeg', quality: 88 });
      await page.close();
      console.log('loading (strip)');
    }
  } finally { await browser.close(); }
}
