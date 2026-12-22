using System;
using System.Collections.Generic;
using System.Linq;
using Tekton;
using Xunit;

namespace Tekton.Tests
{
    /// The working land (Holdings.cs): fields, places for animals and the market stand only on open ground, the same
    /// every time, inside their budget, and are sound meshes.
    public class HoldingsTests
    {
        sealed class Made { public HoldingsSite Site; public MeshBuilder Mesh; public HoldingsResult Res; }

        static HoldingsSite OldTownSite(ulong seed)
        {
            var plan = Fix.OldTownPlan; var slice = Slicer.Home(plan, 1);
            double sideSign = 0; foreach (var b in slice.Fronting) sideSign += V2.Dot(Geo.Centroid(b.Ring) - slice.Centre, slice.Dir.Perp); sideSign = Math.Sign(sideSign); if (sideSign == 0) sideSign = 1;
            var land = new Landscape(plan, slice, 1, 70, sideSign); var g = new GroundField(plan, slice, 1, 70, land);
            return new HoldingsSite { Plan = plan, Seed = seed, Ground = g.Height, GroundW = p => g.At(p).W, Home = slice.HomeFront, HomeOut = slice.HomeOut, Track = p => g.At(p).Track, TrackAt = slice.Centre, TrackReach = 58 };
        }
        static Made Make(HoldingsSite s) { var mb = new MeshBuilder(); return new Made { Site = s, Mesh = mb, Res = Holdings.Build(mb, s) }; }
        static readonly Lazy<Made> oldTown = new Lazy<Made>(() => Make(OldTownSite(1)));

        /// A made-up hamlet on flat ground: a lane, houses along it with their doors, open ground behind.
        static HoldingsSite Hamlet(ulong seed)
        {
            var w = Fix.Flat(Fix.B("home", Fix.Rect(-5, 6, 10, 8)), Fix.B("a", Fix.Rect(14, 7, 9, 7)), Fix.B("b", Fix.Rect(-26, 6, 8, 9)), Fix.B("c", Fix.Rect(-8, -16, 11, 8)), Fix.B("d", Fix.Rect(22, -17, 8, 8)));
            w.Streets.Add(Fix.St("lane", 0, 5)); w.Streets.Add(new Street { Id = "cross", Kind = "road", Width = 4, Line = new List<V2> { new V2(40, -200), new V2(40, 200) } });
            var s = new HoldingsSite { Plan = new Plan(w), Seed = seed, Ground = p => 0.4 * Math.Sin(p.X * 0.05) + 0.03 * p.Y, Home = new V2(0, 6), HomeOut = new V2(0, -1) };
            s.Doors.Add((new V3(0, 0, 6), new V3(0, 0, -1), 1.1, "home")); s.Doors.Add((new V3(18, 0, 14), new V3(0, 0, 1), 1.0, "a")); s.Doors.Add((new V3(-22, 0, 15), new V3(0, 0, 1), 1.0, "b"));
            return s;
        }

        static bool OnHouse(Plan plan, V2 p, double pad)
        {
            foreach (var b in plan.Near(p, 40)) { if (Geo.Inside(b.Ring, p)) return true; for (int i = 0; i < b.Ring.Count; i++) if (Geo.SegDist(p, b.Ring[i], b.Ring[(i + 1) % b.Ring.Count], out _) < pad) return true; }
            return false;
        }
        static double LaneGap(Plan plan, V2 p) { double best = 1e9; foreach (var st in plan.World.Streets) best = Math.Min(best, Geo.LineDist(p, st.Line, out _, out _) - Holdings.LaneHalf(st)); return best; }

        [Fact]
        public void TheVillageHasItsWorkingLand()
        {
            var m = oldTown.Value; var kinds = m.Res.Made.Select(h => h.Kind).ToList();
            Assert.Contains("field", kinds); Assert.Contains("fold", kinds); Assert.Contains("hens", kinds); Assert.Contains("sty", kinds); Assert.Contains("shelter", kinds);
            var market = m.Res.Made.Single(h => h.Kind == "market"); Assert.InRange(market.Pieces.Count, 4, 8);
            Assert.Equal(market.Pieces.Count, market.Note.Split(' ').Distinct().Count());      // no two pitches alike
            Assert.Contains(market.Note.Split(' '), k => k == "bare" || k == "left");          // some stand empty
            Assert.True(m.Res.Made.Count(h => h.Kind == "field") >= 6);
            Assert.True(m.Res.Made.Where(h => h.Kind == "field").Select(h => h.Note).Distinct().Count() >= 5, "the fields grow different things");
        }

