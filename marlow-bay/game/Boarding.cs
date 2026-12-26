using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Monter dans un véhicule et en descendre, gestes compris. S'il est occupé, le joueur ouvre la portière, sort le conducteur, et les
    /// passagers descendent de leur côté. Pendant la scène, le joueur est déplacé par calcul ; `Finish` conclut tout de suite.
    /// </summary>
    public sealed class Boarding
    {
        readonly Game g; IEnumerator<bool> run; float dt; Vehicle car; bool entering; public Vehicle Car => run != null ? car : null; public bool Active => run != null;
        /// <summary>Nom de l'étape en cours, pour les essais.</summary>
        public string Stage { get; private set; } = "";
        public Boarding(Game g) => this.g = g;
        static bool Ok(Vehicle v) => v != null && GodotObject.IsInstanceValid(v) && !v.IsQueuedForDeletion();
        Player Me => g.Player; Human Look => g.Player.Look;

        public void Enter(Vehicle v, Citizen driver) { Finish(); car = v; entering = true; g.Player.Script(true); run = Getting(driver); }
        public void Leave() { Finish(); car = g.Player.Car; entering = false; run = Leaving(); }
        public void Tick(float d) { if (run == null) return; dt = d; if (!Ok(car) || Me.Health <= 0) { Clear(); return; } if (!run.MoveNext()) Clear(); }
        /// <summary>Conclut la scène sans attendre.</summary>
        public void Finish() { if (run == null) return; var v = car; bool into = entering; Clear(); if (Ok(v)) { v.SlamDoors(); if (into && Me.Car == null) { v.Crew(-1); Me.Enter(v); } else if (!into && Me.Car == v) Me.Exit(); } }
        /// <summary>Abandonne la scène ; le joueur reste où il est.</summary>
        public void Clear() { run = null; Stage = ""; if (Ok(car)) { car.Swing(-1, 0); car.Swing(1, 0); } car = null; Look.Force = null; Look.Hands = null; if (Me.Car == null) Me.Script(false); }

        // ---- Gestes de base ------------------------------------------------------------
        IEnumerable<bool> Wait(float s) { for (float t = 0; t < s; t += dt) yield return true; }
        static Basis Heading(float yaw) => new(Vector3.Up, -Mathf.DegToRad(yaw));
        void Turn(float yaw, float k = 11) => Me.GlobalBasis = Me.GlobalBasis.Orthonormalized().Slerp(Heading(yaw), U.Exp(k, dt)).Orthonormalized();
        /// <summary>Marche jusqu'à un point du véhicule ; contourne la carrosserie si le chemin direct la traverse.</summary>
        IEnumerable<bool> Go(Vector3 local, float limit = 2.6f)
        {
            float t = 0; while (t < limit)
            {
                var x = car.GlobalTransform; var me = x.AffineInverse() * Me.GlobalPosition; var goal = local; float w = car.Spec.Width * .5f + .45f, l = car.Spec.Length * .5f + .5f; if (me.X * local.X < 0 && Mathf.Abs(me.Z) < l - .05f || me.X * local.X < 0 && Mathf.Abs(me.X) >= w - .05f) goal = new Vector3(Mathf.Abs(me.Z) < l - .1f ? Mathf.Sign(me.X) * Mathf.Max(w, Mathf.Abs(me.X)) : Mathf.Sign(local.X) * w, 0, (me.Z < (me.Z * local.Z < 0 ? 0 : local.Z) ? -1 : 1) * l);
                var d = x * goal - Me.GlobalPosition; d.Y = 0; float far = d.Length(); if (goal == local && far < .1f) break; float v = Mathf.Min(4.4f, far / dt); if (far > .01f) d /= far; var p = Me.GlobalPosition + d * v * dt; p.Y = Mathf.Lerp(p.Y, U.GroundY(p), Mathf.Min(1, dt * 14)); Me.GlobalPosition = p; Look.Pose = Pose.Move; Look.Speed = v; if (far > .15f) Turn(U.Yaw(U.P(d)), 13); t += dt; yield return true;
            }
            Look.Speed = 0;
        }
        /// <summary>Peut-on se tenir de ce côté ?</summary>
        bool Free(int side)
        {
            var c = car.GlobalTransform * car.Beside(side) + Vector3.Up * 1.25f; var q = new PhysicsShapeQueryParameters3D { Shape = new CapsuleShape3D { Radius = .25f, Height = 1.5f }, Transform = new Transform3D(Basis.Identity, c), CollisionMask = U.World | U.Vehicles, Exclude = new Godot.Collections.Array<Rid> { car.GetRid() } }; return car.GetWorld3D().DirectSpaceState.IntersectShape(q, 1).Count == 0;
        }
        int Side() { if (car.Spec.Class == VehicleClass.Bus) return 1; var me = car.GlobalTransform.AffineInverse() * Me.GlobalPosition; int near = me.X < 0 ? -1 : 1, want = car.HasDoors ? -1 : near; return Free(want) ? want : Free(-want) ? -want : 0; }
        Vector3 SeatAt => car.Seat.Position;

        // ---- Monter ------------------------------------------------------------------------
        IEnumerator<bool> Getting(Citizen driver)
        {
            car.BrakeInput = 1; car.Throttle = 0; Stage = "approach"; for (float t = 0; t < 1.4f && (car.Speed > .4f || car.Righting); t += dt) yield return true; car.Hush();
            int side = Side(); bool full = car.Manned || driver != null; if (side == 0) { if (full) Evict(driver, 1, false); Me.Script(false); Me.Enter(car); yield break; }
            var stand = car.Beside(side, .5f); if (car.HasDoors) stand.Z = car.Latch(side).Z + .3f; foreach (var _ in Go(stand)) yield return true;
            float front() => U.Yaw(car.GlobalBasis); float inward = side < 0 ? 90 : -90;
            if (car.HasDoors)
            {   // La main la plus proche de la poignée tire la portière.
                Stage = "door"; Grab(car.Latch(side), side < 0 ? -1 : 1); car.Swing(side, 1); for (float t = 0; t < .34f; t += dt) { Turn(front() + inward * .8f); yield return true; }
            }
            if (full)
            {
                Stage = "pull"; bool bus = car.Spec.Class == VehicleClass.Bus; var a = Evict(driver, side, !bus); if (bus) { Look.Hands = null; foreach (var _ in Wait(2.2f)) yield return true; }
                else { for (float t = 0; t < .92f; t += dt) { var c = Me.GlobalTransform.AffineInverse() * (a.GlobalPosition + Vector3.Up * 1.25f); Look.Hands = new People.Hold { L = c + new Vector3(-.16f, .04f, .1f), R = c + new Vector3(.16f, 0, .1f), Lean = .3f }; float s = Mathf.Clamp((t - .3f) / .6f, 0, 1); Turn(front() + inward + (side < 0 ? -1 : 1) * 130 * s, 9); Me.GlobalPosition += (car.GlobalTransform * new Vector3(stand.X, 0, stand.Z + .28f) - Me.GlobalPosition) * new Vector3(1, 0, 1) * Mathf.Min(1, dt * 5); yield return true; } Look.Hands = null; foreach (var _ in Wait(.22f)) yield return true; }
            }
            else Look.Hands = null;
            Stage = "enter"; bool door = car.HasDoors; foreach (var _ in Go(new Vector3(stand.X, 0, door ? SeatAt.Z + .15f : stand.Z), .5f)) yield return true; var from = Me.GlobalPosition; float len = door ? .72f : .5f; Look.Pose = Pose.Move; if (door) Look.Play("sitdown", 1.7f, .15f); float yaw0 = U.Yaw(Me.GlobalBasis), away = front() - inward;
            for (float t = 0; t < len; t += dt)
            {
                float k = t / len, e = Mathf.SmoothStep(.12f, 1, k); var s = car.GlobalTransform * SeatAt; if (door) s.Y += .38f * (1 - Mathf.SmoothStep(.75f, 1, k)); var p = from.Lerp(s, e); if (!door) p.Y += Mathf.Sin(k * Mathf.Pi) * .22f; Me.GlobalPosition = p; float target = door ? Mathf.LerpAngle(Mathf.DegToRad(away), Mathf.DegToRad(front()), Mathf.SmoothStep(.35f, 1, k)) : Mathf.DegToRad(front()); Me.GlobalBasis = Heading(yaw0).Slerp(Heading(Mathf.RadToDeg(target)), Mathf.Clamp(k * 3.2f, 0, 1)).Orthonormalized(); if (!door && k > .4f) Look.Pose = Pose.Sit; yield return true;
            }
            Look.Force = null; Stage = "close"; car.Swing(side, 0); Me.Script(false); Me.Enter(car); foreach (var _ in Wait(.25f)) yield return true;
        }
        /// <summary>Main gauche ou droite posée sur un point du véhicule.</summary>
        void Grab(Vector3 local, int hand) { var p = Me.GlobalTransform.AffineInverse() * (car.GlobalTransform * local); Look.Hands = hand < 0 ? new People.Hold { L = p, Lean = .12f } : new People.Hold { R = p, Lean = .12f }; }
        /// <summary>Fait descendre tout le monde : le conducteur par `side` (tiré dehors ou de lui-même), les passagers de l'autre côté.</summary>
        Actor Evict(Citizen driver, int side, bool pulled)
        {
            bool law = car.Spec.Class == VehicleClass.Police; int crew = Mathf.Max(0, car.Aboard0); var seat = SeatAt; int others = car.Guests; car.Crew(-1); var a = g.Population.Cast(Actor.Create(g, crew, law, driver)); a.Leave(car, seat, side, pulled);
            if (car.Spec.Class == VehicleClass.Bus) { for (int i = 0; i < 5; i++) g.Population.Cast(Actor.Create(g, crew + 7 * i + 3, false, null)).Leave(car, new Vector3(i % 2 == 0 ? .5f : -.5f, seat.Y, seat.Z + 1 + i * .5f), side, false, .5f + i * .55f); return a; }
            for (int i = 0; i < others; i++) { var at = seat * new Vector3(-1, 1, 1); g.Population.Cast(Actor.Create(g, crew * 5 + 3, law, null)).Leave(car, at, -side, false, .45f); car.Swing(-side, 1); g.Later(1.7f, () => { if (Ok(car)) car.Swing(-side, 0); }, car); } return a;
        }

        // ---- Descendre ---------------------------------------------------------------------
        IEnumerator<bool> Leaving()
        {
            Stage = "stop"; car.Throttle = 0; car.Steer = 0; for (float t = 0; t < (car.IsAir ? 3 : 1.6f) && car.Speed > 1; t += dt) { car.BrakeInput = 1; if (car.IsAir) car.Lift = -1; yield return true; }
            int side = Side(); if (side == 0 || !car.HasDoors && !car.IsBike) { Me.Exit(); yield break; }
            Stage = "out"; car.Swing(side, 1); foreach (var _ in Wait(car.HasDoors ? .22f : .05f)) yield return true; var seat = SeatAt; g.Cam.Interior = false; Me.Exit(false); Me.Script(true); Look.Pose = Pose.Move; Look.Force = null; bool door = car.HasDoors; if (door) Look.Play("standup", 1.5f, .15f); var land = car.Beside(side, .55f); land.Z = door ? seat.Z + .35f : seat.Z; float len = door ? .62f : .42f;
            for (float t = 0; t < len; t += dt)
            {
                float k = Mathf.Clamp(t / len, 0, 1); var x = car.GlobalTransform; var s = x * seat; if (door) s.Y += .38f; var d = x * land; d.Y = U.GroundY(U.P(d), s.Y + 1.2f); var p = s.Lerp(d, Mathf.SmoothStep(0, .95f, k)); if (!door) p.Y += Mathf.Sin(k * Mathf.Pi) * .2f; Me.GlobalPosition = p; Me.GlobalBasis = Heading(U.Yaw(x.Basis) - (side < 0 ? 90 : -90) * Mathf.SmoothStep(0, .8f, k)); yield return true;
            }
            Look.Force = null; Me.Script(false); car.Swing(side, 0);
        }
    }
}
