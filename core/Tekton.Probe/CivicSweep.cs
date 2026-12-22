// `civic-sweep <world dir>`: Civic.Make on every footprint of a world, alone, with the checks.
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Tekton.Probe
{
    public static class CivicSweep
    {
        public sealed class Tally { public int Buildings, Handled, Errors, Outside, NaN, Flipped, ZeroArea, Big, BigUnhandled; public long Triangles; public double WorstOutside, Ms; public string WorstId; public SortedDictionary<string, int> Kinds = new SortedDictionary<string, int>(StringComparer.Ordinal); public List<string> Notes = new List<string>(); }

        public static Tally Sweep(World world, ulong seed, double tolerance = 0.02)
        {
            var plan = new Plan(world); var t = new Tally(); var sw = Stopwatch.StartNew();
            foreach (var b in world.Buildings)
            {
                t.Buildings++; double area = Math.Abs(Geo.Area(b.Ring)); if (area > Civic.BigArea) t.Big++;
                try
                {
                    var mb = new MeshBuilder(); var res = Civic.Make(mb, plan, plan.Site(b), seed);
                    if (res == null) { if (area > Civic.BigArea) { t.BigUnhandled++; if (t.Notes.Count < 12) t.Notes.Add($"{b.Id} {b.Role} {area:0} m2, {b.Ring.Count} corners: left to House"); } if (mb.Triangles > 0) { t.Errors++; t.Notes.Add($"{b.Id}: geometry without a result"); } continue; }
                    t.Handled++; t.Kinds[res.Kind] = t.Kinds.TryGetValue(res.Kind, out var n) ? n + 1 : 1;
                    var ms = Checks.Mesh(mb); t.Triangles += ms.Triangles; t.NaN += ms.NaN; t.Flipped += ms.Flipped; t.ZeroArea += ms.ZeroArea;
                    double o = Checks.MaxOutside(mb, b.Ring);
                    if (o > t.WorstOutside) { t.WorstOutside = o; t.WorstId = b.Id; }
                    if (o > tolerance) { t.Outside++; if (t.Notes.Count < 12) t.Notes.Add($"{b.Id} {res.Kind} {area:0} m2: {o:0.00} m outside"); }
                    if (ms.Triangles == 0) { t.Errors++; t.Notes.Add($"{b.Id} {res.Kind}: no geometry"); }
                }
                catch (Exception ex) { t.Errors++; if (t.Notes.Count < 12) t.Notes.Add($"{b.Id} {b.Role} {area:0} m2: {ex.GetType().Name} {ex.Message}"); }
            }
            t.Ms = sw.Elapsed.TotalMilliseconds;
            return t;
        }

        public static int Run(string dir, ulong seed)
        {
            var t = Sweep(World.Load(dir), seed);
            var kinds = new List<string>(); foreach (var kv in t.Kinds) kinds.Add(kv.Key + " " + kv.Value);
            Console.WriteLine($"{System.IO.Path.GetFileName(dir.TrimEnd('/'))}: {t.Buildings} footprints, {t.Handled} civic ({string.Join(", ", kinds)}); over 400 m2: {t.Big}, of which left to House {t.BigUnhandled}; errors {t.Errors}, outside footprint {t.Outside} (worst {t.WorstOutside:0.000} m {t.WorstId}), NaN {t.NaN}, flipped {t.Flipped}, zero-area {t.ZeroArea}; {t.Triangles} triangles, {t.Ms:0} ms");
            foreach (var n in t.Notes) Console.WriteLine("  " + n);
            return t.Errors + t.Outside + t.NaN > 0 ? 3 : 0;
        }
    }
}
