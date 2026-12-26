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
            public string Id, Name, Loan; public bool Dirt, Open; /* route ouverte, d'un bout à l'autre */ public Road Loop; public float Half, Row, Side; public float Line; /* abscisse du départ */ public int Laps, Fee; public int[] Prize; public P2 Desk;
        }
        public static readonly Course[] Courses =
        {
            new Course { Id = "speedway", Name = "Cape Speedway", Loan = "kestrel", Loop = Map.Lap, Half = Map.LapHalf, Row = 8, Side = 2.8f, Laps = 3, Fee = 100, Prize = new[] { 2400, 1200, 600 }, Desk = new P2(-218, -106) },
            new Course { Id = "motocross", Name = "Old Quarry Motocross", Loan = "burr", Dirt = true, Loop = Map.Dirt, Half = Map.DirtHalf, Row = 4.5f, Side = 1.8f, Laps = 3, Fee = 60, Prize = new[] { 1600, 800, 400 }, Desk = new P2(-690, -219) },
            new Course { Id = "minami", Name = "Ebisu Minami", Loan = "kestrel", Loop = Map.Minami, Half = Map.MinamiHalf, Row = 7, Side = 2, Line = Map.MinamiLine, Laps = 3, Fee = 0, Prize = new[] { 0, 0, 0 }, Desk = new P2(1e6f, 1e6f) },
            Pass("ravendown", "Raven Pass downhill", false), Pass("ravenup", "Raven Pass uphill", true)
        };
        static Course Pass(string id, string name, bool climb) { var r = climb ? Map.RavenUp : Map.RavenDown; return new Course { Id = id, Name = name, Loan = "sable", Open = true, Loop = r, Half = r.Half, Row = 0, Side = 1.75f, Line = Map.RavenGrid, Laps = 1, Fee = 0, Prize = new[] { 0, 0, 0 }, Desk = Map.RavenDesk(climb) }; }
        /// <summary>Distance à parcourir pour un tour, ou pour tout le col.</summary>
        public static float Span(Course c) => c.Open ? c.Loop.Length - c.Line - Map.RavenRun : c.Loop.Length;
        static float On_(Course c, float s) => c.Open ? Mathf.Clamp(s, 0, c.Loop.Length) : Map.Wrap(s, c.Loop.Length);
        static float Bend(Course c, float s, float reach) { if (!c.Open) return Map.Bend(c.Loop, s, reach); var a = c.Loop.Dir(On_(c, s - reach)); var b = c.Loop.Dir(On_(c, s + reach)); return Mathf.Atan2(a.Z * b.X - a.X * b.Z, a.X * b.X + a.Z * b.Z) / (2 * reach); }
        /// <summary>Adversaire du duel ; avance du joueur sur lui, en mètres.</summary>
        public PassRival Foe { get; private set; } public float Lead => field.Count > 1 && Mine != null ? Mine.Gone - field[1].Gone : 0; float clear, sweep;
        public sealed class Racer { public Vehicle V; public string Name; public int Id; public float S, Gone, Lane, Skill, Stuck, Off, Time, Best, LapAt; public int Lap; public bool Me, Done, Out; public float Total(float length) => Gone / length; }
        enum Phase { None, Grid, Run, After }
        static readonly string[] Names = { "Ines Calloway", "Bo Tarrant", "Sunny Okafor", "Mags Petrov", "Dex Yamada", "Rosa Lindqvist", "Theo Marsh" };
        readonly Game g; readonly Rng rng = new(41); Phase phase; float t; int count; bool trial; readonly List<Racer> field = new(); public Course On { get; private set; } public Racer Mine { get; private set; } public IReadOnlyList<Racer> Field => field;
        /// <summary>Banc d'essai : le joueur est conduit par le même pilote que ses adversaires.</summary>
        public bool Auto;
        public Racing(Game g) => this.g = g;
        public bool Active => phase is Phase.Grid or Phase.Run; public bool Hold => phase == Phase.Grid; public bool Trial => trial; public int Laps { get; private set; } = 3; public int Level { get; private set; } public bool Cup { get; private set; } public float Pit { get; private set; } public float Clock => phase == Phase.Run ? t : 0;
        public IEnumerable<Vehicle> Cars { get { foreach (var r in field) if (!r.Me && GodotObject.IsInstanceValid(r.V) && !r.V.IsQueuedForDeletion()) yield return r.V; } }
        /// <summary>Course proposée ici, si l'on est devant un bureau d'inscription.</summary>
        public Course Offer { get { if (phase != Phase.None || g.Engaged || g.Law.Heat > 0 || g.Player.Speed > 3 || g.Player.Aboard is { IsAir: true }) return null; foreach (var c in Courses) if (P2.Distance(g.Player.Pos, c.Desk) < (g.Player.Car == null ? 3.2f : 6)) return c; return null; } }
        public static float Record(SaveData s, Course c) => c.Open ? c.Id == "ravenup" ? s.RavenUp : s.RavenDown : c.Id == "minami" ? s.LapMinami : c.Dirt ? s.BestDirt : s.BestLap;
        public static string Stamp(float s) => s <= 0 ? "--" : $"{(int)s / 60}:{s % 60:00.00}".Replace(',', '.');
        /// <summary>Place du joueur, 1 pour la tête.</summary>
        public int Place { get { int n = 1; foreach (var r in field) if (!r.Me && !r.Out && (r.Done && !Mine.Done || r.Done == Mine.Done && (r.Done ? r.Time < Mine.Time : r.Gone > Mine.Gone))) n++; return n; } }

        /// <summary>Niveaux des courses sur boucle : tours en plus, adresse des adversaires, mise et prix.</summary>
        public static readonly (string Name, int More, float Skill, float Stake, int Wins)[] Grades = { ("Club", 0, 0, 1, 0), ("Pro", 2, .035f, 2.5f, 1), ("Legend", 5, .065f, 5, 3) };
        public static readonly int[] CupLaps = { 3, 4, 5 }, CupPrize = { 6000, 3000, 1500 }, Points = { 10, 8, 6, 5, 4, 3, 2, 1 }; public const int CupFee = 500;
        public bool Start(Course c, bool alone, int foe = 0, int level = 0, bool cup = false)
        {
            if (Active) return false; Level = Mathf.Clamp(level, 0, 2); Cup = cup && !alone && c.Id == "speedway"; var grade = Grades[Cup ? g.Save.CupRound : Level]; Laps = Cup ? CupLaps[g.Save.CupRound] : c.Laps + (alone ? 0 : grade.More); int fee = Cup && g.Save.CupRound > 0 ? 0 : Fee(c, Level, Cup); lost = Pit = 0; told = false; final = null; Clear(); Foe = c.Open && !alone ? Map.Rivals[Mathf.Clamp(foe, 0, Map.Rivals.Length - 1)] : null; clear = 0; if (!alone && !g.Economy.Spend(fee, "Entry fee")) { g.Hud.Toast("You can't afford the entry fee."); return false; }
            On = c; trial = alone; var v = g.Player.Car; int rivals = alone ? 0 : c.Open ? 1 : c.Id == "speedway" && (Cup || g.Quality.Level > 0) ? 7 : 5; var (at, yaw) = Slot(c, rivals); g.World.LoadAround(at, 150);
            if (v == null) { v = g.Population.Spawn(c.Loan, rng.Range(0, 8), at, yaw); g.Population.Adopt(v); g.Player.Enter(v); } Put(v, at, yaw); g.Cam.Interior = false; g.Cam.Snap(g.Player);
            field.Add(Mine = new Racer { V = v, Me = true, Name = "You", S = On_(c, c.Line - Back(c, rivals)), Gone = -Back(c, rivals), Skill = .95f }); float pace = v.Spec.TopSpeed; string[] set = c.Dirt ? new[] { "burr" } : pace > 66 ? new[] { "vesper", "vesper", "kestrel" } : pace > 50 ? new[] { "kestrel", "kestrel", "regent" } : new[] { "minnow", "regent", "cab", "drover" };
            if (Foe != null) { var (p, a) = Slot(c, 0); var r = g.Population.Spawn(Foe.Car, foe + 1, p, a); r.Fit(Studio.Recipe(r.Stock, Foe.Kit)); r.Crew(60 + foe * 11); field.Add(new Racer { V = r, Name = Foe.Name, S = c.Line - Back(c, 0), Gone = -Back(c, 0), Lane = -.2f, Skill = Foe.Skill }); } else for (int i = 0; i < rivals; i++) { var (p, a) = Slot(c, i); var r = g.Population.Spawn(set[i % set.Length], i + 1, p, a); if (c.Id == "speedway" && g.Quality.Level > 1) r.Fit(Studio.Recipe(r.Stock, Happenings.Looks[i % Happenings.Looks.Length])); r.Crew(20 + i * 7); field.Add(new Racer { V = r, Id = i + 1, Name = Names[(Cup ? i : i + count) % Names.Length], S = Map.Wrap(-Back(c, i), c.Loop.Length), Gone = -Back(c, i), Lane = (i % 2 == 0 ? -1 : 1) * .3f, Skill = (c.Dirt ? .8f : .84f) + .035f * (4 - i) * .7f + grade.Skill }); }
            phase = Phase.Grid; t = 0; count = 4; return true;
        }
        static float Back(Course c, int i) => c.Open ? 8 : 7 + i * c.Row * (c.Dirt ? .75f : 1);
        static (P2, float) Slot(Course c, int i) { float s = On_(c, c.Line - Back(c, i)); return (c.Loop.At(s, i % 2 == 0 ? -c.Side : c.Side), U.Yaw(c.Loop.Dir(s))); }
        static void Put(Vehicle v, P2 at, float yaw) { v.GlobalTransform = new Transform3D(new Basis(Vector3.Up, -Mathf.DegToRad(yaw)), U.V(at, U.GroundY(at) + .08f)); v.LinearVelocity = v.AngularVelocity = Vector3.Zero; v.ResetPhysicsInterpolation(); }
        public void Clear() { if (trial) g.Ghost.Stop(); foreach (var r in field) if (!r.Me && GodotObject.IsInstanceValid(r.V) && !r.V.PlayerDriven) r.V.QueueFree(); field.Clear(); if (g.World?.Sites != null) g.World.Sites.Lights = 0; Mine = null; On = null; phase = Phase.None; }
        public void Quit(string why) { if (!Active) return; phase = Phase.After; t = 0; final = null; if (g.World?.Sites != null) g.World.Sites.Lights = 0; if (trial) g.Ghost.Stop(); if (why != null) g.Hud.Banner(why); }

        public void Tick(float dt)
        {
            if (phase == Phase.None) return; t += dt; var c = On; foreach (var r in field) if (!r.Me && Alive(r)) r.V.Rouse(); if (phase == Phase.After) { if (final != null && t > 2.2f && !Auto && !g.Hud.MenuOpen) { var l = final; final = null; g.Hud.RaceResult(l, verdict); } foreach (var r in field) if (!r.Me && Alive(r)) Drive(r, dt, .55f); if (t > 45 || !c.Open && P2.Distance(g.Player.Pos, c.Desk) > 420 || t > 9 && !Close()) Clear(); return; }
            if (g.Ending != Game.Fate.None) { Quit("Race over."); return; }
            if (Foe != null && field.Count > 1 && Alive(field[1])) field[1].V.Spare();
            if (c.Open && (sweep -= dt) <= 0) { sweep = .5f; g.Population.Sweep(c.Loop, g.Player.Pos, phase == Phase.Grid ? 0 : 70, Cars); }
            if (phase == Phase.Grid)
            {
                foreach (var r in field) if (Alive(r)) { r.V.Throttle = 0; r.V.BrakeInput = 1; } if (c.Id == "speedway") g.World.Sites.Lights = Mathf.Min(5, 1 + (int)(t / .75f)); int left = 4 - (int)(t / 1.05f); if (left < count) { count = left; if (left > 0) { g.Hud.Banner(left.ToString()); Sfx.Chime(); } else { g.Hud.Banner("GO!"); Sfx.Chime(); phase = Phase.Run; t = 0; g.World.Sites.Lights = 0; if (trial) g.Ghost.Begin(c.Id, Mine.V); g.World.Sites.Excite = 8; } } return;
            }
            var seat = g.Player.Car; if (seat != Mine.V) { if ((Mine.Off += dt) > 6 || !Alive(Mine)) { Quit("You left the race."); return; } } else if (Mine.V.Wrecked) { Quit("Your ride is wrecked."); return; }
            foreach (var r in field)
            {
                if (!Alive(r)) { r.Out = true; continue; } if (r.V.Wrecked && !r.Me) { r.Out = true; r.V.Throttle = 0; r.V.BrakeInput = 1; continue; } Follow(r, dt); if (!r.Me) Drive(r, dt, r.Done ? .6f : 1); else if (Auto) Drive(r, dt, 1);
            }
            if (Foe != null && !Mine.Done) { clear = Lead > 130 ? clear + dt : 0; if (clear > 3 && Alive(field[1]) && !field[1].Out) { Mine.Done = true; Mine.Time = t; Over(true, "You pulled clear"); } /* s'il casse, il faut quand même finir */ }
            if (trial && !Mine.Done) g.Ghost.Tick(dt, Mine.V);
            if (!c.Open && !Mine.Done) Marshal(dt);
            if (Mine.Done) { phase = Phase.After; t = 0; }
        }
        static bool Alive(Racer r) => GodotObject.IsInstanceValid(r.V) && !r.V.IsQueuedForDeletion();
        bool Close() { foreach (var r in field) if (!r.Me && Alive(r) && P2.Distance(r.V.Pos, g.Player.Pos) < 70) return true; return false; }

        /// <summary>Distance parcourue sur la boucle. Couper la piste ne compte pas : il faut revenir là où on l'a quittée.</summary>
        void Follow(Racer r, float dt)
        {
            var c = On; float L = c.Loop.Length, off = c.Loop.Project(r.V.Pos, out float s, out _), d = s - r.S; if (!c.Open) { if (d > L / 2) d -= L; else if (d < -L / 2) d += L; } bool wide = off > c.Half + (c.Dirt ? 7 : 9) && !(c.Id == "speedway" && PitLane(r.V.Pos)); if (wide || d > 45 || d < -45) { if (r.Me && (r.Off += dt) > 1.6f) { r.Off = -4; g.Hud.Toast("Get back on the track where you left it."); } return; }
            if (r.Me && r.Off > 0) r.Off = 0; r.S = s; r.Gone += d; int lap = Mathf.FloorToInt(r.Gone / Span(c)); if (lap <= r.Lap) return; r.Lap = lap; float time = t - r.LapAt; r.LapAt = t; if (r.Best <= 0 || time < r.Best) r.Best = time;
            if (r.Me)
            {
                if (trial) g.Ghost.Lap(time); Sfx.Chime(); g.World.Sites.Excite = 6; float old = Record(g.Save, c); if (old <= 0 || time < old) { if (c.Id == "ravenup") g.Save.RavenUp = time; else if (c.Open) g.Save.RavenDown = time; else if (c.Id == "minami") g.Save.LapMinami = time; else if (c.Dirt) g.Save.BestDirt = time; else g.Save.BestLap = time; if (old > 0) g.Economy.Earn(150, c.Open ? "New record on the pass" : "New lap record"); g.Hud.Toast((c.Open ? "Best time  " : "Best lap  ") + Stamp(time)); } else g.Hud.Toast((c.Open ? "Time  " : "Lap  ") + Stamp(time));
            }
            if (lap < Laps || r.Done) return; r.Done = true; r.Time = t; if (!r.Me) return; int place = Place; if (trial) { g.Hud.Banner((c.Open ? "Time  " : "Best lap  ") + Stamp(r.Best)); if (c.Open) g.SaveNow(false); return; }
            if (Foe != null) { Over(place == 1, place == 1 ? "You win!" : $"{Foe.Name} wins"); return; }
            g.Hud.Banner(place == 1 ? "You win!" : $"Finished {place}{(place == 2 ? "nd" : place == 3 ? "rd" : "th")}"); if (Cup) Score(); else { int prize = place <= 3 ? Prize(c, Level, place) : 0; if (prize > 0) g.Economy.Earn(prize, c.Name); verdict = prize > 0 ? $"Prize: ${prize:N0}" : "No prize this time. Only the first three are paid."; final = Order(); } if (place == 1) g.Save.RacesWon++; g.SaveNow(false);
        }

        List<Racer> final; string verdict = ""; float lost; bool told;
        public static int Fee(Course c, int level, bool cup) => cup ? CupFee : (int)(c.Fee * Grades[level].Stake); public static int Prize(Course c, int level, int place) => (int)(c.Prize[place - 1] * Grades[level].Stake);
        /// <summary>Classement du moment, abandons en dernier.</summary>
        public List<Racer> Order() { var l = new List<Racer>(field); l.Sort((a, b) => a.Out != b.Out ? a.Out ? 1 : -1 : a.Done != b.Done ? a.Done ? -1 : 1 : a.Done ? a.Time.CompareTo(b.Time) : b.Gone.CompareTo(a.Gone)); return l; }
        /// <summary>Écart au concurrent de devant et à celui de derrière, en secondes.</summary>
        public string Gaps() { var l = Order(); int i = l.IndexOf(Mine); string s = ""; float Sec(Racer a, Racer b) => (a.Gone - b.Gone) / Mathf.Max(12, b.V.Speed); static string First(string n) => n.Split(' ')[0]; if (i > 0 && Alive(l[i - 1])) s = $"{First(l[i - 1].Name)} +{Sec(l[i - 1], Mine):0.0}"; if (i >= 0 && i + 1 < l.Count && !l[i + 1].Out && Alive(l[i + 1])) s += (s == "" ? "" : "    ") + $"{First(l[i + 1].Name)} -{Sec(Mine, l[i + 1]):0.0}"; return s.Replace(',', '.'); }
        /// <summary>Voie des stands, entre le muret et les boxes de Cape Speedway.</summary>
        public static bool PitLane(P2 p) => p.Z > -147.4f && p.Z < -134 && p.X > -394 && p.X < -145;
        /// <summary>Contresens, et arrêt aux stands : trois secondes immobile devant un box remettent la voiture à neuf.</summary>
        void Marshal(float dt)
        {
            var v = Mine.V; if (!Alive(Mine)) return; On.Loop.Project(v.Pos, out float real, out _); var f = On.Loop.Dir(On_(On, real)); lost = v.Speed > 5 && v.Dir.X * f.X + v.Dir.Z * f.Z < -.4f && v.Forward > 0 ? lost + dt : 0; if (lost > 1.4f) { lost = -4; g.Hud.Banner("Wrong way"); }
            if (On.Id != "speedway") return; bool worn = v.Punctured || v.Health < 99; if (!told && (v.Punctured || v.Health < 55)) { told = true; g.Hud.Toast("Your car is hurt. Stop in the pit lane, by the garages, for repairs."); }
            if (!worn || v.Speed > 1.2f || !PitLane(v.Pos) || v.Pos.X < -310 || v.Pos.X > -190) { Pit = 0; return; } if (Pit == 0) g.Hud.Banner("Pit stop. Hold still."); if ((Pit += dt) < 3) return; Pit = 0; v.Repair(); Sfx.Chime(); g.Hud.Banner("Good as new. Go!");
        }
        /// <summary>Fin d'une manche de la Cape Cup : points, puis coupe à la troisième.</summary>
        void Score()
        {
            var s = g.Save; if (s.CupPoints.Count != 8) { s.CupPoints.Clear(); for (int i = 0; i < 8; i++) s.CupPoints.Add(0); s.CupRound = 0; } var l = Order(); for (int i = 0; i < l.Count; i++) if (!l[i].Out) s.CupPoints[l[i].Id] += Points[i]; final = l; int mine = 1; for (int i = 1; i < 8; i++) if (s.CupPoints[i] > s.CupPoints[0]) mine++; var all = new List<int> { 0, 1, 2, 3, 4, 5, 6, 7 }; all.Sort((a, b) => s.CupPoints[a] != s.CupPoints[b] ? s.CupPoints[b] - s.CupPoints[a] : a - b); string top = "Cape Cup standings\n"; for (int i = 0; i < 4; i++) top += $"{(all[i] == 0 ? "You" : Names[all[i] - 1])} {s.CupPoints[all[i]]}" + (i < 3 ? ",  " : ""); if (all.IndexOf(0) > 3) top += $",  You {s.CupPoints[0]}";
            if (++s.CupRound < 3) { verdict = $"{top}\nRound {s.CupRound + 1} of 3 is waiting at the entry desk."; return; } s.CupRound = 0; if (mine <= 3) g.Economy.Earn(CupPrize[mine - 1], "Cape Cup"); if (mine == 1) { s.CupsWon++; g.Hud.Banner("You win the Cape Cup!"); } verdict = $"{top}\n" + (mine == 1 ? $"The Cape Cup is yours. Prize: ${CupPrize[0]:N0}" : mine <= 3 ? $"You take {(mine == 2 ? "second" : "third")} place. Prize: ${CupPrize[mine - 1]:N0}" : "No podium this time. The cup starts again whenever you like."); s.CupPoints.Clear();
        }

        /// <summary>Fin d'un duel : un adversaire battu pour la première fois paie plein tarif et ouvre le suivant.</summary>
        void Over(bool won, string word)
        {
            int n = Array.IndexOf(Map.Rivals, Foe); bool first = n >= g.Save.RavenBeat; g.Hud.Banner(word); if (won) { g.Save.RavenWins++; if (first) g.Save.RavenBeat = n + 1; g.Economy.Earn(first ? Foe.Prize : Foe.Prize / 4, "Duel with " + Foe.Name); if (first) g.Hud.Toast(n + 1 < Map.Rivals.Length ? $"{Map.Rivals[n + 1].Name} wants to race you now." : "Nobody left to beat. The pass is yours."); } g.SaveNow(false);
        }
        /// <summary>Pilote automatique : trajectoire vers l'intérieur des virages, freinage à la bonne distance, dépassements.</summary>
        void Drive(Racer r, float dt, float ease)
        {
            var c = On; var v = r.V; var loop = c.Loop; float L = loop.Length, sp = v.Speed, off = loop.Project(v.Pos, out float s, out float side), look = (c.Dirt ? 5 : 7) + sp * (c.Dirt ? .42f : .5f), grip = v.Spec.Grip * (c.Dirt ? 5.6f : 9.2f) * r.Skill * r.Skill * ease, cap = v.Spec.TopSpeed;
            for (float q = 0; q < 12 + sp * 2.4f; q += 5) { float k = Mathf.Abs(Bend(c, s + q, 6)), top = Mathf.Sqrt(grip / Mathf.Max(k, .0012f)); if (c.Dirt) top = Mathf.Min(top, Rise(s + q) ? 14.5f * r.Skill : 24 * r.Skill); cap = Mathf.Min(cap, Mathf.Sqrt(top * top + 2 * (c.Dirt ? 4.5f : 6.5f) * Mathf.Max(0, q - 4))); }
            if (!r.Me && !trial && phase == Phase.Run) { float gap = r.Gone - Mine.Gone; cap *= gap > 45 ? .9f : gap < -60 ? 1.07f : 1; }
            float bend = Bend(c, s + look, 9), want = Mathf.Lerp(r.Lane * c.Half, Mathf.Sign(bend) * c.Half * .55f, Mathf.Clamp(Mathf.Abs(bend) * 28, 0, 1)); foreach (var o in field) { if (o == r || !Alive(o)) continue; var e = o.V.Pos - v.Pos; var f = v.Dir; float a = e.X * f.X + e.Z * f.Z, b = e.X * f.Z - e.Z * f.X; if (a > 0 && a < 6 + sp * .55f && Mathf.Abs(b) < 2.4f) { want += b > 0 ? -2.6f : 2.6f; if (a < 7 && o.V.Speed < sp) cap = Mathf.Min(cap, o.V.Speed + 1.5f); } }
            want = Mathf.Clamp(want, -c.Half + 1.4f, c.Half - 1.4f); var goal = loop.At(On_(c, s + look), want); float ang = U.Delta(U.Yaw(v.Dir), U.Yaw(goal - v.Pos)); v.Steer = Mathf.Clamp(ang / Mathf.Lerp(26, 13, Mathf.Clamp(sp / 40, 0, 1)), -1, 1); v.Handbrake = false;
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
        /// <summary>Rendez-vous du col : duel, chrono, attendre la nuit.</summary>
        void PassMenu(Racing.Course c)
        {
            badge = "drift"; var v = g.Player.Car; bool fit = v is { IsAir: false, IsBoat: false }; string ride = fit ? "You run your " + v.Spec.Name + "." : $"Someone lends you a {Catalog.Vehicle(c.Loan).Name}."; float best = Racing.Record(g.Save, c); int beat = g.Save.RavenBeat, all = Map.Rivals.Length; var next = Map.Rivals[Mathf.Min(beat, all - 1)]; var l = new List<(string, Action)>();
            l.Add(($"Duel {next.Name}, {Catalog.Vehicle(next.Car).Name}  ${(beat < all ? next.Prize : next.Prize / 4):N0}", () => { Close(); g.Race.Start(c, false, Mathf.Min(beat, all - 1)); })); if (beat > 0) l.Add(("Race someone you have beaten", () => Again(c))); l.Add(("Against the clock" + (best > 0 ? "  " + Racing.Stamp(best) : ""), () => { Close(); g.Race.Start(c, true); })); if (g.Clock.Hour is > 6 and < 20 && !g.Online.On) l.Add(("Wait for the night", () => { Close(); g.Clock.Advance((22 - g.Clock.Hour + 24) % 24); g.Hud.Fade("22:00"); })); l.Add(("Not now", Close));
            Open(c.Name, $"{Racing.Span(c) / 1000:0.0} km of hairpins and fast esses. First to the end wins, or pull 130 m clear.\n{ride} Rivals beaten: {beat} of {all}.\n\"{next.Line}\"", l.ToArray());
        }
        void Again(Racing.Course c) { var l = new List<(string, Action)>(); for (int i = 0; i < g.Save.RavenBeat; i++) { int n = i; var r = Map.Rivals[i]; l.Add(($"{r.Name}, {Catalog.Vehicle(r.Car).Name}  ${r.Prize / 4:N0}", () => { Close(); g.Race.Start(c, false, n); })); } l.Add(("Back", () => PassMenu(c))); badge = "drift"; Open(c.Name, "A friendly run pays less.", l.ToArray()); }
        /// <summary>Inscription : course ou essai chronométré.</summary>
        public void RaceMenu(Racing.Course c)
        {
            if (c.Open) { PassMenu(c); return; } badge = "start"; var v = g.Player.Car; string ride = v != null ? "You race in your " + v.Spec.Name + "." : $"The club lends you a {Catalog.Vehicle(c.Loan).Name}."; float best = Racing.Record(g.Save, c);
            var l = new List<(string, Action)>(); for (int i = 0; i < 3; i++) { int n = i; var q = Racing.Grades[i]; if (g.Save.RacesWon < q.Wins) { l.Add(($"{q.Name} race  {q.Wins} win{(q.Wins > 1 ? "s" : "")} needed", () => g.Hud.Toast($"Win {q.Wins - g.Save.RacesWon} more to enter."))); continue; } l.Add(($"{q.Name} race, {c.Laps + q.More} laps  ${Racing.Fee(c, i, false):N0}", () => { Close(); g.Race.Start(c, false, 0, n); })); }
            if (c.Id == "speedway") l.Add((g.Save.CupRound > 0 ? $"Cape Cup, round {g.Save.CupRound + 1} of 3  {g.Save.CupPoints[0]} points" : $"Cape Cup, 3 rounds  ${Racing.CupFee}", () => { Close(); g.Race.Start(c, false, 0, 0, true); })); l.Add(("Time trial, race your ghost  Free", () => { Close(); g.Race.Start(c, true); })); l.Add(("Not now", Close));
            Open(c.Name, $"{(c.Dirt ? "Jumps, whoops and banked dirt." : "1.3 km of fast tarmac and one tight chicane. Floodlit at night. Repairs in the pit lane.")} {ride}\nFirst prize: Club ${Racing.Prize(c, 0, 1):N0}, Pro ${Racing.Prize(c, 1, 1):N0}, Legend ${Racing.Prize(c, 2, 1):N0}" + (c.Dirt ? "" : $", Cape Cup ${Racing.CupPrize[0]:N0}") + (best > 0 ? "\nYour best lap: " + Racing.Stamp(best) : "") + (g.Save.CupsWon > 0 && !c.Dirt ? $"    Cups won: {g.Save.CupsWon}" : ""), l.ToArray());
        }
        /// <summary>Classement affiché une fois la ligne franchie.</summary>
        public void RaceResult(List<Racing.Racer> l, string verdict)
        {
            badge = "star"; string s = ""; float best = 0; string who = ""; for (int i = 0; i < l.Count; i++) { var r = l[i]; s += $"{i + 1}.  {r.Name}" + (r.Out ? ", out" : r.Done ? "  " + Racing.Stamp(r.Time) : "") + (i + 1 < l.Count ? i % 2 == 0 ? "     " : "\n" : ""); if (r.Best > 0 && (best <= 0 || r.Best < best)) { best = r.Best; who = r.Name; } } Open("Race result", s + (best > 0 ? $"\nFastest lap: {who}, {Racing.Stamp(best)}" : "") + "\n" + verdict, ("Continue", Close));
        }
    }
}
