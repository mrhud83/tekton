// The one continuous zoom: from the outdoor camera over the player, up over the village and the island, out to
// the hand-drawn chart, and back. Everything here is a plain function of one number, so it runs the same both
// ways and can stop anywhere. tools/zoom/zoom.js is the same maths for the browser; ZoomTests holds them together.
//
// Lengths are plan metres (x east, y north) and heights are metres above the sea. The chart lies on the sea's
// own surface, so a point of the shore and its place on the chart are one point in space: no camera can part them.
using System;

namespace Tekton
{
    /// Where the home island lies on the great chart (tools/zoom/data/home.json, written by tools/zoom/bake.py).
    public sealed class ChartPlace
    {
        public double W = 2400, H = 1560;          // the sheet, in its own px, y down
        public V2 Home; public double HomeR = 80;  // the island's middle on the sheet, and how far its furthest cape reaches
        public V2 Mid; public double R = 13000;    // the same two in plan metres
        public double Shear = 0.8;                 // a height leans this far up the sheet, per metre: the cotangent of the tilt it is drawn from
        public double Lift = 3.4;                  // on the whole chart mountains stand this many times their height
        public double Metres => R / HomeR;         // metres to one sheet px
        public V2 ToSheet(V2 p) => new V2(Home.X + (p.X - Mid.X) / Metres, Home.Y - (p.Y - Mid.Y) / Metres);
        public V2 ToPlan(V2 s) => new V2(Mid.X + (s.X - Home.X) * Metres, Mid.Y - (s.Y - Home.Y) * Metres);
    }

    /// What one value of the zoom gives. Angles are in degrees.
    public struct ZoomView
    {
        public double Z, Across;                   // the zoom, and metres of ground across the screen's shorter side
        public V3 Eye, Focus, Right, Up, Forward;  // y is height above the sea
        public double Distance, Tilt, Heading, Fov, Aspect;   // tilt: down from level; heading: from north toward east; fov: top to bottom
        public double Drawn;                       // 0 the living island, 1 the drawn one
        public double Flat;                        // how far the drawn ground has settled onto the sheet
        public double Lift;                        // how tall the drawn mountains stand, 1 is true
        public double Told;                        // how far the rest of the chart has been written, outward from home
        public double Afoot;                       // 0 in the air, 1 standing in the street

        /// Screen place of a point: -1..1 across and up. Z is the distance along the view.
        public V3 Project(V3 p)
        {
            var d = p - Eye; double z = V3.Dot(d, Forward), t = Math.Tan(Fov * Math.PI / 360);
            return new V3(V3.Dot(d, Right) / (z * t * Aspect), V3.Dot(d, Up) / (z * t), z);
        }
        /// The place on the sheet (the sea's surface, in plan metres) seen at a point of the screen.
        public V2 OnSheet(double sx, double sy)
        {
            double t = Math.Tan(Fov * Math.PI / 360); var d = Forward + Right * (sx * t * Aspect) + Up * (sy * t); double k = -Eye.Y / d.Y;
            return new V2(Eye.X + d.X * k, Eye.Z + d.Z * k);
        }
    }

    /// Someone standing in the street: their eye, which way they look (degrees, from north toward east, and down from level) and how wide.
    public struct Walker { public V3 Eye; public double Heading, Tilt, Fov; }

    /// What a hand has changed of the authored view while in the sky: the ground slid under it, metres; turned and tipped,
    /// degrees; and how much higher the ground is there than at home. All are differences, so letting them go never jumps.
    public struct Free
    {
        public V2 Pan; public double Turn, Lean, Rise;
        public Free(V2 pan, double turn = 0, double lean = 0, double rise = 0) { Pan = pan; Turn = turn; Lean = lean; Rise = rise; }
    }

    public sealed class Zoom
    {
        public readonly ChartPlace Chart; public readonly double Aspect;
        readonly V3 eye0, look0; readonly double fov0, tilt0, heading0, across0, across1, island, small; readonly V2 rest;

