// The sea beyond the map: isles, a harbour cove and its boats. Part of Landscape; all of it fiction
// beyond the mapped extent, all of it from the seed. Original forms: no real or invented place is copied.
using System;
using System.Collections.Generic;

namespace Tekton
{
    /// Where something a loader may swap for a scan stands: yaw is radians in plan, turning from east (+x)
    /// toward north (+z); scale 1 is a 6.4 m boat.
    public struct Placement { public string Kind; public V3 At; public double Yaw, Scale; }

    public sealed partial class Landscape
    {
        /// Boats of the harbour: beached on the strand (At.Y on the ground) and moored inside the mole
        /// (At.Y at sea level). A plain built hull stands at each unless `FallbackBoats` is false.
        public readonly List<Placement> Boats = new List<Placement>();
        public static bool FallbackBoats = true;
        /// The harbour's waterline point and its seaward direction; HarbourOn is false if no shore was found.
        public bool HarbourOn; public V2 HarbourAt, HarbourOut;
        /// The street's view to the sea: bearings from the eye (radians, toward the open side) kept clear
        /// of the crag, scrub and boulders. Empty (corr0 > corr1) when the roofline has no gap.
        double corr0 = 1, corr1 = -1;

        enum IsleKind { Stack, Terraced, Skerry, Dome, Peak, Range, Twin, Ring, Tilted, Spires, Table }
        sealed class Isle { public V2 At; public double R, H, Turn, Long; public IsleKind Kind; public ValueNoise N; }
        readonly List<Isle> isles = new List<Isle>();
        readonly List<(V2 at, double turn, double span, double rise, double thick)> arches = new List<(V2, double, double, double, double)>();

        V2 Dir(double bearing) => (ax * Math.Cos(bearing) + side * Math.Sin(bearing)).Norm;
        bool InCorridor(V2 p, double margin)
        {
            if (corr0 > corr1) return false;
            var d = p - Eye; double b = Math.Atan2(V2.Dot(d, side), V2.Dot(d, ax));
            return b > corr0 - margin && b < corr1 + margin;
        }

        /// Many isles at staggered distances, each of one of five kinds: sheer stacks, terraced hills,
        /// long low skerries, rounded domes with sea cliffs, and one high peak far out, its head left to the mist and
        /// it. Sea arches stand beside some stacks. Three isles and the peak are set in the
        /// street's own view; the rest are spread over the open sea.
        void MakeIsles()
        {
            var ri = Rng.For("isles", seed, Purpose.Structure);
            double lo = CitadelBearing - 13 * Deg - 2 * Math.PI + 26 * Deg, hi = CitadelBearing - 13 * Deg;   // all round the island, but not behind the crag
            void Add(IsleKind kind, double bearing, double dist, double clear = 650)
            {
                var dir = Dir(bearing); dist = Math.Max(dist, Rim(dir) + clear);
                if (CragE(c + dir * dist, out _) < 2.6) return;
                // the island's own shore decides how near an isle may lie: push out until it stands in open water
                for (int k = 0; k < 40 && (Height(c + dir * dist) > Sea - 8 || Height(c + dir * (dist - 160)) > Sea - 3); k++) dist += 120;
                if (Height(c + dir * dist) > Sea - 8) return;   // no open water on this bearing: the island's own land
                var isle = new Isle { Kind = kind, At = c + dir * dist, Turn = ri.Range(0, Math.PI), Long = 1, N = new ValueNoise(ri.NextU()) };
                switch (kind)
                {
                    case IsleKind.Stack: isle.R = ri.Range(38, 85); isle.H = ri.Range(50, 135); isle.Long = ri.Range(1, 1.9); break;
                    case IsleKind.Terraced: isle.R = ri.Range(260, 520); isle.H = ri.Range(110, 240); isle.Long = ri.Range(1, 1.6); break;
                    case IsleKind.Skerry: isle.R = ri.Range(22, 40); isle.H = ri.Range(6, 13); isle.Long = ri.Range(3, 5.5); break;
                    case IsleKind.Dome: isle.R = ri.Range(180, 420); isle.H = ri.Range(70, 190); isle.Long = ri.Range(1, 2.2); break;
                    default: isle.R = ri.Range(1900, 2300); isle.H = ri.Range(1050, 1250); isle.Long = ri.Range(1.1, 1.35); break;
                }
                foreach (var o in isles) if ((o.At - isle.At).Len < (o.R * o.Long + isle.R * isle.Long) * 0.8 && kind != IsleKind.Peak && o.Kind != IsleKind.Peak) return;
                isles.Add(isle);
                if (kind == IsleKind.Stack && ri.Chance(0.6))
                {
                    double a = ri.Range(0, 6.28), span = ri.Range(55, 90);
                    arches.Add((isle.At + new V2(Math.Cos(a), Math.Sin(a)) * (isle.R * 0.75 + span * 0.5), a, span, ri.Range(34, 52), ri.Range(11, 16)));
                }
            }
            bool view = corr0 <= corr1; double mid = view ? (corr0 + corr1) / 2 : hi - 20 * Deg, wid = view ? (corr1 - corr0) / 2 : 6 * Deg;
            // the peak, far out, a little to the built side of the view's middle
            Add(IsleKind.Peak, mid - wid * 0.9, ri.Range(8200, 9200));
            // in the view, one behind another so mist has layers to lie between: skerries and a stack close
            // in, a stack, a terraced hill, a dome far (about 0.3, 0.8, 1.5, 3 and 6 km past the map's edge)
            double edge = Rim(Dir(mid));
            Add(IsleKind.Skerry, mid - wid * ri.Range(0.2, 0.7), edge + ri.Range(280, 340), 300);
            Add(IsleKind.Stack, mid + wid * ri.Range(0.3, 0.7), edge + ri.Range(700, 850), 300);
            Add(IsleKind.Stack, mid - wid * ri.Range(0.0, 0.5), edge + ri.Range(1400, 1600));
            Add(IsleKind.Terraced, mid + wid * ri.Range(0.1, 0.7), edge + ri.Range(2800, 3200));
            Add(IsleKind.Dome, mid - wid * ri.Range(0.2, 0.8), edge + ri.Range(5600, 6400));
            // beside the cove, just outside the street's own view: a family of small stacks and reefs close in,
            // so the beach is a place among them
            foreach (var (off, d0, d1) in new[] { (wid + 9 * Deg, 150.0, 200.0), (-wid - 12 * Deg, 220.0, 290.0), (wid + 21 * Deg, 330.0, 420.0), (-wid - 24 * Deg, 400.0, 520.0) })
            {
                int had = isles.Count; Add(IsleKind.Stack, mid + off, edge + ri.Range(d0, d1), 110);
                if (isles.Count > had) { var st = isles[had]; st.R = ri.Range(22, 40); st.H = ri.Range(34, 78); st.Long = ri.Range(1, 1.5); }
            }
            Add(IsleKind.Skerry, mid - wid - 5 * Deg, edge + ri.Range(120, 160), 90);
            // the rest of the sea, in the same five bands
            double[] bands = { 300, 800, 1500, 3000, 6000 };
            for (int i = 0; i < 60; i++)
            {
                double u = ri.Next(), b = lo + (hi - lo) * ri.Next(), band = bands[i % 5], d = Rim(Dir(b)) + band * ri.Range(0.8, 1.25);
                if (band < 1000) { Add(u < 0.5 ? IsleKind.Stack : IsleKind.Skerry, b, d, 260); if (isles[isles.Count - 1].Kind == IsleKind.Stack && band < 500) { var near = isles[isles.Count - 1]; near.R = Math.Min(near.R, 55); near.Long = Math.Min(near.Long, 1.4); } continue; }
                Add(u < 0.3 ? IsleKind.Stack : u < 0.5 ? IsleKind.Skerry : u < 0.75 ? IsleKind.Dome : IsleKind.Terraced, b, d);
            }
            GreatIsles(lo, hi);
        }

