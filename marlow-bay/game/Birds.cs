using System;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Mouettes qui planent près de l'eau et pigeons qui picorent sur les trottoirs puis s'envolent quand on approche.
    /// Un seul dessin par espèce ; tout est recyclé autour du joueur.
    /// </summary>
    public sealed partial class Birds : Node3D
    {
        const int Gulls = 14, Doves = 18; struct Bird { public Vector3 At, Go; public float Phase, Span, Air, Hop; public int Flock; }
        readonly Bird[] gull = new Bird[Gulls], dove = new Bird[Doves]; readonly Rng rng = new(91); MultiMesh high, low; readonly Vector3[] flock = new Vector3[3]; readonly float[] seek = new float[3]; float time; Game g;

        public static Birds Create(Game g) { var b = new Birds { g = g, Name = "Birds", PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off }; g.AddChild(b); b.Build(); return b; }
        void Build()
        {
            var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/shaders/bird.gdshader") }; high = Set("Gulls", Gulls, Shape(new Color(.80f, .82f, .84f), new Color(.30f, .33f, .37f), .68f, .20f, .19f), m); low = Set("Doves", Doves, Shape(new Color(.20f, .22f, .26f), new Color(.11f, .12f, .15f), .33f, .15f, .15f), m);
            for (int i = 0; i < Gulls; i++) gull[i] = new Bird { Phase = rng.Value() * 6.28f, Span = rng.Range(9f, 34f), Air = rng.Range(11f, 30f) }; for (int i = 0; i < Doves; i++) dove[i] = new Bird { Phase = rng.Value() * 6.28f, Flock = i / 6 }; for (int i = 0; i < 3; i++) flock[i] = new Vector3(0, -999, 0);
        }
        MultiMesh Set(string name, int n, ArrayMesh shape, Material m)
        {
            shape.SurfaceSetMaterial(0, m); var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = shape, InstanceCount = n }; AddChild(new MultiMeshInstance3D { Name = name, Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(-Vector3.One * 5000, Vector3.One * 10000) }); return mm;
        }
        /// <summary>Corps fuselé, queue et deux ailes à deux segments, bec vers -z.</summary>
        static ArrayMesh Shape(Color body, Color tip, float wing, float length, float chord)
        {
            var s = new SurfaceTool(); s.Begin(Mesh.PrimitiveType.Triangles); void T(Vector3 a, Vector3 b, Vector3 c, Color k, Color l, Color q) { s.SetColor(k); s.AddVertex(a); s.SetColor(l); s.AddVertex(b); s.SetColor(q); s.AddVertex(c); }
            var d = new Color(body, 0); float r = length * .28f; Vector3 nose = new(0, 0, -length), tail = new(0, 0, length); for (int i = 0; i < 6; i++) { float a = i * Mathf.Tau / 6, b = (i + 1) * Mathf.Tau / 6; var p = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, -length * .15f); var q = new Vector3(Mathf.Cos(b) * r, Mathf.Sin(b) * r, -length * .15f); T(nose, p, q, d, d, d); T(tail, q, p, d, d, d); }
            T(tail * .7f, new Vector3(-chord * .5f, 0, length * 1.45f), new Vector3(chord * .5f, 0, length * 1.45f), d, d, d);
            foreach (int e in new[] { -1, 1 }) { Color m = new(body, wing * .5f), t = new(tip, wing); Vector3 a = new(0, r * .5f, -chord * .55f), b = new(0, r * .5f, chord * .5f), c = new(e * wing * .5f, r * .5f, -chord * .75f), f = new(e * wing * .5f, r * .5f, chord * .3f), w = new(e * wing, r * .5f, chord * .15f); T(a, c, b, d, m, d); T(b, c, f, d, m, m); T(c, w, f, m, t, m); }
            s.GenerateNormals(); return s.Commit();
        }
        static Transform3D Face(Vector3 at, Vector3 dir, float bank, float size) { dir.Y = Mathf.Clamp(dir.Y, -.6f, .6f); var b = Basis.LookingAt(dir.LengthSquared() < 1e-5f ? Vector3.Forward : dir.Normalized(), Vector3.Up); return new Transform3D((b * new Basis(Vector3.Back, bank)).Scaled(Vector3.One * size), at); }

        public void Tick(float dt, Vector3 me)
        {
            time += dt; var p = U.P(me); bool day = g.Clock.Hour > 5.5f && g.Clock.Hour < 20.5f && g.Weather.Rain < .5f; double shore = Map.Shore(p.X, p.Z); Visible = day; if (!day) return;
            // Les mouettes tournent au-dessus du point de rivage le plus proche ; loin de l'eau, il n'en reste que quelques-unes, très haut.
            bool sea = shore < 260; for (int i = 0; i < Gulls; i++)
            {
                ref var b = ref gull[i]; float turn = (i % 2 == 0 ? 1 : -1) * 6.5f / b.Span, a = b.Phase + time * turn; var mid = me + new Vector3(Mathf.Sin(b.Phase * 3 + time * .031f) * 48 + (sea ? (float)Mathf.Clamp(shore, -40, 90) * .5f : 0), b.Air + (sea ? 0 : 26), Mathf.Cos(b.Phase * 5 + time * .027f) * 48); if (b.At == Vector3.Zero || b.At.DistanceSquaredTo(mid) > 40000) b.At = mid; b.At = b.At.Lerp(mid, Mathf.Min(1, dt * .12f)); var at = b.At + new Vector3(Mathf.Cos(a), Mathf.Sin(time * .5f + b.Phase) * .07f, Mathf.Sin(a)) * b.Span; bool on = sea || i < 4;
                high.SetInstanceTransform(i, Face(at, new Vector3(-Mathf.Sin(a), Mathf.Cos(time * .5f + b.Phase) * .05f, Mathf.Cos(a)) * Mathf.Sign(turn), Mathf.Sign(turn) * -.35f, on ? 1 : .0001f)); high.SetInstanceCustomData(i, new Color(b.Phase, .12f + .5f * Mathf.Max(0, Mathf.Sin(time * .4f + b.Phase * 2)), 8.5f, 0));
            }
            for (int f = 0; f < 3; f++) if ((seek[f] -= dt) <= 0 && P2.Distance(U.P(flock[f]), p) > 70) { seek[f] = .5f; Settle(f, p); }
            for (int i = 0; i < Doves; i++)
            {
                ref var b = ref dove[i]; float near = b.At.DistanceTo(me); if (b.Air <= 0 && near < 4.2f) for (int k = 0; k < Doves; k++) if (dove[k].Flock == b.Flock && dove[k].Air <= 0) { ref var o = ref dove[k]; var away = o.At - me; away.Y = 0; o.Air = .01f; o.Go = away.Normalized().Rotated(Vector3.Up, rng.Range(-.7f, .7f)) * rng.Range(5.5f, 8f) + Vector3.Up * rng.Range(3f, 4.6f); seek[b.Flock] = 5; }
                float beat = 0; if (b.Air > 0) { b.Air += dt; beat = 1; b.Go.Y = Mathf.Max(.4f, b.Go.Y - dt * .7f); b.At += b.Go * dt; }
                else { b.Hop -= dt; if (b.Hop < 0) { b.Hop = rng.Range(.5f, 2.6f); b.Go = new Vector3(rng.Range(-1f, 1f), 0, rng.Range(-1f, 1f)); if (rng.Chance(.55f)) { var n = b.At + b.Go * .5f; if (n.DistanceTo(flock[b.Flock]) < 2.6f && Walkable(U.P(n))) { n.Y = U.GroundY(n) + .10f; b.At = n; } } } }
                bool peck = b.Air <= 0 && Mathf.Sin(time * 5 + b.Phase * 9) > .55f; var dir = b.Go; if (b.Air <= 0) dir.Y = peck ? -.55f * dir.Length() : 0; low.SetInstanceTransform(i, Face(b.At, dir, 0, b.Air > 9 || b.At.Y < -900 ? .0001f : 1)); low.SetInstanceCustomData(i, new Color(b.Phase, beat, 34, 0));
            }
        }
        static bool Walkable(P2 q) { var s = Map.Look(q); return s.Zone is Zone.Walk or Zone.Ground && Map.Shore(q.X, q.Z) > 4; }
        /// <summary>Un groupe se pose à portée de vue, hors de la chaussée et des bâtiments.</summary>
        void Settle(int f, P2 me)
        {
            float a = rng.Value() * Mathf.Tau, r = rng.Range(16f, 46f); var q = me + new P2(Mathf.Cos(a) * r, Mathf.Sin(a) * r); if (!Walkable(q) || City.DistrictAt(q) == District.Countryside) return; foreach (var l in g.City.Lots) if (!l.Open && P2.Distance(l.Center, q) < 60 && l.Contains(q, 2)) return;
            flock[f] = U.V(q, U.GroundY(q)); for (int i = 0; i < Doves; i++) if (dove[i].Flock == f) { ref var b = ref dove[i]; var at = q + new P2(rng.Range(-1.8f, 1.8f), rng.Range(-1.8f, 1.8f)); if (!Walkable(at)) at = q; b.At = U.V(at, U.GroundY(at) + .10f); b.Air = 0; b.Hop = rng.Value(); b.Go = new Vector3(rng.Range(-1f, 1f), 0, rng.Range(-1f, 1f)); }
        }
    }
}
