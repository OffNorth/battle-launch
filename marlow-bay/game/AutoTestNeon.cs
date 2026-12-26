using System.Collections.Generic;
using System.Linq;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class AutoTest
    {
        /// <summary>Quartier néon et Big Gull (partie I) : route, sol, murs, passants invités, restaurant.</summary>
        IEnumerator<double> PartNeon()
        {
            Fresh(); Calm(); g.Weather.Force(Weather.Clear); g.Clock.Hour = 22; var f = Map.Neon; var c = f.Center; var root = g.World.GetNodeOrNull<Node3D>("Neon"); var blocks = root?.GetChildren().OfType<MeshInstance3D>().ToArray() ?? System.Array.Empty<MeshInstance3D>(); int tris = blocks.Sum(b => ((ArrayMesh)b.Mesh).SurfaceGetArrayIndexLen(0) / 3); var box = blocks.Select(b => b.GlobalTransform * b.GetAabb()).Aggregate(new Aabb(), (a, b) => a.Size == Vector3.Zero ? b : a.Merge(b));
            Check("le quartier est posé, léger et entier", blocks.Length == 12 && tris is > 40000 and < 90000 && box.Size.X > 290 && box.Size.Y > 120 && f.Has(U.P(box.Position), 6) && f.Has(U.P(box.End), 6), $"{blocks.Length} blocs, {tris} triangles, {box.Size}"); Check("il a son nom sur la carte", City.PlaceName(c) == "Neon Quarter");
            var way = Map.Roads.FirstOrDefault(r => r.Name == "Neon Way"); Check("une route goudronnée y mène", way is { Tar: true } && P2.Distance(way.P[^1], f.Road) < 2 && Map.Nodes[way.A].Arms.Length >= 3, $"{way?.Length:0} m, {(way == null ? 0 : Map.Nodes[way.A].Arms.Length)} branches au carrefour");
            // Chaussées libres : sur toute la longueur des rues, le sol est plat, et rien ne barre le passage à hauteur de voiture.
            Go(c); yield return 1; int open = 0, all = 0; string shut = ""; float worst = 0; foreach (var (a, b, h) in Map.NeonStreets) { var d = b - a; float len = d.Length; for (float s = 2; s < len - 2; s += 4) { var p = c + a + d * (s / len); all++; var o = U.V(p, 0); float y = f.Y; bool hit = U.Ray(g.World, new Vector3(o.X, y + 3.2f, o.Z), new Vector3(o.X, y - 1, o.Z), U.World, out var g0); float dy = hit ? Mathf.Abs(g0.Y - y) : 9; worst = Mathf.Max(worst, dy); if (dy < .3f) open++; else shut += $" ({p.X - c.X:0},{p.Z - c.Z:0}) {dy:0.0}"; } }
            Check("les huit rues sont libres et plates", open == all, $"{open} sur {all}, écart {worst:0.00} m{shut}");
            // Les murs arrêtent : depuis l'avenue, des deux côtés, on finit par toucher un immeuble.
            int wall = 0, tried = 0; for (float x = -140; x < 140; x += 10) foreach (int e in new[] { -1, 1 }) { if (Map.NeonStreets.Skip(1).Any(r => Mathf.Abs(r.A.X - x) < 9)) continue; tried++; var p = U.V(c + new P2(x, -1), f.Y + 1.2f); if (U.Ray(g.World, p, p + new Vector3(0, 0, -e * 75), U.World, out _)) wall++; } Check("les immeubles sont solides", wall >= tried * .85f, $"{wall} sur {tried}");
            // Traversée en voiture, de la route d'accès au bout de l'avenue.
            { var v = Take("kestrel", new P2(1105, 1932.2f), 90); yield return .5; float hp = v.Health, y0 = 1e9f, y1 = -1e9f, t = 0; g.Input.Gas = true; for (; t < 45 && v.Pos.X < c.X + 135; t += .05f) { float want = 90 + Mathf.Clamp((v.Pos.Z - 1932.4f) * 3, -15, 15); g.Input.Steer = Mathf.Clamp(U.Delta(U.Yaw(v.Dir), want) / 25, -.5f, .5f); if (v.Speed > 20) g.Input.Gas = false; else g.Input.Gas = true; y0 = Mathf.Min(y0, v.GlobalPosition.Y); y1 = Mathf.Max(y1, v.GlobalPosition.Y); if (Mathf.Abs(v.Pos.X - c.X - 20) < .6f) Shot("210_neon_voiture"); yield return .05; } g.Input.Clear(); Check("on traverse tout le quartier en voiture", v.Pos.X >= c.X + 134 && v.Health > hp - 5, $"{t:0.0} s, arrivé à {v.Pos.X - c.X:0} {v.Pos.Z - c.Z:0}, hauteur {y0:0.0} à {y1:0.0}, état {v.Health:0}"); Calm(); v.QueueFree(); }
            // Les invités vivent ici.
            g.Quality.MaxPeople = 20; Go(new P2(c.X + 26, c.Z - 14), 200); for (int i = 0; i < 40 && g.Population.Staff.Count < 6; i++) yield return .1; yield return 1.5; var staff = g.Population.Staff.ToList(); var stars = staff.Where(a => a.Look.Star).ToList(); var sunk = staff.Where(a => Mathf.Abs(a.GlobalPosition.Y - U.GroundY(a.GlobalPosition)) > .3f).ToList(); Check("les quatre personnages invités s'y promènent", stars.Count == 4 && sunk.Count == 0, $"{stars.Count} invités sur {staff.Count} personnes, {sunk.Count} mal posées"); Shot("211_neon_passants");
            // Un invité au volant et à moto : il tient assis, sans rien qui dépasse du toit.
            { var before = new List<int>(g.Save.Me); string bad = ""; int n = 0; foreach (var suit in Self.Costumes.Where(x => x.Group == "Guests")) foreach (var id in new[] { "minnow", "wasp" }) { g.Player.Look.WearMe(Self.Suit(Self.Clean(null), suit)); var v = Take(id, new P2(c.X + 20, c.Z - 1.4f), 90); yield return .6; if (!g.Player.Look.Star || !g.Player.Look.Dressed) bad += " " + suit.Name + "/" + id; if (id == "wasp") { g.Cam.Yaw = 40; yield return .2; Shot($"212_invite_{n++}"); } g.Player.Exit(); v.QueueFree(); yield return .1; } g.Save.Me = before; g.Player.Look.WearMe(before); Check("les invités conduisent voiture et moto", bad == "", bad); }
            // Big Gull : bornes, places, commande servie à table.
            g.Clock.Advance((13 - g.Clock.Hour + 24) % 24); g.Society.Tick(g.Clock.Total, g.Society.People.Count); g.Save.Money = 500; g.Save.Food = 20; var inn = g.Inn; var lot = g.City.Lots.First(l => l.Kind == LotKind.Restaurant && System.Math.Abs(l.Style) % 3 == 1); Go(lot.Door); inn.Enter(lot); yield return .6; int kinds = inn.Now.GetChildren().OfType<MultiMeshInstance3D>().Count(), places = inn.Now.Chairs.Count; Shot("213_big_gull"); int orders = inn.Now.Spots.Count(s => s.Label == "ORDER"); g.Player.Teleport(inn.Now.ToGlobal(inn.Now.Spots.Last(s => s.Label == "ORDER").At + Vector3.Up * .1f)); yield return .3; bool ask = inn.Prompt() == "ORDER"; inn.Use(); yield return .3; bool menu = g.Hud.MenuOpen; int cash = g.Save.Money; var dish = Menus.For(lot.Kind, lot.Style)[0]; PressMenu(dish.Name); yield return .5;
            Check("Big Gull : la borne prend la commande", kinds >= 16 && places >= 16 && orders == 2 && ask && menu && inn.Held?.Id == dish.Id && g.Save.Money == cash - dish.Price, $"{kinds} meubles, {places} places, {orders} points, {inn.Held?.Name}"); inn.Clear(); yield return .3;
            g.Hud.Credits(); yield return .3; bool named = new[] { "NiloJoe", "Matrix Tent", "maryssoul24", "PepeGames", "mortalityrexotable", "Daniel Zhabotinsky", "ollitei", "Comrade1280" }.All(a => Hud.Authors.Any(x => x.Contains(a))) && g.Hud.MenuOpen; Shot("214_credits"); g.Hud.Close(); Check("les auteurs des modèles sont crédités dans le jeu", named);
        }
    }
}
