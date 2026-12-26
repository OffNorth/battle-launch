using System;

namespace MarlowBay.Core
{
    /// <summary>
    /// Ebisu Minami, le circuit de drift dans la montagne : tracé d'après OpenStreetMap, relief d'après le relevé laser japonais, à l'échelle 1.
    /// Repère local : x est, z nord, origine au milieu du site. Le vrai terrain remplace celui de l'île autour de la piste, puis s'y fond.
    /// </summary>
    public static partial class Map
    {
        /// <summary>Milieu du site sur la carte, et ce qu'il faut ôter à l'altitude réelle.</summary>
        public static readonly P2 Ebisu = new P2(-600, 1650); const float Sunk = 446;
        public const float MinamiHalf = 6.5f;
        /// <summary>Voitures de drift du club, devant le portail : place, cap, préparation.</summary>
        public static readonly (P2 at, float yaw, int kit)[] Showcase = { (Ebisu + new P2(-87.4f, -50.4f), 158, 0), (Ebisu + new P2(-90.9f, -50.4f), 158, 1), (Ebisu + new P2(-94.4f, -50.4f), 158, 2), (Ebisu + new P2(-97.9f, -50.4f), 158, 3), (Ebisu + new P2(-101.4f, -50.4f), 158, 4), (Ebisu + new P2(-101.2f, -57.6f), 90, 5), (Ebisu + new P2(-101.2f, -61.2f), 90, 6), (Ebisu + new P2(-101.2f, -64.8f), 90, 7) };
        static Road minami;
        /// <summary>Boucle, dans le sens de la marche : crochet du haut, descente, droite-gauche qui saute, ligne droite du mur, épingle du bas, remontée.</summary>
        public static Road Minami { get { if (minami == null) lock (laps) minami ??= Ringed("Ebisu Minami", Site(new double[] { -111, 24, -103, 33, -107, 45, -117, 54, -121, 64, -112, 72, -93, 72, -76, 59, -66, 41, -56, 22, -43, 9, -26, 0, -16, -14, -11, -36, 0, -52, 17, -62, 35, -72, 53, -82, 71, -91, 89, -95, 108, -93, 126, -84, 140, -70, 146, -55, 140, -42, 127, -36, 113, -42, 102, -55, 90, -66, 73, -71, 54, -66, 36, -57, 25, -45, 24, -33, 33, -26, 44, -32, 55, -42, 69, -44, 80, -36, 79, -24, 67, -17, 49, -12, 30, -6, 12, 1, -4, 11, -18, 24, -32, 38, -46, 53, -59, 71, -75, 84, -93, 91, -113, 92, -132, 88, -146, 75, -150, 57, -139, 40, -126, 28})); return minami; } }
        static double[] Site(double[] q) { for (int i = 0; i < q.Length; i += 2) { q[i] += Ebisu.X; q[i + 1] += Ebisu.Z; } return q; }
        /// <summary>Repères le long de la boucle, en mètres : saut, arrivée, mur de béton (début et fin).</summary>
        public const float MinamiJump = 212, MinamiLine = 262, WallFrom = 206, WallTo = 338;

        // Paddock entre la tribune et les garages, et route des garages du bas : contours relevés sur la vue aérienne.
        static P2[] Points(params double[] q) => Pairs(Site(q));
        public static readonly P2[] Paddock = Points(-60, -12, -46, -12, -45, -26, -47, -40, -28, -50, -19, -40, -13, -46, -20, -63, -12, -68, 6, -78, 40, -99, 58, -106, 58, -116, 38, -113, 0, -101, -12, -92, -20, -84, -36, -62, -52, -42), GarageRoad = Points(-92, -57, -78, -57, -58, -64, -40, -77, -22, -90, -4, -94), PitExit = Points(-24, -56, -17, -46, -11, -37);
        /// <summary>Distance au bord d'un contour, négative dedans.</summary>
        static float Rim2(P2[] c, P2 p) { bool into = false; float best = 1e9f; for (int i = 0, j = c.Length - 1; i < c.Length; j = i++) { P2 a = c[i], b = c[j], e = b - a, w = p - a; if (a.Z > p.Z != b.Z > p.Z && p.X < (b.X - a.X) * (p.Z - a.Z) / (b.Z - a.Z) + a.X) into = !into; float t = Math.Max(0, Math.Min(1, (w.X * e.X + w.Z * e.Z) / (e.X * e.X + e.Z * e.Z))); best = Math.Min(best, (w - e * t).Length); } return into ? -best : best; }
        /// <summary>Distance à une ligne brisée ; `t` : point le plus proche, en numéros de sommets.</summary>
        static float Along(P2[] c, P2 p, out float t) { float best = 1e9f; t = 0; for (int i = 0; i + 1 < c.Length; i++) { P2 e = c[i + 1] - c[i], w = p - c[i]; float u = Math.Max(0, Math.Min(1, (w.X * e.X + w.Z * e.Z) / (e.X * e.X + e.Z * e.Z))), d = (w - e * u).Length; if (d < best) { best = d; t = i + u; } } return best; }
        public const float LaneHalf = 4;
        public static float PaddockEdge(P2 p) => Math.Min(Rim2(Paddock, p), Math.Min(Along(GarageRoad, p, out _), Along(PitExit, p, out _)) - LaneHalf);
        /// <summary>Écart au bitume du circuit : piste, paddock et accès.</summary>
        public static float MinamiEdge(P2 p) { if (!Touge.Has(p, 60)) return 99; return Math.Min(Minami.Project(p, out _, out _) - MinamiHalf, PaddockEdge(p)); }

