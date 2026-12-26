using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    public enum VehicleClass { Compact, Sports, Super, Motorcycle, Suv, Truck, Boat, Police, Van, Bus, Pickup, Buggy, Classic, Plane, Helicopter }

    public sealed class VehicleSpec
    {
        public string Id, Name; public VehicleClass Class; public int Price;
        public float Mass, TopSpeed, Accel, Brake, Grip, Steer, Length, Width, Height, WheelRadius;
        /// <summary>Couleur imposée (véhicules militaires), sinon -1.</summary>
        public int Livery = -1;
        /// <summary>Pneus à crampons : à l'aise dans la terre.</summary>
        public bool Rough;
        /// <summary>Vol : vitesse de décrochage, montée (m/s), virage (rad/s), demi-voie du train, demi-envergure ; canon de bord.</summary>
        public float Stall, Climb, Turn, Track, Span; public bool Armed;
        public VehicleSpec Copy() => (VehicleSpec)MemberwiseClone(); public bool Heli => Class == VehicleClass.Helicopter; public bool Flies => Heli || Class == VehicleClass.Plane;
    }
    public sealed class PropertySpec { public string Id, Name; public int Price, DailyIncome; public LotKind Kind; public District District; }
    public sealed class OutfitSpec { public string Id, Name; public int Price; public int Top, Legs, Shoes, Hat; }

    public static class Catalog
    {
        static VehicleSpec V(string id, string n, VehicleClass c, int price, float mass, float top, float acc, float brake, float grip, float steer, float l, float w, float h, float r) =>
            new VehicleSpec { Id = id, Name = n, Class = c, Price = price, Mass = mass, TopSpeed = top, Accel = acc, Brake = brake, Grip = grip, Steer = steer, Length = l, Width = w, Height = h, WheelRadius = r };

        static VehicleSpec Dirt(VehicleSpec s) { s.Rough = true; return s; }
        static VehicleSpec Paint(VehicleSpec s, int rgb = 0x5A6145) { s.Livery = rgb; return s; }
        static VehicleSpec Air(VehicleSpec s, float stall, float climb, float turn, float track, float span, bool armed = false) { s.Stall = stall; s.Climb = climb; s.Turn = turn; s.Track = track; s.Span = span; s.Armed = armed; return s; }
        // Vitesses en m/s, accélérations en m/s².
        public static readonly VehicleSpec[] Vehicles =
        {
            V("minnow",   "Dorsey Minnow",     VehicleClass.Compact,    4500,  1050, 40, 5.0f, 9,  1.00f, 34, 3.9f, 1.70f, 1.45f, 0.31f),
            V("kestrel",  "Dorsey Kestrel",    VehicleClass.Sports,     28000, 1350, 58, 8.5f, 12, 1.25f, 33, 4.54f, 1.76f, 1.31f, 0.315f),
            V("vesper",   "Orlan Vesper",      VehicleClass.Super,      120000,1280, 78, 13f,  15, 1.50f, 31, 4.51f, 1.99f, 1.31f, 0.346f),
            V("wasp",     "Tanaro Wasp 600",   VehicleClass.Motorcycle, 9000,  230,  62, 11f,  11, 1.15f, 30, 2.1f, 0.75f, 1.15f, 0.32f),
            V("ridgeback","Holt Ridgeback",    VehicleClass.Suv,        34000, 2100, 48, 6.0f, 10, 1.05f, 34, 4.8f, 2.00f, 1.85f, 0.40f),
            V("mule",     "Holt Longhaul",     VehicleClass.Truck,      42000, 6200, 33, 3.2f, 7,  0.95f, 36, 6.68f, 2.41f, 3.24f, 0.406f),
            V("skimmer",  "Pell Skimmer",      VehicleClass.Boat,       26000, 1400, 26, 6.0f, 3,  0.60f, 40, 6.2f, 2.20f, 1.40f, 0f),
            V("moth",     "Tanaro Moth",       VehicleClass.Motorcycle, 2200,  130,  27, 5.5f, 9,  1.05f, 34, 1.8f, 0.70f, 1.10f, 0.26f),
            V("regent",   "Dorsey Regent '61", VehicleClass.Classic,    46000, 1700, 45, 5.5f, 8,  0.95f, 32, 5.2f, 1.95f, 1.42f, 0.36f),
            V("drover",   "Holt Drover",       VehicleClass.Pickup,     27000, 1950, 46, 6.5f, 10, 1.05f, 34, 5.2f, 1.98f, 1.80f, 0.41f),
            V("flea",     "Sand Flea",         VehicleClass.Buggy,      16000, 780,  41, 9.5f, 10, 1.30f, 36, 3.3f, 1.90f, 1.60f, 0.42f),
            V("porter",   "Holt Porter",       VehicleClass.Van,        24000, 2300, 41, 4.8f, 9,  1.00f, 35, 5.4f, 2.05f, 2.35f, 0.37f),
            V("dart",     "Pell Dart",         VehicleClass.Boat,       68000, 1100, 38, 10f,  3,  0.60f, 44, 5.4f, 1.90f, 1.20f, 0f),
            V("cab",      "Bay Cab",           VehicleClass.Compact,    0,     1450, 44, 5.5f, 10, 1.05f, 35, 5.06f, 1.81f, 1.38f, 0.310f),
            V("mercy",    "Holt Mercy",        VehicleClass.Van,        0,     2500, 48, 6.5f, 11, 1.10f, 35, 5.32f, 2.06f, 2.37f, 0.371f),
            V("liner",    "Bay Liner",         VehicleClass.Bus,        0,     9500, 28, 2.4f, 7,  0.95f, 40, 10.5f,2.50f, 3.10f, 0.50f),
            V("warden",   "Holt Warden",       VehicleClass.Police,     0,     1600, 60, 9.0f, 13, 1.30f, 34, 5.06f, 1.81f, 1.38f, 0.312f),
            Paint(V("sentry", "Holt Sentry",      VehicleClass.Suv,        0,     2700, 44, 6.0f, 10, 1.10f, 34, 4.8f, 2.05f, 1.90f, 0.44f)),
            Paint(V("quarter","Holt Quartermaster",VehicleClass.Truck,     0,     7200, 31, 3.0f, 7,  0.98f, 36, 7.6f, 2.45f, 3.10f, 0.54f)),
            // Appareils : longueur, largeur et hauteur du fuselage ; « roue » sans usage.
            Air(V("skylark", "Tanaro Skylark",    VehicleClass.Plane,      95000, 1100, 62, 8.5f, 7,  1, 0, 8.2f, 1.25f, 2.5f, 0), 21, 0, .62f, 1.15f, 5.4f),
            Air(V("heron",   "Pell Heron",        VehicleClass.Helicopter, 185000,1300, 52, 9.0f, 4,  1, 0, 7.6f, 1.60f, 2.4f, 0), 0, 9, 1, .98f, 0),
            Paint(Air(V("bulwark","Holt Bulwark", VehicleClass.Helicopter, 0,     5200, 58, 9.0f, 4,  1, 0, 12f,  2.25f, 3.3f, 0), 0, 10, 1, 1.35f, 0, true)),
            Paint(Air(V("vandal", "Orlan Vandal", VehicleClass.Plane,      0,     8200, 92, 17f,  9,  1, 0, 13.6f,1.90f, 2.6f, 0), 42, 0, .72f, 1.5f, 4.7f, true), 0x7C868B),
            // Ajouts : toujours à la fin, le jeu en ligne désigne un modèle par son rang.
            Dirt(V("burr", "Tanaro Burr 450",  VehicleClass.Motorcycle, 7400,  125,  39, 9.5f, 10, 1.12f, 36, 2.12f, 0.80f, 1.25f, 0.35f)),
            V("sable", "Dorsey Sable",         VehicleClass.Sports,     9500,  1190, 51, 6.9f, 10, 1.12f, 38, 4.29f, 1.59f, 1.25f, 0.284f),
            V("pip",    "Dorsey Pip",          VehicleClass.Compact,    3200,  880,  37, 4.6f, 9,  1.00f, 36, 3.5f, 1.62f, 1.40f, 0.27f),
            V("consul", "Dorsey Consul",       VehicleClass.Compact,    14500, 1430, 50, 6.4f, 10, 1.08f, 34, 4.52f, 1.70f, 1.34f, 0.309f),
            V("meadow", "Dorsey Meadow",       VehicleClass.Compact,    15500, 1520, 47, 5.9f, 10, 1.06f, 34, 4.6f, 1.80f, 1.47f, 0.32f),
            V("haven",  "Holt Haven",          VehicleClass.Suv,        19000, 1780, 44, 5.2f, 9,  1.00f, 35, 4.7f, 1.85f, 1.80f, 0.33f),
            V("badger", "Holt Badger",         VehicleClass.Suv,        21000, 1820, 41, 6.2f, 10, 1.12f, 37, 4.1f, 1.90f, 1.66f, 0.375f),
            // Collection de Daniel Zhabotinsky et Goblin d'ollitei (modèles 3D, voir README).
            V("stinger","Orlan Stinger",       VehicleClass.Sports,     36000, 1260, 60, 8.8f, 13, 1.30f, 33, 4.17f, 1.83f, 1.23f, 0.314f),
            V("bolt",   "Tanaro Thunderbolt",  VehicleClass.Sports,     31000, 1340, 57, 9.2f, 13, 1.32f, 34, 4.36f, 1.70f, 1.37f, 0.303f),
            V("kiri",   "Tanaro Kiri RM",      VehicleClass.Sports,     42000, 1180, 61, 9.6f, 14, 1.36f, 35, 4.58f, 1.89f, 1.38f, 0.314f),
            V("tozzo",  "Dorsey Tozzo",        VehicleClass.Sports,     17500, 1380, 53, 7.2f, 11, 1.16f, 36, 4.41f, 1.70f, 1.36f, 0.303f),
            V("caracal","Orlan Caracal '84",   VehicleClass.Super,      98000, 1420, 74, 11.5f,14, 1.42f, 31, 4.56f, 1.94f, 1.18f, 0.320f),
            V("goblin", "Orlan Goblin V12",    VehicleClass.Super,      165000,1350, 82, 13.8f,16, 1.55f, 31, 4.70f, 2.23f, 1.19f, 0.365f),
        };
        public static readonly PropertySpec[] Properties =
        {
            new PropertySpec { Id = "flat",      Name = "Orchard Rows Bungalow",  Price = 12000,  DailyIncome = 0,    Kind = LotKind.House,      District = District.Residential },
            new PropertySpec { Id = "diner",     Name = "Lantern Strip Kitchen",  Price = 38000,  DailyIncome = 1900, Kind = LotKind.Restaurant, District = District.Nightlife },
            new PropertySpec { Id = "warehouse", Name = "Gull Harbor Warehouse",  Price = 65000,  DailyIncome = 3400, Kind = LotKind.Warehouse,  District = District.Port },
            new PropertySpec { Id = "club",      Name = "Lantern Strip Club",     Price = 140000, DailyIncome = 8200, Kind = LotKind.Nightclub,  District = District.Nightlife },
            new PropertySpec { Id = "cafe",      Name = "Old Quay Cafe",          Price = 22000,  DailyIncome = 1000, Kind = LotKind.Cafe,       District = District.OldTown },
            new PropertySpec { Id = "works",     Name = "Foundry Works",          Price = 98000,  DailyIncome = 5400, Kind = LotKind.Factory,    District = District.Industrial },
            new PropertySpec { Id = "cinema",    Name = "Lantern Picture House",  Price = 175000, DailyIncome = 9800, Kind = LotKind.Cinema,     District = District.Nightlife },
            new PropertySpec { Id = "villa",     Name = "Heron Point Villa",      Price = 320000, DailyIncome = 0,    Kind = LotKind.Villa,      District = District.Villas },
            new PropertySpec { Id = "estate",    Name = "Pearl Cay Estate",       Price = 1250000, DailyIncome = 0,   Kind = LotKind.Villa,      District = District.Cay },
        };
        public static readonly OutfitSpec[] Outfits =
        {
            new OutfitSpec { Id = "courier", Name = "Courier Jacket", Price = 0,    Top = 0xE0A030, Legs = 0x2B3A4A, Shoes = 0x222222, Hat = -1 },
            new OutfitSpec { Id = "linen",   Name = "Linen Set",      Price = 180,  Top = 0xEDE6D6, Legs = 0xB9A98C, Shoes = 0x7A5230, Hat = 0xE8D9B0 },
            new OutfitSpec { Id = "dock",    Name = "Dock Overalls",  Price = 240,  Top = 0x2F6F73, Legs = 0x2F6F73, Shoes = 0x3A2A1C, Hat = 0xD9552B },
            new OutfitSpec { Id = "track",   Name = "Track Suit",     Price = 420,  Top = 0x1E4D8C, Legs = 0x16355F, Shoes = 0xF2F2F2, Hat = -1 },
            new OutfitSpec { Id = "suit",    Name = "Ledger Suit",    Price = 1600, Top = 0x26282E, Legs = 0x26282E, Shoes = 0x111111, Hat = -1 },
            new OutfitSpec { Id = "surf",    Name = "Beach Shirt",    Price = 90,   Top = 0x3FA6B5, Legs = 0xE8D9B0, Shoes = 0xB98A4A, Hat = -1 },
            new OutfitSpec { Id = "leather", Name = "Rider Leathers", Price = 750,  Top = 0x2A1F1A, Legs = 0x1C1F24, Shoes = 0x111111, Hat = -1 },
            new OutfitSpec { Id = "ranger",  Name = "Ridge Ranger",   Price = 320,  Top = 0x6B7A45, Legs = 0x5A4A34, Shoes = 0x3A2A1C, Hat = 0x5A4A34 },
            new OutfitSpec { Id = "gala",    Name = "Gala White",     Price = 4200, Top = 0xF4F2EA, Legs = 0xF4F2EA, Shoes = 0x7A5230, Hat = -1 },
            new OutfitSpec { Id = "swim",    Name = "Swimwear",       Price = 60,   Top = 0x2F6F73, Legs = 0xD9552B, Shoes = 0xF2EFE6, Hat = -1 },
        };
        public static readonly int[] Paints = { 0xD8D8D4, 0x1C1F24, 0xC8372D, 0x1F6FA8, 0x2E8B57, 0xE0A030, 0x6A7B87, 0xF07F3C };
        public const int RepairPrice = 250, PaintPrice = 400, EnginePrice = 3500, MealPrice = 15, MaxEngine = 3;

        public static VehicleSpec Vehicle(string id) { foreach (var v in Vehicles) if (v.Id == id) return v; return null; }
        public static PropertySpec Property(string id) { foreach (var v in Properties) if (v.Id == id) return v; return null; }
        public static OutfitSpec Outfit(string id) { foreach (var v in Outfits) if (v.Id == id) return v; return Outfits[0]; }
    }

    [Serializable] public sealed class OwnedVehicle { public string Id; public int Paint; public int Engine; /* pièces montées, voir Tuning */ public List<int> Parts; /* garage privé où il dort, voir Garages */ public string Garage; }

    /// <summary>Progression. Champs publics et listes seulement : format compatible avec JsonUtility.</summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 4;
        public int Version = CurrentVersion;
        public int Money = 500;
        public float Health = 100;
        public float X = City.Start.X, Z = City.Start.Z;
        public int Day = 1; public float Hour = 9;
        public string Outfit = "courier";
        public List<string> Outfits = new List<string> { "courier" };
        public List<OwnedVehicle> Vehicles = new List<OwnedVehicle>();
        public List<string> Properties = new List<string>(); public List<string> Garages = new List<string>(); public List<GarageLook> Decor = new List<GarageLook>();
        public List<string> MissionsDone = new List<string>();
        public List<int> Markers = new List<int>();
        public List<int> KnownIds = new List<int>();
        public List<float> KnownOpinions = new List<float>();
        public int CamView; public float LookSensitivity = 1f, SteerSensitivity = 1f, Volume = 0.8f, VolMusic = .8f, VolEngine = .9f, VolRain = .7f, VolFx = .9f, People = 1, Traffic = 1, /* distance d'affichage en mètres, 0 : celle du niveau */ View = 0; public int Radio;
        /// <summary>Volant : 0 au pouce, 1 flèches, 2 inclinaison du téléphone. Aide qui suit la route.</summary>
        public int Wheel; public bool SteerHelp = true;
        public int Quality = -1;
        public bool Fps60; /// <summary>Images par seconde visées sur téléphone (30, 45, 60, 90) ; 0 : ancien réglage Fps60.</summary>
        public int Rate; public bool Gauge; /// <summary>Commandes tactiles : taille, visibilité, mains inversées, et boutons déplacés (numéro, x, y, taille en %).</summary>
        public float PadSize = 1, PadInk = 1; public bool Lefty; public List<int> Pads;
        /// <summary>Graphismes réglés tout seuls, et plus haut niveau que le téléphone a tenu.</summary>
        /// <summary>Faim et forme (0 à 100), dernier jour où la roue du casino a tourné, total misé.</summary>
        public float Food = 80, Rest = 80; public int WheelDay, Staked, LostDay, LostToday, LossLimit;
        /// <summary>Compte en banque, dernier jour d'intérêts, chambre louée (numéro du lieu et jour de départ).</summary>
        public int Bank, BankDay = 1, RoomAt = -1, RoomDay;
        /// <summary>Apparence du joueur (voir Self) et vêtements déjà achetés ; `Made` : le créateur a été vu.</summary>
        public List<int> Me, Wardrobe = new List<int>(); public bool Made;
        /// <summary>Braquage en préparation (voir Heist), lieux déjà volés, coups réussis.</summary>
        public List<int> Plan, Robbed = new List<int>(); public int HeistsDone;
        /// <summary>Progression en ligne ; vide dans la sauvegarde de l'histoire.</summary>
        public Career Career;
        public bool AutoGfx = true; public int GfxTop = 3;
        /// <summary>Au-delà des quatre niveaux : -1 allégé à l'extrême (Potato), 1 sans compromis (Cinematic). `Full` : plein écran sur ordinateur.</summary>
        public int Extra; public bool Full = true; /// <summary>Touches choisies sur ordinateur (`game/Keys.cs`) ; vide : celles d'origine.</summary>
        public List<int> Keys;
        public List<OwnedWeapon> Weapons = new List<OwnedWeapon>(); public string Weapon = "";
        /// <summary>Jeu en ligne : surnom (rang), allure, adresse du serveur choisi.</summary>
        public int Nick = -1, Persona; public string Server = "";
        /// <summary>Meilleurs tours (secondes, 0 si aucun) et victoires.</summary>
        /// <summary>Cape Cup : manche à courir (0 à 2), points de chacun (le joueur d'abord), coupes gagnées.</summary>
        public int CupRound, CupsWon; public List<int> CupPoints = new List<int>();
        public float BestLap, BestDirt; public int RacesWon, TalkedOut; /* dernier soir où des visiteurs sont venus */ public int Invaded; /* armée : engagé, points, sorties, meilleur temps au stand, arme prêtée */ public bool Enlisted; public int Service, Sorties; public float BestDrill; public string Loan = ""; /* pêche : canne, glacière (espèce, poids), meilleur poids par espèce, prises ; coffres trouvés et carte en cours (numéro + 1) */ public bool Rod; public List<float> Cooler = new List<float>(), FishLog = new List<float>(); public int FishCaught, Chart; /* football : matchs joués, gagnés, buts */ public int Caps, CapsWon, Goals; /* Pulse Arcade : meilleur score, paliers déjà payés */ public int ArcadeBest, ArcadeWon; public List<int> Chests = new List<int>();
        /// <summary>Drift : conduite en glisse choisie ou non, meilleure figure, meilleur passage et meilleur tour à Ebisu, tandems gagnés, points par zone.</summary>
        public bool Slide; public float BestDrift, BestMinami, LapMinami; public int DriftRuns, TandemWins, DriftCups; public List<float> TopRuns = new List<float>(); public List<float> Zones = new List<float>();
        /// <summary>Raven Pass : meilleurs temps en montée et en descente, adversaires battus dans l'ordre.</summary>
        public float RavenUp, RavenDown; public int RavenBeat, RavenWins;

        /// <summary>Répare un fichier incomplet ou modifié à la main. Faux si la version est inconnue.</summary>
        public bool Sanitize()
        {
            if (Version < 1 || Version > CurrentVersion) return false;
            Money = Math.Max(0, Money); Health = F(Health, 1, 100, 100); Hour = F(Hour, 0, 23.99f, 9); Day = Math.Max(1, Day);
            X = F(X, Map.MinX, Map.MaxX, City.Start.X); Z = F(Z, Map.MinZ, Map.MaxZ, City.Start.Z);
            CamView = Math.Max(0, Math.Min(2, CamView)); LookSensitivity = F(LookSensitivity, 0.2f, 3, 1); SteerSensitivity = F(SteerSensitivity, 0.3f, 2, 1); Volume = F(Volume, 0, 1, 0.8f); VolMusic = F(VolMusic, 0, 1, .8f); VolEngine = F(VolEngine, 0, 1, .9f); VolRain = F(VolRain, 0, 1, .7f); VolFx = F(VolFx, 0, 1, .9f); People = F(People, 0, 1, 1); Rate = Rate is 30 or 45 or 60 or 90 ? Rate : 0; PadSize = F(PadSize, .8f, 1.2f, 1); PadInk = F(PadInk, .3f, 1, 1); if (Pads != null && (Pads.Count > 200 || Pads.Count % 4 != 0)) Pads = null; Traffic = F(Traffic, 0, 1, 1); ArcadeBest = Math.Max(0, ArcadeBest); ArcadeWon = Math.Max(0, Math.Min(Rider.Marks.Length, ArcadeWon)); View = F(View, 0, 700, 0); if (View > 0 && View < 100) View = 100;
            if (Version == 3) { Version = CurrentVersion; KnownIds = null; KnownOpinions = null; } // nouveaux quartiers : les habitants ont changé, tout le reste est gardé
            if (Version < CurrentVersion) { Version = CurrentVersion; X = City.Start.X; Z = City.Start.Z; KnownIds = null; KnownOpinions = null; Markers = null; } // la ville a été redessinée : on garde argent, véhicules et missions
            Quality = Math.Max(-1, Math.Min(3, Quality)); GfxTop = Math.Max(1, Math.Min(3, GfxTop)); Extra = AutoGfx ? 0 : Extra < 0 && Quality == 0 ? -1 : Extra > 0 && Quality == 3 ? 1 : 0; Wheel = Math.Max(0, Math.Min(2, Wheel)); Persona = Math.Max(0, Math.Min(7, Persona)); Server ??= ""; if (Server.Length > 120) Server = ""; if (Keys != null && Keys.Count > 400) Keys = null;
            Outfits ??= new List<string>(); if (!Outfits.Contains("courier")) Outfits.Add("courier"); if (!Outfits.Contains(Outfit)) Outfit = "courier";
            Vehicles ??= new List<OwnedVehicle>(); Vehicles.RemoveAll(v => v == null || Catalog.Vehicle(v.Id) == null);
            Core.Garages.Clean(this); Core.Decor.Clean(this); foreach (var v in Vehicles) { v.Engine = City.Clamp(v.Engine, 0, Catalog.MaxEngine); if (v.Parts != null) v.Parts = Tuning.Clean(Catalog.Vehicle(v.Id), v.Parts); }
            Wardrobe ??= new List<int>(); Me = Me == null || Me.Count == 0 ? Self.From(Persona, Catalog.Outfit(Outfit)) : Self.Clean(Me); Needs.Sanitize(this); Heist.Sanitize(this); Career?.Sanitize(); Weapons ??= new List<OwnedWeapon>(); Arsenal.Sanitize(Weapons); Core.Service.Return(this); Angling.Sanitize(this); Caps = Math.Max(0, Caps); CapsWon = City.Clamp(CapsWon, 0, Caps); Goals = Math.Max(0, Goals); if (Weapon == null || Weapons.Find(w => w.Id == Weapon) == null) Weapon = "";
            Properties ??= new List<string>(); Properties.RemoveAll(p => Catalog.Property(p) == null);
            CupsWon = Math.Max(0, CupsWon); CupPoints ??= new List<int>(); if (CupRound < 1 || CupRound > 2 || CupPoints.Count != 8 || CupPoints.Exists(x => x < 0 || x > 20)) { CupRound = 0; CupPoints.Clear(); }
            DriftCups = Math.Max(0, DriftCups); TopRuns ??= new List<float>(); TopRuns.RemoveAll(x => !float.IsFinite(x) || x <= 0); if (TopRuns.Count > 10) TopRuns.RemoveRange(10, TopRuns.Count - 10);
            BestDrift = F(BestDrift, 0, 1e7f, 0); BestMinami = F(BestMinami, 0, 1e7f, 0); LapMinami = F(LapMinami, 0, 3600, 0); BestLap = F(BestLap, 0, 3600, 0); BestDirt = F(BestDirt, 0, 3600, 0); RavenUp = F(RavenUp, 0, 3600, 0); RavenDown = F(RavenDown, 0, 3600, 0); RavenBeat = City.Clamp(RavenBeat, 0, Map.Rivals.Length); RavenWins = Math.Max(0, RavenWins); Zones ??= new List<float>(); if (Zones.Count == 8) Zones[2] = 0; /* cette zone a changé de route */ while (Zones.Count < 9) Zones.Add(0); for (int i = 0; i < Zones.Count; i++) Zones[i] = F(Zones[i], 0, 1e7f, 0);
            MissionsDone ??= new List<string>(); Markers ??= new List<int>(); KnownIds ??= new List<int>(); KnownOpinions ??= new List<float>();
            return true;
        }
        static float F(float v, float a, float b, float d) => float.IsNaN(v) || float.IsInfinity(v) ? d : Math.Max(a, Math.Min(b, v));
    }

    /// <summary>Toutes les dépenses passent ici : un achat réussit entièrement ou pas du tout.</summary>
    public sealed class Economy
    {
        public SaveData S;
        public event Action<int, string> MoneyChanged;
        public Economy(SaveData s) { S = s; }
        public void Earn(int amount, string why) { if (amount <= 0) return; S.Money += amount; MoneyChanged?.Invoke(amount, why); }
        public bool Spend(int amount, string why) { if (amount < 0 || S.Money < amount) return false; S.Money -= amount; if (amount > 0) MoneyChanged?.Invoke(-amount, why); return true; }
        public int Fine(int amount, string why) { int a = Math.Min(S.Money, amount); Spend(a, why); return a; }
        public bool BuyVehicle(string id, int paint)
        {
            var v = Catalog.Vehicle(id); if (v == null || v.Price <= 0 || Low(Ranks.ForCar(v), v.Name) || !Spend(v.Price, v.Name)) return false;
            S.Vehicles.Add(new OwnedVehicle { Id = id, Paint = paint }); return true;
        }
        public bool BuyProperty(string id)
        {
            var p = Catalog.Property(id); if (p == null || S.Properties.Contains(id) || !Spend(p.Price, p.Name)) return false;
            S.Properties.Add(id); return true;
        }
        public bool BuyOutfit(string id)
        {
            if (!S.Outfits.Contains(id)) { var o = Catalog.Outfit(id); if (o.Id != id || !Spend(o.Price, o.Name)) return false; S.Outfits.Add(id); }
            S.Outfit = id; return true;
        }
        /// <summary>Achète une arme, ou un lot de munitions si on l'a déjà.</summary>
        public bool BuyWeapon(string id)
        {
            var k = Arsenal.Of(id); if (k == null) return false; bool own = S.Weapons.Exists(w => w.Id == id); if (own && S.Weapons.Find(w => w.Id == id).Ammo >= k.MaxAmmo || !Spend(own ? k.PackPrice : k.Price, own ? "Ammunition" : k.Name)) return false; return Arsenal.Give(S, id, own ? 1 : 2);
        }
        /// <summary>Monte une préparation : on paie les pièces nouvelles, ou rien ne change.</summary>
        /// <summary>Raison du dernier refus lié au niveau en ligne ; null si seul l'argent manque.</summary>
        public string Refusal { get; private set; } bool Low(int level, string what) { Refusal = null; if (S.Career == null || S.Career.Level >= level) return false; Refusal = $"{what} needs level {level}."; return true; }
        public bool Fit(OwnedVehicle v, List<int> parts) { var s = Catalog.Vehicle(v.Id); var to = Tuning.Clean(s, parts); var had = Tuning.Clean(s, v.Parts); if (S.Career != null) foreach (var p in Tuning.Parts) { int n = (int)p.Id; if (to[n] != had[n] && Low(Ranks.ForPart(Tuning.Step(p.Id, to[n])), p.Name)) return false; } int cost = Tuning.Cost(had, to); if (S.Career != null) cost = (int)(cost * (1 - Ranks.Discount(S.Career.Level))); if (cost > 0 && !Spend(cost, "Workshop")) return false; v.Parts = to; return true; }
        public bool UpgradeEngine(OwnedVehicle v) { if (v.Engine >= Catalog.MaxEngine || !Spend(Catalog.EnginePrice * (v.Engine + 1), "Engine tuning")) return false; v.Engine++; return true; }
        /// <summary>L'argent déposé échappe aux amendes et aux frais d'hôpital, et rapporte 1 % par jour de jeu (au plus 500 $).</summary>
        public bool Deposit(int amount) { if (amount <= 0 || S.Money < amount) return false; S.Money -= amount; S.Bank += amount; return true; }
        public bool Withdraw(int amount) { if (amount <= 0 || S.Bank < amount) return false; S.Bank -= amount; S.Money += amount; return true; }
        public int Interest() { int t = 0; while (S.BankDay < S.Day && t < 60) { S.BankDay++; t++; S.Bank += Math.Min(500, S.Bank / 100); } S.BankDay = S.Day; return t; }
        /// <summary>Mise au casino, avec la limite de pertes quotidienne que le joueur s'est fixée.</summary>
        public bool Bet(int stake) { if (S.LostDay != S.Day) { S.LostDay = S.Day; S.LostToday = 0; } if (stake <= 0 || S.LossLimit > 0 && S.LostToday + stake > S.LossLimit || S.Money < stake) return false; S.Money -= stake; S.LostToday += stake; S.Staked = (int)Math.Min(int.MaxValue / 2, (long)S.Staked + stake); return true; }
        public void Win(int paid) { if (paid <= 0) return; S.Money += paid; S.LostToday = Math.Max(0, S.LostToday - paid); }
        public int CollectIncome(int days)
        {
            int t = 0; foreach (var id in S.Properties) t += Catalog.Property(id).DailyIncome;
            t *= days; Earn(t, "Business income"); return t;
        }
    }
}