        /// The great isles, far out, no two of one make: a long range, a pair of peaks, a drowned crater, a land tipped
        /// up on edge, a cluster of spires, a tableland. Which stand where, and how high, is the seed's.
        void GreatIsles(double lo, double hi)
        {
            var ri = Rng.For("great-isles", seed, Purpose.Structure);
            var kinds = new List<IsleKind> { IsleKind.Range, IsleKind.Twin, IsleKind.Ring, IsleKind.Tilted, IsleKind.Spires, IsleKind.Table };
            for (int i = kinds.Count - 1; i > 0; i--) { int j = (int)(ri.Next() * (i + 1)); (kinds[i], kinds[j]) = (kinds[j], kinds[i]); }
            for (int i = 0; i < kinds.Count; i++)
                for (int go = 0; go < 14; go++)
                {
                    double b = lo + (hi - lo) * (i + ri.Range(0.1, 0.9)) / kinds.Count, dist = Rim(Dir(b)) + ri.Range(4200, 9500); var at = c + Dir(b) * dist;
                    var s = new Isle { Kind = kinds[i], At = at, Turn = ri.Range(0, Math.PI), Long = 1, N = new ValueNoise(ri.NextU()) };
                    switch (s.Kind)
                    {
                        case IsleKind.Range: s.R = ri.Range(700, 1000); s.Long = ri.Range(2.2, 3.0); s.H = ri.Range(620, 980); break;
                        case IsleKind.Twin: s.R = ri.Range(1000, 1500); s.Long = ri.Range(1.3, 1.7); s.H = ri.Range(700, 1500); break;
                        case IsleKind.Ring: s.R = ri.Range(1100, 1600); s.Long = ri.Range(1, 1.25); s.H = ri.Range(240, 420); break;
                        case IsleKind.Tilted: s.R = ri.Range(700, 1200); s.Long = ri.Range(1.2, 1.7); s.H = ri.Range(260, 520); break;
                        case IsleKind.Spires: s.R = ri.Range(500, 800); s.Long = ri.Range(1, 1.5); s.H = ri.Range(420, 760); break;
                        default: s.R = ri.Range(900, 1400); s.Long = ri.Range(1.1, 1.8); s.H = ri.Range(170, 300); break;
                    }
                    bool wet = true; for (int k = 0; k < 12 && wet; k++) { double a = k * Math.PI / 6; wet = Height(at + new V2(Math.Cos(a), Math.Sin(a)) * (s.R * s.Long * 1.1)) < Sea - 8; }
                    foreach (var o in isles) if ((o.At - at).Len < o.R * o.Long + s.R * s.Long) wet = false;
                    if (!wet || Height(at) > Sea - 8) continue;
                    isles.Add(s); break;
                }
        }
        static bool Great(IsleKind k) => k >= IsleKind.Peak;

