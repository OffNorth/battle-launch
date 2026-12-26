using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Vol. Hélicoptère : monte, descend, avance et tourne ; sans ordre, il reste en place. Avion : puissance, assiette et inclinaison ; il lui faut
    /// de la vitesse pour tenir en l'air. Le pilotage est volontairement indulgent, pour un écran tactile.
    /// </summary>
    public sealed partial class Vehicle
    {
        /// <summary>Ordres : manche avant (1) ou arrière (-1), monter ou accélérer (1), descendre ou ralentir (-1), tir.</summary>
        public float Stick, Lift; public bool Trigger; public float Power { get; private set; } public float Spool { get; private set; }
        public bool IsAir => Spec.Class is VehicleClass.Plane or VehicleClass.Helicopter; bool Heli => Spec.Heli;
        /// <summary>Hauteur au-dessus du sol ou de l'eau.</summary>
        public float Alt => GlobalPosition.Y - Under(GlobalPosition); public bool Landed => legs > 1; int legs; float nose, sink, warn, aloft; readonly List<(Node3D node, Node3D disc, Whirl w)> rotors = new(); float whirl; AudioStreamPlayer3D hum;
        const float Ceiling = 420;
        static float Under(Vector3 p) { var q = U.P(p); return Mathf.Max(U.City.Height(q, p.Y + 1), Map.WaterLevel(q)); }
        /// <summary>En vol, mené par calcul (trafic aérien) : l'appareil suit son cercle, moteur lancé.</summary>
        public bool Cruising; public float Bank;

        void Rotors()
        {
            foreach (var r in rotors) if (IsInstanceValid(r.node)) r.node.QueueFree(); rotors.Clear(); if (!whirls.TryGetValue(Spec.Id, out var l)) return; foreach (var w in l)
            {
                var n = new Node3D { Position = w.At }; parts.AddChild(n); n.AddChild(new MeshInstance3D { Mesh = w.Blades, VisibilityRangeEnd = 700 }); var disc = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = w.R, BottomRadius = w.R, Height = .01f, RadialSegments = 32, Rings = 1, Material = Blur }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false }; if (w.Axis == 0) disc.RotationDegrees = new Vector3(0, 0, 90); else if (w.Axis == 2) disc.RotationDegrees = new Vector3(90, 0, 0); n.AddChild(disc); rotors.Add((n, disc, w));
            }
        }
        static StandardMaterial3D blur; static StandardMaterial3D Blur => blur ??= new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(.16f, .17f, .18f, .13f), CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        void Whirling(float dt)
        {
            bool on = Cruising || (PlayerDriven || Remote != null) && Health > 0; if (Freeze) Spool = Mathf.MoveToward(Spool, on ? 1 : 0, dt * (on ? .45f : .18f)); foreach (var (n, disc, w) in rotors) { float rate = w.Rate * Spool * (Heli ? 1 : .35f + .65f * Power); float a = Mathf.PosMod(n.Rotation[w.Axis] + rate * dt, Mathf.Tau); var r = Vector3.Zero; r[w.Axis] = a; n.Rotation = r; disc.Visible = Spool > .55f; }
            if (Spool > .02f && hum == null) { hum = new AudioStreamPlayer3D { Bus = Sfx.Engines, Stream = Heli ? Sfx.Real("heli", () => Sfx.RotorLoop) : Spec.Id == "vandal" ? Sfx.JetLoop : Sfx.Real("prop", () => Sfx.EngineLoop), MaxDistance = Spec.Id == "vandal" ? 520 : 340, UnitSize = 16, VolumeDb = -80 }; AddChild(hum); hum.Play(); }
            if (hum != null) { hum.VolumeDb = Spool < .02f ? -80 : Mathf.LinearToDb(Spool * (PlayerDriven ? .32f : .5f)); hum.PitchScale = Heli ? .55f + Spool * .45f : (Spec.Id == "vandal" ? Mathf.Lerp(.7f, 1.7f, Power) : Mathf.Lerp(.5f, 1.12f, Power)) * Mathf.Max(.2f, Spool); }
        }
        /// <summary>Déplacement calculé du trafic aérien.</summary>
        public void Glide(Vector3 at, float yaw, float roll) { Cruising = true; Power = .7f; GlobalTransform = new Transform3D(new Basis(Vector3.Up, -Mathf.DegToRad(yaw)) * new Basis(Vector3.Right, Heli ? -.09f : 0) * new Basis(Vector3.Back, -Mathf.DegToRad(roll)), at); }
        /// <summary>Quitte son cercle : la physique reprend, pour une chute.</summary>
        public void Plunge(float speed) { Cruising = false; Loose(true, speed); Spool = 1; }

        void Fly(PhysicsDirectBodyState3D s)
        {
            float dt = s.Step; var t = s.Transform; Vector3 vel = s.LinearVelocity, f = -t.Basis.Z; float under = Under(t.Origin), alt = t.Origin.Y - under; bool alive = Health > 0, on = alive && PlayerDriven; warn -= dt; Spool = Mathf.MoveToward(Spool, on ? 1 : 0, dt * (on ? .45f : .18f));
            if (!PlayerDriven && legs > 1 && vel.Length() < .3f) idle += dt; else idle = 0; if (alt < -2.5f) { s.Transform = new Transform3D(t.Basis, new Vector3(t.Origin.X, under + .3f, t.Origin.Z)); s.LinearVelocity = vel * .3f; Smash(vel.Length()); return; }
            Legs(s, under); aloft = legs > 0 ? 0 : aloft + dt; sink = legs > 0 ? sink : Mathf.Max(-vel.Y, sink - dt * 60); /* le nez touche avant le train : on garde la vitesse de chute d'avant le choc */ var p = U.P(t.Origin); bool wet = U.City.Height(p, t.Origin.Y + 1) < Map.WaterLevel(p); if (wet && alt < .4f) { s.ApplyCentralForce((-vel * 1.6f + Vector3.Up * 7) * Mass); if (vel.Length() > 16) Smash(vel.Length()); Damage(dt * 30); return; }
            // Bord du monde : l'appareil fait demi-tour de lui-même.
            float steer = on ? Steer : 0, stick = on ? Stick : 0, lift = on ? Lift : 0; var mid = new P2((Map.MinX + Map.MaxX) * .5f, (Map.MinZ + Map.MaxZ) * .5f); if (on && (p.X < Map.MinX + 60 || p.X > Map.MaxX - 60 || p.Z < Map.MinZ + 60 || p.Z > Map.MaxZ - 60)) { float d = U.Delta(U.Yaw(U.P(f)), U.Yaw(mid - p)); if (Mathf.Abs(d) > 20) steer = Mathf.Sign(d); if (warn <= 0) { warn = 9; Game.I.Hud.Toast("Edge of the map: turning back to Marlow Bay."); } }
            if (Heli) Copter(s, vel, f, alt, steer, stick, lift, alive); else Wings(s, vel, f, alt, steer, stick, lift, alive);
        }
        void Copter(PhysicsDirectBodyState3D s, Vector3 vel, Vector3 f, float alt, float steer, float stick, float lift, bool alive)
        {
            float dt = s.Step, k = alive ? Mathf.Clamp((Spool - .72f) / .25f, 0, 1) : 0; if (!alive) { s.ApplyCentralForce(-vel * Mass * .25f); Twist(s, Vector3.Up * 3.2f - s.AngularVelocity * .6f); return; } if (k <= 0 || legs > 1 && lift <= 0) { if (legs > 0) s.ApplyCentralForce(new Vector3(-vel.X, 0, -vel.Z) * Mass * 3); return; }
            var flat = new Vector3(f.X, 0, f.Z).Normalized(); float go = stick * (stick < 0 ? .3f : 1) * Spec.TopSpeed, up = lift * Spec.Climb; if (alt > Ceiling && up > 0) up = 0; if (alt < 6 && up < 0) up = Mathf.Max(up, -1.2f - alt * .7f); var want = flat * go; var a = (want - new Vector3(vel.X, 0, vel.Z)) * .75f; a = a.LimitLength(Spec.Accel); float ay = Mathf.Clamp((up - vel.Y) * 2.2f, -7, 8);
            s.ApplyCentralForce((a + Vector3.Up * (ay + 9.81f)) * Mass * k); float speed = Mathf.Clamp(vel.Dot(flat) / Spec.TopSpeed, -1, 1), pitch = -(a.Dot(flat) / Spec.Accel * 13 + speed * 8), roll = steer * (7 + 19 * Mathf.Abs(speed)); Pose3(s, steer * Mathf.Lerp(1.35f, .85f, Mathf.Abs(speed)), pitch, roll, 4.5f * k);
        }
        void Wings(PhysicsDirectBodyState3D s, Vector3 vel, Vector3 f, float alt, float steer, float stick, float lift, bool alive)
        {
            float dt = s.Step, v = vel.Dot(f), top = Spec.TopSpeed, q = Mathf.Clamp((v - Spec.Stall * .6f) / (Spec.Stall * .4f), 0, 1); bool floor = legs > 1; if (!alive) Power = Mathf.MoveToward(Power, 0, dt); else if (PlayerDriven) Power = Mathf.Clamp(Power + lift * dt * (lift < 0 ? .75f : .6f), 0, 1); else if (floor) Power = Mathf.MoveToward(Power, 0, dt * .7f);
            float push = Spec.Accel * (Power * Spool - Mathf.Sign(v) * v * v / (top * top)); if (floor) push -= Mathf.Clamp(v * 2, -.6f, .6f) * (Power < .05f ? 2 : 1); if (floor && (lift < 0 || !PlayerDriven) && Power < .05f) push = v > .6f ? -Spec.Brake : PlayerDriven && v > -2.2f ? -1.5f : -v * 2; bool fly = q > .5f && (!floor || stick < -.12f);
            float dive = Mathf.Asin(Mathf.Clamp(f.Y, -1, 1)); s.ApplyCentralForce(f * push * Mass); if (floor && !fly)
            {   // Au sol : roulette de nez, pas de glissade.
                var side = s.Transform.Basis.X; s.ApplyCentralForce(-side * vel.Dot(side) * Mass * 5); float yaw = steer * Mathf.Clamp(v / 7, -.5f, 1) * Mathf.Lerp(.85f, .3f, Mathf.Clamp(v / 40, 0, 1)); s.AngularVelocity = new Vector3(s.AngularVelocity.X, Mathf.Lerp(s.AngularVelocity.Y, -yaw, U.Exp(8, dt)), s.AngularVelocity.Z); nose = 0; return;
            }
            // En l'air : la trajectoire suit le nez d'autant mieux que l'on va vite.
            s.ApplyCentralForce((Vector3.Up * 9.81f * q - f * Mathf.Sin(dive) * 9.81f * .5f - (vel - f * v) * (.15f + 2.6f * q)) * Mass); float steep = Spec.Stall > 40 ? 62 : 42; if (alt > Ceiling && stick < 0) stick = Mathf.Max(stick, 0);
            if (alive && Mathf.Abs(stick) > .1f) nose = Mathf.Clamp(nose - stick * dt * (Spec.Stall > 40 ? 52 : 40) * Mathf.Lerp(.5f, 1, Mathf.Clamp((v - Spec.Stall) / (Spec.Stall * .7f), 0, 1)) /* gouvernes molles à basse vitesse */, -steep, steep); else nose = Mathf.MoveToward(nose, alt > Ceiling ? -4 : Mathf.Lerp(-6, 0, Mathf.Min(1, Power / .35f)), dt * (12 + Mathf.Abs(nose) * .7f)); if (q < .75f || !alive) nose = Mathf.MoveToward(nose, -32, dt * (alive ? 45 * (.75f - q) : 25)); if (floor) nose = Mathf.Max(nose, 7);
            // Effet de sol : une approche normale s'amortit d'elle-même ; un piqué franc s'écrase toujours.
            if (alive && alt < 16 && nose > -14 && q > .3f) { float most = 1.8f + alt * .42f, over = -vel.Y - most; if (over > 0) s.ApplyCentralForce(Vector3.Up * Mathf.Min(over * 5, 34) * Mass); }
            float roll = steer * (alt < 6 ? 14 : 58); Pose3(s, (alive ? steer : .4f) * Spec.Turn * q, nose, alive ? roll : 40, 3.6f * Mathf.Max(.25f, q));
        }
        /// <summary>Oriente l'appareil : lacet demandé (rad/s), assiette et inclinaison (degrés).</summary>
        static void Pose3(PhysicsDirectBodyState3D s, float yaw, float pitch, float roll, float gain)
        {
            var b = s.Transform.Basis.Orthonormalized(); var want = new Basis(Vector3.Up, -Mathf.DegToRad(U.Yaw(b))) * new Basis(Vector3.Right, Mathf.DegToRad(pitch)) * new Basis(Vector3.Back, -Mathf.DegToRad(roll)); var e = (want * b.Inverse()).GetRotationQuaternion(); if (e.W < 0) e = -e; float a = e.GetAngle(); var w = (a > .0005f ? e.GetAxis() * a : Vector3.Zero) * gain + Vector3.Down * yaw; s.AngularVelocity = s.AngularVelocity.Lerp(w.LimitLength(3.5f), U.Exp(7, s.Step));
        }
        /// <summary>Train ou patins : quatre appuis à ressort. Un atterrissage trop dur abîme l'appareil.</summary>
        void Legs(PhysicsDirectBodyState3D s, float under)
        {
            var t = s.Transform; var up = t.Basis.Y; var com = t * CenterOfMass; int n = 0; bool first = legs == 0; const float rest = .34f, lift = .24f; if (up.Y > .5f && t.Origin.Y - under < 3) for (int i = 0; i < 4; i++)
            {
                var top = t * new Vector3((i % 2 == 0 ? -1 : 1) * Spec.Track, lift, (i < 2 ? -.26f : .24f) * Spec.Length); var q = U.P(top); float gy = U.City.Height(q, top.Y + .6f), d = top.Y - gy; if (d > rest || d < -.8f) continue; n++; float vy = (s.LinearVelocity + s.AngularVelocity.Cross(top - com)).Y, k = Mass * 9.81f / 4 / (rest - lift); s.ApplyForce(Vector3.Up * Mathf.Clamp(k * (rest - d) - vy * 2 * .5f * Mathf.Sqrt(k * Mass / 4), 0, Mass * 14), top - t.Origin);
            }
            legs = n; if (!first || n == 0 || aloft < .35f) return; if (sink > 15) Smash(sink); else if (sink > 5.5f) { Damage((sink - 5.5f) * 7); Sfx.Crash(t.Origin, sink / 12); } else if (PlayerDriven && aloft > 4) Sfx.Thud(t.Origin, .5f);
        }
        /// <summary>Choc violent : l'appareil explose.</summary>
        void Smash(float hit) { if (Charred || Burn > 0) return; Health = 0; Damage(0); Burn = .04f; }
    }
}
