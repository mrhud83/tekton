// The fictional land beyond the map. Never places anything on the mapped town and never reshapes its ground.
using System;
using System.Collections.Generic;

namespace Tekton
{
    /// The fictional land beyond the map (docs/LANDSCAPE.md). Everything is laid out from the street's
    /// axis, the open side and the seed, in bearings measured from straight ahead of the street camera:
    ///  - a crag with a walled citadel a few hundred metres past the town's edge, on the bearing where the
    ///    town's own roofs leave the lowest skyline, and high enough to stand clear of that skyline;
    ///  - scrub hills from the citadel round the open side and behind, rising to mountains inland;
    ///  - the sea ahead and on the built side, below every height the map holds, with islands and a far
    ///    coast across the water.
    /// The land mesh carries weights for one blended material: x rock, y bush, z tone.
    public sealed partial class Landscape
    {
        readonly HeightField hf; readonly Plan plan; readonly V2 c, ax, side; readonly double R, g0; readonly ValueNoise nz; readonly Rng r; readonly ulong seed;
        /// The radius Town.cs builds the simplified town to. The fiction does not start here: it starts at
        /// the mapped extent (`Rim`), which is measured from the map itself.
        public const double Town = 450;
        readonly double[] rim = new double[720], soft = new double[720]; double rimMin, rimMax;
        public readonly double Sea;
        /// Plan position of the citadel, the height of its rock platform, and its bearing (radians from the axis toward the open side).
        public readonly V2 CitadelAt; public readonly double CitadelTop, CitadelBearing;
        /// Where the street camera stands (the near end of the stretch) and its eye height.
        public readonly V2 Eye; public readonly double EyeY;
        readonly V2 view, tang;                      // the crag's own axes: into its front face, and along it
        readonly double cliffH, gateAng, coast; readonly double windX, windY; readonly V2 sunTo;
        const double Rx = 135, Ry = 62;               // the platform's half sizes along its face and through it
        const double Deg = Math.PI / 180;

        public Landscape(Plan plan, Slice slice, ulong seed, double R, double sideSign)
        {
            this.plan = plan; hf = plan.World.Height; c = slice.Centre; ax = slice.Dir; side = slice.Dir.Perp * (-sideSign); this.R = R; this.seed = seed;
            g0 = hf.At(c); nz = new ValueNoise(seed ^ 0xA6E1); r = Rng.For("land", seed, Purpose.Structure);
            Eye = c - ax * ((slice.S1 - slice.S0) / 2 + 2); EyeY = hf.At(Eye) + 1.62;

            // the sea lies below every height the map holds, so no mapped ground is ever under water
            double lowest = g0; for (int i = 0; i < hf.N * hf.N && hf.D != null; i++) lowest = Math.Min(lowest, hf.D[i] * hf.Q);
            Sea = Math.Min(lowest - 0.8, g0 - 3);
            coast = r.Range(45, 70);   // metres beyond the map's edge
            MeasureRim(); SoftenRim(); MeasureOpen();
            { double wa = r.Range(0, 2 * Math.PI); windX = Math.Cos(wa); windY = Math.Sin(wa); }

            // the citadel's bearing: the middle of the widest gap in the town's roofline between 10 degrees
            // to the built side and 30 to the open side (the street's own vista, or a break between houses),
            // a degree toward the open side, so the crag closes the view the street already has; with no
            // gap 6 degrees wide, the lowest roofline near 14 degrees
            double best = 1e9, bearing = 14 * Deg; int run = 0, gap = 0, gapEnd = 0;
            for (int deg = -10; deg <= 31; deg++)
            {
                if (deg <= 30 && Skyline(deg * Deg) < 2 * Deg) run++;
                else { if (run > gap) { gap = run; gapEnd = deg - 1; } run = 0; }
            }
            // With a gap, its built-side two thirds are the street's view to the sea (docs/LANDSCAPE.md) and
            // the crag stands at its open-side end, far enough over that its sea cliff edges the view.
            if (gap >= 6) { corr0 = (gapEnd - gap + 1) * Deg; corr1 = (gapEnd - gap / 3.0) * Deg; bearing = corr1 + 17 * Deg; }
            else for (int deg = -3; deg <= 30; deg++)
                {
                    double win = 0; for (int k = -4; k <= 4; k++) win = Math.Max(win, Skyline((deg + k) * Deg));
                    double cost = Math.Max(0, win / Deg - 5) * 2 + Math.Abs(deg - 14) * 0.15;
                    if (cost < best) { best = cost; bearing = deg * Deg; }
                }
            // the roofline the crag must clear: the highest within its own width
            double sky = 0; for (int k = -9; k <= 9; k++) sky = Math.Max(sky, Skyline(bearing + k * Deg));
            CitadelBearing = bearing;
            var toCit = (ax * Math.Cos(bearing) + side * Math.Sin(bearing)).Norm;
            // the crag's long face is turned up to 38 degrees from square-on toward the sun's side, so the
            // street sees it three-quarter and lit (the sun stands 55 degrees off the street's heading, as in Town)
            double az = Math.Atan2(ax.Y, ax.X) - 55 * Deg; var toSun = new V2(Math.Cos(az), Math.Sin(az));
            V2 Turn(V2 v, double a) => new V2(v.X * Math.Cos(a) - v.Y * Math.Sin(a), v.X * Math.Sin(a) + v.Y * Math.Cos(a));
            V2 va = Turn(toCit, 38 * Deg), vb = Turn(toCit, -38 * Deg);
            view = V2.Dot(va * -1, toSun) > V2.Dot(vb * -1, toSun) ? va : vb; tang = view.Perp;
            // far enough that the whole crag stands outside the town, whatever the bearing
            // 600-680 m from the eye, where a crag this size fills a fifth of the street frame; further if the
            // map reaches further: the platform and its cliff must stand wholly beyond the map's edge
            double dist = r.Range(600, 680);
            for (; dist < 20000; dist += 10)
            {
                CitadelAt = Eye + toCit * dist; bool clear = true;
                for (int i = 0; i < 36 && clear; i++) { var q = CragPoint(2 * Math.PI * i / 36, 1.55) - c; if (q.Len < Rim(q) + 25) clear = false; }
                if (clear) break;
            }
            // high enough that the foot of its walls clears the skyline by 1.2 degrees and stands at least
            // 7 degrees above eye level; never a tower of rock: 70 to 175 m above the street
            double need = Math.Max(7 * Deg, Math.Min(9.5 * Deg, sky + 1.2 * Deg));
            CitadelTop = Math.Max(g0 + 70, Math.Min(g0 + 112, EyeY + (CitadelAt - Eye).Len * Math.Tan(need)));
            cliffH = r.Range(36, 50);
            // the gate looks to the landward saddle: round the open side, away from the sea
            // (crag angles: 0 along `tang`, -90 degrees toward the eye)
            gateAng = Math.Atan2(-0.3, V2.Dot(side, tang) > 0 ? 0.95 : -0.95);
            sunTo = toSun; SetInland(); Erode(); FillCrater(); MakeIsles(); FindHarbour(); ShoreStacks(); FindMagic(); Magic.Add(("steam", Vent)); FindViews(); FindAscent(); FindStand();
            if (Environment.GetEnvironmentVariable("TEKTON_SHORE_OUT") is string shoreFile) WriteShore(shoreFile);
            if (Environment.GetEnvironmentVariable("TEKTON_LAND_DEBUG") != null)
            {
                for (int deg = -8; deg <= 34; deg += 2) Console.Error.WriteLine($"skyline {deg}: {Skyline(deg * Deg) / Deg:0.0}");
                foreach (double bb in new[] { -4.0, 0, 4 }) { var dd = ax * Math.Cos(bb * Deg) + side * Math.Sin(bb * Deg); var line = $"profile {bb}:"; for (double t = 60; t < 1300; t *= 1.25) line += $" {t:0}:{Height(c + dd * t) - g0:0.0}"; Console.Error.WriteLine(line); }
                int onMap = 0, feats = 0;
                void Check(V2 q) { feats++; if (Math.Abs(Height(q) - hf.At(q)) > 1e-9 || CragE(q, out _) < 5.2 && (q - c).Len > Rim(q - c)) onMap++; }
                foreach (var b in plan.World.Buildings) foreach (var q in b.Ring) Check(q);
                foreach (var st in plan.World.Streets) foreach (var q in st.Line) Check(q);
                Console.Error.WriteLine($"mapped points with reshaped ground: {onMap} of {feats}");
                Console.Error.WriteLine($"citadel file {CitadelAt.X - c.X:0.0} {CitadelTop - g0:0.0} {-(CitadelAt.Y - c.Y):0.0}");
                if (HarbourOn) Console.Error.WriteLine($"harbour file {HarbourAt.X - c.X:0.0} {Sea - g0:0.0} {-(HarbourAt.Y - c.Y):0.0} out {HarbourOut.X:0.000} {-HarbourOut.Y:0.000}");
                foreach (var mg in Magic) Console.Error.WriteLine($"magic {mg.kind} file {mg.at.X - c.X:0.0} {mg.at.Y - g0:0.0} {-(mg.at.Z - c.Y):0.0}");
                Console.Error.WriteLine($"isles {isles.Count} arches {arches.Count} harbour {HarbourOn} corridor {corr0 / Deg:0.0}..{corr1 / Deg:0.0} magic {Magic.Count}");
                Console.Error.WriteLine($"citadel bearing {bearing / Deg:0} gap {gap} skyline {sky / Deg:0.0} top +{CitadelTop - g0:0} m at {(CitadelAt - Eye).Len:0} m, rim {rimMin:0}-{rimMax:0}, ahead {Rim(ax):0}, sea {Sea - g0:0.0}, coast {coast:0}");
            }
        }

        /// The elevation angle (radians, from the eye) of the town's roofline along a bearing.
        double Skyline(double bearing)
        {
            var d = (ax * Math.Cos(bearing) + side * Math.Sin(bearing)).Norm; double top = 0;
            foreach (var b in plan.World.Buildings)
            {
                var ring = b.Ring; double hit = 1e9;
                for (int i = 0; i < ring.Count; i++)
                {
                    var p = ring[i] - Eye; var e = ring[(i + 1) % ring.Count] - ring[i];
                    double den = V2.Cross(d, e); if (Math.Abs(den) < 1e-9) continue;
                    double t = V2.Cross(p, e) / den, u = V2.Cross(p, d) / den;
                    if (t > 3 && u >= 0 && u <= 1) hit = Math.Min(hit, t);
                }
                if (hit > 1e8) continue;
                double roof = hf.At(Geo.Centroid(ring)) + (b.Height >= 5 && !b.Small ? 8.0 : 4.8);
                top = Math.Max(top, Math.Atan2(roof - EyeY, hit));
            }
            return top;
        }