        static float[] site; const float SiteR = 224, SiteD = 176;
        static float[] raw;
        /// <summary>Altitude relevée, en mètres au-dessus de la mer du jeu.</summary>
        static float Survey(P2 q)
        {
            float x = Math.Max(0, Math.Min(EbisuData.Nx - 1.001f, (q.X - EbisuData.X0) / EbisuData.Cell)), z = Math.Max(0, Math.Min(EbisuData.Nz - 1.001f, (q.Z - EbisuData.Z0) / EbisuData.Cell)); int i = (int)x, j = (int)z, o = i + j * EbisuData.Nx; x -= i; z -= j;
            float a = raw[o] + (raw[o + 1] - raw[o]) * x, b = raw[o + EbisuData.Nx] + (raw[o + EbisuData.Nx + 1] - raw[o + EbisuData.Nx]) * x; return a + (b - a) * z;
        }
        /// <summary>Terrain du site, tous les 4 m : relevé réel près de la piste, relief de l'île au loin.</summary>
        static float[] Carve(Func<P2, float> land)
        {
            var bytes = Convert.FromBase64String(EbisuData.Heights); raw = new float[EbisuData.Nx * EbisuData.Nz]; for (int i = 0; i < raw.Length; i++) raw[i] = (bytes[2 * i] | bytes[2 * i + 1] << 8) * .01f + EbisuData.Base - Sunk;
            // Profil de la piste : le relevé le long de l'axe, à peine adouci pour garder le saut.
            var r = Minami; int m = (int)r.Length; var axis = new float[m]; for (int i = 0; i < m; i++) axis[i] = Survey(r.At(i) - Ebisu); var soft = new float[m]; for (int i = 0; i < m; i++) { float s = 0; for (int k = -5; k <= 5; k++) s += axis[(i + k + m) % m]; soft[i] = s / 11; }
            var lane = Array.ConvertAll(GarageRoad, q => Survey(q - Ebisu)); var g = new float[EbisuData.Nx * EbisuData.Nz];
            System.Threading.Tasks.Parallel.For(0, EbisuData.Nz, j =>
            {
                for (int i = 0; i < EbisuData.Nx; i++)
                {
                    var q = new P2(EbisuData.X0 + i * EbisuData.Cell, EbisuData.Z0 + j * EbisuData.Cell); var p = Ebisu + q; float d = r.Project(p, out float s, out _), pad = Rim2(Paddock, p), way = Along(GarageRoad, p, out float t), y = Survey(q);
                    int n = Math.Min(lane.Length - 2, (int)t); y += (lane[n] + (lane[n + 1] - lane[n]) * (t - n) - y) * (float)(Smooth(10, 5, way) * Smooth(-1, 3, pad)); float road = soft[(int)Math.Min(m - 1, Math.Max(0, s))]; y += (road - y) * (float)Smooth(MinamiHalf + 8, MinamiHalf + 3, d);
                    float far = Math.Min(d - 8, Math.Min(Math.Max(0, pad), Math.Max(0, way - 12))), rim = Math.Min(SiteR - Math.Abs(q.X), SiteD - Math.Abs(q.Z)), w = (float)(Smooth(74, 26, far) * Smooth(4, 26, rim)); g[i + j * EbisuData.Nx] = w <= 0 ? land(p) : land(p) + (y - land(p)) * w;
                }
            }); return g;
        }
        /// <summary>Même courbe que le relief général, sur la maille fine du site ; faux hors du site.</summary>
        static bool Sculpted(P2 p, out float y)
        {
            y = 0; float ex = p.X - Ebisu.X, ez = p.Z - Ebisu.Z; if (site == null || Math.Abs(ex) > SiteR || Math.Abs(ez) > SiteD) return false; float x = (ex - EbisuData.X0) / EbisuData.Cell, z = (ez - EbisuData.Z0) / EbisuData.Cell; int i = (int)x, j = (int)z; x -= i; z -= j; int o = i - 1 + (j - 1) * EbisuData.Nx; const int N = EbisuData.Nx; var g = site;
            float a0 = (1 - x) * (1 - x) * (1 - x) / 6, a1 = (3 * x * x * x - 6 * x * x + 4) / 6, a2 = (-3 * x * x * x + 3 * x * x + 3 * x + 1) / 6, a3 = x * x * x / 6, b0 = (1 - z) * (1 - z) * (1 - z) / 6, b1 = (3 * z * z * z - 6 * z * z + 4) / 6, b2 = (-3 * z * z * z + 3 * z * z + 3 * z + 1) / 6, b3 = z * z * z / 6;
            float Row(int q) => g[q] * a0 + g[q + 1] * a1 + g[q + 2] * a2 + g[q + 3] * a3; y = Row(o) * b0 + Row(o + N) * b1 + Row(o + 2 * N) * b2 + Row(o + 3 * N) * b3; return true;
        }
    }
}
