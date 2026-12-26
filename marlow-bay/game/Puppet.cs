using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Véhicule conduit par un autre joueur : placé d'après ses messages. Ses chocs et ses dégâts sont comptés chez lui.</summary>
    public sealed partial class Vehicle
    {
        public Friend Remote; /// <summary>Véhicule laissé là par un joueur : lequel, et son numéro chez lui. S'il est repris, on le lui dit.</summary>
        public int TagWho, TagId; Vector3 pace; AudioStreamPlayer3D purr; float purrGas; public float Helm => Mathf.Clamp(steerNow / 45, -1, 1);
        public bool Usable => Remote == null;
        public void Lend(Friend f) { Remote = f; TagWho = TagId = 0; Rail = Lost = null; Throttle = Steer = 0; Loose(false); Crew(-1); pace = Vector3.Zero; }
        public void Follow(in Snap s)
        {
            if (!Freeze) Loose(false); var to = new Vector3(s.X, s.Y, s.Z); bool far = GlobalPosition.DistanceTo(to) > 30; GlobalTransform = new Transform3D(new Basis(new Quaternion(s.Qx, s.Qy, s.Qz, s.Qw)), to); if (far) ResetPhysicsInterpolation(); pace = new Vector3(s.Vx, s.Vy, s.Vz); steerNow = s.Steer * 45; purrGas = Mathf.Abs(s.Gas); slowing = s.Has(Mark3.Braking); if (IsAir) Power = Mathf.Clamp(s.Gas, 0, 1);
            if (Mathf.Abs(Health - s.CarHealth) > .6f || s.CarHealth <= 0) { float was = Health; Health = s.CarHealth; if (Health <= 45 && Health < was) Damage(0); else if (Health > 45 && smoke != null) smoke.Emitting = false; } if (IsAir) return;
            if (purr == null) { purr = new AudioStreamPlayer3D { Bus = Sfx.Engines, Stream = IsBoat ? Sfx.Real("boat", () => Sfx.EngineLoop) : Motor.Layer(Motor.Of(this), 1).W, MaxDistance = 90, UnitSize = 7, VolumeDb = -80 }; AddChild(purr); purr.Play(); } float gear = Mathf.PosMod(pace.Length() / Spec.TopSpeed * 4.6f, 1); purr.PitchScale = Mathf.Max(.1f, Mathf.Lerp(purr.PitchScale, IsBoat ? .5f + gear * .5f + purrGas * .2f : Motor.Rpm(Motor.Of(this), .1f + gear * .6f + purrGas * .1f) / Motor.Layer(Motor.Of(this), 1).Rpm, .12f)); purr.VolumeDb = Health <= 0 ? -80 : Mathf.LinearToDb(.25f + purrGas * .2f);
        }
        /// <summary>L'autre joueur est descendu : le véhicule redevient un objet de cette ville, prenable par n'importe qui.</summary>
        public void Quit(int who, int id) { Remote = null; TagWho = who; TagId = id; slowing = false; if (purr != null) { purr.QueueFree(); purr = null; } steerNow = 0; BrakeInput = 1; var go = pace; pace = Vector3.Zero; Loose(true); LinearVelocity = before = go; if (Bike && go.Length() > 7) { Remember3(); Tip(GlobalBasis.X, 5); LinearVelocity = go; } /* on ne descend pas d'une moto lancée : son pilote est tombé */ }
        /// <summary>Épave noircie, sans rejouer l'explosion.</summary>
        public void Char() { if (Charred) return; Charred = Wrecked = true; Health = 0; if (coat != null) { coat.SetShaderParameter("paint", new Vector3(.012f, .011f, .01f)); Signal(0, 0, 0, 0); } Damage(0); }

        // ---- Passagers ------------------------------------------------------------------
        /// <summary>Nombre de places pour des amis, conducteur non compris.</summary>
        public int Guests2 => Spec.Class switch { VehicleClass.Bus => 7, VehicleClass.Compact or VehicleClass.Suv or VehicleClass.Classic or VehicleClass.Police => 3, VehicleClass.Plane when Spec.Armed => 0, _ => 1 };
        /// <summary>Place du conducteur (-1) ou d'un passager, dans le monde.</summary>
        public Transform3D Place(int k)
        {
            var s = Seat.Position; if (k >= 0) s = Spec.Class switch { VehicleClass.Bus => new Vector3(k % 2 == 0 ? .97f : -.97f, 1.42f - Hips, Spec.Length * .5f - 5.15f + k / 2 * .86f), VehicleClass.Motorcycle => s + new Vector3(0, .05f, .6f), _ => k == 0 ? s.X == 0 ? s + new Vector3(.5f, 0, 0) : s * new Vector3(-1, 1, 1) : new Vector3(k == 1 ? -s.X : s.X, s.Y, s.Z + .92f) };
            return (visual.GlobalTransform * new Transform3D(Basis.Identity, s)).Orthonormalized();
        }
    }

    /// <summary>Le joueur passager d'un autre joueur.</summary>
    public sealed partial class Player
    {
        public Vehicle Lift { get; private set; } public Friend Pilot { get; private set; } public int LiftSeat { get; private set; }
        /// <summary>Véhicule où l'on se trouve, au volant ou non.</summary>
        public Vehicle Aboard => Car ?? Lift;
        public void Hop(Friend f, int seat) { Lift = f.Car; Pilot = f; LiftSeat = seat; Look.Force = null; shape.Disabled = true; flat = Velocity = Vector3.Zero; }
        bool Riding() { if (Lift == null) return false; if (!IsInstanceValid(Lift) || Lift.IsQueuedForDeletion() || Lift.Remote != Pilot || Lift.Charred) { Hopoff(); return false; } GlobalTransform = Lift.Place(LiftSeat); Look.Speed = 0; Look.Pose = Pose.Sit; Look.Grip = Lift.Legs(LiftSeat); return true; }
        /// <summary>Descend à côté du véhicule ; en l'air, saute en parachute.</summary>
        public void Hopoff()
        {
            var v = Lift; Lift = null; Pilot = null; shape.Disabled = Car != null; if (v == null || !IsInstanceValid(v)) { Teleport(GlobalPosition + Vector3.Up * .3f); return; } var b = v.GlobalBasis; bool high = v.IsAir && v.Alt > 6; var speed = v.LinearVelocity; float yaw = U.Yaw(b); var o = v.GlobalPosition; float side = v.Spec.Width * .5f + (high ? 1.6f : .7f), along = v.Spec.Length * .5f + .7f; var at = o + Vector3.Up * v.Spec.Height; var cap = new CapsuleShape3D { Radius = .28f, Height = 1.6f };
            foreach (var d in new[] { b.X * side, -b.X * side, b.Z * along, -b.Z * along }) { var c = o + d + Vector3.Up * .4f; if (GetWorld3D().DirectSpaceState.IntersectShape(new PhysicsShapeQueryParameters3D { Shape = cap, Transform = new Transform3D(Basis.Identity, c + Vector3.Up * .9f), CollisionMask = U.World | U.Vehicles }, 1).Count == 0) { at = c; break; } }
            GlobalBasis = new Basis(Vector3.Up, -Mathf.DegToRad(yaw)); Teleport(at); if (high) Bail(v.Speed * -b.Z * .7f);
        }
    }
}
