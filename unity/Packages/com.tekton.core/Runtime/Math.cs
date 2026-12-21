// Small vector types and plan geometry in double precision, plan metres x east, y north.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public readonly struct V2
    {
        public readonly double X, Y;
        public V2(double x, double y) { X = x; Y = y; }
        public static V2 operator +(V2 a, V2 b) => new V2(a.X + b.X, a.Y + b.Y);
        public static V2 operator -(V2 a, V2 b) => new V2(a.X - b.X, a.Y - b.Y);
        public static V2 operator *(V2 a, double k) => new V2(a.X * k, a.Y * k);
        public double Len => Math.Sqrt(X * X + Y * Y);
        public V2 Norm { get { var l = Len; return l > 1e-12 ? new V2(X / l, Y / l) : new V2(0, 0); } }
        /// Left-hand perpendicular (90° counter-clockwise).
        public V2 Perp => new V2(-Y, X);
        public static double Dot(V2 a, V2 b) => a.X * b.X + a.Y * b.Y;
        public static double Cross(V2 a, V2 b) => a.X * b.Y - a.Y * b.X;
        public static V2 Lerp(V2 a, V2 b, double t) => new V2(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
        public override string ToString() => $"({X:0.##}, {Y:0.##})";
    }

    /// World-space vector for meshes: x east, y up, z north (Unity's axes).
    public readonly struct V3
    {
        public readonly double X, Y, Z;
        public V3(double x, double y, double z) { X = x; Y = y; Z = z; }
        public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static V3 operator *(V3 a, double k) => new V3(a.X * k, a.Y * k, a.Z * k);
        public static V3 Cross(V3 a, V3 b) => new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public static double Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public double Len => Math.Sqrt(X * X + Y * Y + Z * Z);
        public V3 Norm { get { var l = Len; return l > 1e-12 ? this * (1 / l) : new V3(0, 1, 0); } }
        /// From plan (x east, y north) at a height.
        public static V3 Plan(V2 p, double h) => new V3(p.X, h, p.Y);
    }

    public static class Geo
    {
        public static double Area(IList<V2> r)
        {
            double a = 0;
            for (int i = 0; i < r.Count; i++) { var p = r[i]; var q = r[(i + 1) % r.Count]; a += p.X * q.Y - q.X * p.Y; }
            return a / 2;
        }
        /// The ring turned counter-clockwise (positive area).
        public static List<V2> Ccw(IList<V2> r) { var l = new List<V2>(r); if (Area(l) < 0) l.Reverse(); return l; }
        public static V2 Centroid(IList<V2> r) { double x = 0, y = 0; foreach (var p in r) { x += p.X; y += p.Y; } return new V2(x / r.Count, y / r.Count); }
        public static double SegDist(V2 p, V2 a, V2 b, out double t)
        {
            var d = b - a; double L = V2.Dot(d, d);
            t = L > 0 ? Math.Max(0, Math.Min(1, V2.Dot(p - a, d) / L)) : 0;
            return (p - (a + d * t)).Len;
        }
        public static double LineDist(V2 p, IList<V2> line, out int seg, out double t)
        {
            double best = 1e18; seg = 0; t = 0;
            for (int i = 1; i < line.Count; i++) { var d = SegDist(p, line[i - 1], line[i], out var tt); if (d < best) { best = d; seg = i - 1; t = tt; } }
            return best;
        }
        public static bool Inside(IList<V2> r, V2 p)
        {
            bool k = false;
            for (int i = 0, j = r.Count - 1; i < r.Count; j = i++)
                if ((r[i].Y > p.Y) != (r[j].Y > p.Y) && p.X < (r[j].X - r[i].X) * (p.Y - r[i].Y) / (r[j].Y - r[i].Y) + r[i].X) k = !k;
            return k;
        }
        public static double Length(IList<V2> line) { double s = 0; for (int i = 1; i < line.Count; i++) s += (line[i] - line[i - 1]).Len; return s; }
        /// Point and unit direction at distance s along a polyline.
        public static V2 At(IList<V2> line, double s, out V2 dir)
        {
            for (int i = 1; i < line.Count; i++)
            {
                var d = line[i] - line[i - 1]; var L = d.Len;
                if (s <= L || i == line.Count - 1) { dir = d.Norm; return line[i - 1] + dir * Math.Min(s, L); }
                s -= L;
            }
            dir = new V2(1, 0); return line[0];
        }
    }
}
