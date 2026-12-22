// `wonders <out dir>`: the test scene for Wonders.cs. One plain house on a flat test footprint, gently
// uneven ground with dry grass, and each wonder placed by hand with its own camera, composed for mist.
// Writes slice.obj and frames.json for tools/lookdev/render.py. These cameras exist only here.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Tekton.Probe
{
    public static class WonderDemo
    {
        public static int Run(string outDir, ulong seed)
        {
            var world = CivicDemo.WorldFor("house", CivicDemo.Rect(0, 0, 7, 5.5), 5, new V2(0, 0));
            var plan = new Plan(world); var b = world.Buildings[0]; var site = plan.Site(b);
            var mb = new MeshBuilder(); House.Build(mb, plan, site, seed);
            mb.Weights = p => new V3(0, 0, 0);
            var vn = new ValueNoise(seed ^ 0x77);
            double Ground(V2 p) { double far = Math.Min(1, Math.Max(0, (Math.Max(Math.Max(-p.X, p.X - 7), Math.Max(-p.Y, p.Y - 5.5)) - 0.5) / 4)); return far * ((vn.At(p.X * 0.12, p.Y * 0.12) - 0.5) * 0.5 + (vn.At(p.X * 0.6, p.Y * 0.6) - 0.5) * 0.07); }
            for (double x = -40; x < 80; x += 0.5) for (double y = -30; y < 50; y += 0.5)
                {
                    V3 H(double dx, double dy) { var p = new V2(x + dx, y + dy); return new V3(p.X, Ground(p), p.Y); }
                    mb.Quad(Mat.Ground, H(0, 0), H(0, 0.5), H(0.5, 0.5), H(0.5, 0));
                }
            var list = new List<Wonder>(); var e1 = site.Edges[1]; var e2 = site.Edges[2]; var e3 = site.Edges[3];
            Rng R(int k) => Rng.For("demo", seed, "wonder", k);
            list.Add(Wonders.SaltCorner(mb, e1.B, e1.Dir * -1, e2.Dir, 5, Ground, R(1)));
            var sm = V2.Lerp(e3.A, e3.B, 0.5); list.Add(Wonders.Shadow(mb, sm, e3.Dir, e3.Out, Ground(sm + e3.Out * 0.15), R(2)));
            list.Add(Wonders.MistStone(mb, new V2(14, 10), Ground, R(3)));
            list.Add(Wonders.BrimWater(mb, new V2(22, 5), Ground, R(4)));
            list.Add(Wonders.Hush(mb, new V2(30, 11), Ground, R(5)));
            list.Add(Wonders.Seam(mb, new V2(38, 5), Ground, R(6)));
            // dry grass in drifts, thick at the wall feet and round the stones, bare between
            var rg = R(9); int wonderTris = 0; foreach (var kv in mb.Parts) if (kv.Key != Mat.Ground && kv.Key.Length > 0) wonderTris += 0;
            for (int d = 0; d < 46; d++)
            {
                var c = new V2(rg.Range(-8, 46), rg.Range(-3, 20)); double spread = rg.Range(0.8, 2.6); int n = 8 + rg.Int(16);
                if (d < 5) c = new V2(30, 11) + new V2(Math.Cos(d * 1.3), Math.Sin(d * 1.3)) * 2.6;     // the dry grass the hush sits in
                for (int i = 0; i < n; i++)
                {
                    double a = rg.Range(0, 6.28), q = spread * rg.Next() * rg.Next() * 1.6; var p = c + new V2(Math.Cos(a), Math.Sin(a)) * q;
                    bool ok = !(p.X > -0.5 && p.X < 7.5 && p.Y > -0.5 && p.Y < 6);
                    foreach (var w in list) if ((new V2(w.At.X, w.At.Z) - p).Len < w.Radius + 0.12) ok = false;
                    if (ok) Plants.Tuft(mb, new V3(p.X, Ground(p), p.Y), rg.Range(0.16, 0.42), rg, 0.5, Ground);
                }
            }
            Directory.CreateDirectory(outDir); mb.WriteObj(Path.Combine(outDir, "slice.obj"), new V3(0, 0, 0));
            var ci = CultureInfo.InvariantCulture;
            string P3(double x, double h, double y) => string.Format(ci, "[{0:0.##},{1:0.##},{2:0.##}]", x, h, -y);
            string Cam(string name, double ax, double ay, double ah, double lx, double ly, double lh, double fov) => $"{{\"name\":\"{name}\",\"at\":{P3(ax, Ground(new V2(ax, ay)) + ah, ay)},\"look\":{P3(lx, lh, ly)},\"fov\":{fov.ToString(ci)}}}";
            var cams = new List<string>
            {
                Cam("stone", 15.9, 7.1, 1.35, 14, 10, 0.85, 42), Cam("stone-far", 19, 3.5, 1.5, 14, 10, 0.9, 38),
                Cam("water", 23.3, 3.5, 1.2, 22, 5, 0.3, 40), Cam("water-low", 23.6, 4.2, 0.55, 22, 5, 0.36, 40),
                Cam("hush", 32.6, 7.6, 1.5, 30, 11, 0.0, 46), Cam("hush-near", 31.4, 9.3, 0.9, 30, 11, 0.0, 44),
                Cam("salt", 9.1, 8.0, 1.5, 7, 5.5, 0.95, 46), Cam("salt-far", 11.5, 10.5, 1.5, 6.6, 5.2, 1.2, 40),
                Cam("shadow", -2.6, 3.6, 1.5, 0, 2.75, 1.15, 50), Cam("shadow-far", -5.5, 6.5, 1.5, 0, 2.6, 1.3, 42),
                Cam("seam", 39.9, 5.25, 0.9, 38, 5, 0.3, 40), Cam("seam-off", 39.3, 3.2, 1.4, 38, 5, 0.3, 40),
                Cam("all", 20, -14, 7, 20, 7, 0.5, 60),
            };
            double az = -55 * Math.PI / 180;
            File.WriteAllText(Path.Combine(outDir, "frames.json"), "{\n \"note\": \"wonders test scene\",\n \"seed\": " + seed + ",\n \"street\": \"s-test\",\n \"sunDir\": " + string.Format(ci, "[{0:0.####},{1:0.####}]", -Math.Cos(az), Math.Sin(az)) + ",\n \"sunElevation\": 46,\n \"cameras\": [\n  " + string.Join(",\n  ", cams) + "\n ]\n}\n");
            foreach (var w in list) Console.WriteLine($"{w.Kind} good={w.Good} at ({w.At.X:0.0}, {w.At.Y:0.00}, {w.At.Z:0.0}) yaw {w.Yaw:0.00}");
            var tri = new List<string>(); foreach (var kv in mb.Parts) tri.Add($"{kv.Key} {kv.Value.Tri.Count / 3}");
            Console.WriteLine($"{mb.Triangles} triangles: {string.Join(", ", tri)} -> {outDir}");
            return 0;
        }
    }
}
