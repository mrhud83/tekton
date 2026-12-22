// What some houses in the neighbourhood are for: what their people make or know, and what they go short of.
// Most houses are simply homes, as in any village: a called house never has another within Between metres.
//
// The called houses form a web. A healer needs honey and clean cloth, the beekeeper needs jars, the potter needs
// firewood, so an errand to one door leads to the next. Nothing here is a menu or a marker: a calling shows
// in what stands about the house (Signs), and that is how a player finds the healer's door.
//
// The choice comes from map data and ids alone. Houses are taken outward from the player's own, and each one
// chosen gets the calling that is most missing round it, medicine, lessons, food and tools first, so the nearest
// few callings hold what matters most and no two healers live near each other.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public sealed class Calling
    {
        public string Name, Gives; public string[] Needs, Signs;
        /// How far apart, in metres, two houses of this calling would like to be.
        public double Apart;
        /// How well a house suits it, about 1: footprint in square metres, and whether it stands on its own.
        public Func<double, bool, double> Fit;
    }

    public sealed class Neighbour { public string House; public Calling Calling; public string[] Needs; }

    public static class Callings
    {
        static Calling C(string name, string gives, double apart, string[] needs, string[] signs, Func<double, bool, double> fit = null)
            => new Calling { Name = name, Gives = gives, Apart = apart, Needs = needs, Signs = signs, Fit = fit ?? ((a, alone) => 1) };

        public static readonly Calling[] All =
        {
            C("healer", "medicine", 170, new[] { "honey", "cloth", "herbs" }, new[] { "drying herbs under the eave", "stone mortar", "bench by the door for the sick" }),
            C("teacher", "lessons", 190, new[] { "oil", "bread", "firewood" }, new[] { "low wall worn by sitting", "slate leaning by the door", "staff on two pegs" }),
            C("baker", "bread", 130, new[] { "grain", "firewood" }, new[] { "domed clay oven", "stacked faggots", "flour-pale step" }),
            C("toolmaker", "tools", 170, new[] { "charcoal", "timber" }, new[] { "open-sided forge under a lean-to", "anvil stone", "quenching trough" }, (a, alone) => alone ? 1.2 : 0.8),
            C("farmer", "grain", 55, new[] { "tools", "baskets" }, new[] { "hay rack", "ridged plot", "wooden rake and fork" }, (a, alone) => a > 120 ? 1.3 : 1),
            C("gardener", "herbs", 75, new[] { "tools", "jars" }, new[] { "beans on poles", "herb beds edged in stone", "water butt" }),
            C("fisher", "fish", 65, new[] { "nets", "baskets" }, new[] { "nets on a rail", "split fish drying", "oars against the wall" }),
            C("netmaker", "nets", 150, new[] { "flax", "oil" }, new[] { "net half made on a frame", "coils of cord", "floats on a string" }),
            C("weaver", "cloth", 140, new[] { "wool", "herbs" }, new[] { "loom by the wide window", "dyed skeins drying", "stained tubs" }),
            C("beekeeper", "honey", 180, new[] { "jars", "baskets" }, new[] { "straw hives in wall niches", "flowering bank", "smoke pot" }, (a, alone) => alone ? 1.3 : 0.6),
            C("potter", "jars", 170, new[] { "firewood", "tools" }, new[] { "small kiln", "seconds stacked by the wall", "clay pit under wet cloth" }, (a, alone) => alone ? 1.2 : 0.8),
            C("woodward", "firewood", 110, new[] { "tools", "bread" }, new[] { "long stack under a turf ridge", "chopping block", "charcoal clamp gone cold" }),
            C("carpenter", "timber", 150, new[] { "tools", "oil" }, new[] { "saw pit", "boards seasoning on bearers", "half-shaped boat rib" }),
            C("herder", "wool", 120, new[] { "medicine", "cloth" }, new[] { "wattle fold", "fleece over a wall", "crook by the door" }),
            C("basketmaker", "baskets", 140, new[] { "tools", "fish" }, new[] { "withies soaking in a trough", "baskets in a row", "peeled bark in a heap" }),
            C("oil presser", "oil", 200, new[] { "jars", "timber" }, new[] { "press beam and stone", "dark stained flags", "tall jars in the shade" }, (a, alone) => a > 120 ? 1.3 : 0.9),
            C("flax grower", "flax", 170, new[] { "tools", "lessons" }, new[] { "blue flax plot", "stooks tied to dry", "retting pool" }),
            C("charcoal burner", "charcoal", 220, new[] { "bread", "medicine" }, new[] { "blackened yard", "sacks under a hide", "turf clamp" }, (a, alone) => alone ? 1.2 : 0.7),
            C("trader", "news", 210, new[] { "cloth", "jars", "honey" }, new[] { "shutter that folds down as a counter", "balance scale", "handcart" }, (a, alone) => a > 90 ? 1.2 : 0.9),
        };

        /// The least distance between two called houses, metres.
        public const double Between = 30;
        static readonly HashSet<string> First = new HashSet<string> { "medicine", "lessons", "bread", "tools", "fish", "grain" };

        /// The houses that have a calling, and what each is short of now, by building id. A house not listed is just a home.
        /// The player's own has none: that is theirs to find.
        public static Dictionary<string, Neighbour> For(World world, string homeId = null)
        {
            var houses = new List<(Building b, V2 at, double area, double d)>(); V2 centre = new V2(0, 0);
            foreach (var b in world.Buildings) if (b.Id == homeId) centre = Geo.Centroid(b.Ring);
            foreach (var b in world.Buildings) if (!b.Small && b.Role == "house" && b.Id != homeId) { var c = Geo.Centroid(b.Ring); houses.Add((b, c, Math.Abs(Geo.Area(b.Ring)), (c - centre).Len)); }
            houses.Sort((x, y) => x.d != y.d ? x.d.CompareTo(y.d) : string.CompareOrdinal(x.b.Id, y.b.Id));
            var stands = new List<V2>[All.Length]; for (int k = 0; k < stands.Length; k++) stands[k] = new List<V2>();
            var res = new Dictionary<string, Neighbour>();
            foreach (var h in houses)
            {
                if (h.d < 12) continue; bool close = false; foreach (var list in stands) foreach (var q in list) if ((q - h.at).Len < Between) close = true; if (close) continue;
                var r = Rng.For(h.b.Id, 0, "calling"); int pick = 0; double best = -1;
                for (int k = 0; k < All.Length; k++)
                {
                    double near = 400; foreach (var q in stands[k]) near = Math.Min(near, (q - h.at).Len);
                    double s = Math.Min(near / All[k].Apart, 3) * All[k].Fit(h.area, h.b.Row == null) * (0.85 + 0.3 * r.Range(0, 1)) * (stands[k].Count == 0 && First.Contains(All[k].Gives) ? 2 : 1); if (s > best) { best = s; pick = k; }
                }
                stands[pick].Add(h.at); var c = All[pick];
                // short of one or two of the things they always need, never all of them at once
                var needs = new List<string>(c.Needs); int keep = r.Chance(0.35) ? 2 : 1; while (needs.Count > keep) needs.RemoveAt(r.Int(needs.Count));
                res[h.b.Id] = new Neighbour { House = h.b.Id, Calling = c, Needs = needs.ToArray() };
            }
            return res;
        }
    }
}
