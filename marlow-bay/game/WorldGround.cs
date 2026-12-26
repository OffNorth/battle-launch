using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Sol du monde : terrain triangulé entre les rues, chaussées courbes, trottoirs, carrefours, rivière.</summary>
    public sealed partial class World3D
    {
        /// <summary>Carreau en préparation. Rempli hors du fil principal, puis posé dans la scène en une fois.</summary>
        sealed class Draft
        {
            /// <summary>Décor qui porte ombre ; sols, sans ombre portée.</summary>
            public Block B; public MeshKit K, G; public Net Net; public readonly List<(Vector3 c, Vector3 s, Basis b)> Boxes = new(); public readonly List<Vector3> Faces = new(); public readonly List<(string text, Vector3 at, Vector3 dir, float width, bool dark)> Signs = new(); public Rng R;
            float x0, z0, x1, z1; readonly List<MeshKit.Pin> a = new(), b = new();
            public Draft(Block t, Net net, float half = City.Size * .5f) { B = t; Net = net; float h = half; x0 = t.Center.X - h; x1 = t.Center.X + h; z0 = t.Center.Z - h; z1 = t.Center.Z + h; }
            public bool Has(Vector3 p) => p.X >= x0 && p.X < x1 && p.Z >= z0 && p.Z < z1;
            public bool Has(P2 p) => p.X >= x0 && p.X < x1 && p.Z >= z0 && p.Z < z1;
            public float Away(P2 p) => Mathf.Max(Mathf.Max(x0 - p.X, p.X - x1), Mathf.Max(z0 - p.Z, p.Z - z1));
            /// <summary>Volume solide dans le repère courant de l'assembleur.</summary>
            public void Solid(float cx, float cy, float cz, float sx, float sy, float sz) => Boxes.Add((K.M * new Vector3(cx, cy, cz) + K.O, new Vector3(sx, sy, sz), K.M));

            /// <summary>Découpe un polygone au bord du carreau. Rend faux s'il est entièrement dehors ; `whole` : rien n'a été coupé.</summary>
            public bool Clip(List<MeshKit.Pin> c, out bool whole)
            {
                whole = true; bool l = true, r = true, d = true, u = true; foreach (var q in c) { if (q.P.X >= x0) l = false; else whole = false; if (q.P.X <= x1) r = false; else whole = false; if (q.P.Z >= z0) d = false; else whole = false; if (q.P.Z <= z1) u = false; else whole = false; } if (l || r || d || u) return false; if (whole) return true;
                for (int e = 0; e < 4 && c.Count > 0; e++)
                {
                    b.Clear(); float In(Vector3 p) => e == 0 ? p.X - x0 : e == 1 ? x1 - p.X : e == 2 ? p.Z - z0 : z1 - p.Z; for (int i = 0; i < c.Count; i++) { var p = c[i]; var q = c[(i + 1) % c.Count]; float s = In(p.P), t = In(q.P); if (s >= 0) b.Add(p); if (s > 0 != t > 0 && s != 0 && t != 0) { var m = MeshKit.Pin.Mix(p, q, s / (s - t)); if (e == 0) m.P.X = x0; else if (e == 1) m.P.X = x1; else if (e == 2) m.P.Z = z0; else m.P.Z = z1; b.Add(m); } }
                    c.Clear(); c.AddRange(b);
                }
                return c.Count > 2;
            }
            bool Rim(Vector3 p, Vector3 q) => p.X == x0 && q.X == x0 || p.X == x1 && q.X == x1 || p.Z == z0 && q.Z == z0 || p.Z == z1 && q.Z == z1;
            /// <summary>Surface de sol, coupée au bord du carreau, avec un petit rideau vertical qui masque l'écart avec un voisin moins fin.</summary>
            public void Sheet(Ink s, MeshKit.Pin p, MeshKit.Pin q, MeshKit.Pin r, MeshKit.Pin? t = null, bool flat = true, bool hit = true, bool far = true, MeshKit into = null)
            {
                a.Clear(); a.Add(p); a.Add(q); a.Add(r); if (t is { } v) a.Add(v); if (!Clip(a, out bool whole)) return; var k = into ?? G; k.Poly(s, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(a), flat, far);
                if (hit) for (int i = 1; i + 1 < a.Count; i++) { Faces.Add(a[0].P); Faces.Add(a[i].P); Faces.Add(a[i + 1].P); } if (!whole && flat) Curtain(i => (a[i].P, a[i].Rgb), a.Count, s);
            }
            void Curtain(Func<int, (Vector3 p, int rgb)> at, int n, Ink s) { float drop = Net.Fine ? 1 : 3; for (int i = 0; i < n; i++) { var (p, c) = at(i); var (q, d) = at((i + 1) % n); if (!Rim(p, q) || p.DistanceTo(q) < .01f) continue; var o = Vector3.Down * drop; var nor = (q - p).Cross(Vector3.Up).Normalized(); if (nor.Dot((p + q) * .5f - new Vector3(B.Center.X, 0, B.Center.Z)) < 0) nor = -nor; Wall(s, p, q, p.Y - drop, q.Y - drop, nor, c, d); } }
            /// <summary>Mur vertical entre une ligne haute et des hauteurs basses, tourné vers `nor`.</summary>
            public void Wall(Ink s, Vector3 p, Vector3 q, float yp, float yq, Vector3 nor, int c, int d, bool hit = false)
            {
                Span<MeshKit.Pin> w = stackalloc MeshKit.Pin[4] { new(p, nor, c), new(q, nor, d), new(new Vector3(q.X, yq, q.Z), nor, d), new(new Vector3(p.X, yp, p.Z), nor, c) }; if ((w[1].P - w[0].P).Cross(w[2].P - w[0].P).Dot(nor) < 0) (w[1], w[3]) = (w[3], w[1]); G.Poly(s, w, false); if (hit) { Faces.Add(w[0].P); Faces.Add(w[1].P); Faces.Add(w[2].P); Faces.Add(w[0].P); Faces.Add(w[2].P); Faces.Add(w[3].P); }
            }
        }

        static Vector3 V3(P2 p, float y) => new(p.X, y, p.Z); static P2 Flat2(Vector3 v) => new(v.X, v.Z);
        /// <summary>Quartiers au sol dallé ou bétonné autour des bâtiments.</summary>
        static Surf Paving(District d) => d switch { District.Downtown or District.Shopping or District.Nightlife or District.Halo => Surf.Slabs, District.OldTown => Surf.Cobbles, District.Port or District.Industrial or District.Brick => Surf.Concrete, _ => Surf.Plain };
        static bool Paved(District d) => Paving(d) != Surf.Plain;

        // ---- Terrain ----------------------------------------------------------------------
        void Ground(Draft d)
        {
            bool fine = d.Net.Fine; var b = d.B; float margin = fine ? 42 : 80, g = fine ? 10 : 34; var w = new Weave(b.Center, 420); var cuts = new List<(int, int)>(); var lots = City.Close(b);
            for (int dj = -1; dj <= 1; dj++) for (int di = -1; di <= 1; di++) { int i = b.I + di, j = b.J + dj; if (i < 0 || j < 0 || i >= City.BlocksX || j >= City.BlocksZ || d.Net.Cuts[i + j * City.BlocksX] is not { } l) continue; foreach (var (p, q) in l) if (d.Away(Flat2(p)) < margin || d.Away(Flat2(q)) < margin) cuts.Add((w.Add(Flat2(p), p.Y), w.Add(Flat2(q), q.Y))); }
            void Try(P2 p, float clear) { float y = City.Bed(p, out var k); if (Map.Touge.Has(p, 20)) y -= Mathf.SmoothStep(3.4f, 1.2f, Math.Min(Map.MinamiEdge(p), UpperLot(p) + 1)) * .1f; /* le bitume est dessiné par-dessus */ if (k.Zone == Zone.Ground && k.Edge > clear) w.Add(p, y); }
            // Terrasses des bâtiments : contour plat, puis pied du talus.
            if (fine) foreach (var l in lots)
                {
                    if (l.Kind == LotKind.Beach || d.Away(l.Center) > margin + 40) continue; for (int ring = 0; ring < 2; ring++) { float e = City.DoorStep - .05f + ring * 3.2f, x = l.W * .5f + l.Flank + e, z0 = -l.D * .5f - l.Yard - e, z1 = l.D * .5f + e; int nx = Math.Max(1, (int)(x * 2 / 8)), nz = Math.Max(1, (int)((z1 - z0) / 8)); for (int i = 0; i <= nx; i++) { float q = Mathf.Lerp(-x, x, (float)i / nx); Try(l.At(q, z0), .9f); Try(l.At(q, z1), .9f); } for (int i = 1; i < nz; i++) { float q = Mathf.Lerp(z0, z1, (float)i / nz); Try(l.At(-x, q), .9f); Try(l.At(x, q), .9f); } }
                }
            // Semis régulier, à peine décalé, plus lâche au fond de la mer.
            int i0 = Mathf.FloorToInt((b.Center.X - City.Size * .5f - margin) / g), i1 = Mathf.CeilToInt((b.Center.X + City.Size * .5f + margin) / g), j0 = Mathf.FloorToInt((b.Center.Z - City.Size * .5f - margin) / g), j1 = Mathf.CeilToInt((b.Center.Z + City.Size * .5f + margin) / g);
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) { uint h = (uint)(i * 73856093 ^ j * 19349663); h = (h ^ h >> 13) * 1274126177u; var p = new P2((i + .5f + ((h & 255) / 255f - .5f) * .5f) * g, (j + .5f + ((h >> 8 & 255) / 255f - .5f) * .5f) * g); if ((i % 3 != 0 || j % 3 != 0) && Map.Relief(p) < -5.5f) continue; if (fine) { bool on = false; foreach (var l in lots) { var q = l.Local(p); if (l.Kind != LotKind.Beach && Math.Abs(q.X) < l.W * .5f + l.Flank + 1 && q.Z < l.D * .5f + 1 && q.Z > -l.D * .5f - l.Yard - 1) { on = true; break; } } if (on) continue; } Try(p, fine ? 2.4f : 4.6f); }
            // Circuit de montagne : semis serré sous la piste, pour que le sol suive le bitume au plus près.
            if (Map.Touge.Has(b.Center, 110)) { float e = fine ? 3 : 9, wide = fine ? 15 : 26; int u0 = Mathf.FloorToInt((b.Center.X - 60 - margin * .4f) / e), u1 = Mathf.CeilToInt((b.Center.X + 60 + margin * .4f) / e), v0 = Mathf.FloorToInt((b.Center.Z - 60 - margin * .4f) / e), v1 = Mathf.CeilToInt((b.Center.Z + 60 + margin * .4f) / e); for (int j = v0; j <= v1; j++) for (int i = u0; i <= u1; i++) { var p = new P2((i + (j & 1) * .5f) * e, j * e); if (Map.MinamiEdge(p) < wide) Try(p, fine ? 1.4f : 4); } }
            w.Fix(cuts); int n = w.P.Count; var nor = new Vector3[n]; var tris = new List<(int a, int b, int c)>();
            foreach (var t in w.Triangles()) { Vector3 p = V3(w.P[t.a], w.Y[t.a]), q = V3(w.P[t.b], w.Y[t.b]), r = V3(w.P[t.c], w.Y[t.c]); var u = (r - p).Cross(q - p); if (u.Y < 0) u = -u; nor[t.a] += u; nor[t.b] += u; nor[t.c] += u; float lo = Math.Min(p.X, Math.Min(q.X, r.X)), hi = Math.Max(p.X, Math.Max(q.X, r.X)), dn = Math.Min(p.Z, Math.Min(q.Z, r.Z)), up = Math.Max(p.Z, Math.Max(q.Z, r.Z)), s = City.Size * .5f; if (hi <= b.Center.X - s || lo >= b.Center.X + s || up <= b.Center.Z - s || dn >= b.Center.Z + s) continue; tris.Add(t); }
            for (int i = 0; i < n; i++) nor[i] = nor[i].Normalized(); var soil = new Color[n]; var known = new bool[n]; var place = new Dictionary<int, int>(); var c3 = new List<MeshKit.Pin>();
            foreach (var t in tris)
            {
                var m = (w.P[t.a] + w.P[t.b] + w.P[t.c]) * (1 / 3f); var k = Map.Bed(m); if (k.Zone != Zone.Ground && (fine || !Sliver(d.Net, k, m))) continue; var dis = City.DistrictAt(m); var pave = Paving(dis); int layer = pave == Surf.Plain ? 0 : (int)pave, kind = layer + 32 * (dis == District.Countryside ? 1 : 0); int ia = t.a, ib = t.c, ic = t.b; // sens horaire vu du dessus
                Color W(int i) { if (known[i]) return soil[i]; known[i] = true; return soil[i] = Soil(w.P[i], w.Y[i], nor[i], lots); } Vector3 pa = V3(w.P[ia], w.Y[ia]), pb = V3(w.P[ib], w.Y[ib]), pc = V3(w.P[ic], w.Y[ic]); bool inside = d.Away(w.P[ia]) <= 0 && d.Away(w.P[ib]) <= 0 && d.Away(w.P[ic]) <= 0;
                if (!d.G.Rich) { var mid = (W(ia) + W(ib) + W(ic)) * (1 / 3f); int tone = mid.R > .5f ? 0x9A8E78 : mid.G > .5f ? 0xC8B386 : mid.B > .5f ? 0xB59B6E : mid.A > .5f && layer > 0 ? PlateColor(dis) : dis == District.Countryside ? new[] { 0x6E9150, 0x688A4B, 0x749757 }[(ia + ib + ic) % 3] : Paved(dis) ? 0x6B8C52 : PlateColor(dis); d.Sheet(Art.Uv(tone), new(pa, nor[ia], tone), new(pb, nor[ib], tone), new(pc, nor[ic], tone)); continue; }
                Color Mask(Color c) { if (layer == 0) c.A = 0; return c; }
                if (inside)
                {
                    int Q(int i, Vector3 p) { int key = i * 64 + kind; if (!place.TryGetValue(key, out int id)) place[key] = id = d.G.Soil(p, nor[i], Mask(W(i)), kind); return id; } d.G.Soil(Q(ia, pa), Q(ib, pb), Q(ic, pc)); if (fine) { d.Faces.Add(pa); d.Faces.Add(pb); d.Faces.Add(pc); } continue;
                }
                c3.Clear(); c3.Add(new(pa, nor[ia], 0)); c3.Add(new(pb, nor[ib], 0)); c3.Add(new(pc, nor[ic], 0)); if (!d.Clip(c3, out _)) continue; var id0 = new int[c3.Count]; Color ca = Mask(W(ia)), cb = Mask(W(ib)), cc = Mask(W(ic)); float area = (pb.X - pa.X) * (pc.Z - pa.Z) - (pc.X - pa.X) * (pb.Z - pa.Z);
                Color Bary(Vector3 p) { float u = ((pb.X - p.X) * (pc.Z - p.Z) - (pc.X - p.X) * (pb.Z - p.Z)) / area, v = ((pc.X - p.X) * (pa.Z - p.Z) - (pa.X - p.X) * (pc.Z - p.Z)) / area; return ca * u + cb * v + cc * (1 - u - v); }
                for (int i = 0; i < id0.Length; i++) id0[i] = d.G.Soil(c3[i].P, c3[i].N.Normalized(), Bary(c3[i].P), kind); for (int i = 1; i + 1 < id0.Length; i++) { d.G.Soil(id0[0], id0[i], id0[i + 1]); if (fine) { d.Faces.Add(c3[0].P); d.Faces.Add(c3[i].P); d.Faces.Add(c3[i + 1].P); } }
                float drop = fine ? 1 : 3; for (int i = 0; i < c3.Count; i++) { var p = c3[i]; var q = c3[(i + 1) % c3.Count]; if (!OnRim(d, p.P, q.P)) continue; int e0 = d.G.Soil(p.P + Vector3.Down * drop, p.N, Bary(p.P), kind), e1 = d.G.Soil(q.P + Vector3.Down * drop, q.N, Bary(q.P), kind); int f = id0[i], h = id0[(i + 1) % id0.Length]; d.G.Soil(h, f, e0); d.G.Soil(h, e0, e1); }
            }
        }
        static bool OnRim(Draft d, Vector3 p, Vector3 q) { float s = City.Size * .5f, l = d.B.Center.X - s, r = d.B.Center.X + s, b = d.B.Center.Z - s, t = d.B.Center.Z + s; return p.X == l && q.X == l || p.X == r && q.X == r || p.Z == b && q.Z == b || p.Z == t && q.Z == t; }
        /// <summary>De loin, les bords de route sont simplifiés : un triangle de terrain peut mordre un peu dessus.</summary>
        static bool Sliver(Net net, Spot k, P2 p) { if (k.Zone != Zone.Walk) return false; if (k.Road != null) return k.Road.Half + k.Road.Walk - Math.Abs(k.D) < .7f; if (k.Node == null || net.Plazas[k.Node.Id] is not { } z) return false; float best = 99; foreach (var (_, back, _) in z.Corner) for (int i = 0; i + 1 < back.Length; i++) { var a = Flat2(back[i]); var e = Flat2(back[i + 1]) - a; var w = p - a; float u = Math.Clamp((w.X * e.X + w.Z * e.Z) / Math.Max(1e-4f, e.X * e.X + e.Z * e.Z), 0, 1); best = Math.Min(best, (w - e * u).Length); } return best < .7f; }

        /// <summary>Nature du sol en un point : parts de roche, sable, terre et dallage ; le reste est de l'herbe.</summary>
        Color Soil(P2 p, float y, Vector3 n, IReadOnlyList<Lot> lots)
        {
            float slope = 1 - n.Y, water = Map.WaterLevel(p), dry = y - water, rock = Mathf.SmoothStep(.07f, .2f, slope) * Mathf.SmoothStep(4, 14, y), sand = 0, dirt = 0, pave = 0; double shore = Map.Shore(p.X, p.Z); if (y > 60) rock = Mathf.Max(rock, Mathf.SmoothStep(60, 100, y) * .6f);
            if (shore < 95) { bool beach = City.OnBeach(p) || shore < 0; sand = beach ? Mathf.SmoothStep(88, 62, (float)shore) : Mathf.SmoothStep(2.6f, 1.2f, dry); rock = Mathf.Max(rock, Mathf.SmoothStep(.07f, .16f, slope) * (y > -3 ? 1 : 0)); }
            if (dry < 1) { float wet = Mathf.SmoothStep(.75f, .1f, dry); if (shore > 95) { sand = Mathf.Max(sand, wet * .75f); dirt = wet * .25f; } }
            var k = Map.Bed(p); if (k.Edge < 4.9f) pave = 1; foreach (var l in lots) { var q = l.Local(p); float x = Math.Max(0, Math.Abs(q.X) - l.W * .5f), z = Math.Max(0, Math.Abs(q.Z) - l.D * .5f), e = Mathf.Sqrt(x * x + z * z); if (l.Kind == LotKind.Park) { if (e < 1) pave = 0; continue; } pave = Mathf.Max(pave, Mathf.SmoothStep(9, 5, e)); if (l.Kind is LotKind.Farm) dirt = Mathf.Max(dirt, Mathf.SmoothStep(7, 1, e) * .7f); }
            if (Map.Touge.Has(p, 40)) { float e = Map.MinamiEdge(p); rock *= Mathf.SmoothStep(1, 9, e); dirt = Mathf.Max(dirt, Mathf.SmoothStep(5, 1, e) * .55f); }
            rock *= 1 - pave * .9f; sand *= 1 - rock; dirt *= 1 - rock - sand; pave *= Mathf.Max(0, 1 - rock - sand - dirt); return new Color(rock, sand, dirt, pave);
        }

        // ---- Rues --------------------------------------------------------------------------
        static Ink Tarmac(Road r, out int soot)
        {
            soot = 0x141312; if (r.Tar) return K(0x45484C); if (r.Raw) { soot = 0x5E4C36; return K(0xA68C62); } if (r.Class == RoadClass.Track) { soot = 0x5E4C36; return K(0xB59B6E); } if (r.Class >= RoadClass.Ramp) return K(0x34383C); if (r.Class == RoadClass.Lane || r.Class == RoadClass.Street && City.DistrictAt(r.At(r.Length * .5f)) == District.OldTown) { soot = 0x33291F; return new Ink(0x8A7B6A, Surf.Cobbles, 1); } return K(0x3E4246);
        }
        /// <summary>Salissure à une distance donnée de l'axe : caniveaux sales, traces de roulement, ligne d'huile.</summary>
        static float Dirt(Road r, float d)
        {
            d = Math.Abs(d); float h = r.Half; if (r.Class == RoadClass.Track && !r.Tar) return d > h - .1f ? .1f : Math.Abs(d - 1.6f) < .1f ? .5f : .15f; if (d > h - .05f) return .6f; if (d > h - .5f) return .2f; for (int k = 0; k < r.Lanes; k++) { float e = Math.Abs(d - r.Lane(k)); if (e < .1f) return .1f; if (Math.Abs(e - .82f) < .1f) return .26f; } return r.OneWay && d > .7f && d < 1 ? .26f : .06f;
        }
        void Streets(Draft d)
        {
            var net = d.Net; int tile = d.B.Id; bool fine = net.Fine; var slab = K(0xA8A498); var kerb = new Ink(0xB9B5AA, Surf.Concrete, 1); var wall = new Ink(0x9A958A, Surf.Concrete, 1.1f); if (net.Roads[tile] != null) foreach (var (id, i) in net.Roads[tile])
                {
                    var b = net.Ribbons[id]; var r = b.R; var ink = Tarmac(r, out int soot); var na = b.Up[i]; var nb = b.Up[i + 1]; var va = b.V[i]; var vb = b.V[i + 1]; int m = b.D.Length; bool ramp = r.Class == RoadClass.Ramp, hidden = false; int C(int k) => fine ? Art.Mix(ink.Rgb, soot, Dirt(r, b.D[k])) : Art.Mix(ink.Rgb, soot, .14f);
                    if (ramp) hidden = Net.On(Map.Motorway, va[0], 0) && Net.On(Map.Motorway, va[^1], 0) && Net.On(Map.Motorway, vb[0], 0) && Net.On(Map.Motorway, vb[^1], 0); var into = b.Deck[i] ? d.K : d.G;
                    if (!hidden) { for (int k = 0; k + 1 < m; k++) d.Sheet(ink, new(va[k], na, C(k)), new(vb[k], nb, C(k)), new(vb[k + 1], nb, C(k + 1)), new(va[k + 1], na, C(k + 1)), true, false, true, into); if (fine) { int h = m / 2; Hit(d, va[0], vb[0], vb[h], va[h]); Hit(d, va[h], vb[h], vb[^1], va[^1]); } }
                    for (int q = 0; q < 2; q++)
                    {
                        Vector3 ea = q == 0 ? va[0] : va[^1], eb = q == 0 ? vb[0] : vb[^1], ba = b.Back[i][q], bb = b.Back[i + 1][q]; var o = ((ba - ea) with { Y = 0 }).Normalized();
                        // L'accotement d'une voie rapide s'efface là où une bretelle s'y raccorde.
                        if (r.Class >= RoadClass.Ramp) { var mid = (ea + eb + ba + bb) * .25f; var at = Map.Look(Flat2(mid), mid.Y); if (at.Zone == Zone.Road && at.Road != r) continue; }
                        Verge(d, r.Paved, ea, eb, ba, bb, na, nb, slab, kerb, r.Class == RoadClass.Track ? 0x6E9151 : 0x85837B, into, r.Name == "" ? 0 : 1);
                        if (b.Deck[i]) { const float T = 1.05f; if (d.Has((ba + bb) * .5f)) { d.Wall(wall, ba, bb, ba.Y - T, bb.Y - T, o, wall.Rgb, wall.Rgb); } }
                        else { float fa = b.Foot[i][q], fb = b.Foot[i + 1][q]; if ((ba.Y - fa > .05f || bb.Y - fb > .05f) && d.Has((ba + bb) * .5f)) d.Wall(wall, ba, bb, Math.Min(ba.Y, fa) - .6f, Math.Min(bb.Y, fb) - .6f, o, wall.Rgb, wall.Rgb, fine); }
                    }
                    if (b.Deck[i]) { const float T = 1.05f; var dn = Vector3.Down; Vector3 L(Vector3 p) => p + dn * T; d.Sheet(wall, new(L(b.Back[i][1]), dn, 0x7E7A70), new(L(b.Back[i + 1][1]), dn, 0x7E7A70), new(L(b.Back[i + 1][0]), dn, 0x7E7A70), new(L(b.Back[i][0]), dn, 0x7E7A70), false, false); }
                    // Culée : mur entre la fin du remblai et le premier appui du tablier.
                    for (int e = 0; e < 2; e++) { int at = i + e; if (!b.Deck[i] || at == 0 || at >= b.S.Length - 1 || b.Deck[e == 0 ? i - 1 : i + 1]) continue; Vector3 l = b.Back[at][0], u = b.Back[at][1]; if (!d.Has((l + u) * .5f)) continue; l.Y -= .35f; u.Y -= .35f; /* sous la chaussée : à fleur, l'arête arrêterait les roues */ var f = V3(r.Along(b.S[at]), 0) * (e == 0 ? 1 : -1); d.Wall(wall, l, u, Math.Min(l.Y, b.Foot[at][0]) - 1.5f, Math.Min(u.Y, b.Foot[at][1]) - 1.5f, f, wall.Rgb, wall.Rgb, fine); }
                }
            if (net.Nodes[tile] != null) foreach (int id in net.Nodes[tile])
                {
                    var z = net.Plazas[id]; var big = z.N.Arms[0].R; foreach (var a in z.N.Arms) if (a.R.Class > big.Class && a.R.Class < RoadClass.Ramp) big = a.R; bool paved = Array.Exists(z.N.Arms, a => a.R.Paved); var ink = Tarmac(big, out int soot); int tone = Art.Mix(ink.Rgb, soot, .13f); var nor = Vector3.Up; var v = z.V; if (z.N.Arms.Length > 0) { var acc = Vector3.Zero; for (int t = 0; t < z.T.Length; t += 3) { var c = (v[z.T[t + 2]] - v[z.T[t]]).Cross(v[z.T[t + 1]] - v[z.T[t]]); acc += c.Y < 0 ? -c : c; } nor = acc.Normalized(); }
                    for (int t = 0; t < z.T.Length; t += 3) d.Sheet(ink, new(v[z.T[t]], nor, tone), new(v[z.T[t + 2]], nor, tone), new(v[z.T[t + 1]], nor, tone), null, true, fine);
                    foreach (var (ke, ba, fo) in z.Corner) for (int q = 0; q + 1 < ke.Length; q++) { Verge(d, paved, ke[q], ke[q + 1], ba[q], ba[q + 1], nor, nor, slab, kerb, 0x6E9151, d.G, 1); if ((ba[q].Y - fo[q] > .05f || ba[q + 1].Y - fo[q + 1] > .05f) && d.Has((ba[q] + ba[q + 1]) * .5f)) d.Wall(wall, ba[q], ba[q + 1], Math.Min(ba[q].Y, fo[q]) - .6f, Math.Min(ba[q + 1].Y, fo[q + 1]) - .6f, ((ba[q] - ke[q]) with { Y = 0 }).Normalized(), wall.Rgb, wall.Rgb, fine); }
                    if (z.Isle != null) for (int q = 0; q < z.Isle.Length; q++) { Vector3 a = z.Isle[q], c = z.Isle[(q + 1) % z.Isle.Length], m = V3(z.N.Pos, z.Y); Vector3 In(Vector3 p, float k, float up) => p.Lerp(m, k) with { Y = Mathf.Lerp(p.Y, m.Y, k) + up }; var up = Vector3.Up * .18f; var out3 = ((a + c) * .5f - m) with { Y = 0 }; if (d.Has((a + c) * .5f)) d.Wall(kerb, a + up, c + up, a.Y, c.Y, out3.Normalized(), kerb.Rgb, kerb.Rgb, fine); float w = .35f / z.N.Ri; d.Sheet(kerb, new(a + up, nor, kerb.Rgb), new(In(a, w, .18f), nor, kerb.Rgb), new(In(c, w, .18f), nor, kerb.Rgb), new(c + up, nor, kerb.Rgb), true, fine); var lawn = K(0x608A46); d.Sheet(lawn, new(In(a, w, .16f), nor, lawn.Rgb), new(In(a, .55f, .5f), nor, lawn.Rgb), new(In(c, .55f, .5f), nor, lawn.Rgb), new(In(c, w, .16f), nor, lawn.Rgb), true, fine); d.Sheet(lawn, new(In(a, .55f, .5f), nor, lawn.Rgb), new(m + Vector3.Up * .6f, nor, lawn.Rgb), new(In(c, .55f, .5f), nor, lawn.Rgb), null, true, fine); }
                }
            Riverbed(d);
        }
        static void Hit(Draft d, Vector3 a, Vector3 b, Vector3 c, Vector3 e) { if (!d.Has((a + b + c + e) * .25f)) return; d.Faces.Add(a); d.Faces.Add(b); d.Faces.Add(c); d.Faces.Add(a); d.Faces.Add(c); d.Faces.Add(e); }
        /// <summary>Trottoir (bordure de pierre chanfreinée puis dalles) ou simple accotement.</summary>
        static void Verge(Draft d, bool paved, Vector3 ea, Vector3 eb, Vector3 ba, Vector3 bb, Vector3 na, Vector3 nb, Ink slab, Ink kerb, int soft, MeshKit into, int seed)
        {
            bool fine = d.Net.Fine; void Up4(Ink s, Vector3 p, Vector3 q, Vector3 r, Vector3 t, int c, int e, bool far = true) { if ((q - p).Cross(r - p).Y >= 0) d.Sheet(s, new(p, na, c), new(q, nb, c), new(r, nb, e), new(t, na, e), true, false, far, into); else d.Sheet(s, new(p, na, c), new(t, na, e), new(r, nb, e), new(q, nb, c), true, false, far, into); }
            if (!paved) { var s = K(soft); Up4(s, ea, eb, bb, ba, s.Rgb, s.Rgb); if (fine) Hit(d, ea, eb, bb, ba); return; }
            Vector3 ta = ea with { Y = ea.Y + Map.Curb }, tb = eb with { Y = eb.Y + Map.Curb }; if (!fine) { Up4(slab, ta, tb, bb, ba, slab.Rgb, slab.Rgb); return; }
            float wa = Math.Max(.3f, ea.DistanceTo(ba)), wb = Math.Max(.3f, eb.DistanceTo(bb)); Vector3 ca = ta.Lerp(ba, .025f / wa), cb = tb.Lerp(bb, .025f / wb), ka = ta.Lerp(ba, .2f / wa), kb = tb.Lerp(bb, .2f / wb); var o = ((ea - ba) with { Y = 0 }).Normalized();
            if (d.Has((ea + eb) * .5f)) { var p0 = ea with { Y = ea.Y + Map.Curb - .025f }; var p1 = eb with { Y = eb.Y + Map.Curb - .025f }; d.Wall(kerb, p0, p1, ea.Y - .05f, eb.Y - .05f, o, Art.Mix(kerb.Rgb, 0x2A2826, .3f), Art.Mix(kerb.Rgb, 0x2A2826, .3f)); Up4(kerb, p0, p1, cb, ca, kerb.Rgb, kerb.Rgb, false); d.Faces.Add(ea); d.Faces.Add(eb); d.Faces.Add(tb); d.Faces.Add(ea); d.Faces.Add(tb); d.Faces.Add(ta); }
            Up4(kerb, ca, cb, kb, ka, kerb.Rgb, kerb.Rgb); Up4(slab, ka, kb, bb, ba, Art.Mix(slab.Rgb, 0x3A3632, .12f), slab.Rgb); Hit(d, ta, tb, bb, ba);
        }
        /// <summary>Lit et berges : quais de pierre en ville, pente herbeuse puis vase ailleurs.</summary>
        void Riverbed(Draft d)
        {
            var net = d.Net; if (net.Water[d.B.Id] is not { } l) return; foreach (int i in l)
            {
                var a = net.River[i]; var b = net.River[i + 1]; bool quay = Map.RiverStone((net.RiverS[i] + net.RiverS[i + 1]) * .5f) > .5f; var stone = new Ink(0xA79F90, Surf.Stone, 1); var mud = K(0x7A7458); for (int k = 0; k < 6; k++) { bool side = k is 0 or 5, low = k is 1 or 4; var s = quay && (side || low) ? stone : side ? K(0x6E9150) : mud; var n = (b[k] - a[k]).Cross(a[k + 1] - a[k]).Normalized(); if (n.Y < 0) n = -n; int t0 = s.Rgb, t1 = quay && side ? Art.Mix(s.Rgb, 0x3A4032, .35f) : s.Rgb; bool left = k < 3; int ca = left ? t0 : t1, cb = left ? t1 : t0; d.Sheet(s, new(a[k], n, ca), new(b[k], n, ca), new(b[k + 1], n, cb), new(a[k + 1], n, cb), true, net.Fine); }
            }
        }
    }
}
