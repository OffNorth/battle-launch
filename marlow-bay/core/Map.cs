using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>Plan d'eau à son propre niveau : ellipse irrégulière creusée dans le relief.</summary>
    public sealed class Lake
    {
        public string Name; public P2 Center; public float Rx, Rz, Turn, Level, Depth; float c, s;
        public Lake(string name, P2 center, float rx, float rz, float turn, float level, float depth) { Name = name; Center = center; Rx = rx; Rz = rz; Turn = turn; Level = level; Depth = depth; c = (float)Math.Cos(turn); s = (float)Math.Sin(turn); }
        /// <summary>1 sur la rive, moins à l'intérieur, plus à l'extérieur.</summary>
        public float Rho(P2 p)
        {
            var d = p - Center; float x = (d.X * c + d.Z * s) / Rx, z = (d.Z * c - d.X * s) / Rz, a = (float)Math.Atan2(z, x);
            return (float)Math.Sqrt(x * x + z * z) / (1 + .10f * (float)Math.Sin(a * 3 + Turn * 5) + .06f * (float)Math.Sin(a * 5 + 1.7f) + .03f * (float)Math.Sin(a * 9));
        }
        /// <summary>Point de la rive, dans une direction donnée ; k = 1 sur la rive.</summary>
        public P2 Shore(float a, float k = 1) { float r = k * (1 + .10f * (float)Math.Sin(a * 3 + Turn * 5) + .06f * (float)Math.Sin(a * 5 + 1.7f) + .03f * (float)Math.Sin(a * 9)), x = (float)Math.Cos(a) * Rx * r, z = (float)Math.Sin(a) * Rz * r; return Center + new P2(x * c - z * s, x * s + z * c); }
    }

    /// <summary>
    /// Carte fixe de Marlow Bay : forme de la baie, relief, eaux et réseau de routes. Elle ne dépend d'aucune graine :
    /// seuls les bâtiments en ont une. Les quartiers sont repérés en (u, v) — 16 × 14 mailles — que `At` déforme en
    /// arcs autour de la baie, en ondulations et en tourbillons : aucune rue n'est droite ni parallèle à une autre.
    /// </summary>
    public static partial class Map
    {
        public const float Sea = -1.2f, Curb = .12f; public const int U = 16, V = 14;
        public const float MinX = -1500, MaxX = 2700, MinZ = -720, MaxZ = 2420;
        /// <summary>Centre de l'arc de la baie et rayon du boulevard du front de mer.</summary>
        public const float BayX = 3050, BayZ = 800, BayR = 1100, Beach = 88;

        internal static double Smooth(double a, double b, double v) { double t = Math.Max(0, Math.Min(1, (v - a) / (b - a))); return t * t * (3 - 2 * t); }
        static double Hash(int i, int j, int k) { uint h = (uint)(i * 374761393 + j * 668265263 + k * 1442695041); h = (h ^ h >> 13) * 1274126177u; h ^= h >> 16; return (h & 0xFFFFFF) / 8388608.0 - 1; }
        /// <summary>Bruit lisse, dans [-1, 1], de période 1.</summary>
        static double Noise(double x, double z, int k) { int i = (int)Math.Floor(x), j = (int)Math.Floor(z); double a = x - i, b = z - j; a = a * a * a * (a * (a * 6 - 15) + 10); b = b * b * b * (b * (b * 6 - 15) + 10); double p = Hash(i, j, k), q = Hash(i + 1, j, k), r = Hash(i, j + 1, k), s = Hash(i + 1, j + 1, k); return p + (q - p) * a + (r - p) * b + (p - q - r + s) * a * b; }

        /// <summary>Bruit de gradient, sans alignement visible sur les axes.</summary>
        static double Rough(double x, double z, int k)
        {
            double c = Math.Cos(k * 1.3 + .6), s = Math.Sin(k * 1.3 + .6), a = x * c - z * s + k * 7.1, b = x * s + z * c - k * 3.7; int i = (int)Math.Floor(a), j = (int)Math.Floor(b); a -= i; b -= j;
            double G(int p, int q, double dx, double dz) { double g = Hash(i + p, j + q, k + 20) * Math.PI; return Math.Cos(g) * dx + Math.Sin(g) * dz; }
            double u = a * a * a * (a * (a * 6 - 15) + 10), v = b * b * b * (b * (b * 6 - 15) + 10), n0 = G(0, 0, a, b), n1 = G(1, 0, a - 1, b), n2 = G(0, 1, a, b - 1), n3 = G(1, 1, a - 1, b - 1); n0 += (n1 - n0) * u; n2 += (n3 - n2) * u; return (n0 + (n2 - n0) * v) * 1.5;
        }

        // ---- Plan déformé -----------------------------------------------------------------
        static readonly double[,] Swirl = { { 8.6, 9.4, 30, 2.5 }, { 3.5, 2.9, -26, 2.6 }, { 3.7, 12.0, 24, 2.4 }, { 13.6, 12.4, -28, 2.3 }, { 7.6, 1.2, 17, 1.8 }, { 13.2, 4.4, -16, 2.0 } };
        static void Warp(double u, double v, out double x, out double z)
        {
            double calm = Smooth(16.2, 14.4, u);
            for (int k = 0; k < Swirl.GetLength(0); k++)
            {
                double du = u - Swirl[k, 0], dv = v - Swirl[k, 1], d2 = (du * du + dv * dv) / (Swirl[k, 3] * Swirl[k, 3]); if (d2 > 9) continue;
                double a = Swirl[k, 2] * Math.PI / 180 * Math.Exp(-d2) * calm * (Swirl[k, 1] > 6.5 ? Smooth(7, 8.1, v) : Smooth(6, 4.9, v)), c = Math.Cos(a), s = Math.Sin(a); u = Swirl[k, 0] + du * c - dv * s; v = Swirl[k, 1] + du * s + dv * c;
            }
            double R = BayR + (16 - u) * 111, f = (v - 7) * (99 + (16 - u) * 1.6) / R; x = BayX - R * Math.Cos(f); z = BayZ + R * Math.Sin(f);
            // Les deux quais bougent ensemble : la rivière garde sa largeur.
            double q = v - 6.5, w = 6.5 + Math.Sign(q) * Math.Max(0, Math.Abs(q) - .5) * 1.08, e = .28 + .72 * calm, land = Smooth(.0, .9, Math.Abs(q) - .5);
            x += e * (27 * Math.Sin(.92 * w + .33 * u + .6) + 11 * Math.Sin(1.9 * w - .8 * u + 2)); z += (.15 + .85 * calm) * (27 * Math.Sin(.88 * u - .3 * w + 1.2) + 10 * Math.Sin(1.75 * u + .9 * w));
            double old = Smooth(5, 6, u) * Smooth(11.5, 10.5, u) * (Smooth(3.4, 2.4, v) + Smooth(9.6, 10.4, v)), j = (5 + 9 * old) * land * calm; x += j * Noise(u, v, 1); z += j * Noise(u, v, 2);
        }
        /// <summary>Maille (u, v) vers le monde.</summary>
        public static P2 At(double u, double v) { Warp(u, v, out double x, out double z); return new P2((float)x, (float)z); }
        /// <summary>Monde vers la maille (u, v), par corrections successives.</summary>
        public static void Plan(P2 p, out float u, out float v)
        {
            double dx = BayX - p.X, dz = p.Z - BayZ, R = Math.Sqrt(dx * dx + dz * dz), a = 16 - (R - BayR) / 111, b = 7 + Math.Atan2(dz, dx) * R / (99 + (16 - a) * 1.6);
            for (int k = 0; k < 7; k++)
            {
                Warp(a, b, out double x, out double z); double ex = p.X - x, ez = p.Z - z; if (ex * ex + ez * ez < .02) break; const double h = .02; Warp(a + h, b, out double xu, out double zu); Warp(a, b + h, out double xv, out double zv);
                double m00 = (xu - x) / h, m10 = (zu - z) / h, m01 = (xv - x) / h, m11 = (zv - z) / h, det = m00 * m11 - m01 * m10; if (Math.Abs(det) < 500) break; double da = (ex * m11 - ez * m01) / det, db = (ez * m00 - ex * m10) / det, n = Math.Sqrt(da * da + db * db); if (n > .8) { da *= .8 / n; db *= .8 / n; } a += da; b += db;
            }
            u = (float)a; v = (float)b;
        }

        // ---- Relief ------------------------------------------------------------------------
        public static readonly Lake Silver = new Lake("Silver Lake", new P2(-330, 765), 265, 165, .25f, Sea, 7), Heron = new Lake("Heron Lake", At(8.05, 11.05), 62, 44, .5f, 3.4f, 3), Tarn = new Lake("Mirror Tarn", new P2(-905, 905), 78, 50, -.5f, 27f, 5);
        public static readonly Lake[] Lakes = { Silver, Heron, Tarn };
        const float Mesh = 12.5f; static readonly int Nx = (int)((MaxX - MinX) / Mesh) + 1, Nz = (int)((MaxZ - MinZ) / Mesh) + 1; static float[] grid;

        /// <summary>Distance au rivage, en mètres : positive sur terre.</summary>
        public static double Shore(double x, double z)
        {
            double west = x - (-1330 + 55 * Math.Sin(z / 310) + 24 * Math.Sin(z / 97 + 1)), east = 2330 + 40 * Math.Sin(z / 170) + 16 * Math.Sin(z / 61) - x, south = z - (-430 + 48 * Math.Sin(x / 260 + .8) + 20 * Math.Sin(x / 83)), north = 2080 + 46 * Math.Sin(x / 290 + 2) + 20 * Math.Sin(x / 91) - z;
            double a = Math.Min(west, east), b = Math.Min(south, north), box = a > 220 || b > 220 ? Math.Min(a, b) : 220 - Math.Sqrt(Math.Pow(Math.Max(0, 220 - a), 2) + Math.Pow(Math.Max(0, 220 - b), 2));
            double bx = x - BayX, bz = z - BayZ, bay = Math.Sqrt(bx * bx + bz * bz) - (BayR - Beach); return Math.Max(Math.Min(box, bay), Key(x, z));
        }
        /// <summary>Pearl Cay, l'île des villas au milieu de la baie : centre, demi-axes, et distance à son rivage (positive à terre).</summary>
        public static readonly P2 Cay = new P2(2312, 800); public const float CayX = 184, CayZ = 338;
        static double Key(double x, double z) { double a = x - Cay.X, b = z - Cay.Z, l = Math.Sqrt(a * a + b * b); if (l > 520) return -400; if (l < 1) return CayX; double r = Math.Sqrt(a * a / (CayX * CayX) + b * b / (CayZ * CayZ)), t = Math.Atan2(b / CayZ, a / CayX); return l / r - l + 7 * Math.Sin(3 * t + 1) + 4 * Math.Sin(7 * t); }
        /// <summary>Rustwater, dans un creux au bord de la mer, derrière la montagne : moins de 1 dans la ville.</summary>
        public static readonly P2 Rust = new P2(-1130, 300); static double Vale(double x, double z) { double a = (x - Rust.X) / 150, b = (z - Rust.Z) / 165; return Math.Sqrt(a * a + b * b); }
        public static bool InRust(P2 p) => Vale(p.X, p.Z) < 1;
        public static bool OnCay(P2 p, float margin = 6) => Key(p.X, p.Z) > -margin;
        static double Hill(double x, double z, double cx, double cz, double h, double rx, double rz, double turn = 0) { double c = Math.Cos(turn), s = Math.Sin(turn), dx = x - cx, dz = z - cz, a = (dx * c + dz * s) / rx, b = (dz * c - dx * s) / rz; return h * Math.Exp(-.5 * (a * a + b * b)); }
        static double[][] hills;
        static double Shape(double x, double z)
        {
            double shore = Shore(x, z); if (shore < -160) return -14;
            if (hills == null)
            {
                double[] G(double u, double v, double h, double ru, double rv, double t = 0) { var c = At(u, v); return new[] { c.X, c.Z, h, ru, rv, t }; }
                hills = new[] { G(8.7, 9.2, 12, 190, 150, .3), G(3.2, 2.6, 15, 120, 150, .4), G(5.0, 4.4, 8, 110, 90), G(1.2, .9, 8, 150, 130), G(3.9, 12.3, 20, 150, 140, .3), G(1.0, 12.4, 13, 170, 170), G(3.4, 8.8, 9, 170, 110), G(13.9, 12.7, 27, 165, 150, .2), G(12.0, 13.9, 11, 150, 120), G(10.5, 4.5, 5, 170, 110), G(15.4, 13.6, 10, 140, 120), G(1.0, 4.2, 7, 140, 120), G(10.2, 12.6, 5, 120, 120) };
            }
            Plan(new P2((float)x, (float)z), out float u, out float v); double y = 1.9;
            foreach (var h in hills) y += Hill(x, z, h[0], h[1], h[2], h[3], h[4], h[5]);
            // Montagnes de l'ouest : deux massifs, des crêtes et des ravins.
            double west = Smooth(-430, -720, x);
            double mass = Hill(x, z, -845, 1290, 98, 185, 230, .5) + Hill(x, z, -905, 560, 66, 170, 175, -.3) + Hill(x, z, -1040, 930, 40, 160, 260) + Hill(x, z, -690, 150, 34, 190, 150) + Hill(x, z, -700, 1700, 40, 230, 170) + Hill(x, z, -470, 1450, 16, 130, 200) + Hill(x, z, -480, 300, 12, 130, 170);
            double wx = x + 38 * Rough(x / 190, z / 190, 1), wz = z + 38 * Rough(x / 190, z / 190, 2), r1 = 1 - Math.Abs(Rough(wx / 210, wz / 210, 5)) * 1.6, r2 = 1 - Math.Abs(Rough(wx / 95, wz / 95, 6)) * 1.6, ravine = 13 * r1 * r1 + 5.5 * r2 * r2 * r1 + Rough(wx / 40, wz / 40, 7) * 2.2; y += mass + west * Math.Min(1, mass / 40) * (ravine - 10);
            y += Hill(x, z, 905, -455, 13, 95, 60) + Hill(x, z, 760, 2095, 15, 150, 60); // deux caps, au sud et au nord
            y += Hill(x, z, Cay.X, Cay.Z, 4.5, 70, 170);
            y += (1.1 * Math.Sin(x * .0081 + z * .0043) + .9 * Math.Sin(z * .0097 - x * .0031)) * Smooth(0, 60, y - 1);
            // Les quais, le port et le front de mer restent bas et plats.
            double quay = Math.Abs(v - 6.5) - .62, low = Smooth(0, 1.9, quay); if (u > 16.6) low = Math.Max(low, Smooth(16.6, 17.6, u)); if (u < -.6) low = Math.Max(low, Smooth(-.6, -1.6, u)); y = 1.7 + (y - 1.7) * low;
            double port = Smooth(12, 13.2, u) * Smooth(3.9, 2.9, v); y = y + (1.6 - y) * port;
            { double q = Vale(x, z); if (q < 1.7) y += (5.5 + (x - Rust.X) * .018 + Hill(x, z, -1085, 330, 3, 60, 60) - y) * Smooth(1.6, 1, q); }
            foreach (var l in Lakes)
            {
                double r = l.Rho(new P2((float)x, (float)z)); if (r > 2.2) continue; double size = Math.Min(l.Rx, l.Rz), bank = r < 1 ? l.Level - l.Depth * Math.Min(1, (1 - r) * size / (l.Depth * 5.5)) : l.Level + Math.Min(3, (r - 1) * size * .11); double t = Smooth(1.02, l == Silver ? 1.65 : 1.9, r); y = bank + (Math.Max(y, l.Level + .5) - bank) * t;
            }
            // Plage en pente douce, falaises au nord-est et à l'ouest.
            double cliff = Math.Max(Smooth(2150, 2260, x) * Smooth(1250, 1420, z), Smooth(-1050, -1230, x) * Smooth(420, 700, z)), edge = Sea + (shore < 0 ? shore * (.09 + cliff * .5) : Math.Min(shore, 45) * (.075 + cliff * .7) + Math.Max(0, shore - 45) * .6), k = 1.4, h0 = Math.Max(0, k - Math.Abs(y - edge)) / k; return Level(x, z, Math.Max(-14, Math.Min(y, edge) - h0 * h0 * k * .25));
        }
        static float[] Grid()
        {
            if (grid != null) return grid; var g = new float[Nx * Nz]; Shape(0, 0); System.Threading.Tasks.Parallel.For(0, Nz, j => { for (int i = 0; i < Nx; i++) g[i + j * Nx] = (float)Shape(MinX + i * Mesh, MinZ + j * Mesh); }); Func<P2, float> land = p => Spline(g, p); site = Carve(land); return grid = g;
        }
        /// <summary>Relief naturel, sans les terrassements des routes : splines cubiques, donc sans arête.</summary>
        public static float Relief(P2 p)
        {
            var g = grid ?? Grid(); return Sculpted(p, out float y) ? y : Spline(g, p);
        }
        static float Spline(float[] g, P2 p)
        {
            float x = (p.X - MinX) / Mesh, z = (p.Z - MinZ) / Mesh; if (x < 1 || z < 1 || x >= Nx - 2 || z >= Nz - 2) return -14; int i = (int)x, j = (int)z; x -= i; z -= j;
            float a0 = (1 - x) * (1 - x) * (1 - x) / 6, a1 = (3 * x * x * x - 6 * x * x + 4) / 6, a2 = (-3 * x * x * x + 3 * x * x + 3 * x + 1) / 6, a3 = x * x * x / 6, b0 = (1 - z) * (1 - z) * (1 - z) / 6, b1 = (3 * z * z * z - 6 * z * z + 4) / 6, b2 = (-3 * z * z * z + 3 * z * z + 3 * z + 1) / 6, b3 = z * z * z / 6; int o = i - 1 + (j - 1) * Nx;
            float Row(int q) => g[q] * a0 + g[q + 1] * a1 + g[q + 2] * a2 + g[q + 3] * a3; return Row(o) * b0 + Row(o + Nx) * b1 + Row(o + 2 * Nx) * b2 + Row(o + 3 * Nx) * b3;
        }
    }
}
