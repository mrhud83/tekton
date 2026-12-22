// The humble big things of the village, and its few old shrines.
//
//   steading    every large footprint (kind "compound", or "asclepeion" with a basin): never one tall
//               box. The footprint's rectangle is cut into bays of unequal width; each is a low barn
//               of rubble under a thatched or turf roof (boat shed, net loft, storehouse), or a barn
//               at one end with a walled yard and a lean-to at the other, or a yard alone.
//   shrine      a mapped place of worship (kind "sanctuary"): a low broken precinct wall of field
//               stone on the real outline round an open court, and inside it a small, very old hut
//               of rough stone under turf, or only its walls, with two old driftwood posts, a worn
//               threshold, an offering ledge, living rock and a turf bank. How far gone it is comes
//               from the seed. At most one quiet thing is given as an anchor: "lamp" or "stone".
//
// Hand-built, not ruled: blocks are laid a little out of true (Blk, Segs), and when the building is
// finished the whole of it settles through one smooth field (Warp), so ridges sag and no long edge
// is ruler-straight. The field depends on position only, so the Far version settles the same way.
// Ivy (material "leaf") creeps on walls in the near version only.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public static partial class Civic
    {
        /// Old thatch: its own surface (tools/lookdev/monument.py), greyer and rougher than fresh reed.
        public const string Thatch = "thatch";

        
        // ---- repeatable noise ----
        static double H01(double x, double y, double z, ulong k)
        {
            unchecked
            {
                ulong h = (ulong)(long)Math.Round(x * 1000) * 0x9E3779B97F4A7C15UL ^ (ulong)(long)Math.Round(y * 1000) * 0xC2B2AE3D27D4EB4FUL ^ (ulong)(long)Math.Round(z * 1000) * 0x165667B19E3779F9UL ^ (k * 0xD6E8FEB86659FD93UL);
                h ^= h >> 30; h *= 0xBF58476D1CE4E5B9UL; h ^= h >> 27; h *= 0x94D049BB133111EBUL; h ^= h >> 31;
                return (h >> 11) * (1.0 / 9007199254740992.0);
            }
        }
        /// Smooth value noise, 0..1.
        static double Noise(double x, double y, double z, ulong k)
        {
            double fx = Math.Floor(x), fy = Math.Floor(y), fz = Math.Floor(z); double tx = x - fx, ty = y - fy, tz = z - fz;
            tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty); tz = tz * tz * (3 - 2 * tz);
            double L(double dx, double dy, double dz) => H01(fx + dx, fy + dy, fz + dz, k);
            double a = L(0, 0, 0) + (L(1, 0, 0) - L(0, 0, 0)) * tx, b = L(0, 1, 0) + (L(1, 1, 0) - L(0, 1, 0)) * tx;
            double c = L(0, 0, 1) + (L(1, 0, 1) - L(0, 0, 1)) * tx, d = L(0, 1, 1) + (L(1, 1, 1) - L(0, 1, 1)) * tx;
            double e = a + (b - a) * ty, f = c + (d - c) * ty;
            return e + (f - e) * tz;
        }

        /// Settlement: roofs and wall heads sag by some centimetres over several metres, walls lean a
        /// little. Nothing moves outwards past the design rectangle, nothing at its edge moves sideways.
        static V3 Warp(Ctx cx, V3 p)
        {
            var rc = cx.Rect; var q = new V2(p.X, p.Z) - rc.C; double e = Math.Min(rc.Hs - Math.Abs(V2.Dot(q, rc.S)), rc.Hf - Math.Abs(V2.Dot(q, rc.F)));
            double hA = Clamp(e * 0.5, 0, 0.045), k = Clamp01((p.Y - cx.Floor) / 2.6), g = Clamp01((p.Y - cx.Floor + 0.3) / 1.5);
            double dx = hA * g * (Noise(p.X / 5.3, p.Y / 6.1, p.Z / 5.3, cx.Hk) - 0.5) * 2, dz = hA * g * (Noise(p.X / 5.3 + 31, p.Y / 6.1, p.Z / 5.3 + 17, cx.Hk) - 0.5) * 2;
            double dy = -k * (1 + 1.5 * cx.Ruin) * (0.15 * Noise(p.X / 7.5, 0.5, p.Z / 7.5, cx.Hk + 1) + 0.035 * Noise(p.X / 1.9, 0.5, p.Z / 1.9, cx.Hk + 2));
            return new V3(p.X + dx, p.Y + dy, p.Z + dz);
        }

        static Frame In(Frame f, double m) => f.Sub(-f.Hs + m, f.Hs - m, -f.Hf + m, f.Hf - m);
        static double Yaw(V2 dir) => Math.Atan2(dir.Y, dir.X);
        static void Anchor(Ctx cx, string kind, V2 at, double y, V2 facing, double scale) => cx.Res.Anchors.Add((kind, V3.Plan(at, y), Yaw(facing), scale));

        // ---- hand-laid parts ----

        /// A block laid a little out of true: each corner drawn in by up to j, the top by up to j.
        static void Blk(Ctx cx, string mat, Frame fr, double y0, double y1, bool noBottom = true, double j = 0.01)
        {
            if (fr.Hs < 0.004 || fr.Hf < 0.004 || y1 - y0 < 0.004) return;
            if (cx.Far || j <= 0) { Block(cx.Mb, mat, fr, y0, y1, noBottom); return; }
            var c = new V3[8]; double js = Math.Min(j, fr.Hs * 0.2), jf = Math.Min(j, fr.Hf * 0.2), jy = Math.Min(j, (y1 - y0) * 0.15);
            for (int i = 0; i < 8; i++)
            {
                int a = (i & 1) == 0 ? -1 : 1, b = (i & 2) == 0 ? -1 : 1; bool t = (i & 4) != 0;
                var p = fr.P(a * fr.Hs, b * fr.Hf); double y = t ? y1 : y0;
                var q = p - fr.S * (a * js * H01(p.X, y, p.Y, 1)) - fr.F * (b * jf * H01(p.X, y, p.Y, 2));
                c[i] = V3.Plan(q, t ? y - jy * H01(p.X, y, p.Y, 3) : y);
            }
            var mb = cx.Mb; V3 s = V3.Plan(fr.S, 0), f = V3.Plan(fr.F, 0);
            QuadOut(mb, mat, c[1], c[3], c[7], c[5], s); QuadOut(mb, mat, c[0], c[2], c[6], c[4], s * -1);
            QuadOut(mb, mat, c[2], c[3], c[7], c[6], f); QuadOut(mb, mat, c[0], c[1], c[5], c[4], f * -1);
            QuadOut(mb, mat, c[4], c[5], c[7], c[6], Up);
            if (!noBottom) QuadOut(mb, mat, c[0], c[1], c[3], c[2], Up * -1);
        }

        /// A long member made of pieces of unequal length along the frame's longer side.
        static void Segs(Ctx cx, string mat, Frame fr, double y0, double y1, double lmin, double lmax, double gap = 0.008, double jv = 0.012, bool noBottom = true)
        {
            var r = cx.Det();
            if (cx.Far) { Block(cx.Mb, mat, fr, y0, y1, noBottom); return; }
            bool alongS = fr.Hs >= fr.Hf; double L = 2 * (alongS ? fr.Hs : fr.Hf), u = 0;
            while (u < L - 1e-6)
            {
                double len = r.Range(lmin, lmax); if (L - u - len < lmin * 0.6) len = L - u;
                double a = -L / 2 + u + (u > 0 ? gap / 2 : 0), b = -L / 2 + u + len - (u + len < L - 1e-6 ? gap / 2 : 0);
                Blk(cx, mat, alongS ? fr.Sub(a, b, -fr.Hf, fr.Hf) : fr.Sub(-fr.Hs, fr.Hs, a, b), y0, y1 - r.Range(0, jv), noBottom);
                u += len;
            }
        }

        static void Top(Ctx cx, string mat, Frame f, double y)
        {
            var c = f.Corners(); GridOut(cx.Mb, mat, V3.Plan(c[0], y), V3.Plan(c[1], y), V3.Plan(c[2], y), V3.Plan(c[3], y), Up, cx.Far ? 1e9 : 2.0);
        }





        /// A closed block of rooms: plastered walls with openings on any side, flat roof, thick parapet.
        static void Shell(Ctx cx, Frame w, double y0, double floor, double eave, double parapet, List<Opening>[] ops, Rng r)
        {
            var mb = cx.Mb; var q = w.Corners(); double top = eave + parapet;
            for (int k = 0; k < 4; k++) Wall(cx, q[k], q[(k + 1) % 4], y0, floor, top, ops?[k], r, false);
            var c = w.Corners(); GridOut(mb, Mat.Roof, V3.Plan(c[0], eave), V3.Plan(c[1], eave), V3.Plan(c[2], eave), V3.Plan(c[3], eave), Up, cx.Far ? 1e9 : 2.0);
            var inn = Inset(q, 0.4);
            if (inn == null || parapet < 0.05) return;
            for (int k = 0; k < 4; k++)
            {
                int n = (k + 1) % 4; var inw = V3.Plan(OutOf(q[k], q[n]) * -1, 0);
                GridOut(mb, Mat.Wall, V3.Plan(inn[k], eave), V3.Plan(inn[n], eave), V3.Plan(inn[n], top), V3.Plan(inn[k], top), inw, cx.Far ? 1e9 : 2.0);
                QuadOut(mb, Mat.Wall, V3.Plan(q[k], top), V3.Plan(q[n], top), V3.Plan(inn[n], top), V3.Plan(inn[k], top), Up);
            }
        }







        /// Ivy on the face a→b (outside to the right): strands of small leaves creeping up from y0.
        static void Ivy(Ctx cx, V2 a, V2 b, double y0, double y1, double off, double density)
        {
            if (cx.Far || cx.Rect == null) return; double L = (b - a).Len; if (L < 0.3 || y1 - y0 < 0.6) return;
            var r = cx.Det(); var mb = cx.Mb; var dir = (b - a).Norm; var o = OutOf(a, b); V3 o3 = V3.Plan(o, 0), al = V3.Plan(dir, 0);
            int strands = Math.Max(1, (int)(L * density * r.Range(0.5, 1.2))); double u0 = r.Range(0, L), spread = r.Range(0.8, 3.5);
            for (int sn = 0; sn < strands; sn++)
            {
                double u = u0 + r.Range(-spread, spread), y = y0 + r.Range(0, 0.3), top = y0 + (y1 - y0) * r.Range(0.25, 1), drift = r.Range(-0.12, 0.12);
                while (y < top - 0.12 && cx.Leaves < 13000)
                {
                    y += r.Range(0.09, 0.2); u += drift + r.Range(-0.1, 0.1); if (u < 0.1 || u > L - 0.1) break;
                    int nl = r.Chance(0.5) ? 3 : 2;
                    for (int q = 0; q < nl; q++)
                    {
                        double hz = r.Range(0.07, 0.125);
                        var c = V3.Plan(a + dir * (u + r.Range(-0.24, 0.24)) + o * (off + r.Range(0.02, 0.045)), Math.Min(y + r.Range(-0.06, 0.06), y1 - 0.15));
                        var n = (o3 + al * r.Range(-0.45, 0.45) + Up * r.Range(-0.2, 0.45)).Norm; var t = V3.Cross(Up, n).Norm * hz; var bt = V3.Cross(n, t.Norm) * (hz * 1.25);
                        V3 p0 = c - t - bt, p1 = c + t - bt, p2 = c + t + bt, p3 = c - t + bt;
                        QuadOut(mb, Mat.Leaf, p0, p1, p2, p3, n); QuadOut(mb, Mat.Leaf, p0, p1, p2, p3, n * -1); cx.Leaves++;
                    }
                }
            }
        }


        /// What is left of a room: thick walls broken off at uneven heights, open to the sky.
        static void RuinWalls(Ctx cx, Frame w, double y0, double hmax, List<Opening> front, double frontMin, Rng r)
        {
            double t = Math.Min(0.6, Math.Min(w.Hs, w.Hf) * 0.4); var mb = cx.Mb;
            void Piece(Frame f, double h, List<Opening>[] ops)
            {
                Shell(cx, f, cx.Base, y0, y0 + h, 0, ops, r);
                var q = f.Corners(); for (int k = 0; k < 4; k++) if ((q[(k + 1) % 4] - q[k]).Len > 1.5) Ivy(cx, q[k], q[(k + 1) % 4], y0, y0 + h, 0.02, 1.5);
            }
            var fo = new List<Opening>[4]; fo[2] = front;
            Piece(w.Sub(-w.Hs, w.Hs, w.Hf - t, w.Hf), Math.Max(frontMin, hmax * r.Range(0.35, 0.8)), fo);
            Piece(w.Sub(-w.Hs, w.Hs, -w.Hf, -w.Hf + t), hmax * r.Range(0.45, 1.0), null);
            foreach (var sg in new[] { -1.0, 1.0 })
            {
                int n = Math.Max(1, (int)Math.Round((2 * w.Hf - 2 * t) / r.Range(3, 5))); double f0 = -w.Hf + t;
                for (int k = 0; k < n; k++)
                {
                    double f1 = k == n - 1 ? w.Hf - t : f0 + (2 * w.Hf - 2 * t) / n * r.Range(0.8, 1.2); f1 = Math.Min(f1, w.Hf - t);
                    if (f1 - f0 > 0.3) Piece(sg > 0 ? w.Sub(w.Hs - t, w.Hs, f0, f1) : w.Sub(-w.Hs, -w.Hs + t, f0, f1), hmax * r.Range(0.12, 0.9), null);
                    f0 = f1;
                }
            }
            Top(cx, Mat.Ground, In(w, t), y0 + 0.01);
        }

        /// An old precinct wall on the real outline: field stone in stretches of uneven height, fallen in places.
        static void RubbleWall(Ctx cx, List<V2> ring, double thick, double y0, double top, List<(int edge, double u0, double u1)> gaps, Rng r)
        {
            var mb = cx.Mb; int n = ring.Count; var inn = Inset(ring, thick);
            if (inn == null) { RingWall(cx, ring, thick, y0, top, Mat.Wall, gaps, null, true); return; }
            for (int i = 0; i < n; i++)
            {
                V2 a = ring[i], b = ring[(i + 1) % n], ia = inn[i], ib = inn[(i + 1) % n]; double L = (b - a).Len; if (L < 0.05) continue;
                var o = V3.Plan(OutOf(a, b), 0); var al = V3.Plan((b - a).Norm, 0); double u = 0;
                var cuts = new List<double>(); if (gaps != null) foreach (var g in gaps) if (g.edge == i) { cuts.Add(g.u0); cuts.Add(g.u1); }
                while (u < L - 1e-6)
                {
                    double len = r.Range(1.6, 3.8); if (L - u - len < 1.2) len = L - u; double u1 = u + len;
                    foreach (var c in cuts) if (c > u + 1e-6 && c < u1 - 1e-6) u1 = c;
                    bool gap = false; if (gaps != null) foreach (var g in gaps) if (g.edge == i && (u + u1) / 2 > g.u0 && (u + u1) / 2 < g.u1) gap = true;
                    double h = (top - cx.Floor) * (r.Chance(0.18 + 0.4 * cx.Ruin) ? r.Range(0.2, 0.55) : r.Range(0.78, 1.08)), y1 = cx.Floor + h;
                    if (!gap && u1 - u > 0.05)
                    {
                        V2 A = V2.Lerp(a, b, u / L), B = V2.Lerp(a, b, u1 / L), IA = V2.Lerp(ia, ib, u / L), IB = V2.Lerp(ia, ib, u1 / L);
                        GridOut(mb, Mat.Wall, V3.Plan(A, y0), V3.Plan(B, y0), V3.Plan(B, y1), V3.Plan(A, y1), o, cx.Cell);
                        GridOut(mb, Mat.Wall, V3.Plan(IA, y0), V3.Plan(IB, y0), V3.Plan(IB, y1), V3.Plan(IA, y1), o * -1, cx.Cell);
                        QuadOut(mb, Mat.Wall, V3.Plan(A, y1), V3.Plan(B, y1), V3.Plan(IB, y1), V3.Plan(IA, y1), Up);
                        QuadOut(mb, Mat.Wall, V3.Plan(A, y0), V3.Plan(IA, y0), V3.Plan(IA, y1), V3.Plan(A, y1), al * -1);
                        QuadOut(mb, Mat.Wall, V3.Plan(B, y0), V3.Plan(IB, y0), V3.Plan(IB, y1), V3.Plan(B, y1), al);
                        if (u1 - u > 1.5) Ivy(cx, IB, IA, cx.Floor, y1 + 0.1, 0.02, 0.8);
                    }
                    u = u1;
                }
            }
        }

        /// Living rock breaking through the paving: a lumpy mound within radius R of c.
        static void Outcrop(Ctx cx, V2 c, double R, double h, double y0, string mat = Mat.Stone)
        {
            var mb = cx.Mb; int nr = cx.Far ? 2 : 5, ns = cx.Far ? 8 : 16; ulong k = cx.Hk + 21;
            V3 P(int i, int j)
            {
                if (i == 0) return V3.Plan(c, y0 + h * (0.8 + 0.2 * Noise(c.X, 0, c.Y, k)));
                double a = 2 * Math.PI * (j % ns) / ns, t = (double)i / nr, rad = R * (0.62 + 0.38 * Noise(Math.Cos(a) * 1.3 + c.X, Math.Sin(a) * 1.3 + c.Y, 3, k)) * t;
                var q = c + new V2(Math.Cos(a), Math.Sin(a)) * rad;
                double y = i == nr ? y0 - 0.06 : y0 + h * Math.Pow(1 - t, 0.75) * (0.55 + 0.9 * Noise(q.X * 0.9, 7, q.Y * 0.9, k)) + 0.12 * h * (Noise(q.X * 3.1, 9, q.Y * 3.1, k) - 0.5);
                return V3.Plan(q, y);
            }
            void T(V3 a, V3 b, V3 d) { if (V3.Cross(b - a, d - a).Len < 1e-6) return; if (V3.Cross(b - a, d - a).Y >= 0) mb.Tri(mat, a, b, d); else mb.Tri(mat, a, d, b); }
            for (int j = 0; j < ns; j++)
            {
                T(P(0, 0), P(1, j), P(1, j + 1));
                for (int i = 1; i < nr; i++) { T(P(i, j), P(i + 1, j), P(i + 1, j + 1)); T(P(i, j), P(i + 1, j + 1), P(i, j + 1)); }
            }
        }


        // ---- the steading ----

        static Frame Long(Frame f) => f.Hs >= f.Hf ? f : new Frame { C = f.C, S = f.F * -1, F = f.S, Hs = f.Hf, Hf = f.Hs };
        static Func<V3, V3> Rubbly(Ctx cx, Func<V3, V3> w0, double more) => p => { var w = w0(p); return new V3(Clamp01(w.X + more + 0.8 * (Noise(p.X * 0.5, p.Y * 0.7, p.Z * 0.5, cx.Hk + 9) - 0.35)), w.Y, w.Z); };

        /// A low barn: rubble walls, gable ends, a thatched or turf roof with its ridge along the longer side.
        static void Barn(Ctx cx, Frame b0, double fl, double wallH, string roof, V2 doorTo, Rng r)
        {
            var b = Long(b0); if (b.Hf < 1.0 || b.Hs < 1.2) return;
            var mb = cx.Mb; double ye = fl + wallH, rise = Clamp(0.8 * b.Hf * r.Range(0.85, 1.1), 0.8, 3.0), yr = ye + rise, ov = 0.22, t = 0.42, sl = rise / b.Hf;
            V3 P(double s, double f, double y) => V3.Plan(b.P(s, f), y); V3 S3 = V3.Plan(b.S, 0), F3 = V3.Plan(b.F, 0);
            var w0 = mb.Weights; mb.Weights = Rubbly(cx, w0, 0.8);
            var q = b.Corners(); int ds = 0; double best = -9;
            for (int k = 0; k < 4; k++) { double d = V2.Dot(OutOf(q[k], q[(k + 1) % 4]), doorTo) + 0.2 * (q[(k + 1) % 4] - q[k]).Len / (b.Hs * 2); if (d > best) { best = d; ds = k; } }
            for (int k = 0; k < 4; k++)
            {
                double L = (q[(k + 1) % 4] - q[k]).Len; List<Opening> ops = null;
                if (k == ds) { double dw = Math.Min(r.Range(1.3, 2.2), L - 1.3), dh = Math.Min(wallH - 0.6, r.Range(1.9, 2.3)), u = L * r.Range(0.3, 0.7); if (dw > 0.8) ops = new List<Opening> { new Opening { U0 = u - dw / 2, U1 = u + dw / 2, V0 = 0, V1 = dh, Door = true } }; }
                else if (L > 4 && r.Chance(0.5)) { double u = L * r.Range(0.3, 0.7); ops = new List<Opening> { new Opening { U0 = u - 0.2, U1 = u + 0.2, V0 = wallH - 1.25, V1 = wallH - 0.75 } }; }
                Wall(cx, q[k], q[(k + 1) % 4], cx.Base, fl, ye, ops, r, false);
                if (L > 2 && r.Chance(0.2 + 0.5 * cx.Ruin)) Ivy(cx, q[k], q[(k + 1) % 4], fl, ye, 0.02, 1.2);
            }
            foreach (var sg in new[] { -1.0, 1.0 })
            {
                V3 a = P(sg * b.Hs, -b.Hf, ye), c = P(sg * b.Hs, b.Hf, ye), top = P(sg * b.Hs, 0, yr - 0.04);
                if (V3.Dot(V3.Cross(c - a, top - a), S3 * sg) >= 0) mb.Tri(Mat.Wall, a, c, top); else mb.Tri(Mat.Wall, a, top, c);
            }
            mb.Weights = w0;
            double S2 = b.Hs + ov, F2 = b.Hf + ov, y0 = ye - ov * sl;
            // old thatch or turf: thick, sagging along the ridge, laid in courses with ragged eaves
            double sagAmt = Math.Min(0.05 * b.Hs, 0.1 + 0.25 * H01(b.C.X, 3, b.C.Y, cx.Hk));
            double Sag(double s) => -sagAmt * (1 - (s / S2) * (s / S2));
            int ns = cx.Far ? Math.Max(1, (int)Math.Ceiling(2 * S2 / 4)) : Math.Max(2, (int)Math.Ceiling(2 * S2 / 0.8)), nf = cx.Far ? 1 : 4;
            foreach (var fs in new[] { -1.0, 1.0 })
            {
                V3 n = (F3 * (fs * rise) + Up * b.Hf).Norm;
                V3 Pt(int i, int j, double lift)
                {
                    double s = -S2 + 2 * S2 * i / ns, v = (double)j / nf, rag = j == 0 && !cx.Far ? 0.15 * H01(b.C.X + s * 1.7, fs, b.C.Y, cx.Hk + 3) : 0, fa = (F2 - rag) * (1 - v);
                    double y = y0 + t + (yr - y0) * (1 - fa / F2) + Sag(s) * (0.35 + 0.65 * v) + (cx.Far ? 0 : 0.05 * (Noise(b.C.X + s * 0.9, j * 1.3 + fs, b.C.Y, cx.Hk + 4) - 0.5)) + lift;
                    return P(s, fs * fa, y);
                }
                for (int jn = 0; jn < nf; jn++) for (int i = 0; i < ns; i++)
                    {
                        double lip = cx.Far || jn == 0 ? 0 : 0.07;
                        QuadOut(mb, roof, Pt(i, jn, lip), Pt(i + 1, jn, lip), Pt(i + 1, jn + 1, 0), Pt(i, jn + 1, 0), n);
                        if (lip > 0) QuadOut(mb, roof, Pt(i, jn, 0), Pt(i + 1, jn, 0), Pt(i + 1, jn, lip), Pt(i, jn, lip), F3 * fs);
                        if (jn == 0) QuadOut(mb, roof, Pt(i, 0, -t), Pt(i + 1, 0, -t), Pt(i + 1, 0, 0), Pt(i, 0, 0), F3 * fs);
                    }
                for (int jn = 0; jn < nf; jn++) foreach (var i in new[] { 0, ns }) QuadOut(mb, roof, Pt(i, jn, -t), Pt(i, jn + 1, -t), Pt(i, jn + 1, 0), Pt(i, jn, 0), S3 * (i == 0 ? -1 : 1));
                QuadOut(mb, Mat.Timber, P(-S2, fs * F2, y0), P(S2, fs * F2, y0), P(S2, 0, yr), P(-S2, 0, yr), n * -1);
                // ropes over the ridge, each weighted with a stone at the eave
                if (!cx.Far) for (double s = -S2 + 0.7 + H01(b.C.X, fs, b.C.Y, cx.Hk + 5); s < S2 - 0.6; s += 1.5 + 0.9 * H01(b.C.X + s, fs, b.C.Y, cx.Hk + 6))
                    {
                        V3 a = P(s, fs * (F2 - 0.22), y0 + t + (yr - y0) * (0.22 / F2) + Sag(s) * 0.4) + n * 0.05, c = P(s, 0, yr + t + Sag(s)) + n * 0.03, dir = (c - a).Norm;
                        mb.Box(Mat.Timber, (a + c) * 0.5, S3, n, dir, 0.022, 0.018, (c - a).Len / 2);
                        mb.Box(Mat.Stone, a + n * 0.07, S3, n, dir, 0.1 + 0.06 * H01(s, fs, b.C.Y, cx.Hk + 7), 0.08, 0.1 + 0.05 * H01(s, fs, b.C.X, cx.Hk + 8));
                    }
            }
            // the ridge roll in bundles of unequal length: the same pieces near and far, so the skyline matches
            for (double s = -S2 + 0.05; s < S2 - 0.05 - 1e-6;)
            {
                double e = Math.Min(S2 - 0.05, s + 1.3 + 0.9 * H01(b.C.X + s, 1, b.C.Y, cx.Hk)); if (S2 - 0.05 - e < 0.6) e = S2 - 0.05;
                double sg = Sag((s + e) / 2);
                Block(mb, roof, b.Sub(s + 0.005, e - 0.005, -0.24, 0.24), yr + t - 0.12 + sg, yr + t + 0.09 + 0.04 * H01(b.C.X + s, 2, b.C.Y, cx.Hk) + sg);
                s = e;
            }
        }

        /// A walled yard: beaten earth, a low broken wall of field stone with a gap, a lean-to along one side.
        static void Yard(Ctx cx, Frame y, double fl, Rng r, bool basin)
        {
            if (y.Hs < 1.2 || y.Hf < 1.2) return; var mb = cx.Mb;
            Top(cx, Mat.Ground, y, fl + 0.01);
            var ring = Geo.Ccw(y.Corners()); int e = r.Int(4); double L = (ring[(e + 1) % 4] - ring[e]).Len;
            var gaps = new List<(int, double, double)>(); if (L > 3.2) gaps.Add((e, L / 2 - 0.8, L / 2 + 0.8));
            var w0 = mb.Weights; mb.Weights = Rubbly(cx, w0, 0.6);
            RubbleWall(cx, ring, 0.45, cx.Base, fl + r.Range(1.1, 1.6), gaps, r);
            mb.Weights = w0;
            if (Math.Min(y.Hs, y.Hf) > 2.8 && r.Chance(0.7))
            {
                var ly = Long(y); double sg = r.Chance(0.5) ? 1 : -1, d0 = ly.Hf - 0.5, d1 = ly.Hf - 2.6;
                double lh = Math.Min(ly.Hs - 0.7, r.Range(2.2, 3.6)), lc = r.Range(-1, 1) * (ly.Hs - 0.7 - lh);
                Portico(cx, ly.Sub(lc - lh, lc + lh, Math.Min(sg * d0, sg * d1), Math.Max(sg * d0, sg * d1)), ly.F * -sg, fl, fl + r.Range(2.1, 2.4), r);
            }
            if (basin && Math.Min(y.Hs, y.Hf) > 3) Basin(mb, V3.Plan(y.C, fl), 1.0);
            else if (Math.Min(y.Hs, y.Hf) > 3.4 && r.Chance(0.35)) Outcrop(cx, y.P(r.Range(-0.3, 0.3) * y.Hs, r.Range(-0.3, 0.3) * y.Hf), r.Range(0.7, 1.3), r.Range(0.4, 0.8), fl);
        }

        static void Steading(Ctx cx, Frame rect, bool healing)
        {
            var r = cx.R(50); double fl = cx.Floor; var b = cx.Site.B;
            cx.Res.Doors.Add((V3.Plan(rect.P(0, rect.Hf), fl), V3.Plan(rect.F, 0), 2.2));
            var G = Long(rect); double D = 2 * G.Hf; string roofA = r.Chance(0.6) ? Thatch : Mat.Grass;
            int n = (int)Clamp(Math.Round(2 * G.Hs / r.Range(7, 10)), 2, 9); double s0 = -G.Hs; bool basin = healing; int yards = 0;
            for (int k = 0; k < n; k++)
            {
                double s1 = k == n - 1 ? G.Hs : -G.Hs + 2 * G.Hs * (k + 1 + r.Range(-0.2, 0.2)) / n; var bay = G.Sub(s0, s1, -G.Hf, G.Hf); s0 = s1;
                double wH = r.Range(2.0, 2.9) + (b.Height >= 5 && r.Chance(0.3) ? r.Range(0.9, 1.5) : 0);
                string rm = r.Chance(0.75) ? roofA : roofA == Thatch ? Mat.Grass : Thatch;
                if (D < 9) { Barn(cx, In(bay, 0.32), fl, wH, rm, rect.F, r); continue; }
                bool yardOnly = (k > 0 && k < n - 1 && r.Chance(0.22)) || (healing && yards == 0 && k == n / 2);
                double bd = Clamp(D * r.Range(0.3, 0.5), 4.5, 8.5), sg = r.Chance(0.5) ? 1 : -1;
                if (yardOnly) { Yard(cx, In(bay, 0.04), fl, r, basin); basin = false; yards++; continue; }
                Barn(cx, In(sg > 0 ? bay.Sub(-bay.Hs, bay.Hs, bay.Hf - bd, bay.Hf) : bay.Sub(-bay.Hs, bay.Hs, -bay.Hf, -bay.Hf + bd), 0.32), fl, wH, rm, G.F * -sg, r);
                double y0 = sg > 0 ? -bay.Hf : -bay.Hf + bd, y1 = sg > 0 ? bay.Hf - bd : bay.Hf;
                // a deep bay holds more: a second barn at the far end, and a third across the middle of a very deep one
                if (D >= 20)
                {
                    double bd2 = Clamp(D * r.Range(0.18, 0.3), 4.5, 8.5), wH2 = r.Range(1.9, 2.7);
                    if (sg > 0) { Barn(cx, In(bay.Sub(-bay.Hs, bay.Hs, y0, y0 + bd2), 0.32), fl, wH2, rm, G.F, r); y0 += bd2; }
                    else { Barn(cx, In(bay.Sub(-bay.Hs, bay.Hs, y1 - bd2, y1), 0.32), fl, wH2, rm, G.F * -1, r); y1 -= bd2; }
                }
                if (y1 - y0 >= 26 && r.Chance(0.7))
                {
                    double mid = (y0 + y1) / 2 + r.Range(-2, 2), bd3 = r.Range(5, 7.5);
                    Barn(cx, In(bay.Sub(-bay.Hs, bay.Hs, mid - bd3 / 2, mid + bd3 / 2), 0.32), fl, r.Range(2.0, 3.0), r.Chance(0.5) ? Thatch : Mat.Grass, G.F, r);
                    Yard(cx, In(bay.Sub(-bay.Hs, bay.Hs, mid + bd3 / 2, y1), 0.04), fl, r, false); y1 = mid - bd3 / 2;
                }
                Yard(cx, In(bay.Sub(-bay.Hs, bay.Hs, y0, y1), 0.04), fl, r, basin); basin = false; yards++;
            }
            cx.Res.Variant = "steading-" + (roofA == Thatch ? "thatch" : "turf");
        }

        // ---- the shrine ----

        static void Shrine(Ctx cx, Frame rect)
        {
            var mb = cx.Mb; var r = cx.R(60); double fl = cx.Floor;
            mb.Floor(Mat.Ground, cx.Ring, fl);
            var gate = GateEdge(cx.Site, cx.Ring, out double gu);
            var gaps = new List<(int, double, double)>(); double gw = r.Range(0.8, 1.1);
            if (gate >= 0) { gaps.Add((gate, gu - gw, gu + gw)); Threshold(cx, gate, gu, gw, 0.5, fl + 1.5, false); }
            var w0 = mb.Weights; mb.Weights = Rubbly(cx, w0, 0.6);
            RubbleWall(cx, cx.Ring, 0.5, cx.Base, fl + r.Range(1.0, 1.5), gaps, r);
            mb.Weights = w0;
            bool ruined = cx.Ruin > 0.6; cx.Res.Variant = ruined ? "shrine-ruined" : "shrine-turf";
            if (rect == null || Math.Min(rect.Hs, rect.Hf) < 2.6) return;
            var inn = In(rect, 0.9);
            double hw = Clamp(Math.Min(inn.Hs * 0.5, inn.Hf * 0.4), 1.3, 2.3), hl = Clamp(1.45 * hw, 1.8, Math.Max(1.8, Math.Min(3.3, inn.Hf * 0.6)));
            if (hw > inn.Hs - 0.1 || hl > inn.Hf - 0.1) return;
            double off = r.Range(-1, 1) * Math.Max(0, inn.Hs - hw - 1.2) * 0.6, pd = 1.1, y1 = fl + 0.12;
            var hall = inn.Sub(off - hw, off + hw, -inn.Hf, -inn.Hf + 2 * hl); var cel = hall.Sub(-hw, hw, -hl, hl - pd);
            double wallH = r.Range(1.9, 2.3), dw = Math.Min(0.9, 2 * hw - 1.4);
            // a worn floor of slabs under it all, hollowed at the threshold
            Segs(cx, Mat.Stone, hall.Sub(-hw, hw, -hl, hl - 0.25), cx.Base, y1, 0.8, 1.6, 0.012, 0.03);
            if (ruined) RuinWalls(cx, In(cel, 0.02), y1, wallH + 0.5, new List<Opening> { new Opening { U0 = hw - 0.02 - dw / 2, U1 = hw - 0.02 + dw / 2, V0 = 0, V1 = 1.75, Door = true } }, 2.4, r);
            else Barn(cx, In(cel, 0.24), y1, wallH, Mat.Grass, hall.F, r);
            // two old driftwood posts before the door, of unequal height, carrying nothing
            foreach (var sg in new[] { -1.0, 1.0 }) { var pc = hall.P(sg * hw * 0.62, hl - 0.6); double pw2 = r.Range(0.09, 0.13); Blk(cx, Mat.Timber, new Frame { C = pc, S = hall.S, F = hall.F, Hs = pw2, Hf = pw2 }, cx.Base, y1 + r.Range(1.1, 1.9) * (ruined && sg > 0 ? 0.5 : 1), true, 0.03); }
            double room = inn.Hf - (-inn.Hf + 2 * hl);
            // the offering ledge on the axis
            if (room > 1.8) { var led = inn.Sub(off - 0.6, off + 0.6, -inn.Hf + 2 * hl + 0.5, -inn.Hf + 2 * hl + 1.0); Blk(cx, Mat.Stone, led, cx.Base, fl + 0.42, true, 0.03); Blk(cx, Mat.Stone, led.Sub(-0.68, 0.68, -0.3, 0.3), fl + 0.42, fl + 0.52, false, 0.03); }
            // living rock on one side, a turf bank against the other
            double side = r.Chance(0.5) ? 1 : -1;
            foreach (var sg in new[] { side, -side })
            {
                double space = inn.Hs - sg * off - hw, R = Math.Min(sg == side ? 1.7 : 1.3, Math.Min((space - 0.3) / 2, inn.Hf * 0.5));
                if (R > 0.55) Outcrop(cx, inn.P(off + sg * (hw + 0.2 + R), -inn.Hf + R + 0.05), R, R * (sg == side ? 0.8 : 0.45), fl, sg == side ? Mat.Stone : Mat.Ground);
            }
            // the one quiet thing
            if (r.Chance(0.5) || room < 3) Anchor(cx, "lamp", hall.P(Math.Min(dw / 2 + 0.45, hw - 0.3), hl - pd - 0.2), y1 + 1.3, hall.F, 1);
            else Anchor(cx, "stone", inn.P(off - side * Math.Min(1.5, inn.Hs - Math.Abs(off) - 0.5) * 0.5, -inn.Hf + 2 * hl + room * 0.6), fl, inn.F, 1);
        }
    }
}
