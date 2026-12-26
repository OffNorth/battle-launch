using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class Population
    {
        readonly List<Actor> bathers = new(); Lot basin; public IReadOnlyList<Actor> Poolside => bathers; public Lot Basin => basin;
        static readonly string[][] ByWater = { new[] { "Water's perfect today.", "One more length, then lunch." }, new[] { "You bring the towels?", "I could get used to this." }, new[] { "Mind the splash!", "Best view in Pearl Cay." }, System.Array.Empty<string>() };
        static readonly string[][] OnSand = { new[] { "Did you bring the sunscreen?" }, new[] { "The water is warm today!" }, new[] { "One more swim, then ice cream." }, System.Array.Empty<string>(), new[] { "Careful, hot sand!" }, System.Array.Empty<string>() };
        /// <summary>Sur le sable, entre les rangées de serviettes : groupes qui discutent, gens allongés, promeneurs au bord de l'eau (x vers la mer, z le long de la plage).</summary>
        static readonly (float x, float z, float turn, string act, float walk)[] Sand = { (3.4f, 0, 90, "talk", 0), (4.6f, 0, 270, "talk", 0), (-4, 1.4f, 90, "lie", 0), (22, -14, 0, "drink", 26), (-4, -8.5f, 90, "lie", 0), (10, 8.5f, 90, "look", 0), (4, 9.6f, 180, "talk", 0), (4.2f, 8, 0, "arms", 0), (24, 16, 0, "look", -24), (3, -8.4f, 90, "lie", 0), (10.5f, -8, 120, "drink", 0), (11.6f, -8.8f, 300, "talk", 0) };
        /// <summary>De jour et par beau temps, des gens en maillot au bord de la piscine de la villa la plus proche.</summary>
        void Bathers()
        {
            bathers.RemoveAll(a => !IsInstanceValid(a) || a.Finished); var me = g.Player.Pos; bool open = g.Quality.MaxPeople > 0 && g.Clock.Hour is > 9.5f and < 19.5f && !g.Society.Raining && g.Player.Aboard is not { IsAir: true }; Lot l = null; if (open) { float best = 85; foreach (var x in g.City.Lots) { if (x.Kind != LotKind.Beach && (x.Kind != LotKind.Villa || x.Yard <= 6)) continue; float d = P2.Distance(Water(x), me); if (d < best) { best = d; l = x; } } }
            if (l == basin && open) return; if (basin != null && (!open || l != null || P2.Distance(Water(basin), me) > 120)) { foreach (var a in bathers) a.Finished = true; bathers.Clear(); basin = null; } if (l == null || basin != null) return; basin = l; if (l.Kind == LotKind.Beach) { Sandy(l); return; } float z = Pool(l), yaw = U.Yaw(l.Front); int n = g.Quality.MaxPeople < 14 ? 2 : 4;
            var spots = new (float x, float z, float turn, string act)[] { (-1.2f, -5.4f, 90, "talk"), (-.1f, -5.4f, 270, "talk"), (3.4f, -5.7f, 0, "lie"), (5, 4.95f, 180, "drink") };
            for (int i = 0; i < n; i++) { var s = spots[i]; var p = l.At(s.x, z + s.z); var a = Cast(Actor.Create(g, 5 + l.Id % 30 + i * 7, false, null)); a.Bathe(new Post(p, p, yaw + s.turn, s.act, null, ByWater[(l.Id + i) % 4])); bathers.Add(a); }
        }
        static P2 Water(Lot l) => l.Kind == LotKind.Beach ? l.Center : l.At(0, Pool(l));
        void Sandy(Lot l)
        {
            float yaw = U.Yaw(l.Front); int n = g.Quality.MaxPeople < 14 ? 5 : g.Quality.MaxPeople < 20 ? 8 : Sand.Length; for (int i = 0; i < n; i++) { var s = Sand[i]; P2 a = l.At(s.x, s.z), b = l.At(s.x, s.z + s.walk); if (U.GroundY(a) < Map.WaterLevel(a) + .1f || U.GroundY(b) < Map.WaterLevel(b) + .1f) { a = l.At(s.x * .5f, s.z); b = l.At(s.x * .5f, s.z + s.walk); } var w = Cast(Actor.Create(g, 5 + l.Id % 30 + i * 7, false, null)); w.Bathe(new Post(a, b, yaw + s.turn, s.act, null, OnSand[(l.Id + i) % OnSand.Length])); bathers.Add(w); }
        }
        /// <summary>Milieu de la piscine, derrière la maison.</summary>
        static float Pool(Lot l) => l.District == District.Cay ? -l.D * .5f - 10 : -17;
    }
}
