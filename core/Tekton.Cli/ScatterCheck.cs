// Checks on where stone and growth are placed, and a dump of the plan for tools/scatter/plot.py.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Tekton;

static class ScatterCheck
{
    static readonly HashSet<string> Growth = new HashSet<string> { "rock", "rubble", "stone", "shrub", "grass", "tallgrass" };

    static List<(V3 at, V3 outward, double width, string id)> Doors(Plan plan, Slice slice, ulong seed)
    {
        var doors = new List<(V3 at, V3 outward, double width, string id)>(); var scratch = new MeshBuilder();
        foreach (var b in slice.Around) foreach (var d in House.Build(scratch, plan, plan.Site(b), seed).Doors) doors.Add((d.at, d.outward, d.width, b.Id));
        return doors;
    }

    public static int Run(Plan plan, Slice slice, ulong seed, double density, string plot, bool check)
    {
        var ci = CultureInfo.InvariantCulture; var doors = Doors(plan, slice, seed);
        var t0 = DateTime.Now;
        var placed = Scatter.Build(plan, slice, seed, doors, density);
        double ms = (DateTime.Now - t0).TotalMilliseconds;
        var count = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var p in placed) { count.TryGetValue(p.Kind, out int n); count[p.Kind] = n + 1; }
        var line = new List<string>(); foreach (var kv in count) line.Add($"{kv.Key} {kv.Value}");
        Console.WriteLine($"placed {placed.Count} in {ms:0} ms: {string.Join(", ", line)}");

