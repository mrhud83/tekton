// Where stone lies and dry growth takes hold round a stretch of street. Method in docs/SCATTER.md:
// a habitat field per kind built from real causes (wear, shelter, shade, hollows, untrodden ground),
// a size hierarchy placed large to small (rocks, rubble, stones, shrubs, tall grass, grass), drifts
// as a clustered process inside the field, and a jittered hash lattice that turns density into
// plants. Everything is a function of world position, the seed and the features within a few metres,
// so a placement does not change when something far away does.
using System;
using System.Collections.Generic;

namespace Tekton
{
    /// One patch of grass: an ellipse with a dense core, `Along` and `Across` its half-lengths in metres.
    public sealed class GrassDrift { public V2 At, Axis; public double Along, Across, Weight; public bool Tall; }

    internal sealed class Growth
    {
        // footprint radius of each kind at scale 1, metres (the base that must not interpenetrate)
        const double RGrass = 0.085, RTall = 0.11, RShrub = 0.45, RStone = 0.07, RRubble = 0.4, RRock = 1.0;
        const double Reach = 14;         // how far to each side of the stretch things are placed
        const double Ahead = 30;         // how far beyond each end of the stretch
        const double Gather = 34;        // map features are read this far beyond the placed region
        const double MaxTrack = 9;       // distance beyond the worn track is not measured past this

        struct Wall { public V2 A, B, Out, Dir; public bool Front; public double Shade; public Building Own; }
        struct Lane { public V2 A, B, Dir; public double Half; public bool Steps; }
        struct Way { public V2 A, B; public double Half; }                 // bare corridor from a door to the track
        struct Blob { public V2 At; public double R, Hug; public bool Rock, Hard; }
        struct Drift { public V2 At, Ax; public double A, B, W; }
        struct Cand { public V2 P; public double R, Prio, Scale, Yaw, Lift; public string Kind; public int Pick; public bool Dead; }

        sealed class Grid<T>
        {
            readonly Dictionary<long, List<T>> cells = new Dictionary<long, List<T>>(); readonly double size;
            static readonly List<T> none = new List<T>();
            public Grid(double size) { this.size = size; }
            static long Key(int i, int j) => ((long)i << 32) ^ (uint)j;
            public void Add(T item, double x0, double y0, double x1, double y1)
            {
                for (int i = (int)Math.Floor(x0 / size); i <= (int)Math.Floor(x1 / size); i++)
                    for (int j = (int)Math.Floor(y0 / size); j <= (int)Math.Floor(y1 / size); j++)
                    {
                        if (!cells.TryGetValue(Key(i, j), out var l)) cells[Key(i, j)] = l = new List<T>();
                        l.Add(item);
                    }
            }
            public void AddSeg(T item, V2 a, V2 b, double pad) => Add(item, Math.Min(a.X, b.X) - pad, Math.Min(a.Y, b.Y) - pad, Math.Max(a.X, b.X) + pad, Math.Max(a.Y, b.Y) + pad);
            public List<T> At(V2 p) => cells.TryGetValue(Key((int)Math.Floor(p.X / size), (int)Math.Floor(p.Y / size)), out var l) ? l : none;
        }

        public struct Field
        {
            public bool Inside, Lot, Front, Steps;
            public double DTrack, DWall, Shade, Shelter, Corner, DDoor, DSill, Crown, Hollow, Slope;
            public V2 LaneDir, WallDir;
        }

        readonly Plan plan; readonly Slice slice; readonly ulong seed; readonly HeightField hf; readonly double mul; readonly V2 sun;
        readonly List<V2> hero = new List<V2>();
        readonly double bx0, by0, bx1, by1;
        readonly Grid<Wall> walls = new Grid<Wall>(8); readonly Grid<Lane> lanes = new Grid<Lane>(8); readonly Grid<Building> houses = new Grid<Building>(8);
        readonly Grid<Lot> lots = new Grid<Lot>(8); readonly Grid<Tree> trees = new Grid<Tree>(8); readonly Grid<Way> ways = new Grid<Way>(8);
        readonly Grid<Blob> blobs = new Grid<Blob>(4); readonly Grid<Blob> keep = new Grid<Blob>(4);
        readonly ulong salt;
        /// Every grass and tall-grass drift drawn by the last Run, for code that builds its own grass from the same field.
        public readonly List<GrassDrift> Drifts = new List<GrassDrift>();

