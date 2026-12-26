using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class AutoTest
    {
        /// <summary>Drift (partie j) : gestes isolés sur la piste plate, puis passage noté et tandem à Ebisu Minami, zones sur route.</summary>
        IEnumerator<double> PartDrift()
        {
            var inp = g.Input; g.Quality.MaxPeople = 0; g.Quality.MaxCars = 0; yield return .5; Calm(); g.Weather.Force(Weather.Clear); g.Save.Money = 5000; bool trace = OS.GetCmdlineUserArgs().Contains("--trace"); var f = Map.Airfield; var origin = new P2(f.Center.X - 120, f.RunwayZ);
            Vehicle Ready(string id, float speed) { Calm(); g.World.LoadAround(origin, 250); var v = Take(id, origin, 90); v.LinearVelocity = -v.GlobalBasis.Z * speed; v.AngularVelocity = Vector3.Zero; return v; } void Done(Vehicle v) { inp.Clear(); g.Player.Exit(); v.QueueFree(); }
            g.Save.Slide = true; foreach (string id in new[] { "kestrel", "minnow", "regent" })
            {   // Lancer, tenir, ouvrir, refermer, changer de côté, redresser.
                var v = Ready(id, 15); yield return .15; inp.Gas = true; inp.Steer = -1; inp.Handbrake = true; yield return .35; inp.Handbrake = false; inp.Steer = 0; yield return 1; float Mean = 0; IEnumerable<double> Hold(float steer, float sec) { inp.Steer = steer; float sum = 0; int n = 0; for (float t = 0; t < sec; t += .05f) { if (t > sec * .45f) { sum += v.SlipAngle; n++; } yield return .05; } Mean = sum / n; }
                foreach (var x in Hold(0, 1.2f)) yield return x; float mid = Mean, pace = v.Speed; foreach (var x in Hold(-1, 1.4f)) yield return x; float wide = Mean; foreach (var x in Hold(.35f, 1.2f)) yield return x; float thin = Mean; foreach (var x in Hold(1, 1.6f)) yield return x; float other = Mean; inp.Steer = 0; inp.Gas = false; yield return 1.6; float rest = Mathf.Abs(v.SlipAngle);
                Check($"glisse {id} : le volant choisit l'angle", mid is > 18 and < 38 && wide > mid + 8 && (id == "regent" || thin < mid - 5 && thin > -8 && other < -15) && rest < 9 && pace > 8, $"tenue {mid:0}° à {pace * 3.6f:0} km/h, ouverte {wide:0}°, refermée {thin:0}°, de l'autre côté {other:0}°, redressée {rest:0}°"); Done(v); yield return .1;
            }
            foreach (float at in new[] { 11f, 16f, 22f }) foreach (float st in new[] { 0f, -.5f, -1f })
            {   // Rayon tenu en glisse à vitesse constante.
                var v = Ready("kestrel", at); yield return .1; inp.Gas = true; inp.Steer = -1; inp.Handbrake = true; yield return .3; inp.Handbrake = false; inp.Steer = st; float y0 = 0, turned = 0, path = 0, ang = 0; int n = 0; for (float t = 0; t < 2.4f; t += .05f) { inp.Gas = v.Speed < at; var u = v.LinearVelocity; float y = U.Yaw(new P2(u.X, -u.Z)); if (t > 1) { turned += U.Delta(y0, y); path += v.Speed * .05f; ang += v.SlipAngle; n++; } y0 = y; yield return .05; } GD.Print($"      glisse à {at * 3.6f:0} km/h, volant {st:0.0} : {ang / n:0}°, vitesse {v.Speed * 3.6f:0}, rayon {path / Mathf.DegToRad(Mathf.Max(1, Mathf.Abs(turned))):0} m ({turned:0}°)"); Done(v); yield return .05;
            }
            { g.Save.Slide = false; var v = Ready("kestrel", 15); inp.Gas = true; inp.Steer = 1; yield return 1.5; Check("mode adhérence : la voiture ne part pas", v.Skate == 0 && Mathf.Abs(v.SlipAngle) < 12, $"{v.SlipAngle:0}°"); Done(v); }
            Calm(); Go(Drifting.Desk, 0); yield return 1; Check("bureau d'Ebisu", g.Prompt() == "DRIFT", g.Prompt()); inp.Use(); yield return .4; Check("le menu s'ouvre", g.Hud.MenuOpen); g.Hud.Close();
            foreach (var k in new[] { Drifting.Kind.Solo, Drifting.Kind.Tandem })
            {
                Calm(); int cash = g.Save.Money; g.Drift.Auto = true; var sc = g.Drift.Score; Check(k + " : départ", g.Drift.Start(k) && g.Save.Money == cash - 40 && g.Player.Car != null); float t = 0, on = 0, run = 0, top = 0, wide = 0, gap = 0; int gn = 0; var v = g.Player.Car; while (g.Drift.Active && t < 190) { t += .1f; if (!g.Drift.Hold) { run += .1f; if (sc.On) on += .1f; top = Mathf.Max(top, v.Speed); float off = Map.Minami.Project(v.Pos, out float s, out float side); if (off > Map.MinamiHalf + .5f) wide += .1f; if (g.Drift.Lead is { } l) { gap += P2.Distance(l.Pos, v.Pos); gn++; } if (trace && (int)(run * 10) % 5 == 0) GD.Print($"T {run:0.0} s{s:0} o{side:0.0} v{v.Speed:0.0} a{v.SlipAngle:0} k{v.Skate:0.0} st{v.Steer:0.0} g{v.Throttle:0.0} b{v.BrakeInput:0.0} x{sc.Combo} {sc.Run:0} {sc.Banked:0} h{v.Health:0}" + (g.Drift.Lead is { } m ? $"   LEAD s{(Map.Minami.Project(m.Pos, out float ms, out float mo) >= 0 ? ms : 0):0} o{mo:0.0} v{m.Speed:0.0} a{m.SlipAngle:0} h{m.Health:0} {g.Drift.Rival.Banked:0}" : "")); } yield return .1; }
                g.Drift.Auto = false; Check(k + " : tour bouclé en glisse", g.Drift.Gone > Map.Minami.Length - 13 && on > run * .45f && wide < 6, $"{run:0} s dont {on:0} en glisse, pointe {top * 3.6f:0} km/h, hors piste {wide:0.0} s, état {v.Health:0}, {sc.Clips} cordes, {sc.Turns} transitions{(gn > 0 ? $", écart {gap / gn:0} m" : "")} ; {g.Drift.Verdict}"); Check(k + " : points encaissés", sc.Banked > 1000 && g.Save.DriftRuns > 0 && (k == Drifting.Kind.Tandem ? g.Drift.Rival.Banked > 1000 : g.Save.BestMinami >= sc.Banked)); yield return 1;
            }
            {   // Coup d'embrayage : gaz lâchés un instant, remis volant tourné.
                g.Save.Slide = true; var v = Ready("kestrel", 17); inp.Gas = true; yield return .4; inp.Steer = .35f; inp.Gas = false; yield return .15; inp.Gas = true; float kicked = 0, wide = 0; for (int i = 0; i < 24; i++) { kicked = Mathf.Max(kicked, v.Kick); wide = Mathf.Max(wide, Mathf.Abs(v.SlipAngle)); yield return .05; } Done(v); v = Ready("kestrel", 17); inp.Gas = true; yield return .55; inp.Steer = .35f; float plain = 0; for (int i = 0; i < 24; i++) { plain = Mathf.Max(plain, Mathf.Abs(v.SlipAngle)); yield return .05; } Check("coup d'embrayage : l'arrière décroche", kicked > .2f && wide > plain + 6 && wide < 75, $"{wide:0}° contre {plain:0}° sans"); Done(v);
            }
            {   // Fantôme : premier tour enregistré, rejoué au tour suivant.
                Calm(); Ghost.Erase(); var c = Racing.Courses[2]; g.Race.Auto = true; g.Race.Start(c, true); foreach (var _ in Until(() => g.Race.Mine == null || g.Race.Mine.Lap >= 1, 170)) yield return .05; yield return 4; Check("le fantôme rejoue le meilleur tour", g.Ghost.Shown && g.Ghost.Length > 50 && Map.Touge.Has(U.P(g.Ghost.At), 40) && FileAccess.FileExists("user://ghost_minami.bin"), $"{g.Ghost.Length} points, {g.Ghost.Best:0.0} s"); g.Race.Quit(null); g.Race.Auto = false; yield return .2; Check("et disparaît à la fin", !g.Ghost.Shown);
            }
            { Calm(); g.Save.Money = 1000; Check("championnat : premier duel", g.Drift.Start(Drifting.Kind.Tandem, 1) && g.Drift.Cup == 1 && g.Drift.Foe == "Mags Petrov" && g.Save.Money == 750); yield return .5; g.Drift.Quit(null); Check("meilleurs passages gardés", g.Save.TopRuns.Count >= 2 && g.Save.TopRuns[0] >= g.Save.TopRuns[1]); }
            // Zone de glisse sur route.
            { var z = Map.DriftZones[0]; Calm(); g.Save.Slide = true; Check("neuf zones de glisse", Map.DriftZones.Length == 9, string.Join(", ", Map.DriftZones.Select(q => q.Name))); var at = z.R.At(z.S0 + 5); g.World.LoadAround(at, 200); var v = Take("kestrel", at, U.Yaw(z.R.Dir(z.S0 + 5))); yield return 1; Check("la zone est reconnue", g.Drift.Zone == z, g.Drift.Zone?.Name ?? "aucune"); g.Player.Exit(); v.QueueFree(); yield return .4; Check("et rendue", g.Drift.Zone == null); }
        }
    }
}
