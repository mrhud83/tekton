// The walked ground. Map truth is kept: every street lies where the map has it, at its mapped
// width, on the real heights. On top of that the lane is worn by rule: the carriageway is cut a
// little, a 3-4 m track wanders inside it with two wheel/foot paths 3-6 cm deep either side of a
// stony crown, dirt is pushed up into a shoulder at the track's edge, verges are humpy and ramp up
// to the walls, and dirt builds up against every wall base.
//
// The mesh is adaptive: 12.5 cm cells on the hero carriageway, 25 cm beside it, 50 cm around, 1 m
// elsewhere, with the fine edges snapped to the coarse ones so there are no cracks.
//
// Vertex weights (colour attribute): x track (packed, worn), y verge, z wheel paths / drifted dust.
// Rock that belongs to the ground (flush flags, bedrock) is written by Props with x = y = 0, so the
// ground shader reads 1 - x - y as bare rock and z as the dust lying on it.
using System;
using System.Collections.Generic;

namespace Tekton
{
    /// Damp: off the track, where turf and moss hold (the shaded foot of a wall, hollows). It shares weight z with the wheel paths, which exist only on the track.
    public struct GroundSample { public double H, Track, Rut, Damp; public V3 W => new V3(Track, 1 - Track, Math.Max(Rut, Damp * (1 - Track))); }

    public sealed class GroundField
    {
        readonly HeightField hf; readonly Slice slice; readonly Landscape land; readonly double R; readonly V2 c;
        readonly List<Street> streets = new List<Street>(); readonly List<double[]> cum = new List<double[]>(); readonly List<double> key = new List<double>();
        readonly ValueNoise nz; readonly V2 toSun;
        readonly List<(V2 a, V2 b)> walls = new List<(V2, V2)>();
        readonly Dictionary<long, List<int>> wallGrid = new Dictionary<long, List<int>>();
        const double WallCell = 4;

        public GroundField(Plan plan, Slice slice, ulong seed, double radius, Landscape land)
        {
            hf = plan.World.Height; this.slice = slice; this.land = land; R = radius; c = slice.Centre;
            nz = new ValueNoise(seed ^ 0x51ED);
            double az = Math.Atan2(slice.Dir.Y, slice.Dir.X) - 55.0 * Math.PI / 180; toSun = new V2(Math.Cos(az), Math.Sin(az));   // as Town sets the sun
            foreach (var st in plan.World.Streets)
            {
                if (Geo.LineDist(c, st.Line, out _, out _) > R + 60) continue;
                streets.Add(st);
                var cu = new double[st.Line.Count]; for (int i = 1; i < cu.Length; i++) cu[i] = cu[i - 1] + (st.Line[i] - st.Line[i - 1]).Len;
                cum.Add(cu); key.Add(Rng.Hash(st.Id) % 4096 * 0.37);
            }
            foreach (var b in slice.Around)
            {
                var r = b.Ring;
                for (int i = 0; i < r.Count; i++)
                {
                    var a = r[i]; var q = r[(i + 1) % r.Count]; int id = walls.Count; walls.Add((a, q));
                    int n = Math.Max(1, (int)Math.Ceiling((q - a).Len / (WallCell * 0.5)));
                    for (int k = 0; k <= n; k++) { var p = V2.Lerp(a, q, (double)k / n); long cell = Cell(p.X, p.Y); if (!wallGrid.TryGetValue(cell, out var l)) wallGrid[cell] = l = new List<int>(); if (!l.Contains(id)) l.Add(id); }
                }
            }
        }
        static long Cell(double x, double y) => ((long)Math.Floor(x / WallCell) << 32) ^ ((long)Math.Floor(y / WallCell) & 0xFFFFFFFFL);

        /// Distance to the nearest wall line of a mapped building, capped at 4 m.
        public double WallDist(V2 p)
        {
            double best = 4;
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++)
                    if (wallGrid.TryGetValue(Cell(p.X + dx * WallCell, p.Y + dy * WallCell), out var l))
                        foreach (var id in l) { var d = Geo.SegDist(p, walls[id].a, walls[id].b, out _); if (d < best) best = d; }
            return best;
        }

