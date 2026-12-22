// The village taken back by the island: trees, climbers on the walls, and undergrowth where damp gathers.
//
// Trees (Trees.cs): wind-bent pines on the open seaward ground, cypresses in twos and threes at corners and beside
// mapped trees, figs sprawling against side walls, an evergreen oak where a lot has room. Never on a street, in a
// door's way, or inside a keep-out circle.
//
// Climbers: a growth simulation on real wall faces. Each plant roots at the wall's foot (most often near a corner),
// and its stems step up the face seeking height and the wall's edges, forking as they go, steering round openings,
// losing vigour where the wall is already clothed, thinning to nothing at the tips. The wall itself is read back
// from the mesh already built (its true top and where its openings are), so nothing floats above an eave or grows
// across a window. Most houses carry none, some a little, a few are half swallowed; shaded and seaward faces most.
//
// Undergrowth, by habitat (the same thinking as docs/SCATTER.md and Growth.cs: sites first, then dense-cored
// bunches that thin outward, whole stretches left bare): moss cushions and ferns at shaded wall feet and corners,
// herb cushions and thistles in drifts on open untrodden ground, small pale flowers in drifts round them,
// creeping thyme beside the flags at doors.
//
// Materials: bark, needle, broadleaf (Trees.cs); herb (x random, y age, z 0 fern .. 0.5 thyme .. 1 grey herb and
// thistle); moss (x random, y damp); flower (x random, z 0 petal cream .. 1 mauve).
// Budget for a slice: 1.2 million triangles in all (trees 450k, climbers 400k, undergrowth 350k).
using System;
using System.Collections.Generic;

namespace Tekton
{
    public static class Overgrowth
    {
        public const string Herb = "herb", Moss = "moss", Flower = "flower";
        public const int TreeBudget = 450000, IvyBudget = 400000, UnderBudget = 350000;
        static readonly V3 Up = new V3(0, 1, 0);

        sealed class Ctx
        {
            public MeshBuilder mb; public Plan plan; public Slice slice; public ulong seed; public Func<V2, double> ground;
            public List<(V3 at, V3 outward, double width, string id)> doors; public List<(V2 at, double radius)> keepOut;
            public List<Street> streets = new List<Street>(); public double sideSign; public V2 sea, sunTravel;
            public List<(V2 at, double radius)> trees = new List<(V2, double)>();   // what this pass has planted: foot and shade
            public V2? great; public V2 greatLean;
            public ValueNoise nz; public V2? home, homeOut; public V2 homeDoor;
            public double ViewDist(V2 p) => home == null ? 1e9 : Geo.SegDist(p, homeDoor, homeDoor + homeOut.Value * 16, out _);

            public double TrackDist(V2 p)
            {
                double best = 1e9;
                foreach (var st in streets) { double d = Geo.LineDist(p, st.Line, out _, out _) - st.Width / 2; if (d < best) best = d; }
                return best;
            }
            public double WallDist(V2 p, out bool inside)
            {
                double best = 1e9; inside = false;
                foreach (var b in slice.Around)
                {
                    var c = Geo.Centroid(b.Ring); if ((c - p).Len > 40) continue;
                    for (int i = 0; i < b.Ring.Count; i++) { double d = Geo.SegDist(p, b.Ring[i], b.Ring[(i + 1) % b.Ring.Count], out _); if (d < best) best = d; }
                    if (Geo.Inside(b.Ring, p)) inside = true;
                }
                return best;
            }
            /// Metres clear of the nearest door's way: the strip from the threshold out to 5 m, half a metre wider than the door.
            public double DoorDist(V2 p)
            {
                double best = 1e9;
                foreach (var d in doors)
                {
                    var a = new V2(d.at.X, d.at.Z); var o = new V2(d.outward.X, d.outward.Z).Norm;
                    double dd = Geo.SegDist(p, a - o * 0.3, a + o * 5.0, out _) - (d.width / 2 + 0.5); if (dd < best) best = dd;
                }
                return best;
            }
            public bool Free(V2 p, double rad, double wallGap, double trackGap = 0.4)
            {
                if (TrackDist(p) < rad * 0.5 + trackGap) return false;
                if (ViewDist(p) < 1.8 + rad * 0.3) return false;
                if (DoorDist(p) < rad * 0.6) return false;
                double wd = WallDist(p, out bool inside); if (inside || wd < wallGap) return false;
                foreach (var k in keepOut) if ((k.at - p).Len < k.radius + rad * 0.5) return false;
                return true;
            }
            public V3 On(V2 p, double lift = 0) => new V3(p.X, ground(p) + lift, p.Y);
        }

        public static void Build(MeshBuilder mb, Plan plan, Slice slice, ulong seed, Func<V2, double> ground,
            List<(V3 at, V3 outward, double width, string id)> doors, List<(V2 at, double radius)> keepOut)
        {
            var c = new Ctx { mb = mb, plan = plan, slice = slice, seed = seed, ground = ground, doors = doors ?? new List<(V3, V3, double, string)>(), keepOut = keepOut ?? new List<(V2, double)>() };
            foreach (var st in plan.World.Streets) if (Geo.LineDist(slice.Centre, st.Line, out _, out _) < slice.Radius + 30) c.streets.Add(st);
            double ss = 0; foreach (var b in slice.Fronting) ss += V2.Dot(Geo.Centroid(b.Ring) - slice.Centre, slice.Dir.Perp);
            c.sideSign = Math.Sign(ss); if (c.sideSign == 0) c.sideSign = 1;
            c.sea = slice.Dir.Perp * (-c.sideSign);                       // the open side of the street looks to the water
            double az = Math.Atan2(slice.Dir.Y, slice.Dir.X) + (-55.0) * Math.PI / 180;
            c.sunTravel = new V2(-Math.Cos(az), -Math.Sin(az));
            c.nz = new ValueNoise(seed ^ 0x6A09E667UL);
            if (slice.HomeId != null)
            {
                c.home = slice.HomeFront; c.homeOut = slice.HomeOut.Norm; c.homeDoor = slice.HomeFront; double bd = 1e9;
                foreach (var d in c.doors) if (d.id == slice.HomeId) { var a = new V2(d.at.X, d.at.Z); double dd = (a - slice.HomeFront).Len; if (dd < bd) { bd = dd; c.homeDoor = a; c.homeOut = new V2(d.outward.X, d.outward.Z).Norm; } }
            }
            var saved = mb.Weights; int t0 = mb.Triangles;
            PlantTrees(c); int t1 = mb.Triangles;
            Climbers(c); int t2 = mb.Triangles;
            Undergrowth(c); int t3 = mb.Triangles;
            mb.Weights = saved;
            Counts = (t1 - t0, t2 - t1, t3 - t2);
            if (Environment.GetEnvironmentVariable("TEKTON_OG_DEBUG") != null) Console.Error.WriteLine($"trees: great {(c.great != null)}");
            if (Environment.GetEnvironmentVariable("TEKTON_OG_DEBUG") != null)
            {
                int bad = 0, flip = 0, tris = 0;
                foreach (var k in new[] { Trees.Needle, Trees.Broadleaf, Herb, Moss, Flower })
                {
                    if (!mb.Parts.TryGetValue(k, out var pt)) continue;
                    foreach (var p in pt.P) if (double.IsNaN(p.X + p.Y + p.Z) || double.IsInfinity(p.X + p.Y + p.Z)) bad++;
                    foreach (var p in pt.N) if (double.IsNaN(p.X + p.Y + p.Z)) bad++;
                    for (int i = 0; i < pt.Tri.Count; i += 3) { tris++; var n = V3.Cross(pt.P[pt.Tri[i + 1]] - pt.P[pt.Tri[i]], pt.P[pt.Tri[i + 2]] - pt.P[pt.Tri[i]]); if (V3.Dot(n, pt.N[pt.Tri[i]] + pt.N[pt.Tri[i + 1]] + pt.N[pt.Tri[i + 2]]) < 0) flip++; }
                }
                Console.Error.WriteLine($"overgrowth: trees {t1 - t0}, climbers {t2 - t1}, undergrowth {t3 - t2}, total {t3 - t0}; planted {c.trees.Count} trees; bad {bad}, flipped {flip} of {tris}");
            }
        }
        /// Triangles made by the last Build: trees, climbers, undergrowth.
        public static (int trees, int climbers, int under) Counts;

