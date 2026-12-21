// Repeatable randomness: every choice is drawn from hash(featureId, worldSeed, purpose, slot), so
// rebuilding one building leaves every other building identical, and a different world seed gives a
// different but equally valid town on the same map.
namespace Tekton
{
    public static class Purpose
    {
        public const string Structure = "structure", Wear = "wear", Yard = "yard", Vegetation = "vegetation", Props = "props";
    }

    public sealed class Rng
    {
        ulong s;
        public Rng(ulong seed) { s = seed == 0 ? 0x9E3779B97F4A7C15UL : seed; }
        public static ulong Hash(string text, ulong h = 1469598103934665603UL)
        {
            foreach (char c in text) { h ^= c; h *= 1099511628211UL; }
            // finalise (splitmix64)
            h ^= h >> 30; h *= 0xBF58476D1CE4E5B9UL; h ^= h >> 27; h *= 0x94D049BB133111EBUL; h ^= h >> 31;
            return h;
        }
        public static Rng For(string featureId, ulong worldSeed, string purpose, int slot = 0) => new Rng(Hash($"{featureId}|{worldSeed}|{purpose}|{slot}"));
        public ulong NextU()
        {
            s += 0x9E3779B97F4A7C15UL;
            ulong z = s;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
        /// 0 <= x < 1
        public double Next() => (NextU() >> 11) * (1.0 / 9007199254740992.0);
        public double Range(double a, double b) => a + (b - a) * Next();
        public int Int(int n) => (int)(Next() * n);
        public bool Chance(double p) => Next() < p;
    }
}
