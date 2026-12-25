using System;
using System.Collections.Generic;
using Godot;

namespace MarlowBay
{
    /// <summary>
    /// Dessin groupé de l'interface : cercles, arcs, traits et polygones d'un élément s'accumulent dans un seul paquet de triangles,
    /// aux bords adoucis, envoyé en un appel ; les textes viennent par-dessus. Sans cela, chaque trait coûterait un appel de dessin.
    /// </summary>
    public static class Pen
    {
        static CanvasItem on; static readonly List<Vector2> pts = new(); static readonly List<Color> cols = new(); static readonly List<int> idx = new(); static readonly List<(Font f, Vector2 p, string t, int size, Color k, HorizontalAlignment a, float w)> texts = new(); static Vector2[] side = new Vector2[64]; const float Soft = 1.2f;
        public static void Begin(CanvasItem c) { on = c; pts.Clear(); cols.Clear(); idx.Clear(); texts.Clear(); }
        public static void End()
        {
            if (idx.Count > 0) RenderingServer.CanvasItemAddTriangleArray(on.GetCanvasItem(), idx.ToArray(), pts.ToArray(), cols.ToArray()); foreach (var x in texts) on.DrawString(x.f, x.p + new Vector2(1.5f, 2), x.t, x.a, x.w, x.size, new Color(0, 0, 0, .5f * x.k.A)); foreach (var x in texts) on.DrawString(x.f, x.p, x.t, x.a, x.w, x.size, x.k); Begin(null);
        }
        /// <summary>Garde ce qui vient d'être dessiné dans un maillage, à renvoyer tel quel aux images suivantes.</summary>
        public static ArrayMesh Keep()
        {
            var m = new ArrayMesh(); if (idx.Count > 0) { var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = pts.ToArray(); a[(int)Mesh.ArrayType.Color] = cols.ToArray(); a[(int)Mesh.ArrayType.Index] = idx.ToArray(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); } Begin(null); return m;
        }
        public static void Text(Font f, Vector2 p, string t, int size, Color k, HorizontalAlignment a, float w) => texts.Add((f, p, t, size, k, a, w));
        static int V(Vector2 p, Color c) { pts.Add(p); cols.Add(c); return pts.Count - 1; }
        static void Tri(int a, int b, int c) { idx.Add(a); idx.Add(b); idx.Add(c); }
        static void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }
        static Color Off(Color c) => new(c, 0);
        public static void Circle(Vector2 p, float r, Color c)
        {
            int n = Mathf.Clamp((int)(6 + r * .9f), 10, 72), o = V(p, c), first = pts.Count; for (int i = 0; i < n; i++) { var d = Vector2.FromAngle(i * Mathf.Tau / n); V(p + d * Mathf.Max(0, r - Soft / 2), c); V(p + d * (r + Soft / 2), Off(c)); }
            for (int i = 0; i < n; i++) { int a = first + 2 * i, b = first + 2 * ((i + 1) % n); Tri(o, a, b); Quad(a, a + 1, b + 1, b); }
        }
        public static void Arc(Vector2 p, float r, float a0, float a1, Color c, float w)
        {
            int n = Mathf.Clamp((int)(Mathf.Abs(a1 - a0) / Mathf.Tau * (10 + r * .8f)) + 2, 3, 96), first = pts.Count; float h = w / 2; for (int i = 0; i <= n; i++) { var d = Vector2.FromAngle(Mathf.Lerp(a0, a1, i / (float)n)); V(p + d * (r - h - Soft / 2), Off(c)); V(p + d * (r - h + Soft / 2), c); V(p + d * (r + h - Soft / 2), c); V(p + d * (r + h + Soft / 2), Off(c)); }
            for (int i = 0; i < n; i++) for (int k = 0; k < 3; k++) { int a = first + 4 * i + k; Quad(a, a + 1, a + 5, a + 4); }
        }
        public static void Line(Vector2 a, Vector2 b, Color c, float w) { Span<Vector2> v = stackalloc Vector2[] { a, b }; Path(v, c, w); }
        /// <summary>Trait continu, coins en onglet ; refermé si le dernier point rejoint le premier.</summary>
        public static void Path(ReadOnlySpan<Vector2> q, Color c, float w)
        {
            int n = q.Length; if (n < 2) return; bool loop = n > 2 && q[0].DistanceSquaredTo(q[^1]) < .01f; if (side.Length < n) side = new Vector2[n * 2]; for (int i = 0; i < n; i++)
            {
                var u = i > 0 ? q[i] - q[i - 1] : loop ? q[0] - q[n - 2] : q[1] - q[0]; var v = i < n - 1 ? q[i + 1] - q[i] : loop ? q[1] - q[0] : u; u = u.Normalized(); v = v.Normalized(); if (u == Vector2.Zero) u = v; if (v == Vector2.Zero) v = u; var m = new Vector2(-u.Y - v.Y, u.X + v.X); float l = m.LengthSquared(); side[i] = l < .01f ? new Vector2(-u.Y, u.X) : m * Mathf.Min(2 / l, 1.6f);
            }
            float hi = Mathf.Max(.1f, w / 2 - Soft / 2), ho = w / 2 + Soft / 2; int first = pts.Count; for (int i = 0; i < n; i++) { V(q[i] - side[i] * ho, Off(c)); V(q[i] - side[i] * hi, c); V(q[i] + side[i] * hi, c); V(q[i] + side[i] * ho, Off(c)); }
            for (int i = 0; i + 1 < n; i++) for (int k = 0; k < 3; k++) { int a = first + 4 * i + k; Quad(a, a + 1, a + 5, a + 4); }
        }
        public static void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color k) { int o = V(a, k); V(b, k); V(c, k); V(d, k); Quad(o, o + 1, o + 2, o + 3); }
        public static void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color left, Color right) { int o = V(a, left); V(b, right); V(c, right); V(d, left); Quad(o, o + 1, o + 2, o + 3); }
        /// <summary>Polygone plein, même creux.</summary>
        public static void Poly(Vector2[] q, Color c)
        {
            int[] t = q.Length == 3 ? new[] { 0, 1, 2 } : Geometry2D.TriangulatePolygon(q); int first = pts.Count, n = q.Length; foreach (var p in q) V(p, c); foreach (int i in t) idx.Add(first + i); float area = 0; for (int i = 0; i < n; i++) area += q[i].Cross(q[(i + 1) % n]); float s = area > 0 ? -1 : 1;
            for (int i = 0; i < n; i++) { int j = (i + 1) % n; var d = (q[j] - q[i]).Normalized(); var o = new Vector2(-d.Y, d.X) * s * Soft; int a = V(q[i] + o, Off(c)), b = V(q[j] + o, Off(c)); Quad(first + i, first + j, b, a); }
        }
    }
}
