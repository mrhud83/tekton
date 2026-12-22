// Every pitched roof of the island, over any outline: thatch in courses with a thick cut eave, loose
// stalks and a dressed ridge; turf; driftwood shingle weighted with stones; stone slab; and old thatch
// part fallen in. The roof is a height over the plan built from distances to the outline's sides, so
// hips, gables, half-hips, lean-tos and stepped ridges all come from one rule and fit any footprint.
//
// Surface UVs: x runs along the eave in metres, y counts courses up the slope (whole numbers are course
// lines). Weights: R how near the ridge (0..1), G damp at the eave (0..0.6) or 1 on cut ends,
// B the tone (thatch 0..0.8, turf 1).
using System;
using System.Collections.Generic;

namespace Tekton
{
    public sealed class RoofSpec
    {
        public RoofStuff Stuff = RoofStuff.OldThatch; public RidgeKind Ridge = RidgeKind.Hipped;
        /// Top of the wall the roof sits on, the rise over run at the eave, and the overhang.
        public double WallTop, Pitch = 1.1, Over = 0.36;
        /// 0 far (a few triangles), 1 near, 2 the home (fine strands at eave, course and ridge).
        public int Level = 1;
        public bool Smoke;
        /// Weights for the wall that fills a gable or the high side of a lean-to.
        public V3 WallWeight = new V3(0, 0.2, 0.4);
        public double MaxRise = 3.3;
        /// If set, nothing of the roof may pass this outline: eaves end flush with it (a civic building keeps to its footprint).
        public IList<V2> Bound;
        /// The whole building's outline, where the roof covers only a part of it: the eave's reach is measured from this.
        public IList<V2> Footprint;
    }

    public sealed class RoofOut
    {
        /// The roof's top surface over a plan point.
        public Func<V2, double> Top; public V3 Peak; public List<V3> Ridge = new List<V3>();
        /// Where the smoke leaves, if the roof has a smoke hole.
        public V3? Smoke;
    }

