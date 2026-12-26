using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using MarlowBay.Core;

/// <summary>Tests de la logique, sans Unity : dotnet run --project Tools/CoreTests</summary>
static class Program
{
    static int failed, passed;
    static string only; static void Test(string name, Action a) { if (only != null && !name.Contains(only)) return; try { a(); passed++; Console.WriteLine("ok    " + name); } catch (Exception e) { failed++; Console.WriteLine("ECHEC " + name + " : " + e.Message); } }
    static void Is(bool c, string m) { if (!c) throw new Exception(m); }

    static bool Inside(Lot l, P2 p) => !l.Open && l.Contains(p, -.02f);
    static bool Inside(City c, P2 p) { var b = c.BlockAt(p); for (int j = b.J - 1; j <= b.J + 1; j++) for (int i = b.I - 1; i <= b.I + 1; i++) if (i >= 0 && j >= 0 && i < City.BlocksX && j < City.BlocksZ) foreach (var l in c.Blocks[i + j * City.BlocksX].Lots) if (Inside(l, p)) return true; return false; }
    static bool Touch(Lot a, Lot b) { foreach (var (p, q) in new[] { (a, b), (b, a) }) for (int i = 0; i <= 8; i++) for (int j = 0; j <= 8; j++) if ((i % 8 == 0 || j % 8 == 0) && q.Contains(p.At(p.W * (i / 8f - .5f), p.D * (j / 8f - .5f)))) return true; return false; }
    /// <summary>Durée d'un trajet conduit normalement, sans arrêt.</summary>
    static float Seconds(RouteFollower f) { float t = 0; while (!f.Done) { float v = Math.Max(2, f.Cap); f.Advance(v * .1f); t += .1f; } return t; }

