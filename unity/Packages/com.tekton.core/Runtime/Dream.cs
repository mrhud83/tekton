// Dreams the map (docs/DREAM.md): every mapped thing becomes its island self while streets and
// outlines stay exactly where the map has them. Role() names the identity chosen for a street or a
// lot, so other systems can ask; Build() makes the four that change the feel most:
//  - the wide road: an old processional way of great flags half lost in turf, or a dry stony stream
//    bed with the worn path kept beside it;
//  - dry-stone banks and low tumbled garden walls along mapped road and lot edges, wandering, sagging,
//    collapsed in places, with a gap and a jamb stone at every door, drive and joining street;
//  - the turning place at a dead end as a threshing floor; a mapped loop as a grove with one old stone;
//  - the open lot as a meadow: drifts of long grass, one thorn tree, a desire path left bare.
// Nothing here is a building: only stones, growth and marks on the ground. All stone is written into
// the ground material as bare rock (as Props does), grass as Plants.Tuft.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public static class Dream
    {
        static readonly V3 Up = new V3(0, 1, 0);
        public const int Budget = 400000;
        /// Triangles the last Build added.
        public static int LastTriangles;

        // ------------------------------------------------------------------ identities
        /// What this street is on the island. Stable for a street id and seed.
        public static string Role(Street st, ulong seed = 0)
        {
            ulong h = Rng.Hash($"dream|{st.Id}|{seed}") % 100;
            string tag = st.Tag ?? "";
            if (st.Kind == "trail") return tag.StartsWith("steps") ? "rock-stair" : tag.StartsWith("ped") ? "paved-court" : h < 60 ? "goat-path" : "pilgrim-path";
            if (tag.StartsWith("drive")) return "garden-path";
            if (tag.StartsWith("aisle")) return "meadow-track";
            if (tag.StartsWith("alley")) return "back-lane";
            if (IsLoop(st)) return "grove-ring";
            if (st.Kind == "main" || st.Width >= 8) return h < 55 ? "processional-way" : "dry-streambed";
            return h < 65 ? "sunken-lane" : "walled-lane";
        }

        /// What this lot is on the island: by its mapped kind, its size and the seed.
        public static string Role(Lot lot, ulong seed = 0)
        {
            var c = Geo.Centroid(lot.Ring); double area = Math.Abs(Geo.Area(lot.Ring));
            ulong h = Rng.Hash($"dream|lot:{c.X:0},{c.Y:0}|{seed}") % 100;
            switch (lot.Kind)
            {
                case "yard": return area < 250 ? "herb-garth" : "walled-garden";
                case "wood": return "wild-wood";
                case "green": case "lawn": return area > 3000 ? "common" : h < 50 ? "grove" : "misty-meadow";
                default: return area < 150 ? "herb-garth" : area > 1500 && h < 30 ? "salt-pan" : "misty-meadow";
            }
        }

        static bool IsLoop(Street st) => st.Line.Count > 5 && (st.Line[0] - st.Line[st.Line.Count - 1]).Len < 1.5 && Geo.Length(st.Line) < 130;

        // ------------------------------------------------------------------ build
        sealed class Ctx
        {
            public MeshBuilder Mb; public Plan Plan; public Slice Slice; public ulong Seed; public Func<V2, double> G;
            public List<(V3 at, V3 outward, double width, string id)> Doors; public List<(V2 at, double radius)> Keep;
            public List<Street> Streets = new List<Street>(); public int Start; public double Reach; public ValueNoise N;
            public int Used => Mb.Triangles - Start; public int Limit;
            /// Opens a phase that may spend `share` of the budget more (never past the whole).
            public void Phase(double share) { Limit = Math.Min(Budget - 1500, Used + (int)(Budget * share)); }
            public bool Spent => Used > Limit;
            public V3 On(V2 p, double lift = 0) => new V3(p.X, G(p) + lift, p.Y);

            /// Nearest mapped building wall, or 0 inside one.
            public double BuildingDist(V2 p, double cap = 6)
            {
                double best = cap;
                foreach (var b in Plan.Near(p, cap))
                {
                    var r = b.Ring; if (Geo.Inside(r, p)) return 0;
                    for (int i = 0; i < r.Count; i++) { var d = Geo.SegDist(p, r[i], r[(i + 1) % r.Count], out _); if (d < best) best = d; }
                }
                return best;
            }
            /// On a street (other than `own`), with `pad` metres to spare.
            public bool OnStreet(V2 p, Street own, double pad)
            {
                foreach (var st in Streets) if (st != own && Geo.LineDist(p, st.Line, out _, out _) < st.Width / 2 + pad) return true;
                return false;
            }
            /// In the way from a door to the street, or where something already stands.
            public bool DoorWay(V2 p, double pad)
            {
                foreach (var d in Doors)
                {
                    var a = new V2(d.at.X, d.at.Z); var o = new V2(d.outward.X, d.outward.Z);
                    if ((p - a).Len < 16 && Geo.SegDist(p, a, a + o * 14, out _) < d.width / 2 + pad) return true;
                }
                return false;
            }
            /// Nearest mapped lot edge (lots big enough to be walled), capped.
            public double LotEdge(V2 p, double cap)
            {
                double best = cap;
                foreach (var l in Slice.Lots)
                {
                    var r = l.Ring; if (Math.Abs(Geo.Area(r)) < 60) continue;
                    for (int i = 0; i < r.Count; i++) { var d = Geo.SegDist(p, r[i], r[(i + 1) % r.Count], out _); if (d < best) best = d; }
                }
                return best;
            }
            /// Where walls already stand, so that two never run side by side (lots that share an edge share its wall).
            public readonly List<V2> WallAt = new List<V2>();
            public bool Walled(V2 p, double within, int upTo)
            {
                for (int i = 0; i < upTo; i++) if ((WallAt[i] - p).Len < within) return true;
                return false;
            }
            public bool Kept(V2 p, double pad)
            {
                foreach (var k in Keep) if ((p - k.at).Len < k.radius + pad) return true;
                return false;
            }
        }

        public static void Build(MeshBuilder mb, Plan plan, Slice slice, ulong seed, Func<V2, double> ground,
            List<(V3 at, V3 outward, double width, string id)> doors, List<(V2 at, double radius)> keepOut)
        {
            var x = new Ctx { Mb = mb, Plan = plan, Slice = slice, Seed = seed, G = ground, Doors = doors ?? new List<(V3, V3, double, string)>(), Keep = keepOut ?? new List<(V2, double)>(), Start = mb.Triangles, N = new ValueNoise(seed ^ 0xD4EA3UL) };
            x.Reach = Math.Max(20, (slice.Radius > 0 ? slice.Radius : 70) - 12);
            foreach (var st in plan.World.Streets) if (Geo.LineDist(slice.Centre, st.Line, out _, out _) < x.Reach + 20) x.Streets.Add(st);
            // nearest first, so that a tight budget is spent where it is seen
            x.Streets.Sort((a, b) => { int k = Geo.LineDist(slice.Centre, a.Line, out _, out _).CompareTo(Geo.LineDist(slice.Centre, b.Line, out _, out _)); return k != 0 ? k : string.CompareOrdinal(a.Id, b.Id); });

            x.Phase(0.08); foreach (var st in x.Streets) TurningPlace(x, st);
            x.Phase(0.2);
            foreach (var st in x.Streets)
            {
                string role = Role(st, seed);
                if (role == "processional-way") Processional(x, st);
                else if (role == "dry-streambed") Streambed(x, st);
            }
            // walls: the road edges, then the lot edges
            x.Phase(0.34);
            foreach (var st in x.Streets)
            {
                string role = Role(st, seed);
                bool bank = role == "sunken-lane"; if (!bank && role != "walled-lane" && role != "processional-way" && role != "dry-streambed") continue;
                double len = Geo.Length(st.Line), off = st.Width / 2 + (bank ? 0.75 : 1.0);
                for (int side = -1; side <= 1; side += 2)
                {
                    int sd = side;
                    Wall(x, s => { var p = Geo.At(st.Line, s, out var d); return (p + d.Perp * (sd * off), d); }, len, $"{st.Id}|{side}", bank ? 0.85 : 0.6, st, bank ? sd : 0, 1.9, 6, sd);
                }
            }
            x.Phase(0.16);
            foreach (var lot in slice.Lots)
            {
                var ring = Geo.Ccw(lot.Ring); var line = new List<V2>(ring) { ring[0] }; var c = Geo.Centroid(ring);
                if (Math.Abs(Geo.Area(ring)) < 60) continue;
                Wall(x, s => { var p = Geo.At(line, s, out var d); return (p + d.Perp * 0.35, d); }, Geo.Length(line), $"lot:{c.X:0},{c.Y:0}", 0.55, null, 0, 1.25);
            }
            x.Phase(0.2); foreach (var lot in slice.Lots) Meadow(x, lot);
            x.Phase(0.02); Cairns(x);
            LastTriangles = x.Used;
            if (Environment.GetEnvironmentVariable("TEKTON_DREAM_LOG") != null) Console.Error.WriteLine($"dream: {x.Used} triangles");
        }

        // ------------------------------------------------------------------ walls and banks
        /// A dry-stone wall along a path: two faces of big stones, a smaller course, a cope here and
        /// there. It wanders off its line, sags and rises, falls to a spill of stones in places, and
        /// stops with a taller jamb stone at every door way, joining street and standing thing.
        /// `mossSide` is the side the growth favours (0: either). `clear` is how far it keeps from a house wall.
        static void Wall(Ctx x, Func<double, (V2 p, V2 dir)> path, double len, string id, double height, Street own, int mossSide, double clear, double minRun = 3.2, int outSide = 0)
        {
            var r = Rng.For("wall:" + id, x.Seed, Purpose.Structure); var rv = Rng.For("wall:" + id, x.Seed, Purpose.Vegetation);
            double key = Rng.Hash(id) % 4096 * 0.61; var c = x.Slice.Centre; const double ds = 0.42;
            // first where it may stand: runs between gaps, and no run too short to be a wall
            var S = new List<(double s, V2 q, V2 dir, double far)>(); var solid = new List<bool>(); int others = x.WallAt.Count;
            for (double s = r.Range(0, ds); s < len; s += ds * r.Range(0.9, 1.12))
            {
                var (p0, dir) = path(s); double far = (p0 - c).Len;
                if (far > x.Reach + 3) { if (S.Count > 0 && solid[solid.Count - 1]) { S.Add((s, p0, dir, far)); solid.Add(false); } continue; }
                // it wanders: a slow drift away from the road, a quicker weave, a stone-to-stone wobble
                double drift = x.N.At(s * 0.03, key + 77); drift = outSide != 0 ? outSide * 1.5 * drift * drift : (drift - 0.5) * 1.0;
                var q = p0 + dir.Perp * (drift + (x.N.At(s * 0.11, key + 3) - 0.5) * 0.8 + (x.N.At(s * 0.5, key + 31) - 0.5) * 0.12);
                // whole stretches are gone, robbed for other walls long ago; a road wall gives way to a lot's own wall
                bool gone = x.N.At(s * 0.022, key + 101) < 0.3 || (own != null && x.LotEdge(q, 3) < 2.6);
                bool open = gone || far > x.Reach || x.Walled(q, 2.2, others) || x.BuildingDist(q, 3) < clear || x.OnStreet(q, own, own != null ? 0.7 : 0.15) || x.DoorWay(q, 0.9) || x.Kept(q, 0.5)
                    || (own != null && Geo.LineDist(q, own.Line, out _, out _) < own.Width / 2 + 0.2);
                S.Add((s, q, dir, far)); solid.Add(!open);
            }
            for (int i = 0; i < S.Count;)
            {
                int j = i; while (j < S.Count && solid[j] == solid[i]) j++;
                if (solid[i] && S[j - 1].s - S[i].s < minRun) for (int k = i; k < j; k++) solid[k] = false;
                i = j;
            }
            for (int i = 0; i < S.Count; i++)
            {
                if (!solid[i]) continue;
                if (x.Spent) return;
                var (s, q, dir, far) = S[i]; var perp = dir.Perp; x.WallAt.Add(q);
                bool first = i == 0 || !solid[i - 1], last = i == S.Count - 1 || !solid[i + 1];
                bool near = far < 32; int nu = near ? 7 : 6, nv = near ? 4 : 3;
                double fall = Sm((x.N.At(s * 0.045, key + 9.1) - 0.2) / 0.16);                  // 0: fallen, 1: standing
                double h = height * (0.45 + 0.95 * x.N.At(s * 0.07, key)) * (0.22 + 0.78 * fall);
                double lean = (x.N.At(s * 0.05, key + 17) - 0.5) * 0.36, y0 = x.G(q), yb = y0 - 0.06;
                if ((first || last) && far < x.Reach - 2) Jamb(x, q, r);
                double[] size = { 0.27, 0.23, 0.2 }, flat = { 0.74, 0.68, 0.58 };
                for (int k = 0; k < 3; k++)
                {
                    if (k > 0 && yb - y0 > h - 0.08) break;
                    double sy = size[k] * flat[k], half = 0.25 * (1 - 0.2 * k);
                    bool cope = k == 2 || (yb - y0 + 1.45 * sy > h && k > 0);
                    for (int f = -1; f <= 1; f += 2)
                    {
                        if (cope && f > 0) break;
                        if (k > 0 && r.Chance(0.12)) continue;                                    // a stone gone from the upper courses
                        var at = q + dir * (r.Range(-0.1, 0.1) + (k == 1 ? ds * 0.5 : 0)) + perp * ((cope ? r.Range(-0.06, 0.06) : f * half) + lean * (yb - y0) + r.Range(-0.04, 0.04));
                        Props.Rock(x.Mb, new V3(at.X, yb + 0.78 * sy + r.Range(-0.02, 0.02), at.Y), size[k] * r.Range(0.85, 1.22), r, nu, nv, 0, flat[k] * r.Range(0.85, 1.15));
                    }
                    yb += 1.42 * sy;
                }
                // where it has fallen, its stones lie spilled to the lower side and the grass has them
                if (fall < 0.5)
                {
                    double tilt = x.G(q + perp * 0.8) - x.G(q - perp * 0.8); int dirSide = tilt < 0 ? 1 : -1;
                    int n = 1 + r.Int(3);
                    for (int k = 0; k < n; k++)
                    {
                        var at = q + dir * r.Range(-0.3, 0.3) + perp * (dirSide * r.Range(0.35, 1.5) * (r.Chance(0.8) ? 1 : -0.6));
                        if (x.OnStreet(at, null, 0.1) || x.DoorWay(at, 0.4) || x.BuildingDist(at, 2) < 0.3) continue;
                        Props.Rock(x.Mb, x.On(at), r.Range(0.09, 0.24), r, 6, 3, 0.35, 0.6);
                    }
                }
                // growth in runs at the foot, on one side more than the other, and thick where the wall has fallen
                double grow = x.N.At(s * 0.16, key + 53) + (fall < 0.5 ? 0.25 : 0);
                if (grow > 0.56 && near || grow > 0.72)
                {
                    int ms = mossSide != 0 ? (rv.Chance(0.85) ? mossSide : -mossSide) : (x.N.At(s * 0.03, key + 71) > 0.5 ? 1 : -1);
                    var at = q + perp * (ms * rv.Range(0.3, 0.62)) + dir * rv.Range(-0.2, 0.2);
                    if (!x.OnStreet(at, null, 0.05) && !x.DoorWay(at, 0.3))
                        Plants.Tuft(x.Mb, x.On(at, -0.02), rv.Range(0.16, 0.2 + 0.3 * (grow - 0.5)), rv, near ? 0.32 : 0.18, x.G);
                }
            }
        }

        /// The taller stone a wall ends on at a gap: an upright, a little off true, a chock at its foot.
        static void Jamb(Ctx x, V2 q, Rng r)
        {
            if (r.Chance(0.25)) return;
            Props.Rock(x.Mb, x.On(q, 0.22), r.Range(0.24, 0.31), r, 8, 5, 0.25, r.Range(1.5, 2.3));
            var a = r.Range(0, 6.28); Props.Rock(x.Mb, x.On(q + new V2(Math.Cos(a), Math.Sin(a)) * 0.36), r.Range(0.1, 0.17), r, 6, 3, 0.3, 0.6);
        }

        // ------------------------------------------------------------------ the wide road
        /// An old processional way: three loose files of great flags down the road, present in
        /// stretches and gone in others, where the turf has come in from the edges; a broken line of
        /// stumpy kerb stones.
        static void Processional(Ctx x, Street st)
        {
            var r = Rng.For("way:" + st.Id, x.Seed, Purpose.Wear); var rv = Rng.For("way:" + st.Id, x.Seed, Purpose.Vegetation);
            double len = Geo.Length(st.Line), hw = st.Width / 2, key = Rng.Hash(st.Id) % 4096 * 0.43; var c = x.Slice.Centre;
            double fileGap = Math.Min(1.45, (hw - 0.9) / 1.5);
            for (int file = -1; file <= 1; file++)
                for (double s = r.Range(0, 2); s < len;)
                {
                    double l = r.Range(0.9, 2.2) * (file == 0 ? 1.15 : 1), w = fileGap * r.Range(0.9, 1.06);
                    var p = Geo.At(st.Line, s + l / 2, out var d); s += l * 0.97 + r.Range(0.0, 0.07);
                    if ((p - c).Len > x.Reach || x.Spent) continue;
                    // kept in stretches: best down the middle file, lost towards the edges
                    if (x.N.At(s * 0.055, key + file * 7.3) < 0.44 + 0.08 * Math.Abs(file)) continue;
                    var q = p + d.Perp * (file * fileGap + (x.N.At(s * 0.05, key + 40) - 0.5) * 0.7 + r.Range(-0.05, 0.05));
                    if (x.BuildingDist(q, 2) < 0.7) continue;
                    Slab(x, q, (d + d.Perp * r.Range(-0.05, 0.05)).Norm, l, w, r, r.Range(0.004, 0.035), 5.5);
                }
            for (int side = -1; side <= 1; side += 2)
                for (double s = r.Range(0, 2); s < len; s += r.Range(0.5, 1.0))
                {
                    var p = Geo.At(st.Line, s, out var d); if ((p - c).Len > x.Reach || x.Spent) continue;
                    double lost = x.N.At(s * 0.07, key + 90 + side);
                    var q = p + d.Perp * (side * (hw - 0.35 + (x.N.At(s * 0.13, key + 60 + side) - 0.5) * 0.5));
                    bool clear = x.BuildingDist(q, 2) > 0.8 && !x.OnStreet(q, st, 0.5) && !x.DoorWay(q, 0.7) && !x.Kept(q, 0.4);
                    if (clear && lost > 0.5) Props.Rock(x.Mb, x.On(q, 0.03), r.Range(0.2, 0.36), r, 7, 4, 0.35, r.Range(0.55, 0.95));
                    // the turf comes in from the edge where the kerb is gone
                    if (clear && lost < 0.42 && rv.Chance(0.7))
                    {
                        int n = 1 + rv.Int(3);
                        for (int k = 0; k < n; k++)
                        {
                            var g = q - d.Perp * (side * rv.Range(0.2, 0.3 + (0.42 - lost) * 5)) + d * rv.Range(-0.6, 0.6);
                            if (x.DoorWay(g, 0.4) || x.OnStreet(g, st, 0.3)) continue;
                            Plants.Tuft(x.Mb, x.On(g, -0.02), rv.Range(0.14, 0.34), rv, 0.28, x.G);
                        }
                    }
                }
        }

        /// A dry stream bed: a meandering band of water-worn stone down one half of the road, coarse in
        /// its middle and fine at its edges, with a few flat crossing stones; the path keeps the other half.
        static void Streambed(Ctx x, Street st)
        {
            var r = Rng.For("bed:" + st.Id, x.Seed, Purpose.Wear); var rv = Rng.For("bed:" + st.Id, x.Seed, Purpose.Vegetation);
            double len = Geo.Length(st.Line), hw = st.Width / 2, key = Rng.Hash(st.Id) % 4096 * 0.47; var c = x.Slice.Centre;
            int bedSide = Rng.Hash("bedside" + st.Id) % 2 == 0 ? 1 : -1;
            for (double s = 0; s < len; s += r.Range(0.04, 0.09))
            {
                var p = Geo.At(st.Line, s, out var d); if ((p - c).Len > x.Reach || x.Spent) continue;
                double half = 0.9 + 0.9 * x.N.At(s * 0.08, key + 20), mid = bedSide * Math.Max(0.9 + half, hw - 2.0 + (x.N.At(s * 0.04, key) - 0.5) * 2.4);
                double u = r.Range(-1, 1) * Math.Pow(r.Next(), 0.35);                              // a little thicker in the middle
                var q = p + d.Perp * (mid + u * half);
                if (Math.Abs(mid + u * half) > hw - 0.2 || x.BuildingDist(q, 2) < 0.6 || x.DoorWay(q, 0.5) || x.OnStreet(q, st, 0.2)) continue;
                double big = 1 - Math.Abs(u);
                if (r.Chance(0.05) && big > 0.3) Slab(x, q, (d + d.Perp * r.Range(-0.5, 0.5)).Norm, r.Range(0.6, 1.1), r.Range(0.45, 0.7), r, r.Range(0.02, 0.05));
                else if (r.Chance(0.012) && big > 0.3) Props.Rock(x.Mb, x.On(q, 0.02), r.Range(0.3, 0.55), r, 10, 6, 0.45, r.Range(0.45, 0.65));   // a boulder the water left
                else Props.Rock(x.Mb, x.On(q), 0.04 + 0.2 * (0.35 + 0.65 * big) * Math.Pow(r.Next(), 2.2), r, 6, 3, 0.42, r.Range(0.4, 0.62));
                if (Math.Abs(u) > 0.8 && rv.Chance(0.05) && x.N.At(s * 0.12, key + 77) > 0.5) Plants.Tuft(x.Mb, x.On(q, -0.02), rv.Range(0.18, 0.4), rv, 0.28, x.G);
            }
        }

        // ------------------------------------------------------------------ turning places
        /// A road that ends in nothing is a turning place: a threshing floor, a round of fitted flags
        /// worn hollow about a hub stone, with a broken ring of low kerb stones open to the road. A
        /// mapped loop is a grove ring: its middle keeps one old stone and its growth.
        static void TurningPlace(Ctx x, Street st)
        {
            var c = x.Slice.Centre; string tag = st.Tag ?? "";
            if (IsLoop(st))
            {
                var m = Geo.Centroid(st.Line); double rad = 1e9; foreach (var p in st.Line) rad = Math.Min(rad, (p - m).Len);
                rad -= st.Width / 2 + 0.6;
                if (rad < 1.2 || (m - c).Len > x.Reach || x.BuildingDist(m, 3) < 1.5) return;
                var r = Rng.For("grove:" + st.Id, x.Seed, Purpose.Props);
                var at = m + new V2(r.Range(-0.3, 0.3), r.Range(-0.3, 0.3)) * rad;
                Props.Rock(x.Mb, x.On(at, 0.5), r.Range(0.42, 0.55), r, 12, 8, 0.25, r.Range(2.0, 2.7));     // the one old stone
                x.Keep.Add((at, 0.8));
                for (int k = 0; k < 7; k++) { double a = r.Range(0, 6.28), d = r.Range(0.5, 1.4); Props.Rock(x.Mb, x.On(at + new V2(Math.Cos(a), Math.Sin(a)) * d), r.Range(0.07, 0.2), r, 6, 3, 0.35, 0.6); }
                int nt = (int)(rad * rad * 1.6);
                for (int k = 0; k < nt && k < 60; k++)
                {
                    double a = r.Range(0, 6.28), d = rad * Math.Sqrt(r.Next()) * 0.95; var g = m + new V2(Math.Cos(a), Math.Sin(a)) * d;
                    if (x.N.At(g.X * 0.35, g.Y * 0.35) < 0.4 || (g - at).Len < 0.5) continue;
                    Plants.Tuft(x.Mb, x.On(g, -0.02), r.Range(0.2, 0.5) * (1 - 0.4 * d / rad), r, 0.3, x.G);
                }
                if (rad > 4 && x.Limit - x.Used > 60000) for (int k = 0; k < 3; k++)
                    {
                        double a = r.Range(0, 6.28) + k * 2.1, d = rad * r.Range(0.45, 0.7); var g = m + new V2(Math.Cos(a), Math.Sin(a)) * d;
                        Plants.Olive(x.Mb, x.On(g), r.Range(3.2, 4.6), r, 0.4); x.Keep.Add((g, 0.9));
                    }
                return;
            }
            if (st.Kind == "trail" || tag.StartsWith("drive") || tag.StartsWith("aisle") || tag.StartsWith("alley") || Geo.Length(st.Line) < 25) return;
            for (int e = 0; e < 2; e++)
            {
                int n = st.Line.Count; var end = e == 0 ? st.Line[0] : st.Line[n - 1];
                var into = (e == 0 ? st.Line[0] - st.Line[1] : st.Line[n - 1] - st.Line[n - 2]).Norm;        // the way the road was going
                if ((end - c).Len > x.Reach - 4 || Math.Abs(end.X) > x.Plan.World.Half - 12 || Math.Abs(end.Y) > x.Plan.World.Half - 12) continue;
                bool joined = false;
                foreach (var o in x.Plan.World.Streets) if (o != st && Geo.LineDist(end, o.Line, out _, out _) < o.Width / 2 + 4) { joined = true; break; }
                if (joined) continue;
                var r = Rng.For($"floor:{st.Id}:{e}", x.Seed, Purpose.Props);
                double R = Math.Max(4, Math.Min(7, st.Width * 0.7 + 1.5)); var m = end - into * (R * 0.35);
                R = Math.Min(R, x.BuildingDist(m, 9) - 0.7); if (R < 2.6) continue;
                // the hub, then rounds of flags, each a little lower towards the hub where the treading wore it
                Slab(x, m, into, 1.0, 0.95, r, 0.05);
                for (double rr = 1.05; rr < R - 0.3; rr += 0.92)
                {
                    int cnt = Math.Max(5, (int)(2 * Math.PI * rr / r.Range(0.95, 1.2))); double a0 = r.Range(0, 6.28);
                    for (int k = 0; k < cnt; k++)
                    {
                        double a = a0 + 2 * Math.PI * (k + r.Range(-0.12, 0.12)) / cnt; var rad = new V2(Math.Cos(a), Math.Sin(a));
                        var q = m + rad * (rr + r.Range(-0.08, 0.08));
                        if (x.N.At(q.X * 0.3 + 9, q.Y * 0.3) < 0.2 + 0.25 * rr / R) continue;                // lost to the turf, more at the rim
                        Slab(x, q, rad.Perp, 2 * Math.PI * rr / cnt * r.Range(0.9, 1.02), r.Range(0.8, 0.92), r, r.Range(0.0, 0.03));
                    }
                }
                // the kerb ring, open to the road and at every door way
                int kn = (int)(2 * Math.PI * (R + 0.25) / 0.62); double k0 = r.Range(0, 1);
                for (int k = 0; k < kn; k++)
                {
                    double a = 2 * Math.PI * (k + k0) / kn; var rad = new V2(Math.Cos(a), Math.Sin(a)); var q = m + rad * (R + 0.25 + r.Range(-0.12, 0.12));
                    if (V2.Dot(rad, into) < -0.55 || x.N.At(a * 1.3, R + 5) < 0.3) continue;
                    if (x.BuildingDist(q, 2) < 0.6 || x.DoorWay(q, 0.8) || x.OnStreet(q, st, 0.5) || x.Kept(q, 0.3)) continue;
                    Props.Rock(x.Mb, x.On(q, 0.06), r.Range(0.2, 0.32), r, 7, 4, 0.3, r.Range(0.7, 1.2));
                    if (r.Chance(0.4)) { var g = q + rad * r.Range(0.3, 0.7); if (x.BuildingDist(g, 2) > 0.5 && !x.DoorWay(g, 0.4)) Plants.Tuft(x.Mb, x.On(g, -0.02), r.Range(0.18, 0.42), r, 0.3, x.G); }
                }
                x.Keep.Add((m, R * 0.6));
            }
        }

        // ------------------------------------------------------------------ the open lot
        /// The open lot as a meadow in the mist: long grass in dense-cored drifts with bare stretches
        /// between, a desire path to the nearest street left bare, and one thorn tree with a stone at its foot.
        static void Meadow(Ctx x, Lot lot)
        {
            string role = Role(lot, x.Seed); if (role == "salt-pan" || role == "wild-wood") role = "misty-meadow";   // not built yet: see docs/DREAM.md
            var ring = lot.Ring; var m = Geo.Centroid(ring); double area = Math.Abs(Geo.Area(ring)); var c = x.Slice.Centre;
            if (area < 60) return;
            string id = $"lot:{m.X:0},{m.Y:0}"; var r = Rng.For(id, x.Seed, Purpose.Vegetation);
            // the desire path: from the middle to the nearest street
            V2 gate = m; double bd = 1e9;
            foreach (var st in x.Streets) { var d = Geo.LineDist(m, st.Line, out int sg, out double t); if (d < bd) { bd = d; gate = V2.Lerp(st.Line[sg], st.Line[sg + 1], t); } }
            V2 tree = m; bool hasTree = false;
            if (role != "herb-garth" && Geo.Inside(ring, m) && x.Limit - x.Used > 45000)
            {
                for (int t = 0; t < 12 && !hasTree; t++)
                {
                    var q = m + new V2(r.Range(-1, 1), r.Range(-1, 1)) * (Math.Sqrt(area) * 0.22 * (t + 1) / 6.0);
                    if (!Geo.Inside(ring, q) || (q - c).Len > x.Reach - 3 || x.BuildingDist(q, 4) < 2.5 || x.OnStreet(q, null, 2.0) || x.DoorWay(q, 1.5) || x.Kept(q, 1.5) || Geo.SegDist(q, m, gate, out _) < 1.6) continue;
                    tree = q; hasTree = true;
                }
            }
            if (hasTree)
            {
                Plants.Olive(x.Mb, x.On(tree), r.Range(3.0, 4.2), r, 0.5); x.Keep.Add((tree, 1.0));
                double a = r.Range(0, 6.28); var sq = tree + new V2(Math.Cos(a), Math.Sin(a)) * r.Range(1.1, 1.6);
                Props.Rock(x.Mb, x.On(sq, 0.05), r.Range(0.3, 0.42), r, 9, 5, 0.35, 0.55);
            }
            double x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9;
            foreach (var p in ring) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
            double step = role == "herb-garth" ? 0.8 : 1.05, ph = Rng.Hash(id) % 997 * 0.13;
            for (double py = y0; py < y1; py += step)
                for (double px = x0; px < x1; px += step)
                {
                    var q = new V2(px + r.Range(-0.45, 0.45), py + r.Range(-0.45, 0.45));
                    double far = (q - c).Len; if (far > x.Reach || x.Spent) continue;
                    // drifts: a slow field picks the stretches that grow, a finer one thickens their cores
                    double slow = x.N.At(q.X * 0.07 + ph, q.Y * 0.07), fine = x.N.At(q.X * 0.31, q.Y * 0.31 + ph);
                    double grow = slow * 0.75 + fine * 0.25 + (hasTree ? 0.22 * Math.Max(0, 1 - (q - tree).Len / 4) : 0);
                    if (grow < 0.5 || !Geo.Inside(ring, q)) continue;
                    if (Geo.SegDist(q, m, gate, out _) < 0.85 + 0.5 * fine) continue;
                    if (x.BuildingDist(q, 2) < 0.35 || x.OnStreet(q, null, 0.25) || x.DoorWay(q, 0.6) || x.Kept(q, 0.2)) continue;
                    if (far > 34 && r.Chance(0.5)) continue;
                    Plants.Tuft(x.Mb, x.On(q, -0.02), 0.2 + 0.9 * (grow - 0.5) + r.Range(0, 0.1), r, far < 30 ? 0.3 : 0.16, x.G);
                }
        }

        // ------------------------------------------------------------------ crossroads
        /// Where one street ends on another, sometimes a small cairn stands off the track in the corner.
        static void Cairns(Ctx x)
        {
            var c = x.Slice.Centre;
            foreach (var st in x.Streets)
            {
                if (st.Kind == "trail" || (st.Tag ?? "").StartsWith("aisle")) continue;
                for (int e = 0; e < 2; e++)
                {
                    int n = st.Line.Count; var end = e == 0 ? st.Line[0] : st.Line[n - 1]; var into = (e == 0 ? st.Line[0] - st.Line[1] : st.Line[n - 1] - st.Line[n - 2]).Norm;
                    var r = Rng.For($"cairn:{st.Id}:{e}", x.Seed, Purpose.Props);
                    if ((end - c).Len > x.Reach - 4 || !r.Chance(0.4) || x.Spent) continue;
                    Street other = null; foreach (var o in x.Streets) if (o != st && o.Kind != "trail" && Geo.LineDist(end, o.Line, out _, out _) < o.Width / 2 + 1) { other = o; break; }
                    if (other == null) continue;
                    var at = end - into * (other.Width / 2 + r.Range(1.6, 2.4)) + into.Perp * ((r.Chance(0.5) ? 1 : -1) * (st.Width / 2 + r.Range(1.5, 2.3)));
                    if (x.BuildingDist(at, 3) < 1.1 || x.OnStreet(at, null, 0.8) || x.DoorWay(at, 1.0) || x.Kept(at, 0.8)) continue;
                    double hgt = r.Range(0.45, 0.75), y = x.G(at); int layers = 4;
                    for (int l = 0; l < layers; l++)
                    {
                        double t = (double)l / (layers - 1), rr = 0.42 * (1 - t) * (1 - t * 0.3); int cnt = l == layers - 1 ? 1 : (int)(5 - 3 * t);
                        for (int k = 0; k < cnt; k++)
                        {
                            double a = r.Range(0, 6.28); var q = at + new V2(Math.Cos(a), Math.Sin(a)) * (rr * r.Range(0.5, 1));
                            Props.Rock(x.Mb, new V3(q.X, y + 0.06 + hgt * t * 0.85, q.Y), r.Range(0.2, 0.26) * (1 - 0.45 * t), r, 7, 4, 0.1, r.Range(0.5, 0.75));
                        }
                    }
                    x.Keep.Add((at, 0.7));
                }
            }
        }

        // ------------------------------------------------------------------ a flag from the ground function
        static int Vtx(Part part, V3 p, V3 n, V3 w) { part.P.Add(p); part.N.Add(n); part.UV.Add(new V2(p.X, p.Z)); part.W.Add(w); return part.P.Count - 1; }
        static void TriUp(Part part, int a, int b, int c)
        {
            var n = V3.Cross(part.P[b] - part.P[a], part.P[c] - part.P[a]);
            part.Tri.Add(a); if (n.Y >= 0) { part.Tri.Add(b); part.Tri.Add(c); } else { part.Tri.Add(c); part.Tri.Add(b); }
        }

        /// A great worn flag set in the ground, as Props.Flag makes them but from the finished-ground
        /// function: a pinched, swelling outline, a top that follows the lie of the land with its own
        /// small tilt, a rim that goes under the dirt. Bare rock with dust towards the edge.
        static void Slab(Ctx x, V2 at, V2 along, double len, double wid, Rng r, double rise, double square = 2.6)
        {
            var part = x.Mb.Of(Mat.Ground); var perp = along.Perp; int n = (square > 3 ? 20 : 14) + r.Int(5);
            double h0 = x.G(at);
            double gx = (x.G(at + along * 0.3) - x.G(at - along * 0.3)) / 0.6 + r.Range(-0.018, 0.018), gy = (x.G(at + perp * 0.3) - x.G(at - perp * 0.3)) / 0.6 + r.Range(-0.018, 0.018);
            double q1 = r.Range(0, 6.28), q2 = r.Range(0, 6.28), a2 = r.Range(0.04, 0.12), a3 = r.Range(0.03, 0.09);
            double Top(double u, double v) => h0 + rise + gx * u + gy * v;
            int centre = Vtx(part, new V3(at.X, Top(0, 0) + 0.01, at.Y), Up, new V3(0, 0, r.Range(0, 0.25)));
            var fr = new[] { 0.5, 0.8, 0.97, 1.08 }; var ring = new int[4, n];
            for (int i = 0; i < n; i++)
            {
                double a = 2 * Math.PI * (i + r.Range(-0.2, 0.2)) / n, ca = Math.Cos(a), sa = Math.Sin(a);
                double box = Math.Pow(Math.Pow(Math.Abs(ca), square) + Math.Pow(Math.Abs(sa), square), -1 / square), soft = 2.6 / square;
                double rad = box * (1 - 0.12 * soft + soft * a2 * Math.Sin(2 * a + q1) + soft * a3 * Math.Sin(3 * a + q2) + r.Range(-0.02, 0.02));
                for (int k = 0; k < 4; k++)
                {
                    double u = ca * len / 2 * rad * fr[k], v = sa * wid / 2 * rad * fr[k]; var p = at + along * u + perp * v; double y; V3 w; V3 nn = Up;
                    if (k == 0) { y = Top(u, v) + r.Range(-0.004, 0.012); w = new V3(0, 0, r.Range(0, 0.35)); }
                    else if (k == 1) { y = Top(u, v) + r.Range(-0.012, 0.005); w = new V3(0, 0, r.Range(0.15, 0.6)); }
                    else if (k == 2) { y = Math.Min(Top(u, v) - r.Range(0.008, 0.02), x.G(p) - r.Range(0.002, 0.012)); w = new V3(0, 0, r.Range(0.6, 1.0)); }
                    else { y = Math.Min(Top(u, v), x.G(p)) - 0.035; w = new V3(0.5, 0.5, 0); nn = V3.Plan(along * ca + perp * sa, 0.6).Norm; }
                    ring[k, i] = Vtx(part, new V3(p.X, y, p.Y), nn, w);
                }
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                TriUp(part, centre, ring[0, i], ring[0, j]);
                for (int k = 0; k < 3; k++) { TriUp(part, ring[k, i], ring[k + 1, i], ring[k + 1, j]); TriUp(part, ring[k, i], ring[k + 1, j], ring[k, j]); }
            }
        }

        static double Sm(double v) { v = v < 0 ? 0 : v > 1 ? 1 : v; return v * v * (3 - 2 * v); }
    }
}
