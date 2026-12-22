// Reproducibility probe for the core, outside Unity. It changes nothing in the generator.
//   dotnet run --project core/Tekton.Probe -- survey <world dir> [--seed N] [--name label] [--svg file] [--json file]
//       picks the slice, builds it, builds each building alone and measures it; prints a summary,
//       writes a top-down plot and appends one JSON line of figures.
//   dotnet run --project core/Tekton.Probe -- civic <out dir> [--seed N]
//       builds each civic type alone on a flat test footprint to <out dir>/<type>.obj.
//   dotnet run --project core/Tekton.Probe -- civic-sweep <world dir> [--seed N]
//       runs Civic on every footprint of a world, alone, and checks each stays inside its outline.
//   dotnet run --project core/Tekton.Probe -- house-sweep <world dir> [--seed N]
//       runs House on every footprint of a world, alone, with the same checks as the survey.
//   dotnet run --project core/Tekton.Probe -- hook <world dir> --out <dir> [--seed N] [--houses-only]
//       the picked slice with Civic where it takes a footprint and House otherwise, for a grey render.
//   dotnet run --project core/Tekton.Probe -- building <world dir> <building id> [--seed N]
//       one footprint: ring, edge kinds, and where House's geometry leaves the ring.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Tekton;
using Tekton.Probe;

Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
string Opt(string k, string d) { int i = Array.IndexOf(args, k); return i >= 0 && i + 1 < args.Length ? args[i + 1] : d; }
if (args.Length >= 2 && args[0] == "wonders") return WonderDemo.Run(args[1], ulong.Parse(Opt("--seed", "1")));
if (args.Length >= 2 && args[0] == "civic") return CivicDemo.Run(args[1], ulong.Parse(Opt("--seed", "1")));
if (args.Length >= 2 && args[0] == "hook") return HookPreview.Run(args[1], Opt("--out", "hook-preview"), ulong.Parse(Opt("--seed", "1")), Array.IndexOf(args, "--houses-only") >= 0);
if (args.Length >= 2 && args[0] == "house-sweep") return HouseSweep.Run(args[1], ulong.Parse(Opt("--seed", "1")));
if (args.Length >= 2 && args[0] == "civic-sweep") return CivicSweep.Run(args[1], ulong.Parse(Opt("--seed", "1")));
if (args.Length >= 2 && args[0] == "stream") return StreamProbe.Run(args[1], ulong.Parse(Opt("--seed", "1")), double.Parse(Opt("--metres", "200")));
if (args.Length >= 3 && args[0] == "building") return Inspect.Run(args[1], args[2], ulong.Parse(Opt("--seed", "1")));
if (args.Length < 2 || args[0] != "survey") { Console.Error.WriteLine("usage: survey <world dir> [--seed N] [--name label] [--svg file] [--json file] | civic <out dir> | civic-sweep <world dir> | house-sweep <world dir> | hook <world dir> --out <dir> [--houses-only] | building <world dir> <id>"); return 2; }

ulong seed = ulong.Parse(Opt("--seed", "1")); string name = Opt("--name", Path.GetFileName(args[1].TrimEnd('/')));
var sw = Stopwatch.StartNew();
var world = World.Load(args[1]); var plan = new Plan(world);
double loadMs = sw.Elapsed.TotalMilliseconds; sw.Restart();
var slice = Slice.Pick(plan);
double pickMs = sw.Elapsed.TotalMilliseconds;
var roles = new SortedDictionary<string, int>(StringComparer.Ordinal);
foreach (var b in world.Buildings) roles[b.Role] = roles.TryGetValue(b.Role, out var n0) ? n0 + 1 : 1;
Console.WriteLine($"== {name} seed {seed}: {world.Buildings.Count} buildings ({string.Join(" ", roles.Select(kv => kv.Key + " " + kv.Value))}), {world.Streets.Count} streets; load {loadMs:0} ms, pick {pickMs:0} ms");
double relief = 0; { double lo = 1e9, hi = -1e9; if (world.Height.D != null) foreach (var d in world.Height.D) { lo = Math.Min(lo, d); hi = Math.Max(hi, d); } relief = world.Height.D != null ? (hi - lo) * world.Height.Q : 0; }
if (slice == null) { Console.WriteLine("picker: NO SLICE"); if (Opt("--json", null) != null) File.AppendAllText(Opt("--json", null), $"{{\"place\":\"{name}\",\"seed\":{seed},\"slice\":false,\"buildings\":{world.Buildings.Count},\"relief\":{relief:0.#}}}\n"); return 1; }

