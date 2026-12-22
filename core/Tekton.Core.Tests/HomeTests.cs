using System;
using System.Collections.Generic;
using Tekton;
using Xunit;

namespace Tekton.Tests
{
    /// The slice round a player's own home, and the views of it.
    public class HomeTests
    {
        /// Detached houses either side of a wide road, set back behind lawns; the origin is inside one of them.
        static World Suburb()
        {
            var w = Fix.Flat();
            for (int i = -3; i <= 3; i++) { w.Buildings.Add(Fix.B("n" + (i + 3), Fix.Rect(i * 19 - 6, -4, 12, 9))); w.Buildings.Add(Fix.B("s" + (i + 3), Fix.Rect(i * 19 - 5, -44, 11, 9))); }
            w.Streets.Add(Fix.St("road", -20, 9)); w.Trees.Add(new Tree { Id = "t0", At = new V2(4, -9), Size = 6, Kind = 1 }); w.Trees.Add(new Tree { Id = "t1", At = new V2(-7, 11), Size = 5, Kind = 1 });
            return w;
        }

        [Fact]
        public void The_home_is_the_building_at_the_origin()
        {
            var plan = new Plan(Suburb()); var s = Slicer.Home(plan, 1);
            Assert.Equal("n3", s.HomeId); Assert.Equal("road", s.Street.Id); Assert.Equal("n3", s.Fronting[0].Id);
            Assert.Contains(s.Around, b => b.Id == s.HomeId); Assert.True(s.HomeOut.Y < -0.99, "the front faces the road");
            Assert.True(s.HomeYard.Y > 5, "the yard is behind"); Assert.True((s.Centre - new V2(0, 0)).Len < 25);
            Assert.True(s.S1 > s.S0); Assert.Equal(Slicer.Home(plan, 7).HomeId, s.HomeId);
        }

        [Fact]
        public void The_nearest_house_within_40_m_is_the_home_where_the_origin_is_on_open_ground()
        {
            var w = Fix.Flat(Fix.B("shed", Fix.Rect(3, 3, 3, 3)), Fix.B("house", Fix.Rect(20, 0, 10, 8)), Fix.B("hall", Fix.Rect(-40, 5, 30, 30))); w.Streets.Add(Fix.St("lane", -8));
            Assert.Equal("house", Slicer.Home(new Plan(w), 1).HomeId);
            var far = Fix.Flat(Fix.B("house", Fix.Rect(60, 0, 10, 8))); far.Streets.Add(Fix.St("lane", -8));
            Assert.Null(Slicer.Home(new Plan(far), 1)); Assert.Null(Slicer.Home(new Plan(Fix.Flat()), 1));
        }

        [Fact]
        public void A_home_far_from_its_street_or_with_no_yard_still_has_a_slice()
        {
            var back = Fix.Flat(Fix.B("h", Fix.Rect(-5, -4, 10, 8))); back.Streets.Add(Fix.St("lane", -90));
            var s = Slicer.Home(new Plan(back), 1); Assert.Equal("h", s.HomeId); Assert.Contains(s.Around, b => b.Id == "h");
            var none = Fix.Flat(Fix.B("h", Fix.Rect(-5, -4, 10, 8))); Assert.Null(Slicer.Home(new Plan(none), 1));
        }

        public static IEnumerable<object[]> Places()
        {
            yield return new object[] { "suburb" }; yield return new object[] { "terrace" }; yield return new object[] { "old town" };
        }

        [Theory, MemberData(nameof(Places))]
        public void Every_home_view_stands_on_free_ground_and_sees_the_home(string place)
        {
            World w; if (place == "suburb") w = Suburb(); else if (place == "old town") w = Fix.OldTown;
            else { w = Fix.Terrace(5); foreach (var b in w.Buildings) for (int i = 0; i < b.Ring.Count; i++) b.Ring[i] = b.Ring[i] + new V2(0, -6); w.Streets[0] = Fix.St("lane", -6); }
            var plan = place == "old town" ? Fix.OldTownPlan : new Plan(w); var s = Slicer.Home(plan, 1); Assert.NotNull(s);
            var town = Town.BuildSlice(plan, s, 1); int usual = town.Cameras.Count; Views.Home(town, plan, s); Views.Clear(town, s);
            Assert.Contains(town.Doors, d => d.id == s.HomeId);
            foreach (var n in new[] { "home", "door", "out", "yard", "above", "turn0", "turn1", "turn2", "turn3", "turn4" }) Assert.Single(town.Cameras, c => c.Name == n);
            Assert.Equal(usual + 10, town.Cameras.Count);
            foreach (var c in town.Cameras)
            {
                var p = new V2(c.At.X, c.At.Z); if (c.At.Y - town.Ground(p) > 3) continue;
                double room = Views.Room(town, s, p); Assert.True(room >= (c.Name == "out" ? 0.25 : 0.35), $"{place}: {c.Name} has {room:0.00} m of room");
            }
            Camera Cam(string n) => town.Cameras.Find(c => c.Name == n);
            var h = Cam("home"); double dist = (new V2(h.At.X, h.At.Z) - s.HomeFront).Len; Assert.InRange(dist, place == "suburb" ? 12 : 4, 18);
            Assert.True(V2.Dot((new V2(h.At.X, h.At.Z) - s.HomeFront).Norm, s.HomeOut) > 0.1, "the home view stands before the front");
            Assert.InRange((Cam("door").At - Cam("door").Look).Len, 1.8, 4.8);
            Assert.InRange(Cam("above").At.Y - town.Ground(s.HomeFront), 40, 50);
        }

        [Fact]
        public void No_listed_tree_stands_before_the_home_or_down_the_way_out()
        {
            var plan = Fix.OldTownPlan; var s = Slicer.Home(plan, 1); TownResult town;
            Town.ListTrees = true; try { town = Town.BuildSlice(plan, s, 1); } finally { Town.ListTrees = false; }
            Views.Home(town, plan, s); Views.Clear(town, s); Views.Trees(town, s);
            var h = town.Cameras.Find(c => c.Name == "home"); var o = town.Cameras.Find(c => c.Name == "out"); V2 P(V3 v) => new V2(v.X, v.Z); Assert.NotEmpty(town.Trees);
            foreach (var t in town.Trees)
            {
                Assert.True(Geo.SegDist(P(t.At), P(h.At), s.HomeFront, out _) > 1.2, "a tree stands before the home"); Assert.True((P(t.At) - P(o.At)).Len > 3, "a tree crowds the doorstep");
            }
        }
    }
}
