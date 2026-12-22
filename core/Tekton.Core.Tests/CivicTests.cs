using System;
using System.Collections.Generic;
using Tekton;
using Tekton.Probe;
using Xunit;

namespace Tekton.Tests
{
    public class CivicTests
    {
        static (World w, Plan plan, Site site) One(string role, List<V2> ring, double h = 6)
        {
            var w = CivicDemo.WorldFor(role, ring, h, new V2(0, 0)); var plan = new Plan(w);
            return (w, plan, plan.Site(w.Buildings[0]));
        }
        static (MeshBuilder mb, CivicResult res, Site site) Make(string role, List<V2> ring, ulong seed = 1, double h = 6, bool far = false)
        {
            var (_, plan, site) = One(role, ring, h); var mb = new MeshBuilder();
            return (mb, Civic.Make(mb, plan, site, seed, far), site);
        }

        public static IEnumerable<object[]> Cases() { foreach (var c in CivicDemo.Cases()) yield return new object[] { c.name }; }
        static (string name, string role, List<V2> ring, double h) Case(string name) => CivicDemo.Cases().Find(c => c.name == name);

        [Theory, MemberData(nameof(Cases))]
        public void Each_type_builds_inside_its_footprint(string name)
        {
            var c = Case(name); var (mb, res, site) = Make(c.role, c.ring, 1, c.h);
            Assert.NotNull(res);
            Assert.Equal(name.Split('-')[0], res.Kind);
            Assert.True(mb.Triangles > 200, "only " + mb.Triangles + " triangles");
            var ms = Checks.Mesh(mb);
            string by = ""; foreach (var kv in ms.ZeroBy) by += $" zero {kv.Key} {kv.Value}"; foreach (var kv in ms.FlippedBy) by += $" flipped {kv.Key} {kv.Value}";
            Assert.True(ms.NaN == 0 && ms.BadIndex == 0 && ms.Flipped == 0 && ms.ZeroArea == 0, $"nan {ms.NaN}, bad index {ms.BadIndex},{by}");
            string outBy = ""; foreach (var k in mb.Parts.Keys) if (Checks.MaxOutside(mb, site.B.Ring, k) > 0.01) outBy += $" {k} {Checks.MaxOutside(mb, site.B.Ring, k):0.00}";
            Assert.True(Checks.MaxOutside(mb, site.B.Ring) <= 0.01, $"{Checks.MaxOutside(mb, site.B.Ring):0.000} m outside the footprint:{outBy}");
            Assert.True(res.Doors.Count >= 1, "no entrance recorded");
            foreach (var d in res.Doors) Assert.True(Checks.Outside(site.B.Ring, new V2(d.at.X, d.at.Z)) <= 0.01);
        }

        [Theory, MemberData(nameof(Cases))]
        public void Each_type_repeats_exactly_and_varies_with_the_seed(string name)
        {
            var c = Case(name);
            byte[] a = Fix.Obj(Make(c.role, c.ring, 1, c.h).mb), b = Fix.Obj(Make(c.role, c.ring, 1, c.h).mb), other = Fix.Obj(Make(c.role, c.ring, 2, c.h).mb);
            Assert.True(MemoryExtensions.SequenceEqual<byte>(a, b), "the same seed gave a different mesh");
            Assert.False(a.Length == other.Length && MemoryExtensions.SequenceEqual<byte>(a, other), "another seed gave the same mesh");
        }

        [Theory, MemberData(nameof(Cases))]
        public void The_far_version_is_the_same_building_with_fewer_triangles(string name)
        {
            var c = Case(name); var near = Make(c.role, c.ring, 1, c.h); var far = Make(c.role, c.ring, 1, c.h, far: true);
            Assert.Equal(near.res.Kind, far.res.Kind);
            Assert.True(far.mb.Triangles <= near.mb.Triangles);
            if (near.mb.Parts.ContainsKey(Mat.Wall)) Assert.True(far.mb.Triangles < near.mb.Triangles * 0.8, "the far version is hardly lighter");
            double Top(MeshBuilder m) { double t = -1e9; foreach (var kv in m.Parts) foreach (var v in kv.Value.P) t = Math.Max(t, v.Y); return t; }
            // grand buildings settle through one smooth field, so a wall head's highest point can fall between the far version's corners
            // a pitched roof is the same roof near and far (Thatching.cs), but the near one carries its ridge dressing
            // (spars, loose straw, grass) and a finer surface
            bool pitched = false; foreach (var m in House.RoofMats) if (m != Mat.Roof && near.mb.Parts.ContainsKey(m)) pitched = true;
            Assert.True(Math.Abs(Top(near.mb) - Top(far.mb)) <= (pitched ? 0.45 : near.res.Variant == null ? 1e-6 : 0.03), $"tops differ: {Top(near.mb):0.000} and {Top(far.mb):0.000}");
            Assert.True(Checks.MaxOutside(far.mb, far.site.B.Ring) <= 0.01);
        }

