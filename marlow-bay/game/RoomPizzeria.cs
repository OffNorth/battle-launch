using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Nonna Lucia, la pizzeria de Little Verona : la vraie salle du modèle (salle à manger, comptoir, cuisine) et, derrière les vitres, sa rue, plus ou moins claire selon l'heure.
    /// Repère du modèle : x vers l'est (la rue), z vers le sud ; la pièce est tournée d'un quart de tour. Auteur et licence : README.
    /// </summary>
    public sealed partial class Room
    {
        readonly List<ShaderMaterial> views = new(); const float Sill = .07f;
        /// <summary>Du modèle à la pièce : la rue passe de +x à +z, le nord à droite.</summary>
        static Vector3 Lucia(float x, float z, float y = 0) => new(-(z + 18.6f), y, x + 25.3f);
        void NonnaLucia()
        {
            W = 4.8f; D = 18.6f; H = 3.5f; aisle = 0; kitchen = Lucia(-24.3f, -19.55f); Waits = true; Fill3 = new(.84f, .83f, .82f); Bright = .58f; day = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
            var root = new Node3D { Name = "Lucia", Transform = new Transform3D(new Basis(new Vector3(0, 0, 1), Vector3.Up, new Vector3(-1, 0, 0)), Lucia(0, 0, -Sill)) }; AddChild(root); var glass = World3D.VeronaPaint("glass"); var warm = World3D.VeronaPaint("", true); var wall = (ShaderMaterial)World3D.VeronaPaint("", true); var net = (ShaderMaterial)World3D.VeronaPaint("net", true); views.Add(wall); views.Add(net);
            foreach (var name in new[] { "inner", "inner-glass", "cell01", "cell01-glass", "cell11", "cell11-net", "ground", "street" }) if (World3D.Brick.TryGetValue(name, out var m)) root.AddChild(new MeshInstance3D { Name = name.Replace('-', '_'), Mesh = m, MaterialOverride = name.EndsWith("glass") ? glass : name.EndsWith("net") ? net : name == "inner" ? warm : wall, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            AddChild(new MeshInstance3D { Name = "Sky", Mesh = new QuadMesh { Size = new Vector2(420, 90), Material = day }, Position = V(0, 150, 20), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            // Murs du modèle, sol lisse, vitrine et meubles solides.
            var faces = new Vector3[World3D.BrickWalls.Length]; for (int i = 0; i < faces.Length; i++) faces[i] = root.Transform * World3D.BrickWalls[i]; if (faces.Length > 0) walls.AddChild(new CollisionShape3D { Shape = new ConcavePolygonShape3D { Data = faces, BackfaceCollision = true } });
            Solid(V(0, 0, -.25f), new Vector3(W + 2, .5f, D + 4), true); Solid(V(0, 0, H + .25f), new Vector3(W + 2, .5f, D + 2), true); foreach (int a in new[] { -1, 1 }) Solid(V(a * (W * .5f + .2f), 0, H * .5f), new Vector3(.4f, H, D + 1), true); Solid(V(0, D * .5f + .2f, H * .5f), new Vector3(W + 1, H, .4f), true); Solid(V(0, -D * .5f - .3f, H * .5f), new Vector3(W + 1, H, .4f), true);
            foreach (var (lo, hi) in World3D.BrickBoxes) { Vector3 a = root.Transform * lo, b = root.Transform * hi; Solid((a + b) * .5f, (b - a).Abs()); }
            foreach (var (x, e) in new[] { (-17.3f, 1.25f), (-20.3f, 1.25f), (-23.2f, 1.1f), (-28.6f, 1.2f) }) { var p = Lucia(x, -18.6f, 2.9f); Lamp(p.X, p.Y, p.Z, 7, e * .85f, 0xFFF0DC); }
            // Deux rangées de banquettes, dos à dos, deux couverts par banquette.
            foreach (float row in new[] { -16.97f, -20.19f }) foreach (var (x, face) in new[] { (-16.5f, N), (-17.95f, S), (-18.8f, N), (-20.25f, S) }) foreach (int q in new[] { 0, 1 })
            {
                bool south = row > -18.6f; float z = row + (south ? 1 : -1) * (q == 0 ? -.34f : .36f); var at = Lucia(x, z); int turn = (face == N ? 1 : -1) * (south ? 1 : -1); var t = Lucia(x + (face == N ? -.55f : .55f), z, .83f); Seat(at.X, at.Z, face, -1, 0, t, turn * (q == 0 ? 1 : 2));
            }
            var c = Lucia(-24.35f, -17.7f); Work(c.X, c.Z, S, Job.Bartender, "use"); var c1 = Lucia(-28.2f, -18.15f); var c2 = Lucia(-26.6f, -18.15f); Work(c1.X, c1.Z, O, Job.Cook, "pick", c2.X, c2.Z, false); var c3 = Lucia(-29.6f, -19.1f); Work(c3.X, c3.Z, E, Job.Cook, "use", meets: false); Work(kitchen.X, kitchen.Z, S, Job.Bartender, "idle5", meets: false, waits: true);
            Do(Lucia(-22, -17.7f), "ORDER", () => inn.Counter(Clerk), 1.3f); var w1 = Lucia(-21.7f, -18.7f); Idle(w1.X, w1.Z, N, "look"); Music("cafe", .15f);
        }
        void Dusk(float sun) { foreach (var m in views) m.SetShaderParameter("dim", Mathf.Lerp(.09f, 1.35f, sun)); }
    }
}
