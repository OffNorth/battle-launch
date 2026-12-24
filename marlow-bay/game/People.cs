using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;

namespace MarlowBay
{
    /// <summary>Apparence complète d'une personne réaliste : ce qu'elle porte et ses couleurs (0xRRGGBB).</summary>
    public readonly record struct Look(bool Woman, string Body, string Head, string Hair, string Hat, string Eyes, string Back, int Skin, int SkinTone, int HairTint, int Top, int Legs, int Shoes, int HatTint, int BagTint, int Iris, int Beard, int Deco);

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

        static byte[] data; static readonly Dictionary<string, Part> parts = new(); static readonly Dictionary<string, Clip> clips = new(); static readonly Vector3[] tones = new Vector3[18]; public static readonly Frame Man = new(), Woman = new(); static ShaderMaterial mat; static readonly Dictionary<Look, (ArrayMesh, ArrayMesh)> cache = new();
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
            mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/shaders/people.gdshader") }; mat.SetShaderParameter("tex_color", GD.Load<TextureLayered>("res://assets/people_color.jpg")); mat.SetShaderParameter("tex_cloth", GD.Load<TextureLayered>("res://assets/people_normal.jpg"));
        }
        public static Clip Move(string name) => clips[name];
        public static bool Has(string part) => parts.ContainsKey(part);
        public static void Forget() => cache.Clear();
        static float Lin(float c) => c <= .04045f ? c / 12.92f : Mathf.Pow((c + .055f) / 1.055f, 2.4f);
        static Vector3 Lin(int rgb) => new(Lin((rgb >> 16 & 255) / 255f), Lin((rgb >> 8 & 255) / 255f), Lin((rgb & 255) / 255f));
        /// <summary>Ramène une teinte de la palette d'origine vers les rapports de couleurs mesurés sur de vraies peaux, à luminosité égale.</summary>
        static Vector3 Natural(Vector3 c) { float y = c.X * .2126f + c.Y * .7152f + c.Z * .0722f; return c.Lerp(new Vector3(1.62f, .87f, .56f).Lerp(new Vector3(1.36f, .92f, .69f), Mathf.Clamp(y / .45f, 0, 1)) * y, .65f); }
        static Color Tint(Vector3 c, float ao) => new(Mathf.Pow(Mathf.Clamp(c.X * .5f, 0, 1), 1 / 2.2f), Mathf.Pow(Mathf.Clamp(c.Y * .5f, 0, 1), 1 / 2.2f), Mathf.Pow(Mathf.Clamp(c.Z * .5f, 0, 1), 1 / 2.2f), ao);

        /// <summary>Maillage de près (tous les détails) et de loin (allégé).</summary>
        public static (ArrayMesh Near, ArrayMesh Far) Mesh(Look l) { if (cache.TryGetValue(l, out var m)) return m; if (cache.Count > 90) cache.Clear(); return cache[l] = (Merge(l, 0, 2), Merge(l, 2, 4)); }
        /// <summary>Personne figée dans un geste (conducteurs, passagers) : un maillage simple, sans squelette. `at` : déplacement final.</summary>
        public static ArrayMesh Statue(Look l, string clip, float t, int lod, Vector3 at) { Load(); return Merge(l, lod, lod + 1, (Move(clip), t, at)); }
        const Mesh.ArrayFormat Extra = (Mesh.ArrayFormat)((long)Godot.Mesh.ArrayCustomFormat.RFloat << (int)Godot.Mesh.ArrayFormat.FormatCustom0Shift | (long)Godot.Mesh.ArrayCustomFormat.RgbFloat << (int)Godot.Mesh.ArrayFormat.FormatCustom1Shift);
        static ArrayMesh Merge(Look l, int first, int last, (Clip Clip, float T, Vector3 At)? still = null)
        {
            string t = l.Woman ? "f_" : "m_"; var frame = l.Woman ? Woman : Man; var use = new List<Part>(); void Take(string n) { if (n == null) return; var p = parts[t + n]; p.Decode(data); use.Add(p); } Take(l.Body); Take("head_" + l.Head); Take(l.Hair); Part hair = l.Hair != null ? use[^1] : null; Take(l.Hat); Take(l.Eyes); Take(l.Back);
            float brim = l.Hat != null ? frame.Eye.Y + .042f : 99; var want = Natural(Lin(l.SkinTone)); var tone = tones[l.Skin]; Vector3 skin = new(Mathf.Clamp(want.X / tone.X, .3f, 1.9f), Mathf.Clamp(want.Y / tone.Y, .3f, 1.9f), Mathf.Clamp(want.Z / tone.Z, .3f, 1.9f)); var hairC = Lin(l.HairTint);
            Vector3[] tint = { skin, Lin(l.Top), Lin(l.Legs), Vector3.One, Lin(l.Shoes), Vector3.One, hairC, Lin(l.HatTint), Lin(l.BagTint), Vector3.One * .015f, new Vector3(.9f, .62f, .2f) };
            int total = 0; var maps = new int[use.Count][]; var tris = new List<int>[last - first + 1]; var err = new float[tris.Length]; for (int k = 0; k < tris.Length; k++) tris[k] = new List<int>();
            for (int i = 0; i < use.Count; i++)
            {
                var p = use[i]; var map = maps[i] = new int[p.N]; Array.Fill(map, -1);
                for (int k = first; k <= last; k++)
                {
                    int q = Mathf.Min(k, p.Lods.Length - 1); var (e, at, n) = p.Lods[q]; if (q > 0) err[k - first] = Mathf.Max(err[k - first], e); var ix = MemoryMarshal.Cast<byte, ushort>(data.AsSpan(at, n * 2)); var o = tris[k - first];
                    for (int j = 0; j < n; j += 3) { int a = ix[j], b = ix[j + 1], c = ix[j + 2]; if (p == hair && p.P[a].Y > brim && p.P[b].Y > brim && p.P[c].Y > brim) continue; if (map[a] < 0) map[a] = total++; if (map[b] < 0) map[b] = total++; if (map[c] < 0) map[c] = total++; o.Add(map[a]); o.Add(map[c]); o.Add(map[b]); }
                }
            }
            var v = new Vector3[total]; var nr = new Vector3[total]; var uv = new Vector2[total]; var col = new Color[total]; var c0 = new float[total]; var c1 = new float[total * 3]; var bo = new int[total * 4]; var we = new float[total * 4];
            for (int i = 0; i < use.Count; i++)
            {
                var p = use[i]; var map = maps[i]; for (int j = 0; j < p.N; j++)
                {
                    int k = map[j]; if (k < 0) continue; int z = p.Zone[j], lay = p.Layer[j]; var pos = p.P[j]; v[k] = pos; nr[k] = p.Nr[j]; var u = p.Uv[j]; if (z == (int)Zone.Eye) u += new Vector2(l.Iris % 2 * .25f, l.Iris / 2 * .25f); uv[k] = u; col[k] = Tint(tint[z], p.Ao[j] / 255f);
                    bool body = z == (int)Zone.Skin; if (lay == 255) lay = l.Skin; else if (lay == 254) lay = 63; int deco = body ? l.Beard : z is (int)Zone.Top or (int)Zone.Legs ? l.Deco : 0; c0[k] = lay + 64 * z + 1024 * (p.Sway[j] * 31 / 255) + 32768 * deco; var r = body ? hairC : pos; c1[k * 3] = r.X; c1[k * 3 + 1] = r.Y; c1[k * 3 + 2] = r.Z;
                    for (int b = 0; b < 4; b++) { bo[k * 4 + b] = p.Bone[j * 4 + b]; we[k * 4 + b] = p.Weight[j * 4 + b] / 255f; }
                }
            }
            if (still is { } st)
            {
                var q = new Quaternion[Bones]; st.Clip.Sample(st.T, q, out var hip); q[Lids] = q[Jaw] = Quaternion.Identity; var o = new Vector3[Bones]; for (int i = 0; i < Bones; i++) { int u = Up[i]; if (u < 0) o[i] = frame.Joint[i] + hip; else { o[i] = o[u] + q[u] * frame.Local[i]; q[i] = (q[u] * q[i]).Normalized(); } }
                for (int i = 0; i < total; i++) { Vector3 a = Vector3.Zero, n = Vector3.Zero; for (int b = 0; b < 4; b++) { float w = we[i * 4 + b]; if (w <= 0) continue; int j = bo[i * 4 + b]; a += (o[j] + q[j] * (v[i] - frame.Joint[j])) * w; n += q[j] * nr[i] * w; } v[i] = a + st.At; nr[i] = n.Normalized(); }
            }
            var arr = new Godot.Collections.Array(); arr.Resize((int)Godot.Mesh.ArrayType.Max); arr[(int)Godot.Mesh.ArrayType.Vertex] = v; arr[(int)Godot.Mesh.ArrayType.Normal] = nr; arr[(int)Godot.Mesh.ArrayType.TexUV] = uv; arr[(int)Godot.Mesh.ArrayType.Color] = col; arr[(int)Godot.Mesh.ArrayType.Custom0] = c0; arr[(int)Godot.Mesh.ArrayType.Custom1] = c1; if (still == null) { arr[(int)Godot.Mesh.ArrayType.Bones] = bo; arr[(int)Godot.Mesh.ArrayType.Weights] = we; } arr[(int)Godot.Mesh.ArrayType.Index] = tris[0].ToArray();
            var lods = new Godot.Collections.Dictionary(); float prev = err[0]; for (int k = 1; k < tris.Length; k++) if (tris[k].Count < tris[k - 1].Count) { prev = Mathf.Max(err[k], prev + .0005f); lods[prev] = tris[k].ToArray(); }
            var m = new ArrayMesh(); m.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arr, null, lods, Extra); m.SurfaceSetMaterial(0, mat); return m;
        }
    }
}