    public static class Thatching
    {
        public const string Straw = "straw", Shingle = "shingle", Slab = "slab", Shake = "shake";
        static readonly V3 Up = new V3(0, 1, 0);
        static double C01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
        static double Sm(double a, double b, double x) { double t = C01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

        public static RoofOut Build(MeshBuilder mb, IList<V2> ring0, RoofSpec s, Rng r)
        {
            var res = new RoofOut(); var ring = Geo.Ccw(ring0); int n = ring.Count;
            var began = new Dictionary<string, (int p, int t)>(); foreach (var kv in mb.Parts) began[kv.Key] = (kv.Value.P.Count, kv.Value.Tri.Count);
            var nz = new ValueNoise(r.NextU());
            bool thatch = s.Stuff == RoofStuff.FreshThatch || s.Stuff == RoofStuff.OldThatch || s.Stuff == RoofStuff.Fallen || s.Stuff == RoofStuff.HomeThatch || s.Stuff == RoofStuff.MossThatch;
            bool turf = s.Stuff == RoofStuff.Turf; int lv = s.Level;
            string mat = thatch || turf ? Mat.Thatch : s.Stuff == RoofStuff.Shingle || s.Stuff == RoofStuff.Boards ? Shingle : Slab;
            double thick = thatch ? r.Range(0.3, 0.42) : turf ? r.Range(0.22, 0.3) : s.Stuff == RoofStuff.Slab ? 0.09 : 0.06;
            double over = s.Stuff == RoofStuff.Slab ? Math.Min(s.Over, 0.2) : s.Over;
            double tone = s.Stuff == RoofStuff.FreshThatch ? r.Range(0.0, 0.12) : s.Stuff == RoofStuff.OldThatch ? r.Range(0.45, 0.7) : s.Stuff == RoofStuff.HomeThatch ? 0.42 : s.Stuff == RoofStuff.MossThatch ? 0.76 : s.Stuff == RoofStuff.Fallen ? 0.8 : turf ? 1 : r.Next() * 0.8;

            // the frame: s along the longest side, t across
            V2 ax = new V2(1, 0); double best = 0; int longest = 0;
            for (int i = 0; i < n; i++) { var d = ring[(i + 1) % n] - ring[i]; if (d.Len > best) { best = d.Len; ax = d.Norm; longest = i; } }
            var cr = ax.Perp; double s0 = 1e9, s1 = -1e9, t0 = 1e9, t1 = -1e9;
            foreach (var p in ring) { double a = V2.Dot(p, ax), b = V2.Dot(p, cr); s0 = Math.Min(s0, a); s1 = Math.Max(s1, a); t0 = Math.Min(t0, b); t1 = Math.Max(t1, b); }
            double width = Math.Abs(Geo.Area(ring)) / Math.Max(1, s1 - s0);
            double rr = Math.Min(0.42, width * 0.14);   // the roof's corners are rounded to this radius
            var inner = House.Inset(new List<V2>(ring), rr - over); if (ReferenceEquals(inner, ring) || inner.Count != n) { inner = new List<V2>(ring); rr = over; }
            var eDir = new V2[n]; var eIn = new V2[n]; var isLong = new bool[n]; var eOff = new double[n]; bool anyLong = false, anyEnd = false;
            for (int i = 0; i < n; i++)
            {
                var d = inner[(i + 1) % n] - inner[i]; eDir[i] = d.Norm; eIn[i] = eDir[i].Perp; eOff[i] = r.Range(0, 40);
                isLong[i] = Math.Abs(V2.Dot(eDir[i], ax)) > 0.7 && d.Len > 0.3; if (d.Len > 0.3) { if (isLong[i]) anyLong = true; else anyEnd = true; }
            }
            var kind = s.Ridge; if (!anyLong || !anyEnd) kind = RidgeKind.Hipped;
            if (kind == RidgeKind.LeanTo && width > 5.2) kind = RidgeKind.Gabled;
            double half = r.Range(0.8, 1.3), split = s0 + (s1 - s0) * r.Range(0.35, 0.65), stepK = r.Range(0.62, 0.78); bool stepHigh = r.Chance(0.5);

            // signed distance to the inner outline (inside positive) and the nearest side
            double Sd(V2 p, out int ei, out V2 near)
            {
                double d = 1e9; ei = 0; near = p;
                for (int i = 0; i < n; i++) { var a = inner[i]; var b = inner[(i + 1) % n]; double dd = Geo.SegDist(p, a, b, out double t); if (dd < d) { d = dd; ei = i; near = V2.Lerp(a, b, t); } }
                return Geo.Inside(inner, p) ? d : -d;
            }
            // how far up the roof a plan point is, in metres of run
            double Run(V2 p)
            {
                double all = Sd(p, out _, out _) + rr; if (kind == RidgeKind.Hipped) return all;
                if (kind == RidgeKind.Stepped) { double k = Sm(split - 0.2, split + 0.2, V2.Dot(p, ax)); return all * (stepHigh ? 1 - (1 - stepK) * k : stepK + (1 - stepK) * k); }
                double dl = 1e9, de = 1e9;
                for (int i = 0; i < n; i++)
                {
                    double d = V2.Dot(p - inner[i], eIn[i]) + rr;
                    if (kind == RidgeKind.LeanTo) { if (i == longest) dl = d * 0.55; }
                    else if (isLong[i]) dl = Math.Min(dl, d); else if ((inner[(i + 1) % n] - inner[i]).Len > 0.3) de = Math.Min(de, d);
                }
                if (kind == RidgeKind.HalfHipped) dl = Math.Min(dl, de * 1.25 + half);
                return Math.Max(0, Math.Min(dl, all + 40));
            }
            double R = 0.3; V2 peak2 = Geo.Centroid(ring);
            for (double a = s0 - over; a <= s1 + over; a += 0.25) for (double b = t0 - over; b <= t1 + over; b += 0.25)
                { var p = ax * a + cr * b; if (Sd(p, out _, out _) + rr <= 0) continue; double e = Run(p); if (e > R) { R = e; peak2 = p; } }
            double S = Math.Max(0.38, Math.Min(s.Pitch, s.MaxRise / (0.82 * R)));
            double baseY = s.WallTop - over * S - 0.03;
            double course = thatch ? r.Range(0.4, 0.55) : s.Stuff == RoofStuff.Slab ? r.Range(0.45, 0.7) : s.Stuff == RoofStuff.Shingle ? r.Range(0.5, 0.75) : s.Stuff == RoofStuff.Boards ? r.Range(1.5, 2.1) : 0.6;
            double step = lv == 0 ? 0 : thatch ? 0.05 : s.Stuff == RoofStuff.Slab ? 0.055 : s.Stuff == RoofStuff.Shingle ? 0.03 : s.Stuff == RoofStuff.Boards ? 0.045 : 0, slopeLen = Math.Sqrt(1 + S * S);
            // sunken places, and for a roof part fallen in, the hole
            var dips = new List<(V2 at, double rad, double depth)>(); int nd = thatch || turf ? 1 + r.Int(3) : r.Int(2);
            for (int k = 0; k < nd; k++) dips.Add((ax * r.Range(s0, s1) + cr * r.Range(t0, t1), r.Range(0.7, 1.5), r.Range(0.08, 0.2)));
            V2 hole = peak2; double holeR = 0;
            if (s.Stuff == RoofStuff.Fallen)
            {
                for (int k = 0; k < 30; k++) { var p = ax * r.Range(s0 + 0.8, s1 - 0.8) + cr * r.Range(t0, t1); double e = Run(p); if (e > 0.45 * R && e < 0.9 * R && Sd(p, out _, out _) > 0.6) { hole = p; holeR = Math.Min(r.Range(0.8, 1.4), width * 0.22); break; } }
                if (holeR > 0) dips.Add((hole, holeR * 2.2, 0.35));
            }
            double ragA = r.Range(0, 50);
            double Smooth(V2 p)
            {
                double e = Math.Min(Run(p), R), y = baseY + thick + S * (e - 0.18 * e * e / R);
                double f = C01(e / 1.0);
                y += (nz.At(p.X * 0.35 + 8, p.Y * 0.35) - 0.5) * 0.3 * f + (nz.At(p.X * 1.1 + 3, p.Y * 1.1) - 0.5) * 0.1;
                if (thatch || turf) y += 0.09 * Sm(0.8 * R, 0.95 * R, e) * (0.6 + 0.8 * nz.At(p.X * 0.9, p.Y * 0.9 + 20));
                foreach (var d in dips) { double q = (p - d.at).Len / d.rad; if (q < 2) y -= d.depth * Math.Exp(-q * q * 2) * f; }
                return y;
            }
            double Uneven(double q) => q + (nz.At(q * 0.85 + ragA, 0.5) - 0.5) * 0.75;      // no two courses the same depth
            double Course(V2 p) => Uneven(Math.Min(Run(p), R) * slopeLen / course) + (nz.At(p.X * 0.23 + ragA, p.Y * 0.23 + 4) - 0.5) * 1.1 + (nz.At(p.X * 0.7 + ragA, p.Y * 0.7) - 0.5) * 0.6 + (nz.At(p.X * 3.1, p.Y * 3.1 + ragA) - 0.5) * 0.16;
            double Top(V2 p) { double y = Smooth(p); if (step > 0) { double c = Course(p); if (c > 0.25) y += step * (1 - (c - Math.Floor(c))); } return y; }
            res.Top = Top; res.Peak = V3.Plan(peak2, Top(peak2));
            V3 NormalAt(V2 p) { const double h = 0.09; double dx = Smooth(p + new V2(h, 0)) - Smooth(p - new V2(h, 0)), dz = Smooth(p + new V2(0, h)) - Smooth(p - new V2(0, h)); return new V3(-dx / (2 * h), 1, -dz / (2 * h)).Norm; }
            bool InHole(V2 p) => holeR > 0 && (p - hole).Len < holeR * (0.75 + 0.5 * nz.At(p.X * 1.7 + 9, p.Y * 1.7));

            // ---- the surface: a grid in the roof's frame; points outside are drawn in to the rounded edge
            double cell = lv >= 2 ? 0.11 : lv == 1 ? 0.26 : Math.Max(1.5, width * 0.34);
            double a0 = s0 - over - 0.05, b0 = t0 - over - 0.05; int nu = Math.Max(2, (int)Math.Ceiling((s1 - s0 + 2 * over + 0.1) / cell)), nv = Math.Max(2, (int)Math.Ceiling((t1 - t0 + 2 * over + 0.1) / cell));
            if (lv == 0) { nu += nu & 1; nv += nv & 1; }   // a far roof keeps a row of points on its centre line, so its ridge is not cut off
            double du = (s1 - s0 + 2 * over + 0.1) / nu, dv = (t1 - t0 + 2 * over + 0.1) / nv;
            var P = new V2[(nu + 1) * (nv + 1)]; var inside = new bool[P.Length]; var Y = new double[P.Length]; var N3 = new V3[P.Length]; var Cc = new double[P.Length]; var E = new double[P.Length]; var ready = new bool[P.Length];
            int Ix(int i, int j) => j * (nu + 1) + i;
            for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++)
                {
                    var p = ax * (a0 + i * du + (lv > 0 ? (nz.At(i * 7.3, j * 5.1) - 0.5) * du * 0.4 : 0)) + cr * (b0 + j * dv + (lv > 0 ? (nz.At(i * 3.7 + 50, j * 9.1) - 0.5) * dv * 0.4 : 0));
                    double sd = Sd(p, out _, out var near);
                    // the eave wanders in and out, so no stretch of it is straight
                    double wander = lv == 0 ? 0 : Math.Min(0.04, (nz.At(p.X * 1.3 + 31, p.Y * 1.3) - 0.5) * 0.24 - 0.03 + (nz.At(p.X * 4.1, p.Y * 4.1 + 31) - 0.5) * 0.07);
                    if (sd + rr + Math.Min(0, wander) > 0.02) inside[Ix(i, j)] = true;
                    else { var o = p - near; if (sd > 0) o = o * -1; p = o.Len > 1e-6 ? near + o.Norm * Math.Max(0.05, rr + wander) : near; }
                    var lim = s.Footprint ?? ring; int ln = lim.Count;
                    if (!Geo.Inside(lim, p))
                    {
                        // at a sharp corner the offset outline runs out too far: no eave reaches more than its overhang
                        double rd = 1e9; V2 rn = p;
                        for (int q = 0; q < ln; q++) { double dd = Geo.SegDist(p, lim[q], lim[(q + 1) % ln], out double rt); if (dd < rd) { rd = dd; rn = V2.Lerp(lim[q], lim[(q + 1) % ln], rt); } }
                        if (rd > over + 0.06) p = rn + (p - rn).Norm * (over + 0.06);
                    }
                    if (s.Bound != null && !Geo.Inside(s.Bound, p))
                    {
                        double bd = 1e9; V2 bn = p;
                        for (int q = 0; q < s.Bound.Count; q++) { var ba = s.Bound[q]; var bb = s.Bound[(q + 1) % s.Bound.Count]; double dd = Geo.SegDist(p, ba, bb, out double bt); if (dd < bd) { bd = dd; bn = V2.Lerp(ba, bb, bt); } }
                        p = bn;
                    }
                    P[Ix(i, j)] = p;
                }
            void Ready(int k) { if (ready[k]) return; ready[k] = true; var p = P[k]; Y[k] = Top(p); N3[k] = NormalAt(p); Cc[k] = Course(p); E[k] = Math.Min(Run(p), R); }
            var part = mb.Of(mat); var edges = new Dictionary<long, (int a, int b, int c, int count)>();
            var strands = lv >= 1 && thatch ? mb.Of(Straw) : null; var rs = new Rng(r.NextU());
            double courseDensity = lv >= 2 ? 520 : 12, eaveDensity = lv >= 2 ? 2300 : 150, strandW = lv >= 2 ? 0.011 : 0.026;
            bool Free(V3 q, double margin = 0) { if (s.Bound == null) return true; var q2 = new V2(q.X, q.Z); if (!Geo.Inside(s.Bound, q2)) return false; if (margin > 0) for (int k = 0; k < s.Bound.Count; k++) if (Geo.SegDist(q2, s.Bound[k], s.Bound[(k + 1) % s.Bound.Count], out _) < margin) return false; return true; }
            V3 Wt(int k) => new V3(C01(E[k] / R), C01(1 - E[k] / 0.7) * 0.6, tone);
            void Strand(V3 b, V3 dir, V3 nrm, double len, double w)
            {
                var side = V3.Cross(nrm, dir); if (side.Len < 1e-6) return; side = side.Norm * (w / 2);
                int i0 = strands.P.Count; var tip = b + dir * len; double tn = rs.Next();
                if (s.Bound != null && (!Free(tip, 0.02) || !Free(b, 0.02))) return;
                strands.P.Add(b - side); strands.P.Add(b + side); strands.P.Add(tip);
                for (int k = 0; k < 3; k++) { strands.N.Add(nrm); strands.UV.Add(new V2(tn, k == 2 ? 1 : 0)); strands.W.Add(new V3(tn, k == 2 ? 1 : 0, tone)); }
                if (V3.Dot(V3.Cross(b + side - (b - side), tip - (b - side)), nrm) >= 0) { strands.Tri.Add(i0); strands.Tri.Add(i0 + 1); strands.Tri.Add(i0 + 2); }
                else { strands.Tri.Add(i0 + 1); strands.Tri.Add(i0); strands.Tri.Add(i0 + 2); }
            }
            V3 DownSlope(V3 nrm) { var d = new V3(nrm.X, 0, nrm.Z); if (d.Len < 0.05) return new V3(0, -1, 0); d = d.Norm; return (d * nrm.Y - Up * Math.Sqrt(Math.Max(0, 1 - nrm.Y * nrm.Y))).Norm; }
            void Tri(int ia, int ib, int ic)
            {
                var pa = P[ia]; var pb = P[ib]; var pc = P[ic];
                if (Math.Abs(V2.Cross(pb - pa, pc - pa)) < 1e-5) return;
                var cen = (pa + pb + pc) * (1 / 3.0); if (InHole(cen)) return;
                Ready(ia); Ready(ib); Ready(ic);
                Sd(cen, out int ei, out _);
                int i0 = part.P.Count;
                var ids = new[] { ia, ib, ic }; var v3 = new V3[3];
                for (int k = 0; k < 3; k++) v3[k] = V3.Plan(P[ids[k]], Y[ids[k]]);
                var gn = V3.Cross(v3[1] - v3[0], v3[2] - v3[0]); if (gn.Len < 1e-7) return; if (gn.Y < 0) gn = gn * -1; gn = gn.Norm;
                bool steep = V3.Dot(gn, (N3[ia] + N3[ib] + N3[ic]).Norm) < 0.15;   // a sliver at the drawn-in edge: its own face normal, so winding and normals agree
                for (int k = 0; k < 3; k++) { int q = ids[k]; part.P.Add(v3[k]); part.N.Add(steep ? gn : N3[q]); part.UV.Add(new V2(V2.Dot(P[q], eDir[ei]) + eOff[ei], Cc[q])); part.W.Add(Wt(q)); }
                if (V3.Cross(v3[1] - v3[0], v3[2] - v3[0]).Y >= 0) { part.Tri.Add(i0); part.Tri.Add(i0 + 1); part.Tri.Add(i0 + 2); } else { part.Tri.Add(i0); part.Tri.Add(i0 + 2); part.Tri.Add(i0 + 1); }
                for (int k = 0; k < 3; k++)
                {
                    int x = ids[k], y = ids[(k + 1) % 3], z = ids[(k + 2) % 3]; long key = ((long)Math.Min(x, y) << 32) | (uint)Math.Max(x, y);
                    edges[key] = edges.TryGetValue(key, out var have) ? (have.a, have.b, have.c, have.count + 1) : (x, y, z, 1);
                }
                // the butt ends of each course: loose stalks hanging over the course below
                if (strands == null) return;
                double cmin = Math.Min(Cc[ia], Math.Min(Cc[ib], Cc[ic])), cmax = Math.Max(Cc[ia], Math.Max(Cc[ib], Cc[ic]));
                for (int line = (int)Math.Ceiling(cmin); line <= cmax && line >= 1; line++)
                {
                    var cut = new List<(V3 p, V3 nrm)>();
                    for (int k = 0; k < 3; k++)
                    {
                        int x = ids[k], y = ids[(k + 1) % 3]; double cx = Cc[x], cy = Cc[y]; if ((cx - line) * (cy - line) > 0 || Math.Abs(cx - cy) < 1e-9) continue;
                        double t = (line - cx) / (cy - cx); cut.Add((v3[k] + (v3[(k + 1) % 3] - v3[k]) * t, (N3[x] + (N3[y] - N3[x]) * t).Norm));
                    }
                    if (cut.Count < 2) continue; double len = (cut[1].p - cut[0].p).Len, want = len * courseDensity; int m = (int)want + (rs.Chance(want - (int)want) ? 1 : 0);
                    for (int k = 0; k < m; k++)
                    {
                        double t = rs.Next(); var nrm = cut[0].nrm; var b = cut[0].p + (cut[1].p - cut[0].p) * t + nrm * (step * rs.Range(0.2, 1.0));
                        var dir = (DownSlope(nrm) + nrm * rs.Range(0.0, 0.25) + V3.Cross(nrm, DownSlope(nrm)) * rs.Range(-0.3, 0.3)).Norm;
                        Strand(b, dir, nrm, rs.Chance(0.06) ? rs.Range(0.2, 0.45) : rs.Range(0.05, 0.16), strandW * rs.Range(0.7, 1.4));
                    }
                }
            }
            for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++)
                {
                    int a = Ix(i, j), b = Ix(i + 1, j), c = Ix(i + 1, j + 1), d = Ix(i, j + 1);
                    if (!inside[a] && !inside[b] && !inside[c] && !inside[d]) continue;
                    if (((i + j) & 1) == 0) { Tri(a, b, c); Tri(a, c, d); } else { Tri(a, b, d); Tri(b, c, d); }
                }