int houseFronts = slice.Fronting.Count(b => b.Role == "house");
Console.WriteLine($"picker: street {slice.Street.Id} ({slice.Street.Kind}{(slice.Street.Tag != null ? " " + slice.Street.Tag : "")}, {slice.Street.Width:0.#} m wide) score {slice.Score:0.00}; fronting {slice.Fronting.Count} ({houseFronts} houses), around {slice.Around.Count}");

sw.Restart(); TownResult town = null; string crash = null;
try { town = Town.BuildSlice(plan, slice, seed); } catch (Exception ex) { crash = ex.ToString(); }
double buildMs = sw.Elapsed.TotalMilliseconds;
if (crash != null) { Console.WriteLine("CRASH in Town.BuildSlice: " + crash); }
MeshStats ms = town != null ? Checks.Mesh(town.Mesh) : new MeshStats();
int strays = 0; V3 strayAt = default; bool citadelOnMap = false;
if (town != null)
{
    strays = Checks.Strays(town.Mesh, plan, 0.6, out strayAt);
    Console.WriteLine($"slice mesh: {ms.Triangles} triangles in {buildMs:0} ms; NaN {ms.NaN}, zero-area {ms.ZeroArea}, flipped {ms.Flipped}, bad index {ms.BadIndex}; walls beside no footprint {strays}{(strays > 0 ? $" (first at {strayAt.X:0.0},{strayAt.Z:0.0})" : "")}");
    if (strays > 0) { Building nb = null; double nd = 1e9; var q = new V2(strayAt.X, strayAt.Z); foreach (var b in plan.Near(q, 80)) { var d = Checks.Outside(b.Ring, q); if (d < nd) { nd = d; nb = b; } } Console.WriteLine($"  first stray is {nd:0.0} m from {(nb != null ? nb.Id + " " + nb.Role + " " + Math.Abs(Geo.Area(nb.Ring)).ToString("0") + " m2, " + nb.Ring.Count + " corners" : "any footprint")}, {(q - slice.Centre).Len:0} m from the slice centre"); }
    { double up = 0, down = 0; if (town.Mesh.Parts.TryGetValue("land", out var lp)) for (int t = 0; t + 2 < lp.Tri.Count; t += 3) { var n = V3.Cross(lp.P[lp.Tri[t + 1]] - lp.P[lp.Tri[t]], lp.P[lp.Tri[t + 2]] - lp.P[lp.Tri[t]]); if (n.Y > 0) up++; else down++; } Console.WriteLine($"  land triangles wound facing up {up}, down {down}"); }
    Console.WriteLine("  by material: " + string.Join(" ", ms.ByMaterial.Select(kv => kv.Key + " " + kv.Value)));
    Console.WriteLine("  zero-area by material: " + string.Join(" ", ms.ZeroBy.Select(kv => kv.Key + " " + kv.Value)) + "; flipped by material: " + string.Join(" ", ms.FlippedBy.Select(kv => kv.Key + " " + kv.Value)));
    var land = new Landscape(plan, slice, seed, 70, 1);
    foreach (var s in new[] { 1.0, -1.0 }) { var l2 = new Landscape(plan, slice, seed, 70, s); if (Math.Abs(l2.CitadelAt.X) < world.Half + 60 && Math.Abs(l2.CitadelAt.Y) < world.Half + 60) citadelOnMap = true; }
    double edge = Math.Min(world.Half - Math.Abs(slice.Centre.X), world.Half - Math.Abs(slice.Centre.Y));
    Console.WriteLine($"  slice centre {slice.Centre}, {edge:0} m from the map's edge{(citadelOnMap ? "; a citadel site (one of the two sides) falls ON the mapped square" : "")}");
}

