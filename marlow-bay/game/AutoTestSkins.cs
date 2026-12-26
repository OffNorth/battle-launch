using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class AutoTest
    {
        /// <summary>Allures complètes (partie f) : espèces, tenues d'armée, armures, masques, camouflages ; prix, armoire, qualité basse, soldats du fort.</summary>
        IEnumerator<double> PartSkins()
        {
            yield return .5; Calm(); g.Weather.Force(Weather.Clear); g.Clock.Hour = 11; g.Save.Money = 90000; var look = g.Player.Look; Go(new P2(-300, -20)); yield return .4;
            string bad = ""; var marks = new HashSet<string>(); int most = 0; foreach (int sex in new[] { 0, 1 }) foreach (var c in Self.Costumes)
            {
                var m = Self.Clean(null); m[0] = sex; m = Self.Suit(m, c); foreach (var (t, v) in c.Set) if (m[(int)t] != v && !(t == Trait.Beard && sex == 1)) bad += $" {c.Name}:{t}={m[(int)t]}"; if (!Self.Clean(m).SequenceEqual(m)) bad += $" {c.Name}:instable";
                try { look.WearMe(m); if (!look.Dressed) bad += $" {c.Name}:vide"; marks.Add(look.Mark); most = Math.Max(most, look.Triangles); } catch (Exception e) { bad += $" {c.Name}:{e.GetType().Name}"; } yield return .02;
            }
            Check("chaque allure complète se porte telle qu'annoncée", bad == "", bad); Check("toutes les allures sont différentes", marks.Count == 2 * Self.Costumes.Length - Self.Costumes.Count(c => c.Group == "Guests"), $"{marks.Count} sur {2 * Self.Costumes.Length}"); Check("elles restent légères", most < 16000, most + " triangles au plus");
            // Au hasard : aucune combinaison ne casse, même les plus étranges.
            var rng = new Rng(77); int odd = 0; string crash = ""; for (int i = 0; i < 160; i++) { var m = Self.Rows.Select(_ => 0).Concat(Enumerable.Repeat(0, 40)).Take(Self.Count).ToList(); foreach (var r in Self.Rows) m[(int)r.Id] = rng.Range(0, r.Count); m = Self.Clean(m); if (!Self.Clean(m).SequenceEqual(m)) crash += " instable"; try { look.WearMe(m); if (!look.Dressed) crash += $" {string.Join(",", m)}"; odd++; } catch (Exception e) { crash += $" {e.GetType().Name}:{string.Join(",", m)}"; } if (i % 20 == 0) yield return .02; }
            Check("160 mélanges au hasard donnent un personnage entier", crash == "" && odd == 160, crash);
            // Boutique : une allure se paie une fois, puis se remet gratuitement depuis chez soi.
            look.WearMe(g.Save.Me = Self.Clean(null)); g.Save.Wardrobe.Clear(); var lot = g.City.Lots.First(l => l.Kind == LotKind.Clothes); g.Clock.Hour = 12; Go(lot.Door); bool into = g.Inn.Enter(lot); yield return .4; var before = new List<int>(g.Save.Me); var pick = Self.Costumes.First(c => c.Name == "Night raider"); var d = Dresser.Open(g, "Skins"); d.Try(pick); yield return .3; int bill = d.Bill, cash = g.Save.Money; Shot("160_boutique_allures"); bool kept = d.Keep(); yield return .3;
            Check("boutique : l'allure se paie et se garde", into && kept && bill > 500 && cash - g.Save.Money == bill && g.Save.Me[(int)Trait.Wear] == 14 && g.Save.Me[(int)Trait.Print] == 8, $"{into} {kept} prix {bill} payé {cash - g.Save.Money}"); g.Inn.Leave(); yield return .3; g.Save.Me = before; d = Dresser.Open(g, Dresser.Place.Home, "Skins"); d.Try(pick); Check("à la maison elle est gratuite", d.Bill == 0, "" + d.Bill); d.Leave(); yield return .2;
            // Personnages invités : un modèle entier, animé comme les autres ; essayer puis reprendre une tenue ordinaire rend son corps au joueur.
            { g.Save.Me = Self.Clean(null); look.WearMe(g.Save.Me); d = Dresser.Open(g, Dresser.Place.New, "Skins"); string wrong = ""; foreach (var c in Self.Costumes.Where(c => c.Group == "Guests")) { d.Try(c); yield return .1; if (!Self.Guest(d.Plan) || d.Plan[0] != 1 || !look.Dressed || look.Triangles is < 1500 or > 12000) wrong += $" {c.Name} {look.Triangles}"; if (d.Offered(Self.Of(Trait.Hat), 1) || d.Offered(Self.Of(Trait.Hair), 3)) wrong += $" {c.Name}:accessoire"; } d.Try(Self.Costumes[0]); if (d.Plan[0] != 0 || Self.Guest(d.Plan)) wrong += " corps non rendu"; d.Leave(); yield return .2; Check("personnages invités : entiers, sans accessoire en trop, corps rendu après l'essai", wrong == "", wrong); }
            { Human[] row = Line(Self.Costumes.Where(c => c.Group == "Guests").ToArray(), 1); foreach (var (n, clip) in new[] { ("170_invites", null), ("171_invites_marche", "walk"), ("172_invites_course", "run") }) { foreach (var h in row) h.Speed = clip == null ? 0 : clip == "walk" ? 1.5f : 6; yield return 1; Shot(n); } foreach (var h in row) h.QueueFree(); g.Cam.Held = false; g.Hud.Cover(false); g.Player.Look.Visible = true; yield return .1; }
            // Espèce : gratuite, enregistrée ; une ancienne sauvegarde reste humaine.
            d = Dresser.Open(g, Dresser.Place.Home, "Species"); d.Try(Trait.Breed, 3); d.Try(Trait.Hide, 4); yield return .3; Shot("161_especes"); bool free = d.Bill == 0 && d.Keep(); g.SaveNow(true); SaveFile.Flush(); var again = SaveFile.Load(); again.Sanitize(); Check("l'espèce est gratuite et sauvegardée", free && again.Me[(int)Trait.Breed] == 3 && again.Me[(int)Trait.Hide] == 4); Check("une ancienne apparence reste humaine", Self.Clean(new List<int> { 1, 2, 3, 1 })[(int)Trait.Breed] == 0);
            foreach (var (n, at) in new[] { ("162", 0), ("163", 6), ("164", 12), ("165", 18), ("169", 24) }) { var row = Line(Self.Costumes.Skip(at).Take(6).ToArray(), at % 12 == 0 ? 0 : 1); yield return .5; Shot(n + "_allures"); foreach (var h in row) h.QueueFree(); yield return .1; }
            { var row = Line(Enumerable.Range(0, 6).Select(i => new Self.Costume { Name = "e", Set = new[] { (Trait.Breed, i + (i > 0 ? 1 : 0) + (i == 5 ? 1 : 0)), (Trait.Mask, i == 0 ? 3 : 0), (Trait.Eyes, 0) } }).ToArray(), 0, 1); yield return .5; Shot("166_visages"); foreach (var h in row) h.QueueFree(); yield return .1; }
            g.Cam.Held = false; int old = g.Save.Quality; g.SetQuality(0); while (g.Busy) yield return .05; { var row = Line(Self.Costumes.Take(6).ToArray(), 0); yield return .5; int low = row.Max(h => h.Triangles); Check("qualité basse : allégées", low < 8000, low + " triangles"); Shot("167_qualite_basse"); foreach (var h in row) h.QueueFree(); } g.SetQuality(old); while (g.Busy) yield return .05; g.Cam.Held = false; g.Hud.Cover(false); g.Player.Look.Visible = true; look.WearMe(g.Save.Me = Self.Clean(null)); yield return .2;
            { g.Clock.Hour = 13; Go(new P2(600, 1964), 270); yield return 1; g.Garrison.Tick(.1f); var a = g.Garrison.Guards.OrderBy(q => P2.Distance(q.Pos, g.Player.Pos)).FirstOrDefault(); if (a != null) { g.Hud.Cover(true); g.Cam.Held = true; var c = a.GlobalPosition + Vector3.Up * 1.3f; var eye = c - a.GlobalBasis.Z * 2.6f + Vector3.Up * .3f; g.Cam.GlobalTransform = new Transform3D(Basis.LookingAt(c - eye, Vector3.Up), eye); g.Cam.Fov = 45; yield return .3; Shot("168_fort"); g.Cam.Held = false; g.Hud.Cover(false); } }
        }
        /// <summary>Six personnes alignées devant l'objectif.</summary>
        Human[] Line(Self.Costume[] of, int sex, float near = 0)
        {
            g.Player.Look.Visible = false; var at = U.V(new P2(-300, -20)); at.Y = U.GroundY(new P2(-300, -20)); var row = of.Select((c, i) => { var h = Human.Create(g); var m = Self.Clean(null); m[0] = (sex + i) % 2; if (near > 0) m[(int)Trait.Wear] = 1; h.WearMe(Self.Suit(m, c)); float gap = near > 0 ? .52f : .95f; h.GlobalPosition = at + new Vector3((i - 2.5f) * gap, 0, 0); h.GlobalBasis = new Basis(Vector3.Up, Mathf.Pi); return h; }).ToArray();
            g.Hud.Cover(true); g.Cam.Held = true; var eye = at + (near > 0 ? new Vector3(0, 1.6f, 2.4f) : new Vector3(0, 1.25f, 5.2f)); var aim = at + Vector3.Up * (near > 0 ? 1.58f : .95f); g.Cam.GlobalTransform = new Transform3D(Basis.LookingAt(aim - eye, Vector3.Up), eye); g.Cam.Fov = near > 0 ? 40 : 38; return row;
        }
    }
}
