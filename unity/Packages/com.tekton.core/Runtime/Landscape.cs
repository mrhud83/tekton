// The fictional land beyond the map. Never places anything on the mapped town.
using System;
using System.Collections.Generic;

namespace Tekton
{
    /// The fictional land beyond the map: connected rings to 5 km. Along the street's axis (ahead of the
    /// street camera) the land falls to a coast at ~450 m with a far range across the water; on the
    /// open side a ridge rises with a citadel on a spur; behind, rolling hills. All from the seed.
    public sealed class Landscape
    {
        readonly HeightField hf; readonly V2 c, ax, side; readonly double R, g0; readonly ValueNoise nz; readonly Rng r;
        public const double Town = 450; public readonly double Sea; public readonly V2 CitadelAt; readonly double coast, spurAlong, spurAcross;
        public Landscape(Plan plan, Slice slice, ulong seed, double R, double sideSign)
        {
            hf = plan.World.Height; c = slice.Centre; ax = slice.Dir; side = slice.Dir.Perp * (-sideSign); this.R = R;
            g0 = hf.At(c); nz = new ValueNoise(seed ^ 0xA6E1); r = Rng.For("land", seed, Purpose.Structure);
            Sea = g0 - 7; coast = Town + r.Range(140, 240); spurAlong = r.Range(300, 420); spurAcross = Town + r.Range(80, 160);
            // the citadel sits 25-32 degrees off the street's axis toward the open side, 650-800 m out,
            // so the street camera frames it above the roofs as in the concept
            double ang = r.Range(25, 32) * Math.PI / 180, dist = r.Range(650, 800);
            CitadelAt = c + (ax * Math.Cos(ang) + side * Math.Sin(ang)) * dist;
        }
        static double S(double a, double b, double x) { var t = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); }

        public double Height(V2 p)
        {
            var d = p - c; double along = V2.Dot(d, ax), across = V2.Dot(d, side), dist = d.Len;
            double n1 = nz.At(p.X / 140, p.Y / 140), n2 = nz.At(p.X / 45 + 7, p.Y / 45), ridgeN = 1 - Math.Abs(2 * nz.At(p.X / 520 + 3, p.Y / 470) - 1);
            double land = g0 + (n1 - 0.5) * 10 + (n2 - 0.5) * 3;
            // the ridge on the open side, a spur towards the citadel
            land += S(Town - 60, Town + 500, across) * (60 + 60 * ridgeN + 25 * n1);
            double dc = (p - CitadelAt).Len, spur = Math.Exp(-(dc / 170) * (dc / 170));
            double cliff = S(150, 95, dc);   // a steep face around the summit
            land += spur * 80 + cliff * 95;
            // rolling hills behind
            land += S(Town - 60, Town + 700, -along) * (25 + 50 * ridgeN);
            // the coast ahead: land falls below the sea beyond the shoreline
            double shore = coast + 60 * (nz.At(across / 230, 1.7) - 0.5) + 0.12 * Math.Abs(across) + 400 * spur;
            double drop = S(shore - 120, shore + 40, along);
            land = land * (1 - drop) + (Sea - 18) * drop;
            // the far range across the water
            double far = S(2400, 3600, along) * (180 + 320 * ridgeN + 80 * n1);
            land = Math.Max(land, Sea - 30 + far);
            // the real ground near the map
            double k = S(Town - 40, Town + 120, dist);
            return hf.At(p) * (1 - k) + land * k;
        }

