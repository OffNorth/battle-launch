using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Donne un corps aux habitants proches, gère la circulation et les voitures garées.</summary>
    public sealed partial class Population : Node3D
    {
        Game g; readonly Stack<Body> pool = new(); public readonly List<Body> Bodies = new(); public readonly List<Vehicle> Traffic = new(), Loose = new(); readonly Dictionary<int, List<Vehicle>> parked = new(); float scan, spawn; readonly List<(float d, Citizen c)> queue = new(); readonly Rng rng = new(77); readonly List<Vehicle> near = new();
        public static Population Create(Game g) { var p = new Population { g = g, Name = "Population" }; g.AddChild(p); g.World.BlockLoaded += p.Park; g.World.BlockUnloaded += p.Unpark; return p; }
        static bool Ok(Vehicle v) => v != null && IsInstanceValid(v) && !v.IsQueuedForDeletion();
        public IEnumerable<Vehicle> All { get { foreach (var v in Traffic) if (Ok(v)) yield return v; foreach (var l in parked.Values) foreach (var v in l) if (Ok(v)) yield return v; foreach (var v in Loose) if (Ok(v)) yield return v; foreach (var c in g.Police.Cars) if (Ok(c.V)) yield return c.V; } }

        void Park(Block b)
        {
            var r = new Rng(b.Id * 13 + g.Clock.Day); var l = new List<Vehicle>(); parked[b.Id] = l;
            foreach (var lot in b.Lots)
            {
                if (lot.Open || !r.Chance(b.District == District.Residential || b.District == District.OldTown ? .3f : .45f)) continue;
                string id = b.District switch { District.Port or District.Industrial => r.Pick(new[] { "mule", "drover", "porter" }), District.Villas => r.Pick(new[] { "vesper", "kestrel", "regent" }), District.Countryside => r.Pick(new[] { "drover", "mule", "flea", "ridgeback" }), District.Residential => r.Pick(new[] { "minnow", "minnow", "ridgeback", "wasp", "drover", "moth" }), District.OldTown or District.Campus => r.Pick(new[] { "moth", "minnow", "regent", "moth", "cab" }), _ => r.Pick(new[] { "minnow", "kestrel", "wasp", "ridgeback", "cab", "regent" }) }; if (lot.Kind == LotKind.Hospital) id = "mercy";
                l.Add(Spawn(id, r.Range(0, 8), new P2(Mathf.Clamp(lot.Center.X + lot.W * .3f + 1, b.I * City.Pitch + 14, (b.I + 1) * City.Pitch - 14), lot.Street * City.Pitch - lot.Facing * 10.4f), lot.Facing > 0 ? 90 : 270));
            }
            if (b.I == City.BlocksX - 1) for (int k = 0; k < g.City.BoatDocks.Length; k++) { var d = g.City.BoatDocks[k]; if (b.J == (int)(d.Z / 100)) l.Add(Boat(r.Range(0, 8), d, k == 1 ? "dart" : "skimmer")); if (k == 2 && b.J == 5) l.Add(Spawn("flea", 3, new P2(City.EastEdge + 26, 550), 0)); }
        }
        /// <summary>Refait les maillages des véhicules et des passants après un changement de jeu de matériaux.</summary>
        public void Redress() { Vehicle.Forget(); Human.Forget(); Body.Forget(); foreach (var v in All) v.Repaint(v.Paint); foreach (var b in Bodies) b.Redress(); }
        public Vehicle Boat(int paint, P2 d, string id = "skimmer") { var v = Vehicle.Create(this, Catalog.Vehicle(id), paint, U.V(d, City.SeaLevel + .1f), 0); v.BrakeInput = 1; v.Crashed = g.OnCrash; return v; }
        void Unpark(Block b) { if (!parked.TryGetValue(b.Id, out var l)) return; foreach (var v in l) if (Ok(v)) { if (v.PlayerDriven || v.Owned != null || P2.Distance(v.Pos, g.Player.Pos) < 90) Loose.Add(v); else v.QueueFree(); } parked.Remove(b.Id); }
        public Vehicle Spawn(string id, int paint, P2 at, float yaw) { var v = Vehicle.Create(this, Catalog.Vehicle(id), paint, U.V(at, U.GroundY(at) + .02f), yaw); v.BrakeInput = 1; v.Crashed = g.OnCrash; return v; }
        public void Adopt(Vehicle v) { Traffic.Remove(v); foreach (var l in parked.Values) l.Remove(v); if (!Loose.Contains(v)) Loose.Add(v); if (v.Driver != null) { v.Driver.Embodied = false; v.Driver = null; } }

        public void Tick(float dt)
        {
            var me = g.Player.Pos; near.Clear(); foreach (var v in All) if (P2.Distance(v.Pos, me) < 220) near.Add(v);
            if ((scan -= dt) <= 0)
            {
                scan = .4f; for (int i = Bodies.Count - 1; i >= 0; i--) { var b = Bodies[i]; if (P2.Distance(b.Pos, me) < 95 && (b.Busy || Seen(b.Who))) continue; b.Unbind(); Bodies.RemoveAt(i); pool.Push(b); }
                // Les plus proches d'abord, quatre corps au plus par passage.
                queue.Clear(); foreach (var c in g.Society.People) { if (c.Embodied || !Seen(c)) continue; float d = P2.Distance(c.Travelling || !c.At.Open ? c.Position : c.At.Center, me); if (d < 80 && d > 3) queue.Add((d, c)); } queue.Sort((a, b) => a.d.CompareTo(b.d)); for (int i = 0; i < queue.Count && i < 4 && Bodies.Count < g.Quality.MaxPeople; i++) { var b = pool.Count > 0 ? pool.Pop() : Body.Create(this); b.Bind(queue[i].c, g); Bodies.Add(b); }
                for (int i = Loose.Count - 1; i >= 0; i--) { var v = Loose[i]; if (!Ok(v)) Loose.RemoveAt(i); else if (v.Lost != null && !v.PlayerDriven && v.Speed < .6f && (v.Rest += .4f) > 4)
                    {   // Après un choc, le conducteur repart ; une épave est remorquée.
                        if (v.Wrecked || v.GlobalBasis.Y.Y < .7f) { if (v.Rest > 18 && P2.Distance(v.Pos, me) > 14) { v.QueueFree(); Loose.RemoveAt(i); } } else { var to = v.Lost.Target; v.Lost = null; v.SetRail(new RouteFollower(Routes.Drive(v.Pos, to))); v.BrakeInput = 0; Loose.RemoveAt(i); Traffic.Add(v); }
                    }
                    else if (!v.PlayerDriven && v.Owned == null && P2.Distance(v.Pos, me) > 170) { v.QueueFree(); Loose.RemoveAt(i); } }
            }
            foreach (var b in Bodies) { b.Tick(dt, g); if (b.IsDown) continue; foreach (var v in near) if (v.Speed > 3 && v.Rail == null && Touches(v, b.Pos, .35f)) { if (v.PlayerDriven) g.PedestrianHit(b, v); else b.KnockDown(); Body kind = null; float bd = 20; foreach (var o in Bodies) { float d = P2.Distance(o.Pos, b.Pos); if (d < bd && !o.Busy && o != b && o.Who.Traits.Warmth + o.Who.Traits.Courage > .9f) { bd = d; kind = o; } } kind?.Help(b); break; } }
            if ((spawn -= dt) <= 0) { spawn = .35f; if (Traffic.Count < g.Quality.MaxCars) SpawnCar(me); }
            for (int i = Traffic.Count - 1; i >= 0; i--)
            {
                var v = Traffic[i]; if (!Ok(v)) { Traffic.RemoveAt(i); continue; } if (v.Rail == null) { Adopt(v); continue; } if (v.Rail.Done || P2.Distance(v.Pos, me) > 200) { if (v.Driver != null) v.Driver.Embodied = false; Traffic.RemoveAt(i); v.QueueFree(); continue; } float go = RailSpeed(v, false); v.Wait = go < .3f && !Routes.MustStop(v.Rail.Pos, v.Rail.Dir, g.LightTime) ? v.Wait + dt : go > 2.5f ? 0 : v.Wait; v.MoveRail(go, dt);
            }
        }
        static bool Seen(Citizen c) => c.Hold != 2 && (c.Travelling ? !c.Driving : c.Outside || c.Hold == 1);
        /// <summary>Un agent à pied, en service, qui verrait ce qui se passe ici.</summary>
        public bool OfficerSees(Vector3 at) { foreach (var b in Bodies) if (b.Who.Job == Job.Officer && b.Who.Now == Activity.Work && !b.IsDown && b.GlobalPosition.DistanceTo(at) < 35 && !U.Ray(this, b.GlobalPosition + Vector3.Up * 1.6f, at + Vector3.Up, U.World, out _)) return true; return false; }
        /// <summary>Le point est-il dans l'emprise du véhicule, avec une marge ?</summary>
        public static bool Touches(Vehicle v, P2 p, float margin) { var d = p - v.Pos; var f = v.Dir; float a = d.X * f.X + d.Z * f.Z, s = d.X * f.Z - d.Z * f.X; return Mathf.Abs(a) < v.Spec.Length * .5f + margin && Mathf.Abs(s) < v.Spec.Width * .5f + margin; }
        public bool VehicleAhead(P2 p, P2 dir, float reach) { var q = p + dir * reach; foreach (var v in near) if (P2.Distance(v.Pos, q) < 9 && Touches(v, q, .3f)) return true; return false; }

        void SpawnCar(P2 me)
        {
            // D'abord un vrai conducteur du coin, sinon un véhicule de passage.
            foreach (var c in g.Society.People) if (c.Driving && c.Travelling && !c.Embodied) { float d = P2.Distance(c.Position, me); if (d > 45 && d < 170 && Free(c.Position)) { c.Embodied = true; NewCar(c.Route, c.Look, c.Job == Job.Courier ? "porter" : c.Hauls ? c.Id % 3 == 0 ? "drover" : "mule" : c.Job == Job.Nurse && c.Now == Activity.Work ? "mercy" : null).Driver = c; return; } }
            for (int t = 0; t < 6; t++) { var a = rng.Pick(g.City.Lots); var b = rng.Pick(g.City.Lots); if (a == b) continue; var r = new RouteFollower(Routes.Drive(a.Curb, b.Curb)); for (int s = 0; s < 60 && !r.Done; s++) { float d = P2.Distance(r.Pos, me); if (d > 80 && d < 170 && Free(r.Pos)) { NewCar(r, rng.Range(0, 9999)); return; } r.Advance(25); } }
        }
        bool Free(P2 p) { foreach (var v in near) if (P2.Distance(v.Pos, p) < 10) return false; return P2.Distance(g.Player.Pos, p) > 12; }
        static readonly string[] Common = { "minnow", "minnow", "ridgeback", "kestrel", "minnow", "cab", "wasp", "drover", "regent", "moth", "porter", "liner", "minnow", "ridgeback", "vesper", "cab" };
        Vehicle NewCar(RouteFollower r, int look, string id = null) { var v = Spawn(id ?? Common[look % 16], look / 16 % 8, r.Pos, U.Yaw(r.Dir)); v.BrakeInput = 0; v.SetRail(r); Traffic.Add(v); if (v.Spec.Class == VehicleClass.Motorcycle) { var h = Human.Create(v.Seat); h.WearRandom(look); h.Pose = Pose.Sit; h.Name = "Rider"; } return v; }
        public float RailSpeed(Vehicle v, bool urgent)
        {
            var r = v.Rail; float want = Routes.SpeedLimit(r.Pos, r.Dir) * (urgent ? 1.5f : 1); if (r.NextTurn() > .5f) want = Mathf.Min(want, 4 + r.ToNext * .45f); if (!urgent && Routes.MustStop(r.Pos, r.Dir, g.LightTime)) return 0;
            // Obstacle devant, dans la largeur de la voie.
            float reach = 5 + v.Speed * .9f + v.Spec.Length * .5f, gap = reach; void See(P2 p, float half) { var d = p - v.Pos; float a = d.X * r.Dir.X + d.Z * r.Dir.Z, s = Mathf.Abs(d.X * r.Dir.Z - d.Z * r.Dir.X); if (a > 0 && a - half < gap && s < v.Spec.Width * .5f + Mathf.Min(half, 1.1f)) gap = a - half; }
            foreach (var o in near) if (o != v && (v.Wait < 12 || o.PlayerDriven || o.Rail != null && o.Id < v.Id) && (!urgent || o.Speed < 2) && Mathf.Abs(o.GlobalPosition.Y - v.GlobalPosition.Y) < 3) See(o.Pos, o.Spec.Length * .5f); if (g.Player.Car == null) See(g.Player.Pos, .5f); foreach (var b in Bodies) See(b.Pos, .5f);
            return gap < reach ? Mathf.Min(want, Mathf.Max(0, (gap - v.Spec.Length * .5f - 2) * 1.1f)) : want;
        }
        public Body Closest(P2 p, float max) { Body best = null; foreach (var b in Bodies) { float d = P2.Distance(b.Pos, p); if (d < max && !b.Busy) { max = d; best = b; } } return best; }
        public Vehicle ClosestVehicle(Vector3 at, float max)
        {
            Vehicle best = null; var p = U.P(at); foreach (var v in near) { if (!Ok(v) || v.Wrecked || Mathf.Abs(v.GlobalPosition.Y - at.Y) > 2.5f) continue; var d = p - v.Pos; var f = v.Dir; float a = Mathf.Max(0, Mathf.Abs(d.X * f.X + d.Z * f.Z) - v.Spec.Length * .5f), s = Mathf.Max(0, Mathf.Abs(d.X * f.Z - d.Z * f.X) - v.Spec.Width * .5f), q = Mathf.Sqrt(a * a + s * s); if (q < max) { max = q; best = v; } } return best;
        }
        public void Panic(Vector3 at, float r, float t) { foreach (var b in Bodies) if (b.GlobalPosition.DistanceTo(at) < r) b.Scare(at, t); }
    }

    /// <summary>Suit un itinéraire en conduite libre ; ne le recalcule que si la cible bouge ou si la voiture s'en écarte.</summary>
    public sealed class Pilot
    {
        RouteFollower r; P2 target; public void Reset() => r = null;
        public P2 Aim(P2 from, P2 to, float ahead)
        {
            if (r == null || P2.Distance(to, target) > 25 || P2.Distance(r.Pos, from) > ahead + 22) { target = to; r = new RouteFollower(Routes.Drive(from, to)); }
            for (int i = 0; i < 60 && !r.Done && P2.Distance(r.Pos, from) < ahead; i++) r.Advance(1); return r.Pos;
        }
    }

    /// <summary>Patrouilles, enquêtes et poursuites.</summary>
    public sealed partial class Police : Node3D
    {
        public sealed class Unit { public Vehicle V; public Human Officer; public float Stuck, Reverse, Think; public P2 Goal; public bool Foot; public readonly Pilot Pilot = new(); }
        Game g; public bool Enabled = true; public readonly List<Unit> Cars = new(); float spawn = 3, sight; public bool SeesPlayer { get; private set; } public float Nearest { get; private set; } = 999; readonly Rng rng = new(5);
        public static Police Create(Game g) { var p = new Police { g = g, Name = "Police" }; g.AddChild(p); return p; }
        void Drop(int i, bool free) { var c = Cars[i]; c.Officer?.QueueFree(); if (IsInstanceValid(c.V)) { c.V.SetSiren(false); if (free) c.V.QueueFree(); } Cars.RemoveAt(i); }
        public void Tick(float dt)
        {
            if (!Enabled) { SeesPlayer = false; Nearest = 999; return; } var law = g.Law; bool chase = law.State is LawState.Pursuit or LawState.Searching; int want = chase ? 1 + law.Heat : 2; var me = g.Player.Pos; var mp = g.Player.GlobalPosition; if ((spawn -= dt) <= 0) { spawn = chase ? 3 : 6; if (Cars.Count < want) Add(me); } Nearest = 999; bool look = (sight -= dt) <= 0; if (look) { sight = .2f; SeesPlayer = g.Population.OfficerSees(mp); }
            for (int i = Cars.Count - 1; i >= 0; i--)
            {
                var c = Cars[i]; if (!IsInstanceValid(c.V) || c.V.PlayerDriven) { Drop(i, false); continue; } float d = P2.Distance(c.V.Pos, me); if (d > (chase ? 260 : 220) || c.V.Wrecked && d > 60) { Drop(i, true); continue; }
                var eye = (c.Foot ? c.Officer.GlobalPosition : c.V.GlobalPosition) + Vector3.Up * 1.6f; float dist = eye.DistanceTo(mp); Nearest = Mathf.Min(Nearest, dist - (c.Foot ? 0 : 2)); if (look && dist < (chase ? 95 : 55) && !U.Ray(this, eye, mp + Vector3.Up, U.World, out _)) SeesPlayer = true;
                c.V.SetSiren(chase && !c.V.Wrecked); if (c.Foot) OnFoot(c, dt, chase); else if (chase) Pursue(c, dt); else Patrol(c, dt);
            }
        }
        void Add(P2 me)
        {
            for (int t = 0; t < 10; t++) { var r = new RouteFollower(Routes.Drive(rng.Pick(g.City.Lots).Curb, rng.Pick(g.City.Lots).Curb)); for (int s = 0; s < 50 && !r.Done; s++) { float d = P2.Distance(r.Pos, me); if (d > 95 && d < 180) { var v = g.Population.Spawn("warden", 0, r.Pos, U.Yaw(r.Dir)); v.BrakeInput = 0; v.SetRail(r); Cars.Add(new Unit { V = v }); return; } r.Advance(25); } }
        }
        void Patrol(Unit c, float dt)
        {
            bool inv = g.Law.State == LawState.Investigating; var v = c.V; if (v.Rail == null) { v.Throttle = 0; v.BrakeInput = 1; if (!v.Wrecked && (c.Stuck += dt) > 3) { c.Stuck = 0; v.SetRail(NewRoute(c, inv)); } return; }
            if (inv && P2.Distance(v.Rail.Target, g.Law.LastSeen) > 60 && Cars[0] == c) v.SetRail(NewRoute(c, true)); if (v.Rail.Done) { if (!inv) v.SetRail(NewRoute(c, false)); return; } v.MoveRail(g.Population.RailSpeed(v, inv), dt);
        }
        RouteFollower NewRoute(Unit c, bool scene) => new(Routes.Drive(c.V.Pos, scene ? g.Law.LastSeen : rng.Pick(g.City.Lots).Curb));
        void Pursue(Unit c, float dt)
        {
            var v = c.V; if (v.Rail != null) { v.Knock(); v.BrakeInput = 0; } P2 last = g.Law.LastSeen; float d = P2.Distance(last, v.Pos);
            if ((c.Think -= dt) <= 0) { c.Think = .5f; if (d < 90 && !U.Ray(this, v.GlobalPosition + Vector3.Up * 1.2f, U.V(last, 1.2f), U.World, out _)) c.Goal = last; else c.Goal = c.Pilot.Aim(v.Pos, last, 12 + v.Speed * .6f); }
            float ang = U.Delta(U.Yaw(v.Dir), U.Yaw(c.Goal - v.Pos)); if (c.Reverse > 0) { c.Reverse -= dt; v.Throttle = -1; v.Steer = -Mathf.Sign(ang); v.BrakeInput = 0; v.Handbrake = false; return; }
            v.Steer = Mathf.Clamp(ang / 28, -1, 1); float cap = Mathf.Lerp(34, 8, Mathf.Clamp(Mathf.Abs(ang) / 60, 0, 1)); bool foot = g.Player.Car == null || g.Player.Speed < 2; if (foot && d < 22) cap = Mathf.Min(cap, d * .5f); v.Throttle = v.Forward < cap ? .95f : 0; v.BrakeInput = v.Forward > cap + 3 ? .8f : 0; v.Handbrake = Mathf.Abs(ang) > 70 && v.Speed > 9;
            c.Stuck = v.Speed < 1.2f && d > 10 ? c.Stuck + dt : 0; if (c.Stuck > 1.6f) { c.Stuck = 0; c.Reverse = 1.4f; c.Pilot.Reset(); }
            if (foot && d < 13 && v.Speed < 3 && !v.Wrecked) { c.Foot = true; v.Throttle = v.Steer = 0; v.BrakeInput = 1; c.Officer = Human.Create(this); c.Officer.WearRandom(v.Id, true); c.Officer.GlobalPosition = v.GlobalPosition - v.GlobalBasis.X * 1.6f; c.Officer.ResetPhysicsInterpolation(); }
        }
        void OnFoot(Unit c, float dt, bool chase)
        {
            var o = c.Officer; bool back = !chase || g.Player.Speed > 7.5f || P2.Distance(U.P(o.GlobalPosition), g.Player.Pos) > 45; Vector3 goal = back ? c.V.GlobalPosition - c.V.GlobalBasis.X * 1.5f : g.Player.GlobalPosition, dir = goal - o.GlobalPosition; dir.Y = 0; float d = dir.Length(); if (back && d < 1.3f) { o.QueueFree(); c.Officer = null; c.Foot = false; c.Stuck = 0; return; }
            dir /= Mathf.Max(d, .01f); var e = o.GlobalPosition + Vector3.Up; if (d > 2 && U.Ray(this, e, e + dir * 1.5f, U.World | U.Vehicles, out _)) dir = dir.Rotated(Vector3.Up, -1.3f); float s = d > 1.6f ? (back ? 3.5f : 5.6f) : 0; var p = o.GlobalPosition + dir * s * dt; p.Y = U.GroundY(U.P(p)); o.GlobalPosition = p; if (s > 0) o.GlobalBasis = o.GlobalBasis.Orthonormalized().Slerp(new Basis(Vector3.Up, -Mathf.DegToRad(U.Yaw(U.P(dir)))), Mathf.Min(1, dt * 9)).Orthonormalized(); o.Speed = s; o.Pose = s > 0 ? Pose.Move : Pose.Talk;
        }
        public void StandDown() { for (int i = Cars.Count - 1; i >= 0; i--) Drop(i, true); }
    }
}
