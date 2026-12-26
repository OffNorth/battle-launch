using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Profil d'une route découpé en rangs : chaque rang traverse la chaussée et ses trottoirs. Repère « x est, y haut, z nord ».</summary>
    public sealed class Ribbon
    {
        public Road R; public float[] S, D; /// <summary>Rang i : sommets de la chaussée, d'un bord à l'autre.</summary>
        public Vector3[][] V; /// <summary>Fond du trottoir à gauche (0) et à droite (1), au niveau du trottoir.</summary>
        public Vector3[][] Back; /// <summary>Niveau du sol au même endroit.</summary>
        public float[][] Foot; /// <summary>Segment i, i+1 porté par un ouvrage.</summary>
        public bool[] Deck; public Vector3[] Up;
        /// <summary>Hauteur de la chaussée telle qu'elle est dessinée.</summary>
        public Vector3 At(float s, float d, float lift = 0)
        {
            int i = 0, hi = S.Length - 2; while (i < hi) { int m = (i + hi + 1) / 2; if (S[m] <= s) i = m; else hi = m - 1; } int k = 0; while (k < D.Length - 2 && D[k + 1] < d) k++;
            float t = Mathf.Clamp((s - S[i]) / (S[i + 1] - S[i]), 0, 1), q = Mathf.Clamp((d - D[k]) / (D[k + 1] - D[k]), 0, 1); var p = R.At(s, d); float y = Mathf.Lerp(Mathf.Lerp(V[i][k].Y, V[i][k + 1].Y, q), Mathf.Lerp(V[i + 1][k].Y, V[i + 1][k + 1].Y, q), t); return new Vector3(p.X, y + lift, p.Z);
        }
        /// <summary>Milieu du trottoir ou bas-côté, à la distance d de l'axe.</summary>
        public Vector3 Side(float s, float d) { bool right = d > 0; float e = Mathf.Abs(d), h = R.Half; var p = At(s, right ? h : -h); if (e <= h) return At(s, d); int i = 0; while (i < S.Length - 2 && S[i + 1] < s) i++; float t = Mathf.Clamp((s - S[i]) / (S[i + 1] - S[i]), 0, 1); int q = right ? 1 : 0; var b = Back[i][q].Lerp(Back[i + 1][q], t); var w = R.At(s, d); float k = Mathf.Min(1, (e - h) / R.Walk), y0 = p.Y + (R.Paved ? Map.Curb : 0); return new Vector3(w.X, Mathf.Lerp(y0, b.Y, k), w.Z); }
    }
    /// <summary>Chaussée d'un carrefour, déjà triangulée, et ses coins de trottoir (bordure et fond, rang par rang).</summary>
    public sealed class Plaza { public Junction N; public Vector3[] V; public int[] T; public (Vector3[] kerb, Vector3[] back, float[] foot)[] Corner; public Vector3[] Isle; public float Y; }

    /// <summary>Tout ce qui découpe le sol — rues, carrefours, rivière — à une finesse donnée, rangé par carreau de 120 m.</summary>
    public sealed class Net
    {
        public readonly bool Fine; public readonly Ribbon[] Ribbons; public readonly Plaza[] Plazas; public readonly Vector3[][] River; public readonly float[] RiverS;
        /// <summary>Par carreau : segments de routes (route, rang), carrefours, rangs de rivière, et lignes de coupe du sol.</summary>
        public readonly List<(int r, int i)>[] Roads; public readonly List<int>[] Nodes, Water; public readonly List<(Vector3 a, Vector3 b)>[] Cuts;
        const int NX = City.BlocksX, NZ = City.BlocksZ;
        public static int Tile(P2 p) { int i = (int)Math.Floor((p.X - Map.MinX) / City.Size), j = (int)Math.Floor((p.Z - Map.MinZ) / City.Size); return i < 0 || j < 0 || i >= NX || j >= NZ ? -1 : i + j * NX; }
        static P2 P(Vector3 v) => new(v.X, v.Z);

        public Net(bool fine)
        {
            Fine = fine; Map.Ready(); Ribbons = new Ribbon[Map.Roads.Count]; Plazas = new Plaza[Map.Nodes.Count]; Roads = new List<(int, int)>[NX * NZ]; Nodes = new List<int>[NX * NZ]; Water = new List<int>[NX * NZ]; Cuts = new List<(Vector3, Vector3)>[NX * NZ];
            Parallel.For(0, Ribbons.Length, i => Ribbons[i] = Make(Map.Roads[i])); Parallel.For(0, Plazas.Length, i => { if (Map.Nodes[i].Corners.Length > 0) Plazas[i] = Make(Map.Nodes[i]); });
            void Put<T>(List<T>[] l, Vector3 lo, Vector3 hi, T v) { int a = Math.Max(0, (int)((lo.X - Map.MinX) / City.Size)), b = Math.Min(NX - 1, (int)((hi.X - Map.MinX) / City.Size)), c = Math.Max(0, (int)((lo.Z - Map.MinZ) / City.Size)), d = Math.Min(NZ - 1, (int)((hi.Z - Map.MinZ) / City.Size)); for (int j = c; j <= d; j++) for (int i = a; i <= b; i++) (l[i + j * NX] ??= new()).Add(v); }
            void Box<T>(List<T>[] l, T v, params Vector3[] p) { var lo = p[0]; var hi = p[0]; foreach (var q in p) { lo = lo.Min(q); hi = hi.Max(q); } Put(l, lo, hi, v); }
            for (int r = 0; r < Ribbons.Length; r++) { var b = Ribbons[r]; for (int i = 0; i + 1 < b.S.Length; i++) Box(Roads, (r, i), b.Back[i][0], b.Back[i][1], b.Back[i + 1][0], b.Back[i + 1][1]); }
            foreach (var z in Plazas) if (z != null) { var c = new Vector3(z.N.Pos.X, 0, z.N.Pos.Z); var e = new Vector3(z.N.Reach, 0, z.N.Reach); Put(Nodes, c - e, c + e, z.N.Id); }
            // Rivière : berges en pente puis lit plat, sept points par rang.
            var rv = Map.River; float step = fine ? 9 : 27; int n = Math.Max(2, (int)(rv.Length / step)); RiverS = new float[n + 1]; River = new Vector3[n + 1][]; Parallel.For(0, n + 1, i =>
            {
                float s = RiverS[i] = rv.Length * i / n, h = Map.RiverHalf(s), run = 5.9f / (.36f + .46f * Map.RiverStone(s)); var row = new Vector3[7]; float[] d = { -h, -h + run * .5f, -h + run, 0, h - run, h - run * .5f, h }; for (int k = 0; k < 7; k++) { var p = rv.At(s, d[k] * (k == 0 || k == 6 ? .9995f : 1)); row[k] = new Vector3(p.X, k is 0 or 6 ? Map.Terrain(p) + Map.Curb : Map.Bed(p).Y, p.Z); if (k is > 0 and < 6) row[k].Y = Math.Min(row[k].Y, Math.Max(Map.Sea - 3.4f, Map.Terrain(p) + Map.Curb - (h - Math.Abs(d[k])) * 5.9f / run)); } River[i] = row;
            });
            for (int i = 0; i < n; i++) Box(Water, i, River[i][0], River[i][6], River[i + 1][0], River[i + 1][6]);
            // Lignes de coupe : seuls comptent les bords qui touchent vraiment du terrain.
            void Cut(Vector3 a, Vector3 b, Vector3 outA, Vector3 outB)
            {
                bool Free(Vector3 q) => Map.Bed(P(q)).Zone == Zone.Ground; bool fa = Free(a + outA), fb = Free(b + outB); if (!fa && !fb) return;
                if (fa != fb) { Vector3 lo = fa ? a : b, hi = fa ? b : a, ol = fa ? outA : outB, oh = fa ? outB : outA; float t0 = 0, t1 = 1; for (int k = 0; k < 7; k++) { float m = (t0 + t1) / 2; if (Free(lo.Lerp(hi, m) + ol.Lerp(oh, m))) t0 = m; else t1 = m; } a = lo; b = lo.Lerp(hi, t1); }
                int t = Tile(P((a + b) * .5f)); if (t >= 0) lock (Cuts) (Cuts[t] ??= new()).Add((a, b));
            }
            Vector3 Low(Vector3 v, float y) => new(v.X, y, v.Z);
            Parallel.For(0, Ribbons.Length, r =>
            {
                var b = Ribbons[r]; for (int i = 0; i < b.S.Length; i++)
                {
                    if (i + 1 < b.S.Length && !b.Deck[i]) for (int q = 0; q < 2; q++) { var oa = (b.Back[i][q] - b.V[i][q == 0 ? 0 : ^1]).Normalized() * .12f; var ob = (b.Back[i + 1][q] - b.V[i + 1][q == 0 ? 0 : ^1]).Normalized() * .12f; oa.Y = ob.Y = 0; Cut(Low(b.Back[i][q], b.Foot[i][q]), Low(b.Back[i + 1][q], b.Foot[i + 1][q]), oa, ob); }
                    // Culée : le sol reprend sous le tablier.
                    bool before = i > 0 && b.Deck[i - 1], after = i + 1 < b.S.Length && b.Deck[i]; if (before == after || i == 0 || i == b.S.Length - 1) continue; var dir = b.R.Along(b.S[i]) * (after ? .12f : -.12f); var o = new Vector3(dir.X, 0, dir.Z); float w = b.R.Half + b.R.Walk; const int M = 4; for (int k = 0; k < M; k++) { Vector3 Q(int e) { var p = b.R.At(b.S[i], w * (2f * e / M - 1)); return new Vector3(p.X, Map.Terrain(p) + (e is 0 or M ? Map.Curb : -.06f), p.Z); /* sous la chaussée : le sol ne doit pas dépasser au bout du tablier */ } Cut(Q(k), Q(k + 1), o, o); }
                }
            });
            Parallel.For(0, Plazas.Length, i => { var z = Plazas[i]; if (z == null) return; foreach (var (kerb, back, foot) in z.Corner) for (int q = 0; q + 1 < back.Length; q++) { var oa = (back[q] - kerb[q]).Normalized() * .12f; var ob = (back[q + 1] - kerb[q + 1]).Normalized() * .12f; oa.Y = ob.Y = 0; Cut(Low(back[q], foot[q]), Low(back[q + 1], foot[q + 1]), oa, ob); } });
            for (int i = 0; i < n; i++) foreach (int k in new[] { 0, 6 }) { var oa = (River[i][k] - River[i][3]).Normalized() * .3f; var ob = (River[i + 1][k] - River[i + 1][3]).Normalized() * .3f; oa.Y = ob.Y = 0; Cut(River[i][k], River[i + 1][k], oa, ob); }
        }

        static float[] Offsets(Road r, bool fine)
        {
            float h = r.Half; if (!fine) return r.Class >= RoadClass.Avenue ? new[] { -h, 0, h } : new[] { -h, h }; var l = new List<float> { h, h - .45f }; if (r.Class == RoadClass.Lane) l.Add(h - 1.2f); else if (r.Class == RoadClass.Track && !r.Tar) { l.Add(2.3f); l.Add(1.6f); l.Add(.9f); } else if (r.Class != RoadClass.Ramp) for (int k = 0; k < r.Lanes; k++) { float o = r.Lane(k); foreach (float e in new[] { .82f, 0, -.82f }) if (o + e < h - .5f && o + e > .15f) l.Add(o + e); } else { l.Add(.85f); }
            var d = new List<float>(); foreach (float q in l) d.Add(-q); d.Add(0); l.Reverse(); d.AddRange(l); d.Sort(); for (int i = d.Count - 1; i > 0; i--) if (d[i] - d[i - 1] < .2f) d.RemoveAt(i == d.Count - 1 ? i - 1 : i); return d.ToArray();
        }
        Ribbon Make(Road r)
        {
            // Rangs : aux points de l'axe, en sautant ceux qu'une droite remplace sans écart visible.
            float a = r.TrimA, z = Math.Max(a + .5f, r.Length - r.TrimB), max = Fine ? 13.6f : 46, tol = Fine ? .03f : .45f, w = r.Half + r.Walk; var all = new List<float> { a }; for (int i = 0; i < r.P.Length; i++) { float s = i * r.Step; if (s > a + 1 && s < z - 1) all.Add(s); } all.Add(z);
            bool Air(float s) => r.Air != null && r.Bridge(s); Vector3 Mid(float s, float d) { var p = r.At(s, d); return new Vector3(p.X, r.Surface(s, p, Map.Terrain(p)), p.Z); }
            var keep = new List<float> { a }; var edge = new Dictionary<float, (Vector3 l, Vector3 r)>(); (Vector3 l, Vector3 r) E(float s) => edge.TryGetValue(s, out var e) ? e : edge[s] = (Mid(s, -w), Mid(s, w));
            // Creux ou bosse entre deux points de l'axe : rangs supplémentaires, pour que la chaussée suive la hauteur calculée.
            if (Fine && r.Class != RoadClass.Track) for (int i = 0, guard = 0; i + 1 < all.Count && guard < 4000; guard++) { float s0 = all[i], s1 = all[i + 1], m = (s0 + s1) / 2; if (s1 - s0 > 1.2f) { var e0 = E(s0); var e1 = E(s1); var q = E(m); if (Math.Abs(q.l.Y - (e0.l.Y + e1.l.Y) / 2) > .02f || Math.Abs(q.r.Y - (e0.r.Y + e1.r.Y) / 2) > .02f) { all.Insert(i + 1, m); continue; } } i++; }
            for (int i = 0; i < all.Count - 1;)
            {
                int j = i + 1; for (int k = i + 2; k < all.Count && all[k] - all[i] <= max; k++)
                {
                    bool ok = Air((all[i] + all[i + 1]) / 2) == Air((all[k] + all[k - 1]) / 2) && Air((all[k - 1] + all[k - 2]) / 2) == Air((all[k] + all[k - 1]) / 2); var e0 = E(all[i]); var e1 = E(all[k]); for (int m = i + 1; m < k && ok; m++) { float t = (all[m] - all[i]) / (all[k] - all[i]); var q = E(all[m]); if (q.l.DistanceTo(e0.l.Lerp(e1.l, t)) > tol || q.r.DistanceTo(e0.r.Lerp(e1.r, t)) > tol) ok = false; } if (!ok) break; j = k;
                }
                keep.Add(all[j]); i = j;
            }
            var b = new Ribbon { R = r, S = keep.ToArray(), D = Offsets(r, Fine) }; int n = b.S.Length; b.V = new Vector3[n][]; b.Back = new Vector3[n][]; b.Foot = new float[n][]; b.Deck = new bool[n]; b.Up = new Vector3[n]; bool bed = r.Class == RoadClass.Ramp;
            for (int i = 0; i < n; i++)
            {
                float s = b.S[i]; if (i + 1 < n) b.Deck[i] = Air((s + b.S[i + 1]) / 2); var row = b.V[i] = new Vector3[b.D.Length]; for (int k = 0; k < row.Length; k++) { row[k] = Mid(s, b.D[k]); if (bed && On(Map.Motorway, row[k], .3f)) row[k].Y -= .045f; }
                b.Back[i] = new Vector3[2]; b.Foot[i] = new float[2]; for (int q = 0; q < 2; q++) { var p = r.At(s, q == 0 ? -w : w); float land = Map.Terrain(p), y = r.Surface(s, p, land) + Map.Curb; b.Back[i][q] = new Vector3(p.X, y, p.Z); b.Foot[i][q] = Math.Abs(land + Map.Curb - y) < .3f && r.Land(s) > .99f ? y : land + Map.Curb; }
            }
            for (int i = 0; i < n; i++) { var f = b.V[Math.Min(n - 1, i + 1)][0] - b.V[Math.Max(0, i - 1)][0]; b.Up[i] = f.Cross(b.V[i][^1] - b.V[i][0]).Normalized(); if (b.Up[i].Y < 0) b.Up[i] = -b.Up[i]; }
            return b;
        }
        /// <summary>Le point est-il sur la chaussée ou l'accotement d'une route donnée, à peu près au même niveau ?</summary>
        public static bool On(Road r, Vector3 v, float margin) { if (!r.Box(P(v), r.Half + r.Walk)) return false; float d = r.Project(P(v), out float s, out _); return d < r.Half + margin && Math.Abs(r.Level(s) - v.Y) < 1; }

        Plaza Make(Junction n)
        {
            var z = new Plaza { N = n, Y = Map.Terrain(n.Pos), Corner = new (Vector3[], Vector3[], float[])[n.Corners.Length] }; int k = n.Arms.Length; var ring = new List<Vector3>();
            Vector3 L(P2 p, float up) => new(p.X, Map.Terrain(p) + up, p.Z);
            for (int c = 0; c < k; c++)
            {
                var e = n.Corners[c]; var keep = new List<int>(); int m = e.Kerb.Length; for (int i = 0; i < m; i++) if (Fine || i == 0 || i == m - 1 || i % 3 == 1) keep.Add(i); var kerb = new Vector3[keep.Count]; var back = new Vector3[keep.Count]; var foot = new float[keep.Count]; for (int i = 0; i < kerb.Length; i++) { kerb[i] = L(e.Kerb[keep[i]], 0); back[i] = L(e.Back[keep[i]], Map.Curb); foot[i] = back[i].Y; }
                // Les bouts reprennent exactement le dernier rang des deux routes.
                void Join(int at, Arm arm, bool left) { var b = Ribbons[arm.R.Id]; int i = arm.Fwd ? 0 : b.S.Length - 1; bool right = arm.Fwd != left; kerb[at] = right ? b.V[i][^1] : b.V[i][0]; int q = right ? 1 : 0; back[at] = b.Back[i][q]; foot[at] = b.Foot[i][q]; }
                Join(0, n.Arms[c], true); Join(kerb.Length - 1, n.Arms[(c + 1) % k], false); z.Corner[c] = (kerb, back, foot); ring.AddRange(kerb);
                var next = n.Arms[(c + 1) % k]; var nb = Ribbons[next.R.Id]; var row = nb.V[next.Fwd ? 0 : nb.S.Length - 1]; if (next.Fwd) for (int i = row.Length - 2; i > 0; i--) ring.Add(row[i]); else for (int i = 1; i < row.Length - 1; i++) ring.Add(row[i]);
            }
            // Chaussée : le contour, un semis de points à l'intérieur, et l'îlot central qu'on évide.
            var w = new Weave(n.Pos, n.Reach + 5); var cuts = new List<(int, int)>(); int first = -1, prev = -1; foreach (var p in ring) { int id = w.Add(P(p), p.Y); if (first < 0) first = id; if (prev >= 0) cuts.Add((prev, id)); prev = id; } cuts.Add((prev, first)); var line = new P2[ring.Count]; for (int i = 0; i < line.Length; i++) line[i] = P(ring[i]);
            if (n.Ri > 0) { int m = Fine ? 28 : 12; z.Isle = new Vector3[m]; int f = -1, l = -1; for (int i = 0; i < m; i++) { float g = i * Mathf.Tau / m; var p = n.Pos + new P2(Mathf.Cos(g), Mathf.Sin(g)) * n.Ri; z.Isle[i] = L(p, 0); int id = w.Add(p, z.Isle[i].Y); if (f < 0) f = id; if (l >= 0) cuts.Add((l, id)); l = id; } cuts.Add((l, f)); }
            float gap = Fine ? 4 : 12; int half = (int)(n.Reach / gap) + 1; for (int i = -half; i <= half; i++) for (int j = -half; j <= half; j++) { var p = n.Pos + new P2(i * gap + (j & 1) * gap * .5f, j * gap * .87f); if (n.Ri > 0 && P2.Distance(p, n.Pos) < n.Ri + 1.2f || !In(line, p) || Rim(line, p) < gap * .4f) continue; w.Add(p, Map.Terrain(p)); }
            w.Fix(cuts); var v = new List<Vector3>(); for (int i = 0; i < w.P.Count; i++) v.Add(new Vector3(w.P[i].X, w.Y[i], w.P[i].Z)); var t = new List<int>(); foreach (var (a, b, c) in w.Triangles()) { var m = (w.P[a] + w.P[b] + w.P[c]) * (1 / 3f); if (!In(line, m) || n.Ri > 0 && P2.Distance(m, n.Pos) < n.Ri) continue; t.Add(a); t.Add(b); t.Add(c); } z.V = v.ToArray(); z.T = t.ToArray(); return z;
        }
        public static bool In(P2[] o, P2 p) { bool r = false; for (int i = 0, j = o.Length - 1; i < o.Length; j = i++) { var a = o[i]; var b = o[j]; if (a.Z > p.Z != b.Z > p.Z && p.X < (b.X - a.X) * (p.Z - a.Z) / (b.Z - a.Z) + a.X) r = !r; } return r; }
        static float Rim(P2[] o, P2 p) { float best = 99; for (int q = 0; q < o.Length; q++) { var a = o[q]; var e = o[(q + 1) % o.Length] - a; var w = p - a; float u = Math.Clamp((w.X * e.X + w.Z * e.Z) / Math.Max(1e-4f, e.X * e.X + e.Z * e.Z), 0, 1); best = Math.Min(best, (w - e * u).Length); } return best; }
    }
}
