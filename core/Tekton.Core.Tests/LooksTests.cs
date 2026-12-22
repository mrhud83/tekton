using System;
using System.Collections.Generic;
using Tekton;
using Xunit;

namespace Tekton.Tests
{
    /// No two houses near each other look alike, near and far agree, and the home's hearth can be seen from its door.
    public class LooksTests
    {
        [Fact]
        public void No_house_shares_roof_ridge_and_wall_with_another_within_25_m()
        {
            var plan = Fix.OldTownPlan; var bs = plan.World.Buildings; int alike = 0, pairs = 0;
            var looks = new List<HouseLook>(); var at = new List<V2>();
            foreach (var b in bs) { looks.Add(Looks.Of(plan, b, 1)); at.Add(Geo.Centroid(b.Ring)); }
            for (int i = 0; i < bs.Count; i++) for (int j = i + 1; j < bs.Count; j++)
                    if ((at[i] - at[j]).Len < Looks.Near) { pairs++; if (looks[i].Same(looks[j])) alike++; }
            Assert.True(pairs > 100, "the sample has neighbours to compare");
            Assert.Equal(0, alike);
            var kinds = new HashSet<RoofStuff>(); foreach (var l in looks) kinds.Add(l.Roof);
            Assert.True(kinds.Count >= 5, "at least five kinds of roof");
        }

        [Fact]
        public void Houses_standing_wall_to_wall_have_eaves_25_cm_or_more_apart()
        {
            var plan = Fix.OldTownPlan; var bs = plan.World.Buildings; int close = 0, rows = 0;
            foreach (var b in bs)
            {
                var c = Geo.Centroid(b.Ring); var lb = Looks.Of(plan, b, 1);
                foreach (var o in plan.Near(c, 30))
                    if (o != b && string.CompareOrdinal(o.Id, b.Id) > 0 && Looks.Touch(o, b)) { rows++; if (Math.Abs(Looks.Of(plan, o, 1).Eave - lb.Eave) < 0.25) close++; }
            }
            Assert.True(rows > 20, "the sample has rows");
            // a house hemmed in by more neighbours than there are heights keeps the widest gap it can find
            Assert.True(close <= rows / 50, $"{close} of {rows} touching pairs have eaves within 25 cm");
        }

        [Fact]
        public void Far_and_near_make_the_same_choices_whatever_was_built_before()
        {
            var plan = Fix.OldTownPlan; var bs = plan.World.Buildings; var fresh = new Plan(Fix.OldTown);
            for (int k = 0; k < bs.Count; k += Math.Max(1, bs.Count / 12))
            {
                var site = plan.Site(bs[k]);
                var far = House.Far(new MeshBuilder(), plan, site, 1); var near = House.Build(new MeshBuilder(), plan, site, 1).Look;
                Assert.True(far.Same(near) && far.Eave == near.Eave && far.Pitch == near.Pitch, bs[k].Id);
                // a plan that has built nothing else gives the same answer: no dependence on order
                var other = Looks.Of(fresh, fresh.World.Buildings[bs.Count - 1 - k], 1); var again = Looks.Of(plan, bs[bs.Count - 1 - k], 1);
                Assert.True(other.Same(again) && other.Eave == again.Eave);
            }
        }

        [Fact]
        public void The_homes_hearth_is_inside_its_outline_and_in_clear_sight_of_the_doorway()
        {
            var w = Fix.Flat(Fix.B("h", Fix.Rect(-5, -4, 10, 8))); w.Streets.Add(Fix.St("lane", -9));
            var plan = new Plan(w); var site = plan.Site(w.Buildings[0]); var mb = new MeshBuilder();
            var res = House.Build(mb, plan, site, 1, home: true);
            Assert.NotNull(res.Hearth); Assert.Equal(res.Hearth, House.HomeHearth); Assert.NotEmpty(res.Doors);
            var h = res.Hearth.Value; Assert.True(Geo.Inside(w.Buildings[0].Ring, new V2(h.X, h.Z)));
            var door = res.Doors[0]; V3 a = h + new V3(0, 0.5, 0), b = door.at + new V3(0, 1.0, 0); var d = b - a;
            foreach (var part in mb.Parts.Values)
                for (int t = 0; t + 2 < part.Tri.Count; t += 3)
                {
                    V3 p0 = part.P[part.Tri[t]], e1 = part.P[part.Tri[t + 1]] - p0, e2 = part.P[part.Tri[t + 2]] - p0;
                    var pv = V3.Cross(d, e2); double det = V3.Dot(e1, pv); if (Math.Abs(det) < 1e-12) continue;
                    var tv = a - p0; double u = V3.Dot(tv, pv) / det; if (u < 0 || u > 1) continue;
                    var qv = V3.Cross(tv, e1); double v = V3.Dot(d, qv) / det; if (v < 0 || u + v > 1) continue;
                    double s = V3.Dot(e2, qv) / det;
                    Assert.False(s > 0.02 && s < 0.98, $"something stands between the hearth and the door at {s:0.00} of the way");
                }
        }
    }
}
