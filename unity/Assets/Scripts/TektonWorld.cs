// Builds the generated world as Unity meshes at run time: loads a world folder, runs Town.BuildSlice and turns
// each MeshBuilder part into chunk meshes (32-bit indices, the generator's normals, vertex colour = weights).
// Axes: core V3 is (east, up, north), which is Unity's left-handed (x, y, z) with no mirror, and the core's
// triangles are clockwise seen from the front, which is Unity's front face: positions and indices copy straight.
// Objects are one per ground tile and material with stable names ("tile_3_-2/wall"), so a tile can be rebuilt
// alone. One object per building or tree needs the core to tag triangles with a feature id (not there yet).
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

public class TektonWorld : MonoBehaviour
{
    public string worldDir = "../../samples/old-town";   // relative to the project folder, or absolute
    public ulong seed = 1;
    public float tile = 32f;
    public string weather = "charged";
    public Tekton.TownResult Town;
    public int Triangles, Objects;
    public Light Sun;

    // material -> scan A, anchor A (sRGB), metres A, scan B, anchor B, metres B, blend weight, tint weight, tint, value weight, wrap, cull off
    struct Look { public string a, b; public Color32 ca, cb, tint; public float sa, sb, wrap, tintAmt; public Vector3 blend, tintMask, value; public bool twoSided, sea; }
    static Color32 C(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);
    static readonly Vector3 R = new Vector3(1, 0, 0), G = new Vector3(0, 1, 0), B = new Vector3(0, 0, 1);
    static Look Flat(Color32 c, bool two = false, float wrap = 0) => new Look { ca = c, cb = c, sa = 2, sb = 2, twoSided = two, wrap = wrap };
    static readonly Dictionary<string, Look> Looks = new Dictionary<string, Look>
    {
        // lime render over rubble (R), ground stain (G)
        ["wall"] = new Look { a = "fab_cob_wall", ca = C(208, 196, 180), sa = 2.2f, b = "stone_wall", cb = C(160, 146, 124), sb = 1.6f, blend = R, tintMask = G, tint = C(150, 124, 96), tintAmt = 0.6f },
        // packed dust, stony verges (G)
        ["ground"] = new Look { a = "fab_dry_soil_ground", ca = C(184, 164, 140), sa = 3f, b = "rocks_ground_06", cb = C(150, 132, 108), sb = 2.6f, blend = G },
        ["roof"] = new Look { a = "mud_cracked", ca = C(168, 148, 124), sa = 4f, b = "mud_cracked", cb = C(150, 130, 108), sb = 6.3f, blend = R },
        ["timber"] = new Look { a = "wood_trunk_wall", ca = C(82, 67, 57), sa = 1.5f, b = "wood_trunk_wall", cb = C(82, 67, 57), sb = 1.5f },
        ["bark"] = new Look { a = "wood_trunk_wall", ca = C(96, 86, 74), sa = 1.5f, b = "wood_trunk_wall", cb = C(60, 52, 44), sb = 1.5f, blend = R },
        ["door"] = new Look { a = "weathered_plank", ca = C(92, 78, 66), sa = 1.5f, b = "weathered_plank", cb = C(92, 78, 66), sb = 1.5f },
        ["stone"] = new Look { a = "rock_boulder_dry", ca = C(172, 158, 136), sa = 1.2f, b = "rock_boulder_dry", cb = C(172, 158, 136), sb = 1.2f, tintMask = G, tint = C(176, 156, 132), tintAmt = 0.5f },
        ["ashlar"] = new Look { a = "medieval_blocks_05", ca = C(186, 170, 146), sa = 2f, b = "medieval_blocks_05", cb = C(186, 170, 146), sb = 2f },
        ["marble"] = new Look { a = "rock_boulder_dry", ca = C(214, 206, 192), sa = 3f, b = "rock_boulder_dry", cb = C(214, 206, 192), sb = 3f },
        ["band"] = new Look { a = "fab_cob_wall", ca = C(196, 180, 160), sa = 2f, b = "fab_cob_wall", cb = C(196, 180, 160), sb = 2f },
        ["tile"] = new Look { a = "mud_cracked", ca = C(168, 112, 84), sa = 3f, b = "mud_cracked", cb = C(168, 112, 84), sb = 3f },
        ["linen"] = new Look { a = "hessian_380", ca = C(205, 190, 165), sa = 0.6f, b = "hessian_380", cb = C(205, 190, 165), sb = 0.6f, twoSided = true, wrap = 0.6f },
        // the land beyond the map: dry ground, bedded rock (R), grey-green maquis (G)
        ["land"] = new Look { a = "dry_ground_01", ca = C(170, 150, 118), sa = 7f, b = "rock_face_03", cb = C(188, 174, 154), sb = 9f, blend = R, tintMask = G, tint = C(98, 106, 80), tintAmt = 1f },
        ["leaf"] = new Look { ca = C(96, 108, 78), cb = C(96, 108, 78), sa = 2, sb = 2, twoSided = true, wrap = 0.7f, value = R },
        ["grass"] = new Look { ca = C(182, 166, 118), cb = C(182, 166, 118), sa = 2, sb = 2, twoSided = true, wrap = 0.8f, value = R },
        ["reed"] = Flat(C(160, 150, 106), true, 0.7f),
        ["interior"] = Flat(C(34, 29, 25)), ["pottery"] = Flat(C(166, 108, 78)), ["basket"] = Flat(C(150, 122, 84)),
        ["paintblue"] = Flat(C(72, 108, 142)), ["paintochre"] = Flat(C(190, 150, 84)), ["paintred"] = Flat(C(146, 62, 48)),
        ["cloud"] = Flat(C(236, 236, 232)),
        ["sea"] = new Look { ca = C(40, 96, 150), cb = C(40, 96, 150), sa = 2, sb = 2, sea = true },
    };

