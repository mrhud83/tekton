// Middle-distance meshes by vertex clustering (docs/STREAMING.md). All vertices that fall in one
// cell of a world-aligned grid become one point. Three rules keep the building's read:
//  - silhouette: the point kept is the cell's vertex farthest from the mesh centre, never an
//    average, so corners, eaves and parapets do not shrink inwards;
//  - material borders: the kept point is shared by every material in the cell, so wall, roof and
//    timber still meet without gaps, while each material keeps its own triangles;
//  - vertex weights (rubble, dirt, wear), normals and UVs are averaged per material and cell.
// Deterministic: it depends only on the input mesh.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public static class Simplify
    {
        public static MeshBuilder Cluster(MeshBuilder src, double cell)
        {
            var dst = new MeshBuilder();
            double x0 = 1e18, y0 = 1e18, z0 = 1e18, x1 = -1e18, y1 = -1e18, z1 = -1e18; int count = 0;
            foreach (var part in src.Parts.Values)
                foreach (var p in part.P) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); z0 = Math.Min(z0, p.Z); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); z1 = Math.Max(z1, p.Z); count++; }
            if (count == 0) return dst;
            var centre = new V3((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2);
            long Key(V3 p) => ((long)Math.Floor(p.X / cell) & 0x1FFFFF) << 42 | ((long)Math.Floor(p.Y / cell) & 0x1FFFFF) << 21 | ((long)Math.Floor(p.Z / cell) & 0x1FFFFF);

            var keep = new Dictionary<long, (V3 p, double d)>();
            foreach (var part in src.Parts.Values)
                foreach (var p in part.P)
                {
                    long k = Key(p); double d = (p - centre).Len;
                    if (!keep.TryGetValue(k, out var best) || d > best.d) keep[k] = (p, d);
                }
            foreach (var kv in src.Parts)
            {
                var a = kv.Value; var b = dst.Of(kv.Key);
                var index = new Dictionary<long, int>(); var map = new int[a.P.Count]; var n = new List<int>();
                for (int i = 0; i < a.P.Count; i++)
                {
                    long k = Key(a.P[i]);
                    if (!index.TryGetValue(k, out int v)) { index[k] = v = b.P.Count; b.P.Add(keep[k].p); b.N.Add(new V3(0, 0, 0)); b.UV.Add(new V2(0, 0)); b.W.Add(new V3(0, 0, 0)); n.Add(0); }
                    map[i] = v; n[v]++;
                    b.N[v] = b.N[v] + a.N[i]; b.UV[v] = b.UV[v] + a.UV[i]; b.W[v] = b.W[v] + a.W[i];
                }
                for (int v = 0; v < b.P.Count; v++) { double s = 1.0 / n[v]; b.N[v] = b.N[v].Norm; b.UV[v] = b.UV[v] * s; b.W[v] = b.W[v] * s; }
                var seen = new HashSet<(int, int, int)>();
                for (int t = 0; t < a.Tri.Count; t += 3)
                {
                    int i = map[a.Tri[t]], j = map[a.Tri[t + 1]], k = map[a.Tri[t + 2]];
                    if (i == j || j == k || i == k) continue;
                    // the same triangle (same winding) once only
                    var id = i < j && i < k ? (i, j, k) : j < k ? (j, k, i) : (k, i, j);
                    if (!seen.Add(id)) continue;
                    if (V3.Cross(b.P[j] - b.P[i], b.P[k] - b.P[i]).Len < 1e-9) continue;
                    b.Tri.Add(i); b.Tri.Add(j); b.Tri.Add(k);
                }
            }
            return dst;
        }
    }
}
