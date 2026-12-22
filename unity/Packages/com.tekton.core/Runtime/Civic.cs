// Buildings that are not a plain house, chosen by the map's role for the footprint and by its size
// and shape. Original designs in the manner of the Late Bronze Age Aegean, all strictly inside the
// real footprint (nothing overhangs it, nothing stands where the map has no building):
//
//   stoa        a long open colonnade: back wall, short end walls, a row of down-tapering timber
//               posts (or square stone piers) on stone bases under one long beam, a flat roof slab,
//               a stone platform with one step; deep footprints get a row of rooms behind.
//   sanctuary   a walled court with a gate, a small shrine hall at the back whose porch has two
//               columns between the wall ends, a stepped altar block before it.
//   agora       open paved ground: a low bench-kerb round the edge with gaps at the street sides,
//               a few post-and-awning stalls, a stepped platform. No building mass.
//   asclepeion  rooms round a court behind a gateway, porticoes on the court, a round basin.
//   compound    any footprint over 400 m2: wings of rooms round a court with a gateway through the
//               front wing (a hall with a porch in the court when it is very large); when the
//               footprint is too narrow for a court, a row of abutting halls of uneven height.
//
// The design sits in the largest rectangle that fits inside the footprint (found on a grid, then
// grown to touch the outline); whatever footprint is left over is closed by a yard wall on the real
// outline, so the plan silhouette stays the map's. Every choice is drawn from the building's stable
// id and the world seed. Uses MeshBuilder, the Math/Geo helpers and existing Mat names only.
//
//   if (Civic.Build(mb, plan, site, seed)) continue;   // else House.Build
using System;
using System.Collections.Generic;

namespace Tekton
{
    public sealed class CivicResult
    {
        public string Kind;
        public double Floor;
        /// Thresholds (gates and the open side of a stoa): where, facing which way, how wide.
        public List<(V3 at, V3 outward, double width)> Doors = new List<(V3, V3, double)>();
        /// Which design of its kind was built, e.g. "palace-towered", "temple-prostyle-gabled" (null for the plain kinds).
        public string Variant;
        /// 0 weathered but whole .. 1 a few columns and a threshold (grand buildings only).
        public double Ruin;
        /// Authored places for scanned pieces, never modelled here: kind "statue" (its feet, on a
        /// pedestal that is modelled), "plinth" (on the paving; a statue anchor floats 1 m x scale above
        /// it for the piece on top), "capital" (the head of a porch column, top of the abacus), and at
        /// most one quiet thing per building: "lamp" (a niche lamp on the wall by a door) or "stone"
        /// (an old uncarved standing stone on the paving).
        /// yaw is the facing in radians, counter-clockwise from east seen from above; scale 1 is
        /// life size (a capital: a 0.3 m shaft radius).
        public List<(string kind, V3 at, double yaw, double scale)> Anchors = new List<(string, V3, double, double)>();
    }

    public static partial class Civic
    {
        /// Footprints larger than this are never one box.
        public const double BigArea = 400;

        sealed class Frame
        {
            public V2 C, S, F; public double Hs, Hf;
            public V2 P(double s, double f) => C + S * s + F * f;
            public Frame Sub(double s0, double s1, double f0, double f1) => new Frame { C = P((s0 + s1) / 2, (f0 + f1) / 2), S = S, F = F, Hs = (s1 - s0) / 2, Hf = (f1 - f0) / 2 };
            public List<V2> Corners() => new List<V2> { P(-Hs, -Hf), P(Hs, -Hf), P(Hs, Hf), P(-Hs, Hf) };
            public double Dist(V2 p) { var d = p - C; double ds = Math.Max(0, Math.Abs(V2.Dot(d, S)) - Hs), df = Math.Max(0, Math.Abs(V2.Dot(d, F)) - Hf); return Math.Sqrt(ds * ds + df * df); }
        }

        sealed class Opening { public double U0, U1, V0, V1; public bool Door; }

        sealed class Ctx
        {
            public MeshBuilder Mb; public Site Site; public List<V2> Ring; public double Base, Floor; public CivicResult Res; public ulong Seed; public bool Far;
            public double Cell => Far ? 1e9 : 1.0;
            public Frame Rect; public ulong Hk; public int N, Leaves; public double Ruin; public bool Broken;
            /// A stream for detail only (block lengths, wear): never for anything that sets a mass or a height.
            public Rng Det() => Rng.For(Site.B.Id, Seed, Purpose.Wear, 9000 + N++);
            public Rng R(int slot) => Rng.For(Site.B.Id, Seed, Purpose.Structure, 500 + slot);
        }

        static readonly V3 Up = new V3(0, 1, 0);

        /// What this footprint would be built as: stoa, sanctuary, agora, asclepeion, compound, row, or null for a house.
        public static string KindOf(Site site)
        {
            var ring = Clean(site.B.Ring);
            return ring.Count < 3 ? null : Kind(site, ring, Inscribed(ring, Axis(site)));
        }

        /// Builds the footprint if it is not a plain house. False: the caller builds a house.
        public static bool Build(MeshBuilder mb, Plan plan, Site site, ulong seed) => Make(mb, plan, site, seed) != null;

        /// The same building for the distance: the same seed draws, so masses, heights and openings
        /// match, with walls as single quads and posts as plain square shafts.
        public static bool Far(MeshBuilder mb, Plan plan, Site site, ulong seed) => Make(mb, plan, site, seed, true) != null;

        public static CivicResult Make(MeshBuilder mb, Plan plan, Site site, ulong seed, bool far = false)
        {
            var b = site.B;
            var ring = Clean(b.Ring);
            if (ring.Count < 3) return null;
            var rect = Inscribed(ring, Axis(site));
            string kind = Kind(site, ring, rect);
            if (kind == null) return null;

            // the floor is level with the highest ground under the footprint, so the real terrain never
            // shows through an open court; walls go down past the lowest
            var hf = plan.World.Height; double hi = site.GroundHigh;
            hi = Math.Max(hi, hf.At(Geo.Centroid(ring)));
            if (rect != null) foreach (var p in rect.Corners()) hi = Math.Max(hi, hf.At(p));
            var cx = new Ctx { Mb = mb, Site = site, Ring = ring, Base = site.Ground - 0.35, Floor = hi + 0.12, Seed = seed, Far = far, Res = new CivicResult { Kind = kind, Floor = hi + 0.12 } };

            var saved = mb.Weights; double g0 = site.Ground, foot = cx.R(0).Range(0.45, 0.85);
            // rubble shows at the wall foot, dust darkens the lowest metre
            mb.Weights = p => new V3(Clamp01((foot + (hi - g0) - (p.Y - g0)) / 0.35), Clamp01(1 - (p.Y - hi) / 1.1), 0);
            var want = Want(plan, site, ring);
            bool grand = kind == "palace" || kind == "temple" || kind == "compound" || kind == "asclepeion";
            var marks = new Dictionary<string, int>();
            if (grand)
            {
                foreach (var kv in mb.Parts) marks[kv.Key] = kv.Value.P.Count;
                cx.Rect = rect; cx.Hk = Rng.Hash(b.Id + "|" + seed + "|settle");
                // how far the island has taken it back: most are weathered but standing, a few are nearly gone
                double ru = cx.R(41).Next(); cx.Ruin = kind == "palace" || kind == "temple" ? ru * ru * (1.6 - 0.6 * ru) : 0.3 * ru; cx.Broken = kind == "temple" && cx.Ruin >= 0.55; cx.Res.Ruin = cx.Ruin;
                // stained plaster: lime fallen from the wall foot and in patches, dust low down and streaks under the copings
                mb.Weights = p =>
                {
                    double patch = Noise(p.X * 0.45, p.Y * 0.3, p.Z * 0.45, cx.Hk + 5), streak = Noise(p.X * 1.6, p.Y * 0.12, p.Z * 1.6, cx.Hk + 6);
                    double low = Clamp01(1 - (p.Y - hi) / 3.2);
                    return new V3(Clamp01((foot + (hi - g0) - (p.Y - g0)) / 0.35 + Clamp01((patch - 0.66) * 5) * (0.35 + 0.65 * low)), Clamp01(Clamp01(1 - (p.Y - hi) / 1.1) + Clamp01((streak - 0.55) * 2.2) * 0.55), Clamp01((patch - 0.5) * 2));
                };
            }
            switch (kind)
            {
                case "palace": Palace(cx, Turn(rect, want, false), false, false); Leftover(cx, rect); break;
                case "temple": Temple(cx, Turn(rect, want, false), b.Role == "sanctuary"); if (b.Role != "sanctuary") Leftover(cx, rect); break;
                case "compound": case "asclepeion": Palace(cx, Turn(rect, want, false), true, kind == "asclepeion"); Leftover(cx, rect); break;
                case "stoa": Stoa(cx, Turn(rect, want, true)); Leftover(cx, rect); break;
                case "row": Row(cx, Turn(rect, want, true)); Leftover(cx, rect); break;
                case "sanctuary": Sanctuary(cx, rect == null ? null : Turn(rect, want, false)); break;
                case "agora": Agora(cx, rect); break;
                default: Compound(cx, Turn(rect, want, false), kind == "asclepeion"); Leftover(cx, rect); break;
            }
            if (grand)
                foreach (var kv in mb.Parts)
                {
                    var pp = kv.Value.P; marks.TryGetValue(kv.Key, out int from);
                    for (int i = from; i < pp.Count; i++) pp[i] = Warp(cx, pp[i]);
                }
            mb.Weights = saved;
            return cx.Res;
        }

