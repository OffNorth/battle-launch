using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Assemble des formes simples en un seul maillage. On dessine en « z = avant / nord » ; Build() retourne z, car dans Godot l'avant est -z.
    /// Deux sorties pour les mêmes formes : d'origine (palette et 4 façades) ou réaliste (arêtes adoucies, matières en mètres, occlusion).
    /// </summary>
    public sealed partial class MeshKit
    {
        enum Kind { Solid, F1, F2, F3, F4, Wall, Leaf, Shade, Glass, Land }
        const int Kinds = 10, Lods = 6;
        sealed class Sub { public readonly List<Vector3> V = new(), N = new(); public readonly List<Vector2> U = new(), W = new(); public readonly List<int> I = new(), J = new(), K = new(), B = new(); public readonly List<Color> C = new(); public readonly List<float> D = new(); }
        readonly Sub[] subs = new Sub[Kinds * Lods];
        /// <summary>Os suivi par les sommets ajoutés, ou -1.</summary>
        /// <summary>Garde le repère de Godot (les pièces, où meubles, gens et murs partagent les mêmes coordonnées) au lieu de retourner z.</summary>
        public bool Inner; public int Bone = -1; public Basis M = Basis.Identity; public Vector3 O; public readonly bool Rich = Art.Rich;
        /// <summary>0 : toujours affiché ; 1 : mobilier, visible à moins de 130 m ; 2 : petits détails, à moins de 80 m, rangés par quart de bloc.</summary>
        public int Lod;
        /// <summary>Quart de bloc (0 à 3) des petits détails : la distance d'affichage se mesure au centre de chaque quart.</summary>
        public int Zone;
        /// <summary>Rayon maximal des arêtes adoucies ; 0 = arêtes vives (vue lointaine).</summary>
        public float Bevel = .03f;
        /// <summary>Occlusion ambiante des sommets ajoutés.</summary>
        public float Ao = 1;
        /// <summary>Matériau des surfaces pleines (ville ou objets mobiles).</summary>
        public ShaderMaterial Skin;

        Sub Of(Kind k) => subs[(Lod < 2 ? Lod : 2 + Zone) * Kinds + (int)k] ??= new Sub();
        int Add(Vector3 p, Vector3 nor, Ink u, Vector2 uv, Kind kind = Kind.Solid, float ao = 1)
        {
            var s = Of(kind); s.V.Add(M * p + O); s.N.Add((M * nor).Normalized()); s.U.Add(Rich ? uv : kind == Kind.Solid ? Art.Cell(u) : uv); if (Bone >= 0) s.B.Add(Bone);
            if (Rich) { var c = Art.Rgb(u.Rgb); c.A = Mathf.Clamp(ao * Ao, 0, 1); s.C.Add(c); s.D.Add(Pack(u)); }
            return s.V.Count - 1;
        }
        /// <summary>
        /// Couche, lueur, rugosité et métal dans un seul nombre entier (exact jusqu'à 2^24) : en OpenGL, Godot 4.5 ne transmet que la
        /// première valeur d'un attribut sur quatre octets.
        /// </summary>
        public static float Pack(Ink u) => (int)u.S + (u.Lit ? 32 : 0) + 64 * Mathf.RoundToInt(Mathf.Clamp(u.Rough, 0, 2) * 63.5f) + 8192 * Mathf.RoundToInt(Mathf.Clamp(u.Metal, 0, 1) * 15);
        /// <summary>Position du point sur la matière, en carreaux : horizontale vers la droite, verticale le long de la pente.</summary>
        static Vector2 Tile(Vector3 p, Vector3 n, Ink u, bool turn = false)
        {
            Vector3 t, b; if (Mathf.Abs(n.Y) > .985f) { t = Vector3.Right; b = Vector3.Back * Mathf.Sign(n.Y); } else { t = new Vector3(-n.Z, 0, n.X).Normalized(); b = (Vector3.Up - n * n.Y).Normalized(); }
            float k = 1 / SurfTable.Size[(int)u.S]; var uv = new Vector2(p.Dot(t), -p.Dot(b)) * k; return turn ? new Vector2(uv.Y, uv.X) : uv;
        }

        /// <summary>Quadrilatère, coins dans le sens horaire vu de face.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Ink u)
        {
            var nor = Normal(a, b, c, d); int i = Add(a, nor, u, Tile(a, nor, u)); Add(b, nor, u, Tile(b, nor, u)); Add(c, nor, u, Tile(c, nor, u)); Add(d, nor, u, Tile(d, nor, u)); All(Of(Kind.Solid), i, i + 1, i + 2, i + 3);
        }
        /// <summary>Coin d'une surface découpée : position, normale, teinte propre.</summary>
        public struct Pin { public Vector3 P, N; public int Rgb; public Pin(Vector3 p, Vector3 n, int rgb) { P = p; N = n; Rgb = rgb; } public static Pin Mix(Pin a, Pin b, float t) => new(a.P.Lerp(b.P, t), a.N.Lerp(b.N, t), Art.Mix(a.Rgb, b.Rgb, t)); }
        /// <summary>Polygone convexe, coins dans le sens horaire vu de face. `flat` : la matière est plaquée vue du dessus, sans rupture d'une pente à l'autre.</summary>
        public void Poly(Ink s, ReadOnlySpan<Pin> c, bool flat, bool far = true)
        {
            // Palette d'origine : une seule teinte par facette, sinon la couleur glisserait d'une case de la palette à l'autre.
            int one = -1; if (!Rich) { int cr = 0, cg = 0, cb = 0; foreach (var q in c) { cr += q.Rgb >> 16 & 255; cg += q.Rgb >> 8 & 255; cb += q.Rgb & 255; } int n = c.Length; one = (cr / n & 0xF8) << 16 | (cg / n & 0xF8) << 8 | cb / n & 0xF8; }
            int o = 0; float k = 1 / SurfTable.Size[(int)s.S]; var nor = flat ? Vector3.Up : c[0].N; for (int i = 0; i < c.Length; i++) { var u = new Ink(one >= 0 ? one : c[i].Rgb, s.S, s.Rough, s.Metal, s.Lit); int q = Add(c[i].P, c[i].N, u, flat ? new Vector2(c[i].P.X * k, -c[i].P.Z * k) : Tile(c[i].P, nor, u)); if (i == 0) o = q; }
            var t = Of(Kind.Solid); for (int i = 1; i + 1 < c.Length; i++) { Tri(t.I, o, o + i, o + i + 1); if (far) { Tri(t.J, o, o + i, o + i + 1); Tri(t.K, o, o + i, o + i + 1); } }
        }
        static void Tri(List<int> t, int a, int b, int c) { t.Add(a); t.Add(b); t.Add(c); }
        /// <summary>Terrain naturel : sommet dont la couleur porte les parts de roche, sable, terre et dallage.</summary>
        public int Soil(Vector3 p, Vector3 n, Color w, float data) { var s = Of(Kind.Land); s.V.Add(p); s.N.Add(n); s.U.Add(Vector2.Zero); s.C.Add(w); s.D.Add(data); return s.V.Count - 1; }
        public void Soil(int a, int b, int c) => Tri(Of(Kind.Land).I, a, b, c);
        /// <summary>Repère de travail posé dans le monde, avant tourné vers `dir`.</summary>
        public void Stand(Vector3 at, Vector3 dir) { dir = dir.Normalized(); var x = Vector3.Up.Cross(dir).Normalized(); M = new Basis(x, dir.Cross(x), dir); O = at; }
        public void Rest() { M = Basis.Identity; O = Vector3.Zero; }
        /// <summary>Bande horizontale tournée vers le haut, dont la teinte passe de `ua` (bord a) à `ub` (bord b).</summary>
        public void Band(Vector3 a, Vector3 b, Vector3 along, Ink ua, Ink ub)
        {
            var c = b + along; var d = a + along; int i = Add(a, Vector3.Up, ua, Tile(a, Vector3.Up, ua)); Add(d, Vector3.Up, ua, Tile(d, Vector3.Up, ua)); Add(c, Vector3.Up, ub, Tile(c, Vector3.Up, ub)); Add(b, Vector3.Up, ub, Tile(b, Vector3.Up, ub)); var t = Of(Kind.Solid); if (along.Cross(b - a).Y > 0) All(t, i, i + 1, i + 2, i + 3); else All(t, i, i + 3, i + 2, i + 1);
        }
        /// <summary>Vitrage transparent vertical entre deux coins opposés, visible des deux côtés.</summary>
        public void Glazing(Vector3 lo, Vector3 hi)
        {
            var u = new Ink(0xFFFFFF); Vector3 a = lo, b = new(lo.X, hi.Y, lo.Z), c = hi, d = new(hi.X, lo.Y, hi.Z); if (!Rich) return; QuadUv(a, b, c, d, Vector2.Zero, Vector2.Down, Vector2.One, Vector2.Right, Kind.Glass, u);
        }
        /// <summary>Quadrilatère à coordonnées et normales libres, pour les surfaces courbes.</summary>
        public void Quad(Vector3[] p, Vector3[] n, Vector2[] uv, Ink u, float[] ao = null) { int i = 0; for (int k = 0; k < 4; k++) { int j = Add(p[k], n[k], u, uv[k], Kind.Solid, ao?[k] ?? 1); if (k == 0) i = j; } All(Of(Kind.Solid), i, i + 1, i + 2, i + 3); }
        static Vector3 Normal(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { var nor = (b - a).Cross(c - a); if (nor.LengthSquared() < 1e-10f) nor = (c - a).Cross(d - a); return nor.LengthSquared() < 1e-20f ? Vector3.Up : nor.Normalized(); }
        /// <summary>Quadrilatère présent aux trois niveaux de finesse ; au plus grossier, seulement s'il mesure plus de 12 cm.</summary>
        static void All(Sub s, int a, int b, int c, int d) { Two(s.I, a, b, c, d); Two(s.J, a, b, c, d); if (Mathf.Max((s.V[a] - s.V[c]).LengthSquared(), (s.V[b] - s.V[d]).LengthSquared()) > .03f) Two(s.K, a, b, c, d); }
        static void Two(List<int> t, int a, int b, int c, int d) { t.Add(a); t.Add(b); t.Add(c); t.Add(a); t.Add(c); t.Add(d); }
        void QuadUv(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Kind kind, Ink u = default)
        {
            var nor = Normal(a, b, c, d); int i = Add(a, nor, u, ua, kind); Add(b, nor, u, ub, kind); Add(c, nor, u, uc, kind); Add(d, nor, u, ud, kind); All(Of(kind), i, i + 1, i + 2, i + 3);
        }
        /// <summary>Rectangle horizontal tourné vers le haut.</summary>
        public void Flat(float x0, float z0, float x1, float z1, float y, int rgb, bool lit = false) => Flat(x0, z0, x1, z1, y, Art.Uv(rgb, lit));
        public void Flat(float x0, float z0, float x1, float z1, float y, Ink u) => Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), u);

        public void Box(Vector3 c, Vector3 s, int rgb, bool lit = false) => Box(c, s, Art.Uv(rgb, lit));
        public void Box(Vector3 c, Vector3 s, Ink u) => Loft(c - Vector3.Up * s.Y * .5f, new Vector2(s.X, s.Z), new Vector2(s.X, s.Z), s.Y, Vector2.Zero, u);
        public void Loft(Vector3 b, Vector2 bottom, Vector2 top, float h, Vector2 shift, int rgb, bool lit = false) => Loft(b, bottom, top, h, shift, Art.Uv(rgb, lit));
        /// <summary>Tronc de pyramide : base et sommet de tailles différentes, sommet décalé.</summary>
        public void Loft(Vector3 b, Vector2 bottom, Vector2 top, float h, Vector2 shift, Ink u)
        {
            bottom *= .5f; top *= .5f; var t = b + new Vector3(shift.X, h, shift.Y);
            Vector3 a0 = b + new Vector3(-bottom.X, 0, -bottom.Y), a1 = b + new Vector3(bottom.X, 0, -bottom.Y), a2 = b + new Vector3(bottom.X, 0, bottom.Y), a3 = b + new Vector3(-bottom.X, 0, bottom.Y);
            Vector3 t0 = t + new Vector3(-top.X, 0, -top.Y), t1 = t + new Vector3(top.X, 0, -top.Y), t2 = t + new Vector3(top.X, 0, top.Y), t3 = t + new Vector3(-top.X, 0, top.Y);
            if (Rich) { Hex(a0, a1, a2, a3, t0, t1, t2, t3, u); return; }
            Quad(a0, t0, t1, a1, u); Quad(a1, t1, t2, a2, u); Quad(a2, t2, t3, a3, u); Quad(a3, t3, t0, a0, u); Quad(t0, t3, t2, t1, u); Quad(a0, a1, a2, a3, u);
        }

        // Faces d'un volume à huit coins (0-3 en bas, 4-7 en haut), puis arêtes communes à deux faces.
        static readonly int[][] Face = { new[] { 0, 4, 5, 1 }, new[] { 1, 5, 6, 2 }, new[] { 2, 6, 7, 3 }, new[] { 3, 7, 4, 0 }, new[] { 4, 7, 6, 5 }, new[] { 0, 1, 2, 3 } };
        static readonly (int f, int g, int a, int b)[] Edge = Edges(); static readonly int[][] Corner = Corners();
        static (int, int, int, int)[] Edges() { var l = new List<(int, int, int, int)>(); for (int f = 0; f < 6; f++) for (int g = f + 1; g < 6; g++) { var s = Array.FindAll(Face[f], c => Array.IndexOf(Face[g], c) >= 0); if (s.Length == 2) l.Add((f, g, s[0], s[1])); } return l.ToArray(); }
        static int[][] Corners() { var r = new int[8][]; for (int c = 0; c < 8; c++) { var l = new List<int>(); for (int f = 0; f < 6; f++) if (Array.IndexOf(Face[f], c) >= 0) l.Add(f); r[c] = l.ToArray(); } return r; }
        /// <summary>
        /// Volume à six faces dont chaque arête est remplacée par un petit chanfrein. Les sommets gardent la normale de leur face :
        /// l'éclairage tourne en douceur sur l'arête et accroche la lumière comme un vrai coin, pour 44 triangles.
        /// </summary>
        public void Hex(Vector3 a0, Vector3 a1, Vector3 a2, Vector3 a3, Vector3 t0, Vector3 t1, Vector3 t2, Vector3 t3, Ink u)
        {
            Span<Vector3> P = stackalloc Vector3[8] { a0, a1, a2, a3, t0, t1, t2, t3 }; Span<int> id = stackalloc int[48]; Span<Vector3> N = stackalloc Vector3[6]; bool grain = u.S is Surf.Planks or Surf.WoodPainted or Surf.Steel; var sub = Of(Kind.Solid); var tri = sub.I;
            float lx = (a1 - a0).Length(), ly = (t0 - a0).Length(), lz = (a3 - a0).Length(), big = lx + ly + lz - Mathf.Max(lx, Mathf.Max(ly, lz)) - Mathf.Min(lx, Mathf.Min(ly, lz));
            for (int f = 0; f < 6; f++)
            {
                var c = Face[f]; Vector3 A = P[c[0]], B = P[c[1]], C = P[c[2]], D = P[c[3]], n = Normal(A, B, C, D); N[f] = n; bool turn = grain && (f >= 4 ? lz > lx : ly > (f % 2 == 0 ? lx : lz));
                for (int k = 0; k < 4; k++)
                {
                    var p = P[c[k]]; if (Bevel > 0) { Vector3 e = P[c[(k + 1) & 3]] - p, g = P[c[(k + 3) & 3]] - p; float le = e.Length(), lg = g.Length(), d = Mathf.Min(Bevel, .22f * Mathf.Min(le < 1e-3f ? 99 : le, lg < 1e-3f ? 99 : lg)); if (le > 1e-3f) p += e / le * d; if (lg > 1e-3f) p += g / lg * d; }
                    id[f * 8 + c[k]] = Add(p, n, u, Tile(p, n, u, turn));
                }
                int q0 = id[f * 8 + c[0]], q1 = id[f * 8 + c[1]], q2 = id[f * 8 + c[2]], q3 = id[f * 8 + c[3]]; Two(tri, q0, q1, q2, q3); if (Bevel > 0 || big > .05f) Two(sub.J, q0, q1, q2, q3); if (big > .13f) Two(sub.K, q0, q1, q2, q3);
            }
            if (Bevel <= 0) return; var v = Of(Kind.Solid).V;
            void Tri(int a, int b, int c, Vector3 n) { if ((v[b] - v[a]).Cross(v[c] - v[a]).Dot(n) < 0) (b, c) = (c, b); tri.Add(a); tri.Add(b); tri.Add(c); }
            foreach (var (f, g, a, b) in Edge) { int i = id[f * 8 + a], j = id[f * 8 + b], k = id[g * 8 + b], l = id[g * 8 + a]; var n = M * (N[f] + N[g]); Tri(i, j, k, n); Tri(i, k, l, n); }
            for (int c = 0; c < 8; c++) { var f = Corner[c]; Tri(id[f[0] * 8 + c], id[f[1] * 8 + c], id[f[2] * 8 + c], M * (N[f[0]] + N[f[1]] + N[f[2]])); }
        }

        static readonly Surf[] WallOf = { Surf.Concrete, Surf.Plaster, Surf.Corrugated, Surf.Brick }; static readonly int[] WallTint = { 0xB4B8B6, 0xD2C2AA, 0x5E6E78, 0x9E6B56 };
        /// <summary>Quatre murs avec fenêtres et un toit. `shop` : vitrines au rez-de-chaussée du côté indiqué (+1 nord, -1 sud).</summary>
        public void Building(Vector3 c, float w, float d, float h, int style, int roof, int shop = 0)
        {
            float x = w * .5f, z = d * .5f, y0 = c.Y, y1 = c.Y + h; int s = style % 4; Ink ink = default;
            if (Rich) { var tint = Art.Mix(WallTint[s], 0xD6D0C4, (style / 4 % 5) * .11f); ink = new Ink(tint, s == 1 && style / 4 % 3 == 0 ? Surf.Stone : s == 2 && h > 9 ? Surf.PaintMetal : WallOf[s]); }
            void Wall(Vector3 a, Vector3 b, float len, bool front)
            {
                if (!Rich) { const float T = 14f; QuadUv(a, a + Vector3.Up * h, b + Vector3.Up * h, b, Vector2.Zero, new Vector2(0, h / T), new Vector2(len / T, h / T), new Vector2(len / T, 0), (Kind)(1 + s)); return; }
                var q = Of(Kind.Wall); int i = q.V.Count; QuadUv(a, a + Vector3.Up * h, b + Vector3.Up * h, b, Vector2.Zero, new Vector2(0, h), new Vector2(len, h), new Vector2(len, 0), Kind.Wall, ink);
                float data = (int)ink.S + 32 * (s + (front ? 8 : 0)) + 512 * (style * 37 & 255) + (style / 2 % 3 == 0 ? 131072 : 0); for (int k = 0; k < 4; k++) { q.W.Add(new Vector2(len, h)); q.D[i + k] = data; }
            }
            Wall(new Vector3(c.X - x, y0, c.Z - z), new Vector3(c.X + x, y0, c.Z - z), w, shop < 0); Wall(new Vector3(c.X + x, y0, c.Z - z), new Vector3(c.X + x, y0, c.Z + z), d, false);
            Wall(new Vector3(c.X + x, y0, c.Z + z), new Vector3(c.X - x, y0, c.Z + z), w, shop > 0); Wall(new Vector3(c.X - x, y0, c.Z + z), new Vector3(c.X - x, y0, c.Z - z), d, false);
            if (!Rich || Bevel <= 0) { Flat(c.X - x, c.Z - z, c.X + x, c.Z + z, y1, roof); return; }
            // Toit en retrait derrière un acrotère coiffé : la hauteur totale ne change pas.
            var top = Art.Uv(roof); var cap = new Ink(Art.Mix(ink.Rgb, 0xC8C4BA, .5f), Surf.Concrete); const float R = .5f, E = .3f; Ao = .8f; Flat(c.X - x + E, c.Z - z + E, c.X + x - E, c.Z + z - E, y1 - R, top); Ao = 1;
            foreach (int q in new[] { -1, 1 }) { Box(new Vector3(c.X, y1 - R * .5f + .03f, c.Z + q * (z - E * .5f + .03f)), new Vector3(w + .12f, R + .06f, E + .06f), cap); Box(new Vector3(c.X + q * (x - E * .5f + .03f), y1 - R * .5f + .03f, c.Z), new Vector3(E + .06f, R + .06f, d - E * 2), cap); }
            Contact(c.X - x, c.Z - z, c.X + x, c.Z + z, y0 + .02f, 1.5f, .5f);
        }

        /// <summary>Ombre douce au pied d'un volume rectangulaire.</summary>
        public void Contact(float x0, float z0, float x1, float z1, float y, float spread, float dark, bool full = false)
        {
            if (!Rich) return; float[] xs = { x0 - spread, x0, x1, x1 + spread }, zs = { z0 - spread, z0, z1, z1 + spread }; var s = Of(Kind.Shade); int o = s.V.Count; var u = new Ink(0xFFFFFF);
            for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) { Add(new Vector3(xs[i], y, zs[j]), Vector3.Up, u, Vector2.Zero, Kind.Shade, i is 1 or 2 && j is 1 or 2 ? dark : 0); }
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) if (full || i != 1 || j != 1) { int a = o + i * 4 + j, b = a + 1, c = a + 5, d = a + 4; if ((i == 0) == (j == 0) || i == 1 || j == 1) Two(s.I, a, b, c, d); else Two(s.I, b, c, d, a); }
        }
        /// <summary>Ombre douce ronde ou ovale, plus foncée au centre.</summary>
        public void Blob(Vector3 c, float rx, float rz, float dark)
        {
            if (!Rich) return; var s = Of(Kind.Shade); var u = new Ink(0xFFFFFF); int o = Add(c, Vector3.Up, u, Vector2.Zero, Kind.Shade, dark); const int N = 14;
            for (int i = 0; i < N; i++) { float g = i * Mathf.Tau / N; Add(c + new Vector3(Mathf.Cos(g) * rx, 0, Mathf.Sin(g) * rz), Vector3.Up, u, Vector2.Zero, Kind.Shade, 0); } for (int i = 0; i < N; i++) { s.I.Add(o); s.I.Add(o + 1 + (i + 1) % N); s.I.Add(o + 1 + i); }
        }

        public void Tube(Vector3 a, Vector3 b, float ra, float rb, int rgb, int sides = 7, bool caps = true, bool lit = false) => Tube(a, b, ra, rb, Art.Uv(rgb, lit), sides, caps);
        public void Tube(Vector3 a, Vector3 b, float ra, float rb, Ink u, int sides = 7, bool caps = true)
        {
            var ax = (b - a).Normalized(); var side = ax.Cross(Mathf.Abs(ax.Y) > .9f ? Vector3.Right : Vector3.Up).Normalized(); var up = ax.Cross(side); var t = Of(Kind.Solid).I; float len = (b - a).Length(), tile = SurfTable.Size[(int)u.S], big = Mathf.Max(ra, rb);
            if (Rich && Bevel > 0) sides = Mathf.Max(sides, big < .05f ? 8 : big < .15f ? 12 : big < .6f ? 18 : big < 2 ? 26 : 36);
            // En réaliste, le bord des extrémités est arrondi par un anneau supplémentaire.
            float e0 = Rich && caps ? Mathf.Min(Mathf.Min(Bevel, big * .2f), len * .2f) : 0; var rings = new List<(Vector3 c, float r, float slope, float at)>(); float cone = (ra - rb) / Mathf.Max(len, 1e-4f);
            if (e0 > .002f) { if (ra > e0 * 2) rings.Add((a, ra - e0, -1.2f, 0)); rings.Add((a + ax * e0, ra, cone, e0)); rings.Add((b - ax * e0, rb, cone, len - e0)); if (rb > e0 * 2) rings.Add((b, rb - e0, 1.2f, len)); } else { rings.Add((a, ra, cone, 0)); rings.Add((b, rb, cone, len)); }
            int s0 = Of(Kind.Solid).V.Count, w = sides + 1; float around = Mathf.Max(1, Mathf.Round(Mathf.Tau * big / tile * 2) * .5f); if (big < tile * .2f) around = Mathf.Tau * big / tile;
            foreach (var (c, r, slope, at) in rings) for (int i = 0; i <= sides; i++) { float g = i * Mathf.Pi * 2 / sides; var d = side * Mathf.Cos(g) + up * Mathf.Sin(g); Add(c + d * r, d + ax * slope, u, new Vector2(i * around / sides, -at / tile)); }
            for (int q = 0; q + 1 < rings.Count; q++) for (int i = 0; i < sides; i++) { int k = s0 + q * w + i; t.Add(k); t.Add(k + 1); t.Add(k + w); t.Add(k + w); t.Add(k + 1); t.Add(k + w + 1); }
            // Versions lointaines : deux anneaux seulement et moins de facettes ; rien si le tube est plus fin qu'un pixel.
            int lo = s0 + (rings.Count > 2 && rings[0].at == rings[1].at - e0 && e0 > .002f ? w : 0), hi = s0 + (rings.Count - 1) * w - (rings.Count > 2 && e0 > .002f && rb > e0 * 2 ? w : 0); var far = Of(Kind.Solid);
            for (int l = 0; l < 2; l++)
            {
                if (l == 1 && big < .07f || big < .012f) continue; int n = l == 0 ? Mathf.Max(5, sides / 2) : Mathf.Max(big < .6f ? 4 : 7, sides / 4); if (n > sides) n = sides; var u0 = l == 0 ? far.J : far.K;
                for (int i = 0; i < n; i++) { int g0 = i * sides / n, g1 = (i + 1) * sides / n; u0.Add(lo + g0); u0.Add(lo + g1); u0.Add(hi + g0); u0.Add(hi + g0); u0.Add(lo + g1); u0.Add(hi + g1); }
                if (caps && big > .1f) { for (int i = 1; i + 1 < n; i++) { u0.Add(hi); u0.Add(hi + i * sides / n); u0.Add(hi + (i + 1) * sides / n); } }
            }
            if (!caps) return;
            for (int e = 0; e < 2; e++)
            {
                var q = e == 0 ? rings[0] : rings[^1]; var c = q.c; float r = q.r; var nor = e == 0 ? -ax : ax; if (r < 1e-3f) continue; Vector2 At(Vector3 p) => new Vector2((p - c).Dot(side), (p - c).Dot(up)) / tile; int m = Add(c, nor, u, Vector2.Zero);
                for (int i = 0; i <= sides; i++) { float g = i * Mathf.Pi * 2 / sides; var p = c + (side * Mathf.Cos(g) + up * Mathf.Sin(g)) * r; Add(p, nor, u, At(p)); }
                for (int i = 1; i <= sides; i++) { t.Add(m); t.Add(e == 0 ? m + i + 1 : m + i); t.Add(e == 0 ? m + i : m + i + 1); }
            }
        }
        public void Ball(Vector3 c, Vector3 r, int rgb, int seg = 8, bool lit = false) => Ball(c, r, Art.Uv(rgb, lit), seg);
        public void Ball(Vector3 c, Vector3 r, Ink u, int seg = 8)
        {
            float big = Mathf.Max(r.X, Mathf.Max(r.Y, r.Z)), tile = SurfTable.Size[(int)u.S]; if (Rich && Bevel > 0) seg = Mathf.Max(seg, big < .1f ? 10 : big < .5f ? 16 : big < 2 ? 24 : 36); int rings = seg / 2 + 1, s0 = Of(Kind.Solid).V.Count; var t = Of(Kind.Solid).I;
            for (int y = 0; y <= rings; y++) for (int x = 0; x <= seg; x++)
            {
                float p = Mathf.Pi * y / rings, g = 2 * Mathf.Pi * x / seg; var d = new Vector3(Mathf.Sin(p) * Mathf.Cos(g), Mathf.Cos(p), Mathf.Sin(p) * Mathf.Sin(g));
                Add(c + d * r, new Vector3(d.X / r.X, d.Y / r.Y, d.Z / r.Z).Normalized(), u, new Vector2(-g * r.X, p * r.Y) / tile);
            }
            for (int y = 0; y < rings; y++) for (int x = 0; x < seg; x++) { int a = s0 + y * (seg + 1) + x, b = a + seg + 1; t.Add(a); t.Add(a + 1); t.Add(b); t.Add(a + 1); t.Add(b + 1); t.Add(b); }
            var far = Of(Kind.Solid); for (int l = 0; l < 2; l++)
            {
                if (l == 1 && big < .1f) continue; int n = Mathf.Max(5, seg / (2 + l)), m = Mathf.Max(3, rings / (2 + l)); var o = l == 0 ? far.J : far.K;
                for (int y = 0; y < m; y++) for (int x = 0; x < n; x++) { int r0 = s0 + y * rings / m * (seg + 1), r1 = s0 + (y + 1) * rings / m * (seg + 1), x0 = x * seg / n, x1 = (x + 1) * seg / n; o.Add(r0 + x0); o.Add(r0 + x1); o.Add(r1 + x0); o.Add(r0 + x1); o.Add(r1 + x1); o.Add(r1 + x0); }
            }
        }
        /// <summary>Arbres à poser en instances (un maillage partagé par espèce) ; null : ils sont dessinés dans ce maillage.</summary>
        public List<Sapling> Grove;
        public struct Sapling { public Vector3 P; public byte Kind; public float Size, Turn; }
        /// <summary>Espèces : 0 feuillu, 1 palmier, 2 conifère.</summary>
        public void Plant(Vector3 p, int kind, Rng r) => Grove.Add(new Sapling { P = M * p + O, Kind = (byte)kind, Size = r.Range(.86f, 1.16f), Turn = r.Range(0f, 6.283f) });
        public void Tree(Vector3 p, bool palm, Rng r)
        {
            if (Grove != null) { Plant(p, palm ? 1 : 0, r); return; }
            if (palm)
            {
                float h = r.Range(6f, 9f); var lean = new Vector3(r.Range(-.7f, .7f), 0, r.Range(-.7f, .7f)); var top = p + Vector3.Up * h + lean; if (Rich) { var own = new Rng(r.Range(1, 1 << 20)); for (int i = 0; i < 7; i++) r.Value(); Palm(p, h, lean, own); return; }
                Tube(p, p + Vector3.Up * h * .5f + lean * .3f, .22f, .17f, 0x8A6B4A, 6, false); Tube(p + Vector3.Up * h * .5f + lean * .3f, top, .17f, .12f, 0x8A6B4A, 6, false);
                var u = Art.Uv(0x3F7D3A);
                for (int i = 0; i < 8; i++)
                {
                    float g = i * Mathf.Pi / 4 + r.Value(); var d = new Vector3(Mathf.Cos(g), 0, Mathf.Sin(g)); var s = Vector3.Up.Cross(d) * .35f; Vector3 mid = top + d * 1.4f + Vector3.Up * .35f, tip = top + d * 2.9f - Vector3.Up * .9f;
                    Quad(top - s * .3f, mid - s, mid + s, top + s * .3f, u); Quad(mid - s, tip, tip, mid + s, u);
                    Quad(top + s * .3f, mid + s, mid - s, top - s * .3f, u); Quad(mid + s, tip, tip, mid - s, u);
                }
            }
            else
            {
                float h = r.Range(3f, 4.5f); if (Rich) { bool dark = r.Chance(.5f); Broadleaf(p, h, dark, new Rng(r.Range(1, 1 << 20))); return; } Tube(p, p + Vector3.Up * h, .18f, .13f, 0x6B4E36, 5, false); int c = r.Chance(.5f) ? 0x4C7F3C : 0x5E8F45;
                Ball(p + Vector3.Up * (h + .8f), new Vector3(1.7f, 1.5f, 1.7f), c, 6); Ball(p + new Vector3(.8f, h + .1f, .4f), Vector3.One * 1.1f, c, 6);
            }
        }

        Material Paint(Kind k) => k switch { Kind.Solid => Rich ? Skin ?? Art.Surface : Art.Palette, Kind.Wall => Art.Walls, Kind.Leaf => Art.Leaves, Kind.Shade => Art.Shade, Kind.Land => Art.Land, Kind.Glass => Glaze ?? Art.Glass, _ => Art.Facades[(int)k - 1] };
        const Mesh.ArrayFormat Extra = (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift);
        sealed class Baked { public Kind K; public Godot.Collections.Array A; public Godot.Collections.Dictionary Far; public Mesh.ArrayFormat F; }
        readonly List<Baked>[] cooked = new List<Baked>[Lods]; bool done;
        /// <summary>Prépare les tableaux de sommets. Peut tourner hors du fil principal : aucune ressource du moteur n'est créée ici.</summary>
        public MeshKit Cook()
        {
            if (done) return this; done = true; for (int l = 0; l < Lods; l++) for (int s = 0; s < Kinds; s++)
            {
                var q = subs[l * Kinds + s]; if (q == null || q.I.Count == 0) continue; var v = q.V.ToArray(); var n = q.N.ToArray(); if (Inner) foreach (var t in new[] { q.I, q.J, q.K }) for (int i = 0; i + 2 < t.Count; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]); else for (int i = 0; i < v.Length; i++) { v[i].Z = -v[i].Z; n[i].Z = -n[i].Z; }
                var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = v; a[(int)Mesh.ArrayType.Normal] = n; a[(int)Mesh.ArrayType.TexUV] = q.U.ToArray(); a[(int)Mesh.ArrayType.Index] = q.I.ToArray(); var f = (Mesh.ArrayFormat)0;
                if (Rich) { a[(int)Mesh.ArrayType.Color] = q.C.ToArray(); a[(int)Mesh.ArrayType.Custom0] = q.D.ToArray(); f = Extra; if (q.W.Count == v.Length) a[(int)Mesh.ArrayType.TexUV2] = q.W.ToArray(); }
                if (q.B.Count == v.Length) { var b = new int[v.Length * 4]; var w = new float[v.Length * 4]; for (int i = 0; i < v.Length; i++) { b[i * 4] = q.B[i]; w[i * 4] = 1; } a[(int)Mesh.ArrayType.Bones] = b; a[(int)Mesh.ArrayType.Weights] = w; }
                if (OnLamps != null && Rich && l == 0) OnLamps(Lens(v, q.D, q.I, 5, -1), Lens(v, q.D, q.I, 6, 1));
                Godot.Collections.Dictionary far = null; if (Rich && q.B.Count == 0 && q.J.Count > 0 && q.J.Count < q.I.Count * .85f) { far = new Godot.Collections.Dictionary { [.035f] = q.J.ToArray() }; if (q.K.Count > 0 && q.K.Count < q.J.Count * .9f) far[.13f] = q.K.ToArray(); }
                (cooked[l] ??= new()).Add(new Baked { K = (Kind)s, A = a, Far = far, F = f }); subs[l * Kinds + s] = null;
            }
            return this;
        }
        /// <summary>Reçoit la place du phare et du feu arrière droits, mesurée sur le modèle terminé (rien si le modèle n'en a pas).</summary>
        public Action<Vector3?, Vector3?> OnLamps;
        /// <summary>Centre d'une optique : morceaux de cette famille au bout avant (-1) ou arrière (1), côté droit, à la hauteur où il y en a le plus.</summary>
        static Vector3? Lens(Vector3[] v, List<float> d, List<int> ix, int family, int end)
        {
            var l = new List<(Vector3 c, float a)>(); float tip = 0; for (int i = 0; i + 2 < ix.Count; i += 3) { if ((int)(d[ix[i]] % 64) % 32 != family) continue; Vector3 a = v[ix[i]], b = v[ix[i + 1]], e = v[ix[i + 2]], c = (a + b + e) / 3; if (c.Z * end < .3f || c.X < -.04f) continue; l.Add((c, (b - a).Cross(e - a).Length())); tip = Math.Max(tip, c.Z * end); }
            l.RemoveAll(x => x.c.Z * end < tip - .4f); if (l.Count == 0) return null; l.Sort((a, b) => a.c.Y.CompareTo(b.c.Y)); float all = 0, sum = 0, mid = l[0].c.Y; foreach (var x in l) all += x.a; foreach (var x in l) { sum += x.a; if (sum >= all * .5f) { mid = x.c.Y; break; } }
            var o = Vector3.Zero; float w = 0; foreach (var (c, a) in l) if (Math.Abs(c.Y - mid) < .2f) { o += c * a; w += a; } return w <= 0 ? null : o / w;
        }
        ArrayMesh Bake(int lod)
        {
            Cook(); if (cooked[lod] == null) return null; var m = new ArrayMesh(); foreach (var q in cooked[lod]) { m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, q.A, null, q.Far, q.F); m.SurfaceSetMaterial(m.GetSurfaceCount() - 1, Paint(q.K)); } cooked[lod] = null; return m;
        }
        /// <summary>Maillage permanent et maillage de détail (niveau 1), pour les objets posés en instances.</summary>
        public (ArrayMesh near, ArrayMesh detail) Pair() { var a = Bake(0) ?? new ArrayMesh(); var b = Bake(1); if (!Rich) Art.Flush(); return (a, b); }
        /// <summary>Ajoute tout le contenu d'un autre assembleur, qui reste utilisable.</summary>
        public void Merge(MeshKit o)
        {
            for (int i = 0; i < subs.Length; i++) { var q = o.subs[i]; if (q == null || q.V.Count == 0) continue; var t = subs[i] ??= new Sub(); int n = t.V.Count; t.V.AddRange(q.V); t.N.AddRange(q.N); t.U.AddRange(q.U); t.W.AddRange(q.W); t.C.AddRange(q.C); t.D.AddRange(q.D); foreach (var (a, b) in new[] { (t.I, q.I), (t.J, q.J), (t.K, q.K) }) foreach (int k in b) a.Add(k + n); }
        }
        public ArrayMesh Build() { var m = Bake(0) ?? new ArrayMesh(); if (!Rich) Art.Flush(); return m; }
        static readonly float[] Reach = { 0, 130, 80, 80, 80, 80 };
        public MeshInstance3D Spawn(string name, Node parent, bool shadows = true)
        {
            var cast = shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off; var g = new MeshInstance3D { Name = name, Mesh = Build(), CastShadow = cast }; parent.AddChild(g);
            for (int l = 1; l < Lods; l++) { var m = Bake(l); if (m != null) g.AddChild(new MeshInstance3D { Name = "Detail" + l, Mesh = m, CastShadow = l == 1 ? cast : GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = Reach[l] }); }
            return g;
        }
    }
}
