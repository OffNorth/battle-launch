using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Matériaux partagés. Toutes les couleurs unies vivent dans une seule texture-palette : un seul matériau pour les
    /// habitants, voitures, arbres et décors, donc très peu de changements d'état pour le GPU mobile.
    /// </summary>
    public static class Art
    {
        const int Size = 32;
        static Image albedo, glow; static ImageTexture albedoTex, glowTex;
        static readonly Dictionary<long, Vector2> cells = new(); static int used; static bool dirty;
        public static StandardMaterial3D Palette; public static ShaderMaterial Water; public static readonly StandardMaterial3D[] Facades = new StandardMaterial3D[4];

        public static void Init()
        {
            if (Palette != null) return;
            albedo = Image.CreateEmpty(Size, Size, false, Image.Format.Rgb8); glow = Image.CreateEmpty(Size, Size, false, Image.Format.Rgb8); albedoTex = ImageTexture.CreateFromImage(albedo); glowTex = ImageTexture.CreateFromImage(glow);
            Palette = Mat(albedoTex, glowTex); Palette.TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest; Palette.Roughness = .62f;
            int[] walls = { 0xC9D3D6, 0xD8C7AE, 0x7F95A3, 0xB7674A }; for (int i = 0; i < 4; i++) Facades[i] = Facade(walls[i], i);
            Water = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/water.gdshader") };
        }
        static StandardMaterial3D Mat(Texture2D a, Texture2D e) => new() { AlbedoTexture = a, EmissionEnabled = true, Emission = Colors.White, EmissionTexture = e, EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Multiply, MetallicSpecular = .2f };
        public static Color Rgb(int c) => Color.Color8((byte)(c >> 16), (byte)(c >> 8), (byte)c);

        /// <summary>Coordonnée de la couleur dans la palette ; `lit` = la couleur brille la nuit.</summary>
        public static Vector2 Uv(int rgb, bool lit = false)
        {
            long key = (uint)rgb | (lit ? 1L << 32 : 0L); if (cells.TryGetValue(key, out var uv)) return uv;
            int i = Mathf.Min(used++, Size * Size - 1), x = i % Size, y = i / Size; albedo.SetPixel(x, y, Rgb(rgb)); glow.SetPixel(x, y, lit ? Rgb(rgb) : Colors.Black); dirty = true;
            return cells[key] = new Vector2((x + .5f) / Size, (y + .5f) / Size);
        }
        public static void Flush() { if (!dirty) return; dirty = false; albedoTex.Update(albedo); glowTex.Update(glow); }
        public static void SetNight(float n) { Palette.EmissionEnergyMultiplier = Mathf.Lerp(.35f, 2.6f, n); foreach (var f in Facades) f.EmissionEnergyMultiplier = n * 1.5f; }
        public static void SetWet(float w) { Palette.Roughness = .62f - .3f * w; foreach (var f in Facades) f.Roughness = .5f - .25f * w; }

        /// <summary>Façade répétée : 4 x 4 fenêtres, une tuile = 14 m. Certaines s'allument la nuit.</summary>
        static StandardMaterial3D Facade(int wall, int seed)
        {
            const int S = 128, C = 32; var pa = new byte[S * S * 3]; var pe = new byte[S * S * 3]; var r = new Rng(seed + 40); Color w = Rgb(wall), lamp = Rgb(0xFFD28C);
            for (int cy = 0; cy < 4; cy++) for (int cx = 0; cx < 4; cx++)
            {
                bool on = r.Chance(.42f); var pane = Rgb(0x223642).Lerp(Rgb(0x4E7383), r.Value());
                for (int y = 0; y < C; y++) for (int x = 0; x < C; x++)
                {
                    bool win = (seed == 2 ? x > 1 && y > 4 : x > 6 && x < 26 && y > 7 && y < 26) && x != 16; int p = ((cy * C + y) * S + cx * C + x) * 3; var c = win ? pane : w * (.94f + .06f * r.Value()); var e = win && on ? lamp : Colors.Black;
                    pa[p] = (byte)c.R8; pa[p + 1] = (byte)c.G8; pa[p + 2] = (byte)c.B8; pe[p] = (byte)e.R8; pe[p + 1] = (byte)e.G8; pe[p + 2] = (byte)e.B8;
                }
            }
            ImageTexture T(byte[] d) { var i = Image.CreateFromData(S, S, false, Image.Format.Rgb8, d); i.GenerateMipmaps(); return ImageTexture.CreateFromImage(i); }
            var m = Mat(T(pa), T(pe)); m.Roughness = .5f; m.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic; return m;
        }
    }

    /// <summary>
    /// Assemble des formes simples en un seul maillage. Surface 0 = palette, 1 à 4 = façades.
    /// On dessine en « z = avant / nord » ; Build() retourne z, car dans Godot l'avant est -z.
    /// </summary>
    public sealed class MeshKit
    {
        sealed class Sub { public readonly List<Vector3> V = new(), N = new(); public readonly List<Vector2> U = new(); public readonly List<int> I = new(), B = new(); }
        readonly Sub[] subs = { new(), new(), new(), new(), new() }; public int Bone = -1; public Basis M = Basis.Identity;

        int Add(Vector3 p, Vector3 nor, Vector2 u, int sub = 0) { var s = subs[sub]; s.V.Add(M * p); s.N.Add((M * nor).Normalized()); s.U.Add(u); if (Bone >= 0) s.B.Add(Bone); return s.V.Count - 1; }
        /// <summary>Quadrilatère, coins dans le sens horaire vu de face.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 u) => Quad(a, b, c, d, u, u, u, u, 0);
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, int sub)
        {
            var nor = (b - a).Cross(c - a); if (nor.LengthSquared() < 1e-10f) nor = (c - a).Cross(d - a); nor = nor.Normalized();
            int i = Add(a, nor, ua, sub); Add(b, nor, ub, sub); Add(c, nor, uc, sub); Add(d, nor, ud, sub); var t = subs[sub].I; t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }
        /// <summary>Rectangle horizontal tourné vers le haut.</summary>
        public void Flat(float x0, float z0, float x1, float z1, float y, int rgb, bool lit = false) =>
            Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), Art.Uv(rgb, lit));

        public void Box(Vector3 c, Vector3 s, int rgb, bool lit = false) => Loft(c - Vector3.Up * s.Y * .5f, new Vector2(s.X, s.Z), new Vector2(s.X, s.Z), s.Y, Vector2.Zero, rgb, lit);
        /// <summary>Tronc de pyramide : base et sommet de tailles différentes, sommet décalé.</summary>
        public void Loft(Vector3 b, Vector2 bottom, Vector2 top, float h, Vector2 shift, int rgb, bool lit = false)
        {
            var u = Art.Uv(rgb, lit); bottom *= .5f; top *= .5f; var t = b + new Vector3(shift.X, h, shift.Y);
            Vector3 a0 = b + new Vector3(-bottom.X, 0, -bottom.Y), a1 = b + new Vector3(bottom.X, 0, -bottom.Y), a2 = b + new Vector3(bottom.X, 0, bottom.Y), a3 = b + new Vector3(-bottom.X, 0, bottom.Y);
            Vector3 t0 = t + new Vector3(-top.X, 0, -top.Y), t1 = t + new Vector3(top.X, 0, -top.Y), t2 = t + new Vector3(top.X, 0, top.Y), t3 = t + new Vector3(-top.X, 0, top.Y);
            Quad(a0, t0, t1, a1, u); Quad(a1, t1, t2, a2, u); Quad(a2, t2, t3, a3, u); Quad(a3, t3, t0, a0, u); Quad(t0, t3, t2, t1, u); Quad(a0, a1, a2, a3, u);
        }
        /// <summary>Quatre murs avec fenêtres et un toit uni.</summary>
        public void Building(Vector3 c, float w, float d, float h, int style, int roof)
        {
            const float T = 14f; int s = 1 + style % 4; float x = w * .5f, z = d * .5f, y0 = c.Y, y1 = c.Y + h;
            void Wall(Vector3 a, Vector3 b, float len) => Quad(a, a + Vector3.Up * h, b + Vector3.Up * h, b, Vector2.Zero, new Vector2(0, h / T), new Vector2(len / T, h / T), new Vector2(len / T, 0), s);
            Wall(new Vector3(c.X - x, y0, c.Z - z), new Vector3(c.X + x, y0, c.Z - z), w); Wall(new Vector3(c.X + x, y0, c.Z - z), new Vector3(c.X + x, y0, c.Z + z), d);
            Wall(new Vector3(c.X + x, y0, c.Z + z), new Vector3(c.X - x, y0, c.Z + z), w); Wall(new Vector3(c.X - x, y0, c.Z + z), new Vector3(c.X - x, y0, c.Z - z), d);
            Flat(c.X - x, c.Z - z, c.X + x, c.Z + z, y1, roof);
        }
        public void Tube(Vector3 a, Vector3 b, float ra, float rb, int rgb, int sides = 7, bool caps = true, bool lit = false)
        {
            var u = Art.Uv(rgb, lit); var ax = (b - a).Normalized(); var side = ax.Cross(Mathf.Abs(ax.Y) > .9f ? Vector3.Right : Vector3.Up).Normalized(); var up = ax.Cross(side); var t = subs[0].I;
            int s0 = subs[0].V.Count;
            for (int i = 0; i <= sides; i++) { float g = i * Mathf.Pi * 2 / sides; var d = side * Mathf.Cos(g) + up * Mathf.Sin(g); Add(a + d * ra, d, u); Add(b + d * rb, d, u); }
            for (int i = 0; i < sides; i++) { int k = s0 + i * 2; t.Add(k); t.Add(k + 2); t.Add(k + 1); t.Add(k + 1); t.Add(k + 2); t.Add(k + 3); }
            if (!caps) return;
            for (int e = 0; e < 2; e++)
            {
                var c = e == 0 ? a : b; float r = e == 0 ? ra : rb; var nor = e == 0 ? -ax : ax; int m = Add(c, nor, u);
                for (int i = 0; i <= sides; i++) { float g = i * Mathf.Pi * 2 / sides; Add(c + (side * Mathf.Cos(g) + up * Mathf.Sin(g)) * r, nor, u); }
                for (int i = 1; i <= sides; i++) { t.Add(m); t.Add(e == 0 ? m + i + 1 : m + i); t.Add(e == 0 ? m + i : m + i + 1); }
            }
        }
        public void Ball(Vector3 c, Vector3 r, int rgb, int seg = 8, bool lit = false)
        {
            var u = Art.Uv(rgb, lit); int rings = seg / 2 + 1, s0 = subs[0].V.Count; var t = subs[0].I;
            for (int y = 0; y <= rings; y++) for (int x = 0; x <= seg; x++)
            {
                float p = Mathf.Pi * y / rings, g = 2 * Mathf.Pi * x / seg; var d = new Vector3(Mathf.Sin(p) * Mathf.Cos(g), Mathf.Cos(p), Mathf.Sin(p) * Mathf.Sin(g));
                Add(c + d * r, new Vector3(d.X / r.X, d.Y / r.Y, d.Z / r.Z).Normalized(), u);
            }
            for (int y = 0; y < rings; y++) for (int x = 0; x < seg; x++) { int a = s0 + y * (seg + 1) + x, b = a + seg + 1; t.Add(a); t.Add(a + 1); t.Add(b); t.Add(a + 1); t.Add(b + 1); t.Add(b); }
        }
        public void Tree(Vector3 p, bool palm, Rng r)
        {
            if (palm)
            {
                float h = r.Range(6f, 9f); var lean = new Vector3(r.Range(-.7f, .7f), 0, r.Range(-.7f, .7f)); var top = p + Vector3.Up * h + lean;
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
                float h = r.Range(3f, 4.5f); Tube(p, p + Vector3.Up * h, .18f, .13f, 0x6B4E36, 5, false); int c = r.Chance(.5f) ? 0x4C7F3C : 0x5E8F45;
                Ball(p + Vector3.Up * (h + .8f), new Vector3(1.7f, 1.5f, 1.7f), c, 6); Ball(p + new Vector3(.8f, h + .1f, .4f), Vector3.One * 1.1f, c, 6);
            }
        }

        public ArrayMesh Build()
        {
            var m = new ArrayMesh();
            for (int s = 0; s < 5; s++)
            {
                var q = subs[s]; if (q.I.Count == 0) continue; var v = q.V.ToArray(); var n = q.N.ToArray(); for (int i = 0; i < v.Length; i++) { v[i].Z = -v[i].Z; n[i].Z = -n[i].Z; }
                var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = v; a[(int)Mesh.ArrayType.Normal] = n; a[(int)Mesh.ArrayType.TexUV] = q.U.ToArray(); a[(int)Mesh.ArrayType.Index] = q.I.ToArray();
                if (q.B.Count == v.Length) { var b = new int[v.Length * 4]; var w = new float[v.Length * 4]; for (int i = 0; i < v.Length; i++) { b[i * 4] = q.B[i]; w[i * 4] = 1; } a[(int)Mesh.ArrayType.Bones] = b; a[(int)Mesh.ArrayType.Weights] = w; }
                m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); m.SurfaceSetMaterial(m.GetSurfaceCount() - 1, s == 0 ? Art.Palette : Art.Facades[s - 1]);
            }
            Art.Flush(); return m;
        }
        public MeshInstance3D Spawn(string name, Node parent, bool shadows = true)
        {
            var g = new MeshInstance3D { Name = name, Mesh = Build(), CastShadow = shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off }; parent.AddChild(g); return g;
        }
    }

    /// <summary>Repères : le jeu raisonne en (x est, z nord), Godot en (x, y, -z).</summary>
    public static class U
    {
        public const uint World = 1, Vehicles = 2, PlayerBit = 4;
        public static Vector3 V(P2 p, float y = 0) => new(p.X, y, -p.Z);
        public static P2 P(Vector3 v) => new(v.X, -v.Z);
        /// <summary>Cap en degrés, sens horaire depuis le nord.</summary>
        public static float Yaw(P2 d) => Mathf.RadToDeg(Mathf.Atan2(d.X, d.Z));
        public static float Yaw(Basis b) => Yaw(P(-b.Z));
        public static Basis Eul(float x, float y = 0, float z = 0) => Basis.FromEuler(new Vector3(-Mathf.DegToRad(x), -Mathf.DegToRad(y), Mathf.DegToRad(z)));
        public static float Exp(float k, float dt) => 1 - Mathf.Exp(-k * dt);
        public static float Delta(float a, float b) => Mathf.PosMod(b - a + 180, 360) - 180;
        public static float LerpAngle(float a, float b, float t) => a + Delta(a, b) * Mathf.Clamp(t, 0, 1);
        public static bool OnDock(P2 p) { if (p.X < City.EastEdge + 65 || p.X > City.EastEdge + 105) return false; foreach (float z in Docks) if (Mathf.Abs(p.Z - z) < 2) return true; return false; }
        static readonly float[] Docks = { 55, 80, 815 };
        public static float GroundY(P2 p) => p.X > -5 && p.X < City.EastEdge + 5 && p.Z > -5 && p.Z < City.BlocksZ * City.Pitch + 5 ? (City.IsRiver(p) ? City.GroundHeight(p) : OnPlate(p) ? World3D.Plate : 0) : OnDock(p) ? .225f : City.GroundHeight(p);
        /// <summary>Places assises d'un parc : quatre bancs de deux places autour du centre.</summary>
        public static P2 BenchSeat(Lot l, int k) { float a = k % 4 * Mathf.Pi / 2, s = k / 4 % 2 == 0 ? -.4f : .4f; var d = new P2(Mathf.Cos(a), Mathf.Sin(a)); return l.Center + d * 6.3f + new P2(-d.Z, d.X) * s; }
        public static P2 Towel(Lot l, int k) => l.Center + new P2((k % 3 - 1) * 7.5f, (k / 3 % 6 - 2.5f) * 8.5f);
        static bool OnPlate(P2 p) { float x = Mathf.PosMod(p.X, City.Pitch), z = Mathf.PosMod(p.Z, City.Pitch); return x > 5 && x < 95 && z > 5 && z < 95; }
        public static bool Ray(Node3D n, Vector3 a, Vector3 b, uint mask, out Vector3 hit) { var r = n.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(a, b, mask)); if (r.Count == 0) { hit = b; return false; } hit = (Vector3)r["position"]; return true; }
    }
}
