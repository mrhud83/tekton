// Where the scanned objects go. The generator decides kind, position, facing, size and which variant;
// the renderer (Blender look-dev now, Unity later) supplies the mesh for each kind from the private
// asset library. Rules follow use: storage and work at doors, goods at the stall, heavy things in
// yards and lots, stone and dry growth on the verges. Never on the worn track. All from the seed.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public sealed class Placed
    {
        public string Kind;          // pot, pitcher, basket, sack, rope, firewood, ladder, spear, tool, stool, bench,
                                     // trough, millstone, cart, rock, stone, rubble, grass, tallgrass, shrub, statue, plinth
        public V3 At;                // world position of the base centre (x east, y up, z north as plan y)
        public double Yaw;           // plan angle in radians, counter-clockwise from east
        public double Tilt;          // lean from upright in radians, toward the facing direction (ladders, spears)
        public double Scale = 1;
        public int Pick;             // chooses the variant; the renderer takes it modulo what it has
    }

    public static class Scatter
    {
        public static List<Placed> Build(Plan plan, Slice slice, ulong seed, List<(V3 at, V3 outward, double width, string id)> doors)
        {
            var list = new List<Placed>(); var hf = plan.World.Height; var st = slice.Street; var c = slice.Centre;
            double track = Math.Min(st.Width / 2, 1.8) + 0.5;
            bool OffTrack(V2 p, double extra = 0) { foreach (var s in plan.World.Streets) { if ((Geo.At(s.Line, 0, out _) - c).Len > 400) continue; if (Geo.LineDist(p, s.Line, out _, out _) < Math.Min(s.Width / 2, 1.8) + 0.5 + extra) return false; } return true; }
            bool Clear(V2 p, double clear, Building own = null)
            {
                foreach (var b in slice.Around)
                {
                    if (b != own && Geo.Inside(b.Ring, p)) return false;
                    if (b == own) continue;
                    var r = b.Ring; for (int i = 0; i < r.Count; i++) if (Geo.SegDist(p, r[i], r[(i + 1) % r.Count], out _) < clear) return false;
                }
                return true;
            }
            void Add(string kind, V2 p, double yaw, Rng r, double scale = 1, double tilt = 0, double lift = 0) =>
                list.Add(new Placed { Kind = kind, At = new V3(p.X, hf.At(p) + lift, p.Y), Yaw = yaw, Tilt = tilt, Scale = scale, Pick = r.Int(1000) });
            double Ang(V2 d) => Math.Atan2(d.Y, d.X);

            // ---- at each door: what a household keeps outside ----
            foreach (var d in doors)
            {
                var at = new V2(d.at.X, d.at.Z); if ((at - c).Len > 48) continue;
                var outw = new V2(d.outward.X, d.outward.Z).Norm; var along = outw.Perp; var r = Rng.For(d.id, seed, Purpose.Props, 11);
                for (int sideI = -1; sideI <= 1; sideI += 2)
                {
                    if (r.Chance(0.5)) continue;                                       // this side stays bare
                    double u = d.width / 2 + r.Range(0.45, 0.9); int n = 1 + r.Int(2);
                    for (int k = 0; k < n; k++)
                    {
                        var p = at + along * (sideI * u) + outw * r.Range(0.28, 0.55);
                        if (!OffTrack(p) || !Clear(p, 0.2)) { u += 0.6; continue; }
                        double pick = r.Next(), wall = Ang(along), face = Ang(outw);
                        if (pick < 0.30) { Add("pot", p, r.Range(0, 6.28), r, r.Range(0.75, 1.25)); u += r.Range(0.55, 0.8); }
                        else if (pick < 0.42) { Add("sack", p, wall + r.Range(-0.5, 0.5), r, r.Range(0.85, 1.1)); u += r.Range(0.6, 0.9); }
                        else if (pick < 0.52) { Add("basket", p, r.Range(0, 6.28), r, r.Range(0.8, 1.1)); u += r.Range(0.55, 0.8); }
                        else if (pick < 0.60) { Add("pitcher", p, r.Range(0, 6.28), r, r.Range(0.9, 1.1)); u += r.Range(0.35, 0.5); }
                        else if (pick < 0.70) { Add("firewood", at + along * (sideI * (u + 0.5)) + outw * 0.3, wall, r); u += r.Range(1.3, 1.7); }
                        else if (pick < 0.78) { Add("bench", at + along * (sideI * (u + 0.6)) + outw * 0.32, wall, r); u += r.Range(1.5, 1.9); }
                        else if (pick < 0.84) { Add("stool", p + outw * 0.2, r.Range(0, 6.28), r); u += r.Range(0.5, 0.7); }
                        else if (pick < 0.89) { Add("tool", at + along * (sideI * u) + outw * 0.14, face, r, 1, r.Range(0.12, 0.2)); u += r.Range(0.3, 0.5); }
                        else if (pick < 0.93) { Add("spear", at + along * (sideI * u) + outw * 0.16, face, r, 1, r.Range(0.1, 0.16)); u += r.Range(0.3, 0.45); }
                        else if (pick < 0.96) { Add("ladder", at + along * (sideI * (u + 0.3)) + outw * 0.75, face, r, 1, r.Range(0.25, 0.33)); u += r.Range(0.8, 1.0); }
                        else if (pick < 0.985) { Add("rope", p, r.Range(0, 6.28), r); u += r.Range(0.5, 0.7); }
                        else { Add("millstone", at + along * (sideI * (u + 0.3)) + outw * 0.2, face, r, 1, r.Range(0.2, 0.3)); u += r.Range(0.9, 1.1); }
                    }
                }
            }

            // ---- lots and yards: the heavy, shared things ----
            foreach (var lot in slice.Lots)
            {
                var ctr = Geo.Centroid(lot.Ring); if ((ctr - c).Len > 60) continue;
                var r = Rng.For($"lot:{ctr.X:0},{ctr.Y:0}", seed, Purpose.Yard);
                string[] big = { "cart", "trough", "millstone", "firewood", "trough", "cart" };
                int n = 1 + r.Int(3);
                for (int k = 0; k < n; k++)
                    for (int t = 0; t < 12; t++)
                    {
                        var p = ctr + new V2(r.Range(-7, 7), r.Range(-7, 7));
                        if (!Geo.Inside(lot.Ring, p) || !OffTrack(p, 0.8) || !Clear(p, 1.6)) continue;
                        Add(big[r.Int(big.Length)], p, r.Range(0, 6.28), r); break;
                    }
            }

            // ---- verges: stone graded from boulders to rubble, dry growth, never on the track ----
            var rv = Rng.For("verge:" + st.Id, seed, Purpose.Wear, 21);
            V2 Verge(double inner, double outer)
            {
                var p = Geo.At(st.Line, rv.Range(slice.S0 - 28, slice.S1 + 28), out var dir);
                return p + dir.Perp * ((rv.Chance(0.5) ? 1 : -1) * (track + rv.Range(inner, outer)));
            }
            for (int k = 0; k < 16; k++) { var p = Verge(0.6, st.Width / 2 + 3); if (OffTrack(p, 0.5) && Clear(p, 1.2)) Add("rock", p, rv.Range(0, 6.28), rv, rv.Range(0.22, 0.6), 0, -0.08); }
            for (int k = 0; k < 14; k++) { var p = Verge(0.3, st.Width / 2 + 2); if (OffTrack(p, 0.2) && Clear(p, 0.6)) Add("rubble", p, rv.Range(0, 6.28), rv, rv.Range(0.5, 0.9), 0, -0.03); }
            for (int k = 0; k < 260; k++) { var p = Verge(0.0, st.Width / 2 + 2.5); if (OffTrack(p) && Clear(p, 0.1)) Add("stone", p, rv.Range(0, 6.28), rv, rv.Range(0.6, 2.2), 0, -0.01); }
            var rg = Rng.For("growth:" + st.Id, seed, Purpose.Vegetation, 21);
            V2 Growth(double inner, double outer)
            {
                var p = Geo.At(st.Line, rg.Range(slice.S0 - 30, slice.S1 + 30), out var dir);
                return p + dir.Perp * ((rg.Chance(0.5) ? 1 : -1) * (track + rg.Range(inner, outer)));
            }
            // growth comes in drifts: a few centres, many plants round each
            for (int g = 0; g < 46; g++)
            {
                var centre = Growth(0.3, st.Width / 2 + 4); int n = 6 + rg.Int(14); string kind = rg.Chance(0.3) ? "tallgrass" : "grass";
                for (int k = 0; k < n; k++)
                {
                    var p = centre + new V2(rg.Range(-1, 1), rg.Range(-1, 1)) * rg.Range(0.1, 1.3);
                    if (OffTrack(p) && Clear(p, 0.05)) Add(kind, p, rg.Range(0, 6.28), rg, rg.Range(0.7, 1.3));
                }
            }
            for (int k = 0; k < 26; k++) { var p = Growth(1.5, st.Width / 2 + 6); if (OffTrack(p, 1.0) && Clear(p, 0.5)) Add("shrub", p, rg.Range(0, 6.28), rg, rg.Range(0.8, 1.6)); }
            // along wall bases, where feet do not go
            foreach (var b in slice.Around)
            {
                if ((Geo.Centroid(b.Ring) - c).Len > 45) continue;
                var rb = Rng.For(b.Id, seed, Purpose.Vegetation, 21);
                foreach (var e in plan.Site(b).Edges)
                {
                    if (e.Kind == EdgeKind.Party) continue;
                    for (double u = 0.3; u < e.Length; u += rb.Range(0.3, 1.4))
                    {
                        if (rb.Chance(0.45)) continue;
                        var p = e.A + e.Dir * u + e.Out * rb.Range(0.1, 0.4);
                        if (OffTrack(p) && Clear(p, 0.05, b)) Add(rb.Chance(0.8) ? "grass" : "stone", p, rb.Range(0, 6.28), rb, rb.Range(0.6, 1.2));
                    }
                }
            }
            return list;
        }

        /// The goods round a stall standing at `at`, its front facing `front` (plan direction).
        public static List<Placed> Stall(HeightField hf, V2 at, V2 front, Rng r)
        {
            var list = new List<Placed>(); var along = front.Perp;
            void Add(string kind, V2 p, double yaw, double scale = 1) => list.Add(new Placed { Kind = kind, At = new V3(p.X, hf.At(p), p.Y), Yaw = yaw, Scale = scale, Pick = r.Int(1000) });
            for (int k = 0; k < 3; k++) Add("basket", at + along * (-1.0 + k * r.Range(0.55, 0.7)) + front * r.Range(0.9, 1.2), r.Range(0, 6.28), r.Range(0.8, 1.1));
            for (int k = 0; k < 2 + r.Int(2); k++) Add("pot", at + along * r.Range(1.2, 1.9) + front * r.Range(-0.6, 0.8), r.Range(0, 6.28), r.Range(0.7, 1.2));
            for (int k = 0; k < 1 + r.Int(3); k++) Add("sack", at - along * r.Range(1.3, 1.9) + front * r.Range(-0.6, 0.6), r.Range(0, 6.28));
            if (r.Chance(0.7)) Add("rope", at - along * r.Range(0.3, 0.9) - front * r.Range(0.7, 1.0), r.Range(0, 6.28));
            if (r.Chance(0.6)) Add("stool", at + along * r.Range(-0.4, 0.4) - front * r.Range(0.6, 0.9), r.Range(0, 6.28));
            return list;
        }

        public static string ToJson(List<Placed> list, V3 origin)
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture; var s = new System.Text.StringBuilder("[\n");
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                // file axes as the OBJ: x east, y up, z south
                s.Append(string.Format(ci, " {{\"kind\":\"{0}\",\"at\":[{1:0.###},{2:0.###},{3:0.###}],\"yaw\":{4:0.###},\"tilt\":{5:0.###},\"scale\":{6:0.###},\"pick\":{7}}}{8}\n",
                    p.Kind, p.At.X - origin.X, p.At.Y - origin.Y, -(p.At.Z - origin.Z), p.Yaw, p.Tilt, p.Scale, p.Pick, i + 1 < list.Count ? "," : ""));
            }
            return s.Append("]\n").ToString();
        }
    }
}
