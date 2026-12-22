// The world description written by tools/world (docs/WORLD-FORMAT.md), read into plain objects.
using System;
using System.Collections.Generic;
using System.IO;

namespace Tekton
{
    public sealed class Building
    {
        public string Id, Role = "house", Row, Use, Name;
        public List<V2> Ring;     // counter-clockwise
        public double Height, Tone;
        public bool Small;
    }
    public sealed class Street
    {
        public string Id, Kind, Tag, Name; public List<V2> Line;
        double width, mapWidth;
        /// The width to build: the map's, or less where the mapped walls stand closer than that (Plan narrows it, never widens it).
        public double Width { get => width; set { width = value; if (mapWidth == 0) mapWidth = value; } }
        /// The width the map tool gave the street from its class.
        public double MapWidth => mapWidth;
    }
    public sealed class Lot { public string Kind; public List<V2> Ring; }
    public sealed class Tree { public string Id; public V2 At; public double Size; public int Kind; }

    public sealed class HeightField
    {
        public int N; public double Step, Min, Q, Half; public double[] D;
        /// Ground height in metres above `Min` at a plan point (bilinear).
        public double At(V2 p)
        {
            if (D == null) return 0;
            double fx = (p.X + Half) / Step, fy = (p.Y + Half) / Step;
            int i = Math.Max(0, Math.Min(N - 2, (int)Math.Floor(fx))), j = Math.Max(0, Math.Min(N - 2, (int)Math.Floor(fy)));
            double u = Math.Max(0, Math.Min(1, fx - i)), v = Math.Max(0, Math.Min(1, fy - j));
            double a = D[j * N + i], b = D[j * N + i + 1], c = D[(j + 1) * N + i], d = D[(j + 1) * N + i + 1];
            return ((a * (1 - u) + b * u) * (1 - v) + (c * (1 - u) + d * u) * v) * Q;
        }
    }

    public sealed class World
    {
        public double Half, Chunk, Lat, Lng;
        public readonly List<Building> Buildings = new List<Building>();
        public readonly List<Street> Streets = new List<Street>();
        public readonly List<Lot> Lots = new List<Lot>();
        public readonly List<Tree> Trees = new List<Tree>();
        public HeightField Height = new HeightField();

        /// Reads a world folder (world.json, height.json, chunks/). Street pieces of one street are
        /// joined back into one line per id where their ends meet.
        public static World Load(string dir)
        {
            var w = new World();
            var m = Json.Obj(Json.Parse(File.ReadAllText(Path.Combine(dir, "world.json"))));
            w.Half = Json.Num(Json.Get(m, "half")); w.Chunk = Json.Num(Json.Get(m, "chunk"));
            var o = Json.Obj(Json.Get(m, "origin")); w.Lat = Json.Num(Json.Get(o, "lat")); w.Lng = Json.Num(Json.Get(o, "lng"));
            var hf = Path.Combine(dir, "height.json");
            if (File.Exists(hf))
            {
                var h = Json.Obj(Json.Parse(File.ReadAllText(hf)));
                var d = Json.Arr(Json.Get(h, "d"));
                w.Height = new HeightField { N = (int)Json.Num(Json.Get(h, "n")), Step = Json.Num(Json.Get(h, "step")), Min = Json.Num(Json.Get(h, "min")), Q = Json.Num(Json.Get(h, "q")), Half = w.Half, D = new double[d.Count] };
                for (int i = 0; i < d.Count; i++) w.Height.D[i] = Json.Num(d[i]);
            }
            var pieces = new Dictionary<string, List<Street>>();
            var items = new List<Dictionary<string, object>>();
            foreach (var r in Json.Arr(Json.Get(m, "regions"))) items.Add(Json.Obj(r));
            foreach (var c in Json.Arr(Json.Get(m, "chunks")))
            {
                var ch = Json.Obj(Json.Parse(File.ReadAllText(Path.Combine(dir, Json.Text(Json.Get(Json.Obj(c), "file"))))));
                foreach (var b in Json.Arr(Json.Get(ch, "buildings")))
                {
                    var d = Json.Obj(b);
                    w.Buildings.Add(new Building
                    {
                        Id = Json.Text(Json.Get(d, "id")), Ring = Geo.Ccw(Json.Ring(Json.Get(d, "ring"))), Height = Json.Num(Json.Get(d, "h")),
                        Tone = Json.Num(Json.Get(d, "tone")), Role = Json.Text(Json.Get(d, "role")) ?? "house", Row = Json.Text(Json.Get(d, "row")),
                        Use = Json.Text(Json.Get(d, "use")), Name = Json.Text(Json.Get(d, "name")), Small = Json.Get(d, "small") != null,
                    });
                }
                foreach (var s in Json.Arr(Json.Get(ch, "streets")))
                {
                    var d = Json.Obj(s);
                    var st = new Street { Id = Json.Text(Json.Get(d, "id")), Kind = Json.Text(Json.Get(d, "kind")), Tag = Json.Text(Json.Get(d, "tag")), Name = Json.Text(Json.Get(d, "name")), Width = Json.Num(Json.Get(d, "w")), Line = Json.Ring(Json.Get(d, "line")) };
                    if (!pieces.TryGetValue(st.Id, out var l)) pieces[st.Id] = l = new List<Street>();
                    l.Add(st);
                }
                foreach (var l in Json.Arr(Json.Get(ch, "lots"))) { var d = Json.Obj(l); w.Lots.Add(new Lot { Kind = Json.Text(Json.Get(d, "k")), Ring = Json.Ring(Json.Get(d, "ring")) }); }
                foreach (var t in Json.Arr(Json.Get(ch, "trees"))) { var a = Json.Arr(t); w.Trees.Add(new Tree { At = new V2(Json.Num(a[0]), Json.Num(a[1])), Size = Json.Num(a[2]), Kind = (int)Json.Num(a[3]), Id = a.Count > 4 ? Json.Text(a[4]) : null }); }
            }
            foreach (var d in items) if (Json.Text(Json.Get(d, "kind")) == "lots") w.Lots.Add(new Lot { Kind = Json.Text(Json.Get(d, "k")), Ring = Json.Ring(Json.Get(d, "ring")) });
            foreach (var kv in pieces) w.Streets.Add(Join(kv.Value));
            w.Streets.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            return w;
        }

        /// Pieces of one street (cut at chunk edges) joined end to end into one line.
        static Street Join(List<Street> parts)
        {
            var first = parts[0];
            var line = new List<V2>(first.Line);
            var left = new List<List<V2>>(); for (int i = 1; i < parts.Count; i++) left.Add(parts[i].Line);
            bool grew = true;
            while (left.Count > 0 && grew)
            {
                grew = false;
                for (int i = 0; i < left.Count; i++)
                {
                    var p = left[i];
                    if ((p[0] - line[line.Count - 1]).Len < 0.05) { line.AddRange(p.GetRange(1, p.Count - 1)); }
                    else if ((p[p.Count - 1] - line[0]).Len < 0.05) { var n = new List<V2>(p); n.AddRange(line.GetRange(1, line.Count - 1)); line = n; }
                    else continue;
                    left.RemoveAt(i); grew = true; break;
                }
            }
            return new Street { Id = first.Id, Kind = first.Kind, Tag = first.Tag, Name = first.Name, Width = first.Width, Line = line };
        }
    }
}
