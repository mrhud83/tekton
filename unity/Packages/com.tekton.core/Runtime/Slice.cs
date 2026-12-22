// Picks a stretch of real street for the hero slice: 36 m that feels like a village lane. What counts is
// what a walker would feel: walls close on at least one side, houses rather than blocks, doors, some
// greenery, a gentle ground, and a lane rather than a service alley or an arterial road. Every part of
// the score is kept in Parts so a choice can be explained. Deterministic: the same world always gives
// the same slice. Nothing is placed relative to a camera.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public sealed class Slice
    {
        public Street Street;
        public double S0, S1;              // distance along the street line
        public V2 Centre, Dir;             // middle of the stretch and the street's heading there
        public List<Building> Fronting = new List<Building>();   // houses whose front faces this stretch
        public List<Building> Around = new List<Building>();     // everything within the build radius
        public List<Lot> Lots = new List<Lot>();
        public List<Tree> Trees = new List<Tree>();
        public double Score;
        public double Radius;
        /// Closeness of the walls on the closer and the more open side, 0 (nothing within 16 m) to 1 (all within 3 m).
        public double Closed, Open;
        /// What each quality added to the score, for reports.
        public string Parts;

        /// The player's own building, or null. It is always built as a lived-in house, whatever its size or role.
        public string HomeId;
        /// The middle of the home's front wall, the way it faces, and the middle of the open ground behind or beside it.
        public V2 HomeFront, HomeOut, HomeYard;
        /// Another place the eye stands (a market, a field's edge): ground, turf and houses are made as finely there as at the home.
        public V2? Look;
        /// Every mapped building near the slice, whether or not it is built in full, so that what is decided by "is this
        /// ground free" never changes with how finely a house happens to be made. Set by Town.BuildSlice.
        public List<Building> Known;
        Dictionary<long, List<Building>> knownGrid; const double KnownCell = 8;
        static long KnownKey(double x, double y) => ((long)Math.Floor(x / KnownCell) << 32) ^ ((long)Math.Floor(y / KnownCell) & 0xFFFFFFFFL);
        /// The known buildings within 8 m of a point (a few more may be given).
        public List<Building> By(V2 p)
        {
            if (Known == null) return Around;
            if (knownGrid == null)
            {
                knownGrid = new Dictionary<long, List<Building>>();
                foreach (var b in Known)
                {
                    double x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9; foreach (var q in b.Ring) { x0 = Math.Min(x0, q.X); y0 = Math.Min(y0, q.Y); x1 = Math.Max(x1, q.X); y1 = Math.Max(y1, q.Y); }
                    for (double x = Math.Floor((x0 - 8) / KnownCell); x <= Math.Floor((x1 + 8) / KnownCell); x++) for (double y = Math.Floor((y0 - 8) / KnownCell); y <= Math.Floor((y1 + 8) / KnownCell); y++)
                        { long k = KnownKey((x + 0.5) * KnownCell, (y + 0.5) * KnownCell); if (!knownGrid.TryGetValue(k, out var l)) knownGrid[k] = l = new List<Building>(); l.Add(b); }
                }
            }
            return knownGrid.TryGetValue(KnownKey(p.X, p.Y), out var got) ? got : None;
        }
        static readonly List<Building> None = new List<Building>();

        /// The best stretch, or null where no street has a building facing it. `near` pulls the choice
        /// towards a point (a player's own door).
        public static Slice Pick(Plan plan, double length = 36, double radius = 70, string streetId = null, V2? near = null)
        {
            var all = Rank(plan, length, radius, streetId, near);
            if (all.Count == 0) return null;
            var best = all[0];
            foreach (var b in plan.Near(best.Centre, radius)) if ((Geo.Centroid(b.Ring) - best.Centre).Len < radius) best.Around.Add(b);
            best.Around.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            foreach (var l in plan.World.Lots) if ((Geo.Centroid(l.Ring) - best.Centre).Len < radius) best.Lots.Add(l);
            foreach (var t in plan.World.Trees) if ((t.At - best.Centre).Len < radius) best.Trees.Add(t);
            best.Radius = radius;
            return best;
        }

        /// The best stretch of every street that has one, best first. Two buildings must front it; only
        /// where no street has two (a farm, a last house) is one enough.
        public static List<Slice> Rank(Plan plan, double length = 36, double radius = 70, string streetId = null, V2? near = null)
        {
            var l = new List<Slice>();
            for (int need = 2; need >= 1 && l.Count == 0; need--)
                foreach (var st in plan.World.Streets)
                {
                    if (streetId != null && st.Id != streetId) continue;
                    if (!Walkable(st)) continue;
                    var L = Geo.Length(st.Line);
                    if (L < length + 8) continue;
                    Slice best = null;
                    for (double s0 = 4; s0 + length <= L - 4; s0 += 4)
                    {
                        var c = Geo.At(st.Line, s0 + length / 2, out var dir);
                        var cand = Evaluate(plan, st, s0, s0 + length, c, dir, radius, need, near);
                        if (cand != null && (best == null || cand.Score > best.Score + 1e-9)) best = cand;
                    }
                    if (best != null) l.Add(best);
                }
            l.Sort((a, b) => Math.Abs(a.Score - b.Score) > 1e-9 ? b.Score.CompareTo(a.Score) : string.CompareOrdinal(a.Street.Id, b.Street.Id));
            return l;
        }

        /// A road or main street, or a pedestrian lane. Not a car-park aisle, a private drive, a pavement, a flight of steps or a field path.
        static bool Walkable(Street st)
        {
            var tag = st.Tag ?? "";
            if (st.Kind == "trail") return tag.StartsWith("ped") || tag.StartsWith("alley") && st.MapWidth >= 2;
            return (st.Kind == "road" || st.Kind == "main") && !tag.StartsWith("aisle") && !tag.StartsWith("drive");
        }

        static double Clamp01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;

        static Slice Evaluate(Plan plan, Street st, double s0, double s1, V2 c, V2 dir, double radius, int need, V2? near)
        {
            var hf = plan.World.Height; double length = s1 - s0;
            var close = new List<Building>(plan.Near(c, 45));
            var fronting = new List<Building>();
            foreach (var b in close)
                foreach (var e in plan.Site(b).Edges)
                {
                    if (e.Kind != EdgeKind.Front || e.Street != st || e.DoorSide) continue;
                    var m = V2.Lerp(e.A, e.B, 0.5);
                    if (Math.Abs(V2.Dot(m - c, dir)) <= length / 2 && e.Length > 3) { fronting.Add(b); break; }
                }
            if (fronting.Count < need) return null;

            // how close the walls stand on each side, seen from the lane every 3 m: a house counts whole, a big block a third
            double[] side = { 0, 0 }; int n = 0, covered = 0;
            for (double s = s0 + 1.5; s < s1; s += 3, n++)
            {
                var p = Geo.At(st.Line, s, out var d);
                foreach (var b in close) if (Geo.Inside(b.Ring, p)) { covered++; break; }
                for (int k = 0; k < 2; k++)
                {
                    var ray = d.Perp * (k == 0 ? 1 : -1); double best = st.Width / 2 + 16; Building hit = null;
                    foreach (var b in close)
                        for (int i = 0; i < b.Ring.Count; i++) { var t = RayHit(p, ray, b.Ring[i], b.Ring[(i + 1) % b.Ring.Count]); if (t < best) { best = t; hit = b; } }
                    if (hit != null) side[k] += Clamp01((16 - (best - st.Width / 2)) / 13) * (hit.Role == "house" && !hit.Small && Math.Abs(Geo.Area(hit.Ring)) < 400 ? 1 : 0.35);
                }
            }
            double closed = Math.Max(side[0], side[1]) / n, open = Math.Min(side[0], side[1]) / n;

            // joined houses, and houses at all
            int joined = 0, houses = 0; double relief = 0;
            foreach (var b in fronting)
            {
                var site = plan.Site(b); relief = Math.Max(relief, site.GroundHigh - site.Ground);
                if (b.Role == "house" && !b.Small) houses++;
                foreach (var e in site.Edges) if (e.Kind == EdgeKind.Party) { joined++; break; }
            }

            // greenery: open ground within 45 m, and trees
            double lot = 0; int trees = 0;
            foreach (var l in plan.World.Lots) { var d = (Geo.Centroid(l.Ring) - c).Len; if (d < 45) lot = Math.Max(lot, 1 - d / 45); }
            foreach (var t in plan.World.Trees) if ((t.At - c).Len < 30) trees++;

            // a lane, not an arterial road; not the rear alley that faces the backs of houses; unpaved is better
            var tag = st.Tag ?? "";
            double lane = tag.StartsWith("alley") ? -4.5 : st.Kind == "main" ? (st.MapWidth < 9 ? -0.5 : -3) : 1.5;
            if (tag == "u" || tag.EndsWith(":u")) lane += 0.5;
            if (st.Width < 3) lane -= (3 - st.Width) * 1.5;   // too tight to stand back and see a house
            // a wide road within earshot, or a pavement that only follows a road
            double busy = 0;
            foreach (var o in plan.World.Streets)
            {
                if (o == st || o.Kind == "trail") continue;
                double d = Geo.LineDist(c, o.Line, out int sg, out _);
                if (o.Kind == "main" && o.MapWidth > 9 && d < 30) busy = Math.Max(busy, 1.5);
                if (st.Kind == "trail" && d < o.Width / 2 + 6 && Math.Abs(V2.Dot((o.Line[sg + 1] - o.Line[sg]).Norm, dir)) > 0.85) busy = Math.Max(busy, 6);
            }
            // steep ground: the lane itself, and what stands on it
            double grade = Math.Abs(hf.At(Geo.At(st.Line, s1, out var d1)) - hf.At(Geo.At(st.Line, s0, out var d0))) / length;
            double steep = Math.Max(0, grade - 0.10) * 25 + Math.Max(0, relief - 2) * 0.4;
            double bend = Math.Acos(Math.Max(-1, Math.Min(1, V2.Dot(d0, d1)))) * 180 / Math.PI;
            // the map must reach past the built disc
            double edge = Math.Min(plan.World.Half - Math.Abs(c.X), plan.World.Half - Math.Abs(c.Y)), margin = Clamp01(1 - edge / (radius + 15));

            var part = new (string name, double v)[]
            {
                ("closed", 5 * closed), ("open", 1.5 * Math.Min(open, 0.6)), ("houses", Math.Min(houses, 6) * 0.7), ("joined", Math.Min(joined, 5) * 0.5),
                ("lot", lot * 2), ("trees", Math.Min(trees, 5) * 0.3), ("lane", lane), ("bend", bend > 4 && bend < 50 ? 0.5 : 0), ("busy", -busy), ("steep", -Math.Min(6, steep)),
                ("under", -6.0 * covered / n), ("edge", -6 * margin), ("far", near is V2 h ? -0.08 * (h - c).Len : 0),
            };
            double score = 0; var text = new List<string>();
            foreach (var q in part) { score += q.v; if (Math.Abs(q.v) > 0.005) text.Add($"{q.name} {q.v:0.0}"); }
            return new Slice { Street = st, S0 = s0, S1 = s1, Centre = c, Dir = dir, Fronting = fronting, Score = score, Closed = closed, Open = open, Parts = string.Join(", ", text) };
        }

        /// Distance along a ray to a segment, or infinity.
        static double RayHit(V2 p, V2 dir, V2 a, V2 b)
        {
            var e = b - a; double den = V2.Cross(dir, e); if (Math.Abs(den) < 1e-9) return double.PositiveInfinity;
            double t = V2.Cross(a - p, e) / den, u = V2.Cross(a - p, dir) / den;
            return t >= 0 && u >= 0 && u <= 1 ? t : double.PositiveInfinity;
        }
    }

    /// The slice round a player's own home. A world made from a player's coordinates has their home at its origin.
    public static class Slicer
    {
        /// The home is the building holding the origin, else the nearest house-sized one within `reach` metres.
        /// Null where there is none, or no street. `at` takes another point for the origin (test worlds). The seed changes nothing here: which building is home, and
        /// which way it faces, are the map's facts.
        public static Slice Home(Plan plan, ulong seed, double radius = 70, double reach = 40, V2? at = null)
        {
            var o = at ?? new V2(0, 0); Building home = null; double best = reach;
            foreach (var b in plan.World.Buildings) if (Geo.Inside(b.Ring, o)) { home = b; break; }
            if (home == null)
                foreach (var b in plan.Near(o, reach))
                {
                    double area = Math.Abs(Geo.Area(b.Ring)); if (b.Small || b.Role != "house" || area < 40 || area > 400) continue;
                    double d = 1e9; for (int i = 0; i < b.Ring.Count; i++) d = Math.Min(d, Geo.SegDist(o, b.Ring[i], b.Ring[(i + 1) % b.Ring.Count], out _));
                    if (d < best - 1e-9 || Math.Abs(d - best) <= 1e-9 && home != null && string.CompareOrdinal(b.Id, home.Id) < 0) { best = d; home = b; }
                }
            if (home == null) return null;
            var site = plan.Site(home);

            // the front: a real street before a footpath, a near one before a far one, then the longer wall
            Edge front = null; double fs = double.NegativeInfinity;
            foreach (var e in site.Edges)
            {
                if (e.Length < 0.05) continue;
                double v = e.Kind == EdgeKind.Front ? 100 - e.StreetGap + Math.Min(e.Length, 12) * 0.8 - (e.Street == null || e.Street.Kind == "trail" ? 8 : 0) - (e.Street?.Tag != null && (e.Street.Tag.StartsWith("alley") || e.Street.Tag.StartsWith("drive") || e.Street.Tag.StartsWith("aisle")) ? 8 : 0)
                    : e.Kind == EdgeKind.Side ? 50 + e.Length : e.Length;
                if (v > fs + 1e-9) { fs = v; front = e; }
            }
            if (front == null) return null;
            var m = V2.Lerp(front.A, front.B, 0.5);
            var st = front.Street;
            if (st == null) { double d = 1e9; foreach (var q in plan.World.Streets) { var k = Geo.LineDist(m, q.Line, out _, out _); if (k < d) { d = k; st = q; } } }
            if (st == null) return null;

            // the stretch of street before the home; the slice's middle lies between the home and the street, so both are near
            Geo.LineDist(m, st.Line, out int seg, out double t); double s = t * (st.Line[seg + 1] - st.Line[seg]).Len, L = Geo.Length(st.Line);
            for (int i = 0; i < seg; i++) s += (st.Line[i + 1] - st.Line[i]).Len;
            double s0 = Math.Max(0, Math.Min(s - 12, L - 36)), s1 = Math.Min(L, s0 + 36);
            var on = Geo.At(st.Line, s, out var dir); var hc = Geo.Centroid(home.Ring);
            var sl = new Slice { Street = st, S0 = s0, S1 = s1, Dir = dir, Radius = radius, HomeId = home.Id, HomeFront = m, HomeOut = front.Out };
            sl.Centre = (hc - on).Len < 40 ? V2.Lerp(on, hc, 0.6) : hc;   // far from any street, the home itself
            foreach (var b in plan.Near(sl.Centre, radius)) if ((Geo.Centroid(b.Ring) - sl.Centre).Len < radius || b == home) sl.Around.Add(b);
            sl.Around.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            foreach (var l in plan.World.Lots) if ((Geo.Centroid(l.Ring) - sl.Centre).Len < radius) sl.Lots.Add(l);
            foreach (var tr in plan.World.Trees) if ((tr.At - sl.Centre).Len < radius) sl.Trees.Add(tr);
            // the home leads its row: neighbours on its own side of the street follow
            sl.Fronting.Add(home); double way = V2.Dot(hc - on, dir.Perp);
            foreach (var b in sl.Around)
                if (b != home && V2.Dot(Geo.Centroid(b.Ring) - on, dir.Perp) * way > 0)
                    foreach (var e in plan.Site(b).Edges)
                        if (e.Kind == EdgeKind.Front && e.Street == st && Math.Abs(V2.Dot(V2.Lerp(e.A, e.B, 0.5) - on, dir)) < 24) { sl.Fronting.Add(b); break; }

            // the yard: open ground behind the home, or beside it where the back is built up
            double ys = double.NegativeInfinity; sl.HomeYard = hc - front.Out * 8;
            foreach (var e in site.Edges)
            {
                if (e.Kind == EdgeKind.Party || e.Length < 2 || V2.Dot(e.Out, front.Out) > 0.5) continue;
                var p = V2.Lerp(e.A, e.B, 0.5); double run = 0;
                while (run < 12) { var q = p + e.Out * (run + 1); bool hit = false; foreach (var b in sl.Around) if (Geo.Inside(b.Ring, q)) { hit = true; break; } if (hit) break; run += 1; }
                double v = run - 3 * V2.Dot(e.Out, front.Out) + Math.Min(e.Length, 10) * 0.2; if (run >= 2 && v > ys + 1e-9) { ys = v; sl.HomeYard = p + e.Out * (run / 2); }
            }
            return sl;
        }
    }
}
