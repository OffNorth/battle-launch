using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Un habitant qui accompagne le joueur : il le suit à pied, monte à une place libre, descend avec lui et tombe avec la moto.</summary>
    public sealed partial class Mate : Node3D
    {
        public Citizen Who; public Human Look; public Vehicle Car; /// <summary>Place occupée ou visée (0 : à droite du conducteur ou derrière le pilote).</summary>
        public int Seat = -1; public float Board, Idle, Down; public bool Called; public Vector3 From; Label3D bubble; float sayT;
        public bool Aboard => Car != null && Board >= 1; public P2 Pos => U.P(GlobalPosition);
        public void Say(string s)
        {
            if (bubble == null) AddChild(bubble = new Label3D { Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 44, PixelSize = .0064f, OutlineSize = 8, OutlineModulate = new Color(.03f, .08f, .1f, .9f), Width = 760, AutowrapMode = TextServer.AutowrapMode.WordSmart, VerticalAlignment = VerticalAlignment.Bottom, VisibilityRangeEnd = 18, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = Vector3.Up * 2.05f }); bubble.Text = s; bubble.Visible = true; sayT = 2 + s.Length * .045f;
        }
        public void Hush(float dt) { if (sayT > 0 && (sayT -= dt) <= 0) bubble.Visible = false; Look.Speaking = sayT > .4f; }
    }

    /// <summary>Les passagers du joueur : autant que le véhicule a de places (un derrière sur une moto, un en sportive, trois en berline ou en 4x4).</summary>
    public sealed class Mates
    {
        public const int Max = 3; readonly Game g; public readonly List<Mate> All = new(); public Mates(Game game) { g = game; }
        static bool Ok(Vehicle v) => v != null && GodotObject.IsInstanceValid(v) && !v.IsQueuedForDeletion(); public static readonly People.Hold Waist = new() { L = new Vector3(-.17f, 1.02f, -.36f), R = new Vector3(.17f, 1.02f, -.36f), Lean = .22f };

        /// <summary>Demande à un habitant de venir ; rend sa réponse.</summary>
        public string Ask(Citizen c, out bool yes)
        {
            yes = false; if (g.Online.On) return "Not while your friends are around."; if (All.Count >= Max) return "Looks like you have enough company."; if (g.Society.Clash(c)) return "Get in a car with you? No way."; if (c.Hold != 0) return "I'm waiting for somebody."; if (c.Now == Activity.Work && c.WorksAt(g.Clock.Hour)) return "I'm working. Ask me later."; if (c.Injury > .4f) return "Not today, I'm hurt.";
            if (c.OpinionOf(Citizen.PlayerId) < .05f && c.Traits.Outgoing < .4f && c.Traits.Courage < .6f) return "I hardly know you. Maybe some other time."; yes = true; return c.Traits.Outgoing > .5f ? "Sure! Where are we going?" : "All right, why not.";
        }
        public Mate Join(Citizen c)
        {
            var at = g.Population.Take(c); var m = new Mate { Who = c, Name = "Mate" }; g.Population.AddChild(m); m.GlobalTransform = at; m.ResetPhysicsInterpolation(); m.Look = Human.Create(m); m.Look.Wear(c); c.Embodied = true; c.Hold = 2; All.Add(m); return m;
        }
        /// <summary>Il reprend sa vie là où il se trouve.</summary>
        public void Part(Mate m, bool near = true)
        {
            All.Remove(m); m.Look.Firm(); var c = m.Who; c.Hold = 0; c.Embodied = false; var at = m.GlobalTransform.Orthonormalized(); g.Society.Stroll(c, m.Pos); if (near) g.Population.Give(c, at); m.QueueFree();
        }
        public void PartAll() { for (int i = All.Count - 1; i >= 0; i--) Part(All[i], false); }
        public Mate Near() { if (g.Player.Aboard != null) return null; foreach (var m in All) if (m.Car == null && m.Down <= 0 && !m.Look.Limp && m.GlobalPosition.DistanceTo(g.Player.GlobalPosition) < 2) return m; return null; }
        /// <summary>Prend l'ascenseur avec le joueur.</summary>
        public void Lift(Vector3 to) { int n = 0; foreach (var m in All) if (m.Car == null && P2.Distance(m.Pos, U.P(to)) < 60) { m.GlobalPosition = to + new Vector3(.9f * (n % 2 == 0 ? 1 : -1), 0, .4f * n++); m.ResetPhysicsInterpolation(); } }
        /// <summary>La moto est tombée : ceux qui étaient dessus partent avec le pilote.</summary>
        public void Spill(Vehicle v, Vector3 go, Vector3 spin) { foreach (var m in All) if (m.Aboard && m.Car == v) Throw(m, go * .9f + v.GlobalBasis.X * .8f, spin * .8f); }
        void Throw(Mate m, Vector3 go, Vector3 spin) { var v = m.Car; m.Car = null; m.Seat = -1; m.Board = 0; m.Look.Grip = null; m.Look.Settle(.02f); m.Look.Toss(go, spin, Ok(v) ? v : null); m.Look.Pose = Pose.Down; m.Down = 2.6f; m.Say("Aaah!"); g.Society.Hurt(m.Who, .08f, "Fell off a moving vehicle"); }

        int Free(Vehicle v, Mate me) { for (int k = 0; k < v.Guests2; k++) if (!(k == 0 && g.Ferrying) && !All.Exists(o => o != me && o.Car == v && o.Seat == k)) return k; return -1; }
        static int Side(int seat) => seat == 2 ? -1 : 1;

        public void Tick(float dt)
        {
            if (All.Count == 0) return; if (g.Online.On) { PartAll(); return; } var mine = g.Player.Car; int slot = 0; for (int i = All.Count - 1; i >= 0; i--)
            {
                var m = All[i]; var o = m.Look; m.Hush(dt); o.Speed = 0; if (m.Who.Now == Activity.Jailed) { Part(m); continue; }
                if (o.Limp) { o.Tumble(m, dt); continue; }
                if (m.Down > 0) { float was = m.Down; m.Down -= dt; if (was > 1.5f && m.Down <= 1.5f) { o.Pose = Pose.Move; o.Play("getup", 1, .3f); } if (m.Down <= 0) { o.Force = null; o.Pose = Pose.Move; m.Say("That hurt! Warn me next time."); } continue; }
                if (m.Car != null) { Ride(m, mine, dt); continue; }
                if (!g.Player.Flung && P2.Distance(m.Pos, g.Inn.Street) > 90) { g.Hud.Toast(m.Who.First + " went home."); Part(m, false); continue; }
                if (mine != null && !g.Boarding.Active && Ok(mine) && !mine.Wrecked) { Catch(m, mine, dt); continue; } m.Called = false; Follow(m, slot++, dt);
            }
        }
        /// <summary>Marche vers un point en contournant ce qui gêne ; rend la distance qui reste.</summary>
        float Walk(Mate m, Vector3 goal, float speed, float dt)
        {
            var dir = goal - m.GlobalPosition; dir.Y = 0; float d = dir.Length(); if (d < .3f) return d; dir /= d; var e = m.GlobalPosition + Vector3.Up; if (d > 1.2f && U.Ray(m, e, e + dir * 1.4f, U.World | U.Vehicles, out _)) { var l = dir.Rotated(Vector3.Up, 1.25f); dir = U.Ray(m, e, e + l * 1.4f, U.World | U.Vehicles, out _) ? dir.Rotated(Vector3.Up, -1.25f) : l; }
            float s = Mathf.Min(speed, d / dt); var p = m.GlobalPosition + dir * s * dt; float gy = U.GroundY(p); if (gy < Map.WaterLevel(U.P(p)) - .5f) return d; p.Y = Mathf.Abs(gy - p.Y) > 3 ? gy : Mathf.Lerp(p.Y, gy, Mathf.Min(1, dt * 12)); m.GlobalPosition = p; Face(m, dir, dt); m.Look.Pose = Pose.Move; m.Look.Speed = s; return d;
        }
        static void Face(Mate m, Vector3 d, float dt) { d.Y = 0; if (d.LengthSquared() > .001f) m.GlobalBasis = m.GlobalBasis.Orthonormalized().Slerp(new Basis(Vector3.Up, -Mathf.DegToRad(U.Yaw(U.P(d)))), Mathf.Min(1, dt * 7)).Orthonormalized(); }
        void Follow(Mate m, int slot, float dt)
        {
            m.Look.Grip = null; m.Look.Pose = Pose.Move; var at = g.Inn.Active ? U.V(g.Inn.Street, m.GlobalPosition.Y) : g.Player.GlobalPosition; if (!g.Inn.Active && Mathf.Abs(at.Y - m.GlobalPosition.Y) > 5) return; var back = g.Player.GlobalBasis.Z; var side = g.Player.GlobalBasis.X * ((slot % 2 == 0 ? 1 : -1) * (.9f + slot * .3f)); var goal = g.Inn.Active ? at + new Vector3(slot - 1, 0, 1) : at + back * 1.5f + side; float far = m.GlobalPosition.DistanceTo(at);
            m.Look.Watch = far < 6 ? at + Vector3.Up * 1.6f : null; if (far > 3.2f || m.Idle < .5f && m.GlobalPosition.DistanceTo(goal) > .6f && far > 1.3f) { m.Idle = far > 3.2f ? 0 : m.Idle + dt * .2f; Walk(m, goal, far > 12 ? 6.8f : far > 5 ? 5 : 2.6f, dt); } else { m.Idle += dt; Face(m, at - m.GlobalPosition, dt); }
        }
        /// <summary>Le joueur est au volant : rejoint la portière d'une place libre.</summary>
        void Catch(Mate m, Vehicle v, float dt)
        {
            int k = Free(v, m); if (k < 0) { if (!m.Called) { m.Called = true; m.Say("There's no seat left for me!"); } return; } float d = m.GlobalPosition.DistanceTo(v.GlobalPosition); if (v.Speed > 3) { if (!m.Called && d < 25) { m.Called = true; m.Say("Hey, wait for me!"); } if (d < 40) Walk(m, v.GlobalPosition, 6.4f, dt); return; }
            var door = v.GlobalTransform * Step(v, k); if (d > 60) return; if (Walk(m, door, 5.4f, dt) > .75f && !Population.Touches(v, m.Pos, .55f)) { m.Idle += dt; if (m.Idle < 7) return; } m.Idle = 0; m.Car = v; m.Seat = k; m.Board = 0; m.From = m.GlobalPosition; m.Look.Watch = null; v.Swing(Side(k), 1);
        }
        /// <summary>Où l'on se tient pour monter ou descendre, dans le repère du véhicule.</summary>
        static Vector3 Step(Vehicle v, int k) { var b = v.Beside(Side(k), .6f); if (k > 0 && !v.IsBike) b.Z += .9f; return new Vector3(b.X, 0, b.Z); }
        void Ride(Mate m, Vehicle mine, float dt)
        {
            var v = m.Car; var o = m.Look; if (!Ok(v)) { m.Car = null; m.Seat = -1; return; } var seat = v.Place(m.Seat); if (m.Board < 1)
            {
                m.Board = Mathf.Min(1, m.Board + dt / .6f); float k = Mathf.SmoothStep(0, 1, m.Board); m.GlobalTransform = new Transform3D(new Basis(m.GlobalBasis.GetRotationQuaternion().Slerp(seat.Basis.GetRotationQuaternion(), Mathf.Min(1, dt * 8))), m.From.Lerp(seat.Origin, k) + Vector3.Up * Mathf.Sin(k * Mathf.Pi) * .2f); if (m.Board >= 1) { v.Swing(Side(m.Seat), 0); o.Settle(.05f); } else return;
            }
            m.GlobalTransform = seat; o.Pose = Pose.Sit; o.Grip = v.IsBike ? Waist : null; o.Watch = null; if (v.Charred) { Throw(m, Vector3.Up * 5 + v.GlobalBasis.X * Side(m.Seat) * 5, Vector3.One * 3); return; }
            if (mine == v || v.Speed > 1.4f || g.Boarding.Active && g.Boarding.Car == v) { m.Idle = 0; return; } if ((m.Idle += dt) < .25f) return;
            // Le joueur est descendu : on descend aussi.
            v.Swing(Side(m.Seat), 1); var at = v.GlobalTransform * Step(v, m.Seat); at.Y = U.GroundY(U.P(at), v.GlobalPosition.Y + 1.2f); int s = Side(m.Seat); m.Car = null; m.Seat = -1; m.Board = 0; m.Idle = 0; o.Grip = null; o.Pose = Pose.Move; m.GlobalTransform = new Transform3D(new Basis(Vector3.Up, -Mathf.DegToRad(U.Yaw(v.GlobalBasis) + s * 90)), at); m.ResetPhysicsInterpolation(); o.Play("standup", 1.6f, .12f); var free = m.GetTree().CreateTimer(.55); free.Timeout += () => { if (GodotObject.IsInstanceValid(m)) o.Force = null; if (Ok(v)) v.Swing(s, 0); };
        }
    }

    public sealed partial class Vehicle
    {
        /// <summary>Temps pendant lequel le véhicule abandonné en marche roule encore librement ; une moto se couche au bout d'une seconde.</summary>
        public float Coast;
        void Roll3(float dt) { if (Coast <= 0) return; if (PlayerDriven || Rail != null || Manned || Remote != null) { Coast = 0; return; } Coast -= dt; if (Bike && Coast < 5 && Speed > 1) { Coast = 0; Remember3(); Tip(GlobalBasis.X * (Id % 2 == 0 ? 1 : -1), 4); } else if (Coast <= 0) BrakeInput = .3f; }
    }

    public sealed partial class Game
    {
        public Mates Mates; public bool Ferrying => ferry != null && passenger != null;
        /// <summary>Vitesse à partir de laquelle on ne descend plus : on saute.</summary>
        public const float Leap = 6;
        /// <summary>Saute du véhicule lancé : il continue seul, le corps roule au sol puis se relève.</summary>
        public bool JumpOut()
        {
            var v = Player.Car; if (v == null || v.IsAir || v.IsBoat || Player.Flung || Race.Hold || Duty is { Hold: true }) return false; var seat = v.Seat.GlobalTransform.Orthonormalized(); var b = v.GlobalBasis; float wide = v.Spec.Width * .5f + .55f; int side = 0; foreach (int s in v.Seat.Position.X > .05f ? new[] { 1, -1 } : new[] { -1, 1 }) { var mid = v.GlobalPosition + Vector3.Up * .9f; if (!U.Ray(v, mid, mid + b.X * s * (wide + .7f), U.World, out _)) { side = s; break; } } if (side == 0) { Hud.Toast("No room to jump here."); return false; }
            float fast = v.Speed; var was = v.LinearVelocity; Boarding.Clear(); Cam.Interior = false; v.Swing(side, 1); Player.Exit(false); v.BrakeInput = 0; v.Coast = 6; var at = seat.Origin; at += b.X * (side * wide - (at - v.GlobalPosition).Dot(b.X)) + Vector3.Up * .12f; Player.GlobalTransform = new Transform3D(seat.Basis, at); Player.ResetPhysicsInterpolation();
            var go = was * .86f + b.X * side * 2.6f + Vector3.Up * 1.5f; Player.Hurl(v, go, Vector3.Up.Cross(go) * .14f + b.Z * -side * 2.4f); if (fast > 9) Player.Hurt(Mathf.Min(38, (fast - 9) * 1.3f)); Input.Clear(); Sfx.Thud(at, .7f); return true;
        }
    }
}