        [Fact]
        public void A_plain_house_is_left_to_House()
        {
            foreach (var ring in new[] { Fix.Rect(0, 0, 7, 9), Fix.Rect(0, 0, 19, 20) })    // 63 and 380 m2
            {
                var (mb, res, site) = Make("house", ring);
                Assert.Null(res); Assert.Equal(0, mb.Triangles); Assert.Null(Civic.KindOf(site));
            }
            // small sanctuaries, markets and schools are houses too
            Assert.Null(Make("sanctuary", Fix.Rect(0, 0, 6, 8)).res);
            Assert.Null(Make("agora", Fix.Rect(0, 0, 6, 8)).res);
            Assert.Null(Make("stoa", Fix.Rect(0, 0, 9, 9)).res);
        }

        [Fact]
        public void No_footprint_over_400_m2_is_one_box()
        {
            foreach (var role in new[] { "house", "stoa", "asclepeion" })
                foreach (var ring in new[] { Fix.Rect(0, 0, 21, 20), Fix.Rect(0, 0, 70, 6.5), Fix.Rect(0, 0, 40, 40), Fix.Rect(0, 0, 100, 80) })
                {
                    var (mb, res, _) = Make(role, ring);
                    Assert.True(res != null, $"{role} {Math.Abs(Geo.Area(ring)):0} m2 was left to House");
                    Assert.Contains(res.Kind, new[] { "compound", "row", "stoa", "asclepeion" });
                }
        }

        [Fact]
        public void An_agora_stays_open()
        {
            var c = Case("agora"); var (mb, res, site) = Make(c.role, c.ring);
            Assert.False(mb.Parts.ContainsKey(Mat.Wall), "an agora has walls");
            Assert.False(mb.Parts.ContainsKey(Mat.Roof), "an agora has a roof");
            // nothing but stalls stands above bench height, and they are light: posts, an awning, a table
            foreach (var kv in mb.Parts) foreach (var v in kv.Value.P) Assert.True(v.Y <= res.Floor + 2.4, $"{kv.Key} at {v.Y - res.Floor:0.0} m above the paving");
            foreach (var v in mb.Parts[Mat.Stone].P) Assert.True(v.Y <= res.Floor + 0.46);
            Assert.True(Checks.UpArea(mb, Mat.Stone) >= Math.Abs(Geo.Area(c.ring)) * 0.99, "the paving does not cover the footprint");
            Assert.True(mb.Parts.ContainsKey(Mat.Timber), "no stalls");
        }

        [Fact]
        public void A_stoa_is_open_to_the_street()
        {
            var c = Case("stoa"); var (mb, res, site) = Make(c.role, c.ring);
            // the street runs south of the footprint (y = -8): the south metre holds posts, no wall
            foreach (var v in mb.Parts[Mat.Wall].P) Assert.True(v.Z >= 0.85, $"wall at y = {v.Z:0.00} on the open side");
            Assert.True(mb.Parts.ContainsKey(Mat.Timber) || mb.Parts.ContainsKey(Mat.Stone));
            Assert.True(Checks.UpArea(mb, Mat.Roof) > 0.6 * 180, "the roof is missing");
            var d = res.Doors[0]; Assert.True(d.outward.Z < -0.9, "the open side does not face the street");
        }

