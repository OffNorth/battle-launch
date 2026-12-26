using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class AutoTest
    {
        /// <summary>Saisons (partie L) : neige en altitude seulement, route glissante, pneus d'hiver, flocons, circulation qui tient la route.</summary>
        IEnumerator<double> PartSeasons()
        {
            Fresh(); Calm(); g.Clock.Hour = 13; Seasons.Share(null); yield return .2; Check("premier jour : l'été, aucune neige", Seasons.Now == 0 && Seasons.Cover(105) == 0 && Seasons.Gold == 0); float gone = 0, spun = 0; var road = Map.Roads.First(r => r.Name == "Tarn Road"); float s0 = 0; { float best = 9e9f; for (float s = 20; s < road.Length - 130; s += 4) { float turn = 0; for (float q = 0; q < 110; q += 10) turn += Mathf.Abs(U.Delta(U.Yaw(road.Dir(s + q)), U.Yaw(road.Dir(s + q + 10)))); if (road.Level(s) > 52 && road.Level(s + 110) > 52 && turn < best) { best = turn; s0 = s; } } }
            IEnumerable<double> Stop(string kit) { g.World.LoadAround(road.At(s0 + 40), 220); var v = Take("kestrel", road.At(s0, 1.8f), U.Yaw(road.Dir(s0)), road.Level(s0)); if (kit != "") v.Fit(Studio.Recipe(v.Stock, kit)); yield return .5; g.Input.Clear(); v.LinearVelocity = -v.GlobalBasis.Z * 17; yield return .1; var a = v.Pos; float yaw = U.Yaw(v.Dir); for (float t = 0; t < 12 && v.Speed > .6f; t += .05f) { g.Input.Brake = v.Forward > 1.6f; g.Input.Handbrake = v.Forward <= 1.6f; yield return .05; } gone = P2.Distance(a, v.Pos); spun = Mathf.Abs(U.Delta(yaw, U.Yaw(v.Dir))); g.Input.Clear(); g.Player.Exit(); v.QueueFree(); yield return .2; }
            foreach (var x in Stop("")) yield return x; float dry = gone; Seasons.Share(2.5f); yield return .3; g.Player.Teleport(U.V(road.At(s0), road.Level(s0) + .1f)); yield return .3; Check("en hiver, la neige couvre la montagne, pas la ville ni les salles", Seasons.Now == 2 && Seasons.Cover(road.Level(s0)) > .95f && Seasons.Cover(12) == 0 && Seasons.Cover(330) == 0, $"col à {road.Level(s0):0} m, neige dès {Seasons.Line:0} m"); Shot("240_col_hiver");
            foreach (var x in Stop("")) yield return x; float snow = gone; foreach (var x in Stop("Tyres4")) yield return x; float winter = gone; Check("freiner sur la neige est plus long, les pneus d'hiver aident", snow > dry * 1.3f && winter < snow * .85f && winter > dry * .9f, $"été {dry:0} m, neige {snow:0} m, pneus d'hiver {winter:0} m");
            g.Weather.Force(Weather.Rain); g.Player.Teleport(U.V(road.At(s0), road.Level(s0) + .1f)); g.Cam.Snap(g.Player); for (int i = 0; i < 80; i++) g.Weather.Tick(.05f); yield return 1.5; bool flakes = g.Env.Snowing; Shot("241_neige_tombe"); Go(City.Start); yield return .6; Check("il neige là-haut, il pleut en ville", flakes && !g.Env.Snowing && g.Weather.Rain > .3f); g.Weather.Force(Weather.Clear);
            // La circulation monte et descend sans quitter la route.
            {
                NoTraffic(); g.Quality.MaxPeople = 0; var pass = Map.Raven; float worst = -9; int home = 0; var run = new List<(Vehicle v, P2 to)>(); float a = pass.Length * .35f, b = pass.Length * .6f; g.World.LoadAround(pass.At((a + b) * .5f), 320); g.Player.Teleport(U.V(pass.At((a + b) * .5f, pass.Half + 3), U.GroundY(pass.At((a + b) * .5f, pass.Half + 3)) + .1f));
                foreach (bool up in new[] { true, false }) { float s = up ? a : b, e = up ? b : a, side = up ? pass.Lane(0) : -pass.Lane(0); var from = pass.At(s, side); var to = pass.At(e, side); var dir = up ? pass.Dir(s) : pass.Dir(s) * -1; var v = g.Population.Spawn(up ? "minnow" : "regent", 2, from, U.Yaw(dir), pass.Level(s)); v.SetRail(Routes.Drive(from, to, dir, pass.Level(s))); v.Crew(3); g.Population.Traffic.Add(v); run.Add((v, to)); }
                for (float t = 0; t < 110 && home < 2; t += .1f) { for (int i = run.Count - 1; i >= 0; i--) { var (v, to) = run[i]; if (!IsInstanceValid(v)) { run.RemoveAt(i); continue; } pass.Project(v.Pos, out _, out float d); worst = Mathf.Max(worst, Mathf.Abs(d) - pass.Half); if (P2.Distance(v.Pos, to) < 14) { home++; run.RemoveAt(i); v.QueueFree(); g.Population.Traffic.Remove(v); } } yield return .1; } Check("la circulation monte et descend le col enneigé sans quitter la route", home == 2 && worst < .6f, $"{home} arrivées, {run.Count} en route, au pire {worst:0.0} m du bord"); foreach (var (v, _) in run) if (IsInstanceValid(v)) v.QueueFree();
            }
            Seasons.Share(3.99f); yield return .2; Check("au printemps, elle a fondu", Seasons.Now == 3 && Seasons.Cover(105) < .05f && Seasons.Gold == 0); Seasons.Share(null); yield return .2; Check("la saison suit de nouveau notre calendrier", Seasons.Now == 0); { int day = g.Clock.Day; g.Clock.Day = 8; yield return .3; Check("septième jour passé : l'hiver", Seasons.Now == 2 && Seasons.Line < 60, $"{Seasons.Name}, {Seasons.Line:0} m"); g.Clock.Day = day; }
        }
    }
}
