// Erosion of the whole island's height field, its rivers, and the inland terrain mesh (docs/LANDSCAPE.md).
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Tekton
{
    public sealed partial class Landscape
    {
        // One square grid over the island, EN nodes a side. The analytic land is sampled on it once, water
        // is routed over it and cuts it (stream power, solved implicitly), slopes too steep to stand slump
        // (thermal), and the difference is kept: Height() adds it, faded in beyond the mapped extent, so no
        // mapped point moves. Cached by seed and place for the life of the process.
        const int EN = 640;
        V2 eOrg; double eCell; float[] eD, eA; bool erodeOn;
        const double ErodeFrom = 220, ErodeFull = 760, GridFrom = 1250;
        /// Rivers, source to mouth: plan position, water height, width (m).
        public readonly List<List<(V2 at, double y, double w)>> Rivers = new List<List<(V2, double, double)>>();
        static readonly Dictionary<string, (float[] d, float[] a, List<List<int>> rivers)> erodeCache = new Dictionary<string, (float[], float[], List<List<int>>)>();

        void Erode()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var gc = c + rangeDir * 6800; double half = 12500; eCell = 2 * half / (EN - 1); eOrg = gc - new V2(half, half);
            string key = $"{seed}|{c.X:0.00}|{c.Y:0.00}|{R:0.0}|{plan.World.Half:0}|{plan.World.Buildings.Count}|{CitadelAt.X:0.0}|{Sea:0.00}";
            List<List<int>> paths;
            lock (erodeCache)
            {
                if (!erodeCache.TryGetValue(key, out var hit)) { hit = RunErosion(); erodeCache[key] = hit; }
                eD = hit.d; eA = hit.a; paths = hit.rivers;
            }
            erodeOn = true;
            foreach (var path in paths)
            {
                var line = new List<(V2, double, double)>();
                for (int k = 0; k < path.Count; k++)
                {
                    var p = Node(path[k]); double y = Height(Node(path[Math.Max(0, k - 2)])) + 0.45;
                    if (Height(p) < Sea + 0.2 && k > 2) { line.Add((p, Sea + 0.05, 26)); break; }
                    line.Add((p, Math.Max(y, Sea + 0.3), Math.Min(26, 3.5 + 0.55 * Math.Sqrt(eA[path[k]]))));
                }
                if (line.Count > 6) Rivers.Add(line);
            }
            if (Environment.GetEnvironmentVariable("TEKTON_LAND_PGM") is string pgm)
            {
                // a shaded picture of the island for checking the erosion by eye
                int n = EN; var hh = new double[n * n]; Parallel.For(0, n, j => { for (int i = 0; i < n; i++) hh[j * n + i] = Height(eOrg + new V2(i * eCell, j * eCell)); });
                var px = new byte[n * n];
                for (int j = 1; j < n - 1; j++) for (int i = 1; i < n - 1; i++)
                    {
                        int q = j * n + i; var nr = new V3(-(hh[q + 1] - hh[q - 1]) / (2 * eCell), 1, -(hh[q + n] - hh[q - n]) / (2 * eCell)).Norm;
                        double l = Math.Max(0, nr.X * -0.5 + nr.Y * 0.6 + nr.Z * -0.6) * 1.1; px[q] = hh[q] < Sea ? (byte)30 : (byte)Math.Min(255, 40 + 215 * l);
                    }
                foreach (var rv in Rivers) foreach (var pt in rv) { int i = (int)Math.Round((pt.at.X - eOrg.X) / eCell), j = (int)Math.Round((pt.at.Y - eOrg.Y) / eCell); if (i >= 0 && j >= 0 && i < n && j < n) px[j * n + i] = 0; }
                using (var f = System.IO.File.Create(pgm)) { var head = System.Text.Encoding.ASCII.GetBytes($"P5\n{n} {n}\n255\n"); f.Write(head, 0, head.Length); f.Write(px, 0, px.Length); }
            }
            if (Environment.GetEnvironmentVariable("TEKTON_LAND_DEBUG") != null) Console.Error.WriteLine($"erosion {EN}x{EN} at {eCell:0.0} m: {sw.ElapsedMilliseconds} ms, rivers {Rivers.Count}");
        }
        V2 Node(int q) => eOrg + new V2((q % EN) * eCell, (q / EN) * eCell);

        (float[], float[], List<List<int>>) RunErosion()
        {
            int n = EN, nn = n * n; var h0 = new float[nn];
            Parallel.For(0, n, j => { for (int i = 0; i < n; i++) h0[j * n + i] = (float)Height(eOrg + new V2(i * eCell, j * eCell)); });
            var h = (float[])h0.Clone(); float sea = (float)Sea + 0.3f;
            int[] dx = { 1, 1, 0, -1, -1, -1, 0, 1 }, dy = { 0, 1, 1, 1, 0, -1, -1, -1 }; var dl = new float[8]; for (int k = 0; k < 8; k++) dl[k] = (float)(eCell * Math.Sqrt(dx[k] * dx[k] + dy[k] * dy[k]));
            // the grain of the rock: harder and softer country, so no two valleys are cut alike
            var hard = new float[nn]; for (int q = 0; q < nn; q++) { var p = Node(q); hard[q] = (float)(0.45 + 1.1 * nz.At(p.X / 1900 + 77, p.Y / 1900) * nz.At(p.X / 520, p.Y / 520 + 41) * 2); }

            // Every hollow is given a way out: the sea floods up over the land in order of height, each cell
            // remembering the cell the water reached it from; where a cell lies lower than that neighbour a
            // gorge is cut on down the line until the water runs. So every drop reaches the sea, and the
            // basins of the first shape become valleys with a water gap through the ridge that closed them.
            {
                var done = new bool[nn]; var lvl = new float[nn]; var from = new int[nn]; var order = new List<int>(nn); var heap = new List<int>(nn / 8);
                void Push(int q) { heap.Add(q); int i = heap.Count - 1; while (i > 0) { int p = (i - 1) / 2; if (lvl[heap[p]] <= lvl[heap[i]]) break; (heap[p], heap[i]) = (heap[i], heap[p]); i = p; } }
                int Pop()
                {
                    int top = heap[0], last = heap.Count - 1; heap[0] = heap[last]; heap.RemoveAt(last); int i = 0;
                    while (true) { int l = 2 * i + 1, r = l + 1, m = i; if (l < last && lvl[heap[l]] < lvl[heap[m]]) m = l; if (r < last && lvl[heap[r]] < lvl[heap[m]]) m = r; if (m == i) break; (heap[m], heap[i]) = (heap[i], heap[m]); i = m; }
                    return top;
                }
                for (int q = 0; q < nn; q++) { int i = q % n, j = q / n; from[q] = -1; if (h[q] < sea || i == 0 || j == 0 || i == n - 1 || j == n - 1) { done[q] = true; lvl[q] = h[q]; Push(q); } }
                while (heap.Count > 0)
                {
                    int q = Pop(), i = q % n, j = q / n; order.Add(q);
                    for (int k = 0; k < 8; k++)
                    {
                        int a = i + dx[k], b = j + dy[k]; if (a < 0 || b < 0 || a >= n || b >= n) continue; int u = b * n + a; if (done[u]) continue;
                        done[u] = true; from[u] = q; lvl[u] = Math.Max(h[u], lvl[q]); Push(u);
                    }
                }
                foreach (int u in order)
                {
                    int v = from[u]; if (v < 0 || h[v] < h[u]) continue;
                    // small hollows fill (tarns and flats); deeper ones are cut open
                    float target = h[u] - 0.05f;
                    while (v >= 0 && h[v] > target && h[v] >= sea) { h[v] = target; target -= 0.05f; v = from[v]; }
                }
            }

            var idx = new int[nn]; var keys = new float[nn]; var rec = new int[nn]; var area = new float[nn]; var rd = new float[nn];
            // water takes the steepest way down, but the ground is never even: which of two near-equal ways wins
            // changes from cell to cell and round to round, so no gully runs on along the grid
            void Route(int turn)
            {
                for (int q = 0; q < nn; q++) { idx[q] = q; keys[q] = -h[q]; }
                Array.Sort(keys, idx);   // highest first
                for (int q = 0; q < nn; q++)
                {
                    int i = q % n, j = q / n; rec[q] = -1; area[q] = 1; if (h[q] < sea) continue;
                    float best = 0;
                    for (int k = 0; k < 8; k++)
                    {
                        int a = i + dx[k], b = j + dy[k]; if (a < 0 || b < 0 || a >= n || b >= n) continue;
                        float s = (h[q] - h[b * n + a]) / dl[k]; if (s > 0) { uint g = (uint)(q * 73856093 ^ k * 19349663 ^ turn * 83492791); g = (g ^ (g >> 13)) * 1274126177u; s *= 0.62f + 0.76f * ((g ^ (g >> 16)) & 0xffff) / 65535f; } if (s > best) { best = s; rec[q] = b * n + a; rd[q] = dl[k]; }
                    }
                }
                for (int t = 0; t < nn; t++) { int q = idx[t]; if (rec[q] >= 0) area[rec[q]] += area[q]; }
            }
            const int rounds = 26; const double cut = 1.3;
            for (int it = 0; it < rounds; it++)
            {
                Route(it);
                // lowest first: each cell is drawn down toward the cell it drains to, the more water the more
                // (a cell that gathers no water but its own is all but spared, so crests keep their height and stay sharp)
                for (int t = nn - 1; t >= 0; t--)
                {
                    int q = idx[t], r = rec[q]; if (r < 0) continue;
                    float f = (float)(cut * hard[q] * Math.Pow(Math.Max(0.06, area[q] - 0.92), 0.5) / rd[q]);
                    h[q] = (h[q] + f * h[r]) / (1 + f);
                }
                // slopes steeper than rock will stand shed their load to the cell below
                for (int sweep = 0; sweep < 2; sweep++)
                    for (int q = 0; q < nn; q++)
                    {
                        int r = rec[q]; if (r < 0 || h[r] < sea) continue;
                        float over = h[q] - h[r] - (0.85f + 0.5f * hard[q]) * rd[q]; if (over > 0) { h[q] -= 0.3f * over; h[r] += 0.3f * over; }
                    }
            }
            Route(rounds);

            // rivers: from the lake down to the sea and up to its highest spring; then the island's other great streams
            var rivers = new List<List<int>>(); var used = new bool[nn];
            List<int> Trace(int start)
            {
                var up = new List<int>(); int q = start;
                while (true)
                {
                    int i = q % n, j = q / n, bestQ = -1; float bestA = 10;
                    for (int k = 0; k < 8; k++) { int a = i + dx[k], b = j + dy[k]; if (a < 0 || b < 0 || a >= n || b >= n) continue; int u = b * n + a; if (rec[u] == q && area[u] > bestA) { bestA = area[u]; bestQ = u; } }
                    if (bestQ < 0) break; up.Add(bestQ); q = bestQ;
                }
                up.Reverse(); var path = up; q = start;
                while (q >= 0 && path.Count < 4000) { path.Add(q); if (used[q]) break; q = rec[q]; }
                foreach (var u in path) used[u] = true;
                return path;
            }
            int At(V2 p) { int i = (int)Math.Round((p.X - eOrg.X) / eCell), j = (int)Math.Round((p.Y - eOrg.Y) / eCell); return i < 1 || j < 1 || i >= n - 1 || j >= n - 1 ? -1 : j * n + i; }
            for (int pick = 0; pick < 5; pick++)
            {
                // the largest stream reaching the sea that is not already a river, and not a near neighbour of one
                int bestQ = -1; float bestA = 500;
                for (int q = 0; q < nn; q++)
                {
                    if (rec[q] < 0 || h[rec[q]] >= sea || area[q] <= bestA || used[q]) continue;
                    bool close = false; foreach (var rv in rivers) { var e = Node(rv[rv.Count - 1]) - Node(q); if (e.Len < 2500) close = true; }
                    if (!close) { bestA = area[q]; bestQ = q; }
                }
                if (bestQ >= 0) rivers.Add(Trace(bestQ));
            }
            // each river's bed: never rising downstream, and a level floor a cell to each side for the water to lie on
            foreach (var path in rivers)
            {
                var bed = new float[path.Count]; float low = float.MaxValue;
                for (int k = 0; k < path.Count; k++) { low = Math.Min(low, h[path[k]]); bed[k] = low; }
                for (int k = 0; k < path.Count; k++)
                {
                    float target = bed[Math.Min(path.Count - 1, k + 2)] - 0.35f; int i = path[k] % n, j = path[k] / n;
                    for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) { int u = (j + b) * n + i + a; if (i + a < 0 || j + b < 0 || i + a >= n || j + b >= n) continue; if (h[u] > target && h0[u] >= sea) h[u] = Math.Max(target, sea - 0.2f); }
                }
            }
            var d = new float[nn];
            for (int q = 0; q < nn; q++)
            {
                int i = q % n, j = q / n; double edge = Math.Min(Math.Min(i, n - 1 - i), Math.Min(j, n - 1 - j)) / 10.0;
                d[q] = h0[q] < sea ? 0 : (h[q] - h0[q]) * (float)Math.Min(1, edge);
            }
            return (d, area, rivers);
        }

        /// The erosion's change of height at a plan point (bilinear), before the fade at the map's edge.
        double Eroded(V2 p)
        {
            double fx = (p.X - eOrg.X) / eCell, fy = (p.Y - eOrg.Y) / eCell; int i = (int)Math.Floor(fx), j = (int)Math.Floor(fy);
            if (i < 0 || j < 0 || i >= EN - 1 || j >= EN - 1) return 0;
            if (i >= 2 && j >= 2 && i < EN - 3 && j < EN - 3)
            {
                // smoothly, and a little astray, so the grid the water was reckoned on never shows as steps
                fx += 0.38 * (nz.At(p.X / 74 + 61, p.Y / 74) - 0.5) * 2; fy += 0.38 * (nz.At(p.X / 74, p.Y / 74 + 83) - 0.5) * 2;
                int ci = (int)Math.Floor(fx + 0.5), cj = (int)Math.Floor(fy + 0.5); double a = fx - ci, b = fy - cj, sum = 0;
                double wa = 0.5 * (0.5 - a) * (0.5 - a), wb = 0.75 - a * a, wc = 0.5 * (0.5 + a) * (0.5 + a), va = 0.5 * (0.5 - b) * (0.5 - b), vb = 0.75 - b * b, vc = 0.5 * (0.5 + b) * (0.5 + b);
                for (int k = -1; k <= 1; k++) { int r = (cj + k) * EN + ci; sum += (k < 0 ? va : k == 0 ? vb : vc) * (eD[r - 1] * wa + eD[r] * wb + eD[r + 1] * wc); }
                return sum;
            }
            double u = fx - i, v = fy - j; int q = j * EN + i;
            return (eD[q] * (1 - u) + eD[q + 1] * u) * (1 - v) + (eD[q + EN] * (1 - u) + eD[q + EN + 1] * u) * v;
        }
        /// log2 of the water gathered at a plan point (0 on a ridge, 10 and more in a river's valley).
        double Flow(V2 p)
        {
            int i = (int)Math.Round((p.X - eOrg.X) / eCell), j = (int)Math.Round((p.Y - eOrg.Y) / eCell);
            return !erodeOn || i < 0 || j < 0 || i >= EN || j >= EN ? 0 : Math.Log(eA[j * EN + i], 2);
        }
        bool OnGrid(V2 p, double margin)
        {
            double fx = (p.X - eOrg.X) / eCell, fy = (p.Y - eOrg.Y) / eCell;
            return erodeOn && fx > margin && fy > margin && fx < EN - 1 - margin && fy < EN - 1 - margin && (p - c).Len - Rim(p - c) > GridFrom + 60 + margin * eCell;
        }

        /// The inland terrain: the erosion grid itself as the mesh (a node every 34 m), from 1.25 km beyond
        /// the map outward, so ridgelines and valleys stand as the water cut them. The ring mesh stops where
        /// this begins; this laps under it at its inner edge.
        void BuildGrid(Part part)
        {
            int n = EN, nn = n * n; var hh = new double[nn]; var keep = new bool[nn];
            // each node stands a little off its place, so slopes are not cut along two directions only
            V2 Jog(int i, int j) { uint g = (uint)(i * 73856093 ^ j * 19349663); g = (g ^ (g >> 13)) * 1274126177u; g ^= g >> 16; return eOrg + new V2((i + 0.5 * ((g & 0xffff) / 65535.0 - 0.5)) * eCell, (j + 0.5 * ((g >> 16) / 65535.0 - 0.5)) * eCell); }
            Parallel.For(0, n, j =>
            {
                for (int i = 0; i < n; i++) { var p = Jog(i, j); int q = j * n + i; keep[q] = (p - c).Len - Rim(p - c) > GridFrom && (!standOn || (p - Stand).Len > StandCut); hh[q] = keep[q] ? Height(p) : 0; }
            });
            var id = new int[nn]; for (int q = 0; q < nn; q++) id[q] = -1;
            bool Quad(int i, int j) { int q = j * n + i; return keep[q] && keep[q + 1] && keep[q + n] && keep[q + n + 1] && !(hh[q] < Sea - 12 && hh[q + 1] < Sea - 12 && hh[q + n] < Sea - 12 && hh[q + n + 1] < Sea - 12); }
            int V(int i, int j)
            {
                int q = j * n + i; if (id[q] >= 0) return id[q];
                var p = Jog(i, j); double h = hh[q];
                int il = Math.Max(0, i - 1), ir = Math.Min(n - 1, i + 1), jl = Math.Max(0, j - 1), jr = Math.Min(n - 1, j + 1);
                double hl = keep[j * n + il] ? hh[j * n + il] : h, hr = keep[j * n + ir] ? hh[j * n + ir] : h, hd = keep[jl * n + i] ? hh[jl * n + i] : h, hu = keep[jr * n + i] ? hh[jr * n + i] : h;
                V2 pl = Jog(il, j), pr = Jog(ir, j), pd = Jog(i, jl), pu = Jog(i, jr); V3 ea = new V3(pr.X - pl.X, hr - hl, pr.Y - pl.Y), eb = new V3(pu.X - pd.X, hu - hd, pu.Y - pd.Y);
                var nrm = new V3(eb.Y * ea.Z - eb.Z * ea.Y, eb.Z * ea.X - eb.X * ea.Z, eb.X * ea.Y - eb.Y * ea.X).Norm;
                // the inner edge goes under the ring mesh
                bool rimNode = false; for (int b = -1; b <= 1 && !rimNode; b++) for (int a = -1; a <= 1; a++) { int x = i + a, y = j + b; if (x >= 0 && y >= 0 && x < n && y < n && !keep[y * n + x]) { rimNode = true; break; } }
                id[q] = part.P.Count; part.P.Add(new V3(p.X, h - (rimNode ? 3.0 : 0), p.Y)); part.N.Add(nrm); part.UV.Add(p); part.W.Add(Weight(p, nrm, h));
                return id[q];
            }
            for (int j = 0; j + 1 < n; j++) for (int i = 0; i + 1 < n; i++)
                {
                    if (!Quad(i, j)) continue;
                    int a = V(i, j), b = V(i + 1, j), d = V(i, j + 1), e = V(i + 1, j + 1);
                    // split along the diagonal that lies in the fold of the ground, so ridges and gullies stay sharp
                    if (Math.Abs(hh[j * n + i] - hh[(j + 1) * n + i + 1]) < Math.Abs(hh[j * n + i + 1] - hh[(j + 1) * n + i])) { part.Tri.Add(a); part.Tri.Add(e); part.Tri.Add(b); part.Tri.Add(a); part.Tri.Add(d); part.Tri.Add(e); }
                    else { part.Tri.Add(a); part.Tri.Add(d); part.Tri.Add(b); part.Tri.Add(b); part.Tri.Add(d); part.Tri.Add(e); }
                }
        }

        /// The rivers' water: a ribbon along each bed, narrow at the spring and wide at the mouth.
        void BuildRivers(MeshBuilder mb)
        {
            var sp = mb.Of("sea");
            foreach (var line in Rivers)
            {
                // the path runs node to node; rounded once so it does not turn in 45 degree steps
                var pts = new List<(V2 at, double y, double w)>();
                for (int k = 0; k + 1 < line.Count; k++)
                {
                    var a = line[k]; var b = line[k + 1];
                    pts.Add((V2.Lerp(a.at, b.at, 0.25), a.y * 0.75 + b.y * 0.25, a.w * 0.75 + b.w * 0.25)); pts.Add((V2.Lerp(a.at, b.at, 0.75), a.y * 0.25 + b.y * 0.75, a.w * 0.25 + b.w * 0.75));
                }
                int i0 = sp.P.Count;
                for (int k = 0; k < pts.Count; k++)
                {
                    var t = (pts[Math.Min(pts.Count - 1, k + 1)].at - pts[Math.Max(0, k - 1)].at).Norm; var s = t.Perp;
                    double w = pts[k].w * (0.8 + 0.5 * nz.At(k * 0.31 + 5, 9.3)) * S(0, 6, k) / 2;   // pools and narrows
                    foreach (double e in new[] { -1.0, 1.0 }) { var p = pts[k].at + s * (w * e); sp.P.Add(new V3(p.X, pts[k].y, p.Y)); sp.N.Add(new V3(0, 1, 0)); sp.UV.Add(p); sp.W.Add(new V3(0, 0, 0)); }
                }
                for (int k = 0; k + 1 < pts.Count; k++) { int a = i0 + 2 * k; sp.Tri.Add(a); sp.Tri.Add(a + 1); sp.Tri.Add(a + 3); sp.Tri.Add(a); sp.Tri.Add(a + 3); sp.Tri.Add(a + 2); }
                FixWinding(sp, (sp.Tri.Count - 6 * (pts.Count - 1)));
            }
        }

        /// Turns every triangle from `fromTri` on to agree with its vertex normals (a renderer that culls
        /// back faces would otherwise drop it).
        static void FixWinding(Part part, int fromTri)
        {
            for (int t = fromTri; t + 2 < part.Tri.Count; t += 3)
            {
                var a = part.P[part.Tri[t]]; var g = V3.Cross(part.P[part.Tri[t + 1]] - a, part.P[part.Tri[t + 2]] - a); var vn = part.N[part.Tri[t]] + part.N[part.Tri[t + 1]] + part.N[part.Tri[t + 2]];
                if (g.X * vn.X + g.Y * vn.Y + g.Z * vn.Z < 0) { int x = part.Tri[t + 1]; part.Tri[t + 1] = part.Tri[t + 2]; part.Tri[t + 2] = x; }
            }
        }

        /// The home island's shore as a closed polyline in plan metres (x east, y north), `points` points,
        /// counted round the island from its middle: on each bearing the outermost place where the land
        /// stands out of the sea. For the drawn chart, so the zoom out from the doorstep ends on the true shape.
        public List<V2> ShoreOutline(int points = 200)
        {
            var mid = c + rangeDir * 6800; var ring = new List<V2>();
            for (int i = 0; i < points; i++)
            {
                double a = 2 * Math.PI * i / points; var d = new V2(Math.Cos(a), Math.Sin(a)); double t = 17000;
                while (t > 0 && Height(mid + d * t) < Sea) t -= 50;
                double lo = t, hi = t + 50; for (int k = 0; k < 7; k++) { double m = (lo + hi) / 2; if (Height(mid + d * m) < Sea) hi = m; else lo = m; }
                ring.Add(mid + d * lo);
            }
            return ring;
        }
        /// Writes the shore and the isles in the form tools/chart reads with --home-outline (x east, y south).
        public void WriteShore(string file)
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture; var polys = new List<string>();
            string Poly(List<V2> r) => "[" + string.Join(",", r.ConvertAll(q => string.Format(ci, "[{0:0.#},{1:0.#}]", q.X, -q.Y))) + "]";
            polys.Add(Poly(ShoreOutline()));
            foreach (var s in isles)
            {
                var r = new List<V2>(); double ct = Math.Cos(s.Turn), st = Math.Sin(s.Turn);
                for (int k = 0; k < 14; k++) { double a = 2 * Math.PI * k / 14, wob = 0.75 + 0.4 * s.N.At(2 + 1.3 * Math.Cos(a), 5 + 1.3 * Math.Sin(a)), lx = Math.Cos(a) * s.R * s.Long * wob, ly = Math.Sin(a) * s.R * wob; r.Add(s.At + new V2(lx * ct - ly * st, lx * st + ly * ct)); }
                polys.Add(Poly(r));
            }
            System.IO.File.WriteAllText(file, "{\"note\": \"Home island shore from the terrain (Landscape.WriteShore). Each polygon is a closed list of [x, y] in plan metres from the world's origin: x east, y south. The first is the island, the rest its isles and stacks.\", \"polygons\": [\n" + string.Join(",\n", polys) + "\n]}\n");
        }

        /// Stacks standing in the shallows off the cove's beach, a stone's throw out, so that someone on the
        /// sand stands among them even in thick mist. Each is its own size and shape.
        void ShoreStacks()
        {
            if (!HarbourOn) return; var rs = Rng.For("shore-stacks", seed, Purpose.Structure); var al = HarbourOut.Perp; double sgn = rs.Chance(0.5) ? 1 : -1;
            foreach (var (o, a, rad, tall) in new[] { (62.0, 62.0, 13.0, 31.0), (112, 118, 21, 54), (205, 52, 27, 72), (88, -92, 12, 24), (150, -150, 17, 40) })
            {
                var at = HarbourAt + HarbourOut * (o * rs.Range(0.9, 1.15)) + al * (sgn * a * rs.Range(0.9, 1.15)); if (Height(at) > Sea - 1.5) continue;
                isles.Add(new Isle { Kind = IsleKind.Stack, At = at, R = rad * rs.Range(0.85, 1.2), H = tall * rs.Range(0.85, 1.2), Long = rs.Range(1, 1.5), Turn = rs.Range(0, Math.PI), N = new ValueNoise(rs.NextU()) });
            }
        }

        V2 inlandAt; readonly List<V2> keepClear = new List<V2>();
        /// Where the `inland` camera stands: the first rise past the town's edge from which the whole
        /// volcano is in sight over the nearer hills. Kept clear of scrub so no bush stands in the lens.
        void FindViews()
        {
            double baseB = Math.Atan2(V2.Dot(rangeDir, side), V2.Dot(rangeDir, ax)), bestScore = -1e9; inlandAt = c + rangeDir * (Rim(rangeDir) + 120);
            var target = new V3(rangeAt.X, g0 + coneH * 0.3, rangeAt.Y);
            for (double d = 60; d <= 1500; d += 20) for (int k = -24; k <= 24; k++)
                {
                    var dir = Dir(baseB + k * 2.5 * Deg); var p = c + dir * (Rim(dir) + d); double h = Height(p) + 1.75; if (h < Sea + 4 || CragE(p, out _) < 2.2) continue;
                    double margin = 1e9; var to = new V2(target.X - p.X, target.Z - p.Y); double len = to.Len;
                    for (double t = 12; t < Math.Min(len, 6000); t *= 1.1) margin = Math.Min(margin, h + (target.Y - h) * t / len - Height(p + to * (t / len)));
                    double score = Math.Min(margin, 25) - 0.012 * d - 0.08 * Math.Abs(k);
                    // a place to stand: near level underfoot, and the ground ahead falling away, not rising into the lens
                    score -= 60 * (1 - Normal(p, Height(p), 4).Y);
                    foreach (double off in new[] { -0.5, -0.25, 0, 0.25, 0.5 }) foreach (double t in new[] { 20.0, 60, 150, 320 })
                        { double ca = Math.Cos(off), sa = Math.Sin(off); var dd = new V2(to.X * ca - to.Y * sa, to.X * sa + to.Y * ca) * (1 / len); score -= 0.6 * Math.Max(0, Height(p + dd * t) - (h - 1.2 - 0.02 * t)); }
                    if (score > bestScore) { bestScore = score; inlandAt = p; }
                }
            keepClear.Add(inlandAt);
        }

        /// Cameras for the land: the whole island from the air, the look inland from the town's edge, the
        /// beach among the stacks, and the coast from above the last roofs.
        public List<Camera> Cameras()
        {
            var cams = new List<Camera>();
            // island: from out over the sea beyond the town, low enough that the volcano stands against the sky
            // and the mist lies below it on the water and the low ground
            var isleAt = c - rangeDir * 3600 + rangeDir.Perp * 1500;
            cams.Add(new Camera { Name = "island", At = new V3(isleAt.X, g0 + 620, isleAt.Y), Look = V3.Plan(rangeAt - rangeDir.Perp * 600, g0 + coneH * 0.42), Fov = 58 });
            cams.Add(new Camera { Name = "inland", At = V3.Plan(inlandAt, Height(inlandAt) + 1.75), Look = V3.Plan(rangeAt, g0 + coneH * 0.42), Fov = 52 });
            // lookout: high on the mountain at the end of the climb, turned back toward the village and the sea past it
            if (AscentOn) cams.Add(new Camera { Name = "lookout", At = V3.Plan(Lookout, WildHeight(Lookout) + 1.75), Look = V3.Plan(c, g0 + 40), Fov = 40 });
            // rim: at the crater's lip, looking along it and down into the bowl
            if (standOn && (Stand - Lookout).Len > 1) { var along = (Stand - rangeAt).Norm; var toward = rangeAt + along.Perp * (calR * 0.75) - along * (calR * 0.25); cams.Add(new Camera { Name = "stand", At = V3.Plan(Stand, WildHeight(Stand) + 1.75), Look = V3.Plan(toward, WildHeight(Stand) - 90), Fov = 62 }); }
            if (HarbourOn)
            {
                // shore: at the water's edge beside the cove, looking out between the two nearest stacks
                var stacks = isles.FindAll(q => q.Kind == IsleKind.Stack); stacks.Sort((p, q) => (p.At - HarbourAt).Len.CompareTo((q.At - HarbourAt).Len));
                var look = stacks.Count > 1 ? V2.Lerp(stacks[0].At, stacks[1].At, 0.35) : stacks.Count > 0 ? stacks[0].At : HarbourAt + HarbourOut * 600;
                var alongShore = HarbourOut.Perp * (V2.Dot(HarbourOut.Perp, look - HarbourAt) > 0 ? 1 : -1);
                // on the wet black sand at the water's edge
                var stand = HarbourAt + alongShore * 105 - HarbourOut * 70; for (int k = 0; k < 400 && Height(stand) > Sea + 0.4; k++) stand = stand + HarbourOut * 0.4;
                stand = stand - HarbourOut * 1.5;
                cams.Add(new Camera { Name = "shore", At = V3.Plan(stand, Height(stand) + 1.6), Look = V3.Plan(look, Sea + (stacks.Count > 0 ? stacks[0].H * 0.42 : 20)), Fov = 64 });
                // coast: above the last roofs, the sea filling the frame beyond them
                var inl = HarbourAt - HarbourOut * 260 - alongShore * 60;
                cams.Add(new Camera { Name = "coast", At = V3.Plan(inl, Height(inl) + 48), Look = V3.Plan(HarbourAt + HarbourOut * 520 + alongShore * 120, Sea + 18), Fov = 56 });
            }
            return cams;
        }
    }
}