        [Theory, InlineData("sanctuary"), InlineData("sanctuary-small"), InlineData("sanctuary-great")]
        public void A_shrine_is_a_small_old_thing_inside_a_low_precinct_wall(string name)
        {
            var c = Case(name); double area = Math.Abs(Geo.Area(c.ring)); bool whole = false, ruined = false;
            for (ulong seed = 1; seed <= 12; seed++)
            {
                var (mb, res, site) = Make(c.role, c.ring, seed, c.h);
                Assert.StartsWith("shrine-", res.Variant); Assert.InRange(res.Ruin, 0, 1);
                if (res.Variant == "shrine-turf") whole = true; else ruined = true;
                // small and low: nothing reaches 6 m, and what is roofed is a small part of the footprint
                foreach (var kv in mb.Parts) foreach (var v in kv.Value.P) Assert.True(v.Y <= res.Floor + 6, $"{kv.Key} at {v.Y - res.Floor:0.0} m");
                Assert.True(Checks.UpArea(mb, Mat.Grass) + Checks.UpArea(mb, Mat.Roof) < 0.3 * area, "the court is roofed over");
                Assert.True(mb.Parts.ContainsKey(Mat.Stone), "no threshold or ledge");
                // the precinct wall follows the real outline: wall near every corner, never tall
                foreach (var corner in site.B.Ring) Assert.Contains(mb.Parts[Mat.Wall].P, v => (new V2(v.X, v.Z) - corner).Len < 0.05 && v.Y > res.Floor + 0.15 && v.Y < res.Floor + 1.9);
                Assert.True(res.Doors[0].outward.Z < -0.9, "the gate does not face the street");
                // at most one quiet thing, inside the footprint, the same near and far
                int quiet = 0;
                foreach (var a in res.Anchors) { Assert.Contains(a.kind, new[] { "lamp", "stone" }); quiet++; Assert.True(Checks.Outside(site.B.Ring, new V2(a.at.X, a.at.Z)) <= 0.01); }
                Assert.True(quiet <= 1);
                var far = Make(c.role, c.ring, seed, c.h, far: true);
                Assert.Equal(res.Anchors, far.res.Anchors); Assert.False(far.mb.Parts.ContainsKey(Mat.Leaf), "leaves in the far version");
                int leaves = mb.Parts.TryGetValue(Mat.Leaf, out var lp) ? lp.Tri.Count / 3 : 0; Assert.True(leaves <= 60000);
            }
            Assert.True(whole && ruined, "the seed does not decide how far gone the shrine is");
        }

        [Theory, InlineData("compound"), InlineData("asclepeion"), InlineData("compound-vast"), InlineData("compound-deep"), InlineData("compound-narrow"), InlineData("compound-L")]
        public void A_big_footprint_is_low_barns_and_yards_never_one_tall_box(string name)
        {
            var c = Case(name);
            for (ulong seed = 1; seed <= 6; seed++)
            {
                var (mb, res, site) = Make(c.role, c.ring, seed, c.h);
                Assert.StartsWith("steading-", res.Variant);
                foreach (var kv in mb.Parts) foreach (var v in kv.Value.P) Assert.True(v.Y <= res.Floor + 8.5, $"{kv.Key} at {v.Y - res.Floor:0.0} m");
                Assert.True(mb.Parts.ContainsKey(Civic.Thatch) || mb.Parts.ContainsKey(Mat.Grass), "no thatch or turf");
                // several roofs at different heights: ridge heights spread by at least 0.3 m
                var tops = new SortedSet<double>();
                foreach (var m in new[] { Civic.Thatch, Mat.Grass }) if (mb.Parts.TryGetValue(m, out var p)) foreach (var v in p.P) if (v.Y > res.Floor + 3) tops.Add(Math.Round(v.Y, 1));
                Assert.True(tops.Count >= 3 && tops.Max - tops.Min > 0.3, "one roof line");
                foreach (var m in new[] { "marble", "band", "paintred", "paintblue", "paintochre", "tile", "ashlar" }) Assert.False(mb.Parts.ContainsKey(m), m + " on a village barn");
                if (name == "asclepeion") Assert.True(mb.Parts.ContainsKey(Mat.Dark), "no basin");
                Assert.True(res.Doors[0].outward.Z < -0.9, "the way in does not face the street");
            }
        }

        [Fact]
        public void The_players_home_is_always_left_to_House()
        {
            var (w, plan, site) = One("sanctuary", Fix.Rect(0, 0, 18, 24));
            Assert.NotNull(Civic.Make(new MeshBuilder(), plan, site, 1));
            var mb = new MeshBuilder(); Assert.Null(Civic.Make(mb, plan, site, 1, false, site.B.Id)); Assert.Equal(0, mb.Triangles);
            Assert.True(Civic.IsHome(site.B, site.B.Id)); Assert.False(Civic.IsHome(site.B));
            try { Civic.HomeId = site.B.Id; Assert.Null(Civic.KindOf(site)); Assert.False(Civic.Build(new MeshBuilder(), plan, site, 1)); Assert.False(Civic.Far(new MeshBuilder(), plan, site, 1)); }
            finally { Civic.HomeId = null; }
            Assert.NotNull(Civic.KindOf(site));
        }

