using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public enum Pose { Move, Swim, Sit, Talk, Down, Bench, Dance, Phone, Lift, Stretch, Lie, Wave, Cower }

    /// <summary>Personnage articulé : un maillage déformé par 11 os, animé par calcul.</summary>
    public sealed partial class Human : Node3D
    {
        readonly Skeleton3D sk = new(); readonly MeshInstance3D mesh = new(); readonly Quaternion[] q = new Quaternion[23]; float delta, time, skip; public Pose Pose; public float Speed;

        public static Human Create(Node parent)
        {
            var h = new Human { Name = "Human" }; parent.AddChild(h); h.AddChild(h.sk); h.sk.AddChild(h.mesh); h.mesh.Skeleton = h.mesh.GetPathTo(h.sk); h.Build(); return h;
        }
        public static void Forget() => People.Forget();
        /// <summary>Détails ajoutés à la silhouette, cumulables.</summary>
        [System.Flags] public enum Extra { None = 0, Skirt = 1, Beard = 2, Glasses = 4, Pack = 8, Vest = 16, Bun = 32, Shorts = 64, Coat = 128, Apron = 256, Tie = 512, Swim = 1024 }
        static readonly int[] Skins = { 0xF0C8A4, 0xC98F65, 0x8D5A3B, 0x5E3B28, 0xE0AC80, 0x7A4A30, 0xB57B52 }, Hairs = { 0x2A1C14, 0x5B3A22, 0xB98A4A, 0x9A4A24, 0x17171A, 0x3A2A20 }, Tops = { 0xE8E1D0, 0x2F6F73, 0xD9552B, 0x33475B, 0xE0A030, 0x7FA05A, 0xA9B8C4, 0xB8433A, 0xF2C9A0, 0x4A7FB0, 0x8FB8A0, 0x26282E }, Trousers = { 0x2B3A4A, 0x3E4246, 0x8A7657, 0x1F4D5C, 0xD8CDB4, 0x5A3E30 };
        /// <summary>36 silhouettes au plus : assez de variété, peu de mémoire.</summary>
        public void WearRandom(int look, bool police = false)
        {
            if (police) { Put(Stranger(look, true), look, 34, 1); return; } Put(Stranger(look), look % 36, 20 + look % 36, .96f + look % 9 * .01f); Scale = Vector3.One * (.96f + look % 9 * .01f);
        }
        /// <summary>Allure d'un inconnu (passant, conducteur, passager) sans lui créer de corps.</summary>
        public static Look Stranger(int look, bool police = false)
        {
            var g = new Rng(look % 36 + 1); int skin = g.Pick(Skins), hair = g.Pick(Hairs), style = g.Range(0, 3), top = g.Pick(Tops), legs = g.Pick(Trousers), hat = g.Chance(.2f) ? g.Pick(Tops) : -1; if (police) return Design(look, look % 3 == 0, 34, 1, Job.Officer, null, skin, hair, 0x24476B, 0x1C2833, 0x111111, 0x1C2833, 0, Extra.None);
            return Design(look % 36, look % 2 == 0, 20 + look % 36, 1, null, null, skin, hair, top, legs, 0x2A2522, hat, style, look % 5 == 0 ? Extra.Shorts : look % 7 == 0 ? Extra.Coat : Extra.None);
        }
        static readonly int[] Beachwear = { 0x1E4D8C, 0xB8433A, 0x2F6F73, 0xE0A030, 0x1C1F24, 0x3FA6B5, 0x7A2430, 0xF2EFE6, 0x6B4E86 };
        /// <summary>Cette personne est installée sur le sable, en maillot.</summary>
        public static bool Sunning(Citizen c) => !c.Travelling && c.At?.Kind == LotKind.Beach && c.Doing?.Id == "beach";
        /// <summary>Quelqu'un au bord d'une piscine, en maillot.</summary>
        public void WearBather(int look) { var g = new Rng(look % 36 + 5); int skin = g.Pick(Skins), hair = g.Pick(Hairs), c = g.Pick(Beachwear), age = 22 + look % 36; Put(Design(look % 36, look % 2 == 0, age, 1, null, null, skin, hair, c, c, 0xE8E6DF, -1, g.Range(0, 3), Extra.Swim | (look % 3 == 0 ? Extra.Glasses : Extra.None)), look % 36, age, .97f + look % 7 * .01f); Scale = Vector3.One * (.97f + look % 7 * .01f); }
        static readonly int[] Evening = { 0x9A1F2E, 0x1C1F24, 0xC8A24A, 0x3A2A6A, 0x0F5A5A, 0xD8D4CC, 0xB03A78, 0x1E3A7A };
        /// <summary>Tenue de soirée pour les clubs : jupes, vestes et costumes, couleurs franches, sans sac ni chapeau.</summary>
        public void WearEvening(int look)
        {
            int n = look % 48; var g = new Rng(n * 13 + 9); bool f = n % 2 == 0; int skin = g.Pick(Skins), hair = g.Pick(Hairs), age = 21 + n % 24, top = g.Pick(Evening), dark = g.Pick(new[] { 0x17181C, 0x22242C, 0x2A2230 }); var e = f ? n % 3 != 1 ? Extra.Skirt : Extra.Coat : n % 3 == 0 ? Extra.Tie : n % 3 == 1 ? Extra.Coat : Extra.None;
            var l = Design(n, f, age, 1, null, null, skin, hair, top, f && n % 4 == 0 ? top : dark, 0x17181C, -1, 0, e); Put(l, n, age, f ? .95f : 1); Scale = Vector3.One * (f ? .95f : 1.01f);
        }
        /// <summary>Habille selon l'âge, le métier en cours et les goûts ; la garde-robe change quand la personne achète des vêtements.</summary>
        public void Wear(Citizen c)
        {
            var b = new Rng(c.Id * 7 + 3); int skin = b.Pick(Skins), hair = c.Age > 62 ? 0xC9C9C4 : b.Pick(Hairs), style = b.Range(0, 3); bool woman = b.Chance(.5f); var w = new Rng(c.Look % 1000 + 1); int top = w.Pick(Tops), legs = w.Pick(Trousers), hat = w.Chance(.15f) ? w.Pick(Tops) : -1, shoes = w.Pick(new[] { 0x2A2522, 0xE8E6DF, 0x6B4E36 }); var e = Extra.None;
            if (woman) { if (w.Chance(.4f)) e |= Extra.Skirt; if (b.Chance(.35f)) e |= Extra.Bun; } else { if (style == 2) style = 1; if (b.Chance(.35f)) e |= Extra.Beard; } if (b.Chance(c.Age > 50 ? .5f : .18f)) e |= Extra.Glasses; if (w.Chance(.2f)) e |= Extra.Pack; if (w.Chance(.2f) && (e & Extra.Skirt) == 0) e |= Extra.Shorts; if (w.Chance(.15f)) e |= Extra.Coat;
            if (c.Now == Activity.Exercise) { e = (e & (Extra.Beard | Extra.Bun)) | Extra.Shorts; hat = -1; }
            else if (Sunning(c)) { e = (e & (Extra.Beard | Extra.Bun | Extra.Glasses)) | Extra.Swim; top = legs = w.Pick(Beachwear); shoes = 0xE8E6DF; if (hat >= 0) hat = 0xE8E1D0; }
            else if (c.Now == Activity.Work) switch (c.Job)
            {
                case Job.Officer: top = 0x24476B; legs = hat = 0x1C2833; shoes = 0x111111; style = 1; e &= Extra.Beard | Extra.Glasses; break; case Job.Nurse: top = legs = 0x8FC7C4; hat = -1; style = 0; e &= Extra.Beard | Extra.Glasses | Extra.Bun; break;
                case Job.Docker: case Job.Worker: hat = 0xE0A030; legs = 0x33475B; e = (e & Extra.Beard) | Extra.Vest; break; case Job.Courier: top = hat = 0xD9552B; legs = 0x3E4246; e = (e & Extra.Beard) | Extra.Pack; break; case Job.Cook: top = 0xF1F1EC; hat = 0xF1F1EC; e = (e & Extra.Beard) | Extra.Apron; break;
                case Job.Clerk: case Job.Teacher: top = w.Pick(new[] { 0xE8EEF2, 0xD5DEE6 }); hat = -1; style = 1; e = (e & ~(Extra.Pack | Extra.Shorts | Extra.Coat)) | Extra.Tie; break; case Job.Farmer: legs = 0x4A6A8A; hat = 0xD8C7A0; e &= Extra.Beard; break; case Job.Mechanic: top = legs = 0x3F5F7F; e &= Extra.Beard; break;
            }
            float h = (woman ? .94f : 1) * b.Range(.94f, 1.06f) * (c.Age > 70 ? .96f : 1), f = b.Range(.9f, 1.18f); Dress(c.Id, woman, c.Age, f, c.Now == Activity.Work ? c.Job : c.Now == Activity.Exercise ? Job.Trainer : null, null, skin, hair, top, legs, shoes, hat, style, e, h);
        }
        /// <summary>Allures au choix du joueur ; la première est celle d'origine.</summary>
        static readonly (bool F, int Age, float Fat, int Skin, int Hair, int Style, Extra E, float H)[] Personas = { (false, 30, 1, 0xC98F65, 0x2A1C14, 1, Extra.None, 1), (true, 29, 1, 0x8D5A3B, 0x17171A, 2, Extra.None, .96f), (false, 34, 1.06f, 0x5E3B28, 0x17171A, 0, Extra.Beard, 1.02f), (true, 26, 1, 0xE0AC80, 0x17171A, 1, Extra.None, .93f), (false, 45, 1.12f, 0xF0C8A4, 0x9A4A24, 0, Extra.Beard | Extra.Glasses, 1), (true, 41, 1.04f, 0xF0C8A4, 0xB98A4A, 2, Extra.Bun, .97f), (false, 27, .95f, 0xE0AC80, 0x17171A, 1, Extra.Glasses, .98f), (true, 66, 1, 0xB57B52, 0xC9C9C4, 1, Extra.Glasses, .94f) };
        public static int PersonaCount => Personas.Length;
        public void WearOutfit(OutfitSpec o, int persona = 0) { int n = Mathf.Abs(persona) % Personas.Length; var p = Personas[n]; Dress(n == 0 ? 4 : 40 + n, p.F, p.Age, p.Fat, null, o.Id, p.Skin, p.Hair, o.Top, o.Legs, o.Shoes, o.Hat, p.Style, p.E, p.H); }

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
            skip += (float)d; var cam = GetViewport().GetCamera3D(); float dist = cam == null ? 0 : cam.GlobalPosition.DistanceTo(GlobalPosition); if (!IsVisibleInTree() || skip < (dist > 80 ? .1f : dist > 40 ? .05f : 0)) return; delta = skip; skip = 0; time += delta; if (mesh.Mesh != null) { long m0 = Meter.Go(); Animate(delta, dist); Meter.End(Meter.Of.Human, m0); }
        }
    }

    public sealed partial class Player : CharacterBody3D
    {
        public Human Look; public Vehicle Car; CollisionShape3D shape; float fall, airPeak, aloft; Vector3 flat; public float Health = 100, Stamina = 1; public bool Swimming { get; private set; } /// <summary>Tête sous l'eau, et air restant (1 : poumons pleins).</summary>
        public bool Under { get; private set; } public float Air = 1; float gasp; public bool Scripted { get; private set; } public bool Out;
        public P2 Pos => U.P(GlobalPosition); public float Speed => Aboard != null ? Aboard.Speed : flat.Length(); public float Heading => U.Yaw(Aboard != null ? Aboard.GlobalBasis : GlobalBasis);
        public static Player Create(Node parent)
        {
            var p = new Player { Name = "Player", CollisionLayer = U.PlayerBit, CollisionMask = U.World | U.Vehicles | U.Props, FloorSnapLength = .4f, FloorMaxAngle = Mathf.DegToRad(50) }; p.shape = new CollisionShape3D { Shape = new CapsuleShape3D { Radius = .3f, Height = 1.78f }, Position = new Vector3(0, .9f, 0) }; p.AddChild(p.shape); parent.AddChild(p); p.Look = Human.Create(p); return p;
        }
        public void Teleport(Vector3 at) { Steady(); Look.Firm(); GlobalPosition = at; flat = Velocity = Vector3.Zero; fall = 0; aloft = 0; Look.Air = false; airPeak = at.Y; Fold(); shape.Disabled = Aboard != null; ResetPhysicsInterpolation(); }
        /// <summary>Le joueur est mené par une scène (monter, descendre) : plus de commandes ni de collisions.</summary>
        public void Script(bool on) { Scripted = on; shape.Disabled = on || Aboard != null; Look.Air = false; aloft = 0; flat = Velocity = Vector3.Zero; fall = 0; airPeak = GlobalPosition.Y; }
        public void Hurt(float d) => Health = Mathf.Max(0, Health - d);
        public void Tick(TouchState input, float camYaw, float dt)
        {
            if (Reel(dt)) { input.TakeJump(); return; } if (Out && Car == null) { Lie(dt); return; } if (Car != null) { GlobalTransform = Car.Seat.GlobalTransform.Orthonormalized(); Look.Speed = 0; Look.Pose = Pose.Sit; Look.Grip = Car.Hands; flat = Vector3.Zero; return; } if (Riding()) { input.TakeJump(); return; }
            if (Scripted) { input.TakeJump(); return; } bool run = input.Run && Stamina > .02f && input.Move.Length() > .3f; Stamina = Mathf.Clamp(Stamina + dt * (run ? -.07f : .16f), 0, Needs.Breath(Game.I.Save)); var dir = new Basis(Vector3.Up, -Mathf.DegToRad(camYaw)) * new Vector3(input.Move.X, 0, -input.Move.Y); float want = Mathf.Min(1, dir.Length()) * (Swimming ? (run ? 3 : 1.9f) : Game.I.Guns.Ready ? (run ? 3.4f : 2.1f) : run ? 6.4f : 2.6f);
            if (Falling && (IsOnFloor() && drop > .3f || Swimming)) { Fold(); airPeak = GlobalPosition.Y; }
            float y = GlobalPosition.Y; float water = Map.WaterLevel(Pos); Swimming = U.GroundY(GlobalPosition) < water - 1.15f && y < water - .9f; bool floor = IsOnFloor(); flat = flat.MoveToward(dir.Normalized() * want, dt * (floor || Swimming ? 22 : Falling ? 0 : 6)); bool air = Drift(dir.LimitLength(1), dt);
            bool aim = Game.I.Guns.Ready; if (Swimming) { bool deep = y < water - 1.5f; float bed = U.GroundY(GlobalPosition); fall = Mathf.Lerp(fall, input.Fire ? y < bed + .75f ? Mathf.Max(0, (bed + .6f - y) * 3) : -2.8f : deep ? .7f : (water - 1.12f - y) * 4, dt * (deep || input.Fire ? 3 : 6)); airPeak = y; if (input.TakeJump()) fall = deep ? 4 : 2; }
            else if (air) input.TakeJump(); else if (floor) { float high = airPeak - y; if (high > 4.5f) { Hurt((high - 4.5f) * 14); Sfx.Crash(GlobalPosition, .5f); } airPeak = y; fall = 0; if (input.TakeJump()) fall = 5.4f; else Climb(dt); }
            else { fall -= 14 * dt; airPeak = Mathf.Max(airPeak, y); }
            Velocity = flat + Vector3.Up * fall; MoveAndSlide(); if (aim) { GlobalBasis = GlobalBasis.Orthonormalized().Slerp(new Basis(Vector3.Up, -Mathf.DegToRad(camYaw)), U.Exp(18, dt)).Orthonormalized(); float off = Mathf.DegToRad(U.Delta(camYaw, U.Yaw(U.P(flat)))); Look.Backward = Mathf.Abs(off) > 1.75f; if (Look.Backward) off -= Mathf.Pi * Mathf.Sign(off); Look.Stride = -off; } else if (flat.LengthSquared() > .1f) GlobalBasis = GlobalBasis.Orthonormalized().Slerp(new Basis(Vector3.Up, -Mathf.DegToRad(U.Yaw(U.P(flat)))), U.Exp(11, dt)).Orthonormalized();
            aloft = IsOnFloor() || Swimming ? 0 : aloft + dt; Look.Air = Falling || aloft > 0 && (fall > 2 || aloft > .13f); Look.Rise = Falling ? -3 : fall; Look.Speed = Falling ? 0 : flat.Length(); Look.Pose = Swimming ? Pose.Swim : Pose.Move; if (Health > 0) Health = Mathf.Min(100, Health + dt * .4f * Needs.Heal(Game.I.Save)); float under = U.GroundY(GlobalPosition); if (GlobalPosition.Y < under - 3) Teleport(new Vector3(GlobalPosition.X, under + .5f, GlobalPosition.Z)); /* passé sous le sol : on le remonte */ Under = Swimming && GlobalPosition.Y < water - 1.6f; Air = Mathf.Clamp(Air + (Under ? -dt / Sunken.Lung : dt * .35f), 0, 1); if (Under && Air <= 0 && (gasp -= dt) <= 0) { gasp = 1; Hurt(9); }
        }
        /// <summary>Inconscient : le corps glisse, tombe ou flotte, puis ne bouge plus.</summary>
        void Lie(float dt) { Fold(); float water = Map.WaterLevel(Pos); bool wet = U.GroundY(GlobalPosition) < water - .5f && GlobalPosition.Y < water; flat = flat.MoveToward(Vector3.Zero, dt * 7); fall = wet ? Mathf.Lerp(fall, (water - .35f - GlobalPosition.Y) * 3, U.Exp(5, dt)) : IsOnFloor() ? 0 : fall - 14 * dt; Velocity = flat + Vector3.Up * fall; MoveAndSlide(); Look.Speed = 0; Look.Air = false; Look.Aiming = false; Look.Watch = null; Look.Grip = null; Look.Pose = Pose.Down; float under = U.GroundY(GlobalPosition); if (GlobalPosition.Y < under - 3) Teleport(new Vector3(GlobalPosition.X, under + .3f, GlobalPosition.Z)); }
        /// <summary>Monte les trottoirs : le sol est connu par calcul, on se cale dessus.</summary>
        void Climb(float dt) { if (flat.LengthSquared() < .01f) return; var ahead = GlobalPosition + flat.Normalized() * .45f; float g = U.GroundY(ahead), dy = g - GlobalPosition.Y; if (dy > .02f && dy < .35f) GlobalPosition += Vector3.Up * dy; }
        public void Enter(Vehicle v) { Steady(); Car = v; shape.Disabled = true; v.TakeWheel(); }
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
