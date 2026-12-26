using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>S'engager à Fort Petrel : guichet du recruteur, stand de tir, convoi de ravitaillement attaqué en route, patrouille en hélicoptère, grades. Hors ligne seulement.</summary>
    public sealed class Army
    {
        /// <summary>Cible de tir ou dépôt de carburant : quelque chose d'immobile que les balles détruisent.</summary>
        public sealed class Mark { public Node3D Body; public float Life, Fall = -1; public bool Fuel, Down; }
        readonly Game g; readonly List<Mark> marks = new(); readonly List<Actor> foes = new(); Mission errand; Service.Kind kind; Actor clerk; Vehicle ride, block; float clock, look, fight; int line, seed, due; bool lent, staged; P2 trap, trapDir; readonly Rng rng = new((int)(Time.GetTicksUsec() & 0xFFFFF));
        public Army(Game g) => this.g = g; SaveData S => g.Save; public Mission Errand => errand; public bool On => errand != null; public float Clock => clock; public IReadOnlyList<Mark> Marks => marks; public IReadOnlyList<Actor> Foes => foes; public Vehicle Ride => ride; public P2 Trap => trap; public int Last { get; private set; } = -1;
        static bool Ok(GodotObject o) => o != null && GodotObject.IsInstanceValid(o) && !(o is Node n && n.IsQueuedForDeletion()); bool Free => g.Duty == null && !g.InOnlineLife && !g.Online.On && g.Runner.Active == null && !g.Race.Active && !g.Drift.Active && g.Visitors.On == Invasion.Stage.None;
        /// <summary>Laissez-passer : les engagés entrent au fort et y tirent sur les cibles.</summary>
        public bool Pass => S.Enlisted && !g.InOnlineLife; public bool Cleared(Vehicle v) => !g.InOnlineLife && (Service.Cleared(S, v.Stock) || On && v == ride);
        public bool Offer => g.Player.Car == null && Free && g.Law.State == LawState.Clear && P2.Distance(g.Player.Pos, Service.Desk) < 3.2f; public int Left => marks.Count(m => !m.Down) + foes.Count(a => Ok(a) && !a.Gone) + due;

        public void Tick(float dt)
        {
            if ((look -= dt) <= 0) { look = 1; bool near = !g.InOnlineLife && P2.Distance(g.Player.Pos, Service.Desk) < 90; if (near && !Ok(clerk)) { clerk = g.Population.Cast(Actor.Create(g, 11, false, null)); clerk.Staff(new Population.Post(Service.Desk + new P2(1.3f, .4f), Service.Desk + new P2(1.3f, .4f), 180, "talk", null, "Looking for work with a view?", "Range is open. So is the motor pool.", "Stand up straight. No, straighter.")); clerk.Look.WearSoldier(11); } else if (!near && Ok(clerk)) { clerk.Finished = true; clerk = null; } }
            for (int i = marks.Count - 1; i >= 0; i--) { var m = marks[i]; if (m.Fall < 0) continue; m.Fall += dt; if (!m.Fuel) m.Body.Rotation = new Vector3(-Mathf.Min(1.5f, m.Fall * 7), m.Body.Rotation.Y, 0); }
            if (errand == null) return; if (g.Runner.Active != errand) { Tidy(); return; } var step = g.Runner.Step; int at = g.Runner.StepIndex; foes.RemoveAll(a => !Ok(a) || a.Gone && a.Finished);
            switch (kind)
            {
                case Service.Kind.Drill: if (at > 0) { clock += dt; if (g.Guns.Current is { } w) w.Ammo = Math.Max(w.Ammo, Arsenal.Of(w.Id).Magazine); if (clock > Service.DrillLimit) { g.CancelMission("Too slow. The range is closing."); return; } } if (step.Kind == StepKind.Clear && line != at / 2) { line = at / 2; Raise(line); } break;
                case Service.Kind.Supply:
                    if (at > 0 && (!Ok(ride) || ride.Wrecked)) { g.CancelMission("The truck was wrecked."); return; } if (!staged && at == 1 && P2.Distance(g.Player.Pos, trap) < 150) { staged = true; Ambush(); }
                    if (step.Kind == StepKind.Clear && foes.Count > 0 && ((fight += dt) > 150 || foes.All(a => !Ok(a) || a.Gone || P2.Distance(a.Pos, g.Player.Pos) > 190))) { foreach (var a in foes) if (Ok(a) && !a.Gone) a.Finished = true; foes.Clear(); g.Hud.Toast("The raiders have had enough."); } break;
                case Service.Kind.Patrol: if (at > 0 && at < 4 && (!Ok(ride) || ride.Wrecked)) { g.CancelMission("The helicopter was lost."); return; } if (at == 3 && P2.Distance(g.Player.Pos, Service.Pad) > 35) foreach (var v in g.Population.All) if (v != ride && !v.PlayerDriven && v.Driver == null && P2.Distance(v.Pos, Service.Pad) < 12) { v.QueueFree(); break; } /* le plot reste libre pour l'atterrissage */ break;
            }
            if (g.Runner.Active == errand && g.Runner.Step.Kind == StepKind.Clear) g.Runner.Step.Text = kind switch { Service.Kind.Drill => $"Hit the targets: {Left} left", Service.Kind.Supply => $"Raiders! Drive them off: {Left} left", _ => $"Burn the fuel dumps: {Left} left" };
        }

        // ---- Départ ------------------------------------------------------------------------------------
        public void Enlist() { S.Enlisted = true; g.Hud.Banner("Welcome to Fort Petrel, Recruit"); g.Hud.Toast("The guards will let you in from now on."); g.SaveNow(false); }
        public void Start(Service.Kind k)
        {
            if (!Free || !S.Enlisted || Service.Rank(S) < Service.Jobs[(int)k].Rank) return; Tidy(); kind = k; clock = fight = 0; line = -1; staged = false; due = 0; seed = rng.Range(1, 9999); var info = Service.Jobs[(int)k]; int rank = Service.Rank(S); var m = new Mission { Id = "army_" + k, Title = info.Name, Kind = MissionKind.Event, Start = Service.Desk, Reward = Service.Pay(k, rank) }; void Add(Step s) => m.Steps.Add(s);
            switch (k)
            {
                case Service.Kind.Drill:
                    for (int i = 0; i < 3; i++) { Add(new Step { Kind = StepKind.GoIn, At = Service.Lines[i], Radius = 3, Text = i == 0 ? "Go to the first firing line" : "Next line. Run!" }); Add(new Step { Kind = StepKind.Clear, At = Service.Lines[i], Text = "Hit the targets", Line = i == 2 ? "Cease fire. Stand easy." : "" }); }
                    if (!S.Weapons.Exists(w => w.Id == "rifle")) { lent = true; S.Loan = "rifle"; Arsenal.Give(S, "rifle", 2); g.Hud.Toast("The range lends you a rifle."); } g.Guns.Equip("rifle"); break;
                case Service.Kind.Supply:
                {
                    var depots = g.City.Lots.Where(l => l.Kind == LotKind.Warehouse && !l.Open && P2.Distance(l.Curb, Service.Pool) is > 900 and < 3200).ToList(); var to = depots.Count > 0 ? depots[seed % depots.Count] : g.City.Nearest(LotKind.Warehouse, City.Start); var way = Routes.Drive(Service.Pool, to); float len = way.Length; (trap, trapDir) = Spot(way, len, rng.Range(.4f, .55f));
                    ride = g.Population.Spawn("quarter", 0, Service.Pool, 90); ride.Job = true; ride.BrakeInput = 1; g.Population.Adopt(ride); Add(new Step { Kind = StepKind.Drive, At = Service.Pool, Radius = 14, Needs = VehicleClass.Truck, Text = "Take the wheel of the supply truck, outside the gate", Line = "Medicine and flour. Somebody wants it badly. Keep your head down." });
                    Add(new Step { Kind = StepKind.Drive, At = trap - trapDir * 34, Radius = 16, Needs = VehicleClass.Truck, KeepIntact = true, Text = "Drive the supplies toward " + to.Name }); Add(new Step { Kind = StepKind.Clear, At = trap, Text = "Raiders!", Line = "Road is clear. Move before they come back." }); Add(new Step { Kind = StepKind.Drive, At = to.Stop, Radius = to.Reach + 4, Needs = VehicleClass.Truck, KeepIntact = true, TimeLimit = Mathf.Ceil((40 + len * .6f / 8) / 5) * 5, Text = "Deliver to " + to.Name, Line = "All of it, and only a little dented. Good work." }); due = 3 + Math.Min(3, rank / 2);
                    if (S.Weapons.Count == 0) { lent = true; S.Loan = "smg"; Arsenal.Give(S, "smg", 4); g.Hud.Toast("The motor pool lends you a gun for the road."); } break;
                }
                case Service.Kind.Patrol:
                {
                    ride = g.Population.All.FirstOrDefault(v => Ok(v) && !v.Wrecked && v.Stock.Id == "bulwark" && v.Driver == null && P2.Distance(v.Pos, Service.Pad) < 8); if (ride == null) { ride = g.Population.Spawn("bulwark", 0, Service.Pad, 180); } ride.Job = true; g.Population.Adopt(ride); var camp = Service.Camp(g.City, seed); var gates = new List<P2>(); for (int i = 1; i <= 4; i++) { var mid = Service.Pad + (camp - Service.Pad) * (i / 5f); var d = camp - Service.Pad; var side = new P2(-d.Z, d.X) * (1 / d.Length); gates.Add(mid + side * (Mathf.Sin(i * Mathf.Pi / 2.5f) * 170 * (seed % 2 == 0 ? 1 : -1))); }
                    Add(new Step { Kind = StepKind.Drive, At = Service.Pad, Radius = 16, Needs = VehicleClass.Helicopter, Text = "Board the Bulwark on its pad, inside the fort", Line = "Clear for takeoff. Follow the line, then find their fuel." }); Add(new Step { Kind = StepKind.Race, Gates = gates.ToArray(), At = gates[0], Radius = 48, Needs = VehicleClass.Helicopter, Text = "Fly the patrol line" }); Add(new Step { Kind = StepKind.Clear, At = camp, TimeLimit = 210 - rank * 12, Text = "Burn the fuel dumps", Line = "Nothing left but smoke. Come home." }); Add(new Step { Kind = StepKind.Drive, At = Service.Pad, Radius = 14, Needs = VehicleClass.Helicopter, Land = true, Text = "Land on the pad at Fort Petrel" });
                    for (int i = 0; i < 5; i++) { float a = i * Mathf.Tau / 5 + seed; var p = camp + new P2(Mathf.Cos(a), Mathf.Sin(a)) * rng.Range(9f, 17f); marks.Add(Dump(p, i)); } break;
                }
            }
            errand = m; g.Take(m);
        }
        /// <summary>Lieu de l'embuscade : sur la terre ferme, loin des ponts et des carrefours, vers le milieu du trajet.</summary>
        public static (P2 at, P2 dir) Spot(RouteFollower way, float len, float from)
        {
            way.Advance(len * from); var first = (way.Pos, way.Dir); for (float done = from * len; done < len - 220; done += 12) { var p = way.Pos; var d = way.Dir; var r = Map.Nearest(p, out float s, out _); bool ok = r.Y == null && s > r.TrimA + 40 && s < r.Length - r.TrimB - 40; for (int i = -5; i <= 1 && ok; i++) foreach (int e in new[] { -9, 0, 9 }) { var q = p + d * (i * 9f) + new P2(d.Z, -d.X) * e; if (!City.OnLand(q) || Mathf.Abs(Map.Look(q).Y - Map.Look(p).Y) > 5) { ok = false; break; } } if (ok) return (p, d); way.Advance(12); } return first;
        }
        void Raise(int n) { foreach (var m in marks) if (Ok(m.Body)) m.Body.QueueFree(); marks.Clear(); foreach (var p in Service.Targets(n, seed)) marks.Add(Board(p)); Sfx.Clack(g.Player.GlobalPosition); }
        /// <summary>Barrage : une camionnette en travers de la voie, des pillards armés autour.</summary>
        void Ambush()
        {
            float yaw = U.Yaw(trapDir); var side = new P2(trapDir.Z, -trapDir.X); block = g.Population.Spawn("mule", 5, trap + side * .4f, yaw + 72); block.Job = true; block.BrakeInput = 1; g.Population.Adopt(block); int n = due; due = 0;
            for (int i = 0; i < n; i++) { var p = trap + trapDir * (2.5f + i % 2 * 3.5f) + side * ((i - (n - 1) * .5f) * 2.6f); var a = g.Population.Cast(Actor.Create(g, rng.Range(0, 9999), false, null)); a.Maraud(p, i == n - 1 ? "shotgun" : i % 2 == 0 ? "smg" : "pistol"); foes.Add(a); }
        }

        // ---- Tirs et fin -------------------------------------------------------------------------------
        public void Aimed(List<Guns.Mark> l) { if (errand != null) foreach (var m in marks) if (!m.Down) l.Add(new Guns.Mark(m.Body.GlobalPosition, m.Fuel ? 2.4f : 1.95f, true, m, m.Fuel ? 1.7f : .5f)); }
        public void Struck(Mark m, float dmg) { if (m.Down || (m.Life -= dmg) > 0) return; m.Down = true; m.Fall = 0; if (!m.Fuel) { Sfx.Ping(m.Body.GlobalPosition); return; } g.Fx.Fire(m.Body.GlobalPosition, 9); Sfx.Boom(m.Body.GlobalPosition); m.Body.Visible = false; }
        public void Finished(bool win, string why)
        {
            var info = Service.Jobs[(int)kind]; int pay = errand.Reward; float took = clock; Tidy(true); if (!win) { g.Hud.Banner("Job failed. " + why); return; } int points = info.Points; string extra = ""; if (kind == Service.Kind.Drill) { bool best = S.BestDrill <= 0 || took < S.BestDrill; if (best) S.BestDrill = took; if (took < Service.DrillPar) { points += 10; pay += 150; extra = " Under par!"; } extra = $" {took:0.0} s.".Replace(',', '.') + (best ? " Your best." : "") + extra; } else S.Sorties++;
            g.Economy.Earn(pay, info.Name); g.Hud.Banner("Job done: " + info.Name + "." + extra); Last = points; int up = Service.Gain(S, points); if (up >= 0) { g.Hud.Banner("Promoted: " + Service.Ranks[up].Name); g.Hud.Toast(Service.Ranks[up].Perk); Sfx.Chime(); } g.SaveNow(false);
        }
        void Tidy(bool keep = false)
        {
            errand = null; foreach (var m in marks) if (Ok(m.Body)) m.Body.QueueFree(); marks.Clear(); foreach (var a in foes) if (Ok(a) && !a.Gone) a.Finished = true; foes.Clear(); due = 0; foreach (var v in new[] { ride, block }) if (Ok(v)) v.Job = false; ride = block = null; if (lent) { lent = false; Service.Return(S); g.Guns.Equip(S.Weapon); }
        }
        public void Clear() { Tidy(); if (Ok(clerk)) clerk.Finished = true; clerk = null; }

        // ---- Décors ----------------------------------------------------------------------------------
        Mark Board(P2 p)
        {
            var k = new MeshKit(); k.Box(new Vector3(0, .05f, 0), new Vector3(.7f, .1f, .5f), 0x3A4147); k.Tube(Vector3.Zero, Vector3.Up * 1, .035f, .035f, 0x8A6B4A, 6); k.Tube(new Vector3(0, 1.4f, -.02f), new Vector3(0, 1.4f, .02f), .5f, .5f, 0xF1ECE0, 20); k.Tube(new Vector3(0, 1.4f, .02f), new Vector3(0, 1.4f, .03f), .34f, .34f, 0xD23A2E, 20); k.Tube(new Vector3(0, 1.4f, .03f), new Vector3(0, 1.4f, .04f), .16f, .16f, 0xF1ECE0, 16);
            var n = new Node3D { Name = "Target" }; g.AddChild(n); k.Spawn("Board", n).Scale = new Vector3(1.35f, 1.12f, 1); n.GlobalPosition = U.V(p, U.GroundY(p)); n.Rotation = new Vector3(0, Mathf.Pi, 0); n.ResetPhysicsInterpolation(); return new Mark { Body = n, Life = 10 };
        }
        Mark Dump(P2 p, int i)
        {
            var k = new MeshKit(); var r = new Rng(i + 5); for (int a = 0; a < 5; a++) { var at = new Vector3(Mathf.Cos(a * 1.26f) * .75f, 0, Mathf.Sin(a * 1.26f) * .75f); k.Tube(at, at + Vector3.Up * .95f, .33f, .33f, a % 2 == 0 ? 0xB0453A : 0x3F5F4F, 12); } k.Tube(new Vector3(0, .95f, 0), new Vector3(0, 1.9f, 0), .33f, .33f, 0xD9A93A, 12); k.Box(new Vector3(1.9f, .5f, .3f), new Vector3(1.2f, 1, 1), 0x9A7B55); k.Box(new Vector3(-1.8f, .4f, -.4f), new Vector3(1, .8f, 1.1f), 0x9A7B55);
            var n = new Node3D { Name = "Dump" }; g.AddChild(n); { var mesh = k.Spawn("Fuel", n); mesh.VisibilityRangeEnd = 900; mesh.Scale = Vector3.One * 1.4f; } float y = Map.Terrain(p); n.GlobalPosition = U.V(p, y - .05f); n.Rotation = new Vector3(0, r.Range(0f, 6f), 0); n.ResetPhysicsInterpolation(); return new Mark { Body = n, Life = 180, Fuel = true };
        }
    }

    public sealed partial class Game { public Army Army; public void CancelMission(string why) { if (Runner.Active != null) EndMission(false, why); } }
    public sealed partial class Actor
    {
        /// <summary>Pillard : même comportement que les visiteurs, avec une arme ordinaire.</summary>
        public void Maraud(P2 at, string gun) { Raider = Hostile = true; arm = Arsenal.Of(gun); Life = 55; mode = Mode.Guard; Look.WearMe(Self.Suit(Self.Clean(null), Self.Costumes.First(c => c.Name == (seed % 2 == 0 ? "Shadow" : "Night raider")))); Look.Arm(gun); GlobalPosition = U.V(at, U.GroundY(at)); Face(g.Player.GlobalPosition - GlobalPosition, 9); ResetPhysicsInterpolation(); shot = 1 + seed % 4 * .3f; }
    }
    public sealed partial class Hud
    {
        public void ArmyDesk()
        {
            var s = g.Save; var l = new List<(string, Action)>(); badge = "star"; if (!s.Enlisted) { l.Add(("Enlist", () => { Close(); g.Army.Enlist(); ArmyDesk(); })); l.Add(("Not today", Close)); Open("Fort Petrel recruiting", "The fort needs drivers, pilots and people who can shoot straight. The pay is honest, and the guards stop shooting at you.", l.ToArray()); return; }
            int rank = Service.Rank(s); foreach (var j in Service.Jobs) { var k = j.Id; l.Add(rank >= j.Rank ? ($"{j.Name}  ${Service.Pay(k, rank):N0}", () => { Close(); g.Army.Start(k); }) : ($"{j.Name}  from {Service.Ranks[j.Rank].Name}", () => Toast("You need to be a " + Service.Ranks[j.Rank].Name + " for that."))); } l.Add(("Leave", Close)); string next = rank + 1 < Service.Ranks.Length ? $"{Service.Ranks[rank + 1].Name} at {Service.Ranks[rank + 1].At} points. {Service.Ranks[rank + 1].Perk}" : "There is no higher rank here.";
            Open(Service.Ranks[rank].Name, $"Service: {s.Service} points, {s.Sorties} sorties." + (s.BestDrill > 0 ? $" Best drill: {s.BestDrill:0.0} s.".Replace(',', '.') : "") + "\nNext: " + next, l.ToArray());
        }
    }
}