        /// The mapped extent, direction by direction from the slice's centre: the furthest of the world
        /// square's edge and any building or street point within a degree and a half of that bearing,
        /// plus 15 m, and never inside the slice's own ground disc. Everything fictional starts beyond it.
        void MeasureRim()
        {
            int n = rim.Length; var raw = new double[n]; double half = plan.World.Half;
            for (int i = 0; i < n; i++)
            {
                double a = 2 * Math.PI * i / n, dx = Math.Cos(a), dy = Math.Sin(a), t = 1e9;
                // where the ray leaves the world square (0 if the centre is outside it)
                if (Math.Abs(c.X) <= half && Math.Abs(c.Y) <= half)
                {
                    if (dx > 1e-9) t = Math.Min(t, (half - c.X) / dx); else if (dx < -1e-9) t = Math.Min(t, (-half - c.X) / dx);
                    if (dy > 1e-9) t = Math.Min(t, (half - c.Y) / dy); else if (dy < -1e-9) t = Math.Min(t, (-half - c.Y) / dy);
                }
                else t = 0;
                raw[i] = t;
            }
            void Mark(V2 p) { var d = p - c; int i = (int)Math.Floor((Math.Atan2(d.Y, d.X) / (2 * Math.PI) + 1) * n) % n; raw[i] = Math.Max(raw[i], d.Len); }
            foreach (var b in plan.World.Buildings) foreach (var p in b.Ring) Mark(p);
            foreach (var st in plan.World.Streets) for (int i = 0; i < st.Line.Count; i++) { Mark(st.Line[i]); if (i > 0) for (double t = 0.2; t < 1; t += 0.2) Mark(V2.Lerp(st.Line[i - 1], st.Line[i], t)); }
            foreach (var l in plan.World.Lots) foreach (var p in l.Ring) Mark(p);
            foreach (var t in plan.World.Trees) Mark(t.At);
            rimMin = 1e9; rimMax = 0;
            for (int i = 0; i < n; i++)
            {
                double m = 0; for (int k = -3; k <= 3; k++) m = Math.Max(m, raw[(i + k + n) % n]);
                rim[i] = Math.Max(m + 15, R + 30); rimMin = Math.Min(rimMin, rim[i]); rimMax = Math.Max(rimMax, rim[i]);
            }
        }
        /// The mapped extent with its corners and straight sides worn off: an outline that never comes inside `Rim`.
        void SoftenRim()
        {
            int n = rim.Length; var top = new double[n];
            for (int i = 0; i < n; i++) { double m = 0; for (int k = -36; k <= 36; k++) m = Math.Max(m, rim[(i + k + n) % n]); top[i] = m; }
            for (int i = 0; i < n; i++) { double s = 0, w = 0; for (int k = -36; k <= 36; k++) { double u = 1 + Math.Cos(Math.PI * k / 37.0); s += u * top[(i + k + n) % n]; w += u; } soft[i] = Math.Max(rim[i], s / w); }
        }
        double Soft(V2 d)
        {
            double f = (Math.Atan2(d.Y, d.X) / (2 * Math.PI) + 1) * soft.Length; int i = (int)Math.Floor(f); double u = f - i;
            return soft[i % soft.Length] * (1 - u) + soft[(i + 1) % soft.Length] * u;
        }
        /// Distance from the slice's centre to the mapped extent along direction d.
        public double Rim(V2 d)
        {
            double f = (Math.Atan2(d.Y, d.X) / (2 * Math.PI) + 1) * rim.Length; int i = (int)Math.Floor(f); double u = f - i;
            return rim[i % rim.Length] * (1 - u) + rim[(i + 1) % rim.Length] * u;
        }

        static double S(double a, double b, double x) { var t = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); }
        static double Lerp(double a, double b, double t) => a + (b - a) * t;

        /// Ridged noise in 0..1: sharp crests, smooth valleys, each octave weighted by the one before
        /// so detail gathers on the ridges as it does on eroded hills.
        double Ridged(double x, double y, double wave, int octaves)
        {
            double sum = 0, amp = 0.5, norm = 0, weight = 1, f = 1 / wave;
            for (int o = 0; o < octaves; o++)
            {
                // each octave turned and shifted, so no grid line repeats
                double xr = x * 0.8 - y * 0.6, yr = x * 0.6 + y * 0.8; x = xr; y = yr;
                double n = 1 - Math.Abs(2 * nz.At(x * f + 17.3 * o, y * f - 9.1 * o) - 1); n *= n;
                sum += n * amp * weight; norm += amp;
                weight = Math.Max(0, Math.Min(1, n * 1.8)); amp *= 0.5; f *= 2.07;
            }
            return sum / norm;
        }

        // The crag's own measure: 1 at the edge of the platform, growing outward; and the angle round it.
        double CragE(V2 p, out double ang)
        {
            var q = p - CitadelAt; double x = V2.Dot(q, tang), y = V2.Dot(q, view);
            ang = Math.Atan2(y / Ry, x / Rx);
            return Math.Sqrt(x * x / (Rx * Rx) + y * y / (Ry * Ry)) / Edge(ang);
        }
        double Edge(double ang) => 1 + 0.24 * (nz.At(3.1 + 1.5 * Math.Cos(ang), 7.7 + 1.5 * Math.Sin(ang)) - 0.5);
        V2 CragPoint(double ang, double e) => CitadelAt + (tang * (Math.Cos(ang) * Rx) + view * (Math.Sin(ang) * Ry)) * (e * Edge(ang));
        static double AngDiff(double a, double b) { double d = a - b; while (d > Math.PI) d -= 2 * Math.PI; while (d < -Math.PI) d += 2 * Math.PI; return d; }
        /// 1 on the landward saddle by the gate, 0 on the sea and street faces: the cliff is lower there.
        double Saddle(double ang) => S(75 * Deg, 25 * Deg, Math.Abs(AngDiff(ang, gateAng)));

        // The sea's sectors, by bearing from the centre: open water ahead of and round the built side, and a
        // bay between the town's edge and the crag, so the street looks across water to the cliff.
        double Wander(double phi, double dist) => phi + 0.10 * (nz.At(dist / 350 + 5, 3.3) - 0.5) + 0.04 * (nz.At(dist / 90, 8.1) - 0.5);   // headlands and coves
        double OpenSea(double phi, double dist) { double phs = Wander(phi, dist); return S(CitadelBearing - 5 * Deg, CitadelBearing - 11 * Deg, phs) * S(-125 * Deg, -95 * Deg, phs); }
        double Bay(double phi, double dist) { double phs = Wander(phi, dist), dC = (CitadelAt - c).Len; return S(CitadelBearing + 19 * Deg, CitadelBearing + 10 * Deg, phs) * S(-125 * Deg, -95 * Deg, phs) * S(dC + 120, dC - 60, dist); }

