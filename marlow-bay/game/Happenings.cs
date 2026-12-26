using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Ce qui se passe en ville sans le joueur : accrochages, contrôles routiers, rassemblements de voitures, courses de rue, habitués qui glissent à Minami.</summary>
    public sealed class Happenings
    {
        public enum Kind { None, Wreck, Stop, Meet, Sprint }
        readonly Game g; readonly Rng rng = new((int)(Time.GetTicksUsec() & 0xFFFFF)); public Kind On { get; private set; } public P2 At { get; private set; } public Lot Place { get; private set; } readonly List<Vehicle> cars = new(); public IReadOnlyList<Vehicle> Cars => cars; readonly List<Actor> folk = new(); public IReadOnlyList<Actor> Folk => folk; readonly List<Vehicle> locals = new(); public IReadOnlyList<Vehicle> Locals => locals;
        float wait = 35, t, near, localT; int judged = -1; bool told, joined, helped; public bool Joined => joined; OmniLight3D[] lamps = Array.Empty<OmniLight3D>();
        /// <summary>Annonce pour les nouvelles et la carte.</summary>
        public string News => On switch { Kind.Meet => "Car meet right now at " + Place.Name + ". Bring something nice.", Kind.Sprint => "Street racers reported, heading for " + Place.Name + ".", Kind.Wreck => "Collision reported in " + City.DistrictName(City.DistrictAt(At)) + ".", _ => null };
        public Happenings(Game g) => this.g = g; static bool Ok(GodotObject o) => o != null && GodotObject.IsInstanceValid(o) && !(o is Node n && n.IsQueuedForDeletion());
        bool Room => g.Quality.MaxCars > 0 && !g.InOnlineLife && !g.Engaged && !g.Race.Active && !g.Drift.Active && !g.Inn.Active && g.Law.State == LawState.Clear && g.Ending == Game.Fate.None && g.Player.Aboard is not { IsAir: true };

        public void Tick(float dt)
        {
            Regulars(dt); if (On == Kind.None) { if ((wait -= dt) > 0 || !Room) return; wait = 20; float h = g.Clock.Hour; bool night = h is > 19 or < 4; var k = night ? rng.Pick(new[] { Kind.Meet, Kind.Meet, Kind.Sprint, Kind.Sprint, Kind.Stop, Kind.Wreck }) : rng.Pick(new[] { Kind.Wreck, Kind.Stop, Kind.Stop, Kind.Wreck, Kind.Sprint }); if (k == Kind.Stop && !rng.Chance(.25f)) return; /* peu de contrôles de police */ Start(k); return; }
            t += dt; var me = g.Player.Pos; float d = P2.Distance(me, At); switch (On) { case Kind.Wreck: Wreck(dt, d); break; case Kind.Meet: Meet(dt, d); break; case Kind.Sprint: Sprint(dt); break; }
            if (On == Kind.None) return; if (d > 280 || t > 260 && d > 110 || !cars.Exists(Ok)) End();
        }
        /// <summary>Provoque un évènement près du joueur ; faux s'il n'y a pas la place.</summary>
        public bool Start(Kind k)
        {
            End(); var me = g.Player.Pos; bool ok = k switch { Kind.Wreck => Crash(me), Kind.Stop => Pull(me), Kind.Meet => Gather(me), Kind.Sprint => Launch(me), _ => false }; if (!ok) { Scrap(); return false; } On = k; t = near = 0; told = joined = helped = false; return true;
        }
        void Scrap() { foreach (var v in cars) if (Ok(v) && !v.PlayerDriven) { g.Population.Loose.Remove(v); g.Population.Traffic.Remove(v); v.QueueFree(); } cars.Clear(); foreach (var a in folk) if (Ok(a)) a.Finished = true; folk.Clear(); foreach (var l in lamps) if (Ok(l)) l.QueueFree(); lamps = Array.Empty<OmniLight3D>(); }
        public void End() { if (On == Kind.None) return; On = Kind.None; foreach (var v in cars.ToArray()) if (Ok(v) && P2.Distance(v.Pos, g.Player.Pos) < 100) { v.Job = false; v.Scared = 0; v.SetSiren(false); cars.Remove(v); } Scrap(); Place = null; wait = rng.Range(60f, 130f); }

        // ---- Outils ------------------------------------------------------------------------------
        bool Free(P2 p, float r) { foreach (var v in g.Population.All) if (P2.Distance(v.Pos, p) < r) return false; return true; }
        Vehicle Park(string id, P2 at, float yaw, float y, int paint = -1) { var v = g.Population.Spawn(id, paint < 0 ? rng.Range(0, 8) : paint, at, yaw, y); v.Job = true; g.Population.Adopt(v); cars.Add(v); return v; }
        Actor Person(P2 at, P2 look, string act, Job? job, params string[] lines) { var a = g.Population.Cast(Actor.Create(g, rng.Range(0, 99999), false, null)); a.Staff(new Population.Post(at, at, U.Yaw(look - at), act, job, lines)); folk.Add(a); return a; }
        /// <summary>Bord de route sans pont ni carrefour proche.</summary>
        bool Edge(P2 me, out Road r, out float s, out int side) { r = null; s = 0; side = 1; foreach (var c in Map.Roads.Where(q => q.Y == null && q.Class is RoadClass.Street or RoadClass.Avenue or RoadClass.Boulevard && q.Length - q.TrimA - q.TrimB > 60).OrderBy(_ => rng.Value())) for (float q = c.TrimA + 28; q < c.Length - c.TrimB - 28; q += 22) { var p = c.At(q); float d = P2.Distance(p, me); if (d is < 85 or > 185 || c.Y != null || !Free(p, 13)) continue; r = c; s = q; side = c.OneWay || rng.Chance(.5f) ? 1 : -1; return true; } return false; }

        // ---- Accrochage : deux voitures abîmées, conducteurs descendus, secours, curieux ---------------------
        bool Crash(P2 me)
        {
            if (!Edge(me, out var r, out float s, out int side)) return false; float lane = side * r.Lane(0), yaw = U.Yaw(r.Dir(s) * side); At = r.At(s, lane); var a = Park(rng.Pick(Population.Common), At, yaw + 24, float.NaN); var b = Park(rng.Pick(Population.Common), r.At(s - side * 4.9f, lane + side * .5f), yaw - 9, float.NaN); a.Batter(1); b.Batter(-1); var walk = side * (r.Half + 1.6f);
            folk.Clear(); Person(r.At(s + side * 1.5f, walk), At, "talk", null, "You came out of nowhere!", "Look at my door. Look at it!", "I had the green light."); Person(r.At(s - side * 1.2f, walk), r.At(s + side * 1.5f, walk), "phone", null, "Yes, a collision. Nobody is badly hurt.", "Could you hurry, please?", "My neck hurts a little."); var w = Park("warden", r.At(s - side * 15, lane), yaw, float.NaN, 0); w.SetSiren(true, false); Person(r.At(s - side * 9, walk), At, "wave", Job.Officer, "Slow down. Move along, please.", "Nothing to see here."); return true;
        }
        void Wreck(float dt, float d)
        {
            if (!told && d < 38) { told = true; g.Population.Attract(U.V(At, U.GroundY(At)), 2, 20); } if (helped || folk.Count < 2 || !Ok(folk[1]) || g.Player.Car != null) return; near = P2.Distance(folk[1].Pos, g.Player.Pos) < 2.6f ? near + dt : 0; if (near < 2.2f) return; helped = true; folk[1].Say("Thank you. I feel better already."); g.Economy.Earn(60, "Helped after a collision");
        }
        // ---- Contrôle routier ------------------------------------------------------------------------------
        bool Pull(P2 me)
        {
            if (!Edge(me, out var r, out float s, out int side)) return false; float edge = side * (r.Half - 1.5f), yaw = U.Yaw(r.Dir(s) * side); At = r.At(s, edge); var v = Park(rng.Pick(Population.Common), At, yaw, float.NaN); v.Crew(rng.Range(0, 999)); var w = Park("warden", r.At(s - side * 9.5f, edge), yaw, float.NaN, 0); w.SetSiren(true, false); Person(r.At(s + side * .2f, edge - side * 1.7f), At, "talk", Job.Officer, "Do you know how fast you were going?", "License, please.", "I'll let you go with a warning."); return true;
        }
        // ---- Rassemblement : voitures préparées, musique, avis du public ------------------------------------------
        /// <summary>Préparation mécanique des voitures de drift.</summary>
        public const string Slider = "+Turbo1+Diff2+Drive1+Tyres3+Lock1+Springs1+Height2+Camber2+Exhaust1"; public static readonly string[] Looks = { "Body2+Wing1+Rims1+Color2+Vinyl3+VinylTone0", "Body3+Wing3+Rims2+Color0+Vinyl4+VinylTone3", "Body1+Wing2+Hood1+Rims3+Color5+Vinyl5", "Body3+Wing2+Hood3+Rims1+Color8+Finish2", "Body2+Wing2+Rims2+Color9+Finish1", "Body1+Wing1+Rims3+Color7+Hood2" }; static readonly string[] Rides = { "sable", "kestrel", "sable", "regent", "minnow", "kestrel" };
        bool Gather(P2 me)
        {
            Lot best = null; float bd = 420; foreach (var l in g.City.Lots) { if (l.Kind is not (LotKind.Gas or LotKind.Garage or LotKind.Cinema or LotKind.Mall or LotKind.Stadium or LotKind.Nightclub or LotKind.Beach)) continue; float d = P2.Distance(l.Curb, me); if (d is < 90 or > 420 || l.Road.Y != null || l.S - 22 < l.Road.TrimA || l.S + 22 > l.Road.Length - l.Road.TrimB) continue; if ((d += rng.Range(0f, 160f)) < bd) { bd = d; best = l; } }
            if (best == null) return false; Place = best; var r = best.Road; int side = best.Side; At = r.At(best.S, side * r.Half); int n = g.Quality.MaxCars < 8 ? 3 : 5; float gap = 7; int first = rng.Range(0, 6); for (int i = 0; i < n; i++) { float s = best.S + (i - (n - 1) * .5f) * gap; var p = r.At(s, side * (r.Half - 1.5f)); if (!Free(p, 4.6f)) continue; int k = (first + i) % 6; var v = Park(Rides[k], p, U.Yaw(r.Dir(s) * side), float.NaN); v.Fit(Studio.Recipe(v.Stock, Looks[k])); }
            if (cars.Count < 2) return false; string[] acts = { "talk", "dance", "talk", "phone", "dance", "talk" }; int people = Mathf.Min(6, 2 + g.Quality.MaxPeople / 6); for (int i = 0; i < people; i++) { float s = best.S + (i - people * .5f) * 4.1f; Person(r.At(s, side * (r.Half + 1.5f + i % 2 * 1.3f)), r.At(s + (i % 2 == 0 ? 2 : -2), side * (r.Half - 1)), acts[i], null, "Built the whole thing in my garage.", "Listen to that idle.", "Minami on Sunday, you coming?", "Nice stance. Is it stock?", "Somebody is racing later."); } return true;
        }
        void Meet(float dt, float d)
        {
            if (!told && d < 200) { told = true; g.Hud.Toast("Car meet at " + Place.Name + ". Park a car nearby to have it rated."); } if (d > 32 || judged == g.Clock.Day) return; var v = g.Player.Car; near = v != null && v.CanSlide && v.Speed < 1 ? near + dt : 0; if (near < 3) return; judged = g.Clock.Day; int mark = Rate(v), pay = mark >= 5 ? mark * 60 : 0; g.Hud.Banner($"The crowd gives your {v.Stock.Name} {mark}/10"); if (Ok(folk.FirstOrDefault())) folk[0].Say(mark >= 8 ? "That is unreal!" : mark >= 5 ? "Clean build. Respect." : "Bring it back with some parts on it."); if (pay > 0) g.Economy.Earn(pay, "Best of the meet");
        }
        /// <summary>Note du public : ce qui se voit (carrosserie, jantes, teinte, motifs), puis ce qu'il y a sous le capot, moins les bosses.</summary>
        public static int Rate(Vehicle v) { float p = 2; foreach (var part in new[] { Part.Body, Part.Wing, Part.Hood, Part.Rims, Part.Vinyl, Part.Finish }) if (v.Got(part) > 0) p += .9f + .15f * Mathf.Min(3, v.Got(part)); p += Mathf.Clamp((v.Rating - 420) / 160f, 0, 2.2f) - (100 - v.Health) / 22; return Mathf.Clamp(Mathf.RoundToInt(p), 1, 10); }
        // ---- Course de rue : trois habitués ; qui les suit peut arriver avant eux ----------------------------------
        bool Launch(P2 me)
        {
            if (!g.Population.Lane(me, 85, 170, out var at, out var dir, out float y) || !Free(at, 12)) return false; Lot to = null; for (int i = 0; i < 30 && to == null; i++) { var l = rng.Pick(g.City.Lots); float d = P2.Distance(l.Curb, at); if (d is > 700 and < 2000 && l.Road.Class != RoadClass.Track) to = l; } if (to == null) return false; Place = to; At = at; for (int i = 0; i < 3; i++) { var p = at - dir * (i * 9f); var way = Routes.Drive(p, to, dir, y); if (way == null || way.Length < 500) break; var v = g.Population.Racer(way, rng.Range(0, 9999), Rides[i], Studio.Recipe(Catalog.Vehicle(Rides[i]), Looks[rng.Range(0, 6)])); v.Job = true; cars.Add(v); } return cars.Count >= 2;
        }
        void Sprint(float dt)
        {
            if (joined && P2.Distance(g.Player.Pos, Place.Curb) < 24) { int pay = 500 + (int)(t * 4); g.Hud.Banner("You beat the street racers!"); g.Economy.Earn(Mathf.Min(1400, pay), "Street race"); g.Save.RacesWon++; joined = false; End(); return; }
            foreach (var v in cars) if (Ok(v)) v.Scared = 5; var lead = cars.Where(Ok).OrderBy(v => P2.Distance(v.Pos, Place.Curb)).FirstOrDefault(); if (lead == null) { if (joined) Lost(); End(); return; } At = lead.Pos; var me = g.Player.Car; float d = P2.Distance(lead.Pos, g.Player.Pos);
            if (!joined && me is { IsAir: false, IsBoat: false } && me.Speed > 6 && cars.Exists(v => Ok(v) && P2.Distance(v.Pos, me.Pos) < 26)) { joined = true; g.Hud.Banner("Street race to " + Place.Name); g.Hud.Toast("Get there before them. The light shows the way."); }
            if (cars.Exists(v => Ok(v) && (v.Rail == null || v.Rail.Done || P2.Distance(v.Pos, Place.Curb) < 24))) { if (joined) Lost(); End(); } else if (joined && d > 230) { Lost(); End(); }
        }
        void Lost() { joined = false; g.Hud.Banner("They got there first."); } public P2? Aim => joined ? Place.Curb : null;

        // ---- Habitués de Minami : même physique et même pilote que les duels ------------------------------------------
        void Regulars(float dt)
        {
            bool want = Room && g.Clock.Hour is > 8 and < 23.5f && Map.Touge.Has(g.Player.Pos, 90) && !(g.Player.Car is { } mine && Map.Minami.Project(mine.Pos, out _, out _) < 9 && g.Race.On != null); if (!want) { if (locals.Count > 0) { foreach (var v in locals) if (Ok(v) && !v.PlayerDriven) v.QueueFree(); locals.Clear(); } localT = 1; return; }
            for (int i = locals.Count - 1; i >= 0; i--) { var v = locals[i]; if (!Ok(v) || v.PlayerDriven || v.Wrecked) { if (Ok(v)) { v.Pro = v.SlideMode = false; v.Job = false; v.Throttle = 0; v.BrakeInput = 1; } locals.RemoveAt(i); localT = 25; continue; } v.Rouse(); Drifting.Fly(v, dt, .82f + i * .1f, i > 0 && locals.Count > 1 ? locals[0] : null); float off = Map.Minami.Project(v.Pos, out float s0, out _); if (v.GlobalBasis.Y.Y < .5f || off > 22) { var r = Map.Minami; float s = Map.Wrap(s0, r.Length); v.GlobalBasis = U.Lay(r.At(s), U.Yaw(r.Dir(s)), 1.4f, .7f); v.GlobalPosition = U.V(r.At(s), U.GroundY(r.At(s)) + .1f); v.LinearVelocity = v.AngularVelocity = Vector3.Zero; } }
            int most = g.Quality.MaxCars < 8 ? 1 : 2; if (locals.Count >= most || (localT -= dt) > 0) return; localT = 5; { var r = Map.Minami; float s = Map.Wrap(Drifting.Gate + 160 + locals.Count * 12, r.Length); var p = r.At(s); if (!Free(p, 8)) return; int k = rng.Range(0, 4); var v = g.Population.Spawn("sable", k, p, U.Yaw(r.Dir(s))); v.Job = true; v.Fit(Studio.Recipe(v.Stock, Looks[k] + Slider)); v.Crew(40 + k); v.Pro = v.SlideMode = true; g.Population.Adopt(v); locals.Add(v); }
        }
        public void Clear() { End(); foreach (var v in locals) if (Ok(v) && !v.PlayerDriven) v.QueueFree(); locals.Clear(); }
    }

    public sealed partial class Vehicle
    {
        /// <summary>Marque une voiture accidentée : un côté enfoncé, le moteur qui fume.</summary>
        public void Batter(int side) { Dent(GlobalTransform * new Vector3(side * Spec.Width * .3f, .6f, -side * Spec.Length * .45f), GlobalBasis.Z * side, .3f); Dent(GlobalTransform * new Vector3(Spec.Width * .5f, .7f, -side * Spec.Length * .3f), GlobalBasis.X, .2f); Damage(62); }
    }
    public sealed partial class Population
    {
        /// <summary>Voiture préparée qui file vers son but.</summary>
        public Vehicle Racer(RouteFollower r, int look, string id, List<int> parts) { var v = NewCar(r, look, id); v.Fit(parts); return v; }
    }
}
