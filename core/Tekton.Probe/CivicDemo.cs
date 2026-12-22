// `civic <out dir>`: each civic type alone on a flat test footprint beside a test street, written to
// <out dir>/<type>.obj (and one sheet with all of them side by side), with the same checks as a slice.
using System;
using System.Collections.Generic;
using System.IO;

namespace Tekton.Probe
{
    public static class CivicDemo
    {
        public static List<V2> Rect(double x, double y, double w, double d) => new List<V2> { new V2(x, y), new V2(x + w, y), new V2(x + w, y + d), new V2(x, y + d) };

        /// Test footprints: role, ring (the street runs along y = -8).
        public static List<(string name, string role, List<V2> ring, double h)> Cases()
        {
            var l = new List<(string, string, List<V2>, double)>
            {
                ("stoa", "stoa", Rect(0, 0, 30, 6), 4),
                ("stoa-deep", "stoa", Rect(0, 0, 34, 12), 6),
                ("sanctuary", "sanctuary", Rect(0, 0, 8.5, 16), 5),
                ("temple", "sanctuary", Rect(0, 0, 18, 24), 8),
                ("temple-great", "sanctuary", Rect(0, 0, 26, 44), 12),
                ("temple-block", "house", Rect(0, 0, 20, 30), 11),
                ("agora", "agora", Rect(0, 0, 32, 22), 5),
                ("asclepeion", "asclepeion", Rect(0, 0, 30, 26), 6),
                ("compound", "house", Rect(0, 0, 28, 24), 7),
                ("palace", "stoa", Rect(0, 0, 64, 58), 30),
                ("palace-deep", "house", Rect(0, 0, 40, 62), 12),
                ("palace-wide", "house", Rect(0, 0, 70, 34), 12),
                ("row", "house", Rect(0, 0, 46, 9.5), 6),
                // an L, a U (concave) and a skewed quad: the design sits in the largest rectangle, a yard wall closes the rest
                ("compound-L", "house", new List<V2> { new V2(0, 0), new V2(34, 0), new V2(34, 14), new V2(16, 14), new V2(16, 30), new V2(0, 30) }, 6),
                ("sanctuary-U", "sanctuary", new List<V2> { new V2(0, 0), new V2(26, 0), new V2(26, 20), new V2(18, 20), new V2(18, 8), new V2(8, 8), new V2(8, 20), new V2(0, 20) }, 6),
                ("agora-skew", "agora", new List<V2> { new V2(0, 0), new V2(30, 3), new V2(26, 22), new V2(-4, 17) }, 5),
            };
            return l;
        }

        public static World WorldFor(string role, List<V2> ring, double h, V2 shift)
        {
            var w = new World { Half = 400, Chunk = 100 };
            var moved = new List<V2>(); foreach (var p in ring) moved.Add(p + shift);
            w.Buildings.Add(new Building { Id = "b-" + role, Role = role, Ring = Geo.Ccw(moved), Height = h, Tone = 0.5 });
            w.Streets.Add(new Street { Id = "s-test", Kind = "road", Width = 6, Line = new List<V2> { new V2(-200, -8) + new V2(0, shift.Y), new V2(400, -8) + new V2(0, shift.Y) } });
            return w;
        }

        public static int Run(string outDir, ulong seed)
        {
            Directory.CreateDirectory(outDir); var sheet = new MeshBuilder(); double x = 0; int bad = 0;
            foreach (var c in Cases())
            {
                var w = WorldFor(c.role, c.ring, c.h, new V2(0, 0)); var plan = new Plan(w); var b = w.Buildings[0]; var site = plan.Site(b);
                var mb = new MeshBuilder(); var res = Civic.Make(mb, plan, site, seed);
                var ms = Checks.Mesh(mb); double outside = Checks.MaxOutside(mb, b.Ring), area = Math.Abs(Geo.Area(b.Ring));
                double high = 0; foreach (var kv in mb.Parts) foreach (var v in kv.Value.P) high = Math.Max(high, v.Y);
                Console.WriteLine($"{c.name,-14} role {c.role,-10} {area,5:0} m2 -> {(res == null ? "house (not handled)" : res.Kind),-10} {ms.Triangles,6} tris, top {high:0.0} m, max outside footprint {outside:0.000} m, NaN {ms.NaN}, zero-area {ms.ZeroArea}, flipped {ms.Flipped}, doors {(res == null ? 0 : res.Doors.Count)}");
                if (outside > 0.01) foreach (var kv in mb.Parts) foreach (var v in kv.Value.P) if (Checks.Outside(b.Ring, new V2(v.X, v.Z)) > 0.01) { Console.WriteLine($"   outside: {kv.Key} at {v.X:0.00},{v.Y:0.00},{v.Z:0.00}"); break; }
                if (res == null || ms.NaN > 0 || ms.Flipped > 0 || outside > 0.02) bad++;
                mb.WriteObj(Path.Combine(outDir, c.name + ".obj"), new V3(0, 0, 0));
                // the same building again on the sheet, moved along x
                var ws = WorldFor(c.role, c.ring, c.h, new V2(x, 0)); var ps = new Plan(ws);
                Civic.Make(sheet, ps, ps.Site(ws.Buildings[0]), seed);
                double x0 = 1e9, x1 = -1e9; foreach (var p in c.ring) { x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); }
                // a ground plate under it, so a render shows shadows
                sheet.Quad(Mat.Ground, new V3(x + x0 - 4, -0.01, -14), new V3(x + x0 - 4, -0.01, 66), new V3(x + x1 + 4, -0.01, 66), new V3(x + x1 + 4, -0.01, -14));
                x += x1 - x0 + 8;
            }
            sheet.WriteObj(Path.Combine(outDir, "slice.obj"), new V3(x / 2, 0, 15));
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            string Cam(string name, double ax, double ay, double az, double lx, double ly, double lz, double fov) => string.Format(ci, "{{\"name\":\"{0}\",\"at\":[{1:0.#},{2:0.#},{3:0.#}],\"look\":[{4:0.#},{5:0.#},{6:0.#}],\"fov\":{7}}}", name, ax, ay, az, lx, ly, lz, fov);
            // file axes: x east, y up, z south; the sheet is centred on x
            var cams = new List<string> { Cam("60m", -x * 0.1, x * 0.33, x * 0.42, 0, 0, 0, 40), Cam("overhead", 0.01, x * 0.62, 0, 0, 0, 0, 50) };
            double cx = -x / 2; int n = 0;
            foreach (var c in Cases())
            {
                double x0 = 1e9, x1 = -1e9, y1 = -1e9; foreach (var p in c.ring) { x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
                double mid = cx + (x1 - x0) / 2 - x0 * 0 + 0, wdt = x1 - x0;
                cams.Add(Cam("c" + (n++) + "-" + c.name, mid - wdt * 0.55, Math.Max(13, wdt * 0.55), 15 + 12 + wdt * 0.75, mid, 2, 15 - y1 / 2, 42));
                cx += wdt + 8;
            }
            File.WriteAllText(Path.Combine(outDir, "frames.json"), "{\n \"note\": \"civic sheet\",\n \"seed\": " + seed + ",\n \"street\": \"s-test\",\n \"sunDir\": [0.55,0.6],\n \"sunElevation\": 46,\n \"cameras\": [\n  " + string.Join(",\n  ", cams) + "\n ]\n}\n");
            Console.WriteLine($"{(bad == 0 ? "all clean" : bad + " with problems")} -> {outDir}");
            return bad == 0 ? 0 : 3;
        }
    }
}