        [Fact]
        public void On_a_slope_the_court_floor_clears_the_ground()
        {
            var w = CivicDemo.WorldFor("sanctuary", Fix.Rect(0, 0, 18, 24), 6, new V2(0, 0));
            w.Height = Slope(0.15);
            var plan = new Plan(w); var site = plan.Site(w.Buildings[0]); var mb = new MeshBuilder();
            var res = Civic.Make(mb, plan, site, 1);
            Assert.NotNull(res);
            for (double x = 0; x <= 18; x += 1) for (double y = 0; y <= 24; y += 1) Assert.True(res.Floor >= w.Height.At(new V2(x, y)), "the ground shows through the court");
            double low = 1e9; foreach (var v in mb.Parts[Mat.Wall].P) low = Math.Min(low, v.Y);
            Assert.True(low <= site.Ground - 0.3, "the wall does not reach the low ground");
        }

        [Fact]
        public void Every_real_footprint_of_Old_Town_is_handled_without_leaving_its_outline()
        {
            var t = CivicSweep.Sweep(Fix.OldTown, 1, 0.01);
            Assert.True(t.Errors == 0, string.Join("; ", t.Notes));
            Assert.True(t.Outside == 0, string.Join("; ", t.Notes));
            Assert.Equal(0, t.NaN); Assert.Equal(0, t.Flipped);
            Assert.True(t.BigUnhandled == 0, string.Join("; ", t.Notes));
            Assert.True(t.Handled >= 50, "only " + t.Handled + " civic buildings in Old Town");
        }

        [Fact]
        public void Grand_buildings_survive_odd_and_steep_footprints()
        {
            var rings = new[]
            {
                new List<V2> { new V2(0, 0), new V2(60, 0), new V2(60, 22), new V2(34, 22), new V2(34, 50), new V2(0, 50) },             // L
                new List<V2> { new V2(0, 0), new V2(52, 6), new V2(47, 49), new V2(-9, 40) },                                              // skewed
                new List<V2> { new V2(0, 0), new V2(50, 0), new V2(50, 44), new V2(38, 44), new V2(38, 20), new V2(14, 20), new V2(14, 44), new V2(0, 44) },   // U
                Fix.Rect(0, 0, 21, 53), Fix.Rect(0, 0, 13, 13.2), Fix.Rect(0, 0, 9.2, 22),
            };
            foreach (var role in new[] { "house", "sanctuary", "stoa", "asclepeion" }) foreach (var ring in rings) foreach (var rise in new[] { 0.0, 0.2 })
                    {
                        var w = CivicDemo.WorldFor(role, ring, 12, new V2(0, 0)); if (rise > 0) w.Height = Slope(rise, true);
                        var plan = new Plan(w); var site = plan.Site(w.Buildings[0]);
                        foreach (var far in new[] { false, true })
                        {
                            var mb = new MeshBuilder(); var res = Civic.Make(mb, plan, site, 3, far);
                            if (res == null) continue;
                            var ms = Checks.Mesh(mb);
                            Assert.True(ms.NaN == 0 && ms.BadIndex == 0 && ms.Flipped == 0, $"{role} {res.Kind} {ring.Count} corners rise {rise}: NaN {ms.NaN} flipped {ms.Flipped}");
                            Assert.True(Checks.MaxOutside(mb, site.B.Ring) <= 0.01, $"{role} {res.Kind} {ring.Count} corners: {Checks.MaxOutside(mb, site.B.Ring):0.000} m outside");
                        }
                    }
        }

        /// Ground rising steadily to the east (or north), `rise` metres per metre.
        public static HeightField Slope(double rise, bool north = false)
        {
            int n = 81; var d = new double[n * n];
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) d[j * n + i] = rise * (north ? j : i) * 10;
            return new HeightField { N = n, Step = 10, Min = 0, Q = 1, Half = 400, D = d };
        }
    }
}
