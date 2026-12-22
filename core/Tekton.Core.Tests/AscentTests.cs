using System;
using System.Linq;
using Tekton;
using Xunit;
using Xunit.Abstractions;

namespace Tekton.Tests
{
    /// The way up the mountain, and the village seen from it.
    public class AscentTests
    {
        readonly ITestOutputHelper log; public AscentTests(ITestOutputHelper log) => this.log = log;

        [Theory] [InlineData(1ul)] [InlineData(5ul)]
        public void AWayLeadsFromTheVillageToALedgeThatSeesIt(ulong seed)
        {
            var world = World.Load(Fix.OldTownDir); var plan = new Plan(world); var slice = Slice.Pick(plan); var land = new Landscape(plan, slice, seed, 70, 1);
            Assert.True(land.AscentOn); var way = land.Ascent; double Y(V2 p) => land.HeightAt(p); double len = 0, steep = 0, rise = 0; int hard = 0;
            for (int i = 1; i < way.Count; i++) { double l = (way[i] - way[i - 1]).Len, s = Math.Abs(Y(way[i]) - Y(way[i - 1])) / l; len += l; steep = Math.Max(steep, s); if (s > 0.7) hard++; rise += Math.Max(0, Y(way[i]) - Y(way[i - 1])); Assert.True(l < 87.5 + 36, $"a gap of {l:0} m"); }
            log.WriteLine($"seed {seed}: {len:0} m, climbs {rise:0} m, steepest {steep:0.00}, {hard} of {way.Count} steps over 0.7, ledge {Y(land.Lookout) - Y(slice.Centre):0} m above the village and {(land.Lookout - slice.Centre).Len:0} m off");
            Assert.All(way, p => Assert.True(Y(p) > land.Sea + 0.5)); Assert.True(hard <= way.Count / 12, $"{hard} of {way.Count} steps too steep to walk");
            Assert.InRange(Y(land.Lookout) - Y(slice.Centre), 380, 1050); Assert.True((way[0] - slice.Centre).Len - land.Rim(way[0] - slice.Centre) < 60);
            // nothing stands between the ledge and the village's middle
            var a = land.Lookout; double d = (slice.Centre - a).Len, ya = Y(a) + 1.7, yb = Y(slice.Centre) + 3;
            for (double t = 30; t < d - 60; t += 20) Assert.True(Y(a + (slice.Centre - a) * (t / d)) < ya + (yb - ya) * t / d + 1.5, $"ground in the way {t:0} m out");
        }

        [Fact] public void TheWildGroundIsFineEverywhereAndTheMapsOwnGroundIsUntouched()
        {
            var plan = new Plan(World.Load(Fix.OldTownDir)); var land = new Landscape(plan, Slice.Pick(plan), 1, 70, 1); var c = Slice.Pick(plan).Centre; var r = Rng.For("wild-test", 1, Purpose.Structure);
            foreach (var b in plan.World.Buildings) foreach (var q in b.Ring) Assert.Equal(land.HeightAt(q), land.WildHeight(q));
            // ten places along the climb: the chunk builder makes each alone, whole, twice the same, and within its budget
            var stream = new WorldStream(plan, 1, null, land.WildHeight); double rough = 0; int most = 0;
            for (int k = 1; k <= 10; k++)
            {
                var p = land.Ascent[k * (land.Ascent.Count - 1) / 10]; var id = new ChunkId((int)Math.Floor(p.X / WorldStream.Size), (int)Math.Floor(p.Y / WorldStream.Size)); var a = stream.Build(new ChunkKey(id, Ring.Hero));
                Assert.Equal(a.Hash(), new WorldStream(plan, 1, null, land.WildHeight).Build(new ChunkKey(id, Ring.Hero)).Hash()); Assert.True(a.Triangles > 4000, $"only {a.Triangles} triangles at {k}"); most = Math.Max(most, a.Triangles);
                rough = Math.Max(rough, Math.Abs(land.WildHeight(p) - land.HeightAt(p)));
            }
            log.WriteLine($"heaviest chunk {most} triangles; fine relief up to {rough:0.00} m"); Assert.InRange(rough, 0.02, 4);
        }

        [Theory] [InlineData(1ul)] [InlineData(3ul)] [InlineData(5ul)] public void TheCraterHoldsItsLake(ulong seed)
        {
            var plan = new Plan(World.Load(Fix.OldTownDir)); var land = new Landscape(plan, Slice.Pick(plan), seed, 70, 1); var o = new V2(land.Peak.X, land.Peak.Z); double least = 1e9, highest = -1e9;
            for (int k = 0; k < 360; k++) { double a = k * Math.PI / 180, top = -1e9; for (double r = 0; r < 900; r += 10) top = Math.Max(top, land.HeightAt(o + new V2(Math.Cos(a), Math.Sin(a)) * r)); least = Math.Min(least, top); highest = Math.Max(highest, top); }
            log.WriteLine($"seed {seed}: lake {land.CraterLake:0}, lowest saddle {least:0}, highest of the rim {highest:0}, middle {land.HeightAt(o):0}"); Assert.True(land.CraterLake < least - 10); Assert.True(land.HeightAt(o) < land.CraterLake);
        }
    }
}
