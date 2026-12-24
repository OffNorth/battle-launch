using System;
using System.Collections.Generic;
using Godot;

namespace MarlowBay
{
    /// <summary>Surfaces courbes : nappes échantillonnées sur une fonction et solides de révolution. Servent aux carrosseries, coques et roues.</summary>
    public sealed partial class MeshKit
    {
        /// <summary>Vitrage à employer à la place de celui des abribus.</summary>
        public ShaderMaterial Glaze;
        static int[] Thin(int n, int step, bool[] keep) { var l = new List<int>(); for (int i = 0; i < n; i++) if (i % step == 0 || i == n - 1 || keep != null && keep[i]) l.Add(i); return l.ToArray(); }

        /// <summary>
        /// Nappe f(u, v) échantillonnée aux valeurs données ; tournée vers dP/du × dP/dv. `mirror` ajoute la moitié gauche (x devient -x).
        /// `rank` : 0 présente à toutes les finesses, 1 aux deux premières, 2 de près seulement. `hole` : mailles à ne pas remplir.
        /// </summary>
        public void Sheet(Func<float, float, Vector3> f, float[] us, float[] vs, Ink ink, float lift = 0, bool mirror = true, int rank = 0, Func<float, float, Vector3> normal = null, Func<int, int, bool> hole = null, bool back = false, bool glass = false, bool[] keepU = null, bool[] keepV = null, Func<float, float, float> ao = null)
        {
            var kind = glass ? Kind.Glass : Kind.Solid; var s = Of(kind); int nu = us.Length, nv = vs.Length; float eu = (us[^1] - us[0]) * 6e-4f, ev = (vs[^1] - vs[0]) * 6e-4f, uLo = Mathf.Min(us[0], us[^1]), uHi = Mathf.Max(us[0], us[^1]), vLo = Mathf.Min(vs[0], vs[^1]), vHi = Mathf.Max(vs[0], vs[^1]);
            var P = new Vector3[nu * nv]; var N = new Vector3[nu * nv];
            for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++)
            {
                float u = us[i], v = vs[j]; Vector3 n; if (normal != null) n = normal(u, v); else { n = (f(Mathf.Clamp(u + eu, uLo, uHi), v) - f(Mathf.Clamp(u - eu, uLo, uHi), v)).Cross(f(u, Mathf.Clamp(v + ev, vLo, vHi)) - f(u, Mathf.Clamp(v - ev, vLo, vHi))); n = n.LengthSquared() < 1e-18f ? Vector3.Up : n.Normalized(); }
                P[i * nv + j] = f(u, v) + n * lift; N[i * nv + j] = back ? -n : n;
            }
            int[] Iu = Thin(nu, 1, null), Iv = Thin(nv, 1, null), Ju = Thin(nu, 2, keepU), Jv = Thin(nv, 2, keepV), Ku = Thin(nu, 4, keepU), Kv = Thin(nv, 4, keepV);
            for (int side = 0; side < (mirror ? 2 : 1); side++)
            {
                int o = s.V.Count; float m = side == 0 ? 1 : -1; for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++) { var p = P[i * nv + j]; var n = N[i * nv + j]; p.X *= m; n.X *= m; Add(p, n, ink, new Vector2(i / (nu - 1f), j / (nv - 1f)), kind, ao?.Invoke(us[i], vs[j]) ?? 1); }
                bool flip = side == 1 ^ back; void Fill(List<int> t, int[] a, int[] b)
                {
                    for (int x = 0; x + 1 < a.Length; x++) for (int y = 0; y + 1 < b.Length; y++) { if (hole != null && hole(a[x], b[y])) continue; int p0 = o + a[x] * nv + b[y], p1 = o + a[x + 1] * nv + b[y], p2 = o + a[x + 1] * nv + b[y + 1], p3 = o + a[x] * nv + b[y + 1]; if (flip) Two(t, p0, p3, p2, p1); else Two(t, p0, p1, p2, p3); }
                }
                Fill(s.I, Iu, Iv); if (rank < 2) Fill(s.J, Ju, Jv); if (rank < 1) Fill(s.K, Ku, Kv);
            }
        }

        /// <summary>Solide de révolution autour de l'axe x ; profil (x, rayon), la matière étant à droite du sens de parcours.</summary>
        public void Lathe(Vector3 c, Ink ink, int sides, int rank, params (float x, float r)[] p)
        {
            var s = Of(Kind.Solid); int n = p.Length, o = s.V.Count; for (int i = 0; i <= sides; i++)
            {
                float g = i * Mathf.Tau / sides, cs = Mathf.Cos(g), sn = Mathf.Sin(g); for (int j = 0; j < n; j++)
                {
                    var d = Vector2.Zero; if (j > 0) d += new Vector2(p[j].x - p[j - 1].x, p[j].r - p[j - 1].r).Normalized(); if (j + 1 < n) d += new Vector2(p[j + 1].x - p[j].x, p[j + 1].r - p[j].r).Normalized(); d = d.Normalized(); Add(c + new Vector3(p[j].x, p[j].r * cs, p[j].r * sn), new Vector3(-d.Y, d.X * cs, d.X * sn), ink, new Vector2(i / (float)sides, j / (n - 1f)));
                }
            }
            void Fill(List<int> t, int step, int[] b) { for (int i = 0; i < sides; i += step) for (int y = 0; y + 1 < b.Length; y++) { int i1 = Math.Min(i + step, sides); Two(t, o + i * n + b[y], o + i1 * n + b[y], o + i1 * n + b[y + 1], o + i * n + b[y + 1]); } }
            Fill(s.I, 1, Thin(n, 1, null)); if (rank < 2) Fill(s.J, 2, Thin(n, n > 5 ? 2 : 1, null)); if (rank < 1) Fill(s.K, 4, Thin(n, n > 5 ? 3 : 1, null));
        }
        /// <summary>Tuyau courbe passant par des points.</summary>
        public void Pipe(Vector3[] p, float r, Ink ink, int sides = 6, int rank = 1)
        {
            var s = Of(Kind.Solid); int n = p.Length, o = s.V.Count; Vector3 side = Vector3.Zero; for (int i = 0; i < n; i++)
            {
                var d = (p[Math.Min(i + 1, n - 1)] - p[Math.Max(i - 1, 0)]).Normalized(); side = side == Vector3.Zero ? d.Cross(Mathf.Abs(d.Y) > .9f ? Vector3.Right : Vector3.Up).Normalized() : (side - d * side.Dot(d)).Normalized(); var up = d.Cross(side);
                for (int j = 0; j <= sides; j++) { float g = j * Mathf.Tau / sides; var e = side * Mathf.Cos(g) + up * Mathf.Sin(g); Add(p[i] + e * r, e, ink, new Vector2(j / (float)sides, i / (n - 1f))); }
            }
            void Fill(List<int> t, int su, int[] a) { for (int x = 0; x + 1 < a.Length; x++) for (int j = 0; j < sides; j += su) { int a0 = o + a[x] * (sides + 1), a1 = o + a[x + 1] * (sides + 1), j1 = Math.Min(j + su, sides); Two(t, a0 + j, a0 + j1, a1 + j1, a1 + j); } }
            Fill(s.I, 1, Thin(n, 1, null)); if (rank < 2) Fill(s.J, sides > 5 ? 2 : 1, Thin(n, 2, null)); if (rank < 1) Fill(s.K, sides > 5 ? 2 : 1, Thin(n, 4, null));
        }
        /// <summary>Quadrilatère visible des deux côtés.</summary>
        public void Leaf2(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Ink k) { Quad(a, b, c, d, k); Quad(d, c, b, a, k); }
    }

    /// <summary>Courbe lisse passant par des points, sans jamais dépasser leurs hauteurs (Fritsch-Carlson).</summary>
    public sealed class Curve
    {
        readonly (float x, float y)[] p; readonly float[] t;
        public static implicit operator Curve(float y) => new((0, y));
        public Curve(params (float x, float y)[] pts)
        {
            p = ((float, float)[])pts.Clone(); Array.Sort(p, (a, b) => a.x.CompareTo(b.x)); int n = p.Length; t = new float[n]; if (n < 2) return; var d = new float[n - 1]; for (int i = 0; i < n - 1; i++) d[i] = (p[i + 1].y - p[i].y) / (p[i + 1].x - p[i].x);
            t[0] = d[0]; t[^1] = d[^1]; for (int i = 1; i < n - 1; i++) t[i] = d[i - 1] * d[i] <= 0 ? 0 : 2 * d[i - 1] * d[i] / (d[i - 1] + d[i]);
        }
        public float At(float x)
        {
            if (p.Length == 1 || x <= p[0].x) return p[0].y; if (x >= p[^1].x) return p[^1].y; int i = 0; while (x > p[i + 1].x) i++; float h = p[i + 1].x - p[i].x, s = (x - p[i].x) / h, s2 = s * s, s3 = s2 * s; return (2 * s3 - 3 * s2 + 1) * p[i].y + (s3 - 2 * s2 + s) * h * t[i] + (3 * s2 - 2 * s3) * p[i + 1].y + (s3 - s2) * h * t[i + 1];
        }
    }
}
