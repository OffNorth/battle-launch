using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Effets brefs : éclair de bouche, traînées, éclats, explosions. Tout est réutilisé, rien n'est créé pendant un échange de tirs.</summary>
    public sealed partial class Fx : Node3D
    {
        sealed class Streak { public MeshInstance3D M; public float T; } sealed class Spark { public CpuParticles3D P; public float T; } sealed class Ball { public MeshInstance3D M; public OmniLight3D L; public CpuParticles3D S, F; public float T = 9; }
        readonly List<Streak> streaks = new(); readonly List<Spark> sparks = new(); readonly List<Ball> balls = new(); MeshInstance3D flash; Mesh amber, green; OmniLight3D glow; float flashT; int nextStreak, nextSpark, nextBall; public int Shots, Blasts;
        static StandardMaterial3D Glowing(Color c, bool add = true) => new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = add ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix, AlbedoColor = c, CullMode = BaseMaterial3D.CullModeEnum.Disabled, DisableReceiveShadows = true };
        public static Fx Create(Node parent)
        {
            var f = new Fx { Name = "Fx" }; parent.AddChild(f); var off = GeometryInstance3D.ShadowCastingSetting.Off; var line = new BoxMesh { Size = new Vector3(.022f, .022f, 1), Material = Glowing(new Color(1, .86f, .5f, .75f)) };
            f.amber = line; f.green = new BoxMesh { Size = new Vector3(.05f, .05f, 1), Material = Glowing(new Color(.35f, 1, .55f, .9f)) };
            for (int i = 0; i < 14; i++) { var m = new MeshInstance3D { Mesh = line, Visible = false, CastShadow = off, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off }; f.AddChild(m); f.streaks.Add(new Streak { M = m }); }
            var bit = new BoxMesh { Size = Vector3.One * .035f, Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true } };
            for (int i = 0; i < 8; i++) { var p = new CpuParticles3D { Emitting = false, OneShot = true, Amount = 10, Lifetime = .45, Explosiveness = 1, Spread = 42, InitialVelocityMin = 1.5f, InitialVelocityMax = 4.5f, Gravity = Vector3.Down * 9, ScaleAmountMin = .5f, ScaleAmountMax = 1.4f, Mesh = bit, CastShadow = off }; f.AddChild(p); f.sparks.Add(new Spark { P = p }); }
            f.flash = new MeshInstance3D { Mesh = Star(), Visible = false, CastShadow = off, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off }; f.AddChild(f.flash); f.glow = new OmniLight3D { LightColor = new Color(1, .75f, .4f), OmniRange = 7, LightEnergy = 0, Visible = false }; f.AddChild(f.glow); return f;
        }
        static ArrayMesh Star()
        {
            var s = new SurfaceTool(); s.Begin(Mesh.PrimitiveType.Triangles); for (int i = 0; i < 6; i++) { float a = i * Mathf.Pi / 3; var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); var n = new Vector3(-d.Y, d.X, 0) * .035f; s.AddVertex(n); s.AddVertex(-n); s.AddVertex(d * .16f + Vector3.Forward * .06f); s.AddVertex(n * .8f); s.AddVertex(-n * .8f); s.AddVertex(d * .03f + Vector3.Forward * .34f); } var m = s.Commit(); m.SurfaceSetMaterial(0, Glowing(new Color(1, .8f, .42f, .9f))); return m;
        }
        /// <summary>Flocon de fumée : disque aux bords fondus, tourné vers la caméra.</summary>
        public static QuadMesh Flake() { var m = Glowing(Colors.White, false); m.VertexColorUseAsAlbedo = true; m.BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles; m.BillboardKeepScale = true; m.AlbedoTexture = new GradientTexture2D { Width = 48, Height = 48, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(.5f, .5f), FillTo = new Vector2(1, .5f), Gradient = new Gradient { Offsets = new[] { 0, .45f, 1f }, Colors = new[] { Colors.White, new Color(1, 1, 1, .5f), new Color(1, 1, 1, 0) } } }; return new QuadMesh { Size = Vector2.One, Material = m }; }
        public void Muzzle(Vector3 at, Vector3 dir, float size = 1) { Shots++; flash.Visible = true; flash.GlobalTransform = new Transform3D(Look(dir) * new Basis(Vector3.Back, Shots * 1.7f) * Basis.FromScale(Vector3.One * size), at); glow.Visible = true; glow.GlobalPosition = at; glow.LightEnergy = 3; flashT = .05f; }
        static Basis Look(Vector3 d) { d = d.Normalized(); return Basis.LookingAt(d, Mathf.Abs(d.Y) > .98f ? Vector3.Right : Vector3.Up); }
        public void Tracer(Vector3 a, Vector3 b, bool ray = false) { float l = a.DistanceTo(b); if (l < 1.5f) return; var s = streaks[nextStreak++ % streaks.Count]; s.M.Mesh = ray ? green : amber; var d = (b - a) / l; float len = Mathf.Min(l, 26); s.M.GlobalTransform = new Transform3D(Look(d) * Basis.FromScale(new Vector3(1, 1, len)), a + d * (l < 30 ? l * .5f : 6 + len * .5f)); s.M.Visible = true; s.T = .055f; }
        public void Puff(Vector3 at, Vector3 normal, Color c) { var s = sparks[nextSpark++ % sparks.Count]; s.P.GlobalPosition = at + normal * .03f; s.P.Direction = normal; s.P.Color = c; s.P.Restart(); s.P.Emitting = true; }
        /// <summary>Boule de feu et fumée ; `r` : rayon d'effet.</summary>
        public void Fire(Vector3 at, float r)
        {
            Blasts++; Ball b; if (balls.Count < 3)
            {
                var off = GeometryInstance3D.ShadowCastingSetting.Off; CpuParticles3D Cloud(int n, double life, float speed, float up, Color a, Color z, float size, bool add) { var g = new Gradient { Offsets = new[] { 0, .35f, 1f }, Colors = new[] { a, z, new Color(z, 0) } }; var m = Glowing(Colors.White, add); m.VertexColorUseAsAlbedo = true; m.BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles; m.BillboardKeepScale = true; m.AlbedoTexture = new GradientTexture2D { Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(.5f, .5f), FillTo = new Vector2(1, .5f), Gradient = new Gradient { Offsets = new[] { 0, .5f, 1f }, Colors = new[] { Colors.White, new Color(1, 1, 1, .55f), new Color(1, 1, 1, 0) } } }; var p = new CpuParticles3D { Emitting = false, OneShot = true, Amount = n, Lifetime = life, Explosiveness = .92f, Direction = Vector3.Up, Spread = 85, InitialVelocityMin = speed * .3f, InitialVelocityMax = speed, DampingMin = speed * .7f, DampingMax = speed, Gravity = Vector3.Up * up, ScaleAmountMin = size * .6f, ScaleAmountMax = size * 1.3f, ColorRamp = g, Mesh = new QuadMesh { Size = Vector2.One, Material = m }, CastShadow = off, EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = .8f, LocalCoords = false }; AddChild(p); return p; }
                b = new Ball { S = Cloud(20, 2.6, 6, 1.6f, new Color(.16f, .14f, .13f, .85f), new Color(.2f, .19f, .18f, .6f), 3.4f, false), F = Cloud(18, .75, 11, 1, new Color(1, .85f, .5f), new Color(1, .42f, .1f, .8f), 3, true), L = new OmniLight3D { LightColor = new Color(1, .65f, .3f), OmniRange = 26, LightEnergy = 0 } }; AddChild(b.L); balls.Add(b);
            }
            else b = balls[nextBall++ % balls.Count]; b.T = 0; foreach (var p in new[] { b.S, b.F }) { p.GlobalPosition = at + Vector3.Up * .6f; p.Scale = Vector3.One; p.Restart(); p.Emitting = true; } b.L.GlobalPosition = at + Vector3.Up * 2; b.L.Visible = true;
        }
        public override void _Process(double d)
        {
            float dt = (float)d; Fumes(dt); if (flashT > 0 && (flashT -= dt) <= 0) flash.Visible = glow.Visible = false; foreach (var s in streaks) if (s.T > 0 && (s.T -= dt) <= 0) s.M.Visible = false; foreach (var b in balls) if (b.T < 1) { b.T += dt; b.L.LightEnergy = 9 * Mathf.Max(0, 1 - b.T * 1.8f); if (b.T >= .6f) b.L.Visible = false; }
        }
    }
}
