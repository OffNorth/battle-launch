using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class AutoTest
    {
        /// <summary>Braquages hors ligne (partie k) : caisse, repérage, équipe, coup complet dans les trois approches, échec, suites.</summary>
        IEnumerator<double> PartHeist()
        {
            yield return .5; NoTraffic(); Calm(); g.Weather.Force(Weather.Clear); g.Clock.Hour = 11; g.Save.Plan = null; g.Save.Robbed.Clear(); g.Save.Weapons.Clear(); var inn = g.Inn;
            void In(P2 core, float y) { g.Player.Teleport(U.V(core, y + .05f)); } void Quiet() { g.Law.ClearAll(); g.Police.StandDown(); g.Player.Health = 100; }
            // Caisse d'une épicerie.
            var shop = g.City.Lots.First(l => l.Kind is LotKind.Market or LotKind.Gas && Doors.Opens(l.Kind)); Go(shop.Door); inn.Enter(shop); yield return .5; var spot = inn.Now.Spots.Find(s => s.Label == "ROB TILL"); g.Player.Teleport(inn.Now.GlobalTransform * (spot.At + Vector3.Up * .05f)); yield return .3; string say = g.Prompt(); int cash = g.Save.Money; g.Input.Use(); yield return 1; bool scared = inn.Now.People.All(p => p.Fear > 0); yield return 3.4; int got = g.Save.Money - cash;
            Check("caisse : on la vide, la police est prévenue", say == "ROB TILL" && scared && got is >= 80 and <= 400 && g.Law.State != LawState.Clear && g.Law.Charges.Contains("robbery"), $"{say}, {got} $, {g.Law.State}, {g.Law.Charges}"); yield return .3; Check("la même caisse reste vide", g.Prompt() != "ROB TILL" && Heist.Rests(g.Save, shop.Id), g.Prompt()); Quiet(); inn.Leave(); yield return .3;

            foreach (var (gig, way) in new[] { (Gig.Bank, 0), (Gig.Casino, 1), (Gig.Bank, 2) })
            {
                string n = $"{(gig == Gig.Bank ? "banque" : "casino")}, {Contract.Ways[way].ToLowerInvariant()}"; Quiet(); g.Save.Robbed.Clear(); g.Save.Plan = Heist.Fresh(gig, 21 + way); g.Save.Plan[1] = way; g.Clock.Hour = 13; var l = g.Heists.Mark; g.Heists.Board(); yield return .1; g.Hud.Close(); g.Heists.Start(); bool early = g.Duty == null; Go(l.Door); inn.Enter(l); yield return .5; bool caged = gig == Gig.Casino || inn.Now.Caged;
                for (int i = 0; i < 3; i++) { if (g.Heists.Next is not { } p) break; g.Player.Teleport(p + Vector3.Up * .05f); yield return .2; g.Input.Use(); yield return 1.6; } Check($"{n} : repérage obligatoire, trois points", early && g.Heists.Has(Heist.Prep.Scout) && caged, $"{early} {g.Save.Plan[3]} {caged}"); g.Save.Plan[3] = 7; int money = g.Save.Money; g.Heists.Start(); yield return .3; var d = g.Duty; if (d == null) { Check(n + " : le coup commence", false); continue; }
                Go(l.Curb); yield return 6.5; Check($"{n} : le chauffeur gare la voiture", d.M.Stage == 1, $"étape {d.M.Stage} {d.M.State} [{string.Join(" ", d.M.Got)}]"); Go(l.Door); yield return .3; g.Input.Use(); yield return .6; int crew = inn.Active ? inn.Now.People.Count(p => p.Crew) : -1; string trace = ""; int puzzles = 0; bool grille = false; double spent = 0; bool shot = false;
                while (d.M.State == Run.Go && d.M.Stage < d.Job.Stages.Count - 2 && spent < 170)
                {
                    yield return .25; spent += .25; if (!inn.Active) { Go(l.Door); yield return .2; g.Input.Use(); yield return .5; } if (Puzzle.Now is { } z) { if (!shot) { Shot("90_" + gig + way); shot = true; } z.Solve(); continue; } if (d.Working) continue; int mine = -1; for (int i = 0; i < d.M.Now.Goals.Count; i++) if (!d.Done(i) && d.M.Suits(d.M.Now.Goals[i], d.Mine)) { mine = i; break; }
                    if (mine < 0) for (int i = 0; i < d.M.Now.Goals.Count; i++) if (!d.Done(i) && spent > 100) trace += $" {d.M.Stage}:{i}"; if (mine < 0) continue; var o = d.M.Now.Goals[mine]; if (!o.Inside) continue; In(o.At + new P2(.3f, .3f), o.Y); yield return .3; if (g.Prompt() is "WORK" or "GRAB") { g.Input.Use(); yield return .1; if (Puzzle.Now != null) puzzles++; } if (d.M.Stage >= 3 && gig == Gig.Bank) grille |= !inn.Now.Caged;
                }
                Check($"{n} : l'équipe travaille, le coffre est vidé", crew == 3 && d.M.Loot > .9f && d.M.State == Run.Go && (gig == Gig.Casino || grille), $"{crew} coéquipiers, butin {d.M.Loot:0.00}, étape {d.M.Stage}, {spent:0} s, {d.M.Why}{trace}"); Check($"{n} : la police arrive", g.Law.State != LawState.Clear && Heist.Rests(g.Save, l.Id), g.Law.State.ToString());
                inn.Leave(); yield return .4; Quiet(); Go(l.Curb + (d.Job.Stages[^1].Goals[0].At - l.Curb) * .5f); foreach (var _ in Until(() => d.M.Stage == d.Job.Stages.Count - 1 || d.M.Over, 25)) { Quiet(); yield return .1; } Go(d.Job.Stages[^1].Goals[0].At); foreach (var _ in Until(() => d.Over, 6)) yield return .1; yield return .2; int won = g.Save.Money - money; g.Hud.Close();
                Check($"{n} : partage payé une fois, plan rangé", d.M.State == Run.Won && won > 6000 && won < d.Job.Pay * 1.2f && g.Duty == null && g.Save.Plan == null && g.Save.HeistsDone > 0, $"{d.M.State} {d.M.Why} {won:N0} $ sur {d.Job.Pay:N0}");
            }
            // Échec : à terre pendant le coup.
            Quiet(); g.Save.Robbed.Clear(); g.Save.Plan = Heist.Fresh(Gig.Bank, 5); g.Save.Plan[3] = 1; g.Heists.Start(); yield return 5; var f = g.Duty; g.Player.Hurt(500); yield return .5; Check("à terre : le coup est perdu, le plan reste", f != null && f.M.State == Run.Lost && g.Duty == null && g.Save.Plan != null, f?.M.Why ?? "pas commencé"); g.Exits[0].Go(); yield return .5; g.SaveNow(true); SaveFile.Flush(); var again = SaveFile.Load(); again.Sanitize(); Check("le plan est sauvegardé", again.Plan != null && again.Plan.SequenceEqual(g.Save.Plan) && again.HeistsDone == g.Save.HeistsDone);
            // Travail de préparation : le matériel.
            Calm(); Quiet(); g.Heists.Board(); g.Hud.Close(); g.Heists.Gather(Heist.Prep.Gear); yield return .2; var steps = g.Runner.Active; if (steps != null) { Go(steps.Steps[0].At); yield return 1; Take("regent", steps.Steps[1].At, 0); yield return 1.5; } Check("préparation : le matériel se rapporte", steps != null && g.Runner.Active == null && g.Heists.Has(Heist.Prep.Gear), g.Runner.Active?.Title ?? "");
        }
    }
}
