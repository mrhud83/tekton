// The working life of the village: farmland, places for animals and a humble market (owner, 2026-12-22).
//  - Fields take their shapes from the gaps the map leaves between houses, lanes and door plots: the open ground
//    is measured on a grid, shared out from the widest places, and each share's outline becomes a field. Low
//    field-stone walls, wattle and earth banks stand along parts of it, with gaps and a stile; furrows run across
//    the slope, bend and die out; each field is in patches (barley, beans, kale, flax, onions, stubble, fallow).
//  - Places for animals: a fold of stones or hurdles, a pigsty, a hen place, a pole-and-thatch shelter for the ox
//    and the donkey, feeding racks, a stone trough, mud at the gates. No animals are built: `Anchors` says where
//    they would stand (kind, place, facing, how many).
//  - A market where lanes meet: four to eight pitches, no two alike, some empty.
// Nothing here is a building: nothing has four walls and a door, and no roof covers 12 square metres. Nothing
// stands on a mapped footprint, a lane or a door's way, and nothing tall stands in the look from the home's
// front. Everything comes from the map and the seed (Rng.For), so it is the same in any build order.
// Triangles: `Budget` near the home in all, thinning with distance; beyond `FarFrom` a holding is a few hundred.
using System;
using System.Collections.Generic;

namespace Tekton
{
    /// Where an animal would stand: kind (goat, sheep, hen, donkey, ox, dog, cat), place, facing, how many.
    public sealed class Anchor { public string Kind, Holding; public V3 At; public V2 Facing; public int Count; }

    public sealed class Holding
    {
        /// field, fold, sty, hens, shelter, market
        public string Kind, Id, Note; public V2 At; public double Radius, Dist; public int Triangles;
        /// A field's outline; null for the rest.
        public List<V2> Ring;
        /// What stands here: the centre and reach of each piece (a market's pitches, a fold's wall).
        public List<(V2 at, double radius)> Pieces = new List<(V2, double)>();
    }

    public sealed class HoldingsResult
    {
        public List<Holding> Made = new List<Holding>(); public List<Anchor> Anchors = new List<Anchor>();
        /// Circles that cover every holding, for grass, trees and stones to keep out of.
        public List<(V2 at, double radius)> KeepOut = new List<(V2, double)>();
        public int Triangles;
        public bool Covers(V2 p, double pad = 0)
        {
            foreach (var h in Made)
            {
                if ((p - h.At).Len > h.Radius + pad) continue;
                if (h.Ring != null) { if (Geo.Inside(h.Ring, p)) return true; if (pad > 0) for (int i = 0; i < h.Ring.Count; i++) if (Geo.SegDist(p, h.Ring[i], h.Ring[(i + 1) % h.Ring.Count], out _) < pad) return true; continue; }
                foreach (var q in h.Pieces) if ((q.at - p).Len < q.radius + pad) return true;
            }
            return false;
        }
    }

    public sealed class HoldingsSite
    {
        public Plan Plan; public ulong Seed; public Func<V2, double> Ground;
        /// The middle of it all (the home's front), and the way the home looks out; HomeOut is zero where there is no home.
        public V2 Home, HomeOut;
        public List<(V3 at, V3 outward, double width, string id)> Doors = new List<(V3, V3, double, string)>();
        /// Ground already taken (door plots, pools).
        public List<(V2 at, double radius)> Taken = new List<(V2, double)>();
        public double Reach = 170;
        /// Lay out only, build nothing (tests and plans).
        public bool PlanOnly;
        /// Build only these kinds (look frames); null builds all.
        public string Only;
        /// How much of the ground at a point is worn track (0..1), known within TrackReach of TrackAt (the finely made
        /// ground). Where it is known the market may stand inside a wide street's mapped width, beside the track.
        public Func<V2, double> Track; public V2 TrackAt; public double TrackReach;
        /// The ground's own weights at a point (GroundSample.W), so that what is laid on it fades into it with no seam.
        public Func<V2, V3> GroundW;
        /// Where detail is greatest; the home unless a look frame stands elsewhere. Only what lies within BuildWithin of it is built.
        public V2? Eye; public double BuildWithin = 1e9;
        /// The most triangles all of it may cost.
        public int Budget = Holdings.Budget;
    }

    public static partial class Holdings
    {
        public const int Budget = 350000; public const double FarFrom = 170, Cell = 1.5;
        static readonly V3 Up = new V3(0, 1, 0);

        // ------------------------------------------------------------------ the open ground
        sealed class Lay
        {
            public HoldingsSite S; public int N; public double X0, Y0; public bool[,] Blocked, BlockedM; public double[,] D, DM; public int[,] Label; public ValueNoise Nz;
            public V2 P(int i, int j) => new V2(X0 + (i + 0.5) * Cell, Y0 + (j + 0.5) * Cell);
            public bool In(int i, int j) => i >= 0 && j >= 0 && i < N && j < N;
            public void Ij(V2 p, out int i, out int j) { i = (int)Math.Floor((p.X - X0) / Cell); j = (int)Math.Floor((p.Y - Y0) / Cell); }
            public double Dist(V2 p) { Ij(p, out int i, out int j); return In(i, j) ? D[i, j] : 0; }
            public double DistM(V2 p) { Ij(p, out int i, out int j); return In(i, j) ? DM[i, j] : 0; }
            public void Block(V2 c, double r) { Block(Blocked, c, r); Block(BlockedM, c, r); }
            public void BlockSeg(V2 a, V2 b, double r) { BlockSeg(Blocked, a, b, r); BlockSeg(BlockedM, a, b, r); }
            public void Block(bool[,] Blocked, V2 c, double r)
            {
                Ij(c - new V2(r, r), out int i0, out int j0); Ij(c + new V2(r, r), out int i1, out int j1);
                for (int i = Math.Max(0, i0); i <= Math.Min(N - 1, i1); i++) for (int j = Math.Max(0, j0); j <= Math.Min(N - 1, j1); j++) if ((P(i, j) - c).Len < r) Blocked[i, j] = true;
            }
            public void BlockSeg(bool[,] Blocked, V2 a, V2 b, double r)
            {
                Ij(new V2(Math.Min(a.X, b.X) - r, Math.Min(a.Y, b.Y) - r), out int i0, out int j0); Ij(new V2(Math.Max(a.X, b.X) + r, Math.Max(a.Y, b.Y) + r), out int i1, out int j1);
                for (int i = Math.Max(0, i0); i <= Math.Min(N - 1, i1); i++) for (int j = Math.Max(0, j0); j <= Math.Min(N - 1, j1); j++) if (Geo.SegDist(P(i, j), a, b, out _) < r) Blocked[i, j] = true;
            }
            /// Metres from each free cell to the nearest taken one (a chamfer, two passes).
            public void Measure() { Measure(Blocked, D); Measure(BlockedM, DM); }
            static void Measure(bool[,] Blocked, double[,] D)
            {
                int N = Blocked.GetLength(0); bool In(int i, int j) => i >= 0 && j >= 0 && i < N && j < N;
                const double A = Cell, B = Cell * 1.41421356;
                for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) D[i, j] = Blocked[i, j] ? 0 : 1e9;
                double G(int i, int j) => In(i, j) ? D[i, j] : 0;
                for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { double d = D[i, j]; if (d == 0) continue; d = Math.Min(d, Math.Min(Math.Min(G(i - 1, j) + A, G(i, j - 1) + A), Math.Min(G(i - 1, j - 1) + B, G(i + 1, j - 1) + B))); D[i, j] = d; }
                for (int j = N - 1; j >= 0; j--) for (int i = N - 1; i >= 0; i--) { double d = D[i, j]; if (d == 0) continue; d = Math.Min(d, Math.Min(Math.Min(G(i + 1, j) + A, G(i, j + 1) + A), Math.Min(G(i + 1, j + 1) + B, G(i - 1, j + 1) + B))); D[i, j] = d; }
            }
        }

        /// Half the width that is the lane's own: nothing of a holding comes inside it.
        public static double LaneHalf(Street st) => Math.Max(0.8, st.Width / 2 * (st.Kind == "trail" ? 0.8 : 1));

        /// True where something tall would stand between the home's front and the mountain it looks at.
        public static bool InView(HoldingsSite s, V2 p, double pad = 0)
        {
            if (s.HomeOut.Len < 0.5) return false; var o = s.HomeOut.Norm; var v = p - s.Home; double along = V2.Dot(v, o), side = Math.Abs(V2.Cross(o, v));
            return along > -2 - pad && along < 95 && side < 4 + pad + along * 0.42;
        }

        static Lay Measure(HoldingsSite s)
        {
            var l = new Lay { S = s, Nz = new ValueNoise(s.Seed ^ 0x401D1265UL) }; double reach = s.Reach;
            l.X0 = Math.Floor((s.Home.X - reach) / Cell) * Cell; l.Y0 = Math.Floor((s.Home.Y - reach) / Cell) * Cell; l.N = (int)Math.Ceiling(2 * reach / Cell) + 1;
            l.Blocked = new bool[l.N, l.N]; l.BlockedM = new bool[l.N, l.N]; l.D = new double[l.N, l.N]; l.DM = new double[l.N, l.N]; l.Label = new int[l.N, l.N];
            // the rim is not a circle: the worked land ends raggedly, as the village does
            for (int i = 0; i < l.N; i++) for (int j = 0; j < l.N; j++)
                {
                    var p = l.P(i, j); double d = (p - s.Home).Len;
                    if (d > reach * (0.8 + 0.2 * l.Nz.At(p.X * 0.013 + 3, p.Y * 0.013)) - 2) l.Blocked[i, j] = l.BlockedM[i, j] = true;
                }
            var w = s.Plan.World;
            foreach (var b in s.Plan.Near(s.Home, reach + 40))
            {
                double x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9; foreach (var q in b.Ring) { x0 = Math.Min(x0, q.X); y0 = Math.Min(y0, q.Y); x1 = Math.Max(x1, q.X); y1 = Math.Max(y1, q.Y); }
                const double clear = 1.3;
                l.Ij(new V2(x0 - clear, y0 - clear), out int i0, out int j0); l.Ij(new V2(x1 + clear, y1 + clear), out int i1, out int j1);
                for (int i = Math.Max(0, i0); i <= Math.Min(l.N - 1, i1); i++) for (int j = Math.Max(0, j0); j <= Math.Min(l.N - 1, j1); j++)
                    {
                        if (l.Blocked[i, j] && l.BlockedM[i, j]) continue; var p = l.P(i, j); bool hit = Geo.Inside(b.Ring, p);
                        for (int k = 0; k < b.Ring.Count && !hit; k++) hit = Geo.SegDist(p, b.Ring[k], b.Ring[(k + 1) % b.Ring.Count], out _) < clear;
                        if (hit) l.Blocked[i, j] = l.BlockedM[i, j] = true;
                    }
            }
            foreach (var st in w.Streets)
            {
                if (Geo.LineDist(s.Home, st.Line, out _, out _) > reach + 20) continue; double r = LaneHalf(st) + 1.3;
                for (int k = 1; k < st.Line.Count; k++) l.BlockSeg(l.Blocked, st.Line[k - 1], st.Line[k], r);
            }
            // the market's own reckoning of the lanes: where the worn track is known, only the track is the lane
            for (int i = 0; i < l.N; i++) for (int j = 0; j < l.N; j++)
                {
                    if (l.BlockedM[i, j]) continue; var p = l.P(i, j);
                    if (s.Track != null && (p - s.TrackAt).Len < s.TrackReach)
                    {
                        double t = s.Track(p); for (int a = 0; a < 6 && t < 0.04; a++) t = Math.Max(t, s.Track(p + new V2(Math.Cos(a * 1.047), Math.Sin(a * 1.047)) * 1.1));
                        if (t >= 0.04) l.BlockedM[i, j] = true;
                    }
                    else if (l.Blocked[i, j]) l.BlockedM[i, j] = true;
                }
            // before every mapped front the ground is left for its door, wherever along it the door turns out to be
            foreach (var b in s.Plan.Near(s.Home, reach + 10)) foreach (var e in s.Plan.Site(b).Edges)
                {
                    if (e.Kind != EdgeKind.Front || e.Length < 1.4) continue; var o = e.Out.Norm; var m = V2.Lerp(e.A, e.B, 0.5);
                    l.BlockSeg(m, m + o * 8, 2.2); for (double t = 0; t <= e.Length; t += 1.2) { var q = e.A + (e.B - e.A).Norm * t; l.BlockSeg(q, q + o * 4.5, 0.8); }
                }
            foreach (var d in s.Doors) { var a = new V2(d.at.X, d.at.Z); var o = new V2(d.outward.X, d.outward.Z).Norm; l.BlockSeg(a, a + o * 8, d.width / 2 + 1.6); }
            foreach (var t in s.Taken) l.Block(t.at, t.radius + 1.0);
            if (s.HomeOut.Len > 0.5) l.BlockSeg(s.Home, s.Home + s.HomeOut.Norm * 16, 5.5);    // the ground before the home's own door stays as it is
            l.Measure(); return l;
        }

        // ------------------------------------------------------------------ what goes where
        sealed class Spot { public string Kind, Sub; public V2 At, Face; public double R; public List<(V2 at, V2 face)> Pitches; public List<V2> Ring; public double Area; }

        static ulong CellKey(Lay l, int i, int j) => (ulong)(long)Math.Round((l.X0 + i * Cell) / Cell) * 0x9E3779B97F4A7C15UL ^ (ulong)(long)Math.Round((l.Y0 + j * Cell) / Cell) * 0xC2B2AE3D27D4EB4FUL;
        static string Name(V2 p) => FormattableString.Invariant($"{Math.Round(p.X / Cell):0},{Math.Round(p.Y / Cell):0}");

        /// The market: the meeting of lanes with the most room beside it, not in the home's look-out.
        static Spot Market(Lay l)
        {
            var s = l.S; var streets = new List<Street>(); foreach (var st in s.Plan.World.Streets) if (Geo.LineDist(s.Home, st.Line, out _, out _) < s.Reach) streets.Add(st);
            var nodes = new List<(V2 p, int ways)>();
            void Node(V2 p, int ways) { for (int k = 0; k < nodes.Count; k++) if ((nodes[k].p - p).Len < 7) { nodes[k] = (nodes[k].p, nodes[k].ways + ways); return; } nodes.Add((p, ways)); }
            for (int a = 0; a < streets.Count; a++) for (int b = a + 1; b < streets.Count; b++)
                {
                    var la = streets[a].Line; var lb = streets[b].Line;
                    for (int i = 1; i < la.Count; i++) for (int j = 1; j < lb.Count; j++)
                        {
                            V2 p = la[i - 1], r = la[i] - la[i - 1], q = lb[j - 1], t = lb[j] - lb[j - 1]; double den = V2.Cross(r, t);
                            if (Math.Abs(den) > 1e-9) { double u = V2.Cross(q - p, t) / den, v = V2.Cross(q - p, r) / den; if (u >= -0.02 && u <= 1.02 && v >= -0.02 && v <= 1.02) { Node(p + r * u, 2); continue; } }
                            foreach (var e in new[] { lb[0], lb[lb.Count - 1] }) if (Geo.SegDist(e, la[i - 1], la[i], out _) < 1.5) Node(e, 2);
                            foreach (var e in new[] { la[0], la[la.Count - 1] }) if (Geo.SegDist(e, lb[j - 1], lb[j], out _) < 1.5) Node(e, 2);
                        }
                }
            nodes.Sort((x, y) => { int k = x.p.X.CompareTo(y.p.X); return k != 0 ? k : x.p.Y.CompareTo(y.p.Y); });
            Spot best = null; double bestScore = 0;
            foreach (var nd in nodes)
            {
                double dist = (nd.p - s.Home).Len; if (dist > Math.Min(110, s.Reach * 0.7) || InView(s, nd.p, 6)) continue;
                var r = Rng.For("market:" + Name(nd.p), s.Seed, Purpose.Props);
                // the market keeps to one side of the meeting, round a patch of open ground of its own
                V2 mid = nd.p; double room = 0;
                for (double rad = 3; rad < 19; rad += 1.5) for (int a = 0; a < 20; a++)
                    {
                        double ang = a * (2 * Math.PI / 20) + rad; var p = nd.p + new V2(Math.Cos(ang), Math.Sin(ang)) * rad; if (InView(s, p, 7) || (s.HomeOut.Len > 0.5 && (p - s.Home).Len < 16)) continue;
                        double v = Math.Min(l.DistM(p), 7) - rad * 0.16 + 0.8 * l.Nz.At(p.X * 0.3, p.Y * 0.3); if (v > room) { room = v; mid = p; }
                    }
                if (room < 2.5) continue;
                var cand = new List<(V2 p, double key)>();
                for (double rad = 2.6; rad < 12.5; rad += 0.9) for (int a = 0; a < 22; a++)
                    {
                        double ang = a * (2 * Math.PI / 22) + rad * 0.61; var p = mid + new V2(Math.Cos(ang), Math.Sin(ang)) * rad;
                        if (l.DistM(p) < 1.9 || InView(s, p, 3)) continue;
                        cand.Add((p, rad + r.Range(0, 3.5)));
                    }
                cand.Sort((x, y) => x.key.CompareTo(y.key));
                var took = new List<V2>(); int want = 6 + r.Int(3);
                foreach (var cd in cand) { if (took.Count >= want) break; bool ok = true; foreach (var q in took) if ((q - cd.p).Len < 3.1 + 1.0 * l.Nz.At(cd.p.X * 0.9, cd.p.Y * 0.9)) { ok = false; break; } if (ok) took.Add(cd.p); }
                if (took.Count < 4) continue;
                double score = Math.Min(took.Count, 6) * 10 + took.Count + Math.Min(nd.ways, 6) * 2 - Math.Abs(dist - 38) * 0.7 + r.Range(0, 3);
                if (score <= bestScore) continue; bestScore = score;
                best = new Spot { Kind = "market", At = mid, R = 0, Pitches = new List<(V2, V2)>() };
                foreach (var p in took)
                {
                    var f = Rot((mid - p).Norm, r.Range(-0.55, 0.55));      // each looks more or less to the middle, none squarely
                    best.Pitches.Add((p, f)); best.R = Math.Max(best.R, (p - mid).Len + 2.6);
                }
            }
            return best;
        }

        /// Places for animals: each wants a free round of ground near a house, away from the others of its kind.
        static List<Spot> Animals(Lay l)
        {
            var s = l.S; var made = new List<Spot>();
            // kind, radius, nearest and furthest from the home
            var wants = new (string kind, string sub, double r, double d0, double d1)[]
            {
                ("hens", "a", 3.0, 14, 48), ("fold", "goat", 4.4, 22, 62), ("shelter", "ox", 3.6, 26, 80), ("sty", "a", 2.9, 30, 85),
                ("fold", "sheep", 5.0, 60, 140), ("hens", "b", 3.0, 55, 125), ("sty", "b", 2.9, 85, 150), ("hens", "c", 2.8, 95, 160), ("fold", "hurdle", 4.2, 100, 165),
            };
            var cells = new List<(ulong key, int i, int j)>();
            for (int i = 0; i < l.N; i++) for (int j = 0; j < l.N; j++) if (l.D[i, j] >= 3.2) cells.Add((Rng.Hash("a", CellKey(l, i, j) ^ s.Seed), i, j));
            cells.Sort((x, y) => x.key.CompareTo(y.key));
            foreach (var wn in wants)
            {
                if (wn.d0 > s.Reach) continue;
                foreach (var c in cells)
                {
                    double d = l.D[c.i, c.j]; if (d < wn.r + 0.8 || d > wn.r + 7.5) continue;         // by a wall or a lane, not out in the middle of a field
                    var p = l.P(c.i, c.j); double dist = (p - s.Home).Len; if (dist < wn.d0 || dist > wn.d1 || InView(s, p, wn.r + 2)) continue;
                    bool ok = true; foreach (var m in made) { double gap = (m.At - p).Len; if (gap < m.R + wn.r + 6 || (m.Kind == wn.kind && gap < 34)) { ok = false; break; } }
                    if (!ok) continue;
                    // it faces the open ground: away from the nearest thing
                    V2 away = new V2(0, 0); for (int a = 0; a < 16; a++) { var dir = new V2(Math.Cos(a * Math.PI / 8), Math.Sin(a * Math.PI / 8)); away = away + dir * l.Dist(p + dir * (wn.r + 2.5)); }
                    made.Add(new Spot { Kind = wn.kind, Sub = wn.sub, At = p, R = wn.r, Face = away.Len > 1e-6 ? away.Norm : new V2(1, 0) }); break;
                }
            }
            return made;
        }

