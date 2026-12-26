using System;

namespace MarlowBay.Core
{
    public enum Grounds { Fort, Aerodrome, Harbor, Marina, Circuit, Cross, Fair, Touge, Neon, Brick, Football }
    /// <summary>Grand terrain aplani hors du réseau de rues : aérodrome, base, ports, circuits. Rectangle aligné sur les axes de la carte.</summary>
    public sealed class Field
    {
        public string Name; public Grounds Kind; public P2 Center; public float W, D, Y;
        /// <summary>Largeur gardée plate autour du terrain, puis longueur du raccord au relief. Un quai tombe presque à pic dans l'eau.</summary>
        public float Flat = 18, Blend = 30;
        /// <summary>Piste d'envol, d'ouest en est : axe, extrémités et largeur.</summary>
        public float RunwayZ, RunwayX0, RunwayX1, RunwayW;
        /// <summary>Bout de route le plus proche, et entrée du terrain.</summary>
        public P2 Road, Gate;
        /// <summary>Zone interdite au public.</summary>
        public bool Restricted;
        /// <summary>Terrain qui garde ses pentes.</summary>
        public bool Hilly;
        /// <summary>Distance au bord : négative à l'intérieur.</summary>
        public float Edge(P2 p) { float x = Math.Abs(p.X - Center.X) - W * .5f, z = Math.Abs(p.Z - Center.Z) - D * .5f; return x > 0 && z > 0 ? (float)Math.Sqrt(x * x + z * z) : Math.Max(x, z); }
        public bool Has(P2 p, float margin = 0) => Edge(p) < margin;
        /// <summary>Le point est-il sur la piste ou dans le prolongement immédiat ?</summary>
        public bool OnRunway(P2 p, float margin = 0) => p.X > RunwayX0 - margin && p.X < RunwayX1 + margin && Math.Abs(p.Z - RunwayZ) < RunwayW * .5f + margin;
        /// <summary>Distance au chemin d'accès, du bout de la route à l'entrée.</summary>
        public float Track(P2 p) { var e = Gate - Road; var w = p - Road; float u = Math.Max(0, Math.Min(1, (w.X * e.X + w.Z * e.Z) / (e.X * e.X + e.Z * e.Z))); return P2.Distance(p, Road + e * u); }
    }
    public static partial class Map
    {
        public static readonly Field Base = new Field { Name = "Fort Petrel", Center = new P2(235, 1915), W = 650, D = 150, Y = 2.1f, RunwayZ = 1868, RunwayX0 = -78, RunwayX1 = 546, RunwayW = 30, Road = new P2(640, 1965), Gate = new P2(560, 1962), Restricted = true };
        public static readonly Field Airfield = new Field { Name = "Gannet Airfield", Kind = Grounds.Aerodrome, Center = new P2(545, -306), W = 620, D = 66, Y = 2, RunwayZ = -319, RunwayX0 = 244, RunwayX1 = 742, RunwayW = 22, Road = new P2(905, -352), Gate = new P2(856, -326) };
        /// <summary>Port de commerce gagné sur la mer, port de plaisance, circuit de vitesse, terrain de motocross, fête foraine.</summary>
        public static readonly Field Harbor = new Field { Name = "Gull Harbor Terminal", Kind = Grounds.Harbor, Center = new P2(2202, -275), W = 232, D = 200, Y = 2.4f, Flat = 0, Blend = 16, Road = new P2(2140, -148), Gate = new P2(2140, -175) };
        public static readonly Field Marina = new Field { Name = "Seacliff Marina", Kind = Grounds.Marina, Center = new P2(2245, 1855), W = 90, D = 190, Y = 2.2f, Flat = 0, Blend = 16, Road = new P2(2165, 1835), Gate = new P2(2200, 1835) };
        public static readonly Field Speedway = new Field { Name = "Cape Speedway", Kind = Grounds.Circuit, Center = new P2(-230, -225), W = 500, D = 290, Y = 2.6f, Road = new P2(-218, -45), Gate = new P2(-218, -80) };
        public static readonly Field Quarry = new Field { Name = "Old Quarry Motocross", Kind = Grounds.Cross, Center = new P2(-690, -285), W = 250, D = 150, Y = 2.6f, Road = new P2(-690, -185), Gate = new P2(-690, -210) };
        public static readonly Field Fairground = new Field { Name = "Northcape Fair", Kind = Grounds.Fair, Center = new P2(1960, 1945), W = 170, D = 116, Y = 2.4f, Road = new P2(1960, 1858), Gate = new P2(1960, 1887) };
        /// <summary>Circuit de drift dans la montagne. Son sol n'est pas plat : voir Ebisu.cs.</summary>
        public static readonly Field Touge = new Field { Name = "Ebisu Minami", Kind = Grounds.Touge, Center = new P2(-600, 1650), W = 322, D = 216, Y = 48, Hilly = true, Road = new P2(-692, 1593), Gate = new P2(-678, 1593) };
        /// <summary>Quartier néon, sur la lande du nord : une avenue d'ouest en est et sept rues entre des tours (assets/neon.bin).</summary>
        public static readonly Field Neon = new Field { Name = "Neon Quarter", Kind = Grounds.Neon, Center = new P2(1330, 1934), W = 300, D = 160, Y = 3, Road = new P2(1150, 1932.6f), Gate = new P2(1180, 1932.6f) };
        /// <summary>Rues du quartier, dans le repère du plan (x est, z nord, depuis le centre) : axe, demi-largeur ; la première est l'avenue.</summary>
        public static readonly (P2 A, P2 B, float Half)[] NeonStreets = { (new P2(-149, -1.4f), new P2(149, -1.4f), 5.4f), (new P2(-100.5f, 73), new P2(-100.5f, -76), 5.6f), (new P2(-49.5f, 73), new P2(-49.5f, -76), 3.4f), (new P2(-2, 73), new P2(-2, -76), 3.2f), (new P2(46.5f, 73), new P2(46.5f, -76), 3.4f), (new P2(93.5f, 73), new P2(93.5f, -76), 3.2f), (new P2(141, 73), new P2(141, -76), 3.2f), (new P2(-148, -48), new P2(-106, -36), 5) };
        /// <summary>Rassemblement de voitures de la place de l'hologramme : place, cap, allure.</summary>
        public static readonly (P2 at, float yaw, int kit)[] NeonMeet = { (new P2(1292, 1919), 0, 1), (new P2(1296.4f, 1919), 0, 3), (new P2(1313.6f, 1919), 0, 4), (new P2(1318, 1919), 0, 0) };
        /// <summary>Stade de football de South Cape : pelouse de 80 m sur 50, quatre tribunes, entrée au nord.</summary>
        public static readonly Field Stadium = new Field { Name = "South Cape Stadium", Kind = Grounds.Football, Center = new P2(600, -140), W = 150, D = 112, Y = 2.8f, Road = new P2(630, -46), Gate = new P2(630, -84) }; public static readonly P2 Kickabout = new P2(630, -110);
        /// <summary>La grande statue de la plage, tournée vers la ville.</summary>
        public static readonly P2 Lady = new P2(1995, 903);
        public static readonly Field[] Fields = { Base, Airfield, Harbor, Marina, Speedway, Quarry, Fairground, Touge, Neon, Stadium };
        /// <summary>Terrain aménagé sous un point, s'il y en a un.</summary>
        public static Field FieldAt(P2 p, float margin = 0) { foreach (var f in Fields) if (f.Has(p, margin)) return f; return null; }
        /// <summary>Aplanit les terrains : plat jusqu'à 18 m autour, puis raccord doux au relief.</summary>
        static double Level(double x, double z, double y) { foreach (var f in Fields) { if (f.Hilly) continue; float e = f.Edge(new P2((float)x, (float)z)); if (e < f.Flat + f.Blend) y = f.Y + (y - f.Y) * Smooth(f.Flat, f.Flat + f.Blend, e); } float v = Verona.Edge(new P2((float)x, (float)z)); return v < Verona.Flat + Verona.Blend ? Verona.Y + (y - Verona.Y) * Smooth(Verona.Flat, Verona.Flat + Verona.Blend, v) : y; }
    }
}
