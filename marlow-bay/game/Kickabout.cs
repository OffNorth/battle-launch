using System;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Ballon et score du stade où se trouve le joueur. On pousse le ballon en marchant dedans, on le frappe avec le bouton d'action ;
    /// une voiture peut aussi le taper. Le ballon n'existe que sur l'appareil du joueur, même en ligne.
    /// </summary>
    public sealed partial class Kickabout : Node3D
    {
        /// <summary>Couche du ballon : rien ne bute dessus, lui bute sur le décor et les véhicules.</summary>
        public const uint Layer = 16; const float Near = 75, Far = 95, Reach = 1.25f;
        public static readonly Color[] Tones = { new(.25f, .92f, .82f), new(1, .75f, .3f) };
        Game g; public Pitch Pitch { get; private set; } public RigidBody3D Ball { get; private set; } public readonly FootballScore Score = new(); Label3D[] digits; float busy, still, look, hot, celebrate; bool told;
        public static Kickabout Create(Game g) { var f = new Kickabout { g = g, Name = "Kickabout" }; g.AddChild(f); return f; }

        /// <summary>Le joueur est dans l'enceinte de jeu, à pied ou en voiture.</summary>
        public bool Playing => Pitch != null && !g.Inn.Active && Inside(g.Player.GlobalPosition);
        bool Inside(Vector3 at) { var q = Pitch.Lot.Local(U.P(at)); return Pitch.Holds(q.X, q.Z) && Mathf.Abs(at.Y - Pitch.Lot.Y) < 6; }
        /// <summary>Le ballon est à portée de pied.</summary>
        public bool CanKick => Playing && busy <= 0 && g.Player.Aboard == null && !g.Player.Out && Gap() is var d && d.Y < 1.3f && new Vector2(d.X, d.Z).Length() < Reach;
        Vector3 Gap() => Ball.GlobalPosition - g.Player.GlobalPosition;

        public void Tick(float dt)
        {
            if (Pitch != null && P2.Distance(Pitch.Lot.Center, g.Player.Pos) > Far) Pack(); if (Pitch == null) { if ((look -= dt) > 0) return; look = .5f; foreach (var l in g.City.Lots) if (l.Kind == LotKind.Stadium && P2.Distance(l.Center, g.Player.Pos) < Near) { Lay(l); break; } return; }
            if (hot > 0) hot -= dt; if (Playing && !told) { told = true; g.Hud.Toast("Walk into the ball to dribble, KICK to shoot. Teal attacks the amber end."); }
            var q = Pitch.Lot.Local(U.P(Ball.GlobalPosition)); float up = Ball.GlobalPosition.Y - Pitch.Lot.Y;
            if (busy > 0) { if ((busy -= dt) <= 0) Kickoff(); return; }
            int side = Pitch.Scored(q.X, up, q.Z); if (side != 0) { int team = Score.Goal(side); busy = 2.6f; celebrate = 2.6f; Show(); if (Playing) { g.Hud.Banner("GOAL!   " + Score); Sfx.Play(Sfx.Crowd, .8f); Sfx.Chime(); } return; }
            // Perdu dans les gradins ou dans le tunnel, ou tombé hors du monde : remise en jeu au centre.
            if (Pitch.Holds(q.X, q.Z, .1f) && up > -1) still = 0; else if ((still += dt) > 2.5f || up < -1) { Kickoff(); if (Playing) g.Hud.Toast("Out of play. Ball back on the spot."); return; }
            Dribble(dt);
        }
        /// <summary>Le ballon reste juste devant les pieds de qui avance dedans ; il s'échappe un peu en course.</summary>
        void Dribble(float dt)
        {
            var p = g.Player; if (hot > 0 || !Playing || p.Aboard != null || p.Out || p.Speed < .6f) return; var d = Gap(); float up = d.Y; d.Y = 0; if (up > .7f || d.Length() > .85f) return;
            var go = p.Velocity; go.Y = 0; if (go.LengthSquared() < .2f) return; var ahead = p.GlobalPosition + go.Normalized() * (.55f + go.Length() * .03f); var pull = ahead - Ball.GlobalPosition; pull.Y = 0; var want = go * 1.04f + (pull * 7).LimitLength(4); var v = Ball.LinearVelocity; float k = U.Exp(16, dt); Ball.LinearVelocity = new Vector3(Mathf.Lerp(v.X, want.X, k), v.Y, Mathf.Lerp(v.Z, want.Z, k)); Ball.AngularVelocity = new Vector3(want.Z, 0, -want.X) / Pitch.Ball;
        }
        /// <summary>Frappe : dans le sens de la course, ou de la caméra à l'arrêt. En courant, plus fort et plus haut.</summary>
        public void Kick()
        {
            if (!CanKick) return; var p = g.Player; float yaw = p.Speed > .6f ? p.Heading : g.Cam.Yaw, a = Mathf.DegToRad(yaw), run = Mathf.Clamp((p.Speed - 2.6f) / 3.8f, 0, 1); if (p.Speed <= .6f) p.GlobalBasis = new Basis(Vector3.Up, -a);
            Ball.LinearVelocity = new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a)) * Mathf.Lerp(12, 19, run) + Vector3.Up * Mathf.Lerp(2.4f, 3.8f, run); Ball.AngularVelocity = p.GlobalBasis.X * 14; hot = .45f; p.Look.Kick(); Sfx.Boot(.55f + run * .35f);
        }
        /// <summary>Remet le score à zéro et le ballon au centre.</summary>
        public void Restart() { Score.Reset(); Show(); if (Ball != null) Kickoff(); }
        void Kickoff() { busy = still = 0; hot = 0; Place(new P2(0, 0), .3f); }
        /// <summary>Pose le ballon, immobile, en un point du terrain.</summary>
        public void Place(P2 at, float up) { Ball.LinearVelocity = Ball.AngularVelocity = Vector3.Zero; Ball.GlobalTransform = new Transform3D(Basis.Identity, U.V(Pitch.Lot.At(at.X, at.Z), Pitch.Lot.Y + up + Pitch.Ball)); Ball.ResetPhysicsInterpolation(); }

        void Lay(Lot l)
        {
            Pitch = new Pitch(l); Score.Reset(); busy = still = hot = 0; Ball = new RigidBody3D { Name = "Ball", Mass = .43f, CollisionLayer = Layer, CollisionMask = U.World | U.Vehicles, ContinuousCd = true, CanSleep = false, LinearDamp = .28f, AngularDamp = 1.1f, PhysicsMaterialOverride = new PhysicsMaterial { Bounce = .62f, Friction = .7f } };
            Ball.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = Pitch.Ball } }); Ball.AddChild(Skin()); AddChild(Ball); Kickoff();
            // Chiffres du tableau, tournés vers la pelouse et l'entrée.
            var o = World3D.Board(Pitch); var face = new Basis(Vector3.Up, -Mathf.DegToRad(U.Yaw(l.Front)) + Mathf.Pi); Label3D Put(float x, float y, string t, int size, Color c) { var s = new Label3D { Text = t, Font = Hud.Bold, FontSize = size, PixelSize = .01f, Modulate = c, OutlineSize = 0, DoubleSided = false, Shaded = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(s); s.GlobalTransform = new Transform3D(face, U.V(l.At(o.X - x, o.Z + .24f), l.Y - World3D.Plate + o.Y + y)); return s; }
            digits = new[] { Put(-2.7f, -.35f, "0", 190, Tones[0]), Put(2.7f, -.35f, "0", 190, Tones[1]), Put(-2.7f, 1.02f, FootballScore.Names[0], 62, Tones[0]), Put(2.7f, 1.02f, FootballScore.Names[1], 62, Tones[1]), Put(0, -.3f, "-", 150, Colors.White) }; Show();
        }
        void Pack() { foreach (var n in GetChildren()) n.QueueFree(); Ball = null; digits = null; Pitch = null; told = false; Score.Reset(); }
        void Show() { if (digits == null) return; for (int i = 0; i < 2; i++) digits[i].Text = Score[i].ToString(); }
        public override void _Process(double d) { if (celebrate <= 0 || digits == null) return; celebrate -= (float)d; bool on = celebrate <= 0 || (int)(celebrate * 6) % 2 == 0; digits[0].Visible = digits[1].Visible = on; }

        static ArrayMesh skin;
        /// <summary>Ballon blanc à douze taches : les sommets d'un icosaèdre, dessinés point par point sur une sphère.</summary>
        static MeshInstance3D Skin()
        {
            if (skin == null)
            {
                float f = (1 + Mathf.Sqrt(5)) / 2; var spots = new System.Collections.Generic.List<Vector3>(); foreach (int a in new[] { -1, 1 }) foreach (float b in new[] { -f, f }) { spots.Add(new Vector3(0, a, b).Normalized()); spots.Add(new Vector3(a, b, 0).Normalized()); spots.Add(new Vector3(b, 0, a).Normalized()); }
                var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); const int U0 = 48, V0 = 28; for (int i = 0; i <= V0; i++) for (int j = 0; j <= U0; j++) { float v = i * Mathf.Pi / V0, u = j * Mathf.Tau / U0; var n = new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u)); float best = -1; foreach (var s in spots) best = Mathf.Max(best, s.Dot(n)); st.SetColor(new Color(.95f, .95f, .93f).Lerp(new Color(.06f, .07f, .08f), Mathf.SmoothStep(.925f, .945f, best))); st.SetNormal(n); st.AddVertex(n * Pitch.Ball); }
                for (int i = 0; i < V0; i++) for (int j = 0; j < U0; j++) { int a = i * (U0 + 1) + j, b = a + U0 + 1; foreach (int x in new[] { a, a + 1, b, a + 1, b + 1, b }) st.AddIndex(x); } st.SetMaterial(new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = .45f }); skin = st.Commit();
            }
            return new MeshInstance3D { Mesh = skin, VisibilityRangeEnd = 120 };
        }
    }

    public static partial class Sfx
    {
        static AudioStreamWav boot, crowd;
        /// <summary>Coup de pied dans un ballon.</summary>
        public static void Boot(float v) => Play(boot ??= Make(.16f, false, t => Mathf.Sin(Mathf.Tau * (150 - 380 * t) * t) * Mathf.Exp(-t * 32) * .9f + Hiss(t, 6000) * Mathf.Exp(-t * 130) * .4f), v);
        /// <summary>Clameur après un but.</summary>
        public static AudioStreamWav Crowd { get { if (crowd != null) return crowd; float y = 0, z = 0; return crowd = Make(2.4f, false, t => { y += (Hiss(t, 11000) - y) * .22f; z += (y - z) * .03f; return (y - z) * 1.1f * Mathf.Min(1, t * 6) * Mathf.Exp(-t * 1.3f) * (.8f + .2f * Mathf.Sin(t * 23)); }); } }
    }

    /// <summary>Score en haut de l'écran tant qu'on est sur la pelouse.</summary>
    public sealed partial class FootballView : HudView
    {
        protected override string State(float dt)
        {
            var f = G.Kickabout; Visible = f is { Playing: true }; if (!Visible) return ""; float top = G.Duty != null || G.Runner.Active != null ? 246 : 34; if (Position.Y != top) Position = new Vector2(Position.X, top); /* sous l'objectif en cours */ return f.Score.ToString() + Size.X;
        }
        protected override void Paint()
        {
            var s = G.Kickabout?.Score; if (s == null) return; float w = Size.X, c = w / 2; DrawStyleBox(Ui.Card, new Rect2(0, 0, w, 84)); foreach (int i in new[] { 0, 1 }) { int e = i == 0 ? -1 : 1; var k = Kickabout.Tones[i]; Ui.Write(Ui.Bold, new Vector2(i == 0 ? 26 : c + 70, 54), FootballScore.Names[i], 34, k, i == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right, c - 96); Ui.Write(Ui.Bold, new Vector2(c + e * 40 - 40, 61), s[i].ToString(), 56, Hud.Ink, HorizontalAlignment.Center, 80); } Ui.Write(Ui.Bold, new Vector2(c - 20, 56), "-", 44, Ui.Dim, HorizontalAlignment.Center, 40);
        }
    }
}
