// The island's trees as original procedural geometry: four kinds, each with its own outline in mist.
//
//   Pine     a bare leaning bole that the sea wind has bent, the crown in flat wind-combed plates streaming leeward
//   Cypress  a dark narrow spindle, clothed to the foot, its tip a little bent and never quite symmetric
//   Fig      many smooth pale stems from one foot, sprawling low and wide, big lobed leaves; flattens against a wall
//   Oak      an evergreen oak: short, thick, twisted bole, heavy elbowed boughs, a broad dense dark dome
//
// Every tree is one skeleton grown by the same rules as the olive in Plants.cs (paths that turn, wander and
// drift under a tropism, children budding along them), then drawn to a triangle budget set by `detail`:
// about 78,000 x detail^2 triangles, so detail 1 is a hero tree (under 80k) and detail 0.1 a far one (under 1k).
// A quarter goes to wood, thickest limbs first; the rest to leaves. Fewer leaves are made larger, so the
// crown keeps its cover and its outline at every level.
//
// Materials: bark (as the olive's), needle (pine and cypress), broadleaf (fig, oak; ivy uses it too).
// Leaf weights: x per-leaf random, y age (duller), z kind (needle: 0 pine, 1 cypress; broadleaf: 0 oak, 0.5 ivy, 1 fig).
// Leaf UV v runs base (0) to tip (1). Sizes in metres.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public enum TreeKind { Pine, Cypress, Fig, Oak }

    public static class Trees
    {
        public const string Needle = "needle", Broadleaf = "broadleaf";
        static readonly V3 Up = new V3(0, 1, 0);

        public static int Budget(double detail) => (int)(78000 * detail * detail) + 150;

        /// `size` is the height for pine and cypress and the crown span for fig and oak. `wind` is the plan
        /// direction the wind blows toward (the pine leans that way). `wall`, for a fig, is the plan direction
        /// pointing away from the wall it grows against.
        public static void Build(MeshBuilder mb, TreeKind kind, V3 at, double size, Rng r, double detail = 1.0, V2? wind = null, V2? wall = null, bool great = false)
        {
            if (mb.Stand(kind.ToString().ToLowerInvariant(), at, size, wind, great)) return;
            new Builder(mb, kind, at, size, r, Math.Max(0.06, Math.Min(1.0, detail)), wind ?? new V2(1, 0), wall) { great = great }.Run();
        }

        sealed class Limb { public List<V3> P = new List<V3>(); public List<double> R = new List<double>(); public int Level; }
        struct Tip { public V3 At, Dir; public double Size; }

        sealed class Builder
        {
            readonly MeshBuilder mb; readonly TreeKind kind; readonly V3 at; readonly double size, detail; readonly Rng r;
            readonly V3 wind; readonly V3? wallOut; readonly ValueNoise nz;
            readonly List<Limb> limbs = new List<Limb>(); readonly List<Tip> tips = new List<Tip>();
            double phase; public bool great;

            public Builder(MeshBuilder mb, TreeKind kind, V3 at, double size, Rng r, double detail, V2 wind, V2? wall)
            {
                this.mb = mb; this.kind = kind; this.at = at; this.size = size; this.r = r; this.detail = detail;
                var w = wind.Norm; this.wind = new V3(w.X, 0, w.Y);
                if (wall is V2 q) { var n = q.Norm; wallOut = new V3(n.X, 0, n.Y); }
                nz = new ValueNoise(r.NextU()); phase = r.Range(0, 6.28);
            }

            V3 Rand() => new V3(r.Range(-1, 1), r.Range(-1, 1), r.Range(-1, 1));
            static V3 Az(double a, double elev) => new V3(Math.Cos(a) * Math.Cos(elev), Math.Sin(elev), Math.Sin(a) * Math.Cos(elev));

            public void Run()
            {
                switch (kind)
                {
                    case TreeKind.Pine: Pine(); break;
                    case TreeKind.Cypress: Cypress(); break;
                    case TreeKind.Fig: Fig(); break;
                    default: Oak(); break;
                }
                Draw();
            }

            /// Grows one limb from p: turns from d0 toward d1 over the first `turn` of its length, wanders by
            /// `kink`, drifts by `trop` per step; the radius tapers r0 -> r1.
            Limb Grow(V3 p, V3 d0, V3 d1, double len, double r0, double r1, double step, double kink, V3 trop, double turn, int level, double bury = 0)
            {
                var l = new Limb { Level = level };
                int n = Math.Max(2, (int)Math.Round(len / step)); double sl = len / n;
                var d = d0; var wander = new V3(0, 0, 0);
                if (bury > 0) { l.P.Add(p - d0 * bury); l.R.Add(r0); }
                l.P.Add(p); l.R.Add(r0);
                for (int i = 1; i <= n; i++)
                {
                    double t = (double)i / n;
                    if (t <= turn) d = (d0 * (1 - t / turn) + d1 * (t / turn)).Norm;
                    wander = wander * 0.6 + Rand() * kink;
                    d = (d + wander + trop).Norm;
                    if (wallOut is V3 wo)     // a fig pressed to its wall: nothing grows into the stone
                    {
                        double into = V3.Dot(p + d * sl - at, wo);
                        if (into < 0.12) d = (d + wo * (0.12 - into) * 2.5).Norm;
                    }
                    p = p + d * sl; l.P.Add(p); l.R.Add(r0 + (r1 - r0) * Math.Pow(t, 0.8));
                }
                limbs.Add(l); return l;
            }

            static V3 Dir(Limb l, int i) => (l.P[Math.Min(l.P.Count - 1, i + 1)] - l.P[Math.Max(0, i - 1)]).Norm;

            /// A direction leaving `axis` at `angle` from it, at azimuth `a` round it.
            static V3 Off(V3 axis, double angle, double a)
            {
                Frame(axis, out var u, out var v);
                return (axis * Math.Cos(angle) + (u * Math.Cos(a) + v * Math.Sin(a)) * Math.Sin(angle)).Norm;
            }
            static void Frame(V3 t, out V3 u, out V3 v)
            {
                var refv = Math.Abs(t.Y) < 0.9 ? Up : new V3(1, 0, 0);
                u = V3.Cross(refv, t).Norm; v = V3.Cross(t, u);
            }

            // ---------------------------------------------------------------- pine
            void Pine()
            {
                double h = size, R0 = 0.034 * h * r.Range(0.85, 1.15) * (great ? 1.3 : 1);
                double lean = r.Range(0.28, 0.5);
                var d0 = (Up + wind * r.Range(0.02, 0.12) + Rand() * 0.05).Norm; var d1 = (Up + wind * lean * 2.0).Norm;
                // the bole kinks once or twice, where old leaders were lost to a gale
                var trunk = Grow(at - Up * 0.35, d0, d1, h * 0.92, R0, R0 * 0.3, 0.16, 0.065, wind * 0.012 + Up * 0.01, 0.75, 0, 0);
                int n = trunk.P.Count; double golden = r.Range(0, 6.28);
                int tiers = great ? 11 : 5 + r.Int(4);
                for (int i = 0; i < tiers; i++)
                {
                    double t0 = great ? 0.3 : 0.5, t = t0 + (1 - t0) * (i + r.Range(0.1, 0.9)) / tiers;                 // the lower half is bare
                    int k = Math.Min(n - 2, (int)(t * n));
                    golden += 2.4 + r.Range(-0.5, 0.5);
                    var outd = new V3(Math.Cos(golden), 0, Math.Sin(golden));
                    double lee = V3.Dot(outd, wind);                                         // -1 windward .. 1 leeward
                    if (lee < -0.3 && r.Chance(0.6)) { outd = (outd + wind * 1.2).Norm; lee = V3.Dot(outd, wind); }
                    double len = h * (0.24 + 0.2 * (1 - t)) * (0.6 + 0.55 * (lee + 1) / 2) * r.Range(0.8, 1.2) * (great ? 1.45 : 1);
                    double rb = trunk.R[k] * r.Range(0.45, 0.62);
                    var b = Grow(trunk.P[k], (outd + Up * 0.5).Norm, (outd + wind * 0.7 + Up * 0.08).Norm, len, rb, rb * 0.25, 0.14, great ? 0.075 : 0.05, wind * 0.02 - Up * (great ? 0.014 : 0.004), 0.4, 1, trunk.R[k] * 0.6);
                    PinePlate(b, 2);
                }
                PinePlate(trunk, 2, 0.8);
                if (great)
                {
                    // a great old tree: roots like knuckles, running out over the ground and down between the stones
                    int roots = 7; double ra = r.Range(0, 6.28);
                    for (int i = 0; i < roots; i++)
                    {
                        ra += 6.283 / roots + r.Range(-0.3, 0.3); var od = new V3(Math.Cos(ra), 0, Math.Sin(ra));
                        Grow(at + od * (R0 * 0.55) + Up * r.Range(0.25, 0.5), (od - Up * 0.25).Norm, (od - Up * 0.42).Norm, r.Range(1.5, 3.0), R0 * r.Range(0.3, 0.45), 0.03, 0.12, 0.13, new V3(0, 0, 0), 0.7, 1, R0 * 0.3);
                    }
                }
                // one dead snag low on the bole
                if (r.Chance(0.7)) { int k = (int)(n * r.Range(0.3, 0.45)); var a = r.Range(0, 6.28); Grow(trunk.P[k], Az(a, 0.5), Az(a, 0.1), h * 0.07, trunk.R[k] * 0.3, 0.01, 0.1, 0.1, new V3(0, 0, 0), 0.5, 1, trunk.R[k] * 0.6); }
            }

            /// The flat plate of foliage at a pine bough's end: short twigs fanning in a near-level sheet.
            void PinePlate(Limb b, int level, double from = 0.45)
            {
                int n = b.P.Count; double len = Length(b);
                int kids = 5 + r.Int(4);
                for (int i = 0; i < kids; i++)
                {
                    double t = from + (1 - from) * (i + r.Range(0, 1)) / kids; int k = Math.Min(n - 1, (int)(t * n));
                    var ax = Dir(b, k); var flat = new V3(ax.X, 0, ax.Z).Norm;
                    var side = V3.Cross(Up, flat) * (i % 2 == 0 ? 1 : -1);
                    var d = (flat * r.Range(0.3, 1.0) + side * r.Range(0.5, 1.1) + wind * 0.5 + Up * r.Range(0.1, 0.35)).Norm;
                    double l2 = len * r.Range(0.22, 0.4) * (1.2 - 0.5 * t);
                    var c = Grow(b.P[k], d, (d + Up * 0.25).Norm, l2, b.R[k] * 0.5, 0.008, 0.1, 0.07, Up * 0.012 + wind * 0.01, 0.5, level, b.R[k] * 0.5);
                    int m = c.P.Count; int nt = 4 + r.Int(4);
                    for (int j = 0; j < nt; j++) { int q = Math.Min(m - 1, (int)(m * (0.25 + 0.75 * (j + r.Next()) / nt))); tips.Add(new Tip { At = c.P[q], Dir = (Dir(c, q) + Up * 0.5 + Rand() * 0.4).Norm, Size = 1 }); }
                }
                tips.Add(new Tip { At = b.P[n - 1], Dir = (Dir(b, n - 1) + Up * 0.4).Norm, Size = 1.1 });
            }

            // ---------------------------------------------------------------- cypress
            void Cypress()
            {
                double h = size, R0 = 0.022 * h * r.Range(0.9, 1.2), wide = h * r.Range(0.065, 0.095);
                var d0 = (Up + Rand() * 0.04).Norm;
                var trunk = Grow(at - Up * 0.3, d0, (Up + wind * r.Range(0.02, 0.1)).Norm, h * 0.97, R0, 0.012, 0.2, 0.012, wind * 0.0025, 1.0, 0, 0);
                int n = trunk.P.Count; double a = r.Range(0, 6.28);
                double gapA = r.Range(0, 6.28), gapH = r.Range(0.3, 0.7);                    // one bite out of the column, where a bough died
                int shoots = (int)(h * 11);
                for (int i = 0; i < shoots; i++)
                {
                    double t = 0.04 + 0.95 * Math.Pow((i + r.Next()) / shoots, 0.9); int k = Math.Min(n - 2, (int)(t * n));
                    a += 2.39996 + r.Range(-0.3, 0.3);
                    // the spindle: widest a third of the way up, drawn to a long point, ragged everywhere
                    double prof = Math.Pow(Math.Sin(Math.PI * Math.Pow(t, 0.62)), 0.8) * (0.75 + 0.5 * nz.At3(Math.Cos(a) * 1.3, t * 7, Math.Sin(a) * 1.3));
                    double da = Math.Abs(Math.IEEERemainder(a - gapA, 2 * Math.PI));
                    if (da < 0.7 && Math.Abs(t - gapH) < 0.09) prof *= 0.35;
                    double reach = wide * prof * r.Range(0.75, 1.15); if (reach < 0.05) reach = 0.05;
                    var outd = new V3(Math.Cos(a), 0, Math.Sin(a));
                    // shoots leave almost level and turn straight up, hugging the column
                    double rb = Math.Min(trunk.R[k] * 0.4, 0.02);
                    var c = Grow(trunk.P[k], (outd + Up * 0.5).Norm, (Up * 3.2 + outd * 0.3).Norm, reach * 2.6, rb, 0.004, 0.12, 0.05, Up * 0.03, reach / (reach * 2.6) + 0.1, 1, trunk.R[k] * 0.5);
                    int m = c.P.Count;
                    for (int j = 1; j < m; j += 2) tips.Add(new Tip { At = c.P[j] + outd * (0.04 * r.Next()), Dir = (Dir(c, j) + outd * 0.45 + Rand() * 0.25).Norm, Size = 0.8 + 0.5 * r.Next() });
                }
                tips.Add(new Tip { At = trunk.P[n - 1], Dir = Dir(trunk, n - 1), Size = 1 });
            }

            // ---------------------------------------------------------------- fig
            void Fig()
            {
                double span = size, R0 = 0.035 * span * r.Range(0.85, 1.15);
                int stems = 3 + r.Int(4); double a0 = r.Range(0, 6.28);
                for (int s = 0; s < stems; s++)
                {
                    double a = a0 + 6.283 * s / stems + r.Range(-0.4, 0.4);
                    var outd = new V3(Math.Cos(a), 0, Math.Sin(a));
                    if (wallOut is V3 wo && V3.Dot(outd, wo) < 0) outd = (outd - wo * (2 * V3.Dot(outd, wo))).Norm;   // fan along and out from the wall
                    double rb = R0 * r.Range(0.6, 1.0), len = span * 0.55 * r.Range(0.7, 1.1);
                    var foot = at + outd * (R0 * 0.9) - Up * 0.25;
                    // stems lean out low, run nearly level, then lift at the ends
                    var st = Grow(foot, (Up + outd * 0.5).Norm, (outd + Up * r.Range(0.15, 0.6)).Norm, len, rb, rb * 0.3, 0.14, 0.06, Up * 0.02, 0.35, 0, 0);
                    FigKids(st, 1);
                }
            }
            void FigKids(Limb p, int level)
            {
                int n = p.P.Count; double len = Length(p);
                int kids = level == 1 ? 4 + r.Int(3) : 2 + r.Int(3);
                for (int i = 0; i < kids; i++)
                {
                    double t = 0.3 + 0.7 * (i + r.Next()) / kids; int k = Math.Min(n - 1, (int)(t * n));
                    var d = Off(Dir(p, k), r.Range(0.5, 1.1), r.Range(0, 6.28)); d = (d + Up * 0.35).Norm;
                    double rb = p.R[k] * r.Range(0.5, 0.7), l2 = len * r.Range(0.35, 0.6);
                    var c = Grow(p.P[k], d, (d + Up * 0.5).Norm, l2, rb, 0.01, 0.12, 0.08, Up * 0.03, 0.6, level, p.R[k] * 0.5);
                    if (level < 3) FigKids(c, level + 1);
                    int m = c.P.Count;
                    // the leaves stand on the outer third of each shoot, on long stalks
                    for (int j = Math.Max(1, m / 2); j < m; j++)
                        tips.Add(new Tip { At = c.P[j], Dir = (Off(Dir(c, j), 1.1, r.Range(0, 6.28)) + Up * 0.3).Norm, Size = r.Range(0.75, 1.25) });
                }
            }

            // ---------------------------------------------------------------- evergreen oak
            void Oak()
            {
                double span = size, R0 = 0.055 * span * r.Range(0.85, 1.15), forkH = span * r.Range(0.16, 0.26);
                double la = r.Range(0, 6.28); var leanD = new V3(Math.Cos(la), 0, Math.Sin(la));
                // a short bole with a hard twist in it
                var trunk = Grow(at - Up * 0.4, (Up + leanD * 0.35).Norm, (Up - leanD * 0.3).Norm, forkH + 0.4, R0 * 1.15, R0 * 0.85, 0.1, 0.07, new V3(0, 0, 0), 0.9, 0, 0);
                int n = trunk.P.Count; int boughs = 3 + r.Int(3); double a0 = r.Range(0, 6.28);
                for (int b = 0; b < boughs; b++)
                {
                    double a = a0 + 6.283 * b / boughs + r.Range(-0.5, 0.5); int k = n - 1 - r.Int(Math.Max(1, n / 3));
                    double rb = R0 * r.Range(0.45, 0.7), len = span * 0.5 * r.Range(0.75, 1.1);
                    // boughs elbow: out nearly level, then up
                    var l = Grow(trunk.P[k], Az(a, r.Range(0.15, 0.6)), Az(a + r.Range(-0.8, 0.8), r.Range(0.5, 1.0)), len, rb, rb * 0.35, 0.12, 0.11, Up * 0.01, 0.55, 1, R0 * 0.6);
                    OakKids(l, 2);
                }
            }
            void OakKids(Limb p, int level)
            {
                int n = p.P.Count; double len = Length(p);
                int kids = level == 2 ? 4 + r.Int(3) : 3 + r.Int(2);
                for (int i = 0; i < kids; i++)
                {
                    double t = 0.3 + 0.7 * (i + r.Next()) / kids; int k = Math.Min(n - 1, (int)(t * n));
                    var d = Off(Dir(p, k), r.Range(0.6, 1.2), r.Range(0, 6.28));
                    if (d.Y < -0.1) d = new V3(d.X, -d.Y * 0.5, d.Z).Norm;
                    double rb = p.R[k] * r.Range(0.45, 0.68), l2 = len * r.Range(0.45, 0.7);
                    var c = Grow(p.P[k], d, (d + Rand() * 0.6 + Up * 0.25).Norm, l2, rb, 0.006, 0.11, 0.12, Up * 0.008, 0.6, level, p.R[k] * 0.5);
                    if (level < 4) OakKids(c, level + 1);
                    else { int m = c.P.Count; for (int j = 1; j < m; j++) tips.Add(new Tip { At = c.P[j], Dir = (Dir(c, j) + Rand() * 0.7).Norm, Size = r.Range(0.8, 1.2) }); }
                }
                if (level >= 3) tips.Add(new Tip { At = p.P[n - 1], Dir = Dir(p, n - 1), Size = 1.1 });
            }

            static double Length(Limb l) { double s = 0; for (int i = 1; i < l.P.Count; i++) s += (l.P[i] - l.P[i - 1]).Len; return s; }

            // ---------------------------------------------------------------- drawing to the budget
            void Draw()
            {
                int budget = Budget(detail); int woodBudget = budget / 4;
                var bark = mb.Of(Mat.Bark);
                limbs.Sort((x, y) => { int c = y.R[0].CompareTo(x.R[0]); return c != 0 ? c : x.Level.CompareTo(y.Level); });
                int used = 0;
                foreach (var l in limbs)
                {
                    int seg = l.R[0] > 0.12 ? 12 : l.R[0] > 0.05 ? 8 : l.R[0] > 0.02 ? 5 : 3;
                    seg = Math.Max(3, (int)Math.Round(seg * Math.Min(1.0, 0.45 + detail * 0.6)));
                    int stride = detail >= 0.7 ? 1 : detail >= 0.35 ? 2 : detail >= 0.18 ? 3 : 5;
                    if (l.Level == 0 && stride > 3) stride = 3;
                    int rings = (l.P.Count - 1 + stride - 1) / stride;
                    int cost = rings * seg * 2;
                    if (used + cost > woodBudget) { if (l.Level == 0 && used == 0) { seg = 3; stride = Math.Max(stride, (l.P.Count - 1) / 6 + 1); } else continue; }
                    used += Tube(bark, l, seg, stride);
                }
                Leaves(budget - used);
            }

            int Tube(Part part, Limb l, int seg, int stride)
            {
                int i0 = part.P.Count, rings = 0; double vv = 0; V3 prev = l.P[0];
                double tiles = Math.Max(1, Math.Round(2 * Math.PI * l.R[0] / Plants.BarkTile));
                bool smooth = kind == TreeKind.Fig;
                for (int i = 0; i < l.P.Count; i += (i + stride >= l.P.Count && i != l.P.Count - 1) ? l.P.Count - 1 - i : stride)
                {
                    var p = l.P[i]; vv += (p - prev).Len; prev = p;
                    Frame(Dir(l, i), out var u, out var v);
                    double rad = l.R[i];
                    for (int j = 0; j <= seg; j++)
                    {
                        double a = 2 * Math.PI * j / seg; var n = u * Math.Cos(a) + v * Math.Sin(a);
                        double rr = rad;
                        if (l.Level == 0)
                        {
                            double hgt = p.Y - at.Y;
                            // root flare and the bole's own unevenness: ribs, a swell here and there
                            double flare = hgt < 0.6 ? 1 + 0.55 * Math.Pow(Math.Max(0, 1 - hgt / 0.6), 2) * (0.6 + 0.4 * Math.Sin(a * 4 + phase)) : 1;
                            double lump = smooth ? 0.06 : 0.2;
                            rr = rad * flare * (1 + lump * (nz.At3(n.X * 1.7 + 5, hgt * 1.6, n.Z * 1.7) - 0.5) + (smooth ? 0 : 0.05 * Math.Sin(a * 7 + hgt * 2 + phase)));
                        }
                        part.P.Add(p + n * rr); part.N.Add(n); part.UV.Add(new V2(tiles * j / seg, vv / Plants.BarkTile));
                        double young = Math.Max(0, Math.Min(1, 1 - rad / 0.03)); if (smooth) young = Math.Max(young, 0.55);
                        part.W.Add(new V3(0, Math.Max(0, 1 - (p.Y - at.Y) / 0.5) * 0.7, young));
                    }
                    rings++;
                    if (i == l.P.Count - 1) break;
                }
                int w = seg + 1, tris = 0;
                for (int k = 0; k + 1 < rings; k++)
                    for (int j = 0; j < seg; j++)
                    {
                        int a0 = i0 + k * w + j, a1 = a0 + 1, b0 = a0 + w, b1 = b0 + 1;
                        part.Tri.Add(a0); part.Tri.Add(a1); part.Tri.Add(b0); part.Tri.Add(a1); part.Tri.Add(b1); part.Tri.Add(b0); tris += 2;
                    }
                return tris;
            }

            void Leaves(int budget)
            {
                if (tips.Count == 0 || budget < 8) return;
                // what a hero tree carries at each tip, in triangles and in size
                int per; double len, wid; string mat; double zk;
                switch (kind)
                {
                    case TreeKind.Pine: per = 120; len = 0.21; wid = 0.034; mat = Needle; zk = 0; break;
                    case TreeKind.Cypress: per = 30; len = 0.20; wid = 0.085; mat = Needle; zk = 1; break;
                    case TreeKind.Fig: per = 3; len = 0.22; wid = 0.2; mat = Broadleaf; zk = 1; break;
                    default: per = 22; len = 0.085; wid = 0.05; mat = Broadleaf; zk = 0; break;
                }
                int triPer = kind == TreeKind.Fig ? 3 : 1;
                double want = (double)tips.Count * per * triPer;
                double have = Math.Min(want, budget);
                double grow = Math.Min(9.0, Math.Sqrt(want / have));           // fewer leaves, each larger
                double perTip = have / triPer / tips.Count;
                var part = mb.Of(mat); double acc = r.Next();
                foreach (var tp in tips)
                {
                    acc += perTip; int n = (int)acc; acc -= n;
                    double shoot = r.Next();
                    // at a distance one big leaf stands for a whole spray, so it sits out where the spray would be
                    double spread = Math.Min(kind == TreeKind.Cypress ? 0.12 : 0.45, (grow - 1) * len * 0.5);
                    for (int i = 0; i < n; i++)
                    {
                        double s = tp.Size * grow * r.Range(0.75, 1.25);
                        var basep = tp.At + Rand() * (spread + (kind == TreeKind.Oak ? 0.12 : kind == TreeKind.Fig ? 0.1 : kind == TreeKind.Pine ? 0.16 : 0.05));
                        V3 d;
                        if (kind == TreeKind.Pine) d = (tp.Dir + Rand() * 0.75 + Up * 0.25).Norm;                 // a bottle-brush of needles, lifted
                        else if (kind == TreeKind.Cypress) d = (tp.Dir + Rand() * 0.35).Norm;                      // pressed, upswept sprays
                        else if (kind == TreeKind.Fig) d = (tp.Dir + Rand() * 0.6 - Up * 0.25).Norm;               // big blades held out and a little down
                        else d = (tp.Dir + Rand() * 1.1).Norm;
                        var side = V3.Cross(d, (Up + Rand() * (kind == TreeKind.Fig ? 0.3 : 0.9)).Norm).Norm;
                        var w3 = new V3(r.Next(), r.Next() * r.Next(), zk * 0.999 + 0 * shoot);
                        if (kind == TreeKind.Fig) FigLeaf(part, basep, d, side, len * s, wid * s, w3);
                        else Blade(part, basep, d, side, len * s, wid * s, w3);
                    }
                }
            }
        }

        /// One leaf as one triangle: base, widest a third of the way along, tip.
        public static void Blade(Part part, V3 b, V3 d, V3 side, double len, double wid, V3 w)
        {
            int i = part.P.Count; var n = V3.Cross(side, d).Norm;
            var p0 = b - side * (wid * 0.5) + d * (len * 0.3); var p1 = b + side * (wid * 0.5) + d * (len * 0.22); var p2 = b + d * len;
            // upper face toward `n`; winding b' -> p1 -> p2 gives Cross(side, d)
            part.P.Add(p0); part.P.Add(p1); part.P.Add(p2);
            part.N.Add(n); part.N.Add(n); part.N.Add(n);
            part.UV.Add(new V2(0, 0.25)); part.UV.Add(new V2(1, 0.25)); part.UV.Add(new V2(0.5, 1));
            part.W.Add(w); part.W.Add(w); part.W.Add(w);
            part.Tri.Add(i); part.Tri.Add(i + 1); part.Tri.Add(i + 2);
        }

        /// A broad lobed leaf: a middle lobe and two side lobes splayed from the stalk's end, slightly cupped.
        public static void FigLeaf(Part part, V3 b, V3 d, V3 side, double len, double wid, V3 w)
        {
            var n = V3.Cross(side, d).Norm;
            for (int k = -1; k <= 1; k++)
            {
                var dk = (d + side * (0.75 * k)).Norm; var sk = V3.Cross(dk, n).Norm;
                double l = len * (k == 0 ? 1.0 : 0.72);
                int i = part.P.Count;
                var p0 = b - sk * (wid * 0.3) + dk * (l * 0.35) - n * (0.04 * l); var p1 = b + sk * (wid * 0.3) + dk * (l * 0.35) - n * (0.04 * l); var p2 = b + dk * l - n * (0.1 * l * Math.Abs(k));
                var fn = V3.Cross(p1 - p0, p2 - p0).Norm;
                part.P.Add(p0); part.P.Add(p1); part.P.Add(p2);
                part.N.Add(fn); part.N.Add(fn); part.N.Add(fn);
                part.UV.Add(new V2(0, 0.3)); part.UV.Add(new V2(1, 0.3)); part.UV.Add(new V2(0.5, 1));
                part.W.Add(w); part.W.Add(w); part.W.Add(w);
                part.Tri.Add(i); part.Tri.Add(i + 1); part.Tri.Add(i + 2);
            }
        }
    }
}
