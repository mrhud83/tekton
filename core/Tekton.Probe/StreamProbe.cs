// Measures the streamed world (docs/STREAMING.md):
//   dotnet run -c Release --project core/Tekton.Probe -- stream <world dir | island> [--seed N] [--metres 200]
// Loads every ring round the start of the longest street, then walks along it in 2 m steps, building
// what each step asks for on one thread. Prints triangles, instances and chunks per ring against the
// budget, the worst single chunk build per ring, and the peak load.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Tekton;

namespace Tekton.Probe
{
    public sealed class WalkReport
    {
        public int[] PeakTris = new int[5], PeakChunks = new int[5], PeakInstances = new int[5], Builds = new int[5];
        public double[] WorstMs = new double[5], TotalMs = new double[5];
        public int PeakTotalTris, PeakTotalInstances, Steps, WorstStepBuilds, Fallbacks; public double WorstStepMs, FirstLoadMs, Metres;
    }

    public static class StreamProbe
    {
        /// The walked line: the longest street, or a straight line across an island with no map.
        public static List<V2> Path(WorldStream ws)
        {
            Street best = null; double len = 0;
            foreach (var st in ws.Plan.World.Streets) { double l = Geo.Length(st.Line); if (l > len) { len = l; best = st; } }
            return best != null ? best.Line : new List<V2> { new V2(-150, 20), new V2(150, -40) };
        }

        public static WalkReport Walk(WorldStream ws, List<V2> path, double metres, double step = 2)
        {
            var rep = new WalkReport(); var held = new Dictionary<ChunkId, Chunk>(); var rings = new Dictionary<ChunkId, Ring>();
            double len = Math.Min(metres, Geo.Length(path)); rep.Metres = len; var sw = new Stopwatch();
            for (double s = 0; s <= len; s += step)
            {
                var need = ws.Needed(Geo.At(path, s, out _), rings);
                var want = new HashSet<ChunkId>(); double stepMs = 0; int builds = 0;
                foreach (var k in need)
                {
                    want.Add(k.Id);
                    if (held.TryGetValue(k.Id, out var have) && have.Key.Equals(k)) continue;
                    sw.Restart(); var c = ws.Build(k); double ms = sw.Elapsed.TotalMilliseconds;
                    held[k.Id] = c; rings[k.Id] = k.Ring; rep.Fallbacks += c.Fallbacks;
                    int r = (int)k.Ring; rep.Builds[r]++; rep.TotalMs[r] += ms; if (s > 0 && ms > rep.WorstMs[r]) rep.WorstMs[r] = ms;
                    stepMs += ms; builds++;
                }
                var drop = new List<ChunkId>(); foreach (var id in held.Keys) if (!want.Contains(id)) drop.Add(id);
                foreach (var id in drop) { held.Remove(id); rings.Remove(id); }
                if (s == 0) rep.FirstLoadMs = stepMs; else { rep.WorstStepMs = Math.Max(rep.WorstStepMs, stepMs); rep.WorstStepBuilds = Math.Max(rep.WorstStepBuilds, builds); }
                var tris = new int[5]; var inst = new int[5]; var n = new int[5]; int tt = 0, ti = 0;
                foreach (var c in held.Values) { int r = (int)c.Key.Ring; tris[r] += c.Triangles; inst[r] += c.InstanceCount; n[r]++; tt += c.Triangles; ti += c.InstanceCount; }
                for (int r = 0; r < 5; r++) { rep.PeakTris[r] = Math.Max(rep.PeakTris[r], tris[r]); rep.PeakInstances[r] = Math.Max(rep.PeakInstances[r], inst[r]); rep.PeakChunks[r] = Math.Max(rep.PeakChunks[r], n[r]); }
                rep.PeakTotalTris = Math.Max(rep.PeakTotalTris, tt); rep.PeakTotalInstances = Math.Max(rep.PeakTotalInstances, ti); rep.Steps++;
            }
            return rep;
        }

        public static int Run(string dir, ulong seed, double metres)
        {
            var sw = Stopwatch.StartNew();
            var ws = dir == "island" ? WorldStream.Island(seed) : new WorldStream(new Plan(World.Load(dir)), seed);
            Console.WriteLine($"{dir}: seed {seed}, {ws.Plan.World.Buildings.Count} buildings, {ws.Plan.World.Streets.Count} streets, set up in {sw.Elapsed.TotalMilliseconds:0} ms");
            var rep = Walk(ws, Path(ws), metres);
            Console.WriteLine($"walked {rep.Metres:0} m in {rep.Steps} steps; first load {rep.FirstLoadMs:0} ms on one thread");
            Console.WriteLine("ring      chunks  peak tris    budget  instances  builds  mean ms  worst ms (after first load)");
            for (int r = 0; r < 5; r++)
                Console.WriteLine($"{(Ring)r,-8} {rep.PeakChunks[r],7} {rep.PeakTris[r],10} {WorldStream.RingBudget[r],9} {rep.PeakInstances[r],10} {rep.Builds[r],7} {(rep.Builds[r] > 0 ? rep.TotalMs[r] / rep.Builds[r] : 0),8:0.00} {rep.WorstMs[r],9:0.00}{(rep.PeakTris[r] > WorldStream.RingBudget[r] ? "  OVER" : "")}");
            Console.WriteLine($"peak total {rep.PeakTotalTris} triangles, {rep.PeakTotalInstances} instances; worst step {rep.WorstStepMs:0.0} ms for {rep.WorstStepBuilds} chunk builds; fallbacks {rep.Fallbacks}");
            return 0;
        }
    }
}
