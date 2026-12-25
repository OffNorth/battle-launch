using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class AutoTest
    {
        /// <summary>Créateur de personnage (partie b) : chaque choix se voit, se paie une fois, se garde ; armoire, barbier, boutique.</summary>
        IEnumerator<double> PartSelf()
        {
            yield return .5; Calm(); g.Weather.Force(Weather.Clear); g.Clock.Hour = 12; g.Save.Money = 50000; var look = g.Player.Look; Go(new P2(-300, -20)); yield return .4;
            // Chaque choix de chaque trait donne un personnage entier, et chaque trait change le modèle.
            string bad = "", same = ""; int made = 0; foreach (int sex in new[] { 0, 1 }) foreach (var row in Self.Rows)
            {
                var m = Self.Clean(null); m[0] = sex; m[(int)Trait.Hat] = row.Id == Trait.HatTone ? 1 : 0; m[(int)Trait.Bag] = row.Id == Trait.BagTone ? 1 : 0; if (row.Id == Trait.HairTone) m[(int)Trait.Hair] = 1; m = Self.Clean(m); var seen = new HashSet<string>(); for (int v = 0; v < row.Count; v++) { if (!Self.Fits(m, row.Id, v)) continue; var k = new List<int>(m); k[(int)row.Id] = v; k = Self.Clean(k); if (k[(int)row.Id] != v) bad += $" {row.Name}:{v} refusé"; try { look.WearMe(k); made++; if (!look.Dressed) bad += $" {row.Name}:{v} vide"; } catch (Exception e) { bad += $" {row.Name}:{v} {e.GetType().Name}"; } seen.Add(look.Mark); } if (row.Id != Trait.Sex && seen.Count > 0 && seen.Count < Enumerable.Range(0, row.Count).Count(v => Self.Fits(m, row.Id, v))) same += $" {row.Name}({seen.Count})"; yield return .02;
            }
            Check("chaque choix donne un personnage entier", bad == "" && made > 250, $"{made} allures{bad}"); Check("chaque choix se distingue des autres", same == "", same);
            // Création : ouverture, essai, départ.
            g.Save.Wardrobe.Clear(); g.Save.Made = false; var d = Dresser.Open(g, Dresser.Place.New, "Body"); yield return .3; d.Try(Trait.Sex, 1); d.Try(Trait.Hair, 9); d.Try(Trait.Tattoo, 3); d.Try(Trait.Height, 4); bool held = g.Cam.Held && g.Player.Scripted; int cash = g.Save.Money; d.Keep(); yield return .3; Check("créateur : on compose, c'est gratuit, on joue", held && g.Save.Made && g.Save.Me[(int)Trait.Hair] == 9 && g.Save.Money == cash && !g.Cam.Held && !g.Player.Scripted && Dresser.Now == null, $"{held} {g.Save.Made} {g.Cam.Held} {g.Player.Scripted}");
            var at = g.Player.Pos; g.Input.Move = new Vector2(0, -1); yield return 1.2; g.Input.Move = Vector2.Zero; Check("après le créateur, on marche", P2.Distance(at, g.Player.Pos) > 1, $"{P2.Distance(at, g.Player.Pos):0.0} m");
            // Boutique et barbier : prix, refus sans argent, annulation.
            var inn = g.Inn; foreach (var (kind, tab, t, v) in new[] { (LotKind.Clothes, "Clothes", Trait.Wear, 5), (LotKind.Barber, "Hair", Trait.Hair, 10) })
            {
                var lot = g.City.Lots.First(l => l.Kind == kind); g.Clock.Hour = 12; Go(lot.Door); bool into = inn.Enter(lot); yield return .4; g.Save.Money = 5; var before = new List<int>(g.Save.Me); d = Dresser.Open(g, tab); d.Try(t, v); int bill = d.Bill; bool no = !d.Keep(); g.Save.Money = 5000; bool yes = d.Keep(); yield return .3; int paid = 5000 - g.Save.Money; d = Dresser.Open(g, tab); d.Try(t, before[(int)t]); int back = d.Bill; d.Leave(); yield return .2;
                Check(kind == LotKind.Clothes ? "boutique : payé une fois, gardé à l'armoire" : "barbier : chaque coupe se paie", into && no && yes && bill > 0 && paid == bill && g.Save.Me[(int)t] == v && (kind == LotKind.Clothes ? back == 0 : back > 0), $"{into} {no} {yes} prix {bill}, payé {paid}, retour {back}"); inn.Leave(); yield return .3;
            }
            // La sauvegarde garde l'allure ; une liste abîmée est remise en ordre.
            g.SaveNow(true); SaveFile.Flush(); var again = SaveFile.Load(); again.Sanitize(); Check("l'apparence est sauvegardée", again.Me.SequenceEqual(g.Save.Me) && again.Made && again.Wardrobe.SequenceEqual(g.Save.Wardrobe)); look.WearMe(new List<int> { 99, -4, 7 }); Check("une apparence abîmée reste portable", look.Dressed); look.WearMe(g.Save.Me);
            // Qualité basse : les mêmes personnes, sans l'ancien modèle.
            int old = g.Save.Quality; g.SetQuality(0); while (g.Busy) yield return .05; yield return .5; int tris = look.Triangles; Check("qualité basse : vrai corps, allégé", look.Dressed && tris > 1500 && tris < 7000, tris + " triangles"); g.SetQuality(old); while (g.Busy) yield return .05; yield return .3; Check("retour en qualité normale", look.Triangles > tris, look.Triangles + " triangles");
        }
    }
}