// doors as built, against the finished ground a metre in front (the lane as dug, not the raw terrain)
int noDoor = 0, highDoor = 0, lowDoor = 0; double worstDoor = 0; string worstId = null; var doorNotes = new List<string>();
if (town != null)
{
    foreach (var b in slice.Around) if (b.Role != "agora" && !town.Doors.Exists(d => d.id == b.Id)) { noDoor++; if (doorNotes.Count < 12) doorNotes.Add($"  {b.Id} {b.Role} {Math.Abs(Geo.Area(b.Ring)):0} m2{(b.Small ? " small" : "")}: no door ({string.Join(" ", plan.Site(b).Edges.Where(e => e.Length > 0.05).Select(e => e.Kind + " " + e.Length.ToString("0.0")))})"); }
    foreach (var d in town.Doors) { double up = d.at.Y - town.Ground(new V2(d.at.X + d.outward.X, d.at.Z + d.outward.Z)); if (up > 0.9) highDoor++; if (up < -0.3) lowDoor++; if (up > worstDoor) { worstDoor = up; worstId = d.id; } }
    Console.WriteLine($"doors as built: {town.Doors.Count}; sill over 0.9 m above the finished ground {highDoor}, sunk over 0.3 m {lowDoor}, highest {worstDoor:0.0} m ({worstId}); buildings with no door {noDoor}");
    foreach (var s in doorNotes) Console.WriteLine(s);
}
town = null; GC.Collect();   // a whole slice is over a gigabyte in memory
Console.WriteLine($"picker why: {slice.Parts}; street {slice.Street.Width:0.0} of the map's {slice.Street.MapWidth:0.0} m, relief under the street stretch {Math.Abs(world.Height.At(Geo.At(slice.Street.Line, slice.S0, out _)) - world.Height.At(Geo.At(slice.Street.Line, slice.S1, out _))):0.0} m");
// each building alone, as Town builds it: Civic where it takes the footprint, House otherwise (Civic stands on
// ashlar and has open courts, so the wall-base and roof-cover checks are only for houses)
var civic = new HashSet<string>();
HouseResult AsBuilt(MeshBuilder m, Plan pl, Site st, ulong sd, bool gal)
{
    var cv = Civic.Make(m, pl, st, sd); if (cv == null) return House.Build(m, pl, st, sd, gallery: gal);
    civic.Add(st.B.Id); var h = new HouseResult { Floors = 1 }; foreach (var d in cv.Doors) h.Doors.Add((d.at, d.outward, d.width)); return h;
}
var reps = new List<BuildingReport>();
foreach (var b in slice.Around) reps.Add(Checks.Building(plan, b, seed, AsBuilt));
double[] areas = reps.Select(r => r.Area).OrderBy(a => a).ToArray();
double Q(double q) => areas.Length == 0 ? 0 : areas[Math.Min(areas.Length - 1, (int)(q * areas.Length))];
int f1 = reps.Count(r => r.Floors == 1), f2 = reps.Count(r => r.Floors == 2);
int big = reps.Count(r => r.Area > 400);
Console.WriteLine($"buildings {reps.Count}: area min {Q(0):0} / median {Q(0.5):0} / p90 {Q(0.9):0} / max {areas.LastOrDefault():0} m2, {big} over 400 m2; floors 1:{f1} 2:{f2}; map eave heights {reps.Select(r => r.MapHeight).DefaultIfEmpty().Min():0.#}-{reps.Select(r => r.MapHeight).DefaultIfEmpty().Max():0.#} m; world relief {relief:0} m");
var issues = new List<string>();
foreach (var r in reps)
{
    var p = new List<string>();
    if (r.Error != null) p.Add("EXCEPTION " + r.Error);
    else
    {
        if (r.Triangles == 0) p.Add("no geometry");
        if (r.Mesh.NaN > 0) p.Add($"NaN {r.Mesh.NaN}");
        if (r.WallOut > 0.30) p.Add($"wall {r.WallOut:0.00} m outside footprint");
        if (r.AllOut > 2.3) p.Add($"parts {r.AllOut:0.00} m outside footprint");
        if (!r.RoofOk && !civic.Contains(r.Id)) p.Add($"roof covers {r.RoofCover * 100:0}% of footprint");
        if (r.DoorDrop > 0.9) p.Add($"door sill {r.DoorDrop:0.0} m above the lane");
        if (r.Floating > 0.05 && !civic.Contains(r.Id)) p.Add($"wall base floats {r.Floating:0.00} m");
        if (r.Buried > 3.0) p.Add($"wall base buried {r.Buried:0.0} m");
        if (r.StreetIn > 1.0) p.Add($"street {r.StreetInId} runs {r.StreetIn:0.0} m into the footprint");
        if (r.Fronts == 0 && r.Doors == 0) p.Add("no front, no door");
        if (r.Mesh.ZeroArea > 0) p.Add($"zero-area tris {r.Mesh.ZeroArea}");
        if (r.Mesh.Flipped > 0) p.Add($"flipped tris {r.Mesh.Flipped}");
    }
    if (p.Count > 0) issues.Add($"  {r.Id} {r.Role} {r.Area:0} m2 relief {r.Relief:0.0} m: {string.Join("; ", p)}");
}
int C(Func<BuildingReport, bool> f) => reps.Count(f);
Console.WriteLine($"checks: exceptions {C(r => r.Error != null)}, no geometry {C(r => r.Error == null && r.Triangles == 0)}, wall >0.3 m out {C(r => r.WallOut > 0.30)}, roof not covering the footprint once {C(r => r.Error == null && !r.RoofOk && !civic.Contains(r.Id))}, door sill >0.9 m up {C(r => r.DoorDrop > 0.9)}, base floating {C(r => r.Floating > 0.05 && !civic.Contains(r.Id))}, buried >3 m {C(r => r.Buried > 3)}, street >1 m inside {C(r => r.StreetIn > 1.0)}, no front and no door {C(r => r.Error == null && r.Fronts == 0 && r.Doors == 0)}");
int unpaired = Checks.UnpairedParty(plan, slice.Around, out int parties);
Console.WriteLine($"plan: party edges {parties}, one-sided {unpaired}; max wall out {reps.Select(r => r.WallOut).DefaultIfEmpty().Max():0.00} m, max any-part out {reps.Select(r => r.AllOut).DefaultIfEmpty().Max():0.00} m, max relief under one footprint {reps.Select(r => r.Relief).DefaultIfEmpty().Max():0.0} m");
foreach (var s in issues.Take(40)) Console.WriteLine(s);
if (issues.Count > 40) Console.WriteLine($"  ... {issues.Count - 40} more");

