// `near`: the home slice as raw arrays for the zoom's street level (docs/ZOOM.md). tools/zoom/near.py reads them.
// near.bin holds, for each material, points (float32 east, up, north from the world's origin), normals (int8), UVs and
// weights (float32) and triangles (uint32), only what stands within --keep metres of the door. near.json says where each lies.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Tekton;

static class NearBake
{
    public static int Run(Plan plan, Slice slice, ulong seed, double keep, string outDir)
    {
        var ci = CultureInfo.InvariantCulture; Directory.CreateDirectory(outDir);
        Landscape.FallbackBoats = false; Town.ListTrees = true;
        var town = Town.BuildSlice(plan, slice, seed); Views.Home(town, plan, slice); Views.Clear(town, slice); Views.Trees(town, slice); Views.NearGround(town, slice);
        var door = slice.HomeFront; var rows = new List<string>(); long at = 0;
        using (var w = new BinaryWriter(new BufferedStream(File.Create(Path.Combine(outDir, "near.bin")), 1 << 20)))
            foreach (var kv in town.Mesh.Parts)
            {
                var p = kv.Value; var map = new int[p.P.Count]; var tri = new List<int>(); var use = new List<int>(); int all = p.Tri.Count / 3;
                for (int t = 0; t < p.Tri.Count; t += 3)
                {
                    var c = (p.P[p.Tri[t]] + p.P[p.Tri[t + 1]] + p.P[p.Tri[t + 2]]) * (1.0 / 3); if ((new V2(c.X, c.Z) - door).Len > keep) continue;
                    for (int k = 0; k < 3; k++) { int i = p.Tri[t + k]; if (map[i] == 0) { use.Add(i); map[i] = use.Count; } tri.Add(map[i] - 1); }
                }
                if (tri.Count > 0)
                {
                    foreach (var i in use) { w.Write((float)p.P[i].X); w.Write((float)p.P[i].Y); w.Write((float)p.P[i].Z); }
                    foreach (var i in use) { w.Write((float)p.N[i].X); w.Write((float)p.N[i].Y); w.Write((float)p.N[i].Z); }
                    foreach (var i in use) { w.Write((float)p.UV[i].X); w.Write((float)p.UV[i].Y); }
                    foreach (var i in use) { w.Write((float)p.W[i].X); w.Write((float)p.W[i].Y); w.Write((float)p.W[i].Z); }
                    foreach (var i in tri) w.Write(i);
                    rows.Add(string.Format(ci, "{{\"name\":\"{0}\",\"at\":{1},\"points\":{2},\"tris\":{3}}}", kv.Key, at, use.Count, tri.Count / 3)); at += use.Count * 44L + tri.Count * 4L;
                }
                Console.WriteLine($"{kv.Key,-14} {all,9} triangles, {tri.Count / 3,9} kept");
                p.P.Clear(); p.N.Clear(); p.UV.Clear(); p.W.Clear(); p.Tri.Clear(); p.P.TrimExcess(); p.N.TrimExcess(); p.UV.TrimExcess(); p.W.TrimExcess(); p.Tri.TrimExcess();
            }
        string P3(V3 v) => string.Format(ci, "[{0:0.###},{1:0.###},{2:0.###}]", v.X, v.Y, v.Z); string P2(V2 v) => string.Format(ci, "[{0:0.###},{1:0.###}]", v.X, v.Y);
        // the walking floor: heights on a half-metre square about the door
        int n = 257; double step = 0.5, h0 = (n - 1) * step / 2;
        using (var w = new BinaryWriter(File.Create(Path.Combine(outDir, "floor.bin")))) for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) w.Write((float)town.Ground(door + new V2(i * step - h0, h0 - j * step)));
        File.WriteAllText(Path.Combine(outDir, "near.json"), "{\n \"door\":" + P2(door) + ",\"out\":" + P2(slice.HomeOut) + ",\"street\":" + P2(slice.Dir) + ",\"peak\":" + P3(town.Peak) + ",\"sun\":" + P2(town.SunPlanDir) + string.Format(ci, ",\n \"floor\":{{\"n\":{0},\"step\":{1}}},\n", n, step)
            + " \"cameras\":[" + string.Join(",\n", town.Cameras.ConvertAll(c => $"{{\"name\":\"{c.Name}\",\"at\":{P3(c.At)},\"look\":{P3(c.Look)},\"fov\":{c.Fov.ToString(ci)}}}")) + "],\n"
            + " \"trees\":[" + string.Join(",\n", town.Trees.FindAll(q => (new V2(q.At.X, q.At.Z) - door).Len < keep).ConvertAll(q => $"{{\"kind\":\"{q.Kind}\",\"at\":{P3(q.At)},\"size\":{q.Size.ToString("0.##", ci)},\"yaw\":{q.Yaw.ToString("0.###", ci)}}}")) + "],\n"
            + " \"placed\":[" + string.Join(",\n", town.Placed.FindAll(q => (new V2(q.At.X, q.At.Z) - door).Len < keep).ConvertAll(q => $"{{\"kind\":\"{q.Kind}\",\"at\":{P3(q.At)},\"yaw\":{q.Yaw.ToString("0.###", ci)},\"scale\":{q.Scale.ToString("0.###", ci)}}}")) + "],\n"
            + " \"parts\":[" + string.Join(",\n", rows) + "]\n}\n");
        return 0;
    }
}