        /// Height of an isle above the sea at a plan point (negative outside it).
        static double IsleHeight(Isle s, V2 p)
        {
            var q = p - s.At; double ct = Math.Cos(s.Turn), st = Math.Sin(s.Turn), x = (q.X * ct + q.Y * st) / s.Long, y = -q.X * st + q.Y * ct;
            double ang = Math.Atan2(y, x), wob = 1 + 0.36 * (s.N.At(2 + 1.3 * Math.Cos(ang), 5 + 1.3 * Math.Sin(ang)) - 0.5) + 0.14 * (s.N.At(9 + 4 * Math.Cos(ang), 4 * Math.Sin(ang)) - 0.5);
            double d = Math.Sqrt(x * x + y * y) / (s.R * wob), n = s.N.At(p.X / (s.R * 0.35) + 3, p.Y / (s.R * 0.35)), n2 = s.N.At(p.X / (s.R * 0.11), p.Y / (s.R * 0.11) + 7);
            if (d >= 1.3) return -6;
            double h;
            switch (s.Kind)
            {
                case IsleKind.Stack:
                    // sheer sides, a broken sloping top, a skirt of fallen rock
                    {
                        // No drum: sheer only where the sea cuts it (one side, by the seed), a talus skirt on the
                        // lee, leaning beds, the summit off-centre under a broken crown.
                        double sheerAng = 6.28 * s.N.At(0.5, 0.5), sheer = S(-0.5, 0.7, Math.Cos(ang - sheerAng)), talus = S(-0.2, 0.8, Math.Cos(ang - sheerAng - 2.6));
                        double dx = x / s.R - 0.3 * Math.Cos(sheerAng), dy = y / s.R - 0.3 * Math.Sin(sheerAng), ds = Math.Sqrt(dx * dx + dy * dy) / wob;
                        double inner = Lerp(0.18, 0.78, sheer) + 0.14 * (n2 - 0.5);
                        double wall = Math.Pow(S(1.0, inner, d), Lerp(1.25, 0.6, sheer)), lean = Math.Pow(Math.Max(0, 1 - ds / 1.3), 0.5 + 0.6 * n);
                        h = s.H * wall * (0.3 + 0.7 * lean) * (0.85 + 0.3 * n);
                        h *= 1 - 0.5 * Math.Max(0, s.N.At(p.X / (s.R * 0.22) + 40, p.Y / (s.R * 0.22)) - 0.5) * S(0.3, 0.8, h / s.H);   // notches in the crown
                        double tilt = 0.3 * x + 0.12 * y, bed = s.H / 7, t = (h + tilt) / bed + 0.7 * n2, f = Math.Floor(t);
                        h = Lerp(h, Math.Max(0, (f + S(0.3, 0.7, t - f) - 0.7 * n2) * bed - tilt), 0.28 * S(0.05, 0.3, h / s.H));
                        h += (s.H * 0.3 * talus + 6) * Math.Pow(S(1.3, 0.5, d), 1.6) * (0.5 + n2); break;
                    }
                case IsleKind.Terraced:
                    {
                        double b = s.H * Math.Pow(Math.Max(0, 1 - d * d), 0.8) * (0.75 + 0.5 * n), step = s.H / 9, t = b / step, f = Math.Floor(t);
                        h = Lerp(b, (f + S(0.6, 0.95, t - f)) * step, 0.75 * S(0.5, 0.75, s.N.At(p.X / 240, p.Y / 240 + 3))) + 9 * S(1.03, 0.93, d) * S(0.3, 0.6, s.N.At(8 + 1.5 * Math.Cos(ang), 1.5 * Math.Sin(ang))); break;
                    }
                case IsleKind.Skerry:
                    h = s.H * Math.Max(0, 1 - d * d) * Math.Max(0, 2.4 * n - 0.75) * (0.5 + n2) - 1.5 * (1 - n); break;   // a broken line of reefs, awash between
                case IsleKind.Dome:
                    // a rounded back, higher at one end, dropping to sea cliffs
                    h = s.H * Math.Pow(Math.Max(0, 1 - d * d), 0.65) * (0.6 + 0.5 * n + 0.25 * (x / s.R)) + (14 + 22 * n) * S(1.04, 0.92, d) * S(0.35, 0.6, s.N.At(8 + 1.5 * Math.Cos(ang), 1.5 * Math.Sin(ang))); break;
                case IsleKind.Range:
                    {
                        // a spine that wanders, saddles and summits along it, spurs running down either side
                        double u = x / s.R, crest = 0.34 * (s.N.At(u * 1.1 + 20, 3) - 0.5) + 0.10 * (s.N.At(u * 4 + 20, 9) - 0.5), v = Math.Abs(y / s.R - crest * 1.6);
                        double top = 0.35 + 0.65 * S(0.25, 0.8, s.N.At(u * 2.3 + 4, 14)) + 0.14 * (s.N.At(u * 8, 21) - 0.5), spur = 1 - Math.Abs(2 * s.N.At(u * 5.5 + 30, v * 1.2) - 1);
                        h = s.H * top * Math.Pow(Math.Max(0, 1 - v * (1.25 - 0.45 * spur)), 1.35) * S(1.02, 0.55, d) + 45 * S(1.03, 0.9, d) * (0.5 + n); break;
                    }
                case IsleKind.Twin:
                    {
                        // an elder and a younger, a high saddle between
                        double a0 = 6.28 * s.N.At(3.3, 0.7), sp = 0.42; h = 0;
                        for (int i = 0; i < 2; i++)
                        {
                            double px = x / s.R - (i == 0 ? sp : -sp) , py = y / s.R - 0.16 * Math.Cos(a0 + i * 2.6), aa = Math.Atan2(py, px) + 1.6 * (n - 0.5) + 0.8 * (n2 - 0.5), rd = 1 - Math.Abs(2 * s.N.At(4 + 9 * i + 2.4 * Math.Cos(aa), 2.4 * Math.Sin(aa)) - 1), dd = Math.Sqrt(px * px + py * py) * (1.12 + 0.35 * (1 - rd)) + 0.09 * (n2 - 0.5);
                            h = Math.Max(h, s.H * (i == 0 ? 1 : 0.55 + 0.25 * s.N.At(1, 8)) * Math.Pow(Math.Max(0, 1 - dd), i == 0 ? 1.7 : 1.3));
                        }
                        h = (h + s.H * 0.10 * Math.Max(0, 1 - d * d)) * (0.9 + 0.2 * n) * S(1.02, 0.7, d) + 30 * S(1.03, 0.9, d); break;
                    }
                case IsleKind.Ring:
                    {
                        // the drowned crater of an old fire: a broken wall round a lagoon, one or two gates to the sea
                        double gate = 6.28 * s.N.At(7.1, 2.2), g1 = S(0.18, 0.5, Math.Abs(AngDiff(ang, gate))), g2 = Lerp(0.35, 1, S(0.1, 0.34, Math.Abs(AngDiff(ang, gate + 2.4)))), rr = d + 0.10 * (s.N.At(15 + 2 * Math.Cos(ang), 2 * Math.Sin(ang)) - 0.5);
                        double wall = rr < 0.64 ? S(0.42, 0.62, rr) : Math.Pow(Math.Max(0, 1 - (rr - 0.64) / 0.42), 1.5), tall = 0.35 + 0.65 * s.N.At(27 + 1.6 * Math.Cos(ang), 1.6 * Math.Sin(ang)) + 0.25 * (s.N.At(35 + 7 * Math.Cos(ang), 7 * Math.Sin(ang)) - 0.5);
                        h = s.H * wall * tall * g1 * g2 * (0.85 + 0.3 * n) - 14 * (1 - S(0.02, 0.2, wall * g1)); break;
                    }
                case IsleKind.Tilted:
                    {
                        // beds tipped up on edge: a long back rising slowly to a line of sea cliffs
                        double u = y / s.R + 0.18 * (s.N.At(x / s.R * 2.5 + 2, 5) - 0.5), t = Math.Max(0, Math.Min(1, (u + 0.95) / 1.55)), dip = 1 - Math.Abs(2 * s.N.At(x / s.R * 3.2 + 40, u * 0.7) - 1);
                        h = s.H * Math.Pow(t, 1.25) * (0.72 + 0.35 * s.N.At(x / s.R * 1.7 + 9, 1)) * (0.86 + 0.18 * dip) * S(0.74 + 0.10 * n2, 0.60, u) * S(1.02, 0.86, d) + 12 * S(1.03, 0.9, d); break;
                    }
                case IsleKind.Spires:
                    {
                        // needles of the oldest rock, all that is left of something greater
                        h = s.H * 0.16 * Math.Max(0, 1 - d * d) * (0.6 + 0.8 * n);
                        for (int i = 0; i < 9; i++)
                        {
                            double pa = i * 2.4 + 2 * s.N.At(i * 1.7, 3), pr = 0.62 * Math.Sqrt((i + 0.3) / 9), qx = x / s.R - pr * Math.Cos(pa), qy = y / s.R - pr * Math.Sin(pa), wide = 0.13 + 0.12 * s.N.At(i * 2.3, 11), aa = Math.Atan2(qy, qx), dd = Math.Sqrt(qx * qx + qy * qy) / (wide * (0.8 + 0.5 * s.N.At(i * 5 + 1.5 * Math.Cos(aa), 1.5 * Math.Sin(aa))));
                            h = Math.Max(h, s.H * (0.3 + 0.7 * s.N.At(i * 3.1, 17)) * Math.Pow(Math.Max(0, 1 - dd), 0.85) * (0.88 + 0.24 * n2));
                        }
                        h = h * S(1.02, 0.85, d) + 8 * S(1.03, 0.9, d); break;
                    }
                case IsleKind.Table:
                    {
                        // a flat land behind cliffs, cut by a gorge, a lower step on one side
                        double e = d + 0.20 * (n - 0.5) + 0.07 * (n2 - 0.5), step2 = S(0.1, 0.35, x / s.R * Math.Cos(6.28 * s.N.At(1, 1)) + y / s.R * Math.Sin(6.28 * s.N.At(1, 1)) + 0.4 * (n - 0.5)), gorge = S(0.02, 0.10, Math.Abs(y / s.R - 0.5 * (s.N.At(x / s.R * 1.6 + 6, 2) - 0.5)) + 0.05 * Math.Max(0, -x / s.R));
                        h = s.H * (1 - 0.45 * step2) * S(0.92, 0.80, e) * (0.94 + 0.12 * n) * Lerp(0.18, 1, gorge) + s.H * 0.22 * Math.Pow(S(1.12, 0.8, d), 1.4) + 6 * S(1.03, 0.9, d); break;
                    }
                default:
                    {
                        // a mountain from the sea: ridges running down from a summit set off-centre
                        double aw = ang + 1.5 * (n - 0.5) + 0.7 * (n2 - 0.5), rd = 1 - Math.Abs(2 * s.N.At(4 + 2.2 * Math.Cos(aw), 2.2 * Math.Sin(aw)) - 1), dd = Math.Min(1, d * (1 + 0.25 * (1 - rd)) + 0.10 * S(0, 0.3, d) * (n2 - 0.5));
                        h = s.H * Math.Pow(1 - dd, 1.45) * (0.9 + 0.2 * n) + 120 * Math.Max(0, 1 - d * d) * n + 40 * S(1.03, 0.9, d); break;
                    }
            }
            return h * S(1.3, 1.0, d) + (d > 1 ? -6 * S(1.0, 1.3, d) : 0);
        }

