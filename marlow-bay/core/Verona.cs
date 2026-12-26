using System;

namespace MarlowBay.Core
{
    /// <summary>
    /// Little Verona, au sud de Rustwater : un quartier de brique et sa pizzeria. Ses rues font partie du réseau (circulation, passants, itinéraires) ;
    /// ses immeubles viennent d'un modèle préparé par tools/assets/verona.py, et chaque commerce du modèle est un lieu du jeu.
    /// </summary>
    public static partial class Map
    {
        /// <summary>Emprise du quartier. Elle n'est pas dans `Fields` : ces terrains-là sont hors du réseau de rues, celui-ci est fait de rues.</summary>
        public static readonly Field Verona = new Field { Name = "Little Verona", Kind = Grounds.Brick, Center = new P2(-1090, -140), W = 250, D = 340, Y = 4, Flat = 3, Blend = 42 };
        public static bool InVerona(P2 p, float margin = 0) => Verona.Has(p, margin);
        /// <summary>Rues du quartier, puis la route qui l'attache à celle de Rustwater. Posées en dernier : rien d'autre ne change de numéro.</summary>
        static void VeronaRoads()
        {
            int roads = Roads.Count; var c = Verona.Center; const float W = -98.6f, M = -3.3f, E = 90.7f; void Line(RoadClass k, string name, float x0, float z0, float x1, float z1) => Path(k, name, c.X + x0, c.Z + z0, c.X + x1, c.Z + z1); const RoadClass S = RoadClass.Street;
            Line(S, "Tessaro Street", W, 137.2f, E, 137.2f); Line(S, "Ferro Street", W, -142.3f, E, -142.3f); Line(S, "Basil Street", W, 137.2f, W, -142.3f); Line(S, "Olive Street", E, 137.2f, E, -142.3f); Line(RoadClass.Avenue, "Verona Avenue", M, 137.2f, M, -142.3f); Line(S, "Lucia Street", W, 45.4f, E, 45.4f); Line(S, "Campana Street", W, -49.9f, E, -49.9f);
            Path(RoadClass.Track, "Verona Road", -900, 60, -884, 0, -888, -70, -908, -140, -934, -184, -962, -192.6, -975, -192.6, -986, -192.4, c.X + E, c.Z - 49.9f); for (int i = roads; i < Roads.Count; i++) if (Roads[i].Name == "Rustwater Road") Roads[i].Late = true; else Roads[i].Last = true;
        }
    }
    public sealed partial class City
    {
        /// <summary>La pizzeria meublée du modèle.</summary>
        public Lot Pizzeria;
        /// <summary>Les commerces du quartier, ajoutés après tous les autres lieux. Leurs murs sont dans le modèle (`Built`).</summary>
        void Verona()
        {
            var c = Map.Verona.Center; int n = 0; foreach (var (x, z, w, d, h, face, door, kind, name) in VeronaData.Shops)
            {
                var l = new Lot { Kind = kind, Name = name, Center = c + new P2(x, z), W = w, D = d, H = h, Built = true, Front = face == 0 ? new P2(0, 1) : face == 1 ? new P2(1, 0) : face == 2 ? new P2(0, -1) : new P2(-1, 0) }; n++;
                // Aucun ne tombe sur la carte du burger (reste 1 par 3) ; les tables italiennes servent la carte de la pizzeria.
                l.Style = kind == LotKind.Restaurant && !name.StartsWith("Jade") && !name.StartsWith("Lucky") && !name.StartsWith("Red") ? Menus.Pizza : n * 3 + (n % 2) * 2; float side = l.Local(c + (face % 2 == 0 ? new P2(door, z) : new P2(x, door))).X; l.Door = l.At(side, d * .5f + 1);
                Road r = null; float s = 0, off = 0, best = 1e9f; foreach (var o in Map.Roads) { if (o.Wave != 3) continue; float q = o.Project(l.Door, out float t, out float e); var v = o.Along(t); if (q < best && Math.Abs(v.X * l.Front.X + v.Z * l.Front.Z) < .3f) { best = q; r = o; s = t; off = e; } } /* la rue qui longe la façade, pas celle qui y arrive de face */ s = Math.Max(r.TrimA + 1.5f, Math.Min(r.Length - r.TrimB - 1.5f, s)); /* jamais dans un carrefour */ l.Road = r; l.S = s; l.Side = off < 0 ? -1 : 1; l.Setback = Math.Max(0, Math.Abs(off) - 1 - r.Half - r.Walk); l.Curb = r.At(s, l.Side * (r.Half + r.Walk * .5f)); l.Stop = r.At(s, l.Side * r.Lane(0)); l.Y = Map.Look(l.Curb).Y; Add(l); if (name == "Nonna Lucia") Pizzeria = l;
            }
        }
    }
}
