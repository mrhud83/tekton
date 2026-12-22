// Wonders: the quiet magic of the place. The village holds old, deep magic and the marks that
// learners have left, for better or for worse. Each wonder is one small, still scene that can be
// read without words. Nothing here hovers, sparkles or moves: each is a material, a growth, a
// light, a shadow or a body of water that is quietly blessed or quietly wrong.
//
// The set (our own designs). Built here:
//   miststone  an uncarved standing stone, damp and faintly lit from within on its lower half,
//              where the mist lies against it (old magic)
//   brimwater  a hollowed rock whose water stands a finger above its rim and does not spill (old)
//   hush       a true circle of spring green and small flowers in the dry summer grass (went right)
//   salt       a house corner turned to pale salt, crept up the wall like frost, cracked and shed
//              in lumps at its foot (went wrong)
//   shadow     the shadow of a young tree burnt into plaster, with no tree to cast it (went wrong)
//   seam       a boulder parted cleanly in two, the halves a hand apart, a warm light deep in the cut
// Designed, not yet built: a lamp alight in an empty wall niche; a dead shrub with one branch in
// leaf; a doorstep worn hollow in front of a wall that has no door; a ring of ground the dew never leaves.
//
// Placement: off the track, where you come upon them: between houses, behind the olive, at the edge
// of a lot, on a side wall. At most one of each kind in a slice and never two within 28 m, four at most. Only the
// wall marks touch a building; everything else is small, natural and at ground level. Deterministic
// from the seed and the map's own feature ids.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public sealed class Wonder
    {
        public string Kind;      // miststone, brimwater, hush, salt, shadow, seam
        public bool Good;        // blessed (old magic, or a spell that went right) or gone wrong
        public V3 At;            // on the ground at its foot
        public double Yaw;       // the way it faces (radians in plan, from +x toward +z)
        public double Radius;    // ground it takes, for keeping other things clear
    }

    public static class Wonders
    {
        public const string Stone = "wonderstone", SeamStone = "seamstone", Water = "wonderwater", Salt = "salt", Scorch = "scorch", Green = "hushgreen", Petal = "petal";
        const string Purpose = "wonder";
        const double Spacing = 28; const int Most = 4;

        public static List<Wonder> Build(MeshBuilder mb, Plan plan, Slice slice, ulong seed, Func<V2, double> ground,
            List<(V3 at, V3 outward, double width, string id)> doors, List<(V2 at, double radius)> keepOut)
        {
            var res = new List<Wonder>(); var saved = mb.Weights; mb.Weights = p => new V3(0, 0, 0);
            var c = slice.Centre; double reach = Math.Min(48, slice.Radius - 14);
            doors = doors ?? new List<(V3, V3, double, string)>(); keepOut = keepOut ?? new List<(V2, double)>();
            var near = new List<Building>(); foreach (var b in slice.Around) if ((Geo.Centroid(b.Ring) - c).Len < reach + 10) near.Add(b);

            double StreetClear(V2 p) { double best = 1e9; foreach (var st in plan.World.Streets) { if (Math.Abs(st.Line[0].X - c.X) > 400 && Math.Abs(st.Line[st.Line.Count - 1].X - c.X) > 400) continue; best = Math.Min(best, Geo.LineDist(p, st.Line, out _, out _) - st.Width / 2); } return best; }
            double WallClear(V2 p, Building skip = null)
            {
                double best = 1e9;
                foreach (var b in near)
                {
                    if (b == skip) continue;
                    if (Geo.Inside(b.Ring, p)) return -1;
                    for (int i = 0; i < b.Ring.Count; i++) best = Math.Min(best, Geo.SegDist(p, b.Ring[i], b.Ring[(i + 1) % b.Ring.Count], out _));
                }
                return best;
            }
            bool DoorClear(V2 p, double rad)
            {
                foreach (var d in doors) { var a = new V2(d.at.X, d.at.Z); var o = new V2(d.outward.X, d.outward.Z); if (Geo.SegDist(p, a, a + o * 3.5, out _) < d.width / 2 + 1.0 + rad) return false; }
                return true;
            }
            bool Spaced(V2 p) { foreach (var w in res) if ((new V2(w.At.X, w.At.Z) - p).Len < Spacing) return false; return true; }
            bool GroundOk(V2 p, double rad)
            {
                if ((p - c).Len > reach || !Spaced(p)) return false;
                if (StreetClear(p) < 2.2 + rad || WallClear(p) < rad + 0.35 || !DoorClear(p, rad)) return false;
                foreach (var k in keepOut) if ((k.at - p).Len < k.radius + rad + 0.2) return false;
                // level enough to stand on
                double h = ground(p); foreach (var d in new[] { new V2(rad, 0), new V2(-rad, 0), new V2(0, rad), new V2(0, -rad) }) if (Math.Abs(ground(p + d) - h) > 0.25 + rad * 0.2) return false;
                return true;
            }

            // places to come upon: the gaps beside houses, the edges of lots, the far side of the olive
            var spots = new List<(V2 p, string id)>();
            foreach (var b in near)
            {
                var site = plan.Site(b);
                foreach (var e in site.Edges)
                {
                    if (e.Kind != EdgeKind.Side || e.Length < 3) continue;
                    var r = Rng.For(b.Id, seed, Purpose, 100 + e.Index);
                    spots.Add((V2.Lerp(e.A, e.B, r.Range(0.2, 0.8)) + e.Out * r.Range(1.5, 2.8), b.Id + ":" + e.Index));
                }
            }
            for (int li = 0; li < slice.Lots.Count; li++)
            {
                var ring = slice.Lots[li].Ring; var cen = Geo.Centroid(ring);
                for (int i = 0; i < ring.Count; i++) { var m = V2.Lerp(ring[i], ring[(i + 1) % ring.Count], 0.5); spots.Add((m + (cen - m).Norm * 1.8, $"lot{li}:{i}")); }
            }
            if (keepOut.Count > 0)
            {
                var o = keepOut[0].at; Geo.LineDist(o, slice.Street.Line, out int seg, out double t);
                var onLine = V2.Lerp(slice.Street.Line[seg], slice.Street.Line[seg + 1], t); var away = (o - onLine).Norm;
                spots.Add((o + away * 2.4 + away.Perp * 0.6, "olive"));
            }

            // from the home's doorstep one wonder is just caught, far down the way the door looks: a great leaning
            // stone, twice a person's height, its foot faintly lit where the mist lies against it
            if (slice.HomeId != null)
            {
                V2 d2 = slice.HomeFront, o = slice.HomeOut.Norm; double bd = 1e9;
                foreach (var d in doors) if (d.id == slice.HomeId) { var a = new V2(d.at.X, d.at.Z); double dd = (a - slice.HomeFront).Len + 12 * (1 - V2.Dot(new V2(d.outward.X, d.outward.Z), slice.HomeOut.Norm)); if (dd < bd) { bd = dd; d2 = a; o = new V2(d.outward.X, d.outward.Z).Norm; } }
                V2 Turn(V2 v, double deg) { double a = deg * Math.PI / 180, cs = Math.Cos(a), sn = Math.Sin(a); return new V2(v.X * cs - v.Y * sn, v.X * sn + v.Y * cs); }
                var step = d2 + o * 0.75; var way = o; double best = double.NegativeInfinity;
                for (double a = -55; a <= 55; a += 5)
                {
                    var w = Turn(o, a); double far = 0; while (far < 45 && WallClear(step + w * (far + 1)) > 0.2) far += 1;
                    double s = far / 12 - Math.Abs(Math.Abs(a) - 30) / 30; if (s > best + 1e-9) { best = s; way = w; }
                }
                bool done = false;
                foreach (double dist in new[] { 34.0, 31, 37, 28, 40, 25 })
                {
                    foreach (double lat in new[] { 3.5, -3.5, 5.5, -5.5, 2.0, -2.0, 8, -8 })
                    {
                        var p = step + way * dist + way.Perp * lat; if ((p - c).Len > slice.Radius - 10 || WallClear(p) < 1.8 || !DoorClear(p, 1.5)) continue;
                        bool seen = true;
                        for (double t = 0.05; t < 1 && seen; t += 0.03) if (WallClear(V2.Lerp(step, p, t)) < 0.4) seen = false;
                        bool kept = false; foreach (var k in keepOut) if ((k.at - p).Len < k.radius + 1.6) kept = true;
                        if (!seen || kept) continue;
                        var w = MistStone(mb, p, ground, Rng.For("homestone:" + slice.HomeId, seed, Purpose, 1), 2.1);
                        res.Add(w); keepOut.Add((p, 1.6)); done = true; break;
                    }
                    if (done) break;
                }
            }

            // the order of kinds changes with the seed, so no slice always gets the same ones first
            var kinds = new List<string> { "miststone", "salt", "hush", "shadow", "brimwater" };   // "seam" is built (Seam) but not placed until its cut reads in a frame
            var ro = Rng.For(slice.Street.Id, seed, Purpose, 0);
            for (int i = kinds.Count - 1; i > 0; i--) { int j = ro.Int(i + 1); var tmp = kinds[i]; kinds[i] = kinds[j]; kinds[j] = tmp; }

            foreach (var kind in kinds)
            {
                if (res.Count >= (slice.HomeId != null ? 2 : Most)) break;   // round a home: the old stone, and at most one quiet thing that is slightly wrong
                if (kind == "miststone" && res.Exists(q => q.Kind == "miststone")) continue;
                if (kind == "salt" || kind == "shadow")
                {
                    (double score, Action make)? best = null;
                    foreach (var b in near)
                    {
                        var site = plan.Site(b); int n = site.Edges.Count;
                        for (int i = 0; i < n; i++)
                        {
                            var e = site.Edges[i]; var r = Rng.For(b.Id, seed, Purpose, (kind == "salt" ? 200 : 300) + i);
                            double score = r.Next(); if (best != null && score >= best.Value.score) continue;
                            if (kind == "shadow")
                            {
                                if (e.Kind != EdgeKind.Side || e.Length < 3.4) continue;
                                var m = V2.Lerp(e.A, e.B, r.Range(0.35, 0.65)); var front = m + e.Out * 1.2;
                                if ((m - c).Len > reach || !Spaced(m) || StreetClear(m) < 1.5 || WallClear(front, b) < 1.1 || Geo.Inside(b.Ring, front) || !DoorClear(m + e.Out * 0.3, 1.3)) continue;
                                var edge = e; var rr = Rng.For(b.Id, seed, Purpose, 310 + i);
                                best = (score, () => res.Add(Shadow(mb, m, edge.Dir, edge.Out, ground(m + edge.Out * 0.15), rr)));
                            }
                            else
                            {
                                var f = site.Edges[(i + 1) % n];   // the corner at e.B = f.A
                                if (e.Kind == EdgeKind.Party || f.Kind == EdgeKind.Party || e.Length < 1.8 || f.Length < 1.8) continue;
                                double turn = V2.Cross(e.Dir, f.Dir), dot = V2.Dot(e.Dir, f.Dir);
                                if (turn < 0.5 || Math.Abs(dot) > 0.5) continue;   // an outward corner, near square
                                var k = e.B; var outp = k + (e.Out + f.Out).Norm * 1.2;
                                if ((k - c).Len > reach || !Spaced(k) || StreetClear(k) < 1.5 || WallClear(outp, b) < 1.0 || Geo.Inside(b.Ring, outp) || !DoorClear(k, 1.6)) continue;
                                var e0 = e; var f0 = f; var rr = Rng.For(b.Id, seed, Purpose, 210 + i);
                                best = (score, () => res.Add(SaltCorner(mb, k, e0.Dir * -1, f0.Dir, Math.Min(e0.Length, f0.Length), ground, rr)));
                            }
                        }
                    }
                    best?.make();
                    continue;
                }
                double rad = kind == "hush" ? 1.7 : kind == "miststone" ? 0.7 : 0.8;
                (double score, V2 p, string id)? pick = null;
                foreach (var s in spots)
                {
                    double score = Rng.For(s.id, seed, Purpose, kind.Length * 7 + kind[0]).Next();
                    if (kind == "hush" && !s.id.StartsWith("lot")) score += 0.5;       // the hush wants open ground
                    if (kind == "miststone" && s.id == "olive") score -= 0.6;          // the stone waits behind the olive
                    if ((pick == null || score < pick.Value.score) && GroundOk(s.p, rad)) pick = (score, s.p, s.id);
                }
                if (pick == null) continue;
                var at = pick.Value.p; var rk = Rng.For(pick.Value.id, seed, Purpose, 400 + kind.Length);
                Wonder w = kind == "miststone" ? MistStone(mb, at, ground, rk) : kind == "brimwater" ? BrimWater(mb, at, ground, rk) : kind == "hush" ? Hush(mb, at, ground, rk) : Seam(mb, at, ground, rk);
                res.Add(w); keepOut.Add((at, w.Radius));
            }
            mb.Weights = saved;
            return res;
        }

        // ------------------------------------------------------------------ helpers

        static double Clamp01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
        static double Smooth(double a, double b, double x) { double t = Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        static V3 G3(Func<V2, double> ground, V2 p, double lift = 0) => new V3(p.X, ground(p) + lift, p.Y);

        /// A grid of points as one smooth surface. Triangles follow MeshBuilder.Lathe's order (first index
        /// round, second up) so a closed shape built that way faces outward; `flip` turns it over.
        static void Surf(MeshBuilder mb, string mat, V3[,] P, V3[,] W, Func<V3, V3, V2> uv, bool flip = false, Func<int, int, bool> keep = null)
        {
            int ns = P.GetLength(0), nk = P.GetLength(1); var part = mb.Of(mat); int i0 = part.P.Count;
            var N = new V3[ns, nk];
            void Acc(int a, int b, int c2, int d, int e, int f)
            {
                var n = V3.Cross(P[c2, d] - P[a, b], P[e, f] - P[a, b]); if (flip) n = n * -1;
                N[a, b] = N[a, b] + n; N[c2, d] = N[c2, d] + n; N[e, f] = N[e, f] + n;
            }
            for (int s = 0; s < ns - 1; s++) for (int k = 0; k < nk - 1; k++) { Acc(s, k, s, k + 1, s + 1, k + 1); Acc(s, k, s + 1, k + 1, s + 1, k); }
            for (int s = 0; s < ns; s++) for (int k = 0; k < nk; k++)
                {
                    var n = N[s, k].Norm; part.P.Add(P[s, k]); part.N.Add(n); part.UV.Add(uv(P[s, k], n)); part.W.Add(W == null ? new V3(0, 0, 0) : W[s, k]);
                }
            for (int s = 0; s < ns - 1; s++) for (int k = 0; k < nk - 1; k++)
                {
                    if (keep != null && !keep(s, k)) continue;
                    int q = i0 + s * nk + k, r = q + nk;
                    if (!flip) { part.Tri.Add(q); part.Tri.Add(q + 1); part.Tri.Add(r + 1); part.Tri.Add(q); part.Tri.Add(r + 1); part.Tri.Add(r); }
                    else { part.Tri.Add(q); part.Tri.Add(r + 1); part.Tri.Add(q + 1); part.Tri.Add(q); part.Tri.Add(r); part.Tri.Add(r + 1); }
                }
        }
        static V2 FlatUv(V3 p, V3 n) => new V2(p.X, p.Z);

        /// A closed lump of rock about `c`: an ellipsoid on axes ax, ay, az, squared off a little, worn by
        /// noise, with `shape` free to move each point (taper, cut, split). Welds its seam so the normals close.
        static void Lump(MeshBuilder mb, string mat, V3 c, V3 ax, V3 ay, V3 az, double rx, double ry, double rz, ValueNoise vn, double rough, int nu, int nv,
            Func<V3, double, V3> shape, Func<V3, double, V3> weight, double power = 2.6)
        {
            var P = new V3[nu + 1, nv + 1]; var W = new V3[nu + 1, nv + 1]; var uvs = new V2[nu + 1, nv + 1];
            double ox = vn.At(c.X * 3.1, c.Z * 2.7) * 40;
            for (int s = 0; s <= nu; s++) for (int k = 0; k <= nv; k++)
                {
                    int sw = s % nu; double a = 2 * Math.PI * sw / nu, v = (double)k / nv, el = (v - 0.5) * Math.PI;
                    double ca = Math.Cos(a), sa = Math.Sin(a), ce = Math.Cos(el), se = Math.Sin(el);
                    // squared cross-section: a slab, not an egg
                    double sq = Math.Pow(Math.Pow(Math.Abs(ca), power) + Math.Pow(Math.Abs(sa), power), -1 / power);
                    var d = new V3(ca * ce * sq, se, sa * ce * sq);
                    double n1 = vn.At3(d.X * 1.3 + ox, d.Y * 1.3 * ry / Math.Max(rx, rz), d.Z * 1.3 + 7) - 0.5, n2 = vn.At3(d.X * 4.1 + ox, d.Y * 4.1 * ry / Math.Max(rx, rz) + 3, d.Z * 4.1) - 0.5, n3 = vn.At3(d.X * 11 + ox, d.Y * 11 * ry / Math.Max(rx, rz), d.Z * 11 + 5) - 0.5;
                    double m = 1 + rough * (n1 * 0.9 + n2 * 0.38 + n3 * 0.12);
                    var local = new V3(d.X * rx * m, d.Y * ry * (1 + rough * n1 * 0.25), d.Z * rz * m);
                    local = shape == null ? local : shape(local, v);
                    P[s, k] = c + ax * local.X + ay * local.Y + az * local.Z;
                    W[s, k] = weight == null ? new V3(0, 0, 0) : weight(P[s, k], v);
                    uvs[s, k] = new V2(a * (rx + rz) * 0.5, local.Y);
                }
            int idx = 0; var flat = new List<V2>(); for (int s = 0; s <= nu; s++) for (int k = 0; k <= nv; k++) flat.Add(uvs[s, k]);
            var part = mb.Of(mat); int i0 = part.P.Count;
            Surf(mb, mat, P, W, (p, n) => flat[idx++]);
            // close the normals across the seam
            for (int k = 0; k <= nv; k++) { var n = (part.N[i0 + k] + part.N[i0 + nu * (nv + 1) + k]).Norm; part.N[i0 + k] = n; part.N[i0 + nu * (nv + 1) + k] = n; }
        }

        static void Pebbles(MeshBuilder mb, Func<V2, double> ground, V2 at, double r0, double r1, int n, Rng r, double size = 0.12)
        {
            // gathered on one side and close in, the way stones lie at the foot of something
            double bias = r.Range(0, 6.28);
            for (int i = 0; i < n; i++)
            {
                double a = bias + (r.Next() + r.Next() - 1) * 1.6, d = r0 + (r1 - r0) * r.Next() * r.Next();
                var p = at + new V2(Math.Cos(a), Math.Sin(a)) * d;
                Props.Rock(mb, G3(ground, p), size * r.Range(0.35, 1.0), r, 7, 4);
            }
        }

        // ------------------------------------------------------------------ miststone

        /// An uncarved standing stone, man-high and leaning a little, older than the houses. Its lower
        /// half is damp and carries a faint sea-pale light inside the stone, strongest low down where
        /// the mist lies against it and gone by shoulder height. Weights: R light, G damp, B height.
        public static Wonder MistStone(MeshBuilder mb, V2 at, Func<V2, double> ground, Rng r, double big = 1)
        {
            double h = r.Range(1.55, 1.95) * big, wide = r.Range(0.36, 0.46) * big, deep = r.Range(0.23, 0.3) * big, yaw = r.Range(0, Math.PI), g = ground(at);
            var ax = new V3(Math.Cos(yaw), 0, Math.Sin(yaw)); var az = new V3(-Math.Sin(yaw), 0, Math.Cos(yaw));
            double leanA = r.Range(-0.07, 0.07), leanB = r.Range(0.03, 0.09) * (r.Chance(0.5) ? 1 : -1) * (big > 1 ? 1.8 : 1), bury = 0.35 * big;
            var up = (new V3(0, 1, 0) + ax * leanA + az * leanB).Norm;
            var vn = new ValueNoise(r.NextU()); double shoulder = r.Range(-0.5, 0.5), twist = r.Range(-0.25, 0.25);
            double half = (h + bury) / 2; var c = new V3(at.X, g - bury + half, at.Y) + (ax * leanA + az * leanB) * half;
            Lump(mb, Stone, c, ax, up, az, wide, half, deep, vn, 0.4, 44, 46,
                (p, v) =>
                {
                    // thicker at the foot, one shoulder higher than the other, a slow twist up its length
                    double t = (p.Y + half) / (2 * half), sw = 1.1 - 0.3 * t * t + 0.1 * Math.Sin(t * 5 + shoulder * 3);
                    // square-shouldered: a slab that was broken, not turned
                    double yn = p.Y / half; sw *= Math.Pow(Math.Max(0.3, Math.Sqrt(Math.Max(0, 1 - yn * yn))), -0.55);
                    double top = shoulder * p.X / wide * 0.16 * Smooth(0.6, 1, t);
                    double ca = Math.Cos(twist * t), sa = Math.Sin(twist * t);
                    return new V3((p.X * ca - p.Z * sa) * sw, p.Y + top, (p.X * sa + p.Z * ca) * (sw * 0.9 + 0.1));
                },
                (p, v) =>
                {
                    double y = p.Y - g, n = vn.At3(p.X * 2.2, p.Y * 1.3, p.Z * 2.2);
                    double mistTop = 0.95 * big + (n - 0.5) * 0.7;   // an uneven line, like a tide mark
                    double light = Smooth(mistTop, mistTop - 0.75, y) * Smooth(-0.05, 0.12, y);
                    // the great stone by the home is only a stone: old, dark, wet at the foot; nothing in it shines
                    return new V3(big > 1 ? 0 : light, Smooth(mistTop + 0.25, mistTop - 0.3, y), Clamp01(y / h));
                });
            Pebbles(mb, ground, at, 0.3, 1.1, 7 + r.Int(5), r);
            // two bedded stones at the foot, where it was once wedged upright
            for (int i = 0; i < 2; i++) { double a = yaw + Math.PI / 2 + i * Math.PI + r.Range(-0.5, 0.5); Props.Rock(mb, G3(ground, at + new V2(Math.Cos(a), Math.Sin(a)) * (deep + 0.2), -0.03), r.Range(0.2, 0.3), r, 9, 5, 0.45); }
            return new Wonder { Kind = "miststone", Good = true, At = new V3(at.X, g, at.Y), Yaw = yaw, Radius = 0.7 };
        }

        // ------------------------------------------------------------------ brimwater

        /// A low rock with a hollow worn in its top, and the hollow full: the water stands a finger's
        /// width above the stone, flat and still, with a clean edge, and does not run over.
        public static Wonder BrimWater(MeshBuilder mb, V2 at, Func<V2, double> ground, Rng r)
        {
            double g = ground(at), R = r.Range(0.5, 0.62), H = r.Range(0.2, 0.28), yaw = r.Range(0, 6.28), bowl = R * 0.6, proud = 0.02;
            var vn = new ValueNoise(r.NextU()); int nu = 56, nr = 30;
            double ell = r.Range(0.8, 0.92), ca = Math.Cos(yaw), sa = Math.Sin(yaw);
            double tilt = 0;   // the rim is level: the water shows it
            double OutR(double a) => R * (1 + 0.34 * (vn.At(Math.Cos(a) * 1.4 + 3, Math.Sin(a) * 1.4) - 0.5) + 0.05 * (vn.At(Math.Cos(a) * 5, Math.Sin(a) * 5 + 9) - 0.5));
            V2 Dir(double a) { double x = Math.Cos(a), z = Math.Sin(a) * ell; return new V2(x * ca - z * sa, x * sa + z * ca); }
            // the rock: from its buried foot up the flank, over the rim and down into the hollow
            var P = new V3[nu + 1, nr + 1]; var W = new V3[nu + 1, nr + 1];
            for (int s = 0; s <= nu; s++) for (int k = 0; k <= nr; k++)
                {
                    double a = 2 * Math.PI * (s % nu) / nu, t = (double)k / nr, ro = OutR(a); var d = Dir(a);
                    double rad, y;
                    if (t < 0.55) { double u = t / 0.55; rad = ro * (1.12 - 0.12 * u * u) * (0.9 + 0.1 * Math.Sin(u * 3.1)); y = -0.2 + (H + 0.2) * Math.Pow(u, 0.8); rad -= (ro - bowl) * 0.25 * Smooth(0.75, 1, u); }
                    else if (t < 0.72) { double u = (t - 0.55) / 0.17; rad = ro - (ro - bowl) * (0.25 + 0.75 * u); y = H - 0.012 * Math.Sin(u * 1.57); }
                    else { double u = (t - 0.72) / 0.28; rad = bowl * (1 - u * 0.97); y = H - 0.012 - 0.16 * Smooth(0, 1, u); }
                    var p2 = at + d * rad; double n = vn.At3(p2.X * 6, y * 6, p2.Y * 6) - 0.5;
                    double lump = t < 0.6 ? 0.07 : 0.008;
                    P[s, k] = new V3(p2.X + d.X * n * lump, g + y + (t < 0.5 ? n * 0.02 : 0) + tilt, p2.Y + d.Y * n * lump);
                    W[s, k] = new V3(0, Smooth(0.5, 0.62, t) * 0.8 + Smooth(H * 0.5, 0, y) * 0.5, Clamp01(y / H));   // damp at the lip
                }
            int idx = 0; var uv = new List<V2>(); for (int s = 0; s <= nu; s++) for (int k = 0; k <= nr; k++) { double t = (double)k / nr; uv.Add(t < 0.5 ? new V2(2 * Math.PI * (s % nu) / nu * R, P[s, k].Y) : new V2(P[s, k].X, P[s, k].Z)); }
            Surf(mb, Stone, P, W, (p, n) => uv[idx++]);
            // the water: its edge stands on the middle of the rim, rises sheer and rounds over to a flat top
            int nw = 14; var Q = new V3[nu + 1, nw + 1]; var QW = new V3[nu + 1, nw + 1];
            double[] rr = { 1.0, 1.006, 1.004, 0.992, 0.97, 0.93, 0.86, 0.76, 0.64, 0.5, 0.36, 0.22, 0.1, 0.03, 0.0 };
            double[] yy = { -0.02, 0.008, 0.02, 0.029, 0.0335, 0.035, 0.035, 0.035, 0.035, 0.035, 0.035, 0.035, 0.035, 0.035, 0.035 };
            for (int s = 0; s <= nu; s++) for (int k = 0; k <= nw; k++)
                {
                    double a = 2 * Math.PI * (s % nu) / nu, ro = OutR(a); var d = Dir(a);
                    double edge = bowl + (ro - bowl) * 0.42;   // on the rim, outside the hollow
                    var p2 = at + d * (edge * rr[k]);
                    Q[s, k] = new V3(p2.X, g + H - 0.012 + yy[k] * proud / 0.035, p2.Y); QW[s, k] = new V3(1 - rr[k], 0, 0);
                }
            Surf(mb, Water, Q, QW, FlatUv);
            Pebbles(mb, ground, at, R * 1.05, R * 2.2, 6 + r.Int(5), r, 0.14);
            return new Wonder { Kind = "brimwater", Good = true, At = new V3(at.X, g, at.Y), Yaw = yaw, Radius = R + 0.2 };
        }

        // ------------------------------------------------------------------ hush

        /// A spell that went right: a true circle of spring in the dry summer ground. Low green growth,
        /// fresh short grass and small flowers in drifts, ending at a line you could step over.
        /// Green weights: R cover (the carpet thins to nothing at its rim), G tone, B tip. Petal: R kind, G from the heart out.
        public static Wonder Hush(MeshBuilder mb, V2 at, Func<V2, double> ground, Rng r)
        {
            double R = r.Range(1.35, 1.6), g = ground(at); var vn = new ValueNoise(r.NextU());
            // the carpet: a close mat of leaf hugging the ground
            int nu = 72, nr = 22; var P = new V3[nu + 1, nr + 1]; var W = new V3[nu + 1, nr + 1];
            for (int s = 0; s <= nu; s++) for (int k = 0; k <= nr; k++)
                {
                    double a = 2 * Math.PI * (s % nu) / nu, t = Math.Pow((double)k / nr, 0.8), rad = R * 1.03 * t;
                    var p = at + new V2(Math.Cos(a), Math.Sin(a)) * rad; double n = vn.At(p.X * 5, p.Y * 5);
                    P[s, k] = G3(ground, p, 0.012 + 0.03 * n * Smooth(R * 1.03, R * 0.8, rad));
                    W[s, k] = new V3(Smooth(R * 1.03, R * 0.93, rad) * (0.5 + 0.5 * vn.At(p.X * 3.1 + 9, p.Y * 3.1)), vn.At(p.X * 1.7 + 4, p.Y * 1.7), 0);
                }
            Surf(mb, Green, P, W, FlatUv, flip: true);
            var part = mb.Of(Green);
            void Blade(V2 p, double h, double wd, V2 lean, double tone)
            {
                var b = G3(ground, p, 0.005); var side = new V3(-lean.Y, 0, lean.X).Norm * wd; if (lean.Len < 1e-6) side = new V3(wd, 0, 0);
                var mid = b + new V3(lean.X * 0.35, h * 0.55, lean.Y * 0.35); var tip = b + new V3(lean.X, h, lean.Y);
                var n = (new V3(0, 1, 0) + V3.Cross(side, tip - b).Norm * 0.5).Norm; if (n.Y < 0) n = n * -1;
                int i = part.P.Count;
                void A(V3 q, double v) { part.P.Add(q); part.N.Add(n); part.UV.Add(new V2(q.X, v)); part.W.Add(new V3(1, tone, v)); }
                A(b - side, 0); A(b + side, 0); A(mid - side * 0.7, 0.55); A(mid + side * 0.7, 0.55); A(tip, 1);
                bool ccw = V3.Dot(V3.Cross(side * 2, mid - b), n) > 0;
                int[] t = ccw ? new[] { 0, 1, 3, 0, 3, 2, 2, 3, 4 } : new[] { 0, 3, 1, 0, 2, 3, 2, 4, 3 };
                foreach (var q in t) part.Tri.Add(i + q);
            }
            // fresh grass: thick in the middle and in soft drifts, never past the line
            int blades = 5200;
            for (int i = 0; i < blades; i++)
            {
                double a = r.Range(0, 6.28), rad = R * Math.Sqrt(r.Next()); var p = at + new V2(Math.Cos(a), Math.Sin(a)) * rad;
                double thick = vn.At(p.X * 1.3 + 11, p.Y * 1.3) * 0.75 + 0.45 * (1 - rad / R);
                if (r.Next() > thick + 0.12 || rad > R * 0.985) continue;
                double h = r.Range(0.04, 0.13) * (0.6 + thick * 1.1); double la = r.Range(0, 6.28);
                Blade(p, h, r.Range(0.004, 0.007), new V2(Math.Cos(la), Math.Sin(la)) * (h * r.Range(0.05, 0.45)), vn.At(p.X * 2 + 4, p.Y * 2));
            }
            // flowers in drifts by kind: white stars, low yellow, a few violet near the middle
            var petal = mb.Of(Petal);
            void Flower(V2 p, int kind)
            {
                double h = kind == 0 ? r.Range(0.09, 0.15) : kind == 1 ? r.Range(0.05, 0.09) : r.Range(0.07, 0.12), size = kind == 0 ? r.Range(0.02, 0.028) : kind == 1 ? r.Range(0.012, 0.017) : r.Range(0.016, 0.022);
                double la = r.Range(0, 6.28); var lean = new V2(Math.Cos(la), Math.Sin(la)) * (h * r.Range(0.05, 0.3));
                Blade(p, h, 0.0022, lean, 0.3);
                var head = G3(ground, p, 0.005) + new V3(lean.X, h, lean.Y); var up = new V3(lean.X * 0.6, h, lean.Y * 0.6).Norm;
                var e1 = V3.Cross(up, new V3(0.31, 0.2, 0.93)).Norm; var e2 = V3.Cross(up, e1).Norm;
                int np = kind == 1 ? 6 : 5; double a0 = r.Range(0, 6.28), cup = kind == 2 ? 0.55 : 0.28;
                for (int k = 0; k < np; k++)
                {
                    double a = a0 + 2 * Math.PI * k / np, da = Math.PI / np * 0.82;
                    V3 D(double an) => e1 * Math.Cos(an) + e2 * Math.Sin(an);
                    var tip = head + D(a) * size + up * (size * cup); var l = head + D(a - da) * (size * 0.6) + up * (size * cup * 0.45); var rgt = head + D(a + da) * (size * 0.6) + up * (size * cup * 0.45);
                    var n = V3.Cross(l - head, tip - head).Norm; bool f = V3.Dot(n, up) < 0; if (f) n = n * -1; n = (n + up * 0.6).Norm;
                    int i = petal.P.Count; double kd = kind * 0.5;
                    foreach (var (q, v) in new[] { (head, 0.0), (l, 0.6), (tip, 1.0), (rgt, 0.6) }) { petal.P.Add(q); petal.N.Add(n); petal.UV.Add(new V2(q.X, q.Z)); petal.W.Add(new V3(kd, v, 0)); }
                    int[] t = f ? new[] { 0, 2, 1, 0, 3, 2 } : new[] { 0, 1, 2, 0, 2, 3 };
                    foreach (var q in t) petal.Tri.Add(i + q);
                }
            }
            int drifts = 9 + r.Int(3);
            for (int d = 0; d < drifts; d++)
            {
                int kind = d < 5 ? 0 : d < 8 ? 1 : 2; double a = r.Range(0, 6.28), rad = R * (kind == 2 ? r.Range(0, 0.45) : Math.Sqrt(r.Range(0.02, 0.8)));
                var cen = at + new V2(Math.Cos(a), Math.Sin(a)) * rad; double spread = r.Range(0.16, 0.38); int n = (kind == 1 ? 46 : 30) + r.Int(22);
                for (int i = 0; i < n; i++)
                {
                    double b = r.Range(0, 6.28), q = spread * (r.Next() + r.Next() + r.Next() - 1.5) * 1.1; var p = cen + new V2(Math.Cos(b), Math.Sin(b)) * q;
                    if ((p - at).Len < R * 0.96) Flower(p, kind);
                }
            }
            return new Wonder { Kind = "hush", Good = true, At = new V3(at.X, g, at.Y), Yaw = 0, Radius = R + 0.15 };
        }

        // ------------------------------------------------------------------ salt

        /// A spell that went wrong: the corner of a house turned to pale salt. It has crept from the
        /// corner along both walls and up, like frost on a pane, thick and lumped at the foot, thin at
        /// its ragged edge, and it has shed lumps on the ground. `corner` is the footprint's corner,
        /// dirA and dirB run away from it along the two walls. Weights: R thickness, G ground dirt, B height.
        public static Wonder SaltCorner(MeshBuilder mb, V2 corner, V2 dirA, V2 dirB, double room, Func<V2, double> ground, Rng r)
        {
            V2 nA = dirA.Perp; if (V2.Dot(nA, dirB) > 0) nA = nA * -1;
            V2 nB = dirB.Perp; if (V2.Dot(nB, dirA) > 0) nB = nB * -1;
            double LA = Math.Min(room * 0.8, r.Range(1.0, 1.7)), LB = Math.Min(room * 0.8, r.Range(0.8, 1.5)), top = r.Range(1.9, 2.5);
            var vn = new ValueNoise(r.NextU()); double g = ground(corner + (nA + nB).Norm * 0.3);
            int nu = 96, nv = 64; var P = new V3[nu + 1, nv + 1]; var W = new V3[nu + 1, nv + 1]; var uvs = new List<V2>();
            double round = 0.16;   // the house's own corner is rounded: follow it
            for (int s = 0; s <= nu; s++) for (int k = 0; k <= nv; k++)
                {
                    double u = -1 + 2.0 * s / nu, L = u < 0 ? LA : LB, dist = Math.Abs(u) * L, y = (top + 0.25) * k / nv;
                    V2 dir = u < 0 ? dirA : dirB;
                    double blend = 0.5 + 0.5 * Math.Sign(u) * Smooth(0, round, dist);
                    V2 nrm = (nA * (1 - blend) + nB * blend).Norm;
                    V2 basep = corner + dir * dist - (nA + nB) * (0.045 * Smooth(round, 0, dist));
                    // how far the salt has reached: high at the corner, falling away along each wall in tongues
                    double reach = top * (1 - Math.Pow(dist / L, 3.2)) * (0.45 + 0.9 * vn.At(u * 2.6 + 2, 1.5)) + 0.5 * (vn.At(u * 9, 4.5) - 0.5) + 0.2 * (vn.At(u * 27, 7.5) - 0.5);
                    double m = Smooth(0, 0.22, reach - y) * Smooth(1, 0.86, Math.Abs(u));
                    double n1 = vn.At3(u * L * 3.2 + 5, y * 3.2, 0.5), n2 = vn.At3(u * L * 9, y * 9, 2.5), n3 = vn.At3(u * L * 24, y * 24, 4.5);
                    double foot = Smooth(0.7, 0, y);
                    double thick = 0.016 + 0.026 * n1 + 0.014 * n2 + 0.006 * n3 + foot * (0.025 + 0.05 * n1) + 0.012 * Smooth(0.5, 0, dist);
                    // the wall's own lean and swollen foot
                    double wall = -0.025 * y + 0.06 * Math.Pow(Clamp01(1 - y / 1.2), 1.5);
                    double off = wall + (-0.1) * (1 - m) + thick * m;
                    var p2 = basep + nrm * off;
                    P[s, k] = new V3(p2.X, g - 0.06 + y, p2.Y); W[s, k] = new V3(Clamp01(thick * m * 14), Smooth(0.35, 0, y), Clamp01(y / top));
                    uvs.Add(new V2(u * L, y));
                }
            // which way round faces out depends on which wall is which
            bool flip = V2.Cross(dirB - dirA, nA + nB) > 0;
            int idx = 0; Surf(mb, Salt, P, W, (p, n) => uvs[idx++], flip: flip);
            // shed lumps at the foot, most of them close in under the corner
            var outw = (nA + nB).Norm; int lumps = 9 + r.Int(6);
            for (int i = 0; i < lumps; i++)
            {
                bool onA = r.Chance(0.5); double along = Math.Abs(r.Next() + r.Next() - 1) * (onA ? LA : LB) * 0.9, away = 0.1 + r.Next() * r.Next() * 0.7;
                var p = corner + (onA ? dirA : dirB) * along + (onA ? nA : nB) * away + outw * 0.05; double size = r.Range(0.035, 0.11) * (1 - away * 0.5);
                double ya = r.Range(0, 6.28); var ax = new V3(Math.Cos(ya), r.Range(-0.2, 0.2), Math.Sin(ya)).Norm; var az = V3.Cross(ax, new V3(0, 1, 0)).Norm; var ay = V3.Cross(az, ax).Norm;
                var lv = new ValueNoise(r.NextU());
                Lump(mb, Salt, G3(ground, p, size * 0.3), ax, ay, az, size, size * r.Range(0.45, 0.8), size * r.Range(0.6, 0.9), lv, 0.5, 10, 7, null, (q, v) => new V3(0.6, 0.5, 0), 3.5);
            }
            return new Wonder { Kind = "salt", Good = false, At = new V3(corner.X, g, corner.Y), Yaw = Math.Atan2(outw.Y, outw.X), Radius = 1.2 };
        }

        // ------------------------------------------------------------------ shadow

        /// A spell that went wrong: the shadow of a young tree burnt into the plaster, and no tree. Sharp
        /// at the root and softer the higher it goes, as a real shadow is. A thin skin just off the wall;
        /// weight R is how dark it is (the surface is clear where R is 0).
        public static Wonder Shadow(MeshBuilder mb, V2 at, V2 along, V2 outward, double g, Rng r)
        {
            // the tree's shadow in wall coordinates (x along the wall, y up): a leaning stem that forks
            var segs = new List<(V2 a, V2 b, double wa, double wb)>();
            void Branch(V2 p, double ang, double len, double wd, int depth)
            {
                int parts = 3; V2 q = p;
                for (int i = 0; i < parts; i++)
                {
                    ang += r.Range(-0.16, 0.16); var n = q + new V2(Math.Sin(ang), Math.Cos(ang)) * (len / parts);
                    double w0 = wd * (1 - 0.3 * i / parts), w1 = wd * (1 - 0.3 * (i + 1) / parts); segs.Add((q, n, w0, w1)); q = n;
                }
                if (depth <= 0 || len < 0.16) return;
                int kids = depth >= 3 ? 2 : 2 + (r.Chance(0.35) ? 1 : 0); double sp = r.Range(0.3, 0.55);
                for (int k = 0; k < kids; k++)
                {
                    double t = kids == 1 ? 0 : (double)k / (kids - 1) * 2 - 1;
                    Branch(q, ang + t * sp + r.Range(-0.12, 0.12), len * r.Range(0.58, 0.78), wd * 0.62, depth - 1);
                }
            }
            double lean = r.Range(0.12, 0.3) * (r.Chance(0.5) ? 1 : -1);
            Branch(new V2(-lean * 1.2, -0.05), lean, r.Range(0.95, 1.2), r.Range(0.035, 0.05), 4);
            double x0 = 1e9, x1 = -1e9, y1 = 0; foreach (var s in segs) { x0 = Math.Min(x0, Math.Min(s.a.X, s.b.X)); x1 = Math.Max(x1, Math.Max(s.a.X, s.b.X)); y1 = Math.Max(y1, Math.Max(s.a.Y, s.b.Y)); }
            // keep it under the eaves and the first-floor windows
            double fit = Math.Min(1, 2.5 / y1); x0 = x0 * fit - 0.2; x1 = x1 * fit + 0.2; y1 = y1 * fit + 0.15;
            double cell = 0.022; int nu = (int)Math.Ceiling((x1 - x0) / cell), nv = (int)Math.Ceiling(y1 / cell);
            var P = new V3[nu + 1, nv + 1]; var W = new V3[nu + 1, nv + 1]; var dark = new double[nu + 1, nv + 1]; var vn = new ValueNoise(r.NextU());
            for (int s = 0; s <= nu; s++) for (int k = 0; k <= nv; k++)
                {
                    double x = x0 + (x1 - x0) * s / nu, y = y1 * k / nv; var q = new V2(x / fit, y / fit);
                    double soft = 0.008 + 0.035 * (y / y1), d = 0;
                    foreach (var sg in segs)
                    {
                        double dist = Geo.SegDist(q, sg.a, sg.b, out double t); double wd = sg.wa + (sg.wb - sg.wa) * t;
                        d = Math.Max(d, Smooth(wd + soft, wd - soft * 0.6, dist));
                        if (d > 0.999) break;
                    }
                    d *= 0.82 + 0.18 * vn.At(x * 9, y * 9); dark[s, k] = d;
                    double wall = -0.025 * y + 0.06 * Math.Pow(Clamp01(1 - y / 1.2), 1.5) + 0.05;
                    var p2 = at + along * x + outward * wall;
                    P[s, k] = new V3(p2.X, g + y, p2.Y); W[s, k] = new V3(d, 0, y / y1);
                }
            bool flip = V2.Cross(along, outward) < 0;   // Surf faces Cross(up, along): turn it to face out
            Surf(mb, Scorch, P, W, (p, n) => new V2(V2.Dot(new V2(p.X, p.Z), along), p.Y), flip: !flip,
                keep: (s, k) => dark[s, k] + dark[s + 1, k] + dark[s, k + 1] + dark[s + 1, k + 1] > 0.004);
            return new Wonder { Kind = "shadow", Good = false, At = new V3(at.X, g, at.Y), Yaw = Math.Atan2(outward.Y, outward.X), Radius = 0.4 };
        }

        // ------------------------------------------------------------------ seam

        /// A boulder parted cleanly in two, the faces flat as still water and a hand apart. Deep in the
        /// cut the stone holds a faint warm light, seen only when you stand in line with it.
        /// Weights: R light (the cut faces, strongest at the heart), G damp, B height.
        public static Wonder Seam(MeshBuilder mb, V2 at, Func<V2, double> ground, Rng r)
        {
            double R = r.Range(0.5, 0.68), H = R * r.Range(0.62, 0.8), g = ground(at), yaw = r.Range(0, Math.PI), gap = r.Range(0.045, 0.07);
            var ax = new V3(Math.Cos(yaw), 0, Math.Sin(yaw)); var az = new V3(-Math.Sin(yaw), 0, Math.Cos(yaw)); var up = new V3(0, 1, 0);
            var c = new V3(at.X, g + H * 0.42, at.Y); ulong ns = r.NextU();
            double tilt = r.Range(-0.12, 0.12), rz = R * r.Range(0.72, 0.9);
            for (int side = -1; side <= 1; side += 2)
            {
                int sd = side;
                Lump(mb, SeamStone, c, ax, up, az, R, H, rz, new ValueNoise(ns), 0.34, 48, 30,
                    (p, v) =>
                    {
                        double d = (p.X + p.Y * tilt) * sd;   // which side of the cut
                        if (d < gap / 2) p = new V3(p.X + (gap / 2 - d) * sd, p.Y, p.Z);
                        return p;
                    },
                    (p, v) =>
                    {
                        var l = p - c; double x = V3.Dot(l, ax) + l.Y * tilt, d = x * sd;
                        double onFace = Smooth(gap / 2 + 0.012, gap / 2 + 0.001, d);
                        double heart = 1 - Clamp01(Math.Sqrt(Math.Pow(V3.Dot(l, az) / rz, 2) + Math.Pow((l.Y + H * 0.15) / H, 2)) * 1.25);
                        return new V3(onFace * heart * heart, onFace * 0.6, Clamp01((p.Y - g) / H));
                    }, 2.9);
            }
            Pebbles(mb, ground, at, R * 0.9, R * 2.0, 5 + r.Int(5), r, 0.13);
            return new Wonder { Kind = "seam", Good = true, At = new V3(at.X, g, at.Y), Yaw = yaw, Radius = R + 0.2 };
        }
    }
}
