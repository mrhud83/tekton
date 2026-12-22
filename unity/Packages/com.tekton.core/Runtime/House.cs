// One building from its real footprint. The footprint and the map's height decide the type: a small
// hut, a one- or two-storey house, a long building in several bays, or a big footprint as a run of
// low wings. Larger footprints are split into volumes along their long axis, each with its own eave;
// some drop to one storey and carry a roof terrace with a pole pergola.
//
// Walls are thick lime render over rubble masonry, and the form is in the mesh, not only the shader:
//   - each exposed facade is one lattice, cut along the line where the render has fallen; the render
//     stands proud of the masonry with a broken edge, and the masonry is laid as real stones in wavy
//     courses on a mortar bed (weights: R 0 lime, 0.5 mortar, 1 stone; G dirt; B tone);
//   - exposed corners are rounded, the base bulges, the wall leans in, and one displacement field
//     gives lumps and a sagging top line to the whole building so nothing opens up;
//   - openings are few, small and deep, with rough timber frames under heavy lintels (end grain is
//     weight B 1), and thresholds are big worn blocks.
// Street fronts get either a projecting eave of overlapping slabs on heavy rafters or an irregular
// stone coping. One heavy timber gallery with its own lean-to roof where asked. Every choice comes
// from the building's stable id and the world seed, so the same map and seed give the same house.
using System;
using System.Collections.Generic;

namespace Tekton
{
    public static class Mat
    {
        public const string Wall = "wall", Roof = "roof", Thatch = "thatch", Ember = "ember", Timber = "timber", Door = "door", Stone = "stone", Dark = "interior", Ground = "ground",
            Pottery = "pottery", Basket = "basket", Linen = "linen", Bark = "bark", Leaf = "leaf", Grass = "grass", Reed = "reed";
    }

    public sealed class HouseParams
    {
        public double FloorMin = 2.8, FloorMax = 3.2, ParapetMin = 0.22, ParapetMax = 0.75, ParapetThick = 0.42;
        public double DoorWMin = 1.0, DoorWMax = 1.1, DoorHMin = 1.9, DoorHMax = 2.0, DoorDepth = 0.45, WinDepth = 0.4;
        public double FootMin = 0.45, FootMax = 0.95, Batter = 0.025, Lumps = 0.035, Sag = 0.2, Bulge = 0.06;
        /// Stones = false and a larger Cell give a lighter mesh for houses beyond the hero distance.
        public bool Stones = true;
        /// How large the wall's stones are: 1 small rubble, 1.6 boulders.
        public double StoneScale = 1;
        public HouseParams With(double stoneScale) { var c = (HouseParams)MemberwiseClone(); c.StoneScale = stoneScale; return c; }
        /// 2: each stone a 16-point pillow (18 triangles); 1: an 8-point one (10 triangles).
        public int StoneDetail = 2;
        public double RenderProud = 0.045, Cell = 0.32, CornerMin = 0.09, CornerMax = 0.16;
        public double SplitArea = 45, EaveChance = 0.6, PergolaChance = 0.5, OpenDoorChance = 0.35, OpenShutterChance = 0.3, GroundWindowChance = 0.5;
    }

    public sealed class Opening { public double U0, U1, V0, V1; public bool Door, Open, Gallery, Ember, Room; }

    public sealed class HouseResult
    {
        public List<(V3 at, V3 outward, double width)> Doors = new List<(V3, V3, double)>();
        public double Eave, Floor; public int Floors;
        /// The middle of the wall that carries the gallery, if the house has one.
        public V2? Gallery; public V2 GalleryOut;
        /// What sets this house apart from its neighbours (Looks.cs), and where its smoke leaves the roof.
        public HouseLook Look; public V3? Smoke;
        /// The middle of the hearth in the home's room, on the floor behind its open door (null for other houses).
        public V3? Hearth;
    }

    sealed class Volume { public double Floor0, BaseY; public List<V2> Ring; public List<Edge> Edges = new List<Edge>(); public int Floors; public double Eave, Parapet; public bool Front, Pergola, Open, Cottage; }

    /// A rounded exposed corner at one end of a facade: radius, tangent length and half the turn.
    sealed class Corner { public double R, T, Phi; }

    /// One facade's own coordinates: u along the wall, y up, off outward. Rounded ends bend the mapping.
    sealed class Face
    {
        public Edge E; public Corner CA, CB; public double L, UvU;
        public V3 Pt(double u, double y, double off)
        {
            double uu = u, oo = off;
            if (CA != null && u < CA.T)
            {
                double k = Math.Max(0, CA.R + off), phi = CA.Phi * (1 - Math.Max(0, u) / CA.T);
                uu = CA.T - k * Math.Sin(phi); oo = -CA.R + k * Math.Cos(phi) + Math.Min(0, off + CA.R);
            }
            else if (CB != null && u > L - CB.T)
            {
                double k = Math.Max(0, CB.R + off), phi = CB.Phi * (1 - Math.Max(0, L - u) / CB.T);
                uu = L - CB.T + k * Math.Sin(phi); oo = -CB.R + k * Math.Cos(phi) + Math.Min(0, off + CB.R);
            }
            return V3.Plan(E.A + E.Dir * uu + E.Out * oo, y);
        }
    }

    public static class House
    {
        /// Every material a roof surface is made of: the one list for anything that measures or finds roofs.
        public static readonly string[] RoofMats = { Mat.Roof, Mat.Thatch, Thatching.Shingle, Thatching.Slab };
        /// The hearth of the home built last (the same as HouseResult.Hearth), for callers that hold no result.
        public static V3? HomeHearth;

