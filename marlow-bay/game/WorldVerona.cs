using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Little Verona : les immeubles préparés par tools/assets/verona.py, posés autour des vraies rues du quartier. Les murs, les enseignes et les vitrines éclairées
    /// sont peints par verona.gdshader ; la salle de la pizzeria se voit depuis le trottoir et sert aussi de pièce. Origine du modèle : README.
    /// </summary>
    public sealed partial class World3D
    {
        public static readonly Dictionary<string, ArrayMesh> Brick = new(); public static Vector3[] BrickWalls { get; private set; } = Array.Empty<Vector3>(); public static readonly List<(Vector3 Lo, Vector3 Hi)> BrickBoxes = new();
        sealed class Cell1 { public string Name; public Vector3[] P, N; public Vector2[] Uv; public float[] Code; public List<(float Err, int[] Ix)> Lods = new(); }
        static List<Cell1> brick; static Vector3[] brickHard;
        /// <summary>Lit le modèle, hors du fil principal.</summary>
        void VeronaRead()
        {
            if (brickHard != null) return; var b = FileAccess.GetFileAsBytes("res://assets/verona.bin"); if (b.Length < 12 || b[2] != 'V') { GD.PushError("verona.bin illisible"); return; } int o = 4; int I() { int v = BitConverter.ToInt32(b, o); o += 4; return v; } float F() { float v = BitConverter.ToSingle(b, o); o += 4; return v; } Vector3[] Pts(int n) { var v = MemoryMarshal.Cast<byte, Vector3>(b.AsSpan(o, n * 12)).ToArray(); o += n * 12; return v; }
            var list = new List<Cell1>(); for (int k = I(); k > 0; k--)
            {
                int c = b[o++]; var s = new Cell1 { Name = System.Text.Encoding.ASCII.GetString(b, o, c) }; o += c; int n = I(), lods = I(); s.P = Pts(n); s.N = new Vector3[n]; for (int i = 0; i < n; i++, o += 3) { var v = new Vector3((sbyte)b[o], (sbyte)b[o + 1], (sbyte)b[o + 2]); s.N[i] = v == Vector3.Zero ? Vector3.Up : v.Normalized(); }
                s.Uv = MemoryMarshal.Cast<byte, Vector2>(b.AsSpan(o, n * 8)).ToArray(); o += n * 8; s.Code = new float[n]; for (int i = 0; i < n; i++, o += 2) s.Code[i] = BitConverter.ToUInt16(b, o);
                for (int l = 0; l < lods; l++) { float e = F(); int m = I(); var u = MemoryMarshal.Cast<byte, ushort>(b.AsSpan(o, m * 2)); var ix = new int[m]; for (int i = 0; i < m; i += 3) { ix[i] = u[i]; ix[i + 1] = u[i + 2]; ix[i + 2] = u[i + 1]; } o += m * 2; s.Lods.Add((e, ix)); } list.Add(s);
            }
            var hard = Pts(I() * 3); BrickWalls = Pts(I() * 3); int boxes = I(); var q = Pts(boxes * 2); for (int i = 0; i < boxes; i++) BrickBoxes.Add((q[i * 2], q[i * 2 + 1])); brick = list; brickHard = hard;
        }
        /// <summary>Peinture du modèle : murs, grilles et vitres. `view` : la rue vue depuis une salle, dont la clarté suit l'heure.</summary>
        public static Material VeronaPaint(string part, bool view = false)
        {
            if (part.EndsWith("glass")) return new StandardMaterial3D { Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(.62f, .72f, .76f, .16f), Roughness = .08f, Metallic = .1f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
            var m = new ShaderMaterial { Shader = GD.Load<Shader>(part.EndsWith("net") ? "res://game/shaders/verona_net.gdshader" : "res://game/shaders/verona.gdshader") }; m.SetShaderParameter("tex_color", GD.Load<TextureLayered>(Art.Rich ? "res://assets/verona_color.jpg" : "res://assets/verona_low.jpg")); m.SetShaderParameter("tex_lit", GD.Load<TextureLayered>("res://assets/verona_lit.png")); m.SetShaderParameter("tex_who", GD.Load<TextureLayered>("res://assets/verona_lit.png")); m.SetShaderParameter("shade", view ? 1f : .5f); m.SetShaderParameter("rich", Art.Rich && !view ? 1f : 0f); if (Art.Rich && !view) Art.Lamps(m); return m;
        }
        void VeronaRaise()
        {
            if (brick != null)
            {
                const Mesh.ArrayFormat form = (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift); foreach (var s in brick)
                {
                    var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = s.P; a[(int)Mesh.ArrayType.Normal] = s.N; a[(int)Mesh.ArrayType.TexUV] = s.Uv; a[(int)Mesh.ArrayType.Custom0] = s.Code; a[(int)Mesh.ArrayType.Index] = s.Lods[0].Ix; var far = new Godot.Collections.Dictionary(); for (int l = 1; l < s.Lods.Count; l++) far[s.Lods[l].Err * .5f] = s.Lods[l].Ix;
                    var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a, null, far, form); Brick[s.Name] = m;
                }
                brick = null;
            }
            if (Brick.Count == 0) return; var f = Map.Verona; var root = new Node3D { Name = "Verona", Position = U.V(f.Center, City.Pizzeria.Y) }; AddChild(root); Material wall = VeronaPaint(""), net = VeronaPaint("net"), glass = VeronaPaint("glass");
            foreach (var (name, m) in Brick) { if (name == "street") continue; bool inner = name.StartsWith("inner"), fine = name.Contains('-'); root.AddChild(new MeshInstance3D { Name = name.Replace('-', '_'), Mesh = m, MaterialOverride = name.EndsWith("glass") ? glass : name.EndsWith("net") ? net : wall, CastShadow = Art.Rich && !inner && !fine && name != "ground" ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = inner ? 0 : fine ? 320 : Art.Rich ? 0 : 1100 }); }
            // La salle meublée ne se dessine que de près : la distance se compte depuis son milieu.
            foreach (var part in new[] { "inner", "inner_glass" }) if (root.GetNodeOrNull<MeshInstance3D>(part) is { } r) r.VisibilityRangeEnd = Art.Rich ? 48 : 30;
            var shape = new ConcavePolygonShape3D { BackfaceCollision = true }; shape.SetFaces(brickHard); var body = new StaticBody3D { Name = "VeronaWalls", CollisionLayer = U.World, CollisionMask = 0 }; body.AddChild(new CollisionShape3D { Shape = shape }); root.AddChild(body);
        }
    }
}
