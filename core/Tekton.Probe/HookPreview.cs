// `hook <world dir> --out <dir> [--seed N] [--houses-only]`: what the one-line hook in Town would give.
// Every footprint of the picked slice built by Civic where it takes it and by House otherwise, on the
// bare real ground (no street carving, planting or props), with frames.json for tools/lookdev/render.py.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Tekton.Probe
{
    public static class HookPreview
    {
        public static int Run(string dir, string outDir, ulong seed, bool housesOnly)
        {
            var world = World.Load(dir); var plan = new Plan(world); var slice = Slice.Pick(plan);
            if (slice == null) { Console.Error.WriteLine("no slice found"); return 1; }
            var mb = new MeshBuilder(); var hf = world.Height; var c = slice.Centre; double g0 = hf.At(c), R = slice.Radius;
            var kinds = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (var b in slice.Around)
            {
                var res = housesOnly ? null : Civic.Make(mb, plan, plan.Site(b), seed);
                if (res == null) House.Build(mb, plan, plan.Site(b), seed);
                string k = res?.Kind ?? "house"; kinds[k] = kinds.TryGetValue(k, out var n) ? n + 1 : 1;
            }
            mb.Weights = p => new V3(0, 0, 0);
            for (double x = -R - 10; x < R + 10; x += 2) for (double y = -R - 10; y < R + 10; y += 2)
                {
                    V3 H(double dx, double dy) { var p = new V2(c.X + x + dx, c.Y + y + dy); return new V3(p.X, hf.At(p), p.Y); }
                    mb.Quad(Mat.Ground, H(0, 0), H(0, 2), H(2, 2), H(2, 0));
                }
            Directory.CreateDirectory(outDir);
            var origin = new V3(c.X, g0, c.Y); mb.WriteObj(Path.Combine(outDir, "slice.obj"), origin);
            var ci = CultureInfo.InvariantCulture; var d = slice.Dir; var side = d.Perp;
            string P3(V2 p, double h) => string.Format(ci, "[{0:0.##},{1:0.##},{2:0.##}]", p.X - c.X, h, -(p.Y - c.Y));
            var cams = new List<string>
            {
                $"{{\"name\":\"60m\",\"at\":{P3(c - d * 62 - side * 30, hf.At(c - d * 62 - side * 30) - g0 + 42)},\"look\":{P3(c, 2)},\"fov\":44}}",
                $"{{\"name\":\"back\",\"at\":{P3(c + d * 62 + side * 34, hf.At(c + d * 62 + side * 34) - g0 + 46)},\"look\":{P3(c, 2)},\"fov\":44}}",
                $"{{\"name\":\"overhead\",\"at\":{P3(c + new V2(0.01, 0), 150)},\"look\":{P3(c, 0)},\"fov\":52}}",
            };
            double az = Math.Atan2(d.Y, d.X) - 55 * Math.PI / 180;
            File.WriteAllText(Path.Combine(outDir, "frames.json"), "{\n \"note\": \"hook preview: Civic where it takes the footprint, House otherwise\",\n \"seed\": " + seed + ",\n \"street\": \"" + slice.Street.Id + "\",\n \"sunDir\": " + string.Format(ci, "[{0:0.####},{1:0.####}]", -Math.Cos(az), Math.Sin(az)) + ",\n \"sunElevation\": 46,\n \"cameras\": [\n  " + string.Join(",\n  ", cams) + "\n ]\n}\n");
            var parts = new List<string>(); foreach (var kv in kinds) parts.Add(kv.Key + " " + kv.Value);
            Console.WriteLine($"{slice.Around.Count} footprints: {string.Join(", ", parts)}; {mb.Triangles} triangles -> {outDir}");
            return 0;
        }
    }
}
