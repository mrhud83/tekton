// Measurements used by the probe and by the tests: mesh health (NaN, zero-area and flipped
// triangles), how far a building's geometry leaves its footprint, roof coverage, door sills above
// the lane, footprints under a carriageway. They only read the core's output.
using System;
using System.Collections.Generic;

namespace Tekton.Probe
{
    public sealed class MeshStats
    {
        public int Triangles, Vertices, NaN, ZeroArea, Flipped, BadIndex;
        public SortedDictionary<string, int> ByMaterial = new SortedDictionary<string, int>(StringComparer.Ordinal);
        public SortedDictionary<string, int> ZeroBy = new SortedDictionary<string, int>(StringComparer.Ordinal), FlippedBy = new SortedDictionary<string, int>(StringComparer.Ordinal);
        public bool Clean => NaN == 0 && BadIndex == 0;
    }

    public sealed class BuildingReport
    {
        public string Id, Role, Error;
        public double Area, Perimeter, MapHeight, Relief;
        /// The batter leans every wall in by 2.5 cm per metre of height, so a roof is smaller than its footprint by about its perimeter times 0.2-0.3 m.
        /// Roofs are pitched and meet over a house's inner walls, so cover is counted in plan: the share of the
        /// footprint under a roof, and the share under two (only where two roofs of one house lap at their joint).
        public bool RoofOk => RoofCover <= 1.03 && RoofCover >= 1 - 0.30 * Perimeter / Math.Max(1, Area) - 0.03 && RoofTwice <= 0.30 * Perimeter / Math.Max(1, Area) + 0.03;
        public double RoofTwice;
        public int Floors, Triangles, Edges, Fronts, Parties, Doors;
        public double WallOut;     // furthest a wall or roof vertex lies outside the footprint, no gallery (m)
        public double AllOut;      // furthest any vertex lies outside the footprint, with a gallery asked for (m)
        public double RoofCover;   // upward roof area over footprint area (1 = whole footprint roofed once)
        public double DoorDrop;    // highest door sill above the ground 1 m in front of it (m)
        public double Buried;      // deepest the wall base sits below the ground along the ring (m)
        public double Floating;    // highest the wall base sits above the ground along the ring (m, 0 if never)
        public double StreetIn;    // deepest a carriageway reaches into the footprint (m)
        public string StreetInId;
        public MeshStats Mesh;
    }

    public static class Checks
    {
        public static MeshStats Mesh(MeshBuilder mb)
        {
            var s = new MeshStats();
            foreach (var kv in mb.Parts)
            {
                var p = kv.Value; s.Vertices += p.P.Count; s.ByMaterial[kv.Key] = p.Tri.Count / 3; s.Triangles += p.Tri.Count / 3;
                foreach (var v in p.P) if (Bad(v.X) || Bad(v.Y) || Bad(v.Z)) s.NaN++;
                foreach (var v in p.N) if (Bad(v.X) || Bad(v.Y) || Bad(v.Z)) s.NaN++;
                for (int t = 0; t + 2 < p.Tri.Count; t += 3)
                {
                    int ia = p.Tri[t], ib = p.Tri[t + 1], ic = p.Tri[t + 2];
                    if (ia < 0 || ib < 0 || ic < 0 || ia >= p.P.Count || ib >= p.P.Count || ic >= p.P.Count) { s.BadIndex++; continue; }
                    var n = V3.Cross(p.P[ib] - p.P[ia], p.P[ic] - p.P[ia]);
                    if (!(n.Len > 2e-8)) { s.ZeroArea++; s.ZeroBy[kv.Key] = s.ZeroBy.TryGetValue(kv.Key, out var z0) ? z0 + 1 : 1; continue; }
                    var want = p.N[ia] + p.N[ib] + p.N[ic];
                    if (V3.Dot(n.Norm, want.Norm) < -0.2) { s.Flipped++; s.FlippedBy[kv.Key] = s.FlippedBy.TryGetValue(kv.Key, out var f0) ? f0 + 1 : 1; }
                }
            }
            return s;
        }
        static bool Bad(double x) => double.IsNaN(x) || double.IsInfinity(x);

        /// 0 inside the ring, else the distance to it.
        public static double Outside(IList<V2> ring, V2 p)
        {
            if (Geo.Inside(ring, p)) return 0;
            double d = 1e18; for (int i = 0; i < ring.Count; i++) d = Math.Min(d, Geo.SegDist(p, ring[i], ring[(i + 1) % ring.Count], out _));
            return d;
        }
        /// Furthest any vertex of the given materials (null = all) lies outside the ring.
        public static double MaxOutside(MeshBuilder mb, IList<V2> ring, params string[] mats)
        {
            double m = 0;
            foreach (var kv in mb.Parts)
            {
                if (mats != null && mats.Length > 0 && Array.IndexOf(mats, kv.Key) < 0) continue;
                foreach (var v in kv.Value.P) m = Math.Max(m, Outside(ring, new V2(v.X, v.Z)));
            }
            return m;
        }
        /// Plan area of the upward-facing triangles of one material.
        public static double UpArea(MeshBuilder mb, string mat) => UpArea(mb, new[] { mat }, null);