        /// eye and look: the outdoor camera at the closest (camera `follow`), heights above the sea. aspect: width over height.
        public Zoom(V3 eye, V3 look, double fov, ChartPlace chart, double aspect)
        {
            Chart = chart; Aspect = aspect; eye0 = eye; look0 = look; fov0 = fov; small = Math.Min(1, aspect);
            var d = look - eye; tilt0 = Math.Atan2(-d.Y, Math.Sqrt(d.X * d.X + d.Z * d.Z)) * Deg; heading0 = Math.Atan2(d.X, d.Z) * Deg;
            across0 = 2 * d.Len * Math.Tan(fov / 2 / Deg) * small; island = 2 * chart.R;
            // furthest out: a wide screen shows the whole sheet; a tall one the title, whole and centred at the top, and all the height of the map under it
            bool up = aspect < 1; double tall = up ? Math.Max(chart.H, TitleWide * 1.08 / aspect) : Math.Max(chart.H, chart.W / aspect) * 1.04, wide = tall * aspect; across1 = tall * chart.Metres * small;
            rest = chart.ToPlan(up ? new V2(wide < chart.W ? Math.Max(wide / 2, Math.Min(chart.W - wide / 2, TitleX)) : chart.W / 2, tall / 2 - (tall - chart.H) * 0.8) : new V2(chart.W / 2, chart.H / 2));
        }

        const double Deg = 180 / Math.PI;
        /// Where the change begins and ends, in island widths across the screen's shorter side.
        public const double InkFrom = 0.40, InkTo = 1.9;
        /// By this many island widths across, the view looks straight down.
        public const double Flat = 0.7;
        /// The title on the sheet: its middle and how wide it is, in sheet px.
        public const double TitleX = 887, TitleWide = 700;

        /// How much further round a pinch goes: spreading the fingers by `ratio` moves the ground by the same ratio at every height.
        /// `least` is Street where there is a street to land in.
        public double Pinch(double z, double ratio, double least = 0) => Math.Max(least, Math.Min(1, z - Math.Log(ratio) / Math.Log(across1 / across0)));
        /// Below 0 the view leaves the outdoor camera and comes down to a pair of eyes in the street; here it has arrived.
        public const double Street = -0.2;
        /// The zoom value at which this many metres lie across the screen's shorter side.
        public double ZFor(double across) => Math.Log(across / across0) / Math.Log(across1 / across0);

        /// 0 to 1 as `across` goes from a to b, even in how far the fingers move, with no corner at either end.
        static double Ease(double a, double b, double across) { double t = Math.Max(0, Math.Min(1, Math.Log(across / a) / Math.Log(b / a))); return t * t * t * (t * (t * 6 - 15) + 10); }

        /// pan: how far the chart has been dragged, in plan metres. It counts only on the chart and is let go on the way down.
        /// who: where to land, for z below 0.
        public ZoomView At(double z, V2 pan = default, Walker? who = null, Free free = default)
        {
            double A = across0 * Math.Pow(across1 / across0, z), inkTo = island * InkTo, end = Math.Max(across1, inkTo * 1.5); var v = new ZoomView { Z = z, Across = A, Aspect = Aspect };
            v.Drawn = Ease(island * InkFrom, inkTo, A);
            v.Flat = Ease(island * InkFrom * 2, inkTo, A);
            double sheet = Ease(inkTo, end, A);
            v.Lift = 1 + (Chart.Lift - 1) * sheet;
            v.Told = Math.Max(0, Math.Min(1, Math.Log(A / (island * 0.95)) / Math.Log(end * 0.94 / (island * 0.95))));

            // the lens narrows as it climbs, so the island stands as a pen draws it, without near and far
            v.Fov = fov0 + (24 - fov0) * Ease(1200, 13000, A);
            // it looks straight down before the island fills the screen, and nothing leans after
            v.Tilt = tilt0 + (90 - tilt0) * Ease(100, island * Flat, A);
            v.Heading = 0;      // north, at every height: the view never turns by itself, only a hand turns it, and the sheet at the very top lies straight again

            double hand = Hand(A), sheetward = Sheetward(A); v.Heading += (((free.Turn % 360) + 540) % 360 - 180) * (1 - sheetward); v.Tilt = Math.Max(Math.Min(v.Tilt, Lowest), Math.Min(Math.Max(v.Tilt, Highest), v.Tilt + free.Lean * hand));

            var look = new V2(look0.X, look0.Z); var at = look + (rest + pan - look) * sheetward + free.Pan * (1 - sheetward);      // straight up over the place below; only at the very top does the sheet draw the view to its own middle
            v.Focus = V3.Plan(at, look0.Y * (1 - Ease(100, 6000, A)) + free.Rise * hand);
            v.Distance = A / small / (2 * Math.Tan(v.Fov / 2 / Deg));
            V3 eye = default; if (z < 0 && who is Walker w)
            {
                double u = Math.Min(1, z / Street), k = u * u * u * (u * (u * 6 - 15) + 10), way = (w.Heading - v.Heading) % 360; if (way > 180) way -= 360; if (way < -180) way += 360;
                eye = Aim(ref v); eye = eye + (w.Eye - eye) * k; v.Heading += way * k; v.Tilt += (w.Tilt - v.Tilt) * k; v.Fov += (w.Fov - v.Fov) * k; v.Afoot = k;
            }
            var from = Aim(ref v); if (v.Afoot > 0) { v.Eye = eye; v.Focus = eye + v.Forward * v.Distance; } else v.Eye = from;
            return v;
        }
        /// The three directions of a view, from its heading and tilt; gives back the eye that looks at its focus.
        static V3 Aim(ref ZoomView v)
        {
            double h = v.Heading / Deg, t = v.Tilt / Deg, sh = Math.Sin(h), ch = Math.Cos(h), st = Math.Sin(t), ct = Math.Cos(t);
            v.Forward = new V3(sh * ct, -st, ch * ct); v.Right = new V3(ch, 0, -sh); v.Up = new V3(sh * st, ct, ch * st);
            return v.Focus - v.Forward * v.Distance;
        }

