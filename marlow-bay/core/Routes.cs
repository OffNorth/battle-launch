using System;
using System.Collections.Generic;

namespace MarlowBay.Core
{
    /// <summary>Passage délicat d'un itinéraire : la ligne d'arrêt d'un carrefour, ou le bord d'un passage piéton.</summary>
    public sealed class Mark
    {
        /// <summary>Point de la ligne, et point où le carrefour est franchi.</summary>
        public int Index, Exit; public Junction Node; public int Arm, Out;
        /// <summary>Angle du virage : positif à gauche, négatif à droite.</summary>
        public float Turn; public bool Foot;
    }

    /// <summary>Suit une ligne brisée. Partagé par les simulations hors champ et les corps visibles.</summary>
    public sealed class RouteFollower
    {
        /// <summary>Dernier arc du trajet, en voiture ; -1 à pied.</summary>
        public int Arc = -1;
        public readonly List<P2> Points; public readonly List<Mark> Marks; readonly float[] caps, levels, far; int mark;
        public int Index { get; private set; } = 1;
        public P2 Pos { get; private set; }
        public P2 Dir { get; private set; } = new P2(0, 1);
        public bool Done => Index >= Points.Count;
        public P2 Target => Points[Points.Count - 1];
        public float ToNext => Done ? 0 : P2.Distance(Pos, Points[Index]);

        public RouteFollower(List<P2> pts) : this(pts, null, null, null) { }
        public RouteFollower(List<P2> pts, float[] caps, float[] levels, List<Mark> marks)
        {
            if (pts == null || pts.Count == 0) throw new ArgumentException("route vide");
            Points = pts; this.caps = caps; this.levels = levels; Marks = marks; far = new float[pts.Count]; for (int i = 1; i < far.Length; i++) far[i] = far[i - 1] + P2.Distance(pts[i - 1], pts[i]); Pos = pts[0]; Aim();
        }
        void Aim() { if (Done) return; var d = Points[Index] - Pos; float l = d.Length; if (l > 1e-3f) Dir = d * (1f / l); }
        public void Advance(float dist)
        {
            while (dist > 0 && !Done)
            {
                float left = ToNext;
                if (dist >= left) { Pos = Points[Index]; Index++; dist -= left; Aim(); }
                else { Pos += Dir * dist; dist = 0; }
            }
        }
        public float Length => far[far.Length - 1];
        public float Left => Done ? 0 : Length - far[Index] + ToNext;
        float Blend(float[] v) { if (Done) return v[v.Length - 1]; float l = far[Index] - far[Index - 1], t = l > .01f ? Math.Max(0, Math.Min(1, 1 - ToNext / l)) : 1; return v[Index - 1] + (v[Index] - v[Index - 1]) * t; }
        /// <summary>Vitesse raisonnable ici, freinage avant les virages compris.</summary>
        public float Cap => caps == null ? 99 : Blend(caps);
        /// <summary>Hauteur de la chaussée suivie (utile sous et sur les viaducs) ; NaN à pied.</summary>
        public float Level => levels == null ? float.NaN : Blend(levels);
        /// <summary>Prochain carrefour non franchi, ou null.</summary>
        public Mark Next { get { if (Marks == null) return null; while (mark < Marks.Count && Marks[mark].Exit < Index) mark++; return mark < Marks.Count ? Marks[mark] : null; } }
        /// <summary>Distance jusqu'à la ligne d'un repère ; négative une fois passée.</summary>
        public float Gap(Mark m) => far[m.Index] - (Done ? Length : far[Index] - ToNext);
        /// <summary>Clignotant : 1 à gauche, -1 à droite, 0 tout droit.</summary>
        public int Signal(float ahead) { var m = Next; return m == null || m.Foot || Gap(m) > ahead ? 0 : m.Turn > .5f ? 1 : m.Turn < -.5f ? -1 : 0; }
    }

