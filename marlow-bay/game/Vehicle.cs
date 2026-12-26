using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Tous les véhicules. Terre : quatre points de suspension, adhérence latérale limitée par la charge, moteur, freins, frein à main.
    /// Mer : flottabilité en quatre points. Le trafic est « sur rail » (figé, déplacé par calcul) tant que rien ne le heurte.
    /// </summary>
    public sealed partial class Vehicle : RigidBody3D
    {
        static int nextId; static readonly Dictionary<string, (ArrayMesh body, ArrayMesh cabin, ArrayMesh wheel, ArrayMesh far)> meshes = new();
        public VehicleSpec Spec; public Node3D Seat, Eye; public OwnedVehicle Owned; /// <summary>Prêtée ou gardée par un contrat : la circulation ne la retire pas.</summary>
        public bool Job; /// <summary>Voiture du club de drift : chacun peut la prendre.</summary>
        public bool Club; public Citizen Driver; public RouteFollower Rail, Lost; public float Wait, Pause, Rest; public bool Held; public int Id, Paint; public float Throttle, Steer, BrakeInput, Health = 100; public bool Handbrake, PlayerDriven, Wrecked; public Action<Vehicle, Vehicle, float> Crashed;
        Node3D visual, parts, cabin, dash, rim; readonly Node3D[] wheels = new Node3D[4]; MeshInstance3D body; ArrayMesh own; SpotLight3D lamp; OmniLight3D red, blue; AudioStreamPlayer engine, growl; AudioStreamPlayer3D siren; CpuParticles3D smoke;
        float idle, steerNow, spin, railSpeed, lean, cool; readonly float[] compress = new float[4]; int grounded; Vector3 before; (Vehicle other, Vector3 at, Vector3 normal, float hit)? pending; Vehicle nudge;
        public float Fume; public float Speed => Rail != null ? railSpeed : Remote != null ? pace.Length() : LinearVelocity.Length(); public float Forward => Rail != null ? railSpeed : (Remote != null ? pace : LinearVelocity).Dot(-GlobalBasis.Z);
        public bool IsBoat => Spec.Class == VehicleClass.Boat; public bool IsBike => Bike; bool Bike => Spec.Class == VehicleClass.Motorcycle; float Boost => 1 + (Owned?.Engine ?? 0) * .1f; public P2 Pos => U.P(GlobalPosition); public P2 Dir => U.P(-GlobalBasis.Z);

        /// <summary>Position, cap et vitesse relevés une fois par pas : les relire dans le moteur à chaque comparaison coûtait l'essentiel du trafic.</summary>
        public P2 Spot, Nose; public float High, Brisk;
        public void Note() { var t = GlobalTransform; Spot = U.P(t.Origin); High = t.Origin.Y; Nose = U.P(-t.Basis.Z); Brisk = Speed; }

        public static Vehicle Create(Node parent, VehicleSpec s, int paint, Vector3 at, float yaw)
        {
            var v = new Vehicle { Spec = s, Stock = s, Id = ++nextId, Paint = paint, Name = "Vehicle" + nextId, Position = at, Basis = new Basis(Vector3.Up, -Mathf.DegToRad(yaw)) }; v.Setup(); parent.AddChild(v); v.ResetPhysicsInterpolation(); v.Note(); return v;
        }
        /// <summary>Véhicule exposé dans une pièce : le vrai modèle, sans physique ni bruit de moteur.</summary>
        public static Vehicle Display(Node3D room, VehicleSpec s, int paint, Vector3 at, float yaw, OwnedVehicle o = null) { var v = new Vehicle { Spec = s, Stock = s, Id = ++nextId, Paint = paint, Name = "Display" + nextId, Position = at, Basis = new Basis(Vector3.Up, -Mathf.DegToRad(yaw)) }; v.Setup(); room.AddChild(v); if (o?.Parts != null) v.Fit(o.Parts); v.Freeze = true; v.CollisionLayer = v.CollisionMask = 0; v.ProcessMode = ProcessModeEnum.Disabled; v.ResetPhysicsInterpolation(); return v; }
        void Setup()
        {
            CollisionLayer = U.Vehicles; CollisionMask = U.World | U.Vehicles; Mass = Spec.Mass; ContactMonitor = true; MaxContactsReported = 3; ContinuousCd = false; CanSleep = false; FreezeMode = FreezeModeEnum.Kinematic; LinearDamp = 0; AngularDamp = .1f; LinearDampMode = AngularDampMode = DampMode.Replace; PhysicsMaterialOverride = new PhysicsMaterial { Friction = .2f, Bounce = .1f };
            float clear = IsBoat ? -.5f : IsAir ? .62f : Spec.WheelRadius * .75f, h = Spec.Height - clear; AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(Spec.Width, h, Spec.Length * .97f) }, Position = new Vector3(0, clear + h * .5f, 0) }); if (IsAir) { if (Spec.Span > 0) AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(Spec.Span * 1.9f, .2f, 1.3f) }, Position = new Vector3(0, Spec.Stall > 40 ? 1.95f : 2.5f, Spec.Stall > 40 ? 1.6f : 0) }); ContinuousCd = true; }
            CenterOfMassMode = CenterOfMassModeEnum.Custom; CenterOfMass = new Vector3(0, IsBoat ? -.1f : IsAir ? 1.2f : Spec.WheelRadius * (Bike ? 1 : .9f), 0); float L = Spec.Length, W = Spec.Width; Inertia = new Vector3(L * L, L * L * 1.05f, W * W + 1) * Mass / 11; visual = new Node3D(); AddChild(visual); Seat = new Node3D(); Eye = new Node3D(); visual.AddChild(Seat); visual.AddChild(Eye); BuildVisual();
        }
        void BuildVisual()
        {
            still = 0; var m = Shape(); gates[0] = gates[1] = null; swing[0] = swing[1] = 0; parts = new Node3D(); visual.AddChild(parts); painted.Clear(); bool rich = m.far != null; MeshInstance3D P(ArrayMesh x, float from = 0, float to = 260) { var i = new MeshInstance3D { Mesh = x, VisibilityRangeBegin = from, VisibilityRangeEnd = to }; parts.AddChild(i); return i; }
            if (rich) { float close = IsAir ? 80 : Close; MeshInstance3D Near(ArrayMesh x) => P(x, 0, close); body = Near(m.body); painted.Add(body); if ((cabin = m.cabin != null ? Near(m.cabin) : null) is MeshInstance3D top) painted.Add(top); painted.Add(P(m.far, close, IsAir ? 1500 : 320)); dash = rim = null; if (helms.TryGetValue(Spec.Id, out var hm)) { helmTilt = hm.Tilt; rim = P(hm.Mesh, 0, 16); rim.Position = hm.At; } for (int i = 0; i < 4; i++) { wheels[i] = null; if (IsBoat || IsAir || Bike && i > 1) continue; wheels[i] = Near(m.wheel); wheels[i].Position = WheelPos(i); } Coat3(); Band(m.far, m.wheel, close); } else {
            shade = four = null; body = P(m.body, 0, IsAir ? 1500 : 260); cabin = m.cabin != null ? P(m.cabin) : null; dash = rim = null; for (int i = 0; i < 4; i++) { wheels[i] = null; if (IsBoat || IsAir || Bike && i > 1) continue; wheels[i] = P(m.wheel); wheels[i].Position = WheelPos(i); } } float L = Spec.Length, W = Spec.Width, H = Spec.Height;
            if (IsAir) Rotors(); // Repère Godot : avant = -z.
            (Seat.Position, Eye.Position) = Spec.Class switch
            {
                VehicleClass.Helicopter => Spec.Armed ? (new Vector3(-.48f, .36f, -3.45f), new Vector3(-.48f, 2.18f, -3.75f)) : (new Vector3(-.36f, -.08f, -.75f), new Vector3(-.36f, 1.76f, -1f)), VehicleClass.Plane => Spec.Armed ? (new Vector3(0, .86f, -2.9f), new Vector3(0, 2.62f, -3.2f)) : (new Vector3(-.27f, .12f, -.75f), new Vector3(-.27f, 1.98f, -1f)),
                VehicleClass.Motorcycle => (new Vector3(0, -.13f, .2f), new Vector3(0, 1.5f, -.05f)), VehicleClass.Boat => (new Vector3(0, -.05f, .5f), new Vector3(0, 1.55f, .2f)), VehicleClass.Truck => (new Vector3(-.5f, .55f, -L * .36f), new Vector3(-.5f, 2.2f, -L * .39f)), VehicleClass.Van => (new Vector3(-.45f, .28f, -L * .2f), new Vector3(-.45f, 1.75f, -L * .23f)), VehicleClass.Bus => (new Vector3(-.65f, .6f, -L * .4f), new Vector3(-.65f, 2.2f, -L * .43f)), VehicleClass.Pickup => (new Vector3(-W * .21f, H - 1.95f, -.17f), new Vector3(-W * .21f, H * .84f, -.37f)), /* cabine courte : assis plus près du volant */ VehicleClass.Buggy when rich => (new Vector3(-.27f, H - 1.95f, .12f), new Vector3(-.27f, H * .84f, .05f)), _ => (new Vector3(-W * .21f, H - 1.95f, .15f), new Vector3(-W * .21f, H * .84f, -.05f))
            };
            if (Mold.Of(Spec.Id) is { } cast) { var p = Seat.Position; float ey = Eye.Position.Y; if (cast.Inner != null) { p.X = cast.HelmAt.X; p.Y = Spec.Class is VehicleClass.Truck or VehicleClass.Van ? cast.Cushion - .92f : Mathf.Min(H - 1.95f, cast.Cushion - .90f); ey = p.Y + 1.72f; } Seat.Position = new Vector3(p.X, p.Y, -cast.Seat); Eye.Position = new Vector3(p.X, Mathf.Min(ey, cast.Yt - .07f), -cast.Seat - .2f); }
            if (Fitted != null) { Dress(Tune.Drop); Seat.Position += Vector3.Down * Tune.Drop; Eye.Position += Vector3.Down * Tune.Drop; }
        }
        /// <summary>Distance à laquelle le modèle détaillé laisse place à la version légère.</summary>
        const float Close = 46; readonly List<MeshInstance3D> painted = new(); ShaderMaterial coat; Vector4 lit;
        (ArrayMesh body, ArrayMesh cabin, ArrayMesh wheel, ArrayMesh far) Shape()
        {
            string key = Key(); plan = Fitted; if (meshes.TryGetValue(key, out var m)) return m; if (IsAir) { var r = Craft(Spec, Catalog.Paints[Paint % 8]); m = (r.Body, null, null, r.Far); } else if (Art.Rich) { var r = Rich(Spec); m = (r.Body, r.Cabin, r.Wheel, r.Far); } else { var (b, c, w) = Shapes(Spec, Hue); m = (b, c, w, null); } return meshes[key] = m;
        }
        /// <summary>Teinte de carrosserie : la police la note.</summary>
        public int PaintHue => Hue;
        int Hue => Spec.Livery >= 0 ? Spec.Livery : Tuning.Get(Fitted, Part.Color) >= 0 ? Tuning.ToneRgb[Got(Part.Color)] : Catalog.Paints[Paint % 8];
        /// <summary>Teinte de la carrosserie et numéro : des valeurs propres à ce véhicule, sur un modèle partagé.</summary>
        void Coat3() { var c = Art.Rgb(Hue).SrgbToLinear(); coat = (ShaderMaterial)Art.Car.Duplicate(); coat.SetShaderParameter("paint", new Vector3(c.R, c.G, c.B)); coat.SetShaderParameter("tag", (float)(Id % 977)); coat.SetShaderParameter("lamps", lit); Finish4(); foreach (var i in painted) if (i.GetSurfaceOverrideMaterialCount() > 0) i.SetSurfaceOverrideMaterial(0, coat); }
        /// <summary>Feux : freins, clignotant, phares, gyrophare. N'écrit que si quelque chose change.</summary>
        void Signal(float brake, float turn, float head, float beacon) { var v = new Vector4(brake, turn, head, beacon); if (v == lit) return; lit = v; coat?.SetShaderParameter("lamps", v); }
        Vector3 WheelPos(int i) => Bike ? new Vector3(0, Spec.WheelRadius, (i == 0 ? -.36f : .36f) * Spec.Length) : new Vector3((i % 2 == 0 ? -1 : 1) * (Spec.Width * .5f - .12f), Spec.WheelRadius, (i < 2 ? -.31f : .31f) * Spec.Length);
        /// <summary>Vide les modèles gardés en mémoire.</summary>
        /// <summary>Forme de la carrosserie, pour la voiture fantôme.</summary>
        public ArrayMesh Shell => meshes.TryGetValue(Key(), out var m) ? m.body : null;
        public static void Forget() { meshes.Clear(); crews.Clear(); helms.Clear(); cuts.Clear(); posts.Clear(); whirls.Clear(); }
        public void Repaint(int paint) { if (paint != Paint && Fitted != null) { Fitted[(int)Part.Color] = -1; if (Owned != null) Owned.Parts = Fitted; } Paint = paint; if (Owned != null) Owned.Paint = paint; parts.QueueFree(); own = null; BuildVisual(); Board(); }
        /// <summary>Garde le véhicule en état de rouler : un duel ne s'arrête pas sur une tôle froissée.</summary>
        public void Spare() { if (!Wrecked && Health < 60) Health = 60; }
        public void Repair() { Punctured = false; Health = 100; Wrecked = Charred = false; Burn = 0; Repaint(Paint); if (smoke != null) smoke.Emitting = false; }
        public void SetInterior(bool on)
        {
            if (painted.Count > 0) return; /* habitacle réel : rien à remplacer */ if (cabin != null) cabin.Visible = !on; if (!on) { if (dash != null) dash.Visible = false; return; }
            if (dash == null && !Bike && !IsAir)
            {
                var k = new MeshKit(); var e = Eye.Position; e.Z = -e.Z; float w = Spec.Width * .43f, roof = Mathf.Max(Spec.Height - .06f, e.Y + .22f); k.Box(new Vector3(0, e.Y - .4f, e.Z + .72f), new Vector3(w * 2, .24f, .42f), 0x2A2E32); k.Box(new Vector3(e.X, e.Y - .25f, e.Z + .6f), new Vector3(.34f, .1f, .08f), 0x121417); k.Box(new Vector3(e.X, e.Y - .25f, e.Z + .555f), new Vector3(.26f, .06f, .02f), 0x7FE0D0, true);
                if (!IsBoat) { foreach (int q in new[] { -1, 1 }) k.Tube(new Vector3(q * w, e.Y - .3f, e.Z + .95f), new Vector3(q * w * .85f, roof, e.Z + .3f), .035f, .035f, 0x1A1D20, 6); k.Box(new Vector3(0, e.Y - .42f, e.Z - .1f), new Vector3(w * 2.05f, .2f, 1.9f), 0x24282C); k.Box(new Vector3(0, roof, e.Z - .2f), new Vector3(w * 1.8f, .05f, 1), 0x3A3F44); } dash = k.Spawn("Dash", parts, false);
                var h = new MeshKit(); for (int i = 0; i < 14; i++) { float a = i * Mathf.Pi / 7, b = (i + 1) * Mathf.Pi / 7; h.Tube(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * .15f, new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0) * .15f, .016f, .016f, 0x15171A, 5, false); } h.Box(Vector3.Zero, new Vector3(.28f, .035f, .02f), 0x15171A); rim = h.Spawn("Rim", dash, false); rim.Position = new Vector3(e.X, e.Y - .19f, -(e.Z + .47f));
            }
            if (dash != null) dash.Visible = true;
        }

        // ---- Conduite --------------------------------------------------------
        /// <summary>Libre : la physique décide. Sinon le véhicule est figé (trafic, stationnement).</summary>
        /// <summary>Pneus crevés par une herse, jusqu'à la prochaine réparation.</summary>
        public bool Punctured;
        /// <summary>Garde la physique active : adversaire de course, voiture de police à l'arrêt.</summary>
        public void Rouse() { idle = 0; if (Freeze && Remote == null && Rail == null) Loose(true); }
        void Loose(bool free, float speed = 0) { idle = 0; Freeze = !free; if (free) { LinearVelocity = -GlobalBasis.Z * speed; AngularVelocity = Vector3.Zero; before = LinearVelocity; } }
        public void SetRail(RouteFollower r) { if (Rail == null) railSpeed = 0; Rail = r; Loose(r == null); }
        public void TakeWheel() { if (Fallen) Raise(); float s = Rail != null ? railSpeed : 0; Rail = Lost = null; Loose(righting <= 0, s); PlayerDriven = true; Throttle = Steer = BrakeInput = 0; if (!IsAir && !IsBoat && !Bike && Health > 0) Sfx.TakeOnce("ignition", .45f, (float)GD.RandRange(.95, 1.05), Sfx.Engines); Crew(-1); Stick = Lift = 0; Trigger = false; if (!IsAir && !IsBoat) { engine ??= Sfx.Loop(this, Motor.Layer(Motor.Of(this), 0).W, Sfx.Engines); growl ??= Sfx.Loop(this, Motor.Layer(Motor.Of(this), 1).W, Sfx.Engines); } else if (IsBoat) engine ??= Sfx.Loop(this, Sfx.Real("boat", () => Sfx.EngineLoop), Sfx.Engines); }
        public void Release() { PlayerDriven = false; Throttle = Steer = Stick = Lift = 0; Trigger = false; Handbrake = false; BrakeInput = 1; gas = 0; foreach (var a in new[] { engine, growl, scream, tyres, gust }) if (a != null) Sfx.Volume(a, 0); push = squeal = 0; /* toutes les couches : le haut régime resterait sinon bloqué */ SetInterior(false); }
        /// <summary>Peur du conducteur (s) : il file. Feu à bord : compte à rebours avant l'explosion.</summary>
        public float Scared, Burn; public bool Charred;
        /// <summary>Touché par une balle ou par un souffle. À bout, il prend feu puis explose.</summary>
        public void Shot(float damage) { if (Charred || Remote != null) return; Scared = 8; if (Rail == null && Freeze && !IsBoat) idle = 0; Damage(damage * .34f); if (Health <= 0 && Burn <= 0) Burn = PlayerDriven ? 4.5f : 3; }
        /// <summary>Reçoit une poussée (changement de vitesse, m/s).</summary>
        public void Shove(Vector3 dv) { if (Remote != null) return; Knock(); if (Freeze) Loose(true); LinearVelocity += dv; AngularVelocity += new Vector3(dv.Z, 0, -dv.X) * .12f; before = LinearVelocity; }
        void Smoulder(float dt)
        {
            if (Scared > 0) Scared -= dt; if (Burn <= 0 || Charred || (Burn -= dt) > 0) return; Charred = true; Health = 0; Wrecked = true; var g = Game.I; bool mine = PlayerDriven || g.Guns.Hot > 0; if (PlayerDriven) g.Player.Hurt(200); Crew(-1); g.Guns.Blast(GlobalPosition + Vector3.Up * .5f, 9, 85, mine, this); Shove(Vector3.Up * 4); if (coat != null) { coat.SetShaderParameter("paint", new Vector3(.012f, .011f, .01f)); Signal(0, 0, 0, 0); }
        }
        /// <summary>Quitte la circulation et freine sur place, sans conducteur désigné.</summary>
        public void Halt() { float s = Rail != null ? railSpeed : Speed; Rail = Lost = null; Loose(true, s); Throttle = Steer = 0; BrakeInput = 1; Handbrake = false; }
        /// <summary>Immobilise le véhicule là où il est.</summary>
        public void Hush() { if (!IsBoat) Loose(false); }
        public void Knock() { if (Rail == null) return; float s = railSpeed; Lost = Rail; Rest = 0; Rail = null; Loose(true, s); Throttle = 0; BrakeInput = .6f; }
        int lay; Vector2 slope;
        public void MoveRail(float target, float dt)
        {
            slowing = target < railSpeed - .4f || railSpeed < .3f && target < .3f; railSpeed = Mathf.MoveToward(railSpeed, target, dt * (target < railSpeed ? 9 : Job && Scared > 0 ? 6.5f : 3)); Rail.Advance(railSpeed * dt); var p = U.V(Rail.Pos, U.GroundY(Rail.Pos, Rail.Level + .3f)); var t = GlobalTransform; float yaw = U.Yaw(Rail.Dir); steerNow = Mathf.MoveToward(steerNow, Mathf.Clamp(U.Delta(U.Yaw(t.Basis), yaw) * .8f, -34, 34), dt * 90);
            // Pente sous les roues : à chaque pas de près, un pas sur trois au loin, où l'on ne verrait pas la différence.
            if (lay++ % 3 == 0 || Game.I?.Cam is not { } eye || eye.GlobalPosition.DistanceSquaredTo(t.Origin) < 60 * 60) slope = U.Slope(Rail.Pos, yaw, Spec.Length * .31f, Spec.Width * .4f, Rail.Level + .3f); t = new Transform3D(t.Basis.Orthonormalized().Slerp(U.Lean(yaw, slope), U.Exp(1 + railSpeed * .5f, dt)).Orthonormalized(), t.Origin.Lerp(p, U.Exp(9, dt))); GlobalTransform = t; Spot = U.P(t.Origin); High = t.Origin.Y; Nose = U.P(-t.Basis.Z); Brisk = railSpeed;
        }

        public override void _IntegrateForces(PhysicsDirectBodyState3D s)
        {
            float dt = s.Step; if (Freeze || dt <= 0) return; /* premier état, avant tout pas de physique : durée nulle */ Impacts(s); before = s.LinearVelocity; if (Fallen) { Skid3(s, dt); return; } if (IsBoat) { Float(s); return; } if (IsAir) { Fly(s); return; }
            long m0 = Meter.Go(); Roll4(s, dt); Meter.End(Meter.Of.Roll4, m0);
        }
        /// <summary>Accélération angulaire (rad/s²), indépendante de la forme du véhicule.</summary>
        static void Twist(PhysicsDirectBodyState3D s, Vector3 acc) => s.AngularVelocity += acc * s.Step;
        void Float(PhysicsDirectBodyState3D s)
        {
            var t = s.Transform; var com = t * CenterOfMass; Vector3 vel = s.LinearVelocity; int wet = 0; float time = Time.GetTicksMsec() / 1000f;
            for (int i = 0; i < 4; i++)
            {
                var p = t * new Vector3((i % 2 == 0 ? -1 : 1) * Spec.Width * .4f, -.5f, (i < 2 ? -1 : 1) * Spec.Length * .38f); float d = City.SeaLevel + Mathf.Sin(time * 1.3f + p.X * .22f + p.Z * .17f) * .13f - p.Y; if (d <= 0) continue; wet++; float vy = (vel + s.AngularVelocity.Cross(p - com)).Y; s.ApplyForce(Vector3.Up * (Mathf.Min(d, 1.4f) * Mass * 9.81f / 4 / .42f - vy * Mass * .7f), p - t.Origin);
            }
            if (wet == 0) return; Vector3 fw = -t.Basis.Z, flat = new Vector3(fw.X, 0, fw.Z).Normalized(); float f = vel.Dot(fw), side = vel.Dot(t.Basis.X); if (Health > 0) s.ApplyCentralForce(flat * (Throttle * Spec.Accel * Boost * (Throttle < 0 ? .4f : 1) * Mathf.Clamp(1 - Mathf.Max(0, f) / (Spec.TopSpeed * Boost), 0, 1)) * Mass);
            s.ApplyCentralForce((-t.Basis.X * side * 1.6f - flat * f * (.1f + BrakeInput * .8f)) * Mass); Twist(s, Vector3.Down * (Steer * Mathf.Clamp(f * .22f, -1.5f, 2.2f)) - s.AngularVelocity * 1.4f);
        }

        void Impacts(PhysicsDirectBodyState3D s)
        {
            cool -= s.Step; if (cool > 0 || pending != null || s.GetContactCount() == 0) return; Vector3 dv = s.LinearVelocity - before; for (int i = 0; i < s.GetContactCount(); i++)
            {
                var n = s.GetContactLocalNormal(i); if (Mathf.Abs(n.Y) > .75f && (!IsAir || Mathf.Abs(dv.Dot(n)) < 5)) continue; var o = s.GetContactColliderObject(i) as Vehicle; float hit = Mathf.Abs(dv.Dot(n)); if (o != null) hit = Mathf.Max(hit, Mathf.Abs((before - (o.Remote != null ? o.pace : o.before * (o.Freeze ? 0 : 1))).Dot(n)) * .8f); if (o != null && PlayerDriven && o.Freeze && o.Rail == null && o.Remote == null && Mathf.Abs(Throttle) > .3f) nudge = o; if (hit < 2.5f) continue; if (o == null && !IsAir) { var at = s.GetContactLocalPosition(i); if (at.Y - U.GroundY(at) < .1f) continue; /* frotte la chaussée : freinage appuyé, bosse */ } if (o?.Remote != null) Share(s, o, n); pending = (o, s.GetContactLocalPosition(i), n, hit); cool = .35f; return;
            }
        }
        public override void _PhysicsProcess(double d)
        {
            Recover3((float)d); Roll3((float)d); Smoulder((float)d); if (nudge != null) { if (IsInstanceValid(nudge) && nudge.Freeze && nudge.Rail == null) { nudge.Loose(true); if (!nudge.Manned) nudge.BrakeInput = .15f; } nudge = null; } /* une voiture garée se laisse pousser */ if (!Freeze && idle > 1.5f) Loose(false); if (pending is not { } c) return; pending = null; if (c.other != null) { if (c.other.Rail != null) c.other.Knock(); else if (c.other.Freeze && c.other.Remote == null) c.other.Loose(true); if (c.other.Freeze == false && c.hit > 3) { c.other.TakeHit(c.at, -c.normal, c.hit); c.other.Aftermath(this, c.at, -c.normal, c.hit); } }
            TakeHit(c.at, c.normal, c.hit); if (c.hit >= 3) Crashed?.Invoke(this, c.other, c.hit); Aftermath(c.other, c.at, c.normal, c.hit);
        }
        void TakeHit(Vector3 at, Vector3 n, float hit) { if (hit < 3) return; if (Remote == null && IsAir && hit > 12) Smash(hit); if (Remote == null) Damage((IsAir ? (hit - 3) * 4.5f : Mathf.Max(0, hit - 5)) * /* une voiture encaisse : 23 % à 100 km/h dans un mur */ (Spec.Class is VehicleClass.Truck or VehicleClass.Bus ? .5f : 1)); Dent(at, n, Mathf.Min(.24f, hit * .011f)); Sfx.Crash(at, hit / 18); }
        public void Damage(float d)
        {
            Health = Mathf.Max(0, Health - d); if (Health <= 0) Wrecked = true; if (Health > 45) return;
            if (smoke == null) { smoke = new CpuParticles3D { Amount = 22, Lifetime = 1.6, LocalCoords = false, Direction = Vector3.Up, Spread = 16, InitialVelocityMin = 1, InitialVelocityMax = 1.8f, Gravity = Vector3.Up * .6f, ScaleAmountMin = .5f, ScaleAmountMax = 1.2f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = new Vector3(0, Spec.Height * .6f, -Spec.Length * .38f), Mesh = Fx.Flake(), ColorRamp = new Gradient { Offsets = new[] { 0f, .3f, 1f }, Colors = new[] { new Color(.16f, .16f, .17f, 0), new Color(.2f, .2f, .21f, .42f), new Color(.36f, .36f, .37f, 0) } } }; visual.CallDeferred(Node.MethodName.AddChild, smoke); } smoke.Emitting = true;
        }
        /// <summary>Enfonce la tôle autour du choc, sur une copie du maillage propre à ce véhicule.</summary>
        void Dent(Vector3 at, Vector3 normal, float depth)
        {
            var src = own ?? Shape().body; var inv = visual.GlobalTransform.AffineInverse(); Vector3 p = inv * at, n = (inv.Basis * normal).Normalized(); var bent = new ArrayMesh();
            for (int s = 0; s < src.GetSurfaceCount(); s++)
            {
                var a = src.SurfaceGetArrays(s); var v = (Vector3[])a[(int)Mesh.ArrayType.Vertex]; for (int i = 0; i < v.Length; i++) { float d = v[i].DistanceTo(p); if (d < 1.25f) v[i] += n * (depth * (1 - d / 1.25f)) + new Vector3(Mathf.Sin(v[i].Z * 9), Mathf.Sin(v[i].X * 11), 0) * depth * .12f; }
                a[(int)Mesh.ArrayType.Vertex] = v; bent.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a, null, null, (Mesh.ArrayFormat)((long)src.SurfaceGetFormat(s) & 0xFFFL << (int)Mesh.ArrayFormat.FormatCustomBase)); bent.SurfaceSetMaterial(s, src.SurfaceGetMaterial(s));
            }
            own = bent; body.Mesh = own;
        }
        public void SetSiren(bool on, bool loud = true)
        {
            if (on && siren == null) { siren = new AudioStreamPlayer3D { Bus = Sfx.Effects, Stream = Sfx.Siren, MaxDistance = 140, UnitSize = 14, VolumeDb = -6 }; AddChild(siren); OmniLight3D L(float x, Color c) { var l = new OmniLight3D { LightColor = c, OmniRange = 11, LightEnergy = 4, Position = new Vector3(x, Spec.Height + .5f, 0) }; visual.AddChild(l); return l; } red = L(-.4f, Colors.Red); blue = L(.4f, new Color(.2f, .4f, 1)); }
            if (siren == null) return; if ((on && loud) != siren.Playing) { if (on && loud) siren.Play(); else siren.Stop(); } bool f = Time.GetTicksMsec() / 166 % 2 == 0; red.Visible = on && f; blue.Visible = on && !f;
        }
        /// <summary>Les jantes ne sont décorées que d'un côté : celles de gauche sont retournées.</summary>
        static readonly Basis Flip = new(Vector3.Up, Mathf.Pi);
        public override void _Process(double dd) { long m0 = Meter.Go(); Show(dd); Meter.End(Meter.Of.Vehicle, m0); }
        float still;
        /// <summary>Garée, vide, portières closes : rien ne bougera tant que l'on n'y touche pas.</summary>
        bool Parked => Rail == null && !PlayerDriven && Remote == null && Lost == null && !IsAir && !(crew >= 0 && aboard) && gates[0] == null && gates[1] == null && ajar[0] == 0 && ajar[1] == 0 && (siren == null || !siren.Playing) && Freeze;
        void Show(double dd)
        {
            Dress3(); float dt = (float)dd; if (!Parked) still = 0; else if ((still += dt) > 3) return; float f = Forward; spin = Mathf.PosMod(spin + f / Mathf.Max(.1f, Spec.WheelRadius) * dt, Mathf.Tau); Sway(dt); Rubber(dt); Lights(); Doors(dt); if (IsAir) Whirling(dt);
            // Trop loin pour les voir : les roues ne sont plus dessinées une à une.
            if (!PlayerDriven && painted.Count > 0 && Game.I?.Cam is { } eye && eye.GlobalPosition.DistanceSquaredTo(GlobalPosition) > (Close + 14) * (Close + 14)) { if (lamp != null) lamp.Visible = false; return; }
            Pose4();
            if (rim != null) rim.Basis = painted.Count > 0 ? new Basis(Vector3.Right, -helmTilt) * new Basis(Vector3.Back, -Mathf.DegToRad(steerNow * 4)) : Basis.FromEuler(new Vector3(-.35f, 0, -Mathf.DegToRad(steerNow * 4))); if (!PlayerDriven) { if (lamp != null) lamp.Visible = false; return; }
            if (Tune != Plain) Pops(dt); Voice(dt);
            bool night = Dark; if (night && lamp == null) { lamp = new SpotLight3D { SpotRange = 48, SpotAngle = 31, LightEnergy = 9, LightColor = new Color(1, .95f, .82f), Position = Lamps(Spec).Head is { } at ? new Vector3(0, at.Y - (Fitted != null ? Tune.Drop : 0), at.Z - .12f) : new Vector3(0, Spec.Height * .5f, -Spec.Length * .5f), RotationDegrees = new Vector3(-6, 0, 0) }; visual.AddChild(lamp); } if (lamp != null) lamp.Visible = night;
        }
    }
}