        public void Build(MeshBuilder mb)
        {
            int seg = 180; var radii = new List<double>();
            for (double rr = R - 12; rr < 6000; rr = rr * 1.06 + 1.5) radii.Add(rr);
            var part = mb.Of("land"); int i0 = part.P.Count;
            foreach (var rr in radii) for (int s = 0; s < seg; s++)
                {
                    double a = 2 * Math.PI * s / seg; var p = c + new V2(Math.Cos(a), Math.Sin(a)) * rr;
                    double h = Height(p);
                    part.P.Add(new V3(p.X, h, p.Y)); part.N.Add(new V3(0, 1, 0)); part.UV.Add(p); part.W.Add(new V3(0, 0, 0));
                }
            for (int k = 0; k + 1 < radii.Count; k++) for (int s = 0; s < seg; s++)
                {
                    int s2 = (s + 1) % seg, q = i0 + k * seg + s, q2 = i0 + k * seg + s2, u = q + seg, u2 = q2 + seg;
                    // upward faces: plan CCW order seen from above is clockwise in x-up-z (see Floor)
                    part.Tri.Add(q); part.Tri.Add(u2); part.Tri.Add(q2); part.Tri.Add(q); part.Tri.Add(u); part.Tri.Add(u2);
                }
            // the sea
            var sp = mb.Of("sea"); int j0 = sp.P.Count; double big = 9000;
            foreach (var (x, y) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) { sp.P.Add(new V3(c.X + x * big, Sea, c.Y + y * big)); sp.N.Add(new V3(0, 1, 0)); sp.UV.Add(new V2(x * big, y * big)); sp.W.Add(new V3(0, 0, 0)); }
            sp.Tri.Add(j0); sp.Tri.Add(j0 + 2); sp.Tri.Add(j0 + 1); sp.Tri.Add(j0); sp.Tri.Add(j0 + 3); sp.Tri.Add(j0 + 2);
        }

        /// A walled citadel on the spur: a faceted ring wall following the ground, towers, and a cluster
        /// of flat-roofed halls with one larger palace block. Simple masses: it is seen from 300 m and more.
        public void Citadel(MeshBuilder mb)
        {
            var up = new V3(0, 1, 0); int n = 16; double rad = r.Range(42, 58);
            var ring = new List<V2>();
            for (int i = 0; i < n; i++) { double a = 2 * Math.PI * (i + r.Range(-0.2, 0.2)) / n; ring.Add(CitadelAt + new V2(Math.Cos(a) * rad * r.Range(0.85, 1.1), Math.Sin(a) * rad * 0.8 * r.Range(0.85, 1.1))); }
            for (int i = 0; i < n; i++)
            {
                var a = ring[i]; var b = ring[(i + 1) % n]; var mid = V2.Lerp(a, b, 0.5); var dir = (b - a).Norm;
                double ga = Math.Min(Height(a), Height(b)) - 3, h = r.Range(8, 11);
                mb.Box("ashlar", new V3(mid.X, ga + h / 2, mid.Y), V3.Plan(dir, 0), up, V3.Plan(dir.Perp, 0), (b - a).Len / 2 + 1.2, h / 2 + 1.5, 1.6);
                if (i % 3 == 0) { double th = h + r.Range(3, 5); mb.Box("ashlar", new V3(a.X, ga + th / 2, a.Y), V3.Plan(dir, 0), up, V3.Plan(dir.Perp, 0), 3.2, th / 2 + 1.5, 3.2); }
            }
            double top = Height(CitadelAt);
            for (int k = 0; k < 11; k++)
            {
                var p = CitadelAt + new V2(r.Range(-0.6, 0.6), r.Range(-0.5, 0.5)) * rad; double a = r.Range(0, Math.PI);
                double sx = r.Range(5, 11), sz = r.Range(4, 8), h = r.Range(5, 9), gy = Height(p) - 1;
                var dx = new V3(Math.Cos(a), 0, Math.Sin(a)); var dz = new V3(-Math.Sin(a), 0, Math.Cos(a));
                mb.Box(Mat.Wall, new V3(p.X, gy + h / 2, p.Y), dx, up, dz, sx, h / 2 + 1, sz);
            }
            // the palace: a larger hall on a stepped base at the summit
            var pc = CitadelAt + new V2(r.Range(-5, 5), r.Range(-5, 5)); double pa = r.Range(0, Math.PI);
            var px = new V3(Math.Cos(pa), 0, Math.Sin(pa)); var pz = new V3(-Math.Sin(pa), 0, Math.Cos(pa));
            mb.Box("ashlar", new V3(pc.X, top + 1, pc.Y), px, up, pz, 20, 2, 14);
            mb.Box(Mat.Wall, new V3(pc.X, top + 8, pc.Y), px, up, pz, 16, 5.5, 11);
        }
    }
}