            // ---- the edge: a thick cut face of straw ends, the underside back to the wall, and the fringe
            foreach (var kv in edges)
            {
                var (ia, ib, ic, count) = kv.Value; if (count != 1) continue;
                var pa = P[ia]; var pb = P[ib]; var d2 = pb - pa; if (d2.Len < 1e-4) continue;
                var o2 = new V2(d2.Y, -d2.X).Norm; var mid2 = V2.Lerp(pa, pb, 0.5);
                // outward is where the roof is not: away from the triangle, or, for a sliver, away from the outline's inside
                double side2 = V2.Dot(o2, P[ic] - pa); if (Math.Abs(side2) > 0.02 ? side2 > 0 : Sd(mid2 + o2 * 0.05, out _, out _) > Sd(mid2 - o2 * 0.05, out _, out _)) o2 = o2 * -1;
                bool atHole = holeR > 0 && (pa - hole).Len < holeR * 1.6 && Sd(pa, out _, out _) + rr > 0.25;
                var o3 = V3.Plan(o2, 0); V3 ta = V3.Plan(pa, Y[ia]), tb = V3.Plan(pb, Y[ib]);
                double tha = thick * (0.75 + 0.5 * nz.At(pa.X * 2.3 + 5, pa.Y * 2.3)), thb = thick * (0.75 + 0.5 * nz.At(pb.X * 2.3 + 5, pb.Y * 2.3));
                double under = thatch ? 0.1 : turf ? 0.04 : 0;
                V3 la = ta - Up * tha - o3 * under, lb = tb - Up * thb - o3 * under;
                if (!Free(la)) la = ta - Up * tha; if (!Free(lb)) lb = tb - Up * thb;
                var w1 = new V3(0, 1, tone); var fn = (o3 + Up * (under > 0 ? -0.25 : 0)).Norm;
                foreach (var (t0v, t1v, t2v) in new[] { (la, lb, tb), (la, tb, ta) })
                {
                    // each triangle of the cut face is wound for itself, so a twisted stretch never shows its back
                    var tn = V3.Cross(t1v - t0v, t2v - t0v); if (tn.Len < 1e-6) continue; bool swap = V3.Dot(tn, fn) < 0;
                    int j0 = part.P.Count; foreach (var q in swap ? new[] { t0v, t2v, t1v } : new[] { t0v, t1v, t2v }) { part.P.Add(q); part.N.Add(fn); part.UV.Add(new V2(q.X * 0.6 + q.Z * 0.8, q.Y)); part.W.Add(w1); }
                    part.Tri.Add(j0); part.Tri.Add(j0 + 1); part.Tri.Add(j0 + 2);
                }
                if (lv >= 1 && !atHole)
                {
                    // the underside, back to the wall
                    // the wall head under this stretch of eave: the nearest point of the outline, a hand's width further in
                    V2 Wall(V2 p)
                    {
                        if (Geo.Inside(ring, p)) return p; double wd = 1e9; V2 wn = p;
                        for (int q = 0; q < n; q++) { double dd = Geo.SegDist(p, ring[q], ring[(q + 1) % n], out double wt); if (dd < wd) { wd = dd; wn = V2.Lerp(ring[q], ring[(q + 1) % n], wt); } }
                        return wn + (wn - p).Norm * 0.1;
                    }
                    V2 qa = Wall(pa), qb = Wall(pb);
                    V3 ua = V3.Plan(qa, Math.Max(s.WallTop - 0.02, Smooth(qa) - thick)), ub = V3.Plan(qb, Math.Max(s.WallTop - 0.02, Smooth(qb) - thick));
                    var saved = mb.Weights; mb.Weights = p => new V3(0, 0.8, tone);
                    if (Free(ua) && Free(ub) && Free(la) && Free(lb) && (qa - pa).Len > 0.08 && (qb - pb).Len > 0.08)
                        foreach (var (t0v, t1v, t2v) in new[] { (la, lb, ub), (la, ub, ua) })
                        {
                            // two triangles, each facing down by itself: at a corner the strip can twist
                            var tn = V3.Cross(t1v - t0v, t2v - t0v); if (tn.Len < 1e-6) continue; bool swap = tn.Y > 0; if (swap) tn = tn * -1; tn = tn.Norm;
                            int j0 = part.P.Count; foreach (var q in swap ? new[] { t0v, t2v, t1v } : new[] { t0v, t1v, t2v }) { part.P.Add(q); part.N.Add(tn); part.UV.Add(new V2(q.X * 0.6 + q.Z * 0.8, q.Y)); part.W.Add(new V3(0, 0.8, tone)); }
                            part.Tri.Add(j0); part.Tri.Add(j0 + 1); part.Tri.Add(j0 + 2);
                        }
                    mb.Weights = saved;
                }
                if (strands != null && !atHole)
                {
                    double want = d2.Len * eaveDensity; int m = (int)want + (rs.Chance(want - (int)want) ? 1 : 0);
                    var nrm = (N3[ia] + N3[ib]).Norm; var down = DownSlope(nrm); var along = V3.Plan(d2.Norm, 0);
                    for (int k = 0; k < m; k++)
                    {
                        double t = rs.Next(), dep = Math.Pow(rs.Next(), 1.5); var b = ta + (tb - ta) * t + (la - ta) * dep - o3 * 0.02;
                        bool stray = rs.Chance(0.035);
                        var dir = stray ? (o3 + Up * rs.Range(-0.9, 0.5) + along * rs.Range(-0.8, 0.8)).Norm : (down * rs.Range(0.5, 1.0) + o3 * rs.Range(0.2, 0.9) - Up * rs.Range(0.0, 0.5) + along * rs.Range(-0.25, 0.25)).Norm;
                        Strand(b, dir, (o3 + Up * 0.4).Norm, stray ? rs.Range(0.22, 0.5) : rs.Range(0.06, 0.2) * (1 - 0.5 * dep), strandW * rs.Range(0.7, 1.3));
                    }
                }
            }