        [Fact]
        public void NothingStandsOnAFootprintOrALane()
        {
            foreach (var m in new[] { oldTown.Value, Make(Hamlet(3)) })
            {
                var plan = m.Site.Plan; Assert.NotEmpty(m.Res.Made);
                foreach (var h in m.Res.Made)
                {
                    if (h.Ring != null)
                    {
                        foreach (var p in h.Ring) { Assert.False(OnHouse(plan, p, 0.3), h.Id + " touches a house"); Assert.True(LaneGap(plan, p) > 0, h.Id + " reaches into a lane"); }
                        for (int i = 0; i < h.Ring.Count; i++) { var mid = (h.Ring[i] + h.Ring[(i + 1) % h.Ring.Count]) * 0.5; Assert.False(OnHouse(plan, mid, 0.1), h.Id); }
                        foreach (var b in plan.Near(h.At, h.Radius + 30)) Assert.False(Geo.Inside(h.Ring, Geo.Centroid(b.Ring)) && Geo.Inside(b.Ring, Geo.Centroid(b.Ring)), h.Id + " lies round " + b.Id);
                    }
                    else foreach (var q in h.Pieces)
                        {
                            double body = h.Kind == "market" ? 1.6 : q.radius - 1.6;      // the thing itself, without the trodden ground about it
                            for (int a = 0; a < 16; a++) { var p = q.at + new V2(Math.Cos(a * Math.PI / 8), Math.Sin(a * Math.PI / 8)) * body; Assert.False(OnHouse(plan, p, 0.2), h.Id + " touches a house"); }
                            if (h.Kind != "market") Assert.True(LaneGap(plan, q.at) > body, h.Id + " stands in a lane");
                            else if (m.Site.Track != null && (q.at - m.Site.TrackAt).Len < m.Site.TrackReach) Assert.True(m.Site.Track(q.at) < 0.04, h.Id + " has a pitch on the worn track");
                            else Assert.True(LaneGap(plan, q.at) > 0, h.Id + " has a pitch in a lane");
                        }
                }
                // and the mesh itself: no vertex inside a mapped house
                int inside = 0, seen = 0; var where = new SortedDictionary<string, int>();
                foreach (var kv in m.Mesh.Parts) for (int i = 0; i < kv.Value.P.Count; i += 3) { seen++; var p = new V2(kv.Value.P[i].X, kv.Value.P[i].Z); foreach (var b in plan.Near(p, 40)) if (Geo.Inside(b.Ring, p)) { inside++; where.TryGetValue(kv.Key, out int n); where[kv.Key] = n + 1; break; } }
                Assert.True(seen > 1000); Assert.True(inside == 0, inside + " points lie inside houses: " + string.Join(", ", where.Select(q => q.Key + " " + q.Value)));
            }
        }

        [Fact]
        public void DoorwaysAndTheViewFromTheHomeStayOpen()
        {
            var m = Make(Hamlet(3)); var s = m.Site; Assert.Contains(m.Res.Made, h => h.Kind == "field");
            foreach (var d in s.Doors) for (double t = 0; t <= 6; t += 0.5) { var p = new V2(d.at.X, d.at.Z) + new V2(d.outward.X, d.outward.Z) * t; Assert.False(m.Res.Covers(p, 0.3), "something stands in the way out of " + d.id); }
            foreach (var h in m.Res.Made) if (h.Kind != "field") foreach (var q in h.Pieces) Assert.False(Holdings.InView(s, q.at), h.Id + " stands in the view from the home");
            for (double t = 0; t <= 14; t += 1) Assert.False(m.Res.Covers(s.Home + s.HomeOut * t, 1), "the ground before the home is taken");
        }

