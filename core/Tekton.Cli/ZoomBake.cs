// `zoom <world dir> --out <dir>`: what the zoom prototype and the chart need to know about one island.
// Heights on three nested squares, the true shore, the isles, the mapped footprints and lanes, and where the
// outdoor camera starts. It only reads the generator; it changes nothing. See docs/ZOOM.md.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Tekton;

static class ZoomBake
{
    const double Lift = 100, Unit = 0.05;      // stored height = (metres above the sea + Lift) / Unit, as 16 bits

    public static int Run(World world, Plan plan, ulong seed, double reach, string dir)
    {
        var slice = Slicer.Home(plan, seed, 70, reach) ?? Slice.Pick(plan); if (slice == null) { Console.Error.WriteLine("no street here"); return 1; }
        // the same side Town.BuildSlice picks
        double side = Math.Sign(slice.Fronting.Sum(b => V2.Dot(Geo.Centroid(b.Ring) - slice.Centre, slice.Dir.Perp))); if (side == 0) side = 1;
        var land = new Landscape(plan, slice, seed, 70, side); Directory.CreateDirectory(dir);
        land.WriteShore(Path.Combine(dir, "shore.json"));
        var ring = land.ShoreOutline(200); double x0 = ring.Min(p => p.X), x1 = ring.Max(p => p.X), y0 = ring.Min(p => p.Y), y1 = ring.Max(p => p.Y);
        var mid = new V2(Math.Round((x0 + x1) / 2), Math.Round((y0 + y1) / 2)); double half = Math.Ceiling(Math.Max(x1 - x0, y1 - y0) / 2 / 1000 + 2.5) * 1000;
        var mb = new MeshBuilder(); land.Build(mb); var part = mb.Of("land"); var c = slice.Centre;
        var grids = new List<string>();
        foreach (var (name, at, h, n) in new[] { ("island", mid, half, 1280), ("coast", new V2(Math.Round(c.X), Math.Round(c.Y)), 3000.0, 1024), ("village", new V2(Math.Round(c.X), Math.Round(c.Y)), 500.0, 512) })
        {
            var g = new double[n * n]; double step = 2 * h / (n - 1);
            Parallel.For(0, n, j => { for (int i = 0; i < n; i++) g[j * n + i] = land.HeightAt(new V2(at.X - h + i * step, at.Y + h - j * step)) - land.Sea; });   // row 0 is the north edge
            Isles(part, land, g, n, at, h, step);
            // rows as differences from the point to the west, low bytes then high bytes: it packs to a third of the size
            var raw = new byte[n * n * 2];
            for (int j = 0; j < n; j++) { int prev = 0; for (int i = 0; i < n; i++) { int v = Math.Max(0, Math.Min(65535, (int)Math.Round((Math.Max(g[j * n + i], -60) + Lift) / Unit))), d = (v - prev) & 0xffff; prev = v; raw[j * n + i] = (byte)d; raw[n * n + j * n + i] = (byte)(d >> 8); } }
            using (var f = File.Create(Path.Combine(dir, name + ".land.gz"))) using (var z = new GZipStream(f, CompressionLevel.Optimal)) z.Write(raw);
            grids.Add(string.Format(CultureInfo.InvariantCulture, "\"{0}\":{{\"x\":{1},\"y\":{2},\"half\":{3},\"n\":{4}}}", name, at.X, at.Y, h, n)); Console.WriteLine($"{name}: {n} x {n}, {step:0.0} m, highest {g.Max():0} m");
        }
        string P(V2 p) => string.Format(CultureInfo.InvariantCulture, "[{0:0.#},{1:0.#}]", p.X, p.Y);
        string L(IEnumerable<V2> l) => "[" + string.Join(",", l.Select(P)) + "]";
        // the outdoor camera's start: Views.Follow's own numbers, without the trees it steps round
        var o = slice.HomeId != null ? slice.HomeOut : slice.Dir.Perp; var front = slice.HomeId != null ? slice.HomeFront : c; var stand = front + o * 3; var look = stand - o; var eye = stand + o * 7;
        double gy = land.HeightAt(stand) - land.Sea;
        File.WriteAllText(Path.Combine(dir, "place.json"), "{\"grids\":{" + string.Join(",", grids) + "},\"lift\":100,\"unit\":0.05"
            + string.Format(CultureInfo.InvariantCulture, ",\"follow\":{{\"stand\":{0},\"eye\":{1},\"look\":{2},\"ground\":{3:0.##},\"up\":10.5,\"lookUp\":0.9,\"fov\":48}}", P(stand), P(eye), P(look), gy)
            + ",\"vent\":" + P(new V2(land.Vent.X, land.Vent.Z)) + (land.HarbourOn ? ",\"harbour\":" + P(land.HarbourAt) : "")
            + ",\"rivers\":[" + string.Join(",", land.Rivers.Select(r => L(r.Select(q => q.at)))) + "]"
            + ",\"buildings\":[" + string.Join(",", world.Buildings.Select(b => string.Format(CultureInfo.InvariantCulture, "[{0:0.#},{1}]", b.Height, L(b.Ring)))) + "]"
            + ",\"lanes\":[" + string.Join(",", world.Streets.Select(s => string.Format(CultureInfo.InvariantCulture, "[{0:0.#},{1}]", s.Width, L(s.Line)))) + "]}\n");
        return 0;
    }

    /// The isles are meshes, not part of HeightAt: their tops are laid into the grid where the land is under water.
    static void Isles(Part part, Landscape land, double[] g, int n, V2 at, double h, double step)
    {
        for (int t = 0; t + 2 < part.Tri.Count; t += 3)
        {
            V3 a = part.P[part.Tri[t]], b = part.P[part.Tri[t + 1]], d = part.P[part.Tri[t + 2]]; if (Math.Max(a.Y, Math.Max(b.Y, d.Y)) < land.Sea) continue;
            double lo = Math.Min(a.X, Math.Min(b.X, d.X)), hi = Math.Max(a.X, Math.Max(b.X, d.X)), lz = Math.Min(a.Z, Math.Min(b.Z, d.Z)), hz = Math.Max(a.Z, Math.Max(b.Z, d.Z));
            int i0 = Math.Max(0, (int)Math.Ceiling((lo - at.X + h) / step)), i1 = Math.Min(n - 1, (int)Math.Floor((hi - at.X + h) / step)), j0 = Math.Max(0, (int)Math.Ceiling((at.Y + h - hz) / step)), j1 = Math.Min(n - 1, (int)Math.Floor((at.Y + h - lz) / step));
            double den = (b.Z - d.Z) * (a.X - d.X) + (d.X - b.X) * (a.Z - d.Z); if (Math.Abs(den) < 1e-9) continue;
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
                {
                    double x = at.X - h + i * step, z = at.Y + h - j * step, u = ((b.Z - d.Z) * (x - d.X) + (d.X - b.X) * (z - d.Z)) / den, v = ((d.Z - a.Z) * (x - d.X) + (a.X - d.X) * (z - d.Z)) / den; if (u < 0 || v < 0 || u + v > 1) continue;
                    double y = u * a.Y + v * b.Y + (1 - u - v) * d.Y - land.Sea; if (g[j * n + i] < -1 && y > 0) g[j * n + i] = y;
                }
        }
    }
}