        void BuildIsles(MeshBuilder mb)
        {
            var part = mb.Of("land");
            foreach (var s in isles)
            {
                if (s.Kind == IsleKind.Stack) { BuildStack(part, s); continue; }   // true rock faces: LandStacks.cs
                int ns = Great(s.Kind) ? 120 : s.Kind == IsleKind.Stack ? 44 : s.Kind == IsleKind.Skerry ? 56 : 64;
                int nr = Great(s.Kind) ? 46 : s.Kind == IsleKind.Stack ? 26 : s.Kind == IsleKind.Skerry ? 12 : 24;
                int i0 = part.P.Count; double ct = Math.Cos(s.Turn), st = Math.Sin(s.Turn), e = s.R * 0.03;
                for (int j = 0; j <= nr; j++) for (int i = 0; i < ns; i++)
                    {
                        // rings gather toward the shore, where stacks and cliffs are steep
                        double t = (double)j / nr, d = 1.45 * (s.Kind == IsleKind.Stack ? Math.Pow(t, 0.6) : Math.Pow(t, 0.85)), a = 2 * Math.PI * (i + 0.5 * (j % 2)) / ns;
                        double lx = Math.Cos(a) * d * s.R * s.Long, ly = Math.Sin(a) * d * s.R;
                        var p = s.At + new V2(lx * ct - ly * st, lx * st + ly * ct);
                        double h = IsleHeight(s, p), hx = IsleHeight(s, new V2(p.X + e, p.Y)) - h, hy = IsleHeight(s, new V2(p.X, p.Y + e)) - h;
                        var n = new V3(-hx, e, -hy).Norm; double steep = 1 - n.Y;
                        double rock = Math.Max(S(0.16, 0.34, steep + 0.12 * (s.N.At(p.X / 40, p.Y / 40) - 0.5)), s.Kind == IsleKind.Stack || s.Kind == IsleKind.Skerry ? 0.8 : S(700, 1000, h));
                        part.P.Add(new V3(p.X, Sea + h - 4 * S(0.5, 0, h), p.Y)); part.N.Add(n); part.UV.Add(p); part.W.Add(new V3(rock, 0, s.N.At(p.X / 300, p.Y / 300)));   // the skirt goes under: nothing lies in the plane of the sea
                    }
                for (int j = 0; j < nr; j++) for (int i = 0; i < ns; i++)
                    {
                        int i2 = (i + 1) % ns, q = i0 + j * ns + i, q2 = i0 + j * ns + i2, u = q + ns, u2 = q2 + ns;
                        part.Tri.Add(q); part.Tri.Add(u2); part.Tri.Add(q2); part.Tri.Add(q); part.Tri.Add(u); part.Tri.Add(u2);
                    }
            }
            // greenery on the ledges and backs of the nearer isles: low mounds in drifts
            var rg = Rng.For("isle-green", seed, Purpose.Vegetation);
            foreach (var s in isles)
            {
                if (Great(s.Kind) || s.Kind == IsleKind.Skerry || (s.At - c).Len > 2600) continue;
                int want = s.Kind == IsleKind.Stack ? 70 : 260; double e = s.R * 0.03;
                for (int k = 0; k < want; k++)
                {
                    var p = s.At + new V2(rg.Range(-1, 1) * s.Long, rg.Range(-1, 1)) * s.R; double size = rg.Range(1.2, 2.6), tone = rg.Next() * 0.7, turn = rg.Range(0, 6.28);
                    double h = IsleHeight(s, p); if (h < 4) continue;
                    double hx = IsleHeight(s, new V2(p.X + e, p.Y)) - h, hy = IsleHeight(s, new V2(p.X, p.Y + e)) - h, steep = 1 - new V3(-hx, e, -hy).Norm.Y;
                    if (steep > 0.3 || s.N.At(p.X / 45 + 9, p.Y / 45) < 0.45) continue;
                    Bush(part, new V3(p.X, Sea + h, p.Y), size, tone, turn, false, rg, 1e4);
                }
            }
            // sea arches: a bent rib of rock from the stack's foot out to a leg standing in the water
            foreach (var ar in arches)
            {
                var nzA = new ValueNoise(Rng.Hash($"arch|{seed}|{ar.at.X:0}|{ar.at.Y:0}")); int nt = 22, nc = 9, i0 = part.P.Count;
                var along = new V2(Math.Cos(ar.turn), Math.Sin(ar.turn)); var across = along.Perp;
                for (int i = 0; i <= nt; i++)
                {
                    double t = Math.PI * (i / (double)nt * 1.24 - 0.12);   // from under the water, over, and under again
                    double cx = -Math.Cos(t) * ar.span / 2, cy = Math.Sin(t) * ar.rise * (1 + 0.25 * Math.Cos(t)), th = ar.thick * (0.75 + 0.5 * Math.Abs(Math.Cos(t)) + 0.5 * (nzA.At(i * 0.37, 1.5) - 0.5));
                    var ctr = V3.Plan(ar.at + along * cx, Sea + cy); var radial = (V3.Plan(along, 0) * -Math.Cos(t) + new V3(0, 1, 0) * Math.Sin(t)).Norm; var sideways = V3.Plan(across, 0);
                    for (int k = 0; k < nc; k++)
                    {
                        double a = 2 * Math.PI * k / nc, rr = th * (0.8 + 0.45 * nzA.At(i * 0.5 + 3, k * 0.9));
                        var o = radial * (Math.Cos(a) * rr * 0.8) + sideways * (Math.Sin(a) * rr * 1.25);
                        part.P.Add(ctr + o); part.N.Add(o.Norm); part.UV.Add(new V2(ctr.X + o.X, ctr.Z + o.Z)); part.W.Add(new V3(1, 0, nzA.At(i * 0.2, k * 0.3)));
                    }
                }
                for (int i = 0; i < nt; i++) for (int k = 0; k < nc; k++)
                    {
                        int k2 = (k + 1) % nc, q = i0 + i * nc + k, q2 = i0 + i * nc + k2, u = q + nc, u2 = q2 + nc;
                        part.Tri.Add(q); part.Tri.Add(q2); part.Tri.Add(u2); part.Tri.Add(q); part.Tri.Add(u2); part.Tri.Add(u);
                        part.Tri.Add(q); part.Tri.Add(u2); part.Tri.Add(q2); part.Tri.Add(q); part.Tri.Add(u); part.Tri.Add(u2);
                    }
            }
        }