        static double Clamp(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
        static string Id(V2 p) => $"{Math.Round(p.X * 2):0},{Math.Round(p.Y * 2):0}";

        // ====================================================================== trees
        static void PlantTrees(Ctx c)
        {
            var mb = c.mb; var slice = c.slice; var centre = slice.Centre;
            var wind = (c.sea * -1.0 + slice.Dir * 0.35).Norm;          // off the sea, a little along the street
            var sites = new List<(V2 p, TreeKind kind, double size, string id, V2? wall, double prio)>();

            // cypresses in twos and threes beside mapped trees: a planted group, the way they stand by a well or a grave
            foreach (var tr in slice.Trees)
            {
                var id = "cyp:" + (tr.Id ?? Id(tr.At)); var r = Rng.For(id, c.seed, Purpose.Vegetation, 1);
                if (!r.Chance(0.3)) continue;
                double a = r.Range(0, 6.28); var at = tr.At + new V2(Math.Cos(a), Math.Sin(a)) * r.Range(4.0, 6.0);
                Group(c, sites, at, id, r, 2 + r.Int(2), 2.0);
            }
            // at the outer corners of houses, where two lanes of air meet and nobody walks
            foreach (var b in slice.Around)
            {
                if ((Geo.Centroid(b.Ring) - centre).Len > slice.Radius) continue;
                var site = c.plan.Site(b);
                for (int i = 0; i < b.Ring.Count; i++)
                {
                    var r = Rng.For(b.Id, c.seed, Purpose.Vegetation, 100 + i);
                    var p0 = b.Ring[(i + b.Ring.Count - 1) % b.Ring.Count]; var p1 = b.Ring[i]; var p2 = b.Ring[(i + 1) % b.Ring.Count];
                    var e0 = (p1 - p0).Norm; var e1 = (p2 - p1).Norm;
                    if (V2.Cross(e0, e1) < 0.5) continue;                                // a square outer corner only
                    var diag = (e0 - e1).Norm;
                    double roll = r.Next();
                    if (roll < 0.07) Group(c, sites, p1 + diag * r.Range(1.6, 2.4), "cyc:" + b.Id + i, r, 1 + r.Int(3), 1.3);
                    else if (roll < 0.11) sites.Add((p1 + diag * r.Range(3.0, 4.0), TreeKind.Oak, r.Range(5.5, 8.0), "oak:" + b.Id + i, null, 0.8));
                }
                // a fig against a side wall, rooted in the wall's foot
                foreach (var e in site.Edges)
                {
                    if (e.Kind != EdgeKind.Side || e.Length < 4.5) continue;
                    var r = Rng.For(b.Id, c.seed, Purpose.Vegetation, 300 + e.Index);
                    double shade = Clamp(V2.Dot(e.Out, c.sunTravel) * 0.5 + 0.5);
                    if (!r.Chance(0.05 + 0.08 * shade)) continue;
                    var p = V2.Lerp(e.A, e.B, r.Range(0.25, 0.75)) + e.Out * 0.45;
                    sites.Add((p, TreeKind.Fig, r.Range(4.0, 6.0), "fig:" + b.Id + e.Index, e.Out, 0.9));
                }
            }
            // open ground: sites from a jittered lattice, kept only where a slow noise says a stand grows.
            // Pines hold the seaward side, oaks the landward; whole stretches stay bare.
            double cell = 11;
            int n = (int)Math.Ceiling(slice.Radius / cell);
            for (int i = -n; i <= n; i++) for (int j = -n; j <= n; j++)
                {
                    var r = Rng.For($"lat:{slice.Street.Id}:{i}:{j}", c.seed, Purpose.Vegetation, 2);
                    var p = centre + slice.Dir * ((i + r.Range(0.15, 0.85)) * cell) + slice.Dir.Perp * ((j + r.Range(0.15, 0.85)) * cell);
                    if ((p - centre).Len > slice.Radius - 4) continue;
                    double stand = c.nz.At(p.X * 0.035 + 9, p.Y * 0.035 + 3);
                    bool lot = false; foreach (var l in slice.Lots) if (Geo.Inside(l.Ring, p)) { lot = true; break; }
                    if (stand < (lot ? 0.42 : 0.6)) continue;
                    double seaward = V2.Dot(p - centre, c.sea);
                    var id = "open:" + Id(p);
                    if (seaward > 4 && r.Chance(0.7)) sites.Add((p, TreeKind.Pine, r.Range(7.5, 12.0), id, null, 0.6));
                    else if (r.Chance(0.45)) sites.Add((p, TreeKind.Oak, r.Range(5.5, 8.5), id, null, 0.5));
                    else if (r.Chance(0.4)) Group(c, sites, p, id, r, 2 + r.Int(2), 2.0);
                }

            if (c.home is V2 hm)
            {
                var o = c.homeOut.Value;
                // one great old pine beside the way out, leaning over it, so its boughs roof the view from the door
                var aim = c.homeDoor + o * 5;
                for (double d = 3.5; d < 22 && c.great == null; d += 0.5)
                    for (int t = 0; t < 30 && c.great == null; t++)
                    {
                        double a = Math.Atan2(o.Y, o.X) + (t % 2 == 0 ? 1 : -1) * (0.35 + 0.2 * (t / 2)); var p = c.homeDoor + new V2(Math.Cos(a), Math.Sin(a)) * d;
                        if (c.ViewDist(p) < 2.6 || !c.Free(p, 0.6, 0.75, 0.15)) continue;
                        c.great = p; c.greatLean = (aim - p).Norm;
                    }
                // dark trees standing off in every direction from the doorstep, between and behind the houses
                var rr = Rng.For("ring:" + slice.HomeId, c.seed, Purpose.Vegetation, 9);
                for (int k = 0; k < 16; k++)
                {
                    double a = 6.283 * k / 16 + rr.Range(-0.15, 0.15), d0 = rr.Range(8, 13); var dirk = new V2(Math.Cos(a), Math.Sin(a)); var p = c.homeDoor + dirk * d0;
                    string id = "ring:" + slice.HomeId + k; bool found = false, wide = false;
                    for (double d = d0; d < 36 && !found; d += 1.2)
                        foreach (double sh in new[] { 0.0, 1.5, -1.5 }) { p = c.homeDoor + dirk * d + dirk.Perp * sh; if (c.Free(p, 0.8, 0.6, 0.5)) { found = true; wide = c.Free(p, 2.4, 1.4, 1.0); break; } }
                    if (!found) continue;
                    int pick = wide ? 1 + k % 2 : 0;
                    if (pick == 0) Group(c, sites, p, id, rr, 2 + rr.Int(2), 1.5);
                    else if (pick == 1) sites.Add((p, TreeKind.Pine, rr.Range(9, 13), id, null, 1.2));
                    else sites.Add((p, TreeKind.Oak, rr.Range(6, 9), id, null, 1.1));
                }
            }
            sites.Sort((x, y) => { int k = y.prio.CompareTo(x.prio); return k != 0 ? k : string.CompareOrdinal(x.id, y.id); });
            var placed = new List<(V2 p, double rad)>(); if (c.great is V2 gp) placed.Add((gp, 3.0));
            var chosen = new List<(V2 p, TreeKind kind, double size, string id, V2? wall, double dist)>();
            foreach (var s in sites)
            {
                double foot = s.kind == TreeKind.Cypress ? 0.7 : s.kind == TreeKind.Fig ? 1.0 : 1.4;
                double crown = s.kind == TreeKind.Cypress ? 0.8 : s.kind == TreeKind.Pine ? 2.0 : s.size * 0.42;
                if (!c.Free(s.p, s.kind == TreeKind.Fig ? 1.4 : s.kind == TreeKind.Cypress ? 0.8 : Math.Min(crown, 2.4), s.kind == TreeKind.Fig ? 0.3 : s.kind == TreeKind.Cypress ? 0.6 : foot, s.kind == TreeKind.Cypress ? 0.5 : 1.0)) continue;
                if (s.kind == TreeKind.Fig && c.DoorDist(s.p) < 2.2) continue;
                bool clash = false;
                foreach (var q in placed) if ((q.p - s.p).Len < (s.kind == TreeKind.Cypress ? 1.1 : crown + q.rad * 0.7)) { clash = true; break; }
                foreach (var tr in slice.Trees) if ((tr.At - s.p).Len < 2.5 + crown * 0.5) { clash = true; break; }
                if (clash) continue;
                placed.Add((s.p, s.kind == TreeKind.Cypress ? 0.6 : crown));
                chosen.Add((s.p, s.kind, s.size, s.id, s.wall, c.home == null ? Math.Max(0, Geo.LineDist(s.p, slice.Street.Line, out _, out _)) : (s.p - c.homeDoor).Len * 0.9));
            }
            // a cypress is planted company: one left standing alone becomes a low thorn-like oak instead
            for (int i = 0; i < chosen.Count; i++)
            {
                if (chosen[i].kind != TreeKind.Cypress) continue; bool company = false;
                for (int j = 0; j < chosen.Count; j++) if (j != i && chosen[j].kind == TreeKind.Cypress && (chosen[j].p - chosen[i].p).Len < 7) { company = true; break; }
                if (!company) chosen[i] = (chosen[i].p, TreeKind.Oak, 3.2 + chosen[i].size * 0.22, chosen[i].id, chosen[i].wall, chosen[i].dist);
            }
            // detail falls with distance from the street; if the budget would be passed, every tree steps down together
            double scale = 1;
            for (int pass = 0; pass < 6; pass++)
            {
                long sum = 0; foreach (var s in chosen) sum += Trees.Budget(Detail(s.dist) * scale);
                if (sum <= TreeBudget - (c.great != null ? 80000 : 0)) break; scale *= 0.85;
            }
            if (c.great is V2 gt)
            {
                var r = Rng.For("great:" + slice.HomeId, c.seed, Purpose.Vegetation, 5);
                Trees.Build(mb, TreeKind.Pine, c.On(gt), 13.5, r, 1.0, (wind + c.greatLean * 0.3).Norm, null, true);   // it leans from the sea, a little over the way out
                c.trees.Add((gt, 3.5)); c.keepOut.Add((gt, 1.1));
                // the stones its roots hold, each with moss on its north side
                var stone = mb.Of(Mat.Stone); var mossP = mb.Of(Moss); double a = r.Range(0, 6.28);
                for (int k = 0; k < 9 && mb.Standing == null; k++)      // (a listed tree is placed later, by Views.Trees, and settled there)
                {
                    a += r.Range(0.5, 0.95); double d = r.Range(0.7, 2.0), rad = r.Range(0.18, 0.46) * (k % 3 == 0 ? 1.3 : 1); var p = gt + new V2(Math.Cos(a), Math.Sin(a)) * d;
                    if (c.ViewDist(p) < 1.6 || c.TrackDist(p) < 0.3 || c.DoorDist(p) < 0.3) continue;
                    MossCushion(stone, c, p, rad, r, 0, r.Range(1.1, 1.7), new V3(1, 0.35, 0.2));
                    MossCushion(mossP, c, p + new V2(r.Range(-0.3, 0.3), r.Range(-0.3, 0.3)) * rad, rad * r.Range(0.5, 0.8), r, 0.9, r.Range(1.3, 1.9));
                }
            }
            foreach (var s in chosen)
            {
                var r = Rng.For(s.id, c.seed, Purpose.Vegetation, 5);
                Trees.Build(mb, s.kind, c.On(s.p), s.size, r, Detail(s.dist) * scale, wind, s.wall);
                c.trees.Add((s.p, s.kind == TreeKind.Cypress ? 1.0 : s.kind == TreeKind.Pine ? 2.5 : s.size * 0.5));
                c.keepOut.Add((s.p, s.kind == TreeKind.Cypress ? 0.5 : 0.8));
            }
        }
        static double Detail(double dist) => dist < 12 ? 0.9 : dist < 25 ? 0.6 : dist < 45 ? 0.3 : 0.1;

        static void Group(Ctx c, List<(V2 p, TreeKind kind, double size, string id, V2? wall, double prio)> sites, V2 at, string id, Rng r, int count, double spread)
        {
            double a = r.Range(0, 6.28), h = r.Range(8.0, 12.5);
            for (int k = 0; k < count; k++)
            {
                // unequal heights, unequal gaps: never a row
                var p = at + new V2(Math.Cos(a), Math.Sin(a)) * (k == 0 ? 0 : spread * r.Range(0.7, 1.3));
                sites.Add((p, TreeKind.Cypress, h * (k == 0 ? 1 : r.Range(0.55, 0.9)), id + ":" + k, null, 1.0 - 0.01 * k));
                a += r.Range(1.6, 3.2);
            }
        }

        // ====================================================================== climbers
        const double BU = 0.4, BV = 0.4;
        static int Plants_;
        static bool Dbg => Environment.GetEnvironmentVariable("TEKTON_OG_DEBUG") == "2";

        /// A wall face read back from the built mesh: where there is wall to climb, how far it stands out, where it is open.
        sealed class Face
        {
            public Edge E; public double Y0, L; public int NU, NV; public double[] Surf; public bool[] Has, Blocked; public int[] Crowd;
            public bool Wall(double u, double v)
            {
                int i = (int)Math.Floor(u / BU), j = (int)Math.Floor(v / BV);
                if (i < 0 || i >= NU || j < 0 || j >= NV) return false;
                // the wall must run on above as well: a climber stops a little short of the top, never past it
                return Has[j * NU + i] && !Blocked[j * NU + i];
            }
            public double Out(double u, double v)
            {
                int i = Math.Max(0, Math.Min(NU - 1, (int)Math.Floor(u / BU))), j = Math.Max(0, Math.Min(NV - 1, (int)Math.Floor(v / BV)));
                return Has[j * NU + i] ? Surf[j * NU + i] : 0;
            }
            public V3 At(double u, double v, double off) { var p = E.A + E.Dir * u + E.Out * off; return new V3(p.X, Y0 + v, p.Y); }
        }

        static Face Read(Ctx c, Edge e, List<V3> wall, List<V3> wood)
        {
            var f = new Face { E = e, L = e.Length };
            double g0 = 1e9; for (int k = 0; k <= 4; k++) g0 = Math.Min(g0, c.ground(V2.Lerp(e.A, e.B, k / 4.0) + e.Out * 0.2));
            f.Y0 = g0 - 0.4; f.NU = Math.Max(1, (int)Math.Ceiling(f.L / BU)); f.NV = 28;
            f.Surf = new double[f.NU * f.NV]; f.Has = new bool[f.NU * f.NV]; f.Blocked = new bool[f.NU * f.NV]; f.Crowd = new int[f.NU * f.NV];
            var dir = e.Dir; var o = e.Out;
            double x0 = Math.Min(e.A.X, e.B.X) - 1, x1 = Math.Max(e.A.X, e.B.X) + 1, z0 = Math.Min(e.A.Y, e.B.Y) - 1, z1 = Math.Max(e.A.Y, e.B.Y) + 1;
            int any = 0;
            foreach (var p in wall)
            {
                if (p.X < x0 || p.X > x1 || p.Z < z0 || p.Z > z1) continue;
                var q = new V2(p.X - e.A.X, p.Z - e.A.Y); double u = V2.Dot(q, dir), d = V2.Dot(q, o), v = p.Y - f.Y0;
                if (u < 0 || u >= f.L || v < 0 || d < -0.6 || d > 0.4) continue;
                int i = (int)(u / BU), j = (int)(v / BV); if (i >= f.NU || j >= f.NV) continue; int id = j * f.NU + i;
                if (d > -0.13) { if (!f.Has[id] || d > f.Surf[id]) f.Surf[id] = d; f.Has[id] = true; any++; }
                else if (d < -0.2 && d > -0.5 && u > 0.6 && u < f.L - 0.6) f.Blocked[id] = true;      // a reveal: an opening is here
            }
            if (any < 20) return null;
            foreach (var p in wood)
            {
                if (p.X < x0 || p.X > x1 || p.Z < z0 || p.Z > z1) continue;
                var q = new V2(p.X - e.A.X, p.Z - e.A.Y); double u = V2.Dot(q, dir), d = V2.Dot(q, o), v = p.Y - f.Y0;
                if (u < 0 || u >= f.L || v < 0 || d < -0.6 || d > 0.5) continue;
                int i = (int)(u / BU), j = (int)(v / BV); if (i >= f.NU || j >= f.NV) continue;
                f.Blocked[j * f.NU + i] = true;                                                       // doors, shutters, lintels, beam ends
            }
            // party stretches are another house's wall, and the top row of any wall is left clear
            for (int i = 0; i < f.NU; i++)
            {
                double t = (i + 0.5) * BU / f.L;
                bool party = e.PartyTo > e.PartyFrom && t >= e.PartyFrom && t <= e.PartyTo;
                for (int j = f.NV - 1; j >= 0; j--) { int id = j * f.NU + i; if (party) f.Blocked[id] = true; }
                // the wall is everything below the highest wall vertex of its column (coarse meshes leave buckets empty)
                int top = -1; for (int j = f.NV - 1; j >= 0; j--) if (f.Has[j * f.NU + i]) { top = j; break; }
                if (top < 0) continue;
                f.Has[top * f.NU + i] = false; double last = f.Surf[top * f.NU + i];
                for (int j = top - 1; j >= 0; j--) { int id = j * f.NU + i; if (f.Has[id]) last = f.Surf[id]; else { f.Has[id] = true; f.Surf[id] = last; } }
            }
            // doors keep a clear margin either side
            foreach (var d in c.doors)
            {
                var a = new V2(d.at.X, d.at.Z); double u = V2.Dot(a - e.A, dir), off = V2.Dot(a - e.A, o);
                if (Math.Abs(off) > 0.8 || u < -1 || u > f.L + 1) continue;
                for (int i = 0; i < f.NU; i++) if (Math.Abs((i + 0.5) * BU - u) < d.width / 2 + 0.45)
                        for (int j = 0; j < f.NV; j++) if (j * BV < d.at.Y - f.Y0 + 2.5) f.Blocked[j * f.NU + i] = true;
            }
            return f;
        }

        sealed class Stem { public List<V3> P = new List<V3>(); public List<double> R = new List<double>(); public List<double> Vig = new List<double>(); public V3 Out; public int Kind; public double Far; public bool Hang; }

        static void Climbers(Ctx c)
        {
            var mb = c.mb; var slice = c.slice;
            var wall = new List<V3>(); var wood = new List<V3>();
            foreach (var k in new[] { Mat.Wall, Mat.Stone }) if (mb.Parts.TryGetValue(k, out var pt)) wall.AddRange(pt.P);
            foreach (var k in new[] { Mat.Door, Mat.Timber }) if (mb.Parts.TryGetValue(k, out var pt)) wood.AddRange(pt.P);
            var stems = new List<Stem>();
            foreach (var b in slice.Around)
            {
                var cen = Geo.Centroid(b.Ring); if ((cen - slice.Centre).Len > 62) continue;
                var rb = Rng.For(b.Id, c.seed, Purpose.Vegetation, 11);
                double roll = rb.Next(); int grade = roll < 0.16 ? 2 : roll < 0.48 ? 1 : 0;      // heavy, light, none
                bool near = c.home != null && (b.Id == slice.HomeId || Geo.LineDist(c.homeDoor, b.Ring, out _, out _) < 9); if (near) grade = 2;
                int kind = rb.Int(3);                                                         // 0 ivy, 1 small-leaved creeper, 2 fig vine
                if (grade == 0) continue;
                double far = c.home == null ? Geo.LineDist(cen, slice.Street.Line, out _, out _) : (cen - c.homeDoor).Len;
                foreach (var e in c.plan.Site(b).Edges)
                {
                    if (e.Kind == EdgeKind.Party || e.Length < 1.6) continue;
                    var r = Rng.For(b.Id, c.seed, Purpose.Vegetation, 600 + e.Index);
                    double shade = Clamp(V2.Dot(e.Out, c.sunTravel) * 0.6 + 0.5), seaward = Clamp(V2.Dot(e.Out, c.sea));
                    double score = Clamp(0.2 + 0.55 * shade + 0.35 * seaward); if (near) score = Math.Max(score, b.Id == slice.HomeId && e.Kind == EdgeKind.Front ? 0.55 : 0.9);
                    if (grade == 1 && (score < 0.5 || !r.Chance(0.6))) continue;
                    var f = Read(c, e, wall, wood);
                    if (Dbg) { int h = 0, bl = 0; if (f != null) for (int q = 0; q < f.Has.Length; q++) { if (f.Has[q]) h++; if (f.Blocked[q]) bl++; } Console.Error.WriteLine($"face {b.Id} e{e.Index} L {e.Length:0.0} grade {grade} score {score:0.00} has {h} blocked {bl} of {(f == null ? 0 : f.Has.Length)}"); }
                    if (f == null) continue;
                    int roots = grade == 2 ? (int)(e.Length * (near ? 0.75 : 0.4) * score + r.Next()) : 1;
                    for (int k = 0; k < roots; k++)
                    {
                        for (int tries = 0; tries < 8; tries++)
                        {
                            // most climbers start in a corner, where the wall's foot stays damp
                            double u0 = r.Chance(0.6) ? (r.Chance(0.5) ? r.Range(0.25, 1.3) : f.L - r.Range(0.25, 1.3)) : r.Range(0.3, f.L - 0.3);
                            if (u0 < 0.2 || u0 > f.L - 0.2) continue;
                            var foot = e.A + e.Dir * u0 + e.Out * 0.15;
                            double v0 = c.ground(foot) - f.Y0;
                            if (!f.Wall(u0, v0 + 0.5) || c.DoorDist(foot) < 0.3) continue;
                            Plants_++; GrowClimber(f, stems, u0, v0 - 0.1, r, grade == 2 ? r.Range(0.9, 1.45) * (0.6 + 0.5 * score) : r.Range(0.4, 0.75), kind, far);
                            break;
                        }
                    }
                }
            }
            // ---- draw: stems first, then leaves thinned to what the budget allows
            var bark = mb.Of(Mat.Bark); int stemTris = 0;
            foreach (var s in stems) { if (s.R[0] < 0.0045 || s.P.Count < 3) continue; stemTris += Tube(bark, s.P, s.R, s.R[0] > 0.014 ? 4 : 3, s.Far > 30 ? 4 : 2, s.Out, new V3(0, 0, s.Kind == 2 ? 0.6 : 0.25)); }
            double want = 0;
            foreach (var s in stems) for (int i = 1; i < s.P.Count; i++) want += LeafCount(s, i) * (s.Kind == 1 || s.Far > 30 ? 1 : 3);
            double keep = Math.Min(1.0, (IvyBudget - stemTris) * 0.97 / Math.Max(1, want)), grow = Math.Min(1.35, 1 / Math.Sqrt(keep));
            if (Dbg) { int sg = 0; foreach (var q in stems) sg += q.P.Count; Console.Error.WriteLine($"climb: stems {stems.Count} points {sg} want {want:0} keep {keep:0.00} plants {Plants_}"); }
            var part = mb.Of(Trees.Broadleaf); var lr = Rng.For("ivyleaf:" + slice.Street.Id, c.seed, Purpose.Vegetation);
            double acc = 0;
            foreach (var s in stems)
            {
                Frame2(s.Out, out var along);
                for (int i = 1; i < s.P.Count; i++)
                {
                    acc += LeafCount(s, i) * keep; int n = (int)acc; acc -= n;
                    double young = 1 - Clamp(s.Vig[i]);
                    for (int k = 0; k < n; k++)
                    {
                        var p = V3Lerp(s.P[i - 1], s.P[i], lr.Next());
                        // a loose spray: leaves stand off the stem on their stalks, overlapping like tiles, tips down and out
                        var basep = p + along * lr.Range(-0.13, 0.13) + Up * lr.Range(-0.09, 0.09) + s.Out * (0.012 + 0.05 * lr.Next() * lr.Next() + (s.Hang ? 0.02 : 0));
                        var d = (Up * -lr.Range(0.3, 1.0) + along * lr.Range(-0.9, 0.9) + s.Out * lr.Range(0.05, 0.3)).Norm;   // the leaves lie close on the wall, like tiles
                        var side = V3.Cross(d, (s.Out + new V3(lr.Range(-0.35, 0.35), lr.Range(-0.35, 0.35), lr.Range(-0.35, 0.35))).Norm).Norm;
                        double size = (s.Kind == 0 ? 0.06 : s.Kind == 1 ? 0.05 : 0.085) * lr.Range(0.7, 1.25) * grow * (0.8 + 0.3 * (1 - young));
                        var w = new V3(lr.Next(), (1 - young) * lr.Next() * 0.8, s.Kind == 2 ? 0.85 : s.Kind == 1 ? 0.35 : 0.5);
                        if (s.Far > 30) Trees.Blade(part, basep, d, side, size * 1.25, size * 1.05, w);
                        else Trees.FigLeaf(part, basep, d, side, size, size * 1.5, w);
                    }
                }
            }
        }
        static double LeafCount(Stem s, int i) => (s.Hang ? 7.0 : 13.0) * (0.3 + 0.7 * (1 - Clamp(s.Vig[i] * 0.8))) * (s.Kind == 2 ? 0.55 : 1) * (s.Far > 30 ? 0.5 : 1);
        static V3 V3Lerp(V3 a, V3 b, double t) => a + (b - a) * t;
        static void Frame2(V3 o, out V3 along) { along = V3.Cross(Up, o).Norm; }

        struct TipS { public double U, V, Du, Dv, Vig; public int Depth; }

        /// One plant: stems step up the face from (u0, v0), seeking height and the wall's ends, forking, steering
        /// round openings, tiring where the wall is already clothed.
        static void GrowClimber(Face f, List<Stem> stems, double u0, double v0, Rng r, double vigour, int kind, double far)
        {
            const double step = 0.11;
            var agenda = new Stack<TipS>(); agenda.Push(new TipS { U = u0, V = v0, Du = r.Range(-0.2, 0.2), Dv = 1, Vig = vigour });
            int total = 0;
            while (agenda.Count > 0 && total < 2600)
            {
                var t = agenda.Pop();
                var s = new Stem { Out = new V3(f.E.Out.X, 0, f.E.Out.Y), Kind = kind, Far = far };
                double off = f.Out(t.U, Math.Max(t.V, 0.5)) + 0.035, wu = 0, wv = 0;
                double side = r.Chance(0.5) ? 1 : -1;
                s.P.Add(f.At(t.U, t.V, off)); s.R.Add(Rad(t.Vig)); s.Vig.Add(t.Vig);
                while (t.Vig > 0.07 && total < 2600)
                {
                    total++;
                    // want: up, and toward the nearer end of the wall once it is close (corners and edges hold the damp)
                    double endD = Math.Min(t.U, f.L - t.U), pull = endD < 2.2 ? 0.35 * (t.U < f.L / 2 ? -1 : 1) * (endD > 0.25 ? 1 : -1) : 0;
                    wu = wu * 0.7 + r.Range(-0.5, 0.5); wv = wv * 0.7 + r.Range(-0.25, 0.25);
                    double du = t.Du * 0.75 + (pull + wu) * 0.3, dv = t.Dv * 0.75 + (0.9 + wv) * 0.3;
                    double l = Math.Sqrt(du * du + dv * dv); if (l < 1e-6) break; du /= l; dv /= l;
                    // look two steps ahead; if the wall ends or opens there, turn aside along it, else stop
                    bool ok = f.Wall(t.U + du * step * 2.5, t.V + dv * step * 2.5 + 0.15);
                    if (!ok)
                    {
                        foreach (var ang in new[] { 0.9 * side, -0.9 * side, 1.5 * side, -1.5 * side })
                        {
                            double cu = du * Math.Cos(ang) - dv * Math.Sin(ang), cv = du * Math.Sin(ang) + dv * Math.Cos(ang);
                            if (f.Wall(t.U + cu * step * 2.5, t.V + cv * step * 2.5 + 0.15)) { du = cu; dv = cv; ok = true; break; }
                        }
                        if (!ok) break;
                        t.Vig -= 0.02;
                    }
                    t.U += du * step; t.V += dv * step; t.Du = du; t.Dv = dv;
                    int ci = Math.Max(0, Math.Min(f.NU - 1, (int)(t.U / BU))), cj = Math.Max(0, Math.Min(f.NV - 1, (int)(t.V / BV)));
                    int crowd = f.Crowd[cj * f.NU + ci]++;
                    t.Vig -= 0.008 + 0.0011 * Math.Min(crowd, 10) + (dv < 0 ? 0.015 : 0);
                    off = off * 0.7 + (f.Out(t.U, t.V) + 0.03 + 0.012 * Math.Sin(total * 0.9)) * 0.3;
                    s.P.Add(f.At(t.U, t.V, off)); s.R.Add(Rad(t.Vig)); s.Vig.Add(t.Vig);
                    if (t.Depth < 7 && r.Chance(0.085 + 0.05 * t.Vig))
                    {
                        double ang = r.Range(0.5, 1.25) * (r.Chance(0.5) ? 1 : -1);
                        double cu = du * Math.Cos(ang) - dv * Math.Sin(ang), cv = du * Math.Sin(ang) + dv * Math.Cos(ang);
                        agenda.Push(new TipS { U = t.U, V = t.V, Du = cu, Dv = cv, Vig = t.Vig * r.Range(0.6, 0.92), Depth = t.Depth + 1 });
                        t.Vig *= 0.93;
                    }
                    // now and then a spray lets go of the wall and hangs
                    if (r.Chance(0.02) && t.V > 1.2)
                    {
                        var h = new Stem { Out = s.Out, Kind = kind, Far = far, Hang = true };
                        var p = s.P[s.P.Count - 1]; int n = 3 + r.Int(6); var drift = new V3(r.Range(-0.3, 0.3), 0, r.Range(-0.3, 0.3));
                        for (int k = 0; k <= n; k++) { h.P.Add(p + s.Out * (0.04 + 0.035 * k * (1 - 0.06 * k)) - Up * (0.085 * k) + drift * (0.03 * k)); h.R.Add(0.003); h.Vig.Add(0.25 - 0.02 * k); }
                        stems.Add(h);
                    }
                }
                if (s.P.Count >= 2) stems.Add(s);
            }
        }
        static double Rad(double vig) => 0.0028 + 0.02 * Math.Pow(Math.Max(0, vig), 1.4);

        /// A thin tube along a path, `seg` sides, every `stride`-th point.
        static int Tube(Part part, List<V3> P, List<double> R, int seg, int stride, V3 outHint, V3 w)
        {
            int i0 = part.P.Count, rings = 0; double vv = 0; var prev = P[0];
            for (int i = 0; ; i = Math.Min(P.Count - 1, i + stride))
            {
                var p = P[i]; vv += (p - prev).Len; prev = p;
                var t = (P[Math.Min(P.Count - 1, i + 1)] - P[Math.Max(0, i - 1)]).Norm;
                var u = V3.Cross(outHint, t).Norm; var v = V3.Cross(t, u);
                for (int j = 0; j <= seg; j++)
                {
                    double a = 2 * Math.PI * j / seg; var n = u * Math.Cos(a) + v * Math.Sin(a);
                    part.P.Add(p + n * R[i]); part.N.Add(n); part.UV.Add(new V2((double)j / seg, vv / Plants.BarkTile)); part.W.Add(w);
                }
                rings++; if (i == P.Count - 1) break;
            }
            int wd = seg + 1, tris = 0;
            for (int k = 0; k + 1 < rings; k++) for (int j = 0; j < seg; j++)
                {
                    int a0 = i0 + k * wd + j, a1 = a0 + 1, b0 = a0 + wd, b1 = b0 + 1;
                    part.Tri.Add(a0); part.Tri.Add(a1); part.Tri.Add(b0); part.Tri.Add(a1); part.Tri.Add(b1); part.Tri.Add(b0); tris += 2;
                }
            return tris;
        }

        // ====================================================================== undergrowth
        static void Undergrowth(Ctx c)
        {
            var mb = c.mb; var slice = c.slice; int start = mb.Triangles;
            bool Room() => mb.Triangles - start < UnderBudget;
            double Far(V2 p) => Geo.LineDist(p, slice.Street.Line, out _, out _);
            bool Clear(V2 p, double track = 0.3) { if (c.TrackDist(p) < track || c.DoorDist(p) < 0.15 || c.ViewDist(p) < 1.6) return false; c.WallDist(p, out bool inside); return !inside; }
            var herb = mb.Of(Herb); var moss = mb.Of(Moss); var flower = mb.Of(Flower);

            // ---- wall feet: moss tight against the stone, ferns just out from it on the shaded side, herbs on the sunny
            foreach (var b in slice.Around)
            {
                if ((Geo.Centroid(b.Ring) - slice.Centre).Len > 58) continue;
                foreach (var e in c.plan.Site(b).Edges)
                {
                    if (e.Kind == EdgeKind.Party || e.Length < 1.5) continue;
                    var r = Rng.For(b.Id, c.seed, Purpose.Vegetation, 800 + e.Index);
                    double shade = Clamp(V2.Dot(e.Out, c.sunTravel) * 0.6 + 0.5), damp = 0.2 + 0.7 * shade;
                    int patches = (int)(e.Length / 4.5 * damp * r.Range(0.2, 1.9));
                    for (int k = 0; k < patches && Room(); k++)
                    {
                        bool corner = r.Chance(0.5);
                        double uc = corner ? (r.Chance(0.5) ? r.Range(0.1, 1.0) : e.Length - r.Range(0.1, 1.0)) : r.Range(0, e.Length), half = r.Range(0.6, 2.2);
                        int n = (int)((7 + r.Int(14)) * (0.5 + damp));
                        for (int q = 0; q < n; q++)
                        {
                            double g = (r.Next() + r.Next() + r.Next() - 1.5) / 1.5;                     // bell-shaped: thick in the middle
                            double u = uc + g * half, d = 0.05 + Math.Abs(r.Next() + r.Next() - 1) * (0.5 + 0.5 * damp);
                            if (u < 0.05 || u > e.Length - 0.05) continue;
                            var p = e.A + e.Dir * u + e.Out * d; if (!Clear(p, 0.15)) continue;
                            double far = Far(p), det = far < 20 ? 1 : 0.5;
                            if (d < 0.22 && shade > 0.3) MossCushion(moss, c, p, r.Range(0.08, 0.26), r, shade);
                            else if (shade > 0.5 && d < 0.75) Fern(herb, c.On(p, -0.02), r.Range(0.3, 0.62) * (1 - 0.4 * Math.Abs(g)), r, det, e.Out);
                            else if (shade <= 0.5 && r.Chance(0.5)) Cushion(herb, c.On(p, -0.02), r.Range(0.12, 0.3), r.Range(0.5, 0.9), r, det, 1.0);
                            else if (r.Chance(0.35)) Bloom(herb, flower, c.On(p), r.Range(0.1, 0.22), r, 0);
                        }
                    }
                }
            }
            // ---- round the home: moss at every wall foot, and bracken, nettles and brambles thick in the damp corners
            if (c.home != null)
                foreach (var b in slice.Around)
                {
                    if (Geo.LineDist(c.homeDoor, b.Ring, out _, out _) > 24) continue;
                    var site = c.plan.Site(b);
                    foreach (var e in site.Edges)
                    {
                        if (e.Kind == EdgeKind.Party || e.Length < 1.2 || !Room()) continue;
                        var r = Rng.For(b.Id, c.seed, Purpose.Vegetation, 1200 + e.Index);
                        double shade = Clamp(V2.Dot(e.Out, c.sunTravel) * 0.6 + 0.5);
                        for (double u = r.Range(0, 0.3); u < e.Length; u += r.Range(0.16, 0.5))
                        {
                            if (c.nz.At(u * 0.7 + e.A.X, e.A.Y * 0.7) < 0.28 - 0.2 * shade) continue;          // a bare stretch
                            var p = e.A + e.Dir * u + e.Out * r.Range(0.03, 0.16); if (!Clear(p, 0.1)) continue;
                            MossCushion(moss, c, p, r.Range(0.07, 0.2), r, 0.5 + 0.5 * shade);
                        }
                        // both ends of the wall: the corner holds the damp
                        foreach (double end in new[] { 0.0, e.Length })
                        {
                            if (!r.Chance(0.4 + 0.5 * shade)) continue;
                            var cp = e.A + e.Dir * end; int n = 5 + r.Int(8); int what = r.Int(3);
                            for (int k = 0; k < n; k++)
                            {
                                double g1 = Math.Abs(r.Next() + r.Next() - 1), g2 = Math.Abs(r.Next() + r.Next() - 1);
                                var p = cp + e.Dir * ((end == 0 ? 1 : -1) * g1 * 2.4) + e.Out * (0.2 + g2 * 1.5); if (!Clear(p, 0.5) || c.DoorDist(p) < 0.5) continue;
                                double core = 1 - 0.5 * (g1 + g2);
                                if (what == 0 || k % 4 == 0) Fern(herb, c.On(p, -0.03), r.Range(0.6, 1.1) * core, r, 1, null);              // bracken: tall coarse fronds
                                else if (what == 1) Nettle(herb, c.On(p, -0.02), r.Range(0.5, 1.1) * core, r);
                                else Bramble(mb.Of(Mat.Bark), mb.Of(Trees.Broadleaf), c, p, r.Range(1.0, 2.2) * core, r, e.Out);
                            }
                        }
                    }
                }
            // ---- open, untrodden ground: drifts with a dense core of herb cushions, thistles standing off to one side,
            //      and small pale flowers thinning outward. Sites from a lattice under a slow noise, so stretches stay bare.
            double cell = 6.5; int nn = (int)Math.Ceiling(58 / cell);
            for (int i = -nn; i <= nn; i++) for (int j = -nn; j <= nn; j++)
                {
                    if (!Room()) break;
                    var r = Rng.For($"drift:{slice.Street.Id}:{i}:{j}", c.seed, Purpose.Vegetation, 3);
                    var at = slice.Centre + slice.Dir * ((i + r.Range(0.1, 0.9)) * cell) + slice.Dir.Perp * ((j + r.Range(0.1, 0.9)) * cell);
                    if ((at - slice.Centre).Len > 58 || c.nz.At(at.X * 0.06 + 40, at.Y * 0.06 + 17) < 0.5) continue;
                    if (!c.Free(at, 1.2, 0.5, 0.7)) continue;
                    double far = Far(at), det = far < 20 ? 1 : 0.5;
                    double a = r.Range(0, 6.28); var ax = new V2(Math.Cos(a), Math.Sin(a)); double big = r.Range(0.7, 1.5);
                    V2 G(double sa, double sb) { double x = (r.Next() + r.Next() + r.Next() - 1.5) * 1.15, y = (r.Next() + r.Next() + r.Next() - 1.5) * 1.15; return at + ax * (x * sa) + ax.Perp * (y * sb); }
                    bool grey = r.Chance(0.6); int mauve = r.Chance(0.3) ? 1 : 0;
                    int nc = 3 + r.Int(7);
                    for (int k = 0; k < nc; k++) { var p = G(0.9 * big, 0.55 * big); if (Clear(p, 0.5)) Cushion(herb, c.On(p, -0.03), r.Range(0.16, 0.42) * (k == 0 ? 1.4 : 1), r.Range(0.55, 1.0), r, det, grey ? 1.0 : 0.6); }
                    if (r.Chance(0.55)) { var off = ax.Perp * (r.Range(0.8, 1.6) * big); int nt = 2 + r.Int(5); for (int k = 0; k < nt; k++) { var p = G(0.9, 0.5) + off; if (Clear(p, 0.6)) Thistle(herb, flower, c.On(p, -0.02), r.Range(0.5, 1.15), r); } }
                    int nf = (int)((40 + r.Int(120)) * det * big);
                    for (int k = 0; k < nf; k++) { var p = G(2.2 * big, 1.1 * big); if (Clear(p, 0.35)) Bloom(herb, flower, c.On(p), r.Range(0.07, 0.2), r, mauve); }
                }
            // ---- in the shade of the trees planted here: ferns and moss at the foot, flowers at the drip line
            foreach (var t in c.trees)
            {
                if (!Room()) break;
                var r = Rng.For("under:" + Id(t.at), c.seed, Purpose.Vegetation, 4);
                if (!r.Chance(0.75)) continue;
                double a0 = r.Range(0, 6.28); int nfn = 2 + r.Int(6);
                for (int k = 0; k < nfn; k++) { double a = a0 + r.Range(-1.2, 1.2), d = 0.35 + r.Next() * t.radius * 0.6; var p = t.at + new V2(Math.Cos(a), Math.Sin(a)) * d; if (Clear(p, 0.4)) Fern(herb, c.On(p, -0.02), r.Range(0.3, 0.6), r, Far(p) < 20 ? 1 : 0.5, null); }
                int nm = 2 + r.Int(5);
                for (int k = 0; k < nm; k++) { double a = a0 + r.Range(-0.9, 0.9), d = 0.2 + r.Next() * 0.5; var p = t.at + new V2(Math.Cos(a), Math.Sin(a)) * d; if (Clear(p, 0.3)) MossCushion(moss, c, p, r.Range(0.1, 0.3), r, 0.8); }
            }
            // ---- creeping thyme beside the flags at doors: low mats either side of the way in, never on it
            foreach (var d in c.doors)
            {
                if (!Room()) break;
                var a = new V2(d.at.X, d.at.Z); if ((a - slice.Centre).Len > 45) continue;
                var o = new V2(d.outward.X, d.outward.Z).Norm; var r = Rng.For("thyme:" + d.id + Id(a), c.seed, Purpose.Vegetation, 6);
                if (!r.Chance(0.6)) continue;
                double sideS = r.Chance(0.5) ? 1 : -1; int n = 4 + r.Int(8);
                for (int k = 0; k < n; k++)
                {
                    if (r.Chance(0.25)) sideS = -sideS;
                    var p = a + o * r.Range(0.25, 2.8) + o.Perp * (sideS * (d.width / 2 + 0.6 + Math.Abs(r.Next() - r.Next()) * 0.9));
                    if (c.TrackDist(p) < 0.25 || c.DoorDist(p) < 0.05 || c.ViewDist(p) < 1.6) continue; c.WallDist(p, out bool inside); if (inside) continue;
                    Cushion(herb, c.On(p, -0.015), r.Range(0.12, 0.3), 0.22, r, 1, 0.5);
                    if (r.Chance(0.35)) for (int q = 0; q < 6; q++) Bloom(herb, flower, c.On(p + new V2(r.Range(-0.2, 0.2), r.Range(-0.2, 0.2))), r.Range(0.03, 0.06), r, 1);
                }
            }
        }

        /// A fern: fronds arching out from a crown, each with paired leaflets that shorten toward the tip.
        /// Against a wall (`away` given) the fronds lean out from it.
        internal static void Fern(Part part, V3 at, double size, Rng r, double detail, V2? away)
        {
            int fronds = (int)((6 + r.Int(6)) * (detail < 1 ? 0.7 : 1)); double a0 = r.Range(0, 6.28); int nodes = detail < 1 ? 5 : detail > 1 ? 13 : 9;
            double shoot = r.Next(), aged = Math.Pow(r.Next(), 2.2);
            for (int f = 0; f < fronds; f++)
            {
                double a = a0 + 6.283 * f / fronds + r.Range(-0.35, 0.35); var outd = new V3(Math.Cos(a), 0, Math.Sin(a));
                if (away is V2 w) { var w3 = new V3(w.X, 0, w.Y); if (V3.Dot(outd, w3) < -0.2) outd = (outd + w3 * 1.2).Norm; }
                double len = size * r.Range(0.6, 1.2), rise = r.Range(0.7, 2.4), old = Math.Min(1, aged * 0.7 + 0.5 * Math.Pow(r.Next(), 3)), lean = r.Range(-0.25, 0.25); outd = (outd + V3.Cross(Up, outd) * lean).Norm;
                var p = at; var d = (outd + Up * rise).Norm;
                for (int k = 0; k < nodes; k++)
                {
                    double t = (k + 1.0) / nodes; d = (d - Up * (0.5 / nodes * (0.8 + 2.4 * t)) + V3.Cross(Up, outd) * (lean * -0.4 / nodes)).Norm;                 // the frond arches over and droops
                    var np = p + d * (len / nodes);
                    var side = V3.Cross(Up, d).Norm; double bare = detail > 1 ? 0.24 : 0.1, u = (t - bare) / (1 - bare), pl = u <= 0 ? 0 : len * 0.36 * Math.Pow(1 - u, 0.8) * Math.Min(1, 0.55 + u * 3) + 0.01;   // a bare stalk, then a long triangle
                    var wt = new V3(r.Next(), Math.Min(1, old * (0.5 + 0.7 * t) + 0.12 * r.Next()), 0.02 + 0.1 * shoot);
                    var nrm = V3.Cross(side, d).Norm;
                    if (detail > 1 || u <= 0) Trees.Blade(part, p, d, side, len / nodes * 1.05, 0.006 * (1.3 - t), new V3(wt.X, Math.Min(1, wt.Y + 0.35), wt.Z));
                    if (u > 0) foreach (int sgn in new[] { -1, 1 })
                    {
                        var ld = (side * sgn + d * r.Range(0.3, 0.55) - nrm * r.Range(0.05, 0.3)).Norm; double own = pl * r.Range(0.8, 1.12);
                        if (detail > 1) Pinna(part, np, ld, d, own, len / nodes * 1.15, wt, r);
                        else Trees.Blade(part, np - ld * (pl * 0.05), ld, d * sgn * -1.0, own, len / nodes * 0.72, wt);
                    }
                    p = np;
                }
            }
        }

        /// One side leaf of a bracken frond, cut again into small lobes that shorten toward its drooping tip.
        static void Pinna(Part part, V3 at, V3 along, V3 frond, double len, double wide, V3 wt, Rng r)
        {
            int n = Math.Max(4, Math.Min(10, (int)(len / 0.017))); var d = along; var p = at; double step = len / n; var up = V3.Cross(along, frond).Norm; if (up.Y < 0) up = up * -1.0;
            for (int i = 0; i < n; i++)
            {
                double t = (i + 0.5) / n, w = wide * 0.62 * Math.Pow(1 - t, 0.65) * r.Range(0.85, 1.1); d = (d - Up * (0.35 / n)).Norm; var q = p + d * step; var x = V3.Cross(up, d).Norm;
                foreach (int s in new[] { -1, 1 })
                {
                    var tip = p + d * (step * 1.15) + x * (s * w) - up * (w * r.Range(0.05, 0.35)); int i0 = part.P.Count; var nn = (up + x * (s * 0.35)).Norm;
                    part.P.Add(p); part.P.Add(q + d * (step * 0.1)); part.P.Add(tip); for (int k = 0; k < 3; k++) { part.N.Add(nn); part.UV.Add(new V2(k == 2 ? 1 : 0, t)); part.W.Add(wt); }
                    if (V3.Dot(V3.Cross(part.P[i0 + 1] - p, tip - p), nn) >= 0) { part.Tri.Add(i0); part.Tri.Add(i0 + 1); part.Tri.Add(i0 + 2); } else { part.Tri.Add(i0); part.Tri.Add(i0 + 2); part.Tri.Add(i0 + 1); }
                }
                p = q;
            }
        }

        /// A nettle stand: straight stalks with toothed leaves in opposite pairs, each pair turned a quarter from the last.
        static void Nettle(Part herb, V3 at, double h, Rng r)
        {
            int stalks = 3 + r.Int(5);
            for (int s = 0; s < stalks; s++)
            {
                var bp = at + new V3(r.Range(-0.18, 0.18), 0, r.Range(-0.18, 0.18)); var d = (Up + new V3(r.Range(-0.18, 0.18), 0, r.Range(-0.18, 0.18))).Norm;
                double len = h * r.Range(0.6, 1.1); int pairs = 5 + r.Int(4); double a = r.Range(0, 6.28); var w = new V3(r.Next(), 0.25 * r.Next(), 0.12);
                Trees.Blade(herb, bp, d, V3.Cross(d, new V3(0.4, 0, 0.9)).Norm, len, 0.022, w);
                for (int k = 1; k <= pairs; k++)
                {
                    double t = (double)k / pairs; var p = bp + d * (len * (0.15 + 0.85 * t)); a += 1.5708;
                    var od = new V3(Math.Cos(a), 0, Math.Sin(a)); double ll = h * 0.14 * (1.15 - 0.6 * t);
                    foreach (int sg in new[] { -1, 1 }) { var ld = (od * sg + Up * 0.15 - d * 0.1).Norm; Trees.Blade(herb, p, ld, V3.Cross(ld, Up).Norm, ll, ll * 0.6, w); }
                }
            }
        }

        /// A bramble: canes that arch up and over and come down to root again, leaves in threes along them.
        static void Bramble(Part bark, Part leaf, Ctx c, V2 at, double reach, Rng r, V2 away)
        {
            int canes = 3 + r.Int(4);
            for (int k = 0; k < canes; k++)
            {
                double a = Math.Atan2(away.Y, away.X) + r.Range(-1.4, 1.4); var od = new V3(Math.Cos(a), 0, Math.Sin(a));
                double len = reach * r.Range(0.6, 1.1), top = len * r.Range(0.3, 0.5); var P = new List<V3>(); var R = new List<double>(); int n = 12;
                var b0 = c.On(at);
                for (int i = 0; i <= n; i++)
                {
                    double t = (double)i / n; var q = new V2(at.X + od.X * len * t, at.Y + od.Z * len * t);
                    double y = b0.Y * (1 - t) + c.ground(q) * t + top * 4 * t * (1 - t) * (1 - 0.3 * t);
                    P.Add(new V3(q.X + r.Range(-0.03, 0.03), y, q.Y + r.Range(-0.03, 0.03))); R.Add(0.007 * (1 - 0.6 * t));
                }
                Tube(bark, P, R, 3, 1, Up, new V3(0, 0, 0.4));
                for (int i = 1; i <= n; i++) for (int q = 0; q < 4; q++)
                    {
                        var ld = (new V3(r.Range(-1, 1), r.Range(-0.3, 0.6), r.Range(-1, 1))).Norm; var side = V3.Cross(ld, (Up + new V3(r.Range(-0.4, 0.4), 0, r.Range(-0.4, 0.4))).Norm).Norm;
                        Trees.FigLeaf(leaf, V3Lerp(P[i - 1], P[i], r.Next()) + ld * 0.02, ld, side, r.Range(0.06, 0.09), r.Range(0.06, 0.09), new V3(r.Next(), 0.4 * r.Next(), 0.42));
                    }
            }
        }

        /// A cushion of small leaves: thyme (flat), sage and the grey herbs (domed).
        static void Cushion(Part part, V3 at, double rad, double height, Rng r, double detail, double kind)
        {
            int n = (int)(Math.Min(170, 50 + 900 * rad * rad) * detail); double h = rad * height; double shoot = r.Next();
            double squash = r.Range(0.7, 1.0), ya = r.Range(0, 6.28);
            for (int i = 0; i < n; i++)
            {
                double a = r.Range(0, 6.28), rr = Math.Sqrt(r.Next()) * rad; double x = Math.Cos(a) * rr, z = Math.Sin(a) * rr * squash;
                double xr = x * Math.Cos(ya) - z * Math.Sin(ya), zr = x * Math.Sin(ya) + z * Math.Cos(ya);
                double k = 1 - (rr / rad) * (rr / rad); var nrm = new V3(xr / rad, 0.35 + height * k, zr / rad).Norm;
                var basep = at + new V3(xr, h * k * r.Range(0.75, 1.0), zr);
                var d = (nrm + new V3(r.Range(-0.5, 0.5), r.Range(-0.2, 0.5), r.Range(-0.5, 0.5))).Norm;
                var side = V3.Cross(d, new V3(r.Range(-1, 1), r.Range(-1, 1), r.Range(-1, 1)).Norm).Norm;
                double len = (kind > 0.8 ? 0.085 : 0.045) * r.Range(0.7, 1.3) / Math.Sqrt(detail) * (0.6 + 2.2 * rad);
                Trees.Blade(part, basep, d, side, len, len * (kind > 0.8 ? 0.42 : 0.5), new V3(r.Next(), 0.4 * r.Next() * r.Next(), Clamp(kind - 0.08 + 0.12 * shoot)));
            }
        }

        /// A thistle: a stiff branched stalk, spined leaves shrinking up it, a pale mauve head on each branch.
        static void Thistle(Part herb, Part flower, V3 at, double h, Rng r)
        {
            int stalks = 1 + r.Int(3); var w = new V3(r.Next(), r.Range(0.2, 0.7), 0.95);
            for (int s = 0; s < stalks; s++)
            {
                var d = (Up + new V3(r.Range(-0.3, 0.3), 0, r.Range(-0.3, 0.3)) * (s == 0 ? 0.5 : 1.3)).Norm; double len = h * (s == 0 ? 1 : r.Range(0.5, 0.85));
                var P = new List<V3>(); var R = new List<double>(); var p = at;
                int n = 6; for (int k = 0; k <= n; k++) { P.Add(p); R.Add(0.007 * (1 - 0.6 * k / n)); d = (d + new V3(r.Range(-0.08, 0.08), 0.05, r.Range(-0.08, 0.08))).Norm; p = p + d * (len / n); }
                Tube(herb, P, R, 3, 1, new V3(1, 0, 0.3).Norm, w);
                int leaves = 7 + r.Int(6);
                for (int k = 0; k < leaves; k++)
                {
                    double t = r.Next() * 0.85; var bp = V3Lerp(P[(int)(t * n)], P[Math.Min(n, (int)(t * n) + 1)], t * n - (int)(t * n));
                    double a = r.Range(0, 6.28); var ld = (new V3(Math.Cos(a), r.Range(0.1, 0.7), Math.Sin(a))).Norm; double ll = h * 0.24 * (1 - 0.75 * t);
                    // a midrib with narrowing pairs of spined lobes, drooping toward its tip
                    var lp = bp; var dir = ld; const int lobes = 5;
                    for (int q = 0; q < lobes; q++)
                    {
                        double f = 1 - q / (lobes + 1.0), seg = ll / lobes; var sd = V3.Cross(dir, Up).Norm; Trees.Blade(herb, lp, dir, sd, seg * 1.5, ll * 0.05 * f + 0.002, w);
                        foreach (int sg in new[] { -1, 1 }) { var od = (sd * sg + dir * r.Range(0.3, 0.7) + Up * r.Range(-0.1, 0.35)).Norm; Trees.Blade(herb, lp, od, V3.Cross(od, Up).Norm, ll * 0.27 * f * r.Range(0.7, 1.2), ll * 0.055 * f + 0.0015, w); }
                        lp = lp + dir * seg; dir = (dir - Up * r.Range(0.08, 0.25)).Norm;
                    }
                }
                var top = P[n];
                for (int k = 0; k < 9; k++) { var bd = (d + new V3(r.Range(-0.6, 0.6), r.Range(0, 0.4), r.Range(-0.6, 0.6))).Norm; Trees.Blade(flower, top, bd, V3.Cross(bd, new V3(0.3, 0.2, 0.9)).Norm, 0.035 + 0.02 * r.Next(), 0.02, new V3(r.Next(), 0, 1)); }
            }
        }

        /// One small flower: a hair of a stalk and five petals, face up and a little toward the light.
        static void Bloom(Part herb, Part flower, V3 at, double h, Rng r, int kind)
        {
            var d = (Up + new V3(r.Range(-0.35, 0.35), 0, r.Range(-0.35, 0.35))).Norm; var top = at + d * h;
            Trees.Blade(herb, at - d * (h * 0.3), d, V3.Cross(d, new V3(r.Range(-1, 1), 0.1, r.Range(-1, 1))).Norm, h * 1.3, 0.012, new V3(r.Next(), 0.2, 0.3));
            var u = V3.Cross(d, new V3(0.31, 0.2, 0.93)).Norm; var v = V3.Cross(d, u); double a0 = r.Range(0, 6.28), s = r.Range(0.011, 0.02); var w = new V3(r.Next(), 0, kind);
            for (int k = 0; k < 5; k++)
            {
                double a = a0 + k * 1.2566; var pd = (u * Math.Cos(a) + v * Math.Sin(a) + d * 0.35).Norm; var ps = V3.Cross(d, pd).Norm * -1.0;
                Trees.Blade(flower, top - pd * (s * 0.25), pd, ps, s, s * 0.8, w);
            }
        }

        /// A cushion of moss: a low uneven dome, half sunk, hugging whatever it sits on.
        static void MossCushion(Part part, Ctx c, V2 p, double rad, Rng r, double damp, double tall = 1, V3? weights = null)
        {
            int rings = 4, seg = 9; int i0 = part.P.Count; double h = rad * r.Range(0.35, 0.7) * tall, sq = r.Range(0.65, 1.0), ya = r.Range(0, 6.28), ph = r.Range(0, 6.28);
            var w = weights ?? new V3(r.Next(), Clamp(damp * r.Range(0.6, 1.2)), 0); double gy = c.ground(p);
            part.P.Add(new V3(p.X, gy + h, p.Y)); part.N.Add(Up); part.UV.Add(new V2(0.5, 0.5)); part.W.Add(w);
            for (int k = 1; k <= rings; k++) for (int j = 0; j < seg; j++)
                {
                    double t = (double)k / rings, a = 2 * Math.PI * j / seg, lump = 1 + 0.16 * Math.Sin(a * 3 + ph) + 0.1 * Math.Sin(a * 5 + ph * 2);
                    double rr = rad * Math.Sin(t * Math.PI / 2) * lump; double x = Math.Cos(a) * rr, z = Math.Sin(a) * rr * sq;
                    var q = new V2(p.X + x * Math.Cos(ya) - z * Math.Sin(ya), p.Y + x * Math.Sin(ya) + z * Math.Cos(ya));
                    double y = c.ground(q) + h * Math.Cos(t * Math.PI / 2) - (k == rings ? 0.03 : 0);
                    var n = new V3(q.X - p.X, rad * (1.15 - t) * 1.2 + 0.02, q.Y - p.Y).Norm;
                    part.P.Add(new V3(q.X, y, q.Y)); part.N.Add(n); part.UV.Add(new V2(0.5 + x, 0.5 + z)); part.W.Add(w);
                }
            // seen from above the ring runs counter-clockwise in (x, z) with z = plan y, which is clockwise about +Y: wind to face up
            for (int j = 0; j < seg; j++) { part.Tri.Add(i0); part.Tri.Add(i0 + 1 + (j + 1) % seg); part.Tri.Add(i0 + 1 + j); }
            for (int k = 1; k < rings; k++) for (int j = 0; j < seg; j++)
                {
                    int a = i0 + 1 + (k - 1) * seg + j, b = i0 + 1 + (k - 1) * seg + (j + 1) % seg, a2 = a + seg, b2 = b + seg;
                    part.Tri.Add(a); part.Tri.Add(b); part.Tri.Add(a2); part.Tri.Add(b); part.Tri.Add(b2); part.Tri.Add(a2);
                }
        }
    }
}
