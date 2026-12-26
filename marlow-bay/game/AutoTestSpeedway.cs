using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class AutoTest
    {
        /// <summary>Cape Speedway (partie E) : feux, niveaux, arrêt aux stands, contresens, écart au meilleur tour, coupe en trois manches, abords.</summary>
        IEnumerator<double> PartSpeedway()
        {
            yield return .5; Calm(); g.Quality.MaxPeople = 0; g.Quality.MaxCars = 0; g.Save.RacesWon = 0; g.Save.Money = 9000; var c = Racing.Courses[0]; var w = g.Race; var sites = g.World.Sites; Go(c.Desk, 0); yield return 1; g.Hud.RaceMenu(c); yield return .2; Shot("180_menu"); var texts = g.Hud.FindChildren("*", "Button", true, false).OfType<Button>().Select(b => b.Text).ToList(); g.Hud.Close(); Check("menu : trois niveaux, coupe, chrono", texts.Any(t => t.StartsWith("Club")) && texts.Any(t => t.StartsWith("Legend")) && texts.Any(t => t.StartsWith("Cape Cup")) && texts.Any(t => t.StartsWith("Time trial")), string.Join(" | ", texts));
            // Abords : rien ne dépasse sur la piste.
            { var world = GetWorldHack(); int hits = 0; string at = ""; for (float s = 0; s < c.Loop.Length; s += 3) foreach (float o in new[] { -5.6f, 0, 5.6f }) { var p = c.Loop.At(s, o); g.World.LoadAround(p, 60); var v = U.V(p, U.GroundY(p) + 1); var q = new PhysicsShapeQueryParameters3D { Shape = new BoxShape3D { Size = new Vector3(1.4f, 1, 1.4f) }, Transform = new Transform3D(Basis.Identity, v), CollisionMask = U.World }; foreach (var h in world.IntersectShape(q, 2)) { hits++; at = $"s={s:0} écart {o}"; } } Check("aucun obstacle sur la piste", hits == 0, $"{hits} {at}"); }
            // Feux de départ, niveau Pro.
            g.Save.RacesWon = 3; int cash = g.Save.Money; bool on = w.Start(c, false, 0, 1); var seen = new HashSet<int>(); for (int i = 0; i < 90 && w.Hold; i++) { seen.Add(sites.Lights); yield return .05; } yield return .2; Check("feux : un par un jusqu'à cinq, puis tout s'éteint", on && seen.Contains(1) && seen.Contains(5) && sites.Lit == 0, string.Join(",", seen.OrderBy(x => x))); Check("course Pro : cinq tours, mise de 250", w.Laps == 5 && cash - g.Save.Money == 250, $"{w.Laps} tours, ${cash - g.Save.Money}");
            // Départ, écran géant et écarts.
            w.Auto = true; yield return 14; Shot("181_course"); Check("écran géant et écarts en direct", sites.Board.StartsWith("LAP 1") && w.Gaps() != "", sites.Board.Replace("\n", " / ") + " ; " + w.Gaps()); w.Auto = false;
            // Arrêt aux stands.
            var me = w.Mine.V; me.Punctured = true; me.Health = 40; void Set(P2 p, float yaw) { me.GlobalTransform = new Transform3D(new Basis(Vector3.Up, -Mathf.DegToRad(yaw)), U.V(p, U.GroundY(p) + .1f)); me.LinearVelocity = me.AngularVelocity = Vector3.Zero; me.ResetPhysicsInterpolation(); }
            Set(new P2(-384, -152), 60); g.Input.Clear(); var box = new P2(-285, -143.6f); float far = 1e9f; for (float t = 0; t < 26 && far > 5; t += .05f) { var goal = me.Pos.X < -372 ? new P2(-366, -143.8f) : box; far = P2.Distance(me.Pos, box); g.Input.Steer = Mathf.Clamp(U.Delta(U.Yaw(me.Dir), U.Yaw(goal - me.Pos)) / 22, -1, 1); g.Input.Gas = me.Speed < 11; yield return .05; } g.Input.Clear(); g.Input.Brake = true; foreach (var _ in Until(() => me.Speed < .5f, 4)) yield return .05; g.Input.Clear(); g.Input.Handbrake = true; bool worn = me.Punctured; foreach (var _ in Until(() => !me.Punctured, 6)) yield return .05; Check("stands : on y entre au volant, trois secondes et la voiture est réparée", far < 6 && worn && !me.Punctured && me.Health > 99 && w.Active, $"à {far:0.0} m du box, {me.Pos.X:0};{me.Pos.Z:0.0}, état {me.Health:0}");
            // Et l'on ressort par le bout.
            g.Input.Clear(); float side = 0; for (float t = 0; t < 26; t += .05f) { var goal = me.Pos.X < -174 ? new P2(-166, -144.2f) : me.Pos.Z > -151 ? new P2(-142, -158) : new P2(-90, -158); if (me.Pos.X > -140 && c.Loop.Project(me.Pos, out _, out side) < 5) break; g.Input.Steer = Mathf.Clamp(U.Delta(U.Yaw(me.Dir), U.Yaw(goal - me.Pos)) / 22, -1, 1); g.Input.Gas = me.Speed < 11; yield return .05; } Check("sortie des stands sur la piste", me.Pos.X > -141 && c.Loop.Project(me.Pos, out _, out _) < 5.2f, $"{me.Pos.X:0};{me.Pos.Z:0.0}");
            // Contresens.
            { g.Input.Clear(); g.Hud.Banner(""); c.Loop.Project(me.Pos, out float here, out _); Set(c.Loop.At(here), U.Yaw(c.Loop.Dir(here)) + 180); g.Input.Gas = true; string trace = ""; bool told = false; for (float t = 0; t < 6 && !told; t += .1f) { told = g.Hud.Headline.Contains("Wrong way"); if (trace.Length < 400) trace += $" {me.Speed:0}/{me.Forward:0}/{U.Delta(U.Yaw(c.Loop.Dir(here)), U.Yaw(me.Dir)):0}°"; yield return .1; } g.Input.Clear(); Check("contresens signalé", told, $"actif {w.Active}, titre « {g.Hud.Headline} », vitesse/avance/cap{trace}"); }
            w.Quit(null); w.Clear(); if (g.Player.Car != null) g.Player.Exit(); me.QueueFree(); yield return .3;
            // Chrono : deux tours conduits, l'écart au meilleur s'affiche au second.
            Ghost.Erase(); g.Save.BestLap = 0; w.Auto = true; w.Start(c, true); for (float t = 0; t < 130 && w.Active && w.Mine.Lap < 1; t += .2f) yield return .2; yield return 9; bool gap = g.Ghost.Gap(w.Mine.V.GlobalPosition, out float late); Check("chrono : écart au meilleur tour", gap && Mathf.Abs(late) < 6, $"{late:0.00} s"); w.Quit(null); w.Clear(); me = g.Player.Car; g.Player.Exit(); me.QueueFree(); yield return .3;
            // Coupe : trois manches (raccourcies), points, prix, sauvegarde.
            w.Auto = true; int wins = g.Save.CupsWon; int[] kept = (int[])Racing.CupLaps.Clone(); for (int i = 0; i < 3; i++) Racing.CupLaps[i] = 1; g.Save.CupRound = 0; g.Save.CupPoints.Clear(); cash = g.Save.Money; int paid = 0; string sheet = ""; for (int round = 0; round < 3; round++)
            {
                int m0 = g.Save.Money; bool ok = w.Start(c, false, 0, 0, true); paid += m0 - g.Save.Money; for (float t = 0; t < 130 && w.Active; t += .2f) yield return .2; sheet += $"[{round}:{ok} manche {g.Save.CupRound} points {string.Join("/", g.Save.CupPoints)}] "; if (round == 0) { var back = System.Text.Json.JsonSerializer.Deserialize(System.Text.Json.JsonSerializer.Serialize(g.Save, SaveJson.Default.SaveData), SaveJson.Default.SaveData); back.Sanitize(); Check("coupe gardée dans la sauvegarde", back.CupRound == 1 && back.CupPoints.Count == 8 && back.CupPoints.Sum() >= 30, string.Join("/", back.CupPoints)); w.Auto = false; foreach (var _ in Until(() => g.Hud.MenuOpen, 5)) yield return .1; Shot("182_resultat"); Check("résultat affiché", Labels().Any(x => x.Contains("standings"))); g.Hud.Close(); w.Auto = true; } w.Clear();
            }
            for (int i = 0; i < 3; i++) Racing.CupLaps[i] = kept[i]; w.Auto = false; Check("coupe : une seule mise, remise à zéro après trois manches", paid == Racing.CupFee && g.Save.CupRound == 0 && g.Save.CupPoints.Count == 0, sheet + $"payé ${paid}, coupes {g.Save.CupsWon - wins}");
        }
        IEnumerable<string> Labels() => g.Hud.FindChildren("*", "Label", true, false).OfType<Label>().Where(l => l.IsVisibleInTree()).Select(l => l.Text);
        PhysicsDirectSpaceState3D GetWorldHack() => g.GetWorld3D().DirectSpaceState;
    }
}