var json = Opt("--json", null);
if (json != null)
{
    string J(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    File.AppendAllText(json, "{" + string.Join(",", new[] {
        $"\"place\":\"{name}\"", $"\"seed\":{seed}", "\"slice\":true", $"\"street\":\"{slice.Street.Id}\"", $"\"kind\":\"{slice.Street.Kind}{(slice.Street.Tag != null ? " " + slice.Street.Tag : "")}\"",
        $"\"fronting\":{slice.Fronting.Count}", $"\"houseFronts\":{houseFronts}", $"\"around\":{reps.Count}", $"\"worldBuildings\":{world.Buildings.Count}",
        $"\"areaMin\":{J(Q(0))}", $"\"areaMed\":{J(Q(0.5))}", $"\"areaP90\":{J(Q(0.9))}", $"\"areaMax\":{J(areas.LastOrDefault())}", $"\"over400\":{big}", $"\"floors1\":{f1}", $"\"floors2\":{f2}",
        $"\"triangles\":{ms.Triangles}", $"\"ms\":{J(buildMs)}", $"\"nan\":{ms.NaN}", $"\"zeroArea\":{ms.ZeroArea}", $"\"flipped\":{ms.Flipped}", $"\"strays\":{strays}", $"\"crash\":{(crash != null ? "true" : "false")}",
        $"\"exceptions\":{C(r => r.Error != null)}", $"\"wallOut\":{C(r => r.WallOut > 0.30)}", $"\"roofBad\":{C(r => r.Error == null && !r.RoofOk && !civic.Contains(r.Id))}", $"\"doorHigh\":{C(r => r.DoorDrop > 0.9)}",
        $"\"floating\":{C(r => r.Floating > 0.05 && !civic.Contains(r.Id))}", $"\"buried\":{C(r => r.Buried > 3)}", $"\"streetIn\":{C(r => r.StreetIn > 1.0)}", $"\"noFront\":{C(r => r.Error == null && r.Fronts == 0 && r.Doors == 0)}",
        $"\"relief\":{J(relief)}", $"\"maxFootRelief\":{J(reps.Select(r => r.Relief).DefaultIfEmpty().Max())}", $"\"partyOneSided\":{unpaired}", $"\"party\":{parties}", $"\"civic\":{civic.Count}", $"\"noDoor\":{noDoor}", $"\"doorHighBuilt\":{highDoor}", $"\"doorWorst\":{J(worstDoor)}", $"\"width\":{J(slice.Street.Width)}", $"\"closed\":{J(slice.Closed)}", $"\"peakMB\":{Process.GetCurrentProcess().PeakWorkingSet64 / 1048576}", $"\"citadelOnMap\":{(citadelOnMap ? "true" : "false")}" }) + "}\n");
}

var svg = Opt("--svg", null);
if (svg != null)
{
    double S = 5, R = slice.Radius + 20; var c = slice.Centre; var bad = new Dictionary<string, BuildingReport>(); foreach (var r in reps) bad[r.Id] = r;
    string X(V2 p) => ((p.X - c.X + R) * S).ToString("0.#"); string Y(V2 p) => ((c.Y - p.Y + R) * S).ToString("0.#");
    string Pts(IList<V2> l) => string.Join(" ", l.Select(p => X(p) + "," + Y(p)));
    var w = new StringBuilder($"<svg xmlns='http://www.w3.org/2000/svg' width='{2 * R * S:0}' height='{2 * R * S:0}'><rect width='100%' height='100%' fill='#efe6d2'/>");
    foreach (var l in world.Lots) if ((Geo.Centroid(l.Ring) - c).Len < R + 80) w.Append($"<polygon points='{Pts(l.Ring)}' fill='#cdd3a0'/>");
    foreach (var st in world.Streets) if (Geo.LineDist(c, st.Line, out _, out _) < R * 1.5) w.Append($"<polyline points='{Pts(st.Line)}' stroke='{(st == slice.Street ? "#b08850" : st.Kind == "trail" ? "#ddd0b4" : "#cbbd9f")}' stroke-width='{st.Width * S:0.#}' fill='none' stroke-linecap='round' stroke-linejoin='round'/>");
    foreach (var b in plan.Near(c, R * 1.5))
    {
        bool inSlice = bad.TryGetValue(b.Id, out var r); bool front = slice.Fronting.Contains(b);
        bool flagged = inSlice && (r.Error != null || r.WallOut > 0.3 || !r.RoofOk && !civic.Contains(r.Id) || r.StreetIn > 1 || r.DoorDrop > 0.9);
        string fill = !inSlice ? "#d8d2c4" : b.Role == "house" ? (front ? "#d9b98a" : "#c9b79a") : b.Role == "stoa" ? "#9fb7c9" : b.Role == "sanctuary" ? "#c9a0c4" : b.Role == "agora" ? "#a9c9a0" : "#c9c39a";
        w.Append($"<polygon points='{Pts(b.Ring)}' fill='{fill}' stroke='{(flagged ? "#d00" : "#6b5f4c")}' stroke-width='{(flagged ? 3 : 0.8)}'/>");
        if (inSlice) foreach (var e in plan.Site(b).Edges) if (e.Kind != EdgeKind.Side) w.Append($"<line x1='{X(e.A)}' y1='{Y(e.A)}' x2='{X(e.B)}' y2='{Y(e.B)}' stroke='{(e.Kind == EdgeKind.Front ? "#c0392b" : "#2b6cb0")}' stroke-width='2.5'/>");
    }
    foreach (var t in slice.Trees) w.Append($"<circle cx='{X(t.At)}' cy='{Y(t.At)}' r='{t.Size * 0.3 * S:0.#}' fill='#5f7344' fill-opacity='0.5'/>");
    var a = Geo.At(slice.Street.Line, slice.S0, out _); var z = Geo.At(slice.Street.Line, slice.S1, out _);
    w.Append($"<line x1='{X(a)}' y1='{Y(a)}' x2='{X(z)}' y2='{Y(z)}' stroke='#000' stroke-width='3' stroke-dasharray='8 5'/>");
    w.Append($"<circle cx='{R * S:0}' cy='{R * S:0}' r='{slice.Radius * S:0}' fill='none' stroke='#000' stroke-width='1' stroke-dasharray='3 6'/>");
    w.Append($"<text x='10' y='24' font-family='sans-serif' font-size='20'>{name}: {slice.Street.Kind} {slice.Street.Id}, {reps.Count} buildings, {slice.Fronting.Count} fronting. red line front, blue party, red outline flagged</text></svg>");
    File.WriteAllText(svg, w.ToString());
}
return crash != null || ms.NaN > 0 ? 3 : 0;