        public double Height(V2 p)
        {
            var d = p - c; double dist = d.Len;
            double raw = dist - Rim(d);   // metres beyond the map's edge: nothing is reshaped inside it
            if (raw <= 0) return hf.At(p);
            double along = V2.Dot(d, ax), across = V2.Dot(d, side), phi = Math.Atan2(across, along);   // bearing from the centre
            double toSea = Math.Max(OpenSea(phi, dist), Bay(phi, dist));   // the shore falls straight from the town's edge: no rise to hide the water
            // The map ends in a square; the village must not. Its own gentle ground runs out past the edge by a
            // little here and far there, and our land takes over from it along that wandering line.
            double lobe = nz.At(p.X / 420 + 71, p.Y / 420), x = raw - S(0, 160, raw) * ((Soft(d) - Rim(d)) + 25 + (1 - toSea) * (380 * S(0.30, 0.85, lobe) + 80 * nz.At(p.X / 110, p.Y / 110 + 37)) + toSea * 60 * nz.At(p.X / 160 + 5, p.Y / 160 + 19));
            double own = Lerp(hf.At(p), Beyond(p), S(0, 60, raw)), k = S(0, 170 + 420 * (1 - toSea) * nz.At(p.X / 300 + 13, p.Y / 300), x);
            if (k <= 0) return own;
            double wx = p.X + 160 * (nz.At(p.X / 700 + 11, p.Y / 700) - 0.5), wy = p.Y + 160 * (nz.At(p.X / 700, p.Y / 700 + 23) - 0.5);
            double n1 = nz.At(p.X / 140, p.Y / 140), n2 = nz.At(p.X / 45 + 7, p.Y / 45);
            double near = Ridged(wx, wy, 620, 5), far = Ridged(wx + 4000, wy - 900, 2600, 5);
            // the real ground at the map's edge carries on outward and settles into our own land over a kilometre and a half
            double land = Lerp(own, g0, S(0, 1500, x)) + (4 + (n1 - 0.5) * 9 + (n2 - 0.5) * 3) * (1 - toSea);

            // hills: from just seaward of the citadel round the open side and behind to the far built side
            // (far from the town the island's two long shores wander: great capes and bights, not two straight rays)
            double phiH = phi + S(700, 3500, dist) * (0.42 * (nz.At(dist / 2700 + 9, phi > 0.5 ? 3.3 : 12.7) - 0.5) + 0.14 * (nz.At(dist / 800, phi > 0.5 ? 6.1 : 17.9) - 0.5) + 0.04 * (nz.At(dist / 230, 21.1) - 0.5));
            double hills = Math.Max(S(CitadelBearing - 9 * Deg, CitadelBearing + 5 * Deg, phiH), S(-95 * Deg, -140 * Deg, phiH));
            double dc = (p - CitadelAt).Len;
            // before the great mountain the nearer hills lie low and open, a broad valley leading the eye up to it
            double way = rangeSet ? AngDiff(phi, rangePhi) / (15 * Deg) : 9, vale = 1 - 0.62 * Math.Exp(-way * way) * S(5200, 3800, x);
            double rise = S(0, 420, x) * (22 + 125 * near) * (0.4 + 0.6 * S(230, 1000, dc))   // kept below the citadel near it
                        + S(250, 900, x) * (30 + 150 * far);   // the island's back: one higher mass inland, no mainland ranges
            land += hills * (rise * vale + S(0, 260, x) * S(1.6, 3.0, CragE(p, out _)) * 16 * (Ridged(wx + 900, wy + 300, 170, 4) - 0.35)
                // wind-shaped ground: long uneven swells drawn out along the prevailing wind, steeper on their lee
                + S(30, 300, x) * 13 * (Ridged((wx * windX + wy * windY) / 2.6, (wy * windX - wx * windY) * 1.0, 240, 3) - 0.4));
            // the village stands on the mountain's own foot: from its edge the ground climbs, slowly at first, toward the cone
            land += hills * 55 * S(40, 2200, x) * Math.Exp(-way * way / 7);
            // old field terraces on the lower slopes: level strips about 3 m apart, in patches
            double strips = hills * S(20, 90, x) * S(1150, 700, x) * S(0.42, 0.58, nz.At(p.X / 190 + 50, p.Y / 190)) * S(1.9, 2.6, CragE(p, out _));
            if (strips > 0) { double tt = land / 3.2, tf = Math.Floor(tt); land = Lerp(land, (tf + S(0.55, 0.95, tt - tf)) * 3.2, 0.85 * strips); }
            // low country on the coastal plain that is left
            land += (1 - hills) * S(0, 300, x) * 10 * near;
            if (inlandOn && hills > 0 && x > 900) land = Inland(p, x, wx, wy, land, hills);

            // the crag: a level platform, a cliff, then slopes that run out into the hills
            double e = CragE(p, out var ang), saddle = Saddle(ang);
            double roundN = nz.At(25 + 2.2 * Math.Cos(ang), 2.2 * Math.Sin(ang)), roundM = nz.At(52 + 3.4 * Math.Cos(ang), 3.4 * Math.Sin(ang));
            double ch = cliffH * (1 - 0.72 * saddle) * (0.35 + 1.0 * roundN),   /* sheer here, broken slope there: never a drum */ foot = Math.Min(g0 + 26 + 45 * saddle, CitadelTop - ch - 8);
            // the cliff's face: buttresses and gullies round it, blocks and hollows across it
            double rib = 1 - Math.Abs(2 * nz.At(40 + 9 * Math.Cos(ang), 9 * Math.Sin(ang)) - 1), rib2 = 1 - Math.Abs(2 * nz.At(70 + 3.2 * Math.Cos(ang), 3.2 * Math.Sin(ang)) - 1);
            double eb = e + S(1.0, 1.10, e) * (0.07 * (nz.At(p.X / 23, p.Y / 23 + 5) - 0.5) + 0.012 * (nz.At(p.X / 6.5, p.Y / 6.5) - 0.5) - 0.08 * rib - 0.16 * rib2 * rib2);
            // the top is no level platform: it dips to one side and is hummocked, its rim broken
            double dip = (11 * (0.5 + 0.5 * Math.Cos(ang - 6.28 * windX)) * Math.Min(1, e * e) + 8 * nz.At(p.X / 38 + 2, p.Y / 38) + 5 * nz.At(p.X / 13, p.Y / 13 + 4) * S(0.6, 1.0, e)) * S(1.4, 0.9, e);
            double crag = CitadelTop - dip - ch * S(1.0, 1.1 + 0.55 * roundM, eb) - (CitadelTop - ch - foot) * Math.Pow(S(1.2, 5.2, eb), 0.75);
            // ledges in the cliff: the rock breaks along its beds
            double bed = 6.5, t = (crag + 0.16 * (p.X * windX + p.Y * windY)) / bed + 0.9 * (nz.At(p.X / 70, p.Y / 70) - 0.5)   /* the beds dip: strata lean across the face */, fl = Math.Floor(t);
            double ledged = (fl + S(0.25, 0.75, t - fl)) * bed;
            crag = Lerp(crag, ledged, 0.85 * S(1.0, 1.06, eb) * S(1.55, 1.3, eb));
            land = Lerp(Math.Max(land, crag), crag, S(1.7, 1.05, e));

            // the sea: ahead and round the built side; the shore swings out round the crag's foot
            double open = OpenSea(phi, dist);
            // An island: the shore lies on every side. Close under the town where the street looks out and
            // round the built side; on the hill side the island's back runs on 0.4-1.3 km before it falls to
            // the sea, by low cliffs here and long beaches there, with headlands and coves all the way round.
            double shore = coast + 90 * (nz.At(phi * 2.2 + 40, 1.7) - 0.5) + 60 * (nz.At(p.X / 210 + 3, p.Y / 210) - 0.4) + 34 * (n2 - 0.5);
            // away from the street's own view of the water the shore is no arc: low rocky points run out and coves bite in between
            { double phe = Math.Atan2(V2.Dot(p - Eye, side), V2.Dot(p - Eye, ax)), off = corr0 <= corr1 ? Math.Max(corr0 - phe, phe - corr1) : Math.Abs(phe - (CitadelBearing - 30 * Deg)) - 8 * Deg;
              shore += S(7 * Deg, 30 * Deg, off) * (520 * Math.Pow(S(0.42, 0.85, nz.At(phi * 3.1 + 80, 5.5)), 1.5) + 190 * S(0.5, 0.9, nz.At(phi * 9.3 + 12, 8.8)) + 60 * (nz.At(phi * 31, 2.4) - 0.5)); }
            double cx = Math.Cos(phi), sx = Math.Sin(phi);   // noise round the circle, so the coast closes on itself
            // how far the island runs on this bearing: a kilometre at the sector's ends, 10-17 km behind the town
            double phiU = phiH < CitadelBearing - 60 * Deg ? phiH + 2 * Math.PI : phiH, reach = Math.Pow(S(0.05, 1.0, Math.Min(phiU - (CitadelBearing - 9 * Deg), 265 * Deg - phiU)), 1.4);
            double nA = nz.At(60 + 1.1 * cx, 1.1 * sx);
            double backX = (420 + 900 * nA + 10200 * reach * reach * (0.85 + 0.4 * nA)) * (0.85 + 0.3 * nz.At(20 + 4.5 * cx, 4.5 * sx)) + 70 * (nz.At(90 + 14 * cx, 14 * sx) - 0.5) + 2300 * reach * (nz.At(120 + 7 * cx, 7 * sx) - 0.5) + 900 * Math.Sqrt(reach) * (nz.At(150 + 21 * cx, 21 * sx) - 0.5) + 260 * Math.Sqrt(reach) * (nz.At(170 + 60 * cx, 60 * sx) - 0.5);
            double fall = Lerp(35, 260, S(0.3, 0.7, nz.At(33 + 3.2 * cx, 3.2 * sx))) * (1 + 3 * reach);   // cliff or beach
            double shoreX = Lerp(shore, backX, hills), from = Lerp(0, Math.Max(0, shoreX - fall), hills);
            // (toward the open sea the crag's cliff stands straight out of the water; landward it keeps its slopes)
            double drop = S(from, shoreX + 40, x) * Lerp(S(1.25, 2.2, e), S(1.12, 1.45 + 0.9 * nz.At(15 + 2.5 * Math.Cos(ang), 2.5 * Math.Sin(ang)), e), open);   // talus under the sea cliff, wide here and narrow there
            land = Lerp(land, Sea - 22, drop);
            if (HarbourOn) land = Cove(p, land);
            // what the water has cut and the slopes have shed (LandErosion.cs), faded in beyond the map's edge
            if (erodeOn && x > ErodeFrom) land += Eroded(p) * S(ErodeFrom, ErodeFull, x) * S(3.3, 4.6, e);
            return own * (1 - k) + land * k;
        }
        /// The real ground carried on past the last height the map holds: what lies inside the edge mirrored outward,
        /// and softened the further it goes, so no edge value is dragged out in streaks.
        double Beyond(V2 p)
        {
            double h = hf.Half, ox = Math.Abs(p.X) - h, oy = Math.Abs(p.Y) - h, o = Math.Max(ox, oy); if (o <= 0 || hf.D == null) return hf.At(p);
            double Fold(double v) { double a = Math.Abs(v); if (a <= h) return v; a = Math.Max(-h, 2 * h - a); return v < 0 ? -a : a; }
            double rad = Math.Min(260, 0.7 * o), sum = 0, w = 0;
            for (int i = 0; i < 12; i++) { double a = i * 2.39996, q = rad * Math.Sqrt((i + 0.5) / 12), u = 1.2 - q / Math.Max(1e-9, rad); sum += u * hf.At(new V2(Fold(p.X + q * Math.Cos(a)), Fold(p.Y + q * Math.Sin(a)))); w += u; }
            return sum / w;
        }
        /// The island's height at any point: the real map inside the mapped extent, our own land beyond it.
        public double HeightAt(V2 p) => Height(p);

