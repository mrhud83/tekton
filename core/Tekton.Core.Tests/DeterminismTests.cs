using System.Collections.Generic;
using Tekton;
using Xunit;

namespace Tekton.Tests
{
    public class DeterminismTests
    {
        [Fact]
        public void Same_world_and_seed_give_the_same_slice_obj_byte_for_byte()
        {
            // a second, independent load and build, so nothing is shared with the first
            var w2 = World.Load(Fix.OldTownDir); var p2 = new Plan(w2); var s2 = Slice.Pick(p2);
            var again = Town.BuildSlice(p2, s2, 1);
            byte[] a = Fix.Obj(Fix.OldTownSeed1), b = Fix.Obj(again);
            Assert.True(a.Length > 1_000_000, "the slice is suspiciously small");
            Assert.Equal(a.Length, b.Length);
            Assert.True(System.MemoryExtensions.SequenceEqual<byte>(a, b), "slice.obj differs between two builds of the same world and seed");
        }

        [Fact]
        public void The_picker_gives_the_same_slice_every_time()
        {
            var w2 = World.Load(Fix.OldTownDir); var s2 = Slice.Pick(new Plan(w2)); var s1 = Fix.OldTownSlice;
            Assert.Equal(s1.Street.Id, s2.Street.Id);
            Assert.Equal(s1.S0, s2.S0); Assert.Equal(s1.S1, s2.S1); Assert.Equal(s1.Score, s2.Score);
            Assert.Equal(s1.Around.ConvertAll(b => b.Id), s2.Around.ConvertAll(b => b.Id));
            Assert.Equal(s1.Fronting.ConvertAll(b => b.Id), s2.Fronting.ConvertAll(b => b.Id));
        }

        [Fact]
        public void A_different_seed_gives_a_different_slice_on_the_same_map()
        {
            var other = Town.BuildSlice(Fix.OldTownPlan, Fix.OldTownSlice, 2);
            byte[] a = Fix.Obj(Fix.OldTownSeed1), b = Fix.Obj(other);
            Assert.False(a.Length == b.Length && System.MemoryExtensions.SequenceEqual<byte>(a, b), "seed 1 and seed 2 gave the same mesh");
            // ... but the same buildings: the seed never adds or removes a footprint
            Assert.Equal(Fix.OldTownSeed1.Houses, other.Houses);
        }

        [Fact]
        public void One_house_alone_is_the_same_as_in_any_order()
        {
            // rebuilding one building leaves it identical whatever was built before it
            var plan = Fix.OldTownPlan; var list = Fix.OldTownSlice.Around;
            var alone = new MeshBuilder(); House.Build(alone, plan, plan.Site(list[3]), 1);
            var scratch = new MeshBuilder(); House.Build(scratch, plan, plan.Site(list[0]), 1); House.Build(scratch, plan, plan.Site(list[1]), 1);
            var after = new MeshBuilder(); House.Build(after, new Plan(Fix.OldTown), plan.Site(list[3]), 1);
            Assert.True(System.MemoryExtensions.SequenceEqual<byte>(Fix.Obj(alone), Fix.Obj(after)));
        }

        [Fact]
        public void Rng_For_is_stable()
        {
            // pinned values: changing the hash or the generator changes every town ever made
            Assert.Equal(PinHash, Rng.Hash("b127n23e|1|structure|0"));
            var r = Rng.For("b127n23e", 1, Purpose.Structure);
            Assert.Equal(PinU0, r.NextU()); Assert.Equal(PinU1, r.NextU());
            Assert.Equal(PinD, Rng.For("street-1", 42, Purpose.Wear, 3).Next(), 15);
            Assert.Equal(PinI, Rng.For("tree:12.5,-3.0", 7, Purpose.Vegetation, 1).Int(1000));
            Assert.Equal(PinZero, new Rng(0).NextU());
        }
        const ulong PinHash = 11150049517660030285UL, PinU0 = 9434061596317881395UL, PinU1 = 16264220069367143115UL, PinZero = 7960286522194355700UL; const double PinD = 0.34623424360455934; const int PinI = 584;

        [Fact]
        public void Rng_streams_are_independent_by_id_seed_purpose_and_slot()
        {
            var seen = new HashSet<ulong>();
            foreach (var id in new[] { "a", "b", "ab" }) foreach (var seed in new ulong[] { 0, 1, 2 }) foreach (var purpose in new[] { Purpose.Structure, Purpose.Wear, Purpose.Props }) for (int slot = 0; slot < 3; slot++)
                            Assert.True(seen.Add(Rng.For(id, seed, purpose, slot).NextU()), $"stream {id}|{seed}|{purpose}|{slot} repeats another");
            var r = Rng.For("x", 1, Purpose.Yard);
            for (int i = 0; i < 10000; i++) { double v = r.Next(); Assert.InRange(v, 0, 0.9999999999999999); int k = r.Int(7); Assert.InRange(k, 0, 6); }
        }
    }
}
