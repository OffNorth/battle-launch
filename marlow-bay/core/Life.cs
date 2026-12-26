using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>Ce que l'on voit dans l'assiette ou le verre.</summary>
    public enum Plate { Cup, Glass, Bottle, Burger, Fish, Soup, Salad, Pasta, Cake, Croissant, Sandwich, Cocktail, Can, Snack, Rice, Pizza }

    /// <summary>Un plat ou une boisson : prix, effet sur la faim, la forme et la santé.</summary>
    public sealed class Dish
    {
        public string Id = "", Name = ""; public int Price, Food, Rest, Health; public Plate Look; public int Rgb;
        public bool Drink => Look is Plate.Cup or Plate.Glass or Plate.Bottle or Plate.Cocktail or Plate.Can;
        public Dish(string id, string name, int price, int food, int rest, int health, Plate look, int rgb) { Id = id; Name = name; Price = price; Food = food; Rest = rest; Health = health; Look = look; Rgb = rgb; }
    }

    public static class Menus
    {
        static readonly Dish[] CafeList = { new Dish("espresso", "Espresso", 3, 2, 16, 0, Plate.Cup, 0x3A2216), new Dish("latte", "Caffe latte", 5, 8, 14, 2, Plate.Cup, 0xB98C62), new Dish("tea", "Green tea", 4, 3, 10, 4, Plate.Cup, 0x9FA84A), new Dish("juice", "Orange juice", 5, 10, 6, 6, Plate.Glass, 0xF29A2E), new Dish("croissant", "Croissant", 4, 18, 2, 4, Plate.Croissant, 0xC98A3E), new Dish("club", "Club sandwich", 9, 40, 4, 15, Plate.Sandwich, 0xE2C48C), new Dish("cake", "Carrot cake", 6, 22, 5, 5, Plate.Cake, 0xC47A3A) };
        static readonly Dish[][] Kitchens =
        {
            new[] { new Dish("fish", "Grilled bay bream", 24, 62, 6, 30, Plate.Fish, 0xC9B79A), new Dish("chowder", "Harbor chowder", 14, 44, 6, 22, Plate.Soup, 0xE9DDBE), new Dish("salad", "Green salad", 11, 26, 4, 18, Plate.Salad, 0x6FA03A), new Dish("cheesecake", "Cheesecake", 9, 24, 4, 6, Plate.Cake, 0xF2E2B8), new Dish("water", "Sparkling water", 3, 2, 5, 4, Plate.Glass, 0xCFE6EC) },
            new[] { new Dish("burger", "House burger", 15, 58, 4, 22, Plate.Burger, 0xB87333), new Dish("pasta", "Tomato pasta", 14, 54, 5, 22, Plate.Pasta, 0xD2452E), new Dish("soup", "Soup of the day", 9, 34, 5, 18, Plate.Soup, 0xD98A2B), new Dish("brownie", "Brownie", 7, 24, 5, 4, Plate.Cake, 0x4A2A1C), new Dish("lemonade", "Lemonade", 4, 8, 7, 4, Plate.Glass, 0xF5E28A) },
            new[] { new Dish("ramen", "Shoyu ramen", 13, 60, 8, 24, Plate.Soup, 0x9C5A2A), new Dish("curry", "Curry rice", 13, 58, 6, 22, Plate.Rice, 0x8A4E1E), new Dish("greens", "Sesame greens", 8, 22, 4, 16, Plate.Salad, 0x4F8A36), new Dish("mochi", "Matcha cake", 7, 22, 6, 5, Plate.Cake, 0x8FAE4A), new Dish("oolong", "Oolong tea", 3, 3, 12, 4, Plate.Cup, 0x8A5A2A) },
        };
        /// <summary>Style des tables italiennes : elles servent la carte de la pizzeria.</summary>
        public const int Pizza = 9000;
        static readonly Dish[] PizzaList = { new Dish("margherita", "Pizza Margherita", 9, 56, 5, 20, Plate.Pizza, 0xD2452E), new Dish("cheese4", "Four Cheese Pizza", 12, 64, 5, 22, Plate.Pizza, 0xF0D28A), new Dish("redpepper", "Red Pepper Pizza", 11, 58, 6, 22, Plate.Pizza, 0xB8382A), new Dish("ragu", "Ragu pasta", 11, 54, 5, 22, Plate.Pasta, 0xA8452E), new Dish("tiramisu", "Tiramisu", 6, 22, 12, 5, Plate.Cake, 0x6A4630), new Dish("lemonsoda", "Lemon soda", 3, 7, 8, 3, Plate.Glass, 0xF5E28A), new Dish("espresso", "Espresso", 2, 2, 16, 0, Plate.Cup, 0x3A2216) };
        static readonly Dish[] BarList = { new Dish("tonic", "Tonic and lime", 6, 3, 9, 2, Plate.Glass, 0xDCEFD0), new Dish("sunset", "Alcohol-free Sunset", 9, 8, 10, 3, Plate.Cocktail, 0xF26A3A), new Dish("cola", "Marlow Cola", 4, 7, 11, 0, Plate.Can, 0xC2342B), new Dish("nuts", "Salted nuts", 5, 16, 1, 3, Plate.Snack, 0xB98A4E) };
        static readonly Dish[] ShopList = { new Dish("roll", "Egg sandwich", 5, 30, 2, 10, Plate.Sandwich, 0xE9D7A0), new Dish("crisps", "Bag of crisps", 3, 16, 0, 0, Plate.Snack, 0xE0A030), new Dish("can", "Marlow Cola", 2, 6, 11, 0, Plate.Can, 0xC2342B), new Dish("coffee", "Canned coffee", 3, 3, 18, 0, Plate.Can, 0x5A3A22), new Dish("spring", "Spring water", 1, 1, 5, 3, Plate.Bottle, 0xBFE0EC) };
        /// <summary>Un plat par son nom court, toutes cartes confondues.</summary>
        public static Dish Find(string id) { foreach (var l in new[] { CafeList, Kitchens[0], Kitchens[1], Kitchens[2], PizzaList, BarList, ShopList }) foreach (var d in l) if (d.Id == id) return d; return null; }
        /// <summary>La carte d'un lieu ; vide s'il ne sert rien.</summary>
        public static Dish[] For(LotKind k, int style) => k switch { LotKind.Cafe => CafeList, LotKind.Restaurant => style == Pizza ? PizzaList : Kitchens[Math.Abs(style) % 3], LotKind.Nightclub or LotKind.Casino or LotKind.Hotel => BarList, LotKind.Shop or LotKind.Market or LotKind.Gas or LotKind.Mall => ShopList, _ => Array.Empty<Dish>() };
        /// <summary>Ce que l'on emporte : consommé tout de suite, debout.</summary>
        public static bool ToGo(LotKind k) => k is LotKind.Shop or LotKind.Market or LotKind.Gas or LotKind.Mall;
    }

    /// <summary>
    /// Faim et forme du joueur, de 0 à 100. Rien ne tue : le ventre vide empêche de guérir, la fatigue raccourcit la course.
    /// </summary>
    public static class Needs
    {
        public const float FoodPerHour = 3.4f, RestPerHour = 3f, Low = 20;
        public static void Tick(SaveData s, float hours, float effort) { s.Food = Clamp(s.Food - hours * FoodPerHour * (1 + effort * .8f)); s.Rest = Clamp(s.Rest - hours * RestPerHour * (1 + effort * .5f)); }
        public static void Take(SaveData s, Dish d, float part) { s.Food = Clamp(s.Food + d.Food * part); s.Rest = Clamp(s.Rest + d.Rest * part); }
        public static void Sleep(SaveData s, float hours) { s.Rest = Clamp(s.Rest + hours * 14); s.Food = Clamp(s.Food - hours * 1.6f); }
        /// <summary>Souffle maximal, et vitesse de guérison.</summary>
        public static float Breath(SaveData s) => s.Rest < Low ? .55f + s.Rest / Low * .45f : 1;
        public static float Heal(SaveData s) => s.Food < Low ? s.Food / Low : 1;
        static float Clamp(float v) => float.IsNaN(v) ? 60 : Math.Max(0, Math.Min(100, v));
        public static void Sanitize(SaveData s) { s.Food = Clamp(s.Food); s.Rest = Clamp(s.Rest); s.Staked = Math.Max(0, s.Staked); s.Bank = Math.Max(0, s.Bank); s.LossLimit = Math.Max(0, s.LossLimit); s.LostToday = Math.Max(0, s.LostToday); s.BankDay = Math.Max(1, s.BankDay); }
    }

    /// <summary>Lieux dont on pousse vraiment la porte, avec un intérieur à parcourir.</summary>
    public static class Doors
    {
        public static bool Opens(LotKind k) => k is LotKind.Cafe or LotKind.Restaurant or LotKind.Shop or LotKind.Market or LotKind.Mall or LotKind.Clothes or LotKind.Barber or LotKind.Bank or LotKind.Casino or LotKind.Nightclub or LotKind.Police or LotKind.Hospital or LotKind.Hotel or LotKind.Dealership or LotKind.Armory or LotKind.Gym or LotKind.House or LotKind.Villa or LotKind.Garage or LotKind.Tower or LotKind.Office or LotKind.Apartment or LotKind.Metro;
    }
}
