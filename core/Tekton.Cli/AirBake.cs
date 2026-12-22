// `air <world dir> --out <dir>`: the village as the sky sees it, from the generator's own far houses.
// Every mapped building as House.Far (or Civic.Far) makes it, so the air and the street agree about the same
// house; the yards at their doors (Yards.cs); and the holdings' plan (Holdings.cs). It only reads the generator.
// Writes air.json and air.bin, which tools/zoom/bake_air.py packs for the page. docs/ZOOM.md
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Tekton;

static class AirBake
{
    // drawn in this order, so a far view can stop early: roofs, walls, small things, yards
    static readonly string[] Order = { Mat.Thatch, Thatching.Shingle, Thatching.Slab, Mat.Roof, Mat.Wall, Mat.Stone, Mat.Timber, Mat.Door, Mat.Dark, Mat.Linen, Mat.Reed, Mat.Ground, Mat.Basket, Mat.Pottery, Mat.Bark, Mat.Leaf, Mat.Grass };
    static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    static string P(V2 p) => "[" + F(p.X) + "," + F(p.Y) + "]";

    sealed class Sink
    {
        public readonly List<short> X = new List<short>(), Z = new List<short>(), U = new List<short>(), V = new List<short>(); public readonly List<ushort> Y = new List<ushort>(), Id = new List<ushort>();
        public readonly List<sbyte> Nx = new List<sbyte>(), Ny = new List<sbyte>(), Nz = new List<sbyte>(); public readonly List<byte> W0 = new List<byte>(), W1 = new List<byte>(), W2 = new List<byte>(), M = new List<byte>();
        public readonly List<int>[] Tri; public Sink(int mats) { Tri = new List<int>[mats]; for (int i = 0; i < mats; i++) Tri[i] = new List<int>(); }
        static int Q(double v, double k, int lo, int hi) => Math.Max(lo, Math.Min(hi, (int)Math.Round(v * k)));
        /// One building's part: vertices welded where they are the same in every way.
        public void Add(Part part, int mat, int id, V2 mid, Func<V3, double> lift, bool roof)
        {
            var seen = new Dictionary<(short, ushort, short, sbyte, sbyte, sbyte, short, short, int), int>(); var map = new int[part.P.Count];
            for (int i = 0; i < part.P.Count; i++)
            {
                var p = part.P[i]; var n = part.N[i]; var w = part.W[i]; var uv = roof ? part.UV[i] : new V2(0, 0);
                short x = (short)Q(p.X - mid.X, 50, -32767, 32767), z = (short)Q(p.Z - mid.Y, 50, -32767, 32767); ushort y = (ushort)Q(p.Y + lift(p) + 20, 100, 0, 65535);
                sbyte nx = (sbyte)Q(n.X, 127, -127, 127), ny = (sbyte)Q(n.Y, 127, -127, 127), nz = (sbyte)Q(n.Z, 127, -127, 127); short u = (short)Q(uv.X, 32, -32767, 32767), v = (short)Q(uv.Y, 32, -32767, 32767);
                byte w0 = (byte)Q(w.X, 255, 0, 255), w1 = (byte)Q(w.Y, 255, 0, 255), w2 = (byte)Q(w.Z, 255, 0, 255); var key = (x, y, z, nx, ny, nz, u, v, w0 | w1 << 8 | w2 << 16);
                if (!seen.TryGetValue(key, out int k)) { k = X.Count; seen[key] = k; X.Add(x); Y.Add(y); Z.Add(z); Nx.Add(nx); Ny.Add(ny); Nz.Add(nz); U.Add(u); V.Add(v); W0.Add(w0); W1.Add(w1); W2.Add(w2); M.Add((byte)mat); Id.Add((ushort)id); }
                map[i] = k;
            }
            for (int t = 0; t + 2 < part.Tri.Count; t += 3) { int a = map[part.Tri[t]], b = map[part.Tri[t + 1]], c = map[part.Tri[t + 2]]; if (a != b && b != c && a != c) { Tri[mat].Add(a); Tri[mat].Add(b); Tri[mat].Add(c); } }
        }
    }

