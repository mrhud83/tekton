// Worked land by the doors: small kitchen plots, as if their keepers had just stepped away. Each is a handful
// of dug ridges of dark soil beside a door, off the worn track and clear of every door's way: rows of cabbages,
// leeks, beans on leaning poles, a row left newly dug; dark stones turned out of the soil along one edge.
// Nothing here is a building. Rows are hand-dug: unequal, a little bent, never ruled.
// Deterministic from the door's building id and the seed. Materials: ground (dug soil), herb, broadleaf, bark.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public static class Plots
    {
        static readonly V3 Up = new V3(0, 1, 0);

        /// Returns the ground each plot takes (centre, radius) so that grass, trees and stones keep out of it.
        public static List<(V2 at, double radius)> Build(MeshBuilder mb, ulong seed, GroundField gf, V2 about, double reach, int most,
            List<(V3 at, V3 outward, double width, string id)> doors, Func<V2, bool> free)
        {
            var made = new List<(V2, double)>(); int n = 0;
            foreach (var d in doors)
            {
                if (made.Count >= most) break;
                var door = new V2(d.at.X, d.at.Z); var o = new V2(d.outward.X, d.outward.Z).Norm; n++;
                if ((door - about).Len > reach) continue;
                var r = Rng.For("plot:" + d.id, seed, Purpose.Vegetation, n);
                if (!r.Chance(0.75)) continue;
                int first = r.Chance(0.5) ? 1 : -1; bool done = false;
                foreach (int sd in new[] { first, -first })
                {
                    if (done) break;
                    var along = o.Perp * sd; int rows = 3 + r.Int(4); double len = r.Range(3.2, 5.6), gap = r.Range(0.5, 0.62);
                    var org = door + along * (d.width / 2 + r.Range(1.5, 2.4)) + o * r.Range(1.1, 1.9);
                    bool ok = true;
                    for (int i = 0; i <= 4 && ok; i++) for (int j = 0; j <= 3 && ok; j++) { var p = org + along * (len * i / 4.0) + o * ((rows - 1) * gap * j / 3.0); if (!free(p)) ok = false; }
                    foreach (var m in made) if ((m.Item1 - (org + along * (len / 2))).Len < m.Item2 + len / 2 + 1) ok = false;
                    if (!ok) continue;
                    Plot(mb, gf, org, along, o, rows, len, gap, r);
                    var c = org + along * (len / 2) + o * ((rows - 1) * gap / 2);
                    made.Add((c, Math.Max(len, rows * gap) / 2 + 0.5)); done = true;
                }
            }
            return made;
        }

        static void Plot(MeshBuilder mb, GroundField gf, V2 org, V2 along, V2 across, int rows, double len, double gap, Rng r)
        {
            var soil = mb.Of(Mat.Ground); var herb = mb.Of(Overgrowth.Herb); var leaf = mb.Of(Trees.Broadleaf);
            var nz = new ValueNoise(r.NextU()); double bend = r.Range(-0.25, 0.25), ph = r.Range(0, 6.28);
            int beanRow = r.Chance(0.6) ? r.Int(rows) : -1;
            for (int j = 0; j < rows; j++)
            {
                double u0 = r.Range(0, 0.6), u1 = len - r.Range(0, 0.9), v = j * gap + r.Range(-0.05, 0.05); int crop = j == beanRow ? 2 : r.Int(4);   // 0 cabbage, 1 leek, 2 beans, 3 newly dug
                V2 At(double u) => org + along * u + across * (v + bend * u * u / len + 0.07 * Math.Sin(u * 1.3 + ph + j));
                // the ridge: a low rounded bank of dug soil, lumpy, slumped at its ends
                int steps = Math.Max(2, (int)((u1 - u0) / 0.22)); double[] xs = { -0.27, -0.13, 0, 0.13, 0.27 }; double[] hs = { -0.02, 0.09, 0.13, 0.09, -0.02 };
                int i0 = soil.P.Count;
                for (int i = 0; i <= steps; i++)
                {
                    double u = u0 + (u1 - u0) * i / steps, end = Math.Min(1, Math.Min(i, steps - i) / 2.0); var c = At(u);
                    for (int k = 0; k < 5; k++)
                    {
                        var p = c + across * (xs[k] * (1 + 0.3 * (nz.At(u * 2.1, j * 3.3 + k) - 0.5)));
                        double h = hs[k] * (0.35 + 0.65 * end) * (0.75 + 0.5 * nz.At(u * 3.7 + 9, j * 5.1 + k * 0.7)) + (k > 0 && k < 4 ? 0.025 * (nz.At(p.X * 9, p.Y * 9) - 0.5) : 0);
                        soil.P.Add(new V3(p.X, gf.Height(p) + h, p.Y)); soil.N.Add((new V3(across.X, 0, across.Y) * (xs[k] * 2.2) + Up).Norm); soil.UV.Add(p); soil.W.Add(new V3(0.95, 0.05, 0.34));
                    }
                }
                for (int i = 0; i < steps; i++) for (int k = 0; k < 4; k++)
                    {
                        int a = i0 + i * 5 + k, b = a + 1, c2 = a + 5, e = c2 + 1;
                        var nn = V3.Cross(soil.P[b] - soil.P[a], soil.P[c2] - soil.P[a]);
                        if (nn.Y >= 0) { soil.Tri.Add(a); soil.Tri.Add(b); soil.Tri.Add(e); soil.Tri.Add(a); soil.Tri.Add(e); soil.Tri.Add(c2); }
                        else { soil.Tri.Add(a); soil.Tri.Add(e); soil.Tri.Add(b); soil.Tri.Add(a); soil.Tri.Add(c2); soil.Tri.Add(e); }
                    }
                V3 Top(double u, double lift = 0) { var p = At(u); return new V3(p.X, gf.Height(p) + 0.1 + lift, p.Y); }
                if (crop == 0)
                    for (double u = u0 + 0.3; u < u1 - 0.2; u += r.Range(0.4, 0.55))
                    {
                        if (r.Chance(0.12)) continue;                                    // one was pulled for the pot
                        var c = Top(u + r.Range(-0.05, 0.05)); double sz = r.Range(0.13, 0.22), a0 = r.Range(0, 6.28); int nl = 12 + r.Int(6);
                        for (int q = 0; q < nl; q++)
                        {
                            double t = (double)q / nl, a = a0 + q * 2.4, lift = 0.15 + 1.2 * t;        // outer leaves lie out, inner ones stand and cup
                            var dir = (new V3(Math.Cos(a), 0, Math.Sin(a)) + Up * lift).Norm; var side = V3.Cross(dir, Up).Norm;
                            Trees.Blade(herb, c - dir * (sz * 0.2), dir, side, sz * (1.15 - 0.5 * t), sz * (1.1 - 0.4 * t), new V3(r.Next(), 0.25 * r.Next() * (1 - t), 0.92));
                        }
                    }
                else if (crop == 1)
                    for (double u = u0 + 0.2; u < u1 - 0.15; u += r.Range(0.16, 0.26))
                    {
                        var c = Top(u); double hgt = r.Range(0.28, 0.46), a0 = r.Range(0, 3.14);
                        for (int q = 0; q < 5; q++)
                        {
                            double a = a0 + (q % 2) * 3.14 + r.Range(-0.4, 0.4); var dir = (Up + new V3(Math.Cos(a), 0, Math.Sin(a)) * (0.12 + 0.2 * q)).Norm;
                            Trees.Blade(herb, c, dir, V3.Cross(dir, new V3(Math.Sin(a), 0.1, -Math.Cos(a))).Norm, hgt * (1 - 0.1 * q), 0.022, new V3(r.Next(), 0.15 * r.Next(), 0.45));
                        }
                    }
                else if (crop == 2)
                {
                    // beans on poles: cut saplings leaning in pairs to a tie, no two the same height or angle
                    var ax = new V3(across.X, 0, across.Y);
                    for (double u = u0 + 0.35; u < u1 - 0.3; u += r.Range(0.7, 1.0))
                        foreach (int sg in new[] { -1, 1 })
                        {
                            var foot = Top(u + r.Range(-0.08, 0.08), -0.25) + ax * (sg * r.Range(0.2, 0.3)); double hgt = r.Range(1.6, 2.1);
                            var top = foot + Up * hgt - ax * (sg * r.Range(0.22, 0.36)) + new V3(r.Range(-0.1, 0.1), 0, r.Range(-0.1, 0.1));
                            var mid = (foot + top) * 0.5 + new V3(r.Range(-0.04, 0.04), 0, r.Range(-0.04, 0.04));
                            Props.Tube(mb, Mat.Bark, new List<V3> { foot, mid, top }, new List<double> { 0.016, 0.013, 0.008 }, 5);
                            int nl = 26 + r.Int(22); double reachUp = r.Range(0.55, 0.95);                         // the vine has climbed part of the way
                            for (int q = 0; q < nl; q++)
                            {
                                double t = 0.12 + reachUp * r.Next() * 0.9; var p = foot + (top - foot) * t; double a = r.Range(0, 6.28);
                                var dir = (new V3(Math.Cos(a), r.Range(-0.5, 0.2), Math.Sin(a))).Norm;
                                Trees.FigLeaf(leaf, p + dir * 0.02, dir, V3.Cross(dir, Up).Norm, r.Range(0.05, 0.085), r.Range(0.06, 0.09), new V3(r.Next(), 0.3 * r.Next(), 0.95));
                            }
                        }
                }
            }
            // the stones the spade turned up, thrown to one edge
            for (double u = r.Range(0, 0.5); u < len; u += r.Range(0.25, 0.7))
            {
                if (nz.At(u * 0.9, 77) < 0.4) continue;
                var p = org + along * u - across * r.Range(0.45, 0.75); Props.Rock(mb, new V3(p.X, gf.Height(p) + 0.01, p.Y), r.Range(0.07, 0.2), r, 7, 4);
            }
        }
    }
}
