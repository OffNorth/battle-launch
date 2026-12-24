using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using MarlowBay.Core;

/// <summary>Tests de la logique, sans Unity : dotnet run --project Tools/CoreTests</summary>
static class Program
{
    static int failed, passed;
    static void Test(string name, Action a) { try { a(); passed++; Console.WriteLine("ok    " + name); } catch (Exception e) { failed++; Console.WriteLine("ECHEC " + name + " : " + e.Message); } }
    static void Is(bool c, string m) { if (!c) throw new Exception(m); }

    static bool Inside(Lot l, P2 p) => !l.Open && Math.Abs(p.X - l.Center.X) < l.W / 2 && Math.Abs(p.Z - l.Center.Z) < l.D / 2;
    static P2? Blocked(City c, List<P2> pts)
    {
        var f = new RouteFollower(pts);
        while (!f.Done) { f.Advance(2f); foreach (var l in c.Lots) if (Inside(l, f.Pos)) return f.Pos; }
        return null;
    }

    static int Main()
    {
        var city = new City();
        Test("ville déterministe", () => { var o = new City(); Is(o.Lots.Count == city.Lots.Count && o.Lots.Zip(city.Lots).All(t => t.First.Kind == t.Second.Kind && t.First.H == t.Second.H), "différente"); });
        Test("tous les types de lieux existent", () => { foreach (LotKind k in Enum.GetValues(typeof(LotKind))) Is(city.Lots.Any(l => l.Kind == k), "manque " + k); });
        Test("bâtiments dans leur bloc et sans chevauchement", () =>
        {
            foreach (var b in city.Blocks) foreach (var l in b.Lots)
            {
                if (l.Kind == LotKind.Beach) continue;
                Is(Math.Abs(l.Center.X - b.Center.X) + l.W / 2 < 50 - 7 && Math.Abs(l.Center.Z - b.Center.Z) + l.D / 2 < 50 - 7, "déborde : " + l.Name);
                foreach (var m in b.Lots) if (m != l) Is(Math.Abs(l.Center.X - m.Center.X) >= (l.W + m.W) / 2 || Math.Abs(l.Center.Z - m.Center.Z) >= (l.D + m.D) / 2, l.Name + " touche " + m.Name);
            }
        });
        Test("trajets à pied : arrivent, sans traverser un bâtiment", () =>
        {
            var r = new Rng(3);
            for (int i = 0; i < 1500; i++) { var a = r.Pick(city.Lots); var b = r.Pick(city.Lots); if (a == b) continue; var w = Routes.Walk(a, b); Is(P2.Distance(w[^1], b.Door) < .1f, "mauvaise arrivée"); var h = Blocked(city, w); Is(h == null, $"{a.Name}->{b.Name} dans un mur en {h}"); }
        });
        Test("trajets en voiture : sur la chaussée, à droite", () =>
        {
            var r = new Rng(4);
            for (int i = 0; i < 1500; i++)
            {
                var a = r.Pick(city.Lots); var b = r.Pick(city.Lots); if (a == b) continue;
                var f = new RouteFollower(Routes.Drive(a.Curb, b.Curb));
                while (!f.Done)
                {
                    bool ns = Math.Abs(f.Dir.Z) > .5f; float c = ns ? f.Pos.X : f.Pos.Z, off = c - (float)Math.Round(c / 100) * 100;
                    Is(Math.Abs(off) < 5.01f, "hors route " + f.Pos);
                    float want = ns ? Math.Sign(f.Dir.Z) * City.Lane : -Math.Sign(f.Dir.X) * City.Lane;
                    if (f.ToNext > 6) Is(Math.Abs(off - want) < .1f, $"mauvaise voie {f.Pos} dir {f.Dir}");
                    f.Advance(3);
                }
            }
        });
        Test("feux jamais verts dans les deux sens", () => { for (int i = 0; i <= City.BlocksX; i++) for (int j = 0; j <= City.BlocksZ; j++) for (double t = 0; t < 60; t += .5) Is(!(Routes.IsGreen(i, j, true, t) && Routes.IsGreen(i, j, false, t)), "conflit"); });
        Test("feux : chaque sens finit par passer", () => { for (int i = 0; i < 12; i++) foreach (var ns in new[] { true, false }) Is(Enumerable.Range(0, 28).Any(t => Routes.IsGreen(i, 3, ns, t)), "bloqué"); });

        Test("société : quatre jours de vie autonome", () =>
        {
            var s = new Society(city, Society.Size, 11); var clock = new GameClock { Hour = 6 }; s.Start(clock.Total); var sw = System.Diagnostics.Stopwatch.StartNew();
            var acts = new Dictionary<string, int>(); int maxWalk = 0, maxDrive = 0, maxOut = 0, noon = 0, home = 0, nn = 0, hn = 0; string sample = ""; int longPlans = 0; double worst = 0; int steps = 4 * 24 * 90;
            for (int f = 0; f < steps; f++)
            {
                clock.Advance(1f / 90f); s.Raining = f / 700 % 5 == 4; double t0 = sw.Elapsed.TotalMilliseconds; s.Tick(clock.Total, 480); worst = Math.Max(worst, sw.Elapsed.TotalMilliseconds - t0);
                if (f % 9 != 0) continue; foreach (var p in s.People) { if (p.Doing != null) acts[p.Doing.Id] = acts.GetValueOrDefault(p.Doing.Id) + 1; Is(!float.IsNaN(p.Position.X) && !float.IsNaN(p.Money), "NaN"); if (p.Plan.Count > 2) longPlans++; if (sample == "" && p.Plan.Count > 2 && f > 900) sample = p.Name + " : " + p.Thought(); }
                maxWalk = Math.Max(maxWalk, s.People.Count(p => p.Travelling && !p.Driving)); maxDrive = Math.Max(maxDrive, s.People.Count(p => p.Driving)); maxOut = Math.Max(maxOut, s.People.Count(p => p.Outside));
                if (Math.Abs(clock.Hour - 12) < .06) { nn++; noon += s.People.Count(p => p.Now == Activity.Work); } if (Math.Abs(clock.Hour - 3) < .06) { hn++; home += s.People.Count(p => p.Now == Activity.Sleep); }
            }
            Console.WriteLine("      " + string.Join(", ", acts.OrderByDescending(k => k.Value).Select(k => k.Key + " " + k.Value)));
            Console.WriteLine($"      à pied max {maxWalk}, voiture max {maxDrive}, dehors max {maxOut}, travail à midi {noon / Math.Max(1, nn)}, endormis à 3 h {home / Math.Max(1, hn)}; plans {s.Plans}, échecs {s.Failures}, plans longs vus {longPlans}");
            Console.WriteLine($"      livraisons {s.Deliveries}, vols {s.Thefts}, arrestations {s.Arrests}, nouveaux couples {s.Couples}, rayons vides {s.Venues.Values.Count(v => v.Sells && v.Stock < 1)}/{s.Venues.Values.Count(v => v.Sells)}, argent médian {s.People.Select(p => p.Money).OrderBy(x => x).ElementAt(1000):0}");
            Console.WriteLine($"      {sw.Elapsed.TotalMilliseconds * 1000 / (steps * 480.0):0.00} µs par habitant mis à jour, pire tour {worst:0.0} ms pour 480"); Console.WriteLine("      " + sample); foreach (var d in s.People[7].Diary) Console.WriteLine("        " + d);
            foreach (var a in Act.All) Is(acts.ContainsKey(a.Id), "acte jamais choisi : " + a.Id);
            Is(noon / nn > 560, "trop peu au travail"); Is(home / hn > 1100, "trop peu endormis"); Is(s.Deliveries > 50 && s.Thefts > 2 && s.Arrests > 0 && s.Couples > 0, "monde figé"); Is(maxDrive > 10 && maxWalk > 25 && maxOut > 30, "ville vide"); Is(s.Venues.Values.Count(v => v.Sells && v.Stock < 1) < s.Venues.Values.Count(v => v.Sells) / 4, "pénurie générale"); Is(s.People.Count(p => p.Money < 20) < 600, "misère générale");
            Is(s.People.All(p => p.Memories.Count <= Citizen.MaxMemories && p.Heard.Count <= Citizen.MaxHeard && p.Diary.Count <= Citizen.MaxDiary), "mémoire non bornée"); Is(s.Failures < s.Plans / 3, "trop de plans ratés");
        });
        Test("IA : enchaîne plusieurs actes pour un but", () =>
        {
            var s = new Society(city, 60, 5); s.Start(34); s.Tick(34, 0); var p = s.People[0]; var q = s.People[1]; p.Partner = 1; q.Partner = 0; q.Route = null; q.At = q.Home; q.Now = Activity.Relax; p.Route = null; p.At = p.Home; p.Money = 100; p.Pantry = 0;
            var plan = new List<(Act, Lot)>(); Is(new Planner().Find(p, s, Fact.Cash, Fact.Fed, plan), "pas de repas"); Is(new Planner().Find(p, s, Fact.None, Fact.Fed, plan) && plan.Count >= 2, "sans argent, il faut d'abord en gagner : " + plan.Count); Console.WriteLine("      sans argent ni nourriture : " + string.Join(" > ", plan.Select(x => Citizen.Text(x.Item1.Plan, x.Item2))));
        });
        Test("IA : deux personnes, même heure, choix différents", () => { var s = new Society(city, 600, 11); s.Start(41); Is(s.People.Select(p => p.Want).Distinct().Count() >= 7, "tous pareils"); Is(s.People.Where(p => p.Doing != null).Select(p => p.Doing.Id).Distinct().Count() >= 12, "actes trop semblables"); });
        Test("IA : apprend à éviter un mauvais lieu", () =>
        {
            var s = new Society(city, 40, 9); s.Start(36); var p = s.People[0]; p.Route = null; p.At = p.Home; int Pick(Lot l) { int n = 0; for (int i = 0; i < 40; i++) if (s.Resolve(p, Place.Restaurant) == l) n++; return n; }
            var fav = Enumerable.Range(0, 40).Select(_ => s.Resolve(p, Place.Restaurant)).GroupBy(x => x).OrderByDescending(g => g.Count()).First().Key; int before = Pick(fav); for (int i = 0; i < 8; i++) p.Learn(fav, -1); int after = Pick(fav); Is(after < before / 2 + 1 && before > after, $"{before} puis {after}");
        });
        Test("IA : une rumeur sur le joueur voyage jusqu'à des absents", () =>
        {
            var s = new Society(city, 200, 4); var c = new GameClock { Hour = 9 }; s.Start(c.Total); var w = s.People[0]; s.Tick(c.Total, 0); var n = s.Publish(Citizen.PlayerId, -.6f, "The courier ran someone over.", w.Position); w.Heard.Add(n);
            for (int f = 0; f < 2 * 24 * 90; f++) { c.Advance(1f / 90f); s.Tick(c.Total, 200); } int know = s.People.Count(p => p.Id != 0 && p.OpinionOf(Citizen.PlayerId) < 0); Console.WriteLine($"      au courant deux jours plus tard : {know} personnes, sans l'avoir vu"); Is(know >= 5, "ne circule pas : " + know);
        });
        Test("société : la vie sauvegardée est reprise", () => { var a = new Society(city, 80, 3); a.Start(10); a.People[4].Money = 777; a.People[4].HasCar = true; a.People[4].Remember(MemoryKind.Helped, -1, 10); var b = new Society(city, 80, 3); b.Import(a.Export()); Is(b.People[4].Money == 777 && b.People[4].HasCar && b.People[4].OpinionOf(-1) > .2f, "perdu"); var bad = a.Export(); bad[3].Home = 99999; new Society(city, 80, 3).Import(bad); });
        Test("services : demandés pour une vraie raison, avec de vraies suites", () =>
        {
            var s = new Society(city, 600, 11); var c = new GameClock { Hour = 9 }; s.Start(c.Total); var seen = new Dictionary<FavorKind, int>(); var r = new Rng(3);
            for (int f = 0; f < 2 * 24 * 90; f++)
            {
                c.Advance(1f / 90f); s.Tick(c.Total, 480); if (f % 12 != 0) continue; var v = s.FindFavor(new P2(r.Range(200f, 1500f), r.Range(100f, 1300f)), false); if (v == null) continue; seen[v.Kind] = seen.GetValueOrDefault(v.Kind) + 1; Is(v.Who.Hold == 1 && v.Job.Steps.Count > 0 && v.Job.Reward > 0 && !v.Job.Brief.Contains("{0}"), "service invalide"); if (seen[v.Kind] == 1) Console.WriteLine("      " + v.Job.Brief);
                bool win = f % 24 == 0; float stock = v.To != null ? s.Venues[v.To.Id].Stock : 0; s.Settle(v, win); Is(v.Who.Hold == 0, "reste figé"); if (win) Is(v.Who.OpinionOf(-1) > 0 || v.Kind == FavorKind.Ride, "ingrat"); if (win && v.Kind == FavorKind.Ride) Is(!v.Who.Travelling || v.Who.Route != null, "transport"); if (win && v.Kind == FavorKind.Stock) Is(s.Venues[v.To.Id].Stock > stock, "rayon"); if (win && v.Kind == FavorKind.Thief) Is(v.Case.Closed, "affaire");
            }
            Console.WriteLine("      " + string.Join(", ", seen.Select(k => k.Key + " " + k.Value))); Is(seen.Count >= 3, "services trop semblables");
        });
        Test("commerces à vendre et lieux des missions existent", () => { foreach (var p in Catalog.Properties) Is(city.Lots.Any(l => l.Kind == p.Kind && l.District == p.District), p.Id); });
        Test("relief : ville plate, collines, rivière, sans marche", () =>
        {
            Is(City.GroundHeight(new P2(550, 350)) == 0, "ville"); Is(City.GroundHeight(new P2(-430, 900)) > 45, "sommet"); Is(City.GroundHeight(new P2(550, 650)) < -3, "rivière"); float jump = 0; for (float x = -790; x < 0; x += 3) for (float z = -150; z < 1500; z += 7) jump = Math.Max(jump, Math.Abs(City.GroundHeight(new P2(x, z)) - City.GroundHeight(new P2(x + 1, z)))); Is(jump < .9f, "falaise " + jump);
        });
        Test("souvenirs : un coup n'est pas oublié derrière des bonjours", () =>
        {
            var p = new Society(city, 12, 2).People[0]; p.Remember(MemoryKind.Hurt, Citizen.PlayerId, 0);
            for (int i = 1; i < 30; i++) p.Remember(MemoryKind.ChattedWith, 1, i * .1f);
            Is(p.OpinionOf(Citizen.PlayerId) < -.5f && p.Strongest(Citizen.PlayerId, 3).Kind == MemoryKind.Hurt, "oublié");
        });

        Test("police : crime vu, poursuite, fuite, fin", () =>
        {
            var l = new LawSystem(); l.Report(Crime.HitPedestrian, new P2(0, 0), true, 0, 4); Is(l.State == LawState.Pursuit && l.Heat >= 1, "pas de poursuite");
            l.Tick(.1f, new P2(300, 0), false, 300, 20, 4); Is(l.State == LawState.Searching, "pas de recherche");
            for (int i = 0; i < 600 && l.State != LawState.Clear; i++) l.Tick(.1f, new P2(300, 0), false, 300, 20, 4); Is(l.Heat == 0 && l.State == LawState.Clear, "jamais fini");
        });
        Test("police : enquête sans témoin, reconnu au retour", () =>
        {
            var l = new LawSystem(); l.Report(Crime.CarTheft, new P2(0, 0), false, 0, 9); Is(l.State == LawState.Investigating && l.Heat == 0, "état");
            l.Tick(1, new P2(10, 0), true, 30, 5, 3); Is(l.State == LawState.Investigating, "autre véhicule reconnu à tort"); l.Tick(1, new P2(10, 0), true, 30, 5, 9); Is(l.State == LawState.Pursuit, "non reconnu");
        });
        Test("police : arrestation à l'arrêt", () => { var l = new LawSystem(); l.Report(Crime.CarTheft, default, true, 0, 1); bool a = false; for (int i = 0; i < 40 && !a; i++) a = l.Tick(.1f, default, true, 2, 0, -1); Is(a && l.State == LawState.Clear, "pas arrêté"); });

        Test("économie : achats tout ou rien", () =>
        {
            var e = new Economy(new SaveData { Money = 5000 }); Is(!e.BuyVehicle("vesper", 0) && e.S.Money == 5000, "débit à tort"); Is(e.BuyVehicle("minnow", 0) && e.S.Money == 500, "achat");
            Is(!e.BuyVehicle("warden", 0), "voiture de police en vente"); e.Earn(100000, ""); Is(e.BuyProperty("diner") && !e.BuyProperty("diner"), "double achat"); Is(e.CollectIncome(2) == 3800, "revenu"); Is(e.Fine(10_000_000, "") > 0 && e.S.Money == 0, "solde négatif");
        });
        Test("sauvegarde : aller-retour et réparation", () =>
        {
            var o = new JsonSerializerOptions { IncludeFields = true, NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals };
            var s = new SaveData { Money = 77 }; s.Vehicles.Add(new OwnedVehicle { Id = "wasp", Engine = 2 }); var t = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(s, o), o); Is(t.Sanitize() && t.Money == 77 && t.Vehicles[0].Engine == 2, "perte");
            var bad = new SaveData { Money = -5, X = float.NaN, Outfits = null, Vehicles = null, Outfit = "zzz", Hour = 99 }; bad.Properties.Add("nope"); Is(bad.Sanitize() && bad.Money == 0 && bad.X == 356 && bad.Outfit == "courier" && bad.Properties.Count == 0 && bad.Hour < 24, "non réparé"); Is(!new SaveData { Version = 99 }.Sanitize(), "version inconnue acceptée");
        });

