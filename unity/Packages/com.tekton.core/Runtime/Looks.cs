// What makes one house unlike the next: its roof stuff, the kind of ridge, its wall stuff and how high
// its eave stands. Chosen with the neighbours in view, yet from ids and map data only, so the answer
// never depends on build order or on what is streamed in:
//   - the map is cut into 25 m cells by footprint centre; cells are in four classes (odd or even each
//     way), so touching cells never share a class;
//   - each class owns its own block of the 150 roof x ridge x wall triples; inside a cell, houses take
//     successive triples of the block in the order of their hashed ids.
// Two houses whose centres are within 25 m are in one cell or in touching cells, so they never share
// all three. Eave heights are set so that houses standing wall to wall differ by 27 cm or more.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Tekton
{
    public enum RoofStuff { FreshThatch, OldThatch, Turf, Shingle, Slab, Fallen, HomeThatch, MossThatch, Boards }
    public enum RidgeKind { Hipped, Gabled, HalfHipped, LeanTo, Stepped }
    public enum WallStuff { Boulder, Rubble, Lime, Daub, Boards }

    public sealed class HouseLook
    {
        public RoofStuff Roof; public RidgeKind Ridge; public WallStuff Wall;
        /// The eave's height above the world's datum (the same datum as the height field).
        public double Eave;
        /// Rise over run of the roof at its eave.
        public double Pitch;
        public bool Same(HouseLook o) => Roof == o.Roof && Ridge == o.Ridge && Wall == o.Wall;
        public override string ToString() => $"{Roof}/{Ridge}/{Wall}";
    }

    public static class Looks
    {
        public const double Near = 25, EaveStep = 0.3;
        const int Block = 37;
        /// What a village house is roofed with (owner, 2026-12-22): thatch in every age and state, and now and then weathered
        /// wood. Turf and stone slab stay for other buildings of the world, not for these.
        static readonly RoofStuff[] Kinds = { RoofStuff.FreshThatch, RoofStuff.OldThatch, RoofStuff.MossThatch, RoofStuff.Shingle, RoofStuff.Boards, RoofStuff.Fallen };
        sealed class Memo { public readonly Dictionary<string, HouseLook> Look = new Dictionary<string, HouseLook>(); public readonly Dictionary<string, double> Eave = new Dictionary<string, double>(); }
        static readonly ConditionalWeakTable<Plan, Memo> memo = new ConditionalWeakTable<Plan, Memo>();

        static ulong Pri(Building b, ulong seed) => Rng.Hash(b.Id + "|look|" + seed);
        static bool Before(Building a, Building b, ulong seed) { ulong pa = Pri(a, seed), pb = Pri(b, seed); return pa != pb ? pa < pb : string.CompareOrdinal(a.Id, b.Id) < 0; }
        static int Cell(double x) => (int)Math.Floor(x / Near);

        public static HouseLook Of(Plan plan, Building b, ulong seed, bool home = false)
        {
            var m = memo.GetOrCreateValue(plan); string key = b.Id + "|" + seed + (home ? "|h" : "");
            lock (m) { if (m.Look.TryGetValue(key, out var have)) return have; }
            var c = Geo.Centroid(b.Ring); int ci = Cell(c.X), cj = Cell(c.Y);
            int rank = 0;
            foreach (var o in plan.Near(new V2((ci + 0.5) * Near, (cj + 0.5) * Near), Near))
            {
                if (o == b) continue; var oc = Geo.Centroid(o.Ring);
                if (Cell(oc.X) == ci && Cell(oc.Y) == cj && Before(o, b, seed)) rank++;
            }
            int cls = (ci & 1) | ((cj & 1) << 1);
            int start = (int)(Rng.Hash($"{ci}|{cj}|cell|{seed}") % Block);
            int i = cls * Block + (start + rank) % Block, r30 = i % 30, q = i / 30;
            var r = Rng.For(b.Id, seed, Purpose.Structure, 77);
            var look = new HouseLook { Roof = Kinds[r30 % 6], Ridge = (RidgeKind)(r30 % 5), Wall = (WallStuff)((q + 2 * r30) % 5) };
            if (home) { look.Roof = RoofStuff.HomeThatch; look.Ridge = r.Chance(0.5) ? RidgeKind.Hipped : RidgeKind.HalfHipped; look.Wall = WallStuff.Boulder; }
            // a lean-to roof only suits a small or narrow footprint
            double area = Math.Abs(Geo.Area(b.Ring));
            look.Pitch = look.Roof == RoofStuff.Boards ? r.Range(0.6, 0.78) : look.Roof == RoofStuff.Shingle ? r.Range(0.62, 0.85) : r.Range(0.98, 1.32);
            if (home) look.Pitch = r.Range(1.18, 1.3);
            look.Eave = EaveOf(plan, b, seed, m) + (home ? 0.0 : 0);
            lock (m) m.Look[key] = look;
            return look;
        }

        /// The floor a house would stand on: just above the highest ground along its outline.
        public static double Datum(Plan plan, Building b)
        {
            var hf = plan.World.Height; double hi = -1e9;
            for (int i = 0; i < b.Ring.Count; i++) { hi = Math.Max(hi, hf.At(b.Ring[i])); hi = Math.Max(hi, hf.At(V2.Lerp(b.Ring[i], b.Ring[(i + 1) % b.Ring.Count], 0.5))); }
            return hi + 0.15;
        }

        public static bool Touch(Building a, Building b, double gap = 0.8)
        {
            for (int k = 0; k < 2; k++)
            {
                var p = k == 0 ? a.Ring : b.Ring; var q = k == 0 ? b.Ring : a.Ring;
                foreach (var v in p) for (int i = 0; i < q.Count; i++) if (Geo.SegDist(v, q[i], q[(i + 1) % q.Count], out _) < gap) return true;
            }
            return false;
        }

        /// Eave heights along a row: each house takes its favourite of five heights that is 27 cm or more
        /// from every touching neighbour that comes before it in the hashed order.
        static double EaveOf(Plan plan, Building b, ulong seed, Memo m)
        {
            string key = b.Id + "|" + seed;
            lock (m) { if (m.Eave.TryGetValue(key, out var have)) return have; }
            var c = Geo.Centroid(b.Ring); double reach = 0; foreach (var p in b.Ring) reach = Math.Max(reach, (p - c).Len);
            var taken = new List<double>();
            foreach (var o in plan.Near(c, reach + 1.5)) if (o != b && Before(o, b, seed) && Touch(o, b)) taken.Add(EaveOf(plan, o, seed, m));
            var r = Rng.For(b.Id, seed, Purpose.Structure, 78); double d0 = Datum(plan, b), best = 0, bestGap = -1;
            int first = r.Int(5); double jit = r.Range(-0.02, 0.02);
            for (int k = 0; k < 5; k++)
            {
                double h = d0 + 2.12 + EaveStep * ((first + k * 2) % 5) + jit, gap = 1e9;
                foreach (var t in taken) gap = Math.Min(gap, Math.Abs(t - h));
                if (gap >= 0.27) { best = h; bestGap = gap; break; }
                if (gap > bestGap) { bestGap = gap; best = h; }
            }
            lock (m) m.Eave[key] = best;
            return best;
        }
    }
}
