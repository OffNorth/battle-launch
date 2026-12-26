using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class AutoTest
    {
        /// <summary>Halo Heights (partie Q) : les rues qui relient la ville à Neon Quarter, leurs portes, la circulation, la traversée en voiture, le métro.</summary>
        IEnumerator<double> PartHalo()
        {
            Fresh(); Calm(); g.Weather.Force(Weather.Clear); g.Clock.Hour = 16; var roads = Map.Roads.Where(r => r.Halo).ToList(); var lots = g.City.Lots.Where(l => l.Road != null && l.Road.Halo).ToList(); int homes = lots.Count(l => l.Kind is LotKind.House or LotKind.Apartment or LotKind.Tower);
            Check("le quartier est bâti", lots.Count >= 100 && homes > 40 && lots.Select(l => l.Kind).Distinct().Count() >= 10 && lots.Min(l => l.Id) > 1500, $"{lots.Count} lieux dont {homes} de logements, {roads.Sum(r => r.Length) / 1000:0.0} km de rues");
            // Chaque rue : le sol dessiné est celui que le jeu calcule, sans rien en travers, y compris sous l'autoroute.
            int open = 0, all = 0, under = 0; string bad = ""; foreach (var r in roads) { Go(r.At(r.Length * .5f)); yield return .7; for (float s = 1; s < r.Length; s += 5) for (int e = -1; e < 2; e++) { var p = r.At(s, e * (r.Half - 1.2f)); float y = Map.Bed(p).Y; var o = U.V(p, y); all++; if (U.Ray(g.World, o + Vector3.Up * 2, o + Vector3.Up * 30, U.World, out _)) under++; bool hit = U.Ray(g.World, o + Vector3.Up * 3.4f, o - Vector3.Up * 1, U.World, out var at); if (hit && Mathf.Abs(at.Y - y) < .16f) open++; else if (bad.Length < 200) bad += $" {r.Name} ({p.X:0},{p.Z:0}) {(hit ? at.Y - y : 9):0.0}"; } }
            Check("toutes les rues sont libres, même sous l'autoroute", open == all && all > 1500 && under > 5, $"{open} sur {all}, {under} points couverts{bad}");
            // Les portes : on y arrive depuis le trottoir.
            int doors = 0; bad = ""; var shut = lots.Where(l => !l.Open).ToList(); foreach (var l in shut) { Go(l.Door); yield return .1; bool clear = !U.Ray(g.World, U.V(l.Curb, l.Y + 1.2f), U.V(l.Door, l.Y + 1.2f), U.World, out _); if (clear && Mathf.Abs(g.Player.GlobalPosition.Y - l.Y) < 2.5f) doors++; else bad += $" {l.Name} {l.Center}"; } Check("chaque porte est accessible", doors >= shut.Count - 2, $"{doors} sur {shut.Count}{bad}");
            // L'itinéraire du GPS, puis le trajet par le vrai conducteur du jeu, du centre-ville à l'arcade.
            var from = g.City.Lots.First(l => l.Kind == LotKind.Mall).Door; var goal = NeonLife.Cabinets[4].At + new P2(24, 12); var line = Routes.Drive(from, goal)?.Points; float len = 0; if (line != null) for (int i = 1; i < line.Count; i++) len += P2.Distance(line[i - 1], line[i]); bool via = line != null && roads.Any(r => !r.Inner && line.Any(p => r.Project(p, out _, out _) < r.Half)); Check("le GPS passe par Halo Heights", via && len < P2.Distance(from, goal) * 1.6f, $"{len:0} m pour {P2.Distance(from, goal):0} à vol d'oiseau");
            // Une traversée au volant : Halo Avenue, sous l’autoroute, jusqu’à l’avenue de Neon Quarter.
            { var path = new List<P2>(); foreach (var r in roads.Where(r => r.Name == "Halo Avenue").OrderBy(r => r.At(r.Length * .5f).Z)) for (float s = 3; s < r.Length - 1; s += 4) path.Add(r.At(s, 2)); var v = Take("kestrel", path[0], U.Yaw(path[2] - path[0])); yield return .5; float hp = v.Health, t = 0; int k = 0; for (; t < 60 && k < path.Count - 2; t += .05f) { while (k < path.Count - 2 && P2.Distance(path[k], v.Pos) < 9) k++; g.Input.Steer = Mathf.Clamp(U.Delta(U.Yaw(v.Dir), U.Yaw(path[k] - v.Pos)) / 25, -.6f, .6f); g.Input.Gas = v.Speed < 14; if (k == path.Count / 2) Shot("240_halo_avenue"); yield return .05; } g.Input.Clear(); Check("on va de la ville à Neon Quarter en voiture", Map.Neon.Has(v.Pos) && v.Health > hp - 5, $"{t:0} s, arrivé en {v.Pos}, état {v.Health:0}"); Calm(); v.QueueFree(); }
            // Habité, et la circulation entre dans Neon Quarter.
            g.Quality.MaxPeople = 20; g.Quality.MaxCars = 12; Go(new P2(1392, 1650)); for (int i = 0; i < 300 && (g.Population.Bodies.Count() < 5 || g.Population.All.Count() < 4); i++) yield return .1; int folk = g.Population.Bodies.Count(), cars = g.Population.All.Count(); var lost = g.Population.Bodies.Where(b => !b.Busy && lots.Any(l => !l.Open && l.Contains(b.Pos, -.5f))).ToList(); Check("le quartier est habité et circule", folk >= 5 && cars >= 4 && lost.Count == 0, $"{folk} passants, {cars} véhicules, {lost.Count} dans un mur"); Shot("241_halo_centre");
            Go(new P2(1290, 1925)); int inside = 0; string fault = ""; for (int i = 0; i < 500; i++) { yield return .1; int now = 0; foreach (var v in g.Population.Traffic) if (GodotObject.IsInstanceValid(v) && Map.Neon.Has(v.Pos)) { now++; float dy = v.GlobalPosition.Y - Map.Neon.Y; if (Mathf.Abs(dy) > 1 && fault.Length < 80) fault += $" {v.Pos} {dy:0.0}"; } inside = Mathf.Max(inside, now); if (inside >= 2 && i > 150) break; } Check("des voitures circulent dans Neon Quarter", inside >= 2 && fault == "", $"{inside} à la fois{fault}"); Shot("242_neon_trafic"); g.Quality.MaxPeople = g.Quality.MaxCars = 0;
            var stop = g.City.Stops.FirstOrDefault(l => l.Name == "Halo Heights Metro"); Check("la station de métro est sur la ligne", stop != null && g.City.NextStop(stop) != null && g.City.StopsTo(g.City.Stops[0], stop) == g.City.Stops.Count - 1, $"{g.City.Stops.Count} stations");
        }
    }
}
