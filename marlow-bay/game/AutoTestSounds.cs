using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Partie C : les ambiances se dosent selon le lieu, l'heure et la météo, et les pas s'entendent.</summary>
    public sealed partial class AutoTest
    {
        IEnumerator<double> PartSounds()
        {
            var sc = g.Scape; string bad = "";
            foreach (var n in Soundscape.Beds) if (Sfx.Take(n) is not { } s || s.GetLength() < 10) bad += n + " ";
            foreach (var n in new[] { "thunder0", "thunder1", "dog", "crash", "bump", "ignition", "dooropen", "doorshut", "road0", "road1", "road2", "road3", "grass0", "grass1", "grass2", "grass3" }) if (Sfx.Take(n) is not { } s || s.GetLength() < .1) bad += n + " ";
            Check("tous les enregistrements d'ambiance sont là", bad == "", bad);
            void Hour(float h) => g.Clock.Advance((h - g.Clock.Hour + 24) % 24);
            void Sky(Weather w) { g.Weather.Force(w); g.Weather.Tick(1); }
            Sky(Weather.Clear); Hour(12);
            Vector3 Spot(District d) { foreach (var b in g.City.Blocks) if (b.Land && City.DistrictAt(b.Center) == d && U.GroundY(b.Center) > Map.WaterLevel(b.Center) + 1) return U.V(b.Center, U.GroundY(b.Center) + .2f); return g.Player.GlobalPosition; }
            IEnumerable<double> Go(District d) { g.Player.Teleport(Spot(d)); g.Cam.Snap(g.Player); yield return 4; }
            foreach (var w in Go(District.Downtown)) yield return w;
            Check("centre-ville : la rue et la ville dominent le parc", sc.Want("street") > .3f && sc.Want("city") > .3f && sc.Want("park") < sc.Want("street"), $"rue {sc.Want("street"):0.00}, ville {sc.Want("city"):0.00}, parc {sc.Want("park"):0.00}");
            foreach (var w in Go(District.Countryside)) yield return w;
            Check("campagne : les oiseaux, pas la circulation", sc.Want("park") > .3f && sc.Want("street") < .05f, $"parc {sc.Want("park"):0.00}, rue {sc.Want("street"):0.00}");
            Hour(0); yield return 1;
            Check("la nuit, les grillons remplacent les oiseaux", sc.Want("night") > .25f && sc.Want("park") < .05f, $"nuit {sc.Want("night"):0.00}, parc {sc.Want("park"):0.00}");
            Sky(Weather.Storm); yield return 3;
            Check("sous l'orage : pluie et vent, plus de grillons", sc.Want("rain") > .3f && sc.Want("wind") > .3f && sc.Want("night") < .1f, $"pluie {sc.Want("rain"):0.00}, vent {sc.Want("wind"):0.00}, nuit {sc.Want("night"):0.00}");
            Sky(Weather.Clear); Hour(12); yield return 3;
            var door = g.City.Nearest(LotKind.Cafe, g.Player.Pos).Door; g.Player.Teleport(U.V(door, U.GroundY(door) + .1f)); g.Cam.Snap(g.Player); yield return 1; int before = sc.Steps; var from = g.Player.Pos; g.Input.Move = new Vector2(0, -1); yield return 2.5; g.Input.Move = Vector2.Zero;
            Check("les pas s'entendent en marchant", sc.Steps - before >= 3, $"{sc.Steps - before} pas, {P2.Distance(from, g.Player.Pos):0.0} m, au sol {g.Player.IsOnFloor()}, vitesse {g.Player.Speed:0.0}");
        }
    }
}
