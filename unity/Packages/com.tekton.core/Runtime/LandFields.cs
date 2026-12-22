// The open ground of the far mapped town: gardens, plots and copses between the mapped buildings and
// streets. Nothing is built: only ground cover and growth, and only where the map is empty.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public sealed partial class Landscape
    {
        float[] openD; int oN; const double OCell = 4; double oHalf;
        /// Metres from every mapped building and street, on a 4 m grid over the mapped extent.
        void MeasureOpen()
        {
            oHalf = Math.Min(rimMax + 20, 1400); oN = (int)(2 * oHalf / OCell) + 1; var d = new float[oN * oN]; for (int q = 0; q < d.Length; q++) d[q] = 1e6f;
            void Mark(V2 p, double rad)
            {
                int i0 = (int)Math.Floor((p.X - rad - c.X + oHalf) / OCell), i1 = (int)Math.Ceiling((p.X + rad - c.X + oHalf) / OCell), j0 = (int)Math.Floor((p.Y - rad - c.Y + oHalf) / OCell), j1 = (int)Math.Ceiling((p.Y + rad - c.Y + oHalf) / OCell);
                for (int j = Math.Max(0, j0); j <= Math.Min(oN - 1, j1); j++) for (int i = Math.Max(0, i0); i <= Math.Min(oN - 1, i1); i++) d[j * oN + i] = 0;
            }
            foreach (var b in plan.World.Buildings)
            {
                if ((b.Ring[0] - c).Len > oHalf * 1.5) continue;
                double x0 = 1e9, x1 = -1e9, y0 = 1e9, y1 = -1e9; foreach (var q in b.Ring) { x0 = Math.Min(x0, q.X); x1 = Math.Max(x1, q.X); y0 = Math.Min(y0, q.Y); y1 = Math.Max(y1, q.Y); }
                for (double y = y0; y <= y1 + OCell; y += OCell * 0.5) for (double x = x0; x <= x1 + OCell; x += OCell * 0.5) { var q = new V2(Math.Min(x, x1), Math.Min(y, y1)); if (Geo.Inside(b.Ring, q)) Mark(q, 1); }
                foreach (var q in b.Ring) Mark(q, 1);
            }
            foreach (var st in plan.World.Streets) for (int k = 0; k + 1 < st.Line.Count; k++)
                {
                    double len = (st.Line[k + 1] - st.Line[k]).Len; if ((st.Line[k] - c).Len > oHalf * 1.5 + len) continue;
                    for (double t = 0; t <= len; t += 2) Mark(V2.Lerp(st.Line[k], st.Line[k + 1], len < 1e-6 ? 0 : t / len), Math.Max(2, st.Width / 2 + 1));
                }
            // distance by two sweeps
            float a = (float)OCell, g = a * 1.414f;
            for (int j = 0; j < oN; j++) for (int i = 0; i < oN; i++) { int q = j * oN + i; if (i > 0) d[q] = Math.Min(d[q], d[q - 1] + a); if (j > 0) { d[q] = Math.Min(d[q], d[q - oN] + a); if (i > 0) d[q] = Math.Min(d[q], d[q - oN - 1] + g); if (i < oN - 1) d[q] = Math.Min(d[q], d[q - oN + 1] + g); } }
            for (int j = oN - 1; j >= 0; j--) for (int i = oN - 1; i >= 0; i--) { int q = j * oN + i; if (i < oN - 1) d[q] = Math.Min(d[q], d[q + 1] + a); if (j < oN - 1) { d[q] = Math.Min(d[q], d[q + oN] + a); if (i < oN - 1) d[q] = Math.Min(d[q], d[q + oN + 1] + g); if (i > 0) d[q] = Math.Min(d[q], d[q + oN - 1] + g); } }
            openD = d;
        }
        double Open(V2 p)
        {
            if (openD == null) return 1e6;
            double fx = (p.X - c.X + oHalf) / OCell, fy = (p.Y - c.Y + oHalf) / OCell; int i = (int)Math.Floor(fx), j = (int)Math.Floor(fy);
            if (i < 0 || j < 0 || i >= oN - 1 || j >= oN - 1) return 1e6;
            double u = fx - i, v = fy - j; int q = j * oN + i;
            return (openD[q] * (1 - u) + openD[q + 1] * u) * (1 - v) + (openD[q + oN] * (1 - u) + openD[q + oN + 1] * u) * v;
        }

        /// Copses in the far town's open ground: thickets with a few trees standing out of them, gathered
        /// where the map leaves room (well clear of every mapped wall and street), thick in some quarters and
        /// absent from others, so the roofs beyond the detailed slice stand among growth and not on a bare
        /// floor. Outside the detailed slice only; the slice itself is the town's and the ground's.
        void Copses(MeshBuilder mb)
        {
            var part = mb.Of("land"); var rs = Rng.For("copse", seed, Purpose.Vegetation); int trees = 0;
            double reach = Math.Min(rimMax, 900); int n = (int)(2 * reach / 17);
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
                {
                    var p = c + new V2(-reach + (i + rs.Next()) * 17, -reach + (j + rs.Next()) * 17);
                    double u = rs.Next(), size = rs.Range(0.9, 1.7), tone = rs.Next() * 0.6, turn = rs.Range(0, 6.28), v = rs.Next(); ulong shape = rs.NextU();
                    double dist = (p - c).Len; if (dist < R + 22 || dist > Rim(p - c) - 4) continue;
                    double open = Open(p); if (open < 6.5) continue;
                    double quarter = S(0.38, 0.62, 0.65 * nz.At(p.X / 150 + 71, p.Y / 150) + 0.35 * nz.At(p.X / 43, p.Y / 43 + 19));
                    if (u > quarter * S(6.5, 16, open) * 0.85) continue;
                    double h = Height(p); var rb = new Rng(shape);
                    for (int k = 2 + rb.Int(4); k > 0; k--)
                    {
                        var p2 = p + new V2(rb.Range(-4, 4), rb.Range(-4, 4)); if (Open(p2) < 4.5) continue;
                        Bush(part, new V3(p2.X, Height(p2), p2.Y), size * rb.Range(1.1, 2.1), Math.Max(0, Math.Min(1, tone + rb.Range(-0.15, 0.15))), rb.Range(0, 6.28), true, rb, 200);
                    }
                    if (v < 0.42 && open > 8 && trees < 110)
                    {
                        trees++; double kk = rb.Next(); var kind = kk < 0.45 ? TreeKind.Oak : kk < 0.7 ? TreeKind.Fig : kk < 0.92 ? TreeKind.Pine : TreeKind.Cypress;
                        Trees.Build(mb, kind, new V3(p.X, h, p.Y), rb.Range(0.75, 1.35), rb, 0.14, new V2(windX, windY));
                    }
                }
        }
    }
}
