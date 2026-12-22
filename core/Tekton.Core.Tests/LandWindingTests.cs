using Tekton;
using Xunit;

namespace Tekton.Tests
{
    public class LandWindingTests
    {
        /// Every triangle of the land beyond the map is wound to agree with its vertex normals, so a renderer
        /// that culls back faces (Unity) draws all of it. Overhangs, bush undersides and arches face down
        /// rightly, so the test is against the normals, not against "up".
        [Fact]
        public void No_land_triangle_is_wound_against_its_normals()
        {
            var p = Fix.OldTownSeed1.Mesh.Parts["land"]; int bad = 0;
            for (int t = 0; t + 2 < p.Tri.Count; t += 3)
            {
                var a = p.P[p.Tri[t]]; var g = V3.Cross(p.P[p.Tri[t + 1]] - a, p.P[p.Tri[t + 2]] - a); var n = p.N[p.Tri[t]] + p.N[p.Tri[t + 1]] + p.N[p.Tri[t + 2]];
                if (g.X * n.X + g.Y * n.Y + g.Z * n.Z < 0) bad++;
            }
            Assert.Equal(0, bad);
        }
    }
}
