using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public enum Pose { Move, Swim, Sit, Talk, Down, Bench, Dance, Phone, Lift, Stretch, Lie, Wave, Cower }

    /// <summary>Personnage articulé : un maillage déformé par 11 os, animé par calcul.</summary>
    public sealed partial class Human : Node3D
    {
        static readonly Dictionary<long, ArrayMesh> cache = new();
        static readonly Vector3[] Pivot = { new(0, .95f, 0), new(0, 1.05f, 0), new(0, 1.52f, 0), new(-.21f, 1.44f, 0), new(-.23f, 1.16f, 0), new(.21f, 1.44f, 0), new(.23f, 1.16f, 0), new(-.1f, .93f, 0), new(-.1f, .5f, 0), new(.1f, .93f, 0), new(.1f, .5f, 0) };
        static readonly int[] Up = { -1, 0, 1, 1, 3, 1, 5, 0, 7, 0, 9 };
        readonly Skeleton3D sk = new(); readonly MeshInstance3D mesh = new(); readonly Quaternion[] q = new Quaternion[23]; float phase, bobNow, delta, time, skip; public Pose Pose; public float Speed;

        public static Human Create(Node parent)
        {
            var h = new Human { Name = "Human" }; parent.AddChild(h); h.AddChild(h.sk); h.sk.AddChild(h.mesh); h.mesh.Skeleton = h.mesh.GetPathTo(h.sk); h.Build(Art.Rich); return h;
        }
        public static void Forget() { cache.Clear(); People.Forget(); }
        /// <summary>Détails ajoutés à la silhouette, cumulables.</summary>
        [System.Flags] public enum Extra { None = 0, Skirt = 1, Beard = 2, Glasses = 4, Pack = 8, Vest = 16, Bun = 32, Shorts = 64, Coat = 128, Apron = 256, Tie = 512 }
        public void Wear(int skin, int hair, int top, int legs, int shoes, int hat, int style, Extra extra = Extra.None)
        {
            if (rich) Build(false); long key = ((skin * 31L + hair) * 31 + top) * 31 + legs; key = (((key * 31 + shoes) * 31 + hat) * 31 + style) * 1031 + (int)extra; if (!cache.TryGetValue(key, out var m)) { if (cache.Count > 160) cache.Clear(); cache[key] = m = Make(skin, hair, top, legs, shoes, hat, style, extra); } mesh.Mesh = m;
        }
        static readonly int[] Skins = { 0xF0C8A4, 0xC98F65, 0x8D5A3B, 0x5E3B28, 0xE0AC80, 0x7A4A30, 0xB57B52 }, Hairs = { 0x2A1C14, 0x5B3A22, 0xB98A4A, 0x9A4A24, 0x17171A, 0x3A2A20 }, Tops = { 0xE8E1D0, 0x2F6F73, 0xD9552B, 0x33475B, 0xE0A030, 0x7FA05A, 0xA9B8C4, 0xB8433A, 0xF2C9A0, 0x4A7FB0, 0x8FB8A0, 0x26282E }, Trousers = { 0x2B3A4A, 0x3E4246, 0x8A7657, 0x1F4D5C, 0xD8CDB4, 0x5A3E30 };
        /// <summary>36 silhouettes au plus : assez de variété, peu de mémoire.</summary>
        public void WearRandom(int look, bool police = false)
        {
            var g = new Rng(look % 36 + 1); int skin = g.Pick(Skins), hair = g.Pick(Hairs), style = g.Range(0, 3); int top = g.Pick(Tops), legs = g.Pick(Trousers), hat = g.Chance(.2f) ? g.Pick(Tops) : -1;
            if (Art.Rich) { if (police) Put(Stranger(look, true), look, 34, 1); else { Put(Stranger(look), look % 36, 20 + look % 36, .96f + look % 9 * .01f); Scale = Vector3.One * (.96f + look % 9 * .01f); } }
            else if (police) Wear(skin, hair, 0x24476B, 0x1C2833, 0x111111, 0x1C2833, 0); else Wear(skin, hair, top, legs, 0x2A2522, hat, style);
        }
        /// <summary>Allure d'un inconnu (passant, conducteur, passager) sans lui créer de corps.</summary>
        public static Look Stranger(int look, bool police = false)
        {
            var g = new Rng(look % 36 + 1); int skin = g.Pick(Skins), hair = g.Pick(Hairs), style = g.Range(0, 3), top = g.Pick(Tops), legs = g.Pick(Trousers), hat = g.Chance(.2f) ? g.Pick(Tops) : -1; if (police) return Design(look, look % 3 == 0, 34, 1, Job.Officer, null, skin, hair, 0x24476B, 0x1C2833, 0x111111, 0x1C2833, 0, Extra.None);
            return Design(look % 36, look % 2 == 0, 20 + look % 36, 1, null, null, skin, hair, top, legs, 0x2A2522, hat, style, look % 5 == 0 ? Extra.Shorts : look % 7 == 0 ? Extra.Coat : Extra.None);
        }
        /// <summary>Habille selon l'âge, le métier en cours et les goûts ; la garde-robe change quand la personne achète des vêtements.</summary>
        public void Wear(Citizen c)
        {
            var b = new Rng(c.Id * 7 + 3); int skin = b.Pick(Skins), hair = c.Age > 62 ? 0xC9C9C4 : b.Pick(Hairs), style = b.Range(0, 3); bool woman = b.Chance(.5f); var w = new Rng(c.Look % 1000 + 1); int top = w.Pick(Tops), legs = w.Pick(Trousers), hat = w.Chance(.15f) ? w.Pick(Tops) : -1, shoes = w.Pick(new[] { 0x2A2522, 0xE8E6DF, 0x6B4E36 }); var e = Extra.None;
            if (woman) { if (w.Chance(.4f)) e |= Extra.Skirt; if (b.Chance(.35f)) e |= Extra.Bun; } else { if (style == 2) style = 1; if (b.Chance(.35f)) e |= Extra.Beard; } if (b.Chance(c.Age > 50 ? .5f : .18f)) e |= Extra.Glasses; if (w.Chance(.2f)) e |= Extra.Pack; if (w.Chance(.2f) && (e & Extra.Skirt) == 0) e |= Extra.Shorts; if (w.Chance(.15f)) e |= Extra.Coat;
            if (c.Now == Activity.Exercise) { e = (e & (Extra.Beard | Extra.Bun)) | Extra.Shorts; hat = -1; }
            else if (c.Now == Activity.Work) switch (c.Job)
            {
                case Job.Officer: top = 0x24476B; legs = hat = 0x1C2833; shoes = 0x111111; style = 1; e &= Extra.Beard | Extra.Glasses; break; case Job.Nurse: top = legs = 0x8FC7C4; hat = -1; style = 0; e &= Extra.Beard | Extra.Glasses | Extra.Bun; break;
                case Job.Docker: case Job.Worker: hat = 0xE0A030; legs = 0x33475B; e = (e & Extra.Beard) | Extra.Vest; break; case Job.Courier: top = hat = 0xD9552B; legs = 0x3E4246; e = (e & Extra.Beard) | Extra.Pack; break; case Job.Cook: top = 0xF1F1EC; hat = 0xF1F1EC; e = (e & Extra.Beard) | Extra.Apron; break;
                case Job.Clerk: case Job.Teacher: top = w.Pick(new[] { 0xE8EEF2, 0xD5DEE6 }); hat = -1; style = 1; e = (e & ~(Extra.Pack | Extra.Shorts | Extra.Coat)) | Extra.Tie; break; case Job.Farmer: legs = 0x4A6A8A; hat = 0xD8C7A0; e &= Extra.Beard; break; case Job.Mechanic: top = legs = 0x3F5F7F; e &= Extra.Beard; break;
            }
            float h = (woman ? .94f : 1) * b.Range(.94f, 1.06f) * (c.Age > 70 ? .96f : 1), f = b.Range(.9f, 1.18f); if (Art.Rich) Dress(c.Id, woman, c.Age, f, c.Now == Activity.Work ? c.Job : c.Now == Activity.Exercise ? Job.Trainer : null, null, skin, hair, top, legs, shoes, hat, style, e, h); else { Wear(skin, hair, top, legs, shoes, hat, style, e); Scale = new Vector3(h * f, h, h * f); }
        }
        /// <summary>Allures au choix du joueur ; la première est celle d'origine.</summary>
        static readonly (bool F, int Age, float Fat, int Skin, int Hair, int Style, Extra E, float H)[] Personas = { (false, 30, 1, 0xC98F65, 0x2A1C14, 1, Extra.None, 1), (true, 29, 1, 0x8D5A3B, 0x17171A, 2, Extra.None, .96f), (false, 34, 1.06f, 0x5E3B28, 0x17171A, 0, Extra.Beard, 1.02f), (true, 26, 1, 0xE0AC80, 0x17171A, 1, Extra.None, .93f), (false, 45, 1.12f, 0xF0C8A4, 0x9A4A24, 0, Extra.Beard | Extra.Glasses, 1), (true, 41, 1.04f, 0xF0C8A4, 0xB98A4A, 2, Extra.Bun, .97f), (false, 27, .95f, 0xE0AC80, 0x17171A, 1, Extra.Glasses, .98f), (true, 66, 1, 0xB57B52, 0xC9C9C4, 1, Extra.Glasses, .94f) };
        public static int PersonaCount => Personas.Length;
        public void WearOutfit(OutfitSpec o, int persona = 0) { int n = Mathf.Abs(persona) % Personas.Length; var p = Personas[n]; if (Art.Rich) Dress(n == 0 ? 4 : 40 + n, p.F, p.Age, p.Fat, null, o.Id, p.Skin, p.Hair, o.Top, o.Legs, o.Shoes, o.Hat, p.Style, p.E, p.H); else { Wear(p.Skin, p.Hair, o.Top, o.Legs, o.Shoes, o.Hat, p.Style, p.E); Scale = Vector3.One * p.H; } }

        void Rot(int i, float x, float y = 0, float z = 0) { q[i] = q[i].Slerp(U.Eul(x, y, z).GetRotationQuaternion(), U.Exp(14, delta)).Normalized(); sk.SetBonePoseRotation(i, q[i]); }
        Label3D bubble; float sayT; public string Words => bubble is { Visible: true } ? bubble.Text : "";
        /// <summary>Quelques mots au-dessus de la tête, lisibles de près.</summary>
        public void Say(string s)
        {
            if (bubble == null) AddChild(bubble = new Label3D { Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 44, PixelSize = .0064f, OutlineSize = 8, OutlineModulate = new Color(.03f, .08f, .1f, .9f), Width = 760, AutowrapMode = TextServer.AutowrapMode.WordSmart, VerticalAlignment = VerticalAlignment.Bottom, VisibilityRangeEnd = 24, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = Vector3.Up * 2.05f }); bubble.Text = s; bubble.Visible = true; sayT = 2 + s.Length * .045f;
        }
        public override void _Process(double d)
        {
            if (sayT > 0 && (sayT -= (float)d) <= 0) bubble.Visible = false;
            // Au loin, une image sur trois suffit.
            skip += (float)d; var cam = GetViewport().GetCamera3D(); float dist = cam == null ? 0 : cam.GlobalPosition.DistanceTo(GlobalPosition); if (!IsVisibleInTree() || skip < (dist > 80 ? .1f : dist > 40 ? .05f : 0)) return; delta = skip; skip = 0; time += delta; if (rich) { if (mesh.Mesh != null) { long m0 = Meter.Go(); Animate(delta, dist); Meter.End(Meter.Of.Human, m0); } return; }
            float run = Mathf.Clamp((Speed - 2) / 4, 0, 1), amp = Mathf.Clamp(Speed / 1.4f, 0, 1) * Mathf.Lerp(26, 46, run); phase += delta * (Pose == Pose.Swim ? 3.5f : Mathf.Lerp(5.5f, 10.5f, run) * Mathf.Clamp(Speed / 1.6f, .4f, 1.4f)); float s = Mathf.Sin(phase), c = Mathf.Cos(phase), bob = 0, breathe = Mathf.Sin(time * 1.7f);
            if (Air && Pose == Pose.Move) { Rot(0, 4); Rot(1, 8); Rot(2, -6); Rot(3, -40, 0, -48); Rot(4, -35); Rot(5, -40, 0, 48); Rot(6, -35); Rot(7, -52); Rot(8, 64); Rot(9, 8); Rot(10, 38); }
            else switch (Pose)
            {
                case Pose.Swim: Rot(0, 72, s * 8); Rot(1, 0); Rot(2, -55); Rot(3, -170 + s * 60, 0, -12); Rot(4, -20); Rot(5, -170 - s * 60, 0, 12); Rot(6, -20); Rot(7, c * 22); Rot(8, 14); Rot(9, -c * 22); Rot(10, 14); break;
                case Pose.Sit: Rot(0, 0); Rot(1, -8); Rot(2, 6); Rot(3, -52); Rot(4, -28); Rot(5, -52); Rot(6, -28); Rot(7, -82); Rot(8, 72); Rot(9, -82); Rot(10, 72); break;
                case Pose.Bench: Rot(0, 0); Rot(1, -10 + breathe); Rot(2, 6, Mathf.Sin(time * .6f) * 25); Rot(3, -24, 0, -8); Rot(4, -35); Rot(5, -24, 0, 8); Rot(6, -35); Rot(7, -84); Rot(8, 80); Rot(9, -84); Rot(10, 80); bob = -.43f; break;
                case Pose.Dance: { float b = Mathf.Sin(time * 7), h = Mathf.Sin(time * 3.5f); Rot(0, 0, h * 14, h * 4); Rot(1, b * 4, -h * 16, h * 6); Rot(2, b * 7); Rot(3, -120 + b * 25, 0, -20); Rot(4, -50 - b * 20); Rot(5, -95 - b * 30, 0, 20); Rot(6, -60 + b * 20); Rot(7, -14 - b * 12); Rot(8, 24 + b * 14); Rot(9, -14 + b * 12); Rot(10, 24 - b * 14); bob = -.05f - Mathf.Abs(b) * .04f; break; }
                case Pose.Phone: Rot(0, 0); Rot(1, breathe); Rot(2, 12, 10, 8); Rot(3, 0, 0, -6); Rot(4, -14); Rot(5, -48, 0, 14); Rot(6, -118); Rot(7, 0, 0, -3); Rot(8, 2); Rot(9, 0, 0, 3); Rot(10, 2); break;
                case Pose.Lift: { float b = Mathf.Clamp(Mathf.Sin(time * 1.6f) * 1.4f, -1, 1) * .5f + .5f; Rot(0, b * 25); Rot(1, b * 40); Rot(2, -b * 20); Rot(3, -40 - b * 20); Rot(4, -55 + b * 40); Rot(5, -40 - b * 20); Rot(6, -55 + b * 40); Rot(7, -b * 70); Rot(8, b * 75); Rot(9, -b * 70); Rot(10, b * 75); bob = -b * .24f; break; }
                case Pose.Stretch: { float b = Mathf.Sin(time * 4), u = b * .5f + .5f; Rot(0, 0); Rot(1, 0); Rot(2, 0); Rot(3, 0, 0, -20 - u * 140); Rot(4, 0); Rot(5, 0, 0, 20 + u * 140); Rot(6, 0); Rot(7, 0, 0, -4 - u * 20); Rot(8, 4); Rot(9, 0, 0, 4 + u * 20); Rot(10, 4); bob = u * .06f; break; }
                case Pose.Lie: Rot(0, -88); Rot(1, 0); Rot(2, 12); Rot(3, -165, 0, -30); Rot(4, -110); Rot(5, -165, 0, 30); Rot(6, -110); Rot(7, -30); Rot(8, 62); Rot(9, 0, 0, 5); Rot(10, 4); bob = -.79f; break;
                case Pose.Wave: Rot(0, 0); Rot(1, breathe); Rot(2, 0); Rot(3, 0, 0, -6); Rot(4, -12); Rot(5, -150, 0, 24 + 16 * Mathf.Sin(time * 7)); Rot(6, -24); Rot(7, 0); Rot(8, 0); Rot(9, 0); Rot(10, 0); break;
                case Pose.Cower: Rot(0, 20); Rot(1, 32 + breathe); Rot(2, 14); Rot(3, -70, 0, -6); Rot(4, -45); Rot(5, -70, 0, 6); Rot(6, -45); Rot(7, -100); Rot(8, 118); Rot(9, -10); Rot(10, 100); bob = -.45f; break;
                case Pose.Talk: Rot(0, 0); Rot(1, breathe); Rot(2, Mathf.Sin(time * 2.3f) * 4, Mathf.Sin(time * 1.1f) * 6); Rot(3, -28 + 14 * Mathf.Sin(time * 3), 0, -8); Rot(4, -65); Rot(5, 0, 0, 6); Rot(6, -12); Rot(7, 0); Rot(8, 0); Rot(9, 0); Rot(10, 0); break;
                case Pose.Down: Rot(0, -86); Rot(1, 0); Rot(2, 10); Rot(3, 0, 0, -60); Rot(4, -20); Rot(5, 0, 0, 60); Rot(6, -20); Rot(7, 0, 0, -8); Rot(8, 15); Rot(9, 0, 0, 8); Rot(10, 4); bob = -.75f; break;
                default:
                    Rot(0, 0, s * 4 * amp / 40); Rot(1, run * 13 + breathe, -s * 7 * amp / 40); Rot(2, -run * 8); Rot(3, s * amp, 0, -5); Rot(4, -12 - run * 65); Rot(5, -s * amp, 0, 5); Rot(6, -12 - run * 65); Rot(7, -s * amp); Rot(8, Mathf.Max(0, c) * amp * 1.5f + 3); Rot(9, s * amp); Rot(10, Mathf.Max(0, -c) * amp * 1.5f + 3); bob = -Mathf.Abs(s) * amp * .0011f; break;
            }
            if (armed != null) HoldGunLow(delta); bobNow = Mathf.Lerp(bobNow, bob, .4f); sk.SetBonePosePosition(0, Pivot[0] + Vector3.Up * bobNow);
        }
    }

    public sealed partial class Player : CharacterBody3D
    {
        public Human Look; public Vehicle Car; CollisionShape3D shape; float fall, airPeak, aloft; Vector3 flat; public float Health = 100, Stamina = 1; public bool Swimming { get; private set; } public bool Scripted { get; private set; } public bool Out;
        public P2 Pos => U.P(GlobalPosition); public float Speed => Aboard != null ? Aboard.Speed : flat.Length(); public float Heading => U.Yaw(Aboard != null ? Aboard.GlobalBasis : GlobalBasis);
        public static Player Create(Node parent)
        {
            var p = new Player { Name = "Player", CollisionLayer = U.PlayerBit, CollisionMask = U.World | U.Vehicles | U.Props, FloorSnapLength = .4f, FloorMaxAngle = Mathf.DegToRad(50) }; p.shape = new CollisionShape3D { Shape = new CapsuleShape3D { Radius = .3f, Height = 1.78f }, Position = new Vector3(0, .9f, 0) }; p.AddChild(p.shape); parent.AddChild(p); p.Look = Human.Create(p); return p;
        }
        public void Teleport(Vector3 at) { GlobalPosition = at; flat = Velocity = Vector3.Zero; fall = 0; aloft = 0; Look.Air = false; airPeak = at.Y; Fold(); shape.Disabled = Aboard != null; ResetPhysicsInterpolation(); }
        /// <summary>Le joueur est mené par une scène (monter, descendre) : plus de commandes ni de collisions.</summary>
        public void Script(bool on) { Scripted = on; shape.Disabled = on || Aboard != null; Look.Air = false; aloft = 0; flat = Velocity = Vector3.Zero; fall = 0; airPeak = GlobalPosition.Y; }
        public void Hurt(float d) => Health = Mathf.Max(0, Health - d);
        public void Tick(TouchState input, float camYaw, float dt)
        {
            if (Out && Car == null) { Lie(dt); return; } if (Car != null) { GlobalTransform = Car.Seat.GlobalTransform.Orthonormalized(); Look.Speed = 0; Look.Pose = Pose.Sit; Look.Grip = Car.Hands; flat = Vector3.Zero; return; } if (Riding()) { input.TakeJump(); return; }
            if (Scripted) { input.TakeJump(); return; } bool run = input.Run && Stamina > .02f && input.Move.Length() > .3f; Stamina = Mathf.Clamp(Stamina + dt * (run ? -.07f : .16f), 0, Needs.Breath(Game.I.Save)); var dir = new Basis(Vector3.Up, -Mathf.DegToRad(camYaw)) * new Vector3(input.Move.X, 0, -input.Move.Y); float want = Mathf.Min(1, dir.Length()) * (Swimming ? (run ? 3 : 1.9f) : Game.I.Guns.Ready ? (run ? 3.4f : 2.1f) : run ? 6.4f : 2.6f);
            if (Falling && (IsOnFloor() && drop > .3f || Swimming)) { Fold(); airPeak = GlobalPosition.Y; }
            float y = GlobalPosition.Y; float water = Map.WaterLevel(Pos); Swimming = U.GroundY(GlobalPosition) < water - 1.15f && y < water - .9f; bool floor = IsOnFloor(); flat = flat.MoveToward(dir.Normalized() * want, dt * (floor || Swimming ? 22 : Falling ? 0 : 6)); bool air = Drift(dir.LimitLength(1), dt);
            bool aim = Game.I.Guns.Ready; if (Swimming) { fall = Mathf.Lerp(fall, (water - 1.12f - y) * 4, dt * 6); airPeak = y; if (input.TakeJump()) fall = 2; }
            else if (air) input.TakeJump(); else if (floor) { float high = airPeak - y; if (high > 4.5f) { Hurt((high - 4.5f) * 14); Sfx.Crash(GlobalPosition, .5f); } airPeak = y; fall = 0; if (input.TakeJump()) fall = 5.4f; else Climb(dt); }
            else { fall -= 14 * dt; airPeak = Mathf.Max(airPeak, y); }
            Velocity = flat + Vector3.Up * fall; MoveAndSlide(); if (aim) { GlobalBasis = GlobalBasis.Orthonormalized().Slerp(new Basis(Vector3.Up, -Mathf.DegToRad(camYaw)), U.Exp(18, dt)).Orthonormalized(); float off = Mathf.DegToRad(U.Delta(camYaw, U.Yaw(U.P(flat)))); Look.Backward = Mathf.Abs(off) > 1.75f; if (Look.Backward) off -= Mathf.Pi * Mathf.Sign(off); Look.Stride = -off; } else if (flat.LengthSquared() > .1f) GlobalBasis = GlobalBasis.Orthonormalized().Slerp(new Basis(Vector3.Up, -Mathf.DegToRad(U.Yaw(U.P(flat)))), U.Exp(11, dt)).Orthonormalized();
            aloft = IsOnFloor() || Swimming ? 0 : aloft + dt; Look.Air = Falling || aloft > 0 && (fall > 2 || aloft > .13f); Look.Rise = Falling ? -3 : fall; Look.Speed = Falling ? 0 : flat.Length(); Look.Pose = Swimming ? Pose.Swim : Pose.Move; if (Health > 0) Health = Mathf.Min(100, Health + dt * .4f * Needs.Heal(Game.I.Save)); float under = U.GroundY(GlobalPosition); if (GlobalPosition.Y < under - 3) Teleport(new Vector3(GlobalPosition.X, under + .5f, GlobalPosition.Z)); /* passé sous le sol : on le remonte */
        }
        /// <summary>Inconscient : le corps glisse, tombe ou flotte, puis ne bouge plus.</summary>
        void Lie(float dt) { Fold(); float water = Map.WaterLevel(Pos); bool wet = U.GroundY(GlobalPosition) < water - .5f && GlobalPosition.Y < water; flat = flat.MoveToward(Vector3.Zero, dt * 7); fall = wet ? Mathf.Lerp(fall, (water - .35f - GlobalPosition.Y) * 3, U.Exp(5, dt)) : IsOnFloor() ? 0 : fall - 14 * dt; Velocity = flat + Vector3.Up * fall; MoveAndSlide(); Look.Speed = 0; Look.Air = false; Look.Aiming = false; Look.Watch = null; Look.Grip = null; Look.Pose = Pose.Down; float under = U.GroundY(GlobalPosition); if (GlobalPosition.Y < under - 3) Teleport(new Vector3(GlobalPosition.X, under + .3f, GlobalPosition.Z)); }
        /// <summary>Monte les trottoirs : le sol est connu par calcul, on se cale dessus.</summary>
        void Climb(float dt) { if (flat.LengthSquared() < .01f) return; var ahead = GlobalPosition + flat.Normalized() * .45f; float g = U.GroundY(ahead), dy = g - GlobalPosition.Y; if (dy > .02f && dy < .35f) GlobalPosition += Vector3.Up * dy; }
        public void Enter(Vehicle v) { Car = v; shape.Disabled = true; v.TakeWheel(); }
        public void Exit(bool move = true)
        {
            var v = Car; Car = null; v.Release(); if (!move) return; var o = v.GlobalPosition; var b = v.GlobalBasis; var at = o + Vector3.Up * v.Spec.Height; float side = v.Spec.Width * .5f + .7f, along = v.Spec.Length * .5f + .7f; var cap = new CapsuleShape3D { Radius = .28f, Height = 1.6f };
            foreach (var d in new[] { -b.X * side, b.X * side, b.Z * along, -b.Z * along }) { var c = o + d + Vector3.Up * .4f; var qy = new PhysicsShapeQueryParameters3D { Shape = cap, Transform = new Transform3D(Basis.Identity, c + Vector3.Up * .9f), CollisionMask = U.World | U.Vehicles }; if (GetWorld3D().DirectSpaceState.IntersectShape(qy, 1).Count == 0) { at = c; break; } }
            GlobalBasis = new Basis(Vector3.Up, -Mathf.DegToRad(U.Yaw(b))); Teleport(at);
        }
    }
}

namespace MarlowBay
{
    public sealed partial class Human
    {
        /// <summary>Mannequin de vitrine : une pose, plus aucun mouvement.</summary>
        public void Statue() { Force = "idle4"; ProcessMode = ProcessModeEnum.Disabled; }
    }
}
