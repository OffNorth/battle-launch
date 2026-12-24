using System.Collections.Generic;
using MarlowBay.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace MarlowBay
{
    /// <summary>
    /// Matériaux partagés. Toutes les couleurs unies vivent dans une seule texture-palette : un seul matériau pour les
    /// habitants, voitures, arbres et décors, donc très peu de changements d'état pour le GPU mobile.
    /// </summary>
    public static class Art
    {
        const int Size = 32;
        static Texture2D albedo, glow;
        static readonly Dictionary<long, Vector2> cells = new Dictionary<long, Vector2>();
        static int used; static bool dirty;
        public static Material Palette, Water, Sky;
        public static readonly Material[] Facades = new Material[4];
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor"), Smooth = Shader.PropertyToID("_Smoothness"), BaseMap = Shader.PropertyToID("_BaseMap");

        public static void Init()
        {
            if (Palette != null) return; // nouvelle partie : les maillages en cache utilisent déjà cette palette
            cells.Clear(); used = 0;
            var lit = Resources.Load<Material>("Mat/Lit"); var water = Resources.Load<Material>("Mat/Water"); var sky = Resources.Load<Material>("Mat/Sky");
            if (lit == null || water == null || sky == null) throw new System.InvalidOperationException("Matériaux absents : lancer le menu Marlow Bay > Setup project.");
            albedo = Tex(Size, true); glow = Tex(Size, true);
            glow.SetPixels32(new Color32[Size * Size]);
            Palette = new Material(lit) { name = "Palette" };
            Palette.SetTexture(BaseMap, albedo); Palette.SetTexture("_EmissionMap", glow); Palette.EnableKeyword("_EMISSION"); Palette.SetFloat(Smooth, 0.35f);
            int[] walls = { 0xC9D3D6, 0xD8C7AE, 0x7F95A3, 0xB7674A };
            for (int i = 0; i < 4; i++) Facades[i] = Facade(lit, walls[i], i);
            Water = new Material(water); Water.SetTexture("_BumpMap", Ripples()); Water.EnableKeyword("_NORMALMAP"); Water.SetTextureScale(BaseMap, new Vector2(260, 260));
            Sky = new Material(sky);
            SetNight(0);
        }

        static Texture2D Tex(int s, bool point) => new Texture2D(s, s, TextureFormat.RGBA32, !point) { filterMode = point ? FilterMode.Point : FilterMode.Trilinear, wrapMode = point ? TextureWrapMode.Clamp : TextureWrapMode.Repeat, anisoLevel = point ? 1 : 4 };
        public static Color32 Rgb(int c) => new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);

        /// <summary>Coordonnée de la couleur dans la palette ; `lit` = la couleur brille la nuit.</summary>
        public static Vector2 Uv(int rgb, bool lit = false)
        {
            long key = (uint)rgb | (lit ? 1L << 32 : 0L);
            if (cells.TryGetValue(key, out var uv)) return uv;
            int i = Mathf.Min(used++, Size * Size - 1), x = i % Size, y = i / Size;
            albedo.SetPixel(x, y, Rgb(rgb)); glow.SetPixel(x, y, lit ? (Color)Rgb(rgb) : Color.black); dirty = true;
            return cells[key] = new Vector2((x + 0.5f) / Size, (y + 0.5f) / Size);
        }
        /// <summary>À appeler une fois par image : envoie les nouvelles couleurs au GPU.</summary>
        public static void Flush() { if (!dirty) return; dirty = false; albedo.Apply(false); glow.Apply(false); }

        public static void SetNight(float n)
        {
            Palette.SetColor(EmissionColor, Color.white * Mathf.Lerp(0.6f, 2.6f, n));
            foreach (var f in Facades) f.SetColor(EmissionColor, new Color(1f, 0.82f, 0.55f) * (n * 1.7f));
        }
        public static void SetWet(float w) { foreach (var f in Facades) f.SetFloat(Smooth, 0.45f + 0.3f * w); Palette.SetFloat(Smooth, 0.3f + 0.4f * w); }

        /// <summary>Façade répétée : 4 × 4 fenêtres, une tuile = 14 m. Certaines s'allument la nuit.</summary>
        static Material Facade(Material lit, int wall, int seed)
        {
            const int S = 128, C = 32; var a = Tex(S, false); var e = Tex(S, false); var r = new Rng(seed + 40);
            var pa = new Color32[S * S]; var pe = new Color32[S * S];
            for (int cy = 0; cy < 4; cy++) for (int cx = 0; cx < 4; cx++)
            {
                bool on = r.Chance(0.42f); var pane = Color32.Lerp(Rgb(0x223642), Rgb(0x4E7383), r.Value());
                for (int y = 0; y < C; y++) for (int x = 0; x < C; x++)
                {
                    bool win = seed == 2 ? x > 1 && y > 4 : x > 6 && x < 26 && y > 7 && y < 26, mull = x == 16;
                    int p = (cy * C + y) * S + cx * C + x; float shade = 0.94f + 0.06f * r.Value(); var w = Rgb(wall);
                    pa[p] = win && !mull ? pane : new Color32((byte)(w.r * shade), (byte)(w.g * shade), (byte)(w.b * shade), 255);
                    pe[p] = win && !mull && on ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 255);
                }
            }
            a.SetPixels32(pa); a.Apply(true, true); e.SetPixels32(pe); e.Apply(true, true);
            var m = new Material(lit) { name = "Facade" + seed }; m.SetTexture(BaseMap, a); m.SetTexture("_EmissionMap", e); m.EnableKeyword("_EMISSION"); return m;
        }

        static Texture2D Ripples()
        {
            const int S = 128; var t = new Texture2D(S, S, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat }; var px = new Color[S * S];
            float H(int x, int y)
            {
                float u = x * Mathf.PI * 2 / S, v = y * Mathf.PI * 2 / S;
                return Mathf.Sin(u * 3 + Mathf.Sin(v * 2)) + 0.6f * Mathf.Sin(v * 5 + u * 2) + 0.4f * Mathf.Sin(u * 9 - v * 7) + 0.25f * Mathf.Sin(v * 13 + u * 11);
            }
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
            {
                var n = new Vector3(H(x - 1, y) - H(x + 1, y), H(x, y - 1) - H(x, y + 1), 5f).normalized;
                px[y * S + x] = new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f, 1);
            }
            t.SetPixels(px); t.Apply(true, true); return t;
        }
    }

    /// <summary>Assemble des formes simples en un seul maillage. Sous-maillage 0 = palette, 1 à 4 = façades.</summary>
    public sealed class MeshKit
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int>[] tris = { new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>() };
        readonly List<BoneWeight> bones = new List<BoneWeight>();
        public int Bone = -1; public Matrix4x4 M = Matrix4x4.identity;

        int Add(Vector3 p, Vector3 nor, Vector2 u)
        {
            v.Add(M.MultiplyPoint3x4(p)); n.Add(M.MultiplyVector(nor).normalized); uv.Add(u);
            if (Bone >= 0) bones.Add(new BoneWeight { boneIndex0 = Bone, weight0 = 1 });
            return v.Count - 1;
        }
        /// <summary>Quadrilatère, coins dans le sens horaire vu de face.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 u) => Quad(a, b, c, d, u, u, u, u, 0);
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, int sub)
        {
            var nor = Vector3.Cross(b - a, c - a); if (nor.sqrMagnitude < 1e-10f) nor = Vector3.Cross(c - a, d - a); nor.Normalize();
            int i = Add(a, nor, ua); Add(b, nor, ub); Add(c, nor, uc); Add(d, nor, ud);
            var t = tris[sub]; t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }
        /// <summary>Rectangle horizontal tourné vers le haut.</summary>
        public void Flat(float x0, float z0, float x1, float z1, float y, int rgb, bool lit = false) =>
            Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), Art.Uv(rgb, lit));

        public void Box(Vector3 c, Vector3 s, int rgb, bool lit = false) => Loft(c - Vector3.up * s.y * .5f, new Vector2(s.x, s.z), new Vector2(s.x, s.z), s.y, Vector2.zero, rgb, lit);
        /// <summary>Tronc de pyramide : base et sommet de tailles différentes, sommet décalé.</summary>
        public void Loft(Vector3 b, Vector2 bottom, Vector2 top, float h, Vector2 shift, int rgb, bool lit = false)
        {
            var u = Art.Uv(rgb, lit); bottom *= .5f; top *= .5f; var t = b + new Vector3(shift.x, h, shift.y);
            Vector3 a0 = b + new Vector3(-bottom.x, 0, -bottom.y), a1 = b + new Vector3(bottom.x, 0, -bottom.y), a2 = b + new Vector3(bottom.x, 0, bottom.y), a3 = b + new Vector3(-bottom.x, 0, bottom.y);
            Vector3 t0 = t + new Vector3(-top.x, 0, -top.y), t1 = t + new Vector3(top.x, 0, -top.y), t2 = t + new Vector3(top.x, 0, top.y), t3 = t + new Vector3(-top.x, 0, top.y);
            Quad(a0, t0, t1, a1, u); Quad(a1, t1, t2, a2, u); Quad(a2, t2, t3, a3, u); Quad(a3, t3, t0, a0, u); Quad(t0, t3, t2, t1, u); Quad(a0, a1, a2, a3, u);
        }
        /// <summary>Quatre murs avec fenêtres et un toit uni.</summary>
        public void Building(Vector3 c, float w, float d, float h, int style, int roof)
        {
            const float T = 14f; int s = 1 + style % 4; float x = w * .5f, z = d * .5f, y0 = c.y, y1 = c.y + h;
            void Wall(Vector3 a, Vector3 b, float len) => Quad(a, a + Vector3.up * h, b + Vector3.up * h, b, Vector2.zero, new Vector2(0, h / T), new Vector2(len / T, h / T), new Vector2(len / T, 0), s);
            Wall(new Vector3(c.x - x, y0, c.z - z), new Vector3(c.x + x, y0, c.z - z), w); Wall(new Vector3(c.x + x, y0, c.z - z), new Vector3(c.x + x, y0, c.z + z), d);
            Wall(new Vector3(c.x + x, y0, c.z + z), new Vector3(c.x - x, y0, c.z + z), w); Wall(new Vector3(c.x - x, y0, c.z + z), new Vector3(c.x - x, y0, c.z - z), d);
            Flat(c.x - x, c.z - z, c.x + x, c.z + z, y1, roof);
        }
        public void Tube(Vector3 a, Vector3 b, float ra, float rb, int rgb, int sides = 7, bool caps = true, bool lit = false)
        {
            var u = Art.Uv(rgb, lit); var ax = (b - a).normalized; var side = Vector3.Cross(ax, Mathf.Abs(ax.y) > .9f ? Vector3.right : Vector3.up).normalized; var up = Vector3.Cross(ax, side); var t = tris[0];
            int s0 = v.Count;
            for (int i = 0; i <= sides; i++) { float g = i * Mathf.PI * 2 / sides; var d = side * Mathf.Cos(g) + up * Mathf.Sin(g); Add(a + d * ra, d, u); Add(b + d * rb, d, u); }
            for (int i = 0; i < sides; i++) { int k = s0 + i * 2; t.Add(k); t.Add(k + 2); t.Add(k + 1); t.Add(k + 1); t.Add(k + 2); t.Add(k + 3); }
            if (!caps) return;
            for (int e = 0; e < 2; e++)
            {
                var c = e == 0 ? a : b; float r = e == 0 ? ra : rb; var nor = e == 0 ? -ax : ax; int m = Add(c, nor, u);
                for (int i = 0; i <= sides; i++) { float g = i * Mathf.PI * 2 / sides; Add(c + (side * Mathf.Cos(g) + up * Mathf.Sin(g)) * r, nor, u); }
                for (int i = 1; i <= sides; i++) { t.Add(m); t.Add(e == 0 ? m + i + 1 : m + i); t.Add(e == 0 ? m + i : m + i + 1); }
            }
        }
        public void Ball(Vector3 c, Vector3 r, int rgb, int seg = 8, bool lit = false)
        {
            var u = Art.Uv(rgb, lit); int rings = seg / 2 + 1, s0 = v.Count; var t = tris[0];
            for (int y = 0; y <= rings; y++) for (int x = 0; x <= seg; x++)
            {
                float p = Mathf.PI * y / rings, g = 2 * Mathf.PI * x / seg; var d = new Vector3(Mathf.Sin(p) * Mathf.Cos(g), Mathf.Cos(p), Mathf.Sin(p) * Mathf.Sin(g));
                Add(c + Vector3.Scale(d, r), new Vector3(d.x / r.x, d.y / r.y, d.z / r.z).normalized, u);
            }
            for (int y = 0; y < rings; y++) for (int x = 0; x < seg; x++) { int a = s0 + y * (seg + 1) + x, b = a + seg + 1; t.Add(a); t.Add(a + 1); t.Add(b); t.Add(a + 1); t.Add(b + 1); t.Add(b); }
        }
        public void Tree(Vector3 p, bool palm, Rng r)
        {
            if (palm)
            {
                float h = r.Range(6f, 9f); var lean = new Vector3(r.Range(-.7f, .7f), 0, r.Range(-.7f, .7f)); var top = p + Vector3.up * h + lean;
                Tube(p, p + Vector3.up * h * .5f + lean * .3f, .22f, .17f, 0x8A6B4A, 6, false); Tube(p + Vector3.up * h * .5f + lean * .3f, top, .17f, .12f, 0x8A6B4A, 6, false);
                var u = Art.Uv(0x3F7D3A);
                for (int i = 0; i < 8; i++)
                {
                    float g = i * Mathf.PI / 4 + r.Value(); var d = new Vector3(Mathf.Cos(g), 0, Mathf.Sin(g)); var s = Vector3.Cross(Vector3.up, d) * .35f; Vector3 mid = top + d * 1.4f + Vector3.up * .35f, tip = top + d * 2.9f - Vector3.up * .9f;
                    Quad(top - s * .3f, mid - s, mid + s, top + s * .3f, u); Quad(mid - s, tip, tip, mid + s, u);
                    Quad(top + s * .3f, mid + s, mid - s, top - s * .3f, u); Quad(mid + s, tip, tip, mid - s, u);
                }
            }
            else
            {
                float h = r.Range(3f, 4.5f); Tube(p, p + Vector3.up * h, .18f, .13f, 0x6B4E36, 5, false); int c = r.Chance(.5f) ? 0x4C7F3C : 0x5E8F45;
                Ball(p + Vector3.up * (h + .8f), new Vector3(1.7f, 1.5f, 1.7f), c, 6); Ball(p + new Vector3(.8f, h + .1f, .4f), Vector3.one * 1.1f, c, 6);
            }
        }

        public Mesh Build(string name, out Material[] mats, bool readable = false)
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv);
            if (bones.Count == v.Count && bones.Count > 0) m.boneWeights = bones.ToArray();
            var ml = new List<Material>(); var used = new List<List<int>>();
            for (int i = 0; i < 5; i++) if (tris[i].Count > 0) { used.Add(tris[i]); ml.Add(i == 0 ? Art.Palette : Art.Facades[i - 1]); }
            m.subMeshCount = used.Count; for (int i = 0; i < used.Count; i++) m.SetTriangles(used[i], i);
            m.RecalculateBounds(); mats = ml.ToArray(); Art.Flush();
            if (!readable && bones.Count == 0) m.UploadMeshData(true);
            return m;
        }
        public GameObject Spawn(string name, Transform parent, bool shadows = true, bool readable = false)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.AddComponent<MeshFilter>().sharedMesh = Build(name, out var mats, readable);
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = mats; r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off; return g;
        }
    }

    public static class U
    {
        public const int World = 8, Vehicles = 9, People = 10, PlayerLayer = 11;
        public const int WorldMask = 1 << World, SolidMask = 1 << World | 1 << Vehicles;
        public static Vector3 V(P2 p, float y = 0) => new Vector3(p.X, y, p.Z);
        public static P2 P(Vector3 v) => new P2(v.x, v.z);
        public static Vector3 Vel(Rigidbody b)
        {
#if UNITY_6000_0_OR_NEWER
            return b.linearVelocity;
#else
            return b.velocity;
#endif
        }
        public static void SetVel(Rigidbody b, Vector3 v)
        {
#if UNITY_6000_0_OR_NEWER
            b.linearVelocity = v;
#else
            b.velocity = v;
#endif
        }
        public static float GroundY(P2 p) => p.X > -5 && p.X < City.EastEdge + 5 && p.Z > -5 && p.Z < City.BlocksZ * City.Pitch + 5 ? (OnPlate(p) ? World3D.Plate : 0) : City.GroundHeight(p);
        static bool OnPlate(P2 p) { float x = Mathf.Repeat(p.X, City.Pitch), z = Mathf.Repeat(p.Z, City.Pitch); return x > 5 && x < 95 && z > 5 && z < 95; }
    }
}