        bool inlandOn, rangeSet; double rangePhi; V2 rangeAt, rangeDir, lakeAt; double lakeH, lakeR, coneR, coneH, calR, calDeep, breach;
        readonly List<(V2 at, double r, double h)> sideCones = new List<(V2, double, double)>();
        /// The island is a volcano, long quiet but not dead. One great worn cone is the back of the whole
        /// island: its place, size, caldera and the side cones on its flanks are fixed here by the seed.
        void SetInland()
        {
            var r = Rng.For("inland", seed, Purpose.Structure);
            double mid = (CitadelBearing + 5 * Deg + 220 * Deg) / 2 + r.Range(-0.12, 0.12);
            rangePhi = mid; rangeSet = true; rangeDir = Dir(mid); rangeAt = c + rangeDir * r.Range(6000, 6600);
            coneR = r.Range(5000, 5600); coneH = r.Range(3300, 3700); calR = r.Range(420, 560); calDeep = r.Range(190, 280); breach = r.Range(0, 2 * Math.PI);
            for (int k = 0; k < 2; k++) { double a = r.Range(0, 2 * Math.PI), d = coneR * r.Range(0.4, 0.62); sideCones.Add((rangeAt + new V2(Math.Cos(a), Math.Sin(a)) * d, r.Range(520, 820), r.Range(170, 300))); }
            lakeAt = rangeAt; lakeR = 0; inlandOn = true;
            // the crater lake: still water lying on the caldera's floor
            lakeH = Height(rangeAt) + 16; lakeR = calR * 0.3; peakY = lakeH + 200;
        }
        double peakY; double[] lakeEdge = new double[0]; public double CraterLake => lakeH;
        /// The crater lake, once the rain has cut the rim: water stands a little below the lowest saddle, never above it,
        /// and reaches just into the ground on every side.
        void FillCrater()
        {
            const int n = 180; double low = 1e9, floor = 1e9; for (int k = 0; k < n; k++) { double a = 2 * Math.PI * k / n, top = -1e9; for (double r = 0; r < calR * 1.8; r += 12) { double h = Height(rangeAt + new V2(Math.Cos(a), Math.Sin(a)) * r); top = Math.Max(top, h); floor = Math.Min(floor, h); } low = Math.Min(low, top); }
            lakeH = Math.Min(low - 25, floor + 40); lakeEdge = new double[n]; if (lakeH < floor + 6) return;      // a rim broken to the floor holds no water
            for (int k = 0; k < n; k++) { double a = 2 * Math.PI * k / n, r = 0; while (r < calR * 1.8 && Height(rangeAt + new V2(Math.Cos(a), Math.Sin(a)) * r) < lakeH) r += 4; lakeEdge[k] = r + 14; }
        }
        /// The mountain's summit, for views that should hold it.
        public V3 Peak => new V3(rangeAt.X, peakY, rangeAt.Y);
        /// Where the volcano breathes: the caldera's floor. A thread of steam may be drawn there; nothing is built.
        public V3 Vent => new V3(rangeAt.X + calR * 0.3 * Math.Cos(breach + 2), lakeH + 4, rangeAt.Y + calR * 0.3 * Math.Sin(breach + 2));
        /// Beyond the near hills: foothills, then the volcano itself. Its slopes are concave, gentle at the
        /// foot and steepening to a rim that is notched all round and broken down on one side; inside the
        /// rim the caldera drops to a level floor. Side cones with their own small craters stand on the
        /// flanks. The gullies down it are not drawn here: the erosion pass cuts them.
        double Inland(V2 p, double x, double wx, double wy, double land, double hills)
        {
            double w = hills * S(900, 2600, x);
            land += w * (40 + 90 * Ridged(wx + 7000, wy + 1300, 2100, 5) * S(1500, 6000, x) + 45 * Ridged(wx - 300, wy + 5200, 640, 4));
            var q = p - rangeAt; double rr = q.Len, ang = Math.Atan2(q.Y, q.X), ca = Math.Cos(ang), sa = Math.Sin(ang);
            double wob = 1 + 0.30 * (nz.At(31 + 1.2 * ca, 1.2 * sa) - 0.5) + 0.10 * (nz.At(57 + 3.6 * ca, 3.6 * sa) - 0.5), t = rr / (coneR * wob);
            if (t < 1)
            {
                land = Lerp(land, g0 + 55, 0.7 * w * S(1.0, 0.5, t));   // the cone's own flows have buried the older hills
                const double k = 3.6; double cone = coneH * (Math.Exp(-k * t) - Math.Exp(-k)) / (1 - Math.Exp(-k));
                // old flows: broad low ribs down the flanks, each its own length, and rough ground on their backs that turns the water aside
                cone += S(1.0, 0.7, t) * S(0.02, 0.12, t) * (70 * (Ridged(wx + 60, wy + 900, 520, 4) - 0.4) + 34 * (nz.At(p.X / 95 + 9, p.Y / 95) - 0.5));
                cone *= 1 + 0.16 * (Ridged(wx + 300, wy - 8000, 1900, 3) - 0.45) * S(0.03, 0.3, t);
                double rimR = calR * (1 + 0.35 * (nz.At(81 + 1.7 * ca, 1.7 * sa) - 0.5));
                // the rim: teeth and saddles all round, and one side fallen away
                double notch = 0.16 * nz.At(93 + 3.1 * ca, 3.1 * sa) + 0.10 * nz.At(11 + 8 * ca, 8 * sa) + 0.17 * S(0.75, 0.1, Math.Abs(AngDiff(ang, breach)));
                cone *= 1 - notch * S(3.0 * rimR, rimR, rr);
                // inside the rim the walls fall to one level floor, below the lowest saddle, with fans of fallen rock at their feet
                if (rr < rimR)
                {
                    double level = coneH * (Math.Exp(-k * calR * 0.85 / coneR) - Math.Exp(-k)) / (1 - Math.Exp(-k)) * 0.66 - calDeep * 0.5 + 26 * (nz.At(p.X / 150 + 4, p.Y / 150) - 0.5), u = rr / rimR + 0.10 * (Ridged(wx + 11, wy - 5, 170, 3) - 0.45) * S(1.0, 0.8, rr / rimR);
                    cone = Lerp(level, cone, Math.Pow(S(0.42, 1.0, u), 1.35));
                }
                land += w * cone;
            }
            foreach (var sc in sideCones)
            {
                double d = (p - sc.at).Len * (1 + 0.3 * (nz.At(p.X / 500 + 3, p.Y / 500 + sc.r) - 0.5)); if (d > sc.r) continue;
                land += w * sc.h * (Math.Pow(1 - d / sc.r, 1.25) - 0.62 * S(0.3, 0.06, d / sc.r));
            }
            // the crater lake's bed
            double dl = (p - lakeAt).Len * (1 + 0.5 * (nz.At(p.X / 240 + 31, p.Y / 240) - 0.5));
            if (dl < lakeR * 2.2) land = Lerp(land, Math.Min(land, lakeH - 5), S(lakeR * 2.2, lakeR * 1.2, dl));
            return land;
        }
        double Unit(int i, int j) => new Rng(Rng.Hash($"isle|{seed}|{i}|{j}")).Next();

        V3 Normal(V2 p, double h, double e = 2.5)
        { double hx = Height(new V2(p.X + e, p.Y)) - h, hy = Height(new V2(p.X, p.Y + e)) - h;
            return new V3(-hx, e, -hy).Norm;
        }
        V3 On(V2 p, double lift = 0) => new V3(p.X, Height(p) + lift, p.Y);

        public void Build(MeshBuilder mb)
        {
            // rings: fine near the town where the street sees them (5-15 m), growing to the far coast
            int seg = 600; var radii = new List<double>();
            for (double rr = R - 1; rr < rimMax + 19500; rr += rr < rimMin - 30 ? 7 : Math.Max(5.5, (rr - rimMin) * 0.036 + 5.5)) radii.Add(rr);
            var part = mb.Of("land"); int i0 = part.P.Count, tri0 = part.Tri.Count; var inCrag = new List<bool>(); var under = new List<bool>(); var onGrid = new List<bool>();
            foreach (var rr in radii) for (int s = 0; s < seg; s++)
                {
                    double a = 2 * Math.PI * s / seg; var p = c + new V2(Math.Cos(a), Math.Sin(a)) * rr;
                    double h = Height(p); var n = rr > rimMin - 30 ? Normal(p, h) : new V3(0, 1, 0);
                    part.P.Add(new V3(p.X, h, p.Y)); part.N.Add(n); part.UV.Add(p); part.W.Add(Weight(p, n, h));
                    inCrag.Add(CragE(p, out _) < CragPatch - 0.25); under.Add(h < Sea - 12); onGrid.Add(OnGrid(p, 1.5));
                }
            for (int k = 0; k + 1 < radii.Count; k++) for (int s = 0; s < seg; s++)
                {
                    int s2 = (s + 1) % seg, q = i0 + k * seg + s, q2 = i0 + k * seg + s2, u = q + seg, u2 = q2 + seg;
                    if (inCrag[q - i0] && inCrag[q2 - i0] && inCrag[u - i0] && inCrag[u2 - i0]) continue;   // the crag has its own finer mesh
                    if (under[q - i0] && under[q2 - i0] && under[u - i0] && under[u2 - i0]) continue;   // deep water: the sea sheet covers it
                    if (onGrid[q - i0] && onGrid[q2 - i0] && onGrid[u - i0] && onGrid[u2 - i0]) continue;   // inland: the erosion grid is the mesh there
                    // upward faces: plan CCW order seen from above is clockwise in x-up-z (see Floor)
                    part.Tri.Add(q); part.Tri.Add(u2); part.Tri.Add(q2); part.Tri.Add(q); part.Tri.Add(u); part.Tri.Add(u2);
                }
            seaPart = mb.Of("sea");
            bool dbg = Environment.GetEnvironmentVariable("TEKTON_LAND_DEBUG") != null; int t0 = 0;
            void Stage(string name)
            {
                if (!dbg) return; int bad = 0, n = 0;
                for (int t = t0; t + 2 < part.Tri.Count; t += 3, n++) { var a = part.P[part.Tri[t]]; var g = V3.Cross(part.P[part.Tri[t + 1]] - a, part.P[part.Tri[t + 2]] - a); var vn = part.N[part.Tri[t]] + part.N[part.Tri[t + 1]] + part.N[part.Tri[t + 2]]; if (g.X * vn.X + g.Y * vn.Y + g.Z * vn.Z < 0) bad++; }
                Console.Error.WriteLine($"winding {name}: {bad} of {n} against their normals"); t0 = part.Tri.Count;
            }
            Stage("rings"); BuildGrid(part); Stage("grid"); Crag(part); Stage("crag"); Scrub(mb); Copses(mb); Stage("scrub"); Boulders(mb); Stage("boulders"); BuildIsles(mb); Stage("isles"); Harbour(mb); Stage("harbour"); BuildMagic(mb); BuildCairns(mb); BuildStand(mb); Stage("magic");
            FixWinding(part, tri0); t0 = tri0; Stage("all, after the fix"); BuildRivers(mb);
            // the sea, to beyond the horizon of the highest camera
            var sp = mb.Of("sea"); int j0 = sp.P.Count; double big = 60000;
            foreach (var (x, y) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) { sp.P.Add(new V3(c.X + x * big, Sea, c.Y + y * big)); sp.N.Add(new V3(0, 1, 0)); sp.UV.Add(new V2(x * big, y * big)); sp.W.Add(new V3(0, 0, 0)); }
            sp.Tri.Add(j0); sp.Tri.Add(j0 + 2); sp.Tri.Add(j0 + 1); sp.Tri.Add(j0); sp.Tri.Add(j0 + 3); sp.Tri.Add(j0 + 2);
            // the lake's water
            if (inlandOn && lakeEdge.Length > 0 && lakeEdge[0] > 0)
            {
                int l0 = sp.P.Count, ln = lakeEdge.Length; sp.P.Add(new V3(lakeAt.X, lakeH, lakeAt.Y)); sp.N.Add(new V3(0, 1, 0)); sp.UV.Add(lakeAt); sp.W.Add(new V3(0, 0, 0));
                for (int k = 0; k < ln; k++) { double a = 2 * Math.PI * k / ln; var q = lakeAt + new V2(Math.Cos(a), Math.Sin(a)) * lakeEdge[k]; sp.P.Add(new V3(q.X, lakeH, q.Y)); sp.N.Add(new V3(0, 1, 0)); sp.UV.Add(q); sp.W.Add(new V3(0, 0, 0)); }
                for (int k = 0; k < ln; k++) { sp.Tri.Add(l0); sp.Tri.Add(l0 + 1 + (k + 1) % ln); sp.Tri.Add(l0 + 1 + k); }
            }
        }

