using System;
using System.Collections.Generic;
using Tekton;
using Tekton.Probe;
using Xunit;

namespace Tekton.Tests
{
    public class PlanTests
    {
        [Fact]
        public void Every_footprint_is_a_counter_clockwise_ring()
        {
            foreach (var b in Fix.OldTown.Buildings)
            {
                Assert.True(b.Ring.Count >= 3, b.Id + " has fewer than 3 corners");
                Assert.True(Geo.Area(b.Ring) > 0, b.Id + " is not counter-clockwise");
                Assert.False(string.IsNullOrEmpty(b.Id));
            }
        }

        [Fact]
        public void Building_ids_are_unique_and_streets_are_sorted()
        {
            var ids = new HashSet<string>();
            foreach (var b in Fix.OldTown.Buildings) Assert.True(ids.Add(b.Id), "duplicate building id " + b.Id);
            var st = Fix.OldTown.Streets;
            for (int i = 1; i < st.Count; i++) Assert.True(string.CompareOrdinal(st[i - 1].Id, st[i].Id) < 0, "streets out of order or repeated at " + st[i].Id);
        }

        [Fact]
        public void Edges_follow_the_ring_and_outward_is_outside()
        {
            var plan = Fix.OldTownPlan;
            foreach (var b in Fix.OldTownSlice.Around)
            {
                var site = plan.Site(b);
                Assert.Equal(b.Ring.Count, site.Edges.Count);
                Assert.True(site.GroundHigh >= site.Ground);
                for (int i = 0; i < site.Edges.Count; i++)
                {
                    var e = site.Edges[i];
                    Assert.Equal(i, e.Index);
                    Assert.Equal(b.Ring[i].X, e.A.X); Assert.Equal(b.Ring[(i + 1) % b.Ring.Count].Y, e.B.Y);
                    if (e.Length < 1) continue;
                    Assert.False(Geo.Inside(b.Ring, V2.Lerp(e.A, e.B, 0.5) + e.Out * 0.05), $"{b.Id} edge {i}: the outward normal points into the footprint");
                }
            }
        }

        [Fact]
        public void A_front_names_its_street_and_a_gap_under_14_m()
        {
            var plan = Fix.OldTownPlan; int fronts = 0;
            foreach (var b in Fix.OldTownSlice.Around)
                foreach (var e in plan.Site(b).Edges)
                {
                    if (e.Kind != EdgeKind.Front) { if (e.Kind == EdgeKind.Side) Assert.Null(e.Street); continue; }
                    if (e.DoorSide)
                    {
                        // the one door side of a building no street reaches: no other front has room for a door, and the ground before it is open
                        Assert.DoesNotContain(plan.Site(b).Edges, o => o != e && o.Kind == EdgeKind.Front && o.Length >= 2.52);
                        var before = V2.Lerp(e.A, e.B, 0.5) + e.Out * 1.5; foreach (var o in Fix.OldTown.Buildings) Assert.False(Geo.Inside(o.Ring, before), $"{b.Id}: door side blocked by {o.Id}");
                        continue;
                    }
                    fronts++;
                    Assert.NotNull(e.Street);
                    Assert.InRange(e.StreetGap, 0, 14);
                    // the street really is out in front of the wall
                    var mid = V2.Lerp(e.A, e.B, 0.5);
                    Geo.LineDist(mid, e.Street.Line, out int seg, out double t);
                    var near = V2.Lerp(e.Street.Line[seg], e.Street.Line[seg + 1], t);
                    Assert.True(V2.Dot((near - mid).Norm, e.Out) >= 0.75);
                }
            Assert.True(fronts >= 5);
        }

        [Fact]
        public void A_party_edge_lies_against_a_neighbour()
        {
            var plan = Fix.OldTownPlan;
            foreach (var b in Fix.OldTownSlice.Around)
                foreach (var e in plan.Site(b).Edges)
                {
                    if (e.Kind != EdgeKind.Party) continue;
                    Assert.InRange(e.PartyFrom, 0, 1); Assert.InRange(e.PartyTo, e.PartyFrom, 1);
                    foreach (var f in new[] { e.PartyFrom, e.PartyTo })
                    {
                        var p = V2.Lerp(e.A, e.B, f); bool near = false;
                        foreach (var o in plan.Near(p, 2)) if (o != b && Checks.Outside(o.Ring, p) < 0.45 + 1e-9) { near = true; break; }
                        Assert.True(near, $"{b.Id} edge {e.Index}: party wall with no neighbour at {f:0.00}");
                    }
                }
        }

