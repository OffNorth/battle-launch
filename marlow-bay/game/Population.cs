using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Corps visible d'un citoyen. Le cerveau reste dans Society ; ici : marcher, fuir, parler, tomber.</summary>
    public sealed partial class Body : Node3D
    {
        public Citizen Who; Human look; float flee, down, talk, probe; bool wall, wall2; Vector3 danger; public bool Busy => flee > 0 || down > 0; public bool IsDown => down > 0; public P2 Pos => U.P(GlobalPosition);
        public static Body Create(Node p) { var b = new Body(); p.AddChild(b); b.look = Human.Create(b); return b; }
        public void Bind(Citizen c) { Who = c; c.Embodied = true; flee = down = talk = 0; look.WearRandom(c.Look); look.Pose = Pose.Move; var p = Spot(); GlobalPosition = U.V(p, U.GroundY(p)); ResetPhysicsInterpolation(); Visible = true; }
        public void Unbind() { if (Who != null) Who.Embodied = false; Who = null; Visible = false; }
        P2 Spot() { if (Who.Travelling) return Who.Position; float a = Who.Id * 2.4f; return Who.At.Center + new P2(Mathf.Cos(a), Mathf.Sin(a)) * (5 + Who.Id % 5); }
        public void Scare(Vector3 from, float t) { danger = from; flee = Mathf.Max(flee, t * (1.3f - Who.Traits.Courage * .7f)); talk = 0; }
        void Face(Vector3 d, float k) { d.Y = 0; if (d.LengthSquared() > .001f) GlobalBasis = GlobalBasis.Orthonormalized().Slerp(new Basis(Vector3.Up, -Mathf.DegToRad(U.Yaw(U.P(d)))), k).Orthonormalized(); }
        public void Chat(Vector3 to) { talk = 4; Face(to - GlobalPosition, 1); }
        public void KnockDown() { down = 7; flee = 0; }
        public void Tick(float dt, Game g)
        {
            Vector3 pos = GlobalPosition, dir = Vector3.Zero; float speed = 0; if (down > 0) { down -= dt; look.Pose = Pose.Down; look.Speed = 0; if (down <= 0) Scare(g.Player.GlobalPosition, 8); return; }
            if (flee > 0)
            {
                flee -= dt; dir = pos - danger; dir.Y = 0; dir = dir.Normalized(); var turn = dir.Rotated(Vector3.Up, Who.Id % 2 == 0 ? 1.4f : -1.4f); if ((probe -= dt) <= 0) { probe = .2f; var e = pos + Vector3.Up; wall = U.Ray(this, e, e + dir * 2, U.World | U.Vehicles, out _); wall2 = wall && U.Ray(this, e, e + turn * 1.4f, U.World | U.Vehicles, out _); } if (wall) dir = turn; speed = wall2 ? 0 : 4.8f;
            }
            else if (talk > 0) { talk -= dt; look.Pose = Pose.Talk; look.Speed = 0; return; }
            else { var to = U.V(Spot(), pos.Y) - pos; to.Y = 0; float d = to.Length(); bool blocked = g.Population.VehicleAhead(U.P(pos), U.P(-GlobalBasis.Z), 1.6f); if (Who.Travelling && d < 1.2f && !blocked) Who.Route.Advance(1.45f * dt); if (d > .15f && !blocked) { dir = to / d; speed = Mathf.Min(d > 3 ? 2.6f : 1.6f, d / dt); } }
            pos += dir * speed * dt; pos.Y = Mathf.Lerp(pos.Y, U.GroundY(U.P(pos)), Mathf.Min(1, dt * 12)); GlobalPosition = pos; if (speed > .1f) Face(dir, Mathf.Min(1, dt * 8)); look.Pose = Pose.Move; look.Speed = speed;
        }
    }

    /// <summary>Donne un corps aux habitants proches, gère la circulation et les voitures garées.</summary>
    public sealed partial class Population : Node3D
    {
        Game g; readonly Stack<Body> pool = new(); public readonly List<Body> Bodies = new(); public readonly List<Vehicle> Traffic = new(), Loose = new(); readonly Dictionary<int, List<Vehicle>> parked = new(); float scan, spawn; readonly Rng rng = new(77); readonly List<Vehicle> near = new();
        public static Population Create(Game g) { var p = new Population { g = g, Name = "Population" }; g.AddChild(p); g.World.BlockLoaded += p.Park; g.World.BlockUnloaded += p.Unpark; return p; }
        static bool Ok(Vehicle v) => v != null && IsInstanceValid(v) && !v.IsQueuedForDeletion();
        public IEnumerable<Vehicle> All { get { foreach (var v in Traffic) if (Ok(v)) yield return v; foreach (var l in parked.Values) foreach (var v in l) if (Ok(v)) yield return v; foreach (var v in Loose) if (Ok(v)) yield return v; foreach (var c in g.Police.Cars) if (Ok(c.V)) yield return c.V; } }

        void Park(Block b)
        {
            var r = new Rng(b.Id * 13 + g.Clock.Day); var l = new List<Vehicle>(); parked[b.Id] = l;
            foreach (var lot in b.Lots)
            {
                if (lot.Kind == LotKind.Park || !r.Chance(b.District == District.Residential ? .3f : .45f)) continue;
                string id = b.District switch { District.Port => r.Chance(.6f) ? "mule" : "ridgeback", District.Villas => r.Chance(.6f) ? "vesper" : "kestrel", District.Countryside => r.Chance(.5f) ? "ridgeback" : "mule", District.Residential => r.Chance(.6f) ? "minnow" : r.Chance(.5f) ? "ridgeback" : "wasp", _ => r.Pick(new[] { "minnow", "kestrel", "wasp", "ridgeback", "kestrel" }) };
                l.Add(Spawn(id, r.Range(0, 8), new P2(Mathf.Clamp(lot.Center.X + lot.W * .3f + 1, b.I * City.Pitch + 14, (b.I + 1) * City.Pitch - 14), lot.Street * City.Pitch - lot.Facing * 10.4f), lot.Facing > 0 ? 90 : 270));
            }
            foreach (var d in g.City.BoatDocks) if (b.I == City.BlocksX - 1 && b.J == (int)(d.Z / 100)) l.Add(Boat(r.Range(0, 8), d));
        }
        public Vehicle Boat(int paint, P2 d) { var v = Vehicle.Create(this, Catalog.Vehicle("skimmer"), paint, U.V(d, City.SeaLevel + .1f), 0); v.BrakeInput = 1; v.Crashed = g.OnCrash; return v; }
        void Unpark(Block b) { if (!parked.TryGetValue(b.Id, out var l)) return; foreach (var v in l) if (Ok(v)) { if (v.PlayerDriven || v.Owned != null || P2.Distance(v.Pos, g.Player.Pos) < 90) Loose.Add(v); else v.QueueFree(); } parked.Remove(b.Id); }
        public Vehicle Spawn(string id, int paint, P2 at, float yaw) { var v = Vehicle.Create(this, Catalog.Vehicle(id), paint, U.V(at, U.GroundY(at) + .02f), yaw); v.BrakeInput = 1; v.Crashed = g.OnCrash; return v; }
        public void Adopt(Vehicle v) { Traffic.Remove(v); foreach (var l in parked.Values) l.Remove(v); if (!Loose.Contains(v)) Loose.Add(v); if (v.Driver != null) { v.Driver.Embodied = false; v.Driver = null; } }

        public void Tick(float dt)
        {
            var me = g.Player.Pos; near.Clear(); foreach (var v in All) if (P2.Distance(v.Pos, me) < 220) near.Add(v);
            if ((scan -= dt) <= 0)
            {
                scan = .4f; for (int i = Bodies.Count - 1; i >= 0; i--) { var b = Bodies[i]; if (P2.Distance(b.Pos, me) < 95 && (b.Busy || Seen(b.Who))) continue; b.Unbind(); Bodies.RemoveAt(i); pool.Push(b); }
                foreach (var c in g.Society.People) { if (Bodies.Count >= g.Quality.MaxPeople) break; if (c.Embodied || !Seen(c)) continue; float d = P2.Distance(c.Travelling ? c.Position : c.At.Center, me); if (d > 80 || d < 6) continue; var b = pool.Count > 0 ? pool.Pop() : Body.Create(this); b.Bind(c); Bodies.Add(b); }
                for (int i = Loose.Count - 1; i >= 0; i--) { var v = Loose[i]; if (!Ok(v)) Loose.RemoveAt(i); else if (!v.PlayerDriven && v.Owned == null && P2.Distance(v.Pos, me) > 170) { v.QueueFree(); Loose.RemoveAt(i); } }
            }
            foreach (var b in Bodies) { b.Tick(dt, g); if (b.IsDown) continue; foreach (var v in near) if (v.Speed > 3 && v.Rail == null && Touches(v, b.Pos, .35f)) { if (v.PlayerDriven) g.PedestrianHit(b, v); else b.KnockDown(); break; } }
            if ((spawn -= dt) <= 0) { spawn = .35f; if (Traffic.Count < g.Quality.MaxCars) SpawnCar(me); }
            for (int i = Traffic.Count - 1; i >= 0; i--)
            {
                var v = Traffic[i]; if (!Ok(v)) { Traffic.RemoveAt(i); continue; } if (v.Rail == null) { Adopt(v); continue; } if (v.Rail.Done || P2.Distance(v.Pos, me) > 200) { if (v.Driver != null) v.Driver.Embodied = false; Traffic.RemoveAt(i); v.QueueFree(); continue; } v.MoveRail(RailSpeed(v, false), dt);
            }
        }
        static bool Seen(Citizen c) => c.Travelling ? !c.Driving : c.At.Kind == LotKind.Park && c.Now != Activity.Work;
        /// <summary>Le point est-il dans l'emprise du véhicule, avec une marge ?</summary>
        public static bool Touches(Vehicle v, P2 p, float margin) { var d = p - v.Pos; var f = v.Dir; float a = d.X * f.X + d.Z * f.Z, s = d.X * f.Z - d.Z * f.X; return Mathf.Abs(a) < v.Spec.Length * .5f + margin && Mathf.Abs(s) < v.Spec.Width * .5f + margin; }
        public bool VehicleAhead(P2 p, P2 dir, float reach) { var q = p + dir * reach; foreach (var v in near) if (P2.Distance(v.Pos, p) < 9 && Touches(v, q, .3f)) return true; return false; }

        void SpawnCar(P2 me)
        {
            // D'abord un vrai conducteur du coin, sinon un véhicule de passage.
            foreach (var c in g.Society.People) if (c.Driving && c.Travelling && !c.Embodied) { float d = P2.Distance(c.Position, me); if (d > 45 && d < 170 && Free(c.Position)) { c.Embodied = true; NewCar(c.Route, c.Look).Driver = c; return; } }
            for (int t = 0; t < 6; t++) { var a = rng.Pick(g.City.Lots); var b = rng.Pick(g.City.Lots); if (a == b) continue; var r = new RouteFollower(Routes.Drive(a.Curb, b.Curb)); for (int s = 0; s < 60 && !r.Done; s++) { float d = P2.Distance(r.Pos, me); if (d > 80 && d < 170 && Free(r.Pos)) { NewCar(r, rng.Range(0, 9999)); return; } r.Advance(25); } }
        }
        bool Free(P2 p) { foreach (var v in near) if (P2.Distance(v.Pos, p) < 10) return false; return P2.Distance(g.Player.Pos, p) > 12; }
        Vehicle NewCar(RouteFollower r, int look) { var v = Spawn(new[] { "minnow", "minnow", "ridgeback", "kestrel", "minnow", "mule", "wasp", "ridgeback" }[look % 8], look / 8 % 8, r.Pos, U.Yaw(r.Dir)); v.BrakeInput = 0; v.SetRail(r); Traffic.Add(v); if (v.Spec.Class == VehicleClass.Motorcycle) { var h = Human.Create(v.Seat); h.WearRandom(look); h.Pose = Pose.Sit; h.Name = "Rider"; } return v; }
        public float RailSpeed(Vehicle v, bool urgent)
        {
            var r = v.Rail; float want = Routes.SpeedLimit(r.Pos, r.Dir) * (urgent ? 1.5f : 1); if (r.NextTurn() > .5f) want = Mathf.Min(want, 4 + r.ToNext * .45f); if (!urgent && Routes.MustStop(r.Pos, r.Dir, g.LightTime)) return 0;
            // Obstacle devant, dans la largeur de la voie.
            float reach = 5 + v.Speed * .9f + v.Spec.Length * .5f, gap = reach; void See(P2 p, float half) { var d = p - v.Pos; float a = d.X * r.Dir.X + d.Z * r.Dir.Z, s = Mathf.Abs(d.X * r.Dir.Z - d.Z * r.Dir.X); if (a > 0 && a - half < gap && s < v.Spec.Width * .5f + Mathf.Min(half, 1.1f)) gap = a - half; }
            foreach (var o in near) if (o != v && (!urgent || o.Speed < 2) && Mathf.Abs(o.GlobalPosition.Y - v.GlobalPosition.Y) < 3) See(o.Pos, o.Spec.Length * .5f); if (g.Player.Car == null) See(g.Player.Pos, .5f); foreach (var b in Bodies) See(b.Pos, .5f);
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
            if (!Enabled) { SeesPlayer = false; Nearest = 999; return; } var law = g.Law; bool chase = law.State is LawState.Pursuit or LawState.Searching; int want = chase ? 1 + law.Heat : 2; var me = g.Player.Pos; var mp = g.Player.GlobalPosition; if ((spawn -= dt) <= 0) { spawn = chase ? 3 : 6; if (Cars.Count < want) Add(me); } Nearest = 999; bool look = (sight -= dt) <= 0; if (look) { sight = .2f; SeesPlayer = false; }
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