        // ---- which design ----
        static string Kind(Site site, List<V2> ring, Frame rect)
        {
            var b = site.B; double area = Math.Abs(Geo.Area(ring));
            double lng = rect == null ? 0 : 2 * Math.Max(rect.Hs, rect.Hf), shrt = rect == null ? 0 : 2 * Math.Min(rect.Hs, rect.Hf);
            bool court = shrt >= 11;
            if (b.Role == "sanctuary") return area >= 200 && shrt >= 9 ? "temple" : area >= 80 ? "sanctuary" : null;
            if (b.Role == "agora") return area >= 60 ? "agora" : null;
            if (b.Role == "asclepeion") return court ? "asclepeion" : shrt >= 4 && lng >= 10 && area >= 120 ? "row" : null;
            if (b.Role == "stoa" && shrt >= 4 && shrt <= 16 && lng >= 12 && lng >= 2.2 * shrt) return "stoa";
            // rare landmarks: only the very largest footprints are palaces, only a tall compact block is a temple
            if (b.Role != "asclepeion" && area >= PalaceArea && shrt >= 24 && lng <= 2.6 * shrt) return "palace";
            if (b.Role != "asclepeion" && area >= 700 && shrt >= 16 && lng <= 1.9 * shrt && b.Height >= 12) return "temple";
            if (area > BigArea) return court ? "compound" : shrt >= 4 && lng >= 10 ? "row" : null;
            return null;
        }

        /// The long axis the design is squared to: the longest street front if it is a main side, else the longest edge.
        static V2 Axis(Site site)
        {
            Edge longest = null, front = null;
            foreach (var e in site.Edges)
            {
                if (longest == null || e.Length > longest.Length) longest = e;
                if (e.Kind == EdgeKind.Front && (front == null || e.Length > front.Length)) front = e;
            }
            if (longest == null) return new V2(1, 0);
            return front != null && front.Length >= 0.4 * longest.Length ? front.Dir : longest.Dir;
        }

        /// The direction the entrance should face: out of the longest street front, else towards the nearest street.
        static V2 Want(Plan plan, Site site, List<V2> ring)
        {
            Edge front = null;
            foreach (var e in site.Edges) if (e.Kind == EdgeKind.Front && (front == null || e.Length > front.Length)) front = e;
            if (front != null) return front.Out;
            var c = Geo.Centroid(ring); double best = 1e18; V2 dir = new V2(0, -1);
            foreach (var st in plan.World.Streets)
            {
                var d = Geo.LineDist(c, st.Line, out int seg, out double t);
                if (d < best && d > 1e-6) { best = d; dir = (V2.Lerp(st.Line[seg], st.Line[seg + 1], t) - c).Norm; }
            }
            return dir;
        }

        /// The frame turned so F is the rectangle side facing `want` (a long side only, if asked).
        static Frame Turn(Frame r, V2 want, bool longSide)
        {
            var opts = new[]
            {
                new Frame { C = r.C, S = r.S, F = r.F, Hs = r.Hs, Hf = r.Hf },
                new Frame { C = r.C, S = r.S * -1, F = r.F * -1, Hs = r.Hs, Hf = r.Hf },
                new Frame { C = r.C, S = r.F * -1, F = r.S, Hs = r.Hf, Hf = r.Hs },
                new Frame { C = r.C, S = r.F, F = r.S * -1, Hs = r.Hf, Hf = r.Hs },
            };
            Frame best = null; double bd = -1e9;
            foreach (var o in opts)
            {
                if (longSide && o.Hs < o.Hf - 1e-9) continue;
                var d = V2.Dot(o.F, want);
                if (d > bd + 1e-9) { bd = d; best = o; }
            }
            return best ?? opts[0];
        }

        // ---- the designs ----

        /// A long open colonnade facing F.
        static void Stoa(Ctx cx, Frame fr)
        {
            var mb = cx.Mb; var r = cx.R(1); double fl = cx.Floor, hs = fr.Hs, hf = fr.Hf, depth = 2 * hf;
            double postH = r.Range(3.0, 3.4), beamH = 0.28, top = fl + postH + beamH, slab = 0.22;
            bool rooms = depth > 7.5;
            double back = rooms ? Clamp(depth * 0.5, 3.2, depth - 3.6) : 0.5;       // rooms, or just the back wall
            double f0 = -hf + back;                                               // where the open hall begins
            bool stone = r.Chance(0.7);

            // platform with one step down along the open side
            Block(mb, Mat.Stone, fr.Sub(-hs, hs, -hf, hf - 0.4), cx.Base, fl);
            Block(mb, Mat.Stone, fr.Sub(-hs, hs, hf - 0.4, hf), cx.Base, fl - 0.17);
            if (rooms)
            {
                // a row of rooms behind, a little higher than the colonnade, one door to each bay
                var room = fr.Sub(-hs, hs, -hf, f0); double eave = top + r.Range(0.45, 0.9);
                var ops = new List<Opening>(); int n = Math.Max(1, (int)Math.Round(2 * hs / r.Range(4.2, 5.4)));
                for (int k = 0; k < n; k++) { double u = 2 * hs * (k + 0.5) / n + r.Range(-0.3, 0.3), w = r.Range(1.0, 1.15); ops.Add(new Opening { U0 = u - w / 2, U1 = u + w / 2, V0 = 0, V1 = r.Range(1.95, 2.05), Door = true }); }
                Mass(cx, room.Corners(), cx.Base, fl, eave, r.Range(0.25, 0.45), 2, ops, r);
            }
            else Block(mb, Mat.Wall, fr.Sub(-hs, hs, -hf, f0), cx.Base, top + slab, true);
            // end walls: short returns, so the hall stays open at the front corners
            double ret = Math.Min(hf - 0.9 - f0, Math.Max(1.2, (hf - f0) * r.Range(0.45, 0.7)));
            if (ret > 0.6)
            {
                Block(mb, Mat.Wall, fr.Sub(-hs, -hs + 0.45, f0, f0 + ret), cx.Base, top, true);
                Block(mb, Mat.Wall, fr.Sub(hs - 0.45, hs, f0, f0 + ret), cx.Base, top, true);
            }
            // posts, the long beam, cross beams back to the wall, the roof slab
            double rowF = hf - 0.75, span = 2 * hs - 1.3; int np = Math.Max(2, (int)Math.Round(span / r.Range(2.7, 3.3)) + 1);
            for (int k = 0; k < np; k++)
            {
                double s = -span / 2 + span * k / (np - 1);
                { double pr = stone ? 0.24 : r.Range(0.17, 0.2); if (stone) Col(cx, fr.P(s, rowF), fl, fl + postH, 0.25, Marble, fr); else Post(mb, fr.P(s, rowF), fl, fl + postH, pr, false, fr, cx.Far); }
                Block(mb, Mat.Timber, fr.Sub(s - 0.1, s + 0.1, f0, rowF + 0.25), fl + postH + 0.04, top);
            }
            Block(mb, Mat.Timber, fr.Sub(-hs + 0.1, hs - 0.1, rowF - 0.17, rowF + 0.17), fl + postH, top);
            Block(mb, Mat.Roof, fr.Sub(-hs + 0.02, hs - 0.02, f0, hf - 0.2), top, top + slab);
            // a coping of long stones on the front edge of the roof
            double u0 = -hs + 0.05;
            while (u0 < hs - 0.05) { double len = Math.Min(hs - 0.05 - u0, r.Range(0.7, 1.5)); Block(mb, Mat.Stone, fr.Sub(u0 + 0.01, u0 + len - 0.01, hf - 0.52, hf - 0.2), top + slab, top + slab + r.Range(0.06, 0.1)); u0 += len; }
            // a stone bench along the back
            if (hf - f0 > 3) Block(mb, Mat.Stone, fr.Sub(-hs * 0.7, hs * 0.7, f0, f0 + 0.45), fl, fl + 0.45);
            cx.Res.Doors.Add((V3.Plan(fr.P(0, hf), fl - 0.17), V3.Plan(fr.F, 0), hs));
        }

