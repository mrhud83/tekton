// Which of the mapped houses stand. A map is cut square, and no village ends so: this says, for any place, how much
// village is there (1 in the thick middle, 0 where only fields, folds and paths are), from the lie of the land. The
// village lies long round the mountain's foot and out toward the shore and is narrow up the slope, with lobes along
// the lanes and bays between; it closes everywhere before the map's own edge. No house is moved and none is made:
// past the thick middle they thin out, small groups together by the lanes, then one here and one there.
// Everything that draws or counts houses asks here, so chart, sky and street agree. docs/ZOOM.md
using System;
using System.Collections.Generic;

namespace Tekton
{
    public sealed class Village
    {
        readonly World w; readonly Func<V2, double> height; readonly V2 mid, up, along; readonly double half, h0, sea, armA, armB, bend; readonly ulong seed;
        readonly Dictionary<(int, int), List<V2>> lanes = new Dictionary<(int, int), List<V2>>(); const double Cell = 24;

        /// <param name="middle">where the home's street is; the village is thickest about it</param>
        public Village(World world, Landscape land, ulong seed, V2 middle)
        {
            w = world; this.seed = seed; mid = middle; half = world.Half > 0 ? world.Half : 400;
            if (land != null) { height = land.HeightAt; sea = land.Sea; var pk = land.Peak; var d = new V2(pk.X - mid.X, pk.Z - mid.Y); up = d.Len > 1 ? d * (1 / d.Len) : new V2(0, 1); bend = Math.Max(700, Math.Min(2400, d.Len * 0.3)); }
            else { height = p => 0; sea = -1e9; up = new V2(0, 1); bend = 1200; }
            along = new V2(-up.Y, up.X); h0 = height(mid); armA = 0.80 + 0.20 * Hash(11, 0); armB = 0.80 + 0.20 * Hash(12, 0);
            foreach (var s in world.Streets) for (int i = 0; i + 1 < s.Line.Count; i++) { var a = s.Line[i]; var b = s.Line[i + 1]; int n = Math.Max(1, (int)((b - a).Len / 6)); for (int k = 0; k <= n; k++) { var p = V2.Lerp(a, b, k / (double)n); var key = ((int)Math.Floor(p.X / Cell), (int)Math.Floor(p.Y / Cell)); if (!lanes.TryGetValue(key, out var l)) lanes[key] = l = new List<V2>(); l.Add(p); } }
        }

        double Hash(long a, long b) { unchecked { ulong h = seed * 0x9E3779B97F4A7C15UL + (ulong)a * 0xBF58476D1CE4E5B9UL + (ulong)b * 0x94D049BB133111EBUL; h ^= h >> 31; h *= 0xD6E8FEB86659FD93UL; h ^= h >> 29; h *= 0xBF58476D1CE4E5B9UL; h ^= h >> 32; return (h >> 11) * (1.0 / 9007199254740992.0); } }
        /// A slow wandering value, -1 to 1, the same for the same place and seed.
        double Wander(V2 p, double size, int k)
        {
            double x = p.X / size + k * 37.1, y = p.Y / size - k * 19.7; long i = (long)Math.Floor(x), j = (long)Math.Floor(y); double fx = x - i, fy = y - j; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            double a = Hash(i * 7919 + k, j), b = Hash((i + 1) * 7919 + k, j), c = Hash(i * 7919 + k, j + 1), d = Hash((i + 1) * 7919 + k, j + 1); return ((a + (b - a) * fx) * (1 - fy) + (c + (d - c) * fx) * fy) * 2 - 1;
        }
        /// How far the nearest mapped lane is, up to 72 m.
        public double LaneAway(V2 p)
        {
            double best = 72; int ci = (int)Math.Floor(p.X / Cell), cj = (int)Math.Floor(p.Y / Cell);
            for (int a = -3; a <= 3; a++) for (int b = -3; b <= 3; b++) if (lanes.TryGetValue((ci + a, cj + b), out var l)) foreach (var q in l) { double d = (q - p).Len; if (d < best) best = d; }
            return best;
        }
        double Room(V2 dir) => (half - 34) / Math.Max(Math.Abs(dir.X), Math.Abs(dir.Y));      // how far the map goes that way from its middle

        /// How much village is here: 1 in the thick middle, falling to 0 at its uneven edge.
        public double Here(V2 p)
        {
            double hp = height(p); if (hp < sea + 1.0) return 0;
            var d = p - mid; double u = V2.Dot(d, along), v = V2.Dot(d, up) + u * u / (2 * bend);      // it bends round the mountain's foot as the contour does
            double a = 0.97 * (u > 0 ? Room(along) * armA : Room(along * -1) * armB), b = v > 0 ? 0.37 * Math.Min(Room(up), half) : 0.52 * Math.Min(Room(up * -1), half);
            double e = Math.Sqrt(u * u / (a * a) + v * v / (b * b));
            double dh = hp - h0; e += Math.Max(0, dh) / 26 * 0.20 + Math.Max(0, -dh - 6) / 60 * 0.2;      // houses do not climb
            e -= 0.27 * Wander(p, 170, 1) + 0.09 * Wander(p, 70, 2);                                      // lobes and bays
            double la = LaneAway(p); e -= 0.22 * Math.Max(0, 1 - la / 45) * (0.5 + 0.5 * Wander(p, 240, 3));       // it runs out along some lanes
            double here = Math.Max(0, Math.Min(1, (1 - e) / 0.40));
            double edge = half - 16 - Math.Max(Math.Abs(p.X), Math.Abs(p.Y)) - 14 * (Wander(p, 60, 4) + 1); return here * Math.Max(0, Math.Min(1, edge / 46));      // and is gone before the map's own edge
        }

        /// Whether this mapped house stands. Whole in the middle; then small groups by the lanes; then singles; then none.
        public bool Stands(Building b, bool home = false)
        {
            if (home) return true; var c = Geo.Centroid(b.Ring); double h = Here(c); if (h >= 0.97) return true; if (h <= 0.02) return false;
            var j = c + new V2(Wander(c, 90, 5), Wander(c, 90, 6)) * 22; double g = Hash((long)Math.Floor(j.X / 58) * 104729 + 5, (long)Math.Floor(j.Y / 58)), one = Hash((long)Rng.Hash(b.Id ?? "") & 0xFFFFFFF, 77);
            if (h > 0.5) return g < 0.42 + 1.4 * (h - 0.5) || one < 0.20;
            return LaneAway(c) < 26 && g < 0.08 + 0.70 * h || one < 0.34 * h;
        }
    }
}