        /// Plan area of the upward faces of the given materials; with a ring, only the faces over that footprint
        /// (a pitched roof overhangs its walls, and the overhang is not cover).
        public static double UpArea(MeshBuilder mb, IEnumerable<string> mats, IList<V2> ring)
        {
            double a = 0;
            foreach (var mat in mats)
            {
                if (!mb.Parts.TryGetValue(mat, out var p)) continue;
                bool flat = mat == Mat.Roof;
                for (int t = 0; t + 2 < p.Tri.Count; t += 3)
                {
                    V3 p0 = p.P[p.Tri[t]], p1 = p.P[p.Tri[t + 1]], p2 = p.P[p.Tri[t + 2]];
                    var n = V3.Cross(p1 - p0, p2 - p0);
                    if (n.Y <= 0 || n.Y <= (flat ? 0.7 : 0.15) * n.Len) continue;
                    if (ring != null && !Geo.Inside(ring, new V2((p0.X + p1.X + p2.X) / 3, (p0.Z + p1.Z + p2.Z) / 3))) continue;
                    a += n.Y / 2;
                }
            }
            return a;
        }

        /// The share of a footprint that lies under an upward roof face, sampled every 0.2 m in plan, and the
        /// share that lies under two or more.
        public static double Cover(MeshBuilder mb, IEnumerable<string> mats, IList<V2> ring, out double twice)
        {
            const double h = 0.2; double x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9; twice = 0;
            foreach (var p in ring) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
            int nx = Math.Max(1, (int)Math.Ceiling((x1 - x0) / h)), ny = Math.Max(1, (int)Math.Ceiling((y1 - y0) / h)); var hits = new byte[nx * ny];
            foreach (var mat in mats)
            {
                if (!mb.Parts.TryGetValue(mat, out var part)) continue;
                for (int t = 0; t + 2 < part.Tri.Count; t += 3)
                {
                    V3 a = part.P[part.Tri[t]], b = part.P[part.Tri[t + 1]], c = part.P[part.Tri[t + 2]];
                    var n = V3.Cross(b - a, c - a); if (n.Y <= 0 || n.Y <= 0.15 * n.Len) continue;
                    V2 a2 = new V2(a.X, a.Z), b2 = new V2(b.X, b.Z), c2 = new V2(c.X, c.Z); double area = V2.Cross(b2 - a2, c2 - a2); if (Math.Abs(area) < 1e-9) continue;
                    int i0 = Math.Max(0, (int)Math.Floor((Math.Min(a.X, Math.Min(b.X, c.X)) - x0) / h - 0.5)), i1 = Math.Min(nx - 1, (int)Math.Ceiling((Math.Max(a.X, Math.Max(b.X, c.X)) - x0) / h - 0.5));
                    int j0 = Math.Max(0, (int)Math.Floor((Math.Min(a.Z, Math.Min(b.Z, c.Z)) - y0) / h - 0.5)), j1 = Math.Min(ny - 1, (int)Math.Ceiling((Math.Max(a.Z, Math.Max(b.Z, c.Z)) - y0) / h - 0.5));
                    for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
                        {
                            var q = new V2(x0 + (i + 0.5) * h, y0 + (j + 0.5) * h);
                            double u = V2.Cross(b2 - a2, q - a2) / area, v = V2.Cross(q - a2, c2 - a2) / area;
                            if (u >= 0 && v >= 0 && u + v <= 1 && hits[j * nx + i] < 255) hits[j * nx + i]++;
                        }
                }
            }
            int inside = 0, once = 0, two = 0;
            for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++)
                {
                    if (!Geo.Inside(ring, new V2(x0 + (i + 0.5) * h, y0 + (j + 0.5) * h))) continue;
                    inside++; if (hits[j * nx + i] >= 1) once++; if (hits[j * nx + i] >= 2) two++;
                }
            twice = inside > 0 ? (double)two / inside : 0;
            return inside > 0 ? (double)once / inside : 0;
        }

        /// Deepest a carriageway (street width from the map) reaches inside a footprint.
        public static double StreetIntrusion(World w, Building b, out string streetId)
        {
            double worst = 0; streetId = null; var c = Geo.Centroid(b.Ring);
            foreach (var st in w.Streets)
            {
                if (Geo.LineDist(c, st.Line, out _, out _) > 120) continue;
                double hw = st.Width / 2, len = Geo.Length(st.Line);
                for (double s = 0; s <= len; s += 1.0)
                {
                    var p = Geo.At(st.Line, s, out _);
                    double d = EdgeDist(b.Ring, p), inside = Geo.Inside(b.Ring, p) ? hw + d : hw - d;
                    if (inside > worst) { worst = inside; streetId = st.Id; }
                }
            }
            return worst;
        }
        static double EdgeDist(IList<V2> ring, V2 p) { double d = 1e18; for (int i = 0; i < ring.Count; i++) d = Math.Min(d, Geo.SegDist(p, ring[i], ring[(i + 1) % ring.Count], out _)); return d; }