        [Fact]
        public void TheSameSeedMakesTheSameLand()
        {
            var a = Make(Hamlet(5)); var b = Make(Hamlet(5)); var other = Make(Hamlet(6));
            Assert.Equal(Fix.Obj(a.Mesh), Fix.Obj(b.Mesh)); Assert.NotEqual(Fix.Obj(a.Mesh), Fix.Obj(other.Mesh));
            string Anchors(Made m) => string.Join(";", m.Res.Anchors.Select(x => FormattableString.Invariant($"{x.Kind}@{x.Holding}:{x.At.X:0.000},{x.At.Y:0.000},{x.At.Z:0.000}>{x.Facing.X:0.000},{x.Facing.Y:0.000}x{x.Count}")));
            Assert.Equal(Anchors(a), Anchors(b));
            // where things are does not depend on how finely they are made
            var far = Hamlet(5); far.Eye = new V2(900, 900); var c = Make(far);
            Assert.Equal(a.Res.Made.Select(h => h.Id + h.Note).OrderBy(x => x), c.Res.Made.Select(h => h.Id + h.Note).OrderBy(x => x));
            Assert.Equal(Anchors(a).Split(';').OrderBy(x => x), Anchors(c).Split(';').OrderBy(x => x));
            var again = Make(OldTownSite(1)); Assert.Equal(oldTown.Value.Res.Triangles, again.Res.Triangles); Assert.Equal(Fix.Obj(oldTown.Value.Mesh), Fix.Obj(again.Mesh));
        }

        [Fact]
        public void TheBudgetIsHeld()
        {
            var m = oldTown.Value; Assert.Equal(m.Mesh.Triangles, m.Res.Triangles); Assert.Equal(m.Res.Triangles, m.Res.Made.Sum(h => h.Triangles));
            Assert.InRange(m.Res.Triangles, 20000, Holdings.Budget);
            // cost falls with distance, and past 170 m nothing is more than a few hundred
            foreach (var h in m.Res.Made) if (h.Dist > 110) Assert.True(h.Triangles < 6000, FormattableString.Invariant($"{h.Id} at {h.Dist:0} m costs {h.Triangles}"));
            var wide = OldTownSite(1); wide.Reach = 250; var w = Make(wide); Assert.Contains(w.Res.Made, h => h.Dist > Holdings.FarFrom);
            foreach (var h in w.Res.Made) if (h.Dist > Holdings.FarFrom) Assert.True(h.Triangles <= 600, FormattableString.Invariant($"{h.Id} at {h.Dist:0} m costs {h.Triangles}"));
            Assert.InRange(w.Res.Triangles, 20000, Holdings.Budget);
            // whatever the map, a smaller purse is kept to as well
            var poor = OldTownSite(1); poor.Budget = 40000; var p = Make(poor); Assert.InRange(p.Res.Triangles, 1, 40000); Assert.Equal(m.Res.Made.Count, p.Res.Made.Count);
            // at the eye everything is at its finest; even so one holding is no great part of the whole
            foreach (var h0 in m.Res.Made.Where(h => h.Kind != "field").GroupBy(h => h.Kind).Select(g => g.First()))
            {
                var near = OldTownSite(1); near.Eye = h0.At; near.BuildWithin = 1; var n = Make(near);
                Assert.InRange(n.Res.Triangles, 500, 70000);
            }
        }

        static readonly HashSet<string> Leafy = new HashSet<string> { "herb", "grass", "straw", "flower", "leaf", "moss" };

