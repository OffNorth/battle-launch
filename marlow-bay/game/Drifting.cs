using System;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Drift : note en direct partout, zones de glisse sur les routes, et à Ebisu Minami passage noté par les juges ou duel en tandem contre une voiture qui glisse pour de vrai.</summary>
    public sealed class Drifting
    {
        public enum Kind { None, Solo, Tandem }
        readonly Game g; readonly Rng rng = new(58); public readonly DriftScore Score = new(), Rival = new(); public Kind On { get; private set; } public Vehicle Lead { get; private set; } public string Foe { get; private set; } = ""; bool grid; int count; float t, gone, last, away, zoneT; float[] past = new float[2];
        public const float Gate = 84; public static readonly P2 Desk = Map.Ebisu + new P2(-30, -58); public static readonly int[] Goal = { 6000, 20000 }; static readonly int[] Pay = { 0, 100, 250, 500, 900 }; const int Fee = 40;
        public DriftZone Zone { get; private set; } float zoneBase; public float ZonePoints => Zone == null ? 0 : Score.Banked - zoneBase + Score.Run * Score.Combo;
        /// <summary>Banc d'essai : le joueur est conduit par le pilote de glisse.</summary>
        public bool Auto; public string Verdict { get; private set; } = ""; public float Gone => gone;
        public Drifting(Game g) => this.g = g;
        public bool Active => On != Kind.None; public bool Hold => Active && grid; public float Clock => grid ? 0 : t;
        public bool Offer => !Active && !g.Race.Active && !g.Engaged && g.Law.Heat <= 0 && g.Player.Speed < 3 && g.Player.Aboard is not { IsAir: true } && P2.Distance(g.Player.Pos, Desk) < (g.Player.Car == null ? 3.2f : 6);

        static void Put(Vehicle v, float s, float side) { var r = Map.Minami; s = Map.Wrap(s, r.Length); var at = r.At(s, side); float yaw = U.Yaw(r.Dir(s)); v.GlobalBasis = U.Lay(at, yaw, v.Spec.Length * .31f, v.Spec.Width * .4f); v.GlobalPosition = U.V(at, U.GroundY(at) + .06f); v.LinearVelocity = v.AngularVelocity = Vector3.Zero; v.ResetPhysicsInterpolation(); }
        /// <summary>Tour du championnat en cours (1 à 3), 0 hors championnat. Trois duels de suite : perdre élimine.</summary>
        public int Cup { get; private set; } static readonly string[] Finals = { "Mags Petrov", "Rosa Lindqvist", "Dex Yamada" }; static readonly float[] Nerve = { .86f, .95f, 1.04f }; static readonly int[] Purse = { 900, 1800, 6000 };
        public bool Start(Kind k, int cup = 0)
        {
            if (Active || k == Kind.None) return false; if (cup < 2 && !g.Economy.Spend(cup == 1 ? 250 : Fee, "Drift entry")) { g.Hud.Toast("You can't afford the entry fee."); return false; }
            g.World.LoadAround(Map.Minami.At(Gate), 150); var v = g.Player.Car; if (v == null || !v.CanSlide) { if (v != null) g.Player.Exit(); v = Loan(rng.Range(0, 8), Map.Minami.At(Gate), 0); g.Population.Adopt(v); g.Player.Enter(v); g.Hud.Toast("The club lends you a car for the run."); }
            Cup = cup; On = k; grid = true; count = 4; t = gone = away = 0; Verdict = ""; Score.Reset(); Rival.Reset(); Put(v, Gate, k == Kind.Tandem ? 1.5f : 0); last = Gate; past[0] = past[1] = 0; g.Cam.Interior = false; g.Cam.Snap(g.Player);
            if (k == Kind.Tandem) { Lead = Loan((v.Paint + 3) % 8, Map.Minami.At(Gate + 9), 0); Lead.Crew(31); Lead.Pro = Lead.SlideMode = true; Put(Lead, Gate + 9, -1.5f); Foe = new[] { "Dex Yamada", "Mags Petrov", "Rosa Lindqvist" }[rng.Range(0, 3)]; if (cup > 0) { Foe = Finals[cup - 1]; g.Hud.Toast(new[] { "Quarter-final", "Semi-final", "Final" }[cup - 1] + " against " + Foe + "."); } } return true;
        }
        public void Quit(string why) { if (!Active) return; End(); if (why != null) g.Hud.Banner(why); }
        void End() { On = Kind.None; grid = false; if (Lead != null) { var v = Lead; Lead = null; if (GodotObject.IsInstanceValid(v) && !v.IsQueuedForDeletion() && !v.PlayerDriven) { v.Throttle = 0; v.BrakeInput = 1; v.Pro = false; g.Later(6, () => { if (!v.PlayerDriven) v.QueueFree(); }, v); } } }

        public void Tick(float dt)
        {
            float near = 99;
            var v = g.Player.Car; if (v != null && !v.CanSlide) v = null; if (v != null) v.SlideMode = g.Save.Slide || Active || g.Duty is { Racing: true } && g.Duty.M.Now.Goals[0].Kind == Do.Drift; if (v != null && g.Online.On) foreach (var f in g.Online.Friends) if (f.Car != null && Alive(f.Car)) near = Mathf.Min(near, Mathf.Max(0, P2.Distance(f.Car.Pos, v.Pos) - v.Spec.Length));
            if (Active && (g.Ending != Game.Fate.None || v == null || v.Wrecked)) { Quit("Run over."); return; }
            if (grid) { t += dt; v.Throttle = v.Steer = 0; v.BrakeInput = 1; v.Handbrake = false; if (Lead != null) { Lead.Throttle = 0; Lead.BrakeInput = 1; Lead.Rouse(); } int left = 4 - (int)(t / 1.05f); if (left < count) { count = left; g.Hud.Banner(left > 0 ? left.ToString() : "GO!"); Sfx.Chime(); if (left <= 0) { grid = false; t = 0; } } return; }
            if (v == null) { if (Score.Run > 0) Score.Lose("BAILED"); Zone = null; return; }
            var loop = Map.Minami; bool here = Map.Touge.Has(v.Pos, 20); float wall = 99, s = 0, side = 0, off = 99; if (here) { off = loop.Project(v.Pos, out s, out side); wall = Wall(v, loop, s, side); } wall = Mathf.Min(wall, near); /* frôler un ami compte comme frôler le mur */
            if (Lead != null && Alive(Lead)) wall = Mathf.Min(wall, Mathf.Max(0, P2.Distance(Lead.Pos, v.Pos) - v.Spec.Length));
            float old = Score.Last; Score.Step(dt, v.Speed, v.SlipAngle, wall, v.Paved); if (here && off < 9) Corner(Score, 0, s, side); if (Score.Take() is { Length: > 0 } note) Said(note); if (Score.Last != old && Score.Last > 0) Cashed(Score.Last);
            if (Auto && !Active && g.Duty is { Racing: true, Hold: false }) Fly(v, dt, 1); if (Active) Judge(v, dt, s, off); else Zones(v, dt);
        }
        static bool Alive(Vehicle v) => GodotObject.IsInstanceValid(v) && !v.IsQueuedForDeletion();
        public string Word { get; private set; } = ""; public float WordAge { get; private set; } = 9; void Said(string w) { Word = w; WordAge = 0; } public void Age(float dt) => WordAge += dt;
        void Cashed(float p) { if (p > g.Save.BestDrift) { if (g.Save.BestDrift > 500) g.Hud.Toast($"Best drift  {p:N0}"); g.Save.BestDrift = p; } if (p > 3000 && Map.Touge.Has(g.Player.Pos, 20)) g.World.Sites.Excite = 5; }
        public void Crash(float hit) { if (hit > 4) Score.Lose("CRASH"); }
        /// <summary>Place entre le coin arrière de la voiture et le mur de la ligne droite.</summary>
        static float Wall(Vehicle v, Road r, float s, float side) { if (s < Map.WallFrom || s > Map.WallTo + 96) return 99; float a = Mathf.DegToRad(U.Delta(U.Yaw(r.Dir(s)), U.Yaw(v.Dir))); return Mathf.Max(0, Map.MinamiHalf + 1.05f - side - Mathf.Abs(Mathf.Sin(a)) * v.Spec.Length * .5f - Mathf.Abs(Mathf.Cos(a)) * v.Spec.Width * .5f); }
        void Corner(DriftScore d, int who, float s, float side) { float was = past[who]; past[who] = s; if (s < was || s - was > 6) return; foreach (var (at, e) in Map.MinamiClips) if (was < at && s >= at && side * e > Map.MinamiHalf - 3.1f) d.Clip(); }

        void Judge(Vehicle v, float dt, float s, float off)
        {
            t += dt; float L = Map.Minami.Length, d = s - last; if (d > L / 2) d -= L; else if (d < -L / 2) d += L; if (off < 14 && Mathf.Abs(d) < 45) { last = s; gone += d; away = 0; } else if ((away += dt) > 8) { Quit("You left the track."); return; }
            if (Lead != null && Alive(Lead)) { Fly(Lead, dt, gone > Ahead() + 4 ? .9f : Cup > 0 ? Nerve[Cup - 1] : 1); float o = Map.Minami.Project(Lead.Pos, out float ls, out float lside); Rival.Step(dt, Lead.Speed, Lead.SlipAngle, Wall(Lead, Map.Minami, ls, lside), Lead.Paved); if (o < 9) Corner(Rival, 1, ls, lside); Rival.Take(); }
            if (Auto) Fly(v, dt, 1, Lead); if (gone < L - 12 && t < 170) return;
            Score.Bank(); Rival.Bank(); float p = Score.Banked; if (p > 0) { g.Save.TopRuns.Add(p); g.Save.TopRuns.Sort((a, b) => b.CompareTo(a)); if (g.Save.TopRuns.Count > 10) g.Save.TopRuns.RemoveAt(10); } float mark = On == Kind.Tandem ? Mathf.Max(2000, Rival.Banked) : Goal[1]; string rank = DriftScore.Rank(p, mark); int pay = Pay["DCBAS".IndexOf(rank[0])]; g.Save.DriftRuns++;
            if (On == Kind.Tandem) { bool won = p >= Rival.Banked; Verdict = won ? $"You beat {Foe}  {p:N0} to {Rival.Banked:N0}" : $"{Foe} wins  {Rival.Banked:N0} to {p:N0}"; if (won) g.Save.TandemWins++; pay = won ? 800 : pay / 2; if (Cup > 0) { int round = Cup; pay = won ? Purse[round - 1] : 0; if (won && round == 3) { g.Save.DriftCups++; Verdict = "Champion of Minami!  " + Verdict; } else if (won) g.Later(7, () => { if (!Active && !g.Engaged && Map.Touge.Has(g.Player.Pos, 60) && g.Ending == Game.Fate.None) Start(Kind.Tandem, round + 1); }, g); else Verdict = "Out of the cup.  " + Verdict; } } else { bool best = p > g.Save.BestMinami; if (best) g.Save.BestMinami = p; Verdict = $"Rank {rank}   {p:N0} points" + (best ? "   personal best" : ""); }
            g.Hud.Banner(Verdict); if (pay > 0) g.Economy.Earn(pay, "Ebisu Minami"); g.World.Sites.Excite = 8; g.SaveNow(false); End();
        }
        float Ahead() { if (Lead == null) return 0; Map.Minami.Project(Lead.Pos, out float a, out _); float L = Map.Minami.Length, d = a - last; if (d > L / 2) d -= L; else if (d < -L / 2) d += L; return gone + d; }

        void Zones(Vehicle v, float dt)
        {
            if ((zoneT -= dt) > 0) return; zoneT = .2f; DriftZone now = null; foreach (var z in Map.DriftZones) if (P2.Distance(z.R.At((z.S0 + z.S1) * .5f), v.Pos) < z.S1 - z.S0 && z.R.Project(v.Pos, out float s, out _) < z.R.Half + 3 && s > z.S0 && s < z.S1) { now = z; break; }
            if (now == Zone) return; if (Zone != null) { float p = ZonePoints; int i = Array.IndexOf(Map.DriftZones, Zone), old = Zone.Stars(g.Save.Zones[i]), n = Zone.Stars(p); if (p > g.Save.Zones[i]) g.Save.Zones[i] = p; if (n > 0) g.Hud.Banner($"{Zone.Name}   {new string('*', n)}   {p:N0}"); if (n > old) g.Economy.Earn((n - old) * 200, Zone.Name); }
            Zone = now; if (now != null) { zoneBase = Score.Banked; g.Hud.Toast($"Drift zone: {now.Name}. {now.Goal[0]:N0}, {now.Goal[1]:N0}, {now.Goal[2]:N0} points."); }
        }

        /// <summary>Pilote de glisse : vise un point de la boucle avec la trajectoire (pas avec le nez), lance la voiture au frein à main, dose les gaz.</summary>
        /// <summary>Voiture de prêt préparée pour la glisse : vraie propulsion, pont bloqué, grand angle.</summary>
        static readonly string[] looks = { "Body2+Wing1+Rims1+Color2+Vinyl3+VinylTone0", "Body3+Wing3+Rims2+Color0+Vinyl4+VinylTone3+RimTone3", "Body1+Wing2+Hood1+Rims3+Color5+Vinyl5+VinylTone0", "Body3+Wing2+Hood3+Rims1+Color8+Finish2+RimTone1" };
        Vehicle Loan(int look, P2 at, float yaw) { var v = Game.I.Population.Spawn("sable", look, at, yaw); v.Fit(Studio.Recipe(v.Stock, looks[look % looks.Length] + "+Turbo1+Diff2+Drive1+Tyres3+Lock1+Springs1+Height2+Camber2+Exhaust1")); return v; }
        public static void Fly(Vehicle v, float dt, float ease, Vehicle chase = null)
        {
            var r = Map.Minami; float L = r.Length, sp = v.Speed; r.Project(v.Pos, out float s, out float side); float look = 5 + sp * .55f, bend = Map.Bend(r, s + look, 9), want = Mathf.Sign(bend) * Mathf.Clamp(Mathf.Abs(bend) * 60, 0, 1) * 1.8f; if (s > Map.WallFrom && s < Map.WallTo) want = 2;
            float fall = Mathf.Clamp(4 + 9.8f * (U.GroundY(r.At(Map.Wrap(s + 24, L))) - U.GroundY(r.At(s))) / 24, 2, 6), cap = 30; /* en descente on freine plus tôt */ for (float q = 0; q < 12 + sp * 2; q += 4) { float k = Mathf.Abs(Map.Bend(r, s + q, 7)); cap = Mathf.Min(cap, Mathf.Sqrt(6.4f * ease / Mathf.Max(k, .004f) + 2 * fall * Mathf.Max(0, q - 3))); } if (chase != null && Alive(chase)) { float gap = P2.Distance(chase.Pos, v.Pos); if (gap < 8.5f) cap = Mathf.Min(cap, chase.Speed - .5f); }
            var go = v.LinearVelocity; var goal = r.At(Map.Wrap(s + look, L), want); float from = sp > 3 ? U.Yaw(new P2(go.X, -go.Z)) : U.Yaw(v.Dir), ang = U.Delta(from, U.Yaw(goal - v.Pos)); v.Steer = Mathf.Clamp(ang / 16, -1, 1); v.BrakeInput = v.Speed > cap + 1.2f ? Mathf.Clamp((v.Speed - cap) * .2f, .12f, .8f) : 0; v.Throttle = v.BrakeInput > 0 ? Mathf.Abs(v.SlipAngle) > 12 && v.BrakeInput < .3f ? .3f : 0 : Mathf.Clamp(.45f + (cap - sp) * .25f, .32f, 1);
            float soon = Map.Bend(r, s + 6 + sp * .8f, 10); bool flick = Mathf.Abs(v.SlipAngle) < 12 && sp > 8 && sp < cap + 3 && Mathf.Abs(side) < 4 && Mathf.Abs(soon) > .013f && ang * soon > -.2f; v.Handbrake = flick; if (flick) { v.Steer = Mathf.Sign(soon); v.Throttle = 1; }
            else if (Mathf.Abs(v.SlipAngle) > 12 && -Mathf.Sign(v.SlipAngle) == Mathf.Sign(soon) && Mathf.Abs(v.Steer) < .3f) v.Steer = Mathf.Sign(soon) * .3f;
        }
    }

    public sealed partial class Vehicle
    {
        /// <summary>Conduit par un pilote de glisse, avec la même physique que le joueur. Vrai si la voiture roule sur du dur.</summary>
        public bool Pro; public bool Paved => grounded > 1 && (hard[2] || hard[3]);
    }

    public sealed partial class Hud
    {
        /// <summary>Bureau d'Ebisu : passage noté, tandem, chrono.</summary>
        void BestRuns() { badge = "star"; var l = g.Save.TopRuns; Open("Best runs", l.Count == 0 ? "No judged run yet." : string.Join("\n", System.Linq.Enumerable.Select(l, (p, i) => $"{i + 1}.   {p:N0}   rank {DriftScore.Rank(p, Drifting.Goal[1])}")) + $"\n\nCups won: {g.Save.DriftCups}", ("Back", DriftMenu)); }
        public void DriftMenu()
        {
            badge = "drift"; var v = g.Player.Car; string ride = v != null && v.CanSlide ? "You run your " + v.Spec.Name + "." : "The club lends you a Kestrel."; var c = Array.Find(Racing.Courses, x => x.Id == "minami"); float lap = Racing.Record(g.Save, c);
            Open("Ebisu Minami", $"One lap: the drop, the last corner, the wall, then the hairpins.\n{ride} Angle, speed and clipping points score. Hit something and the combo is gone." + (g.Save.BestMinami > 0 ? $"\nBest run: {g.Save.BestMinami:N0}   Tandems won: {g.Save.TandemWins}" : "") + (lap > 0 ? $"   Best lap: {Racing.Stamp(lap)}" : ""), ("Judged run  $40", () => { Close(); g.Drift.Start(Drifting.Kind.Solo); }), ("Tandem battle  $40", () => { Close(); g.Drift.Start(Drifting.Kind.Tandem); }), ("Championship  $250", () => { Close(); g.Drift.Start(Drifting.Kind.Tandem, 1); }), ("Best runs", BestRuns), ("Time trial against your ghost", () => { Close(); g.Race.Start(c, true); }), ("Free practice", () => { Close(); g.Save.Slide = true; g.Hud.Toast("Track is open. SLIDE mode is on."); }), ("Not now", Close));
        }
    }

    /// <summary>Points de la glisse en cours : total, multiplicateur, angle, temps pour enchaîner.</summary>
    public sealed partial class DriftView : HudView
    {
        protected override string State(float dt)
        {
            var d = G.Drift; if (d == null) return ""; d.Age(dt); var s = d.Score; bool word = d.WordAge < 1.4f; Visible = s.Run > 40 || word || d.Active && !d.Hold || d.Zone != null; if (!Visible) return ""; float top = G.Duty != null ? 246 : 150; if (Position.Y != top) Position = new Vector2(Position.X, top); /* sous le chrono d'une épreuve */ return $"{(int)(s.Run / 10)}|{s.Combo}|{(int)(s.Angle / 2)}|{(int)(s.Grace * 30)}|{(word ? d.Word + (int)(d.WordAge * 12) : "")}|{(int)s.Banked}|{(int)(d.ZonePoints / 20)}|{(int)d.Rival.Banked}";
        }
        protected override void Paint()
        {
            var d = G.Drift; var s = d.Score; float w = Size.X, c = w / 2; bool word = d.WordAge < 1.4f; if (s.Run > 40)
            {
                string n = $"{s.Run:N0}"; float a = Ui.Wide(Ui.Bold, n, 66); string x = $"x{s.Combo:0.#}".Replace(',', '.'); float b = Ui.Wide(Ui.Bold, x, 42), at = c - (a + b + 16) / 2; Ui.Write(Ui.Bold, new Vector2(at, 62), n, 66, Hud.Ink); Ui.Write(Ui.Bold, new Vector2(at + a + 16, 62), x, 42, s.Combo >= 4 ? Ui.Red : Hud.Amber);
                Ui.Bar(new Rect2(c - 130, 76, 260, 9), s.Grace, s.On ? Ui.Teal : Hud.Amber); var o = new Vector2(c, 190); const float R = 74; float up = -Mathf.Pi / 2, g = Mathf.DegToRad(Mathf.Clamp(-s.Angle, -80, 80)); Pen.Arc(o, R, up - 1.4f, up + 1.4f, new Color(1, 1, 1, .25f), 7); if (Mathf.Abs(g) > .02f) Pen.Arc(o, R, up + Mathf.Min(0, g), up + Mathf.Max(0, g), Mathf.Abs(s.Angle) > 45 ? Ui.Red : Ui.Teal, 7); Ui.Write(Ui.Bold, new Vector2(c - 60, 162), $"{Mathf.Abs(s.Angle):0}°", 34, Hud.Ink, HorizontalAlignment.Center, 120);
            }
            if (word) { bool bad = d.Word is "CRASH" or "SPUN OUT" or "BAILED"; Ui.Write(Ui.Bold, new Vector2(0, 200), d.Word, 32, new Color(bad ? Ui.Red : Hud.Amber, Mathf.Clamp(2.4f - d.WordAge * 1.8f, 0, 1)), HorizontalAlignment.Center, w); }
            string low = d.Active ? d.On == Drifting.Kind.Tandem ? $"YOU {s.Banked:N0}     {d.Foe.ToUpperInvariant()} {d.Rival.Banked:N0}" : $"TOTAL {s.Banked:N0}" : d.Zone != null ? $"{d.Zone.Name.ToUpperInvariant()}   {d.ZonePoints:N0} / {d.Zone.Goal[Mathf.Min(2, d.Zone.Stars(d.ZonePoints))]:N0}" : ""; if (low != "") Ui.Write(Ui.Bold, new Vector2(0, 236), low, 27, Hud.Ink, HorizontalAlignment.Center, w);
        }
    }
}
