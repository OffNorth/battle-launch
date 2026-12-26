using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Hélicoptères et avions. Un seul dessin pour toutes les qualités : fuselage par sections, voilures, verrière et cabine.</summary>
    public sealed partial class Vehicle
    {
        /// <summary>Pièce qui tourne : rotor, anti-couple ou hélice (repère du moteur). `Axis` : 0 x, 1 y, 2 z.</summary>
        sealed class Whirl { public ArrayMesh Blades; public Vector3 At; public int Axis; public float Rate, R; }
        static readonly Dictionary<string, List<Whirl>> whirls = new();
        /// <summary>Section du fuselage : abscisse, hauteur du centre, demi-largeur, demi-hauteur, arrondi (1 : ellipse, 0,5 : boîte douce).</summary>
        readonly struct Hoop { public readonly float Z, Y, W, H, E; public Hoop(float z, float y, float w, float h, float e = .85f) { Z = z; Y = y; W = w; H = h; E = e; } }

        sealed class Air
        {
            public MeshKit K; public bool Fine; readonly int paint; public Air(MeshKit k, bool fine, int paint) { K = k; Fine = fine; this.paint = paint; }
            /// <summary>Encre selon le jeu de matériaux : famille de carrosserie en réaliste, simple teinte en Low.</summary>
            public Ink I(int rgb, int family = 0, float rough = .6f, float metal = 0) => K.Rich ? Tone(rgb, family, rough, metal) : Art.Uv(rgb, family is 5 or 6);
            public Ink Skin => K.Rich ? Coat : Art.Uv(paint); public Ink Black => I(0x1B1D1F, 0, .8f); public Ink Steel => I(0x8A8F93, 3, .42f, 1);
            static float Curve(float a, float b, float c, float d, float t) => Mathf.Max(Mathf.Min(b, c) - .02f, Mathf.CubicInterpolate(b, c, a, d, t));
            static Hoop At(Hoop[] h, float u) { int i = Mathf.Clamp((int)u, 0, h.Length - 2); float t = u - i; Hoop a = h[Math.Max(0, i - 1)], b = h[i], c = h[i + 1], d = h[Math.Min(h.Length - 1, i + 2)]; return new Hoop(Mathf.Lerp(b.Z, c.Z, t), Curve(a.Y, b.Y, c.Y, d.Y, t), Curve(a.W, b.W, c.W, d.W, t), Curve(a.H, b.H, c.H, d.H, t), Mathf.Lerp(b.E, c.E, t)); }
            /// <summary>Point du fuselage : u le long des sections, v du ventre (0) au dos (1).</summary>
            public static Vector3 On(Hoop[] h, float u, float v) { var q = At(h, u); float a = (v - .5f) * Mathf.Pi, c = Mathf.Cos(a), s = Mathf.Sin(a); return new Vector3(q.W * Mathf.Pow(Mathf.Max(0, c), q.E), q.Y + q.H * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), q.E), q.Z); }
            static float[] Steps(float a, float b, int n) { var l = new float[n + 1]; for (int i = 0; i <= n; i++) l[i] = Mathf.Lerp(a, b, i / (float)n); return l; }
            /// <summary>Fuselage percé d'un vitrage (de u0 à u1, de v0 à v1), doublé à l'intérieur.</summary>
            public void Fuselage(Hoop[] h, float u0, float u1, float v0, float v1, bool open)
            {
                int per = Fine ? 4 : 1; var us = new List<float>(); foreach (float u in Steps(0, h.Length - 1, (h.Length - 1) * per)) us.Add(u); us.Add(u0); us.Add(u1); us.Sort(); var vs = new List<float>(); foreach (float v in Steps(0, 1, Fine ? 14 : 5)) vs.Add(v); vs.Add(v0); vs.Add(v1); vs.Sort(); us = Unique(us); vs = Unique(vs); var U = us.ToArray(); var W = vs.ToArray(); Vector3 F(float u, float v) => On(h, u, v);
                bool glass = open && Fine && K.Rich; bool Hole(int i, int j) => U[i] >= u0 - .001f && U[Math.Min(i + 1, U.Length - 1)] <= u1 + .001f && W[j] >= v0 - .001f && W[Math.Min(j + 1, W.Length - 1)] <= v1 + .001f; bool[] ku = new bool[U.Length], kv = new bool[W.Length]; for (int i = 0; i < ku.Length; i++) ku[i] = Mathf.Abs(U[i] - u0) < .001f || Mathf.Abs(U[i] - u1) < .001f; for (int i = 0; i < kv.Length; i++) kv[i] = Mathf.Abs(W[i] - v0) < .001f || Mathf.Abs(W[i] - v1) < .001f;
                K.Sheet(F, U, W, Skin, 0, true, glass ? 2 : 0, null, glass ? Hole : null, false, false, ku, kv); var gu = Steps(u0, u1, Fine ? 10 : 3); var gv = Steps(v0, v1, Fine ? 6 : 2);
                if (!glass) { K.Sheet(F, gu, gv, I(0x18242C, 4, .06f), .012f, true, 0); return; }
                K.Sheet(F, gu, gv, Tone(0xFFFFFF, 0), .004f, true, 2, null, null, false, true, null, null, (_, _) => .32f); K.Sheet(F, Steps(u0 - .1f, u1 + .1f, 8), Steps(.06f, v0, 4), Felt, -.03f, true, 2, null, null, true); K.Sheet(F, Steps(u0 - .1f, u1 + .1f, 8), Steps(v1, .995f, 3), Felt, -.03f, true, 2, null, null, true);
                foreach (float v in new[] { v0, v1 }) foreach (int q in Kit.Both) K.Pipe(Array.ConvertAll(Steps(u0, u1, 12), u => F(u, v) * new Vector3(q, 1, 1)), .017f, Matte, 5, 2);
            }
            public void Rib(Hoop[] h, float u, float v0, float v1, float r, Ink k) { if (Fine) foreach (int q in Kit.Both) K.Pipe(Array.ConvertAll(Steps(v0, v1, 8), v => On(h, u, v) * new Vector3(q, 1, 1)), r, k, 5, 2); }
            static List<float> Unique(List<float> l) { var o = new List<float>(); foreach (float x in l) if (o.Count == 0 || x - o[^1] > .012f) o.Add(x); return o; }
            /// <summary>Voilure profilée, de l'emplanture au bout : bord d'attaque, corde et épaisseur à chaque extrémité. `mirror` : les deux côtés.</summary>
            public void Wing(Vector3 root, Vector3 tip, float c0, float c1, float thick, Ink ink, bool mirror = true)
            {
                var span = tip - root; var up = span.Normalized().Cross(Vector3.Forward).Normalized(); if (up == Vector3.Zero) up = Vector3.Up; Vector3 F(float u, float v) { float e = u > .985f ? .45f : 1, a = v * Mathf.Tau, c = Mathf.Lerp(c0, c1, u) * Mathf.Lerp(1, e, .4f), x = .5f - Mathf.Cos(a) * .5f, y = Mathf.Sin(a) * .5f * thick * Mathf.Lerp(1, c1 / c0, u) * e * (1.35f - .9f * x); return root + span * u + Vector3.Back * (-x * c) + up * y; }
                K.Sheet(F, Fine ? new[] { 0, .25f, .5f, .75f, .97f, 1 } : new[] { 0f, .97f, 1 }, Steps(0, 1, Fine ? 14 : 6), ink, 0, mirror, 0);
            }
            /// <summary>Nacelle ou carter : ellipsoïde allongé, des deux côtés si x est différent de zéro.</summary>
            public void Egg(Vector3 c, Vector3 r, Ink ink, float e = .75f) { foreach (int q in c.X == 0 ? new[] { 1 } : Kit.Both) Pod(K, c * new Vector3(q, 1, 1), r, ink, e, e, 0, Fine ? 14 : 6, Fine ? 10 : 4); }
            public void Both(Action<int> draw) { foreach (int q in Kit.Both) draw(q); }
            public void Chair(float x, float y, float z, float w = .5f) { var c = I(0x2A2B2D, 10, .8f); K.Box(new Vector3(x, y - .06f, z), new Vector3(w, .14f, .5f), c); K.Loft(new Vector3(x, y - .02f, z - .27f), new Vector2(w, .14f), new Vector2(w * .8f, .1f), .74f, new Vector2(0, -.14f), c); }
            /// <summary>Roue avec sa jambe, posée au sol.</summary>
            public void Gear(float x, float z, float r, Vector3 top, float wide = .16f) { K.Tube(new Vector3(x - wide * .5f, r, z), new Vector3(x + wide * .5f, r, z), r, r, Black, Fine ? 18 : 8); K.Tube(new Vector3(x - wide * .5f - .01f, r, z), new Vector3(x + wide * .5f + .01f, r, z), r * .5f, r * .5f, Steel, Fine ? 12 : 6); K.Tube(new Vector3(x, r, z), top, .045f, .06f, Steel, Fine ? 8 : 4); }
            public void Lamp(Vector3 p, int rgb, int family) => K.Box(p, Vector3.One * .09f, I(rgb, family));
        }
        static MeshKit NewAir(bool fine) { var k = new MeshKit(); if (Art.Rich) { k.Skin = Art.Car; k.Glaze = Art.CarGlass; k.Bevel = fine ? .012f : 0; } return k; }
        /// <summary>Pales autour de l'axe y, z ou x, selon la pièce.</summary>
        static Whirl Blades(int n, float r, float chord, Vector3 at, int axis, float rate, float pitch, int rgb)
        {
            var k = NewAir(true); var a = new Air(k, true, rgb); var o = axis == 1 ? Basis.Identity : axis == 2 ? new Basis(Vector3.Right, Mathf.Pi / 2) : new Basis(Vector3.Back, Mathf.Pi / 2); for (int i = 0; i < n; i++)
            {
                k.M = o * new Basis(Vector3.Up, i * Mathf.Tau / n) * new Basis(Vector3.Right, pitch); a.Wing(new Vector3(r * .06f, 0, chord * .5f), new Vector3(r * .9f, 0, chord * .5f), chord, chord * .82f, chord * .16f, a.I(rgb, 0, .6f), false); a.Wing(new Vector3(r * .9f, 0, chord * .41f), new Vector3(r, 0, chord * .41f), chord * .82f, chord * .74f, chord * .13f, a.I(0xD9A93A, 0, .6f), false);
            }
            k.M = o; k.Tube(Vector3.Down * r * .03f, Vector3.Up * r * .035f, r * .07f, r * .05f, a.Steel, 12); k.M = Basis.Identity; return new Whirl { Blades = k.Build(), At = new Vector3(at.X, at.Y, -at.Z), Axis = axis, Rate = rate, R = r };
        }

        static Model Craft(VehicleSpec s, int paint)
        {
            if (s.Livery >= 0) paint = s.Livery; var l = whirls[s.Id] = new List<Whirl>(); ArrayMesh Make(bool fine) { var k = NewAir(fine); if (fine) k.OnLamps = (h, t) => Note(s.Id, h, t); var a = new Air(k, fine, paint); switch (s.Id) { case "heron": Heron(a); break; case "bulwark": Bulwark(a); break; case "vandal": Vandal(a); break; default: Skylark(a); break; } if (fine) k.Blob(new Vector3(0, .03f, s.Heli ? .4f : 0), s.Width * .9f, s.Length * .4f, .6f); return k.Build(); }
            switch (s.Id)
            {
                case "heron": l.Add(Blades(3, 4.7f, .3f, new Vector3(0, 2.86f, 0), 1, 34, .07f, 0x2A2D30)); l.Add(Blades(2, .78f, .15f, new Vector3(.2f, 2.0f, -5.0f), 0, 70, .1f, 0x2A2D30)); break;
                case "bulwark": l.Add(Blades(4, 7.1f, .46f, new Vector3(0, 4.02f, -.1f), 1, 27, .07f, 0x25282A)); l.Add(Blades(4, 1.35f, .22f, new Vector3(.3f, 3.55f, -7.0f), 0, 55, .1f, 0x25282A)); break;
                case "skylark": l.Add(Blades(2, 1.0f, .2f, new Vector3(0, 1.32f, 3.72f), 2, 80, .35f, 0x26292C)); break;
            }
            return new Model { Body = Make(true), Far = Art.Rich ? Make(false) : null };
        }

        // ---- Hélicoptère léger : bulle vitrée, poutre fine, patins ---------------------------------
        static void Heron(Air a)
        {
            var k = a.K; var h = new[] { new Hoop(2.55f, 1.12f, .04f, .04f, 1), new Hoop(2.42f, 1.13f, .34f, .30f, 1), new Hoop(1.95f, 1.22f, .62f, .56f, .95f), new Hoop(1.2f, 1.36f, .78f, .76f, .85f), new Hoop(.3f, 1.44f, .80f, .84f, .8f), new Hoop(-.6f, 1.5f, .74f, .80f, .8f), new Hoop(-1.4f, 1.66f, .50f, .56f, .85f), new Hoop(-2.2f, 1.82f, .24f, .28f, .95f), new Hoop(-3.4f, 1.9f, .16f, .18f, 1), new Hoop(-5.1f, 1.98f, .09f, .11f, 1), new Hoop(-5.25f, 1.98f, .02f, .03f, 1) };
            a.Fuselage(h, .75f, 4.3f, .43f, .83f, true); a.Rib(h, 2.85f, .43f, .83f, .022f, a.Black); a.Rib(h, 2.95f, .16f, .43f, .008f, a.Black); a.Rib(h, 4.3f, .16f, .83f, .010f, a.Black);
            foreach (float v in new[] { .28f, .345f }) if (a.Fine) a.Both(q => k.Pipe(Array.ConvertAll(new[] { 1.4f, 2, 3, 4, 5, 6, 7, 8 }, u => Air.On(h, u, v) * new Vector3(q * 1.004f, 1, 1)), v < .3f ? .028f : .012f, a.I(0xF1ECE0, 2, .15f), 5, 1));
            k.Box(new Vector3(0, .72f, .8f), new Vector3(1.2f, .05f, 2.0f), a.Black); a.Both(q => { a.Chair(q * .36f, .98f, .75f); a.Chair(q * .36f, .98f, -.15f); }); k.Loft(new Vector3(0, .74f, 1.66f), new Vector2(.4f, .3f), new Vector2(.86f, .24f), .5f, new Vector2(0, .1f), a.I(0x1D1F21, 10, .7f)); k.Box(new Vector3(0, 1.18f, 1.64f), new Vector3(.7f, .16f, .02f), a.I(0x9FD8D0, 0, .3f)); k.Tube(new Vector3(-.36f, .75f, 1.2f), new Vector3(-.36f, 1.22f, 1.14f), .018f, .022f, a.Black, 6);
            // Carter du rotor, mât, échappement.
            a.Egg(new Vector3(0, 2.32f, -.35f), new Vector3(.38f, .26f, .95f), a.Skin); k.Tube(new Vector3(0, 2.4f, 0), new Vector3(0, 2.84f, 0), .075f, .06f, a.Steel, 10); k.Tube(new Vector3(0, 2.62f, 0), new Vector3(0, 2.66f, 0), .2f, .2f, a.Black, 12); k.Tube(new Vector3(.2f, 2.3f, -.9f), new Vector3(.3f, 2.42f, -1.42f), .1f, .11f, a.Steel, 10);
            // Empennage.
            a.Wing(new Vector3(0, 1.98f, -4.55f), new Vector3(0, 2.95f, -5.1f), .75f, .42f, .08f, a.Skin, false); a.Wing(new Vector3(0, 1.94f, -4.6f), new Vector3(0, 1.28f, -5.0f), .6f, .36f, .07f, a.Skin, false); a.Wing(new Vector3(.08f, 1.93f, -3.5f), new Vector3(1.0f, 1.93f, -3.6f), .42f, .34f, .05f, a.Skin); a.Lamp(new Vector3(0, 2.98f, -5.25f), 0xE02A1E, 6); a.Lamp(new Vector3(0, .72f, 2.05f), 0xFFF1D6, 5);
            // Patins.
            a.Both(q => { k.Pipe(new[] { new Vector3(q * .98f, .32f, 2.05f), new Vector3(q * .98f, .12f, 1.88f), new Vector3(q * .98f, .05f, 1.6f), new Vector3(q * .98f, .05f, 0), new Vector3(q * .98f, .05f, -1.35f) }, .045f, a.Black, 7, 0); foreach (float z in new[] { 1.1f, -.7f }) k.Pipe(new[] { new Vector3(q * .35f, .72f, z), new Vector3(q * .75f, .5f, z), new Vector3(q * .98f, .07f, z) }, .038f, a.Black, 6, 0); });
        }

        // ---- Hélicoptère militaire : caisse large, deux turbines, moignons d'ailes ------------------
        static void Bulwark(Air a)
        {
            var k = a.K; var h = new[] { new Hoop(5.75f, 1.5f, .05f, .05f, 1), new Hoop(5.55f, 1.5f, .50f, .38f, .8f), new Hoop(4.9f, 1.62f, .88f, .70f, .65f), new Hoop(3.8f, 1.86f, 1.06f, 1.02f, .55f), new Hoop(2.2f, 1.92f, 1.12f, 1.10f, .5f), new Hoop(-.4f, 1.92f, 1.12f, 1.10f, .5f), new Hoop(-2.2f, 2.0f, 1.06f, 1.04f, .55f), new Hoop(-3.4f, 2.38f, .60f, .68f, .7f), new Hoop(-4.6f, 2.6f, .32f, .42f, .85f), new Hoop(-6.7f, 2.82f, .18f, .26f, 1), new Hoop(-7.2f, 2.86f, .04f, .06f, 1) };
            a.Fuselage(h, 1.35f, 3.25f, .53f, .80f, true); a.Rib(h, 2.55f, .53f, .8f, .03f, a.Skin); a.Rib(h, 1.95f, .53f, .8f, .022f, a.Skin); var trim = a.I(0x39402F, 0, .85f); var dark = a.I(0x18242C, 4, .06f);
            a.Both(q => { foreach (float z in new[] { 1.55f, .55f, -.45f }) { k.Box(new Vector3(q * 1.115f, 2.28f, z), new Vector3(.03f, .46f, .62f), a.Black); k.Box(new Vector3(q * 1.125f, 2.28f, z), new Vector3(.03f, .36f, .52f), dark); } k.Box(new Vector3(q * 1.13f, 1.72f, .55f), new Vector3(.02f, 1.75f, .03f), trim); k.Box(new Vector3(q * 1.13f, 1.72f, 2.0f), new Vector3(.02f, 1.75f, .03f), trim); k.Box(new Vector3(q * 1.13f, .92f, .4f), new Vector3(.03f, .05f, 3.4f), trim); });
            k.Box(new Vector3(0, 1.0f, 3.6f), new Vector3(1.5f, .05f, 1.9f), a.Black); a.Both(q => a.Chair(q * .48f, 1.42f, 3.45f, .56f)); k.Loft(new Vector3(0, 1.1f, 4.4f), new Vector2(1.3f, .3f), new Vector2(1.5f, .3f), .62f, Vector2.Zero, a.I(0x1D1F21, 10, .7f)); k.Quad(new Vector3(-1, .95f, 2.65f), new Vector3(-1, 2.8f, 2.65f), new Vector3(1, 2.8f, 2.65f), new Vector3(1, .95f, 2.65f), a.Black);
            // Turbines, mât.
            a.Egg(new Vector3(.58f, 3.12f, .1f), new Vector3(.42f, .40f, 1.9f), a.Skin, .6f); a.Egg(new Vector3(0, 3.1f, -.3f), new Vector3(.5f, .5f, 2.3f), a.Skin, .7f); a.Both(q => { k.Tube(new Vector3(q * .58f, 3.12f, 1.62f), new Vector3(q * .58f, 3.12f, 2.0f), .3f, .27f, a.Black, 14); k.Tube(new Vector3(q * .72f, 3.16f, -1.5f), new Vector3(q * .95f, 3.2f, -2.05f), .24f, .25f, a.Black, 12); }); k.Tube(new Vector3(0, 3.3f, -.1f), new Vector3(0, 4.0f, -.1f), .17f, .13f, a.Steel, 12); k.Tube(new Vector3(0, 3.7f, -.1f), new Vector3(0, 3.76f, -.1f), .42f, .42f, a.Black, 14);
            // Moignons, paniers, canon de nez.
            a.Wing(new Vector3(1.05f, 1.75f, .55f), new Vector3(2.35f, 1.5f, .35f), 1.25f, .85f, .2f, a.Skin); a.Both(q => { foreach (float x in new[] { 1.62f, 2.15f }) { k.Tube(new Vector3(q * x, 1.22f, .75f), new Vector3(q * x, 1.22f, -.85f), .2f, .2f, trim, a.Fine ? 14 : 6); k.Box(new Vector3(q * x, 1.45f, -.02f), new Vector3(.08f, .22f, .5f), trim); if (a.Fine) for (int i = 0; i < 7; i++) { float g = i * Mathf.Tau / 6, r = i == 6 ? 0 : .12f; k.Tube(new Vector3(q * x + Mathf.Cos(g) * r, 1.22f + Mathf.Sin(g) * r, .752f), new Vector3(q * x + Mathf.Cos(g) * r, 1.22f + Mathf.Sin(g) * r, .757f), .038f, .038f, a.Black, 8); } } });
            a.Egg(new Vector3(0, 1.0f, 4.95f), new Vector3(.3f, .28f, .36f), a.Black, .9f); foreach (float x in new[] { -.07f, .07f }) k.Tube(new Vector3(x, .92f, 5.05f), new Vector3(x, .92f, 6.05f), .032f, .028f, a.Steel, 8);
            a.Wing(new Vector3(0, 2.85f, -6.0f), new Vector3(0, 4.3f, -7.0f), 1.3f, .7f, .16f, a.Skin, false); a.Wing(new Vector3(.12f, 2.9f, -6.3f), new Vector3(1.75f, 2.9f, -6.45f), .8f, .6f, .1f, a.Skin); a.Lamp(new Vector3(0, 4.34f, -7.3f), 0xE02A1E, 6); a.Lamp(new Vector3(.5f, .98f, 5.1f), 0xFFF1D6, 5); a.Lamp(new Vector3(-.5f, .98f, 5.1f), 0xFFF1D6, 5);
            a.Both(q => a.Gear(q * 1.35f, 2.3f, .36f, new Vector3(q * .95f, 1.15f, 2.5f), .26f)); a.Gear(0, -5.2f, .24f, new Vector3(0, 2.3f, -4.9f), .16f);
        }

        // ---- Avion de tourisme : aile haute, train tricycle ----------------------------------------
        static void Skylark(Air a)
        {
            var k = a.K; var h = new[] { new Hoop(3.62f, 1.32f, .16f, .16f, 1), new Hoop(3.5f, 1.32f, .40f, .36f, .8f), new Hoop(2.8f, 1.33f, .52f, .46f, .7f), new Hoop(1.95f, 1.36f, .56f, .52f, .7f), new Hoop(1.15f, 1.55f, .58f, .74f, .65f), new Hoop(0, 1.6f, .58f, .80f, .65f), new Hoop(-1.0f, 1.56f, .50f, .70f, .7f), new Hoop(-2.2f, 1.52f, .30f, .42f, .8f), new Hoop(-3.6f, 1.58f, .15f, .22f, .9f), new Hoop(-4.45f, 1.62f, .04f, .08f, 1) };
            a.Fuselage(h, 3.3f, 6.2f, .53f, .84f, true); foreach (float u in new[] { 3.95f, 4.9f }) a.Rib(h, u, .53f, .84f, .026f, a.Skin); a.Rib(h, 3.95f, .14f, .53f, .008f, a.Black); a.Rib(h, 4.95f, .14f, .53f, .008f, a.Black); var stripe = a.I(0xF1ECE0, 2, .12f);
            if (a.Fine) a.Both(q => { foreach (var (v, r) in new[] { (.40f, .045f), (.31f, .016f) }) k.Pipe(Array.ConvertAll(new[] { .9f, 1.5f, 2, 3, 4, 5, 6, 7, 8, 8.8f }, u => Air.On(h, u, v) * new Vector3(q * .985f, 1, 1)), r, stripe, 6, 1); });
            k.Lathe3(new Vector3(0, 1.32f, 3.58f), a.Steel, a.Fine ? 14 : 6, (.0f, .19f), (.12f, .17f), (.24f, .10f), (.3f, .01f)); k.Box(new Vector3(0, .96f, 3.4f), new Vector3(.5f, .14f, .2f), a.Black); a.Both(q => k.Box(new Vector3(q * .24f, 1.46f, 3.575f), new Vector3(.2f, .12f, .04f), a.Black));
            k.Box(new Vector3(0, .9f, .5f), new Vector3(.95f, .05f, 2.4f), a.Black); a.Both(q => { a.Chair(q * .27f, 1.18f, .75f, .44f); a.Chair(q * .27f, 1.18f, -.25f, .44f); }); k.Loft(new Vector3(0, 1.2f, 1.62f), new Vector2(1, .3f), new Vector2(.96f, .26f), .5f, Vector2.Zero, a.I(0x1D1F21, 10, .7f)); a.Both(q => k.Box(new Vector3(q * .27f, 1.5f, 1.38f), new Vector3(.3f, .035f, .04f), a.Black));
            a.Wing(new Vector3(0, 2.42f, .95f), new Vector3(5.4f, 2.62f, .72f), 1.55f, 1.05f, .2f, a.Skin); a.Both(q => { k.Tube(new Vector3(q * .52f, 1.0f, .55f), new Vector3(q * 2.5f, 2.42f, .4f), .035f, .035f, a.Skin, 6); if (a.Fine) k.Box(new Vector3(q * 3.7f, 2.525f, -.42f), new Vector3(2.4f, .02f, .02f), a.Black); a.Lamp(new Vector3(q * 5.42f, 2.62f, .45f), q < 0 ? 0xE02A1E : 0x18A050, q < 0 ? 6 : 13); }); a.Lamp(new Vector3(0, 1.08f, 3.52f), 0xFFF1D6, 5);
            a.Wing(new Vector3(.05f, 1.66f, -3.35f), new Vector3(1.75f, 1.68f, -3.6f), .95f, .65f, .08f, a.Skin); a.Wing(new Vector3(0, 1.62f, -2.95f), new Vector3(0, 2.98f, -3.95f), 1.55f, .62f, .1f, a.Skin, false);
            a.Both(q => { a.Gear(q * 1.15f, .15f, .24f, new Vector3(q * .42f, .95f, .25f), .15f); a.Egg(new Vector3(q * 1.15f, .3f, .1f), new Vector3(.1f, .16f, .42f), a.Skin); }); a.Gear(0, 2.85f, .2f, new Vector3(0, .95f, 2.8f), .13f);
        }

        // ---- Jet militaire : verrière bulle, entrées d'air latérales, double dérive ----------------
        static void Vandal(Air a)
        {
            var k = a.K; var h = new[] { new Hoop(7.1f, 1.75f, .01f, .01f, 1), new Hoop(6.2f, 1.76f, .20f, .18f, 1), new Hoop(5.0f, 1.82f, .42f, .36f, .95f), new Hoop(3.7f, 1.9f, .56f, .50f, .85f), new Hoop(2.0f, 1.96f, .64f, .58f, .8f), new Hoop(0, 1.94f, .74f, .60f, .75f), new Hoop(-2.6f, 1.92f, .84f, .56f, .7f), new Hoop(-5.0f, 1.92f, .76f, .50f, .75f), new Hoop(-6.3f, 1.92f, .60f, .46f, .9f), new Hoop(-6.9f, 1.92f, .50f, .42f, 1) };
            a.Fuselage(h, 1.02f, 1.3f, .5f, .6f, false); var pale = a.I(0xA9B0B2, 0, .6f); var glassy = a.Fine && k.Rich; Vector3 Dome(float u, float v) { float z = Mathf.Lerp(5.0f, 1.7f, u), w = .40f * Mathf.Pow(Mathf.Sin(Mathf.Pi * Mathf.Clamp(u * .93f + .035f, 0, 1)), .55f), g = v * Mathf.Pi * .5f; return new Vector3(w * Mathf.Cos(g), 2.18f + .02f * u + w * 1.45f * Mathf.Sin(g), z); } var du = new float[13]; for (int i = 0; i < 13; i++) du[i] = i / 12f;
            if (glassy) { k.Sheet(Dome, du, new[] { 0, .25f, .5f, .75f, 1 }, Tone(0xFFFFFF, 0), 0, true, 2, null, null, false, true, null, null, (_, _) => .38f); foreach (int q in Kit.Both) { k.Pipe(Array.ConvertAll(du, u => Dome(u, 0) * new Vector3(q, 1, 1)), .03f, a.Skin, 6, 1); k.Pipe(Array.ConvertAll(new[] { 0, .25f, .5f, .75f, 1 }, v => Dome(.3f, v) * new Vector3(q, 1, 1)), .024f, a.Skin, 6, 1); } } else k.Sheet(Dome, new[] { 0, .15f, .4f, .75f, 1 }, new[] { 0, .5f, 1 }, a.I(0x18242C, 4, .06f), 0, true, 0);
            k.Loft(new Vector3(0, 2.1f, 2.62f), new Vector2(.46f, .2f), new Vector2(.36f, .14f), .52f, new Vector2(0, -.12f), a.Black); k.Box(new Vector3(0, 2.36f, 4.0f), new Vector3(.4f, .24f, .3f), a.Black);
            // Entrées d'air, tuyère.
            a.Both(q => { k.Hex(new Vector3(q * .55f, 1.42f, -.6f), new Vector3(q * .55f, 1.45f, 2.2f), new Vector3(q * 1.0f, 1.5f, 2.0f), new Vector3(q * 1.12f, 1.42f, -.6f), new Vector3(q * .55f, 2.3f, -.6f), new Vector3(q * .55f, 2.28f, 2.5f), new Vector3(q * .96f, 2.2f, 2.3f), new Vector3(q * 1.12f, 2.2f, -.6f), a.Skin); k.Hex(new Vector3(q * .62f, 1.52f, 2.1f), new Vector3(q * .62f, 1.52f, 2.24f), new Vector3(q * .94f, 1.56f, 2.09f), new Vector3(q * .94f, 1.56f, 2.0f), new Vector3(q * .62f, 2.22f, 2.3f), new Vector3(q * .62f, 2.22f, 2.52f), new Vector3(q * .91f, 2.15f, 2.34f), new Vector3(q * .91f, 2.15f, 2.2f), a.I(0x08090A, 0, .95f)); });
            k.Tube(new Vector3(0, 1.92f, -6.7f), new Vector3(0, 1.92f, -7.35f), .47f, .38f, a.I(0x3A3D40, 3, .4f, 1), a.Fine ? 22 : 8, false); k.Tube(new Vector3(0, 1.92f, -7.02f), new Vector3(0, 1.92f, -7.03f), .42f, .42f, a.I(0x2A0E06, 0, .9f), a.Fine ? 18 : 8); k.Tube(new Vector3(0, 1.92f, -7.35f), new Vector3(0, 1.92f, -6.9f), .36f, .40f, a.Black, a.Fine ? 18 : 6, false);
            // Voilure en flèche, plans arrière, dérives inclinées, missiles.
            a.Wing(new Vector3(.75f, 1.95f, 1.5f), new Vector3(4.7f, 1.9f, -2.4f), 5.0f, 1.25f, .22f, a.Skin); a.Wing(new Vector3(.6f, 1.88f, -4.6f), new Vector3(2.5f, 1.86f, -6.0f), 2.1f, .8f, .12f, a.Skin); a.Both(q => a.Wing(new Vector3(q * .68f, 2.25f, -3.9f), new Vector3(q * 1.3f, 4.25f, -5.75f), 2.6f, 1.0f, .13f, a.Skin, false));
            a.Both(q => { k.Tube(new Vector3(q * 4.74f, 1.9f, -1.5f), new Vector3(q * 4.74f, 1.9f, -4.3f), .075f, .075f, pale, 10); k.Tube(new Vector3(q * 4.74f, 1.9f, -1.5f), new Vector3(q * 4.74f, 1.9f, -1.15f), .075f, .01f, a.Black, 10); k.Tube(new Vector3(q * 2.7f, 1.55f, -.7f), new Vector3(q * 2.7f, 1.55f, -3.6f), .1f, .1f, pale, 10); k.Tube(new Vector3(q * 2.7f, 1.55f, -.7f), new Vector3(q * 2.7f, 1.55f, -.25f), .1f, .01f, a.Black, 10); k.Box(new Vector3(q * 2.7f, 1.74f, -1.9f), new Vector3(.07f, .22f, 1.1f), a.Skin); if (a.Fine) { foreach (float z in new[] { -3.9f, -4.25f }) k.Box(new Vector3(q * 4.74f, 1.9f, z), new Vector3(.36f, .015f, .2f), pale); k.Box(new Vector3(q * 2.7f, 1.55f, -3.45f), new Vector3(.46f, .02f, .26f), pale); } a.Lamp(new Vector3(q * 4.62f, 1.93f, -3.35f), q < 0 ? 0xE02A1E : 0x18A050, q < 0 ? 6 : 13); }); a.Lamp(new Vector3(0, 1.2f, 4.6f), 0xFFF1D6, 5);
            a.Both(q => a.Gear(q * 1.5f, -1.6f, .36f, new Vector3(q * 1.0f, 1.7f, -1.3f), .24f)); a.Gear(0, 4.3f, .27f, new Vector3(0, 1.6f, 4.1f), .18f);
        }
    }
    public sealed partial class MeshKit
    {
        /// <summary>Solide de révolution autour de z : profil (z, rayon), de l'arrière vers l'avant.</summary>
        public void Lathe3(Vector3 c, Ink ink, int sides, params (float z, float r)[] p) { for (int i = 0; i + 1 < p.Length; i++) Tube(c + Vector3.Back * p[i].z, c + Vector3.Back * p[i + 1].z, p[i].r, p[i + 1].r, ink, sides, false); }
    }
}