        /// Wings of rooms round a court, a gateway through the front wing (F).
        static void Compound(Ctx cx, Frame fr, bool healing)
        {
            var mb = cx.Mb; var r = cx.R(2); var b = cx.Site.B; double fl = cx.Floor, hs = fr.Hs, hf = fr.Hf;
            double d = Clamp(0.24 * 2 * Math.Min(hs, hf), 3.4, 6.5), floorH = r.Range(2.9, 3.2);
            bool tall = b.Height >= 5.0;
            double Eave(int floors) => fl + floors * floorH + 0.25 + r.Range(-0.15, 0.5);
            int nFront = tall ? 2 : 1, nBack = tall && r.Chance(0.6) ? 2 : 1, nLeft = tall && r.Chance(0.4) ? 2 : 1, nRight = tall && r.Chance(0.4) ? 2 : 1;
            double eFront = Eave(nFront), eBack = Eave(nBack), eLeft = Eave(nLeft), eRight = Eave(nRight);

            // court paving
            Slab(mb, Mat.Stone, fr.Sub(-hs + d, hs - d, -hf + d, hf - d), fl);
            // front wing in two parts either side of the gateway, a room or a beam over it
            double gw = r.Range(1.1, 1.35), g = r.Range(-0.4, 0.4) * Math.Max(0, hs - d - gw - 1.2), gateTop = fl + r.Range(2.5, 2.8);
            Mass(cx, fr.Sub(-hs, g - gw, hf - d, hf).Corners(), cx.Base, fl, eFront, r.Range(0.25, 0.5), 0, CourtDoors(g - gw + hs, r, 1), r, Windows(g - gw + hs, nFront, floorH, r));
            Mass(cx, fr.Sub(g + gw, hs, hf - d, hf).Corners(), cx.Base, fl, eFront, r.Range(0.25, 0.5), 0, CourtDoors(hs - g - gw, r, 1), r, Windows(hs - g - gw, nFront, floorH, r));
            Block(mb, Mat.Stone, fr.Sub(g - gw, g + gw, hf - d, hf), cx.Base, fl);                  // threshold and passage floor
            Block(mb, Mat.Timber, fr.Sub(g - gw, g + gw, hf - 0.36, hf - 0.02), gateTop, gateTop + 0.3);   // lintels front and back
            Block(mb, Mat.Timber, fr.Sub(g - gw, g + gw, hf - d + 0.02, hf - d + 0.36), gateTop, gateTop + 0.3);
            if (nFront == 2) { Slab(mb, Mat.Timber, fr.Sub(g - gw, g + gw, hf - d, hf), gateTop + 0.3, false); Mass(cx, fr.Sub(g - gw, g + gw, hf - d, hf).Corners(), gateTop + 0.3, gateTop + 0.3, eFront, 0.3, -1, null, r); }
            cx.Res.Doors.Add((V3.Plan(fr.P(g, hf), fl), V3.Plan(fr.F, 0), 2 * gw));
            // back and side wings, doors to the court
            Mass(cx, fr.Sub(-hs, hs, -hf, -hf + d).Corners(), cx.Base, fl, eBack, r.Range(0.25, 0.5), 2, CourtDoors(2 * hs, r, 2, d), r);
            Mass(cx, fr.Sub(-hs, -hs + d, -hf + d, hf - d).Corners(), cx.Base, fl, eLeft, r.Range(0.2, 0.45), 1, CourtDoors(2 * (hf - d), r, 1), r);
            Mass(cx, fr.Sub(hs - d, hs, -hf + d, hf - d).Corners(), cx.Base, fl, eRight, r.Range(0.2, 0.45), 3, CourtDoors(2 * (hf - d), r, 1), r);

            // a portico before the back wing (and the side wings of a healing court)
            double cw = 2 * (hs - d), cd = 2 * (hf - d), pd = 2.0, pTop = fl + r.Range(2.5, 2.7);
            var court = fr.Sub(-hs + d, hs - d, -hf + d, hf - d);
            if (cd >= 7) Portico(cx, court.Sub(-court.Hs, court.Hs, -court.Hf, -court.Hf + pd), court.F, fl, pTop, r);
            if (healing && cw >= 11 && cd >= 7)
            {
                Portico(cx, court.Sub(-court.Hs, -court.Hs + pd, -court.Hf + pd, court.Hf), court.S, fl, pTop, r);
                Portico(cx, court.Sub(court.Hs - pd, court.Hs, -court.Hf + pd, court.Hf), court.S * -1, fl, pTop, r);
            }
            if (healing && cw >= 6 && cd >= 6) Basin(mb, V3.Plan(court.P(0, Math.Min(0.6, court.Hf - 3)), fl), Math.Min(1.3, Math.Min(cw, cd) * 0.14));
            else if (cw >= 22 && cd >= 18)
            {
                // a very large court holds a hall with a two-column porch, facing the gate
                double hw = Clamp(0.2 * Math.Min(cw, cd), 3.2, 5.2), hl = Clamp(1.7 * hw, 5, cd / 2 - 4.5);
                Hall(cx, court.Sub(-hw, hw, -hl - 0.8, hl - 0.8), fl + 0.15, fl + r.Range(3.6, 4.3), r);
            }
            else if (cw >= 5 && cd >= 5) Block(mb, Mat.Stone, court.Sub(-court.Hs + 0.02, -court.Hs + 0.5, -court.Hf * 0.5, court.Hf * 0.5), fl, fl + 0.45);   // a bench
        }

