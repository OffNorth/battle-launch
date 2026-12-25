using System;
using System.Collections.Generic;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Triangulation de Delaunay par insertions successives. Elle ne dépend que des points voisins : deux carreaux du monde
    /// calculés séparément tombent sur les mêmes triangles à leur frontière.
    /// </summary>
    public sealed class Weave
    {
        /// <summary>Points d'origine, hauteur comprise ; les trois premiers sont le triangle englobant.</summary>
        public readonly List<P2> P = new(); public readonly List<float> Y = new(); readonly List<double> x = new(), z = new();
        readonly List<int> v = new(), n = new(); readonly List<int> free = new(), hole = new(), stack = new(); readonly List<bool> dead = new(); readonly List<int> mark = new(); int last, stamp; readonly Dictionary<long, int> known = new(); int[] from = new int[64], to = new int[64];
        public Weave(P2 c, float r) { foreach (var q in new[] { new P2(-8, -6), new P2(8, -6), new P2(0, 9) }) { P.Add(c + q * r); Y.Add(0); x.Add(c.X + q.X * r); z.Add(c.Z + q.Z * r); } New(0, 1, 2); }
        int New(int a, int b, int c) { int t; if (free.Count > 0) { t = free[^1]; free.RemoveAt(free.Count - 1); v[3 * t] = a; v[3 * t + 1] = b; v[3 * t + 2] = c; dead[t] = false; } else { t = dead.Count; dead.Add(false); mark.Add(0); v.Add(a); v.Add(b); v.Add(c); n.Add(-1); n.Add(-1); n.Add(-1); } return t; }
        static long Key(P2 p) => (long)Math.Round(p.X * 50) << 32 ^ (uint)(int)Math.Round(p.Z * 50);
        /// <summary>Numéro du point ; un point déjà présent à 2 cm près n'est pas ajouté deux fois.</summary>
        public int Add(P2 p, float y)
        {
            long key = Key(p); if (known.TryGetValue(key, out int id)) return id; id = P.Count; P.Add(p); Y.Add(y); uint h = (uint)key * 2654435761u ^ (uint)(key >> 32) * 40503u; double jx = ((h & 0xFFFF) / 65535.0 - .5) * .002, jz = ((h >> 16) / 65535.0 - .5) * .002, px = p.X + jx, pz = p.Z + jz; x.Add(px); z.Add(pz); known[key] = id;
            int t = last; if (dead[t]) for (t = 0; dead[t]; t++) { } for (int guard = 0; guard < 4000; guard++) { int next = -1; for (int e = 0; e < 3; e++) { int a = v[3 * t + (e + 1) % 3], b = v[3 * t + (e + 2) % 3]; if ((x[b] - x[a]) * (pz - z[a]) - (z[b] - z[a]) * (px - x[a]) < 0) { next = n[3 * t + e]; break; } } if (next < 0) break; t = next; }
            stamp++; hole.Clear(); stack.Clear(); stack.Add(t); mark[t] = stamp; while (stack.Count > 0) { int q = stack[^1]; stack.RemoveAt(stack.Count - 1); hole.Add(q); for (int e = 0; e < 3; e++) { int o = n[3 * q + e]; if (o >= 0 && mark[o] != stamp && Inside(o, px, pz)) { mark[o] = stamp; stack.Add(o); } } }
            if (from.Length <= P.Count) { Array.Resize(ref from, P.Count * 2); Array.Resize(ref to, P.Count * 2); }
            int first = -1; var rim = new List<(int a, int b, int o)>(hole.Count + 2); foreach (int q in hole) for (int e = 0; e < 3; e++) { int o = n[3 * q + e]; if (o < 0 || mark[o] != stamp) rim.Add((v[3 * q + (e + 1) % 3], v[3 * q + (e + 2) % 3], o)); }
            foreach (int q in hole) { dead[q] = true; free.Add(q); }
            foreach (var (a, b, o) in rim) { int q = New(id, a, b); mark[q] = 0; n[3 * q] = o; if (o >= 0) for (int e = 0; e < 3; e++) { int m = v[3 * o + e]; if (m != a && m != b) { n[3 * o + e] = q; break; } } from[a] = q; to[b] = q; first = q; }
            foreach (var (a, b, _) in rim) { int q = from[a]; n[3 * q + 1] = from[b]; n[3 * q + 2] = to[a]; } last = first; return id;
        }
        bool Inside(int t, double px, double pz)
        {
            int a = v[3 * t], b = v[3 * t + 1], c = v[3 * t + 2]; double ax = x[a] - px, az = z[a] - pz, bx = x[b] - px, bz = z[b] - pz, cx = x[c] - px, cz = z[c] - pz;
            return (ax * ax + az * az) * (bx * cz - cx * bz) - (bx * bx + bz * bz) * (ax * cz - cx * az) + (cx * cx + cz * cz) * (ax * bz - bx * az) > 0;
        }
        /// <summary>Force des segments à apparaître comme arêtes : ceux qui manquent sont coupés en deux, à hauteur moyenne.</summary>
        public void Fix(List<(int a, int b)> cuts)
        {
            var edges = new HashSet<long>(); for (int pass = 0; pass < 7; pass++)
            {
                edges.Clear(); for (int t = 0; t < dead.Count; t++) if (!dead[t]) for (int e = 0; e < 3; e++) { int a = v[3 * t + e], b = v[3 * t + (e + 1) % 3]; edges.Add((long)Math.Min(a, b) << 32 | (uint)Math.Max(a, b)); }
                bool clean = true; for (int i = cuts.Count - 1; i >= 0; i--) { var (a, b) = cuts[i]; if (a == b || edges.Contains((long)Math.Min(a, b) << 32 | (uint)Math.Max(a, b)) || P2.Distance(P[a], P[b]) < .25f) continue; int m = Add((P[a] + P[b]) * .5f, (Y[a] + Y[b]) * .5f); if (m == a || m == b) continue; cuts[i] = (a, m); cuts.Add((m, b)); clean = false; } if (clean) return;
            }
        }
        /// <summary>Triangles utiles, sommets dans le sens inverse des aiguilles d'une montre.</summary>
        public IEnumerable<(int a, int b, int c)> Triangles() { for (int t = 0; t < dead.Count; t++) if (!dead[t] && v[3 * t] > 2 && v[3 * t + 1] > 2 && v[3 * t + 2] > 2) yield return (v[3 * t], v[3 * t + 1], v[3 * t + 2]); }
    }
}
