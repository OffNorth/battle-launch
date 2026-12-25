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
        public IEnumerable<Vehicle> All { get { foreach (var v in Traffic) if (Ok(v)) yield return v; foreach (var l in parked.Values) foreach (var v in l) if (Ok(v)) yield return v; foreach (var v in Loose) if (Ok(v)) yield return v; foreach (var v in sky) if (Ok(v)) yield return v; foreach (var c in g.Police.Cars) if (Ok(c.V)) yield return c.V; if (g.Online != null) foreach (var f in g.Online.Friends) if (Ok(f.Car)) yield return f.Car; } }

        void Park(Block b)
        {
            var r = new Rng(b.Id * 13 + g.Clock.Day); var l = new List<Vehicle>(); parked[b.Id] = l;
            foreach (var q in b.Berths)
            {
                bool calm = q.District is District.Residential or District.OldTown or District.Villas; if (!r.Chance(calm ? .24f : .34f)) continue;
                string id = q.District switch { District.Port or District.Industrial => r.Pick(new[] { "mule", "drover", "porter" }), District.Villas => r.Pick(new[] { "vesper", "kestrel", "regent" }), District.Countryside => r.Pick(new[] { "drover", "flea", "ridgeback" }), District.Residential => r.Pick(new[] { "minnow", "minnow", "ridgeback", "wasp", "drover", "moth" }), District.OldTown or District.Campus => r.Pick(new[] { "moth", "minnow", "regent", "moth", "cab" }), _ => r.Pick(new[] { "minnow", "kestrel", "wasp", "ridgeback", "cab", "regent" }) };
                foreach (var lot in b.Lots) if (lot.Kind == LotKind.Hospital && P2.Distance(lot.Curb, q.Pos) < 9) id = "mercy"; l.Add(Spawn(id, r.Range(0, 8), q.Pos, U.Yaw(q.Dir)));
            }
            foreach (var (_, at, yaw, id) in City.Stands) if (g.City.BlockAt(at) == b) l.Add(Spawn(id, r.Range(0, 8), at, yaw)); foreach (var (at, yaw, id) in City.Motors) if (g.City.BlockAt(at) == b) l.Add(Spawn(id, 0, at, yaw));
            for (int k = 0; k < g.City.BoatDocks.Length; k++) if (g.City.BlockAt(g.City.BoatDocks[k]) == b) l.Add(Boat(r.Range(0, 8), g.City.BoatDocks[k], k == 1 ? "dart" : "skimmer", U.Yaw(g.City.Docks[k].Dir)));
            var dune = g.City.Docks[2].Root - g.City.Docks[2].Dir * 16 + new P2(-g.City.Docks[2].Dir.Z, g.City.Docks[2].Dir.X) * 12; if (g.City.BlockAt(dune) == b) l.Add(Spawn("flea", 3, dune, 0));
        }
        /// <summary>Refait les maillages des véhicules et des passants après un changement de jeu de matériaux.</summary>
        public void Redress() { Vehicle.Forget(); Human.Forget(); Body.Forget(); foreach (var v in All) v.Repaint(v.Paint); foreach (var b in Bodies) b.Redress(); foreach (var a in Actors) { a.Dress(); a.Look.Rearm(); } g.Police.Redress(); }
        public Vehicle Boat(int paint, P2 d, string id = "skimmer", float yaw = 0) { var v = Vehicle.Create(this, Catalog.Vehicle(id), paint, U.V(d, City.SeaLevel + .1f), yaw); v.BrakeInput = 1; v.Crashed = g.OnCrash; return v; }
        /// <summary>Vrai quand la ville est refaite sur place : les voitures garées reviendront avec leur rue, même sous les yeux du joueur.</summary>
        public bool Emptying;
        void Unpark(Block b) { if (!parked.TryGetValue(b.Id, out var l)) return; foreach (var v in l) if (Ok(v)) { if (v.PlayerDriven || v.Owned != null || !Emptying && P2.Distance(v.Pos, g.Player.Pos) < 90) Loose.Add(v); else v.QueueFree(); } parked.Remove(b.Id); }
        /// <summary>Pose un véhicule à plat sur la chaussée ; `y` : niveau voulu, quand un pont passe là.</summary>
        public Vehicle Spawn(string id, int paint, P2 at, float yaw, float y = float.NaN) { var s = Catalog.Vehicle(id); var v = Vehicle.Create(this, s, paint, U.V(at, U.GroundY(at, y) + .02f), yaw); v.GlobalBasis = U.Lay(at, yaw, s.Length * .31f, s.Width * .4f, y); v.ResetPhysicsInterpolation(); v.BrakeInput = 1; v.Crashed = g.OnCrash; return v; }
        public void Adopt(Vehicle v) { Traffic.Remove(v); foreach (var l in parked.Values) l.Remove(v); if (!Loose.Contains(v)) Loose.Add(v); if (v.Driver != null) { v.Driver.Embodied = false; v.Driver = null; } }

        /// <summary>Figurants descendus d'un véhicule.</summary>
        public readonly List<Actor> Actors = new(); public Actor Cast(Actor a) { Actors.Add(a); return a; }
        /// <summary>Rend à sa vie un habitant tiré de sa voiture : il repart à pied de l'endroit où il se trouve.</summary>
        public void Resume(Citizen c, Transform3D at, Vector3 danger, float down)
        {
            g.Society.Stranded(c, U.P(at.Origin)); var b = pool.Count > 0 ? pool.Pop() : Body.Create(this); b.Bind(c, g); b.GlobalTransform = at.Orthonormalized(); b.ResetPhysicsInterpolation(); Bodies.Add(b); b.Scare(danger, 7);
        }

        /// <summary>Gens encore debout, à portée d'une balle.</summary>
        public void Marks(List<Guns.Mark> l) { foreach (var b in Bodies) if (!b.IsDown && b.Visible) l.Add(new Guns.Mark(b.GlobalPosition, 1.72f, false, b)); foreach (var a in Actors) if (a.Upright) l.Add(new Guns.Mark(a.GlobalPosition, 1.78f, a.Hostile, a)); }
        /// <summary>Nombre de témoins possibles autour d'un point.</summary>
        public int Crowd(Vector3 at, float r) { int n = 0; foreach (var b in Bodies) if (b.GlobalPosition.DistanceTo(at) < r) n++; foreach (var a in Actors) if (a.GlobalPosition.DistanceTo(at) < r) n++; foreach (var v in near) if (v.Manned && v.GlobalPosition.DistanceTo(at) < r * .7f) n++; return n; }

        public void Tick(float dt)
        {
            for (int i = Actors.Count - 1; i >= 0; i--) { var a = Actors[i]; a.Tick(dt); if (a.Finished) { if (a.Who != null) a.Who.Embodied = false; Actors.RemoveAt(i); a.QueueFree(); } }
            var me = g.Player.Pos; near.Clear(); foreach (var v in All) if (P2.Distance(v.Pos, me) < 220 && !(v.IsAir && v.Alt > 3)) near.Add(v); Sky(dt); bool high = g.Player.Aboard is { IsAir: true } craft && craft.Alt > 70;
            if ((scan -= dt) <= 0)
            {
                scan = .4f; for (int i = Bodies.Count - 1; i >= 0; i--) { var b = Bodies[i]; if (P2.Distance(b.Pos, me) < 112 && (b.Busy || Seen(b.Who))) continue; b.Unbind(); Bodies.RemoveAt(i); pool.Push(b); }
                // Les plus proches d'abord, quatre corps au plus par passage.
                queue.Clear(); if (!high) foreach (var c in g.Society.People) { if (c.Embodied || !Seen(c)) continue; float d = P2.Distance(c.Travelling || !c.At.Open ? c.Position : c.At.Center, me); if (d < 95 && d > 3) queue.Add((d, c)); } queue.Sort((a, b) => a.d.CompareTo(b.d)); for (int i = 0; i < queue.Count && i < 4 && Bodies.Count < g.Quality.MaxPeople; i++) { var b = pool.Count > 0 ? pool.Pop() : Body.Create(this); b.Bind(queue[i].c, g); Bodies.Add(b); }
                // Une rue trop vide pour l'heure et le quartier fait sortir les voisins, un ou deux à la fois.
                int crowd = Mathf.RoundToInt(g.Quality.MaxPeople * g.Society.Bustle(me)) - Bodies.Count; if (crowd > 0 && g.Society.Stir(me) && crowd > 8) g.Society.Stir(me);
                for (int i = Loose.Count - 1; i >= 0; i--) { var v = Loose[i]; if (!Ok(v)) Loose.RemoveAt(i); else if (v.Lost != null && !v.PlayerDriven && v.Speed < .6f && (v.Rest += .4f) > 4)
                    {   // Après un choc, le conducteur repart ; une épave est remorquée.
                        if (v.Wrecked || v.GlobalBasis.Y.Y < .7f) { if (v.Rest > 18 && P2.Distance(v.Pos, me) > 14) { v.QueueFree(); Loose.RemoveAt(i); } } else { var to = v.Lost.Target; v.Lost = null; v.SetRail(Routes.Drive(v.Pos, to, v.Dir, v.GlobalPosition.Y)); v.BrakeInput = 0; Loose.RemoveAt(i); Traffic.Add(v); }
                    }
                    else if (!v.PlayerDriven && v.Owned == null && P2.Distance(v.Pos, me) > 170) { v.QueueFree(); Loose.RemoveAt(i); } }
            }
            foreach (var b in Bodies) { b.Tick(dt, g); if (b.IsDown) continue; foreach (var v in near) if (v.Speed > 3 && v.Rail == null && Touches(v, b.Pos, .35f)) { if (v.PlayerDriven) g.PedestrianHit(b, v); else b.KnockDown(); Body kind = null; float bd = 20; foreach (var o in Bodies) { float d = P2.Distance(o.Pos, b.Pos); if (d < bd && !o.Busy && o != b && o.Who.Traits.Warmth + o.Who.Traits.Courage > .9f) { bd = d; kind = o; } } kind?.Help(b); break; } }
            if ((spawn -= dt) <= 0) { spawn = .35f; if (Traffic.Count < g.Quality.MaxCars && !(high && Traffic.Count > g.Quality.MaxCars / 2)) SpawnCar(me); }
            for (int i = Traffic.Count - 1; i >= 0; i--)
            {
                var v = Traffic[i]; if (!Ok(v)) { Traffic.RemoveAt(i); continue; } if (v.Rail == null) { Adopt(v); continue; } if (v.Rail.Done || P2.Distance(v.Pos, me) > 240) { if (v.Driver != null) v.Driver.Embodied = false; Traffic.RemoveAt(i); v.QueueFree(); continue; } Roll(v, v.Scared > 0, dt);
            }
        }
        // ---- Trafic aérien ----------------------------------------------------------------
        readonly List<Vehicle> sky = new(); readonly float[] orbit = { .4f, 3.6f }, absent = new float[2]; P2 hub; float roof = 190;
        /// <summary>Un avion et un hélicoptère tournent au loin au-dessus de la ville. Abattus, ils tombent pour de bon et reviennent plus tard.</summary>
        void Sky(float dt)
        {
            if (!g.Quality.Flights) { foreach (var v in sky) if (Ok(v)) v.QueueFree(); sky.Clear(); return; } var me = g.Player.Pos; if (sky.Count == 0) { hub = me; sky.Add(null); sky.Add(null); } if (P2.Distance(hub, me) > 1200) { hub = me; foreach (var v in sky) if (Ok(v)) v.ResetPhysicsInterpolation(); } hub += (me - hub) * Mathf.Min(1, dt * .12f); roof = Mathf.Lerp(roof, Mathf.Max(170, Map.Relief(hub) + 120), Mathf.Min(1, dt * .2f));
            for (int i = 0; i < 2; i++)
            {
                var v = sky[i]; if (!Ok(v)) { if ((absent[i] -= dt) > 0) continue; var s = Catalog.Vehicle(i == 0 ? "skylark" : "heron"); sky[i] = v = Vehicle.Create(this, s, 3 + i * 2, new Vector3(hub.X, 300, -hub.Z), 0); v.Crashed = g.OnCrash; v.Crew(40 + i); v.Hush(); }
                if (v.Health <= 0) { v.Plunge(i == 0 ? 38 : 22); v.Crew(-1); sky[i] = null; absent[i] = 90; Loose.Add(v); continue; } float r = i == 0 ? 360 : 230, speed = i == 0 ? 40 : 26; orbit[i] += speed / r * dt; float a = orbit[i] * (i == 0 ? 1 : -1); var at = hub + new P2(Mathf.Cos(a), Mathf.Sin(a)) * r; var dir = new P2(-Mathf.Sin(a), Mathf.Cos(a)) * (i == 0 ? 1 : -1); bool first = !v.Cruising; v.Glide(new Vector3(at.X, roof + (i == 0 ? 45 : 0) + Mathf.Sin(orbit[i] * 2.3f) * 9, -at.Z), U.Yaw(dir), i == 0 ? -20 : 9); if (first) v.ResetPhysicsInterpolation();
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
            for (int t = 0; t < 4; t++) if (Lane(me, 95, 200, out var at, out var dir, out float y) && Free(at)) { NewCar(Routes.Drive(at, rng.Pick(g.City.Lots), dir, y), rng.Range(0, 9999)); return; }
        }
        /// <summary>Tire au sort un point d'une file de circulation, entre deux distances ; les grands axes sont plus fréquentés.</summary>
        public bool Lane(P2 me, float min, float max, out P2 at, out P2 dir, out float y)
        {
            at = dir = default; y = 0; float sum = 0; foreach (var r in Map.Roads)
            {
                float a = r.TrimA + 9, z = r.Length - r.TrimB - 9; if (z <= a) continue; float s = rng.Range(a, z), d = P2.Distance(r.At(s), me); if (d < min || d > max) continue; float w = r.Class switch { RoadClass.Highway => 3, RoadClass.Boulevard => 2.4f, RoadClass.Avenue => 1.7f, RoadClass.Street => 1, RoadClass.Lane => .3f, RoadClass.Track => .1f, _ => .4f }; sum += w; if (rng.Value() * sum > w) continue;
                int side = r.OneWay || rng.Chance(.5f) ? 1 : -1; at = r.At(s, side * r.Lane(rng.Range(0, r.Lanes))); dir = r.Dir(s) * side; y = r.Y != null ? r.Level(s) : Map.Terrain(at);
            }
            return sum > 0;
        }
        bool Free(P2 p) { foreach (var v in near) if (P2.Distance(v.Pos, p) < 10) return false; return P2.Distance(g.Player.Pos, p) > 12; }
        static readonly string[] Common = { "minnow", "minnow", "ridgeback", "kestrel", "minnow", "cab", "wasp", "drover", "regent", "moth", "porter", "liner", "minnow", "ridgeback", "vesper", "cab" };
        Vehicle NewCar(RouteFollower r, int look, string id = null) { var v = Spawn(id ?? Common[look % 16], look / 16 % 8, r.Pos, U.Yaw(r.Dir), r.Level); v.BrakeInput = 0; v.SetRail(r); Traffic.Add(v); v.Crew(look); return v; }
        /// <summary>Fait avancer un véhicule sur son itinéraire.</summary>
        public void Roll(Vehicle v, bool urgent, float dt)
        {
            v.Held = false; float go = RailSpeed(v, urgent); if (go > 2.5f) v.Wait = v.Pause = 0; else if (go < .3f) { if (v.Held) v.Pause += dt; else v.Wait += dt; } v.MoveRail(go, dt);
        }
        readonly P2[] way = new P2[40]; readonly float[] run = new float[40]; readonly Dictionary<int, Vehicle> crossing = new();
        float RailSpeed(Vehicle v, bool urgent)
        {
            var r = v.Rail; float want = r.Cap * (urgent ? 1.45f : 1), half = v.Spec.Length * .5f; var m = r.Next; if (m != null && !m.Foot && !urgent) { float line = r.Gap(m) - half; if (line > -.8f && line < 80 && Yields(v, m, line)) { v.Held = true; want = line < .5f ? 0 : Mathf.Min(want, Mathf.Sqrt(line * 7)); } }
            // Obstacles le long du trajet à venir, virages compris.
            float reach = 6 + v.Speed * 1.15f + half, gap = reach; int n = 1; way[0] = v.Pos; run[0] = 0; for (int i = r.Index; i < r.Points.Count && n < way.Length && run[n - 1] < reach; i++) { float l = P2.Distance(way[n - 1], r.Points[i]); if (l < .3f) continue; way[n] = r.Points[i]; run[n] = run[n - 1] + l; n++; }
            void See(P2 p, float y, float along, float side)
            {
                if (Mathf.Abs(y - v.GlobalPosition.Y) > 3 || P2.Distance(p, v.Pos) > gap + 6) return; for (int i = 1; i < n && run[i - 1] < gap + along; i++) { var e = way[i] - way[i - 1]; float l = run[i] - run[i - 1]; var d = p - way[i - 1]; float a = (d.X * e.X + d.Z * e.Z) / l, s = Mathf.Abs(d.X * e.Z - d.Z * e.X) / l; if (a < (i == 1 ? .01f : -1) || a > l + 1 || s > v.Spec.Width * .5f + side) continue; float at = run[i - 1] + a - along; if (at < gap) gap = at; }
            }
            foreach (var o in near) if (o != v && (v.Wait < 12 || o.PlayerDriven || o.Rail != null && o.Id < v.Id) && (!urgent || o.Speed < 2)) See(o.Pos, o.GlobalPosition.Y, o.Spec.Length * .5f, 1.1f); if (g.Player.Car == null) See(g.Player.Pos, g.Player.GlobalPosition.Y, .5f, .5f); foreach (var b in Bodies) See(b.Pos, b.GlobalPosition.Y, .5f, .5f);
            return gap < reach ? Mathf.Min(want, Mathf.Max(0, (gap - half - 2) * 1.1f)) : want;
        }
        /// <summary>Faut-il s'arrêter à la ligne ? Feux, stops (chacun son tour) et priorité à l'anneau des ronds-points.</summary>
        bool Yields(Vehicle v, Mark m, float line)
        {
            var n = m.Node; switch (n.Kind)
            {
                case NodeKind.Lights:
                    int light = Routes.Light(n, m.Arm, g.LightTime); if (light == 0) { v.Pause = 0; return true; } if (light == 1) return line > v.Speed * v.Speed / 9; if (m.Turn < .5f || line > 7 || v.Pause > 9) return false;
                    foreach (var o in near) if (o != v && o.Rail?.Next is { Foot: false } q && q.Node == n && q.Arm != m.Arm && q.Turn < .5f && o.Speed > 1.5f && Routes.Light(n, q.Arm, g.LightTime) != 0) { float d = o.Rail.Gap(q); if (d < 24 && d > -12) return true; } return false;
                case NodeKind.Stop:
                    if (crossing.TryGetValue(n.Id, out var h) && h == v) return false; if (line > 2.4f) return true; if (h != null && Ok(h) && h.Rail?.Next?.Node == n && P2.Distance(h.Pos, n.Pos) < 45 && v.Pause < 12) return true; crossing[n.Id] = v; return false;
                case NodeKind.Round:
                    if (line > 6 || v.Pause > 10) return false; float me = Mathf.Atan2(v.Pos.Z - n.Pos.Z, v.Pos.X - n.Pos.X); foreach (var o in near) { if (o == v || o.Speed < .8f) continue; var e = o.Pos - n.Pos; float d = e.Length; if (d > n.Ro + 1.5f || d < n.Ri - 1) continue; float a = Mathf.PosMod(me - Mathf.Atan2(e.Z, e.X), Mathf.Tau); if (a > .05f && a * n.Ro < 17) return true; } return false;
                default: return false;
            }
        }
        /// <summary>Une voiture arrive-t-elle sur ce passage piéton ?</summary>
        public bool Coming(P2 p) { foreach (var v in near) { if (v.Speed < 2) continue; var d = p - v.Pos; var f = v.Dir; float a = d.X * f.X + d.Z * f.Z; if (a > 0 && a < 4 + v.Speed * 1.7f && Mathf.Abs(d.X * f.Z - d.Z * f.X) < 4) return true; } return false; }
        public Body Closest(P2 p, float max) { Body best = null; foreach (var b in Bodies) { float d = P2.Distance(b.Pos, p); if (d < max && !b.Busy) { max = d; best = b; } } return best; }
        public Vehicle ClosestVehicle(Vector3 at, float max)
        {
            Vehicle best = null; var p = U.P(at); foreach (var v in near) { if (!Ok(v) || v.Wrecked || !v.Usable || Mathf.Abs(v.GlobalPosition.Y - at.Y) > 2.5f) continue; var d = p - v.Pos; var f = v.Dir; float a = Mathf.Max(0, Mathf.Abs(d.X * f.X + d.Z * f.Z) - v.Spec.Length * .5f), s = Mathf.Max(0, Mathf.Abs(d.X * f.Z - d.Z * f.X) - v.Spec.Width * .5f), q = Mathf.Sqrt(a * a + s * s); if (q < max) { max = q; best = v; } } return best;
        }
        public void Panic(Vector3 at, float r, float t) { foreach (var b in Bodies) if (b.GlobalPosition.DistanceTo(at) < r) b.Scare(at, t); foreach (var a in Actors) if (a.GlobalPosition.DistanceTo(at) < r) a.Scare(at, t); }
    }

    /// <summary>Suit un itinéraire en conduite libre ; ne le recalcule que si la cible bouge ou si la voiture s'en écarte.</summary>
    public sealed class Pilot
    {
        RouteFollower r; P2 target; public void Reset() => r = null;
        /// <summary>Vitesse raisonnable là où l'on vise.</summary>
        public float Cap => r?.Cap ?? 10;
        public P2 Aim(Vehicle v, P2 to, float ahead)
        {
            var from = v.Pos; if (r == null || P2.Distance(to, target) > 25 || P2.Distance(r.Pos, from) > ahead + 22) { target = to; r = Routes.Drive(from, to, v.Dir, v.GlobalPosition.Y); }
            for (int i = 0; i < 60 && !r.Done && P2.Distance(r.Pos, from) < ahead; i++) r.Advance(1); return r.Pos;
        }
    }

    /// <summary>Patrouilles, enquêtes et poursuites.</summary>
    public sealed partial class Police : Node3D
    {
        public sealed class Unit { public Vehicle V; public Human Officer; public float Stuck, Reverse, Think, Life = 100, Shot, Gone; public bool Down; public P2 Goal; public bool Foot; public readonly Pilot Pilot = new(); }
        Game g; public bool Enabled = true; public readonly List<Unit> Cars = new(); float spawn = 3, sight; public bool SeesPlayer { get; private set; } public float Nearest { get; private set; } = 999; readonly Rng rng = new(5);
        public static Police Create(Game g) { var p = new Police { g = g, Name = "Police" }; g.AddChild(p); return p; }
        void Drop(int i, bool free) { var c = Cars[i]; c.Officer?.QueueFree(); if (IsInstanceValid(c.V)) { c.V.SetSiren(false); if (free) c.V.QueueFree(); } Cars.RemoveAt(i); }
        public void Tick(float dt)
        {
            if (!Enabled) { SeesPlayer = false; Nearest = 999; return; } var law = g.Law; bool chase = law.State is LawState.Pursuit or LawState.Searching; int want = chase ? 1 + law.Heat : 2; var me = g.Player.Pos; var mp = g.Player.GlobalPosition; if ((spawn -= dt) <= 0) { spawn = chase ? 3 : 6; int able = 0; foreach (var c in Cars) if (!c.Down) able++; if (able < want && Cars.Count < want + 3) Add(me); } Nearest = 999; bool look = (sight -= dt) <= 0; if (look) { sight = .2f; SeesPlayer = g.Population.OfficerSees(mp); }
            for (int i = Cars.Count - 1; i >= 0; i--)
            {
                var c = Cars[i]; if (!IsInstanceValid(c.V) || c.V.PlayerDriven) { Drop(i, false); continue; } float d = P2.Distance(c.V.Pos, me); if (d > (chase ? 260 : 220) || c.V.Wrecked && d > 60) { Drop(i, true); continue; }
                if (c.Down) { c.V.SetSiren(false); if ((c.Gone += dt) > 25 && d > 55 || d > 140) Drop(i, true); continue; }
                var eye = (c.Foot ? c.Officer.GlobalPosition : c.V.GlobalPosition) + Vector3.Up * 1.6f; float dist = eye.DistanceTo(mp); Nearest = Mathf.Min(Nearest, dist - (c.Foot ? 0 : 2)); if (look && dist < (chase ? 95 : 55) && !U.Ray(this, eye, mp + Vector3.Up, U.World, out _)) SeesPlayer = true;
                c.V.SetSiren(chase && !c.V.Wrecked); if (c.Foot) OnFoot(c, dt, chase); else if (chase) Pursue(c, dt); else Patrol(c, dt);
            }
        }
        void Add(P2 me)
        {
            for (int t = 0; t < 6; t++) if (g.Population.Lane(me, 100, 190, out var at, out var dir, out float y)) { var v = g.Population.Spawn("warden", 0, at, U.Yaw(dir), y); v.BrakeInput = 0; v.SetRail(Routes.Drive(at, rng.Pick(g.City.Lots), dir, y)); v.Crew(v.Id); Cars.Add(new Unit { V = v }); return; }
        }
        void Patrol(Unit c, float dt)
        {
            bool inv = g.Law.State == LawState.Investigating; var v = c.V; if (v.Rail == null) { v.Throttle = 0; v.BrakeInput = 1; if (!v.Wrecked && (c.Stuck += dt) > 3) { c.Stuck = 0; v.SetRail(NewRoute(c, inv)); } return; }
            if (inv && P2.Distance(v.Rail.Target, g.Law.LastSeen) > 60 && Cars[0] == c) v.SetRail(NewRoute(c, true)); if (v.Rail.Done) { if (!inv) v.SetRail(NewRoute(c, false)); return; } g.Population.Roll(v, inv, dt);
        }
        RouteFollower NewRoute(Unit c, bool scene) => scene ? Routes.Drive(c.V.Pos, g.Law.LastSeen, c.V.Dir, c.V.GlobalPosition.Y) : Routes.Drive(c.V.Pos, rng.Pick(g.City.Lots), c.V.Dir, c.V.GlobalPosition.Y);
        void Pursue(Unit c, float dt)
        {
            var v = c.V; if (v.Rail != null) { v.Knock(); v.BrakeInput = 0; } P2 last = g.Law.LastSeen; float d = P2.Distance(last, v.Pos);
            if ((c.Think -= dt) <= 0) { c.Think = .5f; if (d < 90 && !U.Ray(this, v.GlobalPosition + Vector3.Up * 1.2f, U.V(last, U.GroundY(last, g.Player.GlobalPosition.Y) + 1.2f), U.World, out _)) c.Goal = last; else c.Goal = c.Pilot.Aim(v, last, 8 + v.Speed * .5f); }
            float ang = U.Delta(U.Yaw(v.Dir), U.Yaw(c.Goal - v.Pos)); if (c.Reverse > 0) { c.Reverse -= dt; v.Throttle = -1; v.Steer = -Mathf.Sign(ang); v.BrakeInput = 0; v.Handbrake = false; return; }
            v.Steer = Mathf.Clamp(ang / 28, -1, 1); float cap = Mathf.Lerp(34, 8, Mathf.Clamp(Mathf.Abs(ang) / 60, 0, 1)); bool foot = g.Player.Car == null || g.Player.Speed < 2; if (foot && d < 22) cap = Mathf.Min(cap, d * .5f); v.Throttle = v.Forward < cap ? .95f : 0; v.BrakeInput = v.Forward > cap + 3 ? .8f : 0; v.Handbrake = Mathf.Abs(ang) > 70 && v.Speed > 9;
            c.Stuck = v.Speed < 1.2f && d > 10 ? c.Stuck + dt : 0; if (c.Stuck > 1.6f) { c.Stuck = 0; c.Reverse = 1.4f; c.Pilot.Reset(); }
            if (foot && d < 13 && v.Speed < 3 && !v.Wrecked) { c.Foot = true; v.Throttle = v.Steer = 0; v.BrakeInput = 1; v.Aboard(false); c.Officer = Human.Create(this); c.Officer.WearRandom(v.Id, true); c.Officer.GlobalPosition = v.GlobalPosition - v.GlobalBasis.X * 1.6f; c.Officer.ResetPhysicsInterpolation(); }
        }
        void OnFoot(Unit c, float dt, bool chase)
        {
            var o = c.Officer; bool hot = chase && (g.Law.Heat >= 3 || g.Guns.Hot > 0) && SeesPlayer; o.Arm(hot ? "pistol" : null); o.Aiming = false; float gap = o.GlobalPosition.DistanceTo(g.Player.GlobalPosition); if (hot && gap < 34) { Duel(c, o, gap, dt); if (gap < 17) return; }
            bool back = !chase || g.Player.Speed > 7.5f || P2.Distance(U.P(o.GlobalPosition), g.Player.Pos) > 45; Vector3 goal = back ? c.V.GlobalPosition - c.V.GlobalBasis.X * 1.5f : g.Player.GlobalPosition, dir = goal - o.GlobalPosition; dir.Y = 0; float d = dir.Length(); if (back && d < 1.3f) { c.V.Aboard(true); o.QueueFree(); c.Officer = null; c.Foot = false; c.Stuck = 0; return; }
            dir /= Mathf.Max(d, .01f); var e = o.GlobalPosition + Vector3.Up; if (d > 2 && U.Ray(this, e, e + dir * 1.5f, U.World | U.Vehicles, out _)) dir = dir.Rotated(Vector3.Up, -1.3f); float s = d > 1.6f ? (back ? 3.5f : 5.6f) : 0; var p = o.GlobalPosition + dir * s * dt; p.Y = U.GroundY(p); o.GlobalPosition = p; if (s > 0) o.GlobalBasis = o.GlobalBasis.Orthonormalized().Slerp(new Basis(Vector3.Up, -Mathf.DegToRad(U.Yaw(U.P(dir)))), Mathf.Min(1, dt * 9)).Orthonormalized(); o.Speed = s; o.Pose = s > 0 ? Pose.Move : Pose.Talk;
        }
        /// <summary>L'agent s'arrête, vise et tire au coup par coup.</summary>
        void Duel(Unit c, Human o, float gap, float dt)
        {
            var to = g.Player.GlobalPosition + Vector3.Up * 1.1f - (o.GlobalPosition + Vector3.Up * 1.42f); if (gap < 17) { o.GlobalBasis = o.GlobalBasis.Orthonormalized().Slerp(new Basis(Vector3.Up, -Mathf.DegToRad(U.Yaw(U.P(to)))), Mathf.Min(1, dt * 9)).Orthonormalized(); o.Speed = 0; o.Pose = Pose.Move; } o.Aiming = true; o.AimPitch = Mathf.Atan2(to.Y, new Vector2(to.X, to.Z).Length()); if ((c.Shot -= dt) > 0 || o.AimWeight < .95f || gap > 17) return; c.Shot = rng.Range(.55f, 1.25f); g.Guns.Against(o, Arsenal.Of("pistol"), .5f);
        }
        public void Marks(List<Guns.Mark> l) { foreach (var c in Cars) if (c.Foot && !c.Down && IsInstanceValid(c.Officer)) l.Add(new Guns.Mark(c.Officer.GlobalPosition, 1.78f, true, c)); }
        public void Redress() { foreach (var c in Cars) if (IsInstanceValid(c.Officer)) { c.Officer.WearRandom(c.V.Id, true); c.Officer.Rearm(); } }
        public void Fell(Unit u) { u.Down = true; if (u.Officer != null) { u.Officer.Arm(null); u.Officer.Aiming = false; u.Officer.Speed = 0; u.Officer.Pose = Pose.Down; } }
        /// <summary>Une voiture de patrouille vient d'être prise : elle ne fait plus partie des patrouilles.</summary>
        public void Lose(Vehicle v) { for (int i = Cars.Count - 1; i >= 0; i--) if (Cars[i].V == v) Drop(i, false); }
        public void StandDown() { for (int i = Cars.Count - 1; i >= 0; i--) Drop(i, true); }
    }
}