        /// A footprint too narrow for a court: abutting halls of uneven height along its length, doors to F.
        static void Row(Ctx cx, Frame fr)
        {
            var r = cx.R(3); var b = cx.Site.B; double fl = cx.Floor, hs = fr.Hs, hf = fr.Hf, floorH = r.Range(2.9, 3.2);
            int n = (int)Clamp(Math.Round(2 * hs / r.Range(6, 8.5)), 2, 7); double s0 = -hs; bool first = true;
            for (int k = 0; k < n; k++)
            {
                double s1 = k == n - 1 ? hs : -hs + 2 * hs * (k + 1 + r.Range(-0.18, 0.18)) / n;
                int floors = b.Height >= 5.0 && r.Chance(0.55) ? 2 : 1;
                double eave = fl + floors * floorH + 0.25 + r.Range(-0.3, 0.6), w = s1 - s0, dw = r.Range(1.0, 1.15), u = r.Range(0.3, 0.7) * (w - dw - 1.6) + 0.8;
                var ops = new List<Opening>(); if (w > dw + 1.8) ops.Add(new Opening { U0 = w - u - dw, U1 = w - u, V0 = 0, V1 = r.Range(1.95, 2.05), Door = true });
                Mass(cx, fr.Sub(s0, s1, -hf, hf).Corners(), cx.Base, fl, eave, r.Range(0.2, 0.5), 2, ops, r, null, first);
                first = false; s0 = s1;
            }
        }

        /// A walled court on the real outline, a shrine hall at the back, an altar before it.
        static void Sanctuary(Ctx cx, Frame fr)
        {
            var mb = cx.Mb; var r = cx.R(4); double fl = cx.Floor, wallTop = fl + r.Range(2.2, 2.7);
            mb.Floor(Mat.Ground, cx.Ring, fl);
            var gate = GateEdge(cx.Site, cx.Ring, out double gu);
            var gaps = new List<(int, double, double)>(); double gw = r.Range(0.85, 1.0);
            if (gate >= 0) { gaps.Add((gate, gu - gw, gu + gw)); Threshold(cx, gate, gu, gw, 0.5, wallTop + 0.06, true); }
            RingWall(cx, cx.Ring, 0.5, cx.Base, wallTop, Mat.Wall, gaps, null, true);
            if (fr == null || Math.Min(fr.Hs, fr.Hf) < 2.6) return;
            // keep clear of the court wall
            var inn = fr.Sub(-fr.Hs + 0.9, fr.Hs - 0.9, -fr.Hf + 0.9, fr.Hf - 0.9);
            double hw = Clamp(Math.Min(inn.Hs * 0.55, inn.Hf * 0.45), 1.6, 3.4), hl = Clamp(1.55 * hw, 2.4, inn.Hf * 0.62);
            double off = r.Range(-1, 1) * Math.Max(0, inn.Hs - hw - 1.5) * 0.5;
            var hall = inn.Sub(off - hw, off + hw, -inn.Hf, -inn.Hf + 2 * hl);
            Hall(cx, hall, fl + 0.15, fl + r.Range(3.3, 3.9), r);
            // paved apron and the altar on the shrine's axis
            double room = inn.Hf - (-inn.Hf + 2 * hl);
            if (room > 1.2) Slab(mb, Mat.Stone, inn.Sub(off - hw - 0.4, off + hw + 0.4, -inn.Hf + 2 * hl, Math.Min(inn.Hf, -inn.Hf + 2 * hl + 4.5)), fl + 0.02);
            if (room > 3.2)
            {
                double af = -inn.Hf + 2 * hl + Math.Min(2.6, room * 0.5), aw = r.Range(0.6, 0.75), ad = r.Range(0.4, 0.5);
                Block(mb, Mat.Stone, inn.Sub(off - aw - 0.3, off + aw + 0.3, af - ad - 0.3, af + ad + 0.3), fl, fl + 0.18);
                Block(mb, Mat.Stone, inn.Sub(off - aw, off + aw, af - ad, af + ad), fl + 0.18, fl + r.Range(0.85, 1.0));
                Block(mb, Mat.Stone, inn.Sub(off - aw - 0.06, off + aw + 0.06, af - ad - 0.06, af + ad + 0.06), fl + 1.0, fl + 1.09);
            }
            // a bench against the court wall beside the shrine
            if (inn.Hs - Math.Abs(off) - hw > 1.6) { double side = off <= 0 ? 1 : -1; double s = side * (inn.Hs - 0.25); Block(mb, Mat.Stone, inn.Sub(Math.Min(s - 0.25, s + 0.25), Math.Max(s - 0.25, s + 0.25), -inn.Hf + 0.5, -inn.Hf + Math.Min(2 * inn.Hf - 1, 4)), fl, fl + 0.45); }
        }

        /// Open paved ground with a bench-kerb, stalls and a stepped platform.
        static void Agora(Ctx cx, Frame fr)
        {
            var mb = cx.Mb; var r = cx.R(5); double fl = cx.Floor; var ring = cx.Ring;
            mb.Floor(Mat.Stone, ring, fl);
            // gaps in the kerb at every street side long enough, else at the gate edge
            var gaps = new List<(int, double, double)>();
            for (int i = 0; i < ring.Count; i++)
            {
                var a = ring[i]; var bb = ring[(i + 1) % ring.Count]; double L = (bb - a).Len;
                if (L < 4 || EdgeKindAt(cx.Site, a, bb) != EdgeKind.Front) continue;
                double w = Math.Min(1.6, L * 0.22); gaps.Add((i, L / 2 - w, L / 2 + w));
                cx.Res.Doors.Add((V3.Plan(V2.Lerp(a, bb, 0.5), fl), V3.Plan(OutOf(a, bb), 0), 2 * w));
            }
            if (gaps.Count == 0) { int ge = GateEdge(cx.Site, ring, out double gu); if (ge >= 0) { gaps.Add((ge, gu - 1.2, gu + 1.2)); var a = ring[ge]; var bb = ring[(ge + 1) % ring.Count]; cx.Res.Doors.Add((V3.Plan(a + (bb - a).Norm * gu, fl), V3.Plan(OutOf(a, bb), 0), 2.4)); } }
            RingWall(cx, ring, 0.55, cx.Base, fl + 0.45, Mat.Stone, gaps, null, false);
            if (fr == null || Math.Min(fr.Hs, fr.Hf) < 3) return;
            var lf = fr.Hs >= fr.Hf ? fr : new Frame { C = fr.C, S = fr.F * -1, F = fr.S, Hs = fr.Hf, Hf = fr.Hs };
            // stalls in two lines along the long sides, set in from the kerb
            int want = (int)Clamp(Math.Abs(Geo.Area(ring)) / 90, 2, 6), placed = 0;
            for (int k = 0; k < 8 && placed < want; k++)
            {
                double side = k % 2 == 0 ? 1 : -1, slot = k / 2, f = side * (lf.Hf - 2.2), s = -lf.Hs + 3 + slot * Math.Max(4.6, (2 * lf.Hs - 6) / 3.0) + r.Range(-0.5, 0.5);
                if (lf.Hf < 3.6) { if (side < 0) continue; f = 0; }
                if (s > lf.Hs - 2.2) continue;
                var st = lf.Sub(s - 1.15, s + 1.15, f - 0.8, f + 0.8);
                if (!Clear(ring, st, 0.7)) continue;
                Stall(mb, st, fl, side < 0, Rng.For(cx.Site.B.Id, cx.Seed, Purpose.Props, 500 + k)); placed++;
            }
            // a stepped platform in the middle
            if (lf.Hf >= 5.5)
            {
                double a = Math.Min(1.5, lf.Hf * 0.22);
                Block(mb, Mat.Stone, lf.Sub(-a, a, -a, a), fl, fl + 0.2);
                Block(mb, Mat.Stone, lf.Sub(-a + 0.4, a - 0.4, -a + 0.4, a - 0.4), fl + 0.2, fl + 0.4);
            }
        }