    /// <summary>Itinéraires sur le réseau réel : en voiture, conduite à droite, et à pied par les trottoirs et les passages.</summary>
    public static class Routes
    {
        // ---- Voiture : un arc par sens de circulation ----------------------------------------
        // Arc 2r : de A vers B ; arc 2r + 1 : de B vers A.
        sealed class Table { public float[] Cost; public short[] Next; }
        static Table[] tables; static readonly object gate = new object();
        static Road R(int arc) => Map.Roads[arc >> 1]; static bool Up(int arc) => (arc & 1) == 0; static int From(int arc) => Up(arc) ? R(arc).A : R(arc).B; static int To(int arc) => Up(arc) ? R(arc).B : R(arc).A;
        static bool Exists(int arc) => Up(arc) || !R(arc).OneWay;
        /// <summary>Direction de marche à l'entrée (x = 0) ou à la sortie d'un arc.</summary>
        static P2 Heading(int arc, bool leaving) { var r = R(arc); return Up(arc) ? r.Dir(leaving ? r.Length - r.TrimB : r.TrimA) : r.Dir(leaving ? r.TrimA : r.Length - r.TrimB) * -1; }
        static float Angle(P2 a, P2 b) => (float)Math.Atan2(a.X * b.Z - a.Z * b.X, a.X * b.X + a.Z * b.Z);
        static bool Allowed(int a, int b) { if (!Exists(b)) return false; var n = Map.Nodes[To(a)]; if (a >> 1 == b >> 1) return n.Kind == NodeKind.Round || n.Kind == NodeKind.End; return n.Kind != NodeKind.Gore || Math.Abs(Angle(Heading(a, true), Heading(b, false))) < 1; }
        static float Hours(int arc) => R(arc).Length / R(arc).Speed;
        static float Delay(int a, int b) { var n = Map.Nodes[To(a)]; float t = Math.Abs(Angle(Heading(a, true), Heading(b, false))); return n.Kind switch { NodeKind.Lights => 5 + t * 1.5f, NodeKind.Stop => 2.5f + t, NodeKind.Round => 3, NodeKind.End => 6, _ => 0 }; }

        static Table Reach(int node)
        {
            Map.Ready(); if (tables == null) lock (gate) tables ??= new Table[Map.Nodes.Count]; var t = tables[node]; if (t != null) return t; int n = Map.Roads.Count * 2; t = new Table { Cost = new float[n], Next = new short[n] }; for (int i = 0; i < n; i++) { t.Cost[i] = float.MaxValue; t.Next[i] = -1; } var heap = new Heap();
            foreach (var m in Map.Nodes[node].Arms) { int into = m.R.Id * 2 + (m.Fwd ? 1 : 0); if (Exists(into)) { t.Cost[into] = 0; heap.Push(into, 0); } }
            while (heap.Pop(out int b, out float c)) { if (c > t.Cost[b]) continue; foreach (var m in Map.Nodes[From(b)].Arms) { int a = m.R.Id * 2 + (m.Fwd ? 1 : 0); if (!Exists(a) || !Allowed(a, b)) continue; float q = c + Hours(b) + Delay(a, b); if (q < t.Cost[a]) { t.Cost[a] = q; t.Next[a] = (short)b; heap.Push(a, q); } } }
            return tables[node] = t;
        }
        sealed class Heap
        {
            int[] id = new int[256]; float[] key = new float[256]; int n; public void Clear() => n = 0;
            public void Push(int i, float k) { if (n == id.Length) { Array.Resize(ref id, n * 2); Array.Resize(ref key, n * 2); } int p = n++; while (p > 0 && key[(p - 1) / 2] > k) { id[p] = id[(p - 1) / 2]; key[p] = key[(p - 1) / 2]; p = (p - 1) / 2; } id[p] = i; key[p] = k; }
            public bool Pop(out int i, out float k) { if (n == 0) { i = 0; k = 0; return false; } i = id[0]; k = key[0]; int l = id[--n]; float lk = key[n]; int p = 0; while (2 * p + 1 < n) { int c = 2 * p + 1; if (c + 1 < n && key[c + 1] < key[c]) c++; if (key[c] >= lk) break; id[p] = id[c]; key[p] = key[c]; p = c; } id[p] = l; key[p] = lk; return true; }
        }

        /// <summary>Route de départ : celle à cette hauteur, sinon la plus proche (au sommet, en mer ou en plein saut, aucune n'est à la bonne hauteur).</summary>
        static Road Near(P2 p, float y, out float s, out float d) => Map.Nearest(p, out s, out d, false, y) ?? Map.Nearest(p, out s, out d);
        public static RouteFollower Drive(Lot from, Lot to) => Drive(from.Road, from.S, from.Side, to.Road, to.S, to.Side, null, null);
        /// <summary>Depuis un point quelconque. `heading` : sens de marche actuel, pour ne pas faire demi-tour sur place ; `y` : hauteur, pour distinguer un viaduc de la rue du dessous.</summary>
        public static RouteFollower Drive(P2 from, Lot to, P2? heading = null, float y = float.NaN) { var r = Near(from, y, out float s, out float d); return Drive(r, s, d >= 0 ? 1 : -1, to.Road, to.S, to.Side, heading, heading != null ? from : (P2?)null); }
        public static RouteFollower Drive(P2 from, P2 to, P2? heading = null, float y = float.NaN) { var r = Near(from, y, out float s, out float d); var q = Map.Nearest(to, out float t, out float e); return Drive(r, s, d >= 0 ? 1 : -1, q, t, e >= 0 ? 1 : -1, heading, heading != null ? from : (P2?)null); }

