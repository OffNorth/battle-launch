using System;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>L'aérodrome de Gannet et la base militaire de Fort Petrel : pistes, hangars, tours, clôture, chemins d'accès.</summary>
    public sealed partial class World3D
    {
        static readonly Vector3 South = new(0, 0, -1), North = new(0, 0, 1), West = new(-1, 0, 0), East = new(1, 0, 0);
        void Fields(Draft d)
        {
            foreach (var f in Map.Fields)
            {
                Path(d, f); if (d.B.Center.X + 62 < f.Center.X - f.W * .5f || d.B.Center.X - 62 > f.Center.X + f.W * .5f || d.B.Center.Z + 62 < f.Center.Z - f.D * .5f || d.B.Center.Z - 62 > f.Center.Z + f.D * .5f) { if (f.Kind is Grounds.Harbor or Grounds.Marina && d.Away(f.Center) < 260) Seaside(d, f); continue; } float y = City.Bed(f.Center, out _); switch (f.Kind) { case Grounds.Fort: Runway(d, f, y); Fort(d, f, y); break; case Grounds.Aerodrome: Runway(d, f, y); Aerodrome(d, f, y); break; case Grounds.Harbor or Grounds.Marina: Seaside(d, f); break; case Grounds.Circuit: Speedway(d, f, y); break; case Grounds.Cross: Motocross(d, f, y); break; case Grounds.Fair: Fair(d, f, y); break; case Grounds.Football: Pitch(d, f, y); break; case Grounds.Neon: Slab(d, f.Center.X - 149, f.Center.Z - 78, f.Center.X + 149, f.Center.Z + 78, y + (d.Net.Fine ? .02f : -.13f), new Ink(0x55565C, Surf.Plaza, 1)); break; case Grounds.Touge: EbisuGround(d, f); break; }
            }
        }
        /// <summary>Dalle au sol, coupée au bord du carreau. `lift` : hauteur au-dessus du terrain.</summary>
        static void Slab(Draft d, float x0, float z0, float x1, float z1, float y, Ink ink)
        {
            if (!d.Net.Fine) y += .16f; var n = Vector3.Up; d.Sheet(ink, new(new Vector3(x0, y, z0), n, ink.Rgb), new(new Vector3(x0, y, z1), n, ink.Rgb), new(new Vector3(x1, y, z1), n, ink.Rgb), new(new Vector3(x1, y, z0), n, ink.Rgb), true, false);
        }
        static Ink Bitume => new(0x3A3B3F, Surf.Asphalt, 1.1f); static Ink Ciment => new(0x56554F, Surf.Concrete, 1); static Ink Olive => new(0x5A6145, Surf.PaintMetal, 1.2f); static Ink Sheds => new(0x7E8674, Surf.Corrugated, 1.1f); static Ink Posts => new(0x7C8488, Surf.Steel, 1.4f, .5f);
        /// <summary>Chemin de service, du bout de la route à l'entrée.</summary>
        void Path(Draft d, Field f)
        {
            if (f.Kind == Grounds.Neon) return; /* ses rues y mènent */ var e = f.Gate - f.Road; float len = e.Length; if (d.Away((f.Gate + f.Road) * .5f) > len) return; var u = e * (1 / len); var side = new P2(-u.Z, u.X); var ink = new Ink(0x55575A, Surf.Asphalt, 1); float half = 4.6f, lift = d.Net.Fine ? .09f : .3f; int n = Mathf.CeilToInt((len + 6) / 3);
            for (int i = 0; i < n; i++) { MeshKit.Pin P(int k, int s) { var p = f.Road + u * (k * 3f - 3) + side * (s * half); return new(V3(p, Math.Max(City.Bed(p, out _), City.Bed(p + side * (-s * half * .5f), out _)) + lift), Vector3.Up, ink.Rgb); } d.Sheet(ink, P(i, -1), P(i, 1), P(i + 1, 1), P(i + 1, -1), true, false); }
        }
        void Runway(Draft d, Field f, float y)
        {
            float x0 = f.RunwayX0, x1 = f.RunwayX1, z = f.RunwayZ, h = f.RunwayW * .5f; var white = K(0xE6E2D3); Slab(d, x0 - 8, z - h, x1 + 8, z + h, y + .04f, Bitume); float up = y + .075f;
            for (float x = x0 + 46; x + 14 < x1 - 40; x += 26) Slab(d, x, z - .45f, x + 14, z + .45f, up, white); foreach (int e in new[] { -1, 1 }) { Slab(d, x0, z + e * (h - .9f) - .2f, x1, z + e * (h - .9f) + .2f, up, white); for (int i = 0; i < 4; i++) foreach (float x in new[] { x0 + 3, x1 - 25 }) { float c = z + e * (1.9f + i * (h - 3.4f) / 4); Slab(d, x, c - .7f, x + 22, c + .7f, up, white); } foreach (float x in new[] { x0 + 78, x1 - 100 }) Slab(d, x, z + e * h * .42f - 1.2f, x + 22, z + e * h * .42f + 1.2f, up, white); }
            var k = d.K; for (float x = x0; x <= x1; x += 26) foreach (int e in new[] { -1, 1 }) { var p = new P2(x, z + e * (h + 1.2f)); if (!d.Has(p)) continue; bool end = x < x0 + 1 || x + 26 > x1; k.Tube(V3(p, y), V3(p, y + .22f), .09f, .07f, 0x3A4147, 6); k.Ball(V3(p, y + .28f), Vector3.One * (d.Net.Fine ? .11f : .2f), end ? 0xFF5A3C : 0xFFF2C8, 6, true); }
        }
        /// <summary>Pose un objet dans le repère local (z vers `face`), s'il est dans ce carreau.</summary>
        static bool Put(Draft d, float x, float z, float y, Vector3 face) { var p = new P2(x, z); if (!d.Has(p)) return false; var o = V3(p, y); d.K.Stand(o, face); Quarter(d, o); return true; }
        void Shed(Draft d, float x, float z, float y, Vector3 face, float w, float dep, float h, Ink skin, int number)
        {
            if (!Put(d, x, z, y, face)) return; var k = d.K; float hw = w * .5f, hd = dep * .5f, wall = h * .42f; int n = d.Net.Fine ? 14 : 6; Vector3 A(int i, float r) { float g = Mathf.Pi * i / n; return new Vector3(-Mathf.Cos(g) * (hw - r), wall + Mathf.Sin(g) * (h - wall - r), 0); }
            var rib = k.Rich ? new Ink(0x4C5248, Surf.Steel, 1.3f, .4f) : K(0x4C5248); foreach (int e in new[] { -1, 1 }) { k.Box(new Vector3(e * (hw - .12f), wall * .5f, 0), new Vector3(.24f, wall, dep), skin); d.Solid(e * (hw - .12f), wall * .5f, 0, .3f, wall, dep); }
            for (int i = 0; i < n; i++) { Vector3 a = A(i, 0), b = A(i + 1, 0), c = A(i, .24f), g = A(i + 1, .24f), f = Vector3.Back * hd, r = Vector3.Forward * hd; k.Quad(a + r, a + f, b + f, b + r, skin); k.Quad(c + r, g + r, g + f, c + f, skin); k.Quad(a + f, c + f, g + f, b + f, rib); var foot0 = new Vector3(a.X, 0, 0) + r; var foot1 = new Vector3(b.X, 0, 0) + r; k.Quad(foot0, a + r, b + r, foot1, skin); k.Quad(foot1 + f * .02f, b + r + f * .02f, a + r + f * .02f, foot0 + f * .02f, skin); if (d.Net.Fine) for (int q = 0; q < 4; q++) { var s = Vector3.Forward * (hd - (q + .5f) * dep / 4); k.Tube(A(i, .36f) + s, A(i + 1, .36f) + s, .09f, .09f, rib, 5, false); } }
            d.Solid(0, wall * .8f + h * .1f, -hd, w, h * .9f, .3f); d.Solid(0, h - .3f, 0, w * .55f, .5f, dep); foreach (int e in new[] { -1, 1 }) d.Solid(e * hw * .72f, (wall + h) * .5f + .4f, 0, w * .2f, .5f, dep); if (!d.Net.Fine) { k.Rest(); return; }
            // Vantaux ouverts, rangés de part et d'autre ; lampes ; établi et caisses au fond.
            foreach (int e in new[] { -1, 1 }) { k.Box(new Vector3(e * (hw - 1.7f), wall * .5f + .1f, hd + .2f), new Vector3(3.2f, wall, .14f), Sheds); k.Box(new Vector3(e * hw * .4f, h - 1.6f, 0), new Vector3(1.6f, .1f, .4f), 0xFFF2D8, true); k.Box(new Vector3(e * (hw - 1.3f), .5f, -hd + 1.6f), new Vector3(1.6f, 1, 1.2f), new Ink(0x6B5A3E, Surf.Planks, 1)); d.Solid(e * (hw - 1.3f), .5f, -hd + 1.6f, 1.6f, 1, 1.2f); }
            k.Box(new Vector3(0, .45f, -hd + .9f), new Vector3(w * .3f, .9f, .8f), new Ink(0x6E767A, Surf.Steel, 1.4f, .5f)); k.Tube(new Vector3(w * .2f, 0, -hd + 1.2f), new Vector3(w * .2f, .9f, -hd + 1.2f), .3f, .3f, 0xB4472E, 12); d.Signs.Add((number.ToString(), k.M * new Vector3(0, h - 1.3f, -hd + .3f) + k.O, face, 1.6f, true)); k.Rest();
        }
        void Aerodrome(Draft d, Field f, float y)
        {
            Slab(d, 734, -337, 852, -290, y + .035f, Ciment); Slab(d, 728, -294, 786, -276, y + .035f, Ciment); var yellow = K(0xD9A93A); Slab(d, 742, -319.15f, 846, -318.85f, y + .07f, yellow); Slab(d, 822, -309.6f, 842, -309.3f, y + .07f, yellow); Slab(d, 822, -290.7f, 842, -290.4f, y + .07f, yellow); Slab(d, 828, -307, 829, -293, y + .07f, yellow); Slab(d, 835, -307, 836, -293, y + .07f, yellow); Slab(d, 829, -300.5f, 835, -299.5f, y + .07f, yellow);
            Shed(d, 752, -284, y, South, 26, 17, 7.2f, Sheds, 1); var k = d.K; var t = City.Terminal; if (Put(d, t.Center.X, t.Center.Z, y, South))
            {
                k.Building(Vector3.Zero, t.W, t.D, t.H, 9, 0x8C8F90, 1); d.Solid(0, t.H * .5f, 0, t.W, t.H, t.D); if (d.Net.Fine) { var z = t.D * .5f; k.Box(new Vector3(0, 3.1f, z + 1.1f), new Vector3(7, .18f, 2.2f), new Ink(0x2F6F73, Surf.PaintMetal, 1.1f)); foreach (int e in new[] { -1, 1 }) k.Tube(new Vector3(e * 3.2f, 0, z + 2), new Vector3(e * 3.2f, 3, z + 2), .06f, .06f, Posts, 8); k.Box(new Vector3(0, 1.25f, z + .06f), new Vector3(2.2f, 2.5f, .1f), 0x24323A); d.Signs.Add((t.Name, k.M * new Vector3(0, 4.25f, z + .16f) + k.O, South, 9, false)); }
                Cab(d, new Vector3(-t.W * .5f + 3.2f, t.H, 0), 3.4f, 2.6f); k.Rest();
            }
            // Manche à air, cuve à carburant.
            if (Put(d, 760, -299, y, South)) { k.Tube(Vector3.Zero, Vector3.Up * 6.2f, .07f, .05f, Posts, 8); for (int i = 0; i < 5; i++) k.Tube(new Vector3(.1f + i * .5f, 6.1f - i * .08f, 0), new Vector3(.6f + i * .5f, 6.02f - i * .08f, 0), .34f - i * .045f, .295f - i * .045f, i % 2 == 0 ? 0xD9552B : 0xF1ECE0, 10, false); d.Solid(0, 3, 0, .2f, 6, .2f); k.Rest(); }
            if (Put(d, 781, -285, y, South)) { Tank(d, 1.1f, 4.6f, 0xF1ECE0); k.Rest(); }
        }
        /// <summary>Vigie vitrée posée sur un toit ou une tour.</summary>
        static void Cab(Draft d, Vector3 p, float r, float h)
        {
            var k = d.K; int s = d.Net.Fine ? 8 : 6; var glass = k.Rich ? new Ink(0x1E2C34, Surf.Plain, .12f, .3f) : K(0x35505C); var frame = Posts; k.Tube(p, p + Vector3.Up * .7f, r * .86f, r * .9f, Ciment, s); k.Tube(p + Vector3.Up * .7f, p + Vector3.Up * (h - .2f), r * .88f, r, glass, s, false); k.Tube(p + Vector3.Up * (h - .2f), p + Vector3.Up * (h + .15f), r * 1.12f, r * 1.05f, Ciment, s); if (!d.Net.Fine) return;
            for (int i = 0; i < 8; i++) { float g = i * Mathf.Tau / 8; var o = new Vector3(Mathf.Cos(g), 0, Mathf.Sin(g)); k.Tube(p + o * r * .89f + Vector3.Up * .7f, p + o * r * 1.01f + Vector3.Up * (h - .2f), .05f, .05f, frame, 5, false); } k.Tube(p + Vector3.Up * h, p + Vector3.Up * (h + 3.2f), .05f, .02f, frame, 6); k.Ball(p + Vector3.Up * (h + 3.2f), Vector3.One * .13f, 0xFF4433, 6, true); k.Tube(p + new Vector3(.9f, h, 0), p + new Vector3(.9f, h + .9f, 0), .04f, .04f, frame, 6); k.Box(p + new Vector3(.9f, h + 1, 0), new Vector3(1.8f, .3f, .12f), frame);
        }
        static void Tank(Draft d, float r, float len, int rgb) { var k = d.K; var c = k.Rich ? new Ink(rgb, Surf.PaintMetal, 1.1f) : K(rgb); k.Tube(new Vector3(-len * .5f, r + .4f, 0), new Vector3(len * .5f, r + .4f, 0), r, r, c, d.Net.Fine ? 18 : 8); foreach (int e in new[] { -1, 1 }) k.Box(new Vector3(e * len * .32f, .35f, 0), new Vector3(.3f, .7f, r * 1.5f), Ciment); d.Solid(0, r + .2f, 0, len, r * 2 + .4f, r * 2); }

        // ---- Fort Petrel --------------------------------------------------------------------
        void Fort(Draft d, Field f, float y)
        {
            Slab(d, 60, 1889, 470, 1944, y + .035f, Ciment); foreach (float x in new[] { 66f, 246, 446 }) Slab(d, x, 1882, x + 16, 1890, y + .036f, Bitume); Slab(d, 455, 1957, 562, 1967, y + .037f, Bitume); Slab(d, 455, 1943, 468, 1958, y + .037f, Bitume); var yellow = K(0xD9A93A); Slab(d, 66, 1896.4f, 462, 1896.7f, y + .07f, yellow); foreach (float x in new[] { 110f, 136, 162 }) Slab(d, x - .15f, 1897, x + .15f, 1930, y + .07f, yellow);
            foreach (float x in new[] { 330f, 362 }) { foreach (float e in new[] { -1f, 1 }) Slab(d, x + e * 2.6f - .5f, 1905, x + e * 2.6f + .5f, 1919, y + .07f, K(0xE6E2D3)); Slab(d, x - 2.1f, 1911.5f, x + 2.1f, 1912.5f, y + .07f, K(0xE6E2D3)); foreach (float e in new[] { -9f, 9 }) { Slab(d, x - 9, 1912 + e - .2f, x + 9, 1912 + e + .2f, y + .07f, yellow); Slab(d, x + e - .2f, 1903, x + e + .2f, 1921, y + .07f, yellow); } }
            for (int i = 0; i < 3; i++) Shed(d, 104 + i * 38, 1959, y, South, 32, 28, 10, Sheds, i + 1); Shed(d, 346, 1959, y, South, 42, 28, 11.5f, Sheds, 4); var k = d.K; bool fine = d.Net.Fine;
            // Tour de contrôle.
            if (Put(d, 262, 1957, y, South)) { k.Loft(Vector3.Zero, new Vector2(6.4f, 6.4f), new Vector2(5, 5), 15, Vector2.Zero, new Ink(0xB8B4A8, Surf.Concrete, 1)); Cab(d, Vector3.Up * 15, 4.6f, 3.3f); d.Solid(0, 7.5f, 0, 6, 15, 6); d.Solid(0, 16.7f, 0, 8, 3.6f, 8); if (fine) { k.Box(new Vector3(0, 1.1f, 3.2f), new Vector3(1.2f, 2.2f, .14f), 0x3A4147); for (int i = 0; i < 4; i++) k.Box(new Vector3(0, 4.4f + i * 2.8f, 3.0f - i * .13f), new Vector3(1.1f, 1.2f, .1f), 0x24323A); d.Signs.Add((f.Name.ToUpperInvariant(), k.M * new Vector3(0, 13.6f, 2.66f) + k.O, South, 4.4f, true)); } k.Rest(); }
            // Poste de commandement, baraquements.
            if (Put(d, 414, 1962, y, South)) { k.Building(Vector3.Zero, 34, 15, 8.4f, 8, 0x80857E, 1); d.Solid(0, 4.2f, 0, 34, 8.4f, 15); if (fine) { k.Box(new Vector3(0, 1.3f, 7.6f), new Vector3(2.4f, 2.6f, .14f), 0x24323A); k.Box(new Vector3(0, 3.2f, 8.6f), new Vector3(6, .2f, 2.2f), Ciment); k.Tube(new Vector3(12, 0, 13), new Vector3(12, 12, 13), .08f, .05f, Posts, 8); k.Box(new Vector3(13.6f, 10.9f, 13), new Vector3(3, 1.8f, .05f), 0x2F4F6F); k.Box(new Vector3(13.6f, 10.9f, 13), new Vector3(3.01f, .5f, .06f), 0xE0A030); k.RoofGear(Vector3.Up * 8, 30, 12, 7); d.Signs.Add(("COMMAND", k.M * new Vector3(0, 4.1f, 7.7f) + k.O, South, 6, true)); } k.Rest(); }
            for (int i = 0; i < 3; i++) if (Put(d, 514, 1899 + i * 18, y, South)) { k.Building(Vector3.Zero, 44, 10, 3.6f, 1 + 4 * i, 0x5A6145); k.Hex(new Vector3(-22.4f, 3.5f, -5.4f), new Vector3(-22.4f, 3.5f, 5.4f), new Vector3(22.4f, 3.5f, 5.4f), new Vector3(22.4f, 3.5f, -5.4f), new Vector3(-22.4f, 5.6f, -.1f), new Vector3(-22.4f, 5.6f, .1f), new Vector3(22.4f, 5.6f, .1f), new Vector3(22.4f, 5.6f, -.1f), k.Rich ? new Ink(0x4E5640, Surf.Corrugated, 1.1f) : K(0x5A6145)); d.Solid(0, 2.4f, 0, 44, 4.8f, 10); if (fine) foreach (int e in new[] { -1, 1 }) k.Box(new Vector3(e * 10, 1.1f, 5.06f), new Vector3(1.1f, 2.2f, .1f), 0x3C4433); k.Rest(); }
            // Radar, dépôt de carburant.
            if (Put(d, 20, 1958, y, South)) { k.Tube(Vector3.Zero, Vector3.Up * 5, 3.4f, 3, new Ink(0xB8B4A8, Surf.Concrete, 1), fine ? 16 : 8); k.Ball(Vector3.Up * 8.2f, new Vector3(4.6f, 4.4f, 4.6f), k.Rich ? new Ink(0xE8E6DF, Surf.PaintMetal, 1.2f) : K(0xE8E6DF), fine ? 18 : 8); d.Solid(0, 6, 0, 6.5f, 12, 6.5f); k.Rest(); }
            for (int i = 0; i < 3; i++) if (Put(d, 48 + i * 7, 1966, y, East)) { Tank(d, 1.7f, 9, 0x8A8F7A); k.Rest(); }
            for (int i = 0; i < 9; i++) if (Put(d, 228 + i % 3 * 1.6f, 1948 + i / 3 * 1.5f, y, South)) { var box = new Ink(0x6A6E4C, Surf.Planks, 1); k.Box(new Vector3(0, .5f, 0), new Vector3(1.4f, 1, 1.2f), box); if (i % 4 == 0) k.Box(new Vector3(.1f, 1.4f, 0), new Vector3(1.3f, .8f, 1.1f), box); d.Solid(0, .9f, 0, 1.5f, 1.8f, 1.3f); k.Rest(); }
            foreach (var (x, z) in Towers) Watch(d, x, z, y); foreach (var (x, z) in new[] { (92f, 1941f), (182, 1941), (300, 1941), (392, 1941), (450, 1952) }) if (Put(d, x, z, y, South)) { k.Tube(Vector3.Zero, Vector3.Up * 13, .2f, .12f, Posts, 8); k.Box(new Vector3(0, 13, .2f), new Vector3(2.6f, .7f, .35f), Posts); k.Box(new Vector3(0, 12.95f, .4f), new Vector3(2.4f, .5f, .06f), 0xFFF2D8, true); d.Solid(0, 6, 0, .4f, 12, .4f); k.Rest(); }
            Perimeter(d, f, y); Gatehouse(d, f, y);
        }
        /// <summary>Miradors, aux angles et à l'entrée.</summary>
        public static readonly (float x, float z)[] Towers = { (-80, 1849), (-80, 1981), (550, 1849), (547, 1982) };
        void Watch(Draft d, float x, float z, float y)
        {
            if (!Put(d, x, z, y, South)) return; var k = d.K; var leg = k.Rich ? new Ink(0x6B5A3E, Surf.WoodPainted, 1.1f) : K(0x6B5A3E); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { k.Tube(new Vector3(a * 1.9f, 0, b * 1.9f), new Vector3(a * 1.4f, 7, b * 1.4f), .15f, .13f, leg, 6, false); if (d.Net.Fine) { k.Tube(new Vector3(a * 1.85f, .4f, b * 1.85f), new Vector3(-a * 1.62f, 3.8f, b * 1.62f), .06f, .06f, leg, 4, false); k.Tube(new Vector3(a * 1.62f, 3.8f, b * 1.62f), new Vector3(a * 1.42f, 6.8f, -b * 1.42f), .06f, .06f, leg, 4, false); } k.Tube(new Vector3(a * 1.55f, 7, b * 1.55f), new Vector3(a * 1.55f, 9.6f, b * 1.55f), .08f, .08f, leg, 5, false); }
            k.Box(Vector3.Up * 7.05f, new Vector3(3.6f, .16f, 3.6f), leg); foreach (int e in new[] { -1, 1 }) { k.Box(new Vector3(e * 1.7f, 7.65f, 0), new Vector3(.1f, 1.05f, 3.5f), Olive); k.Box(new Vector3(0, 7.65f, e * 1.7f), new Vector3(3.5f, 1.05f, .1f), Olive); } k.Loft(new Vector3(0, 9.6f, 0), new Vector2(4.4f, 4.4f), new Vector2(.4f, .4f), 1.1f, Vector2.Zero, Sheds); if (d.Net.Fine) { k.Box(new Vector3(0, 9.3f, 2.1f), new Vector3(.6f, .5f, .5f), Posts); k.Box(new Vector3(0, 9.3f, 2.36f), new Vector3(.5f, .4f, .04f), 0xFFF2D8, true); } d.Solid(0, 3.6f, 0, 3.4f, 7.2f, 3.4f); d.Solid(0, 10, 0, 4, .8f, 4); k.Rest();
        }
        void Perimeter(Draft d, Field f, float y)
        {
            float x0 = f.Center.X - f.W * .5f + 1, x1 = f.Gate.X, z0 = f.Center.Z - f.D * .5f + 1, z1 = f.Center.Z + f.D * .5f - 1; const float Step = 10; void Run(P2 a, P2 b) { var e = b - a; float len = e.Length; int n = Mathf.CeilToInt(len / Step); for (int i = 0; i < n; i++) Panel(a + e * (i / (float)n), a + e * ((i + 1f) / n)); }
            void Panel(P2 a, P2 b)
            {
                var m = (a + b) * .5f; if (!d.Has(m)) return; var k = d.K; var u = (b - a) * (1 / P2.Distance(a, b)); float len = P2.Distance(a, b); k.Stand(V3(m, y), new Vector3(-u.Z, 0, u.X)); Quarter(d, k.O); k.Box(new Vector3(0, .3f, 0), new Vector3(len, .6f, .25f), Ciment); d.Solid(0, 1.5f, 0, len, 3, .3f); foreach (float s in d.Net.Fine ? new[] { -.5f, -.25f, 0, .25f } : new[] { -.5f }) { k.Tube(new Vector3(s * len, .5f, 0), new Vector3(s * len, 2.9f, 0), .05f, .05f, Posts, 5, false); if (d.Net.Fine) k.Tube(new Vector3(s * len, 2.9f, 0), new Vector3(s * len, 3.3f, .35f), .035f, .035f, Posts, 4, false); }
                k.Tube(new Vector3(-len * .5f, 2.85f, 0), new Vector3(len * .5f, 2.85f, 0), .035f, .035f, Posts, 4, false); if (d.Net.Fine) k.At(1, false, () => { for (int i = 0; i < 3; i++) k.Tube(new Vector3(-len * .5f, 3 + i * .15f, .09f + i * .13f), new Vector3(len * .5f, 3 + i * .15f, .09f + i * .13f), .012f, .012f, Posts, 3, false); for (int i = 0; i < 6; i++) k.Tube(new Vector3(-len * .5f, .8f + i * .38f, 0), new Vector3(len * .5f, .8f + i * .38f, 0), .01f, .01f, Posts, 3, false); for (float s = -len * .5f; s < len * .5f; s += .5f) k.Tube(new Vector3(s, .6f, 0), new Vector3(s, 2.85f, 0), .01f, .01f, Posts, 3, false); }); k.Rest();
            }
            Run(new P2(x0, z0), new P2(x1, z0)); Run(new P2(x1, z0), new P2(x1, f.Gate.Z - 5.5f)); Run(new P2(x1, f.Gate.Z + 5.5f), new P2(x1, z1)); Run(new P2(x1, z1), new P2(x0, z1)); Run(new P2(x0, z1), new P2(x0, z0));
        }
        void Gatehouse(Draft d, Field f, float y)
        {
            var k = d.K; if (Put(d, f.Gate.X - 6, f.Gate.Z + 8.2f, y, East)) { k.Box(new Vector3(0, 1.4f, 0), new Vector3(3, 2.8f, 3), new Ink(0xB8B4A8, Surf.Concrete, 1)); k.Box(new Vector3(0, 1.75f, 1.52f), new Vector3(2.2f, .9f, .06f), 0x24323A); k.Box(new Vector3(1.52f, 1.75f, 0), new Vector3(.06f, .9f, 2.2f), 0x24323A); k.Box(new Vector3(0, 2.9f, 0), new Vector3(3.8f, .2f, 3.8f), Olive); d.Solid(0, 1.5f, 0, 3, 3, 3); k.Rest(); }
            // Barrière levée, chicane de blocs, panneau.
            if (Put(d, f.Gate.X, f.Gate.Z + 5.2f, y, East)) { k.Box(new Vector3(0, .6f, 0), new Vector3(.5f, 1.2f, .5f), 0xD9A93A); for (int i = 0; i < 7; i++) k.Tube(new Vector3(.12f * i, 1.1f + i * .95f, 0), new Vector3(.12f * (i + 1), 1.1f + (i + 1) * .95f, 0), .07f, .07f, i % 2 == 0 ? 0xD9552B : 0xF1ECE0, 6); d.Solid(0, .8f, 0, .5f, 1.6f, .5f); k.Rest(); }
            foreach (var (x, z) in new[] { (12f, 3.4f), (20f, -3.4f) }) if (Put(d, f.Gate.X + x, f.Gate.Z + z, City.Bed(new P2(f.Gate.X + x, f.Gate.Z + z), out _), North)) { for (int i = 0; i < 2; i++) k.Loft(new Vector3(0, -.1f, i * 1.7f - .85f), new Vector2(.7f, 1.6f), new Vector2(.3f, 1.6f), 1.1f, Vector2.Zero, i == 0 ? K(0xD9A93A) : Ciment); d.Solid(0, .5f, 0, .6f, 1, 3.3f); k.Rest(); }
            if (Put(d, f.Gate.X + 3, f.Gate.Z - 8.4f, y, East)) { foreach (int e in new[] { -1, 1 }) k.Tube(new Vector3(e * 2, -.3f, 0), new Vector3(e * 2, 3, 0), .07f, .07f, Posts, 6); k.Box(new Vector3(0, 2.2f, .02f), new Vector3(5, 1.8f, .1f), 0x8E2B20); if (d.Net.Fine) { d.Signs.Add((f.Name.ToUpperInvariant(), k.M * new Vector3(0, 2.6f, .1f) + k.O, East, 4.4f, true)); d.Signs.Add(("RESTRICTED AREA", k.M * new Vector3(0, 1.8f, .1f) + k.O, East, 4.4f, true)); } d.Solid(0, 1.5f, 0, 5, 3, .2f); k.Rest(); }
        }
    }
}