        /// Footprint the rectangle does not reach is closed by a yard wall on the real outline.
        static void Leftover(Ctx cx, Frame rect)
        {
            var r = cx.R(6); double top = cx.Floor + r.Range(1.9, 2.3);
            RingWall(cx, cx.Ring, 0.45, cx.Base, top, Mat.Wall, null, p => rect.Dist(p) < 0.7, true);
        }

        // ---- parts ----

        /// A shrine or court hall: a closed room, and a porch at the F end with two columns between the wall ends.
        static void Hall(Ctx cx, Frame fr, double fl, double eave, Rng r)
        {
            var mb = cx.Mb; double hw = fr.Hs, hl = fr.Hf, pd = Clamp(hl * 0.5, 1.4, 2.3), front = hl - pd;
            Block(mb, Mat.Stone, fr.Sub(-hw, hw, front, hl - 0.3), cx.Floor, fl);                       // porch floor
            Block(mb, Mat.Stone, fr.Sub(-hw + 0.3, hw - 0.3, hl - 0.3, hl), cx.Floor, fl - 0.08);      // its step
            double dw = Math.Min(0.6, hw - 0.7);
            var ops = new List<Opening> { new Opening { U0 = hw - dw, U1 = hw + dw, V0 = 0, V1 = r.Range(2.0, 2.15), Door = true } };
            Mass(cx, fr.Sub(-hw, hw, -hl, front).Corners(), cx.Base, fl, eave, r.Range(0.2, 0.35), 2, ops, r);
            double beam = 0.26, slab = 0.2, top = eave - slab;
            Block(mb, Mat.Wall, fr.Sub(-hw, -hw + 0.42, front, hl - 0.3), cx.Base, top, true);            // wall ends
            Block(mb, Mat.Wall, fr.Sub(hw - 0.42, hw, front, hl - 0.3), cx.Base, top, true);
            double cs = Math.Max(0.45, (hw - 0.42) * 0.42), rad = Clamp(hw * 0.07, 0.13, 0.19);
            if (hw > 1.5) { Post(mb, fr.P(-cs, hl - 0.6), fl, top - beam, rad, false, fr, cx.Far); Post(mb, fr.P(cs, hl - 0.6), fl, top - beam, rad, false, fr, cx.Far); }
            Block(mb, Mat.Timber, fr.Sub(-hw + 0.02, hw - 0.02, hl - 0.78, hl - 0.42), top - beam, top);
            Block(mb, Mat.Roof, fr.Sub(-hw + 0.01, hw - 0.01, front, hl - 0.3), top, eave);
        }

        /// A lean-to portico in a strip: posts along its open side (towards `open`), a beam, a slab roof.
        static void Portico(Ctx cx, Frame strip, V2 open, double fl, double top, Rng r)
        {
            var mb = cx.Mb; bool alongS = Math.Abs(V2.Dot(open, strip.F)) > 0.5;      // posts run along S when the strip opens along F
            double sign = alongS ? Math.Sign(V2.Dot(open, strip.F)) : Math.Sign(V2.Dot(open, strip.S));
            double len = alongS ? strip.Hs : strip.Hf, dep = alongS ? strip.Hf : strip.Hs;
            int np = Math.Max(2, (int)Math.Round((2 * len - 1) / r.Range(2.5, 3.1)) + 1); double rad = r.Range(0.13, 0.16);
            for (int k = 0; k < np; k++)
            {
                double t = -len + 0.5 + (2 * len - 1) * k / (np - 1), e = sign * (dep - 0.3);
                Post(mb, alongS ? strip.P(t, e) : strip.P(e, t), fl, top - 0.22, rad, false, strip, cx.Far);
            }
            double e0 = sign * (dep - 0.45), e1 = sign * (dep - 0.15);
            var beam = alongS ? strip.Sub(-len + 0.1, len - 0.1, Math.Min(e0, e1), Math.Max(e0, e1)) : strip.Sub(Math.Min(e0, e1), Math.Max(e0, e1), -len + 0.1, len - 0.1);
            Block(mb, Mat.Timber, beam, top - 0.22, top);
            Block(mb, Mat.Roof, strip.Sub(-strip.Hs + 0.02, strip.Hs - 0.02, -strip.Hf + 0.02, strip.Hf - 0.02), top, top + 0.16);
        }

        /// A market stall: four posts, a cloth or reed awning, a plank table on two trestles.
        static void Stall(MeshBuilder mb, Frame st, double fl, bool flip, Rng r)
        {
            double h = r.Range(2.0, 2.25); string cover = r.Chance(0.5) ? Mat.Linen : Mat.Reed;
            foreach (var s in new[] { -1.0, 1.0 }) foreach (var f in new[] { -1.0, 1.0 })
                    Block(mb, Mat.Timber, st.Sub(s * (st.Hs - 0.06) - 0.05, s * (st.Hs - 0.06) + 0.05, f * (st.Hf - 0.06) - 0.05, f * (st.Hf - 0.06) + 0.05), fl, fl + h + r.Range(-0.05, 0.05));
            Block(mb, Mat.Timber, st.Sub(-st.Hs, st.Hs, -st.Hf + 0.01, -st.Hf + 0.11), fl + h - 0.12, fl + h - 0.02);
            Block(mb, Mat.Timber, st.Sub(-st.Hs, st.Hs, st.Hf - 0.11, st.Hf - 0.01), fl + h - 0.12, fl + h - 0.02);
            Block(mb, cover, st.Sub(-st.Hs, st.Hs, -st.Hf, st.Hf), fl + h, fl + h + 0.035);
            double tf = (flip ? -1 : 1) * 0.25;
            Block(mb, Mat.Timber, st.Sub(-st.Hs + 0.3, st.Hs - 0.3, tf - 0.32, tf + 0.32), fl + 0.78, fl + 0.83);
            foreach (var s in new[] { -1.0, 1.0 }) Block(mb, Mat.Timber, st.Sub(s * (st.Hs - 0.6) - 0.04, s * (st.Hs - 0.6) + 0.04, tf - 0.28, tf + 0.28), fl, fl + 0.78);
        }

        /// A round stone basin: a kerb ring and dark water inside it.
        static void Basin(MeshBuilder mb, V3 at, double rad)
        {
            mb.Lathe(Mat.Stone, at, new List<V2> { new V2(rad, 0), new V2(rad, 0.5), new V2(rad - 0.22, 0.5), new V2(rad - 0.22, 0.3) }, 20);
            var rim = new List<V2>(); for (int k = 0; k < 20; k++) { double a = -2 * Math.PI * k / 20; rim.Add(new V2(at.X + Math.Cos(a) * (rad - 0.22), at.Z + Math.Sin(a) * (rad - 0.22))); }
            mb.Floor(Mat.Dark, rim, at.Y + 0.3);
        }

        /// A post on a stone base: a timber shaft that narrows downwards under a cushion and a square
        /// cap, or a square stone pier.
        static void Post(MeshBuilder mb, V2 at, double y0, double y1, double rad, bool stone, Frame fr, bool far)
        {
            var o = V3.Plan(at, y0); double h = y1 - y0; var s = V3.Plan(fr.S, 0); var f = V3.Plan(fr.F, 0);
            if (far) { mb.Box(stone ? Mat.Stone : Mat.Timber, o + Up * (h / 2), s, Up, f, rad, h / 2, rad, false); return; }
            if (stone)
            {
                mb.Box(Mat.Stone, o + Up * 0.07, s, Up, f, rad + 0.09, 0.07, rad + 0.09);
                mb.Box(Mat.Stone, o + Up * (h / 2), s, Up, f, rad, h / 2, rad, false);
                mb.Box(Mat.Stone, o + Up * (h - 0.06), s, Up, f, rad + 0.07, 0.06, rad + 0.07);
                return;
            }
            mb.Lathe(Mat.Stone, o, new List<V2> { new V2(rad * 1.75, 0), new V2(rad * 1.75, 0.14), new V2(rad * 0.7, 0.14) }, 12);
            mb.Lathe(Mat.Timber, o, new List<V2> { new V2(rad * 0.78, 0.14), new V2(rad, h - 0.3), new V2(rad * 1.5, h - 0.2), new V2(rad * 1.55, h - 0.13), new V2(rad * 1.3, h - 0.12) }, 12);
            mb.Box(Mat.Timber, o + Up * (h - 0.06), s, Up, f, rad * 1.7, 0.06, rad * 1.7);
        }

