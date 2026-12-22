// `building <world dir> <id>`: one footprint's ring, edge kinds and where its geometry leaves the ring.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Tekton.Probe
{
    public static class Inspect
    {
        public static int Run(string dir, string id, ulong seed)
        {
            var world = World.Load(dir); var plan = new Plan(world);
            var b = world.Buildings.FirstOrDefault(x => x.Id == id);
            if (b == null) { Console.Error.WriteLine("no such building"); return 1; }
            var site = plan.Site(b);
            Console.WriteLine($"{b.Id} {b.Role} area {Math.Abs(Geo.Area(b.Ring)):0.0} m2, map eave {b.Height} m, small {b.Small}, ground {site.Ground:0.00}..{site.GroundHigh:0.00}");
            Console.WriteLine("ring: " + string.Join(" ", b.Ring.Select(p => $"{p.X:0.00},{p.Y:0.00}")));
            foreach (var e in site.Edges) Console.WriteLine($"  edge {e.Index}: {e.Length:0.00} m {e.Kind}{(e.Street != null ? " -> " + e.Street.Id + " gap " + e.StreetGap.ToString("0.0") : "")}");
            var mb = new MeshBuilder(); var res = House.Build(mb, plan, site, seed);
            Console.WriteLine($"floors {res.Floors}, floor {res.Floor:0.00}, eave {res.Eave:0.00}, doors {res.Doors.Count}, triangles {mb.Triangles}");
            foreach (var kv in mb.Parts)
            {
                double worst = 0; V3 at = default; int n = 0;
                foreach (var v in kv.Value.P) { var d = Checks.Outside(b.Ring, new V2(v.X, v.Z)); if (d > 0.3) n++; if (d > worst) { worst = d; at = v; } }
                if (worst > 0.3) Console.WriteLine($"  {kv.Key}: {n} vertices over 0.3 m outside, worst {worst:0.00} m at ({at.X:0.00}, {at.Z:0.00}) height {at.Y:0.00}");
            }
            return 0;
        }
    }
}
