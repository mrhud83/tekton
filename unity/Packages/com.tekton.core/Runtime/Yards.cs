// What people leave round the houses further off, so the middle distance is lived in and never an empty plain:
// hayricks, split wood stacked by the wall, wattle fences with gaps, drying poles. Each house keeps its own few
// things, set by its door and kept off the lanes. No buildings: only what a household would pile up or knock together.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public static class Yards
    {
        static readonly V3 Up = new V3(0, 1, 0);

        public static int Build(MeshBuilder mb, ulong seed, GroundField gf, List<(V3 at, V3 outward, double width, string id)> doors, Func<V2, double, bool> free)
        {
            int made = 0; var taken = new List<(V2 p, double r)>(); var saved = mb.Weights;
            bool Take(V2 p, double rad) { if (!free(p, rad)) return false; foreach (var q in taken) if ((q.p - p).Len < q.r + rad) return false; taken.Add((p, rad)); return true; }
            foreach (var d in doors)
            {
                var r = Rng.For("yard:" + d.id, seed, Purpose.Props, 5); var door = new V2(d.at.X, d.at.Z); var o = new V2(d.outward.X, d.outward.Z).Norm; var along = o.Perp;
                taken.Add((door + o * 1.5, 1.2));
                if (r.Chance(0.4))
                    for (int t = 0; t < 6; t++) { double rad = r.Range(0.8, 1.5); var p = door + o * r.Range(3, 9) + along * r.Range(-7, 7); if (!Take(p, rad + 0.4)) continue; Rick(mb, gf, p, rad, r); made++; break; }
                if (r.Chance(0.55))
                    for (int t = 0; t < 4; t++) { double sd = r.Chance(0.5) ? 1 : -1, len = r.Range(1.2, 2.6); var p = door + along * (sd * (d.width / 2 + 0.7 + len / 2 + r.Range(0, 1.6))) + o * 0.32; if (!free(p + o * 0.5, 0.35)) continue; taken.Add((p, len / 2)); Wood(mb, gf, p, along, o, len, r); made++; break; }
                if (r.Chance(0.6)) { Fence(mb, gf, door, o, along, r, free); made++; }
                if (r.Chance(0.2)) { var p = door + o * r.Range(2.5, 6) + along * r.Range(-5, 5); if (Take(p, 1.3)) { Poles(mb, gf, p, (along + o * r.Range(-0.8, 0.8)).Norm, r); made++; } }
            }
            mb.Weights = saved; return made;
        }

        /// A hayrick: straw heaped round a pole, slumped to one side, wider at the shoulder than at the foot.
        static void Rick(MeshBuilder mb, GroundField gf, V2 c, double rad, Rng r)
        {
            const int Nu = 18, Nv = 9; double h = rad * r.Range(1.5, 2.1), y0 = gf.Height(c) - 0.12, tone = r.Next(); var lean = new V2(r.Range(-0.2, 0.2), r.Range(-0.2, 0.2)) * rad; var nz = new ValueNoise(r.NextU()); var g = new V3[Nv + 1, Nu];
            for (int j = 0; j <= Nv; j++) for (int i = 0; i < Nu; i++)
                {
                    double t = j / (double)Nv, a = i * 2 * Math.PI / Nu, prof = t < 0.35 ? 0.84 + 0.16 * Math.Sin(t / 0.35 * Math.PI / 2) : Math.Pow(Math.Max(0, 1 - (t - 0.35) / 0.65), 0.72);
                    double k = rad * prof * (0.86 + 0.28 * nz.At3(Math.Cos(a) * 1.7 + 9, Math.Sin(a) * 1.7 + 9, t * 3)); var p = c + lean * (t * t) + new V2(Math.Cos(a), Math.Sin(a)) * k; g[j, i] = V3.Plan(p, y0 + h * t);
                }
            var part = mb.Of(Mat.Thatch); int i0 = part.P.Count;
            for (int j = 0; j <= Nv; j++) for (int i = 0; i < Nu; i++)
                {
                    var n = V3.Cross(g[Math.Min(Nv, j + 1), i] - g[Math.Max(0, j - 1), i], g[j, (i + 1) % Nu] - g[j, (i + Nu - 1) % Nu]); if (n.Len < 1e-7) n = Up; n = n.Norm; var outw = g[j, i] - V3.Plan(c + lean * 0.5, y0 + h * 0.3); if (V3.Dot(n, outw) < 0) n = n * -1;
                    part.P.Add(g[j, i]); part.N.Add(n); part.UV.Add(new V2(i * 2 * Math.PI / Nu * rad, j / (double)Nv * h * 1.3)); part.W.Add(new V3(0.5, j == 0 ? 0.8 : 0.1, tone));
                }
            for (int j = 0; j < Nv; j++) for (int i = 0; i < Nu; i++)
                {
                    int a = i0 + j * Nu + i, b = i0 + j * Nu + (i + 1) % Nu; Face(part, a, b, b + Nu); Face(part, a, b + Nu, a + Nu);
                }
            Props.Bar(mb, Mat.Timber, V3.Plan(c + lean * 0.8, y0 + h * 0.8), V3.Plan(c + lean * 1.1, y0 + h + r.Range(0.2, 0.5)), 0.03);
            for (int q = 0; q < 260; q++)
            {
                int j = r.Int(Nv), i = r.Int(Nu); var p = g[j, i] + (g[j + 1, (i + 1) % Nu] - g[j, i]) * r.Next(); var n = (p - V3.Plan(c, p.Y)); n = n.Len < 1e-3 ? Up : n.Norm;
                var dir = (n * r.Range(0.15, 0.7) - Up + new V3(r.Range(-0.5, 0.5), 0, r.Range(-0.5, 0.5))).Norm; Trees.Blade(part, p, dir, n, r.Range(0.12, 0.35), r.Range(0.012, 0.022), new V3(r.Next(), 0.2, tone));
            }
        }
        static void Face(Part p, int a, int b, int c)
        {
            var g = V3.Cross(p.P[b] - p.P[a], p.P[c] - p.P[a]); if (g.Len < 1e-8) return; p.Tri.Add(a); if (V3.Dot(g, p.N[a] + p.N[b] + p.N[c]) >= 0) { p.Tri.Add(b); p.Tri.Add(c); } else { p.Tri.Add(c); p.Tri.Add(b); }
        }

        static void Wood(MeshBuilder mb, GroundField gf, V2 c, V2 along, V2 o, double len, Rng r)
        {
            mb.Weights = p => new V3(0, 0.3, 0.95);
            double y0 = gf.Height(c); int rows = 4 + r.Int(5);
            for (int j = 0; j < rows; j++) for (double u = -len / 2 + (j % 2) * 0.06; u < len / 2 * (1 - 0.05 * j) - r.Range(0, 0.3); u += r.Range(0.1, 0.17))
                {
                    var p = c + along * u; double y = y0 + 0.05 + j * 0.115 + r.Range(-0.02, 0.02), l = r.Range(0.17, 0.26); var tw = along * r.Range(-0.04, 0.04);
                    Props.Bar(mb, Mat.Timber, V3.Plan(p - o * l + tw, y), V3.Plan(p + o * l - tw, y + r.Range(-0.02, 0.02)), r.Range(0.042, 0.065));
                }
        }

        /// A wattle fence round part of the yard: it starts by the wall, wanders, sags, and has gone in places.
        static void Fence(MeshBuilder mb, GroundField gf, V2 door, V2 o, V2 along, Rng r, Func<V2, double, bool> free)
        {
            mb.Weights = p => new V3(0, 0.4, 0.4);
            double sd = r.Chance(0.5) ? 1 : -1, wide = r.Range(4, 9), deep = r.Range(3, 7); var line = new List<V2>();
            V2 a = door + along * (sd * 1.6) + o * 0.6, b = a + o * deep + along * r.Range(-0.8, 0.8), e = b + along * (sd * wide) + o * r.Range(-1.4, 1.4), f = e - o * (deep * r.Range(0.4, 0.95)) + along * r.Range(-0.6, 0.6);
            foreach (var (p, q) in new[] { (a, b), (b, e), (e, f) }) { int n = Math.Max(1, (int)((q - p).Len / 0.62)); for (int i = 0; i < n; i++) line.Add(V2.Lerp(p, q, i / (double)n) + new V2(r.Range(-0.09, 0.09), r.Range(-0.09, 0.09))); }
            V3? was = null; double hWas = 0; int gone = 0;
            foreach (var p in line)
            {
                if (gone == 0 && r.Chance(0.07)) gone = 1 + r.Int(3);
                if (gone > 0 || !free(p, 0.25)) { if (gone > 0) gone--; was = null; continue; }
                double h = r.Range(0.75, 1.1); var foot = V3.Plan(p, gf.Height(p) - 0.15); var top = foot + Up * (h + 0.15) + new V3(r.Range(-0.1, 0.1), 0, r.Range(-0.1, 0.1)); Props.Bar(mb, Mat.Timber, foot, top, r.Range(0.022, 0.034));
                if (was is V3 w) for (double y = 0.2; y < Math.Min(h, hWas) - 0.03; y += r.Range(0.1, 0.17)) Props.Bar(mb, Mat.Timber, w + Up * (y + 0.15 + r.Range(-0.03, 0.03)), foot + Up * (y + 0.15 + r.Range(-0.03, 0.03)), r.Range(0.012, 0.02));
                was = foot; hWas = h;
            }
        }

        static void Poles(MeshBuilder mb, GroundField gf, V2 c, V2 along, Rng r)
        {
            mb.Weights = p => new V3(0, 0.2, 0.3); var tops = new List<V3>(); double half = r.Range(0.9, 1.5);
            for (int i = 0; i < 2; i++) { var p = c + along * ((i * 2 - 1) * half); double y = gf.Height(p), h = r.Range(1.5, 1.9); var q = along.Perp * 0.45; var top = V3.Plan(p, y + h); foreach (var s in new[] { -1.0, 1.0 }) Props.Bar(mb, Mat.Timber, V3.Plan(p + q * s, y - 0.1), top + Up * 0.12 - V3.Plan(q * (s * 0.12), 0), 0.028); tops.Add(top); }
            Props.Bar(mb, Mat.Timber, tops[0], tops[1], 0.024);
        }
    }
}