            // ---- the wall that fills a gable, a half-hip or the high side of a lean-to
            if (kind != RidgeKind.Hipped && kind != RidgeKind.Stepped)
            {
                var saved = mb.Weights; mb.Weights = p => s.WallWeight;
                for (int i = 0; i < n; i++)
                {
                    var a = ring[i]; var b = ring[(i + 1) % n]; double len = (b - a).Len; if (len < 0.3) continue;
                    var d = (b - a).Norm; var o3 = V3.Plan(new V2(d.Y, -d.X), 0); int m = Math.Max(1, (int)Math.Ceiling(len / (lv == 0 ? 2.5 : 0.4)));
                    double Under(V2 p) => Math.Max(s.WallTop - 0.06, Smooth(p - new V2(d.Y, -d.X) * 0.04) - thick + 0.03);
                    double hi = 0; for (int k = 0; k <= m; k++) hi = Math.Max(hi, Under(V2.Lerp(a, b, (double)k / m)) - s.WallTop); if (hi < 0.1) continue;
                    for (int k = 0; k < m; k++)
                    {
                        var q0 = V2.Lerp(a, b, (double)k / m); var q1 = V2.Lerp(a, b, (double)(k + 1) / m);
                        double gy = s.WallTop - 0.06, gh0 = Under(q0) - gy, gh1 = Under(q1) - gy; if (gh0 < 0.02 && gh1 < 0.02) continue;
                        V3 g0 = V3.Plan(q0, gy), g1 = V3.Plan(q1, gy);
                        if (gh0 < 0.02 || gh1 < 0.02)
                        {
                            // where the roof comes down to the wall head the filling ends in a point
                            var apex = gh0 < 0.02 ? V3.Plan(q1, gy + gh1) : V3.Plan(q0, gy + gh0);
                            if (V3.Dot(V3.Cross(g1 - g0, apex - g0), o3) >= 0) mb.Tri(Mat.Wall, g0, g1, apex); else mb.Tri(Mat.Wall, g0, apex, g1);
                        }
                        else House.GridOut(mb, Mat.Wall, g0, g1, V3.Plan(q1, gy + gh1), V3.Plan(q0, gy + gh0), o3, lv == 0 ? 1e9 : 0.45);
                    }
                }
                mb.Weights = saved;
            }