        /// Fields: the open ground shared out from its widest places, each share one field, with ways left between.
        static List<Spot> Fields(Lay l)
        {
            var s = l.S; int N = l.N; var seeds = new List<(int i, int j, double d)>();
            var order = new List<(double d, ulong key, int i, int j)>();
            for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) if (l.D[i, j] >= 3.2) order.Add((l.D[i, j], CellKey(l, i, j), i, j));
            order.Sort((x, y) => { int k = y.d.CompareTo(x.d); return k != 0 ? k : x.key.CompareTo(y.key); });
            foreach (var c in order)
            {
                var p = l.P(c.i, c.j); bool ok = true; double want = 11 + 13 * l.Nz.At(p.X * 0.021 + 40, p.Y * 0.021);         // small fields here, wider ones there
                foreach (var q in seeds) if ((l.P(q.i, q.j) - p).Len < want) { ok = false; break; }
                if (ok) seeds.Add((c.i, c.j, c.d));
            }
            // each seed spreads over the free ground at its own pace; slow where the noise is high, so no border is straight
            var cost = new double[N, N]; for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) { cost[i, j] = 1e18; l.Label[i, j] = -1; }
            var heap = new SortedSet<(double c, int i, int j, int k)>();
            for (int k = 0; k < seeds.Count; k++) { cost[seeds[k].i, seeds[k].j] = 0; heap.Add((0, seeds[k].i, seeds[k].j, k)); }
            var limit = new double[seeds.Count]; for (int k = 0; k < seeds.Count; k++) { var p = l.P(seeds[k].i, seeds[k].j); limit[k] = 9 + 11 * l.Nz.At(p.X * 0.05 + 9, p.Y * 0.05 + 2) + seeds[k].d * 0.8; }
            int[] di = { 1, -1, 0, 0, 1, 1, -1, -1 }, dj = { 0, 0, 1, -1, 1, -1, 1, -1 };
            while (heap.Count > 0)
            {
                var top = heap.Min; heap.Remove(top); if (top.c > cost[top.i, top.j]) continue; l.Label[top.i, top.j] = top.k;
                for (int q = 0; q < 8; q++)
                {
                    int i = top.i + di[q], j = top.j + dj[q]; if (!l.In(i, j) || l.D[i, j] < 1.0) continue; var p = l.P(i, j);
                    double step = (q < 4 ? Cell : Cell * 1.414) * (0.55 + 1.5 * l.Nz.At(p.X * 0.11 + top.k * 7.3, p.Y * 0.11 - top.k * 3.1)), c = top.c + step;
                    if (c > limit[top.k] || c >= cost[i, j]) continue; cost[i, j] = c; heap.Add((c, i, j, top.k));
                }
            }
            // a way is left between two fields: a cell beside another field's cell belongs to neither
            var keep = new bool[N, N];
            for (int i = 0; i < N; i++) for (int j = 0; j < N; j++)
                {
                    int k = l.Label[i, j]; if (k < 0) continue; bool edge = false;
                    for (int q = 0; q < 8 && !edge; q++) { int a = i + di[q], b = j + dj[q]; if (l.In(a, b) && l.Label[a, b] >= 0 && l.Label[a, b] > k) edge = true; }
                    keep[i, j] = !edge;
                }
            // a field is a piece of ground, not a spill: what is too narrow to turn a plough in is left out of it
            {
                var core = new bool[N, N];
                for (int i = 0; i < N; i++) for (int j = 0; j < N; j++)
                    {
                        if (!keep[i, j]) continue; bool all = true;
                        for (int q = 0; q < 4 && all; q++) { int a = i + di[q], b = j + dj[q]; all = l.In(a, b) && keep[a, b] && l.Label[a, b] == l.Label[i, j]; }
                        core[i, j] = all;
                    }
                for (int k = 0; k < seeds.Count; k++) core[seeds[k].i, seeds[k].j] |= keep[seeds[k].i, seeds[k].j];
                var open = new bool[N, N];
                for (int i = 0; i < N; i++) for (int j = 0; j < N; j++)
                    {
                        if (!keep[i, j]) continue; bool any = core[i, j];
                        for (int q = 0; q < 8 && !any; q++) { int a = i + di[q], b = j + dj[q]; any = l.In(a, b) && core[a, b] && l.Label[a, b] == l.Label[i, j]; }
                        open[i, j] = any;
                    }
                keep = open;
            }
            var made = new List<Spot>();
            for (int k = 0; k < seeds.Count; k++)
            {
                var sp = l.P(seeds[k].i, seeds[k].j); var r = Rng.For("field:" + Name(sp), s.Seed, Purpose.Yard);
                // not every gap is tilled: some is left as common ground, more of it far from the doors
                if (r.Chance(0.22 + 0.2 * Math.Min(1, (sp - s.Home).Len / s.Reach))) continue;
                var ring = Outline(l, keep, k, seeds[k].i, seeds[k].j); if (ring == null) continue;
                double area = Math.Abs(Geo.Area(ring)); if (area < 45) continue;
                var c = Geo.Centroid(ring); double rad = 0; foreach (var q in ring) rad = Math.Max(rad, (q - c).Len);
                made.Add(new Spot { Kind = "field", At = c, R = rad, Ring = ring, Area = area });
            }
            return made;
        }

        /// The outline of one field's cells as a soft ring: the grid's steps are walked, smoothed away, and bent by noise.
        static List<V2> Outline(Lay l, bool[,] keep, int k, int si, int sj)
        {
            int N = l.N; bool Mine(int i, int j) => l.In(i, j) && keep[i, j] && l.Label[i, j] == k;
            if (!Mine(si, sj)) return null;
            // the piece that holds the seed
            var seen = new HashSet<long>(); var stack = new Stack<(int, int)>(); stack.Push((si, sj)); seen.Add((long)si * N + sj);
            while (stack.Count > 0) { var (i, j) = stack.Pop(); foreach (var (a, b) in new[] { (i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1) }) if (Mine(a, b) && seen.Add((long)a * N + b)) stack.Push((a, b)); }
            bool Has(int i, int j) => i >= 0 && j >= 0 && i < N && j < N && seen.Contains((long)i * N + j);
            // walk the boundary with the field on the left, starting from its lowest-left cell
            int bi = si, bj = sj; foreach (long q in seen) { int i = (int)(q / N), j = (int)(q % N); if (j < bj || (j == bj && i < bi)) { bi = i; bj = j; } }
            var pts = new List<V2>(); int x = bi, y = bj, dx = 1, dy = 0, guard = 0;   // corner (x, y), heading east along the bottom edge
            int sx = x, sy = y;
            (int ci, int cj) Left(int px, int py, int hx, int hy) => hx == 1 ? (px, py) : hx == -1 ? (px - 1, py - 1) : hy == 1 ? (px - 1, py) : (px, py - 1);
            (int ci, int cj) Right(int px, int py, int hx, int hy) => hx == 1 ? (px, py - 1) : hx == -1 ? (px - 1, py) : hy == 1 ? (px, py) : (px - 1, py - 1);
            do
            {
                pts.Add(new V2(l.X0 + x * Cell, l.Y0 + y * Cell)); x += dx; y += dy;
                var al = Left(x, y, dx, dy); var ar = Right(x, y, dx, dy);
                if (!Has(al.ci, al.cj)) { int t = dx; dx = -dy; dy = t; }                 // nothing ahead on our side: turn left, round our own cell
                else if (Has(ar.ci, ar.cj)) { int t = dx; dx = dy; dy = -t; }           // the field goes on to the right: turn right
            } while ((x != sx || y != sy || dx != 1 || dy != 0) && guard++ < 20000);
            if (pts.Count < 8 || guard >= 20000) return null;
            // corners only where the walk turned would leave long straight runs: keep every step, then smooth hard
            for (int it = 0; it < 7; it++)
            {
                var nx2 = new List<V2>(pts.Count);
                for (int i = 0; i < pts.Count; i++) { var a = pts[(i + pts.Count - 1) % pts.Count]; var b = pts[i]; var c = pts[(i + 1) % pts.Count]; nx2.Add(b * 0.5 + (a + c) * 0.25); }
                pts = nx2;
            }
            // one point every metre or two, unevenly, pushed in and out by a slow noise
            var ring = new List<V2>(); double acc = 0, next = 0; var rr = Rng.For("ring:" + k + ":" + Name(l.P(si, sj)), l.S.Seed, Purpose.Yard);
            for (int i = 0; i < pts.Count; i++)
            {
                var a = pts[i]; var b = pts[(i + 1) % pts.Count]; acc += (b - a).Len;
                if (acc < next) continue; next = acc + rr.Range(1.0, 2.1);
                var nrm = (b - a).Norm.Perp; double push = (l.Nz.At(a.X * 0.16 + 70, a.Y * 0.16) - 0.5) * 1.5 + (l.Nz.At(a.X * 0.55 + 20, a.Y * 0.55) - 0.5) * 0.5;
                // never against a house or into a lane: draw back until it stands clear
                V2 best = a; double bestGap = -1e9;
                foreach (double o in new[] { push - 0.25, (push - 0.25) * 0.4, 0, -0.7, 0.7, -1.5, 1.5, -2.4, 2.4 }) { var q = a + nrm * o; double gap = Gap(l.S.Plan, q); if (gap > 0.9) { best = q; bestGap = gap; break; } if (gap > bestGap) { bestGap = gap; best = q; } }
                ring.Add(best);
            }
            if (ring.Count < 6) return null;
            return Geo.Area(ring) < 0 ? Reverse(ring) : ring;
        }
        /// Metres from a point to the nearest mapped house or lane edge; negative inside one.
        static double Gap(Plan plan, V2 p)
        {
            double best = 1e9;
            foreach (var b in plan.Near(p, 30)) { if (Geo.Inside(b.Ring, p)) return -1; var q = b.Ring; for (int i = 0; i < q.Count; i++) best = Math.Min(best, Geo.SegDist(p, q[i], q[(i + 1) % q.Count], out _)); }
            foreach (var st in plan.World.Streets) best = Math.Min(best, Geo.LineDist(p, st.Line, out _, out _) - LaneHalf(st));
            return best;
        }
        static List<V2> Reverse(List<V2> r) { var l = new List<V2>(r); l.Reverse(); return l; }

        // ------------------------------------------------------------------ the whole
        public static HoldingsResult Build(MeshBuilder mb, HoldingsSite s)
        {
            var res = new HoldingsResult(); if (s.Plan == null || s.Ground == null) return res;
            var l = Measure(s); var spots = new List<Spot>();
            var market = Market(l);
            if (market != null) { spots.Add(market); foreach (var p in market.Pitches) l.Block(p.at, 3.4); }
            l.Measure();
            var animals = Animals(l); foreach (var a in animals) l.Block(a.At, a.R + 2.2);
            spots.AddRange(animals); l.Measure();
            spots.AddRange(Fields(l));
            // the market and the animals' places first, then the fields, each nearest first: two fields could else spend it all
            var eye0 = s.Eye ?? s.Home; spots.Sort((a, b) => { int f = (a.Kind == "field").CompareTo(b.Kind == "field"); if (f != 0) return f; int k = (a.At - eye0).Len.CompareTo((b.At - eye0).Len); return k != 0 ? k : string.CompareOrdinal(a.Kind + Name(a.At), b.Kind + Name(b.At)); });
            var saved = mb.Weights;
            foreach (var sp in spots)
            {
                var eye = s.Eye ?? s.Home; var h = new Holding { Kind = sp.Kind, Id = sp.Kind + ":" + Name(sp.At), At = sp.At, Radius = sp.R + 1.2, Dist = (sp.At - eye).Len, Ring = sp.Ring, Note = sp.Sub };
                if (sp.Kind == "market") { foreach (var p in sp.Pitches) h.Pieces.Add((p.at, 2.3)); } else if (sp.Ring == null) h.Pieces.Add((sp.At, sp.R + 0.6));
                int t0 = mb.Triangles;
                if (!s.PlanOnly && h.Dist <= s.BuildWithin && (s.Only == null || s.Only.Contains(sp.Kind)))
                {
                    var r = Rng.For("holding:" + h.Id, s.Seed, Purpose.Yard); double detail = Detail(h.Dist);
                    // the budget is held whatever the map: once most of it is spent, what is left (the furthest) is made plainer
                    if (sp.Kind == "field")
                    {   // a field may take under half of what is left; about 340 triangles to the square metre at full detail
                        double fair = (s.Budget - res.Triangles) * 0.45 / Math.Max(1, sp.Area * FieldCost); if (fair < 1) detail = Math.Min(detail, Math.Max(0.02, Math.Pow(Math.Max(0, fair), 0.8)));
                    }
                    else detail = Math.Min(detail, Math.Max(0.02, (s.Budget - res.Triangles) * 0.5 / (sp.Kind == "market" ? 75000 : 30000)));      // a small purse makes these plainer too; what they cost at their finest
                    if (res.Triangles > s.Budget * 0.9) detail = 0.02;
                    var ctx = new Ctx { Mb = mb, S = s, G = s.Ground, R = r, Detail = detail, Res = res, H = h, L = l };
                    switch (sp.Kind)
                    {
                        case "market": BuildMarket(ctx, sp); break;
                        case "field": BuildField(ctx, sp); break;
                        case "fold": BuildFold(ctx, sp); break;
                        case "sty": BuildSty(ctx, sp); break;
                        case "hens": BuildHens(ctx, sp); break;
                        case "shelter": BuildShelter(ctx, sp); break;
                    }
                }
                h.Triangles = mb.Triangles - t0; res.Triangles += h.Triangles; res.Made.Add(h);
                if (h.Ring != null)
                {   // circles that cover the field
                    for (double x = h.At.X - h.Radius; x <= h.At.X + h.Radius; x += 3.2) for (double y = h.At.Y - h.Radius; y <= h.At.Y + h.Radius; y += 3.2) { var p = new V2(x, y); if (Geo.Inside(h.Ring, p)) res.KeepOut.Add((p, 2.6)); }
                }
                else foreach (var q in h.Pieces) res.KeepOut.Add(q);
                if (sp.Kind == "market") res.KeepOut.Add((sp.At, sp.R * 0.6));      // the trodden middle grows nothing
            }
            // one dog and one cat to the village: the nearest place offered for each
            foreach (var kind in new[] { "dog", "cat" })
            {
                Anchor keep = null; foreach (var a in res.Anchors) if (a.Kind == kind && (keep == null || (new V2(a.At.X, a.At.Z) - s.Home).Len < (new V2(keep.At.X, keep.At.Z) - s.Home).Len)) keep = a;
                res.Anchors.RemoveAll(a => a.Kind == kind && a != keep);
            }
            mb.Weights = saved; return res;
        }

        const double FieldCost = 340;
        /// How finely a holding is made, by its distance from the home: 1 close by, falling to a few hundred triangles.
        public static double Detail(double dist) => dist < 30 ? 1 : dist < 60 ? 1 - 0.5 * (dist - 30) / 30 : dist < 110 ? 0.5 - 0.32 * (dist - 60) / 50 : dist < FarFrom ? 0.18 - 0.12 * (dist - 110) / (FarFrom - 110) : 0.02;

        sealed class Ctx
        {
            public MeshBuilder Mb; public HoldingsSite S; public Func<V2, double> G; public Rng R; public double Detail; public HoldingsResult Res; public Holding H; public Lay L;
            /// While set, things stand on this level (a table's), not on the ground.
            public double? Level;
            public V3 On(V2 p, double lift = 0) => new V3(p.X, (Level ?? G(p)) + lift, p.Y);
            public V3 Foot(V2 p, double lift = 0) => new V3(p.X, G(p) + lift, p.Y);
            public double Highest(V2 at, V2 along, double half) { double y = -1e9; for (int k = -2; k <= 2; k++) y = Math.Max(y, G(at + along * (half * k / 2))); return y; }
            public V3 Gw(V2 p) => S.GroundW != null ? S.GroundW(p) : new V3(0, 1, 0.3);
            public void Anchor(string kind, V2 at, V2 facing, int count = 1) => Res.Anchors.Add(new Anchor { Kind = kind, Holding = H.Id, At = On(at), Facing = facing.Norm, Count = count });
        }

