using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>Traits d'un personnage, dans l'ordre où ils sont sauvegardés et envoyés : n'ajouter qu'à la fin.</summary>
    public enum Trait { Sex, Face, Age, Skin, Hair, HairTone, Eyes, Beard, Build, Height, Shoulders, Wear, Print, Top, Legs, Shoes, Hat, HatTone, Glasses, Bag, BagTone, Watch, Tattoo, Legroom, Breed, Hide, Mask }

    /// <summary>Apparence choisie par le joueur : une liste d'indices, un par trait. Tout ce qui se choisit ici se voit sur le personnage.</summary>
    public static class Self
    {
        public sealed class Item { public string Name; public int Price; public Item(string n, int p = 0) { Name = n; Price = p; } }
        /// <summary>Un onglet du créateur ; `Tones` : palette de couleurs au lieu de noms.</summary>
        public sealed class Row { public Trait Id; public string Tab, Name; public Item[] Items; public int[] Tones; public int Count => Tones != null ? Tones.Length : Items.Length; }
        public static readonly int[] Skins = { 0xF6D6B8, 0xF0C8A4, 0xE0AC80, 0xD39C70, 0xC98F65, 0xB57B52, 0x9C6844, 0x8D5A3B, 0x7A4A30, 0x5E3B28, 0x46291B };
        public static readonly int[] HairTones = { 0x17171A, 0x2A1C14, 0x3A2A20, 0x5B3A22, 0x7A4A24, 0x9A4A24, 0xB98A4A, 0xD9B878, 0xC9C9C4, 0x8E9094, 0x6E1F36, 0x1C4664, 0x24573F, 0x4A2F66 };
        public static readonly int[] Cloth = { 0xF2EFE6, 0xE8E1D0, 0xB9B4A8, 0x7C8388, 0x3E4246, 0x1C1F24, 0x7A2430, 0xB8433A, 0xD9552B, 0xE0A030, 0xD9C27A, 0x7FA05A, 0x3F5F4A, 0x2F6F73, 0x3FA6B5, 0x4A7FB0, 0x1E4D8C, 0x26384A, 0x6B4E86, 0xB9A5CF, 0xD58FA6, 0x8A6B4A, 0x5A3E30, 0x6B7A45 };
        static Item[] L(params object[] a) { var r = new Item[a.Length / 2]; for (int i = 0; i < r.Length; i++) r[i] = new Item((string)a[i * 2], (int)a[i * 2 + 1]); return r; }
        static Row R(Trait t, string tab, string name, Item[] items) => new Row { Id = t, Tab = tab, Name = name, Items = items }; static Row T(Trait t, string tab, string name, int[] tones) => new Row { Id = t, Tab = tab, Name = name, Tones = tones };
        /// <summary>Pièces du modèle pour chaque coiffure et chaque vêtement (assets/people.bin).</summary>
        public static readonly string[] HairParts = { null, "short01", "short02", "short03", "short04", "bob01", "bob02", "long01", "ponytail01", "braid01", "afro01" }, WearParts = { "tee", "shirt", "stripe", "sweat", "jacket", "suit", "work", "shorts", "skirt", "sport", "trunks", "swimsuit", "bikini", "army", "guard", "race", "ninja", "cyborg", "galactic", "jupiter", "helios", "robe", "viking", "dinner", "neon", "brawler", "anime", "casual" },
            HatParts = { null, "cap", "fedora", "steel", "net", "moto", "dragon", "sunhat", "xmas", "robe_hood" }, MaskParts = { null, "mask_bandana", "mask_cowl", "mask_gas", "mask_plague", "mask_surgical" },
            /// <summary>Têtes non humaines, dans l'ordre du choix « Species » ; la première est humaine.</summary>
            Breeds = { null, "elf", "grey", "scale", "plate", "feline", "brute", "undead" };
        /// <summary>Couleurs de peau des espèces ; la première garde la couleur du modèle.</summary>
        public static readonly int[] Hides = { 0xE1E1E1, 0xFFFFFF, 0x9AA2AA, 0x6FE07A, 0x3FB6C8, 0x5C8CFF, 0xA06BFF, 0xFF6FB0, 0xFF5A48, 0xFFA83C, 0xF2E055, 0x5A6068 };
        public static readonly Row[] Rows =
        {
            R(Trait.Sex, "Body", "Body type", L("Man", 0, "Woman", 0)), R(Trait.Build, "Body", "Build", L("Slim", 0, "Average", 0, "Strong", 0, "Heavy", 0)), R(Trait.Height, "Body", "Height", L("Short", 0, "Below average", 0, "Average", 0, "Tall", 0, "Very tall", 0)), R(Trait.Shoulders, "Body", "Shoulders", L("Narrow", 0, "Medium", 0, "Broad", 0)), R(Trait.Legroom, "Body", "Legs", L("Short", 0, "Medium", 0, "Long", 0)),
            R(Trait.Face, "Face", "Face", L("Face one", 0, "Face two", 0, "Face three", 0)), R(Trait.Age, "Face", "Age", L("Young", 0, "Middle aged", 0, "Older", 0)), T(Trait.Skin, "Face", "Skin", Skins), R(Trait.Eyes, "Face", "Eyes", L("Brown", 0, "Hazel", 0, "Blue", 0, "Green", 0)),
            R(Trait.Hair, "Hair", "Haircut", L("Shaved", 20, "Crew cut", 25, "Side part", 25, "Tousled", 30, "Swept back", 30, "Bob", 35, "Short bob", 35, "Long", 35, "Ponytail", 30, "Braid", 45, "Afro", 40)), T(Trait.HairTone, "Hair", "Hair colour", HairTones), R(Trait.Beard, "Hair", "Beard", L("Clean shaven", 10, "Stubble", 10, "Short beard", 15, "Full beard", 15)),
            R(Trait.Wear, "Clothes", "Outfit", L("T-shirt", 40, "Shirt", 90, "Striped top", 70, "Sweatshirt", 110, "Jacket", 320, "Suit", 1600, "Overalls", 240, "Shorts", 60, "Skirt", 90, "Sports kit", 120, "Swim trunks", 35, "Swimsuit", 55, "Bikini", 55, "Army fatigues", 380, "Combat gear", 950, "Race suit", 620, "Shadow suit", 700, "Cyborg suit", 5200, "Star trooper", 3400, "Titan armour", 6800, "Sun armour", 7600, "Hermit robe", 260, "Northman mail", 1450, "Dinner jacket", 1900, "Neon detective", 2400, "Red brawler", 1800, "Violet runner", 1500, "City girl", 900)), R(Trait.Print, "Clothes", "Print", L("Plain", 0, "Bay sun", 30, "Chest band", 30, "Checks", 30, "Sailor", 30, "Forest camo", 60, "Desert camo", 60, "Snow camo", 60, "Night camo", 60, "Pixel camo", 60)), T(Trait.Top, "Clothes", "Top colour", Cloth), T(Trait.Legs, "Clothes", "Trouser colour", Cloth), T(Trait.Shoes, "Clothes", "Shoe colour", Cloth),
            R(Trait.Hat, "Extras", "Hat", L("None", 0, "Cap", 45, "Fedora", 140, "Steel helmet", 180, "Netted helmet", 220, "Rider helmet", 260, "Dragon helm", 1250, "Sun helmet", 90, "Party hat", 25, "Robe hood", 60)), T(Trait.HatTone, "Extras", "Hat colour", Cloth), R(Trait.Glasses, "Extras", "Glasses", L("None", 0, "Glasses", 60, "Sunglasses", 120)), R(Trait.Bag, "Extras", "Bag", L("None", 0, "Shoulder bag", 80, "Backpack", 150)), T(Trait.BagTone, "Extras", "Bag colour", Cloth), R(Trait.Watch, "Extras", "Watch", L("None", 0, "Steel watch", 350, "Gold watch", 4200, "Sports watch", 160)), R(Trait.Tattoo, "Extras", "Tattoo", L("None", 0, "Waves", 400, "Bands", 250, "Vines", 450)), R(Trait.Mask, "Extras", "Mask", L("None", 0, "Bandana", 25, "Balaclava", 40, "Gas mask", 210, "Plague doctor", 320, "Surgical", 10)),
            R(Trait.Breed, "Species", "Species", L("Human", 0, "Elf", 0, "Grey visitor", 0, "Reptilian", 0, "Shellback", 0, "Star feline", 0, "Brute", 0, "Undead", 0)), T(Trait.Hide, "Species", "Skin colour", Hides),
        };
        /// <summary>Tenue qui est un personnage entier : visage, coiffure et accessoires viennent avec.</summary>
        public const int FirstGuest = 24; public static bool Guest(List<int> m) => Get(m, Trait.Wear) >= FirstGuest;
        public const int Count = 27;
        public static Row Of(Trait t) { foreach (var r in Rows) if (r.Id == t) return r; return null; }
        public static int Get(List<int> m, Trait t) => m != null && (int)t < m.Count ? m[(int)t] : 0;
        /// <summary>Un choix n'est proposé que s'il se voit : pas de barbe sans homme, pas de jupe sur le modèle homme, une coiffure afro sans chapeau.</summary>
        public static bool Fits(List<int> m, Trait t, int v) => Guest(m) && t is not (Trait.Sex or Trait.Build or Trait.Height or Trait.Shoulders or Trait.Legroom or Trait.Wear or Trait.Watch) ? v == 0 && t is Trait.Hat or Trait.Mask or Trait.Glasses && v == 0 : t switch
        {
            Trait.Beard => v == 0 || Get(m, Trait.Sex) == 0 && Get(m, Trait.Breed) < 2, Trait.Hide => Get(m, Trait.Breed) > 1, Trait.Skin or Trait.Face or Trait.Age => Get(m, Trait.Breed) < 1 || t == Trait.Skin && Get(m, Trait.Breed) == 1, Trait.Hair => v == 0 || Get(m, Trait.Breed) < 2, Trait.Eyes => Get(m, Trait.Breed) != 2, Trait.Glasses => v == 0 || Get(m, Trait.Breed) != 2 && Get(m, Trait.Mask) is 0 or 1 or 5, Trait.Hat => v == 0 || Get(m, Trait.Breed) switch { 2 => v == 9, 5 => false, _ => true } && (v != 9 || Get(m, Trait.Wear) == 21) && (v is not (5 or 6) || Get(m, Trait.Mask) == 0), Trait.Mask => v == 0 || Get(m, Trait.Breed) is 0 or 1 || Get(m, Trait.Breed) is 6 or 7 && v == 1, Trait.Wear => Get(m, Trait.Sex) == 1 ? v is not (2 or 10) : v is not (8 or 9 or 11 or 12) && v < FirstGuest, Trait.HatTone => Get(m, Trait.Hat) is > 0 and not (6 or 8 or 9), Trait.BagTone => Get(m, Trait.Bag) > 0, Trait.HairTone => Get(m, Trait.Hair) > 0 || Get(m, Trait.Beard) > 0,
            // Une couleur n'est proposée que si la tenue la montre.
            Trait.Top => Get(m, Trait.Wear) is not (17 or 18 or 22 or 23), Trait.Legs => Get(m, Trait.Wear) is < 15 or 19 or 20, Trait.Shoes => Get(m, Trait.Wear) is < 16 or 18 or 23,
            Trait.Print => v == 0 || WearParts[Get(m, Trait.Wear)] is "tee" or "sweat" or "shorts" or "shirt" || v > 4 && WearParts[Get(m, Trait.Wear)] is "jacket" or "work" or "army" or "guard" or "ninja" or "robe" or "trunks", _ => true
        };
        /// <summary>Remet une liste (sauvegarde abîmée, joueur distant) dans les choix permis.</summary>
        public static List<int> Clean(List<int> m)
        {
            var r = new List<int>(Count); for (int i = 0; i < Count; i++) { var row = Of((Trait)i); int v = m != null && i < m.Count ? m[i] : (Trait)i is Trait.Height ? 2 : (Trait)i is Trait.Build or Trait.Shoulders or Trait.Legroom ? 1 : 0; r.Add(v < 0 || v >= row.Count ? 0 : v); }
            foreach (var t in new[] { Trait.Wear, Trait.Print, Trait.Beard, Trait.Hair, Trait.Mask, Trait.Hat, Trait.Glasses }) if (!Fits(r, t, r[(int)t])) r[(int)t] = 0; return r;
        }
        static int Near(int[] tones, int rgb) { int best = 0; long d = long.MaxValue; for (int i = 0; i < tones.Length; i++) { long q = 0; for (int s = 0; s < 24; s += 8) { int a = (tones[i] >> s & 255) - (rgb >> s & 255); q += a * a; } if (q < d) { d = q; best = i; } } return best; }
        /// <summary>Allure de départ : les huit personnages d'avant le créateur, dans la tenue achetée.</summary>
        public static List<int> From(int persona, OutfitSpec o)
        {
            // corps, visage, âge, peau, coiffure, teinte, yeux, barbe, carrure, taille
            int[][] p = { new[] { 0, 2, 0, 0xC98F65, 2, 0x2A1C14, 0, 1, 1, 2 }, new[] { 1, 0, 0, 0x8D5A3B, 9, 0x17171A, 0, 0, 1, 2 }, new[] { 0, 0, 0, 0x5E3B28, 10, 0x17171A, 0, 3, 2, 3 }, new[] { 1, 1, 0, 0xE0AC80, 5, 0x17171A, 0, 0, 0, 1 }, new[] { 0, 2, 1, 0xF0C8A4, 4, 0x9A4A24, 2, 3, 3, 2 }, new[] { 1, 2, 1, 0xF0C8A4, 8, 0xB98A4A, 3, 0, 1, 2 }, new[] { 0, 1, 0, 0xE0AC80, 1, 0x17171A, 0, 0, 0, 2 }, new[] { 1, 2, 2, 0xB57B52, 6, 0xC9C9C4, 1, 0, 1, 1 } }; var q = p[Math.Abs(persona) % p.Length];
            var m = Clean(null); void S(Trait t, int v) => m[(int)t] = v; S(Trait.Sex, q[0]); S(Trait.Face, q[1]); S(Trait.Age, q[2]); S(Trait.Skin, Near(Skins, q[3])); S(Trait.Hair, q[4]); S(Trait.HairTone, Near(HairTones, q[5])); S(Trait.Eyes, q[6]); S(Trait.Beard, q[7]); S(Trait.Build, q[8]); S(Trait.Height, q[9]); if (persona is 4 or 6 or 7) S(Trait.Glasses, 1); Dress(m, o); return m;
        }
        /// <summary>Tenue complète toute faite.</summary>
        public static void Dress(List<int> m, OutfitSpec o)
        {
            void S(Trait t, int v) => m[(int)t] = v; bool f = m[0] == 1; S(Trait.Wear, o.Id switch { "suit" or "gala" => 5, "dock" => 6, "courier" or "leather" or "ranger" => 4, "track" => 3, "linen" => f ? 1 : 2, "swim" => f ? 11 : 10, _ => 0 }); S(Trait.Print, o.Id == "surf" ? 1 : 0); S(Trait.Top, Near(Cloth, o.Top)); S(Trait.Legs, Near(Cloth, o.Legs)); S(Trait.Shoes, Near(Cloth, o.Shoes)); S(Trait.Hat, o.Hat < 0 ? 0 : o.Id is "linen" or "ranger" ? 2 : 1); if (o.Hat >= 0) S(Trait.HatTone, Near(Cloth, o.Hat));
        }
        /// <summary>Allures complètes, à mettre en un geste ; chaque pièce garde son prix et reste modifiable ensuite.</summary>
        public sealed class Costume { public string Group, Name; public (Trait Id, int V)[] Set; }
        static Costume K(string group, string name, params (Trait, int)[] set) => new Costume { Group = group, Name = name, Set = set };
        public static readonly Costume[] Costumes =
        {
            K("Army", "Forest infantry", (Trait.Wear, 14), (Trait.Print, 5), (Trait.Shoes, 5), (Trait.Hat, 3), (Trait.HatTone, 23)), K("Army", "Desert patrol", (Trait.Wear, 14), (Trait.Print, 6), (Trait.Shoes, 21), (Trait.Hat, 4), (Trait.HatTone, 10), (Trait.Mask, 1)), K("Army", "Snow scout", (Trait.Wear, 14), (Trait.Print, 7), (Trait.Shoes, 2), (Trait.Hat, 3), (Trait.HatTone, 0), (Trait.Mask, 2)),
            K("Army", "Night raider", (Trait.Wear, 14), (Trait.Print, 8), (Trait.Shoes, 5), (Trait.Hat, 3), (Trait.HatTone, 5), (Trait.Mask, 2)), K("Army", "Pixel ranger", (Trait.Wear, 13), (Trait.Print, 9), (Trait.Shoes, 22), (Trait.Hat, 1), (Trait.HatTone, 23)), K("Army", "Field officer", (Trait.Wear, 13), (Trait.Print, 0), (Trait.Top, 12), (Trait.Legs, 12), (Trait.Shoes, 5), (Trait.Hat, 1), (Trait.HatTone, 6)), K("Army", "Gas squad", (Trait.Wear, 14), (Trait.Print, 0), (Trait.Top, 4), (Trait.Legs, 5), (Trait.Shoes, 5), (Trait.Hat, 3), (Trait.HatTone, 4), (Trait.Mask, 3)),
            K("Aliens", "Grey visitor", (Trait.Breed, 2), (Trait.Hide, 0), (Trait.Wear, 21), (Trait.Top, 17)), K("Aliens", "Green visitor", (Trait.Breed, 2), (Trait.Hide, 3), (Trait.Wear, 18)), K("Aliens", "Reptilian guard", (Trait.Breed, 3), (Trait.Hide, 0), (Trait.Eyes, 0), (Trait.Wear, 19), (Trait.Top, 5), (Trait.Legs, 9)), K("Aliens", "Shellback warlord", (Trait.Breed, 4), (Trait.Hide, 0), (Trait.Eyes, 1), (Trait.Wear, 20), (Trait.Top, 5), (Trait.Legs, 6)),
            K("Aliens", "Star feline", (Trait.Breed, 5), (Trait.Hide, 0), (Trait.Eyes, 0), (Trait.Wear, 18)), K("Aliens", "Violet reptilian", (Trait.Breed, 3), (Trait.Hide, 6), (Trait.Eyes, 3), (Trait.Wear, 17)), K("Aliens", "Brute", (Trait.Breed, 6), (Trait.Hide, 0), (Trait.Eyes, 1), (Trait.Wear, 22)),
            K("Guests", "Neon detective", (Trait.Sex, 1), (Trait.Wear, 24)), K("Guests", "Red brawler", (Trait.Sex, 1), (Trait.Wear, 25)), K("Guests", "Violet runner", (Trait.Sex, 1), (Trait.Wear, 26)), K("Guests", "City girl", (Trait.Sex, 1), (Trait.Wear, 27)),
            K("Heroes", "Titan armour", (Trait.Wear, 19), (Trait.Top, 5), (Trait.Legs, 2), (Trait.Hat, 5), (Trait.HatTone, 5)), K("Heroes", "Sun armour", (Trait.Wear, 20), (Trait.Top, 5), (Trait.Legs, 9), (Trait.Hat, 5), (Trait.HatTone, 9)), K("Heroes", "Cyborg", (Trait.Wear, 17)), K("Heroes", "Shadow", (Trait.Wear, 16), (Trait.Top, 5), (Trait.Mask, 2)), K("Heroes", "Race driver", (Trait.Wear, 15), (Trait.Top, 7), (Trait.Shoes, 5), (Trait.Hat, 5), (Trait.HatTone, 0)), K("Heroes", "Northman", (Trait.Wear, 22), (Trait.Hat, 6), (Trait.Beard, 3)), K("Heroes", "Plague doctor", (Trait.Wear, 21), (Trait.Top, 5), (Trait.Mask, 4)), K("Heroes", "Forest elf", (Trait.Breed, 1), (Trait.Wear, 21), (Trait.Top, 12)), K("Heroes", "Undead", (Trait.Breed, 7), (Trait.Hide, 0), (Trait.Eyes, 3), (Trait.Wear, 5), (Trait.Top, 4), (Trait.Legs, 4), (Trait.Shoes, 5)), K("Heroes", "Gala night", (Trait.Wear, 23), (Trait.Shoes, 5)),
        };
        /// <summary>Met une allure complète : le reste du personnage (visage, taille, coiffure) ne change pas, sauf ce qu'elle remplace.</summary>
        public static List<int> Suit(List<int> m, Costume c) { var r = new List<int>(m); foreach (var t in new[] { Trait.Hat, Trait.Mask, Trait.Glasses, Trait.Bag, Trait.Breed, Trait.Print }) r[(int)t] = 0; foreach (var (t, v) in c.Set) r[(int)t] = v; return Clean(r); }
        /// <summary>Prix des changements : ce que l'on a déjà acheté, et les couleurs, sont gratuits.</summary>
        public static int Cost(List<int> was, List<int> now, List<int> owned) { int t = 0; foreach (var r in Rows) if (r.Tones == null) { int v = now[(int)r.Id]; if (v != was[(int)r.Id] && !Owns(owned, r.Id, v)) t += r.Items[v].Price; } return t; }
        /// <summary>Offre un vêtement ; faux si le joueur l'avait déjà.</summary>
        public static bool Gift(SaveData s, Trait t, int v) { s.Wardrobe ??= new List<int>(); if (Owns(s.Wardrobe, t, v)) return false; s.Wardrobe.Add((int)t * 100 + v); return true; }
        public static bool Owns(List<int> owned, Trait t, int v) => owned != null && owned.Contains((int)t * 100 + v);
        /// <summary>Ce qui se garde dans une armoire ; une coupe de cheveux, elle, se repaie.</summary>
        public static bool Keeps(Trait t) => t is Trait.Wear or Trait.Print or Trait.Hat or Trait.Glasses or Trait.Bag or Trait.Watch or Trait.Tattoo or Trait.Mask;
        public static bool Pay(Economy e, List<int> now) { var s = e.S; int bill = Cost(s.Me, now, s.Wardrobe); if (bill > 0 && !e.Spend(bill, "New look")) return false; foreach (var r in Rows) { int v = now[(int)r.Id]; foreach (int w in new[] { v, s.Me[(int)r.Id] }) if (Keeps(r.Id) && !Owns(s.Wardrobe, r.Id, w)) s.Wardrobe.Add((int)r.Id * 100 + w); } s.Me = new List<int>(now); return true; }
    }
}
