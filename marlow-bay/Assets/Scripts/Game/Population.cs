using System.Collections.Generic;
using System.Linq;
using MarlowBay.Core;
using UnityEngine;

namespace MarlowBay
{
    /// <summary>Corps visible d'un citoyen. Le cerveau reste dans Society ; ici : marcher, fuir, parler, tomber.</summary>
    public sealed class Body : MonoBehaviour
    {
        public Citizen Who; Human look; CapsuleCollider col; float flee, down, talk; Vector3 danger; public bool IsDown => down > 0; public bool Busy => flee > 0 || down > 0;
        public static Body Create(Transform p) { var g = new GameObject("Citizen") { layer = U.People }; g.transform.SetParent(p); var b = g.AddComponent<Body>(); b.col = g.AddComponent<CapsuleCollider>(); b.col.height = 1.75f; b.col.radius = .28f; b.col.center = new Vector3(0, .9f, 0); b.col.isTrigger = true; var rb = g.AddComponent<Rigidbody>(); rb.isKinematic = true; b.look = Human.Create(g.transform); return b; }
        public void Bind(Citizen c) { Who = c; c.Embodied = true; flee = down = talk = 0; look.WearRandom(c.Look); var p = Spot(); transform.position = U.V(p, U.GroundY(p)); gameObject.SetActive(true); }
        public void Unbind() { if (Who != null) Who.Embodied = false; Who = null; gameObject.SetActive(false); }
        /// <summary>Endroit visé : sur le trajet, ou une place dans le parc.</summary>
        P2 Spot() { if (Who.Travelling) return Who.Position; float a = Who.Id * 2.4f; return Who.At.Center + new P2(Mathf.Cos(a), Mathf.Sin(a)) * (5 + Who.Id % 5); }
        public void Scare(Vector3 from, float t) { danger = from; flee = Mathf.Max(flee, t * (1.3f - Who.Traits.Courage * .7f)); talk = 0; }
        public void Chat(Vector3 to) { talk = 4; var d = to - transform.position; d.y = 0; if (d.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(d); }
        public void KnockDown() { down = 7; flee = 0; }
        public void Tick(float dt, Vector3 player)
        {
            Vector3 pos = transform.position; float speed = 0; Vector3 dir = Vector3.zero;
            if (down > 0) { down -= dt; look.Pose = Pose.Down; look.Speed = 0; if (down <= 0) Scare(player, 8); return; }
            if (flee > 0) { flee -= dt; dir = pos - danger; dir.y = 0; dir.Normalize(); if (Physics.Raycast(pos + Vector3.up, dir, 2, U.SolidMask)) dir = Quaternion.Euler(0, Who.Id % 2 == 0 ? 80 : -80, 0) * dir; speed = Physics.Raycast(pos + Vector3.up, dir, 1.2f, U.SolidMask) ? 0 : 4.8f; }
            else if (talk > 0) { talk -= dt; look.Pose = Pose.Talk; look.Speed = 0; return; }
            else
            {
                var target = U.V(Spot(), pos.y); var to = target - pos; to.y = 0; float d = to.magnitude;
                bool blocked = Physics.Raycast(pos + Vector3.up * .8f, transform.forward, 1.1f, 1 << U.Vehicles);
                if (Who.Travelling && d < 1.2f && !blocked) Who.Route.Advance(1.45f * dt); if (d > .15f && !blocked) { dir = to / d; speed = Mathf.Min(d > 3 ? 2.6f : 1.6f, d / Mathf.Max(dt, .001f)); }
            }
            pos += dir * speed * dt; pos.y = Mathf.Lerp(pos.y, U.GroundY(U.P(pos)), dt * 12); transform.position = pos; if (speed > .1f && dir != Vector3.zero) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), dt * 8); look.Pose = Pose.Move; look.Speed = speed;
        }
        void OnTriggerEnter(Collider o) { if (Who == null || down > 0) return; var v = o.GetComponentInParent<Vehicle>(); if (v == null || v.Speed < 3) return; if (v.PlayerDriven) Game.I.PedestrianHit(this, v); else if (v.Rail == null) KnockDown(); }
    }

    /// <summary>Donne un corps aux habitants proches, gère la circulation et les voitures garées. Tout est recyclé.</summary>
    public sealed class Population : MonoBehaviour
    {
        Game g; readonly Stack<Body> pool = new Stack<Body>(); public readonly List<Body> Bodies = new List<Body>(); public readonly List<Vehicle> Traffic = new List<Vehicle>(); readonly Dictionary<int, List<Vehicle>> parked = new Dictionary<int, List<Vehicle>>(); public readonly List<Vehicle> Loose = new List<Vehicle>(); float scan, spawn; readonly Rng rng = new Rng(77);
        public static Population Create(Game g) { var p = new GameObject("Population").AddComponent<Population>(); p.g = g; g.World.BlockLoaded += p.Park; g.World.BlockUnloaded += p.Unpark; return p; }
        public IEnumerable<Vehicle> All { get { foreach (var v in Traffic) yield return v; foreach (var l in parked.Values) foreach (var v in l) if (v != null) yield return v; foreach (var v in Loose) if (v != null) yield return v; } }

        void Park(Block b, Transform t)
        {
            var r = new Rng(b.Id * 13 + g.Clock.Day); var l = new List<Vehicle>(); parked[b.Id] = l;
            foreach (var lot in b.Lots)
            {
                if (lot.Kind == LotKind.Park || !r.Chance(b.District == District.Residential ? .3f : .45f)) continue;
                string id = b.District switch { District.Port => r.Chance(.6f) ? "mule" : "ridgeback", District.Villas => r.Chance(.6f) ? "vesper" : "kestrel", District.Countryside => r.Chance(.5f) ? "ridgeback" : "mule", District.Residential => r.Chance(.6f) ? "minnow" : r.Chance(.5f) ? "ridgeback" : "wasp", _ => r.Pick(new[] { "minnow", "kestrel", "wasp", "ridgeback", "kestrel" }) };
                l.Add(Spawn(id, r.Range(0, 8), new P2(lot.Center.X + lot.W * .3f + 1, lot.Street * City.Pitch - lot.Facing * 10.4f), lot.Facing > 0 ? 90 : 270));
            }
            foreach (var d in g.City.BoatDocks) if (b.I == City.BlocksX - 1 && b.J == (int)(d.Z / 100)) { var boat = Vehicle.Create(Catalog.Vehicle("skimmer"), r.Range(0, 8), U.V(d, City.SeaLevel + .1f), 0); boat.Crashed = g.OnCrash; l.Add(boat); }
        }
        void Unpark(Block b) { if (!parked.TryGetValue(b.Id, out var l)) return; foreach (var v in l) if (v != null) { if (v.PlayerDriven || v.Owned != null || P2.Distance(v.Pos, g.Player.Pos) < 90) Loose.Add(v); else Destroy(v.gameObject); } parked.Remove(b.Id); }
        public Vehicle Spawn(string id, int paint, P2 at, float yaw) { var v = Vehicle.Create(Catalog.Vehicle(id), paint, U.V(at, U.GroundY(at) + .05f), yaw); v.BrakeInput = 1; v.Crashed = g.OnCrash; return v; }
        public void Adopt(Vehicle v) { Traffic.Remove(v); foreach (var l in parked.Values) l.Remove(v); if (!Loose.Contains(v)) Loose.Add(v); if (v.Driver != null) { v.Driver.Embodied = false; v.Driver = null; } }

        public void Tick(float dt)
        {
            var me = g.Player.Pos; Vector3 mp = g.Player.transform.position;
            if ((scan -= dt) <= 0)
            {
                scan = .4f; for (int i = Bodies.Count - 1; i >= 0; i--) { var b = Bodies[i]; bool stay = P2.Distance(U.P(b.transform.position), me) < 95 && (b.Busy || Visible(b.Who)); if (!stay) { b.Unbind(); Bodies.RemoveAt(i); pool.Push(b); } }
                foreach (var c in g.Society.People) { if (Bodies.Count >= g.Quality.MaxPeople) break; if (c.Embodied || !Visible(c)) continue; float d = P2.Distance(c.Travelling ? c.Position : c.At.Center, me); if (d > 80 || d < 6) continue; var b = pool.Count > 0 ? pool.Pop() : Body.Create(transform); b.Bind(c); Bodies.Add(b); }
                for (int i = Loose.Count - 1; i >= 0; i--) { var v = Loose[i]; if (v == null) Loose.RemoveAt(i); else if (!v.PlayerDriven && v.Owned == null && P2.Distance(v.Pos, me) > 170) { Destroy(v.gameObject); Loose.RemoveAt(i); } }
            }
            foreach (var b in Bodies) b.Tick(dt, mp);
            if ((spawn -= dt) <= 0) { spawn = .35f; if (Traffic.Count < g.Quality.MaxCars) SpawnCar(me); }
            for (int i = Traffic.Count - 1; i >= 0; i--) Drive(i, dt, me);
        }
        static bool Visible(Citizen c) => c.Travelling ? !c.Driving : c.At.Kind == LotKind.Park && c.Now != Activity.Work;

        void SpawnCar(P2 me)
        {
            // D'abord un vrai conducteur du coin, sinon un véhicule de passage.
            foreach (var c in g.Society.People) if (c.Driving && c.Travelling && !c.Embodied) { float d = P2.Distance(c.Position, me); if (d > 45 && d < 170 && Free(c.Position)) { c.Embodied = true; var v = NewCar(c.Route, c.Look); v.Driver = c; return; } }
            for (int t = 0; t < 6; t++) { var a = rng.Pick(g.City.Lots); var b = rng.Pick(g.City.Lots); if (a == b) continue; var r = new RouteFollower(Routes.Drive(a.Curb, b.Curb)); for (int s = 0; s < 60 && !r.Done; s++) { float d = P2.Distance(r.Pos, me); if (d > 80 && d < 170 && Free(r.Pos)) { NewCar(r, rng.Range(0, 9999)); return; } r.Advance(25); } }
        }
        bool Free(P2 p) { foreach (var v in All) if (P2.Distance(v.Pos, p) < 10) return false; return P2.Distance(g.Player.Pos, p) > 12; }
        Vehicle NewCar(RouteFollower r, int look) { var id = new[] { "minnow", "minnow", "ridgeback", "kestrel", "minnow", "mule", "wasp", "ridgeback" }[look % 8]; var v = Spawn(id, look / 8 % 8, r.Pos, Mathf.Atan2(r.Dir.X, r.Dir.Z) * Mathf.Rad2Deg); v.BrakeInput = 0; v.SetRail(r); Traffic.Add(v); return v; }
        void Drive(int i, float dt, P2 me)
        {
            var v = Traffic[i]; if (v.Rail == null) { Adopt(v); return; }
            if (v.Rail.Done || P2.Distance(v.Pos, me) > 200) { if (v.Driver != null) v.Driver.Embodied = false; Traffic.RemoveAt(i); Destroy(v.gameObject); return; }
            v.MoveRail(RailSpeed(v, false), dt);
        }
        public float RailSpeed(Vehicle v, bool urgent)
        {
            var r = v.Rail; float want = Routes.SpeedLimit(r.Pos, r.Dir) * (urgent ? 1.5f : 1); if (r.NextTurn() > .5f) want = Mathf.Min(want, 4 + r.ToNext * .45f);
            if (!urgent && Routes.MustStop(r.Pos, r.Dir, g.LightTime)) return 0;
            float ahead = 5 + v.Speed * .9f; Vector3 o = v.transform.position + Vector3.up * .7f + v.transform.forward * (v.Spec.Length * .5f + .3f);
            if (Physics.SphereCast(o, .75f, U.V(r.Dir), out var hit, ahead, 1 << U.Vehicles | 1 << U.PlayerLayer | 1 << U.People, QueryTriggerInteraction.Collide) && hit.rigidbody != v.Rb) want = Mathf.Min(want, Mathf.Max(0, (hit.distance - 2.5f) * 1.1f));
            return want;
        }
        public Body Closest(Vector3 p, float max) { Body best = null; foreach (var b in Bodies) { float d = (b.transform.position - p).magnitude; if (d < max && !b.Busy) { max = d; best = b; } } return best; }
        public Vehicle ClosestVehicle(Vector3 p, float max) { Vehicle best = null; foreach (var v in All.Concat(g.Police.Cars.Select(c => c.V))) { float d = Vector3.Distance(p, v.GetComponent<Collider>().ClosestPoint(p)); if (d < max && !v.Wrecked) { max = d; best = v; } } return best; }
        public void Panic(Vector3 at, float r, float t) { foreach (var b in Bodies) if ((b.transform.position - at).magnitude < r) b.Scare(at, t); }
    }

    /// <summary>Patrouilles, enquêtes et poursuites.</summary>
    public sealed class Police : MonoBehaviour
    {
        public sealed class Unit { public Vehicle V; public Human Officer; public float Stuck, Reverse, Think; public P2 Goal; public bool Foot; }
        Game g; public readonly List<Unit> Cars = new List<Unit>(); float spawn; public bool SeesPlayer { get; private set; } public float Nearest { get; private set; } = 999; readonly Rng rng = new Rng(5); float sight;
        public static Police Create(Game g) { var p = new GameObject("Police").AddComponent<Police>(); p.g = g; return p; }
        public void Tick(float dt)
        {
            var law = g.Law; bool chase = law.State == LawState.Pursuit || law.State == LawState.Searching; int want = chase ? 1 + law.Heat : 2; var me = g.Player.Pos; Vector3 mp = g.Player.transform.position;
            if ((spawn -= dt) <= 0) { spawn = chase ? 3 : 6; if (Cars.Count < want) Add(me); }
            Nearest = 999; bool look = (sight -= dt) <= 0; if (look) { sight = .2f; SeesPlayer = false; }
            for (int i = Cars.Count - 1; i >= 0; i--)
            {
                var c = Cars[i]; if (c.V == null || c.V.PlayerDriven) { if (c.Officer != null) Destroy(c.Officer.gameObject); if (c.V != null) c.V.SetSiren(false); Cars.RemoveAt(i); continue; }
                float d = P2.Distance(c.V.Pos, me); if (d > (chase ? 260 : 220) || c.V.Wrecked && d > 60) { if (c.Officer != null) Destroy(c.Officer.gameObject); Destroy(c.V.gameObject); Cars.RemoveAt(i); continue; }
                Vector3 eye = c.Foot ? c.Officer.transform.position + Vector3.up * 1.6f : c.V.transform.position + Vector3.up * 1.6f; float dist = Vector3.Distance(eye, mp); Nearest = Mathf.Min(Nearest, dist - (c.Foot ? 0 : 2)); if (look && dist < (chase ? 95 : 55) && !Physics.Linecast(eye, mp + Vector3.up, U.WorldMask)) SeesPlayer = true;
                c.V.SetSiren(chase && !c.V.Wrecked); if (c.Foot) OnFoot(c, dt, chase); else if (chase) Pursue(c, dt); else Patrol(c, dt);
            }
        }
        void Add(P2 me)
        {
            for (int t = 0; t < 10; t++) { var a = rng.Pick(g.City.Lots); var r = new RouteFollower(Routes.Drive(a.Curb, rng.Pick(g.City.Lots).Curb)); for (int s = 0; s < 50 && !r.Done; s++) { float d = P2.Distance(r.Pos, me); if (d > 95 && d < 180) { var v = g.Population.Spawn("warden", 0, r.Pos, Mathf.Atan2(r.Dir.X, r.Dir.Z) * Mathf.Rad2Deg); v.BrakeInput = 0; v.SetRail(r); Cars.Add(new Unit { V = v }); return; } r.Advance(25); } }
        }
        void Patrol(Unit c, float dt)
        {
            bool investigate = g.Law.State == LawState.Investigating;
            if (c.V.Rail == null && (c.Stuck += dt) > 4 && !c.V.Wrecked) { c.Stuck = 0; c.V.SetRail(NewRoute(c, investigate)); }
            if (c.V.Rail == null) { c.V.Throttle = 0; c.V.BrakeInput = 1; return; }
            if (investigate && P2.Distance(c.V.Rail.Target, g.Law.LastSeen) > 60 && Cars[0] == c) c.V.SetRail(NewRoute(c, true));
            if (c.V.Rail.Done) { if (!investigate) c.V.SetRail(NewRoute(c, false)); return; } c.V.MoveRail(g.Population.RailSpeed(c.V, investigate), dt);
        }
        RouteFollower NewRoute(Unit c, bool scene) => new RouteFollower(Routes.Drive(c.V.Pos, scene ? g.Law.LastSeen : rng.Pick(g.City.Lots).Curb));
        void Pursue(Unit c, float dt)
        {
            var v = c.V; if (v.Rail != null) { v.Knock(); v.BrakeInput = 0; } P2 last = g.Law.LastSeen; Vector3 to = U.V(last, v.transform.position.y) - v.transform.position; float d = to.magnitude;
            if ((c.Think -= dt) <= 0)
            {   // Ligne droite si la voie est libre, sinon on suit les rues.
                c.Think = .5f; bool clear = d < 90 && !Physics.Linecast(v.transform.position + Vector3.up * 1.2f, U.V(last, 1.2f), U.WorldMask); if (clear) c.Goal = last; else { var r = new RouteFollower(Routes.Drive(v.Pos, last)); r.Advance(18 + v.Speed * .6f); c.Goal = r.Pos; }
            }
            Vector3 aim = v.transform.InverseTransformPoint(U.V(c.Goal, v.transform.position.y)); float ang = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg; if (c.Reverse > 0) { c.Reverse -= dt; v.Throttle = -1; v.Steer = -Mathf.Sign(ang); v.BrakeInput = 0; return; }
            v.Steer = Mathf.Clamp(ang / 28, -1, 1); float cap = Mathf.Lerp(34, 8, Mathf.Clamp01(Mathf.Abs(ang) / 60)); bool foot = g.Player.Car == null || g.Player.Speed < 2; if (foot && d < 22) cap = Mathf.Min(cap, d * .5f); v.Throttle = v.Forward < cap ? .95f : 0; v.BrakeInput = v.Forward > cap + 3 ? .8f : 0; v.Handbrake = Mathf.Abs(ang) > 70 && v.Speed > 9;
            c.Stuck = v.Speed < 1.2f && d > 10 ? c.Stuck + dt : 0; if (c.Stuck > 1.6f) { c.Stuck = 0; c.Reverse = 1.4f; }
            if (foot && d < 13 && v.Speed < 3 && !v.Wrecked) { c.Foot = true; v.Throttle = v.Steer = 0; v.BrakeInput = 1; c.Officer = Human.Create(transform); c.Officer.WearRandom(v.Id, true); c.Officer.transform.position = v.transform.position - v.transform.right * 1.6f; }
        }
        void OnFoot(Unit c, float dt, bool chase)
        {
            var o = c.Officer.transform; bool back = !chase || g.Player.Speed > 7.5f || P2.Distance(U.P(o.position), g.Player.Pos) > 45; Vector3 goal = back ? c.V.transform.position - c.V.transform.right * 1.5f : g.Player.transform.position, dir = goal - o.position; dir.y = 0; float d = dir.magnitude; if (back && d < 1.3f) { Destroy(c.Officer.gameObject); c.Officer = null; c.Foot = false; c.Stuck = 0; return; }
            dir /= Mathf.Max(d, .01f); if (Physics.Raycast(o.position + Vector3.up, dir, 1.5f, U.SolidMask)) dir = Quaternion.Euler(0, 75, 0) * dir; float s = d > 1.6f ? (back ? 3.5f : 5.6f) : 0; var p = o.position + dir * s * dt; p.y = U.GroundY(U.P(p)); o.position = p; if (s > 0) o.rotation = Quaternion.Slerp(o.rotation, Quaternion.LookRotation(dir), dt * 9); c.Officer.Speed = s; c.Officer.Pose = s > 0 ? Pose.Move : Pose.Talk;
        }
        public void StandDown() { foreach (var c in Cars) { if (c.Officer != null) Destroy(c.Officer.gameObject); if (c.V != null && !c.V.PlayerDriven) Destroy(c.V.gameObject); } Cars.Clear(); }
    }
}