        /// <summary>Change de destination en roulant : on garde sa file jusqu'à pouvoir tourner, sans saut ni demi-tour sur place.</summary>
        public static RouteFollower Redirect(RouteFollower f, Lot to)
        {
            var m = f.Next; var lead = new List<P2> { f.Pos }; int arc = f.Arc; float x; if (arc < 0) return Drive(f.Pos, to, f.Dir, f.Level);
            if (m != null && f.Index <= m.Index) { var g = m.Node.Arms[m.Arm]; arc = g.R.Id * 2 + (g.Fwd ? 1 : 0); }
            else if (m != null) { var g = m.Node.Arms[m.Out]; arc = g.R.Id * 2 + (g.Fwd ? 0 : 1); for (int i = f.Index; i < m.Exit && i < f.Points.Count; i++) lead.Add(f.Points[i]); }
            var r = R(arc); r.Project(lead[lead.Count - 1], out float s, out _); x = Up(arc) ? s : r.Length - s; return Lay(Plan(arc, x, 0, to.Road, to.S, to.Side, out float end, out _), x, end, to.Id, lead, f.Level);
        }

        /// <summary>
        /// Trajet le plus rapide d'un point du réseau à un autre. `side` et `stop` : bords de la chaussée d'où l'on part et où l'on s'arrête.
        /// </summary>
        static RouteFollower Drive(Road r, float s, int side, Road q, float t, int stop, P2? heading, P2? at)
        {
            float best = float.MaxValue, last = 0, x = 0; List<int> way = null;
            for (int a = r.Id * 2; a < r.Id * 2 + 2; a++)
            {
                if (!Exists(a)) continue; var d = r.Dir(s); float start = heading != null ? ((Up(a) ? 1 : -1) * (d.X * heading.Value.X + d.Z * heading.Value.Z) > 0 ? 0 : 60) : Up(a) == side > 0 ? 0 : 6, from = Up(a) ? s : r.Length - s;
                var l = Plan(a, from, start, q, t, stop, out float end, out float cost); if (l != null && cost < best) { best = cost; way = l; last = end; x = from; }
            }
            if (way == null) { way = new List<int> { r.Id * 2 }; x = s; last = Math.Min(r.Length, s + 1); }
            return Lay(way, x, last, (int)(s * 7 + t * 3), at != null ? new List<P2> { at.Value } : null, float.NaN);
        }
        /// <summary>Suite d'arcs la plus rapide depuis l'abscisse x de l'arc a. Se garer du mauvais côté de la rue compte comme un détour.</summary>
        static List<int> Plan(int a, float x, float start, Road q, float t, int stop, out float last, out float cost)
        {
            cost = float.MaxValue; last = 0; int end = -1; bool direct = false; var r = R(a); for (int b = q.Id * 2; b < q.Id * 2 + 2; b++)
            {
                if (!Exists(b)) continue; float done = Up(b) ? t : q.Length - t, c = start + (Up(b) == stop > 0 || q.OneWay ? 0 : 25); if (a == b && done > x + 2) { c += (done - x) / r.Speed; if (c < cost) { cost = c; end = b; last = done; direct = true; } continue; }
                var k = Reach(From(b)); c += Math.Max(0, r.Length - x) / r.Speed + done / q.Speed; if (To(a) == From(b)) { if (!Allowed(a, b)) continue; c += Delay(a, b); } else if (k.Next[a] < 0) continue; else { c += k.Cost[a]; /* dernier virage : jamais un demi-tour là où l'on ne peut pas en faire */ int z = a; for (int i = 0; To(z) != From(b) && i < 400; i++) z = k.Next[z]; if (!Allowed(z, b)) c += 400; } if (c < cost) { cost = c; end = b; last = done; direct = false; }
            }
            if (end < 0) return null; var l = new List<int> { a }; if (direct) return l; var w = Reach(From(end)); for (int i = 0; To(a) != From(end) && i < 400; i++) { a = w.Next[a]; l.Add(a); } l.Add(end); return l;
        }