    static int Main(string[] args)
    { foreach (var a in args) if (a.StartsWith("--only=")) only = a[7..];
        if (args.Length > 1 && args[0] == "load") return Load.Run(args[1], args.Length > 2 ? int.Parse(args[2]) : 8).Result;
        if (Array.IndexOf(args, "net") >= 0) { NetTests.All(Test); Console.WriteLine($"\n{passed} réussis, {failed} en échec"); return failed == 0 ? 0 : 1; }
        var city = new City();
        Test("football : des matchs vivants, équilibrés, sans joueur ni ballon hors du terrain, et un tir humain qui marque", () =>
        {
            int goals = 0, east = 0, west = 0, shots = 0, dull = 0; for (int n = 0; n < 40; n++) { var f = new Football(n * 7 + 1); float still = 0; for (int s = 0; s < 60 * 400 && f.On != Football.Phase.Over; s++) { var was = f.Ball; f.Tick(1 / 60f); if (f.On == Football.Phase.Play && P2.Distance(was, f.Ball) < 1e-4f) still += 1 / 60f; Is(float.IsFinite(f.Ball.X + f.Ball.Z + f.High), "NaN"); Is(Math.Abs(f.Ball.Z) <= Football.HalfW && Math.Abs(f.Ball.X) < Football.HalfL + 2, $"ballon {f.Ball}"); foreach (var m in f.Men) Is(Math.Abs(m.At.X) <= Football.HalfL && Math.Abs(m.At.Z) <= Football.HalfW, "joueur dehors"); } Is(f.On == Football.Phase.Over, $"match {n} sans fin {f.On}"); Is(still < 25, $"ballon arrêté {still:0} s"); goals += f.Score[0] + f.Score[1]; east += f.Score[0]; west += f.Score[1]; shots += f.Shots; if (f.Score[0] + f.Score[1] == 0) dull++; }
            Console.WriteLine($"      {goals / 40f:0.0} buts et {shots / 40f:0.0} tirs par match, est {east}, ouest {west}, {dull} sans but"); Is(goals is > 60 and < 360, $"{goals} buts"); Is(Math.Abs(east - west) < goals * .35f, $"{east} contre {west}"); Is(dull < 12, $"{dull} matchs sans but");
            int hits = 0; for (int n = 0; n < 40; n++) { var f = new Football(n) { HumanTeam = 0 }; for (int s = 0; s < 900 && f.On != Football.Phase.Play; s++) f.Tick(1 / 60f, new P2(28, 6), 90); f.Ball = new P2(28.6f, 6); f.Drift = default; foreach (var m in f.Men) if (m.Team == 1) m.At = new P2(m.Role == 0 ? 39 : -10, 0); f.Tick(1 / 60f, new P2(28, 6), 90); if (!f.Shoot(new P2(40, -2.8f) - f.Ball, .8f)) continue; for (int s = 0; s < 120 && f.On == Football.Phase.Play; s++) f.Tick(1 / 60f, new P2(28, 6), 90); if (f.HumanGoals == 1) hits++; } Is(hits is > 8 and < 40, $"{hits} buts humains sur 40"); Console.WriteLine($"      {hits}/40 tirs humains");
        });
        Test("pêche : lutte gagnable, espèces selon l'eau et l'heure, glacière et coffres valides", () =>
        {
            var r = new Rng(5); int won = 0, brute = 0, lazy = 0; for (int i = 0; i < 300; i++) { int k = i % Angling.All.Length; float kg = Angling.Weigh(r, k); Is(kg >= Angling.All[k].Min - .06f && kg <= Angling.All[k].Max + .06f, "poids"); Angling.Fight Play(Func<Angling.Fight, bool> how) { var f = new Angling.Fight(k, kg, 13, r); for (int s = 0; s < 60 * 240 && !f.Won && !f.Lost; s++) f.Tick(1 / 60f, how(f)); return f; } if (Play(f => f.Tension < (f.Runs ? .45f : .8f)).Won) won++; if (Play(f => true).Won) brute++; if (Play(f => false).Won) lazy++; }
            Is(won > 285, $"soigneux : {won}/300"); Is(brute < 90, $"en force : {brute}/300"); Is(lazy == 0, $"sans rien faire : {lazy}"); int day = 0, night = 0; for (int i = 0; i < 600; i++) { int d = Angling.Pick(r, Angling.Water.Bay, 12), n = Angling.Pick(r, Angling.Water.Bay, 23), l = Angling.Pick(r, Angling.Water.Lake, 12); Is(Angling.All[d].In == Angling.Water.Bay && Angling.All[l].In == Angling.Water.Lake, "eau"); if (Angling.All[d].Night) day++; if (Angling.All[n].Night) night++; } Is(night > day * 5, $"nuit {night} jour {day}");
            var sp = Sunken.Spots; Is(sp.Length == Sunken.Count, $"{sp.Length} coffres"); foreach (var p in sp) Is(Sunken.Depth(p) > 4, $"coffre à sec {p}"); var sv = new SaveData(); sv.Sanitize(); Is(sv.FishLog.Count == Angling.All.Length && Angling.Keep(sv, 0, 1) && !Angling.Keep(sv, 0, .5f) && Angling.Value(sv) == 34 + 17, "glacière"); sv.Cooler.Add(99); sv.Cooler.Add(5); sv.FishLog[2] = 1e9f; sv.Chests.AddRange(new[] { 3, 3, 77 }); sv.Chart = 4; sv.Sanitize(); Is(sv.Cooler.Count == 0 && sv.FishLog[2] == 0 && sv.Chests.Count == 1 && sv.Chart == 0, "fichier abîmé"); while (Sunken.Reveal(sv, City.Start) is var c && c >= 0) sv.Chests.Add(c); Is(sv.Chests.Count == Sunken.Count && sv.Chart == 0, "cartes");
        });
        Test("armée : grades, campements à l'écart, arme prêtée rendue", () => { var c = city; var s = new SaveData(); Is(Service.Rank(s) == -1, "civil"); s.Enlisted = true; Is(Service.Rank(s) == 0 && Service.Gain(s, 95) == 2 && Self.Owns(s.Wardrobe, Trait.Wear, 13) && Service.Gain(s, 1) == -1, "promotion"); var jet = Catalog.Vehicle("vandal"); Is(!Service.Cleared(s, jet), "avion trop tôt"); s.Service = 540; Is(Service.Cleared(s, jet) && !Service.Cleared(s, Catalog.Vehicle("kestrel")), "droits"); for (int i = 0; i < 40; i++) { var p = Service.Camp(c, i); Map.Nearest(p, out _, out float off); Is(City.OnLand(p) && Math.Abs(off) > 40, $"campement {i} en {p}"); } Arsenal.Give(s, "rifle"); s.Loan = "rifle"; Service.Return(s); Is(s.Weapons.Count == 0 && s.Loan == "", "arme gardée"); });
        Test("invasion : rare, et jamais les deux premiers soirs", () => { Is(!Invaders.Tonight(1) && !Invaders.Tonight(2) && Invaders.Tonight(3), "premier soir"); int n = 0, gap = 0, worst = 0; for (int d = 4; d < 1204; d++) if (Invaders.Tonight(d)) { n++; gap = 0; } else worst = Math.Max(worst, ++gap); Is(n is > 150 and < 260 && worst < 60, $"{n} soirs sur 1200, attente {worst}"); Is(!Array.Exists(Arsenal.All, w => w.Id == "plasma"), "arme en vente"); });
        Test("saisons : la neige vient, descend et repart sans saut", () => { float was = Seasons.LineAt(0); for (float p = 0; p < 4; p += .01f) { float l = Seasons.LineAt(p); Is(Math.Abs(l - was) < 4, $"saut de {l - was} m à {p}"); was = l; } Is(Math.Abs(Seasons.LineAt(3.999f) - Seasons.LineAt(0)) < 1, "année qui ne se referme pas"); Is(Seasons.LineAt(.5f) > 120 && Seasons.LineAt(2.5f) is > 24 and < 40, "altitudes"); Is(Seasons.PhaseAt(0) == 0 && Math.Abs(Seasons.PhaseAt(24 * 7.5f) - 2.5f) < .01f && Math.Abs(Seasons.PhaseAt(24 * 12) - 0) < .01f, "calendrier"); Seasons.Share(2.5f); Seasons.Tick(0); Is(Seasons.Cover(60) == 1 && Seasons.Cover(300) == 0 && Seasons.Grip(60, .72f, .56f) == .56f && Seasons.Grip(5, .72f, .56f) == .72f, "adhérence"); Seasons.Share(null); Seasons.Tick(0); Is(Seasons.Cover(100) == 0, "été"); });
        Test("ville déterministe", () => { var o = new City(); Is(o.Lots.Count == city.Lots.Count && o.Lots.Zip(city.Lots).All(t => t.First.Kind == t.Second.Kind && t.First.H == t.Second.H), "différente"); });
        Test("faim, forme et menus", () => {
            var s = new SaveData(); Needs.Tick(s, 10, 0); Is(s.Food > 40 && s.Food < 50 && s.Rest > 45, $"{s.Food} {s.Rest}"); foreach (LotKind k in Enum.GetValues(typeof(LotKind))) for (int st = 0; st < 3; st++) foreach (var d in Menus.For(k, st)) Is(d.Price > 0 && d.Food >= 0 && d.Food <= 100 && d.Name != "", d.Id);
            Needs.Take(s, Menus.For(LotKind.Cafe, 0)[5], 1); Is(s.Food > 80, "pas nourri"); Needs.Tick(s, 1000, 1); Is(s.Food == 0 && s.Rest == 0 && Needs.Heal(s) == 0 && Needs.Breath(s) > .5f, "limites"); Needs.Sleep(s, 8); Is(s.Rest == 100, "sommeil"); s.Food = float.NaN; Needs.Sanitize(s); Is(s.Food == 60, "abîmé"); });
        Test("jeux du casino : règles et part rendue", () => {
            var shoe = new Shoe(new Rng(5), 6); var bj = new Blackjack(shoe); double put = 0, got = 0; for (int i = 0; i < 60000; i++) { bj.Deal(10); while (bj.State == Hand.Playing) { int me = Blackjack.Points(bj.Mine), up = Math.Min(10, Card.Rank(bj.House[0]) + 2); if (Card.Rank(bj.House[0]) == 12) up = 11; if (me < 12 || me < 17 && up >= 7) bj.Hit(); else bj.Stand(); } put += 10; got += bj.Paid; } Is(got / put > .93 && got / put < 1.0, "blackjack " + got / put);
            var ba = new Baccarat(shoe); foreach (Baccarat.On on in Enum.GetValues(typeof(Baccarat.On))) { put = got = 0; for (int i = 0; i < 60000; i++) { ba.Play(on, 100); put += 100; got += ba.Paid; Is(ba.P.Count <= 3 && ba.B.Count <= 3, "tirage"); } Is(got / put > .80 && got / put < 1.01, "baccara " + on + " " + got / put); }
            foreach (Roulette.Bet b in Enum.GetValues(typeof(Roulette.Bet))) { int t = 0; for (int n = 0; n <= 36; n++) t += Roulette.Pay(b, 7, 1, n); Is(t == 36, "roulette " + b + " " + t); } Is(Roulette.Wheel.Distinct().Count() == 37, "cylindre");
            double r = Slots.Return(); Is(r > .88 && r < .97, "machines " + r);
            long F(params int[] h) => Holdem.Five(h); Is(Holdem.Class(F(12, 11, 10, 9, 8)) == 8 && Holdem.Class(F(0, 13, 26, 39, 5)) == 7 && Holdem.Class(F(0, 13, 26, 5, 18)) == 6 && Holdem.Class(F(1, 3, 5, 7, 11)) == 5 && Holdem.Class(F(12, 13, 27, 41, 3)) == 4 && F(12, 13, 27, 41, 3) < F(0, 14, 28, 42, 4) && F(0, 13, 26, 5, 18) > F(1, 3, 5, 7, 11), "mains de poker");
            var he = new Holdem(new Shoe(new Rng(9), 1)); put = got = 0; for (int i = 0; i < 6000; i++) { he.Deal(10); put += 10; if (Holdem.Class(Holdem.Best(he.Mine, he.Board)) > 0 || he.Mine.Max(Card.Rank) >= 8) { put += 20; he.Call(); } else he.Fold(); got += he.Paid; } Is(got / put > .85 && got / put < 1.06, "poker " + got / put);
            var s = new SaveData { Day = 3 }; Is(DailyWheel.Ready(s), "roue"); DailyWheel.Spin(s, new Rng(1)); Is(!DailyWheel.Ready(s), "roue deux fois"); Console.WriteLine($"      machines {r:0.000}"); });
        Test("tous les types de lieux existent", () => { foreach (LotKind k in Enum.GetValues(typeof(LotKind))) Is(city.Lots.Any(l => l.Kind == k) || city.Terminal.Kind == k, "manque " + k); });
        Test("réseau : aucun défaut, carrefours bien fermés", () =>
        {
            Is(Map.Faults.Count == 0, string.Join(" ; ", Map.Faults)); int kinds = Map.Nodes.Select(n => n.Kind).Distinct().Count(); Is(kinds >= 5, "carrefours trop semblables"); Is(Map.Nodes.Count(n => n.Kind == NodeKind.Round) >= 12, "ronds-points");
            foreach (var n in Map.Nodes) foreach (var m in n.Arms) if (n.Corners.Length > 0) for (float q = -.9f; q <= .91f; q += .3f) for (float e = -.4f; e < .41f; e += .1f) { var p = m.At(m.Trim + e, q * m.R.Half); Is(Map.Look(p, m.R.Bridge(m.Station(m.Trim)) ? 99 : float.NaN).Zone == Zone.Road, $"trou dans la chaussée en {p}"); }
            foreach (var r in Map.Roads) Is(r.Length - r.TrimA - r.TrimB > 9, r.Name + " trop courte");
        });
        Test("réseau : pas de quadrillage", () =>
        {
            var bins = new float[18]; float all = 0, bent = 0; foreach (var r in Map.Roads) for (float x = 0; x + 10 < r.Length; x += 10) { var d = r.Dir(x); double g = Math.Atan2(d.Z, d.X) * 180 / Math.PI; bins[(int)(((g % 90) + 90) % 90 / 5)] += 10; all += 10; var e = r.Dir(x + 10); if (Math.Abs(d.X * e.Z - d.Z * e.X) > .01f) bent += 10; }
            Console.WriteLine($"      {all / 1000:0} km, direction la plus fréquente {bins.Max() / all:P0} (quadrillage : 100 %), {bent / all:P0} en courbe"); Is(bins.Max() / all < .2f && bent / all > .5f, "trop de rues parallèles");
        });
        Test("réseau : pentes praticables et sol sans marche", () =>
        {
            var max = new Dictionary<RoadClass, float> { [RoadClass.Track] = .14f, [RoadClass.Lane] = .13f, [RoadClass.Street] = .135f, [RoadClass.Avenue] = .115f, [RoadClass.Boulevard] = .1f, [RoadClass.Ramp] = .07f, [RoadClass.Highway] = .045f }; float jump = 0; P2 at = default;
            foreach (var r in Map.Roads)
            {
                float last = float.NaN; for (float x = r.TrimA; x < r.Length - r.TrimB; x += 1) { var p = r.At(x, r.Lane(0)); float y = r.Surface(x, p, Map.Terrain(p)); var k = Map.Look(p, y + .3f); if (r.Class != RoadClass.Ramp && r.Class != RoadClass.Highway) Is(Math.Abs(k.Y - y) < .12f, $"{r.Name} : sol {k.Y:0.00} au lieu de {y:0.00} en {p}"); if (!float.IsNaN(last) && Math.Abs(y - last) > jump) { jump = Math.Abs(y - last); at = p; } last = y; }
                for (float x = r.TrimA; x + 12 < r.Length - r.TrimB; x += 4) { P2 p = r.At(x), q = r.At(x + 12); float g = Math.Abs(r.Surface(x, p, Map.Terrain(p)) - r.Surface(x + 12, q, Map.Terrain(q))) / 12; Is(g < max[r.Class], $"{r.Name} : {g:P0} en {p}"); }
            }
            Console.WriteLine($"      marche la plus haute : {jump * 100:0} cm par mètre en {at}"); Is(jump < .22f, "marche");
        });
        Test("sortie du circuit : on quitte l'autoroute dans les deux sens par une bretelle, jusqu'au Cape Speedway", () =>
        {
            var hw = Map.Motorway; var link = Map.Roads.FindAll(r => r.Fresh && r.Class == RoadClass.Ramp); Is(link.Count == 4, link.Count + " bretelles"); hw.Project(new P2(-62, 130), out float s0, out _); var gate = Map.Speedway.Road;
            foreach (int way in new[] { 1, -1 })
            {
                float s = s0 - way * 700; var from = hw.At(s, way * hw.Lane(1)); var f = Routes.Drive(from, gate, hw.Dir(s) * way, hw.Level(s)); bool ramp = false; float gap = 99; foreach (var p in f.Points) { foreach (var r in link) if (r.Project(p, out _, out _) < 2) ramp = true; gap = Math.Min(gap, P2.Distance(p, gate)); } Is(ramp, "bretelle non prise, sens " + way); Is(gap < 25, "le circuit reste à " + gap); Is(f.Length < 1500, "trajet de " + f.Length);
                var back = Routes.Drive(gate, hw.At(s0 + way * 700, way * hw.Lane(1)), null); bool on = false; foreach (var p in back.Points) foreach (var r in link) if (r.Project(p, out _, out _) < 2) on = true; Is(on, "pas de retour sur l'autoroute, sens " + way);
            }
        });
        Test("glisse : les points montent avec l'angle, s'encaissent, se perdent", () =>
        {
            float Go(float slip, float v, float sec) { var d = new DriftScore(); for (float t = 0; t < sec; t += .02f) d.Step(.02f, v, slip, 99, true); for (float t = 0; t < 2; t += .02f) d.Step(.02f, v, 0, 99, true); return d.Banked; }
            Is(Go(40, 18, 3) > Go(20, 18, 3) && Go(40, 18, 3) > Go(40, 9, 3) && Go(40, 18, 6) > 2.2f * Go(40, 18, 3), "note"); Is(Go(8, 18, 3) == 0 && Go(40, 3, 3) == 0, "points sans glisser");
            var c = new DriftScore(); for (int i = 0; i < 100; i++) c.Step(.02f, 18, 35, 99, true); float one = c.Combo; for (int i = 0; i < 50; i++) c.Step(.02f, 18, -35, 99, true); Is(c.Turns == 1 && c.Combo > one, "transition"); c.Clip(); Is(c.Clips == 1, "corde"); c.Lose("X"); Is(c.Run == 0 && c.Banked == 0 && c.Combo == 1, "perte"); for (int i = 0; i < 5000; i++) c.Step(.02f, 18, i / 60 % 2 == 0 ? 35 : -35, 1, true); Is(c.Combo <= DriftScore.MaxCombo, "plafond");
        });
        Test("football : cages, terrain et score", () =>
        {
            var fields = city.Lots.FindAll(l => l.Kind == LotKind.Stadium); Is(fields.Count == 2, fields.Count + " stades"); foreach (var l in fields) { var p = new Pitch(l); Is(p.EdgeX < l.W * .5f - 5 && p.EdgeZ < l.D * .5f - 5 && Pitch.Goal < p.Wide - 2, l.Name + " trop petit"); foreach (int e in new[] { -1, 1 }) { float line = e * p.Long, back = e * (p.Long + 1); Is(p.Scored(back, .2f, 0) == e, "but refusé"); Is(p.Scored(line, .2f, 0) == 0 && p.Scored(line + e * .1f, .2f, 0) == 0, "ballon sur la ligne"); Is(p.Scored(back, .2f, 3) == 0 && p.Scored(back, 3, 0) == 0, "but à côté ou au-dessus"); } }
            var s = new FootballScore(); Is(s.Goal(1) == 0 && s.Goal(1) == 0 && s.Goal(-1) == 1 && s[0] == 2 && s[1] == 1 && s.ToString() == "TEAL 2 - 1 AMBER", s.ToString()); s.Reset(); Is(s.Total == 0, "remise à zéro");
        });
        Test("Ebisu Minami : boucle fermée d'un kilomètre, vrai relief, mur au bord", () =>
        {
            var r = Map.Minami; Is(r.Length > 900 && r.Length < 1100 && P2.Distance(r.At(0), r.At(r.Length)) < 1, $"{r.Length:0} m"); float lo = 999, hi = -999, steep = 0; for (float x = 0; x < r.Length; x += 4) { float a = Map.Terrain(r.At(x)), b = Map.Terrain(r.At(Map.Wrap(x + 8, r.Length))); lo = Math.Min(lo, a); hi = Math.Max(hi, a); steep = Math.Max(steep, Math.Abs(b - a) / 8); Is(Map.Hard(r.At(x)), "hors goudron à " + x); }
            Console.WriteLine($"      {r.Length:0} m, de {lo:0.0} à {hi:0.0} m, pente {steep:P0}"); Is(hi - lo > 20 && steep < .2f, "relief"); Is(Map.DriftZones.Length == 9, "zones"); foreach (var (s, side) in Map.MinamiClips) Is(s >= 0 && s < r.Length && Math.Abs(side) == 1, "cordes");
        });
        Test("préparation : prix, bornes, fiche d'origine intacte", () =>
        {
            Is(Enum.GetValues(typeof(Part)).Length == Tuning.Count, "pièces"); foreach (Part p in Enum.GetValues(typeof(Part))) Is(Tuning.Spec(p) != null && Array.IndexOf(Tuning.Groups, Tuning.Spec(p).Group) >= 0, p.ToString());
            foreach (var s in Catalog.Vehicles) { var bad = new List<int>(); for (int i = 0; i < 40; i++) bad.Add(i % 3 == 0 ? -9 : 99); var k = Tuning.Clean(s, bad); Is(k.Count == Tuning.Count && Tuning.Cost(Tuning.Clean(s, null), k) == 0, "nettoyage " + s.Id); if (!Tuning.Fits(s, Part.Turbo)) continue; var top = new List<int>(); foreach (Part p in Enum.GetValues(typeof(Part))) top.Add(Tuning.Spec(p).Options.Length - 1); top = Tuning.Clean(s, top); float a0 = s.Accel, m0 = s.Mass; var v = Tuning.Apply(s, top); Is(s.Accel == a0 && s.Mass == m0 && v.Id == s.Id, "fiche modifiée"); Is(v.Accel > 0 && v.TopSpeed < s.TopSpeed * 1.35f && v.Accel < s.Accel * 2.4f, s.Id + " hors bornes"); Is(Tuning.Rating(v, Tuning.Sheet(top), 1) >= Tuning.Rating(s, new TuneSheet(), 1), s.Id + " cote"); }
            var d = new SaveData { Money = 5000 }; var e = new Economy(d); d.Vehicles.Add(new OwnedVehicle { Id = "sable" }); var o = d.Vehicles[0]; var want = Tuning.Clean(Catalog.Vehicle("sable"), null); want[(int)Part.Turbo] = 1; Is(e.Fit(o, want) && d.Money == 2400, "paiement"); Is(e.Fit(o, want) && d.Money == 2400, "payé deux fois"); want = new List<int>(want); want[(int)Part.Swap] = 3; Is(!e.Fit(o, want) && d.Money == 2400 && Tuning.Get(o.Parts, Part.Swap) == 0, "crédit");
        });
        Test("bâtiments : sur terre, hors des rues, sans chevauchement, au niveau de leur porte", () =>
        {
            Is(city.Lots.Count > 900, "ville trop petite"); foreach (var l in city.Lots)
            {
                foreach (var m in city.Lots) if (m.Id > l.Id && P2.Distance(l.Center, m.Center) < 100) Is(l.Built && m.Built || !Touch(l, m), l.Name + " touche " + m.Name); if (l.Kind == LotKind.Beach) continue;
                for (int i = 0; i <= 6; i++) for (int j = 0; j <= 6; j++) { var p = l.At(l.W * (i / 6f - .5f), l.D * (j / 6f - .5f)); Is(l.Built ? Map.Look(p).Zone != Zone.Road : Map.Clear(p, 2) > .9f, $"{l.Name} mord sur la rue en {p}"); float y = city.Height(p); Is(Math.Abs(y - l.Y) < .3f && y > Map.WaterLevel(p) + .8f, $"{l.Name} : sol {y:0.0}, terrain {l.Y:0.0} en {p}"); }
                Is(P2.Distance(l.Door, l.Curb) < 30 && Math.Abs(city.Height(l.Door) - city.Height(l.Curb)) < 1.3f, l.Name + " : porte hors d'atteinte"); for (float t = 0; t <= 1; t += .1f) Is(!Inside(city, l.Curb + (l.Door - l.Curb) * t), l.Name + " : accès bouché");
            }
        });
        Test("trajets à pied : arrivent, sans mur, chaussée traversée aux passages", () =>
        {
            var r = new Rng(3); float road = 0, all = 0; for (int i = 0; i < 1200; i++)
            {
                var a = r.Pick(city.Lots); var b = r.Pick(city.Lots); if (a == b) continue; var f = Routes.Walk(a.Door, a, b); Is(P2.Distance(f.Points[^1], b.Door) < .4f, "mauvaise arrivée"); Is(f.Length < P2.Distance(a.Door, b.Door) * 3 + 900, $"détour : {a.Name} -> {b.Name}, {f.Length:0} m");
                while (!f.Done) { f.Advance(2f); all += 2; Is(!Inside(city, f.Pos), $"{a.Name} -> {b.Name} dans un mur en {f.Pos}"); if (Map.Look(f.Pos, float.NaN).Zone == Zone.Road) { road += 2; Is(f.Marks.Any(m => m.Foot && f.Index >= m.Index && f.Index <= m.Exit + 1), $"sur la chaussée en {f.Pos}"); } }
            }
            Console.WriteLine($"      {all / 1000:0} km à pied, {road / all:P1} sur la chaussée"); Is(road / all < .2f, "marche sur la route");
        });
        Test("trajets en voiture : sur la chaussée, à droite, sans demi-tour sur place", () =>
        {
            var r = new Rng(4); int turns = 0; float sum = 0; for (int i = 0; i < 1200; i++)
            {
                var a = r.Pick(city.Lots); var b = r.Pick(city.Lots); if (a == b) continue; var f = Routes.Drive(a, b); Is(P2.Distance(f.Points[^1], b.Stop) < b.Road.Half * 2 + 14, $"{a.Name} -> {b.Name} arrive à {P2.Distance(f.Points[^1], b.Stop):0} m"); sum += f.Length; Is(f.Length < P2.Distance(a.Stop, b.Stop) * 3.2f + 1900, $"détour : {a.Name} -> {b.Name}, {f.Length:0} m");
                var last = f.Dir; float gone = 0; while (!f.Done)
                {
                    var k = Map.Look(f.Pos, f.Level + .4f); Is(k.Zone == Zone.Road, $"{a.Name} -> {b.Name} hors route en {f.Pos} ({k.Zone})"); Is(Math.Abs(k.Y - f.Level) < .5f, $"hauteur {f.Level:0.0} au lieu de {k.Y:0.0} en {f.Pos}"); float bend = f.Dir.X * last.X + f.Dir.Z * last.Z; Is(bend > .2f || gone < 3, $"volte-face en {f.Pos}"); last = f.Dir;
                    if (k.Node == null && k.Road != null && !k.Road.OneWay) { var d = k.Road.Dir(k.S); float along = d.X * f.Dir.X + d.Z * f.Dir.Z; Is(k.D * along > .4f || Math.Abs(along) < .6f || Math.Abs(k.Road.Length - k.Road.TrimB - k.S) < 6 || k.S - k.Road.TrimA < 6, $"à contresens en {f.Pos}, {k.Road.Name}"); } else if (k.Road != null && k.Road.OneWay && k.Node == null) { var d = k.Road.Dir(k.S); Is(d.X * f.Dir.X + d.Z * f.Dir.Z > .5f, "bretelle à contresens en " + f.Pos); }
                    Is(f.Cap > 1.5f && f.Cap < 31, "allure"); f.Advance(2); gone += 2;
                }
                turns += f.Marks.Count;
            }
            Console.WriteLine($"      {sum / 1000:0} km, {turns} carrefours franchis"); Is(turns > 5000, "trajets trop simples");
        });
        Test("feux : jamais deux phases ouvertes, chaque branche finit par passer", () =>
        {
            int n = 0; foreach (var k in Map.Nodes.Where(k => k.Kind == NodeKind.Lights)) { n++; var seen = new bool[k.Arms.Length]; for (double t = 0; t < 90; t += .5) { int open = -1; for (int i = 0; i < k.Arms.Length; i++) { int c = Routes.Light(k, i, t); if (c == 2) seen[i] = true; if (c == 0) continue; Is(open < 0 || open == k.Phase[i], "conflit en " + k.Pos); open = k.Phase[i]; } } Is(seen.All(x => x), "bloqué en " + k.Pos); } Is(n > 40, "trop peu de feux");
        });

        Test("société : quatre jours de vie autonome", () =>
        {
            var s = new Society(city, Society.Size, 11); var clock = new GameClock { Hour = 6 }; s.Start(clock.Total); var sw = System.Diagnostics.Stopwatch.StartNew();
            var acts = new Dictionary<string, int>(); int maxWalk = 0, maxDrive = 0, maxOut = 0, noon = 0, home = 0, nn = 0, hn = 0; string sample = ""; int longPlans = 0; double worst = 0; int steps = 4 * 24 * 90;
            for (int f = 0; f < steps; f++)
            {
                clock.Advance(1f / 90f); s.Raining = f / 700 % 5 == 4; if (f == 30 * 90) foreach (var p in s.People.Where(p => p.Travelling && p.Job != Job.Officer).Take(24).ToList()) s.Hurt(p, .35f + p.Id % 5 * .12f, "Got hit by a car"); double t0 = sw.Elapsed.TotalMilliseconds; s.Tick(clock.Total, 480); worst = Math.Max(worst, sw.Elapsed.TotalMilliseconds - t0);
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
            var s = new Society(city, 60, 5); s.Start(34); s.Tick(34, 0); int found = 0, tried = 0; string sample = ""; foreach (var p in s.People)
            {
                if (p.Job is Job.Retired or Job.Officer) continue; tried++; p.Route = null; p.At = p.Home; p.Now = Activity.Relax; p.Money = 100; p.Pantry = 0; var plan = new List<(Act, Lot)>(); Is(new Planner().Find(p, s, Fact.Cash, Fact.Fed, plan), "pas de repas");
                if (new Planner().Find(p, s, Fact.None, Fact.Fed, plan) && plan.Count >= 2) { found++; if (sample == "") sample = string.Join(" > ", plan.Select(x => Citizen.Text(x.Item1.Plan, x.Item2))); }
            }
            Console.WriteLine($"      sans argent ni nourriture, {found} sur {tried} s'en sortent : {sample}"); Is(found > tried / 3, "sans argent, il faut d'abord en gagner");
        });
        Test("IA : deux personnes, même heure, choix différents", () => { var s = new Society(city, 600, 11); s.Start(41); Is(s.People.Select(p => p.Want).Distinct().Count() >= 7, "tous pareils"); Is(s.People.Where(p => p.Doing != null).Select(p => p.Doing.Id).Distinct().Count() >= 12, "actes trop semblables"); });
        Test("IA : apprend à éviter un mauvais lieu", () =>
        {
            var s = new Society(city, 40, 9); s.Start(36); var p = s.People[0]; p.Route = null; p.At = p.Home; int Pick(Lot l) { int n = 0; for (int i = 0; i < 40; i++) if (s.Resolve(p, Place.Restaurant) == l) n++; return n; }
            var fav = Enumerable.Range(0, 40).Select(_ => s.Resolve(p, Place.Restaurant)).GroupBy(x => x).OrderByDescending(g => g.Count()).First().Key; int before = Pick(fav); for (int i = 0; i < 8; i++) p.Learn(fav, -1); int after = Pick(fav); Is(after < before / 2 + 1 && before > after, $"{before} puis {after}");
        });
        Test("IA : une rumeur sur le joueur voyage jusqu'à des absents", () =>
        {
            var s = new Society(city, 600, 4); var c = new GameClock { Hour = 9 }; s.Start(c.Total); var w = s.People[0]; s.Tick(c.Total, 0); var n = s.Publish(Citizen.PlayerId, -.6f, "The courier ran someone over.", w.Position); foreach (var q in s.People.Take(3)) q.Heard.Add(n); // trois témoins : une seule personne peut être solitaire
            for (int f = 0; f < 2 * 24 * 90; f++) { c.Advance(1f / 90f); s.Tick(c.Total, 300); } int know = s.People.Count(p => p.Id > 2 && p.OpinionOf(Citizen.PlayerId) < 0); Console.WriteLine($"      au courant deux jours plus tard : {know} personnes, sans l'avoir vu"); Is(know >= 5, "ne circule pas : " + know);
        });
        Test("société : la vie sauvegardée est reprise", () => { var a = new Society(city, 80, 3); a.Start(10); a.People[4].Money = 777; a.People[4].HasCar = true; a.People[4].Remember(MemoryKind.Helped, -1, 10); var b = new Society(city, 80, 3); b.Import(a.Export()); Is(b.People[4].Money == 777 && b.People[4].HasCar && b.People[4].OpinionOf(-1) > .2f, "perdu"); var bad = a.Export(); bad[3].Home = 99999; new Society(city, 80, 3).Import(bad); });
        Test("services : demandés pour une vraie raison, avec de vraies suites", () =>
        {
            var s = new Society(city, 600, 11); var c = new GameClock { Hour = 9 }; s.Start(c.Total); var seen = new Dictionary<FavorKind, int>(); var r = new Rng(3);
            for (int f = 0; f < 2 * 24 * 90; f++)
            {
                c.Advance(1f / 90f); s.Tick(c.Total, 480); if (f % 12 != 0) continue; var v = s.FindFavor(r.Pick(city.Lots).Curb, false); if (v == null) continue; seen[v.Kind] = seen.GetValueOrDefault(v.Kind) + 1; Is(v.Who.Hold == 1 && v.Job.Steps.Count > 0 && v.Job.Reward > 0 && !v.Job.Brief.Contains("{0}"), "service invalide"); if (seen[v.Kind] == 1) Console.WriteLine("      " + v.Job.Brief);
                bool win = f % 24 == 0; float stock = v.To != null ? s.Venues[v.To.Id].Stock : 0; s.Settle(v, win); Is(v.Who.Hold == 0, "reste figé"); if (win) Is(v.Who.OpinionOf(-1) > 0 || v.Kind == FavorKind.Ride, "ingrat"); if (win && v.Kind == FavorKind.Ride) Is(!v.Who.Travelling || v.Who.Route != null, "transport"); if (win && v.Kind == FavorKind.Stock) Is(s.Venues[v.To.Id].Stock > stock, "rayon"); if (win && v.Kind == FavorKind.Thief) Is(v.Case.Closed, "affaire");
            }
            Console.WriteLine("      " + string.Join(", ", seen.Select(k => k.Key + " " + k.Value))); Is(seen.Count >= 3, "services trop semblables");
        });
        Test("commerces à vendre et lieux des missions existent", () => { foreach (var p in Catalog.Properties) Is(city.Lots.Any(l => l.Kind == p.Kind && l.District == p.District), p.Id); });
        Test("relief : montagnes, collines, lacs, rivière, mer", () =>
        {
            Is(City.GroundHeight(City.Summit) > 60, "sommet " + City.GroundHeight(City.Summit)); Is(Map.Relief(Map.At(13.9, 12.7)) > 22 && Map.Relief(Map.At(3.9, 12.3)) > 16, "collines"); foreach (var l in Map.Lakes) Is(Map.Look(l.Center).Y < l.Level - 1.5f && Map.WaterLevel(l.Center) == l.Level, l.Name); var mid = Map.River.At(Map.River.Length * .5f); Is(Map.Look(mid, -2).Y < City.SeaLevel - 2, "rivière"); Is(City.GroundHeight(Map.At(24, 7.5)) < City.SeaLevel - 2, "mer");
            float jump = 0; P2 at = default; for (float x = Map.MinX + 60; x < Map.MaxX - 60; x += 9) for (float z = Map.MinZ + 60; z < Map.MaxZ - 60; z += 13) { var p = new P2(x, z); float d = Math.Abs(Map.Relief(p) - Map.Relief(new P2(x + 1, z))); if (d > jump) { jump = d; at = p; } } Console.WriteLine($"      pente naturelle la plus forte : {jump:P0} en {at}"); Is(jump < 1.6f, "falaise " + jump);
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
        Test("police : contrôle routier, réglé, refusé ou fui", () =>
        {
            LawSystem New() { var l = new LawSystem(); l.Report(Crime.RecklessDriving, default, true, 0, 3); Is(l.State == LawState.Stop && l.Heat == 0 && l.Stops == 1, "une infraction vue vaut un contrôle, sans étoile"); return l; }
            var a = New(); for (int i = 0; i < 100; i++) a.Tick(.1f, default, true, 6, 0, 3); Is(a.State == LawState.Stop && a.Evading == 0, "s'arrêter calme la patrouille"); a.Settle(); Is(a.State == LawState.Clear && a.Points == 0 && a.Charges == "", "contravention réglée");
            var b = New(); b.Refuse(default); Is(b.State == LawState.Pursuit && b.Heat == 1, $"refus : {b.State} {b.Heat}");
            var c = New(); float t = 0; while (c.State == LawState.Stop && t < 60) { c.Tick(.1f, default, true, 20, 25, 3); t += .1f; } Is(c.State == LawState.Pursuit && t > 5 && t < 25, $"fuite reconnue après {t:0} s");
            var d = New(); d.Report(Crime.HitPedestrian, default, true, 0, 3); Is(d.State == LawState.Pursuit, "un crime grave pendant le contrôle");
            var e = new LawSystem(); e.Report(Crime.RecklessDriving, default, false, 0, 3); Is(e.State != LawState.Stop, "personne n'a rien vu");
        });
        Test("police : quitter la zone fouillée fait oublier plus vite", () =>
        {
            float Hide(float x) { var l = new LawSystem(); l.Report(Crime.HitPedestrian, default, true, 0, 4); float t = 0; while (l.State != LawState.Clear && t < 200) { l.Tick(.1f, new P2(x, 0), false, 300, 0, 4); t += .1f; } return t; }
            float near = Hide(20), far = Hide(600); Is(near < 60 && far < near * .7f, $"{near:0} s sur place, {far:0} s au loin");
        });
        Test("graphismes : monte tant que c'est fluide, redescend et retient sa limite", () =>
        {
            // Téléphone simulé : au-dessus de « holds », l'image prend trop de temps et la résolution s'effondre.
            (int level, int moves, Tuner t) Phone(int from, int holds, float free, float minutes, Tuner t = null) { t ??= new Tuner(); int level = from, moves = 0; for (float s = 0; s < minutes * 60; s += .05f) { bool ok = level <= holds; int to = t.Tick(.05f, level, ok ? .0335f : .05f, 1 / 30f, ok ? 1 : .6f, 1, free); if (to != level) { moves++; level = to; } } return (level, moves, t); }
            var a = Phone(1, 3, 3000, 10); Is(a.level == 3 && a.moves == 2, $"bon téléphone : {a.level}, {a.moves} changements"); var b = Phone(1, 2, 3000, 30); Is(b.level == 2 && b.moves == 3 && b.t.Ceiling == 2, $"moyen : {b.level}, {b.moves} changements");
            var c = Phone(3, 1, 3000, 5); Is(c.level == 1 && c.moves == 2, $"modeste : {c.level}, {c.moves}"); var d = Phone(1, 3, 600, 10); Is(d.level == 1 && d.moves == 0, "ne monte pas sans mémoire"); var e = Phone(3, 3, 200, 1); Is(e.level == 1, $"mémoire presque pleine : {e.level}");
            var f = Phone(0, 0, 100, 5); Is(f.level == 0, "Low ne change jamais tout seul"); var g = Phone(2, 3, 3000, .2f); g.t.Alarm = true; Is(g.t.Tick(.05f, 2, .033f, 1 / 30f, 1, 1, 3000) == 1, "alerte du système");
        });
        Test("police : le signalement (visage, tenue, véhicule, arme) se sème", () =>
        {
            LawSystem Lost(out Suspect seen) { var l = new LawSystem(); seen = new Suspect { Face = 1, Outfit = 2, Vehicle = 3, Armed = true }; l.Now = seen; l.Report(Crime.HitPedestrian, default, true, 0, 3); l.Tick(.1f, default, false, 200, 0, 3); Is(l.State == LawState.Searching && l.Known == (Clue.Face | Clue.Outfit | Clue.Vehicle | Clue.Weapon), "signalement incomplet : " + l.Known); return l; }
            var a = Lost(out var s0); a.Tick(.1f, default, true, 30, 0, 3); Is(a.State == LawState.Pursuit, "reconnu avec tout");
            var b = Lost(out s0); b.Now = new Suspect { Face = 9, Outfit = 9, Vehicle = 0 }; Is(b.Matching == 0, "plus rien ne correspond"); b.Tick(.1f, default, true, 30, 0, -1); Is(b.State == LawState.Searching, "pas reconnu à distance"); b.Tick(.1f, default, true, 2, 0, -1); Is(b.State == LawState.Pursuit, "reconnu de tout près");
            var c = Lost(out s0); c.Now = new Suspect { Face = 1, Covered = true, Outfit = 9 }; Is(c.Matching == 0, "visage caché"); c.Now = new Suspect { Face = 1, Outfit = 9 }; Is(c.Matching == Clue.Face, "le visage suffit");
            var m = new LawSystem(); m.Now = new Suspect { Face = 1, Outfit = 2, Covered = true }; m.Report(Crime.HitPedestrian, default, true, 0, -1); Is(m.Known == Clue.Outfit, "masqué, le visage n'est pas noté : " + m.Known);
            float Gone(bool changed) { var l = Lost(out var q); if (changed) l.Now = default; float t = 0; while (l.State != LawState.Clear && t < 200) { l.Tick(.1f, default, false, 200, 0, -1); t += .1f; } Is(l.Known == 0, "signalement effacé"); return t; }
            Is(Gone(true) < Gone(false) * .7f, "on est oublié plus vite");
            var w = new LawSystem(); for (int i = 0; i < 6; i++) w.Report(Crime.ArmedAssault, default, true, 0, -1); Is(w.Heat == 6, "six niveaux : " + w.Heat);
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
            var neuf = new SaveData(); Is(neuf.Sanitize() && neuf.Zones.Count == 9 && neuf.Quality == -1 && neuf.Money == 500 && neuf.Vehicles.Count == 0, "partie neuve"); var bad = new SaveData { Money = -5, X = float.NaN, Outfits = null, Vehicles = null, Outfit = "zzz", Hour = 99 }; bad.Properties.Add("nope"); Is(bad.Sanitize() && bad.Money == 0 && bad.X == City.Start.X && bad.Outfit == "courier" && bad.Properties.Count == 0 && bad.Hour < 24, "non réparé"); Is(!new SaveData { Version = 99 }.Sanitize(), "version inconnue acceptée");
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
        Test("missions : temps réalistes, passages accessibles", () =>
        {
            foreach (var m in Story.Build(city))
            {
                var pos = m.Start; Is(Map.Look(pos).Y > Map.WaterLevel(pos) && !Inside(city, pos), m.Id + " : départ"); foreach (var s in m.Steps)
                {
                    float d = 0, t = 0; bool sea = s.Needs == VehicleClass.Boat; foreach (var g in s.Kind == StepKind.Race ? s.Gates : s.Kind == StepKind.LoseHeat ? new P2[0] : new[] { s.At }) { if (sea) { float l = P2.Distance(pos, g); d += l; t += l / 13; if (s.Gates != null) Is(Map.Look(g, -3).Y < City.SeaLevel - 1.5f, $"{m.Id} : bouée à sec en {g}"); for (float k = 12; s.Gates != null && k < l; k += 12) { var w = pos + (g - pos) * (k / l); Is(Map.Look(w, -3).Y < City.SeaLevel - 1.5f, $"{m.Id} : haut-fond en {w}"); } } else { var f = Routes.Drive(pos, g); d += f.Length; t += Seconds(f); Is(s.Kind != StepKind.Race && s.Kind != StepKind.Drive || P2.Distance(f.Points[^1], g) < (s.Kind == StepKind.Race ? 11 : s.Radius), $"{m.Id} : passage à {P2.Distance(f.Points[^1], g):0} m de la route en {g}"); } pos = g; }
                    if (s.TimeLimit > 0) { Console.WriteLine($"      {m.Id} : {d:0} m en {s.TimeLimit:0} s, conduite normale {t:0} s"); Is(s.TimeLimit > t * .82f + 3 && s.TimeLimit < t * 2.2f + 30, m.Id + " mal réglée"); }
                }
            }
        });
        Test("missions : échec au temps et cargaison détruite", () =>
        {
            var m = Story.Build(city).First(x => x.Id == "s1"); var r = new MissionRunner(); r.Begin(m); Is(r.Tick(.1f, new PlayerState { InVehicle = true, VehicleHealth = 10 }) == MissionEvent.Failed, "cargaison"); r.Begin(m); Is(r.Tick(9999, new PlayerState()) == MissionEvent.Failed, "temps");
        });
        Test("apparence : choix permis, prix, armoire, remise en ordre", () =>
        {
            var r = new Rng(5); for (int i = 0; i < 400; i++) { var m = new List<int>(); int n = r.Range(0, 30); for (int k = 0; k < n; k++) m.Add(r.Range(-3, 40)); var c = Self.Clean(m); Is(c.Count == Self.Count, "taille"); foreach (var row in Self.Rows) Is(c[(int)row.Id] >= 0 && c[(int)row.Id] < row.Count, row.Name); Is(c[0] == 0 || c[(int)Trait.Beard] == 0, "barbe"); Is(string.Join(",", Self.Clean(c)) == string.Join(",", c), "instable"); }
            for (int i = 0; i < Self.Count; i++) Is(Self.Of((Trait)i) != null, "trait " + (Trait)i); for (int i = 0; i < 8; i++) foreach (var o in Catalog.Outfits) { var m = Self.From(i, o); Is(string.Join(",", Self.Clean(m)) == string.Join(",", m), "persona " + i + " " + o.Id); }
            var s = new SaveData { Money = 1000 }; s.Sanitize(); var e = new Economy(s); var want = new List<int>(s.Me); want[(int)Trait.Watch] = 1; Is(Self.Pay(e, want) && s.Money == 650, "montre " + s.Money); want = new List<int>(s.Me); want[(int)Trait.Watch] = 0; Is(Self.Pay(e, want) && s.Money == 650, "ôter"); want[(int)Trait.Watch] = 1; Is(Self.Pay(e, want) && s.Money == 650, "remettre"); want = new List<int>(s.Me); want[(int)Trait.Watch] = 2; Is(!Self.Pay(e, want) && s.Me[(int)Trait.Watch] == 1 && s.Money == 650, "trop cher");
        });
        Test("armes : achat, munitions, sauvegarde remise en ordre", () =>
        {
            var s = new SaveData(); s.Weapons.Clear(); s.Money = 100000; var e = new Economy(s); foreach (var w in Arsenal.All) Is(e.BuyWeapon(w.Id), "achat " + w.Id); Is(s.Weapons.Count == Arsenal.All.Length, "nombre"); var p = s.Weapons[0]; var spec = Arsenal.Of(p.Id); p.Loaded = 0; p.Ammo = 5; Is(!Arsenal.Spend(p) && Arsenal.CanReload(p), "chargeur vide"); Arsenal.Reload(p); Is(p.Loaded == 5 && p.Ammo == 0, "recharge partielle");
            s.Weapons.Add(new OwnedWeapon { Id = "inconnue", Ammo = 9 }); s.Weapons.Add(new OwnedWeapon { Id = p.Id, Ammo = 9 }); p.Loaded = 9999; p.Ammo = -4; Arsenal.Sanitize(s.Weapons); Is(s.Weapons.Count == Arsenal.All.Length && p.Loaded == spec.Magazine && p.Ammo == 0, "remise en ordre"); s.Money = 0; Is(!e.BuyWeapon("rifle") || s.Money >= 0, "argent négatif");
        });
        Test("aérodrome et base : plats, accessibles, appareils à leur place", () =>
        {
            foreach (var f in Map.Fields)
            {
                float lo = 1e9f, hi = -1e9f; for (float x = f.RunwayX0; x <= f.RunwayX1; x += 8) for (float z = -f.RunwayW * .5f; z <= f.RunwayW * .5f; z += 5) { var p = new P2(x, f.RunwayZ + z); float y = Map.Look(p).Y; lo = Math.Min(lo, y); hi = Math.Max(hi, y); Is(!Inside(city, p), f.Name + " : bâtiment sur la piste"); } Is(hi - lo < .15f && lo > Map.WaterLevel(f.Center), $"{f.Name} : piste inégale {lo:0.0} à {hi:0.0}"); Is(City.OnLand(f.Gate) && City.OnLand(f.Road), f.Name + " : accès");
            }
            foreach (var (f, at, _, id) in City.Stands) { var s = Catalog.Vehicle(id); Is(s != null && s.Flies && f.Has(at, 0) && !f.OnRunway(at, 3), "emplacement " + id); } foreach (var (at, _, id) in City.Motors) Is(Catalog.Vehicle(id) != null && Map.Base.Has(at, 0), "véhicule " + id);
        });
        Test("appareils : catalogue cohérent, rien de militaire en vente", () => { var fly = Catalog.Vehicles.Where(v => v.Flies).ToArray(); Is(fly.Length == 4, fly.Length + " appareils"); foreach (var v in fly) { Is(v.Armed == (v.Price == 0), "prix " + v.Id); Is(v.Heli ? v.Climb > 0 : v.Stall > 0 && v.Stall < v.TopSpeed * .6f, "vol " + v.Id); } foreach (var id in new[] { "sentry", "quarter" }) Is(Catalog.Vehicle(id).Price == 0, id + " en vente"); });
        Test("événements aléatoires valides", () => { var r = new Rng(8); for (int i = 0; i < 300; i++) { var e = Story.RandomEvent(city, r.Pick(city.Lots).Curb, r, i); Is(e == null || e.Steps[0].TimeLimit > 30, "invalide"); } });
        Test("Neon Rider : une voie libre à chaque rangée, jamais à plus d'une voie de la précédente ; paliers payés une fois", () =>
        {
            for (int seed = 1; seed < 40; seed++)
            {
                var r = new Rider(seed); var rows = new SortedDictionary<float, HashSet<int>>(); r.Steer(-1); r.Steer(-1); Is(r.Lane == 0, "voie"); for (int i = 0; i < 4000 && !r.Over; i++) { foreach (var t in r.Things) if (!t.Orb) { if (!rows.TryGetValue(t.Z, out var l)) rows[t.Z] = l = new HashSet<int>(); l.Add(t.Lane); } r.Tick(.03f); } Is(r.Over && rows.Count > 0, "partie sans fin");
                var can = new HashSet<int> { 0, 1, 2 }; float last = 0; foreach (var (z, l) in rows) { var now = new HashSet<int>(); foreach (int a in can) for (int d = -1; d <= 1; d++) if (a + d is >= 0 and <= 2 && !l.Contains(a + d)) now.Add(a + d); Is(now.Count > 0, "rangée infranchissable"); Is(last == 0 || z - last >= 13.9f, "rangées trop serrées"); can = now; last = z; }
            }
            int paid = 0; Is(Rider.Reward(1100, ref paid) == Rider.Prizes[0] + Rider.Prizes[1] && paid == 2 && Rider.Reward(1100, ref paid) == 0, "primes");
        });
        Test("marqueurs accessibles", () => { foreach (var p in city.TideMarkers) Is(!Inside(city, p) && (City.OnLand(p) || Map.Look(p).Y > Map.WaterLevel(p) - 9), "inaccessible " + p); });
        Test("itinéraire depuis n'importe où : montagne, mer, lac, en l'air", () => { double worst = 0; int n = 0; var goal = city.Lots[40].Curb; for (float x = Map.MinX + 60; x < Map.MaxX; x += 210) for (float z = Map.MinZ + 60; z < Map.MaxZ; z += 210) foreach (float y in new[] { float.NaN, 0f, 60f }) { var w = System.Diagnostics.Stopwatch.StartNew(); var r = Routes.Drive(new P2(x, z), goal, null, y); worst = Math.Max(worst, w.Elapsed.TotalMilliseconds); n++; Is(r != null && r.Points.Count > 1 && P2.Distance(r.Target, goal) < 40, $"raté depuis {x},{z},{y}"); } Console.WriteLine($"      {n} trajets, le plus long à calculer : {worst:0.0} ms"); });

        JobTests.All(city, Test); RoomTests.All(city, Test); NetTests.All(Test);
        Console.WriteLine($"\n{passed} réussis, {failed} en échec"); return failed == 0 ? 0 : 1;
    }
}
