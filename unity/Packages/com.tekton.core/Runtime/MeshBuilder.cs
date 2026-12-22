// Collects triangles by material, with per-vertex weights the surface shader blends on:
//   W.x  rubble   how much of the lime render has worn off to the stone beneath (0 lime .. 1 stone)
//   W.y  dirt     dust and splash darkening near the ground
//   W.z  wear     edge and threshold wear
// UVs are world metres (1:1 material scale), never stretched across a whole wall.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Tekton
{
    public sealed class Part
    {
        public readonly List<V3> P = new List<V3>();
        public readonly List<V3> N = new List<V3>();
        public readonly List<V2> UV = new List<V2>();
        public readonly List<V3> W = new List<V3>();
        public readonly List<int> Tri = new List<int>();
    }

    /// A whole tree to stand here, drawn by the engine from one shared model instead of being modelled in place.
    public sealed class StandingTree { public string Kind; public V3 At; public double Size, Yaw; public bool Great; public V2 Wind; }

    public sealed class MeshBuilder
    {
        /// When set, trees are listed here and no tree is modelled into the mesh.
        public List<StandingTree> Standing;
        /// Lists a tree if trees are being listed; false means the caller must model it. The turn comes from the
        /// place alone, so a tree keeps its stance whatever is built round it.
        public bool Stand(string kind, V3 at, double size, V2? wind = null, bool great = false)
        {
            if (Standing == null) return false;
            var r = Rng.For(FormattableString.Invariant($"tree:{at.X:0.0},{at.Z:0.0}"), 1, Purpose.Vegetation, 9);
            Standing.Add(new StandingTree { Kind = kind, At = at, Size = size, Yaw = r.Range(0, 2 * Math.PI), Great = great, Wind = wind ?? new V2(0, 0) }); return true;
        }

        public readonly SortedDictionary<string, Part> Parts = new SortedDictionary<string, Part>(StringComparer.Ordinal);
        public Func<V3, V3> Weights = p => new V3(0, 0, 0);

        public Part Of(string mat) { if (!Parts.TryGetValue(mat, out var p)) Parts[mat] = p = new Part(); return p; }
        public int Triangles { get { int n = 0; foreach (var p in Parts.Values) n += p.Tri.Count / 3; return n; } }

        /// A flat quad a-b-c-d (counter-clockwise seen from the front), UVs from a planar projection.
        public void Quad(string mat, V3 a, V3 b, V3 c, V3 d, V3? weights = null)
        {
            var n = V3.Cross(b - a, d - a).Norm;
            var part = Of(mat); int i = part.P.Count;
            foreach (var p in new[] { a, b, c, d }) { part.P.Add(p); part.N.Add(n); part.UV.Add(Planar(p, n)); part.W.Add(weights ?? Weights(p)); }
            part.Tri.Add(i); part.Tri.Add(i + 1); part.Tri.Add(i + 2); part.Tri.Add(i); part.Tri.Add(i + 2); part.Tri.Add(i + 3);
        }
        public void Tri(string mat, V3 a, V3 b, V3 c)
        {
            var n = V3.Cross(b - a, c - a).Norm;
            var part = Of(mat); int i = part.P.Count;
            foreach (var p in new[] { a, b, c }) { part.P.Add(p); part.N.Add(n); part.UV.Add(Planar(p, n)); part.W.Add(Weights(p)); }
            part.Tri.Add(i); part.Tri.Add(i + 1); part.Tri.Add(i + 2);
        }
        /// A wall face subdivided into cells of at most `cell` metres, so displacement and per-vertex
        /// weights have vertices to work on. Corners a (bottom left), b (bottom right), c (top right), d (top left).
        public void Grid(string mat, V3 a, V3 b, V3 c, V3 d, double cell = 0.5)
        {
            int nu = Math.Max(1, (int)Math.Ceiling((b - a).Len / cell)), nv = Math.Max(1, (int)Math.Ceiling((d - a).Len / cell));
            var n = V3.Cross(b - a, d - a).Norm;
            var part = Of(mat); int i0 = part.P.Count;
            for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++)
                {
                    double u = (double)i / nu, v = (double)j / nv;
                    var bottom = a + (b - a) * u; var top = d + (c - d) * u; var p = bottom + (top - bottom) * v;
                    part.P.Add(p); part.N.Add(n); part.UV.Add(Planar(p, n)); part.W.Add(Weights(p));
                }
            for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++)
                {
                    int q = i0 + j * (nu + 1) + i;
                    part.Tri.Add(q); part.Tri.Add(q + 1); part.Tri.Add(q + nu + 2); part.Tri.Add(q); part.Tri.Add(q + nu + 2); part.Tri.Add(q + nu + 1);
                }
        }
        /// An oriented box: centre, half sizes along the three axes (ax, ay, az are unit vectors).
        public void Box(string mat, V3 c, V3 ax, V3 ay, V3 az, double hx, double hy, double hz, bool bottom = true)
        {
            // the box is symmetric, so a left-handed axis set only needs its third axis turned
            if (V3.Dot(V3.Cross(ax, ay), az) < 0) az = az * -1;
            V3 P(int sx, int sy, int sz) => c + ax * (sx * hx) + ay * (sy * hy) + az * (sz * hz);
            Quad(mat, P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1));    // +z
            Quad(mat, P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1)); // -z
            Quad(mat, P(1, -1, 1), P(1, -1, -1), P(1, 1, -1), P(1, 1, 1));     // +x
            Quad(mat, P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1)); // -x
            Quad(mat, P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), P(-1, 1, -1));     // +y
            if (bottom) Quad(mat, P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1)); // -y
        }
        /// A polygon in plan at height h, facing up (or down), triangulated by ear clipping.
        public void Floor(string mat, IList<V2> ring, double h, bool up = true)
        {
            var r = Geo.Ccw(ring);
            foreach (var t in Earcut(r))
            {
                var a = V3.Plan(r[t.Item1], h); var b = V3.Plan(r[t.Item2], h); var c = V3.Plan(r[t.Item3], h);
                // plan CCW (x east, y north) is clockwise seen from above in x-up-z space: swap for an upward face
                if (up) Tri(mat, a, c, b); else Tri(mat, a, b, c);
            }
        }
        /// A surface of revolution about a vertical axis: profile points (radius, height), segments round.
        public void Lathe(string mat, V3 at, IList<V2> profile, int segments, double phase = 0)
        {
            var part = Of(mat); int i0 = part.P.Count; int m = profile.Count;
            for (int s = 0; s <= segments; s++)
            {
                double a = phase + 2 * Math.PI * s / segments, ca = Math.Cos(a), sa = Math.Sin(a);
                for (int k = 0; k < m; k++)
                {
                    var pr = profile[k];
                    var p = at + new V3(ca * pr.X, pr.Y, sa * pr.X);
                    // normal from the profile's slope
                    var prev = profile[Math.Max(0, k - 1)]; var next = profile[Math.Min(m - 1, k + 1)];
                    double dr = next.X - prev.X, dh = next.Y - prev.Y;
                    var n = new V3(ca * dh, -dr, sa * dh).Norm;
                    part.P.Add(p); part.N.Add(n); part.UV.Add(new V2((double)s / segments * 2 * Math.PI * 0.25, pr.Y)); part.W.Add(Weights(p));
                }
            }
            for (int s = 0; s < segments; s++) for (int k = 0; k < m - 1; k++)
                {
                    int q = i0 + s * m + k, r = q + m;
                    part.Tri.Add(q); part.Tri.Add(q + 1); part.Tri.Add(r + 1); part.Tri.Add(q); part.Tri.Add(r + 1); part.Tri.Add(r);
                }
        }

        static V2 Planar(V3 p, V3 n)
        {
            double ax = Math.Abs(n.X), ay = Math.Abs(n.Y), az = Math.Abs(n.Z);
            if (ay >= ax && ay >= az) return new V2(p.X, p.Z);
            // walls: u along the wall, v up
            var u = new V3(-n.Z, 0, n.X).Norm;
            return new V2(V3.Dot(p, u), p.Y);
        }

        /// Ear clipping for a simple counter-clockwise ring (plan coordinates).
        public static List<(int, int, int)> Earcut(IList<V2> r)
        {
            var idx = new List<int>(); for (int i = 0; i < r.Count; i++) idx.Add(i);
            var res = new List<(int, int, int)>();
            int guard = 0;
            while (idx.Count > 3 && guard++ < 10000)
            {
                bool cut = false;
                for (int k = 0; k < idx.Count; k++)
                {
                    int ia = idx[(k + idx.Count - 1) % idx.Count], ib = idx[k], ic = idx[(k + 1) % idx.Count];
                    V2 a = r[ia], b = r[ib], c = r[ic];
                    if (V2.Cross(b - a, c - b) <= 1e-12) continue;
                    bool inside = false;
                    foreach (var j in idx) { if (j == ia || j == ib || j == ic) continue; if (InTri(r[j], a, b, c)) { inside = true; break; } }
                    if (inside) continue;
                    res.Add((ia, ib, ic)); idx.RemoveAt(k); cut = true; break;
                }
                if (!cut) { idx.RemoveAt(0); }
            }
            if (idx.Count == 3) res.Add((idx[0], idx[1], idx[2]));
            return res;
        }
        static bool InTri(V2 p, V2 a, V2 b, V2 c) => V2.Cross(b - a, p - a) > 0 && V2.Cross(c - b, p - b) > 0 && V2.Cross(a - c, p - c) > 0;

        /// Wavefront OBJ with one group per material; vertex colours carry the weights (Blender reads
        /// "v x y z r g b"). Coordinates are written x east, y up, z = -north (a right-handed file).
        public void WriteObj(string file, V3 offset)
        {
            // written out in pieces: a town near the home is more text than one string can hold
            using var file1 = new StreamWriter(file); var s = new StringBuilder(); var ci = CultureInfo.InvariantCulture; int baseV = 1;
            void Flush(bool force = false) { if (force || s.Length > (1 << 22)) { file1.Write(s.ToString()); s.Clear(); } }
            s.Append("# Tekton generated mesh\n");
            foreach (var kv in Parts)
            {
                var p = kv.Value;
                s.Append("o ").Append(kv.Key).Append('\n').Append("usemtl ").Append(kv.Key).Append('\n');
                for (int i = 0; i < p.P.Count; i++) { Flush(); var v = p.P[i] - offset; var w = p.W[i]; s.Append(string.Format(ci, "v {0:0.####} {1:0.####} {2:0.####} {3:0.###} {4:0.###} {5:0.###}\n", v.X, v.Y, -v.Z, w.X, w.Y, w.Z)); }
                foreach (var t in p.UV) { Flush(); s.Append(string.Format(ci, "vt {0:0.####} {1:0.####}\n", t.X, t.Y)); }
                for (int t = 0; t < p.Tri.Count; t += 3)
                {
                    // the z flip mirrors the file, so the winding flips too
                    int a = p.Tri[t] + baseV, b = p.Tri[t + 2] + baseV, c = p.Tri[t + 1] + baseV;
                    s.Append($"f {a}/{a} {b}/{b} {c}/{c}\n"); Flush();
                }
                baseV += p.P.Count;
            }
            Flush(true);
        }
    }
}