        /// A stone threshold in a gap of the ring wall, two piers and a timber lintel when it is a gate.
        static void Threshold(Ctx cx, int edge, double u, double gw, double thick, double top, bool gate)
        {
            var a = cx.Ring[edge]; var b = cx.Ring[(edge + 1) % cx.Ring.Count]; var dir = (b - a).Norm; var inw = OutOf(a, b) * -1;
            var fr = new Frame { C = a + dir * u + inw * (thick / 2 + 0.01), S = dir, F = inw, Hs = gw, Hf = thick / 2 };
            if (V2.Cross(fr.S, fr.F) < 0) fr.S = fr.S * -1;
            Block(cx.Mb, Mat.Stone, fr, cx.Base, cx.Floor + 0.02);
            cx.Res.Doors.Add((V3.Plan(a + dir * u, cx.Floor), V3.Plan(inw * -1, 0), 2 * gw));
            if (!gate) return;
            Block(cx.Mb, Mat.Timber, fr.Sub(-gw - 0.4, gw + 0.4, -fr.Hf + 0.03, fr.Hf - 0.03), top - 0.3, top);
            Block(cx.Mb, Mat.Timber, fr.Sub(-gw, gw, -fr.Hf + 0.1, fr.Hf - 0.1), top - 0.42, top - 0.3);
        }

        /// A closed room: walls on the four sides of a counter-clockwise quad with openings on one
        /// side, a flat roof and a low parapet. `door` is the side with the openings (0 the first edge).
        static void Mass(Ctx cx, List<V2> q, double y0, double floor, double eave, double parapet, int door, List<Opening> ops, Rng r, List<Opening> back = null, bool record = false)
        {
            var mb = cx.Mb; double top = eave + parapet;
            for (int k = 0; k < 4; k++)
            {
                var a = q[k]; var b = q[(k + 1) % 4];
                var use = k == door ? ops : back != null && k == (door + 2) % 4 ? back : null;
                Wall(cx, a, b, y0, floor, top, use, r, record && k == door);
            }
            mb.Floor(Mat.Roof, q, eave);
            var inn = Inset(q, 0.3);
            if (inn == null || parapet < 0.05) return;
            for (int k = 0; k < 4; k++)
            {
                int n = (k + 1) % 4; var inw = V3.Plan(OutOf(q[k], q[n]) * -1, 0);
                QuadOut(mb, Mat.Wall, V3.Plan(inn[k], eave), V3.Plan(inn[n], eave), V3.Plan(inn[n], top), V3.Plan(inn[k], top), inw);
                QuadOut(mb, Mat.Wall, V3.Plan(q[k], top), V3.Plan(q[n], top), V3.Plan(inn[n], top), V3.Plan(inn[k], top), Up);
            }
        }

        /// One wall face from a to b (outside to the right), with deep openings under timber lintels.
        static void Wall(Ctx cx, V2 a, V2 b, double y0, double floor, double y1, List<Opening> ops, Rng r, bool record)
        {
            var mb = cx.Mb; var dir = (b - a).Norm; var o = OutOf(a, b); double L = (b - a).Len;
            var outward = V3.Plan(o, 0); var along = V3.Plan(dir, 0);
            V3 Pt(double u, double y, double off) => V3.Plan(a + dir * u + o * off, y);
            var us = new SortedSet<double> { 0, L }; var vs = new SortedSet<double> { y0, y1 };
            var list = new List<Opening>();
            if (ops != null) foreach (var op in ops) if (op.U0 > 0.35 && op.U1 < L - 0.35 && floor + op.V1 < y1 - 0.5) { list.Add(op); us.Add(op.U0); us.Add(op.U1); vs.Add(floor + op.V0); vs.Add(floor + op.V1); }
            var U = new List<double>(us); var V = new List<double>(vs);
            for (int i = 0; i + 1 < U.Count; i++) for (int j = 0; j + 1 < V.Count; j++)
                {
                    double uc = (U[i] + U[i + 1]) / 2, vc = (V[j] + V[j + 1]) / 2; bool hole = false;
                    foreach (var op in list) if (uc > op.U0 && uc < op.U1 && vc > floor + op.V0 && vc < floor + op.V1) { hole = true; break; }
                    if (hole || U[i + 1] - U[i] < 1e-4 || V[j + 1] - V[j] < 1e-4) continue;
                    GridOut(mb, Mat.Wall, Pt(U[i], V[j], 0), Pt(U[i + 1], V[j], 0), Pt(U[i + 1], V[j + 1], 0), Pt(U[i], V[j + 1], 0), outward, cx.Cell);
                }
            foreach (var op in list)
            {
                double d = op.Door ? 0.42 : 0.36, v0 = floor + op.V0, v1 = floor + op.V1, w = op.U1 - op.U0;
                QuadOut(mb, Mat.Wall, Pt(op.U0, v0, 0), Pt(op.U0, v0, -d), Pt(op.U0, v1, -d), Pt(op.U0, v1, 0), along);
                QuadOut(mb, Mat.Wall, Pt(op.U1, v0, 0), Pt(op.U1, v0, -d), Pt(op.U1, v1, -d), Pt(op.U1, v1, 0), along * -1);
                QuadOut(mb, Mat.Timber, Pt(op.U0, v1, 0), Pt(op.U1, v1, 0), Pt(op.U1, v1, -d), Pt(op.U0, v1, -d), Up * -1);
                QuadOut(mb, Mat.Stone, Pt(op.U0, v0, 0), Pt(op.U1, v0, 0), Pt(op.U1, v0, -d), Pt(op.U0, v0, -d), Up);
                QuadOut(mb, op.Door && r.Chance(0.6) ? Mat.Door : Mat.Dark, Pt(op.U0, v0, -d), Pt(op.U1, v0, -d), Pt(op.U1, v1, -d), Pt(op.U0, v1, -d), outward);
                // a heavy lintel let into the wall, flush with its face
                double ext = Math.Min(r.Range(0.25, 0.4), Math.Min(op.U0, L - op.U1) - 0.05), lh = r.Range(0.2, 0.26);
                mb.Box(Mat.Timber, Pt((op.U0 + op.U1) / 2, v1 + lh / 2, -0.15), along, Up, outward, w / 2 + ext, lh / 2, 0.14);
                if (record && op.Door) cx.Res.Doors.Add((Pt((op.U0 + op.U1) / 2, v0, 0), outward, w));
            }
        }

        /// Doors along a court-facing wall of length L (u runs from the wall's first corner).
        static List<Opening> CourtDoors(double L, Rng r, int min, double skipEnds = 0)
        {
            var ops = new List<Opening>(); double usable = L - 2 * skipEnds;
            int n = Math.Max(min, (int)Math.Round(usable / r.Range(5.5, 7.5)));
            for (int k = 0; k < n; k++)
            {
                double w = r.Range(0.95, 1.15), u = skipEnds + usable * (k + 0.5) / n + r.Range(-0.5, 0.5);
                if (u - w / 2 < skipEnds + 0.6 || u + w / 2 > L - skipEnds - 0.6) continue;
                ops.Add(new Opening { U0 = u - w / 2, U1 = u + w / 2, V0 = 0, V1 = r.Range(1.9, 2.05), Door = true });
            }
            return ops;
        }

