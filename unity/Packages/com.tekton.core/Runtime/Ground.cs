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
        readonly List<List<LaneStretch>> lanes = new List<List<LaneStretch>>(); readonly ulong seed;
        readonly ValueNoise nz; readonly V2 toSun;
        readonly List<(V2 a, V2 b)> walls = new List<(V2, V2)>();
        readonly Dictionary<long, List<int>> wallGrid = new Dictionary<long, List<int>>();
        const double WallCell = 4;
        readonly List<V2> worn = new List<V2>(); readonly V2 homeAt;
        /// 1 round the home, where the ground is modelled finely enough to carry tussocks and scuffs, easing to 0.
        double Fine(V2 p) => Math.Max(slice.HomeId == null ? 0 : 1 - Sm(((p - homeAt).Len - 12) / 5), slice.Look is V2 k ? 1 - Sm(((p - k).Len - 12) / 5) : 0);

        public GroundField(Plan plan, Slice slice, ulong seed, double radius, Landscape land)
        {
            hf = plan.World.Height; this.slice = slice; this.seed = seed; this.land = land; R = radius; c = slice.Centre;
            nz = new ValueNoise(seed ^ 0x51ED);
            double az = Math.Atan2(slice.Dir.Y, slice.Dir.X) - 55.0 * Math.PI / 180; toSun = new V2(Math.Cos(az), Math.Sin(az));   // as Town sets the sun
            foreach (var st in plan.World.Streets)
            {
                if (Geo.LineDist(c, st.Line, out _, out _) > R + 60) continue;
                streets.Add(st);
                var cu = new double[st.Line.Count]; for (int i = 1; i < cu.Length; i++) cu[i] = cu[i - 1] + (st.Line[i] - st.Line[i - 1]).Len;
                cum.Add(cu); key.Add(Rng.Hash(st.Id) % 4096 * 0.37); lanes.Add(Lanes.Of(st, seed));
            }
            if (slice.HomeId != null)
            {   // the way feet take from the lane to the home's door: out from the door, then bending to where the lane is nearest
                homeAt = slice.HomeFront + slice.HomeOut.Norm * 6; V2 to = slice.HomeFront; double bd = 1e9;
                foreach (var st in streets) { double d = Geo.LineDist(slice.HomeFront, st.Line, out int sg, out double t); if (d < bd) { bd = d; to = V2.Lerp(st.Line[sg], st.Line[sg + 1], t); } }
                if (bd < 45 && bd > 3)
                {
                    var bend = slice.HomeFront + slice.HomeOut.Norm * Math.Min(7, bd * 0.6);
                    for (int i = 0; i <= 18; i++) { double t = i / 18.0; worn.Add(V2.Lerp(V2.Lerp(slice.HomeFront, bend, t), V2.Lerp(bend, to, t), t)); }
                }
            }
            foreach (var b in slice.Known ?? slice.Around)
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
            int i = streets.IndexOf(st); double k = i < 0 ? 0 : key[i];
            return (nz.At(s * 0.045, k) - 0.5) * 2 * Wander(st);
        }
        /// How far the worn track may stray from the mapped centre line: it keeps inside the mapped width.
        static double Wander(Street st) { Half(st, out double hw, out _); return Math.Max(0, Math.Min(3.2, hw - 1.6)); }

        /// The lane at arc length s of street i, eased over 3 m into the stretch next to it: half the worn track's
        /// width, how far turf has taken the track (0..1), mud (0..1), and a bank (+) or ditch (-) on one side.
        void Lane(int i, double s, out double tw, out double turfed, out double mud, out double form, out int side)
        {
            var l = lanes[i]; int k = 0; while (k + 1 < l.Count && s >= l[k].S1) k++;
            var a = l[k]; Scal(a, out tw, out turfed, out mud, out form); side = a.Side;
            double d0 = s - a.S0, d1 = a.S1 - s; int o = d0 < d1 ? k - 1 : k + 1; double d = Math.Min(d0, d1);
            if (d < 3 && o >= 0 && o < l.Count)
            {
                Scal(l[o], out double tw2, out double t2, out double m2, out double f2); double w = 0.5 * (1 - Sm(d / 3));
                tw += (tw2 - tw) * w; turfed += (t2 - turfed) * w; mud += (m2 - mud) * w; form = form * (1 - w) + (l[o].Side == a.Side ? f2 : 0) * w;
            }
            if (streets[i].Kind == "trail") tw = Math.Min(tw, 0.8);
            Half(streets[i], out double hw, out _); tw = Math.Min(tw, hw * 0.85);
        }
        static void Scal(LaneStretch a, out double tw, out double turfed, out double mud, out double form)
        {
            tw = a.Width / 2; turfed = a.Surface == "turf" ? 0.55 : 0; mud = a.Surface == "mud" || a.Surface == "duckboard" ? 1 : a.Surface == "turf" ? 0.4 : 0.15;
            form = a.Edge == "bank" ? 1 : a.Edge == "ditch" ? -1 : 0;
        }
        /// The stretch of the hero street at arc length s (Town uses it to dress the lane).
        public LaneStretch StretchAt(Street st, double s) { int i = streets.IndexOf(st); if (i < 0) return null; var l = lanes[i]; int k = 0; while (k + 1 < l.Count && s >= l[k].S1) k++; return l[k]; }
        static void Half(Street st, out double hw, out double tw)
        {
            hw = st.Width / 2; if (st.Kind == "trail") hw *= 0.8;
            tw = Math.Min(hw * 0.85, st.Kind == "trail" ? 0.8 : 1.75);
        }

        public double Height(V2 p) => At(p).H;

        public GroundSample At(V2 p)
        {
            double track = 0, rutW = 0, cut = 0, dh = 0, berm = 0, sink = 0, edgeForm = 0;
            for (int i = 0; i < streets.Count; i++)
            {
                var st = streets[i]; Half(st, out double hw, out double tw);
                double d = Project(st, cum[i], p, out double s, out double lat);
                if (d > hw + 6) continue;
                double k = key[i];
                Lane(i, s, out tw, out double turfed, out double mud, out double form, out int lside);
                double x = lat - (nz.At(s * 0.045, k) - 0.5) * 2 * Wander(st), ax = Math.Abs(x);
                // the track's edge frays and wanders at three scales
                double wob = (nz.At(p.X * 0.21, p.Y * 0.21) - 0.5) * 1.4 + (nz.At(p.X * 0.9 + 9, p.Y * 0.9) - 0.5) * 0.7 + (nz.At(p.X * 2.7, p.Y * 2.7 + 4) - 0.5) * 0.3;
                double tr = Sm((tw + 0.45 + wob - ax) / 1.3) * (1 - turfed * Sm(nz.At(p.X * 0.5 + 60, p.Y * 0.5) * 2.2 - 0.3));
                int sideK = x > 0 ? 1 : 2;
                // each wheel path wanders on its own, fades out and comes back: never a ruled line
                double g = Math.Min(0.62, tw * 0.5) + (nz.At(s * 0.085, k + 17 * sideK) - 0.5) * 0.5 + (nz.At(s * 0.31, k + 23 * sideK) - 0.5) * 0.14;
                double rut = Math.Exp(-Sq((ax - g) / 0.17));
                double along = Sm(nz.At(s * 0.07, k + 31 * sideK) * 2.6 - 0.85) * Sm(nz.At(s * 0.021, k + 41 * sideK) * 2.2 - 0.35);
                along = Math.Min(1, along + mud * 0.6 * Sm(nz.At(s * 0.11, k + 61 * sideK) * 2.4 - 0.5));
                double depth = (0.03 + 0.035 * nz.At(s * 0.13, k + 7 * sideK)) * along * (1 + 1.3 * mud);
                double crown = 0.022 * Math.Max(0, 1 - Sq(x / g)) * (0.5 + nz.At(s * 0.2, k + 99));
                double hump = (nz.At(s * 0.22, k + 55) - 0.5) * 0.05;
                double b = 0.014 * Math.Exp(-Sq((ax - (tw + 0.45 + wob)) / 0.32)) * (0.4 + 1.2 * nz.At(s * 0.3, k + 13 * sideK));
                // the mapped edge is no kerb: the cut eases out over metres and its line wanders
                double kc = Sm((hw + 0.8 + (nz.At(p.X * 0.13 + 31, p.Y * 0.13) - 0.5) * 4.5 - d) / 3.2);
                if (kc > cut) cut = kc;
                // the lane is worn down into the land, deepest under the track
                double sk = Sm((tw + 2.8 + wob * 2 - ax) / 3.4); if (sk > sink) sink = sk;
                if (form != 0)
                {   // a bank thrown up, or a ditch dug, along one side of the track, coming and going
                    // its line wanders and it comes and goes, so it is never a ruled trench or a graded mound
                    double off = x * lside - (tw + 1.7 + wob + (nz.At(p.X * 0.16 + 51, p.Y * 0.16) - 0.5) * 2.6 + (nz.At(p.X * 0.6, p.Y * 0.6 + 77) - 0.5) * 0.8);
                    double e = Math.Exp(-Sq(off / (form > 0 ? 1.1 : 0.85))) * Sm(nz.At(p.X * 0.11 + 5, p.Y * 0.11 + 15) * 2.6 - 0.7);
                    double fv = form > 0 ? 0.3 * e : -0.26 * e; if (Math.Abs(fv) > Math.Abs(edgeForm)) edgeForm = fv;
                }
                if (tr > track) { track = tr; dh = tr * (-rut * depth + crown + hump); rutW = Math.Exp(-Sq((ax - g) / 0.3)) * along * tr; berm = b; }
            }
            double dw = WallDist(p);
            // the land's noise is read through a bent and turned grid, so its rises never line up or come evenly
            var q0 = p + new V2(nz.At(p.X * 0.17 + 201, p.Y * 0.17 + 7) - 0.5, nz.At(p.X * 0.17 + 33, p.Y * 0.17 + 211) - 0.5) * 4.2 + new V2(nz.At(p.X * 0.61 + 81, p.Y * 0.61) - 0.5, nz.At(p.X * 0.61, p.Y * 0.61 + 91) - 0.5) * 1.1;
            var q1 = new V2(q0.X * 0.8 - q0.Y * 0.6, q0.X * 0.6 + q0.Y * 0.8);
            double fine = Fine(p), foot = 0;
            if (fine > 0 && worn.Count > 1)
            {
                double fd = Geo.LineDist(p, worn, out _, out _); double come = 0.45 + 0.55 * Sm(nz.At(q0.X * 0.4 + 7, q0.Y * 0.4) * 2.4 - 0.5);
                foot = Sm((0.62 + (nz.At(q0.X * 0.7 + 3, q0.Y * 0.7) - 0.5) * 0.7 + (nz.At(p.X * 3.3, p.Y * 3.3 + 9) - 0.5) * 0.3 - fd) / 0.55) * come * Sm((dw - 0.2) / 0.5) * fine;
            }
            double tuss = 0;
            if (fine > 0)
            {   // tussocks where nobody treads: crowded in one place, none in the next, with small hollows and scuffs between
                double crowd = Sm(nz.At(q1.X * 0.21 + 61, q1.Y * 0.21) * 2.6 - 0.75), a1 = nz.At(q1.X * 2.1, q1.Y * 2.1 + 40), a2 = nz.At(q0.X * 3.7 + 5, q0.Y * 3.7);
                tuss = Sm((a1 - 0.5) / 0.28) * (0.045 + 0.055 * a2) * crowd - Sm((0.36 - nz.At(q1.X * 1.2 + 90, q1.Y * 1.2)) / 0.2) * 0.05 + (a2 - 0.5) * 0.022 + (nz.At(q1.X * 6.1, q1.Y * 6.1) - 0.5) * 0.012;
                tuss *= fine * (1 - Math.Max(track, foot)) * Sm((dw - 0.3) / 0.8);
            }
            cut *= 0.35 + 0.65 * Sm(dw / 1.5);
            double open = Sm((dw - 0.8) / 3.0);
            double h = hf.At(p) - cut * 0.18 + dh + berm - sink * open * 0.34 + edgeForm * Sm((dw - 1.2) / 2.0)
                + (1 - track * 0.6) * Sm((dw - 1.0) / 6.0) * (nz.At(p.X * 0.034 + 13, p.Y * 0.034 + 90) - 0.5) * 2.2   // the land's own slow swell: a metre up, a metre down
                + (1 - track) * Sm(dw / 2.5) * (nz.At(q0.X * 0.11 + 70, q0.Y * 0.11) - 0.5) * 0.8   // rises and dips off the track, level at the walls
                + (1 - track) * ((nz.At(q1.X * 0.33, q1.Y * 0.33) - 0.5) * 0.24 + (nz.At(q0.X * 0.7 + 3, q0.Y * 0.7 + 8) - 0.5) * 0.12 + (nz.At(q1.X * 1.1 + 17, q1.Y * 1.1) - 0.5) * 0.06) + tuss - foot * 0.055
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
            damp = Math.Max(damp, Sm((0.45 - nz.At(q0.X * 0.11 + 70, q0.Y * 0.11)) / 0.12) * 0.9);   // the dips hold water
            damp = Math.Max(damp, Sm((0.42 - nz.At(q1.X * 0.33, q1.Y * 0.33)) / 0.14) * Sm(nz.At(p.X * 0.06 + 40, p.Y * 0.06) * 2.4 - 0.9));
            if (foot * 0.85 > track) track = foot * 0.85;
            return new GroundSample { H = h, Track = track, Rut = rutW, Damp = damp * (1 - fade) };
        }

        /// Cells per metre for the 1 m cell whose centre is q: 8 on the hero carriageway, then 4, 2, 1.
        int Sub(V2 q)
        {
            int near = 1; if (slice.HomeId != null) { double dq = (q - homeAt).Len; near = dq < 12 ? 8 : dq < 18 ? 4 : dq < 28 ? 2 : 1; }
            if (slice.Look is V2 lk) { double dl = (q - lk).Len; near = Math.Max(near, dl < 11 ? 8 : dl < 17 ? 4 : dl < 28 ? 2 : 1); }
            return Math.Max(near, LaneSub(q));
        }
        int LaneSub(V2 q)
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

        /// Standing water: where the finished ground has a hollow, a flat sheet at the level the hollow would hold,
        /// drawn out to where the ground rises through it, so the earth itself makes the shore. Material "pool".
        public List<(V2 at, double radius)> Pools(MeshBuilder mb, V2 about, double reach, int most, Func<V2, bool> clear)
        {
            var found = new List<(V2 p, double h, double d)>(); const double G = 1.25;
            int n = (int)(reach / G);
            for (int i = -n; i <= n; i++) for (int j = -n; j <= n; j++)
                {
                    var p = new V2(Math.Round(about.X / G) * G + i * G, Math.Round(about.Y / G) * G + j * G); double d = (p - about).Len;
                    if (d > reach || (p - c).Len > R - 16 || WallDist(p) < 1.3 || !clear(p)) continue;
                    double h = Height(p); bool low = true;
                    for (int a = 0; a < 8 && low; a++) { var q = p + new V2(Math.Cos(a * 0.7854), Math.Sin(a * 0.7854)) * G; if (Height(q) < h) low = false; }
                    if (low) found.Add((p, h, d));
                }
            found.Sort((x, y) => { int k = x.d.CompareTo(y.d); return k != 0 ? k : x.p.X != y.p.X ? x.p.X.CompareTo(y.p.X) : x.p.Y.CompareTo(y.p.Y); });
            var part = mb.Of("pool"); var made = new List<(V2, double)>(); const int Rays = 40;
            foreach (var f in found)
            {
                if (made.Count >= most) break;
                var r = Rng.For($"pool:{f.p.X:0.00},{f.p.Y:0.00}", seed, Purpose.Wear, 1);
                // settle on the true bottom
                var p0 = f.p; double h0 = f.h;
                for (int it = 0; it < 30; it++) { bool moved = false; for (int a = 0; a < 8; a++) { var q = p0 + new V2(Math.Cos(a * 0.7854), Math.Sin(a * 0.7854)) * 0.2; double hq = Height(q); if (hq < h0 - 1e-5) { p0 = q; h0 = hq; moved = true; } } if (!moved) break; }
                bool dup = false; foreach (var m in made) if ((m.Item1 - p0).Len < m.Item2 + 1.5) dup = true; if (dup) continue;
                for (double depth = r.Range(0.07, 0.11); depth >= 0.03; depth -= 0.02)
                {
                    double level = h0 + depth; var ring = new V2[Rays]; bool ok = true; double far = 0, nearest = 1e9;
                    for (int a = 0; a < Rays && ok; a++)
                    {
                        var dir = new V2(Math.Cos(a * 2 * Math.PI / Rays), Math.Sin(a * 2 * Math.PI / Rays)); double t = 0.1;
                        while (t < 5.5 && Height(p0 + dir * t) < level + 0.012) t += 0.1;
                        if (t >= 5.5 || WallDist(p0 + dir * t) < 0.4) ok = false;
                        far = Math.Max(far, t); nearest = Math.Min(nearest, t); ring[a] = p0 + dir * (t + 0.45);
                    }
                    if (!ok || far < 0.5 || far > nearest * 4.5) continue;      // a pool is round-ish: never a long sliver
                    int i0 = part.P.Count; var up = new V3(0, 1, 0);
                    part.P.Add(new V3(p0.X, level, p0.Y)); part.N.Add(up); part.UV.Add(p0); part.W.Add(new V3(0, 0, 0));
                    foreach (var q in ring) { part.P.Add(new V3(q.X, level, q.Y)); part.N.Add(up); part.UV.Add(q); part.W.Add(new V3(0, 0, 0)); }
                    for (int a = 0; a < Rays; a++)
                    {
                        int b1 = i0 + 1 + a, b2 = i0 + 1 + (a + 1) % Rays;
                        var nn = V3.Cross(part.P[b1] - part.P[i0], part.P[b2] - part.P[i0]);
                        if (nn.Y >= 0) { part.Tri.Add(i0); part.Tri.Add(b1); part.Tri.Add(b2); } else { part.Tri.Add(i0); part.Tri.Add(b2); part.Tri.Add(b1); }
                    }
                    made.Add((p0, far)); break;
                }
            }
            return made;
        }

        static double Sq(double x) => x * x;
        static double Clamp01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
        static double Sm(double x) { x = Clamp01(x); return x * x * (3 - 2 * x); }
    }
}