        public static HouseResult Build(MeshBuilder mb, Plan plan, Site site, ulong seed, HouseParams hp = null, bool gallery = false, bool home = false)
        {
            hp ??= new HouseParams();
            var b = site.B; var res = new HouseResult(); var hf = plan.World.Height;
            var rw = Rng.For(b.Id, seed, Purpose.Wear);
            var look = Looks.Of(plan, b, seed, home); res.Look = look;
            if (look.Wall == WallStuff.Boulder) hp = hp.With(1.6);
            var vols = Massing(site, hf, seed, hp, out int floors, out double floorH, look, home, gallery);
            bool cottage = vols[0].Cottage; if (cottage) gallery = false;
            var rs = Rng.For(b.Id, seed, Purpose.Structure, 1);
            double footH = rw.Range(hp.FootMin, hp.FootMax);
            res.Floor = vols[0].Floor0; res.Floors = floors;
            foreach (var v in vols) if (!v.Open && !v.Cottage && v.Floors == 1 && Math.Abs(Geo.Area(v.Ring)) > 16) v.Pergola = rs.Chance(floors == 2 && vols.Count > 1 ? hp.PergolaChance : 0.25);
            res.Eave = vols[0].Eave;

            var noise = new ValueNoise(Rng.Hash(b.Id + seed));
            // weathering: 0 keeps its lime, 1 has lost it over large areas (lowest first, then in patches)
            double wear = Math.Pow(rw.Next(), 0.7) * (gallery || home ? 0.45 : 1), tone = rw.Next() * 0.8, cornerR = rw.Range(hp.CornerMin, hp.CornerMax);
            double Above(V3 p) => p.Y - hf.At(new V2(p.X, p.Z));
            // the fallen-render field: above 0.5 the masonry shows
            Func<V3, double> rubble = p =>
            {
                double above = Above(p);
                double n = noise.At3(p.X * 0.9, p.Y * 1.3, p.Z * 0.9) - 0.5, n2 = noise.At3(p.X * 3.7 + 11, p.Y * 4.3, p.Z * 3.7) - 0.5;
                double n3 = noise.At3(p.X * 9.1 + 3, p.Y * 9.7, p.Z * 9.1) - 0.5;
                double g1 = (footH + wear * 0.5 + n * 0.9 + n2 * 0.3 + n3 * 0.16 - above) / 0.35;
                double patch = noise.At3(p.X * 0.33 + 17, p.Y * 0.45, p.Z * 0.33 - 9) * 0.8 + noise.At3(p.X * 1.1, p.Y * 1.4 + 5, p.Z * 1.1) * 0.42 + n2 * 0.1;
                double th = 0.95 - 0.2 * wear + 0.06 * Clamp01(above / 4);
                return 0.5 + 0.5 * Math.Max(g1, (patch + n3 * 0.05 - th) * 14);
            };
            Func<V3, double> bare = p => 1.0;   // fieldstone, never rendered
            // lime that has all but gone: remnants cling in patches high on the wall
            Func<V3, double> remnant = p => 0.5 + (0.8 - noise.At3(p.X * 0.6 + 17, p.Y * 0.8, p.Z * 0.6 - 9) - 0.25 * noise.At3(p.X * 2.9, p.Y * 3.1 + 5, p.Z * 2.9) + 0.2 * Clamp01(1.2 - Above(p))) * 6;
            // daub holds over the whole wall above a stone foot, and has dropped off in a few places
            Func<V3, double> daub = p => 0.5 + Math.Max((footH * 0.7 + (noise.At3(p.X * 1.3, 2, p.Z * 1.3) - 0.5) * 0.3 - Above(p)) / 0.2, (noise.At3(p.X * 0.8 + 17, p.Y * 1.0, p.Z * 0.8 - 9) - 0.8) * 12);
            var field = look.Wall == WallStuff.Boulder ? bare : look.Wall == WallStuff.Rubble ? remnant : look.Wall == WallStuff.Lime ? rubble : daub;
            if (look.Wall == WallStuff.Daub) tone = 1.0;
            // a wide soft zone round every loss, where the render is thin, flaking and discoloured (0..1)
            Func<V3, double> halo = p =>
            {
                double above = Above(p);
                double n = noise.At3(p.X * 0.9, p.Y * 1.3, p.Z * 0.9) - 0.5, n2 = noise.At3(p.X * 3.7 + 11, p.Y * 4.3, p.Z * 3.7) - 0.5;
                double g1 = (footH + wear * 0.5 + n * 0.9 + n2 * 0.3 - above) / 0.9;
                double patch = noise.At3(p.X * 0.33 + 17, p.Y * 0.45, p.Z * 0.33 - 9) * 0.8 + noise.At3(p.X * 1.1, p.Y * 1.4 + 5, p.Z * 1.1) * 0.42 + n2 * 0.1;
                double th = 0.95 - 0.2 * wear + 0.06 * Clamp01(above / 4);
                return Clamp01(1 + Math.Max(g1, (patch - th) * 3.2));
            };
            // dirt and ochre wash rising from the ground, with a wandering top
            Func<V3, double> dirt = p => Clamp01((1.9 + (noise.At3(p.X * 0.55 + 40, 3, p.Z * 0.55) - 0.5) * 2.2 - Above(p)) / 1.9);
            mb.Weights = p => new V3(0, dirt(p), tone);
            var start = Mark(mb); int wallTri0 = mb.Of(Mat.Wall).Tri.Count;

            bool homeDone = false;
            Edge galleryEdge = null;
            if (gallery) foreach (var v in vols) foreach (var e in v.Edges) if (e.Kind == EdgeKind.Front && e.Length >= 4.2 && (galleryEdge == null || Wide(e) > Wide(galleryEdge) + 0.01 || (Math.Abs(Wide(e) - Wide(galleryEdge)) <= 0.01 && e.Length > galleryEdge.Length))) galleryEdge = e;

            foreach (var v in vols)
            {
                int ne = v.Edges.Count;
                for (int ei = 0; ei < ne; ei++)
                {
                    var e = v.Edges[ei];
                    if (e.Length < 0.05) continue;
                    var r = Rng.For(b.Id, seed, Purpose.Structure, 10 + e.Index * 7 + vols.IndexOf(v) * 101);
                    var ops = new List<Opening>();
                    bool eave = e.Kind == EdgeKind.Front && r.Chance(hp.EaveChance) && !v.Open && !cottage;
                    if (e.Kind == EdgeKind.Front) ops = FrontOpenings(e, v.Floors, floorH, hp, r, e == galleryEdge, hf.At(e.B) - hf.At(e.A));
                    else if (e.Kind == EdgeKind.Side && e.Length > 3.6 && !v.Open)
                    {
                        // a long blank side is broken by a few small, unevenly set openings
                        int nw = e.Length > 7 ? 1 + (int)(e.Length / 5.5) : 1; double bay = (e.Length - 2.0) / nw;
                        for (int k = 0; k < nw; k++)
                        {
                            if (!r.Chance(nw > 1 ? 0.65 : 0.4)) continue;
                            double w = r.Range(0.4, 0.55), u = 1.0 + bay * k + r.Range(0.1, 0.9) * Math.Max(0.1, bay - w - 0.3), vv = v.Floors == 2 && r.Chance(0.6) ? floorH + r.Range(0.9, 1.3) : r.Range(1.2, 1.5);
                            if (u + w > e.Length - 0.8) continue;
                            ops.Add(new Opening { U0 = u, U1 = u + w, V0 = vv, V1 = vv + r.Range(0.45, 0.6), Open = r.Chance(0.5) });
                        }
                    }
                    if (home && !homeDone) foreach (var op in ops) if (op.Door && !op.Gallery)
                            {
                                // the player's home: lived in. The door stands open, and a bench waits beside it
                                op.Open = true; homeDone = true; var rh = Rng.For(b.Id, seed, Purpose.Props, 90);
                                Room(mb, e, v, op, ops, hp, site, Rng.For(b.Id, seed, Purpose.Props, 93), res); HomeHearth = res.Hearth;
                                double left = op.U0, right = e.Length - op.U1, bl = rh.Range(1.1, 1.5);
                                double bu = right > left ? op.U1 + 0.45 : op.U0 - 0.45 - bl; if (bu < 0.3 || bu + bl > e.Length - 0.3) break;
                                var o3 = V3.Plan(e.Out, 0); var d3 = V3.Plan(e.Dir, 0); var upv = new V3(0, 1, 0);
                                V3 Bp(double u, double y, double off) => V3.Plan(e.A + e.Dir * u + e.Out * off, v.Floor0 - 0.1 + y);
                                foreach (var t in new[] { 0.14, 0.86 }) Block(mb, Mat.Stone, Bp(bu + bl * t, 0.05, 0.3), d3, upv, o3, 0.13, 0.26, 0.17, rh, 0.02, 0.015);
                                Beam(mb, Mat.Timber, Bp(bu - 0.08, 0.35, 0.3), Bp(bu + bl + 0.08, 0.35, 0.3), o3, 0.17, 0.035, rh, 0.008);
                                Props.Jar(mb, Bp(right > left ? bu + bl + 0.45 : bu - 0.45, -0.05, 0.4), rh.Range(0.8, 1.0), rh);
                                // firewood stacked against the wall on the door's other side
                                double fu = right > left ? op.U0 - 0.5 : op.U1 + 0.5, fs = right > left ? -1 : 1;
                                for (int row = 0; row < 4; row++) for (int k = 0; k < 6 - row; k++)
                                    {
                                        double lu = fu + fs * (0.09 + k * 0.17 + row * 0.085 + rh.Range(-0.02, 0.02)); if (lu < 0.3 || lu > e.Length - 0.3) continue;
                                        Beam(mb, Mat.Timber, Bp(lu, 0.16 + row * 0.15, 0.1 + rh.Range(0, 0.06)), Bp(lu + rh.Range(-0.02, 0.02), 0.16 + row * 0.15, 0.1 + rh.Range(0.4, 0.55)), d3, rh.Range(0.06, 0.085), rh.Range(0.06, 0.08), rh, 0.006);
                                    }
                                break;
                            }
                    double top = v.Eave + (eave ? 0.12 : e.Kind == EdgeKind.Party ? 0.1 : v.Parapet);
                    var face = new Face { E = e, L = e.Length, UvU = e.A.X * 0.37 + e.A.Y * 0.61 };
                    if (e.Kind != EdgeKind.Party)
                    {
                        face.CA = CornerOf(v.Edges[(ei + ne - 1) % ne], e, cornerR);
                        face.CB = CornerOf(e, v.Edges[(ei + 1) % ne], cornerR);
                    }
                    Facade(mb, face, v.BaseY, v.Floor0, top, v.Open ? v.BaseY : v.Eave, ops, hp, r, res, hf, e.Kind == EdgeKind.Party ? null : field, dirt, tone, halo);
                    if (e.Kind != EdgeKind.Party && !v.Open && (look.Wall == WallStuff.Boards || look.Wall == WallStuff.Daub)) Cladding(mb, e, v, ops, look.Wall == WallStuff.Boards, hp.Stones, Rng.For(b.Id, seed, Purpose.Structure, 300 + e.Index * 7 + vols.IndexOf(v) * 101));
                    if (e.Kind != EdgeKind.Party && e.Length > 2.5)
                    {
                        // the house grows out of the ground: living rock and boulders built into the wall's foot
                        var rk = Rng.For(b.Id, seed, Purpose.Props, 40 + e.Index * 7 + vols.IndexOf(v) * 101);
                        int nb = rk.Chance(0.6) ? 1 + rk.Int(3) : 0; double ub = rk.Range(0.3, e.Length - 0.3);
                        for (int k = 0; k < nb; k++)
                        {
                            double size = rk.Range(0.28, 0.7) * (k == 0 ? 1 : 0.7); bool clash = false;
                            foreach (var op in ops) if (op.Door && ub > op.U0 - 1.4 - size && ub < op.U1 + 1.4 + size) clash = true;
                            var at2 = e.A + e.Dir * ub + e.Out * rk.Range(-0.12, 0.05);
                            if (!clash && ub > 0.3 && ub < e.Length - 0.3) Props.Rock(mb, V3.Plan(at2, hf.At(at2)), size, rk, 14, 8, 0.3, rk.Range(0.7, 1.1));
                            ub += rk.Range(0.5, 1.1) * (rk.Chance(0.5) ? 1 : -1);
                        }
                    }
                    if (!home && e.Kind != EdgeKind.Party && !v.Open && e.Length > 3)
                    {
                        // signs of the household's work, fixed to the wall: a shutter folded down as a trading counter, or a row of net pegs
                        var rt = Rng.For(b.Id, seed, Purpose.Props, 70 + e.Index + vols.IndexOf(v) * 101); int trade = rt.Int(e.Kind == EdgeKind.Front ? 4 : 7);
                        var o3 = V3.Plan(e.Out, 0); var d3 = V3.Plan(e.Dir, 0);
                        V3 Wp(double u, double y, double off) => V3.Plan(e.A + e.Dir * u + e.Out * off, y);
                        if (trade == 0) foreach (var op in ops) if (!op.Door && op.V0 > 0.7 && op.V0 < 1.5)
                                {
                                    double y = v.Floor0 + op.V0 - 0.05;
                                    Beam(mb, Mat.Timber, Wp(op.U0 - 0.18, y, 0.27), Wp(op.U1 + 0.18, y + rt.Range(-0.02, 0.02), 0.27), o3, 0.25, 0.022, rt, 0.008);
                                    foreach (var u in new[] { op.U0 - 0.08, op.U1 + 0.08 }) Props.Bar(mb, Mat.Timber, Wp(u, y - 0.03, 0.46), Wp(u, y - 0.6, 0.04), 0.022);
                                    break;
                                }
                        if (trade == 1)
                        {
                            double u0 = rt.Range(0.6, Math.Max(0.7, e.Length - 2.6)), y = v.Floor0 + rt.Range(1.55, 1.8); int np = 4 + rt.Int(4);
                            for (int k = 0; k < np; k++)
                            {
                                double u = u0 + k * 0.3 + rt.Range(-0.04, 0.04); bool clash = u > e.Length - 0.5; foreach (var op in ops) if (u > op.U0 - 0.5 && u < op.U1 + 0.5) clash = true;
                                if (!clash) Props.Bar(mb, Mat.Timber, Wp(u, y + rt.Range(-0.03, 0.03), -0.03), Wp(u, y + 0.05, 0.14), 0.016);
                            }
                        }
                    }
                    if (e.Kind == EdgeKind.Front && e != galleryEdge && e.Length > 4.5 && Rng.For(b.Id, seed, Purpose.Props, 60 + e.Index).Chance(0.22))
                        DryingLine(mb, e, v.Floor0, ops, Rng.For(b.Id, seed, Purpose.Props, 61 + e.Index));
                    if (eave) Eave(mb, e, v.Eave, r);
                    else if (e.Kind != EdgeKind.Party && !(cottage && !v.Open)) Coping(mb, e, top, hp.ParapetThick, r);
                    if (e == galleryEdge) { Gallery(mb, e, v.Floor0 + floorH, v.Eave, ops, r); res.Gallery = V2.Lerp(e.A, e.B, 0.5); res.GalleryOut = e.Out; }
                }
                if (!v.Open && !cottage) RoofDeck(mb, v, noise, Rng.For(b.Id, seed, Purpose.Wear, 700 + vols.IndexOf(v)).Chance(v.Floors == 1 ? 0.3 : 0.1) ? 1 : tone * 0.8, Rng.For(b.Id, seed, Purpose.Props, 500 + vols.IndexOf(v)));
                if (v.Pergola) Pergola(mb, v, Rng.For(b.Id, seed, Purpose.Structure, 900 + vols.IndexOf(v)));
                if (cottage && !v.Open)
                {
                    int vi = vols.IndexOf(v); var saved = mb.Weights;
                    var ro = Thatching.Build(mb, v.Ring, RoofFor(look, v, vi, home, hp.Stones ? (home ? 2 : 1) : 1, look.Wall == WallStuff.Boulder || look.Wall == WallStuff.Rubble, b.Ring), Rng.For(b.Id, seed, Purpose.Structure, 950 + vi));
                    mb.Weights = saved; if (ro.Smoke != null) res.Smoke = ro.Smoke;
                }
                if (home && !cottage && v == vols[0] && !v.Open)
                {
                    // the hearth's smoke hole: a ring of stones round a sooted opening
                    var rh = Rng.For(b.Id, seed, Purpose.Props, 91); var hc = Geo.Centroid(v.Ring); var upv = new V3(0, 1, 0);
                    for (int k = 0; k < 7; k++)
                    {
                        double a = k * 2 * Math.PI / 7 + rh.Range(-0.15, 0.15); var dirk = new V3(Math.Cos(a), 0, Math.Sin(a)); var tk = new V3(-Math.Sin(a), 0, Math.Cos(a));
                        Block(mb, Mat.Stone, V3.Plan(hc, v.Eave + 0.02) + dirk * 0.32, tk, upv, dirk, rh.Range(0.1, 0.15), rh.Range(0.07, 0.11), rh.Range(0.07, 0.1), rh, 0.015, 0.01);
                    }
                    for (int k = 0; k < 7; k++)
                    {
                        double a0 = k * 2 * Math.PI / 7, a1 = (k + 1) * 2 * Math.PI / 7; var c3 = V3.Plan(hc, v.Eave + 0.03);
                        mb.Tri(Mat.Dark, c3, c3 + new V3(Math.Cos(a1), 0, Math.Sin(a1)) * 0.27, c3 + new V3(Math.Cos(a0), 0, Math.Sin(a0)) * 0.27);
                    }
                }
            }

            // one displacement field for the whole building: a lean towards the centre, a bulge at the foot,
            // soft lumps at two sizes, and a top line that sags and rises along the wall
            var c = Geo.Centroid(b.Ring); double leanK = rw.Range(0.7, 1.8), swellK = rw.Range(0.9, 1.7);
            double la = rw.Range(0, 2 * Math.PI), lk = rw.Range(0.004, 0.014); var leanDir = new V2(Math.Cos(la) * lk, Math.Sin(la) * lk);   // the whole house settles one way
            var party = new List<Edge>(); foreach (var e in site.Edges) if (e.Kind == EdgeKind.Party && e.Length > 0.05) party.Add(e);
            var shared = new ValueNoise(seed ^ 0x9A77UL);   // the same for every house, so neighbours move together at their joint
            Displace(mb, start, p =>
            {
                double pd = 1e9; var p2 = new V2(p.X, p.Z); foreach (var e in party) pd = Math.Min(pd, Geo.SegDist(p2, e.A, e.B, out _));
                double free = Clamp01(pd / 0.8); free = free * free * (3 - 2 * free);
                double above = p.Y - hf.At(new V2(p.X, p.Z));
                var h = new V2(c.X - p.X, c.Y - p.Z); var inward = h.Len > 0.5 ? h.Norm : new V2(0, 0);
                double bat = hp.Batter * leanK * Math.Max(-0.4, above) - hp.Bulge * swellK * Math.Pow(Clamp01(1 - above / (footH + 0.5)), 1.5);
                double lx = (noise.At3(p.X * 0.5, p.Y * 0.5, p.Z * 0.5) - 0.5) * 2, ly = (noise.At3(p.X * 0.5 + 31, p.Y * 0.5, p.Z * 0.5) - 0.5) * 2, lz = (noise.At3(p.X * 0.5, p.Y * 0.5 + 57, p.Z * 0.5) - 0.5) * 2;
                double mx = (noise.At3(p.X * 1.3 + 7, p.Y * 1.3, p.Z * 1.3) - 0.5) * 2, mz = (noise.At3(p.X * 1.3, p.Y * 1.3 + 23, p.Z * 1.3) - 0.5) * 2;
                double sag = ((noise.At(p.X * 0.45 + 5, p.Z * 0.45) - 0.5) * 2 * hp.Sag + (noise.At(p.X * 1.6 + 9, p.Z * 1.6) - 0.5) * 0.08) * Clamp01((above - 1.0) / 1.6);
                double m = hp.Lumps * 0.8 * swellK;
                // at a joint both houses follow one shared wander, so the line between them is closed and never straight
                double jx = (shared.At3(p.X * 0.7, p.Y * 0.9, p.Z * 0.7) - 0.5) * 0.09 * (1 - free), jz = (shared.At3(p.X * 0.7 + 40, p.Y * 0.9, p.Z * 0.7) - 0.5) * 0.09 * (1 - free);
                double hl = Math.Max(0, above);
                return new V3((inward.X * bat + lx * hp.Lumps + mx * m + leanDir.X * hl) * free + jx, ly * hp.Lumps * 0.6 + sag, (inward.Y * bat + lz * hp.Lumps + mz * m + leanDir.Y * hl) * free + jz);
            });
            // where the displacement has turned a thin wall triangle over (cap strips folding at a rounded
            // corner, or beside a party joint), wind it again to agree with its normals
            var wp = mb.Of(Mat.Wall);
            for (int t = wallTri0; t + 2 < wp.Tri.Count; t += 3)
            {
                int ia = wp.Tri[t], ib = wp.Tri[t + 1], ic = wp.Tri[t + 2];
                var fn = V3.Cross(wp.P[ib] - wp.P[ia], wp.P[ic] - wp.P[ia]); var want = wp.N[ia] + wp.N[ib] + wp.N[ic];
                if (V3.Dot(fn, want) < 0) { wp.Tri[t + 1] = ic; wp.Tri[t + 2] = ib; }
            }
            mb.Weights = p => new V3(0, 0, 0);
            return res;
        }

        /// The roof: packed earth that dips towards its middle and lies in soft hollows, with weights for the
        /// look (R mud patch, G closeness to the parapet, B tone), and a few household things left on it.
        static void RoofDeck(MeshBuilder mb, Volume v, ValueNoise nz, double tone, Rng r)
        {
            var ring = Geo.Ccw(Inset(v.Ring, 0.1)); var part = mb.Of(Mat.Roof); var up = new V3(0, 1, 0);
            double Edge(V2 p) { double d = 1e9; for (int i = 0; i < ring.Count; i++) d = Math.Min(d, Geo.SegDist(p, ring[i], ring[(i + 1) % ring.Count], out _)); return d; }
            V3 At(V2 p) { double d = Edge(p); return V3.Plan(p, v.Eave - 0.07 * Clamp01(d / 1.6) + (nz.At(p.X * 0.8 + 3, p.Y * 0.8) - 0.5) * 0.07 * Clamp01(d / 0.5)); }
            void Add(V2 a, V2 b, V2 c, int depth)
            {
                double m = Math.Max((b - a).Len, Math.Max((c - b).Len, (a - c).Len));
                if (m > 1.1 && depth < 6)
                {
                    var ab = V2.Lerp(a, b, 0.5); var bc = V2.Lerp(b, c, 0.5); var ca = V2.Lerp(c, a, 0.5);
                    Add(a, ab, ca, depth + 1); Add(ab, b, bc, depth + 1); Add(ca, bc, c, depth + 1); Add(ab, bc, ca, depth + 1); return;
                }
                int i0 = part.P.Count;
                foreach (var q in new[] { a, c, b })
                {
                    var p3 = At(q);
                    part.P.Add(p3); part.N.Add(up); part.UV.Add(new V2(q.X, q.Y));
                    part.W.Add(new V3(nz.At(q.X * 0.45 + 70, q.Y * 0.45), Clamp01(1 - Edge(q) / 0.9), tone));
                }
                part.Tri.Add(i0); part.Tri.Add(i0 + 1); part.Tri.Add(i0 + 2);
            }
            foreach (var t in MeshBuilder.Earcut(ring)) Add(ring[t.Item1], ring[t.Item2], ring[t.Item3], 0);

            // things left on the roof: a jar or two by the parapet, rolled mats, a cloth with produce drying
            if (Math.Abs(Geo.Area(ring)) < 14 || v.Cottage) return;   // nothing is kept under a thatch
            var c0 = Geo.Centroid(ring);
            V2 Spot(double minEdge, double maxEdge)
            {
                for (int k = 0; k < 30; k++)
                {
                    var e = v.Edges[r.Int(v.Edges.Count)]; var q = V2.Lerp(e.A, e.B, r.Range(0.15, 0.85)) - e.Out * r.Range(minEdge + 0.4, maxEdge + 0.4);
                    if (Geo.Inside(ring, q) && Edge(q) >= minEdge) return q;
                }
                return c0;
            }
            var saved = mb.Weights; mb.Weights = p => new V3(0, 0.3, 0);
            if (r.Chance(0.55)) { int n = 1 + r.Int(2); var q = Spot(0.35, 0.6); for (int k = 0; k < n; k++) Props.Jar(mb, At(q + new V2(k * 0.55, r.Range(-0.2, 0.2))) - up * 0.02, r.Range(0.75, 1.05), r); }
            if (r.Chance(0.4)) { var q = Spot(0.35, 0.7); Props.Basket(mb, At(q) - up * 0.01, r.Range(0.85, 1.1), r, r.Chance(0.5)); }
            if (r.Chance(0.5))
            {
                // rolled reed mats lying against the parapet
                int n = 1 + r.Int(3); var q = Spot(0.3, 0.45); var dir = new V2(r.Range(-1, 1), r.Range(-1, 1)).Norm; double len = r.Range(1.3, 1.9);
                for (int k = 0; k < n; k++)
                {
                    var m = q + dir.Perp * (k * 0.2); if (!Geo.Inside(ring, m + dir * (len / 2)) || !Geo.Inside(ring, m - dir * (len / 2))) continue;
                    double rad = r.Range(0.075, 0.1);
                    Beam(mb, Mat.Reed, At(m - dir * (len / 2 + r.Range(-0.1, 0.1))) + up * rad, At(m + dir * (len / 2)) + up * rad, up, rad, rad, r, 0.006);
                }
            }
            if (r.Chance(0.45))
            {
                // a cloth spread in the sun, with low heaps of produce on it
                var q = Spot(0.9, 1.8); var dir = new V2(r.Range(-1, 1), r.Range(-1, 1)).Norm; var side = dir.Perp; double a = r.Range(0.7, 1.0), b2 = r.Range(0.5, 0.75);
                var k0 = At(q); var u3 = V3.Plan(dir, 0); var s3 = V3.Plan(side, 0); int ng = 4; var grid = new V3[ng + 1, ng + 1];
                for (int i = 0; i <= ng; i++) for (int j = 0; j <= ng; j++)
                    {
                        double fu = (double)i / ng * 2 - 1, fv = (double)j / ng * 2 - 1; var q2 = q + dir * (fu * a + r.Range(-0.03, 0.03)) + side * (fv * b2 + r.Range(-0.03, 0.03));
                        grid[i, j] = At(q2) + up * (0.012 + r.Range(0, 0.012));
                    }
                bool okc = Geo.Inside(ring, q + dir * a + side * b2) && Geo.Inside(ring, q - dir * a - side * b2) && Geo.Inside(ring, q + dir * a - side * b2) && Geo.Inside(ring, q - dir * a + side * b2);
                if (okc)
                {
                    for (int i = 0; i < ng; i++) for (int j = 0; j < ng; j++) QuadT(mb, Mat.Linen, grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1], up);
                    int heaps = 2 + r.Int(3);
                    for (int k = 0; k < heaps; k++)
                    {
                        var hq = q + dir * (r.Range(-0.6, 0.6) * a) + side * (r.Range(-0.5, 0.5) * b2); double hr = r.Range(0.12, 0.2);
                        var prof = new List<V2> { new V2(hr, 0), new V2(hr * 0.8, hr * 0.22), new V2(hr * 0.45, hr * 0.4), new V2(0.005, hr * 0.48) };
                        mb.Lathe(k % 2 == 0 ? Mat.Basket : Mat.Pottery, At(hq) + up * 0.02, prof, 9, r.Range(0, 3));
                    }
                }
            }
            mb.Weights = saved;
        }

