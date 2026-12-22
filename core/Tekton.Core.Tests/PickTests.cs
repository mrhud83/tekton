using System.Collections.Generic;
using Tekton;
using Xunit;

namespace Tekton.Tests
{
    public class PickTests
    {
        [Fact]
        public void Old_Town_gives_a_street_with_at_least_two_fronting_houses()
        {
            var s = Fix.OldTownSlice; var plan = Fix.OldTownPlan;
            Assert.NotNull(s);
            Assert.True(s.Street.Kind == "road" || s.Street.Kind == "main");
            Assert.Equal(36, s.S1 - s.S0, 6);
            Assert.True(s.S0 >= 0 && s.S1 <= Geo.Length(s.Street.Line));
            Assert.True(s.Fronting.Count >= 2, "fronting " + s.Fronting.Count);
            foreach (var b in s.Fronting)
            {
                Assert.Contains(b, s.Around);
                Assert.Contains(plan.Site(b).Edges, e => e.Kind == EdgeKind.Front && e.Street == s.Street);
            }
            int houses = s.Fronting.FindAll(b => b.Role == "house").Count;
            Assert.True(houses >= 2, "fronting houses " + houses);
        }

        [Fact]
        public void The_slice_holds_every_footprint_in_range_in_id_order()
        {
            var s = Fix.OldTownSlice; int n = 0;
            foreach (var b in Fix.OldTown.Buildings) if ((Geo.Centroid(b.Ring) - s.Centre).Len < s.Radius) { n++; Assert.Contains(b, s.Around); }
            Assert.Equal(n, s.Around.Count);
            for (int i = 1; i < s.Around.Count; i++) Assert.True(string.CompareOrdinal(s.Around[i - 1].Id, s.Around[i].Id) < 0);
        }

        [Fact]
        public void No_buildings_is_a_clear_failure()
        {
            Assert.Null(Slice.Pick(new Plan(Fix.Flat())));
            var w = Fix.Flat(); w.Streets.Add(Fix.St("lane", 0));
            Assert.Null(Slice.Pick(new Plan(w)));
        }

        [Fact]
        public void Buildings_with_no_street_is_a_clear_failure()
        {
            var w = Fix.Terrace(4); w.Streets.Clear();
            Assert.Null(Slice.Pick(new Plan(w)));
        }

        [Fact]
        public void An_unknown_street_id_is_a_clear_failure()
        {
            Assert.Null(Slice.Pick(Fix.OldTownPlan, streetId: "no-such-street"));
        }

        [Fact]
        public void A_terrace_on_a_lane_is_picked()
        {
            var w = Fix.Terrace(5); var s = Slice.Pick(new Plan(w));
            Assert.NotNull(s);
            Assert.Equal("lane", s.Street.Id);
            Assert.True(s.Fronting.Count >= 2);
            Assert.Equal(5, s.Around.Count);
        }

        [Fact]
        public void A_street_too_short_for_the_stretch_is_not_picked()
        {
            var w = Fix.Terrace(5); w.Streets.Clear();
            w.Streets.Add(new Street { Id = "stub", Kind = "road", Width = 6, Line = new List<V2> { new V2(-15, 0), new V2(15, 0) } });
            Assert.Null(Slice.Pick(new Plan(w)));
        }

        [Fact]
        public void Trails_aisles_and_drives_are_never_the_slice_street()
        {
            foreach (var (kind, tag) in new[] { ("trail", (string)null), ("road", "aisle"), ("road", "drive") })
            {
                var w = Fix.Terrace(5); w.Streets[0].Kind = kind; w.Streets[0].Tag = tag;
                Assert.Null(Slice.Pick(new Plan(w)));
            }
        }
    }
}