        Test("missions : toutes terminables", () =>
        {
            var all = Story.Build(city); Is(all.Select(m => m.Id).Distinct().Count() == all.Count, "id en double");
            foreach (var m in all)
            {
                Is(m.Requires == null || all.Any(x => x.Id == m.Requires), "prérequis"); var r = new MissionRunner(); r.Begin(m); var ev = MissionEvent.None;
                for (int i = 0; i < 60 && ev != MissionEvent.Completed; i++)
                {
                    bool foot = r.Step.Kind == StepKind.GoIn || r.Step.Kind == StepKind.Talk; r.TalkRequested = true;
                    ev = r.Tick(.01f, new PlayerState { Pos = r.Target ?? default, InVehicle = !foot, Class = r.Step.Needs ?? VehicleClass.Compact, VehicleHealth = 100 }); Is(ev != MissionEvent.Failed, m.Id + " échoue : " + r.FailReason);
                }
                Is(ev == MissionEvent.Completed, m.Id + " ne finit pas");
            }
        });
        Test("IA : blessé en chemin, il change de projet", () =>
        {
            var s = new Society(city, 300, 21); s.Start(36); int moving = 0, heal = 0;
            foreach (var p in s.People) { if (!p.Travelling || p.Job == Job.Officer) continue; moving++; var from = p.Position; s.Hurt(p, .6f, "Got hit by a car"); if (p.Want == Want.Heal && p.Doing != null) heal++; Is(P2.Distance(from, p.Position) < 30, "téléporté de " + P2.Distance(from, p.Position)); }
            Is(moving > 10 && heal > moving * .8f, $"{heal} soignés sur {moving}");
        });
        Test("missions : temps réalistes", () =>
        {
            foreach (var m in Story.Build(city))
            {
                var pos = m.Start;
                foreach (var s in m.Steps)
                {
                    float d = 0; foreach (var g in s.Kind == StepKind.Race ? s.Gates : s.Kind == StepKind.LoseHeat ? new P2[0] : new[] { s.At }) { d += Math.Abs(g.X - pos.X) + Math.Abs(g.Z - pos.Z); pos = g; }
                    if (s.TimeLimit > 0) { float v = d / s.TimeLimit; Console.WriteLine($"      {m.Id} : {d:0} m en {s.TimeLimit:0} s, soit {v * 3.6f:0} km/h de moyenne"); Is(v < 21f, m.Id + " impossible"); }
                }
            }
        });
        Test("missions : échec au temps et cargaison détruite", () =>
        {
            var m = Story.Build(city).First(x => x.Id == "s1"); var r = new MissionRunner(); r.Begin(m); Is(r.Tick(.1f, new PlayerState { InVehicle = true, VehicleHealth = 10 }) == MissionEvent.Failed, "cargaison"); r.Begin(m); Is(r.Tick(9999, new PlayerState()) == MissionEvent.Failed, "temps");
        });
        Test("événements aléatoires valides", () => { var r = new Rng(8); for (int i = 0; i < 300; i++) { var e = Story.RandomEvent(city, new P2(r.Range(0f, 1600f), r.Range(0f, 1400f)), r, i); Is(e == null || e.Steps[0].TimeLimit > 30, "invalide"); } });
        Test("marqueurs accessibles", () => { foreach (var p in city.TideMarkers) Is(City.OnLand(p) && !city.Lots.Any(l => Inside(l, p)), "inaccessible " + p); });

        Console.WriteLine($"\n{passed} réussis, {failed} en échec"); return failed == 0 ? 0 : 1;
    }
}