        /// <summary>Tracé d'une suite d'arcs : files de droite, virages arrondis, anneaux des ronds-points.</summary>
        static RouteFollower Lay(List<int> arcs, float first, float last, int seed, List<P2> lead, float y0)
        {
            var p = new List<P2>(); var level = new List<float>(); var cap = new List<float>(); var marks = new List<Mark>();
            void Pt(P2 q, float y, float v) { if (p.Count > 0 && P2.Distance(p[p.Count - 1], q) < .35f) { cap[p.Count - 1] = Math.Min(cap[p.Count - 1], v); return; } if (p.Count > 1) { P2 e = p[p.Count - 1] - p[p.Count - 2], f = q - p[p.Count - 1]; if (e.X * f.X + e.Z * f.Z < 0 && f.Length < 2.5f) return; } p.Add(q); level.Add(y); cap.Add(v); }
            if (lead != null) foreach (var q in lead) Pt(q, p.Count == 0 ? y0 : float.NaN, 14); int lane = 0; bool crossed = false; for (int k = 0; k < arcs.Count; k++)
            {
                int a = arcs[k]; var r = R(a); bool up = Up(a), end = k == arcs.Count - 1; float t0 = up ? r.TrimA : r.TrimB, t1 = r.Length - (up ? r.TrimB : r.TrimA), x0 = k == 0 ? Math.Max(first, t0) : t0, x1 = end ? Math.Max(Math.Min(last, t1), x0 + 1) : t1, turn = end ? 0 : Angle(Heading(a, true), Heading(arcs[k + 1], false)); if (x0 > t1) x0 = t1;
                // File : la droite pour tourner à droite ou s'arrêter, la gauche pour tourner à gauche, sinon on garde la sienne.
                if (r.Lanes == 1 || end || turn < -.5f || !end && R(arcs[k + 1]).Class == RoadClass.Ramp) lane = 0; else if (turn > .5f) lane = 1; else if (k == 0) lane = seed & 1; float off = r.Lane(lane), sg = up ? 1 : -1, shift = 0, run = 1;
                // Entrée sans carrefour (bretelle, changement de file, départ en marche) : on glisse vers sa file.
                if (p.Count > 0 && !crossed) { r.Project(p[p.Count - 1], out _, out float d); shift = sg * d - off; run = Math.Max(10, Math.Min(45, Math.Abs(shift) * 7)); }
                P2 At(float x) => r.At(up ? x : r.Length - x, sg * (off + shift * (1 - (float)Map.Smooth(0, run, x - x0)))); float Y(float x) { float s = up ? x : r.Length - x; if (r.Y == null) return float.NaN; var q = At(x); return r.Surface(s, q, Map.Relief(q)); }
                float stop = end ? float.MaxValue : t1 - StopLine(Map.Nodes[To(a)], r); float from = shift != 0 ? Math.Min(x1, x0 + 2) : x0; bool lined = false; int hint = 0;
                for (float x = from; ; x += hint) { bool fin = x >= x1 - .01f; if (!lined && x >= stop - .01f && stop > from) { Pt(At(stop), Y(stop), r.Speed); lined = true; marks.Add(Mk(a, arcs[k + 1], p.Count - 1, turn)); } if (fin) x = x1; Pt(At(x), Y(x), r.Speed); if (fin) break; hint = Bend(r, up ? x : r.Length - x) ? 4 : 8; if (x + hint > x1) hint = (int)Math.Ceiling(x1 - x); if (!lined && x + hint > stop && stop > x) { Pt(At(stop), Y(stop), r.Speed); lined = true; marks.Add(Mk(a, arcs[k + 1], p.Count - 1, turn)); } }
                if (end) break; if (!lined && Map.Nodes[To(a)].Kind != NodeKind.Gore) marks.Add(Mk(a, arcs[k + 1], p.Count - 1, turn)); int b = arcs[k + 1]; var o = R(b); bool ub = Up(b); var node = Map.Nodes[To(a)]; float tb = ub ? o.TrimA : o.TrimB; int nl = o.Lanes == 1 ? 0 : lane;
                if (k + 1 == arcs.Count - 1) nl = 0; else { float nt = Angle(Heading(b, true), Heading(arcs[k + 2], false)); if (o.Lanes == 1 || nt < -.5f || R(arcs[k + 2]).Class == RoadClass.Ramp) nl = 0; else if (nt > .5f) nl = 1; }
                if (node.Kind == NodeKind.Gore || tb == 0 && t1 >= r.Length - .01f) { Close(marks, p.Count); crossed = false; continue; }
                P2 i0 = At(t1), d0 = Heading(a, true), i1 = o.At(ub ? tb : o.Length - tb, (ub ? 1 : -1) * o.Lane(nl)), d1 = Heading(b, false);
                if (node.Kind == NodeKind.Round || node.Kind == NodeKind.End) Ring(node, i0, d0, i1, d1, a >> 1 == b >> 1 || turn > -.35f, Pt); else foreach (var q in Cross(node, a, b, lane, nl, turn)) Pt(q, float.NaN, 14); Close(marks, p.Count); lane = nl; crossed = true;
            }
            // Freinage : on arrive à chaque point à la vitesse que demande la suite.
            var c = cap.ToArray(); for (int i = 1; i + 1 < c.Length; i++) { P2 a = p[i] - p[i - 1], b = p[i + 1] - p[i]; float bend = Math.Abs(Angle(a, b)), len = (a.Length + b.Length) * .5f; if (bend > .01f) c[i] = Math.Min(c[i], (float)Math.Sqrt(3.4f * len / bend) + .6f); } for (int i = c.Length - 2; i >= 0; i--) c[i] = Math.Min(c[i], (float)Math.Sqrt(c[i + 1] * c[i + 1] + 2 * 2.6f * P2.Distance(p[i], p[i + 1])));
            var y = level.ToArray(); if (y.Length > 1 && float.IsNaN(y[0])) y[0] = y[1]; /* départ en marche : même niveau que la suite */ for (int i = 0; i < y.Length; i++) if (float.IsNaN(y[i])) y[i] = Map.Terrain(p[i]); return new RouteFollower(p, c, y, marks) { Arc = arcs[arcs.Count - 1] };
        }
        static void Close(List<Mark> l, int count) { if (l.Count > 0 && l[l.Count - 1].Exit < 0) l[l.Count - 1].Exit = count; }
        static Mark Mk(int a, int b, int index, float turn) { var n = Map.Nodes[To(a)]; return new Mark { Index = index, Exit = -1, Node = n, Arm = n.Find(R(a), !Up(a)), Out = n.Find(R(b), Up(b)), Turn = turn }; }
        static bool Bend(Road r, float s) { var a = r.Dir(Math.Max(0, s - 4)); var b = r.Dir(Math.Min(r.Length, s + 4)); return Math.Abs(Angle(a, b)) > .09f; }
        static readonly System.Collections.Concurrent.ConcurrentDictionary<int, P2[]> turns = new System.Collections.Concurrent.ConcurrentDictionary<int, P2[]>();
        /// <summary>
        /// Traversée d'un carrefour, d'une file à l'autre. À droite, on longe la bordure ; sinon on suit sa file jusqu'au point
        /// où elle croise la suivante, avec un virage arrondi : jamais de raccourci par le trottoir.
        /// </summary>
        static P2[] Cross(Junction n, int a, int b, int la, int lb, float turn) => turns.GetOrAdd(((a * 1024 + b) * 2 + la) * 2 + lb, _ =>
        {
            var l = new List<P2>(); Road r = R(a), o = R(b); int ia = n.Find(r, !Up(a)), ib = n.Find(o, Up(b)); Arm g = n.Arms[ia], h = n.Arms[ib]; float fa = r.Lane(la), fb = o.Lane(lb); P2 end = h.At(h.Trim, -fb);
            if ((ia + 1) % n.Arms.Length == ib && (turn < .35f || n.Arms.Length == 2)) { var c = n.Corners[ia]; int m = c.Kerb.Length; for (int i = 1; i < m - 1; i++) { var d = c.Kerb[i] - c.Back[i]; float t = (float)i / (m - 1), gap = r.Half - fa + (o.Half - fb - r.Half + fa) * t; l.Add(c.Kerb[i] + d * (gap / Math.Max(.1f, d.Length))); } l.Add(end); return l.ToArray(); }
            // Files prolongées dans le carrefour, comptées en distance au centre (négative au-delà).
            P2 In(float s) => s >= 0 ? g.At(s, fa) : g.At(0, fa) + g.Dir(0) * s; P2 To(float s) => s >= 0 ? h.At(s, -fb) : h.At(0, -fb) + h.Dir(0) * s; float back = -Math.Max(r.Half, o.Half) - 3, cut = Math.Min(g.Trim, 9), cot = Math.Min(h.Trim, 9); const float D = 2.5f; bool found = false;
            for (float s = g.Trim; s > back && !found; s -= D) { P2 p = In(s), e = In(s - D) - p; for (float t = back; t < h.Trim; t += D) { P2 q = To(t), f = To(t + D) - q; float det = e.X * f.Z - e.Z * f.X; if (Math.Abs(det) < 1e-4f) continue; var w = q - p; float x = (w.X * f.Z - w.Z * f.X) / det, y = (w.X * e.Z - w.Z * e.X) / det; if (x < 0 || x > 1 || y < 0 || y > 1) continue; float T = Math.Max(3, Math.Min(26, 8.5f * (float)Math.Tan(Math.Min(1.35f, Math.Abs(turn) / 2)))); cut = Math.Min(g.Trim, s - D * x + T); cot = Math.Min(h.Trim, t + D * y + T); found = true; break; } }
            for (float s = g.Trim - 4; s > cut + 1; s -= 4) l.Add(In(s)); void Pt(P2 q, float y, float v) => l.Add(q); if (cut < g.Trim) l.Add(In(cut)); Arc(In(cut), g.Dir(Math.Max(0, cut)) * -1, To(cot), h.Dir(Math.Max(0, cot)), Pt); for (float s = cot + 4; s < h.Trim - 1; s += 4) l.Add(To(s)); l.Add(end); return l.ToArray();
        });
        static void Arc(P2 a, P2 da, P2 b, P2 db, Action<P2, float, float> pt) { float l = P2.Distance(a, b), h = l * (.33f + .09f * Math.Abs(Angle(da, db)) / 1.57f); int n = Math.Max(2, (int)(l / 2.2f)); for (int i = 1; i <= n; i++) { float t = (float)i / n, u = 1 - t; pt(a * (u * u * u) + (a + da * h) * (3 * u * u * t) + (b - db * h) * (3 * u * t * t) + b * (t * t * t), float.NaN, 14); } }
        /// <summary>Tour d'un rond-point dans le sens inverse des aiguilles d'une montre.</summary>
        static void Ring(Junction n, P2 a, P2 da, P2 b, P2 db, bool around, Action<P2, float, float> pt)
        {
            float R = n.Ri > 0 ? n.Ri + (n.Ro - n.Ri) * .52f : n.Ro - 3; float A(P2 q) => (float)Math.Atan2(q.Z - n.Pos.Z, q.X - n.Pos.X); float lead = Math.Min(.9f, 8.5f / R), g0 = A(a) + lead, g1 = A(b) - lead, sweep = g1 - g0; while (sweep < 0) sweep += 2 * (float)Math.PI; while (sweep > 2 * Math.PI) sweep -= 2 * (float)Math.PI;
            if (!around && sweep > 5 || sweep < .06f) { Arc(a, da, b, db, pt); return; } P2 On(float g) => n.Pos + new P2((float)Math.Cos(g), (float)Math.Sin(g)) * R; P2 Tan(float g) => new P2(-(float)Math.Sin(g), (float)Math.Cos(g));
            Arc(a, da, On(g0), Tan(g0), pt); int m = Math.Max(1, (int)(sweep * R / 3)); for (int i = 1; i <= m; i++) pt(On(g0 + sweep * i / m), float.NaN, 11); Arc(On(g0 + sweep), Tan(g0 + sweep), b, db, pt);
        }

