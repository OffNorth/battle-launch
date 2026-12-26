using System;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Rustwater, la ville pauvre de l'ouest : cabanes de planches et de tôle, caravanes, petites maisons de parpaings, et tout ce qui traîne autour.</summary>
    public sealed partial class World3D
    {
        static void Shack(MeshKit k, Site l, Vector3 c, float f, Side face, int seed, Rng r, Action<float, float, float, float, float, float> S)
        {
            int kind = l.Style % 3; float w = l.W, d = l.D, h = l.H, hw = w * .5f, hd = d * .5f; int tone = new[] { 0x8FA3A0, 0xB08E66, 0xA7694E, 0x7F8C6A, 0xC0AE8A, 0x6E8494 }[l.Style / 3 % 6]; var rust = new Ink(0x8A5A3E, Surf.Rust, 1); var sheet = new Ink(0x9A9C98, Surf.Corrugated, 1); var wood = new Ink(0x7A5F45, Surf.Planks, 1); Vector3 P(float x, float y, float z) => c + new Vector3(x, y, f * z);
            var back = new Side(P(0, 0, -hd), -face.N); var left = new Side(P(-hw, 0, 0), Vector3.Left); var right = new Side(P(hw, 0, 0), Vector3.Right); k.Contact(c.X - hw, c.Z - hd, c.X + hw, c.Z + hd, Plate + .02f, .9f, .5f);
            if (kind == 1)
            {   // Caravane sur cales : caisse de tôle, bandeau, marchepied, auvent rapiécé.
                foreach (int a in new[] { -1, 1 }) foreach (float x in new[] { -hw * .7f, 0, hw * .7f }) k.Box(P(x, .25f, a * hd * .6f), new Vector3(.5f, .5f, .4f), new Ink(0x9B9A94, Surf.Concrete, 1)); k.Box(P(0, h * .5f + .25f, 0), new Vector3(w, h - .5f, d), new Ink(0xD5D3C6, Surf.Corrugated, 1.1f)); k.Box(P(0, 1.15f, 0), new Vector3(w + .04f, .5f, d + .04f), new Ink(tone, Surf.PaintMetal, 1)); k.Loft(P(0, h, 0), new Vector2(w + .1f, d + .1f), new Vector2(w - .4f, d * .4f), .28f, Vector2.Zero, sheet); k.Box(P(0, .25f, hd * .8f), new Vector3(1.2f, .22f, .7f), wood); k.Box(P(0, .3f, hd + .45f), new Vector3(1.3f, .2f, .7f), wood);
            }
            else
            {
                k.Box(P(0, h * .5f, 0), new Vector3(w, h, d), new Ink(tone, kind == 0 ? Surf.Planks : Surf.BrickPainted, 1)); float lift = kind == 0 ? .9f : .4f; var a = P(-hw - .4f, h, -hd - .4f); var b = P(-hw - .4f, h + lift, hd + .6f); var e = P(hw + .4f, h + lift, hd + .6f); var g = P(hw + .4f, h, -hd - .4f); k.Quad(a, b, e, g, rust); k.Quad(g, e, b, a, rust); k.Quad(a + Vector3.Up * .07f, b + Vector3.Up * .07f, e + Vector3.Up * .07f, g + Vector3.Up * .07f, l.Style % 2 == 0 ? rust : sheet); k.Quad(g + Vector3.Up * .07f, e + Vector3.Up * .07f, b + Vector3.Up * .07f, a + Vector3.Up * .07f, l.Style % 2 == 0 ? rust : sheet);
                k.Box(P(0, h + lift * .5f, hd - .08f), new Vector3(w, lift, .14f), new Ink(tone, Surf.Planks, 1)); foreach (int s in new[] { -1, 1 }) { var p = P(s * (hw - .06f), h, -hd); var q = P(s * (hw - .06f), h, hd); var u = P(s * (hw - .06f), h + lift, hd); k.Quad(p, q, u, u, wood); k.Quad(u, u, q, p, wood); }
                for (int i = 0; i < 2; i++) { float x = r.Range(-hw * .7f, hw * .7f), y = r.Range(.6f, h - .7f); k.Slab(i == 0 ? back : right, x * (i == 0 ? 1 : d / w), y, .03f, 1.4f, 1, .05f, i == 0 ? sheet : rust); }
            }
            k.Door(face, 0, new[] { 0x5A3A26, 0x2F6F73, 0x8E4A38 }[l.Style % 3], 0x4A4036, false); foreach (int s in new[] { -1, 1 }) k.Window(face, s * w * .32f, 1.55f, 1.1f, .95f, 0x5A4A3A, seed + s); k.Window(back, 0, 1.6f, 1.2f, .8f, 0x5A4A3A, seed + 5); k.Window(left, 0, 1.6f, 1, .8f, 0x5A4A3A, seed + 6);
            var t = new Rng(l.Id * 31 + 5); k.At(1, true, () =>
            {
                foreach (int s in new[] { -1, 1 }) k.Tube(P(s * 1.5f, 0, hd + 1.7f), P(s * 1.5f, 2.35f, hd + 1.7f), .05f, .05f, wood, 5); k.Box(P(0, 2.42f, hd + .9f), new Vector3(3.6f, .06f, 2), t.Chance(.5f) ? rust : sheet);
                // Citerne, pneus, bidons, palettes, linge qui sèche, antenne.
                var tank = P(-hw - 1.1f, 0, -hd * .4f); if (l.Style % 2 == 0) { k.Box(tank + Vector3.Up * .4f, new Vector3(1.1f, .8f, 1.1f), new Ink(0x9B9A94, Surf.Concrete, 1)); k.Tube(tank + Vector3.Up * .8f, tank + Vector3.Up * 2, .52f, .52f, new Ink(0x2E5C86, Surf.PaintMetal, 1), 14); } else for (int i = 0; i < 3; i++) k.Tube(tank + new Vector3(0, i * .22f, 0), tank + new Vector3(.06f * i, i * .22f + .2f, 0), .34f, .34f, new Ink(0x1D1E20, Surf.Rubber, 1), 14);
                for (int i = 0; i < 2 + l.Style % 2; i++) { var p = P(hw + .6f + i * .1f, 0, -hd + .8f + i * .75f); k.Tube(p, p + Vector3.Up * .88f, .29f, .29f, new Ink(new[] { 0x2F6F73, 0xA8432E, 0xC99A3A }[(l.Style + i) % 3], Surf.Rust, 1), 12); }
                for (int i = 0; i < 3; i++) k.Box(P(hw * .55f, .08f + i * .15f, hd + .7f), new Vector3(1.1f, .1f, .9f), wood); if (l.Yard > 2) { Vector3 a = P(-hw * .8f, 0, -hd - 2.4f), b = P(hw * .8f, 0, -hd - 2.4f); foreach (var p in new[] { a, b }) k.Tube(p, p + Vector3.Up * 2, .04f, .04f, wood, 5); k.Tube(a + Vector3.Up * 1.95f, b + Vector3.Up * 1.95f, .01f, .01f, 0xD8D4C8, 3); for (float x = -hw * .6f; x < hw * .7f; x += 1.05f) k.Box(P(x, 1.5f, -hd - 2.4f), new Vector3(.7f, .85f, .02f), MeshKit.Cloth(new[] { 0xF1ECE0, 0xB8433A, 0x33475B, 0xE0A030, 0x5F8A7A }[t.Range(0, 5)])); }
                k.Tube(P(-hw * .5f, h, -hd * .5f), P(-hw * .5f, h + 2.2f, -hd * .5f), .02f, .02f, 0x6E7478, 4); for (int i = 0; i < 4; i++) k.Box(P(-hw * .5f, h + 1.5f + i * .2f, -hd * .5f), new Vector3(.9f - i * .15f, .02f, .02f), 0x9AA0A4);
            });
            // Clôture de bric et de broc sur un côté.
            k.At(1, true, () => { for (float z = -hd - l.Yard + .6f; z < hd + 1.4f; z += 1.25f) k.Box(P(hw + l.Flank + 1.3f, .55f, z), new Vector3(.05f, 1.1f + t.Range(-.12f, .14f), 1.15f), t.Chance(.35f) ? sheet : t.Chance(.4f) ? rust : wood); });
        }
    }
}
