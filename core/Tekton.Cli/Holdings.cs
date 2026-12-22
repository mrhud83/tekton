// `holdings <world dir> [--seed N] [--plan file.svg] [--out dir] [--only field,fold,...]`
// The village's farmland, animal places and market on their own (Holdings.cs): --plan draws where they fall on the
// map; --out writes them with the ground about them and the houses near by, as a slice tools/lookdev/render.py reads,
// with an eye-level and an overhead camera for the nearest field, fold, sty, hen place, shelter and the market.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Tekton;

static class HoldingsCli
{
    static Slice About(Plan plan, V2 at, double radius)
    {
        Street st = null; double bd = 1e9, bs = 0; V2 dir = new V2(1, 0);
        foreach (var q in plan.World.Streets) { double d = Geo.LineDist(at, q.Line, out int sg, out double t); if (d < bd) { bd = d; st = q; bs = 0; for (int i = 0; i < sg; i++) bs += (q.Line[i + 1] - q.Line[i]).Len; bs += t * (q.Line[sg + 1] - q.Line[sg]).Len; dir = (q.Line[sg + 1] - q.Line[sg]).Norm; } }
        var s = new Slice { Street = st, S0 = bs - 18, S1 = bs + 18, Centre = at, Dir = dir, Radius = radius };
        foreach (var b in plan.Near(at, radius)) if ((Geo.Centroid(b.Ring) - at).Len < radius) s.Around.Add(b);
        s.Around.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id)); return s;
    }

    /// The site as Town.BuildSlice gives it: the home's own ground and its worn tracks.
    public static HoldingsSite Site(Plan plan, Slice slice, ulong seed, double reach, out GroundField gf)
    {
        double sideSign = 0; foreach (var b in slice.Fronting) sideSign += V2.Dot(Geo.Centroid(b.Ring) - slice.Centre, slice.Dir.Perp); sideSign = Math.Sign(sideSign); if (sideSign == 0) sideSign = 1;
        var land = new Landscape(plan, slice, seed, 70, sideSign); var g = new GroundField(plan, slice, seed, 70, land); gf = g;
        return new HoldingsSite { Plan = plan, Seed = seed, Ground = g.Height, Home = slice.HomeFront, HomeOut = slice.HomeOut, Reach = reach, Track = p => g.At(p).Track, TrackAt = slice.Centre, TrackReach = 58, GroundW = p => g.At(p).W };
    }

    public static int Run(World world, Plan plan, ulong seed, string svg, string outDir, string only, double reach)
    {
        var slice = Slicer.Home(plan, seed); if (slice == null) { Console.Error.WriteLine("no home here"); return 1; }
        var t0 = DateTime.Now; var site = Site(plan, slice, seed, reach, out var gf0);
        var mb = new MeshBuilder(); var res = Holdings.Build(mb, site);
        Console.WriteLine($"holdings: {res.Made.Count} made, {res.Triangles} triangles, {res.Anchors.Count} anchors ({(DateTime.Now - t0).TotalMilliseconds:0} ms)");
        var by = new SortedDictionary<string, (int n, int tri)>(StringComparer.Ordinal);
        foreach (var h in res.Made) { by.TryGetValue(h.Kind, out var v); by[h.Kind] = (v.n + 1, v.tri + h.Triangles); Console.WriteLine(FormattableString.Invariant($"  {h.Kind,-8} {h.Note,-7} {h.Dist,5:0} m  {h.Triangles,7} tri  r {h.Radius:0.0}")); }
        foreach (var kv in by) Console.WriteLine($"  {kv.Key}: {kv.Value.n}, {kv.Value.tri} triangles");
        var ak = new SortedDictionary<string, int>(StringComparer.Ordinal); foreach (var a in res.Anchors) { ak.TryGetValue(a.Kind, out int n); ak[a.Kind] = n + a.Count; }
        Console.WriteLine("  anchors: " + string.Join(", ", new List<string>(ak.Keys).ConvertAll(k => k + " " + ak[k])));
        if (svg != null) File.WriteAllText(svg, Svg(plan, slice, site, res));
        if (outDir == null) return 0;
        // one small scene for each kind, about the nearest of it, made as finely as if the home stood there
        foreach (var kind in (only ?? "field,fold,sty,hens,shelter,market").Split(','))
        {
            var h = res.Made.Find(q => q.Kind == kind); if (kind == "field") { double bestF = 0; foreach (var q in res.Made) if (q.Kind == kind && q.Dist < 115) { double sc = Math.Abs(Geo.Area(q.Ring)) / (q.Radius * q.Radius) * Math.Min(1, Math.Abs(Geo.Area(q.Ring)) / 200) * (q.Note.Contains("harvest") || q.Note.Contains("barley") ? 1.3 : 1); if (sc > bestF) { bestF = sc; h = q; } } } if (h == null) { Console.WriteLine($"no {kind} here"); continue; }
            const double R = 36; var sl = About(plan, h.At, R + 10); var land = new Landscape(plan, sl, seed, R, 1); var gf = new GroundField(plan, sl, seed, R, land);
            var m = new MeshBuilder(); var midHp = new HouseParams { Stones = false, StoneDetail = 0, Cell = 1.0 };
            foreach (var b in plan.Near(h.At, 150))
            {
                double d = (Geo.Centroid(b.Ring) - h.At).Len; if (d > 150) continue;
                if (d < 27 ? Civic.Make(m, plan, plan.Site(b), seed) != null : Civic.Far(m, plan, plan.Site(b), seed)) continue;
                if (d < 27) House.Build(m, plan, plan.Site(b), seed, midHp); else House.Far(m, plan, plan.Site(b), seed);
            }
            m.Weights = p => new V3(0, 0, 0); int houses = m.Triangles;
            var st2 = Site(plan, slice, seed, reach, out _); st2.Ground = gf.Height; st2.GroundW = p => gf.At(p).W; st2.Eye = h.At; st2.BuildWithin = 75;
            var r2 = Holdings.Build(m, st2); int mine = m.Triangles - houses; foreach (var q in r2.Made) if (q.Triangles > 0) Console.WriteLine(FormattableString.Invariant($"    near: {q.Kind,-8} {q.Note} {q.Dist:0} m {q.Triangles} tri"));
            gf.Build(m); if (Environment.GetEnvironmentVariable("TEKTON_NOLAND") == null) land.Build(m);
            var dir = Path.Combine(outDir, kind); Directory.CreateDirectory(dir); var o = new V3(h.At.X, gf.Height(h.At), h.At.Y); m.WriteObj(Path.Combine(dir, "slice.obj"), o);
            // an eye-level view from free ground looking across it with the sun to one side, a closer one, and one from above
            double eyeDist = kind == "market" ? 7.5 : kind == "field" ? h.Radius * 0.85 + 2.5 : h.Radius + 3.2;
            V2 eye = h.At + new V2(eyeDist, 0); double best = -1e9;
            foreach (double clear in new[] { 4.5, 3.2, 2.2, 1.3 }) { if (best > -1e8) break;
            for (int a = 0; a < 48; a++) for (double d = eyeDist - 1.5; d <= eyeDist + 3; d += 1.5)
                {
                    var q = h.At + new V2(Math.Cos(a * Math.PI / 24), Math.Sin(a * Math.PI / 24)) * d; if (r2.Covers(q, 0.5)) continue; bool bad = false;
                    foreach (var b in plan.Near(q, 30)) { if (Geo.Inside(b.Ring, q)) bad = true; for (int i = 0; i < b.Ring.Count && !bad; i++) bad = Geo.SegDist(q, b.Ring[i], b.Ring[(i + 1) % b.Ring.Count], out _) < clear; if (bad) break; }
                    if (bad) continue;
                    // not through a house: the way to the middle is open, and there is depth behind
                    double open = 0; for (double t = 0.1; t < 1; t += 0.1) { var w = V2.Lerp(q, h.At, t); foreach (var b in plan.Near(w, 30)) if (Geo.Inside(b.Ring, w)) open -= 5; }
                    foreach (double sw in new[] { -0.4, -0.2, 0.2, 0.4 }) for (double t = 0.15; t < 1; t += 0.15) { var w = q + Holdings.Turn((h.At - q), sw) * t; foreach (var b in plan.Near(w, 30)) if (Geo.Inside(b.Ring, w)) open -= 2.5 * (1 - t); }      // nothing close in the frame's sides
                    foreach (double far in new[] { 12.0, 22, 34 }) { var back = h.At + (h.At - q).Norm * far; foreach (var b in plan.Near(back, 30)) if (Geo.Inside(b.Ring, back)) open -= 1.2; }
                    foreach (var pc in h.Pieces) if (Geo.SegDist(pc.at, q, h.At, out _) < 1.2 && (pc.at - q).Len < 4) open -= 3;      // not from behind a stall
                    double sc = open - Math.Abs(d - eyeDist) * 0.3 + Rng.For("cam" + a, seed, Purpose.Props).Range(0, 0.5);
                    if (sc > best) { best = sc; eye = q; }
                } }
            V3 E(V2 p, double up) => new V3(p.X, gf.Height(p) + up, p.Y);
            var side = (h.At - eye).Norm.Perp; var mid2 = V2.Lerp(eye, h.At, kind == "field" ? 0.3 : 0.5) + side * (h.Radius * 0.3);
            var cams = new List<Camera>
            {
                new Camera { Name = "eye", At = E(eye, 1.62), Look = E(h.At, kind == "field" ? 0.3 : 0.8), Fov = 52 },
                new Camera { Name = "close", At = E(mid2, 1.5), Look = E(h.At - side * (h.Radius * 0.15), 0.45), Fov = 50 },
                new Camera { Name = "over", At = E(h.At + (eye - h.At).Norm * (h.Radius * 0.7 + 3), h.Radius * 1.25 + 8), Look = E(h.At, 0), Fov = 48 },
                new Camera { Name = "high", At = E(h.At + (eye - h.At).Norm * 0.5, h.Radius * 3.0 + 20), Look = E(h.At, 0), Fov = 50 },
            };
            if (kind == "market") for (int k = 0; k < h.Pieces.Count; k++) { var pc = h.Pieces[k].at; var to = (h.At - pc).Norm; cams.Add(new Camera { Name = "p" + k, At = E(pc + to * 3.3 + to.Perp * 1.1, 1.55), Look = E(pc, 0.75), Fov = 50 }); }
            var ci = CultureInfo.InvariantCulture; string P3(V3 v) => string.Format(ci, "[{0:0.###},{1:0.###},{2:0.###}]", v.X - o.X, v.Y - o.Y, -(v.Z - o.Z));
            double az = Math.Atan2(sl.Dir.Y, sl.Dir.X) + (-55.0) * Math.PI / 180; var sun = string.Format(ci, "[{0:0.####},{1:0.####}]", -Math.Cos(az), Math.Sin(az));
            File.WriteAllText(Path.Combine(dir, "frames.json"), $"{{\n \"seed\": {seed},\n \"peak\": {P3(land.Peak)},\n \"sunDir\": {sun},\n \"sunElevation\": 46,\n \"lamps\": [],\n \"hearths\": [],\n \"cameras\": [\n  {string.Join(",\n  ", cams.ConvertAll(cm => $"{{\"name\":\"{cm.Name}\",\"at\":{P3(cm.At)},\"look\":{P3(cm.Look)},\"fov\":{cm.Fov.ToString(ci)}}}"))}\n ]\n}}\n");
            File.WriteAllText(Path.Combine(dir, "trees.json"), "[]\n"); File.WriteAllText(Path.Combine(dir, "instances.json"), "[]\n");
            Console.WriteLine($"{kind}: {h.Id} at {h.Dist:0} m from the home; its scene {m.Triangles} triangles, of them {mine} the holdings within 75 m, {houses} the houses -> {dir}");
        }
        return 0;
    }

    static string Svg(Plan plan, Slice slice, HoldingsSite site, HoldingsResult res)
    {
        double S = 3, R = site.Reach + 15; var c = site.Home; var ci = CultureInfo.InvariantCulture;
        string X(V2 p) => ((p.X - c.X + R) * S).ToString("0.#", ci); string Y(V2 p) => ((c.Y - p.Y + R) * S).ToString("0.#", ci);
        string Pts(IEnumerable<V2> r) { var l = new List<string>(); foreach (var p in r) l.Add(X(p) + "," + Y(p)); return string.Join(" ", l); }
        var w = new StringBuilder($"<svg xmlns='http://www.w3.org/2000/svg' width='{2 * R * S}' height='{2 * R * S}'><rect width='100%' height='100%' fill='#e9e2cf'/>");
        foreach (var st in plan.World.Streets) w.Append($"<polyline points='{Pts(st.Line)}' stroke='#cbb894' stroke-width='{(Holdings.LaneHalf(st) * 2 * S).ToString("0.#", ci)}' fill='none' stroke-linecap='round'/>");
        foreach (var b in plan.Near(c, R * 1.5)) w.Append($"<polygon points='{Pts(b.Ring)}' fill='{(b.Id == slice.HomeId ? "#7a3b2e" : "#8f8676")}'/>");
        foreach (var h in res.Made)
        {
            if (h.Ring != null) w.Append($"<polygon points='{Pts(h.Ring)}' fill='#9fb26a' stroke='#4c5a2c' stroke-width='1.5'/>");
            else foreach (var q in h.Pieces) w.Append($"<circle cx='{X(q.at)}' cy='{Y(q.at)}' r='{(q.radius * S).ToString("0.#", ci)}' fill='{(h.Kind == "market" ? "#d9a441" : h.Kind == "fold" ? "#b0563c" : h.Kind == "sty" ? "#c98aa0" : h.Kind == "hens" ? "#e3d36b" : "#6c8fb5")}' stroke='#333'/>");
            w.Append($"<text x='{X(h.At)}' y='{Y(h.At)}' font-size='11' text-anchor='middle'>{h.Kind}</text>");
        }
        foreach (var a in res.Anchors) w.Append($"<circle cx='{X(new V2(a.At.X, a.At.Z))}' cy='{Y(new V2(a.At.X, a.At.Z))}' r='2' fill='#000'/>");
        var o = site.Home + site.HomeOut * 95; w.Append($"<line x1='{X(c)}' y1='{Y(c)}' x2='{X(o)}' y2='{Y(o)}' stroke='#a33' stroke-dasharray='5 4'/></svg>");
        return w.ToString();
    }
}