        // ---- Carrefours --------------------------------------------------------------------
        /// <summary>Distance entre le bord du carrefour et l'axe du passage piéton, ou -1 s'il n'y en a pas.</summary>
        public static float Zebra(Junction n, Road r) { if (!r.Paved || n.Kind == NodeKind.Bend || n.Kind == NodeKind.End || n.Kind == NodeKind.Gore) return -1; float free = r.Length - r.TrimA - r.TrimB; return Math.Min(n.Kind == NodeKind.Round ? 7.6f : 2.6f, Math.Max(1.9f, free * .22f)); }
        /// <summary>Distance entre le bord du carrefour et la ligne d'arrêt.</summary>
        public static float StopLine(Junction n, Road r) { if (n.Kind == NodeKind.Round || n.Kind == NodeKind.End) return .8f; float z = Zebra(n, r); return z < 0 ? .5f : z + 2.5f; }

        /// <summary>Répartit les branches d'un carrefour à feux en phases : les branches opposées passent ensemble.</summary>
        internal static void Phases(Junction n)
        {
            int k = n.Arms.Length; n.Phase = new int[k]; for (int i = 0; i < k; i++) n.Phase[i] = -1; int phase = 0;
            while (true)
            {
                int a = -1, b = -1; float best = 2.2f; for (int i = 0; i < k; i++) for (int j = i + 1; j < k; j++) if (n.Phase[i] < 0 && n.Phase[j] < 0) { float g = Math.Abs(n.Arms[i].Angle - n.Arms[j].Angle); if (g > Math.PI) g = 2 * (float)Math.PI - g; g += .4f * (n.Arms[i].R.Class == n.Arms[j].R.Class ? 1 : 0); if (g > best) { best = g; a = i; b = j; } } if (a < 0) break; n.Phase[a] = n.Phase[b] = phase++;
            }
            for (int i = 0; i < k; i++) if (n.Phase[i] < 0) n.Phase[i] = phase++; n.Phases = phase; n.Times = new float[phase]; for (int i = 0; i < k; i++) n.Times[n.Phase[i]] = Math.Max(n.Times[n.Phase[i]], n.Arms[i].R.Class >= RoadClass.Avenue ? 13 : 9); n.Offset = n.Id * 7 % 23;
        }
        const float Amber = 2, Clear = 1.5f;
        /// <summary>Feu d'une branche : 2 vert, 1 orange, 0 rouge. Une seule phase est ouverte à la fois.</summary>
        public static int Light(Junction n, int arm, double time)
        {
            if (n.Kind != NodeKind.Lights) return 2; double cycle = 0; foreach (float t in n.Times) cycle += t + Amber + Clear; double x = (time + n.Offset) % cycle; for (int i = 0; i < n.Phases; i++) { if (x < n.Times[i] + Amber + Clear) return n.Phase[arm] != i || x >= n.Times[i] + Amber ? 0 : x < n.Times[i] ? 2 : 1; x -= n.Times[i] + Amber + Clear; } return 0;
        }

