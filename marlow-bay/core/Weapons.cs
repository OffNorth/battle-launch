using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    public sealed class WeaponSpec
    {
        public string Id, Name; public int Price, PackPrice, Pack, Magazine, MaxAmmo, Pellets = 1; public bool Auto, Long;
        /// <summary>Dégâts par projectile, portée (m), dispersion (degrés), délai entre deux tirs et durée de rechargement (s), recul.</summary>
        public float Damage, Range, Spread, Delay, Reload, Kick;
    }
    [Serializable] public sealed class OwnedWeapon { public string Id; public int Loaded, Ammo; }

    /// <summary>Armes du jeu : marques et modèles inventés.</summary>
    public static class Arsenal
    {
        public static readonly WeaponSpec[] All =
        {
            new WeaponSpec { Id = "pistol",  Name = "Harrow 9",       Price = 600,  PackPrice = 40,  Pack = 34, Magazine = 17, MaxAmmo = 204, Damage = 26, Range = 70,  Spread = 1.1f, Delay = .20f, Reload = 1.4f, Kick = .55f },
            new WeaponSpec { Id = "smg",     Name = "Tanaro Hornet",  Price = 2400, PackPrice = 90,  Pack = 64, Magazine = 32, MaxAmmo = 384, Damage = 17, Range = 75,  Spread = 2.1f, Delay = .085f, Reload = 1.7f, Kick = .32f, Auto = true, Long = true },
            new WeaponSpec { Id = "shotgun", Name = "Holt Breakwater", Price = 3200, PackPrice = 80, Pack = 16, Magazine = 7,  MaxAmmo = 84,  Damage = 12, Range = 34,  Spread = 4.4f, Delay = .75f, Reload = 2.2f, Kick = 1.6f, Pellets = 8, Long = true },
            new WeaponSpec { Id = "rifle",   Name = "Orlan Sentinel", Price = 7800, PackPrice = 140, Pack = 60, Magazine = 30, MaxAmmo = 360, Damage = 30, Range = 160, Spread = .8f, Delay = .115f, Reload = 2.0f, Kick = .5f, Auto = true, Long = true },
        };
        public static WeaponSpec Of(string id) { foreach (var w in All) if (w.Id == id) return w; return null; }
        public static int IndexOf(string id) { for (int i = 0; i < All.Length; i++) if (All[i].Id == id) return i; return -1; }
        /// <summary>Tire une balle du chargeur ; faux s'il est vide.</summary>
        public static bool Spend(OwnedWeapon w) { if (w == null || w.Loaded <= 0) return false; w.Loaded--; return true; }
        public static bool CanReload(OwnedWeapon w) => w != null && w.Ammo > 0 && w.Loaded < Of(w.Id).Magazine;
        public static void Reload(OwnedWeapon w) { if (!CanReload(w)) return; int n = Math.Min(w.Ammo, Of(w.Id).Magazine - w.Loaded); w.Loaded += n; w.Ammo -= n; }
        /// <summary>Remet la liste en ordre : armes connues, une fois chacune, munitions dans les limites.</summary>
        public static void Sanitize(List<OwnedWeapon> l)
        {
            var seen = new HashSet<string>(); l.RemoveAll(w => w == null || Of(w.Id) == null || !seen.Add(w.Id)); foreach (var w in l) { var s = Of(w.Id); w.Loaded = Math.Max(0, Math.Min(s.Magazine, w.Loaded)); w.Ammo = Math.Max(0, Math.Min(s.MaxAmmo, w.Ammo)); } l.Sort((a, b) => IndexOf(a.Id).CompareTo(IndexOf(b.Id)));
        }
        /// <summary>Donne une arme, ou ses munitions si on l'a déjà. Faux s'il n'y a plus de place.</summary>
        public static bool Give(SaveData s, string id, int packs = 1)
        {
            var k = Of(id); if (k == null) return false; var w = s.Weapons.Find(x => x.Id == id); if (w == null) { s.Weapons.Add(w = new OwnedWeapon { Id = id, Loaded = k.Magazine, Ammo = 0 }); Sanitize(s.Weapons); s.Weapon = id; w.Ammo = Math.Min(k.MaxAmmo, k.Pack * (packs - 1)); return true; }
            if (w.Ammo >= k.MaxAmmo) return false; w.Ammo = Math.Min(k.MaxAmmo, w.Ammo + k.Pack * packs); return true;
        }
    }
}
