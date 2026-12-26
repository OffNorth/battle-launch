using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>Décoration d'un garage : une option par rayon, et ce qui a déjà été payé (rayon × 16 + option).</summary>
    [Serializable] public sealed class GarageLook { public string Id; public int Floor, Wall, Glow, Prints; public List<int> Bought = new List<int>(); }

    public sealed class DecorRow { public string Name; public (string Name, int Price)[] Options; }

    /// <summary>Rayons, prix et règles de la décoration des garages privés ; et ce qu'un visiteur en ligne en reçoit.</summary>
    public static class Decor
    {
        public static readonly DecorRow[] Rows =
        {
            new DecorRow { Name = "Floor", Options = new[] { ("Original", 0), ("Checkerboard", 1500), ("Red epoxy", 2500), ("Blue epoxy", 2500), ("Oak boards", 3200), ("Brushed steel", 4000) } },
            new DecorRow { Name = "Walls", Options = new[] { ("Original", 0), ("Clean white", 900), ("Night blue", 1200), ("Racing stripe", 1800), ("Red brick", 2000), ("Dark timber", 2600) } },
            new DecorRow { Name = "Neon", Options = new[] { ("None", 0), ("Ice", 1800), ("Pink", 1800), ("Lime", 1800), ("Amber", 1800), ("Violet", 1800) } },
            new DecorRow { Name = "Posters", Options = new[] { ("None", 0), ("Raven Pass", 600), ("Speedway", 600), ("The bay", 600), ("Night city", 600) } }
        };
        public static readonly int[] Tones = { 0, 0x59D8FF, 0xFF4FA8, 0x8CFF5A, 0xFFB03A, 0xA875FF };
        public static GarageLook Of(SaveData s, string id) { var x = s.Decor.Find(q => q.Id == id); if (x == null) s.Decor.Add(x = new GarageLook { Id = id }); return x; }
        public static int Get(GarageLook d, int row) => row == 0 ? d.Floor : row == 1 ? d.Wall : row == 2 ? d.Glow : d.Prints;
        static void Set(GarageLook d, int row, int v) { if (row == 0) d.Floor = v; else if (row == 1) d.Wall = v; else if (row == 2) d.Glow = v; else d.Prints = v; }
        public static bool Has(GarageLook d, int row, int v) => v == 0 || d.Bought.Contains(row * 16 + v);
        /// <summary>Pose une option ; payée la première fois, gratuite ensuite.</summary>
        public static bool Fit(Economy e, string id, int row, int v)
        {
            if (!e.S.Garages.Contains(id) || row < 0 || row >= Rows.Length || v < 0 || v >= Rows[row].Options.Length) return false; var d = Of(e.S, id); if (!Has(d, row, v)) { if (!e.Spend(Rows[row].Options[v].Price, Rows[row].Options[v].Name)) return false; d.Bought.Add(row * 16 + v); } Set(d, row, v); return true;
        }
        public static void Clean(GarageLook d) { d.Bought ??= new List<int>(); for (int r = 0; r < Rows.Length; r++) if (Get(d, r) < 0 || Get(d, r) >= Rows[r].Options.Length) Set(d, r, 0); }
        public static void Clean(SaveData s) { s.Decor ??= new List<GarageLook>(); var seen = new HashSet<string>(); s.Decor.RemoveAll(d => d == null || Garages.Of(d.Id) == null || !seen.Add(d.Id)); foreach (var d in s.Decor) Clean(d); }
    }

    /// <summary>Le garage d'un ami, tel qu'il nous l'a montré : on regarde, rien n'entre dans notre sauvegarde.</summary>
    public sealed class Tour
    {
        public int From; public GarageSpec Spec; public GarageLook Look = new GarageLook(); public readonly List<OwnedVehicle> Cars = new List<OwnedVehicle>();
        static int Index(string id) => Array.FindIndex(Garages.All, x => x.Id == id);
        public static byte[] Knock(string id) => new Packer().U8(Talk.Knock).U8(Index(id)).Done();
        /// <summary>Réponse : garage fermé (`open` faux), ou sa décoration et ses voitures.</summary>
        public static byte[] Pack(SaveData s, string id, bool open)
        {
            var w = new Packer().U8(Talk.Garage).U8(Index(id)).U8(open ? 1 : 0); if (!open) return w.Done(); var d = Decor.Of(s, id); for (int r = 0; r < Decor.Rows.Length; r++) w.U8(Decor.Get(d, r)); var cars = Garages.Inside(s, id); w.U8(cars.Count);
            foreach (var c in cars) { w.U8(Array.FindIndex(Catalog.Vehicles, v => v.Id == c.Id)).U8(c.Paint).U8(c.Parts?.Count ?? 0); if (c.Parts != null) foreach (int p in c.Parts) w.U8(p); } return w.Done();
        }
        /// <summary>Relit la réponse après son numéro ; null si elle est abîmée. `Spec` seul rempli : porte fermée.</summary>
        public static Tour Read(ref Unpacker u, int from, out bool open)
        {
            int at = u.U8(); open = u.U8() == 1; if (u.Bad || at >= Garages.All.Length) return null; var t = new Tour { From = from, Spec = Garages.All[at] }; if (!open) return t; t.Look = new GarageLook { Id = t.Spec.Id, Floor = u.U8(), Wall = u.U8(), Glow = u.U8(), Prints = u.U8() }; Decor.Clean(t.Look); int n = u.U8(); if (u.Bad || n > t.Spec.Slots) return null;
            for (int i = 0; i < n; i++) { int car = u.U8(), paint = u.U8(), k = u.U8(); if (u.Bad || car >= Catalog.Vehicles.Length || k > 40 || !Garages.Takes(Catalog.Vehicles[car])) return null; List<int> parts = null; if (k > 0) { parts = new List<int>(); for (int j = 0; j < k; j++) parts.Add(u.U8()); parts = Tuning.Clean(Catalog.Vehicles[car], parts); } t.Cars.Add(new OwnedVehicle { Id = Catalog.Vehicles[car].Id, Paint = paint % 8, Parts = parts, Garage = t.Spec.Id }); }
            return u.Bad ? null : t;
        }
    }
}