        /// Rock where the ground is steep, broken by noise so the edge of the scree is ragged; z is a slow tone.
        V3 Weight(V2 p, V3 n) => Weight(p, n, double.NaN);
        /// x rock. y on the ground itself (bush geometry carries 1): 0 to 0.12 is how green the grass is,
        /// 0.14 to 0.2 is worked land (terraced fields between dark walls), 0.25 to 0.45 is woodland.
        /// z on rock is its streaking (pale above 0.5, dark below); on open ground, above 0.6, it is black
        /// sand and bare ash.
        V3 Weight(V2 p, V3 n, double h)
        {
            double steep = 1 - n.Y, rock = S(0.15, 0.30, steep + 0.18 * (nz.At(p.X / 30, p.Y / 30) - 0.5) + 0.08 * (nz.At(p.X / 110, p.Y / 110 + 9) - 0.5));
            rock = Math.Max(rock, 0.9 * S(0.59, 0.68, 0.7 * nz.At(p.X / 48 + 70, p.Y / 48) + 0.3 * nz.At(p.X / 11, p.Y / 11)));   // outcrops breaking gentle ground
            if (double.IsNaN(h)) h = Height(p);
            double dist = (p - c).Len, x = dist - Rim(p - c), alt = h - g0, belt = nz.At(p.X / 900 + 14, p.Y / 900) + 0.5 * nz.At(p.X / 210, p.Y / 210 + 8) - 0.25;
            // Volcanic soil is rich. The lower slopes are very green and worked: fields in patches wherever the
            // ground is gentle enough to terrace. Woods fill the gullies and the shaded sides. Above, the green
            // thins to bare ash and rock.
            double grown = S(30, 260, x), high = S(620, 900, alt + 220 * (belt - 0.5)), flow = Flow(p);
            double shade = -(n.X * sunTo.X + n.Z * sunTo.Y) / Math.Max(0.05, Math.Sqrt(n.X * n.X + n.Z * n.Z)) * S(0.01, 0.08, steep);
            double gully = S(4.5, 7.5, flow) * S(700, 2200, x);
            double wood = grown * S(600, 1400, x) * (1 - high) * S(0.5, 0.26, steep) * Math.Max(0.9 * gully, S(0.5, 0.68, 0.5 * belt + 0.3 * S(-0.3, 0.5, shade) + 0.25 * nz.At(p.X / 1700 + 5, p.Y / 1700)) * S(60, 200, alt));
            double green = S(-30, 90, x) * (1 - high) * (0.55 + 0.45 * nz.At(p.X / 330 + 8, p.Y / 330));
            double worked = grown * S(560, 380, alt) * S(0.30, 0.17, steep) * S(0.40, 0.56, 0.6 * nz.At(p.X / 1300 + 60, p.Y / 1300) + 0.4 * nz.At(p.X / 380, p.Y / 380 + 30)) * (1 - gully);
            rock = Math.Max(rock, S(950, 1250, alt + 140 * (belt - 0.5)) * 0.8 * S(0.05, 0.16, steep));      // high up, what does not hold ash is bare
            double ash = Math.Max(high * (1 - rock), S(Sea + 3.2 + 2 * nz.At(p.X / 40, p.Y / 40), Sea + 1.0, h));   // and the black sand of the beaches
            double streak = 0.5 + 0.5 * (nz.At(p.X / 260 + 3, p.Y / 260) - 0.5);
            if (x < 40 && dist > R + 12)
            {
                // inside the map, beyond the detailed slice: every open piece of ground between the mapped houses
                // and streets is a garden, a plot or rough grass
                double open = Open(p), inTown = S(40, 0, x) * S(R + 12, R + 45, dist);
                green = Math.Max(green, inTown * S(2.5, 8, open) * (0.6 + 0.4 * nz.At(p.X / 60 + 8, p.Y / 60)));
                worked = Math.Max(worked, inTown * S(7, 13, open) * S(0.42, 0.55, nz.At(p.X / 120 + 60, p.Y / 120 + 5)));
                rock *= 1 - inTown * 0.7;
            }
            double gy = wood > 0.3 ? 0.25 + 0.2 * wood : worked > 0.5 ? 0.14 + 0.06 * worked : 0.12 * green;
            return new V3(rock, gy, rock > 0.5 ? streak : 0.5 + 0.5 * ash);
        }

        const double CragPatch = 3.3;
        /// The crag's own mesh, in rings round the platform: about a metre across the cliff, where the
        /// ledges and buttresses are, coarser on the platform and the lower slopes. It laps under the
        /// ring mesh at its outer edge.
        void Crag(Part part)
        {
            int seg = 440, i0 = part.P.Count; var es = new List<double> { 0, 0.3, 0.6, 0.8, 0.9 };
            for (double e = 0.95; e < 1.7; e += 0.0125) es.Add(e);
            for (double e = 1.7; e <= CragPatch + 0.001; e += 0.05) es.Add(e);
            for (int k = 0; k < es.Count; k++) for (int s = 0; s < seg; s++)
                {
                    var p = CragPoint(2 * Math.PI * s / seg, es[k]); double h = Height(p); var n = Normal(p, h, 0.8);
                    part.P.Add(new V3(p.X, h - (k == es.Count - 1 ? 2.0 : 0), p.Y)); part.N.Add(n); part.UV.Add(p); part.W.Add(Weight(p, n, h));
                }
            for (int k = 0; k + 1 < es.Count; k++) for (int s = 0; s < seg; s++)
                {
                    int s2 = (s + 1) % seg, q = i0 + k * seg + s, q2 = i0 + k * seg + s2, u = q + seg, u2 = q2 + seg;
                    part.Tri.Add(q); part.Tri.Add(u2); part.Tri.Add(q2); part.Tri.Add(q); part.Tri.Add(u); part.Tri.Add(u2);
                }
        }

        /// Maquis: low rounded bushes in drifts on the hills, thick in the folds and thin on the rock.
        /// Full blobs within 400 m of the town's edge, four-sided beyond; none past 1.5 km, where the
        /// material's own mottling carries on.
        void Scrub(MeshBuilder mb)
        {
            var part = mb.Of("land"); var rs = Rng.For("scrub", seed, Purpose.Vegetation); var rb = Rng.For("scrub", seed, Purpose.Vegetation, 1);
            void Ring(double r0, double r1, double cell, bool full, double reach)
            {
                int n = (int)(2 * reach / cell);
                for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
                    {
                        var p = c + new V2(-reach + (i + rs.Next()) * cell, -reach + (j + rs.Next()) * cell);
                        double u = rs.Next(), size = rs.Range(0.7, 1.5), tone = rs.Next(), turn = rs.Range(0, 6.28);   // drawn every time, so one bush never shifts the rest
                        double dist = (p - c).Len; if (dist > reach) continue;
                        double x = dist - Rim(p - c); if (x < r0 || x >= r1) continue;
                        double h = Height(p); if (h < Sea + 1.5) continue;
                        if (CragE(p, out _) < 1.04 || InCorridor(p, 2.5 * Deg) || HarbourOn && (p - HarbourAt).Len < 75 || ringOn && (p - ringAt).Len < 13) continue;
                        bool lens = false; foreach (var kc in keepClear) if ((p - kc).Len < 14) lens = true; if (lens) continue;
                        double drift = S(0.43, 0.66, 0.7 * nz.At(p.X / 70 + 31, p.Y / 70) + 0.3 * nz.At(p.X / 22, p.Y / 22 + 13)) * 0.9 + 0.025;
                        var nrm = Normal(p, h); double steep = 1 - nrm.Y;
                        drift *= S(0.42, 0.2, steep);
                        if (dist > 900) drift *= 900 / dist * (900 / dist);   // a map that reaches far leaves a wide band: thin it, the count stays bounded
                        if (u > drift) continue;
                        Bush(part, new V3(p.X, h, p.Y), size * (full ? 1.5 : 2.3), tone, turn, full, rb, (p - Eye).Len);
                        // a clump: one to three smaller bushes grown into the first
                        // (near the street's eye a bush is a heap of five to eight such lumps, so it never reads as one dome)
                        bool near = full && (p - Eye).Len < 320;
                        if (full) for (int q = near ? 3 + rb.Int(3) : rb.Int(3); q > 0; q--)
                            {
                                var p2 = p + new V2(rb.Range(-2.6, 2.6), rb.Range(-2.6, 2.6));
                                Bush(part, new V3(p2.X, Height(p2), p2.Y), size * rb.Range(0.7, 1.5), Math.Max(0, Math.Min(1, tone + rb.Range(-0.2, 0.2))), rb.Range(0, 6.28), true, rb, (p2 - Eye).Len);
                            }
                    }
            }
            Ring(6, 420, 6.5, true, Math.Min(rimMax + 420, 2600));
            Ring(420, 1000, 13, false, Math.Min(rimMax + 1000, 3000));
        }
        /// The bush's outside: loose sprays of leaf standing off the dome at every angle, so its outline is
        /// ragged and light gets into it.
        static void Leaves(Part part, V3 at, double wide, double tall, V3 w, Rng rs, double eye)
        {
            int n = (int)Math.Max(4, Math.Min(34, 34 * 110 / Math.Max(eye, 1))); double lean = rs.Range(0, 6.28), lop = rs.Range(0.0, 0.25);
            for (int i = 0; i < n; i++)
            {
                double a = rs.Range(0, 6.28), up = Math.Pow(rs.Next(), 0.8), flat = Math.Sqrt(Math.Max(0, 1 - up * up)), k = rs.Range(0.78, 1.12) * (1 + lop * Math.Cos(a - lean));
                var o = new V3(Math.Cos(a) * flat * wide * k, up * tall * k, Math.Sin(a) * flat * wide * k);
                var d = (o.Norm * 0.6 + new V3(rs.Range(-0.8, 0.8), rs.Range(-0.2, 0.5), rs.Range(-0.8, 0.8))).Norm;   // sprays lie along the bush more than they stand off it
                var s = V3.Cross(d, new V3(rs.Range(-1, 1), rs.Range(-1, 1), rs.Range(-1, 1))).Norm; double len = wide * rs.Range(0.3, 0.5) * Math.Min(1.8, Math.Sqrt(34.0 / n)), hw = len * rs.Range(0.4, 0.7);   // broad soft sprays, not spikes
                var tint = new V3(w.X, w.Y, Math.Max(0, Math.Min(1, w.Z + rs.Range(-0.3, 0.3)))); int j = part.P.Count; var c0 = at + o;
                foreach (var q in new[] { c0 - d * (len * 0.4) - s * hw * 0.5, c0 + s * hw, c0 + d * (len * 0.6), c0 - s * hw * 0.9 + d * (len * 0.1) }) { part.P.Add(q); part.N.Add((o.Norm + new V3(0, 0.7, 0)).Norm); part.UV.Add(new V2(q.X, q.Z)); part.W.Add(tint); }
                bool turn = V3.Dot(V3.Cross(part.P[j + 1] - part.P[j], part.P[j + 2] - part.P[j]), o) < 0;
                part.Tri.Add(j); part.Tri.Add(turn ? j + 2 : j + 1); part.Tri.Add(turn ? j + 1 : j + 2); part.Tri.Add(j); part.Tri.Add(turn ? j + 3 : j + 2); part.Tri.Add(turn ? j + 2 : j + 3);
            }
        }
        static void Bush(Part part, V3 at, double s, double tone, double turn, bool full, Rng rs, double eye)
        {
            int n = full ? 6 : 5, i0 = part.P.Count; var w = new V3(0, 1, tone);
            double wide = s * 1.25, tall = s * (full ? 0.95 : 0.55);   // the far ones are low mounds: a tall one reads as a tent on a skyline
            if (full) { Leaves(part, at, wide, tall, w, rs, eye); wide *= 0.8; tall *= 0.82; }   // the dome is only the dark inside of the bush
            void Add(V3 p) { part.P.Add(p); part.N.Add((p - at).Norm); part.UV.Add(new V2(p.X, p.Z)); part.W.Add(w); }
            for (int i = 0; i < n; i++) { double a = turn + 2 * Math.PI * i / n, k = full ? rs.Range(0.8, 1.15) : 1; Add(at + new V3(Math.Cos(a) * wide * k, -0.3, Math.Sin(a) * wide * k)); }
            if (full) for (int i = 0; i < n; i++) { double a = turn + 2 * Math.PI * (i + 0.5) / n, k = rs.Range(0.6, 0.85); Add(at + new V3(Math.Cos(a) * wide * k, tall * rs.Range(0.5, 0.75), Math.Sin(a) * wide * k)); }
            Add(at + new V3(0, tall, 0)); int top = part.P.Count - 1;
            if (full)
            {
                for (int i = 0; i < n; i++)
                {
                    int a = i0 + i, b = i0 + (i + 1) % n, m = i0 + n + i, m0 = i0 + n + (i + n - 1) % n;
                    part.Tri.Add(a); part.Tri.Add(m); part.Tri.Add(b);
                    part.Tri.Add(a); part.Tri.Add(m0); part.Tri.Add(m);
                    part.Tri.Add(m0); part.Tri.Add(top); part.Tri.Add(m);
                }
            }
            else for (int i = 0; i < n; i++) { part.Tri.Add(i0 + i); part.Tri.Add(top); part.Tri.Add(i0 + (i + 1) % n); }
        }

