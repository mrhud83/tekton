// Sea stacks as true rock faces: a surface wrapped round the stack, not a height field (docs/LANDSCAPE.md).
using System;
using System.Collections.Generic;

namespace Tekton
{
    public sealed partial class Landscape
    {
        /// A sea stack keeps the outline its height field gives it, but its faces are built level by level
        /// round the summit, so the rock can do what a height field cannot: beds of uneven thickness that
        /// stand proud or weather back, joints that run a few beds and stop, scars where a slab has fallen
        /// with its rubble below, ledges, and a crown broken into teeth. Each stack has its own noise, bed
        /// thickness, dip and jointing, so no two are alike.
        Part seaPart;
        void BuildStack(Part part, Isle s)
        {
            bool near = (s.At - c).Len < 3200; int ns = near ? 120 : 64, nv = near ? 64 : 30, np = 110;
            var rk = new Rng(Rng.Hash($"stack|{seed}|{s.At.X:0}|{s.At.Y:0}"));
            double bedT = rk.Range(3.2, 7.5), dipX = rk.Range(-0.22, 0.22), dipY = rk.Range(-0.22, 0.22), jointW = rk.Range(7, 15), lean = rk.Range(-0.35, 0.35), o1 = rk.Range(0, 50), o2 = rk.Range(0, 50);
            // the summit: the rays start there
            V2 top = s.At; double H = 0;
            for (int j = -12; j <= 12; j++) for (int i = -12; i <= 12; i++) { var p = s.At + new V2(i * s.R * s.Long / 12, j * s.R / 12); double h = IsleHeight(s, p); if (h > H) { H = h; top = p; } }
            if (H < 8) return;
            double reach = s.R * s.Long * 1.5 + (top - s.At).Len;
            // each ray's profile of height, and the crown's teeth: some rays stand, some are bitten down
            var prof = new double[2 * ns][];
            for (int i = 0; i < 2 * ns; i++)
            {
                double a = Math.PI * i / ns; var dir = new V2(Math.Cos(a), Math.Sin(a)); prof[i] = new double[np + 1];
                double tooth = 0.72 + 0.5 * s.N.At(o1 + 2.6 * Math.Cos(a), 2.6 * Math.Sin(a)) * (0.6 + 0.8 * s.N.At(o2 + 7 * Math.Cos(a), 7 * Math.Sin(a)));
                for (int k = 0; k <= np; k++)
                {
                    double t = reach * k / np, h = IsleHeight(s, top + dir * t);
                    prof[i][k] = h > 0.55 * H ? 0.55 * H + (h - 0.55 * H) * Math.Min(1.12, tooth + 0.5 * S(0.3 * s.R, 0, t)) : h;
                }
            }
            double Radius(int ray, double y)
            {
                var pr = prof[ray];
                for (int k = np; k > 0; k--) if (pr[k - 1] >= y) { double f = pr[k - 1] - pr[k] < 1e-6 ? 0 : (pr[k - 1] - y) / (pr[k - 1] - pr[k]); return reach * (k - 1 + Math.Min(1, f)) / np; }
                return 0;
            }
            double Hash(double f, double salt) => s.N.At(f * 0.731 + salt, salt * 1.37 + 0.5);
            int i0 = part.P.Count; var pos = new V3[(nv + 1) * ns]; var wgt = new V3[(nv + 1) * ns];
            double y0 = -6, yTop = H * 1.1;
            for (int k = 0; k <= nv; k++)
            {
                double y = y0 + (yTop - y0) * Math.Pow((double)k / nv, 0.92);
                for (int i = 0; i < ns; i++)
                {
                    int ray = (2 * i + (k % 2)) % (2 * ns); double a = Math.PI * ray / ns; var dir = new V2(Math.Cos(a), Math.Sin(a));
                    double r = Radius(ray, y), rUp = Radius(ray, y + 3), yy = y;
                    if (r <= 0) { yy = prof[ray][0]; for (int q = 1; q <= np && prof[ray][q] > yy; q++) yy = prof[ray][q]; yy = Math.Min(y, yy); r = Radius(ray, yy - 0.01); rUp = r; }
                    double wall = S(0.5, 2.2, 3 / Math.Max(0.05, r - rUp));   // 1 where the face is steep
                    var p = top + dir * r; double arc = a * s.R;
                    // beds: uneven in thickness, dipping across the stack; hard ones stand proud, soft ones weather back
                    double t = (yy + dipX * (p.X - s.At.X) + dipY * (p.Y - s.At.Y)) / bedT + 1.3 * s.N.At(p.X / 60 + o1, p.Y / 60), bf = Math.Floor(t), bu = t - bf;
                    double thick = 1 + Math.Floor(3 * Hash(bf, 3.1) * Hash(bf, 9.7) * 2);   // some beds are one course, some a massive band of several
                    double band = Math.Floor(bf / thick), hardness = Hash(band, 17.3), bandU = (bf - band * thick + bu) / thick;
                    double disp = -2.6 * (1 - hardness) * (1 - hardness) - 0.9 * S(0.16, 0, bandU) * (0.4 + Hash(band, 5.5));   // the parting between beds is a dark notch
                    // joints: near-vertical cracks that lean, run through a band or two and step sideways at the next
                    double shift = 40 * Hash(Math.Floor(band / 2), 23.9), jx = (arc + lean * yy) / jointW + shift, jn = 1 - Math.Abs(2 * s.N.At(jx, 3.7 + 0.13 * band) - 1);
                    disp -= 2.4 * S(0.86, 0.99, jn) * (0.5 + hardness);
                    // blocks standing out and hollows between, a few metres across
                    disp += 2.2 * (s.N.At3(p.X / 11, yy / 7, p.Y / 11) - 0.5) + 0.9 * (s.N.At3(p.X / 4.2 + 9, yy / 3.1, p.Y / 4.2) - 0.5);
                    // a scar where a slab has come away, sharp-edged, and its rubble heaped at the foot
                    double scar = S(0.64, 0.70, s.N.At(o2 + arc / 34, yy / 46 + 2));
                    disp -= 4.2 * scar * S(0.08, 0.2, yy / H);
                    disp += 5 * S(0.6, 0.7, s.N.At(o2 + arc / 34, 2 + 0.1)) * S(9, 0, yy) * (0.4 + 0.6 * s.N.At(p.X / 6, p.Y / 6));
                    r = Math.Max(0, r + disp * wall * S(0, 5, r) * S(-4, 3, yy));
                    p = top + dir * r;
                    pos[k * ns + i] = new V3(p.X, Sea + yy, p.Y);
                    // streaking: pale where birds have sat above and the salt dries, dark where water runs from a ledge
                    double sn = s.N.At(arc / 5.5 + o1, yy / 85 + 0.2 * band), pale = S(0.66, 0.85, sn) * S(0.35, 0.8, yy / H), dark = S(0.36, 0.2, sn) + 0.5 * scar;
                    double tone = Math.Max(0.02, Math.Min(0.98, 0.5 + 0.45 * pale - 0.4 * dark + 0.16 * (hardness - 0.5) - 0.3 * S(5, 0.5, yy)));   // and the dark wet band the tide leaves
                    wgt[k * ns + i] = new V3(1, 0, tone);
                }
            }
            // foam only here, where rock stands in the swell: a torn collar at the waterline, wider on the weather side
            if (near)
            {
                var sp = seaPart; int f0 = sp.P.Count, k0 = 0; while (k0 < nv && pos[k0 * ns].Y < Sea + 0.3) k0++;
                for (int i = 0; i < ns; i++)
                {
                    var q = pos[k0 * ns + i]; var pl = new V2(q.X, q.Z); var dir = (pl - top).Norm; double a = Math.Atan2(dir.Y, dir.X);
                    double wide = (3 + 9 * s.N.At(o1 + 3 * Math.Cos(a), 3 * Math.Sin(a)) * (0.6 + 0.8 * s.N.At(o2 + 11 * Math.Cos(a), 11 * Math.Sin(a)))) * (1 + 0.6 * (dir.X * windX + dir.Y * windY));
                    foreach (var (off, f) in new[] { (-2.5, 0.85), (wide * 0.35, 0.6), (wide, 0.0) }) { var e = pl + dir * off; sp.P.Add(new V3(e.X, Sea + 0.1, e.Y)); sp.N.Add(new V3(0, 1, 0)); sp.UV.Add(e); sp.W.Add(new V3(f, 0, 0)); }
                }
                int t0 = sp.Tri.Count;
                for (int i = 0; i < ns; i++) for (int m = 0; m < 2; m++) { int q = f0 + 3 * i + m, q2 = f0 + 3 * ((i + 1) % ns) + m; sp.Tri.Add(q); sp.Tri.Add(q2); sp.Tri.Add(q2 + 1); sp.Tri.Add(q); sp.Tri.Add(q2 + 1); sp.Tri.Add(q + 1); }
                FixWinding(sp, t0);
            }
            // normals from the surface itself
            var nrm = new V3[pos.Length]; var tris = new List<int>();
            for (int k = 0; k < nv; k++) for (int i = 0; i < ns; i++)
                {
                    int i2 = (i + 1) % ns, q = k * ns + i, q2 = k * ns + i2, u = q + ns, u2 = q2 + ns;
                    if (k % 2 == 0) { tris.Add(q); tris.Add(u); tris.Add(q2); tris.Add(q2); tris.Add(u); tris.Add(u2); }
                    else { tris.Add(q); tris.Add(u2); tris.Add(q2); tris.Add(q); tris.Add(u); tris.Add(u2); }
                }
            for (int t = 0; t < tris.Count; t += 3)
            {
                var a = pos[tris[t]]; var g = V3.Cross(pos[tris[t + 1]] - a, pos[tris[t + 2]] - a);
                var outw = new V3(a.X - top.X, 0.4 * s.R, a.Z - top.Y); if (g.X * outw.X + g.Y * outw.Y + g.Z * outw.Z < 0) { g = g * -1; int x = tris[t + 1]; tris[t + 1] = tris[t + 2]; tris[t + 2] = x; }
                nrm[tris[t]] += g; nrm[tris[t + 1]] += g; nrm[tris[t + 2]] += g;
            }
            for (int q = 0; q < pos.Length; q++)
            {
                var n = nrm[q].Len > 1e-9 ? nrm[q].Norm : new V3(0, 1, 0);
                // grass and thrift where the rock lies back: ledges and the top
                double flat = S(0.62, 0.86, n.Y) * S(3, 9, pos[q].Y - Sea) * S(0.3, 0.6, s.N.At(pos[q].X / 19 + o2, pos[q].Z / 19));
                part.P.Add(pos[q]); part.N.Add(n); part.UV.Add(new V2(pos[q].X, pos[q].Z)); part.W.Add(new V3(1 - 0.8 * flat, 0, flat > 0.4 ? 0.8 : wgt[q].Z));
            }
            foreach (var t in tris) part.Tri.Add(i0 + t);
        }
    }
}
