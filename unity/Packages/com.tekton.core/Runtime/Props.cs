// Small modelled things: storage jar (lathe, with a real lip, neck and loop handles), basket, shade
// stall with a sagging hemmed canopy, buried road slabs and loose stones. All solid geometry; no
// cards. Sizes in metres.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public static class Props
    {
        public static void Jar(MeshBuilder mb, V3 at, double k, Rng r)
        {
            double H = 0.78 * k, fat = r.Range(0.95, 1.08);
            // outer profile foot -> belly -> shoulder -> neck -> lip, then the lip's inside down the neck
            var prof = new List<V2>
            {
                new V2(0.0, 0.0), new V2(0.085 * k, 0.0), new V2(0.095 * k, 0.03 * k), new V2(0.17 * k * fat, 0.14 * k),
                new V2(0.255 * k * fat, 0.32 * k), new V2(0.275 * k * fat, 0.43 * k), new V2(0.25 * k * fat, 0.56 * k),
                new V2(0.17 * k, 0.66 * k), new V2(0.115 * k, 0.71 * k), new V2(0.11 * k, 0.74 * k),
                new V2(0.145 * k, 0.755 * k), new V2(0.15 * k, H), new V2(0.125 * k, H + 0.006), new V2(0.1 * k, H - 0.03 * k),
                new V2(0.095 * k, H - 0.12 * k), new V2(0.0, H - 0.12 * k),
            };
            mb.Lathe(Mat.Pottery, at, prof, 28, r.Range(0, 6.28));
            // two loop handles from shoulder to neck, as bent bars
            double a0 = r.Range(0, Math.PI);
            for (int h = 0; h < 2; h++)
            {
                double a = a0 + h * Math.PI; var dir = new V3(Math.Cos(a), 0, Math.Sin(a));
                V3 prev = default; int segs = 7;
                for (int s = 0; s <= segs; s++)
                {
                    double t = (double)s / segs, ang = Math.PI * t;
                    double rad = 0.14 * k + Math.Sin(ang) * 0.075 * k, y = 0.71 * k - (1 - Math.Cos(ang)) * 0.06 * k;
                    var p = at + dir * rad + new V3(0, y - 0.0 * k, 0);
                    if (s > 0) Bar(mb, Mat.Pottery, prev, p, 0.016 * k);
                    prev = p;
                }
            }
        }

        public static void Basket(MeshBuilder mb, V3 at, double k, Rng r)
        {
            var prof = new List<V2>
            {
                new V2(0, 0), new V2(0.15 * k, 0), new V2(0.2 * k, 0.05 * k), new V2(0.22 * k, 0.2 * k), new V2(0.235 * k, 0.26 * k),
                new V2(0.245 * k, 0.28 * k), new V2(0.225 * k, 0.285 * k), new V2(0.2 * k, 0.22 * k), new V2(0.18 * k, 0.04 * k), new V2(0, 0.04 * k),
            };
            mb.Lathe(Mat.Basket, at, prof, 24, r.Range(0, 6.28));
        }

        /// Shade stall: four posts, a frame, a canopy that sags between the bars with a sewn hem,
        /// a plank table and two baskets. No goods (the stall is empty).
        public static void Stall(MeshBuilder mb, V3 at, V2 face, HeightField hf, Rng r)
        {
            var f = V3.Plan(face, 0).Norm; var side = V3.Cross(new V3(0, 1, 0), f).Norm; var up = new V3(0, 1, 0);
            double w = r.Range(2.4, 3.0), d = r.Range(1.6, 2.0), hFront = r.Range(2.05, 2.25), hBack = hFront + r.Range(0.15, 0.3);
            V3 G(double s, double t) { var p = at + side * s + f * t; return new V3(p.X, hf.At(new V2(p.X, p.Z)), p.Z); }
            var corners = new[] { (-w / 2, d / 2, hFront), (w / 2, d / 2, hFront), (w / 2, -d / 2, hBack), (-w / 2, -d / 2, hBack) };
            var tops = new V3[4];
            for (int i = 0; i < 4; i++)
            {
                var (s, t, h) = corners[i]; var g = G(s, t);
                var lean = side * r.Range(-0.03, 0.03) + f * r.Range(-0.03, 0.03);
                var top = g + up * h + lean; tops[i] = top;
                Bar(mb, Mat.Timber, g - up * 0.15, top + up * 0.08, 0.045);
            }
            // frame bars, lashed at the tops
            for (int i = 0; i < 4; i++) Bar(mb, Mat.Timber, tops[i], tops[(i + 1) % 4], 0.035);
            Bar(mb, Mat.Timber, (tops[0] + tops[3]) * 0.5 + up * 0.12, (tops[1] + tops[2]) * 0.5 + up * 0.12, 0.03);   // ridge
            // canopy: a grid that sags between front and back bars, thickness by two layers, hem at the front
            int nu = 14, nv = 9; double sag = r.Range(0.1, 0.16);
            var grid = new V3[nu + 1, nv + 1];
            for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++)
                {
                    double u = (double)i / nu, v = (double)j / nv;
                    var front = tops[0] + (tops[1] - tops[0]) * u; var back = tops[3] + (tops[2] - tops[3]) * u;
                    var p = front + (back - front) * v + up * 0.04;
                    double ridge = 1 - Math.Abs(v - 0.5) * 2;   // lifted over the ridge bar
                    double sagUV = Math.Sin(Math.PI * u) * (1 - ridge) * sag + Math.Sin(Math.PI * v * 2) * Math.Sin(Math.PI * u) * sag * 0.4 * (1 - ridge);
                    grid[i, j] = p + up * (ridge * 0.12 - sagUV);
                }
            for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++)
                {
                    House.QuadN(mb, Mat.Linen, grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1], up);
                    House.QuadN(mb, Mat.Linen, grid[i, j] - up * 0.006, grid[i + 1, j] - up * 0.006, grid[i + 1, j + 1] - up * 0.006, grid[i, j + 1] - up * 0.006, up * -1);
                }
            // the front valance: a hem that hangs and folds
            for (int i = 0; i < nu; i++)
            {
                var a = grid[i, 0]; var b = grid[i + 1, 0]; double fold = (i % 2 == 0 ? 1 : -1) * 0.025;
                var drop = 0.26 + Math.Sin(i * 1.7) * 0.02;
                House.QuadN(mb, Mat.Linen, a, b, b - up * drop + f * fold, a - up * drop - f * fold, f);
                House.QuadN(mb, Mat.Linen, a - f * 0.006, b - f * 0.006, b - up * drop + f * fold - f * 0.006, a - up * drop - f * fold - f * 0.006, f * -1);
            }
            // plank table on trestles, under the canopy, empty
            var tc = G(0, d * 0.12); double th = 0.78;
            mb.Box(Mat.Timber, tc + up * th, side, up, f, w * 0.4, 0.025, 0.4);
            foreach (var s in new[] { -w * 0.33, w * 0.33 })
            {
                var g = G(s, d * 0.12);
                Bar(mb, Mat.Timber, g + f * 0.3, g + up * th + f * 0.05, 0.03); Bar(mb, Mat.Timber, g - f * 0.3, g + up * th - f * 0.05, 0.03);
            }
            Basket(mb, G(-w * 0.2, -d * 0.25), 1.0, r);
            Basket(mb, G(w * 0.28, -d * 0.18), 0.85, r);
        }

        /// A flat, irregular stone slab buried so 2-5 cm show, its long side along the lane.
        public static void Slab(MeshBuilder mb, V3 at, V2 along, double len, double wid, Rng r)
        {
            int n = 7; var top = new List<V3>(); var bot = new List<V3>(); var up = new V3(0, 1, 0);
            var a = V3.Plan(along, 0); var p = V3.Plan(along.Perp, 0);
            double show = r.Range(0.015, 0.05), tilt = r.Range(-0.02, 0.02);
            for (int i = 0; i < n; i++)
            {
                double ang = 2 * Math.PI * (i + r.Range(-0.25, 0.25)) / n, rr = r.Range(0.8, 1.0);
                var q = a * (Math.Cos(ang) * len / 2 * rr) + p * (Math.Sin(ang) * wid / 2 * rr);
                top.Add(at + q + up * (show + tilt * Math.Cos(ang))); bot.Add(at + q * 0.9 + up * -0.12);
            }
            var c = at + up * (show + 0.008);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                // a slightly crowned top with a worn bevel
                House.QuadN(mb, Mat.Stone, top[i], top[j], c, c, up);
                House.QuadN(mb, Mat.Stone, bot[i], bot[j], top[j], top[i], ((top[i] + top[j]) * 0.5 - at - up * show).Norm);
            }
        }

        /// A lumpy loose stone, partly buried.
        public static void Stone(MeshBuilder mb, V3 at, double size, Rng r)
        {
            int nu = 8, nv = 5; var up = new V3(0, 1, 0);
            double sx = size * r.Range(0.8, 1.3), sz = size * r.Range(0.7, 1.1), sy = size * r.Range(0.45, 0.7);
            var pts = new V3[nu, nv + 1]; double rot = r.Range(0, 6.28);
            for (int i = 0; i < nu; i++) for (int j = 0; j <= nv; j++)
                {
                    double th = 2 * Math.PI * i / nu + rot, ph = Math.PI * j / nv - Math.PI / 2, k = r.Range(0.82, 1.08);
                    pts[i, j] = at + new V3(Math.Cos(th) * Math.Cos(ph) * sx * k, Math.Sin(ph) * sy * k - sy * 0.35, Math.Sin(th) * Math.Cos(ph) * sz * k);
                }
            for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++)
                {
                    int i2 = (i + 1) % nu; var mid = (pts[i, j] + pts[i2, j + 1]) * 0.5;
                    House.QuadN(mb, Mat.Stone, pts[i, j], pts[i2, j], pts[i2, j + 1], pts[i, j + 1], (mid - (at - new V3(0, sy * 0.35, 0))).Norm);
                }
        }

        /// A square-section bar between two points (posts, handles, rails).
        public static void Bar(MeshBuilder mb, string mat, V3 a, V3 b, double half)
        {
            var d = b - a; var L = d.Len; if (L < 1e-6) return; var ax = d * (1 / L);
            var any = Math.Abs(ax.Y) < 0.9 ? new V3(0, 1, 0) : new V3(1, 0, 0);
            var u = V3.Cross(ax, any).Norm; var v = V3.Cross(u, ax).Norm;
            mb.Box(mat, (a + b) * 0.5, u, ax, v, half, L / 2, half);
        }
    }
}
