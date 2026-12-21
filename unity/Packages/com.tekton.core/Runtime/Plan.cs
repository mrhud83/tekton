// The whole-place plan: what each edge of each footprint is (a street front, a wall shared with a
// neighbour, or a side or back), and which street it faces. Nothing here invents a building: it
// only reads the map's own footprints.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public enum EdgeKind { Side, Front, Party }

    public sealed class Edge
    {
        public int Index;          // edge i runs from Ring[i] to Ring[i+1]
        public V2 A, B;
        public EdgeKind Kind;
        public Street Street;      // the street a front faces
        public double StreetGap;   // metres from the wall to the street's edge
        public double PartyFrom, PartyTo;  // shared stretch, as fractions of the edge
        public double Length => (B - A).Len;
        public V2 Dir => (B - A).Norm;
        /// Outward normal (rings are counter-clockwise, so outside is to the right).
        public V2 Out => new V2(Dir.Y, -Dir.X);
    }

    public sealed class Site
    {
        public Building B;
        public List<Edge> Edges = new List<Edge>();
        public double Ground;      // ground height at the footprint's lowest corner (m above world min)
        public double GroundHigh;  // at its highest corner
    }

    public sealed class Plan
    {
        public World World;
        public readonly Dictionary<string, Site> Sites = new Dictionary<string, Site>();
        readonly Dictionary<long, List<Building>> grid = new Dictionary<long, List<Building>>();
        const double Cell = 40;

        static long Key(int i, int j) => ((long)i << 32) ^ (uint)j;

        public Plan(World w)
        {
            World = w;
            foreach (var b in w.Buildings)
            {
                double x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9;
                foreach (var p in b.Ring) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
                for (int i = (int)Math.Floor(x0 / Cell); i <= (int)Math.Floor(x1 / Cell); i++)
                    for (int j = (int)Math.Floor(y0 / Cell); j <= (int)Math.Floor(y1 / Cell); j++)
                    {
                        if (!grid.TryGetValue(Key(i, j), out var l)) grid[Key(i, j)] = l = new List<Building>();
                        l.Add(b);
                    }
            }
        }

        public IEnumerable<Building> Near(V2 p, double r)
        {
            var seen = new HashSet<Building>();
            for (int i = (int)Math.Floor((p.X - r) / Cell); i <= (int)Math.Floor((p.X + r) / Cell); i++)
                for (int j = (int)Math.Floor((p.Y - r) / Cell); j <= (int)Math.Floor((p.Y + r) / Cell); j++)
                    if (grid.TryGetValue(Key(i, j), out var l)) foreach (var b in l) if (seen.Add(b)) yield return b;
        }

        /// The site for one building, made on first use.
        public Site Site(Building b)
        {
            if (Sites.TryGetValue(b.Id, out var s)) return s;
            s = new Site { B = b };
            var r = b.Ring; var c = Geo.Centroid(r);
            var neighbours = new List<Building>();
            foreach (var o in Near(c, 60)) if (o != b) neighbours.Add(o);
            double lo = 1e9, hi = -1e9;
            foreach (var p in r) { var h = World.Height.At(p); lo = Math.Min(lo, h); hi = Math.Max(hi, h); }
            s.Ground = lo; s.GroundHigh = hi;
            for (int i = 0; i < r.Count; i++)
            {
                var e = new Edge { Index = i, A = r[i], B = r[(i + 1) % r.Count] };
                if (e.Length < 0.05) { s.Edges.Add(e); continue; }
                // shared with a neighbour: sample the edge, count samples within 0.45 m of another footprint's edge
                int n = Math.Max(2, (int)Math.Ceiling(e.Length / 0.5)), shared = 0; double f0 = 2, f1 = -1;
                for (int k = 0; k <= n; k++)
                {
                    double t = (double)k / n; var p = V2.Lerp(e.A, e.B, t);
                    foreach (var o in neighbours)
                    {
                        var or = o.Ring; bool hit = false;
                        for (int q = 0; q < or.Count && !hit; q++) if (Geo.SegDist(p, or[q], or[(q + 1) % or.Count], out _) < 0.45) hit = true;
                        if (hit) { shared++; f0 = Math.Min(f0, t); f1 = Math.Max(f1, t); break; }
                    }
                }
                if (shared >= (n + 1) * 0.5) { e.Kind = EdgeKind.Party; e.PartyFrom = f0; e.PartyTo = f1; s.Edges.Add(e); continue; }
                // a front: the outward normal reaches a street within 14 m of its edge, nearly square on
                var mid = V2.Lerp(e.A, e.B, 0.5);
                Street best = null; double bestGap = 14;
                foreach (var st in World.Streets)
                {
                    if (st.Kind == "trail" && st.Tag != "ped" && st.Tag != "foot" && st.Tag != "steps") continue;
                    var d = Geo.LineDist(mid, st.Line, out int seg, out double tt);
                    var gap = d - st.Width / 2;
                    if (gap >= bestGap || gap < -1) continue;
                    var near = V2.Lerp(st.Line[seg], st.Line[seg + 1], tt);
                    if (V2.Dot((near - mid).Norm, e.Out) < 0.75) continue;
                    best = st; bestGap = gap;
                }
                if (best != null) { e.Kind = EdgeKind.Front; e.Street = best; e.StreetGap = Math.Max(0, bestGap); }
                s.Edges.Add(e);
            }
            Sites[b.Id] = s;
            return s;
        }
    }
}
