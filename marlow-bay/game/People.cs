using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;

namespace MarlowBay
{
    /// <summary>Apparence complète d'une personne réaliste : ce qu'elle porte et ses couleurs (0xRRGGBB).</summary>
    public readonly record struct Look(bool Woman, string Body, string Head, string Hair, string Hat, string Eyes, string Back, string Mask, int Skin, int SkinTone, int HairTint, int Top, int Legs, int Shoes, int HatTint, int BagTint, int Iris, int Beard, int Deco)
    {
        /// <summary>Personnage invité : un modèle complet (tête comprise), avec ses propres images.</summary>
        public bool Guest => Head == null;
    }

    /// <summary>
    /// Habitants réalistes : corps, têtes, vêtements, coiffures et accessoires (assets/people.bin) et mouvements (assets/motion.bin),
    /// fabriqués par tools/assets/people.py et motion.py. Une personne est assemblée en un seul maillage, donc un seul appel de dessin.
    /// </summary>
    public static class People
    {
        public const int Bones = 23, Hips = 0, Chest = 2, Neck = 3, Head = 4, ArmL = 6, HandL = 8, ArmR = 10, HandR = 12, Lids = 21, Jaw = 22;
        public static readonly int[] Up = { -1, 0, 1, 2, 3, 2, 5, 6, 7, 2, 9, 10, 11, 0, 13, 14, 15, 0, 17, 18, 19, 4, 4 };
        enum Zone { Skin, Top, Legs, Own, Shoes, Eye, Hair, Hat, Bag, Dark, Badge }

        /// <summary>Élément du catalogue, décodé à la première utilisation.</summary>
        sealed class Part
        {
            public int N, At; public Vector3 Lo, Hi; public (float Err, int At, int N)[] Lods; public Vector3[] P, Nr; public Vector2[] Uv; public byte[] Layer, Zone, Bone, Weight, Ao, Sway;
            public void Decode(byte[] d)
            {
                if (P != null) return; var s = d.AsSpan(At); int n = N; P = new Vector3[n]; Nr = new Vector3[n]; Uv = new Vector2[n]; var size = (Hi - Lo) / 65535f; var p = MemoryMarshal.Cast<byte, ushort>(s[..(n * 6)]); s = s[(n * 6)..]; var q = MemoryMarshal.Cast<byte, sbyte>(s[..(n * 3)]); s = s[(n * 3)..]; var u = MemoryMarshal.Cast<byte, ushort>(s[..(n * 4)]); s = s[(n * 4)..];
                for (int i = 0; i < n; i++) { P[i] = Lo + new Vector3(p[i * 3], p[i * 3 + 1], p[i * 3 + 2]) * size; Nr[i] = new Vector3(q[i * 3], q[i * 3 + 1], q[i * 3 + 2]).Normalized(); Uv[i] = new Vector2(u[i * 2], u[i * 2 + 1]) / 65535f; }
                Layer = s[..n].ToArray(); s = s[n..]; Zone = s[..n].ToArray(); s = s[n..]; Bone = s[..(n * 4)].ToArray(); s = s[(n * 4)..]; Weight = s[..(n * 4)].ToArray(); s = s[(n * 4)..]; Ao = s[..n].ToArray(); s = s[n..]; Sway = s[..n].ToArray();
            }
        }
        /// <summary>Mouvement : décalage du bassin et rotation locale de 21 os, image par image.</summary>
        public sealed class Clip
        {
            public string Name; public float Fps, Speed, Length; public bool Loop; public int N; public Vector3[] Hip; public Quaternion[] Q;
            public void Sample(float t, Quaternion[] q, out Vector3 hip, int from = 0, int to = 21)
            {
                float f = t * Fps; int a, b; if (Loop) { f = Mathf.PosMod(f, N); a = Mathf.Min((int)f, N - 1); b = (a + 1) % N; } else { f = Mathf.Clamp(f, 0, N - 1); a = (int)f; b = Mathf.Min(a + 1, N - 1); }
                float k = f - a, j = 1 - k; int x = a * 21, y = b * 21; hip = Hip[a] * j + Hip[b] * k; for (int i = from; i < to; i++) { var m = Q[x + i]; var n = Q[y + i]; float s = m.X * n.X + m.Y * n.Y + m.Z * n.Z + m.W * n.W < 0 ? -k : k; q[i] = new Quaternion(m.X * j + n.X * s, m.Y * j + n.Y * s, m.Z * j + n.Z * s, m.W * j + n.W * s).Normalized(); }
            }
        }
        /// <summary>Squelette au repos : homme ou femme.</summary>
        public sealed class Frame { public readonly Vector3[] Joint = new Vector3[Bones], Local = new Vector3[Bones]; public Vector3 Lid, Eye; public Skin Skin; }

