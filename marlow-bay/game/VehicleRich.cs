using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Modèles détaillés des véhicules (Medium et plus) : mêmes longueur, largeur, hauteur, roues et couleurs que les modèles d'origine,
    /// mais tôle galbée, joints de portes, optiques, vitres transparentes, sièges, jantes. Une version légère remplace le tout au loin.
    /// </summary>
    public sealed partial class Vehicle
    {
        internal sealed class Model { public ArrayMesh Body, Cabin, Wheel, Far; }
        /// <summary>Volant de chaque modèle : maillage, place, inclinaison (repère du moteur).</summary>
        static readonly Dictionary<string, (ArrayMesh Mesh, Vector3 At, float Tilt)> helms = new();
        /// <summary>Dossiers qui sortent de la cabine (doit rester vide).</summary>
        internal static readonly List<string> Pokes = new(); /// <summary>Plancher et cloison avant de chaque cabine (repère du modèle, avant = +z).</summary>
        static readonly Dictionary<string, (float Y, float Z)> decks = new();
        // Familles de matière de vehicle.gdshader.
        static Ink Tone(int rgb, int family, float rough = .5f, float metal = 0) => new(rgb, (Surf)family, rough, metal);
        static readonly Ink Coat = Tone(0xFFFFFF, 1, .09f), Matte = Tone(0x1B1D1F, 0, .8f), Gloss = Tone(0x0E0F10, 2, .1f), Bright = Tone(0xE8ECEE, 3, .07f, 1), Alloy = Tone(0xC3C8CB, 3, .28f, 1), Gun = Tone(0x4A4E52, 3, .3f, 1), Raw = Tone(0x8A8F93, 3, .42f, 1), Pit = Tone(0x08090A, 0, .95f), Tint4 = Tone(0x101416, 4, .06f),
            HeadK = Tone(0xFFF1D6, 5), TailK = Tone(0xC01008, 6), Amber = Tone(0xD07010, 7), Mesh8 = Tone(0x34383B, 8, .35f), White9 = Tone(0xFFFFFF, 9, .4f), Tread = Tone(0x232426, 14, .9f), Felt = Tone(0x8E8B84, 10, .95f), Seat10 = Tone(0x26272A, 10, .8f), Dash10 = Tone(0x1D1F21, 10, .7f);

        /// <summary>Tout ce qu'il faut pour dessiner une voiture : tôle, habitacle, et les trois sorties (caisse, habitacle, vue lointaine).</summary>
        internal sealed partial class Kit
        {
            /// <summary>Cabine de chaque modèle fermé.</summary>
            public static readonly Dictionary<string, House> Cabs = new();
            public VehicleSpec S; public float L, W, H, R; public MeshKit B, C, F; public Hull Hull; /// <summary>Du bas du pare-brise à la planche de bord.</summary>
            public float Deep = .50f; public House Cab; public Ink Col;
            public Kit(VehicleSpec s) { S = s; L = s.Length; W = s.Width; H = s.Height; R = s.WheelRadius; B = New(); C = New(); F = New(); F.Bevel = 0; B.OnLamps = (h, t) => Note(s.Id, h, t); } static MeshKit New() => new() { Skin = Art.Car, Glaze = Art.CarGlass, Bevel = .012f };
            /// <summary>Point de la tôle le plus proche d'une position (z, y) du flanc.</summary>
            public Vector3 On(float z, float y, float lift = 0) { float u = Hull.U(z), h = Hull.H(u, y); return Hull.Skin(u, h) + Hull.Normal(u, h) * lift; }
            public static int[] Both = { -1, 1 };

            public void Shell(float open0 = 0, float open1 = 0, Ink? lid = null) { Hull.Draw(B, Col, true, open0, open1, .06f, lid); Hull.Under(B, Pit, true); Hull.Draw(F, Col, false, 0, 0, .06f, lid); Hull.Under(F, Pit, false); }
            public void House(Ink? roof = null) { Cabs[S.Id] = Cab; Cab.Tint = Shade(Cab.Tint); var g = Tone(0xFFFFFF, 0); Cab.Draw(C, roof ?? Col, Matte, Felt, g, true); Cab.Draw(F, roof ?? Col, Matte, Felt, Tint4, false); }
            /// <summary>Bandeau horizontal sur les flancs, entre deux hauteurs, qui contourne les passages de roue.</summary>
            public void Stripe(Ink k, float u0, float u1, float y0, float y1, float lift = .003f, bool far = true)
            {
                foreach (bool fine in far ? new[] { true, false } : new[] { true }) { var l = new List<float> { u0, u1 }; foreach (float u in Hull.Columns(fine, out _)) if (u > u0 && u < u1) l.Add(u); l.Sort(); (float, float) Q(float u, float t) => (u, Mathf.Max(Hull.Foot(u), Hull.H(u, Mathf.Lerp(y0, y1, t)))); (fine ? B : F).Sheet((u, t) => { var (a, h) = Q(u, t); return Hull.Skin(a, h); }, l.ToArray(), fine ? new[] { 0, .5f, 1 } : new[] { 0f, 1 }, k, lift, true, 1, (u, t) => { var (a, h) = Q(u, t); return Hull.Normal(a, h); }); }
            }
            /// <summary>Bloc optique avant : boîtier noir, lentilles, veilleuse et glace.</summary>
            public void Head(float u0, float u1, float lo0, float lo1, float hi0, float hi1, float soft = .3f, int lenses = 2, float size = .042f)
            {
                Hull.Patch(B, u0, u1, lo0, lo1, hi0, hi1, Gloss, .003f, 9, 3, soft); for (int i = 0; i < lenses; i++)
                {
                    float s = lenses == 1 ? .42f : .24f + i * .34f, u = Mathf.Lerp(u0, u1, s), h = (Mathf.Lerp(lo0, lo1, s) + Mathf.Lerp(hi0, hi1, s)) * .5f + .01f; var p = Hull.Skin(u, h); foreach (int q in Both) { var c = new Vector3(p.X * q, p.Y, p.Z - .012f); B.Tube(c, c + Vector3.Back * .022f, size * 1.22f, size * 1.16f, Bright, 14, true); B.Ball(c + Vector3.Back * .018f, new Vector3(size, size, size * .5f), HeadK, 12); }
                }
                float th = .10f; Hull.Patch(B, Mathf.Lerp(u0, u1, .05f), Mathf.Lerp(u0, u1, .95f), Mathf.Lerp(lo0, hi0, .10f), Mathf.Lerp(lo1, hi1, .14f), Mathf.Lerp(lo0, hi0, .10f + th), Mathf.Lerp(lo1, hi1, .14f + th), HeadK, .008f, 7, 1, .1f, 1); Hull.Patch(F, u0, u1, lo0, lo1, hi0, hi1, HeadK, .006f, 3, 1, .1f, 0);
                B.Ao = .13f; Hull.Patch(B, u0, u1, lo0, lo1, hi0, hi1, Tone(0xFFFFFF, 0), .012f, 9, 2, soft, 1, true, true); B.Ao = 1;
            }
            public void Tail(float u0, float u1, float lo0, float lo1, float hi0, float hi1, float soft = .25f, bool white = true)
            {
                float du = (u1 - u0) * .03f; Hull.Patch(B, u0 - du, u1 + du, lo0 - .012f, lo1 - .012f, hi0 + .012f, hi1 + .012f, Gloss, .002f, 8, 2, soft); Hull.Patch(B, u0, u1, lo0, lo1, hi0, hi1, TailK, .007f, 9, 3, soft); Hull.Patch(F, u0, u1, lo0, lo1, hi0, hi1, TailK, .006f, 3, 1, .1f, 0); float a = Mathf.Lerp(u0, u1, .10f), b = Mathf.Lerp(u0, u1, .34f);
                Hull.Patch(B, a, b, Mathf.Lerp(lo0, hi0, .16f), Mathf.Lerp(lo0, hi0, .16f), Mathf.Lerp(lo0, hi0, .44f), Mathf.Lerp(lo0, hi0, .44f), Amber, .010f, 3, 1, .15f); if (white) { a = Mathf.Lerp(u0, u1, .66f); b = Mathf.Lerp(u0, u1, .9f); Hull.Patch(B, a, b, Mathf.Lerp(lo1, hi1, .16f), Mathf.Lerp(lo1, hi1, .16f), Mathf.Lerp(lo1, hi1, .44f), Mathf.Lerp(lo1, hi1, .44f), Tone(0xD8DCDD, 2, .1f), .010f, 3, 1, .15f); }
            }
            /// <summary>Plaque d'immatriculation, à l'avant (1) ou à l'arrière (-1).</summary>
            public void Plate(int end, float h, float y = -1, float push = .012f, float zAt = 0)
            {
                var p = y > 0 ? new Vector3(0, y, zAt) : Hull.Skin(end > 0 ? .001f : 2.999f, h); float z = p.Z + end * push, w = .16f, t = .078f; var n = new Vector3(0, 0, end); B.Box(new Vector3(0, p.Y, z - end * .006f), new Vector3(w * 2 + .03f, t * 2 + .024f, .012f), Matte);
                Vector3 a = new(-w * end, p.Y - t, z + end * .0015f), b = new(-w * end, p.Y + t, z + end * .0015f), c = new(w * end, p.Y + t, z + end * .0015f), d = new(w * end, p.Y - t, z + end * .0015f); (a, b, c, d) = (d, c, b, a); B.Quad(new[] { a, b, c, d }, new[] { n, n, n, n }, end > 0 ? new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) } : new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) }, White9);
            }
            public void Mirrors(float z, float y, Ink shell, float size = 1) { foreach (int q in Both) { var p = On(z, y - .05f); var c = new Vector3(q * (W * .5f + .055f), y, z); C.Tube(new Vector3(q * (p.X - .03f), y - .045f, z + .02f), c + new Vector3(-q * .04f, -.03f, .01f), .017f, .014f, Matte, 8); float v = C.Bevel; C.Bevel = .034f * size; C.Loft(c + new Vector3(0, -.058f * size, .01f), new Vector2(.16f, .085f) * size, new Vector2(.15f, .07f) * size, .118f * size, Vector2.Zero, shell); C.Bevel = v; C.Box(c + new Vector3(0, 0, -.036f * size), new Vector3(.128f, .088f, .008f) * size, Bright); F.Box(c, new Vector3(.16f, .11f, .08f) * size, shell); } }
            public void Handle(float z, float y, Ink k, float len = .17f) { var p = On(z, y); foreach (int q in Both) { B.Box(new Vector3(q * (p.X - .004f), y, z), new Vector3(.012f, .05f, len * .72f), Pit); float v = B.Bevel; B.Bevel = .008f; B.Box(new Vector3(q * (p.X + .018f), y + .006f, z), new Vector3(.018f, .024f, len), k); B.Bevel = v; } }
            /// <summary>Joint du capot ou du coffre, parallèle à l'axe, à une fraction t du bord.</summary>
            public void LidSeam(float z0, float z1, float t) { var a = new float[9]; for (int i = 0; i < 9; i++) a[i] = Hull.U(Mathf.Lerp(z0, z1, i / 8f)); bool rear = z0 < 0; if (z1 > Hull.Z1 || z1 < Hull.Z0) for (int i = 0; i < 9; i++) a[i] = rear ? Mathf.Lerp(Hull.U(z0), z1 < Hull.Z0 ? 2.62f : Hull.U(z1), i / 8f) : Mathf.Lerp(Hull.U(z0), z1 > Hull.Z1 ? .38f : Hull.U(z1), i / 8f); bool back = a[8] < a[0]; if (back) Array.Reverse(a); B.Sheet(Hull.Lid, a, new[] { t, t + .008f }, Pit, .002f, true, 2); }
            /// <summary>Siège : assise, dossier, appuie-tête. (x, z) : centre de l'assise ; y : dessus de l'assise.</summary>
            public void Chair(MeshKit k, float x, float y, float z, float w, Ink cloth, bool head = true, float back = .58f)
            {
                Fits3(x, y + back, z - .47f); if (head) Fits3(x, y + back + .14f, z - .51f);
                float v = k.Bevel; k.Bevel = .045f; k.Box(new Vector3(x, y - .08f, z), new Vector3(w, .16f, .50f), cloth); k.Loft(new Vector3(x, y - .06f, z - .27f), new Vector2(w, .15f), new Vector2(w * .86f, .10f), back, new Vector2(0, -.15f), cloth); if (head) { k.Loft(new Vector3(x, y + back - .03f, z - .44f), new Vector2(w * .46f, .1f), new Vector2(w * .42f, .08f), .17f, new Vector2(0, -.02f), cloth); } k.Bevel = v;
            }
            /// <summary>Le haut d'un dossier doit rester dans la cabine : relève ceux qui en sortent, pour les essais.</summary>
            void Fits3(float x, float y, float z) { if (Cab == null || y <= Cab.Yb) return; float v = Mathf.Clamp((y - Cab.Yb) / (Cab.Yt - Cab.Yb), 0, 1), wall = Mathf.Lerp(Cab.Zb0, Cab.Zt0, v); if (z < wall + .005f || y > Cab.Yt) Pokes.Add($"{S.Id} : {wall - z:0.00} m"); }
            /// <summary>Volant incliné.</summary>
            public void Helm(MeshKit k, Vector3 c, float r = .175f, float tilt = .42f) 
            {
                Vector3 n = new(0, -Mathf.Sin(tilt), Mathf.Cos(tilt)); k.Tube(c + n * .02f, c + n * .22f, .040f, .045f, Dash10, 8); var w = New(); var p = new Vector3[25]; for (int i = 0; i < 25; i++) { float g = i * Mathf.Tau / 24; p[i] = new Vector3(Mathf.Cos(g) * r, Mathf.Sin(g) * r, 0); } w.Pipe(p, .015f, Seat10, 7, 0);
                w.Bevel = .02f; w.Loft(new Vector3(0, -.055f, .01f), new Vector2(.13f, .05f), new Vector2(.15f, .05f), .11f, Vector2.Zero, Dash10); w.Bevel = .006f; foreach (int q in Both) w.Box(new Vector3(q * (r * .5f + .02f), .01f, .012f), new Vector3(r - .05f, .036f, .018f), Gun); w.Box(new Vector3(0, -r * .5f - .02f, .012f), new Vector3(.05f, r - .05f, .018f), Gun); w.Tube(new Vector3(0, 0, -.016f), new Vector3(0, 0, -.021f), .022f, .02f, Bright, 12); helms[S.Id] = (w.Build(), new Vector3(c.X, c.Y, -c.Z), tilt);
            }
            /// <summary>Baquet : plancher et intérieur des portes, planche de bord, tablettes, sièges avant et banquette.</summary>
            public void Inside(float belt, float floor, Ink cloth, bool rearSeat, float seatY, float seatZ, float rearZ = 0)
            {
                float z1 = Cab.Zb1 - .16f, z0 = Cab.Zb0 + .14f, x = Cab.Ab - .10f; decks[S.Id] = (floor, z1); B.Quad(new Vector3(-x, floor, z0), new Vector3(-x, floor, z1), new Vector3(x, floor, z1), new Vector3(x, floor, z0), Dash10); foreach (int q in Both) { Vector3 a = new(q * x, floor, z0), b = new(q * x, belt + .01f, z0), c = new(q * x, belt + .01f, z1), d = new(q * x, floor, z1); if (q > 0) B.Quad(d, c, b, a, Dash10); else B.Quad(a, b, c, d, Dash10); }
                B.Quad(new Vector3(-x, belt, z0), new Vector3(-x, floor, z0), new Vector3(x, floor, z0), new Vector3(x, belt, z0), Dash10); Cab.Shelf(C, Dash10, 1.0f, 2.0f, .10f, belt + .012f); Cab.Shelf(C, Dash10, 0, 1.06f, .52f, belt + .016f); Cab.Shelf(C, Dash10, 1.95f, 3, .34f, belt + .014f);
                float dz = Cab.Zb1 - Deep, v = C.Bevel; C.Bevel = .05f; C.Loft(new Vector3(0, belt - .30f, dz - .02f), new Vector2(x * 1.96f, .22f), new Vector2(x * 1.96f, .34f), .33f, new Vector2(0, .04f), Dash10); C.Loft(new Vector3(-W * .21f, belt + .0f, dz - .06f), new Vector2(.40f, .20f), new Vector2(.34f, .16f), .085f, Vector2.Zero, Dash10); C.Bevel = v; C.Box(new Vector3(0, belt - .10f, dz - .165f), new Vector3(.24f, .15f, .02f), Gloss); C.Box(new Vector3(0, floor + .16f, seatZ + .1f), new Vector3(.2f, .3f, .9f), Dash10);
                Helm(C, new Vector3(-W * .21f, belt + .0f, dz - .26f)); foreach (int q in Both) Chair(C, q * W * .21f, seatY, seatZ, W * .27f, cloth); if (rearSeat) { float w = x * 1.86f; Fits3(0, seatY + .5f, rearZ - .45f); C.Bevel = .05f; C.Box(new Vector3(0, seatY - .06f, rearZ), new Vector3(w, .18f, .5f), cloth); C.Loft(new Vector3(0, seatY - .04f, rearZ - .27f), new Vector2(w, .15f), new Vector2(w * .9f, .1f), .56f, new Vector2(0, -.13f), cloth); C.Bevel = v; }
            }
            public void Wipers(float y = .035f) { foreach (var (a, b) in new[] { (-.55f, -.02f), (.10f, .62f) }) { Vector3 P(float s, float v) { var p = Cab.Wall(Mathf.Abs(s), v); return new Vector3(p.X * Mathf.Sign(s), p.Y + .008f, p.Z + .012f); } var q = new Vector3[5]; for (int i = 0; i < 5; i++) q[i] = P(Mathf.Lerp(a, b, i / 4f), y + .015f * i / 4); C.Pipe(q, .007f, Matte, 4, 2); } }
            /// <summary>Joints de portes d'une berline (deux par côté) ou d'un coupé (une).</summary>
            public void Doors(float belt, bool four, float sill, float split, float end)
            {
                float a = L * .31f - Hull.Arch - .09f, r = -L * .31f; var k = Pit; const float T = .008f; float top = belt - .035f; Hull.Seam(B, k, T, (a, top), (a, sill + .06f), (a - .05f, sill)); if (four)
                {
                    Hull.Seam(B, k, T, (split, top), (split, sill)); float g = Hull.Arch + .05f; Hull.Seam(B, k, T, (end, top), (end, R + Mathf.Sqrt(Mathf.Max(.0001f, g * g - (end - r) * (end - r)))), (r + g * .82f, R + g * .57f), (r + g * .98f, R + .04f), (r + g, sill)); Hull.Seam(B, k, T, (a - .05f, sill), (r + g, sill)); Handle(split + .13f, belt - .13f, Col); Handle(end + .15f, belt - .13f, Col);
                }
                else { Hull.Seam(B, k, T, (split, top), (split + .02f, sill + .06f), (split + .07f, sill)); Hull.Seam(B, k, T, (a - .05f, sill), (split + .07f, sill)); Handle(split + .15f, belt - .13f, Col); }
            }
            public void Pipes(float x, float y, float r = .034f, bool pair = false) { foreach (int q in Both) if (pair || q > 0) { float z = -L * .5f; B.Tube(new Vector3(q * x, y, z + .3f), new Vector3(q * x, y, z - .005f), r, r, Bright, 12, false); B.Tube(new Vector3(q * x, y, z + .08f), new Vector3(q * x, y, z + .085f), r * .86f, r * .86f, Pit, 10); } }
            public void Rolling(params float[] zs) { float t = .12f + R * .1f; foreach (float z in zs) foreach (int q in Both) { float x = q * (W * .5f - .12f); F.Tube(new Vector3(x - t, R, z), new Vector3(x + t, R, z), R, R, Tone(0x232426, 0, .9f), 12); F.Tube(new Vector3(x - t - .005f, R, z), new Vector3(x + t + .005f, R, z), R * .62f, R * .62f, Alloy, 9); } }
            public Model Done(MeshKit wheel) { Extras(); if (Cab != null) posts[S.Id] = (Cab.Zb1 - Cab.CfB, Cab.Yb, Cab.Zt1 - Cab.CfT, Cab.Yt); B.Contact(-W * .5f + .18f, -L * .5f + .25f, W * .5f - .18f, L * .5f - .25f, .035f, .42f, .78f, true); return new Model { Body = B.Build(), Cabin = C.Build(), Wheel = wheel?.Build(), Far = F.Build() }; }
        }

        // ---- Roues -----------------------------------------------------------
        enum Rim { Steel, Ten, Five, Six, Chrome, Moto, Sand, Heavy }
        static MeshKit Tyre(VehicleSpec s, Rim style)
        {
            style = Wear(style);             var w = new MeshKit { Skin = Art.Car, Bevel = .006f }; float R = s.WheelRadius, t = s.Class == VehicleClass.Motorcycle ? .08f : .10f + R * .06f, q = style == Rim.Moto ? .80f : style == Rim.Sand ? .56f : style == Rim.Five || style == Rim.Ten ? .72f : .66f; var o = Vector3.Zero; int n = 32;
            if (style == Rim.Moto) w.Lathe(o, Tread, n, 0, (-t * .62f, q * R), (-t * .92f, .88f * R), (-t * .82f, .945f * R), (-t * .55f, .985f * R), (-t * .2f, R), (t * .2f, R), (t * .55f, .985f * R), (t * .82f, .945f * R), (t * .92f, .88f * R), (t * .62f, q * R)); else w.Lathe(o, Tread, n, 0, (-t * .9f, q * R), (-t, (q + .06f) * R), (-t * 1.02f, .88f * R), (-t * .96f, .955f * R), (-t * .8f, R), (t * .8f, R), (t * .96f, .955f * R), (t * 1.02f, .88f * R), (t, (q + .06f) * R), (t * .9f, q * R));
            var face = style switch { Rim.Five => Gun, Rim.Heavy or Rim.Steel => Tone(0xB9BDC0, 2, .35f), Rim.Sand => Tone(0xD8DAD6, 2, .3f), Rim.Chrome => Bright, _ => Alloy }; if (RimInk() is { } own) face = own; float x0 = style == Rim.Moto ? 0 : -t * .3f; if (style == Rim.Moto) { foreach (int e in Kit.Both) w.M = Basis.Identity; }
            // Jante : rebord, tonneau, disque de frein, moyeu.
            void Half() { w.Lathe(o, face, n, 1, (t * .86f, (q + .025f) * R), (t * .97f, (q + .012f) * R), (t * .96f, (q - .035f) * R), (t * .8f, (q - .055f) * R)); w.Lathe(o, Tone(0x3A3D40, 3, .5f, 1), n / 2, 1, (t * .8f, (q - .05f) * R), (x0, (q - .09f) * R), (x0, 0)); w.Lathe(o, Raw, n / 2, 1, (x0 + t * .32f, (q - .22f) * R), (x0 + t * .32f, .14f * R)); w.Lathe(o, face, 14, 1, (t * .35f, .19f * R), (t * .72f, .165f * R), (t * .80f, .11f * R), (t * .80f, 0)); }
            Half(); void Spokes(int count, float w0, float w1, float a, float b, float lean, float split = 0) { for (int i = 0; i < count; i++) foreach (float e in split > 0 ? new[] { -split, split } : new[] { 0f }) { w.M = new Basis(Vector3.Right, i * Mathf.Tau / count + e * .3f); float r0 = .10f * R, r1 = (q - .03f) * R, d = e * R * .22f; Vector3 P(float x, float r, float z) => new(x, r, z); w.Hex(P(a - t * .22f, r0, -w0 * R), P(a, r0, -w0 * R), P(a, r0, w0 * R), P(a - t * .22f, r0, w0 * R), P(b - t * .22f, r1, d - w1 * R), P(b, r1, d - w1 * R), P(b, r1, d + w1 * R), P(b - t * .22f, r1, d + w1 * R), face); } w.M = Basis.Identity; }
            void Nuts(int count, float r, float x) { for (int i = 0; i < count; i++) { float g = i * Mathf.Tau / count + .3f; var c = new Vector3(x, Mathf.Cos(g) * r * R, Mathf.Sin(g) * r * R); w.Tube(c, c + Vector3.Right * .018f, .012f, .011f, Raw, 6); } }
            void Holes(int count, float r, float size, float x) { for (int i = 0; i < count; i++) { float g = i * Mathf.Tau / count; var c = new Vector3(x, Mathf.Cos(g) * r * R, Mathf.Sin(g) * r * R); w.Tube(c - Vector3.Right * .004f, c + Vector3.Right * .003f, size * R, size * R, Pit, 10); } }
            switch (style)
            {
                case Rim.Ten: Spokes(5, .035f, .038f, t * .74f, t * .9f, 0, .5f); Nuts(5, .1f, t * .79f); break; case Rim.Five: Spokes(5, .075f, .10f, t * .72f, t * .92f, 0); Nuts(1, 0, t * .8f); break; case Rim.Six: Spokes(6, .06f, .085f, t * .74f, t * .88f, 0); Nuts(6, .1f, t * .79f); break;
                case Rim.Steel: w.Lathe(o, face, 24, 0, (t * .78f, (q - .05f) * R), (t * .50f, .52f * R), (t * .58f, .36f * R), (t * .80f, .30f * R), (t * .84f, .16f * R), (t * .80f, 0)); Holes(10, .455f, .05f, t * .545f); Nuts(5, .22f, t * .82f); break;
                case Rim.Chrome: w.Lathe(o, Tone(0xEDE8DC, 0, .75f), 32, 1, (t * 1.022f, .885f * R), (t * 1.03f, .84f * R), (t * 1.025f, .77f * R)); w.Lathe(o, Bright, 28, 0, (t * .80f, (q - .05f) * R), (t * .72f, .50f * R), (t * .92f, .34f * R), (t * 1.0f, .16f * R), (t * 1.02f, 0)); break;
                case Rim.Heavy: w.Lathe(o, face, 24, 0, (t * .80f, (q - .05f) * R), (t * .30f, .52f * R), (t * .26f, .34f * R), (t * .62f, .28f * R), (t * .70f, .14f * R), (t * .68f, 0)); Holes(8, .435f, .055f, t * .285f); Nuts(8, .235f, t * .66f); break;
                case Rim.Sand: Spokes(8, .045f, .06f, t * .5f, t * .78f, 0); for (int i = 0; i < 26; i++) foreach (int e in Kit.Both) { w.M = new Basis(Vector3.Right, (i + e * .25f) * Mathf.Tau / 26); w.Box(new Vector3(e * t * .48f, R + .004f, 0), new Vector3(t * .74f, .026f, R * .1f), Tread); } w.M = Basis.Identity; break;
                case Rim.Moto: Spokes(5, .03f, .045f, t * .42f, t * .5f, 0, .32f); w.M = new Basis(Vector3.Up, Mathf.Pi); Half(); w.M = Basis.Identity; for (int side = -1; side <= 1; side += 2) { w.M = side > 0 ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi); w.Lathe(o, Raw, 24, 1, (t * 1.15f, .52f * R), (t * 1.17f, .52f * R), (t * 1.17f, .34f * R), (t * 1.15f, .34f * R)); } w.M = Basis.Identity; break;
            }
            return w;
        }
    }
}