        /// A few quiet places of old magic beyond the map: a ring of standing stones on a headland, a lone
        /// stone on a far hill, a light on a far isle. Rare, small, never a spectacle; our own design.
        /// The stones are built; the light is only a position for the renderer (a small warm point).
        public readonly List<(string kind, V3 at)> Magic = new List<(string, V3)>();
        V2 ringAt; bool ringOn; readonly List<(string kind, Isle isle, V2 at)> mysteries = new List<(string, Isle, V2)>();
        void FindMagic()
        {
            var rm = Rng.For("magic", seed, Purpose.Structure);
            // the ring: the highest ground on the shore's shoulder, beside the sea view, 150-400 m past the map
            double best = -1e9;
            for (int i = 0; i < 60; i++)
            {
                double b = rm.Range(-120, 60) * Deg; var dir = Dir(b); var p = c + dir * (Rim(dir) + rm.Range(120, 420));
                double h = Height(p); if (h < Sea + 6 || InCorridor(p, 2 * Deg) || CragE(p, out _) < 1.7) continue;
                if (Height(p + dir * 130) > Sea && Height(p + dir.Perp * 130) > Sea && Height(p - dir.Perp * 130) > Sea) continue;   // a headland: the sea close by
                double score = h - 30 * (1 - Normal(p, h).Y) * 10;
                if (score > best) { best = score; ringAt = p; ringOn = true; }
            }
            if (ringOn) Magic.Add(("stone-ring", new V3(ringAt.X, Height(ringAt), ringAt.Y)));
            // on the isles: a lone tower on one, a stair cut down to the water on another, a ring of stones on a third
            int given = 0;
            foreach (var s in isles)
            {
                if (s.Kind != IsleKind.Dome && s.Kind != IsleKind.Terraced || (s.At - c).Len > 4200 || given >= 3) continue;
                V2 top = s.At; double th = 0; for (int k = 0; k < 80; k++) { var q = s.At + new V2(rm.Range(-1, 1), rm.Range(-1, 1)) * (s.R * 0.7); double h = IsleHeight(s, q); if (h > th) { th = h; top = q; } }
                if (th < 12) continue;
                string kind = given == 0 ? "tower" : given == 1 ? "stair" : "stone-ring"; given++;
                mysteries.Add((kind, s, top)); Magic.Add((kind, new V3(top.X, Sea + th, top.Y)));
            }
            // a light on a far isle: the top of a middle-distance dome or terraced hill
            foreach (var s in isles) if ((s.Kind == IsleKind.Dome || s.Kind == IsleKind.Terraced) && (s.At - c).Len > 1800 && !mysteries.Exists(m => m.isle == s))
                {
                    V2 top = s.At; double th = 0; for (int k = 0; k < 80; k++) { var q = s.At + new V2(rm.Range(-1, 1), rm.Range(-1, 1)) * (s.R * 0.8); double h = IsleHeight(s, q); if (h > th) { th = h; top = q; } }
                    if (th > 5) { Magic.Add(("light", new V3(top.X, Sea + th + 2.5, top.Y))); break; }
                }
        }
        void BuildMagic(MeshBuilder mb)
        {
            var part = mb.Of("land"); var rm = Rng.For("magic", seed, Purpose.Structure, 1);
            if (ringOn) StoneRing(part, ringAt, Height, rm);
            var keep = mb.Weights; mb.Weights = p => new V3(0, 0, 0);
            foreach (var my in mysteries)
            {
                var s = my.isle; Func<V2, double> ground = q => Sea + IsleHeight(s, q);
                if (my.kind == "stone-ring") StoneRing(part, my.at, ground, rm);
                else if (my.kind == "tower")
                {
                    // a lone round-shouldered tower, windowless but for one dark slit, its head broken
                    double y = ground(my.at), h = rm.Range(13, 18), w = rm.Range(2.6, 3.3); var d = new V2(Math.Cos(rm.Range(0, 3.14)), Math.Sin(rm.Range(0, 3.14))).Norm;
                    Block(mb, "ashlar", my.at, d, y - 3, y + h, w + 0.9, w + 0.9, w * 0.82, w * 0.78);
                    Block(mb, "ashlar", my.at + d * (w * 0.3), d, y + h, y + h + rm.Range(1.5, 2.6), w * 0.4, w * 0.75, w * 0.3, w * 0.7);
                    var f3 = V3.Plan(d.Perp, 0); var p0 = V3.Plan(my.at + d.Perp * (w * 0.83), y + h * 0.7);
                    Q(mb, Mat.Dark, p0 - V3.Plan(d, 0) * 0.2, p0 + V3.Plan(d, 0) * 0.2, p0 + V3.Plan(d, 0) * 0.2 + Up * 1.5, p0 - V3.Plan(d, 0) * 0.2 + Up * 1.5, f3);
                }
                else
                {
                    // a stair cut in the rock from the height down to the water, wandering with the slope
                    var dirOut = (my.at - s.At).Len > 1 ? (my.at - s.At).Norm : new V2(1, 0); var q = my.at; double turn = 0;
                    for (int k = 0; k < 400 && ground(q) > Sea + 0.3; k++)
                    {
                        turn = turn * 0.9 + rm.Range(-0.12, 0.12); var d = (dirOut + dirOut.Perp * turn).Norm; q = q + d * 0.9; double y = ground(q);
                        Block(mb, Mat.Stone, q, d, y - 0.5, y + 0.12, 0.55, rm.Range(0.8, 1.15), 0.5, rm.Range(0.75, 1.0));
                    }
                }
            }
            Drowned(mb, rm);
            mb.Weights = keep;
        }
        /// A stair that goes down into the sea and a line of stubby broken columns walking out after it,
        /// lower and lower until the water closes over them. Small and lonely, on the shore beside the cove.
        void Drowned(MeshBuilder mb, Rng rm)
        {
            if (!HarbourOn) return;
            var lat = HarbourOut.Perp; int sgn = rm.Chance(0.5) ? 1 : -1; var w = Waterline(HarbourAt + lat * (sgn * rm.Range(85, 110)));
            var d = (HarbourOut + lat * rm.Range(-0.25, 0.25)).Norm; var across = d.Perp;
            if ((w - c).Len < Rim(w - c) + 10) return;
            Magic.Add(("drowned-stair", new V3(w.X, Sea, w.Y)));
            // the stair: broad worn treads from the turf down under the water
            for (int k = -9; k < 12; k++)
            {
                var q = w + d * (k * 0.85) + across * rm.Range(-0.12, 0.12); double y = Math.Min(Height(q) + 0.1, Sea + 1.6) - Math.Max(0, k) * 0.17 - (k > 0 ? 0 : 0);
                if (k < 0) y = Math.Min(y, Sea + 0.15 - k * 0.17);
                Block(mb, Mat.Stone, q, (d + across * rm.Range(-0.05, 0.05)).Norm, y - 1.2, y, 0.5, rm.Range(1.5, 1.9), 0.46, rm.Range(1.4, 1.8));
            }
            // the columns: two uneven rows, some only drums awash, one fallen across
            for (int k = 0; k < 7; k++) foreach (int e in new[] { -1, 1 })
                {
                    if (rm.Chance(0.25)) continue;
                    var q = w + d * (9 + k * 5.2 + rm.Range(-0.5, 0.5)) + across * (e * (2.6 + rm.Range(-0.3, 0.3)));
                    double stand = Math.Max(0.25, rm.Range(1.2, 3.4) * (1 - k / 8.5)), sink = 0.8 + k * 0.28;
                    var prof = new List<V2> { new V2(0.62, 0), new V2(0.6, sink * 0.5), new V2(0.52, sink), new V2(0.56, sink + stand * 0.5), new V2(0.6, sink + stand), new V2(0.3, sink + stand + rm.Range(0.02, 0.25)), new V2(0.0, sink + stand + 0.05) };
                    mb.Lathe("ashlar", new V3(q.X, Sea - sink, q.Y), prof, 9, rm.Range(0, 6.28));
                }
        }
        static void StoneRing(Part part, V2 ringAt, Func<V2, double> Height, Rng rm)
        {
            // seven or nine stones, unevenly spaced, some leaning, one fallen, one taller than the rest
            int n = rm.Chance(0.5) ? 7 : 9; double rad = rm.Range(6.5, 8.5); int tall = rm.Int(n), fallen = (tall + 2 + rm.Int(n - 3)) % n;
            for (int i = 0; i < n; i++)
            {
                double a = 2 * Math.PI * (i + rm.Range(-0.25, 0.25)) / n; var p = ringAt + new V2(Math.Cos(a), Math.Sin(a)) * (rad * rm.Range(0.9, 1.1));
                double h = (i == tall ? rm.Range(3.4, 3.9) : rm.Range(1.5, 2.7)), w = rm.Range(0.45, 0.75), th = rm.Range(0.22, 0.36), turn = a + rm.Range(-0.5, 0.5);
                var lean = i == fallen ? new V3(Math.Cos(a + 1.2) * 0.96, 0.25, Math.Sin(a + 1.2) * 0.96).Norm : new V3(rm.Range(-0.14, 0.14), 1, rm.Range(-0.14, 0.14)).Norm;
                var ax1 = V3.Cross(lean, new V3(Math.Cos(turn), 0, Math.Sin(turn))).Norm; var ax2 = V3.Cross(lean, ax1).Norm; var foot = new V3(p.X, Height(p) - 0.4 + (i == fallen ? 0.55 : 0), p.Y);
                int nl = 5, nc = 7, i0 = part.P.Count; var nzS = new ValueNoise(rm.NextU());
                for (int j = 0; j <= nl; j++) for (int k = 0; k < nc; k++)
                    {
                        double t = j / (double)nl, ca = 2 * Math.PI * k / nc, taper = (1 - 0.35 * t * t) * (0.8 + 0.4 * nzS.At(j * 0.8, k * 0.9)) * (j == nl ? 0.55 : 1);
                        var o = ax1 * (Math.Cos(ca) * w * taper) + ax2 * (Math.Sin(ca) * th * taper); var q = foot + lean * ((h + 0.4) * t) + o;
                        part.P.Add(q); part.N.Add((o.Norm + lean * (j == nl ? 1.0 : 0.1)).Norm); part.UV.Add(new V2(q.X + q.Y, q.Z)); part.W.Add(new V3(1, 0, nzS.At(j, k)));
                    }
                for (int j = 0; j < nl; j++) for (int k = 0; k < nc; k++)
                    {
                        int k2 = (k + 1) % nc, q = i0 + j * nc + k, q2 = i0 + j * nc + k2, u = q + nc, u2 = q2 + nc;
                        part.Tri.Add(q); part.Tri.Add(q2); part.Tri.Add(u2); part.Tri.Add(q); part.Tri.Add(u2); part.Tri.Add(u);
                        part.Tri.Add(q); part.Tri.Add(u2); part.Tri.Add(q2); part.Tri.Add(q); part.Tri.Add(u); part.Tri.Add(u2);
                    }
                int cap = part.P.Count; var tp = foot + lean * (h + 0.45); part.P.Add(tp); part.N.Add(lean); part.UV.Add(new V2(tp.X, tp.Z)); part.W.Add(new V3(1, 0, 0.5));
                for (int k = 0; k < nc; k++) { int a0 = i0 + nl * nc + k, a1 = i0 + nl * nc + (k + 1) % nc; part.Tri.Add(a0); part.Tri.Add(a1); part.Tri.Add(cap); part.Tri.Add(a0); part.Tri.Add(cap); part.Tri.Add(a1); }
            }
        }