    public static int Run(World world, Plan plan, ulong seed, double reach, string dir, bool statsOnly)
    {
        var slice = Slicer.Home(plan, seed, 70, reach) ?? Slice.Pick(plan); if (slice == null) { Console.Error.WriteLine("no street here"); return 1; }
        double side = Math.Sign(slice.Fronting.Sum(b => V2.Dot(Geo.Centroid(b.Ring) - slice.Centre, slice.Dir.Perp))); if (side == 0) side = 1;
        var land = new Landscape(plan, slice, seed, 70, side); var hf = plan.World.Height; Directory.CreateDirectory(dir);
        var mid = new V2(Math.Round(slice.Centre.X), Math.Round(slice.Centre.Y));      // the village grid's own middle (ZoomBake)
        var sink = new Sink(Order.Length); var by = new SortedDictionary<string, int>(StringComparer.Ordinal); var houses = new List<string>(); var doors = new List<(V3 at, V3 outward, double width, string id)>(); int civic = 0;
        var village = new Village(world, land, seed, mid); int gone = 0;      // which of the mapped houses stand
        for (int id = 0; id < world.Buildings.Count; id++)
        {
            var b = world.Buildings[id]; var site = plan.Site(b); var mb = new MeshBuilder(); string kind = null; HouseLook look = null; bool home = b.Id == slice.HomeId;
            if (!village.Stands(b, home)) { houses.Add("0"); gone++; continue; }
            try { if (!home && Civic.Far(mb, plan, site, seed)) { kind = Civic.KindOf(site) ?? "civic"; civic++; } else look = House.Far(mb, plan, site, seed, null, home); }
            catch (Exception e) { Console.Error.WriteLine($"{b.Id}: {e.Message}"); mb = new MeshBuilder(); kind = "none"; }
            var c = Geo.Centroid(b.Ring); double dy = land.HeightAt(c) - land.Sea - hf.At(c); var mine = new List<string>();
            foreach (var kv in mb.Parts)
            {
                int m = Array.IndexOf(Order, kv.Key); if (m < 0) { Console.Error.WriteLine("unknown material " + kv.Key); continue; }
                by.TryGetValue(kv.Key, out int t); by[kv.Key] = t + kv.Value.Tri.Count / 3; sink.Add(kv.Value, m, id, mid, _ => dy, m < 4);
                // a door is a dark opening a person can walk through: where yards, worn steps and hearth light begin
                if (kv.Key == Mat.Dark && look != null) for (int q = 0; q + 3 < kv.Value.P.Count; q += 4)
                    { var a = kv.Value.P[q]; var d = kv.Value.P[q + 2]; if (d.Y - a.Y < 1.6) continue; var at = new V3((a.X + d.X) / 2, a.Y, (a.Z + d.Z) / 2); var o = kv.Value.N[q]; double w = Math.Sqrt((d.X - a.X) * (d.X - a.X) + (d.Z - a.Z) * (d.Z - a.Z));
                      doors.Add((at, o, w, b.Id)); mine.Add("[" + F(at.X - mid.X) + "," + F(at.Y + dy) + "," + F(at.Z - mid.Y) + "," + F(o.X) + "," + F(o.Z) + "," + F(w) + "]"); }
            }
            bool smoke = look != null && (home || look.Roof != RoofStuff.Fallen && ((int)look.Wall + (int)look.Ridge) % 2 == 0);      // House.RoofFor's own rule
            houses.Add("[\"" + (look != null ? look.ToString() : kind) + "\"," + F(look?.Pitch ?? 0) + "," + (home ? 1 : 0) + "," + (smoke ? 1 : 0) + ",[" + string.Join(",", mine) + "]]");
        }
        Console.WriteLine($"{world.Buildings.Count} buildings, {world.Buildings.Count - gone} stand, {civic} civic, {doors.Count} doors"); foreach (var kv in by) Console.WriteLine($"  {kv.Key}: {kv.Value} triangles");

        // the holdings: the same plan the street has within its reach, and the same rule carried on to the village's edge
        var made = new List<Holding>(); HoldingsResult near = null;
        foreach (double far in new[] { 170.0, 560.0 })
        {
            var hs = HoldingsCli.Site(plan, slice, seed, far, out _); hs.PlanOnly = true; var res = Holdings.Build(new MeshBuilder(), hs);
            if (near == null) { near = res; made.AddRange(res.Made); continue; }
            foreach (var h in res.Made) if (h.Dist > 170 && !made.Any(o => (o.At - h.At).Len < o.Radius + h.Radius && o.Dist <= 170)) made.Add(h);
        }
        bool Held(V2 p, double pad) { foreach (var h in made) { if ((p - h.At).Len > h.Radius + pad) continue; if (h.Ring == null || Geo.Inside(h.Ring, p)) return true; } return false; }
        Console.WriteLine($"{made.Count} holdings: " + string.Join(", ", made.GroupBy(h => h.Kind).Select(g => g.Key + " " + g.Count())));

        // yards at the doors: ricks, wood stacks, fences, drying poles, laid on the same ground the page draws
        var gf = new GroundField(plan, slice, seed, 70, land);
        bool Free(V2 p, double rad)
        {
            foreach (var b in plan.Near(p, rad + 2)) { if (Geo.Inside(b.Ring, p)) return false; for (int i = 0; i < b.Ring.Count; i++) if (Geo.SegDist(p, b.Ring[i], b.Ring[(i + 1) % b.Ring.Count], out _) < rad + 0.2) return false; }
            foreach (var st in world.Streets) if (Geo.LineDist(p, st.Line, out _, out _) < Math.Min(2.2, Holdings.LaneHalf(st)) + rad) return false;
            return !Held(p, rad + 0.5);
        }
        // each door's yard is built as the street builds it, then told as boxes: the page makes its own light pieces of them
        var yard = new List<string>(); var took = new List<(V2 p, double r)>();
        bool FreeOnce(V2 p, double rad) { if (!Free(p, rad)) return false; foreach (var q in took) if ((q.p - p).Len < q.r + rad) return false; return true; }
        foreach (var d in doors)
        {
            var ymb = new MeshBuilder(); try { Yards.Build(ymb, seed, gf, new List<(V3, V3, double, string)> { d }, FreeOnce); } catch (Exception e) { Console.Error.WriteLine("yard: " + e.Message); continue; }
            foreach (var kv in ymb.Parts)
            {
                // pieces are apart from one another: gather vertices that lie within 0.7 m
                var pts = kv.Value.P; var cell = new Dictionary<(int, int), int>(); var parent = new List<int>(); int Find(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
                var of = new int[pts.Count];
                for (int i = 0; i < pts.Count; i++) { var k = ((int)Math.Floor(pts[i].X / 0.7), (int)Math.Floor(pts[i].Z / 0.7)); if (!cell.TryGetValue(k, out int g)) { g = parent.Count; parent.Add(g); cell[k] = g; } of[i] = g; }
                foreach (var kc in cell) for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) if (cell.TryGetValue((kc.Key.Item1 + a, kc.Key.Item2 + b), out int o)) { int ra = Find(kc.Value), rb = Find(o); if (ra != rb) parent[ra] = rb; }
                foreach (var grp in Enumerable.Range(0, pts.Count).GroupBy(i => Find(of[i])))
                {
                    double mx = 0, mz = 0, y0 = 1e9, y1 = -1e9; int n = 0; foreach (int i in grp) { mx += pts[i].X; mz += pts[i].Z; y0 = Math.Min(y0, pts[i].Y); y1 = Math.Max(y1, pts[i].Y); n++; } mx /= n; mz /= n;
                    double sxx = 0, sxz = 0, szz = 0; foreach (int i in grp) { double x = pts[i].X - mx, z = pts[i].Z - mz; sxx += x * x; sxz += x * z; szz += z * z; }
                    double ang = 0.5 * Math.Atan2(2 * sxz, sxx - szz), ca = Math.Cos(ang), sa = Math.Sin(ang), l0 = 1e9, l1 = -1e9, w0 = 1e9, w1 = -1e9;
                    foreach (int i in grp) { double x = pts[i].X - mx, z = pts[i].Z - mz, l = x * ca + z * sa, w = -x * sa + z * ca; l0 = Math.Min(l0, l); l1 = Math.Max(l1, l); w0 = Math.Min(w0, w); w1 = Math.Max(w1, w); }
                    double cx = mx + ca * (l0 + l1) / 2 - sa * (w0 + w1) / 2, cz = mz + sa * (l0 + l1) / 2 + ca * (w0 + w1) / 2; took.Add((new V2(cx, cz), Math.Max(0.4, (l1 - l0) / 2)));
                    yard.Add("[\"" + (kv.Key == Mat.Thatch ? "rick" : "wood") + "\"," + F(cx - mid.X) + "," + F(cz - mid.Y) + "," + F(ang) + "," + F((l1 - l0) / 2) + "," + F((w1 - w0) / 2) + "," + F(y1 - y0) + "]");
                }
            }
        }
        Console.WriteLine($"{yard.Count} yard pieces; {sink.X.Count} vertices in all"); int yardFrom = sink.X.Count;
        if (statsOnly) return 0;

        // index runs: houses by material in Order, then the yards
        var tri = new List<int>(); var runs = new List<string>(); var yardTri = new List<int>();
        for (int m = 0; m < Order.Length; m++) { var house = new List<int>(); for (int t = 0; t < sink.Tri[m].Count; t += 3) (sink.Tri[m][t] >= yardFrom ? yardTri : house).AddRange(sink.Tri[m].GetRange(t, 3)); runs.Add("[\"" + Order[m] + "\"," + tri.Count + "," + house.Count + "]"); tri.AddRange(house); }
        runs.Add("[\"yards\"," + tri.Count + "," + yardTri.Count + "]"); tri.AddRange(yardTri);
        using (var f = new BinaryWriter(File.Create(Path.Combine(dir, "air.bin"))))
        {
            foreach (var v in sink.X) f.Write(v); foreach (var v in sink.Y) f.Write(v); foreach (var v in sink.Z) f.Write(v); foreach (var v in sink.Nx) f.Write(v); foreach (var v in sink.Ny) f.Write(v); foreach (var v in sink.Nz) f.Write(v);
            foreach (var v in sink.U) f.Write(v); foreach (var v in sink.V) f.Write(v); foreach (var v in sink.W0) f.Write(v); foreach (var v in sink.W1) f.Write(v); foreach (var v in sink.W2) f.Write(v); foreach (var v in sink.M) f.Write(v); foreach (var v in sink.Id) f.Write(v); foreach (var v in tri) f.Write(v);
        }
        var sb = new StringBuilder("{\"note\":\"Tekton.Cli air: the generator's far houses, yards and holdings for the sky view\",\"mid\":" + P(mid) + ",\"vertices\":" + sink.X.Count + ",\"indices\":" + tri.Count);
        sb.Append(",\"scale\":{\"xz\":0.02,\"y\":0.01,\"yLift\":20,\"uv\":0.03125},\"materials\":[" + string.Join(",", Order.Select(o => "\"" + o + "\"")) + "],\"runs\":[" + string.Join(",", runs) + "]");
        sb.Append(",\"houses\":[" + string.Join(",", houses) + "]");
        { int n = 121; double h = world.Half + 80; var v = new string[n * n]; for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) v[j * n + i] = ((int)Math.Round(99 * village.Here(new V2(-h + 2 * h * i / (n - 1), h - 2 * h * j / (n - 1))))).ToString(); sb.Append(",\"village\":{\"n\":" + n + ",\"half\":" + F(h) + ",\"map\":" + F(world.Half) + ",\"here\":[" + string.Join(",", v) + "],\"at\":[" + string.Join(",", world.Buildings.Select(q => P(Geo.Centroid(q.Ring)))) + "]}"); }      // Village.Here over the map, north at the top, about the map's own middle
        sb.Append(",\"yards\":[" + string.Join(",", yard) + "]"); sb.Append(",\"holdings\":[" + string.Join(",", made.Select(h => "{\"kind\":\"" + h.Kind + "\",\"note\":\"" + (h.Note ?? "") + "\",\"at\":" + P(h.At - mid) + ",\"r\":" + F(h.Radius) + ",\"dist\":" + F(h.Dist)
            + (h.Ring != null ? ",\"ring\":[" + string.Join(",", h.Ring.Select(p => P(p - mid))) + "]" : "") + ",\"pieces\":[" + string.Join(",", h.Pieces.Select(q => "[" + F(q.at.X - mid.X) + "," + F(q.at.Y - mid.Y) + "," + F(q.radius) + "]")) + "]}")) + "]}\n");
        File.WriteAllText(Path.Combine(dir, "air.json"), sb.ToString()); Console.WriteLine($"air.bin {new FileInfo(Path.Combine(dir, "air.bin")).Length / 1024} kB, {tri.Count / 3} triangles");
        return 0;
    }
}
