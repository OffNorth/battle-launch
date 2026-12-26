using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    public enum RoadClass { Track, Lane, Street, Avenue, Boulevard, Ramp, Highway }
    public enum NodeKind { Bend, Stop, Lights, Round, Gore, End }

    /// <summary>Tronçon de route entre deux carrefours : un axe courbe échantillonné à pas constant, et son profil.</summary>
    public sealed class Road
    {
        static readonly float[] Halves = { 3.3f, 3.2f, 5.2f, 7.6f, 11.4f, 3.6f, 10.6f }, Walks = { 1.2f, 2f, 3.5f, 3.6f, 4.2f, 1.4f, 2f }, Speeds = { 14, 8, 12.5f, 14.5f, 16, 17, 29 };
        static readonly float[][] Offsets = { new[] { 1.7f }, new[] { 1.6f }, new[] { 1.75f }, new[] { 5.5f, 1.95f }, new[] { 7.25f, 3.95f }, new[] { 0f }, new[] { 6.4f, 2.9f } };
        /// <summary>`Seed` : numéro stable pour tirer au sort le bâti et le mobilier ; une route ajoutée plus tard ne change rien ailleurs. `Fresh` : route de ce genre.</summary>
        public int Seed; public bool Fresh, Late, Last; /// <summary>Vague de construction : 0 d'origine, 1 raccordements, 2 l'île et ses ponts, 3 Little Verona, dont le bâti est à part, 4 Halo Heights, bâti en dernier.</summary>
        public bool Halo; /// <summary>Rue de Neon Quarter : elle guide voitures et passants, mais son sol, plat et sans bordure, est celui du modèle.</summary>
        public bool Inner; public float Kerb => Inner ? 0 : Map.Curb;
        public int Wave => Halo ? 4 : Last ? 3 : Late ? 2 : Fresh ? 1 : 0;
        /// <summary>Route de montagne goudronnée : plus large, avec des lignes peintes.</summary>
        public bool Tar; /// <summary>Rue de terre battue, bordée de maisons.</summary>
        public bool Raw;
        public int Id, A, B; public RoadClass Class; public string Name = "";
        /// <summary>Axe, et normale vers la droite (de A vers B) corrigée aux angles : `P + M·d` reste à la distance d de l'axe.</summary>
        public P2[] P, M;
        public float Step, Length, TrimA, TrimB; P2 low, high;
        /// <summary>Profil propre de la chaussée (null : elle épouse le relief), et tronçons portés par un ouvrage.</summary>
        public float[] Y; public bool[] Air;
        public float Half => Tar ? 4.4f : Halves[(int)Class]; public float Walk => Walks[(int)Class]; public float Speed => Tar ? 17 : Speeds[(int)Class];
        public bool OneWay => Class == RoadClass.Ramp; public int Lanes => Offsets[(int)Class].Length;
        /// <summary>Trottoirs, lampadaires et façades : pas sur les voies rapides ni en montagne.</summary>
        public bool Urban => Class >= RoadClass.Lane && Class <= RoadClass.Boulevard; public bool Paved => Urban;
        /// <summary>Distance à l'axe de la file k (0 = la plus à droite).</summary>
        public float Lane(int k) { if (Tar) return 2.25f; var o = Offsets[(int)Class]; return o[Math.Min(k, o.Length - 1)]; }
        public static float HalfOf(RoadClass c) => Halves[(int)c];

        public void Shape(P2[] p)
        {
            P = p; int n = p.Length - 1; Length = 0; low = high = p[0]; foreach (var q in p) { low = new P2(Math.Min(low.X, q.X), Math.Min(low.Z, q.Z)); high = new P2(Math.Max(high.X, q.X), Math.Max(high.Z, q.Z)); } for (int i = 0; i < n; i++) Length += P2.Distance(p[i], p[i + 1]); Step = Length / n; M = new P2[n + 1]; P2 last = default;
            for (int i = 0; i <= n; i++) { var d = i < n ? p[i + 1] - p[i] : last; float l = d.Length; d = l > 1e-5f ? d * (1 / l) : last; var r = new P2(d.Z, -d.X); if (i > 0 && i < n) { var q = new P2(last.Z, -last.X); var m = r + q; float k = 2 / Math.Max(.5f, m.X * m.X + m.Z * m.Z); M[i] = m * k; } else M[i] = r; last = d; }
        }
        public bool Box(P2 p, float m) => p.X > low.X - m && p.X < high.X + m && p.Z > low.Z - m && p.Z < high.Z + m;
        int Seg(float s, out float t) { float x = Math.Max(0, Math.Min(P.Length - 1.0001f, s / Step)); int i = (int)x; t = x - i; return i; }
        /// <summary>Point à l'abscisse s, décalé de d vers la droite.</summary>
        public P2 At(float s, float d = 0) { int i = Seg(s, out float t); var a = P[i] + M[i] * d; return a + (P[i + 1] + M[i + 1] * d - a) * t; }
        public P2 Dir(float s) { int i = Seg(s, out _); var d = P[i + 1] - P[i]; return d * (1 / Math.Max(1e-5f, d.Length)); }
        /// <summary>Direction lissée entre deux segments, pour poser des objets le long d'une courbe.</summary>
        public P2 Along(float s) { int i = Seg(s, out float t); var r = M[i] + (M[i + 1] - M[i]) * t; float l = Math.Max(1e-5f, r.Length); return new P2(-r.Z / l, r.X / l); }
        public float Level(float s) { int i = Seg(s, out float t); return Y[i] + (Y[i + 1] - Y[i]) * t; }
        /// <summary>Extrémités où la chaussée rejoint un carrefour posé sur le terrain : le profil propre s'y efface.</summary>
        public bool FadeA = true, FadeB = true;
        public float Own(float s) => Y == null ? 0 : (float)((FadeA ? Map.Smooth(0, 24, s - TrimA) : 1) * (FadeB ? Map.Smooth(0, 24, Length - TrimB - s) : 1));
        /// <summary>1 là où la route touche terre, 0 sur un ouvrage.</summary>
        public float Land(float s) { if (Air == null) return 1; int i = Seg(s, out float t); return (Air[i] ? 0 : 1 - t) + (Air[i + 1] ? 0 : t); }
        /// <summary>Hauteur de la chaussée en un point dont on connaît le terrain.</summary>
        public float Surface(float s, P2 p, float land) { if (Y == null) return land; float g = Own(s); return g >= 1 ? Level(s) : Map.Relief(p) * (1 - g) + Level(s) * g; }
        public bool Bridge(float s) { if (Air == null) return false; int i = Seg(s, out float t); return Air[i] && Air[i + 1]; }
        /// <summary>Coordonnées (s, d) d'un point dans le segment i : exactement l'inverse de `At`, onglets compris. Rend la distance à l'axe.</summary>
        public float Project(int i, P2 p, out float s, out float d)
        {
            var a = P[i]; var e = P[i + 1] - a; float l = e.Length; e *= 1 / l; var q = p - a; float x = q.X * e.X + q.Z * e.Z, y = q.X * e.Z - q.Z * e.X, a0 = y * (M[i].X * e.X + M[i].Z * e.Z), w = l + y * (M[i + 1].X * e.X + M[i + 1].Z * e.Z) - a0, t = w > .3f ? (x - a0) / w : x / l;
            if (t >= 0 && t <= 1) { s = (i + t) * Step; d = y; y = Math.Abs(y); float over = x < 0 ? -x : x > l ? x - l : 0; return over > .5f + .25f * y ? (float)Math.Sqrt(y * y + over * over) : y; } int k = t < 0 ? 0 : 1; s = (i + k) * Step; float far = P2.Distance(p, P[i + k]); d = y >= 0 ? far : -far; return far + 1e-3f;
        }
        public float Project(P2 p, out float s, out float d) { float best = float.MaxValue; s = d = 0; for (int i = 0; i + 1 < P.Length; i++) { float f = Project(i, p, out float a, out float b); if (f < best) { best = f; s = a; d = b; } } return best; }
        public int End(int node) => node == A ? B : A;
    }

    /// <summary>Branche d'un carrefour, vue depuis son centre : `Fwd` si la route en part dans le sens de ses abscisses.</summary>
    public struct Arm
    {
        public Road R; public bool Fwd; public float Angle;
        /// <summary>Point à la distance s du centre, décalé vers la gauche quand on s'éloigne.</summary>
        public P2 At(float s, float left) => Fwd ? R.At(s, -left) : R.At(R.Length - s, left);
        public P2 Dir(float s) => Fwd ? R.Dir(s) : R.Dir(R.Length - s) * -1f;
        public float Trim { get => Fwd ? R.TrimA : R.TrimB; set { if (Fwd) R.TrimA = value; else R.TrimB = value; } }
        public float Station(float s) => Fwd ? s : R.Length - s;
    }

    /// <summary>Angle de trottoir entre deux branches consécutives : bordure et fond du trottoir, de même nombre de points.</summary>
    public sealed class Elbow { public P2[] Kerb, Back; public float FootA, FootB; public bool Wide; }

    /// <summary>Carrefour : ses branches dans l'ordre inverse des aiguilles d'une montre, et ses bordures.</summary>
    public sealed class Junction
    {
        public int Id; public bool Fresh; public P2 Pos; /// <summary>Hauteur des bordures : nulle quand toutes les rues sont dans Neon Quarter.</summary>
        public float Kerbs => Array.TrueForAll(Arms, a => a.R.Inner) ? 0 : Map.Curb; public NodeKind Kind; public Arm[] Arms = Array.Empty<Arm>(); public Elbow[] Corners = Array.Empty<Elbow>();
        /// <summary>Rayons de l'îlot et de la chaussée d'un rond-point.</summary>
        public float Ri, Ro, Reach, Level = float.NaN; public P2[] Kerb = Array.Empty<P2>(), Back = Array.Empty<P2>(); public int[] Phase = Array.Empty<int>(); public float[] Times = Array.Empty<float>(); public int Phases, Offset;
        public int Find(Road r, bool fwd) { for (int i = 0; i < Arms.Length; i++) if (Arms[i].R == r && Arms[i].Fwd == fwd) return i; return -1; }
    }

    public static partial class Map
    {
        public static readonly List<Road> Roads = new List<Road>(); public static readonly List<Junction> Nodes = new List<Junction>();
        static readonly List<string> faults = new List<string>(); public static IReadOnlyList<string> Faults { get { Ready(); return faults; } }
        static readonly object gate = new object(); static volatile bool ready;
        public static void Ready() { if (ready) return; lock (gate) { if (ready) return; Grid(); Build(); ready = true; } }

        // ---- Construction du graphe --------------------------------------------------------
        const float Sample = 4.5f;
        static int Spot(P2 p) { foreach (var n in Nodes) if (P2.Distance(n.Pos, p) < .6f) return n.Id; Nodes.Add(new Junction { Id = Nodes.Count, Pos = p }); return Nodes.Count - 1; }
        /// <summary>Courbe lisse par des points donnés, rééchantillonnée à pas constant.</summary>
        static P2[] Curve(P2[] c, bool world)
        {
            var dense = new List<P2>(); P2 T(P2 q) => world ? q : At(q.X, q.Z);
            for (int k = 0; k + 1 < c.Length; k++)
            {
                P2 a = c[k], b = c[k + 1], p = k > 0 ? c[k - 1] : a * 2 - b, q = k + 2 < c.Length ? c[k + 2] : b * 2 - a; int n = Math.Max(24, (int)(P2.Distance(T(a), T(b)) / 1.5f));
                float ta = (float)Math.Sqrt(P2.Distance(p, a)), tb = (float)Math.Sqrt(P2.Distance(a, b)), tc = (float)Math.Sqrt(P2.Distance(b, q)); if (ta < 1e-4f) ta = tb; if (tc < 1e-4f) tc = tb;
                var m1 = (a - p) * (tb / ta) - (b - p) * (tb / (ta + tb)) + (b - a); var m2 = (b - a) - (q - a) * (tb / (tb + tc)) + (q - b) * (tb / tc);
                if (c.Length == 2) { m1 = b - a; m2 = m1; }
                for (int i = 0; i < n; i++) { float t = (float)i / n, t2 = t * t, t3 = t2 * t; dense.Add(T(a * (2 * t3 - 3 * t2 + 1) + m1 * (t3 - 2 * t2 + t) + b * (3 * t2 - 2 * t3) + m2 * (t3 - t2))); }
            }
            dense.Add(T(c[c.Length - 1])); return Even(dense);
        }
        static P2[] Even(List<P2> d)
        {
            double len = 0; for (int i = 1; i < d.Count; i++) len += P2.Distance(d[i - 1], d[i]); int n = Math.Max(2, (int)Math.Round(len / Sample)); var r = new P2[n + 1]; r[0] = d[0]; r[n] = d[d.Count - 1]; double at = 0; int k = 1;
            for (int i = 1; i < d.Count && k < n; i++) { double l = P2.Distance(d[i - 1], d[i]); while (k < n && at + l >= len * k / n) { r[k] = d[i - 1] + (d[i] - d[i - 1]) * (float)((len * k / n - at) / Math.Max(1e-9, l)); k++; } at += l; }
            for (; k < n; k++) r[k] = d[d.Count - 1]; return r;
        }
        static Road Add(RoadClass c, string name, P2[] p) { var r = new Road { Class = c, Name = name, Id = Roads.Count }; r.Shape(p); r.A = Spot(p[0]); r.B = Spot(p[p.Length - 1]); Roads.Add(r); return r; }
        /// <summary>Tracé en mailles (u, v) : lisse, coupé et raccordé aux routes déjà posées.</summary>
        static void Draw(RoadClass c, string name, params double[] uv) => Lay(c, name, Curve(Pairs(uv), false));
        /// <summary>Même chose en mètres, hors de la ville.</summary>
        static void Path(RoadClass c, string name, params double[] xz) => Lay(c, name, Curve(Pairs(xz), true));
        static P2[] Pairs(double[] q) { var r = new P2[q.Length / 2]; for (int i = 0; i < r.Length; i++) r[i] = new P2((float)q[2 * i], (float)q[2 * i + 1]); return r; }
        /// <summary>Arc de cercle en mailles, angles en degrés.</summary>
        static double[] Bow(double u, double v, double ru, double rv, double a, double b) { int n = Math.Max(3, (int)(Math.Abs(b - a) / 15)); var r = new double[2 * n + 2]; for (int i = 0; i <= n; i++) { double g = (a + (b - a) * i / n) * Math.PI / 180; r[2 * i] = u + ru * Math.Cos(g); r[2 * i + 1] = v + rv * Math.Sin(g); } return r; }

        /// <summary>Nœud au point donné : celui qui existe déjà tout près, sinon la route qui passe là est coupée en deux.</summary>
        static P2 Hook(P2 p, float near)
        {
            Junction best = null; float bd = 13; foreach (var n in Nodes) { float d = P2.Distance(n.Pos, p); if (d < bd && Roads.Exists(r => r.A == n.Id || r.B == n.Id)) { bd = d; best = n; } } if (best != null) return best.Pos;
            Road road = null; float s = 0; bd = near; foreach (var r in Roads) { if (r.Class >= RoadClass.Ramp || !r.Box(p, near)) continue; float d = r.Project(p, out float t, out _); if (d < bd) { bd = d; road = r; s = t; } } if (road == null) return p;
            if (s < 9) return road.P[0]; if (s > road.Length - 9) return road.P[road.P.Length - 1]; var a = new List<P2>(); var b = new List<P2>(); var m = road.At(s); for (int i = 0; i < road.P.Length; i++) { float q = i * road.Step; if (q < s - .5f) a.Add(road.P[i]); else if (q > s + .5f) b.Add(road.P[i]); } a.Add(m); b.Insert(0, m); road.Shape(Even(a)); road.B = Spot(m); Add(road.Class, road.Name, Even(b)); return m;
        }
        static void Lay(RoadClass c, string name, P2[] line)
        {
            line[0] = Hook(line[0], 18); line[line.Length - 1] = Hook(line[line.Length - 1], 18); var hits = new List<(float t, P2 p)>();
            for (int k = 0; k + 1 < line.Length; k++)
            {
                P2 a = line[k], b = line[k + 1], e = b - a, mid = (a + b) * .5f; foreach (var r in Roads) { if (!r.Box(mid, Sample) || r.Class >= RoadClass.Ramp != c >= RoadClass.Ramp) continue; for (int i = 0; i + 1 < r.P.Length; i++) { P2 o = r.P[i], f = r.P[i + 1] - o; float det = e.X * f.Z - e.Z * f.X; if (Math.Abs(det) < 1e-6f) continue; var w = o - a; float x = (w.X * f.Z - w.Z * f.X) / det, y = (w.X * e.Z - w.Z * e.X) / det; if (x >= -.001f && x <= 1.001f && y >= -.001f && y <= 1.001f) hits.Add((k + x, a + e * x)); } }
            }
            // Une rue qui finit juste au bord de la nouvelle s'y raccorde aussi.
            foreach (var r in Roads) if (r.Class >= RoadClass.Ramp == c >= RoadClass.Ramp) foreach (var q in new[] { r.P[0], r.P[r.P.Length - 1] }) { float bd = 9, t = -1; for (int k = 0; k + 1 < line.Length; k++) { var e = line[k + 1] - line[k]; var w = q - line[k]; float x = Math.Max(0, Math.Min(1, (w.X * e.X + w.Z * e.Z) / (e.X * e.X + e.Z * e.Z))), d = (w - e * x).Length; if (d < bd) { bd = d; t = k + x; } } if (t >= 0) hits.Add((t, q)); }
            hits.Sort((x, y) => x.t.CompareTo(y.t)); float step = P2.Distance(line[0], line[1]); var stops = new List<(float t, P2 p)> { (0, line[0]) };
            foreach (var h in hits) { if (P2.Distance(h.p, stops[stops.Count - 1].p) < 14 || P2.Distance(h.p, line[line.Length - 1]) < 14) continue; stops.Add((h.t, Hook(h.p, 4))); } stops.Add((line.Length - 1, line[line.Length - 1]));
            for (int k = 0; k + 1 < stops.Count; k++) { var q = new List<P2> { stops[k].p }; for (int i = (int)Math.Ceiling(stops[k].t); i <= stops[k + 1].t; i++) if (P2.Distance(line[i], stops[k].p) > 2 && P2.Distance(line[i], stops[k + 1].p) > 2) q.Add(line[i]); q.Add(stops[k + 1].p); Add(c, name, Even(q)); }
        }
        static Road At(double u, double v, out float s) { var p = At(u, v); Road best = null; float bd = 12; s = 0; foreach (var r in Roads) if (r.Box(p, 14)) { float d = r.Project(p, out float t, out _); if (d < bd) { bd = d; best = r; s = t; } } if (best == null) faults.Add($"rien en ({u:0.00}, {v:0.00})"); return best; }
        static void Erase(double u, double v) { var r = At(u, v, out _); if (r != null) Roads.Remove(r); }
        static void Circle(double u, double v, float ri, float ro) { var p = At(u, v); Junction best = null; float bd = 15; foreach (var n in Nodes) { float d = P2.Distance(n.Pos, p); if (d < bd) { bd = d; best = n; } } if (best == null) { faults.Add($"pas de carrefour en ({u}, {v})"); return; } best.Kind = NodeKind.Round; best.Ri = ri; best.Ro = ro; }

        static void Build()
        {
            const RoadClass S = RoadClass.Street, A = RoadClass.Avenue, B = RoadClass.Boulevard;
            // Grands axes.
            Draw(B, "Southgate Boulevard", 0, 3, 16, 3); Draw(B, "Northgate Boulevard", 0, 10, 16, 10); Draw(A, "South Quay", 0, 6, 16, 6); Draw(A, "North Quay", 0, 7, 16, 7);
            Draw(B, "Marlow Boulevard", 6, 0, 6, 14); Draw(B, "Meridian Boulevard", 11, 0, 11, 14); Draw(B, "Bayfront Drive", 16, 0, 16, 11.1);
            Draw(S, "Breakwater Road", 3, 0, 16, 0); Draw(S, "Orchard Ring", 3, 0, 1.5, .4, .45, 1.5, 0, 3); Draw(S, "Fennel Lane", 0, 3, 0, 6); Draw(S, "Fennel Lane", 0, 7, 0, 10); Draw(S, "Hillside Road", 0, 10, .15, 12, 1.3, 13.6, 3, 14); Draw(S, "Northshore Road", 3, 14, 11, 14);
            Draw(A, "Juniper Avenue", 3, 0, 3, 10); Draw(A, "Lantern Avenue", 13, 0, 13, 10); Draw(S, "Millstream Road", 1, 6, 1, 7); Draw(A, "Freight Avenue", 6, 1, 16, 1);
            // Quartier de l'Étoile : une grande place, sept avenues et une rue circulaire.
            Draw(A, "Exchange Avenue", 8, 3, 8, 6, 8.45, 7, 8.4, 7.75, 8.5, 8.5); Draw(A, "Marlow Avenue", 8.5, 8.5, 7.75, 7.9, 6, 7); Draw(A, "Gardens Avenue", 8.5, 8.5, 7.62, 8.75, 6, 10); Draw(A, "Exchange Avenue", 8.5, 8.5, 8.25, 9.35, 8.2, 10); Draw(A, "Arena Avenue", 8.5, 8.5, 9.3, 9.05, 10, 10); Draw(A, "Heron Avenue", 8.5, 8.5, 9.35, 8.22, 11, 8.5); Draw(A, "Bridge Avenue", 8.5, 8.5, 9.0, 7.6, 10, 7);
            Draw(S, "Circle Street", Bow(8.5, 8.5, .92, .92, 180, 360)); Draw(S, "Circle Street", Bow(8.5, 8.5, .92, .92, 0, 180)); Draw(S, "College Street", 3, 8.5, 4.4, 8.7, 6, 8.4);
            // Orchard Rows, au sud-ouest : croissants, impasses et rues en éventail.
            Draw(S, "Larkspur Street", 3, 1.5, 4, 1.75, 5, 1.5, 6, 1.6); Draw(S, "Pippin Crescent", 3.7, 0, 3.72, .5, 4.2, .88, 4.9, .84, 5.3, .45, 5.3, 0); Draw(S, "Orchard Way", 4.5, 1.65, 4.45, 2.3, 5, 3); Draw(S, "Quince Close", 5.25, 1.5, 5.3, 2.35); Draw(S, "Medlar Close", 3.52, 3, 3.6, 2.25);
            Draw(S, "Millstream Road", 3, 1.5, 1.8, 1.3, .55, 1.4); Draw(S, "Barley Lane", 1.65, 1.32, 1.6, 3); Draw(S, "Barley Lane", 1.6, 3, 1.4, 4.3, 1.7, 6); Draw(S, "Fennel Road", 0, 4.5, 1.45, 4.3, 3, 4.3);
            Draw(S, "Inner Crescent", Bow(6, 3, 1, 1, 90, 180)); Draw(S, "Outer Crescent", Bow(6, 3, 2, 2, 90, 180)); Draw(S, "Sundial Street", 5.293, 3.707, 4.586, 4.414, 3.8, 5.0, 3, 5.15); Draw(S, "Cedar Street", 3.85, 4.97, 4.1, 5.5, 4.2, 6); Draw(S, "Damson Street", 5.36, 4.9, 5.2, 5.5, 5.25, 6);
            // Le campus et la campagne au nord de la rivière.
            Draw(S, "Scholars Walk", 4.4, 7, 4.45, 8.68, 4.5, 10); Draw(S, "Mill Road", 1.5, 7, 1.4, 8.5, 1.7, 10); Draw(S, "Mill Road", 0, 8.6, 1.4, 8.5, 3, 8.5);
            // La colline des vergers : une rue en anneau autour du sommet.
            Draw(S, "Hilltop Circle", Bow(3.9, 12.3, 1, .95, 180, 360)); Draw(S, "Hilltop Circle", Bow(3.9, 12.3, 1, .95, 0, 180)); Draw(A, "Juniper Avenue", 3, 10, 2.95, 10.6, 3.35, 11.05, 3.9, 11.35); Draw(S, "Thistle Street", 4.9, 12.3, 6, 12); Draw(S, "Larch Street", 3.9, 13.25, 4.2, 14); Draw(S, "Beech Street", 2.9, 12.3, 1.6, 12, .15, 12); Draw(S, "Willow Street", 6, 11, 5.2, 11.1, 4.55, 10.6, 4.5, 10); Draw(S, "Pear Tree Close", 1.6, 12, 1.7, 11.1);
            // Vieux quai nord, autour des jardins et de l'arène.
            Draw(S, "Copper Street", 7, 10, 7, 14); Draw(S, "Ledger Street", 9, 10, 9, 14); Draw(S, "Gardens Street", 6, 12, 11, 12); Draw(S, "Arena Street", 9, 11, 11, 11); Draw(S, "Pelican Street", 10, 10, 10, 14); Draw(S, "Weavers Street", 6, 13, 11, 13); Draw(S, "Potters Street", 8, 12, 8, 14);
            // Ledger Hill sud, Lantern Strip.
            Draw(S, "Copper Street", 7, 3, 7, 6); Draw(S, "Mint Street", 9, 3, 9, 6); Draw(S, "Pelican Street", 10, 3, 10, 6); Draw(S, "Foundry Street", 12, 3, 12, 6); Draw(S, "Gull Street", 14, 3, 14, 6); Draw(S, "Saltmarsh Street", 15, 3, 15, 6); Draw(S, "Chandler Street", 6, 4, 16, 4); Draw(S, "Lantern Street", 6, 5, 16, 5);
            // Vieux quai sud, fonderie et port.
            Draw(S, "Anchor Street", 6, 2, 16, 2); Draw(S, "Cooper Street", 7, 0, 7, 3); Draw(S, "Market Street", 8, 0, 8, 3); Draw(S, "Tar Street", 9, 0, 9, 3); Draw(S, "Forge Street", 10, 1, 10, 3); Draw(S, "Foundry Street", 12, 0, 12, 3); Draw(S, "Gull Street", 14, 0, 14, 3);
            // Market Mile, face à la baie.
            Draw(S, "Foundry Street", 12, 7, 12, 11); Draw(S, "Gull Street", 14, 7, 14, 10); Draw(S, "Saltmarsh Street", 15, 7, 15, 10); Draw(S, "Tailor Street", 11, 8, 16, 8); Draw(S, "Glover Street", 11, 9, 16, 9);
            // Heron Point : des routes en lacets sur la colline.
            Draw(A, "Heron Point Road", 16, 11.1, 15.8, 12.1, 15.2, 13, 14.3, 13.65, 13.1, 13.95, 12, 13.75, 11, 14); Draw(S, "Belvedere Road", 13, 10, 13.05, 11.1, 13.4, 11.9, 14.1, 12.2, 14.9, 11.9, 15.1, 11, 14.6, 10); Draw(S, "Summit Drive", 13.4, 11.9, 13.2, 12.8, 13.6, 13.8); Draw(S, "Terrace Road", 11, 12, 12.1, 12.2, 13.2, 12.8); Draw(S, "Lookout Close", 14.1, 12.2, 14.4, 12.95); Draw(S, "Willow Street", 11, 11, 12, 11, 13.05, 11.1);
            Thin(6, 3, 12, 6, .2, 1); Thin(12, 3, 16, 6, .3, 2); Thin(6, 0, 9, 3, .24, 3); Thin(9, 0, 13, 3, .4, 4); Thin(13, 0, 16, 3, .4, 5); Thin(11, 7, 16, 11, .32, 6); Thin(6, 11.5, 11, 14, .26, 7);
            Outskirts(); Circle(8.5, 8.5, 27, 39); Circle(11, 3, 20, 32); Circle(3, 10, 16, 28); Circle(11, 10, 20, 32); Circle(13, 7, 12, 22); Circle(3, 3, 16, 28); Circle(4.586, 4.414, 11, 19.5f); Dissolve(); Splay(); Finish();
        }
        /// <summary>Éclaircit un quartier : retire des rues tant qu'il reste, à chaque bout, un carrefour en T ou une rue continue.</summary>
        static void Thin(double u0, double v0, double u1, double v1, double share, int seed)
        {
            var l = new List<(double k, Road r)>(); foreach (var r in Roads) { if (r.Class != RoadClass.Street) continue; Plan(r.At(r.Length / 2), out float u, out float v); if (u > u0 + .1 && u < u1 - .1 && v > v0 + .1 && v < v1 - .1) l.Add((Hash(r.Id, seed, 9), r)); } int left = (int)Math.Round(l.Count * share); l.Sort((a, b) => a.k.CompareTo(b.k));
            bool Spare(Road r, int n) { var o = Roads.FindAll(x => x != r && (x.A == n || x.B == n)); if (o.Count >= 3) return true; if (o.Count < 2) return false; P2 D(Road x) => x.A == n ? x.Dir(2) : x.Dir(x.Length - 2) * -1; var a = D(o[0]); var b = D(o[1]); return a.X * b.X + a.Z * b.Z < -.86f; }
            foreach (var (_, r) in l) if (left > 0 && Spare(r, r.A) && Spare(r, r.B)) { Roads.Remove(r); left--; }
        }

        /// <summary>Supprime les nœuds inutiles, au milieu d'une même route.</summary>
        static void Dissolve()
        {
            foreach (var n in Nodes)
            {
                if (n.Kind == NodeKind.Round || n.Kind == NodeKind.Gore) continue; var l = Roads.FindAll(r => r.A == n.Id || r.B == n.Id); if (l.Count != 2 || l[0] == l[1] || l[0].Class != l[1].Class || l[0].Inner != l[1].Inner) continue; Road a = l[0], b = l[1];
                var p = new List<P2>(a.P); if (a.A == n.Id) p.Reverse(); var q = new List<P2>(b.P); if (b.B == n.Id) q.Reverse(); P2 d = p[p.Count - 1] - p[p.Count - 2], e = q[1] - q[0]; if ((d.X * e.X + d.Z * e.Z) / Math.Max(1e-4f, d.Length * e.Length) < .8f) continue;
                p.AddRange(q.GetRange(1, q.Count - 1)); int x = a.A == n.Id ? a.B : a.A, y = b.A == n.Id ? b.B : b.A; if (x == y) continue; a.Shape(Even(p)); a.A = x; a.B = y; Roads.Remove(b);
            }
            var map = new int[Nodes.Count]; int k = 0; foreach (var n in Nodes) map[n.Id] = Roads.Exists(r => r.A == n.Id || r.B == n.Id) ? k++ : -1; Nodes.RemoveAll(n => map[n.Id] < 0); foreach (var n in Nodes) n.Id = map[n.Id]; foreach (var r in Roads) { r.A = map[r.A]; r.B = map[r.B]; }
        }

        /// <summary>Deux rues qui se rejoignent trop en biais : la moins importante s'incurve pour aborder l'autre plus franchement.</summary>
        static void Splay()
        {
            const float Min = .92f, Reach = 85;
            for (int pass = 0; pass < 3; pass++) foreach (var n in Nodes)
            {
                if (n.Kind == NodeKind.Round || n.Kind == NodeKind.Gore) continue; var l = new List<(float g, Road r, bool fwd)>(); foreach (var r in Roads) { float q = Math.Min(16, r.Length / 3); if (r.A == n.Id) { var d = r.At(q) - r.P[0]; l.Add(((float)Math.Atan2(d.Z, d.X), r, true)); } if (r.B == n.Id) { var d = r.At(r.Length - q) - r.P[r.P.Length - 1]; l.Add(((float)Math.Atan2(d.Z, d.X), r, false)); } } if (l.Count < 3) continue; l.Sort((a, b) => a.g.CompareTo(b.g));
                for (int k = 0; k < l.Count; k++)
                {
                    int j = (k + 1) % l.Count; float gap = Turn(l[j].g - l[k].g); if (gap >= Min) continue; bool first = l[k].r.Class < l[j].r.Class || l[k].r.Class == l[j].r.Class && l[k].r.Length < l[j].r.Length; int m = first ? k : j, o = first ? (k - 1 + l.Count) % l.Count : (j + 1) % l.Count; float room = Turn(first ? l[k].g - l[o].g : l[o].g - l[j].g) - Min, turn = Math.Min(Min - gap, Math.Max(0, room)) * (first ? -1 : 1); if (Math.Abs(turn) < .02f) continue;
                    var r = l[m].r; float reach = Math.Min(Reach, r.Length * .55f); var p = new List<P2>(); for (int i = 0; i < r.P.Length; i++) { float s = l[m].fwd ? i * r.Step : r.Length - i * r.Step; if (s >= reach) { p.Add(r.P[i]); continue; } float a = turn * (1 - (float)Smooth(8, reach, s)), c = (float)Math.Cos(a), d = (float)Math.Sin(a); var w = r.P[i] - n.Pos; p.Add(n.Pos + new P2(w.X * c - w.Z * d, w.X * d + w.Z * c)); }
                    r.Shape(Even(p)); break;
                }
            }
        }

        static void Finish()
        {
            for (int i = 0; i < Roads.Count; i++) Roads[i].Id = i; foreach (var r in Roads) r.Fresh |= Nodes[r.A].Fresh; int seed = 0; for (int wave = 0; wave < 5; wave++) foreach (var r in Roads) if (r.Wave == wave) r.Seed = seed++;
            var arms = new List<Arm>[Nodes.Count]; for (int i = 0; i < arms.Length; i++) arms[i] = new List<Arm>();
            foreach (var r in Roads) { float q = Math.Min(14, r.Length / 3); var a = r.At(q) - r.P[0]; var b = r.At(r.Length - q) - r.P[r.P.Length - 1]; arms[r.A].Add(new Arm { R = r, Fwd = true, Angle = (float)Math.Atan2(a.Z, a.X) }); arms[r.B].Add(new Arm { R = r, Fwd = false, Angle = (float)Math.Atan2(b.Z, b.X) }); }
            foreach (var n in Nodes) { var l = arms[n.Id]; l.Sort((x, y) => x.Angle.CompareTo(y.Angle)); n.Arms = l.ToArray(); if (n.Arms.Length > 0) Join(n); }
            foreach (var r in Roads) { r.FadeA = Nodes[r.A].Kind != NodeKind.Gore; r.FadeB = Nodes[r.B].Kind != NodeKind.Gore; } foreach (var n in Nodes) if (n.Kind == NodeKind.Lights) Routes.Phases(n); Works(); Index();
            foreach (var r in Roads) if (r.Length - r.TrimA - r.TrimB < 9) faults.Add($"{r.Name} trop courte entre {Nodes[r.A].Pos} et {Nodes[r.B].Pos} : {r.Length:0} m, rognée de {r.TrimA:0.0} et {r.TrimB:0.0}");
        }

        // ---- Carrefours ----------------------------------------------------------------------
        static float Turn(float a) { while (a < 0) a += 2 * (float)Math.PI; while (a >= 2 * (float)Math.PI) a -= 2 * (float)Math.PI; return a; }
        static float Fillet(RoadClass c) => c == RoadClass.Lane ? 3.6f : c == RoadClass.Boulevard ? 9 : c == RoadClass.Avenue ? 7.5f : c == RoadClass.Highway ? 12 : 6;
        static void Join(Junction n)
        {
            int k = n.Arms.Length; if (n.Kind == NodeKind.Gore) return; if (n.Kind != NodeKind.Round) n.Kind = k == 1 ? NodeKind.End : k == 2 ? NodeKind.Bend : Array.Exists(n.Arms, a => a.R.Class >= RoadClass.Avenue) ? NodeKind.Lights : NodeKind.Stop;
            if (n.Kind == NodeKind.End) { n.Ri = 0; n.Ro = 9; }
            n.Corners = new Elbow[k]; var trims = new float[k];
            for (int i = 0; i < k; i++)
            {
                Arm a = n.Arms[i], b = n.Arms[(i + 1) % k]; float sector = k == 1 ? 2 * (float)Math.PI : Turn(b.Angle - a.Angle); var c = n.Corners[i] = new Elbow();
                if (n.Kind == NodeKind.Round || n.Kind == NodeKind.End) Ring(n, a, b, c); else if (sector > 2.72f) c.Wide = true; else Round(n, a, b, c, Math.Max(3, Math.Min(Fillet(a.R.Class), Fillet(b.R.Class))));
                trims[i] = Math.Max(trims[i], c.FootA); int o = (i + 1) % k; trims[o] = Math.Max(trims[o], c.FootB);
            }
            bool taper = k == 2 && n.Corners[0].Wide && n.Corners[1].Wide && n.Arms[0].R.Class != n.Arms[1].R.Class; for (int i = 0; i < k; i++) n.Arms[i].Trim = trims[i] > 0 ? trims[i] + .5f : taper ? 9 : 0;
            for (int i = 0; i < k; i++) Trace(n, n.Arms[i], n.Arms[(i + 1) % k], n.Corners[i]);
            var kerb = new List<P2>(); var back = new List<P2>(); foreach (var c in n.Corners) { kerb.AddRange(c.Kerb); back.AddRange(c.Back); } n.Kerb = kerb.ToArray(); n.Back = back.ToArray(); foreach (var p in back) n.Reach = Math.Max(n.Reach, P2.Distance(p, n.Pos));
        }
        /// <summary>Congé d'angle : cercle tangent aux deux bordures. Trouve le pied de la tangente sur chaque branche.</summary>
        static void Round(Junction n, Arm a, Arm b, Elbow c, float r)
        {
            for (; r > .4f; r -= r > 3 ? 1.5f : .8f)
            {
                float ha = a.R.Half + r, hb = b.R.Half + r, max = a.R.Length * .6f, lo = 0; bool hit = false;
                float Side(float s, out float sb) { var q = a.At(s, ha); float best = float.MaxValue, d = 0; sb = 0; for (int i = 0; i + 1 < b.R.P.Length; i++) { float f = b.R.Project(i, q, out float t, out float e); if (f < best) { best = f; d = b.Fwd ? e : -e; sb = b.Fwd ? t : b.R.Length - t; } } return d; }
                for (float s = 0; s < max; s += 1.5f) if (Side(s, out _) >= hb) { float hi = s; for (int i = 0; i < 18; i++) { float m = (lo + hi) / 2; if (Side(m, out _) >= hb) hi = m; else lo = m; } Side(hi, out float sb); if (sb > b.R.Length * .6f) break; c.FootA = hi; c.FootB = sb; hit = true; break; } else lo = s;
                if (hit) { radius[c] = r; return; }
            }
            faults.Add($"angle impossible en {n.Pos} entre {a.R.Name} et {b.R.Name}"); c.Wide = true;
        }
        static readonly Dictionary<Elbow, float> radius = new Dictionary<Elbow, float>();
        /// <summary>Raccords d'une branche avec l'anneau d'un rond-point.</summary>
        static void Ring(Junction n, Arm a, Arm b, Elbow c)
        {
            float r = Math.Max(a.R.Walk, b.R.Walk) + 3.5f; radius[c] = r;
            float Foot(Arm m, float side) { float lo = 0, hi = m.R.Length * .75f; for (int i = 0; i < 22; i++) { float s = (lo + hi) / 2; if (P2.Distance(m.At(s, side * (m.R.Half + r)), n.Pos) >= n.Ro + r) hi = s; else lo = s; } return hi; }
            c.FootA = Foot(a, 1); c.FootB = Foot(b, -1);
        }
        static void Trace(Junction n, Arm a, Arm b, Elbow c)
        {
            var kerb = new List<P2>(); var back = new List<P2>(); float ha = a.R.Half, hb = b.R.Half, wa = a.R.Walk, wb = b.R.Walk; void Pt(P2 k, P2 q) { kerb.Add(k); back.Add(q); }
            if (c.Wide)
            {
                P2 da = a.Dir(a.Trim) * -1, db = b.Dir(b.Trim); for (int i = 0; i <= 10; i++) { float t = i / 10f, u = 1 - t; P2 B(P2 p, P2 q) { float h = P2.Distance(p, q) * .37f; return p * (u * u * u) + (p + da * h) * (3 * u * u * t) + (q - db * h) * (3 * u * t * t) + q * (t * t * t); } Pt(B(a.At(a.Trim, ha), b.At(b.Trim, -hb)), B(a.At(a.Trim, ha + wa), b.At(b.Trim, -hb - wb))); }
            }
            else
            {
                float r = radius[c]; for (float s = a.Trim; s > c.FootA + .2f; s -= Math.Min(4, s - c.FootA)) Pt(a.At(s, ha), a.At(s, ha + wa)); var ka = a.At(c.FootA, ha); var kb = b.At(c.FootB, -hb); var fa = a.At(c.FootA, ha + r); var fb = b.At(c.FootB, -hb - r);
                void Arc(P2 o, float a0, float a1, float r0, float r1, float w0, float w1, bool first) { int m = Math.Max(3, (int)Math.Ceiling(Math.Abs(a1 - a0) * Math.Max(r0, 3) / 1.6f)); for (int i = first ? 0 : 1; i <= m; i++) { float t = (float)i / m, g = a0 + (a1 - a0) * t, q = r0 + (r1 - r0) * t, w = w0 + (w1 - w0) * t; var d = new P2((float)Math.Cos(g), (float)Math.Sin(g)); Pt(o + d * q, o + d * (q + w)); } }
                float Ang(P2 d) => (float)Math.Atan2(d.Z, d.X); float Short(float x, float y) { float d = Turn(y - x); return d > Math.PI ? d - 2 * (float)Math.PI : d; }
                if (n.Kind == NodeKind.Round || n.Kind == NodeKind.End)
                {
                    float ta = Ang(fa - n.Pos), tb = Ang(fb - n.Pos), sweep = Turn(tb - ta), w = Math.Max(wa, wb); if (sweep > 6.1f && n.Arms.Length > 1) { faults.Add($"branches trop serrées en {n.Pos} : {a.R.Name}, {b.R.Name}"); sweep = .02f; }
                    float a0 = Ang(ka - fa), a1 = Ang(n.Pos - fa); Arc(fa, a0, a0 + Short(a0, a1), r, r, -wa, -w, true); int m = Math.Max(1, (int)Math.Ceiling(sweep * n.Ro / 3)); for (int i = 1; i < m; i++) { float g = ta + sweep * i / m; var d = new P2((float)Math.Cos(g), (float)Math.Sin(g)); Pt(n.Pos + d * n.Ro, n.Pos + d * (n.Ro + w)); }
                    float b0 = Ang(n.Pos - fb), b1 = Ang(kb - fb); Arc(fb, b0, b0 + Short(b0, b1), r, r, -w, -wb, true);
                }
                else { var o = (fa + fb) * .5f; float a0 = Ang(ka - o), a1 = Ang(kb - o); Arc(o, a0, a0 + Short(a0, a1), r, r, -wa, -wb, true); }
                var tail = new List<(P2, P2)>(); for (float s = b.Trim; s > c.FootB + .2f; s -= Math.Min(4, s - c.FootB)) tail.Add((b.At(s, -hb), b.At(s, -hb - wb))); for (int i = tail.Count - 1; i >= 0; i--) Pt(tail[i].Item1, tail[i].Item2);
            }
            c.Kerb = kerb.ToArray(); c.Back = back.ToArray();
        }
    }
}
