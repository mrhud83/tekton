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
        public bool RoofOk => RoofCover <= 1.03 && RoofCover >= 1 - 0.30 * Perimeter / Math.Max(1, Area) - 0.03;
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
        public static double UpArea(MeshBuilder mb, string mat)
        {
            if (!mb.Parts.TryGetValue(mat, out var p)) return 0;
            double a = 0;
            for (int t = 0; t + 2 < p.Tri.Count; t += 3)
            {
                var n = V3.Cross(p.P[p.Tri[t + 1]] - p.P[p.Tri[t]], p.P[p.Tri[t + 2]] - p.P[p.Tri[t]]);
                if (n.Y > 0 && n.Y > 0.7 * n.Len) a += n.Y / 2;
            }
            return a;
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
                rep.RoofCover = rep.Area > 0 ? UpArea(mb, Mat.Roof) / rep.Area : 0;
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
            foreach (var mat in new[] { Mat.Wall, Mat.Roof })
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