        /// Arc length and signed offset (left positive) of a point against a street's centre line.
        public static double Project(Street st, double[] cu, V2 p, out double s, out double lateral)
        {
            double d = Geo.LineDist(p, st.Line, out int seg, out double t);
            var a = st.Line[seg]; var dir = (st.Line[seg + 1] - a).Norm;
            s = cu[seg] + t * (cu[seg + 1] - cu[seg]); lateral = V2.Dot(p - a, dir.Perp) >= 0 ? d : -d;
            return d;
        }

        /// Where the worn track's centre runs at arc length s: it wanders inside the carriageway.
        public double TrackOffset(Street st, double s)
        {
            int i = streets.IndexOf(st); double k = i < 0 ? 0 : key[i]; Half(st, out double hw, out double tw);
            return (nz.At(s * 0.045, k) - 0.5) * 2 * Math.Min(1.0, Math.Max(0, hw - tw - 0.2));
        }
        static void Half(Street st, out double hw, out double tw)
        {
            hw = st.Width / 2; if (st.Kind == "trail") hw *= 0.8;
            tw = Math.Min(hw * 0.85, st.Kind == "trail" ? 0.8 : 1.75);
        }

        public double Height(V2 p) => At(p).H;

        public GroundSample At(V2 p)
        {
            double track = 0, rutW = 0, cut = 0, dh = 0, berm = 0;
            for (int i = 0; i < streets.Count; i++)
            {
                var st = streets[i]; Half(st, out double hw, out double tw);
                double d = Project(st, cum[i], p, out double s, out double lat);
                if (d > hw + 4) continue;
                double k = key[i];
                double x = lat - (nz.At(s * 0.045, k) - 0.5) * 2 * Math.Min(1.0, Math.Max(0, hw - tw - 0.2)), ax = Math.Abs(x);
                // the track's edge frays and wanders at three scales
                double wob = (nz.At(p.X * 0.21, p.Y * 0.21) - 0.5) * 1.4 + (nz.At(p.X * 0.9 + 9, p.Y * 0.9) - 0.5) * 0.7 + (nz.At(p.X * 2.7, p.Y * 2.7 + 4) - 0.5) * 0.3;
                double tr = Sm((tw + 0.7 + wob - ax) / 1.7);
                int sideK = x > 0 ? 1 : 2;
                // each wheel path wanders on its own, fades out and comes back: never a ruled line
                double g = Math.Min(0.62, tw * 0.5) + (nz.At(s * 0.085, k + 17 * sideK) - 0.5) * 0.5 + (nz.At(s * 0.31, k + 23 * sideK) - 0.5) * 0.14;
                double rut = Math.Exp(-Sq((ax - g) / 0.17));
                double along = Sm(nz.At(s * 0.07, k + 31 * sideK) * 2.6 - 0.85) * Sm(nz.At(s * 0.021, k + 41 * sideK) * 2.2 - 0.35);
                double depth = (0.03 + 0.035 * nz.At(s * 0.13, k + 7 * sideK)) * along;
                double crown = 0.022 * Math.Max(0, 1 - Sq(x / g)) * (0.5 + nz.At(s * 0.2, k + 99));
                double hump = (nz.At(s * 0.22, k + 55) - 0.5) * 0.05;
                double b = 0.014 * Math.Exp(-Sq((ax - (tw + 0.45 + wob)) / 0.32)) * (0.4 + 1.2 * nz.At(s * 0.3, k + 13 * sideK));
                double kc = Sm((hw + 0.8 - d) / 1.6);
                if (kc > cut) cut = kc;
                if (tr > track) { track = tr; dh = tr * (-rut * depth + crown + hump); rutW = Math.Exp(-Sq((ax - g) / 0.3)) * along * tr; berm = b; }
            }
            double dw = WallDist(p);
            cut *= 0.35 + 0.65 * Sm(dw / 1.5);
            double h = hf.At(p) - cut * 0.18 + dh + berm
                + (1 - track) * Sm(dw / 2.5) * (nz.At(p.X * 0.11 + 70, p.Y * 0.11) - 0.5) * 0.55   // rises and dips off the track, level at the walls
                + (1 - track) * ((nz.At(p.X * 0.33, p.Y * 0.33) - 0.5) * 0.2 + (nz.At(p.X * 0.7 + 3, p.Y * 0.7 + 8) - 0.5) * 0.12 + (nz.At(p.X * 1.1 + 17, p.Y * 1.1) - 0.5) * 0.06)
                + (nz.At(p.X * 3.1, p.Y * 3.1 + 5) - 0.5) * 0.014;
            // dirt and fallen render built up against the wall bases
            if (dw < 2) h += 0.11 * Math.Exp(-dw / 0.4) * (0.5 + nz.At(p.X * 0.8 + 5, p.Y * 0.8));
            // towards the rim the worn ground eases into the land beyond, meets it, and in the last metre
            // slips under it (the land starts at R - 1), so there is no step or gap between the two
            double edge = (p - c).Len, fade = Sm((edge - (R - 14)) / 12);
            if (fade > 0) h = h * (1 - fade) + land.Height(p) * fade;
            if (edge > R - 1.2) h -= 0.6 * Clamp01((edge - (R - 1.2)) / 1.5);
            // damp ground: the foot of a wall on its shaded side, and the hollows between hummocks
            double damp = 0;
            // the wall distance is roughened for this, so no damp patch keeps the wall's outline
            double dwr = dw; dw = Math.Max(0, dw + (nz.At(p.X * 0.37 + 11, p.Y * 0.37) - 0.5) * 1.9 + (nz.At(p.X * 1.6, p.Y * 1.6 + 31) - 0.5) * 0.7);
            if (dw < 2.5) { double ds = WallDist(p + toSun * 1.1); if (ds < dwr) damp = Sm((dwr - ds) / 0.8) * Sm(nz.At(p.X * 0.23 + 5, p.Y * 0.23 + 77) * 2.6 - 0.7) * Sm((2.5 - dw) / 1.5); }
            damp = Math.Max(damp, Sm((1.3 - dw) / 0.9) * Sm(nz.At(p.X * 0.5 + 21, p.Y * 0.5) * 3 - 1.1));   // clumps along any wall foot
            damp = Math.Max(damp, Sm((0.45 - nz.At(p.X * 0.11 + 70, p.Y * 0.11)) / 0.12) * 0.9);   // the dips hold water
            damp = Math.Max(damp, Sm((0.42 - nz.At(p.X * 0.33, p.Y * 0.33)) / 0.14) * Sm(nz.At(p.X * 0.06 + 40, p.Y * 0.06) * 2.4 - 0.9));
            return new GroundSample { H = h, Track = track, Rut = rutW, Damp = damp * (1 - fade) };
        }

