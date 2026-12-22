// `house-sweep <world dir>`: House.Build on every footprint of a world, alone, with the checks.
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Tekton.Probe
{
    public static class HouseSweep
    {
        public static int Run(string dir, ulong seed)
        {
            var world = World.Load(dir); var plan = new Plan(world); var sw = Stopwatch.StartNew();
            int n = 0, err = 0, nan = 0, none = 0, wallOut = 0, partsOut = 0, roofBad = 0, doorHigh = 0, noDoor = 0, streetIn = 0, concave = 0, concaveOut = 0, big = 0; long tris = 0; double worst = 0; string worstId = null;
            var notes = new List<string>();
            foreach (var b in world.Buildings)
            {
                var r = Checks.Building(plan, b, seed); n++;
                if (r.Error != null) { err++; if (notes.Count < 10) notes.Add($"{b.Id} {b.Role} {r.Area:0} m2: {r.Error}"); continue; }
                bool cc = !Convex(b.Ring); if (cc) concave++;
                tris += r.Triangles; if (r.Mesh.NaN > 0) nan++; if (r.Triangles == 0) none++;
                if (r.WallOut > 0.35) { wallOut++; if (cc) concaveOut++; }
                if (r.WallOut > worst) { worst = r.WallOut; worstId = b.Id; }
                if (r.AllOut > 2.3) partsOut++;
                if (!r.RoofOk) roofBad++;
                if (r.DoorDrop > 0.9) doorHigh++;
                if (r.Fronts == 0 && r.Doors == 0) noDoor++;
                if (r.StreetIn > 1.0) streetIn++;
                if (r.Area > 400) big++;
            }
            int unpaired = Checks.UnpairedParty(plan, world.Buildings, out int parties);
            Console.WriteLine($"{System.IO.Path.GetFileName(dir.TrimEnd('/'))}: {n} footprints ({concave} concave, {big} over 400 m2), {tris} triangles, {sw.Elapsed.TotalSeconds:0.0} s; exceptions {err}, NaN {nan}, no geometry {none}; wall >0.35 m outside {wallOut} ({concaveOut} of them concave; worst {worst:0.00} m {worstId}), parts >2.3 m outside {partsOut}, roof not covering once {roofBad}, door sill >0.9 m above the lane {doorHigh}, no front and no door {noDoor}, street >1 m inside {streetIn}; party edges {parties}, one-sided {unpaired}");
            foreach (var s in notes) Console.WriteLine("  " + s);
            return err + nan > 0 ? 3 : 0;
        }

        static bool Convex(List<V2> r)
        {
            for (int i = 0; i < r.Count; i++)
            {
                var a = r[i]; var b = r[(i + 1) % r.Count]; var c = r[(i + 2) % r.Count];
                if (V2.Cross(b - a, c - b) < -0.02 * (b - a).Len * (c - b).Len) return false;
            }
            return true;
        }
    }
}
