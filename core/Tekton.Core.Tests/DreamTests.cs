using System;
using System.Collections.Generic;
using Tekton;
using Xunit;

namespace Tekton.Tests
{
    /// docs/DREAM.md: the dreamed map keeps the map's truth, its doors and its budget.
    public class DreamTests
    {
        static MeshBuilder Build()
        {
            var t = Fix.OldTownSeed1; var mb = new MeshBuilder();
            Dream.Build(mb, Fix.OldTownPlan, Fix.OldTownSlice, 1, t.Ground, t.Doors, new List<(V2 at, double radius)>());
            return mb;
        }

        [Fact]
        public void It_builds_something_within_its_budget_and_without_NaN()
        {
            var mb = Build();
            Assert.InRange(mb.Triangles, 20_000, Dream.Budget);
            foreach (var part in mb.Parts.Values) foreach (var p in part.P) Assert.False(double.IsNaN(p.X + p.Y + p.Z) || double.IsInfinity(p.X + p.Y + p.Z));
        }

        [Fact]
        public void The_same_seed_gives_the_same_dream()
        {
            byte[] a = Fix.Obj(Build()), b = Fix.Obj(Build());
            Assert.True(System.MemoryExtensions.SequenceEqual<byte>(a, b));
        }

        [Fact]
        public void No_stone_stands_in_a_door_way_or_inside_a_house()
        {
            var t = Fix.OldTownSeed1; var mb = Build(); var stone = mb.Parts[Mat.Ground];
            int inDoor = 0, inHouse = 0;
            foreach (var p in stone.P)
            {
                var q = new V2(p.X, p.Z); if (p.Y - t.Ground(q) < 0.15) continue;      // flush flags may lie anywhere
                foreach (var d in t.Doors)
                {
                    var a = new V2(d.at.X, d.at.Z); var o = new V2(d.outward.X, d.outward.Z);
                    if (Geo.SegDist(q, a + o * 0.2, a + o * 8, out _) < d.width / 2) { inDoor++; break; }
                }
                foreach (var b in Fix.OldTownSlice.Around) if (Geo.Inside(b.Ring, q)) { inHouse++; break; }
            }
            Assert.Equal(0, inDoor); Assert.Equal(0, inHouse);
        }

        [Fact]
        public void Triangles_face_the_way_their_normals_point()
        {
            var mb = Build(); var part = mb.Parts[Mat.Ground]; int wrong = 0;
            for (int i = 0; i < part.Tri.Count; i += 3)
            {
                int a = part.Tri[i], b = part.Tri[i + 1], c = part.Tri[i + 2];
                var n = V3.Cross(part.P[b] - part.P[a], part.P[c] - part.P[a]); if (n.Len < 1e-9) continue;
                if (V3.Dot(n.Norm, (part.N[a] + part.N[b] + part.N[c]).Norm) < -0.2) wrong++;
            }
            Assert.True(wrong < part.Tri.Count / 3 * 0.01, $"{wrong} triangles wound against their normals");
        }

        [Fact]
        public void Every_street_and_lot_has_a_role_that_does_not_change()
        {
            foreach (var st in Fix.OldTown.Streets) { var r = Dream.Role(st, 1); Assert.False(string.IsNullOrEmpty(r)); Assert.Equal(r, Dream.Role(st, 1)); }
            foreach (var l in Fix.OldTown.Lots) Assert.False(string.IsNullOrEmpty(Dream.Role(l, 1)));
        }
    }
}