            // ---- the ridge
            for (double a = s0 + 0.3; a < s1 - 0.2; a += 0.45)
            {
                double be = 0, bt = 0; for (double b = t0; b <= t1; b += 0.12) { double e = Run(ax * a + cr * b); if (e > be) { be = e; bt = b; } }
                if (be >= 0.88 * R * (kind == RidgeKind.Stepped ? stepK : 1) && be > 0.5) { var p = ax * a + cr * bt; res.Ridge.Add(V3.Plan(p, Top(p))); }
            }
            if (lv >= 1 && kind != RidgeKind.LeanTo && res.Ridge.Count >= 2)
            {
                var w0 = mb.Weights; mb.Weights = p => new V3(0, 0.3, 0.5);
                V3 On(V2 p, double lift) => V3.Plan(p, Top(p) + lift);
                for (int k = 0; k < res.Ridge.Count; k++)
                {
                    var c3 = res.Ridge[k]; var c2 = new V2(c3.X, c3.Z);
                    if (thatch && k % 2 == 0)
                    {
                        // crossed spars pinning the ridge
                        double sk = r.Range(-0.15, 0.15), reach = r.Range(0.45, 0.7);
                        foreach (var sg in new[] { -1.0, 1.0 })
                            Props.Bar(mb, Mat.Timber, On(c2 + cr * (sg * reach) + ax * sk, 0.03), On(c2 - cr * (sg * 0.16) + ax * (sk + r.Range(-0.08, 0.08)), r.Range(0.18, 0.34)), r.Range(0.014, 0.022));
                    }
                    else if (s.Stuff == RoofStuff.Slab)
                        House.Block(mb, Mat.Stone, On(c2, 0.03), V3.Plan(ax, 0), Up, V3.Plan(cr, 0), r.Range(0.18, 0.26), r.Range(0.05, 0.08), r.Range(0.14, 0.2), r, 0.02, 0.015);
                    if (strands != null && lv >= 2)
                        for (int q = 0; q < 110; q++)
                        {
                            var p = c2 + ax * rs.Range(-0.25, 0.25) + cr * rs.Range(-0.22, 0.22);
                            Strand(On(p, 0.0), (Up * rs.Range(0.2, 1) + V3.Plan(cr, 0) * rs.Range(-1, 1) + V3.Plan(ax, 0) * rs.Range(-0.6, 0.6)).Norm, Up, rs.Range(0.05, 0.2), strandW);
                        }
                }
                if (s.Stuff == RoofStuff.Shingle || s.Stuff == RoofStuff.Boards)
                {
                    // a driftwood pole along the ridge and stones to hold the boards down
                    for (int k = 0; k + 1 < res.Ridge.Count; k++) Props.Bar(mb, Mat.Timber, res.Ridge[k] + Up * 0.05, res.Ridge[k + 1] + Up * 0.05, 0.05);
                    int ns = s.Stuff == RoofStuff.Boards ? 5 + r.Int(6) : 0;
                    for (int k = 0; k < ns; k++) { var p = ax * r.Range(s0, s1) + cr * r.Range(t0, t1); if (Sd(p, out _, out _) + rr > 0.3 && Free(V3.Plan(p, 0), 0.4)) { var gn = NormalAt(p); var gt = V3.Cross(gn, V3.Plan(cr, 0)).Norm; House.Block(mb, Mat.Stone, On(p, 0.06), gt, gn, V3.Cross(gt, gn), r.Range(0.1, 0.2), r.Range(0.05, 0.09), r.Range(0.08, 0.16), r, 0.03, 0.02); } }
                }
                mb.Weights = w0;
            }
            // ropes over a thatched ridge, each weighted by a stone hanging at either eave
            if (lv >= 1 && thatch && kind != RidgeKind.LeanTo && r.Chance(s.Stuff == RoofStuff.HomeThatch ? 1 : 0.5))
            {
                var w0 = mb.Weights; mb.Weights = p => new V3(0, 0.2, 0.5);
                int ropes = Math.Max(1, (int)((s1 - s0) / 1.7));
                for (int k = 0; k < ropes; k++)
                {
                    double a = s0 + (k + 0.5 + r.Range(-0.3, 0.3)) / ropes * (s1 - s0), skew = r.Range(-0.12, 0.12); if (r.Chance(0.3)) continue; var pts = new List<V3>();
                    for (double b = t0 - over; b <= t1 + over; b += 0.2) { var q = ax * (a + (b - t0) * skew) + cr * b; if (Sd(q, out _, out _) + rr > 0.06 && !InHole(q)) pts.Add(V3.Plan(q, Top(q) + 0.03)); }
                    if (pts.Count < 4) continue;
                    for (int i = 0; i + 1 < pts.Count; i++) Props.Bar(mb, Mat.Reed, pts[i], pts[i + 1], 0.011);
                    foreach (var end in new[] { pts[0], pts[pts.Count - 1] })
                    {
                        var outw = new V3(end.X - res.Peak.X, 0, end.Z - res.Peak.Z).Norm; var hang = end - Up * r.Range(0.3, 0.55) + outw * 0.1;
                        if (!Free(hang, 0.2)) continue;
                        Props.Bar(mb, Mat.Reed, end, hang, 0.011);
                        House.Block(mb, Mat.Stone, hang - Up * 0.07, V3.Plan(ax, 0), Up, V3.Plan(cr, 0), r.Range(0.06, 0.09), r.Range(0.07, 0.1), r.Range(0.05, 0.08), r, 0.018, 0.01);
                    }
                }
                mb.Weights = w0;
            }