        [Fact]
        public void Party_edges_pair_up_across_the_whole_town()
        {
            // The classification is made per building, so a short wall against a long one can be a
            // party wall on one side only (the long edge is shared over less than half its length).
            // Measured on Old Town; the bound keeps it from getting worse.
            int bad = Checks.UnpairedParty(Fix.OldTownPlan, Fix.OldTown.Buildings, out int total);
            Assert.True(total > 1000, "Old Town should have over a thousand party edges, has " + total);
            Assert.True(bad <= total * 0.12, $"{bad} of {total} party edges have no party edge facing them");
        }

        [Fact]
        public void A_terrace_reads_as_front_party_and_back()
        {
            var w = Fix.Terrace(3); var plan = new Plan(w);
            var mid = plan.Site(w.Buildings[1]);
            var kinds = mid.Edges.ConvertAll(e => e.Kind);
            // ring: south (street), east, north, west
            Assert.Equal(new List<EdgeKind> { EdgeKind.Front, EdgeKind.Party, EdgeKind.Side, EdgeKind.Party }, kinds);
            Assert.Equal("lane", mid.Edges[0].Street.Id);
            Assert.Equal(1.0, mid.Edges[0].StreetGap, 6);     // wall at y = 4, lane edge at y = 3
            Assert.Equal(0, Checks.UnpairedParty(plan, w.Buildings, out int total)); Assert.Equal(4, total);
            var end = plan.Site(w.Buildings[0]);
            Assert.Equal(EdgeKind.Side, end.Edges[3].Kind);
        }

        [Fact]
        public void Detached_houses_have_no_party_walls()
        {
            var w = Fix.Terrace(4, gap: 2); var plan = new Plan(w);
            foreach (var b in w.Buildings) foreach (var e in plan.Site(b).Edges) Assert.NotEqual(EdgeKind.Party, e.Kind);
        }

        [Fact]
        public void A_house_set_back_behind_a_lawn_still_gets_a_door_towards_the_street()
        {
            var w = Fix.Flat(Fix.B("back", Fix.Rect(-5, 30, 10, 8))); w.Streets.Add(Fix.St("lane", 0));
            var plan = new Plan(w); var site = plan.Site(w.Buildings[0]);
            var e = Assert.Single(site.Edges, x => x.Kind == EdgeKind.Front);
            Assert.True(e.DoorSide); Assert.Equal("lane", e.Street.Id); Assert.True(e.Out.Y < -0.99);
            Assert.NotEmpty(House.Build(new MeshBuilder(), plan, site, 1).Doors);
        }

        [Fact]
        public void A_house_faces_its_road_not_the_pavement_before_it()
        {
            var w = Fix.Flat(Fix.B("h", Fix.Rect(-5, 9, 10, 8))); w.Streets.Add(Fix.St("road", 0)); var path = Fix.St("path", 6, 1.7, "trail"); path.Tag = "foot"; w.Streets.Add(path);
            Assert.Equal("road", new Plan(w).Site(w.Buildings[0]).Edges[0].Street.Id);
            w.Streets.RemoveAt(0); Assert.Equal("path", new Plan(w).Site(w.Buildings[0]).Edges[0].Street.Id);
        }

        [Fact]
        public void A_house_behind_another_does_not_front_the_street_through_it()
        {
            var w = Fix.Flat(Fix.B("front", Fix.Rect(-10, 4, 20, 4)), Fix.B("rear", Fix.Rect(-4, 10, 8, 6))); w.Streets.Add(Fix.St("lane", 0));
            var plan = new Plan(w);
            Assert.DoesNotContain(plan.Site(w.Buildings[1]).Edges, e => e.Kind == EdgeKind.Front && !e.DoorSide);
        }

        [Fact]
        public void A_street_is_never_wider_than_the_gap_between_its_walls_nor_than_the_map()
        {
            var w = Fix.Terrace(100);   // the whole north side built, moved to stand 2 m from the centre line
            foreach (var b in w.Buildings) for (int i = 0; i < b.Ring.Count; i++) b.Ring[i] = b.Ring[i] + new V2(0, -2);
            new Plan(w);
            Assert.Equal(4, w.Streets[0].Width, 6); Assert.Equal(6, w.Streets[0].MapWidth, 6);
            var open = Fix.Terrace(3); new Plan(open); Assert.Equal(6, open.Streets[0].Width, 6);
            foreach (var st in Fix.OldTownPlan.World.Streets) { Assert.True(st.Width <= st.MapWidth && st.Width >= Math.Min(1.6, st.MapWidth)); }
        }

        [Fact]
        public void Near_returns_each_building_once_and_misses_none()
        {
            var plan = Fix.OldTownPlan; var c = Fix.OldTownSlice.Centre; var seen = new HashSet<Building>();
            foreach (var b in plan.Near(c, 70)) Assert.True(seen.Add(b));
            foreach (var b in Fix.OldTown.Buildings) if ((Geo.Centroid(b.Ring) - c).Len < 70) Assert.Contains(b, seen);
        }
    }
}
