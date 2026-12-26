using System;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>South Cape Stadium : pelouse rayée, lignes, panneaux, tribunes, buts, pylônes. Et la grande statue de la plage.</summary>
    public sealed partial class World3D
    {
        /// <summary>Pelouse, piste de dégagement et lignes blanches, posées dans le carreau de sol.</summary>
        void Pitch(Draft d, Field f, float y)
        {
            const float L = Football.HalfL, W = Football.HalfW; float cx = f.Center.X, cz = f.Center.Z; Slab(d, cx - f.W * .5f, cz - f.D * .5f, cx + f.W * .5f, cz + f.D * .5f, y + .03f, Paves); Slab(d, cx - L - 3.4f, cz - W - 3.4f, cx + L + 3.4f, cz + W + 3.4f, y + .05f, new Ink(0x8A4B34, Surf.Asphalt, 1));
            for (int i = 0; i < 10; i++) Slab(d, cx - L - .8f + i * (L * 2 + 1.6f) / 10, cz - W - .8f, cx - L - .8f + (i + 1) * (L * 2 + 1.6f) / 10, cz + W + .8f, y + .07f, new Ink(i % 2 == 0 ? 0x4F7A34 : 0x5E8C3E, Surf.Lawn, 1)); if (!d.Net.Fine) return;
            float up = y + .095f; const float e = .07f; void H(float x0, float x1, float z) => Slab(d, cx + x0, cz + z - e, cx + x1, cz + z + e, up, Blanc); void V(float x, float z0, float z1) => Slab(d, cx + x - e, cz + z0, cx + x + e, cz + z1, up, Blanc); H(-L, L, W); H(-L, L, -W); V(-L, -W, W); V(L, -W, W); V(0, -W, W);
            foreach (int s in new[] { -1, 1 }) foreach (var (deep, half) in new[] { (12f, 14f), (4.5f, 7f) }) { float a = s * L, b = s * (L - deep); H(Math.Min(a, b), Math.Max(a, b), half); H(Math.Min(a, b), Math.Max(a, b), -half); V(b, -half, half); }
            for (int i = 0; i < 40; i++) { float a = i * Mathf.Tau / 40, b = (i + 1) * Mathf.Tau / 40; MeshKit.Pin P(float g, float r) => new(new Vector3(cx + Mathf.Cos(g) * r, up, cz + Mathf.Sin(g) * r), Vector3.Up, Blanc.Rgb); d.Sheet(Blanc, P(a, 7.07f), P(b, 7.07f), P(b, 6.93f), P(a, 6.93f), true, false); }
        }
        /// <summary>Tout ce qui se dresse : tribunes, buts, panneaux, pylônes, portail, tableau d'affichage.</summary>
        void Arena(Draft d, float y)
        {
            var k = d.K; var f = Map.Stadium; float cx = f.Center.X, cz = f.Center.Z; const float L = Football.HalfL, W = Football.HalfW; const int blue = 0x2B5FA8, red = 0xB8402F;
            Stand(d, cx, cz - W - 9.6f, y, North, 78, 10, true, blue); Stand(d, cx - 9, cz + W + 9.6f, y, South, 60, 10, true, red); Stand(d, cx + 41, cz + W + 9.6f, y, South, 8, 10, false, red); Stand(d, cx - L - 10.4f, cz, y, East, 46, 8, false, blue); Stand(d, cx + L + 10.4f, cz, y, West, 46, 8, false, red);
            // Buts : poteaux, barre et filet.
            foreach (int s in new[] { -1, 1 }) if (Put(d, cx + s * L, cz, y, s > 0 ? West : East))
                {
                    const float G = Football.Goal, B = Football.Bar, deep = 1.9f; var white = MeshKit.Metal(0xF4F4EE); foreach (int e in new[] { -1, 1 }) { k.Tube(new Vector3(e * G, 0, 0), new Vector3(e * G, B, 0), .06f, .06f, white, 10); k.Tube(new Vector3(e * G, B, 0), new Vector3(e * G, B, -.7f), .03f, .03f, white, 6); k.Tube(new Vector3(e * G, B, -.7f), new Vector3(e * G, 0, -deep), .03f, .03f, white, 6); d.Solid(e * G, B * .5f, 0, .14f, B, .14f); d.Solid(e * G, B * .5f, -deep * .5f, .06f, B, deep); } k.Tube(new Vector3(-G, B, 0), new Vector3(G, B, 0), .06f, .06f, white, 10); d.Solid(0, B * .5f, -deep, G * 2, B, .08f);
                    var net = new Ink(0xE4E6E2, Surf.Plain, 1); for (int i = 0; i <= 18; i++) { float x = -G + i * G / 9; k.Tube(new Vector3(x, B, -.7f), new Vector3(x, 0, -deep), .008f, .008f, net, 3, false); k.Tube(new Vector3(x, B, 0), new Vector3(x, B, -.7f), .008f, .008f, net, 3, false); } for (int i = 1; i < 7; i++) { float h = B * i / 7, z = Mathf.Lerp(-deep, -.7f, h / B); k.Tube(new Vector3(-G, h, z), new Vector3(G, h, z), .008f, .008f, net, 3, false); foreach (int e in new[] { -1, 1 }) k.Tube(new Vector3(e * G, h, 0), new Vector3(e * G, h, z), .008f, .008f, net, 3, false); } for (int i = 1; i < 5; i++) foreach (int e in new[] { -1, 1 }) k.Tube(new Vector3(e * G, B * (1 - i * .06f), -i * .36f), new Vector3(e * G, 0, -i * .36f), .008f, .008f, net, 3, false); k.Rest();
                }
            // Panneaux autour du terrain, avec un passage au nord et derrière les buts.
            string[] ads = { "BIG GULL", "SALT AND THREAD", "TIDEWATER MOTORS", "SLACK TIDE", "NONNA LUCIA", "GULL HARBOR", "CAPE CUP" }; int ad = 0; void Panel(float x, float z, Vector3 face, float w) { if (!Put(d, x, z, y, face)) return; k.Box(new Vector3(0, .45f, 0), new Vector3(w - .1f, .9f, .1f), new[] { 0x16324F, 0xEFE9DA, 0xB8402F, 0x1F6F73 }[ad % 4]); d.Solid(0, .45f, 0, w, .9f, .12f); d.Signs.Add((ads[ad % ads.Length], k.M * new Vector3(0, .45f, .07f) + k.O, face, w - 1, ad % 4 != 1)); ad++; k.Rest(); }
            for (int i = 0; i < 10; i++) { float x = cx - L + 4 + i * 8; Panel(x, cz - W - 1.6f, North, 8); if (Math.Abs(x - 630) > 5) Panel(x, cz + W + 1.6f, South, 8); } foreach (int s in new[] { -1, 1 }) foreach (int e in new[] { -1, 1 }) for (int i = 0; i < 2; i++) Panel(cx + s * (L + 2.4f), cz + e * (9 + i * 9.4f), s > 0 ? West : East, 9);
            // Pylônes d'éclairage.
            foreach (int s in new[] { -1, 1 }) foreach (int e in new[] { -1, 1 }) { var at = new P2(cx + s * 66, cz + e * 49); if (!Put(d, at.X, at.Z, y, new Vector3(-s, 0, -e * .7f).Normalized())) continue; k.Tube(Vector3.Zero, Vector3.Up * 27, .55f, .3f, Posts, 12); d.Solid(0, 6, 0, 1, 12, 1); k.Box(new Vector3(0, 28, .1f), new Vector3(6.4f, 3.8f, .3f), new Ink(0x3A4147, Surf.Steel, 1)); for (int a = 0; a < 5; a++) for (int b = 0; b < 3; b++) k.Box(new Vector3(-2.5f + a * 1.25f, 26.8f + b * 1.2f, .32f), new Vector3(.95f, .9f, .16f), 0xFFF6DC, true); k.Rest(); }
            // Portail et tableau d'affichage (les chiffres sont posés par le match).
            if (Put(d, 630, cz + f.D * .5f - 1, y, North)) { foreach (int e in new[] { -1, 1 }) { k.Box(new Vector3(e * 6.4f, 3.2f, 0), new Vector3(1.4f, 6.4f, 1.4f), new Ink(0xE4DCC8, Surf.Plaster, 1)); d.Solid(e * 6.4f, 3.2f, 0, 1.4f, 6.4f, 1.4f); } k.Box(new Vector3(0, 6.9f, 0), new Vector3(15.4f, 1.8f, 1), 0x16324F); d.Signs.Add(("SOUTH CAPE STADIUM", k.M * new Vector3(0, 6.9f, .54f) + k.O, North, 13, true)); k.Rest(); }
            if (Put(d, cx + 66, cz, y, West)) { foreach (int e in new[] { -1, 1 }) k.Tube(new Vector3(e * 4.6f, 0, 0), new Vector3(e * 4.6f, 9, 0), .22f, .22f, Posts, 10); k.Box(new Vector3(0, 10.4f, 0), new Vector3(13, 5, .6f), 0x14191D); k.Rest(); }
        }

        /// <summary>« Lady of the Bay » : la « Neon detective », debout, le bras levé pour saluer. Figure peinte sur socle de pierre, tournée vers la ville.</summary>
        void Statue(Draft d, float y)
        {
            var p = Map.Lady; float g = City.Height(p) - .4f; if (!Put(d, p.X, p.Z, g, East)) return; var k = d.K; var stone = new Ink(0xB8AD98, Surf.Stone, 1); k.Tube(Vector3.Zero, Vector3.Up * 1, 8.4f, 8.2f, stone, 32); k.Tube(Vector3.Up, Vector3.Up * 1.7f, 6.6f, 6.4f, stone, 32); k.Tube(Vector3.Up * 1.7f, Vector3.Up * 5.6f, 4.3f, 3.9f, new Ink(0xA79B86, Surf.Stone, 1), 32); k.Tube(Vector3.Up * 5.6f, Vector3.Up * 6.1f, 4.3f, 4.3f, stone, 32);
            d.Signs.Add(("LADY OF THE BAY", k.M * new Vector3(0, 3.7f, 4.22f) + k.O, East, 6, true)); d.Signs.Add(("LADY OF THE BAY", k.M * new Vector3(0, 3.7f, -4.22f) + k.O, West, 6, true)); foreach (int q in new[] { 0, 1, 2 }) { float t = q * Mathf.Pi / 6; var b = new Basis(Vector3.Up, t); d.Boxes.Add((k.O + Vector3.Up * .5f, new Vector3(14.6f, 1, 7.6f), b)); d.Boxes.Add((k.O + Vector3.Up * .5f, new Vector3(7.6f, 1, 14.6f), b)); d.Boxes.Add((k.O + Vector3.Up * 3, new Vector3(7.4f, 6.2f, 3.8f), b)); d.Boxes.Add((k.O + Vector3.Up * 3, new Vector3(3.8f, 6.2f, 7.4f), b)); } d.Solid(0, 6.1f + 9.5f, 0, 5, 19, 3.2f);
            for (int i = 0; i < 6; i++) { float a = i * Mathf.Tau / 6 + .3f; var o = new Vector3(Mathf.Cos(a) * 7.4f, 1.05f, Mathf.Sin(a) * 7.4f); k.Tube(o, o + Vector3.Up * .35f, .26f, .32f, 0x3A4147, 10); k.Ball(o + Vector3.Up * .4f, new Vector3(.24f, .08f, .24f), 0xFFE9B8, 10, true); } k.Rest();
        }
        public const float LadyScale = 12.5f; public Node3D Lady { get; private set; }
        void RaiseLady() { if (GodotObject.IsInstanceValid(Lady)) Lady.QueueFree(); var p = Map.Lady; float top = City.Height(p) - .4f + 6.1f; Lady = new Node3D { Name = "Lady", Position = new Vector3(p.X, top, -p.Z), Rotation = new Vector3(0, Mathf.Pi / 2, 0), Scale = Vector3.One * LadyScale }; AddChild(Lady); var hold = new People.Hold { R = new Vector3(.46f, 1.84f, -.1f), Greet = true }; Lady.AddChild(new MeshInstance3D { Name = "Near", Mesh = People.Statue(Human.LadyLook, "idle0", .6f, 0, Vector3.Zero, 0, hold), VisibilityRangeEnd = 260, VisibilityRangeEndMargin = 12 }); Lady.AddChild(new MeshInstance3D { Name = "Far", Mesh = People.Statue(Human.LadyLook, "idle0", .6f, 2, Vector3.Zero, 0, hold), VisibilityRangeBegin = 260, VisibilityRangeEnd = 1800, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); }
    }
    public sealed partial class Human
    {
        /// <summary>La statue a l'allure de « Neon detective », le modèle de NiloJoe.</summary>
        internal static Look LadyLook => Portrait(Self.Suit(Self.Clean(null), System.Array.Find(Self.Costumes, c => c.Name == "Neon detective")));
        /// <summary>Maillot, short et chaussures d'une équipe de football.</summary>
        public void WearTeam(int look, int top, int legs) { int n = look % 24; var g = new Rng(n * 17 + 3); Put(Design(n, n % 3 == 0, 21 + n % 14, 1, null, null, g.Pick(Skins), g.Pick(Hairs), top, legs, 0xF0EEE6, -1, 1, Extra.Shorts), n, 26, 1); }
    }
}
