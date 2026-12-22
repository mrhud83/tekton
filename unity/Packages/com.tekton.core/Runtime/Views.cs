// Where a person would stand. The views of a player's own home, and a check that no eye-level view
// stands inside a building, a trunk, a stall or a boulder. Views are found by trying standing places on
// the finished ground and scoring them, so they hold on a 3 m lane and on a wide suburban road alike.
// Views never change what is built; only listed trees (MeshBuilder.Standing) give way to them.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public static class Views
    {
        const double Eye = 1.62;

        /// Adds `home`, `door`, `yard`, `out` and `above` for a slice made by Slicer.Home, first in the list.
        public static void Home(TownResult res, Plan plan, Slice slice)
        {
            var home = slice.Around.Find(b => b.Id == slice.HomeId); if (home == null) return;
            var site = plan.Site(home); var outF = slice.HomeOut; var front = slice.HomeFront; var list = new List<Camera>();
            var g = new Ground(res, slice, plan);
            double wallTop = 3.0;

            // home: three quarters on, from across the lane, 12-18 m away; nearer and steeper where walls leave no room
            V2 at = front + outF * 6; double best = double.NegativeInfinity;
            for (double a = -80; a <= 80; a += 5)
                for (double d = 4; d <= 18; d += 1)
                {
                    var p = front + Turn(outF, a) * d; double room = g.Room(p); if (room < 0.5) continue;
                    double across = Math.Max(0, slice.Street.Width / 2 - V2.Dot(p - Near(slice.Street, front), outF));   // metres short of the lane's far side
                    double s = -Math.Abs(Math.Abs(a) - 35) / 12 - (d < 12 ? (12 - d) * 0.6 : Math.Abs(d - 14.5) * 0.12) - across * 0.25 - Math.Max(0, 1.2 - room) * 2 - 6 * g.Blocked(p, front, 0.35) - 1.5 * g.Leaves(p, front);
                    if (s > best + 1e-9) { best = s; at = p; }
                }
            list.Add(new Camera { Name = "home", At = g.Stand(at), Look = V3.Plan(front, res.Ground(front) + wallTop * 0.75), Fov = 50 });

            // the front door: the one nearest the middle of the front that faces the same way
            (V3 at, V3 outward, double width, string id)? door = null; double bd = 1e9;
            foreach (var d in res.Doors)
            {
                if (d.id != home.Id) continue;
                double s = (new V2(d.at.X, d.at.Z) - front).Len + 12 * (1 - V2.Dot(new V2(d.outward.X, d.outward.Z), outF)) + Math.Abs(d.at.Y - res.Ground(front)) * 2;   // a door on the gallery is not the front door
                if (s < bd) { bd = s; door = d; }
            }
            if (door is var (dAt, dOut3, _, _))
            {
                var d2 = new V2(dAt.X, dAt.Z); var o = new V2(dOut3.X, dOut3.Z).Norm; best = double.NegativeInfinity; at = d2 + o * 2;
                for (double a = -60; a <= 60; a += 5)
                    for (double d = 2; d <= 4.6; d += 0.25)
                    {
                        var p = d2 + Turn(o, a) * d; double room = g.Room(p); if (room < 0.4) continue;
                        double s = -Math.Abs(d - 4) * 1.5 - Math.Abs(Math.Abs(a) - 18) / 20 - Math.Max(0, 0.8 - room) - 6 * g.Blocked(p, d2, 0.25) - g.Leaves(p, d2);
                        if (s > best + 1e-9) { best = s; at = p; }
                    }
                if (res.Lamps.Count == 0) res.Lamps.Add(new Fire { At = new V3(dAt.X - o.X * 1.35, dAt.Y, dAt.Z - o.Y * 1.35), Door = new V3(dAt.X, dAt.Y + 0.95, dAt.Z), Out = new V3(o.X, 0, o.Y), HalfWidth = 0.42, HalfHeight = 0.95, Size = 0.8 });   // the hearth, seen through the open door
                list.Add(new Camera { Name = "door", At = g.Stand(at), Look = new V3(dAt.X, dAt.Y + 1.15, dAt.Z), Fov = 55 });

                // out: on the doorstep, looking where the view runs longest, along the lane rather than square across it
                var step = d2 + o * 0.75; double y = Math.Max(res.Ground(step), dAt.Y - 0.13) + Eye; best = double.NegativeInfinity; var way = o;
                for (double a = -55; a <= 55; a += 5)
                {
                    var w = Turn(o, a); double far = 0; while (far < 45 && g.Free(step + w * (far + 1), 0.2)) far += 1;
                    double s = far / 12 - Math.Abs(Math.Abs(a) - 30) / 30;
                    // the great mountain stands in this view, a little to one side of the middle
                    var pk = new V2(res.Peak.X, res.Peak.Z) - step; if (pk.Len > 1000) s += 5 * Math.Exp(-Math.Pow((Math.Acos(Math.Max(-1, Math.Min(1, V2.Dot(w, pk.Norm)))) * 180 / Math.PI - 15) / 12, 2));
                    if (s > best + 1e-9) { best = s; way = w; }
                }
                var to = step + way * 15; list.Add(new Camera { Name = "out", At = V3.Plan(step, y), Look = V3.Plan(to, res.Ground(to) + 1.7), Fov = 60 });
                // turn0..turn4: a full circle from just off the doorstep; every way you look should hold something
                var mid = step + way * 3.5; if (!g.Free(mid, 0.5)) mid = step;
                for (int k = 0; k < 5; k++) { var w = Turn(way, 36 + 72 * k); var q = mid + w * 14; list.Add(new Camera { Name = "turn" + k, At = g.Stand(mid), Look = V3.Plan(q, res.Ground(mid) + 1.9), Fov = 66 }); }
            }

            // yard: behind or beside, looking back at the home
            best = double.NegativeInfinity; at = slice.HomeYard; V2 wall = Geo.Centroid(home.Ring);
            foreach (var e in site.Edges)
            {
                if (e.Kind == EdgeKind.Party || e.Length < 2) continue;
                double facing = V2.Dot(e.Out, outF); if (facing > 0.5) continue;   // that is the front again
                var m = V2.Lerp(e.A, e.B, 0.5);
                for (double a = -50; a <= 50; a += 10)
                    for (double d = 2; d <= 11; d += 1)
                    {
                        var p = m + Turn(e.Out, a) * d; double room = g.Room(p); if (room < 0.5) continue;
                        double s = -Math.Abs(d - 8.5) * 0.35 - facing - Math.Abs(Math.Abs(a) - 45) / 40 - Math.Max(0, 1.5 - room) - 6 * g.Blocked(p, m, 0.3) - 1.5 * g.Leaves(p, m) - (g.OnStreet(p) ? 2.5 : 0) + Math.Min(e.Length, 10) * 0.05;
                        if (s > best + 1e-9) { best = s; at = p; wall = m; }
                    }
            }
            if (best > double.NegativeInfinity) list.Add(new Camera { Name = "yard", At = g.Stand(at), Look = V3.Plan(V2.Lerp(wall, slice.HomeYard, 0.35), res.Ground(wall) + 1.6), Fov = 62 });

            // above: 45 m up, from over the lane's side, the home within its streets
            {
                var c = Geo.Centroid(home.Ring); double y = plan.World.Height.At(c); var p = c + Turn(outF, 25) * 38;
                list.Add(new Camera { Name = "above", At = V3.Plan(p, y + 45), Look = V3.Plan(c, y + 1), Fov = 50 });
            }
            res.Cameras.InsertRange(0, list);
        }

        /// `follow`: how the player is seen outdoors, from above and behind, walking up to the home's door. Indoors the
        /// player sees through their own eyes (the `door` view and beyond). Taken from the side no tree crown hides.
        static void Follow(TownResult res, Slice slice)
        {
            var o = slice.HomeOut; var at = slice.HomeFront + o * 3.0; double best = double.NegativeInfinity; V2 from = at + o * 9;
            for (double a = -85; a <= 85; a += 5)
            {
                var p = at + Turn(o, a) * 7.0; double s = -Math.Abs(a) / 60;
                foreach (var t in res.Trees) { double crown = t.Size * 0.55; s -= Math.Max(0, crown - Geo.SegDist(new V2(t.At.X, t.At.Z), p, at, out _)); }
                if (s > best + 1e-9) { best = s; from = p; }
            }
            double y = res.Ground(at); res.Cameras.Add(new Camera { Name = "follow", At = V3.Plan(from, y + 10.5), Look = V3.Plan(at - o * 1.0, y + 0.9), Fov = 48 });
        }

        /// Standing by one of the village's working places (slice.Look): "place" at eye height across it, "place2" from
        /// another side, "placeover" from above. Call it before NearGround.
        public static void Place(TownResult res, Plan plan, Slice slice)
        {
            if (!(slice.Look is V2 look)) return; Holding h = null;
            foreach (var q in res.Holdings.Made) if (h == null || (q.At - look).Len < (h.At - look).Len) h = q;
            if (h == null || (h.At - look).Len > 12) return;
            bool field = h.Kind == "field", market = h.Kind == "market"; double want = market ? h.Radius * 0.95 : field ? h.Radius * 0.9 : h.Radius + 3.0; V2? first = null;
            foreach (var name in new[] { "place", "place2" })
            {
                double best = double.NegativeInfinity; V2 eye = h.At + new V2(want, 0);
                for (int k = 0; k < 72; k++) for (double d = want - 2; d <= want + 3; d += 0.5)
                    {
                        var to = Turn(new V2(1, 0), k * 5); var p = h.At + to * d; if (res.Holdings.Covers(p, 0.4)) continue;
                        if (first is V2 f && Math.Abs(V2.Dot((f - h.At).Norm, to)) > 0.75) continue;
                        double clear = 9; foreach (var b in plan.Near(p, 30)) { if (Geo.Inside(b.Ring, p)) { clear = -1; break; } clear = Math.Min(clear, Geo.LineDist(p, b.Ring, out _, out _)); }
                        if (clear < 1.2) continue;
                        double s = -Math.Abs(d - want) * 0.4 + Math.Min(clear, 4) * 0.3;
                        for (double t = 0.1; t < 1; t += 0.1) { var w = V2.Lerp(p, h.At, t); foreach (var b in plan.Near(w, 25)) if (Geo.Inside(b.Ring, w)) s -= 6; }
                        // houses behind, not a blank wall close at either side
                        foreach (double a in new[] { -30.0, -18, 0, 18, 30 }) for (double t = 2; t < 34; t += 2)
                            { var w = p + Turn(to * -1, a) * t; bool hit = false; foreach (var b in plan.Near(w, 25)) if (Geo.Inside(b.Ring, w)) { hit = true; break; } if (hit) { s += t < d ? -2.5 : t < 26 ? 0.9 : 0.4; break; } }
                        foreach (var pc in h.Pieces) if ((pc.at - p).Len < 3.4) s -= 2.5;
                        // the light comes across the view, neither behind the eye nor in it
                        s += 1.5 * (1 - Math.Abs(V2.Dot(res.SunPlanDir.Norm, to)));
                        if (s > best + 1e-9) { best = s; eye = p; }
                    }
                double y = res.Ground(eye); first = eye;
                res.Cameras.Add(new Camera { Name = name, At = V3.Plan(eye, y + 1.62), Look = V3.Plan(h.At, res.Ground(h.At) + (field ? 0.7 : 0.75)), Fov = 54 });
                res.LayTurf?.Invoke(eye + (h.At - eye).Norm * 4.5, 7);
                if (first is V2 e0 && name == "place") { var up = h.At + (e0 - h.At).Norm * (h.Radius * 0.8 + 5); res.Cameras.Add(new Camera { Name = "placeover", At = V3.Plan(up, res.Ground(h.At) + h.Radius * 0.9 + 7), Look = V3.Plan(h.At, res.Ground(h.At)), Fov = 48 }); }
            }
        }

        /// The ground just ahead of the home's own views is seen at arm's length: give it real grass. After Clear.
        public static void NearGround(TownResult res, Slice slice)
        {
            if (slice.HomeId == null || res.LayTurf == null) return;
            Follow(res, slice);
            foreach (var name in new[] { "home", "out" })
            {
                var c = res.Cameras.Find(q => q.Name == name); if (c == null) continue;
                var at = new V2(c.At.X, c.At.Z); res.LayTurf(at + (new V2(c.Look.X, c.Look.Z) - at).Norm * 5, 7);
            }
        }

        /// Sets the listed trees round the home's views, as someone laying out a garden would: nothing stands between
        /// the eye and the door, nothing crowds the doorstep, and the great tree is a frame at the side of both views,
        /// its crown over the roof. Call it after Clear.
        public static void Trees(TownResult res, Slice slice)
        {
            var trees = res.Mesh.Standing; if (trees == null || slice.HomeId == null) return;
            var home = res.Cameras.Find(c => c.Name == "home"); var outV = res.Cameras.Find(c => c.Name == "out"); if (home == null || outV == null) return;
            V2 P(V3 v) => new V2(v.X, v.Z); double Off(V2 eye, V2 way, V2 p) { var q = p - eye; return Math.Atan2(V2.Cross(way, q), V2.Dot(way, q)) * 180 / Math.PI; }
            V2 he = P(home.At), front = slice.HomeFront, hw = (front - he).Norm, oe = P(outV.At), ow = (P(outV.Look) - oe).Norm; var g = new Ground(res, slice);
            trees.RemoveAll(t =>
            {
                if (t.Great) return false; var p = P(t.At); double crown = Math.Min(t.Size * 0.45, 3.5);
                if (Geo.SegDist(p, he, front, out _) < crown + 1.2) return true;                                   // before the house
                double d = (p - he).Len; if (d < 14 && Math.Abs(Off(he, hw, p)) < 32) return true;                 // across the near foreground
                foreach (var c in res.Cameras) if (c.At.Y - res.Ground(P(c.At)) < 3 && (p - P(c.At)).Len < crown + 3) return true;
                return (p - oe).Len < 24 && Math.Abs(Off(oe, ow, p)) < 13;                                         // down the middle of the way out
            });
            var great = trees.Find(t => t.Great); if (great == null) return;
            double best = double.NegativeInfinity; V2 at = P(great.At);
            for (double a = 0; a < 360; a += 6)
                for (double d = 5; d <= 22; d += 0.75)
                {
                    var p = front + Turn(slice.HomeOut, a) * d; if (!g.Free(p, 1.6)) continue;
                    if (Geo.SegDist(p, he, front, out _) < 4.5 || (p - he).Len < 7 || (p - oe).Len < 6) continue;
                    double h = Math.Abs(Off(he, hw, p)), w = Math.Abs(Off(oe, ow, p)); if (w < 20 && (p - oe).Len < 30) continue;
                    // a third of the way in from the edge of the home view, at the edge of the view out, near enough to roof the house
                    double s = -Math.Abs(h - 21) / 7 - Math.Abs(Math.Min(w, 60) - 34) / 22 - Math.Max(0, (p - front).Len - 9) * 0.12 - Math.Max(0, 13 - (p - he).Len) * 0.15;
                    if (s > best + 1e-9) { best = s; at = p; }
                }
            great.At = V3.Plan(at, res.Ground(at) + 0.02); res.Settle?.Invoke(at);
        }

        /// Moves every eye-level view that stands in a wall, a trunk, a prop or a tree's crown, or looks straight into
        /// a trunk, to the nearest free standing place. A view that is already clear is left exactly where it is.
        public static void Clear(TownResult res, Slice slice)
        {
            var g = new Ground(res, slice);
            foreach (var cam in res.Cameras)
            {
                var p = new V2(cam.At.X, cam.At.Z); double up = cam.At.Y - res.Ground(p);
                if (up > 3 || cam.Name == "out" || cam.Name == "stall") continue;
                var way = (new V2(cam.Look.X, cam.Look.Z) - p).Norm; if (g.Room(p) >= 0.35 && !g.InCrown(p, way)) continue;
                for (double r = 0.25; r <= 12; r += 0.25)
                {
                    V2 best = p; double room = 0.5; bool found = false;
                    for (int k = 0; k < 24; k++) { var q = p + Turn(new V2(1, 0), k * 15) * r; double m = g.InCrown(q, way) ? 0 : g.Room(q); if (m > room) { room = m; best = q; found = true; } }
                    if (found) { cam.At = V3.Plan(best, res.Ground(best) + up); break; }
                }
            }
        }

        /// How much free ground is round a standing place, for reports and tests: 0 inside a building, a trunk or a prop.
        public static double Room(TownResult res, Slice slice, V2 p) => new Ground(res, slice).Room(p);

        static V2 Turn(V2 v, double deg) { double a = deg * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a); return new V2(v.X * c - v.Y * s, v.X * s + v.Y * c); }
        static V2 Near(Street st, V2 p) { Geo.LineDist(p, st.Line, out int seg, out double t); return V2.Lerp(st.Line[seg], st.Line[seg + 1], t); }

        sealed class Ground
        {
            readonly TownResult res; readonly Slice slice; readonly Plan plan;
            public Ground(TownResult r, Slice s, Plan p = null) { res = r; slice = s; plan = p; }
            public V3 Stand(V2 p) => V3.Plan(p, res.Ground(p) + Eye);
            public bool OnStreet(V2 p) { if (plan != null) foreach (var st in plan.World.Streets) if (st.Kind != "trail" && Geo.LineDist(p, st.Line, out _, out _) < st.Width / 2) return true; return false; }
            public bool Free(V2 p, double clear) => Room(p) >= clear;
            /// Metres to the nearest wall, trunk or prop.
            public double Room(V2 p)
            {
                double m = 50;
                foreach (var b in slice.Around)
                {
                    if (Geo.Inside(b.Ring, p)) return 0;
                    for (int i = 0; i < b.Ring.Count; i++) m = Math.Min(m, Geo.SegDist(p, b.Ring[i], b.Ring[(i + 1) % b.Ring.Count], out _));
                }
                foreach (var t in slice.Trees) m = Math.Min(m, (t.At - p).Len - 0.5);
                foreach (var k in res.KeepOut) m = Math.Min(m, (k.at - p).Len - k.radius);
                return Math.Max(0, m);
            }
            /// The share of the line of sight that runs through other buildings, trunks and props.
            public double Blocked(V2 from, V2 to, double clear)
            {
                int n = Math.Max(2, (int)Math.Ceiling((to - from).Len / 0.5)), hit = 0;
                for (int k = 1; k < n; k++)
                {
                    var p = V2.Lerp(from, to, (double)k / n); bool bad = false;
                    foreach (var b in slice.Around) if (Geo.Inside(b.Ring, p)) { bad = true; break; }
                    if (!bad) foreach (var t in slice.Trees) if ((t.At - p).Len < clear + 0.3) { bad = true; break; }
                    if (!bad) foreach (var q in res.KeepOut) if (q.radius > 0.6 && (q.at - p).Len < q.radius) { bad = true; break; }
                    if (bad) hit++;
                }
                return hit == 0 ? 0 : 0.5 + (double)hit / n;
            }
            /// True where a trunk is within 3.2 m (inside a crown), or stands less than 1.3 m off the line of sight in the first 7 m.
            public bool InCrown(V2 p, V2 way)
            {
                bool Bad(V2 t) { var d = t - p; double on = V2.Dot(d, way); return d.Len < 3.2 || on > 0 && on < 7 && Math.Abs(V2.Dot(d, way.Perp)) < 1.3; }
                foreach (var t in slice.Trees) if (Bad(t.At)) return true;
                return res.KeepOut.Count > 0 && Bad(res.KeepOut[0].at);   // the lane's own olive is the first thing Town keeps clear
            }
            /// 0-1: how much a tree's crown hangs in the view.
            public double Leaves(V2 from, V2 to)
            {
                double m = 0;
                foreach (var t in slice.Trees) { double d = Geo.SegDist(t.At, from, to, out _); m = Math.Max(m, 1 - d / 2.6); }
                foreach (var q in res.KeepOut) if (q.radius > 0.6) m = Math.Max(m, 1 - Geo.SegDist(q.at, from, to, out _) / 3.0);
                return Math.Max(0, m);
            }
        }
    }
}
