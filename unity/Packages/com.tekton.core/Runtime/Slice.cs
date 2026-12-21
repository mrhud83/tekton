// Picks a stretch of real street for the hero slice: 30-40 m of a lane or road with at least two
// adjoining houses fronting it and open ground (a lot, a lawn or a gap) nearby. Deterministic: the
// same world always gives the same slice. Nothing is placed relative to a camera.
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

        public static Slice Pick(Plan plan, double length = 36, double radius = 70, string streetId = null)
        {
            Slice best = null;
            foreach (var st in plan.World.Streets)
            {
                if (streetId != null && st.Id != streetId) continue;
                if (st.Kind != "road" && st.Kind != "main") continue;
                if (st.Tag != null && (st.Tag.StartsWith("aisle") || st.Tag.StartsWith("drive"))) continue;
                var L = Geo.Length(st.Line);
                if (L < length + 8) continue;
                for (double s0 = 4; s0 + length <= L - 4; s0 += 4)
                {
                    var c = Geo.At(st.Line, s0 + length / 2, out var dir);
                    var cand = Evaluate(plan, st, s0, s0 + length, c, dir);
                    if (cand != null && (best == null || cand.Score > best.Score + 1e-9)) best = cand;
                }
            }
            if (best == null) return null;
            foreach (var b in plan.Near(best.Centre, radius)) if ((Geo.Centroid(b.Ring) - best.Centre).Len < radius) best.Around.Add(b);
            best.Around.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            foreach (var l in plan.World.Lots) if ((Geo.Centroid(l.Ring) - best.Centre).Len < radius) best.Lots.Add(l);
            foreach (var t in plan.World.Trees) if ((t.At - best.Centre).Len < radius) best.Trees.Add(t);
            best.Radius = radius;
            return best;
        }

        static Slice Evaluate(Plan plan, Street st, double s0, double s1, V2 c, V2 dir)
        {
            var fronting = new List<Building>();
            foreach (var b in plan.Near(c, 40))
            {
                var site = plan.Site(b);
                foreach (var e in site.Edges)
                {
                    if (e.Kind != EdgeKind.Front || e.Street != st) continue;
                    var m = V2.Lerp(e.A, e.B, 0.5);
                    var along = V2.Dot(m - c, dir);
                    if (Math.Abs(along) <= (s1 - s0) / 2 && e.Length > 3) { fronting.Add(b); break; }
                }
            }
            // adjoining: two fronting houses that share a party wall
            int adjoining = 0;
            for (int i = 0; i < fronting.Count; i++)
                foreach (var e in plan.Site(fronting[i]).Edges)
                {
                    if (e.Kind != EdgeKind.Party) continue;
                    var m = V2.Lerp(e.A, e.B, 0.5); bool found = false;
                    for (int j = 0; j < fronting.Count && !found; j++)
                        if (j != i) { var r = fronting[j].Ring; for (int q = 0; q < r.Count && !found; q++) if (Geo.SegDist(m, r[q], r[(q + 1) % r.Count], out _) < 0.6) found = true; }
                    if (found) { adjoining++; break; }
                }
            if (adjoining < 2) return null;
            int houses = 0; foreach (var b in fronting) if (b.Role == "house" && !b.Small) houses++;
            // open ground near: a lot within 45 m, or a gap in the frontage
            double open = 0;
            foreach (var l in plan.World.Lots) { var d = (Geo.Centroid(l.Ring) - c).Len; if (d < 45) open = Math.Max(open, 1 - d / 45); }
            int trees = 0; foreach (var t in plan.World.Trees) if ((t.At - c).Len < 30) trees++;
            // a lane, not an arterial road, and not too long a straight that reads as a highway
            // rear alleys face the backs of houses: Market is a lane of fronts
            double lane = st.Kind != "road" ? 0 : st.Tag != null && st.Tag.StartsWith("alley") ? -2 : 1.5;
            double score = Math.Min(adjoining, 5) * 1.2 + Math.Min(houses, 6) * 0.4 + open * 3 + Math.Min(trees, 4) * 0.3 + lane;
            return new Slice { Street = st, S0 = s0, S1 = s1, Centre = c, Dir = dir, Fronting = fronting, Score = score };
        }
    }
}