        // ---- À pied ------------------------------------------------------------------------
        // Un point par bout de trottoir : 2 par branche, à droite (0) et à gauche (1) quand on s'éloigne du carrefour.
        static int[] first; static P2[] ports; static int[] portNode, portArm; [ThreadStatic] static float[] cost; [ThreadStatic] static int[] prev, stamp; [ThreadStatic] static int now; [ThreadStatic] static Heap open;
        static void Ports()
        {
            if (ports != null) return; lock (gate) { if (ports != null) return; Map.Ready(); var f = new int[Map.Nodes.Count + 1]; var l = new List<P2>(); var pn = new List<int>(); var pa = new List<int>(); foreach (var n in Map.Nodes) { f[n.Id] = l.Count; for (int k = 0; k < n.Arms.Length; k++) { var m = n.Arms[k]; float z = m.Trim + Math.Max(.5f, Zebra(n, m.R)), w = m.R.Half + Tread(m.R); l.Add(m.At(z, -w)); l.Add(m.At(z, w)); pn.Add(n.Id); pn.Add(n.Id); pa.Add(k); pa.Add(k); } } f[Map.Nodes.Count] = l.Count; first = f; portNode = pn.ToArray(); portArm = pa.ToArray(); ports = l.ToArray(); }
        }
        /// <summary>Où l'on marche : écart entre la bordure et le milieu du trottoir.</summary>
        public static float Tread(Road r) => Math.Min(r.Walk * .55f, 1.9f);
        static int Port(Road r, bool atA, int side) { var n = Map.Nodes[atA ? r.A : r.B]; int k = n.Find(r, atA); return first[n.Id] + 2 * k + (atA ? (side > 0 ? 0 : 1) : (side > 0 ? 1 : 0)); }
        static bool Walkable(Road r) => r.Paved || r.Class == RoadClass.Track;