        // ---- a hand on the map ----
        /// How flat and how steep a hand may tip the view, degrees down from level; and the opening view, metres back from home.
        public const double Lowest = 12, Highest = 86, Opening = 2300, OpeningTilt = 13;
        /// How much of a turn or a tip still counts: all of it over the island, none once the pen has begun to settle the ground onto the sheet.
        public double Hand(double across) => 1 - Ease(6000, island * Flat, across);
        double Sheetward(double across) { double inkTo = island * InkTo; return Ease(inkTo * 0.8, Math.Max(across1, inkTo * 1.5), across); }

        /// Slide the ground by this many metres at zoom z: shared between the sky's pan and the chart's so the whole of it is seen.
        public (V2 pan, Free free) Slide(double z, V2 pan, Free free, V2 by)
        {
            double k = Sheetward(across0 * Math.Pow(across1 / across0, z)), all = k * k + (1 - k) * (1 - k);
            if (k > 0) pan = Drag(pan, by * (k / all)); free.Pan = free.Pan + by * ((1 - k) / all);
            // the living island is all there is under the sky: the view does not leave it
            double far = free.Pan.Len, most = Chart.R * 1.1; if (far > most) free.Pan = free.Pan * (most / far); return (pan, free);
        }
        /// The place on the level at height h under a point of the screen (-1..1 across and up); near or over the horizon, a far place that way.
        public static V2 Under(ZoomView v, double sx, double sy, double h)
        {
            double t = Math.Tan(v.Fov / 2 / Deg); var d = v.Forward + v.Right * (sx * t * v.Aspect) + v.Up * (sy * t); double k = d.Y < -1e-6 ? (h - v.Eye.Y) / d.Y : 1e18, most = v.Distance * 9 / Math.Sqrt(d.X * d.X + d.Z * d.Z + 1e-12);
            k = Math.Max(0, Math.Min(k, most)); return new V2(v.Eye.X + d.X * k, v.Eye.Z + d.Z * k);
        }

        /// One flight between two views as a plain function of t, 0 to 1: it climbs only as high as the way is long, then comes down
        /// (the smooth path of van Wijk and Nuij, 2003). `Seconds` is how long it should take.
        public (double z, Free free) Fly(double z0, Free a, double z1, Free b, double t)
        {
            var (S, r0, d, w0) = Way(z0, a, z1, b); double u = Math.Max(0, Math.Min(1, t)), k = u * u * u * (u * (u * 6 - 15) + 10), s = S * k, w, along, turn = (b.Turn - a.Turn) % 360; if (turn > 180) turn -= 360; if (turn < -180) turn += 360;
            if (d < 1e-3 * w0) { w = w0 * Math.Pow(across1 / across0, (z1 - z0) * k); along = k; }
            else { w = w0 * Math.Cosh(r0) / Math.Cosh(Bold * s + r0); along = w0 / (Bold * Bold) * (Math.Cosh(r0) * Math.Tanh(Bold * s + r0) - Math.Sinh(r0)) / d; }
            return (ZFor(w), new Free(a.Pan + (b.Pan - a.Pan) * along, a.Turn + turn * k, a.Lean + (b.Lean - a.Lean) * k, a.Rise + (b.Rise - a.Rise) * along));
        }
        public double Seconds(double z0, Free a, double z1, Free b) => Math.Max(1.6, Math.Min(7.5, 1.4 + 0.92 * Way(z0, a, z1, b).S));
        const double Bold = 1.3;
        (double S, double r0, double d, double w0) Way(double z0, Free a, double z1, Free b)
        {
            double w0 = across0 * Math.Pow(across1 / across0, z0), w1 = across0 * Math.Pow(across1 / across0, z1), d = (b.Pan - a.Pan).Len, q = Bold * Bold; if (d < 1e-3 * w0) return (Math.Abs(Math.Log(w1 / w0)) / Bold, 0, d, w0);
            double R(double e) => e > 0 ? -Math.Log(Math.Sqrt(e * e + 1) + e) : Math.Log(Math.Sqrt(e * e + 1) - e); double r0 = R((w1 * w1 - w0 * w0 + q * q * d * d) / (2 * w0 * q * d)), r1 = R((w1 * w1 - w0 * w0 - q * q * d * d) / (2 * w1 * q * d));
            return ((r1 - r0) / Bold, r0, d, w0);
        }

