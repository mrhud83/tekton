using System;
using System.Collections.Generic;
using System.IO;
using Tekton;

namespace Tekton.Tests
{
    /// The public Old Town sample, loaded once, and small made-up worlds on flat ground.
    public static class Fix
    {
        public static string Repo
        {
            get
            {
                var d = new DirectoryInfo(AppContext.BaseDirectory);
                while (d != null && !File.Exists(Path.Combine(d.FullName, "samples", "old-town", "world.json"))) d = d.Parent;
                if (d == null) throw new InvalidOperationException("samples/old-town not found above " + AppContext.BaseDirectory);
                return d.FullName;
            }
        }
        public static string OldTownDir => Path.Combine(Repo, "samples", "old-town");

        static readonly Lazy<World> world = new Lazy<World>(() => World.Load(OldTownDir));
        static readonly Lazy<Plan> plan = new Lazy<Plan>(() => new Plan(world.Value));
        static readonly Lazy<Slice> slice = new Lazy<Slice>(() => Slice.Pick(plan.Value));
        static readonly Lazy<TownResult> town = new Lazy<TownResult>(() => Town.BuildSlice(plan.Value, slice.Value, 1));
        public static World OldTown => world.Value;
        public static Plan OldTownPlan => plan.Value;
        public static Slice OldTownSlice => slice.Value;
        public static TownResult OldTownSeed1 => town.Value;

        public static byte[] Obj(TownResult t)
        {
            var f = Path.Combine(Path.GetTempPath(), "tekton-test-" + Guid.NewGuid().ToString("N") + ".obj");
            try { t.Mesh.WriteObj(f, t.Origin); return File.ReadAllBytes(f); } finally { File.Delete(f); }
        }
        public static byte[] Obj(MeshBuilder mb)
        {
            var f = Path.Combine(Path.GetTempPath(), "tekton-test-" + Guid.NewGuid().ToString("N") + ".obj");
            try { mb.WriteObj(f, new V3(0, 0, 0)); return File.ReadAllBytes(f); } finally { File.Delete(f); }
        }

        public static List<V2> Rect(double x, double y, double w, double d) => new List<V2> { new V2(x, y), new V2(x + w, y), new V2(x + w, y + d), new V2(x, y + d) };

        public static World Flat(params Building[] buildings)
        {
            var w = new World { Half = 400, Chunk = 100 };
            w.Buildings.AddRange(buildings);
            return w;
        }
        public static Building B(string id, List<V2> ring, string role = "house", double h = 6) => new Building { Id = id, Role = role, Ring = Geo.Ccw(ring), Height = h, Tone = 0.5 };
        public static Street St(string id, double y, double width = 6, string kind = "road") => new Street { Id = id, Kind = kind, Width = width, Line = new List<V2> { new V2(-300, y), new V2(300, y) } };

        /// A terrace of `n` houses 6 m wide along the north side of a lane on y = 0.
        public static World Terrace(int n, double gap = 0)
        {
            var w = Flat();
            for (int i = 0; i < n; i++) w.Buildings.Add(B("t" + i, Rect(-n * 3 + i * (6 + gap), 4, 6, 9)));
            w.Streets.Add(St("lane", 0));
            return w;
        }
    }
}
