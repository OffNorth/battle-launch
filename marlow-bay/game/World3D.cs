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
            var w = new World3D { City = c, Name = "World" }; parent.AddChild(w); w.Raise(); return w;
        }
        void Raise() { BuildGround(); BuildRoads(); BuildDocks(); BuildSignals(); foreach (var b in City.Blocks) chunks.Add(new Chunk { B = b, Far = Far(b, this) }); }
        /// <summary>Reconstruit tout le décor quand on change de jeu de matériaux dans les réglages.</summary>
        public void Rebuild() { foreach (var c in chunks) if (c.Near != null) BlockUnloaded?.Invoke(c.B); chunks.Clear(); foreach (var n in GetChildren()) { RemoveChild(n); n.QueueFree(); } Raise(); }
        /// <summary>Assembleur pour le décor posé sur le sol plat de la ville.</summary>
        static MeshKit Kit() => new() { Skin = Art.City };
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

        void Body(Node3D g, Mesh m) { var body = new StaticBody3D { CollisionLayer = U.World, CollisionMask = 0 }; body.AddChild(new CollisionShape3D { Shape = m.CreateTrimeshShape() }); g.AddChild(body); }
        void BuildGround()
        {
            float E = City.EastEdge, N = City.NorthEdge; float[] xs = { -2200, -860, -800, -5, E + 5, City.LandMaxX, City.LandMaxX + 100, 3600 }, zs = { -2000, -260, -200, City.LandMinZ, -5, N + 5, City.LandMaxZ, 1600, 1660, 3600 }; var k = new MeshKit();
            for (int i = 0; i < 7; i++) for (int j = 0; j < 9; j++)
            {
                if (i == 3 && j == 4 || i == 2 && j >= 2 && j <= 6) continue; Vector3 V(int a, int b) => new(xs[a], City.GroundHeight(new P2(xs[a], zs[b])), zs[b]); k.Quad(V(i, j), V(i, j + 1), V(i + 1, j + 1), V(i + 1, j), Art.Uv(0xC8B386));
            }
            var g = k.Spawn("Ground", this, false); Body(g, g.Mesh); BuildHills(); BuildRiver();
            // Sol de la ville, interrompu par la rivière ; chaque avenue la franchit sur un pont.
            float r0 = City.RiverRow * 100 + 8.5f, r1 = r0 + 83; var solids = new List<(Vector3, Vector3)> { (new Vector3(E * .5f, -1, (r0 - 5) * .5f), new Vector3(E + 10, 2, r0 + 5)), (new Vector3(E * .5f, -1, (r1 + N + 5) * .5f), new Vector3(E + 10, 2, N + 5 - r1)) };
            for (int i = 0; i <= City.BlocksX; i++) solids.Add((new Vector3(i * 100, -2.9f, r0 + 41.5f), new Vector3(17, 5.8f, 83))); Solids(this, solids);
            sea = new MeshInstance3D { Name = "Sea", Mesh = new PlaneMesh { Size = new Vector2(5000, 5000), Material = Art.Water }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off }; AddChild(sea);
        }
        /// <summary>Sentier qui monte de la ville au mât de Beacon Ridge.</summary>
        static readonly P2[] Trail = { new(-5, 700), new(-150, 700), new(-240, 730), new(-290, 780), new(-300, 850), new(-350, 905), new(-430, 900) };
        static float TrailDistance(P2 p) { float best = 999; for (int i = 0; i + 1 < Trail.Length; i++) { var d = Trail[i + 1] - Trail[i]; var q = p - Trail[i]; float t = Mathf.Clamp((q.X * d.X + q.Z * d.Z) / (d.X * d.X + d.Z * d.Z), 0, 1); best = Mathf.Min(best, P2.Distance(p, Trail[i] + d * t)); } return best; }
        void BuildHills()
        {
            var r = new Rng(91); var trunks = new List<(Vector3, Vector3)>();
            for (int strip = 0; strip < 6; strip++)
            {
                var k = new MeshKit(); int z0 = strip * 15;
                for (int i = 0; i < 40; i++) for (int j = z0; j < z0 + 15; j++)
                {
                    Vector3 V(int a, int b) => new(Mathf.Min(City.X0 + a * City.Cell, -5), City.Node(a, b), City.Z0 + b * City.Cell); Vector3 a = V(i, j), b = V(i, j + 1), c = V(i + 1, j + 1), d = V(i + 1, j); float slope = Mathf.Max(Mathf.Abs(c.Y - a.Y), Mathf.Abs(b.Y - d.Y)) / 28, low = Mathf.Min(Mathf.Min(a.Y, b.Y), Mathf.Min(c.Y, d.Y));
                    int tone = low < -.1f || c.X < City.LandMinX + 40 || a.Z < City.LandMinZ + 20 || c.Z > City.LandMaxZ - 20 ? 0xC8B386 : slope > .34f ? 0x9A8E78 : low > 48 ? 0x9CA67E : r.Pick(new[] { 0x6E9150, 0x688A4B, 0x749757 }); var u = Art.Uv(tone); k.Quad(a, b, c, c, u); k.Quad(a, c, d, d, u);
                }
                Body(this, k.Spawn("Hills" + strip, this, false).Mesh);
                for (int half = 0; half < 2; half++)
                {
                    var t = new MeshKit(); for (int q = 0; q < 34; q++)
                    {
                        var p = new P2(r.Range(-390f, -20f) - half * 360, City.Z0 + (z0 + r.Range(0f, 15f)) * City.Cell); float y = City.GroundHeight(p); if (y < .5f && p.X < -60 || !City.OnLand(p) || TrailDistance(p) < 7 || P2.Distance(p, new P2(-430, 900)) < 26) continue; var at = new Vector3(p.X, y - .1f, p.Z);
                        if (q % 5 == 0) { float s = r.Range(.6f, 1.7f); t.Ball(at, new Vector3(s * 1.3f, s, s), 0x8E8778, 6); } else if (y > 14 && t.Rich) { t.Conifer(at, r); trunks.Add((at + Vector3.Up * 1.5f, new Vector3(.4f, 3, .4f))); } else if (y > 14) { t.Tube(at, at + Vector3.Up * 1.4f, .16f, .14f, 0x6B4E36, 5, false); for (int l = 0; l < 3; l++) t.Tube(at + Vector3.Up * (1.1f + l * 1.5f), at + Vector3.Up * (3.3f + l * 1.5f), 1.9f - l * .5f, .05f, l % 2 == 0 ? 0x3E6B41 : 0x467548, 7, false); trunks.Add((at + Vector3.Up * 1.5f, new Vector3(.4f, 3, .4f))); } else { t.Tree(at, false, r); trunks.Add((at + Vector3.Up * 1.5f, new Vector3(.4f, 3, .4f))); }
                    }
                    t.Spawn("Woods", this).VisibilityRangeEnd = 900;
                }
            }
            var w = new MeshKit(); var dirt = Art.Uv(0xB59B6E); for (int i = 0; i + 1 < Trail.Length; i++)
            {
                var d = Trail[i + 1] - Trail[i]; float len = P2.Distance(Trail[i], Trail[i + 1]); var u = d * (1 / len); var n = new P2(-u.Z, u.X); Vector3 V(float s, float o) { var p = Trail[i] + u * s + n * o; return new Vector3(p.X, City.GroundHeight(p) + .07f, p.Z); }
                for (float s = -1; s < len + 1; s += 2.5f) for (int o = -1; o < 1; o++) { float e = Mathf.Min(s + 2.5f, len + 1); w.Quad(V(s, (o + 1) * 2.6f), V(e, (o + 1) * 2.6f), V(e, o * 2.6f), V(s, o * 2.6f), dirt); }
            }
            float top = City.GroundHeight(new P2(-430, 900)); var m = new Vector3(-430, top, 912); m.Y = City.GroundHeight(new P2(m.X, m.Z)); for (int s = 0; s < 3; s++) { float g = s * Mathf.Tau / 3; w.Tube(m + new Vector3(Mathf.Cos(g) * 2.2f, -1, Mathf.Sin(g) * 2.2f), m + Vector3.Up * 34, .16f, .08f, 0xD9552B, 5, false); } for (int y = 4; y < 30; y += 5) w.Tube(m + Vector3.Up * y, m + Vector3.Up * (y + .25f), 2.1f * (1 - y / 34f), 2.1f * (1 - y / 34f), 0xF1ECE0, 6); w.Ball(m + Vector3.Up * 34.4f, Vector3.One * .5f, 0xFF4433, 6, true); w.Box(m + new Vector3(7, .9f, -2), new Vector3(3.4f, 2.6f, 2.8f), 0xC9CED1); trunks.Add((m + new Vector3(7, .9f, -2), new Vector3(3.4f, 2.6f, 2.8f))); trunks.Add((m + Vector3.Up * 5, new Vector3(2.4f, 12, 2.4f)));
            w.Spawn("Trail", this, false); Solids(this, trunks);
        }
        void BuildRiver()
        {
            var bed = new MeshKit(); float z = City.RiverRow * 100 + 8.5f; int mud = 0x7A7458, bank = 0x6E9150;
            for (int i = 0; i < City.BlocksX; i++)
            {
                float x0 = i * 100 + 8.5f, x1 = x0 + 83, e = 4.62f / .3f; void Slope(float za, float ya, float zb, float yb, int c) => bed.Quad(new Vector3(x0, ya, za), new Vector3(x0, yb, zb), new Vector3(x1, yb, zb), new Vector3(x1, ya, za), Art.Uv(c));
                float m = 4.2f, ym = .12f - m * .3f; Slope(z, .12f, z + m, ym, bank); Slope(z + m, ym, z + e, -4.5f, mud); Slope(z + e, -4.5f, z + 83 - e, -4.5f, mud); Slope(z + 83 - e, -4.5f, z + 83 - m, ym, mud); Slope(z + 83 - m, ym, z + 83, .12f, bank);
            }
            var g = bed.Spawn("River", this, false); Body(g, g.Mesh); var rails = new List<(Vector3, Vector3)>();
            for (int i = 0; i <= City.BlocksX; i++)
            {
                var k = Kit(); float x = i * 100; foreach (int s in new[] { -1, 1 })
                {
                    if (i == 0 && s < 0 || i == City.BlocksX && s > 0) continue; float px = x + s * 8.3f; k.Box(new Vector3(px, -2.2f, z + 41.5f), new Vector3(.5f, 4.6f, 83), 0xA59E8E); k.Box(new Vector3(px, .95f, z + 41.5f), new Vector3(.22f, .14f, 72), 0xE8E1D0); for (float p = 6; p < 78; p += 6) k.Box(new Vector3(px, .5f, z + p), new Vector3(.2f, .9f, .2f), 0xE8E1D0); foreach (float p in new[] { 27f, 41.5f, 56f }) k.Tube(new Vector3(px + s * .26f, -1.6f, z + p), new Vector3(px + s * .3f, -1.6f, z + p), 4.2f, 4.2f, 0x2A2E30, 14); rails.Add((new Vector3(px, .5f, z + 41.5f), new Vector3(.25f, 1, 72)));
                }
                k.Spawn("Bridge" + i, this, false);
            }
            Solids(this, rails);
        }
        void BuildDocks()
        {
            float E = City.EastEdge; foreach (var d in City.BoatDocks)
            {
                var k = new MeshKit(); float z = d.Z - 5; k.Box(new Vector3(E + 85, .1f, z), new Vector3(40, .25f, 4), 0x9A7B55);
                for (float x = E + 70; x <= E + 104; x += 8) foreach (float s in new[] { -1.8f, 1.8f }) k.Tube(new Vector3(x, -5, z + s), new Vector3(x, 1, z + s), .16f, .16f, 0x6B4E36, 6);
                k.Spawn("Dock", this); Solids(this, new List<(Vector3, Vector3)> { (new Vector3(E + 85, .1f, z), new Vector3(40, .25f, 4)) });
            }
        }
        /// <summary>Le bloc de rivière n'a que ses trottoirs ; les autres sont pleins.</summary>
        static void Plate4(MeshKit k, float x, float z, int c) { k.Flat(x + 5, z + 5, x + 95, z + 8.5f, Plate, c); k.Flat(x + 5, z + 91.5f, x + 95, z + 95, Plate, c); k.Flat(x + 5, z + 8.5f, x + 8.5f, z + 91.5f, Plate, c); k.Flat(x + 91.5f, z + 8.5f, x + 95, z + 91.5f, Plate, c); }
        static Node3D Far(Block b, Node3D parent)
        {
            var k = Kit(); k.Bevel = 0; float x = b.I * 100, z = b.J * 100; if (b.District == District.River) Plate4(k, x, z, 0xA8A498); else k.Flat(x + 5, z + 5, x + 95, z + 95, Plate, PlateColor(b.District)); foreach (var l in b.Lots) if (!l.Open && l.Kind != LotKind.Gas) k.Building(new Vector3(l.Center.X, Plate, l.Center.Z), l.W, l.D, l.H, l.Style, 0x8C8F90); return k.Spawn("Far" + b.Id, parent, false);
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
