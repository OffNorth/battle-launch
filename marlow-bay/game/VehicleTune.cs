using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Préparation d'un véhicule : fiche modifiée pour la physique, pièces de carrosserie, assiette, carrossage, vinyles, turbo, échappement.
    /// Les modèles sont partagés entre voitures préparées à l'identique ; tout ce qui n'est que couleur passe par le matériau du véhicule.
    /// </summary>
    public sealed partial class Vehicle
    {
        /// <summary>Fiche d'origine (celle du catalogue) ; `Spec` est la fiche une fois préparée.</summary>
        public VehicleSpec Stock; public List<int> Fitted { get; private set; } public TuneSheet Tune { get; private set; } = Plain; static readonly TuneSheet Plain = new(); float spool, pop; MeshInstance3D under, flame; AudioStreamPlayer whistle;
        /// <summary>Pièces du modèle en cours de dessin (les modèles se dessinent un par un, sur le fil principal).</summary>
        static List<int> plan; static int Pick(Part p) => Math.Max(0, Tuning.Get(plan, p)); static readonly Part[] shaped = { Part.Body, Part.Wing, Part.Hood, Part.Exhaust, Part.Rims, Part.RimTone, Part.Tint };
        public int Got(Part p) => Math.Max(0, Tuning.Get(Fitted, p));
        public float Pressure => spool; public int Rating => Tuning.Rating(Spec, Tune, Boost); public float Horses => Tuning.Peak(Spec, Tune, Boost);

        string Key() { string k = Stock.Id; if (Fitted == null || IsAir || IsBoat) return Art.Rich ? k : k + Hue; bool any = false; string t = "#"; foreach (var p in shaped) { int v = Got(p); any |= v != 0; t += (char)('0' + v); } return (any ? k + t : k) + (Art.Rich ? "" : "|" + Hue); }
        /// <summary>Monte des pièces. `null` rend la voiture d'origine.</summary>
        public void Fit(List<int> parts)
        {
            Fitted = parts == null ? null : Tuning.Clean(Stock, parts); Tune = Fitted == null ? Plain : Tuning.Sheet(Fitted); Spec = Fitted == null ? Stock : Tuning.Apply(Stock, Fitted); Mass = Spec.Mass; float L = Spec.Length, W = Spec.Width; Inertia = new Vector3(L * L, L * L * 1.05f, W * W + 1) * Mass / 11; if (visual == null) return; parts2(); void parts2() { this.parts?.QueueFree(); own = null; BuildVisual(); Board(); still = 0; Pose4(); }
        }
        /// <summary>Oublie les modèles d'essai qu'aucune voiture ne porte plus.</summary>
        public static void Prune(IEnumerable<Vehicle> alive) { var keep = new HashSet<string>(); foreach (var v in alive) if (IsInstanceValid(v)) keep.Add(v.Key()); var dead = new List<string>(); foreach (var k in meshes.Keys) if (k.Contains('#') && !keep.Contains(k)) dead.Add(k); foreach (var k in dead) meshes.Remove(k); }

        /// <summary>Assiette et réglages propres à cette voiture, posés sur le modèle partagé.</summary>
        void Dress(float drop)
        {
            foreach (var c in parts.GetChildren()) if (c is Node3D n && Array.IndexOf(wheels, n) < 0) n.Position += Vector3.Down * drop; under = flame = null; int g = Got(Part.Glow); if (g > 0 && !Bike) { var c = new[] { Colors.White, new Color(.10f, .35f, 1), new Color(.62f, .12f, 1), new Color(.15f, 1, .32f), new Color(1, .10f, .08f) }[g]; under = Halo(new Vector2(Spec.Width + 1.5f, Spec.Length + 1.3f), c * 1.6f, true); under.Position = new Vector3(0, .09f, 0); parts.AddChild(under); }
            if (Got(Part.Turbo) > 0 || Got(Part.Exhaust) > 0) { flame = Halo(new Vector2(.55f, .55f), new Color(1, .55f, .2f), false); flame.Position = new Vector3(Spec.Width * .3f, .27f - drop, Spec.Length * .5f + .16f); flame.Visible = false; parts.AddChild(flame); }
        }
        static readonly Dictionary<(Color, bool), StandardMaterial3D> halos = new(); static GradientTexture2D soft;
        static MeshInstance3D Halo(Vector2 size, Color c, bool flat)
        {
            soft ??= new GradientTexture2D { Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(.5f, .5f), FillTo = new Vector2(1, .5f), Gradient = new Gradient { Offsets = new[] { 0, .45f, 1f }, Colors = new[] { Colors.White, new Color(.55f, .55f, .55f), Colors.Black } } };
            if (!halos.TryGetValue((c, flat), out var m)) halos[(c, flat)] = m = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add, AlbedoColor = c, AlbedoTexture = soft, CullMode = BaseMaterial3D.CullModeEnum.Disabled, BillboardMode = flat ? BaseMaterial3D.BillboardModeEnum.Disabled : BaseMaterial3D.BillboardModeEnum.Enabled, DisableReceiveShadows = true };
            return new MeshInstance3D { Mesh = flat ? new PlaneMesh { Size = size } : new QuadMesh { Size = size }, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 90 };
        }
        /// <summary>Vinyle et finition, au matériau.</summary>
        void Finish4()
        {
            if (coat == null) return; int v = Got(Part.Vinyl); var c = Art.Rgb(Tuning.ToneRgb[Got(Part.VinylTone)]).SrgbToLinear(); coat.SetShaderParameter("vinyl", (float)v); coat.SetShaderParameter("vinyl_tone", new Vector3(c.R, c.G, c.B)); coat.SetShaderParameter("finish", (float)Got(Part.Finish)); coat.SetShaderParameter("size", new Vector3(Spec.Width, Spec.Height, Spec.Length));
        }

        /// <summary>Pose les quatre roues : braquage, rotation, carrossage, voie élargie.</summary>
        void Pose4()
        {
            for (int i = 0; i < 4; i++) if (wheels[i] != null)
            {
                var p = WheelPos(i); if (!Freeze) p.Y += Mathf.Clamp(compress[Bike ? i * 2 : i] - .105f, -.12f, .1f); bool front = Bike ? i == 0 : i < 2; int side = i % 2 == 0 ? -1 : 1; if (!Bike) p.X += side * (Tune.Track - Tune.Camber * .0022f);
                var turn = new Basis(Vector3.Up, front ? -Mathf.DegToRad(steerNow) : 0) * (Tune.Camber > 0 && !Bike ? new Basis(Vector3.Back, Mathf.DegToRad(side * Tune.Camber)) : Basis.Identity) * new Basis(Vector3.Right, -spin); if (painted.Count > 0 && !Bike && i % 2 == 0) turn *= Flip; wheels[i].Transform = new Transform3D(turn, p);
            }
        }

        // ---- Turbo et échappement -------------------------------------------------
        /// <summary>Le turbo prend ses tours sous charge et les perd dès qu'on lève le pied ; le lever fait souffler la soupape et claquer l'échappement.</summary>
        float Blow(float dt)
        {
            if (Tune.Turbo <= 0) return 1; bool on = gas > .35f && Revs > .3f; float was = spool; spool = Mathf.MoveToward(spool, on ? 1 : 0, dt * (on ? Tune.Turbo > .2f ? .85f : 1.7f : 2.6f)); if (!on && was > .55f && gas < .1f && pop <= -.5f && PlayerDriven) pop = .5f; return 1 + Tune.Turbo * spool;
        }
        float push, rpm = 900; AudioStreamPlayer scream; /// <summary>Pour les essais : régime entendu, tours par minute.</summary>
        public float Heard => rpm;
        /// <summary>Le moteur du joueur : la boucle douce et la boucle en charge se relaient selon l'accélérateur, au vrai régime.</summary>
        void Voice(float dt)
        {
            if (engine == null) return; if (growl == null) { engine.PitchScale = Mathf.Max(.1f, Mathf.Lerp(engine.PitchScale, Health <= 0 ? .1f : .45f + Revs * .65f, U.Exp(14, dt))); Sfx.Volume(engine, Health <= 0 ? 0 : .17f + Mathf.Abs(gas) * .16f + Revs * .07f); return; }
            var k = Motor.Of(this); var (w0, r0) = Motor.Layer(k, 0); var (w1, r1) = Motor.Layer(k, 1); var (w2, r2) = Motor.Layer(k, 2); scream ??= Sfx.Loop(this, w2, Sfx.Engines); if (engine.Stream != w0) { engine.Stream = w0; growl.Stream = w1; scream.Stream = w2; engine.Play(); growl.Play(); scream.Play(); }
            push = Mathf.Lerp(push, Health <= 0 ? 0 : Mathf.Clamp(Mathf.Abs(gas), 0, 1), U.Exp(gas > push ? 13 : 7, dt)); rpm = Mathf.Lerp(rpm, Health <= 0 ? 60 : Motor.Rpm(k, Mathf.Clamp(Revs, 0, 1.05f)), U.Exp(15, dt)); float loud = Health <= 0 ? 0 : .3f + Revs * .16f + (Got(Part.Exhaust) > 0 ? .1f : 0), high = Motor.High(rpm); engine.PitchScale = Mathf.Max(.1f, rpm / r0); growl.PitchScale = Mathf.Max(.1f, rpm / r1); scream.PitchScale = Mathf.Max(.1f, rpm / r2);
            float low = Mathf.Sqrt(1 - high); Sfx.Volume(engine, loud * Mathf.Sqrt(1 - push) * .85f * low); Sfx.Volume(growl, loud * Mathf.Sqrt(push) * low); Sfx.Volume(scream, loud * Mathf.Sqrt(high) * (.5f + push * .5f));
        }
        void Pops(float dt)
        {
            if (pop > -.5f) { if (pop > .499f) { Sfx.Play(Sfx.BlowOff, .5f, .95f + GD.Randf() * .1f); if (Got(Part.Exhaust) > 0 || Tune.Turbo > .2f) Sfx.Play(Sfx.Pop, .45f, .9f + GD.Randf() * .3f); } pop -= dt; }
            if (flame != null) flame.Visible = pop > .30f && (int)(pop * 28) % 2 == 0 && (Got(Part.Exhaust) > 0 || Tune.Turbo > .2f);
            float w = PlayerDriven && Tune.Turbo > 0 ? spool * Mathf.Clamp(Revs, 0, 1) * (Tune.Turbo > .2f ? .10f : .06f) : 0; if (w > .002f && whistle == null) whistle = Sfx.Loop(this, Sfx.Whistle, Sfx.Engines); if (whistle != null) { Sfx.Volume(whistle, w); whistle.PitchScale = .7f + spool * .5f + Revs * .35f; }
        }

        // ---- Pièces ---------------------------------------------------------------
        static readonly Ink Carbon = Tone(0x1A1C1F, 16, .16f);
        internal sealed partial class Kit
        {
            /// <summary>Colonne de tôle à la hauteur de z, y compris dans les angles du nez et de la poupe.</summary>
            float Col2(float z) { var h = Hull; if (z > h.Z1) { float t = Mathf.Clamp((z - h.Z1) / Mathf.Max(.01f, h.CornerF - .04f), 0, 1); return 1 - Mathf.Asin(Mathf.Pow(t, h.PowF * .5f)) / (Mathf.Pi * .5f); } if (z < h.Z0) { float t = Mathf.Clamp((h.Z0 - z) / Mathf.Max(.01f, h.CornerR - .03f), 0, 1); return 2 + Mathf.Asin(Mathf.Pow(t, h.PowR * .5f)) / (Mathf.Pi * .5f); } return h.U(z); }
            static float[] Steps(float a, float b, int n) { var r = new float[n + 1]; for (int i = 0; i <= n; i++) r[i] = Mathf.Lerp(a, b, i / (float)n); return r; }
            /// <summary>Lame basse qui suit la caisse : lèvre avant, bas de caisse, jupe arrière. `drop` sous la tôle, `reach` vers l'extérieur.</summary>
            void Blade(Ink ink, float u0, float u1, float rise, float drop, float reach, int n)
            {
                var h = Hull; Vector3 At(float u, float t) { var p = h.Skin(u, .06f); float lo = h.Low.At(h.N(p.Z)); var o = h.Normal(u, .3f); o.Y = 0; o = o.Normalized(); var q = h.Skin(u, h.H(u, lo + rise)); int i = Mathf.Clamp((int)t, 0, 3); (float d, float y) S(int k) => k switch { 0 => (-.10f, lo - drop), 1 => (reach, lo - drop), 2 => (reach, lo - drop + .022f), 3 => (reach * .42f, lo - drop + .040f + rise * .25f), _ => (.004f, lo + rise) }; var (d0, y0) = S(i); var (d1, y1) = S(i + 1); float f = t - i, d = Mathf.Lerp(d0, d1, f), y = Mathf.Lerp(y0, y1, f); var b = y > lo ? h.Skin(u, h.H(u, y)) : p; return new Vector3(b.X + o.X * d, y, b.Z + o.Z * d); }
                for (int i = 0; i < 4; i++) { B.Sheet(At, Steps(u0, u1, n), new[] { i, i + .999f }, ink, 0, true, 1); if (i > 0) F.Sheet(At, Steps(u0, u1, Math.Max(2, n / 3)), new[] { i, i + .999f }, ink, 0, true, 1); }
            }
            /// <summary>Ailes larges rapportées, avec leurs vis.</summary>
            void Fenders(Ink ink, float wide, float reach)
            {
                var h = Hull; foreach (float w in h.Axles)
                {
                    float hi = h.Top.At(h.N(w)) - .05f, room = Mathf.Min(reach, hi - h.Radius - h.Arch); Vector3 At(float a, float r) { float g = (a * 1.12f - .06f) * Mathf.Pi, rad = h.Arch + r * (Mathf.Sin(g) > 0 ? Mathf.Lerp(reach, room, Mathf.Sin(g)) : reach), z = w + Mathf.Cos(g) * rad, y = Mathf.Max(h.Low.At(h.N(z)) + .01f, h.Radius + Mathf.Sin(g) * rad), u = Col2(z); var p = h.Skin(u, h.H(u, y)); float e = r < .12f ? Mathf.Lerp(.9f, 1, r / .12f) : r < .78f ? Mathf.Lerp(1, .52f, (r - .12f) / .66f) : Mathf.Lerp(.52f, 0, (r - .78f) / .22f); return new Vector3(p.X + wide * e + .002f, y, z); }
                    B.Sheet(At, Steps(0, 1, 22), new[] { 0, .12f, .34f, .56f, .78f, .999f }, ink, 0, true, 1); F.Sheet(At, Steps(0, 1, 7), new[] { 0, .5f, .999f }, ink, 0, true, 1); B.Sheet((a, t) => { var p = At(a, 0); return new Vector3(p.X - (1 - t) * (wide + .06f), p.Y, p.Z); }, Steps(0, 1, 16), new[] { 0f, 1 }, Matte, 0, true, 1);
                    for (int i = 1; i < 9; i++) { var p = At(i / 9f, .82f); foreach (int q in Both) { var c = new Vector3(q * p.X, p.Y, p.Z); B.Tube(c, c + Vector3.Right * q * .008f, .011f, .009f, Raw, 6); } }
                }
            }
            /// <summary>Aileron : corde, largeur, hauteur du plan au-dessus du sol, supports et dérives.</summary>
            void Plane(float y, float z, float chord, float wide, float post, bool plates, Ink ink)
            {
                float deck = Hull.Lid(Col2(z + .06f), 1).Y - .02f; foreach (var m in new[] { B, F }) { float v = m.Bevel; m.Bevel = m == B ? .010f : 0; m.Loft(new Vector3(0, y, z), new Vector2(wide, chord), new Vector2(wide, chord * .82f), .026f, new Vector2(0, -.02f), ink); m.Box(new Vector3(0, y + .035f, z - chord * .46f), new Vector3(wide, .034f, .012f), ink); foreach (int q in Both) { m.Loft(new Vector3(q * post, deck, z + .03f), new Vector2(.022f, .19f), new Vector2(.018f, .12f), y - deck + .01f, new Vector2(0, -.03f), Gloss); if (plates) m.Loft(new Vector3(q * wide * .5f, y - .10f, z - .01f), new Vector2(.012f, chord * 1.1f), new Vector2(.012f, chord * 1.25f), .22f, Vector2.Zero, ink); } m.Bevel = v; }
            }
            void Duck(Ink ink)
            {
                var h = Hull; Vector3 At(float u, float t) { var p = h.Lid(u, .02f); float k = Mathf.SmoothStep(2.10f, 2.45f, u); return t < 1 ? new Vector3(p.X, p.Y + Mathf.Lerp(.004f, .085f, t * t) * k, p.Z + Mathf.Lerp(.17f, -.045f, t) * k) : new Vector3(p.X, p.Y + Mathf.Lerp(.085f, -.012f, t - 1) * k, p.Z + Mathf.Lerp(-.045f, -.012f, t - 1) * k); }
                foreach (bool fine in new[] { true, false }) foreach (bool top in new[] { true, false }) (fine ? B : F).Sheet((u, t) => At(u, top ? t : t + 1), Steps(2.12f, 3, fine ? 12 : 5), top && fine ? new[] { 0, .35f, .7f, .999f } : new[] { 0, .999f }, ink, 0, true, 1, null, null, false);
            }
            /// <summary>Toutes les pièces de carrosserie choisies, posées sur la tôle d'origine.</summary>
            void Aero()
            {
                int body = Pick(Part.Body), wing = Pick(Part.Wing), hood = Pick(Part.Hood), pipe = Pick(Part.Exhaust); var h = Hull; float back = -L * .5f; if (body > 0)
                {
                    float fa = L * .31f + h.Arch + (body == 3 ? .10f : .02f), fb = L * .31f - h.Arch - .02f, ra = -L * .31f + h.Arch + .02f, rb = -L * .31f - h.Arch - (body == 3 ? .10f : .02f); var ink = body == 1 ? Gloss : body == 2 ? Col : Carbon; float d = body == 1 ? .025f : .045f, o = body == 1 ? .03f : body == 2 ? .055f : .075f;
                    Blade(ink, 0, Col2(fa), body == 2 ? .11f : .07f, d, o + (body == 3 ? .03f : 0), 12); Blade(ink, Col2(fb), Col2(ra), body == 2 ? .10f : .07f, d, o + (body == 3 ? .02f : 0), 6); Blade(ink, Col2(rb), 3, body == 2 ? .10f : .06f, d, o * .7f, 10);
                    if (body > 1) { float y = h.Low.At(-.96f) - .03f; for (int i = 0; i < 6; i++) { float x = (i - 2.5f) * W * .115f; B.Loft(new Vector3(x, y - .035f, back + .13f), new Vector2(.012f, .30f), new Vector2(.012f, .24f), .12f, new Vector2(0, -.02f), Gloss); } h.Patch(B, 0, .60f, .02f, .02f, .30f, .28f, Mesh8, .006f, 8, 2, .12f); foreach (int q in Both) for (int i = 0; i < 2; i++) { float z = L * .455f - i * .02f, yy = h.Low.At(.9f) + .13f + i * .12f; var p = On(Mathf.Min(z, h.Z1 + .10f), yy); B.Hex(new(q * (p.X - .01f), yy, p.Z - .10f), new(q * (p.X - .01f), yy, p.Z + .08f), new(q * (p.X + .10f), yy, p.Z - .02f), new(q * (p.X + .10f), yy, p.Z - .12f), new(q * (p.X - .01f), yy + .008f, p.Z - .10f), new(q * (p.X - .01f), yy + .008f, p.Z + .08f), new(q * (p.X + .10f), yy + .03f, p.Z - .02f), new(q * (p.X + .10f), yy + .03f, p.Z - .12f), Gloss); } }
                    if (body == 3) Fenders(Col, .062f, .13f);
                }
                if (hood > 0)
                {
                    bool black = hood != 2; float a = Col2(L * .213f), b = .42f; if (black) { B.Sheet(h.Lid, Steps(b, a, 14), new[] { .15f, .3f, .45f, .6f, .8f, 1 }, Carbon, .0035f, true, 0); F.Sheet(h.Lid, Steps(b, a, 5), new[] { .15f, .6f, 1 }, Carbon, .004f, true, 0); }
                    if (hood == 2) { float z = L * .31f, y = h.Lid(Col2(z), 1).Y - .03f; foreach (var m in new[] { B, F }) { float v = m.Bevel; m.Bevel = m == B ? .03f : 0; m.Loft(new Vector3(0, y, z), new Vector2(W * .30f, .52f), new Vector2(W * .24f, .34f), .115f, new Vector2(0, .07f), Col); m.Bevel = v; } B.Box(new Vector3(0, y + .075f, z + .24f), new Vector3(W * .22f, .05f, .03f), Pit); }
                    if (hood == 3) for (int i = 0; i < 4; i++) { float z = L * .30f - i * .075f; float u = Col2(z), u2 = Col2(z - .045f); B.Sheet(h.Lid, new[] { u, (u + u2) * .5f, u2 }, new[] { .34f, .52f, .70f }, Pit, .007f, true, 1); }
                }
                var wk = body == 3 || hood is 1 or 3 ? Carbon : Col; if (wing == 1) Duck(Col); else if (wing == 2) Plane(h.Lid(Col2(-L * .44f), 1).Y + .16f, -L * .455f, .23f, W * .82f, W * .33f, false, wk); else if (wing == 3) Plane(Mathf.Max(H * .97f, h.Lid(Col2(-L * .44f), 1).Y + .3f), -L * .47f, .31f, W * .94f, W * .24f, true, Carbon);
                if (pipe == 1) { float x = W * .30f; B.Tube(new Vector3(x, .25f, back + .3f), new Vector3(x, .27f, back - .11f), .058f, .062f, Bright, 16, false); B.Tube(new Vector3(x, .268f, back - .02f), new Vector3(x, .268f, back - .015f), .056f, .056f, Pit, 12); F.Tube(new Vector3(x, .26f, back + .1f), new Vector3(x, .27f, back - .11f), .06f, .06f, Bright, 6); }
                else if (pipe == 2) foreach (int q in Both) foreach (float x in new[] { W * .24f, W * .315f }) { B.Tube(new Vector3(q * x, .25f, back + .3f), new Vector3(q * x, .255f, back - .055f), .038f, .041f, Bright, 14, false); B.Tube(new Vector3(q * x, .254f, back - .005f), new Vector3(q * x, .254f, back), .036f, .036f, Pit, 10); }
            }
            /// <summary>Appelé une fois la voiture d'origine dessinée.</summary>
            void Extras() { if (plan == null || Hull == null || Cab == null || !Tuning.Shapes(S)) return; Aero(); }
        }
        static Ink? RimInk() => Pick(Part.RimTone) switch { 1 => Tone(0xEDEDEA, 2, .18f), 2 => Tone(0x101113, 2, .14f), 3 => Tone(0xD2A440, 3, .20f, 1), 4 => Tone(0x8A5C38, 3, .28f, 1), 5 => Tone(0xB81A1A, 2, .15f), _ => null };
        static Rim Wear(Rim stock) => Pick(Part.Rims) switch { 1 => Rim.Ten, 2 => Rim.Five, 3 => Rim.Six, 4 => Rim.Chrome, 5 => Rim.Steel, _ => stock };
        static float Shade(float t) => Pick(Part.Tint) switch { 1 => Mathf.Max(t, .70f), 2 => Mathf.Max(t, .84f), 3 => .95f, _ => t };

        /// <summary>Version légère (niveau Potato) des mêmes pièces.</summary>
        static void Plain4(MeshKit k, VehicleSpec s, int paint)
        {
            if (plan == null || !Tuning.Shapes(s)) return; float L = s.Length, W = s.Width, H = s.Height, belt = H * .62f; const int Dark = 0x17191C; int body = Pick(Part.Body), wing = Pick(Part.Wing), hood = Pick(Part.Hood);
            if (body > 0) { float w = W + (body == 3 ? .13f : .05f); int c = body == 2 ? paint : Dark; k.Box(new Vector3(0, .17f, L * .5f - .06f), new Vector3(w * .92f, .06f, .3f), c); k.Box(new Vector3(0, .19f, -L * .5f + .05f), new Vector3(w * .92f, .1f, .24f), c); foreach (int q in new[] { -1, 1 }) { k.Box(new Vector3(q * w * .485f, .20f, 0), new Vector3(.07f, .1f, L * .34f), c); if (body == 3) foreach (int e in new[] { -1, 1 }) k.Box(new Vector3(q * (W * .5f + .02f), s.WheelRadius * 2.28f, e * L * .31f), new Vector3(.12f, .07f, s.WheelRadius * 2.3f), paint); } }
            if (wing > 0) { float y = wing == 1 ? belt + .10f : wing == 2 ? belt + .24f : H * .97f, z = -L * .47f; k.Box(new Vector3(0, y, z), new Vector3(W * .9f, wing == 1 ? .09f : .035f, wing == 3 ? .32f : .2f), wing == 1 ? paint : Dark); if (wing > 1) foreach (int q in new[] { -1, 1 }) k.Box(new Vector3(q * W * .28f, (y + belt) * .5f, z + .02f), new Vector3(.03f, y - belt + .1f, .12f), Dark); }
            if (hood > 0) k.Box(new Vector3(0, belt - .02f, L * .33f), new Vector3(W * .34f, .07f, .42f), hood == 2 ? paint : Dark);
        }
    }

    public static partial class Sfx
    {
        static AudioStreamWav blow, bang, whine;
        /// <summary>Son court, au volume et à la hauteur voulus.</summary>
        public static void Play(AudioStream s, float v, float pitch = 1) { var g = Game.I; if (g == null || v <= .01f) return; var a = new AudioStreamPlayer { Stream = s, Bus = Effects, VolumeDb = Mathf.LinearToDb(Mathf.Min(1, v)), PitchScale = pitch }; g.AddChild(a); a.Finished += a.QueueFree; a.Play(); }
        public static AudioStreamWav BlowOff { get { if (blow != null) return blow; float y = 0; return blow = Make(.34f, false, t => { y += (Hiss(t, 9000) - y) * .62f; return y * Mathf.Exp(-t * 9) * (.7f + .3f * Mathf.Sin(t * 210)) * .8f; }); } }
        public static AudioStreamWav Pop { get { if (bang != null) return bang; float y = 0; return bang = Make(.42f, false, t => { y += (Hiss(t, 5000) - y) * .28f; float e = 0; foreach (float a in new[] { 0f, .07f, .16f, .27f }) if (t >= a) e = Mathf.Max(e, Mathf.Exp(-(t - a) * 55) * (1 - a)); return y * e * 1.9f; }); } }
        public static AudioStreamWav Whistle => whine ??= Make(.25f, true, t => .5f * Mathf.Sin(Mathf.Tau * 2200 * t) + .2f * Mathf.Sin(Mathf.Tau * 3312 * t));
    }
}
