using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class AutoTest
    {
        /// <summary>Raven Pass (partie A) : la route se tient, le duel se gagne et se perd, le chrono s'enregistre, la circulation s'écarte.</summary>
        IEnumerator<double> PartRaven()
        {
            yield return .5; Calm(); g.Weather.Force(Weather.Clear); g.Clock.Hour = 15; g.Quality.MaxPeople = 0; var r = Map.Raven; float worst = 0, step = 0, far = 0; for (float s = r.TrimA + 4; s < r.Length - r.TrimB - 4; s += 2) { worst = Mathf.Max(worst, Mathf.Abs(Map.Look(r.At(s + 2)).Y - Map.Look(r.At(s)).Y) / 2); foreach (float o in new[] { -3f, 0, 3 }) { var p = r.At(s, o); float q = Mathf.Abs(Map.Look(p).Y - Map.Look(r.At(s)).Y); if (q > step) { step = q; far = s; } } } Check("le col : pente et chaussée régulières", worst < .2f && step < .35f && r.Length > 1500, $"{r.Length:0} m, pente {worst:P0}, écart {step:0.00} m à {far:0}");
            Check("le col relie le village à Ridge Road", Map.Nodes[r.A].Arms.Length == 2 && Map.Nodes[r.B].Arms.Any(a => a.R.Name == "Ridge Road")); Check("deux zones de drift au col, neuf en tout", Map.DriftZones.Length == 9 && Map.DriftZones.Count(z => z.R == r) == 2 && g.Save.Zones.Count == 9);
            foreach (bool climb in new[] { false, true })
            {
                var c = Racing.Courses.First(x => x.Id == (climb ? "ravenup" : "ravendown")); g.World.LoadAround(c.Desk, 150); if (g.Player.Car != null) { g.Player.Car.LinearVelocity = Vector3.Zero; yield return .2; g.Player.Exit(); } Go(c.Desk); yield return .6; Check((climb ? "montée" : "descente") + " : inscription proposée", g.Race.Offer == c && g.Prompt() != "", g.Prompt()); g.Hud.RaceMenu(c); yield return .3; Shot(climb ? "171_montee_menu" : "170_descente_menu"); g.Hud.Close();
                g.Save.RavenBeat = 0; g.Save.RavenDown = g.Save.RavenUp = 0; int cash = g.Save.Money; g.Race.Auto = true; bool go = g.Race.Start(c, false, 0); yield return 2.5; Shot(climb ? "173_grille" : "172_grille"); double w = 0; bool shot = false; while (g.Race.Active && w < 220) { w += .1; if (!shot && g.Race.Mine.Gone > Racing.Span(c) * (climb ? .72f : .3f)) { shot = true; Shot(climb ? "175_lacets" : "174_lacets"); } yield return .1; }
                var me = g.Race.Mine; var foe = g.Race.Field.Count > 1 ? g.Race.Field[1] : null; GD.Print($"      joueur {me?.Gone:0} m en {Racing.Stamp(me?.Time ?? 0)}, {foe?.Name} {foe?.Gone:0} m, avance {g.Race.Lead:0} m"); Check((climb ? "montée" : "descente") + " : le duel va au bout", go && me != null && me.Done && foe != null && (me.Gone >= Racing.Span(c) - 1 || me.Gone - foe.Gone > 125), $"{w:0} s, adversaire {foe?.Gone:0}"); bool won = g.Save.RavenBeat == 1; Check("gagné : payé et adversaire suivant ; perdu : rien", won ? g.Save.Money >= cash + Map.Rivals[0].Prize : g.Save.Money <= cash + 150, $"{won} {g.Save.Money - cash}"); g.Race.Clear(); yield return .2;
            }
            { var c = Racing.Courses.First(x => x.Id == "ravendown"); Ghost.Erase(); g.Save.RavenDown = 0; g.Race.Start(c, true); double w = 0; while (g.Race.Active && w < 200) { w += .1; yield return .1; } Check("contre la montre : temps enregistré", g.Save.RavenDown > 40 && FileAccess.FileExists("user://ghost_ravendown.bin"), Racing.Stamp(g.Save.RavenDown)); g.Race.Clear(); g.Race.Auto = false; }
            // Perdre : on reste sur la ligne ; le rival s'en va seul.
            { var c = Racing.Courses.First(x => x.Id == "ravendown"); int beat = g.Save.RavenBeat, cash = g.Save.Money; g.Race.Start(c, false, 4); double w = 0; bool alone = false; while (g.Race.Active && w < 170) { w += .1; if (g.Race.Mine != null) { var v = g.Race.Mine.V; v.Throttle = 0; v.BrakeInput = 1; } if (g.Race.Field.Count > 1 && g.Race.Field[1].Done) { alone = true; break; } yield return .1; } Check("rester sur place : le rival gagne, rien n'est payé", alone && g.Race.Place == 2 && g.Save.RavenBeat == beat && g.Save.Money <= cash, $"{w:0} s, actif {g.Race.Active}, {string.Join(" / ", g.Race.Field.Select(f => $"{f.Name} {f.Gone:0} fini {f.Done} hors {f.Out} épave {IsInstanceValid(f.V) && f.V.Wrecked}"))}"); g.Race.Quit(null); g.Race.Clear(); yield return .2; }
            // La circulation s'écarte pour le duel.
            { var p = r.At(r.Length * .5f); g.World.LoadAround(p, 120); Go(r.At(r.Length * .3f)); var v = g.Population.Spawn("minnow", 1, p, U.Yaw(r.Dir(r.Length * .5f))); g.Population.Traffic.Add(v); yield return .2; g.Population.Sweep(Map.RavenUp, g.Player.Pos, 70, Array.Empty<Vehicle>()); yield return .2; Check("la route se libère", !IsInstanceValid(v) || v.IsQueuedForDeletion()); }
            g.Clock.Hour = 22; foreach (var (n, s, h) in new[] { ("176_nuit_bas", 40f, 2.4f), ("177_lacet", r.Length - 640, 26f), ("178_haut", r.Length - 60, 2.4f) }) { if (n == "177_lacet") g.Clock.Hour = 16; var p = r.At(s, r.Half + 1); g.World.LoadAround(p, 200); Go(p); g.Hud.Cover(true); g.Cam.Held = true; var eye = U.V(p, U.GroundY(p) + h); var to = n == "177_lacet" ? r.At(s + 130) : n == "178_haut" ? Map.RavenDesk(false) : Map.RavenDesk(true); var aim = U.V(to, U.GroundY(to) + 1.5f); g.Cam.GlobalTransform = new Transform3D(Basis.LookingAt(aim - eye, Vector3.Up), eye); g.Cam.Fov = 60; yield return 1.5; Shot(n); g.Cam.Held = false; g.Hud.Cover(false); }
        }
    }
}
