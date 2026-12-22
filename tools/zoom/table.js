// Writes data/table.json: the browser maths at 41 steps on a tall and a wide screen, for ZoomTests to hold against Zoom.cs.
const fs = require('fs'), path = require('path'), Zoom = require('./zoom.js'), dir = path.join(__dirname, 'data');
const c = JSON.parse(fs.readFileSync(path.join(dir, 'home.json'))), f = c.follow, rows = [];
for (const aspect of [9 / 19.5, 1.5]) {
  const z = new Zoom([f.eye[0], f.ground + f.up, f.eye[1]], [f.look[0], f.ground + f.lookUp, f.look[1]], f.fov, c, aspect);
  for (let i = 0; i <= 40; i++) { const v = z.at(i / 40); rows.push([aspect, i / 40, v.across, v.distance, v.tilt, v.heading, v.fov, v.drawn, v.flat, v.lift, v.told, ...v.eye]); }
}
fs.writeFileSync(path.join(dir, 'table.json'), '[' + rows.map(r => JSON.stringify(r)).join(',\n') + ']\n'); console.log(rows.length, 'rows');
// and data/drift.json: a drag past the edge in heavy steps, then the way home
const drift = [];
for (const aspect of [9 / 19.5, 1.5]) {
  const z = new Zoom([f.eye[0], f.ground + f.up, f.eye[1]], [f.look[0], f.ground + f.lookUp, f.look[1]], f.fov, c, aspect); let pan = [0, 0];
  for (let i = 0; i < 40; i++) { pan = z.drag(pan, [17000, -9000]); drift.push([aspect, 0, i, 1, ...pan, z.adrift([z.rest[0] + pan[0], z.rest[1] + pan[1]])]); }
  for (let i = 0; i <= 20; i++) { const h = z.homeward(1, pan, i / 20), v = z.at(h.z, h.pan); drift.push([aspect, 1, i / 20, h.z, ...h.pan, z.adrift([v.focus[0], v.focus[2]])]); }
}
fs.writeFileSync(path.join(dir, 'drift.json'), '[' + drift.map(r => JSON.stringify(r)).join(',\n') + ']\n');
// and data/landing.json: down from the outdoor camera to a pair of eyes in the street
const down = [], who = { eye: [f.look[0] + 3, f.ground + 1.6, f.look[1] - 2], heading: 70, tilt: -4, fov: 58 };
for (const aspect of [9 / 19.5, 1.5]) {
  const z = new Zoom([f.eye[0], f.ground + f.up, f.eye[1]], [f.look[0], f.ground + f.lookUp, f.look[1]], f.fov, c, aspect);
  for (let i = 0; i <= 20; i++) { const v = z.at(Zoom.Street * i / 20, [0, 0], who); down.push([aspect, v.z, v.across, v.tilt, v.heading, v.fov, v.afoot, ...v.eye, ...v.focus]); }
}
fs.writeFileSync(path.join(dir, 'landing.json'), '[' + down.map(r => JSON.stringify(r)).join(',\n') + ']\n');