        /// A few small high windows on a street wall of length L.
        static List<Opening> Windows(double L, int floors, double floorH, Rng r)
        {
            var ops = new List<Opening>(); int n = (int)(L / r.Range(4.5, 7));
            for (int k = 0; k < n; k++)
            {
                if (!r.Chance(0.7)) continue;
                double u = L * (k + 0.5) / n + r.Range(-0.6, 0.6), v = (floors == 2 ? floorH : 0) + r.Range(1.5, 1.8);
                ops.Add(new Opening { U0 = u - 0.22, U1 = u + 0.22, V0 = v, V1 = v + 0.5 });
            }
            return ops;
        }

        /// A wall of some thickness standing on the ring, its outer face on the real outline.
        /// `gaps` are openings (edge, from, to in metres); `skip` leaves out stretches the design already closes.
        static void RingWall(Ctx cx, List<V2> ring, double thick, double y0, double y1, string mat, List<(int edge, double u0, double u1)> gaps, Func<V2, bool> skip, bool grid)
        {
            var mb = cx.Mb; int n = ring.Count; var inn = Inset(ring, thick);
            for (int i = 0; i < n; i++)
            {
                var a = ring[i]; var b = ring[(i + 1) % n]; double L = (b - a).Len; if (L < 0.05) continue;
                var dir = (b - a).Norm; var o = V3.Plan(OutOf(a, b), 0);
                // the stretches to build: the edge less its gaps (cut exactly) and skipped runs (sampled)
                var runs = new List<(double, double)> { (0, L) };
                if (gaps != null) foreach (var g in gaps)
                    {
                        if (g.edge != i) continue;
                        var next = new List<(double, double)>();
                        foreach (var (r0, r1) in runs)
                        {
                            if (g.u1 <= r0 || g.u0 >= r1) { next.Add((r0, r1)); continue; }
                            if (g.u0 > r0) next.Add((r0, g.u0));
                            if (g.u1 < r1) next.Add((g.u1, r1));
                        }
                        runs = next;
                    }
                if (skip != null)
                {
                    var next = new List<(double, double)>();
                    foreach (var (r0, r1) in runs)
                    {
                        int m = Math.Max(1, (int)Math.Ceiling((r1 - r0) / 0.5)); double start = -1;
                        for (int k = 0; k <= m; k++)
                        {
                            bool keep = k < m && !skip(a + dir * (r0 + (r1 - r0) * (k + 0.5) / m));
                            double u = r0 + (r1 - r0) * k / m;
                            if (keep && start < 0) start = u;
                            if (!keep && start >= 0) { next.Add((start, u)); start = -1; }
                        }
                    }
                    runs = next;
                }
                foreach (var (ua, ub) in runs)
                {
                    if (ub - ua < 0.45) continue;
                    V2 A = a + dir * ua, B = a + dir * ub;
                    if (grid) GridOut(mb, mat, V3.Plan(A, y0), V3.Plan(B, y0), V3.Plan(B, y1), V3.Plan(A, y1), o, cx.Cell);
                    else QuadOut(mb, mat, V3.Plan(A, y0), V3.Plan(B, y0), V3.Plan(B, y1), V3.Plan(A, y1), o);
                    if (inn == null) { QuadOut(mb, mat, V3.Plan(A, y0), V3.Plan(B, y0), V3.Plan(B, y1), V3.Plan(A, y1), o * -1); continue; }
                    V2 ia = V2.Lerp(inn[i], inn[(i + 1) % n], ua / L), ib = V2.Lerp(inn[i], inn[(i + 1) % n], ub / L);
                    QuadOut(mb, mat, V3.Plan(ia, y0), V3.Plan(ib, y0), V3.Plan(ib, y1), V3.Plan(ia, y1), o * -1);
                    QuadOut(mb, mat, V3.Plan(A, y1), V3.Plan(B, y1), V3.Plan(ib, y1), V3.Plan(ia, y1), Up);
                    var al = V3.Plan(dir, 0);
                    if (ua > 1e-6) QuadOut(mb, mat, V3.Plan(A, y0), V3.Plan(ia, y0), V3.Plan(ia, y1), V3.Plan(A, y1), al * -1);
                    if (ub < L - 1e-6) QuadOut(mb, mat, V3.Plan(B, y0), V3.Plan(ib, y0), V3.Plan(ib, y1), V3.Plan(B, y1), al);
                }
            }
        }

        /// The edge the entrance goes in (the longest street front, else the longest edge that is not a
        /// party wall, else the longest) and the distance along it.
        static int GateEdge(Site site, List<V2> ring, out double u)
        {
            int best = -1; double score = -1;
            for (int i = 0; i < ring.Count; i++)
            {
                var a = ring[i]; var b = ring[(i + 1) % ring.Count]; double L = (b - a).Len; if (L < 2.6) continue;
                var kind = EdgeKindAt(site, a, b);
                double s = L + (kind == EdgeKind.Front ? 1000 : kind == EdgeKind.Side ? 500 : 0);
                if (s > score) { score = s; best = i; }
            }
            u = best < 0 ? 0 : (ring[(best + 1) % ring.Count] - ring[best]).Len / 2;
            return best;
        }

        /// The plan's kind for the edge a stretch of the cleaned ring lies on.
        static EdgeKind EdgeKindAt(Site site, V2 a, V2 b)
        {
            var m = V2.Lerp(a, b, 0.5); Edge best = null; double bd = 0.5;
            foreach (var e in site.Edges) { if (e.Length < 0.05) continue; var d = Geo.SegDist(m, e.A, e.B, out _); if (d < bd) { bd = d; best = e; } }
            return best == null ? EdgeKind.Side : best.Kind;
        }

        // ---- geometry helpers ----

        /// Outward normal of an edge of a counter-clockwise ring (outside is to the right).
        static V2 OutOf(V2 a, V2 b) { var d = (b - a).Norm; return new V2(d.Y, -d.X); }
        static double Clamp(double x, double lo, double hi) => hi < lo ? lo : x < lo ? lo : x > hi ? hi : x;
        static double Clamp01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;

        static void QuadOut(MeshBuilder mb, string mat, V3 a, V3 b, V3 c, V3 d, V3 want)
        {
            if (V3.Dot(V3.Cross(b - a, d - a), want) >= 0) mb.Quad(mat, a, b, c, d); else mb.Quad(mat, b, a, d, c);
        }
        static void GridOut(MeshBuilder mb, string mat, V3 a, V3 b, V3 c, V3 d, V3 want, double cell)
        {
            if (V3.Dot(V3.Cross(b - a, d - a), want) >= 0) mb.Grid(mat, a, b, c, d, cell); else mb.Grid(mat, b, a, d, c, cell);
        }
        /// A box filling a frame between two heights. `grid` subdivides nothing here; walls use it for a closed bottom-less block.
        static void Block(MeshBuilder mb, string mat, Frame fr, double y0, double y1, bool wall = false)
        {
            if (fr.Hs < 0.005 || fr.Hf < 0.005 || y1 - y0 < 0.005) return;
            mb.Box(mat, V3.Plan(fr.C, (y0 + y1) / 2), V3.Plan(fr.S, 0), Up, V3.Plan(fr.F, 0), fr.Hs, (y1 - y0) / 2, fr.Hf, !wall);
        }
        /// A flat rectangle at a height, facing up (or down).
        static void Slab(MeshBuilder mb, string mat, Frame fr, double y, bool up = true)
        {
            if (fr.Hs < 0.005 || fr.Hf < 0.005) return;
            var c = fr.Corners();
            QuadOut(mb, mat, V3.Plan(c[0], y), V3.Plan(c[1], y), V3.Plan(c[2], y), V3.Plan(c[3], y), up ? Up : Up * -1);
        }