            // ---- growth: grass and weeds where damp gathers, on the shaded side, at the ridge and in the hollows
            if (lv >= 1 && (thatch || turf) && s.Stuff != RoofStuff.FreshThatch)
            {
                int clusters = turf || s.Stuff == RoofStuff.MossThatch ? 6 + r.Int(6) : s.Stuff == RoofStuff.HomeThatch ? 5 : 1 + r.Int(4);
                for (int k = 0; k < clusters; k++)
                {
                    V2 at = peak2; bool ok = false;
                    for (int tr = 0; tr < 12 && !ok; tr++)
                    {
                        at = ax * r.Range(s0, s1) + cr * r.Range(t0, t1); if (Sd(at, out _, out _) + rr < 0.25 || InHole(at)) continue;
                        var nrm = NormalAt(at); ok = turf || nrm.Z > 0.25 || Run(at) > 0.85 * R;   // plan y is north
                    }
                    if (!ok) continue; int tufts = (turf ? 5 : 3) + r.Int(lv >= 2 ? 8 : 4);
                    for (int q = 0; q < tufts; q++)
                    {
                        double ang = r.Range(0, 2 * Math.PI), rad = Math.Abs(r.Range(-1, 1) + r.Range(-1, 1)) * 0.45; var p = at + new V2(Math.Cos(ang), Math.Sin(ang)) * rad;
                        if (Sd(p, out _, out _) + rr < 0.12 || InHole(p) || !Free(V3.Plan(p, 0), 0.75)) continue;
                        Plants.Tuft(mb, V3.Plan(p, Top(p) - 0.015), r.Range(0.07, turf ? 0.3 : 0.2), r, lv >= 2 ? 0.5 : 0.12);
                    }
                }
            }

            // ---- a turf roof is a meadow: living grass all over it, long and combed downhill, thin and brown on the dry
            // ridge, hanging over the eave. Without it the turf reads as putty.
            // An old mossed thatch has the same only in patches: on the shaded side, by the ridge, in the hollows.
            bool mossy = s.Stuff == RoofStuff.MossThatch;
            if (lv >= 1 && (turf || mossy))
            {
                var blades = mb.Of("turf"); double area = Math.Abs(Geo.Area(ring)); int want = (int)Math.Min(lv >= 2 ? 42000 : 26000, area * (lv >= 2 ? 520 : 340));
                void T3(V3 a, V3 b, V3 c, double va, double vb, double vc, V3 nn, V3 w)
                {
                    // wound to face the way its light normal points, and that normal never square to the blade
                    var fn = V3.Cross(b - a, c - a); if (fn.Len < 1e-10) return; fn = fn.Norm; if (V3.Dot(fn, nn) < 0) { (b, c) = (c, b); (vb, vc) = (vc, vb); fn = fn * -1; } if (V3.Dot(fn, nn) < 0.35) nn = (nn + fn * 0.6).Norm;
                    int i = blades.P.Count; blades.P.Add(a); blades.P.Add(b); blades.P.Add(c); for (int q = 0; q < 3; q++) { blades.N.Add(nn); blades.W.Add(w); }
                    blades.UV.Add(new V2(0, va)); blades.UV.Add(new V2(1, vb)); blades.UV.Add(new V2(0.5, vc)); blades.Tri.Add(i); blades.Tri.Add(i + 1); blades.Tri.Add(i + 2);
                }
                for (int k = 0; k < want; k++)
                {
                    var p = ax * r.Range(s0 - over, s1 + over) + cr * r.Range(t0 - over, t1 + over); double e = Sd(p, out _, out _) + rr, pick = r.Next(); if (e < 0.015) continue;
                    double up01 = C01(Run(p) / R), thickness = C01(nz.At(p.X * 0.8 + 60, p.Y * 0.8) * 1.5 - 0.1 + (nz.At(p.X * 4 + 9, p.Y * 4) - 0.5) * 0.6), eave = Sm(0.3, 0.05, e);
                    var gn = NormalAt(p); if (mossy) { thickness = Sm(0.5, 0.95, thickness + 0.35 * C01(gn.Z * 1.6) + 0.25 * Sm(0.7, 0.95, up01) - 0.2); if (pick > thickness) continue; }
                    if (pick > 0.3 + 0.7 * thickness + eave || !Free(V3.Plan(p, 0), 0.3)) continue; var down = new V3(gn.X, 0, gn.Z); down = down.Len > 0.03 ? down.Norm : V3.Plan(cr, 0); var root = V3.Plan(p, Top(p) - 0.01);
                    double h = r.Range(0.05, 0.13) * (0.7 + 0.8 * thickness) * (1 + 0.7 * eave), a = r.Range(0, 6.28); var side = new V3(Math.Cos(a), 0, Math.Sin(a)) * r.Range(0.0022, 0.0042);
                    var stand = (gn * 0.6 + Up * 0.5 + new V3(r.Range(-0.45, 0.45), 0, r.Range(-0.45, 0.45))).Norm; var mid = root + stand * (h * 0.55) + down * (h * 0.12); var tip = mid + stand * (h * 0.22) + down * (h * r.Range(0.25, 0.55)) - Up * (h * (0.1 + 0.55 * eave));
                    double dry = C01(0.25 + 0.5 * up01 * up01 + (nz.At(p.X * 0.5, p.Y * 0.5 + 33) - 0.5) * 1.1 + r.Range(-0.2, 0.2)); var w = new V3(dry, r.Chance(0.08 + 0.12 * up01) ? 1 : 0, 0); var nn = (gn * 1.5 + stand).Norm;
                    T3(root - side, root + side, mid + side * 0.7, 0, 0, 0.55, nn, w); T3(root - side, mid + side * 0.7, mid - side * 0.7, 0, 0.55, 0.55, nn, w); T3(mid - side * 0.7, mid + side * 0.7, tip, 0.55, 0.55, 1, nn, w);
                }
            }

