using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Tekton.Tests
{
    public class CallingTests
    {
        [Fact]
        public void Every_need_is_met_by_some_calling_and_nobody_needs_what_they_make()
        {
            var gives = new HashSet<string>(Callings.All.Select(c => c.Gives)); Assert.Equal(Callings.All.Length, gives.Count);
            foreach (var c in Callings.All) { Assert.NotEmpty(c.Signs); foreach (var n in c.Needs) { Assert.Contains(n, gives); Assert.NotEqual(c.Gives, n); } }
        }

        [Fact]
        public void A_few_houses_are_called_and_the_nearest_hold_medicine_lessons_food_and_tools()
        {
            var w = Fix.OldTown; var home = w.Buildings.Where(b => b.Role == "house" && !b.Small).OrderBy(b => Geo.Centroid(b.Ring).Len).First();
            var all = Callings.For(w, home.Id); Assert.DoesNotContain(home.Id, all.Keys); var c0 = Geo.Centroid(home.Ring);
            var by = w.Buildings.Where(b => all.ContainsKey(b.Id)).Select(b => (n: all[b.Id], at: Geo.Centroid(b.Ring))).OrderBy(x => (x.at - c0).Len).ToList();
            var near = by.Take(8).Select(x => x.n.Calling.Gives).ToHashSet(); foreach (var g in new[] { "medicine", "lessons", "bread", "tools", "fish", "grain" }) Assert.Contains(g, near);
            // most houses are just homes, and called ones stand apart
            Assert.InRange(all.Count / (double)w.Buildings.Count(b => b.Role == "house" && !b.Small), 0.04, 0.35);
            foreach (var x in by) { var next = by.Where(y => y.n != x.n).OrderBy(y => (y.at - x.at).Len).First(); Assert.True((next.at - x.at).Len >= Callings.Between); Assert.NotSame(x.n.Calling, next.n.Calling); }
        }

        [Fact]
        public void Order_of_the_map_file_changes_nothing()
        {
            var w = World.Load(Fix.OldTownDir); var a = Callings.For(w); w.Buildings.Reverse(); { var b = Callings.For(w); foreach (var k in a.Keys) { Assert.Same(a[k].Calling, b[k].Calling); Assert.Equal(a[k].Needs, b[k].Needs); } }
        }
    }
}
