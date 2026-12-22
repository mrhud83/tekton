// Small modelled things, all solid geometry, no cards. Sizes in metres.
//  - ground rock: flags and bedrock set flush in the dirt (written into the ground material so the
//    dust can lie over their edges), angular loose rock from boulders down to gravel;
//  - a storage jar with a thrown rim, a rope band and loop handles; coiled baskets with the coils
//    modelled; a shallow bowl;
//  - a shade stall: four crooked poles, one sun-bleached cloth tied at its corners and hanging
//    between them, a table of three rough planks.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public static class Props
    {
        static readonly V3 Up = new V3(0, 1, 0);
        static V3 V3Lerp(V3 a, V3 b, double t) => a + (b - a) * t;

        // ------------------------------------------------------------------ rock in the ground
        static int Vtx(Part part, V3 p, V3 n, V3 w) { part.P.Add(p); part.N.Add(n); part.UV.Add(new V2(p.X, p.Z)); part.W.Add(w); return part.P.Count - 1; }
        static void TriUp(Part part, int a, int b, int c)
        {
            var n = V3.Cross(part.P[b] - part.P[a], part.P[c] - part.P[a]);
            part.Tri.Add(a); if (n.Y >= 0) { part.Tri.Add(b); part.Tri.Add(c); } else { part.Tri.Add(c); part.Tri.Add(b); }
        }

        /// A flat stone set in the ground: an angular outline, a worn top that follows the lie of the
        /// land and stands `rise` above it (or just under it, so the dirt laps over), its rim sunk into
        /// the ground. It is part of the ground surface: the rim carries the dirt's own weights, the
        /// top is bare rock with some dust (weight z). Returns the height of the top at the centre.
        public static double Flag(MeshBuilder mb, GroundField gf, V2 at, V2 along, double len, double wid, Rng r, double rise = double.NaN)
        {
            if (double.IsNaN(rise)) rise = r.Range(0.004, 0.035);
            var part = mb.Of(Mat.Ground); var perp = along.Perp;
            rise = Math.Min(rise, 0.04);
            // an organic outline: a rounded block whose radius swells and pinches in a few slow waves,
            // with enough points that no straight cut edge shows
            int n = 22 + r.Int(8);
            double h0 = gf.Height(at);
            double gx = (gf.Height(at + along * 0.3) - gf.Height(at - along * 0.3)) / 0.6 + r.Range(-0.012, 0.012);
            double gy = (gf.Height(at + perp * 0.3) - gf.Height(at - perp * 0.3)) / 0.6 + r.Range(-0.012, 0.012);
            double q1 = r.Range(0, 6.28), q2 = r.Range(0, 6.28), q3 = r.Range(0, 6.28), a2 = r.Range(0.05, 0.14), a3 = r.Range(0.04, 0.1), a5 = r.Range(0.02, 0.06);
            var ca = new double[n]; var sa = new double[n]; var rad = new double[n];
            for (int i = 0; i < n; i++)
            {
                double a = 2 * Math.PI * (i + r.Range(-0.2, 0.2)) / n; ca[i] = Math.Cos(a); sa[i] = Math.Sin(a);
                double box = Math.Pow(Math.Pow(Math.Abs(ca[i]), 2.6) + Math.Pow(Math.Abs(sa[i]), 2.6), -1 / 2.6);
                rad[i] = box * (0.86 + a2 * Math.Sin(2 * a + q1) + a3 * Math.Sin(3 * a + q2) + a5 * Math.Sin(5 * a + q3) + r.Range(-0.02, 0.02));
            }
            double Top(double u, double v) => h0 + rise + gx * u + gy * v;
            // a low hump: highest in the middle, its rim going under the dirt; the dust weight grows outward
            int centre = Vtx(part, new V3(at.X, Top(0, 0) + 0.012, at.Y), Up, new V3(0, 0, r.Range(0, 0.2)));
            var fr = new[] { 0.42, 0.72, 0.97, 1.08 }; const int NR = 4; var ring = new int[NR, n];
            for (int k = 0; k < NR; k++) for (int i = 0; i < n; i++)
                {
                    double u = ca[i] * len / 2 * rad[i] * fr[k], v = sa[i] * wid / 2 * rad[i] * fr[k];
                    var p = at + along * u + perp * v; double y; V3 w; V3 nn = Up;
                    if (k == 0) { y = Top(u, v) + r.Range(-0.004, 0.014); w = new V3(0, 0, r.Range(0, 0.35)); }
                    else if (k == 1) { y = Top(u, v) + r.Range(-0.012, 0.006); w = new V3(0, 0, r.Range(0.1, 0.6)); }
                    else if (k == 2) { var g = gf.At(p); y = Math.Min(Top(u, v) - r.Range(0.008, 0.022), g.H - r.Range(0.002, 0.012)); w = new V3(0, 0, r.Range(0.6, 1.0)); }   // the rim always goes under the dirt
                    else { var g = gf.At(p); y = Math.Min(Top(u, v), g.H) - 0.035; w = g.W; nn = (V3.Plan(along * ca[i] + perp * sa[i], 0.6)).Norm; }
                    ring[k, i] = Vtx(part, new V3(p.X, y, p.Y), nn, w);
                }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                TriUp(part, centre, ring[0, i], ring[0, j]);
                for (int k = 0; k < NR - 1; k++) { TriUp(part, ring[k, i], ring[k + 1, i], ring[k + 1, j]); TriUp(part, ring[k, i], ring[k + 1, j], ring[k, j]); }
            }
            return Top(0, 0);
        }

        /// A loose angular rock: a random convex block (a handful of cutting planes) sampled on a
        /// sphere grid, squashed and partly buried, from a cobble (0.25) down to gravel (0.02). Written
        /// into the ground surface as bare rock, so all the stone of the lane is one material.
        public static void Rock(MeshBuilder mb, V3 at, double size, Rng r, int nu = 9, int nv = 5, double bury = 0.3, double flat = 0.6)
        {
            int K = 6 + r.Int(5); var pn = new V3[K]; var pd = new double[K];
            for (int k = 0; k < K; k++)
            {
                double th = r.Range(0, 2 * Math.PI), y = r.Range(-0.9, 1.0), q = Math.Sqrt(1 - y * y);
                pn[k] = new V3(Math.Cos(th) * q, y, Math.Sin(th) * q); pd[k] = r.Range(0.62, 1.0);
            }
            double sx = size * r.Range(0.8, 1.3), sz = size * r.Range(0.65, 1.1), sy = size * flat * r.Range(0.75, 1.2), rot = r.Range(0, 6.28);
            double cr = Math.Cos(rot), sr = Math.Sin(rot);
            var part = mb.Of(Mat.Ground); var idx = new int[nu, nv + 1]; var centre = at - Up * (sy * bury);
            for (int i = 0; i < nu; i++) for (int j = 0; j <= nv; j++)
                {
                    double th = 2 * Math.PI * i / nu, ph = Math.PI * j / nv - Math.PI / 2;
                    var v = new V3(Math.Cos(th) * Math.Cos(ph), Math.Sin(ph), Math.Sin(th) * Math.Cos(ph));
                    double rad = 1.12;
                    for (int k = 0; k < K; k++) { double d = V3.Dot(v, pn[k]); if (d > 0.05) rad = Math.Min(rad, pd[k] / d); }
                    double x = v.X * sx * rad, z = v.Z * sz * rad;
                    var p = centre + new V3(x * cr - z * sr, v.Y * sy * rad, x * sr + z * cr);
                    // bare rock, a little dust on what faces up (the ground shader's rock: x = y = 0)
                    idx[i, j] = Vtx(part, p, (p - centre).Norm, new V3(0, 0, Math.Max(0, v.Y) * r.Range(0, 0.5)));
                }
            for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++)
                {
                    int i2 = (i + 1) % nu; int a = idx[i, j], b = idx[i2, j], c = idx[i2, j + 1], d = idx[i, j + 1];
                    var n = V3.Cross(part.P[b] - part.P[a], part.P[c] - part.P[a]) + V3.Cross(part.P[c] - part.P[a], part.P[d] - part.P[a]);
                    bool flip = V3.Dot(n, (part.P[a] + part.P[c]) * 0.5 - centre) < 0;
                    if (!flip) { part.Tri.Add(a); part.Tri.Add(b); part.Tri.Add(c); part.Tri.Add(a); part.Tri.Add(c); part.Tri.Add(d); }
                    else { part.Tri.Add(a); part.Tri.Add(c); part.Tri.Add(b); part.Tri.Add(a); part.Tri.Add(d); part.Tri.Add(c); }
                }
        }

        /// A boulder or outcrop that belongs to the ground: the same cut block as Rock, finer, written
        /// into the ground surface so the dirt banks up its foot (its low vertices carry the dirt's own
        /// weights) and dust lies on its flatter top. UVs unfold down its sides from the top, so the
        /// world-metre scans keep their size on steep faces.
        public static void Boulder(MeshBuilder mb, GroundField gf, V2 at2, double size, Rng r, double flat = 0.7)
        {
            const int nu = 26, nv = 13;
            int K = 9 + r.Int(5); var pn = new V3[K]; var pd = new double[K];
            for (int k = 0; k < K; k++)
            {
                double th = r.Range(0, 2 * Math.PI), y = r.Range(-0.9, 1.0), q = Math.Sqrt(1 - y * y);
                pn[k] = new V3(Math.Cos(th) * q, y, Math.Sin(th) * q); pd[k] = r.Range(0.55, 0.9);
            }
            double sx = size * r.Range(0.8, 1.3), sz = size * r.Range(0.65, 1.1), sy = size * flat * r.Range(0.75, 1.2), rot = r.Range(0, 6.28);
            double cr = Math.Cos(rot), sr = Math.Sin(rot), p1 = r.Range(0, 6.28), p2 = r.Range(0, 6.28), p3 = r.Range(0, 6.28);
            var part = mb.Of(Mat.Ground); var centre = new V3(at2.X, gf.Height(at2) - sy * 0.3, at2.Y);
            var pos = new V3[nu, nv + 1]; var wgt = new V3[nu, nv + 1]; var uv = new V2[nu, nv + 1];
            int Face(V3 v) { int best = -1; double rad = 1.12; for (int k = 0; k < K; k++) { double d = V3.Dot(v, pn[k]); if (d > 0.05 && pd[k] / d < rad) { rad = pd[k] / d; best = k; } } return best; }
            V3 Dir(double i, double j) { double th = 2 * Math.PI * i / nu, ph = Math.PI * j / nv - Math.PI / 2; return new V3(Math.Cos(th) * Math.Cos(ph), Math.Sin(ph), Math.Sin(th) * Math.Cos(ph)); }
            for (int i = 0; i < nu; i++)
            {
                double arc = 0;
                for (int j = nv; j >= 0; j--)   // from the top down, so the arc length is known
                {
                    var v = Dir(i, j); double th = 2 * Math.PI * i / nu;
                    double rad = 1.12;
                    for (int k = 0; k < K; k++) { double d = V3.Dot(v, pn[k]); if (d > 0.05) rad = Math.Min(rad, pd[k] / d); }
                    // weathering: hollows and lumps a few centimetres deep across the cut faces
                    rad *= 1 + 0.045 * Math.Sin(v.X * 6.1 + p1) * Math.Sin(v.Z * 5.3 + p2) + 0.03 * Math.Sin(v.Y * 9.7 + v.X * 4.1 + p3);
                    double x = v.X * sx * rad, z = v.Z * sz * rad;
                    var p = centre + new V3(x * cr - z * sr, v.Y * sy * rad, x * sr + z * cr); pos[i, j] = p;
                    if (j < nv) arc += (p - pos[i, j + 1]).Len;
                    var g = gf.At(new V2(p.X, p.Z)); double above = p.Y - g.H, t = Math.Max(0, Math.Min(1, (above - 0.01) / 0.1));
                    double dustTop = Math.Max(0, v.Y) * r.Range(0.1, 0.55);
                    wgt[i, j] = new V3(g.Track * (1 - t), (1 - g.Track) * (1 - t), g.Rut * (1 - t) + dustTop * t);
                    uv[i, j] = at2 + new V2(Math.Cos(th) * cr - Math.Sin(th) * sr, Math.Cos(th) * sr + Math.Sin(th) * cr) * arc;
                }
            }
            // a welded core just inside, so nothing shows through where the faces part
            var core = new int[nu, nv + 1];
            for (int i = 0; i < nu; i++) for (int j = 0; j <= nv; j++) { var p = centre + (pos[i, j] - centre) * 0.985; part.P.Add(p); part.N.Add((p - centre).Norm); part.UV.Add(uv[i, j]); part.W.Add(wgt[i, j]); core[i, j] = part.P.Count - 1; }
            for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++)
                {
                    int i2 = (i + 1) % nu; int a = core[i, j], b = core[i2, j], c = core[i2, j + 1], d = core[i, j + 1];
                    var n = V3.Cross(part.P[b] - part.P[a], part.P[d] - part.P[a]); bool flip = V3.Dot(n, (part.P[a] + part.P[c]) * 0.5 - centre) < 0;
                    if (!flip) { part.Tri.Add(a); part.Tri.Add(b); part.Tri.Add(c); part.Tri.Add(a); part.Tri.Add(c); part.Tri.Add(d); }
                    else { part.Tri.Add(a); part.Tri.Add(c); part.Tri.Add(b); part.Tri.Add(a); part.Tri.Add(d); part.Tri.Add(c); }
                }
            // Each cut face keeps its own vertices (set a hair apart), so the breaks between faces stay
            // crisp under smooth shading while each face is smooth in itself.
            var made = new Dictionary<long, int>();
            int Vert(int i, int j, int face)
            {
                long key = ((long)(face + 1) << 40) | ((long)i << 20) | (uint)j;
                if (made.TryGetValue(key, out int q)) return q;
                var p = pos[i, j]; p = p - (p - centre).Norm * (0.0008 * (face + 1));
                part.P.Add(p); part.N.Add((p - centre).Norm); part.UV.Add(uv[i, j]); part.W.Add(wgt[i, j]);
                return made[key] = part.P.Count - 1;
            }
            for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++)
                {
                    int i2 = (i + 1) % nu, face = Face(Dir(i + 0.5, j + 0.5));
                    int a = Vert(i, j, face), b = Vert(i2, j, face), c = Vert(i2, j + 1, face), d = Vert(i, j + 1, face);
                    var n = V3.Cross(part.P[b] - part.P[a], part.P[d] - part.P[a]); bool flip = V3.Dot(n, (part.P[a] + part.P[c]) * 0.5 - centre) < 0;
                    if (!flip) { part.Tri.Add(a); part.Tri.Add(b); part.Tri.Add(c); part.Tri.Add(a); part.Tri.Add(c); part.Tri.Add(d); }
                    else { part.Tri.Add(a); part.Tri.Add(c); part.Tri.Add(b); part.Tri.Add(a); part.Tri.Add(d); part.Tri.Add(c); }
                }
        }

        // ------------------------------------------------------------------ helpers
        /// A round tube through points with a radius at each (poles, handles, cords, hems).
        public static void Tube(MeshBuilder mb, string mat, IList<V3> pts, IList<double> rads, int seg = 6, bool caps = true)
        {
            int n = pts.Count; var rings = new V3[n, seg];
            for (int i = 0; i < n; i++)
            {
                var t = (pts[Math.Min(n - 1, i + 1)] - pts[Math.Max(0, i - 1)]).Norm;
                var any = Math.Abs(t.Y) < 0.9 ? Up : new V3(1, 0, 0);
                var u = V3.Cross(t, any).Norm; var v = V3.Cross(u, t).Norm;
                for (int s = 0; s < seg; s++) { double a = 2 * Math.PI * s / seg; rings[i, s] = pts[i] + (u * Math.Cos(a) + v * Math.Sin(a)) * rads[i]; }
            }
            for (int i = 0; i < n - 1; i++) for (int s = 0; s < seg; s++)
                {
                    int s2 = (s + 1) % seg; var mid = (rings[i, s] + rings[i + 1, s2]) * 0.5; var axis = (pts[i] + pts[i + 1]) * 0.5;
                    House.QuadN(mb, mat, rings[i, s], rings[i, s2], rings[i + 1, s2], rings[i + 1, s], (mid - axis).Norm);
                }
            if (!caps) return;
            for (int s = 0; s < seg; s++)
            {
                int s2 = (s + 1) % seg;
                House.QuadN(mb, mat, pts[0], rings[0, s], rings[0, s2], rings[0, s2], (pts[0] - pts[1]).Norm);
                House.QuadN(mb, mat, pts[n - 1], rings[n - 1, s], rings[n - 1, s2], rings[n - 1, s2], (pts[n - 1] - pts[n - 2]).Norm);
            }
        }

        /// A square-section bar between two points (table legs, rails).
        public static void Bar(MeshBuilder mb, string mat, V3 a, V3 b, double half)
        {
            var d = b - a; var L = d.Len; if (L < 1e-6) return; var ax = d * (1 / L);
            var any = Math.Abs(ax.Y) < 0.9 ? new V3(0, 1, 0) : new V3(1, 0, 0);
            var u = V3.Cross(ax, any).Norm; var v = V3.Cross(u, ax).Norm;
            mb.Box(mat, (a + b) * 0.5, u, ax, v, half, L / 2, half);
        }

        /// Hand-made things are never true: a little ovality and lean, applied to what was just built.
        static void Untrue(MeshBuilder mb, Dictionary<string, int> from, V3 at, Rng r, double oval, double lean)
        {
            double e = r.Range(-oval, oval), a = r.Range(0, Math.PI), l1 = r.Range(-lean, lean), l2 = r.Range(-lean, lean), c = Math.Cos(a), s = Math.Sin(a);
            House.Displace(mb, from, p =>
            {
                var d = p - at; double u = d.X * c + d.Z * s;
                return new V3(c * u * e + d.Y * l1, 0, s * u * e + d.Y * l2);
            });
        }

        // ------------------------------------------------------------------ pottery and baskets
        /// A big storage jar, about 0.95 m at k = 1. Weight y marks the dusty, splashed foot.
        public static void Jar(MeshBuilder mb, V3 at, double k, Rng r)
        {
            double fat = r.Range(0.94, 1.08), tall = r.Range(0.95, 1.06);
            var raw = new[]
            {
                (0.0, 0.0), (0.10, 0.0), (0.115, 0.022), (0.19, 0.12), (0.285, 0.30), (0.325, 0.46), (0.322, 0.585),
                (0.33, 0.60), (0.318, 0.615),                                   // the rope band on the shoulder
                (0.255, 0.72), (0.175, 0.80), (0.14, 0.835), (0.134, 0.87), (0.15, 0.905), (0.186, 0.93), (0.192, 0.948),
                (0.168, 0.956), (0.128, 0.93), (0.116, 0.86), (0.125, 0.80), (0.17, 0.70), (0.0, 0.62),
            };
            var prof = new List<V2>();
            foreach (var (x, y) in raw) prof.Add(new V2(x * k * (y > 0.1 && y < 0.75 ? fat : 1), y * k * tall));
            var mark = House.Mark(mb); var old = mb.Weights; double foot = at.Y;
            mb.Weights = p => new V3(0, Math.Max(0, Math.Min(1, 1 - (p.Y - foot) / (0.3 * k))), 0);
            mb.Lathe(Mat.Pottery, at, prof, 32, r.Range(0, 6.28));
            // loop handles on the shoulder, two or (on the largest) four
            int nh = k > 1.08 && r.Chance(0.5) ? 4 : 2; double a0 = r.Range(0, Math.PI);
            for (int h = 0; h < nh; h++)
            {
                double a = a0 + h * 2 * Math.PI / nh; var dir = new V3(Math.Cos(a), 0, Math.Sin(a));
                var pts = new List<V3>(); var rads = new List<double>(); int segs = 8;
                for (int s = 0; s <= segs; s++)
                {
                    double t = (double)s / segs, ang = Math.PI * t;
                    double rad = (0.285 - 0.105 * t) * k * fat + Math.Sin(ang) * 0.07 * k, y = (0.635 + 0.165 * t + Math.Sin(ang) * 0.02) * k * tall;
                    pts.Add(at + dir * rad + Up * y); rads.Add((0.021 + 0.004 * Math.Abs(Math.Cos(ang))) * k);
                }
                Tube(mb, Mat.Pottery, pts, rads, 7, false);
            }
            mb.Weights = old;
            Untrue(mb, mark, at, r, 0.035, 0.02);
        }

        /// A coiled basket with every coil modelled. tall: a store basket about 0.36 m high;
        /// otherwise a wide shallow one with two loop handles.
        public static void Basket(MeshBuilder mb, V3 at, double k, Rng r, bool tall = true)
        {
            double h = (tall ? r.Range(0.32, 0.4) : r.Range(0.17, 0.22)) * k, rb = (tall ? 0.15 : 0.19) * k, rt = (tall ? r.Range(0.2, 0.23) : r.Range(0.25, 0.29)) * k;
            double pitch = 0.021 * k; int coils = Math.Max(4, (int)Math.Round(h / pitch)); pitch = h / coils;
            var prof = new List<V2> { new V2(0, 0), new V2(rb * 0.6, 0), new V2(rb, 0.004) };
            double Rad(double y) => rb + (rt - rb) * Math.Pow(y / h, 0.75) + Math.Sin(Math.PI * y / h) * 0.012 * k;
            for (int c = 0; c < coils; c++)
            {
                double y = c * pitch;
                prof.Add(new V2(Rad(y) - 0.0035 * k, y + pitch * 0.08)); prof.Add(new V2(Rad(y + pitch / 2) + 0.0035 * k, y + pitch * 0.5)); prof.Add(new V2(Rad(y + pitch) - 0.0035 * k, y + pitch * 0.92));
            }
            // the bound rim, then the inside down to the floor
            prof.Add(new V2(rt + 0.012 * k, h + 0.006 * k)); prof.Add(new V2(rt + 0.006 * k, h + 0.02 * k)); prof.Add(new V2(rt - 0.012 * k, h + 0.014 * k));
            prof.Add(new V2(rt - 0.018 * k, h - 0.01 * k)); prof.Add(new V2(Rad(h * 0.5) - 0.02 * k, h * 0.5)); prof.Add(new V2(rb - 0.015 * k, 0.03 * k)); prof.Add(new V2(0, 0.03 * k));
            var mark = House.Mark(mb);
            mb.Lathe(Mat.Basket, at, prof, 30, r.Range(0, 6.28));
            if (!tall)
            {
                double a0 = r.Range(0, Math.PI);
                for (int s = 0; s < 2; s++)
                {
                    double a = a0 + s * Math.PI; var dir = new V3(Math.Cos(a), 0, Math.Sin(a)); var tan = new V3(-Math.Sin(a), 0, Math.Cos(a));
                    var pts = new List<V3>(); var rads = new List<double>();
                    for (int q = 0; q <= 8; q++) { double t = q / 8.0, ang = Math.PI * t; pts.Add(at + dir * (rt + 0.004 * k + Math.Sin(ang) * 0.02 * k) + tan * ((t - 0.5) * 0.15 * k) + Up * (h + 0.005 * k + Math.Sin(ang) * 0.06 * k)); rads.Add(0.008 * k); }
                    Tube(mb, Mat.Basket, pts, rads, 5, false);
                }
            }
            Untrue(mb, mark, at, r, 0.06, 0.04);
        }

        /// A shallow open bowl, about 0.38 m across at k = 1.
        public static void Bowl(MeshBuilder mb, V3 at, double k, Rng r)
        {
            var raw = new[] { (0.0, 0.0), (0.05, 0.0), (0.07, 0.012), (0.15, 0.05), (0.185, 0.078), (0.19, 0.086), (0.18, 0.084), (0.14, 0.054), (0.06, 0.02), (0.0, 0.016) };
            var prof = new List<V2>(); foreach (var (x, y) in raw) prof.Add(new V2(x * k, y * k));
            var mark = House.Mark(mb);
            mb.Lathe(Mat.Pottery, at, prof, 24, r.Range(0, 6.28));
            Untrue(mb, mark, at, r, 0.04, 0.02);
        }

        // ------------------------------------------------------------------ the stall
        /// Depth the stall needs, front to back, with its poles' lean.
        public const double StallDepth = 2.6;

        /// Shade stall: four crooked poles set in the ground with stones at their feet; one cloth tied
        /// to the pole tops by its corners, hanging in scallops between them and bellying in the
        /// middle, with a rolled hem; a table of three rough planks with a bowl; three baskets.
        /// The cloth is a single sheet (two-sided in the shader). No goods: the stall is empty.
        public static void Stall(MeshBuilder mb, V2 at, V2 face, Func<V2, double> ground, Rng r)
        {
            var f2 = face.Norm; var s2 = f2.Perp;
            double w = r.Range(2.7, 3.2), d = r.Range(2.1, 2.4), hFront = r.Range(1.95, 2.1), hBack = hFront + r.Range(0.25, 0.45);
            V3 G(double s, double t) { var p = at + s2 * s + f2 * t; return new V3(p.X, ground(p), p.Y); }
            var f = V3.Plan(f2, 0); var side = V3.Plan(s2, 0);
            var corners = new[] { (-w / 2, d / 2, hFront), (w / 2, d / 2, hFront), (w / 2, -d / 2, hBack), (-w / 2, -d / 2, hBack) };
            var tie = new V3[4];
            for (int i = 0; i < 4; i++)
            {
                var (s, t, h) = corners[i]; var g = G(s + r.Range(-0.08, 0.08), t + r.Range(-0.08, 0.08)); h += r.Range(-0.06, 0.06);
                var lean = side * (Math.Sign(s) * r.Range(0.03, 0.1)) + f * (Math.Sign(t) * r.Range(0.02, 0.09));
                var crook = side * r.Range(-0.035, 0.035) + f * r.Range(-0.035, 0.035);
                tie[i] = g + Up * h + lean;
                var pts = new List<V3> { g - Up * 0.25, g + Up * (h * 0.33) + lean * 0.3 + crook, g + Up * (h * 0.7) + lean * 0.72 - crook * 0.5, tie[i], tie[i] + Up * r.Range(0.1, 0.2) + lean * 0.08 };
                Tube(mb, Mat.Timber, pts, new List<double> { 0.036, 0.034, 0.03, 0.027, 0.024 }, 7);
                // the lashing, and stones wedged at the foot
                Tube(mb, Mat.Linen, new List<V3> { tie[i] - Up * 0.035, tie[i] + Up * 0.035 }, new List<double> { 0.036, 0.036 }, 7);
                for (int q = 0; q < 3; q++) { double a = r.Range(0, 6.28), rr = r.Range(0.07, 0.14); var p = new V2(g.X + Math.Cos(a) * rr, g.Z + Math.Sin(a) * rr); Rock(mb, new V3(p.X, ground(p), p.Y), r.Range(0.05, 0.1), r, 6, 4); }
            }
            // the cloth
            var centre = (tie[0] + tie[1] + tie[2] + tie[3]) * 0.25; var cl = new V3[4];
            for (int i = 0; i < 4; i++)
            {
                cl[i] = tie[i] + (centre - tie[i]).Norm * r.Range(0.1, 0.18) - Up * 0.02;
                Tube(mb, Mat.Linen, new List<V3> { cl[i], tie[i] }, new List<double> { 0.006, 0.006 }, 4, false);
            }
            int nu = 22, nv = 16; double sagE = r.Range(0.24, 0.32), sagC = r.Range(0.52, 0.66), ph = r.Range(0, 6.28);
            var grid = new V3[nu + 1, nv + 1];
            for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++)
                {
                    double u = (double)i / nu, v = (double)j / nv, a = Math.Pow(4 * u * (1 - u), 0.8), b = Math.Pow(4 * v * (1 - v), 0.8);
                    double uu = u + (0.5 - u) * 0.24 * b * (1 - a), vv = v + (0.5 - v) * 0.24 * a * (1 - b);
                    var front = cl[0] + (cl[1] - cl[0]) * uu; var back = cl[3] + (cl[2] - cl[3]) * uu; var p = front + (back - front) * vv;
                    double drop = sagE * (a + b - a * b) + (sagC - sagE) * a * b;
                    double wr = 0.012 * Math.Sin(u * 23 + v * 7 + ph) * a + 0.008 * Math.Sin(v * 31 - u * 11 + ph * 2) * b + 0.01 * Math.Sin((u + v) * 9 + ph * 3);
                    grid[i, j] = p - Up * (drop + wr);
                }
            for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++) House.QuadN(mb, Mat.Linen, grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1], Up);
            // the edge: a thin worn hem that wavers, and frayed threads hanging from it
            var hem = new List<V3>(); var hr = new List<double>();
            for (int i = 0; i <= nu; i++) hem.Add(grid[i, 0]);
            for (int j = 1; j <= nv; j++) hem.Add(grid[nu, j]);
            for (int i = nu - 1; i >= 0; i--) hem.Add(grid[i, nv]);
            for (int j = nv - 1; j >= 0; j--) hem.Add(grid[0, j]);
            for (int q = 0; q < hem.Count; q++) { hem[q] = hem[q] - Up * r.Range(0, 0.012); hr.Add(r.Range(0.004, 0.008)); }
            Tube(mb, Mat.Linen, hem, hr, 5, false);
            for (int q = 0; q < hem.Count - 1; q++)
            {
                int threads = r.Int(4);
                for (int t = 0; t < threads; t++)
                {
                    var p0 = V3Lerp(hem[q], hem[q + 1], r.Next()); double L = r.Range(0.02, 0.09) * (r.Chance(0.12) ? 2.2 : 1);
                    var sway = new V3(r.Range(-0.3, 0.3), 0, r.Range(-0.3, 0.3)) * L;
                    Tube(mb, Mat.Linen, new List<V3> { p0, p0 - Up * (L * 0.5) + sway * 0.3, p0 - Up * L + sway }, new List<double> { 0.0022, 0.0018, 0.0012 }, 3, false);
                }
            }

            // the table: three rough planks on battens, four splayed legs
            double tl = r.Range(1.25, 1.5), td = r.Range(0.56, 0.66), th = r.Range(0.6, 0.7), ts = -w * 0.14, tt = d * 0.05;
            var tc = G(ts, tt); double pd = td / 3;
            for (int q = 0; q < 3; q++)
            {
                var pc = tc + f * ((q - 1) * pd) + Up * (th + r.Range(-0.004, 0.004)) + side * r.Range(-0.03, 0.03);
                var skew = (side + f * r.Range(-0.012, 0.012)).Norm;
                mb.Box(Mat.Timber, pc, skew, Up, V3.Cross(skew, Up).Norm, tl / 2 * r.Range(0.95, 1.02), 0.019, pd / 2 - r.Range(0.003, 0.008));
            }
            foreach (var sgn in new[] { -1.0, 1.0 })
            {
                mb.Box(Mat.Timber, tc + side * (sgn * tl * 0.36) + Up * (th - 0.045), side, Up, f, 0.035, 0.026, td / 2 - 0.03);
                V3 top1 = tc + side * (sgn * tl * 0.36) + f * (td * 0.36) + Up * (th - 0.07), top2 = tc + side * (sgn * tl * 0.36) - f * (td * 0.36) + Up * (th - 0.07);
                var g1 = G(ts + sgn * (tl * 0.4), tt + td * 0.42); var g2 = G(ts + sgn * (tl * 0.4), tt - td * 0.42);
                Bar(mb, Mat.Timber, g1 - Up * 0.03, top1, 0.027); Bar(mb, Mat.Timber, g2 - Up * 0.03, top2, 0.027);
                Bar(mb, Mat.Timber, g1 + (top1 - g1) * 0.3, g2 + (top2 - g2) * 0.3, 0.018);
            }
            Bowl(mb, tc + side * (tl * r.Range(-0.25, 0.05)) + f * r.Range(-0.05, 0.05) + Up * (th + 0.021), r.Range(0.9, 1.1), r);
            Basket(mb, G(w * r.Range(0.2, 0.26), -d * 0.05), r.Range(1.15, 1.3), r);
            Basket(mb, G(w * r.Range(0.39, 0.44), d * r.Range(0.14, 0.22)), r.Range(1.0, 1.15), r);
            Basket(mb, G(-w * r.Range(0.3, 0.38), d * r.Range(0.36, 0.44)), r.Range(1.1, 1.25), r, tall: false);
        }
    }
}
