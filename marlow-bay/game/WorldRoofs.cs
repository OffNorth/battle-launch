using System;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Toits où l'on monte par le hall : garde-corps, sortie de l'ascenseur et aire d'hélicoptère. Mêmes cotes dans les deux jeux de décor.</summary>
    public sealed partial class World3D
    {
        static void Rooftop(MeshKit k, Lot l, Action<float, float, float, float, float, float> S)
        {
            float w = l.TopW, d = l.TopD, y = l.Top + Plate, x = w * .5f, z = d * .5f; bool rich = k.Rich; Ink I(int rgb, Surf s, float g = 1) => rich ? new Ink(rgb, s, g) : Art.Uv(rgb); var wall = I(0xA8A498, Surf.Concrete); var iron = I(0x3A4147, Surf.PaintMetal); var white = I(0xECEAE0, Surf.Plain, .8f); var amber = I(0xE0A030, Surf.Plain, .8f);
            // Murs solides jusqu'au niveau où l'on marche ; une tour a un étage en retrait.
            if (l.Kind == LotKind.Tower) { float low = l.H * .62f; S(0, low * .5f + Plate * .5f, 0, l.W, low + Plate, l.D); S(0, (low + y) * .5f, 0, w, y - low, d); } else S(0, y * .5f, 0, l.W, y, l.D);
            k.Flat(-x, -z, x, z, y + .012f, I(0x77797A, Surf.Concrete, 1.1f));
            foreach (int e in new[] { -1, 1 }) { k.Box(new Vector3(e * (x - .12f), y + .55f, 0), new Vector3(.24f, 1.1f, d), wall); k.Box(new Vector3(0, y + .55f, e * (z - .12f)), new Vector3(w - .48f, 1.1f, .24f), wall); S(e * (x - .12f), y + .55f, 0, .24f, 1.1f, d); S(0, y + .55f, e * (z - .12f), w, 1.1f, .24f); }
            // Cabine de l'ascenseur, dans un coin du fond, et son antenne.
            var h = l.Hut; k.Box(new Vector3(h.X, y + 1.35f, h.Z), new Vector3(3.2f, 2.7f, 2.4f), wall); k.Box(new Vector3(h.X, y + 2.76f, h.Z), new Vector3(3.5f, .14f, 2.7f), iron); S(h.X, y + 1.35f, h.Z, 3.2f, 2.7f, 2.4f); float f = h.Z + 1.2f; k.Box(new Vector3(h.X, y + 1.1f, f + .02f), new Vector3(1.5f, 2.2f, .08f), iron); foreach (int e in new[] { -1, 1 }) k.Box(new Vector3(h.X + e * .35f, y + 1.06f, f + .05f), new Vector3(.66f, 2.05f, .06f), I(0xC9CED1, Surf.Steel, .8f)); k.Box(new Vector3(h.X, y + 2.4f, f + .06f), new Vector3(1.2f, .16f, .1f), 0xFFE2B0, true); k.Box(new Vector3(h.X, y + .02f, f + .7f), new Vector3(1.8f, .03f, 1.1f), iron);
            float mast = l.Kind == LotKind.Tower ? 10 : 3.4f; k.Tube(new Vector3(h.X - 1, y + 2.8f, h.Z), new Vector3(h.X - 1, y + 2.8f + mast, h.Z), .1f, .04f, 0xCDD3D6, 5); k.Ball(new Vector3(h.X - 1, y + 2.8f + mast, h.Z), Vector3.One * (mast > 5 ? .4f : .16f), 0xFF4433, 6, true);
            // Groupe froid ou citerne, dans l'autre coin.
            float ox = x - 2, oz = -z + 1.9f; if (w > 14) { if (l.Kind == LotKind.Apartment && l.Style % 3 == 0) { k.Tube(new Vector3(ox, y + .7f, oz), new Vector3(ox, y + 2.9f, oz), 1.3f, 1.3f, I(0x8A6B4A, Surf.Planks), 12); k.Tube(new Vector3(ox, y + 2.9f, oz), new Vector3(ox, y + 3.8f, oz), 1.4f, .1f, iron, 12); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) k.Tube(new Vector3(ox + a * .8f, y, oz + b * .8f), new Vector3(ox + a * .8f, y + .75f, oz + b * .8f), .07f, .07f, iron, 5); S(ox, y + 1.9f, oz, 2.3f, 3.8f, 2.3f); } else { k.Box(new Vector3(ox, y + .7f, oz), new Vector3(2.4f, 1.3f, 1.6f), I(0xB4B8B6, Surf.PaintMetal)); foreach (int a in new[] { -1, 1 }) k.Tube(new Vector3(ox + a * .58f, y + 1.35f, oz), new Vector3(ox + a * .58f, y + 1.43f, oz), .45f, .45f, iron, 12); S(ox, y + .7f, oz, 2.4f, 1.4f, 1.6f); } }
            if (!l.Pad) return;
            // Aire d'atterrissage : cercle, grand H, balises.
            var p = l.Spot; const float R = 4.3f; float t = y + .03f; const int N = 32; for (int i = 0; i < N; i++) { float a = i * Mathf.Tau / N, b = (i + 1) * Mathf.Tau / N; Vector3 P(float g, float r) => new(p.X + Mathf.Sin(g) * r, t, p.Z + Mathf.Cos(g) * r); k.Quad(P(b, R), P(b, R - .32f), P(a, R - .32f), P(a, R), amber); }
            foreach (int e in new[] { -1, 1 }) k.Flat(p.X + e * 1.15f - .3f, p.Z - 1.7f, p.X + e * 1.15f + .3f, p.Z + 1.7f, t, white); k.Flat(p.X - .85f, p.Z - .3f, p.X + .85f, p.Z + .3f, t, white);
            for (int i = 0; i < 8; i++) { float a = (i + .5f) * Mathf.Tau / 8; k.Ball(new Vector3(p.X + Mathf.Sin(a) * (R + .15f), y + .05f, p.Z + Mathf.Cos(a) * (R + .15f)), new Vector3(.1f, .06f, .1f), 0x7CFF9A, 6, true); }
        }
    }
}