        /// Cells per metre for the 1 m cell whose centre is q: 8 on the hero carriageway, then 4, 2, 1.
        int Sub(V2 q)
        {
            var st = slice.Street; int i = streets.IndexOf(st); if (i < 0) return 1;
            double d = Project(st, cum[i], q, out double s, out _), hw = st.Width / 2;
            double over = Math.Max(Math.Max(slice.S0 - 14 - s, s - (slice.S1 + 10)), 0);
            if (over > 12) return 1;
            if (over > 0) return d < hw + 8 ? 2 : 1;
            return d < hw + 1.0 ? 8 : d < hw + 6 ? 4 : d < hw + 13 ? 2 : 1;
        }

        public void Build(MeshBuilder mb)
        {
            const int F = 8;   // finest steps per metre
            int n = (int)(2 * R); double x0 = c.X - R, y0 = c.Y - R;
            var sub = new int[n + 2, n + 2];
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { var q = new V2(x0 + i + 0.5, y0 + j + 0.5); sub[i + 1, j + 1] = (q - c).Len > R + 0.8 ? 0 : Sub(q); }   // a disc: nothing beyond the rim
            var part = mb.Of(Mat.Ground); var index = new Dictionary<long, int>(); var cache = new Dictionary<long, GroundSample>();
            GroundSample True(int fx, int fy)
            {
                long k = ((long)fx << 32) | (uint)fy;
                if (!cache.TryGetValue(k, out var g)) cache[k] = g = At(new V2(x0 + fx / (double)F, y0 + fy / (double)F));
                return g;
            }
            GroundSample Mix(GroundSample a, GroundSample b, double t) => new GroundSample { H = a.H + (b.H - a.H) * t, Track = a.Track + (b.Track - a.Track) * t, Rut = a.Rut + (b.Rut - a.Rut) * t, Damp = a.Damp + (b.Damp - a.Damp) * t };
            // a fine vertex on an edge shared with a coarser cell lies on that cell's straight edge
            GroundSample Snapped(int fx, int fy, int i, int j, int m)
            {
                int lx = fx - i * F, ly = fy - j * F;   // 0..F inside the cell
                bool onX = lx == 0 || lx == F, onY = ly == 0 || ly == F;
                if (onX && onY) return True(fx, fy);
                if (onX)
                {
                    int other = sub[(lx == 0 ? i - 1 : i + 1) + 1, j + 1]; int e = other == 0 ? m : Math.Min(m, other); int step = F / e;
                    if (ly % step == 0) return True(fx, fy);
                    int a = ly / step * step; return Mix(True(fx, j * F + a), True(fx, j * F + a + step), (ly - a) / (double)step);
                }
                if (onY)
                {
                    int other = sub[i + 1, (ly == 0 ? j - 1 : j + 1) + 1]; int e = other == 0 ? m : Math.Min(m, other); int step = F / e;
                    if (lx % step == 0) return True(fx, fy);
                    int a = lx / step * step; return Mix(True(i * F + a, fy), True(i * F + a + step, fy), (lx - a) / (double)step);
                }
                return True(fx, fy);
            }
            int Vert(int fx, int fy, int i, int j, int m)
            {
                long k = ((long)fx << 32) | (uint)fy;
                if (index.TryGetValue(k, out int v)) return v;
                var g = Snapped(fx, fy, i, j, m); var p = new V2(x0 + fx / (double)F, y0 + fy / (double)F);
                v = part.P.Count; index[k] = v;
                part.P.Add(new V3(p.X, g.H, p.Y)); part.N.Add(new V3(0, 0, 0)); part.UV.Add(p); part.W.Add(g.W);
                return v;
            }
            int t0 = part.Tri.Count;
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
                {
                    int m = sub[i + 1, j + 1]; if (m == 0) continue; int step = F / m;
                    for (int b = 0; b < m; b++) for (int a = 0; a < m; a++)
                        {
                            int fx = i * F + a * step, fy = j * F + b * step;
                            int v00 = Vert(fx, fy, i, j, m), v10 = Vert(fx + step, fy, i, j, m), v11 = Vert(fx + step, fy + step, i, j, m), v01 = Vert(fx, fy + step, i, j, m);
                            part.Tri.Add(v00); part.Tri.Add(v11); part.Tri.Add(v10); part.Tri.Add(v00); part.Tri.Add(v01); part.Tri.Add(v11);
                        }
                }
            // smooth normals from the faces
            for (int t = t0; t < part.Tri.Count; t += 3)
            {
                int a = part.Tri[t], b = part.Tri[t + 1], d = part.Tri[t + 2];
                var fn = V3.Cross(part.P[b] - part.P[a], part.P[d] - part.P[a]);
                part.N[a] = part.N[a] + fn; part.N[b] = part.N[b] + fn; part.N[d] = part.N[d] + fn;
            }
            foreach (var v in index.Values) part.N[v] = part.N[v].Norm;
        }

        static double Sq(double x) => x * x;
        static double Clamp01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
        static double Sm(double x) { x = Clamp01(x); return x * x * (3 - 2 * x); }
    }
}
