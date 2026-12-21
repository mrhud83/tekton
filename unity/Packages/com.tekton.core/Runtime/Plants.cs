// Planting as solid geometry, never cards. Olive: a root flare, two or three twisted stems that fork
// into boughs and branches, and a closed, irregular, multi-lobed crown of lumpy masses. Grass tufts:
// curved blades with a folded section and taper. Sizes in metres.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public static class Plants
    {
        /// An olive whose crown spans about `span` metres.
        public static void Olive(MeshBuilder mb, V3 at, double span, Rng r)
        {
            double k = span / 6.0; var up = new V3(0, 1, 0);
            var lean = new V3(r.Range(-0.35, 0.35), 0, r.Range(-0.35, 0.35));
            int stems = r.Chance(0.5) ? 2 : 3;
            var tips = new List<(V3 p, V3 d, double rad)>();
            for (int s = 0; s < stems; s++)
            {
                double a = 2 * Math.PI * s / stems + r.Range(-0.4, 0.4);
                var outd = new V3(Math.Cos(a), 0, Math.Sin(a));
                var pts = new List<V3>(); var rads = new List<double>();
                double h = r.Range(1.1, 1.7) * k, r0 = r.Range(0.26, 0.36) * k;
                for (int i = 0; i <= 8; i++)
                {
                    double t = i / 8.0;
                    var twist = new V3(Math.Cos(t * 7 + a) * 0.11, 0, Math.Sin(t * 6 + a) * 0.11) * k;
                    pts.Add(at + outd * ((0.08 + t * t * 0.55) * k) + lean * (t * t * k) + up * (t * h - 0.25) + twist);
                    rads.Add(r0 * (1.25 - 0.45 * t) * (i == 0 ? 1.5 : 1));
                }
                Tube(mb, Mat.Bark, pts, rads, 9, r);
                tips.Add((pts[pts.Count - 1], (pts[pts.Count - 1] - pts[pts.Count - 3]).Norm, rads[rads.Count - 1]));
            }
            // boughs and branches
            var ends = new List<V3>();
            foreach (var t0 in tips)
            {
                int nb = 2 + r.Int(2);
                for (int bI = 0; bI < nb; bI++)
                {
                    double a = r.Range(0, 2 * Math.PI);
                    var d = (t0.d * 0.6 + new V3(Math.Cos(a), 0, Math.Sin(a)) * r.Range(0.9, 1.4) + up * 0.3).Norm;
                    double L = r.Range(1.4, 2.2) * k;
                    var mid = t0.p + d * (L * 0.5) + new V3(r.Range(-0.15, 0.15), r.Range(-0.1, 0.1), r.Range(-0.15, 0.15)) * k;
                    var end = t0.p + d * L + up * (r.Range(0.1, 0.5) * k);
                    Tube(mb, Mat.Bark, new List<V3> { t0.p - t0.d * 0.1, mid, end }, new List<double> { t0.rad * 0.8, t0.rad * 0.55, t0.rad * 0.32 }, 7, r);
                    int nt = 2 + r.Int(2);
                    for (int c = 0; c < nt; c++)
                    {
                        double a2 = r.Range(0, 2 * Math.PI);
                        var d2 = (d + new V3(Math.Cos(a2), 0.6, Math.Sin(a2)) * 0.8).Norm;
                        var e2 = end + d2 * (r.Range(0.7, 1.2) * k);
                        Tube(mb, Mat.Bark, new List<V3> { end, (end + e2) * 0.5 + up * 0.05, e2 }, new List<double> { t0.rad * 0.3, t0.rad * 0.2, t0.rad * 0.1 }, 5, r);
                        ends.Add(e2);
                    }
                }
            }
            // crown: a closed, irregular dome of many leaf clumps, denser outside, gaps here and there,
            // pulled toward the branch ends so the silhouette follows the limbs
            var cc = new V3(0, 0, 0); foreach (var e in ends) cc = cc + e; cc = cc * (1.0 / Math.Max(1, ends.Count));
            double rx = span * 0.5, ry = span * 0.3; var ctr = cc + up * (0.1 * k);
            int clumps = (int)(80 * k * k) + 20;
            for (int i = 0; i < clumps; i++)
            {
                var e = ends[r.Int(ends.Count)];
                // a point on a jittered ellipsoid shell, biased toward a branch end
                double th = r.Range(0, 2 * Math.PI), ph = Math.Asin(r.Range(-0.35, 1.0));
                var dir = new V3(Math.Cos(th) * Math.Cos(ph), Math.Sin(ph), Math.Sin(th) * Math.Cos(ph));
                var p = ctr + new V3(dir.X * rx, dir.Y * ry, dir.Z * rx) * r.Range(0.55, 0.95);
                p = p * 0.65 + e * 0.35;
                double rad = r.Range(0.3, 0.6) * k;
                Blob(mb, Mat.Leaf, p, new V3(rad * 1.15, rad * 0.85, rad * 1.1), r, 12, 8);
            }
        }

        /// A closed lumpy ellipsoid (a leaf mass, a stone): radii per axis, noise on the radius.
        public static void Blob(MeshBuilder mb, string mat, V3 c, V3 rad, Rng r, int nu = 12, int nv = 8)
        {
            var seed = r.NextU(); var nz = new ValueNoise(seed);
            var pts = new V3[nu, nv + 1];
            for (int i = 0; i < nu; i++) for (int j = 0; j <= nv; j++)
                {
                    double th = 2 * Math.PI * i / nu, ph = Math.PI * j / nv - Math.PI / 2;
                    var n = new V3(Math.Cos(th) * Math.Cos(ph), Math.Sin(ph), Math.Sin(th) * Math.Cos(ph));
                    double bump = 0.78 + 0.42 * nz.At3(n.X * 1.6 + 3, n.Y * 1.6, n.Z * 1.6) + 0.12 * nz.At3(n.X * 4, n.Y * 4 + 9, n.Z * 4);
                    pts[i, j] = c + new V3(n.X * rad.X, n.Y * rad.Y, n.Z * rad.Z) * bump;
                }
            for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++)
                {
                    int i2 = (i + 1) % nu; var mid = (pts[i, j] + pts[i2, j + 1]) * 0.5;
                    House.QuadN(mb, mat, pts[i, j], pts[i2, j], pts[i2, j + 1], pts[i, j + 1], (mid - c).Norm);
                }
        }

        /// A tube along a polyline with a radius per point; bark lumps from noise.
        public static void Tube(MeshBuilder mb, string mat, List<V3> pts, List<double> rads, int seg, Rng r)
        {
            var nz = new ValueNoise(r.NextU()); var rings = new List<V3[]>();
            V3 prevSide = new V3(1, 0, 0);
            for (int i = 0; i < pts.Count; i++)
            {
                var t = (i < pts.Count - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]).Norm;
                var side = V3.Cross(t, prevSide); if (side.Len < 1e-3) side = V3.Cross(t, new V3(0, 0, 1));
                side = V3.Cross(side.Norm, t).Norm; prevSide = side; var bi = V3.Cross(t, side).Norm;
                var ring = new V3[seg];
                for (int s = 0; s < seg; s++)
                {
                    double a = 2 * Math.PI * s / seg, lump = 0.85 + 0.3 * nz.At(s * 0.9, i * 0.8);
                    ring[s] = pts[i] + (side * Math.Cos(a) + bi * Math.Sin(a)) * (rads[i] * lump);
                }
                rings.Add(ring);
            }
            for (int i = 0; i + 1 < rings.Count; i++) for (int s = 0; s < seg; s++)
                {
                    int s2 = (s + 1) % seg; var mid = (rings[i][s] + rings[i + 1][s2]) * 0.5; var axis = (pts[i] + pts[i + 1]) * 0.5;
                    House.QuadN(mb, mat, rings[i][s], rings[i][s2], rings[i + 1][s2], rings[i + 1][s], (mid - axis).Norm);
                }
        }

        /// A tuft of dry grass: curved, tapered blades with a folded (V) section.
        public static void Tuft(MeshBuilder mb, V3 at, double h, Rng r)
        {
            int n = 8 + r.Int(8); var up = new V3(0, 1, 0);
            for (int b = 0; b < n; b++)
            {
                double a = r.Range(0, 2 * Math.PI), lean = r.Range(0.15, 0.7), len = h * r.Range(0.6, 1.1), w = r.Range(0.006, 0.011);
                var outd = new V3(Math.Cos(a), 0, Math.Sin(a)); var side = V3.Cross(up, outd).Norm;
                var basep = at + outd * r.Range(0, 0.04);
                V3 prevL = default, prevR = default, prevM = default;
                for (int s = 0; s <= 4; s++)
                {
                    double t = s / 4.0, bend = lean * t * t;
                    var m = basep + up * (len * t * (1 - 0.25 * bend)) + outd * (len * bend * 0.8);
                    double ww = w * (1 - t * 0.92); var fold = up * (ww * 0.5);
                    var L = m - side * ww + fold; var R = m + side * ww + fold;
                    if (s > 0)
                    {
                        House.QuadN(mb, Mat.Grass, prevL, prevM, m, L, (outd + up * 0.3).Norm);
                        House.QuadN(mb, Mat.Grass, prevM, prevR, R, m, (outd + up * 0.3).Norm);
                    }
                    prevL = L; prevR = R; prevM = m;
                }
            }
        }
    }
}
