// A street is a humble lane, and no two stretches of it are alike. Each mapped street is cut into stretches of
// 15-25 m; each has its own surface, edge, track width and, sometimes, one particular thing. The choice comes
// only from the street's id, the seed and the stretch's number along the line, with the stretch before it in
// view, so it is the same in any build order. Two neighbouring stretches never share both surface and edge.
// The mapped line and width stay true: a stretch changes what the lane is made of, never where it runs.
//
// Built today (Ground.cs, Town.Meadow): width (1.5-3 m of worn track), mud (deep wet ruts and standing water),
// turf (the track half grown over), stone-set and bare-rock (flags and bedrock in the track), bank and ditch
// (ground form on one side), hedge (rank growth on one side). Chosen but not yet built: duckboard (drawn as mud),
// wattle (drawn as rank growth), tumbled-wall beyond what Dream.cs already builds, and the particular things.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public sealed class LaneStretch
    {
        public double S0, S1, Width; public string Surface, Edge, Thing; public int Side;   // Side: +1 left of the line, -1 right
    }

    public static class Lanes
    {
        public static readonly string[] Surfaces = { "mud", "stone-set", "turf", "duckboard", "bare-rock" };
        public static readonly string[] Edges = { "hedge", "tumbled-wall", "wattle", "bank", "ditch" };
        public static readonly string[] Things = { "trough", "leaning-post", "stile", "wood-stack" };

        public static List<LaneStretch> Of(Street st, ulong seed)
        {
            var list = new List<LaneStretch>(); double len = Geo.Length(st.Line), s = 0; int k = 0;
            var rl = Rng.For(st.Id, seed, "lane", 0);
            while (s < len - 1e-6)
            {
                double l = rl.Range(15, 25); if (len - s - l < 9) l = len - s;
                var r = Rng.For(st.Id, seed, "lane", 1 + k);
                int su = r.Int(Surfaces.Length), ed = r.Int(Edges.Length);
                if (list.Count > 0)
                {
                    var prev = list[list.Count - 1];
                    if (Surfaces[su] == prev.Surface) su = (su + 1 + r.Int(Surfaces.Length - 1)) % Surfaces.Length;   // the surface changes at every stretch
                    if (Surfaces[su] == prev.Surface && Edges[ed] == prev.Edge) ed = (ed + 1) % Edges.Length;
                }
                list.Add(new LaneStretch { S0 = s, S1 = s + l, Surface = Surfaces[su], Edge = Edges[ed], Width = r.Range(1.5, 3.0), Side = r.Chance(0.5) ? 1 : -1, Thing = r.Chance(0.45) ? Things[r.Int(Things.Length)] : null });
                s += l; k++;
            }
            return list;
        }
    }
}
