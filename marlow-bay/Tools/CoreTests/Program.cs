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

    static bool Inside(Lot l, P2 p) => l.Kind != LotKind.Park && Math.Abs(p.X - l.Center.X) < l.W / 2 && Math.Abs(p.Z - l.Center.Z) < l.D / 2;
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
        Test("feux jamais verts dans les deux sens", () => { for (int i = 0; i < 12; i++) for (int j = 0; j < 11; j++) for (double t = 0; t < 60; t += .5) Is(!(Routes.IsGreen(i, j, true, t) && Routes.IsGreen(i, j, false, t)), "conflit"); });
        Test("feux : chaque sens finit par passer", () => { for (int i = 0; i < 12; i++) foreach (var ns in new[] { true, false }) Is(Enumerable.Range(0, 28).Any(t => Routes.IsGreen(i, 3, ns, t)), "bloqué"); });

        Test("société : cinq jours de vie autonome", () =>
        {
            var s = new Society(city, 300, 11); var clock = new GameClock { Hour = 6 }; s.Start(clock.Total);
            var seen = new Dictionary<Activity, int>(); int maxWalk = 0, maxDrive = 0; double noonWork = 0, nightHome = 0; int noonN = 0, nightN = 0;
            for (int f = 0; f < 5 * 24 * 60; f++)
            {
                clock.Advance(1f / 60f); s.Tick(clock.Total, 300);
                foreach (var p in s.People) { seen[p.Now] = seen.GetValueOrDefault(p.Now) + 1; Is(!float.IsNaN(p.Position.X), "NaN"); }
                maxWalk = Math.Max(maxWalk, s.People.Count(p => p.Travelling && !p.Driving)); maxDrive = Math.Max(maxDrive, s.People.Count(p => p.Driving));
                if (Math.Abs(clock.Hour - 12) < .02) { noonN++; noonWork += s.People.Count(p => p.Now == Activity.Work); }
                if (Math.Abs(clock.Hour - 4) < .02) { nightN++; nightHome += s.People.Count(p => !p.Travelling && p.At == p.Home); }
            }
            foreach (Activity a in Enum.GetValues(typeof(Activity))) Is(seen.ContainsKey(a), "jamais " + a);
            Console.WriteLine($"      max à pied {maxWalk}, max en voiture {maxDrive}, au travail à midi {noonWork / noonN:0}, chez soi à 4 h {nightHome / nightN:0}, souvenirs {s.People.Sum(p => p.Memories.Count)}");
            Is(noonWork / noonN > 120, "trop peu au travail"); Is(nightHome / nightN > 150, "trop peu chez eux la nuit");
            Is(s.People.All(p => p.Memories.Count <= Citizen.MaxMemories), "mémoire non bornée"); Is(maxDrive > 5 && maxWalk > 10, "ville vide");
        });
        Test("souvenirs : un coup n'est pas oublié derrière des bonjours", () =>
        {
            var p = new Society(city, 5, 2).People[0]; p.Remember(MemoryKind.Hurt, Citizen.PlayerId, 0);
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
        Test("événements aléatoires valides", () => { var r = new Rng(8); for (int i = 0; i < 300; i++) { var e = Story.RandomEvent(city, new P2(r.Range(0f, 1100f), r.Range(0f, 1000f)), r, i); Is(e == null || e.Steps[0].TimeLimit > 30, "invalide"); } });
        Test("marqueurs accessibles", () => { foreach (var p in city.TideMarkers) Is(City.OnLand(p) && !city.Lots.Any(l => Inside(l, p)), "inaccessible " + p); });

        Console.WriteLine($"\n{passed} réussis, {failed} en échec"); return failed == 0 ? 0 : 1;
    }
}