        public Growth(Plan plan, Slice slice, ulong seed, List<(V3 at, V3 outward, double width, string id)> doors, double density, IList<(V2 at, double radius)> keepOut)
        {
            this.plan = plan; this.slice = slice; this.seed = seed; hf = plan.World.Height; mul = Math.Max(0.05, density);
            salt = Rng.Hash($"growth|{seed}");
            // the sun as Town.BuildSlice sets it: the plan direction the light travels
            double az = Math.Atan2(slice.Dir.Y, slice.Dir.X) + (-55.0) * Math.PI / 180; sun = new V2(-Math.Cos(az), -Math.Sin(az));
            var st = slice.Street; double L = Geo.Length(st.Line), s0 = Math.Max(0, slice.S0 - Ahead), s1 = Math.Min(L, slice.S1 + Ahead);
            for (double s = s0; s < s1; s += 2) hero.Add(Geo.At(st.Line, s, out _));
            hero.Add(Geo.At(st.Line, s1, out _));
            bx0 = by0 = 1e18; bx1 = by1 = -1e18;
            foreach (var p in hero) { bx0 = Math.Min(bx0, p.X - Reach); by0 = Math.Min(by0, p.Y - Reach); bx1 = Math.Max(bx1, p.X + Reach); by1 = Math.Max(by1, p.Y + Reach); }
            double gx0 = bx0 - Gather, gy0 = by0 - Gather, gx1 = bx1 + Gather, gy1 = by1 + Gather;
            bool Hit(double x0, double y0, double x1, double y1) => x1 >= gx0 && x0 <= gx1 && y1 >= gy0 && y0 <= gy1;
            void Box(IList<V2> r, out double x0, out double y0, out double x1, out double y1) { x0 = y0 = 1e18; x1 = y1 = -1e18; foreach (var p in r) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); } }

