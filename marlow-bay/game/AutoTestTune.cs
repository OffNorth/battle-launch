using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class AutoTest
    {
        /// <summary>Préparation (partie t) : chaque pièce se paie, se garde, se voit et change la conduite.</summary>
        IEnumerator<double> PartTune()
        {
            g.Quality.MaxPeople = 0; g.Quality.MaxCars = 0; yield return .5; Calm(); g.Weather.Force(Weather.Clear); g.Save.Slide = false; var inp = g.Input; var f = Map.Airfield; var origin = new P2(f.RunwayX0 + 20, f.RunwayZ); g.World.LoadAround(origin, 250);
            // Toutes les pièces, sur tous les véhicules à moteur : un modèle correct, sans erreur.
            int n = 0, bad = 0; string worst = ""; foreach (var s in Catalog.Vehicles.Where(x => Tuning.Fits(x, Part.Turbo))) { var v = g.Population.Spawn(s.Id, 1, origin, 90); foreach (var p in Tuning.Parts) { if (!Tuning.Fits(s, p.Id) || !Tuning.Shapes(s) && p.Id is not (Part.Turbo or Part.Rims or Part.Height)) continue; for (int i = 1; i < (p.Id is Part.Color or Part.VinylTone ? 2 : p.Options.Length); i++) { var k = Tuning.Clean(s, null); k[(int)p.Id] = i; v.Fit(k); n++; if (v.Got(p.Id) != i || v.Spec.Mass < s.Mass * .8f || v.Spec.Accel <= 0) { bad++; worst = s.Id + " " + p.Id + i; } } } v.QueueFree(); Vehicle.Prune(g.Population.All); yield return 0; }
            Check("chaque pièce se monte sur chaque modèle", bad == 0 && n > 250, $"{n} montages, {bad} mauvais {worst}");
            { var v = g.Population.Spawn("sable", 1, origin, 90); Aabb Box() { Aabb b = default; bool on = false; void Walk(Node x) { if (x is MeshInstance3D { Mesh: { } m } mi && mi.VisibilityRangeEnd is > 40 and < 60 && m is ArrayMesh) { var q = mi.Transform * m.GetAabb(); b = on ? b.Merge(q) : q; on = true; } foreach (var c in x.GetChildren()) Walk(c); } Walk(v); return b; } if (Art.Rich) { var a = Box(); v.Fit(Studio.Recipe(v.Stock, "Body3")); yield return .1; var w = Box(); v.Fit(Studio.Recipe(v.Stock, "Wing3")); yield return .1; var h = Box(); v.Fit(Studio.Recipe(v.Stock, "Height4")); yield return .1; var l = Box(); float Wide(string r) { v.Fit(r == "" ? null : Studio.Recipe(v.Stock, r)); float m = 0; foreach (var c in v.FindChildren("*", "MeshInstance3D", true, false)) if (c is MeshInstance3D { Mesh: ArrayMesh q } mi && !mi.GetParent().IsQueuedForDeletion() && Mathf.Abs(mi.Position.X) < .1f) for (int i = 0; i < q.GetSurfaceCount(); i++) foreach (var p in (Vector3[])q.SurfaceGetArrays(i)[(int)Mesh.ArrayType.Vertex]) if (p.Y is > .12f and < .6f && Mathf.Abs(p.Z) < 2) m = Mathf.Max(m, p.X); return m * 2; } float thin = Wide(""), wide = Wide("Body3"); Check("carrosserie large, aileron haut, caisse basse : visibles", wide > thin + .08f && h.End.Y >= a.End.Y - .01f && l.End.Y < a.End.Y - .07f, $"largeur {thin:0.00} puis {wide:0.00}, toit {a.End.Y:0.00} puis {l.End.Y:0.00}"); } v.QueueFree(); }
            // Mesures : 0 à 100 km/h, freinage, tenue.
            (float go, float stop, float lat) got = default; IEnumerable<double> Measure(string recipe)
            {
                Calm(); var v = Take("sable", origin, 90); if (recipe != "") v.Fit(Studio.Recipe(v.Stock, recipe)); yield return .8; inp.Gas = true; float t = 0; while (v.Speed < 27.8f && t < 20) { t += .02f; yield return .02; } inp.Gas = false; inp.Brake = true; var p = v.Pos; while (v.Speed > .8f && t < 40) { t += .02f; yield return .02; } float stop = P2.Distance(p, v.Pos); inp.Brake = false; float go = t; go = 0; inp.Clear(); g.Player.Exit(); v.QueueFree(); yield return .1;
                v = Take("sable", origin, 90); if (recipe != "") v.Fit(Studio.Recipe(v.Stock, recipe)); yield return .5; inp.Gas = true; while (v.Speed < 27.8f && go < 20) { go += 1 / 60f; yield return 1 / 60.0; } v.LinearVelocity = -v.GlobalBasis.Z * 20; inp.Steer = 1; float best = 0; for (int i = 0; i < 40; i++) { inp.Gas = v.Speed < 20; yield return .05; best = Mathf.Max(best, Mathf.Abs(v.Across)); } inp.Clear(); g.Player.Exit(); v.QueueFree(); yield return .1; got = (go, stop, best);
            }
            foreach (var x in Measure("")) yield return x; var stock = got; foreach (var x in Measure("Swap3+Turbo2+Tyres2+Brakes2+Weight2+Springs2+Diff2")) yield return x; var full = got; Check("la préparation accélère, freine et tient mieux", full.go < stock.go * .75f && full.stop < stock.stop * .95f && full.lat > stock.lat * 1.04f, $"0-100 : {stock.go:0.0} puis {full.go:0.0} s ; arrêt : {stock.stop:0} puis {full.stop:0} m ; tenue : {stock.lat:0.0} puis {full.lat:0.0} m/s²");
            { var v = Take("sable", origin, 90); v.Fit(Studio.Recipe(v.Stock, "Turbo2+Exhaust1")); yield return .3; inp.Gas = true; yield return .4; float a = v.Pressure; yield return 2; float b = v.Pressure; inp.Gas = false; yield return 1; Check("le turbo prend son temps, puis retombe", a < .5f && b > .8f && v.Pressure < .3f, $"{a:0.00}, {b:0.00}, {v.Pressure:0.00}"); inp.Clear(); g.Player.Exit(); v.QueueFree(); }
            // Atelier : essayer, payer, garder, annuler.
            g.Save.Money = 30000; Check("achat d'une Sable", g.Economy.BuyVehicle("sable", 3)); Go(origin); g.Retrieve(g.Save.Vehicles[^1]); yield return 1; var own = g.Population.All.First(x => x.Owned == g.Save.Vehicles[^1]); g.Player.Enter(own); yield return .2; var garage = g.City.Lots.First(x => x.Kind == LotKind.Garage); g.Hud.Shop(garage); Check("l'atelier est proposé au garage", g.Hud.MenuOpen); g.Hud.Close();
            var w2 = Workshop.Enter(g, own); yield return .3; w2.Try(Part.Body, 2); w2.Try(Part.Turbo, 1); yield return .2; int cash = g.Save.Money; Check("essai visible, rien de payé", own.Got(Part.Body) == 2 && g.Save.Money == cash && own.Owned.Parts == null && w2.Bill == 6200, $"{w2.Bill}"); Check("payer garde les pièces", w2.Pay() && g.Save.Money == cash - 6200 && Tuning.Get(own.Owned.Parts, Part.Turbo) == 1); w2.Try(Part.Wing, 3); w2.Run(); yield return .5; w2.Leave(); yield return .3; Check("quitter rend ce qui n'est pas payé", own.Got(Part.Wing) == 0 && own.Got(Part.Body) == 2 && !g.Hud.Covered && !GetTree().Paused);
            g.Save.Money = 10; w2 = Workshop.Enter(g, own); w2.Try(Part.Swap, 3); Check("sans argent, refus", !w2.Pay() && Tuning.Get(own.Owned.Parts, Part.Swap) == 0 && g.Save.Money == 10); w2.Leave(); yield return .2;
            bool done = SaveFile.Write(g.Save); var back = SaveFile.Load(); Check("la préparation est sauvegardée", done && Tuning.Get(back.Vehicles[^1].Parts, Part.Body) == 2 && Tuning.Get(back.Vehicles[^1].Parts, Part.Turbo) == 1); g.Player.Exit(); own.QueueFree();
        }
    }
}
