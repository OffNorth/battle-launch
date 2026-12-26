using System;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Les domaines de Pearl Cay : trois styles de grandes villas, allée et garage, grande piscine avec bain à bulles, pavillon, palmiers.</summary>
    public sealed partial class World3D
    {
        static void Estate(MeshKit k, Site l, Vector3 c, float f, Side face, int seed, Rng r, Action<float, float, float, float, float, float> S)
        {
            int style = l.Style % 3; float w = l.W, d = l.D, hw = w * .5f, hd = d * .5f; var wall = MeshKit.Wall(style == 0 ? 0xF4F2EC : style == 1 ? 0xE9D5B2 : new[] { 0xF2D3C8, 0xCFE6DF, 0xF3E6B8 }[l.Style / 3 % 3]); var trim = new Ink(style == 0 ? 0x3A4146 : style == 1 ? 0xF3EAD8 : 0xFBF8F0, Surf.Concrete, .9f); int frame = style == 0 ? 0x22282C : style == 1 ? 0x5A3A26 : 0xF4F0E6; var tile = new Ink(0xB3583A, Surf.RoofTiles, 1);
            Vector3 P(float x, float y, float z) => c + new Vector3(x, y, f * z); void Hip(Vector3 b, float x, float z, float h) { k.Box(b + Vector3.Up * .1f, new Vector3(x + 1.6f, .2f, z + 1.6f), trim); k.Loft(b + Vector3.Up * .2f, new Vector2(x + 1.7f, z + 1.7f), new Vector2(Mathf.Max(.6f, x - z), .5f), h, Vector2.Zero, tile); }
            // Corps de logis, étage en retrait et aile du garage.
            k.Contact(c.X - hw, c.Z - hd, c.X + hw, c.Z + hd, Plate + .02f, 1.4f, .5f); k.Box(P(0, 2.2f, 0), new Vector3(w, 4.4f, d), wall); float uw = w * .58f, ud = d * .78f, ux = -w * .13f; k.Box(P(ux, 6.3f, 0), new Vector3(uw, 3.8f, ud), wall);
            if (style == 1) { Hip(P(ux, 8.2f, 0), uw, ud, 2.6f); k.Box(P(0, 4.45f, 0), new Vector3(w + .8f, .22f, d + .8f), trim); } else { k.Box(P(0, 4.5f, 0), new Vector3(w + (style == 0 ? 2.4f : 1), .3f, d + (style == 0 ? 2.4f : 1)), trim); k.Box(P(ux, 8.3f, 0), new Vector3(uw + (style == 0 ? 2.6f : 1), .26f, ud + (style == 0 ? 2 : 1)), trim); if (style == 2) for (int i = 0; i < 3; i++) k.Box(P(ux, 8.7f + i * .5f, ud * .5f - .5f), new Vector3(5.4f - i * 1.5f, .5f, .7f), trim); }
            var back = new Side(P(0, 0, -hd), -face.N); var up = new Side(P(ux, 0, ud * .5f), face.N); var gup = new Side(P(ux, 0, -ud * .5f), -face.N); float gx = hw - 5.2f;
            foreach (float x in new[] { -hw + 3.4f, -hw + 8.2f, 6.6f }) if (x < gx - 5.4f) k.Window(face, x, 1.95f, 3.8f, 2.9f, frame, seed + (int)x); for (int i = 0; i < 6; i++) k.Window(back, -hw + w / 12 + i * w / 6, 1.95f, w / 6 - .7f, 3.1f, frame, seed + i + 9); for (int i = -1; i <= 1; i++) { k.Window(up, i * uw * .31f, 6.2f, uw * .24f, 2.2f, frame, seed + i + 20); k.Window(gup, i * uw * .31f, 6.2f, uw * .27f, 2.5f, frame, seed + i + 30); } foreach (int e in new[] { -1, 1 }) { var s = new Side(P(e * hw, 0, 0), new Vector3(e, 0, 0)); foreach (int q in new[] { -1, 1 }) k.Window(s, q * 5, 1.9f, 2.4f, 1.9f, frame, seed + e + q + 50); }
            // Entrée : perron, colonnes et porte à deux battants.
            k.Entrance(face, 0, 1.9f, 2.7f, frame, seed); k.Slab(face, 0, 3.7f, 1.6f, 6.4f, .3f, 3.2f, trim); for (int i = 0; i < 2; i++) k.Slab(face, 0, .05f + i * .1f, 2.1f - i * .4f, 7 - i, .1f, 3.6f, new Ink(0xD9D2C4, Surf.Stone, 1)); foreach (int e in new[] { -1, 1 }) foreach (float x in new[] { 2.7f, 1.9f }) { if (style != 1 && x < 2) continue; var a = face.At(e * x, .2f, 2.9f); k.Tube(a, a + Vector3.Up * 3.35f, style == 0 ? .1f : .22f, style == 0 ? .1f : .18f, trim, style == 0 ? 6 : 12); }
            // Garage double et son allée jusqu'à la rue ; allée piétonne.
            float street = l.SidewalkZ - hd; k.Slab(face, gx, 1.45f, .06f, 7.4f, 2.7f, .12f, new Ink(style == 1 ? 0x6E4A30 : 0xD6D8D8, Surf.Corrugated, .9f)); k.Slab(face, gx, 2.95f, .12f, 7.9f, .18f, .2f, trim); var pave = new Ink(0xBDB4A4, Surf.Plaza, 1); if (street > 2) { float z0 = c.Z + f * hd, z1 = c.Z + f * (hd + street); k.Flat(c.X + gx - 3.8f, Math.Min(z0, z1), c.X + gx + 3.8f, Math.Max(z0, z1), Plate + .035f, pave); k.Flat(c.X - 1.4f, Math.Min(z0, z1), c.X + 1.4f, Math.Max(z0, z1), Plate + .035f, pave); }
            if (street > 6) k.At(1, true, () =>
            {
                float z = hd + street - .9f; void Low(float x0, float x1) { if (x1 - x0 < 1) return; k.Box(P((x0 + x1) * .5f, .45f, z), new Vector3(x1 - x0, .9f, .35f), wall); k.Box(P((x0 + x1) * .5f, .94f, z), new Vector3(x1 - x0 + .1f, .1f, .5f), trim); S(c.X + (x0 + x1) * .5f, .5f, c.Z + f * z, x1 - x0, 1, .4f); } Low(-hw - 4, -2.2f); Low(2.2f, gx - 4.4f); Low(gx + 4.4f, hw + 4);
                foreach (float x in new[] { -2.2f, 2.2f, gx - 4.4f, gx + 4.4f }) { k.Box(P(x, .8f, z), new Vector3(.6f, 1.6f, .6f), wall); k.Box(P(x, 1.64f, z), new Vector3(.76f, .1f, .76f), trim); k.Ball(P(x, 1.86f, z), Vector3.One * .17f, new Ink(0xFFF0C8, Surf.Plain, .5f, 0, true), 10); }
                for (float x = -hw + 1; x < gx - 5; x += 2.2f) if (Mathf.Abs(x) > 3.6f) { if ((int)(x + 90) % 2 == 0) k.Flowers(P(x, .3f, hd + 1.1f), new Vector3(.6f, .45f, .5f), new[] { 0xB8508A, 0xE0A030, 0xF1ECE0 }[Math.Abs((int)x) % 3], 6); else k.Bush(P(x, .4f, hd + 1.1f), new Vector3(.75f, .6f, .6f), 0x4C7F3C); }
            });
            foreach (int e in new[] { -1, 1 }) k.Tree(P(e * 5.4f, 0, hd + street * .6f), true, r); if (l.Yard <= 6) return;
            // Terrasse, grande piscine, bain à bulles, pavillon de bain.
            float pz = -hd - 10, pw = Mathf.Min(20, w * .52f); var deck = new Ink(style == 0 ? 0xCFCBC2 : 0xD8C6A6, Surf.Plaza, 1); var rim = new Ink(0xECE6DA, Surf.Concrete, .8f); var water = new Ink(0x23A9C4, Surf.Plain, .05f); k.Flat(c.X - hw, Math.Min(P(0, 0, -hd).Z, P(0, 0, -hd - 17).Z), c.X + hw, Math.Max(P(0, 0, -hd).Z, P(0, 0, -hd - 17).Z), Plate + .02f, deck);
            k.Box(P(-2, .04f, pz), new Vector3(pw, .1f, 8), water); foreach (int e in new[] { -1, 1 }) { k.Box(P(-2, .07f, pz + e * 4.25f), new Vector3(pw + 1, .14f, .5f), rim); k.Box(P(-2 + e * (pw * .5f + .25f), .07f, pz), new Vector3(.5f, .14f, 8), rim); }
            var spa = P(-2 + pw * .5f + 3, 0, pz - 1.6f); k.Tube(spa, spa + Vector3.Up * .5f, 1.9f, 1.9f, rim, 20); k.Tube(spa + Vector3.Up * .5f, spa + Vector3.Up * .53f, 1.55f, 1.55f, water, 20); S(spa.X, .3f, spa.Z, 3.2f, .6f, 3.2f);
            var hut = P(hw - 3.2f, 0, pz + 1.5f); if (pw * .5f + 6.6f < hw - 1) { foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { k.Box(hut + new Vector3(a * 1.9f, 1.3f, b * 1.9f), new Vector3(.18f, 2.6f, .18f), trim); } k.Box(hut + Vector3.Up * 2.7f, new Vector3(4.6f, .2f, 4.6f), trim); k.Box(hut + new Vector3(.9f, .55f, 0), new Vector3(.7f, 1.1f, 3), wall); S(hut.X + .9f, .55f, hut.Z, .7f, 1.1f, 3); }
            k.At(1, false, () =>
            {
                for (int q = 0; q < 5; q++) { var p = P(-2 - pw * .5f + 1.4f + q * (pw - 2.8f) / 4, 0, pz + 6.1f); k.Box(p + Vector3.Up * .32f, new Vector3(.74f, .1f, 1.5f), MeshKit.Cloth(style == 2 ? 0x2FA7B8 : 0xF6F2E8)); k.Loft(p + new Vector3(0, .34f, f * .95f), new Vector2(.74f, .5f), new Vector2(.74f, .1f), .46f, new Vector2(0, f * .2f), MeshKit.Cloth(style == 2 ? 0x2FA7B8 : 0xF6F2E8)); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) k.Box(p + new Vector3(a * .3f, .14f, b * .6f), new Vector3(.05f, .28f, .05f), MeshKit.Wood(0x9A6B44)); if (q % 2 == 1) k.Parasol(p + new Vector3(1.1f, 0, 0), 1.6f, 2.3f, style == 1 ? 0xB3583A : 0x2F6F73, 0xF6F2E8); }
                foreach (int e in new[] { -1, 1 }) k.Tube(P(-2 - pw * .5f + .8f, -.1f, pz + 4.1f + e * .28f), P(-2 - pw * .5f + .8f, 1, pz + 4.1f + e * .28f), .025f, .025f, new Ink(0xC9CED1, Surf.Steel, 1, .95f), 8);
            });
            foreach (int e in new[] { -1, 1 }) { k.Tree(P(e * (hw - 1), 0, -hd - 16), true, r); k.Tree(P(e * (hw + 3.4f), 0, -hd - 3), true, r); k.At(1, true, () => k.HedgeRow(P(e * (hw + 4.6f), 0, -hd - 17.5f), P(e * (hw + 4.6f), 0, hd + street - 1.4f), 1, 1.9f)); }
        }
    }
}