            // ---- a wooden roof is real split wood: every shake or plank its own piece, riven, uneven in width and length,
            // lapped over the two below and lifting a little at the butt. Drawn on a flat surface it reads as tiles.
            if (lv >= 1 && (s.Stuff == RoofStuff.Shingle || s.Stuff == RoofStuff.Boards))
            {
                var wood = mb.Of(Shake); bool plank = s.Stuff == RoofStuff.Boards; double show = plank ? r.Range(1.0, 1.35) : r.Range(0.31, 0.4), lenK = plank ? 1.25 : 2.3, wLo = plank ? 0.13 : 0.05, wHi = plank ? 0.24 : 0.135;
                var lay = new ValueNoise(Rng.Hash("shakes:" + s0 + ":" + t1));
                void Q4(V3 a, V3 b, V3 c, V3 d, V3 want, V2 ta, V2 tb, V2 tc, V2 td, V3 w)
                {
                    var nn = V3.Cross(b - a, d - a); if (nn.Len < 1e-9) return; nn = nn.Norm; bool turn = V3.Dot(nn, want) < 0; if (turn) nn = nn * -1; int i = wood.P.Count;
                    foreach (var (v, t) in new[] { (a, ta), (b, tb), (c, tc), (d, td) }) { wood.P.Add(v); wood.N.Add(nn); wood.UV.Add(t); wood.W.Add(w); }
                    foreach (int q in turn ? new[] { 0, 2, 1, 0, 3, 2 } : new[] { 0, 1, 2, 0, 2, 3 }) wood.Tri.Add(i + q);
                }
                for (int i = 0; i < n; i++)
                {
                    double L = (inner[(i + 1) % n] - inner[i]).Len; if (L < 0.3) continue; double run = show / slopeLen;
                    for (int row = 0; row * run < 2.2 * R + 1; row++)
                        for (double u = -rr - 3; u < L + rr + 3;)
                        {
                            double w = r.Range(wLo, wHi), gap = r.Range(0.002, 0.01), jig = (r.Range(-0.2, 0.2) + (r.Chance(0.06) ? -r.Range(0.15, 0.5) : 0) + (lay.At(u * 0.55 + i * 31, row * 0.8) - 0.5) * 0.9) * run, tone01 = r.Next(), tiltA = r.Range(-0.035, 0.035) + (r.Chance(0.07) ? r.Range(-0.14, 0.14) : 0), cup = r.Range(-0.012, 0.02) * (r.Chance(0.15) ? 2 : 1), twist = r.Range(-0.012, 0.012), lift = r.Range(0.004, plank ? 0.02 : 0.03); bool gone = r.Chance(plank ? 0.01 : 0.018); double lenR = r.Range(0.9, 1.1), tu = r.Range(0, 9), tv = r.Range(0, 9);
                            double uc = u + w / 2; u += w + gap; if (gone) continue;
                            var butt2 = inner[i] + eDir[i] * uc + eIn[i] * (row * run + jig - rr + 0.02); if (Sd(butt2, out _, out _) + rr < 0.01) continue;
                            var gn = NormalAt(butt2 + eIn[i] * 0.1); var fall = new V2(gn.X, gn.Z); if (fall.Len < 0.15 || V2.Dot(fall.Norm, eIn[i]) > -0.8) continue;      // this side's slope only
                            double len = show * lenK * lenR; var head2 = butt2 + eIn[i] * (len / slopeLen); if (Run(head2) > R * 1.02 || Sd(head2, out _, out _) + rr < 0.01) { len *= 0.55; head2 = butt2 + eIn[i] * (len / slopeLen); if (Sd(head2, out _, out _) + rr < 0.01) continue; }
                            if (!Free(V3.Plan(butt2, 0), w)) continue;
                            var bt = V3.Plan(butt2, Smooth(butt2)) + gn * (step + 0.012 + lift); var hd = V3.Plan(head2, Smooth(head2)) + gn * (step + 0.004); var al = (hd - bt).Norm; var sd = V3.Cross(gn, al).Norm; sd = (sd + al * tiltA).Norm; double th = plank ? 0.028 : 0.017;
                            V3 aq = bt - sd * (w / 2), bq = bt + sd * (w / 2), cq = hd + sd * (w / 2), dq = hd - sd * (w / 2), dn = gn * th; double ragged = r.Range(-0.02, 0.02); bq = bq + al * ragged;
                            var wt = new V3(tone01, 0, 0.3); var we = new V3(tone01, 1, 0.3);
                            // warped by years of wet and sun: the butt curls, one corner lifts, the edge is split and not straight
                            aq = aq + gn * Math.Max(0, cup + twist); bq = bq + gn * Math.Max(0, cup - twist); var mL = (aq * 0.6 + dq * 0.4) - gn * (cup * 0.45) + sd * r.Range(-0.006, 0.006); var mR = (bq * 0.6 + cq * 0.4) - gn * (cup * 0.45) + sd * r.Range(-0.006, 0.006);
                            Q4(aq, bq, mR, mL, gn, new V2(tu, tv), new V2(tu + w, tv), new V2(tu + w, tv + len * 0.4), new V2(tu, tv + len * 0.4), wt);
                            Q4(mL, mR, cq, dq, gn, new V2(tu, tv + len * 0.4), new V2(tu + w, tv + len * 0.4), new V2(tu + w, tv + len), new V2(tu, tv + len), wt);
                            Q4(aq, bq, bq - dn, aq - dn, al * -1, new V2(tu, tv), new V2(tu + w, tv), new V2(tu + w, tv + th), new V2(tu, tv + th), we);
                            Q4(aq, dq, dq - dn, aq - dn, sd * -1, new V2(tu, tv), new V2(tu, tv + len), new V2(tu + th, tv + len), new V2(tu + th, tv), wt);
                            Q4(bq, cq, cq - dn, bq - dn, sd, new V2(tu, tv), new V2(tu, tv + len), new V2(tu + th, tv + len), new V2(tu + th, tv), wt);
                        }
                }
            }