        // ------------------------------------------------------------------ the harbour
        /// Finds the shore straight ahead of the street, past the map's edge. Called once the land is laid out.
        void FindHarbour()
        {
            var dir = Dir(corr0 <= corr1 ? (corr0 + corr1) / 2 : CitadelBearing - 22 * Deg); double t0 = Rim(dir) + 20;
            for (double t = t0; t < t0 + 400; t += 2)
                if (Height(c + dir * t) < Sea + 0.5) { HarbourAt = c + dir * (t + 34); HarbourOut = dir; HarbourOn = true; return; }
        }
        /// The cove: the shore bitten back in a crescent to a shelving strand. Applied in Height.
        double Cove(V2 p, double land)
        {
            var q = p - HarbourAt; double hd = q.Len; if (hd > 110) return land;
            double inl = -V2.Dot(q, HarbourOut), lat = V2.Dot(q, HarbourOut.Perp);
            double bite = 30 * S(62, 0, Math.Abs(lat)) + 7 * (nz.At(lat / 23 + 9, 2.2) - 0.5);
            double tgt = Math.Max(Sea - 5, Math.Min(Sea + 5, Sea + 0.2 + 0.075 * (inl - bite + 30)));
            return Lerp(land, tgt, S(110, 62, hd));
        }
        V2 Waterline(V2 from)
        {
            for (double t = -90; t < 90; t += 0.5) if (Height(from + HarbourOut * t) < Sea + 0.05) return from + HarbourOut * t;
            return from;
        }