        /// The view the game opens on: home in the middle of the frame, the way it faces and as far back as given above.
        public (double z, Free free) Open(double heading)
        {
            double z = ZFor(2 * Opening * Math.Tan(fov0 / 2 / Deg) * small); for (int i = 0; i < 12; i++) { var w = At(z); z = ZFor(w.Across * Opening / w.Distance); }
            var v = At(z); double turn = (heading - v.Heading) % 360; if (turn > 180) turn -= 360; if (turn < -180) turn += 360; return (z, new Free(default, turn, OpeningTilt - v.Tilt));
        }

        // ---- past the edge of the chart ----
        /// Sheet px: being lost begins this far inside the sheet's edge, and is complete this far beyond it.
        public const double LostFrom = 60, LostAt = 360;
        /// The ground kept across the screen's shorter side when looking over home, metres; and how long the way back takes, seconds.
        public const double OverHome = 620, HomewardSeconds = 9;

        /// The one state the interface needs: 0 on the charted sea, 1 wholly lost. For a voyage give the boat's own plan place;
        /// for a drag use the view.
        public double Adrift(V2 plan) { double t = Math.Max(0, Math.Min(1, (Beyond(Chart.ToSheet(plan)) + LostFrom) / (LostFrom + LostAt))); return t * t * t * (t * (t * 6 - 15) + 10); }
        public double Adrift(ZoomView v) => Adrift(new V2(v.Focus.X, v.Focus.Z));
        /// Sheet px from the sheet's edge: below 0 on it, above 0 past it.
        double Beyond(V2 s)
        {
            double x = Math.Abs(s.X - Chart.W / 2) - Chart.W / 2, y = Math.Abs(s.Y - Chart.H / 2) - Chart.H / 2;
            return Math.Sqrt(Math.Max(x, 0) * Math.Max(x, 0) + Math.Max(y, 0) * Math.Max(y, 0)) + Math.Min(0, Math.Max(x, y));
        }
        /// The pan that puts a plan place (a boat, say) in the middle of the chart.
        public V2 PanTo(V2 plan) => plan - rest;
        /// A drag on the chart. Past the edge it goes ever more heavily outward, freely back, and never further than lost.
        public V2 Drag(V2 pan, V2 by)
        {
            V2 a = rest + pan, b = a + by; double before = Beyond(Chart.ToSheet(a)), after = Beyond(Chart.ToSheet(b));
            if (after > before) { b = a + by * (1 - 0.9 * Adrift(a)); after = Beyond(Chart.ToSheet(b)); }
            if (after > LostAt) { V2 s = Chart.ToSheet(b), on = new V2(Math.Max(0, Math.Min(Chart.W, s.X)), Math.Max(0, Math.Min(Chart.H, s.Y))); b = Chart.ToPlan(on + (s - on) * (LostAt / after)); }
            return b - rest;
        }
        /// Look over home: the whole way back as a plain function of t, 0 to 1, from wherever the view was. First home is drawn
        /// in under the eye, then the view sinks out of the drawing and stops above the player's own house and village.
        public (double z, V2 pan) Homeward(double z, V2 pan, double t)
        {
            double S(double a, double b) { double u = Math.Max(0, Math.Min(1, (t - a) / (b - a))); return u * u * u * (u * (u * 6 - 15) + 10); }
            return (z + (ZFor(OverHome) - z) * S(0.2, 1), pan * (1 - S(0, 0.55)));
        }

        /// Where a point of the ground stands while the island is drawn: on the ground itself at first, then sunk along the
        /// drawing's own line of sight until it lies on the sheet. Ink and ground both go through here, so ink never slips off
        /// what it draws. At the shore height is nothing, and the point does not move at all.
        public V3 Place(ZoomView v, V2 p, double height) => new V3(p.X, height * (1 - v.Flat), p.Y + Chart.Shear * v.Lift * height * v.Flat);
    }
}