        /// Outcrops and boulders: angular blocks sunk in the slopes, most below the crag and on steep ground.
        void Boulders(MeshBuilder mb)
        {
            var part = mb.Of("land"); var rs = Rng.For("boulders", seed, Purpose.Wear);
            for (int k = 0; k < 5200; k++)
            {
                double a = rs.Range(0, 2 * Math.PI), rr = Rim(new V2(Math.Cos(a), Math.Sin(a))) + 8 + 800 * rs.Next() * rs.Next(), size = rs.Range(1.2, 3.4) * (rs.Chance(0.12) ? 2.2 : 1), u = rs.Next(); ulong shape = rs.NextU();
                var p = c + new V2(Math.Cos(a), Math.Sin(a)) * rr; double h = Height(p);
                if (h < Sea + 0.5) continue;
                double e = CragE(p, out _); if (e < 1.03 || InCorridor(p, 1.5 * Deg)) continue;
                double steep = 1 - Normal(p, h).Y;
                double want = 0.10 + S(0.05, 0.3, steep) * 0.5 + S(3.2, 1.2, e) * 0.55;
                if (u > want) continue;
                Rock(part, new V3(p.X, h, p.Y), size, new Rng(shape));
            }
        }
        static void Rock(Part part, V3 at, double size, Rng r)
        {
            int nu = 6, nv = 3, i0 = part.P.Count; double sx = size * r.Range(0.8, 1.5), sz = size * r.Range(0.7, 1.2), sy = size * r.Range(0.5, 0.9), rot = r.Range(0, 6.28);
            for (int j = 0; j <= nv; j++) for (int i = 0; i < nu; i++)
                {
                    double th = 2 * Math.PI * (i + 0.5 * j) / nu + rot, ph = (Math.PI * 0.5) * j / nv - 0.25, k = r.Range(0.72, 1.1);
                    // flattened tops and sides: squared-off rather than round
                    double cx = Math.Cos(th) * Math.Cos(ph), cz = Math.Sin(th) * Math.Cos(ph), cy = Math.Sin(ph);
                    double m = Math.Max(Math.Abs(cx), Math.Max(Math.Abs(cz), Math.Abs(cy) * 1.2)); double sq = 0.55 + 0.45 / Math.Max(m, 0.3);
                    var p = at + new V3(cx * sx * k * sq * 0.7, cy * sy * k * sq * 0.8, cz * sz * k * sq * 0.7);
                    part.P.Add(p); part.N.Add((p - at).Norm); part.UV.Add(new V2(p.X, p.Z)); part.W.Add(new V3(1, 0, r.Next()));
                }
            for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++)
                {
                    int q = i0 + j * nu + i, q2 = i0 + j * nu + (i + 1) % nu, u = q + nu, u2 = q2 + nu;
                    part.Tri.Add(q); part.Tri.Add(u); part.Tri.Add(q2); part.Tri.Add(q2); part.Tri.Add(u); part.Tri.Add(u2);
                }
            int cap = part.P.Count; var top = at + new V3(0, sy * 0.85, 0);
            part.P.Add(top); part.N.Add(new V3(0, 1, 0)); part.UV.Add(new V2(top.X, top.Z)); part.W.Add(new V3(1, 0, 0.5));
            for (int i = 0; i < nu; i++) { part.Tri.Add(i0 + nv * nu + i); part.Tri.Add(cap); part.Tri.Add(i0 + nv * nu + (i + 1) % nu); }
        }

        // ------------------------------------------------------------------ the citadel
        static readonly V3 Up = new V3(0, 1, 0);
        static void Q(MeshBuilder mb, string mat, V3 a, V3 b, V3 c, V3 d, V3 outward)
        {
            if (V3.Dot(V3.Cross(b - a, d - a), outward) < 0) mb.Quad(mat, a, d, c, b); else mb.Quad(mat, a, b, c, d);
        }
        /// A battered block: a rectangle in plan that narrows from its base (y0) to its top (y1).
        static void Block(MeshBuilder mb, string mat, V2 p, V2 dx, double y0, double y1, double hx0, double hz0, double hx1, double hz1, string topMat = null)
        {
            var dz = dx.Perp; int[,] cs = { { -1, -1 }, { 1, -1 }, { 1, 1 }, { -1, 1 } };
            V3 B(int k) => V3.Plan(p + dx * (cs[k, 0] * hx0) + dz * (cs[k, 1] * hz0), y0);
            V3 T(int k) => V3.Plan(p + dx * (cs[k, 0] * hx1) + dz * (cs[k, 1] * hz1), y1);
            for (int k = 0; k < 4; k++)
            {
                int k2 = (k + 1) % 4; var o = dx * ((cs[k, 0] + cs[k2, 0]) / 2.0) + dz * ((cs[k, 1] + cs[k2, 1]) / 2.0);
                Q(mb, mat, B(k), B(k2), T(k2), T(k), V3.Plan(o, 0));
            }
            Q(mb, topMat ?? mat, T(0), T(1), T(2), T(3), Up);
        }
        /// A polygon platform with battered sides: the ring at y0, drawn in by `inset` at y1.
        static List<V2> Platform(MeshBuilder mb, IList<V2> ring, double y0, double y1, double inset, string topMat)
        {
            var cen = Geo.Centroid(ring); var top = new List<V2>();
            foreach (var p in ring) { var d = p - cen; top.Add(cen + d.Norm * Math.Max(1, d.Len - inset)); }
            for (int i = 0; i < ring.Count; i++)
            {
                int j = (i + 1) % ring.Count; var o = V2.Lerp(ring[i], ring[j], 0.5) - cen;
                Q(mb, "ashlar", V3.Plan(ring[i], y0), V3.Plan(ring[j], y0), V3.Plan(top[j], y1), V3.Plan(top[i], y1), V3.Plan(o, 0));
            }
            mb.Floor(topMat, top, y1);
            return top;
        }
        /// A flat-roofed hall: battered walls, a roof slab that oversails them, a dark door and small high windows.
        static void Hall(MeshBuilder mb, V2 p, V2 face, double w, double d, double y, double h, Rng r, int storeys = 1)
        {
            var t = face.Perp;
            Block(mb, Mat.Wall, p, t, y - 1.5, y + h, w / 2 + 0.25, d / 2 + 0.25, w / 2, d / 2, Mat.Roof);
            Block(mb, Mat.Wall, p, t, y + h, y + h + 0.45, w / 2 + 0.3, d / 2 + 0.3, w / 2 + 0.3, d / 2 + 0.3, Mat.Roof);
            var f = V3.Plan(face, 0); var tt = V3.Plan(t, 0); var front = V3.Plan(p + face * (d / 2 + 0.2), y);
            void Dark(double x, double y0, double ww, double hh) => Q(mb, Mat.Dark, front + tt * (x - ww / 2) + Up * y0, front + tt * (x + ww / 2) + Up * y0, front + tt * (x + ww / 2) + Up * (y0 + hh), front + tt * (x - ww / 2) + Up * (y0 + hh), f);
            Dark(r.Range(-w * 0.2, w * 0.2), 0, 1.5, 2.5);
            for (int s = 0; s < storeys; s++)
            {
                int nw = 1 + r.Int(3); double wy = (h / storeys) * s + (h / storeys) - 1.6;
                for (int k = 0; k < nw; k++) Dark(-w / 2 + w * (k + 0.5 + r.Range(-0.2, 0.2)) / nw, wy, 0.7, 0.8);
            }
        }
        static void Column(MeshBuilder mb, V3 at, double h, double rad, string mat = Mat.Pottery)
        {
            // the Aegean column: a shaft that widens upward, a cushion capital, a square slab
            var prof = new List<V2> { new V2(rad * 1.25, 0), new V2(rad * 1.25, 0.25), new V2(rad * 0.82, 0.3), new V2(rad, h - 0.75), new V2(rad * 1.45, h - 0.62), new V2(rad * 1.6, h - 0.42), new V2(rad * 1.3, h - 0.3) };
            mb.Lathe(mat, at, prof, 10);
            Block(mb, "ashlar", new V2(at.X, at.Z), new V2(1, 0), at.Y + h - 0.3, at.Y + h, rad * 1.7, rad * 1.7, rad * 1.7, rad * 1.7);
        }
        /// The great hall: a columned porch between projecting side walls, a deep doorway, a raised
        /// lantern over the hearth. The porch faces `face`.
        static void GreatHall(MeshBuilder mb, V2 p, V2 face, double y, Rng r)
        {
            var t = face.Perp; double w = r.Range(26, 30), d = r.Range(15, 18), h = r.Range(9.0, 10.5), porch = 6.0;
            Block(mb, "ashlar", p + face * (porch / 2), t, y - 2, y + 1.1, w / 2 + 2.4, (d + porch) / 2 + 2.4, w / 2 + 1.6, (d + porch) / 2 + 1.6);
            y += 1.1;
            Block(mb, Mat.Wall, p, t, y, y + h, w / 2 + 0.2, d / 2 + 0.2, w / 2, d / 2, Mat.Roof);
            var pc = p + face * (d / 2 + porch / 2);
            // side walls of the porch, the beam over the columns, the porch roof and the cornice round the whole roof
            foreach (int sgn in new[] { -1, 1 }) Block(mb, Mat.Wall, pc + t * (sgn * (w / 2 - 0.55)), t, y, y + h, 0.6, porch / 2, 0.55, porch / 2);
            Block(mb, Mat.Timber, p + face * (d / 2 + porch - 0.55), t, y + h - 1.5, y + h - 0.7, w / 2, 0.5, w / 2, 0.5);
            Block(mb, Mat.Timber, p + face * (porch / 2), t, y + h - 0.7, y + h, w / 2 + 0.5, (d + porch) / 2 + 0.5, w / 2 + 0.5, (d + porch) / 2 + 0.5, Mat.Roof);
            Block(mb, Mat.Wall, p + face * (porch / 2), t, y + h, y + h + 0.5, w / 2 + 0.8, (d + porch) / 2 + 0.8, w / 2 + 0.8, (d + porch) / 2 + 0.8, Mat.Roof);
            int cols = 6; for (int k = 0; k < cols; k++) { var q = p + face * (d / 2 + porch - 0.6) + t * ((k + 0.5) / cols * (w - 3.2) - (w - 3.2) / 2); Column(mb, new V3(q.X, y, q.Y), h - 1.5, 0.5); }
            // the doorway in the back wall of the porch
            var f = V3.Plan(face, 0); var tt = V3.Plan(t, 0); var back = V3.Plan(p + face * (d / 2 + 0.25), y);
            Q(mb, Mat.Dark, back - tt * 1.5, back + tt * 1.5, back + tt * 1.5 + Up * 4.4, back - tt * 1.5 + Up * 4.4, f);
            Block(mb, Mat.Timber, p + face * (d / 2 + 0.3), t, y + 4.4, y + 5.0, 2.1, 0.3, 2.1, 0.3);
            // (the lantern over the hearth has fallen: the hall stands open-topped in places, a ruin among ruins)
        }

        /// A colonnade: a back wall, end walls and a flat roof on a row of columns, open toward `face`.
        static void Stoa(MeshBuilder mb, V2 p, V2 face, double y, double w)
        {
            var t = face.Perp; double d = 5.5, h = 4.8;
            Block(mb, Mat.Wall, p - face * (d / 2 - 0.4), t, y, y + h, w / 2, 0.45, w / 2, 0.4);
            foreach (int sgn in new[] { -1, 1 }) Block(mb, Mat.Wall, p + t * (sgn * (w / 2 - 0.4)), t, y, y + h, 0.45, d / 2, 0.4, d / 2);
            Block(mb, Mat.Timber, p, t, y + h, y + h + 0.45, w / 2 + 0.4, d / 2 + 0.5, w / 2 + 0.4, d / 2 + 0.5, Mat.Roof);
            Block(mb, Mat.Wall, p, t, y + h + 0.45, y + h + 0.85, w / 2 + 0.6, d / 2 + 0.7, w / 2 + 0.6, d / 2 + 0.7, Mat.Roof);
            int cols = (int)(w / 3.6); for (int k = 0; k < cols; k++) { var q = p + face * (d / 2 - 0.5) + t * ((k + 0.5) / cols * (w - 2.4) - (w - 2.4) / 2); Column(mb, new V3(q.X, y, q.Y), h, 0.36); }
            var f = V3.Plan(face, 0); var tt = V3.Plan(t, 0); var back = V3.Plan(p - face * (d / 2 - 0.9), y);
            Q(mb, Mat.Dark, back - tt * (w / 2 - 1), back + tt * (w / 2 - 1), back + tt * (w / 2 - 1) + Up * (h - 0.3), back - tt * (w / 2 - 1) + Up * (h - 0.3), f);
        }

        /// What stands on the crag: not a town and not a fortress, only what is left of something very old.
        /// A broken ring of rough wall follows the rock; one tower stump leans; a few standing stones and
        /// stubby columns show against the sky; trees bent by the wind hold the edge; a worn stair climbs
        /// the landward face. Greenery has the ledges. Nothing here explains itself. All from the seed.
        public void Citadel(MeshBuilder mb)
        {
            var keep = mb.Weights; mb.Weights = p => new V3(0, 0, 0);
            var rc = Rng.For("citadel", seed, Purpose.Structure); var green = new List<V3>(); var land = mb.Of("land"); int citTri0 = land.Tri.Count;
            int n = 30; var ring = new List<V2>(); var angs = new List<double>(); double top = CitadelTop;
            for (int i = 0; i < n; i++) { double a = 2 * Math.PI * (i + rc.Range(-0.22, 0.22)) / n - Math.PI; angs.Add(a); ring.Add(CragPoint(a, rc.Range(0.9, 0.96))); }
            // ---- the broken ring: runs in pieces of uneven height, most down to a few courses, many gone ----
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n; var a = ring[i]; var b = ring[j]; var dir = (b - a).Norm; var o = dir.Perp;
                if (V2.Dot(o, V2.Lerp(a, b, 0.5) - CitadelAt) < 0) o = o * -1;
                double full = rc.Range(4.5, 7.5);
                for (int pc = 0; pc < 3; pc++)
                {
                    double u = rc.Next(), f = u < 0.09 ? 1 : u < 0.36 ? rc.Range(0.15, 0.7) : 0;
                    var pa = V2.Lerp(a, b, pc / 3.0) - dir * rc.Range(0.2, 0.9); var pb = V2.Lerp(a, b, (pc + 1) / 3.0) + dir * rc.Range(0.2, 0.9); double py = Height(V2.Lerp(pa, pb, 0.5)) + full * f;
                    if (f == 0) { if (rc.Chance(0.4)) for (int k = 0; k < 3; k++) { var q = V2.Lerp(pa, pb, rc.Next()) + o * rc.Range(-2, 3); Rock(land, new V3(q.X, Height(q), q.Y), rc.Range(0.7, 1.5), new Rng(rc.NextU())); } continue; }   // fallen: only its stones lie about
                    WallRun(mb, pa, pb, o + dir * rc.Range(-0.06, 0.06), py, false);
                    if (rc.Chance(0.55)) green.Add(V3.Plan(V2.Lerp(pa, pb, rc.Range(0.2, 0.8)) + o * rc.Range(-0.6, 1.3), py - 0.3));
                }
            }
            // ---- one tower stump, leaning, on the corner the town sees ----
            {
                int ti = 0; double bestT = -1e9; for (int i = 0; i < n; i++) { double sc = -V2.Dot((ring[i] - CitadelAt).Norm, (CitadelAt - Eye).Norm) + rc.Range(0, 0.3); if (sc > bestT) { bestT = sc; ti = i; } }
                var at = ring[ti] - (ring[ti] - CitadelAt).Norm * 2.5; var d = new V2(Math.Cos(rc.Range(0, 3.14)), Math.Sin(rc.Range(0, 3.14))); var lean = new V2(windX, windY) * rc.Range(0.5, 0.8);
                double y = Height(at) - 2, tw = rc.Range(3.2, 4.0), h1 = rc.Range(5, 6.5), h2 = h1 + rc.Range(3.5, 5), h3 = h2 + rc.Range(2, 3.5);
                Block(mb, "ashlar", at, d, y, y + h1, tw + 0.7, tw + 0.7, tw, tw);
                Block(mb, "ashlar", at + lean, d, y + h1, y + h2, tw * 0.97, tw * 0.97, tw * 0.9, tw * 0.9);
                Block(mb, "ashlar", at + lean * 2 + d * (tw * 0.4), d, y + h2, y + h3, tw * 0.45, tw * 0.85, tw * 0.3, tw * 0.7);   // one broken corner stands higher
                green.Add(V3.Plan(at + lean * 2 - d * (tw * 0.4), y + h2 - 0.3));
            }
            // ---- standing stones on the brow toward the town; stubby columns of something roofless further in ----
            var brow = CitadelAt - (CitadelAt - Eye).Norm * (Ry * 0.45) + tang * rc.Range(-25, 25);
            StoneRing(land, brow, Height, rc);
            var court = CitadelAt + tang * rc.Range(-50, 50) + view * rc.Range(-10, 10); var cd = new V2(Math.Cos(rc.Range(0, 3.14)), Math.Sin(rc.Range(0, 3.14)));
            for (int k = 0; k < 5; k++)
            {
                if (rc.Chance(0.3)) continue;
                var q = court + cd * ((k - 2) * 3.1) + cd.Perp * rc.Range(-0.3, 0.3); Column(mb, new V3(q.X, Height(q) - 0.2, q.Y), rc.Range(1.6, 3.8), 0.5, "ashlar");
            }
            // ---- wind-bent trees on the edge ----
            for (int k = 0; k < 7; k++) { var q = CragPoint(rc.Range(-Math.PI, Math.PI), rc.Range(0.55, 0.93)); WindTree(mb, new V3(q.X, Height(q) - 0.2, q.Y), rc); }
            // ---- a worn stair cut up the landward face, wandering with the rock ----
            {
                double a = gateAng + rc.Range(-0.2, 0.2), e = 2.3, turn = (rc.Chance(0.5) ? 1 : -1) * 0.004;
                for (int k = 0; k < 900 && e > 0.97; k++)
                {
                    var q = CragPoint(a, e); var q2 = CragPoint(a + turn, e - 0.004); var d = (q2 - q).Norm; double y = Height(q);
                    if (k % 2 == 0) Block(mb, Mat.Stone, q, d, y - 0.6, y + 0.1, 0.5, rc.Range(0.7, 1.1), 0.45, rc.Range(0.65, 0.95));
                    a += turn * (1 + 0.6 * Math.Sin(k * 0.05)); e -= 0.004 * Math.Max(0.25, 1.4 - 2.2 * (1 - Normal(q, y, 0.8).Y));   // slower where it is steep: the stair slants across the face
                    if (k % 140 == 139) turn = -turn;
                }
            }
            // ---- overgrown: on the broken wall, in the hollow of the platform, on the ledges of the cliff ----
            for (int k = 0; k < 1300; k++)
            {
                var q = CragPoint(rc.Range(-Math.PI, Math.PI), rc.Range(0.3, 2.1)); double e = CragE(q, out _), h = Height(q);
                if (h < Sea + 1 || e > 0.99 && 1 - Normal(q, h, 0.8).Y > 0.4 || nz.At(q.X / 26 + 5, q.Y / 26) < 0.4) continue;   // in drifts; ledges, never the sheer faces
                green.Add(new V3(q.X, h - 0.2, q.Y));
            }
            foreach (var g in green)
            {
                double eyeD = (new V2(g.X, g.Z) - Eye).Len; Bush(land, g, rc.Range(0.8, 1.9), rc.Next() * 0.6, rc.Range(0, 6.28), true, rc, eyeD);
                if (rc.Chance(0.5)) Bush(land, g + new V3(rc.Range(-1.5, 1.5), -0.2, rc.Range(-1.5, 1.5)), rc.Range(0.6, 1.3), rc.Next() * 0.6, rc.Range(0, 6.28), true, rc, eyeD);
            }
            mb.Weights = keep;
            FixWinding(mb.Of("land"), citTri0);   // the crag's own growth and stones, as the rest of the land
        }

        /// A tree the wind has bent: the trunk leans and curves downwind, the crown is swept out flat behind it.
        void WindTree(MeshBuilder mb, V3 at, Rng r)
        {
            var bark = mb.Of(Mat.Bark); var wind = new V3(windX, 0, windY); var cross = new V3(-windY, 0, windX); int ns = 7, nc = 5, i0 = bark.P.Count;
            double h = r.Range(2.6, 4.4), bend = r.Range(0.5, 1.0), r0 = r.Range(0.16, 0.26); V3 tip = at;
            for (int j = 0; j <= ns; j++)
            {
                double t = j / (double)ns; var ctr = at + Up * (h * t * (1 - 0.25 * t * bend)) + wind * (h * bend * t * t * 0.9) + cross * (0.18 * Math.Sin(t * 5 + bend * 9));
                tip = ctr; double rad = r0 * (1 - 0.72 * t);
                for (int k = 0; k < nc; k++) { double a = 2 * Math.PI * k / nc; var o = wind * (Math.Cos(a) * rad) + cross * (Math.Sin(a) * rad); bark.P.Add(ctr + o); bark.N.Add(o.Norm); bark.UV.Add(new V2(k * 0.2, ctr.Y)); bark.W.Add(new V3(0, 0, 0)); }
            }
            for (int j = 0; j < ns; j++) for (int k = 0; k < nc; k++)
                {
                    int k2 = (k + 1) % nc, q = i0 + j * nc + k, q2 = i0 + j * nc + k2, u = q + nc, u2 = q2 + nc;
                    bark.Tri.Add(q); bark.Tri.Add(q2); bark.Tri.Add(u2); bark.Tri.Add(q); bark.Tri.Add(u2); bark.Tri.Add(u);
                    bark.Tri.Add(q); bark.Tri.Add(u2); bark.Tri.Add(q2); bark.Tri.Add(q); bark.Tri.Add(u); bark.Tri.Add(u2);
                }
            var land = mb.Of("land"); double eyeD = (new V2(at.X, at.Z) - Eye).Len; int lumps = 5 + r.Int(4);
            for (int k = 0; k < lumps; k++)
            {
                double along = r.Range(-0.3, 2.8) * (0.6 + bend * 0.6);
                Bush(land, tip + wind * along + cross * r.Range(-0.9, 0.9) + Up * (r.Range(-0.5, 0.25) - 0.12 * along), r.Range(0.55, 1.0) * (1 - 0.15 * along / 3), r.Range(0.05, 0.4), r.Range(0, 6.28), true, r, eyeD);
            }
        }

        /// One run of the ring wall: battered outside, upright inside, with a breastwork along its outer edge.
        void WallRun(MeshBuilder mb, V2 a, V2 b, V2 o, double yt, bool breastwork = true)
        {
            double th = 1.7; V2 fa = a + o * th, fb = b + o * th;
            double ya = Math.Min(Height(fa + o * 3), Height(a)) - 4, yb = Math.Min(Height(fb + o * 3), Height(b)) - 4;
            V2 ba = fa + o * (0.13 * (yt - ya)), bb = fb + o * (0.13 * (yt - yb));
            var o3 = V3.Plan(o, 0); var along = V3.Plan((b - a).Norm, 0);
            Q(mb, "ashlar", V3.Plan(ba, ya), V3.Plan(bb, yb), V3.Plan(fb, yt), V3.Plan(fa, yt), o3);                                   // outer face
            Q(mb, "ashlar", V3.Plan(a - o * th, ya), V3.Plan(b - o * th, yb), V3.Plan(b - o * th, yt), V3.Plan(a - o * th, yt), o3 * -1); // inner face
            Q(mb, "ashlar", V3.Plan(a - o * th, yt), V3.Plan(b - o * th, yt), V3.Plan(fb, yt), V3.Plan(fa, yt), Up);                     // wall walk
            Q(mb, "ashlar", V3.Plan(a - o * th, ya), V3.Plan(ba, ya), V3.Plan(fa, yt), V3.Plan(a - o * th, yt), along * -1);
            Q(mb, "ashlar", V3.Plan(b - o * th, yb), V3.Plan(bb, yb), V3.Plan(fb, yt), V3.Plan(b - o * th, yt), along);
            var mid = V2.Lerp(fa, fb, 0.5) - o * 0.45;
            if (breastwork) Block(mb, "ashlar", mid, (b - a).Norm, yt, yt + 1.15, (b - a).Len / 2, 0.45, (b - a).Len / 2, 0.4);
        }

        /// The gate: two towers standing forward of the wall, a deep passage under a great lintel, and
        /// the ramp that climbs to it along the foot of the wall from the saddle.
        void Gate(MeshBuilder mb, V2 a, V2 b, V2 o, double yt, Rng rc)
        {
            var dir = (b - a).Norm; var mid = V2.Lerp(a, b, 0.5); double half = (b - a).Len / 2, gap = 2.3;
            WallRun(mb, a - dir * 1.2, mid - dir * (gap + 3), o, yt); WallRun(mb, mid + dir * (gap + 3), b + dir * 1.2, o, yt);
            double sill = Height(mid);
            foreach (int sgn in new[] { -1, 1 })
            {
                var at = mid + dir * (sgn * (gap + 3.6)) + o * 3.0; double y0 = Height(at + o * 5) - 5, y1 = yt + rc.Range(2.5, 4.0), bat = 0.1 * (y1 - y0);
                Block(mb, "ashlar", at, dir, y0, y1, 3.6 + bat, 5.2 + bat, 3.6, 5.2);
                Block(mb, "ashlar", at - o * 0.8, dir, y1, y1 + 1.6, 3.0, 4.0, 2.9, 3.9, Mat.Roof);
            }
            // lintel, the wall above it, the dark passage
            Block(mb, "ashlar", mid + o * 0.6, dir, sill + 4.2, sill + 5.6, gap + 1.6, 1.9, gap + 1.6, 1.9);
            Block(mb, "ashlar", mid, dir, sill + 5.6, yt, gap + 1.2, 1.7, gap + 1.2, 1.7);
            var o3 = V3.Plan(o, 0); var d3 = V3.Plan(dir, 0); var p0 = V3.Plan(mid + o * 0.4, sill - 0.5);
            Q(mb, Mat.Dark, p0 - d3 * gap, p0 + d3 * gap, p0 + d3 * gap + Up * 4.8, p0 - d3 * gap + Up * 4.8, o3);
            // the ramp: down along the wall on the side that falls toward the saddle
            int turn = Height(mid + dir * 60 + o * 14) < Height(mid - dir * 60 + o * 14) ? 1 : -1;
            var pts = new List<V2>(); var hs = new List<double>(); int steps = 16; double len = rc.Range(95, 125);
            for (int k = 0; k <= steps; k++)
            {
                double s = len * k / steps; var q = mid + o * (7.5 + 0.06 * s) + dir * (turn * s);
                // follow the wall's curve: keep the same distance from the crag's edge
                double e = CragE(q, out var qa); q = CragPoint(qa, Math.Max(e, 1.02 + 0.0016 * s));
                pts.Add(q); hs.Add(0);
            }
            double end = Height(pts[steps]) + 0.3;
            for (int k = 0; k <= steps; k++) hs[k] = Math.Max(Lerp(sill - 0.3, end, (double)k / steps), Height(pts[k]) + 0.25);
            mb.Weights = p => new V3(1, 0, 0);
            for (int k = 0; k < steps; k++)
            {
                var d2 = (pts[k + 1] - pts[k]).Norm; var w2 = d2.Perp; if (V2.Dot(w2, pts[k] - CitadelAt) < 0) w2 = w2 * -1;
                V2 i0 = pts[k] - w2 * 2.6, o0 = pts[k] + w2 * 2.6, i1 = pts[k + 1] - w2 * 2.6, o1 = pts[k + 1] + w2 * 2.6;
                Q(mb, Mat.Ground, V3.Plan(i0, hs[k]), V3.Plan(o0, hs[k]), V3.Plan(o1, hs[k + 1]), V3.Plan(i1, hs[k + 1]), Up);
                // the retaining wall under its outer edge, and a kerb of blocks along it
                double f0 = Math.Min(Height(o0 + w2 * 2), hs[k]) - 2.5, f1 = Math.Min(Height(o1 + w2 * 2), hs[k + 1]) - 2.5;
                Q(mb, "ashlar", V3.Plan(o0 + w2 * (0.12 * (hs[k] - f0)), f0), V3.Plan(o1 + w2 * (0.12 * (hs[k + 1] - f1)), f1), V3.Plan(o1, hs[k + 1] + 0.7), V3.Plan(o0, hs[k] + 0.7), V3.Plan(w2, 0));
                Q(mb, "ashlar", V3.Plan(o0 - w2 * 0.7, hs[k] + 0.7), V3.Plan(o1 - w2 * 0.7, hs[k + 1] + 0.7), V3.Plan(o1, hs[k + 1] + 0.7), V3.Plan(o0, hs[k] + 0.7), Up);
                Q(mb, "ashlar", V3.Plan(o0 - w2 * 0.7, hs[k] - 0.2), V3.Plan(o1 - w2 * 0.7, hs[k + 1] - 0.2), V3.Plan(o1 - w2 * 0.7, hs[k + 1] + 0.7), V3.Plan(o0 - w2 * 0.7, hs[k] + 0.7), V3.Plan(w2, 0) * -1);
            }
            mb.Weights = p => new V3(0, 0, 0);
        }
    }
}
