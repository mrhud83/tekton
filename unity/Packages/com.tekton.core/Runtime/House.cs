// One building from its real footprint. Footprints over ~45 m2 are split into two or three volumes
// along their long axis, each with its own eave; rear volumes may drop to one storey and carry a
// roof terrace with a pole pergola. Walls are thick lime render over a rubble footing that bulges at
// the base, with a batter and low-frequency lumps applied as one displacement field (so corners stay
// closed). Openings are few, small and deep, under heavy timber lintels. Street fronts get either a
// projecting slab eave on heavy rafters or an irregular stone coping. One heavy timber gallery with
// its own lean-to roof where asked. Every choice comes from the building's stable id and the world
// seed, so the same map and seed always give the same house.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public static class Mat
    {
        public const string Wall = "wall", Roof = "roof", Timber = "timber", Door = "door", Stone = "stone", Dark = "interior", Ground = "ground",
            Pottery = "pottery", Basket = "basket", Linen = "linen", Bark = "bark", Leaf = "leaf", Grass = "grass", Reed = "reed";
    }

    public sealed class HouseParams
    {
        public double FloorMin = 2.8, FloorMax = 3.2, ParapetMin = 0.2, ParapetMax = 0.6, ParapetThick = 0.3;
        public double DoorWMin = 1.0, DoorWMax = 1.1, DoorHMin = 1.9, DoorHMax = 2.0, DoorDepth = 0.45, WinDepth = 0.4;
        public double FootMin = 0.45, FootMax = 0.85, Batter = 0.025, Lumps = 0.035;
        public double SplitArea = 45, EaveChance = 0.6, PergolaChance = 0.5, OpenDoorChance = 0.35, OpenShutterChance = 0.3, GroundWindowChance = 0.5;
    }

    public sealed class Opening { public double U0, U1, V0, V1; public bool Door, Open, Gallery; }

    public sealed class HouseResult
    {
        public List<(V3 at, V3 outward, double width)> Doors = new List<(V3, V3, double)>();
        public double Eave, Floor; public int Floors;
    }

    sealed class Volume { public List<V2> Ring; public List<Edge> Edges = new List<Edge>(); public int Floors; public double Eave, Parapet; public bool Front, Pergola; }

    public static class House
    {
        public static HouseResult Build(MeshBuilder mb, Plan plan, Site site, ulong seed, HouseParams hp = null, bool gallery = false)
        {
            hp ??= new HouseParams();
            var b = site.B; var res = new HouseResult(); var hf = plan.World.Height;
            var rs = Rng.For(b.Id, seed, Purpose.Structure); var rw = Rng.For(b.Id, seed, Purpose.Wear);
            double area = Math.Abs(Geo.Area(b.Ring));
            int floors = b.Height >= 5.0 && !b.Small && area < 400 ? 2 : 1;
            double floorH = rs.Range(hp.FloorMin, hp.FloorMax);
            double ground = site.Ground, floor0 = site.GroundHigh + 0.15, baseY = ground - 0.35;
            double footH = rw.Range(hp.FootMin, hp.FootMax);
            res.Floor = floor0; res.Floors = floors;

            // ---- volumes ----
            var vols = Split(site, area, hp, rs);
            foreach (var v in vols)
            {
                v.Floors = v.Front || vols.Count == 1 ? floors : (floors == 2 && rs.Chance(0.5) ? 1 : floors);
                v.Parapet = rs.Range(hp.ParapetMin, hp.ParapetMax);
                v.Eave = floor0 + v.Floors * floorH + 0.25 + (v.Front ? rs.Range(-0.1, 0.5) : rs.Range(-0.4, 0.8));
            }
            foreach (var v in vols) if (v.Floors == 1 && floors == 2 && vols.Count > 1) v.Pergola = rs.Chance(hp.PergolaChance);
            res.Eave = vols[0].Eave;

            var noise = new ValueNoise(Rng.Hash(b.Id + seed));
            // weathering: 0 keeps its lime, 1 has lost it over large areas (lowest and at corners first)
            double wear = Math.Pow(rw.Next(), 0.7);
            mb.Weights = p =>
            {
                double above = p.Y - hf.At(new V2(p.X, p.Z));
                double n = noise.At3(p.X * 0.9, p.Y * 1.3, p.Z * 0.9) - 0.5;
                double rubble = Clamp01((footH + 0.25 + wear * 0.9 + n * 0.6 - above) / 0.35);
                double patch = noise.At3(p.X * 0.33 + 17, p.Y * 0.45, p.Z * 0.33 - 9) + noise.At3(p.X * 1.1, p.Y * 1.4 + 5, p.Z * 1.1) * 0.25;
                double th = 0.9 - 0.32 * wear + 0.08 * Clamp01(above / 4);
                if (patch > th) rubble = Math.Max(rubble, Clamp01((patch - th) * 7));
                return new V3(rubble, Clamp01(1 - above / 1.1), 0);
            };
            var start = Mark(mb);

            Edge galleryEdge = null;
            if (gallery) foreach (var v in vols) foreach (var e in v.Edges) if (e.Kind == EdgeKind.Front && e.Length >= 4.2 && (galleryEdge == null || e.Length > galleryEdge.Length)) galleryEdge = e;

            foreach (var v in vols)
            {
                foreach (var e in v.Edges)
                {
                    if (e.Length < 0.05) continue;
                    var r = Rng.For(b.Id, seed, Purpose.Structure, 10 + e.Index * 7 + vols.IndexOf(v) * 101);
                    var ops = new List<Opening>();
                    bool eave = e.Kind == EdgeKind.Front && r.Chance(hp.EaveChance);
                    if (e.Kind == EdgeKind.Front) ops = FrontOpenings(e, v.Floors, floorH, hp, r, e == galleryEdge);
                    else if (e.Kind == EdgeKind.Side && e.Length > 3.6 && r.Chance(0.4))
                    {
                        double w = 0.45, u = r.Range(1.0, e.Length - 1.0 - w), vv = v.Floors == 2 && r.Chance(0.6) ? floorH + 1.1 : 1.3;
                        ops.Add(new Opening { U0 = u, U1 = u + w, V0 = vv, V1 = vv + 0.55, Open = r.Chance(0.5) });
                    }
                    double top = v.Eave + (eave ? 0.12 : e.Kind == EdgeKind.Party ? 0.1 : v.Parapet);
                    Facade(mb, e, baseY, floor0, top, ops, hp, r, res, hf);
                    if (e.Kind != EdgeKind.Party) Footing(mb, e, baseY, ground, footH, noise);
                    if (eave) Eave(mb, e, v.Eave, r);
                    else if (e.Kind == EdgeKind.Front) Coping(mb, e, top, hp.ParapetThick, r);
                    if (e == galleryEdge) Gallery(mb, e, floor0 + floorH, v.Eave, ops, r);
                }
                RoofOf(mb, v, hp);
                if (v.Pergola) Pergola(mb, v, Rng.For(b.Id, seed, Purpose.Structure, 900 + vols.IndexOf(v)));
            }

            // one displacement field for the whole building: batter towards the centre and soft lumps
            var c = Geo.Centroid(b.Ring);
            Displace(mb, start, p =>
            {
                double above = p.Y - ground;
                var h = new V2(c.X - p.X, c.Y - p.Z); var inward = h.Len > 0.5 ? h.Norm : new V2(0, 0);
                double bat = hp.Batter * Math.Max(-0.4, above);
                double lx = (noise.At3(p.X * 0.5, p.Y * 0.5, p.Z * 0.5) - 0.5) * 2, ly = (noise.At3(p.X * 0.5 + 31, p.Y * 0.5, p.Z * 0.5) - 0.5) * 2, lz = (noise.At3(p.X * 0.5, p.Y * 0.5 + 57, p.Z * 0.5) - 0.5) * 2;
                return new V3(inward.X * bat + lx * hp.Lumps, ly * hp.Lumps * 0.6, inward.Y * bat + lz * hp.Lumps);
            });
            return res;
        }

        // ---- massing ----
        static List<Volume> Split(Site site, double area, HouseParams hp, Rng r)
        {
            var ring = site.B.Ring;
            // long axis: the direction of the longest edge
            V2 ax = new V2(1, 0); double best = 0;
            foreach (var e in site.Edges) if (e.Length > best) { best = e.Length; ax = e.Dir; }
            double s0 = 1e9, s1 = -1e9; foreach (var p in ring) { var s = V2.Dot(p, ax); s0 = Math.Min(s0, s); s1 = Math.Max(s1, s); }
            int n = area > hp.SplitArea && s1 - s0 > 7 ? (area > 140 && s1 - s0 > 14 ? 3 : 2) : 1;
            var parts = new List<List<V2>> { new List<V2>(ring) };
            if (n > 1)
            {
                parts.Clear(); double prev = s0 - 1;
                for (int k = 1; k <= n; k++)
                {
                    double cut = k == n ? s1 + 1 : s0 + (s1 - s0) * (k + r.Range(-0.15, 0.15)) / n;
                    var part = ClipBand(ring, ax, prev, cut);
                    if (part.Count >= 3 && Math.Abs(Geo.Area(part)) > 4) parts.Add(Geo.Ccw(part));
                    prev = cut;
                }
                if (parts.Count == 0) parts.Add(new List<V2>(ring));
            }
            var vols = new List<Volume>();
            foreach (var part in parts)
            {
                var v = new Volume { Ring = part };
                for (int i = 0; i < part.Count; i++)
                {
                    var e = new Edge { Index = i, A = part[i], B = part[(i + 1) % part.Count], Kind = EdgeKind.Party };
                    var m = V2.Lerp(e.A, e.B, 0.5);
                    foreach (var o in site.Edges)
                        if (o.Length > 0.05 && Geo.SegDist(m, o.A, o.B, out _) < 0.03 && Math.Abs(V2.Dot(e.Dir, o.Dir)) > 0.99) { e.Kind = o.Kind; e.Street = o.Street; e.StreetGap = o.StreetGap; e.Index = o.Index; break; }
                    if (e.Kind == EdgeKind.Front) v.Front = true;
                    v.Edges.Add(e);
                }
                vols.Add(v);
            }
            // the front volume first
            vols.Sort((a, b2) => (b2.Front ? 1 : 0) - (a.Front ? 1 : 0));
            return vols;
        }

        /// The part of a ring between two lines across `ax` (Sutherland-Hodgman on two half-planes).
        static List<V2> ClipBand(List<V2> ring, V2 ax, double lo, double hi)
        {
            List<V2> Clip(List<V2> pts, Func<V2, double> f)
            {
                var o = new List<V2>();
                for (int i = 0; i < pts.Count; i++)
                {
                    var a = pts[i]; var b = pts[(i + 1) % pts.Count]; double fa = f(a), fb = f(b);
                    if (fa >= 0) o.Add(a);
                    if ((fa >= 0) != (fb >= 0)) o.Add(V2.Lerp(a, b, fa / (fa - fb)));
                }
                return o;
            }
            var r1 = Clip(ring, p => V2.Dot(p, ax) - lo);
            return r1.Count < 3 ? r1 : Clip(r1, p => hi - V2.Dot(p, ax));
        }

        static List<Opening> FrontOpenings(Edge e, int floors, double floorH, HouseParams hp, Rng r, bool gallery)
        {
            var ops = new List<Opening>(); double L = e.Length, m = 0.7;
            double dw = r.Range(hp.DoorWMin, hp.DoorWMax), dh = r.Range(hp.DoorHMin, hp.DoorHMax);
            if (L >= dw + 2 * m)
            {
                double free = L - dw - 2 * m, u = m + (r.Chance(0.5) ? r.Range(0, 0.3) : r.Range(0.7, 1)) * free;
                ops.Add(new Opening { U0 = u, U1 = u + dw, V0 = 0, V1 = dh, Door = true, Open = r.Chance(hp.OpenDoorChance) });
                double left = u - m, right = L - (u + dw) - m, w = 0.5;
                if (Math.Max(left, right) >= w + 0.9 && r.Chance(hp.GroundWindowChance))
                {
                    double wu = left > right ? m + (left - w) * r.Range(0.3, 0.7) : u + dw + 0.9 + (right - w - 0.9) * r.Range(0.2, 0.7);
                    double sill = r.Range(1.1, 1.3);
                    ops.Add(new Opening { U0 = wu, U1 = wu + w, V0 = sill, V1 = sill + r.Range(0.6, 0.7), Open = r.Chance(hp.OpenShutterChance) });
                }
            }
            if (floors == 2)
            {
                int n = gallery ? 1 : L < 4 ? r.Int(2) : 1 + r.Int(2);
                var below = new List<Opening>(ops);
                for (int k = 0; k < n; k++)
                {
                    double w = gallery ? 0.95 : r.Range(0.45, 0.6), h = gallery ? 1.85 : r.Range(0.6, 0.8);
                    for (int tries = 0; tries < 8; tries++)
                    {
                        double u = r.Range(0.6, L - 0.6 - w); bool clash = false;
                        foreach (var o in below) if (u < o.U1 + 0.25 && u + w > o.U0 - 0.25) clash = true;
                        foreach (var o in ops) if (o.V0 >= floorH - 0.1 && u < o.U1 + 0.6 && u + w > o.U0 - 0.6) clash = true;
                        if (clash && tries < 7) continue;
                        double sill = gallery ? floorH : floorH + r.Range(0.9, 1.2);
                        ops.Add(new Opening { U0 = u, U1 = u + w, V0 = sill, V1 = sill + h, Door = gallery, Gallery = gallery, Open = r.Chance(gallery ? 0.6 : hp.OpenShutterChance) });
                        break;
                    }
                }
            }
            return ops;
        }

        // ---- walls ----
        static void Facade(MeshBuilder mb, Edge e, double y0, double floor0, double y1, List<Opening> ops, HouseParams hp, Rng r, HouseResult res, HeightField hf)
        {
            var dir = e.Dir; var o = e.Out; double L = e.Length;
            V3 Pt(double u, double y, double off) => V3.Plan(e.A + dir * u + o * off, y);
            var outward = V3.Plan(o, 0); var along = V3.Plan(dir, 0); var up = new V3(0, 1, 0);
            var us = new SortedSet<double> { 0, L }; var vs = new SortedSet<double> { y0, y1 };
            foreach (var op in ops) { us.Add(op.U0); us.Add(op.U1); vs.Add(floor0 + op.V0); vs.Add(floor0 + op.V1); }
            var U = new List<double>(us); var Vv = new List<double>(vs);
            for (int i = 0; i + 1 < U.Count; i++) for (int j = 0; j + 1 < Vv.Count; j++)
                {
                    double uc = (U[i] + U[i + 1]) / 2, vc = (Vv[j] + Vv[j + 1]) / 2; bool hole = false;
                    foreach (var op in ops) if (uc > op.U0 && uc < op.U1 && vc > floor0 + op.V0 && vc < floor0 + op.V1) { hole = true; break; }
                    if (hole || U[i + 1] - U[i] < 1e-4 || Vv[j + 1] - Vv[j] < 1e-4) continue;
                    GridOut(mb, Mat.Wall, Pt(U[i], Vv[j], 0), Pt(U[i + 1], Vv[j], 0), Pt(U[i + 1], Vv[j + 1], 0), Pt(U[i], Vv[j + 1], 0), outward);
                }
            foreach (var op in ops)
            {
                double d = op.Door ? hp.DoorDepth : hp.WinDepth, v0 = floor0 + op.V0, v1 = floor0 + op.V1, lw = op.U1 - op.U0;
                GridOut(mb, Mat.Wall, Pt(op.U0, v0, 0), Pt(op.U0, v0, -d), Pt(op.U0, v1, -d), Pt(op.U0, v1, 0), along, 0.25);
                GridOut(mb, Mat.Wall, Pt(op.U1, v0, 0), Pt(op.U1, v0, -d), Pt(op.U1, v1, -d), Pt(op.U1, v1, 0), along * -1, 0.25);
                QuadN(mb, Mat.Timber, Pt(op.U0, v1, 0), Pt(op.U1, v1, 0), Pt(op.U1, v1, -d), Pt(op.U0, v1, -d), up * -1);
                if (!op.Door) QuadN(mb, Mat.Stone, Pt(op.U0, v0, 0.01), Pt(op.U1, v0, 0.01), Pt(op.U1, v0, -d), Pt(op.U0, v0, -d), up);
                // heavy timber lintel, overhanging the opening, nearly flush
                double ext = r.Range(0.3, 0.45), lh = r.Range(0.22, 0.28);
                mb.Box(Mat.Timber, Pt((op.U0 + op.U1) / 2 + r.Range(-0.05, 0.05), v1 + lh / 2, -0.1), along, up, outward, lw / 2 + ext, lh / 2, 0.13);
                if (op.Door && !op.Gallery)
                {
                    mb.Box(Mat.Stone, Pt((op.U0 + op.U1) / 2, v0 - 0.06, -d / 2 + 0.02), along, up, outward, lw / 2 + 0.05, 0.06, d / 2 + 0.04);
                    Steps(mb, e, (op.U0 + op.U1) / 2, v0, hf, r);
                    res.Doors.Add((Pt((op.U0 + op.U1) / 2, v0, 0.0), outward, lw));
                }
                if (op.Open)
                {
                    double deep = 1.4;
                    QuadN(mb, Mat.Dark, Pt(op.U0, v0, -d), Pt(op.U0, v0, -d - deep), Pt(op.U0, v1, -d - deep), Pt(op.U0, v1, -d), along);
                    QuadN(mb, Mat.Dark, Pt(op.U1, v0, -d), Pt(op.U1, v0, -d - deep), Pt(op.U1, v1, -d - deep), Pt(op.U1, v1, -d), along * -1);
                    QuadN(mb, Mat.Dark, Pt(op.U0, v1, -d), Pt(op.U1, v1, -d), Pt(op.U1, v1, -d - deep), Pt(op.U0, v1, -d - deep), up * -1);
                    QuadN(mb, op.Door ? Mat.Stone : Mat.Dark, Pt(op.U0, v0, -d), Pt(op.U1, v0, -d), Pt(op.U1, v0, -d - deep), Pt(op.U0, v0, -d - deep), up);
                    QuadN(mb, Mat.Dark, Pt(op.U0 - 0.5, v0 - 0.01, -d - deep), Pt(op.U1 + 0.5, v0 - 0.01, -d - deep), Pt(op.U1 + 0.5, v1 + 0.5, -d - deep), Pt(op.U0 - 0.5, v1 + 0.5, -d - deep), outward);
                    if (op.Door) mb.Box(Mat.Door, Pt(op.U0 + 0.03, (v0 + v1) / 2, -d - 0.45), along, up, outward, 0.03, (v1 - v0) / 2 - 0.02, 0.45);
                    else
                    {
                        mb.Box(Mat.Door, Pt(op.U0 + 0.025, (v0 + v1) / 2, -0.06 - lw / 4), along, up, outward, 0.025, (v1 - v0) / 2 - 0.02, lw / 4);
                        mb.Box(Mat.Door, Pt(op.U1 - 0.025, (v0 + v1) / 2, -0.06 - lw / 4), along, up, outward, 0.025, (v1 - v0) / 2 - 0.02, lw / 4);
                    }
                }
                else Planks(mb, Pt(op.U0, v0, -d + 0.05), along, outward, lw, v1 - v0, r, op.Door);
            }
        }

        /// Two or three irregular blocks before a door, 1.6-2.2 m wide in all, stepping down to the lane.
        static void Steps(MeshBuilder mb, Edge e, double uc, double sill, HeightField hf, Rng r)
        {
            var dir = e.Dir; var o = e.Out; var along = V3.Plan(dir, 0); var outward = V3.Plan(o, 0); var up = new V3(0, 1, 0);
            var front = e.A + dir * uc + o * 0.9; double g = hf.At(front);
            double total = r.Range(1.6, 2.2); int n = r.Chance(0.5) ? 2 : 3; double u = uc - total / 2;
            double topY = sill - 0.13;
            for (int k = 0; k < n; k++)
            {
                double w = total / n * r.Range(0.85, 1.15); if (k == n - 1) w = uc + total / 2 - u;
                double depth = r.Range(0.45, 0.7), lift = r.Range(-0.03, 0.02);
                double bottom = Math.Min(g, topY - 0.12) - 0.2, top = Math.Max(g + 0.08, topY + lift);
                var c = V3.Plan(e.A + dir * (u + w / 2) + o * (depth / 2 + 0.02), (top + bottom) / 2);
                mb.Box(Mat.Stone, c, along, up, outward, w / 2 - 0.015, (top - bottom) / 2, depth / 2);
                u += w;
            }
            // a lower step further out where the sill stands high above the lane
            if (topY - g > 0.28)
            {
                var c = V3.Plan(e.A + dir * (uc + r.Range(-0.1, 0.1)) + o * 1.0, (g + (topY + g) / 2) / 2 - 0.05);
                mb.Box(Mat.Stone, c, along, up, outward, total / 2 * 0.8, ((topY + g) / 2 - g) / 2 + 0.1, 0.25);
            }
        }

        static void Planks(MeshBuilder mb, V3 at, V3 along, V3 outward, double w, double h, Rng r, bool door)
        {
            var up = new V3(0, 1, 0);
            int n = Math.Max(2, (int)Math.Round(w / (door ? 0.2 : 0.16))); double pw = w / n;
            for (int k = 0; k < n; k++)
                mb.Box(Mat.Door, at + along * (pw * (k + 0.5)) + up * (h / 2) + outward * (0.02 + r.Range(-0.008, 0.012)), along, up, outward, pw / 2 - 0.006, h / 2 - 0.01, 0.022);
            mb.Box(Mat.Dark, at + along * (w / 2) + up * (h / 2) + outward * -0.01, along, up, outward, w / 2, h / 2, 0.01);
            foreach (var t in new[] { 0.18, 0.82 }) mb.Box(Mat.Door, at + along * (w / 2) + up * (h * t) + outward * 0.05, along, up, outward, w / 2 - 0.04, 0.05, 0.014);
        }

        /// The rubble footing: bulging 6-12 cm, its top line uneven along the wall.
        static void Footing(MeshBuilder mb, Edge e, double y0, double ground, double footH, ValueNoise nz)
        {
            var dir = e.Dir; var o = e.Out; var outward = V3.Plan(o, 0);
            var saved = mb.Weights; mb.Weights = p => { var w = saved(p); return new V3(1, w.Y, w.Z); };
            double L = e.Length; int n = Math.Max(1, (int)Math.Ceiling(L / 0.5));
            for (int k = 0; k < n; k++)
            {
                double ua = L * k / n, ub = L * (k + 1) / n;
                double off(double u) => 0.06 + nz.At(e.A.X * 0.1 + u * 0.7, e.A.Y * 0.1) * 0.06;
                double top(double u) => ground + footH + (nz.At(u * 0.8 + 50, e.A.X * 0.1) - 0.5) * 0.3;
                V3 P(double u, double y, double of) => V3.Plan(e.A + dir * u + o * of, y);
                double ea = k == 0 ? -off(ua) : 0, eb = k == n - 1 ? off(ub) : 0;
                GridOut(mb, Mat.Wall, P(ua + ea, y0, off(ua)), P(ub + eb, y0, off(ub)), P(ub + eb, top(ub), off(ub)), P(ua + ea, top(ua), off(ua)), outward);
                QuadN(mb, Mat.Wall, P(ua + ea, top(ua), off(ua)), P(ub + eb, top(ub), off(ub)), P(ub + eb, top(ub) + 0.08, 0), P(ua + ea, top(ua) + 0.08, 0), (outward + new V3(0, 1.2, 0)).Norm);
            }
            mb.Weights = saved;
        }

        /// A projecting slab eave on a few heavy rafters, the shadow band of the reference.
        static void Eave(MeshBuilder mb, Edge e, double eave, Rng r)
        {
            var dir = e.Dir; var o = e.Out; var along = V3.Plan(dir, 0); var outward = V3.Plan(o, 0); var up = new V3(0, 1, 0);
            double ov = r.Range(0.25, 0.45), L = e.Length;
            int nr = Math.Max(2, (int)Math.Round(L / r.Range(1.1, 1.5)));
            for (int k = 0; k < nr; k++)
            {
                double u = 0.35 + (L - 0.7) * k / (nr - 1) + r.Range(-0.06, 0.06);
                mb.Box(Mat.Timber, V3.Plan(e.A + dir * u + o * (ov / 2 - 0.15), eave - 0.11), along, up, outward, 0.08, 0.09, ov / 2 + 0.15);
            }
            // the slab course: a few long stones of uneven length, slightly tilted
            double u0 = -0.1;
            while (u0 < L + 0.1)
            {
                double len = Math.Min(L + 0.1 - u0, r.Range(0.6, 1.3)), th = r.Range(0.07, 0.1);
                mb.Box(Mat.Stone, V3.Plan(e.A + dir * (u0 + len / 2) + o * (ov / 2 - 0.12 + r.Range(-0.02, 0.02)), eave + 0.02 + r.Range(-0.01, 0.01)), along, up, outward, len / 2 - 0.01, th / 2, ov / 2 + 0.12);
                u0 += len;
            }
        }

        /// A coping of irregular stones along a parapet top.
        static void Coping(MeshBuilder mb, Edge e, double top, double t, Rng r)
        {
            var dir = e.Dir; var o = e.Out; var along = V3.Plan(dir, 0); var outward = V3.Plan(o, 0); var up = new V3(0, 1, 0);
            double u0 = 0;
            while (u0 < e.Length)
            {
                double len = Math.Min(e.Length - u0, r.Range(0.3, 0.65)), h = r.Range(0.07, 0.12);
                mb.Box(Mat.Stone, V3.Plan(e.A + dir * (u0 + len / 2) + o * (-t / 2 + r.Range(0, 0.03)), top + h / 2 - 0.02), along, up, outward, len / 2 - 0.008, h / 2, t / 2 + 0.03);
                u0 += len;
            }
        }

        /// A heavy timber gallery: deep joists with braces, a plank deck and plank parapet, posts, and its
        /// own lean-to roof of planks on rafters.
        static void Gallery(MeshBuilder mb, Edge e, double deckY, double eave, List<Opening> ops, Rng r)
        {
            var dir = e.Dir; var o = e.Out; var along = V3.Plan(dir, 0); var outward = V3.Plan(o, 0); var up = new V3(0, 1, 0);
            double len = Math.Min(e.Length - 0.6, r.Range(4.0, 5.6)), proj = r.Range(1.3, 1.6);
            double u0 = (e.Length - len) / 2;
            foreach (var op in ops) if (op.Gallery) u0 = Math.Max(0.3, Math.Min(e.Length - 0.3 - len, (op.U0 + op.U1) / 2 - len / 2));
            V3 P(double u, double y, double out_) => V3.Plan(e.A + dir * u + o * out_, y);
            int nj = Math.Max(3, (int)Math.Round(len / 0.75)) + 1;
            for (int k = 0; k < nj; k++)
            {
                double u = u0 + len * k / (nj - 1);
                mb.Box(Mat.Timber, P(u, deckY - 0.13, proj / 2 - 0.2), along, up, outward, 0.09, 0.11, proj / 2 + 0.2);
                if (k % 2 == 0) Props.Bar(mb, Mat.Timber, P(u, deckY - 1.15, 0.05), P(u, deckY - 0.24, proj * 0.7), 0.07);
            }
            for (double out_ = 0.08; out_ < proj; out_ += 0.2)
                mb.Box(Mat.Timber, P(u0 + len / 2, deckY + 0.02, out_), along, up, outward, len / 2 + 0.06, 0.028, 0.092);
            int nposts = Math.Max(2, (int)Math.Round(len / 1.6)) + 1; double postTop = eave - 0.1;
            for (int k = 0; k < nposts; k++)
            {
                double u = u0 + len * k / (nposts - 1);
                mb.Box(Mat.Timber, P(u, (deckY + postTop) / 2, proj - 0.1), along, up, outward, 0.085, (postTop - deckY) / 2, 0.085);
            }
            // plank parapet with small gaps, a cap rail
            int np = (int)(len / 0.21);
            for (int k = 0; k < np; k++)
                mb.Box(Mat.Timber, P(u0 + len * (k + 0.5) / np, deckY + 0.47 + r.Range(-0.02, 0.02), proj - 0.12), along, up, outward, len / np / 2 - 0.012, 0.45, 0.02);
            mb.Box(Mat.Timber, P(u0 + len / 2, deckY + 0.95, proj - 0.11), along, up, outward, len / 2 + 0.05, 0.045, 0.06);
            // lean-to roof: rafters from the wall down to a beam on the posts, planks across
            mb.Box(Mat.Timber, P(u0 + len / 2, postTop + 0.08, proj - 0.1), along, up, outward, len / 2 + 0.2, 0.08, 0.08);
            double hiY = eave + 0.45, loY = postTop + 0.18;
            for (int k = 0; k < nposts; k++)
            {
                double u = u0 + len * k / (nposts - 1);
                Props.Bar(mb, Mat.Timber, P(u, hiY, -0.05), P(u, loY - 0.05, proj + 0.25), 0.06);
            }
            int nplank = (int)((proj + 0.3) / 0.22);
            for (int k = 0; k <= nplank; k++)
            {
                double t = (double)k / nplank, out_ = -0.05 + (proj + 0.3) * t, y = hiY + (loY - 0.05 - hiY) * t + 0.08;
                mb.Box(Mat.Timber, P(u0 + len / 2 + r.Range(-0.04, 0.04), y, out_), along, up, outward, len / 2 + 0.3, 0.02, 0.11);
            }
        }

        /// Far version (beyond the hero disc): the same seed sequence as Build, so storeys, volumes and eaves
        /// match; walls, roof and parapet as plain masses, a shadow line under the eave, dark doors on fronts.
        public static void Far(MeshBuilder mb, Plan plan, Site site, ulong seed, HouseParams hp = null)
        {
            hp ??= new HouseParams();
            var b = site.B; var rs = Rng.For(b.Id, seed, Purpose.Structure);
            double area = Math.Abs(Geo.Area(b.Ring));
            int floors = b.Height >= 5.0 && !b.Small && area < 400 ? 2 : 1;
            double floorH = rs.Range(hp.FloorMin, hp.FloorMax), floor0 = site.GroundHigh + 0.15, baseY = site.Ground - 0.35;
            var vols = Split(site, area, hp, rs);
            foreach (var v in vols)
            {
                v.Floors = v.Front || vols.Count == 1 ? floors : (floors == 2 && rs.Chance(0.5) ? 1 : floors);
                v.Parapet = rs.Range(hp.ParapetMin, hp.ParapetMax);
                v.Eave = floor0 + v.Floors * floorH + 0.25 + (v.Front ? rs.Range(-0.1, 0.5) : rs.Range(-0.4, 0.8));
            }
            var up = new V3(0, 1, 0);
            foreach (var v in vols)
            {
                mb.Weights = p => new V3(0.12, Math.Max(0, 1 - (p.Y - baseY) / 1.2) * 0.7, 0);
                foreach (var e in v.Edges)
                {
                    if (e.Length < 0.05 || e.Kind == EdgeKind.Party) continue;
                    var o = V3.Plan(e.Out, 0);
                    QuadN(mb, Mat.Wall, V3.Plan(e.A, baseY), V3.Plan(e.B, baseY), V3.Plan(e.B, v.Eave + v.Parapet), V3.Plan(e.A, v.Eave + v.Parapet), o);
                    // the eave's shadow line
                    QuadN(mb, Mat.Timber, V3.Plan(e.A, v.Eave - 0.18) + o * 0.06, V3.Plan(e.B, v.Eave - 0.18) + o * 0.06, V3.Plan(e.B, v.Eave) + o * 0.06, V3.Plan(e.A, v.Eave) + o * 0.06, o);
                    if (e.Kind == EdgeKind.Front && e.Length > 2.5)
                    {
                        double u = e.Length * rs.Range(0.3, 0.7), w = 1.05; var dir = e.Dir;
                        V3 P(double uu, double y) => V3.Plan(e.A + dir * uu, y) + o * 0.02;
                        QuadN(mb, Mat.Dark, P(u - w / 2, floor0), P(u + w / 2, floor0), P(u + w / 2, floor0 + 1.95), P(u - w / 2, floor0 + 1.95), o);
                        if (v.Floors == 2 && rs.Chance(0.7)) { double wu = Math.Min(e.Length - 0.6, u + rs.Range(1.2, 2.0)); QuadN(mb, Mat.Dark, P(wu - 0.25, floor0 + floorH + 1.0), P(wu + 0.25, floor0 + floorH + 1.0), P(wu + 0.25, floor0 + floorH + 1.6), P(wu - 0.25, floor0 + floorH + 1.6), o); }
                    }
                }
                mb.Floor(Mat.Roof, v.Ring, v.Eave + v.Parapet - 0.05);
            }
            mb.Weights = p => new V3(0, 0, 0);
        }

        static void RoofOf(MeshBuilder mb, Volume v, HouseParams hp)
        {
            mb.Floor(Mat.Roof, v.Ring, v.Eave);
            foreach (var e in v.Edges)
            {
                if (e.Length < 0.05 || e.Kind == EdgeKind.Party) continue;
                var dir = e.Dir; var o = e.Out; var inward = V3.Plan(o, 0) * -1; var up = new V3(0, 1, 0);
                double t = hp.ParapetThick, top = v.Eave + v.Parapet;
                V3 P(double u, double y, double off) => V3.Plan(e.A + dir * u - o * off, y);
                QuadN(mb, Mat.Wall, P(0, v.Eave, t), P(e.Length, v.Eave, t), P(e.Length, top, t), P(0, top, t), inward);
                QuadN(mb, Mat.Wall, P(0, top, -0.01), P(e.Length, top, -0.01), P(e.Length, top + 0.05, t * 0.5), P(0, top + 0.05, t * 0.5), (up + V3.Plan(o, 0) * 0.6).Norm);
                QuadN(mb, Mat.Wall, P(0, top + 0.05, t * 0.5), P(e.Length, top + 0.05, t * 0.5), P(e.Length, top, t), P(0, top, t), (up + inward * 0.6).Norm);
            }
        }

        /// A roof terrace pergola: four posts, two beams, round reed poles across.
        static void Pergola(MeshBuilder mb, Volume v, Rng r)
        {
            var c = Geo.Centroid(v.Ring); V2 ax = new V2(1, 0); double best = 0;
            foreach (var e in v.Edges) if (e.Length > best) { best = e.Length; ax = e.Dir; }
            var ay = ax.Perp; double a = Math.Min(2.2, best / 2 - 0.6), b = 1.5, h = 2.15;
            if (a < 1) return;
            var corners = new[] { c + ax * a + ay * b, c - ax * a + ay * b, c - ax * a - ay * b, c + ax * a - ay * b };
            foreach (var p in corners) Props.Bar(mb, Mat.Timber, V3.Plan(p, v.Eave), V3.Plan(p, v.Eave + h), 0.06);
            Props.Bar(mb, Mat.Timber, V3.Plan(corners[0], v.Eave + h), V3.Plan(corners[3], v.Eave + h), 0.055);
            Props.Bar(mb, Mat.Timber, V3.Plan(corners[1], v.Eave + h), V3.Plan(corners[2], v.Eave + h), 0.055);
            for (double s = -a - 0.1; s <= a + 0.1; s += 0.11)
                Props.Bar(mb, Mat.Reed, V3.Plan(c + ax * (s + r.Range(-0.02, 0.02)) - ay * (b + 0.25), v.Eave + h + 0.07), V3.Plan(c + ax * (s + r.Range(-0.02, 0.02)) + ay * (b + 0.25), v.Eave + h + 0.07 + r.Range(-0.02, 0.02)), 0.018);
        }

        // ---- helpers ----
        public static Dictionary<string, int> Mark(MeshBuilder mb) { var m = new Dictionary<string, int>(); foreach (var kv in mb.Parts) m[kv.Key] = kv.Value.P.Count; return m; }
        public static void Displace(MeshBuilder mb, Dictionary<string, int> from, Func<V3, V3> field)
        {
            foreach (var kv in mb.Parts)
            {
                int s = from.TryGetValue(kv.Key, out var k) ? k : 0; var P = kv.Value.P;
                for (int i = s; i < P.Count; i++) P[i] = P[i] + field(P[i]);
            }
        }
        public static void QuadN(MeshBuilder mb, string mat, V3 a, V3 b, V3 c, V3 d, V3 want)
        {
            var n = V3.Cross(b - a, d - a);
            if (V3.Dot(n, want) >= 0) mb.Quad(mat, a, b, c, d); else mb.Quad(mat, b, a, d, c);
        }
        public static void GridOut(MeshBuilder mb, string mat, V3 a, V3 b, V3 c, V3 d, V3 want, double cell = 0.5)
        {
            var n = V3.Cross(b - a, d - a);
            if (V3.Dot(n, want) >= 0) mb.Grid(mat, a, b, c, d, cell); else mb.Grid(mat, b, a, d, c, cell);
        }
        static double Clamp01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
    }

    /// Smooth value noise in 0..1, from a seed.
    public sealed class ValueNoise
    {
        readonly ulong seed;
        public ValueNoise(ulong s) { seed = s; }
        double H(long i, long j, long k = 0) { ulong h = seed ^ ((ulong)i * 0x9E3779B97F4A7C15UL) ^ ((ulong)j * 0xC2B2AE3D27D4EB4FUL) ^ ((ulong)k * 0x165667B19E3779F9UL); h ^= h >> 31; h *= 0xBF58476D1CE4E5B9UL; h ^= h >> 29; return (h >> 11) * (1.0 / 9007199254740992.0); }
        static double S(double t) => t * t * (3 - 2 * t);
        public double At(double x, double y)
        {
            long i = (long)Math.Floor(x), j = (long)Math.Floor(y); double u = S(x - i), v = S(y - j);
            return (H(i, j) * (1 - u) + H(i + 1, j) * u) * (1 - v) + (H(i, j + 1) * (1 - u) + H(i + 1, j + 1) * u) * v;
        }
        public double At3(double x, double y, double z)
        {
            long i = (long)Math.Floor(x), j = (long)Math.Floor(y), k = (long)Math.Floor(z); double u = S(x - i), v = S(y - j), w = S(z - k);
            double L(long kk) => (H(i, j, kk) * (1 - u) + H(i + 1, j, kk) * u) * (1 - v) + (H(i, j + 1, kk) * (1 - u) + H(i + 1, j + 1, kk) * u) * v;
            return L(k) * (1 - w) + L(k + 1) * w;
        }
    }
}