    void Start() { if (transform.childCount == 0) Build(); }

    public string ResolveWorldDir()
    {
        var env = System.Environment.GetEnvironmentVariable("TEKTON_WORLD");
        if (!string.IsNullOrEmpty(env)) return env;
        if (Path.IsPathRooted(worldDir)) return worldDir;
        // the project sits at unity/ in the repo, or two folders deeper in a private copy: walk up to find the sample
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..")), rel = worldDir.Replace("../", "");
        for (int up = 0; up < 4; up++) { var d = Path.Combine(root, rel); if (Directory.Exists(d)) return d; root = Path.GetFullPath(Path.Combine(root, "..")); }
        return Path.GetFullPath(Path.Combine(Application.dataPath, "..", worldDir));
    }

    public void Build()
    {
        var t0 = System.Diagnostics.Stopwatch.StartNew();
        var world = Tekton.World.Load(ResolveWorldDir());
        var plan = new Tekton.Plan(world);
        var slice = Tekton.Slice.Pick(plan);
        Town = Tekton.Town.BuildSlice(plan, slice, seed);
        var o = Town.Origin; Triangles = 0; Objects = 0;
        var shader = Shader.Find("Tekton/Surface");
        var tiles = new Dictionary<string, Transform>();
        foreach (var kv in Town.Mesh.Parts)
        {
            var part = kv.Value; if (part.Tri.Count == 0) continue;
            if (kv.Key == "sea" && part.P.Count == 4) part = SeaGrid(part, o);
            var mat = MakeMaterial(kv.Key, shader);
            // bin triangles by the ground tile under their centroid; far land and sea go in 1 km tiles
            var bins = new Dictionary<(int, int, int), Bin>(); int turned = 0;
            for (int t = 0; t < part.Tri.Count; t += 3)
            {
                int ia = part.Tri[t], ib = part.Tri[t + 1], ic = part.Tri[t + 2];
                // Unity culls back faces (Blender did not): a triangle wound against its own normals is turned round
                var gn = Tekton.V3.Cross(part.P[ib] - part.P[ia], part.P[ic] - part.P[ia]);
                if (Tekton.V3.Dot(gn, part.N[ia] + part.N[ib] + part.N[ic]) < 0) { int sw = ib; ib = ic; ic = sw; turned++; }
                double cx = (part.P[ia].X + part.P[ib].X + part.P[ic].X) / 3 - o.X, cz = (part.P[ia].Z + part.P[ib].Z + part.P[ic].Z) / 3 - o.Z;
                bool far = System.Math.Abs(cx) > 256 || System.Math.Abs(cz) > 256; double size = far ? 1024 : tile;
                var key = (far ? 1 : 0, (int)System.Math.Floor(cx / size), (int)System.Math.Floor(cz / size));
                if (!bins.TryGetValue(key, out var bin)) bins[key] = bin = new Bin();
                bin.Add(part, ia, o); bin.Add(part, ib, o); bin.Add(part, ic, o);
            }
            if (turned > 0) Debug.Log($"Tekton: {kv.Key}: {turned} of {part.Tri.Count / 3} triangles were wound against their normals and were turned");
            foreach (var b in bins)
            {
                string tileName = (b.Key.Item1 == 1 ? "far_" : "tile_") + b.Key.Item2 + "_" + b.Key.Item3;
                if (!tiles.TryGetValue(tileName, out var parent)) { parent = new GameObject(tileName).transform; parent.SetParent(transform, false); tiles[tileName] = parent; }
                var go = new GameObject(kv.Key); go.transform.SetParent(parent, false);
                var mesh = new Mesh { name = tileName + "/" + kv.Key, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(b.Value.P); mesh.SetNormals(b.Value.N); mesh.SetColors(b.Value.C); mesh.SetUVs(0, b.Value.UV);
                mesh.SetTriangles(b.Value.I, 0, true);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
                mr.shadowCastingMode = kv.Key == "sea" || kv.Key == "cloud" ? ShadowCastingMode.Off : mat.GetFloat("_Cull") < 1 ? ShadowCastingMode.TwoSided : ShadowCastingMode.On;
                Triangles += b.Value.I.Count / 3; Objects++;
            }
        }
        if (Sun == null)
        {
            var sg = new GameObject("Sun"); sg.transform.SetParent(transform, false);
            Sun = sg.AddComponent<Light>(); Sun.type = LightType.Directional; Sun.shadows = LightShadows.Soft;
        }
        Tekton.Camera first = Town.Cameras.Find(c => c.Name == "market") ?? Town.Cameras[0];
        TektonWeather.Apply(weather, Sun, Local(first.At), Local(first.Look), new Vector2((float)Town.SunPlanDir.X, (float)Town.SunPlanDir.Y));
        Debug.Log($"Tekton: {Town.Houses} buildings, {Triangles} triangles in {Objects} objects, {Town.Mesh.Parts.Count} materials, built in {t0.ElapsedMilliseconds} ms");
    }

    public Vector3 Local(Tekton.V3 p) { var o = Town.Origin; return new Vector3((float)(p.X - o.X), (float)(p.Y - o.Y), (float)(p.Z - o.Z)); }
    /// Ground height (metres above the slice origin) under a local position.
    public float GroundAt(Vector3 p) { var o = Town.Origin; return (float)(Town.Ground(new Tekton.V2(p.x + o.X, p.z + o.Z)) - o.Y); }

    /// The core gives the sea as one quad 120 km across; a quad that large loses depth precision and cuts through the
    /// low shore. The same plane as a grid that is fine near the town and coarse far out.
    static Tekton.Part SeaGrid(Tekton.Part quad, Tekton.V3 o)
    {
        var s = new Tekton.Part(); double y = quad.P[0].Y; var w = quad.W[0];
        var r = new List<double>(); double big = System.Math.Abs(quad.P[0].X - o.X);
        for (double d = 64; d < big; d *= 2) r.Add(d); r.Add(big);
        var line = new List<double>(); for (int i = r.Count - 1; i >= 0; i--) line.Add(-r[i]); line.Add(0); line.AddRange(r);
        int n = line.Count;
        for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { s.P.Add(new Tekton.V3(o.X + line[i], y, o.Z + line[j])); s.N.Add(new Tekton.V3(0, 1, 0)); s.UV.Add(new Tekton.V2(line[i], line[j])); s.W.Add(w); }
        for (int j = 0; j + 1 < n; j++) for (int i = 0; i + 1 < n; i++)
            { int q = j * n + i; s.Tri.Add(q); s.Tri.Add(q + n); s.Tri.Add(q + n + 1); s.Tri.Add(q); s.Tri.Add(q + n + 1); s.Tri.Add(q + 1); }
        return s;
    }

    sealed class Bin
    {
        public readonly List<Vector3> P = new List<Vector3>(), N = new List<Vector3>(); public readonly List<Color> C = new List<Color>();
        public readonly List<Vector2> UV = new List<Vector2>(); public readonly List<int> I = new List<int>();
        readonly Dictionary<int, int> map = new Dictionary<int, int>();
        public void Add(Tekton.Part part, int i, Tekton.V3 o)
        {
            if (!map.TryGetValue(i, out int j))
            {
                j = P.Count; map[i] = j; var p = part.P[i]; var n = part.N[i]; var w = part.W[i]; var uv = part.UV[i];
                P.Add(new Vector3((float)(p.X - o.X), (float)(p.Y - o.Y), (float)(p.Z - o.Z))); N.Add(new Vector3((float)n.X, (float)n.Y, (float)n.Z));
                C.Add(new Color((float)w.X, (float)w.Y, (float)w.Z, 1)); UV.Add(new Vector2((float)uv.X, (float)uv.Y));
            }
            I.Add(j);
        }
    }

    static Material MakeMaterial(string name, Shader shader)
    {
        if (!Looks.TryGetValue(name, out var l)) l = Flat(C(160, 150, 136));
        var m = new Material(shader) { name = name, enableInstancing = false };
        if (l.a != null) m.SetTexture("_TexA", Tex(l.a));
        if (l.b != null) m.SetTexture("_TexB", Tex(l.b));
        m.SetColor("_ColA", l.ca); m.SetColor("_ColB", l.cb);
        var tint = (Color)l.tint; tint.a = l.tintAmt; m.SetColor("_Tint", tint);
        m.SetFloat("_ScaleA", l.sa); m.SetFloat("_ScaleB", l.sb); m.SetVector("_BlendMask", l.blend); m.SetVector("_TintMask", l.tintMask);
        m.SetVector("_ValueMask", l.value); m.SetFloat("_Wrap", l.wrap); m.SetFloat("_Sea", l.sea ? 1 : 0); m.SetFloat("_Cull", l.twoSided ? 0 : 2);
        return m;
    }
    static Texture2D Tex(string n)
    {
        var t = Resources.Load<Texture2D>("TektonTex/" + n);
        if (t == null) Debug.LogWarning("Tekton: texture missing, flat colour used: " + n);
        return t;
    }
}
