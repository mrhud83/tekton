using Tekton;
using Xunit;

namespace Tekton.Tests
{
    /// Lanes.cs: a street is a humble lane, and no two neighbouring stretches of it are alike.
    public class LaneTests
    {
        [Fact]
        public void No_two_neighbouring_stretches_share_both_surface_and_edge()
        {
            int stretches = 0;
            foreach (ulong seed in new ulong[] { 1, 2, 77 })
                foreach (var st in Fix.OldTownPlan.World.Streets)
                {
                    var l = Lanes.Of(st, seed); Assert.NotEmpty(l);
                    Assert.Equal(0, l[0].S0, 6); Assert.Equal(Geo.Length(st.Line), l[l.Count - 1].S1, 6);
                    for (int i = 0; i < l.Count; i++)
                    {
                        stretches++; Assert.InRange(l[i].Width, 1.5, 3.0);
                        if (i > 0) { Assert.Equal(l[i - 1].S1, l[i].S0, 9); Assert.False(l[i].Surface == l[i - 1].Surface && l[i].Edge == l[i - 1].Edge, $"{st.Id} stretch {i}: {l[i].Surface}/{l[i].Edge} twice running"); }
                    }
                }
            Assert.True(stretches > 20);
        }

        [Fact]
        public void A_lane_is_the_same_whenever_it_is_asked_for()
        {
            var st = Fix.OldTownPlan.World.Streets[0]; var a = Lanes.Of(st, 5); Lanes.Of(Fix.OldTownPlan.World.Streets[Fix.OldTownPlan.World.Streets.Count - 1], 5); var b = Lanes.Of(st, 5);
            Assert.Equal(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++) { Assert.Equal(a[i].Surface, b[i].Surface); Assert.Equal(a[i].Edge, b[i].Edge); Assert.Equal(a[i].Width, b[i].Width); Assert.Equal(a[i].Thing, b[i].Thing); }
        }
    }
}
