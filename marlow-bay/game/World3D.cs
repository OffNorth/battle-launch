using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Monde continu, sans écran de chargement. Chaque bloc a une version lointaine (volumes simples, toujours là) et une version
    /// détaillée avec collisions, construite à raison d'un bloc par pas quand le joueur approche.
    /// </summary>
    public sealed partial class World3D : Node3D
    {
        public const float Plate = .12f; public City City; public float Radius = 260;
        sealed class Chunk { public Block B; public Node3D Far, Near; }
        readonly List<Chunk> chunks = new(); readonly ArrayMesh[] signalMeshes = new ArrayMesh[3]; readonly MeshInstance3D[] signals = new MeshInstance3D[4]; MeshInstance3D sea;
        public event Action<Block> BlockLoaded, BlockUnloaded;

        public static World3D Create(City c, Node parent)
        {
            var w = new World3D { City = c, Name = "World" }; parent.AddChild(w); w.BuildGround(); w.BuildRoads(); w.BuildDocks(); w.BuildSignals(); foreach (var b in c.Blocks) w.chunks.Add(new Chunk { B = b, Far = Far(b, w) }); return w;
        }
        public void LoadAround(P2 p, float r) { foreach (var c in chunks) if (c.Near == null && P2.Distance(c.B.Center, p) < r) Load(c); }
        public void Refresh(P2 p, double time)
        {
            Chunk best = null; float bd = float.MaxValue;
            foreach (var c in chunks)
            {
                float d = P2.Distance(c.B.Center, p);
                if (c.Near != null) { if (d > Radius + 60) { BlockUnloaded?.Invoke(c.B); c.Near.QueueFree(); c.Near = null; c.Far.Visible = true; } } else if (d < Radius && d < bd) { bd = d; best = c; }
            }
            if (best != null) Load(best); sea.Position = new Vector3(p.X, City.SeaLevel, -p.Z); UpdateSignals(p, time);
        }
        void Load(Chunk c) { c.Near = Near(c.B, this); c.Far.Visible = false; BlockLoaded?.Invoke(c.B); }

        void BuildGround()
        {
            float[] xs = { -1800, City.LandMinX - 100, City.LandMinX, -5, City.EastEdge + 5, City.LandMaxX, City.LandMaxX + 100, 2800 }, zs = { -1800, City.LandMinZ - 100, City.LandMinZ, -5, 1005, City.LandMaxZ, City.LandMaxZ + 100, 2800 }; var k = new MeshKit();
            for (int i = 0; i < 7; i++) for (int j = 0; j < 7; j++)
            {
                if (i == 3 && j == 3) continue; Vector3 V(int a, int b) => new(xs[a], City.GroundHeight(new P2(xs[a], zs[b])), zs[b]); bool grass = i >= 2 && i <= 3 && j >= 2 && j <= 4; k.Quad(V(i, j), V(i, j + 1), V(i + 1, j + 1), V(i + 1, j), Art.Uv(grass ? 0x6E9150 : 0xE2CFA2));
            }
            var g = k.Spawn("Ground", this, false); var body = new StaticBody3D { CollisionLayer = U.World, CollisionMask = 0 }; body.AddChild(new CollisionShape3D { Shape = g.Mesh.CreateTrimeshShape() }); g.AddChild(body);
            Solids(this, new List<(Vector3, Vector3)> { (new Vector3(City.EastEdge * .5f, -1, 500), new Vector3(City.EastEdge + 10, 2, 1010)) });
            sea = new MeshInstance3D { Name = "Sea", Mesh = new PlaneMesh { Size = new Vector2(5000, 5000), Material = Art.Water }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off }; AddChild(sea);
        }
        void BuildDocks()
        {
            foreach (var d in City.BoatDocks)
            {
                var k = new MeshKit(); float z = d.Z - 5; k.Box(new Vector3(1185, .1f, z), new Vector3(40, .25f, 4), 0x9A7B55);
                for (float x = 1170; x <= 1204; x += 8) foreach (float s in new[] { -1.8f, 1.8f }) k.Tube(new Vector3(x, -5, z + s), new Vector3(x, 1, z + s), .16f, .16f, 0x6B4E36, 6);
                k.Spawn("Dock", this); Solids(this, new List<(Vector3, Vector3)> { (new Vector3(1185, .1f, z), new Vector3(40, .25f, 4)) });
            }
        }
        static Node3D Far(Block b, Node3D parent)
        {
            var k = new MeshKit(); float x = b.I * 100, z = b.J * 100; k.Flat(x + 5, z + 5, x + 95, z + 95, Plate, PlateColor(b.District)); foreach (var l in b.Lots) if (l.Kind != LotKind.Park && l.Kind != LotKind.Gas) k.Building(new Vector3(l.Center.X, Plate, l.Center.Z), l.W, l.D, l.H, l.Style, 0x8C8F90); return k.Spawn("Far" + b.Id, parent, false);
        }
        /// <summary>Collisions en repère de dessin ; les gros volumes cachent aussi ce qui est derrière eux.</summary>
        static void Solids(Node3D parent, List<(Vector3 c, Vector3 s)> boxes)
        {
            var body = new StaticBody3D { CollisionLayer = U.World, CollisionMask = 0 };
            foreach (var (c, s) in boxes)
            {
                var p = new Vector3(c.X, c.Y, -c.Z); body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = s }, Position = p });
                if (s.Y > 9 && s.X > 12) body.AddChild(new OccluderInstance3D { Occluder = new BoxOccluder3D { Size = s * new Vector3(.72f, .95f, .72f) }, Position = p });
            }
            parent.AddChild(body);
        }
        void UpdateSignals(P2 p, double t)
        {
            int bi = Mathf.Clamp(Mathf.FloorToInt(p.X / 100), 0, City.BlocksX - 1), bj = Mathf.Clamp(Mathf.FloorToInt(p.Z / 100), 0, City.BlocksZ - 1);
            for (int c = 0; c < 4; c++) { int i = bi + c % 2, j = bj + c / 2, s = Routes.IsGreen(i, j, true, t) ? 0 : Routes.IsGreen(i, j, false, t) ? 1 : 2; var at = new Vector3(i * 100, 0, -j * 100); if (signals[c].Position != at) { signals[c].Position = at; signals[c].ResetPhysicsInterpolation(); } signals[c].Mesh = signalMeshes[s]; }
        }
    }
}
