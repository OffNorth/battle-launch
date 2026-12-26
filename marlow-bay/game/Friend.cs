using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Un autre joueur, tel qu'on le voit ici : son personnage, son véhicule, ce qu'il dit.</summary>
    public sealed partial class Friend : Node3D
    {
        static readonly int[] Tones = { 0x5AC8FA, 0xFF9F5A, 0xA8E05F, 0xF277C6, 0xFFD84D, 0xB69CFF, 0x5FE0C0, 0xFF7A6B };
        Game g; public int Id, Nick, Beaten; public string Title => Core.Nick.Of(Nick); public Color Tone => Art.Rgb(Tones[Id % 8]); public readonly Track Track = new(); public Human Look; public Vehicle Car; public int CarId; public Snap Now; public bool Here { get; private set; } public string Line = ""; public float LineT, Wave; int outfit = -1, persona = -1; Node3D canopy; float budget = 250, made; Vehicle seat; public float BoomT, DownT, SayT, KnockT;
        /// <summary>Vrai si le dernier message de ce genre remonte à plus de `gap` secondes : personne ne peut nous en inonder.</summary>
        public bool Often(ref float t, float gap) { if (t > 0) return false; t = gap; return true; }
        public P2 Pos => U.P(GlobalPosition); static bool Ok(Vehicle v) => v != null && IsInstanceValid(v) && !v.IsQueuedForDeletion();
        /// <summary>Véhicule où il se trouve, le sien ou celui d'un autre joueur.</summary>
        public Vehicle Ride => Ok(seat) ? seat : null; public bool Upright => Here && Ride == null && Now.Health > 0;
        public static Friend Create(Game g, int id, int nick) { var f = new Friend { g = g, Id = id, Nick = nick, Name = "Friend" + id, Visible = false }; g.Population.AddChild(f); f.Look = Human.Create(f); return f; }
        public void Say(int k) { if (k < 0 || k >= Talk.Lines.Length) return; Line = Talk.Lines[k]; LineT = 5; Wave = 2.2f; g.Hud.Toast(Title + ": " + Line); }
        public void Redress() { outfit = -1; Look.Rearm(); }

        public void Show(float dt, double t)
        {
            if (LineT > 0) LineT -= dt; if (Wave > 0) Wave -= dt; budget = Mathf.Min(250, budget + dt * 220); made -= dt; BoomT -= dt; DownT -= dt; SayT -= dt; KnockT -= dt; if (!Track.Sample(t, out var s)) return; bool first = !Here; Here = Visible = true; Now = s; if (outfit != s.Outfit || persona != s.Persona) { outfit = s.Outfit; persona = s.Persona; if (body != null) Look.WearMe(body); else Look.WearOutfit(Catalog.Outfits[outfit], persona); }
            if (s.Car > 0) { var spec = Catalog.Vehicles[s.Car - 1]; if (!Ok(Car) || CarId != s.CarId || Car.Stock != spec) Drive(spec, s); if (Car != null) { if (Car.Paint != s.Paint && made < 0) { made = .5f; Car.Repaint(s.Paint); } Car.Follow(s); } } else if (Car != null) StepOut(); Escort(t);
            int k = -1; seat = Car; if (s.RideOf > 0) { seat = g.Online.CarOf(s.RideOf); k = s.Seat; } string arm = null; var o = GlobalPosition;
            if (Ok(seat)) { GlobalTransform = seat.Place(k); Look.Pose = Pose.Sit; Look.Speed = 0; Look.Grip = k < 0 ? seat.Hands : seat.Legs(k); Look.Aiming = false; Look.Hands = null; }
            else
            {
                seat = null; GlobalTransform = new Transform3D(new Basis(Vector3.Up, -Mathf.DegToRad(s.Yaw)), new Vector3(s.X, s.Y, s.Z)); bool air = s.Has(Mark3.Falling); float up = dt > 0 && !first ? (s.Y - o.Y) / dt : 0; bool high = s.Y - U.GroundY(new Vector3(s.X, s.Y, s.Z)) > .16f; if (s.Has(Mark3.Working) && s.Speed < .3f) Look.Act = "use"; else if (Look.Act == "use") Look.Act = null; if (s.Has(Mark3.Indoors)) high = false; Look.Air = !s.Has(Mark3.Swimming) && (air || high && (Look.Air || Mathf.Abs(up) > 2.4f) && Mathf.Abs(up) < 60); if (Look.Air) Look.Rise = air ? -3 : up; Look.Grip = null; Look.Speed = air || s.Has(Mark3.Swimming) && s.Speed < .3f ? 0 : s.Speed; Look.Pose = s.Health <= 0 ? Pose.Down : s.Has(Mark3.Swimming) ? Pose.Swim : Wave > 0 && s.Speed < .3f && s.Weapon == 0 ? Pose.Wave : Pose.Move; if (s.Weapon > 0 && s.Health > 0) arm = Arsenal.All[s.Weapon - 1].Id; Look.Aiming = s.Has(Mark3.Aiming); Look.AimPitch = s.Pitch;
            }
            if (Look.Armed != arm) Look.Arm(arm); bool sail = s.Has(Mark3.Canopy) && seat == null; if (sail != (canopy != null)) { if (sail) AddChild(canopy = Player.Sail()); else { canopy.QueueFree(); canopy = null; Look.Hands = null; } } if (sail) Look.Hands = new People.Hold { L = new Vector3(-.27f, 1.95f, -.12f), R = new Vector3(.27f, 1.95f, -.12f) }; if (first || o.DistanceTo(GlobalPosition) > 12) ResetPhysicsInterpolation();
        }
        void Drive(VehicleSpec spec, in Snap s)
        {
            if (Ok(Car)) StepOut(); Car = null; if (made > 0) return; /* au plus deux véhicules par seconde */ made = .5f; CarId = s.CarId; foreach (var v in g.Population.Loose) if (Ok(v) && v.TagWho == Id && v.TagId == CarId && v.Stock == spec && !v.PlayerDriven) { Car = v; break; } if (Car != null) g.Population.Loose.Remove(Car); else Car = Vehicle.Create(g.Population, spec, s.Paint, new Vector3(s.X, s.Y, s.Z), s.Yaw); Car.Lend(this); Tune();
        }
        /// <summary>Descendu de voiture : elle reste là où elle est.</summary>
        void StepOut() { var v = Car; Car = null; if (!Ok(v)) return; v.Quit(Id, CarId); int kept = 0; for (int i = g.Population.Loose.Count - 1; i >= 0; i--) { var x = g.Population.Loose[i]; if (Ok(x) && x.TagWho == Id && !x.PlayerDriven && ++kept > 2) { g.Population.Loose.RemoveAt(i); x.QueueFree(); } } g.Population.Loose.Add(v); if (g.Player.Lift == v) g.Player.Hopoff(); }
        /// <summary>Il a quitté la partie : tout ce qui est à lui disparaît.</summary>
        public void Vanish() { Disband(); if (Ok(Car)) { if (g.Player.Lift == Car) g.Player.Hopoff(); Car.QueueFree(); } Car = null; for (int i = g.Population.Loose.Count - 1; i >= 0; i--) { var v = g.Population.Loose[i]; if (Ok(v) && v.TagWho == Id && !v.PlayerDriven) { g.Population.Loose.RemoveAt(i); v.QueueFree(); } } QueueFree(); }

        /// <summary>Son coup de feu : bruit, éclair, traînée, et les passants d'ici s'enfuient.</summary>
        public void Fired(int gun, Vector3 end)
        {
            if (!Here) return; bool ship = gun == Arsenal.All.Length; var s = Arsenal.All[ship ? 3 : gun]; var from = ship && Ok(Car) ? Car.GlobalTransform * new Vector3(0, Car.Spec.Heli ? .92f : 1.55f, -Car.Spec.Length * .5f - .9f) : Look.Muzzle; if (from.DistanceTo(end) > 600) return; var d = (end - from).Normalized(); Look.Recoil(s.Kick); g.Fx.Tracer(from, end); g.Fx.Muzzle(from, d.LengthSquared() > .5f ? d : -GlobalBasis.Z, ship ? 1.5f : s.Pellets > 1 ? 1.6f : 1); Sfx.Shot(s.Id, from); g.Fx.Puff(end, -d, new Color(.62f, .58f, .5f)); g.Population.Panic(from, 45, 7);
        }
        /// <summary>Accepte des dégâts venant de lui, dans la limite de ce qu'une arme peut faire.</summary>
        public float Allow(float dmg) { dmg = Mathf.Min(dmg, budget); budget -= dmg; return dmg; }
    }
}
