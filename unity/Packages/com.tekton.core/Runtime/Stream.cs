// The streamed world (docs/STREAMING.md). The land is cut into 32 m chunks. For a viewer position
// WorldStream says which chunks are needed and at which ring (hero, near, middle, far, horizon), and
// builds any one chunk on its own. A chunk is a pure function of (world data, seed, change log, key):
// the same on any thread and in any order, and its edges meet its neighbours' exactly, because ground
// height, normals and weights are functions of world position only and both sides of an edge agree on
// that edge's step. Everything that happens to the world (break, burn, flood, grow, heal, transmute)
// is a Change in a saved log; a change rebuilds only the chunks it touches.
// Works with no map underneath as well: see WorldStream.Island.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Tekton
{
    public enum Ring { Hero = 0, Near = 1, Middle = 2, Far = 3, Horizon = 4 }
    public enum ChangeKind { Break, Burn, Flood, Grow, Heal, Transmute }

    /// One thing done to the world. Target is a stable piece id ("b:<building>", "b:<building>/w<edge>",
    /// "b:<building>/r<edge>", "t:<tree>", "g:<ix>,<iz>") or empty for "whatever lies in the circle".
    /// Strength is 0..1. Time is the game's own clock in ticks, never wall time.
    public sealed class Change
    {
        public string Target = "", Author = ""; public ChangeKind Kind; public V2 At; public double Radius, Strength; public long Time;
        /// Total order used wherever order could matter, so changes with one time stamp apply the same way however they arrived.
        public string Key => string.Format(CultureInfo.InvariantCulture, "{0:D20}\t{1}\t{2}\t{3:R}\t{4:R}\t{5:R}\t{6:R}\t{7}", Time, (int)Kind, Target, At.X, At.Y, Radius, Strength, Author);
    }

    public sealed class ChangeLog
    {
        readonly List<Change> items = new List<Change>();
        List<Change> live;
        public int Count => items.Count;
        public void Add(Change c) { items.Add(c); live = null; }

        /// Changes in force, in the total order. A Heal cancels every earlier change (strictly smaller
        /// time) whose place lies inside its circle; Heals themselves never reach a chunk.
        public List<Change> Live()
        {
            if (live != null) return live;
            var all = new List<Change>(items); all.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            var res = new List<Change>();
            foreach (var c in all)
            {
                if (c.Kind == ChangeKind.Heal) continue;
                bool healed = false;
                foreach (var h in all) if (h.Kind == ChangeKind.Heal && h.Time > c.Time && (h.At - c.At).Len <= h.Radius) { healed = true; break; }
                if (!healed) res.Add(c);
            }
            return live = res;
        }
        /// One change per line, tab separated, doubles written round-trip exact.
        public void Save(string file) { var s = new StringBuilder(); var all = new List<Change>(items); all.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key)); foreach (var c in all) s.Append(c.Key).Append('\n'); File.WriteAllText(file, s.ToString()); }
        public static ChangeLog Load(string file)
        {
            var log = new ChangeLog(); var ci = CultureInfo.InvariantCulture;
            foreach (var line in File.ReadAllLines(file))
            {
                var f = line.Split('\t'); if (f.Length < 8) continue;
                log.Add(new Change { Time = long.Parse(f[0], ci), Kind = (ChangeKind)int.Parse(f[1], ci), Target = f[2], At = new V2(double.Parse(f[3], ci), double.Parse(f[4], ci)), Radius = double.Parse(f[5], ci), Strength = double.Parse(f[6], ci), Author = f[7] });
            }
            return log;
        }
    }

    public readonly struct ChunkId : IEquatable<ChunkId>
    {
        public readonly int X, Z;
        public ChunkId(int x, int z) { X = x; Z = z; }
        public bool Equals(ChunkId o) => X == o.X && Z == o.Z;
        public override bool Equals(object o) => o is ChunkId c && Equals(c);
        public override int GetHashCode() => X * 73856093 ^ Z * 19349663;
        public override string ToString() => $"{X},{Z}";
    }

    /// What to build: the chunk, its ring, and the ring each edge is stitched to (the coarser of the
    /// two chunks that share it), in the order west, east, south, north.
    public readonly struct ChunkKey : IEquatable<ChunkKey>
    {
        public readonly ChunkId Id; public readonly Ring Ring, W, E, S, N;
        public ChunkKey(ChunkId id, Ring ring) : this(id, ring, ring, ring, ring, ring) { }
        public ChunkKey(ChunkId id, Ring ring, Ring w, Ring e, Ring s, Ring n) { Id = id; Ring = ring; W = w; E = e; S = s; N = n; }
        public bool Equals(ChunkKey o) => Id.Equals(o.Id) && Ring == o.Ring && W == o.W && E == o.E && S == o.S && N == o.N;
        public override bool Equals(object o) => o is ChunkKey k && Equals(k);
        public override int GetHashCode() => Id.GetHashCode() * 31 + (int)Ring + ((int)W << 3) + ((int)E << 6) + ((int)S << 9) + ((int)N << 12);
        public override string ToString() => $"{Id} {Ring} [{(int)W}{(int)E}{(int)S}{(int)N}]";
    }

    /// One placement of a repeated thing; the engine draws each kind with GPU instancing.
    public struct Instance { public V3 At; public double Yaw, Scale; public int Pick; }

    /// A run of triangles in one material that belongs to one stable piece.
    public struct Piece { public string Id, Mat; public int First, Count; }

    public sealed class Chunk
    {
        public ChunkKey Key;
        public MeshBuilder Mesh = new MeshBuilder();
        public readonly SortedDictionary<string, List<Instance>> Instances = new SortedDictionary<string, List<Instance>>(StringComparer.Ordinal);
        public readonly List<Piece> Pieces = new List<Piece>();
        public int Buildings, Fallbacks;
        public int Triangles => Mesh.Triangles;
        public int InstanceCount { get { int n = 0; foreach (var l in Instances.Values) n += l.Count; return n; } }
        internal List<Instance> Of(string kind) { if (!Instances.TryGetValue(kind, out var l)) Instances[kind] = l = new List<Instance>(); return l; }

        /// A fingerprint of every number in the chunk, for order and thread tests.
        public ulong Hash()
        {
            ulong h = 1469598103934665603UL;
            void D(double d) { h ^= (ulong)BitConverter.DoubleToInt64Bits(d); h *= 1099511628211UL; }
            void S(string s) { foreach (char c in s) { h ^= c; h *= 1099511628211UL; } }
            foreach (var kv in Mesh.Parts)
            {
                S(kv.Key); var p = kv.Value;
                for (int i = 0; i < p.P.Count; i++) { D(p.P[i].X); D(p.P[i].Y); D(p.P[i].Z); D(p.N[i].X); D(p.N[i].Y); D(p.N[i].Z); D(p.UV[i].X); D(p.UV[i].Y); D(p.W[i].X); D(p.W[i].Y); D(p.W[i].Z); }
                foreach (var t in p.Tri) D(t);
            }
            foreach (var kv in Instances) { S(kv.Key); foreach (var q in kv.Value) { D(q.At.X); D(q.At.Y); D(q.At.Z); D(q.Yaw); D(q.Scale); D(q.Pick); } }
            foreach (var q in Pieces) { S(q.Id); S(q.Mat); D(q.First); D(q.Count); }
            return h;
        }
    }

    public sealed class WorldStream
    {
        public const double Size = 32;          // chunk edge, metres
        public const double Hysteresis = 8;     // a chunk keeps its ring until the viewer is this far past the line
        /// Outer radius of each ring, metres from the viewer to the chunk's centre.
        public static readonly double[] Outer = { 40, 88, 184, 400, 800 };
        /// Ground cell of each ring, metres. Powers of two, so every lattice shares its points with the coarser ones.
        public static readonly double[] Cell = { 0.5, 1, 2, 4, 8 };
        /// Triangles a whole ring may hold (docs/STREAMING.md).
        public static readonly int[] RingBudget = { 500000, 350000, 250000, 200000, 100000 };

        public readonly Plan Plan; public readonly ulong Seed; public readonly ChangeLog Log;
        readonly Func<V2, double> baseHeight; readonly double half; readonly ValueNoise bunch, stony;
        readonly Dictionary<ChunkId, List<Building>> owned = new Dictionary<ChunkId, List<Building>>();
        readonly Dictionary<ChunkId, List<Tree>> trees = new Dictionary<ChunkId, List<Tree>>();
        readonly Dictionary<ChunkId, List<(V2 a, V2 b, double hw)>> lanes = new Dictionary<ChunkId, List<(V2, V2, double)>>();

        public WorldStream(Plan plan, ulong seed, ChangeLog log = null, Func<V2, double> height = null)
        {
            Plan = plan; Seed = seed; Log = log ?? new ChangeLog(); half = plan.World.Half;
            var hf = plan.World.Height; baseHeight = height ?? hf.At;
            bunch = new ValueNoise(seed ^ 0x6A55); stony = new ValueNoise(seed ^ 0x570E);
            // every lazy table is filled here, so builds on worker threads only read
            foreach (var b in plan.World.Buildings) { plan.Site(b); Add(owned, IdAt(Geo.Centroid(b.Ring)), b); }
            foreach (var l in owned.Values) l.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            foreach (var t in plan.World.Trees) Add(trees, IdAt(t.At), t);
            foreach (var st in plan.World.Streets)
                for (int i = 1; i < st.Line.Count; i++)
                {
                    V2 a = st.Line[i - 1], b = st.Line[i]; double hw = st.Width / 2, m = hw + 1;
                    for (int x = (int)Math.Floor((Math.Min(a.X, b.X) - m) / Size); x <= (int)Math.Floor((Math.Max(a.X, b.X) + m) / Size); x++)
                        for (int z = (int)Math.Floor((Math.Min(a.Y, b.Y) - m) / Size); z <= (int)Math.Floor((Math.Max(a.Y, b.Y) + m) / Size); z++)
                            Add(lanes, new ChunkId(x, z), (a, b, hw));
                }
        }
        static void Add<T>(Dictionary<ChunkId, List<T>> d, ChunkId id, T v) { if (!d.TryGetValue(id, out var l)) d[id] = l = new List<T>(); l.Add(v); }

        /// An island with no map beneath it: a noise dome that falls to the sea at `half` metres.
        public static WorldStream Island(ulong seed, double half = 600, ChangeLog log = null)
        {
            var n = new ValueNoise(seed ^ 0x15A1D);
            double H(V2 p)
            {
                double r = p.Len / half, dome = Math.Max(0, 1 - r * r);
                return 70 * dome * dome * (0.55 + 0.9 * n.At(p.X / 140 + 31.7, p.Y / 140 + 5.3)) + 5 * dome * n.At(p.X / 23, p.Y / 23);
            }
            return new WorldStream(new Plan(new World { Half = half, Chunk = 100 }), seed, log, H);
        }

        public static ChunkId IdAt(V2 p) => new ChunkId((int)Math.Floor(p.X / Size), (int)Math.Floor(p.Y / Size));
        public static V2 Centre(ChunkId id) => new V2((id.X + 0.5) * Size, (id.Z + 0.5) * Size);

        // ------------------------------------------------------------------ which chunks, which ring

        /// The ring for a chunk at distance d, given the ring it holds now (null if none). A held chunk
        /// keeps its ring until d is Hysteresis past either line, so a viewer pacing on a line swaps nothing.
        public static Ring? RingFor(double d, Ring? held)
        {
            if (held is Ring h)
            {
                double lo = h == Ring.Hero ? -1 : Outer[(int)h - 1] - Hysteresis, hi = Outer[(int)h] + Hysteresis;
                if (d >= lo && d < hi) return h;
            }
            for (int r = 0; r < Outer.Length; r++) if (d < Outer[r]) return (Ring)r;
            return null;
        }

        /// Every chunk the viewer needs, nearest first, each with the rings its edges stitch to.
        /// `held` is what is loaded now (chunk -> ring); pass null on the first call.
        public List<ChunkKey> Needed(V2 viewer, IReadOnlyDictionary<ChunkId, Ring> held = null)
        {
            var ring = new Dictionary<ChunkId, Ring>(); double reach = Outer[Outer.Length - 1] + Hysteresis;
            int lim = (int)Math.Ceiling(half / Size);
            for (int x = Math.Max(-lim, (int)Math.Floor((viewer.X - reach) / Size)); x <= Math.Min(lim - 1, (int)Math.Floor((viewer.X + reach) / Size)); x++)
                for (int z = Math.Max(-lim, (int)Math.Floor((viewer.Y - reach) / Size)); z <= Math.Min(lim - 1, (int)Math.Floor((viewer.Y + reach) / Size)); z++)
                {
                    var id = new ChunkId(x, z);
                    Ring? h = held != null && held.TryGetValue(id, out var hr) ? hr : (Ring?)null;
                    if (RingFor((Centre(id) - viewer).Len, h) is Ring r) ring[id] = r;
                }
            var res = new List<ChunkKey>(ring.Count);
            foreach (var kv in ring)
            {
                Ring Edge(int dx, int dz) => ring.TryGetValue(new ChunkId(kv.Key.X + dx, kv.Key.Z + dz), out var o) && o > kv.Value ? o : kv.Value;
                res.Add(new ChunkKey(kv.Key, kv.Value, Edge(-1, 0), Edge(1, 0), Edge(0, -1), Edge(0, 1)));
            }
            res.Sort((a, b) =>
            {
                int c = (Centre(a.Id) - viewer).Len.CompareTo((Centre(b.Id) - viewer).Len);
                return c != 0 ? c : a.Id.X != b.Id.X ? a.Id.X.CompareTo(b.Id.X) : a.Id.Z.CompareTo(b.Id.Z);
            });
            return res;
        }

        /// The chunks a change makes stale: those its circle reaches (ground, growth) and the one that owns its target.
        public List<ChunkId> Touched(Change c)
        {
            var res = new List<ChunkId>(); double r = c.Radius + 1;      // +1: normals look half a metre past the edge
            for (int x = (int)Math.Floor((c.At.X - r) / Size); x <= (int)Math.Floor((c.At.X + r) / Size); x++)
                for (int z = (int)Math.Floor((c.At.Y - r) / Size); z <= (int)Math.Floor((c.At.Y + r) / Size); z++) res.Add(new ChunkId(x, z));
            foreach (var kv in owned)
                foreach (var b in kv.Value) if (Hits(c, b) && !res.Contains(kv.Key)) res.Add(kv.Key);
            return res;
        }
        static bool Targets(Change c, string bid) => c.Target.Length > 0 && (c.Target == bid || c.Target.StartsWith(bid + "/", StringComparison.Ordinal));
        static bool Hits(Change c, Building b)
        {
            if (c.Target.Length > 0) return Targets(c, "b:" + b.Id);
            if (Geo.Inside(b.Ring, c.At)) return true;
            for (int i = 0; i < b.Ring.Count; i++) if (Geo.SegDist(c.At, b.Ring[i], b.Ring[(i + 1) % b.Ring.Count], out _) < c.Radius) return true;
            return false;
        }

        // ------------------------------------------------------------------ the ground as functions of place

        static double Sm(double x) { x = x < 0 ? 0 : x > 1 ? 1 : x; return x * x * (3 - 2 * x); }
        /// A crater: a bowl 0.35 radius deep at full strength, with a low thrown-up rim.
        static double Crater(Change c, V2 p)
        {
            double d = (p - c.At).Len / c.Radius; if (d >= 1.5) return 0;
            double bowl = d < 1 ? (1 - d * d) * (1 - d * d) : 0, rim = Math.Exp(-(d - 1) * (d - 1) / 0.03) * (d < 1.5 ? 1 : 0);
            return c.Strength * c.Radius * (-0.35 * bowl + 0.06 * rim);
        }
        double HeightWith(List<Change> near, V2 p)
        {
            double h = baseHeight(p);
            foreach (var c in near) if (c.Kind == ChangeKind.Break && c.Target.Length == 0) h += Crater(c, p);
            return h;
        }
        /// Finished ground height at a plan point, changes included.
        public double Height(V2 p) => HeightWith(Log.Live(), p);

        List<Change> ChangesNear(double x0, double z0, double x1, double z1, double margin)
        {
            var res = new List<Change>();
            foreach (var c in Log.Live())
            {
                double r = c.Radius * 1.5 + margin;
                if (c.At.X + r >= x0 && c.At.X - r <= x1 && c.At.Y + r >= z0 && c.At.Y - r <= z1) res.Add(c);
            }
            return res;
        }
        /// Ground weights: x worn track, y verge, z dust or ash; bare rock is what is left (1 - x - y).
        V3 Weights(List<Change> near, List<(V2 a, V2 b, double hw)> ln, V2 p)
        {
            double track = 0;
            if (ln != null) foreach (var s in ln) { double t = 1 - Sm((Geo.SegDist(p, s.a, s.b, out _) - s.hw + 0.6) / 1.0); if (t > track) track = t; }
            double rock = 0, ash = 0;
            foreach (var c in near)
            {
                if (c.Target.Length > 0) continue;
                double k = c.Strength * (1 - Sm(((p - c.At).Len / c.Radius - 0.6) / 0.5));
                if (c.Kind == ChangeKind.Break && k > rock) rock = k;
                if (c.Kind == ChangeKind.Burn && k > ash) ash = k;
            }
            return new V3(track * (1 - rock), (1 - track) * (1 - rock), Math.Max(ash, 0.25 * rock));
        }

        // ------------------------------------------------------------------ one chunk

        public Chunk Build(ChunkKey key)
        {
            var ch = new Chunk { Key = key };
            double x0 = key.Id.X * Size, z0 = key.Id.Z * Size;
            var near = ChangesNear(x0, z0, x0 + Size, z0 + Size, 1);
            lanes.TryGetValue(key.Id, out var ln);
            Ground(ch, key, near, ln);
            if (owned.TryGetValue(key.Id, out var bs)) foreach (var b in bs) Structure(ch, b, key.Ring);
            Growth(ch, key, near, ln);
            return ch;
        }

        void Ground(Chunk ch, ChunkKey key, List<Change> near, List<(V2 a, V2 b, double hw)> ln)
        {
            double cell = Cell[(int)key.Ring]; int n = (int)(Size / cell); long bx = (long)key.Id.X * n, bz = (long)key.Id.Z * n;
            var part = ch.Mesh.Of(Mat.Ground); int v0 = part.P.Count;
            // a sample at a lattice point: everything is a function of the point alone
            (double h, V3 nrm, V3 w) Sample(double x, double z)
            {
                var p = new V2(x, z); const double e = 0.5;
                double h = HeightWith(near, p);
                double dx = HeightWith(near, new V2(x + e, z)) - HeightWith(near, new V2(x - e, z)), dz = HeightWith(near, new V2(x, z + e)) - HeightWith(near, new V2(x, z - e));
                return (h, new V3(-dx, 2 * e, -dz).Norm, Weights(near, ln, p));
            }
            for (int j = 0; j <= n; j++) for (int i = 0; i <= n; i++)
                {
                    double x = (bx + i) * cell, z = (bz + j) * cell;
                    // on an edge stitched to a coarser ring, the point lies on the coarser lattice's line
                    // (corners are multiples of 32 m and so on every lattice already)
                    double step = cell; bool ew = i == 0 || i == n, sn = j == 0 || j == n, alongX = sn && !ew;
                    if (ew && !sn) step = Math.Max(cell, Cell[(int)(i == 0 ? key.W : key.E)]);
                    else if (alongX) step = Math.Max(cell, Cell[(int)(j == 0 ? key.S : key.N)]);
                    double t = alongX ? x : z, a = Math.Floor(t / step) * step;
                    (double h, V3 nrm, V3 w) s0;
                    if (step == cell || a == t) s0 = Sample(x, z);
                    else
                    {
                        var p = alongX ? Sample(a, z) : Sample(x, a); var q = alongX ? Sample(a + step, z) : Sample(x, a + step); double f = (t - a) / step;
                        s0 = (p.h + (q.h - p.h) * f, (p.nrm + (q.nrm - p.nrm) * f).Norm, p.w + (q.w - p.w) * f);
                    }
                    part.P.Add(new V3(x, s0.h, z)); part.N.Add(s0.nrm); part.UV.Add(new V2(x, z)); part.W.Add(s0.w);
                }
            int first = part.Tri.Count;
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
                {
                    int q = v0 + j * (n + 1) + i, r = q + n + 1;
                    part.Tri.Add(q); part.Tri.Add(r); part.Tri.Add(r + 1); part.Tri.Add(q); part.Tri.Add(r + 1); part.Tri.Add(q + 1);
                }
            ch.Pieces.Add(new Piece { Id = $"g:{key.Id}", Mat = Mat.Ground, First = first, Count = part.Tri.Count - first });
        }

        // ---- buildings: one mesh each, cut into pieces by wall run and roof bay, then broken where the log says

        void Structure(Chunk ch, Building b, Ring ring)
        {
            var site = Plan.Site(b); var mb = new MeshBuilder();
            try
            {
                if (ring <= Ring.Middle)
                {
                    var hp = ring == Ring.Hero ? null : new HouseParams { Stones = false, StoneDetail = 0, Cell = 1.0 };
                    if (Civic.Make(mb, Plan, site, Seed) == null) House.Build(mb, Plan, site, Seed, hp);
                    if (ring != Ring.Hero) mb = Simplify.Cluster(mb, ring == Ring.Near ? 0.3 : 1.4);
                }
                else
                {
                    if (!Civic.Far(mb, Plan, site, Seed)) House.Far(mb, Plan, site, Seed);
                    mb = Simplify.Cluster(mb, ring == Ring.Far ? 1.0 : 2.5);
                }
            }
            catch (Exception) { ch.Fallbacks++; mb = new MeshBuilder(); try { House.Far(mb, Plan, site, Seed); } catch (Exception) { mb = new MeshBuilder(); } }
            ch.Buildings++;

            string bid = "b:" + b.Id; var hits = new List<Change>();
            foreach (var c in Log.Live()) if (c.Kind == ChangeKind.Break && Hits(c, b)) hits.Add(c);
            var rubble = new List<(string key, V2 at)>();
            foreach (var kv in mb.Parts)
            {
                var src = kv.Value; int nt = src.Tri.Count / 3; if (nt == 0) continue;
                var piece = new int[nt]; var alive = new bool[nt]; int edges = b.Ring.Count;
                for (int t = 0; t < nt; t++)
                {
                    V3 p0 = src.P[src.Tri[3 * t]], p1 = src.P[src.Tri[3 * t + 1]], p2 = src.P[src.Tri[3 * t + 2]];
                    var c3 = (p0 + p1 + p2) * (1.0 / 3); var c2 = new V2(c3.X, c3.Z);
                    int e = 0; double best = 1e18;
                    for (int i = 0; i < edges; i++) { double d = Geo.SegDist(c2, b.Ring[i], b.Ring[(i + 1) % edges], out _); if (d < best) { best = d; e = i; } }
                    bool roof = V3.Cross(p1 - p0, p2 - p0).Norm.Y > 0.7 && c3.Y > site.Ground + 2;
                    piece[t] = roof ? edges + e : e; alive[t] = true;
                    string pid = bid + (roof ? "/r" : "/w") + e;
                    foreach (var c in hits)
                    {
                        double keep;       // height above the foot that survives here
                        if (c.Target.Length > 0)
                        {
                            if (c.Target != bid && c.Target != pid) continue;
                            // a ragged line: low where the wall gave way, a tooth left standing here and there
                            double rag = new ValueNoise(Rng.Hash(pid) ^ Seed).At(c3.X * 0.9 + c3.Z * 0.7, 0.5);
                            keep = (1 - c.Strength) * 3.2 + (0.15 + 1.5 * (1 - 0.6 * c.Strength)) * rag * rag;
                        }
                        else
                        {
                            double d = (c2 - c.At).Len / c.Radius; if (d >= 1) continue;
                            keep = 0.2 + 7 * d * d * (1.2 - c.Strength);
                        }
                        if (c3.Y > site.Ground + keep) { alive[t] = false; rubble.Add((pid + "|" + c.Key, c2)); break; }
                    }
                }
                // triangles grouped by piece, in their first order within a piece
                var dst = ch.Mesh.Of(kv.Key); int off = dst.P.Count;
                dst.P.AddRange(src.P); dst.N.AddRange(src.N); dst.UV.AddRange(src.UV); dst.W.AddRange(src.W);
                for (int q = 0; q < 2 * edges; q++)
                {
                    int first = dst.Tri.Count;
                    for (int t = 0; t < nt; t++) if (piece[t] == q && alive[t]) { dst.Tri.Add(src.Tri[3 * t] + off); dst.Tri.Add(src.Tri[3 * t + 1] + off); dst.Tri.Add(src.Tri[3 * t + 2] + off); }
                    if (dst.Tri.Count > first) ch.Pieces.Add(new Piece { Id = bid + (q >= edges ? "/r" + (q - edges) : "/w" + q), Mat = kv.Key, First = first, Count = dst.Tri.Count - first });
                }
            }
            // what fell lies where it fell: one stone for every few triangles lost, as instances
            if (rubble.Count > 0)
            {
                var list = ch.Of("rubble"); int every = Math.Max(1, rubble.Count / 160);
                for (int i = 0; i < rubble.Count; i += every)
                {
                    var r = Rng.For(rubble[i].key, Seed, Purpose.Wear, i); double a = r.Range(0, 2 * Math.PI), d = r.Range(0, 1.4);
                    var p = rubble[i].at + new V2(Math.Cos(a), Math.Sin(a)) * d;
                    list.Add(new Instance { At = new V3(p.X, Height(p), p.Y), Yaw = r.Range(0, 2 * Math.PI), Scale = r.Range(0.15, 0.55), Pick = r.Int(1000) });
                }
            }
        }

        // ---- growth and loose stone as instance lists: bunched by a slow noise, never on the track or in a house

        void Growth(Chunk ch, ChunkKey key, List<Change> near, List<(V2 a, V2 b, double hw)> ln)
        {
            if (trees.TryGetValue(key.Id, out var ts) && key.Ring <= Ring.Far)
                foreach (var t in ts)
                {
                    var r = Rng.For("t:" + (t.Id ?? string.Format(CultureInfo.InvariantCulture, "{0:0.0},{1:0.0}", t.At.X, t.At.Y)), Seed, Purpose.Vegetation);
                    ch.Of(key.Ring == Ring.Far ? "tree-far" : "tree").Add(new Instance { At = new V3(t.At.X, HeightWith(near, t.At), t.At.Y), Yaw = r.Range(0, 2 * Math.PI), Scale = Math.Max(3.5, Math.Min(6.5, t.Size * 0.75)), Pick = r.Int(1000) });
                }
            if (key.Ring > Ring.Near) return;
            double share = key.Ring == Ring.Hero ? 1 : 0.4; const double G = 4; int n = (int)(Size / G);
            var houses = new List<Building>(Plan.Near(Centre(key.Id), Size)); houses.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
                {
                    long ix = (long)key.Id.X * n + i, iz = (long)key.Id.Z * n + j; var c = new V2((ix + 0.5) * G, (iz + 0.5) * G);
                    var r = Rng.For($"g:{ix},{iz}", Seed, Purpose.Vegetation);
                    double grow = 0, bare = 0;
                    foreach (var q in near)
                    {
                        if (q.Target.Length > 0) continue;
                        double k = q.Strength * (1 - Sm(((c - q.At).Len / q.Radius - 0.7) / 0.4));
                        if (q.Kind == ChangeKind.Grow) grow = Math.Max(grow, k); else if (q.Kind == ChangeKind.Burn || q.Kind == ChangeKind.Break) bare = Math.Max(bare, k);
                    }
                    double m = Sm((bunch.At(c.X / 19, c.Y / 19) - 0.42) / 0.3);
                    int grass = (int)Math.Round((14 * m * m + 18 * grow) * (1 - bare)), stones = (int)Math.Round(5 * Sm((stony.At(c.X / 27, c.Y / 27) - 0.55) / 0.25));
                    // the nearer ring's list starts with the farther ring's, so a swap only adds or removes, never moves
                    Scatter(ch, "grass", (int)Math.Ceiling(grass * share), r, c, G, near, ln, houses, 0.6, 1.3);
                    Scatter(ch, "stone", (int)Math.Ceiling(stones * share), Rng.For($"g:{ix},{iz}", Seed, Purpose.Props), c, G, near, ln, houses, 0.12, 0.5);
                }
        }
        void Scatter(Chunk ch, string kind, int count, Rng r, V2 c, double g, List<Change> near, List<(V2 a, V2 b, double hw)> ln, List<Building> houses, double s0, double s1)
        {
            // a clump has a heart; pieces crowd round it
            var heart = c + new V2(r.Range(-0.3, 0.3), r.Range(-0.3, 0.3)) * g;
            for (int k = 0; k < count; k++)
            {
                double a = r.Range(0, 2 * Math.PI), d = g * 0.5 * r.Next() * r.Next(); double yaw = r.Range(0, 2 * Math.PI), sc = r.Range(s0, s1); int pick = r.Int(1000);
                var p = heart + new V2(Math.Cos(a), Math.Sin(a)) * d;
                if (Weights(near, ln, p).X > 0.3) continue;
                bool inside = false; foreach (var b in houses) if (Geo.Inside(b.Ring, p)) { inside = true; break; }
                if (inside) continue;
                ch.Of(kind).Add(new Instance { At = new V3(p.X, HeightWith(near, p), p.Y), Yaw = yaw, Scale = sc, Pick = pick });
            }
        }
    }
}
