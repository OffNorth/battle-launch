using System;

namespace MarlowBay.Core
{
    /// <summary>
    /// Halo Heights : le grand quartier du nord, qui agrandit la ville jusqu'à Neon Quarter. Trois axes partent de Northshore Road et passent sous l'autoroute ;
    /// des transversales les joignent, et un secteur de maisons descend vers la mer à l'est. Tout est posé après le reste : les autres routes et les autres
    /// lieux gardent leur numéro, les vies déjà enregistrées restent justes.
    /// </summary>
    public static partial class Map
    {
        public static bool InHalo(P2 p) => p.X > 1078 && p.X < 1690 && p.Z > 1600 && p.Z < 1846 || p.X > 1052 && p.X <= 1078 && p.Z > 1625 && p.Z < 1846 || p.X > 1498 && p.X < 1700 && p.Z >= 1846 && p.Z < 2052 || p.X > 1000 && p.X < 1166 && p.Z > 1896 && p.Z < 2000;
        /// <summary>Le côté maisons, vers la mer.</summary>
        public static bool HaloHomes(P2 p) => p.X > 1556 && p.Z > 1748;
        static void HaloRoads()
        {
            int roads = Roads.Count; const RoadClass S = RoadClass.Street, A = RoadClass.Avenue; var c = Neon.Center; float z = c.Z - 1.4f, w = c.X - 100.5f, e = c.X + 46.5f;
            Path(A, "Halo Avenue", 1065, 1577, 1085, 1636, 1140, 1702, 1212, 1748, 1254, 1776, 1247, 1794, w, 1818, w, 1850); Path(S, "Lumen Street", 1443, 1519, 1426, 1562, 1400, 1640, 1381, 1716, e, 1780, e, 1850);
            Path(A, "Zenith Avenue", 1560, 1568, 1552, 1634, 1526, 1706, 1515, 1790, 1524, 1862, 1535, 1932.6, 1530, 2012);
            Path(S, "Prism Street", 1103, 1660, 1200, 1645, 1300, 1634, 1402, 1634, 1490, 1630, 1552, 1634); Path(S, "Aurora Street", 1163, 1722, 1240, 1718, 1310, 1710, 1382, 1702, 1470, 1686, 1532, 1690);
            Path(S, "Vega Street", w, 1818, 1300, 1808, e, 1802, 1460, 1794, 1515, 1796); Path(S, "Comet Street", 1252, 1639, 1246, 1717); Path(S, "Orion Street", 1482, 1630, 1474, 1686);
            Path(S, "Corona Drive", 1515, 1796, 1590, 1786, 1640, 1794, 1664, 1846, 1658, 1932, 1634, 1994, 1586, 2020, 1530, 2012); Path(S, "Corona Drive", 1524, 1864, 1600, 1862, 1665, 1868);
            // Dans le quartier néon, les rues suivent l'avenue et deux des rues du modèle ; à l'est, l'avenue débouche sur Zenith Avenue.
            Path(S, "Neon Way", 1184, z, 1477, z); Path(S, "Neon Way", 1477, z, 1535, z, 1660, 1930); Path(S, "Halo Avenue", w, 1850, w, z); Path(RoadClass.Lane, "Lumen Street", e, 1850, e, z);
            for (int i = roads; i < Roads.Count; i++) Roads[i].Halo = true; foreach (var r in Roads) r.Inner = r.Halo && Neon.Has(r.At(r.Length * .5f));
        }
    }
    public sealed partial class City
    {
        /// <summary>Le bâti du quartier, après tous les autres lieux, puis sa station de métro et ses services.</summary>
        void Halo(int seed)
        {
            int first = Lots.Count; foreach (var c in new[] { RoadClass.Avenue, RoadClass.Street }) foreach (var r in Map.Roads) if (r.Class == c && r.Wave == 4 && !r.Inner) for (int side = -1; side <= 1; side += 2) Row(r, side, new Rng(seed + r.Seed * 97 + side));
            void Turn(LotKind k, string name, float h, P2 near) { Lot best = null; float bd = float.MaxValue; for (int i = first; i < Lots.Count; i++) { var l = Lots[i]; if (l.Kind is not (LotKind.Shop or LotKind.Cafe or LotKind.Restaurant) || l.W > 34) continue; float d = P2.Distance(l.Center, near); if (d < bd) { bd = d; best = l; } } best.Kind = k; best.Name = name; best.H = Math.Min(best.H, h); if (k == LotKind.Metro) Stops.Add(best); }
            Turn(LotKind.Metro, "Halo Heights Metro", 6.5f, new P2(1380, 1660)); Turn(LotKind.Clothes, "Halo Threads", 8, new P2(1240, 1700)); Turn(LotKind.Barber, "Zenith Barbers", 8, new P2(1530, 1650)); Turn(LotKind.Garage, "Orion Garage", 8, new P2(1480, 1660));
        }
        static void PlanHalo(Lot l, Rng r, float v, string n)
        {
            var at = l.Road == null ? default : l.Road.At(l.Road.Length * .5f); if (Map.HaloHomes(at)) { if (v < .74f) Set(l, LotKind.House, n + " House", r.Range(12f, 16f), r.Range(10f, 13f), r.Chance(.6f) ? 7 : 4); else if (v < .82f) Set(l, LotKind.Cafe, "Cafe " + n, 18, 14, 5); else if (v < .9f) Set(l, LotKind.Shop, n + " Corner Store", 18, 14, 5); else Set(l, LotKind.Park, n + " Green", 24, 24, 0); return; }
            bool main = l.Road?.Class == RoadClass.Avenue; if (main && v < .26f) Set(l, LotKind.Tower, n + " Tower", 26, 24, r.Range(42f, 88f)); else if (v < .42f) Set(l, LotKind.Apartment, n + " Heights", r.Range(22f, 28f), 20, r.Range(16f, 36f)); else if (v < .53f) Set(l, LotKind.Office, n + " Studios", 28, 22, r.Range(18f, 38f)); else if (v < .64f) Set(l, LotKind.Shop, n + " Electronics", 22, 16, 6); else if (v < .75f) Set(l, LotKind.Restaurant, n + " " + r.Pick(Food), 22, 17, 6);
            else if (v < .82f) Set(l, LotKind.Cafe, "Cafe " + n, 18, 14, 5); else if (v < .88f) Set(l, LotKind.Hotel, n + " Hotel", 26, 20, r.Range(20f, 40f)); else if (v < .91f) Set(l, LotKind.Cinema, "The " + n + " Screen", 30, 24, 12); else if (v < .94f) Set(l, LotKind.Gas, n + " Fuel", 16, 10, 4.5f); else Set(l, LotKind.Park, n + " Square", 28, 26, 0);
        }
    }
}
