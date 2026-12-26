using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Ce qui habille les rues : marquages, ouvrages d'art, éclairage, arbres, mobilier, feux.</summary>
    public sealed partial class World3D
    {
        // ---- Marquages ----------------------------------------------------------------------
        /// <summary>Bande peinte qui épouse la chaussée entre deux abscisses et deux écarts à l'axe.</summary>
        static void Stripe(Draft d, Ribbon b, float s0, float s1, float o0, float o1, Ink u, float lift = .015f)
        {
            if (s1 <= s0) return; float s = s0; int i = 0; while (i < b.S.Length - 2 && b.S[i + 1] <= s0 + .01f) i++; while (s < s1 - .01f) { float e = Math.Min(s1, i + 1 < b.S.Length ? b.S[i + 1] : s1); if (e <= s) { e = s1; } Vector3 p = b.At(s, o0, lift), q = b.At(e, o0, lift), r = b.At(e, o1, lift), t = b.At(s, o1, lift); if (d.Has((p + r) * .5f)) d.G.Quad(p, q, r, t, u); s = e; i++; }
        }
        void Paint(Draft d)
        {
            var white = K(0xE6E2D3); var yellow = K(0xD9A93A); var net = d.Net; if (net.Roads[d.B.Id] == null) return; foreach (int id in net.Roads[d.B.Id].Select(x => x.r).Distinct())
            {
                var b = net.Ribbons[id]; var r = b.R; if (r.Class == RoadClass.Track && !r.Tar || r.Class == RoadClass.Lane || r.Inner) continue; float a = r.TrimA, z = r.Length - r.TrimB, h = r.Half; var na = Map.Nodes[r.A]; var nz = Map.Nodes[r.B]; float ea = a + (r.Class < RoadClass.Ramp ? Routes.StopLine(na, r) + .6f : 0), ez = z - (r.Class < RoadClass.Ramp ? Routes.StopLine(nz, r) + .6f : 0);
                void Line(float o, float w, Ink u) => Stripe(d, b, ea, ez, o - w * .5f, o + w * .5f, u); void Dash(float o, float w, float on, float every, Ink u) { for (float s = ea + 1; s + on < ez; s += every) if (d.Away(r.At(s)) < on) Stripe(d, b, s, s + on, o - w * .5f, o + w * .5f, u); }
                bool old = City.DistrictAt(r.At(r.Length * .5f)) == District.OldTown;
                switch (r.Class)
                {
                    case RoadClass.Track: Dash(0, .15f, 4, 9, yellow); foreach (int e in new[] { -1, 1 }) Line(e * (h - .35f), .14f, white); break;
                    case RoadClass.Street: if (!old) Dash(0, .14f, 3.4f, 8.2f, yellow); break;
                    case RoadClass.Avenue: Line(-.2f, .13f, yellow); Line(.2f, .13f, yellow); foreach (int e in new[] { -1, 1 }) Dash(e * 3.72f, .13f, 3, 9, white); break;
                    case RoadClass.Boulevard: foreach (int e in new[] { -1, 1 }) { Dash(e * 5.6f, .13f, 3, 9, white); Dash(e * 9.0f, .12f, .9f, 1.8f, white); } break;
                    case RoadClass.Highway: foreach (int e in new[] { -1, 1 }) { Line(e * (h - 1.7f), .17f, white); Line(e * 1.05f, .15f, yellow); Dash(e * 4.65f, .15f, 3.6f, 11, white); } break;
                    case RoadClass.Ramp: { float s0 = a, s1 = z; bool On(float s) => Net.On(Map.Motorway, b.At(Math.Clamp(s, a, z), 0), 1.5f); while (s0 < z && On(s0)) s0 += 3; while (s1 > a && On(s1)) s1 -= 3; foreach (int e in new[] { -1, 1 }) Stripe(d, b, s0, s1, e * (h - .5f) - .07f, e * (h - .5f) + .07f, white); break; }
                }
                if (r.Class >= RoadClass.Ramp || r.Tar) continue; d.G.At(1, true, () =>
                {
                    foreach (var (n, fwd) in new[] { (na, true), (nz, false) })
                    {   // Passage piéton et ligne d'arrêt, dans le sens de qui arrive au carrefour.
                        float s(float x) => fwd ? a + x : z - x; float zeb = Routes.Zebra(n, r), stop = Routes.StopLine(n, r); if (n.Kind is NodeKind.Bend or NodeKind.End) continue; void Bar(float x0, float x1, float o0, float o1) => Stripe(d, b, Math.Min(s(x0), s(x1)), Math.Max(s(x0), s(x1)), Math.Min(o0, o1), Math.Max(o0, o1), white, .016f);
                        if (d.Away(r.At(s(3))) > h + 4) continue; if (zeb > 0) for (float o = -h + .55f; o < h - .6f; o += 1.05f) Bar(zeb - 1.3f, zeb + 1.3f, o, o + .52f); float side = fwd ? -1 : 1; // file d'arrivée : à gauche de l'axe quand on s'éloigne du carrefour
                        if (n.Kind == NodeKind.Round) { for (float o = .3f; o < h - .7f; o += 1) Bar(.35f, .75f, side * o, side * (o + .55f)); } else Bar(stop, stop + .4f, side * (r.Class == RoadClass.Boulevard ? 2.3f : .25f), side * (h - .45f));
                        if (r.Class >= RoadClass.Avenue && n.Kind == NodeKind.Lights && ez - ea > 40) for (int k = 0; k < r.Lanes; k++) { float o = side * r.Lane(k), x = stop + 6; Bar(x, x + 2.2f, o - .08f, o + .08f); for (int q = 0; q < 5; q++) { float f = q / 5f; Bar(x - .2f * q, x - .2f * q + .22f, o - .48f * (1 - f), o + .48f * (1 - f)); } }
                    }
                });
                if (r.Class == RoadClass.Street && !old) Wear(d, b);
            }
        }
        /// <summary>Usure et réseaux : rustines, fissures colmatées au goudron, regards, avaloirs.</summary>
        static void Wear(Draft d, Ribbon b)
        {
            if (!d.G.Rich) return; var r = b.R; var g = new Rng(r.Seed * 131 + 17); var tar = new Ink(0x3A3B3D, Surf.Asphalt, 1.2f); var iron = new Ink(0x4A4B4C, Surf.Steel, 2.6f, .6f); var k = d.G; d.G.At(1, true, () =>
            {
                for (float s = r.TrimA + 9; s < r.Length - r.TrimB - 9; s += g.Range(14f, 30f))
                {
                    float o = g.Range(-r.Half + 1, r.Half - 2); if (g.Chance(.3f)) { Stripe(d, b, s, s + g.Range(1f, 3.2f), o, o + g.Range(.7f, 1.3f), tar, .006f); continue; }
                    if (g.Chance(.45f)) { var p = b.At(s, g.Chance(.5f) ? 2.6f : -2.6f); if (d.Has(p)) { k.Tube(p, p + Vector3.Up * .012f, .4f, .4f, new Ink(0x3A3B3C, Surf.Concrete, 1), 16); k.Tube(p + Vector3.Up * .006f, p + Vector3.Up * .018f, .33f, .33f, iron, 16); } continue; }
                    float a = s, dir = g.Range(-.5f, .5f) + (g.Chance(.4f) ? 1.4f : 0); for (int q = 0; q < 9; q++) { float na = a + Mathf.Cos(dir) * .8f, no = Mathf.Clamp(o + Mathf.Sin(dir) * .8f, -r.Half + .3f, r.Half - .3f); dir += g.Range(-.6f, .6f); var p0 = b.At(a, o, .009f); var p1 = b.At(na, no, .009f); var side = (p1 - p0).Cross(Vector3.Up).Normalized() * g.Range(.02f, .045f); if (d.Has(p0)) { k.Quad(p0 - side, p1 - side, p1 + side, p0 + side, tar); k.Quad(p0 + side, p1 + side, p1 - side, p0 - side, tar); } a = na; o = no; }
                }
                foreach (float s in new[] { r.TrimA + 7, r.Length - r.TrimB - 7 }) foreach (int e in new[] { -1, 1 }) { var p = b.At(s, e * (r.Half - .28f), .012f); if (!d.Has(p)) continue; k.Stand(p, V3(r.Along(s), 0)); k.Flat(-.22f, -.45f, .22f, .45f, 0, new Ink(0x111213, Surf.Plain, 1)); for (int q = 0; q < 6; q++) k.Flat(-.2f, -.4f + q * .15f, .2f, -.34f + q * .15f, .008f, iron); k.Rest(); }
            });
        }

        // ---- Ouvrages d'art -----------------------------------------------------------------
        void Bridges(Draft d)
        {
            var net = d.Net; if (net.Roads[d.B.Id] == null) return; var k = d.K; bool fine = net.Fine; var conc = new Ink(0xB4AFA4, Surf.Concrete, 1); var steel = MeshKit.Metal(0x8E9AA0, 1.2f); var paint = K(0xE8E1D0);
            foreach (var (id, i) in net.Roads[d.B.Id])
            {
                var b = net.Ribbons[id]; var r = b.R; bool fast = r.Class >= RoadClass.Ramp, deck = b.Deck[i]; if (!fast && !deck) continue; float s0 = b.S[i], s1 = b.S[i + 1], sm = (s0 + s1) * .5f;
                void Beam(Vector3 a, Vector3 c, float h, float w, Ink u, float up, bool hit) { var m = (a + c) * .5f; if (!d.Has(m)) return; k.Stand(m, c - a); float len = a.DistanceTo(c) + .02f; k.Box(new Vector3(0, up, 0), new Vector3(w, h, len), u); if (hit && fine) d.Solid(0, up, 0, w, h, len); k.Rest(); }
                for (int q = 0; q < 2; q++)
                {
                    Vector3 a = b.Back[i][q], c = b.Back[i + 1][q]; if (r.Class == RoadClass.Highway) { var mid = (a + c) * .5f; var at = Map.Look(Flat2(mid), mid.Y); if (at.Zone == Zone.Road && at.Road != r || Gore(mid)) continue; } if (r.Class == RoadClass.Ramp && (Net.On(Map.Motorway, a, 2.4f) || Net.On(Map.Motorway, c, 2.4f))) continue; var o = V3(r.At(sm, q == 0 ? 1 : -1) - r.At(sm), 0) * (deck ? .2f : .4f); a += o; c += o;
                    if (deck && !fast)
                    {   // Pont de ville : muret de pierre et garde-corps.
                        Beam(a, c, .5f, .34f, conc, .22f, false); if (fine) { k.At(1, false, () => { Beam(a, c, .1f, .2f, paint, 1.02f, false); float len = a.DistanceTo(c); int n = Math.Max(1, (int)(len / 1.7f)); for (int e = 0; e < n; e++) { var p = a.Lerp(c, (e + .5f) / n); if (d.Has(p)) k.Box(p + Vector3.Up * .73f, new Vector3(.12f, .5f, .12f), paint); } }); var m = (a + c) * .5f; if (d.Has(m)) { k.Stand(m, c - a); d.Solid(0, .55f, 0, .3f, 1.1f, a.DistanceTo(c)); k.Rest(); } }
                    }
                    else if (deck) Beam(a, c, .95f, .3f, conc, .4f, true);
                    else { Beam(a, c, .32f, .08f, steel, .62f, true); if (fine) k.At(1, true, () => { float len = a.DistanceTo(c); int n = Math.Max(1, (int)(len / 3)); for (int e = 0; e < n; e++) { var p = a.Lerp(c, (e + .5f) / n); if (d.Has(p)) k.Box(p + Vector3.Up * .32f, new Vector3(.1f, .75f, .1f), steel); } }); }
                }
                if (r.Class == RoadClass.Highway) { Vector3 a = b.At(s0, 0), c = b.At(s1, 0); if (d.Has((a + c) * .5f)) { k.Stand((a + c) * .5f, c - a); float len = a.DistanceTo(c) + .02f; k.Loft(Vector3.Zero, new Vector2(.62f, len), new Vector2(.24f, len), .92f, Vector2.Zero, conc); if (fine) d.Solid(0, .45f, 0, .45f, .9f, len); k.Rest(); } }
                if (!deck) continue; bool bay = r == Map.Bay; float gap = bay ? 60 : 30; int n0 = Mathf.CeilToInt(s0 / gap), n1 = Mathf.FloorToInt((s1 - .001f) / gap);
                for (int n = n0; n <= n1; n++)
                {
                    float s = n * gap; var top = b.At(s, 0); var p2 = Flat2(top); if (!d.Has(top) || bay && Math.Abs(s - r.Length * .5f) < 170) continue; var bed = Map.Bed(p2); float low = bed.Y; if (top.Y - low < 2.2f) continue; float w = r.Half + r.Walk; bool Free(float o) { var q = Map.Bed(r.At(s, o)); return q.Zone is Zone.Ground or Zone.River; } var legs = fast && r.Class == RoadClass.Highway ? new[] { -w * .62f, w * .62f } : r.Class == RoadClass.Ramp ? new[] { 0f } : new[] { -w * .6f, w * .6f }; if (!legs.All(Free)) continue;
                    var dir = V3(r.Along(s), 0); k.Stand(top with { Y = 0 }, dir); k.Box(new Vector3(0, top.Y - 1.65f, 0), new Vector3(w * 1.86f, 1.25f, 1.7f), conc); foreach (float o in legs) { k.Tube(new Vector3(o, low - 2.5f, 0), new Vector3(o, top.Y - 2.2f, 0), bay ? 1.5f : .8f, bay ? 1.3f : .75f, conc, 14, false); if (fine) d.Solid(o, (low + top.Y) * .5f - 1.5f, 0, 1.5f, top.Y - low, 1.5f); } k.Rest();
                }
            }
        }
        static bool Gore(Vector3 p) { foreach (var n in Map.Nodes) if (n.Kind == NodeKind.Gore && Math.Abs(n.Pos.X - p.X) < 26 && Math.Abs(n.Pos.Z - p.Z) < 26) return true; return false; }
        /// <summary>Pont de la baie : deux pylônes et leurs haubans, visibles de toute la ville.</summary>
        void BayBridge()
        {
            var k = Kit(); k.Grove = null; var r = Map.Bay; var conc = new Ink(0xD6D0C2, Surf.Concrete, .9f); var cable = MeshKit.Metal(0xE8E4DA, 1); float mid = r.Length * .5f, w = r.Half + r.Walk + 1.2f; foreach (int e in new[] { -1, 1 })
            {
                float s = mid + e * 130; var p = r.At(s); float y = r.Level(s), top = y + 58; k.Stand(V3(p, 0), V3(r.Along(s), 0)); foreach (int q in new[] { -1, 1 }) { k.Loft(new Vector3(q * w, -16, 0), new Vector2(4.6f, 5.6f), new Vector2(3.4f, 4.2f), 16 + y, Vector2.Zero, conc); k.Loft(new Vector3(q * w, y, 0), new Vector2(3.4f, 4.2f), new Vector2(2.2f, 3), 58, new Vector2(-q * w * .72f, 0), conc); } k.Box(new Vector3(0, y - 2.6f, 0), new Vector3(w * 2, 2.4f, 3.6f), conc); k.Box(new Vector3(0, y + 30, 0), new Vector3(w * 1.25f, 2, 2.6f), conc); k.Box(new Vector3(0, top - 2, 0), new Vector3(w * .75f, 5, 3), conc); k.Ball(new Vector3(0, top + 1.4f, 0), Vector3.One * .8f, 0xFF4433, 8, true); k.Rest();
                foreach (int side in new[] { -1, 1 }) foreach (int f in new[] { -1, 1 }) for (int c = 1; c <= 9; c++) { float at = s + f * c * 13.5f; var a = V3(r.At(s, side * w * .3f), top - 1 - c * 1.6f); var b = V3(r.At(at, side * (r.Half + r.Walk - .1f)), r.Level(at) + .5f); k.Tube(a, b, .11f, .11f, cable, 5, false); }
            }
            var g = k.Spawn("BayBridge", this); var body = new StaticBody3D { CollisionLayer = U.World, CollisionMask = 0 }; foreach (int e in new[] { -1, 1 }) foreach (int q in new[] { -1, 1 }) { float s = mid + e * 130; var p = r.At(s, q * w); body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(4, 60, 5) }, Transform = new Transform3D(Turn(new Basis(Vector3.Up, 0), V3(r.Along(s), 0)), new Vector3(p.X, r.Level(s) - 10, -p.Z)) }); } g.AddChild(body);
        }
        static Basis Turn(Basis _, Vector3 dir) => new(new Vector3(dir.Z, 0, dir.X), Vector3.Up, new Vector3(-dir.X, 0, dir.Z));

        // ---- Éclairage ----------------------------------------------------------------------
        /// <summary>Un lampadaire : pied, direction de la chaussée, et tête lumineuse.</summary>
        public struct LampPost { public Vector3 Foot, Dir; public bool Tall; /* lumière sans mât, posée par un autre décor */ public bool Bare; }
        readonly List<LampPost> lamps = new(); List<LampPost>[] lampsAt;
        void PlaceLamps()
        {
            lamps.Clear(); lampsAt = new List<LampPost>[City.Blocks.Count]; foreach (var b in fine.Ribbons)
            {
                var r = b.R; if (r.Class == RoadClass.Track || r.Class == RoadClass.Ramp || r.Inner) continue; bool fast = r.Class == RoadClass.Highway, both = r.Class >= RoadClass.Avenue; float gap = fast ? 46 : r.Class == RoadClass.Lane ? 26 : 33, a = r.TrimA + 5, z = r.Length - r.TrimB - 5; if (fast) { a = 0; z = r.Length; } if (z - a < 8) continue; int n = Math.Max(1, Mathf.RoundToInt((z - a) / gap));
                for (int i = 0; i < n; i++) foreach (int e in new[] { -1, 1 }) { if (!both && (i + r.Seed) % 2 == (e > 0 ? 1 : 0)) continue; float s = a + (i + .5f) * (z - a) / n; float o = fast ? .1f : r.Half + .55f; if (fast) { var c = b.At(s, 0); lamps.Add(new LampPost { Foot = c + Vector3.Up * .85f, Dir = V3(r.At(s, e) - r.At(s), 0).Normalized(), Tall = true }); continue; } var p = b.Side(s, e * o); lamps.Add(new LampPost { Foot = p, Dir = V3(r.At(s) - r.At(s, e), 0).Normalized() }); }
            }
            foreach (var z in fine.Plazas) if (z != null && z.N.Kind == NodeKind.Round) for (int i = 0; i < 4; i++) { float g = i * Mathf.Tau / 4 + .6f; var dir = new Vector3(Mathf.Cos(g), 0, Mathf.Sin(g)); var p = V3(z.N.Pos, 0) + dir * (z.N.Ri - 1.1f); p.Y = Mathf.Lerp(z.Y, Map.Terrain(Flat2(p)), .9f) + .2f; lamps.Add(new LampPost { Foot = p, Dir = dir }); }
            EbisuLamps(); SpeedwayLamps(); NeonLamps(); foreach (var l in lamps) { int t = Net.Tile(Flat2(l.Foot)); if (t >= 0) (lampsAt[t] ??= new()).Add(l); }
        }
        void Lamps(Draft d)
        {
            if (lampsAt[d.B.Id] is not { } l) return; var k = d.K; foreach (var p in l)
            {
                if (p.Bare) continue; Quarter(d, p.Foot); k.Stand(p.Foot, p.Dir); if (p.Tall) { var m = MeshKit.Metal(0x8E9AA0, 1.2f); k.Tube(Vector3.Zero, new Vector3(0, 8.4f, 0), .12f, .08f, m, 8, false); k.Tube(new Vector3(0, 8.3f, 0), new Vector3(0, 8.9f, 2.4f), .06f, .05f, m, 6, false); k.Box(new Vector3(0, 8.92f, 2.9f), new Vector3(.34f, .1f, 1), m); k.Box(new Vector3(0, 8.86f, 2.9f), new Vector3(.26f, .04f, .8f), new Ink(0xFFE2B0, Surf.Plain, .5f, 0, true)); }
                else if (k.Rich) k.Lamp(Vector3.Zero, Vector3.Back); else { k.Tube(Vector3.Zero, Vector3.Up * 6, .09f, .06f, 0x3A4147, 5, false); k.Box(new Vector3(0, 6, .7f), new Vector3(.18f, .1f, 1.5f), 0x3A4147); k.Box(new Vector3(0, 5.92f, 1.2f), new Vector3(.3f, .08f, .55f), 0xFFE2B0, true); }
                if (!p.Tall) d.Solid(0, 3, 0, .25f, 6, .25f); k.Rest();
            }
        }
        /// <summary>Grands panneaux de l'autoroute : la sortie annoncée 170 m avant, puis rappelée là où la bretelle s'écarte.</summary>
        void Gantries(Draft d)
        {
            if (!d.Net.Fine) return; var m = Map.Motorway; foreach (var r in Map.Roads)
            {
                if (r.Class != RoadClass.Ramp || Map.Nodes[r.A].Kind != NodeKind.Gore) continue; m.Project(r.P[0], out float s, out _); m.Project(r.P[^1], out float to, out _); int way = to > s ? 1 : -1; string place = Leads(r);
                Panel(d, m, s - way * 170, way, place, "EXIT  170 m"); Panel(d, m, s + way * 34, way, place, "EXIT", 3.4f);
            }
            // Le long des routes d'accès et à l'entrée des ponts : où elles mènent.
            foreach (var r in Map.Roads) { string to = r.Name switch { "Cape Road" => "GANNET AIRFIELD", "Northcape Road" => "FORT PETREL", "Ridge Road" or "Ebisu Road" => "EBISU MINAMI", "Quarry Track" => "OLD QUARRY", "Rustwater Road" => "RUSTWATER", "Verona Road" => "LITTLE VERONA", "Pearl Causeway" => "PEARL CAY", "Halo Avenue" or "Lumen Street" or "Zenith Avenue" or "Neon Way" when !r.Inner && (r.At(0).Z < 1580 || r.At(0).X < 1000) => "NEON QUARTER", _ => null }; if (to == null || r.Length < 60 || r.Name == "Ridge Road" && r.At(0).Z < 1100) continue; float s = r.TrimA + (r.Name == "Pearl Causeway" ? 9 : 26); var p = r.At(s, r.Half + r.Walk + 4.4f); Board(d, p.X, p.Z, City.Bed(p, out _), V3(r.Dir(s) * -1, 0), to, 0x24564A); }
            // Au bout du raccordement, la direction du circuit.
            var link = Map.Roads.Find(r => r.Fresh && r.Class == RoadClass.Avenue && P2.Distance(Map.Nodes[r.B].Pos, new P2(-222, 62)) < 30); if (link != null) { float s = link.Length - link.TrimB - 12; var p = link.At(s, link.Half + link.Walk + 4.6f); Board(d, p.X, p.Z, Map.Terrain(p), V3(link.Dir(s) * -1, 0), "< CAPE SPEEDWAY", 0x24564A); }
        }
        /// <summary>Où mène une sortie : le lieu connu le plus proche de son rond-point.</summary>
        static string Leads(Road exit) { var p = exit.P[^1]; return p.X < 60 && p.Z < 400 ? "CAPE SPEEDWAY" : p.Z < 0 ? "GANNET AIRFIELD" : p.X < 400 ? "EBISU MINAMI" : "FORT PETREL"; }
        static void Panel(Draft d, Road m, float s, int way, string place, string note, float extra = 0)
        {
            if (s < 40 || s > m.Length - 40) return; float o = way * (m.Half + m.Walk + 1.8f + extra); var p = m.At(s, o); if (!d.Has(p)) return; float y = m.Level(s), low = Map.Bed(p).Y - y; var k = d.K; Put(d, p.X, p.Z, y, V3(m.Dir(s) * -way, 0)); var green = new Ink(0x24564A, Surf.PaintMetal, 1.1f);
            foreach (int e in new[] { -1, 1 }) { k.Tube(new Vector3(e * 3.1f, low - .6f, -.12f), new Vector3(e * 3.1f, 7.4f, -.12f), .15f, .12f, Posts, 8); d.Solid(e * 3.1f, 3, -.12f, .35f, 9, .35f); } k.Box(new Vector3(0, 6, 0), new Vector3(9.4f, 2.9f, .12f), green); foreach (int e in new[] { -1, 1 }) k.Box(new Vector3(0, 6 + e * 1.36f, .03f), new Vector3(9.2f, .07f, .1f), 0xF1ECE0); foreach (int e in new[] { -1, 1 }) k.Box(new Vector3(e * 4.57f, 6, .03f), new Vector3(.07f, 2.78f, .1f), 0xF1ECE0);
            var face = V3(m.Dir(s) * -way, 0); d.Signs.Add((place, k.M * new Vector3(0, 6.5f, .13f) + k.O, face, 8.6f, true)); d.Signs.Add((note, k.M * new Vector3(0, 5.4f, .13f) + k.O, face, 8.4f, true)); k.Rest();
        }
        static void Quarter(Draft d, Vector3 p) => d.K.Zone = (p.X < d.B.Center.X ? 0 : 1) + (p.Z < d.B.Center.Z ? 0 : 2);

        // ---- Arbres et mobilier -------------------------------------------------------------
        static bool Palms(District d) => d is District.Downtown or District.Shopping or District.Nightlife or District.Port or District.Villas or District.Industrial or District.Cay or District.Halo;
        static bool Busy(District d) => d is District.Downtown or District.Shopping or District.Nightlife or District.OldTown or District.Campus or District.Brick or District.Halo;
        void Furnish(Draft d)
        {
            var net = d.Net; if (net.Roads[d.B.Id] == null) return; var k = d.K; foreach (int id in net.Roads[d.B.Id].Select(x => x.r).Distinct())
            {
                var b = net.Ribbons[id]; var r = b.R; if (!r.Urban || r.Inner) continue; float a = r.TrimA + 8.5f, z = r.Length - r.TrimB - 8.5f; var town = City.DistrictAt(r.At(r.Length * .5f)); bool lane = r.Class == RoadClass.Lane;
                if (r.Class == RoadClass.Boulevard) Median(d, b);
                for (int side = -1; side <= 1; side += 2)
                {
                    var g = new Rng(r.Seed * 97 + side * 31 + 500); int n = 0; for (float s = a + 2; s < z; s += 8.2f, n++)
                    {
                        float roll = g.Value(), pick = g.Value(), jit = g.Range(-.5f, .5f); int col = g.Range(0, 1 << 16); var at = b.Side(s, side * (r.Half + .85f)); if (!d.Has(at) || r.Bridge(s) || r.Bridge(Math.Max(0, s - 3)) || r.Bridge(s + 3)) continue; bool near = false; foreach (var l in lamps2(d.B.Id)) if (l.Foot.DistanceTo(at) < 2.6f) near = true; foreach (var l in City.Close(d.B)) if (l.Road == r && l.Side == side && Math.Abs(l.S - s) < 1.7f) near = true; if (near) continue;
                        if (!net.Fine) { if (!lane && n % 2 == 0) k.Tree(at, Palms(City.DistrictAt(Flat2(at))), new Rng(g.Range(1, 1 << 20))); continue; } // au loin : les arbres seulement
                        Quarter(d, at); k.Stand(at, V3(r.At(s) - r.At(s, side), 0)); bool palms = Palms(City.DistrictAt(Flat2(at))); if (lane) { if (n % 3 == 1) Prop(d, town, pick, col, true, k); k.Rest(); continue; }
                        if (n % 2 == 0) Pit(k, palms, g.Range(1, 1 << 20)); else if (roll < (Busy(town) ? .62f : .24f)) Prop(d, town, pick, col, r.Walk < 3.4f, k); k.Rest();
                    }
                    if (net.Fine && Busy(town) && z - a > 34 && (r.Seed + side) % 3 == 0) { float s = a + (z - a) * .5f; var at = b.Side(s, side * (r.Half + r.Walk - .8f)); if (d.Has(at) && !r.Bridge(s)) { bool door = false; foreach (var l in City.Close(d.B)) if (l.Road == r && l.Side == side && Math.Abs(l.S - s) < 3.4f) door = true; if (!door) { Quarter(d, at); k.Stand(at, V3(r.At(s) - r.At(s, side), 0)); if ((r.Id & 1) == 0) Shelter(d, k, r.Id); else Kiosk(d, k, r.Id); k.Rest(); } } }
                }
            }
        }
        IReadOnlyList<LampPost> lamps2(int tile) => (IReadOnlyList<LampPost>)lampsAt[tile] ?? Array.Empty<LampPost>();
        static void Pit(MeshKit k, bool palms, int seed)
        {
            var r = new Rng(seed); if (k.Rich) { k.At(1, true, () => { k.Flat(-.55f, -.55f, .55f, .55f, .01f, new Ink(0x5A4636, Surf.Soil, 1)); foreach (int e in new[] { -1, 1 }) { k.Box(new Vector3(e * .6f, .02f, 0), new Vector3(.1f, .06f, 1.3f), new Ink(0x8E8A80, Surf.Concrete, 1)); k.Box(new Vector3(0, .02f, e * .6f), new Vector3(1.1f, .06f, .1f), new Ink(0x8E8A80, Surf.Concrete, 1)); } }); k.Blob(Vector3.Up * .014f, .75f, .75f, .55f); } k.Tree(Vector3.Zero, palms, r);
        }
        /// <summary>Terre-plein planté du boulevard.</summary>
        static void Median(Draft d, Ribbon b)
        {
            var r = b.R; float s0 = r.TrimA + 11.5f, s1 = r.Length - r.TrimB - 11.5f; if (s1 - s0 < 8) return; var k = d.K; bool fine = d.Net.Fine; var kerb = new Ink(0xB9B5AA, Surf.Concrete, 1); var lawn = K(0x608A46); int n = Math.Max(1, (int)((s1 - s0) / (fine ? 6 : 24))); const float W = 1.75f;
            for (int i = 0; i < n; i++)
            {
                float a = s0 + (s1 - s0) * i / n, c = s0 + (s1 - s0) * (i + 1) / n; Vector3 P(float s, float o, float up) => b.At(s, o, up); var mid = P((a + c) * .5f, 0, 0); if (!d.Has(mid)) continue; if (!fine) { d.G.Quad(P(a, -W, .1f), P(c, -W, .1f), P(c, W, .1f), P(a, W, .1f), lawn); for (float s = a + 3; s < c; s += 12) if (!r.Bridge(s)) k.Tree(P(s, 0, .1f), true, new Rng(r.Id * 57 + (int)s)); continue; }
                foreach (int e in new[] { -1, 1 }) { var o = V3(r.At(a, e) - r.At(a), 0).Normalized(); d.Wall(kerb, P(a, e * W, .17f), P(c, e * W, .17f), P(a, e * W, -.03f).Y, P(c, e * W, -.03f).Y, o, kerb.Rgb, kerb.Rgb); float w0 = e * W, w1 = e * (W - .2f); var q = new[] { P(a, Math.Min(w0, w1), .17f), P(c, Math.Min(w0, w1), .17f), P(c, Math.Max(w0, w1), .17f), P(a, Math.Max(w0, w1), .17f) }; d.G.Quad(q[0], q[1], q[2], q[3], kerb); }
                d.G.Quad(P(a, -W + .2f, .16f), P(c, -W + .2f, .16f), P(c, 0, .26f), P(a, 0, .26f), lawn); d.G.Quad(P(a, 0, .26f), P(c, 0, .26f), P(c, W - .2f, .16f), P(a, W - .2f, .16f), lawn);
                Quarter(d, mid); var g = new Rng(r.Seed * 57 + i); if (r.Bridge((a + c) * .5f)) continue; if (i % 2 == 0) { k.Stand(P((a + c) * .5f, 0, .24f), Vector3.Back); k.Tree(Vector3.Zero, true, g); d.Solid(0, 1.5f, 0, .3f, 3, .3f); k.Rest(); } else k.At(1, true, () => { for (int q = 0; q < 3; q++) { var p = P(a + (c - a) * (q + .5f) / 3, g.Range(-.5f, .5f), .42f); if ((i + q) % 3 == 0) k.Flowers(p, new Vector3(.5f, .36f, .5f), g.Pick(new[] { 0xD9552B, 0xB8508A, 0xE0A030 })); else k.Bush(p, new Vector3(.55f, .42f, .55f), 0x4C7F3C); } });
            }
        }
        /// <summary>Petit mobilier choisi selon le quartier : corbeille, borne, jardinière, boîte aux lettres, banc.</summary>
        static void Prop(Draft d, District town, float pick, int col, bool tight, MeshKit k)
        {
            if (!Busy(town)) { if (town is District.Residential or District.Villas or District.Cay && pick < .7f) Mailbox(k, new[] { 0xD9552B, 0x33475B, 0xE8E1D0 }[col % 3]); else Hydrant(k); return; }
            if (pick < .3f) Bin(k); else if (pick < .42f) Hydrant(k); else if (pick < .72f && !tight) Planter(k, new[] { 0xD9552B, 0xB8508A, 0xE0A030 }[col % 3]); else if (!tight) { if (k.Rich) k.Bench(new Side(new Vector3(0, 0, .1f), Vector3.Forward), 0, 1.8f); else { k.Box(new Vector3(0, .44f, 0), new Vector3(1.8f, .07f, .5f), 0x9A6B44); foreach (int e in new[] { -1, 1 }) k.Box(new Vector3(e * .7f, .21f, 0), new Vector3(.07f, .42f, .45f), 0x3A4147); } } else Bin(k);
        }
        static void Bin(MeshKit k)
        {
            if (!k.Rich) { k.Tube(Vector3.Zero, Vector3.Up * .95f, .28f, .32f, 0x3F5F4F, 8); k.Tube(Vector3.Up * .95f, Vector3.Up * 1.05f, .35f, .2f, 0x2D3338, 8); return; } var iron = MeshKit.Metal(0x2D3338); k.At(1, false, () => { var g = MeshKit.Metal(0x3F5F4F); k.Tube(Vector3.Up * .06f, Vector3.Up * .9f, .25f, .29f, g, 16); for (int i = 0; i < 16; i++) { float a = i * Mathf.Tau / 16; var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); k.At(2, true, () => k.Tube(o * .265f + Vector3.Up * .08f, o * .31f + Vector3.Up * .9f, .014f, .014f, g, 4, false)); } k.Tube(Vector3.Zero, Vector3.Up * .06f, .27f, .27f, iron, 16); k.Tube(Vector3.Up * .88f, Vector3.Up * .94f, .33f, .33f, iron, 18); k.Tube(Vector3.Up * 1.04f, Vector3.Up * 1.2f, .33f, .1f, iron, 18); foreach (int e in new[] { -1, 1 }) k.Tube(new Vector3(e * .27f, .92f, 0), new Vector3(e * .27f, 1.06f, 0), .016f, .016f, iron, 5, false); });
        }
        static void Hydrant(MeshKit k)
        {
            if (!k.Rich) { k.Tube(Vector3.Zero, Vector3.Up * .6f, .13f, .12f, 0xD23A2E, 7); k.Ball(Vector3.Up * .62f, Vector3.One * .14f, 0xD23A2E, 6); k.Tube(new Vector3(-.22f, .42f, 0), new Vector3(.22f, .42f, 0), .06f, .06f, 0xE0A030, 6); return; } k.At(1, false, () => { var red = MeshKit.Metal(0xB8322A, .8f); var gold = MeshKit.Metal(0xD0A040); k.Tube(Vector3.Zero, Vector3.Up * .06f, .19f, .19f, red, 14); k.Tube(Vector3.Up * .06f, Vector3.Up * .5f, .125f, .115f, red, 14); k.Tube(Vector3.Up * .5f, Vector3.Up * .55f, .165f, .165f, red, 14); k.Ball(Vector3.Up * .55f, new Vector3(.13f, .14f, .13f), red, 12); k.Tube(Vector3.Up * .66f, Vector3.Up * .74f, .035f, .03f, gold, 6); k.Tube(new Vector3(-.21f, .38f, 0), new Vector3(.21f, .38f, 0), .055f, .055f, gold, 10); k.Tube(new Vector3(0, .32f, 0), new Vector3(0, .32f, .21f), .075f, .075f, gold, 12); foreach (int e in new[] { -1, 1 }) k.Tube(new Vector3(e * .2f, .38f, 0), new Vector3(e * .25f, .38f, 0), .03f, .025f, gold, 6); });
        }
        static void Mailbox(MeshKit k, int col)
        {
            if (!k.Rich) { k.Tube(Vector3.Zero, Vector3.Up * .98f, .05f, .05f, 0x6B4E36, 5); k.Box(new Vector3(0, 1.13f, 0), new Vector3(.26f, .3f, .46f), col); return; } k.At(1, false, () => { k.Box(new Vector3(0, .48f, 0), new Vector3(.09f, 1, .09f), MeshKit.Wood(0x6B4E36)); k.Box(new Vector3(0, 1.08f, 0), new Vector3(.24f, .18f, .46f), MeshKit.Metal(col)); k.Tube(new Vector3(0, 1.17f, -.23f), new Vector3(0, 1.17f, .23f), .12f, .12f, MeshKit.Metal(col), 14); k.Box(new Vector3(.14f, 1.26f, .05f), new Vector3(.02f, .16f, .05f), MeshKit.Metal(0xC8372D)); });
        }
        static void Planter(MeshKit k, int col)
        {
            if (!k.Rich) k.Box(new Vector3(0, .4f, 0), new Vector3(1.8f, .8f, .8f), 0x9E9688); else k.At(1, false, () => { k.Box(Vector3.Up * .38f, new Vector3(1.8f, .76f, .8f), new Ink(0x9E9688, Surf.Stone, 1)); k.Box(Vector3.Up * .75f, new Vector3(1.92f, .1f, .92f), new Ink(0xBDB7AA, Surf.Concrete, 1)); }); k.At(1, true, () => { for (int q = -1; q <= 1; q++) { var at = new Vector3(q * .55f, .98f, 0); if (q == 0) k.Flowers(at, Vector3.One * .36f, col); else k.Bush(at, Vector3.One * .36f, 0x4C7F3C); } });
        }
        /// <summary>Abribus, ouvert vers la rue (+z).</summary>
        static void Shelter(Draft d, MeshKit k, int seed)
        {
            int ad = new[] { 0xFFC861, 0xBFEFE4, 0xFF9A7C }[seed / 2 % 3]; if (!k.Rich) { k.Box(new Vector3(0, 2.4f, 0), new Vector3(4.2f, .12f, 1.5f), 0x2F6F73); k.Box(new Vector3(0, 1.3f, -.65f), new Vector3(4, 2, .06f), 0x9FC4CC); foreach (int s in new[] { -1, 1 }) k.Box(new Vector3(s * 2, 1.2f, -.6f), new Vector3(.1f, 2.4f, .1f), 0x3A4147); k.Box(new Vector3(-1.95f, 1.4f, 0), new Vector3(.08f, 1.7f, 1.1f), ad, true); k.Box(new Vector3(.3f, .45f, -.4f), new Vector3(2.6f, .07f, .4f), 0x9A6B44); d.Solid(0, 1.2f, -.65f, 4.2f, 2.4f, .12f); return; }
            var frame = MeshKit.Metal(0x2F6F73); var iron = MeshKit.Metal(0x3A4147); k.Box(new Vector3(0, 2.42f, 0), new Vector3(4.3f, .1f, 1.55f), frame); k.Box(new Vector3(0, 2.36f, 0), new Vector3(4, .03f, 1.2f), new Ink(0xFFF3D8, Surf.Plain, .5f, 0, true)); foreach (int s in new[] { -1, 1 }) { k.Box(new Vector3(s * 2, 1.2f, -.65f), new Vector3(.08f, 2.4f, .08f), iron); k.Box(new Vector3(s * 2, 1.2f, .5f), new Vector3(.08f, 2.4f, .08f), iron); }
            for (int q = 0; q < 3; q++) k.Glazing(new Vector3(-1.98f + q * 1.32f + .02f, .25f, -.65f), new Vector3(-1.98f + (q + 1) * 1.32f - .02f, 2.25f, -.65f)); k.At(1, true, () => { foreach (float y in new[] { .22f, 2.28f }) k.Box(new Vector3(0, y, -.65f), new Vector3(4, .05f, .05f), iron); for (int q = 1; q < 3; q++) k.Box(new Vector3(-2 + q * 1.33f, 1.25f, -.65f), new Vector3(.05f, 2, .04f), iron); k.Box(new Vector3(-1.95f, 1.3f, -.07f), new Vector3(.12f, 1.9f, 1.15f), iron); foreach (int s in new[] { -1, 1 }) { k.Box(new Vector3(-1.95f + s * .065f, 1.3f, -.07f), new Vector3(.01f, 1.7f, 1), Art.Uv(ad, true)); k.Box(new Vector3(-1.95f + s * .075f, 1.62f, -.07f), new Vector3(.01f, .62f, .74f), new Ink(0x2F6F73, Surf.Plain, .5f)); k.Box(new Vector3(-1.95f + s * .075f, .86f, -.07f), new Vector3(.01f, .1f, .74f), new Ink(0x3A3A3A, Surf.Plain, .5f)); } for (int q = 0; q < 3; q++) k.Box(new Vector3(.3f, .45f, -.28f - q * .13f), new Vector3(2.6f, .04f, .11f), MeshKit.Wood(0x9A6B44)); foreach (int s in new[] { -1, 1 }) k.Box(new Vector3(.3f + s * 1.1f, .22f, -.41f), new Vector3(.06f, .44f, .36f), iron); k.Tube(new Vector3(2.7f, 0, .7f), new Vector3(2.7f, 2.7f, .7f), .035f, .035f, iron, 8); k.Box(new Vector3(2.7f, 2.5f, .7f), new Vector3(.5f, .5f, .05f), frame); k.Box(new Vector3(2.7f, 1.5f, .7f), new Vector3(.34f, .5f, .05f), new Ink(0xEDE8DC, Surf.Plain, .5f)); }); d.Solid(0, 1.2f, -.65f, 4.2f, 2.4f, .12f);
        }
        /// <summary>Kiosque à journaux, comptoir vers la rue (+z).</summary>
        static void Kiosk(Draft d, MeshKit k, int seed)
        {
            int col = new[] { 0x2F6F73, 0xB8433A, 0x33475B }[seed / 2 % 3]; if (!k.Rich) { k.Box(Vector3.Up * 1.1f, new Vector3(2.4f, 2.2f, 1.4f), col); k.Loft(Vector3.Up * 2.2f, new Vector2(2.9f, 1.9f), new Vector2(2f, 1.2f), .4f, Vector2.Zero, 0xF1ECE0); k.Box(new Vector3(0, 1.4f, .72f), new Vector3(1.8f, .9f, .05f), 0xFFE0AA, true); d.Solid(0, 1.1f, 0, 2.4f, 2.2f, 1.4f); return; }
            k.Box(Vector3.Up * 1.1f, new Vector3(2.4f, 2.2f, 1.4f), new Ink(col, Surf.WoodPainted, .9f)); k.Loft(Vector3.Up * 2.2f, new Vector2(2.9f, 1.9f), new Vector2(2, 1.2f), .4f, Vector2.Zero, MeshKit.Metal(0xE4DFD0)); var s = new Side(new Vector3(0, 0, .7f), Vector3.Back); k.Pane(s, 0, 1.45f, .02f, 1.9f, .95f, col, 5, seed); d.Solid(0, 1.1f, 0, 2.4f, 2.2f, 1.4f);
            k.At(1, true, () => { k.Slab(s, 0, .93f, .14f, 2, .05f, .34f, MeshKit.Wood(0x9A6B44)); k.Awning(s, 0, 2.2f, 2.3f, .8f, col, 0xEFE9DB); var q = new Rng(seed + 5); for (int i = 0; i < 10; i++) k.Slab(s, -.85f + i % 5 * .42f, .28f + i / 5 * .36f, .04f, .34f, .3f, .03f, new Ink(q.Pick(new[] { 0xD9552B, 0xE0A030, 0xEDE8DC, 0x3F6F9A, 0xB8508A, 0x6A8F5A }), Surf.Plain, .5f)); foreach (int e in new[] { -1, 1 }) { var side = new Side(new Vector3(e * 1.2f, 0, 0), new Vector3(e, 0, 0)); k.Slab(side, 0, 1.3f, .02f, 1, 1.4f, .03f, Art.Uv(q.Pick(new[] { 0xFFC861, 0xBFEFE4, 0xFF9A7C }), true)); } });
        }
        /// <summary>Îlot des ronds-points : massif, palmiers, et une fontaine sur les plus grands.</summary>
        static void Isles(Draft d)
        {
            if (d.Net.Nodes[d.B.Id] is not { } l) return; var k = d.K; foreach (int id in l)
            {
                var z = d.Net.Plazas[id]; if (z.Isle == null || !d.Has(z.N.Pos)) continue; float ri = z.N.Ri; var r = new Rng(id * 13 + 7); Quarter(d, V3(z.N.Pos, 0)); k.Stand(V3(z.N.Pos, z.Y + .55f), Vector3.Back); if (ri > 9) { var stone = new Ink(0xCFC8B8, Surf.Stone, 1); k.Tube(Vector3.Down * .3f, Vector3.Up * .55f, 3.4f, 3.5f, stone, 18); k.Tube(Vector3.Up * .5f, Vector3.Up * .62f, 3.1f, 3.1f, new Ink(0x3F8F9C, Surf.Plain, .06f), 18); k.Tube(Vector3.Up * .4f, Vector3.Up * 2.2f, .5f, .35f, stone, 10); k.Tube(Vector3.Up * 2.1f, Vector3.Up * 2.35f, .5f, 1.5f, stone, 14); k.Tube(Vector3.Up * 2.3f, Vector3.Up * 3.4f, .22f, .16f, stone, 10); k.Tube(Vector3.Up * 3.3f, Vector3.Up * 3.5f, .3f, .8f, stone, 12); d.Solid(0, .8f, 0, 6, 1.8f, 6); } else { k.Tree(Vector3.Zero, true, r); d.Solid(0, 1.5f, 0, .5f, 3, .5f); }
                int n = Mathf.Max(5, (int)(ri * 1.1f)); for (int i = 0; i < n; i++) { float g = i * Mathf.Tau / n; var o = new Vector3(Mathf.Cos(g), 0, Mathf.Sin(g)); if (i % 3 == 0 && ri > 6) k.Tree(o * ri * .62f - Vector3.Up * .12f, true, r); else k.At(1, true, () => { if (i % 2 == 0) k.Flowers(o * ri * .6f + Vector3.Up * .12f, new Vector3(.8f, .45f, .8f), r.Pick(new[] { 0xD9552B, 0xB8508A, 0xE0A030 })); else k.Bush(o * ri * .6f + Vector3.Up * .15f, new Vector3(.8f, .55f, .8f), 0x4C7F3C); }); } k.Rest();
            }
        }

        // ---- Feux ---------------------------------------------------------------------------
        // Un poteau par branche, à droite de qui arrive. Quatre états partagés : rouge, orange, vert, et la version à potence des grands axes.
        readonly ArrayMesh[] signalMeshes = new ArrayMesh[6]; readonly List<(Junction n, int arm, Transform3D at, bool mast)> posts = new(); readonly List<MeshInstance3D> signals = new(); readonly List<int> lit = new(); P2 signalsFor = new(1e9f, 0);
        void BuildSignals()
        {
            signals.Clear(); posts.Clear(); lit.Clear(); signalsFor = new P2(1e9f, 0); for (int m = 0; m < 2; m++) for (int s = 0; s < 3; s++) { var k = Kit(); k.Grove = null; Signal(k, s, m == 1); signalMeshes[m * 3 + s] = k.Build(); }
            foreach (var n in Map.Nodes) if (n.Kind == NodeKind.Lights) for (int i = 0; i < n.Arms.Length; i++) { var a = n.Arms[i]; var b = fine.Ribbons[a.R.Id]; float s = a.Station(a.Trim + Routes.StopLine(n, a.R) + .2f); var p = b.Side(s, (a.Fwd ? -1 : 1) * (a.R.Half + .5f)); var dir = a.R.Along(s) * (a.Fwd ? 1 : -1); posts.Add((n, i, new Transform3D(Turn(default, V3(dir, 0)), new Vector3(p.X, p.Y, -p.Z)), a.R.Class >= RoadClass.Avenue)); }
            for (int i = 0; i < 40; i++) { var g = new MeshInstance3D { Visible = false, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off, VisibilityRangeEnd = 260 }; AddChild(g); signals.Add(g); lit.Add(-1); }
        }
        readonly List<int> shown = new();
        void UpdateSignals(P2 p, double t)
        {
            if (P2.Distance(p, signalsFor) > 20) { signalsFor = p; shown.Clear(); shown.AddRange(Enumerable.Range(0, posts.Count).Where(i => P2.Distance(posts[i].n.Pos, p) < 250).OrderBy(i => P2.Distance(posts[i].n.Pos, p)).Take(signals.Count)); for (int i = 0; i < signals.Count; i++) { signals[i].Visible = i < shown.Count; lit[i] = -1; if (i < shown.Count) signals[i].Transform = posts[shown[i]].at; } }
            for (int i = 0; i < shown.Count; i++) { var q = posts[shown[i]]; int s = Routes.Light(q.n, q.arm, t) + (q.mast ? 3 : 0); if (lit[i] != s) { lit[i] = s; signals[i].Mesh = signalMeshes[s]; } }
        }
        /// <summary>Feu tourné vers +z (vers les voitures qui arrivent) ; état 0 rouge, 1 orange, 2 vert.</summary>
        static void Signal(MeshKit k, int state, bool mast)
        {
            int[] on = { 0xFF3B2F, 0xFFB020, 0x30E070 }, off = { 0x3A1512, 0x3A2A10, 0x10301C }; const float Arm = -5.4f; // vers la chaussée : à gauche de qui regarde +z
            if (!k.Rich)
            {
                k.Tube(Vector3.Zero, Vector3.Up * 4, .08f, .08f, 0x2D3338, 5); void Head0(Vector3 p) { k.Box(p + Vector3.Up * .3f, new Vector3(.4f, 1, .4f), 0x20262A); k.Ball(p + new Vector3(0, .55f - (2 - (2 - state)) * .25f, .2f), Vector3.One * .15f, on[state], 6, true); } Head0(Vector3.Up * 4); if (mast) { k.Tube(new Vector3(0, 4, 0), new Vector3(0, 6, 0), .1f, .08f, 0x2D3338, 5); k.Tube(new Vector3(0, 5.9f, 0), new Vector3(Arm, 6.1f, 0), .07f, .05f, 0x2D3338, 5); Head0(new Vector3(Arm, 5.4f, 0)); } return;
            }
            var pole = MeshKit.Metal(0x2D3338, 1.1f); var box = MeshKit.Metal(0x20262A, 1.2f); void Head(Vector3 c)
            {
                k.Box(c, new Vector3(.36f, 1.06f, .3f), box); var n = Vector3.Back; for (int i = 0; i < 3; i++)
                {
                    var o = c + n * .15f + Vector3.Up * (.33f - i * .33f); bool lit = i == state; k.Tube(o, o + n * .025f, .125f, .115f, lit ? new Ink(on[i], Surf.Plain, .4f, 0, true) : new Ink(off[i], Surf.Plain, .25f), 18); var side = new Vector3(-1, 0, 0);
                    for (int q = 0; q < 7; q++) { float g0 = q * Mathf.Pi / 7, g1 = (q + 1) * Mathf.Pi / 7; Vector3 A(float g, float r) => o + side * Mathf.Cos(g) * r + Vector3.Up * Mathf.Sin(g) * r; Vector3 u0 = A(g0, .14f), u1 = A(g1, .14f), e0 = u0 + n * .2f, e1 = u1 + n * .2f; k.Quad(u0, u1, e1, e0, box); k.Quad(e0, e1, u1, u0, box); }
                }
            }
            k.Tube(Vector3.Zero, Vector3.Up * .22f, .15f, .13f, pole, 14); k.Tube(Vector3.Up * .22f, Vector3.Up * (mast ? 6.1f : 3.7f), .09f, .07f, pole, 12); Head(new Vector3(0, 3.1f, .2f)); if (mast) { k.Tube(new Vector3(0, 5.95f, 0), new Vector3(Arm, 6.25f, 0), .075f, .05f, pole, 10); Head(new Vector3(Arm + .3f, 5.65f, .12f)); Head(new Vector3(Arm * .5f, 5.5f, .12f)); }
            bool walk = state == 0; var w = new Vector3(-.13f, 2.2f, -.2f); k.Box(w, new Vector3(.26f, .5f, .26f), box); foreach (var n in new[] { Vector3.Right, Vector3.Left }) { var s = new Side(w + n * .13f, n); k.Slab(s, 0, .1f, .005f, .17f, .17f, .012f, new Ink(walk ? 0x3A1512 : 0xFF3B2F, Surf.Plain, .4f, 0, !walk)); k.Slab(s, 0, -.12f, .005f, .17f, .17f, .012f, new Ink(walk ? 0x30E070 : 0x10301C, Surf.Plain, .4f, 0, walk)); } k.Box(new Vector3(0, 1.1f, -.1f), new Vector3(.12f, .2f, .12f), MeshKit.Metal(0xE0A030));
        }
    }
}
