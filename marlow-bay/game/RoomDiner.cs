using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Restauration rapide « Big Gull » : mobilier préparé par tools/assets/diner.py (auteur et licence : README).</summary>
    public sealed partial class Room
    {
        static Dictionary<string, (ArrayMesh M, Vector3 Size)> pieces; Dictionary<string, List<Transform3D>> laid;
        static void Pieces()
        {
            if (pieces != null) return; var all = new Dictionary<string, (ArrayMesh, Vector3)>(); var b = FileAccess.GetFileAsBytes("res://assets/diner.bin"); int o = 4; int I() { int v = BitConverter.ToInt32(b, o); o += 4; return v; } var tex = GD.Load<Texture2D>("res://assets/diner_color.jpg");
            var skin = new StandardMaterial3D { AlbedoTexture = tex, Roughness = .55f, CullMode = BaseMaterial3D.CullModeEnum.Disabled }; var lit = new StandardMaterial3D { AlbedoTexture = tex, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
            for (int n = I(); n > 0; n--)
            {
                int c = b[o++]; string name = System.Text.Encoding.ASCII.GetString(b, o, c); o += c; var f = MemoryMarshal.Cast<byte, float>(b.AsSpan(o, 12)); var size = new Vector3(f[0], f[1], f[2]); o += 12; var m = new ArrayMesh(); for (int s = 0; s < 2; s++)
                {
                    int v = I(), t = I(); if (t == 0) continue; var q = MemoryMarshal.Cast<byte, float>(b.AsSpan(o, v * 32)); o += v * 32; var ix = MemoryMarshal.Cast<byte, ushort>(b.AsSpan(o, t * 2)); o += t * 2; var p = new Vector3[v]; var nr = new Vector3[v]; var uv = new Vector2[v]; for (int i = 0; i < v; i++) { p[i] = new(q[i * 8], q[i * 8 + 1], q[i * 8 + 2]); nr[i] = new(q[i * 8 + 3], q[i * 8 + 4], q[i * 8 + 5]); uv[i] = new(q[i * 8 + 6], q[i * 8 + 7]); }
                    var tri = new int[t]; for (int i = 0; i < t; i += 3) { tri[i] = ix[i]; tri[i + 1] = ix[i + 2]; tri[i + 2] = ix[i + 1]; } var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = p; a[(int)Mesh.ArrayType.Normal] = nr; a[(int)Mesh.ArrayType.TexUV] = uv; a[(int)Mesh.ArrayType.Index] = tri; m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); m.SurfaceSetMaterial(m.GetSurfaceCount() - 1, s == 0 ? skin : lit);
                }
                all[name] = (m, size);
            }
            pieces = all;
        }
        /// <summary>Pose une pièce tournée vers `dir` ; solide si on le demande.</summary>
        void Lay(string name, float x, float z, Vector3 dir, float y = 0, bool hard = true)
        {
            var (_, s) = pieces[name]; if (!laid.TryGetValue(name, out var l)) laid[name] = l = new(); l.Add(new Transform3D(Basis.LookingAt(-dir, Vector3.Up), V(x, z, y))); if (hard) Solid(V(x, z, y + s.Y * .5f), Mathf.Abs(dir.X) > .5f ? new Vector3(s.Z, s.Y, s.X) : s);
        }
        void BigGull()
        {
            Pieces(); laid = new(); const int blue = 0x1E566F, coral = 0xE85C3C; Shell(14, 14, 3.5f, Tiles(0xD9D5CB), Paint(0xF0E9DC), blue); aisle = 0; kitchen = V(0, -5.9f); Waits = true; foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Lamp(a * 3.4f, 2.7f, b * 3f, 9, 1.35f, 0xFFF2DC);
            // Comptoir, caisses, cuisine et panneaux du menu.
            foreach (int a in new[] { -1, 1 }) { Put(a * 3.6f, -5, S, () => k.Counter(4.6f, .6f, blue, 0xE8E4DA), 4.6f, 1.1f, .6f); for (int i = 0; i < 3; i++) Lay("board" + (i + 1), a * 3.6f + (i - 1) * .95f, -6.9f, S, 1.75f, false); }
            k.In(V(0, -6.96f), S, () => { foreach (int a in new[] { -1, 1 }) k.Box(new Vector3(a * .5f, 1.1f, .02f), new Vector3(.94f, 1.9f, .05f), new Ink(0xC9CED1, Surf.Steel, .8f, .85f)); }); Lay("till", -4.9f, -5, N, 1.08f, false); Lay("till", -2.8f, -5, N, 1.08f, false); Lay("pay", -4.45f, -4.9f, S, 1.08f, false); Lay("pay", -2.35f, -4.9f, S, 1.08f, false); Lay("bag", -3.6f, -4.95f, S, 1.08f, false);
            Lay("tray", 2.2f, -5, S, 1.08f, false); Lay("tray", 2.9f, -5, S, 1.08f, false); Lay("bag", 4.2f, -5, S, 1.08f, false); Lay("bag", 4.6f, -5.05f, S, 1.08f, false); k.In(V(5.4f, -5), S, () => k.Tube(new Vector3(0, 1.08f, 0), new Vector3(0, 1.62f, 0), .025f, .025f, MeshKit.Metal(0x2D3338), 8)); Lay("queue", 5.4f, -5, S, 1.6f, false); Lay("rack", 6.2f, -3.2f, O);
            // Bornes de commande contre le mur de gauche.
            foreach (float z in new[] { -2.7f, -1.5f }) Lay("kiosk", -6.6f, z, E); k.In(V(-6.96f, -2.1f, 2.6f), E, () => k.Box(Vector3.Zero, new Vector3(2.4f, .34f, .06f), new Ink(coral, Surf.Plain, .6f, 0, true)));
            // Banquettes à droite, tables à gauche, comptoirs hauts devant les vitrines.
            foreach (float z in new[] { -.6f, 2.7f }) { Lay("wide", 4.7f, z, S); foreach (int e in new[] { -1, 1 }) { var face = e < 0 ? S : N; Lay("sofa", 4.7f, z + e * .82f, face); foreach (int q in new[] { -1, 1 }) Seat(4.7f + q * .36f, z + e * .74f, face, -1, 0, V(4.7f + q * .36f, z + e * .16f, .76f), -e * q); } Lay("lamp", 4.7f, z, S, H - 1.22f, false); }
            foreach (float z in new[] { .5f, 3 }) { Lay("table", -4.3f, z, S); foreach (int e in new[] { -1, 1 }) { var face = e < 0 ? S : N; Lay(z < 1 ? "chair" : "round", -4.3f, z + e * .72f, face, 0, false); Seat(-4.3f, z + e * .7f, face, -1, 0, V(-4.3f, z + e * .15f, .76f), -e); } Lay("lamp", -4.3f, z, S, H - 1.22f, false); }
            foreach (int a in new[] { -1, 1 }) { Lay("bar", a * 4.2f, 6.35f, N); for (int i = 0; i < 3; i++) { float x = a * 4.2f + (i - 1) * .85f; Lay("stool", x, 5.7f, S, 0, false); Seat(x, 5.72f, S, -1, 0, V(x, 6.2f, 1.02f)); Chairs[^1].At += Vector3.Up * .2f; } }
            k.In(V(-6.96f, 2, 1.9f), E, () => k.Picture(1.4f, .9f, seed)); k.In(V(6.96f, 1, 1.9f), O, () => k.Picture(1.4f, .9f, seed + 2)); Put(-6.3f, 4.6f, S, () => k.Plant(1.6f, seed), .5f, 1, .5f);
            foreach (var (name, l) in laid) { var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = pieces[name].M, InstanceCount = l.Count }; for (int i = 0; i < l.Count; i++) mm.SetInstanceTransform(i, l[i]); AddChild(new MultiMeshInstance3D { Name = "Lot_" + name, Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); }
            AddChild(new Label3D { Text = "BIG GULL BURGERS", Font = Ui.Bold, FontSize = 72, PixelSize = .005f, Modulate = Art.Rgb(coral), OutlineSize = 0, Position = V(0, -6.85f, 2.75f), Shaded = false }); AddChild(new Label3D { Text = "ORDER HERE", Font = Ui.Bold, FontSize = 56, PixelSize = .005f, OutlineSize = 0, Position = V(-6.9f, -2.1f, 2.6f), Rotation = new Vector3(0, Mathf.Pi / 2, 0) }); laid = null;
            Work(-4.9f, -5.75f, S, Job.Bartender, "use", -2.8f, -5.75f); Work(2.6f, -6.1f, S, Job.Cook, "pick", 4.8f, -6.1f, false); Work(0, -5.9f, S, Job.Bartender, "idle5", meets: false, waits: true); Do(V(-5.4f, -4.4f), "ORDER", () => inn.Counter(Clerk), 1.1f); Do(V(-5.7f, -2.1f), "ORDER", () => inn.Counter(Clerk), 1.1f); Idle(-5.6f, -1.4f, O, "use"); Idle(-1.4f, -3.8f, N); Idle(1.6f, -3.9f, N, "phone"); Music("cafe", .14f);
        }
    }
}
