using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Chocs entre véhicules. Une voiture de la circulation ou garée est figée : la heurter reviendrait à heurter un mur. Elle est donc rendue à la
    /// physique juste avant le contact, et chacun repart selon sa masse, sa vitesse et l'endroit touché. Une moto se couche et perd son pilote.
    /// </summary>
    public sealed partial class Vehicle
    {
        /// <summary>Vitesse vraie, quel que soit ce qui le fait avancer.</summary>
        public Vector3 Moving => Rail != null ? -GlobalBasis.Z * railSpeed : Remote != null ? pace : Freeze ? Vector3.Zero : LinearVelocity;
        /// <summary>Secoué par un choc : pneus qui ripent et aides coupées, le temps que l'élan reçu s'exprime.</summary>
        float dazed, righting, soft3, heavy; Transform3D lying; readonly Vector3[] past = new Vector3[3]; int step; Vehicle ghost; float ghostT;
        /// <summary>Moto couchée sur le flanc.</summary>
        public bool Fallen { get; private set; } public bool Righting => righting > 0; public float Dazed => dazed;
        const float Look1 = 2.5f;

        /// <summary>Vont-ils se toucher dans les prochains pas ? Rectangles orientés, à plat.</summary>
        public static bool Meets(Vehicle a, Vehicle b, float ahead)
        {
            if (Mathf.Abs(a.High - b.High) > 2.2f) return false; Vector3 va = a.Moving, vb = b.Moving; var rel = U.P(va - vb); var d = b.Spot - a.Spot; float reach = (a.Spec.Length + b.Spec.Length) * .5f + .4f + rel.Length * ahead; if (d.X * d.X + d.Z * d.Z > reach * reach) return false; if (d.X * rel.X + d.Z * rel.Z <= 0) return false;
            bool Hit(float t) { var c = d - rel * t; foreach (var ax in new[] { a.Nose, new P2(a.Nose.Z, -a.Nose.X), b.Nose, new P2(b.Nose.Z, -b.Nose.X) }) { float R(Vehicle v) => Mathf.Abs(v.Nose.X * ax.X + v.Nose.Z * ax.Z) * v.Spec.Length * .485f + Mathf.Abs(v.Nose.Z * ax.X - v.Nose.X * ax.Z) * v.Spec.Width * .5f; if (Mathf.Abs(c.X * ax.X + c.Z * ax.Z) > R(a) + R(b) + .03f) return false; } return true; }
            return Hit(ahead) || Hit(ahead * .5f);
        }
        /// <summary>Un véhicule lancé arrive sur lui : il redevient un objet qui pèse son poids.</summary>
        /// <summary>Poids lourd percuté : il cède plus que son poids ne le voudrait, le temps du choc. Buter net contre un camion n'amuse personne.</summary>
        void Soften(float by) { if (Mass <= by * 1.5f || soft3 > 0) return; heavy = Mass; soft3 = .3f; Weigh(by * 1.5f); }
        void Weigh(float m) { Inertia *= m / Mass; Mass = m; }
        public void Yield3(Vehicle by)
        {
            if (Freeze && Remote == null && !IsAir) Soften(by.Mass); if (!Freeze || Remote != null || IsAir) return; if (Rail != null) { Knock(); BrakeInput = .35f; } else { Loose(true); if (!PlayerDriven && !Manned && BrakeInput > .3f) BrakeInput = .3f; }
        }
        /// <summary>Libère à temps ce que les véhicules lancés s'apprêtent à percuter.</summary>
        public static void Brace(List<Vehicle> near, float dt)
        {
            for (int i = 0; i < near.Count; i++) { var v = near[i]; if (v.Freeze && v.Remote == null || v.IsAir || v.Brisk < 2.5f && !v.PlayerDriven) continue; for (int k = 0; k < near.Count; k++) { var o = near[k]; if (o == v || !o.Freeze || o.Remote != null || o.IsAir || o.Rail == null && v.Brisk < 2.5f) continue; if (Meets(v, o, dt * Look1)) o.Yield3(v); } }
        }

        void Remember3() { past[step++ % 3] = LinearVelocity; }
        /// <summary>Vitesse d'avant le choc.</summary>
        Vector3 Earlier => step < 3 ? LinearVelocity : past[step % 3];

        /// <summary>Choc avec le véhicule d'un autre joueur, figé ici : le partage selon les masses est fait à la main. Chez lui, le même calcul donne l'autre moitié.</summary>
        void Share(PhysicsDirectBodyState3D s, Vehicle o, Vector3 n)
        {
            n.Y = 0; if (n.LengthSquared() < .1f) return; n = n.Normalized(); float close = (before - o.pace).Dot(n); if (close > -1.5f) return; float part = o.Mass / (Mass + o.Mass), want = before.Dot(n) - 1.12f * part * close, have = s.LinearVelocity.Dot(n); s.LinearVelocity += n * (want - have); if (ghost != null) Unghost(); ghost = o; ghostT = .22f; AddCollisionExceptionWith(o);
        }
        void Unghost() { if (ghost != null && IsInstanceValid(ghost)) RemoveCollisionExceptionWith(ghost); ghost = null; }

        /// <summary>Suites d'un choc, une fois la tôle froissée.</summary>
        void Aftermath(Vehicle o, Vector3 at, Vector3 n, float hit)
        {
            if (Remote != null || IsAir || IsBoat || hit < 3) return; if (o != null) dazed = Mathf.Max(dazed, PlayerDriven ? Mathf.Min(.4f, hit * .025f) : Mathf.Clamp(hit * .09f, .3f, 1.4f)); if (!Bike || Fallen) return;
            bool wall = o == null; float hold = PlayerDriven ? wall ? 10 : 7 : wall ? 8 : 4.5f; if (hit < hold) return; Tip(n, hit, o);
        }
        /// <summary>Couche la moto et envoie son pilote. `n` : direction du coup reçu.</summary>
        public void Tip(Vector3 n, float hit, Vehicle by = null)
        {
            if (!Bike || Fallen || Remote != null) return; if (Freeze) { Knock(); Loose(true); } var was = Earlier; Fallen = true; righting = 0; Throttle = Steer = 0; BrakeInput = 0; Handbrake = false; idle = 0; PhysicsMaterialOverride.Friction = .55f; n.Y = 0; n = n.LengthSquared() < .01f ? GlobalBasis.X : n.Normalized(); float side = n.Dot(GlobalBasis.X); if (Mathf.Abs(side) < .15f) side = Id % 2 == 0 ? .5f : -.5f;
            AngularVelocity += -GlobalBasis.Z * Mathf.Sign(side) * Mathf.Clamp(2.4f + hit * .16f, 2.4f, 6) + Vector3.Up * Mathf.Clamp(-n.Dot(GlobalBasis.Z), -1, 1) * Mathf.Sign(side) * hit * .1f; LinearVelocity += Vector3.Up * Mathf.Min(2.2f, hit * .1f);
            // Le pilote garde l'élan qu'il avait ; heurté par une voiture, il prend une bonne part du sien.
            var go = by != null ? was.Lerp(by.Remote != null ? by.pace : by.Earlier, by.Mass / (by.Mass + 420)) : was; go = go.LimitLength(38) + Vector3.Up * Mathf.Clamp(1.2f + hit * .13f, 1.2f, 4.6f); var spin = Vector3.Up.Cross(go) * .16f; spin = spin.LimitLength(5) + Vector3.Up * (Id % 3 - 1) * 1.6f; var g = Game.I; if (g == null) return; g.Mates.Spill(this, go, spin);
            if (PlayerDriven) { g.Unseat(this, go, spin, hit); return; } if (Manned) Spill(g, go, spin);
        }
        /// <summary>Le pilote devient un figurant projeté ; un habitant connu reprendra sa vie après s'être relevé.</summary>
        void Spill(Game g, Vector3 go, Vector3 spin)
        {
            int who = Mathf.Max(0, crew); var c = Driver; Driver = null; var seat = Seat.GlobalTransform.Orthonormalized(); Crew(-1); if (c != null) { c.Embodied = true; g.Society.Hurt(c, .4f, "Was knocked off a motorbike"); } var a = g.Population.Cast(Actor.Create(g, who, false, c)); a.Throw(this, seat, go, spin);
        }
        /// <summary>Relève la moto : on la prend par le guidon et on la redresse.</summary>
        public void Raise() { if (!Fallen || righting > 0) return; lying = GlobalTransform; Loose(false); righting = .55f; }
        void Stand3()
        {
            Fallen = false; righting = 0; PhysicsMaterialOverride.Friction = .2f;
        }
        /// <summary>Bas de la moto couchée : sol plat sous elle, cap gardé.</summary>
        Transform3D Upright3() { float yaw = U.Yaw(U.P(-lying.Basis.Z)); var p = lying.Origin + lying.Basis.Y * .3f; p.Y = U.GroundY(p) + .02f; return new Transform3D(U.Lay(U.P(p), yaw, Spec.Length * .31f, .2f, p.Y), p); }
        void Recover3(float dt)
        {
            Remember3(); if (dazed > 0) dazed -= dt; if (soft3 > 0 && (soft3 -= dt) <= 0) Weigh(heavy); if (ghostT > 0 && (ghostT -= dt) <= 0) Unghost(); if (righting <= 0) return; righting -= dt; float k = Mathf.SmoothStep(0, 1, 1 - Mathf.Max(0, righting) / .55f); var to = Upright3(); GlobalTransform = new Transform3D(lying.Basis.Orthonormalized().Slerp(to.Basis.Orthonormalized(), k).Orthonormalized(), lying.Origin.Lerp(to.Origin, k)); if (righting <= 0) { bool drive = PlayerDriven; Stand3(); if (drive) Loose(true); }
        }
        /// <summary>Moto à terre : elle glisse sur son flanc, tourne et s'arrête. Le sol est aussi connu par calcul, au cas où le décor n'en aurait pas.</summary>
        void Skid3(PhysicsDirectBodyState3D s, float dt)
        {
            for (int i = 0; i < 4; i++) { compress[i] = 0; slide[i] = 0; } grounded = 0; acrossG = alongG = 0; var t = s.Transform; float g = U.GroundY(t.Origin), low = t.Origin.Y - g; var v = s.LinearVelocity; bool down = low < Spec.Width * .5f + .25f; if (down) { float f = new Vector2(v.X, v.Z).Length(); if (f > .01f) { float cut = Mathf.Min(f, 3.2f * dt); s.LinearVelocity -= new Vector3(v.X, 0, v.Z) / f * cut; } s.AngularVelocity *= Mathf.Exp(-(Mathf.Abs(t.Basis.Y.Y) < .45f ? 2.2f : .4f) * dt); }
            if (low < Spec.Width * .5f + .6f && Mathf.Abs(t.Basis.Y.Y) > .5f)
            {   // Sans béquille ni pilote, elle ne tient pas en équilibre : elle finit de verser du côté où elle penche.
                float roll = s.AngularVelocity.Dot(t.Basis.Z), way = Mathf.Abs(t.Basis.X.Y) > .04f ? Mathf.Sign(t.Basis.X.Y) * Mathf.Sign(t.Basis.Y.Y) : Mathf.Abs(roll) > .3f ? Mathf.Sign(roll) : Id % 2 == 0 ? 1 : -1; if (roll * way < 3.2f) Twist(s, t.Basis.Z * way * 48);
            }
            if (low < -.6f) { t.Origin.Y = g + .2f; s.Transform = t; s.LinearVelocity = new Vector3(v.X, 0, v.Z); } if (t.Origin.Y < Map.WaterLevel(U.P(t.Origin)) - .8f) { Damage(dt * 25); s.ApplyCentralForce(-v * 1.5f * Mass); } idle = s.LinearVelocity.Length() < .15f && s.AngularVelocity.Length() < .2f ? idle + dt : 0;
        }
    }

    public sealed partial class Actor
    {
        bool crashed; static readonly string[] Dazed3 = { "Ow... watch the road!", "My bike! You wrecked my bike!", "Are you out of your mind?!", "I didn't even see you coming..." };
        /// <summary>Éjecté de sa moto.</summary>
        public void Throw(Vehicle v, Transform3D seat, Vector3 speed, Vector3 spin)
        {
            GlobalTransform = seat; ResetPhysicsInterpolation(); crashed = true; Look.Pose = Pose.Sit; Look.Grip = v.Hands; Look.Settle(.1f); mode = Mode.Lying; t = age = 0; Look.Toss(speed, spin, v); Look.Pose = Pose.Down; danger = v.GlobalPosition; Say("Argh!");
        }
    }

    public sealed partial class Body
    {
        /// <summary>Renversé : le corps est emporté par le véhicule, puis retombe.</summary>
        public void Toss(Vector3 speed, Vector3 spin) { if (!Visible || look.Limp || look.Pose is Pose.Bench or Pose.Lie) return; look.Toss(speed, spin); look.Pose = Pose.Down; }
        /// <summary>Heurté par un véhicule : les jambes partent avec le pare-chocs, le buste bascule sur le capot.</summary>
        public void Strike(Vehicle v) { var m = v.Moving; float s = m.Length(); if (s < 3) return; Toss(m * .82f + Vector3.Up * Mathf.Min(3.2f, s * .12f), m.Cross(Vector3.Up) / s * Mathf.Min(6, s * .32f)); }
    }

    public sealed partial class Player
    {
        float risen;
        /// <summary>Projeté d'une moto ou en train de se relever : plus de commandes.</summary>
        public bool Flung { get; private set; }
        public void Hurl(Vehicle from, Vector3 speed, Vector3 spin) { Look.Settle(.02f); Script(true); Flung = true; risen = 0; Look.Toss(speed, spin, from); Look.Pose = Pose.Down; Look.Speed = 0; Look.Watch = null; }
        /// <summary>Fin de la chute, tout de suite.</summary>
        void Steady() { if (!Flung) return; Flung = false; Look.Firm(); Look.Force = null; Look.Pose = Pose.Move; Scripted = false; shape.Disabled = Aboard != null; }
        /// <summary>Vole, roule, reste sonné un instant, puis se relève. Vrai tant que cela dure.</summary>
        bool Reel(float dt)
        {
            if (!Flung) return false; if (Look.Limp) { Look.Tumble(this, dt); risen = 0; return true; } risen += dt; if (Health <= 0) { if (Out) { Flung = false; Scripted = false; shape.Disabled = false; return false; } return true; }
            if (risen < .35f) return true; if (Look.Force == null) { if (risen > 1) { Steady(); Teleport(GlobalPosition + Vector3.Up * .02f); return false; } Look.Pose = Pose.Move; Look.Play("getup", 1.15f, .3f); risen = -1.35f + .35f; return true; } if (risen < .3f) return true; Look.Force = null; Steady(); Teleport(GlobalPosition + Vector3.Up * .02f); return false;
        }
    }

    public sealed partial class Game
    {
        /// <summary>Le joueur est éjecté de sa moto.</summary>
        public void Unseat(Vehicle v, Vector3 speed, Vector3 spin, float hit)
        {
            if (Player.Car != v) return; Boarding.Clear(); Cam.Interior = false; var seat = v.Seat.GlobalTransform.Orthonormalized(); Player.Exit(false); v.BrakeInput = 0; Player.GlobalTransform = seat; Player.ResetPhysicsInterpolation(); Player.Hurl(v, speed, spin); Player.Hurt(2 + hit * .4f); Input.Clear(); Sfx.Thud(seat.Origin, 1);
        }
    }
}
