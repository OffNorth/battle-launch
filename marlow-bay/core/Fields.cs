using System;

namespace MarlowBay.Core
{
    /// <summary>Grand terrain aplani hors du réseau de rues : aérodrome, base militaire. Rectangle aligné sur les axes de la carte.</summary>
    public sealed class Field
    {
        public string Name; public P2 Center; public float W, D, Y;
        /// <summary>Piste d'envol, d'ouest en est : axe, extrémités et largeur.</summary>
        public float RunwayZ, RunwayX0, RunwayX1, RunwayW;
        /// <summary>Bout de route le plus proche, et entrée du terrain.</summary>
        public P2 Road, Gate;
        /// <summary>Zone interdite au public.</summary>
        public bool Restricted;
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
        public static readonly Field Airfield = new Field { Name = "Gannet Airfield", Center = new P2(545, -306), W = 620, D = 66, Y = 2, RunwayZ = -319, RunwayX0 = 244, RunwayX1 = 742, RunwayW = 22, Road = new P2(905, -352), Gate = new P2(856, -326) };
        public static readonly Field[] Fields = { Base, Airfield };
        /// <summary>Terrain aménagé sous un point, s'il y en a un.</summary>
        public static Field FieldAt(P2 p, float margin = 0) { foreach (var f in Fields) if (f.Has(p, margin)) return f; return null; }
        /// <summary>Aplanit les terrains : plat jusqu'à 18 m autour, puis raccord doux au relief.</summary>
        static double Level(double x, double z, double y) { foreach (var f in Fields) { float e = f.Edge(new P2((float)x, (float)z)); if (e < 48) y = f.Y + (y - f.Y) * Smooth(18, 48, e); } return y; }
    }
}
