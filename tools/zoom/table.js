// Writes data/table.json: the browser maths at 41 steps on a tall and a wide screen, for ZoomTests to hold against Zoom.cs.
const fs = require('fs'), path = require('path'), Zoom = require('./zoom.js'), dir = path.join(__dirname, 'data');
const c = JSON.parse(fs.readFileSync(path.join(dir, 'home.json'))), f = c.follow, rows = [];
for (const aspect of [9 / 19.5, 1.5]) {
  const z = new Zoom([f.eye[0], f.ground + f.up, f.eye[1]], [f.look[0], f.ground + f.lookUp, f.look[1]], f.fov, c, aspect);
  for (let i = 0; i <= 40; i++) { const v = z.at(i / 40); rows.push([aspect, i / 40, v.across, v.distance, v.tilt, v.heading, v.fov, v.drawn, v.flat, v.lift, v.told, ...v.eye]); }
}
fs.writeFileSync(path.join(dir, 'table.json'), '[' + rows.map(r => JSON.stringify(r)).join(',\n') + ']\n'); console.log(rows.length, 'rows');