            var mid = new V2((gx0 + gx1) / 2, (gy0 + gy1) / 2); double rad = new V2(gx1 - gx0, gy1 - gy0).Len / 2 + 1;
            var near = new List<Building>(plan.Near(mid, rad)); near.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            foreach (var b in near)
            {
                Box(b.Ring, out var x0, out var y0, out var x1, out var y1); if (!Hit(x0, y0, x1, y1)) continue;
                houses.Add(b, x0, y0, x1, y1);
                foreach (var e in plan.Site(b).Edges)
                {
                    if (e.Kind == EdgeKind.Party || e.Length < 0.05) continue;
                    walls.AddSeg(new Wall { A = e.A, B = e.B, Out = e.Out, Dir = e.Dir, Front = e.Kind == EdgeKind.Front, Shade = Math.Max(0, Math.Min(1, 0.5 + 0.5 * V2.Dot(e.Out, sun))), Own = b }, e.A, e.B, 4);
                }
            }
            foreach (var s in plan.World.Streets)
                for (int i = 1; i < s.Line.Count; i++)
                {
                    V2 a = s.Line[i - 1], b = s.Line[i];
                    if (!Hit(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)) || (b - a).Len < 1e-6) continue;
                    lanes.AddSeg(new Lane { A = a, B = b, Dir = (b - a).Norm, Half = Math.Min(s.Width / 2, 1.8), Steps = s.Tag == "steps" }, a, b, MaxTrack + 2);
                }
            foreach (var l in plan.World.Lots) { if (l.Ring == null || l.Ring.Count < 3) continue; Box(l.Ring, out var x0, out var y0, out var x1, out var y1); if (Hit(x0, y0, x1, y1)) lots.Add(l, x0, y0, x1, y1); }
            foreach (var t in plan.World.Trees) { double r = Math.Max(1, t.Size * 0.5); if (Hit(t.At.X - r, t.At.Y - r, t.At.X + r, t.At.Y + r)) trees.Add(t, t.At.X - r, t.At.Y - r, t.At.X + r, t.At.Y + r); }
            foreach (var d in doors)
            {
                var at = new V2(d.at.X, d.at.Z); var outw = new V2(d.outward.X, d.outward.Z).Norm; var end = at + outw * 2.5;
                // feet go straight out from the door to the worn track
                for (double u = 0.5; u <= 12; u += 0.5) { var q = at + outw * u; if (Inside(q)) break; if (Track(q, out _, out _) <= 0) { end = q; break; } }
                ways.AddSeg(new Way { A = at, B = end, Half = d.width / 2 }, at, end, 4);
            }
            if (keepOut != null) foreach (var k in keepOut) keep.Add(new Blob { At = k.at, R = k.radius }, k.at.X - k.radius, k.at.Y - k.radius, k.at.X + k.radius, k.at.Y + k.radius);
        }

        // ---------------------------------------------------------------- small tools
        static double Sq(double x) => x * x;
        static double Clamp(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
        static double Smooth(double a, double b, double x) { double t = Clamp((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        static ulong Mix(ulong h, long i, long j)
        {
            h ^= (ulong)i * 0x9E3779B97F4A7C15UL; h ^= h >> 30; h *= 0xBF58476D1CE4E5B9UL; h ^= h >> 27;
            h ^= (ulong)j * 0xC2B2AE3D27D4EB4FUL; h *= 0x94D049BB133111EBUL; h ^= h >> 31; h *= 0xBF58476D1CE4E5B9UL; h ^= h >> 29;
            return h;
        }
        double Unit(long i, long j, ulong k) => (Mix(salt ^ k, i, j) >> 11) * (1.0 / 9007199254740992.0);
        /// Smooth value noise, 0..1, the same everywhere for one seed.
        double Noise(V2 p, double wave, ulong k)
        {
            double x = p.X / wave, y = p.Y / wave; long i = (long)Math.Floor(x), j = (long)Math.Floor(y);
            double u = x - i, v = y - j; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
            return (Unit(i, j, k) * (1 - u) + Unit(i + 1, j, k) * u) * (1 - v) + (Unit(i, j + 1, k) * (1 - u) + Unit(i + 1, j + 1, k) * u) * v;
        }
        double HeroDist(V2 p) => Geo.LineDist(p, hero, out _, out _);
        bool Inside(V2 p) { foreach (var b in houses.At(p)) if (Geo.Inside(b.Ring, p)) return true; return false; }
        /// Metres beyond the edge of the nearest worn track (negative on it).
        double Track(V2 p, out V2 dir, out bool steps)
        {
            double best = MaxTrack; dir = slice.Dir; steps = false;
            foreach (var l in lanes.At(p)) { double d = Geo.SegDist(p, l.A, l.B, out _) - l.Half; if (d < best) { best = d; dir = l.Dir; steps = l.Steps; } }
            return best;
        }

        // ---------------------------------------------------------------- the causes at one point
        public Field At(V2 p)
        {
            var f = new Field { Inside = Inside(p) };
            f.DTrack = Track(p, out f.LaneDir, out f.Steps);
            // walls: the nearest gives shelter and shade; a second, square to it or facing it, makes a corner or a slot
            f.DWall = 9; Wall w1 = default; double t1 = 0; var ws = walls.At(p);
            foreach (var w in ws) { double d = Geo.SegDist(p, w.A, w.B, out var t); if (d < f.DWall) { f.DWall = d; w1 = w; t1 = t; } }
            if (f.DWall < 9)
            {
                f.WallDir = w1.Dir; f.Shade = w1.Shade; f.Front = w1.Front;
                f.Shelter = Math.Exp(-Sq(f.DWall / (0.45 + 0.9 * w1.Shade))) * (0.35 + 0.65 * w1.Shade) * (w1.Front ? 0.55 : 1);
                if (t1 > 0.02 && t1 < 0.98)
                    foreach (var w in ws)
                    {
                        double dot = V2.Dot(w.Out, w1.Out); if (dot > 0.6) continue;
                        double d = Geo.SegDist(p, w.A, w.B, out var t); if (t <= 0.02 || t >= 0.98 || d > 2.4) continue;
                        if (V2.Dot(p - w.A, w.Out) < 0) continue;
                        double c = dot < -0.6 ? 0.7 * Smooth(2.6, 1.2, f.DWall + d) : Math.Exp(-(Sq(f.DWall) + Sq(d)) / Sq(1.15));
                        if (c > f.Corner) f.Corner = c;
                    }
            }
            f.DDoor = 9; f.DSill = 9;
            foreach (var w in ways.At(p)) { double d = Geo.SegDist(p, w.A, w.B, out _) - w.Half; if (d < f.DDoor) f.DDoor = d; double s = (p - w.A).Len - w.Half; if (s < f.DSill) f.DSill = s; }
            foreach (var l in lots.At(p)) if (Geo.Inside(l.Ring, p)) { f.Lot = true; break; }
            foreach (var t in trees.At(p)) { double r = Math.Max(1, t.Size * 0.45), d = (p - t.At).Len; if (d > 0.5) f.Crown = Math.Max(f.Crown, Smooth(r, r * 0.6, d)); }
            // the height grid is coarse (8 m): hollows and slope are read at that scale
            double h = hf.At(p), e = Math.Max(4, hf.Step);
            double hx0 = hf.At(p + new V2(-e, 0)), hx1 = hf.At(p + new V2(e, 0)), hy0 = hf.At(p + new V2(0, -e)), hy1 = hf.At(p + new V2(0, e));
            f.Hollow = Clamp(((hx0 + hx1 + hy0 + hy1) / 4 - h) / 0.3);
            f.Slope = new V2(hx1 - hx0, hy1 - hy0).Len / (2 * e);
            return f;
        }

        /// Standing things near a point: clearance to the nearest (negative inside), to the nearest rock, and how strongly growth hugs.
        void Near(V2 p, out double clear, out double rock, out double hug)
        {
            clear = 9; rock = 9; hug = 0;
            foreach (var b in blobs.At(p))
            {
                var v = p - b.At; double d = v.Len - b.R;
                if (b.Hard && d < clear) clear = d;
                if (b.Rock && d < rock) rock = d;
                if (d > -0.05 && b.Hug > 0) hug = Math.Max(hug, b.Hug * Math.Exp(-Math.Max(0, d) / 0.3) * (b.Rock ? 0.65 + 0.35 * V2.Dot(v.Norm, sun) : 1));
            }
            foreach (var b in keep.At(p)) { double d = (p - b.At).Len - b.R; if (d < clear) clear = d; }
        }
        void AddBlob(V2 at, double r, double hug, bool rock, bool hard = true) => blobs.Add(new Blob { At = at, R = r, Hug = hug, Rock = rock, Hard = hard }, at.X - r - 1.8, at.Y - r - 1.8, at.X + r + 1.8, at.Y + r + 1.8);

        /// Visits one jittered point in every cell of a world-anchored lattice that lies within `pad` of the placed region.
        void Lattice(double cell, double pad, ulong k, Action<V2, Rng> visit)
        {
            for (long i = (long)Math.Floor((bx0 - pad) / cell); i <= (long)Math.Floor((bx1 + pad) / cell); i++)
                for (long j = (long)Math.Floor((by0 - pad) / cell); j <= (long)Math.Floor((by1 + pad) / cell); j++)
                {
                    var r = new Rng(Mix(salt ^ k, i, j)); var p = new V2((i + r.Next()) * cell, (j + r.Next()) * cell);
                    if (HeroDist(p) <= Reach + pad) visit(p, r);
                }
        }

        /// Larger first: a plant goes when a higher-ranked one stands within their two radii. Depends only on neighbours.
        static void Prune(List<Cand> c, List<Cand> over = null, double overShrink = 1)
        {
            double maxR = 0.01; foreach (var a in c) maxR = Math.Max(maxR, a.R); if (over != null) foreach (var a in over) maxR = Math.Max(maxR, a.R);
            double size = 2 * maxR; var grid = new Dictionary<long, List<int>>(); var gridO = new Dictionary<long, List<int>>();
            long Key(V2 p, int di, int dj) => (((long)Math.Floor(p.X / size) + di) << 32) ^ (uint)((long)Math.Floor(p.Y / size) + dj);
            for (int i = 0; i < c.Count; i++) { var k = Key(c[i].P, 0, 0); if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>(); l.Add(i); }
            if (over != null) for (int i = 0; i < over.Count; i++) { if (over[i].Dead) continue; var k = Key(over[i].P, 0, 0); if (!gridO.TryGetValue(k, out var l)) gridO[k] = l = new List<int>(); l.Add(i); }
            for (int i = 0; i < c.Count; i++)
            {
                var a = c[i]; bool dead = false;
                for (int di = -1; di <= 1 && !dead; di++)
                    for (int dj = -1; dj <= 1 && !dead; dj++)
                    {
                        var k = Key(a.P, di, dj);
                        if (grid.TryGetValue(k, out var l)) foreach (int j in l) { if (j == i) continue; var b = c[j]; if ((b.Prio > a.Prio || (b.Prio == a.Prio && j < i)) && (b.P - a.P).Len < a.R + b.R) { dead = true; break; } }
                        if (!dead && gridO.TryGetValue(k, out var lo)) foreach (int j in lo) { var b = over[j]; if ((b.P - a.P).Len < (a.R + b.R) * overShrink) { dead = true; break; } }
                    }
                if (dead) { a.Dead = true; c[i] = a; }
            }
        }

        void Emit(List<Placed> list, List<Cand> c)
        {
            foreach (var a in c)
                if (!a.Dead && HeroDist(a.P) <= Reach)
                    list.Add(new Placed { Kind = a.Kind, At = new V3(a.P.X, hf.At(a.P) + a.Lift, a.P.Y), Yaw = a.Yaw, Scale = a.Scale, Pick = a.Pick });
        }

        double KernelSum(Grid<Drift> g, V2 p, double ragged, out double core)
        {
            double sum = 0; core = 0;
            foreach (var d in g.At(p))
            {
                var v = p - d.At; double x = V2.Dot(v, d.Ax), y = V2.Cross(d.Ax, v);
                double q = (Sq(x / d.A) + Sq(y / d.B)) * ragged; if (q >= 1) continue;
                double k = d.W * Sq(1 - q); sum += k; if (k > core) core = k;
            }
            return sum;
        }
        static void AddDrift(Grid<Drift> g, Drift d) => g.Add(d, d.At.X - d.A, d.At.Y - d.A, d.At.X + d.A, d.At.Y + d.A);

        // ---------------------------------------------------------------- the layers, large to small
        public void Run(List<Placed> list)
        {
            // what the household and the yard already put down: growth keeps off it and gathers round what never moves
            foreach (var p in list)
            {
                double r, hug = 0;
                switch (p.Kind) { case "cart": r = 1.3; hug = 0.5; break; case "trough": r = 0.75; hug = 0.5; break; case "millstone": r = 0.55; hug = 0.5; break;
                    case "firewood": r = 0.8; hug = 0.35; break; case "bench": r = 0.75; break; case "ladder": r = 0.4; break; default: r = 0.3; break; }
                AddBlob(new V2(p.At.X, p.At.Z), r, hug, false);
            }
            Rocks(list); Stones(list); Shrubs(list); Grass(list);
        }

        /// Few, in groups: one site per 12 m cell at most, chosen as the likeliest of several, a lead boulder with smaller ones turned round it.
        void Rocks(List<Placed> list)
        {
            const double C = 12; double pad = 14;
            for (long i = (long)Math.Floor((bx0 - pad) / C); i <= (long)Math.Floor((bx1 + pad) / C); i++)
                for (long j = (long)Math.Floor((by0 - pad) / C); j <= (long)Math.Floor((by1 + pad) / C); j++)
                {
                    var r = Rng.For($"rocks:{i},{j}", seed, Purpose.Wear, 31);
                    V2 best = default; double bs = 0;
                    for (int k = 0; k < 10; k++)
                    {
                        var p = new V2((i + r.Range(0.17, 0.83)) * C, (j + r.Range(0.17, 0.83)) * C); double s = RockSite(p, 0.6);
                        if (s > 0) s *= 0.5 + 0.5 * Noise(p, 9, 11);
                        if (s > bs) { bs = s; best = p; }
                    }
                    double roll = r.Next(), lead = r.Range(0.34, 0.6), a0 = r.Range(0, 6.2832); int n = new[] { 0, 1, 1, 2, 2, 3 }[r.Int(6)];
                    if (bs < 0.3 || roll > 0.45 * Math.Min(1.6, Math.Sqrt(mul))) continue;
                    var group = new List<Cand> { new Cand { P = best, Scale = lead, R = RRock * lead } };
                    for (int k = 0; k < n; k++)
                    {
                        // each next stone a good part of a turn on, so three never stand in a row
                        double sc = lead * r.Range(0.42, 0.7) * Math.Pow(0.85, k), ang = a0 + k * (137.5 + r.Range(-28, 28)) * Math.PI / 180, gap = r.Range(0.8, 1.15);
                        var p = best + new V2(Math.Cos(ang), Math.Sin(ang)) * ((lead + sc) * RRock * gap);
                        if (RockSite(p, RRock * sc + 0.15) > 0) group.Add(new Cand { P = p, Scale = sc, R = RRock * sc });
                    }
                    foreach (var g in group)
                    {
                        AddBlob(g.P, g.R, 0.8, true);
                        if (HeroDist(g.P) <= Reach) list.Add(new Placed { Kind = "rock", At = new V3(g.P.X, hf.At(g.P) - 0.2 * g.Scale, g.P.Y), Yaw = r.Range(0, 6.2832), Scale = g.Scale, Pick = r.Int(1000) });
                        else { r.Next(); r.Next(); }
                    }
                }
        }
        double RockSite(V2 p, double radius)
        {
            var f = At(p); if (f.Inside || f.DTrack < radius + 0.3 || f.DDoor < radius + 1.0 || f.DWall < radius + 0.25) return 0;
            Near(p, out var clear, out _, out _); if (clear < radius + 0.2) return 0;
            double band = f.DTrack < 4 ? Smooth(0.9, 1.6, f.DTrack) : 1 - 0.75 * Smooth(4, 8, f.DTrack);
            return band * (0.75 + 0.35 * f.Hollow + (f.Lot ? 0.2 : 0) + 0.5 * Math.Min(1, f.Slope / 0.3));
        }

        /// Scree graded by size: rubble against the rocks and in the cores of spills, stones thinning and shrinking outward;
        /// loose stone kicked to the edge of the track and fallen at wall feet, in runs, not evenly.
        void Stones(List<Placed> list)
        {
            // spills: a parent wherever stone would gather, each a small heap longer along the lane or wall
            var spills = new Grid<Drift>(4);
            Lattice(3.0, 8, 21, (p, r) =>
            {
                for (int k = 0; k < 2; k++)
                {
                    var q = p + new V2(r.Range(-1.5, 1.5), r.Range(-1.5, 1.5)); double roll = r.Next(), a = r.Range(0.6, 1.3), b = r.Range(0.45, 0.8), w = r.Range(0.5, 1), turn = r.Range(-0.4, 0.4);
                    var f = At(q); if (f.Inside || f.DTrack < 0.15 || f.DDoor < 0.8) continue;
                    double h = Math.Max(Math.Exp(-Sq((f.DTrack - 0.5) / 0.6)) * 0.7, Math.Max(Math.Exp(-Sq(f.DWall / 0.6)) * (f.Front ? 0.5 : 0.9), f.Corner)) * Smooth(0.35, 0.7, Noise(q, 7, 22));
                    if (roll > 0.2 * h + 0.004) continue;
                    var ax = f.DWall < 1.2 ? f.WallDir : f.LaneDir; double c = Math.Cos(turn), s = Math.Sin(turn);
                    AddDrift(spills, new Drift { At = q, Ax = new V2(ax.X * c - ax.Y * s, ax.X * s + ax.Y * c), A = a, B = a * b, W = w });
                }
            });

            var rubble = new List<Cand>();
            Lattice(0.55, 3, 23, (p, r) =>
            {
                double roll = r.Next(), scale = r.Range(0.5, 0.9), yaw = r.Range(0, 6.2832); int pick = r.Int(1000);
                var f = At(p); if (f.Inside || f.DTrack < 0.35 || f.DDoor < 0.6 || f.DWall < 0.2) return;
                Near(p, out var clear, out var rock, out _); if (clear < RRubble * scale * 0.5) return;
                KernelSum(spills, p, 1, out var core);
                double d = 0.5 * Math.Exp(-Math.Max(0, rock - 0.15) / 0.3) + 0.55 * Sq(core) + 0.25 * f.Corner * Math.Exp(-Sq(f.DWall / 0.5));
                if (roll < d * Math.Min(1.5, mul)) rubble.Add(new Cand { P = p, Kind = "rubble", Scale = scale, R = RRubble * scale * 0.8, Prio = scale, Yaw = yaw, Pick = pick, Lift = -0.03 });
            });
            Prune(rubble);
            foreach (var c in rubble) if (!c.Dead) AddBlob(c.P, c.R * 0.6, 0.45, true, false);
            Emit(list, rubble);

            var stones = new List<Cand>(); double cell = 0.2 / Math.Sqrt(mul);
            Lattice(cell, 1, 25, (p, r) =>
            {
                double roll = r.Next(), jit = r.Range(0.75, 1.25), yaw = r.Range(0, 6.2832); int pick = r.Int(1000);
                var f = At(p); if (f.Inside || f.DTrack < 0.06 || f.DDoor < 0.1) return;
                Near(p, out var clear, out var rock, out _); if (clear < 0.02) return;
                double scree = rock < 5 ? Math.Exp(-Math.Max(0, rock) / 0.45) : 0;
                double edge = Math.Exp(-Sq((f.DTrack - 0.22) / 0.25)) * Smooth(0.62, 0.8, Noise(p, 6, 26)) * Smooth(0.35, 0.7, Noise(p, 1.2, 30));
                double foot = Math.Exp(-Sq(f.DWall / 0.28)) * Smooth(0.55, 0.75, Noise(p, 4, 27)) * (f.Front ? 0.5 : 1);
                double spill = KernelSum(spills, p, 0.7 + 0.6 * Noise(p, 0.5, 28), out var core);
                double nook = f.Corner * Math.Exp(-Sq(f.DWall / 0.6));
                double d = 0.22 * scree + 0.34 * edge + 0.25 * foot + 0.3 * nook + 0.33 * Math.Min(1, spill) + 0.0004 + 0.05 * Smooth(0.12, 0.4, f.Slope) * Smooth(0.5, 0.8, Noise(p, 3, 29));
                d *= Smooth(0.1, 0.8, f.DDoor);
                if (roll >= d) return;
                // graded: big against what sheds or stops it, small where it has rolled furthest
                double t = Math.Max(Math.Max(scree, core), Math.Max(Math.Max(foot * 0.7, nook * 0.6), edge * 0.6));
                double scale = Math.Max(0.5, Math.Min(2.4, (0.6 + 1.5 * t * t) * jit));
                stones.Add(new Cand { P = p, Kind = "stone", Scale = scale, R = RStone * scale, Prio = scale, Yaw = yaw, Pick = pick, Lift = -0.01 });
            });
            Prune(stones, rubble, 0.7);
            Emit(list, stones);
        }

        /// Nobody walks here: 0 on used ground, 1 in a lot, a corner, far from any track or door.
        static double Untrodden(in Field f)
        {
            double away = Smooth(2.0, 3.2, f.DDoor);
            double far = Smooth(3.0, 4.5, f.DTrack) * away;
            double lot = f.Lot ? Smooth(1.2, 2.2, f.DTrack) * away : 0;
            double nook = Math.Max(f.Corner, f.Front ? 0 : f.Shelter) * Smooth(1.2, 2.2, f.DTrack) * away;
            return Math.Max(far, Math.Max(lot, nook));
        }

        /// Tall grass is waist-high wheat: only in a dead corner or an untrodden lot, never before a facade or near a door.
        static double TallGround(in Field f)
        {
            if (f.Front && f.DWall < 6) return 0;
            double off = Smooth(1.5, 2.5, f.DTrack) * Smooth(3.0, 4.5, f.DDoor);
            return Math.Max(f.Lot ? 0.6 : 0, f.Corner) * off;
        }

        void Shrubs(List<Placed> list)
        {
            var shrubs = new List<Cand>();
            Lattice(1.3, 4, 41, (p, r) =>
            {
                double roll = r.Next(), jit = r.Range(0, 1), yaw = r.Range(0, 6.2832); int pick = r.Int(1000);
                var f = At(p); if (f.Inside || f.DTrack < 1.2 || f.DDoor < 1.5 || f.DWall < 0.4) return;
                Near(p, out var clear, out var rock, out _); if (clear < 0.35) return;
                double lee = rock < 1.4 ? Smooth(1.4, 0.4, rock) : 0;
                double h = Untrodden(f) * (0.5 * f.Corner + 0.35 * f.Shelter + (f.Lot ? 0.3 : 0) + 0.12) + 0.3 * lee * Smooth(1.2, 2.5, f.DTrack);
                h *= Smooth(0.4, 0.65, Noise(p, 8, 42));
                if (roll >= h * 0.8 * Math.Min(1.5, mul)) return;
                double scale = 0.8 + 0.8 * Math.Min(1, 0.5 * h + 0.5 * jit);
                shrubs.Add(new Cand { P = p, Kind = "shrub", Scale = scale, R = RShrub * scale, Prio = scale, Yaw = yaw, Pick = pick });
            });
            Prune(shrubs);
            foreach (var c in shrubs) if (!c.Dead) AddBlob(c.P, c.R * 0.55, 0.5, false);
            Emit(list, shrubs);
        }

        /// How well grass does at a point, 0..1, before drifts: wear, the door's corridor, long bare and thick stretches,
        /// and the things that hold water or keep feet away.
        double GrassHabitat(V2 p, in Field f, double hug, out double open)
        {
            double wear = Smooth(0.1, 1.5, f.DTrack + 0.7 * (Noise(p, 2.5, 51) - 0.5));
            double corridor = Smooth(0.35, 1.5, f.DDoor);
            double stretch = Smooth(0.42, 0.6, 0.65 * Noise(p, 11, 52) + 0.35 * Noise(p, 4.5, 53));
            double runs = Smooth(0.35, 0.6, Noise(p, 5, 54));
            double slope = 1 - 0.6 * Smooth(0.25, 0.6, f.Slope);
            open = wear * corridor * slope;
            if (f.Lot) stretch = Math.Max(stretch, 0.8);
            // the lip of the track, where the rain runs off the packed earth and feet rarely stray
            double lip = Math.Exp(-Sq((f.DTrack - 0.9) / 0.5)) * runs;
            double broad = stretch * (0.12 + 0.6 * lip + 0.5 * f.Hollow + (f.Lot ? 0.7 : 0) + 0.35 * f.Crown + 0.2 * Smooth(2.5, 4, f.DTrack));
            return open * Clamp(broad + f.Shelter * (0.45 + 0.55 * runs) + 0.9 * f.Corner + 0.7 * hug);
        }

        void Grass(List<Placed> list)
        {
            // drifts: parents drawn where the habitat is good, each a long patch lying along the wall or the track edge
            var drifts = new Grid<Drift>(4); var big = new Grid<Drift>(4); var tall = new Grid<Drift>(4);
            void Parents(double cell, int per, ulong k, double aMin, double aMax, double rate, bool small)
            {
                Lattice(cell, 8, k, (p, r) =>
                {
                    for (int n = 0; n < per; n++)
                    {
                        var q = p + new V2(r.Range(-0.5, 0.5), r.Range(-0.5, 0.5)) * cell; double roll = r.Next(), u = r.Next(), b = r.Range(0.22, 0.45), round = r.Range(0.55, 0.85), turn = r.Range(-0.2, 0.2);
                        var f = At(q); if (f.Inside || f.DTrack < 0.3) continue;
                        Near(q, out var clear, out _, out var hug); if (clear < 0) continue;
                        double h = GrassHabitat(q, f, hug, out var open);
                        // small drifts seed from the skirts of the large ones, so a patch trails off in tufts; few stand alone
                        if (small) { KernelSum(big, q, 0.45, out var skirt); h = Math.Max(h * 0.2, open * Math.Min(1, 1.6 * skirt) * 0.75); }
                        if (roll > rate * Math.Pow(h, 1.3)) continue;
                        double a = aMin + (aMax - aMin) * u * u;                          // many short, few long
                        V2 ax = f.DWall < 1.6 ? f.WallDir : f.LaneDir;
                        if (f.DWall >= 1.6 && f.DTrack >= 3)
                        {
                            // open ground: rounder, and drawn out downhill where there is a slope
                            b = round; double e = Math.Max(4, hf.Step); var fall = new V2(hf.At(q + new V2(-e, 0)) - hf.At(q + new V2(e, 0)), hf.At(q + new V2(0, -e)) - hf.At(q + new V2(0, e)));
                            if (fall.Len / (2 * e) > 0.03) ax = fall.Norm;
                        }
                        double c = Math.Cos(turn), sn = Math.Sin(turn);
                        var d = new Drift { At = q, Ax = new V2(ax.X * c - ax.Y * sn, ax.X * sn + ax.Y * c), A = a, B = Math.Max(small ? 0.3 : 0.5, a * b), W = 0.55 + 0.45 * h };
                        AddDrift(drifts, d); if (!small) AddDrift(big, d);
                        Drifts.Add(new GrassDrift { At = d.At, Axis = d.Ax, Along = d.A, Across = d.B, Weight = d.W });
                    }
                });
            }
            Parents(3.2, 3, 61, 1.6, 4.2, 0.9, false);
            Parents(1.2, 1, 62, 0.45, 1.3, 0.55, true);
            Lattice(3.2, 7, 63, (p, r) =>
            {
                for (int k = 0; k < 2; k++)
                {
                    var q = p + new V2(r.Range(-1.6, 1.6), r.Range(-1.6, 1.6)); double roll = r.Next(), a = r.Range(1.0, 2.2), b = r.Range(0.55, 0.9), any = r.Range(0, 3.1416);
                    var f = At(q); if (f.Inside) continue;
                    double h = TallGround(f) * Smooth(0.45, 0.65, 0.6 * Noise(q, 11, 52) + 0.4 * Noise(q, 6, 64));
                    if (roll > 0.6 * h) continue;
                    V2 ax = f.DWall < 2 ? f.WallDir : new V2(Math.Cos(any), Math.Sin(any));
                    AddDrift(tall, new Drift { At = q, Ax = ax, A = a * 0.7, B = a * b * 0.7, W = 1 });
                    Drifts.Add(new GrassDrift { At = q, Axis = ax, Along = a * 0.7, Across = a * b * 0.7, Weight = 1, Tall = true });
                }
            });

            var high = new List<Cand>(); double cellT = 0.3 / Math.Sqrt(mul);
            Lattice(cellT, 1, 65, (p, r) =>
            {
                double roll = r.Next(), jit = r.Range(0.88, 1.14), yaw = r.Range(0, 6.2832); int pick = r.Int(1000);
                double sum = KernelSum(tall, p, 0.6 + 0.8 * Noise(p, 0.7, 66), out var core); if (sum <= 0) return;
                var f = At(p); if (f.Inside || f.DTrack < 1.2 || f.DDoor < 1.5) return;
                Near(p, out var clear, out _, out _); if (clear < 0.05) return;
                if (roll >= Math.Min(1, sum) * Math.Min(1, 1.5 * TallGround(f)) * 0.85) return;
                double scale = Math.Min(0.6, (0.4 + 0.2 * Math.Min(1, core)) * jit);        // small: at full size it hides the houses
                high.Add(new Cand { P = p, Kind = "tallgrass", Scale = scale, R = RTall * 2 * scale, Prio = scale, Yaw = yaw, Pick = pick });
            });
            Prune(high);
            Emit(list, high);

            var grass = new List<Cand>(); double cell = 0.2 / Math.Sqrt(mul);
            Lattice(cell, 1, 67, (p, r) =>
            {
                double roll = r.Next(), jit = r.Range(0.86, 1.16), yaw = r.Range(0, 6.2832); int pick = r.Int(1000);
                var f = At(p); if (f.Inside || f.DTrack < 0.12 || f.DDoor < 0.15) return;
                Near(p, out var clear, out _, out var hug); if (clear < 0.03) return;
                double sum = KernelSum(drifts, p, 0.6 + 0.8 * Noise(p, 0.6, 68), out var core);
                double h = GrassHabitat(p, f, hug, out var open);
                // the thin line that hugs whatever stands still: wall feet, rocks, sills and the edges of steps, broken into runs
                double line = Smooth(0.38, 0.58, Noise(p, 1.6, 69));
                double foot = Math.Exp(-Sq(f.DWall / 0.34)) * (0.55 + 0.45 * f.Shade) * (f.Front ? 0.8 : 1) * line;
                double sill = f.DSill < 0.9 ? Math.Exp(-Sq(f.DWall / 0.25)) * 0.5 : 0;
                double step = f.Steps ? Math.Exp(-Sq((f.DTrack - 0.2) / 0.2)) * 0.5 * line : 0;
                double hugging = Math.Max(Math.Max(foot, sill), Math.Max(step, 0.85 * hug * (0.5 + 0.5 * line)));
                double drift = Math.Min(1, sum) * (0.4 + 0.6 * h) * open;
                drift *= Smooth(0.1, 0.4, drift) * 1.15;                       // poor ground shrinks a drift; it does not thin it to a sprinkle
                double d = Math.Max(drift, hugging * Smooth(0.15, 0.5, f.DDoor)) + 0.003 * h;
                if (roll >= d) return;
                double scale = drift >= hugging ? (0.6 + 0.75 * Math.Min(1, core)) * jit : (0.55 + 0.5 * hugging) * jit;
                grass.Add(new Cand { P = p, Kind = "grass", Scale = scale, R = RGrass * scale, Prio = scale, Yaw = yaw, Pick = pick });
            });
            Prune(grass, high, 0.8);
            Emit(list, grass);
        }
    }
}
