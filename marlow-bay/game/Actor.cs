using System;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Figurant : quelqu'un qui n'a pas de vie suivie par Society (conducteur de passage, passager) ou qui l'a quittée le temps d'une scène.
    /// Il descend de voiture, tombe, se relève, proteste ou s'enfuit, puis disparaît une fois loin des regards.
    /// </summary>
    public sealed partial class Actor : Node3D
    {
        enum Mode { Wait, Out, Lying, Rising, Flee, Protest, Call, Guard, Stay }
        public Human Look; public Citizen Who; public bool Law, Brave; Game g; Mode mode; float t, age, clear; Vector3 from, to, danger; float yaw0, yaw1, seatY; bool thrown, wall; float probe, gone; Label3D bubble; float sayT; int seed; Vehicle ride; int side; Vector3 seat, land;
        public P2 Pos => U.P(GlobalPosition); public bool Down => mode is Mode.Lying or Mode.Rising || mode == Mode.Out && thrown && t > Haul + .3f; public bool Fled => mode == Mode.Flee; public bool Landed => mode is not (Mode.Wait or Mode.Out); public bool Finished;
        // ---- Blessures -----------------------------------------------------------------------
        public float Life = 60; public bool Guard, Hostile; public bool Upright => mode is not (Mode.Wait or Mode.Out or Mode.Lying or Mode.Rising); 
        /// <summary>Touché : vrai s'il tombe.</summary>
        public bool Hit(float dmg) { if (!Upright) return false; Life -= dmg; if (Life > 0) return false; mode = Mode.Lying; t = Who != null ? -8 : -30; age = 0; Look.Act = Look.Force = null; Look.Arm(null); Look.Aiming = false; Look.Pose = Pose.Down; Hostile = false; if (Raider) { Gone = true; t = 0; if (Alien) g.Visitors.Down(); } else Say("Argh!"); Life = 40; return true; }
        public static Actor Create(Game g, int seed, bool law, Citizen who)
        {
            var a = new Actor { g = g, Name = "Actor", seed = seed, Law = law, Who = who, Brave = who != null ? who.Traits.Courage > .62f : seed % 5 < 2 }; g.Population.AddChild(a); a.Look = Human.Create(a); a.Dress(); return a;
        }
        public bool Bather; MeshInstance3D towel; public void Dress() { if (Bather) Look.WearBather(seed); else if (sport) Look.WearTeam(seed, kit, shorts); else if (Who != null) Look.Wear(Who); else if (soldier) Look.WearSoldier(seed); else if (spot?.Star > 0) Look.WearMe(Self.Suit(Self.Clean(null), Self.Costumes.Where(c => c.Group == "Guests").ElementAt(spot.Star - 1))); else if (spot?.Work is { } job && job != Job.Officer) Look.WearJob(seed, job); else if (spot?.Work == Job.Officer) Look.WearRandom(seed, true); else Look.WearRandom(seed, Law); }
        static readonly string[] Shouts = { "Hey! What are you doing?!", "Let go of me!", "Whoa! Hey!", "Get off!" }, Angry = { "That's my car! Come back here!", "I'm calling the constables!", "You won't get far with it!" }, Afraid = { "Take it! Just take it!", "Please don't hurt me!", "Help! Somebody!" };
        public void Say(string s)
        {
            if (bubble == null) AddChild(bubble = new Label3D { Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 44, PixelSize = .0064f, OutlineSize = 8, OutlineModulate = new Color(.03f, .08f, .1f, .9f), Width = 760, AutowrapMode = TextServer.AutowrapMode.WordSmart, VerticalAlignment = VerticalAlignment.Bottom, VisibilityRangeEnd = 18, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = Vector3.Up * 2.05f }); bubble.Text = s; bubble.Visible = true; sayT = 2 + s.Length * .045f;
        }

        // ---- Descendre du véhicule ------------------------------------------------
        /// <summary>
        /// Quitte sa place `at` (repère du véhicule) par le côté `door`. Tiré dehors, il tombe ; sinon il descend seul, après `wait` secondes.
        /// </summary>
        public void Leave(Vehicle v, Vector3 at, int door, bool pulled, float wait = 0)
        {
            ride = v; seat = at; side = door; thrown = pulled; clear = wait; mode = Mode.Wait; t = 0; Look.Pose = Pose.Sit; Look.Force = null; var b = v.Beside(door, .75f); land = new Vector3(b.X, 0, v.HasDoors ? at.Z + .35f : b.Z); Place(0); ResetPhysicsInterpolation();
        }
        void Place(float dt)
        {
            if (!IsInstanceValid(ride)) { mode = Mode.Flee; danger = g.Player.GlobalPosition; return; } var x = ride.GlobalTransform; var o = x * seat; float turn = side < 0 ? 90 : -90, front = U.Yaw(x.Basis); if (mode == Mode.Wait) { GlobalPosition = o; GlobalBasis = new Basis(Vector3.Up, -Mathf.DegToRad(front)); return; }
            if (thrown) { Hurl(x, o, front, turn); return; } float len = .95f, k = Mathf.Clamp(t / len, 0, 1), out1 = Mathf.SmoothStep(0, 1, Mathf.Clamp(k * 1.25f, 0, 1)); var d = x * land; float gy = U.GroundY(U.P(d), o.Y + 1.2f); d.Y = gy; var p = o.Lerp(d, out1); float up = Mathf.SmoothStep(.1f, 1, k), low = o.Y + (Look.Force == "standup" ? .38f : 0); p.Y = Mathf.Lerp(low, gy, up); GlobalPosition = p; GlobalBasis = new Basis(Vector3.Up, -Mathf.DegToRad(front - turn * Mathf.SmoothStep(0, .7f, k)));
            if (k < 1) return; danger = g.Player.GlobalPosition; Drop(); mode = Mode.Flee; t = 0; Look.Force = null; Look.Pose = Pose.Move; Say(Pick(Afraid)); if (Brave) mode = Mode.Protest;
        }
        const float Haul = .72f, Fall = .75f;
        /// <summary>Tiré debout hors de la voiture, puis repoussé : il fait volte-face et tombe en arrière.</summary>
        void Hurl(Transform3D x, Vector3 o, float front, float turn)
        {
            float w = ride.Spec.Width * .5f; Vector3 a = x * new Vector3(side * (w + .5f), 0, seat.Z - .05f), b = x * new Vector3(side * (w + 1.75f), 0, seat.Z - .75f); a.Y = U.GroundY(U.P(a), o.Y + 1.2f); b.Y = U.GroundY(U.P(b), o.Y + 1.2f); if (t < Haul)
            {
                float k = t / Haul; var p = o.Lerp(a, Mathf.SmoothStep(0, 1, k)); p.Y = Mathf.Lerp(o.Y + .38f * Mathf.Min(1, k * 4), a.Y, Mathf.SmoothStep(.15f, 1, k)); GlobalPosition = p; GlobalBasis = new Basis(Vector3.Up, -Mathf.DegToRad(front - turn * Mathf.SmoothStep(0, .8f, k))); return;
            }
            float q = Mathf.Clamp((t - Haul) / Fall, 0, 1); if (Look.Force == "standup") { Look.Play("stagger", 1, .14f); Say(Pick(Shouts)); } GlobalPosition = a.Lerp(b, 1 - (1 - q) * (1 - q)); GlobalBasis = new Basis(Vector3.Up, -Mathf.DegToRad(front - turn - turn * 2 * Mathf.SmoothStep(0, .4f, q))); if (q >= 1) { danger = g.Player.GlobalPosition; mode = Mode.Lying; t = 0; Look.Pose = Pose.Down; Sfx.Thud(GlobalPosition, .8f); }
        }
        string Pick(string[] l) => l[(seed + (int)(age * 3)) % l.Length];
        /// <summary>Un habitant suivi par Society reprend sa vie à l'endroit où il se trouve.</summary>
        void Drop() { if (Who == null) return; var c = Who; Who = null; g.Population.Resume(c, GlobalTransform, danger, 0); Finished = true; }
        public void Scare(Vector3 at, float time) { if (mode is Mode.Protest or Mode.Call or Mode.Stay) { Look.Act = null; Look.Watch = null; Look.Pose = Pose.Move; towel?.QueueFree(); towel = null; age = 0; mode = Mode.Flee; t = 0; danger = at; Say(Pick(Afraid)); } }
        public void Tick(float dt)
        {
            if (Finished) return; if (Look.Limp) { Look.Tumble(this, dt); t = age = 0; if (P2.Distance(Pos, g.Player.Pos) > 160) Finished = true; return; } age += dt; t += dt; if (sayT > 0 && (sayT -= dt) <= 0) bubble.Visible = false; Look.Speaking = sayT > .4f; Look.Speed = 0;
            switch (mode)
            {
                case Mode.Wait: Place(dt); if (t < clear) break; mode = Mode.Out; t = 0; Look.Pose = Pose.Move; if (thrown) Look.Play("standup", 1.5f, .16f); else Look.Play("standup", 1.25f, .18f); break;
                case Mode.Out: Place(dt); break;
                case Mode.Lying when Gone: if (t > (Alien ? 2.4f : 9)) { if (Alien) g.Fx.Puff(GlobalPosition + Vector3.Up * .3f, Vector3.Up, new Color(.4f, 1, .6f)); Finished = true; } break; case Mode.Lying: if (t > 1.1f + seed % 5 * .2f) { mode = Mode.Rising; t = 0; Look.Pose = Pose.Move; Look.Play("getup", 1, .3f); } break;
                case Mode.Rising: if (Look.Force == null) Look.Play("getup", 1, .3f); if (t > 1.5f) { Look.Force = null; danger = g.Player.GlobalPosition; if (Who != null) { Drop(); return; } if (Raider) { mode = Mode.Guard; Look.Arm(chief ? "rifle" : Alien ? "smg" : arm.Id); return; } if (soldier) { mode = Mode.Guard; Life = 90; Look.Arm("rifle"); return; } mode = Brave ? Mode.Protest : Mode.Flee; t = 0; Say(Pick(crashed ? Dazed3 : Brave ? Angry : Afraid)); } break;
                case Mode.Protest: Look.Act = "no"; Look.Watch = g.Player.GlobalPosition + Vector3.Up; Face(g.Player.GlobalPosition - GlobalPosition, dt); if (t > 3.5f) { Look.Act = null; mode = Mode.Call; t = 0; Say(crashed ? "Hello? There's been a crash, send somebody!" : "Constables? Someone just stole a car!"); } break;
                case Mode.Call: Look.Pose = Pose.Phone; if (t > 5) { mode = Mode.Flee; t = 3; Look.Pose = Pose.Move; } break;
                case Mode.Flee: Run(dt); break;
                case Mode.Guard: if (Raider) Raid(dt); else Watch(dt); break; case Mode.Stay: Stay(dt); break;
            }
            float far = P2.Distance(Pos, g.Player.Pos); if (!soldier && !Raider && Landed && mode != Mode.Stay && (far > 95 || age > 14 && far > 45)) Finished = true;
        }
        void Face(Vector3 d, float dt) { d.Y = 0; if (d.LengthSquared() > .001f) GlobalBasis = GlobalBasis.Orthonormalized().Slerp(new Basis(Vector3.Up, -Mathf.DegToRad(U.Yaw(U.P(d)))), Mathf.Min(1, dt * 7)).Orthonormalized(); }
        void Run(float dt)
        {
            var dir = GlobalPosition - danger; dir.Y = 0; dir = dir.LengthSquared() < .01f ? -GlobalBasis.Z : dir.Normalized(); if ((probe -= dt) <= 0) { probe = .2f; var e = GlobalPosition + Vector3.Up; wall = U.Ray(this, e, e + dir * 2, U.World | U.Vehicles, out _); } if (wall) dir = dir.Rotated(Vector3.Up, seed % 2 == 0 ? 1.35f : -1.35f); float v = t < 9 ? 4.9f : 1.6f; var p = GlobalPosition + dir * v * dt; float gy = U.GroundY(p); if (gy < Map.WaterLevel(U.P(p)) - .5f) { danger = p + dir * 5; return; } p.Y = Mathf.Lerp(GlobalPosition.Y, gy, Mathf.Min(1, dt * 12)); GlobalPosition = p; Face(dir, dt); Look.Pose = Pose.Move; Look.Speed = v;
        }
    }
}
