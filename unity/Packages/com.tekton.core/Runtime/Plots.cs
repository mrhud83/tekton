// Worked land by the doors: small kitchen plots, as if their keepers had just stepped away. Each is a handful
// of dug ridges of dark soil beside a door, off the worn track and clear of every door's way: rows of cabbages,
// leeks, beans on leaning poles, a row left newly dug; dark stones turned out of the soil along one edge.
// What stands in a yard follows the house's calling (Callings.cs): hay on a rack and a bigger plot at a farmer's,
// straw hives at the beekeeper's, nets over a rail at a fisher's, withies and baskets at the basketmaker's,
// stone-edged beds and beans at the gardener's. Other houses keep at most a small plot.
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
            List<(V3 at, V3 outward, double width, string id)> doors, Func<V2, bool> free, Func<string, string> calling = null)
        {
            var made = new List<(V2, double)>(); int n = 0;
            foreach (var d in doors)
            {
                if (made.Count >= most) break;
                var door = new V2(d.at.X, d.at.Z); var o = new V2(d.outward.X, d.outward.Z).Norm; n++;
                if ((door - about).Len > reach) continue;
                var r = Rng.For("plot:" + d.id, seed, Purpose.Vegetation, n);
                string call = calling?.Invoke(d.id) ?? "";
                bool grows = call == "farmer" || call == "gardener", wantsPlot = grows || (call == "" ? r.Chance(0.75) : call != "beekeeper" && call != "fisher" && call != "basketmaker" && r.Chance(0.35));
                int first = r.Chance(0.5) ? 1 : -1; bool done = !wantsPlot;
                // the thing of the calling stands on the door's other side from the plot
                if (call == "farmer" || call == "beekeeper" || call == "fisher" || call == "basketmaker")
                    foreach (int sd in new[] { -first, first })
                    {
                        var along = o.Perp * sd; var c = door + along * (d.width / 2 + r.Range(1.7, 2.6)) + o * r.Range(1.0, 1.7); bool ok = true;
                        for (int i = -2; i <= 2 && ok; i++) if (!free(c + along * (i * 0.6)) || !free(c + along * (i * 0.6) + o * 0.6)) ok = false;
                        foreach (var m in made) if ((m.Item1 - c).Len < m.Item2 + 1.6) ok = false;
                        if (!ok) continue;
                        if (call == "beekeeper") Hives(mb, gf, c, along, r); else if (call == "basketmaker") Withies(mb, gf, c, along, o, r); else Rail(mb, gf, c, along, r, call == "farmer");
                        made.Add((c, 1.6)); first = -sd; break;
                    }
                foreach (int sd in new[] { first, -first })
                {
                    if (done) break;
                    var along = o.Perp * sd; int rows = (grows ? 4 : 3) + r.Int(4); double len = r.Range(3.2, 5.6), gap = r.Range(0.5, 0.62);
                    var org = door + along * (d.width / 2 + r.Range(1.5, 2.4)) + o * r.Range(1.1, 1.9);
                    bool ok = true;
                    for (int i = 0; i <= 4 && ok; i++) for (int j = 0; j <= 3 && ok; j++) { var p = org + along * (len * i / 4.0) + o * ((rows - 1) * gap * j / 3.0); if (!free(p)) ok = false; }
                    foreach (var m in made) if ((m.Item1 - (org + along * (len / 2))).Len < m.Item2 + len / 2 + 1) ok = false;
                    if (!ok) continue;
                    Plot(mb, gf, org, along, o, rows, len, gap, r, call == "gardener");
                    var c = org + along * (len / 2) + o * ((rows - 1) * gap / 2);
                    made.Add((c, Math.Max(len, rows * gap) / 2 + 0.5)); done = true;
                }
            }
            return made;
        }

        static void Plot(MeshBuilder mb, GroundField gf, V2 org, V2 along, V2 across, int rows, double len, double gap, Rng r, bool garden = false)
        {
            var soil = mb.Of(Mat.Ground); var herb = mb.Of(Overgrowth.Herb); var leaf = mb.Of(Trees.Broadleaf);
            var nz = new ValueNoise(r.NextU()); double bend = r.Range(-0.25, 0.25), ph = r.Range(0, 6.28);
            int beanRow = garden || r.Chance(0.6) ? r.Int(rows) : -1;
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
                if (!garden && nz.At(u * 0.9, 77) < 0.4) continue;      // a gardener sets them as an edge
                var p = org + along * u - across * r.Range(0.45, 0.75); Props.Rock(mb, new V3(p.X, gf.Height(p) + 0.01, p.Y), r.Range(0.07, 0.2), r, 7, 4);
            }
        }

        static V3 On(GroundField gf, V2 p, double lift = 0) => new V3(p.X, gf.Height(p) + lift, p.Y);

        /// Two cut posts and a pole between them, none of it straight. A farmer's holds hay laid over to dry;
        /// a fisher's holds a net, hung in folds, its foot gathered on the ground.
        static void Rail(MeshBuilder mb, GroundField gf, V2 c, V2 along, Rng r, bool hay)
        {
            double half = r.Range(1.0, 1.5), h = hay ? r.Range(1.15, 1.4) : r.Range(1.5, 1.8); var a3 = new V3(along.X, 0, along.Y); var side = new V3(-along.Y, 0, along.X);
            var ends = new V3[2];
            for (int e = 0; e < 2; e++)
            {
                var foot = On(gf, c + along * ((e * 2 - 1) * half), -0.3); var top = foot + Up * (h + 0.3 + r.Range(0, 0.18)) + new V3(r.Range(-0.09, 0.09), 0, r.Range(-0.09, 0.09));
                Props.Tube(mb, Mat.Timber, new List<V3> { foot, (foot + top) * 0.5 + side * r.Range(-0.03, 0.03), top }, new List<double> { 0.05, 0.045, 0.036 }, 7);
                ends[e] = foot + (top - foot) * ((h + 0.3) / (top - foot).Len) - a3 * ((e * 2 - 1) * -0.18);
            }
            var mid = (ends[0] + ends[1]) * 0.5 - Up * r.Range(0.02, 0.06) + side * r.Range(-0.04, 0.04);
            Props.Tube(mb, Mat.Timber, new List<V3> { ends[0], mid, ends[1] }, new List<double> { 0.03, 0.027, 0.022 }, 6);
            V3 OnRail(double t) => t < 0.5 ? ends[0] + (mid - ends[0]) * (t * 2) : mid + (ends[1] - mid) * (t * 2 - 1);
            if (hay)
            {
                var part = mb.Of(Mat.Thatch); int n = 900 + r.Int(400); double u0 = r.Range(0.04, 0.2), u1 = r.Range(0.8, 0.97);     // the rack is not quite full
                for (int q = 0; q < n; q++)
                {
                    double t = u0 + (u1 - u0) * r.Next(), sg = r.Chance(0.5) ? 1 : -1, len = r.Range(0.3, 0.75) * (0.6 + 0.4 * Math.Sin(Math.PI * (t - u0) / (u1 - u0)));
                    var p = OnRail(t) + Up * r.Range(0.01, 0.09) + side * (sg * r.Range(0, 0.07));
                    var dir = (side * (sg * r.Range(0.25, 0.9)) - Up + a3 * r.Range(-0.3, 0.3)).Norm;
                    Trees.Blade(part, p, dir, V3.Cross(dir, a3).Norm, len, r.Range(0.006, 0.014), new V3(r.Next(), r.Next() * 0.4, 0.5));
                }
            }
            else
            {
                // the net: cords hanging from the rail in slack folds, tied across, heaped where it meets the ground
                int cords = 16 + r.Int(6); double u0 = r.Range(0.05, 0.15), u1 = r.Range(0.85, 0.95); var prev = new List<V3>();
                for (int k = 0; k < cords; k++)
                {
                    double t = u0 + (u1 - u0) * k / (cords - 1.0); var top = OnRail(t); double g = gf.Height(new V2(top.X, top.Z)), fold = Math.Sin(k * 1.7 + half * 9) * 0.07, outw = r.Range(0.2, 0.34);
                    var pts = new List<V3>(); var rads = new List<double>();
                    for (int i = 0; i <= 7; i++) { double v = i / 7.0; pts.Add(new V3(top.X, top.Y + (g + 0.03 - top.Y) * v, top.Z) + side * (fold * Math.Sin(v * 3.1) + outw * v * v) + a3 * (0.02 * Math.Sin(v * 9 + k))); rads.Add(0.004); }
                    Props.Tube(mb, Mat.Basket, pts, rads, 3, false);
                    if (prev.Count > 0) for (int i = 1; i <= 7; i++) Props.Tube(mb, Mat.Basket, new List<V3> { prev[i], (prev[i] + pts[i]) * 0.5 - Up * 0.012, pts[i] }, new List<double> { 0.003, 0.003, 0.003 }, 3, false);
                    prev = pts;
                }
            }
        }

        /// Straw hives: coiled domes on a flat dark stone, a little apart, each with its small door low on the lee side.
        static void Hives(MeshBuilder mb, GroundField gf, V2 c, V2 along, Rng r)
        {
            int n = 2 + r.Int(3); var part = mb.Of(Mat.Basket);
            for (int k = 0; k < n; k++)
            {
                var p = c + along * ((k - (n - 1) / 2.0) * r.Range(0.62, 0.8)) + along.Perp * r.Range(-0.12, 0.12); var b = On(gf, p);
                Props.Rock(mb, b + Up * 0.02, r.Range(0.3, 0.38), r, 9, 5, 0.35, 0.28);                            // its stand
                double h = r.Range(0.4, 0.5), rad = r.Range(0.19, 0.23), y0 = b.Y + 0.13, lean = r.Range(-0.04, 0.04); int coils = 15, seg = 16; int i0 = part.P.Count;
                for (int i = 0; i <= coils * 2; i++)
                {
                    double v = i / (coils * 2.0), rr = rad * Math.Sqrt(Math.Max(0, 1 - Math.Pow(v, 2.4))) * (1 + 0.035 * (i % 2 == 1 ? 1 : -1)) + (v > 0.999 ? 0 : 0.004);
                    for (int s2 = 0; s2 <= seg; s2++)
                    {
                        double a = s2 * 2 * Math.PI / seg; var nrm = new V3(Math.Cos(a), 0.35 + v, Math.Sin(a)).Norm;
                        part.P.Add(new V3(b.X + Math.Cos(a) * rr + lean * v, y0 + h * v, b.Z + Math.Sin(a) * rr)); part.N.Add(nrm); part.UV.Add(new V2(s2 / (double)seg * 6, v * coils)); part.W.Add(new V3(r.Next() * 0.2, v, 0.5));
                    }
                }
                for (int i = 0; i < coils * 2; i++) for (int s2 = 0; s2 < seg; s2++)
                    {
                        int a = i0 + i * (seg + 1) + s2, b2 = a + 1, c2 = a + seg + 1, e = c2 + 1;
                        part.Tri.Add(a); part.Tri.Add(c2); part.Tri.Add(b2); part.Tri.Add(b2); part.Tri.Add(c2); part.Tri.Add(e);
                    }
            }
        }

        /// Withies cut and bundled, leaning against a post to dry, and the baskets made from them waiting in a row.
        static void Withies(MeshBuilder mb, GroundField gf, V2 c, V2 along, V2 o, Rng r)
        {
            var foot = On(gf, c, -0.3); var top = foot + Up * r.Range(1.5, 1.8) + new V3(r.Range(-0.08, 0.08), 0, r.Range(-0.08, 0.08));
            Props.Tube(mb, Mat.Timber, new List<V3> { foot, top }, new List<double> { 0.05, 0.04 }, 7);
            int n = 40 + r.Int(25);
            for (int q = 0; q < n; q++)
            {
                double a = r.Range(0, 6.28), d0 = r.Range(0.3, 0.6), len = r.Range(1.5, 2.2); var f = On(gf, c + new V2(Math.Cos(a), Math.Sin(a)) * d0, 0.0);
                var t2 = foot + (top - foot) * r.Range(0.72, 0.95) + new V3(r.Range(-0.05, 0.05), 0, r.Range(-0.05, 0.05)); var dir = (t2 - f).Norm; var tip = f + dir * len;
                Props.Tube(mb, Mat.Bark, new List<V3> { f, (f + tip) * 0.5 + new V3(r.Range(-0.03, 0.03), -0.02, r.Range(-0.03, 0.03)), tip }, new List<double> { 0.006, 0.005, 0.002 }, 3, false);
            }
            int nb = 3 + r.Int(3);
            for (int k = 0; k < nb; k++) { var p = c + along * (0.9 + k * r.Range(0.42, 0.55)) - o * r.Range(0.2, 0.6); Props.Basket(mb, On(gf, p), r.Range(0.8, 1.2), r, r.Chance(0.6)); }
        }
    }
}