        [Fact]
        public void TheMeshIsSound()
        {
            foreach (var m in new[] { oldTown.Value, Make(Hamlet(3)) })
            {
                foreach (var kv in m.Mesh.Parts)
                {
                    var part = kv.Value; Assert.Equal(part.P.Count, part.N.Count); Assert.Equal(part.P.Count, part.UV.Count); Assert.Equal(part.P.Count, part.W.Count); Assert.Equal(0, part.Tri.Count % 3);
                    for (int i = 0; i < part.P.Count; i++)
                    {
                        var p = part.P[i]; var n = part.N[i]; var w = part.W[i]; var uv = part.UV[i];
                        Assert.True(Finite(p.X) && Finite(p.Y) && Finite(p.Z) && Finite(n.X) && Finite(n.Y) && Finite(n.Z) && Finite(w.X) && Finite(w.Y) && Finite(w.Z) && Finite(uv.X) && Finite(uv.Y), kv.Key + " has a number that is not one");
                        Assert.InRange(n.Len, 0.98, 1.02); Assert.InRange(w.X, -1e-6, 1 + 1e-6); Assert.InRange(w.Y, -1e-6, 1 + 1e-6); Assert.InRange(w.Z, -1e-6, 1 + 1e-6);
                        Assert.InRange(p.Y - m.Site.Ground(new V2(p.X, p.Z)), -0.8, 3.2);      // nothing buried deep, nothing taller than a pole
                    }
                    // faces look the way their normals say: outward
                    int back = 0, tris = 0, slivers = 0; string first = null;
                    for (int t = 0; t < part.Tri.Count; t += 3)
                    {
                        int a = part.Tri[t], b = part.Tri[t + 1], c = part.Tri[t + 2]; Assert.True(a >= 0 && b >= 0 && c >= 0 && a < part.P.Count && b < part.P.Count && c < part.P.Count);
                        var fn = V3.Cross(part.P[b] - part.P[a], part.P[c] - part.P[a]); if (fn.Len < 1e-10) { slivers++; continue; }
                        tris++; if (V3.Dot(fn.Norm, (part.N[a] + part.N[b] + part.N[c]).Norm) < -0.05) { back++; if (first == null) { var q = new V2(part.P[a].X, part.P[a].Z); var near = m.Res.Made.OrderBy(h => (h.At - q).Len).First(); first = FormattableString.Invariant($" first by {near.Id} {near.Note} at height {part.P[a].Y - m.Site.Ground(q):0.00}, size {Math.Sqrt(fn.Len):0.000}, normal {part.N[a].X:0.0},{part.N[a].Y:0.0},{part.N[a].Z:0.0}"); } }
                    }
                    if (!Leafy.Contains(kv.Key)) Assert.True(back <= tris * 0.002, FormattableString.Invariant($"{kv.Key}: {back} of {tris} faces look inward;") + first);
                    Assert.True(slivers <= tris * (kv.Key == "ground" ? 0.6 : 0.12) + 5, kv.Key + " has too many empty faces");      // the poles of turned pots and baskets, and of small far stones
                }
            }
        }
        static bool Finite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);

        [Fact]
        public void TheAnimalsHaveTheirPlaces()
        {
            var m = oldTown.Value; var allowed = new HashSet<string> { "goat", "sheep", "hen", "donkey", "ox", "dog", "cat", "pig" };
            Assert.All(m.Res.Anchors, a => { Assert.Contains(a.Kind, allowed); Assert.InRange(a.Count, 1, 12); Assert.InRange(a.Facing.Len, 0.99, 1.01); Assert.False(OnHouse(m.Site.Plan, new V2(a.At.X, a.At.Z), 0.3)); Assert.Contains(m.Res.Made, h => h.Id == a.Holding); });
            foreach (var one in new[] { "ox", "donkey", "dog", "cat" }) { Assert.Single(m.Res.Anchors, a => a.Kind == one); Assert.Equal(1, m.Res.Anchors.Single(a => a.Kind == one).Count); }
            Assert.Contains(m.Res.Anchors, a => a.Kind == "hen" && a.Count >= 4); Assert.Contains(m.Res.Anchors, a => a.Kind == "goat" || a.Kind == "sheep");
            // a shelter is furniture of open ground, not a building: its roof is under 12 square metres
            foreach (var h in m.Res.Made.Where(h => h.Kind == "shelter")) { double area = double.Parse(h.Note.Split(' ')[1], System.Globalization.CultureInfo.InvariantCulture); Assert.InRange(area, 6, Holdings.ShelterMost); }
        }

        [Fact]
        public void TheTownCarriesIt()
        {
            var plan = Fix.OldTownPlan; var s = Slicer.Home(plan, 1); var town = Town.BuildSlice(plan, s, 1);
            Assert.NotEmpty(town.Holdings.Made); Assert.Contains(town.Holdings.Made, h => h.Kind == "market"); Assert.InRange(town.Holdings.Triangles, 20000, Holdings.Budget);
            foreach (var q in town.Holdings.KeepOut) Assert.Contains(q, town.KeepOut);
        }
    }
}
