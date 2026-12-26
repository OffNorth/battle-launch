using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Tenue de route : direction qui se durcit avec la vitesse, pneus qui montent en charge puis décrochent, boîte de vitesses, transferts de masse.
    /// Les aides (contre-braquage, antipatinage, freinage sans blocage) laissent glisser au frein à main, mais gardent la voiture rattrapable au doigt.
    /// </summary>
    public sealed partial class Vehicle
    {
        float gas, shift, acrossG, alongG, roll3, squeal; readonly float[] slide = new float[4]; readonly Vector3[] contact = new Vector3[4]; readonly bool[] hard = new bool[4]; AudioStreamPlayer tyres, gust;
        /// <summary>Rapport engagé (-1 marche arrière, 0 à l'arrêt) et régime du moteur, de 0 à 1.</summary>
        public int Gear { get; private set; } public float Revs { get; private set; } public int Gears => Spec.Class switch { VehicleClass.Truck or VehicleClass.Bus or VehicleClass.Super or VehicleClass.Motorcycle => 6, VehicleClass.Classic or VehicleClass.Buggy => 4, _ => 5 };
        /// <summary>Accélération ressentie sur le côté et vers l'avant (m/s²) ; dérapage de l'essieu arrière, de 0 à 1.</summary>
        public float Across => acrossG; /* hors du goudron */ public bool Dusty => grounded > 1 && !hard[2] && !hard[3]; public float Along => alongG; public float Sliding => Mathf.Max(slide[2], slide[3]);
        /// <summary>Part de la puissance passée aux roues arrière.</summary>
        float RearShare => Tune.Rear ? 1 : Spec.Class switch { VehicleClass.Compact or VehicleClass.Van => .2f, VehicleClass.Suv or VehicleClass.Buggy or VehicleClass.Police => .55f, _ => 1 };
        bool Rugged => Spec.Rough || Spec.Class == VehicleClass.Buggy;
        float Reach(int gear) => Spec.TopSpeed * Boost * Mathf.Pow(gear / (float)Gears, .85f);

        /// <summary>Braquage maximal à cette vitesse : ce qu'il faut pour atteindre la limite des pneus, et un peu plus pour la sentir.</summary>
        /// <summary>Adhérence laissée par la pluie et la neige ; la circulation a des pneus d'hiver.</summary>
        float Hold(float rain) { if (Game.I == null) return 1; float w = Game.I.Weather.Wetness; return Seasons.Grip(GlobalPosition.Y, (1 - .28f * w) * Mathf.Lerp(1, rain, w), PlayerDriven ? Tune.Snow : .92f); }
        float Lock(float speed, float wet) => Mathf.Min(Spec.Steer, Mathf.RadToDeg(Mathf.Atan(Spec.Length * .62f * Spec.Grip * 11.6f * wet / Mathf.Max(1, speed * speed))) + (Bike ? 3 : 4.2f));

        /// <summary>Boîte automatique : un creux de couple à chaque passage, et le régime qui va avec.</summary>
        float Drivetrain(float fwd, float dt)
        {
            gas = PlayerDriven ? Mathf.MoveToward(gas, Throttle, dt * (Mathf.Abs(Throttle) < Mathf.Abs(gas) ? 9 : 5)) : Throttle; if (shift > 0) shift -= dt; if (fwd < -.6f) Gear = -1; else if (Mathf.Abs(fwd) < .4f && gas <= 0) Gear = 0; else
            {
                if (Gear < 1) Gear = 1; if (Gear < Gears && fwd > Reach(Gear) * .94f && shift <= 0) { Gear++; shift = .2f; } else if (Gear > 1 && fwd < Reach(Gear - 1) * .7f && shift <= 0) { Gear--; shift = .1f; }
            }
            float turn = Gear < 0 ? -fwd / 10 : Gear == 0 ? 0 : fwd / Reach(Gear), want = Mathf.Clamp(.16f + turn * .84f + (Gear <= 1 ? Mathf.Abs(gas) * .3f * Mathf.Clamp(1 - turn * 1.6f, 0, 1) : 0), .12f, 1.05f); if (shift > .06f) want -= .16f; Revs = Mathf.Lerp(Revs, want, U.Exp(shift > 0 ? 16 : 11, dt)); return shift > .05f && fwd > 4 ? .35f : 1;
        }

        /// <summary>Conduite en glisse : tout le couple à l'arrière, grand braquage, contre-braquage automatique ; le volant choisit l'angle. `Skate` : de l'adhérence (0) à la glisse installée (1).</summary>
        public bool SlideMode; public float Skate { get; private set; } /* angle entre nez et trajectoire, en degrés, positif quand la voiture part vers la droite */ public float SlipAngle { get; private set; } float path, bendRate, hung; float FullLock => Tune.LockAngle;
        public bool CanSlide => !Bike && !IsBoat && !IsAir && Spec.Class is not (VehicleClass.Bus or VehicleClass.Truck);
        /// <summary>Entre ou reste en glisse, et suit la rotation de la trajectoire.</summary>
        /// <summary>Coup d'embrayage : lâcher les gaz un instant puis les remettre d'un coup, volant tourné, décroche l'arrière.</summary>
        public float Kick { get; private set; } float offGas;
        void Slide(Vector3 vel, float fwd, float beta, float dt)
        {
            Kick = Mathf.Max(0, Kick - dt); if (Throttle < .2f) offGas += dt; else { if (SlideMode && offGas is > .04f and < .45f && Throttle > .7f && fwd > 7 && Mathf.Abs(Steer) > .15f && CanSlide && BrakeInput < .1f && !Handbrake) { Kick = .38f; gas = 1; if (PlayerDriven) pop = Mathf.Max(pop, .2f); } offGas = 0; }
            float speed = new Vector2(vel.X, vel.Z).Length(), now = Mathf.Atan2(vel.X, -vel.Z); if (speed > 3) bendRate = Mathf.Lerp(bendRate, Mathf.Clamp(Mathf.Wrap(now - path, -Mathf.Pi, Mathf.Pi) / dt, -2.5f, 2.5f), U.Exp(10, dt)); else bendRate = 0; path = now; SlipAngle = beta;
            bool go = SlideMode && (PlayerDriven || Pro) && CanSlide && Health > 0 && grounded > 2 && speed > 4.5f && fwd > -2 && ((Handbrake || Kick > 0) && Mathf.Abs(Steer) > .15f || Mathf.Abs(beta) > 9 || gas > .55f && Mathf.Abs(Steer) > .5f && speed < 46 || Skate > .5f && gas > .3f && Mathf.Abs(beta) > 5); Skate = Mathf.MoveToward(Skate, go ? 1 : 0, dt * (go ? 5 : 3.2f));
        }

        void Roll4(PhysicsDirectBodyState3D s, float dt)
        {
            var t = s.Transform; Vector3 up = t.Basis.Y, fwd3 = -t.Basis.Z, right3 = t.Basis.X, vel = s.LinearVelocity; float fwd = vel.Dot(fwd3), speed = Mathf.Abs(fwd), max = Spec.TopSpeed * Boost, k = Mass * 9.81f / 4 / .11f, damp = 2 * .48f * Mathf.Sqrt(k * Mass / 4), rest = .3f; bool alive = Health > 0;
            // Garé et immobile : on coupe la physique jusqu'au prochain choc ou conducteur.
            if (!PlayerDriven && Spec.Class != VehicleClass.Police && Throttle == 0 && vel.Length() < .2f && up.Y > .9f) idle += dt; else idle = 0;
            float wet = Hold(Tune.Wet), torque = Drivetrain(fwd, dt), lockNow = Lock(speed, wet), drift = speed > 4 ? Mathf.RadToDeg(Mathf.Atan2(vel.Dot(right3), Mathf.Max(1, fwd))) : 0, help = PlayerDriven && !Bike && fwd > 5 ? Mathf.Sign(drift) * Mathf.Max(0, Mathf.Abs(drift) - 4) * .62f : 0; if (PlayerDriven || Pro) Slide(vel, fwd, new Vector2(vel.X, vel.Z).Length() > 3 ? Mathf.RadToDeg(Mathf.Atan2(vel.Dot(right3), fwd)) : 0, dt); else Skate = 0; float loose = Skate;
            float wheel = Follow(fwd, drift, lockNow, dt), aim = Mathf.Clamp(wheel + help, -Spec.Steer - 6, Spec.Steer + 6); if (loose > 0) aim = Mathf.Lerp(aim, Mathf.Clamp(SlipAngle + Steer * 11, -FullLock, FullLock), loose); float quick = loose > .3f ? 260 : !PlayerDriven ? 130 : Mathf.Abs(aim) < Mathf.Abs(steerNow) || aim * steerNow < 0 ? Mathf.Lerp(190, 110, Mathf.Clamp(speed / 34, 0, 1)) : Mathf.Lerp(125, 36, Mathf.Clamp(speed / 34, 0, 1)); steerNow = Mathf.MoveToward(steerNow, aim, dt * quick);
            grounded = 0; int solid = 0; float puff = Blow(dt); var com = t * CenterOfMass; float rear = SlideMode && (PlayerDriven || Pro) && CanSlide ? 1 : RearShare, push = alive ? gas > 0 ? gas * (1 + .45f * loose) * (1 - Ease) * Spec.Accel * Boost * torque * puff * Mathf.Clamp(1 - Mathf.Pow(Mathf.Max(0, fwd) / max, 3), 0, 1) : gas < 0 && fwd > -9 ? gas * Spec.Accel * .6f : 0 : 0;
            for (int i = 0; i < 4; i++)
            {
                slide[i] = 0; bool front = i < 2; var local = Bike ? new Vector3((i % 2 == 0 ? -1 : 1) * .16f, 0, (front ? -.36f : .36f) * Spec.Length) : WheelPos(i); local.Y = Spec.WheelRadius + rest * .65f; var top = t * local; if (up.Y < .3f) { compress[i] = 0; continue; }
                // Sol connu par calcul : pas de lancer de rayon.
                var foot = top - up * (rest + Spec.WheelRadius); var gp = U.P(foot); float gy = U.City.Height(gp, top.Y, out var spot); bool paved = spot.Zone is Zone.Road or Zone.Walk || Map.Hard(gp); if (!paved && PlayerDriven && speed > 2) gy += Mathf.Sin(gp.X * 1.7f + gp.Z * .6f) * Mathf.Sin(gp.Z * 2.1f) * .028f; /* cailloux et mottes */
                float dist = (top.Y - gy) / up.Y; if (dist > rest + Spec.WheelRadius || dist < -.6f) { compress[i] = 0; continue; } grounded++; if (paved) solid++; compress[i] = Mathf.Min(rest, rest + Spec.WheelRadius - dist); contact[i] = new Vector3(foot.X, gy, foot.Z); hard[i] = paved;
                var n = new Vector3((gy - U.GroundY(gp + new P2(.5f, 0), top.Y)) * 2, 1, (U.GroundY(gp + new P2(0, .5f), top.Y) - gy) * 2); if ((Mathf.Abs(n.X) > .2f || Mathf.Abs(n.Z) > .2f) && (paved || spot.Edge < 1)) n = up; /* bord de trottoir */ n = n.Normalized();
                var v = vel + s.AngularVelocity.Cross(top - com); float load = Mathf.Clamp(k * compress[i] - damp * v.Dot(up), 0, Mass * 9.81f); var dir = front ? fwd3.Rotated(up.Normalized(), -Mathf.DegToRad(steerNow)) : fwd3; dir = (dir - n * dir.Dot(n)).Normalized(); var side = dir.Cross(n); float along = v.Dot(dir), cross = v.Dot(side);
                float most = load * 1.25f * Spec.Grip * wet * (paved ? 1 : Rugged ? .95f : .74f) * (Handbrake && !front ? Bike ? .85f : .56f : !front && Kick > 0 ? .62f : 1) * (front ? 1 : 1 - .1f * loose) * (Punctured ? .66f : 1) * (dazed > 0 ? .45f : 1);
                // Le pneu travaille de plus en plus jusqu'à quelques degrés de dérive, puis lâche doucement.
                float angle = Mathf.RadToDeg(Mathf.Atan2(Mathf.Abs(cross), Mathf.Abs(along) + 1.2f)), peak = (Bike ? 5 : front ? 7 : 5.6f) * (paved ? 1 : 1.5f), x = angle / peak, bite = x < 1 ? x * (2 - x) : Mathf.Max(.8f, 1 - .055f * (x - 1)); bite = Mathf.Lerp(1, bite, Mathf.Clamp((speed - 3) / 5, 0, 1)); float lat = -Mathf.Sign(cross) * Mathf.Min(Mathf.Abs(cross) * Mass / 4 / dt * .55f, most * bite);
                float spare = Mathf.Sqrt(Mathf.Max(0, most * most - lat * lat * (PlayerDriven && !Handbrake ? 1 : .72f))), lon = Mathf.Clamp(push * Mass * .5f * (front ? 1 - rear : rear), -spare, spare); bool spin2 = push * Mass * .5f * (front ? 1 - rear : rear) > spare * .98f;
                float brake = (Mathf.Max(Mathf.Max(BrakeInput, Ease * .75f), Handbrake && !front ? .8f : 0) * Spec.Brake + (Mathf.Abs(gas) < .05f ? speed < 1.2f && PlayerDriven ? 5 : .8f : 0)) /* sans gaz ni vitesse, la voiture tient la côte */ * Mass / 4, stop = Mathf.Clamp(along * Mass / 4 / dt * .6f, -brake, brake); lon -= Mathf.Clamp(stop, -spare, spare);
                if (loose > 0 && !front && gas > .08f && !Handbrake)
                {   // Roue arrière qui patine : elle tourne plus vite que la route, sa force s'oppose au glissement tout entier. Plus de gaz, moins de tenue sur le côté.
                    float over = 2.5f + gas * 9.5f, len = Mathf.Sqrt(cross * cross + over * over), drive = Mathf.Min(over / len * most, push * Mass * .5f * 1.35f * Tune.Diff); lat = Mathf.Lerp(lat, -cross / len * most * .9f, loose); lon = Mathf.Lerp(lon, drive, loose);
                }
                var f = new Vector2(lat, lon).LimitLength(most); var at = foot.Lerp(top, .45f); s.ApplyForce(n * load + side * f.X + dir * f.Y, at - t.Origin);
                float a = Mathf.Clamp((angle - peak * 1.5f) / 11, 0, 1) * Mathf.Clamp((speed - 3) / 5, 0, 1); if (Handbrake && !front && speed > 4) a = Mathf.Max(a, .75f); if (spin2 && speed < 9 && gas > .8f) a = Mathf.Max(a, .55f); if (BrakeInput > .8f && speed > 7 && brake > spare * .9f) a = Mathf.Max(a, .4f); if (loose > .3f && !front && speed > 3 && Mathf.Abs(SlipAngle) > 8) a = Mathf.Max(a, loose * (.45f + .45f * gas)); slide[i] = a;
            }
            s.ApplyCentralForce(-vel * (vel.Length() * .35f)); if (grounded > 2) s.ApplyCentralForce(-up * speed * speed * .25f * (Mass / 1300));
            if (loose > 0 && grounded > 1)
            {
                // Le volant demande un angle, pas un rayon : vers l'intérieur on ouvre, au centre on tient, à l'opposé on referme puis on bascule de l'autre côté.
                float b = SlipAngle, dir = Mathf.Abs(b) > 6 ? Mathf.Sign(b) : hung != 0 ? hung : -Mathf.Sign(Steer) * (Mathf.Abs(Steer) > .1f ? 1 : 0), into = -Steer * dir, power = Handbrake ? 1 : Mathf.Clamp(gas, 0, 1), goal = dir * ((into >= 0 ? Mathf.Lerp(28, Tune.LockAngle - 2, into) : -into < .45f ? Mathf.Lerp(28, 12, -into / .45f) : Mathf.Lerp(12, -44, (-into - .45f) / .55f)) * Mathf.Lerp(Mathf.Min(.8f, .45f * Tune.Diff * Tune.Diff), 1, power) + (Handbrake ? 9 : 0));
                hung = loose > .5f ? dir : 0; float have = -s.AngularVelocity.Dot(up), soon = b + Mathf.Clamp(Mathf.RadToDeg(bendRate - have) * .14f, -20, 20), turn = bendRate - Mathf.DegToRad(Mathf.Clamp((goal - soon) * 3.6f, -150, 150)); Twist(s, -up * (turn - have) * 9 * loose);
                // Le poids suit le volant : la trajectoire se referme ou s'ouvre sans attendre que l'angle soit pris.
                var flat = vel - up * vel.Dot(up); if (flat.Length() > 4) s.ApplyCentralForce(flat.Normalized().Cross(up) * Steer * Mass * 3.2f * loose * Mathf.Clamp(speed / 9, 0, 1) * wet);
            }
            if (loose > .5f) { }
            else if (dazed > 0 && !Bike) { } /* secoué : le lacet donné par le choc s'exprime */
            else if (grounded > 1 && (!Handbrake || Bike) && speed > 5)
            {
                // Stabilité : le lacet se rapproche de ce que demande le volant, dans la limite de l'adhérence.
                float can = Spec.Grip * wet * 11 * (solid > 1 || Rugged ? 1 : .74f) / speed, want = Mathf.Clamp(fwd * Mathf.Tan(Mathf.DegToRad(wheel)) / (Spec.Length * .62f), -can, can), have = -s.AngularVelocity.Dot(up); Twist(s, -up * (want - have) * (Bike ? 8 : 3.6f));
            }
            else if (Handbrake && PlayerDriven && speed > 6 && grounded > 1) Twist(s, -up * (Steer * 1.1f * Mathf.Clamp(speed / 14, 0, 1) + s.AngularVelocity.Dot(up) * .9f));
            // Au-delà d'une trentaine de degrés, une main invisible retient l'arrière : on glisse, on ne part pas en toupie.
            float free = Bike ? 9 : 24; if (loose < .5f && (PlayerDriven || Bike) && grounded > 1 && fwd > 4 && Mathf.Abs(drift) > free) Twist(s, -up * Mathf.Sign(drift) * Mathf.Min(1, (Mathf.Abs(drift) - free) / 18) * (Bike ? 22 : 7)); if (loose < .5f && dazed <= 0 && PlayerDriven && !Bike && grounded > 1 && fwd > 1 && Mathf.Abs(drift) > 20) { float yaw = -s.AngularVelocity.Dot(up), away = -Mathf.Sign(drift); if (yaw * away > 0) Twist(s, up * yaw * Mathf.Min(1, (Mathf.Abs(drift) - 20) / 14) * 7); } /* et le lacet qui creuse encore la glissade s'éteint */
            if (Bike || grounded == 0) { var fix = up.Cross(Vector3.Up) * (Bike ? 38 : 2); if (Bike) fix -= fwd3 * s.AngularVelocity.Dot(fwd3) * 9; if (Bike && grounded == 0) fix -= right3 * s.AngularVelocity.Dot(right3) * 3; Twist(s, fix); }
            if (PlayerDriven && up.Y < .3f && vel.Length() < 2) { s.Transform = new Transform3D(new Basis(Vector3.Up, -Mathf.DegToRad(U.Yaw(t.Basis))), t.Origin + Vector3.Up * .8f); s.AngularVelocity = Vector3.Zero; }
            if (t.Origin.Y < Map.WaterLevel(U.P(t.Origin)) - .8f) { Damage(dt * 25); s.ApplyCentralForce(-vel * 1.5f * Mass); }
            float ease = U.Exp(9, dt); acrossG = Mathf.Lerp(acrossG, grounded > 0 ? fwd * -s.AngularVelocity.Dot(up) : 0, ease); alongG = Mathf.Lerp(alongG, Mathf.Clamp((fwd - lastFwd) / dt, -14, 14), ease); lastFwd = fwd;
        }
        float lastFwd; AudioStreamPlayer road; static AudioStreamWav rolling;

        /// <summary>Le roulement des pneus sur la chaussée, qui monte avec la vitesse.</summary>
        void Roll()
        {
            float v = PlayerDriven && !IsAir && !IsBoat && (compress[0] > 0 || compress[1] > 0 || compress[2] > 0 || compress[3] > 0) ? Mathf.Clamp((Speed - 2) / 32, 0, 1) : 0; if (v > 0 && road == null) road = Sfx.Loop(this, rolling ??= Sfx.Noise(.03f), Sfx.Engines); if (road != null) { Sfx.Volume(road, v * (Bike ? .08f : .15f)); road.PitchScale = .7f + v * .8f; }
        }

        /// <summary>Ce que l'on voit et entend d'un pneu qui glisse : traces, fumée ou poussière, crissement.</summary>
        void Rubber(float dt)
        {
            float loud = 0; if (!Freeze && !IsBoat && !IsAir && Game.I?.Fx is { } fx)
            {
                float v = Speed; for (int i = Bike ? 1 : 0; i < 4; i += Bike ? 2 : 1) { bool on = compress[i] > 0; float a = on ? slide[i] : 0; int id = Id * 4 + i; if (a > .22f && hard[i]) { fx.Skid(id, contact[i], Bike ? .12f : .2f, a); if (i > 1) fx.Smoke(contact[i], Mathf.Min(1, a * Tune.Smoke), true, LinearVelocity); } else fx.Lift(id); if (on && !hard[i] && v > 6 && i > 1) fx.Smoke(contact[i], Mathf.Clamp(v / 26 + slide[i] * .5f, 0, 1), false, LinearVelocity); if (hard[i]) loud = Mathf.Max(loud, a); }
            }
            Roll(); if (!PlayerDriven) { if (tyres != null) Sfx.Volume(tyres, 0); if (gust != null) Sfx.Volume(gust, 0); return; } float air = IsAir ? 0 : Mathf.Clamp((Speed - 14) / 50, 0, 1); if (air > 0 && gust == null) gust = Sfx.Loop(this, Sfx.Wind, Sfx.Ambience); if (gust != null) { Sfx.Volume(gust, air * (Bike ? .3f : .2f)); gust.PitchScale = .8f + air * .7f; } squeal = Mathf.Lerp(squeal, loud > .2f ? loud : 0, U.Exp(10, dt)); if (squeal > .02f && tyres == null) tyres = Sfx.Loop(this, Sfx.Real("tyres", () => Sfx.SquealLoop)); if (tyres != null) { Sfx.Volume(tyres, squeal * .3f); tyres.PitchScale = .85f + Mathf.Clamp(Speed / 60, 0, .35f) + squeal * .1f; }
        }
    }

    public sealed partial class Fx
    {
        const int Marks = 420; MultiMeshInstance3D skids; int nextSkid; readonly Dictionary<int, Vector3> tracks = new(); sealed class Puffer { public CpuParticles3D P; public float T; } readonly Puffer[] fumes = new Puffer[2], dusts = new Puffer[2]; public int Skids;
        /// <summary>Trace de gomme : un court ruban posé entre deux positions de la roue. Les plus anciennes sont réutilisées.</summary>
        public void Skid(int wheel, Vector3 at, float wide, float dark)
        {
            if (skids == null)
            {
                var q = new QuadMesh { Size = Vector2.One, Orientation = PlaneMesh.OrientationEnum.Y, Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, VertexColorUseAsAlbedo = true, AlbedoColor = Colors.White, CullMode = BaseMaterial3D.CullModeEnum.Disabled, RenderPriority = 1 } };
                var m = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = q, InstanceCount = Marks }; for (int i = 0; i < Marks; i++) m.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * .0001f), Vector3.Down * 50)); skids = new MultiMeshInstance3D { Multimesh = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(Vector3.One * -4000, Vector3.One * 8000), PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off }; AddChild(skids);
            }
            if (!tracks.TryGetValue(wheel, out var from)) { if (tracks.Count > 60) tracks.Clear(); tracks[wheel] = at; return; } var d = at - from; float l = d.Length(); if (l < .45f) return; tracks[wheel] = at; if (l > 3) return; var z = d / l; var x = z.Cross(Vector3.Up); if (x.LengthSquared() < .01f) return; x = x.Normalized(); var y = x.Cross(z);
            skids.Multimesh.SetInstanceTransform(nextSkid, new Transform3D(new Basis(x * wide, y, z * (l + .06f)), (from + at) * .5f + Vector3.Up * .022f)); skids.Multimesh.SetInstanceColor(nextSkid, new Color(.02f, .02f, .022f, .22f + .34f * dark)); nextSkid = (nextSkid + 1) % Marks; Skids++;
        }
        public void Lift(int wheel) => tracks.Remove(wheel);
        /// <summary>Fumée de pneu ou nuage de terre, émis à l'endroit de la roue.</summary>
        public void Smoke(Vector3 at, float much, bool tyre, Vector3 along)
        {
            if (GetViewport().GetCamera3D() is not { } cam || cam.GlobalPosition.DistanceSquaredTo(at) > 70 * 70) return; var set = tyre ? fumes : dusts; int side = (int)(Mathf.Abs(at.X * 7 + at.Z * 5) % 2); ref var f = ref set[side]; if (f == null)
            {
                var c = tyre ? new Color(.82f, .82f, .84f, .36f) : new Color(.62f, .5f, .36f, .34f); var grow = new Godot.Curve(); grow.AddPoint(new Vector2(0, .5f)); grow.AddPoint(new Vector2(1, 1)); var p = new CpuParticles3D { Emitting = false, Amount = 56, Lifetime = tyre ? 1.2 : 1.4, LocalCoords = false, Direction = Vector3.Up, Spread = 16, DampingMin = 3, DampingMax = 7, Gravity = Vector3.Up * .35f, ScaleAmountMin = .9f, ScaleAmountMax = 2.1f, ScaleAmountCurve = grow, ColorRamp = new Gradient { Offsets = new[] { 0f, 1f }, Colors = new[] { c, new Color(c, 0) } }, Mesh = Flake(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off }; AddChild(p); f = new Puffer { P = p };
            }
            // L'air entraîné par la voiture emporte la fumée un moment, puis la laisse derrière elle.
            var go = along * .55f + Vector3.Up * (.9f + much * .5f); float sp = go.Length(); f.P.Direction = go / sp; f.P.InitialVelocityMin = sp * .7f; f.P.InitialVelocityMax = sp * 1.1f; f.P.GlobalPosition = at + Vector3.Up * .2f; f.T = .12f; if (much > .3f || f.P.Emitting) f.P.Emitting = true;
        }
        void Fumes(float dt) { foreach (var set in new[] { fumes, dusts }) foreach (var f in set) if (f != null && f.T > 0 && (f.T -= dt) <= 0) f.P.Emitting = false; }
    }

    public static partial class Sfx
    {
        static AudioStreamWav wind; public static AudioStreamWav Wind => wind ??= Noise(.12f); static AudioStreamWav squealing; public static AudioStreamWav SquealLoop { get { if (squealing != null) return squealing; float y = 0; return squealing = Make(.8f, true, t => { y += (Hiss(t, 14000) - y) * .3f; float w = Mathf.Sin(Mathf.Tau * 5 * t) * 6; return (.32f * Mathf.Sin(Mathf.Tau * 860 * t + w) + .2f * Mathf.Sin(Mathf.Tau * 1130 * t - w) + .12f * Mathf.Sin(Mathf.Tau * 1720 * t)) * .8f + y * .35f; }); } }
    }
}
