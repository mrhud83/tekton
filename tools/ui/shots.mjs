// Takes the review screenshots into docs/ui with the preinstalled Playwright Chromium, at deviceScaleFactor 2.
//   node tools/ui/shots.mjs [name-filter]        (run from the repo root)
// The files come out large; `python3 -c "...Image.open(f).convert('RGB').save(f, optimize=True)"` over them saves a third.
import { createRequire } from 'node:module';
import path from 'node:path';
import fs from 'node:fs';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const require = createRequire(fs.existsSync('/opt/node-tools/node_modules') ? '/opt/node-tools/node_modules/' : here + '/');
const { chromium } = require('playwright');
const out = path.resolve(here, '../../docs/ui');
const P = [393, 852], L = [852, 393];
const shots = [
  ['01-first-launch', 'screen=launch', P],
  ['02-loading-streets', 'screen=loading&t=0.11', P],
  ['03-loading-roofs', 'screen=loading&t=0.56', P],
  ['04-loading-made', 'screen=loading&t=1', P],
  ['05-figure', 'screen=figure&from=loading&t=0.62', P],
  ['06-figure-other', 'screen=figure&who=1&hair=0&hairC=3&clothes=3&clothC=3&skinC=4', P],
  ['07-indoors', 'screen=indoors&say=first', P],
  ['08-indoors-attending', 'screen=indoors&attend=1&banked=0.55&say=hearth', P],
  ['09-outdoors-bare', 'screen=outdoors&at=lane&walk=1', P],
  ['10-outdoors-told', 'screen=outdoors&at=baker&say=baker', P],
  ['11-outdoors-attending', 'screen=outdoors&at=lane&attend=1', P],
  ['12-leaf', 'screen=outdoors&at=baker&leaf=1', P],
  ['13-settings', 'screen=settings', P],
  ['14-settings-large-plain', 'screen=settings&size=3&letters=plain&hand=left', P],
  ['15-touch', 'screen=touch', P],
  ['16-outdoors-landscape', 'screen=outdoors&at=baker&say=baker', L],
  ['17-indoors-landscape', 'screen=indoors', L],
  ['18-loading-landscape', 'screen=loading&t=0.56', L],
  ['19-outdoors-large-firm-left', 'screen=outdoors&at=baker&say=baker&size=3&ground=firm&hand=left', P],
  ['20-loading-failed', 'screen=loading&t=0.31&fail=1', P]
];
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
} finally { await browser.close(); }
