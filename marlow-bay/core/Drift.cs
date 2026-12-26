using System;

namespace MarlowBay.Core
{
    /// <summary>Note d'une glissade : angle et vitesse donnent les points, la durée et les enchaînements font monter le multiplicateur, une sortie propre les encaisse, un choc ou un tête-à-queue les perd.</summary>
    public sealed class DriftScore
    {
        /// <summary>Points en jeu, avant multiplicateur ; total encaissé ; meilleure figure ; dernière figure encaissée.</summary>
        public float Run { get; private set; } public float Banked { get; private set; } public float Best { get; private set; } public float Last { get; private set; }
        public float Combo { get; private set; } = 1; public float Angle { get; private set; } public bool On { get; private set; } public float Held { get; private set; } public int Turns { get; private set; } public int Clips { get; private set; }
        /// <summary>Temps restant pour enchaîner avant que la figure soit encaissée, de 0 à 1.</summary>
        public float Grace => Run <= 0 ? 0 : On ? 1 : Math.Max(0, 1 - idle / Patience);
        /// <summary>Ce qui vient de se passer, pour l'affichage : lu une fois.</summary>
        public string Note { get; private set; } = ""; public string Take() { var n = Note; Note = ""; return n; }
        public const float Patience = 1.5f, Least = 12, Slow = 5.5f, MaxCombo = 8; float idle, side, step;

        public void Reset() { Run = Banked = Last = Angle = Held = idle = side = step = 0; Combo = 1; On = false; Turns = Clips = 0; Note = ""; }
        /// <param name="slip">angle entre le nez et la trajectoire, en degrés, signé</param>
        /// <param name="wall">distance au mur ou à la voiture suivie, en mètres (99 si rien)</param>
        public void Step(float dt, float speed, float slip, float wall, bool paved)
        {
            float a = Math.Abs(slip); Angle = slip; if (Run > 0 && a > 125 && speed > 3) { Lose("SPUN OUT"); return; }
            On = paved && speed > Slow && a > Least && a <= 125; if (On)
            {
                idle = 0; Held += dt; step += dt; int s = Math.Sign(slip); if (side != 0 && s != side) { Turns++; Run += 150; Up(1); Note = "TRANSITION"; } side = s;
                float near = wall < 1.6f ? 1.6f : wall < 3 ? 1.25f : 1; Run += dt * Math.Min(a, 60) * .11f * speed * near; if (near > 1.5f && Note == "") Note = "CLOSE CALL"; if (step > 2.5f) { step = 0; Up(.5f); }
            }
            else if (Run > 0 && (idle += dt) > Patience) Bank();
        }
        void Up(float k) => Combo = Math.Min(MaxCombo, Combo + k);
        /// <summary>Point de corde effleuré en glisse.</summary>
        public void Clip() { if (!On) return; Clips++; Run += 250; Up(.5f); Note = "CLIPPING POINT"; }
        public float Bank() { if (Run <= 0) return 0; float v = Run * Combo; Last = v; Banked += v; Best = Math.Max(Best, v); End(); return v; }
        public void Lose(string why) { if (Run <= 0) return; Note = why; Last = 0; End(); }
        void End() { Run = Held = idle = side = step = 0; Combo = 1; On = false; }
        public static string Rank(float points, float gold) => points >= gold * 1.5f ? "S" : points >= gold ? "A" : points >= gold * .6f ? "B" : points >= gold * .3f ? "C" : "D";
    }

    /// <summary>Section de route où l'on vient glisser : points à atteindre pour une, deux et trois étoiles.</summary>
    public sealed class DriftZone { public string Id, Name; public Road R; public float S0, S1; public int[] Goal; public int Stars(float p) { int n = 0; foreach (int g in Goal) if (p >= g) n++; return n; } }

    public static partial class Map
    {
        static DriftZone[] zones;
        /// <summary>Zones de glisse : les portions les plus sinueuses des petites routes, loin les unes des autres.</summary>
        public static DriftZone[] DriftZones { get { if (zones != null) return zones; Ready();
                var all = new System.Collections.Generic.List<(float k, Road r, float a, float b)>(); foreach (var r in Roads) { if (r.Class is RoadClass.Ramp or RoadClass.Highway || r.Name is "Ebisu Road" or "Raven Pass") continue; const float W = 260; for (float a = r.TrimA + 12; a + W < r.Length - r.TrimB - 12; a += 40) { float t = 0; for (float s = a; s < a + W; s += 10) { var u = r.Dir(s); var v = r.Dir(s + 10); t += Math.Abs((float)Math.Atan2(u.X * v.Z - u.Z * v.X, u.X * v.X + u.Z * v.Z)); } all.Add((t, r, a, a + W)); } }
                all.Sort((x, y) => x.k != y.k ? y.k.CompareTo(x.k) : x.r.Seed != y.r.Seed ? x.r.Seed.CompareTo(y.r.Seed) : x.a.CompareTo(y.a)); var l = new System.Collections.Generic.List<DriftZone>(); foreach (var (k, r, a, b) in all) { if (l.Count == 8) break; var c = r.At((a + b) * .5f); bool far = true; foreach (var z in l) if (z.Name == r.Name + " Drift" || P2.Distance(z.R.At((z.S0 + z.S1) * .5f), c) < 500) far = false; if (far) l.Add(new DriftZone { Id = "z" + l.Count, Name = r.Name + " Drift", R = r, S0 = a, S1 = b, Goal = new[] { 1500, 4000, 9000 } }); }
                // Ridge Road est coupée par le col : sa place, la troisième, revient aux lacets ; le bas du col vient à la fin. Les autres gardent la leur.
                var pass = Raven; l.RemoveAll(z => z.Name == "Ridge Road Drift"); while (l.Count > 7) l.RemoveAt(7); l.Insert(Math.Min(2, l.Count), new DriftZone { Name = "Raven Hairpins", R = pass, S0 = pass.Length - 760, S1 = pass.Length - 330, Goal = new[] { 2000, 5500, 12000 } }); l.Add(new DriftZone { Name = "Raven Esses", R = pass, S0 = 190, S1 = 560, Goal = new[] { 1800, 5000, 11000 } }); for (int i = 0; i < l.Count; i++) l[i].Id = "z" + i;
                return zones = l.ToArray(); } }
        /// <summary>Points de corde d'Ebisu : abscisse sur la boucle et côté (1 à droite). Au mur de la ligne droite, puis à l'intérieur de chaque virage serré.</summary>
        public static readonly (float s, int side)[] MinamiClips = { (150, -1), (215, 1), (290, 1), (420, -1), (505, 1), (580, 1), (660, -1), (860, -1), (945, -1), (40, 1) };
    }
}