        /// A cord between two pegs in the wall with a few cloths left to dry, clear of the door.
        static void DryingLine(MeshBuilder mb, Edge e, double floor0, List<Opening> ops, Rng r)
        {
            var up = new V3(0, 1, 0); var outward = V3.Plan(e.Out, 0); var along = V3.Plan(e.Dir, 0);
            double a = 0.5, b = e.Length - 0.5;
            foreach (var op in ops) if (op.Door) { if (op.U0 - a > b - op.U1) b = op.U0 - 0.5; else a = op.U1 + 0.5; }
            if (b - a < 2.2) return; if (b - a > 4.2) { double mid = (a + b) / 2, half = r.Range(1.5, 2.1); a = mid - half; b = mid + half; }
            double h0 = floor0 + r.Range(2.0, 2.3), h1 = floor0 + r.Range(2.0, 2.3), sag = r.Range(0.1, 0.2), off = 0.16;
            V3 On(double t) => V3.Plan(e.A + e.Dir * (a + (b - a) * t) + e.Out * (off + 0.12 * Math.Sin(Math.PI * t)), h0 + (h1 - h0) * t - sag * 4 * t * (1 - t));
            var saved = mb.Weights; mb.Weights = p => new V3(0, 0, 0);
            foreach (var t in new[] { 0.0, 1.0 }) Beam(mb, Mat.Timber, On(t) - outward * 0.3, On(t) + outward * 0.05 + up * 0.03, up, 0.02, 0.02, r, 0.003);
            int n = 10; for (int k = 0; k < n; k++) Props.Bar(mb, Mat.Reed, On((double)k / n), On((double)(k + 1) / n), 0.006);
            int cloths = 2 + r.Int(3); double t0 = r.Range(0.08, 0.2);
            for (int c = 0; c < cloths && t0 < 0.85; c++)
            {
                double wt = r.Range(0.1, 0.2), drop = r.Range(0.45, 0.9), sway = r.Range(-0.05, 0.05); int nu = 3, nv = 4; var g = new V3[nu + 1, nv + 1];
                for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++)
                    {
                        double fv = (double)j / nv; var top = On(t0 + wt * i / nu);
                        g[i, j] = top - up * (drop * fv * (1 + 0.06 * Math.Sin(i * 2.1 + c))) + outward * (sway * fv * fv + 0.015 * Math.Sin(i * 1.9 + j * 1.3 + c) * fv) + along * (0.02 * (i - nu / 2.0) * -fv);
                    }
                for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++)
                    {
                        QuadT(mb, Mat.Linen, g[i, j], g[i + 1, j], g[i + 1, j + 1], g[i, j + 1], outward);
                        QuadT(mb, Mat.Linen, g[i, j] - outward * 0.004, g[i + 1, j] - outward * 0.004, g[i + 1, j + 1] - outward * 0.004, g[i, j + 1] - outward * 0.004, outward * -1);
                    }
                t0 += wt + r.Range(0.03, 0.15);
            }
            mb.Weights = saved;
        }

        /// A cottage roof: steep and thick, rising from eaves that hang low outside the wall to a soft ridge,
        /// sagging between; a ragged edge, and ropes over the ridge held down by hanging stones.
        /// Weights: R height towards the ridge, G closeness to the eave, B 1 for turf.
        static void Thatch(MeshBuilder mb, Volume v, ValueNoise nz, double tone, Rng r)
        {
            var ring = Geo.Ccw(v.Ring); double over = r.Range(0.3, 0.42); var outer = Inset(ring, -over); var up = new V3(0, 1, 0);
            bool turf = r.Chance(0.3); double low = v.Eave + v.Parapet - r.Range(0.3, 0.42), cap = r.Range(2.1, 3.0), steep = r.Range(1.45, 1.9);
            double Edge(V2 p) { double d = 1e9; for (int i = 0; i < outer.Count; i++) d = Math.Min(d, Geo.SegDist(p, outer[i], outer[(i + 1) % outer.Count], out _)); return d; }
            double Rise(double d) => cap * Math.Tanh(d * steep / cap);
            V3 At(V2 p)
            {
                double d = Edge(p);
                return V3.Plan(p, low + Rise(d) + (nz.At(p.X * 2.3, p.Y * 2.3) - 0.5) * 0.1 + (nz.At(p.X * 0.35 + 8, p.Y * 0.35) - 0.5) * 0.3 * Clamp01(d / 1.2));
            }
            var part = mb.Of(Mat.Thatch);
            V3 Wt(V2 q) { double d = Edge(q); return new V3(Clamp01(Rise(d) / cap), Clamp01(1 - d / 0.8), turf ? 1 : tone * 0.8); }
            void Add(V2 a, V2 b, V2 c, int depth)
            {
                double m = Math.Max((b - a).Len, Math.Max((c - b).Len, (a - c).Len));
                if (m > 0.6 && depth < 7)
                {
                    var ab = V2.Lerp(a, b, 0.5); var bc = V2.Lerp(b, c, 0.5); var ca = V2.Lerp(c, a, 0.5);
                    Add(a, ab, ca, depth + 1); Add(ab, b, bc, depth + 1); Add(ca, bc, c, depth + 1); Add(ab, bc, ca, depth + 1); return;
                }
                int i0 = part.P.Count; var pa = At(a); var pc = At(c); var pb = At(b); var n = V3.Cross(pc - pa, pb - pa); if (n.Y < 0) n = n * -1;
                foreach (var (q, p3) in new[] { (a, pa), (c, pc), (b, pb) }) { part.P.Add(p3); part.N.Add(n.Norm); part.UV.Add(new V2(q.X, q.Y)); part.W.Add(Wt(q)); }
                part.Tri.Add(i0); part.Tri.Add(i0 + 1); part.Tri.Add(i0 + 2);
            }
            foreach (var t in MeshBuilder.Earcut(outer)) Add(outer[t.Item1], outer[t.Item2], outer[t.Item3], 0);
            // the thick ragged edge and its underside
            var saved = mb.Weights;
            for (int i = 0; i < outer.Count; i++)
            {
                var a = outer[i]; var b = outer[(i + 1) % outer.Count]; double len = (b - a).Len; if (len < 0.05) continue;
                var dir = (b - a).Norm; var o = new V2(dir.Y, -dir.X); var o3 = V3.Plan(o, 0); int n = Math.Max(1, (int)Math.Ceiling(len / 0.3));
                V3 Low(V2 q) => At(q) - up * (0.2 + nz.At(q.X * 3.1 + 5, q.Y * 3.1) * 0.16) - o3 * 0.06;
                for (int k = 0; k < n; k++)
                {
                    var q0 = V2.Lerp(a, b, (double)k / n); var q1 = V2.Lerp(a, b, (double)(k + 1) / n);
                    mb.Weights = p => new V3(0, 1, turf ? 1 : tone * 0.8);
                    QuadT(mb, Mat.Thatch, Low(q0), Low(q1), At(q1), At(q0), o3);
                    var i0 = Low(q0) - o3 * (over + 0.05); var i1 = Low(q1) - o3 * (over + 0.05);
                    QuadT(mb, Mat.Thatch, Low(q0), Low(q1), i1, i0, up * -1);
                }
            }
            mb.Weights = p => new V3(0, 0, 0);
            // ropes over the ridge, each weighted by a stone hanging at either eave
            V2 ax = new V2(1, 0); double best = 0; foreach (var e in v.Edges) if (e.Length > best) { best = e.Length; ax = e.Dir; }
            var cr = ax.Perp; var c0 = Geo.Centroid(ring); int ropes = Math.Max(1, (int)(best / 1.6));
            for (int k = 0; k < ropes; k++)
            {
                double s = (k + 0.5 + r.Range(-0.25, 0.25)) / ropes * best - best / 2; var pts = new List<V3>();
                for (double t = -12; t <= 12; t += 0.25) { var q = c0 + ax * s + cr * (t + s * r.Range(-0.02, 0.02)); if (Geo.Inside(outer, q)) pts.Add(At(q) + up * 0.025); }
                if (pts.Count < 4) continue;
                for (int i = 0; i + 1 < pts.Count; i++) Props.Bar(mb, Mat.Reed, pts[i], pts[i + 1], 0.011);
                foreach (var end in new[] { pts[0], pts[pts.Count - 1] })
                {
                    double drop = r.Range(0.3, 0.55); var hang = end - up * drop + (end - V3.Plan(c0, end.Y)).Norm * 0.08;
                    Props.Bar(mb, Mat.Reed, end, hang, 0.011);
                    Block(mb, Mat.Stone, hang - up * 0.07, V3.Plan(ax, 0), up, V3.Plan(cr, 0), r.Range(0.06, 0.09), r.Range(0.07, 0.1), r.Range(0.05, 0.08), r, 0.018, 0.01);
                }
            }
            mb.Weights = saved;
        }

        static double Wide(Edge e) => e.Street != null ? e.Street.Width : 0;

        /// The rounding at the corner where edge `a` ends and edge `b` begins, or null where the corner is
        /// hidden, concave or too tight.
        static Corner CornerOf(Edge a, Edge b, double radius)
        {
            if (a.Kind == EdgeKind.Party || b.Kind == EdgeKind.Party || a.Length < 0.8 || b.Length < 0.8) return null;
            double turn = Math.Atan2(V2.Cross(a.Dir, b.Dir), V2.Dot(a.Dir, b.Dir));
            if (turn < 0.35 || turn > 2.1) return null;
            return new Corner { R = radius, Phi = turn / 2, T = radius * Math.Tan(turn / 2) };
        }

        /// The ring moved inward by d (mitred), for roof decks that must stay inside rounded walls.
        internal static List<V2> Inset(List<V2> ring, double d)
        {
            var o = new List<V2>(); int n = ring.Count;
            for (int i = 0; i < n; i++)
            {
                var p = ring[i]; var e0 = (p - ring[(i + n - 1) % n]); var e1 = (ring[(i + 1) % n] - p);
                if (e0.Len < 1e-6 || e1.Len < 1e-6) { o.Add(p); continue; }
                var n0 = new V2(e0.Norm.Y, -e0.Norm.X); var n1 = new V2(e1.Norm.Y, -e1.Norm.X);
                double k = 1 + V2.Dot(n0, n1);
                o.Add(k < 0.3 ? p - (n0 + n1).Norm * d : p - (n0 + n1) * (d / k));
            }
            return Math.Abs(Geo.Area(o)) > 1 && Geo.Area(o) * Geo.Area(ring) > 0 ? o : ring;
        }

        // ---- massing ----
        /// Type, storeys and volumes from the footprint and the seed; shared by the near and far builds.
        static List<Volume> Massing(Site site, HeightField hf, ulong seed, HouseParams hp, out int floors, out double floorH, HouseLook look, bool home = false, bool gallery = false)
        {
            var b = site.B; var rs = Rng.For(b.Id, seed, Purpose.Structure);
            double area = Math.Abs(Geo.Area(b.Ring));
            V2 ax = new V2(1, 0); double best = 0;
            foreach (var e in site.Edges) if (e.Length > best) { best = e.Length; ax = e.Dir; }
            double s0 = 1e9, s1 = -1e9; foreach (var p in b.Ring) { var s = V2.Dot(p, ax); s0 = Math.Min(s0, s); s1 = Math.Max(s1, s); }
            double len = s1 - s0, width = area / Math.Max(1, len);
            bool hut = b.Small || area < 30, big = area >= 400, longB = !big && !hut && len > 15 && len / width > 2.4;
            floors = hut || big ? 1 : b.Height >= 5.0 ? 2 : 1;
            floorH = hut ? rs.Range(2.25, 2.6) : rs.Range(hp.FloorMin, hp.FloorMax);
            // the cottage: the home, most detached and end buildings, and two in three of a row. Low fieldstone
            // walls under a steep, thick roof of thatch or turf
            int parties = 0; foreach (var e in site.Edges) if (e.Kind == EdgeKind.Party && e.Length > 0.05) parties++;
            bool cottage = true;   // every house of the island is low, under a pitched roof of its own kind
            if (cottage) floors = 1;
            int n = hut ? 1 : big ? Math.Max(3, Math.Min(6, (int)Math.Round(len / 9))) : longB ? Math.Max(2, Math.Min(5, (int)Math.Round(len / 7)))
                : area > hp.SplitArea && len > 7 ? (area > 140 && len > 14 ? 3 : 2) : 1;
            // on a slope, more volumes, so each floor can step down with the ground
            if (!hut && site.GroundHigh - site.Ground > 1.2) n = Math.Max(n, Math.Min(4, Math.Min((int)(len / 4.5), (int)Math.Ceiling((site.GroundHigh - site.Ground) / 1.0))));
            n = Math.Max(1, n);
            // a big footprint is a compound: wings of rooms round an open court, where the outline allows
            var vols = big ? Court(site, Math.Max(4, Math.Min(6.5, width * 0.28))) : null;
            bool court = vols != null;
            vols ??= Split(site, ax, s0, s1, n, rs, big && width > 11);
            foreach (var v in vols)
            {
                // the floor sits just above the highest ground along the volume's street front, so the door
                // is never buried; behind, the house may be cut up to 0.9 m into the slope
                double lo = 1e9, hi = -1e9, front = -1e9;
                foreach (var e in v.Edges)
                {
                    int m = Math.Max(1, (int)Math.Ceiling(e.Length / 2));
                    for (int q = 0; q <= m; q++)
                    {
                        double g = hf.At(V2.Lerp(e.A, e.B, (double)q / m)); lo = Math.Min(lo, g); hi = Math.Max(hi, g);
                        if (e.Kind == EdgeKind.Front) front = Math.Max(front, g);
                    }
                }
                v.Floor0 = (front > -1e8 ? Math.Max(front, hi - 0.9) : hi) + 0.15; v.BaseY = lo - 0.35;
            }
            for (int k = 0; k < vols.Count; k++)
            {
                var v = vols[k];
                v.Floors = v.Front || vols.Count == 1 ? floors : (floors == 2 && rs.Chance(0.5) ? 1 : floors);
                // long rows and big footprints vary bay by bay, even along the street
                if (vols.Count >= 3 && k > 0)
                {
                    if (floors == 2 && rs.Chance(0.35)) v.Floors = 1;
                    if (big && b.Height >= 5.0 && rs.Chance(0.3)) v.Floors = 2;
                    // a big footprint that is not a court still keeps some of its cells as walled yards
                    if (big && !court && !v.Front && rs.Chance(0.3)) v.Open = true;
                }
                v.Parapet = rs.Range(hp.ParapetMin, hp.ParapetMax);
                v.Eave = v.Floor0 + v.Floors * floorH + 0.25 + (v.Front ? rs.Range(-0.3, 0.7) : rs.Range(-0.5, 0.9)) - (hut ? 0.2 : 0);
                if (v.Open) { v.Floors = 1; v.Eave = v.Floor0 + rs.Range(1.7, 2.2); v.Parapet = 0.1; }
                if (cottage) { v.Cottage = true; v.Floors = 1; v.Pergola = false; if (!v.Open) { v.Eave = Math.Max(v.Floor0 + 2.1, look.Eave - (k == 0 ? 0 : Looks.EaveStep * (1 + (k % 2)) * (rs.Chance(0.75) ? 1 : -1))); v.Parapet = 0.08; } }
            }
            return vols;
        }

        /// Wings round a court: one volume per outline edge, between the outline and the same outline moved
        /// inward by `depth`. Null where that inner outline does not come out clean.
        static List<Volume> Court(Site site, double depth)
        {
            var ring = site.B.Ring; int n = ring.Count; if (n < 4 || n > 24) return null;
            var inner = Inset(ring, depth);
            if (ReferenceEquals(inner, ring) || Math.Abs(Geo.Area(inner)) < 50) return null;
            for (int i = 0; i < n; i++)
            {
                var a = ring[i]; var b = ring[(i + 1) % n]; var ia = inner[i]; var ib = inner[(i + 1) % n];
                if (!Geo.Inside(ring, ia)) return null;
                if ((b - a).Len > 0.05 && V2.Dot(ib - ia, b - a) <= 0) return null;
                // the wing must really be `depth` deep, or the outline was too thin here
                if ((b - a).Len > 0.05 && Geo.SegDist(V2.Lerp(ia, ib, 0.5), a, b, out _) < depth * 0.9) return null;
            }
            var vols = new List<Volume>();
            for (int i = 0; i < n; i++)
            {
                var o = site.Edges[i]; if (o.Length < 0.05) continue;
                var v = new Volume { Ring = new List<V2> { ring[i], ring[(i + 1) % n], inner[(i + 1) % n], inner[i] } };
                for (int k = 0; k < 4; k++)
                {
                    var e = new Edge { Index = i * 4 + k, A = v.Ring[k], B = v.Ring[(k + 1) % 4], Kind = k == 0 ? o.Kind : k == 2 ? EdgeKind.Side : EdgeKind.Party };
                    if (k == 0) { e.Street = o.Street; e.StreetGap = o.StreetGap; e.Index = o.Index; if (o.Kind == EdgeKind.Front) v.Front = true; }
                    v.Edges.Add(e);
                }
                vols.Add(v);
            }
            if (vols.Count < 3) return null;
            vols.Sort((a, b2) => (b2.Front ? 1 : 0) - (a.Front ? 1 : 0));
            return vols;
        }

        static List<Volume> Split(Site site, V2 ax, double s0, double s1, int n, Rng r, bool cross = false)
        {
            var ring = site.B.Ring; double whole = Math.Abs(Geo.Area(ring));
            var parts = new List<List<V2>> { new List<V2>(ring) };
            // fewer cuts until every piece stays inside the footprint: a band cut through a concave
            // outline can otherwise bridge its notches with walls the map does not have
            for (int m = n; m > 1; m--)
            {
                var tryParts = new List<List<V2>>(); double prev = s0 - 1, sum = 0; bool ok = true;
                for (int k = 1; k <= m; k++)
                {
                    double cut = k == m ? s1 + 1 : s0 + (s1 - s0) * (k + r.Range(-0.15, 0.15)) / m;
                    var band = Tidy(ClipBand(ring, ax, prev, cut));
                    var pieces = new List<List<V2>> { band };
                    if (cross && band.Count >= 3)
                    {
                        // cut the band across as well, so a wide block becomes cells, not stripes
                        var ay = ax.Perp; double t0 = 1e9, t1 = -1e9; foreach (var q in band) { var t = V2.Dot(q, ay); t0 = Math.Min(t0, t); t1 = Math.Max(t1, t); }
                        double mid = t0 + (t1 - t0) * r.Range(0.35, 0.65);
                        pieces = new List<List<V2>> { Tidy(ClipBand(band, ay, t0 - 1, mid)), Tidy(ClipBand(band, ay, mid, t1 + 1)) };
                    }
                    foreach (var pc in pieces)
                    {
                        var part = pc;
                        if (part.Count >= 3 && Math.Abs(Geo.Area(part)) > 4) { part = Geo.Ccw(part); tryParts.Add(part); sum += Math.Abs(Geo.Area(part)); if (!InsideFootprint(part, site)) ok = false; }
                    }
                    prev = cut;
                }
                if (ok && tryParts.Count > 1 && Math.Abs(sum - whole) < whole * 0.03) { parts = tryParts; break; }
            }
            var vols = new List<Volume>();
            foreach (var part in parts)
            {
                var v = new Volume { Ring = part };
                for (int i = 0; i < part.Count; i++)
                {
                    var e = new Edge { Index = i, A = part[i], B = part[(i + 1) % part.Count], Kind = EdgeKind.Party };
                    var m = V2.Lerp(e.A, e.B, 0.5);
                    foreach (var o in site.Edges)
                        if (o.Length > 0.05 && Geo.SegDist(m, o.A, o.B, out _) < 0.03 && Math.Abs(V2.Dot(e.Dir, o.Dir)) > 0.99) { e.Kind = o.Kind; e.Street = o.Street; e.StreetGap = o.StreetGap; e.Index = o.Index; break; }
                    if (e.Kind == EdgeKind.Front) v.Front = true;
                    v.Edges.Add(e);
                }
                vols.Add(v);
            }
            // the front volume first
            vols.Sort((a, b2) => (b2.Front ? 1 : 0) - (a.Front ? 1 : 0));
            return vols;
        }

        static List<V2> Tidy(List<V2> pts)
        {
            var o = new List<V2>();
            foreach (var p in pts) if (o.Count == 0 || (o[o.Count - 1] - p).Len > 1e-6) o.Add(p);
            if (o.Count > 1 && (o[0] - o[o.Count - 1]).Len < 1e-6) o.RemoveAt(o.Count - 1);
            return o;
        }

        /// True when every edge of the piece that is not on the footprint's own outline runs through its inside.
        static bool InsideFootprint(List<V2> part, Site site)
        {
            var ring = site.B.Ring;
            for (int i = 0; i < part.Count; i++)
            {
                var a = part[i]; var b = part[(i + 1) % part.Count]; double len = (b - a).Len; if (len < 1e-4) continue;
                var nrm = (b - a).Norm.Perp; int m = Math.Max(2, (int)Math.Ceiling(len / 0.4));
                for (int q = 0; q < m; q++)
                {
                    var p = V2.Lerp(a, b, (q + 0.5) / m); bool onOutline = false;
                    foreach (var o in site.Edges) if (o.Length > 0.05 && Geo.SegDist(p, o.A, o.B, out _) < 0.03) { onOutline = true; break; }
                    if (onOutline) continue;
                    if (!Geo.Inside(ring, p + nrm * 0.06) || !Geo.Inside(ring, p - nrm * 0.06)) return false;
                }
            }
            return true;
        }

        /// The part of a ring between two lines across `ax` (Sutherland-Hodgman on two half-planes).
        static List<V2> ClipBand(List<V2> ring, V2 ax, double lo, double hi)
        {
            List<V2> Clip(List<V2> pts, Func<V2, double> f)
            {
                var o = new List<V2>();
                for (int i = 0; i < pts.Count; i++)
                {
                    var a = pts[i]; var b = pts[(i + 1) % pts.Count]; double fa = f(a), fb = f(b);
                    if (fa >= 0) o.Add(a);
                    if ((fa >= 0) != (fb >= 0)) o.Add(V2.Lerp(a, b, fa / (fa - fb)));
                }
                return o;
            }
            var r1 = Clip(ring, p => V2.Dot(p, ax) - lo);
            return r1.Count < 3 ? r1 : Clip(r1, p => hi - V2.Dot(p, ax));
        }

        static List<Opening> FrontOpenings(Edge e, int floors, double floorH, HouseParams hp, Rng r, bool gallery, double rise = 0)
        {
            var ops = new List<Opening>(); double L = e.Length, m = 0.7;
            double dw = r.Range(hp.DoorWMin, hp.DoorWMax), dh = r.Range(hp.DoorHMin, hp.DoorHMax);
            if (L >= dw + 2 * m)
            {
                bool low = r.Chance(0.5); if (Math.Abs(rise) > 0.4) low = rise < 0;   // on a slope the door goes to the uphill end
                double free = L - dw - 2 * m, u = m + (low ? r.Range(0, 0.3) : r.Range(0.7, 1)) * free;
                ops.Add(new Opening { U0 = u, U1 = u + dw, V0 = 0, V1 = dh, Door = true, Open = r.Chance(hp.OpenDoorChance) });
                double left = u - m, right = L - (u + dw) - m, w = 0.5;
                if (Math.Max(left, right) >= w + 0.9 && r.Chance(hp.GroundWindowChance))
                {
                    double wu = left > right ? m + (left - w) * r.Range(0.3, 0.7) : u + dw + 0.9 + (right - w - 0.9) * r.Range(0.2, 0.7);
                    double sill = r.Range(1.1, 1.3);
                    ops.Add(new Opening { U0 = wu, U1 = wu + w, V0 = sill, V1 = sill + r.Range(0.6, 0.7), Open = r.Chance(hp.OpenShutterChance) });
                }
            }
            if (floors == 2)
            {
                int n = gallery ? 1 : L < 4 ? r.Int(2) : 1 + r.Int(2);
                var below = new List<Opening>(ops);
                for (int k = 0; k < n; k++)
                {
                    double w = gallery ? 0.95 : r.Range(0.45, 0.6), h = gallery ? 1.85 : r.Range(0.6, 0.8);
                    for (int tries = 0; tries < 8; tries++)
                    {
                        double u = r.Range(0.6, L - 0.6 - w); bool clash = false;
                        foreach (var o in below) if (u < o.U1 + 0.25 && u + w > o.U0 - 0.25) clash = true;
                        foreach (var o in ops) if (o.V0 >= floorH - 0.1 && u < o.U1 + 0.6 && u + w > o.U0 - 0.6) clash = true;
                        if (clash && tries < 7) continue;
                        double sill = gallery ? floorH : floorH + r.Range(0.9, 1.2);
                        ops.Add(new Opening { U0 = u, U1 = u + w, V0 = sill, V1 = sill + h, Door = gallery, Gallery = gallery, Open = r.Chance(gallery ? 0.6 : hp.OpenShutterChance) });
                        break;
                    }
                }
            }
            return ops;
        }

        // ---- walls ----
        static void Facade(MeshBuilder mb, Face f, double y0, double floor0, double y1, double deck, List<Opening> ops, HouseParams hp, Rng r, HouseResult res, HeightField hf,
            Func<V3, double> rubble, Func<V3, double> dirt, double tone, Func<V3, double> halo = null)
        {
            var e = f.E; var dir = e.Dir; var o = e.Out; double L = f.L, step = hp.RenderProud;
            V3 Pt(double u, double y, double off) => f.Pt(u, y, off);
            var outward = V3.Plan(o, 0); var along = V3.Plan(dir, 0); var up = new V3(0, 1, 0);

            // the lattice: regular lines shared by every facade of the house, plus the edges of openings
            var mu = new List<double> { 0, L }; var mv = new List<double> { y0, y1 };
            foreach (var op in ops) { mu.Add(op.U0); mu.Add(op.U1); mv.Add(floor0 + op.V0); mv.Add(floor0 + op.V1); }
            if (f.CA != null) { mu.Add(f.CA.T * 0.34); mu.Add(f.CA.T * 0.67); mu.Add(f.CA.T); }
            if (f.CB != null) { mu.Add(L - f.CB.T * 0.34); mu.Add(L - f.CB.T * 0.67); mu.Add(L - f.CB.T); }
            double cell = rubble == null ? 1.2 : hp.Cell;   // hidden party walls need no detail
            var U = Lines(mu, 0, L, cell, 0); var Vv = Lines(mv, y0, y1, cell, Math.Floor(y0 / cell) * cell);
            int nu = U.Count, nv = Vv.Count;

            // the fallen-render field on the lattice; openings keep a ragged collar of render
            var collar = new ValueNoise(r.NextU());
            double Field(double u, double v)
            {
                if (rubble == null) return 0;
                double fv = rubble(Pt(u, v, 0));
                if (fv >= 0.999) return fv;   // a wall of bare boulders was never rendered: no collar of lime round its openings, stones run to the jambs
                foreach (var op in ops)
                {
                    double du = Math.Max(0, Math.Max(op.U0 - u, u - op.U1)), dv = Math.Max(0, Math.Max(floor0 + op.V0 - v, v - (floor0 + op.V1)));
                    double d = Math.Sqrt(du * du + dv * dv);
                    if (d < 0.5) { double wdt = 0.05 + 0.3 * collar.At(u * 1.7 + op.U0, v * 1.7); fv -= 2 * (1 - Clamp01((d - wdt) / 0.12)); }
                }
                // the top of the wall keeps its render under the coping
                if (v > y1 - 0.18) fv -= 1;
                return fv;
            }
            var F = new double[nu, nv];
            for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++) F[i, j] = Field(U[i], Vv[j]);

            var part = mb.Of(Mat.Wall); int tri0 = part.Tri.Count, vert0 = part.P.Count;
            // the render thins towards its broken edge
            double LimeOff(double fv) { double t = Clamp01((fv - 0.05) / 0.45); return -step * 0.5 * t * t * (3 - 2 * t); }
            void Vert(double u, double v, double off, double wr)
            {
                var p = Pt(u, v, off);
                // the true outward direction here: it turns with the rounded corners
                var tu = Pt(Math.Min(L, u + 0.01), v, off) - Pt(Math.Max(0, u - 0.01), v, off); var nn = V3.Cross(tu, up); if (V3.Dot(nn, outward) < 0) nn = nn * -1;
                part.P.Add(p); part.N.Add(nn.Len > 1e-9 ? nn.Norm : outward); part.UV.Add(new V2(f.UvU + u, v)); part.W.Add(new V3(wr == 0 && halo != null && rubble != null ? 0.2 * halo(p) : wr, dirt(p), tone));
            }
            // a fan of facade points (u, v) at one depth, facing outward
            void Poly(bool bedSide, params (double u, double v, double f)[] q)
            {
                int i0 = part.P.Count;
                foreach (var t in q) Vert(t.u, t.v, bedSide ? -step : LimeOff(t.f), bedSide ? 0.5 : 0);
                // seen from outside, u runs to the left, so an outward face is clockwise in (u, v)
                double sa = 0; for (int k = 0; k < q.Length; k++) { var p0 = q[k]; var p1 = q[(k + 1) % q.Length]; sa += p0.u * p1.v - p1.u * p0.v; }
                if (Math.Abs(sa) < 1e-7) { part.P.RemoveRange(i0, q.Length); part.N.RemoveRange(i0, q.Length); part.UV.RemoveRange(i0, q.Length); part.W.RemoveRange(i0, q.Length); return; }
                bool ccw = sa < 0;
                for (int k = 1; k + 1 < q.Length; k++)
                {
                    // hair-thin slivers (under a square centimetre) are left out: they turn over when the wall is displaced
                    double ta = Math.Abs((q[k].u - q[0].u) * (q[k + 1].v - q[0].v) - (q[k].v - q[0].v) * (q[k + 1].u - q[0].u)) / 2;
                    double du1 = q[k].u - q[0].u, dv1 = q[k].v - q[0].v, du2 = q[k + 1].u - q[0].u, dv2 = q[k + 1].v - q[0].v, du3 = q[k + 1].u - q[k].u, dv3 = q[k + 1].v - q[k].v;
                    double longest = Math.Max(du1 * du1 + dv1 * dv1, Math.Max(du2 * du2 + dv2 * dv2, du3 * du3 + dv3 * dv3));
                    if (ta < 1e-4 || ta < 0.025 * longest) continue;
                    part.Tri.Add(i0); part.Tri.Add(i0 + (ccw ? k : k + 1)); part.Tri.Add(i0 + (ccw ? k + 1 : k));
                }
            }
            // the broken edge of the render between two crossing points; `ru, rv` is a point on the masonry side
            void Step((double u, double v) a, (double u, double v) b, double ru, double rv)
            {
                if (Math.Abs(a.u - b.u) + Math.Abs(a.v - b.v) < 1e-6) return;
                int i0 = part.P.Count;
                Vert(a.u, a.v, LimeOff(0.5), 0); Vert(b.u, b.v, LimeOff(0.5), 0); Vert(b.u, b.v, -step, 0.5); Vert(a.u, a.v, -step, 0.5);
                // seen from outside, the face must turn towards the masonry side
                bool flip = (b.u - a.u) * (rv - a.v) - (b.v - a.v) * (ru - a.u) < 0;
                if (flip) { part.Tri.Add(i0); part.Tri.Add(i0 + 1); part.Tri.Add(i0 + 2); part.Tri.Add(i0); part.Tri.Add(i0 + 2); part.Tri.Add(i0 + 3); }
                else { part.Tri.Add(i0); part.Tri.Add(i0 + 2); part.Tri.Add(i0 + 1); part.Tri.Add(i0); part.Tri.Add(i0 + 3); part.Tri.Add(i0 + 2); }
                var sn = V3.Cross(part.P[i0 + 1] - part.P[i0], part.P[i0 + 3] - part.P[i0]) * (flip ? 1 : -1);
                if (sn.Len > 1e-12) for (int k = 0; k < 4; k++) part.N[i0 + k] = sn.Norm;
            }
            void March((double u, double v, double f) a, (double u, double v, double f) b, (double u, double v, double f) c)
            {
                bool ia = a.f >= 0.5, ib = b.f >= 0.5, ic = c.f >= 0.5;
                if (ia == ib && ib == ic) { Poly(ia, a, b, c); return; }
                // turn the triangle so that `a` is the corner on its own
                if (ib != ia && ib != ic) { var t = a; a = b; b = c; c = t; }
                else if (ic != ia && ic != ib) { var t = a; a = c; c = b; b = t; }
                bool lone = a.f >= 0.5;
                // where the edge crosses each side, pushed about so the lip is ragged; the push depends only on
                // the side itself, so the two triangles that share it agree
                double Cross((double u, double v, double f) p, (double u, double v, double f) q)
                {
                    double t = (0.5 - p.f) / (q.f - p.f), jit = (collar.At((p.u + q.u) * 9.7 + 3, (p.v + q.v) * 9.7) - 0.5) * 0.7;
                    t += p.f < q.f ? jit : -jit;
                    return Math.Max(0.06, Math.Min(0.94, t));
                }
                double tb = Cross(a, b), tc = Cross(a, c);
                var pb = (u: a.u + (b.u - a.u) * tb, v: a.v + (b.v - a.v) * tb, f: 0.5); var pc = (u: a.u + (c.u - a.u) * tc, v: a.v + (c.v - a.v) * tc, f: 0.5);
                Poly(lone, a, pb, pc);
                Poly(!lone, pb, b, c, pc);
                if (lone) Step((pb.u, pb.v), (pc.u, pc.v), a.u, a.v); else Step((pb.u, pb.v), (pc.u, pc.v), (b.u + c.u) / 2, (b.v + c.v) / 2);
            }
            for (int i = 0; i + 1 < nu; i++) for (int j = 0; j + 1 < nv; j++)
                {
                    double uc = (U[i] + U[i + 1]) / 2, vc = (Vv[j] + Vv[j + 1]) / 2; bool hole = false;
                    foreach (var op in ops) if (uc > op.U0 && uc < op.U1 && vc > floor0 + op.V0 && vc < floor0 + op.V1) { hole = true; break; }
                    if (hole) continue;
                    var p00 = (U[i], Vv[j], F[i, j]); var p10 = (U[i + 1], Vv[j], F[i + 1, j]); var p11 = (U[i + 1], Vv[j + 1], F[i + 1, j + 1]); var p01 = (U[i], Vv[j + 1], F[i, j + 1]);
                    if (((i + j) & 1) == 0) { March(p00, p10, p11); March(p00, p11, p01); } else { March(p00, p10, p01); March(p10, p11, p01); }
                }
            tri0 = part.Tri.Count; vert0 = part.P.Count;
            if (rubble != null && hp.Stones) Stones(mb, f, y0 + 0.2, y1, floor0, ops, Field, dirt, hp, r);
            // the stones' normals from their faces as built
            for (int i = vert0; i < part.P.Count; i++) part.N[i] = new V3(0, 0, 0);
            for (int t = tri0; t < part.Tri.Count; t += 3)
            {
                int ia = part.Tri[t], ib = part.Tri[t + 1], ic = part.Tri[t + 2]; var fn = V3.Cross(part.P[ib] - part.P[ia], part.P[ic] - part.P[ia]);
                part.N[ia] = part.N[ia] + fn; part.N[ib] = part.N[ib] + fn; part.N[ic] = part.N[ic] + fn;
            }
            for (int i = vert0; i < part.P.Count; i++) part.N[i] = part.N[i].Len > 1e-12 ? part.N[i].Norm : outward;

            // the wall top: a rounded cap back to the roof deck, following the same lattice
            if (e.Kind != EdgeKind.Party)
            {
                double t = hp.ParapetThick;
                for (int i = 0; i + 1 < nu; i++)
                {
                    double ua = U[i], ub = U[i + 1];
                    QuadT(mb, Mat.Wall, Pt(ua, y1, 0), Pt(ub, y1, 0), Pt(ub, y1 + 0.05, -t * 0.45), Pt(ua, y1 + 0.05, -t * 0.45), up);
                    QuadT(mb, Mat.Wall, Pt(ua, y1 + 0.05, -t * 0.45), Pt(ub, y1 + 0.05, -t * 0.45), Pt(ub, y1 - 0.01, -t), Pt(ua, y1 - 0.01, -t), up);
                    if (y1 - 0.01 > deck) QuadT(mb, Mat.Wall, Pt(ua, deck, -t), Pt(ub, deck, -t), Pt(ub, y1 - 0.01, -t), Pt(ua, y1 - 0.01, -t), outward * -1);
                }
            }

            var rf = new Rng(r.NextU());
            foreach (var op in ops)
            {
                double d = op.Door ? hp.DoorDepth : hp.WinDepth, v0 = floor0 + op.V0, v1 = floor0 + op.V1, lw = op.U1 - op.U0;
                GridOut(mb, Mat.Wall, Pt(op.U0, v0, 0), Pt(op.U0, v0, -d), Pt(op.U0, v1, -d), Pt(op.U0, v1, 0), along, 0.25);
                GridOut(mb, Mat.Wall, Pt(op.U1, v0, 0), Pt(op.U1, v0, -d), Pt(op.U1, v1, -d), Pt(op.U1, v1, 0), along * -1, 0.25);
                QuadN(mb, Mat.Timber, Pt(op.U0, v1, 0), Pt(op.U1, v1, 0), Pt(op.U1, v1, -d), Pt(op.U0, v1, -d), up * -1);
                if (!op.Door) Block(mb, Mat.Stone, Pt((op.U0 + op.U1) / 2, v0 - 0.035, -d / 2 + 0.03), along, up, outward, lw / 2 + 0.02, 0.045, d / 2 + 0.03, rf, 0.008);
                // a heavy rough lintel, a little proud of the render and never quite level
                double ext = r.Range(0.3, 0.5), lh = r.Range(0.25, 0.33), um = (op.U0 + op.U1) / 2 + r.Range(-0.05, 0.05), tilt = rf.Range(-0.02, 0.02);
                Beam(mb, Mat.Timber, Pt(um - lw / 2 - ext, v1 + lh / 2 - tilt, -0.09), Pt(um + lw / 2 + ext, v1 + lh / 2 + tilt, -0.09), up, lh / 2, 0.165, rf, 0.014);
                // the frame: two posts in the reveal and a head under the lintel
                double fw = op.Door ? 0.065 : 0.045, fd = op.Door ? 0.075 : 0.05;
                Beam(mb, Mat.Timber, Pt(op.U0 + fw, v0 - 0.02, -0.03 - fd), Pt(op.U0 + fw + rf.Range(-0.01, 0.01), v1, -0.03 - fd), along, fd, fw, rf, 0.006);
                Beam(mb, Mat.Timber, Pt(op.U1 - fw, v0 - 0.02, -0.03 - fd), Pt(op.U1 - fw + rf.Range(-0.01, 0.01), v1, -0.03 - fd), along, fd, fw, rf, 0.006);
                Beam(mb, Mat.Timber, Pt(op.U0, v1 - fw * 0.8, -0.03 - fd), Pt(op.U1, v1 - fw * 0.8, -0.03 - fd), up, fw * 0.8, fd, rf, 0.005);
                if (op.Door && !op.Gallery)
                {
                    Block(mb, Mat.Stone, Pt((op.U0 + op.U1) / 2, v0 - 0.07, -d / 2 + 0.04), along, up, outward, lw / 2 + 0.06, 0.07, d / 2 + 0.07, rf, 0.012, 0.02);
                    Steps(mb, e, (op.U0 + op.U1) / 2, v0, hf, r);
                    res.Doors.Add((Pt((op.U0 + op.U1) / 2, v0, 0.0), outward, lw));
                }
                if (op.Open)
                {
                    double deep = 1.4;
                    if (!op.Room) {
                    QuadN(mb, Mat.Dark, Pt(op.U0, v0, -d), Pt(op.U0, v0, -d - deep), Pt(op.U0, v1, -d - deep), Pt(op.U0, v1, -d), along);
                    QuadN(mb, Mat.Dark, Pt(op.U1, v0, -d), Pt(op.U1, v0, -d - deep), Pt(op.U1, v1, -d - deep), Pt(op.U1, v1, -d), along * -1);
                    QuadN(mb, Mat.Dark, Pt(op.U0, v1, -d), Pt(op.U1, v1, -d), Pt(op.U1, v1, -d - deep), Pt(op.U0, v1, -d - deep), up * -1);
                    QuadN(mb, op.Door ? Mat.Stone : Mat.Dark, Pt(op.U0, v0, -d), Pt(op.U1, v0, -d), Pt(op.U1, v0, -d - deep), Pt(op.U0, v0, -d - deep), up);
                    QuadN(mb, Mat.Dark, Pt(op.U0 - 0.5, v0 - 0.01, -d - deep), Pt(op.U1 + 0.5, v0 - 0.01, -d - deep), Pt(op.U1 + 0.5, v1 + 0.5, -d - deep), Pt(op.U0 - 0.5, v1 + 0.5, -d - deep), outward);
                    }
                    if (op.Door) mb.Box(Mat.Door, Pt(op.U0 + 0.16, (v0 + v1) / 2, -d - 0.45), along, up, outward, 0.03, (v1 - v0) / 2 - 0.02, 0.45);
                    else
                    {
                        mb.Box(Mat.Door, Pt(op.U0 + 0.025, (v0 + v1) / 2, -0.06 - lw / 4), along, up, outward, 0.025, (v1 - v0) / 2 - 0.02, lw / 4);
                        mb.Box(Mat.Door, Pt(op.U1 - 0.025, (v0 + v1) / 2, -0.06 - lw / 4), along, up, outward, 0.025, (v1 - v0) / 2 - 0.02, lw / 4);
                    }
                }
                else Planks(mb, Pt(op.U0, v0, -d + 0.05), along, outward, lw, v1 - v0, r, op.Door);
            }
        }

        /// Lattice lines from a to b: the mandatory ones, and regular ones every `cell` from `origin` where
        /// they do not crowd a mandatory line.
        static List<double> Lines(List<double> must, double a, double b, double cell, double origin)
        {
            var set = new SortedSet<double>();
            foreach (var m in must) if (m >= a - 1e-9 && m <= b + 1e-9) { bool dup = false; foreach (var s in set) if (Math.Abs(s - m) < 1e-4) dup = true; if (!dup) set.Add(m); }
            var fixedLines = new List<double>(set);
            for (double x = origin; x < b; x += cell)
            {
                if (x <= a) continue; bool near = false;
                foreach (var m in fixedLines) if (Math.Abs(m - x) < cell * 0.3) { near = true; break; }
                if (!near) set.Add(x);
            }
            return new List<double>(set);
        }

        /// The masonry where the render has gone: real stones in wavy courses on the mortar bed, bigger in
        /// the footing. Each is a low pillow of 16 points whose rim sits in the mortar.
        static void Stones(MeshBuilder mb, Face f, double y0, double y1, double floor0, List<Opening> ops, Func<double, double, double> field, Func<V3, double> dirt, HouseParams hp, Rng r0)
        {
            var r = new Rng(r0.NextU() ^ 0x570E5UL); var part = mb.Of(Mat.Wall); double L = f.L, bed = -hp.RenderProud - 0.006;
            var nz = new ValueNoise(r.NextU()); int course = 0;
            double y = y0;
            while (y < y1 - 0.12)
            {
                bool foot = course < 2;
                double hc = (foot ? r.Range(0.26, 0.46) : r.Chance(0.3) ? r.Range(0.24, 0.4) : r.Range(0.11, 0.25)) * hp.StoneScale; if (y + hc > y1 - 0.05) hc = y1 - 0.05 - y; if (hc < 0.07) break;
                double u = 0; course++;
                while (u < L - 0.06)
                {
                    double w = Math.Min(L - u, hc * r.Range(0.7, foot ? 2.4 : 2.1)); bool pair = hc > 0.2 && r.Chance(0.38), tall = !pair && r.Chance(0.24);
                    double split = r.Range(0.4, 0.6); ulong js = r.NextU();
                    double u0 = u; u += w;
                    if (w < 0.09) continue;
                    var jr = new Rng(js);
                    if (pair) { One(u0, y, w, hc * split, jr); One(u0, y + hc * split, w, hc * (1 - split), jr); }
                    else if (tall) One(u0, y - hc * 0.1, w, hc * jr.Range(1.6, 2.0), jr, 0.012);
                    else One(u0, y, w, hc, jr);
                }
                y += hc;
            }

            void One(double u0, double y, double w, double hc, Rng jr, double proud = 0)
            {
                double gap = jr.Range(0.002, 0.012), hgt = jr.Range(0.035, 0.085) * (0.5 + 0.5 * hp.StoneScale) + proud, tint = jr.Next();
                double a1 = jr.Range(0.16, 0.32), a2 = jr.Range(0.16, 0.32), b1 = jr.Range(0.18, 0.34), b2 = jr.Range(0.18, 0.34);
                double tu = jr.Range(-0.018, 0.018), tv = jr.Range(-0.014, 0.014), rot = jr.Range(-0.32, 0.32), cr = Math.Cos(rot), sr = Math.Sin(rot);
                // each stone overruns its place a little and sits askew, so pillows meet along broken lines
                double gu = w * jr.Range(0.1, 0.38), gv = hc * jr.Range(0.1, 0.6); u0 -= gu * jr.Next(); w += gu; y -= gv * jr.Next(); hc += gv;
                // at the wall's ends a stone stays square and inside, so nothing folds over the corner
                if (u0 < 0) { w += u0; u0 = 0; } if (u0 + w > L) w = L - u0; if (u0 < 0.12 || u0 + w > L - 0.12) { rot = 0; cr = 1; sr = 0; }
                if (w < 0.06) return;
                double fc = field(u0 + w / 2, y + hc / 2); if (fc < 0.5) return;
                double washed = 1 - 0.14 * Clamp01((0.8 - fc) / 0.3);   // near the render's edge its remains still cling
                foreach (var op in ops) if (u0 < op.U1 + 0.03 && u0 + w > op.U0 - 0.03 && y < floor0 + op.V1 + 0.03 && y + hc > floor0 + op.V0 - 0.03) return;
                double[] su = { 0, a1, 1 - a2, 1 }, sv = { 0, b1, 1 - b2, 1 };
                int i0 = part.P.Count;
                if (hp.StoneDetail < 2)
                {
                    // the light version: four rim corners and four top corners
                    for (int k = 0; k < 8; k++)
                    {
                        bool rim = k < 4; int ci = (k & 3) == 0 || (k & 3) == 3 ? 0 : 1, cj = (k & 3) < 2 ? 0 : 1;
                        double s = rim ? ci : (ci == 0 ? a1 : 1 - a2) + jr.Range(-0.04, 0.04), t = rim ? cj : (cj == 0 ? b1 : 1 - b2) + jr.Range(-0.04, 0.04);
                        if (rim) { double pull = jr.Range(0.02, 0.16); s += (0.5 - s) * pull; t += (0.5 - t) * pull * 1.3; }
                        double du = (s - 0.5) * (w - gap), dv = (t - 0.5) * (hc - gap);
                        double pu = u0 + w / 2 + du * cr - dv * sr, pv = y + hc / 2 + du * sr + dv * cr;
                        pv += (nz.At(pu * 1.3, course * 7.31) - 0.5) * 0.08 + (nz.At(pu * 0.35 + 9, 0.5) - 0.5) * 0.16;
                        double off = rim ? bed : bed + hgt * jr.Range(0.7, 1.15) + tu * (s - 0.5) * 2 + tv * (t - 0.5) * 2;
                        var p = f.Pt(Math.Max(0, Math.Min(L, pu)), pv, off);
                        part.P.Add(p); part.N.Add(V3.Plan(f.E.Out, 0)); part.UV.Add(new V2(f.UvU + pu + tint * 3.1, pv + tint * 1.7)); part.W.Add(new V3(rim ? 0.8 : washed, dirt(p), tint));
                    }
                    void Q(int a, int b, int c, int d) { part.Tri.Add(i0 + a); part.Tri.Add(i0 + c); part.Tri.Add(i0 + b); part.Tri.Add(i0 + a); part.Tri.Add(i0 + d); part.Tri.Add(i0 + c); }
                    Q(4, 5, 6, 7); for (int k = 0; k < 4; k++) { int n2 = (k + 1) & 3; Q(k, n2, 4 + n2, 4 + k); }
                    return;
                }
                for (int j = 0; j < 4; j++) for (int i = 0; i < 4; i++)
                    {
                        bool rim = i == 0 || i == 3 || j == 0 || j == 3, cornerPt = (i == 0 || i == 3) && (j == 0 || j == 3);
                        double s = su[i], t = sv[j];
                        if (cornerPt) { double pull = jr.Range(0.04, 0.18); s += (0.5 - s) * pull; t += (0.5 - t) * pull * 1.3; }
                        else if (rim) { if (i == 0 || i == 3) s += (0.5 - s) * jr.Range(-0.04, 0.1); else t += (0.5 - t) * jr.Range(-0.04, 0.12); }
                        else { s += jr.Range(-0.04, 0.04); t += jr.Range(-0.04, 0.04); }
                        double du = (s - 0.5) * (w - gap), dv = (t - 0.5) * (hc - gap);
                        double pu = u0 + w / 2 + du * cr - dv * sr, pv = y + hc / 2 + du * sr + dv * cr;
                        pv += (nz.At(pu * 1.3, course * 7.31) - 0.5) * 0.08 + (nz.At(pu * 0.35 + 9, 0.5) - 0.5) * 0.16;
                        double off = rim ? bed : bed + hgt * jr.Range(0.7, 1.15) + tu * (s - 0.5) * 2 + tv * (t - 0.5) * 2;
                        var p = f.Pt(Math.Max(0, Math.Min(L, pu)), pv, off);
                        part.P.Add(p); part.N.Add(V3.Plan(f.E.Out, 0)); part.UV.Add(new V2(f.UvU + pu + tint * 3.1, pv + tint * 1.7)); part.W.Add(new V3(rim ? 0.8 : washed, dirt(p), tint));   // the rim is mortar, so every stone gets a dark joint
                    }
                for (int j = 0; j < 3; j++) for (int i = 0; i < 3; i++)
                    {
                        int q = i0 + j * 4 + i;
                        // every corner square is cut from its rim corner to the stone's top, so no triangle lies wholly in the rim
                        if ((i == 2 && j == 0) || (i == 0 && j == 2)) { part.Tri.Add(q); part.Tri.Add(q + 4); part.Tri.Add(q + 1); part.Tri.Add(q + 1); part.Tri.Add(q + 4); part.Tri.Add(q + 5); }
                        else { part.Tri.Add(q); part.Tri.Add(q + 5); part.Tri.Add(q + 1); part.Tri.Add(q); part.Tri.Add(q + 4); part.Tri.Add(q + 5); }
                    }
            }
        }

        /// A rough-hewn timber from a to b: an eight-sided section that wanders and swells along its length.
        /// `side` points roughly along the width; hw and hh are the half width and half height. The end
        /// grain carries weight B = 1.
        public static void Beam(MeshBuilder mb, string mat, V3 a, V3 b, V3 side, double hw, double hh, Rng r, double rough = 0.012)
        {
            var d = b - a; double L = d.Len; if (L < 1e-6) return; var ax = d * (1 / L);
            var v = V3.Cross(ax, side).Norm; var u = V3.Cross(v, ax).Norm;
            int n = Math.Max(2, (int)Math.Ceiling(L / 0.6)); double ch = Math.Min(hw, hh) * r.Range(0.06, 0.16);
            double bow = L * r.Range(-0.012, 0.012), bow2 = L * r.Range(-0.008, 0.008), taper = r.Range(-0.1, 0.1);
            var rings = new V3[n + 1][]; var mids = new V3[n + 1];
            for (int k = 0; k <= n; k++)
            {
                double tk = (double)k / n, arch = Math.Sin(Math.PI * tk), tp = 1 + taper * (tk - 0.5);
                var c = a + ax * (L * tk) + u * (r.Range(-rough, rough) + bow2 * arch) + v * (r.Range(-rough, rough) + bow * arch);
                double w = hw * tp * (1 + r.Range(-0.12, 0.12)), h = hh * tp * (1 + r.Range(-0.12, 0.12)), cc = ch * r.Range(0.6, 1.3);
                var pts = new (double x, double y)[] { (w - cc, -h), (w, -h + cc), (w, h - cc), (w - cc, h), (-w + cc, h), (-w, h - cc), (-w, -h + cc), (-w + cc, -h) };
                rings[k] = new V3[8]; mids[k] = c;
                double chip = k == 0 || k == n ? 1.4 : 0.4;   // the ends are chipped and never cut square
                for (int i = 0; i < 8; i++) rings[k][i] = c + u * (pts[i].x + r.Range(-rough, rough) * chip) + v * (pts[i].y + r.Range(-rough, rough) * chip) + ax * (chip > 1 ? r.Range(-rough, rough) * 1.5 : 0);
            }
            var saved = mb.Weights;
            // sides: u runs along the timber and v round it, so the grain follows the length whichever way it lies
            var part = mb.Of(mat); double uo = r.Range(0, 7), vo = r.Range(0, 7);
            var vp = new double[9]; for (int i = 0; i < 8; i++) vp[i + 1] = vp[i] + (rings[0][(i + 1) % 8] - rings[0][i]).Len;
            for (int k = 0; k < n; k++) for (int i = 0; i < 8; i++)
                {
                    int j = (i + 1) % 8; double ua = uo + L * k / n, ub = uo + L * (k + 1) / n;
                    var q = new[] { rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i] };
                    // the look's timber scan, as look.py turns it, has its grain along u
                    var uv = new[] { new V2(ua, vo + vp[i]), new V2(ua, vo + vp[i + 1]), new V2(ub, vo + vp[i + 1]), new V2(ub, vo + vp[i]) };
                    var nrm = V3.Cross(q[1] - q[0], q[3] - q[0]); bool flip = V3.Dot(nrm, (q[0] + q[1]) * 0.5 - mids[k]) < 0;
                    int i0 = part.P.Count;
                    for (int t = 0; t < 4; t++) { part.P.Add(q[t]); part.N.Add(flip ? nrm.Norm * -1 : nrm.Norm); part.UV.Add(uv[t]); var w = saved(q[t]); part.W.Add(new V3(0, w.Y, 0)); }
                    if (flip) { part.Tri.Add(i0); part.Tri.Add(i0 + 2); part.Tri.Add(i0 + 1); part.Tri.Add(i0); part.Tri.Add(i0 + 3); part.Tri.Add(i0 + 2); }
                    else { part.Tri.Add(i0); part.Tri.Add(i0 + 1); part.Tri.Add(i0 + 2); part.Tri.Add(i0); part.Tri.Add(i0 + 2); part.Tri.Add(i0 + 3); }
                }
            mb.Weights = p => new V3(0, 0, 1);
            foreach (var (ring, want) in new[] { (rings[0], ax * -1), (rings[n], ax) })
            {
                QuadN(mb, mat, ring[0], ring[1], ring[2], ring[3], want); QuadN(mb, mat, ring[0], ring[3], ring[4], ring[7], want); QuadN(mb, mat, ring[4], ring[5], ring[6], ring[7], want);
            }
            mb.Weights = saved;
        }

        /// A quarried or split block: a box whose corners are knocked about, with a worn top edge.
        public static void Block(MeshBuilder mb, string mat, V3 c, V3 ax, V3 ay, V3 az, double hx, double hy, double hz, Rng r, double j, double chamfer = 0)
        {
            int[] sx = { -1, 1, 1, -1 }, sz = { -1, -1, 1, 1 };
            var bot = new V3[4]; var mid = new V3[4]; var top = new V3[4];
            for (int i = 0; i < 4; i++)
            {
                double jx = r.Range(-j, j), jz = r.Range(-j, j), jy = r.Range(-j, j) * 0.6, kx = r.Range(-j, j), kz = r.Range(-j, j);
                bot[i] = c + ax * (sx[i] * hx + kx) + ay * -hy + az * (sz[i] * hz + kz);
                mid[i] = c + ax * (sx[i] * hx + jx) + ay * (hy - chamfer + jy) + az * (sz[i] * hz + jz);
                top[i] = c + ax * (sx[i] * (hx - chamfer * 1.3) + jx) + ay * (hy + jy) + az * (sz[i] * (hz - chamfer * 1.3) + jz);
            }
            for (int i = 0; i < 4; i++)
            {
                int k = (i + 1) % 4; var want = (bot[i] + bot[k] + mid[i] + mid[k]) * 0.25 - c;
                QuadN(mb, mat, bot[i], bot[k], mid[k], mid[i], want);
                if (chamfer > 0) QuadN(mb, mat, mid[i], mid[k], top[k], top[i], want + ay * want.Len);
            }
            QuadN(mb, mat, top[0], top[1], top[2], top[3], ay);
            QuadN(mb, mat, bot[0], bot[1], bot[2], bot[3], ay * -1);
        }

        /// Big worn blocks before a door, 1.6-2.3 m wide in all, stepping down to the lane.
        static void Steps(MeshBuilder mb, Edge e, double uc, double sill, HeightField hf, Rng r)
        {
            var dir = e.Dir; var o = e.Out; var along = V3.Plan(dir, 0); var outward = V3.Plan(o, 0); var up = new V3(0, 1, 0);
            var front = e.A + dir * uc + o * 0.9; double g = hf.At(front);
            double total = r.Range(1.6, 2.3); int n = r.Chance(0.5) ? 2 : 3; double u = uc - total / 2 + r.Range(-0.15, 0.15);
            double topY = sill - 0.13; double uEnd = u + total;
            for (int k = 0; k < n; k++)
            {
                double w = total / n * r.Range(0.75, 1.25); if (k == n - 1) w = uEnd - u;
                double depth = r.Range(0.55, 0.9), lift = r.Range(-0.04, 0.02);
                double bottom = Math.Min(g, topY - 0.12) - 0.2, top = Math.Max(g + 0.1, topY + lift);
                var c = V3.Plan(e.A + dir * (u + w / 2) + o * (depth / 2 + 0.04), (top + bottom) / 2);
                Block(mb, Mat.Stone, c, along, up, outward, w / 2 - 0.012, (top - bottom) / 2, depth / 2, r, 0.03, 0.035);
                u += w;
            }
            // where the sill stands above the lane: one lower step, or a flight along the wall down the slope
            double h = topY - g;
            if (h > 0.28 && h <= 0.5)
            {
                var c = V3.Plan(e.A + dir * (uc + r.Range(-0.15, 0.15)) + o * 1.15, (g + (topY + g) / 2) / 2 - 0.05);
                Block(mb, Mat.Stone, c, along, up, outward, total / 2 * 0.8, ((topY + g) / 2 - g) / 2 + 0.1, 0.3, r, 0.035, 0.03);
            }
            else if (h > 0.5)
            {
                // a landing before the door, then treads descending towards the lower end of the wall
                double sgn = hf.At(e.B) < hf.At(e.A) ? 1 : -1, wide = r.Range(0.85, 1.05), y = topY, uu = uc + sgn * (total / 2 + 0.02);
                for (int k = 0; k < 14; k++)
                {
                    double tread = r.Range(0.28, 0.36), rise = r.Range(0.16, 0.2); y -= rise;
                    double um = uu + sgn * tread / 2; if (um < 0.2 || um > e.Length - 0.2) break;
                    double gk = Math.Min(hf.At(e.A + dir * um + o * 0.1), hf.At(e.A + dir * um + o * wide));
                    if (y < gk + 0.06) break;
                    var c = V3.Plan(e.A + dir * um + o * (wide / 2 + 0.03), (y + gk - 0.2) / 2);
                    Block(mb, Mat.Stone, c, along, up, outward, tread / 2 + 0.01, (y - gk + 0.2) / 2, wide / 2, r, 0.018, 0.025);
                    uu += sgn * tread;
                }
            }
        }

        static void Planks(MeshBuilder mb, V3 at, V3 along, V3 outward, double w, double h, Rng r, bool door)
        {
            var up = new V3(0, 1, 0);
            int n = Math.Max(2, (int)Math.Round(w / (door ? 0.2 : 0.16))); double pw = w / n;
            for (int k = 0; k < n; k++)
                mb.Box(Mat.Door, at + along * (pw * (k + 0.5)) + up * (h / 2) + outward * (0.02 + r.Range(-0.008, 0.012)), along, up, outward, pw / 2 - 0.006, h / 2 - 0.01, 0.022);
            mb.Box(Mat.Dark, at + along * (w / 2) + up * (h / 2) + outward * -0.01, along, up, outward, w / 2, h / 2, 0.01);
            foreach (var t in new[] { 0.18, 0.82 }) mb.Box(Mat.Door, at + along * (w / 2) + up * (h * t + r.Range(-0.03, 0.03)), along, up, outward, w / 2 - 0.04, r.Range(0.04, 0.06), 0.014);
            if (door && r.Chance(0.45))
            {
                // an old repair: a short board nailed across, not quite level, or a patch low down where the rot was
                bool lowPatch = r.Chance(0.5); double py = lowPatch ? r.Range(0.12, 0.3) : r.Range(0.4, 0.65), patchW = lowPatch ? r.Range(0.25, 0.4) : w * r.Range(0.55, 0.8), tilt = r.Range(-0.12, 0.12);
                var al = (along * Math.Cos(tilt) + up * Math.Sin(tilt)).Norm; var u2 = (up * Math.Cos(tilt) - along * Math.Sin(tilt)).Norm;
                mb.Box(Mat.Door, at + along * (lowPatch ? r.Range(0.25, w - 0.25) : w / 2) + up * (h * py) + outward * 0.056, al, u2, outward, patchW / 2, lowPatch ? r.Range(0.1, 0.16) : r.Range(0.045, 0.07), 0.012);
            }
        }

        /// A projecting eave: heavy rafters with dark end grain, and two overlapping rows of thin slabs
        /// that tip towards the street, none of them quite in line.
        static void Eave(MeshBuilder mb, Edge e, double eave, Rng r)
        {
            var dir = e.Dir; var o = e.Out; var along = V3.Plan(dir, 0); var outward = V3.Plan(o, 0); var up = new V3(0, 1, 0);
            double ov = r.Range(0.38, 0.6), L = e.Length;
            int nr = Math.Max(2, (int)Math.Round(L / r.Range(0.6, 0.85)));
            for (int k = 0; k < nr; k++)
            {
                double u = 0.3 + (L - 0.6) * k / (nr - 1) + r.Range(-0.08, 0.08), hw = r.Range(0.07, 0.1), hh = r.Range(0.09, 0.125), drop = r.Range(0.01, 0.05);
                Beam(mb, Mat.Timber, V3.Plan(e.A + dir * u + o * -0.3, eave - 0.12), V3.Plan(e.A + dir * (u + r.Range(-0.03, 0.03)) + o * (ov - r.Range(0.0, 0.1)), eave - 0.14 - drop - ov * 0.12), up, hh, hw, r, 0.01);
            }
            double tilt = r.Range(0.2, 0.34);
            var outT = (outward * Math.Cos(tilt) - up * Math.Sin(tilt)).Norm; var upT = (up * Math.Cos(tilt) + outward * Math.Sin(tilt)).Norm;
            for (int row = 0; row < 4; row++)
            {
                double u0 = -0.12 - row * 0.17, back = row * 0.13, lift = row * 0.042;
                int k = 0;
                while (u0 < L + 0.1)
                {
                    // the front row is narrow pieces, every other one riding up over its neighbours
                    double len = Math.Min(L + 0.12 - u0, r.Range(0.28, 0.75)), th = r.Range(0.022, 0.042), reach = ov + 0.14 - back + r.Range(-0.12, 0.06);
                    double ride = (k++ & 1) == 1 ? r.Range(0.015, 0.03) : 0;
                    if (len > 0.05)
                        Block(mb, Mat.Stone, V3.Plan(e.A + dir * (u0 + len / 2) + o * (reach / 2 - 0.14), eave + 0.03 + lift + ride + r.Range(-0.008, 0.008)) - up * (Math.Sin(tilt) * (reach / 2 - 0.14)),
                            along, upT, outT, len / 2 + (ride > 0 ? r.Range(0.02, 0.07) : -0.004), th / 2, reach / 2 + 0.02 + ride * 0.5, r, 0.016);
                    u0 += len;
                }
            }
        }

        /// A coping of irregular stones along a parapet top.
        static void Coping(MeshBuilder mb, Edge e, double top, double t, Rng r)
        {
            var dir = e.Dir; var o = e.Out; var along = V3.Plan(dir, 0); var outward = V3.Plan(o, 0); var up = new V3(0, 1, 0);
            double u0 = 0.05;
            while (u0 < e.Length - 0.05)
            {
                double len = Math.Min(e.Length - 0.05 - u0, r.Range(0.3, 0.7)), h = r.Range(0.06, 0.12);
                if (len > 0.08) Block(mb, Mat.Stone, V3.Plan(e.A + dir * (u0 + len / 2) + o * (-t / 2 + r.Range(-0.01, 0.03)), top + h / 2 + 0.01), along, up, outward, len / 2 - 0.008, h / 2, t / 2 + 0.035, r, 0.015, 0.012);
                u0 += len;
            }
        }

        /// A heavy timber gallery: deep joists with braces, a plank deck and plank parapet, posts, and its
        /// own lean-to roof of planks on rafters.
        static void Gallery(MeshBuilder mb, Edge e, double deckY, double eave, List<Opening> ops, Rng r)
        {
            var dir = e.Dir; var o = e.Out; var along = V3.Plan(dir, 0); var outward = V3.Plan(o, 0); var up = new V3(0, 1, 0);
            double len = Math.Min(e.Length - 0.6, r.Range(4.0, 5.6)), proj = r.Range(1.3, 1.6);
            double u0 = (e.Length - len) / 2;
            foreach (var op in ops) if (op.Gallery) u0 = Math.Max(0.3, Math.Min(e.Length - 0.3 - len, (op.U0 + op.U1) / 2 - len / 2));
            V3 P(double u, double y, double out_) => V3.Plan(e.A + dir * u + o * out_, y);
            int nj = Math.Max(3, (int)Math.Round(len / 0.85)) + 1;
            for (int k = 0; k < nj; k++)
            {
                double u = u0 + len * k / (nj - 1) + r.Range(-0.04, 0.04), over = r.Range(0.1, 0.28);
                Beam(mb, Mat.Timber, P(u, deckY - 0.16, -0.35), P(u + r.Range(-0.03, 0.03), deckY - 0.17 - r.Range(0, 0.025), proj + over), up, 0.145, 0.125, r, 0.016);
                bool overDoor = false; foreach (var op in ops) if (!op.Gallery && u > op.U0 - 0.45 && u < op.U1 + 0.45 && op.V1 > 1.2) overDoor = true;   // no brace across an opening or its lintel
                if (k % 2 == 0 && !overDoor) Beam(mb, Mat.Timber, P(u, deckY - 1.2, 0.04), P(u, deckY - 0.3, proj * 0.72), along, 0.075, 0.075, r, 0.01);
            }
            // the bearer along the front, under the joist ends
            Beam(mb, Mat.Timber, P(u0 - 0.35, deckY - 0.44, proj - 0.05), P(u0 + len + 0.35, deckY - 0.44, proj - 0.05), outward, 0.125, 0.135, r, 0.016);
            for (double out_ = 0.08; out_ < proj; out_ += 0.2)
                mb.Box(Mat.Timber, P(u0 + len / 2, deckY + 0.02, out_), along, up, outward, len / 2 + 0.06, 0.028, 0.092);
            int nposts = Math.Max(2, (int)Math.Round(len / 1.6)) + 1; double postTop = eave - 0.1;
            for (int k = 0; k < nposts; k++)
            {
                double u = u0 + len * k / (nposts - 1);
                Beam(mb, Mat.Timber, P(u, deckY + 0.04, proj - 0.1), P(u + r.Range(-0.02, 0.02), postTop, proj - 0.1), along, 0.1, 0.1, r, 0.012);
            }
            // plank parapet with small gaps, a cap rail
            int np = (int)(len / 0.21);
            for (int k = 0; k < np; k++)
                if (!r.Chance(0.12))   // a few are missing
                { double us = u0 + len * (k + 0.5) / np, top = deckY + 0.92 + r.Range(-0.03, 0.03); Beam(mb, Mat.Timber, P(us, deckY + 0.03, proj - 0.12), P(us + r.Range(-0.012, 0.012), top, proj - 0.12), along, 0.02, len / np / 2 - r.Range(0.008, 0.02), r, 0.004); }
            Beam(mb, Mat.Timber, P(u0 - 0.08, deckY + 0.95, proj - 0.11), P(u0 + len + 0.08, deckY + 0.95, proj - 0.11), outward, 0.06, 0.045, r, 0.008);
            // lean-to roof: rafters from the wall down to a beam on the posts, planks across
            Beam(mb, Mat.Timber, P(u0 - 0.25, postTop + 0.08, proj - 0.1), P(u0 + len + 0.25, postTop + 0.08, proj - 0.1), outward, 0.085, 0.085, r, 0.012);
            double hiY = eave + 0.45, loY = postTop + 0.18;
            for (int k = 0; k < nposts; k++)
            {
                double u = u0 + len * k / (nposts - 1);
                Beam(mb, Mat.Timber, P(u, hiY, -0.05), P(u, loY - 0.05, proj + 0.3), along, 0.06, 0.06, r, 0.008);
            }
            // the shade roof: split boards of every width laid down the slope on two purlins, lapping and slipping
            double run = proj + 0.35;
            V3 OnRoof(double u, double t, double lift) => P(u, hiY + (loY - 0.05 - hiY) * t + 0.07 + lift, -0.05 + run * t);
            foreach (var t in new[] { 0.3, 0.72 }) Beam(mb, Mat.Timber, OnRoof(u0 - 0.3, t, 0), OnRoof(u0 + len + 0.3, t, 0), outward, 0.04, 0.045, r, 0.008);
            double ub = u0 - 0.32; int bi = 0;
            while (ub < u0 + len + 0.3)
            {
                double w = r.Range(0.11, 0.3), lift = (bi++ & 1) == 1 ? 0.075 : 0.05, t0 = r.Range(-0.03, 0.05), t1 = 1 + r.Range(-0.12, 0.1);
                if (!r.Chance(0.05))   // now and then a board is gone
                    Beam(mb, Mat.Timber, OnRoof(ub + w / 2 + r.Range(-0.02, 0.02), t0, lift), OnRoof(ub + w / 2 + r.Range(-0.04, 0.04), t1, lift + r.Range(-0.01, 0.02)), along, w / 2 + (lift > 0.06 ? 0.02 : -0.008), 0.014, r, 0.005);
                ub += w;
            }
        }

        /// Far version (beyond the hero disc): the same seed sequence as Build, so storeys, volumes and eaves
        /// match; walls, roof and parapet as plain masses, a shadow line under the eave, dark doors on fronts.
        public static HouseLook Far(MeshBuilder mb, Plan plan, Site site, ulong seed, HouseParams hp = null, bool home = false)
        {
            hp ??= new HouseParams();
            var b = site.B;
            var look = Looks.Of(plan, b, seed, home);
            var vols = Massing(site, plan.World.Height, seed, hp, out int floors, out double floorH, look, home);
            var rs = Rng.For(b.Id, seed, Purpose.Structure, 2);
            var up = new V3(0, 1, 0);
            foreach (var v in vols)
            {
                double baseY = v.BaseY, floor0 = v.Floor0;
                // its own wall stuff carries this far: bare stone, daub, lime gone grey, or upright boards
                double bare = look.Wall == WallStuff.Boulder ? 1 : look.Wall == WallStuff.Rubble ? 0.8 : look.Wall == WallStuff.Daub ? 0.15 : 0.3, shade = look.Wall == WallStuff.Daub ? 1 : rs.Range(0.2, 0.9); string wallMat = look.Wall == WallStuff.Boards ? Mat.Timber : Mat.Wall;
                mb.Weights = p => new V3(bare, Math.Max(0, 1 - (p.Y - baseY) / 1.6) * 0.8, shade);
                foreach (var e in v.Edges)
                {
                    if (e.Length < 0.05 || e.Kind == EdgeKind.Party) continue;
                    var o = V3.Plan(e.Out, 0);
                    QuadN(mb, wallMat, V3.Plan(e.A, baseY), V3.Plan(e.B, baseY), V3.Plan(e.B, v.Eave + v.Parapet), V3.Plan(e.A, v.Eave + v.Parapet), o);
                    // the eave's shadow line
                    QuadN(mb, Mat.Timber, V3.Plan(e.A, v.Eave - 0.18) + o * 0.06, V3.Plan(e.B, v.Eave - 0.18) + o * 0.06, V3.Plan(e.B, v.Eave) + o * 0.06, V3.Plan(e.A, v.Eave) + o * 0.06, o);
                    if (e.Kind == EdgeKind.Front && e.Length > 2.5)
                    {
                        double u = e.Length * rs.Range(0.18, 0.82), w = rs.Range(0.85, 1.35), dh = rs.Range(1.7, 2.05); var dir = e.Dir;
                        V3 P(double uu, double y) => V3.Plan(e.A + dir * uu, y) + o * 0.02;
                        QuadN(mb, Mat.Dark, P(u - w / 2, floor0), P(u + w / 2, floor0), P(u + w / 2, floor0 + dh), P(u - w / 2, floor0 + dh), o);
                        // a weathered door standing half shut in some, and a small window where there is room
                        if (rs.Chance(0.6)) QuadN(mb, Mat.Door, P(u - w / 2, floor0) + o * 0.01, P(u + w / 2 - w * 0.12, floor0) + o * 0.01, P(u + w / 2 - w * 0.12, floor0 + dh - 0.08) + o * 0.01, P(u - w / 2, floor0 + dh - 0.08) + o * 0.01, o);
                        double wx = u < e.Length / 2 ? u + rs.Range(1.4, 2.6) : u - rs.Range(1.4, 2.6), sill = floor0 + rs.Range(0.95, 1.25);
                        if (rs.Chance(0.65) && wx > 0.5 && wx < e.Length - 0.5) QuadN(mb, Mat.Dark, P(wx - 0.22, sill), P(wx + 0.22, sill), P(wx + 0.22, sill + 0.5), P(wx - 0.22, sill + 0.5), o);
                        if (v.Floors == 2 && rs.Chance(0.7)) { double wu = Math.Min(e.Length - 0.6, u + rs.Range(1.2, 2.0)); QuadN(mb, Mat.Dark, P(wu - 0.25, floor0 + floorH + 1.0), P(wu + 0.25, floor0 + floorH + 1.0), P(wu + 0.25, floor0 + floorH + 1.6), P(wu - 0.25, floor0 + floorH + 1.6), o); }
                    }
                }
                if (!v.Open) Thatching.Build(mb, v.Ring, RoofFor(look, v, vols.IndexOf(v), home, 0, true, b.Ring), Rng.For(b.Id, seed, Purpose.Structure, 950 + vols.IndexOf(v)));
            }
            mb.Weights = p => new V3(0, 0, 0);
            return look;
        }

        /// The home's room behind its open door: four rough walls, an earthen floor level with the threshold,
        /// low beams, a bench, a pot, a peat basket and a blackened hearth of flat stones. No surface glows:
        /// the fire is the only light. The room is fitted inside the footprint.
        static void Room(MeshBuilder mb, Edge e, Volume v, Opening door, List<Opening> ops, HouseParams hp, Site site, Rng r, HouseResult res)
        {
            double d = hp.DoorDepth, fl = v.Floor0, L = e.Length, uc = (door.U0 + door.U1) / 2, H = 2.1;
            double ua = Math.Max(0.5, uc - 1.6), ub = Math.Min(L - 0.5, uc + 1.6);
            if (ub - ua < 3.2) { if (ua <= 0.51) ub = Math.Min(L - 0.5, ua + 3.2); else ua = Math.Max(0.5, ub - 3.2); }
            Opening win = null;
            foreach (var o in ops) if (!o.Door && o.V0 < 1.7 && o.V1 < H - 0.15 && o.U0 > 0.9 && o.U1 < L - 0.9 && (o.U0 > door.U1 + 0.3 || o.U1 < door.U0 - 0.3) && Math.Min(Math.Abs(o.U0 - uc), Math.Abs(o.U1 - uc)) < 2.6)
                { win = o; o.Open = true; o.Room = true; ua = Math.Min(ua, o.U0 - 0.35); ub = Math.Max(ub, o.U1 + 0.35); break; }
            V2 P2(double u, double off) => e.A + e.Dir * u + e.Out * off; V3 P(double u, double y, double off) => V3.Plan(P2(u, off), y);
            var ring = site.B.Ring; double D = 2.8;
            bool Fits(double dd) { foreach (var u in new[] { ua, (ua + ub) / 2, ub }) { var q = P2(u, -d - dd - 0.3); if (!Geo.Inside(ring, q)) return false; for (int i = 0; i < ring.Count; i++) if (Geo.SegDist(q, ring[i], ring[(i + 1) % ring.Count], out _) < 0.25) return false; } return true; }
            while (D > 1.0 && !Fits(D)) D -= 0.2;
            if (!Fits(D)) return;
            door.Room = true; double back = -d - D; var up = new V3(0, 1, 0); var o3 = V3.Plan(e.Out, 0); var d3 = V3.Plan(e.Dir, 0);
            var saved = mb.Weights; mb.Weights = p => new V3(0, 0.7, 0.95);   // soot-dark lime over rubble
            GridOut(mb, Mat.Wall, P(ua, fl, back), P(ub, fl, back), P(ub, fl + H, back), P(ua, fl + H, back), o3, 0.5);
            GridOut(mb, Mat.Wall, P(ua, fl, -d), P(ua, fl, back), P(ua, fl + H, back), P(ua, fl + H, -d), d3, 0.5);
            GridOut(mb, Mat.Wall, P(ub, fl, -d), P(ub, fl, back), P(ub, fl + H, back), P(ub, fl + H, -d), d3 * -1, 0.5);
            // the inner face of the front wall, round the door and the window
            var us = new SortedSet<double> { ua, ub, door.U0, door.U1 }; var vs = new SortedSet<double> { 0, door.V1, H };
            if (win != null) { us.Add(win.U0); us.Add(win.U1); vs.Add(win.V0); vs.Add(win.V1); }
            var U = new List<double>(us); var V = new List<double>(vs);
            for (int i = 0; i + 1 < U.Count; i++) for (int j = 0; j + 1 < V.Count; j++)
                {
                    double um = (U[i] + U[i + 1]) / 2, vm = (V[j] + V[j + 1]) / 2; if (um < ua || um > ub || vm > H) continue;
                    if (um > door.U0 && um < door.U1 && vm < door.V1) continue; if (win != null && um > win.U0 && um < win.U1 && vm > win.V0 && vm < win.V1) continue;
                    GridOut(mb, Mat.Wall, P(U[i], fl + V[j], -d), P(U[i + 1], fl + V[j], -d), P(U[i + 1], fl + V[j + 1], -d), P(U[i], fl + V[j + 1], -d), o3 * -1, 0.5);
                }
            mb.Weights = p => new V3(0, 0, 0);
            GridOut(mb, Mat.Ground, P(ua, fl, -d), P(ub, fl, -d), P(ub, fl, back), P(ua, fl, back), up, 0.5);
            QuadN(mb, Mat.Dark, P(ua, fl + H, -d), P(ub, fl + H, -d), P(ub, fl + H, back), P(ua, fl + H, back), up * -1);
            mb.Weights = p => new V3(0, 0.6, 0.9);
            foreach (var t in new[] { 0.3, 0.72 }) Beam(mb, Mat.Timber, P(ua - 0.05, fl + H - 0.13 + r.Range(-0.03, 0.03), -d - D * t), P(ub + 0.05, fl + H - 0.13 + r.Range(-0.03, 0.03), -d - D * (t + r.Range(-0.03, 0.03))), up, 0.07, 0.085, r, 0.012);
            // the hearth: away from the door leaf (which swings in at the door's low-u jamb), nothing between it and the door
            double hu = Math.Max(ua + 0.95, Math.Min(ub - 0.95, uc + 0.45)), hoff = d + D >= 2.6 ? -1.9 : back + 0.7;
            mb.Weights = p => new V3(0, 1, 1);
            for (int k = 0; k < 8; k++)
            {
                double a = k * Math.PI / 4 + r.Range(-0.12, 0.12), rad = 0.36 + r.Range(-0.03, 0.03); var dk = d3 * Math.Cos(a) + o3 * Math.Sin(a); var tk = d3 * -Math.Sin(a) + o3 * Math.Cos(a);
                Block(mb, Mat.Stone, P(hu, fl + 0.03, hoff) + dk * rad, tk, up, dk, r.Range(0.11, 0.15), r.Range(0.035, 0.06), r.Range(0.08, 0.11), r, 0.015, 0.01);
            }
            Block(mb, Mat.Stone, P(hu, fl + 0.012, hoff), d3, up, o3, 0.27, 0.015, 0.27, r, 0.01, 0.008);
            res.Hearth = P(hu, fl + 0.03, hoff);
            // a bench against the far side wall, a pot and a peat basket in the back corners
            mb.Weights = p => new V3(0, 0.5, 0.6);
            if (ub - hu > 1.25)
            {
                double b0 = Math.Min(-d - 0.35, back + 0.5), b1 = Math.Max(back + 0.3, b0 - 1.4);
                foreach (var t in new[] { 0.15, 0.85 }) Block(mb, Mat.Stone, P(ub - 0.24, fl + 0.19, b0 + (b1 - b0) * t), o3, up, d3, 0.12, 0.19, 0.15, r, 0.02, 0.015);
                Beam(mb, Mat.Timber, P(ub - 0.24, fl + 0.41, b0 + 0.06), P(ub - 0.24, fl + 0.41, b1 - 0.06), d3, 0.17, 0.03, r, 0.008);
            }
            if (hoff - back > 1.0)
            {
                Props.Jar(mb, P(ua + 0.42, fl, back + 0.42), r.Range(0.6, 0.75), r);
                if (ub - 0.5 - hu > 0.5) Props.Basket(mb, P(ub - 0.5, fl, back + 0.45), r.Range(0.8, 1.0), r, false);
            }
            mb.Weights = saved;
        }

        /// The roof of one volume: the house's own stuff and ridge on its main part; lesser parts differ again.
        static RoofSpec RoofFor(HouseLook look, Volume v, int vi, bool home, int level, bool stoneGable, IList<V2> footprint)
        {
            var sp = new RoofSpec { Footprint = footprint, Stuff = look.Roof, Ridge = look.Ridge, Pitch = look.Pitch, WallTop = v.Eave + v.Parapet, Level = level, Smoke = vi == 0 && (home || look.Roof != RoofStuff.Fallen && ((int)look.Wall + (int)look.Ridge) % 2 == 0), WallWeight = new V3(stoneGable ? 1 : 0, 0.25, stoneGable ? 0.35 : 0.4) };
            if (vi > 0)
            {
                sp.Ridge = home ? RidgeKind.LeanTo : (RidgeKind)(((int)look.Ridge + vi) % 5); sp.Pitch = look.Pitch * (vi % 2 == 1 ? 0.82 : 1.1);
                if (vi % 2 == 1) sp.Stuff = home ? RoofStuff.MossThatch : look.Roof == RoofStuff.MossThatch ? RoofStuff.OldThatch : look.Roof == RoofStuff.Fallen ? RoofStuff.Shingle : look.Roof;
            }
            return sp;
        }

        /// Driftwood boards stood against the wall above its stone foot, or the posts of a wattle wall.
        static void Cladding(MeshBuilder mb, Edge e, Volume v, List<Opening> ops, bool boards, bool fine, Rng r)
        {
            double L = e.Length, top = v.Eave + v.Parapet, u = boards ? 0.08 : r.Range(0.2, 0.6); var along = V3.Plan(e.Dir, 0);
            V3 At(double uu, double y, double off) => V3.Plan(e.A + e.Dir * uu + e.Out * off, y);
            while (u < L - 0.08)
            {
                double w = boards ? r.Range(0.12, 0.26) : r.Range(0.1, 0.15), uc = u + w / 2, y0 = v.Floor0 + (boards ? r.Range(0.3, 0.55) : -0.1), y1 = top - (boards ? r.Range(0.0, 0.22) : 0.02), off = boards ? r.Range(0.03, 0.055) : 0.0;
                var spans = new List<(double, double)> { (y0, y1) };
                foreach (var op in ops) if (uc + w / 2 > op.U0 - 0.12 && uc - w / 2 < op.U1 + 0.12)
                    {
                        spans.Clear(); if (!boards) break;
                        if (!op.Door && v.Floor0 + op.V0 - 0.1 - y0 > 0.3) spans.Add((y0, v.Floor0 + op.V0 - 0.1));
                        if (y1 - (v.Floor0 + op.V1 + 0.36) > 0.25) spans.Add((v.Floor0 + op.V1 + 0.36, y1));
                        break;
                    }
                foreach (var (a, b) in spans)
                {
                    double lean = r.Range(-0.03, 0.03);
                    if (fine) Beam(mb, Mat.Timber, At(uc, a, off), At(uc + lean, b, off + r.Range(-0.01, 0.015)), along, w / 2 - 0.004, boards ? 0.016 : 0.05, r, 0.008);
                    else Props.Bar(mb, Mat.Timber, At(uc, a, off), At(uc + lean, b, off), w / 2 - 0.004);
                }
                u += w + (boards ? r.Range(0.004, 0.02) * (r.Chance(0.06) ? 6 : 1) : r.Range(0.7, 1.3));
            }
        }

        /// A roof terrace pergola: four posts, two beams, round reed poles across.
        static void Pergola(MeshBuilder mb, Volume v, Rng r)
        {
            var c = Geo.Centroid(v.Ring); V2 ax = new V2(1, 0); double best = 0;
            foreach (var e in v.Edges) if (e.Length > best) { best = e.Length; ax = e.Dir; }
            var ay = ax.Perp; double a = Math.Min(2.2, best / 2 - 0.6), b = 1.5, h = 2.15;
            if (a < 1) return;
            var corners = new[] { c + ax * a + ay * b, c - ax * a + ay * b, c - ax * a - ay * b, c + ax * a - ay * b };
            foreach (var p in corners) Props.Bar(mb, Mat.Timber, V3.Plan(p, v.Eave), V3.Plan(p, v.Eave + h), 0.06);
            Props.Bar(mb, Mat.Timber, V3.Plan(corners[0], v.Eave + h), V3.Plan(corners[3], v.Eave + h), 0.055);
            Props.Bar(mb, Mat.Timber, V3.Plan(corners[1], v.Eave + h), V3.Plan(corners[2], v.Eave + h), 0.055);
            for (double s = -a - 0.1; s <= a + 0.1; s += 0.11)
                Props.Bar(mb, Mat.Reed, V3.Plan(c + ax * (s + r.Range(-0.02, 0.02)) - ay * (b + 0.25), v.Eave + h + 0.07), V3.Plan(c + ax * (s + r.Range(-0.02, 0.02)) + ay * (b + 0.25), v.Eave + h + 0.07 + r.Range(-0.02, 0.02)), 0.018);
        }

        // ---- helpers ----
        public static Dictionary<string, int> Mark(MeshBuilder mb) { var m = new Dictionary<string, int>(); foreach (var kv in mb.Parts) m[kv.Key] = kv.Value.P.Count; return m; }
        public static void Displace(MeshBuilder mb, Dictionary<string, int> from, Func<V3, V3> field)
        {
            foreach (var kv in mb.Parts)
            {
                int s = from.TryGetValue(kv.Key, out var k) ? k : 0; var P = kv.Value.P;
                for (int i = s; i < P.Count; i++) P[i] = P[i] + field(P[i]);
            }
        }
        public static void QuadN(MeshBuilder mb, string mat, V3 a, V3 b, V3 c, V3 d, V3 want)
        {
            var n = V3.Cross(b - a, d - a);
            if (V3.Dot(n, want) >= 0) mb.Quad(mat, a, b, c, d); else mb.Quad(mat, b, a, d, c);
        }
        /// A quad as two triangles, each turned to face `want` on its own: for strips that fold at rounded corners.
        static void QuadT(MeshBuilder mb, string mat, V3 a, V3 b, V3 c, V3 d, V3 want)
        {
            foreach (var (p, q, r) in new[] { (a, b, c), (a, c, d) })
            {
                var n = V3.Cross(q - p, r - p); if (n.Len < 1e-9) continue;
                if (V3.Dot(n, want) >= 0) mb.Tri(mat, p, q, r); else mb.Tri(mat, p, r, q);
            }
        }
        public static void GridOut(MeshBuilder mb, string mat, V3 a, V3 b, V3 c, V3 d, V3 want, double cell = 0.5)
        {
            var n = V3.Cross(b - a, d - a);
            if (V3.Dot(n, want) >= 0) mb.Grid(mat, a, b, c, d, cell); else mb.Grid(mat, b, a, d, c, cell);
        }
        static double Clamp01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
    }

    /// Smooth value noise in 0..1, from a seed.
    public sealed class ValueNoise
    {
        readonly ulong seed;
        public ValueNoise(ulong s) { seed = s; }
        double H(long i, long j, long k = 0) { ulong h = seed ^ ((ulong)i * 0x9E3779B97F4A7C15UL) ^ ((ulong)j * 0xC2B2AE3D27D4EB4FUL) ^ ((ulong)k * 0x165667B19E3779F9UL); h ^= h >> 31; h *= 0xBF58476D1CE4E5B9UL; h ^= h >> 29; return (h >> 11) * (1.0 / 9007199254740992.0); }
        static double S(double t) => t * t * (3 - 2 * t);
        public double At(double x, double y)
        {
            long i = (long)Math.Floor(x), j = (long)Math.Floor(y); double u = S(x - i), v = S(y - j);
            return (H(i, j) * (1 - u) + H(i + 1, j) * u) * (1 - v) + (H(i, j + 1) * (1 - u) + H(i + 1, j + 1) * u) * v;
        }
        public double At3(double x, double y, double z)
        {
            long i = (long)Math.Floor(x), j = (long)Math.Floor(y), k = (long)Math.Floor(z); double u = S(x - i), v = S(y - j), w = S(z - k);
            double L(long kk) => (H(i, j, kk) * (1 - u) + H(i + 1, j, kk) * u) * (1 - v) + (H(i, j + 1, kk) * (1 - u) + H(i + 1, j + 1, kk) * u) * v;
            return L(k) * (1 - w) + L(k + 1) * w;
        }
    }
}
