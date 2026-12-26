using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Quartier néon : douze blocs d'immeubles préparés par tools/assets/neon.py, chacun avec ses niveaux de détail. Les fenêtres, les enseignes et leur lueur
    /// sont peintes par neon.gdshader. Origine des modèles : README.
    /// </summary>
    public sealed partial class World3D
    {
        sealed class Slice { public Vector3 Lo, Hi; public Vector3[] P, N; public Vector2[] Uv; public float[] Data; public List<(float Err, int[] Ix)> Lods = new(); }
        List<Slice> neon; Vector3[] neonHard; static readonly ShaderMaterial[] neonPaint = new ShaderMaterial[2];
        /// <summary>Lit les blocs, hors du fil principal.</summary>
        void NeonRead()
        {
            var b = FileAccess.GetFileAsBytes("res://assets/neon.bin"); if (b.Length < 12 || b[3] != '1') { GD.PushError("neon.bin illisible"); return; } int o = 4; int I() { int v = BitConverter.ToInt32(b, o); o += 4; return v; } float F() { float v = BitConverter.ToSingle(b, o); o += 4; return v; } Vector3 V() => new(F(), F(), F()); int count = I(), hard = I(); var list = new List<Slice>();
            for (int k = 0; k < count; k++)
            {
                int n = I(), lods = I(); var s = new Slice { Lo = V(), Hi = V(), P = new Vector3[n], N = new Vector3[n], Uv = new Vector2[n], Data = new float[n * 3] }; var d = s.Hi - s.Lo;
                for (int i = 0; i < n; i++, o += 6) s.P[i] = s.Lo + d * new Vector3(BitConverter.ToUInt16(b, o), BitConverter.ToUInt16(b, o + 2), BitConverter.ToUInt16(b, o + 4)) / 65535f;
                for (int i = 0; i < n; i++, o += 3) { var v = new Vector3((sbyte)b[o], (sbyte)b[o + 1], (sbyte)b[o + 2]); s.N[i] = v == Vector3.Zero ? Vector3.Up : v.Normalized(); }
                for (int i = 0; i < n; i++, o += 4) s.Uv[i] = new Vector2(BitConverter.ToUInt16(b, o), BitConverter.ToUInt16(b, o + 2)) / 65535f;
                for (int i = 0; i < n; i++) s.Data[i * 3 + 2] = b[o++]; for (int q = 0; q < 2; q++) for (int i = 0; i < n; i++, o += 3) s.Data[i * 3 + q] = b[o] + b[o + 1] * 256 + b[o + 2] * 65536;
                for (int l = 0; l < lods; l++) { float e = F(); int m = I(); var u = MemoryMarshal.Cast<byte, ushort>(b.AsSpan(o, m * 2)); var ix = new int[m]; for (int i = 0; i < m; i += 3) { ix[i] = u[i]; ix[i + 1] = u[i + 2]; ix[i + 2] = u[i + 1]; } o += m * 2; s.Lods.Add((e, ix)); } list.Add(s);
            }
            neonHard = MemoryMarshal.Cast<byte, Vector3>(b.AsSpan(o, hard * 36)).ToArray(); neon = list;
        }
        /// <summary>Pose les blocs et leurs volumes durs.</summary>
        void NeonRaise()
        {
            if (neon == null) return; int kind = Art.Rich ? 1 : 0; var paint = neonPaint[kind]; if (paint == null) { paint = neonPaint[kind] = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/shaders/neon.gdshader") }; paint.SetShaderParameter("tex_color", GD.Load<TextureLayered>(Art.Rich ? "res://assets/neon_color.jpg" : "res://assets/neon_low.jpg")); paint.SetShaderParameter("rich", (float)kind); } if (Art.Rich) Art.Lamps(paint);
            const Mesh.ArrayFormat form = (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift); // le moteur Compatibility lit mal les octets
            var root = new Node3D { Name = "Neon", Position = new Vector3(Map.Neon.Center.X, City.Bed(Map.Neon.Center, out _) + .045f, -Map.Neon.Center.Z) }; AddChild(root); foreach (var s in neon)
            {
                var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = s.P; a[(int)Mesh.ArrayType.Normal] = s.N; a[(int)Mesh.ArrayType.TexUV] = s.Uv; a[(int)Mesh.ArrayType.Custom0] = s.Data; a[(int)Mesh.ArrayType.Index] = s.Lods[0].Ix; var far = new Godot.Collections.Dictionary(); for (int l = 1; l < s.Lods.Count; l++) far[s.Lods[l].Err * .5f] = s.Lods[l].Ix;
                var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a, null, far, form); m.SurfaceSetMaterial(0, paint); root.AddChild(new MeshInstance3D { Mesh = m, CastShadow = Art.Rich ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = Art.Rich ? 0 : 1100 });
            }
            var shape = new ConcavePolygonShape3D { BackfaceCollision = true }; shape.SetFaces(neonHard); var body = new StaticBody3D { Name = "NeonWalls", CollisionLayer = U.World, CollisionMask = 0 }; body.AddChild(new CollisionShape3D { Shape = shape }); root.AddChild(body); neon = null; neonHard = null;
        }
        /// <summary>Lampadaires au bord de l'avenue : deux par pâté de maisons et par trottoir.</summary>
        void NeonLamps()
        {
            foreach (var (a, b) in new[] { (-148f, -106f), (-94f, -54f), (-46f, -6f), (2f, 42f), (51f, 88f), (98f, 137f) }) foreach (float x in new[] { a + 9, b - 9 }) { var c = Map.Neon.Center; float y = City.Bed(c, out _); lamps.Add(new LampPost { Foot = new Vector3(c.X + x, y, c.Z + 4.9f), Dir = South }); lamps.Add(new LampPost { Foot = new Vector3(c.X + x, y, c.Z - 7.7f), Dir = North }); }
            { var c = Map.Neon.Center; float y = City.Bed(c, out _); foreach (var (x, z) in new[] { (60f, -19f), (76f, -19f), (60f, -31f), (76f, -31f), (60f, -41f), (76f, -41f), (12f, -24f), (30f, -24f), (12f, -36f), (30f, -36f), (22f, -47f) }) lamps.Add(new LampPost { Foot = new Vector3(c.X + x, y, c.Z + z), Dir = North, Bare = true }); }
        }
    }
}