//@@BUILDERS@@
        // ------------------------------------------------------------------ small makers
        static double Sm(double x) { x = x < 0 ? 0 : x > 1 ? 1 : x; return x * x * (3 - 2 * x); }
        public static V2 Turn(V2 v, double a) => Rot(v, a);
        static V2 Rot(V2 v, double a) => new V2(v.X * Math.Cos(a) - v.Y * Math.Sin(a), v.X * Math.Sin(a) + v.Y * Math.Cos(a));
        static V3 P3(V2 v) => new V3(v.X, 0, v.Y);

        /// A field stone, coarser the further off it is.
        static void Stone(Ctx c, V3 at, double size, double flat = 0.62, double bury = 0.3)
        {
            if (c.Detail >= 0.75) Props.Rock(c.Mb, at, size, c.R, size > 0.22 ? 8 : 6, size > 0.22 ? 4 : 3, bury, flat); else if (c.Detail >= 0.3) Props.Rock(c.Mb, at, size, c.R, 4, 3, bury, flat); else Props.Rock(c.Mb, at, size, c.R, 4, 2, bury, flat);
        }

        /// A surface laid on the ground from a grid of points: only where `has`, faces up, normals from its own shape.
        static void Skin(Part part, V3[,] g, V3[,] w, bool[,] has, V2[,] uv = null)
        {
            int nu = g.GetLength(0), nv = g.GetLength(1); var idx = new int[nu, nv];
            for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++)
                {
                    idx[i, j] = -1; if (has != null && !has[i, j]) continue;
                    bool Ok(int a, int b) => a >= 0 && b >= 0 && a < nu && b < nv && (has == null || has[a, b]);
                    var du = (Ok(i + 1, j) ? g[i + 1, j] : g[i, j]) - (Ok(i - 1, j) ? g[i - 1, j] : g[i, j]); var dv = (Ok(i, j + 1) ? g[i, j + 1] : g[i, j]) - (Ok(i, j - 1) ? g[i, j - 1] : g[i, j]);
                    var n = V3.Cross(du, dv); if (n.Len < 1e-9) n = Up; n = n.Norm; if (n.Y < 0) n = n * -1;
                    idx[i, j] = part.P.Count; part.P.Add(g[i, j]); part.N.Add(n); part.UV.Add(uv != null ? uv[i, j] : new V2(g[i, j].X, g[i, j].Z)); part.W.Add(w[i, j]);
                }
            for (int i = 0; i + 1 < nu; i++) for (int j = 0; j + 1 < nv; j++)
                {
                    int a = idx[i, j], b = idx[i + 1, j], d = idx[i + 1, j + 1], e = idx[i, j + 1]; if (a < 0 || b < 0 || d < 0 || e < 0) continue;
                    UpTri(part, a, b, d); UpTri(part, a, d, e);
                }
        }
        static void UpTri(Part part, int a, int b, int c)
        {
            var n = V3.Cross(part.P[b] - part.P[a], part.P[c] - part.P[a]); if (n.Len < 1e-12) return;
            part.Tri.Add(a); if (n.Y >= 0) { part.Tri.Add(b); part.Tri.Add(c); } else { part.Tri.Add(c); part.Tri.Add(b); }
        }
        /// A triangle whose face looks along `want`.
        static void TriTo(Part part, int a, int b, int c, V3 want)
        {
            var n = V3.Cross(part.P[b] - part.P[a], part.P[c] - part.P[a]); if (n.Len < 1e-12) return;
            part.Tri.Add(a); if (V3.Dot(n, want) >= 0) { part.Tri.Add(b); part.Tri.Add(c); } else { part.Tri.Add(c); part.Tri.Add(b); }
        }

        /// A patch of ground with its own weights, laid over the ground about a point: lumpy, with a rim that wanders and dives under.
        /// `dish` sinks the middle (a hollow) or, negative, heaps it.
        static void Patch(Ctx c, V2 at, double rad, V3 w, double lift = 0.03, double dish = 0, double oval = 1, double turn = 0, double rough = 0.02, Func<V2, bool> keep = null)
        {
            double step = c.Detail >= 0.75 ? Math.Max(0.11, rad * 0.035) : c.Detail >= 0.6 ? 0.28 : c.Detail >= 0.25 ? 0.45 : 0.8; int n = Math.Max(3, (int)Math.Ceiling(rad * 1.35 / step)); var nz = new ValueNoise(c.R.NextU());
            var g = new V3[2 * n + 1, 2 * n + 1]; var ww = new V3[2 * n + 1, 2 * n + 1]; var has = new bool[2 * n + 1, 2 * n + 1]; var ax = Rot(new V2(1, 0), turn);
            for (int i = -n; i <= n; i++) for (int j = -n; j <= n; j++)
                {
                    var q = new V2(i * step, j * step); var p = at + ax * (q.X * oval) + ax.Perp * q.Y; double ang = Math.Atan2(q.Y, q.X);
                    double edge = rad * (0.64 + 0.42 * nz.At(Math.Cos(ang) * 1.3 + 5, Math.Sin(ang) * 1.3 + 5) + 0.12 * nz.At(Math.Cos(ang) * 4 + 9, Math.Sin(ang) * 4)), t = q.Len / Math.Max(0.05, edge);
                    if ((keep != null && !keep(p)) || !OffWalls(c, p)) t = 9;
                    has[i + n, j + n] = t < 1.45 || (t == 9 && OffWalls(c, p, 0.05));
                    double h = t < 0.82 ? lift + rough * (nz.At(p.X * 3.1, p.Y * 3.1) - 0.5) * 2 - dish * (1 - Sm(t / 0.8)) : lift - (lift + 0.09) * Sm((t - 0.82) / 0.3);
                    g[i + n, j + n] = c.On(p, h); ww[i + n, j + n] = Mix(w, c.Gw(p), Sm((t - 0.3) / 0.62 + 1.0 * (nz.At(p.X * 0.9 + 3, p.Y * 0.9) - 0.5) + 0.55 * (nz.At(p.X * 2.9, p.Y * 2.9 + 7) - 0.5)));
                }
            Skin(c.Mb.Of(Mat.Ground), g, ww, has);
        }

        static V3 Mix(V3 a, V3 b, double t) => a + (b - a) * t;
        /// Not in or against a mapped house.
        static bool OffWalls(Ctx c, V2 p, double by = 0.5)
        {
            foreach (var b in c.S.Plan.Near(p, 30)) { if (Geo.Inside(b.Ring, p)) return false; var q = b.Ring; for (int i = 0; i < q.Count; i++) if (Geo.SegDist(p, q[i], q[(i + 1) % q.Count], out _) < by) return false; }
            return true;
        }

        /// A round rod through points, a radius at each. Its grain runs along it (u is metres along, v round), so a pole
        /// is never striped across; the ends show end grain (weight z).
        static void Rod(Ctx c, string mat, IList<V3> pts, IList<double> rads, int seg, bool caps = true)
        {
            var part = c.Mb.Of(mat); int n = pts.Count, i0 = part.P.Count; double along = c.R.Range(0, 5), vo = c.R.Range(0, 5); V3 u = Up, v = Up; var w = new V3(0, 0.15, 0);
            var tans = new V3[n];
            for (int i = 0; i < n; i++)
            {
                var t = (pts[Math.Min(n - 1, i + 1)] - pts[Math.Max(0, i - 1)]).Norm; tans[i] = t;
                if (i == 0) { var any = Math.Abs(t.Y) < 0.9 ? Up : new V3(1, 0, 0); u = V3.Cross(t, any).Norm; } else { u = u - t * V3.Dot(u, t); u = u.Len < 1e-6 ? V3.Cross(t, new V3(0.3, 0.2, 0.9)).Norm : u.Norm; along += (pts[i] - pts[i - 1]).Len; }
                v = V3.Cross(u, t).Norm;
                for (int q = 0; q <= seg; q++) { double a = 2 * Math.PI * q / seg; var nr = u * Math.Cos(a) + v * Math.Sin(a); part.P.Add(pts[i] + nr * rads[i]); part.N.Add(nr); part.UV.Add(new V2(along, vo + a * Math.Max(rads[0], 0.01))); part.W.Add(w); }
            }
            for (int i = 0; i + 1 < n; i++) for (int q = 0; q < seg; q++) { int a = i0 + i * (seg + 1) + q, b = a + 1, d = a + seg + 1, e = d + 1; var want = part.N[a] + part.N[b]; TriTo(part, a, b, e, want); TriTo(part, a, e, d, want); }
            if (!caps) return;
            foreach (int end in new[] { 0, n - 1 })
            {
                var outw = tans[end] * (end == 0 ? -1 : 1); int cI = part.P.Count; part.P.Add(pts[end] + outw * (rads[end] * 0.15)); part.N.Add(outw); part.UV.Add(new V2(along, vo)); part.W.Add(new V3(0, 0.1, 1));
                for (int q = 0; q <= seg; q++) { part.P.Add(part.P[i0 + end * (seg + 1) + q]); part.N.Add(outw); part.UV.Add(new V2(along + 0.02, vo + q * 0.01)); part.W.Add(new V3(0, 0.1, 1)); }
                for (int q = 0; q < seg; q++) TriTo(part, cI, cI + 1 + q, cI + 2 + q, outw);
            }
        }
        static int Round(Ctx c, double rad) => c.Detail >= 0.75 ? (rad >= 0.022 ? 11 : 6) : c.Detail >= 0.3 ? (rad >= 0.03 ? 7 : 5) : 4;

        /// A crooked pole from foot to top: never straight, thinner at the top.
        static void Pole(Ctx c, string mat, V3 foot, V3 top, double r0, double r1, double crook = 0.03)
        {
            var d = top - foot; var any = Math.Abs(d.Norm.Y) < 0.9 ? Up : new V3(1, 0, 0); var u = V3.Cross(d, any).Norm; var v = V3.Cross(u, d).Norm; double L = d.Len;
            var pts = new List<V3> { foot }; var rads = new List<double> { r0 }; int n = c.Detail >= 0.5 && L > 0.9 ? 3 : L > 0.5 ? 2 : 1;
            for (int k = 1; k < n; k++) { double t = (double)k / n; pts.Add(foot + d * t + u * c.R.Range(-crook, crook) * L * 0.6 + v * c.R.Range(-crook, crook) * L * 0.6); rads.Add(r0 + (r1 - r0) * t + c.R.Range(-0.1, 0.1) * r0); }
            pts.Add(top); rads.Add(r1); Rod(c, mat, pts, rads, Round(c, r0), c.Detail >= 0.3);
        }

        /// A rounded lump (a loaf, a fleece, a sack, an onion, a fish): a ball pulled about, facing outward.
        static void Blob(Ctx c, string mat, V3 at, V3 ax, V3 ay, V3 az, double rx, double ry, double rz, int nu, int nv, double lump, V3 w, bool plainUv = false, double squash = 0, double curl = 0)
        {
            var part = c.Mb.Of(mat); var nz = new ValueNoise(c.R.NextU()); int i0 = part.P.Count; double k = c.R.Range(1.2, 2.4);
            for (int j = 0; j <= nv; j++) for (int i = 0; i < nu; i++)
                {
                    double th = 2 * Math.PI * i / nu, ph = Math.PI * j / nv - Math.PI / 2; var v = new V3(Math.Cos(th) * Math.Cos(ph), Math.Sin(ph), Math.Sin(th) * Math.Cos(ph));
                    double rr = 1 + lump * (nz.At3(v.X * k + 7, v.Y * k + 7, v.Z * k + 7) - 0.5) * 2; if (curl > 0) rr += curl * (nz.At3(v.X * 6 + 3, v.Y * 6 + 3, v.Z * 6 + 3) - 0.5) * 2 + curl * 0.6 * (nz.At3(v.X * 13 + 30, v.Y * 13 + 3, v.Z * 13 + 3) - 0.5) * 2; double y = v.Y * rr; if (squash > 0 && y < 0) y *= 1 - squash;
                    var p = at + ax * (v.X * rr * rx) + ay * (y * ry) + az * (v.Z * rr * rz);
                    part.P.Add(p); part.N.Add((ax * (v.X / rx) + ay * (v.Y / ry) + az * (v.Z / rz)).Norm); part.UV.Add(plainUv ? new V2(0.37, 0.61) : new V2(th * rx, y * ry)); part.W.Add(w);
                }
            if (curl > 0)      // locks and hollows are lit by their own shape
                for (int j = 1; j < nv; j++) for (int i = 0; i < nu; i++) { int q = i0 + j * nu + i; var n = V3.Cross(part.P[q + nu] - part.P[q - nu], part.P[i0 + j * nu + (i + 1) % nu] - part.P[i0 + j * nu + (i + nu - 1) % nu]); if (n.Len < 1e-9) continue; n = n.Norm; if (V3.Dot(n, part.N[q]) < 0) n = n * -1; part.N[q] = n; }
            for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++)
                {
                    int a = i0 + j * nu + i, b = i0 + j * nu + (i + 1) % nu, d = b + nu, e = a + nu; var want = part.N[a] + part.N[d];
                    if (j > 0) TriTo(part, a, b, d, want); if (j < nv - 1) TriTo(part, a, d, e, want);
                }
        }

        /// What was just turned on the wheel or coiled is put a little out of true, as a hand leaves it.
        static void Untrue(MeshBuilder mb, Dictionary<string, int> from, V3 at, Rng r, double oval, double lean)
        {
            double a = r.Range(0, Math.PI), ca = Math.Cos(a), sa = Math.Sin(a), k = 1 + r.Range(0.3, 1) * oval, lx = r.Range(-lean, lean), lz = r.Range(-lean, lean);
            foreach (var kv in mb.Parts)
            {
                from.TryGetValue(kv.Key, out int i0); var P = kv.Value.P;
                for (int i = i0; i < P.Count; i++)
                {
                    var d = P[i] - at; double x = d.X * ca + d.Z * sa, z = -d.X * sa + d.Z * ca; x *= k; z /= k;
                    P[i] = at + new V3(x * ca - z * sa + lx * d.Y, d.Y, x * sa + z * ca + lz * d.Y);
                }
            }
        }

        /// A light pot, bowl or basket turned from a profile (radius, height), a little out of true.
        static void Turned(Ctx c, string mat, V3 at, double k, (double x, double y)[] raw, double oval = 0.05, double lean = 0.03)
        {
            var prof = new List<V2>(); foreach (var (x, y) in raw) prof.Add(new V2(x * k, y * k));
            var mark = House.Mark(c.Mb); var saved = c.Mb.Weights; c.Mb.Weights = p => new V3(0, Sm(1 - (p.Y - at.Y) / (0.25 * k)), 0);
            c.Mb.Lathe(mat, at, prof, c.Detail >= 0.75 ? 14 : c.Detail >= 0.3 ? 10 : 7, c.R.Range(0, 6.28)); c.Mb.Weights = saved; Untrue(c.Mb, mark, at, c.R, oval, lean);
        }
        static readonly (double, double)[] BasketTall = { (0, 0.0), (0.15, 0.0), (0.165, 0.03), (0.18, 0.06), (0.176, 0.09), (0.196, 0.13), (0.19, 0.17), (0.21, 0.22), (0.205, 0.27), (0.222, 0.33), (0.232, 0.36), (0.222, 0.375), (0.205, 0.355), (0.19, 0.2), (0.15, 0.04), (0, 0.035) };
        static readonly (double, double)[] BasketFlat = { (0, 0.0), (0.2, 0.0), (0.225, 0.03), (0.25, 0.07), (0.245, 0.1), (0.275, 0.15), (0.29, 0.19), (0.28, 0.2), (0.262, 0.185), (0.22, 0.06), (0.19, 0.03), (0, 0.028) };
        static readonly (double, double)[] PotRound = { (0, 0.0), (0.07, 0.0), (0.1, 0.02), (0.17, 0.1), (0.19, 0.19), (0.17, 0.28), (0.11, 0.33), (0.1, 0.36), (0.125, 0.385), (0.115, 0.39), (0.085, 0.36), (0.09, 0.33), (0.15, 0.27), (0.165, 0.19), (0.15, 0.1), (0.06, 0.03), (0, 0.025) };
        static readonly (double, double)[] PotJug = { (0, 0.0), (0.06, 0.0), (0.085, 0.02), (0.12, 0.1), (0.125, 0.18), (0.09, 0.27), (0.055, 0.31), (0.05, 0.36), (0.07, 0.39), (0.06, 0.392), (0.04, 0.36), (0.04, 0.31), (0.075, 0.26), (0.105, 0.18), (0.1, 0.1), (0.05, 0.03), (0, 0.025) };
        static readonly (double, double)[] PotBowl = { (0, 0.0), (0.06, 0.0), (0.08, 0.014), (0.16, 0.06), (0.195, 0.1), (0.2, 0.11), (0.188, 0.107), (0.15, 0.07), (0.07, 0.03), (0, 0.024) };
        static readonly (double, double)[] PotCrock = { (0, 0.0), (0.12, 0.0), (0.15, 0.02), (0.18, 0.12), (0.185, 0.24), (0.17, 0.3), (0.185, 0.32), (0.175, 0.33), (0.155, 0.3), (0.165, 0.24), (0.16, 0.12), (0.12, 0.035), (0, 0.03) };

        /// Loose stalks about a point: hay, bedding, trodden straw. Each is one blade lying as it fell.
        static void Straws(Ctx c, V3 at, double rad, int n, double len, double up = 0.15, double tone = 0.7)
        {
            var part = c.Mb.Of(Thatching.Straw);
            for (int q = 0; q < n; q++)
            {
                double a = c.R.Range(0, 6.28), d = rad * Math.Sqrt(c.R.Next()), b = c.R.Range(0, 6.28); var p = new V2(at.X + Math.Cos(a) * d, at.Z + Math.Sin(a) * d);
                var dir = new V3(Math.Cos(b), c.R.Range(-0.05, up), Math.Sin(b)).Norm; var side = V3.Cross(dir, Up).Norm;
                Stalk(part, new V3(p.X, c.G(p) + (at.Y - c.G(new V2(at.X, at.Z))) + c.R.Range(0.005, 0.03), p.Y), dir, side, len * c.R.Range(0.5, 1.2), c.R.Range(0.008, 0.018), new V3(Math.Min(1, tone + c.R.Range(-0.3, 0.3)), c.R.Range(0.4, 1), 0.1));
            }
        }

        /// A heap of hay or cut straw: a lumpy mound with stalks standing off it all over.
        static void Heap(Ctx c, V3 at, double rad, double h, V3 ax, double longer = 1, double tone = 0.7)
        {
            var az = V3.Cross(ax, Up).Norm; int nu = c.Detail >= 0.6 ? 9 : 6, nv = c.Detail >= 0.6 ? 5 : 4;
            Blob(c, Thatching.Straw, at + Up * (h * 0.2), ax, Up, az, rad * longer, h * 0.8, rad, nu, nv, 0.22, new V3(tone * 0.75, 0.35, 0.15), false, 0.6);
            var part = c.Mb.Of(Thatching.Straw); int n = (int)((90 + c.R.Int(60)) * Math.Min(1, c.Detail * 1.3) * rad * longer / 0.5);
            for (int q = 0; q < n; q++)
            {
                double th = c.R.Range(0, 6.28), ph = c.R.Range(0.0, 1.45); var v = new V3(Math.Cos(th) * Math.Cos(ph), Math.Sin(ph), Math.Sin(th) * Math.Cos(ph));
                var p = at + Up * (h * 0.2) + ax * (v.X * rad * longer) + Up * (v.Y * h * 0.8) + az * (v.Z * rad);
                var dir = (v * c.R.Range(0.1, 0.8) + new V3(c.R.Range(-1, 1), c.R.Range(-0.9, 0.2), c.R.Range(-1, 1))).Norm;
                Stalk(part, p - dir * 0.05, dir, V3.Cross(dir, v).Norm, c.R.Range(0.14, 0.42), c.R.Range(0.008, 0.016), new V3(Math.Min(1, tone + c.R.Range(-0.3, 0.3)), c.R.Range(0.5, 1), 0.05));
            }
        }

        /// A coil of rope, lying or hung: a few turns that do not sit true on each other.
        static void Coil(Ctx c, V3 at, V3 axis, double rad, int turns, double thick = 0.011)
        {
            var any = Math.Abs(axis.Y) < 0.9 ? Up : new V3(1, 0, 0); var u = V3.Cross(axis, any).Norm; var v = V3.Cross(u, axis).Norm; int per = c.Detail >= 0.6 ? 12 : 8;
            var pts = new List<V3>(); var rads = new List<double>(); double a0 = c.R.Range(0, 6.28), wob = c.R.Range(0.03, 0.09);
            for (int i = 0; i <= turns * per; i++)
            {
                double a = a0 + i * 2 * Math.PI / per, t = (double)i / (turns * per), rr = rad * (1 + wob * Math.Sin(a * 0.37 + t * 5) + 0.08 * Math.Sin(t * 17));
                pts.Add(at + u * (Math.Cos(a) * rr) + v * (Math.Sin(a) * rr) + axis * (t * turns * thick * 1.7 + 0.006 * Math.Sin(a * 1.3))); rads.Add(thick);
            }
            Rod(c, Mat.Basket, pts, rads, 4, false);
        }

        /// A sagging line between two points (a rope, a tie).
        static void Rope(Ctx c, V3 a, V3 b, double sag, double thick = 0.007, string mat = Mat.Basket)
        {
            var pts = new List<V3>(); var rads = new List<double>(); int n = c.Detail >= 0.5 ? 6 : 3;
            for (int i = 0; i <= n; i++) { double t = (double)i / n; pts.Add(a + (b - a) * t - Up * (sag * 4 * t * (1 - t))); rads.Add(thick); }
            Rod(c, mat, pts, rads, 4, false);
        }

        /// A plank that was split, not sawn: a little wind in it, ends not square.
        static void Plank(Ctx c, V3 a, V3 b, V3 side, double halfW, double halfT)
        {
            var saved = c.Mb.Weights; c.Mb.Weights = p => new V3(0, 0.25, 0);
            if (c.Detail >= 0.3)
            {   // a beam's ends are made to be buried in a wall; here they show, so they are turned to face out
                var part = c.Mb.Of(Mat.Timber); int t0 = part.Tri.Count; House.Beam(c.Mb, Mat.Timber, a, b, side, halfW, halfT, c.R, 0.007);
                for (int t = t0; t + 2 < part.Tri.Count; t += 3)
                {
                    int i = part.Tri[t], j = part.Tri[t + 1], k = part.Tri[t + 2]; var fn = V3.Cross(part.P[j] - part.P[i], part.P[k] - part.P[i]);
                    if (V3.Dot(fn, part.N[i] + part.N[j] + part.N[k]) < 0) { part.Tri[t + 1] = k; part.Tri[t + 2] = j; }
                }
            }
            else { var ax = (b - a).Norm; var v = V3.Cross(ax, side).Norm; c.Mb.Box(Mat.Timber, (a + b) * 0.5, V3.Cross(v, ax).Norm, v, ax, halfW, halfT, (b - a).Len / 2); }
            c.Mb.Weights = saved;
        }

        /// A board lying with its broad face toward `normal`.
        static void Flat(Ctx c, V3 a, V3 b, V3 normal, double halfW, double halfT) { var w = V3.Cross(normal, (b - a).Norm); Plank(c, a, b, w.Len < 1e-6 ? new V3(1, 0, 0) : w.Norm, halfW, halfT); }

        /// A solid wheel of boards: not quite round, worn flat where it has stood, its grain running one way across the face.
        static void Wheel(Ctx c, V3 hub, V3 axis, double rad, double thick)
        {
            var r = c.R; var part = c.Mb.Of(Mat.Timber); axis = axis.Norm; var e1 = V3.Cross(axis, Up).Norm; var e2 = V3.Cross(e1, axis).Norm; int n = c.Detail >= 0.5 ? 22 : 12; double ph = r.Range(0, 6.28), uo = r.Range(0, 4), vo = r.Range(0, 4);
            var ring = new V3[n]; for (int k = 0; k < n; k++) { double a = 2 * Math.PI * k / n, rr = rad * (1 + 0.018 * Math.Sin(3 * a + ph) + 0.012 * Math.Sin(7 * a - ph)); var d = e1 * (Math.Cos(a) * rr) + e2 * (Math.Sin(a) * rr); if (d.Y < -rad * 0.985) d = d * (rad * 0.985 / -d.Y); ring[k] = d; }
            foreach (int sg in new[] { -1, 1 })
            {
                var nr = axis * sg; var o = hub + nr * (thick / 2); int i0 = part.P.Count;
                part.P.Add(o + nr * 0.004); part.N.Add(nr); part.UV.Add(new V2(uo, vo + sg)); part.W.Add(new V3(0, 0.2, 0));
                for (int k = 0; k < n; k++) { part.P.Add(o + ring[k]); part.N.Add(nr); part.UV.Add(new V2(uo + V3.Dot(ring[k], e2), vo + sg + V3.Dot(ring[k], e1) * 0.6)); part.W.Add(new V3(0, 0.2 + 0.5 * Sm(-ring[k].Y / rad), 0)); }
                for (int k = 0; k < n; k++) TriTo(part, i0, i0 + 1 + k, i0 + 1 + (k + 1) % n, nr);
            }
            int j0 = part.P.Count; double arc = 0;
            for (int k = 0; k <= n; k++)
            {
                var d = ring[k % n]; if (k > 0) arc += (d - ring[k - 1]).Len; var nr = d.Norm;
                foreach (int sg in new[] { -1, 1 }) { part.P.Add(hub + axis * (sg * thick / 2) + d); part.N.Add(nr); part.UV.Add(new V2(uo + arc, vo + 0.5 + sg * thick / 2)); part.W.Add(new V3(0, 0.5, 0.6)); }
            }
            for (int k = 0; k < n; k++) { int a = j0 + 2 * k; var want = part.N[a] + part.N[a + 2]; TriTo(part, a, a + 1, a + 3, want); TriTo(part, a, a + 3, a + 2, want); }
        }

        // ------------------------------------------------------------------ bounds: stone, wattle, bank, hurdle
        /// A low wall of field stones, one stone thick: big ones at the foot, smaller above, the top line rising and
        /// falling, slumped in places with the fallen stones lying where they rolled.
        static void StoneWall(Ctx c, IList<V2> line, double height, double thick = 1, bool mossy = true)
        {
            double len = Geo.Length(line); if (len < 0.6) return; var nz = new ValueNoise(c.R.NextU()); double lod = c.Detail >= 0.75 ? 1 : 1.35;
            if (c.Detail < 0.25)
            {   // from far off: one lumpy ridge of stone
                var part = c.Mb.Of(Mat.Ground); int n = Math.Max(1, (int)(len / (c.Detail < 0.05 ? 2.2 : 0.8))); int i0 = part.P.Count;
                for (int i = 0; i <= n; i++)
                {
                    var p = Geo.At(line, len * i / n, out var d); double h = height * (0.6 + 0.5 * nz.At(i * 0.9, 3));
                    foreach (var (o, y) in new[] { (-0.32, -0.05), (-0.12, h), (0.14, h * 0.92), (0.32, -0.05) }) { var q = p + d.Perp * o; part.P.Add(c.On(q, y)); part.N.Add((P3(d.Perp) * o * 3 + Up).Norm); part.UV.Add(q); part.W.Add(new V3(0, 0, 0.2)); }
                }
                for (int i = 0; i < n; i++) for (int k = 0; k < 3; k++) { int a = i0 + i * 4 + k, b = a + 1, e = a + 4, f = e + 1; var want = part.N[a] + part.N[b]; TriTo(part, a, b, f, want); TriTo(part, a, f, e, want); }
                return;
            }
            double Top(double s) { double hh = height * (0.62 + 0.6 * nz.At(s * 0.21, 1.7)) * Sm((Math.Min(s, len - s) + 0.25) / 0.9); return nz.At(s * 0.13, 9.3) > 0.74 ? hh * 0.45 : hh; }      // it steps down at its ends and has slumped in places
            double half = 0.19 * thick;
            {   // the hearting: small stuff packed between the two faces, so no daylight shows through
                var part = c.Mb.Of(Mat.Ground); int n = Math.Max(2, (int)(len / 0.5)); int i0 = part.P.Count;
                for (int i = 0; i <= n; i++)
                {
                    double s = len * i / n; var p = Geo.At(line, s, out var d); double h = Math.Max(0.05, Top(s) - 0.1);
                    foreach (var (o, y) in new[] { (-half * 0.6, -0.05), (-half * 0.3, h), (half * 0.3, h), (half * 0.6, -0.05) }) { var q = p + d.Perp * o; part.P.Add(c.On(q, y)); part.N.Add((P3(d.Perp) * Math.Sign(o) * 2 + Up * (y > 0 ? 1 : 0.2)).Norm); part.UV.Add(q); part.W.Add(new V3(0, 0, 0.05)); }
                }
                for (int i = 0; i < n; i++) for (int k = 0; k < 3; k++) { int a = i0 + i * 4 + k, b = a + 1, e = a + 4, f = e + 1; var want = part.N[a] + part.N[b]; TriTo(part, a, b, f, want); TriTo(part, a, f, e, want); }
            }
            foreach (int face in new[] { -1, 1 }) LayStones(c, line, len, Top, half, face, height, lod);
            // the cope: rough slabs laid across, some gone; and what has fallen lies at the foot
            for (double s = c.R.Range(0.05, 0.3); s < len - 0.1; )
            {
                double w = c.R.Range(0.16, 0.36) * lod, h = Top(s); var p = Geo.At(line, s, out var d);
                if (h > height * 0.5 && c.R.Chance(0.86))
                {
                    double t = c.R.Range(0.045, 0.085); var a = P3(Rot(d, c.R.Range(-0.22, 0.22))); var u = (Up + a * c.R.Range(-0.14, 0.14) + P3(d.Perp) * c.R.Range(-0.1, 0.1)).Norm;
                    var o = V3.Cross(a, u).Norm; Hewn(c, c.On(p + d.Perp * c.R.Range(-0.04, 0.04), h + t * 0.75), V3.Cross(u, o).Norm, o, u, w / 2, half + c.R.Range(-0.01, 0.07), t, s);
                }
                if (c.R.Chance(h < height * 0.5 ? 0.9 : 0.12)) { var q = p + d.Perp * ((c.R.Chance(0.5) ? 1 : -1) * c.R.Range(half + 0.12, half + 0.75)); Stone(c, c.On(q, 0.02), c.R.Range(0.06, 0.16), 0.6, 0.38); }
                s += w * c.R.Range(0.95, 1.12);
            }
        }

        /// One face of a dry wall, laid as a man lays it: always at the lowest place in the top of what is there, a stone
        /// that fits the gap, long side level, so it bridges the joint below. Large at the foot, thin above.
        static void LayStones(Ctx c, IList<V2> line, double len, Func<double, double> top, double half, int face, double height, double lod)
        {
            const double Q = 0.04; int n = Math.Max(3, (int)(len / Q)); var sky = new double[n]; var r = c.R; for (int i = 0; i < n; i++) sky[i] = -0.06; var done = new bool[n];
            for (int guard = 0; guard < 6000; guard++)
            {
                int lo = -1; for (int i = 0; i < n; i++) if (!done[i] && (lo < 0 || sky[i] < sky[lo] - 1e-6)) lo = i; if (lo < 0) break;
                double y0 = sky[lo]; int a = lo, b = lo; while (a > 0 && !done[a - 1] && sky[a - 1] < y0 + 0.025) a--; while (b + 1 < n && !done[b + 1] && sky[b + 1] < y0 + 0.025) b++;
                double up = Math.Max(0, y0) / Math.Max(0.3, height), room = (b - a + 1) * Q, big = 1 - 0.55 * up;
                double w = r.Range(0.16, 0.46) * big * lod, h = Math.Min(w * 0.85, r.Range(0.075, 0.2) * (1 - 0.5 * up) * lod); if (r.Chance(0.12)) h *= 1.35;
                if (w > room - 0.09) w = room; int m = Math.Max(1, (int)Math.Round(w / Q)); int s0 = r.Chance(0.5) ? a : Math.Max(a, b - m + 1); int s1 = Math.Min(b, s0 + m - 1); w = (s1 - s0 + 1) * Q;
                double mid = (s0 + s1 + 1) * 0.5 * Q, t = top(mid); if (y0 > t - 0.05) { for (int i = s0; i <= s1; i++) done[i] = true; continue; }
                h = Math.Min(h, Math.Max(0.05, t - y0 + 0.03)); double ybase = y0; for (int i = s0; i <= s1; i++) { ybase = Math.Max(ybase, sky[i]); }
                var p = Geo.At(line, Math.Min(mid, len), out var d); var o2 = d.Perp * face; double batter = 0.07 * Math.Max(0, ybase) / Math.Max(0.3, height), proud = r.Range(-0.022, 0.026);
                var along = (P3(d) + Up * r.Range(-0.06, 0.06)).Norm; var outw = (P3(o2) + P3(d) * r.Range(-0.1, 0.1) + Up * r.Range(-0.05, 0.12)).Norm; var upv = V3.Cross(outw, along).Norm; if (upv.Y < 0) upv = upv * -1;
                Hewn(c, c.On(p + o2 * (half - batter + proud), ybase + h * 0.5), along, outw, upv, w * 0.5 + 0.004, 0.13, h * 0.5 + 0.005, mid, true);
                for (int i = s0; i <= s1; i++) { sky[i] = ybase + h * (1 + 0.0); }
            }
        }

        /// A roughly broken stone: a block with its corners knocked off and no face quite flat. `a`, `o`, `u` are its long,
        /// outward and upward ways, with half sizes; a facing stone leaves off the back nobody sees.
        static void Hewn(Ctx c, V3 at, V3 a, V3 o, V3 u, double ha, double ho, double hu, double run, bool facing = false)
        {
            var r = c.R; var part = c.Mb.Of(Mat.Ground); double tone = r.Range(0, 0.28), off = r.Range(0, 40); bool fine = c.Detail >= 0.75;
            var ts = fine ? new[] { -1, -0.8, 0.0, 0.8, 1 } : new[] { -1, 0.0, 1 }; int n = ts.Length; var g = new V3[n, n]; var mids = r.Range(-0.35, 0.35); var midv = r.Range(-0.3, 0.3);
            double tx = r.Range(-0.16, 0.16), ty = r.Range(-0.16, 0.16), cut = r.Range(0.05, 0.3); int corner = r.Int(4); double skew = r.Range(-0.1, 0.1);
            double Jit(double k) => r.Range(-k, k);
            foreach (int side in facing ? new[] { 1 } : new[] { 1, -1 })
            {
                for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
                    {
                        bool rim = i == 0 || j == 0 || i == n - 1 || j == n - 1; double x = ts[i], y = ts[j]; if (fine && i == 2) x = mids; if (fine && j == 2) y = midv;
                        double kx = i < n / 2 ? -1 : 1, ky = j < n / 2 ? -1 : 1; bool at4 = i != n / 2 && j != n / 2 && (corner == (kx < 0 ? 0 : 1) + (ky < 0 ? 0 : 2));
                        double trim = i != n / 2 && j != n / 2 ? (at4 ? cut : 0.09) : 0; x *= 1 - trim; y *= 1 - trim * 0.8;
                        double z = rim ? (facing ? -1.0 : 0) : (fine ? 0.62 + 0.28 * tx * x * 3 + 0.28 * ty * y * 3 + Jit(0.09) + (i == 2 && j == 2 ? 0.14 : 0) : 0.8);
                        g[i, j] = at + a * (x * ha + skew * y * hu + Jit(0.02) * ha) + u * (y * hu + Jit(0.05) * hu) + o * (side * z * (facing && rim ? ho : ho) * (facing && !rim ? 0.45 : 1));
                    }
                int i0 = part.P.Count; double by = c.G(new V2(at.X, at.Z));
                for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
                    {
                        var du = g[Math.Min(n - 1, i + 1), j] - g[Math.Max(0, i - 1), j]; var dv = g[i, Math.Min(n - 1, j + 1)] - g[i, Math.Max(0, j - 1)]; var nn = V3.Cross(du, dv); nn = nn.Len < 1e-9 ? o * side : nn.Norm; if (V3.Dot(nn, o) * side < 0) nn = nn * -1;
                        var p = g[i, j]; double low = Math.Max(0, 1 - (p.Y - by) / 0.22);
                        part.P.Add(p); part.N.Add(nn); part.UV.Add(new V2(off + V3.Dot(p - at, a), off * 0.7 + V3.Dot(p - at, u) + V3.Dot(p - at, o))); part.W.Add(new V3(0, 0, Math.Min(0.8, tone + 0.5 * low * low + (nn.Y > 0.6 ? 0.12 : 0))));
                    }
                for (int i = 0; i + 1 < n; i++) for (int j = 0; j + 1 < n; j++)
                    {
                        int A = i0 + i * n + j, B = A + n, C = B + 1, D = A + 1; var want = part.N[A] + part.N[B] + part.N[C] + part.N[D]; TriTo(part, A, B, C, want); TriTo(part, A, C, D, want);
                    }
            }
        }

        /// Wattle: stakes driven in a wandering line and rods woven between them; rods end where they end, the top is ragged,
        /// the whole leans here and there.
        static void Wattle(Ctx c, IList<V2> line, double height, double baseY = 0)
        {
            double len = Geo.Length(line); if (len < 0.5) return; var stakes = new List<(V3 foot, V3 top, double h)>(); var nz = new ValueNoise(c.R.NextU());
            double lean0 = c.R.Range(-0.12, 0.12);
            for (double s = 0; s <= len + 1e-6; s += c.R.Range(0.42, 0.62) * (c.Detail >= 0.3 ? 1 : 1.6))
            {
                var p = Geo.At(line, Math.Min(s, len), out var d) + new V2(c.R.Range(-0.04, 0.04), c.R.Range(-0.04, 0.04)); double h = height * (0.82 + 0.3 * nz.At(s * 0.5, 2.2)) + c.R.Range(-0.04, 0.1);
                var foot = c.On(p, baseY - (baseY > 0 ? 0 : 0.12)); var lean = P3(d.Perp) * ((lean0 + (nz.At(s * 0.2, 7.1) - 0.5) * 0.3) * h) + P3(d) * c.R.Range(-0.05, 0.05);
                var top = c.On(p, baseY + h + c.R.Range(0.03, 0.14)) + lean; stakes.Add((foot, top, h));
                Pole(c, Mat.Bark, foot, top, c.R.Range(0.017, 0.026), c.R.Range(0.011, 0.016), 0.015);
            }
            if (stakes.Count < 2) return;
            double gap = c.Detail >= 0.6 ? 0.046 : c.Detail >= 0.25 ? 0.085 : 0.17, thick = c.Detail >= 0.6 ? 0.013 : c.Detail >= 0.25 ? 0.02 : 0.03; int row = 0;
            for (double y = 0.07; y < height * 1.05; y += gap * c.R.Range(0.8, 1.25), row++)
            {
                // a rod runs for a few stakes and ends; another takes up further on, so the weave has holes low and high
                int i = 0;
                while (i < stakes.Count - 1)
                {
                    int run = 3 + c.R.Int(6); bool skip = c.R.Chance(y > height * 0.75 ? 0.4 : 0.1); int j = Math.Min(stakes.Count - 1, i + run);
                    if (!skip)
                    {
                        var pts = new List<V3>(); var rads = new List<double>(); double sagr = c.R.Range(-0.02, 0.02);
                        for (int k = i; k <= j; k++)
                        {
                            var st = stakes[k]; if (y > st.h + 0.02) break; double t = (y + 0.12) / (st.h + 0.26); var on = st.foot + (st.top - st.foot) * t;
                            var prev = stakes[Math.Max(0, k - 1)].foot; var next = stakes[Math.Min(stakes.Count - 1, k + 1)].foot; var across = V3.Cross((next - prev).Norm, Up).Norm;
                            double side = ((k + row) % 2 == 0 ? 1 : -1) * (0.02 + thick);
                            pts.Add(on + across * side + Up * (sagr * (k - i) + c.R.Range(-0.012, 0.012))); rads.Add(thick * c.R.Range(0.8, 1.2) * (1 - 0.4 * (k - i) / (double)Math.Max(1, j - i)));
                        }
                        if (pts.Count >= 2) { var e = pts[pts.Count - 1] + (pts[pts.Count - 1] - pts[pts.Count - 2]).Norm * c.R.Range(0.04, 0.16); pts.Add(e); rads.Add(thick * 0.5); Rod(c, Mat.Bark, pts, rads, 3, false); }
                    }
                    i = j;
                }
            }
        }

        /// An earth bank: a low grassed ridge that swells and sinks, with rank grass and a stone or two on it.
        static void Bank(Ctx c, IList<V2> line)
        {
            double len = Geo.Length(line); if (len < 1.5) return; var nz = new ValueNoise(c.R.NextU()); double step = c.Detail >= 0.5 ? 0.55 : c.Detail >= 0.2 ? 1.0 : 2.0; int n = Math.Max(2, (int)(len / step));
            double[] xs = { -0.75, -0.42, -0.14, 0.12, 0.4, 0.75 }, hs = { -0.06, 0.14, 0.36, 0.38, 0.16, -0.06 };
            var g = new V3[n + 1, 6]; var w = new V3[n + 1, 6];
            for (int i = 0; i <= n; i++)
            {
                double s = len * i / n; var p = Geo.At(line, s, out var d); double swell = (0.45 + 0.9 * nz.At(s * 0.17, 4.4)) * Sm(Math.Min(s, len - s) / 1.6), wander = (nz.At(s * 0.3, 8.8) - 0.5) * 0.5;
                for (int k = 0; k < 6; k++)
                {
                    var q = p + d.Perp * (xs[k] * (0.85 + 0.4 * nz.At(s * 0.4 + k, 1.1)) + wander); double h = hs[k] > 0 ? hs[k] * swell + 0.03 * (nz.At(q.X * 2.3, q.Y * 2.3) - 0.5) : hs[k];
                    g[i, k] = c.On(q, h); w[i, k] = k == 0 || k == 5 ? c.Gw(q) : new V3(0.12, 0.88, 0.55 + 0.4 * nz.At(q.X * 0.6, q.Y * 0.6));
                }
            }
            Skin(c.Mb.Of(Mat.Ground), g, w, null);
            for (double s = c.R.Range(0, 1); s < len; s += c.R.Range(0.5, 1.1) / Math.Max(0.25, c.Detail))
            {
                if (nz.At(s * 0.35, 12.5) < 0.42) continue; var p = Geo.At(line, s, out var d) + d.Perp * c.R.Range(-0.35, 0.35);
                if (c.R.Chance(0.15)) Stone(c, c.On(p, 0.25), c.R.Range(0.1, 0.2), 0.6, 0.4); else Plants.Tuft(c.Mb, c.On(p, 0.2), c.R.Range(0.25, 0.5), c.R, 0.3 * Math.Max(0.3, c.Detail), c.G);
            }
        }

        /// A hurdle: two pointed uprights, split rails between, a brace or two; nothing square.
        static void Hurdle(Ctx c, V3 a, V3 b, double height, double lean = 0)
        {
            var d = b - a; double L = d.Len; if (L < 0.5) return; var along = d.Norm; var across = V3.Cross(along, Up).Norm; var tilt = across * lean;
            V3 At(double t, double y) => a + d * t + Up * y + tilt * y;
            Pole(c, Mat.Timber, At(0.02, -0.12), At(0.02, height + c.R.Range(0.05, 0.2)), 0.028, 0.02, 0.012);
            Pole(c, Mat.Timber, At(0.98, -0.12), At(0.98, height + c.R.Range(0.05, 0.2)), 0.028, 0.02, 0.012);
            int rails = c.Detail >= 0.3 ? 4 + c.R.Int(2) : 3;
            for (int k = 0; k < rails; k++) { double y = 0.14 + (height - 0.2) * (k + c.R.Range(-0.15, 0.15)) / (rails - 1.0); Pole(c, Mat.Timber, At(-0.03, y + c.R.Range(-0.03, 0.03)) + across * 0.02, At(1.03, y + c.R.Range(-0.03, 0.03)) + across * 0.02, 0.016, 0.013, 0.008); }
            Pole(c, Mat.Timber, At(0.5 + c.R.Range(-0.06, 0.06), 0.06) - across * 0.02, At(0.5 + c.R.Range(-0.06, 0.06), height - 0.03) - across * 0.02, 0.014, 0.012, 0.006);
            if (c.Detail >= 0.3) { Pole(c, Mat.Timber, At(0.06, 0.12) - across * 0.03, At(0.46, height - 0.08) - across * 0.03, 0.012, 0.01, 0.006); Pole(c, Mat.Timber, At(0.94, 0.12) - across * 0.03, At(0.54, height - 0.08) - across * 0.03, 0.012, 0.01, 0.006); }
        }

        /// A stone trough: a long block hollowed out, water standing in it, green at the foot, set on small stones.
        static void Trough(Ctx c, V2 at, V2 along)
        {
            double L = c.R.Range(0.5, 0.68), Wd = c.R.Range(0.22, 0.28), H = c.R.Range(0.3, 0.38), wall = 0.07; var a3 = P3(along.Norm); var o3 = P3(along.Norm.Perp); var b = c.On(at, 0);
            var saved = c.Mb.Weights; c.Mb.Weights = p => new V3(0, 0, Sm(1 - (p.Y - b.Y) / 0.2) * 0.9 + 0.1);
            foreach (int sg in new[] { -1, 1 })
            {
                House.Block(c.Mb, Mat.Ground, b + o3 * (sg * (Wd - wall / 2)) + Up * (H / 2 - 0.04), a3, Up, o3, L, H / 2 + 0.04, wall / 2 + 0.012, c.R, 0.018, 0.02);
                House.Block(c.Mb, Mat.Ground, b + a3 * (sg * (L - wall / 2)) + Up * (H / 2 - 0.04), o3, Up, a3 * -1, Wd - wall, H / 2 + 0.03, wall / 2 + 0.014, c.R, 0.018, 0.02);
            }
            House.Block(c.Mb, Mat.Ground, b + Up * 0.03, a3, Up, o3, L - 0.02, 0.07, Wd - 0.02, c.R, 0.01);
            c.Mb.Weights = saved;
            // the water, a little below the rim
            var part = c.Mb.Of("pool"); int i0 = part.P.Count; double wy = H - c.R.Range(0.05, 0.11);
            foreach (var (x, z) in new[] { (-1.0, -1.0), (1.0, -1.0), (1.0, 1.0), (-1.0, 1.0) }) { part.P.Add(b + a3 * (x * (L - wall)) + o3 * (z * (Wd - wall)) + Up * wy); part.N.Add(Up); part.UV.Add(new V2(x, z)); part.W.Add(new V3(0, 0, 0)); }
            UpTri(part, i0, i0 + 1, i0 + 2); UpTri(part, i0, i0 + 2, i0 + 3);
            for (int k = 0; k < 5; k++) { double a = c.R.Range(0, 6.28); var q = at + along.Norm * (Math.Cos(a) * (L + 0.08)) + along.Norm.Perp * (Math.Sin(a) * (Wd + 0.08)); Stone(c, c.On(q, 0.01), c.R.Range(0.06, 0.13), 0.6, 0.3); }
        }

        /// A sheet of thatch over poles: sagging between its supports, thick at the eave, ragged all round, with loose straw.
        /// Corners low-left, low-right (the eave), high-right, high-left; UV runs along the eave and in courses up the slope.
        static void ThatchSheet(Ctx c, V3 a, V3 b, V3 d, V3 e, double thick, double sag, double age)
        {
            int nu = Math.Max(3, (int)((b - a).Len / (c.Detail >= 0.5 ? 0.3 : 0.6))), nv = Math.Max(3, (int)((e - a).Len / (c.Detail >= 0.5 ? 0.3 : 0.6))); var nz = new ValueNoise(c.R.NextU());
            var g = new V3[nu + 1, nv + 1]; var w = new V3[nu + 1, nv + 1]; var uv = new V2[nu + 1, nv + 1]; double eaveLen = (b - a).Len, slope = (e - a).Len;
            var nrm = V3.Cross(b - a, e - a).Norm; if (nrm.Y < 0) nrm = nrm * -1;
            for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++)
                {
                    double u = (double)i / nu, v = (double)j / nv; var lo = a + (b - a) * u; var hi = e + (d - e) * u; var p = lo + (hi - lo) * v;
                    // ragged edges: the outline wanders in and out
                    double rag = 0.34 * (nz.At(u * 5 + 3, v * 5) - 0.5) + 0.1 * (nz.At(u * 17, v * 17 + 3) - 0.5); if (i == 0) p = p - (b - a).Norm * rag; if (i == nu) p = p + (b - a).Norm * rag; if (j == 0) p = p - (e - a).Norm * (rag + 0.05); if (j == nv) p = p + (e - a).Norm * rag;
                    double belly = Math.Pow(4 * u * (1 - u), 0.7) * Math.Pow(4 * v * (1 - v), 0.6), lumps = 0.11 * (nz.At(u * 3.3 + 11, v * 4.1) - 0.5) + 0.03 * (nz.At(u * 11, v * 9 + 5) - 0.5);
                    g[i, j] = p - Up * (sag * belly) + nrm * (thick + lumps); w[i, j] = new V3(0.5 * Sm(nz.At(u * 2 + 40, v * 2) * 2.4 - 1.1), j == 0 ? 0.75 : 0.25 * (1 - v), age);
                    uv[i, j] = new V2(u * eaveLen, v * slope / 0.34);
                }
            var part = c.Mb.Of(Mat.Thatch); Skin(part, g, w, null, uv);
            // the underside, and the thick cut edge all round
            var under = new V3[nu + 1, nv + 1]; var wu = new V3[nu + 1, nv + 1];
            for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++) { under[i, j] = g[i, j] - nrm * thick - Up * 0.01; wu[i, j] = new V3(0, 0.6, 1); }
            {
                int i0 = part.P.Count; for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++) { part.P.Add(under[i, j]); part.N.Add(nrm * -1); part.UV.Add(uv[i, j]); part.W.Add(wu[i, j]); }
                for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++) { int q = i0 + i * (nv + 1) + j; TriTo(part, q, q + nv + 1, q + nv + 2, nrm * -1); TriTo(part, q, q + nv + 2, q + 1, nrm * -1); }
            }
            void Edge(Func<int, (int, int)> at, int n, V3 outw)
            {
                int i0 = part.P.Count;
                for (int k = 0; k <= n; k++) { var (i, j) = at(k); part.P.Add(g[i, j]); part.N.Add(outw); part.UV.Add(uv[i, j]); part.W.Add(new V3(0, 0.95, age)); part.P.Add(under[i, j]); part.N.Add(outw); part.UV.Add(uv[i, j] + new V2(0, -0.3)); part.W.Add(new V3(0, 0.95, age)); }
                for (int k = 0; k < n; k++) { int q = i0 + k * 2; TriTo(part, q, q + 1, q + 3, outw); TriTo(part, q, q + 3, q + 2, outw); }
            }
            var eu = (b - a).Norm; var ev = (e - a).Norm;
            Edge(k => (k, 0), nu, ev * -1); Edge(k => (k, nv), nu, ev); Edge(k => (0, k), nv, eu * -1); Edge(k => (nu, k), nv, eu);
            // loose straw hanging at the eave and standing off the surface
            var straw = c.Mb.Of(Thatching.Straw); int ns = (int)(eaveLen * slope * 70 * Math.Min(1, c.Detail * 1.2));
            for (int q = 0; q < ns; q++)
            {
                double u = c.R.Next(), v = c.R.Chance(0.45) ? c.R.Range(0, 0.06) : c.R.Next(); int edge = c.R.Chance(0.3) ? 1 + c.R.Int(3) : 0; if (edge == 1) u = c.R.Range(0, 0.04); else if (edge == 2) u = c.R.Range(0.96, 1); else if (edge == 3) v = c.R.Range(0.95, 1);
                int i = Math.Min(nu - 1, (int)(u * nu)), j = Math.Min(nv - 1, (int)(v * nv));
                var p = g[i, j] + (g[i + 1, j] - g[i, j]) * (u * nu - i) + (g[i, j + 1] - g[i, j]) * (v * nv - j);
                var outE = edge == 1 ? eu * -1 : edge == 2 ? eu : edge == 3 ? ev : ev * -1;
                var dir = v < 0.07 || edge > 0 ? (outE + Up * c.R.Range(-1.2, -0.2) + (edge == 1 || edge == 2 ? ev : eu) * c.R.Range(-0.4, 0.4)).Norm : (ev * -1 + nrm * c.R.Range(0.05, 0.5) + eu * c.R.Range(-0.5, 0.5)).Norm;
                Stalk(straw, p + nrm * 0.004, dir, V3.Cross(dir, nrm).Norm, c.R.Range(0.1, v < 0.07 || edge > 0 ? 0.36 : 0.22), c.R.Range(0.008, 0.015), new V3(c.R.Range(0.25, 0.8), c.R.Range(0.3, 1), age));
            }
        }

        /// One stalk or blade as a single triangle standing on its foot.
        static void Stalk(Part part, V3 foot, V3 dir, V3 side, double len, double wid, V3 w)
        {
            int i = part.P.Count; var n = V3.Cross(side, dir).Norm;
            part.P.Add(foot - side * (wid * 0.5)); part.P.Add(foot + side * (wid * 0.5)); part.P.Add(foot + dir * len);
            for (int q = 0; q < 3; q++) { part.N.Add(n); part.W.Add(w); }
            part.UV.Add(new V2(0, 0)); part.UV.Add(new V2(1, 0)); part.UV.Add(new V2(0.5, 1)); part.Tri.Add(i); part.Tri.Add(i + 1); part.Tri.Add(i + 2);
        }
        /// A broad leaf: two triangles folded along the midrib, drooping at the tip.
        static void Leaf(Part part, V3 b, V3 dir, V3 side, double len, double wid, V3 w)
        {
            int i = part.P.Count; var n = V3.Cross(side, dir).Norm; if (n.Y < 0) { side = side * -1; n = n * -1; }
            part.P.Add(b); part.P.Add(b + dir * (len * 0.45) - side * (wid * 0.5) + n * (wid * 0.12)); part.P.Add(b + dir * (len * 0.45) + side * (wid * 0.5) + n * (wid * 0.12)); part.P.Add(b + dir * len - n * (len * 0.14));
            for (int q = 0; q < 4; q++) { part.N.Add(n); part.W.Add(w); }
            part.UV.Add(new V2(0.5, 0)); part.UV.Add(new V2(0, 0.45)); part.UV.Add(new V2(1, 0.45)); part.UV.Add(new V2(0.5, 1));
            part.Tri.Add(i); part.Tri.Add(i + 2); part.Tri.Add(i + 3); part.Tri.Add(i); part.Tri.Add(i + 3); part.Tri.Add(i + 1);
        }

        // ------------------------------------------------------------------ farmland
        static readonly string[] Crops = { "barley", "harvest", "stubble", "beans", "kale", "flax", "onions", "fallow", "ploughed" };
        static readonly double[] CropOdds = { 0.17, 0.17, 0.1, 0.11, 0.12, 0.09, 0.09, 0.11, 0.04 };

        static double RingDist(IList<V2> ring, V2 p) { double d = 1e9; for (int i = 0; i < ring.Count; i++) d = Math.Min(d, Geo.SegDist(p, ring[i], ring[(i + 1) % ring.Count], out _)); return d; }

        static void BuildField(Ctx c, Spot sp)
        {
            var ring = sp.Ring; var r = c.R; var ctr = sp.At; var s = c.S; var mb = c.Mb; var nz = new ValueNoise(r.NextU());
            // ---- what kind of field it is: all decided before anything is built, so it is the same at any distance
            var grad = new V2(c.G(ctr + new V2(4, 0)) - c.G(ctr - new V2(4, 0)), c.G(ctr + new V2(0, 4)) - c.G(ctr - new V2(0, 4))) * (1 / 8.0);
            V2 f;
            if (grad.Len > 0.012) f = grad.Norm.Perp;                           // furrows lie across the slope
            else
            {   // on level ground they run the long way of the field
                double sxx = 0, sxy = 0, syy = 0; foreach (var q in ring) { var d = q - ctr; sxx += d.X * d.X; sxy += d.X * d.Y; syy += d.Y * d.Y; }
                double ang = 0.5 * Math.Atan2(2 * sxy, sxx - syy); f = new V2(Math.Cos(ang), Math.Sin(ang));
            }
            f = Rot(f, r.Range(-0.22, 0.22)); var n = f.Perp;
            double u0 = 1e9, u1 = -1e9, v0 = 1e9, v1 = -1e9; foreach (var q in ring) { double u = V2.Dot(q - ctr, f), v = V2.Dot(q - ctr, n); u0 = Math.Min(u0, u); u1 = Math.Max(u1, u); v0 = Math.Min(v0, v); v1 = Math.Max(v1, v); }
            int np = sp.Area < 100 ? 1 : sp.Area < 240 ? (r.Chance(0.65) ? 2 : 1) : 2 + (r.Chance(0.5) ? 1 : 0);
            var crops = new List<string>(); var cuts = new List<double>();
            while (crops.Count < np)
            {
                double pick = r.Next(), acc = 0; string crop = Crops[0]; for (int k = 0; k < Crops.Length; k++) { acc += CropOdds[k]; if (pick < acc) { crop = Crops[k]; break; } }
                if (crops.Contains(crop) || (crop == "ploughed" && sp.Area > 260) || (crop == "barley" && crops.Contains("harvest")) || (crop == "harvest" && crops.Contains("barley"))) continue; crops.Add(crop);
            }
            for (int k = 1; k < np; k++) cuts.Add(v0 + (v1 - v0) * (k + r.Range(-0.22, 0.22)) / np);
            double pitch = r.Range(0.56, 0.74), bendA = r.Range(0.7, 1.7) * (r.Chance(0.5) ? 1 : -1), bendK = r.Range(0.1, 0.21), bendP = r.Range(0, 6.28), cutPh = r.Range(0, 6.28);
            double harvestAt = r.Range(0.3, 0.7), headland = r.Range(0.5, 0.9); var wind = Rot(new V2(1, 0), r.Range(0, 6.28)) * r.Range(0.1, 0.3);
            // the bound: stretches of wall, wattle, bank and nothing, with a way in on the side nearest a lane
            double per = 0; var cum = new double[ring.Count + 1]; for (int i = 0; i < ring.Count; i++) { cum[i] = per; per += (ring[(i + 1) % ring.Count] - ring[i]).Len; } cum[ring.Count] = per;
            V2 RingAt(double d, out V2 dir) { d = ((d % per) + per) % per; int i = 0; while (i + 1 < ring.Count && cum[i + 1] <= d) i++; var a = ring[i]; var b = ring[(i + 1) % ring.Count]; dir = (b - a).Norm; return a + dir * (d - cum[i]); }
            double gateAt = 0, gateBest = 1e9;
            for (int i = 0; i < ring.Count; i++)
            {
                double d = (ring[i] - s.Home).Len * 0.15; foreach (var st in s.Plan.World.Streets) d = Math.Min(d, Geo.LineDist(ring[i], st.Line, out _, out _) - LaneHalf(st) + (ring[i] - s.Home).Len * 0.02);
                if (c.L.Dist(ring[i]) < 1.6) d += 30; if (d < gateBest) { gateBest = d; gateAt = cum[i]; }
            }
            var stretches = new List<(double a, double b, int kind)>(); bool stile = r.Chance(0.4);
            for (double d = gateAt + 0.75; d < gateAt + per - 0.75; )
            {
                double L = Math.Min(r.Range(6, 17), gateAt + per - 0.75 - d); double pick = r.Next(); int kind = pick < 0.45 ? 0 : pick < 0.6 ? 1 : pick < 0.9 ? 2 : 3;      // stone, wattle, bank, open
                double gap = r.Chance(0.2) ? r.Range(0.8, 1.5) : r.Range(0, 0.3); stretches.Add((d, d + L - gap, kind)); d += L;
            }
            c.H.Note = string.Join("+", crops);
            // a way in stands in something: the bound either side of it is never open ground
            if (stretches.Count > 0) { var a0 = stretches[0]; if (a0.kind == 3) stretches[0] = (a0.a, a0.b, 0); var z0 = stretches[stretches.Count - 1]; stretches[stretches.Count - 1] = (z0.a, gateAt + per - 0.75, z0.kind == 3 ? 1 : z0.kind); }
            var geo = Rng.For("geo:" + c.H.Id, s.Seed, Purpose.Yard); c.R = geo; r = geo;

            double Warp(double u, double v) => v + bendA * Math.Sin(u * bendK + bendP) + 1.4 * (nz.At(u * 0.06 + 3, v * 0.05) - 0.5) + 0.25 * (nz.At(u * 0.31, v * 0.4 + 8) - 0.5);
            V2 At(double u, double v) => ctr + f * u + n * Warp(u, v);
            int PatchOf(double u, double v) { int k = 0; while (k < cuts.Count && v + 1.3 * Math.Sin(u * 0.13 + cutPh + k) + 0.8 * (nz.At(u * 0.2, k * 9.1) - 0.5) > cuts[k]) k++; return k; }
            bool Free(V2 p) => c.L.Dist(p) > 0.15 + 0.7 * nz.At(p.X * 0.23 + 11, p.Y * 0.23) && OffWalls(c, p);
            V3 Soil(string crop, V2 p)
            {
                double damp = 0.28 + 0.2 * nz.At(p.X * 0.3, p.Y * 0.3);
                switch (crop)
                {
                    case "stubble": return new V3(0.72, 0.28, damp * 0.6);
                    case "harvest": return new V3(0.8, 0.2, damp * 0.6);
                    case "fallow": return new V3(0.5 + 0.3 * nz.At(p.X * 0.25 + 9, p.Y * 0.25), 0.4, 0.5);
                    case "barley": case "flax": return new V3(0.88, 0.12, damp);
                    default: return new V3(0.96, 0.04, damp + 0.1);
                }
            }
            double Tall(V2 p) => 0.56 + 0.3 * nz.At(p.X * 0.2 + 5, p.Y * 0.2) + 0.08 * nz.At(p.X * 1.1, p.Y * 1.1 + 40);
            double Ridge(string crop) => crop == "ploughed" ? 0.1 : crop == "beans" || crop == "kale" || crop == "onions" ? 0.075 : crop == "fallow" ? 0.02 : crop == "stubble" || crop == "harvest" ? 0.03 : 0.04;

            if (c.Detail < 0.05)
            {   // beyond the far line: the field as one piece of tilled ground
                var part = mb.Of(Mat.Ground); var ccw = Geo.Ccw(ring); var thin = new List<V2>(); for (int i = 0; i < ccw.Count; i += Math.Max(1, ccw.Count / 18)) thin.Add(ccw[i]);
                int i0 = part.P.Count; foreach (var p in thin) { part.P.Add(c.On(p, 0.05)); part.N.Add(Up); part.UV.Add(p); part.W.Add(Soil(crops[0], p)); }
                foreach (var t in MeshBuilder.Earcut(thin)) UpTri(part, i0 + t.Item1, i0 + t.Item2, i0 + t.Item3);
                return;
            }

            // ---- the tilled ground: rows of points along the furrows, ridge and hollow by turns
            bool fine = c.Detail >= 0.3; double du = c.Detail >= 0.75 ? 0.6 : fine ? 0.95 : 1.7, dv = fine ? pitch / 2 : pitch * 1.5;
            int nu = (int)Math.Ceiling((u1 - u0 + 6) / du), nv = (int)Math.Ceiling((v1 - v0 + 6) / dv);
            var g = new V3[nu + 1, nv + 1]; var w = new V3[nu + 1, nv + 1]; var has = new bool[nu + 1, nv + 1]; var edge = new double[nu + 1, nv + 1];
            for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++)
                {
                    double u = u0 - 3 + i * du, v = v0 - 3 + j * dv; var p = At(u, v); double margin = headland * (0.55 + 0.9 * nz.At(p.X * 0.12 + 30, p.Y * 0.12));
                    double ed = Geo.Inside(ring, p) ? RingDist(ring, p) : 0; edge[i, j] = ed - margin; has[i, j] = ed > margin && Free(p);
                }
            for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++)
                {
                    if (!has[i, j]) continue; double u = u0 - 3 + i * du, v = v0 - 3 + j * dv; var p = At(u, v); string crop = crops[PatchOf(u, v)];
                    bool rim = i == 0 || j == 0 || i == nu || j == nv || !has[i - 1, j] || !has[i + 1, j] || !has[i, j - 1] || !has[i, j + 1];
                    // furrows die out toward the headland, and here and there in the open field
                    double fade = Sm(edge[i, j] / 1.3) * Sm(nz.At(u * 0.08 + 50, v * 0.22) * 2.6 - 0.35), amp = fine && j % 2 == 1 ? Ridge(crop) * (0.35 + 0.65 * fade) : 0;
                    double clod = crop == "ploughed" ? 0.05 * (nz.At(p.X * 4.1, p.Y * 4.1) - 0.5) : 0.018 * (nz.At(p.X * 3.3, p.Y * 3.3) - 0.5);
                    g[i, j] = c.On(p, rim ? -0.06 : 0.035 + amp + clod); w[i, j] = rim ? c.Gw(p) : Mix(c.Gw(p), Soil(crop, p), Sm(edge[i, j] / 0.8 + 0.5 * (nz.At(p.X * 1.3 + 17, p.Y * 1.3) - 0.5)));
                }
            Skin(mb.Of(Mat.Ground), g, w, has);
            if (c.Detail >= 0.12 && (crops.Contains("barley") || crops.Contains("harvest")))
            {   // standing corn is a mass before it is stalks: its body, a little under the ears, falling away at the edges
                var cg = new V3[nu + 1, nv + 1]; var cw = new V3[nu + 1, nv + 1]; var ch = new bool[nu + 1, nv + 1]; var cuv = new V2[nu + 1, nv + 1]; int hpc = crops.IndexOf("harvest");
                bool Corn(int i, int j, out V2 p)
                {
                    p = default; if (i < 1 || j < 1 || i >= nu || j >= nv || !has[i, j]) return false; double u = u0 - 3 + i * du, v = v0 - 3 + j * dv; p = At(u, v); int k = PatchOf(u, v);
                    if (crops[k] == "barley") return nz.At(p.X * 0.45 + 77, p.Y * 0.45) > 0.2 && edge[i, j] > 0.1;
                    return k == hpc && u < u0 + (u1 - u0) * harvestAt + 2.2 * Math.Sin(v * 0.21 + cutPh) + 1.5 * (nz.At(v * 0.3, 61) - 0.5) - 0.2 && nz.At(p.X * 0.45 + 77, p.Y * 0.45) > 0.2 && edge[i, j] > 0.1;
                }
                for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++)
                    {
                        ch[i, j] = false; if (!Corn(i, j, out var p)) continue; bool mine = true; for (int a = -1; a <= 1 && mine; a++) for (int b = -2; b <= 2; b++) if (!Corn(i + a, j + b, out _)) { mine = false; break; }
                        ch[i, j] = true; double top = mine ? Tall(p) * 0.62 + 0.07 * (nz.At(p.X * 2.3, p.Y * 2.3) - 0.5) : 0.04; var lean = mine ? wind * (top * 0.5) : default;
                        cg[i, j] = c.On(p + lean, top); cw[i, j] = new V3(mine ? 0.3 + 0.3 * nz.At(p.X * 0.6, p.Y * 0.6 + 9) : 0.15, mine ? 0.55 : 0.2, 0.03); cuv[i, j] = new V2(p.X * 0.9, p.Y * 0.9);
                    }
                // at its edge the body slopes to the ground behind the outermost stalks
                var low = new bool[nu + 1, nv + 1];
                for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++) { if (!ch[i, j]) continue; for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) { int x = i + a, y = j + b; if (x < 0 || y < 0 || x > nu || y > nv || !ch[x, y]) low[i, j] = true; } }
                for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++) if (low[i, j]) { var q = new V2(cg[i, j].X, cg[i, j].Z) - wind * 0.2; cg[i, j] = c.On(q, 0.02); cw[i, j] = new V3(0.12, 0.2, 0.03); }
                Skin(mb.Of(Thatching.Straw), cg, cw, ch, cuv);
            }

            // ---- what grows: set along the ridges, by patch
            var herb = mb.Of(Overgrowth.Herb); var straw = mb.Of(Thatching.Straw); var grass = mb.Of(Mat.Grass); var flower = mb.Of(Overgrowth.Flower);
            double thin0 = c.Detail >= 0.75 ? 1 : c.Detail >= 0.45 ? 1.45 : c.Detail >= 0.25 ? 2.1 : 3.4, fat = Math.Sqrt(thin0);      // fewer and bolder further off
            var w3 = P3(wind);
            bool In(double u, double v, out V2 p, out double depth)
            {
                p = At(u, v); int i = (int)Math.Round((u - (u0 - 3)) / du), j = (int)Math.Round((v - (v0 - 3)) / dv); depth = 0;
                if (i < 1 || j < 1 || i >= nu || j >= nv || !has[i, j] || !has[i - 1, j] || !has[i + 1, j]) return false; depth = edge[i, j]; return true;
            }
            var stooks = new List<V2>();
            for (int row = 0; ; row++)
            {
                double v = v0 - 3 + pitch * (row + 0.5); if (v > v1 + 3) break; var rr = Rng.For("row:" + c.H.Id, s.Seed, Purpose.Vegetation, row);
                for (double u = u0 - 3 + rr.Range(0, 0.3); u < u1 + 3; )
                {
                    string crop = crops[PatchOf(u, v)]; double step;
                    bool ok = In(u, v, out var p, out double depth); double lift = 0.035 + (fine ? Ridge(crop) * 0.6 : 0); var b3 = c.On(p, lift);
                    if (crop == "harvest") { double line = u0 + (u1 - u0) * harvestAt + 2.2 * Math.Sin(v * 0.21 + cutPh) + 1.5 * (nz.At(v * 0.3, 61) - 0.5); crop = u < line ? "barley" : "cut"; }
                    switch (crop)
                    {
                        case "barley":
                            step = rr.Range(0.19, 0.3) * thin0;
                            if (ok && nz.At(p.X * 0.45 + 77, p.Y * 0.45) > 0.16)       // thin and bare in places, as a hand-sown crop is
                            {
                                int st = (int)((20 + rr.Int(9)) / Math.Sqrt(thin0)); double hgt = Tall(p) * rr.Range(0.95, 1.08);
                                for (int q = 0; q < st; q++)
                                {
                                    var fp = p + f * rr.Range(-0.14, 0.14) + n * rr.Range(-pitch * 0.5, pitch * 0.5); var foot = c.On(fp, 0.03); var lean = (Up + w3 * rr.Range(0.3, 1.2) + new V3(rr.Range(-0.16, 0.16), 0, rr.Range(-0.16, 0.16))).Norm; var side = V3.Cross(lean, new V3(rr.Range(-1, 1), 0.1, rr.Range(-1, 1))).Norm;
                                    double h = hgt * rr.Range(0.85, 1.1), tone = rr.Range(0.55, 1);
                                    Stalk(straw, foot, lean, side, h, 0.019 * fat, new V3(tone, 1, 0.05));
                                    var top = foot + lean * h; var nod = (lean * 0.45 + w3 * 1.6 + new V3(rr.Range(-0.5, 0.5), -0.35, rr.Range(-0.5, 0.5))).Norm;      // the ear bows over
                                    Stalk(straw, top - nod * 0.03, nod, V3.Cross(nod, Up).Norm, rr.Range(0.1, 0.15), 0.03 * fat, new V3(tone * 0.9, 0.7, 0.0));
                                }
                            }
                            break;
                        case "cut": case "stubble":
                            step = rr.Range(0.22, 0.36) * thin0;
                            if (ok && nz.At(p.X * 0.5 + 21, p.Y * 0.5) > 0.2)
                                for (int q = 0, st = 3 + rr.Int(4); q < st; q++)
                                {
                                    var foot = b3 + new V3(rr.Range(-0.06, 0.06), -0.01, rr.Range(-0.06, 0.06)); var lean = (Up + new V3(rr.Range(-0.3, 0.3), 0, rr.Range(-0.3, 0.3))).Norm;
                                    Stalk(straw, foot, lean, V3.Cross(lean, new V3(rr.Range(-1, 1), 0, rr.Range(-1, 1))).Norm, rr.Range(0.06, 0.14), 0.016 * fat, new V3(rr.Range(0.45, 0.9), 0.3, 0.2));
                                }
                            if (ok && crop == "cut" && depth > 1.2 && rr.Chance(0.016 * thin0) && stooks.TrueForAll(q => (q - p).Len > 3.2)) stooks.Add(p);
                            break;
                        case "beans":
                            step = rr.Range(0.26, 0.4) * thin0;
                            if (ok && rr.Chance(0.9))
                            {
                                double hgt = rr.Range(0.45, 0.75) * fat, a0 = rr.Range(0, 6.28); var lean = (Up + new V3(rr.Range(-0.18, 0.18), 0, rr.Range(-0.18, 0.18))).Norm; int pairs = 4 + rr.Int(3);
                                Stalk(herb, b3, lean, V3.Cross(lean, new V3(1, 0, 0.3)).Norm, hgt, 0.022 * fat, new V3(rr.Next(), 0.1, 0.25));
                                for (int q = 0; q < pairs * 2; q++)
                                {
                                    double t = 0.2 + 0.75 * (q / 2) / (double)pairs, a = a0 + (q / 2) * 1.9 + (q % 2) * Math.PI; var dir = (new V3(Math.Cos(a), rr.Range(0.1, 0.6), Math.Sin(a))).Norm;
                                    Leaf(herb, b3 + lean * (hgt * t), dir, V3.Cross(dir, Up).Norm, rr.Range(0.12, 0.19) * fat, rr.Range(0.05, 0.075) * fat, new V3(rr.Next(), 0.15 * rr.Next(), 0.3));
                                }
                            }
                            break;
                        case "kale":
                            step = rr.Range(0.4, 0.58) * Math.Sqrt(thin0);
                            if (ok && rr.Chance(0.88))
                            {
                                double sz = rr.Range(0.2, 0.34) * fat, a0 = rr.Range(0, 6.28), stalk = rr.Range(0.05, 0.22); int nl = (int)((9 + rr.Int(5)) / Math.Sqrt(thin0)); var c0 = b3 + Up * stalk;
                                for (int q = 0; q < nl; q++)
                                {
                                    double t = (double)q / nl, a = a0 + q * 2.4, liftL = 0.05 + 1.5 * t; var dir = (new V3(Math.Cos(a), 0, Math.Sin(a)) + Up * liftL).Norm; var side = V3.Cross(dir, Up).Norm;
                                    Leaf(herb, c0 - dir * (sz * 0.12), dir, side, sz * (1.15 - 0.45 * t), sz * (0.62 - 0.2 * t), new V3(rr.Next(), 0.18 * rr.Next() * (1 - t), 0.62 + 0.38 * rr.Next()));
                                }
                            }
                            break;
                        case "onions":
                            step = rr.Range(0.16, 0.26) * thin0;
                            if (ok)
                            {
                                bool lifted = nz.At(u * 0.07 + 13, row * 0.9) > 0.6;      // these rows are pulled and lie drying on the ridge
                                if (!lifted)
                                    for (int q = 0, nl = 3 + rr.Int(3); q < nl; q++)
                                    {
                                        double a = rr.Range(0, 6.28); var dir = (Up + new V3(Math.Cos(a), 0, Math.Sin(a)) * rr.Range(0.05, 0.4)).Norm;
                                        Stalk(herb, b3, dir, V3.Cross(dir, new V3(Math.Sin(a), 0.2, -Math.Cos(a))).Norm, rr.Range(0.22, 0.4), 0.02 * fat, new V3(rr.Next(), 0.1, 0.7));
                                    }
                                else if (rr.Chance(0.8))
                                {
                                    var o = b3 + new V3(rr.Range(-0.1, 0.1), 0.02, rr.Range(-0.1, 0.1)); double rad = rr.Range(0.028, 0.045) * fat;
                                    c.R = rr; Blob(c, Mat.Pottery, o + Up * rad * 0.6, new V3(1, 0, 0), Up, new V3(0, 0, 1), rad, rad * 0.85, rad, 5, 3, 0.1, new V3(0, 0.2, 0), true); c.R = r;
                                    double a = rr.Range(0, 6.28); var dir = new V3(Math.Cos(a), 0.05, Math.Sin(a)).Norm; Stalk(straw, o + Up * rad, dir, V3.Cross(dir, Up).Norm, rr.Range(0.15, 0.28), 0.014 * fat, new V3(rr.Range(0.4, 0.8), 0.6, 0.1));
                                }
                            }
                            break;
                        case "flax":
                            step = rr.Range(0.14, 0.22) * thin0;
                            if (ok && nz.At(p.X * 0.4 + 31, p.Y * 0.4) > 0.2)
                                for (int q = 0, st = 3 + rr.Int(3); q < st; q++)
                                {
                                    var foot = b3 + new V3(rr.Range(-0.08, 0.08), 0, rr.Range(-0.08, 0.08)); var lean = (Up + w3 * rr.Range(0.2, 0.9) + new V3(rr.Range(-0.14, 0.14), 0, rr.Range(-0.14, 0.14))).Norm; double h = rr.Range(0.5, 0.72);
                                    Stalk(herb, foot, lean, V3.Cross(lean, new V3(rr.Range(-1, 1), 0, rr.Range(-1, 1))).Norm, h, 0.013 * fat, new V3(rr.Next(), 0.05, 0.08));
                                    if (rr.Chance(0.6)) { var top = foot + lean * h; double a = rr.Range(0, 6.28); var dir = new V3(Math.Cos(a), 0.5, Math.Sin(a)).Norm; Stalk(flower, top - dir * 0.012, dir, V3.Cross(dir, Up).Norm, 0.03 * fat, 0.03 * fat, new V3(rr.Next(), 0, rr.Range(0.75, 1))); }
                                }
                            break;
                        case "fallow":
                            step = rr.Range(0.5, 0.9);
                            // weeds come in drifts: thick at the heart of each, nothing between
                            if (ok && nz.At(p.X * 0.16 + 3, p.Y * 0.16) * (0.6 + 0.8 * nz.At(p.X * 0.7, p.Y * 0.7 + 3)) > 0.5)
                            {
                                var q2 = p + new V2(rr.Range(-0.25, 0.25), rr.Range(-0.25, 0.25));
                                if (rr.Chance(0.3))
                                {   // a dock or a thistle: broad low leaves and a rusty stalk
                                    double sz = rr.Range(0.18, 0.32), a0 = rr.Range(0, 6.28); var o = c.On(q2, 0.03);
                                    for (int q = 0; q < 6; q++) { double a = a0 + q * 1.05 + rr.Range(-0.2, 0.2); var dir = (new V3(Math.Cos(a), rr.Range(0.15, 0.5), Math.Sin(a))).Norm; Leaf(herb, o, dir, V3.Cross(dir, Up).Norm, sz, sz * 0.4, new V3(rr.Next(), 0.4 * rr.Next(), 0.1)); }
                                    var up2 = (Up + new V3(rr.Range(-0.15, 0.15), 0, rr.Range(-0.15, 0.15))).Norm; Stalk(herb, o, up2, V3.Cross(up2, new V3(1, 0, 0)).Norm, rr.Range(0.45, 0.85), 0.025, new V3(0.3, 0.95, 0.1));
                                }
                                else Plants.Tuft(mb, c.On(q2, 0.01), rr.Range(0.14, 0.4), rr, 0.28 / thin0, c.G);
                            }
                            break;
                        default: step = 1.5; break;
                    }
                    u += step;
                }
            }
            // sheaves stood together to dry, and the cut barley lying in swathes as the scythe left it
            int hp = crops.IndexOf("harvest");
            if (hp >= 0)
            {
                foreach (var p in stooks) Stook(c, p, f);
                for (double v = v0 + r.Range(0.5, 1.5); v < v1; v += r.Range(1.5, 2.1))
                    for (double u = u0; u < u1; u += r.Range(0.25, 0.4) * thin0)
                    {
                        if (PatchOf(u, v) != hp || u < u0 + (u1 - u0) * harvestAt + 2.2 * Math.Sin(v * 0.21 + cutPh) + 1.5 * (nz.At(v * 0.3, 61) - 0.5) + 0.3) continue;
                        double vv = v + 0.35 * (nz.At(u * 0.2, v) - 0.5); if (!In(u, vv, out var p, out double dp) || nz.At(u * 0.11 + 5, v * 1.7) < 0.3) continue; bool near = false; foreach (var q in stooks) if ((q - p).Len < 0.9) near = true; if (near) continue;
                        for (int q = 0, m = 5 + r.Int(4); q < m; q++)
                        {
                            var foot = c.On(p + f * r.Range(-0.15, 0.15) + n * r.Range(-0.22, 0.1), r.Range(0.05, 0.13)); var dir = (P3(n) + P3(f) * r.Range(-0.45, 0.45) + Up * r.Range(-0.03, 0.08)).Norm;
                            Stalk(straw, foot, dir, V3.Cross(dir, Up).Norm, r.Range(0.55, 0.8), 0.022 * fat, new V3(r.Range(0.6, 1), 0.9, 0));
                        }
                    }
            }

            // ---- the bound
            int walls = 0;
            foreach (var st in stretches)
            {
                var line = new List<V2>(); var lines = new List<List<V2>>();
                for (double d = st.a; d <= st.b + 1e-6; d += 0.7)
                {
                    var p = RingAt(d, out _);
                    if (Gap(s.Plan, p) < 1.2 || c.L.Dist(p) < 0.1) { if (line.Count > 1) lines.Add(line); line = new List<V2>(); continue; }      // a house wall or a lane's edge is the bound here
                    line.Add(p);
                }
                if (line.Count > 1) lines.Add(line);
                foreach (var ln in lines)
                {
                    if (st.kind == 0) { StoneWall(c, ln, r.Range(0.62, 0.92)); walls++; }
                    else if (st.kind == 1) Wattle(c, ln, r.Range(0.7, 0.95));
                    else if (st.kind == 2) Bank(c, ln);
                    // rank grass and docks gather along the foot of whatever stands, thickest in the corners; none where it is open and trodden
                    if (st.kind == 3 || c.Detail < 0.2) continue;
                    for (double d = r.Range(0, 1); d < Geo.Length(ln); d += r.Range(0.35, 0.8) / Math.Max(0.3, c.Detail))
                    {
                        var p = Geo.At(ln, d, out var dir); if (nz.At(p.X * 0.3 + 90, p.Y * 0.3) < 0.4) continue;
                        var q = p + dir.Perp * ((r.Chance(0.65) ? 1 : -1) * r.Range(0.3, 0.75)); if (!Free(q)) continue;
                        Plants.Tuft(mb, c.On(q, -0.02), r.Range(0.2, 0.5), r, 0.3 * Math.Max(0.35, c.Detail), c.G);
                    }
                }
            }
            // the way in: a gap with a stile or a hurdle pulled half across, the ground trodden bare, and a path worn along the headland
            {
                var gp = RingAt(gateAt, out var gd); var inw = gd.Perp; if (!Geo.Inside(ring, gp + inw * 0.6)) inw = inw * -1;
                if (Free(gp))
                {
                    if (stile)
                    {
                        Pole(c, Mat.Timber, c.On(gp - gd * 0.5, -0.15), c.On(gp - gd * 0.5, r.Range(1.0, 1.2)), 0.045, 0.036); Pole(c, Mat.Timber, c.On(gp + gd * 0.5, -0.15), c.On(gp + gd * 0.5, r.Range(0.95, 1.25)), 0.045, 0.036);
                        Pole(c, Mat.Timber, c.On(gp - gd * 0.58, 0.72), c.On(gp + gd * 0.58, 0.68), 0.022, 0.02, 0.01); Pole(c, Mat.Timber, c.On(gp - gd * 0.58, 0.42), c.On(gp + gd * 0.58, 0.45), 0.022, 0.02, 0.01);
                        Stone(c, c.On(gp - inw * 0.4, 0.09), r.Range(0.2, 0.26), 0.42, 0.25); Stone(c, c.On(gp + inw * 0.42 + gd * 0.1, 0.08), r.Range(0.18, 0.25), 0.42, 0.25);      // a stone to step on, either side
                    }
                    else
                    {
                        Pole(c, Mat.Timber, c.On(gp - gd * 0.72, -0.15), c.On(gp - gd * 0.72, r.Range(1.05, 1.3)), 0.05, 0.04);
                        var swing = Rot(gd, r.Range(0.5, 1.1) * (V2.Dot(inw, gd.Perp) > 0 ? 1 : -1)); Hurdle(c, c.On(gp - gd * 0.66, 0.03), c.On(gp - gd * 0.66 + swing * 1.35, 0.03), r.Range(0.85, 1.0), r.Range(-0.08, 0.08));
                    }
                    Patch(c, gp, 1.5, new V3(1, 0, 0.75), 0.03, 0, 1.3, Math.Atan2(inw.Y, inw.X), 0.025, Free);
                }
                // the headland path: feet keep to the edge of the crop
                var path = new List<V2>(); double side0 = r.Chance(0.5) ? 1 : -1, plen = Math.Min(per * 0.45, r.Range(9, 26));
                for (double d = 0; d < plen; d += 0.6) { var p = RingAt(gateAt + side0 * (d + 0.6), out var dir); var into = dir.Perp; if (!Geo.Inside(ring, p + into * 0.5)) into = into * -1; path.Add(p + into * (headland * 0.45 + 0.25 * Math.Sin(d * 0.7))); }
                if (path.Count > 3 && c.Detail >= 0.15)
                {
                    var pg = new V3[path.Count, 3]; var pw = new V3[path.Count, 3]; var ph = new bool[path.Count, 3];
                    for (int i = 0; i < path.Count; i++)
                    {
                        var dir = (path[Math.Min(path.Count - 1, i + 1)] - path[Math.Max(0, i - 1)]).Norm; double wide = 0.22 + 0.16 * nz.At(i * 0.4, 44), fadeE = Sm(Math.Min(i, path.Count - 1 - i) / 3.0);
                        for (int k = 0; k < 3; k++) { var q = path[i] + dir.Perp * ((k - 1) * wide * 1.6); ph[i, k] = Free(q) && fadeE > 0.05; pg[i, k] = c.On(q, k == 1 ? 0.045 : -0.03); pw[i, k] = k == 1 ? Mix(c.Gw(q), new V3(1, 0, 0.3), fadeE) : c.Gw(q); }
                    }
                    Skin(mb.Of(Mat.Ground), pg, pw, ph);
                }
            }
            // stones cleared from the soil, heaped in a corner out of the plough's way
            if (c.Detail >= 0.2 && (walls > 0 || r.Chance(0.5)))
            {
                var corner = ring[0]; double far = 0; foreach (var q in ring) { double d = (q - ctr).Len; if (d > far && c.L.Dist(q) > 2.2) { far = d; corner = q; } }
                var at = corner + (ctr - corner).Norm * 1.0;
                if (Free(at)) for (int k = 0, m = 9 + r.Int(10); k < m; k++) { double a = r.Range(0, 6.28), d = 0.7 * Math.Sqrt(r.Next()); Stone(c, c.On(at + new V2(Math.Cos(a), Math.Sin(a)) * d, 0.05 + 0.28 * (1 - d / 0.7) * r.Next()), r.Range(0.08, 0.2), 0.65, 0.2); }
            }
        }

        /// Sheaves leaned head to head in a short row: bound at the waist, splayed at the foot, ears nodding at the top.
        static void Stook(Ctx c, V2 at, V2 along)
        {
            var r = c.R; var straw = c.Mb.Of(Thatching.Straw); along = Rot(along, r.Range(-0.5, 0.5)); int pairs = 2 + r.Int(3); double fat = c.Detail >= 0.45 ? 1 : 1.6;
            for (int k = 0; k < pairs; k++) foreach (int sg in new[] { -1, 1 })
                {
                    if (k == pairs - 1 && sg == 1 && r.Chance(0.35)) continue;      // one has slipped, or was never set
                    var foot2 = at + along * ((k - (pairs - 1) / 2.0) * r.Range(0.3, 0.4)) + along.Perp * (sg * r.Range(0.26, 0.36)); var foot = c.On(foot2, 0.02);
                    double h = r.Range(0.85, 1.1); var top = c.On(at + along * ((k - (pairs - 1) / 2.0) * 0.3) + along.Perp * (sg * r.Range(-0.03, 0.06)), h); var axis = (top - foot).Norm;
                    var any = V3.Cross(axis, Up).Norm; var oth = V3.Cross(any, axis).Norm; var waist = foot + axis * (h * 0.56);
                    Rod(c, Thatching.Straw, new List<V3> { foot, waist, top - axis * 0.12 }, new List<double> { 0.1, 0.055, 0.075 }, 5, false);
                    int ns = (int)((16 + r.Int(8)) / fat);
                    for (int q = 0; q < ns; q++)
                    {
                        double a = r.Range(0, 6.28); var rad = any * Math.Cos(a) + oth * Math.Sin(a); double tone = r.Range(0.55, 1);
                        var lo = foot + rad * r.Range(0.09, 0.16) - axis * 0.02; var d1 = (waist + rad * 0.045 - lo); Stalk(straw, lo, d1.Norm, V3.Cross(d1.Norm, rad).Norm, d1.Len * 1.1, 0.05 * fat, new V3(tone, 0.8, 0.05));
                        var hi = waist + rad * 0.04; var d2 = (axis + rad * r.Range(0.1, 0.42)).Norm; double l2 = h * r.Range(0.36, 0.5); Stalk(straw, hi - d2 * 0.08, d2, V3.Cross(d2, rad).Norm, l2, 0.04 * fat, new V3(tone, 1, 0.0));
                        var nod = (d2 * 0.4 + rad * 0.9 - Up * 0.45).Norm; Stalk(straw, hi + d2 * (l2 - 0.1), nod, V3.Cross(nod, Up).Norm, r.Range(0.09, 0.14), 0.034 * fat, new V3(tone * 0.85, 0.6, 0.0));
                    }
                    Rod(c, Thatching.Straw, new List<V3> { waist - axis * 0.012, waist + axis * 0.012 }, new List<double> { 0.062, 0.06 }, 5, false);      // the band
                }
        }

        // ------------------------------------------------------------------ places for animals
        /// A hay rack: crossed poles at each end, a rail in the crossing, slats leaning out both ways, hay in the cradle.
        static void Rack(Ctx c, V2 at, V2 along, double len, bool hay = true)
        {
            var r = c.R; var a3 = P3(along.Norm); var o3 = P3(along.Norm.Perp); var b = c.On(at); double h = r.Range(0.95, 1.15), cross = h * 0.55;
            V3 At(double u, double o, double y) { var p = at + along.Norm * u + along.Norm.Perp * o; return c.On(p, y); }
            foreach (int e in new[] { -1, 1 })
            {
                double u = e * len / 2 + r.Range(-0.05, 0.05);
                Pole(c, Mat.Timber, At(u, -0.36, -0.1), At(u + r.Range(-0.05, 0.05), 0.33, h + r.Range(0, 0.12)), 0.03, 0.022); Pole(c, Mat.Timber, At(u, 0.36, -0.1), At(u + r.Range(-0.05, 0.05), -0.33, h + r.Range(0, 0.12)), 0.03, 0.022);
            }
            Pole(c, Mat.Timber, At(-len / 2 - 0.15, 0, cross + 0.02), At(len / 2 + 0.15, 0, cross - 0.01), 0.026, 0.022, 0.01);
            foreach (int sg in new[] { -1, 1 }) Pole(c, Mat.Timber, At(-len / 2 - 0.1, sg * 0.3, h - 0.02), At(len / 2 + 0.1, sg * 0.31, h + 0.02), 0.02, 0.018, 0.01);
            for (double u = -len / 2 + 0.12; u < len / 2 - 0.08; u += r.Range(0.13, 0.2) / Math.Max(0.4, c.Detail))
                foreach (int sg in new[] { -1, 1 }) if (r.Chance(0.9)) Pole(c, Mat.Bark, At(u, sg * 0.02, cross + 0.03), At(u + r.Range(-0.03, 0.03), sg * 0.32, h + r.Range(0.02, 0.1)), 0.011, 0.009, 0.01);
            if (hay) { Heap(c, At(r.Range(-0.2, 0.2), 0, cross + 0.08), 0.24, r.Range(0.32, 0.5), a3, (len * r.Range(0.3, 0.42)) / 0.24, 0.75); Straws(c, At(0, 0, 0.01), len * 0.5, (int)(60 * c.Detail), 0.3); }
        }

        /// A ring that is nobody's circle: a little long one way, pushed in and out, with a gap for the gate.
        static List<V2> PenLine(Ctx c, V2 at, double rad, double gateAng, double gateHalf, out V2 g0, out V2 g1, double square = 0)
        {
            var nz = new ValueNoise(c.R.NextU()); double turn = c.R.Range(0, Math.PI), oval = c.R.Range(0.1, 0.24), egg = c.R.Range(0.05, 0.14), turn2 = c.R.Range(0, 6.28); var line = new List<V2>(); rad *= 0.93;
            V2 P(double a)
            {
                double k = 1 + oval * Math.Cos(2 * (a - turn)) + egg * Math.Cos(a - turn2) + 0.07 * Math.Cos(3 * (a - turn2)) + 0.3 * (nz.At(Math.Cos(a) * 1.4 + 4, Math.Sin(a) * 1.4 + 4) - 0.5) + 0.09 * (nz.At(Math.Cos(a) * 4 + 9, Math.Sin(a) * 4) - 0.5);
                if (square > 0) { double m = Math.Max(Math.Abs(Math.Cos(a - turn)), Math.Abs(Math.Sin(a - turn))); k *= 1 + square * (1 / m - 1.2); }
                return at + new V2(Math.Cos(a), Math.Sin(a)) * (rad * k);
            }
            double da = gateHalf / rad; for (double a = gateAng + da; a <= gateAng + 2 * Math.PI - da + 1e-6; a += 0.3 / rad) line.Add(P(a));
            g0 = P(gateAng + da); g1 = P(gateAng + 2 * Math.PI - da); return line;
        }

        static void BuildFold(Ctx c, Spot sp)
        {
            var r = c.R; var at = sp.At; bool hurdles = sp.Sub == "hurdle", sheep = sp.Sub == "sheep"; double rad = sp.R - (hurdles ? 0.7 : 0.95), ga = Math.Atan2(sp.Face.Y, sp.Face.X) + r.Range(-0.4, 0.4);
            double wallH = sheep ? r.Range(0.8, 0.95) : r.Range(1.0, 1.2); int head = 4 + r.Int(4); double rackAng = ga + Math.PI + r.Range(-0.7, 0.7), troughSide = r.Chance(0.5) ? 1 : -1;
            var line = PenLine(c, at, rad, ga, 0.62, out var g0, out var g1); var outw = new V2(Math.Cos(ga), Math.Sin(ga)); var gate = (g0 + g1) * 0.5;
            c.Anchor(sheep ? "sheep" : "goat", at - outw * (rad * 0.2), outw, head); if (sp.Sub == "goat") c.Anchor("dog", gate + outw * 2.2 + outw.Perp * 1.4, outw * -1);
            c.R = Rng.For("geo:" + c.H.Id, c.S.Seed, Purpose.Yard); r = c.R;
            if (c.Detail < 0.05) { StoneWall(c, line, wallH); return; }
            // the ground inside is trodden to bare earth, darker and wet toward the gate; mud spreads out through the gap
            Patch(c, at, rad * 1.02, new V3(1, 0, 0.5), 0.03, 0, 1, 0, 0.022);
            Patch(c, gate + outw * 0.5, 1.9, new V3(1, 0, 1), 0.045, 0.01, 1.5, ga, 0.035);
            if (hurdles)
            {   // a fold that can be moved: hurdles stood in a ring and tied stake to stake
                for (int i = 0; i + 1 < line.Count; )
                {
                    int j = i; double L = 0, want = r.Range(1.6, 2.0); while (j + 1 < line.Count && L < want) { L += (line[j + 1] - line[j]).Len; j++; }
                    if (L < 0.8) break; Hurdle(c, c.On(line[i], 0.02), c.On(line[j], 0.02), r.Range(0.95, 1.1), r.Range(-0.1, 0.1));
                    Pole(c, Mat.Timber, c.On(line[j], -0.2), c.On(line[j], r.Range(1.15, 1.4)) + new V3(r.Range(-0.06, 0.06), 0, r.Range(-0.06, 0.06)), 0.035, 0.028); i = j;
                }
            }
            else if (sheep)
            {   // stone, with one stretch that fell and was made good with wattle
                int a = line.Count / 4 + r.Int(line.Count / 3), b = Math.Min(line.Count - 2, a + 6 + r.Int(6));
                StoneWall(c, line.GetRange(0, a + 1), wallH, 1.2); Wattle(c, line.GetRange(a, b - a + 1), wallH + 0.1); StoneWall(c, line.GetRange(b, line.Count - b), wallH, 1.2);
            }
            else StoneWall(c, line, wallH, 1.25);
            // the gate: a hurdle across the gap, not quite shut
            var gd = (g1 - g0).Norm; Pole(c, Mat.Timber, c.On(g0, -0.2), c.On(g0, wallH + r.Range(0.15, 0.35)), 0.05, 0.04); Pole(c, Mat.Timber, c.On(g1, -0.2), c.On(g1, wallH + r.Range(0.1, 0.3)), 0.048, 0.04);
            var swing = Rot(gd, r.Range(0.12, 0.45)); Hurdle(c, c.On(g0 + gd * 0.07, 0.04), c.On(g0 + gd * 0.07 + swing * ((g1 - g0).Len - 0.1), 0.04), wallH - 0.08, r.Range(-0.05, 0.05));
            if (c.Detail >= 0.3) Rope(c, c.On(g0, wallH * 0.8), c.On(g0 + gd * 0.07 + swing * 0.05, wallH * 0.75), 0.06);
            // inside, a rack against the far wall; outside, the trough by the gate
            var ra = new V2(Math.Cos(rackAng), Math.Sin(rackAng)); Rack(c, at + ra * (rad - 1.05), ra.Perp, r.Range(1.3, 1.8));
            Trough(c, gate + outw * r.Range(0.9, 1.4) + outw.Perp * (troughSide * r.Range(1.5, 2.0)), Rot(outw.Perp, r.Range(-0.4, 0.4)));
            Straws(c, c.On(at + ra * (rad - 1.2), 0.035), 1.3, (int)(220 * c.Detail), 0.3, 0.2, 0.6);
            if (c.Detail >= 0.3) for (int k = 0; k < 14; k++) { double a = r.Range(0, 6.28); var p = at + new V2(Math.Cos(a), Math.Sin(a)) * (rad + r.Range(0.35, 0.9)); if (c.L.Dist(p) > 0.2 && Math.Abs(V2.Dot((p - gate).Norm, outw)) < 0.8) Plants.Tuft(c.Mb, c.On(p, -0.02), r.Range(0.2, 0.45), r, 0.3 * c.Detail, c.G); }
        }

        static void BuildSty(Ctx c, Spot sp)
        {
            var r = c.R; var at = sp.At; double rad = sp.R - 1.15, ga = Math.Atan2(sp.Face.Y, sp.Face.X) + r.Range(-0.3, 0.3), wallH = r.Range(0.72, 0.88); int pigs = 1 + r.Int(2);
            var line = PenLine(c, at, rad, ga, 0.45, out var g0, out var g1, 0.5); var outw = new V2(Math.Cos(ga), Math.Sin(ga)); var gate = (g0 + g1) * 0.5;
            c.Anchor("pig", at, outw, pigs);
            c.R = Rng.For("geo:" + c.H.Id, c.S.Seed, Purpose.Yard); r = c.R;
            if (c.Detail < 0.05) { StoneWall(c, line, wallH); return; }
            Patch(c, at, rad * 1.05, new V3(1, 0, 1), 0.05, 0.015, 1, 0, 0.05);      // churned to mud, standing wet
            Patch(c, gate + outw * 0.4, 1.2, new V3(1, 0, 0.9), 0.04, 0, 1.3, ga, 0.03);
            StoneWall(c, line, wallH, 1.3);
            // the way in: two posts and boards dropped between them
            var gd = (g1 - g0).Norm; foreach (var gp in new[] { g0, g1 }) { Pole(c, Mat.Timber, c.On(gp + outw * 0.07, -0.2), c.On(gp + outw * 0.07, wallH + 0.1), 0.04, 0.034); Pole(c, Mat.Timber, c.On(gp - outw * 0.07, -0.2), c.On(gp - outw * 0.07, wallH + 0.15), 0.04, 0.034); }
            for (int k = 0; k < 3; k++) Plank(c, c.On(g0 - gd * 0.08, 0.14 + k * 0.23 + r.Range(-0.02, 0.02)), c.On(g1 + gd * 0.08, 0.14 + k * 0.23 + r.Range(-0.03, 0.03)), Up, 0.09, 0.016);
            // a cover over the back corner: thatch on poles, low at the wall, open to the pen. Under it, dry straw.
            var back = at - outw * (rad * 0.92); var side = outw.Perp; double wide = Math.Min(2.2, rad * 1.25), deep = r.Range(1.2, 1.45), skew = r.Range(-0.25, 0.25);
            V3 lo0 = c.On(back - side * (wide / 2), wallH + 0.08), lo1 = c.On(back + side * (wide / 2) + outw * skew, wallH + 0.02), hi1 = c.On(back + side * (wide / 2 - 0.1) + outw * (deep + skew), r.Range(1.2, 1.35)), hi0 = c.On(back - side * (wide / 2 - 0.05) + outw * deep, r.Range(1.25, 1.4));
            Pole(c, Mat.Timber, c.On(back - side * (wide / 2 - 0.2) + outw * (deep - 0.2), -0.2), hi0 + P3(side) * 0.2 - P3(outw) * 0.2 - Up * 0.08, 0.045, 0.036); Pole(c, Mat.Timber, c.On(back + side * (wide / 2 - 0.25) + outw * (deep - 0.2 + skew), -0.2), hi1 - P3(side) * 0.15 - P3(outw) * 0.2 - Up * 0.08, 0.045, 0.036);
            Pole(c, Mat.Timber, hi0 - P3(side) * 0.15 - P3(outw) * 0.18 - Up * 0.06, hi1 + P3(side) * 0.2 - P3(outw) * 0.18 - Up * 0.06, 0.035, 0.03, 0.01);
            for (int k = 0; k < 4; k++) { double t = (k + r.Range(0.2, 0.8)) / 4; Pole(c, Mat.Bark, lo0 + (lo1 - lo0) * t - P3(outw) * 0.25 - Up * 0.05, hi0 + (hi1 - hi0) * t + P3(outw) * r.Range(0.05, 0.3) - Up * 0.05, 0.024, 0.018, 0.01); }
            ThatchSheet(c, lo0 - P3(outw) * 0.15, lo1 - P3(outw) * 0.15, hi1 + P3(outw) * 0.1, hi0 + P3(outw) * 0.1, 0.13, 0.07, r.Range(0.4, 0.9));
            for (int k = 0; k < 3; k++) { double t = r.Range(0.15, 0.85), v = r.Range(0.25, 0.8); var p = lo0 + (lo1 - lo0) * t + ((hi0 + (hi1 - hi0) * t) - (lo0 + (lo1 - lo0) * t)) * v; Stone(c, p + Up * 0.17, r.Range(0.1, 0.16), 0.5, 0); }
            Heap(c, c.On(back + outw * (deep * 0.5), 0.04), 0.5, 0.16, P3(side), 1.5, 0.55); Straws(c, c.On(back + outw * (deep * 0.6), 0.05), 0.9, (int)(160 * c.Detail), 0.3, 0.15, 0.55);
            // the trough: two boards nailed in a vee between end blocks, by the gate where it can be filled over the wall
            var tp = gate - outw * 0.55 + side * (r.Chance(0.5) ? 0.75 : -0.75); var ta = Rot(side, r.Range(-0.3, 0.3));
            foreach (int sg in new[] { -1, 1 }) Flat(c, c.On(tp - ta * 0.5, 0.14) + P3(ta.Perp) * (sg * 0.07), c.On(tp + ta * 0.5, 0.15) + P3(ta.Perp) * (sg * 0.07), (P3(ta.Perp) * sg + Up * 0.9).Norm, 0.085, 0.014);
            foreach (int sg in new[] { -1, 1 }) { var saved = c.Mb.Weights; c.Mb.Weights = p => new V3(0, 0.4, 0); House.Block(c.Mb, Mat.Timber, c.On(tp + ta * (sg * 0.5), 0.1), P3(ta), Up, V3.Cross(P3(ta), Up).Norm, 0.03, 0.1, 0.13, r, 0.01); c.Mb.Weights = saved; }
            if (c.Detail >= 0.3) for (int k = 0; k < 9; k++) { double a = r.Range(0, 6.28); var p = at + new V2(Math.Cos(a), Math.Sin(a)) * (rad * 1.25 + r.Range(0.3, 0.8)); if (c.L.Dist(p) > 0.2 && (p - gate).Len > 1.3) Plants.Tuft(c.Mb, c.On(p, -0.02), r.Range(0.25, 0.5), r, 0.3 * c.Detail, c.G); }
        }

        static void BuildHens(Ctx c, Spot sp)
        {
            var r = c.R; var at = sp.At; var face = sp.Face.Norm; var side = face.Perp; int hens = 5 + r.Int(5), hollows = 3 + r.Int(3); double turn = r.Range(-0.5, 0.5); var hutAt = at - face * r.Range(0.7, 1.1) + side * r.Range(-0.5, 0.5);
            var hf = Rot(face, turn); var hs = hf.Perp; double hw = r.Range(0.55, 0.7), hd = r.Range(0.4, 0.5), floorY = r.Range(0.32, 0.42), wallH = r.Range(0.42, 0.52);
            var dust = new List<(V2 p, double rad)>(); for (int k = 0; k < hollows * 5 && dust.Count < hollows; k++) { var p = at + face * r.Range(0.3, 2.0) + side * r.Range(-2.0, 2.0); double rd = r.Range(0.26, 0.4); if ((p - hutAt).Len < 1.2 || dust.Exists(q => (q.p - p).Len < q.rad + rd + 0.15)) continue; dust.Add((p, rd)); }
            c.Anchor("hen", at + face * 0.9, face, hens); if (sp.Sub == "a") c.Anchor("cat", hutAt + hs * (hw + 0.9), hf);
            c.R = Rng.For("geo:" + c.H.Id, c.S.Seed, Purpose.Yard); r = c.R;
            Patch(c, at + face * 0.4, sp.R * 0.92, new V3(0.9, 0.1, 0.08), 0.02, 0, 1.1, Math.Atan2(side.Y, side.X), 0.012);      // scratched bare
            if (c.Detail < 0.05) return;
            foreach (var q in dust) Patch(c, q.p, q.rad, new V3(1, 0, 0), 0.05, 0.04, r.Range(1, 1.4), r.Range(0, 3), 0.006);      // dust baths: a rim thrown up, a bowl inside
            // the hut: a wattle box on four stones with a thatch lid, a hole and a board for them to walk up
            V2 H(double u, double v) => hutAt + hs * u + hf * v;
            foreach (var (u, v) in new[] { (-1.0, -1.0), (1.0, -1.0), (1.0, 1.0), (-1.0, 1.0) }) { var p = H(u * (hw - 0.06), v * (hd - 0.06)); Stone(c, c.On(p, floorY * 0.45), 0.17, 1.2, 0.1); }
            for (int k = 0; k < 4; k++) { double v = -hd + 2 * hd * k / 3.0; Flat(c, c.On(H(-hw - 0.05, v), floorY) , c.On(H(hw + 0.05, v + r.Range(-0.02, 0.02)), floorY + r.Range(-0.01, 0.01)), Up, 0.1, 0.014); }
            var box = new List<V2>(); double hole = r.Range(-0.3, 0.3);
            for (double u = hole + 0.14; u <= hw; u += 0.2) box.Add(H(u, hd)); for (double v = hd; v >= -hd; v -= 0.2) box.Add(H(hw, v)); for (double u = hw; u >= -hw; u -= 0.2) box.Add(H(u, -hd)); for (double v = -hd; v <= hd; v += 0.2) box.Add(H(-hw, v)); for (double u = -hw; u <= hole - 0.14; u += 0.2) box.Add(H(u, hd));
            Wattle(c, box, wallH, floorY);
            double ridge = floorY + wallH + r.Range(0.26, 0.36), eave = floorY + wallH - 0.06, over = 0.22;
            V3 R0 = c.On(H(-hw - over, r.Range(-0.05, 0.05)), ridge + r.Range(-0.03, 0.03)), R1 = c.On(H(hw + over, r.Range(-0.05, 0.05)), ridge + r.Range(-0.03, 0.03));
            ThatchSheet(c, c.On(H(-hw - over, hd + over), eave), c.On(H(hw + over, hd + over), eave + r.Range(-0.04, 0.04)), R1, R0, 0.09, 0.03, r.Range(0.3, 0.8));
            ThatchSheet(c, c.On(H(hw + over, -hd - over), eave), c.On(H(-hw - over, -hd - over), eave + r.Range(-0.04, 0.04)), R0, R1, 0.09, 0.03, r.Range(0.3, 0.8));
            Pole(c, Mat.Bark, R0 + Up * 0.1 - P3(hs) * 0.1, R1 + Up * 0.1 + P3(hs) * 0.1, 0.02, 0.016, 0.01);
            var rampTop = c.On(H(hole, hd + 0.02), floorY); var rampFoot = c.On(H(hole + r.Range(-0.15, 0.15), hd + r.Range(0.75, 0.95)), 0.015); Plank(c, rampFoot, rampTop, P3(hs), 0.085, 0.012);
            for (int k = 1; k < 5; k++) { var p = rampFoot + (rampTop - rampFoot) * (k / 5.0) + Up * 0.02; Pole(c, Mat.Bark, p - P3(hs) * 0.09, p + P3(hs) * 0.09, 0.008, 0.008, 0); }
            // a perch on two forked sticks, a bowl for water, grain thrown down, a nest basket in the dry under the hut
            var pa = at + face * r.Range(1.2, 1.8) + side * r.Range(-1.9, -1.2); var pd = Rot(side, r.Range(-0.5, 0.5)); double ph = r.Range(0.5, 0.75);
            Pole(c, Mat.Bark, c.On(pa, -0.15), c.On(pa, ph + 0.12), 0.024, 0.018); Pole(c, Mat.Bark, c.On(pa + pd * 1.3, -0.15), c.On(pa + pd * 1.3, ph + 0.2), 0.024, 0.018); Pole(c, Mat.Bark, c.On(pa - pd * 0.15, ph), c.On(pa + pd * 1.5, ph + 0.06), 0.018, 0.014, 0.012);
            Turned(c, Mat.Pottery, c.On(at + face * r.Range(0.2, 0.7) + side * r.Range(0.9, 1.6), 0.02), r.Range(0.75, 0.95), PotBowl);
            Turned(c, Mat.Basket, c.On(H(r.Range(-0.3, 0.3), 0), 0.01), 0.8, BasketFlat); Straws(c, c.On(H(0, 0), 0.02), 0.5, (int)(70 * c.Detail), 0.22, 0.2);
            Straws(c, c.On(at + face * 0.5, 0.025), 1.9, (int)(160 * c.Detail), 0.2, 0.08, 0.75);
            // a wattle screen on the weather side, a few stakes long
            var scr = new List<V2>(); double sa = Math.Atan2(-face.Y, -face.X) + r.Range(0.7, 1.2) * (r.Chance(0.5) ? 1 : -1), sr = sp.R * 0.82; for (double a = -0.55; a <= 0.55; a += 0.12) scr.Add(at + new V2(Math.Cos(sa + a), Math.Sin(sa + a)) * (sr * (1 + 0.06 * Math.Sin(a * 7))));
            Wattle(c, scr, r.Range(0.7, 0.9));
            if (c.Detail >= 0.3) foreach (var p in scr) if (r.Chance(0.5)) { var q = p + (p - at).Norm * r.Range(0.2, 0.5); if (c.L.Dist(q) > 0.2) Plants.Tuft(c.Mb, c.On(q, -0.02), r.Range(0.25, 0.5), r, 0.3 * c.Detail, c.G); }
        }

        /// The roof's size on the ground: a shelter stays furniture of open ground while this is under 12 square metres.
        public const double ShelterMost = 12;

        static void BuildShelter(Ctx c, Spot sp)
        {
            var r = c.R; var face = sp.Face.Norm; var side = face.Perp; double wide = r.Range(3.2, 3.6), deep = r.Range(2.6, 3.0), hFront = r.Range(2.0, 2.2), hBack = r.Range(1.3, 1.5); var at = sp.At - face * 0.3;
            int nFront = 3, nBack = 3; double tetherSide = r.Chance(0.5) ? 1 : -1, screenTo = r.Range(0.55, 0.8), yokeAt = r.Int(nFront);
            c.Anchor("ox", at, face); c.Anchor("donkey", at + face * (deep / 2 + 1.5) + side * (tetherSide * (wide / 2 + 0.4)), face * -1);
            c.H.Note = FormattableString.Invariant($"roof {wide * deep:0.0} m2");
            c.R = Rng.For("geo:" + c.H.Id, c.S.Seed, Purpose.Yard); r = c.R;
            V2 Pl(double u, double v) => at + side * u + face * v;
            Patch(c, at, Math.Max(wide, deep) * 0.62, new V3(1, 0, 0.35), 0.03, 0, wide / deep, Math.Atan2(side.Y, side.X), 0.02);
            Patch(c, at + face * (deep / 2 + 0.9), 1.9, new V3(1, 0, 0.95), 0.045, 0.01, 1.5, Math.Atan2(side.Y, side.X), 0.035);
            // posts: forked poles, none plumb; a rail in the forks front and back; rafters lying over, their ends unequal
            var front = new V3[nFront]; var backT = new V3[nBack];
            for (int k = 0; k < nFront; k++) { var p = Pl(-wide / 2 + 0.25 + (wide - 0.5) * k / (nFront - 1.0) + r.Range(-0.12, 0.12), deep / 2 - 0.25 + r.Range(-0.08, 0.08)); front[k] = c.On(p, hFront + r.Range(-0.07, 0.07)) + new V3(r.Range(-0.08, 0.08), 0, r.Range(-0.08, 0.08)); Pole(c, Mat.Timber, c.On(p, -0.3), front[k] + Up * r.Range(0.08, 0.2), 0.065, 0.048, 0.02); }
            for (int k = 0; k < nBack; k++) { var p = Pl(-wide / 2 + 0.25 + (wide - 0.5) * k / (nBack - 1.0) + r.Range(-0.12, 0.12), -deep / 2 + 0.25 + r.Range(-0.08, 0.08)); backT[k] = c.On(p, hBack + r.Range(-0.06, 0.06)) + new V3(r.Range(-0.06, 0.06), 0, r.Range(-0.06, 0.06)); Pole(c, Mat.Timber, c.On(p, -0.3), backT[k] + Up * r.Range(0.06, 0.16), 0.06, 0.045, 0.02); }
            var s3 = P3(side); var f3 = P3(face);
            Pole(c, Mat.Timber, front[0] - s3 * r.Range(0.3, 0.5), front[1], 0.045, 0.042, 0.008); Pole(c, Mat.Timber, front[1], front[2] + s3 * r.Range(0.3, 0.5), 0.042, 0.036, 0.008);
            Pole(c, Mat.Timber, backT[0] - s3 * r.Range(0.3, 0.5), backT[1], 0.042, 0.04, 0.008); Pole(c, Mat.Timber, backT[1], backT[2] + s3 * r.Range(0.3, 0.5), 0.04, 0.034, 0.008);
            V3 FrontAt(double t) => t < 0.5 ? front[0] + (front[1] - front[0]) * (t * 2) : front[1] + (front[2] - front[1]) * (t * 2 - 1);
            V3 BackAt(double t) => t < 0.5 ? backT[0] + (backT[1] - backT[0]) * (t * 2) : backT[1] + (backT[2] - backT[1]) * (t * 2 - 1);
            int rafters = c.Detail >= 0.3 ? 6 + r.Int(2) : 4;
            for (int k = 0; k < rafters; k++) { double t = (k + r.Range(-0.2, 0.2)) / (rafters - 1.0); t = Math.Max(-0.04, Math.Min(1.04, t)); var lo = BackAt(t); var hi = FrontAt(t); var d = (hi - lo).Norm; Pole(c, Mat.Bark, lo - d * r.Range(0.25, 0.5) + Up * 0.06, hi + d * r.Range(0.2, 0.55) + Up * 0.06, 0.032, 0.024, 0.008); }
            // the thatch: laid thick on the rafters, sagging between them, held down by poles and stones
            var dr = (FrontAt(0.5) - BackAt(0.5)).Norm; double ovr = 0.12;
            V3 a = BackAt(0) - s3 * ovr - dr * 0.3 + Up * 0.1, b = BackAt(1) + s3 * ovr - dr * 0.3 + Up * 0.1, d2 = FrontAt(1) + s3 * ovr + dr * 0.25 + Up * 0.1, e = FrontAt(0) - s3 * ovr + dr * 0.25 + Up * 0.1;
            ThatchSheet(c, a, b, d2, e, 0.24, 0.12, r.Range(0.45, 0.85));
            for (int k = 0; k < 2; k++) { double v = 0.3 + 0.38 * k + r.Range(-0.05, 0.05); var p0 = a + (e - a) * v + Up * 0.2; var p1 = b + (d2 - b) * (v + r.Range(-0.06, 0.06)) + Up * 0.2; Pole(c, Mat.Bark, p0 - s3 * 0.2, p1 + s3 * 0.25, 0.026, 0.02, 0.006); foreach (double t in new[] { 0.15, 0.55, 0.9 }) if (r.Chance(0.7)) Stone(c, p0 + (p1 - p0) * (t + r.Range(-0.08, 0.08)) + Up * 0.05 - dr * 0.12, r.Range(0.1, 0.16), 0.5, 0); }
            // a wattle screen across part of the back and a hurdle leant on the weather side; the front and the other side stand open
            var scr = new List<V2>(); double sgn = -tetherSide; for (double t = 0; t <= screenTo; t += 0.08) scr.Add(Pl(sgn * (wide / 2 - 0.1 - t * (wide - 0.2)), -deep / 2 + 0.12 + 0.08 * Math.Sin(t * 9))); Wattle(c, scr, hBack - 0.18);
            Hurdle(c, c.On(Pl(sgn * (wide / 2 + 0.05), -deep / 2 + 0.2), 0.03), c.On(Pl(sgn * (wide / 2 + 0.12), -deep / 2 + 0.2 + r.Range(1.6, 1.9)), 0.03), r.Range(1.0, 1.15), sgn * r.Range(-0.2, -0.1));
            // inside: a manger with hay at the back, deep bedding; outside: a tether post with its rope, the trough, a yoke hung up
            Rack(c, Pl(-sgn * r.Range(0.2, 0.7), -deep / 2 + 0.85), Rot(side, r.Range(-0.12, 0.12)), r.Range(1.4, 1.8));
            Straws(c, c.On(at, 0.035), Math.Min(wide, deep) * 0.5, (int)(420 * c.Detail), 0.4, 0.2, 0.7); Heap(c, c.On(Pl(sgn * 0.8, -0.2), 0.03), 0.55, 0.14, s3, 1.4, 0.6);
            var tp = Pl(tetherSide * (wide / 2 + 0.5), deep / 2 + 1.1); var tt = c.On(tp, r.Range(1.05, 1.25)) + new V3(r.Range(-0.06, 0.06), 0, r.Range(-0.06, 0.06)); Pole(c, Mat.Timber, c.On(tp, -0.3), tt, 0.055, 0.045, 0.015);
            if (c.Detail >= 0.3) { Coil(c, tt - Up * 0.25 + f3 * 0.06, f3, 0.13, 3); Rope(c, tt - Up * 0.2, c.On(tp + face * 0.9 + side * 0.3, 0.03), 0.12); }
            Trough(c, Pl(-tetherSide * (wide / 2 + r.Range(0.7, 1.0)), deep / 2 + r.Range(0.2, 0.8)), Rot(face, r.Range(-0.3, 0.3)));
            if (c.Detail >= 0.3)
            {
                var hang = front[(int)yokeAt] - Up * 0.45 + f3 * 0.09; var pts = new List<V3>(); var rads = new List<double>();
                for (int q = 0; q <= 8; q++) { double t = q / 8.0 - 0.5; pts.Add(hang + s3 * (t * 1.15) - Up * (0.16 * Math.Cos(t * 2 * Math.PI) + 0.05 * t) + f3 * (0.02 * Math.Sin(t * 5))); rads.Add(0.04 - 0.012 * Math.Abs(t) * 2); }
                Rod(c, Mat.Timber, pts, rads, 6); Rope(c, front[(int)yokeAt] - Up * 0.1, hang - Up * 0.0, 0.03, 0.009);
            }
            for (int k = 0; k < (int)(12 * Math.Min(1, c.Detail * 1.5)); k++) { var p = Pl(r.Range(-wide / 2 - 0.9, wide / 2 + 0.9), -deep / 2 - r.Range(0.25, 0.9)); if (c.L.Dist(p) > 0.2) Plants.Tuft(c.Mb, c.On(p, -0.02), r.Range(0.3, 0.6), r, 0.3 * c.Detail, c.G); }
        }

        // ------------------------------------------------------------------ the market
        /// A cloth tied by its four corners: it hangs in scallops between the ties and bellies in the middle; the hem is rolled.
        /// A cloth as one smooth sheet from a grid of points, its face the way `want` points.
        static void Sheet(Part part, V3[,] g, V3 w, V3 want)
        {
            int nu = g.GetLength(0), nv = g.GetLength(1), i0 = part.P.Count; double su = 0; var uv = new V2[nu, nv];
            for (int i = 0; i < nu; i++) { if (i > 0) su += (g[i, nv / 2] - g[i - 1, nv / 2]).Len; double sv = 0; for (int j = 0; j < nv; j++) { if (j > 0) sv += (g[i, j] - g[i, j - 1]).Len; uv[i, j] = new V2(su, sv); } }
            for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++)
                {
                    var n = V3.Cross(g[Math.Min(nu - 1, i + 1), j] - g[Math.Max(0, i - 1), j], g[i, Math.Min(nv - 1, j + 1)] - g[i, Math.Max(0, j - 1)]); n = n.Len < 1e-12 ? want.Norm : n.Norm; if (V3.Dot(n, want) < 0) n = n * -1;
                    part.P.Add(g[i, j]); part.N.Add(n); part.UV.Add(uv[i, j]); part.W.Add(w);
                }
            for (int i = 0; i + 1 < nu; i++) for (int j = 0; j + 1 < nv; j++) { int a = i0 + i * nv + j, b = a + nv, d = b + 1, e = a + 1; TriTo(part, a, b, d, want); TriTo(part, a, d, e, want); }
        }

        /// A folded cloth lying: soft rounded fold at the front, layers showing at the side, corners never square.
        static void Folded(Ctx c, V3 at, V3 ax, double hx, double hz, double thick, V3 dye)
        {
            var r = c.R; var az = V3.Cross(ax, Up).Norm; int layers = c.Detail >= 0.75 ? 2 + r.Int(2) : 1; double limp = r.Range(0.10, 0.24), lp = r.Range(0, 6.28); double lt = thick / layers;
            for (int l = 0; l < layers; l++)
            {
                double ox = r.Range(-0.016, 0.016), oz = r.Range(-0.012, 0.012), kx = r.Range(0.9, 1.0), ph = r.Range(0, 6.28); const int A = 20; var g = new V3[A + 1, 5];
                for (int a = 0; a <= A; a++)
                {   // a rounded square, closed over the top
                    double th = 2 * Math.PI * a / A, cs = Math.Cos(th), sn = Math.Sin(th), k = Math.Pow(Math.Pow(Math.Abs(cs), 4.5) + Math.Pow(Math.Abs(sn), 4.5), -1 / 4.5), wob = 1 + 0.035 * Math.Sin(3 * th + ph) + 0.02 * Math.Sin(5 * th + 2 * ph);
                    V3 P(double s, double y) => at + ax * (cs * k * hx * kx * wob * s + ox) + az * (sn * k * hz * wob * s + oz) + Up * (lt * (l + y) * (1 - limp * s * s * (0.6 + 0.4 * Math.Sin(2 * th + lp))));   // the edges sag, no two alike
                    g[a, 0] = P(0.955, 0.03); g[a, 1] = P(1, 0.5); g[a, 2] = P(0.955, 0.94); g[a, 3] = P(0.6, 1.02 + 0.08 * Math.Sin(2 * th + ph)); g[a, 4] = P(0.0, 1.05);
                }
                var part = c.Mb.Of(Mat.Linen); int i0 = part.P.Count;
                for (int a = 0; a <= A; a++) for (int b = 0; b < 5; b++) { double th = 2 * Math.PI * a / A; var o = (ax * Math.Cos(th) + az * Math.Sin(th)).Norm; part.P.Add(g[a, b]); part.N.Add(b == 0 ? (o - Up * 0.6).Norm : b == 1 ? o : b == 2 ? (o + Up).Norm : Up); var d = g[a, b] - at; part.UV.Add(b >= 2 ? new V2(V3.Dot(d, ax), V3.Dot(d, az)) : new V2(a * 0.05, b * lt)); part.W.Add(dye); }
                for (int a = 0; a < A; a++) for (int b = 0; b < 4; b++) { int p0 = i0 + a * 5 + b, p1 = p0 + 5; var want = part.N[p0] + part.N[p1 + 1]; if (b < 3) TriTo(part, p0, p1, p1 + 1, want); else TriTo(part, p0, p1, p1 + 1, want); if (b < 3) TriTo(part, p0, p1 + 1, p0 + 1, want); }
            }
        }

        /// What a cloth was dyed with, as the linen material reads it: madder, weld, woad; most are faint, some never dyed.
        static V3 Dye(Rng r) { double k = r.Range(0.35, 0.85), p = r.Next(); return p < 0.3 ? new V3(k, 0, 0) : p < 0.52 ? new V3(0, k, 0) : p < 0.74 ? new V3(0, 0, k) : p < 0.84 ? new V3(k * 0.5, k * 0.6, 0) : new V3(0, 0, 0); }
        static void Cloth(Ctx c, V3 t0, V3 t1, V3 t2, V3 t3, double sagE, double sagC, bool topHeld = false)
        {
            var r = c.R; int nu = c.Detail >= 0.75 ? 16 : c.Detail >= 0.3 ? 10 : 6, nv = c.Detail >= 0.75 ? 12 : c.Detail >= 0.3 ? 8 : 5; double ph = r.Range(0, 6.28);
            var grid = new V3[nu + 1, nv + 1]; var wn = new ValueNoise(r.NextU()); var cn = V3.Cross(t1 - t0, t3 - t0).Norm; double f1 = r.Range(15, 24), f2 = r.Range(7, 12);
            for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++)
                {
                    double u = (double)i / nu, v = (double)j / nv, a = Math.Pow(4 * u * (1 - u), 0.8), b = Math.Pow(4 * v * (1 - v), 0.8);
                    double held = topHeld ? 1 - Sm((v - 0.7) / 0.3) : 1; if (topHeld) b = Math.Pow(Math.Min(1, 2.2 * v), 0.8);
                    double uu = u + (0.5 - u) * 0.22 * b * (1 - a) * held, vv = v + (0.5 - v) * 0.22 * a * (1 - b) * held;
                    var lo = t0 + (t1 - t0) * uu; var hi = t3 + (t2 - t3) * uu; var p = lo + (hi - lo) * vv;
                    double drop = sagE * (a + b - a * b) + (sagC - sagE) * a * b, wr = 0.014 * Math.Sin(u * 21 + v * 7 + ph) * a + 0.01 * Math.Sin(v * 27 - u * 11 + ph * 2) * b + 0.05 * (wn.At(u * 3, v * 3) - 0.5) * a * b;
                    double fold = (0.022 * Math.Sin(u * f1 + ph + 2 * wn.At(u * 2, v * 2 + 5)) + 0.03 * Math.Sin(u * f2 - ph)) * (topHeld ? 0.4 + 0.6 * (1 - v) : a * b * 0.6);
                    grid[i, j] = p - Up * ((drop + wr) * held) + cn * fold;
                }
            var dye = Dye(r);
            Sheet(c.Mb.Of(Mat.Linen), grid, dye, Up);
            if (c.Detail < 0.3) return;
            var hem = new List<V3>(); var hr = new List<double>();
            for (int i = 0; i <= nu; i++) hem.Add(grid[i, 0]); for (int j = 1; j <= nv; j++) hem.Add(grid[nu, j]); for (int i = nu - 1; i >= 0; i--) hem.Add(grid[i, nv]); for (int j = nv - 1; j >= 0; j--) hem.Add(grid[0, j]);
            for (int q = 0; q < hem.Count; q++) { hem[q] = hem[q] - Up * r.Range(0, 0.01); hr.Add(r.Range(0.005, 0.009)); }
            Rod(c, Mat.Linen, hem, hr, 4, false);
        }

        /// A pole set in the ground with stones wedged at its foot; returns where a cloth would be tied to it.
        static V3 Stake(Ctx c, V2 at, double h, double lean = 0.07, double thick = 0.034)
        {
            var r = c.R; var g = c.On(at); var top = g + Up * h + new V3(r.Range(-lean, lean), 0, r.Range(-lean, lean)); Pole(c, Mat.Timber, g - Up * 0.25, top + (top - g).Norm * r.Range(0.1, 0.22), thick, thick * 0.7, 0.025);
            for (int q = 0; q < 2 + r.Int(2); q++) { double a = r.Range(0, 6.28); Stone(c, c.On(at + new V2(Math.Cos(a), Math.Sin(a)) * r.Range(0.08, 0.15), 0.01), r.Range(0.05, 0.1), 0.6, 0.3); }
            return top;
        }
        static void Tie(Ctx c, V3 at, double thick) { if (c.Detail >= 0.3) Rod(c, Mat.Basket, new List<V3> { at - Up * 0.03, at + Up * 0.03 }, new List<double> { thick, thick }, 5, false); }

        /// A three-legged stool: a slab of trunk on splayed sticks.
        static void Stool(Ctx c, V2 at)
        {
            var r = c.R; double h = r.Range(0.26, 0.34), a0 = r.Range(0, 6.28); var top = c.On(at, h);
            for (int k = 0; k < 3; k++) { double a = a0 + k * 2.094 + r.Range(-0.2, 0.2); var d = new V2(Math.Cos(a), Math.Sin(a)); Pole(c, Mat.Timber, c.On(at + d * 0.2, -0.02), top + P3(d) * 0.07 - Up * 0.02, 0.022, 0.018, 0.01); }
            Rod(c, Mat.Timber, new List<V3> { top - Up * 0.03, top + Up * 0.025 + new V3(r.Range(-0.01, 0.01), 0, r.Range(-0.01, 0.01)) }, new List<double> { r.Range(0.15, 0.18), r.Range(0.14, 0.17) }, c.Detail >= 0.5 ? 9 : 6);
        }

        /// A board on two crossed-pole trestles, or laid on what is given; returns the height of its top.
        static double Board(Ctx c, V2 at, V2 along, double len, double depth, double h, bool trestles = true)
        {
            var r = c.R; var a3 = P3(along); var o = along.Perp; var o3 = P3(o); int planks = 2 + (depth > 0.5 ? 1 : 0); double pd = depth / planks;
            for (int q = 0; q < planks; q++)
            {
                double off = (q - (planks - 1) / 2.0) * pd, skew = r.Range(-0.02, 0.02), l2 = len / 2 * r.Range(0.93, 1.04);
                Flat(c, c.On(at - along * l2 + o * (off - skew), h + r.Range(-0.006, 0.006)), c.On(at + along * l2 + o * (off + skew), h + r.Range(-0.006, 0.006)), Up, pd / 2 - r.Range(0.004, 0.01), 0.018);
            }
            if (trestles) foreach (int sg in new[] { -1, 1 })
                {
                    var m = at + along * (sg * len * r.Range(0.33, 0.4));
                    Pole(c, Mat.Timber, c.Foot(m + o * (depth * 0.55), -0.05), c.On(m - o * (depth * 0.3) + along * r.Range(-0.04, 0.04), h - 0.03), 0.026, 0.022, 0.012); Pole(c, Mat.Timber, c.Foot(m - o * (depth * 0.55), -0.05), c.On(m + o * (depth * 0.3) + along * r.Range(-0.04, 0.04), h - 0.03), 0.026, 0.022, 0.012);
                    Pole(c, Mat.Timber, c.On(m - o * (depth * 0.42), h - 0.05), c.On(m + o * (depth * 0.42), h - 0.05), 0.02, 0.02, 0.004);
                }
            return h + 0.02;
        }

        /// A pier of flat stones laid dry, each a little askew on the last.
        static double Pier(Ctx c, V2 at, double h)
        {
            var r = c.R; double y = 0; var saved = c.Mb.Weights; var b = c.On(at); double turn = r.Range(0, 3.14);
            for (int course = 0; y < h - 0.02; course++)
            {   // two or three broken stones to a course, turned a quarter over the last, small chips in the joints
                double t = Math.Min(r.Range(0.035, 0.075), (h - y) / 2 + 0.004), w = r.Range(0.19, 0.24), dp = r.Range(0.14, 0.18); turn += Math.PI / 2 + r.Range(-0.2, 0.2); var ax = P3(Rot(new V2(1, 0), turn)); var az = V3.Cross(ax, Up).Norm; double split = r.Range(-0.35, 0.35) * w;
                foreach (var (a0, a1) in r.Chance(0.75) ? new[] { (-w, split), (split, w) } : new[] { (-w, w) })
                    Hewn(c, b + Up * (y + t) + ax * ((a0 + a1) / 2 + r.Range(-0.012, 0.012)) + az * r.Range(-0.02, 0.02), ax, az, (Up + ax * r.Range(-0.05, 0.05)).Norm, (a1 - a0) / 2 + 0.003, dp * 1.25, t + 0.004, course);
                y += t * 2;
            }
            c.Mb.Weights = saved; return y;
        }

        /// Fish laid head to tail: grey spindles with a fin of a tail.
        static void Fish(Ctx c, V3 at, V2 along, int n, double spread)
        {
            var r = c.R; var part = c.Mb.Of(Mat.Timber);
            for (int k = 0; k < n; k++)
            {
                var d = Rot(along, r.Range(-0.5, 0.5) + (r.Chance(0.5) ? Math.PI : 0)); var d3 = P3(d); var o3 = P3(d.Perp); double len = r.Range(0.1, 0.16);
                var p = at + new V3(r.Range(-spread, spread), 0.012 + 0.012 * (k % 3), r.Range(-spread, spread));
                Blob(c, Mat.Timber, p, d3, Up, o3, len, len * 0.16, len * 0.24, 6, 3, 0.05, new V3(0, 0, 0), true);
                int i0 = part.P.Count; var tail = p - d3 * (len * 0.92); foreach (var q in new[] { tail, tail - d3 * (len * 0.3) + o3 * (len * 0.2), tail - d3 * (len * 0.3) - o3 * (len * 0.2) }) { part.P.Add(q); part.N.Add(Up); part.UV.Add(new V2(0.3, 0.6)); part.W.Add(new V3(0, 0, 0)); }
                UpTri(part, i0, i0 + 1, i0 + 2);
            }
        }

        /// What gathers behind and beside anyone who sells: sacks slumped together, baskets with something in them, kindling
        /// in a bundle, a jar, a rolled mat.
        static void Clutter(Ctx c, V2 at, V2 face, int many)
        {
            var saved = c.R; var r = Rng.For(FormattableString.Invariant($"clutter:{at.X:0.0},{at.Y:0.0}"), c.S.Seed, Purpose.Props); c.R = r; var side = face.Perp; double a = r.Range(0.35, 0.8) * (r.Chance(0.5) ? 1 : -1);
            for (int k = 0; k < many; k++)
            {
                var way = Rot(face * -1, a); a += Math.Sign(a) * r.Range(0.35, 0.6); var p = at + way * r.Range(1.25, 1.7); if (!OffWalls(c, p, 0.4)) continue; double pick = r.Next();
                if (pick < 0.32)
                    for (int q = 0, m = 1 + r.Int(3); q < m; q++)
                    {   // a filled sack: broad at the foot, gathered and tied at the neck
                        var p2 = p + Rot(way, 1.57) * (q * 0.36 - 0.2) + way * r.Range(-0.1, 0.1); double hh = r.Range(0.2, 0.27); var ax = P3(Rot(way, r.Range(0, 3))); var tilt = (Up + ax * r.Range(-0.25, 0.25)).Norm; var tint = r.Chance(0.5) ? new V3(0.12, 0.2, 0) : new V3(0, 0, 0.12);
                        Blob(c, Mat.Linen, c.On(p2, hh * 0.92), ax, tilt, V3.Cross(ax, tilt).Norm, r.Range(0.19, 0.24), hh, r.Range(0.16, 0.2), 11, 7, 0.16, tint, false, 0.6); var neck = c.On(p2, hh * 1.75) + tilt * 0.02;
                        Rod(c, Mat.Linen, new List<V3> { neck, neck + tilt * 0.05, neck + tilt * 0.12 + ax * 0.02 }, new List<double> { 0.06, 0.028, 0.055 }, 8); Rod(c, Mat.Basket, new List<V3> { neck + tilt * 0.04, neck + tilt * 0.06 }, new List<double> { 0.034, 0.034 }, 7, false);
                    }
                else if (pick < 0.68)
                    for (int q = 0, m = 1 + r.Int(2); q < m; q++)
                    {   // a basket of roots or fruit, heaped
                        var p2 = p + Rot(way, 1.57) * (q * 0.62); double kq = r.Range(0.9, 1.15); Turned(c, Mat.Basket, c.On(p2, 0.0), kq, BasketTall); double rad = r.Range(0.028, 0.05); var kind = r.Chance(0.5) ? Mat.Pottery : Mat.Basket; int cnt = (int)(26 * Math.Min(1, c.Detail * 1.4));
                        for (int z = 0; z < cnt; z++) { double an = r.Range(0, 6.28), dd = 0.17 * kq * Math.Sqrt(r.Next()), rr = rad * r.Range(0.8, 1.15); Blob(c, kind, c.On(p2 + new V2(Math.Cos(an), Math.Sin(an)) * dd, 0.31 * kq + 0.09 * (1 - dd / (0.17 * kq)) + r.Range(-0.01, 0.02)), new V3(1, 0, 0), Up, new V3(0, 0, 1), rr, rr * r.Range(0.75, 0.95), rr, 6, 4, 0.08, new V3(0, r.Range(0, 0.4), 0), true); }
                    }
                else if (pick < 0.86)
                {   // kindling tied in a bundle, lying
                    var ax = Rot(way, r.Range(0.9, 2.2)); var o = ax.Perp;
                    for (int q = 0; q < (int)(18 * Math.Min(1, c.Detail * 1.4)); q++) { double x = r.Range(-0.13, 0.13), y = 0.02 + r.Range(0, 0.2) * (1 - Math.Abs(x) / 0.16), L = r.Range(0.35, 0.5); Pole(c, Mat.Bark, c.On(p - ax * L + o * (x + r.Range(-0.03, 0.03)), y), c.On(p + ax * L + o * (x + r.Range(-0.03, 0.03)), y + r.Range(-0.01, 0.03)), r.Range(0.009, 0.017), r.Range(0.006, 0.012), 0.02); }
                }
                else Turned(c, Mat.Pottery, c.On(p, 0.0), r.Range(1.5, 2.0), PotCrock);
            }
            c.R = saved;
        }

        static void BuildMarket(Ctx c, Spot sp)
        {
            var r = c.R; int n = sp.Pitches.Count;
            // no two pitches alike; one or two stand empty today
            var goods = new List<string> { "piers", "mat", "cart", "tripod", "bread" }; var empty = new List<string> { r.Chance(0.5) ? "bare" : "left" };
            void Shuffle(List<string> l) { for (int i = l.Count - 1; i > 0; i--) { int j = r.Int(i + 1); var t = l[i]; l[i] = l[j]; l[j] = t; } }
            Shuffle(goods); goods.Insert(0, "awning"); goods.Insert(1, "cloths"); goods.Add("awning"); int ne = n >= 5 ? 1 : 0; var kinds = goods.GetRange(0, Math.Min(goods.Count, n - ne)); if (ne > 0) kinds.Add(empty[0]);
            while (kinds.Count < n) kinds.Add("mat");
            // the cloths go up where most is seen of them: anywhere, but never two of a kind side by side at the front of the list
            Shuffle(kinds);
            c.H.Note = string.Join(" ", kinds);
            { var saved = c.R; c.R = Rng.For("geo:" + c.H.Id, c.S.Seed, Purpose.Props); Patch(c, sp.At, sp.R * 0.72, new V3(0.85, 0.15, 0.1), 0.02, 0, c.R.Range(1.0, 1.3), c.R.Range(0, 3), 0.012, p => OffWalls(c, p)); c.R = saved; }
            for (int k = 0; k < n && k < kinds.Count; k++)
            {
                var (at, face) = sp.Pitches[k]; var pr = Rng.For("pitch:" + c.H.Id, c.S.Seed, Purpose.Props, k); c.R = pr; var side = face.Perp;
                if (kinds[k] == "cart") c.Anchor("dog", at - face * 0.4 + side * 1.5, face); if (kinds[k] == "piers" || (kinds[k] == "left" && !kinds.Contains("piers"))) c.Anchor("cat", at + side * 0.8, face);
                c.R = Rng.For("geo:pitch:" + c.H.Id, c.S.Seed, Purpose.Props, k); pr = c.R;
                // where people stand, the ground is trodden bare
                Patch(c, at + face * pr.Range(0.2, 0.9) + side * pr.Range(-0.5, 0.5), pr.Range(1.3, 2.2), new V3(1, 0, 0.12), 0.03, 0, pr.Range(1.0, 1.6), pr.Range(0, 3.1), 0.012, p => OffWalls(c, p));
                if (c.Detail < 0.05) continue;
                V2 Pl(double u, double v) => at + side * u + face * v;
                if (kinds[k] != "bare" && kinds[k] != "left" && c.Detail >= 0.12) Clutter(c, at, face, 2 + pr.Int(3));
                switch (kinds[k])
                {
                    case "awning":
                        {   // a cloth on three poles and a rope to a stone: it slopes to its low corner and holds last night's rain in its belly
                            double w = pr.Range(2.3, 2.8), d = pr.Range(1.9, 2.2), low = pr.Chance(0.5) ? 1 : -1;
                            var t0 = Stake(c, Pl(-w / 2, d / 2), pr.Range(1.85, 2.0)); var t1 = Stake(c, Pl(w / 2, d / 2), pr.Range(1.9, 2.1)); var t2 = Stake(c, Pl(low * w / 2, -d / 2), pr.Range(2.15, 2.4));
                            var peg = Pl(-low * (w / 2 + pr.Range(0.9, 1.3)), -d / 2 - pr.Range(0.6, 1.0)); var corner = c.On(Pl(-low * w / 2, -d / 2), pr.Range(1.45, 1.7));
                            Rope(c, corner, c.On(peg, 0.06), 0.05); Stone(c, c.On(peg, 0.05), 0.17, 0.6, 0.25); Pole(c, Mat.Timber, c.On(peg, -0.15), c.On(peg, 0.22) + P3(side) * (-low * 0.1), 0.022, 0.018, 0);
                            var ties = low > 0 ? new[] { t0, t1, t2, corner } : new[] { t0, t1, corner, t2 }; var mid = (ties[0] + ties[1] + ties[2] + ties[3]) * 0.25; var cl = new V3[4];
                            for (int q = 0; q < 4; q++) { cl[q] = ties[q] + (mid - ties[q]).Norm * pr.Range(0.1, 0.2) - Up * 0.02; Rope(c, cl[q], ties[q], 0.004, 0.005, Mat.Linen); if (ties[q].Y > corner.Y + 0.05 || q != (low > 0 ? 3 : 2)) Tie(c, ties[q], 0.036); }
                            Cloth(c, cl[0], cl[1], cl[2], cl[3], pr.Range(0.2, 0.3), pr.Range(0.5, 0.68));
                            // fish on a board, in flat baskets with wet leaves; one basket still on the ground
                            c.Level = c.Highest(at, side, 0.8) + pr.Range(-0.02, 0.01); double top = Board(c, Pl(pr.Range(-0.2, 0.2), 0.05), Rot(side, pr.Range(-0.12, 0.12)), pr.Range(1.3, 1.6), 0.6, pr.Range(0.62, 0.72));
                            for (int q = 0; q < 2 + pr.Int(2); q++) { var p = Pl(-0.45 + q * pr.Range(0.42, 0.5), 0.05 + pr.Range(-0.08, 0.08)); double kq = pr.Range(0.72, 0.9); Turned(c, Mat.Basket, c.On(p, top), kq, BasketFlat); Fish(c, c.On(p, top + 0.07 * kq), side, (int)((7 + pr.Int(6)) * Math.Min(1, c.Detail * 1.4)), 0.11 * kq); }
                            c.Level = null;
                            { var p = Pl(pr.Range(0.8, 1.1), pr.Range(0.5, 0.9)); Turned(c, Mat.Basket, c.On(p, 0.005), 1.0, BasketTall); Fish(c, c.On(p, 0.3), face, (int)(8 * Math.Min(1, c.Detail * 1.4)), 0.1); }
                            Stool(c, Pl(pr.Range(-0.3, 0.3), -0.75));
                            break;
                        }
                    case "piers":
                        {   // boards on two piers of stone: pots for sale, the big ones stood on the ground
                            double span = pr.Range(1.4, 1.8); var along = Rot(side, pr.Range(-0.2, 0.2)); double lv = c.Highest(at, along, span / 2), hw = pr.Range(0.5, 0.6); foreach (int sg in new[] { -1, 1 }) { var pp = at + along * (sg * span / 2); Pier(c, pp, lv + hw - c.G(pp)); } c.Level = lv;
                            double top = Board(c, at, along, span + pr.Range(0.35, 0.55), 0.5, hw + 0.015, false);
                            for (double u = -span / 2 - 0.05; u < span / 2 + 0.1; u += pr.Range(0.26, 0.4))
                            {
                                var p = at + along * u + along.Perp * pr.Range(-0.1, 0.1); double pick = pr.Next(), kq = pr.Range(0.7, 0.95);
                                if (pick < 0.4) Turned(c, Mat.Pottery, c.On(p, top), kq, PotRound); else if (pick < 0.7) Turned(c, Mat.Pottery, c.On(p, top), kq, PotJug);
                                else for (int q = 0, m = 2 + pr.Int(3); q < m; q++) Turned(c, Mat.Pottery, c.On(p, top + q * 0.045 * kq), kq * (1 - 0.03 * q), PotBowl, 0.04, 0.02);      // bowls in a stack
                            }
                            c.Level = null;
                            for (int q = 0, m = 2 + pr.Int(2); q < m; q++) { var p = Pl(pr.Range(-1.2, 1.2), pr.Range(0.5, 0.95)); if (q == 0 && c.Detail >= 0.9) Props.Jar(c.Mb, c.On(p, 0.0), pr.Range(0.7, 0.85), pr); else Turned(c, Mat.Pottery, c.On(p, 0.0), pr.Range(1.3, 1.7), q % 2 == 0 ? PotCrock : PotRound); }
                            Straws(c, c.On(at + face * 0.5, 0.03), 1.1, (int)(90 * c.Detail), 0.25, 0.1, 0.8);      // the packing straw
                            break;
                        }
                    case "mat":
                        {   // onions and greens laid out on a rush mat on the ground, a stool behind
                            double w = pr.Range(1.5, 1.9), d = pr.Range(1.0, 1.25); var ma = Rot(side, pr.Range(-0.3, 0.3)); var mo = ma.Perp; int mu = c.Detail >= 0.5 ? 10 : 5, mv = c.Detail >= 0.5 ? 7 : 4;
                            var g = new V3[mu + 1, mv + 1]; var wts = new V3[mu + 1, mv + 1]; var uv = new V2[mu + 1, mv + 1]; var mz = new ValueNoise(pr.NextU()); double curl = pr.Range(0.04, 0.1);
                            for (int i = 0; i <= mu; i++) for (int j = 0; j <= mv; j++)
                                {
                                    double u = (double)i / mu, v = (double)j / mv; var p = at + ma * ((u - 0.5) * w + 0.03 * Math.Sin(v * 7)) + mo * ((v - 0.5) * d + 0.03 * Math.Sin(u * 5));
                                    double edge = Math.Max(Math.Abs(u - 0.5), Math.Abs(v - 0.5)) * 2; g[i, j] = c.On(p, 0.03 + 0.012 * mz.At(u * 4, v * 4) + curl * Math.Pow(Math.Max(0, u + v - 1.55), 2) * 6 * (edge > 0.8 ? 1 : 0.4)); wts[i, j] = new V3(0, 0, 0); uv[i, j] = new V2(u * w * 0.35, v * d * 0.28);
                                }
                            Skin(c.Mb.Of(Mat.Basket), g, wts, null, uv);
                            var heap = at + ma * (-w * 0.2) + mo * pr.Range(-0.1, 0.1); int no = (int)((34 + pr.Int(16)) * Math.Min(1, c.Detail * 1.3));
                            for (int q = 0; q < no; q++) { double a = pr.Range(0, 6.28), dd = 0.3 * Math.Sqrt(pr.Next()), rad = pr.Range(0.03, 0.045); var p = heap + new V2(Math.Cos(a), Math.Sin(a)) * dd; Blob(c, Mat.Pottery, c.On(p, 0.05 + rad + 0.13 * (1 - dd / 0.3) * pr.Next()), new V3(1, 0, 0), Up, new V3(0, 0, 1), rad, rad * 0.88, rad, 6, 4, 0.08, new V3(0, 0.15, 0), true); }
                            var herbP = c.Mb.Of(Overgrowth.Herb);
                            for (int b = 0; b < 3 + pr.Int(3); b++)
                            {   // bunches of greens, tied
                                var p = at + ma * (w * pr.Range(0.05, 0.4)) + mo * (d * pr.Range(-0.35, 0.35)); double a0 = pr.Range(0, 6.28); var dir0 = new V3(Math.Cos(a0), 0.12, Math.Sin(a0)).Norm; var b3 = c.On(p, 0.07);
                                for (int q = 0; q < (int)(12 * Math.Min(1, c.Detail * 1.4)); q++) { var dir = (dir0 + new V3(pr.Range(-0.4, 0.4), pr.Range(-0.05, 0.3), pr.Range(-0.4, 0.4))).Norm; Leaf(herbP, b3 + new V3(pr.Range(-0.03, 0.03), pr.Range(0, 0.04), pr.Range(-0.03, 0.03)), dir, V3.Cross(dir, Up).Norm, pr.Range(0.25, 0.38), pr.Range(0.08, 0.13), new V3(pr.Next(), 0.15, 0.6 + 0.4 * pr.Next())); }
                            }
                            Stool(c, at - mo * (d / 2 + 0.45) + ma * pr.Range(-0.3, 0.3)); Turned(c, Mat.Basket, c.On(at + ma * (w / 2 + 0.35) + mo * pr.Range(-0.2, 0.2), 0.005), pr.Range(0.9, 1.1), BasketTall);
                            break;
                        }
                    case "cart":
                        {   // a hand-cart let down on its shafts, fleeces heaped in it, a sack beside
                            var ca = Rot(face, pr.Range(0.9, 2.2)); var co = ca.Perp; var a3 = P3(ca); var o3 = P3(co); double wr = pr.Range(0.36, 0.42), half = pr.Range(0.42, 0.48), bedL = pr.Range(1.15, 1.35), tip = pr.Range(0.1, 0.16);
                            var axle = c.On(at, wr + 0.01); var fwd = (a3 * Math.Cos(tip) - Up * Math.Sin(tip)).Norm; var upb = V3.Cross(o3, fwd).Norm; if (upb.Y < 0) upb = upb * -1;
                            foreach (int sg in new[] { -1, 1 })
                            {
                                var hub = axle + o3 * (sg * (half + 0.07)); var wob = (o3 + a3 * pr.Range(-0.06, 0.06) + Up * pr.Range(-0.05, 0.05)).Norm;      // solid wheels of pegged boards, neither quite upright
                                Wheel(c, hub, wob, wr, 0.055); Rod(c, Mat.Timber, new List<V3> { hub - wob * 0.07, hub + wob * 0.09 }, new List<double> { 0.07, 0.055 }, 7);
                                var w1 = V3.Cross(wob, Up).Norm; var w2 = V3.Cross(w1, wob).Norm; double ta = pr.Range(0, 3.1); var bd = w1 * Math.Cos(ta) + w2 * Math.Sin(ta); var bp = V3.Cross(bd, wob).Norm;      // two battens pegged across the boards
                                foreach (int e in new[] { -1, 1 }) Flat(c, hub + wob * (sg * 0.04) + bp * (e * wr * 0.42) - bd * (wr * 0.8), hub + wob * (sg * 0.04) + bp * (e * wr * 0.42) + bd * (wr * 0.8), wob, 0.035, 0.012);
                            }
                            Pole(c, Mat.Timber, axle - o3 * (half + 0.16), axle + o3 * (half + 0.16), 0.035, 0.035, 0);
                            var bed = axle + upb * 0.09;
                            for (int q = 0; q < 4; q++) { double off = (q - 1.5) * (half * 2 / 4.0); Flat(c, bed - fwd * (bedL * 0.45) + o3 * off, bed + fwd * (bedL * 0.55) + o3 * (off + pr.Range(-0.015, 0.015)), upb, half / 4 - 0.006, 0.016); }
                            foreach (int sg in new[] { -1, 1 })
                            {
                                var s0 = bed - fwd * (bedL * 0.5) + o3 * (sg * (half - 0.03)); var tipEnd = bed + fwd * (bedL * 0.55 + pr.Range(1.0, 1.25)) + o3 * (sg * (half - 0.1)); var gnd = c.G(new V2(tipEnd.X, tipEnd.Z)); if (tipEnd.Y < gnd + 0.03) tipEnd = new V3(tipEnd.X, gnd + 0.03, tipEnd.Z);
                                Pole(c, Mat.Timber, s0 - upb * 0.03, tipEnd, 0.03, 0.022, 0.006);
                                Pole(c, Mat.Timber, bed - fwd * (bedL * 0.42) + o3 * (sg * half) + upb * 0.28, bed + fwd * (bedL * 0.5) + o3 * (sg * half) + upb * pr.Range(0.24, 0.3), 0.018, 0.016, 0.008);
                                for (double t = -0.4; t <= 0.5; t += 0.3) Pole(c, Mat.Bark, bed + fwd * (bedL * t) + o3 * (sg * half), bed + fwd * (bedL * t) + o3 * (sg * (half + 0.03)) + upb * 0.3, 0.013, 0.011, 0.006);
                            }
                            for (int q = 0, m = 3 + pr.Int(2); q < m; q++)
                            {
                                var p = bed + fwd * (bedL * pr.Range(-0.3, 0.4)) + o3 * pr.Range(-0.18, 0.18) + upb * (0.12 + 0.11 * q); var fa = P3(Rot(ca, pr.Range(0, 3.14)));
                                Blob(c, Mat.Linen, p, fa, Up, V3.Cross(fa, Up).Norm, pr.Range(0.26, 0.36), pr.Range(0.1, 0.15), pr.Range(0.2, 0.28), c.Detail >= 0.75 ? 26 : c.Detail >= 0.5 ? 12 : 6, c.Detail >= 0.75 ? 15 : c.Detail >= 0.5 ? 7 : 4, 0.5, new V3(0.08, 0.16, 0.14), false, 0.4, 0.13);
                            }
                            { var p = at + co * (half + pr.Range(0.5, 0.8)) + ca * pr.Range(-0.3, 0.5); var fa = P3(Rot(ca, pr.Range(0, 3.14))); Blob(c, Mat.Linen, c.On(p, 0.2), fa, Up, V3.Cross(fa, Up).Norm, 0.3, 0.24, 0.24, 8, 5, 0.16, new V3(0, 0, 0), false, 0.7); Turned(c, Mat.Basket, c.On(p + ca * 0.65, 0.005), 1.1, BasketTall); Blob(c, Mat.Linen, c.On(p + ca * 0.65, 0.4), a3, Up, o3, 0.2, 0.1, 0.2, 7, 4, 0.3, new V3(0, 0, 0)); }
                            break;
                        }
                    case "tripod":
                        {   // rope and cord: coils hung on a tripod of poles and stacked on the ground, a net in a heap
                            var apex = c.On(at, pr.Range(1.7, 1.95)) + new V3(pr.Range(-0.1, 0.1), 0, pr.Range(-0.1, 0.1)); double a0 = pr.Range(0, 6.28);
                            for (int q = 0; q < 3; q++)
                            {
                                double a = a0 + q * 2.094 + pr.Range(-0.25, 0.25); var d = new V2(Math.Cos(a), Math.Sin(a)); var foot = c.On(at + d * pr.Range(0.6, 0.8), -0.1); var top = apex + (apex - foot).Norm * pr.Range(0.12, 0.3);
                                Pole(c, Mat.Timber, foot, top, 0.034, 0.024, 0.012);
                                for (int e = 0, m = 1 + pr.Int(2); e < m; e++) { double t = pr.Range(0.45, 0.8); var hp = foot + (top - foot) * t; var outd = (P3(d) * 0.6 - Up * 0.2).Norm; Coil(c, hp - Up * pr.Range(0.14, 0.2) + P3(d) * 0.05, P3(d), pr.Range(0.11, 0.16), 3 + pr.Int(3), pr.Range(0.009, 0.014)); }
                            }
                            Tie(c, apex, 0.06);
                            for (int q = 0, m = 2 + pr.Int(3); q < m; q++) { var p = Pl(pr.Range(-1.1, 1.1), pr.Range(0.5, 1.2)); int turns = 4 + pr.Int(5); Coil(c, c.On(p, 0.02), Up, pr.Range(0.16, 0.24), turns, pr.Range(0.011, 0.016)); }
                            { var p = Pl(pr.Range(-0.9, -0.4), pr.Range(-0.2, 0.4)); Blob(c, Mat.Basket, c.On(p, 0.1), new V3(1, 0, 0), Up, new V3(0, 0, 1), 0.38, 0.16, 0.3, 9, 5, 0.3, new V3(0, 0, 0), false, 0.6); Turned(c, Mat.Basket, c.On(Pl(pr.Range(0.5, 1.0), pr.Range(-0.3, 0.2)), 0.005), 1.05, BasketFlat); }
                            break;
                        }
                    case "bread":
                        {   // loaves on a board across two baskets, half under a cloth; a cloth windbreak slung behind
                            var along = Rot(side, pr.Range(-0.25, 0.25)); double span = pr.Range(1.0, 1.3);
                            Turned(c, Mat.Basket, c.On(at - along * (span / 2), 0.005), 1.25, BasketTall); Turned(c, Mat.Basket, c.On(at + along * (span / 2), 0.005), 1.2, BasketTall);
                            double top = Board(c, at, along, span + 0.5, 0.42, 0.48, false);
                            for (int q = 0, m = (int)((6 + pr.Int(4)) * Math.Min(1, c.Detail * 1.5)); q < m; q++)
                            {
                                var p = at + along * pr.Range(-span / 2 - 0.1, span / 2 + 0.1) + along.Perp * pr.Range(-0.12, 0.12); double rad = pr.Range(0.085, 0.12);
                                Blob(c, Mat.Basket, c.On(p, top + rad * 0.34 + (pr.Chance(0.25) ? rad * 0.5 : 0)), new V3(1, 0, 0), Up, new V3(0, 0, 1), rad, rad * 0.38, rad * pr.Range(0.85, 1), 8, 4, 0.07, new V3(0, 0, 0), true, 0.5);
                            }
                            var ridge0 = Stake(c, Pl(-0.95, -0.9), pr.Range(1.05, 1.2), 0.06, 0.03); var ridge1 = Stake(c, Pl(0.9, -1.0), pr.Range(1.15, 1.35), 0.06, 0.03); Pole(c, Mat.Timber, ridge0 - P3(side) * 0.2, ridge1 + P3(side) * 0.25, 0.024, 0.02, 0.008);
                            var f0 = c.On(Pl(-1.1, -1.6), 0.07); var f1 = c.On(Pl(1.0, -1.7), 0.06); Stone(c, f0, 0.13, 0.6, 0.2); Stone(c, f1, 0.14, 0.6, 0.2);
                            Cloth(c, f0 + Up * 0.05, f1 + Up * 0.05, ridge1 - Up * 0.02, ridge0 - Up * 0.02, 0.05, 0.16, true);
                            break;
                        }
                    case "cloths":
                        {   // cloth for sale: lengths hung over a rope between two poles, folded ones on a chest of boards
                            double w = pr.Range(2.7, 3.3); var p0 = Stake(c, Pl(-w / 2, -0.3), pr.Range(1.95, 2.15)); var p1 = Stake(c, Pl(w / 2, -0.35), pr.Range(1.9, 2.1)); Pole(c, Mat.Timber, p0 - P3(side) * 0.25, p1 + P3(side) * 0.2, 0.027, 0.02, 0.012);
                            for (double u = 0.07; u < 0.9; )
                            {   // each doubled over the pole, one side longer
                                double cw = pr.Range(0.4, 0.75), u1 = Math.Min(0.96, u + cw / w); var a0 = p0 + (p1 - p0) * u; var a1 = p0 + (p1 - p0) * u1; var dye = Dye(pr); var fo = P3(face); double front = pr.Range(0.75, 1.35), back = front * pr.Range(0.45, 0.8), ph = pr.Range(0, 6.28); int nu = c.Detail >= 0.75 ? 34 : c.Detail >= 0.5 ? 18 : 6, nv = c.Detail >= 0.75 ? 16 : c.Detail >= 0.5 ? 9 : 4;
                                var sv = c.Mb.Weights; c.Mb.Weights = q => dye;
                                foreach (int sd in new[] { 1, -1 })
                                {
                                    double L = sd > 0 ? front : back; var gg = new V3[nu + 1, nv + 1];
                                    for (int a = 0; a <= nu; a++) for (int b = 0; b <= nv; b++)
                                        {
                                            double x = (double)a / nu, y = (double)b / nv, fold = Math.Sin(x * 11 * cw / 0.5 + ph + 1.3 * Math.Sin(y * 2.2 + ph)) * 0.6 + Math.Sin(x * 23 * cw / 0.5 + ph * 2 + 0.8 * y) * 0.4; var q = a0 + (a1 - a0) * (x + (0.5 - x) * 0.13 * y);
                                            gg[a, b] = q + Up * (0.028 * (1 - y) - y * L * (1 + 0.04 * Math.Sin(x * 5 + ph))) + fo * (sd * (0.03 + 0.035 * y + fold * 0.03 * Math.Min(1, y * 2.5)));
                                        }
                                    Sheet(c.Mb.Of(Mat.Linen), gg, dye, fo * sd);
                                }
                                c.Mb.Weights = sv; u = u1 + pr.Range(0.02, 0.09);
                            }
                            var bd = Rot(side, pr.Range(-0.1, 0.1)); var bat = Pl(pr.Range(-0.3, 0.3), 0.75); c.Level = c.Highest(bat, bd, 0.7); double top = Board(c, bat, bd, pr.Range(1.2, 1.5), 0.55, pr.Range(0.42, 0.52));
                            for (int st = 0; st < 3; st++)
                            {
                                var q = bat + bd * (-0.42 + st * 0.42 + pr.Range(-0.05, 0.05)); double y = top;
                                for (int k2 = 0, m = 1 + pr.Int(3); k2 < m; k2++) { var dye = Dye(pr); double t = pr.Range(0.024, 0.044); var ax = P3(Rot(bd, pr.Range(-0.4, 0.4))); Folded(c, c.On(q, y), ax, pr.Range(0.16, 0.2), pr.Range(0.13, 0.16), t * 2, dye); y += t * 2; }
                            }
                            c.Level = null; Stool(c, Pl(pr.Range(-0.9, 0.9), -0.95));
                            break;
                        }
                    case "bare":
                        {   // nobody here today: the poles stand, the cloth is rolled and tied along the ridge, a board leans on a post
                            double w = pr.Range(2.0, 2.5), d = pr.Range(1.6, 1.9);
                            var t0 = Stake(c, Pl(-w / 2, d / 2), pr.Range(1.8, 2.0)); var t1 = Stake(c, Pl(w / 2, d / 2), pr.Range(1.8, 2.05)); var t2 = Stake(c, Pl(w / 2, -d / 2), pr.Range(2.0, 2.25)); var t3 = Stake(c, Pl(-w / 2, -d / 2), pr.Range(2.0, 2.3));
                            Pole(c, Mat.Timber, t3 - P3(side) * 0.2, t2 + P3(side) * 0.25, 0.024, 0.02, 0.01);
                            var pts = new List<V3>(); var rads = new List<double>(); for (int q = 0; q <= 8; q++) { double t = q / 8.0; pts.Add(t3 + (t2 - t3) * (0.04 + 0.92 * t) - Up * (0.06 + 0.05 * Math.Sin(t * Math.PI) + 0.012 * Math.Sin(t * 23))); rads.Add(0.05 + 0.014 * Math.Sin(t * 17 + w)); }
                            Rod(c, Mat.Linen, pts, rads, 7); for (int q = 1; q < 8; q += 2) Tie(c, pts[q] + Up * 0.0, rads[q] + 0.006);
                            Plank(c, c.On(Pl(-w / 2 + 0.12, d / 2 - 0.5), 0.02), t0 - Up * 0.75 + P3(face) * -0.06, P3(side), 0.11, 0.016);
                            for (int q = 0; q < 3; q++) Stone(c, c.On(Pl(pr.Range(-0.6, 0.6), pr.Range(-0.3, 0.3)), 0.03), pr.Range(0.12, 0.2), 0.45, 0.3);
                            break;
                        }
                    default:
                        {   // a pitch left empty: the cold ring of a fire, a broken pot, two piers with no board
                            Pier(c, Pl(-0.75, 0.1), pr.Range(0.3, 0.5)); Pier(c, Pl(0.8, -0.05), pr.Range(0.18, 0.4));
                            var fp = Pl(pr.Range(-0.3, 0.3), 0.9); Patch(c, fp, 0.45, new V3(1, 0, 1), 0.035, 0, 1, 0, 0.01);
                            for (int q = 0; q < 7; q++) { double a = q * 0.9 + pr.Range(-0.2, 0.2); Stone(c, c.On(fp + new V2(Math.Cos(a), Math.Sin(a)) * pr.Range(0.33, 0.42), 0.02), pr.Range(0.07, 0.11), 0.6, 0.3); }
                            for (int q = 0; q < 5; q++) { double a = pr.Range(0, 6.28); var d = new V2(Math.Cos(a), Math.Sin(a)); Pole(c, Mat.Bark, c.On(fp - d * 0.2, 0.05), c.On(fp + d * 0.22, 0.07), 0.014, 0.01, 0.02); }
                            Straws(c, c.On(at, 0.03), 1.3, (int)(60 * c.Detail), 0.25, 0.05, 0.5);
                            break;
                        }
                }
            }
        }
    }
}