        /// <summary>Squelette aux proportions réglées : écart des épaules et longueur des jambes. La peau suit, liée au modèle d'origine.</summary>
        public static Frame Shape(bool woman, float shoulders, float legs)
        {
            Load(); var o = woman ? Woman : Man; var f = new Frame { Lid = o.Lid, Eye = o.Eye, Skin = o.Skin }; Array.Copy(o.Local, f.Local, Bones); f.Local[ArmL].X *= shoulders; f.Local[ArmR].X *= shoulders; foreach (int leg in new[] { 13, 17 }) { f.Local[0].Y += (legs - 1) * -(o.Local[leg + 1].Y + o.Local[leg + 2].Y) * .5f; f.Local[leg + 1] *= legs; f.Local[leg + 2] *= legs; } for (int i = 0; i < Bones; i++) f.Joint[i] = f.Local[i] + (Up[i] < 0 ? Vector3.Zero : f.Joint[Up[i]]); return f;
        }

        static byte[] data; static readonly Dictionary<string, Part> parts = new(); static readonly Dictionary<string, Clip> clips = new(); static readonly Vector3[] tones = new Vector3[18]; public static readonly Frame Man = new(), Woman = new(); static ShaderMaterial full, lite; static readonly Dictionary<Look, (ArrayMesh, ArrayMesh)> cache = new();
        static float F(ReadOnlySpan<byte> s, ref int o) { float v = MemoryMarshal.Read<float>(s[o..]); o += 4; return v; }
        static int I(ReadOnlySpan<byte> s, ref int o) { int v = MemoryMarshal.Read<int>(s[o..]); o += 4; return v; }
        static Vector3 V(ReadOnlySpan<byte> s, ref int o) { float x = F(s, ref o), y = F(s, ref o), z = F(s, ref o); return new Vector3(x, y, z); }
        static string S(ReadOnlySpan<byte> s, ref int o) { int n = s[o++]; var r = System.Text.Encoding.ASCII.GetString(s.Slice(o, n)); o += n; return r; }

