using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    public sealed partial class City
    {
        /// <summary>Stations de la ligne circulaire, dans l'ordre où la rame les dessert.</summary>
        public readonly List<Lot> Stops = new List<Lot>();
        static readonly (District D, string Name)[] Loop = { (District.Campus, "Marlow Campus"), (District.Residential, "Orchard Rows"), (District.OldTown, "Old Quay"), (District.Downtown, "Ledger Hill"), (District.Industrial, "The Foundry"), (District.Port, "Gull Harbor"), (District.Nightlife, "Lantern Strip"), (District.Shopping, "Market Mile") };
        /// <summary>
        /// Une station par quartier, dans un petit commerce ou un dépôt proche du centre du quartier. Les lieux gardent leur numéro ;
        /// ceux qu'on peut acheter (le premier de leur genre), les garages loués et les lieux nommés à part ne sont jamais pris.
        /// </summary>
        void Metro()
        {
            foreach (var (d, name) in Loop)
            {
                double x = 0, z = 0; int n = 0; foreach (var l in Lots) if (l.District == d) { x += l.Center.X; z += l.Center.Z; n++; } var mid = new P2((float)(x / Math.Max(1, n)), (float)(z / Math.Max(1, n))); var first = new HashSet<LotKind>(); Lot best = null; float bd = float.MaxValue;
                foreach (var l in Lots)
                {
                    if (l.District != d || first.Add(l.Kind) || GarageAt(l) != null) continue; if (l.Kind != LotKind.Shop && l.Kind != LotKind.Cafe && l.Kind != LotKind.Warehouse && l.Kind != LotKind.Office && l.Kind != LotKind.Factory && l.Kind != LotKind.Restaurant || l.W > 34 || l.W < 9) continue;
                    float q = P2.Distance(l.Center, mid) + (l.Kind == LotKind.Office ? 120 : 0); if (q < bd) { bd = q; best = l; }
                }
                if (best == null) throw new InvalidOperationException("Pas de place pour la station " + name); best.Kind = LotKind.Metro; best.Name = name + " Metro"; best.H = Math.Min(best.H, 6.5f); Stops.Add(best);
            }
        }
        public Lot NextStop(Lot l) { int i = Stops.IndexOf(l); return i < 0 ? null : Stops[(i + 1) % Stops.Count]; }
        /// <summary>Nombre d'arrêts entre deux stations, dans le sens de la rame.</summary>
        public int StopsTo(Lot a, Lot b) { int i = Stops.IndexOf(a), j = Stops.IndexOf(b), n = Stops.Count; return i < 0 || j < 0 ? 0 : (j - i + n - 1) % n + 1; }
    }
}
