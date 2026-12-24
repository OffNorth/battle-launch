using System;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Repère collé à une façade : origine au sol, R vers la droite vue de face, N vers l'extérieur.</summary>
    public readonly struct Side
    {
        public readonly Vector3 O, R, N; public Side(Vector3 o, Vector3 n) { O = o; N = n; R = new Vector3(-n.Z, 0, n.X); }
        public Vector3 At(float r, float u, float n) => O + R * r + Vector3.Up * u + N * n;
        public Vector3 Size(float w, float h, float d) => new(Mathf.Abs(R.X) * w + Mathf.Abs(N.X) * d, h, Mathf.Abs(R.Z) * w + Mathf.Abs(N.Z) * d);
        public Side Move(float r, float u, float n) => new(At(r, u, n), N);
    }

    /// <summary>Éléments d'architecture et de mobilier, partagés par tous les bâtiments en qualité Medium et plus.</summary>
    public sealed partial class MeshKit
    {
        static readonly Ink Iron = new(0x2D3338, Surf.PaintMetal, 1.2f, .1f), Chrome = new(0xC9CED1, Surf.Steel, 1.3f, .95f), Rubber = new(0x17181A, Surf.Rubber, 1.1f), Dark = new(0x15171A, Surf.Plain, .9f), Stone = new(0xBDB7AA, Surf.Concrete, 1);
        public static Ink Cloth(int rgb) => new(rgb, Surf.Cotton, 1.15f); public static Ink Metal(int rgb, float rough = 1) => new(rgb, Surf.PaintMetal, rough, .1f); public static Ink Wood(int rgb) => new(rgb, Surf.Planks, 1); public static Ink Wall(int rgb) => new(rgb, Surf.Plaster, 1.35f);
        /// <summary>Exécute un dessin à un niveau de détail donné, arêtes vives si `sharp` (4 fois moins de triangles).</summary>
        public void At(int lod, bool sharp, Action draw) { int l = Lod; float b = Bevel; Lod = Math.Max(l, lod); if (sharp) Bevel = 0; draw(); Lod = l; Bevel = b; }
        /// <summary>Boîte posée dans le repère d'une façade ; (r, u, n) est son centre.</summary>
        public void Slab(Side s, float r, float u, float n, float w, float h, float d, Ink k) => Box(s.At(r, u, n), s.Size(w, h, d), k);
        void Bar(Vector3 a, Vector3 b, float r, Ink k, int sides = 6) { float v = Bevel; Bevel = 0; Tube(a, b, r, r, k, sides, false); Bevel = v; }

        /// <summary>Vitre avec une vraie pièce derrière (calculée par pixel). mode 4 : fenêtre, 5 : vitrine, 6 : porte vitrée à deux battants.</summary>
        public void Pane(Side s, float r, float u, float n, float w, float h, int frame, int mode, int seed)
        {
            var a = s.At(r - w * .5f, u - h * .5f, n); var b = s.At(r + w * .5f, u - h * .5f, n); var q = Of(Kind.Wall); int i = q.V.Count; QuadUv(a, a + Vector3.Up * h, b + Vector3.Up * h, b, Vector2.Zero, new Vector2(0, h), new Vector2(w, h), new Vector2(w, 0), Kind.Wall, new Ink(frame, Surf.Plain));
            float data = (int)Surf.Plain + 32 * mode + 512 * (seed & 255); for (int k = 0; k < 4; k++) { q.W.Add(new Vector2(w, h)); q.D[i + k] = data; }
        }
        /// <summary>Quatre murs percés de fenêtres, sans toit.</summary>
        public void Shell(Vector3 c, float w, float d, float h, int style, Ink ink, int seed, int shop = 0, bool dark = false)
        {
            float x = w * .5f, z = d * .5f; void Side(Vector3 a, Vector3 b, float len, bool front) { var q = Of(Kind.Wall); int i = q.V.Count; QuadUv(a, a + Vector3.Up * h, b + Vector3.Up * h, b, Vector2.Zero, new Vector2(0, h), new Vector2(len, h), new Vector2(len, 0), Kind.Wall, ink); float data = (int)ink.S + 32 * (style + (front ? 8 : 0)) + 512 * (seed * 37 & 255) + (dark ? 131072 : 0); for (int k = 0; k < 4; k++) { q.W.Add(new Vector2(len, h)); q.D[i + k] = data; } }
            Side(new Vector3(c.X - x, c.Y, c.Z - z), new Vector3(c.X + x, c.Y, c.Z - z), w, shop < 0); Side(new Vector3(c.X + x, c.Y, c.Z - z), new Vector3(c.X + x, c.Y, c.Z + z), d, false); Side(new Vector3(c.X + x, c.Y, c.Z + z), new Vector3(c.X - x, c.Y, c.Z + z), w, shop > 0); Side(new Vector3(c.X - x, c.Y, c.Z + z), new Vector3(c.X - x, c.Y, c.Z - z), d, false);
        }
        /// <summary>Fenêtre complète : vitre, dormant, appui, et volets si demandé. `u` : hauteur du centre.</summary>
        public void Window(Side s, float r, float u, float w, float h, int frame, int seed, int shutter = -1)
        {
            Pane(s, r, u, .035f, w, h, frame, 4, seed); var f = new Ink(frame, Surf.WoodPainted, 1); At(1, true, () =>
            {
                Slab(s, r, u + h * .5f + .05f, .05f, w + .24f, .1f, .12f, f); Slab(s, r - w * .5f - .05f, u, .05f, .1f, h, .1f, f); Slab(s, r + w * .5f + .05f, u, .05f, .1f, h, .1f, f);
                if (shutter >= 0) foreach (int e in new[] { -1, 1 }) { var k = new Ink(shutter, Surf.Siding, 1); Slab(s, r + e * (w * .5f + .1f + w * .25f), u, .04f, w * .48f, h + .06f, .05f, k); }
            }); At(1, false, () => Slab(s, r, u - h * .5f - .05f, .09f, w + .3f, .09f, .2f, Stone));
        }
        /// <summary>Porte d'entrée pleine : panneaux, imposte, poignée, marche et applique.</summary>
        public void Door(Side s, float r, int color, int frame, bool lamp = true)
        {
            var k = new Ink(color, Surf.WoodPainted, .8f); var f = new Ink(frame, Surf.WoodPainted, 1); Slab(s, r, 1.06f, .04f, 1.02f, 2.12f, .06f, k); Pane(s, r, 2.33f, .05f, 1.02f, .34f, frame, 4, (int)(s.O.X * 3) & 255);
            At(1, true, () => { foreach (int e in new[] { -1, 1 }) { Slab(s, r + e * .57f, 1.28f, .06f, .12f, 2.56f, .16f, f); Slab(s, r + e * .24f, 1.52f, .075f, .32f, .86f, .025f, k); Slab(s, r + e * .24f, .58f, .075f, .32f, .7f, .025f, k); } Slab(s, r, 2.58f, .07f, 1.32f, .13f, .2f, f); });
            At(1, false, () => Slab(s, r, .03f, .45f, 1.7f, .12f, .9f, Stone)); At(2, false, () => { Ball(s.At(r + .4f, 1.04f, .12f), Vector3.One * .038f, Chrome, 8); if (lamp) { Slab(s, r + .95f, 2.08f, .07f, .11f, .2f, .12f, Iron); Ball(s.At(r + .95f, 1.98f, .13f), new Vector3(.065f, .09f, .065f), new Ink(0xFFE2B0, Surf.Plain, .5f, 0, true), 8); } });
        }
        /// <summary>Entrée vitrée à deux battants, dans un portique ; `band` : bandeau au-dessus.</summary>
        public void Entrance(Side s, float r, float w, float h, int frame, int seed)
        {
            var f = Metal(frame); Pane(s, r, h * .5f, .1f, w, h, 0x30363B, 6, seed); foreach (int e in new[] { -1, 1 }) Slab(s, r + e * (w * .5f + .09f), h * .5f + .06f, .1f, .18f, h + .12f, .26f, f); Slab(s, r, h + .1f, .1f, w + .36f, .2f, .26f, f);
            At(1, false, () => { Slab(s, r, .015f, .7f, w + .7f, .05f, 1.2f, new Ink(0x6E6A64, Surf.Concrete, 1)); Slab(s, r, .045f, .62f, w * .8f, .015f, .8f, new Ink(0x2A2624, Surf.Cotton, 1.3f)); });
        }
        /// <summary>Store en toile à rayures : bandes inclinées, lambrequin et bras.</summary>
        public void Awning(Side s, float r, float u, float w, float deep, int a, int b)
        {
            int n = Mathf.Max(3, Mathf.RoundToInt(w / .55f)); if (n % 2 == 0) n++; float drop = deep * .42f; var up = (s.N * drop + Vector3.Up * deep).Normalized();
            for (int i = 0; i < n; i++)
            {
                float x0 = r - w * .5f + w * i / n, x1 = r - w * .5f + w * (i + 1) / n; var k = Cloth(i % 2 == 0 ? a : b); Vector3 p0 = s.At(x0, u, .05f), p1 = s.At(x1, u, .05f), q0 = s.At(x0, u - drop, deep), q1 = s.At(x1, u - drop, deep), v = Vector3.Down * .24f;
                Quad(q0, p0, p1, q1, k); Quad(q1, p1, p0, q0, k); Quad(q0 + v, q0, q1, q1 + v, k); Quad(q1 + v, q1, q0, q0 + v, k);
            }
            At(1, true, () => { foreach (int e in new[] { -1, 1 }) { Bar(s.At(r + e * (w * .5f - .06f), u - .75f, .06f), s.At(r + e * (w * .5f - .06f), u - drop, deep - .05f), .016f, Iron); } Bar(s.At(r - w * .5f, u - drop, deep), s.At(r + w * .5f, u - drop, deep), .018f, Iron); });
        }
        /// <summary>Garde-corps à barreaux entre deux points.</summary>
        public void Rail(Vector3 a, Vector3 b, float h, Ink k, float gap = .16f)
        {
            Bar(a + Vector3.Up * h, b + Vector3.Up * h, .026f, k); Bar(a + Vector3.Up * .1f, b + Vector3.Up * .1f, .016f, k); float len = a.DistanceTo(b); int n = Mathf.Max(1, Mathf.RoundToInt(len / gap)); for (int i = 0; i <= n; i++) { var p = a.Lerp(b, i / (float)n); Bar(p + Vector3.Up * .02f, p + Vector3.Up * h, i % 6 == 0 ? .02f : .009f, k, 4); }
        }
        /// <summary>Balcon : dalle, garde-corps, porte-fenêtre. Mêmes dimensions que l'original (3,2 x 1,2 m).</summary>
        public void Balcony(Side s, float r, float u, int rail, int seed, bool plant)
        {
            Slab(s, r, u, .6f, 3.2f, .14f, 1.2f, new Ink(0xCFC8B8, Surf.Concrete, 1)); Pane(s, r, u + 1.17f, .03f, 1.7f, 2.2f, 0xE4E0D6, 4, seed); var k = Metal(rail);
            At(1, false, () => { var o = s.Move(r, u + .07f, 0); if (seed % 3 == 0) { foreach (int e in new[] { -1, 1 }) Slab(o, e * 1.56f, .48f, .6f, .05f, .84f, 1.1f, k); Slab(o, 0, .48f, 1.16f, 3.16f, .84f, .05f, k); Slab(o, 0, .94f, 1.16f, 3.24f, .06f, .1f, k); } else { Rail(o.At(-1.56f, 0, 1.16f), o.At(1.56f, 0, 1.16f), .98f, k, .2f); foreach (int e in new[] { -1, 1 }) Rail(o.At(e * 1.56f, 0, .05f), o.At(e * 1.56f, 0, 1.16f), .98f, k, .2f); } });
            At(2, false, () => { var o = s.Move(r, u + .07f, 0); if (seed % 4 == 1) { Slab(o, -1.1f, .42f, .5f, .5f, .05f, .5f, Wood(0x9A6B44)); foreach (int e in new[] { -1, 1 }) Slab(o, -1.1f + e * .2f, .2f, .5f, .04f, .4f, .4f, Iron); Slab(o, -1.1f, .72f, .26f, .5f, .5f, .04f, Wood(0x9A6B44)); } if (seed % 5 == 2) { Bar(o.At(-1.3f, 1.55f, .9f), o.At(.9f, 1.55f, .9f), .008f, Iron, 4); for (int i = 0; i < 4; i++) Slab(o, -1.05f + i * .5f, 1.28f, .9f, .36f, .52f, .015f, Cloth(new[] { 0xE9E4DA, 0x7F95A3, 0xC98B7A, 0xE8E1D0 }[(i + seed) % 4])); } });
            if (plant) { var o = s.Move(r, u + .07f, 0); At(1, false, () => { Tube(o.At(1.1f, 0, .75f), o.At(1.1f, .3f, .75f), .15f, .19f, new Ink(0xA8603F, Surf.Plaster, 1.2f), 8); Bush(o.At(1.1f, .52f, .75f), new Vector3(.34f, .38f, .34f), 0x5E8F45); }); }
        }
        /// <summary>Climatiseur de façade.</summary>
        public void AirCon(Side s, float r, float u) => At(2, false, () => { Slab(s, r, u, .22f, .84f, .58f, .34f, Metal(0xDAD8D0, 1.1f)); Tube(s.At(r - .14f, u, .385f), s.At(r - .14f, u, .4f), .23f, .23f, Dark, 12); Tube(s.At(r - .14f, u, .4f), s.At(r - .14f, u, .408f), .05f, .05f, Chrome, 8); foreach (int e in new[] { -1, 1 }) Slab(s, r + e * .3f, u - .33f, .2f, .04f, .05f, .38f, Iron); Bar(s.At(r + .36f, u - .2f, .05f), s.At(r + .36f, u - 1.9f, .05f), .02f, Metal(0xDAD8D0), 5); });
        /// <summary>Descente d'eau avec colliers.</summary>
        public void Pipe(Side s, float r, float h, int rgb = 0x8E9AA0) => At(1, true, () => { var k = Metal(rgb); Bar(s.At(r, .1f, .09f), s.At(r, h, .09f), .05f, k, 8); for (float y = 1.2f; y < h; y += 2.6f) Slab(s, r, y, .06f, .15f, .05f, .12f, k); Bar(s.At(r, .1f, .09f), s.At(r, .04f, .22f), .05f, k, 8); });
        /// <summary>Corniche moulurée autour d'un volume, à la place d'un simple bandeau.</summary>
        public void Cornice(Vector3 c, float w, float d, float h, Ink k) { Box(c, new Vector3(w, h, d), k); At(1, true, () => { Box(c + Vector3.Up * (h * .5f + .05f), new Vector3(w + .22f, .1f, d + .22f), k); Box(c - Vector3.Up * (h * .5f + .05f), new Vector3(w - .14f, .1f, d - .14f), k); }); }
        /// <summary>Équipement de toit : groupes froids, gaines, sortie d'escalier.</summary>
        public void RoofGear(Vector3 c, float w, float d, int seed) => At(1, true, () =>
        {
            var r = new Rng(seed * 7 + 3); var m = Metal(0xB4B8B6, 1.3f); var hut = c + new Vector3((r.Value() - .5f) * w * .4f, 0, (r.Value() - .5f) * d * .3f); Box(hut + Vector3.Up * 1.1f, new Vector3(3, 2.4f, 2.6f), new Ink(0xA8A498, Surf.Concrete, 1)); Box(hut + new Vector3(0, .95f, -1.33f), new Vector3(.95f, 2, .06f), Metal(0x5D666C)); Box(hut + Vector3.Up * 2.36f, new Vector3(3.3f, .12f, 2.9f), Metal(0x6E767A));
            for (int i = 0; i < 4; i++) { var p = c + new Vector3((r.Value() - .5f) * (w - 5), 0, (r.Value() - .5f) * (d - 5)); if (p.DistanceTo(hut) < 3) continue; if (i % 2 == 0) { Box(p + Vector3.Up * .65f, new Vector3(1.9f, 1.1f, 1.3f), m); foreach (int e in new[] { -1, 1 }) Tube(p + new Vector3(e * .46f, 1.2f, 0), p + new Vector3(e * .46f, 1.28f, 0), .38f, .38f, Dark, 12); } else { Tube(p, p + Vector3.Up * .9f, .2f, .2f, m, 8, false); Tube(p + Vector3.Up * .95f, p + Vector3.Up * 1.15f, .34f, .08f, m, 8); } }
        });
        /// <summary>Banc public : lattes et piètements en fonte. L'assise est à 45 cm, comme à l'origine.</summary>
        public void Bench(Side s, float r, float len) => At(1, true, () =>
        {
            var w = Wood(0x9A6B44); for (int i = 0; i < 4; i++) Slab(s, r, .445f, -.18f + i * .12f, len, .035f, .095f, w); for (int i = 0; i < 3; i++) Slab(s, r, .62f + i * .125f, -.27f - i * .025f, len, .095f, .03f, w);
            foreach (int e in new[] { -1, 1 }) { float x = r + e * (len * .5f - .2f); Slab(s, x, .21f, .17f, .055f, .42f, .055f, Iron); Slab(s, x, .21f, -.2f, .055f, .42f, .055f, Iron); Slab(s, x, .405f, -.02f, .055f, .05f, .5f, Iron); Slab(s, x, .68f, -.255f, .05f, .55f, .04f, Iron); Slab(s, x, .62f, .02f, .06f, .035f, .42f, Iron); Slab(s, x, .53f, .2f, .04f, .18f, .04f, Iron); }
        });
        /// <summary>Lampadaire de 6 m avec crosse ; `n` : direction de la chaussée.</summary>
        public void Lamp(Vector3 p, Vector3 n)
        {
            var k = Metal(0x3A4147, 1.1f); Tube(p + Vector3.Up * .25f, p + Vector3.Up * 5.7f, .085f, .055f, k, 10, false); At(1, false, () => { Tube(p, p + Vector3.Up * .3f, .17f, .12f, k, 12); Tube(p + Vector3.Up * .3f, p + Vector3.Up * 1.1f, .115f, .1f, k, 12); Tube(p + Vector3.Up * 1.1f, p + Vector3.Up * 1.18f, .125f, .1f, k, 12); });
            Vector3 a = p + Vector3.Up * 5.65f; for (int i = 0; i < 4; i++) { float g0 = i * .38f, g1 = (i + 1) * .38f; Vector3 Q(float g) => a + n * (1 - Mathf.Cos(g)) * 1.15f + Vector3.Up * Mathf.Sin(g) * .42f; Bar(Q(g0), Q(g1), .04f, k, 7); }
            var h = a + n * 1.38f + Vector3.Up * .4f; bool z = Mathf.Abs(n.Z) > .5f; Loft(h - Vector3.Up * .07f, z ? new Vector2(.3f, .78f) : new Vector2(.78f, .3f), z ? new Vector2(.2f, .6f) : new Vector2(.6f, .2f), .12f, Vector2.Zero, k); Box(h - Vector3.Up * .08f, z ? new Vector3(.22f, .03f, .6f) : new Vector3(.6f, .03f, .22f), new Ink(0xFFE2B0, Surf.Plain, .5f, 0, true));
        }
        /// <summary>Parasol : toile à huit pans avec lambrequin, mât et pied.</summary>
        public void Parasol(Vector3 p, float r, float top, int rgb, int alt)
        {
            Bar(p, p + Vector3.Up * (top + .55f), .028f, new Ink(0xE6E2D6, Surf.PaintMetal, 1), 7); At(1, true, () => Tube(p, p + Vector3.Up * .09f, .3f, .26f, Stone, 12)); var a = p + Vector3.Up * (top + .5f);
            for (int i = 0; i < 8; i++) { float g0 = i * Mathf.Tau / 8, g1 = (i + 1) * Mathf.Tau / 8; Vector3 b = p + new Vector3(Mathf.Cos(g0) * r, top, Mathf.Sin(g0) * r), c = p + new Vector3(Mathf.Cos(g1) * r, top, Mathf.Sin(g1) * r), v = Vector3.Down * .17f; var k = Cloth(i % 2 == 0 ? rgb : alt); Quad(b, a, a, c, k); Quad(c, a, a, b, k); Quad(b + v, b, c, c + v, k); Quad(c + v, c, b, b + v, k); }
        }
        /// <summary>Table de terrasse et chaises.</summary>
        public void Table(Vector3 p, int chairs, int rgb, float turn)
        {
            Tube(p + Vector3.Up * .71f, p + Vector3.Up * .74f, .38f, .38f, new Ink(0xE4DED0, Surf.Plain, .5f), 16); Bar(p, p + Vector3.Up * .72f, .035f, Iron, 7); At(1, false, () =>
            {
                Tube(p, p + Vector3.Up * .03f, .24f, .22f, Iron, 12); var k = Metal(rgb, .9f); for (int i = 0; i < chairs; i++) { float g = turn + i * Mathf.Tau / chairs; var d = new Vector3(Mathf.Cos(g), 0, Mathf.Sin(g)); var t = new Vector3(-d.Z, 0, d.X); var c = p + d * .72f; Tube(c + Vector3.Up * .43f, c + Vector3.Up * .46f, .2f, .2f, k, 10); foreach (int a in new[] { -1, 1 }) { Bar(c + t * a * .15f - d * .14f, c + t * a * .15f - d * .13f + Vector3.Up * .44f, .013f, k, 5); Bar(c + t * a * .17f + d * .17f, c + t * a * .17f + d * .24f + Vector3.Up * .86f, .013f, k, 5); } for (int h = 0; h < 3; h++) Bar(c + t * -.18f + d * (.2f + h * .012f) + Vector3.Up * (.62f + h * .1f), c + t * .18f + d * (.2f + h * .012f) + Vector3.Up * (.62f + h * .1f), .014f, k, 5); }
            });
            At(2, false, () => { Tube(p + new Vector3(.12f, .74f, .1f), p + new Vector3(.12f, .83f, .1f), .032f, .04f, new Ink(0xF4F0E6, Surf.Plain, .4f), 10); Tube(p + new Vector3(-.14f, .74f, -.05f), p + new Vector3(-.14f, .755f, -.05f), .1f, .12f, new Ink(0xF4F0E6, Surf.Plain, .4f), 12); });
        }
        /// <summary>Conteneur maritime : tôle ondulée, longerons, montants et barres de porte.</summary>
        public void Container(Vector3 c, Vector3 s, int rgb)
        {
            var skin = new Ink(rgb, Surf.Corrugated, 1.2f, .2f); var k = Metal(rgb, 1.2f); Box(c, s - new Vector3(.1f, .1f, .1f), skin); float x = s.X * .5f - .06f, y = s.Y * .5f - .06f, z = s.Z * .5f - .06f; At(1, true, () =>
            {
                foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { Box(c + new Vector3(a * x, 0, b * z), new Vector3(.14f, s.Y, .14f), k); Box(c + new Vector3(0, a * y, b * z), new Vector3(s.X, .12f, .12f), k); Box(c + new Vector3(a * x, b * y, 0), new Vector3(.12f, .12f, s.Z), k); }
                Box(c + new Vector3(x + .03f, 0, 0), new Vector3(.05f, s.Y - .2f, s.Z - .2f), k); foreach (float q in new[] { -.75f, -.3f, .3f, .75f }) Bar(c + new Vector3(x + .08f, -y, q * z), c + new Vector3(x + .08f, y, q * z), .022f, Chrome, 6);
            });
        }
        /// <summary>Rideau métallique à lames, avec coulisses et butoirs.</summary>
        public void Shutter(Side s, float r, float w, float h, int rgb)
        {
            var k = new Ink(rgb, Surf.Plain, .8f, .25f); Slab(s, r, h * .5f, .02f, w, h, .06f, k); At(1, true, () => { for (float y = .15f; y < h - .1f; y += .3f) Slab(s, r, y, .06f, w - .06f, .14f, .05f, k); foreach (int e in new[] { -1, 1 }) { Slab(s, r + e * (w * .5f + .08f), h * .5f + .1f, .08f, .16f, h + .2f, .2f, Iron); Slab(s, r + e * (w * .5f + .4f), .45f, .3f, .2f, .9f, .2f, Metal(0xE0A030)); } Slab(s, r, h + .25f, .16f, w + .3f, .5f, .4f, k); });
        }
        /// <summary>Colonne classique : base, fût, chapiteau.</summary>
        public void Column(Vector3 p, float h, float r, Ink k) { Tube(p + Vector3.Up * .3f, p + Vector3.Up * (h - .35f), r, r * .86f, k, 16, false); At(1, false, () => { Box(p + Vector3.Up * .08f, new Vector3(r * 2.9f, .16f, r * 2.9f), k); Tube(p + Vector3.Up * .16f, p + Vector3.Up * .32f, r * 1.3f, r * 1.05f, k, 16); Tube(p + Vector3.Up * (h - .37f), p + Vector3.Up * (h - .16f), r * .9f, r * 1.3f, k, 16); Box(p + Vector3.Up * (h - .08f), new Vector3(r * 2.9f, .16f, r * 2.9f), k); }); }
        /// <summary>Marches devant une entrée, qui montent vers la façade.</summary>
        public void Steps(Side s, float r, float w, int n, Ink k) { for (int i = 0; i < n; i++) Slab(s, r, .05f + i * .11f, (n - i) * .34f * .5f + .02f, w, .12f, (n - i) * .34f, k); }
    }
}