        /// Builds one building alone, twice (plain, and with a gallery asked for), and measures it.
        public static BuildingReport Building(Plan plan, Building b, ulong seed, Func<MeshBuilder, Plan, Site, ulong, bool, HouseResult> build = null)
        {
            build ??= (m, pl, s, sd, gal) => House.Build(m, pl, s, sd, gallery: gal);
            var rep = new BuildingReport { Id = b.Id, Role = b.Role, Area = Math.Abs(Geo.Area(b.Ring)), MapHeight = b.Height };
            for (int i = 0; i < b.Ring.Count; i++) rep.Perimeter += (b.Ring[(i + 1) % b.Ring.Count] - b.Ring[i]).Len;
            try
            {
                var site = plan.Site(b); var hf = plan.World.Height;
                rep.Relief = site.GroundHigh - site.Ground; rep.Edges = site.Edges.Count;
                foreach (var e in site.Edges) { if (e.Kind == EdgeKind.Front) rep.Fronts++; if (e.Kind == EdgeKind.Party) rep.Parties++; }
                var mb = new MeshBuilder(); var res = build(mb, plan, site, seed, false);
                rep.Mesh = Mesh(mb); rep.Triangles = rep.Mesh.Triangles; rep.Floors = res?.Floors ?? 0;
                rep.WallOut = MaxOutside(mb, b.Ring, Mat.Wall, Mat.Roof);
                rep.RoofCover = Cover(mb, House.RoofMats, b.Ring, out rep.RoofTwice);
                if (res != null)
                {
                    rep.Doors = res.Doors.Count;
                    foreach (var d in res.Doors)
                    {
                        var front = new V2(d.at.X + d.outward.X, d.at.Z + d.outward.Z);
                        rep.DoorDrop = Math.Max(rep.DoorDrop, d.at.Y - hf.At(front));
                    }
                }
                // wall base against the real ground, sampled along the ring
                double lowWall = 1e18;
                if (mb.Parts.TryGetValue(Mat.Wall, out var wp)) foreach (var v in wp.P) lowWall = Math.Min(lowWall, v.Y);
                if (lowWall < 1e17)
                    for (int i = 0; i < b.Ring.Count; i++)
                        for (int k = 0; k < 4; k++)
                        {
                            double g = hf.At(V2.Lerp(b.Ring[i], b.Ring[(i + 1) % b.Ring.Count], k / 4.0));
                            rep.Floating = Math.Max(rep.Floating, lowWall - g); rep.Buried = Math.Max(rep.Buried, g - lowWall);
                        }
                var mg = new MeshBuilder(); build(mg, plan, site, seed, true);
                rep.AllOut = MaxOutside(mg, b.Ring);
                var mgs = Mesh(mg); rep.Mesh.NaN += mgs.NaN; rep.Mesh.BadIndex += mgs.BadIndex;
                rep.StreetIn = StreetIntrusion(plan.World, b, out rep.StreetInId);
            }
            catch (Exception ex) { rep.Error = ex.GetType().Name + ": " + ex.Message; }
            return rep;
        }

        /// Wall and roof vertices of a whole slice that stand on mapped ground but beside no mapped
        /// footprint: a building where the map has none. `slack` allows eaves and footings.
        public static int Strays(MeshBuilder mb, Plan plan, double slack, out V3 example)
        {
            int n = 0; example = new V3(0, 0, 0); double half = plan.World.Half;
            var mats = new List<string> { Mat.Wall }; mats.AddRange(House.RoofMats);
            foreach (var mat in mats)
            {
                if (!mb.Parts.TryGetValue(mat, out var p)) continue;
                foreach (var v in p.P)
                {
                    var q = new V2(v.X, v.Z);
                    if (Math.Abs(q.X) > half || Math.Abs(q.Y) > half) continue;   // beyond the map: the generated landscape
                    bool ok = false;
                    foreach (var b in plan.Near(q, slack + 1)) if (Outside(b.Ring, q) <= slack) { ok = true; break; }
                    if (!ok) { if (n == 0) example = v; n++; }
                }
            }
            return n;
        }

        /// Party edges whose shared stretch meets no Party edge of a neighbour (the classification is
        /// made per building, so a short wall against a long one can be Party on one side only).
        public static int UnpairedParty(Plan plan, IEnumerable<Building> buildings, out int total)
        {
            int bad = 0; total = 0;
            foreach (var b in buildings)
                foreach (var e in plan.Site(b).Edges)
                {
                    if (e.Kind != EdgeKind.Party) continue;
                    total++;
                    var m = V2.Lerp(e.A, e.B, (e.PartyFrom + e.PartyTo) / 2); bool paired = false;
                    foreach (var o in plan.Near(m, 2))
                    {
                        if (o == b) continue;
                        foreach (var oe in plan.Site(o).Edges) if (oe.Kind == EdgeKind.Party && Geo.SegDist(m, oe.A, oe.B, out _) < 0.6) { paired = true; break; }
                        if (paired) break;
                    }
                    if (!paired) bad++;
                }
            return bad;
        }
    }
}
