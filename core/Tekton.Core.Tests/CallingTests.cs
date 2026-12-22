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
        public void The_nearest_doors_hold_medicine_lessons_food_and_tools_and_no_twins()
        {
            var w = Fix.OldTown; var home = w.Buildings.Where(b => b.Role == "house" && !b.Small).OrderBy(b => Geo.Centroid(b.Ring).Len).First();
            var all = Callings.For(w, home.Id); Assert.DoesNotContain(home.Id, all.Keys); var c0 = Geo.Centroid(home.Ring);
            var by = w.Buildings.Where(b => all.ContainsKey(b.Id)).Select(b => (n: all[b.Id], at: Geo.Centroid(b.Ring))).OrderBy(x => (x.at - c0).Len).ToList();
            var near = by.Take(24).Select(x => x.n.Calling.Gives).ToHashSet(); foreach (var g in new[] { "medicine", "lessons", "bread", "tools", "fish", "grain" }) Assert.Contains(g, near);
            // the next door is never the same calling, for the whole map
            foreach (var x in by) { var next = by.Where(y => y.n != x.n).OrderBy(y => (y.at - x.at).Len).First(); if ((next.at - x.at).Len < 30) Assert.NotSame(x.n.Calling, next.n.Calling); }
        }

        [Fact]
        public void Order_of_the_map_file_changes_nothing()
        {
            var w = World.Load(Fix.OldTownDir); var a = Callings.For(w); w.Buildings.Reverse(); { var b = Callings.For(w); foreach (var k in a.Keys) { Assert.Same(a[k].Calling, b[k].Calling); Assert.Equal(a[k].Needs, b[k].Needs); } }
        }
    }
}
