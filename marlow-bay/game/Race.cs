using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Courses sur le circuit et le terrain de motocross : grille, départ, adversaires pilotés, tours, classement, chronos.</summary>
    public sealed class Racing
    {
        public sealed class Course
        {
            public string Id, Name, Loan; public bool Dirt; public Road Loop; public float Half, Row, Side; public float Line; /* abscisse du départ */ public int Laps, Fee; public int[] Prize; public P2 Desk;
        }
        public static readonly Course[] Courses =
        {
            new Course { Id = "speedway", Name = "Cape Speedway", Loan = "kestrel", Loop = Map.Lap, Half = Map.LapHalf, Row = 8, Side = 2.8f, Laps = 3, Fee = 100, Prize = new[] { 2400, 1200, 600 }, Desk = new P2(-218, -106) },
            new Course { Id = "motocross", Name = "Old Quarry Motocross", Loan = "burr", Dirt = true, Loop = Map.Dirt, Half = Map.DirtHalf, Row = 4.5f, Side = 1.8f, Laps = 3, Fee = 60, Prize = new[] { 1600, 800, 400 }, Desk = new P2(-690, -219) },
            new Course { Id = "minami", Name = "Ebisu Minami", Loan = "kestrel", Loop = Map.Minami, Half = Map.MinamiHalf, Row = 7, Side = 2, Line = Map.MinamiLine, Laps = 3, Fee = 0, Prize = new[] { 0, 0, 0 }, Desk = new P2(1e6f, 1e6f) }
        };
        public sealed class Racer { public Vehicle V; public string Name; public float S, Gone, Lane, Skill, Stuck, Off, Time, Best, LapAt; public int Lap; public bool Me, Done, Out; public float Total(float length) => Gone / length; }
        enum Phase { None, Grid, Run, After }
        static readonly string[] Names = { "Ines Calloway", "Bo Tarrant", "Sunny Okafor", "Mags Petrov", "Dex Yamada", "Rosa Lindqvist", "Theo Marsh" };
        readonly Game g; readonly Rng rng = new(41); Phase phase; float t; int count; bool trial; readonly List<Racer> field = new(); public Course On { get; private set; } public Racer Mine { get; private set; } public IReadOnlyList<Racer> Field => field;
        /// <summary>Banc d'essai : le joueur est conduit par le même pilote que ses adversaires.</summary>
        public bool Auto;
        public Racing(Game g) => this.g = g;
        public bool Active => phase is Phase.Grid or Phase.Run; public bool Hold => phase == Phase.Grid; public bool Trial => trial; public float Clock => phase == Phase.Run ? t : 0;
        public IEnumerable<Vehicle> Cars { get { foreach (var r in field) if (!r.Me && GodotObject.IsInstanceValid(r.V) && !r.V.IsQueuedForDeletion()) yield return r.V; } }
        /// <summary>Course proposée ici, si l'on est devant un bureau d'inscription.</summary>
        public Course Offer { get { if (phase != Phase.None || g.Engaged || g.Law.Heat > 0 || g.Player.Speed > 3 || g.Player.Aboard is { IsAir: true }) return null; foreach (var c in Courses) if (P2.Distance(g.Player.Pos, c.Desk) < (g.Player.Car == null ? 3.2f : 6)) return c; return null; } }
        public static float Record(SaveData s, Course c) => c.Id == "minami" ? s.LapMinami : c.Dirt ? s.BestDirt : s.BestLap;
        public static string Stamp(float s) => s <= 0 ? "--" : $"{(int)s / 60}:{s % 60:00.00}".Replace(',', '.');
        /// <summary>Place du joueur, 1 pour la tête.</summary>
        public int Place { get { int n = 1; foreach (var r in field) if (!r.Me && !r.Out && (r.Done && !Mine.Done || r.Done == Mine.Done && (r.Done ? r.Time < Mine.Time : r.Gone > Mine.Gone))) n++; return n; } }

        public bool Start(Course c, bool alone)
        {
            if (Active) return false; Clear(); if (!alone && !g.Economy.Spend(c.Fee, "Entry fee")) { g.Hud.Toast("You can't afford the entry fee."); return false; }
            On = c; trial = alone; var v = g.Player.Car; int rivals = alone ? 0 : 5; var (at, yaw) = Slot(c, rivals); g.World.LoadAround(at, 150);
            if (v == null) { v = g.Population.Spawn(c.Loan, rng.Range(0, 8), at, yaw); g.Population.Adopt(v); g.Player.Enter(v); } Put(v, at, yaw); g.Cam.Interior = false; g.Cam.Snap(g.Player);
            field.Add(Mine = new Racer { V = v, Me = true, Name = "You", S = Map.Wrap(c.Line - Back(c, rivals), c.Loop.Length), Gone = -Back(c, rivals), Skill = .95f }); float pace = v.Spec.TopSpeed; string[] set = c.Dirt ? new[] { "burr" } : pace > 66 ? new[] { "vesper", "vesper", "kestrel" } : pace > 50 ? new[] { "kestrel", "kestrel", "regent" } : new[] { "minnow", "regent", "cab", "drover" };
            for (int i = 0; i < rivals; i++) { var (p, a) = Slot(c, i); var r = g.Population.Spawn(set[i % set.Length], i + 1, p, a); r.Crew(20 + i * 7); field.Add(new Racer { V = r, Name = Names[(i + count) % Names.Length], S = Map.Wrap(-Back(c, i), c.Loop.Length), Gone = -Back(c, i), Lane = (i % 2 == 0 ? -1 : 1) * .3f, Skill = (c.Dirt ? .8f : .84f) + .035f * (4 - i) * .7f }); }
            phase = Phase.Grid; t = 0; count = 4; return true;
        }
        static float Back(Course c, int i) => 7 + i * c.Row * (c.Dirt ? .75f : 1);
        static (P2, float) Slot(Course c, int i) { float s = Map.Wrap(c.Line - Back(c, i), c.Loop.Length); return (c.Loop.At(s, i % 2 == 0 ? -c.Side : c.Side), U.Yaw(c.Loop.Dir(s))); }
        static void Put(Vehicle v, P2 at, float yaw) { v.GlobalTransform = new Transform3D(new Basis(Vector3.Up, -Mathf.DegToRad(yaw)), U.V(at, U.GroundY(at) + .08f)); v.LinearVelocity = v.AngularVelocity = Vector3.Zero; v.ResetPhysicsInterpolation(); }
        public void Clear() { if (trial) g.Ghost.Stop(); foreach (var r in field) if (!r.Me && GodotObject.IsInstanceValid(r.V) && !r.V.PlayerDriven) r.V.QueueFree(); field.Clear(); Mine = null; On = null; phase = Phase.None; }
        public void Quit(string why) { if (!Active) return; phase = Phase.After; t = 0; if (trial) g.Ghost.Stop(); if (why != null) g.Hud.Banner(why); }

        public void Tick(float dt)
        {
            if (phase == Phase.None) return; t += dt; var c = On; foreach (var r in field) if (!r.Me && Alive(r)) r.V.Rouse(); if (phase == Phase.After) { foreach (var r in field) if (!r.Me && Alive(r)) Drive(r, dt, .55f); if (t > 45 || P2.Distance(g.Player.Pos, c.Desk) > 420 || t > 9 && !Close()) Clear(); return; }
            if (g.Ending != Game.Fate.None) { Quit("Race over."); return; }
            if (phase == Phase.Grid)
            {
                foreach (var r in field) if (Alive(r)) { r.V.Throttle = 0; r.V.BrakeInput = 1; } int left = 4 - (int)(t / 1.05f); if (left < count) { count = left; if (left > 0) { g.Hud.Banner(left.ToString()); Sfx.Chime(); } else { g.Hud.Banner("GO!"); Sfx.Chime(); phase = Phase.Run; t = 0; if (trial) g.Ghost.Begin(c.Id, Mine.V); g.World.Sites.Excite = 8; } } return;
            }
            var seat = g.Player.Car; if (seat != Mine.V) { if ((Mine.Off += dt) > 6 || !Alive(Mine)) { Quit("You left the race."); return; } } else if (Mine.V.Wrecked) { Quit("Your ride is wrecked."); return; }
            foreach (var r in field)
            {
                if (!Alive(r)) { r.Out = true; continue; } if (r.V.Wrecked && !r.Me) { r.Out = true; r.V.Throttle = 0; r.V.BrakeInput = 1; continue; } Follow(r, dt); if (!r.Me) Drive(r, dt, r.Done ? .6f : 1); else if (Auto) Drive(r, dt, 1);
            }
            if (trial && !Mine.Done) g.Ghost.Tick(dt, Mine.V);
            if (Mine.Done) { phase = Phase.After; t = 0; }
        }
        static bool Alive(Racer r) => GodotObject.IsInstanceValid(r.V) && !r.V.IsQueuedForDeletion();
        bool Close() { foreach (var r in field) if (!r.Me && Alive(r) && P2.Distance(r.V.Pos, g.Player.Pos) < 70) return true; return false; }

        /// <summary>Distance parcourue sur la boucle. Couper la piste ne compte pas : il faut revenir là où on l'a quittée.</summary>
        void Follow(Racer r, float dt)
        {
            var c = On; float L = c.Loop.Length, off = c.Loop.Project(r.V.Pos, out float s, out _), d = s - r.S; if (d > L / 2) d -= L; else if (d < -L / 2) d += L; bool wide = off > c.Half + (c.Dirt ? 7 : 9); if (wide || d > 45 || d < -45) { if (r.Me && (r.Off += dt) > 1.6f) { r.Off = -4; g.Hud.Toast("Get back on the track where you left it."); } return; }
            if (r.Me && r.Off > 0) r.Off = 0; r.S = s; r.Gone += d; int lap = Mathf.FloorToInt(r.Gone / L); if (lap <= r.Lap) return; r.Lap = lap; float time = t - r.LapAt; r.LapAt = t; if (r.Best <= 0 || time < r.Best) r.Best = time;
            if (r.Me)
            {
                if (trial) g.Ghost.Lap(time); Sfx.Chime(); g.World.Sites.Excite = 6; float old = Record(g.Save, c); if (old <= 0 || time < old) { if (c.Id == "minami") g.Save.LapMinami = time; else if (c.Dirt) g.Save.BestDirt = time; else g.Save.BestLap = time; if (old > 0) g.Economy.Earn(150, "New lap record"); g.Hud.Toast("Best lap  " + Stamp(time)); } else g.Hud.Toast("Lap  " + Stamp(time));
            }
            if (lap < c.Laps || r.Done) return; r.Done = true; r.Time = t; if (!r.Me) return; int place = Place; if (trial) { g.Hud.Banner("Best lap  " + Stamp(r.Best)); return; }
            g.Hud.Banner(place == 1 ? "You win!" : $"Finished {place}{(place == 2 ? "nd" : place == 3 ? "rd" : "th")}"); if (place <= 3) g.Economy.Earn(c.Prize[place - 1], c.Name); if (place == 1) g.Save.RacesWon++; g.SaveNow(false);
        }

        /// <summary>Pilote automatique : trajectoire vers l'intérieur des virages, freinage à la bonne distance, dépassements.</summary>
        void Drive(Racer r, float dt, float ease)
        {
            var c = On; var v = r.V; var loop = c.Loop; float L = loop.Length, sp = v.Speed, off = loop.Project(v.Pos, out float s, out float side), look = (c.Dirt ? 5 : 7) + sp * (c.Dirt ? .42f : .5f), grip = v.Spec.Grip * (c.Dirt ? 5.6f : 9.2f) * r.Skill * r.Skill * ease, cap = v.Spec.TopSpeed;
            for (float q = 0; q < 12 + sp * 2.4f; q += 5) { float k = Mathf.Abs(Map.Bend(loop, s + q, 6)), top = Mathf.Sqrt(grip / Mathf.Max(k, .0012f)); if (c.Dirt) top = Mathf.Min(top, Rise(s + q) ? 14.5f * r.Skill : 24 * r.Skill); cap = Mathf.Min(cap, Mathf.Sqrt(top * top + 2 * (c.Dirt ? 4.5f : 6.5f) * Mathf.Max(0, q - 4))); }
            if (!r.Me && !trial && phase == Phase.Run) { float gap = r.Gone - Mine.Gone; cap *= gap > 45 ? .9f : gap < -60 ? 1.07f : 1; }
            float bend = Map.Bend(loop, s + look, 9), want = Mathf.Lerp(r.Lane * c.Half, Mathf.Sign(bend) * c.Half * .55f, Mathf.Clamp(Mathf.Abs(bend) * 28, 0, 1)); foreach (var o in field) { if (o == r || !Alive(o)) continue; var e = o.V.Pos - v.Pos; var f = v.Dir; float a = e.X * f.X + e.Z * f.Z, b = e.X * f.Z - e.Z * f.X; if (a > 0 && a < 6 + sp * .55f && Mathf.Abs(b) < 2.4f) { want += b > 0 ? -2.6f : 2.6f; if (a < 7 && o.V.Speed < sp) cap = Mathf.Min(cap, o.V.Speed + 1.5f); } }
            want = Mathf.Clamp(want, -c.Half + 1.4f, c.Half - 1.4f); var goal = loop.At(Map.Wrap(s + look, L), want); float ang = U.Delta(U.Yaw(v.Dir), U.Yaw(goal - v.Pos)); v.Steer = Mathf.Clamp(ang / Mathf.Lerp(26, 13, Mathf.Clamp(sp / 40, 0, 1)), -1, 1); v.Handbrake = false;
            if (r.Stuck < 0) { r.Stuck += dt; v.Throttle = -.8f; v.BrakeInput = 0; v.Steer = -v.Steer; return; } bool slow = v.Forward < cap; v.Throttle = slow ? Mathf.Clamp((cap - v.Forward) * .5f, .25f, 1) : 0; v.BrakeInput = v.Forward > cap + 1 ? Mathf.Clamp((v.Forward - cap) * .22f, .15f, 1) : 0;
            if (phase != Phase.Run) return; if (sp < 1.2f) { r.Stuck += dt; r.Off += dt; if (r.Stuck > 2.2f) r.Stuck = -1.1f; } else { r.Stuck = Mathf.Max(0, r.Stuck - dt); if (off < c.Half + 3 && v.GlobalBasis.Y.Y > .6f) { if (!r.Me) r.Off = 0; } else if (!r.Me) r.Off += dt; }
            if (!r.Me && r.Off > 5) { r.Off = 0; r.Stuck = 0; float w = r.S; Put(v, loop.At(w), U.Yaw(loop.Dir(w))); }
        }
        static bool Rise(float s) { s = Map.Wrap(s, Map.Dirt.Length); return Map.Hop(s) > .25f; }
    }

    public sealed partial class Hud
    {
        /// <summary>Contravention tendue par la vitre.</summary>
        public void Ticket()
        {
            badge = "star"; int fine = g.Police.Fine; Open("Traffic stop", "\"" + (g.Law.Charges.Contains("damage") ? "You hit another vehicle back there." : "You were going far too fast.") + "\"\nThe constable is waiting for an answer.", ($"Pay the ticket  ${fine:N0}", () => { Close(); g.Police.Answer(0); }), ("Talk your way out", () => { Close(); g.Police.Answer(1); }), ("Refuse and drive off", () => { Close(); g.Police.Answer(2); }));
        }
        /// <summary>Inscription : course ou essai chronométré.</summary>
        public void RaceMenu(Racing.Course c)
        {
            badge = "start"; var v = g.Player.Car; string ride = v != null ? "You race in your " + v.Spec.Name + "." : $"The club lends you a {Catalog.Vehicle(c.Loan).Name}."; float best = Racing.Record(g.Save, c);
            Open(c.Name, $"{(c.Dirt ? "Jumps, whoops and banked dirt." : "1.3 km of fast tarmac and one tight chicane.")} {ride}\nPrizes: ${c.Prize[0]:N0}, ${c.Prize[1]:N0}, ${c.Prize[2]:N0}" + (best > 0 ? "\nYour best lap: " + Racing.Stamp(best) : ""), ($"Race, {c.Laps} laps  ${c.Fee}", () => { Close(); g.Race.Start(c, false); }), ("Time trial, free. Race your ghost", () => { Close(); g.Race.Start(c, true); }), ("Not now", Close));
        }
    }
}
