using System;
using System.Collections.Generic;
using Tekton;
using Tekton.Probe;
using Xunit;

namespace Tekton.Tests
{
    /// Map truth: a building for every footprint, none anywhere else, each inside its own outline.
    public class MapTruthTests
    {
        // A wall may stand out from the footprint by its rubble footing (up to 0.12 m) and the lumps
        // of the displacement field (0.035 m); eaves, door steps and a timber gallery reach further.
        public const double WallAllowance = 0.35, PartsAllowance = 2.3;

        static List<BuildingReport> reports;
        static List<BuildingReport> Reports()
        {
            if (reports != null) return reports;
            var l = new List<BuildingReport>();
            foreach (var b in Fix.OldTownSlice.Around) l.Add(Checks.Building(Fix.OldTownPlan, b, 1));
            return reports = l;
        }

        [Fact]
        public void Every_footprint_in_the_slice_gets_a_building()
        {
            Assert.Equal(Fix.OldTownSlice.Around.Count, Fix.OldTownSeed1.Houses);
            foreach (var r in Reports())
            {
                Assert.True(r.Error == null, $"{r.Id}: {r.Error}");
                Assert.True(r.Triangles > 100, $"{r.Id} ({r.Area:0} m2) got {r.Triangles} triangles");
                Assert.InRange(r.Floors, 1, 2);
            }
        }

        [Fact]
        public void Walls_and_roofs_stay_on_the_footprint()
        {
            foreach (var r in Reports())
                Assert.True(r.WallOut <= WallAllowance, $"{r.Id} {r.Role} {r.Area:0} m2: a wall or roof vertex is {r.WallOut:0.00} m outside the footprint");
        }

        [Fact]
        public void Eaves_steps_and_galleries_stay_within_their_allowance()
        {
            foreach (var r in Reports())
                Assert.True(r.AllOut <= PartsAllowance, $"{r.Id} {r.Role}: a part is {r.AllOut:0.00} m outside the footprint");
        }

        [Fact]
        public void Each_roof_covers_its_footprint_once()
        {
            // the batter pulls the roof edge in by 2.5 cm per metre of height, so cover is a little under 1
            foreach (var r in Reports())
                Assert.True(r.RoofCover > 0.75 && r.RoofCover < 1.03, $"{r.Id} {r.Area:0} m2: roof covers {r.RoofCover * 100:0}% of the footprint");
        }

        [Fact]
        public void No_wall_stands_where_the_map_has_no_building()
        {
            int n = Checks.Strays(Fix.OldTownSeed1.Mesh, Fix.OldTownPlan, 0.6, out var at);
            Assert.True(n == 0, $"{n} wall or roof vertices beside no footprint, the first at ({at.X:0.0}, {at.Z:0.0})");
        }

        [Fact]
        public void An_empty_plot_stays_empty()
        {
            // three houses and a gap where a fourth would stand
            var w = Fix.Terrace(5); w.Buildings.RemoveAt(2);
            var plan = new Plan(w); var s = Slice.Pick(plan, streetId: "lane");
            if (s == null) { s = new Slice { Street = w.Streets[0], S0 = 282, S1 = 318, Centre = new V2(0, 0), Dir = new V2(1, 0), Radius = 70 }; s.Around.AddRange(w.Buildings); }
            var town = Town.BuildSlice(plan, s, 1);
            Assert.Equal(4, town.Houses);
            var gap = Fix.Rect(-3 + 0.7, 4 + 0.7, 6 - 1.4, 9 - 1.4);
            foreach (var mat in new[] { Mat.Wall, Mat.Roof, Mat.Timber, Mat.Door })
                if (town.Mesh.Parts.TryGetValue(mat, out var p)) foreach (var v in p.P) Assert.False(Geo.Inside(gap, new V2(v.X, v.Z)), $"{mat} at ({v.X:0.0}, {v.Z:0.0}) on the empty plot");
        }

        [Fact]
        public void The_slice_mesh_is_sound()
        {
            var ms = Checks.Mesh(Fix.OldTownSeed1.Mesh);
            Assert.Equal(0, ms.NaN); Assert.Equal(0, ms.BadIndex);
            Assert.True(ms.Triangles > 10000);
            foreach (var kv in Fix.OldTownSeed1.Mesh.Parts)
            {
                var p = kv.Value;
                Assert.Equal(p.P.Count, p.N.Count); Assert.Equal(p.P.Count, p.UV.Count); Assert.Equal(p.P.Count, p.W.Count);
                Assert.Equal(0, p.Tri.Count % 3);
                foreach (var wgt in p.W) { Assert.False(double.IsNaN(wgt.X + wgt.Y + wgt.Z)); }
            }
        }

        [Fact]
        public void House_walls_face_outwards()
        {
            foreach (var r in Reports()) Assert.True(r.Mesh.FlippedBy.TryGetValue(Mat.Wall, out var n) ? n == 0 : true, $"{r.Id}: {r.Mesh.Flipped} wall triangles wound against their normals");
        }

        [Fact]
        public void Doors_open_onto_their_street()
        {
            var plan = Fix.OldTownPlan; int doors = 0;
            foreach (var b in Fix.OldTownSlice.Fronting)
            {
                var res = House.Build(new MeshBuilder(), plan, plan.Site(b), 1);
                Assert.True(res.Doors.Count >= 1, b.Id + " fronts the street but has no door");
                foreach (var d in res.Doors)
                {
                    doors++;
                    var at = new V2(d.at.X, d.at.Z); var o = new V2(d.outward.X, d.outward.Z);
                    Assert.True(Checks.Outside(b.Ring, at) < 0.05, "door off the wall");
                    Assert.False(Geo.Inside(b.Ring, at + o * 0.3), "door faces into the house");
                }
            }
            Assert.True(doors >= 2);
        }
    }
}
