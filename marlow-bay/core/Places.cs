using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>Les lieux hors de la ville : tracé du circuit, bosses du motocross, quais et pontons. Tout est calculé, comme le reste du sol.</summary>
    public static partial class Map
    {
        // ---- Circuits --------------------------------------------------------------------
        /// <summary>Boucle fermée : le dernier point rejoint le premier. `At` et `Project` s'utilisent modulo la longueur.</summary>
        static Road Ringed(string name, params double[] xz)
        {
            var c = Pairs(xz); int n = c.Length; var ext = new List<P2>(); for (int i = -3; i < n + 4; i++) ext.Add(c[((i % n) + n) % n]); var fine = Curve(ext.ToArray(), true); int a = 0, b = 0; float da = 1e9f, db = 1e9f; for (int i = 0; i < fine.Length; i++) { float d = P2.Distance(fine[i], c[0]); if (i < fine.Length / 2 ? d < da : d < db) { if (i < fine.Length / 2) { a = i; da = d; } else { b = i; db = d; } } }
            var p = new List<P2>(); for (int i = a; i < b; i++) p.Add(fine[i]); p.Add(fine[a]); var r = new Road { Name = name, Class = RoadClass.Track }; r.Shape(Even(p)); int m = r.P.Length - 1; var x = r.M[0] + r.M[m]; r.M[0] = r.M[m] = x * (1 / Math.Max(1e-3f, x.Length)); return r;
        }
        static Road lap, dirt; static readonly object laps = new object();
        public const float LapHalf = 6.2f, DirtHalf = 4.6f;
        /// <summary>Cape Speedway : grande ligne droite au nord, épingle à l'est, enchaînement au milieu. Sens horaire.</summary>
        public static Road Lap { get { if (lap == null) lock (laps) lap ??= Ringed("Cape Speedway", -230, -158, -130, -158, -66, -163, -24, -190, -12, -242, -30, -300, -84, -336, -144, -324, -166, -280, -152, -238, -176, -207, -218, -210, -243, -246, -252, -300, -290, -336, -360, -341, -424, -330, -456, -286, -458, -226, -438, -180, -394, -159, -320, -158); return lap; } }
        /// <summary>Old Quarry : quatre rangées reliées par des virages relevés, plus un retour à l'ouest.</summary>
        public static Road Dirt { get { if (dirt == null) lock (laps) dirt ??= Ringed("Old Quarry", -760, -246, -690, -246, -625, -246, -592, -251, -578, -266, -592, -281, -630, -283, -690, -281, -720, -286, -730, -300, -718, -314, -680, -317, -620, -316, -590, -319, -576, -333, -590, -346, -630, -348, -700, -347, -765, -346, -792, -334, -801, -300, -797, -266, -784, -250); return dirt; } }
        public static float Wrap(float s, float length) { s %= length; return s < 0 ? s + length : s; }
        /// <summary>Courbure signée (1/m), positive à droite, moyennée sur quelques mètres.</summary>
        public static float Bend(Road loop, float s, float reach = 7) { var a = loop.Dir(Wrap(s - reach, loop.Length)); var b = loop.Dir(Wrap(s + reach, loop.Length)); return (float)Math.Atan2(a.Z * b.X - a.X * b.Z, a.X * b.X + a.Z * b.Z) / (2 * reach); }

        // ---- Bosses ----------------------------------------------------------------------
        /// <summary>Tremplins : début, montée, plat, descente, hauteur. Un plat négatif donne une série de bosses (nombre, longueur, creux).</summary>
        static readonly (float S, float Up, float Top, float Down, float H)[] Jumps = { (58, 11, 7, 14, 1.9f), (108, 6, 0, 6, .9f), (120, 6, 0, 6, .9f), (132, 6, 0, 6, .9f), (297, 10, 5, 13, 1.7f), (422, 13, 11, 17, 2.7f), (585, 10, 26, 14, 1.6f), (662, 6, 0, 7, 1f), (675, 6, 0, 7, 1f), (792, 11, 6, 13, 1.5f) };
        public const float WhoopFrom = 236, WhoopTo = 285;
        static float Ease(float t) => t <= 0 ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t);
        /// <summary>Hauteur de l'axe de la piste de terre au-dessus du terrain.</summary>
        public static float Hop(float s)
        {
            float y = 0; foreach (var j in Jumps) { float t = s - j.S; if (t <= 0 || t >= j.Up + j.Top + j.Down) continue; y = Math.Max(y, j.H * (t < j.Up ? Ease(t / j.Up) : t < j.Up + j.Top ? 1 : 1 - Ease((t - j.Up - j.Top) / j.Down))); }
            if (s > WhoopFrom && s < WhoopTo) { float e = Math.Min(1, Math.Min(s - WhoopFrom, WhoopTo - s) / 5); y = Math.Max(y, .32f * e * (1 - (float)Math.Cos((s - WhoopFrom) * 2 * Math.PI / 7))); } return y;
        }
        const float Cell = .5f; static float[] bumps; static int bw, bh; static float bx, bz;
        static float[] Heap()
        {
            var f = Quarry; bx = f.Center.X - f.W * .5f; bz = f.Center.Z - f.D * .5f; bw = (int)(f.W / Cell) + 2; bh = (int)(f.D / Cell) + 2; var g = new float[bw * bh]; var r = Dirt;
            System.Threading.Tasks.Parallel.For(0, bh, j => { for (int i = 0; i < bw; i++) { var p = new P2(bx + i * Cell, bz + j * Cell); float d = r.Project(p, out float s, out float side); if (d > 13) continue; float k = Bend(r, s, 9), top = Hop(s), over = Math.Abs(side), outer = -Math.Sign(k) * side; if (outer > .5f) top += Math.Min(1.5f, (outer - .5f) * .36f * Math.Min(1, Math.Abs(k) * 20)); float slack = Math.Max(0, over - DirtHalf); g[i + j * bw] = top * (1 - Ease(slack / (.7f + top * 1.5f))); } }); return g;
        }
        /// <summary>Hauteur ajoutée au terrain par les bosses et les virages relevés.</summary>
        public static float Bump(P2 p)
        {
            if (!Quarry.Has(p, -1)) return 0; if (bumps == null) lock (laps) bumps ??= Heap(); float x = (p.X - bx) / Cell, z = (p.Z - bz) / Cell; int i = (int)x, j = (int)z; x -= i; z -= j; int o = i + j * bw; float a = bumps[o] + (bumps[o + 1] - bumps[o]) * x, b = bumps[o + bw] + (bumps[o + bw + 1] - bumps[o + bw]) * x; return a + (b - a) * z;
        }

        // ---- Quais et pontons ------------------------------------------------------------
        /// <summary>Plancher posé au-dessus de l'eau : rectangle, hauteurs aux deux bouts dans le sens est-ouest.</summary>
        public readonly struct Deck { public readonly float X0, Z0, X1, Z1, Y0, Y1; public readonly bool Quay; public Deck(float x0, float z0, float x1, float z1, float y0, float y1, bool quay) { X0 = x0; Z0 = z0; X1 = x1; Z1 = z1; Y0 = y0; Y1 = y1; Quay = quay; } public float At(P2 p) => p.X < X0 || p.X > X1 || p.Z < Z0 || p.Z > Z1 ? float.NaN : Y0 + (Y1 - Y0) * (p.X - X0) / (X1 - X0); }
        public const float Float = .62f; public static readonly float[] Pontoons = { 1788, 1842, 1896 }; public const float PierX = 2304, PierEnd = 2414;
        public static readonly Deck[] Decks = Planks();
        static Deck[] Planks()
        {
            var l = new List<Deck> { new Deck(2304, -392, 2336, -172, 2.52f, 2.52f, true), new Deck(2150, -392, 2304, -368, 2.52f, 2.52f, true), new Deck(2284, 1756, PierX, 1954, 2.32f, 2.32f, true) };
            foreach (float z in Pontoons) { l.Add(new Deck(PierX, z - 1.3f, PierX + 11, z + 1.3f, 2.32f, Float, false)); l.Add(new Deck(PierX + 11, z - 1.6f, PierEnd, z + 1.6f, Float, Float, false)); for (int i = 0; i < 7; i++) foreach (int e in new[] { -1, 1 }) { float x = PierX + 17 + i * 14; l.Add(new Deck(x, e > 0 ? z + 1.6f : z - 12.6f, x + 1.1f, e > 0 ? z + 12.6f : z - 1.6f, Float, Float, false)); } }
            return l.ToArray();
        }
        /// <summary>Hauteur du plancher sous un point, s'il y en a un.</summary>
        public static bool OnDeck(P2 p, out float y) { y = 0; if (p.X < 2150 || p.Z > -170 && p.Z < 1755) return false; bool on = false; foreach (var d in Decks) { float h = d.At(p); if (!float.IsNaN(h) && (!on || h > y)) { y = h; on = true; } } return on; }

        /// <summary>Le sol d'un lieu aménagé est-il revêtu ici ?</summary>
        public static bool Hard(P2 p)
        {
            foreach (var f in Fields)
            {
                if (!f.Has(p, 14)) continue; switch (f.Kind)
                {
                    case Grounds.Fort: return f.Has(p); case Grounds.Aerodrome: return f.OnRunway(p, 1) || p.X > 728; case Grounds.Harbor: case Grounds.Marina: return f.Has(p, 14); case Grounds.Fair: case Grounds.Neon: case Grounds.Football: return f.Has(p);
                    case Grounds.Circuit: return p.Z > -147 && p.Z < -84 && p.X > -400 && p.X < -60 || Lap.Project(p, out _, out _) < LapHalf + 1.1f; case Grounds.Touge: return MinamiEdge(p) < .3f; default: return false;
                }
            }
            return false;
        }
    }
}
