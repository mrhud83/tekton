using System;
using System.Collections.Generic;
using Tekton;
using Tekton.Probe;
using Xunit;

namespace Tekton.Tests
{
    /// Faults found by the survey of other places, in files this work does not own. Each test states
    /// the wanted behaviour. B1, B2, B4 and B5 are fixed and guarded here; a test is skipped only while its
    /// fault is still open: remove the Skip to check a fix.
    /// docs/REPRODUCIBILITY.md has the detail under the same numbers.
    public class KnownBugs
    {
        const string B1 = "B1 House.Split/ClipBand: a concave footprint gets walls and roof across its notch",
            B2 = "B2 House.Build: floor at the highest corner leaves doors metres above the lane on a slope",
            B2b = "B2b House.Massing: Floor0 = max(front, hi - 0.9) lifts the door off the lane where the ground rises more than about 1.6 m under one volume",
            B2c = "B2c Civic: the floor is level with the highest ground under the footprint, so the gate hangs above the lane on a slope",
            B3 = "B3 Landscape.Build: every 'land' triangle is wound facing down",
            B4 = "B4 Landscape: the citadel can land on the mapped square when the slice is near the map's edge",
            B5 = "B5 Slice.Pick: a street of detached houses is never picked";

        [Fact]
        public void A_U_shaped_house_keeps_its_court_open()
        {
            // two long arms and a short base: the bands House cuts across the long axis each hold both arms
            var ring = new List<V2> { new V2(0, 0), new V2(16, 0), new V2(16, 30), new V2(11, 30), new V2(11, 6), new V2(5, 6), new V2(5, 30), new V2(0, 30) };
            var w = Fix.Flat(Fix.B("u", ring)); w.Streets.Add(Fix.St("lane", -8));
            var r = Checks.Building(new Plan(w), w.Buildings[0], 1);
            Assert.True(r.WallOut <= MapTruthTests.WallAllowance, $"wall {r.WallOut:0.00} m outside the footprint");
            Assert.InRange(r.RoofCover, 0.75, 1.03);
        }

        [Fact]
        public void On_a_slope_a_door_is_within_a_step_of_the_lane()
        {
            var w = Fix.Terrace(3); w.Height = CivicTests.Slope(0.15, north: true);   // the lane runs along the hill, the houses stand above it
            var plan = new Plan(w);
            foreach (var b in w.Buildings) { var r = Checks.Building(plan, b, 1); Assert.True(r.DoorDrop <= 0.9, $"{b.Id}: door sill {r.DoorDrop:0.0} m above the lane"); }
        }

        [Fact(Skip = B2b)]
        public void On_a_steep_hillside_a_house_door_is_still_within_a_step_of_the_lane()
        {
            // three houses 9 m deep on a 40% hillside, the lane along its foot (Positano bwtq3kx, Alfama bok8ust)
            var w = Fix.Terrace(3); w.Height = CivicTests.Slope(0.40, north: true); var plan = new Plan(w);
            foreach (var b in w.Buildings) { var r = Checks.Building(plan, b, 1); Assert.True(r.DoorDrop <= 0.9, $"{b.Id}: door sill {r.DoorDrop:0.0} m above the lane"); }
        }

        [Fact(Skip = B2c)]
        public void On_a_slope_a_large_building_has_its_gate_within_a_step_of_the_lane()
        {
            // a 26 x 20 m block above a lane, the ground rising 20% behind it (Siena bd0quog, Alfama bja9qlb)
            var w = Fix.Flat(Fix.B("block", Fix.Rect(-13, 4, 26, 20))); w.Streets.Add(Fix.St("lane", 0)); w.Height = CivicTests.Slope(0.20, north: true);
            var plan = new Plan(w); var cv = Civic.Make(new MeshBuilder(), plan, plan.Site(w.Buildings[0]), 1); Assert.NotNull(cv);
            foreach (var d in cv.Doors) { double up = d.at.Y - w.Height.At(new V2(d.at.X + d.outward.X, d.at.Z + d.outward.Z)); Assert.True(up <= 0.9, $"gate {up:0.0} m above the lane"); }
        }

        [Fact(Skip = B3)]
        public void The_land_beyond_the_map_faces_up()
        {
            var p = Fix.OldTownSeed1.Mesh.Parts["land"]; int down = 0;
            for (int t = 0; t + 2 < p.Tri.Count; t += 3) if (V3.Cross(p.P[p.Tri[t + 1]] - p.P[p.Tri[t]], p.P[p.Tri[t + 2]] - p.P[p.Tri[t]]).Y < 0) down++;
            Assert.Equal(0, down);
        }

        [Fact]
        public void The_citadel_never_stands_on_mapped_ground()
        {
            // a slice 50 m from the west edge of the map on a lane heading east: 650-800 m ahead is still the map
            var w = Fix.Terrace(5); foreach (var b in w.Buildings) for (int i = 0; i < b.Ring.Count; i++) b.Ring[i] = b.Ring[i] + new V2(-350, 0);
            w.Streets[0] = new Street { Id = "lane", Kind = "road", Width = 6, Line = new List<V2> { new V2(-400, 0), new V2(300, 0) } };
            var plan = new Plan(w); var s = Slice.Pick(plan);
            foreach (ulong seed in new ulong[] { 1, 2, 3, 4, 5, 6, 7, 8 })
                foreach (var side in new[] { 1.0, -1.0 })
                {
                    var c = new Landscape(plan, s, seed, 70, side).CitadelAt;
                    Assert.False(Math.Abs(c.X) < w.Half + 60 && Math.Abs(c.Y) < w.Half + 60, $"seed {seed}: citadel at {c} on the mapped square");
                }
        }

        [Fact]
        public void A_street_of_detached_houses_is_picked()
        {
            Assert.NotNull(Slice.Pick(new Plan(Fix.Terrace(6, gap: 3))));
        }
    }
}
