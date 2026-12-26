using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>Pièces d'une voiture. L'ordre fait foi dans les sauvegardes et en ligne : ajouter à la fin.</summary>
    public enum Part { Swap, Turbo, Gears, Diff, Drive, Tyres, Brakes, Weight, Springs, Height, Camber, Lock, Body, Wing, Hood, Exhaust, Rims, RimTone, Color, Finish, Vinyl, VinylTone, Tint, Glow }

    public sealed class PartSpec { public Part Id; public string Group, Name, Note; public (string name, int price)[] Options; }

    /// <summary>Ce qu'une préparation change : des facteurs sur la fiche d'origine, plus ce que la conduite lit directement.</summary>
    public sealed class TuneSheet { public float Power = 1, Top = 1, Grip = 1, Brake = 1, Mass = 1, Extra, Turbo, LockAngle = 54, Diff = 1, Smoke = 1, Drop, Camber, Track, Wet = 1, Snow = .56f; public bool Rear; }

    public static class Tuning
    {
        static PartSpec P(Part id, string g, string n, string note, params (string, int)[] o) => new PartSpec { Id = id, Group = g, Name = n, Note = note, Options = o };
        static (string, int)[] Tones(int price) => Array.ConvertAll(ToneNames, n => (n, price));
        public static readonly string[] ToneNames = { "White", "Black", "Signal red", "Harbor blue", "Racing green", "Amber", "Slate", "Tangerine", "Midnight purple", "Sakura pink", "Lime", "Gunmetal", "Champagne", "Turquoise", "Wine", "Lemon" };
        public static readonly int[] ToneRgb = { 0xE8E8E4, 0x141518, 0xC41E1E, 0x1C5FB0, 0x1E6B42, 0xE8A020, 0x5C6A76, 0xF06A1E, 0x3A2466, 0xEFA0BC, 0x9CCB2A, 0x3B4046, 0xC9B283, 0x22A6A0, 0x6A1428, 0xF2D32C };
        public static readonly PartSpec[] Parts =
        {
            P(Part.Swap, "Engine", "Engine swap", "A bigger heart. Heavier too.", ("Stock block", 0), ("2.6 straight six", 6500), ("Twin rotor", 8800), ("4.4 V8", 12500)),
            P(Part.Turbo, "Engine", "Forced induction", "Turbos need a moment to spool. A supercharger answers at once.", ("None", 0), ("Small turbo", 2600), ("Big turbo", 5200), ("Supercharger", 4800)),
            P(Part.Gears, "Engine", "Gear ratios", "Short pulls harder, long runs faster.", ("Stock", 0), ("Short", 900), ("Long", 900)),
            P(Part.Diff, "Drivetrain", "Differential", "Locks the rear wheels together so slides hold.", ("Open", 0), ("Limited slip", 1800), ("Two-way", 3200)),
            P(Part.Drive, "Drivetrain", "Driven wheels", "Sends everything to the back axle.", ("Stock", 0), ("Rear-wheel conversion", 4200)),
            P(Part.Weight, "Drivetrain", "Weight reduction", "Less trim, less glass, less car.", ("Full trim", 0), ("Street strip", 1500), ("Bare shell", 4000)),
            P(Part.Tyres, "Chassis", "Tyre compound", "Semi-slicks hate rain. Drift tyres smoke. Winter tyres hold on snow.", ("Street", 0), ("Sport", 800), ("Semi-slick", 2200), ("Drift", 1200), ("Winter", 900)),
            P(Part.Brakes, "Chassis", "Brakes", "Shorter stops.", ("Stock", 0), ("Vented discs", 1100), ("Six-piston kit", 3000)),
            P(Part.Springs, "Chassis", "Suspension", "Flatter through bends.", ("Stock", 0), ("Street springs", 900), ("Coilovers", 2400)),
            P(Part.Height, "Chassis", "Ride height", "How close to the road.", ("Stock", 0), ("-2 cm", 0), ("-4 cm", 0), ("-6 cm", 0), ("-8 cm", 0)),
            P(Part.Camber, "Chassis", "Camber", "A little helps the front bite. A lot is for show.", ("0", 0), ("-2 degrees", 0), ("-4 degrees", 0), ("-7 degrees", 0), ("-10 degrees", 0)),
            P(Part.Lock, "Chassis", "Steering angle", "More lock, deeper slides.", ("Stock", 0), ("Angle kit", 1600)),
            P(Part.Body, "Body", "Body kit", "Bumpers, skirts and arches.", ("Stock", 0), ("Street lip", 1800), ("Touge aero", 3600), ("Widebody", 7800)),
            P(Part.Wing, "Body", "Rear wing", "", ("None", 0), ("Ducktail", 700), ("Street wing", 1200), ("GT wing", 2600)),
            P(Part.Hood, "Body", "Hood", "", ("Stock", 0), ("Carbon", 1400), ("Scoop", 1100), ("Vented carbon", 2300)),
            P(Part.Exhaust, "Body", "Exhaust", "Changes the voice.", ("Stock", 0), ("Single cannon", 650), ("Quad tips", 1300)),
            P(Part.Rims, "Wheels", "Rims", "", ("Stock", 0), ("Ten spoke", 1400), ("Five star", 1600), ("Six spoke", 1500), ("Deep chrome", 2400), ("Steelies", 300)),
            P(Part.RimTone, "Wheels", "Rim colour", "", ("Natural", 0), ("White", 250), ("Black", 250), ("Gold", 350), ("Bronze", 350), ("Red", 250)),
            P(Part.Color, "Paint", "Body colour", "", Tones(400)), P(Part.Finish, "Paint", "Finish", "", ("Gloss", 0), ("Metallic", 500), ("Pearl", 1200), ("Matte", 900)),
            P(Part.Vinyl, "Paint", "Vinyl", "", ("None", 0), ("Twin stripes", 500), ("Side band", 500), ("Two-tone", 800), ("Slash", 700), ("Race number", 400)), P(Part.VinylTone, "Paint", "Vinyl colour", "", Tones(100)),
            P(Part.Tint, "Paint", "Window tint", "", ("Clear", 0), ("Smoked", 200), ("Dark", 300), ("Limousine", 450)), P(Part.Glow, "Paint", "Underglow", "", ("None", 0), ("Blue", 900), ("Purple", 900), ("Green", 900), ("Red", 900)),
        };
        public static readonly string[] Groups = { "Engine", "Drivetrain", "Chassis", "Body", "Wheels", "Paint" };
        public static PartSpec Spec(Part p) { foreach (var x in Parts) if (x.Id == p) return x; return null; }
        public static int Count => Parts.Length;
        /// <summary>Carrosserie réglable : voitures de ville et sportives. Les autres n'ont que la mécanique.</summary>
        public static bool Shapes(VehicleSpec s) => s.Class is VehicleClass.Compact or VehicleClass.Sports or VehicleClass.Super or VehicleClass.Classic;
        public static bool Fits(VehicleSpec s, Part p) => !s.Flies && s.Class != VehicleClass.Boat && (s.Class != VehicleClass.Motorcycle || p is Part.Turbo or Part.Gears or Part.Tyres or Part.Brakes or Part.Weight or Part.Color or Part.Finish) && (p is not (Part.Body or Part.Wing or Part.Hood) || Shapes(s)) && (p != Part.Rims || s.Class is not (VehicleClass.Truck or VehicleClass.Bus));

        /// <summary>Remet une liste de pièces en état : bonne longueur, choix existants, rien qui n'aille pas sur ce modèle.</summary>
        public static List<int> Clean(VehicleSpec s, List<int> k) { var l = new List<int>(); for (int i = 0; i < Count; i++) { int v = k != null && i < k.Count ? k[i] : (Part)i == Part.Color ? -1 : 0, n = Spec((Part)i).Options.Length; l.Add(!Fits(s, (Part)i) || v >= n || v < 0 ? (Part)i == Part.Color ? -1 : 0 : v); } return l; }
        public static int Get(List<int> k, Part p) => k != null && (int)p < k.Count ? k[(int)p] : p == Part.Color ? -1 : 0;

        static float At(float[] t, int i) => t[Math.Max(0, Math.Min(t.Length - 1, i))];
        public static TuneSheet Sheet(List<int> k)
        {
            var t = new TuneSheet(); int G(Part p) => Math.Max(0, Get(k, p)); t.Power = At(new[] { 1, 1.24f, 1.32f, 1.46f }, G(Part.Swap)); t.Top = At(new[] { 1, 1.05f, 1.07f, 1.1f }, G(Part.Swap)); t.Extra = At(new[] { 0f, 35, -25, 95 }, G(Part.Swap)); int f = G(Part.Turbo); t.Turbo = At(new[] { 0, .14f, .3f, 0 }, f); if (f == 3) t.Power *= 1.18f; if (f > 0) t.Top *= 1.03f + .02f * (f == 2 ? 1 : 0);
            int g = G(Part.Gears); if (g == 1) { t.Power *= 1.08f; t.Top *= .92f; } else if (g == 2) { t.Power *= .94f; t.Top *= 1.09f; } t.Diff = At(new[] { 1, 1.12f, 1.25f }, G(Part.Diff)); t.Rear = G(Part.Drive) == 1; t.Mass = At(new[] { 1, .94f, .87f }, G(Part.Weight)); int y = G(Part.Tyres); t.Grip = At(new[] { 1, 1.06f, 1.13f, .97f, .96f }, y); t.Wet = y == 2 ? .8f : y == 4 ? 1.08f : 1; t.Snow = At(new[] { .56f, .54f, .42f, .46f, .88f }, y); t.Smoke = y == 3 ? 1.5f : 1; t.Brake = At(new[] { 1, 1.12f, 1.26f }, G(Part.Brakes)); t.Grip *= At(new[] { 1, 1.02f, 1.05f }, G(Part.Springs));
            t.Drop = At(new[] { 0, .02f, .04f, .06f, .08f }, G(Part.Height)); t.Camber = At(new[] { 0f, 2, 4, 7, 10 }, G(Part.Camber)); t.Grip *= At(new[] { 1, 1.015f, 1.01f, .985f, .95f }, G(Part.Camber)) * At(new[] { 1, 1.005f, 1.01f, 1.01f, 1 }, G(Part.Height)); if (G(Part.Lock) == 1) t.LockAngle = 63; int b = G(Part.Body); t.Track = b == 3 ? .055f : 0; if (b == 3) t.Grip *= 1.02f; if (G(Part.Wing) == 3) t.Grip *= 1.015f; return t;
        }
        /// <summary>Fiche du véhicule préparé. L'original n'est jamais modifié.</summary>
        public static VehicleSpec Apply(VehicleSpec s, List<int> k) { if (k == null) return s; var t = Sheet(k); var c = s.Copy(); c.Mass = (s.Mass + t.Extra) * t.Mass; c.Accel = s.Accel * t.Power * s.Mass / c.Mass; c.TopSpeed = s.TopSpeed * t.Top; c.Grip = s.Grip * t.Grip; c.Brake = s.Brake * t.Brake; return c; }

        /// <summary>Puissance au régime `r` (0 à 1), en chevaux de jeu : courbe d'un atmosphérique, plus ce que souffle le turbo.</summary>
        public static float Horses(VehicleSpec tuned, TuneSheet t, float boost, float r) { float peak = tuned.Mass * tuned.Accel * tuned.TopSpeed * .28f / 745.7f * boost, x = Math.Max(0, Math.Min(1, r)), shape = x * (1.9f - x * x * .92f) / .98f * (x > .93f ? 1 - (x - .93f) * 1.6f : 1), puff = t.Turbo * Math.Max(0, Math.Min(1, (x - .28f) / (t.Turbo > .2f ? .34f : .18f))); return peak * shape * (1 + puff); }
        public static float Peak(VehicleSpec s, TuneSheet t, float boost) { float m = 0; for (int i = 1; i <= 50; i++) m = Math.Max(m, Horses(s, t, boost, i / 50f)); return m; }
        /// <summary>Cote de performance, de 100 à 999, et sa catégorie : sert aux restrictions des courses.</summary>
        public static int Rating(VehicleSpec s, TuneSheet t, float boost) => (int)Math.Max(100, Math.Min(999, 60 + s.Accel * boost * (1 + t.Turbo * .8f) * 26 + s.TopSpeed * (.5f + .5f * boost) * 4 + (s.Grip - .8f) * 330 + (s.Brake - 7) * 8));
        public static string Class(int rating) => rating >= 800 ? "S" : rating >= 680 ? "A" : rating >= 560 ? "B" : rating >= 440 ? "C" : "D";
        /// <summary>Prix de ce qui change entre deux préparations : on ne paie que les pièces nouvelles.</summary>
        public static int Cost(List<int> from, List<int> to) { int sum = 0; for (int i = 0; i < Count; i++) { int a = Get(from, (Part)i), b = Get(to, (Part)i); if (a != b && b >= 0) sum += Parts[Index((Part)i)].Options[b].price; } return sum; }
        /// <summary>Rang d'une option par son prix : 0 d'origine, 1 la moins chère… Les teintes, toutes au même prix, restent à 1.</summary>
        public static int Step(Part p, int v) { var o = Parts[Index(p)].Options; if (v <= 0 || v >= o.Length) return 0; int n = 1; for (int i = 1; i < o.Length; i++) { if (o[i].price >= o[v].price) continue; bool seen = false; for (int k = 1; k < i; k++) if (o[k].price == o[i].price) seen = true; if (!seen) n++; } return n; }
        static int Index(Part p) { for (int i = 0; i < Parts.Length; i++) if (Parts[i].Id == p) return i; return 0; }
    }
}
