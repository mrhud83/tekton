// Packs the public Old Town sample into one small script the prototype can load from file://.
//   node tools/ui/make-sample.mjs            (run from the repo root)
// Output: tools/ui/data/old-town.js. Map data © OpenStreetMap contributors (ODbL 1.0).
import fs from 'node:fs';
import path from 'node:path';

const dir = 'samples/old-town/chunks';
const r1 = v => Math.round(v * 10) / 10;
const B = [], S = [], T = [];
for (const f of fs.readdirSync(dir).sort()) {
  const c = JSON.parse(fs.readFileSync(path.join(dir, f), 'utf8'));
  for (const b of c.buildings || []) B.push(b.ring.flat().map(r1));
  for (const s of c.streets || []) S.push([s.kind[0], r1(s.w), ...s.line.flat().map(r1)]);
  for (const t of c.trees || []) T.push([r1(t[0]), r1(t[1]), r1(t[2])]);
}
const out = `// Made by tools/ui/make-sample.mjs from samples/old-town. Do not edit by hand.
// Map data © OpenStreetMap contributors, ODbL 1.0. Metres from the sample origin, x east, y north.
// b: building rings [x0,y0,x1,y1,...]   s: streets [kind m/r/t, width, x0,y0,...]   t: trees [x,y,size]
window.OLD_TOWN = ${JSON.stringify({ half: 400, b: B, s: S, t: T })};
`;
fs.writeFileSync('tools/ui/data/old-town.js', out);
console.log(B.length, 'buildings', S.length, 'streets', T.length, 'trees', out.length, 'bytes');

// The arrival picture, packed as a data address: a browser will not let a page opened from file:// hand a picture file to WebGL.
const hut = fs.readFileSync('tools/ui/img/hut.jpg').toString('base64');
fs.writeFileSync('tools/ui/img/hut.js', `// Made by tools/ui/make-sample.mjs from tools/ui/img/hut.jpg. Do not edit by hand.\nwindow.HUT_JPG = 'data:image/jpeg;base64,${hut}';\n`);
console.log('hut picture', hut.length, 'characters');
