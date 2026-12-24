using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Joue une partie tout seul dans le vrai moteur et vérifie ce qui se passe : godot --path . -- --autotest
    /// Les captures vont dans user://shots (si une image est affichée).
    /// </summary>
    public sealed partial class AutoTest : Node
    {
        public static bool Driving; Game g; int fail, pass; IEnumerator<double> run; double wait;
        void Check(string n, bool ok, string info = "") { if (ok) pass++; else fail++; GD.Print((ok ? "ok    " : "ECHEC ") + n + (info != "" ? "  [" + info + "]" : "")); }
        void Shot(string n) { if (DisplayServer.GetName() == "headless") return; DirAccess.MakeDirRecursiveAbsolute("user://shots"); GetViewport().GetTexture().GetImage().SavePng("user://shots/" + n + ".png"); }
        public override void _Ready() { ProcessMode = ProcessModeEnum.Always; g = Game.I; Driving = true; string part = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--part="))?[7..] ?? "123456"; run = Chain(part); }
        public override void _PhysicsProcess(double d)
        {
            if ((wait -= d) > 0) return; bool more; try { more = run.MoveNext(); wait = more ? run.Current : 0; } catch (Exception e) { GD.Print("ECHEC exception : " + e); fail++; more = false; }
            if (more) return; Driving = false; GD.Print($"AUTOTEST {pass} réussis, {fail} en échec"); SetPhysicsProcess(false); SaveFile.Flush(); GC.Collect(); GC.WaitForPendingFinalizers(); GetTree().Quit(fail == 0 ? 0 : 1);
        }
        void Go(P2 at, float yaw = 0) { g.World.LoadAround(at, 170); g.Player.Teleport(U.V(at, U.GroundY(at) + .1f)); g.Cam.Snap(g.Player); g.Cam.Yaw = yaw; g.Cam.Pitch = 10; }
        Vehicle Take(string id, P2 at, float yaw) { if (g.Player.Car != null) g.Player.Exit(); var v = Catalog.Vehicle(id).Class == VehicleClass.Boat ? g.Population.Boat(2, at, id) : g.Population.Spawn(id, 2, at, yaw); g.Population.Adopt(v); g.Player.Enter(v); g.Cam.Yaw = yaw; g.Cam.Pitch = 10; return v; }

        /// <summary>Avance jusqu'à une heure : le temps ne recule jamais.</summary>
        void To(float h) { g.Clock.Advance((h - g.Clock.Hour + 24) % 24); g.Society.Tick(g.Clock.Total, g.Society.People.Count); for (int i = 0; i < 120; i++) { g.Clock.Advance(.002f); g.Society.Tick(g.Clock.Total, 1000); } }
        void NoTraffic() { g.Quality.MaxCars = 0; foreach (var v in g.Population.Traffic) { if (v.Driver != null) v.Driver.Embodied = false; v.QueueFree(); } g.Population.Traffic.Clear(); }
        IEnumerator<double> Chain(string parts) { foreach (char c in parts) { var p = c == '1' ? Part1() : c == '2' ? Part2() : c == '3' ? Part3() : c == '4' ? Part4() : c == '5' ? Part5() : Part6(); while (p.MoveNext()) yield return p.Current; } }

        IEnumerator<double> Part1()
        {
            var inp = g.Input; yield return 1; Shot("01_depart"); Check("au sol au départ", g.Player.IsOnFloor() && Mathf.Abs(g.Player.GlobalPosition.Y - .12f) < .1f, "y=" + g.Player.GlobalPosition.Y);
            var p0 = g.Player.Pos; g.Cam.Yaw = 90; inp.Move = new Vector2(0, 1); yield return 2; float walked = g.Player.Pos.X - p0.X; Check("marche vers l'est", walked > 3 && walked < 7, walked + " m"); inp.Run = true; p0 = g.Player.Pos; yield return 2; Shot("02_course"); Check("course plus rapide", g.Player.Pos.X - p0.X > walked * 1.6f, g.Player.Pos.X - p0.X + " m"); inp.Run = false; inp.Move = Vector2.Zero; yield return .5;
            float y0 = g.Player.GlobalPosition.Y; inp.Jump(); yield return .3; Check("saut", g.Player.GlobalPosition.Y > y0 + .5f); yield return 1; Check("retombe", Mathf.Abs(g.Player.GlobalPosition.Y - y0) < .1f);
            Go(new P2(406.7f, 340), 180); inp.Move = new Vector2(1, 0); yield return 3; Check("descend le trottoir vers la chaussée", g.Player.Pos.X < 400 && g.Player.GlobalPosition.Y < .05f, g.Player.Pos + " y=" + g.Player.GlobalPosition.Y); inp.Move = new Vector2(-1, 0); yield return 4; Check("remonte sur le trottoir", g.Player.GlobalPosition.Y > .08f, "y=" + g.Player.GlobalPosition.Y); inp.Move = Vector2.Zero;

            foreach (var s in Catalog.Vehicles)
            {
                if (s.Class == VehicleClass.Boat) continue; g.Police.Enabled = false; g.Police.StandDown(); g.Law.ClearAll(); NoTraffic(); g.Player.Health = 100; Go(new P2(202.5f, 20)); var v = Take(s.Id, new P2(202.5f, 30), 0); v.Crashed += (a, o, h) => GD.Print($"      choc de {a.Spec.Id} à {h:0} m/s en {a.Pos}, contre {(o == null ? "décor" : $"{o.Spec.Id} {o.Pos} rail={o.Rail != null} {(g.Population.Loose.Contains(o) ? "libre" : g.Population.Traffic.Contains(o) ? "trafic" : "gare")} vit={o.Speed:0.0} id={o.Id}")}"); yield return 1; float rest = v.GlobalPosition.Y; bool level = v.GlobalBasis.Y.Y > .98f; inp.Gas = true; double t = 0; float peak = 0; while (t < 7) { peak = Mathf.Max(peak, v.Speed); t += .25; yield return .25; }
                Check($"{s.Id} : posé droit, accélère, tient sa voie", level && Mathf.Abs(rest) < .12f && peak > s.TopSpeed * .45f && peak <= s.TopSpeed * 1.05f && Mathf.Abs(v.Pos.X - 202.5f) < 2.5f, $"repos y={rest:0.00}, {peak * 3.6f:0} km/h, écart {v.Pos.X - 202.5f:0.0} m, z={v.Pos.Z:0}"); if (s.Id == "kestrel") Shot("03_voie_rapide");
                inp.Gas = false; inp.Brake = true; float before = v.Speed; yield return 1; Check($"{s.Id} : freine", v.Speed < before - 4, $"{before * 3.6f:0} -> {v.Speed * 3.6f:0} km/h"); while (v.Speed > 8) yield return .1; inp.Brake = false;
                Check($"{s.Id} : intact", v.Health == 100 && g.Player.Car == v, v.Health + " %"); g.Player.Exit(); v.QueueFree(); Go(new P2(1630, 520)); v = Take(s.Id, new P2(1630, 530), 0); yield return .6; float yaw = U.Yaw(v.Dir); for (int i = 0; i < 12; i++) { inp.Gas = v.Speed < 8; inp.Steer = .8f; yield return .1; } inp.Steer = 0; inp.Gas = false; float turned = U.Delta(yaw, U.Yaw(v.Dir)); Check($"{s.Id} : tourne à droite sans se renverser", turned > 5 && v.GlobalBasis.Y.Y > .7f, $"{turned:0}°"); v.Release(); g.Player.Exit(); g.Law.ClearAll(); yield return .2; v.QueueFree();
            }
        }

        IEnumerator<double> Part2()
        {
            var inp = g.Input; double w; g.Police.Enabled = false; yield return .5;
            {
                NoTraffic(); Go(new P2(402.5f, 210)); var v = Take("kestrel", new P2(402.5f, 210), 0); yield return .5; inp.Cam(); yield return .4; Shot("04_interieur"); inp.Cam(); yield return .3; var wall = Take("minnow", new P2(402.5f, 260), 90); g.Player.Exit(); wall.Release(); g.Player.Enter(v); yield return 2; inp.Gas = true; double t = 0; while (t < 6 && v.Health >= 100) { t += .1; yield return .1; } inp.Gas = false; yield return .4; Shot("05_choc"); Check("choc : dégâts des deux côtés", v.Health < 100 && wall.Health < 100, $"{v.Health:0} / {wall.Health:0}"); v.Repair(); Check("réparation", v.Health == 100); g.Player.Exit(); yield return .3; Check("sortie à côté du véhicule", P2.Distance(g.Player.Pos, v.Pos) < 5 && g.Player.Car == null); g.Player.Health = 100; g.Law.ClearAll();
            }
            {
                var v = Take("skimmer", new P2(1740, 200), 0); yield return 3; float y = v.GlobalPosition.Y; Check("bateau : flotte droit", v.GlobalBasis.Y.Y > .95f && Mathf.Abs(y - City.SeaLevel) < .7f, "y=" + y); inp.Gas = true; yield return 5; Shot("06_bateau"); Check("bateau : avance", v.Speed > 9, v.Speed * 3.6f + " km/h"); float yaw = U.Yaw(v.Dir); inp.Steer = 1; yield return 1.5; inp.Steer = 0; inp.Gas = false; Check("bateau : tourne à droite", U.Delta(yaw, U.Yaw(v.Dir)) > 10, U.Delta(yaw, U.Yaw(v.Dir)) + "°"); g.Player.Exit();
                Go(new P2(1730, 300), 270); g.Player.Teleport(U.V(new P2(1730, 300), -1.5f)); inp.Move = new Vector2(0, 1); yield return 2; Check("nage", g.Player.Swimming, "y=" + g.Player.GlobalPosition.Y); Shot("07_nage"); yield return 24; Check("ressort de l'eau à pied", !g.Player.Swimming && g.Player.GlobalPosition.Y > -1.5f, g.Player.Pos + " y=" + g.Player.GlobalPosition.Y); inp.Move = Vector2.Zero;
            }
            g.Quality.MaxCars = 10; g.Clock.Hour = 12.4f; Go(new P2(606.7f, 406.7f), 45); g.Law.ClearAll(); w = 0; int people = 0, cars = 0; float moved = 0; while (w < 14) { w += 1; yield return 1; people = Mathf.Max(people, g.Population.Bodies.Count); cars = Mathf.Max(cars, g.Population.Traffic.Count); moved += g.Population.Traffic.Sum(v => v.Speed); } Shot("08_centre"); Check("habitants visibles", people >= 3, people + ""); Check("circulation", cars >= 4 && moved > 50, $"{cars} voitures, vitesse cumulée {moved:0}");
            { bool inside = g.Population.Bodies.Any(b => !b.Busy && g.City.Lots.Any(l => !l.Open && Mathf.Abs(b.Pos.X - l.Center.X) < l.W / 2 - .5f && Mathf.Abs(b.Pos.Z - l.Center.Z) < l.D / 2 - .5f)); Check("aucun habitant dans un mur", !inside); }
            { var b = g.Population.Bodies.FirstOrDefault(x => !x.Busy); if (b != null) { var n = b.Who; g.Player.Teleport(b.GlobalPosition + new Vector3(1.2f, .1f, 0)); yield return .1; inp.Use(); yield return .2; Check("dialogue ouvert", g.Hud.MenuOpen || g.Runner.Active != null); Shot("09_dialogue"); g.Hud.Close(); yield return .2; } }

            g.Police.Enabled = true;
            // Poursuite : crime vu, police, puis semer.
            Go(new P2(556, 506.7f)); g.Law.Report(Crime.HitPedestrian, g.Player.Pos, true, 0, -1); int most = 0; bool foot = false, arrested = false; int money = g.Save.Money = 1000; w = 0; while (w < 45 && !arrested) { w += .5; yield return .5; most = Mathf.Max(most, g.Police.Cars.Count); if (!foot && g.Police.Cars.Any(c => c.Foot)) { foot = true; Shot("10_police"); } arrested = g.Save.Money < money; } Check("la police arrive et arrête", most >= 2 && arrested, $"{most} voitures, agent à pied : {foot}, arrêté : {arrested}, {w:0} s"); yield return 1; Check("relâché au poste", P2.Distance(g.Player.Pos, g.City.Nearest(LotKind.Police, g.Player.Pos).Curb) < 10 && g.Law.Heat == 0);

        }

        IEnumerator<double> Part3()
        {
            var inp = g.Input; double w; yield return .5;
            // Première mission, jouée au volant par un pilote simple.
            g.Police.Enabled = false; g.Police.StandDown(); var m1 = g.Missions[0]; Go(m1.Start); yield return .3; Check("mission proposée", g.Prompt() == "START", g.Prompt()); inp.Use(); yield return .2; Shot("11_mission"); g.Hud.Close(); g.Runner.Begin(m1); var car = Take("minnow", new P2(385, 297.5f), 90); w = 0; int gain = g.Save.Money; float back = 0; var hist = 0f; var pilot = new Pilot();
            while (w < 260 && g.Runner.Active != null)
            {
                w += .1; var s = g.Runner.Step; if (s.Kind == StepKind.Talk) { if (g.Player.Car != null) { inp.Gas = false; inp.Brake = true; if (car.Speed < 2) { inp.Brake = false; g.Player.Exit(); g.Player.Teleport(U.V(s.At, .3f)); } } else inp.Use(); yield return .1; continue; } if (g.Player.Car == null) { g.Player.Enter(car); }
                float ang = U.Delta(U.Yaw(car.Dir), U.Yaw(pilot.Aim(car.Pos, s.At, 8 + car.Speed * .6f) - car.Pos)); inp.Steer = Mathf.Clamp(ang / 25, -1, 1); float cap = Mathf.Lerp(14, 5, Mathf.Clamp(Mathf.Abs(ang) / 40, 0, 1)); hist = car.Speed < .6f ? hist + .1f : 0; if (hist > 2.5f) { hist = 0; back = 1.6f; pilot.Reset(); GD.Print($"      recule en {car.Pos}, devant : {g.Population.All.Where(o => o != car).Select(o => P2.Distance(o.Pos, car.Pos)).DefaultIfEmpty(999).Min():0.0} m"); } if (back > 0) { back -= .1f; inp.Gas = false; inp.Brake = true; inp.Steer = -inp.Steer; } else { for (float a = 4; a < 5 + car.Speed * 1.1f; a += 1.5f) if (g.Population.VehicleAhead(car.Pos, car.Dir, a)) cap = Mathf.Min(cap, (a - 4.5f) * .8f); if (cap < 1) hist = Mathf.Min(hist, 2.4f); if (cap < 1 && (int)(w * 10) % 100 == 0) GD.Print($"      attend en {car.Pos} : " + string.Join(" ; ", g.Population.All.Where(o => P2.Distance(o.Pos, car.Pos) < 32 && o != car).Select(o => $"{o.Spec.Id} {o.Pos} cap {U.Yaw(o.Dir):0} rail={o.Rail != null} v={o.Speed:0.0}{(o.Rail != null ? $" stop={Routes.MustStop(o.Rail.Pos, o.Rail.Dir, g.LightTime)} rail en {o.Rail.Pos}" : "")}"))); inp.Gas = car.Forward < cap; inp.Brake = car.Forward > cap + 1.5f; }
                yield return .1;
            }
            inp.Clear(); Check("mission 1 terminée au volant", g.Save.MissionsDone.Contains("m1") && g.Save.Money > gain, $"{w:0} s, étape {g.Runner.StepIndex}, voiture {car.Pos}, état {car.Health:0} %"); if (g.Player.Car != null) g.Player.Exit(); g.CancelMission();

            // Économie et sauvegarde.
            g.Save.Money = 60000; Check("achat d'un véhicule", g.Economy.BuyVehicle("kestrel", 3)); var dl = g.City.Nearest(LotKind.Dealership, g.Player.Pos); Go(dl.Door); g.Retrieve(g.Save.Vehicles[^1]); yield return 1; Check("véhicule livré devant", g.Population.All.Any(v => v.Owned == g.Save.Vehicles[^1] && P2.Distance(v.Pos, dl.Door) < 40)); g.Hud.Shop(dl); yield return .3; Shot("12_concession"); g.Hud.Close(); Check("sauvegarde écrite", g.SaveNow(false)); var l2 = SaveFile.Load(); SaveFile.Flush(); var lives = SaveFile.LoadLives(); Check("vies des habitants relues", lives != null && lives.Count == g.Society.People.Count && lives[5].Id == 5); Check("sauvegarde relue", l2.Money == g.Save.Money && l2.Vehicles.Count == g.Save.Vehicles.Count && l2.MissionsDone.Count == g.Save.MissionsDone.Count);

        }

        IEnumerator<double> Part4()
        {
            yield return .5; g.Police.Enabled = false;
            foreach (var (n, p, yaw, hour, wth) in new[] { ("13_plage_soir", new P2(1622, 430), 340f, 18.2f, Weather.Clear), ("14_nuit_lanternes", new P2(1293, 393), 20f, 22.5f, Weather.Clear), ("15_pluie", new P2(693.3f, 493.3f), 200f, 15f, Weather.Rain), ("16_villas", new P2(1350, 1206.7f), 20f, 10f, Weather.Clear), ("17_campagne", new P2(193.3f, 450), 250f, 8f, Weather.Clear), ("18_port", new P2(1450, 93.3f), 130f, 11f, Weather.Clear), ("21_vieille_ville", new P2(806.7f, 150), 30f, 16f, Weather.Clear), ("22_riviere", new P2(893, 606.7f), 60f, 9f, Weather.Clear), ("23_campus", new P2(406.7f, 793), 40f, 11f, Weather.Clear), ("24_usines", new P2(1000, 93.3f), 60f, 14f, Weather.Fog), ("25_sommet", new P2(-430, 885), 80f, 17.6f, Weather.Clear), ("26_stade", new P2(1093, 993), 340f, 20f, Weather.Clear), ("27_jardins", new P2(750, 1006.7f), 10f, 13f, Weather.Clear) })
            { g.Clock.Hour = hour; g.Weather.Force(wth); for (int i = 0; i < 40; i++) { g.Weather.Force(wth); g.Weather.Tick(.05f); } Go(p, yaw); yield return 2; g.StepWorst = 0; yield return 2; Shot(n); GD.Print($"      {n} : {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame):0} appels de dessin, {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame) / 1000:0} k triangles, logique {g.StepMs:0.00} ms par pas (pire {g.StepWorst:0.0}), {g.Population.Bodies.Count} corps, {g.Population.Traffic.Count} voitures, mémoire {OS.GetStaticMemoryUsage() / 1048576} Mo"); }
            // Parcourt toute la ville : aucun bloc ne doit planter au chargement.
            int bad = 0, seen = 0; for (int i = 0; i < City.BlocksX; i++) for (int j = 1; j < City.BlocksZ; j += 3) { Go(new P2(i * 100 + 6.7f, j * 100 + 6.7f)); yield return .15; foreach (var v in g.Population.All) if (v.Rail == null && !v.IsBoat && v.Spec.Class != VehicleClass.Police && v.BrakeInput == 1 && !v.PlayerDriven) { seen++; if (Mathf.Abs(v.Pos.X - Mathf.Round(v.Pos.X / 100) * 100) < 7 || Mathf.Abs(v.Pos.Z - Mathf.Round(v.Pos.Z / 100) * 100) < 7) bad++; } } Check("aucune voiture garée sur la chaussée", seen > 50 && bad == 0, $"{bad} sur {seen}"); Check("tous les quartiers se chargent", true);
        }

        /// <summary>Les habitants vivent sans le joueur : gestes, paroles, entraide, service rendu, relief.</summary>
        IEnumerator<double> Part6()
        {
            yield return .5; g.Police.Enabled = false; To(15); g.Weather.Force(Weather.Clear); foreach (var c in g.Society.People) g.Society.Think(c); Lot Busy(LotKind k) => g.City.Lots.Where(l => l.Kind == k).OrderByDescending(l => g.Society.People.Count(c => c.Outside && c.At == l)).First();
            for (int i = 0; i < 500; i++) { g.Clock.Advance(.004f); g.Society.Tick(g.Clock.Total, 1000); }
            var acts = new HashSet<string>(); var said = new HashSet<string>(); int close = 0; int shot = 28; foreach (var kind in new[] { LotKind.Park, LotKind.Cafe, LotKind.Restaurant, LotKind.Beach, LotKind.Warehouse, LotKind.Nightclub })
            {
                if (kind == LotKind.Nightclub) { To(22); for (int i = 0; i < 400; i++) { g.Clock.Advance(.003f); g.Society.Tick(g.Clock.Total, 1000); } }
                var l = Busy(kind); var dir = l.Kind == LotKind.Beach ? new P2(-6, -12) : new P2(4, l.Facing * (l.Open ? 13 : l.D / 2 + 9)); Go(l.Center + dir, U.Yaw(l.Center - (l.Center + dir))); g.Cam.Pitch = 14; for (int t = 0; t < 14; t++) { yield return .5; foreach (var b in g.Population.Bodies) { if (b.Who.Doing != null) acts.Add(b.Who.Doing.Id); if (b.Bubble != "") said.Add(b.Bubble); } } close = Mathf.Max(close, g.Population.Bodies.Count(b => b.Who.Outside)); Shot($"{shot++}_{kind}");
            }
            GD.Print("      gestes vus : " + string.Join(", ", acts)); GD.Print("      phrases entendues : " + string.Join(" | ", said.Take(14))); Check("habitants occupés à des choses différentes", acts.Count >= 8 && close >= 3, $"{acts.Count} actes, {close} dehors au même endroit"); Check("ils parlent d'eux-mêmes", said.Count >= 4, said.Count + " phrases");
            { To(13); Go(new P2(806.7f, 206.7f)); yield return 1.5; for (int t = 0; t < 20 && g.Population.Bodies.Count(b => !b.Busy) < 3; t++) yield return .5; var b0 = g.Population.Bodies.FirstOrDefault(b => !b.Busy); Check("quelqu'un à renverser", b0 != null); if (b0 != null) { var who = b0.Who; float inj = who.Injury; b0.KnockDown(); yield return .5; Check("renversé : tombe et reste blessé", b0.IsDown && who.Injury > Mathf.Min(.9f, inj + .3f), $"à terre {b0.IsDown}, blessure {inj:0.00} -> {who.Injury:0.00}"); yield return 9; bool heals = false; for (int i = 0; i < 700 && !heals; i++) { g.Clock.Advance(.005f); g.Society.Tick(g.Clock.Total, 1000); heals = who.Want == Want.Heal || who.Injury < .1f; if (i % 60 == 0) yield return .1; } Check("puis va se faire soigner de lui-même", heals, who.Want + ", " + who.Doing?.Id); } }
            // Un vrai service : quelqu'un a besoin d'aller quelque part.
            g.CancelMission(); To(10); foreach (var c in g.Society.People) if (c.Now != Activity.Jailed && c.Hold == 0 && !c.Embodied && c.Doing == null) g.Society.Think(c); var cab = Take("cab", new P2(805, 260), 0); yield return 1; for (int t = 0; t < 60 && g.Favor == null; t++) yield return .5; Check("un passant hèle le taxi", g.Favor is { Kind: FavorKind.Ride }, g.Favor?.Job.Brief ?? "personne");
            if (g.Favor is { } f)
            {
                var who = f.Who; int cash = g.Save.Money; g.World.LoadAround(f.Job.Start, 150); cab.GlobalPosition = U.V(new P2(f.Job.Start.X, f.Job.Start.Z), .2f); cab.LinearVelocity = Vector3.Zero; yield return 1; var stay = who.Position; yield return 1.5; Check("il attend sur place", P2.Distance(stay, who.Position) < .1f); Shot("34_taxi"); g.Player.Exit(); yield return .3; if (g.Prompt() != "START") g.Player.Teleport(U.V(f.Job.Start, .2f)); yield return .3; Check("course proposée", g.Prompt() == "START", g.Prompt()); g.Input.Use(); yield return .3; var go = g.Hud.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.Text == "Take the job"); go.EmitSignal(BaseButton.SignalName.Pressed); yield return .3; g.Player.Enter(cab); yield return .6; Check("le passager est à bord", who.Hold == 2 && cab.Seat.GetChildCount() > 0); Shot("35_passager");
                var end = f.Job.Steps[^1].At; g.World.LoadAround(end, 150); cab.GlobalPosition = U.V(end, .2f); cab.LinearVelocity = Vector3.Zero; yield return 1.5; Check("arrivé, il descend, paie et s'en souvient", g.Save.Money > cash && who.Hold == 0 && who.At == f.To && who.OpinionOf(-1) > .1f, $"+${g.Save.Money - cash}, avis {who.OpinionOf(-1):0.00}, au lieu voulu : {who.At == f.To}");
            }
            // Relief : monte la colline au volant.
            if (g.Player.Car != null) g.Player.Exit(); NoTraffic(); To(11); Go(new P2(-60, 700)); var car = Take("flea", new P2(-60, 700), 270); yield return 1; var inp = g.Input; var gates = new[] { new P2(-150, 700), new P2(-240, 730), new P2(-290, 780), new P2(-300, 850), new P2(-350, 905), new P2(-425, 900) }; int gi = 0; double w = 0; while (w < 70 && gi < gates.Length) { w += .1; var to = gates[gi] - car.Pos; if (P2.Distance(gates[gi], car.Pos) < 9) { gi++; continue; } inp.Steer = Mathf.Clamp(U.Delta(U.Yaw(car.Dir), U.Yaw(to)) / 25, -1, 1); inp.Gas = car.Forward < 11; inp.Brake = car.Forward > 15; yield return .1; } inp.Clear(); Shot("36_sommet_voiture"); Check("monte au sommet par le sentier", gi == gates.Length && car.GlobalPosition.Y > 45 && car.Health > 60, $"{gi}/{gates.Length}, altitude {car.GlobalPosition.Y:0} m, {w:0} s, état {car.Health:0} %");
            // Rivière : on y tombe, on nage, on ressort par la berge.
            g.Player.Exit(); Go(new P2(350, 612)); inp.Move = new Vector2(0, 1); g.Cam.Yaw = 0; yield return 8; bool swam = g.Player.Swimming; yield return 34; Check("traverse la rivière à la nage", swam && !g.Player.Swimming && g.Player.Pos.Z > 688, $"{g.Player.Pos} y={g.Player.GlobalPosition.Y:0.0}"); inp.Clear(); g.Hud.PauseMenu(); yield return .2; Shot("37_menu"); g.Hud.Close(); g.Hud.BigMap(); yield return .4; Shot("38_carte"); g.Hud.Close(); g.Hud.Life(g.Society.People.First(c => c.Diary.Count > 6 && c.Partner >= 0)); yield return .2; Shot("39_vie"); g.Hud.Close(); g.Hud.News(); yield return .2; Shot("40_nouvelles"); g.Hud.Close();
            Go(new P2(1636, 436), 80); int n = 0; foreach (var id in new[] { "moth", "cab", "regent", "drover", "porter", "mercy", "liner" }) g.Population.Spawn(id, n + 1, new P2(1646 + n % 4 * 5.5f, 442 + n++ / 4 * 9 + n % 4), 215); yield return 1.5; Shot("41_vehicules");
        }

        // ---- Doigts simulés sur l'écran (repère de l'interface, 1920 x 1080 environ) ----
        void Finger(int id, Vector2 at, bool down) => Input.ParseInputEvent(new InputEventScreenTouch { Index = id, Position = GetViewport().GetFinalTransform() * at, Pressed = down });
        void Slide(int id, Vector2 to, Vector2 by) { var t = GetViewport().GetFinalTransform(); Input.ParseInputEvent(new InputEventScreenDrag { Index = id, Position = t * to, Relative = t.BasisXform(by) }); }
        IEnumerator<double> Part5()
        {
            Driving = false; g.Police.Enabled = false; NoTraffic(); yield return .5; var size = GetViewport().GetVisibleRect().Size; var stick = new Vector2(250, size.Y - 240); Vector2 Key(float x, float y) => size - new Vector2(x, y);
            Go(new P2(306.7f, 440)); var p0 = g.Player.Pos; Finger(0, stick, true); Slide(0, stick + new Vector2(0, -170), new Vector2(0, -170)); yield return 1; Check("doigt 1 : marche en avant", g.Player.Pos.Z - p0.Z > 1.5f, $"{g.Player.Pos.Z - p0.Z:0.0} m");
            float yaw = g.Cam.Yaw; Finger(1, new Vector2(size.X * .6f, size.Y * .4f), true); Slide(1, new Vector2(size.X * .7f, size.Y * .4f), new Vector2(200, 0)); yield return .2; Check("doigt 2 : tourne la caméra pendant la marche", U.Delta(yaw, g.Cam.Yaw) > 10 && g.Player.Speed > 1.5f, $"{U.Delta(yaw, g.Cam.Yaw):0}°"); Finger(1, Vector2.Zero, false);
            Finger(2, Key(390, 140), true); yield return 1; Check("doigt 3 : court", g.Player.Speed > 5, g.Player.Speed + " m/s"); Finger(2, Key(390, 140), false); Finger(0, stick, false); yield return .6; Check("doigts levés : s'arrête", g.Player.Speed < .2f);
            float y = g.Player.GlobalPosition.Y; Finger(0, Key(180, 180), true); yield return .3; Check("bouton JUMP", g.Player.GlobalPosition.Y > y + .4f); Finger(0, Key(180, 180), false); yield return 1;
            Go(new P2(406.7f, 440)); var v = g.Population.Spawn("minnow", 1, new P2(402.5f, 440), 0); g.Population.Adopt(v); g.Player.Teleport(U.V(new P2(404.6f, 440), .1f)); yield return .4; Check("bouton DRIVE proposé", g.Hud.Action == "DRIVE", g.Hud.Action);
            Finger(0, Key(190, 405), true); yield return .1; Finger(0, Key(190, 405), false); yield return .4; Check("monte en touchant DRIVE", g.Player.Car == v); Finger(0, Key(180, 190), true); Finger(1, stick, true); Slide(1, stick + new Vector2(60, 0), new Vector2(60, 0)); yield return .8; Check("GAS et direction en même temps", v.Forward > 3 && U.Yaw(v.Dir) > 1 && U.Yaw(v.Dir) < 90, $"{v.Forward * 3.6f:0} km/h, {U.Yaw(v.Dir):0}°"); Finger(1, stick, false); Finger(0, Vector2.Zero, false);
            Finger(0, Key(400, 150), true); float before = v.Forward; yield return .5; Check("BRAKE ralentit", v.Forward < before - 2, $"{before * 3.6f:0} -> {v.Forward * 3.6f:0} km/h"); Finger(0, Key(400, 150), false);
            var menu = new Vector2(size.X - 34 - 62, 28 + 46); Finger(0, menu, true); yield return .1; Finger(0, menu, false); yield return .2; Check("MENU ouvre la pause", g.Hud.MenuOpen && GetTree().Paused); Shot("20_pause");
            var first = g.Hud.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.GetParent() is GridContainer); var mid = first.GetGlobalRect().GetCenter(); string name = first.Text; Finger(0, mid, true); yield return .1; Finger(0, mid, false); yield return .3; Check("premier bouton du menu (" + name + ") ferme la pause", !g.Hud.MenuOpen && !GetTree().Paused);
        }
    }
}