        public static void Load()
        {
            if (data != null) return; data = FileAccess.GetFileAsBytes("res://assets/people.bin"); var s = data.AsSpan(); int o = 4, count = I(s, ref o); foreach (var f in new[] { Man, Woman }) for (int i = 0; i < 21; i++) f.Joint[i] = V(s, ref o); for (int i = 0; i < 18; i++) tones[i] = V(s, ref o); foreach (var f in new[] { Man, Woman }) { f.Lid = V(s, ref o); f.Joint[Jaw] = V(s, ref o); f.Joint[Lids] = f.Eye = V(s, ref o); f.Eye.X = f.Joint[Lids].X = 0; }
            for (int k = 0; k < count; k++) { var name = S(s, ref o); var p = new Part { N = I(s, ref o) }; var lods = new (float, int, int)[I(s, ref o)]; p.Lo = V(s, ref o); p.Hi = V(s, ref o); p.At = o; o += p.N * 25; for (int l = 0; l < lods.Length; l++) { float e = F(s, ref o); int n = I(s, ref o); lods[l] = (e, o, n); o += n * 2; } p.Lods = lods; parts[name] = p; }
            foreach (var f in new[] { Man, Woman }) { f.Skin = new Skin(); for (int i = 0; i < Bones; i++) { f.Local[i] = f.Joint[i] - (Up[i] < 0 ? Vector3.Zero : f.Joint[Up[i]]); f.Skin.AddBind(i, new Transform3D(Basis.Identity, -f.Joint[i])); } }
            var m = FileAccess.GetFileAsBytes("res://assets/motion.bin").AsSpan(); o = 4; count = I(m, ref o);
            for (int k = 0; k < count; k++)
            {
                var c = new Clip { Name = S(m, ref o), Fps = F(m, ref o), Loop = m[o++] != 0, Speed = F(m, ref o), N = I(m, ref o) }; c.Length = (c.Loop ? c.N : c.N - 1) / c.Fps; c.Hip = new Vector3[c.N]; c.Q = new Quaternion[c.N * 21]; var h = MemoryMarshal.Cast<byte, short>(m.Slice(o, c.N * 6)); o += c.N * 6; for (int i = 0; i < c.N; i++) c.Hip[i] = new Vector3(h[i * 3], h[i * 3 + 1], h[i * 3 + 2]) / 10000f;
                var q = MemoryMarshal.Cast<byte, short>(m.Slice(o, c.N * 168)); o += c.N * 168; for (int i = 0; i < c.Q.Length; i++) c.Q[i] = new Quaternion(q[i * 4], q[i * 4 + 1], q[i * 4 + 2], q[i * 4 + 3]).Normalized(); clips[c.Name] = c;
            }
            foreach (var n in Wide) Narrow(clips[n], n == "look" ? .55f : .6f, .35f);
        }
        /// <summary>Qualité basse : mêmes personnes, moins de triangles, textures de 256 points et éclairage simple.</summary>
        public static bool Lite => !Art.Rich;
        static ShaderMaterial guest, guestLite;
        /// <summary>Même matière, autres images : celles des personnages invités, chargées seulement si l'un d'eux paraît.</summary>
        static ShaderMaterial Skinned(Look l)
        {
            if (!l.Guest) return Mat; var m = Lite ? guestLite : guest; if (m != null) return m; m = (ShaderMaterial)Mat.Duplicate(); m.SetShaderParameter("tex_color", GD.Load<TextureLayered>(Lite ? "res://assets/people_guest_low.jpg" : "res://assets/people_guest.jpg")); if (Lite) return guestLite = m; guest = m; Lit(); return m;
        }
        static ShaderMaterial Mat
        {
            get
            {
                if (Lite) { if (lite == null) { lite = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/shaders/people_low.gdshader") }; lite.SetShaderParameter("tex_color", GD.Load<TextureLayered>("res://assets/people_low.jpg")); } return lite; }
                if (full == null) { full = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/shaders/people.gdshader") }; full.SetShaderParameter("tex_color", GD.Load<TextureLayered>("res://assets/people_color.jpg")); full.SetShaderParameter("tex_cloth", GD.Load<TextureLayered>("res://assets/people_normal.jpg")); Lit(); } return full;
            }
        }
        /// <summary>Donne aux personnages les lampadaires de la ville.</summary>
        public static void Lit() { if (full != null) Art.Lamps(full); if (guest != null) Art.Lamps(guest); }
        static readonly string[] Wide = { "idle0", "talk0", "phone", "arms", "no", "drink", "yes", "pick", "use", "water", "hit", "hithead", "look" };
        /// <summary>Gestes debout de la bibliothèque : les pieds, écartés de 60 cm comme un héros de dessin animé, sont ramenés sous les hanches. Le bassin remonte d'autant.</summary>
        static void Narrow(Clip c, float kx, float kz)
        {
            // Jambes : à leur plus tendu, presque droites, comme quelqu'un qui attend vraiment.
            var q = new Quaternion[21]; float most = 0, full = Man.Local[14].Length() + Man.Local[15].Length(); for (int i = 0; i < c.N; i++) foreach (int leg in stackalloc[] { 13, 17 }) most = Mathf.Max(most, (Man.Local[leg + 1] + c.Q[i * 21 + leg + 1] * Man.Local[leg + 2]).Length()); float slack = Mathf.Max(0, full * .988f - most);
            for (int i = 0; i < c.N; i++)
            {
                Array.Copy(c.Q, i * 21, q, 0, 21); var hip = c.Hip[i]; var root = Man.Joint[0] + hip; Span<Vector3> at = stackalloc Vector3[2]; Span<Quaternion> rot = stackalloc Quaternion[2]; float rise = 9; for (int s = 0; s < 2; s++)
                {
                    int leg = 13 + s * 4; var p = root + q[0] * Man.Local[leg]; var A = (q[0] * q[leg]).Normalized(); var B = (A * q[leg + 1]).Normalized(); var a = p + A * Man.Local[leg + 1] + B * Man.Local[leg + 2]; float len = a.DistanceTo(p) + slack; var t = new Vector3(root.X + (a.X - root.X) * kx, a.Y, root.Z + (a.Z - root.Z) * kz); float dx = t.X - p.X, dz = t.Z - p.Z; rise = Mathf.Min(rise, Mathf.Sqrt(Mathf.Max(.01f, len * len - dx * dx - dz * dz)) - (p.Y - a.Y)); at[s] = t; rot[s] = (B * q[leg + 2]).Normalized();
                }
                hip.Y += rise; c.Hip[i] = hip; for (int s = 0; s < 2; s++) Leg(q, Man, hip, 13 + s * 4, at[s], rot[s], 1); Array.Copy(q, 0, c.Q, i * 21, 21);
            }
        }
        /// <summary>Mouvement par son nom ; « nom~ » en donne l'image dans un miroir, fabriquée à la première demande.</summary>
        public static string[] Moves { get { var l = new List<string>(); foreach (var k in clips.Keys) if (k[^1] != '~') l.Add(k); return l.ToArray(); } }
        public static Clip Move(string name)
        {
            if (clips.TryGetValue(name, out var c)) return c; var o = clips[name[..^1]]; c = new Clip { Name = name, Fps = o.Fps, Speed = o.Speed, Length = o.Length, Loop = o.Loop, N = o.N, Hip = new Vector3[o.N], Q = new Quaternion[o.Q.Length] };
            for (int i = 0; i < o.N; i++) { var h = o.Hip[i]; c.Hip[i] = new Vector3(-h.X, h.Y, h.Z); for (int k = 0; k < 21; k++) { var q = o.Q[i * 21 + (k < 5 ? k : k < 9 ? k + 4 : k < 13 ? k - 4 : k < 17 ? k + 4 : k - 4)]; c.Q[i * 21 + k] = new Quaternion(q.X, -q.Y, -q.Z, q.W); } } clips[name] = c; return c;
        }
        /// <summary>Jambe : hanche et genou tournés pour que la cheville arrive en `at`, le genou restant dans son plan ; `foot` est l'orientation voulue du pied.</summary>
        public static void Leg(Quaternion[] q, Frame f, Vector3 hip, int leg, Vector3 at, Quaternion foot, float w)
        {
            var g = q[0]; var p = f.Joint[0] + hip + g * f.Local[leg]; var A = (g * q[leg]).Normalized(); var B = (A * q[leg + 1]).Normalized(); var u = A * f.Local[leg + 1]; var l = B * f.Local[leg + 2]; float a = u.Length(), b = l.Length(); var d = at - p; float r = Mathf.Clamp(d.Length(), .2f, (a + b) * .9985f); d = d.Normalized();
            var pole = u - d * u.Dot(d); var ahead = foot * Vector3.Forward; ahead -= d * ahead.Dot(d); pole = (pole + ahead.Normalized() * .03f).Normalized(); float x = (a * a + r * r - b * b) / (2 * r), y = Mathf.Sqrt(Mathf.Max(0, a * a - x * x)); var up = d * x + pole * y; var low = d * r - up;
            var A2 = (Arc(u, up) * A).Normalized(); var B2 = (A2 * q[leg + 1]).Normalized(); B2 = (Arc(B2 * f.Local[leg + 2], low) * B2).Normalized(); q[leg] = q[leg].Slerp((g.Inverse() * A2).Normalized(), w).Normalized(); q[leg + 1] = q[leg + 1].Slerp((A2.Inverse() * B2).Normalized(), w).Normalized(); q[leg + 2] = q[leg + 2].Slerp((B2.Inverse() * foot).Normalized(), w).Normalized();
        }
        /// <summary>Assis à bord : si le pied traverse le plancher ou la cloison, il est posé dessus, genou relevé.</summary>
        static void Tuck(Quaternion[] q, Frame f, Vector3 hip, int leg, float deck, float front)
        {
            var g = q[0]; var p = f.Joint[0] + hip + g * f.Local[leg]; var A = (g * q[leg]).Normalized(); var B = (A * q[leg + 1]).Normalized(); var at = p + A * f.Local[leg + 1] + B * f.Local[leg + 2]; float low = deck + .10f, far = front - .24f; if (at.Y > low + .02f && -at.Z < far) return;
            float len = f.Local[leg + 1].Length() + f.Local[leg + 2].Length(), y = Mathf.Max(at.Y, low), dy = p.Y - y, reach = Mathf.Sqrt(Mathf.Max(.04f, len * len * .56f - dy * dy)); reach = Mathf.Min(reach, Mathf.Max(.12f, far + p.Z)); Leg(q, f, hip, leg, new Vector3(Mathf.Lerp(at.X, p.X, .5f), y, p.Z - reach), new Quaternion(Vector3.Right, .3f), 1);
        }
        public static bool Has(string part) => parts.ContainsKey(part);
        public static void Forget() { cache.Clear(); if (Lite) full = guest = null; else lite = guestLite = null; }
        static float Lin(float c) => c <= .04045f ? c / 12.92f : Mathf.Pow((c + .055f) / 1.055f, 2.4f);
        static Vector3 Lin(int rgb) => new(Lin((rgb >> 16 & 255) / 255f), Lin((rgb >> 8 & 255) / 255f), Lin((rgb & 255) / 255f));
        /// <summary>Ramène une teinte de la palette d'origine vers les rapports de couleurs mesurés sur de vraies peaux, à luminosité égale.</summary>
        static Vector3 Natural(Vector3 c) { float y = c.X * .2126f + c.Y * .7152f + c.Z * .0722f; return c.Lerp(new Vector3(1.62f, .87f, .56f).Lerp(new Vector3(1.36f, .92f, .69f), Mathf.Clamp(y / .45f, 0, 1)) * y, .65f); }
        static Color Tint(Vector3 c, float ao) => new(Mathf.Pow(Mathf.Clamp(c.X * .5f, 0, 1), 1 / 2.2f), Mathf.Pow(Mathf.Clamp(c.Y * .5f, 0, 1), 1 / 2.2f), Mathf.Pow(Mathf.Clamp(c.Z * .5f, 0, 1), 1 / 2.2f), ao);

        /// <summary>Maillage de près (tous les détails) et de loin (allégé).</summary>
        public static (ArrayMesh Near, ArrayMesh Far) Mesh(Look l) { if (cache.TryGetValue(l, out var m)) return m; if (cache.Count > 90) cache.Clear(); return cache[l] = Lite ? (Merge(l, 2, 2), Merge(l, 3, 4)) : (Merge(l, 0, 2), Merge(l, 2, 4)); }
        /// <summary>Personne figée dans un geste (conducteurs, passagers) : un maillage simple, sans squelette. `at` : déplacement final.</summary>
        public static ArrayMesh Statue(Look l, string clip, float t, int lod, Vector3 at, float hips = 0, Hold hold = null) { Load(); var c = Move(clip); if (Lite) lod = Mathf.Max(lod, 3); return Merge(l, lod, lod + 1, (c, t % c.Length, at, hips, hold)); }
        /// <summary>Mains sur un volant ou un guidon : poignets, dans le repère du corps (zéro : mains libres), buste penché (radians), jambes allongées (0 à 1).</summary>
        public sealed class Hold { public Vector3 L, R; public float Lean, Stretch; /// <summary>Main droite ouverte, doigts vers le haut, paume devant : un salut.</summary>
            public bool Greet; /// <summary>Plancher et cloison avant, depuis le siège : les pieds restent au-dessus et derrière.</summary>
            public float Deck = -9, Front = 9; }
        /// <summary>Penche le buste et amène les mains sur leurs prises, en partant du geste en cours.</summary>
        public static void Grasp(Quaternion[] q, Frame f, Vector3 hip, Hold h, bool both = true)
        {
            if (h.Lean != 0) { q[1] = (new Quaternion(Vector3.Right, -h.Lean * .6f) * q[1]).Normalized(); q[2] = (new Quaternion(Vector3.Right, -h.Lean * .4f) * q[2]).Normalized(); q[Neck] = (new Quaternion(Vector3.Right, h.Lean * .45f) * q[Neck]).Normalized(); q[Head] = (new Quaternion(Vector3.Right, h.Lean * .45f) * q[Head]).Normalized(); }
            if (h.Stretch > 0) foreach (int leg in stackalloc[] { 13, 17 }) { q[leg] = (new Quaternion(Vector3.Right, h.Stretch * .30f) * q[leg]).Normalized(); q[leg + 1] = q[leg + 1].Slerp(Quaternion.Identity, h.Stretch).Normalized(); }
            if (h.Deck > -9) foreach (int leg in stackalloc[] { 13, 17 }) Tuck(q, f, hip, leg, h.Deck, h.Front); if (both && h.L == Vector3.Zero && h.R == Vector3.Zero) return;
            if (h.L != Vector3.Zero) Reach(q, f, hip, ArmL, h.L, new Vector3(-.55f, -1, .25f)); if (h.R != Vector3.Zero) Reach(q, f, hip, ArmR, h.R, new Vector3(.55f, -1, .25f)); if (h.Greet) Wrist(q, f, ArmR, new Vector3(.18f, 1, 0), Vector3.Forward);
        }
        /// <summary>Main gauche au repos : direction des doigts et côté de la paume, mesurés sur le modèle (la droite est son reflet).</summary>
        static readonly Vector3 Fingers = new(-.134f, -.632f, -.764f), Palm = new(.640f, -.643f, .420f);
        /// <summary>Tourne une main : ses doigts vers `along`, sa paume vers `palm` (repère du corps).</summary>
        public static void Wrist(Quaternion[] q, Frame f, int arm, Vector3 along, Vector3 palm)
        {
            var g = q[0]; foreach (int i in stackalloc[] { 1, 2, arm - 1, arm, arm + 1 }) g = (g * q[i]).Normalized(); static Basis Axes(Vector3 d, Vector3 n) { d = d.Normalized(); n = (n - d * n.Dot(d)).Normalized(); return new Basis(d, n, d.Cross(n)); }
            float m = arm == ArmL ? 1 : -1; var want = Axes(along, palm) * Axes(Fingers * new Vector3(m, 1, 1), Palm * new Vector3(m, 1, 1)).Transposed(); q[arm + 2] = (g.Inverse() * want.GetRotationQuaternion()).Normalized();
        }
        static Quaternion Arc(Vector3 a, Vector3 b) { a = a.Normalized(); b = b.Normalized(); return a.Dot(b) < -.9999f ? new Quaternion(Vector3.Up, Mathf.Pi) : new Quaternion(a, b); }
        /// <summary>Deux os : épaule et coude tournés juste ce qu'il faut pour que le poignet arrive en `at`.</summary>
        static void Reach(Quaternion[] q, Frame f, Vector3 hip, int arm, Vector3 at, Vector3 elbow)
        {
            var g = q[0]; var p = f.Joint[0] + hip; foreach (int i in stackalloc[] { 1, 2, arm - 1 }) { p += g * f.Local[i]; g = (g * q[i]).Normalized(); } p += g * f.Local[arm]; float a = f.Local[arm + 1].Length(), b = f.Local[arm + 2].Length(); var d = at - p; float r = Mathf.Clamp(d.Length(), .16f, (a + b) * .993f); d = d.Normalized();
            float x = (a * a + r * r - b * b) / (2 * r), y = Mathf.Sqrt(Mathf.Max(0, a * a - x * x)); var pole = (elbow - d * elbow.Dot(d)).Normalized(); var up = d * x + pole * y; var low = d * r - up; var A = (g * q[arm]).Normalized(); A = (Arc(A * f.Local[arm + 1], up) * A).Normalized(); var B = (A * q[arm + 1]).Normalized(); B = (Arc(B * f.Local[arm + 2], low) * B).Normalized(); q[arm] = (g.Inverse() * A).Normalized(); q[arm + 1] = (A.Inverse() * B).Normalized();
        }
        /// <summary>Réunit plusieurs personnes figées en un seul maillage.</summary>
        public static ArrayMesh Group(List<ArrayMesh> all)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color>(); var c0 = new List<float>(); var c1 = new List<float>(); var ix = new List<int>();
            foreach (var m in all) { var a = m.SurfaceGetArrays(0); int o = v.Count; v.AddRange((Vector3[])a[(int)Godot.Mesh.ArrayType.Vertex]); n.AddRange((Vector3[])a[(int)Godot.Mesh.ArrayType.Normal]); uv.AddRange((Vector2[])a[(int)Godot.Mesh.ArrayType.TexUV]); col.AddRange((Color[])a[(int)Godot.Mesh.ArrayType.Color]); c0.AddRange((float[])a[(int)Godot.Mesh.ArrayType.Custom0]); c1.AddRange((float[])a[(int)Godot.Mesh.ArrayType.Custom1]); foreach (int i in (int[])a[(int)Godot.Mesh.ArrayType.Index]) ix.Add(i + o); }
            var arr = new Godot.Collections.Array(); arr.Resize((int)Godot.Mesh.ArrayType.Max); arr[(int)Godot.Mesh.ArrayType.Vertex] = v.ToArray(); arr[(int)Godot.Mesh.ArrayType.Normal] = n.ToArray(); arr[(int)Godot.Mesh.ArrayType.TexUV] = uv.ToArray(); arr[(int)Godot.Mesh.ArrayType.Color] = col.ToArray(); arr[(int)Godot.Mesh.ArrayType.Custom0] = c0.ToArray(); arr[(int)Godot.Mesh.ArrayType.Custom1] = c1.ToArray(); arr[(int)Godot.Mesh.ArrayType.Index] = ix.ToArray();
            var g = new ArrayMesh(); g.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arr, null, null, Extra); g.SurfaceSetMaterial(0, Mat); return g;
        }
        const Mesh.ArrayFormat Extra = (Mesh.ArrayFormat)((long)Godot.Mesh.ArrayCustomFormat.RFloat << (int)Godot.Mesh.ArrayFormat.FormatCustom0Shift | (long)Godot.Mesh.ArrayCustomFormat.RgbFloat << (int)Godot.Mesh.ArrayFormat.FormatCustom1Shift);
        /// <summary>Referme à demi les doigts, modelés tendus : la main paraît détendue le long du corps et serre ce qu'elle tient.</summary>
        static void Curl(Frame f, Part p, int j, ref Vector3 v, ref Vector3 n)
        {
            int hand = 0; float w = 0; for (int b = 0; b < 4; b++) if (p.Bone[j * 4 + b] is HandL or HandR) { hand = p.Bone[j * 4 + b]; w += p.Weight[j * 4 + b] / 255f; } if (w < .5f) return;
            const float from = .085f, bend = 14f, most = 1.15f; var m = new Vector3(hand == HandL ? 1 : -1, 1, 1); var d = Fingers * m; var palm = Palm * m; var r = v - f.Joint[hand]; float u = r.Dot(d), q = r.Dot(palm); if (u <= from || r.Dot(Palm.Cross(Fingers) * m) > u * .5f) return; /* le pouce ne bouge pas */
            float a = Mathf.Min((u - from) * bend, most), rest = u - from - a / bend, c = Mathf.Cos(a), s = Mathf.Sin(a), k = 1 / bend; float u2 = from + (k - q) * s + rest * c, q2 = k - (k - q) * c + rest * s; v += d * (u2 - u) + palm * (q2 - q); float nu = n.Dot(d), nq = n.Dot(palm); n += d * (nu * c - nq * s - nu) + palm * (nu * s + nq * c - nq);
        }
        static ArrayMesh Merge(Look l, int first, int last, (Clip Clip, float T, Vector3 At, float Hips, Hold Hold)? still = null)
        {
            string t = l.Woman ? "f_" : "m_"; var frame = l.Woman ? Woman : Man; var use = new List<Part>(); void Take(string n) { if (n == null) return; var p = parts[t + n]; p.Decode(data); use.Add(p); } Take(l.Body); if (!l.Guest) Take("head_" + l.Head); Take(l.Hair); Part hair = l.Hair != null ? use[^1] : null; Take(l.Hat); Take(l.Eyes); Take(l.Back); Take(l.Mask);
            float brim = l.Hat != null ? frame.Eye.Y + .042f : 99; var want = Natural(Lin(l.SkinTone)); var tone = l.Skin < 18 ? tones[l.Skin] : Vector3.One; Vector3 skin = l.Skin >= 18 ? (Lin(l.SkinTone) * 1.3f).Clamp(Vector3.One * .05f, Vector3.One * 1.9f) : new(Mathf.Clamp(want.X / tone.X, .3f, 1.9f), Mathf.Clamp(want.Y / tone.Y, .3f, 1.9f), Mathf.Clamp(want.Z / tone.Z, .3f, 1.9f)); var hairC = Lin(l.HairTint);
            Vector3[] tint = { skin, Lin(l.Top), Lin(l.Legs), Vector3.One, Lin(l.Shoes), Vector3.One, hairC, Lin(l.HatTint), Lin(l.BagTint), Vector3.One * .015f, new Vector3(.9f, .62f, .2f) };
            int total = 0; var maps = new int[use.Count][]; var tris = new List<int>[last - first + 1]; var err = new float[tris.Length]; for (int k = 0; k < tris.Length; k++) tris[k] = new List<int>();
            for (int i = 0; i < use.Count; i++)
            {
                var p = use[i]; var map = maps[i] = new int[p.N]; Array.Fill(map, -1);
                for (int k = first; k <= last; k++)
                {
                    int q = Mathf.Min(Lite && k == 2 && i > 0 ? 1 : k, p.Lods.Length - 1); var (e, at, n) = p.Lods[q]; if (q > 0) err[k - first] = Mathf.Max(err[k - first], e); var ix = MemoryMarshal.Cast<byte, ushort>(data.AsSpan(at, n * 2)); var o = tris[k - first];
                    for (int j = 0; j < n; j += 3) { int a = ix[j], b = ix[j + 1], c = ix[j + 2]; if (p == hair && p.P[a].Y > brim && p.P[b].Y > brim && p.P[c].Y > brim) continue; if (map[a] < 0) map[a] = total++; if (map[b] < 0) map[b] = total++; if (map[c] < 0) map[c] = total++; o.Add(map[a]); o.Add(map[c]); o.Add(map[b]); }
                }
            }
            var v = new Vector3[total]; var nr = new Vector3[total]; var uv = new Vector2[total]; var col = new Color[total]; var c0 = new float[total]; var c1 = new float[total * 3]; var bo = new int[total * 4]; var we = new float[total * 4];
            for (int i = 0; i < use.Count; i++)
            {
                var p = use[i]; var map = maps[i]; for (int j = 0; j < p.N; j++)
                {
                    int k = map[j]; if (k < 0) continue; int z = p.Zone[j], lay = p.Layer[j]; var pos = p.P[j]; v[k] = pos; nr[k] = p.Nr[j]; if (z == (int)Zone.Skin) Curl(frame, p, j, ref v[k], ref nr[k]); var u = p.Uv[j]; if (z == (int)Zone.Eye) u += new Vector2(l.Iris % 2 * .25f, l.Iris / 2 * .25f); uv[k] = u; col[k] = Tint(tint[z], p.Ao[j] / 255f);
                    bool body = z == (int)Zone.Skin; if (lay == 255) lay = l.Skin; else if (lay == 254) lay = 63; bool arm = body && l.Beard > 15 && (p.Bone[j * 4] is 6 or 7 or 10 or 11 || p.Bone[j * 4] is HandL or HandR && p.Weight[j * 4] < 250); int deco = body ? arm ? l.Beard & 0x70 : l.Beard & 15 : z is (int)Zone.Top or (int)Zone.Legs || z == (int)Zone.Hat && l.Deco >= 8 ? l.Deco : 0; c0[k] = lay + 64 * z + 1024 * (p.Sway[j] * 31 / 255) + 32768 * deco; var r = body && !arm ? hairC : pos; c1[k * 3] = r.X; c1[k * 3 + 1] = r.Y; c1[k * 3 + 2] = r.Z;
                    for (int b = 0; b < 4; b++) { bo[k * 4 + b] = p.Bone[j * 4 + b]; we[k * 4 + b] = p.Weight[j * 4 + b] / 255f; }
                }
            }
            if (still is { } st)
            {
                var q = new Quaternion[Bones]; st.Clip.Sample(st.T, q, out var hip); if (st.Hips > 0) hip = new Vector3(0, st.Hips - frame.Joint[0].Y, 0); if (st.Hold != null) Grasp(q, frame, hip, st.Hold); q[Lids] = q[Jaw] = Quaternion.Identity; var o = new Vector3[Bones]; for (int i = 0; i < Bones; i++) { int u = Up[i]; if (u < 0) o[i] = frame.Joint[i] + hip; else { o[i] = o[u] + q[u] * frame.Local[i]; q[i] = (q[u] * q[i]).Normalized(); } }
                for (int i = 0; i < total; i++) { Vector3 a = Vector3.Zero, n = Vector3.Zero; for (int b = 0; b < 4; b++) { float w = we[i * 4 + b]; if (w <= 0) continue; int j = bo[i * 4 + b]; a += (o[j] + q[j] * (v[i] - frame.Joint[j])) * w; n += q[j] * nr[i] * w; } v[i] = a + st.At; nr[i] = n.Normalized(); }
            }
            var arr = new Godot.Collections.Array(); arr.Resize((int)Godot.Mesh.ArrayType.Max); arr[(int)Godot.Mesh.ArrayType.Vertex] = v; arr[(int)Godot.Mesh.ArrayType.Normal] = nr; arr[(int)Godot.Mesh.ArrayType.TexUV] = uv; arr[(int)Godot.Mesh.ArrayType.Color] = col; arr[(int)Godot.Mesh.ArrayType.Custom0] = c0; arr[(int)Godot.Mesh.ArrayType.Custom1] = c1; if (still == null) { arr[(int)Godot.Mesh.ArrayType.Bones] = bo; arr[(int)Godot.Mesh.ArrayType.Weights] = we; } arr[(int)Godot.Mesh.ArrayType.Index] = tris[0].ToArray();
            var lods = new Godot.Collections.Dictionary(); float prev = err[0]; for (int k = 1; k < tris.Length; k++) if (tris[k].Count < tris[k - 1].Count) { prev = Mathf.Max(err[k], prev + .0005f); lods[prev] = tris[k].ToArray(); }
            var m = new ArrayMesh(); m.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arr, null, lods, Extra); m.SurfaceSetMaterial(0, Skinned(l)); return m;
        }
    }
}