        void Harbour(MeshBuilder mb)
        {
            if (!HarbourOn) return;
            var keep = mb.Weights; mb.Weights = p => new V3(0, 0, 0);
            var rh = Rng.For("harbour", seed, Purpose.Structure); var lat = HarbourOut.Perp; var w0 = Waterline(HarbourAt);
            // the mole runs out from the shore on the side the open sea comes from and hooks across the cove's mouth
            int sgn = rh.Chance(0.5) ? 1 : -1; var m = Waterline(HarbourAt + lat * (sgn * 44)) - HarbourOut * 5; double head = Math.Atan2(HarbourOut.Y, HarbourOut.X);
            var rocks = mb.Of("land");
            for (int i = 0; i < 17; i++)
            {
                head -= sgn * (i < 5 ? 0.02 : 0.085) * (lat.X * HarbourOut.Y - lat.Y * HarbourOut.X > 0 ? -1 : 1) + rh.Range(-0.04, 0.04);
                var d = new V2(Math.Cos(head), Math.Sin(head)); m = m + d * 4.3;
                // great worn blocks, no two alike, the top course sagging and stepped
                double top = Sea + 1.25 + rh.Range(-0.28, 0.2) - 0.5 * S(13, 17, i), hw = rh.Range(2.1, 2.9), hl = rh.Range(2.2, 2.7);
                Block(mb, "ashlar", m + d.Perp * rh.Range(-0.35, 0.35), (d + d.Perp * rh.Range(-0.09, 0.09)).Norm, Sea - 5, top, hl + 0.5, hw + 0.9, hl, hw);
                if (rh.Chance(0.35)) Block(mb, "ashlar", m + d.Perp * rh.Range(-1.2, 1.2), (d + d.Perp * rh.Range(-0.3, 0.3)).Norm, top - 0.2, top + rh.Range(0.35, 0.6), rh.Range(0.6, 1.1), rh.Range(0.5, 0.9), rh.Range(0.5, 0.9), rh.Range(0.4, 0.7));
                // rubble thrown against its seaward side
                for (int k = 0; k < 2; k++) { var rp = m + d.Perp * (sgn * (lat.X * d.Perp.X + lat.Y * d.Perp.Y > 0 ? 1 : -1) * rh.Range(2.8, 4.6)) + d * rh.Range(-2, 2); Rock(rocks, new V3(rp.X, Sea + rh.Range(-0.6, 0.3), rp.Y), rh.Range(0.9, 1.8), new Rng(rh.NextU())); }
            }
            // boats: drawn up on the strand, bows inland and askew; and lying to moorings inside the mole
            for (int i = 0; i < 4; i++)
            {
                var wl = Waterline(HarbourAt + lat * (-sgn * (6 + 9.5 * i) + rh.Range(-2, 2))); var at = wl - HarbourOut * rh.Range(3.5, 8);
                Boats.Add(new Placement { Kind = "boat", At = new V3(at.X, Height(at) + 0.05, at.Y), Yaw = Math.Atan2(-HarbourOut.Y, -HarbourOut.X) + rh.Range(-0.5, 0.5), Scale = rh.Range(0.8, 1.1) });
            }
            for (int i = 0; i < 3; i++)
            {
                var at = w0 + HarbourOut * rh.Range(14, 30) + lat * (sgn * rh.Range(2, 26));
                Boats.Add(new Placement { Kind = "boat", At = new V3(at.X, Sea, at.Y), Yaw = rh.Range(0, 6.28), Scale = rh.Range(0.9, 1.35) });
            }
            if (FallbackBoats) foreach (var b in Boats) Hull(mb, b, Math.Abs(b.At.Y - Sea) > 0.02 ? rh.Range(0.12, 0.22) * (rh.Chance(0.5) ? 1 : -1) : 0);
            // net sheds above the strand: low rubble rooms with plank doors, each set a little off the next
            for (int i = 0; i < 3; i++)
            {
                var wl = Waterline(HarbourAt + lat * (-sgn * (4 + 13 * i) + sgn * 8)); var at = wl - HarbourOut * rh.Range(17, 23);
                if ((at - c).Len < Rim(at - c) + 8) continue;
                var face = (HarbourOut + lat * rh.Range(-0.35, 0.35)).Norm; var t = face.Perp; double y = Height(at), w = rh.Range(4.2, 5.6), dd = rh.Range(3.0, 3.8), h = rh.Range(2.2, 2.6);
                Block(mb, Mat.Wall, at, t, y - 1.5, y + h, w / 2 + 0.12, dd / 2 + 0.12, w / 2, dd / 2, Mat.Roof);
                Block(mb, Mat.Timber, at + face * 0.25, t, y + h, y + h + 0.16, w / 2 + 0.3, dd / 2 + 0.45, w / 2 + 0.3, dd / 2 + 0.45, Mat.Roof);
                var f3 = V3.Plan(face, 0); var t3 = V3.Plan(t, 0); var fr = V3.Plan(at + face * (dd / 2 + 0.06), y); double dx = rh.Range(-0.8, 0.8);
                Q(mb, Mat.Dark, fr + t3 * (dx - 0.5), fr + t3 * (dx + 0.5), fr + t3 * (dx + 0.5) + Up * 1.75, fr + t3 * (dx - 0.5) + Up * 1.75, f3);
                // a drying rack beside it: two leaning poles and a rail
                var rk = at + t * (w / 2 + rh.Range(1.6, 2.6)) + face * rh.Range(0.5, 2); double ry = Height(rk), rl = rh.Range(1.4, 2.0); var rd = (face + t * rh.Range(-0.5, 0.5)).Norm;
                foreach (int e in new[] { -1, 1 }) Block(mb, Mat.Timber, rk + rd * (e * rl), rd, ry - 0.2, ry + 1.7, 0.05, 0.05, 0.04, 0.04);
                Block(mb, Mat.Timber, rk, rd, ry + 1.62, ry + 1.69, rl + 0.2, 0.035, rl + 0.2, 0.035);
            }
            mb.Weights = keep;
        }

