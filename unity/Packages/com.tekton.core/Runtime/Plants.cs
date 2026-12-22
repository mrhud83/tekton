// Planting as real geometry, never cards and never pictures of leaves.
//
// Olive: a massive fluted bole with root flare, hollows and fused secondary stems; heavy boughs that
// fork five levels down to twigs; and a crown of individual narrow leaf blades set in opposite pairs
// along the twigs, upper face toward the twig tip, so the pale undersides show where sprays hang.
// Dry grass: dense clumps of bent, tapered blades with taller seed stalks, laid as drifts.
//
// Vertex weights (the "Color" attribute the look shaders read):
//   bark   x cavity (hollows go dark)   y ground dust near the foot   z young wood (pale, smooth twigs)
//   leaf   x per-leaf random            y age (older, duller)         z per-shoot random
//   grass  x per-blade random           y per-clump random            z seed head
// UVs: bark u runs round the limb in whole tiles of BarkTile metres and v along it in metres;
// leaf and grass v runs base (0) to tip (1).
// Everything is drawn from the Rng passed in. `detail` (1 = hero) scales ring segments and leaf count;
// fewer leaves are made larger so the crown keeps its cover, which is what the LODs use. Sizes in metres.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public static class Plants
    {
        public const double BarkTile = 0.7;
        static readonly V3 Up = new V3(0, 1, 0);

        // ------------------------------------------------------------------ olive

        /// An olive whose crown spans about `span` metres. About 150k triangles at span 6, detail 1
        /// (some 105k leaves, one triangle each, the rest wood), which holds from 5 m out. From detail 1.5
        /// the leaves are keeled four-vertex blades for views closer than that (detail 2: about 250k).
        public static void Olive(MeshBuilder mb, V3 at, double span, Rng r, double detail = 1.0)
        {
            if (mb.Stand("olive", at, span)) return;
            new OliveBuilder(mb, at, span, r, Math.Max(0.08, detail)).Build();
        }

        sealed class OliveBuilder
        {
            readonly MeshBuilder mb; readonly V3 at; readonly double span, k, detail; readonly Rng r;
            readonly Part bark, leaf; readonly ValueNoise nz;
            readonly List<(List<V3> path, double from, double rnd)> shoots = new List<(List<V3>, double, double)>();
            double R0, forkH, golden; V3 crownC;
            // the hollows and burls of the bole: azimuth, height, half sizes, depth (negative = burl)
            readonly List<(double a, double h, double da, double dh, double depth)> marks = new List<(double, double, double, double, double)>();
            double rootPhase; int roots;
            // crown character, per tree
            double droop, openness, countK, clear; bool keeled;

            public OliveBuilder(MeshBuilder mb, V3 at, double span, Rng r, double detail)
            {
                this.mb = mb; this.at = at; this.span = span; this.r = r; this.detail = detail; k = span / 6.0;
                bark = mb.Of(Mat.Bark); leaf = mb.Of(Mat.Leaf); nz = new ValueNoise(r.NextU());
            }

            public void Build()
            {
                R0 = r.Range(0.36, 0.48) * Math.Pow(k, 0.8);
                forkH = r.Range(1.25, 1.9) * Math.Pow(k, 0.6);
                double la = r.Range(0, 2 * Math.PI), lean = r.Range(0.03, 0.3);
                var leanDir = new V3(Math.Cos(la), 0, Math.Sin(la));
                double p1 = r.Range(0, 6.28), p2 = r.Range(0, 6.28), wob = r.Range(0.05, 0.12) * k;
                roots = 4 + r.Int(4); rootPhase = r.Range(0, 6.28); golden = r.Range(0, 6.28);
                droop = r.Range(0.6, 1.4); openness = r.Range(0.85, 1.2); countK = Math.Pow(k, 0.66);
                clear = forkH * r.Range(0.85, 1.1) + 0.15;   // the browse line: nothing leafy hangs below it
                int hollows = 1 + r.Int(3);
                for (int i = 0; i < hollows; i++) marks.Add((r.Range(0, 6.28), r.Range(0.15, 0.8) * forkH, r.Range(0.35, 0.7), r.Range(0.25, 0.6) * forkH * 0.6, r.Range(0.45, 0.7)));
                int burls = 2 + r.Int(4);
                for (int i = 0; i < burls; i++) marks.Add((r.Range(0, 6.28), r.Range(0.1, 1.0) * forkH, r.Range(0.25, 0.5), r.Range(0.12, 0.25), -r.Range(0.15, 0.4)));

                V3 Axis(double h) { double hp = Math.Max(h, 0); return at + Up * h + leanDir * (lean * hp + 0.06 * hp * hp * lean) + new V3(Math.Sin(hp * 2.1 + p1) - Math.Sin(p1), 0, Math.Cos(hp * 1.7 + p2) - Math.Cos(p2)) * wob; }

                int nBoughs = 2 + r.Int(3);                     // 2..4 from the fork, the leader included
                int fused = r.Chance(0.75) ? 1 + r.Int(2) : 0;  // stems that rise beside the bole and fuse with it
                double az0 = r.Range(0, 6.28);
                int total = nBoughs + fused;
                crownC = Axis(forkH) + Up * (span * 0.28) + leanDir * (lean * span * 0.2);

                // the bole, running on as the leading bough
                {
                    var P = new List<V3>(); var R = new List<double>();
                    double step = 0.085;
                    for (double h = -0.4; h < forkH; h += step) { P.Add(Axis(h)); R.Add(R0 * (1 - 0.14 * Math.Max(0, h) / forkH)); }
                    int trunkEnd = P.Count;
                    var d = BoughDir(az0, r.Range(0.55, 1.0));
                    double len = span * 0.5 * r.Range(0.8, 1.05);
                    Grow(P, R, (P[P.Count - 1] - P[P.Count - 3]).Norm, d, len, R0 * 0.86, R0 * r.Range(0.5, 0.6), 0.022 * k, 0.11, 0.15, Up * 0.012, 0.35);
                    Wood(P, R, 0, true);
                    Children(P, R, 1, trunkEnd + 2);
                }
                for (int b = 1; b < total; b++)
                {
                    bool fromGround = b >= nBoughs;
                    double az = az0 + 2 * Math.PI * b / total + r.Range(-0.45, 0.45);
                    var outd = new V3(Math.Cos(az), 0, Math.Sin(az));
                    var P = new List<V3>(); var R = new List<double>();
                    double rb = R0 * r.Range(0.48, 0.68), len = span * 0.5 * r.Range(0.75, 1.05);
                    V3 d0; int from;
                    if (fromGround)
                    {
                        // a secondary stem: starts beside the bole, half buried in it, and peels away higher up
                        double off = R0 * r.Range(0.5, 0.8), top = forkH * r.Range(0.45, 0.8);
                        rb = R0 * r.Range(0.42, 0.6);
                        for (double h = -0.4; h < top; h += 0.085) { double t = Math.Max(0, h) / top; P.Add(Axis(h) + outd * (off * (1 + 0.5 * t * t))); R.Add(rb * (1 - 0.1 * t)); }
                        d0 = (P[P.Count - 1] - P[P.Count - 3]).Norm; from = P.Count + 2;
                    }
                    else
                    {
                        double h0 = forkH * r.Range(0.55, 0.92);
                        for (int i = 0; i < 4; i++) { double h = h0 - 0.3 + i * 0.1; P.Add(Axis(h) + outd * (R0 * 0.3 * i / 3.0)); R.Add(rb); }
                        d0 = (Up + outd * 0.4).Norm; from = 6;
                    }
                    Grow(P, R, d0, BoughDir(az, r.Range(0.35, 0.85)), len, rb, rb * 0.85, 0.022 * k, 0.11, 0.15, Up * 0.012, 0.4);
                    Wood(P, R, 0, true);
                    Children(P, R, 1, from);
                }
                Foliage();
            }

            V3 BoughDir(double az, double elev) => new V3(Math.Cos(az) * Math.Cos(elev), Math.Sin(elev), Math.Sin(az) * Math.Cos(elev));

            /// Extends a path: turns from d0 toward d1 over the first `turn` of the length, wanders by `kink`,
            /// drifts by `trop` per step. Radius runs rA -> rB over the first fifth, then tapers to rEnd.
            void Grow(List<V3> P, List<double> R, V3 d0, V3 d1, double len, double rA, double rB, double rEnd, double step, double kink, V3 trop, double turn)
            {
                int n = Math.Max(2, (int)Math.Round(len / step)); double sl = len / n;
                var p = P.Count > 0 ? P[P.Count - 1] : at; var d = d0;
                var wander = new V3(0, 0, 0);
                for (int i = 1; i <= n; i++)
                {
                    double t = (double)i / n;
                    if (t <= turn) d = (d0 * (1 - t / turn) + d1 * (t / turn)).Norm;
                    wander = wander * 0.6 + Rand() * kink;
                    d = (d + wander + trop).Norm; p = p + d * sl;
                    P.Add(p);
                    R.Add(t < 0.2 ? rA + (rB - rA) * (t / 0.2) : rB + (rEnd - rB) * Math.Pow((t - 0.2) / 0.8, 0.85));
                }
            }

            V3 Rand() => new V3(r.Range(-1, 1), r.Range(-1, 1), r.Range(-1, 1));

            // per level: 1 bough, 2 branch, 3 sub-branch, 4 spray (leafy), 5 twig (leafy)
            static readonly double[] Kink = { 0, 0.15, 0.2, 0.22, 0.2, 0.15 };
            static readonly double[] Step = { 0, 0.11, 0.14, 0.18, 0.2, 0.11 };
            static readonly double[] T0 = { 0, 0.3, 0.2, 0.12, 0.1, 0 };

            void Children(List<V3> P, List<double> R, int level, int from)
            {
                int child = level + 1; if (child > 5) return;
                double baseN = level == 1 ? 7.0 : level == 2 ? 6.0 : level == 3 ? 5.0 : 1.2;
                int n = Math.Max(1, (int)Math.Round(baseN * (level <= 3 ? countK : 1) * r.Range(0.8, 1.2)));
                int span0 = P.Count - 1 - from; if (span0 < 1) return;
                double phi = golden + r.Range(0, 6.28);
                for (int c = 0; c <= n; c++)
                {
                    bool tip = c == n;
                    double t = tip ? 1 : T0[level] + (1 - T0[level]) * Math.Pow((c + r.Next()) / n, level >= 3 ? 0.6 : 0.8);
                    int i = Math.Min(P.Count - 1, from + (int)Math.Round(t * span0));
                    var pd = (P[Math.Min(i + 1, P.Count - 1)] - P[Math.Max(i - 1, 0)]).Norm;
                    Frame(pd, out var u, out var v);
                    phi += 2.39996 + r.Range(-0.5, 0.5);
                    double th = tip ? r.Range(0, 0.25) : child == 2 ? r.Range(0.7, 1.25) : child == 3 ? r.Range(0.55, 1.1) : r.Range(0.45, 1.0);
                    var d = (pd * Math.Cos(th) + (u * Math.Cos(phi) + v * Math.Sin(phi)) * Math.Sin(th)).Norm;
                    double len, r0, rEnd; V3 trop;
                    var outw = P[i] - crownC; outw = new V3(outw.X, outw.Y * 0.5, outw.Z).Norm;
                    switch (child)
                    {
                        case 2:
                            if (d.Y < 0.05) d = new V3(d.X, 0.05 + Math.Abs(d.Y) * 0.4, d.Z).Norm;
                            len = 1.8 * k * openness * r.Range(0.7, 1.25) * (1 - 0.35 * t); r0 = Math.Min(R[i] * 0.7, 0.06 * k); rEnd = 0.009; trop = Up * 0.03 + outw * 0.05; break;
                        case 3:
                            if (d.Y < -0.3) d = new V3(d.X, -0.3, d.Z).Norm;
                            len = 0.75 * Math.Pow(k, 0.7) * openness * r.Range(0.7, 1.25) * (1 - 0.3 * t); r0 = Math.Min(R[i] * 0.7, 0.022); rEnd = 0.0045; trop = outw * 0.06 - Up * (0.018 * droop * Clamp01((P[i].Y - at.Y - clear) / 0.8)); break;
                        case 4:
                            len = 0.4 * r.Range(0.7, 1.3) * (1 - 0.25 * t); r0 = Math.Min(R[i] * 0.75, 0.0075); rEnd = 0.0022; trop = outw * 0.06 + Up * (0.05 - 0.07 * droop); break;
                        default:
                            len = 0.22 * r.Range(0.7, 1.3); r0 = Math.Min(R[i] * 0.8, 0.0036); rEnd = 0.0012; trop = outw * 0.04 + Up * (0.06 - 0.07 * droop); break;
                    }
                    if (child >= 4 && P[i].Y - at.Y < clear - 0.5 + 0.9 * nz.At(P[i].X * 0.9, P[i].Z * 0.9)) continue;
                    var cp = new List<V3> { P[i] }; var cr = new List<double> { r0 };
                    Grow(cp, cr, d, d, len, r0, r0 * 0.9, rEnd, Step[child], Kink[child], trop, 0.0);
                    Wood(cp, cr, child, false);
                    if (child >= 4) shoots.Add((cp, child == 4 ? 0.22 : 0.05, r.Next()));
                    Children(cp, cr, child, 0);
                }
            }

            static void Frame(V3 t, out V3 u, out V3 v)
            {
                var a = Math.Abs(t.Y) < 0.9 ? new V3(0, 1, 0) : new V3(1, 0, 0);
                u = V3.Cross(a, t).Norm; v = V3.Cross(t, u).Norm;
            }

            /// A limb as a tube with a ring per path point. Thick limbs are fluted (creases that twist with
            /// length), and the bole takes the root flare, hollows and burls.
            void Wood(List<V3> P, List<double> R, int level, bool bole)
            {
                double rMax = R[0];
                int seg = level == 0 ? (int)Math.Round((14 + rMax * 100) * Math.Sqrt(detail)) : level == 1 ? 0 : level == 2 ? 5 : 3;
                if (level == 1) seg = Math.Max(7, (int)Math.Round((8 + rMax * 90) * Math.Sqrt(detail)));
                if (level == 0) seg = Math.Max(10, seg);
                if (level >= 4 && detail < 0.5) return;            // far LODs: leaves carry the twigs
                if (level == 5) return;                             // twigs are thinner than a pixel at 5 m: their leaves draw them
                int tiles = Math.Max(1, (int)Math.Round(2 * Math.PI * rMax / BarkTile));
                double uSpan = tiles * BarkTile, vOff = r.Range(0, 5), twist = r.Range(-0.9, 0.9), sx = r.Range(0, 50), young = level >= 4 ? 1 : level == 3 ? 0.55 : 0;
                int i0 = bark.P.Count; double L = 0; V3 side = new V3(1, 0, 0);
                for (int i = 0; i < P.Count; i++)
                {
                    var t = (i < P.Count - 1 ? P[i + 1] - P[i] : P[i] - P[i - 1]).Norm;
                    if (i > 0) L += (P[i] - P[i - 1]).Len;
                    var sd = V3.Cross(t, side); if (sd.Len < 1e-3) sd = V3.Cross(t, new V3(0, 0, 1));
                    side = V3.Cross(sd.Norm, t).Norm; var bi = V3.Cross(t, side).Norm;
                    double h = P[i].Y - at.Y, rad = R[i];
                    double fl = Clamp01((rad - 0.035) / 0.2) * 0.6;
                    for (int s = 0; s <= seg; s++)
                    {
                        double a = 2 * Math.PI * (s % seg) / seg; var dir = side * Math.Cos(a) + bi * Math.Sin(a);
                        double mult = 1, cav = 0;
                        if (seg >= 7)
                        {
                            double q = a + twist * L, cx = Math.Cos(q), sy = Math.Sin(q);
                            double ridge = Math.Abs(2 * nz.At3(cx * 1.25 + 7.3 + sx, sy * 1.25 + 3.1, L * 0.5) - 1);
                            double n2 = nz.At3(cx * 3.3 + 1.7 + sx, sy * 3.3 + 9.2, L * 1.6), n3 = nz.At3(cx * 7 + 4 + sx, sy * 7 + 2, L * 4.5);
                            mult = 1 + fl * ((Math.Pow(ridge, 0.55) - 0.5) * 0.95 + (n2 - 0.5) * 0.6) + (n3 - 0.5) * 0.2 * Clamp01(rad / 0.08);
                            cav = fl * Clamp01(0.35 - ridge) * 1.2;      // the creases hold shadow and dirt
                        }
                        if (bole && h < forkH * 1.15)
                        {
                            // world azimuth, so the roots and hollows of fused stems line up with the bole's
                            double wa = Math.Atan2(dir.Z, dir.X), hp = Math.Max(h, -0.1);
                            double flare = 0.6 * Math.Exp(-(hp + 0.1) / 0.4);
                            double lobe = Math.Pow(Math.Max(0, Math.Cos(roots * 0.5 * (wa - rootPhase) + 0.8 * Math.Sin(wa * 2 + rootPhase))), 2);
                            double root = Math.Exp(-(hp + 0.1) / 0.2) * (0.25 + 1.0 * lobe) * (0.75 + 0.5 * nz.At(wa * 2.2 + sx, 0.5));
                            mult *= 1 + flare + root;
                            foreach (var m in marks)
                            {
                                double da = Math.IEEERemainder(wa - m.a, 2 * Math.PI) / m.da, dh = (h - m.h) / m.dh, w = 1 - (da * da + dh * dh);
                                if (w <= 0) continue;
                                w = w * w * (3 - 2 * w);
                                if (m.depth > 0) { double ww = Clamp01(w * 1.8); mult *= 1 - m.depth * ww; cav = Math.Max(cav, Clamp01(w * 2.2 - 0.3)); }
                                else mult *= 1 - m.depth * w;
                            }
                        }
                        bark.P.Add(P[i] + dir * (rad * mult)); bark.N.Add(dir);
                        bark.UV.Add(new V2((double)s / seg * uSpan, L + vOff));
                        bark.W.Add(new V3(Clamp01(cav), Clamp01(Math.Exp(-Math.Max(h, 0) / 0.35)) * (level <= 1 ? 1 : 0), young));
                    }
                }
                int w1 = seg + 1;
                for (int i = 0; i + 1 < P.Count; i++) for (int s = 0; s < seg; s++)
                    {
                        int q = i0 + i * w1 + s, q2 = q + w1;
                        bark.Tri.Add(q); bark.Tri.Add(q + 1); bark.Tri.Add(q2 + 1); bark.Tri.Add(q); bark.Tri.Add(q2 + 1); bark.Tri.Add(q2);
                    }
            }

            /// Leaves in opposite pairs along every shoot, each pair turned a quarter from the last.
            void Foliage()
            {
                double total = 0;
                foreach (var s in shoots) total += Length(s.path) * (1 - s.from);
                if (total <= 0) return;
                keeled = detail >= 1.5;
                double target = Math.Min(112000, 104000 * k * k) * detail * (keeled ? 0.5 : 1) - 2 * shoots.Count;
                double perM = Math.Max(4, Math.Min(135, target / total));
                double scale = Math.Max(keeled ? 1.1 : 1.3, Math.Min(4.5, (keeled ? 1.1 : 1.3) * Math.Sqrt(125 / perM)));
                double gap = 2 / perM;
                foreach (var s in shoots)
                {
                    var P = s.path; double len = Length(P), phase = r.Range(0, 6.28); int pair = 0;
                    for (double d = len * s.from + r.Range(0, gap); d <= len; d += gap * r.Range(0.75, 1.25), pair++)
                    {
                        var p = Sample(P, d, out var dir); Frame(dir, out var u, out var v);
                        if (p.Y - at.Y < clear - 0.7 + 1.1 * nz.At(p.X * 0.9, p.Z * 0.9)) continue;
                        double a = phase + pair * (Math.PI / 2) + r.Range(-0.4, 0.4);
                        for (int sd = 0; sd < 2; sd++)
                        {
                            double aa = a + sd * Math.PI + r.Range(-0.3, 0.3), open = r.Range(0.6, 1.15);
                            var rad = u * Math.Cos(aa) + v * Math.Sin(aa);
                            var ld = (dir * Math.Cos(open) + rad * Math.Sin(open) - Up * r.Range(0.0, 0.3)).Norm;
                            Leaf(p, ld, dir, r.Range(0.048, 0.074) * scale, s.rnd);
                        }
                    }
                    // the terminal pair
                    var e = P[P.Count - 1]; var ed = (e - P[P.Count - 2]).Norm; Frame(ed, out var eu, out var ev);
                    Leaf(e, (ed + eu * 0.35).Norm, ed, r.Range(0.042, 0.062) * scale, s.rnd);
                    Leaf(e, (ed - eu * 0.35).Norm, ed, r.Range(0.042, 0.062) * scale, s.rnd);
                }
            }

            /// One narrow blade as a single triangle (base, the widest point a little before the middle, tip),
            /// upper face toward the twig tip. At 5 m a leaf is under two pixels wide, so one triangle each
            /// buys twice the leaves of a keeled quad, and the count is what makes the crown read as olive.
            void Leaf(V3 b, V3 d, V3 twig, double len, double shootRnd)
            {
                if (keeled) { LeafQuad(b, d, twig, len, shootRnd); return; }
                var n = twig - d * V3.Dot(twig, d); if (n.Len < 1e-3) n = V3.Cross(d, new V3(0.3, 1, 0.2));
                n = n.Norm; var s = V3.Cross(d, n).Norm;
                double roll = r.Range(-0.8, 0.8); double cr = Math.Cos(roll), sr = Math.Sin(roll);
                var n2 = n * cr + s * sr; var s2 = s * cr - n * sr;
                double w = len * r.Range(0.19, 0.26); bool flip = r.Chance(0.5);
                var tip = b + d * len - n2 * (len * r.Range(0.0, 0.16));
                var sidep = b + d * (len * 0.42) + s2 * (flip ? -w : w) * 0.62 + n2 * (len * 0.03);
                var b2 = b - s2 * ((flip ? -w : w) * 0.38 * 0.3);
                int i = leaf.P.Count; double rnd = r.Next(), age = r.Next();
                leaf.P.Add(b2); leaf.P.Add(sidep); leaf.P.Add(tip);
                leaf.UV.Add(new V2(0.5, 0)); leaf.UV.Add(new V2(flip ? 0 : 1, 0.42)); leaf.UV.Add(new V2(0.5, 1));
                var wv = new V3(rnd, age * age, shootRnd);
                for (int q = 0; q < 3; q++) { leaf.N.Add(n2); leaf.W.Add(wv); }
                leaf.Tri.Add(i); if (flip) { leaf.Tri.Add(i + 2); leaf.Tri.Add(i + 1); } else { leaf.Tri.Add(i + 1); leaf.Tri.Add(i + 2); }
            }

            /// The close-range blade (detail 1.5 and up): four vertices, lance-shaped, keeled along the midrib.
            void LeafQuad(V3 b, V3 d, V3 twig, double len, double shootRnd)
            {
                var n = twig - d * V3.Dot(twig, d); if (n.Len < 1e-3) n = V3.Cross(d, new V3(0.3, 1, 0.2));
                n = n.Norm; var s = V3.Cross(d, n).Norm;
                double roll = r.Range(-0.7, 0.7); double cr = Math.Cos(roll), sr = Math.Sin(roll);
                var n2 = n * cr + s * sr; var s2 = s * cr - n * sr;
                double w = len * r.Range(0.1, 0.135);
                var mid = b + d * (len * 0.46);
                int i = leaf.P.Count; double rnd = r.Next(), age = r.Next();
                leaf.P.Add(b); leaf.P.Add(mid + s2 * w - n2 * (w * 0.3)); leaf.P.Add(b + d * len - n2 * (len * r.Range(0.0, 0.14))); leaf.P.Add(mid - s2 * w - n2 * (w * 0.3));
                leaf.UV.Add(new V2(0.5, 0)); leaf.UV.Add(new V2(1, 0.46)); leaf.UV.Add(new V2(0.5, 1)); leaf.UV.Add(new V2(0, 0.46));
                var wv = new V3(rnd, age * age, shootRnd);
                for (int q = 0; q < 4; q++) { leaf.N.Add(n2); leaf.W.Add(wv); }
                leaf.Tri.Add(i); leaf.Tri.Add(i + 1); leaf.Tri.Add(i + 2); leaf.Tri.Add(i); leaf.Tri.Add(i + 2); leaf.Tri.Add(i + 3);
            }
        }

        static double Clamp01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
        static double Length(List<V3> P) { double s = 0; for (int i = 1; i < P.Count; i++) s += (P[i] - P[i - 1]).Len; return s; }
        static V3 Sample(List<V3> P, double d, out V3 dir)
        {
            for (int i = 1; i < P.Count; i++)
            {
                var e = P[i] - P[i - 1]; double l = e.Len;
                if (d <= l || i == P.Count - 1) { dir = e.Norm; return P[i - 1] + dir * Math.Min(d, l); }
                d -= l;
            }
            dir = Up; return P[0];
        }

        // ------------------------------------------------------------------ dry grass

        /// A clump of dry grass about `h` high: a dense, elongated patch of bent blades with a few taller
        /// seed stalks, all leaning one way. Clumps placed 0.3-0.9 m apart merge into a drift. On sloping
        /// ground pass `ground` (plan x, z -> height) so each blade roots on the surface, not at the clump's height.
        public static void Tuft(MeshBuilder mb, V3 at, double h, Rng r, double detail = 1.0, Func<V2, double> ground = null)
        {
            var part = mb.Of(Mat.Grass);
            double da = r.Range(0, Math.PI), ca = Math.Cos(da), sa = Math.Sin(da);
            var ax = new V3(ca, 0, sa); var az = new V3(-sa, 0, ca);
            double ra = h * r.Range(1.0, 1.9) + 0.08, rb = h * r.Range(0.55, 1.0) + 0.06;
            double wa = r.Range(0, 2 * Math.PI); var wind = new V3(Math.Cos(wa), 0, Math.Sin(wa)) * r.Range(0.1, 0.45);
            double clump = r.Next();
            V3 Root(V3 p) => ground == null ? p : new V3(p.X, ground(new V2(p.X, p.Z)) + (at.Y - ground(new V2(at.X, at.Z))), p.Z);
            int n = Math.Max(6, (int)((105 + r.Int(90)) * detail * (0.5 + h * 1.6)));
            for (int b = 0; b < n; b++)
            {
                double rho = Math.Pow(r.Next(), 0.75), th = r.Range(0, 2 * Math.PI);
                var basep = Root(at + ax * (ra * rho * Math.Cos(th)) + az * (rb * rho * Math.Sin(th)));
                double len = h * (0.3 + 1.0 * Math.Pow(r.Next(), 0.7)) * (1 - 0.45 * rho * rho);
                double a = r.Range(0, 2 * Math.PI);
                var lean = new V3(Math.Cos(a), 0, Math.Sin(a)) * (0.05 + 1.05 * Math.Pow(r.Next(), 1.6)) + wind;
                Blade(part, basep, lean, len, r.Range(0.003, 0.0052) * (0.6 + 0.4 / Math.Sqrt(detail)), r.Next(), clump, 0);
            }
            int stalks = (int)((3 + r.Int(5)) * Math.Min(1, detail * 1.5));
            for (int sI = 0; sI < stalks; sI++)
            {
                double rho = r.Next(), th = r.Range(0, 2 * Math.PI);
                var basep = Root(at + ax * (ra * 0.8 * rho * Math.Cos(th)) + az * (rb * 0.8 * rho * Math.Sin(th)));
                double a = r.Range(0, 2 * Math.PI), len = h * r.Range(1.2, 1.9) + 0.05;
                var lean = new V3(Math.Cos(a), 0, Math.Sin(a)) * r.Range(0.02, 0.3) + wind * 0.8;
                var tip = Blade(part, basep, lean, len, 0.0022, r.Next(), clump, 0, out var tdir);
                // the seed head: a few short spikelets up the last tenth
                int sp = 2 + r.Int(3);
                for (int e = 0; e < sp; e++)
                {
                    var p = tip - tdir * (len * 0.14 * e / sp); double ea = r.Range(0, 2 * Math.PI);
                    var o = (tdir + new V3(Math.Cos(ea), 0, Math.Sin(ea)) * 0.45).Norm;
                    Blade(part, p, new V3(o.X, 0, o.Z) * 0.6, r.Range(0.02, 0.045), 0.0045, r.Next(), clump, 1, out _, o);
                }
            }
        }

        static V3 Blade(Part part, V3 basep, V3 lean, double len, double w, double rnd, double clump, double head) => Blade(part, basep, lean, len, w, rnd, clump, head, out _);

        /// A tapered ribbon of two segments that bends over in the direction of `lean`; returns its tip.
        static V3 Blade(Part part, V3 basep, V3 lean, double len, double w, double rnd, double clump, double head, out V3 tipDir, V3? axis = null)
        {
            var up = axis ?? Up; double bend = lean.Len; var outd = bend > 1e-6 ? lean * (1 / bend) : new V3(1, 0, 0);
            var side = V3.Cross(up, outd).Norm;
            int i0 = part.P.Count; var wv = new V3(rnd, clump, head); V3 prev = basep, m = basep;
            for (int s = 0; s <= 2; s++)
            {
                double t = s == 0 ? 0 : s == 1 ? 0.45 : 1; prev = m;
                m = basep + up * (len * t * (1 - 0.3 * bend * t)) + outd * (len * bend * t * t * 0.85);
                if (s < 2)
                {
                    double ww = w * (1 - t * 0.4);
                    part.P.Add(m - side * ww); part.P.Add(m + side * ww);
                    part.UV.Add(new V2(0, t)); part.UV.Add(new V2(1, t));
                    for (int q = 0; q < 2; q++) { part.N.Add(outd); part.W.Add(wv); }
                }
                else { part.P.Add(m); part.UV.Add(new V2(0.5, 1)); part.N.Add(outd); part.W.Add(wv); }
            }
            part.Tri.Add(i0); part.Tri.Add(i0 + 1); part.Tri.Add(i0 + 3); part.Tri.Add(i0); part.Tri.Add(i0 + 3); part.Tri.Add(i0 + 2);
            part.Tri.Add(i0 + 2); part.Tri.Add(i0 + 3); part.Tri.Add(i0 + 4);
            tipDir = (m - prev).Norm;
            return m;
        }
    }
}