        public static List<P2> Walk(Lot a, Lot b) => Path(a.Door, a.Road, a.S, a.Side, b).Points;
        public static RouteFollower Walk(P2 from, Lot at, Lot to) => at != null ? Path(from, at.Road, at.S, at.Side, to) : Walk(from, to);
        public static RouteFollower Walk(P2 from, Lot to) { var r = Map.Nearest(from, out float s, out float d, true); return Path(from, r, s, d >= 0 ? 1 : -1, to); }
        static RouteFollower Path(P2 from, Road r, float s, int side, Lot to)
        {
            Ports(); var p = new List<P2> { from }; var marks = new List<Mark>(); var q = to.Road; void Add(P2 x) { if (P2.Distance(p[p.Count - 1], x) > .3f) p.Add(x); }
            void Along(Road o, float a, float b, int sd) { float w = sd * (o.Half + Tread(o)); int n = Math.Max(1, (int)Math.Ceiling(Math.Abs(b - a) / 6)); for (int i = 0; i <= n; i++) Add(o.At(a + (b - a) * i / n, w)); }
            if (r == q && side == to.Side) { Along(r, s, to.S, side); Add(to.Door); return new RouteFollower(p, null, null, marks); }
            int total = ports.Length; if (cost == null || cost.Length != total) { cost = new float[total]; prev = new int[total]; stamp = new int[total]; now = 0; open = new Heap(); } now++; open.Clear(); var goal = to.Curb; int ga = Port(q, true, to.Side), gb = Port(q, false, to.Side); float ta = P2.Distance(ports[ga], goal), tb = P2.Distance(ports[gb], goal);
            void Try(int i, float c, int by) { if (stamp[i] == now && cost[i] <= c) return; stamp[i] = now; cost[i] = c; prev[i] = by; open.Push(i, c + P2.Distance(ports[i], goal)); }
            int sa = Port(r, true, side), sb = Port(r, false, side); Try(sa, s, -1); Try(sb, r.Length - s, -2); float best = float.MaxValue; int last = -1;
            while (open.Pop(out int i, out float f))
            {
                if (f >= best) break; float c = cost[i]; if (f > c + P2.Distance(ports[i], goal) + .01f) continue; if (i == ga && c + ta < best) { best = c + ta; last = i; } if (i == gb && c + tb < best) { best = c + tb; last = i; }
                var n = Map.Nodes[portNode[i]]; int k = portArm[i], kn = n.Arms.Length; bool left = (i - first[n.Id] & 1) == 1; var m = n.Arms[k];
                // Traverser la branche, tourner au coin, ou suivre la rue jusqu'au bout.
                Try(i ^ 1, c + 2 * m.R.Half + (n.Kind == NodeKind.Lights ? 12 : 6) + (m.R.Class >= RoadClass.Ramp ? 400 : 0), i); int o = left ? first[n.Id] + 2 * ((k + 1) % kn) : first[n.Id] + 2 * ((k - 1 + kn) % kn) + 1; Try(o, c + P2.Distance(ports[i], ports[o]) * 1.1f, i);
                if (Walkable(m.R)) { int sd = m.Fwd == left ? -1 : 1; Try(Port(m.R, !m.Fwd, sd), c + m.R.Length * (m.R.Class == RoadClass.Track ? 1.6f : 1), i); }
            }
            if (last < 0) { Add(to.Curb); Add(to.Door); return new RouteFollower(p, null, null, marks); }
            var chain = new List<int>(); int e = last; while (e >= 0) { chain.Add(e); e = prev[e]; } chain.Reverse();
            float Stn(int i) { var n = Map.Nodes[portNode[i]]; var m = n.Arms[portArm[i]]; return m.Station(m.Trim + Math.Max(.5f, Zebra(n, m.R))); }
            Along(r, s, Stn(chain[0]), side);
            for (int c = 0; c + 1 < chain.Count; c++)
            {
                int i = chain[c], j = chain[c + 1]; var n = Map.Nodes[portNode[i]]; int k = portArm[i]; bool left = (i - first[n.Id] & 1) == 1; if (portNode[j] != portNode[i]) { var m = n.Arms[k]; Along(m.R, Stn(i), Stn(j), m.Fwd == left ? -1 : 1); continue; }
                if (portArm[j] == k && (n.Arms.Length > 1 || n.Kind != NodeKind.End)) { marks.Add(new Mark { Index = p.Count - 1, Exit = p.Count, Node = n, Arm = k, Foot = true }); Add(ports[j]); continue; }
                var q2 = n.Corners[left ? k : portArm[j]]; int len = q2.Kerb.Length; for (int g = 0; g < len; g++) { int x = left ? g : len - 1 - g; Add(q2.Kerb[x] + (q2.Back[x] - q2.Kerb[x]) * .5f); } Add(ports[j]);
            }
            Along(q, Stn(last), to.S, to.Side); Add(to.Door); return new RouteFollower(p, null, null, marks);
        }
    }
}