        /// A plain double-ended open boat, clinker-wide amidships with a rising stem and stern: the stand-in
        /// where no scanned boat is loaded. `heel` leans a beached hull on its bilge.
        static void Hull(MeshBuilder mb, Placement b, double heel)
        {
            double L = 6.4 * b.Scale, beam = 0.95 * b.Scale; int ns = 10; var fwd = new V3(Math.Cos(b.Yaw), 0, Math.Sin(b.Yaw)); var port = new V3(-fwd.Z, 0, fwd.X);
            var up = (Up * Math.Cos(heel) + port * Math.Sin(heel)).Norm; port = (port * Math.Cos(heel) - Up * Math.Sin(heel)).Norm;
            var at = b.At + Up * (heel != 0 ? 0.12 * b.Scale : -0.22 * b.Scale);
            V3[] Station(int i)
            {
                double t = i / (double)ns, e = 2 * t - 1, hb = beam * Math.Pow(Math.Max(0, 1 - e * e), 0.55), sheer = (0.62 + 0.42 * e * e + 0.08 * e) * b.Scale, keel = 0.5 * Math.Pow(Math.Abs(e), 3) * b.Scale;
                var o = at + fwd * (e * L / 2);
                return new[] { o + port * hb + up * sheer, o + port * (hb * 0.72) + up * (keel + 0.2 * b.Scale * (1 - e * e)), o + up * keel, o - port * (hb * 0.72) + up * (keel + 0.2 * b.Scale * (1 - e * e)), o - port * hb + up * sheer };
            }
            var prev = Station(0);
            for (int i = 1; i <= ns; i++)
            {
                var cur = Station(i);
                for (int k = 0; k < 4; k++) { mb.Quad(Mat.Timber, prev[k], cur[k], cur[k + 1], prev[k + 1]); mb.Quad(Mat.Timber, prev[k], prev[k + 1], cur[k + 1], cur[k]); }
                prev = cur;
            }
            // thwarts
            foreach (double e in new[] { -0.3, 0.15 }) { double hb = beam * Math.Pow(1 - e * e, 0.55) * 0.95; mb.Box(Mat.Timber, at + fwd * (e * L / 2) + up * (0.45 * b.Scale), port, up, fwd, hb, 0.025, 0.11 * b.Scale); }
        }
    }
}
