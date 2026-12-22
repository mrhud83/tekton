// The way up the mountain: from the village's edge to a ledge high on the near flank, from which the player looks
// back and sees their own village below. "Once you've climbed it with the mage" (owner). See docs/LANDSCAPE.md.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public sealed partial class Landscape
    {
        /// The walked way, village first, a point about every 40 m: ground no steeper than legs can climb wherever the
        /// mountain allows it. Empty if the mountain holds no ledge that sees the village.
        public readonly List<V2> Ascent = new List<V2>();
        /// The ledge at its end.
        public V2 Lookout; public bool AscentOn;

        void FindAscent()
        {
            int n = EN, nn = n * n; var hh = new float[nn];
            System.Threading.Tasks.Parallel.For(0, n, j => { for (int i = 0; i < n; i++) hh[j * n + i] = (float)Height(Node(j * n + i)); });
            // the ledge: 400 to 1,000 m above the village on the side that faces it, near level to stand on, the village in plain sight
            var home = V3.Plan(c, g0 + 3); double best = -1e9; int goal = -1; double far = (rangeAt - c).Len;
            for (int q = 0; q < nn; q++)
            {
                double up = hh[q] - g0; if (up < 400 || up > 1000) continue; var p = Node(q); double d = (p - c).Len; if (d > far) continue;
                int i = q % n, j = q / n; if (i < 2 || j < 2 || i > n - 3 || j > n - 3) continue;
                double steep = Math.Sqrt(Math.Pow((hh[q + 1] - hh[q - 1]) / (2 * eCell), 2) + Math.Pow((hh[q + n] - hh[q - n]) / (2 * eCell), 2));
                double score = -steep * 6 - Math.Abs(up - 620) / 260 - d / 700; if (score <= best) continue;
                // the whole village lies open below, not only its middle, and the ground falls away at the feet
                bool open = true; var side2 = (c - p).Norm.Perp;
                for (int w = -1; w <= 1 && open; w++) { var to = c + side2 * (w * 330) - p; double dl = to.Len; for (double t = 8; t < dl - 300; t += Math.Max(6, t * 0.06)) if (Height(p + to * (t / dl)) > hh[q] + 1.7 + (home.Y - hh[q] - 1.7) * t / dl - Math.Min(12, 0.6 + t * 0.03)) { open = false; break; } }
                if (!open) continue; best = score; goal = q;
            }
            if (goal < 0) return;
            // the cheapest way there on foot: time, not distance, so it winds up steep ground and keeps off the worst
            int At(V2 p) => (int)Math.Round((p.Y - eOrg.Y) / eCell) * n + (int)Math.Round((p.X - eOrg.X) / eCell);
            var gate = c + rangeDir * (Rim(rangeDir) + 30); int start = At(gate); var cost = new float[nn]; var from = new int[nn]; for (int q = 0; q < nn; q++) { cost[q] = float.MaxValue; from[q] = -1; }
            var heap = new SortedSet<(float f, int q)>(); cost[start] = 0; heap.Add((0, start)); var gp = Node(goal);
            // every step a cell can take, knight's moves too, so the way does not run in eight directions
            var step = new List<(int a, int b, double l)>(); for (int b = -2; b <= 2; b++) for (int a = -2; a <= 2; a++) if ((a != 0 || b != 0) && (Math.Abs(a) + Math.Abs(b) == 3 || Math.Max(Math.Abs(a), Math.Abs(b)) == 1)) step.Add((a, b, eCell * Math.Sqrt(a * a + b * b)));
            while (heap.Count > 0)
            {
                var (_, q) = heap.Min; heap.Remove(heap.Min); if (q == goal) break; int i = q % n, j = q / n;
                foreach (var (a, b, l) in step)
                {
                    int x = i + a, y = j + b; if (x < 0 || y < 0 || x >= n || y >= n) continue; int u = y * n + x; if (hh[u] < Sea + 1.5) continue;
                    double s = Math.Abs(hh[u] - hh[q]) / l;
                    if (Math.Abs(a) + Math.Abs(b) == 3)      // a long step must not leap a gully or a crag: the ground under its middle counts too
                    { int m1 = (j + b / 2) * n + i + a / 2, m2 = (j + b - b / 2) * n + i + a - a / 2; double mid = (hh[m1] + hh[m2]) / 2; s = Math.Max(s, Math.Max(Math.Abs(mid - hh[q]), Math.Abs(hh[u] - mid)) / (l / 2)); }
                    double w = l * (1 + 9 * s + 90 * Math.Max(0, s - 0.32) * Math.Max(0, s - 0.32) * 4) * (0.85 + 0.3 * nz.At(x * 0.31, y * 0.31));
                    float g = cost[q] + (float)w; if (g >= cost[u]) continue;
                    if (cost[u] < float.MaxValue) heap.Remove((cost[u] + (float)(Node(u) - gp).Len * 0.85f, u)); cost[u] = g; from[u] = q; heap.Add((g + (float)(Node(u) - gp).Len * 0.85f, u));
                }
            }
            if (from[goal] < 0) return;
            var way = new List<V2>(); for (int q = goal; q >= 0; q = from[q]) way.Add(Node(q)); way.Reverse(); way[0] = gate;
            // feet round off corners, where the ground lets them
            double Steep(V2 a, V2 b) { double m = 0, l = (b - a).Len; int k = Math.Max(1, (int)(l / 14)); double y0 = Height(a); for (int i = 1; i <= k; i++) { double y = Height(V2.Lerp(a, b, i / (double)k)); m = Math.Max(m, Math.Abs(y - y0) / (l / k)); y0 = y; } return m; }
            for (int k = 1; k < way.Count - 1; k++)
            {
                var to = way[k - 1] * 0.25 + way[k] * 0.5 + way[k + 1] * 0.25; double had = Math.Max(Steep(way[k - 1], way[k]), Steep(way[k], way[k + 1]));
                // and step aside for the easiest ground within reach
                V2 pick = way[k]; double least = had; for (int t = 0; t < 13; t++) { var q = t == 0 ? to : way[k] + new V2(Math.Cos(t * 1.0472), Math.Sin(t * 1.0472)) * (t < 7 ? 9 : 18); double m = Math.Max(Steep(way[k - 1], q), Steep(q, way[k + 1])) - (t == 0 ? 0.08 : 0); if (m < least - 0.01) { least = m; pick = q; } }
                way[k] = pick;
            }
            Ascent.AddRange(way);
            Lookout = way[way.Count - 1]; AscentOn = true;
        }

        /// Where the player stands in the wild, if they do: the ground about this point is built at full detail in place of the
        /// island's 39 m cells. The ledge unless told otherwise; `TEKTON_STAND` may ask for "rim" or a share of the climb (0..1).
        public V2 Stand; bool standOn;
        const double StandCut = 1150, StandOut = 1300;
        void FindStand()
        {
            standOn = AscentOn; Stand = Lookout; string ask = Environment.GetEnvironmentVariable("TEKTON_STAND"); if (string.IsNullOrEmpty(ask)) return;
            if (ask == "rim")
            {
                double best = double.NegativeInfinity;      // the highest ground of the crater's rim on the village's side
                for (int k = 0; k < 240; k++) for (double r = calR * 0.6; r < calR * 1.7; r += 25) { double a = 2 * Math.PI * k / 240; var p = rangeAt + new V2(Math.Cos(a), Math.Sin(a)) * r; double h = Height(p), slope = 1 - Normal(p, h, 6).Y; h -= 0.15 * (p - c).Len + 900 * slope; if (h > best) { best = h; Stand = p; } }
                standOn = true;
            }
            else if (AscentOn && double.TryParse(ask, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double f)) Stand = Ascent[(int)Math.Round(Math.Max(0, Math.Min(1, f)) * (Ascent.Count - 1))];
        }

        /// The ground of the wild island as feet find it: outcrops and broken rock where it is steep or stony, swells and
        /// hollows in the turf between. A function of place alone, so any piece of it can be built by itself and its
        /// neighbours will meet it (Stream.cs takes it as its height). Inside the mapped extent it is the map's own ground.
        public double WildHeight(V2 p)
        {
            double h = Height(p), x = (p - c).Len - Rim(p - c), fade = S(40, 260, x) * S(Sea + 0.5, Sea + 6, h); if (fade <= 0) return h;
            // bedrock breaks out in patches, a little more of it high up; between them ash and turf lie smooth
            double up = S(700, 1500, h - g0), patch = 0.6 * nz.At(p.X / 37 + 5, p.Y / 37) + 0.4 * nz.At(p.X / 13 + 50, p.Y / 13), rock = S(0.55 - 0.05 * up, 0.66 - 0.05 * up, patch);
            double turf = 0.40 * (nz.At(p.X / 14 + 2, p.Y / 14) - 0.5) + 0.14 * (nz.At(p.X / 4.3, p.Y / 4.3 + 7) - 0.5); if (rock <= 0) return h + fade * turf;
            // old flows lie on one another, so bare rock stands in uneven ledges, broken across by joints
            double u = (h + 3.4 * (nz.At(p.X / 23, p.Y / 23 + 40) - 0.5) + 1.1 * (nz.At(p.X / 6.1 + 40, p.Y / 6.1) - 0.5)) / (1.5 + 1.2 * nz.At(p.X / 70 + 9, p.Y / 70)), f = u - Math.Floor(u);
            double gx = Height(new V2(p.X + 7, p.Y)) - h, gy = Height(new V2(p.X, p.Y + 7)) - h, crag = S(0.30, 0.65, Math.Sqrt(gx * gx + gy * gy) / 7);      // only a steep face shows its beds; on gentle ground they would read as drawn contours
            double wx = p.X + 5 * (nz.At(p.X / 11, p.Y / 11 + 90) - 0.5), wy = p.Y + 5 * (nz.At(p.X / 11 + 90, p.Y / 11) - 0.5);
            return h + fade * (turf + rock * (0.9 * crag * (S(0.30, 0.72, f) - f) + (0.6 + 0.7 * crag) * (Ridged(wx + 40, wy - 70, 26, 2) - 0.30) + 0.16 * (nz.At(p.X / 1.3 + 8, p.Y / 1.3) - 0.5)));
        }
        void BuildStand(MeshBuilder mb)
        {
            if (!standOn) return; var part = mb.Of("land"); const int seg = 288; var radii = new List<double> { 0 }; for (double r = 0.4; r < StandOut; r += Math.Max(0.24, r * 0.025)) radii.Add(r); radii.Add(StandOut);
            int i0 = part.P.Count, n = radii.Count; var ps = new V3[n * seg]; var ns = new V3[n * seg];
            System.Threading.Tasks.Parallel.For(0, n, j =>
            {
                for (int i = 0; i < seg; i++)
                {
                    double a = 2 * Math.PI * (i + 0.5 * (j % 2)) / seg, r = radii[j], e = Math.Max(0.2, r * 0.02); var p = Stand + new V2(Math.Cos(a), Math.Sin(a)) * r; double h = WildHeight(p);
                    ns[j * seg + i] = new V3(h - WildHeight(new V2(p.X + e, p.Y)), e, h - WildHeight(new V2(p.X, p.Y + e))).Norm;
                    ps[j * seg + i] = new V3(p.X, h - (j == n - 1 ? 6 : 0) + 0.4 * S(StandCut - 60, StandCut + 40, r), p.Y);      // laps over the coarse cells at its edge
                }
            });
            for (int k = 0; k < ps.Length; k++) { var p = new V2(ps[k].X, ps[k].Z); part.P.Add(ps[k]); part.N.Add(ns[k]); part.UV.Add(p); part.W.Add(Weight(p, ns[k], ps[k].Y)); }
            for (int j = 0; j + 1 < n; j++) for (int i = 0; i < seg; i++)
                {
                    int i2 = (i + 1) % seg, q = i0 + j * seg + i, q2 = i0 + j * seg + i2, u = q + seg, u2 = q2 + seg;
                    if (j % 2 == 0) { if (j > 0) { part.Tri.Add(q); part.Tri.Add(u); part.Tri.Add(q2); } part.Tri.Add(q2); part.Tri.Add(u); part.Tri.Add(u2); }
                    else { part.Tri.Add(q); part.Tri.Add(u); part.Tri.Add(u2); part.Tri.Add(q); part.Tri.Add(u2); part.Tri.Add(q2); }
                }
            var rr = Rng.For("stand", seed, Purpose.Structure); double alt = S(900, 1700, Height(Stand) - g0);
            // stones lie where they rolled: below outcrops and in hollows, in families of one big and many small
            for (int k = 0; k < 150; k++)
            {
                double a = rr.Range(0, 6.283), d = 2.5 + 75 * Math.Pow(rr.Next(), 1.5); var p = Stand + new V2(Math.Cos(a), Math.Sin(a)) * d; if (nz.At(p.X / 9, p.Y / 9 + 60) < 0.50 - 0.15 * alt) continue;
                double s = 0.10 + rr.Range(0.1, 1.0) * Math.Pow(rr.Next(), 1.3); Props.Rock(mb, new V3(p.X, WildHeight(p), p.Y), s, rr, 13, 8, 0.38, 0.65);
                for (int m = rr.Range(0, 1) < 0.6 ? 5 : 1; m > 0; m--) { var q = p + new V2(rr.Range(-1, 1), rr.Range(-1, 1)) * (s * 2.4 + 0.3); Props.Rock(mb, new V3(q.X, WildHeight(q), q.Y), s * rr.Range(0.10, 0.34) + 0.03, rr, 8, 5, 0.3, 0.65); }
            }
            // hill grass, long in the hollows and by stones, thin on the wind's side, none on rock or high ash
            var rg = Rng.For("stand-grass", seed, Purpose.Vegetation);
            for (int k = 0; k < 5200; k++)
            {
                double a = rg.Range(0, 6.283), d = 1.2 + 46 * Math.Pow(rg.Next(), 0.8); var p = Stand + new V2(Math.Cos(a), Math.Sin(a)) * d; double drift = nz.At(p.X / 6.5 + 20, p.Y / 6.5) * 0.65 + nz.At(p.X / 1.9, p.Y / 1.9 + 20) * 0.35, keep = rg.Next(), size = rg.Range(0.10, 0.20) + 0.30 * S(0.5, 0.75, drift);
                if (drift < 0.40 + 0.35 * alt + 0.15 * keep) continue; double h = WildHeight(p), hx = WildHeight(new V2(p.X + 0.4, p.Y)) - h, hy = WildHeight(new V2(p.X, p.Y + 0.4)) - h; if (hx * hx + hy * hy > 0.07) continue;
                Plants.Tuft(mb, new V3(p.X, h - 0.02, p.Y), size, rg, d < 14 ? 1.0 : 0.5, WildHeight);
            }
        }

        /// Small cairns along the way, at unequal distances: a few stones on one another, one always on the next rise.
        void BuildCairns(MeshBuilder mb)
        {
            if (!AscentOn) return; var r = Rng.For("cairns", seed, Purpose.Structure); double next = 60, run = 0;
            for (int k = 1; k < Ascent.Count; k++)
            {
                run += (Ascent[k] - Ascent[k - 1]).Len; if (run < next && k < Ascent.Count - 1) continue; run = 0; next = r.Range(140, 420);
                var p = Ascent[k] + (Ascent[k] - Ascent[k - 1]).Norm.Perp * (r.Chance(0.5) ? 2.2 : -2.2); double y = Height(p) - 0.12; int n = 4 + (int)(r.Next() * 4);
                for (int i = 0; i < n; i++) { double s = 0.42 * Math.Pow(0.8, i) * r.Range(0.85, 1.2); Props.Rock(mb, new V3(p.X + r.Range(-0.05, 0.05), y, p.Y + r.Range(-0.05, 0.05)), s, r, 7, 4, 0.1, 0.55); y += s * 0.42; }
            }
        }
    }
}
