// The grand buildings: palaces on the largest footprints, temples on sanctuaries and on tall compact
// blocks, and the great house (kind "compound"), which is the palace plan at a humbler scale.
// Original designs drawn from Minoan, Mycenaean and early Greek building in general: an ashlar podium
// laid in courses of unequal blocks, a monumental stair between two bastions, a columned gateway,
// wings of rooms round a paved court with galleries, a great hall (megaron) with a deep porch and a
// roof lantern rising over everything, orthostats, timber lacing with beam ends, a painted band under
// the coping; temples on a stepped platform with a frontal stair, a columned porch, a tall cella and
// a carved doorway, an altar in the forecourt.
//
// Hand-built, not ruled: every block is laid a little out of true (Blk), long members are made of
// pieces of unequal length (Segs, Ashlars), column girths vary, and when the building is finished
// the whole of it settles through one smooth field (Warp), so roof lines sag and no long edge is
// ruler-straight. The field is a function of position only, so the Far version settles the same way.
//
// Everything stays inside the largest rectangle that fits the footprint; statues are not modelled:
// CivicResult.Anchors lists where scans of them belong.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public static partial class Civic
    {
        public const string Ashlar = "ashlar", Marble = "marble", Red = "paintred", Ochre = "paintochre", Blue = "paintblue", Band = "band", Tile = "tile";
        /// Footprints at least this large, with room for a court 20 m across, are palaces.
        public const double PalaceArea = 2000;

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
            double dy = -k * (0.15 * Noise(p.X / 7.5, 0.5, p.Z / 7.5, cx.Hk + 1) + 0.035 * Noise(p.X / 1.9, 0.5, p.Z / 1.9, cx.Hk + 2));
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

        /// Coursed masonry facing a→b (outside to the right): courses of blocks of unequal length, each
        /// set back or forward a hair, dark joints behind.
        static void Ashlars(Ctx cx, V2 a, V2 b, double y0, double y1, string mat, double courseH = 0.58, double depth = 0.34)
        {
            var r = cx.Det(); double L = (b - a).Len; if (L < 0.3 || y1 - y0 < 0.05) return;
            var dir = (b - a).Norm; var o = OutOf(a, b);
            var wf = new Frame { C = a + dir * (L / 2) - o * (depth / 2), S = dir * -1, F = o, Hs = L / 2, Hf = depth / 2 };
            if (cx.Far) { Block(cx.Mb, mat, wf, y0, y1, true); return; }
            QuadOut(cx.Mb, Mat.Dark, V3.Plan(a - o * 0.06, y0), V3.Plan(b - o * 0.06, y0), V3.Plan(b - o * 0.06, y1 - 0.02), V3.Plan(a - o * 0.06, y1 - 0.02), V3.Plan(o, 0));
            int n = (int)Clamp(Math.Round((y1 - y0) / courseH), 1, 9); double yc = y0;
            for (int c = 0; c < n; c++)
            {
                // the lowest course takes up whatever is left below (it stands in the ground)
                double h = (y1 - y0) / n; double ya = c == 0 ? y0 : yc, yb = c == n - 1 ? y1 : ya + h * (c == 0 ? 1 : r.Range(0.9, 1.1)); if (yb > y1 - 0.2 * h || c == n - 1) yb = y1;
                double u = 0;
                while (u < L - 1e-6)
                {
                    double len = r.Range(0.8, 1.9) * Math.Max(0.7, h / 0.58); if (L - u - len < 0.5) len = L - u;
                    double set = r.Range(0, 0.018);
                    Blk(cx, mat, wf.Sub(L / 2 - (u + len) + 0.006, L / 2 - u - 0.006, -depth / 2, depth / 2 - set), ya + (c > 0 ? 0.006 : 0), yb, true, 0.014);
                    u += len;
                }
                yc = yb; if (yc >= y1 - 1e-6) break;
            }
        }
        static void AshlarRing(Ctx cx, Frame f, double y0, double y1, string mat, double courseH = 0.58)
        {
            var q = f.Corners(); for (int k = 0; k < 4; k++) Ashlars(cx, q[k], q[(k + 1) % 4], y0, y1, mat, courseH);
        }
        static void Top(Ctx cx, string mat, Frame f, double y)
        {
            var c = f.Corners(); GridOut(cx.Mb, mat, V3.Plan(c[0], y), V3.Plan(c[1], y), V3.Plan(c[2], y), V3.Plan(c[3], y), Up, cx.Far ? 1e9 : 2.0);
        }

        /// A painted column that narrows downwards: stone base, shaft, a collar, a cushion capital and
        /// a square abacus. Each one a little different in girth.
        static void Col(Ctx cx, V2 at, double y0, double y1, double rad, string paint, Frame fr, bool capital = false)
        {
            var mb = cx.Mb; var o = V3.Plan(at, y0); double h = y1 - y0; if (h < 0.5) return;
            var s = V3.Plan(fr.S, 0); var f = V3.Plan(fr.F, 0);
            double r = rad * (0.955 + 0.09 * H01(at.X, 0, at.Y, 7));
            bool whole = true;
            if (cx.Broken && H01(at.X, 5, at.Y, cx.Hk) < cx.Ruin * 0.9 - 0.2)
            {
                // broken off: a stump, its capital lying at its foot
                whole = false; y1 = y0 + h * (0.1 + 0.55 * H01(at.X, 6, at.Y, cx.Hk)); h = y1 - y0;
                if (capital) Anchor(cx, "capital", at, y0, fr.F, r / 0.3);
            }
            else if (capital) Anchor(cx, "capital", at, y1, fr.F, r / 0.3);
            if (cx.Rect != null && !cx.Far && H01(at.X, 9, at.Y, cx.Hk) < 0.18 + 0.5 * cx.Ruin)
            {
                V2 ia = at + fr.S * (r * 0.8) + fr.F * (r * 1.02), ib = at - fr.S * (r * 0.8) + fr.F * (r * 1.02);
                if (V2.Dot(OutOf(ia, ib), fr.F) < 0) { var t0 = ia; ia = ib; ib = t0; }
                Ivy(cx, ia, ib, y0, y0 + h * (0.3 + 0.6 * H01(at.X, 10, at.Y, cx.Hk)), 0.02, 4);
            }
            if (paint == Marble) { Doric(cx, at, y0, y1, rad, r, fr, whole); return; }
            if (!whole) { mb.Lathe(paint, o, new List<V2> { new V2(0.84 * r, 0), new V2(0.9 * r, h * 0.6), new V2(0.86 * r, h), new V2(0.02, h + 0.03) }, 12); return; }
            // paint wears through near the foot and under the capital
            var wsave = mb.Weights; double cy0 = y0, chh = h;
            mb.Weights = p => { var w = wsave(p); double t = (p.Y - cy0) / chh; return new V3(w.X, w.Y, Clamp01(w.Z + Clamp01(1 - t / 0.35) * 0.9 + (t > 0.88 ? 0.4 : 0))); };
            try {
            if (cx.Far)
            {
                mb.Box(paint, o + Up * ((h - 0.5 * rad) / 2), s, Up, f, r * 0.85, (h - 0.5 * rad) / 2, r * 0.85, false);
                mb.Box(Mat.Stone, o + Up * (h - 0.25 * rad), s, Up, f, rad * 1.5, 0.25 * rad, rad * 1.5); return;
            }
            int seg = r > 0.42 ? 20 : r > 0.26 ? 16 : 12; double ph = H01(at.X, 1, at.Y, 8) * 6.28;
            mb.Lathe(Marble, o, new List<V2> { new V2(1.3 * r, 0), new V2(1.3 * r, 0.26 * r), new V2(1.16 * r, 0.42 * r), new V2(0.8 * r, 0.42 * r) }, seg, ph);
            double st = h - 1.15 * r;
            mb.Lathe(paint, o, new List<V2> { new V2(0.84 * r, 0.42 * r), new V2(0.86 * r, 0.42 * r + (st - 0.42 * r) * 0.15), new V2(0.88 * r, 0.42 * r + (st - 0.42 * r) * 0.32), new V2(0.92 * r, 0.42 * r + (st - 0.42 * r) * 0.6), new V2(0.98 * r, 0.42 * r + (st - 0.42 * r) * 0.9), new V2(r, st) }, seg, ph);
            mb.Lathe(paint == Red ? Ochre : Red, o, new List<V2> { new V2(1.0 * r, st), new V2(1.08 * r, st + 0.03 * r), new V2(1.08 * r, st + 0.13 * r), new V2(1.0 * r, st + 0.16 * r) }, seg, ph);
            mb.Lathe(Blue, o, new List<V2> { new V2(1.0 * r, st + 0.16 * r), new V2(1.3 * r, st + 0.3 * r), new V2(1.5 * r, st + 0.47 * r), new V2(1.52 * r, st + 0.58 * r), new V2(1.4 * r, st + 0.66 * r), new V2(1.1 * r, st + 0.67 * r) }, seg, ph);
            var ab = new Frame { C = at, S = fr.S, F = fr.F, Hs = 1.56 * rad, Hf = 1.56 * rad };
            Blk(cx, Mat.Stone, ab, y0 + st + 0.66 * r, y1, false, 0.02);
            } finally { mb.Weights = wsave; }
        }

        /// A fluted stone column of drums, swelling a little and narrowing upwards, under a spreading
        /// cushion and a square abacus; no base.
        static void Doric(Ctx cx, V2 at, double y0, double y1, double rad, double r, Frame fr, bool whole)
        {
            var mb = cx.Mb; var o = V3.Plan(at, y0); double h = y1 - y0; var s = V3.Plan(fr.S, 0); var f = V3.Plan(fr.F, 0);
            if (cx.Far)
            {
                if (!whole) { mb.Box(Marble, o + Up * (h / 2), s, Up, f, r * 0.9, h / 2, r * 0.9, false); return; }
                mb.Box(Marble, o + Up * ((h - 0.5 * rad) / 2), s, Up, f, r * 0.9, (h - 0.5 * rad) / 2, r * 0.9, false);
                mb.Box(Marble, o + Up * (h - 0.25 * rad), s, Up, f, rad * 1.45, 0.25 * rad, rad * 1.45); return;
            }
            int nfl = r > 0.4 ? 16 : 12, n = 2 * nfl; double ph = H01(at.X, 1, at.Y, 8), hs = whole ? h - 0.95 * r : h, full = whole ? hs : hs / 0.4;
            // old columns lean a little, each its own way
            double lean = (0.004 + 0.02 * cx.Ruin) * (cx.Rect == null ? 0 : 1), lx = (H01(at.X, 14, at.Y, cx.Hk) - 0.5) * 2 * lean, lz = (H01(at.X, 15, at.Y, cx.Hk) - 0.5) * 2 * lean;
            // drums of unequal height, each a hair off the last
            var ys = new List<double> { 0 }; var rr = cx.Det(); while (ys[ys.Count - 1] < hs - 1e-6) { double d = rr.Range(0.9, 1.6) * Math.Max(1, r / 0.4); double y = ys[ys.Count - 1] + d; if (hs - y < 0.6) y = hs; ys.Add(y); }
            for (int j = 0; j + 1 < ys.Count; j++)
            {
                double ox = (H01(at.X, j, at.Y, 11) - 0.5) * 0.02 * r, oz = (H01(at.X, j, at.Y, 12) - 0.5) * 0.02 * r, tw = ph + (H01(at.X, j, at.Y, 13) - 0.5) * 0.03;
                V3 P(int i, double y) { double t = y / full, R = r * (1.12 - 0.24 * t + 0.06 * t * (1 - t)) * (i % 2 == 0 ? 1 : 0.925), a = tw + i * Math.PI / nfl; return o + new V3(Math.Cos(a) * R + ox + lx * y, y, Math.Sin(a) * R + oz + lz * y); }
                double ya = ys[j] + (j > 0 ? 0.004 : 0), yb = ys[j + 1];
                for (int i = 0; i < n; i++)
                {
                    V3 a = P(i, ya), b = P(i + 1, ya), c = P(i + 1, yb), d = P(i, yb); var mid = (a + c) * 0.5 - o;
                    QuadOut(mb, Marble, a, b, c, d, new V3(mid.X, 0, mid.Z));
                }
            }
            var ot = o + new V3(lx * hs, 0, lz * hs);
            if (!whole) { mb.Lathe(Marble, ot, new List<V2> { new V2(1.0 * r, hs - 0.02), new V2(0.6 * r, hs + 0.05 * r), new V2(0.02, hs + 0.02 * r) }, 12, ph); return; }
            mb.Lathe(Marble, ot, new List<V2> { new V2(0.9 * r, hs), new V2(0.95 * r, hs + 0.05 * r), new V2(0.95 * r, hs + 0.1 * r), new V2(1.3 * r, hs + 0.4 * r), new V2(1.4 * r, hs + 0.5 * r), new V2(1.36 * r, hs + 0.56 * r) }, 16, ph);
            Blk(cx, Marble, new Frame { C = at + new V2(lx * hs, lz * hs), S = fr.S, F = fr.F, Hs = 1.45 * rad, Hf = 1.45 * rad }, y0 + hs + 0.55 * r, y1, false, 0.02);
        }

        /// Steps descending towards +F: worn hollow in the middle of each tread.
        static void Stair(Ctx cx, Frame st, double y0, double y1, string mat)
        {
            var r = cx.Det(); int n = Math.Max(1, (int)Math.Ceiling((y1 - y0) / 0.172)); if (cx.Far) n = Math.Max(1, (n + 2) / 3);
            double t = 2 * st.Hf / n, rise = (y1 - y0) / n, hs = st.Hs;
            for (int i = 0; i < n; i++)
            {
                double f1 = st.Hf - i * t, f0 = f1 - t, top = y0 + (i + 1) * rise;
                if (cx.Far) { Block(cx.Mb, mat, st.Sub(-hs, hs, f0, f1), cx.Base, top, true); continue; }
                // three or more slabs across, the middle ones trodden down
                int m = Math.Max(3, (int)Math.Round(2 * hs / r.Range(1.1, 1.7))); double u = -hs;
                for (int k = 0; k < m; k++)
                {
                    double u1 = k == m - 1 ? hs : -hs + 2 * hs * (k + 1 + r.Range(-0.25, 0.25)) / m, mid = Math.Abs((u + u1) / 2) / hs;
                    double wear = (1 - mid) * r.Range(0.008, 0.03) + r.Range(0, 0.006);
                    Blk(cx, mat, st.Sub(u + 0.004, u1 - 0.004, f0 - 0.02, f1 - r.Range(0, 0.012)), cx.Base, top - wear, true, 0.012);
                    u = u1;
                }
            }
        }

        /// Horns of consecration: a base and two upturned prongs, along `al`.
        static void Horns(Ctx cx, V2 at, V2 al, double y, double w, string mat)
        {
            var mb = cx.Mb; var s = V3.Plan(al, 0); var f = V3.Plan(al.Perp, 0); var o = V3.Plan(at, y);
            mb.Box(mat, o + Up * (0.09 * w), s, Up, f, 0.5 * w, 0.09 * w, 0.13 * w);
            foreach (var sg in new[] { -1.0, 1.0 })
            {
                mb.Box(mat, o + s * (sg * 0.37 * w) + Up * (0.18 * w + 0.17 * w), s, Up, f, 0.12 * w, 0.17 * w, 0.11 * w);
                mb.Box(mat, o + s * (sg * 0.42 * w) + Up * (0.52 * w + 0.11 * w), s, Up, f, 0.07 * w, 0.11 * w, 0.08 * w);
            }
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

        /// Doors and windows bay by bay along a wall of length L.
        static List<Opening> Bays(double L, int floors, double H, Rng r, bool doors, bool wins, double sc)
        {
            var ops = new List<Opening>(); int n = Math.Max(1, (int)Math.Round(L / r.Range(3.4, 4.4)));
            for (int k = 0; k < n; k++)
            {
                double u = L * (k + 0.5) / n + r.Range(-0.3, 0.3), dw = r.Range(1.05, 1.25) * sc, dh = Math.Min(r.Range(2.15, 2.4) * sc, H - 0.9);
                double ww = r.Range(0.5, 0.64) * sc, wv = r.Range(1.1, 1.35), wh = Math.Min(r.Range(1.2, 1.5) * sc, H - wv - 0.85); bool skip = r.Chance(0.14);
                bool dr = doors && (k % 2 == 0 || n < 3);
                if (dr) ops.Add(new Opening { U0 = u - dw / 2, U1 = u + dw / 2, V0 = 0, V1 = dh, Door = true });
                if (wins && !skip && wh > 0.5) for (int f = dr || !doors ? 1 : 0; f < floors; f++) ops.Add(new Opening { U0 = u - ww / 2, U1 = u + ww / 2, V0 = f * H + wv, V1 = f * H + wv + wh });
            }
            return ops;
        }

        /// What makes a plastered wall a palace wall: stone orthostats along its foot, shallow piers,
        /// timber lacing with beam ends at each storey, a painted band under a coping of long stones.
        static void Dress(Ctx cx, V2 a, V2 b, double y0, double eave, double top, int floors, double H, List<Opening> ops, bool dado, bool band, bool rich)
        {
            var r = cx.Det(); if (cx.Far) return; double L = (b - a).Len; if (L < 1.6) return;
            var dir = (b - a).Norm; var o = OutOf(a, b); var mb = cx.Mb;
            var wf = new Frame { C = a + dir * (L / 2), S = dir * -1, F = o, Hs = L / 2, Hf = 0 };
            bool Hit(double u0, double u1, double v0, double v1) { if (ops != null) foreach (var op in ops) if (op.U0 - 0.14 < u1 && op.U1 + 0.14 > u0 && y0 + op.V0 - 0.12 < v1 && y0 + op.V1 + 0.32 > v0) return true; return false; }
            void Bx(string mat, double u0, double u1, double v0, double v1, double p, double j = 0.008) { if (u1 - u0 > 0.02) Blk(cx, mat, wf.Sub(L / 2 - u1, L / 2 - u0, -0.03, p), v0, v1, false, j); }
            // a worn stone sill under every window, a stone threshold proud of every door
            if (ops != null) foreach (var op in ops)
                {
                    if (op.U0 < 0.5 || op.U1 > L - 0.5) continue;
                    if (!op.Door) Bx(Marble, op.U0 - 0.12, op.U1 + 0.12, y0 + op.V0 - 0.13, y0 + op.V0 - 0.005, 0.075, 0.012);
                    else Bx(Mat.Stone, op.U0 - 0.1, op.U1 + 0.1, y0 - 0.04, y0 + 0.05, 0.16, 0.015);
                }
            double dh = Clamp(0.3 * H, 0.85, 1.3), u = 0.03;
            if (dado)
                while (u < L - 0.3)
                {
                    double len = r.Range(0.85, 1.7); if (L - 0.03 - u - len < 0.6) len = L - 0.03 - u;
                    double hh = dh + r.Range(-0.035, 0.035), pr = 0.06 + r.Range(0, 0.02);
                    if (!Hit(u, u + len, y0, y0 + dh)) { Bx(Marble, u + 0.007, u + len - 0.007, y0, y0 + hh, pr, 0.012); Bx(Mat.Stone, u + 0.003, u + len - 0.003, y0 + hh, y0 + hh + 0.09, pr + 0.03); }
                    u += len;
                }
            else dh = 0;
            if (rich)
            {
                int np = (int)Math.Round(L / r.Range(3.6, 4.8));
                for (int k = 1; k < np; k++) { double pu = L * k / np + r.Range(-0.2, 0.2), pw = r.Range(0.24, 0.32); if (!Hit(pu - pw, pu + pw, y0 + dh, eave - 0.4)) Bx(Mat.Wall, pu - pw, pu + pw, y0 + dh + 0.09, eave - 0.36, 0.075, 0.018); }
            }
            for (int k = 1; k <= floors; k++)
            {
                double yk = k == floors ? eave : y0 + k * H; u = 0.05;
                while (u < L - 0.3)
                {
                    double len = r.Range(2.4, 4.6); if (L - 0.05 - u - len < 1.2) len = L - 0.05 - u;
                    if (!Hit(u, u + len, yk - 0.34, yk - 0.1)) Bx(Mat.Timber, u + 0.01, u + len - 0.01, yk - 0.32 + r.Range(-0.01, 0.01), yk - 0.1, 0.045);
                    u += len;
                }
                double sp = r.Range(0.56, 0.68);
                for (double e = 0.35 + r.Range(0, 0.2); e < L - 0.3; e += sp * r.Range(0.93, 1.07)) { double jt = r.Range(-0.012, 0.012), hw = r.Range(0.08, 0.1); if (!Hit(e - 0.1, e + 0.1, yk - 0.34, yk - 0.1)) Bx(Mat.Timber, e - hw, e + hw, yk - 0.3 + jt, yk - 0.12 + jt, 0.12 + r.Range(0, 0.03)); }
            }
            double b0 = eave + 0.06, b1 = top - 0.16;
            if (band && b1 - b0 > 0.22)
            {
                u = 0.04;
                while (u < L - 0.2) { double len = r.Range(2.0, 3.6); if (L - 0.04 - u - len < 1.0) len = L - 0.04 - u; Bx(Band, u + 0.004, u + len - 0.004, b0 + 0.05, b1 - 0.05, 0.03); Bx(Red, u, u + len, b0, b0 + 0.055, 0.045, 0.005); Bx(Red, u, u + len, b1 - 0.055, b1, 0.045, 0.005); u += len; }
                double hl = (b1 - b0 - 0.16) * 0.36, k2 = 0.7071; var al = V3.Plan(dir, 0); var ou = V3.Plan(o, 0);
                if (hl > 0.03) for (double e = 0.45; e < L - 0.4; e += Math.Max(0.5, hl * 4.2))
                    {
                        var c = V3.Plan(a + dir * e + o * 0.02, (b0 + b1) / 2 + r.Range(-0.008, 0.008));
                        mb.Box(Blue, c, (al + Up) * k2, (Up - al) * k2, ou, hl, hl, 0.035);
                    }
            }
            if (r.Chance(0.3 + 0.6 * cx.Ruin)) Ivy(cx, a, b, y0, top, 0.1, 0.5 + 2.5 * cx.Ruin);
            u = 0.01;
            while (u < L - 0.1) { double len = r.Range(0.7, 1.5); if (L - 0.01 - u - len < 0.5) len = L - 0.01 - u; Bx(Marble, u + 0.005, u + len - 0.005, top - 0.13, top - r.Range(0, 0.014), 0.11, 0.014); u += len; }
        }

        /// A wing: a Shell with bays, dressed on the sides asked for. Bit k of a mask is side k
        /// (0 back, 1 +S, 2 front, 3 -S). Returns the roof height.
        static double Wing(Ctx cx, Frame w, double y0, int floors, double H, Rng r, int doorSides, int winSides, int dressSides, bool rich, double sc)
        {
            double eave = y0 + floors * H + r.Range(-0.12, 0.28), par = r.Range(0.5, 0.85) * (rich ? 1 : 0.75);
            var q = w.Corners(); var ops = new List<Opening>[4];
            for (int k = 0; k < 4; k++) ops[k] = Bays((q[(k + 1) % 4] - q[k]).Len, floors, H, r, (doorSides >> k & 1) == 1, (winSides >> k & 1) == 1, sc);
            if (w.Hs < 0.8 || w.Hf < 0.8) return eave;
            Shell(cx, w, y0, y0, eave, par, ops, r);
            for (int k = 0; k < 4; k++) if ((dressSides >> k & 1) == 1) Dress(cx, q[k], q[(k + 1) % 4], y0, eave, eave + par, floors, H, ops[k], true, true, rich);
            return eave;
        }

        /// A light well: a parapet round a dark shaft in a roof.
        static void Well(Ctx cx, Frame w, double roof)
        {
            if (w.Hs < 0.7 || w.Hf < 0.7) return;
            var c = w.Corners();
            QuadOut(cx.Mb, Mat.Dark, V3.Plan(c[0], roof + 0.03), V3.Plan(c[1], roof + 0.03), V3.Plan(c[2], roof + 0.03), V3.Plan(c[3], roof + 0.03), Up);
            double t = 0.3, h = 0.55;
            Segs(cx, Mat.Wall, w.Sub(-w.Hs - t, w.Hs + t, -w.Hf - t, -w.Hf), roof, roof + h, 1.2, 2.4); Segs(cx, Mat.Wall, w.Sub(-w.Hs - t, w.Hs + t, w.Hf, w.Hf + t), roof, roof + h, 1.2, 2.4);
            Segs(cx, Mat.Wall, w.Sub(-w.Hs - t, -w.Hs, -w.Hf, w.Hf), roof, roof + h, 1.2, 2.4); Segs(cx, Mat.Wall, w.Sub(w.Hs, w.Hs + t, -w.Hf, w.Hf), roof, roof + h, 1.2, 2.4);
        }

        /// A gallery in a strip, open towards `open`: one or two storeys of columns, beams, floor and roof.
        static void Gallery(Ctx cx, Frame strip, V2 open, double y0, double H, int levels, double rad, string paint, string paint2)
        {
            bool alongF = Math.Abs(V2.Dot(open, strip.S)) > 0.5; double sign = alongF ? Math.Sign(V2.Dot(open, strip.S)) : Math.Sign(V2.Dot(open, strip.F));
            double len = alongF ? strip.Hf : strip.Hs, dep = alongF ? strip.Hs : strip.Hf; if (len < 1.5 || dep < 0.8) return;
            for (int l = 0; l < levels; l++)
            {
                double y = y0 + l * H, rl = rad * (l == 0 ? 1 : 0.8), e = sign * (dep - 1.75 * rl - 0.04), sp = Clamp(8 * rl + 0.9, 2.2, 4.2);
                int n = Math.Max(2, (int)Math.Round((2 * len - 4 * rl) / sp) + 1);
                Frame Line(double h0, double h1) { double a = Math.Min(e - h0, e + h1), b = Math.Max(e - h0, e + h1); return alongF ? strip.Sub(a, b, -len + 0.03, len - 0.03) : strip.Sub(-len + 0.03, len - 0.03, a, b); }
                if (l > 0) Segs(cx, Marble, Line(0.13, 0.13), y, y + 0.82, 1.2, 2.2, 0.01, 0.015);
                for (int k = 0; k < n; k++) { double t = -len + 2 * rl + (2 * len - 4 * rl) * k / (n - 1); Col(cx, alongF ? strip.P(e, t) : strip.P(t, e), y, y + H - 0.62, rl, l == 0 ? paint : paint2, strip); }
                Segs(cx, Mat.Timber, Line(1.2 * rl, 1.2 * rl), y + H - 0.62, y + H - 0.3, 2.6, 4.4);
                Segs(cx, l == levels - 1 ? Mat.Roof : Mat.Stone, In(strip, 0.02), y + H - 0.3, y + H, 2.2, 3.8, 0.006, 0.02, false);
            }
        }

        /// A carved doorway on a wall face: three orders of stone jambs stepping back to the leaves, a
        /// stepped panel over the lintel, two timber leaves with rails and bronze studs.
        static void Portal(Ctx cx, V2 c, V2 o, double y, double w, double h, double reveal = 0.42)
        {
            if (cx.Far) return; var r = cx.Det();
            var p = new Frame { C = c, S = new V2(o.Y, -o.X), F = o, Hs = 1, Hf = 1 }; double jw = Clamp(0.11 * w, 0.14, 0.34);
            for (int k = 0; k < 3; k++)
            {
                double off = w / 2 + k * jw, pr = 0.05 + 0.065 * k, yt = y + h + k * jw; string m = k == 1 ? Red : Marble;
                foreach (var sg in new[] { -1.0, 1.0 })
                {
                    double s0 = sg > 0 ? off : -off - jw, yy = y;
                    while (yy < yt - 0.01) { double bh = Math.Min(yt - yy, r.Range(0.7, 1.5)); if (yt - yy - bh < 0.4) bh = yt - yy; Blk(cx, m, p.Sub(s0, s0 + jw, -0.03, pr), yy + 0.004, yy + bh, false, 0.01); yy += bh; }
                }
                Blk(cx, m, p.Sub(-off - jw, off + jw, -0.03, pr), yt, yt + jw, false, 0.01);
            }
            double py = y + h + 3 * jw;
            for (int k = 0; k < 3; k++) { double hw = (w / 2 + 2.4 * jw) * (1 - 0.3 * k); Blk(cx, k == 1 ? Blue : Band, p.Sub(-hw, hw, -0.03, 0.07 - 0.015 * k), py + k * jw * 1.3, py + (k + 1) * jw * 1.3, false, 0.012); }
            // a dark doorway; leaves still hang only where the place is kept
            QuadOut(cx.Mb, Mat.Dark, V3.Plan(p.P(-w / 2, -reveal + 0.012), y), V3.Plan(p.P(w / 2, -reveal + 0.012), y), V3.Plan(p.P(w / 2, -reveal + 0.012), y + h), V3.Plan(p.P(-w / 2, -reveal + 0.012), y + h), V3.Plan(o, 0));
            if (cx.Ruin > 0.2) return;
            double f0 = -reveal + 0.02, st = Clamp(0.09 * w, 0.1, 0.2);
            foreach (var sg in new[] { -1.0, 1.0 })
            {
                double a = sg > 0 ? 0.012 : -w / 2 + 0.02, b = sg > 0 ? w / 2 - 0.02 : -0.012;
                Blk(cx, Mat.Timber, p.Sub(a, a + st, f0, f0 + 0.07), y + 0.02, y + h - 0.02, false, 0.006); Blk(cx, Mat.Timber, p.Sub(b - st, b, f0, f0 + 0.07), y + 0.02, y + h - 0.02, false, 0.006);
                int nr = Math.Max(3, (int)Math.Round(h / 1.1));
                for (int k = 0; k <= nr; k++)
                {
                    double yr = y + 0.03 + (h - 0.06 - st) * k / nr;
                    Blk(cx, Mat.Timber, p.Sub(a + st, b - st, f0, f0 + 0.06), yr, yr + st, false, 0.006);
                    if (k < nr) for (int q = 0; q < 3; q++) { double us = a + st + (b - a - 2 * st) * (q + 0.5) / 3, ys = yr + st + ((h - 0.06 - st) / nr - st) * 0.5; Blk(cx, Ochre, p.Sub(us - 0.04, us + 0.04, f0, f0 + 0.05), ys - 0.04, ys + 0.04, false, 0.004); }
                }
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
                    y += r.Range(0.07, 0.17); u += drift + r.Range(-0.1, 0.1); if (u < 0.1 || u > L - 0.1) break;
                    int nl = r.Chance(0.5) ? 2 : 1;
                    for (int q = 0; q < nl; q++)
                    {
                        double hz = r.Range(0.05, 0.095);
                        var c = V3.Plan(a + dir * (u + r.Range(-0.12, 0.12)) + o * (off + r.Range(0.02, 0.05)), Math.Min(y + r.Range(-0.06, 0.06), y1 - 0.15));
                        var n = (o3 + al * r.Range(-0.45, 0.45) + Up * r.Range(-0.2, 0.45)).Norm; var t = V3.Cross(Up, n).Norm * hz; var bt = V3.Cross(n, t.Norm) * (hz * 1.25);
                        V3 p0 = c - t - bt, p1 = c + t - bt, p2 = c + t + bt, p3 = c - t + bt;
                        QuadOut(mb, Mat.Leaf, p0, p1, p2, p3, n); QuadOut(mb, Mat.Leaf, p0, p1, p2, p3, n * -1); cx.Leaves++;
                    }
                }
            }
        }

        /// A fallen column drum lying on its side.
        static void Drum(Ctx cx, V2 c, V2 axis, double y, double rad, double len)
        {
            var mb = cx.Mb; int n = cx.Far ? 6 : 14; var d = V3.Plan(axis, 0); var sd = V3.Plan(axis.Perp, 0); var o = V3.Plan(c, y + rad * 0.82);
            V3 P(int i, double e) { double a = 2 * Math.PI * i / n; return o + d * (e * len / 2) + (sd * Math.Cos(a) + Up * Math.Sin(a)) * rad; }
            for (int i = 0; i < n; i++)
            {
                var mid = (P(i, 0) + P(i + 1, 0)) * 0.5 - o;
                QuadOut(mb, Marble, P(i, -1), P(i + 1, -1), P(i + 1, 1), P(i, 1), mid);
                foreach (var e in new[] { -1.0, 1.0 }) { V3 q0 = o + d * (e * len / 2), q1 = P(i, e), q2 = P(i + 1, e); if (V3.Dot(V3.Cross(q1 - q0, q2 - q0), d * e) >= 0) mb.Tri(Marble, q0, q1, q2); else mb.Tri(Marble, q0, q2, q1); }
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

        /// A low pedestal of two blocks with a statue's place on top.
        static void Plinth(Ctx cx, Frame at, double y0, double h, V2 facing, double scale, bool statue = true)
        {
            Blk(cx, Marble, at, y0, y0 + h * 0.86, true, 0.015); Blk(cx, Marble, at.Sub(-at.Hs * 1.0, at.Hs * 1.0, -at.Hf, at.Hf), y0 + h * 0.86, y0 + h, true, 0.012);
            if (statue) Anchor(cx, "statue", at.C, y0 + h, facing, scale);
        }

        // ---- the palace (and the great house) ----

        static void Palace(Ctx cx, Frame rect, bool lesser, bool healing)
        {
            var mb = cx.Mb; var r = cx.R(20); var b = cx.Site.B; double fl = cx.Floor;
            double m = lesser ? 0.24 : 0.34; var fr = In(rect, m); var pr = In(rect, 0.05);
            double hs = fr.Hs, hf = fr.Hf, W = 2 * hs, D = 2 * hf, sh = Math.Min(W, D);
            double H = lesser ? Clamp(2.9 + 0.012 * sh, 3.0, 3.4) : Clamp(3.0 + 0.03 * sh, 3.5, 4.8);
            double P = lesser ? Clamp(0.03 * sh, 0.36, 0.9) : Clamp(0.8 + 0.032 * sh, 1.4, 2.8), Y1 = fl + P;
            double d = Clamp(0.2 * sh, lesser ? 3.2 : 5, lesser ? 6 : 10.5), sc = lesser ? 1 : Clamp(H / 3.4, 1, 1.35);
            double cr = lesser ? Clamp(0.1 + 0.004 * sh, 0.15, 0.24) : Clamp(0.19 + 0.0065 * sh, 0.3, 0.58);
            string paint = r.Chance(0.6) ? Red : Ochre, paint2 = paint == Red ? Ochre : Red;
            // the later manner: fluted stone columns round the court (the hall keeps its painted ones)
            bool later = r.Chance(lesser ? 0.5 : 0.4); string cpaint = later ? Marble : paint, cpaint2 = later ? Marble : paint2;
            bool deep = D >= 1.3 * W && D >= (lesser ? 30 : 46), wide = W >= 1.3 * D, towered = r.Chance(0.5) && !deep && !wide;
            bool tall = lesser ? b.Height >= 5.0 : true;
            cx.Res.Variant = (lesser ? "house-" : "palace-") + (deep ? "axial" : wide ? "loggia" : towered ? "towered" : "court") + (later ? "-stone" : "-painted");

            // the stair between the bastions
            double cw = lesser ? 0.5 : Clamp(0.06 * W * 0.22 + 0.6, 0.9, 1.5), sw = Clamp(0.22 * W, lesser ? 2.2 : 5, 16), g = sw / 2 + cw;
            if (g > hs - 2.4) { g = hs - 2.4; sw = 2 * (g - cw); }
            int nst = Math.Max(1, (int)Math.Ceiling(P / 0.172)); double tread = lesser ? 0.36 : Clamp(0.34 + 0.002 * sh, 0.36, 0.44), run = nst * tread;
            double fS1 = pr.Hf - 0.02, fS0 = fS1 - run;
            // podium: coursed ashlar round three blocks, paved on top
            foreach (var blk in new[] { pr.Sub(-pr.Hs, pr.Hs, -pr.Hf, fS0), pr.Sub(-pr.Hs, -g, fS0, pr.Hf), pr.Sub(g, pr.Hs, fS0, pr.Hf) })
            {
                AshlarRing(cx, blk, cx.Base, Y1, lesser ? Mat.Stone : Ashlar, lesser ? 0.42 : 0.6);
                Top(cx, Mat.Stone, In(blk, 0.05), Y1 - 0.01);
            }
            Stair(cx, pr.Sub(-sw / 2, sw / 2, fS0, fS1), fl - 0.02, Y1, lesser ? Mat.Stone : Marble);
            // cheek walls stepping down beside it, a pedestal at the foot of each
            foreach (var sg in new[] { -1.0, 1.0 })
            {
                double a = sg > 0 ? sw / 2 : -g, c2 = sg > 0 ? g : -sw / 2, mid = (fS0 + fS1) / 2;
                AshlarRing(cx, pr.Sub(a, c2, fS0 - 0.02, mid), cx.Base, Y1 + 0.45 * sc, Marble, 0.5);
                Top(cx, Marble, pr.Sub(a + 0.05, c2 - 0.05, fS0, mid - 0.05), Y1 + 0.45 * sc - 0.01);
                double ph = Math.Max(0.5, P * 0.5 + 0.35 * sc);
                AshlarRing(cx, pr.Sub(a, c2, mid, fS1), cx.Base, fl + ph, Marble, 0.5);
                Top(cx, Marble, pr.Sub(a + 0.05, c2 - 0.05, mid + 0.05, fS1 - 0.05), fl + ph - 0.01);
                if (!lesser) { double q = Math.Min(cw * 0.36, 0.5); Plinth(cx, pr.Sub((a + c2) / 2 - q, (a + c2) / 2 + q, fS1 - 0.25 - 2 * q, fS1 - 0.25), fl + ph - 0.02, 0.5 * sc, fr.F, 1.25 * sc); }
            }
            cx.Res.Doors.Add((V3.Plan(rect.P(0, rect.Hf), fl), V3.Plan(fr.F, 0), sw));

            // the court and what stands round it
            double cwd = W - 2 * d, cd = D - 2 * d;                                   // court width and depth
            var court = fr.Sub(-hs + d, hs - d, -hf + d, hf - d);
            bool meg = cwd >= (lesser ? 7.5 : 12) && cd >= (lesser ? 8 : 14);
            double mw = meg ? Math.Min(Clamp(0.3 * W, lesser ? 4.6 : 9, 17), cwd - (lesser ? 2.6 : 5)) : 0, ml = meg ? Math.Min(Clamp(1.7 * mw, lesser ? 7 : 13, 30), d + 0.55 * cd) : 0;
            int fBack = lesser ? (tall ? 2 : 1) : 2, fSide = lesser ? (tall && r.Chance(0.6) ? 2 : 1) : 2, fFront = lesser ? (tall && r.Chance(0.5) ? 2 : 1) : 1;
            bool rich = !lesser;
            // back wing, either side of the great hall
            double eBack, eBackR; bool lowR = r.Chance(0.45), lowSideL = r.Chance(0.4);
            if (meg)
            {
                eBack = Wing(cx, fr.Sub(-hs, -mw / 2, -hf, -hf + d), Y1, fBack, H, r, 1 << 2, 0b0101, 0b1101, rich, sc);
                eBackR = Wing(cx, fr.Sub(mw / 2, hs, -hf, -hf + d), Y1, lowR ? Math.Max(1, fBack - 1) : fBack, H, r, 1 << 2, 0b0101, 0b0111, rich, sc);
            }
            else eBack = eBackR = Wing(cx, fr.Sub(-hs, hs, -hf, -hf + d), Y1, fBack, H, r, 1 << 2, 0b0101, 0b1111, rich, sc);
            // side wings; a set-back upper terrace on the palace's back corners
            double eL = Wing(cx, fr.Sub(-hs, -hs + d, -hf + d, hf - d), Y1, lowSideL ? 1 : fSide, H, r, 1 << 1, 0b1010, 0b1010, rich, sc);
            double eR = Y1; bool gone = cx.Ruin > 0.45;
            if (gone) RuinWalls(cx, fr.Sub(hs - d, hs, -hf + d, hf - d), Y1, fSide * H, null, 0, r);
            else eR = Wing(cx, fr.Sub(hs - d, hs, -hf + d, hf - d), Y1, fSide, H, r, 1 << 3, 0b1010, 0b1010, rich, sc);
            if (!lesser)
            {
                double tw = Math.Min(d * 1.5, (W - mw) / 2 - 1.2);
                if (tw > 4)
                {
                    Wing(cx, fr.Sub(-hs + 1.4, -hs + 1.4 + tw, -hf + 1.4, -hf + d - 0.6), eBack, 1, H * 0.9, r, 0, 0b0101, 0b1111, true, sc);
                    if ((!lowR || r.Chance(0.5)) && cx.Ruin < 0.3) Wing(cx, fr.Sub(hs - 1.4 - tw * 0.8, hs - 1.4, -hf + 1.4, -hf + d - 0.6), eBackR, 1, H * 0.8, r, 0, 0b0101, 0b1111, true, sc);
                }
                double wl = Clamp(0.12 * cd, 1.2, 3.2);
                if (d > 6.5 && cd > 9) { Well(cx, fr.Sub(-hs + d * 0.3, -hs + d * 0.62, -wl, wl), eL); if (!gone) Well(cx, fr.Sub(hs - d * 0.62, hs - d * 0.3, -wl + 0.8, wl + 0.8), eR); }
            }
            // front bastions
            double eF0 = 0;
            for (int side = 0; side < 2; side++)
            {
                var bf = side == 0 ? fr.Sub(-hs, -g, hf - d, hf) : fr.Sub(g, hs, hf - d, hf);
                double e = Wing(cx, bf, Y1, fFront, H, r, 1 << 0, 0b0100 | (side == 0 ? 0b1000 : 0b0010), 0b1111, rich, sc); if (side == 0) eF0 = e;
                if (!lesser && wide)
                {
                    // an open loggia over the bastion, looking out over the street
                    double lt = e + H * 0.92; double rl = cr * 0.8;
                    Segs(cx, Marble, bf.Sub(-bf.Hs + 0.5, bf.Hs - 0.5, bf.Hf - 0.75, bf.Hf - 0.5), e, e + 0.8, 1.2, 2.2);
                    int n = Math.Max(2, (int)Math.Round(2 * bf.Hs / (8 * rl + 1.2)) + 1);
                    for (int k = 0; k < n; k++) foreach (var ff in new[] { bf.Hf - 0.65 - rl, -bf.Hf + 0.65 + rl }) Col(cx, bf.P(-bf.Hs + 0.6 + rl + (2 * bf.Hs - 1.2 - 2 * rl) * k / (n - 1), ff), e, lt - 0.55, rl, paint2, bf);
                    Segs(cx, Mat.Timber, bf.Sub(-bf.Hs + 0.5, bf.Hs - 0.5, bf.Hf - 0.65 - 2.2 * rl, bf.Hf - 0.65), lt - 0.55, lt - 0.25, 2.6, 4.4);
                    Segs(cx, Mat.Timber, bf.Sub(-bf.Hs + 0.5, bf.Hs - 0.5, -bf.Hf + 0.65, -bf.Hf + 0.65 + 2.2 * rl), lt - 0.55, lt - 0.25, 2.6, 4.4);
                    Segs(cx, Mat.Roof, bf.Sub(-bf.Hs + 0.35, bf.Hs - 0.35, -bf.Hf + 0.45, bf.Hf - 0.45), lt - 0.25, lt + 0.05, 2.4, 4.0, 0.006, 0.02, false);
                }
                else if (!lesser && towered)
                {
                    // a tower room over the outer corner
                    double tw = Math.Min(bf.Hs * 2 - 0.8, d - 0.8); var tf = side == 0 ? bf.Sub(-bf.Hs + 0.5, -bf.Hs + 0.5 + tw, bf.Hf - 0.5 - tw, bf.Hf - 0.5) : bf.Sub(bf.Hs - 0.5 - tw, bf.Hs - 0.5, bf.Hf - 0.5 - tw, bf.Hf - 0.5);
                    if (tw > 3) Wing(cx, tf, e, 1, H * r.Range(0.95, 1.2), r, 0, 0b1111, 0b1111, true, sc);
                }
            }
            // the gateway at the head of the stair
            double fP1 = fS0 - (lesser ? 0.5 : 1.7), pd = lesser ? Math.Min(d, 2.2) : Clamp(0.45 * d, 3.2, 5.2), fP0 = fP1 - pd, gTop = Y1 + (lesser ? 2.7 : Clamp(1.25 * H, 4.4, 6.2));
            bool prop = fP0 > -hf + ml + (lesser ? 3 : 7);
            if (prop)
            {
                var pf = fr.Sub(-g + 0.04, g - 0.04, fP0, fP1); double at = lesser ? 0.4 : 0.75, gr = lesser ? cr : cr * 1.15;
                if (!lesser)
                {
                    foreach (var sg in new[] { -1.0, 1.0 })
                    {
                        var wl = sg > 0 ? pf.Sub(pf.Hs - at, pf.Hs, -pf.Hf, pf.Hf) : pf.Sub(-pf.Hs, -pf.Hs + at, -pf.Hf, pf.Hf);
                        Shell(cx, wl, Y1, Y1, gTop, 0, null, r);
                        var q = wl.Corners(); Dress(cx, q[sg > 0 ? 3 : 1], q[sg > 0 ? 0 : 2], Y1, gTop - 0.7, gTop, 1, gTop - 0.7 - Y1, null, true, true, false);
                        Dress(cx, q[2], q[3], Y1, gTop - 0.7, gTop, 1, gTop - 0.7 - Y1, null, true, false, false); Dress(cx, q[0], q[1], Y1, gTop - 0.7, gTop, 1, gTop - 0.7 - Y1, null, true, false, false);
                    }
                    double ins = pf.Hs - at, cs = ins * 0.42;
                    foreach (var ff in new[] { pf.Hf - 0.25 - 1.6 * gr, -pf.Hf + 0.25 + 1.6 * gr }) foreach (var sg in new[] { -1.0, 1.0 }) Col(cx, pf.P(sg * cs, ff), Y1, gTop - 1.25, gr, paint, pf, true);
                    foreach (var ff in new[] { pf.Hf - 0.25 - 1.6 * gr, -pf.Hf + 0.25 + 1.6 * gr }) Segs(cx, Mat.Timber, pf.Sub(-ins - 0.1, ins + 0.1, ff - 1.3 * gr, ff + 1.3 * gr), gTop - 1.25, gTop - 0.8, 2.6, 4.4);
                    // the lintel wall over the columns, with its band, and the roof
                    var up = pf.Sub(-ins - 0.02, ins + 0.02, -pf.Hf + 0.1, pf.Hf - 0.1);
                    Shell(cx, up, gTop - 0.8, gTop - 0.8, gTop - 0.1, 0.45, null, r);
                    var uq = up.Corners(); Dress(cx, uq[2], uq[3], gTop - 0.8, gTop - 0.15, gTop + 0.35, 1, 0.65, null, false, true, false); Dress(cx, uq[0], uq[1], gTop - 0.8, gTop - 0.15, gTop + 0.35, 1, 0.65, null, false, true, false);
                    QuadOut(mb, Mat.Timber, V3.Plan(uq[0], gTop - 0.8), V3.Plan(uq[1], gTop - 0.8), V3.Plan(uq[2], gTop - 0.8), V3.Plan(uq[3], gTop - 0.8), Up * -1);
                    Horns(cx, pf.P(0, pf.Hf - 0.5), pf.S, gTop + 0.35, Clamp(0.28 * sw, 1.2, 2.6), Marble);
                }
                else
                {
                    // a timber gate frame: two posts and a heavy lintel
                    foreach (var sg in new[] { -1.0, 1.0 }) Blk(cx, Mat.Timber, pf.Sub(sg > 0 ? pf.Hs - 0.5 : -pf.Hs + 0.22, sg > 0 ? pf.Hs - 0.22 : -pf.Hs + 0.5, -0.14, 0.14), Y1, gTop, true, 0.012);
                    Blk(cx, Mat.Timber, pf.Sub(-pf.Hs + 0.05, pf.Hs - 0.05, -0.17, 0.17), gTop, gTop + 0.3, false, 0.015);
                }
            }
            // a cross wing dividing a deep court in two, with a way through under an upper room
            if (deep && prop)
            {
                double fx = Math.Min(fP0 - 6, cd * 0.12), xd = d * 0.7, gx = Clamp(sw * 0.3, 1.4, 3);
                if (fx - xd > -hf + ml + 6 && cwd / 2 - gx > 3)
                {
                    Wing(cx, court.Sub(-court.Hs, -gx, fx - xd, fx), Y1, 1, H, r, 1, 0b0101, 0b0111, rich, sc); Wing(cx, court.Sub(gx, court.Hs, fx - xd, fx), Y1, 1, H, r, 1, 0b0101, 0b1101, rich, sc);
                    var bridge = court.Sub(-court.Hs * 0.55, court.Hs * 0.55, fx - xd + 0.3, fx - 0.3); double by = Y1 + H + 0.25;
                    var bq = bridge.Corners(); QuadOut(mb, Mat.Timber, V3.Plan(bq[0], by - 0.02), V3.Plan(bq[1], by - 0.02), V3.Plan(bq[2], by - 0.02), V3.Plan(bq[3], by - 0.02), Up * -1);
                    Wing(cx, bridge, by, 1, H * 0.9, r, 0, 0b0101, 0b1111, rich, sc);
                }
            }
            // galleries along the court sides
            double pw = Clamp(0.42 * d, 1.9, 3.6); int gl = lesser ? 1 : fSide;
            if (cwd - mw > 2 * pw + (lesser ? 2.5 : 5) && cd > 5)
            {
                Gallery(cx, court.Sub(-court.Hs, -court.Hs + pw, -court.Hf, court.Hf), fr.S, Y1, H, lowSideL ? 1 : gl, cr, cpaint, cpaint2);
                if (!gone) Gallery(cx, court.Sub(court.Hs - pw, court.Hs, -court.Hf, court.Hf), fr.S * -1, Y1, H, gl, cr, cpaint, cpaint2);
            }
            var rm = cx.R(40); bool lamp = rm.Chance(0.5); double rsg = rm.Chance(0.5) ? 1 : -1;
            if (meg) Megaron(cx, fr.Sub(-mw / 2, mw / 2, -hf, -hf + ml), Y1, H, lesser, paint, r, lamp);
            else if (healing && cwd >= 6 && cd >= 6) Basin(mb, V3.Plan(court.P(0, 0), Y1), Math.Min(1.3, Math.Min(cwd, cd) * 0.14));
            // the court: a round hearth-altar on the axis, places for statues
            double fa = (-hf + ml + Math.Min(fP0, hf - d)) / 2, room = Math.Min(fP0, hf - d) - (-hf + ml);
            // living rock left in the court, and the one quiet thing
            double oR = Math.Min(Math.Min(2.4, room * 0.18), (cwd / 2 - pw - 3.5) / 2);
            if (oR > 0.8) Outcrop(cx, fr.P(rsg * (cwd / 2 - pw - oR - 0.5), fa - room * 0.22), oR, oR * 0.75, Y1 - 0.02);
            if (!lamp || !meg) { if (room > 4 && cwd > 5) Anchor(cx, "stone", fr.P(-rsg * Math.Max(0, cwd / 2 - pw - 1.8) * 0.7, fa - room * 0.2), Y1, fr.F, 1); else Anchor(cx, "lamp", pr.P(g - cw / 2, fS0 - 0.1), Y1 + 1.3, fr.F, 1); }
            if (healing && meg && room > 6) Basin(mb, V3.Plan(fr.P(0, fa), Y1), Math.Min(1.3, room * 0.16));
            else if (room > (lesser ? 5 : 8) && cwd > 6)
            {
                double ar = lesser ? 0.7 : Clamp(0.05 * cwd, 1.0, 2.0); int seg = cx.Far ? 10 : 24;
                mb.Lathe(Marble, V3.Plan(fr.P(0, fa), Y1), new List<V2> { new V2(ar * 1.35, 0), new V2(ar * 1.35, 0.16), new V2(ar * 1.08, 0.17), new V2(ar * 1.08, 0.36), new V2(ar, 0.38), new V2(ar * 0.5, 0.4), new V2(0.03, 0.41) }, seg);
                if (!lesser)
                {
                    foreach (var sg in new[] { -1.0, 1.0 })
                    {
                        Anchor(cx, "plinth", fr.P(sg * (cwd / 2 - pw - 1.4), fa + room * 0.2), Y1, fr.S * -sg, sc);
                        Anchor(cx, "statue", fr.P(sg * (cwd / 2 - pw - 1.4), fa + room * 0.2), Y1 + 1.0 * sc, fr.S * -sg, sc);
                    }
                }
            }
        }

        /// The great hall: a deep porch with giant columns between the wall ends, a carved doorway,
        /// and a lantern over the hearth, crowned with horns.
        static void Megaron(Ctx cx, Frame M, double Y1, double H, bool lesser, string paint, Rng r, bool lamp)
        {
            var mb = cx.Mb; double mw = 2 * M.Hs, ml = 2 * M.Hf, yM = Y1 + (lesser ? 0.3 : 0.48);
            double mh = lesser ? Clamp(1.55 * H, 4.4, 5.4) : Clamp(3.05 * H + r.Range(-0.2, 0.6), 10, 15.5), eave = yM + mh, par = lesser ? 0.45 : 0.9, top = eave + par;
            double pd = Clamp(0.24 * ml, lesser ? 1.8 : 3.2, 6), f1 = M.Hf, fd = f1 - pd, at = lesser ? 0.45 : 0.85;
            // porch floor and its steps across the front
            int ns = lesser ? 2 : 3;
            for (int k = 0; k < ns; k++) Segs(cx, Marble, M.Sub(-M.Hs + 0.02, M.Hs - 0.02, fd, f1 + (lesser ? 0 : 0) - k * 0.36), cx.Base, Y1 + (yM - Y1) * (k + 1) / ns, 1.2, 2.2, 0.006, 0.012);
            double dw = Clamp(0.2 * mw, 1.2, 3.2), dh = Clamp(2.0 * dw, 2.3, Math.Min(6.2, mh * 0.62));
            var ops = new List<Opening>[4]; ops[2] = new List<Opening> { new Opening { U0 = M.Hs - dw / 2, U1 = M.Hs + dw / 2, V0 = 0, V1 = dh, Door = true } };
            var cella = M.Sub(-M.Hs, M.Hs, -M.Hf, fd);
            Shell(cx, cella, cx.Base, yM, eave, par, ops, r);
            var q = cella.Corners();
            for (int k = 0; k < 4; k++) Dress(cx, q[k], q[(k + 1) % 4], yM, eave, top, 1, mh, k == 2 ? ops[2] : null, k != 0 || true, true, !lesser);
            // the doorway's u runs from the front wall's first corner q[2] (the +S end) towards -S
            Portal(cx, M.P(0, fd), M.F, yM, dw, dh);
            if (lamp) Anchor(cx, "lamp", M.P(dw / 2 + Math.Min(0.8, (M.Hs - dw / 2) * 0.5), fd + 0.06), yM + 1.55, M.F, 1);
            // wall ends, each faced with a tall stone anta
            foreach (var sg in new[] { -1.0, 1.0 })
            {
                var wl = sg > 0 ? M.Sub(M.Hs - at, M.Hs, fd, f1 - ns * 0.36) : M.Sub(-M.Hs, -M.Hs + at, fd, f1 - ns * 0.36);
                Shell(cx, wl, cx.Base, yM, eave, par, null, r);
                var wq = wl.Corners(); Dress(cx, wq[sg > 0 ? 1 : 3], wq[sg > 0 ? 2 : 0], yM, eave, top, 1, mh, null, true, true, false);
                Dress(cx, wq[sg > 0 ? 3 : 1], wq[sg > 0 ? 0 : 2], yM, eave, top, 1, mh, null, true, false, false);
                var an = wl.Sub(-wl.Hs - 0.0, wl.Hs + 0.0, wl.Hf, wl.Hf + 0.12); double yy = yM; var rr = cx.Det();
                if (!cx.Far) while (yy < eave - 0.05) { double bh = Math.Min(eave - yy, rr.Range(0.8, 1.5)); if (eave - yy - bh < 0.5) bh = eave - yy; Blk(cx, Marble, an, yy + 0.005, yy + bh, false, 0.014); yy += bh; }
            }
            // columns in antis, the beam over them, the wall above with its band
            double fc = f1 - ns * 0.36 - 0.55, ent = lesser ? 0.7 : 1.35, ch = eave - ent - yM, rad = Clamp(ch / 15, lesser ? 0.17 : 0.38, 0.66), ins = M.Hs - at;
            int nc = mw >= 13.5 ? 4 : mw >= 3.6 ? 2 : 0;
            for (int k = 0; k < nc; k++) { double s = nc == 2 ? (k == 0 ? -1 : 1) * ins * 0.4 : -ins + 2 * ins * (k + 0.5) / nc; Col(cx, M.P(s, fc - rad), yM, yM + ch, rad, paint, M, true); }
            Segs(cx, Mat.Timber, M.Sub(-ins - 0.05, ins + 0.05, fc - rad - 1.25 * rad, fc - rad + 1.25 * rad), yM + ch, yM + ch + ent * 0.36, 2.8, 4.6);
            var up = M.Sub(-ins - 0.02, ins + 0.02, fc - rad - 1.3 * rad, fc - rad + 1.3 * rad);
            Shell(cx, up, yM + ch + ent * 0.36, yM + ch + ent * 0.36, top - 0.02, 0, null, r);
            var uq = up.Corners(); Dress(cx, uq[2], uq[3], yM + ch + ent * 0.36, eave, top - 0.02, 1, ent * 0.64, null, false, true, false);
            // porch ceiling and roof
            var pc = M.Sub(-ins, ins, fd, fc - rad).Corners();
            QuadOut(mb, Mat.Timber, V3.Plan(pc[0], eave - 0.25), V3.Plan(pc[1], eave - 0.25), V3.Plan(pc[2], eave - 0.25), V3.Plan(pc[3], eave - 0.25), Up * -1);
            QuadOut(mb, Mat.Roof, V3.Plan(pc[0], eave), V3.Plan(pc[1], eave), V3.Plan(pc[2], eave), V3.Plan(pc[3], eave), Up);
            if (!cx.Far) { var rb = cx.Det(); for (double s = -ins + 0.4; s < ins - 0.2; s += rb.Range(0.75, 0.95)) Blk(cx, Mat.Timber, M.Sub(s - 0.11, s + 0.11, fd, fc - rad), eave - 0.5, eave - 0.24, false, 0.012); }
            // the lantern over the hearth
            double lw = Clamp(0.24 * mw, 1.0, 3.6), ll = Clamp(0.2 * (fd + M.Hf), 1.0, 4.2), lf = (fd - M.Hf) / 2, lh = lesser ? 0.9 : Clamp(0.5 * H, 1.6, 2.4), lt = eave + lh;
            var lan = M.Sub(-lw, lw, lf - ll, lf + ll);
            if (cx.Far || lesser) Block(mb, Mat.Wall, In(lan, 0.12), eave, lt - 0.28, true);
            else
            {
                Block(mb, Mat.Dark, In(lan, 0.5), eave, lt - 0.28, true);
                Segs(cx, Mat.Wall, lan.Sub(-lw, lw, -ll, -ll + 0.4), eave, eave + 0.5, 1.2, 2.2); Segs(cx, Mat.Wall, lan.Sub(-lw, lw, ll - 0.4, ll), eave, eave + 0.5, 1.2, 2.2);
                Segs(cx, Mat.Wall, lan.Sub(-lw, -lw + 0.4, -ll + 0.4, ll - 0.4), eave, eave + 0.5, 1.2, 2.2); Segs(cx, Mat.Wall, lan.Sub(lw - 0.4, lw, -ll + 0.4, ll - 0.4), eave, eave + 0.5, 1.2, 2.2);
                int na = Math.Max(2, (int)Math.Round(2 * lw / 1.5) + 1), nb = Math.Max(2, (int)Math.Round(2 * ll / 1.5) + 1);
                for (int k = 0; k < na; k++) foreach (var ff in new[] { -ll + 0.2, ll - 0.2 }) Col(cx, lan.P(-lw + 0.2 + (2 * lw - 0.4) * k / (na - 1), ff), eave + 0.5, lt - 0.28, 0.13, paint == Red ? Ochre : Red, lan);
                for (int k = 1; k < nb - 1; k++) foreach (var ss in new[] { -lw + 0.2, lw - 0.2 }) Col(cx, lan.P(ss, -ll + 0.2 + (2 * ll - 0.4) * k / (nb - 1)), eave + 0.5, lt - 0.28, 0.13, paint == Red ? Ochre : Red, lan);
            }
            Block(mb, Mat.Roof, lan.Sub(-lw - 0.12, lw + 0.12, lf - lf - ll - 0.12, ll + 0.12), lt - 0.28, lt, false);
            // horns on the lantern and along the porch front
            double hwid = lesser ? 0.7 : Clamp(0.14 * mw, 1.2, 2.2);
            Horns(cx, lan.P(0, ll - 0.2), M.S, lt, hwid, Marble);
            if (!lesser) foreach (var sg in new[] { -1.0, 1.0 }) Horns(cx, M.P(sg * (M.Hs - 0.5 - hwid * 0.4), fc - rad), M.S, top - 0.02, hwid * 0.8, Marble);
            // statues either side of the porch
            if (!lesser)
            {
                double q2 = Clamp(0.07 * mw, 0.6, 1.0);
                foreach (var sg in new[] { -1.0, 1.0 }) Plinth(cx, M.Sub(sg * (M.Hs - q2) - q2 + (sg > 0 ? 0 : 0), sg * (M.Hs - q2) + q2, f1 + 0.5, f1 + 0.5 + 2 * q2), Y1 - 0.02, 0.9, M.F, 1.9);
            }
        }

        // ---- the temple ----

        static void Temple(Ctx cx, Frame rect, bool temenos)
        {
            var mb = cx.Mb; var r = cx.R(30); double fl = cx.Floor; Frame inn;
            if (temenos)
            {
                double wallTop = fl + r.Range(1.45, 1.8);
                mb.Floor(Mat.Ground, cx.Ring, fl);
                var gate = GateEdge(cx.Site, cx.Ring, out double gu);
                var gaps = new List<(int, double, double)>(); double gw = r.Range(1.1, 1.4);
                if (gate >= 0) { gaps.Add((gate, gu - gw, gu + gw)); Threshold(cx, gate, gu, gw, 0.5, wallTop + 0.06, cx.Ruin < 0.3); }
                // a low wall of field stone, most of its lime long gone
                var w0 = mb.Weights; mb.Weights = p => { var w = w0(p); return new V3(Clamp01(0.55 + 0.9 * Noise(p.X * 0.6, p.Y * 0.8, p.Z * 0.6, cx.Hk + 9) + w.X), w.Y, w.Z); };
                RubbleWall(cx, cx.Ring, 0.5, cx.Base, wallTop, gaps, r);
                mb.Weights = w0;
                inn = In(rect, 1.0);
            }
            else
            {
                inn = In(rect, 0.06); Top(cx, Mat.Stone, inn, fl + 0.02);
                cx.Res.Doors.Add((V3.Plan(rect.P(0, rect.Hf), fl), V3.Plan(rect.F, 0), rect.Hs));
            }
            if (Math.Min(inn.Hs, inn.Hf) < 2.6) return;
            double W = 2 * inn.Hs, D = 2 * inn.Hf, fc = Clamp(0.27 * D, 3.2, 12), side = Clamp(0.06 * W, temenos ? 0.2 : 0, 2.0);
            var T = inn.Sub(-inn.Hs + side, inn.Hs - side, -inn.Hf, inn.Hf - fc); double tw = 2 * T.Hs;
            double tp = Clamp(0.45 + 0.1 * tw, 1.0, 2.8), sw = Clamp(0.05 * tw, 0.3, 0.55);
            for (int i = 0; i < 3; i++)
            {
                var ti = In(T, i * sw); double y1 = fl + tp * (i + 1) / 3;
                AshlarRing(cx, ti, i == 0 ? cx.Base : fl + tp * i / 3 - 0.04, y1, i == 2 ? Marble : Ashlar, tp / 3);
                Top(cx, Mat.Stone, In(ti, 0.05), y1 - 0.012);
            }
            double yB = fl + tp;
            // the stair in the forecourt, between cheek walls with pedestals
            double stw = Clamp(0.42 * tw, 2.4, 9); int nst = Math.Max(1, (int)Math.Ceiling(tp / 0.172));
            double run = Math.Min(nst * Clamp(0.3 + 0.006 * tw, 0.32, 0.4), fc - 1.0), ck = Clamp(0.09 * stw, 0.5, 1.0), fT = T.Hf - 2 * sw - 0.06;
            Blk(cx, Marble, inn.Sub(-stw / 2 - ck, stw / 2 + ck, fT - fc / 2, T.Hf - fc / 2 + 0.02), cx.Base, yB - 0.005, true, 0);
            var sf = inn.Sub(-stw / 2, stw / 2, inn.Hf - fc, inn.Hf - fc + run);
            Stair(cx, sf, fl, yB, Marble);
            double sca = Clamp(tw / 9, 0.9, 1.8);
            foreach (var sg in new[] { -1.0, 1.0 })
            {
                double a = sg > 0 ? stw / 2 : -stw / 2 - ck, b2 = a + ck, f0 = inn.Hf - fc - 0.02, f1 = inn.Hf - fc + run, mid = (f0 + f1) / 2, ph = Math.Max(0.45, tp * 0.5 + 0.3);
                AshlarRing(cx, inn.Sub(a, b2, f0, mid), cx.Base, yB + 0.4, Marble, 0.5); Top(cx, Marble, inn.Sub(a + 0.05, b2 - 0.05, f0 + 0.05, mid - 0.05), yB + 0.39);
                AshlarRing(cx, inn.Sub(a, b2, mid, f1), cx.Base, fl + ph, Marble, 0.5); Top(cx, Marble, inn.Sub(a + 0.05, b2 - 0.05, mid + 0.05, f1 - 0.05), fl + ph - 0.01);
                Anchor(cx, "statue", inn.P((a + b2) / 2, (mid + f1) / 2), fl + ph, inn.F, sca);
            }
            double rsg0 = cx.R(43).Chance(0.5) ? 1 : -1;
            // the house of the god on the top step
            var B = In(T, 2 * sw + 0.12); double bw = 2 * B.Hs, bl = 2 * B.Hf;
            if (bw < 2.4 || bl < 3) return;
            bool peri = bw >= 10.5 && bl >= 1.3 * bw, pro = !peri && bw >= 6, gable = true;
            string paint = Marble; bool hexa = r.Chance(0.5);
            cx.Res.Variant = "temple-" + (peri ? "peripteral" : pro ? "prostyle" : "antis") + (hexa ? "-six" : "-four");
            double ch = Clamp(0.6 * bw, 3.6, 9.5) + r.Range(-0.2, 0.3), rad = Clamp(ch / 14, 0.2, 0.62), ent = Clamp(0.2 * ch, 0.8, 1.8), eave = yB + ch + ent;
            double bay = Clamp(0.17 * bw, 1.6, 3.4), pd = peri ? 2 * bay : Clamp(0.24 * bl, 1.6, 6), e = 1.75 * rad + 0.05;
            Frame cel = peri ? B.Sub(-B.Hs + bay, B.Hs - bay, -B.Hf + bay, B.Hf - pd) : B.Sub(-B.Hs + 0.12, B.Hs - 0.12, -B.Hf + 0.12, B.Hf - pd);
            // columns
            int nf = Math.Max(2, (int)Math.Round((bw - 2 * e) / Clamp(7.2 * rad + 0.5, 1.8, 4.2)) + 1); if (pro) nf = hexa && bw >= 9 ? 6 : 4; else if (peri && nf % 2 == 1) nf += hexa ? 1 : -1; if (peri) nf = Math.Max(4, nf); if (!pro && !peri) nf = 2;
            if (peri || pro)
            {
                for (int k = 0; k < nf; k++) Col(cx, B.P(-B.Hs + e + (bw - 2 * e) * k / (nf - 1), B.Hf - e), yB, yB + ch, rad, paint, B, true);
                if (pro && pd > 4.6) foreach (var sg in new[] { -1.0, 1.0 }) Col(cx, B.P(sg * (bw - 2 * e) / 2, B.Hf - pd / 2 - e / 2), yB, yB + ch, rad, paint, B);
            }
            else
            {
                double at = 0.45; foreach (var sg in new[] { -1.0, 1.0 }) { Shell(cx, sg > 0 ? B.Sub(B.Hs - 0.12 - at, B.Hs - 0.12, B.Hf - pd, B.Hf - 0.25) : B.Sub(-B.Hs + 0.12, -B.Hs + 0.12 + at, B.Hf - pd, B.Hf - 0.25), yB, yB, yB + ch, 0, null, r); if (bw > 3.2) Col(cx, B.P(sg * (B.Hs - 0.12 - at) * 0.42, B.Hf - e - 0.1), yB, yB + ch, rad, paint, B, true); }
            }
            if (peri)
            {
                for (int k = 0; k < nf; k++) Col(cx, B.P(-B.Hs + e + (bw - 2 * e) * k / (nf - 1), -B.Hf + e), yB, yB + ch, rad, paint, B);
                int nsd = Math.Max(2, (int)Math.Round((bl - 2 * e) / ((bw - 2 * e) / (nf - 1))));
                for (int k = 1; k < nsd; k++) foreach (var sg in new[] { -1.0, 1.0 }) Col(cx, B.P(sg * (B.Hs - e), -B.Hf + e + (bl - 2 * e) * k / nsd), yB, yB + ch, rad, paint, B);
                foreach (var sg in new[] { -1.0, 1.0 }) Col(cx, B.P(sg * (cel.Hs - rad * 1.2) * 0.45, B.Hf - pd + bay * 0.5), yB, yB + ch, rad, paint, B);
            }
            // the cella and its doorway
            double dw = Clamp(0.22 * bw, 0.9, 3), dh = Clamp(0.62 * ch, 2.1, 6);
            var ops = new List<Opening>[4]; ops[2] = new List<Opening> { new Opening { U0 = cel.Hs - dw / 2, U1 = cel.Hs + dw / 2, V0 = 0, V1 = dh, Door = true } };
            bool fallen = cx.Broken, open = cx.Ruin > 0.25;
            if (fallen) RuinWalls(cx, cel, yB, (ch + ent) * (1.25 - cx.Ruin), ops[2], cx.Ruin > 0.85 ? 0.5 : dh + 0.9, r);
            else
            {
                Shell(cx, cel, yB - 0.02, yB, eave - 0.02, 0, ops, r);
                var cq = cel.Corners(); for (int k = 0; k < 4; k++) Dress(cx, cq[k], cq[(k + 1) % 4], yB, yB + ch, yB + ch, 1, ch, k == 2 ? ops[2] : null, true, false, true);
            }
            if (cx.Ruin <= 0.85) Portal(cx, cel.P(0, cel.Hf), B.F, yB, dw, dh);
            // drums lying where they fell, turf creeping over the steps
            if (open)
            {
                var rd = cx.R(42); double sroom = inn.Hs - stw / 2 - ck; int nd = (int)(1 + 5 * cx.Ruin);
                for (int k = 0; k < nd && sroom > 2.2 * rad + 1.6 && fc > 2.4 * rad + 1.4; k++)
                {
                    double dl = rd.Range(0.7, 1.4) * Math.Max(1, rad / 0.4), reach = Math.Sqrt(dl * dl / 4 + rad * rad) + 0.1, sg = rd.Chance(0.5) ? 1 : -1;
                    double ss = sg * rd.Range(stw / 2 + ck + reach, Math.Max(stw / 2 + ck + reach, inn.Hs - reach)), ff = rd.Range(inn.Hf - fc + reach, Math.Max(inn.Hf - fc + reach, inn.Hf - reach)), an = rd.Range(0, Math.PI);
                    if (Math.Abs(ss) + reach > inn.Hs || ff + reach > inn.Hf) continue;
                    Drum(cx, inn.P(ss, ff), inn.S * Math.Cos(an) + inn.F * Math.Sin(an), fl - 0.05 * rad, rad * rd.Range(0.9, 1.05), dl);
                }
                double mR = Math.Min(Math.Min(2.2, (fc - run) * 0.6 + run * 0.3), stw * 0.4);
                if (mR > 0.6 && fc > 2 * mR + 0.3) Outcrop(cx, inn.P(-rsg0 * (stw / 2 - mR * 0.2), inn.Hf - mR - 0.12), mR, Math.Min(0.9, tp * 0.5), fl, Mat.Ground);
            }
            if (!fallen) {
            // entablature: a timber beam on the columns, a painted frieze with beam ends, a stone cornice
            double te = Math.Max(2.5 * rad, 0.6), a0 = yB + ch, a1 = a0 + 0.4 * ent, c0 = eave - 0.14 * ent;
            var ring = new[] { B.Sub(-B.Hs, B.Hs, B.Hf - te, B.Hf), B.Sub(-B.Hs, B.Hs, -B.Hf, -B.Hf + te), B.Sub(-B.Hs, -B.Hs + te, -B.Hf + te, B.Hf - te), B.Sub(B.Hs - te, B.Hs, -B.Hf + te, B.Hf - te) };
            foreach (var s in ring)
            {
                Segs(cx, Marble, In(s, 0.05), a0, a1, 2.2, 3.8, 0.008, 0.012, false); Segs(cx, Marble, In(s, 0.09), a1, c0, 1.8, 3.2, 0.006, 0.006, false); if (!cx.Far) Segs(cx, Red, In(s, 0.06), a1 - 0.03, a1 + 0.04, 1.8, 3.2, 0.006, 0.004, false); Segs(cx, Marble, s, c0, eave, 0.9, 1.8, 0.008, 0.012, false);
            }
            var bq = In(B, 0.09).Corners();
            if (!cx.Far) for (int k = 0; k < 4; k++)
                {
                    V2 a = bq[k], b2 = bq[(k + 1) % 4], dir = (b2 - a).Norm, o = OutOf(a, b2); double L = (b2 - a).Len, hl = (c0 - a1) * 0.3; var rr = cx.Det(); int idx = 0;
                    for (double u = 0.4; u < L - 0.3; u += Math.Max(0.42, hl * 2.6) * rr.Range(0.95, 1.05), idx++)
                    {
                        var c = V3.Plan(a + dir * u + o * 0.02, (a1 + c0) / 2);
                        // grooved blocks in dark blue over each beam, plain panels between
                        if (idx % 2 == 0) foreach (var gsg in new[] { -1.0, 0.0, 1.0 }) mb.Box(Blue, c + V3.Plan(dir, 0) * (gsg * hl * 0.5), V3.Plan(dir, 0), Up, V3.Plan(o, 0), hl * 0.19, (c0 - a1) * 0.47, 0.05);
                    }
                }
            // the roof: whole, or only its back bays left, the porch open to the sky
            double hw = Clamp(0.16 * bw, 0.6, 2.2); var RB = open ? B.Sub(-B.Hs, B.Hs, -B.Hf, Math.Min(B.Hf, -B.Hf + 2 * B.Hf * (1.15 - 1.6 * cx.Ruin))) : B;
            if (!open) { var pcq = In(B, te).Corners(); QuadOut(mb, Mat.Timber, V3.Plan(pcq[0], a1), V3.Plan(pcq[1], a1), V3.Plan(pcq[2], a1), V3.Plan(pcq[3], a1), Up * -1); }
            if (gable && RB.Hf > 1.2) { double rise = 0.16 * bw; Gable(cx, RB, eave, rise, hw); }
            }
            // living rock left standing in the forecourt against the platform, on one side
            double room = fc - run; var rm = cx.R(40); double rsg = rsg0, oR = Math.Min(Math.Min(2.6, fc * 0.4), (inn.Hs - stw / 2 - ck - 0.2) / 2);
            if (oR > 0.7) Outcrop(cx, inn.P(rsg * (inn.Hs - oR - 0.08), inn.Hf - fc + 0.3 * oR), oR, Math.Min(tp * 1.15, oR * 0.9), fl);
            // one quiet thing: a lamp niche by the door, or an old uncarved stone kept in the forecourt
            if (rm.Chance(0.5) || room < 3 || inn.Hs - stw / 2 - ck < 2.2) Anchor(cx, "lamp", cel.P(dw / 2 + Math.Min(0.7, (cel.Hs - dw / 2) * 0.5), cel.Hf + 0.06), yB + 1.5, B.F, 1);
            else Anchor(cx, "stone", inn.P(-rsg * (stw / 2 + ck + inn.Hs) / 2, inn.Hf - room * 0.5), fl, inn.F, 1);
            // the altar on the axis, votive places beside it
            if (room > 2.4)
            {
                double aw = Math.Min(Clamp(0.09 * tw, 0.55, 1.5), room * 0.3), ad = aw * 0.62, af = Math.Min(inn.Hf - room * 0.45, inn.Hf - ad - 0.5), ah = Clamp(0.75 + 0.03 * tw, 0.85, 1.3);
                Segs(cx, Mat.Stone, inn.Sub(-aw - 0.45, aw + 0.45, af - ad - 0.45, af + ad + 0.45), fl, fl + 0.18, 0.9, 1.6);
                Blk(cx, Marble, inn.Sub(-aw, aw, af - ad, af + ad), fl + 0.17, fl + ah, true, 0.02);
                Segs(cx, Marble, inn.Sub(-aw - 0.08, aw + 0.08, af - ad - 0.08, af + ad + 0.08), fl + ah, fl + ah + 0.1, 0.8, 1.4, 0.008, 0.01, false);
                if (!cx.Far) Horns(cx, inn.P(0, af), inn.S, fl + ah + 0.09, aw * 1.1, Marble);
                if (W > 9) foreach (var sg in new[] { -1.0, 1.0 }) { Anchor(cx, "plinth", inn.P(sg * (inn.Hs - 1.1), af), fl, inn.S * -sg, 1); Anchor(cx, "statue", inn.P(sg * (inn.Hs - 1.1), af), fl + 1.0, inn.S * -sg, 1); }
            }
        }

        /// A low gabled roof over a frame, ridge along F: two planes with some thickness, a painted
        /// tympanum at each end set back under the eaves.
        static void Gable(Ctx cx, Frame B, double eave, double rise, double orn)
        {
            var mb = cx.Mb; double hs = B.Hs, hf = B.Hf, t = 0.2, cell = cx.Far ? 1e9 : 1.6;
            V3 P(double s, double f, double y) => V3.Plan(B.P(s, f), y);
            V3 nL = V3.Plan(B.S * -rise, hs).Norm, nR = V3.Plan(B.S * rise, hs).Norm, f3 = V3.Plan(B.F, 0);
            GridOut(mb, Tile, P(-hs, -hf, eave + t), P(-hs, hf, eave + t), P(0, hf, eave + rise + t), P(0, -hf, eave + rise + t), nL, cell);
            GridOut(mb, Tile, P(hs, hf, eave + t), P(hs, -hf, eave + t), P(0, -hf, eave + rise + t), P(0, hf, eave + rise + t), nR, cell);
            // eaves and raking edges
            GridOut(mb, Marble, P(-hs, -hf, eave), P(-hs, hf, eave), P(-hs, hf, eave + t), P(-hs, -hf, eave + t), V3.Plan(B.S * -1, 0), cell);
            GridOut(mb, Marble, P(hs, -hf, eave), P(hs, hf, eave), P(hs, hf, eave + t), P(hs, -hf, eave + t), V3.Plan(B.S, 0), cell);
            foreach (var sg in new[] { -1.0, 1.0 })
            {
                double f = sg * hf; var o = f3 * sg;
                QuadOut(mb, Marble, P(-hs, f, eave), P(0, f, eave + rise), P(0, f, eave + rise + t), P(-hs, f, eave + t), o);
                QuadOut(mb, Marble, P(0, f, eave + rise), P(hs, f, eave), P(hs, f, eave + t), P(0, f, eave + rise + t), o);
                double ft = sg * (hf - 0.4);
                var a = P(-hs + 0.2, ft, eave); var b = P(hs - 0.2, ft, eave); var c = P(0, ft, eave + rise - 0.03);
                if (V3.Dot(V3.Cross(b - a, c - a), o) >= 0) mb.Tri(Band, a, b, c); else mb.Tri(Band, b, a, c);
                // soffit of the overhang
                QuadOut(mb, Mat.Timber, P(-hs, ft, eave + 0.001), P(0, ft, eave + rise), P(0, f, eave + rise), P(-hs, f, eave + 0.001), V3.Plan(B.S * rise, -hs).Norm);
                QuadOut(mb, Mat.Timber, P(hs, ft, eave + 0.001), P(0, ft, eave + rise), P(0, f, eave + rise), P(hs, f, eave + 0.001), V3.Plan(B.S * -rise, -hs).Norm);
            }
            // cover tiles down the slope with a stone antefix at the foot of each, a ridge of short tiles
            if (!cx.Far)
            {
                var rr = cx.Det(); double sl = Math.Sqrt(hs * hs + rise * rise);
                foreach (var sg in new[] { -1.0, 1.0 })
                {
                    var along = V3.Plan(B.S * (sg * hs), -rise).Norm; var nrm = sg < 0 ? nL : nR;
                    for (double ff = -hf + 0.35; ff < hf - 0.2; ff += rr.Range(0.56, 0.68))
                    {
                        var c = P(sg * hs / 2, ff, eave + t + rise / 2) + nrm * 0.03;
                        mb.Box(Tile, c, along, nrm, f3, sl / 2 - 0.02, 0.04, rr.Range(0.075, 0.095));
                        mb.Box(Marble, P(sg * (hs - 0.07), ff, eave + t + 0.1), V3.Plan(B.S, 0), Up, f3, 0.06, 0.12, 0.1);
                    }
                }
                Segs(cx, Tile, B.Sub(-0.13, 0.13, -hf + 0.05, hf - 0.05), eave + rise + t - 0.04, eave + rise + t + 0.09, 0.5, 0.8, 0.01, 0.015, false);
            }
            // roof ornaments: a stepped stone finial on each apex (built the same near and far), blocks at the corners
            foreach (var sg in new[] { -1.0, 1.0 })
            {
                var c = P(0, sg * (hf - 0.14), eave + rise + t); var s3 = V3.Plan(B.S, 0);
                mb.Box(Marble, c + Up * (0.1 * orn), s3, Up, f3, 0.3 * orn, 0.1 * orn, 0.1);
                mb.Box(Marble, c + Up * (0.2 * orn + 0.34 * orn), (s3 + Up) * 0.7071, (Up - s3) * 0.7071, f3, 0.26 * orn, 0.26 * orn, 0.07);
                foreach (var s2 in new[] { -1.0, 1.0 }) mb.Box(Marble, P(s2 * (hs - 0.2), sg * (hf - 0.14), eave + t + 0.14 * orn), s3, Up, f3, 0.16 * orn, 0.14 * orn, 0.1);
            }
        }
    }
}