            // ---- a roof part fallen in: bare rafters over the dark
            if (holeR > 0 && lv >= 1)
            {
                var w0 = mb.Weights; mb.Weights = p => new V3(0, 0.4, 0.9);
                var g = NormalAt(hole); var dn = new V2(g.X, g.Z); dn = dn.Len > 0.05 ? dn.Norm : cr; var al = dn.Perp;
                for (int k = -2; k <= 2; k++)
                {
                    var c2 = hole + al * (k * holeR * 0.45 + r.Range(-0.08, 0.08)); var lo = c2 + dn * holeR * 1.5; var hi = c2 - dn * holeR * 1.5;
                    if (k != 0 && r.Chance(0.25)) continue;
                    Props.Bar(mb, Mat.Timber, V3.Plan(lo, Smooth(lo) - thick * 0.9), V3.Plan(hi, Smooth(hi) - thick * 0.9 - (r.Chance(0.3) ? r.Range(0.2, 0.5) : 0)), r.Range(0.035, 0.05));
                }
                double fy = s.WallTop - 0.9; var c3 = V3.Plan(hole, fy);
                for (int k = 0; k < 8; k++) { double a1 = k * Math.PI / 4, a2 = (k + 1) * Math.PI / 4; mb.Tri(Mat.Dark, c3, c3 + new V3(Math.Cos(a2), 0, Math.Sin(a2)) * holeR * 2.4, c3 + new V3(Math.Cos(a1), 0, Math.Sin(a1)) * holeR * 2.4); }
                mb.Weights = w0;
            }

            // ---- the smoke hole: a crooked stub of sooted stones through the roof, off the ridge
            if (s.Smoke && lv >= 1)
            {
                var w0 = mb.Weights; mb.Weights = p => new V3(0, 0.9, 0.8);
                var at = res.Ridge.Count > 0 ? res.Ridge[Math.Min(res.Ridge.Count - 1, (int)(res.Ridge.Count * r.Range(0.25, 0.4)))] : res.Peak;
                var p2 = new V2(at.X, at.Z) + cr * r.Range(-0.3, 0.3); var lean = new V3(r.Range(-0.16, 0.16), 1, r.Range(-0.16, 0.16)).Norm; var foot = V3.Plan(p2, Top(p2) - 0.25);
                double hgt = r.Range(0.75, 0.95);
                for (int tier = 0; tier < 5; tier++)
                {
                    double rad = 0.3 - tier * 0.025, y = tier * hgt / 5 + 0.08; int m = 7 - tier / 2; double tw = r.Range(0, 1);
                    for (int k = 0; k < m; k++)
                    {
                        double a = (k + tw) * 2 * Math.PI / m + r.Range(-0.1, 0.1); var dk = new V3(Math.Cos(a), 0, Math.Sin(a)); var tk = new V3(-Math.Sin(a), 0, Math.Cos(a));
                        House.Block(mb, Mat.Stone, foot + lean * y + dk * rad, tk, lean, dk, rad * Math.PI / m * r.Range(0.85, 1.05), hgt / 10 * r.Range(0.9, 1.15), r.Range(0.07, 0.1), r, 0.02, 0.012);
                    }
                }
                var top = foot + lean * (hgt + 0.02);
                for (int k = 0; k < 8; k++) { double a1 = k * Math.PI / 4, a2 = (k + 1) * Math.PI / 4; mb.Tri(Mat.Dark, top, top + new V3(Math.Cos(a2), 0, Math.Sin(a2)) * 0.2, top + new V3(Math.Cos(a1), 0, Math.Sin(a1)) * 0.2); }
                res.Smoke = top + Up * 0.1; mb.Weights = w0;
            }
            Tidy(mb, began, s.Bound);
            return res;
        }

        /// Last pass over what this roof added: a triangle wound against its own normals is turned, and where the roof
        /// must keep to an outline, any dressing that would pass it (a rope end, a grass blade) is left off.
        static void Tidy(MeshBuilder mb, Dictionary<string, (int p, int t)> began, IList<V2> bound)
        {
            foreach (var kv in mb.Parts)
            {
                var part = kv.Value; began.TryGetValue(kv.Key, out var b0);
                bool Out(V3 q) { var q2 = new V2(q.X, q.Z); if (Geo.Inside(bound, q2)) return false; for (int k = 0; k < bound.Count; k++) if (Geo.SegDist(q2, bound[k], bound[(k + 1) % bound.Count], out _) < 0.004) return false; return true; }
                int w = b0.t;
                for (int t = b0.t; t + 2 < part.Tri.Count; t += 3)
                {
                    int a = part.Tri[t], b = part.Tri[t + 1], c = part.Tri[t + 2];
                    if (bound != null && (Out(part.P[a]) || Out(part.P[b]) || Out(part.P[c]))) continue;
                    var g = V3.Cross(part.P[b] - part.P[a], part.P[c] - part.P[a]); var nn = part.N[a] + part.N[b] + part.N[c];
                    if (kv.Key == Mat.Thatch || kv.Key == Shingle || kv.Key == Slab)
                    {
                        // a splinter thinner than a finger at the drawn-in edge has no sure facing: left out
                        double e = Math.Max((part.P[b] - part.P[a]).Len, Math.Max((part.P[c] - part.P[b]).Len, (part.P[a] - part.P[c]).Len));
                        if (g.Len < e * 0.04) continue;
                    }
                    if (V3.Dot(g, nn) < 0) { int x = b; b = c; c = x; }
                    part.Tri[w] = a; part.Tri[w + 1] = b; part.Tri[w + 2] = c; w += 3;
                }
                if (w < part.Tri.Count) part.Tri.RemoveRange(w, part.Tri.Count - w);
                if (bound == null) continue;
                for (int i = b0.p; i < part.P.Count; i++)
                {
                    if (!Out(part.P[i])) continue;   // no longer part of any triangle: laid on the outline so nothing measures it outside
                    var q2 = new V2(part.P[i].X, part.P[i].Z); double bd = 1e9; V2 bn = q2;
                    for (int k = 0; k < bound.Count; k++) { double dd = Geo.SegDist(q2, bound[k], bound[(k + 1) % bound.Count], out double bt); if (dd < bd) { bd = dd; bn = V2.Lerp(bound[k], bound[(k + 1) % bound.Count], bt); } }
                    part.P[i] = V3.Plan(bn, part.P[i].Y);
                }
            }
        }
    }
}