        if (plot != null)
        {
            var c = slice.Centre; var s = new StringBuilder("{\n");
            string P(V2 p) => string.Format(ci, "[{0:0.###},{1:0.###}]", p.X - c.X, p.Y - c.Y);
            string Ring(IList<V2> r) { var l = new List<string>(); foreach (var p in r) l.Add(P(p)); return "[" + string.Join(",", l) + "]"; }
            bool NearC(IList<V2> r) { foreach (var p in r) if ((p - c).Len < 110) return true; return false; }
            var hero = new List<V2>(); for (double u = slice.S0; u <= slice.S1; u += 2) hero.Add(Geo.At(slice.Street.Line, u, out _));
            s.Append($" \"hero\": {Ring(hero)},\n \"dir\": {string.Format(ci, "[{0:0.####},{1:0.####}]", slice.Dir.X, slice.Dir.Y)},\n");
            var items = new List<string>();
            foreach (var st in plan.World.Streets) if (NearC(st.Line)) items.Add($"{{\"w\":{st.Width.ToString(ci)},\"half\":{Math.Min(st.Width / 2, 1.8).ToString(ci)},\"line\":{Ring(st.Line)}}}");
            s.Append($" \"streets\": [{string.Join(",\n  ", items)}],\n"); items.Clear();
            foreach (var b in plan.Near(c, 110)) if (NearC(b.Ring)) items.Add(Ring(b.Ring));
            s.Append($" \"buildings\": [{string.Join(",\n  ", items)}],\n"); items.Clear();
            foreach (var l in plan.World.Lots) if (l.Ring != null && NearC(l.Ring)) items.Add(Ring(l.Ring));
            s.Append($" \"lots\": [{string.Join(",\n  ", items)}],\n"); items.Clear();
            foreach (var t in plan.World.Trees) if ((t.At - c).Len < 110) items.Add(string.Format(ci, "[{0:0.##},{1:0.##},{2:0.##}]", t.At.X - c.X, t.At.Y - c.Y, t.Size));
            s.Append($" \"trees\": [{string.Join(",", items)}],\n"); items.Clear();
            foreach (var d in doors) items.Add(string.Format(ci, "[{0:0.###},{1:0.###},{2:0.###},{3:0.###},{4:0.##}]", d.at.X - c.X, d.at.Z - c.Y, d.outward.X, d.outward.Z, d.width));
            s.Append($" \"doors\": [{string.Join(",", items)}],\n"); items.Clear();
            foreach (var p in placed) items.Add(string.Format(ci, "[\"{0}\",{1:0.###},{2:0.###},{3:0.###}]", p.Kind, p.At.X - c.X, p.At.Z - c.Y, p.Scale));
            s.Append($" \"placed\": [{string.Join(",\n  ", items)}]\n}}\n");
            File.WriteAllText(plot, s.ToString());
            Console.WriteLine($"plan and instances -> {plot}");
        }
        if (!check) return 0;

        int bad = 0;
        void Rule(string name, bool ok, string detail) { Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {name}: {detail}"); if (!ok) bad++; }
        int onTrack = 0, inside = 0, atDoor = 0, grass = 0, stones = 0;
        foreach (var p in placed)
        {
            if (!Growth.Contains(p.Kind)) continue;
            var q = new V2(p.At.X, p.At.Z);
            if (p.Kind == "grass" || p.Kind == "tallgrass") grass++;
            if (p.Kind == "stone" || p.Kind == "rubble") stones++;
            foreach (var st in plan.World.Streets) if (Geo.LineDist(q, st.Line, out _, out _) < Math.Min(st.Width / 2, 1.8)) { onTrack++; break; }
            foreach (var b in plan.Near(q, 1)) if (Geo.Inside(b.Ring, q)) { inside++; break; }
            foreach (var d in doors)
            {
                var v = q - new V2(d.at.X, d.at.Z); var o = new V2(d.outward.X, d.outward.Z).Norm;
                double along = V2.Dot(v, o), across = Math.Abs(V2.Cross(o, v));
                if (along > -0.2 && along < 1.5 && across < d.width / 2) { atDoor++; break; }
            }
        }
        Rule("never on the worn track", onTrack == 0, $"{onTrack} on a track");
        Rule("never inside a footprint", inside == 0, $"{inside} inside");
        Rule("never blocking a door", atDoor == 0, $"{atDoor} in a doorway");
        Rule("grass budget 1500-4000 at density 1", density != 1 || (grass >= 1500 && grass <= 4000), $"{grass} grass and tall grass");
        Rule("stone budget 300-600 at density 1", density != 1 || (stones >= 300 && stones <= 600), $"{stones} stones and rubble");

        string Key(Placed p) => string.Format(ci, "{0}|{1:0.####}|{2:0.####}|{3:0.####}|{4:0.####}|{5}", p.Kind, p.At.X, p.At.Z, p.Scale, p.Yaw, p.Pick);
        var again = Scatter.Build(plan, slice, seed, doors, density);
        bool same = again.Count == placed.Count; for (int i = 0; same && i < placed.Count; i++) same = Key(again[i]) == Key(placed[i]);
        Rule("same seed, same placement", same, $"{placed.Count} against {again.Count}");
        var other = Scatter.Build(plan, slice, seed + 1, doors, density); var keys = new HashSet<string>(); foreach (var p in placed) keys.Add(Key(p));
        int shared = 0; foreach (var p in other) if (Growth.Contains(p.Kind) && keys.Contains(Key(p))) shared++;
        Rule("another seed, another placement", shared < 5, $"{shared} unchanged");

        // local: the same ground placed as part of a stretch 8 m further along must come out the same
        var moved = new Slice { Street = slice.Street, S0 = slice.S0 + 8, S1 = slice.S1 + 8, Centre = slice.Centre, Dir = slice.Dir, Fronting = slice.Fronting, Around = slice.Around, Lots = slice.Lots, Trees = slice.Trees, Radius = slice.Radius, Score = slice.Score };
        var there = new HashSet<string>(); foreach (var p in Scatter.Build(plan, moved, seed, doors, density)) there.Add(Key(p));
        var core = new List<V2>(); double len = Geo.Length(slice.Street.Line);
        for (double u = Math.Max(0, slice.S0 - 20); u <= Math.Min(len, slice.S1 + 28); u += 2) core.Add(Geo.At(slice.Street.Line, u, out _));
        int inCore = 0, lost = 0;
        foreach (var p in placed)
        {
            if (!Growth.Contains(p.Kind) || Geo.LineDist(new V2(p.At.X, p.At.Z), core, out _, out _) > 12) continue;
            inCore++; if (!there.Contains(Key(p))) lost++;
        }
        Rule("local: unchanged when the stretch moves 8 m", lost == 0 && inCore > 0, $"{lost} of {inCore} differ in the shared ground");

        // more with a higher multiplier, less with a lower one
        int Count(double m) { int n = 0; foreach (var p in Scatter.Build(plan, slice, seed, doors, m)) if (p.Kind == "grass" || p.Kind == "tallgrass") n++; return n; }
        int half = Count(density * 0.5), twice = Count(density * 2);
        Rule("density multiplier", half < grass && grass < twice, $"x0.5 {half}, x1 {grass}, x2 {twice} grass");
        return bad == 0 ? 0 : 1;
    }
}
