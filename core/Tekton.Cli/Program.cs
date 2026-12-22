// Command line for the core, outside Unity:
//   dotnet run --project core/Tekton.Cli -- slice <world dir> [--seed N] [--street id] [--at x,y] [--home [--home-reach m]] [--radius m] [--out dir] [--density x]
//   dotnet run --project core/Tekton.Cli -- picks <world dir> [--at x,y]     the ten best streets and why
//   dotnet run --project core/Tekton.Cli -- scatter <world dir> [--seed N] [--street id] [--density x] [--plot file.json] [--check-scatter]
// `scatter` places the scanned objects only (no mesh): --plot writes the plan and every instance for
// tools/scatter/plot.py, --check-scatter tests the placement rules and exits 1 if one is broken.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using Tekton;

Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length < 2 || (args[0] != "zoom" && args[0] != "air" && args[0] != "near" && args[0] != "holdings" && args[0] != "slice" && args[0] != "scatter" && args[0] != "picks")) { Console.Error.WriteLine("usage: slice|scatter|picks <world dir> [--seed N] [--street id] [--at x,y] [--out dir] [--density x] [--plot file.json] [--check-scatter]"); return 2; }
string Opt(string k, string d) { int i = Array.IndexOf(args, k); return i >= 0 && i + 1 < args.Length ? args[i + 1] : d; }
var world = World.Load(args[1]);
var plan = new Plan(world);
if (args[0] == "zoom") return ZoomBake.Run(world, plan, ulong.Parse(Opt("--seed", "1")), double.Parse(Opt("--home-reach", "400")), Opt("--out", "tools/zoom/bake"));   // see docs/ZOOM.md
if (args[0] == "air") return AirBake.Run(world, plan, ulong.Parse(Opt("--seed", "1")), double.Parse(Opt("--home-reach", "400")), Opt("--out", "tools/zoom/bake"), Array.IndexOf(args, "--stats") >= 0);   // see docs/ZOOM.md
if (args[0] == "holdings") return HoldingsCli.Run(world, plan, ulong.Parse(Opt("--seed", "1")), Opt("--plan", null), Opt("--out", null), Opt("--only", null), double.Parse(Opt("--reach", "170"), CultureInfo.InvariantCulture));   // see docs/HOLDINGS.md
V2? near = null;   // plan metres from the world's origin: pulls the pick towards a player's own door
if (Opt("--at", null) is string at) { var q = at.Split(','); near = new V2(double.Parse(q[0]), double.Parse(q[1])); }
if (args[0] == "picks")
{
    var ranked = Slice.Rank(plan, near: near); foreach (var s in ranked.GetRange(0, Math.Min(10, ranked.Count))) Console.WriteLine($"{s.Score,6:0.00} {s.Street.Id} {s.Street.Kind} {s.Street.Tag} {s.Street.Width:0.0} of {s.Street.MapWidth:0.0} m, at {s.Centre}, fronting {s.Fronting.Count}: {s.Parts}");
    return ranked.Count > 0 ? 0 : 1;
}
// --home: the slice round the player's own building, at the world's origin. --home-reach and --at only
// help with test worlds, whose origin is a landmark: how far to look for a house, and from where.
// --radius: how far out buildings are built in full (70 m); beyond it they are the simple far kind. Smaller is lighter for a check render.
double radius = double.Parse(Opt("--radius", "70"));
bool homeMode = args[0] == "near" || Array.IndexOf(args, "--home") >= 0;
var slice = homeMode ? Slicer.Home(plan, ulong.Parse(Opt("--seed", "1")), radius, double.Parse(Opt("--home-reach", args[0] == "near" ? "400" : "40")), at: near) : Slice.Pick(plan, radius: radius, streetId: Opt("--street", null), near: near);
if (slice == null && homeMode) { Console.Error.WriteLine("no home found: no house-sized building within reach of the world's origin, or no street on the map"); return 1; }
if (slice == null) { Console.Error.WriteLine(world.Buildings.Count == 0 ? "no slice found: the map has no buildings here" : "no slice found: no street of 44 m or more has a building facing it"); return 1; }
Console.WriteLine(homeMode ? $"home {slice.HomeId}, front {slice.HomeFront} facing {slice.HomeOut}" : $"why: {slice.Parts}");
Console.WriteLine($"street {slice.Street.Id} ({slice.Street.Kind}{(slice.Street.Tag != null ? " " + slice.Street.Tag : "")}) s {slice.S0:0}-{slice.S1:0} m, centre {slice.Centre}, heading {slice.Dir}, score {slice.Score:0.00}");
Console.WriteLine($"fronting {slice.Fronting.Count}: {string.Join(" ", slice.Fronting.ConvertAll(b => b.Id + ":" + b.Role))}");
Console.WriteLine($"around {slice.Around.Count} buildings, {slice.Lots.Count} lots, {slice.Trees.Count} trees");
var outDir = Opt("--out", null);
ulong seed = ulong.Parse(Opt("--seed", "1"));
if (args[0] == "near") return NearBake.Run(plan, slice, seed, double.Parse(Opt("--keep", "110")), outDir ?? "tools/zoom/bake/near");   // the zoom's street level, docs/ZOOM.md
double density = double.Parse(Opt("--density", "1"), CultureInfo.InvariantCulture);
if (args[0] == "scatter") return ScatterCheck.Run(plan, slice, seed, density, Opt("--plot", null), Array.IndexOf(args, "--check-scatter") >= 0);
if (outDir != null)
{
    Directory.CreateDirectory(outDir);
    var t0 = DateTime.Now;
    Landscape.FallbackBoats = Environment.GetEnvironmentVariable("TEKTON_FAB") == null;   // the scanned boats stand in for the built hulls
    Town.ListTrees = Array.IndexOf(args, "--list-trees") >= 0;   // trees.json, for whole tree models, instead of modelled trees
    if (Environment.GetEnvironmentVariable("TEKTON_LOOK") is string lk && lk.Contains(','))      // plan metres: a working place to stand by, made as finely as the home
    {
        var lq = lk.Split(','); var look = new V2(double.Parse(lq[0], CultureInfo.InvariantCulture), double.Parse(lq[1], CultureInfo.InvariantCulture)); slice.Look = look;
        foreach (var b in plan.Near(look, 34)) if ((Geo.Centroid(b.Ring) - look).Len < 26 && !slice.Around.Contains(b)) slice.Around.Add(b);
        slice.Around.Sort((x, y) => string.CompareOrdinal(x.Id, y.Id));
    }
    var town = Town.BuildSlice(plan, slice, seed, density: density);
    if (slice.HomeId != null) Views.Home(town, plan, slice);
    Views.Clear(town, slice);
    Views.Trees(town, slice);
    Views.Place(town, plan, slice);
    foreach (var hq in town.Holdings.Made) Console.WriteLine(FormattableString.Invariant($"holding {hq.Kind} {hq.Note} at {hq.At.X:0.0},{hq.At.Y:0.0} r {hq.Radius:0.0}, {(hq.At - slice.HomeFront).Len:0} m from home, {hq.Triangles} triangles"));
    Views.NearGround(town, slice);
    if (slice.Look is V2 lookAt && Environment.GetEnvironmentVariable("TEKTON_KEEP") is string keepS)      // a small machine: only the plants near the place looked at
    {
        double keep = double.Parse(keepS, CultureInfo.InvariantCulture); var pc = town.Cameras.Find(q => q.Name == "place"); if (pc != null) lookAt = V2.Lerp(new V2(pc.At.X, pc.At.Z), lookAt, 0.5);
        foreach (var name in new[] { "turf", "grass", "straw", "broadleaf", "moss", "herb", "flower" })
        {
            if (!town.Mesh.Parts.TryGetValue(name, out var pt)) continue; var to = new int[pt.P.Count]; var np = new List<V3>(); var nn = new List<V3>(); var nu = new List<V2>(); var nw = new List<V3>(); var tri = new List<int>();
            for (int t = 0; t + 2 < pt.Tri.Count; t += 3)
            {
                var v = pt.P[pt.Tri[t]]; if ((new V2(v.X, v.Z) - lookAt).Len > keep) continue;
                for (int q = 0; q < 3; q++) { int i = pt.Tri[t + q]; if (to[i] == 0) { np.Add(pt.P[i]); nn.Add(pt.N[i]); nu.Add(pt.UV[i]); nw.Add(pt.W[i]); to[i] = np.Count; } tri.Add(to[i] - 1); }
            }
            void Swap<T>(List<T> l, List<T> by) { l.Clear(); l.AddRange(by); }
            Swap(pt.P, np); Swap(pt.N, nn); Swap(pt.UV, nu); Swap(pt.W, nw); Swap(pt.Tri, tri);
        }
    }
    town.Mesh.WriteObj(Path.Combine(outDir, "slice.obj"), town.Origin);
    var ci = CultureInfo.InvariantCulture; var o = town.Origin;
    string P3(V3 v) => string.Format(ci, "[{0:0.###},{1:0.###},{2:0.###}]", v.X - o.X, v.Y - o.Y, -(v.Z - o.Z));
    var cams = string.Join(",\n  ", town.Cameras.ConvertAll(cm => $"{{\"name\":\"{cm.Name}\",\"at\":{P3(cm.At)},\"look\":{P3(cm.Look)},\"fov\":{cm.Fov.ToString(ci)}}}"));
    var sun = string.Format(ci, "[{0:0.####},{1:0.####}]", town.SunPlanDir.X, -town.SunPlanDir.Y);
    File.WriteAllText(Path.Combine(outDir, "frames.json"), $"{{\n \"note\": \"file axes: x east, y up, z south (OBJ). sun: plan direction light travels, elevation 46 deg\",\n \"seed\": {seed},\n \"street\": \"{slice.Street.Id}\",\n {$"\"peak\": [{(town.Peak.X - town.Origin.X).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}, {(town.Peak.Y - town.Origin.Y).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}, {(-(town.Peak.Z - town.Origin.Z)).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}],\n "}{(slice.HomeId != null ? $"\"home\": \"{slice.HomeId}\",\n " : "")}\"sunDir\": {sun},\n \"sunElevation\": 46,\n \"lamps\": [{string.Join(",", town.Lamps.ConvertAll(q => $"{{\"at\":{P3(q.At)},\"strength\":{q.Strength.ToString(ci)},\"size\":{q.Size.ToString(ci)},\"door\":{P3(q.Door)},\"out\":{P3(q.Out + o)},\"half\":[{q.HalfWidth.ToString(ci)},{q.HalfHeight.ToString(ci)}]}}"))}],\n \"hearths\": [{string.Join(",", town.Hearths.ConvertAll(P3))}],\n \"cameras\": [\n  {cams}\n ]\n}}\n");
    File.WriteAllText(Path.Combine(outDir, "trees.json"), "[" + string.Join(",\n", town.Trees.ConvertAll(q => $"{{\"kind\":\"{q.Kind}\",\"at\":{P3(q.At)},\"size\":{q.Size.ToString("0.##", ci)},\"yaw\":{q.Yaw.ToString("0.###", ci)},\"great\":{(q.Great ? "true" : "false")}}}")) + "]\n");
    var called = Callings.For(world, slice.HomeId); var lines = new System.Collections.Generic.List<string>();
    foreach (var b in slice.Around) if (called.TryGetValue(b.Id, out var nb)) lines.Add($"{{\"house\":\"{b.Id}\",\"calling\":\"{nb.Calling.Name}\",\"gives\":\"{nb.Calling.Gives}\",\"needs\":[{string.Join(",", Array.ConvertAll(nb.Needs, q => "\"" + q + "\""))}]}}");
    File.WriteAllText(Path.Combine(outDir, "neighbours.json"), "[" + string.Join(",\n", lines) + "]\n");
    // where the scanned objects go (the renderer supplies their meshes from the private library)
    var placed = town.Placed;
    File.WriteAllText(Path.Combine(outDir, "instances.json"), Scatter.ToJson(placed, town.Origin));
    Console.WriteLine($"placed {placed.Count} scanned objects");
    foreach (var wd in town.Wonders) Console.WriteLine($"wonder {wd.Kind} good={wd.Good} at ({wd.At.X - o.X:0.0}, {wd.At.Y - o.Y:0.0}, {-(wd.At.Z - o.Z):0.0})");
    Console.WriteLine($"slice: {town.Houses} buildings, {town.Mesh.Triangles} triangles, materials {string.Join(",", town.Mesh.Parts.Keys)} ({(DateTime.Now - t0).TotalMilliseconds:0} ms) -> {outDir}");
}
var svg = Opt("--svg", null);
if (svg != null)
{
    double S = 6, R = slice.Radius; var c = slice.Centre;
    string X(V2 p) => ((p.X - c.X + R) * S).ToString("0.#");
    string Y_(V2 p) => ((c.Y - p.Y + R) * S).ToString("0.#");
    var w = new System.Text.StringBuilder($"<svg xmlns='http://www.w3.org/2000/svg' width='{2 * R * S}' height='{2 * R * S}'><rect width='100%' height='100%' fill='#efe6d2'/>");
    foreach (var l in slice.Lots) w.Append($"<polygon points='{string.Join(" ", l.Ring.ConvertAll(p => X(p) + "," + Y_(p)))}' fill='#cdd3a0'/>");
    foreach (var st in world.Streets) w.Append($"<polyline points='{string.Join(" ", st.Line.ConvertAll(p => X(p) + "," + Y_(p)))}' stroke='{(st == slice.Street ? "#b08850" : "#cbbd9f")}' stroke-width='{st.Width * S}' fill='none' stroke-linecap='round'/>");
    foreach (var b in slice.Around)
    {
        var site = plan.Site(b);
        w.Append($"<polygon points='{string.Join(" ", b.Ring.ConvertAll(p => X(p) + "," + Y_(p)))}' fill='{(slice.Fronting.Contains(b) ? "#d9c3a0" : "#c9b79a")}'/>");
        foreach (var e in site.Edges) w.Append($"<line x1='{X(e.A)}' y1='{Y_(e.A)}' x2='{X(e.B)}' y2='{Y_(e.B)}' stroke='{(e.Kind == EdgeKind.Front ? "#c0392b" : e.Kind == EdgeKind.Party ? "#2b6cb0" : "#555")}' stroke-width='{(e.Kind == EdgeKind.Side ? 1.5 : 4)}'/>");
    }
    foreach (var t in slice.Trees) w.Append($"<circle cx='{X(t.At)}' cy='{Y_(t.At)}' r='{t.Size * 0.4 * S}' fill='#5f734488'/>");
    var a = Geo.At(slice.Street.Line, slice.S0, out _); var z = Geo.At(slice.Street.Line, slice.S1, out _);
    w.Append($"<line x1='{X(a)}' y1='{Y_(a)}' x2='{X(z)}' y2='{Y_(z)}' stroke='#000' stroke-width='2' stroke-dasharray='6 4'/></svg>");
    File.WriteAllText(svg, w.ToString());
}
return 0;
