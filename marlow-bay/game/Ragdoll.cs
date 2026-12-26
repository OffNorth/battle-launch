using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Corps sans tonus : seize points reliés par des longueurs fixes, qui volent, heurtent, roulent et s'arrêtent. Le squelette suit les points.
    /// Tout est calculé ici, sans corps physique : quelques microsecondes par personne, et rien qui puisse exploser.
    /// </summary>
    public sealed class Ragdoll
    {
        const int N = 16, Hip = 0, Chest = 1, Neck = 2, Top = 3, ArmL = 4, ElbL = 5, HanL = 6, ArmR = 7, ElbR = 8, HanR = 9, LegL = 10, KneL = 11, FooL = 12, LegR = 13, KneR = 14, FooR = 15;
        /// <summary>Os porté par chaque point (le sommet du crâne n'en a pas).</summary>
        static readonly int[] Of = { 0, 2, 3, -1, 6, 7, 8, 10, 11, 12, 13, 14, 15, 17, 18, 19 };
        static readonly float[] Round = { .12f, .13f, .09f, .1f, .09f, .06f, .05f, .09f, .06f, .05f, .11f, .07f, .06f, .11f, .07f, .06f };
        /// <summary>Liens rigides : bassin, buste, colonne, bras et jambes.</summary>
        static readonly (int A, int B)[] Bars = { (Hip, LegL), (Hip, LegR), (LegL, LegR), (Chest, Neck), (Chest, ArmL), (Chest, ArmR), (ArmL, ArmR), (Neck, ArmL), (Neck, ArmR), (Hip, Chest), (Neck, Top), (ArmL, ElbL), (ElbL, HanL), (ArmR, ElbR), (ElbR, HanR), (LegL, KneL), (KneL, FooL), (LegR, KneR), (KneR, FooR) };
        /// <summary>Liens souples : le tronc plie et vrille un peu, puis résiste.</summary>
        static readonly (int A, int B)[] Soft = { (LegL, ArmL), (LegR, ArmR), (LegL, ArmR), (LegR, ArmL), (Hip, Neck) };
        /// <summary>Distances à ne pas franchir, en part de la longueur au repos : coudes, genoux, cou, et membres qui ne se traversent pas.</summary>
        static readonly (int A, int B, float K)[] Apart = { (ArmL, HanL, .42f), (ArmR, HanR, .42f), (LegL, FooL, .42f), (LegR, FooR, .42f), (Top, ArmL, .72f), (Top, ArmR, .72f), (Top, Chest, .86f), (Neck, KneL, .5f), (Neck, KneR, .5f), (KneL, KneR, .8f), (FooL, FooR, .7f), (ArmL, KneL, .36f), (ArmR, KneR, .36f) };
        readonly Vector3[] p = new Vector3[N], was = new Vector3[N], shown = new Vector3[N]; readonly float[] bars = new float[Bars.Length], soft = new float[Soft.Length], apart = new float[Apart.Length]; readonly float size; readonly People.Frame frame; float age, calm; Vehicle spare;
        /// <summary>Immobile : on peut se relever.</summary>
        public bool Still { get; private set; } public float Age => age; public Vector3 Hips => p[Hip]; public Vector3 Point(int k) => p[k]; /// <summary>Plus haute vitesse parmi les points, pour les essais.</summary>
        public float Pace; public Vector3 Drift => (p[Hip] - was[Hip] + p[Chest] - was[Chest]) * .5f;

        public Ragdoll(People.Frame f, float scale, Func<int, Vector3> joint, Vector3 speed, Vector3 spin, float dt, Vehicle spare)
        {
            frame = f; size = scale; this.spare = spare; for (int i = 0; i < N; i++) if (Of[i] >= 0) p[i] = joint(Of[i]); p[Top] = p[Neck] + (joint(People.Head) - p[Neck]).Normalized() * Rest(Neck, Top);
            for (int i = 0; i < Bars.Length; i++) bars[i] = Rest(Bars[i].A, Bars[i].B); for (int i = 0; i < Soft.Length; i++) soft[i] = Rest(Soft[i].A, Soft[i].B); for (int i = 0; i < Apart.Length; i++) apart[i] = Rest(Apart[i].A, Apart[i].B) * Apart[i].K; for (int i = 0; i < N; i++) { was[i] = p[i] - (speed + spin.Cross(p[i] - p[Hip])).LimitLength(45) * dt; shown[i] = p[i]; }
        }
        Vector3 Home(int i) => i == Top ? frame.Joint[People.Head] + Vector3.Up * .17f : frame.Joint[Of[i]]; float Rest(int a, int b) => (Home(a) - Home(b)).Length() * size;

        public void Step(Node3D n, float dt, IReadOnlyList<Vehicle> cars)
        {
            age += dt; Array.Copy(p, shown, N); float air = Mathf.Exp(-.12f * dt); for (int i = 0; i < N; i++) { var v = (p[i] - was[i]) * air; was[i] = p[i]; p[i] += v + Vector3.Down * (9.81f * dt * dt); }
            for (int k = 0; k < 10; k++)
            {
                for (int i = 0; i < Bars.Length; i++) Pull(Bars[i].A, Bars[i].B, bars[i], .5f); for (int i = 0; i < Soft.Length; i++) Pull(Soft[i].A, Soft[i].B, soft[i], .11f); for (int i = 0; i < Apart.Length; i++) if ((p[Apart[i].A] - p[Apart[i].B]).LengthSquared() < apart[i] * apart[i]) Pull(Apart[i].A, Apart[i].B, apart[i], .3f); if (k % 3 == 0) { Hinges(); }
            }
            float water = Map.WaterLevel(U.P(p[Hip])); bool wet = false; for (int i = 0; i < N; i++)
            {
                float g = U.GroundY(p[i]) + Round[i] * size; if (p[i].Y < g)
                {   // Le sol rend un peu du choc et freine le glissement : c'est ce frottement qui fait rouler le corps.
                    var v = p[i] - was[i]; float down = Mathf.Max(0, -v.Y); p[i].Y = Mathf.Min(g, p[i].Y + .25f); var flat = new Vector3(v.X, 0, v.Z); float len = flat.Length(), keep = len < 1e-6f ? 0 : Mathf.Max(0, len - .62f * (down + 9.81f * dt * dt)) / len; was[i] = p[i] - flat * keep - Vector3.Up * (down > .035f ? down * .16f : 0);
                }
                else if (p[i].Y < water) { var v = p[i] - was[i]; was[i] = p[i] - v * Mathf.Exp(-3.2f * dt) - Vector3.Up * (12.5f * dt * dt); wet = true; }
            }
            Bump(n); if (cars != null) foreach (var c in cars) if (c != null && GodotObject.IsInstanceValid(c) && !(c == spare && age < .7f)) Crash(c, dt);
            float most = 0; for (int i = 0; i < N; i++) { p[i] = p[i].IsFinite() ? p[i] : shown[i]; most = Mathf.Max(most, (p[i] - shown[i]).LengthSquared()); } Pace = Mathf.Sqrt(most) / dt; calm = Pace < .55f ? calm + dt : 0; Still = age > .9f && (calm > .35f || age > (wet ? 3.5f : 8));
        }
        void Pull(int a, int b, float want, float k) { var d = p[b] - p[a]; float l = d.Length(); if (l < 1e-5f) return; d *= (l - want) / l * k; p[a] += d; p[b] -= d; }
        /// <summary>Genoux et coudes ne plient que dans leur sens.</summary>
        void Hinges()
        {
            var (H, C) = Trunk(); Vector3 hip = -H.Z, chest = -C.Z; void Bend(int a, int m, int b, Vector3 way) { var off = p[m] - (p[a] + p[b]) * .5f; float s = off.Dot(way); if (s >= -.01f) return; var fix = way * (-s * .5f); p[m] += fix; p[a] -= fix * .5f; p[b] -= fix * .5f; }
            Bend(LegL, KneL, FooL, hip); Bend(LegR, KneR, FooR, hip); Bend(ArmL, ElbL, HanL, -chest); Bend(ArmR, ElbR, HanR, -chest);
        }
        /// <summary>Murs et mobilier : un rayon pour la tête, un pour le bassin, un pour le buste.</summary>
        void Bump(Node3D n)
        {
            var space = n.GetWorld3D().DirectSpaceState; foreach (int i in new[] { Hip, Top, Chest })
            {
                var d = p[i] - shown[i]; float l = d.Length(); if (l < .004f) continue; var r = space.IntersectRay(PhysicsRayQueryParameters3D.Create(shown[i], p[i] + d / l * Round[i], U.World)); if (r.Count == 0) continue; var nrm = (Vector3)r["normal"]; if (nrm.Y > .7f) continue; var at = (Vector3)r["position"] + nrm * (Round[i] + .01f); var v = p[i] - was[i]; float into = v.Dot(nrm); if (into < 0) v = (v - nrm * into) * .75f - nrm * into * .2f; p[i] = at; was[i] = at - v;
            }
        }
        /// <summary>Un véhicule repousse les points entrés dans sa carrosserie et leur donne sa vitesse : on roule sur le capot, on glisse du toit.</summary>
        void Crash(Vehicle c, float dt)
        {
            var x = c.GlobalTransform; var s = c.Spec; if (c.IsAir || x.Origin.DistanceSquaredTo(p[Hip]) > (s.Length * .5f + 2.5f) * (s.Length * .5f + 2.5f)) return; float w = s.Width * .5f, l = s.Length * .5f, low = c.IsBike ? .1f : .22f; var inv = x.Orthonormalized().AffineInverse(); var go = c.Moving * dt; for (int i = 0; i < N; i++)
            {
                var q = inv * p[i]; float r = Round[i] * .8f, k = Mathf.Abs(q.Z) / l, high = c.IsBike ? s.Height * .8f : k < .5f ? s.Height : Mathf.Lerp(s.Height, s.Height * .58f, Mathf.Clamp((k - .5f) / .14f, 0, 1)); if (q.Y < low || q.Y > high + r || Mathf.Abs(q.X) > w + r || Mathf.Abs(q.Z) > l + r) continue;
                float up = high + r - q.Y, side = w + r - Mathf.Abs(q.X), end = l + r - Mathf.Abs(q.Z); var nrm = up < side && up < end ? Vector3.Up : side < end ? new Vector3(Mathf.Sign(q.X), 0, 0) : new Vector3(0, 0, Mathf.Sign(q.Z)); float deep = Mathf.Min(up, Mathf.Min(side, end)); nrm = (x.Basis.Orthonormalized() * nrm).Normalized();
                var v = p[i] - was[i] - go; float into = v.Dot(nrm); if (into < 0) v -= nrm * into; v *= .93f; p[i] += nrm * Mathf.Min(deep, .22f); was[i] = p[i] - v - go;
            }
        }

        // ---- Vers le squelette -------------------------------------------------------------------
        static Basis Axes(Vector3 up, Vector3 side) { up = up.LengthSquared() < 1e-8f ? Vector3.Up : up.Normalized(); side -= up * side.Dot(up); side = side.LengthSquared() < 1e-8f ? up.Cross(Mathf.Abs(up.Y) < .9f ? Vector3.Up : Vector3.Right).Normalized() : side.Normalized(); return new Basis(side, up, side.Cross(up)); }
        (Basis Hips, Basis Chest) Trunk() { Basis h = Turn(p[Chest] - (p[LegL] + p[LegR]) * .5f, p[LegR] - p[LegL], Home(Chest) - (Home(LegL) + Home(LegR)) * .5f, Home(LegR) - Home(LegL)), c = Turn(p[Neck] - p[Hip], p[ArmR] - p[ArmL], Home(Neck) - Home(Hip), Home(ArmR) - Home(ArmL)); return (h, c); }
        static Basis Turn(Vector3 up, Vector3 side, Vector3 up0, Vector3 side0) => Axes(up, side) * Axes(up0, side0).Transposed();
        static Quaternion Swing(Quaternion from, Vector3 rest, Vector3 to)
        {
            var a = (from * rest).Normalized(); if (to.LengthSquared() < 1e-9f) return from; var b = to.Normalized(); float d = a.Dot(b); if (d > .99999f) return from; var ax = a.Cross(b); if (ax.LengthSquared() < 1e-9f) ax = a.Cross(Mathf.Abs(a.X) < .8f ? Vector3.Right : Vector3.Up); return (new Quaternion(ax.Normalized(), Mathf.Acos(Mathf.Clamp(d, -1, 1))) * from).Normalized();
        }
        /// <summary>Sur le dos ? Et vers où pointe la tête, à plat.</summary>
        public bool FaceUp => Trunk().Chest.Z.Y < 0; public Vector3 Along { get { var d = p[Neck] - p[Hip]; d.Y = 0; return d.LengthSquared() < 1e-4f ? Vector3.Forward : d.Normalized(); } }
        /// <summary>Rotations locales des 21 os et décalage du bassin, dans le repère du modèle.</summary>
        public void Write(Transform3D model, float mix, Quaternion[] q, out Vector3 hip)
        {
            var inv = model.AffineInverse(); Span<Vector3> l = stackalloc Vector3[N]; for (int i = 0; i < N; i++) l[i] = inv * shown[i].Lerp(p[i], mix); Span<Quaternion> g = stackalloc Quaternion[21]; var J = frame.Joint;
            Quaternion T(Vector3 up, Vector3 side, Vector3 up0, Vector3 side0) => (Axes(up, side) * Axes(up0, side0).Transposed()).Orthonormalized().GetRotationQuaternion();
            var h = T(l[Chest] - (l[LegL] + l[LegR]) * .5f, l[LegR] - l[LegL], Home(Chest) - (Home(LegL) + Home(LegR)) * .5f, Home(LegR) - Home(LegL)); var c = T(l[Neck] - l[Hip], l[ArmR] - l[ArmL], Home(Neck) - Home(Hip), Home(ArmR) - Home(ArmL)); g[0] = h; g[1] = h.Slerp(c, .5f).Normalized(); g[2] = g[5] = g[9] = c; g[4] = Swing(c, Home(Top) - Home(Neck), l[Top] - l[Neck]); g[3] = c.Slerp(g[4], .5f).Normalized();
            void Limb(Span<Quaternion> o, Span<Vector3> at, int a, int m, int b, int bone, Quaternion root) { o[bone] = Swing(root, J[bone + 1] - J[bone], at[m] - at[a]); o[bone + 1] = Swing(o[bone], J[bone + 2] - J[bone + 1], at[b] - at[m]); o[bone + 2] = o[bone + 1]; }
            Limb(g, l, ArmL, ElbL, HanL, 6, c); Limb(g, l, ArmR, ElbR, HanR, 10, c); Limb(g, l, LegL, KneL, FooL, 13, h); Limb(g, l, LegR, KneR, FooR, 17, h); var toe = new Quaternion(Vector3.Right, -.42f); g[15] = (g[14] * toe).Normalized(); g[19] = (g[18] * toe).Normalized(); g[16] = g[15]; g[20] = g[19];
            for (int i = 0; i < 21; i++) q[i] = People.Up[i] < 0 ? g[i] : (g[People.Up[i]].Inverse() * g[i]).Normalized(); hip = l[Hip] - J[0];
        }
    }

    public sealed partial class Human
    {
        Ragdoll limp; bool laidDown; readonly Quaternion[] slack = new Quaternion[21];
        /// <summary>Projeté : le corps ne répond plus, il suit la physique.</summary>
        public bool Limp => limp != null; public Ragdoll Doll => limp;
        /// <summary>Lance le corps depuis sa pose actuelle. `spare` : véhicule qu'il quitte, sans effet sur lui les premiers instants.</summary>
        public void Toss(Vector3 speed, Vector3 spin, Vehicle spare = null)
        {
            Force = null; Act = null; Hands = null; Grip = null; Air = false; Aiming = false; air = landing = null; float dt = 1f / Engine.PhysicsTicksPerSecond; limp = new Ragdoll(Frame, Scale.Y, b => GlobalTransform * sk.GetBoneGlobalPose(b).Origin, speed, spin, dt, spare); mesh.CustomAabb = far.CustomAabb = new Aabb(new Vector3(-1.6f, -1.6f, -1.6f), new Vector3(3.2f, 3.2f, 3.2f));
        }
        /// <summary>Fait vivre le corps un pas de physique ; rend sa place au sol. Quand il ne bouge plus, il est rendu à ses gestes, allongé là où il est tombé.</summary>
        public bool Tumble(Node3D root, float dt)
        {
            if (limp == null) return false; limp.Step(root, dt, Game.I?.Population.Close); var h = limp.Hips; float g = U.GroundY(h); if (!limp.Still) { root.GlobalPosition = new Vector3(h.X, Mathf.Max(g, h.Y - .35f), h.Z); return true; }
            // Le geste « à terre » a sa propre orientation : on tourne le corps pour que la tête tombe du même côté, puis on fond l'un dans l'autre.
            bool back = limp.FaceUp; laid = back ? "down" : "downf"; var c = People.Move(laid); c.Sample(c.Length, tmp, out var ch); var f = Frame; var d = tmp[0] * (f.Local[1] + tmp[1] * (f.Local[2] + tmp[2] * f.Local[3])); d.Y = 0; float yaw = Mathf.Atan2(limp.Along.X, limp.Along.Z) - Mathf.Atan2(d.X, d.Z); var b0 = new Basis(Vector3.Up, yaw); var o = b0 * ((f.Joint[0] + ch) * Scale.X); root.GlobalTransform = new Transform3D(b0, new Vector3(h.X - o.X, 0, h.Z - o.Z)); var at = root.GlobalPosition; at.Y = U.GroundY(new Vector3(at.X, h.Y, at.Z)); root.GlobalPosition = at; root.ResetPhysicsInterpolation();
            limp.Write(GlobalTransform, 1, slack, out hipLast); Array.Copy(slack, last, 21); Array.Copy(slack, last2, 21); hipLast2 = hipLast; limp = null; laidDown = true; Pose = Pose.Down; yaw0 = float.NaN; Snug(); return false;
        }
        /// <summary>Remet le corps d'aplomb sans attendre.</summary>
        public void Firm() { if (limp == null && !laidDown) return; limp = null; laidDown = false; laid = null; Snug(); }
        void Snug() => mesh.CustomAabb = far.CustomAabb = new Aabb(new Vector3(-1.1f, -.4f, -1.1f), new Vector3(2.2f, 2.7f, 2.2f));
        /// <summary>Dessine le corps mou ; vrai s'il l'est.</summary>
        bool Slump() { if (limp == null) return false; limp.Write(GetGlobalTransformInterpolated(), (float)Engine.GetPhysicsInterpolationFraction(), q, out var h); for (int i = 0; i < 21; i++) sk.SetBonePoseRotation(i, q[i]); sk.SetBonePosePosition(0, sk.GetBoneRest(0).Origin + h); return true; }
    }
}