        /// The ring without doubled or collinear corners. Only corners that lie on the line between
        /// their neighbours are dropped, so the outline does not move.
        static List<V2> Clean(List<V2> ring)
        {
            var r = Geo.Ccw(ring); bool again = true;
            while (again && r.Count > 3)
            {
                again = false;
                for (int i = 0; i < r.Count && r.Count > 3; i++)
                {
                    var p = r[(i + r.Count - 1) % r.Count]; var q = r[i]; var n = r[(i + 1) % r.Count];
                    if ((q - p).Len < 0.05 || (Geo.SegDist(q, p, n, out double t) < 0.02 && t > 0 && t < 1)) { r.RemoveAt(i); again = true; i--; }
                }
            }
            return r;
        }

        /// The ring moved inwards by d (mitred corners), or null where that does not give a sound ring
        /// (a corner too sharp, an edge too short, a neck too narrow).
        static List<V2> Inset(List<V2> r, double d)
        {
            int n = r.Count; if (n < 3) return null;
            var o = new List<V2>();
            for (int i = 0; i < n; i++)
            {
                var p = r[(i + n - 1) % n]; var q = r[i]; var x = r[(i + 1) % n];
                var n0 = OutOf(p, q) * -1; var n1 = OutOf(q, x) * -1; double k = 1 + V2.Dot(n0, n1);
                if (k < 0.2) return null;
                o.Add(q + (n0 + n1) * (d / k));
            }
            if (Geo.Area(o) <= 0) return null;
            for (int i = 0; i < n; i++)
            {
                if (V2.Dot(o[(i + 1) % n] - o[i], r[(i + 1) % n] - r[i]) <= 0) return null;
                if (!Geo.Inside(r, o[i])) return null;
                for (int j = 0; j < n; j++) if (Geo.SegDist(o[i], r[j], r[(j + 1) % n], out _) < d * 0.8) return null;
                for (int j = i + 2; j < n; j++) { if (i == 0 && j == n - 1) continue; if (Crosses(o[i], o[(i + 1) % n], o[j], o[(j + 1) % n])) return null; }
            }
            return o;
        }
        static bool Crosses(V2 a, V2 b, V2 c, V2 d)
        {
            double d1 = V2.Cross(b - a, c - a), d2 = V2.Cross(b - a, d - a), d3 = V2.Cross(d - c, a - c), d4 = V2.Cross(d - c, b - c);
            return d1 * d2 < 0 && d3 * d4 < 0;
        }

        /// True if the frame, grown by `margin`, lies wholly inside the ring.
        static bool Clear(List<V2> ring, Frame fr, double margin)
        {
            double hs = fr.Hs + margin, hf = fr.Hf + margin;
            foreach (var p in ring) { var d = p - fr.C; if (Math.Abs(V2.Dot(d, fr.S)) < hs - 0.004 && Math.Abs(V2.Dot(d, fr.F)) < hf - 0.004) return false; }
            var c = new[] { fr.P(-hs, -hf), fr.P(hs, -hf), fr.P(hs, hf), fr.P(-hs, hf) };
            for (int k = 0; k < 4; k++)
            {
                var a = c[k]; var b = c[(k + 1) % 4]; int m = Math.Max(2, (int)Math.Ceiling((b - a).Len / 0.3));
                for (int i = 0; i < m; i++)
                {
                    var p = V2.Lerp(a, b, (double)i / m);
                    if (Geo.Inside(ring, p)) continue;
                    double e = 1e18; for (int j = 0; j < ring.Count; j++) e = Math.Min(e, Geo.SegDist(p, ring[j], ring[(j + 1) % ring.Count], out _));
                    if (e > 0.004) return false;
                }
            }
            return true;
        }

        /// The largest rectangle squared to `ax` that fits inside the ring: found on a grid of cells,
        /// then each side pushed out until it touches the outline. Null if nothing over 3 m fits.
        static Frame Inscribed(List<V2> ring, V2 ax)
        {
            var ay = ax.Perp; double x0 = 1e18, x1 = -1e18, y0 = 1e18, y1 = -1e18;
            foreach (var p in ring) { double x = V2.Dot(p, ax), y = V2.Dot(p, ay); x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
            int nx = (int)Clamp(Math.Ceiling((x1 - x0) / 0.6), 3, 40), ny = (int)Clamp(Math.Ceiling((y1 - y0) / 0.6), 3, 40);
            double cx = (x1 - x0) / nx, cy = (y1 - y0) / ny; if (cx < 1e-6 || cy < 1e-6) return null;
            var ok = new bool[nx, ny]; var fs = new[] { 0.08, 0.5, 0.92 };
            for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++)
                {
                    bool all = true;
                    foreach (var fu in fs) { foreach (var fv in fs) if (!Geo.Inside(ring, ax * (x0 + (i + fu) * cx) + ay * (y0 + (j + fv) * cy))) { all = false; break; } if (!all) break; }
                    ok[i, j] = all;
                }
            var h = new int[nx]; double best = 0; int bi0 = 0, bi1 = 0, bj0 = 0, bj1 = 0;
            for (int j = 0; j < ny; j++)
            {
                for (int i = 0; i < nx; i++) h[i] = ok[i, j] ? h[i] + 1 : 0;
                for (int i0 = 0; i0 < nx; i0++)
                {
                    int mh = int.MaxValue;
                    for (int i1 = i0; i1 < nx; i1++)
                    {
                        mh = Math.Min(mh, h[i1]); if (mh == 0) break;
                        double a = (i1 - i0 + 1) * cx * mh * cy;
                        if (a > best + 1e-9) { best = a; bi0 = i0; bi1 = i1; bj1 = j; bj0 = j - mh + 1; }
                    }
                }
            }
            if (best <= 0) return null;
            double ax0 = x0 + bi0 * cx, ax1 = x0 + (bi1 + 1) * cx, ay0 = y0 + bj0 * cy, ay1 = y0 + (bj1 + 1) * cy;
            Frame Make() => new Frame { C = ax * ((ax0 + ax1) / 2) + ay * ((ay0 + ay1) / 2), S = ax, F = ay, Hs = (ax1 - ax0) / 2, Hf = (ay1 - ay0) / 2 };
            for (int t = 0; t < 10 && !Clear(ring, Make(), 0); t++) { ax0 += 0.2; ax1 -= 0.2; ay0 += 0.2; ay1 -= 0.2; if (ax1 - ax0 < 3 || ay1 - ay0 < 3) return null; }
            if (!Clear(ring, Make(), 0)) return null;
            // push each side out to the outline
            for (int round = 0; round < 2; round++)
                for (int side = 0; side < 4; side++)
                {
                    double lo = 0, hi = side < 2 ? cx * 1.5 : cy * 1.5; double sx0 = ax0, sx1 = ax1, sy0 = ay0, sy1 = ay1;
                    for (int it = 0; it < 9; it++)
                    {
                        double mid = (lo + hi) / 2; ax0 = sx0; ax1 = sx1; ay0 = sy0; ay1 = sy1;
                        if (side == 0) ax0 -= mid; else if (side == 1) ax1 += mid; else if (side == 2) ay0 -= mid; else ay1 += mid;
                        if (Clear(ring, Make(), 0)) lo = mid; else hi = mid;
                    }
                    ax0 = sx0; ax1 = sx1; ay0 = sy0; ay1 = sy1;
                    lo = Math.Max(0, lo - 0.006);   // Clear allows 4 mm: stay inside the outline
                    if (side == 0) ax0 -= lo; else if (side == 1) ax1 += lo; else if (side == 2) ay0 -= lo; else ay1 += lo;
                }
            if (ax1 - ax0 < 3 || ay1 - ay0 < 3) return null;
            return Make();
        }
    }
}
