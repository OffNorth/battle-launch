using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class Population
    {
        readonly List<Actor> bathers = new(); Lot basin; public IReadOnlyList<Actor> Poolside => bathers; public Lot Basin => basin;
        static readonly string[][] ByWater = { new[] { "Water's perfect today.", "One more length, then lunch." }, new[] { "You bring the towels?", "I could get used to this." }, new[] { "Mind the splash!", "Best view in Pearl Cay." }, System.Array.Empty<string>() };
        /// <summary>De jour et par beau temps, des gens en maillot au bord de la piscine de la villa la plus proche.</summary>
        void Bathers()
        {
            bathers.RemoveAll(a => !IsInstanceValid(a) || a.Finished); var me = g.Player.Pos; bool open = g.Quality.MaxPeople > 0 && g.Clock.Hour is > 9.5f and < 19.5f && !g.Society.Raining && g.Player.Aboard is not { IsAir: true }; Lot l = null; if (open) { float best = 85; foreach (var x in g.City.Lots) { if (x.Kind != LotKind.Villa || x.Yard <= 6) continue; float d = P2.Distance(x.At(0, Pool(x)), me); if (d < best) { best = d; l = x; } } }
            if (l == basin && open) return; if (basin != null && (!open || l != null || P2.Distance(basin.At(0, Pool(basin)), me) > 120)) { foreach (var a in bathers) a.Finished = true; bathers.Clear(); basin = null; } if (l == null || basin != null) return; basin = l; float z = Pool(l), yaw = U.Yaw(l.Front); int n = g.Quality.MaxPeople < 14 ? 2 : 4;
            var spots = new (float x, float z, float turn, string act)[] { (-1.2f, -5.4f, 90, "talk"), (-.1f, -5.4f, 270, "talk"), (3.4f, -5.7f, 0, "lie"), (5, 4.95f, 180, "drink") };
            for (int i = 0; i < n; i++) { var s = spots[i]; var p = l.At(s.x, z + s.z); var a = Cast(Actor.Create(g, 5 + l.Id % 30 + i * 7, false, null)); a.Bathe(new Post(p, p, yaw + s.turn, s.act, null, ByWater[(l.Id + i) % 4])); bathers.Add(a); }
        }
        /// <summary>Milieu de la piscine, derrière la maison.</summary>
        static float Pool(Lot l) => l.District == District.Cay ? -l.D * .5f - 10 : -17;
    }
}
