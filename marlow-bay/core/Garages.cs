using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>Garage privé à acheter : un vrai bâtiment de la ville, le plus proche du point donné, et ses places.</summary>
    public sealed class GarageSpec { public string Id, Name; public int Price, Slots, Tier; public LotKind Kind; public District District; public P2 Near; }

    /// <summary>Règles des garages privés : achat, places, rangement, véhicules trouvés dans la rue que l'on fait enregistrer à son nom.</summary>
    public static class Garages
    {
        public static readonly GarageSpec[] All =
        {
            new GarageSpec { Id = "orchard", Name = "Orchard Rows Lock-up", Price = 8000, Slots = 2, Tier = 0, Kind = LotKind.House, District = District.Residential, Near = new P2(640, 1190) },
            new GarageSpec { Id = "rust", Name = "Rustwater Shed", Price = 12000, Slots = 3, Tier = 0, Kind = LotKind.House, District = District.Rust, Near = new P2(-1132, 400) },
            new GarageSpec { Id = "foundry", Name = "Foundry Row Garage", Price = 32000, Slots = 4, Tier = 1, Kind = LotKind.Factory, District = District.Industrial, Near = new P2(1505, 250) },
            new GarageSpec { Id = "harbor", Name = "Gull Harbor Depot", Price = 60000, Slots = 6, Tier = 1, Kind = LotKind.Warehouse, District = District.Port, Near = new P2(1882, 376) },
            new GarageSpec { Id = "heron", Name = "Heron Point Coach House", Price = 140000, Slots = 6, Tier = 2, Kind = LotKind.Villa, District = District.Villas, Near = new P2(1960, 1370) },
            new GarageSpec { Id = "cay", Name = "Pearl Cay Collection", Price = 480000, Slots = 8, Tier = 2, Kind = LotKind.Villa, District = District.Cay, Near = new P2(2267, 1015) }
        };
        public static GarageSpec Of(string id) { foreach (var x in All) if (x.Id == id) return x; return null; }
        /// <summary>Ce qui passe la porte : ni bateau, ni avion, ni poids lourd, ni bus.</summary>
        public static bool Takes(VehicleSpec v) => v != null && !v.Flies && v.Class is not (VehicleClass.Boat or VehicleClass.Truck or VehicleClass.Bus);
        public static List<OwnedVehicle> Inside(SaveData s, string id) => s.Vehicles.FindAll(v => v.Garage == id);
        public static int Room(SaveData s, string id) => s.Garages.Contains(id) ? Math.Max(0, Of(id).Slots - Inside(s, id).Count) : 0;
        /// <summary>Papiers d'un véhicule trouvé dans la rue ; 0 : il ne peut pas être enregistré (police, armée, service public).</summary>
        public static int Papers(VehicleSpec v) => Takes(v) && v.Price > 0 ? Math.Max(400, v.Price * 3 / 10) : 0;
        public static bool Buy(Economy e, string id) { var x = Of(id); if (x == null || e.S.Garages.Contains(id) || !e.Spend(x.Price, x.Name)) return false; e.S.Garages.Add(id); return true; }
        public static bool Store(SaveData s, OwnedVehicle o, string id) { if (o == null || !s.Vehicles.Contains(o) || !Takes(Catalog.Vehicle(o.Id))) return false; if (o.Garage == id) return true; if (Room(s, id) < 1) return false; o.Garage = id; return true; }
        /// <summary>Enregistre un véhicule à son nom ; il n'est rangé que s'il reste une place.</summary>
        public static OwnedVehicle Register(Economy e, VehicleSpec v, int paint, string id) { int fee = Papers(v); if (fee == 0 || Room(e.S, id) < 1 || !e.Spend(fee, "Papers for a " + v.Name)) return null; var o = new OwnedVehicle { Id = v.Id, Paint = paint, Garage = id }; e.S.Vehicles.Add(o); return o; }
        /// <summary>Remet une sauvegarde d'aplomb : garages inconnus, places en trop.</summary>
        public static void Clean(SaveData s) { s.Garages ??= new List<string>(); var seen = new HashSet<string>(); s.Garages.RemoveAll(g => Of(g) == null || !seen.Add(g)); foreach (var x in All) { int n = 0; foreach (var v in s.Vehicles) if (v.Garage == x.Id && (!s.Garages.Contains(x.Id) || !Takes(Catalog.Vehicle(v.Id)) || ++n > x.Slots)) v.Garage = null; } foreach (var v in s.Vehicles) if (v.Garage != null && Of(v.Garage) == null) v.Garage = null; }
    }

    public sealed partial class City
    {
        readonly Dictionary<Lot, GarageSpec> locks = new Dictionary<Lot, GarageSpec>(); readonly Dictionary<string, Lot> keeps = new Dictionary<string, Lot>();
        public Lot GarageLot(string id) => keeps.TryGetValue(id, out var l) ? l : null; public GarageSpec GarageAt(Lot l) => l != null && locks.TryGetValue(l, out var x) ? x : null;
        /// <summary>Attribue un bâtiment à chaque garage ; le premier de sa sorte dans un quartier reste au joueur qui achète une propriété.</summary>
        void Lockups() { foreach (var x in Garages.All) { Lot best = null; float bd = float.MaxValue; bool first = true; foreach (var l in Lots) { if (l.Kind != x.Kind || l.District != x.District || l.Open) continue; if (first) { first = false; continue; } if (l.Kind != LotKind.House && l.W < 20) continue; float d = P2.Distance(l.Door, x.Near); if (d < bd) { bd = d; best = l; } } if (best == null) continue; best.Name = x.Name; locks[best] = x; keeps[x.Id] = best; } }
    }
}
